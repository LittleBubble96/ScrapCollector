using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using GameMath;
using TEngine;
using UnityEngine;
using YooAsset;
using Ease = DG.Tweening.Ease;
using LoadStep = GameLogic.BoardLoadStatus.Step;

namespace GameLogic.GamePlay.CorePlay.View
{
    /// <summary>订单的场景渲染、拾取和动画。槽位顺序与结算由 ScrapRound 管理。</summary>
    internal sealed class ScrapRoundView : MonoBehaviour
    {
        private sealed class PieceView
        {
            public ScrapSpriteShape Shape;
            public SpriteRenderer Renderer;
            public SpriteRenderer Shadow;
            public Transform Transform;
            public int Blockers;
            public int Index;
            public bool IsBox;
            public bool IsLarge;
            public Rect Area;
            public Tween Settling;
            public Tween SlotMotion;
            public Tween Brightness;
            public Tween Bounce;
            public Matrix4x4 LandingPose;
            public Matrix4x4 RestInverse;
            public Rect RestBounds;
            public Rect CellBounds;
            public Matrix4x4 LocalPose, InversePose;
            public bool BounceAfterSlide;
            public Vector3 BinPosition;
            public Quaternion BinRotation;
            public float BinScale;
            public int BinOrder;
            public readonly List<PieceView> Covered = new List<PieceView>();

            public bool Contains(Vector2 point) => Shape.Contains(Transform.InverseTransformPoint(point));

            public void StopBounce()
            {
                BounceAfterSlide = false;
                Bounce?.Kill();
                Renderer.transform.localScale = Vector3.one;
            }

            public void SyncShadow()
            {
                // 与本体共用桶内坐标，转动时保持光源在左上方。
                Transform shadow = Shadow.transform;
                shadow.localRotation = Transform.localRotation;
                shadow.localScale = Transform.localScale;
                shadow.localPosition = Transform.localPosition +
                    new Vector3(0.04f, -0.07f, 0f) * Transform.localScale.x;
            }
        }

        private readonly Dictionary<int, ScrapSpriteShape> _shapes = new Dictionary<int, ScrapSpriteShape>();
        private readonly List<PieceView> _pieces = new List<PieceView>();
        private readonly HashSet<int> _movedPieces = new HashSet<int>();
        private (Rect area, float scale)[] _layouts;
        private ScrapPile _pile;
        private readonly List<int> _falling = new List<int>();
        private readonly List<int> _uncovered = new List<int>();
        private readonly List<PieceView> _nearby = new List<PieceView>();
        private readonly List<(PieceView piece, float area, bool exposed)> _bounceCandidates =
            new List<(PieceView, float, bool)>();
        private bool _occlusionDirty;
        private const float BrightnessDuration = 0.09f;
        private GameViewRoot _root;
        private Camera _camera;
        private CorePlayGamePlay _game;
        private ScrapRound _round;
        private Sequence _animation;
        private SlotViewLayoutData _slotLayout;
        private ContentViewLayoutData _binLayout;
        private bool _hasSlotLayout;
        private bool _hasBinLayout;
        private bool _layoutDirty;
        private bool _boardReady;
        private bool _waitingForIntro;
        private Tween _intro;
        // 每次普通拾取独立飞行。道具与容器托盘仍使用 _animation。
        private readonly List<Sequence> _pickups = new List<Sequence>();
        private int _queuedBox = -1;
        private bool Animating => _animation != null || _pickups.Count != 0;
        private AssetHandle _burstHandle;
        private ParticleSystem[] _burstSystems = System.Array.Empty<ParticleSystem>();
        private const float SlotArrival = 0.24f;

        public void Initialize(GameViewRoot root)
        {
            _root = root;
            GameEvent.AddEventListener<SlotViewLayoutData>(EventDefine.Event_SlotLayoutUpdate, OnSlotLayout);
            GameEvent.AddEventListener<ContentViewLayoutData>(EventDefine.Event_CharacterLayoutUpdate, OnBinLayout);
        }

        internal readonly BoardLoadStatus LoadStatus = new BoardLoadStatus();
        internal bool NeedsLayout => !_hasSlotLayout || !_hasBinLayout;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private bool _reportInput;
#endif

        public void StartRound(CorePlayGamePlay game, ScrapRound round)
        {
            using (EntryPerf.Sample(EntryPerf.Stage.StartRound))
            {
                Clear(keepLayout: true);
                var manager = GameManager.Instance;
                LoadStatus.Begin(manager.EntryStartedAt);
                LoadStatus.PreloadAge = manager.EntryStartedAt - manager.BoardPreloadStartedAt;
                LoadStatus.ViewWait = manager.EntryViewWait;
                _game = game;
                _round = round;
                GameFeedback.ResetCombo();
                _waitingForIntro = true;
                _camera = Camera.main;
                if (_burstHandle == null) PrepareBurstsAsync().Forget();
                if (_hasSlotLayout) _root.LayoutScrapSlots(_slotLayout);
                if (_hasBinLayout) _root.LayoutScrapBin(_binLayout);
                UpdateVisibility();
            }
            PrepareRoundAsync(round).Forget();
        }

        private async UniTask PrepareRoundAsync(ScrapRound round)
        {
            try { await CreateBoardAsync(round); }
            catch (System.Exception e)
            {
                Log.Warning(e);
                if (!this || _round != round) return;
                while (this && _round == round && GameManager.Instance.ChangingOrder)
                    await UniTask.NextFrame();
                if (this && _round == round) GameManager.Instance.ReturnToHome();
            }
        }

        // 创建和堆叠共用同一帧的预算。只在物件之间让帧，不打断单个物件的处理。
        private static double SliceEnd(bool pooled = false)
        {
            bool slowFrame = Time.unscaledDeltaTime > .025f;
            double budget = pooled ? (slowFrame ? .010 : .014) : (slowFrame ? .006 : .010);
            return Time.realtimeSinceStartupAsDouble + budget;
        }

        private async UniTask CreateBoardAsync(ScrapRound round)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            double start = Time.realtimeSinceStartupAsDouble;
            EntryPerf.BeforeBoard = start - GameManager.Instance.EntryStartedAt;
#endif
            LoadStatus.Enter(LoadStep.Masks);
            LoadStatus.MaskReady = _masks != null;
            EnsureMasks();
            LoadStatus.Enter(LoadStep.Sprites);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            double masks = Time.realtimeSinceStartupAsDouble;
            EntryPerf.Masks = masks - start;
#endif
            var loading = new List<UniTask>();
            var pending = new Dictionary<int, AssetHandle>();
            var ids = new HashSet<int>();
            int ready = 0;
            foreach (var piece in round.Pieces)
            {
                if (!ids.Add(piece.ElementId)) continue;
                if (_shapes.ContainsKey(piece.ElementId))
                {
                    ready++;
                    continue;
                }
                var handle = GameManager.Instance.RequestScrapSprite(piece.ElementId);
                pending.Add(piece.ElementId, handle);
                if (handle.Status == EOperationStatus.Succeed) ready++;
                else loading.Add(handle.ToUniTask());
            }
            LoadStatus.SpritesReady = ready;
            LoadStatus.SpriteCount = ids.Count;
            if (loading.Count > 0)
            {
                // A quick resume can interrupt home prewarming. Use the remaining I/O time
                // without making the board wait for the pool to reach its target.
                _waitingForSprites = round;
                try
                {
                    WarmPoolAsync(round.OrdinaryCount, round).Forget();
                    await UniTask.WhenAll(loading);
                }
                finally
                {
                    if (_waitingForSprites == round) _waitingForSprites = null;
                }
            }
            if (!this || _round != round) return;
            LoadStatus.Enter(LoadStep.Build);
            foreach (var pair in pending) BuildShape(pair.Key, pair.Value);

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            EntryPerf.Sprites = Time.realtimeSinceStartupAsDouble - masks;
#endif
            LoadStatus.Enter(LoadStep.Items, round.OrdinaryCount);
            var poses = round.SavedLayout?.poses;
            bool resume = poses != null;
            bool pooled = _pool.Count >= round.OrdinaryCount;
            // A restored layout needs no placement search. Only skip yields with a full pool.
            bool direct = resume && pooled;
            double until = SliceEnd(pooled);
            // 用表层密度确定统一的物品基准大小。深层缩小活动范围，物品只略微缩小。
            int bottom = 0;
            for (int i = 0; i < round.OrdinaryCount; i++)
                bottom = Mathf.Max(bottom, round.Pieces[i].Layer);
            var counts = new int[bottom + 1];
            for (int i = 0; i < round.OrdinaryCount; i++) counts[round.Pieces[i].Layer]++;
            int capacity = Mathf.Max(counts);
            Vector2 area = _root.ScrapArea;
            var layouts = _layouts = new (Rect area, float scale)[counts.Length];
            for (int i = 0; i < layouts.Length; i++)
                layouts[i] = _root.GetLayerLayout(area, i, layouts.Length);
            int columns = Mathf.CeilToInt(Mathf.Sqrt(capacity * area.x / area.y));
            int rows = Mathf.CeilToInt(capacity / (float)columns);
            Vector2 step = new Vector2(area.x / columns, area.y / rows);
            float size = Mathf.Min(step.x, step.y) * 1.04f;
            var cells = resume ? null : new int[columns * rows];
            int usedCells = 0;

