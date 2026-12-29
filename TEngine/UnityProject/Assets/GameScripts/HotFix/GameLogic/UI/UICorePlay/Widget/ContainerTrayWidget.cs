using TMPro;
using UnityEngine;
using DG.Tweening;
using Ease = DG.Tweening.Ease;

namespace GameLogic
{
    // 不创建额外窗口。计数条、飞行图标和文字都在本局 HUD 中复用。
    internal sealed class ContainerTrayWidget : UIWidget
    {
        private RectTransform _panel, _tray, _flyer;
        private UnityEngine.UI.Image _icon, _flying;
        private TMP_Text _count;
        private Canvas _canvas;

        protected override void OnCreate()
        {
            base.OnCreate();
            _panel = rectTransform;
            _tray = FindChildComponent<RectTransform>("m_PickupTray");
            var background = FindChildComponent<UnityEngine.UI.Image>("m_HeaderRoot/EnergyRoot/energy-bg");
            _tray.GetComponent<UnityEngine.UI.Image>().sprite = background.sprite;
            _tray.anchorMin = _tray.anchorMax = new Vector2(1, .5f);
            _icon = FindChildComponent<UnityEngine.UI.Image>(_tray, "m_Icon");
            _count = FindChildComponent<TMP_Text>(_tray, "m_Count");
            _flying = FindChildComponent<UnityEngine.UI.Image>("m_FlyingBox");
            _icon.preserveAspect = _flying.preserveAspect = true;
            _flyer = _flying.rectTransform;
            _flyer.anchorMin = _flyer.anchorMax = Vector2.one * .5f;
            Hide();
        }

        protected override void OnClose() => Hide();
        public void Hide()
        {
            _count.rectTransform.localScale = Vector3.one;
            _tray.gameObject.SetActive(false);
            _flyer.gameObject.SetActive(false);
            _icon.sprite = _flying.sprite = null;
        }

        public void Play(ContainerFlight flight)
        {
            // 预加载时窗口还可能没有挂到正式画布上。
            if (!_canvas)
                _canvas = _panel.GetComponentInParent<Canvas>(true).rootCanvas;
            Camera camera = _canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _canvas.worldCamera;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_panel, flight.Screen, camera, out var start);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_panel, flight.Screen + Vector2.right * flight.Pixels, camera, out var right);
            float scale = Mathf.Min(1f, _panel.rect.width / 1080f);
            float inset = (Screen.width - Screen.safeArea.xMax) * _panel.rect.width / Screen.width;
            float endX = -129 * scale - inset;
            float y = _panel.rect.height * .16f;
            _tray.anchoredPosition = new Vector2(144 * scale, y);
            _tray.localScale = Vector3.one * scale;
            _icon.sprite = _flying.sprite = flight.Sprite;
            _icon.rectTransform.localScale = Vector3.one;
            _count.rectTransform.localScale = Vector3.one;
            _count.text = "×" + flight.Count;
            _flyer.anchoredPosition = start;
            _flyer.sizeDelta = Vector2.one * Vector2.Distance(start, right);
            _flyer.localEulerAngles = Vector3.forward * flight.Angle;
            _flyer.localScale = Vector3.one;
            _tray.gameObject.SetActive(true);
            _flyer.gameObject.SetActive(true);
            var target = new Vector2(_panel.rect.width * .5f + endX - 54 * scale, y);
            var seq = flight.Animation;
            seq.Append(_tray.DOAnchorPosX(endX, .18f).SetEase(Ease.OutCubic));
            seq.Append(_flyer.DOAnchorPos(target, .30f).SetEase(Ease.InOutSine));
            seq.Join(_flyer.DOSizeDelta(Vector2.one * (92 * scale), .30f));
            seq.Join(_flyer.DOLocalRotate(Vector3.zero, .30f));
            seq.AppendCallback(() =>
            {
                _flyer.gameObject.SetActive(false);
                _count.text = "×" + (flight.Count + 1);
                GameFeedback.Slot();
            });
            seq.Append(_icon.rectTransform.DOPunchScale(Vector3.one * .22f, .22f, 2));
            seq.Join(_count.rectTransform.DOPunchScale(Vector3.one * .28f, .22f, 2));
            seq.AppendInterval(.38f);
            seq.Append(_tray.DOAnchorPosX(144 * scale, .18f).SetEase(Ease.InCubic));
            seq.OnKill(Hide);
        }
    }
}
