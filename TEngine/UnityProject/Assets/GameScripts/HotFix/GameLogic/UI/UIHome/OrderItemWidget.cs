using System;
using K = GameLogic.Localization.LanguageKey;
using GameLogic.Localization;
using DG.Tweening;
using GameConfig.gallery;
using TMPro;
using UnityEngine;
using Image = UnityEngine.UI.Image;

namespace GameLogic
{
    internal sealed class OrderItemWidget : ClayWidget
    {
        private Order _order;
        private Image _background, _tier;
        private RectTransform _badge;
        private RectTransform _tick;
        private GameObject _ring, _inner, _high;
        private TMP_Text _newLabel, _title, _items, _highLabel, _tierLabel;
        internal Action<Order> Selected, Help;

        protected override void OnCreate()
        {
            base.OnCreate();
            _background = transform.GetComponent<Image>();
            _tier = FindChildComponent<Image>("m_TierRoot");
            _badge = FindChildComponent<RectTransform>("m_NewRoot");
            _tick = FindChildComponent<RectTransform>("m_Tick");
            _ring = FindChild("m_Ring").gameObject;
            _inner = FindChild("m_Inner").gameObject;
            _high = FindChild("m_HighRoot").gameObject;
            _newLabel = FindChildComponent<TMP_Text>("m_NewRoot/m_Label");
            _title = FindChildComponent<TMP_Text>("m_Name");
            _items = FindChildComponent<TMP_Text>("m_Items");
            _highLabel = FindChildComponent<TMP_Text>("m_HighRoot/m_Label");
            _tierLabel = FindChildComponent<TMP_Text>("m_TierRoot/m_Label");
            FindChildComponent<TMP_Text>("m_HelpRoot/m_Label").text = "?";
            CreateWidget<XYButton>("m_HelpRoot").OnAddListener(() => Help?.Invoke(_order));
            CreateWidget<XYButton>(gameObject).OnAddListener(() => Selected?.Invoke(_order));
        }

        internal void Render(Order order, bool chosen, bool isNew, string tierKey, Color tierColor)
        {
            _order = order;
            SetSelected(chosen, false);
            _badge.DOKill();
            _badge.localScale = Vector3.one;
            _badge.gameObject.SetActive(isNew);
            if (isNew)
                _newLabel.text = LocalizationHelper.GetLocalText(K.orders_new);
            _title.text = LocalizationHelper.GetLocalText(order.TitleKey);
            _title.fontSizeMin = isNew ? 16f : 25.85f;
            Place(_title.rectTransform, isNew ? 233 : 265, 55, isNew ? 238 : 302, 68);
            _items.text = string.Format(LocalizationHelper.GetLocalText(K.orders_items), order.PieceCount);
            _high.SetActive(order.IsHighReward);
            _highLabel.text = LocalizationHelper.GetLocalText(K.orders_high);
            _tier.color = tierColor;
            _tierLabel.text = LocalizationHelper.GetLocalText(tierKey);
        }

        internal void SetSelected(bool chosen, bool animate)
        {
            bool showTick = chosen && !_tick.gameObject.activeSelf;
            _tick.DOKill();
            _tick.localScale = Vector3.one;
            _ring.SetActive(!chosen);
            _inner.SetActive(!chosen);
            _tick.gameObject.SetActive(chosen);
            _background.color = ColorOf(chosen ? "FFDE70" : "FFF9ED");
            if (animate && showTick)
                _tick.DOScale(1f, .2f).From(.65f).SetEase(Ease.OutBack).SetUpdate(true).SetLink(gameObject);
        }

        internal void Highlight()
        {
            _badge.DOScale(1f, .28f).From(.72f).SetDelay(.16f).SetEase(Ease.OutBack).SetUpdate(true).SetLink(gameObject);
        }

        protected override void OnClose()
        {
            _tick.DOKill();
            _badge.DOKill();
        }
    }
}
