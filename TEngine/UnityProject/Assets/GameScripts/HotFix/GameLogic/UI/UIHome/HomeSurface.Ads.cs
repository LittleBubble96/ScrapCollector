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
        RectTransform energyRow;
        readonly RectTransform[] boxRows=new RectTransform[shopKeys.Length];

        static TMPro.TMP_Text ShopLabel(Transform parent,string name) =>
            parent.Find("m_"+name).GetComponent<TMPro.TMP_Text>();

        void BindShop()
        {
            energyRow=(RectTransform)shop.Find("m_EnergyRoot");
            Bind((RectTransform)energyRow.Find("m_Buy"),BuyEnergy);
            Bind((RectTransform)energyRow.Find("m_Video"),()=>WatchEnergy().Forget());
            for(int i=0;i<boxRows.Length;i++)
            {
                var ad=Offer(shopKeys[i]);
                var row=boxRows[i]=(RectTransform)shop.Find("m_Product"+i+"Root");
                row.Find("m_Icon").GetComponent<UnityEngine.UI.Image>().sprite=art[BoxIcon(ad.BoxId)];
                Bind((RectTransform)row.Find("m_Video"),()=>
                    WatchOffer(ad,()=>active==4,()=>GrantBoxes(ad),()=>{
                        DrawShop();
                        Notify(L(K.ad_stored));
                    }).Forget());
            }
        }

        void ResizeShop(float extra)
        {
            // Extend the sheet under the navigation bar. Keep controls at their design size.
            var bg=(RectTransform)shop.Find("m_SheetRoot");
            Place(bg,450,886+extra*.5f,850,1104+extra);
            for(int i=0;i<boxRows.Length;i++)
            {
                float offset=extra*(i+1)/4;
                Place(boxRows[i],450,840+i*198+offset,900,230);
                var line=(RectTransform)shop.Find("m_Divider"+i);
                Place(line,450,741+i*198+extra*(i+.5f)/4,796,4);
            }
        }

        void BuyEnergy()
        {
            if(watching)return;
            var rules=EnergySystem.Rules;
            if(!EnergySystem.TryBuy())
            {
                Notify(L(K.recycle_coins)+" "+PropDefine.CoinCount+" / "+rules.EnergyCoinCost);
                return;
            }
            GameFeedback.Energy();
            Notify(Format(K.shop_energy_gain,rules.EnergyCoinReward));
        }

        void ShowShopOffer(RectTransform row,string title,string limitKey,int left,int limit)
        {
            ShopLabel(row,"Title").text=title;
            ShopLabel(row,"Left").text=Format(limitKey,"<color=#479822>"+left,limit+"</color>");
            var video=row.Find("m_Video");
            video.gameObject.SetActive(left>0);
            ShopLabel(video,"Label").text=L(K.shop_watch_claim);
            var taken=ShopLabel(row,"Taken");
            taken.gameObject.SetActive(left<=0);
            taken.text=L(K.shop_limit);
        }

        void DrawEnergyProduct()
        {
            var rules=EnergySystem.Rules;
            displayedEnergyLeft=EnergyVideo.Left;
            ShowShopOffer(energyRow,Format(K.shop_energy_gain,rules.EnergyCoinReward),
                K.shop_video_left,displayedEnergyLeft,EnergyVideo.Offer.DailyLimit);
            ShopLabel(energyRow.Find("m_Buy"),"Label").text=rules.EnergyCoinCost.ToString();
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
                    Notify(Format(K.shop_energy_gain,EnergyVideo.Reward));
                }
                else Notify(L(result==EnergyVideo.Result.Loading?K.recycle_loading:K.recycle_cancel));
            }
            finally {watching=false;}
        }

        void DrawShop()
        {
            Daily.ResetIfNeeded(DateTime.Now);
            ShopLabel(shop.Find("m_AwningRoot"),"Title").text=L(K.recycle_shop);
            ShopLabel(shop,"Reset").text=L(K.ad_midnight);
            DrawEnergyProduct();
            for(int i=0;i<boxRows.Length;i++)
            {
                var ad=Offer(shopKeys[i]);
                ShowShopOffer(boxRows[i],L(adBoxes[ad.BoxId-1]),K.ad_available,
                    Daily.Remaining(ad),ad.DailyLimit);
            }
        }

        void DrawOrderOffer(RectTransform p)
        {
            Daily.ResetIfNeeded(DateTime.Now);
            int amount = Bag.bonusCoins;
            bool coins = amount>0;
            var ad = Offer(coins ? "order_coins" : "order_parcel");
            bool ready = !Bag.bonusCoinsClaimed && Daily.Remaining(ad)>0;
            var icon = p.Find("m_Icon").GetComponent<UnityEngine.UI.Image>();
            var value = SummaryText(p,"Value");
            var video = (RectTransform)p.Find("m_VideoRoot");
            var notice = SummaryText(p,"Notice");
            icon.gameObject.SetActive(ready);
            value.gameObject.SetActive(ready);
            video.gameObject.SetActive(ready);
            notice.gameObject.SetActive(!ready);
            string reward = coins ? Format(K.summary_gold,amount*ad.Amount) : L(adBoxes[ad.BoxId-1])+" ×"+ad.Amount;
            if (!ready)
            {
                notice.text = Bag.bonusCoinsClaimed ? Format(K.summary_claimed,reward) : L(K.summary_limit);
                return;
            }
            icon.sprite = art[coins ? "clay-coin" : BoxIcon(ad.BoxId)];
            value.text = reward;
            SummaryText(video,"Label").text = L(K.ad_order_gift);
            int wins = Bag.wins;
            Bind(video,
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
                },RefreshSummary).Forget());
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
