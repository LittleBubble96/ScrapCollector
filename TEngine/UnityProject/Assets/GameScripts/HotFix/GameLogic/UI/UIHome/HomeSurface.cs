using System;
using K = GameLogic.Localization.LanguageKey;
using System.Collections.Generic;
using System.Linq;
using DG.Tweening;
using GameConfig;
using GameConfig.gallery;
using GameLogic.Data;
using TMPro;
using UnityEngine;
using Image = UnityEngine.UI.Image;
using Button = UnityEngine.UI.Button;
using Object = UnityEngine.Object;

namespace GameLogic
{
    // 动态面板没有设置页的固定动画路径，沿用其缩放关键帧和时长。
    internal sealed class PopupMotion
    {
        RectTransform root, card;
        CanvasGroup group;
        Sequence motion;
        Vector2 origin, end;
        bool tip, closing;
        float scale = 1f;

        public bool Visible => root && !closing;
        public bool Entering => Visible && motion != null;

        public void Resize(float value)
        {
            if (value <= 0 || Mathf.Approximately(scale, value)) return;
            if (card) card.localScale *= value / scale;
            scale = value;
        }

        public void Open(RectTransform overlay, RectTransform content, Vector2? source = null)
        {
            if (Visible && card == content) return;
            if (root && root != overlay) Reset();
            motion?.Kill();
            root = overlay;
            card = content;
            tip = source.HasValue;
            closing = false;
            root.gameObject.SetActive(true);
            if (!root.TryGetComponent(out group)) group = root.gameObject.AddComponent<CanvasGroup>();
            group.interactable = false;
            group.alpha = 0;
            end = card.anchoredPosition;
            origin = source ?? end;
            card.anchoredPosition = origin;
            card.localScale = Vector3.one * (tip ? .72f : .5f) * scale;
            float duration = tip ? .15f : .22f;
            motion = DOTween.Sequence().SetUpdate(true).SetLink(root.gameObject);
            motion.Append(group.DOFade(1, duration * .7f));
            motion.Insert(0, card.DOScale(scale * (tip ? 1.025f : 1.05f), duration * .7f).SetEase(Ease.OutQuad));
            if (tip) motion.Insert(0, card.DOAnchorPos(end, duration * .7f).SetEase(Ease.OutQuad));
            motion.Append(card.DOScale(scale, duration * .3f).SetEase(Ease.InOutSine));
            motion.OnComplete(() =>
            {
                motion = null;
                card.localScale = Vector3.one * scale;
                group.interactable = true;
            });
        }

        public void Close(Action done = null)
        {
            if (!Visible) return;
            closing = true;
            motion?.Kill();
            group.interactable = false;
            float duration = tip ? .1f : .17f;
            motion = DOTween.Sequence().SetUpdate(true).SetLink(root.gameObject);
            motion.Append(group.DOFade(0, duration));
            motion.Join(card.DOScale(scale * (tip ? .72f : .5f), duration).SetEase(Ease.InQuad));
            if (tip) motion.Join(card.DOAnchorPos(origin, duration).SetEase(Ease.InQuad));
            motion.OnComplete(() =>
            {
                motion = null;
                Reset();
                done?.Invoke();
            });
        }

        public void Reset()
        {
            motion?.Kill();
            motion = null;
            if (root) root.gameObject.SetActive(false);
            root = card = null;
            closing = false;
        }
    }

    // 主页、开箱和局内复活共用同一套坐标、九宫格和文字样式。
    internal abstract class ClaySurface
    {
        protected const string Brown = "6B3518";
        protected readonly Dictionary<string, Sprite> art = new Dictionary<string, Sprite>();
        protected TMP_FontAsset font;

        protected void LoadArt(Transform library)
        {
            foreach (var image in library.GetComponentsInChildren<Image>(true))
                if (image.sprite) art[image.sprite.name] = image.sprite;
        }

        protected void DrawPanel(RectTransform p, string heading, float height)
        {
            Pic(p,"Panel","collection-panel",395,height/2,790,height,true);
            Pic(p,"Plaque","clay-title",395,14,462,136,true);
            Text(p,"Title",heading,395,10,357,52);
        }

        protected static Color ColorOf(string hex)
        {
            ColorUtility.TryParseHtmlString("#"+hex, out var c);
            return c;
        }

        protected static T Component<T>(RectTransform r) where T:Component =>
            r.TryGetComponent<T>(out var t) ? t : r.gameObject.AddComponent<T>();

        protected static void Place(RectTransform r,float x,float y,float w,float h)
        {
            r.anchorMin = r.anchorMax = new Vector2(.5f,1);
            r.pivot = Vector2.one*.5f;
            r.sizeDelta = new Vector2(w,h);
            r.anchoredPosition = new Vector2(x-r.parent.GetComponent<RectTransform>().sizeDelta.x*.5f,-y);
        }