            int next = 0;
            while (next < round.OrdinaryCount)
            {
                using (EntryPerf.Sample(EntryPerf.Stage.CreatePieces))
                {
                    do
                    {
                        int i = next++;
                        var piece = round.Pieces[i];
                        int percent = ConfigSystem.Instance.Tables.TbScrapElement.Get(piece.ElementId).SizePercent;
                        if (resume)
                        {
                            CreatePiece(piece.ElementId, default, 0, layouts[piece.CurrentLayer].area,
                                10 + 2 * (round.Pieces.Count - i), percent > 100, poses);
                            continue;
                        }
                        var layout = layouts[piece.Layer];
                        var layerArea = layout.area.size;
                        if (i == 0 || piece.Layer != round.Pieces[i - 1].Layer)
                        {
                            int count = counts[piece.Layer];
                            columns = Mathf.CeilToInt(Mathf.Sqrt(count * layerArea.x / layerArea.y));
                            rows = Mathf.CeilToInt(count / (float)columns);
                            step = new Vector2(layerArea.x / columns, layerArea.y / rows);
                            if (cells.Length < columns * rows) cells = new int[columns * rows];
                            for (int c = 0; c < cells.Length; c++) cells[c] = c;
                            usedCells = 0;
                        }
                        int choice = Random.Range(usedCells, columns * rows);
                        int cell = cells[choice];
                        cells[choice] = cells[usedCells++];
                        var point = new Vector2(layout.area.xMin + (cell % columns + .5f) * step.x,
                            layout.area.yMax - (cell / columns + .5f) * step.y);
                        point += Random.insideUnitCircle * Mathf.Min(step.x, step.y) * 0.32f;
                        float ratio = percent * .01f * Random.Range(.95f, 1.05f);
                        if (percent > 100) ratio = Mathf.Clamp(ratio, 1.5f, 2.8f);
                        float side = Mathf.Min(size * ratio * layout.scale, area.x * .5f);
                        CreatePiece(piece.ElementId, point, side, layout.area, 10 + 2 * (round.Pieces.Count - i), percent > 100);
                    } while (next < round.OrdinaryCount && (direct || Time.realtimeSinceStartupAsDouble < until));
                }
                LoadStatus.Done = next;
                if (next == round.OrdinaryCount) break;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                EntryPerf.CreateYields++;
#endif
                double waitStart = Time.realtimeSinceStartupAsDouble;
                await UniTask.NextFrame();
                if (!this || _round != round) return;
                LoadStatus.RecordWait(waitStart);
                until = SliceEnd(pooled);
            }

            LoadStatus.Enter(LoadStep.Boxes);
            using (EntryPerf.Sample(EntryPerf.Stage.PlaceBoxes))
            {
                if (resume)
                {
                    for (int i = round.OrdinaryCount; i < round.Pieces.Count; i++)
                        CreatePiece(round.Pieces[i].ElementId, default, 0, layouts[bottom].area,
                            10 + 2 * (round.Pieces.Count - i), poses: poses);
                }
                else PlaceBoxes(size * layouts[bottom].scale, layouts[bottom].area);
            }
            if (resume)
            {
                LoadStatus.Enter(LoadStep.Restore);
                using (EntryPerf.Sample(EntryPerf.Stage.RestoreLayout)) RestoreSlots();
            }
            LoadStatus.Enter(LoadStep.Support, round.OrdinaryCount);
            await PreparePileAsync(round, !resume, until);
            if (!this || _round != round) return;
            LoadStatus.Enter(LoadStep.Overlap);
            using (EntryPerf.Sample(EntryPerf.Stage.Occlusion)) CacheOcclusion(LoadStatus);
            _boardReady = true;
            if (resume)
            {
                // No model changes during restoration. Reuse the snapshot on the next real edit.
                _snapshot = round.SavedLayout;
            }
            else
            {
                LoadStatus.Enter(LoadStep.Save);
                using (EntryPerf.Sample(EntryPerf.Stage.SaveBoard)) SaveBoard();
            }
            LoadStatus.Enter(LoadStep.Layout);
            UpdateVisibility();
        }

        internal bool Busy => Animating || _usingTool || _waitingForIntro || _intro != null;
        private GameLogic.Data.OrderSnapshot _snapshot;

        private void SaveBoard(bool defer = false)
        {
            if (!_boardReady || _round == null || _round.State == ScrapRoundState.Won ||
                _round.InFlight || _usingTool) return;
            var cache = GameManager.Instance.CacheManager;
            if (cache.CacheData.collection.activeOrder == 0) return;
            var poses = _snapshot?.poses ?? new float[_pieces.Count * 4];
            for (int i = 0; i < _pieces.Count; i++)
            {
                // 逻辑堆保存桶内最终落点，补位时无需读取动画中间帧或分解矩阵。
                var body = _pile[i];
                var item = _pieces[i];
                bool inBin = !_round.Pieces[i].Collected;
                Vector2 p = inBin ? body.Position : (Vector2)item.BinPosition;
                poses[4*i] = p.x;
                poses[4*i+1] = p.y;
                poses[4*i+2] = inBin ? body.Angle : item.BinRotation.eulerAngles.z;
                poses[4*i+3] = inBin ? body.Scale : item.BinScale;
            }
            cache.CacheData.collection.board = _snapshot = _round.Snapshot(poses, _snapshot);
            if (defer && _round.State == ScrapRoundState.Playing) cache.QueueBoardSave();
            else cache.Save();
        }

        private void RestoreSlots()
        {
            foreach (var index in _round.Slots)
            {
                var view = _pieces[index];
                view.BinPosition = view.Transform.localPosition;
                view.BinRotation = view.Transform.localRotation;
                view.BinScale = view.Transform.localScale.x;
                view.BinOrder = view.Renderer.sortingOrder;
                view.Transform.SetParent(transform,true);
                view.Transform.rotation = Quaternion.identity;
                view.Renderer.sortingOrder = 650;
                view.Renderer.enabled = true;
            }
            if (_hasSlotLayout) SnapSlots();
        }

        private Dictionary<string, ScrapMask> _masks;

        private void EnsureMasks()
        {
            if (_masks != null) return;
            var asset = _root.ScrapMasks;
            if (!asset) throw new System.InvalidOperationException("GameViewRoot is missing ScrapMasks");
            _masks = ScrapMask.Read(asset.bytes);
        }

        private void BuildShape(int id, AssetHandle handle)
        {
            if (_shapes.ContainsKey(id)) return;
            if (!handle.IsValid || handle.Status != EOperationStatus.Succeed || !(handle.AssetObject is Sprite sprite))
                throw new System.InvalidOperationException($"Scrap sprite {id} unavailable");
            var name = sprite.name;
            _shapes.Add(id, new ScrapSpriteShape(sprite, _masks[name], _root.FindScrapShadow(name)));
        }

        private async UniTask WarmShapeAsync(int id)
        {
            var handle = GameManager.Instance.RequestScrapSprite(id);
            if (!handle.IsDone) await handle.ToUniTask();
            if (this && _round == null && handle.IsValid) BuildShape(id, handle);
        }

        // 大件保留辨识角度。用外接圆限制中心，打乱时旋转也不会扫出桶口。
        private static Vector2 BinPoint(Vector2 point, float side, bool large, Rect area)
        {
            return ClampCenter(point, area, side * (large ? .708f : .44f));
        }

        private static Vector2 ClampCenter(Vector2 point, Rect area, float margin)
        {
            var limit = Vector2.Max(Vector2.zero, area.size * .5f - Vector2.one * margin);
            return Vector2.Max(area.center - limit, Vector2.Min(point, area.center + limit));
        }

        private readonly Stack<PieceView> _pool = new Stack<PieceView>();
        private static readonly Color ShadowTint = new Color(.13f, .07f, .04f, .14f);
        private bool _warming;

        internal async UniTask WarmAsync()
        {
            if (_warming || _round != null) return;
            _warming = true;
            try
            {
                var bag = GameManager.Instance.Collection;
                var tables = ConfigSystem.Instance.Tables;
                int target = bag.board?.elements?.Length ?? 0;
                if (bag.orderOffers != null)
                    foreach (int id in bag.orderOffers)
                        target = Mathf.Max(target, tables.TbOrder.GetOrDefault(id)?.PieceCount ?? 0);
                target = Mathf.Clamp(target, 60, 160);
                await UniTask.WhenAll(WarmPoolAsync(target), WarmShapesAsync(bag.board?.elements));
            }
            finally { _warming = false; }
        }

        private ScrapRound _waitingForSprites;

        private async UniTask WarmPoolAsync(int target, ScrapRound owner = null)
        {
            while (this && _round == owner && _waitingForSprites == owner && _pool.Count < target)
            {
                bool slowFrame = Time.unscaledDeltaTime > .025f;
                int batch = slowFrame ? 12 : 16;
                double until = Time.realtimeSinceStartupAsDouble + (slowFrame ? .002 : .003);
                for (int n = 0; n < batch && _pool.Count < target; n++)
                {
                    _pool.Push(NewPiece());
                    if (Time.realtimeSinceStartupAsDouble >= until) break;
                }
                if (_pool.Count < target) await UniTask.NextFrame();
            }
        }

        private async UniTask WarmShapesAsync(int[] saved)
        {
            EnsureMasks();
            // 继续游戏的种类已经确定。新单种类在接单后随机抽取，不提前消耗随机数。
            if (saved != null)
            {
                var ids = new HashSet<int>();
                var loading = new List<UniTask>();
                foreach (int id in saved)
                    if (ids.Add(id) && !_shapes.ContainsKey(id)) loading.Add(WarmShapeAsync(id));
                await UniTask.WhenAll(loading);
            }
            foreach (var element in ConfigSystem.Instance.Tables.TbScrapElement.DataList)
            {
                if (!this || _round != null) return;
                if (_shapes.ContainsKey(element.Id)) continue;
                await WarmShapeAsync(element.Id);
                await UniTask.NextFrame();
            }
        }

        private PieceView NewPiece(bool withShadow = true)
        {
            var node = new GameObject("Scrap").transform;
            node.SetParent(_root.ScrapContent, false);
            var visual = new GameObject("Visual").AddComponent<SpriteRenderer>();
            visual.transform.SetParent(node, false);
            SpriteRenderer shadow = null;
            if (withShadow)
            {
                shadow = new GameObject("Shadow").AddComponent<SpriteRenderer>();
                shadow.transform.SetParent(_root.ScrapContent, false);
            }
            return new PieceView { Transform = node, Renderer = visual, Shadow = shadow };
        }

