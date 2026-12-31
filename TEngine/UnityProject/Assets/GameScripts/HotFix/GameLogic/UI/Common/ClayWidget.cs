using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using Image = UnityEngine.UI.Image;

namespace GameLogic
{
    // 共享美术与布局工具。按数据生成的列表和特效节点在窗口内缓存。
    internal abstract class ClayWidget : UIWidget
    {
        protected const string Brown = "6B3518";
        private Dictionary<string, Sprite> _art;
        protected Dictionary<string, Sprite> art => _art ??= new();
        protected TMP_FontAsset font;
        protected void LoadArt(Transform library)
        {
            foreach (var image in library.GetComponentsInChildren<Image>(true))
                if (image.sprite)
                    art[image.sprite.name] = image.sprite;
        }

        protected void DrawPanel(RectTransform p, string heading, float height)
        {
            Pic(p, "Panel", "collection-panel", 395, height / 2, 790, height, true);
            Pic(p, "Plaque", "clay-title", 395, 14, 462, 136, true);
            Text(p, "Title", heading, 395, 10, 357, 52);
        }

        protected static Color ColorOf(string hex)
        {
            ColorUtility.TryParseHtmlString("#" + hex, out var c);
            return c;
        }

        protected static T Component<T>(RectTransform r)
            where T : Component => r.TryGetComponent<T>(out var t) ? t : r.gameObject.AddComponent<T>();
        protected static void Place(RectTransform r, float x, float y, float w, float h)
        {
            r.anchorMin = r.anchorMax = new Vector2(.5f, 1);
            r.pivot = Vector2.one * .5f;
            r.sizeDelta = new Vector2(w, h);
            r.anchoredPosition = new Vector2(x - ((RectTransform)r.parent).sizeDelta.x * .5f, -y);
        }

        protected RectTransform Node(RectTransform p, string name, float x, float y, float w, float h)
        {
            name = "m_" + name;
            _nodes ??= new();
            var key = (p, name);
            if (_nodes.TryGetValue(key, out var r) && r)
            {
                r.gameObject.SetActive(true);
                Place(r, x, y, w, h);
                return r;
            }

            r = p.Find(name) as RectTransform;
            if (!r)
            {
                r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
                r.gameObject.layer = p.gameObject.layer;
                r.SetParent(p, false);
            }

            _nodes[key] = r;
            r.gameObject.SetActive(true);
            Place(r, x, y, w, h);
            return r;
        }

        protected Image Pic(RectTransform p, string name, string key, float x, float y, float w, float h, bool slice = false, string tint = "FFFFFF")
        {
            var r = Node(p, name, x, y, w, h);
            var image = Component<Image>(r);
            image.sprite = key == null ? null : art[key];
            image.type = slice ? Image.Type.Sliced : Image.Type.Simple;
            image.preserveAspect = !slice && key != null;
            image.color = ColorOf(tint);
            image.raycastTarget = r.TryGetComponent<UnityEngine.UI.Button>(out _);
            if (key != null && (key.StartsWith("col-") || key.StartsWith("nav-") || key == "collection-action" || key == "collection-panel"))
            {
                var shadow = Component<UnityEngine.UI.Shadow>(r);
                shadow.effectColor = new Color(.21f, .07f, .01f, .24f);
                shadow.effectDistance = new Vector2(1, -(slice ? 9 : 5));
            }

            return image;
        }

        protected TMP_Text Text(RectTransform p, string name, string str, float x, float y, float w, float size, string tint = Brown)
        {
            var node = Node(p, name, x, y, w, size * 1.55f);
            if (!node.TryGetComponent<TextMeshProUGUI>(out var label))
            {
                node.gameObject.SetActive(false);
                label = node.gameObject.AddComponent<TextMeshProUGUI>();
                label.font = font;
                node.gameObject.SetActive(true);
            }

            label.font = font;
            label.fontSize = size;
            label.enableAutoSizing = true;
            label.fontSizeMax = size;
            label.fontSizeMin = size * .63f;
            label.alignment = TextAlignmentOptions.Center;
            label.enableWordWrapping = false;
            label.fontStyle = FontStyles.Bold;
            label.color = ColorOf(tint);
            label.raycastTarget = false;
            label.text = str;
            return label;
        }

        private Dictionary<(RectTransform, string), RectTransform> _nodes;
        private Dictionary<RectTransform, XYButton> _buttons;
        // 动态格子在首次显示时补齐组件，复用时只更新数据回调。
        protected XYButton Bind(RectTransform node, Action click, bool feedback = true)
        {
            _buttons ??= new();
            if (!_buttons.TryGetValue(node, out var widget))
            {
                if (!node.TryGetComponent<Image>(out var graphic))
                {
                    graphic = node.gameObject.AddComponent<Image>();
                    graphic.color = Color.clear;
                }

                graphic.raycastTarget = true;
                var button = Component<UnityEngine.UI.Button>(node);
                button.targetGraphic = graphic;
                button.transition = UnityEngine.UI.Selectable.Transition.None;
                // 在不可交互的弹窗下创建 Button 时，OnEnable 可能已将禁用色写入 CanvasRenderer。
                graphic.CrossFadeColor(Color.white, 0f, true, true);
                button.navigation = new UnityEngine.UI.Navigation
                {
                    mode = UnityEngine.UI.Navigation.Mode.None
                };
                if (feedback)
                    Component<Game.UI.UIButtonScaleAnim>(node);
                widget = CreateWidget<XYButton>(node.gameObject, node.gameObject.activeSelf);
                _buttons.Add(node, widget);
            }

            widget.SetItemClick(click);
            return widget;
        }

        protected RectTransform Btn(RectTransform p, string name, string title, float x, float y, float w, float h, Action action)
        {
            var r = Pic(p, name + "Root", "collection-action", x, y, w, h, true).rectTransform;
            Text(r, "Label", title, w / 2, h * .44f, w - 30, Mathf.Min(50, h * .4f));
            Bind(r, action);
            return r;
        }

        protected static void HideChildren(Transform p)
        {
            foreach (Transform child in p)
                child.gameObject.SetActive(false);
        }
    }
}
