using System.Collections.Generic;
using System.Linq;
using DG.Tweening;
using GameLogic.Data;
using UnityEngine;

namespace GameLogic
{
    internal sealed partial class HomeSurface
    {
        private Sequence _delivery;
        private RectTransform _deliveryRoot;
        // 回执已经结算。这里只读进度，跳过和正常结束共用同一套清理。
        private readonly List<RectTransform> _deliveryTargets = new();
        private readonly List<RectTransform> _previousLooks = new();
        private void StopDelivery()
        {
            _delivery?.Kill();
            _delivery = null;
            if (_deliveryRoot)
                _deliveryRoot.gameObject.SetActive(false);
            foreach (var target in _deliveryTargets)
                if (target)
                    target.localScale = Vector3.one;
            _deliveryTargets.Clear();
            foreach (var old in _previousLooks)
            {
                _scene.ReleasePreview(old);
                if (old)
                    old.gameObject.SetActive(false);
            }

            _previousLooks.Clear();
        }

        private void Deliver(BoxReceipt receipt)
        {
            StopDelivery();
            Switch(0);
            _deliveryRoot = Node(_panel, "DeliveryRoot", 450, 800, 900, 1600);
            CenterCard(_deliveryRoot);
            _deliveryRoot.SetAsLastSibling();
            HideChildren(_deliveryRoot);
            var skip = Node(_deliveryRoot, "SkipDeliveryRoot", 450, 800, 4000, 6000);
            Bind(skip, StopDelivery, false);
            var banner = Pic(_deliveryRoot, "Banner", "collection-panel", 450, 1298, 770, 156, true).rectTransform;
            var label = Local(banner, "Status", "", 385, 51, 725, 39);
            bool chinese = Localization.GameLocalizationManager.Instance.CurrentLanguageCode == "Ch";
            Local(banner, "Skip", chinese ? "点击跳过" : "Tap to skip", 385, 111, 380, 29, "966036");
            _delivery = DOTween.Sequence().SetUpdate(true).SetLink(_panel.gameObject);
            int number = 0;
            foreach (int id in receipt.ids.Distinct())
            {
                var item = _tables.TbCollectible.Get(id);
                int before = receipt.previous[System.Array.IndexOf(receipt.ids, id)];
                int old = Rules.Thresholds.Count(n => n <= before);
                int level = Bag.Level(id, Rules);
                if (before == Bag.Count(id))
                    continue;
                if (Relic.Find(id) != null)
                {
                    string message = ItemTitle(item) + "  " + RelicState(id);
                    _delivery.AppendCallback(() => label.text = message);
                    _delivery.AppendInterval(1.25f);
                    continue;
                }
                var rows = _tables.TbDisplay.DataList.Where(r => r.CollectibleId == id && r.Level == level).OrderByDescending(r => r.Primary).ToArray();
                if (rows.Length == 0)
                    continue;
                var target = _decor.Find("m_Display" + rows[0].Id + "Root") as RectTransform;
                if (!target)
                    continue;
                Vector2 end = _deliveryRoot.InverseTransformPoint(target.position);
                float start = _delivery.Duration();
                var flight = Pic(_deliveryRoot, "Flight" + number, "col-" + item.Key, 450, 1050, 185, 185).rectTransform;
                flight.localScale = Vector3.zero;
                int goal = Rules.Thresholds[Mathf.Min(level, Rules.Thresholds.Count - 1)];
                string name = ItemTitle(item);
                string info = old == 0 ? (chinese ? "新藏品" : "New") : level > old ? (chinese ? "藏品升级" : "Level up") : "";
                int after = Bag.Count(id);
                string prefix = info + "  " + name + "   ";
                _delivery.AppendCallback(() => label.text = prefix + before + " / " + goal);
                _delivery.Append(flight.DOScale(1, .18f).SetEase(Ease.OutBack));
                _delivery.Append(flight.DOAnchorPos(end - Vector2.up * 800, .48f).SetEase(Ease.InOutSine));
                _delivery.Join(flight.DOScale(.42f, .48f));
                _delivery.Append(flight.DOScale(0, .1f));
                _delivery.InsertCallback(start + .64f, () => label.text = prefix + after + " / " + goal);
                if (level > old)
                {
                    if (old > 0)
                    {
                        var previous = _tables.TbDisplay.DataList.Find(r => r.CollectibleId == id && r.Level == old && r.Primary);
                        if (previous != null)
                        {
                            var look = Node(_decor, "Previous" + number + "Root", previous.X, (previous.Y - previous.H * .5f), previous.W, previous.H);
                            look.localScale = Vector3.one;
                            _scene.ShowPiece(look, previous, true);
                            _previousLooks.Add(look);
                            _delivery.Insert(start + .49f, look.DOScale(0, .18f).SetEase(Ease.InBack));
                        }

                        _delivery.InsertCallback(start + .65f, GameFeedback.Upgrade);
                    }

                    foreach (var row in rows)
                    {
                        var node = _decor.Find("m_Display" + row.Id + "Root") as RectTransform;
                        if (!node)
                            continue;
                        _deliveryTargets.Add(node);
                        node.localScale = Vector3.zero;
                        _delivery.Insert(start + .66f, node.DOScale(1f, .38f).SetEase(Ease.OutBack));
                    }
                }
                else
                {
                    _deliveryTargets.Add(target);
                    _delivery.Insert(start + .66f, target.DOPunchScale(Vector3.one * .22f, .32f, 3));
                    _delivery.InsertCallback(start + .7f, GameFeedback.Pick);
                }

                var burst = Pic(_deliveryRoot, "Burst" + number, "detail-rays", 450 + end.x, 800 - end.y, 250, 250, false, "FFEF90");
                burst.rectTransform.SetAsFirstSibling();
                burst.rectTransform.localScale = Vector3.zero;
                _delivery.Insert(start + .59f, burst.rectTransform.DOScale(1, .22f));
                _delivery.Insert(start + .76f, burst.DOFade(0, .34f));
                number++;
            }

            int coins = receipt.converted?.Sum() ?? 0;
            if (coins > 0)
            {
                Vector2 end = _deliveryRoot.InverseTransformPoint(_header.CoinIcon.position);
                float start = _delivery.Duration();
                _delivery.AppendCallback(() => label.text = (chinese ? "重复转化  金币  +" : "Converted to coins  +") + coins);
                for (int j = 0; j < 4; j++)
                {
                    var coin = Pic(_deliveryRoot, "Coin" + j, "clay-coin", 375 + j * 50, 920, 83, 83).rectTransform;
                    coin.localScale = Vector3.zero;
                    _delivery.Insert(start + .07f * j, coin.DOScale(1, .16f).SetEase(Ease.OutBack));
                    _delivery.Insert(start + .16f + .07f * j, coin.DOAnchorPos(end - Vector2.up * 800, .5f).SetEase(Ease.InQuad));
                    _delivery.Insert(start + .55f + .07f * j, coin.DOScale(0, .14f));
                }

                _delivery.AppendCallback(GameFeedback.Coins);
            }

            _delivery.AppendInterval(.12f);
            _delivery.OnComplete(() =>
            {
                _delivery = null;
                StopDelivery();
            });
        }
    }
}