        private void CreatePiece(int id, Vector2 point, float size, Rect area, int sortOrder, bool large = false, float[] poses = null)
        {
            var shape = _shapes[id];
            var box = _round.Pieces[_pieces.Count].IsBox;
            Sprite shadow = shape.Shadow;
            if (shadow == null && !box) shadow = shape.Sprite;
            bool reuse = !box && _pool.Count > 0;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (reuse) EntryPerf.PoolHits++; else EntryPerf.Created++;
#endif
            if (reuse) LoadStatus.PoolHits++;
            var view = reuse ? _pool.Pop() : NewPiece(shadow != null);
            Transform node = view.Transform;
            view.Shape = shape;
            view.Area = area;
            view.IsLarge = large;
            view.IsBox = box;
            view.BinOrder = 0;
            view.BounceAfterSlide = false;
            if (poses != null)
            {
                int offset = 4 * _pieces.Count;
                node.SetLocalPositionAndRotation(new Vector3(poses[offset], poses[offset + 1], 0),
                    Quaternion.Euler(0, 0, poses[offset + 2]));
                node.localScale = Vector3.one * poses[offset + 3];
            }
            else
            {
                point = BinPoint(point, size, large, area);
                if (large)
                {
                    // 在最近两层的大件间选较空的位置，避免夹到同一桶角。
                    float best = -1f;
                    for (int n = 0; n < 10; n++)
                    {
                        Vector2 candidate = n == 0 ? point : BinPoint(area.center +
                            Vector2.Scale(Random.insideUnitCircle, area.size * .5f), size, true, area);
                        float distance = float.MaxValue;
                        for (int j = _pieces.Count - 1; j >= 0; j--)
                        {
                            if (_round.Pieces[j].Layer < _round.Pieces[_pieces.Count].Layer - 1) break;
                            if (_pieces[j].IsLarge)
                                distance = Mathf.Min(distance, (candidate - (Vector2)_pieces[j].Transform.localPosition).sqrMagnitude);
                        }
                        if (distance <= best) continue;
                        best = distance;
                        point = candidate;
                    }
                }
                node.localPosition = point;
                node.localRotation = Quaternion.Euler(0f, 0f, large ? Random.Range(-22f, 22f) : Random.Range(-165f, 165f));
                node.localScale = Vector3.one * (size / shape.Side);
            }

            bool visible = poses == null || !_round.Pieces[_pieces.Count].Collected;
            // 仅缩放美术子节点，拾取、遮挡和投影始终使用父节点的原尺寸。
            var renderer = view.Renderer;
            renderer.transform.localPosition = Vector3.zero;
            renderer.transform.localScale = Vector3.one;
            renderer.enabled = visible;
            renderer.color = Color.white;
            renderer.sprite = shape.Sprite;
            renderer.sortingLayerID = _root.ScrapSortingLayer;
            renderer.sortingOrder = sortOrder;
            if (shadow != null)
            {
                view.Shadow.enabled = visible;
                view.Shadow.sprite = shadow;
                view.Shadow.sortingLayerID = renderer.sortingLayerID;
                view.Shadow.sortingOrder = sortOrder - 1;
                view.Shadow.color = ShadowTint;
                view.SyncShadow();
            }
            _pieces.Add(view);
        }

        // 在深层垃圾下选落点，优先选择彼此分开的格子，避免箱子堆在同一点。
        private void PlaceBoxes(float size, Rect area)
        {
            int start = _round.OrdinaryCount;
            for (int i = start; i < _round.Pieces.Count; i++)
            {
                var box = _round.Pieces[i];
                float side = size * (box.BoxId == 2 ? .92f : 1.18f);
                Vector2 best = area.center;
                float bestScore = -1f;
                for (int j = start/2; j < start; j++)
                {
                    Vector2 p = _pieces[j].Transform.localPosition;
                    p = ClampCenter(p, area, side * .61f);
                    float score = size * size * 2f;
                    for (int k = start; k < i; k++)
                        score = Mathf.Min(score,(p-(Vector2)_pieces[k].Transform.localPosition).sqrMagnitude);
                    score *= Random.Range(.8f,1.2f);
                    if (score <= bestScore) continue;
                    bestScore = score;
                    best = p;
                }
                CreatePiece(box.ElementId,best,side,area,10+2*(_round.Pieces.Count-i));
                _pieces[i].Transform.localRotation = Quaternion.Euler(0,0,Random.Range(-10f,10f));
            }
        }

        private static OverlapBody OverlapPose(PieceView item) => new OverlapBody
        {
            Shape = item.Shape.Overlap,
            LocalPose = item.LocalPose,
            InversePose = item.InversePose,
            IsBox = item.IsBox
        };

        private static bool Touches(PieceView above, PieceView below) =>
            ScrapOcclusion.Touches(OverlapPose(above), OverlapPose(below));

        private void RefreshBoxHints()
        {
            if (_waitingForIntro || _intro != null) return;
            for (int i = _round.OrdinaryCount; i < _pieces.Count; i++)
            {
                var item = _pieces[i];
                bool ready = item.Renderer.enabled && !_round.Pieces[i].Collected && item.Blockers == 0;
                if (!ready)
                {
                    item.StopBounce();
                    continue;
                }
                if (item.Bounce != null) continue;
                Transform visual = item.Renderer.transform;
                var pulse = DOTween.Sequence();
                item.Bounce = pulse;
                pulse.Append(visual.DOScale(1.08f,.14f).SetEase(Ease.OutQuad));
                pulse.Append(visual.DOScale(1f,.22f).SetEase(Ease.InOutSine));
                pulse.AppendInterval(.78f);
                pulse.SetLoops(-1);
                pulse.OnKill(()=>item.Bounce=null);
            }
        }

        private void PickBox(int index)
        {
            var item = _pieces[index];
            if (_round.Pieces[index].Collected || _round.State != ScrapRoundState.Playing) return;
            int type = _round.Pieces[index].BoxId;
            item.StopBounce();
            item.Renderer.enabled = false;
            if (item.Shadow != null) item.Shadow.enabled = false;
            _animation = DOTween.Sequence();
            var center = item.Transform.position;
            var screen = _camera.WorldToScreenPoint(center);
            float side = item.Shape.Side * item.Transform.lossyScale.x;
            var edge = _camera.WorldToScreenPoint(center+_camera.transform.right*side);
            var flight = new ContainerFlight
            {
                Animation = _animation, Sprite = item.Shape.Sprite, Screen = screen,
                Pixels = Mathf.Abs(edge.x-screen.x), Angle = item.Transform.eulerAngles.z,
                Count = _round.PickedCount(type)
            };
            GameEvent.Send(EventDefine.Event_ContainerPickup,flight);
            // UI 未就绪时保留原物。先登记容器，避免飞行期间槽满导致奖励丢失。
            if (_animation.Duration() == 0 || !_round.TryPickBox(index))
            {
                _animation.Kill();
                _animation = null;
                item.Renderer.enabled = true;
                if (item.Shadow != null) item.Shadow.enabled = true;
                RefreshBoxHints();
                return;
            }
            GameFeedback.Pick();
            ReleaseSupports(new[] { index });
            SaveBoard();
            _animation.OnComplete(() =>
            {
                _animation = null;
                FinishPickup();
            });
        }

        // 网格坐标相对桶内 Content，屏幕适配只移动父节点，不影响索引。
        private const int GridSize = ScrapOcclusion.GridSize;
        private readonly List<int>[] _cells = new List<int>[GridSize * GridSize];
        private readonly HashSet<int> _neighbors = new HashSet<int>();
        private Vector2 _gridScale;

        private int CellX(float x) => ScrapOcclusion.Cell(x, _gridScale.x);
        private int CellY(float y) => ScrapOcclusion.Cell(y, _gridScale.y);

        private static void CachePose(PieceView item)
        {
            var tr = item.Transform;
            item.LocalPose = Matrix4x4.TRS(tr.localPosition, tr.localRotation, tr.localScale);
            item.RestInverse = item.InversePose = item.LocalPose.inverse;
            item.RestBounds = item.CellBounds = item.Shape.ProjectBounds(item.LocalPose);
        }

        private void IndexPiece(PieceView item)
        {
            CachePose(item);
            var rect = item.CellBounds;
            int right = CellX(rect.xMax), top = CellY(rect.yMax);
            for (int y = CellY(rect.yMin); y <= top; y++)
            for (int x = CellX(rect.xMin); x <= right; x++)
            {
                var cell = _cells[y * GridSize + x] ??= new List<int>();
                if (cell.Count == 0 || cell[cell.Count - 1] < item.Index) cell.Add(item.Index);
                else cell.Insert(~cell.BinarySearch(item.Index), item.Index);
            }
        }

        private void Gather(Rect rect, int remove = -1)
        {
            int right = CellX(rect.xMax), top = CellY(rect.yMax);
            for (int y = CellY(rect.yMin); y <= top; y++)
            for (int x = CellX(rect.xMin); x <= right; x++)
            {
                var cell = _cells[y * GridSize + x];
                if (cell == null) continue;
                if (remove >= 0) cell.Remove(remove);
                foreach (int i in cell) _neighbors.Add(i);
            }
        }

        private OverlapBody[] _overlapBodies = new OverlapBody[0];
        private readonly List<int> _overlapPairs = new List<int>(2048);

