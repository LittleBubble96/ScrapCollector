using System;
using K = GameLogic.Localization.LanguageKey;
using GameLogic.Localization;
using GameLogic.GamePlay.CorePlay;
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
        readonly RectTransform overlay, card, picked, illustration;
        readonly RectTransform[] boxes = new RectTransform[3];
        readonly int[] counts = new int[3];
        readonly TMP_Text title, progress, note, hint, coin, video, reselect;

        public ReviveSurface(RectTransform parent, Action<bool> revive, Action orders)
        {
            overlay = (RectTransform)parent.Find("m_ReviveRoot");
            overlay.SetAsLastSibling();
            card = (RectTransform)overlay.Find("m_CardRoot");
            illustration = (RectTransform)card.Find("m_ReturnRoot");
            picked = (RectTransform)card.Find("m_PickedRoot");
            for (int i = 0; i < boxes.Length; i++)
                boxes[i] = (RectTransform)picked.Find("m_Box" + (i + 1) + "Root");

            title = card.Find("m_Title").GetComponent<TMP_Text>();
            progress = picked.Find("m_Progress").GetComponent<TMP_Text>();
            note = picked.Find("m_Note").GetComponent<TMP_Text>();
            var actions = card.Find("m_ActionsRoot");
            hint = actions.Find("m_Hint").GetComponent<TMP_Text>();
            TMP_Text Choice(string path, Action click)
            {
                var button = (RectTransform)actions.Find(path);
                Bind(button, click);
                return button.Find("m_Label").GetComponent<TMP_Text>();
            }
            coin = Choice("m_CoinRoot", () => revive(true));
            video = Choice("m_AdRoot", () => revive(false));
            reselect = Choice("m_OrdersRoot", orders);
            overlay.gameObject.SetActive(false);
        }

        public void Resize(Vector2 size)
        {
            popup.Resize(Mathf.Min(size.x / 900f, size.y / 1080f));
        }

        public void Show(ScrapRound round)
        {
            if (round.State != ScrapRoundState.Full)
            {
                popup.Close();
                return;
            }

            Array.Clear(counts, 0, counts.Length);
            int kinds = 0;
            foreach (int id in round.PickedBoxes)
                if (id > 0 && id <= counts.Length && ++counts[id - 1] == 1) kinds++;

            bool hasBoxes = kinds > 0;
            card.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, hasBoxes ? 884 : 744);
            illustration.gameObject.SetActive(!hasBoxes);
            picked.gameObject.SetActive(hasBoxes);
            string L(string key) => LocalizationHelper.GetLocalText(key);
            title.text = L(K.revive_full);
            if (hasBoxes)
            {
                progress.text = string.Format(L(K.revive_progress), "<color=#E65D1A>" + round.Remaining + "</color>");
                note.text = L(K.order_picked);
                int column = 0;
                for (int i = 0; i < boxes.Length; i++)
                {
                    var slot = boxes[i];
                    slot.gameObject.SetActive(counts[i] > 0);
                    if (counts[i] == 0) continue;
                    slot.anchoredPosition = new Vector2(225 * (column++ - (kinds - 1) * .5f), slot.anchoredPosition.y);
                    slot.Find("m_Count").GetComponent<TMP_Text>().text = "×" + counts[i];
                }
            }
            int returned = Math.Min(ScrapRound.MatchCount, round.Slots.Count);
            hint.text = string.Format(L(hasBoxes ? K.revive_return : K.revive_retry),
                hasBoxes ? "<color=#4B9013>" + returned + "</color>" : returned.ToString());
            coin.text = string.Format(L(K.revive_coins), GameDefine.PropTipCoinCost);
            video.text = L(K.revive_video);
            reselect.text = L(K.revive_orders);
            popup.Open(overlay, card);
        }
        public void Close(Action done) => popup.Close(done);
        public void Reset() => popup.Reset();
    }

    // 坐标基准 900 x 1600，中心定位，Y 向下。静态控件在预制体内，列表与陈列按存档复用。
    internal sealed partial class HomeSurface : ClaySurface
    {
        readonly RectTransform root, viewport, panel, home, album, modal, nav, decor, header, play, reselect;
        readonly RectTransform scene, plate;
        readonly UnityEngine.UI.RawImage sky, yard, ground;
        readonly Platform.Adapter.OffsetMaxAdapter safeAdapter;
        internal RectTransform EnergyRoot => (RectTransform)header.Find("m_EnergyRoot");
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
        Vector2 lastSize, lastViewportSize, lastViewportPosition;
        float widgetScale=1;
        Rect safe;

        public HomeSurface(RectTransform root, Tables tables, GameCacheData data)
        {
            this.root=root;
            this.tables=tables;
            this.data=data;
            var library=root.Find("m_ArtRoot");
            LoadArt(library);
            font=library.GetComponentInChildren<TMP_Text>(true).font;
            // 直接使用预制体的拉伸层，不经过会重置锚点的 Node / Place。
            viewport=(RectTransform)root.Find("m_ViewportRoot");
            safeAdapter=viewport.GetComponent<Platform.Adapter.OffsetMaxAdapter>();
            panel=viewport.Find("m_DesignRoot") as RectTransform;
            home=(RectTransform)panel.Find("m_HomeRoot");
            scene=(RectTransform)home.Find("m_SceneRoot");
            decor=(RectTransform)scene.Find("m_DisplayRoot");
            sky=scene.Find("m_Sky").GetComponent<UnityEngine.UI.RawImage>();
            yard=scene.Find("m_Yard").GetComponent<UnityEngine.UI.RawImage>();
            ground=scene.Find("m_Ground").GetComponent<UnityEngine.UI.RawImage>();
            sky.texture=yard.texture=ground.texture=art["home-yard"].texture;
            sky.raycastTarget=yard.raycastTarget=ground.raycastTarget=false;
            header=(RectTransform)panel.Find("m_HeaderRoot");
            Bind(Pic(header,"Settings","clay-settings",63,76,86,86).rectTransform,()=>Settings?.Invoke());
            play=Btn(home,"Order",L(K.orders_accept),450,1298,512,134,OpenOrders);
            reselect=Pic(home,"ReselectRoot","clay-stat",665,1298,350,108,true).rectTransform;
            Text(reselect,"Label",L(K.revive_orders),175,52,310,40);
            Bind(reselect,ShowOrders);
            album=Node(panel,"AlbumRoot",450,800,900,1600);
            nav=(RectTransform)panel.Find("m_NavRoot");
            plate=(RectTransform)nav.Find("m_Bar");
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
            Bind(decor,HideTips);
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
            if(safeAdapter && safeAdapter.isActiveAndEnabled) safeAdapter.Apply();
            lastViewportSize=viewport.rect.size;
            lastViewportPosition=viewport.anchoredPosition;
            var size=home.rect.size;
            if(size.x<=0 || size.y<=0)return;
            // 仅对按原画坐标排布的控件换算尺寸，三层全屏容器始终保持单位缩放。
            float scale=widgetScale=Mathf.Min(size.x/900f,size.y/1600f);
            float top=Mathf.Max(0,-viewport.offsetMax.y);
            float bottom=Mathf.Max(0,viewport.offsetMin.y);
            float extra=Mathf.Max(0,size.y/scale-1600)*.5f;
            float totalH=lastSize.y/scale, totalW=(lastSize.x+2*Mathf.Abs(lastViewportPosition.x))/scale;
            header.sizeDelta=new Vector2(0,150*scale);
            header.anchoredPosition=Vector2.down*(header.sizeDelta.y*.5f);
            LayoutStat((RectTransform)header.Find("m_Settings"),63,76);
            LayoutStat(EnergyRoot,217,75);
            LayoutStat((RectTransform)header.Find("m_CoinsRoot"),452,75);
            nav.sizeDelta=new Vector2(0,240*scale);
            // 导航内容在安全区内，九宫底板覆盖至屏幕底边。
            nav.anchoredPosition=Vector2.zero;
            plate.offsetMin=new Vector2(-viewport.offsetMin.x,-bottom);
            plate.offsetMax=new Vector2(-viewport.offsetMax.x,-40*scale);
            LayoutTabs();
            LayoutActions();
            CenterCard(modal);
            CenterCard(toast,-380);
            if(deliveryRoot) CenterCard(deliveryRoot);
            tipMotion.Resize(scale);
            LayoutScene(size,top,bottom);
            ResizePages(totalW,totalH,extra);
            var curtain=modal.Find("m_Shade") as RectTransform;
            if(curtain)curtain.sizeDelta=new Vector2(totalW+10,totalH*2);
        }

        void LayoutScene(Vector2 size,float top,float bottom)
        {
            // 保留藏品使用的 941×1672 画布。扩图只增加横向画面，不改变摆放坐标。
            const float roof=115f, steps=1315f, skyEnd=64f, grassStart=1324f;
            var artSize=scene.rect.size;
            float upper=header.rect.height;
            float lower=size.y-play.anchoredPosition.y-play.rect.height*widgetScale*.5f;
            float fit=.95f*Mathf.Min(size.x/artSize.x,(lower-upper)/(steps-roof));
            if(fit<=0)return;
            float origin=(upper+lower-(roof+steps)*fit)*.5f;
            scene.localScale=Vector3.one*fit;
            scene.anchoredPosition=Vector2.up*(size.y*.5f-origin-artSize.y*fit*.5f);

            // 以原画高度换算扩图宽度，居中裁切左右环境。超宽窗口由纹理 U 轴镜像补景。
            float textureWidth=artSize.y*yard.texture.width/yard.texture.height;
            float width=(lastSize.x+2*Mathf.Abs(lastViewportPosition.x)+2)/fit;
            float uWidth=width/textureWidth;
            float start=Mathf.Min(0,(-top-origin-1)/fit);
            float end=Mathf.Max(artSize.y,(size.y+bottom-origin+1)/fit);

            void Strip(UnityEngine.UI.RawImage image,float from,float to,float sourceTop,float sourceBottom)
            {
                var rect=image.rectTransform;
                rect.sizeDelta=new Vector2(width,to-from);
                rect.anchoredPosition=Vector2.up*((artSize.y-from-to)*.5f);
                image.uvRect=new Rect((1-uWidth)*.5f,1-sourceBottom/artSize.y,
                    uWidth,(sourceBottom-sourceTop)/artSize.y);
            }

            // 只有桅杆上方的蓝天、台阶下方的草地吸收额外高度。
            Strip(sky,start,skyEnd,0,skyEnd);
            Strip(yard,skyEnd,grassStart,skyEnd,grassStart);
            Strip(ground,grassStart,end,grassStart,artSize.y);
        }

        void CenterCard(RectTransform card,float y=0)
        {
            card.anchorMin=card.anchorMax=Vector2.one*.5f;
            card.anchoredPosition=Vector2.up*(y*widgetScale);
            card.localScale=Vector3.one*widgetScale;
        }

        void LayoutStat(RectTransform item,float x,float y)
        {
            if(!item)return;
            item.localScale=Vector3.one*widgetScale;
            item.anchoredPosition=new Vector2(x-450,-y)*widgetScale;
        }

        void LayoutActions()
        {
            play.anchorMin=play.anchorMax=reselect.anchorMin=reselect.anchorMax=new Vector2(.5f,0);
            play.localScale=reselect.localScale=Vector3.one*widgetScale;
            float y=nav.rect.height+(20+play.rect.height*.5f)*widgetScale;
            play.anchoredPosition=new Vector2(Bag.activeOrder>0 ? -190*widgetScale : 0,y);
            reselect.anchoredPosition=new Vector2(215*widgetScale,y);
        }

        void BuildTabs()
        {
            plate.GetComponent<Image>().type=Image.Type.Sliced;
            string[] keys={"cottage","task","warehouse","book","bag"};
            for(int i=0;i<tabs.Length;i++)
            {
                int k=i;
                tabs[i]=(RectTransform)nav.Find("m_Tab"+i+"Root");
                Bind(tabs[i], () =>
                {
                    if (active != k) GameFeedback.Pick();
                    Switch(k);
                });
                icons[i]=Pic(tabs[i],"Icon","nav-"+keys[i],99,92,108,96);
                captions[i]=Text(tabs[i],"Label",L(navKeys[i]),99,166,182,40.8f);
                if(i<dividers.Length)dividers[i]=(RectTransform)nav.Find("m_Line"+i);
            }
            warehouseDot = Pic(icons[2].rectTransform,"Unread","clay-stat",96,12,21,21,true,"FF453C").gameObject;
            LayoutTabs();
        }

        void LayoutTabs()
        {
            float t=transition-1;
            float eased=1+t*t*(2.15f*t+1.15f);
            float left=0;
            float iconScale=Mathf.Min(nav.rect.width/(tabs.Length*160+100),nav.rect.height/240f);
            for(int i=0;i<tabs.Length;i++)
            {
                float v=weights[i]=Mathf.LerpUnclamped(from[i],i==active?1:0,eased);
                // 给选中项额外宽度，所有热区首尾相接，最右端始终贴边。
                float right=i==tabs.Length-1?1:left+(160+100*v)/(tabs.Length*160+100);
                tabs[i].anchorMin=new Vector2(left,0);
                tabs[i].anchorMax=new Vector2(right,1);
                left=right;
                var icon=icons[i].rectTransform;
                float z=(1+.3f*v)*iconScale;
                icon.sizeDelta=new Vector2(108,96)*z;
                icon.anchoredPosition=Vector2.down*((94-30*v)*iconScale);
                icons[i].color=new Color(1,1,1,Mathf.Clamp01(.84f+.16f*v));
                captions[i].rectTransform.anchoredPosition=Vector2.down*((180-13*v)*iconScale);
                captions[i].rectTransform.localScale=Vector3.one*(iconScale*(1+.2f*v)/1.2f);
                captions[i].color=Color.Lerp(ColorOf("92572B"),ColorOf(Brown),v);
                if(i<dividers.Length)
                {
                    dividers[i].localScale=Vector3.one*iconScale;
                    dividers[i].anchorMin=dividers[i].anchorMax=new Vector2(right,.4f);
                }
            }
        }

        void Switch(int tab)
        {
            HideTips();
            if(tab==active)return;
            shop.gameObject.SetActive(tab==4);
            Array.Copy(weights,from,tabs.Length);
            active=tab;
            transition=0;
            home.gameObject.SetActive(tab==0);
            pageBase.gameObject.SetActive(tab!=0);
            sheet.gameObject.SetActive(tab!=4);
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
            if(tab==4) DrawShop();
        }

        public void Tick()
        {
            if(lastSize!=root.rect.size || safe!=Screen.safeArea || lastViewportSize!=viewport.rect.size ||
                lastViewportPosition!=viewport.anchoredPosition) Resize();
            if(transition<1){transition=Mathf.Min(1,transition+Time.unscaledDeltaTime*4);LayoutTabs();}
            if(toastTime>0 && (toastTime-=Time.unscaledDeltaTime)<=0)toast.gameObject.SetActive(false);
            TickDaily();
            TickReveal();
            AnimateHome();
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
            Stat("Coins",452,228,"clay-coin",wallet.coinCount.ToString("N0"),()=>Switch(4));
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
            play.sizeDelta=new Vector2(width,134);
            LayoutActions();
            Local(play,"Label",L(resume ? K.order_resume : K.orders_accept),width/2,59,width-50,51);
            Local(reselect,"Label",L(K.revive_orders),175,52,310,40);
            RenderDisplay();
        }

        void Stat(string name,float x,float w,string key,string value,Action action)
        {
            var r=Pic(header,name+"Root","clay-stat",x,75,w,78,true).rectTransform;
            LayoutStat(r,x,75);
            Pic(r,"Icon",key,19,37,72,78);
            Text(r,"Value",value,w/2,37,w-102,36);
            Pic(r,"Plus","clay-plus",w-27,37,54,54);
            Bind(r,action);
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
            Vector2 center = (Vector2)panel.InverseTransformPoint(slot.position)/widgetScale;
            Vector2 size = slot.rect.size;
            if(slot.parent==decor)size*=scene.localScale.x/widgetScale;
            if (!selection)
                selection = Pic(panel,"Selected","tips-selected",0,0,1,1,true).rectTransform;
            selection.gameObject.SetActive(true);
            // 开箱页与藏品屋复用同一气泡，选框与气泡都要高于开箱遮罩。
            selection.SetAsLastSibling();
            bubble.SetAsLastSibling();
            selection.anchorMin=selection.anchorMax=Vector2.one*.5f;
            selection.anchoredPosition=center*widgetScale;
            selection.sizeDelta=(size+Vector2.one*6)*widgetScale;
            float half = bubble.rect.width / 2;
            float x = Mathf.Clamp(center.x,half-428,428-half);
            float height = bubble.rect.height;
            float direction = center.y-size.y/2-height-26 < -590 ? 1 : -1;
            bubble.anchoredPosition = new Vector2(x,center.y+direction*(size.y/2+26+height/2))*widgetScale;
            var tail = (RectTransform)bubble.Find("m_Tail");
            tail.anchoredPosition = new Vector2(center.x-x,-direction*(height/2+8));
            tail.localScale = new Vector3(1,-direction,1);
            tipMotion.Open(bubble, bubble, center*widgetScale);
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
