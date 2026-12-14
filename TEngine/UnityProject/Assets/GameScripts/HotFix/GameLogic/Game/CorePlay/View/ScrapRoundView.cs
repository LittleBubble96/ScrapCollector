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
            public bool IsBox;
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
        private bool _brightnessDirty;
        private const float BrightnessDuration = 0.15f;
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

            // 每层使用相同网格，位置与角度各自抖动，使下层有露出且能被点到。
            int capacity = 0;
            foreach (var piece in round.Pieces)
            {
                if (piece.Layer != 0) break;
                capacity++;
            }
            Vector2 area = _root.ScrapArea;
            int columns = Mathf.CeilToInt(Mathf.Sqrt(capacity * area.x / area.y));
            int rows = Mathf.CeilToInt(capacity / (float)columns);
            Vector2 step = new Vector2(area.x / columns, area.y / rows);
            float size = Mathf.Min(step.x, step.y) * 1.16f;
            var cells = new int[columns * rows];
            int usedCells = 0;

            for (int i = 0; i < round.OrdinaryCount; i++)
            {
                var piece = round.Pieces[i];
                if (i == 0 || piece.Layer != round.Pieces[i - 1].Layer)
                {
                    for (int c = 0; c < cells.Length; c++) cells[c] = c;
                    usedCells = 0;
                }
                int choice = Random.Range(usedCells, cells.Length);
                int cell = cells[choice];
                cells[choice] = cells[usedCells++];
                var point = new Vector2((cell % columns + 0.5f) * step.x - area.x * 0.5f,
                    area.y * 0.5f - (cell / columns + 0.5f) * step.y);
                point += Random.insideUnitCircle * Mathf.Min(step.x, step.y) * 0.32f;
                float limitX = Mathf.Max(0f, area.x * 0.5f - size * 0.37f);
                float limitY = Mathf.Max(0f, area.y * 0.5f - size * 0.37f);
                point.x = Mathf.Clamp(point.x, -limitX, limitX);
                point.y = Mathf.Clamp(point.y, -limitY, limitY);
                CreatePiece(piece.ElementId, point, size * Random.Range(0.86f, 1.06f), 10 + 2 * (round.Pieces.Count - i));
            }

            PlaceBoxes(size,area);
            if (round.SavedLayout?.poses != null) RestoreLayout(round.SavedLayout.poses);
            CacheOcclusion();
            _boardReady = true;
            SaveBoard();
            UpdateVisibility();
        }

        internal bool Busy => _animation != null || _usingTool;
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
                poses[4*i+3] = inBin ? item.Transform.localScale.x : item.BinScale;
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

        private void CreatePiece(int id, Vector2 point, float size, int sortOrder)
        {
            var shape = _shapes[id];
            var item = new GameObject($"Scrap {id}");
            Transform node = item.transform;
            node.SetParent(_root.ScrapContent, false);
            node.localPosition = point;
            node.localRotation = Quaternion.Euler(0f, 0f, Random.Range(-165f, 165f));
            node.localScale = Vector3.one * (size / shape.Side);

            // 仅缩放美术子节点，拾取、遮挡和投影始终使用父节点的原尺寸。
            var renderer = new GameObject("Visual").AddComponent<SpriteRenderer>();
            renderer.transform.SetParent(node, false);
            renderer.sprite = shape.Sprite;
            renderer.sortingLayerID = _root.ScrapSortingLayer;
            renderer.sortingOrder = sortOrder;
            var view = new PieceView { Shape = shape, Renderer = renderer, Transform = node,
                IsBox = _round.Pieces[_pieces.Count].IsBox };
            Sprite shadow = _root.FindScrapShadow(shape.Sprite.name);
            if (shadow != null)
            {
                view.Shadow = new GameObject($"Shadow {id}").AddComponent<SpriteRenderer>();
                view.Shadow.transform.SetParent(_root.ScrapContent, false);
                view.Shadow.sprite = shadow;
                view.Shadow.sortingLayerID = renderer.sortingLayerID;
                view.Shadow.sortingOrder = sortOrder - 1;
                view.Shadow.color = new Color(0.13f, 0.07f, 0.04f, 0.24f);
                view.SyncShadow();
            }
            _pieces.Add(view);
        }

        // 在深层垃圾下选落点，优先选择彼此分开的格子，避免箱子堆在同一点。
        private void PlaceBoxes(float size, Vector2 area)
        {
            int start = _round.OrdinaryCount;
            for (int i = start; i < _round.Pieces.Count; i++)
            {
                var box = _round.Pieces[i];
                float side = size * (box.BoxId == 2 ? .92f : 1.18f);
                Vector2 limit = Vector2.Max(Vector2.zero,area * .5f - Vector2.one * (side * .61f));
                Vector2 best = Vector2.zero;
                float bestScore = -1f;
                for (int j = start/2; j < start; j++)
                {
                    Vector2 p = _pieces[j].Transform.localPosition;
                    p = Vector2.Max(-limit,Vector2.Min(p,limit));
                    float score = size * size * 2f;
                    for (int k = start; k < i; k++)
                        score = Mathf.Min(score,(p-(Vector2)_pieces[k].Transform.localPosition).sqrMagnitude);
                    score *= Random.Range(.8f,1.2f);
                    if (score <= bestScore) continue;
                    bestScore = score;
                    best = p;
                }
                CreatePiece(box.ElementId,best,side,10+2*(_round.Pieces.Count-i));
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
            for (int i = _round.OrdinaryCount; i < _pieces.Count; i++)
            {
                var item = _pieces[i];
                bool ready = !_round.Pieces[i].Collected && item.Blockers == 0;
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
            // 等待邻居滑动结束，遮挡缓存更新后再接受手动点击。
            if (_brightnessDirty || item.Blockers != 0 || _round.Pieces[index].Collected) return;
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
            _animation.OnComplete(() =>
            {
                _animation = null;
                if (!_round.TryPickBox(index,item.Blockers == 0))
                {
                    item.Renderer.enabled = true;
                    if (item.Shadow != null) item.Shadow.enabled = true;
                }
                CacheOcclusion();
                if (_layoutDirty) OnSlotLayout(_slotLayout);
                _game.SettleScrap();
                SaveBoard();
                GameEvent.Send(EventDefine.Event_ScrapRoundChanged);
            });
        }

        private void CacheOcclusion()
        {
            foreach (var piece in _pieces)
            {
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
            float shade = 1f - Mathf.Clamp(piece.Blockers, 0, 3) * (piece.IsBox ? .13f : .05f);
            return new Color(shade, shade, shade, 1f);
        }

        private void LateUpdate()
        {
            if (!_brightnessDirty || !_boardReady) return;
            // 等最后一个补位结束，同一帧内的拾取和移动共用一次亮度结算。
            foreach (int index in _movedPieces)
                if (_pieces[index].Settling != null) return;

            foreach (int index in _movedPieces)
                if (!_round.Pieces[index].Collected) RefreshMovedOcclusion(index);
            _movedPieces.Clear();
            _brightnessDirty = false;
            RefreshBoxHints();

            for (int i = 0; i < _pieces.Count; i++)
            {
                if (_round.Pieces[i].Collected) continue;
                var piece = _pieces[i];
                if (piece.BounceAfterSlide)
                {
                    piece.BounceAfterSlide = false;
                    if (piece.Blockers == 0) PlayBounce(piece, 0.04f, 0f);
                }
                Color target = TargetColor(piece);
                if (piece.Renderer.color == target) continue;
                piece.Brightness = piece.Renderer.DOColor(target, BrightnessDuration)
                    .SetEase(Ease.InOutSine).OnKill(() => piece.Brightness = null);
            }
        }

        private void Update()
        {
            if (!_boardReady || !_hasSlotLayout || !_hasBinLayout ||
                !_game.IsGameRunning || UIInteractionLock.IsLocked || _usingTool ||
                GameModule.UI.HasWindow<UISetting>()) return;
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
                if (_round.Pieces[i].Collected || !_pieces[i].Contains(world)) continue;
                if (_pieces[i].IsBox)
                {
                    // 不能排队点击尚未露出的箱子。
                    if (_animation == null) PickBox(i);
                    break;
                }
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
            if (!_round.TryCollect(index, out int insertion)) return;
            PieceView flying = _pieces[index];
            flying.StopBounce();
            flying.Settling?.Kill();
            flying.Settling = null;
            flying.BinPosition = flying.Transform.localPosition;
            flying.BinRotation = flying.Transform.localRotation;
            flying.BinScale = flying.Transform.localScale.x;
            flying.BinOrder = flying.Renderer.sortingOrder;
            // 打断旧渐变时保留当前颜色，下一次结算从这里继续。
            foreach (var piece in _pieces) piece.Brightness?.Kill();
            _brightnessDirty = true;
            SettleNeighbours(index);
            BounceUncoveredPieces(index);
            foreach (var below in flying.Covered)
                below.Blockers--;

            _animation = DOTween.Sequence();
            FlyIntoSlot(flying, _root.SlotCenter(insertion));
            SlideSlots(_animation, insertion + 1, SlotArrival);
            int match = _round.GetMatchStart();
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
                _animation.Insert(0f, item.Shadow.DOFade(0f, 0.12f));
                _animation.InsertCallback(0.12f, () => item.Shadow.enabled = false);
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
        }

        private void AnimateClear(IReadOnlyList<int> group, int start, Vector3 center)
        {
            float arrival = _animation.Duration();
            float gather = arrival + 0.08f;
            float impact = gather + 0.10f;
            float side = _root.SlotIconSize;
            for (int i = 0; i < ScrapRound.MatchCount; i++)
            {
                var item = _pieces[group[start + i]];
                float scale = side / item.Shape.Side;
                var node = item.Transform;
                item.Renderer.sortingOrder = i == 1 ? 657 : 656;
                _animation.Insert(arrival, node.DOMoveY(center.y + side * 0.11f, 0.08f).SetEase(Ease.OutQuad));
                _animation.Insert(arrival, node.DOScale(scale * 1.12f, 0.08f).SetEase(Ease.OutBack));
                _animation.Insert(gather, node.DOMove(center, 0.10f).SetEase(Ease.InQuad));
                _animation.Insert(gather, node.DOScale(new Vector3(0.76f, 1.14f, 1f) * scale, 0.10f).SetEase(Ease.InQuad));
                _animation.Insert(impact, node.DOScale(new Vector3(1.18f, 0.79f, 1f) * scale, 0.03f));
                _animation.Insert(impact + 0.03f, node.DOScale(0f, 0.04f).SetEase(Ease.InQuad));
            }
            string sprite = _pieces[group[start]].Shape.Sprite.name;
            _animation.InsertCallback(impact + 0.03f, () => PlayBurst(center, side, sprite));
        }

        private void PlayBurst(Vector3 center, float side, string sprite)
        {
            if (_burstSystems.Length == 0) return;
            Color tint = sprite switch
            {
                "apple" or "can-red" or "glass-red" => new Color32(251, 65, 37, 255),
                "can-blue" => new Color32(37, 129, 255, 255),
                "pet" => new Color32(92, 203, 255, 255),
                "glass-green" => new Color32(133, 212, 37, 255),
                "peel" or "corn" => new Color32(255, 196, 22, 255),
                "bowl" => new Color32(255, 240, 209, 255),
                "safe-large" or "safe-small" => new Color32(147, 169, 193, 255),
                _ => new Color32(229, 146, 65, 255)
            };
            var root = _burstSystems[0].transform.parent;
            root.position = center;
            root.localScale = Vector3.one * (1.4f * side / transform.lossyScale.x);
            foreach (var ps in _burstSystems)
            {
                ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = ps.main;
                switch (ps.name)
                {
                    case "m_ClayChip": main.startColor = tint; break;
                    case "m_ClayCrumb": main.startColor = Color.Lerp(tint, Color.white, 0.22f); break;
                    case "m_ClayBall": main.startColor = Color.Lerp(tint, Color.yellow, 0.15f); break;
                }
                ps.Play(false);
            }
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
            for (int i = 0; i < Mathf.Min(3, candidates.Count); i++)
            {
                var candidate = candidates[i];
                if (candidate.piece.Settling != null)
                    candidate.piece.BounceAfterSlide = true;
                else
                    PlayBounce(candidate.piece, candidate.exposed ? 0.08f : 0.03f, 0.05f);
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
            bounce.Append(visual.DOScale(1f - amplitude * 0.375f, 0.08f).SetEase(Ease.InOutSine));
            bounce.Append(visual.DOScale(1f + amplitude * 0.25f, 0.07f).SetEase(Ease.InOutSine));
            bounce.Append(visual.DOScale(1f, 0.08f).SetEase(Ease.InOutSine));
            bounce.OnKill(() => piece.Bounce = null);
        }

        private void SettleNeighbours(int removed)
        {
            var taken = _pieces[removed];
            Vector2 gap = taken.Transform.localPosition;
            int layer = _round.Pieces[removed].Layer;
            var neighbours = new List<int>();
            for (int i = 0; i < _pieces.Count; i++)
            {
                var piece = _pieces[i];
                if (piece.IsBox || _round.Pieces[i].Collected || piece.Settling != null) continue;
                int depth = _round.Pieces[i].Layer;
                // 同层近邻可以倾入空位，上一层只有实际搭在被取物件上的才会滑动。
                if (depth != layer && !(depth == layer - 1 && piece.Covered.Contains(taken))) continue;
                float reach = (piece.Shape.Side * piece.Transform.localScale.x +
                    taken.Shape.Side * taken.Transform.localScale.x) * 0.55f;
                float distance = Vector2.Distance(piece.Transform.localPosition, gap);
                if (distance > 0.02f && distance < reach) neighbours.Add(i);
            }
            neighbours.Sort((a, b) => Vector2.Distance(_pieces[a].Transform.localPosition, gap)
                .CompareTo(Vector2.Distance(_pieces[b].Transform.localPosition, gap)));
            for (int n = 0; n < Mathf.Min(2, neighbours.Count); n++)
            {
                int index = neighbours[n];
                var piece = _pieces[index];
                Vector2 start = piece.Transform.localPosition;
                Vector2 delta = gap - start;
                string asset = piece.Shape.Sprite.name;
                bool rolls = asset.StartsWith("can-") || asset.StartsWith("glass-") || asset == "pet";
                float travel = rolls ? 0.40f : 0.23f;
                float angle = rolls ? 24f : asset == "chopsticks" ? 14f : 5f;
                float direction = Vector2.Dot(delta, Vector2.right) >= 0f ? -1f : 1f;
                var motion = DOTween.Sequence();
                _movedPieces.Add(index);
                piece.StopBounce();
                piece.Settling = motion;
                Vector3 end = start + delta * travel;
                Vector3 rotation = Vector3.forward * (piece.Transform.localEulerAngles.z + direction * angle);
                piece.LandingPose = Matrix4x4.TRS(end, Quaternion.Euler(rotation), piece.Transform.localScale);
                if (piece.Shadow != null) motion.OnUpdate(piece.SyncShadow);
                motion.AppendInterval(0.08f + n * 0.04f);
                motion.Append(piece.Transform.DOLocalMove(end, 0.27f).SetEase(Ease.OutSine));
                motion.Join(piece.Transform.DOLocalRotate(rotation, 0.27f).SetEase(Ease.OutSine));
                motion.OnKill(() => piece.Settling = null);
            }
        }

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
            }
        }

        private bool _usingTool;

        internal bool CanUseTool(ScrapRound round, ScrapTool tool) =>
            _boardReady && _hasSlotLayout && _hasBinLayout && round != null && _round == round &&
            _animation == null && _queuedPick < 0 && !_usingTool && round.CanUse(tool);

        internal void UseTool(ScrapTool tool)
        {
            _usingTool = true;
            _brightnessDirty = false;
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
                foreach (int index in _round.ReturnToBin())
                {
                    var item = _pieces[index];
                    item.Transform.SetParent(_root.ScrapContent, true);
                    _animation.Join(item.Transform.DOLocalMove(item.BinPosition, 0.29f).SetEase(Ease.OutQuad));
                    _animation.Join(item.Transform.DOLocalRotateQuaternion(item.BinRotation, 0.29f));
                    _animation.Join(item.Transform.DOScale(item.BinScale, 0.29f));
                }
            }
            else if (tool == ScrapTool.Collect)
            {
                AnimateCollectTool();
            }
            else
            {
                // 只交换桶内位置，不变更物件编号、槽位和已消除的组。
                var active = new List<PieceView>();
                for (int i = 0; i < _pieces.Count; i++)
                    if (!_round.Pieces[i].Collected && !_pieces[i].IsBox) active.Add(_pieces[i]);
                var positions = active.ConvertAll(item => item.Transform.localPosition);
                for (int i = positions.Count - 1; i > 0; i--)
                {
                    int j = Random.Range(0, i);
                    (positions[i], positions[j]) = (positions[j], positions[i]);
                }
                for (int i = 0; i < active.Count; i++)
                {
                    var item = active[i];
                    _animation.Insert(0, item.Transform.DOLocalMove(positions[i], 0.36f).SetEase(Ease.InOutSine));
                    _animation.Insert(0, item.Transform.DOLocalRotate(Vector3.forward * Random.Range(-165f, 165f), 0.36f));
                }
                _animation.OnUpdate(() =>
                {
                    foreach (var item in active)
                        if (item.Shadow != null) item.SyncShadow();
                });
            }
            _animation.OnComplete(FinishTool);
        }

        private void AnimateCollectTool()
        {
            // CompleteGroup 立即结算，保留原槽位以区分已入槽和从桶中补来的物件。
            var before = new List<int>(_round.Slots);
            var group = _round.CompleteGroup();
            int existing = before.Count - _round.Slots.Count;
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

            // 最右两格已有一对时，从左边补入，原来的一对保持不动。
            if (existing > 0 && before.IndexOf(group[0]) > first)
            {
                int incoming = group[existing];
                group.RemoveAt(existing);
                group.Insert(0, incoming);
            }
            for (int i = 0; i < group.Count; i++)
                if (!before.Contains(group[i]))
                    FlyIntoSlot(_pieces[group[i]], _root.SlotCenter(first + i));

            AnimateClear(group, 0, _root.SlotCenter(first + 1));
            if (first < _round.Slots.Count)
                SlideSlots(_animation, first, 0.15f, _animation.Duration());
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
            if (_layoutDirty) OnSlotLayout(_slotLayout);
            _game.SettleScrapTool();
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

        private void FinishCollection(int match)
        {
            if (match >= 0)
                for (int i = match; i < match + ScrapRound.MatchCount; i++)
                    _pieces[_round.Slots[i]].Renderer.enabled = false;

            _game.SettleScrap();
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

        private void UpdateVisibility() => _root.SetScrapVisible(_boardReady && _hasSlotLayout && _hasBinLayout);

        public void Clear(bool keepLayout = false)
        {
            foreach (var ps in _burstSystems)
                ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            _usingTool = false;
            _movedPieces.Clear();
            _brightnessDirty = false;
            _queuedPick = -1;
            _animation?.Kill();
            _animation = null;
            _round = null;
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