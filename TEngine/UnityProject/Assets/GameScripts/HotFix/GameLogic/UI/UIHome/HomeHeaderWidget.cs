using System;
using TMPro;
using UnityEngine;

namespace GameLogic
{
    internal sealed class HomeHeaderWidget : UIWidget
    {
        internal RectTransform EnergyRoot { get; private set; }

        private RectTransform _coinsRoot, _settingsRoot;
        private TMP_Text _energyValue, _coinValue;
        internal Transform CoinIcon, EnergyIcon;
        internal Action Settings, Energy, Shop;

        protected override void OnCreate()
        {
            base.OnCreate();
            var header = rectTransform;
            _settingsRoot = FindChildComponent<RectTransform>(header, "m_Settings");
            EnergyRoot = FindChildComponent<RectTransform>(header, "m_EnergyRoot");
            _coinsRoot = FindChildComponent<RectTransform>(header, "m_CoinsRoot");
            CoinIcon = FindChild(_coinsRoot, "m_Icon");
            EnergyIcon = FindChild(EnergyRoot, "m_Icon");
            _energyValue = FindChildComponent<TMP_Text>(EnergyRoot, "m_Value");
            _coinValue = FindChildComponent<TMP_Text>(_coinsRoot, "m_Value");
            CreateWidget<XYButton>(_settingsRoot.gameObject).OnAddListener(() => Settings?.Invoke());
            CreateWidget<XYButton>(EnergyRoot.gameObject).OnAddListener(() => Energy?.Invoke());
            CreateWidget<XYButton>(_coinsRoot.gameObject).OnAddListener(() => Shop?.Invoke());
        }

        internal void RefreshWallet(int coins)
        {
            _energyValue.text = PropDefine.Energy + "/" + PropDefine.MaxEnergy;
            _coinValue.text = coins.ToString("N0");
        }

        internal void Resize(float scale)
        {
            rectTransform.sizeDelta = new Vector2(0, 150 * scale);
            rectTransform.anchoredPosition = Vector2.down * (rectTransform.sizeDelta.y * .5f);
            LayoutStat(_settingsRoot, 63, 76, scale);
            LayoutStat(EnergyRoot, 217, 75, scale);
            LayoutStat(_coinsRoot, 452, 75, scale);
        }

        private static void LayoutStat(RectTransform item, float x, float y, float widgetScale)
        {
            if (!item)
                return;
            item.localScale = Vector3.one * widgetScale;
            item.anchoredPosition = new Vector2(x - 450, -y) * widgetScale;
        }
    }
}
