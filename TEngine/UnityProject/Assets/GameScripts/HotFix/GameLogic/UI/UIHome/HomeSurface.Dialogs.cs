using System;
using System.Linq;
using GameConfig.gallery;
using GameLogic.Data;
using TMPro;
using UnityEngine;

namespace GameLogic
{
    internal sealed partial class HomeSurface
    {
        int selected = 1;
        int revealed;
        float revealTime;
        BoxReceipt opening;
        readonly RectTransform[] lootSlots = new RectTransform[5];
        RectTransform continueButton;

        void HideModal()
        {
            modal.gameObject.SetActive(false);
            opening=null;
        }

        RectTransform Dialog(string name,string heading,float height,bool close=true)
        {
            modal.gameObject.SetActive(true);
            HideChildren(modal);
            var shade=Pic(modal,"Shade",null,450,800,1800,3800,false,"321509B9");
            shade.raycastTarget=true;
            var p=Node(modal,name+"Root",450,823,790,height);
            HideChildren(p);
            Pic(p,"Panel","collection-panel",395,height/2,790,height,true);
            Pic(p,"Plaque","order-bg",395,14,498,142,true);
            Text(p,"Title",heading,395,10,357,52);
            if(close)
            {
                var btn=Pic(p,"CloseRoot","prop-label-bg",713,65,88,88,true);
                Text(btn.rectTransform,"Cross","×",44,39,74,58,"943414");
                Bind(btn.rectTransform,HideModal);
            }
            Resize();
            return p;
        }

        void Detail(Collectible item)
        {
            var p=Dialog("Detail","藏品详情",1110);
            int count=Bag.Count(item.Id), level=Bag.Level(item.Id,Rules);
            Pic(p,"Icon","col-"+item.Key,395,269,341,299);
            Text(p,"Name",Quality[item.Quality]+"   "+item.Title,395,470,666,43,Inks[item.Quality]);
            Text(p,"Price","单件估值  "+item.Price.ToString("N0"),395,538,570,34);
            Text(p,"Level",level==0?"未点亮":level==3?"已满级":"等级 "+level,182,630,214,35);
            Stars(p,387,630,level);
            int target=Rules.Thresholds[Math.Min(level,2)];
            Text(p,"Count",count+" / "+target+" 件",609,630,201,35);
            Progress(p,90,694,610,count/(float)target);
            for(int i=0;i<3;i++)
            {
                int x=180+215*i;
                Pic(p,"Stage"+i,"collection-frame",x,862,195,197,true,i+1==level?Tints[item.Quality]:"F2DBB1");
                float s=Mathf.Min(150f/item.W,108f/item.H);
                var r=Node(p,"Stage"+i+"Root",x,836,item.W,item.H);
                r.localScale=Vector3.one*s;
                Arrange(r,item,i+1);
                Text(p,"Cost"+i,Rules.Thresholds[i]+" 件",x,921,165,28);
            }
            Text(p,"Source",item.Exclusive?"保险箱专属":"快递箱、保险箱可得",395,1026,620,34);
        }

        void OpenOrders()
        {
            if(Bag.HasRewards){ShowPending();return;}
            if(Bag.activeOrder>0){StartOrder?.Invoke(Bag.activeOrder);return;}
            var p=Dialog("Orders","选择订单",1180);
            int row=0;
            foreach(var order in tables.TbOrder.DataList)
            {
                int id=order.Id;
                var r=Pic(p,"Order"+id+"Root","collection-frame",395,216+row++*201,668,181,true,
                    selected==id?"FFCB54":"FFE7B5").rectTransform;
                Text(r,"Name",order.Title,150,59,258,39);
                Text(r,"Difficulty",order.Difficulty,544,59,165,34,Inks[Mathf.Clamp(id,1,4)]);
                Text(r,"Pieces",order.PieceCount+" 件",106,126,152,31);
                Pic(r,"Parcel","parcel-small",238,125,66,61);
                Text(r,"ParcelChance",order.Parcel+"%",327,126,102,31);
                Pic(r,"Safe","safe-small",466,125,68,63);
                Text(r,"SafeChance",order.Safe+"%",556,126,120,31);
                Bind(r,()=>{selected=id;OpenOrders();});
            }
            Btn(p,"Accept","接取订单   -"+Rules.Cost+" 体力",395,1043,568,125,()=>
            {
                if(data.gamePropData.spentEnergy+Rules.Cost>PropDefine.MaxEnergy)
                {
                    HideModal();
                    Toast("体力不足，点击闪电旁的加号补充");
                    return;
                }
                StartOrder?.Invoke(selected);
            });
        }

