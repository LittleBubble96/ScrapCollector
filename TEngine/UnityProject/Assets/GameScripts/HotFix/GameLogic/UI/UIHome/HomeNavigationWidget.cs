using System;
using GameLogic.Localization;
using TMPro;
using UnityEngine;
using Image = UnityEngine.UI.Image;

namespace GameLogic
{
    internal sealed class HomeNavigationWidget : ClayWidget
    {
        private readonly RectTransform[] _tabs = new RectTransform[5];
        private readonly Image[] _icons = new Image[5];
        private readonly TMP_Text[] _captions = new TMP_Text[5];
        private readonly RectTransform[] _dividers = new RectTransform[4];
        private readonly float[] _weights =
        {
            1,
            0,
            0,
            0,
            0
        }, _from = new float[5];
        private float _transition = 1;
        private int _active;
        internal Action<int> Selected;
        internal RectTransform Icon(int index) => _icons[index].rectTransform;

        protected override void OnCreate()
        {
            base.OnCreate();
            for (int i = 0; i < _tabs.Length; i++)
            {
                int index = i;
                _tabs[i] = FindChildComponent<RectTransform>("m_Tab" + i + "Root");
                _icons[i] = FindChildComponent<Image>(_tabs[i], "m_Icon");
                _captions[i] = FindChildComponent<TMP_Text>(_tabs[i], "m_Label");
                if (i < _dividers.Length)
                    _dividers[i] = FindChildComponent<RectTransform>("m_Line" + i);
                CreateWidget<XYButton>(_tabs[i].gameObject).OnAddListener(() => Selected?.Invoke(index));
            }
        }

        internal void RefreshLabels(TMP_FontAsset face, string[] keys)
        {
            for (int i = 0; i < _captions.Length; i++)
            {
                _captions[i].font = face;
                _captions[i].text = LocalizationHelper.GetLocalText(keys[i]);
            }
        }

        internal void Select(int index)
        {
            Array.Copy(_weights, _from, _tabs.Length);
            _active = index;
            _transition = 0;
        }

        protected override void OnUpdate()
        {
            if (_transition >= 1)
                return;
            _transition = Mathf.Min(1, _transition + Time.unscaledDeltaTime * 4);
            LayoutTabs();
        }

        internal void LayoutTabs()
        {
            float t = _transition - 1;
            float eased = 1 + t * t * (2.15f * t + 1.15f);
            float left = 0;
            float iconScale = Mathf.Min(rectTransform.rect.width / (_tabs.Length * 160 + 100), rectTransform.rect.height / 240f);
            for (int i = 0; i < _tabs.Length; i++)
            {
                float v = _weights[i] = Mathf.LerpUnclamped(_from[i], i == _active ? 1 : 0, eased);
                // 给选中项额外宽度，所有热区首尾相接，最右端始终贴边。
                float right = i == _tabs.Length - 1 ? 1 : left + (160 + 100 * v) / (_tabs.Length * 160 + 100);
                _tabs[i].anchorMin = new Vector2(left, 0);
                _tabs[i].anchorMax = new Vector2(right, 1);
                left = right;
                var icon = _icons[i].rectTransform;
                float hop = i == _active ? Mathf.Sin(_transition * Mathf.PI) : 0f;
                float z = (1 + .3f * v + .075f * hop) * iconScale;
                icon.sizeDelta = new Vector2(108, 96) * z;
                icon.anchoredPosition = Vector2.down * ((94 - 30 * v - 12 * hop) * iconScale);
                _icons[i].color = new Color(1, 1, 1, Mathf.Clamp01(.84f + .16f * v));
                _captions[i].rectTransform.anchoredPosition = Vector2.down * ((180 - 13 * v) * iconScale);
                _captions[i].rectTransform.localScale = Vector3.one * (iconScale * (1 + .2f * v) / 1.2f);
                _captions[i].color = Color.Lerp(ColorOf("92572B"), ColorOf(Brown), v);
                if (i < _dividers.Length)
                {
                    _dividers[i].localScale = Vector3.one * iconScale;
                    _dividers[i].anchorMin = _dividers[i].anchorMax = new Vector2(right, .4f);
                }
            }
        }
    }
}
