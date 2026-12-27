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
            replaceMotion.Reset();
            summaryMotion?.Kill();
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

        void BeginDialog()
        {
            HideTips();
            replaceMotion.Reset();
            modal.gameObject.SetActive(true);
            HideChildren(modal);
            var shade=Pic(modal,"Shade",null,450,800,1800,3800,false,"160F0BBF");
            Bind(shade.rectTransform,HideTips);
        }

        RectTransform Dialog(string name,string heading,float height,bool close=true)
        {
            BeginDialog();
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
            CenterCard(cover);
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

        RectTransform ordersCard;
        int newOrderId;
        static readonly string[] tierColors = { "75BC31", "3985E8", "9C4DCE", "E6483C" };
        static readonly string[] orderLevels = { K.summary_easy, K.summary_hard, K.summary_expert, K.summary_extreme };

        public void ShowOrders()
        {
            if (Bag.HasRewards) { ShowPending(); return; }
            bool reset = Daily.ResetIfNeeded(DateTime.Now);
            bool changed = Bag.EnsureOffers(tables);
            // 只在首次打开时消费未读状态，本次弹窗内重绘仍保留角标。
            newOrderId = Bag.unseenOrderId;
            Bag.unseenOrderId = 0;
            if (changed || reset || newOrderId != 0) Save?.Invoke();
            BeginDialog();
            ordersCard = (RectTransform)modal.Find("m_OrdersRoot");
            ordersCard.SetAsLastSibling();
            ordersCard.gameObject.SetActive(true);
            Bind((RectTransform)ordersCard.Find("m_Close"), () => { if (!watching) HideModal(); });
            Bind((RectTransform)ordersCard.Find("m_AcceptRoot"), AcceptOrder);
            Bind((RectTransform)ordersCard.Find("m_RefreshRoot"), RefreshOffers);
            var overlay = (RectTransform)ordersCard.Find("m_HelpOverlayRoot");
            Bind(overlay, () => overlay.gameObject.SetActive(false));
            Resize();
            DrawOrders();
            dialogMotion.Open(modal, ordersCard);
            int index = Array.IndexOf(Bag.orderOffers,newOrderId);
            if (index >= 0)
            {
                var row = ordersCard.Find("m_Row"+index+"Root");
                var badge = row.Find("m_NewRoot");
                badge.DOScale(1f,.28f).From(.72f).SetDelay(.16f).SetEase(Ease.OutBack).SetUpdate(true).SetLink(badge.gameObject);
                var image = row.GetComponent<UnityEngine.UI.Image>();
                image.DOColor(image.color,.5f).From(ColorOf("FFEA93")).SetUpdate(true).SetLink(row.gameObject);
            }
        }

        bool OrdersVisible => ordersCard && ordersCard.gameObject.activeInHierarchy && dialogMotion.Visible;

        void DrawOrders()
        {
            var ids = Bag.orderOffers;
            if (!ids.Contains(selected)) selected = ids.FirstOrDefault();
            ordersCard.Find("m_HelpOverlayRoot").gameObject.SetActive(false);
            SummaryText(ordersCard,"Title").text = L(K.orders_choose);
            for (int i=0; i<CollectionData.OfferCount; i++)
            {
                var row = (RectTransform)ordersCard.Find("m_Row"+i+"Root");
                row.gameObject.SetActive(i<ids.Length);
                if (i>=ids.Length) continue;
                var order = tables.TbOrder.Get(ids[i]);
                int index = i;
                bool chosen = order.Id == selected;
                var background = row.GetComponent<UnityEngine.UI.Image>();
                background.DOKill();
                background.color = ColorOf(chosen ? "FFDE70" : "FFF9ED");
                row.Find("m_Tick").gameObject.SetActive(chosen);
                row.Find("m_Ring").gameObject.SetActive(!chosen);
                row.Find("m_Inner").gameObject.SetActive(!chosen);
                bool isNew = order.Id == newOrderId;
                var badge = (RectTransform)row.Find("m_NewRoot");
                badge.DOKill();
                badge.localScale = Vector3.one;
                badge.gameObject.SetActive(isNew);
                if (isNew) SummaryText(badge,"Label").text = L(K.orders_new);
                var title = SummaryText(row,"Name");
                title.text = L(order.TitleKey);
                // 左边缘不动，给长名称和 NEW 留出互不重叠的区域。
                title.fontSizeMin = isNew ? 16f : 25.85f;
                Place(title.rectTransform,isNew ? 233 : 265,55,isNew ? 238 : 302,68);
                SummaryText(row,"Items").text = Format(K.orders_items,order.PieceCount);
                var high = row.Find("m_HighRoot");
                high.gameObject.SetActive(order.IsHighReward);
                SummaryText(high,"Label").text = L(K.orders_high);
                var tier = row.Find("m_TierRoot");
                tier.GetComponent<UnityEngine.UI.Image>().color = ColorOf(tierColors[order.Tier-1]);
                SummaryText(tier,"Label").text = L(orderLevels[order.Tier-1]);
                var help = (RectTransform)row.Find("m_HelpRoot");
                SummaryText(help,"Label").text = "?";
                Bind(help, () => ShowOrderOdds(index,order));
                Bind(row, () => { if (!watching) { selected=order.Id; DrawOrders(); } });
            }

            var accept = ordersCard.Find("m_AcceptRoot");
            accept.GetComponent<UnityEngine.UI.Button>().interactable = selected>0;
            SummaryText(accept,"Label").text = L(K.orders_accept);
            SummaryText(accept,"Cost").text = "-"+Rules.Cost;
            var button = ordersCard.Find("m_RefreshRoot");
            int left = Rules.FreeRefreshes-Daily.orderRefreshes;
            bool free = left>0;
            button.Find("m_Arrows").gameObject.SetActive(free);
            button.Find("m_Video").gameObject.SetActive(!free);
            var label = SummaryText(button,"Label");
            label.text = L(free ? K.orders_free : K.orders_ad);
            label.rectTransform.anchoredPosition = new Vector2(37,free ? -42 : -63);
            var count = SummaryText(button,"Count");
            count.gameObject.SetActive(free);
            count.text = left+"/"+Rules.FreeRefreshes;
        }

        void ShowOrderOdds(int index, Order order)
        {
            if (watching) return;
            var overlay = ordersCard.Find("m_HelpOverlayRoot");
            var bubble = (RectTransform)overlay.Find("m_BubbleRoot");
            var tail = (RectTransform)bubble.Find("m_Tail");
            bool below = index<2;
            var help = ordersCard.Find("m_Row"+index+"Root/m_HelpRoot/m_Disc");
            var point = overlay.InverseTransformPoint(help.position);
            float x = Mathf.Min(point.x-256,ordersCard.rect.width/2-bubble.rect.width/2-10);
            bubble.anchoredPosition = new Vector2(x,point.y-overlay.GetComponent<RectTransform>().rect.yMax+(below ? -305 : 250));
            tail.localScale = new Vector3(1,below ? 1 : -1,1);
            tail.anchoredPosition = new Vector2(point.x-x,below ? 15 : -bubble.rect.height-15);
            SummaryText(bubble,"Title").text = Format(K.orders_rates,L(order.TitleKey));
            SummaryText(bubble,"Note").text = L(K.orders_note);
            int[] rates = { order.Parcel,order.Safe,order.LargeSafe };
            for (int i=0; i<rates.Length; i++)
            {
                var slot = bubble.Find("m_Box"+i+"Root");
                SummaryText(slot,"Name").text = L(adBoxes[i]);
                SummaryText(slot,"Rate").text = rates[i]+"%";
            }
            overlay.gameObject.SetActive(true);
        }

        void ApplyRefreshedOffers(int[] next)
        {
            newOrderId = 0;
            Bag.orderOffers = next;
        }

        void RefreshOffers()
        {
            if (watching || !OrdersVisible || replaceMotion.Visible) return;
            Daily.ResetIfNeeded(DateTime.Now);
            var previous = Bag.orderOffers;
            var next = Bag.RollRefresh(tables);
            if (next==null) { Notify(L(K.orders_unavailable)); return; }
            if (Daily.orderRefreshes < Rules.FreeRefreshes)
            {
                Daily.orderRefreshes++;
                ApplyRefreshedOffers(next);
                Save?.Invoke();
                DrawOrders();
                return;
            }

            // 只允许当前列表对应的激励回调提交，跨日不扣新一天的免费次数。
            int activeOrder = Bag.activeOrder;
            WatchOffer(Offer("order_refresh"),
                () => OrdersVisible && Bag.orderOffers==previous && Bag.activeOrder==activeOrder,
                () => ApplyRefreshedOffers(next), DrawOrders).Forget();
        }

        readonly PopupMotion replaceMotion = new PopupMotion();
        RectTransform replaceCard;

        bool HasOrderEnergy()
        {
            EnergySystem.Sync();
            if(PropDefine.Energy >= Rules.Cost) return true;
            // 关闭体力窗后仍保留选单及其高亮，不自动接单。
            Energy?.Invoke();
            return false;
        }

        void AcceptOrder()
        {
            if(watching || !OrdersVisible || !Bag.orderOffers.Contains(selected) || replaceMotion.Visible || !HasOrderEnergy()) return;
            int order=selected;
            var board=Bag.activeOrder>0 ? Bag.board : null;
            var stacks=board?.PickedBoxIds().Where(id=>id<=adBoxes.Length).GroupBy(id=>id).OrderBy(g=>g.Key).ToArray();
            if(stacks==null || stacks.Length==0)
            {
                dialogMotion.Close(()=>StartOrder?.Invoke(order));
                return;
            }

            // 保留原选单，遮罩拦截点击。包括同档重开在内，确认前不改动旧局。
            var overlay=(RectTransform)modal.Find("m_ReplaceOrderRoot");
            overlay.SetAsLastSibling();
            replaceCard=(RectTransform)overlay.Find("m_CardRoot");
            for(int i=1;i<=adBoxes.Length;i++)
                replaceCard.Find("m_Box"+i+"Root").gameObject.SetActive(false);
            for(int i=0;i<stacks.Length;i++)
            {
                var slot=(RectTransform)replaceCard.Find("m_Box"+stacks[i].Key+"Root");
                slot.gameObject.SetActive(true);
                slot.anchoredPosition=new Vector2(230*(i-(stacks.Length-1)*.5f),slot.anchoredPosition.y);
                slot.Find("m_Count").GetComponent<TMP_Text>().text="×"+stacks[i].Count();
            }
            RefreshReplaceText();
            Bind((RectTransform)replaceCard.Find("m_Close"),()=>replaceMotion.Close());
            Bind((RectTransform)replaceCard.Find("m_ResumeRoot"),()=>
            {
                replaceMotion.Reset();
                dialogMotion.Close(()=>ResumeGame?.Invoke());
            });
            Bind((RectTransform)replaceCard.Find("m_ReplaceRoot"),()=>
            {
                replaceMotion.Reset();
                if(HasOrderEnergy()) dialogMotion.Close(()=>StartOrder?.Invoke(order));
            });
            replaceMotion.Open(overlay,replaceCard);
        }

        void RefreshReplaceText()
        {
            void Label(string path,string text) => replaceCard.Find(path).GetComponent<TMP_Text>().text=text;
            Label("m_Title",L(K.order_replace_title));
            Label("m_Picked",L(K.order_picked));
            Label("m_Warning",L(K.order_loss));
            Label("m_ResumeRoot/m_Label",L(K.order_resume));
            Label("m_ResumeRoot/m_Free",L(K.order_no_cost));
            Label("m_ReplaceRoot/m_Label",L(K.order_replace));
            Label("m_ReplaceRoot/m_Cost","-"+Rules.Cost);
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
            summaryMotion?.Kill();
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
            if (!Bag.pendingSummary) return;
            BeginDialog();
            var card = (RectTransform)modal.Find("m_SummaryRoot");
            card.SetAsLastSibling();
            card.gameObject.SetActive(true);
            Resize();
            DrawSummary(card, true);
            dialogMotion.Open(modal, card);
        }

        Sequence summaryMotion;

        static TMP_Text SummaryText(Transform parent, string name) => parent.Find("m_"+name).GetComponent<TMP_Text>();

        void RefreshSummary()
        {
            if (!Bag.pendingSummary || !modal || !modal.gameObject.activeInHierarchy) return;
            var card = (RectTransform)modal.Find("m_SummaryRoot");
            if (card.gameObject.activeSelf) DrawSummary(card, false);
        }

        void DrawSummary(RectTransform card, bool animate)
        {
            summaryMotion?.Kill();
            if (animate)
                summaryMotion = DOTween.Sequence().SetUpdate(true).SetLink(card.gameObject).OnKill(()=>summaryMotion=null);
            var finished = tables.TbOrder.GetOrDefault(Bag.lastOrder);
            int tier = (finished?.Tier ?? 1)-1;
            SummaryText(card,"Title").text = L(K.ad_summary);
            SummaryText(card,"Order").text = finished==null ? Format(K.ad_wins,Bag.wins) :
                L(finished.TitleKey)+" / <color=#"+Inks[tier==3 ? 4 : tier]+">"+L(orderLevels[tier])+"</color>";
            int n = Mathf.Clamp(Bag.lastBoxCount, 0, Bag.boxes.Count);
            DrawSummaryLoot(card, n);
            DrawSummaryProgress(card, n);
            DrawOrderOffer((RectTransform)card.Find("m_OfferRoot"));

            var homeButton = (RectTransform)card.Find("m_HomeRoot");
            homeButton.gameObject.SetActive(n>0);
            SummaryText(homeButton,"Label").text = L(K.back_home_btn);
            Bind(homeButton, ()=>FinishSummary(Destination.Home));
            var left = (RectTransform)card.Find("m_ConfirmRoot");
            SummaryText(left,"Label").text = L(n>0 ? K.ad_to_stock : K.back_home_btn);
            Bind(left, ()=>FinishSummary(n>0 ? Destination.Warehouse : Destination.Home));
            var right = (RectTransform)card.Find("m_NextOrderRoot");
            SummaryText(right,"Label").text = L(K.ad_next);
            Bind(right, ()=>FinishSummary(Destination.Orders));
        }

        void DrawSummaryLoot(RectTransform card, int n)
        {
            // 只统计本单追加到仓库末尾的箱子，包括里程碑和已领取的广告奖励。
            var stacks = Bag.boxes.Skip(Bag.boxes.Count-n).GroupBy(id=>id).OrderBy(g=>g.Key).ToArray();
            int total = stacks.Length + (Bag.bonusCoins>0 ? 1 : 0);
            SummaryText(card,"Heading").text = L(total>0 ? K.summary_loot : K.summary_all);
            var empty = card.Find("m_EmptyRoot");
            empty.gameObject.SetActive(total==0);
            SummaryText(empty,"Label").text = L(K.ad_no_box);
            var rewards = card.Find("m_RewardsRoot");
            rewards.gameObject.SetActive(total>0);
            var spark = (RectTransform)rewards.Find("m_SparkRoot");
            spark.gameObject.SetActive(false);
            for (int i=0; i<4; i++)
            {
                var slot = (RectTransform)rewards.Find("m_Item"+i+"Root");
                slot.gameObject.SetActive(i<total);
                if (i>=total) continue;
                float x = (i-(total-1)*.5f)*(total==4 ? 178 : 225);
                slot.anchoredPosition = new Vector2(x, slot.anchoredPosition.y);
                int id = i<stacks.Length ? stacks[i].Key : 0;
                var icon = slot.Find("m_Icon").GetComponent<UnityEngine.UI.Image>();
                icon.sprite = art[id==0 ? "clay-coin" : BoxIcon(id)];
                icon.rectTransform.sizeDelta = Vector2.one*(total==4 ? 140 : 164);
                var label = SummaryText(slot,"Label");
                label.rectTransform.sizeDelta = new Vector2(total==4 ? 170 : 212, label.rectTransform.sizeDelta.y);
                if (id>0) label.text = L(adBoxes[id-1])+" ×"+stacks[i].Count();
                else
                {
                    int amount = Bag.bonusCoins*(Bag.bonusCoinsClaimed ? 1+Offer("order_coins").Amount : 1);
                    label.text = Format(K.summary_gold,amount);
                }
                if (id==3)
                {
                    spark.gameObject.SetActive(true);
                    spark.anchoredPosition = new Vector2(x+70, spark.anchoredPosition.y);
                }
                slot.localScale = Vector3.one;
                summaryMotion?.Insert(.12f+.065f*i, slot.DOScale(1,.25f).From(.75f).SetEase(Ease.OutBack));
            }
        }

        static string GoalNumber(int value) => "<color=#CF510D>"+value+"</color>";
        string MilestonePrize(Milestone step, bool highlight=false) => step.Coins>0
            ? Format(K.summary_gold,highlight ? GoalNumber(step.Coins) : step.Coins.ToString())
            : L(adBoxes[step.Box-1]);

        void DrawSummaryProgress(RectTransform card, int n)
        {
            // 本单属于刚完成的这一段，最后一单保留满格，下单再切换目标。
            int cycle = Rules.Cycle;
            int position = (Bag.wins-1) % cycle + 1;
            var stored = card.Find("m_StoredRoot");
            stored.gameObject.SetActive(n>0);
            SummaryText(stored,"Label").text = L(K.ad_stored);
            var stage = SummaryText(card,"Stage");
            stage.gameObject.SetActive(!stored.gameObject.activeSelf);
            stage.text = Format(K.ad_wins,Bag.wins);

            int start = 0;
            Milestone next = null;
            foreach (var step in tables.TbMilestone.DataList)
            {
                if (step.Id<position) start = Math.Max(start,step.Id);
                else if (step.Id<=cycle && (next==null || step.Id<next.Id)) next = step;
            }
            var track = card.Find("m_TrackRoot");
            track.gameObject.SetActive(next!=null);
            var goal = SummaryText(card,"Goal");
            if (next==null) { goal.text=Format(K.ad_wins,Bag.wins); return; }
            int done = position-start, span = next.Id-start;
            bool complete = done==span;
            goal.text = complete ? Format(K.summary_bonus,Bag.wins,MilestonePrize(next,true))
                : Format(K.summary_next,GoalNumber(next.Id-position),MilestonePrize(next,true));
            var prize = track.Find("m_Prize");
            prize.localScale = Vector3.one;
            prize.GetComponent<UnityEngine.UI.Image>().sprite = art[next.Coins>0 ? "clay-coin" : BoxIcon(next.Box)];
            var count = SummaryText(track,"Count");
            var fill = (RectTransform)track.Find("m_Fill");
            bool animate = summaryMotion!=null && !Bag.bonusCoinsClaimed;
            int initial = animate ? done-1 : done;
            count.text = initial+" / "+span;
            fill.sizeDelta = new Vector2(548f*initial/span,fill.sizeDelta.y);
            if (!animate) return;

            string previous = count.text, current = done+" / "+span;
            summaryMotion.Insert(.2f, DOTween.To(()=> (float)initial, value=>
            {
                fill.sizeDelta = new Vector2(548f*value/span,fill.sizeDelta.y);
                count.text = value>=done ? current : previous;
            },done,.38f).SetEase(Ease.InOutSine));
            if (complete)
            {
                summaryMotion.Append(prize.DOScale(1.28f,.15f).SetEase(Ease.OutQuad));
                summaryMotion.Append(prize.DOScale(1f,.22f).SetEase(Ease.OutBack));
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