        private void CacheOcclusion(BoardLoadStatus timing = null)
        {
            if (_overlapBodies.Length < _pieces.Count)
                _overlapBodies = new OverlapBody[_pieces.Count];
            var area = _root.ScrapArea;
            _gridScale = new Vector2(GridSize / area.x, GridSize / area.y);
            int index = 0;
            foreach (var piece in _pieces)
            {
                piece.Index = index++;
                piece.Brightness?.Kill();
                piece.Covered.Clear();
                piece.Blockers = 0;
            }
            foreach (var piece in _pieces)
            {
                if (_round.Pieces[piece.Index].Collected) continue;
                var tr = piece.Transform;
                tr.GetLocalPositionAndRotation(out var position, out var rotation);
                _overlapBodies[piece.Index] = new OverlapBody
                {
                    Shape = piece.Shape.Overlap, IsBox = piece.IsBox,
                    Position = position, Rotation = rotation, Scale = tr.localScale
                };
            }
            if (timing != null) timing.InputReady = Time.realtimeSinceStartupAsDouble;
            ScrapOcclusion.Build(_overlapBodies, _pieces.Count, _gridScale, _cells, _overlapPairs);
            if (timing != null) timing.GridReady = Time.realtimeSinceStartupAsDouble;
            foreach (var piece in _pieces)
            {
                var body = _overlapBodies[piece.Index];
                if (body.Shape == null) continue;
                piece.LocalPose = body.LocalPose;
                piece.RestInverse = piece.InversePose = body.InversePose;
                piece.RestBounds = piece.CellBounds = body.CellBounds;
            }
            int end = _overlapPairs.Count;
            for (int k = 0; k < end; k += 2)
            {
                var below = _pieces[_overlapPairs[k + 1]];
                _pieces[_overlapPairs[k]].Covered.Add(below);
                below.Blockers++;
            }
            System.Array.Clear(_overlapBodies, 0, _pieces.Count);
            if (timing != null) timing.LinksReady = Time.realtimeSinceStartupAsDouble;
            for (int i = 0; i < _pieces.Count; i++)
                if (!_round.Pieces[i].Collected) _pieces[i].Renderer.color = TargetColor(_pieces[i]);
            RefreshBoxHints();
        }

        private static Color TargetColor(PieceView piece)
        {
            float shade = 1f - Mathf.Clamp(piece.Blockers, 0, 3) * (piece.IsBox ? .06f : .03f);
            return new Color(shade, shade, shade, 1f);
        }

        private static void RefreshBrightness(PieceView piece)
        {
            piece.Brightness?.Kill();
            Color target = TargetColor(piece);
            if (piece.Renderer.color == target) return;
            piece.Brightness = piece.Renderer.DOColor(target, BrightnessDuration)
                .SetEase(Ease.OutQuad).OnKill(() => piece.Brightness = null);
        }

        private void LateUpdate()
        {
            if (!_occlusionDirty || !_boardReady) return;
            // 拾取时已经解除遮挡。滑动稳定后校正遮挡并刷新容器提示。
            foreach (int index in _movedPieces)
                if (_pieces[index].Settling != null) return;
            RefreshAfterSettling();
        }

        private void RefreshAfterSettling()
        {
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            double start = Time.realtimeSinceStartupAsDouble;
#endif
            foreach (int index in _movedPieces)
                if (!_round.Pieces[index].Collected) RefreshMovedOcclusion(index);
            foreach (int i in _movedPieces)
            {
                if (_round.Pieces[i].Collected) continue;
                var piece = _pieces[i];
                if (piece.BounceAfterSlide)
                {
                    piece.BounceAfterSlide = false;
                    if (piece.Blockers == 0 && _root.LandingBounce > 0)
                        PlayBounce(piece, _root.LandingBounce * BounceWeight(piece), 0f);
                }
            }
            _movedPieces.Clear();
            _occlusionDirty = false;
            RefreshBoxHints();
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            _settleMs = Mathf.Max(_settleMs, (float)((Time.realtimeSinceStartupAsDouble - start) * 1000));
#endif
        }

#if DEVELOPMENT_BUILD || UNITY_EDITOR
        private float _elapsed, _worstFrame, _pickMs, _bounceMs, _settleMs;
        private int _frames, _picks;

        private void ReportPerformance()
        {
            if (!_boardReady || _waitingForIntro || _intro != null) return;
            float dt = Time.unscaledDeltaTime;
            _elapsed += dt;
            _frames++;
            _worstFrame = Mathf.Max(_worstFrame, dt * 1000f);
            if (_elapsed < 3f) return;
            Log.Info($"[ScrapPerf] fps={_frames / _elapsed:F1} maxFrameMs={_worstFrame:F1} " +
                     $"picks={_picks} maxPickMs={_pickMs:F2} maxBounceMs={_bounceMs:F2} maxSettleMs={_settleMs:F2}");
            _frames = _picks = 0;
            _elapsed = _worstFrame = _pickMs = _bounceMs = _settleMs = 0f;
        }
#endif

        private void Update()
        {
            if (_boardReady && _hasSlotLayout && _round != null)
                _root.UpdateSlotWarning(_round.Slots.Count);
            if (_boardReady && !_usingTool) GameManager.Instance.CacheManager.FlushIfDue();
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            ReportPerformance();
#endif
            if (!_boardReady || _waitingForIntro || _intro != null || !_hasSlotLayout || !_hasBinLayout ||
                !_game.IsGameRunning || UIInteractionLock.IsLocked || _usingTool ||
                GameModule.UI.HasWindow<UISetting>() || GameModule.UI.HasWindow<UIEnergy>() ||
                GameModule.UI.HasWindow<UIGM>()) return;
            if (_round.State != ScrapRoundState.Playing) return;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (_reportInput)
            {
                _reportInput = false;
                EntryPerf.Report(_pieces.Count);
            }
#endif
            if (_animation == null && _queuedBox >= 0)
            {
                int box = _queuedBox;
                _queuedBox = -1;
                PickBox(box);
            }
            if (Input.touchCount == 0)
            {
                if (Input.GetMouseButtonDown(0)) PickAt(Input.mousePosition);
                return;
            }
            for (int n = 0; n < Input.touchCount && _round.State == ScrapRoundState.Playing; n++)
            {
                Touch touch = Input.GetTouch(n);
                if (touch.phase == TouchPhase.Began) PickAt(touch.position);
            }
        }

        private void PickAt(Vector2 screen)
        {
            Ray ray = _camera.ScreenPointToRay(screen);
            if (!new Plane(Vector3.forward, _root.ScrapContent.position).Raycast(ray, out float distance)) return;
            Vector2 world = ray.GetPoint(distance);

            // 网格保持静止物件的绘制顺序。移动物件可能跨格，单独按当前姿态测试。
            var point = _root.ScrapContent.InverseTransformPoint(world);
            var cell = _cells[CellY(point.y) * GridSize + CellX(point.x)];
            int hit = int.MaxValue;
            if (cell != null)
            {
                foreach (int i in cell)
                {
                    var item = _pieces[i];
                    if (_round.Pieces[i].Collected || !item.Renderer.enabled || _movedPieces.Contains(i)) continue;
                    if (!item.Shape.Contains(item.InversePose.MultiplyPoint3x4(point))) continue;
                    hit = i;
                    break;
                }
            }
            foreach (int i in _movedPieces)
            {
                if (i >= hit || _round.Pieces[i].Collected) continue;
                var item = _pieces[i];
                if (item.Renderer.enabled && item.Contains(world)) hit = i;
            }
            if (hit != int.MaxValue) Collect(hit);
        }

        private void Collect(int index)
        {
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            double start = Time.realtimeSinceStartupAsDouble;
#endif
            if (_pieces[index].IsBox)
            {
                // HUD 只有一个宝箱飞行图标，不占用普通拾取通道。
                if (_animation == null) PickBox(index);
                else if (_queuedBox < 0) _queuedBox = index;
                return;
            }
            if (!_round.TryCollect(index, out int insertion)) return;
            // 在同一次输入中完成预占与三消。后续插入只操作保留下来的槽位。
            int match = _round.GetMatchStart();
            int[] group = null;
            if (match >= 0)
            {
                group = new int[ScrapRound.MatchCount];
                for (int i = 0; i < group.Length; i++) group[i] = _round.Slots[match + i];
            }
            _round.Settle();
            GameFeedback.Pick();
            var flying = _pieces[index];
            // 只接管被点中的节点，飞行从屏幕当前位置开始，移回道具使用逻辑落点。
            if (_movedPieces.Remove(index))
            {
                flying.Settling?.Kill(false);
                // 回弹按实际拾取点计算。该编号已经标记为已取，旧格中的引用不会再参与命中。
                CachePose(flying);
            }
            flying.StopBounce();
            var body = _pile[index];
            flying.BinPosition = body.Position;
            flying.BinRotation = Quaternion.Euler(0, 0, body.Angle);
            flying.BinScale = body.Scale;
            flying.BinOrder = flying.Renderer.sortingOrder;
            ReleaseSupports(new[] { index }, false);

            var sequence = DOTween.Sequence();
            _pickups.Add(sequence);
            BeginFlight(sequence, flying);
            var node = flying.Transform;
            sequence.Insert(0, node.DORotate(Vector3.zero, SlotArrival));
            const float liftTime = .055f;
            sequence.Insert(0, node.DOScale(node.localScale * 1.08f, liftTime).SetEase(Ease.OutQuad));
            sequence.Insert(liftTime, node.DOScale(_root.SlotIconSize / flying.Shape.Side, SlotArrival - liftTime)
                .SetEase(Ease.InOutSine));
            sequence.InsertCallback(.045f, () => BounceUncoveredPieces(index));
            if (group == null)
            {
                MoveToSlot(flying, _root.SlotCenter(insertion), SlotArrival);
                if (_round.State == ScrapRoundState.Playing)
                    sequence.InsertCallback(SlotArrival, GameFeedback.Slot);
            }
            else
            {
                // 抬起已锁定的三件，给后续飞行和补位让出槽位。
                var lift = Vector3.up * (_root.SlotIconSize * .85f);
                for (int i = 0; i < group.Length; i++)
                {
                    var member = _pieces[group[i]];
                    member.SlotMotion?.Kill(false);
                    sequence.Insert(0, member.Transform.DOMove(_root.SlotCenter(match + i) + lift, SlotArrival)
                        .SetEase(Ease.OutQuad));
                }
                AnimateClear(sequence, group, 0, _root.SlotCenter(match + 1) + lift);
            }
            int shifted = group == null ? insertion + 1 : match;
            for (int i = shifted; i < _round.Slots.Count; i++)
                MoveToSlot(_pieces[_round.Slots[i]], _root.SlotCenter(i), .15f);

            RecordRecycling(1, group != null);
            SaveBoard(defer: true);
            sequence.OnComplete(() =>
            {
                _pickups.Remove(sequence);
                FinishPickup();
            });
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            _picks++;
            _pickMs = Mathf.Max(_pickMs, (float)((Time.realtimeSinceStartupAsDouble - start) * 1000));
#endif
        }

