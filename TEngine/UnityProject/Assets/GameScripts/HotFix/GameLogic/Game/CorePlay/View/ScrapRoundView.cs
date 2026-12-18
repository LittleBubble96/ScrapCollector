using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using TEngine;
using UnityEngine;
using YooAsset;
using Ease = DG.Tweening.Ease;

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
            public Tween Brightness;
            public Tween Bounce;
            public Matrix4x4 LandingPose;
            public Matrix4x4 WorldToRest;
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

        private readonly Dictionary<int, AssetHandle> _assetHandles = new Dictionary<int, AssetHandle>();
        private readonly Dictionary<int, ScrapSpriteShape> _shapes = new Dictionary<int, ScrapSpriteShape>();
        private readonly List<PieceView> _pieces = new List<PieceView>();
        private readonly HashSet<int> _movedPieces = new HashSet<int>();
        private (Rect area, float scale)[] _layouts;
        private ScrapPile _pile;
        private readonly List<int> _falling = new List<int>();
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
        private int _queuedPick = -1;
        private AssetHandle _burstHandle;
        private ParticleSystem[] _burstSystems = System.Array.Empty<ParticleSystem>();
        private const float SlotArrival = 0.24f;

        public void Initialize(GameViewRoot root)
        {
            _root = root;
            GameEvent.AddEventListener<SlotViewLayoutData>(EventDefine.Event_SlotLayoutUpdate, OnSlotLayout);
            GameEvent.AddEventListener<ContentViewLayoutData>(EventDefine.Event_CharacterLayoutUpdate, OnBinLayout);
        }

        public void StartRound(CorePlayGamePlay game, ScrapRound round)
        {
            Clear(keepLayout: true);
            _game = game;
            _round = round;
            GameFeedback.ResetCombo();
            _waitingForIntro = true;
            _camera = Camera.main;
            if (_burstHandle == null) PrepareBurstsAsync().Forget();
            if (_hasSlotLayout) _root.LayoutScrapSlots(_slotLayout);
            if (_hasBinLayout) _root.LayoutScrapBin(_binLayout);
            CreateBoardAsync(round).Forget();
        }

        private async UniTask CreateBoardAsync(ScrapRound round)
        {
            var loading = new List<UniTask>();
            var ids = new HashSet<int>();
            foreach (var piece in round.Pieces)
            {
                if (ids.Add(piece.ElementId)) loading.Add(LoadShapeAsync(piece.ElementId));
            }
            await UniTask.WhenAll(loading);
            if (_round != round) return;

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
            var cells = new int[columns * rows];
            int usedCells = 0;

            for (int i = 0; i < round.OrdinaryCount; i++)
            {
                var piece = round.Pieces[i];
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
                int percent = ConfigSystem.Instance.Tables.TbScrapElement.Get(piece.ElementId).SizePercent;
                float ratio = percent * .01f * Random.Range(.95f, 1.05f);
                if (percent > 100) ratio = Mathf.Clamp(ratio, 1.5f, 2.8f);
                float side = Mathf.Min(size * ratio * layout.scale, area.x * .5f);
                CreatePiece(piece.ElementId, point, side, layout.area, 10 + 2 * (round.Pieces.Count - i), percent > 100);
            }

            PlaceBoxes(size * layouts[bottom].scale, layouts[bottom].area);
            if (round.SavedLayout?.poses != null)
            {
                RestoreLayout(round.SavedLayout.poses);
                PreparePile(false);
            }
            else
            {
                PreparePile(true);
                if (round.Remaining == round.OrdinaryCount) EnsurePlayableOpening();
            }
            CacheOcclusion();
            _boardReady = true;
            SaveBoard();
            UpdateVisibility();
        }

        // 试走一条无道具路径。优先补齐槽中已有的种类，找不到时拿最上面的一件。
        private void EnsurePlayableOpening(bool recheck = false)
        {
            int count = _round.OrdinaryCount;
            var poses = new Matrix4x4[count];
            var inverse = new Matrix4x4[count];
            var bounds = new Bounds[count];
            for (int i = 0; i < count; i++)
            {
                poses[i] = _pieces[i].Transform.localToWorldMatrix;
                inverse[i] = poses[i].inverse;
                bounds[i] = _pieces[i].Renderer.bounds;
            }
            bool Reachable(List<int> live, int at)
            {
                int index = live[at];
                foreach (var sample in _pieces[index].Shape.Samples)
                {
                    var world = poses[index].MultiplyPoint3x4(sample);
                    bool blocked = false;
                    for (int k = 0; k < at; k++)
                    {
                        int above = live[k];
                        if (!bounds[above].Contains(world)) continue;
                        if (!_pieces[above].Shape.Contains(inverse[above].MultiplyPoint3x4(world))) continue;
                        blocked = true;
                        break;
                    }
                    if (!blocked) return true;
                }
                return false;
            }

            var promoted = _round.PlanOpening(Reachable);
            if (promoted == null) return;
            // 调整顺序可能改变支撑关系。若重新落位后仍卡槽，采用仅取最上件也能完成的顺序。
            if (recheck)
            {
                promoted = _round.PlanOpening((_, __) => false);
                if (promoted == null) return;
            }
            _round.ApplyOpeningOrder(promoted);
            var views = _pieces.ToArray();
            for (int i = 0; i < count; i++)
            {
                var item = _pieces[i] = views[promoted[i]];
                item.Renderer.sortingOrder = 10 + 2 * (_pieces.Count - i);
                item.Shadow.sortingOrder = item.Renderer.sortingOrder - 1;
            }
            PreparePile(true, true);
            if (!recheck) EnsurePlayableOpening(true);
        }

        internal bool Busy => _animation != null || _usingTool || _waitingForIntro || _intro != null;
        internal void SaveBoard()
        {
            if (!_boardReady || _round == null || _round.State == ScrapRoundState.Won ||
                _round.InFlight || _usingTool) return;
            var cache = GameManager.Instance.CacheManager;
            if (cache.CacheData.collection.activeOrder == 0) return;
            var poses = new float[_pieces.Count * 4];
            for (int i = 0; i < _pieces.Count; i++)
            {
                var item = _pieces[i];
                bool inBin = !_round.Pieces[i].Collected;
                bool settling = inBin && item.Settling != null;
                Vector3 p = settling ? item.LandingPose.GetColumn(3) :
                    inBin ? item.Transform.localPosition : item.BinPosition;
                Quaternion rotation = settling ? item.LandingPose.rotation :
                    inBin ? item.Transform.localRotation : item.BinRotation;
                poses[4*i] = p.x;
                poses[4*i+1] = p.y;
                poses[4*i+2] = rotation.eulerAngles.z;
                poses[4*i+3] = settling ? item.LandingPose.lossyScale.x :
                    inBin ? item.Transform.localScale.x : item.BinScale;
            }
            cache.CacheData.collection.board = _round.Snapshot(poses);
            cache.Save();
        }

        private void RestoreLayout(float[] poses)
        {
            // 旧版存档只有普通垃圾的坐标，新加的容器保留初始落点。
            for (int i = 0; i < poses.Length / 4; i++)
            {
                var view = _pieces[i];
                var tr = view.Transform;
                if (!view.IsBox) view.Area = _layouts[_round.Pieces[i].CurrentLayer].area;
                tr.localPosition = new Vector3(poses[4*i], poses[4*i+1], 0);
                tr.localRotation = Quaternion.Euler(0, 0, poses[4*i+2]);
                tr.localScale = Vector3.one * poses[4*i+3];
                if (view.Shadow != null) view.SyncShadow();
                if (!_round.Pieces[i].Collected) continue;
                if (view.Shadow != null) view.Shadow.enabled = false;
                view.Renderer.enabled = false;
            }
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

        private async UniTask LoadShapeAsync(int id)
        {
            if (_shapes.ContainsKey(id)) return;
            if (!_assetHandles.TryGetValue(id, out var handle))
            {
                string asset = ConfigSystem.Instance.Tables.TbScrapElement.Get(id).ResourceName;
                handle = GameModule.Resource.LoadAssetAsyncHandle<Sprite>(asset);
                _assetHandles.Add(id, handle);
            }
            await handle.ToUniTask();
            if (this == null || _shapes.ContainsKey(id)) return;
            var sprite = handle.AssetObject as Sprite;
            if (sprite == null) throw new System.InvalidOperationException($"垃圾元素 {id} 的精灵无法加载：{handle.LastError}");
            _shapes.Add(id, new ScrapSpriteShape(sprite));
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

        private void CreatePiece(int id, Vector2 point, float size, Rect area, int sortOrder, bool large = false)
        {
            var shape = _shapes[id];
            var item = new GameObject($"Scrap {id}");
            Transform node = item.transform;
            node.SetParent(_root.ScrapContent, false);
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

            // 仅缩放美术子节点，拾取、遮挡和投影始终使用父节点的原尺寸。
            var renderer = new GameObject("Visual").AddComponent<SpriteRenderer>();
            renderer.transform.SetParent(node, false);
            renderer.sprite = shape.Sprite;
            renderer.sortingLayerID = _root.ScrapSortingLayer;
            renderer.sortingOrder = sortOrder;
            var view = new PieceView { Shape = shape, Renderer = renderer, Transform = node,
                Area = area, IsLarge = large, IsBox = _round.Pieces[_pieces.Count].IsBox };
            Sprite shadow = _root.FindScrapShadow(shape.Sprite.name);
            if (shadow == null && !view.IsBox) shadow = shape.Sprite;
            if (shadow != null)
            {
                view.Shadow = new GameObject($"Shadow {id}").AddComponent<SpriteRenderer>();
                view.Shadow.transform.SetParent(_root.ScrapContent, false);
                view.Shadow.sprite = shadow;
                view.Shadow.sortingLayerID = renderer.sortingLayerID;
                view.Shadow.sortingOrder = sortOrder - 1;
                view.Shadow.color = new Color(0.13f, 0.07f, 0.04f, 0.14f);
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

        private static bool Touches(PieceView above, PieceView below)
        {
            if (below.IsBox)
                return above.Shape.Intersects(below.Shape,
                    below.Transform.worldToLocalMatrix * above.Transform.localToWorldMatrix);
            return Overlaps(above,below) || Overlaps(below,above);
        }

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
            // UI 未就绪时保留原物，避免空序列导致本局无法操作。
            if (_animation.Duration() == 0)
            {
                _animation.Kill();
                _animation = null;
                item.Renderer.enabled = true;
                if (item.Shadow != null) item.Shadow.enabled = true;
                RefreshBoxHints();
                return;
            }
            GameFeedback.Pick();
            // 容器飞走即解除支撑。库存仍由原来的飞行完成回调结算。
            ReleaseSupports(new[] { index });
            _animation.OnComplete(() =>
            {
                _animation = null;
                if (!_round.TryPickBox(index))
                {
                    item.Renderer.enabled = true;
                    if (item.Shadow != null) item.Shadow.enabled = true;
                }
                CacheOcclusion();
                if (_layoutDirty) OnSlotLayout(_slotLayout);
                SettleWithFeedback();
                SaveBoard();
                GameEvent.Send(EventDefine.Event_ScrapRoundChanged);
            });
        }

        private void CacheOcclusion()
        {
            int index = 0;
            foreach (var piece in _pieces)
            {
                piece.Index = index++;
                piece.Brightness?.Kill();
                piece.Covered.Clear();
                piece.Blockers = 0;
            }
            for (int top = 0; top < _pieces.Count; top++)
            {
                if (_round.Pieces[top].Collected) continue;
                PieceView above = _pieces[top];
                for (int bottom = top + 1; bottom < _pieces.Count; bottom++)
                {
                    if (_round.Pieces[bottom].Collected) continue;
                    PieceView below = _pieces[bottom];
                    if (!above.Renderer.bounds.Intersects(below.Renderer.bounds)) continue;
                    if (!Touches(above,below)) continue;
                    above.Covered.Add(below);
                    below.Blockers++;
                }
            }
            for (int i = 0; i < _pieces.Count; i++)
                if (!_round.Pieces[i].Collected) _pieces[i].Renderer.color = TargetColor(_pieces[i]);
            RefreshBoxHints();
        }

        private static bool Overlaps(PieceView source, PieceView target)
        {
            foreach (Vector2 sample in source.Shape.Samples)
                if (target.Contains(source.Transform.TransformPoint(sample))) return true;
            return false;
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
        }

        private void Update()
        {
            if (!_boardReady || _waitingForIntro || _intro != null || !_hasSlotLayout || !_hasBinLayout ||
                !_game.IsGameRunning || UIInteractionLock.IsLocked || _usingTool ||
                GameModule.UI.HasWindow<UISetting>() || GameModule.UI.HasWindow<UIEnergy>() ||
                GameModule.UI.HasWindow<UIGM>()) return;
            if (_animation == null && _queuedPick >= 0)
            {
                int index = _queuedPick;
                _queuedPick = -1;
                Collect(index);
            }
            if (!TryGetPointer(out Vector2 screen)) return;

            Ray ray = _camera.ScreenPointToRay(screen);
            if (!new Plane(Vector3.forward, _root.ScrapContent.position).Raycast(ray, out float distance)) return;
            Vector2 world = ray.GetPoint(distance);

            // 列表从最上层开始，暗色露出的部分依然接受点击。
            for (int i = 0; i < _pieces.Count; i++)
            {
                if (_round.Pieces[i].Collected || !_pieces[i].Renderer.enabled || !_pieces[i].Contains(world)) continue;
                if (_animation == null) Collect(i);
                else if (_queuedPick < 0) _queuedPick = i;
                break;
            }
        }

        private static bool TryGetPointer(out Vector2 screen)
        {
            if (Input.touchCount > 0)
            {
                Touch touch = Input.GetTouch(0);
                screen = touch.position;
                return touch.phase == TouchPhase.Began;
            }
            screen = Input.mousePosition;
            return Input.GetMouseButtonDown(0);
        }

        private void Collect(int index)
        {
            FinishSettling();
            // 命中时已经从上往下检查了轮廓，容器只在完全露出时额外提示。
            if (_pieces[index].IsBox)
            {
                PickBox(index);
                return;
            }
            if (!_round.TryCollect(index, out int insertion)) return;
            GameFeedback.Pick();
            PieceView flying = _pieces[index];
            flying.StopBounce();
            flying.BinPosition = flying.Transform.localPosition;
            flying.BinRotation = flying.Transform.localRotation;
            flying.BinScale = flying.Transform.localScale.x;
            flying.BinOrder = flying.Renderer.sortingOrder;
            ReleaseSupports(new[] { index });

            _animation = DOTween.Sequence();
            FlyIntoSlot(flying, _root.SlotCenter(insertion));
            SlideSlots(_animation, insertion + 1, SlotArrival);
            int match = _round.GetMatchStart();
            if (match < 0 && _round.Slots.Count < ScrapRound.SlotCount)
                _animation.InsertCallback(SlotArrival, GameFeedback.Slot);
            if (match >= 0)
            {
                AnimateClear(_round.Slots, match, _root.SlotCenter(match + 1));
            }
            _animation.OnComplete(() => FinishCollection(match));
        }

        private void FlyIntoSlot(PieceView item, Vector3 target)
        {
            item.Transform.SetParent(transform, true);
            item.Renderer.sortingOrder = 650;
            _animation.Insert(0f, item.Renderer.DOColor(Color.white, BrightnessDuration));
            if (item.Shadow != null)
            {
                _animation.Insert(0f, item.Shadow.DOFade(0f, 0.06f));
                _animation.InsertCallback(0.06f, () => item.Shadow.enabled = false);
            }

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
                Debug.LogWarning($"消除粒子加载失败：{_burstHandle.LastError}");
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

        private void AnimateClear(IReadOnlyList<int> group, int start, Vector3 center)
        {
            float arrival = _animation.Duration();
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
                _animation.Insert(arrival, node.DOMoveY(center.y + side * 0.16f, lift).SetEase(Ease.OutQuad));
                _animation.Insert(arrival, node.DOScale(scale * 1.15f, lift).SetEase(Ease.OutBack));
                _animation.Insert(gather, node.DOMove(center, gatherTime).SetEase(Ease.InQuad));
                _animation.Insert(gather, node.DOScale(new Vector3(0.82f, 1.14f, 1f) * scale, gatherTime).SetEase(Ease.InQuad));
                _animation.Insert(impact, node.DOScale(new Vector3(1.2f, 0.76f, 1f) * scale, squash).SetEase(Ease.OutQuad));
            }
            string sprite = _pieces[group[start]].Shape.Sprite.name;
            _animation.InsertCallback(impact + squash, () =>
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
            // 按补位终点预测露出面积，避免给马上又会被盖住的物件播放回弹。
            var candidates = new List<(PieceView piece, float area, bool exposed)>();
            var taken = _pieces[removed];
            var content = _root.ScrapContent;
            for (int i = 0; i < _pieces.Count; i++)
            {
                if (_round.Pieces[i].Collected) continue;
                var other = _pieces[i];
                other.WorldToRest = other.Settling == null ? other.Transform.worldToLocalMatrix :
                    other.LandingPose.inverse * content.worldToLocalMatrix;
            }
            Bounds takenBounds = taken.Renderer.bounds;
            for (int i = removed + 1; i < _round.OrdinaryCount; i++)
            {
                var piece = _pieces[i];
                if (_round.Pieces[i].Collected || (piece.Bounce == null && !takenBounds.Intersects(piece.Renderer.bounds))) continue;
                int revealed = 0;
                int visible = 0;
                var currentPose = piece.Transform.localToWorldMatrix;
                var finalPose = piece.Settling == null ? currentPose : content.localToWorldMatrix * piece.LandingPose;
                foreach (Vector2 sample in piece.Shape.Samples)
                {
                    if (IsCoveredAtRest(i, finalPose.MultiplyPoint3x4(sample))) continue;
                    visible++;
                    if (taken.Contains(currentPose.MultiplyPoint3x4(sample))) revealed++;
                }
                int samples = piece.Shape.Samples.Length;
                if (revealed < 2 || revealed < samples * 0.10f) continue;
                Vector2 size = piece.Shape.Sprite.bounds.size * piece.Transform.localScale.x;
                candidates.Add((piece, revealed * size.x * size.y, visible == samples));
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
        }

        private bool IsCoveredAtRest(int index, Vector2 world)
        {
            for (int i = 0; i < index; i++)
            {
                if (_round.Pieces[i].Collected) continue;
                var above = _pieces[i];
                if (above.Shape.Contains(above.WorldToRest.MultiplyPoint3x4(world))) return true;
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
            foreach (var sample in item.Shape.Samples)
            {
                Vector2 point = item.Transform.TransformPoint(sample);
                bool visible = true;
                for (int i = 0; i < index; i++)
                {
                    if (_round.Pieces[i].Collected || !_pieces[i].Covered.Contains(item)) continue;
                    if (!_pieces[i].Contains(point)) continue;
                    visible = false;
                    break;
                }
                if (visible) return 1;
            }
            return 2;
        }

        // 快速连点时先收尾上一批位移，避免取消 tween 后把中间姿态存成落点。
        private void FinishSettling()
        {
            if (!_occlusionDirty) return;
            foreach (int index in _movedPieces) _pieces[index].Settling?.Complete();
            RefreshAfterSettling();
        }

        // 生成和续局都先建立局部坐标快照。此时棋盘仍隐藏，开场动画只读取最终落点。
        private void PreparePile(bool arrange, bool repairOnly = false)
        {
            var bodies = new ScrapPile.Body[_pieces.Count];
            for (int i = 0; i < bodies.Length; i++)
            {
                var view = _pieces[i];
                var model = _round.Pieces[i];
                var tr = view.Transform;
                var body = bodies[i] = new ScrapPile.Body
                {
                    Shape = view.Shape, Large = view.IsLarge, Active = !model.Collected,
                    Depth = model.IsBox ? _layouts.Length - 1 : model.CurrentLayer,
                    Position = model.Collected ? view.BinPosition : tr.localPosition,
                    Scale = model.Collected ? view.BinScale : tr.localScale.x
                };
                body.Rotate(model.Collected ? view.BinRotation.eulerAngles.z : tr.localEulerAngles.z);
            }
            _pile = new ScrapPile(bodies, _round.OrdinaryCount, _layouts, _root);
            for (int i = _round.OrdinaryCount - 1; i >= 0; i--)
            {
                if (!bodies[i].Active) continue;
                if (!arrange || repairOnly)
                {
                    float support = _pile.Measure(i, true);
                    if (!arrange || support >= _root.MinSupport) continue;
                }
                _pile.Arrange(i);
                var body = CommitDepth(i);
                var view = _pieces[i];
                view.Transform.localPosition = body.Position;
                view.Transform.localScale = Vector3.one * body.Scale;
                if (view.Shadow != null) view.SyncShadow();
            }
        }

        private ScrapPile.Body CommitDepth(int index)
        {
            var body = _pile[index];
            _round.Pieces[index].CurrentLayer = body.Depth;
            _pieces[index].Area = _layouts[body.Depth].area;
            return body;
        }

        private void ReleaseSupports(IReadOnlyList<int> removed)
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
            foreach (int index in removed)
                if (!_pieces[index].IsBox) BounceUncoveredPieces(index);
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
            var tr = piece.Transform;
            var rotation = Quaternion.Euler(0, 0, body.Angle);
            var scale = Vector3.one * body.Scale;
            piece.StopBounce();
            piece.BounceAfterSlide = body.Dropped;
            piece.LandingPose = Matrix4x4.TRS(body.Position, rotation, scale);
            _movedPieces.Add(index);

            // 下层先动，落地前加速；轻微滑动不额外弹跳。
            float duration = _root.FallDuration * (piece.IsLarge ? 1.18f : .92f);
            if (!body.Dropped) duration *= .75f;
            var motion = DOTween.Sequence();
            piece.Settling = motion;
            if (body.Wave > 0) motion.AppendInterval(Mathf.Min(body.Wave, 3) * _root.ChainDelay);
            motion.Append(tr.DOLocalMove(body.Position, duration).SetEase(body.Dropped ? Ease.InQuad : Ease.OutSine));
            motion.Join(tr.DOLocalRotateQuaternion(rotation, duration).SetEase(Ease.InOutSine));
            motion.Join(tr.DOScale(scale, duration).SetEase(Ease.InQuad));
            if (piece.Shadow != null) motion.OnUpdate(piece.SyncShadow);
            motion.OnKill(() => piece.Settling = null);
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
            for (int i = 0; i < _pieces.Count; i++)
            {
                if (i == moved || _round.Pieces[i].Collected) continue;
                var above = _pieces[Mathf.Min(i, moved)];
                var below = _pieces[Mathf.Max(i, moved)];
                bool mayOverlap = above.Bounce != null || below.Bounce != null ||
                    above.Renderer.bounds.Intersects(below.Renderer.bounds);
                bool overlaps = mayOverlap && Touches(above,below);
                if (overlaps == above.Covered.Contains(below)) continue;
                if (overlaps) { above.Covered.Add(below); below.Blockers++; }
                else { above.Covered.Remove(below); below.Blockers--; }
                RefreshBrightness(below);
            }
        }

        private bool _usingTool;

        internal bool CanUseTool(ScrapRound round, ScrapTool tool) =>
            _boardReady && _hasSlotLayout && _hasBinLayout && round != null && _round == round &&
            !Busy && _queuedPick < 0 && round.CanUse(tool);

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
            else
            {
                // 只交换桶内位置，不变更物件编号、槽位和已消除的组。
                var active = new List<PieceView>();
                for (int i = 0; i < _pieces.Count; i++)
                    if (!_round.Pieces[i].Collected && !_pieces[i].IsBox) active.Add(_pieces[i]);
                // 在各自区域内交换相对位置，避免跨层打乱后都挤到下层边缘。
                var positions = active.ConvertAll(item => Rect.PointToNormalized(item.Area, item.Transform.localPosition));
                for (int i = positions.Count - 1; i > 0; i--)
                {
                    int j = Random.Range(0, i);
                    (positions[i], positions[j]) = (positions[j], positions[i]);
                }
                // 先按绘制顺序从底部算完落点，再一次性播放打乱动画。
                for (int i = active.Count - 1; i >= 0; i--)
                {
                    var item = active[i];
                    var body = _pile[item.Index];
                    body.Position = Rect.NormalizedToPoint(item.Area, positions[i]);
                    body.Rotate(item.IsLarge ? Random.Range(-22f, 22f) : Random.Range(-165f, 165f));
                    _pile.Arrange(item.Index);
                    CommitDepth(item.Index);
                    _animation.Insert(0, item.Transform.DOLocalMove(body.Position, .36f).SetEase(Ease.InOutSine));
                    _animation.Insert(0, item.Transform.DOLocalRotate(Vector3.forward * body.Angle, .36f));
                    _animation.Insert(0, item.Transform.DOScale(body.Scale, .36f));
                }
                _animation.OnUpdate(() =>
                {
                    foreach (var item in active)
                        if (item.Shadow != null) item.SyncShadow();
                });
            }
            _animation.OnComplete(FinishTool);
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

            AnimateClear(group, 0, _root.SlotCenter(first + 1));
            if (first < _round.Slots.Count)
                SlideSlots(_animation, first, 0.15f, _animation.Duration());
            return group.Count - existing;
        }

        private void FinishTool()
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
                item.SyncShadow();
                item.Shadow.enabled = true;
                item.Shadow.color = new Color(0.13f, 0.07f, 0.04f, 0.24f);
            }
            CacheOcclusion();
            for (int i = 0; i < _round.OrdinaryCount; i++)
                if (_pile[i].Active) _pile.Measure(i, true);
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

        private void FinishCollection(int match)
        {
            RecordRecycling(1, match >= 0);
            SettleWithFeedback();
            SaveBoard();
            if (_round.State != ScrapRoundState.Playing) _queuedPick = -1;
            GameEvent.Send(EventDefine.Event_ScrapRoundChanged);
            if (_layoutDirty)
            {
                _root.LayoutScrapSlots(_slotLayout);
                _layoutDirty = false;
                SnapSlots();
            }

            _animation = null;
            if (match < 0 || match >= _round.Slots.Count) return;
            _animation = DOTween.Sequence();
            SlideSlots(_animation, match, 0.15f);
            _animation.OnComplete(() =>
            {
                _animation = null;
                if (_layoutDirty) OnSlotLayout(_slotLayout);
            });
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
            _layoutDirty = _animation != null;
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
            _root.SetScrapVisible(visible);
            if (visible && _waitingForIntro) PlayBoardIntro();
        }

        // 入场只按实际深度排时间，局部绘制顺序变化不会重复播放同一层。
        private void PlayBoardIntro()
        {
            _waitingForIntro = false;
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
            if (items.Count == 0) return;

            _intro = DOVirtual.Float(0f, duration, duration / speed, time =>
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
                RefreshBoxHints();
            });
        }

        public void Clear(bool keepLayout = false)
        {
            _waitingForIntro = false;
            _intro?.Kill();
            _intro = null;
            foreach (var ps in _burstSystems)
                ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            _usingTool = false;
            _movedPieces.Clear();
            _occlusionDirty = false;
            _queuedPick = -1;
            _animation?.Kill();
            _animation = null;
            _round = null;
            _pile = null;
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
                if (item.Shadow != null)
                {
                    item.Shadow.enabled = false;
                    Destroy(item.Shadow.gameObject);
                }
                item.Renderer.enabled = false;
                Destroy(item.Transform.gameObject);
            }
            _pieces.Clear();
            _root.SetScrapVisible(false);
        }

        private void OnDestroy()
        {
            GameEvent.RemoveEventListener<SlotViewLayoutData>(EventDefine.Event_SlotLayoutUpdate, OnSlotLayout);
            GameEvent.RemoveEventListener<ContentViewLayoutData>(EventDefine.Event_CharacterLayoutUpdate, OnBinLayout);
            _animation?.Kill();
            foreach (var piece in _pieces)
            {
                piece.Settling?.Kill();
                piece.Brightness?.Kill();
                piece.Bounce?.Kill();
            }
            _round = null;
            foreach (var handle in _assetHandles.Values) handle.Dispose();
            _burstHandle?.Dispose();
        }
    }
}
