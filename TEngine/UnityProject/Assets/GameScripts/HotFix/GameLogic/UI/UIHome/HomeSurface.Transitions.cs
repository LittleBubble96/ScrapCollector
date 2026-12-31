using UnityEngine;
using TEngine;
using Ease = DG.Tweening.Ease;
using DG.Tweening;

namespace GameLogic
{
    internal sealed partial class HomeSurface
    {
        private readonly UIAnimation _pageIntro = new();
        private readonly UIAnimation _dialogIntro = new();
        private readonly UIAnimation _ambient = new();
        private readonly UIAnimation _rewardArrival = new();
        private readonly UIAnimation _rewardFeedback = new();
        private float _nextAccent;
        private bool _openedBefore;
        private Tween _previewFloat;

        internal void PresentHome()
        {
            if (_summaryOverlay || _modal.gameObject.activeSelf) return;
            PresentPage(!_openedBefore);
            _openedBefore = true;
        }

        private void StopPageMotion()
        {
            _pageIntro.Stop();
            _ambient.Stop();
            _rewardFeedback.Stop();
            _rewardArrival.Stop();
            _nextAccent = Time.unscaledTime + 2.7f;
        }

        private void CancelFlights()
        {
            foreach (var flight in _flights)
            {
                if (!flight) continue;
                flight.DOKill();
                flight.gameObject.SetActive(false);
            }
        }

        private void PresentPage(bool first = false)
        {
            StopPageMotion();
            if (_active == 0)
            {
                if (first)
                {
                    _pageIntro.Slide(_headerRoot, Vector2.up * (75 * _widgetScale));
                    _pageIntro.Slide(_nav, Vector2.down * (110 * _widgetScale), .03f);
                }
                _pageIntro.Pop(_sceneRoot, first ? .95f : .975f, 0, .32f);
                _pageIntro.Slide(_play, Vector2.down * (78 * _widgetScale), .05f);
                _pageIntro.Slide(_reselect, Vector2.down * (78 * _widgetScale), .08f);
                _pageIntro.Pop(_playLabel.rectTransform, .78f, .09f);
            }
            else
            {
                var page = _active switch { 1 => _tasks, 2 => _warehouseRoot, 3 => _albumRoot, _ => _shopRoot };
                Vector2 offset = Vector2.down * (164f * _widgetScale);
                _pageIntro.Slide(page, offset, 0, .36f);
                _pageIntro.Fade(page);
                if (_active != 4) _pageIntro.Slide(_sheet, Vector2.down * 164f, 0, .36f);
                switch (_active)
                {
                    case 1: AnimateTasks(); break;
                    case 2: _warehouse.Present(_pageIntro); break;
                    case 3: _album.Present(_pageIntro, 0); break;
                    case 4: _shop.Present(_pageIntro); break;
                }
            }
            _pageIntro.Play();
        }

        private void ChangeTaskTab(bool signing)
        {
            if (_signing == signing) return;
            StopPageMotion();
            _signing = signing;
            DrawTasks();
            _pageIntro.Fade(signing ? _taskPanel.Calendar : _taskPanel.Missions);
            AnimateTasks();
            _pageIntro.Play();
        }

        private void AnimateTasks()
        {
            if (_signing)
            {
                for (int i = 0; i < _checkInOrigins.Length; i++)
                {
                    var day = (RectTransform)_checkInOrigins[i].parent;
                    _pageIntro.Slide(day, Vector2.down * 52, .04f + i * .026f, .24f);
                    _pageIntro.Pop(day, .68f, .04f + i * .026f, .24f);
                }
                _pageIntro.Slide(_signNormal, Vector2.down * 55, .19f, .23f);
                _pageIntro.Slide(_signDouble, Vector2.down * 55, .2f, .23f);
                return;
            }

            _pageIntro.Fill(_taskFill, .09f);
            for (int i = 0; i < _missionRows.Length; i++)
                _pageIntro.Slide(_missionRows[i], Vector2.down * 74, .04f + i * .04f, .24f);
        }

