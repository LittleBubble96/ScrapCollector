using Cysharp.Threading.Tasks;
using DG.Tweening;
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
        readonly RectTransform[] lootSlots = new RectTransform[6];
        RectTransform continueButton, lootPanel;
        readonly PopupMotion dialogMotion = new PopupMotion();

        public void CloseOverlays()
        {
            HideTips();
            var cover=panel.Find("m_PlacementCover");
            if(cover){cover.DOKill();cover.gameObject.SetActive(false);}
            StopDelivery();
            tipMotion.Reset();
            dialogMotion.Reset();
            opening = null;
        }

        void HideModal()
        {
            if (opening != null && !lootPanel.gameObject.activeSelf)
            {
                // 从藏品详情回到原开箱面板，保留已揭晓物品、倒计时和回执。
                modal.Find("m_DetailRoot").gameObject.SetActive(false);
                lootPanel.gameObject.SetActive(true);
                dialogMotion.Open(modal, lootPanel);
                return;
            }
            dialogMotion.Close();
        }

        RectTransform Dialog(string name,string heading,float height,bool close=true)
        {
            HideTips();
            modal.gameObject.SetActive(true);
            HideChildren(modal);
            var shade=Pic(modal,"Shade",null,450,800,1800,3800,false,"160F0BBF");
            Bind(shade.rectTransform,HideTips);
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
            int count=Bag.Count(item.Id), level=Bag.Level(item.Id,Rules);
            var p=Dialog("Detail",L(K.recycle_detail),level>0?1180:1040);
            p.Find("m_Title").GetComponent<TMP_Text>().font=localeFont;
            var quality=item.Quality;
            var hero=Pic(p,"Showcase","detail-base",395,261,700,321,false,Tints[quality]).rectTransform;
            Pic(hero,"Glow","detail-rays",350,160,320,320,false,"FFF4B7EF");
            for(int side=0;side<2;side++)
            {
                var leaves=Pic(hero,"Branch"+side,"detail-branch",side==0?92:608,237,125,125,false,Inks[quality]+"65");
                leaves.rectTransform.localScale=new Vector3(side==0?1:-1,1,1);
            }
            Pic(hero,"Leaf","detail-leaf",91,68,139,99,false,Inks[quality]);
            Local(hero,"Quality",L(filters[quality+1]),91,68,99,31,"FFF8DE");
            Local(p,"Name",ItemTitle(item),395,464,690,54);
            Pic(p,"ValuePlate","detail-base",395,526,390,59,true,"FFE0B780");
            Pic(p,"Coin","clay-coin",241,525,49,49);
            Local(p,"Price",Format(K.recycle_price,item.Price.ToString("N0")),419,526,304,34);
            Local(p,"Level",level==0?L(K.recycle_missing):level==3?L(K.recycle_full):Format(K.recycle_level,level),174,606,220,35);
            Stars(p,395,606,level);
            int target=Rules.Thresholds[Math.Min(level,2)];
            Local(p,"Count",Format(K.recycle_units,count+" / "+target),616,606,220,35);
            Progress(p,73,662,644,Mathf.Clamp01(count/(float)target));

            var previews=new RectTransform[3];
            var borders=new RectTransform[3];
            void SelectStage(int index)
            {
                for(int i=0;i<3;i++)
                {
                    previews[i].gameObject.SetActive(i==index);
                    borders[i].gameObject.SetActive(i==index);
                }
            }
            for(int i=0;i<3;i++)
            {
                int index=i,stage=i+1,x=178+217*i;
                previews[i]=Node(hero,"Preview"+stage+"Root",350,160,466,281);
                DetailPieces(previews[i],item,stage);
                var card=Pic(p,"Stage"+stage+"Root","collection-frame",x,812,205,202,true,
                    stage==level?Tints[quality]:"F6DEB9").rectTransform;
                borders[i]=Pic(card,"Selected","tips-selected",102,101,209,206,true).rectTransform;
                var thumb=Node(card,"ThumbRoot",102,80,174,127);
                DetailPieces(thumb,item,stage);
                Local(card,"Cost",Format(K.recycle_units,Rules.Thresholds[i]),102,167,184,32);
                Pic(card,"Check","daily-tick",184,20,45,45).gameObject.SetActive(stage==level);
                Bind(card,()=>SelectStage(index));
            }
            SelectStage(Math.Max(0,level-1));
            Local(p,"Source",L(item.Exclusive?K.recycle_exclusive:K.recycle_source),395,969,680,33);
            if(level==0)return;
            var locate=Pic(p,"LocateRoot","collection-action",395,1080,386,134).rectTransform;
            Pic(locate,"House","nav-cottage",81,61,90,86);
            Local(locate,"Label",L(K.recycle_placement),238,62,222,40);
            Bind(locate,()=>ShowPlacement(item,level));
        }

        void DetailPieces(RectTransform parent,Collectible item,int stage)
        {
            HideChildren(parent);
            var rows=tables.TbDisplay.DataList.Where(r=>r.CollectibleId==item.Id && r.Level==stage)
                .OrderByDescending(r=>r.Primary).ToArray();
            var size=parent.sizeDelta;
            for(int i=0;i<rows.Length;i++)
            {
                bool main=i==0;
                float x=main ? .5f : i==1 ? .17f : .83f;
                bool pair=rows.Length==4 && i>=2;
                float y=main ? .5f : pair ? (i==2 ? .26f : .74f) : .56f;
                float w=rows.Length==1 ? 1 : main ? .47f : .25f;
                var slot=Node(parent,"Art"+i+"Root",size.x*x,size.y*y,size.x*w,size.y*(main ? 1 : pair ? .42f : .55f));
                ShowPiece(slot,rows[i],true);
            }
        }

        void ShowPlacement(Collectible item,int level)
        {
            dialogMotion.Reset();
            Switch(0);
            foreach(var row in tables.TbDisplay.DataList.Where(r=>r.CollectibleId==item.Id && r.Level==level))
            {
                var group=decor.Find("m_Display"+row.Id+"Root") as RectTransform;
                if(!group)continue;
                var halo=Pic(group,"Highlight","detail-rays",row.W*.5f,row.H*.5f,
                    row.W*2,row.H*2,false,"FFF182").rectTransform;
                halo.SetAsFirstSibling();
                halo.DOKill();
                halo.localScale=Vector3.one;
                halo.DOScale(1.38f,.36f).SetLoops(6,LoopType.Yoyo).SetUpdate(true)
                    .SetLink(halo.gameObject).OnComplete(()=>halo.gameObject.SetActive(false));
            }
            if(opening==null)return;
            // 开箱中暂时展示主页，点击任意处或稍候返回原箱，收下前不清除回执。
            var cover=Node(panel,"PlacementCover",450,800,4000,6000);
            cover.SetAsLastSibling();
            void ReturnToBox()
            {
                cover.DOKill();
                cover.gameObject.SetActive(false);
                Switch(2);
                HideModal();
            }
            Bind(cover,ReturnToBox);
            DOVirtual.DelayedCall(2.3f,ReturnToBox).SetTarget(cover).SetLink(cover.gameObject);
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

        bool summaryOverlay;

        public void SetSummaryOverlay(bool visible)
        {
            if (visible) Switch(0);
            summaryOverlay = visible;
            root.GetComponent<UnityEngine.UI.Image>().enabled = !visible;
            home.gameObject.SetActive(!visible && active == 0);
            header.gameObject.SetActive(!visible);
            nav.gameObject.SetActive(!visible);
            if (visible) toast.gameObject.SetActive(false);
        }

        enum Destination { Home, Warehouse, Orders }

        void FinishSummary(Destination destination)
        {
            if (!Bag.pendingSummary || watching) return;
            Bag.pendingSummary = false;
            Bag.lastBoxCount = 0;
            if (Bag.bonusCoins > 0) GameFeedback.Coins();
            Save?.Invoke();
            if (summaryOverlay)
            {
                GameManager.Instance.EndRound();
                SetSummaryOverlay(false);
            }
            Switch(destination == Destination.Warehouse ? 2 : 0);
            if (destination == Destination.Orders)
            {
                selected = Bag.lastOrder;
                ShowOrders();
            }
            else HideModal();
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
                int n=Math.Min(Bag.lastBoxCount,Bag.boxes.Count);
                float height=n>0?970:730;
                var p=Dialog("Summary",L(K.ad_summary),height,false);
                Local(p,"Wins",Format(K.ad_wins,Bag.wins),395,169,590,42);
                var stacks=Bag.boxes.Skip(Bag.boxes.Count-n).GroupBy(id=>id).OrderBy(b=>b.Key).ToArray();
                for(int i=0;i<stacks.Length;i++)
                {
                    int id=stacks[i].Key;
                    float x=395+236*(i-(stacks.Length-1)*.5f);
                    Pic(p,"Box"+i,BoxIcon(id),x,341,171,172);
                    Local(p,"Name"+i,L(adBoxes[id-1])+" ×"+stacks[i].Count(),x,480,222,31);
                }
                if(n==0)Local(p,"NoBox",L(K.ad_no_box),395,278,626,38);

                if (n > 0)
                {
                    Local(p,"Stock",L(K.ad_stored),395,556,650,35,"508135");
                    var homeButton = Node(p,"SummaryHomeRoot",695,103,160,144);
                    Pic(homeButton,"House","nav-cottage",80,46,88,84);
                    Local(homeButton,"Label",L(K.back_home_btn),80,111,154,30);
                    Bind(homeButton,()=>FinishSummary(Destination.Home));
                }
                DrawOrderOffer(p,n>0?674:418);
                var left=Btn(p,"Confirm",n>0?L(K.ad_to_stock):L(K.back_home_btn),213,height-136,329,120,
                    ()=>FinishSummary(n>0?Destination.Warehouse:Destination.Home));
                left.GetComponentInChildren<TMP_Text>().font=localeFont;
                var nextOrder=Btn(p,"NextOrder",L(K.ad_next),577,height-136,329,120,
                    ()=>FinishSummary(Destination.Orders));
                nextOrder.GetComponent<UnityEngine.UI.Image>().sprite=art["clay-green"];
            }
        }

        void ShowContents(BoxReceipt result,bool appended=false)
        {
            opening=result;
            pop=0;
            revealed=0;
            var p = lootPanel = Dialog("Loot", L(K.ad_loot), 1400, false);
            Bind(p, HideTips);
            int count = result.ids.Length;
            searchStatus = Text(p, "Subtitle", "", 395, 130, 610, 38);
            int columns = tables.TbBox.Get(result.type).Maximum;
            bool mystery=CanDrawExtra();
            var layout = new RectInt[count+(mystery?1:0)];
            // 最多六件 3×3 物品，六列九行可以容纳两列大件。
            if (!PackLoot(columns, layout))
            {
                columns = 6;
                for (int i = 0; i < layout.Length; i++)
                {
                    Vector2Int size = i==count ? new Vector2Int(2,2) : LootSize(tables.TbCollectible.Get(result.ids[i]).Key);
                    layout[i] = new RectInt(i % 2 * 3, i / 2 * 3, size.x, size.y);
                }
            }

            const int rows = 9;
            const float cell = 108f;
            var grid = Node(p, "GridRoot", 395, 664, columns * cell, rows * cell);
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
                // 复用槽位时先清除上一箱的点击事件，未知物品不能提前查看。
                Bind(slot, HideTips);
                slot.SetAsLastSibling();
                slot.localScale = Vector3.one;
                HideChildren(slot);
                Vector2 size = slot.sizeDelta;
                Pic(slot, "Frame", "collection-frame", size.x / 2, size.y / 2, size.x, size.y, true, "A69D94");
                Text(slot, "Unknown", "?", size.x / 2, size.y / 2, size.x, 76, "FFF1D6");
            }
            if(mystery)
            {
                var area=layout[count];
                var tile=Pic(grid,"Mystery","collection-frame",area.center.x*cell,area.center.y*cell,
                    area.width*cell-3,area.height*cell-3,true,"FFDC86").rectTransform;
                tile.SetAsLastSibling();
                Pic(tile,"Light","detail-rays",106,106,208,208);
                Text(tile,"Question","?",106,106,165,119,"D77B12");
                tile.gameObject.SetActive(false);
            }
            continueButton=Btn(p,"Continue",L(K.ad_all),395,1305,433,120,()=>
            {
                if(opening==null || watching)return;
                HideTips();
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
                opening=null;
                Bag.receipt=null;
                Save?.Invoke();
                RefreshHome();
                dialogMotion.Close(() => Deliver(completed));
            });
            // 与格子共用网格顶部锚点，搜寻过程中只移动镜头，不跟随格子隐藏或缩放。
            searchLens = Node(grid, "SearchRoot", 0, 0, 72, 72);
            searchLens.SetAsLastSibling();
            Component<LootSearchIcon>(searchLens).raycastTarget = false;
            var outline = Component<UnityEngine.UI.Outline>(searchLens);
            outline.effectColor = new Color32(72, 43, 26, 235);
            outline.effectDistance = new Vector2(2, -2);
            if(appended)while(revealed<count-1)RevealItem(true);
            BeginSearch();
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
                Vector2Int size = i==opening.ids.Length ? new Vector2Int(2,2) : LootSize(tables.TbCollectible.Get(opening.ids[i]).Key);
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
            searchStatus.text = Format(K.ad_looking,revealed+1,opening.ids.Length);
            searchDuration = searchSeconds[tables.TbCollectible.Get(opening.ids[revealed]).Quality];
            revealTime = searchDuration;
            nextRustle = .16f;
            searchCenter = slot.anchoredPosition;
            searchLens.anchoredPosition = searchCenter + Vector2.right * 15f;
        }

        float pop, nextRustle;
        void TickReveal()
        {
            if (opening == null || !lootPanel.gameObject.activeSelf || dialogMotion.Entering) return;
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
            slot.Find("m_Unknown").gameObject.SetActive(false);
            Bind(slot, () => ShowCollectibleTip(slot, item));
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
                searchStatus.text = Format(K.ad_found,revealed);
                DrawLootActions();
            }
            return item.Quality;
        }
    }
}