        private static void MoveToSlot(PieceView item, Vector3 target, float duration)
        {
            // 插入或三消可能改变仍在飞行的物品目标。仅重定向位置，保留其旋转、缩放与回调。
            item.SlotMotion?.Kill(false);
            var motion = item.Transform.DOMove(target, duration).SetEase(Ease.OutQuad);
            item.SlotMotion = motion;
            motion.OnKill(() => { if (item.SlotMotion == motion) item.SlotMotion = null; });
        }

        private void BeginFlight(Sequence sequence, PieceView item)
        {
            item.Transform.SetParent(transform, true);
            item.Renderer.sortingOrder = 650;
            sequence.Insert(0f, item.Renderer.DOColor(Color.white, BrightnessDuration));
            if (item.Shadow != null)
            {
                sequence.Insert(0f, item.Shadow.DOFade(0f, 0.06f));
                sequence.InsertCallback(0.06f, () => item.Shadow.enabled = false);
            }
        }

        private void FlyIntoSlot(PieceView item, Vector3 target)
        {
            BeginFlight(_animation, item);
            // 下沉时保留桶内轮廓，起飞后才转正和缩小。
            const float dipTime = 0.11f;
            const float flightTime = 0.175f;
            var node = item.Transform;
            float side = _root.SlotIconSize;
            float dip = Mathf.Clamp(item.Shape.Side * node.lossyScale.x * 0.32f, side * 0.4f, side * 0.6f);
            _animation.Insert(0f, node.DOMoveY(node.position.y - dip, dipTime).SetEase(Ease.OutQuad));
            _animation.Insert(dipTime, node.DOMove(target, flightTime).SetEase(Ease.InOutSine));
            _animation.Insert(dipTime, node.DORotate(Vector3.zero, flightTime));
            _animation.Insert(dipTime, node.DOScale(side / item.Shape.Side, flightTime));
        }

        // 三件物品在同一点碰撞，共用一组发射器。
        private async UniTask PrepareBurstsAsync()
        {
            _burstHandle = GameModule.Resource.LoadAssetAsyncHandle<GameObject>("FX_ScrapClear");
            await _burstHandle.ToUniTask();
            if (this == null) return;
            if (!(_burstHandle.AssetObject is GameObject prefab))
            {
                Log.Warning($"消除粒子加载失败：{_burstHandle.LastError}");
                return;
            }
            var instance = Instantiate(prefab, transform, false);
            instance.name = "m_ClearRoot";
            foreach (var renderer in instance.GetComponentsInChildren<ParticleSystemRenderer>())
                renderer.sortingLayerID = _root.ScrapSortingLayer;
            _burstSystems = instance.GetComponentsInChildren<ParticleSystem>();
            // 预制体保留 Burst 方便预览，运行时按碰撞时机分色发射，避免自动重复喷发。
            foreach (var ps in _burstSystems)
            {
                var emission = ps.emission;
                emission.enabled = false;
            }
        }

        private void AnimateClear(Sequence sequence, IReadOnlyList<int> group, int start, Vector3 center)
        {
            float arrival = sequence.Duration();
            const float lift = 0.12f, gatherTime = 0.16f, squash = 0.06f;
            float gather = arrival + lift;
            float impact = gather + gatherTime;
            float side = _root.SlotIconSize;
            for (int i = 0; i < ScrapRound.MatchCount; i++)
            {
                var item = _pieces[group[start + i]];
                float scale = side / item.Shape.Side;
                var node = item.Transform;
                item.Renderer.sortingOrder = i == 1 ? 657 : 656;
                sequence.Insert(arrival, node.DOMoveY(center.y + side * 0.16f, lift).SetEase(Ease.OutQuad));
                sequence.Insert(arrival, node.DOScale(scale * 1.15f, lift).SetEase(Ease.OutBack));
                sequence.Insert(gather, node.DOMove(center, gatherTime).SetEase(Ease.InQuad));
                sequence.Insert(gather, node.DOScale(new Vector3(0.82f, 1.14f, 1f) * scale, gatherTime).SetEase(Ease.InQuad));
                sequence.Insert(impact, node.DOScale(new Vector3(1.2f, 0.76f, 1f) * scale, squash).SetEase(Ease.OutQuad));
            }
            string sprite = _pieces[group[start]].Shape.Sprite.name;
            sequence.InsertCallback(impact + squash, () =>
            {
                // 碰撞后直接用碎块替换图标。凑齐道具还要补位，不能等整段动画结束才隐藏。
                for (int i = 0; i < ScrapRound.MatchCount; i++)
                    _pieces[group[start + i]].Renderer.enabled = false;
                GameFeedback.Match();
                PlayBurst(center, side, sprite);
            });
        }

        private void PlayBurst(Vector3 center, float side, string sprite)
        {
            if (_burstSystems.Length == 0) return;
            Color tint = sprite switch
            {
                "apple" or "can-red" or "glass-red" or "scrap-extinguisher" or "scrap-sofa" => new Color32(251, 65, 37, 255),
                "scrap-tire" => new Color32(87, 94, 116, 255),
                "scrap-tv" or "scrap-fan" => new Color32(136, 170, 183, 255),
                "scrap-coat" => new Color32(135, 194, 115, 255),
                "scrap-case" or "glass-purple" => new Color32(179, 72, 218, 255),
                "can-blue" => new Color32(37, 129, 255, 255),
                "pet" => new Color32(92, 203, 255, 255),
                "glass-green" => new Color32(133, 212, 37, 255),
                "peel" or "corn" or "can-yellow" or "scrap-jerrycan" => new Color32(255, 196, 22, 255),
                "bowl" => new Color32(255, 240, 209, 255),
                "safe-large" or "safe-small" => new Color32(147, 169, 193, 255),
                _ => new Color32(229, 146, 65, 255)
            };
            var root = _burstSystems[0].transform.parent;
            root.position = center;
            root.localScale = Vector3.one * (1.4f * side / transform.lossyScale.x);
            Color accent = sprite switch
            {
                "can-red" or "can-blue" or "can-yellow" => new Color32(190, 202, 211, 255),
                "pet" => new Color32(29, 125, 238, 255),
                "apple" or "corn" => new Color32(255, 227, 162, 255),
                _ => Color.Lerp(tint, Color.white, 0.32f)
            };
            Color light = sprite.StartsWith("can-", System.StringComparison.Ordinal)
                ? Color.white : Color.Lerp(tint, Color.white, 0.6f);
            foreach (var ps in _burstSystems)
            {
                // 只追加新粒子。运动、重力、翻滚和淡出由 World 空间的粒子系统负责。
                var burst = ps.emission.GetBurst(0).count;
                int count = Mathf.RoundToInt(burst.Evaluate(0f, Random.value));
                int secondary = Mathf.RoundToInt(count * 0.2f);
                int highlights = Mathf.RoundToInt(count * 0.15f);
                if (ps.isStopped) ps.Play(false);
                EmitChips(ps, tint, count - secondary - highlights);
                EmitChips(ps, accent, secondary);
                EmitChips(ps, light, highlights);
            }
        }

        private static void EmitChips(ParticleSystem ps, Color color, int count)
        {
            if (count > 0)
                ps.Emit(new ParticleSystem.EmitParams { startColor = color }, count);
        }

        private void BounceUncoveredPieces(int removed)
        {
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            double start = Time.realtimeSinceStartupAsDouble;
#endif
            // 按补位终点预测露出面积，避免给马上又会被盖住的物件播放回弹。
            var candidates = _bounceCandidates;
            candidates.Clear();
            var taken = _pieces[removed];
            // 网格保留补位前的局部姿态。检查落点邻居时还要补上从别的格子滑入的物件。
            _neighbors.Clear();
            Gather(taken.CellBounds);
            _uncovered.Clear();
            foreach (int i in _neighbors)
                if (i > removed && i < _round.OrdinaryCount && !_round.Pieces[i].Collected &&
                    taken.CellBounds.Overlaps(_pieces[i].CellBounds)) _uncovered.Add(i);

            foreach (int i in _uncovered)
            {
                var piece = _pieces[i];
                int revealed = 0;
                bool exposed = true;
                _nearby.Clear();
                _neighbors.Clear();
                Gather(piece.RestBounds);
                foreach (int moved in _movedPieces) _neighbors.Add(moved);
                foreach (int j in _neighbors)
                    if (j < i && !_round.Pieces[j].Collected && piece.RestBounds.Overlaps(_pieces[j].RestBounds))
                        _nearby.Add(_pieces[j]);
                var finalPose = _movedPieces.Contains(i) ? piece.LandingPose : piece.LocalPose;
                var toTaken = taken.InversePose * piece.LocalPose;
                foreach (Vector2 sample in piece.Shape.Samples)
                {
                    bool inside = taken.Shape.CoversSample(toTaken.MultiplyPoint3x4(sample));
                    if (!inside && !exposed) continue;
                    if (IsCoveredAtRest(finalPose.MultiplyPoint3x4(sample))) exposed = false;
                    else if (inside) revealed++;
                }
                int samples = piece.Shape.Samples.Length;
                if (revealed < 2 || revealed < samples * 0.10f) continue;
                Vector2 size = piece.Shape.Sprite.bounds.size * piece.Transform.localScale.x;
                candidates.Add((piece, revealed * size.x * size.y, exposed));
            }
            candidates.Sort((a, b) => b.area.CompareTo(a.area));
            for (int i = 0; i < Mathf.Min(2, candidates.Count); i++)
            {
                var candidate = candidates[i];
                if (candidate.piece.Settling != null)
                    candidate.piece.BounceAfterSlide = true;
                else
                    PlayBounce(candidate.piece, candidate.exposed ? 0.06f : 0.03f, 0.02f + i * 0.025f);
            }
            _nearby.Clear();
            candidates.Clear();
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            _bounceMs = Mathf.Max(_bounceMs, (float)((Time.realtimeSinceStartupAsDouble - start) * 1000));
#endif
        }

