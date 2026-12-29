using System;
using System.Collections.Generic;
using System.Linq;
using GameConfig.gallery;
using TMPro;
using UnityEngine;

namespace GameLogic
{
    internal sealed class HomeAlbumWidget : UIWidget
    {
        private readonly RectTransform[] _cards = new RectTransform[9];
        private readonly Collectible[] _items = new Collectible[9];
        private int _page, _pages = 1;
        internal int Filter { get; private set; } = -1;

        internal Action<int> RefreshRequested;
        private readonly RectTransform[] _filters = new RectTransform[6];
        private RectTransform _fill;
        internal Action<RectTransform, Collectible> Selected;
        private XYButton _prev, _next;
        private TMP_Text _pageLabel;

        protected override void OnCreate()
        {
            base.OnCreate();
            _fill = FindChildComponent<RectTransform>("m_Fill");
            _pageLabel = FindChildComponent<TMP_Text>("m_Page");
            _prev = CreateWidget<XYButton>("m_Prev");
            _next = CreateWidget<XYButton>("m_Next");
            _prev.rectTransform.localScale = new Vector3(-1, 1, 1);
            _prev.OnAddListener(() => ChangePage(-1));
            _next.OnAddListener(() => ChangePage(1));
            for (int i = 0; i < 6; i++)
            {
                int quality = i - 1;
                var filter = CreateWidget<XYButton>("m_Filter" + i + "Root");
                _filters[i] = filter.rectTransform;
                filter.OnAddListener(() =>
                {
                    Filter = quality;
                    _page = 0;
                    RefreshRequested?.Invoke(0);
                });
            }

            for (int i = 0; i < _cards.Length; i++)
            {
                int index = i;
                var card = _cards[i] = FindChildComponent<RectTransform>("m_Card" + i + "Root");
                CreateWidget<XYButton>(card.gameObject).OnAddListener(() => Selected?.Invoke(card, _items[index]));
            }
        }

        internal void Present(UIAnimation animation, int direction)
        {
            if (direction == 0)
            {
                animation.Fill(_fill, .06f);
                for (int i = 0; i < _filters.Length; i++)
                    animation.Slide(_filters[i], Vector2.down * 32, .035f + i * .018f, .23f);
            }
            for (int i = 0; i < _cards.Length; i++)
            {
                var card = _cards[i];
                if (!card.gameObject.activeSelf) continue;
                float delay = direction == 0 ? .06f + .017f * i : .019f * (i % 3);
                Vector2 offset = direction == 0 ? Vector2.down * 78 : Vector2.right * (direction * 130);
                animation.Slide(card, offset, delay, .25f);
                animation.Fade(card, delay + .13f);
            }
        }

        private void ChangePage(int direction)
        {
            _page = (_page + direction + _pages) % _pages;
            RefreshRequested?.Invoke(direction);
        }

        internal void Render(IEnumerable<Collectible> items, Action<RectTransform, Collectible> draw)
        {
            var filtered = items.Where(item => Filter < 0 || item.Quality == Filter).ToList();
            _pages = Math.Max(1, (filtered.Count + _cards.Length - 1) / _cards.Length);
            _page = Mathf.Clamp(_page, 0, _pages - 1);
            for (int i = 0; i < _cards.Length; i++)
            {
                int index = _page * _cards.Length + i;
                _items[i] = index < filtered.Count ? filtered[index] : null;
                _cards[i].gameObject.SetActive(_items[i] != null);
                if (_items[i] != null)
                    draw(_cards[i], _items[i]);
            }

            _pageLabel.text = (_page + 1) + " / " + _pages;
            _prev.Visible = _next.Visible = _pages > 1;
        }
    }
}