        protected static RectTransform Node(RectTransform p,string name,float x,float y,float w,float h)
        {
            name="m_"+name;
            var r=p.Find(name) as RectTransform;
            if(!r)
            {
                r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
                r.gameObject.layer=p.gameObject.layer;
                r.SetParent(p,false);
            }
            r.gameObject.SetActive(true);
            Place(r,x,y,w,h);
            return r;
        }

        protected Image Pic(RectTransform p,string name,string key,float x,float y,float w,float h,
            bool slice=false,string tint="FFFFFF")
        {
            var r=Node(p,name,x,y,w,h);
            var image=Component<Image>(r);
            image.sprite=key==null?null:art[key];
            image.type=slice?Image.Type.Sliced:Image.Type.Simple;
            image.preserveAspect=!slice && key!=null;
            image.color=ColorOf(tint);
            image.raycastTarget=false;
            if(key!=null && (key.StartsWith("col-") || key.StartsWith("nav-") || key=="collection-action" || key=="collection-panel"))
            {
                var shadow=Component<UnityEngine.UI.Shadow>(r);
                shadow.effectColor=new Color(.21f,.07f,.01f,.24f);
                shadow.effectDistance=new Vector2(1,-(slice?9:5));
            }
            return image;
        }

        protected TMP_Text Text(RectTransform p,string name,string str,float x,float y,float w,float size,string tint=Brown)
        {
            var node=Node(p,name,x,y,w,size*1.55f);
            if(!node.TryGetComponent<TextMeshProUGUI>(out var label))
            {
                node.gameObject.SetActive(false);
                label=node.gameObject.AddComponent<TextMeshProUGUI>();
                label.font=font;
                node.gameObject.SetActive(true);
            }
            label.font=font;
            label.fontSize=size;
            label.enableAutoSizing=true;
            label.fontSizeMax=size;
            label.fontSizeMin=size*.63f;
            label.alignment=TextAlignmentOptions.Center;
            label.enableWordWrapping=false;
            label.fontStyle=FontStyles.Bold;
            label.color=ColorOf(tint);
            label.raycastTarget=false;
            label.text=str;
            return label;
        }

        protected static void Bind(RectTransform r, Action onClick)
        {
            if(!r.TryGetComponent<Image>(out var img))
            {
                img=r.gameObject.AddComponent<Image>();
                img.color=Color.clear;
            }
            img.raycastTarget=true;
            var b=Component<Button>(r);
            b.targetGraphic=img;
            b.transition=UnityEngine.UI.Selectable.Transition.None;
            b.navigation=new UnityEngine.UI.Navigation { mode=UnityEngine.UI.Navigation.Mode.None };
            b.onClick.RemoveAllListeners();
            b.onClick.AddListener(()=>onClick());
        }

        protected RectTransform Btn(RectTransform p,string name,string title,float x,float y,float w,float h,Action action)
        {
            var r=Pic(p,name+"Root","collection-action",x,y,w,h,true).rectTransform;
            Text(r,"Label",title,w/2,h*.44f,w-30,Mathf.Min(50,h*.4f));
            Bind(r, () =>
            {
                if (name != "Continue") AudioSystem.Instance.PlayAudio(AudioDefine.btnClick_SFX, .38f);
                action();
            });
            return r;
        }

        protected static void HideChildren(Transform p)
        {
            foreach(Transform child in p) child.gameObject.SetActive(false);
        }

    }

    internal sealed class ReviveSurface : ClaySurface
    {
        readonly PopupMotion popup = new PopupMotion();
        readonly RectTransform overlay;
        readonly RectTransform card;

        public ReviveSurface(RectTransform parent, TMP_FontAsset labelFont, Action<bool> revive, Action orders)
        {
            font = labelFont;
            LoadArt(parent.Find("m_ClayArt"));
            overlay = Node(parent,"ReviveRoot",0,0,0,0);
            overlay.anchorMin = Vector2.zero;
            overlay.anchorMax = Vector2.one;
            overlay.anchoredPosition = Vector2.zero;
            var shade = Pic(overlay,"Shade",null,0,0,0,0,false,"160F0BBF");
            shade.rectTransform.anchorMin = Vector2.zero;
            shade.rectTransform.anchorMax = Vector2.one;
            shade.raycastTarget = true;

            card = Node(overlay,"CardRoot",0,0,790,744);
            card.anchorMin = card.anchorMax = Vector2.one * .5f;
            card.anchoredPosition = Vector2.down * 32;
            DrawPanel(card,"槽位已满",744);
            Pic(card,"Bottle","glass-green",302,163,84,115).rectTransform.localEulerAngles = Vector3.forward * 25;
            Pic(card,"Corn","corn",395,141,103,116);
            Pic(card,"Pet","pet",492,163,88,122).rectTransform.localEulerAngles = Vector3.back * 26;
            Pic(card,"Bin","clay-bin",395,298,200,113);
            Pic(card,"Arrow","clay-down",395,239,78,72);
            Text(card,"Hint","退回最后3件，继续本单",395,397,710,44);
            Choice("Coin","collection-action","clay-coin",GameDefine.PropTipCoinCost+"金币复活",204,()=>revive(true));
            Choice("Ad","clay-green","clay-video","看广告复活",586,()=>revive(false));
            var change = Pic(card,"Orders","clay-secondary",395,648,380,95,true);
            Text(change.rectTransform,"Label","重新选择订单",190,45,350,39);
            Bind(change.rectTransform,orders);
            overlay.gameObject.SetActive(false);
        }