        private void ChangeAlbum(int direction)
        {
            StopPageMotion();
            DrawAlbum();
            _album.Present(_pageIntro, direction);
            _pageIntro.Play();
        }

        private void Accent()
        {
            if (Time.unscaledTime < _nextAccent || _modal.gameObject.activeSelf ||
                _selectedSlot || _watching || _delivery != null || GameModule.UI.HasWindow<UIEnergy>() ||
                GameModule.UI.HasWindow<UISetting>()) return;
            _nextAccent = Time.unscaledTime + (_active == 4 ? 5.5f : 3.8f);
            _ambient.Stop();
            if (_active == 0)
            {
                _ambient.Pop(_playLabel.rectTransform, 1.09f, 0, .44f);
                if (_dailyDot.activeSelf) _ambient.Pop((RectTransform)_dailyDot.transform, 1.5f, .17f);
                if (_warehouseDot.activeSelf) _ambient.Pop((RectTransform)_warehouseDot.transform, 1.5f, .27f);
            }
            else if (_active == 1)
            {
                if (_signing && Daily.CanSign && Daily.nextSign < 6)
                    _ambient.Pop(_checkInOrigins[Daily.nextSign], 1.14f, 0, .45f);
                if (!_signing)
                {
                    for (int i = 0; i < _missionRows.Length; i++)
                        if (Daily.Ready(i) && !Daily.Taken(i))
                            _ambient.Pop(_claimLabels[i], 1.13f, i * .05f, .42f);
                    if (_prizeReady) _ambient.Spin(_prizeBox, -11);
                }
            }
            else if (_active == 4) _shop.Accent(_ambient);
            _ambient.Play();
        }

        private void StopDialogMotion()
        {
            _dialogIntro.Stop();
            _revealIntro.Stop();
            _previewFloat?.Kill();
            _previewFloat = null;
        }

        private void PresentPreview(RectTransform preview)
        {
            StopDialogMotion();
            _dialogIntro.Pop(preview, .72f);
            _dialogIntro.Play();
            float baseline = preview.anchoredPosition.y;
            _previewFloat = preview.DOAnchorPosY(baseline + 8, 1.25f).SetEase(Ease.InOutSine)
                .SetUpdate(true).SetLoops(-1, LoopType.Yoyo).SetLink(preview.gameObject)
                .OnKill(() =>
                {
                    if (preview) preview.anchoredPosition = new Vector2(preview.anchoredPosition.x, baseline);
                });
        }

        private void PresentSummary(RectTransform card)
        {
            _dialogIntro.Stop();
            _dialogIntro.Pop((RectTransform)card.Find("m_Title"), .58f, .04f);
            for (int i = 0; i < 2; i++)
            {
                var star = (RectTransform)card.Find(i == 0 ? "m_StarLeft" : "m_StarRight");
                _dialogIntro.Pop(star, .08f, .14f + i * .04f);
                _dialogIntro.Spin(star, i == 0 ? -65 : 65);
            }
            _dialogIntro.Slide((RectTransform)_confirmLabel.transform.parent, Vector2.down * 50, .2f, .23f);
            _dialogIntro.Slide((RectTransform)_nextLabel.transform.parent, Vector2.down * 50, .24f, .23f);
            _dialogIntro.Play();
        }

        private void PresentOrders(bool refreshed)
        {
            _dialogIntro.Stop();
            if (refreshed) _dialogIntro.Spin((RectTransform)_refreshArrows.transform, 260);
            else _dialogIntro.Slide(_ordersTitle.rectTransform, Vector2.up * 40);
            for (int i = 0; i < _orderRows.Length; i++)
            {
                var row = _orderRows[i];
                if (!row.Visible) continue;
                _dialogIntro.Slide(row.rectTransform, Vector2.down * 58, .055f + .04f * i, .24f);
                if (refreshed) _dialogIntro.Fade(row.rectTransform, .22f);
            }
            _dialogIntro.Play();
        }
    }
}