        private bool IsCoveredAtRest(Vector2 point)
        {
            foreach (var above in _nearby)
            {
                if (!above.RestBounds.Contains(point)) continue;
                if (above.Shape.CoversSample(above.RestInverse.MultiplyPoint3x4(point))) return true;
            }
            return false;
        }

        private static void PlayBounce(PieceView piece, float amplitude, float delay)
        {
            switch (piece.Shape.Sprite.name)
            {
                case "glass-red":
                case "glass-green":
                case "bowl":
                case "chopsticks":
                    amplitude *= 0.55f;
                    break;
                case "can-red":
                case "can-yellow":
                case "can-blue":
                case "corn":
                    amplitude *= 0.8f;
                    break;
            }
            piece.Bounce?.Kill();
            Transform visual = piece.Renderer.transform;
            var bounce = DOTween.Sequence();
            piece.Bounce = bounce;
            bounce.AppendInterval(delay);
            bounce.Append(visual.DOScale(1f + amplitude, 0.09f).SetEase(Ease.OutQuad));
            bounce.Append(visual.DOScale(1f, 0.13f).SetEase(Ease.InOutSine));
            bounce.OnKill(() => piece.Bounce = null);
        }

        // 只有道具选取时才采样可见性，普通点击仍按当前轮廓命中。
        private int VisibilityRank(int index)
        {
            var item = _pieces[index];
            if (item.Blockers == 0) return 0;
            _neighbors.Clear();
            Gather(item.CellBounds);
            foreach (var sample in item.Shape.Samples)
            {
                Vector2 point = item.LocalPose.MultiplyPoint3x4(sample);
                bool visible = true;
                foreach (int i in _neighbors)
                {
                    if (i >= index || _round.Pieces[i].Collected) continue;
                    var above = _pieces[i];
                    if (!above.CellBounds.Contains(point) || !above.Covered.Contains(item)) continue;
                    if (!above.Shape.CoversSample(above.InversePose.MultiplyPoint3x4(point))) continue;
                    visible = false;
                    break;
                }
                if (visible) return 1;
            }
            return 2;
        }

        // 仅互斥道具需要整体收尾；普通拾取不触碰其他节点的补位动画。
        private void FinishSettling()
        {
            if (!_occlusionDirty) return;
            foreach (int index in _movedPieces) _pieces[index].Settling?.Complete();
            RefreshAfterSettling();
        }

        // 生成和续局都先建立局部坐标快照。此时棋盘仍隐藏，开场动画只读取最终落点。
        private async UniTask PreparePileAsync(ScrapRound round, bool arrange, double until)
        {
            var bodies = new SupportBody[_pieces.Count];
            using (EntryPerf.Sample(EntryPerf.Stage.PrepareBodies))
            {
                for (int i = 0; i < bodies.Length; i++)
                {
                    var view = _pieces[i];
                    var model = _round.Pieces[i];
                    var tr = view.Transform;
                    var body = bodies[i] = new SupportBody
                    {
                        Shape = view.Shape.Overlap, Name = view.Shape.Name, Large = view.IsLarge, Active = !model.Collected,
                        Depth = model.IsBox ? _layouts.Length - 1 : model.CurrentLayer,
                        Position = model.Collected ? view.BinPosition : tr.localPosition,
                        Scale = model.Collected ? view.BinScale : tr.localScale.x
                    };
                    body.Rotate(model.Collected ? view.BinRotation.eulerAngles.z : tr.localEulerAngles.z);
                }
                _pile = new ScrapPile(bodies, _round.OrdinaryCount, _layouts, _root);
            }
            if (!arrange)
            {
                using (EntryPerf.Sample(EntryPerf.Stage.ArrangePile)) _pile.MeasureAll();
                LoadStatus.Done = round.OrdinaryCount;
                return;
            }
            int next = round.OrdinaryCount - 1;
            while (next >= 0)
            {
                if (Time.realtimeSinceStartupAsDouble >= until)
                {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                    EntryPerf.PileYields++;
#endif
                    double waitStart = Time.realtimeSinceStartupAsDouble;
                    await UniTask.NextFrame();
                    if (!this || _round != round) return;
                    LoadStatus.RecordWait(waitStart);
                    until = SliceEnd();
                }
                using (EntryPerf.Sample(EntryPerf.Stage.ArrangePile))
                {
                    do
                    {
                        int i = next--;
                        if (!bodies[i].Active) continue;
                        _pile.Arrange(i);
                        var body = CommitDepth(i);
                        var view = _pieces[i];
                        view.Transform.localPosition = body.Position;
                        view.Transform.localScale = Vector3.one * body.Scale;
                        if (view.Shadow != null) view.SyncShadow();
                    } while (next >= 0 && Time.realtimeSinceStartupAsDouble < until);
                    LoadStatus.Done = round.OrdinaryCount - next - 1;
                }
            }
        }

        private SupportBody CommitDepth(int index)
        {
            var body = _pile[index];
            _round.Pieces[index].CurrentLayer = body.Depth;
            _pieces[index].Area = _layouts[body.Depth].area;
            return body;
        }

        private void ReleaseSupports(IReadOnlyList<int> removed, bool bounce = true)
        {
            foreach (int index in removed)
            {
                var taken = _pieces[index];
                taken.Brightness?.Kill();
                foreach (var below in taken.Covered)
                {
                    if (_round.Pieces[below.Index].Collected) continue;
                    below.Blockers--;
                    RefreshBrightness(below);
                }
            }
            _occlusionDirty = true;
            _pile.Release(removed, _falling);
            foreach (int i in _falling) AnimateLanding(i);
            if (!bounce) return;
            foreach (int index in removed)
            {
                var item = _pieces[index];
                if (!item.IsBox) BounceUncoveredPieces(index);
            }
        }

        private static float BounceWeight(PieceView piece)
        {
            switch (piece.Shape.Sprite.name)
            {
                case "scrap-coat":
                case "scrap-bear":
                case "scrap-sofa": return .2f;
                default: return piece.IsLarge ? .5f : 1f;
            }
        }

        private void AnimateLanding(int index)
        {
            var piece = _pieces[index];
            var body = CommitDepth(index);
            // 同一物件再次失去支撑时，从当前姿态续落，不跳到旧落点。
            bool redirect = piece.Settling != null;
            piece.Settling?.Kill(false);
            var tr = piece.Transform;
            var rotation = Quaternion.Euler(0, 0, body.Angle);
            var scale = Vector3.one * body.Scale;
            piece.StopBounce();
            piece.BounceAfterSlide = body.Dropped;
            piece.LandingPose = Matrix4x4.TRS(body.Position, rotation, scale);
            piece.RestBounds = piece.Shape.ProjectBounds(piece.LandingPose);
            piece.RestInverse = piece.LandingPose.inverse;
            _movedPieces.Add(index);

            // 下层先动，落地前加速；轻微滑动不额外弹跳。
            float duration = _root.FallDuration * (piece.IsLarge ? 1.18f : .92f);
            if (!body.Dropped) duration *= .75f;
            var motion = DOTween.Sequence();
            piece.Settling = motion;
            if (!redirect && body.Wave > 0) motion.AppendInterval(Mathf.Min(body.Wave, 3) * _root.ChainDelay);
            motion.Append(tr.DOLocalMove(body.Position, duration).SetEase(body.Dropped ? Ease.InQuad : Ease.OutSine));
            motion.Join(tr.DOLocalRotateQuaternion(rotation, duration).SetEase(Ease.InOutSine));
            motion.Join(tr.DOScale(scale, duration).SetEase(Ease.InQuad));
            if (piece.Shadow != null) motion.OnUpdate(piece.SyncShadow);
            motion.OnKill(() => { if (piece.Settling == motion) piece.Settling = null; });
        }

#if UNITY_EDITOR
        private void OnDrawGizmos()
        {
            if (!_boardReady || _pile == null || !_root || !_root.ShowSupports) return;
            var color = Gizmos.color;
            Gizmos.color = Color.cyan;
            for (int i = 0; i < _round.OrdinaryCount; i++)
            {
                if (!_pile[i].Active) continue;
                foreach (int j in _pile[i].Supports)
                    Gizmos.DrawLine(_pieces[i].Transform.position, _pieces[j].Transform.position);
            }
            Gizmos.color = color;
        }
#endif

        private void RefreshMovedOcclusion(int moved)
        {
            // 旧邻居负责解除遮挡，新邻居负责建立关系。另一件也在移动时由后更新的一方校正。
            var item = _pieces[moved];
            _neighbors.Clear();
            Gather(item.CellBounds, moved);
            IndexPiece(item);
            Gather(item.CellBounds);
            foreach (int i in _neighbors)
            {
                if (i == moved || _round.Pieces[i].Collected) continue;
                var above = _pieces[Mathf.Min(i, moved)];
                var below = _pieces[Mathf.Max(i, moved)];
                bool overlaps = above.CellBounds.Overlaps(below.CellBounds) && Touches(above, below);
                if (overlaps == above.Covered.Contains(below)) continue;
                if (overlaps) { above.Covered.Add(below); below.Blockers++; }
                else { above.Covered.Remove(below); below.Blockers--; }
                RefreshBrightness(below);
            }
        }