        void Choice(string name,string skin,string icon,string label,float x,Action action)
        {
            var r = Pic(card,name,skin,x,516,354,117,true).rectTransform;
            Pic(r,"Icon",icon,63,55,66,66);
            Text(r,"Label",label,217,54,241,37,name=="Ad"?"364710":Brown);
            Bind(r,action);
        }

        public void Resize(Vector2 size)
        {
            popup.Resize(Mathf.Min(size.x / 900f, size.y / 930f));
        }

        public void Show(bool visible)
        {
            if (visible) popup.Open(overlay, card);
            else popup.Close();
        }
        public void Close(Action done) => popup.Close(done);
        public void Reset() => popup.Reset();
    }

    // 坐标基准 900 x 1600，中心定位，Y 向下。静态控件在预制体内，列表与陈列按存档复用。
    internal sealed partial class HomeSurface : ClaySurface
    {
        readonly RectTransform root, panel, home, album, modal, nav, decor, header, play, reselect;
        readonly Tables tables;
        readonly GameCacheData data;
        CollectionData Bag => data.collection;
        Rule Rules => tables.TbRule.Get(1);
        public Action<int> StartOrder;
        public Action ResumeGame;
        public Action Save, Settings, Energy;
        readonly System.Random random = new System.Random();
        static readonly string[] Quality = { "绿色", "蓝色", "紫色", "金色", "红色" };
        static readonly string[] Tints = { "B5E681", "8DD4FF", "D7B1FF", "FFD067", "FF9385" };
        static readonly string[] Inks = { "406419", "245C94", "783CA5", "9B4C0A", "B6382B" };
        readonly RectTransform[] tabs = new RectTransform[5];
        readonly Image[] icons = new Image[5];
        readonly TMP_Text[] captions = new TMP_Text[5];
        readonly RectTransform[] dividers = new RectTransform[4];
        readonly float[] weights = {1,0,0,0,0}, from = new float[5];
        int active, page, filter = -1;
        float transition = 1, toastTime;
        RectTransform toast;
        Vector2 lastSize;
        Rect safe;

        public HomeSurface(RectTransform root, Tables tables, GameCacheData data)
        {
            this.root=root;
            this.tables=tables;
            this.data=data;
            var library=root.Find("m_ArtRoot");
            LoadArt(library);
            font=library.GetComponentInChildren<TMP_Text>(true).font;
            panel=Node(root,"ViewportRoot",0,0,900,1600);
            home=Node(panel,"HomeRoot",450,800,900,1600);
            var yard=Component<UnityEngine.UI.RawImage>(Node(home,"Yard",450,747,900,1600));
            yard.texture=art["home-yard"].texture;
            yard.raycastTarget=false;
            decor=Node(home,"DisplayRoot",450,747,900,1600);
            header=Node(panel,"HeaderRoot",450,75,900,150);
            Bind(Pic(header,"Settings","clay-settings",63,76,86,86).rectTransform,()=>Settings?.Invoke());
            play=Btn(home,"Order","接取订单",450,1298,512,134,OpenOrders);
            reselect=Pic(home,"ReselectRoot","clay-stat",665,1298,350,108,true).rectTransform;
            Text(reselect,"Label","重新选择订单",175,52,310,40);
            Bind(reselect,ShowOrders);
            album=Node(panel,"AlbumRoot",450,800,900,1600);
            nav=Node(panel,"NavRoot",450,1480,900,240);
            modal=Node(panel,"PopupRoot",450,800,900,1600);
            toast=Node(panel,"ToastRoot",450,1180,720,110);
            toast.gameObject.SetActive(false);
            modal.gameObject.SetActive(false);
            warehouse = Node(panel,"WarehouseRoot",450,800,900,1600);
            warehouse.SetSiblingIndex(album.GetSiblingIndex()+1);
            warehouse.gameObject.SetActive(false);
            warehouseTips = (RectTransform)panel.Find("UIWarehouseTips");
            collectibleTips = (RectTransform)panel.Find("UICollectibleTips");
            warehouseTips.gameObject.SetActive(false);
            collectibleTips.gameObject.SetActive(false);
            boxName = warehouseTips.Find("m_Name").GetComponent<TMP_Text>();
            boxDescription = warehouseTips.Find("m_Description").GetComponent<TMP_Text>();
            itemName = collectibleTips.Find("m_Name").GetComponent<TMP_Text>();
            itemValue = collectibleTips.Find("m_Value").GetComponent<TMP_Text>();
            itemProgress = collectibleTips.Find("m_Progress").GetComponent<TMP_Text>();
            Bind((RectTransform)warehouseTips.Find("m_Open"),OpenSelectedBox);
            Bind(Node(warehouse,"Dismiss",450,788,900,1256),HideTips);
            Bind(album,HideTips);
            BuildTabs();
            BuildPages(library);
            RefreshHome();
            DrawAlbum();
            album.gameObject.SetActive(false);
            Resize();
        }

