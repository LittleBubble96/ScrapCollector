using System;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using GameLogic.Data;
using GameLogic.Localization;
using TMPro;
using UnityEngine;
using K = GameLogic.Localization.LanguageKey;

namespace GameLogic
{
    internal sealed partial class HomeSurface
    {
        static readonly string[] navKeys = { K.recycle_home, K.recycle_tasks, K.recycle_stock, K.recycle_album, K.recycle_shop };
        static readonly string[] filters = { K.recycle_all, K.recycle_green, K.recycle_blue, K.recycle_purple, K.recycle_gold, K.recycle_red };
        static readonly string[] boxLabels = { K.recycle_parcel, K.recycle_small, K.recycle_large };
        static readonly string[] objectives = { K.recycle_one, K.recycle_match, K.recycle_collect, K.recycle_open, K.recycle_three };
        // 奖励为 (资源, 数量)。箱子使用仓库配置 ID，金币和体力使用独立枚举。
        enum Gift { Coins, Parcel, Small, Large, Energy }
        static readonly (Gift kind,int count)[] weekly =
        {
            (Gift.Coins,100),(Gift.Energy,1),(Gift.Coins,200),(Gift.Parcel,1),
            (Gift.Energy,2),(Gift.Coins,300),(Gift.Large,1)
        };
        static readonly (Gift kind,int count)[] rewards =
        {
            (Gift.Coins,50),(Gift.Coins,100),(Gift.Coins,100),(Gift.Energy,1),(Gift.Coins,150),(Gift.Small,1)
        };
        static string Icon(Gift kind) => kind switch
        {
            Gift.Coins => "clay-coin", Gift.Energy => "clay-energy", _ => BoxIcon((int)kind)
        };

        RectTransform tasks, pageBase, sheet, wallpaper;
        readonly RectTransform[] rewardOrigins = new RectTransform[6];
        readonly RectTransform[] checkInOrigins = new RectTransform[7];
        readonly string[] taskIcons = {"nav-task","can-red","nav-warehouse","parcel-large","nav-task"};
        readonly RectTransform[] flights = new RectTransform[7];
        TMP_FontAsset localeFont;
        TMP_Text countdown;
        GameObject dailyDot;
        bool signing, watching;
        float rowSpace;
        long tick;
        DailyProgress Daily => Bag.daily;
        static string L(string key) => LocalizationHelper.GetLocalText(key);
        static string Format(string key, params object[] args) => string.Format(L(key),args);
        TMP_Text Local(RectTransform p,string name,string value,float x,float y,float w,float size,string tint=Brown)
        {
            var label=Text(p,name,value,x,y,w,size,tint);
            label.font=localeFont;
            return label;
        }

        void BuildPages(Transform library)
        {
            localeFont=library.Find("m_LocaleFont").GetComponent<TMP_Text>().font;
            shop=(RectTransform)panel.Find("m_ShopRoot");
            BindShop();
            shop.gameObject.SetActive(false);
            tasks=Node(panel,"TaskRoot",450,800,900,1600);
            tasks.gameObject.SetActive(false);
            // 二级页面共用背景。资源栏和底部导航始终在内容上方。
            pageBase=Node(panel,"PageBaseRoot",450,800,900,1600);
            pageBase.SetAsFirstSibling();
            var pattern=Pic(pageBase,"Wallpaper","daily-pattern",450,800,900,1600);
            pattern.type=UnityEngine.UI.Image.Type.Tiled;
            wallpaper=pattern.rectTransform;
            sheet=Pic(pageBase,"Sheet",null,450,900,824,1500,false,"FFF4DE").rectTransform;
            pageBase.gameObject.SetActive(false);
            header.SetSiblingIndex(nav.GetSiblingIndex());
            foreach (var old in new[]{"m_Tiles","m_Panel","m_Title","m_Heading","m_Back"})
                if(album.Find(old) is RectTransform r) r.gameObject.SetActive(false);
            dailyDot=Pic(icons[1].rectTransform,"Unread","daily-paper",96,10,22,22,true,"ED4432").gameObject;
            RefreshLanguage();
        }

