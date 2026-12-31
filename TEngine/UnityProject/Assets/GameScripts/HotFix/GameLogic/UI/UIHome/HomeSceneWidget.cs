using GameLogic.Data;
using GameConfig;
using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using GameConfig.gallery;
using UnityEngine;
using UnityEngine.UI;
using Placement = GameConfig.gallery.Display;

namespace GameLogic
{
    internal sealed class HomeSceneWidget : ClayWidget
    {
        internal System.Action<RectTransform, Collectible> Selected;
        internal System.Func<RectTransform> SelectedSlot;
        private Tables _tables;


        protected override void OnCreate()
        {
            base.OnCreate();
            _tables = ConfigSystem.Instance.Tables;
        }

        internal void SetGlow(Sprite sprite) => art["detail-rays"] = sprite;
        internal void ReleasePreview(RectTransform node)
        {
            if (_displaySlots.ContainsKey(node))
                ReleaseSlot(node);
        }

        private readonly List<(Placement row, RectTransform group, RectTransform piece, Image glow)> _moving = new();
        private void PrepareMotion(Placement row, RectTransform group)
        {
            Bind(group, () => Selected?.Invoke(group, _tables.TbCollectible.Get(row.CollectibleId)), false);
            var image = _displaySlots[group].Image;
            if (row.Motion == "spin")
            {
                image.GetComponent<Shadow>().enabled = false;
                Component<HomePinwheel>(image.rectTransform).Init(row.Primary ? row.Level - 1 : 3, row.Speed * row.Amplitude);
                return;
            }

            bool ruby = row.Primary && row.CollectibleId == 30 && row.Motion == "none";
            if (row.Motion == "none" && !ruby)
                return;
            Image light = null;
            if (ruby)
            {
                float size = row.W * .46f;
                light = Pic(group, "RubyGlint", "detail-rays", row.W * .64f, row.H * .23f,
                    size, size, false, "FFFAD000");
            }
            if (row.Motion == "glow")
            {
                light = Pic(group, "LampGlow", "detail-rays", row.W * .5f, row.H * .6f, row.W * 1.4f, row.W * 1.4f, false, "FFE182");
            }

            _moving.Add((row, group, image.rectTransform, light));
        }

        protected override void OnUpdate()
        {
            if (!gameObject.activeInHierarchy)
                return;
            float time = Time.unscaledTime;
            foreach (var (row, group, piece, glow) in _moving)
            {
                if (!group.gameObject.activeSelf)
                    continue;
                if (glow && row.Motion == "none")
                {
                    float pulse = Mathf.Max(0, 1 - Mathf.Abs(time % 5.3f - .46f) / .46f);
                    glow.color = new Color(1, .96f, .74f, pulse * pulse * .92f);
                    continue;
                }
                float wave = Mathf.Sin(time * row.Speed * 2 * Mathf.PI + row.Id * 1.37f) * row.Amplitude;
                if (glow)
                {
                    glow.color = new Color(1, .78f, .26f, .48f + wave);
                    continue;
                }

                if (row.Motion == "float")
                {
                    group.anchoredPosition = new Vector2(row.X - rectTransform.rect.width * .5f, -(row.Y - row.H * .5f) + wave);
                    piece.localEulerAngles = Vector3.forward * (row.Angle + .36f * wave);
                }

                if (row.Motion == "swing")
                {
                    float angle = group == SelectedSlot?.Invoke() ? 0 : wave;
                    var pivot = new Vector2(row.HookX - row.X, row.Y - row.H * .5f - row.HookY);
                    var turn = Quaternion.Euler(0, 0, angle);
                    group.localRotation = turn;
                    group.anchoredPosition = new Vector2(row.X - rectTransform.rect.width * .5f, -(row.Y - row.H * .5f)) + pivot - (Vector2)(turn * pivot);
                }
            }
        }

        // 只持有本窗口当前使用的资源。窗口关闭或复用槽位后，迟到的加载结果立即归还。
        sealed class DisplaySlot
        {
            public Image Image;
            public string Address;
            public bool Preview;
        }

        private readonly Dictionary<RectTransform, DisplaySlot> _displaySlots = new Dictionary<RectTransform, DisplaySlot>();
        private void ReleaseSlot(RectTransform node)
        {
            var image = _displaySlots[node].Image;
            _displaySlots.Remove(node);
            if (!image)
                return;
            var sprite = image.sprite;
            image.enabled = false;
            image.sprite = null;
            if (sprite)
                GameModule.Resource.UnloadAsset(sprite);
        }

        protected override void OnClose()
        {
            _moving.Clear();
            foreach (var node in _displaySlots.Keys.ToArray())
                ReleaseSlot(node);
        }

        internal void RenderDisplay(CollectionData bag, Rule rules)
        {
            _moving.Clear();
            HideChildren(rectTransform);
            foreach (var row in _tables.TbDisplay.DataList.OrderBy(r => r.Layer).ThenBy(r => r.Id))
            {
                if (bag.Level(row.CollectibleId, rules) != row.Level)
                    continue;
                var node = Node(rectTransform, "Display" + row.Id + "Root", row.X, row.Y - row.H * .5f, row.W, row.H);
                node.localScale = Vector3.one;
                node.SetAsLastSibling();
                if (row.HookX != 0)
                {
                    var delta = new Vector2(row.HookX - row.X, row.HookY - row.Y + row.H * .5f);
                    var cord = Pic(node, "Cord", null, (row.W + delta.x) * .5f, (row.H + delta.y) * .5f, 3, delta.magnitude, false, "B57836");
                    cord.rectTransform.localEulerAngles = Vector3.forward * Mathf.Atan2(delta.x, delta.y) * Mathf.Rad2Deg;
                }

                ShowPiece(node, row, false);
                PrepareMotion(row, node);
            }

            foreach (var pair in _displaySlots.ToArray())
                if (!pair.Value.Preview && !pair.Key.gameObject.activeSelf)
                    ReleaseSlot(pair.Key);
        }