        public void Resize()
        {
            lastSize=root.rect.size;
            safe=Screen.safeArea;
            if(lastSize.x<1 || lastSize.y<1)return;
            float ratio=lastSize.y/Mathf.Max(1,Screen.height);
            float top=Mathf.Max(0,Screen.height-safe.yMax)*ratio;
            float bottom=safe.yMin*ratio;
            float scale=Mathf.Min(lastSize.x/900,(lastSize.y-top-bottom)/1600);
            if(scale<=0)return;
            float viewportHeight=(lastSize.y-top-bottom)/scale;
            panel.anchorMin=panel.anchorMax=Vector2.one*.5f;
            panel.localScale=Vector3.one*scale;
            panel.anchoredPosition=new Vector2(0,(bottom-top)*.5f);
            float extra=(viewportHeight-1600)*.5f;
            header.anchoredPosition=Vector2.up*(extra-75);
            nav.anchoredPosition=new Vector2(0,-1480-extra);
            play.anchoredPosition=new Vector2(play.anchoredPosition.x,-1298-extra);
            reselect.anchoredPosition=new Vector2(215,-1298-extra);
            float totalH=lastSize.y/scale, totalW=lastSize.x/scale;
            var yard=(RectTransform)home.Find("m_Yard");
            float zoom=Mathf.Min(1.025f,1+extra/2600);
            decor.localScale=Vector3.one*zoom;
            // 保持木架位置和挂件坐标一致，长屏只延展没有藏品的天空和地面。
            float center=747-Mathf.Min(extra*.14f,26);
            decor.anchoredPosition=new Vector2(0,-center);
            float uvW=(totalW+4)/(900*zoom);
            void Strip(RectTransform strip,float start,float end,float topUv,float bottomUv)
            {
                Place(strip,450,(start+end)/2,totalW+4,end-start);
                var img=Component<UnityEngine.UI.RawImage>(strip);
                img.raycastTarget=false;
                img.texture=art["home-yard"].texture;
                img.uvRect=new Rect((1-uvW)/2,bottomUv,uvW,topUv-bottomUv);
            }
            float first=center-600*zoom, last=center+600*zoom;
            Strip(yard,first,last,.875f,.125f);
            var sky=Node(home,"Sky",0,0,1,1);
            var ground=Node(home,"Ground",0,0,1,1);
            sky.SetAsFirstSibling();ground.SetAsFirstSibling();
            Strip(sky,-extra-top/scale-1,first+1,1,.875f);
            Strip(ground,last-1,1601+extra+bottom/scale,.125f,0);
            ResizePages(totalW,totalH,extra);
            var plate=nav.Find("m_Bar") as RectTransform;
            if(plate)Place(plate,450,53+(300+bottom/scale)/2,totalW+24,300+bottom/scale);
            var curtain=modal.Find("m_Shade") as RectTransform;
            if(curtain)curtain.sizeDelta=new Vector2(totalW+10,totalH*2);
        }

        void BuildTabs()
        {
            Pic(nav,"Bar","collection-panel",450,203,920,300,true);
            string[] keys={"cottage","task","warehouse","book","bag"};
            for(int i=0;i<tabs.Length;i++)
            {
                int k=i;
                tabs[i]=Node(nav,"Tab"+i+"Root",0,129,198,211);
                Bind(tabs[i], () =>
                {
                    if (active != k) GameFeedback.Pick();
                    Switch(k);
                });
                icons[i]=Pic(tabs[i],"Icon","nav-"+keys[i],99,92,108,96);
                captions[i]=Text(tabs[i],"Label",L(navKeys[i]),99,166,182,40.8f);
                if(i<dividers.Length)dividers[i]=Pic(nav,"Line"+i,null,0,144,2,93,false,"AB61294D").rectTransform;
            }
            warehouseDot = Pic(icons[2].rectTransform,"Unread","clay-stat",96,12,21,21,true,"FF453C").gameObject;
            LayoutTabs();
        }

