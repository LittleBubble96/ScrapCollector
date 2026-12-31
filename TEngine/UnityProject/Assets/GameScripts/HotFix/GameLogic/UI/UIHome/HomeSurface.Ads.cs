using Cysharp.Threading.Tasks;
using GameConfig.gallery;
using System;
using System.Linq;
using UnityEngine;
using K = GameLogic.Localization.LanguageKey;

namespace GameLogic
{
    internal sealed partial class HomeSurface
    {
        private RectTransform _shopRoot;
        private static readonly string[] shopKeys =
        {
            "shop_parcel",
            "shop_small",
            "shop_large"
        };
        private static readonly string[] adBoxes =
        {
            K.ad_parcel_box,
            K.ad_small_safe,
            K.ad_large_safe
        };
        private AdPlacement Offer(string key) => _tables.TbAdPlacement.DataList.First(a => a.Key == key);
        public string[] PageAds() => _tables.TbAdPlacement.DataList.Where(a => a.Enabled).Select(a => a.AdId).Concat(new[] { AdIds.Tip, AdIds.DoubleReward }).Where(id => !string.IsNullOrWhiteSpace(id)).Distinct().ToArray();
        private void VideoButton(RectTransform parent, string name, string text, float x, float y, float w, Action click)
        {
            var button = Pic(parent, name, "clay-green", x, y, w, w * .36f).rectTransform;
            Pic(button, "Video", "clay-video", w * .19f, w * .17f, w * .21f, w * .20f);
            Local(button, "Label", text, w * .61f, w * .17f, w * .62f, Mathf.Min(38, w * .14f));
            Bind(button, click);
        }

        private async UniTask WatchOffer(AdPlacement ad, Func<bool> available, Action grant, Action refresh)
        {
            if (_watching || !available())
                return;
            Daily.ResetIfNeeded(DateTime.Now);
            if (Daily.Remaining(ad) == 0)
            {
                refresh();
                return;
            }

            if (!AdSystem.IsAdAvailable(ad.AdId))
            {
                AdSystem.Preload(ad.AdId);
                Notify(L(K.recycle_loading));
                return;
            }

            var bag = Bag;
            int version = OwnerWindow.OpenVersion;
            _watching = true;
            HideTips();
            try
            {
                bool earned = await AdSystem.ShowRewardedAdAsync(ad.AdId);
                if (!IsCurrent(version) || Bag != bag || !available())
                    return;
                if (!earned)
                {
                    Notify(L(K.recycle_cancel));
                    return;
                }

                Daily.ResetIfNeeded(DateTime.Now);
                if (Daily.Remaining(ad) == 0)
                {
                    refresh();
                    return;
                }

                grant();
                Daily.Record(ad);
                Save?.Invoke();
                RefreshWallet();
                _warehouseDot.SetActive(Bag.unreadBoxes);
                refresh();
            }
            finally
            {
                if (IsCurrent(version))
                    _watching = false;
            }
        }

        private void GrantBoxes(AdPlacement ad)
        {
            for (int i = 0; i < ad.Amount; i++)
                Bag.boxes.Add(ad.BoxId);
            Bag.unreadBoxes = true;
            GameFeedback.Unlock();
        }

        private int _displayedEnergyLeft;
        private HomeShopWidget _shop;
        private void BindShop()
        {
            _shop = CreateWidget<HomeShopWidget>(_shopRoot.gameObject, false);
            _shop.Buy = BuyEnergy;
            _shop.WatchCoins = WatchShopCoins;
            _shop.WatchEnergy = () => WatchEnergy().Forget();
            _shop.WatchBox = WatchShopBox;
            for (int i = 0; i < shopKeys.Length; i++)
                _shop.SetIcon(i, GetBoxSprite(Offer(shopKeys[i]).BoxId));
        }

        private void WatchShopCoins()
        {
            var ad = Offer("shop_coins");
            bool granted = false;
            WatchOffer(ad, () => _active == 4, () =>
            {
                granted = Grant((Gift.Coins, ad.Amount), 1);
            }, () =>
            {
                DrawShop();
                if (!granted) return;
                GameFeedback.Coins();
                FlyGift(Gift.Coins, 7, _shop.CoinOrigin);
                Notify(Format(K.recycle_award, L(K.recycle_coins), ad.Amount));
            }).Forget();
        }

        private void WatchShopBox(int index)
        {
            var ad = Offer(shopKeys[index]);
            WatchOffer(ad, () => _active == 4, () =>
            {
                GrantBoxes(ad);
                FlyGift((Gift)ad.BoxId, 7, _shop.RewardOrigin(index));
            }, () =>
            {
                DrawShop();
                Notify(L(K.ad_stored));
            }).Forget();
        }

        private void BuyEnergy()
        {
            if (_watching)
                return;
            var rules = EnergySystem.Rules;
            if (!EnergySystem.TryBuy())
            {
                Notify(L(K.recycle_coins) + " " + PropDefine.CoinCount + " / " + rules.EnergyCoinCost);
                return;
            }

            GameFeedback.Energy();
            FlyGift(Gift.Energy, 7, _shop.RewardOrigin(-1));
            Notify(Format(K.shop_energy_gain, rules.EnergyCoinReward));
        }

