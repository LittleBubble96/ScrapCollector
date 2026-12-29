using TMPro;
using UnityEngine;

namespace GameLogic
{
    internal sealed class EnergyBarWidget : ClayWidget
    {
        private RectTransform _target;
        private TMPro.TMP_Text _timer;
        private long _lastSecond;

        protected override void OnCreate()
        {
            base.OnCreate();
            _target = FindChildComponent<RectTransform>("m_Icon") ?? FindChildComponent<RectTransform>("energy-icon");
            _timer = FindChildComponent<TMP_Text>("m_RestoreTime");
            _timer.color = ColorOf("FFF5CF");
            var outline = Component<UnityEngine.UI.Outline>(_timer.rectTransform);
            outline.effectColor = ColorOf("542B12");
            outline.effectDistance = new Vector2(2, -2);
        }

        public void Open()
        {
            if (!GameModule.UI.HasWindow<UIEnergy>())
                GameModule.UI.ShowUIAsync<UIEnergy>(_target);
        }

        protected override void OnUpdate() => Tick();

        internal void Tick(bool force = false)
        {
            long now = EnergySystem.Now;
            if (!force && _lastSecond == now)
                return;
            _lastSecond = now;
            EnergySystem.Sync();
            long left = EnergySystem.Wallet.nextEnergyAt - now;
            _timer.gameObject.SetActive(left > 0);
            if (left > 0)
                _timer.text = $"{left / 60:00}:{left % 60:00}";
        }
    }
}