        void LayoutTabs()
        {
            float t=transition-1;
            float eased=1+t*t*(2.15f*t+1.15f);
            float left=0;
            for(int i=0;i<tabs.Length;i++)
            {
                float v=weights[i]=Mathf.LerpUnclamped(from[i],i==active?1:0,eased);
                float width=160+100*v;
                Place(tabs[i],left+width/2,130,width,214);
                left+=width;
                float z=1+.3f*v;
                Place(icons[i].rectTransform,width*.5f,94-30*v,108*z,96*z);
                icons[i].color=new Color(1,1,1,Mathf.Clamp01(.84f+.16f*v));
                captions[i].rectTransform.anchoredPosition=new Vector2(0,-168+13*v);
                captions[i].rectTransform.localScale=Vector3.one*((1+.2f*v)/1.2f);
                captions[i].color=Color.Lerp(ColorOf("92572B"),ColorOf(Brown),v);
                if(i<dividers.Length)dividers[i].anchoredPosition=new Vector2(left-450,-144);
            }
        }

        void Switch(int tab)
        {
            HideTips();
            if(tab==active)return;
            if(tab==4){Toast("暂未开放");return;}
            Array.Copy(weights,from,tabs.Length);
            active=tab;
            transition=0;
            home.gameObject.SetActive(tab==0);
            pageBase.gameObject.SetActive(tab!=0);
            tasks.gameObject.SetActive(tab==1);
            if(tab==1) { signing=false; DrawTasks(); }
            play.gameObject.SetActive(tab==0);
            reselect.gameObject.SetActive(tab==0 && Bag.activeOrder>0);
            decor.gameObject.SetActive(tab==0);
            warehouse.gameObject.SetActive(tab==2);
            album.gameObject.SetActive(tab==3);
            if(tab==0) RefreshHome();
            if(tab==2) DrawWarehouse();
            if(tab==3) DrawAlbum();
        }

        public void Tick()
        {
            if(lastSize!=root.rect.size || safe!=Screen.safeArea) Resize();
            if(transition<1){transition=Mathf.Min(1,transition+Time.unscaledDeltaTime*4);LayoutTabs();}
            if(toastTime>0 && (toastTime-=Time.unscaledDeltaTime)<=0)toast.gameObject.SetActive(false);
            TickDaily();
            TickReveal();
        }

        public void Toast(string message)
        {
            toast.gameObject.SetActive(true);
            Pic(toast,"Bg","remain-bg",360,55,715,109,true);
            Text(toast,"Label",message,360,51,655,33,"FFF4D4");
            toastTime=1.7f;
        }
        public void RefreshWallet()
        {
            var wallet=data.gamePropData;
            Stat("Energy",217,177,"clay-energy",PropDefine.Energy+"/"+PropDefine.MaxEnergy,()=>Energy?.Invoke());
            Stat("Coins",452,228,"clay-coin",wallet.coinCount.ToString("N0"),()=>Toast("暂未开放"));
        }

        public void RefreshInventory()
        {
            if (active == 2) DrawWarehouse();
            else warehouseDot.SetActive(Bag.unreadBoxes);
        }

        public void NavigateFromGm(bool select)
        {
            if (Bag.HasRewards) return;
            CloseOverlays();
            Switch(0);
            if (select) ShowOrders();
        }

        public void RefreshHome()
        {
            if(active==1)DrawTasks();
            else RefreshDaily();
            warehouseDot.SetActive(Bag.unreadBoxes);
            RefreshWallet();
            bool resume=Bag.activeOrder>0;
            reselect.gameObject.SetActive(active==0 && resume);
            float width=resume ? 400 : 512;
            Place(play,resume ? 260 : 450,-play.anchoredPosition.y,width,134);
            Text(play,"Label",resume?"继续游戏":"接取订单",width/2,59,width-50,51);
            HideChildren(decor);
            foreach(var item in tables.TbCollectible.DataList)
            {
                int level=Bag.Level(item.Id,Rules);
                if(level==0)continue;
                var hook = item.Key switch
                {
                    "fan"=>new Vector2(177,610), "plane"=>new Vector2(365,430),
                    "kite"=>new Vector2(643,465), "bike"=>new Vector2(305,615),
                    "guitar"=>new Vector2(472,602), "clock"=>new Vector2(597,594),
                    "watch"=>new Vector2(414,763), "trumpet"=>new Vector2(302,774),
                    "lamp"=>new Vector2(812,918), "chime"=>new Vector2(703,930),
                    "pinwheel"=>new Vector2(874,736), _=>Vector2.zero
                };
                if(hook!=Vector2.zero)
                {
                    var pos=new Vector2(item.X,item.Y);
                    var mid=(pos+hook)*.478f;
                    var cord=Pic(decor,item.Key+"Cord",null,mid.x,mid.y,4,(pos-hook).magnitude*.956f,false,"C38946");
                    cord.rectTransform.localEulerAngles=Vector3.forward*(Mathf.Atan2(pos.x-hook.x,pos.y-hook.y)*Mathf.Rad2Deg);
                }
                var group=Node(decor,item.Key+"Root",item.X*900f/941,item.Y*1600f/1672,item.W,item.H);
                group.localScale=Vector3.one*.956f;
                Arrange(group,item,level);
            }
        }