        public void ShowPending()
        {
            HideModal();
            if(Bag.HasReceipt){ShowContents(Bag.receipt);return;}
            if(!Bag.HasRewards)return;
            if(Bag.pendingSummary)
            {
                var p=Dialog("Summary","订单完成",827,false);
                Text(p,"Wins","累计完成 "+Bag.wins+" 单",395,169,590,42);
                int n=Bag.boxes.Count;
                for(int i=0;i<n;i++)
                {
                    int id=Bag.boxes[i];
                    float x=395+206*(i-(n-1)*.5f);
                    Pic(p,"Box"+i,id==1?"parcel-large":"safe-large",x,341,171,172);
                    Text(p,"Name"+i,tables.TbBox.Get(id).Title,x,480,194,32);
                }
                if(n==0)Text(p,"NoBox","本单未发现箱子",395,350,626,38);
                int next=Rules.Cycle-Bag.wins%Rules.Cycle;
                string hint=Bag.bonusCoins>0?"额外金币 +"+Bag.bonusCoins:
                    "再完成 "+next+" 单可得幸运保险箱";
                Text(p,"Bonus",hint,395,568,677,34);
                Btn(p,"Confirm",n>0?"查看箱子":"返回主页",395,706,434,117,()=>
                {
                    Bag.pendingSummary=false;
                    Save?.Invoke();
                    ShowPending();
                });
                return;
            }
            var box=tables.TbBox.Get(Bag.boxes[0]);
            var dialog=Dialog("Box",box.Title,967,false);
            Pic(dialog,"Box",box.Id==1?"parcel-large":"safe-large",395,375,445,403);
            string detail=box.Id==3?"必得紫色或更高品质藏品":"可获得 "+box.Minimum+" 至 "+box.Maximum+" 件藏品";
            Text(dialog,"Hint",detail,395,660,682,38,box.Id==3?Inks[2]:Brown);
            Btn(dialog,"Open","开启"+box.Title,395,824,481,130,()=>
            {
                var receipt=Bag.OpenNext(tables,data.gamePropData,random);
                // 先落盘再播动效。中断后只重播同一份结果。
                Save?.Invoke();
                ShowContents(receipt);
            });
        }

        void ShowContents(BoxReceipt result)
        {
            opening=result;
            pop=0;
            revealed=0;
            var p=Dialog("Loot","开箱收获",1080,false);
            int count=result.ids.Length;
            int top=count==4?2:Math.Min(count,3);
            Text(p,"Subtitle","获得 "+count+" 件藏品",395,149,611,37);
            for(int j=0;j<count;j++)
            {
                bool second=j>=top;
                int index=second?j-top:j, n=second?count-top:top;
                float x=395+(index-(n-1)*.5f)*240;
                float y=count<=3?466:second?628:347;
                var r=lootSlots[j]=Node(p,"Drop"+j+"Root",x,y,232,234);
                HideChildren(r);
                r.localScale=Vector3.one;
                Pic(r,"Frame","collection-frame",116,117,232,234,true,"EAD3AB");
                Pic(r,"Cover",result.type==1?"parcel-small":"safe-small",116,117,119,119);
            }
            Text(p,"Explain","满级后重复获得的藏品自动折算金币",395,822,711,28);
            continueButton=Btn(p,"Continue","全部揭晓",395,952,433,120,()=>
            {
                if(opening==null)return;
                if(revealed<count)
                {
                    while(revealed<count)Reveal();
                    lootSlots[count-1].localScale=Vector3.one;
                    return;
                }
                var completed=opening;
                Bag.receipt=null;
                Save?.Invoke();
                RefreshHome();
                ShowHighlights(completed);
            });
            revealTime=Delay();
        }