        void ResizePages(float width,float height,float extra)
        {
            Place(wallpaper,450,800,width+8,height*2);
            // 底板独立于可滚动内容，下边一直延伸到导航背后。
            Place(sheet,450,190+height*.5f,824,height);
            float offset=Mathf.Min(extra*.55f,150);
            foreach(var p in new[]{album,warehouse,tasks,pageBase,shop})
                CenterCard(p,offset);
            // 长屏把额外高度分配给行间距，不拉长格子、图标和字体。
            rowSpace=Mathf.Min(360,extra+offset);
            ResizeShop(extra+offset);
            SpaceRows();
        }

        void SpaceRows()
        {
            void Move(Transform parent,string name,float baseline,float part)
            {
                if(!parent || !(parent.Find("m_"+name) is RectTransform r))return;
                r.anchoredPosition=new Vector2(r.anchoredPosition.x,-baseline-rowSpace*part);
            }
            for(int i=0;i<24;i++) Move(warehouse,"Cell"+i,373+i/4*181,(i/4+.3f)/6);
            for(int i=0;i<9;i++) Move(album,"Card"+i+"Root",622+i/3*249,(i/3+.6f)/4);
            Move(album,"Page",1289,.9f);
            Move(album,"Prev",1288,.9f);
            Move(album,"Next",1288,.9f);
            var list=tasks.Find("m_DailyRoot");
            var calendar=tasks.Find("m_CalendarRoot");
            Move(list,"ProgressRoot",444,.09f);
            for(int i=0;i<5;i++)Move(list,"Mission"+i,657+147*i,(i+1.3f)/6);
            for(int i=0;i<6;i++)Move(calendar,"Day"+i,522+i/3*258,.16f+i/3*.22f);
            Move(calendar,"Day6",1050,.62f);
            Move(calendar,"Normal",1265,.86f);
            Move(calendar,"Double",1265,.86f);
        }

        public void RefreshLanguage()
        {
            for(int i=0;i<captions.Length;i++)
            {
                captions[i].font=localeFont;
                captions[i].text=L(navKeys[i]);
            }
            if(active==1) DrawTasks();
            if(active==2) DrawWarehouse();
            if(active==3) DrawAlbum();
            if(active==4) DrawShop();
            if(active==0)
            {
                play.Find("m_Label").GetComponent<TMP_Text>().text=L(Bag.activeOrder>0 ? K.order_resume : K.orders_accept);
                reselect.Find("m_Label").GetComponent<TMP_Text>().text=L(K.revive_orders);
            }
            if(replaceMotion.Visible) RefreshReplaceText();
            RefreshSummary();
            if (OrdersVisible) DrawOrders();
        }

        void PageTitle(RectTransform p,string icon,string value,float y=188)
        {
            var bar=Pic(p,"PageHeading","daily-stitched",450,y,830,112,true,"13725A").rectTransform;
            Pic(bar,"Icon",icon,261,54,102,86);
            Local(bar,"Title",value,474,53,300,56,"FFF7D9");
        }

        void RefreshDaily()
        {
            Daily.ResetIfNeeded(DateTime.Now);
            dailyDot.SetActive(Daily.CanSign || Daily.HasReward);
        }

        RectTransform jackpot, prizeBox;
        readonly RectTransform[] sparkles = new RectTransform[4];
        bool jackpotReady, jackpotTaken, prizeReady;

        void TickDaily()
        {
            if (active == 1)
            {
                float t = Time.unscaledTime;
                if (signing && jackpot && !jackpotTaken)
                {
                    jackpot.localScale = Vector3.one * (jackpotReady ? 1 + .034f * Mathf.Sin(t*3.6f) : 1);
                    for (int i=0;i<sparkles.Length;i++)
                        sparkles[i].localScale = Vector3.one * (.66f + .54f * Mathf.Pow(Mathf.Max(0,Mathf.Sin(t*2.6f+i*2)),4));
                }
                if (!signing && prizeReady && prizeBox)
                {
                    float bounce = Mathf.Max(0,Mathf.Sin(t*4));
                    prizeBox.localScale = Vector3.one * (1 + .065f*bounce);
                    prizeBox.anchoredPosition = new Vector2(prizeBox.anchoredPosition.x,-99 + 9*bounce);
                }
            }
            long now=EnergySystem.Now;
            if(tick==now)return;
            tick=now;
            if(Daily.ResetIfNeeded(DateTime.Now))
            {
                RefreshDaily();
                RefreshSummary();
                if (OrdersVisible) DrawOrders();
                if(active==1) DrawTasks();
                if(active==4) DrawShop();
            }
            if(active==4 && displayedEnergyLeft!=EnergyVideo.Left) DrawEnergyProduct();
            if(active==1 && !signing && countdown)
                countdown.text=Format(K.recycle_reset,(DateTime.Today.AddDays(1)-DateTime.Now).ToString(@"hh\:mm\:ss"));
        }