        private bool _usingTool;

        internal bool CanUseTool(ScrapRound round, ScrapTool tool) =>
            _boardReady && _hasSlotLayout && _hasBinLayout && round != null && _round == round &&
            !Busy && _queuedBox < 0 && round.CanUse(tool);

        internal void UseTool(ScrapTool tool)
        {
            FinishSettling();
            GameFeedback.Tool(tool);
            _usingTool = true;
            _occlusionDirty = false;
            _movedPieces.Clear();
            for (int i = 0; i < _pieces.Count; i++)
            {
                if (_round.Pieces[i].Collected) continue;
                var item = _pieces[i];
                item.Settling?.Kill();
                item.Brightness?.Kill();
                item.StopBounce();
            }

            if (tool == ScrapTool.Shuffle)
            {
                ShuffleAsync(_round).Forget();
                return;
            }
            _animation = DOTween.Sequence();
            if (tool == ScrapTool.Remove)
            {
                var returned = _round.ReturnToBin();
                returned.Sort();
                for (int n = returned.Count - 1; n >= 0; n--)
                {
                    int index = returned[n];
                    var item = _pieces[index];
                    _pile[index].Active = true;
                    if (_pile.Measure(index, true) < _root.MinSupport) _pile.Arrange(index);
                    var body = CommitDepth(index);
                    item.BinPosition = body.Position;
                    item.BinScale = body.Scale;
                    item.Transform.SetParent(_root.ScrapContent, true);
                    _animation.Join(item.Transform.DOLocalMove(item.BinPosition, 0.29f).SetEase(Ease.OutQuad));
                    _animation.Join(item.Transform.DOLocalRotateQuaternion(item.BinRotation, 0.29f));
                    _animation.Join(item.Transform.DOScale(item.BinScale, 0.29f));
                }
            }
            else if (tool == ScrapTool.Collect)
            {
                int picked = AnimateCollectTool();
                _animation.OnComplete(() =>
                {
                    RecordRecycling(picked, true);
                    FinishTool();
                });
                return;
            }
            _animation.OnComplete(FinishTool);
        }

        private struct ShuffleMove
        {
            public PieceView Item;
            public Vector3 From, To;
            public Quaternion Rotation, Target;
            public float Scale, EndScale;
        }

        private readonly List<ShuffleMove> _moves = new List<ShuffleMove>();
        private readonly List<Vector2> _smallPositions = new List<Vector2>();
        private readonly List<Vector2> _largePositions = new List<Vector2>();