        internal void ShowPiece(RectTransform group, Placement row, bool preview)
        {
            var size = group.sizeDelta;
            float scale = preview ? .91f + .03f * row.Level : 1f;
            var rect = Node(group, "Piece", size.x * .5f, size.y * .5f, size.x * scale, size.y * scale);
            rect.localEulerAngles = Vector3.forward * row.Angle;
            if (_displaySlots.TryGetValue(group, out var old))
            {
                if (old.Address == row.Sprite)
                    return;
                ReleaseSlot(group);
            }

            var image = Component<Image>(rect);
            image.raycastTarget = false;
            image.preserveAspect = true;
            image.enabled = false;
            // Deform the quad before Shadow duplicates its triangles.
            if (!preview && row.Primary && row.Motion == "none" &&
                (row.CollectibleId == 13 || row.CollectibleId == 27))
                Component<HomeDecorMotion>(rect).IsFlag = row.CollectibleId == 13;
            var shadow = Component<Shadow>(rect);
            shadow.effectColor = new Color(.21f, .07f, .01f, .26f);
            shadow.effectDistance = new Vector2(1, -4);
            var slot = new DisplaySlot
            {
                Image = image,
                Address = row.Sprite,
                Preview = preview
            };
            _displaySlots.Add(group, slot);
            LoadPiece(group, slot).Forget();
        }

        private async UniTask LoadPiece(RectTransform group, DisplaySlot slot)
        {
            Sprite sprite = null;
            try
            {
                sprite = await GameModule.Resource.LoadAssetAsync<Sprite>(slot.Address);
                if (!sprite || !group || !_displaySlots.TryGetValue(group, out var current) || current != slot)
                {
                    if (sprite)
                        GameModule.Resource.UnloadAsset(sprite);
                    return;
                }

                slot.Image.sprite = sprite;
                slot.Image.enabled = true;
                if (!slot.Preview)
                {
                    var rect = slot.Image.rectTransform;
                    float h = Mathf.Min(rect.sizeDelta.y, rect.sizeDelta.x * sprite.rect.height / sprite.rect.width);
                    rect.anchoredPosition = new Vector2(0, h * .5f - group.sizeDelta.y);
                }
            }
            finally
            {
                if (!sprite && _displaySlots.TryGetValue(group, out var current) && current == slot)
                    _displaySlots.Remove(group);
            }
        }
    }

    // Normalized regions of the existing three carp and cat variants.
    internal sealed class HomeDecorMotion : BaseMeshEffect
    {
        internal bool IsFlag;
        private float _phase;
        private int _frame = -1;

        private void Update()
        {
            if (!graphic.isActiveAndEnabled) return;
            int frame = Mathf.FloorToInt(Time.unscaledTime * 24);
            if (frame == _frame) return;
            _frame = frame;
            float time = frame / 24f;
            float t = time % 5.6f;
            // Two short beckons. No mesh rebuilds during the rest.
            float next = IsFlag ? time * 3.2f : t < 1.2f ? .5f - .5f * Mathf.Cos(t * Mathf.PI / .3f) : 0;
            if (_phase == next) return;
            _phase = next;
            graphic.SetVerticesDirty();
        }

        public override void ModifyMesh(VertexHelper mesh)
        {
            if (!IsActive() || mesh.currentVertCount != 4 || _phase == 0) return;
            UIVertex min = default, max = default;
            mesh.PopulateUIVertex(ref min, 0);
            mesh.PopulateUIVertex(ref max, 2);
            var span = max.position - min.position;
            var uv = max.uv0 - min.uv0;
            mesh.Clear();
            int cols = IsFlag ? 8 : 10;
            int rows = IsFlag ? 5 : 8;
            for (int y = 0; y <= rows; ++y)
            for (int x = 0; x <= cols; ++x)
            {
                float u = (float)x / cols, v = (float)y / rows;
                var vertex = min;
                vertex.uv0 = min.uv0 + new Vector4(uv.x * u, uv.y * v, 0, 0);
                float offset;
                if (IsFlag)
                {
                    float tail = Mathf.InverseLerp(.25f, 1, u);
                    offset = .034f * tail * tail * Mathf.Sin(_phase - u * 5 + v * 2);
                }
                else
                {
                    float paw = Mathf.InverseLerp(.78f, .9f, u) *
                        Mathf.Clamp01(1 - Mathf.Abs(v - .625f) / .32f);
                    offset = -.062f * paw * _phase;
                }
                vertex.position = min.position + new Vector3(span.x * u, span.y * (v + offset), 0);
                mesh.AddVert(vertex);
                if (x == 0 || y == 0) continue;
                int i = mesh.currentVertCount - 1;
                mesh.AddTriangle(i - cols - 2, i - 1, i);
                mesh.AddTriangle(i - cols - 2, i, i - cols - 1);
            }
        }
    }
}