        void DrawTasks()
        {
            RefreshDaily();
            for(int i=0;i<2;i++)
            {
                bool check=i==1, selected=check==signing;
                var tab=Pic(tasks,"Section"+i,"daily-stitched",244+i*412,218,414,122,true,
                    selected?"116D56":"C9E7B3").rectTransform;
                Pic(tab,"Icon",check?"col-clock":"nav-task",65,59,80,83);
                Local(tab,"Label",L(check?K.recycle_sign:K.recycle_daily),245,59,266,50,selected?"FFF9DF":"275338");
                Pic(tab,"Dot","daily-paper",376,29,21,21,true,"F34437").gameObject.SetActive(!selected && (check?Daily.CanSign:Daily.HasReward));
                Bind(tab,()=>{signing=check; DrawTasks();});
            }
            var list=Node(tasks,"DailyRoot",450,805,900,1610);
            var calendar=Node(tasks,"CalendarRoot",450,805,900,1610);
            list.gameObject.SetActive(!signing);
            calendar.gameObject.SetActive(signing);
            if(signing) DrawCalendar(calendar);
            else DrawDaily(list);
            SpaceRows();
        }

        void DrawDaily(RectTransform p)
        {
            int done=Daily.Completed;
            var progress=Pic(p,"ProgressRoot","daily-paper",450,444,786,226,true,"E7EDC6").rectTransform;
            Local(progress,"Label",L(K.recycle_progress)+"  "+done+"/5",225,49,427,42);
            const int total=DailyProgress.FinalReward;
            const float start=52, step=127;
            float end=start+total*step;
            Pic(progress,"Track","daily-paper",(start+end)/2,123,end-start,17,true,"D6BA90");
            Pic(progress,"Fill","daily-paper",start+done*step/2,123,done*step,17,true,"77B938").gameObject.SetActive(done>0);
            for(int i=1;i<total;i++)
                Pic(progress,"Mark"+i,i<=done?"daily-tick":"daily-paper",start+i*step,123,42,42,false,i<=done?"FFFFFF":"F2D4AD");
            bool finalTaken=Daily.Taken(total);
            prizeReady=done==total && !finalTaken;
            Pic(progress,"Halo","daily-paper",end,95,166,141,true,"FFE593").gameObject.SetActive(prizeReady);
            prizeBox=Pic(progress,"Safe","safe-small",end,99,145,133,false,done==total?"FFFFFF":"A6B1B7").rectTransform;
            prizeBox.localScale=Vector3.one;
            Bind(prizeBox,()=>ClaimTask(total));
            Pic(progress,"Claimed","daily-tick",end+53,48,46,46).gameObject.SetActive(finalTaken);
            Local(progress,"Action",L(finalTaken?K.recycle_got:K.recycle_claim),end,184,154,29).gameObject.SetActive(done==total);
            countdown=Local(progress,"Time","",282,190,505,28);
            tick=-1;
            TickDaily();
            rewardOrigins[total]=prizeBox;
            for(int i=0;i<objectives.Length;i++)
            {
                int index=i, value=Daily.Progress(i), goal=DailyProgress.Goals[i];
                bool taken=Daily.Taken(i), ready=Daily.Ready(i);
                var row=Pic(p,"Mission"+i,"daily-paper",450,657+147*i,786,132,true,"FCE7C0").rectTransform;
                if(i==1)
                {
                    Pic(row,"CanTop","can-red",68,43,56,59);
                    Pic(row,"CanLeft","can-red",46,84,56,59);
                    Pic(row,"CanRight","can-red",89,84,56,59);
                }
                else Pic(row,"Icon",taskIcons[i],68,66,105,103);
                Local(row,"Name",L(objectives[i]),267,40,295,34);
                var track=Pic(row,"Track","daily-paper",225,90,192,18,true,"D8BB91");
                track.pixelsPerUnitMultiplier=2.8f;
                float w=192f*value/goal;
                var fill=Pic(row,"Fill","daily-paper",129+w/2,90,w,18,true,"82C539");
                fill.pixelsPerUnitMultiplier=2.8f;
                fill.gameObject.SetActive(value>0);
                Local(row,"Count",value+"/"+goal,381,90,114,28);
                rewardOrigins[i]=Pic(row,"Reward",Icon(rewards[i].kind),476,66,62,61).rectTransform;
                Local(row,"Amount","×"+rewards[i].count,554,66,98,32);
                var btn=Pic(row,"Action","daily-paper",693,66,155,73,true,taken?"CFC6B6":ready?"A3D85A":"8CCDF8").rectTransform;
                Local(btn,"Label",L(taken?K.recycle_got:ready?K.recycle_claim:K.recycle_go),77,35,145,33);
                Bind(btn,()=>ClaimTask(index));
            }
        }