        private static string LimitText(string key, int left, int limit) => Format(key, "<color=#479822>" + left, limit + "</color>");
        private void DrawEnergyProduct()
        {
            var rules = EnergySystem.Rules;
            _displayedEnergyLeft = EnergyVideo.Left;
            _shop.RenderEnergy(rules.EnergyCoinCost, Format(K.shop_energy_gain, rules.EnergyCoinReward), LimitText(K.shop_video_left, _displayedEnergyLeft, EnergyVideo.Offer.DailyLimit), _displayedEnergyLeft);
        }

        private async UniTask WatchEnergy()
        {
            if (_watching)
                return;
            int version = OwnerWindow.OpenVersion;
            _watching = true;
            try
            {
                var result = await EnergyVideo.Watch(() => IsCurrent(version) && _active == 4);
                if (!IsCurrent(version) || _active != 4)
                    return;
                DrawEnergyProduct();
                if (result == EnergyVideo.Result.Granted)
                {
                    GameFeedback.Energy();
                    FlyGift(Gift.Energy, 7, _shop.RewardOrigin(-1));
                    Notify(Format(K.shop_energy_gain, EnergyVideo.Reward));
                }
                else
                    Notify(L(result == EnergyVideo.Result.Loading ? K.recycle_loading : K.recycle_cancel));
            }
            finally
            {
                if (IsCurrent(version))
                    _watching = false;
            }
        }

        private void DrawShop()
        {
            Daily.ResetIfNeeded(DateTime.Now);
            _shop.SetTitle(L(K.recycle_shop), L(K.ad_midnight));
            var coins = Offer("shop_coins");
            _shop.RenderCoins($"{L(K.recycle_coins)} ×{coins.Amount}", Daily.Remaining(coins));
            DrawEnergyProduct();
            for (int i = 0; i < shopKeys.Length; i++)
            {
                var ad = Offer(shopKeys[i]);
                int left = Daily.Remaining(ad);
                _shop.RenderBox(i, L(adBoxes[ad.BoxId - 1]), LimitText(K.ad_available, left, ad.DailyLimit), left);
            }
        }

        private void DrawOrderOffer(RectTransform p)
        {
            Daily.ResetIfNeeded(DateTime.Now);
            int amount = Bag.bonusCoins;
            bool coins = amount > 0;
            var ad = Offer(coins ? "order_coins" : "order_parcel");
            bool ready = !Bag.bonusCoinsClaimed && Daily.Remaining(ad) > 0;
            var icon = p.Find("m_Icon").GetComponent<UnityEngine.UI.Image>();
            var value = SummaryText(p, "Value");
            var video = (RectTransform)p.Find("m_VideoRoot");
            var notice = SummaryText(p, "Notice");
            icon.gameObject.SetActive(ready);
            value.gameObject.SetActive(ready);
            video.gameObject.SetActive(ready);
            notice.gameObject.SetActive(!ready);
            string reward = coins ? Format(K.summary_gold, amount * ad.Amount) : L(adBoxes[ad.BoxId - 1]) + " ×" + ad.Amount;
            if (!ready)
            {
                notice.text = Bag.bonusCoinsClaimed ? Format(K.summary_claimed, reward) : L(K.summary_limit);
                return;
            }

            icon.sprite = art[coins ? "clay-coin" : BoxIcon(ad.BoxId)];
            value.text = reward;
            SummaryText(video, "Label").text = L(K.ad_order_gift);
        }

        private void ClaimOrderOffer()
        {
            if (!Bag.pendingSummary || Bag.bonusCoinsClaimed) return;
            int amount = Bag.bonusCoins;
            bool coins = amount > 0;
            var ad = Offer(coins ? "order_coins" : "order_parcel");
            int wins = Bag.wins;
            WatchOffer(ad, () => Bag.pendingSummary && Bag.wins == wins && !Bag.bonusCoinsClaimed, () =>
            {
                Bag.bonusCoinsClaimed = true;
                if (coins)
                {
                    _data.gamePropData.coinCount += amount * ad.Amount;
                    GameFeedback.Coins();
                }
                else
                {
                    GrantBoxes(ad);
                    Bag.lastBoxCount += ad.Amount;
                }
            }, RefreshSummary).Forget();
        }

        private bool CanDrawExtra() => _opening != null && !_opening.extraDraw && Daily.Remaining(Offer("extra_draw")) > 0;
        private void DrawLootActions()
        {
            bool ready = CanDrawExtra();
            Place(_continueButton, ready ? 211 : 395, 1305, ready ? 338 : 433, 120);
            Local(_continueButton, "Label", L(K.ad_take), ready ? 169 : 216, 54, ready ? 305 : 390, 44);
            if (!ready)
                return;
            var receipt = _opening;
            var ad = Offer("extra_draw");
            Local(_lootPanel, "DrawLimit", Format(K.ad_draw_left, Daily.Remaining(ad)), 395, 1201, 710, 32);
            VideoButton(_lootPanel, "ExtraDrawRoot", L(K.ad_draw_again), 579, 1305, 338, () => WatchOffer(ad, () => _opening == receipt && Bag.receipt == receipt && !receipt.extraDraw, () => Bag.AppendDraw(_tables, _data.gamePropData, _random), () => ShowContents(receipt, true)).Forget());
            var bonus = _lootPanel.Find("m_GridRoot/m_Mystery");
            if (bonus)
                bonus.gameObject.SetActive(true);
        }
    }
}
