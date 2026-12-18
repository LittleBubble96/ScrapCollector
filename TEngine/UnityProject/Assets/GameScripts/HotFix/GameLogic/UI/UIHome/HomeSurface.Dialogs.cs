using K = GameLogic.Localization.LanguageKey;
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
        float searchDuration;
        RectTransform searchLens;
        Vector2 searchCenter;
        TMP_Text searchStatus;
        readonly float[] searchSeconds = { .4f, .7f, 1.2f, 2f, 3f };
        BoxReceipt opening;
        readonly RectTransform[] lootSlots = new RectTransform[5];
        RectTransform continueButton;
        readonly PopupMotion dialogMotion = new PopupMotion();

        public void CloseOverlays()
        {
            HideTips();
            tipMotion.Reset();
            dialogMotion.Reset();
            opening = null;
        }

        void HideModal()
        {
            dialogMotion.Close();
            opening=null;
        }

        RectTransform Dialog(string name,string heading,float height,bool close=true)
        {
            HideTips();
            modal.gameObject.SetActive(true);
            HideChildren(modal);
            var shade=Pic(modal,"Shade",null,450,800,1800,3800,false,"160F0BBF");
            shade.raycastTarget=true;
            var p=Node(modal,name+"Root",450,823,790,height);
            HideChildren(p);
            DrawPanel(p,heading,height);
            if(close)
            {
                var btn=Pic(p,"CloseRoot","clay-close",713,65,80,80);
                Bind(btn.rectTransform,HideModal);
            }
            Resize();
            dialogMotion.Open(modal, p);
            return p;
        }

        void Detail(Collectible item)
        {
            var p=Dialog("Detail",L(K.recycle_detail),1110);
            p.Find("m_Title").GetComponent<TMPro.TMP_Text>().font=localeFont;
            int count=Bag.Count(item.Id), level=Bag.Level(item.Id,Rules);
            Pic(p,"Icon","col-"+item.Key,395,269,341,299);
            Local(p,"Name",L(filters[item.Quality+1])+"   "+ItemTitle(item),395,470,666,43,Inks[item.Quality]);
            Local(p,"Price",Format(K.recycle_price,item.Price.ToString("N0")),395,538,570,34);
            Local(p,"Level",level==0?L(K.recycle_missing):level==3?L(K.recycle_full):Format(K.recycle_level,level),182,630,214,35);
            Stars(p,387,630,level);
            int target=Rules.Thresholds[Math.Min(level,2)];
            Local(p,"Count",Format(K.recycle_units,count+" / "+target),609,630,201,35);
            Progress(p,90,694,610,count/(float)target);
            for(int i=0;i<3;i++)
            {
                int x=180+215*i;
                Pic(p,"Stage"+i,"collection-frame",x,862,195,197,true,i+1==level?Tints[item.Quality]:"F2DBB1");
                float s=Mathf.Min(150f/item.W,108f/item.H);
                var r=Node(p,"Stage"+i+"Root",x,836,item.W,item.H);
                r.localScale=Vector3.one*s;
                Arrange(r,item,i+1);
                Local(p,"Cost"+i,Format(K.recycle_units,Rules.Thresholds[i]),x,921,165,28);
            }
            Local(p,"Source",L(item.Exclusive?K.recycle_exclusive:K.recycle_source),395,1026,620,34);
        }

        void OpenOrders()
        {
            if(Bag.HasRewards){ShowPending();return;}
            if(Bag.activeOrder>0){ResumeGame?.Invoke();return;}
            ShowOrders();
        }

        public void ShowOrders()
        {
            if(Bag.HasRewards){ShowPending();return;}
            if(Bag.activeOrder>0) selected=Bag.activeOrder;
            DrawOrders();
        }

        void DrawOrders()
        {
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
                void Chance(int type, int percent, int x)
                {
                    Pic(r,"Container"+type,BoxIcon(type),x,124,58,57);
                    Text(r,"Chance"+type,percent+"%",x+73,125,86,28);
                }
                Chance(1,order.Parcel,208);
                Chance(2,order.Safe,364);
                Chance(3,order.LargeSafe,518);
                Bind(r,()=>{selected=id;DrawOrders();});
            }
            Btn(p,"Accept","接取订单   -"+Rules.Cost+" 体力",395,1043,568,125,()=>
            {
                EnergySystem.Sync();
                if(PropDefine.Energy < Rules.Cost)
                {
                    // 保留选单及其高亮。关闭体力窗后仍需玩家自行确认。
                    Energy?.Invoke();
                    return;
                }
                int order = selected;
                dialogMotion.Close(() => StartOrder?.Invoke(order));
            });
        }

        public void ShowPending()
        {
            CloseOverlays();
            if(Bag.HasReceipt)
            {
                Switch(2);
                ShowContents(Bag.receipt);
                return;
            }
            if(Bag.pendingSummary)
            {
                var p=Dialog("Summary","订单完成",827,false);
                Text(p,"Wins","累计完成 "+Bag.wins+" 单",395,169,590,42);
                int n=Math.Min(Bag.lastBoxCount,Bag.boxes.Count);
                var stacks=Bag.boxes.Skip(Bag.boxes.Count-n).GroupBy(id=>id).OrderBy(b=>b.Key).ToArray();
                for(int i=0;i<stacks.Length;i++)
                {
                    int id=stacks[i].Key;
                    float x=395+236*(i-(stacks.Length-1)*.5f);
                    Pic(p,"Box"+i,BoxIcon(id),x,341,171,172);
                    Text(p,"Name"+i,BoxName(tables.TbBox.Get(id))+" ×"+stacks[i].Count(),x,480,222,31);
                }
                if(n==0)Text(p,"NoBox","本单未发现箱子",395,350,626,38);
                int next=Rules.Cycle-Bag.wins%Rules.Cycle;
                string hint=Bag.bonusCoins>0?"额外金币 +"+Bag.bonusCoins:
                    "再完成 "+next+" 单可得幸运保险箱";
                Text(p,"Bonus",hint,395,568,677,34);
                Btn(p,"Confirm",n>0?"已入仓库，返回主页":"返回主页",395,706,490,117,()=>
                {
                    Bag.pendingSummary=false;
                    if (Bag.bonusCoins > 0) GameFeedback.Coins();
                    Bag.lastBoxCount=0;
                    Save?.Invoke();
                    HideModal();
                    Switch(0);
                    RefreshHome();
                });
            }
        }

        void ReturnToWarehouse(int type)
        {
            Switch(2);
            DrawWarehouse(type);
        }

        void ShowContents(BoxReceipt result)
        {
            opening=result;
            pop=0;
            revealed=0;
            var p = Dialog("Loot", "开箱收获", 1400, false);
            int count = result.ids.Length;
            searchStatus = Text(p, "Subtitle", "", 395, 130, 610, 38);
            int columns = tables.TbBox.Get(result.type).Maximum;
            var layout = new RectInt[count];
            // 最多五件 3×3 物品，六列九行可以容纳两列大件。
            if (!PackLoot(columns, layout))
            {
                columns = 6;
                for (int i = 0; i < count; i++)
                {
                    Vector2Int size = LootSize(tables.TbCollectible.Get(result.ids[i]).Key);
                    layout[i] = new RectInt(i % 2 * 3, i / 2 * 3, size.x, size.y);
                }
            }

            const int rows = 9;
            const float cell = 116f;
            var grid = Node(p, "GridRoot", 395, 699, columns * cell, rows * cell);
            HideChildren(grid);
            for (int y = 0; y < rows; y++)
            for (int x = 0; x < columns; x++)
            {
                Pic(grid, "Cell" + (y * columns + x), "clay-cell",
                    (x + .5f) * cell, (y + .5f) * cell, cell - 3, cell - 3, true);
            }
            for (int i = 0; i < count; i++)
            {
                RectInt area = layout[i];
                var slot = Node(grid, "Drop" + i + "Root", area.center.x * cell, area.center.y * cell,
                    area.width * cell - 3, area.height * cell - 3);
                lootSlots[i] = slot;
                slot.SetAsLastSibling();
                slot.localScale = Vector3.one;
                HideChildren(slot);
                Vector2 size = slot.sizeDelta;
                Pic(slot, "Frame", "collection-frame", size.x / 2, size.y / 2, size.x, size.y, true, "A69D94");
                Text(slot, "Unknown", "?", size.x / 2, size.y / 2, size.x, 76, "FFF1D6");
            }
            continueButton=Btn(p,"Continue","全部揭晓",395,1305,433,120,()=>
            {
                if(opening==null)return;
                if(revealed<count)
                {
                    // 跳过只反馈本次未揭晓的最高品质，不逐件重启搜寻。
                    int highest = 0;
                    while (revealed < count) highest = Math.Max(highest, RevealItem(true));
                    GameFeedback.Reveal(highest);
                    pop = 0;
                    lootSlots[count-1].localScale=Vector3.one;
                    return;
                }
                var completed=opening;
                if (completed.converted != null && completed.converted.Any(value => value > 0))
                    GameFeedback.Coins();
                opening=null;
                Bag.receipt=null;
                Save?.Invoke();
                RefreshHome();
                dialogMotion.Close(() => ShowHighlights(completed));
            });
            // 与格子共用网格顶部锚点，搜寻过程中只移动镜头，不跟随格子隐藏或缩放。
            searchLens = Node(grid, "SearchRoot", 0, 0, 72, 72);
            searchLens.SetAsLastSibling();
            Component<LootSearchIcon>(searchLens).raycastTarget = false;
            var outline = Component<UnityEngine.UI.Outline>(searchLens);
            outline.effectColor = new Color32(72, 43, 26, 235);
            outline.effectDistance = new Vector2(2, -2);
            BeginSearch();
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
            if(ids.Length==0){ReturnToWarehouse(receipt.type);return;}
            void Show(int index)
            {
                var item=tables.TbCollectible.Get(ids[index]);
                int level=Bag.Level(item.Id,Rules);
                int before=receipt.previous[Array.IndexOf(receipt.ids,item.Id)];
                int old=Rules.Thresholds.Count(n=>n<=before);
                bool upgrade=old>0 && old<level;
                if (upgrade) GameFeedback.Upgrade();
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
                    dialogMotion.Close(() =>
                    {
                        if(index+1<ids.Length) Show(index+1);
                        else ReturnToWarehouse(receipt.type);
                    });
                });
            }
            Show(0);
        }

        // 物品外形决定占格，品质只影响底色和搜寻时间。
        static Vector2Int LootSize(string key) => key switch
        {
            "key" or "bell" or "watch" or "ruby" => Vector2Int.one,
            "tv" or "gramophone" or "temple" => new Vector2Int(3, 3),
            "vase" or "guitar" or "scope" or "chime" or "lamp" => new Vector2Int(2, 3),
            "bike" or "trumpet" or "plane" or "carp" => new Vector2Int(3, 2),
            _ => new Vector2Int(2, 2)
        };

        bool PackLoot(int columns, RectInt[] layout)
        {
            // 按存档顺序从左上向右下寻找空位，重播时无需重新抽奖。
            int cursor = 0;
            for (int i = 0; i < layout.Length; i++)
            {
                Vector2Int size = LootSize(tables.TbCollectible.Get(opening.ids[i]).Key);
                bool placed = false;
                while (cursor < columns * 9)
                {
                    var area = new RectInt(cursor % columns, cursor / columns, size.x, size.y);
                    cursor++;
                    if (area.xMax > columns || area.yMax > 9) continue;
                    bool occupied = false;
                    for (int j = 0; j < i; j++)
                        if (area.Overlaps(layout[j])) { occupied = true; break; }
                    if (occupied) continue;
                    layout[i] = area;
                    placed = true;
                    break;
                }
                if (!placed) return false;
            }
            return true;
        }

        void BeginSearch()
        {
            var slot = lootSlots[revealed];
            slot.Find("m_Unknown").gameObject.SetActive(false);
            slot.Find("m_Frame").GetComponent<UnityEngine.UI.Image>().color = ColorOf("696563");
            searchStatus.text = $"正在搜寻  {revealed + 1}/{opening.ids.Length}";
            searchDuration = searchSeconds[tables.TbCollectible.Get(opening.ids[revealed]).Quality];
            revealTime = searchDuration;
            nextRustle = .16f;
            searchCenter = slot.anchoredPosition;
            searchLens.anchoredPosition = searchCenter + Vector2.right * 15f;
        }

        float pop, nextRustle;
        void TickReveal()
        {
            if (opening == null || dialogMotion.Entering) return;
            if (pop > 0)
            {
                pop = Mathf.Max(0, pop - Time.unscaledDeltaTime);
                lootSlots[revealed - 1].localScale = Vector3.one * (1 + .06f * Mathf.Sin(Mathf.PI * pop / .22f));
            }
            if (revealed == opening.ids.Length) return;
            revealTime -= Time.unscaledDeltaTime;
            // 只移动中心点，镜柄始终朝右下方。
            float angle = (searchDuration - revealTime) * 2f * Mathf.PI / .85f;
            searchLens.anchoredPosition = searchCenter + new Vector2(Mathf.Cos(angle), -Mathf.Sin(angle)) * 15f;
            if (revealTime <= 0)
            {
                int quality = RevealItem(false);
                GameFeedback.Reveal(quality);
                return;
            }
            // 跟随放大镜计时，无循环音源；最后留一点安静时间给揭晓声。
            if (searchDuration - revealTime >= nextRustle && revealTime > .15f)
            {
                GameFeedback.Search();
                nextRustle += .48f;
            }
        }

        int RevealItem(bool skip)
        {
            if (revealed > 0) lootSlots[revealed - 1].localScale = Vector3.one;
            var item = tables.TbCollectible.Get(opening.ids[revealed]);
            var slot = lootSlots[revealed++];
            Vector2 size = slot.sizeDelta;
            slot.Find("m_Frame").GetComponent<UnityEngine.UI.Image>().color = ColorOf(Tints[item.Quality]);
            Pic(slot, "Icon", "col-" + item.Key, size.x / 2, size.y / 2, size.x * .82f, size.y * .82f);
            pop = .22f;
            if (revealed < opening.ids.Length)
            {
                if (!skip) BeginSearch();
            }
            else
            {
                searchLens.gameObject.SetActive(false);
                searchStatus.text = $"获得 {revealed} 件藏品";
                Text(continueButton, "Label", "收下藏品", 216, 53, 390, 44);
            }
            return item.Quality;
        }
    }
}