        void DrawJackpot(RectTransform card, bool today, bool taken)
        {
            jackpotReady=today;
            jackpotTaken=taken;
            card.GetComponent<UnityEngine.UI.Image>().color=ColorOf(taken?"D4AE6E":"E68A20");
            Pic(card,"Rim","daily-paper",386,116,760,221,true,taken?"F0D5A3":"FFF4A5");
            Pic(card,"Gold","daily-paper",386,117,750,211,true,taken?"ECD19D":"FFCB50");
            var light=Node(card,"Sunburst",190,117,350,210);
            Component<PrizeGlow>(light).raycastTarget=false;
            light.gameObject.SetActive(!taken);
            for(int j=0;j<sparkles.Length;j++)
            {
                var (x,y)=j switch { 0=>(57,67), 1=>(322,158), 2=>(63,181), _=>(686,148) };
                sparkles[j]=Pic(card,"Spark"+j,"col-star",x,y,j%2==0?38:28,38,false,"FFF4AA").rectTransform;
                sparkles[j].gameObject.SetActive(!taken);
            }
            Pic(card,"Ribbon","daily-stitched",517,42,236,61,true,taken?"B47943":"CE4C22");
            Local(card,"Jackpot","七日大奖",517,41,217,36,"FFF9D6");
        }

        void DrawCalendar(RectTransform p)
        {
            Local(p,"Note",L(K.recycle_keep),450,345,750,38);
            int marked=Daily.CanSign?Daily.nextSign:Daily.nextSign==0?7:Daily.nextSign;
            for(int i=0;i<7;i++)
            {
                bool last=i==6, today=Daily.CanSign && i==marked;
                var gift=weekly[i];
                var card=Pic(p,"Day"+i,"daily-paper",last?450:190+i%3*260,last?1050:522+i/3*258,
                    last?772:244,235,true,today?"FFE49A":"FCE8C7").rectTransform;
                if(last) DrawJackpot(card,today,i<marked);
                Local(card,"Day",Format(K.recycle_day,i+1),last?517:114,last?111:35,last?380:178,last?46:35);
                var icon=Pic(card,"Icon",Icon(gift.kind),last?190:121,116,last?259:138,last?211:115);
                checkInOrigins[i]=icon.rectTransform;
                if(last)
                {
                    jackpot=icon.rectTransform;
                    jackpot.localScale=Vector3.one;
                    icon.color=i<marked?ColorOf("D7C6AB"):Color.white;
                    var shadow=Component<UnityEngine.UI.Shadow>(jackpot);
                    shadow.effectColor=ColorOf("64310055");
                    shadow.effectDistance=new Vector2(3,-6);
                }
                Local(card,"Amount",(last?L(K.recycle_large)+" ":"")+"×"+gift.count,last?517:122,last?174:198,last?417:208,36);
                Pic(card,"Tick","daily-tick",last?732:212,32,42,42).gameObject.SetActive(i<marked);
            }
            var normal=Pic(p,"Normal","clay-green",250,1265,367,105,true).rectTransform;
            Local(normal,"Label",L(Daily.CanSign?K.recycle_claim:K.recycle_got),183,49,312,43);
            Bind(normal,()=>Sign(false).Forget());
            var ad=Pic(p,"Double","collection-action",649,1265,370,105,true).rectTransform;
            Pic(ad,"Video","clay-video",69,50,66,58);
            Local(ad,"Label",L(K.recycle_double),226,49,230,41);
            Bind(ad,()=>Sign(true).Forget());
            ad.gameObject.SetActive(Daily.CanSign);
            if(!Daily.CanSign)Place(normal,450,1265,367,105);
        }

        void Notify(string message)
        {
            Toast(message);
            toast.Find("m_Label").GetComponent<TMP_Text>().font=localeFont;
        }

