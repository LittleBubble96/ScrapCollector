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
        RectTransform shop;
        static readonly string[] shopKeys={"shop_parcel","shop_small","shop_large"};
        static readonly string[] adBoxes={K.ad_parcel_box,K.ad_small_safe,K.ad_large_safe};
        static readonly string[] shopColors={"FFD4AB","D5EBC9","FFE49C"};
        AdPlacement Offer(string key)=>tables.TbAdPlacement.DataList.First(a=>a.Key==key);
        public string[] PageAds()=>tables.TbAdPlacement.DataList.Where(a=>a.Enabled)
            .Select(a=>a.AdId).Concat(new[]{AdIds.Tip,AdIds.DoubleReward})
            .Where(id=>!string.IsNullOrWhiteSpace(id)).Distinct().ToArray();

        void VideoButton(RectTransform parent,string name,string text,float x,float y,float w,Action click)
        {
            var button=Pic(parent,name,"clay-green",x,y,w,w*.36f).rectTransform;
            Pic(button,"Video","clay-video",w*.19f,w*.17f,w*.21f,w*.20f);
            Local(button,"Label",text,w*.61f,w*.17f,w*.62f,Mathf.Min(38,w*.14f));
            Bind(button,click);
        }

        async UniTask WatchOffer(AdPlacement ad,Func<bool> available,Action grant,Action refresh)
        {
            if(watching || !available())return;
            Daily.ResetIfNeeded(DateTime.Now);
            if(Daily.Remaining(ad)==0){refresh();return;}
            if(!AdSystem.IsAdAvailable(ad.AdId))
            {
                AdSystem.Preload(ad.AdId);
                Notify(L(K.recycle_loading));
                return;
            }
            var bag=Bag;
            watching=true;
            HideTips();
            try
            {
                bool earned=await AdSystem.ShowRewardedAdAsync(ad.AdId);
                if(!root || Bag!=bag || !available())return;
                if(!earned){ Notify(L(K.recycle_cancel));return; }
                Daily.ResetIfNeeded(DateTime.Now);
                if(Daily.Remaining(ad)==0){refresh();return;}
                grant();
                Daily.Record(ad);
                Save?.Invoke();
                RefreshWallet();
                warehouseDot.SetActive(Bag.unreadBoxes);
                refresh();
            }
            finally {watching=false;}
        }

        void GrantBoxes(AdPlacement ad)
        {
            for(int i=0;i<ad.Amount;i++)Bag.boxes.Add(ad.BoxId);
            Bag.unreadBoxes=true;
            GameFeedback.Unlock();
        }

        int displayedEnergyLeft;
        void DrawEnergyProduct()
        {
            var rules=EnergySystem.Rules;
            var card=Pic(shop,"EnergyProduct","detail-base",450,560,781,211,true,"FFF1B8").rectTransform;
            HideChildren(card);
            Pic(card,"Icon","clay-energy",116,105,144,153);
            Pic(card,"Line",null,221,105,3,130,false,"91543042");
            Local(card,"Title",L(K.recycle_energy)+" +"+rules.EnergyCoinReward,369,68,262,42);
            displayedEnergyLeft=EnergyVideo.Left;
            Pic(card,"VideoLimit","clay-video",273,139,42,40);
            Local(card,"Left",Format(K.ad_available,displayedEnergyLeft,EnergyVideo.Offer.DailyLimit),392,139,194,29);
            var buy=Pic(card,"ShopEnergyBuy","collection-action",636,60,234,84).rectTransform;
            Pic(buy,"Coin","clay-coin",48,40,51,51);
            Local(buy,"Price",rules.EnergyCoinCost.ToString(),143,40,125,36);
            Bind(buy,()=>{
                if(watching)return;
                if(!EnergySystem.TryBuy()){Notify(L(K.recycle_coins)+" "+PropDefine.CoinCount+" / "+rules.EnergyCoinCost);return;}
                GameFeedback.Energy();
                Notify(L(K.recycle_energy)+" +"+rules.EnergyCoinReward);
            });
            if(displayedEnergyLeft>0)
                VideoButton(card,"ShopEnergyAd","+"+EnergyVideo.Reward,636,151,234,()=>WatchEnergy().Forget());
            else Local(card,"Taken",L(K.recycle_got),636,151,214,34,"78805F");
        }

        async UniTask WatchEnergy()
        {
            if(watching)return;
            watching=true;
            try
            {
                var result=await EnergyVideo.Watch(()=>root && active==4);
                if(!root || active!=4)return;
                DrawEnergyProduct();
                if(result==EnergyVideo.Result.Granted)
                {
                    GameFeedback.Energy();
                    Notify(L(K.recycle_energy)+" +"+EnergyVideo.Reward);
                }
                else Notify(L(result==EnergyVideo.Result.Loading?K.recycle_loading:K.recycle_cancel));
            }
            finally {watching=false;}
        }

        void DrawShop()
        {
            HideChildren(shop);
            Daily.ResetIfNeeded(DateTime.Now);
            PageTitle(shop,"nav-bag",L(K.recycle_shop),214);
            Component<ShopAwning>(Node(shop,"Awning",450,301,849,101)).raycastTarget=false;
            Local(shop,"Gifts",L(K.ad_daily_gifts),201,403,292,44);
            Local(shop,"Reset",L(K.ad_midnight),684,403,304,32);
            DrawEnergyProduct();
            for(int i=0;i<shopKeys.Length;i++)
            {
                var ad=Offer(shopKeys[i]);
                var card=Pic(shop,"Product"+i+"Root","detail-base",450,790+i*219,781,196,true,shopColors[i]).rectTransform;
                HideChildren(card);
                if(ad.BoxId==3)
                {
                    Pic(card,"SparkA","col-star",40,31,29,29);
                    Pic(card,"SparkB","col-star",194,155,24,24);
                }
                Pic(card,"Icon",BoxIcon(ad.BoxId),116,95,151,148);
                Pic(card,"Line",null,221,95,3,120,false,"91543042");
                Local(card,"Title",L(adBoxes[ad.BoxId-1]),369,61,263,42);
                int left=Daily.Remaining(ad);
                Local(card,"Left",Format(K.ad_available,left,ad.DailyLimit),369,130,263,30);
                if(left>0)
                    VideoButton(card,"ShopAd"+i,L(K.recycle_claim),636,95,234,
                        ()=>WatchOffer(ad,()=>active==4,()=>GrantBoxes(ad),()=>{
                            DrawShop(); Notify(L(K.ad_stored));
                        }).Forget());
                else Local(card,"Taken",L(K.recycle_got),636,95,214,34,"78805F");
            }

        }

        void DrawOrderOffer(RectTransform p,int y)
        {
            bool coins=Bag.bonusCoins>0;
            var ad=Offer(coins?"order_coins":"order_parcel");
            bool ready=!Bag.bonusCoinsClaimed && Daily.Remaining(ad)>0;
            int amount=Bag.bonusCoins;
            if(coins)
            {
                Pic(p,"Coin","clay-coin",ready?188:312,y,84,84);
                Local(p,"CoinValue","+"+(Bag.bonusCoinsClaimed?amount*(1+ad.Amount):amount),ready?311:439,y,156,52);
            }
            else if(ready)
            {
                Pic(p,"ParcelBonus",BoxIcon(ad.BoxId),172,y,90,82);
                Local(p,"ParcelCount",L(adBoxes[ad.BoxId-1])+" ×"+ad.Amount,319,y,190,33);
            }
            else Text(p,"Bonus",Format(K.ad_cycle,Rules.Cycle-Bag.wins%Rules.Cycle),395,y,690,34);
            if(!ready)return;
            int wins=Bag.wins;
            VideoButton(p,"ExtraCoinsRoot",coins?Format(K.recycle_extra_coins,amount*ad.Amount):L(K.ad_order_gift),550,y,267,
                ()=>WatchOffer(ad,()=>Bag.pendingSummary && Bag.wins==wins && !Bag.bonusCoinsClaimed,()=>{
                    Bag.bonusCoinsClaimed=true;
                    if(coins)
                    {
                        data.gamePropData.coinCount+=amount*ad.Amount;
                        GameFeedback.Coins();
                    }
                    else
                    {
                        GrantBoxes(ad);
                        Bag.lastBoxCount+=ad.Amount;
                    }
                },ShowPending).Forget());
        }

        bool CanDrawExtra()=>opening!=null && !opening.extraDraw && Daily.Remaining(Offer("extra_draw"))>0;

        void DrawLootActions()
        {
            bool ready=CanDrawExtra();
            Place(continueButton,ready?211:395,1305,ready?338:433,120);
            Local(continueButton,"Label",L(K.ad_take),ready?169:216,54,ready?305:390,44);
            if(!ready)return;
            var receipt=opening;
            var ad=Offer("extra_draw");
            Local(lootPanel,"DrawLimit",Format(K.ad_draw_left,Daily.Remaining(ad)),395,1201,710,32);
            VideoButton(lootPanel,"ExtraDrawRoot",L(K.ad_draw_again),579,1305,338,
                ()=>WatchOffer(ad,()=>opening==receipt && Bag.receipt==receipt && !receipt.extraDraw,
                    ()=>Bag.AppendDraw(tables,data.gamePropData,random),()=>ShowContents(receipt,true)).Forget());
            var bonus=lootPanel.Find("m_GridRoot/m_Mystery");
            if(bonus)bonus.gameObject.SetActive(true);
        }
    }
}
