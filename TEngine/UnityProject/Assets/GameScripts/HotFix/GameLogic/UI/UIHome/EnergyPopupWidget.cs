using System;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using TEngine;
using UnityEngine;

namespace GameLogic
{
    internal sealed class EnergyPopupWidget : ClayWidget
    {
        private readonly PopupMotion _popup = new PopupMotion();
        private RectTransform _overlay, _card, _hero, _bolt, _target;
        private TMPro.TMP_Text _balance, _next, _feedback, _claimLabel;
        private XYButton _buy, _claim;
        internal Action RequestClose;
        private Sequence _flight;
        private bool _watching;
        private int _version;
        private long _lastSecond;

        protected override void OnCreate()
        {
            base.OnCreate();
            _overlay = rectTransform;
            _card = FindChildComponent<RectTransform>("m_Card");
            _hero = FindChildComponent<RectTransform>(_card, "m_Energy");
            _bolt = FindChildComponent<RectTransform>("m_Reward");
            _balance = FindChildComponent<TMPro.TMP_Text>(_card, "m_Count");
            _next = FindChildComponent<TMPro.TMP_Text>(_card, "m_Next");
            _feedback = FindChildComponent<TMPro.TMP_Text>(_card, "m_Feedback");
            _feedback.color = ColorOf("A64D23");
            _claimLabel = FindChildComponent<TMPro.TMP_Text>(_card, "m_Claim/m_Label");
            _claimLabel.color = ColorOf("FFF8DD");
            var rules = EnergySystem.Rules;
            int seconds = rules.EnergyRecoverTime;
            string period = seconds % 60 == 0 ? $"{seconds / 60} 分钟" : $"{seconds} 秒";
            FindChildComponent<TMPro.TMP_Text>(_card, "m_Title").text = "补充体力";
            FindChildComponent<TMPro.TMP_Text>(_card, "m_Rule").text = $"每 {period}恢复 1 点，满额后暂停";
            FindChildComponent<TMPro.TMP_Text>(_card, "m_Buy/m_Label").text = $"{rules.EnergyCoinCost}金币 +{rules.EnergyCoinReward}体力";
            _buy = CreateWidget<XYButton>("m_Card/m_Buy");
            _claim = CreateWidget<XYButton>("m_Card/m_Claim");
            _buy.OnAddListener(Buy);
            _claim.OnAddListener(() => Watch().Forget());
            CreateWidget<XYButton>("m_Card/m_Close").OnAddListener(Close);
        }

        public void Open(RectTransform destination)
        {
            if (_popup.Visible)
                return;
            _target = destination;
            _feedback.text = "";
            _overlay.SetAsLastSibling();
            FitCard();
            _popup.Open(_overlay, _card);
            Tick(true);
        }

        private void FitCard()
        {
            var size = _overlay.rect.size;
            _popup.Resize(Mathf.Min(size.x / 900f, size.y / 920f));
        }

        protected override void OnUpdate() => Tick();

        internal void Tick(bool force = false)
        {
            if (_popup.Visible)
                FitCard();
            long now = EnergySystem.Now;
            if (!force && now == _lastSecond)
                return;
            _lastSecond = now;
            EnergySystem.Sync();
            long left = Math.Max(0, EnergySystem.Wallet.nextEnergyAt - now);
            if (!_popup.Visible)
                return;
            int remaining = EnergyVideo.Left;
            _claim.Interactable = !_watching && _flight == null && remaining > 0;
            _claimLabel.text = remaining > 0 ? $"+{EnergyVideo.Reward}  ({remaining}/{EnergyVideo.Offer.DailyLimit})" : Localization.LocalizationHelper.GetLocalText(Localization.LanguageKey.recycle_got);
            _balance.text = $"{PropDefine.Energy}/{PropDefine.MaxEnergy}";
            _next.text = left > 0 ? $"下次恢复  <color=#C9500B>{left / 60:00}:{left % 60:00}</color>" : "体力已满";
        }

        private void Buy()
        {
            if (_watching || _flight != null || !_popup.Visible)
                return;
            if (!EnergySystem.TryBuy())
            {
                _feedback.text = PropDefine.CoinCount < EnergySystem.Rules.EnergyCoinCost ? $"金币不足，当前有 {PropDefine.CoinCount} 金币" : "暂时无法购买";
                return;
            }

            FlyReward();
        }

        private async UniTask Watch()
        {
            if (_watching || _flight != null)
                return;
            int request = _version;
            _watching = true;
            _buy.Interactable = _claim.Interactable = false;
            _feedback.text = "";
            try
            {
                var result = await EnergyVideo.Watch(() => request == _version && _popup.Visible);
                if (request != _version)
                    return;
                if (result != EnergyVideo.Result.Granted)
                {
                    _feedback.text = result == EnergyVideo.Result.Loading ? "广告加载中，请稍后再试" : "未获得体力";
                    return;
                }

                FlyReward();
            }
            finally
            {
                if (request == _version)
                {
                    _watching = false;
                    _buy.Interactable = _flight == null;
                    Tick(true);
                }
            }
        }

        private void FlyReward()
        {
            GameFeedback.Energy();
            _feedback.text = "";
            _buy.Interactable = _claim.Interactable = false;
            if (!_target || !_target.gameObject.activeInHierarchy)
            {
                RequestClose?.Invoke();
                return;
            }

            _bolt.gameObject.SetActive(true);
            _bolt.position = _hero.position;
            _bolt.localScale = _card.localScale;
            _flight = DOTween.Sequence().SetUpdate(true).SetLink(_overlay.gameObject);
            _flight.Append(_bolt.DOMove(_target.position, .42f).SetEase(DG.Tweening.Ease.InOutQuad));
            _flight.Join(_bolt.DOScale(_card.localScale * .5f, .42f));
            _flight.OnComplete(() =>
            {
                _flight = null;
                _bolt.gameObject.SetActive(false);
                Close();
            });
        }

        private void Close()
        {
            if (!_watching && _flight == null)
                RequestClose?.Invoke();
        }

        public void Dismiss(Action done) => _popup.Close(done);
        protected override void OnClose()
        {
            _target = null;
            _version++;
            _flight?.Kill();
            _flight = null;
            _watching = false;
            if (!_overlay)
                return;
            _buy.Interactable = _claim.Interactable = true;
            _bolt.gameObject.SetActive(false);
            _popup.Reset();
        }
    }
}