        void Stat(string name,float x,float w,string key,string value,Action action)
        {
            var r=Pic(header,name+"Root","clay-stat",x,75,w,78,true).rectTransform;
            Pic(r,"Icon",key,19,37,72,78);
            Text(r,"Value",value,w/2,37,w-102,36);
            Pic(r,"Plus","clay-plus",w-27,37,54,54);
            Bind(r,action);
        }

        void Arrange(RectTransform group,Collectible item,int level)
        {
            HideChildren(group);
            float w=group.sizeDelta.x,h=group.sizeDelta.y;
            string key="col-"+item.Key;
            bool vertical=item.Kind=="竖" || item.Kind=="旗";
            bool shelf=item.Key=="radio" || item.Key=="camera" || item.Key=="bear" ||
                item.Key=="rabbit" || item.Key=="gramophone" || item.Key=="cat";
            if(shelf)
            {
                Pic(group,"Shelf",null,w*.5f,h-1,w,9,false,"8B491F");
                Pic(group,"Edge",null,w*.5f,h-6,w,5,false,"EFAD58");
            }
            if(item.Kind=="链" || vertical)
                Pic(group,"Cord",null,w*.5f,vertical?h*.5f:8,vertical?3:w*.93f,vertical?h:3,false,"A86625");
            bool cluster=item.Kind=="链" || vertical || item.Kind=="横" || item.Kind=="双" || item.Kind=="飞";
            if(cluster)
            {
                int count=level==1?1:level==2?2:vertical||item.Kind=="双"||item.Kind=="飞"?3:5;
                for(int j=0;j<count;j++)
                {
                    bool stack=count==5 && item.Kind=="横";
                    float dx=vertical?w:w/(stack?3:count),dy=vertical?h/count:stack?h*.54f:h;
                    float x=vertical?w*.5f:stack?(j<2?j+1:j-1.5f)*dx:(j+.5f)*dx;
                    float y=vertical?(j+.5f)*dy:stack?(j<2?.25f:.75f)*h:h*.5f;
                    float scale=count==1?.78f:.98f;
                    if(item.Kind=="飞")
                    {
                        dx=w*.78f;dy=h*.78f;
                        x=w*(.5f+(j==0?0:j==1?-.28f:.29f));y=h*(j==0?.58f:.28f);
                        if(j>0)scale=.54f;
                    }
                    Pic(group,"Piece"+j,key,x,y,dx*scale,dy*scale);
                }
                return;
            }
            float z=level==1?.72f:level==2?.87f:1;
            if(level>=2)
            {
                if(item.Kind=="唱" || item.Kind=="乐")
                    Pic(group,"Record","col-record",w*.23f,h*.51f,w*.62f,h*.7f);
                else if(item.Kind=="章" || item.Kind=="冠")
                    Pic(group,"Badge","collection-frame",w*.5f,h*.52f,w,h*.92f,true,"FFD66E");
                else
                    Pic(group,"Accent","col-star",w*.13f,h*.18f,29,29);
            }
            Pic(group,"Piece",key,w*.5f,shelf?h*(1-z*.5f):h*.5f,w*z,h*z);
            if(level==3)
            {
                if(item.Kind=="冠" || item.Kind=="猫")
                    Pic(group,"Crown","col-crown",w*.5f,5,w*.64f,h*.44f);
                else Pic(group,"Spark","col-star",w*.89f,h*.18f,33,33);
            }
        }

        // 两套提示各自绑定预制体里的字段，文字和按钮位置由各自的预制体决定。
        readonly RectTransform warehouse, warehouseTips, collectibleTips;
        readonly TMP_Text boxName, boxDescription, itemName, itemValue, itemProgress;
        RectTransform selection, selectedSlot;
        GameObject warehouseDot;
        int selectedBox;

        static string BoxIcon(int id) => id switch
        {
            1 => "parcel-large",
            2 => "safe-small",
            _ => "safe-large"
        };

