using System;
using System.Collections.Generic;
using System.Linq;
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
    // 坐标基准 900 x 1600，中心定位，Y 向下。静态控件在预制体内，列表与陈列按存档复用。
    internal sealed partial class HomeSurface
    {
        readonly RectTransform root, panel, home, album, modal, nav, decor, header, play;
        readonly Dictionary<string, Sprite> art = new Dictionary<string, Sprite>();
        readonly TMP_FontAsset font;
        readonly Tables tables;
        readonly GameCacheData data;
        CollectionData Bag => data.collection;
        Rule Rules => tables.TbRule.Get(1);
        public Action<int> StartOrder;
        public Action Save, Settings, Energy;
        readonly System.Random random = new System.Random();
        const string Brown = "6B3518";
        static readonly string[] Quality = { "绿色", "蓝色", "紫色", "金色", "红色" };
        static readonly string[] Tints = { "B5E681", "8DD4FF", "D7B1FF", "FFD067", "FF9385" };
        static readonly string[] Inks = { "406419", "245C94", "783CA5", "9B4C0A", "B6382B" };
        readonly RectTransform[] tabs = new RectTransform[4];
        readonly Image[] icons = new Image[4];
        readonly TMP_Text[] captions = new TMP_Text[4];
        readonly RectTransform[] dividers = new RectTransform[3];
        readonly float[] weights = {1,0,0,0}, from = new float[4];
        int active, page, filter = -1;
        float transition = 1, toastTime;
        RectTransform toast;
        Vector2 lastSize;
        Rect safe;

        static Color ColorOf(string hex)
        {
            ColorUtility.TryParseHtmlString("#"+hex, out var c);
            return c;
        }

        static T Component<T>(RectTransform r) where T:Component =>
            r.TryGetComponent<T>(out var t) ? t : r.gameObject.AddComponent<T>();

        static void Place(RectTransform r,float x,float y,float w,float h)
        {
            r.anchorMin = r.anchorMax = new Vector2(.5f,1);
            r.pivot = Vector2.one*.5f;
            r.sizeDelta = new Vector2(w,h);
            r.anchoredPosition = new Vector2(x-r.parent.GetComponent<RectTransform>().sizeDelta.x*.5f,-y);
        }

        static RectTransform Node(RectTransform p,string name,float x,float y,float w,float h)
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

        Image Pic(RectTransform p,string name,string key,float x,float y,float w,float h,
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

        TMP_Text Text(RectTransform p,string name,string str,float x,float y,float w,float size,string tint=Brown)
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

        static void Bind(RectTransform r, Action onClick)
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

        RectTransform Btn(RectTransform p,string name,string title,float x,float y,float w,float h,Action action)
        {
            var r=Pic(p,name+"Root","collection-action",x,y,w,h,true).rectTransform;
            Text(r,"Label",title,w/2,h*.44f,w-30,Mathf.Min(50,h*.4f));
            Bind(r,action);
            return r;
        }

        static void HideChildren(Transform p)
        {
            foreach(Transform child in p) child.gameObject.SetActive(false);
        }

        public HomeSurface(RectTransform root, Tables tables, GameCacheData data)
        {
            this.root=root;
            this.tables=tables;
            this.data=data;
            var library=root.Find("m_ArtRoot");
            foreach(var img in library.GetComponentsInChildren<Image>(true))
                if(img.sprite) art.Add(img.sprite.name,img.sprite);
            font=library.GetComponentInChildren<TMP_Text>(true).font;
            panel=Node(root,"ViewportRoot",0,0,900,1600);
            home=Node(panel,"HomeRoot",450,800,900,1600);
            var yard=Component<UnityEngine.UI.RawImage>(Node(home,"Yard",450,747,900,1600));
            yard.texture=art["home-yard"].texture;
            yard.raycastTarget=false;
            decor=Node(home,"DisplayRoot",450,747,900,1600);
            header=Node(home,"HeaderRoot",450,75,900,150);
            Bind(Pic(header,"Settings","btn-setting",63,76,86,86).rectTransform,()=>Settings?.Invoke());
            play=Btn(home,"Order","接取订单",450,1298,512,134,OpenOrders);
            album=Node(panel,"AlbumRoot",450,800,900,1600);
            nav=Node(panel,"NavRoot",450,1480,900,240);
            modal=Node(panel,"PopupRoot",450,800,900,1600);
            toast=Node(panel,"ToastRoot",450,1180,720,110);
            toast.gameObject.SetActive(false);
            modal.gameObject.SetActive(false);
            BuildTabs();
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
            play.anchoredPosition=new Vector2(0,-1298-extra);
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
            var bg=album.Find("m_Tiles") as RectTransform;
            if(bg)bg.sizeDelta=new Vector2(totalW+4,totalH*2);
            var plate=nav.Find("m_Bar") as RectTransform;
            if(plate)Place(plate,450,53+(300+bottom/scale)/2,totalW+24,300+bottom/scale);
            var curtain=modal.Find("m_Shade") as RectTransform;
            if(curtain)curtain.sizeDelta=new Vector2(totalW+10,totalH*2);
        }

        void BuildTabs()
        {
            Pic(nav,"Bar","collection-panel",450,203,920,300,true);
            string[] keys={"cottage","task","book","bag"}, names={"主页","任务","藏品屋","商店"};
            for(int i=0;i<4;i++)
            {
                int k=i;
                tabs[i]=Node(nav,"Tab"+i+"Root",0,129,198,211);
                Bind(tabs[i],()=>Switch(k));
                icons[i]=Pic(tabs[i],"Icon","nav-"+keys[i],99,92,108,96);
                captions[i]=Text(tabs[i],"Label",names[i],99,166,182,40.8f);
                if(i<3)dividers[i]=Pic(nav,"Line"+i,null,0,144,2,93,false,"AB61294D").rectTransform;
            }
            LayoutTabs();
        }

        void LayoutTabs()
        {
            float t=transition-1;
            float eased=1+t*t*(2.15f*t+1.15f);
            float left=0;
            for(int i=0;i<4;i++)
            {
                float v=weights[i]=Mathf.LerpUnclamped(from[i],i==active?1:0,eased);
                float width=198+108*v;
                Place(tabs[i],left+width/2,130,width,214);
                left+=width;
                float z=1+.3f*v;
                Place(icons[i].rectTransform,width*.5f,94-30*v,108*z,96*z);
                icons[i].color=new Color(1,1,1,Mathf.Clamp01(.84f+.16f*v));
                captions[i].rectTransform.anchoredPosition=new Vector2(0,-168+13*v);
                captions[i].rectTransform.localScale=Vector3.one*((1+.2f*v)/1.2f);
                captions[i].color=Color.Lerp(ColorOf("92572B"),ColorOf(Brown),v);
                if(i<3)dividers[i].anchoredPosition=new Vector2(left-450,-144);
            }
        }

        void Switch(int tab)
        {
            if(tab==active)return;
            if(tab==1||tab==3){Toast("暂未开放");return;}
            Array.Copy(weights,from,4);
            active=tab;
            transition=0;
            home.gameObject.SetActive(tab==0);
            album.gameObject.SetActive(tab==2);
            if(tab==0)RefreshHome(); else DrawAlbum();
        }

        public void Tick()
        {
            if(lastSize!=root.rect.size || safe!=Screen.safeArea) Resize();
            if(transition<1){transition=Mathf.Min(1,transition+Time.unscaledDeltaTime*4);LayoutTabs();}
            if(toastTime>0 && (toastTime-=Time.unscaledDeltaTime)<=0)toast.gameObject.SetActive(false);
            TickReveal();
        }

        public void Toast(string message)
        {
            toast.gameObject.SetActive(true);
            Pic(toast,"Bg","remain-bg",360,55,715,109,true);
            Text(toast,"Label",message,360,51,655,33,"FFF4D4");
            toastTime=1.7f;
        }
        public void RefreshHome()
        {
            var wallet=data.gamePropData;
            Stat("Energy",217,177,"energy-icon",(PropDefine.MaxEnergy-wallet.spentEnergy)+"/"+PropDefine.MaxEnergy,()=>Energy?.Invoke());
            Stat("Coins",452,228,"prop-coin-icon",wallet.coinCount.ToString("N0"),()=>Toast("暂未开放"));
            Text(play,"Label",Bag.activeOrder>0?"继续订单":"接取订单",256,59,445,51);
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
            var r=Pic(header,name+"Root","prop-label-bg",x,75,w,78,true).rectTransform;
            Pic(r,"Icon",key,19,37,72,78);
            Text(r,"Value",value,w/2,37,w-102,36);
            Pic(r,"Plus","energy-add",w-27,37,54,54);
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

        void DrawAlbum()
        {
            var tile=Pic(album,"Tiles","alley-paving",450,800,940,3500);
            tile.type=Image.Type.Tiled;
            tile.pixelsPerUnitMultiplier=tile.sprite.rect.width/(450f*(tile.sprite.pixelsPerUnit/100f));
            Pic(album,"Panel","collection-panel",450,781,834,1170,true);
            Pic(album,"Title","order-bg",450,169,415,142,true);
            Text(album,"Heading","藏品屋",450,166,292,59);
            var back=Pic(album,"Back","btn-arrow",87,93,96,96);
            back.rectTransform.localScale=new Vector3(-1,1,1);
            Bind(back.rectTransform,()=>Switch(0));
            var items=tables.TbCollectible.DataList;
            int xp=items.Sum(i=>Bag.Level(i.Id,Rules)),step=Rules.LevelStep;
            bool full=xp>=items.Count*Rules.Thresholds.Count;
            Text(album,"Rank","小屋 "+(1+xp/step)+" 级",185,288,207,42);
            Progress(album,299,288,388,full?1:xp%step/(float)step);
            Text(album,"Experience",full?"已满级":(xp%step)+" / "+step,754,289,129,33);
            Pic(album,"Stats","prop-label-bg",450,365,738,71,true,"FFE2A8");
            Text(album,"Lit","已点亮   "+items.Count(i=>Bag.Count(i.Id)>0)+" / "+items.Count,244,361,310,32);
            Text(album,"Value","收藏估值   "+items.Sum(i=>(long)Bag.Count(i.Id)*i.Price).ToString("N0"),610,361,380,32);
            for(int j=0;j<6;j++)
            {
                int q=j-1;
                var t=Pic(album,"Filter"+j+"Root",filter==q?"remain-bg":"prop-label-bg",133+j*126,450,119,73,true);
                Text(t.rectTransform,"Name",q<0?"全部":Quality[q],59,34,110,32,filter==q?"FFF7C9":q<0?Brown:Inks[q]);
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
                Bind(slot,()=>Detail(item));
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

        void Card(RectTransform slot,Collectible item,string extra=null)
        {
            HideChildren(slot);
            int level=Bag.Level(item.Id,Rules);
            Pic(slot,"Frame","collection-frame",116,117,232,234,true,level==0?"DFBE9F":Tints[item.Quality]);
            Pic(slot,"Icon","col-"+item.Key,116,81,169,119,false,level==0?"695147":"FFFFFF");
            if(level==0)Text(slot,"Unknown","?",116,81,104,54,"FFF1BD");
            if(item.Exclusive)Pic(slot,"Safe","safe-small",32,30,46,46);
            Text(slot,"Name",item.Title,116,161,210,30);
            if(extra!=null||level==0)Text(slot,"Count",extra??"未获得",116,201,211,25,Inks[item.Quality]);
            else Stars(slot,116,201,level);
        }

        void Stars(RectTransform p,float x,float y,int level)
        {
            for(int j=0;j<3;j++)
                Pic(p,"Star"+j,"col-star",x+(j-1)*45,y,38,38,false,j<level?"FFB522":"B39881");
        }
    }
}
