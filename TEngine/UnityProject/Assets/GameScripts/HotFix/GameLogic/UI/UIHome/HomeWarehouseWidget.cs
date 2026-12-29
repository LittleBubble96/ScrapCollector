using System;
using System.Linq;
using GameConfig;
using GameConfig.gallery;
using GameLogic.Data;
using TMPro;
using UnityEngine;
using Image = UnityEngine.UI.Image;

namespace GameLogic
{
    internal sealed class HomeWarehouseWidget : UIWidget
    {
        private readonly Image[] _icons = new Image[24];
        private readonly TMP_Text[] _counts = new TMP_Text[24];
        private readonly RectTransform[] _cells = new RectTransform[24];
        private readonly Box[] _boxes = new Box[24];
        internal Action<RectTransform, Box> Selected;
        internal Action Dismiss;

        protected override void OnCreate()
        {
            base.OnCreate();
            for (int i = 0; i < _cells.Length; i++)
            {
                int index = i;
                var cell = _cells[i] = FindChildComponent<RectTransform>("m_Cell" + i);
                _icons[i] = FindChildComponent<Image>(cell, "m_Icon");
                _icons[i].preserveAspect = true;
                _counts[i] = FindChildComponent<TMP_Text>(cell, "m_Count");
                CreateWidget<XYButton>(cell.gameObject).OnAddListener(() => Select(index));
            }
        }

        internal void Present(UIAnimation animation)
        {
            for (int i = 0; i < _cells.Length; i++)
            {
                float distance = new Vector2(i % 4 - 1.5f, i / 4 - 2.5f).magnitude;
                float delay = .025f + distance * .048f;
                animation.Slide(_cells[i], Vector2.down * 46, delay, .24f);
                if (_boxes[i] == null) continue;
                animation.Pop(_icons[i].rectTransform, .46f, delay + .05f, .24f);
                animation.Pop(_counts[i].rectTransform, .62f, delay + .1f, .2f);
            }
        }

        private void Select(int index)
        {
            if (_boxes[index] == null)
                Dismiss?.Invoke();
            else
                Selected?.Invoke(_cells[index], _boxes[index]);
        }

        internal void RefreshStock(CollectionData bag, Tables tables, Func<int, Sprite> getIcon, int restoreId)
        {
            var stock = bag.boxes.GroupBy(id => id).OrderBy(group => group.Key).ToArray();
            for (int i = 0; i < _cells.Length; i++)
            {
                bool filled = i < stock.Length;
                _icons[i].gameObject.SetActive(filled);
                _counts[i].gameObject.SetActive(filled);
                _boxes[i] = filled ? tables.TbBox.Get(stock[i].Key) : null;
                if (!filled)
                    continue;
                _icons[i].sprite = getIcon(_boxes[i].Id);
                _counts[i].text = "×" + stock[i].Count();
                if (_boxes[i].Id == restoreId)
                    Select(i);
            }
        }
    }
}