        private static void MixPositions(List<Vector2> points)
        {
            for (int i = points.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i);
                (points[i], points[j]) = (points[j], points[i]);
            }
        }

        private async UniTask ShuffleAsync(ScrapRound round)
        {
            _moves.Clear();
            _smallPositions.Clear();
            _largePositions.Clear();
            for (int i = round.OrdinaryCount - 1; i >= 0; i--)
            {
                if (round.Pieces[i].Collected) continue;
                var item = _pieces[i];
                var points = item.IsLarge ? _largePositions : _smallPositions;
                points.Add(Rect.PointToNormalized(item.Area, _pile[i].Position));
            }
            MixPositions(_smallPositions);
            MixPositions(_largePositions);
            if (_smallPositions.Count == 1 && _largePositions.Count == 1)
                (_smallPositions[0], _largePositions[0]) = (_largePositions[0], _smallPositions[0]);

#if DEVELOPMENT_BUILD || UNITY_EDITOR
            double start = Time.realtimeSinceStartupAsDouble;
            int firstFrame = Time.frameCount;
#endif
            int small = 0, large = 0;
            double until = Time.realtimeSinceStartupAsDouble + .002;
            // 自底向上处理，已确定的支撑不会再变。只修复不稳定落点。
            for (int i = round.OrdinaryCount - 1; i >= 0; i--)
            {
                if (round.Pieces[i].Collected) continue;
                var item = _pieces[i];
                var body = _pile[i];
                var tr = item.Transform;
                var point = item.IsLarge ? _largePositions[large++] : _smallPositions[small++];
                _pile.PlaceShuffled(i, Rect.NormalizedToPoint(item.Area, point),
                    item.IsLarge ? Random.Range(-22f, 22f) : Random.Range(-165f, 165f));
                CommitDepth(i);
                _moves.Add(new ShuffleMove
                {
                    Item = item, From = tr.localPosition, To = body.Position,
                    Rotation = tr.localRotation, Target = Quaternion.Euler(0, 0, body.Angle),
                    Scale = tr.localScale.x, EndScale = body.Scale
                });
                if (Time.realtimeSinceStartupAsDouble < until) continue;
                await UniTask.NextFrame();
                if (!this || _round != round || !_usingTool) return;
                until = Time.realtimeSinceStartupAsDouble + .002;
            }
            _animation = DOTween.Sequence();
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            Log.Info($"[ScrapPerf] shuffleCount={_moves.Count} layoutWallMs={(Time.realtimeSinceStartupAsDouble-start)*1000:F1} yields={Time.frameCount-firstFrame}");
#endif
            _animation.Append(DOVirtual.Float(0, 1, .36f, ApplyShuffle).SetEase(Ease.InOutSine));
            _animation.OnComplete(() => FinishTool(true));
        }

        private void ApplyShuffle(float t)
        {
            foreach (var move in _moves)
            {
                var pos = Vector3.LerpUnclamped(move.From, move.To, t);
                var rot = Quaternion.LerpUnclamped(move.Rotation, move.Target, t);
                float scale = Mathf.LerpUnclamped(move.Scale, move.EndScale, t);
                var tr = move.Item.Transform;
                tr.SetLocalPositionAndRotation(pos, rot);
                tr.localScale = Vector3.one * scale;
                var shadow = move.Item.Shadow.transform;
                shadow.SetLocalPositionAndRotation(pos + new Vector3(.04f, -.07f, 0) * scale, rot);
                shadow.localScale = Vector3.one * scale;
            }
        }

        private int AnimateCollectTool()
        {
            // CompleteGroup 立即结算，保留原槽位以区分已入槽和从桶中补来的物件。
            var before = new List<int>(_round.Slots);
            var group = _round.CompleteGroup(VisibilityRank);
            int existing = before.Count - _round.Slots.Count;
            ReleaseSupports(group.GetRange(existing, group.Count - existing));
            int first = existing == 0 ? (ScrapRound.SlotCount - ScrapRound.MatchCount) / 2
                : Mathf.Min(before.IndexOf(group[0]), ScrapRound.SlotCount - ScrapRound.MatchCount);
            int end = first + ScrapRound.MatchCount;
            bool crowded = _round.Slots.Count + ScrapRound.MatchCount > ScrapRound.SlotCount;

            for (int i = first; i < _round.Slots.Count; i++)
            {
                var item = _pieces[_round.Slots[i]];
                if (!crowded)
                {
                    _animation.Insert(0f, item.Transform.DOMove(_root.SlotCenter(i + ScrapRound.MatchCount),
                        SlotArrival).SetEase(Ease.OutQuad));
                }
                else
                {
                    // 槽位不足时，仅让被占位的物件暂时下移，避免挤出屏幕。
                    int slot = before.IndexOf(_round.Slots[i]);
                    if (slot >= end) continue;
                    var offset = Vector3.down * (_root.SlotIconSize * 0.96f);
                    _animation.Insert(0f, item.Transform.DOMove(_root.SlotCenter(slot) + offset, 0.16f));
                    _animation.Insert(0f, item.Transform.DOScale(item.Transform.localScale * 0.65f, 0.16f));
                }
            }

            // 从右端补齐时，槽内已有的一件或一对都保持原位，空位从左侧填入。
            if (existing > 0 && before.IndexOf(group[0]) > first)
            {
                int left = before.IndexOf(group[0]) - first;
                var incoming = group.GetRange(existing, left);
                group.RemoveRange(existing, left);
                group.InsertRange(0, incoming);
            }
            for (int i = 0; i < group.Count; i++)
                if (!before.Contains(group[i]))
                    FlyIntoSlot(_pieces[group[i]], _root.SlotCenter(first + i));

            AnimateClear(_animation, group, 0, _root.SlotCenter(first + 1));
            if (first < _round.Slots.Count)
                SlideSlots(_animation, first, 0.15f, _animation.Duration());
            return group.Count - existing;
        }

        private void FinishTool() => FinishTool(false);

        private void FinishTool(bool shuffled)
        {
            _animation = null;
            _usingTool = false;
            for (int i = 0; i < _pieces.Count; i++)
            {
                if (_round.Pieces[i].Collected) continue;
                var item = _pieces[i];
                if (item.BinOrder != 0)
                {
                    item.Renderer.sortingOrder = item.BinOrder;
                    item.BinOrder = 0;
                }
                if (item.Shadow == null) continue;
                if (!shuffled) item.SyncShadow();
                item.Shadow.enabled = true;
                item.Shadow.color = ShadowTint;
            }
            CacheOcclusion();
            if (!shuffled)
            {
                _pile.MeasureAll();
            }
            _moves.Clear();
            if (_layoutDirty) OnSlotLayout(_slotLayout);
            SettleWithFeedback(true);
            SaveBoard();
            GameEvent.Send(EventDefine.Event_ScrapRoundChanged);
        }

        private void SlideSlots(Sequence sequence, int start, float duration, float delay = 0f)
        {
            for (int i = start; i < _round.Slots.Count; i++)
            {
                PieceView item = _pieces[_round.Slots[i]];
                sequence.Insert(delay, item.Transform.DOMove(_root.SlotCenter(i), duration).SetEase(Ease.OutQuad));
                sequence.Insert(delay, item.Transform.DORotate(Vector3.zero, duration));
                sequence.Insert(delay, item.Transform.DOScale(_root.SlotIconSize / item.Shape.Side, duration));
            }
        }

        // 入槽或凑齐成功后随棋盘一起存档，订单失败不回退进度。
        private static void RecordRecycling(int picked, bool matched)
        {
            var daily = GameManager.Instance.Collection.daily;
            daily.ResetIfNeeded(System.DateTime.Now);
            daily.recycled += picked;
            if (matched) daily.matches++;
        }

        private void SettleWithFeedback(bool tool = false)
        {
            var round = _round;
            if (tool) _game.SettleScrapTool();
            else _game.SettleScrap();
            if (round.State == ScrapRoundState.Won) GameFeedback.Finish(true);
            else if (round.State == ScrapRoundState.Full) GameFeedback.Finish(false);
        }

        private void FinishPickup()
        {
            // 逻辑已提交，等所有在途物件播完再弹出复活或结算。
            if (_round == null) return;
            if (!Animating)
            {
                if (_layoutDirty) OnSlotLayout(_slotLayout);
                if (_round.State != ScrapRoundState.Playing)
                {
                    _queuedBox = -1;
                    SettleWithFeedback();
                }
            }
            if (_round != null && (!Animating || _round.State == ScrapRoundState.Playing))
                GameEvent.Send(EventDefine.Event_ScrapRoundChanged);
        }

        private void CancelPickups()
        {
            _queuedBox = -1;
            foreach (var sequence in _pickups) sequence.Kill(false);
            _pickups.Clear();
            foreach (var piece in _pieces) piece.SlotMotion?.Kill(false);
        }

        private void OnSlotLayout(SlotViewLayoutData layout)
        {
            _slotLayout = layout;
            _hasSlotLayout = layout.Right.x > layout.Left.x && layout.Top.y > layout.Bottom.y;
            if (_round == null) return;
            if (!_hasSlotLayout)
            {
                UpdateVisibility();
                return;
            }
            _layoutDirty = Animating;
            if (_layoutDirty) return;
            _root.LayoutScrapSlots(layout);
            SnapSlots();
            UpdateVisibility();
        }

        private void SnapSlots()
        {
            // 恢复时已有槽位，布局事件可能早于精灵异步加载完成。
            if (_pieces.Count != _round.Pieces.Count) return;
            for (int i = 0; i < _round.Slots.Count; i++)
            {
                PieceView piece = _pieces[_round.Slots[i]];
                piece.Transform.position = _root.SlotCenter(i);
                piece.Transform.localScale = Vector3.one * (_root.SlotIconSize / piece.Shape.Side);
            }
        }

        private void OnBinLayout(ContentViewLayoutData layout)
        {
            _binLayout = layout;
            _hasBinLayout = layout.AvailableWidth > 0f && layout.AvailableHeight > 0f;
            if (_round == null) return;
            if (_hasBinLayout) _root.LayoutScrapBin(layout);
            UpdateVisibility();
        }

        private void UpdateVisibility()
        {
            bool visible = _boardReady && _hasSlotLayout && _hasBinLayout;
            _root.SetScrapVisible(_hasSlotLayout, _hasBinLayout, visible);
            if (visible && _waitingForIntro) PlayBoardIntro();
        }

        // 入场只按实际深度排时间，局部绘制顺序变化不会重复播放同一层。
        private void PlayBoardIntro()
        {
            _waitingForIntro = false;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            _reportInput = true;
            EntryPerf.IntroStarted();
#endif
            using var sample = EntryPerf.Sample(EntryPerf.Stage.Intro);
            LoadStatus.Enter(LoadStep.Intro);
            const float speed = 1.8f;
            const float layerInterval = .115f;
            const float waveTime = .10f;
            const float layerTime = .29f;
            const float bounceTime = .16f * speed;
            Vector2 halfArea = _root.ScrapArea * .5f;
            var items = new List<(PieceView view, float delay, float growTime, float alpha,
                Vector3 offset, float bounce)>(_pieces.Count);
            int deepest = 0;
            foreach (var piece in _round.Pieces) deepest = Mathf.Max(deepest, piece.CurrentLayer);
            var delays = new float[deepest + 1];
            foreach (var piece in _round.Pieces)
                if (!piece.Collected) delays[piece.CurrentLayer] = layerInterval;
            float elapsedLayers = 0f;
            for (int layer = deepest; layer >= 0; layer--)
            {
                float interval = delays[layer];
                delays[layer] = elapsedLayers;
                elapsedLayers += interval;
            }
            float duration = 0f;
            for (int i = _pieces.Count - 1; i >= 0; i--)
            {
                var piece = _round.Pieces[i];
                if (piece.Collected) continue;
                float delay = delays[piece.CurrentLayer];

                // 随机量只在入场时采样一次，只作用于美术子节点，避免抖动和存档偏移。
                var view = _pieces[i];
                // 以桶口中心为起点，按横纵半径归一化，宽窄屏下都从中心向四周展开。
                Vector2 point = view.Transform.localPosition;
                float radius = Mathf.Clamp01(new Vector2(point.x / halfArea.x, point.y / halfArea.y).magnitude);
                float start = delay + radius * waveTime;
                float growTime = Mathf.Lerp(.145f, layerTime - waveTime, radius) * Random.Range(.92f, 1.08f);
                Vector3 offset = Random.insideUnitCircle * (view.Shape.Side * .055f);
                float bounce = Random.Range(.045f, .085f);
                duration = Mathf.Max(duration, start + growTime + bounceTime);
                view.Renderer.transform.localScale = Vector3.zero;
                var shadow = view.Shadow;
                items.Add((view, start, growTime, shadow != null ? shadow.color.a : 0f, offset, bounce));
                if (shadow != null)
                {
                    var color = shadow.color;
                    color.a = 0f;
                    shadow.color = color;
                }
            }
            if (items.Count == 0)
            {
                LoadStatus.Enter(LoadStep.Ready);
                return;
            }

            // 续局沿用分层展开和回弹，缩短等待时间，槽内物品保持原位。
            float seconds = _round.SavedLayout?.poses != null
                ? Mathf.Clamp(duration / speed, .25f, .3f)
                : Mathf.Min(duration / speed, .4f);
            _intro = DOVirtual.Float(0f, duration, seconds, time =>
            {
                foreach (var item in items)
                {
                    // 同层的存放顺序与距离无关，未到时间只跳过当前物品。
                    if (time < item.delay) continue;
                    float elapsed = time - item.delay;
                    float growth = Mathf.SmoothStep(0f, 1f, elapsed / item.growTime);
                    float scale = growth;
                    // 每件物品长到原尺寸后独立回弹，投影不跟着忽明忽暗。
                    if (elapsed >= item.growTime)
                    {
                        float t = (elapsed - item.growTime) / bounceTime;
                        if (time >= duration || t >= 1f) scale = 1f;
                        else if (t < .3f) scale = Mathf.SmoothStep(1f, 1f + item.bounce, t / .3f);
                        else if (t < .7f) scale = Mathf.SmoothStep(1f + item.bounce, 1f - item.bounce * .3f, (t - .3f) / .4f);
                        else scale = Mathf.SmoothStep(1f - item.bounce * .3f, 1f, (t - .7f) / .3f);
                    }
                    // 第一次弹到最高点时刚好归位，后续只做缩放。
                    var visual = item.view.Renderer.transform;
                    float drift = Mathf.SmoothStep(1f, 0f, elapsed / (item.growTime + bounceTime * .3f));
                    visual.localPosition = item.offset * drift;
                    visual.localScale = Vector3.one * scale;
                    var shadow = item.view.Shadow;
                    if (shadow == null) continue;
                    var color = shadow.color;
                    color.a = item.alpha * growth;
                    shadow.color = color;
                }
            }).SetEase(Ease.Linear).OnComplete(() =>
            {
                _intro = null;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                EntryPerf.IntroEnded();
#endif
                RefreshBoxHints();
                LoadStatus.Enter(LoadStep.Ready);
            });
        }

        public void Clear(bool keepLayout = false)
        {
            if (_root) _root.UpdateSlotWarning(0);
            LoadStatus.Reset();
            _waitingForSprites = null;
            _waitingForIntro = false;
            _intro?.Kill();
            _intro = null;
            foreach (var ps in _burstSystems)
                ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            _usingTool = false;
            _movedPieces.Clear();
            _occlusionDirty = false;
            CancelPickups();
            _animation?.Kill();
            _animation = null;
            _round = null;
            _pile = null;
            _snapshot = null;
            _boardReady = false;
            _layoutDirty = false;
            if (!keepLayout)
            {
                _hasSlotLayout = false;
                _hasBinLayout = false;
            }
            foreach (var item in _pieces)
            {
                item.Settling?.Kill();
                item.Brightness?.Kill();
                item.Bounce?.Kill();
                if (!item.IsBox)
                {
                    item.Transform.SetParent(_root.ScrapContent, false);
                    item.Renderer.enabled = item.Shadow.enabled = false;
                    item.Covered.Clear();
                    _pool.Push(item);
                    continue;
                }
                if (item.Shadow != null)
                {
                    item.Shadow.enabled = false;
                    Destroy(item.Shadow.gameObject);
                }
                item.Renderer.enabled = false;
                Destroy(item.Transform.gameObject);
            }
            _moves.Clear();
            _pieces.Clear();
            _root.SetScrapVisible(false, false, false);
        }

        private void OnDestroy()
        {
            GameEvent.RemoveEventListener<SlotViewLayoutData>(EventDefine.Event_SlotLayoutUpdate, OnSlotLayout);
            GameEvent.RemoveEventListener<ContentViewLayoutData>(EventDefine.Event_CharacterLayoutUpdate, OnBinLayout);
            CancelPickups();
            _animation?.Kill();
            foreach (var piece in _pieces)
            {
                piece.Settling?.Kill();
                piece.Brightness?.Kill();
                piece.Bounce?.Kill();
            }
            _round = null;
            _burstHandle?.Dispose();
        }
    }
}