        void ClaimTask(int index)
        {
            if(Daily.ResetIfNeeded(DateTime.Now)){ DrawTasks(); return; }
            if(Daily.Taken(index))return;
            if(!Daily.Ready(index))
            {
                if(index==DailyProgress.FinalReward) Notify(L(K.recycle_finish));
                else if(index==3) Switch(2);
                else if(Bag.activeOrder>0) ResumeGame?.Invoke();
                else ShowOrders();
                return;
            }
            if(!Grant(rewards[index],1))return;
            Daily.claimed |= 1<<index;
            CommitReward(rewards[index],1,index,rewardOrigins[index]);
        }

        async UniTask Sign(bool doubleReward)
        {
            if(watching || !Daily.CanSign)return;
            if(Daily.ResetIfNeeded(DateTime.Now)){DrawTasks();return;}
            long day=Daily.day;
            if(doubleReward)
            {
                if(!AdSystem.IsAdAvailable(AdIds.DoubleReward))
                {
                    AdSystem.Preload(AdIds.DoubleReward);
                    Notify(L(K.recycle_loading));
                    return;
                }
                watching=true;
                try
                {
                    bool earned=await AdSystem.ShowRewardedAdAsync(AdIds.DoubleReward);
                    if(!root || !Daily.CanSign)return;
                    if(!earned){ Notify(L(K.recycle_cancel));return; }
                }
                finally { watching=false; }
            }
            Daily.ResetIfNeeded(DateTime.Now);
            if(day!=Daily.day){ DrawTasks(); return; }
            int slot=Daily.nextSign;
            var gift=weekly[slot];
            int times=doubleReward?2:1;
            if(!Grant(gift,times))return;
            Daily.lastSign=day;
            Daily.nextSign=(Daily.nextSign+1)%weekly.Length;
            CommitReward(gift,times,6,checkInOrigins[slot]);
        }

        // 先写钱包和领取标记，再统一保存。容器直接进仓库，不干扰订单结算回执。
        bool Grant((Gift kind,int count) reward,int times)
        {
            int amount=reward.count*times;
            if(reward.kind==Gift.Energy)return EnergySystem.Change(amount,publish:false);
            if(reward.kind==Gift.Coins)data.gamePropData.coinCount+=amount;
            else
            {
                for(int i=0;i<amount;i++)Bag.boxes.Add((int)reward.kind);
                Bag.unreadBoxes=true;
            }
            return true;
        }

        void CommitReward((Gift kind,int count) reward,int times,int slot,RectTransform origin)
        {
            if(reward.kind==Gift.Energy) EnergySystem.Publish();
            else Save?.Invoke();
            if(reward.kind==Gift.Coins)GameFeedback.Coins();
            else if(reward.kind==Gift.Energy)GameFeedback.Energy();
            else GameFeedback.Unlock();
            RefreshWallet();
            RefreshInventory();
            RefreshDaily();
            if(active==1) DrawTasks();
            var key=reward.kind switch
            {
                Gift.Energy=>K.recycle_energy, Gift.Coins=>K.recycle_coins,
                _=>boxLabels[(int)reward.kind-1]
            };
            Notify(Format(K.recycle_award,L(key),reward.count*times));
            if(active==1 && origin.gameObject.activeInHierarchy) FlyGift(reward.kind,slot,origin);
        }

        // 奖励已入账，飞行动画仅作反馈。各任务单独复用一个图标，支持连续领取。
        void FlyGift(Gift kind,int slot,RectTransform origin)
        {
            var target=kind switch
            {
                Gift.Coins=>header.Find("m_CoinsRoot/m_Icon"),
                Gift.Energy=>header.Find("m_EnergyRoot/m_Icon"),
                _=>icons[2].transform
            };
            var icon=flights[slot];
            if(!icon) icon=flights[slot]=Pic(panel,"Gift"+slot,null,450,800,82,82).rectTransform;
            icon.DOKill();
            icon.gameObject.SetActive(true);
            var image=icon.GetComponent<UnityEngine.UI.Image>();
            image.sprite=art[Icon(kind)];
            image.preserveAspect=true;
            icon.localScale=Vector3.one*widgetScale;
            icon.position=origin.position;
            icon.DOMove(target.position,.42f).SetEase(Ease.InOutQuad)
                .SetLink(root.gameObject).OnComplete(()=>icon.gameObject.SetActive(false));
        }
    }
}