        internal static string BoxName(Box box) => box.Id switch
        {
            1 => "大快递盒",
            2 => "小保险箱",
            3 => "大保险箱",
            _ => box.Title
        };

        readonly PopupMotion tipMotion = new PopupMotion();

        void HideTips()
        {
            selectedSlot = null;
            tipMotion.Close();
            if (selection) selection.gameObject.SetActive(false);
        }

        // 使用视口坐标，靠近左右边缘时只移动气泡，箭头始终对准选中格。
        bool SelectSlot(RectTransform slot, RectTransform bubble)
        {
            bool same = selectedSlot == slot;
            HideTips();
            if (same) return false;
            tipMotion.Reset();
            selectedSlot = slot;
            Vector2 center = panel.InverseTransformPoint(slot.position);
            Vector2 size = slot.rect.size;
            if (!selection)
                selection = Pic(panel,"Selected","tips-selected",0,0,1,1,true).rectTransform;
            selection.gameObject.SetActive(true);
            selection.SetSiblingIndex(bubble.GetSiblingIndex());
            Place(selection,450+center.x,800-center.y,size.x+6,size.y+6);
            float half = bubble.rect.width / 2;
            float x = Mathf.Clamp(center.x,half-428,428-half);
            float height = bubble.rect.height;
            float direction = center.y-size.y/2-height-26 < -590 ? 1 : -1;
            bubble.anchoredPosition = new Vector2(x,center.y+direction*(size.y/2+26+height/2));
            var tail = (RectTransform)bubble.Find("m_Tail");
            tail.anchoredPosition = new Vector2(center.x-x,-direction*(height/2+10));
            tail.localScale = new Vector3(1,-direction,1);
            tipMotion.Open(bubble, bubble, center);
            return true;
        }

        void ShowCollectibleTip(RectTransform slot, Collectible item)
        {
            if (!SelectSlot(slot,collectibleTips)) return;
            itemName.font=itemValue.font=itemProgress.font=localeFont;
            var detail=collectibleTips.Find("m_Detail").GetComponentInChildren<TMP_Text>(true);
            detail.font=localeFont;
            detail.text=L(K.recycle_view);
            itemName.text = L(filters[item.Quality+1])+"  "+ItemTitle(item);
            itemName.color = ColorOf(Inks[item.Quality]);
            itemValue.text = Format(K.recycle_value,item.Price.ToString("N0"));
            int level = Bag.Level(item.Id,Rules);
            int target = Rules.Thresholds[Math.Min(level,Rules.Thresholds.Count-1)];
            itemProgress.text = (level==Rules.Thresholds.Count ? L(K.recycle_full) : Format(K.recycle_level,level))
                +"    "+Format(K.recycle_count,Bag.Count(item.Id),target);
            Bind((RectTransform)collectibleTips.Find("m_Detail"),()=>Detail(item));
        }

        void ShowWarehouseTip(RectTransform slot, Box box)
        {
            if (!SelectSlot(slot,warehouseTips)) return;
            selectedBox = box.Id;
            boxName.font = boxDescription.font = localeFont;
            boxName.text = L(boxLabels[box.Id-1]);
            var caption = warehouseTips.Find("m_Open").GetComponentInChildren<TMP_Text>(true);
            caption.font = localeFont;
            caption.text = L(K.recycle_start);
            boxDescription.text = box.Id switch
            {
                2 => L(K.recycle_rare),
                3 => L(K.recycle_epic),
                _ => Format(K.recycle_range,box.Minimum,box.Maximum)
            };
        }

        void OpenSelectedBox()
        {
            var result = Bag.OpenBox(selectedBox,tables,data.gamePropData,random);
            if (result == null) return;
            // 先同时保存库存、奖励及回执，重进时只重播搜寻。
            Save?.Invoke();
            GameFeedback.Unlock();
            ShowContents(result);
        }

        void DrawWarehouse(int restoreBox = 0)
        {
            HideTips();
            if (Bag.unreadBoxes)
            {
                Bag.unreadBoxes = false;
                Save?.Invoke();
            }
            warehouseDot.SetActive(false);
            PageTitle(warehouse,"nav-warehouse",L(K.recycle_stock));
            var stock = Bag.boxes.GroupBy(id=>id).OrderBy(group=>group.Key).ToArray();
            for (int i=0;i<24;i++)
            {
                var slot = Node(warehouse,"Cell"+i,153+i%4*198,373+i/4*181,183,176);
                HideChildren(slot);
                Pic(slot,"Frame","clay-cell",91.5f,88,183,176,true);
                if (i>=stock.Length)
                {
                    Bind(slot,HideTips);
                    continue;
                }
                var box = tables.TbBox.Get(stock[i].Key);
                Pic(slot,"Icon",BoxIcon(box.Id),91,75,150,129);
                Text(slot,"Count","×"+stock[i].Count(),131,149,87,31);
                Bind(slot,()=>ShowWarehouseTip(slot,box));
                if (box.Id==restoreBox)
                {
                    SpaceRows();
                    ShowWarehouseTip(slot,box);
                }
            }
            SpaceRows();
        }

