using System;
using System.Linq;
using DG.Tweening;
using UnityEngine;

namespace GameLogic
{
    // 普通弹窗轻微回弹，气泡从点击位置展开。
    internal sealed class PopupMotion
    {
        private RectTransform _root, _card;
        private CanvasGroup _group;
        private Sequence _motion;
        private Vector2 _origin, _end;
        private bool _tip, _closing;
        private float _scale = 1f;
        public bool Visible => _root && !_closing;
        public bool Entering => Visible && _motion != null;

        public void Resize(float value)
        {
            if (value <= 0 || Mathf.Approximately(_scale, value))
                return;
            if (_card)
                _card.localScale *= value / _scale;
            _scale = value;
        }

        public void Open(RectTransform overlay, RectTransform content, Vector2? source = null)
        {
            if (Visible && _card == content)
                return;
            if (_root && _root != overlay)
                Reset();
            _motion?.Kill();
            _root = overlay;
            _card = content;
            _tip = source.HasValue;
            _closing = false;
            _root.gameObject.SetActive(true);
            if (!_root.TryGetComponent(out _group))
                _group = _root.gameObject.AddComponent<CanvasGroup>();
            _group.interactable = false;
            _group.alpha = 0;
            _end = _card.anchoredPosition;
            _origin = source ?? _end;
            _card.anchoredPosition = _origin;
            _card.localScale = Vector3.one * (_tip ? .72f : .78f) * _scale;
            float duration = _tip ? .15f : .22f;
            _motion = DOTween.Sequence().SetUpdate(true).SetLink(_root.gameObject);
            _motion.Append(_group.DOFade(1, duration * .7f));
            _motion.Insert(0, _card.DOScale(_scale * (_tip ? 1.025f : 1.035f), duration * .7f).SetEase(Ease.OutQuad));
            if (_tip)
                _motion.Insert(0, _card.DOAnchorPos(_end, duration * .7f).SetEase(Ease.OutQuad));
            _motion.Append(_card.DOScale(_scale, duration * .3f).SetEase(Ease.InOutSine));
            _motion.OnComplete(() =>
            {
                _motion = null;
                _card.localScale = Vector3.one * _scale;
                _group.interactable = true;
            });
        }

        public void Close(Action done = null)
        {
            if (!Visible)
                return;
            _closing = true;
            _motion?.Kill();
            _group.interactable = false;
            float duration = _tip ? .1f : .17f;
            _motion = DOTween.Sequence().SetUpdate(true).SetLink(_root.gameObject);
            _motion.Append(_group.DOFade(0, duration));
            _motion.Join(_card.DOScale(_scale * (_tip ? .72f : .78f), duration).SetEase(Ease.InQuad));
            if (_tip)
                _motion.Join(_card.DOAnchorPos(_origin, duration).SetEase(Ease.InQuad));
            _motion.OnComplete(() =>
            {
                _motion = null;
                Reset();
                done?.Invoke();
            });
        }

        public void Reset()
        {
            _motion?.Kill();
            _motion = null;
            if (_root)
                _root.gameObject.SetActive(false);
            _root = _card = null;
            _closing = false;
        }
    }
}
