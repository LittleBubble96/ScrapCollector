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
            public Transform Transform;
            public int Blockers;
            public Vector2[] Samples;
            public readonly List<PieceView> Covered = new List<PieceView>();

            public bool Contains(Vector2 point) => Shape.Contains(Transform.InverseTransformPoint(point));
        }

        private readonly Dictionary<int, AssetHandle> _assetHandles = new Dictionary<int, AssetHandle>();
        private readonly Dictionary<int, ScrapSpriteShape> _shapes = new Dictionary<int, ScrapSpriteShape>();
        private readonly List<PieceView> _pieces = new List<PieceView>();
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
            float size = Mathf.Min(step.x, step.y) * 1.32f;

            for (int i = 0; i < round.Pieces.Count; i++)
            {
                var piece = round.Pieces[i];
                int cell = i % capacity;
                // 末层只有少量元素时，让它们也能落在桶内的不同位置。
                if (piece.Layer > 0) cell = (cell + piece.Layer * columns) % capacity;
                var point = new Vector2((cell % columns + 0.5f) * step.x - area.x * 0.5f,
                    area.y * 0.5f - (cell / columns + 0.5f) * step.y);
                point += Random.insideUnitCircle * Mathf.Min(step.x, step.y) * 0.32f;
                float limitX = Mathf.Max(0f, area.x * 0.5f - size * 0.37f);
                float limitY = Mathf.Max(0f, area.y * 0.5f - size * 0.37f);
                point.x = Mathf.Clamp(point.x, -limitX, limitX);
                point.y = Mathf.Clamp(point.y, -limitY, limitY);
                CreatePiece(piece.ElementId, point, size * Random.Range(0.86f, 1.06f), 11 + round.Pieces.Count - i);
            }

            CacheOcclusion();
            _boardReady = true;
            UpdateVisibility();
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

            var renderer = item.AddComponent<SpriteRenderer>();
            renderer.sprite = shape.Sprite;
            renderer.sortingLayerID = _root.ScrapSortingLayer;
            renderer.sortingOrder = sortOrder;
            var view = new PieceView { Shape = shape, Renderer = renderer, Transform = node };
            view.Samples = new Vector2[shape.Samples.Length];
            for (int i = 0; i < view.Samples.Length; i++)
                view.Samples[i] = node.TransformPoint(shape.Samples[i]);
            _pieces.Add(view);
        }

        private void CacheOcclusion()
        {
            // 桶内仅父节点会移动/缩放，彼此的遮挡关系在拾取前保持不变。
            for (int top = 0; top < _pieces.Count; top++)
            {
                PieceView above = _pieces[top];
                for (int bottom = top + 1; bottom < _pieces.Count; bottom++)
                {
                    PieceView below = _pieces[bottom];
                    if (!above.Renderer.bounds.Intersects(below.Renderer.bounds)) continue;
                    if (!Overlaps(above, below) && !Overlaps(below, above)) continue;
                    above.Covered.Add(below);
                    below.Blockers++;
                }
            }
            foreach (var piece in _pieces) RefreshBrightness(piece);
        }

        private static bool Overlaps(PieceView source, PieceView target)
        {
            foreach (Vector2 sample in source.Samples)
                if (target.Contains(sample)) return true;
            return false;
        }

        private static void RefreshBrightness(PieceView piece)
        {
            float shade = 1f - Mathf.Min(3, piece.Blockers) * 0.15f;
            piece.Renderer.color = new Color(shade, shade, shade, 1f);
        }

        private void Update()
        {
            if (!_boardReady || !_hasSlotLayout || !_hasBinLayout || _animation != null ||
                !_game.IsGameRunning || UIInteractionLock.IsLocked) return;
            if (!TryGetPointer(out Vector2 screen)) return;

            Ray ray = _camera.ScreenPointToRay(screen);
            if (!new Plane(Vector3.forward, _root.ScrapContent.position).Raycast(ray, out float distance)) return;
            Vector2 world = ray.GetPoint(distance);

            // 列表从最上层开始，暗色露出的部分依然接受点击。
            for (int i = 0; i < _pieces.Count; i++)
            {
                if (_round.Pieces[i].Collected || !_pieces[i].Contains(world)) continue;
                Collect(i);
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
            flying.Transform.SetParent(transform, true);
            flying.Renderer.sortingOrder = 650;
            flying.Renderer.color = Color.white;
            foreach (var below in flying.Covered)
            {
                below.Blockers--;
                if (below.Transform != null && below.Transform.parent == _root.ScrapContent) RefreshBrightness(below);
            }

            _animation = DOTween.Sequence();
            SlideSlots(_animation, insertion, 0.24f);
            int match = _round.GetMatchStart();
            if (match >= 0)
            {
                _animation.AppendInterval(0.08f);
                float shrinkAt = _animation.Duration();
                for (int i = match; i < match + ScrapRound.MatchCount; i++)
                {
                    var item = _pieces[_round.Slots[i]];
                    _animation.Insert(shrinkAt, item.Transform.DOScale(0f, 0.16f).SetEase(Ease.InBack));
                }
            }
            _animation.OnComplete(() => FinishCollection(match));
        }

        private void SlideSlots(Sequence sequence, int start, float duration)
        {
            for (int i = start; i < _round.Slots.Count; i++)
            {
                PieceView item = _pieces[_round.Slots[i]];
                sequence.Insert(0f, item.Transform.DOMove(_root.SlotCenter(i), duration).SetEase(Ease.OutQuad));
                sequence.Insert(0f, item.Transform.DORotate(Vector3.zero, duration));
                sequence.Insert(0f, item.Transform.DOScale(_root.SlotIconSize / item.Shape.Side, duration));
            }
        }

        private void FinishCollection(int match)
        {
            if (match >= 0)
                for (int i = match; i < match + ScrapRound.MatchCount; i++)
                    _pieces[_round.Slots[i]].Renderer.enabled = false;

            _game.SettleScrap();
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
            _round = null;
            foreach (var handle in _assetHandles.Values) handle.Dispose();
        }
    }
}
