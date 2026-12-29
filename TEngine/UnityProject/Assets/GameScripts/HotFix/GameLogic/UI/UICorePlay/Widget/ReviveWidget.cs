using System;
using K = GameLogic.Localization.LanguageKey;
using GameLogic.Localization;
using GameLogic.GamePlay.CorePlay;
using TMPro;
using UnityEngine;

namespace GameLogic
{
    internal sealed class ReviveWidget : UIWidget
    {
        private readonly UIAnimation _intro = new();
        private readonly PopupMotion _popup = new PopupMotion();
        private RectTransform _overlay, _card, _picked, _illustration;
        private readonly RectTransform[] _boxes = new RectTransform[3];
        private readonly int[] _counts = new int[3];
        private TMP_Text _title, _progress, _note, _hint, _coin, _video, _reselect;
        internal Action<bool> Revive;
        internal Action Orders;
        private readonly TMP_Text[] _countLabels = new TMP_Text[3];

        protected override void OnCreate()
        {
            base.OnCreate();
            _overlay = rectTransform;
            _overlay.SetAsLastSibling();
            _card = FindChildComponent<RectTransform>(_overlay, "m_CardRoot");
            _illustration = FindChildComponent<RectTransform>(_card, "m_ReturnRoot");
            _picked = FindChildComponent<RectTransform>(_card, "m_PickedRoot");
            for (int i = 0; i < _boxes.Length; i++)
                _boxes[i] = FindChildComponent<RectTransform>(_picked, "m_Box" + (i + 1) + "Root");
            for (int i = 0; i < _boxes.Length; i++)
                _countLabels[i] = FindChildComponent<TMP_Text>(_boxes[i], "m_Count");
            _title = FindChildComponent<TMP_Text>(_card, "m_Title");
            _progress = FindChildComponent<TMP_Text>(_picked, "m_Progress");
            _note = FindChildComponent<TMP_Text>(_picked, "m_Note");
            var actions = FindChild(_card, "m_ActionsRoot");
            _hint = FindChildComponent<TMP_Text>(actions, "m_Hint");
            TMP_Text Choice(string path, UnityEngine.Events.UnityAction click)
            {
                var button = FindChildComponent<RectTransform>(actions, path);
                CreateWidget<XYButton>(button.gameObject).OnAddListener(click);
                return FindChildComponent<TMP_Text>(button, "m_Label");
            }

            _coin = Choice("m_CoinRoot", () => Revive?.Invoke(true));
            _video = Choice("m_AdRoot", () => Revive?.Invoke(false));
            _reselect = Choice("m_OrdersRoot", () => Orders?.Invoke());
            _overlay.gameObject.SetActive(false);
        }

        public void Resize(Vector2 size)
        {
            _popup.Resize(Mathf.Min(size.x / 900f, size.y / 1080f));
        }

        public void Show(ScrapRound round)
        {
            if (round.State != ScrapRoundState.Full)
            {
                Close(null);
                return;
            }

            Array.Clear(_counts, 0, _counts.Length);
            int kinds = 0;
            foreach (int id in round.PickedBoxes)
                if (id > 0 && id <= _counts.Length && ++_counts[id - 1] == 1)
                    kinds++;
            bool hasBoxes = kinds > 0;
            _card.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, hasBoxes ? 884 : 744);
            _illustration.gameObject.SetActive(!hasBoxes);
            _picked.gameObject.SetActive(hasBoxes);
            string L(string key) => LocalizationHelper.GetLocalText(key);
            _title.text = L(K.revive_full);
            if (hasBoxes)
            {
                _progress.text = string.Format(L(K.revive_progress), "<color=#E65D1A>" + round.Remaining + "</color>");
                _note.text = L(K.order_picked);
                int column = 0;
                for (int i = 0; i < _boxes.Length; i++)
                {
                    var slot = _boxes[i];
                    slot.gameObject.SetActive(_counts[i] > 0);
                    if (_counts[i] == 0)
                        continue;
                    slot.anchoredPosition = new Vector2(225 * (column++ - (kinds - 1) * .5f), slot.anchoredPosition.y);
                    _countLabels[i].text = "×" + _counts[i];
                }
            }

            int returned = Math.Min(ScrapRound.MatchCount, round.Slots.Count);
            _hint.text = string.Format(L(hasBoxes ? K.revive_return : K.revive_retry), hasBoxes ? "<color=#4B9013>" + returned + "</color>" : returned.ToString());
            _coin.text = string.Format(L(K.revive_coins), GameDefine.PropTipCoinCost);
            _video.text = L(K.revive_video);
            _reselect.text = L(K.revive_orders);
            if (_popup.Visible) return;
            _popup.Open(_overlay, _card);
            _intro.Slide(_title.rectTransform, Vector2.up * 42);
            if (hasBoxes)
            {
                int index = 0;
                foreach (var box in _boxes)
                    if (box.gameObject.activeSelf) _intro.Pop(box, .54f, .07f + index++ * .05f);
            }
            else _intro.Pop(_illustration, .78f, .06f);
            _intro.Slide(_hint.rectTransform, Vector2.down * 34, .12f, .22f);
            _intro.Play();
        }

        public void Close(Action done)
        {
            _intro.Stop();
            _popup.Close(done);
        }

        public void Reset()
        {
            _intro.Stop();
            _popup.Reset();
        }

        protected override void OnClose() => Reset();
    }
}