        void DrawAlbum()
        {
            HideTips();
            PageTitle(album,"nav-book",L(K.recycle_album));
            var items=tables.TbCollectible.DataList;
            int xp=items.Sum(i=>Bag.Level(i.Id,Rules)),step=Rules.LevelStep;
            bool full=xp>=items.Count*Rules.Thresholds.Count;
            Local(album,"Rank",Format(K.recycle_rank,1+xp/step),185,288,207,38);
            Progress(album,299,288,388,full?1:xp%step/(float)step);
            Local(album,"Experience",full?L(K.recycle_full):(xp%step)+" / "+step,754,289,129,33);
            Pic(album,"Stats","clay-stat",450,365,738,71,true,"FFE2A8");
            Local(album,"Lit",Format(K.recycle_lit,items.Count(i=>Bag.Count(i.Id)>0),items.Count),244,361,310,32);
            Local(album,"Value",Format(K.recycle_worth,items.Sum(i=>(long)Bag.Count(i.Id)*i.Price).ToString("N0")),610,361,380,32);
            for(int j=0;j<6;j++)
            {
                int q=j-1;
                var t=Pic(album,"Filter"+j+"Root",filter==q?"remain-bg":"clay-stat",133+j*126,450,119,73,true);
                Local(t.rectTransform,"Name",L(filters[j]),59,34,110,32,filter==q?"FFF7C9":q<0?Brown:Inks[q]);
                Bind(t.rectTransform,()=>{filter=q;page=0;DrawAlbum();});
            }
            var list=items.Where(i=>filter<0||i.Quality==filter).ToList();
            int pages=Math.Max(1,(list.Count+8)/9);
            page=Mathf.Clamp(page,0,pages-1);
            for(int j=0;j<9;j++)
            {
                var slot=Node(album,"Card"+j+"Root",199+j%3*251,622+j/3*249,232,234);
                int index=9*page+j;
                if(index>=list.Count){slot.gameObject.SetActive(false);continue;}
                var item=list[index];
                Card(slot,item);
                Bind(slot,()=>ShowCollectibleTip(slot,item));
            }
            Text(album,"Page",(page+1)+" / "+pages,450,1289,185,36);
            for(int dir=-1;dir<=1;dir+=2)
            {
                int delta=dir;
                var arrow=Pic(album,dir<0?"Prev":"Next","btn-arrow",450+dir*153,1288,81,81);
                arrow.rectTransform.localScale=new Vector3(dir,1,1);
                arrow.gameObject.SetActive(pages>1);
                Bind(arrow.rectTransform,()=>{page=(page+delta+pages)%pages;DrawAlbum();});
            }
            Resize();
        }

        void Progress(RectTransform p,float x,float y,float w,float fraction)
        {
            Pic(p,"Meter","collection-meter",x+w/2,y,w,42,true);
            float fill=Mathf.Max(28,(w-10)*fraction);
            Pic(p,"Fill","collection-fill",x+5+fill/2,y,fill,31,true).gameObject.SetActive(fraction>0);
        }

        static string ItemTitle(Collectible item)
        {
            string key="recycle_item_"+item.Id;
            string value=L(key);
            return value==key ? item.Title : value;
        }

        void Card(RectTransform slot,Collectible item,string extra=null)
        {
            HideChildren(slot);
            int level=Bag.Level(item.Id,Rules);
            Pic(slot,"Frame","collection-frame",116,117,232,234,true,level==0?"DFBE9F":Tints[item.Quality]);
            Pic(slot,"Icon","col-"+item.Key,116,81,169,119,false,level==0?"695147":"FFFFFF");
            if(level==0)Text(slot,"Unknown","?",116,81,104,54,"FFF1BD");
            if(item.Exclusive)Pic(slot,"Safe","safe-small",32,30,46,46);
            Local(slot,"Name",ItemTitle(item),116,161,210,30);
            if(extra!=null||level==0)Local(slot,"Count",extra??L(K.recycle_unowned),116,201,211,25,Inks[item.Quality]);
            else Stars(slot,116,201,level);
        }

        void Stars(RectTransform p,float x,float y,int level)
        {
            for(int j=0;j<3;j++)
                Pic(p,"Star"+j,"col-star",x+(j-1)*45,y,38,38,false,j<level?"FFB522":"B39881");
        }
    }
}
