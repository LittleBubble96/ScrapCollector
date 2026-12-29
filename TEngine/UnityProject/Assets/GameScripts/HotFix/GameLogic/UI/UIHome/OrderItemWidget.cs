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
        private GameObject _tick, _ring, _inner, _high;
        private TMP_Text _newLabel, _title, _items, _highLabel, _tierLabel;
        internal Action<Order> Selected, Help;

        protected override void OnCreate()
        {
            base.OnCreate();
            _background = transform.GetComponent<Image>();
            _tier = FindChildComponent<Image>("m_TierRoot");
            _badge = FindChildComponent<RectTransform>("m_NewRoot");
            _tick = FindChild("m_Tick").gameObject;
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
            bool select = chosen && _order != null && _order.Id == order.Id && !_tick.activeSelf;
            _order = order;
            _background.DOKill();
            var tint = ColorOf(chosen ? "FFDE70" : "FFF9ED");
            _tick.transform.DOKill(true);
            if (select)
            {
                _background.DOColor(tint, .14f).SetUpdate(true).SetLink(gameObject);
                _tick.transform.DOScale(_tick.transform.localScale, .2f).From(Vector3.one * .35f)
                    .SetEase(Ease.OutBack).SetUpdate(true).SetLink(gameObject);
            }
            else _background.color = tint;
            _tick.SetActive(chosen);
            _ring.SetActive(!chosen);
            _inner.SetActive(!chosen);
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

        internal void Highlight()
        {
            _badge.DOScale(1f, .28f).From(.72f).SetDelay(.16f).SetEase(Ease.OutBack).SetUpdate(true).SetLink(gameObject);
            _background.DOColor(_background.color, .5f).From(ColorOf("FFEA93")).SetUpdate(true).SetLink(gameObject);
        }

        protected override void OnClose()
        {
            _tick.transform.DOKill(true);
            _badge.DOKill();
            _background.DOKill();
        }
    }
}
