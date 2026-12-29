using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GameLogic.Game.UI
{
    public class UIButtonScaleAnim : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        [SerializeField]
        private Transform _animTrans;
        internal UIWindow Window { get; set; }
        private Button _button;
        private Tweener _tween;
        private Vector3 _restScale;
        private bool _pressed;
        private void Awake()
        {
            if (!_animTrans)
                _animTrans = transform;
            _button = GetComponent<Button>();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (_pressed || !_button || !_button.isActiveAndEnabled || !_button.IsInteractable()
                || UIInteractionLock.Blocks(Window) || Window?.IsAnimating == true
                || eventData.button != PointerEventData.InputButton.Left)
                return;
            // 布局可能在 OnEnable 后才完成，连续点击时沿用第一次按下前的尺寸。
            if (_tween == null)
                _restScale = _animTrans.localScale;
            _tween?.Kill();
            _pressed = true;
            var target = Vector3.Scale(_restScale, new Vector3(.75f, .75f, 1f));
            _tween = _animTrans.DOScale(target, .1f).SetUpdate(true).SetAutoKill(false);
        }

        public void OnPointerUp(PointerEventData eventData) => Release();
        public void OnPointerExit(PointerEventData eventData) => Release();
        private void Release()
        {
            if (!_pressed)
                return;
            _pressed = false;
            _tween?.Kill();
            _tween = _animTrans.DOScale(_restScale, .07f).SetEase(Ease.OutBack).SetUpdate(true).OnKill(() => _tween = null);
        }

        private void OnDisable()
        {
            _pressed = false;
            if (_tween == null)
                return;
            _tween.Kill();
            _tween = null;
            if (_animTrans)
                _animTrans.localScale = _restScale;
        }
    }
}