        // 同件藏品在一箱里跨过多个等级时，只展示最终形态。
        void ShowHighlights(BoxReceipt receipt)
        {
            var ids=receipt.ids.Distinct().Where(id=>
            {
                int before=receipt.previous[Array.IndexOf(receipt.ids,id)];
                return before < Rules.Thresholds.Last() &&
                    (tables.TbCollectible.Get(id).Quality>=3 ||
                    (before>0 && Bag.Level(id,Rules)>Rules.Thresholds.Count(n=>n<=before)));
            }).OrderByDescending(id=>tables.TbCollectible.Get(id).Quality).ToArray();
            if(ids.Length==0){ShowPending();return;}
            void Show(int index)
            {
                var item=tables.TbCollectible.Get(ids[index]);
                int level=Bag.Level(item.Id,Rules);
                int before=receipt.previous[Array.IndexOf(receipt.ids,item.Id)];
                int old=Rules.Thresholds.Count(n=>n<=before);
                bool upgrade=old>0 && old<level;
                var p=Dialog("Highlight",upgrade?"藏品升级":"获得"+Quality[item.Quality]+"藏品",938,false);
                Text(p,"Name",item.Title,395,181,655,53,Inks[item.Quality]);
                if(upgrade)
                {
                    for(int i=0;i<2;i++)
                    {
                        int x=i==0?225:565;
                        Pic(p,"Frame"+i,"collection-frame",x,423,256,295,true,i==0?"EBC99D":Tints[item.Quality]);
                        var holder=Node(p,"Look"+i+"Root",x,399,item.W,item.H);
                        holder.localScale=Vector3.one*Mathf.Min(207f/item.W,177f/item.H);
                        Arrange(holder,item,i==0?old:level);
                        var stars=Node(p,"Stars"+i+"Root",x,527,200,50);
                        Stars(stars,100,25,i==0?old:level);
                    }
                    Pic(p,"Arrow","btn-arrow",395,422,72,72);
                }
                else
                {
                    Pic(p,"Item","col-"+item.Key,395,420,364,353);
                    for(int i=0;i<6;i++)
                        Pic(p,"Spark"+i,"col-star",395+(i%2==0?-211:211),271+i*57,35,35,false,"FFB923");
                }
                Text(p,"Status",upgrade?"木架已更新":"收藏估值  "+item.Price.ToString("N0"),395,672,592,37);
                Btn(p,"Collect",index+1<ids.Length?"下一个":"收下藏品",395,808,433,119,()=>
                {
                    if(index+1<ids.Length)Show(index+1);
                    else ShowPending();
                });
            }
            Show(0);
        }

        float Delay() => .25f+.075f*Mathf.Pow(tables.TbCollectible.Get(opening.ids[revealed]).Quality,2);
        float pop;
        void TickReveal()
        {
            if(opening==null)return;
            if(pop>0)
            {
                pop=Mathf.Max(0,pop-Time.unscaledDeltaTime);
                lootSlots[revealed-1].localScale=Vector3.one*(1+.09f*Mathf.Sin(Mathf.PI*pop/.22f));
            }
            if(revealed<opening.ids.Length && (revealTime-=Time.unscaledDeltaTime)<=0)Reveal();
        }

        void Reveal()
        {
            if(revealed>0)lootSlots[revealed-1].localScale=Vector3.one;
            int i=revealed++,id=opening.ids[i],before=opening.previous[i];
            var item=tables.TbCollectible.Get(id);
            string note=opening.converted[i]>0?"金币 +"+opening.converted[i]:
                before==0?"首次点亮":Rules.Thresholds.Contains(before+1)?"升级至 "+(Rules.Thresholds.IndexOf(before+1)+1)+" 级":"收集 +1";
            Card(lootSlots[i],item,note);
            pop=.22f;
            if(revealed<opening.ids.Length)revealTime=Delay();
            else Text(continueButton,"Label",Bag.boxes.Count>0?"下一个箱子":"收下藏品",216,53,390,44);
        }
    }
}
