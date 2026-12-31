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
        private int _selected = 1;
        private int _revealed;
        private float _revealTime;
        private float _searchDuration;
        private RectTransform _searchLens;
        private Vector2 _searchCenter;
        private TMP_Text _searchStatus;
        private readonly float[] _searchSeconds =
        {
            .4f,
            .7f,
            1.2f,
            2f,
            3f
        };
        private BoxReceipt _opening;
        private readonly RectTransform[] _lootSlots = new RectTransform[6];
        private RectTransform _continueButton, _lootPanel;
        private readonly PopupMotion _dialogMotion = new PopupMotion();
        public void CloseOverlays()
        {
            StopDialogMotion();
            HideTips();
            var cover = _panel.Find("m_PlacementCover");
            if (cover)
            {
                cover.DOKill();
                cover.gameObject.SetActive(false);
            }

            StopDelivery();
            _tipMotion.Reset();
            _replaceMotion.Reset();
            _summaryMotion?.Kill();
            _dialogMotion.Reset();
            _opening = null;
        }

        private void HideModal()
        {
            StopDialogMotion();
            if (_opening != null && !_lootPanel.gameObject.activeSelf)
            {
                // 从藏品详情回到原开箱面板，保留已揭晓物品、倒计时和回执。
                _modal.Find("m_DetailRoot").gameObject.SetActive(false);
                _lootPanel.gameObject.SetActive(true);
                _dialogMotion.Open(_modal, _lootPanel);
                return;
            }

            _dialogMotion.Close();
        }

        private void BeginDialog()
        {
            StopPageMotion();
            StopDialogMotion();
            HideTips();
            _replaceMotion.Reset();
            _modal.gameObject.SetActive(true);
            HideChildren(_modal);
            _curtain.gameObject.SetActive(true);
        }

        private RectTransform Dialog(string name, string heading, float height, bool close = true)
        {
            BeginDialog();
            var p = Node(_modal, name + "Root", 450, 823, 790, height);
            p.SetAsLastSibling();
            HideChildren(p);
            DrawPanel(p, heading, height);
            if (close)
            {
                var btn = Pic(p, "CloseRoot", "clay-close", 713, 65, 80, 80);
                Bind(btn.rectTransform, HideModal);
            }

            Resize();
            _dialogMotion.Open(_modal, p);
            return p;
        }

        private void Detail(Collectible item)
        {
            var relic = Relic.Find(item.Id);
            if (relic != null)
            {
                RelicDetail(item, relic);
                return;
            }
            int count = Bag.Count(item.Id), level = Bag.Level(item.Id, Rules);
            var p = Dialog("Detail", L(K.recycle_detail), level > 0 ? 1180 : 1040);
            p.Find("m_Title").GetComponent<TMP_Text>().font = _localeFont;
            var quality = item.Quality;
            var hero = Pic(p, "Showcase", "detail-base", 395, 261, 700, 321, false, Tints[quality]).rectTransform;
            Pic(hero, "Glow", "detail-rays", 350, 160, 320, 320, false, "FFF4B7EF");
            for (int side = 0; side < 2; side++)
            {
                var leaves = Pic(hero, "Branch" + side, "detail-branch", side == 0 ? 92 : 608, 237, 125, 125, false, Inks[quality] + "65");
                leaves.rectTransform.localScale = new Vector3(side == 0 ? 1 : -1, 1, 1);
            }

            Pic(hero, "Leaf", "detail-leaf", 91, 68, 139, 99, false, Inks[quality]);
            Local(hero, "Quality", L(filters[quality + 1]), 91, 68, 99, 31, "FFF8DE");
            Local(p, "Name", ItemTitle(item), 395, 464, 690, 54);
            Pic(p, "ValuePlate", "detail-base", 395, 526, 390, 59, true, "FFE0B780");
            Pic(p, "Coin", "clay-coin", 241, 525, 49, 49);
            Local(p, "Price", Format(K.recycle_price, item.Price.ToString("N0")), 419, 526, 304, 34);
            Local(p, "Level", level == 0 ? L(K.recycle_missing) : level == 3 ? L(K.recycle_full) : Format(K.recycle_level, level), 174, 606, 220, 35);
            Stars(p, 395, 606, level);
            int target = Rules.Thresholds[Math.Min(level, 2)];
            Local(p, "Count", Format(K.recycle_units, count + " / " + target), 616, 606, 220, 35);
            Progress(p, 73, 662, 644, Mathf.Clamp01(count / (float)target));
            var previews = new RectTransform[3];
            var borders = new RectTransform[3];
            void SelectStage(int index)
            {
                for (int i = 0; i < 3; i++)
                {
                    previews[i].gameObject.SetActive(i == index);
                    borders[i].gameObject.SetActive(i == index);
                }
                PresentPreview(previews[index]);
            }

            for (int i = 0; i < 3; i++)
            {
                int index = i, stage = i + 1, x = 178 + 217 * i;
                previews[i] = Node(hero, "Preview" + stage + "Root", 350, 160, 466, 281);
                DetailPieces(previews[i], item, stage);
                var card = Pic(p, "Stage" + stage + "Root", "collection-frame", x, 812, 205, 202, true, stage == level ? Tints[quality] : "F6DEB9").rectTransform;
                borders[i] = Pic(card, "Selected", "tips-selected", 102, 101, 209, 206, true).rectTransform;
                var thumb = Node(card, "ThumbRoot", 102, 80, 174, 127);
                DetailPieces(thumb, item, stage);
                Local(card, "Cost", Format(K.recycle_units, Rules.Thresholds[i]), 102, 167, 184, 32);
                Pic(card, "Check", "daily-tick", 184, 20, 45, 45).gameObject.SetActive(stage == level);
                Bind(card, () => SelectStage(index));
            }

            SelectStage(Math.Max(0, level - 1));
            Local(p, "Source", L(item.Exclusive ? K.recycle_exclusive : K.recycle_source), 395, 969, 680, 33);
            if (level == 0)
                return;
            var locate = Pic(p, "LocateRoot", "collection-action", 395, 1080, 386, 134).rectTransform;
            Pic(locate, "House", "nav-cottage", 81, 61, 90, 86);
            Local(locate, "Label", L(K.recycle_placement), 238, 62, 222, 40);
            Bind(locate, () => ShowPlacement(item, level));
        }

        private void RelicDetail(Collectible item, Relic relic)
        {
            bool cn = RelicChinese;
            string title = relic.Unique ? (cn ? "传世国宝" : "Unique relic") : (cn ? "珍稀文物" : "Rare relic");
            var p = Dialog("Detail", title, 980);
            p.Find("m_Title").GetComponent<TMP_Text>().font = _localeFont;
            var hero = Pic(p, "RelicShowcase", "detail-base", 395, 276, 700, 335, false, Tints[item.Quality]).rectTransform;
            Pic(hero, "Glow", "detail-rays", 350, 165, 320, 320, false, "FFF4B7EF");
            Pic(hero, "Icon", "col-" + item.Key, 350, 164, 312, 300);
            RelicMark(hero, 650);
            Local(p, "Name", ItemTitle(item), 395, 477, 690, 44, Inks[item.Quality]);
            Local(p, "RelicPrice", Format(K.recycle_price, item.Price.ToString("N0")), 395, 543, 620, 32);
            Pic(p, "BonusPlate", "clay-stat", 395, 644, 668, 117, true, "FFE2A8");
            Local(p, "Benefit", RelicEffect(relic), 395, 620, 640, 36);
            Local(p, "Active", RelicState(item.Id), 395, 668, 640, 29, Bag.Count(item.Id) > 0 ? "267452" : Brown);
            string rule = relic.Unique
                ? (cn ? "仅可获得一次，收藏后移出掉落池" : "Unique. Removed from drops when collected.")
                : (cn ? "重复获得转为金币，加成不叠加" : "Duplicates convert to coins. Bonus applies once.");
            Local(p, "RelicRule", rule, 395, 760, 692, cn ? 32 : 26);
            string source = string.Join(" / ", _tables.TbBox.DataList.Where(b => relic.Boxes.Contains(b.Id.ToString()))
                .Select(b => L(boxLabels[b.Id - 1])));
            Local(p, "RelicSource", source, 395, 854, 690, cn ? 32 : 25);
        }

        private void DetailPieces(RectTransform parent, Collectible item, int stage)
        {
            HideChildren(parent);
            var rows = _tables.TbDisplay.DataList.Where(r => r.CollectibleId == item.Id && r.Level == stage).OrderByDescending(r => r.Primary).ToArray();
            var size = parent.sizeDelta;
            for (int i = 0; i < rows.Length; i++)
            {
                bool main = i == 0;
                float x = main ? .5f : i == 1 ? .17f : .83f;
                bool pair = rows.Length == 4 && i >= 2;
                float y = main ? .5f : pair ? (i == 2 ? .26f : .74f) : .56f;
                float w = rows.Length == 1 ? 1 : main ? .47f : .25f;
                var slot = Node(parent, "Art" + i + "Root", size.x * x, size.y * y, size.x * w, size.y * (main ? 1 : pair ? .42f : .55f));
                _scene.ShowPiece(slot, rows[i], true);
            }
        }

        private void ShowPlacement(Collectible item, int level)
        {
            StopDialogMotion();
            _dialogMotion.Reset();
            Switch(0);
            foreach (var row in _tables.TbDisplay.DataList.Where(r => r.CollectibleId == item.Id && r.Level == level))
            {
                var group = _decor.Find("m_Display" + row.Id + "Root") as RectTransform;
                if (!group)
                    continue;
                var halo = Pic(group, "Highlight", "detail-rays", row.W * .5f, row.H * .5f, row.W * 2, row.H * 2, false, "FFF182").rectTransform;
                halo.SetAsFirstSibling();
                halo.DOKill();
                halo.localScale = Vector3.one;
                halo.DOScale(1.38f, .36f).SetLoops(6, LoopType.Yoyo).SetUpdate(true).SetLink(halo.gameObject).OnComplete(() => halo.gameObject.SetActive(false));
            }

            if (_opening == null)
                return;
            // 开箱中暂时展示主页，点击任意处或稍候返回原箱，收下前不清除回执。
            var cover = Node(_panel, "PlacementCover", 450, 800, 4000, 6000);
            CenterCard(cover);
            cover.SetAsLastSibling();
            void ReturnToBox()
            {
                cover.DOKill();
                cover.gameObject.SetActive(false);
                Switch(2);
                HideModal();
            }

            Bind(cover, ReturnToBox, false);
            DOVirtual.DelayedCall(2.3f, ReturnToBox).SetTarget(cover).SetLink(cover.gameObject);
        }

        private void OpenOrders()
        {
            if (Bag.HasRewards)
            {
                ShowPending();
                return;
            }

            if (Bag.activeOrder > 0)
            {
                ResumeGame?.Invoke();
                return;
            }

            ShowOrders();
        }

        private RectTransform _ordersCard;
        private int _newOrderId;
        private static readonly string[] tierColors =
        {
            "75BC31",
            "3985E8",
            "9C4DCE",
            "E6483C"
        };
        private static readonly string[] orderLevels =
        {
            K.summary_easy,
            K.summary_hard,
            K.summary_expert,
            K.summary_extreme
        };
        public void ShowOrders()
        {
            if (Bag.HasRewards)
            {
                ShowPending();
                return;
            }

            bool reset = Daily.ResetIfNeeded(DateTime.Now);
            bool changed = Bag.EnsureOffers(_tables);
            // 只在首次打开时消费未读状态，本次弹窗内重绘仍保留角标。
            _newOrderId = Bag.unseenOrderId;
            Bag.unseenOrderId = 0;
            if (changed || reset || _newOrderId != 0)
                Save?.Invoke();
            BeginDialog();
            _ordersCard.SetAsLastSibling();
            _ordersCard.gameObject.SetActive(true);
            Resize();
            DrawOrders();
            _dialogMotion.Open(_modal, _ordersCard);
            PresentOrders(false);
            int index = Array.IndexOf(Bag.orderOffers, _newOrderId);
            if (index >= 0 && index < _orderRows.Length)
                _orderRows[index].Highlight();
        }

        private readonly OrderItemWidget[] _orderRows = new OrderItemWidget[CollectionData.OfferCount];
        private RectTransform _replaceOverlay;
        private int _replaceId;
        private XYButton _accept;
        private TMP_Text _ordersTitle, _acceptLabel, _acceptCost, _refreshLabel, _refreshCount;
        private GameObject _refreshArrows, _refreshVideo;

        private RectTransform _helpOverlay;
        private void BindOrders()
        {
            _replaceOverlay = FindChildComponent<RectTransform>(_modal, "m_ReplaceOrderRoot");
            _replaceCard = FindChildComponent<RectTransform>(_replaceOverlay, "m_CardRoot");
            CreateWidget<XYButton>(_replaceCard, "m_Close").OnAddListener(() => _replaceMotion.Close());
            CreateWidget<XYButton>(_replaceCard, "m_ResumeRoot").OnAddListener(() =>
            {
                _replaceMotion.Reset();
                _dialogMotion.Close(() => ResumeGame?.Invoke());
            });
            CreateWidget<XYButton>(_replaceCard, "m_ReplaceRoot").OnAddListener(() =>
            {
                int order = _replaceId;
                _replaceMotion.Reset();
                if (HasOrderEnergy())
                    _dialogMotion.Close(() => StartOrder?.Invoke(order));
            });
            _ordersCard = FindChildComponent<RectTransform>(_modal, "m_OrdersRoot");
            _helpOverlay = FindChildComponent<RectTransform>(_ordersCard, "m_HelpOverlayRoot");
            CreateWidget<XYButton>(_ordersCard, "m_Close").OnAddListener(() =>
            {
                if (!_watching)
                    HideModal();
            });
            _accept = CreateWidget<XYButton>(_ordersCard, "m_AcceptRoot");
            _accept.OnAddListener(AcceptOrder);
            var refresh = CreateWidget<XYButton>(_ordersCard, "m_RefreshRoot");
            refresh.OnAddListener(RefreshOffers);
            _ordersTitle = FindChildComponent<TMP_Text>(_ordersCard, "m_Title");
            _acceptLabel = FindChildComponent<TMP_Text>(_accept.transform, "m_Label");
            _acceptCost = FindChildComponent<TMP_Text>(_accept.transform, "m_Cost");
            _refreshLabel = FindChildComponent<TMP_Text>(refresh.transform, "m_Label");
            _refreshCount = FindChildComponent<TMP_Text>(refresh.transform, "m_Count");
            _refreshArrows = FindChild(refresh.transform, "m_Arrows").gameObject;
            _refreshVideo = FindChild(refresh.transform, "m_Video").gameObject;
            CreateWidget<XYButton>(_helpOverlay.gameObject, false).OnAddListener(() => _helpOverlay.gameObject.SetActive(false));
            for (int i = 0; i < _orderRows.Length; i++)
            {
                int index = i;
                var row = _orderRows[i] = CreateWidget<OrderItemWidget>(_ordersCard, "m_Row" + i + "Root");
                row.Selected = SelectOrder;
                row.Help = order => ShowOrderOdds(index, order);
            }
        }

        private void SelectOrder(Order order)
        {
            if (_watching)
                return;
            _dialogIntro.Stop();
            int index = Array.IndexOf(Bag.orderOffers, order.Id);
            if (index < 0) return;
            _selected = order.Id;
            for (int i = 0; i < _orderRows.Length; i++)
                _orderRows[i].SetSelected(i == index, true);
        }

        bool OrdersVisible => _ordersCard && _ordersCard.gameObject.activeInHierarchy && _dialogMotion.Visible;

        private bool _refreshAnimated;

        private void DrawOrders()
        {
            var ids = Bag.orderOffers;
            int selectedIndex = Array.IndexOf(ids, _selected);
            if (selectedIndex < 0 && ids.Length > 0) selectedIndex = 0;
            _selected = selectedIndex >= 0 ? ids[selectedIndex] : 0;
            _helpOverlay.gameObject.SetActive(false);
            _ordersTitle.text = L(K.orders_choose);
            for (int i = 0; i < CollectionData.OfferCount; i++)
            {
                var row = _orderRows[i];
                row.Visible = i < ids.Length;
                if (!row.Visible)
                    continue;
                var order = _tables.TbOrder.Get(ids[i]);
                row.Render(order, i == selectedIndex, order.Id == _newOrderId, orderLevels[order.Tier - 1], ColorOf(tierColors[order.Tier - 1]));
            }

            _accept.Interactable = _selected > 0;
            _acceptLabel.text = L(K.orders_accept);
            _acceptCost.text = "-" + Rules.Cost;
            int left = Rules.FreeRefreshes - Daily.orderRefreshes;
            bool free = left > 0;
            _refreshArrows.SetActive(free);
            _refreshVideo.SetActive(!free);
            var label = _refreshLabel;
            label.text = L(free ? K.orders_free : K.orders_ad);
            label.rectTransform.anchoredPosition = new Vector2(37, free ? -42 : -63);
            var count = _refreshCount;
            count.gameObject.SetActive(free);
            count.text = left + "/" + Rules.FreeRefreshes;
            if (_refreshAnimated)
            {
                _refreshAnimated = false;
                PresentOrders(true);
            }
        }

        private void ShowOrderOdds(int index, Order order)
        {
            if (_watching)
                return;
            _dialogIntro.Stop();
            var overlay = _helpOverlay;
            var bubble = (RectTransform)overlay.Find("m_BubbleRoot");
            var tail = (RectTransform)bubble.Find("m_Tail");
            bool below = index < 2;
            var help = _ordersCard.Find("m_Row" + index + "Root/m_HelpRoot/m_Disc");
            var point = overlay.InverseTransformPoint(help.position);
            float x = Mathf.Min(point.x - 256, _ordersCard.rect.width / 2 - bubble.rect.width / 2 - 10);
            bubble.anchoredPosition = new Vector2(x, point.y - overlay.GetComponent<RectTransform>().rect.yMax + (below ? -305 : 250));
            tail.localScale = new Vector3(1, below ? 1 : -1, 1);
            tail.anchoredPosition = new Vector2(point.x - x, below ? 15 : -bubble.rect.height - 15);
            SummaryText(bubble, "Title").text = Format(K.orders_rates, L(order.TitleKey));
            SummaryText(bubble, "Note").text = L(K.orders_note);
            int[] rates =
            {
                order.Parcel,
                order.Safe,
                order.LargeSafe
            };
            for (int i = 0; i < rates.Length; i++)
            {
                var slot = bubble.Find("m_Box" + i + "Root");
                SummaryText(slot, "Name").text = L(adBoxes[i]);
                SummaryText(slot, "Rate").text = (Bag.BoxChance(i + 1, rates[i]) / 1000m).ToString("0.###") + "%";
            }

            overlay.gameObject.SetActive(true);
        }

        private void ApplyRefreshedOffers(int[] next)
        {
            _newOrderId = 0;
            Bag.orderOffers = next;
            _refreshAnimated = true;
        }

        private void RefreshOffers()
        {
            if (_watching || !OrdersVisible || _replaceMotion.Visible)
                return;
            Daily.ResetIfNeeded(DateTime.Now);
            var previous = Bag.orderOffers;
            var next = Bag.RollRefresh(_tables);
            if (next == null)
            {
                Notify(L(K.orders_unavailable));
                return;
            }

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
            WatchOffer(Offer("order_refresh"), () => OrdersVisible && Bag.orderOffers == previous && Bag.activeOrder == activeOrder, () => ApplyRefreshedOffers(next), DrawOrders).Forget();
        }

        private readonly PopupMotion _replaceMotion = new PopupMotion();
        private RectTransform _replaceCard;
        private bool HasOrderEnergy()
        {
            EnergySystem.Sync();
            if (PropDefine.Energy >= Rules.Cost)
                return true;
            // 关闭体力窗后仍保留选单及其高亮，不自动接单。
            Energy?.Invoke();
            return false;
        }

        private void AcceptOrder()
        {
            if (_watching || !OrdersVisible || !Bag.orderOffers.Contains(_selected) || _replaceMotion.Visible || !HasOrderEnergy())
                return;
            int order = _selected;
            var board = Bag.activeOrder > 0 ? Bag.board : null;
            var stacks = board?.PickedBoxIds().Where(id => id <= adBoxes.Length).GroupBy(id => id).OrderBy(g => g.Key).ToArray();
            if (stacks == null || stacks.Length == 0)
            {
                _dialogMotion.Close(() => StartOrder?.Invoke(order));
                return;
            }

            // 保留原选单，遮罩拦截点击。包括同档重开在内，确认前不改动旧局。
            _replaceId = order;
            var overlay = _replaceOverlay;
            overlay.SetAsLastSibling();
            for (int i = 1; i <= adBoxes.Length; i++)
                _replaceCard.Find("m_Box" + i + "Root").gameObject.SetActive(false);
            for (int i = 0; i < stacks.Length; i++)
            {
                var slot = (RectTransform)_replaceCard.Find("m_Box" + stacks[i].Key + "Root");
                slot.gameObject.SetActive(true);
                slot.anchoredPosition = new Vector2(230 * (i - (stacks.Length - 1) * .5f), slot.anchoredPosition.y);
                slot.Find("m_Count").GetComponent<TMP_Text>().text = "×" + stacks[i].Count();
            }

            RefreshReplaceText();
            _replaceMotion.Open(overlay, _replaceCard);
        }

        private void RefreshReplaceText()
        {
            void Label(string path, string text) => _replaceCard.Find(path).GetComponent<TMP_Text>().text = text;
            Label("m_Title", L(K.order_replace_title));
            Label("m_Picked", L(K.order_picked));
            Label("m_Warning", L(K.order_loss));
            Label("m_ResumeRoot/m_Label", L(K.order_resume));
            Label("m_ResumeRoot/m_Free", L(K.order_no_cost));
            Label("m_ReplaceRoot/m_Label", L(K.order_replace));
            Label("m_ReplaceRoot/m_Cost", "-" + Rules.Cost);
        }

        private bool _summaryOverlay;
        public void SetSummaryOverlay(bool visible)
        {
            if (visible)
                Switch(0);
            _summaryOverlay = visible;
            _root.GetComponent<UnityEngine.UI.Image>().enabled = !visible;
            _home.gameObject.SetActive(!visible && _active == 0);
            _headerRoot.gameObject.SetActive(!visible);
            _nav.gameObject.SetActive(!visible);
            if (visible)
                _toast.gameObject.SetActive(false);
        }

        enum Destination
        {
            Home,
            Warehouse,
            Orders
        }

        private void FinishSummary(Destination destination)
        {
            if (!Bag.pendingSummary || _watching)
                return;
            StopDialogMotion();
            _summaryMotion?.Kill();
            Bag.pendingSummary = false;
            Bag.lastBoxCount = 0;
            if (Bag.bonusCoins > 0)
                GameFeedback.Coins();
            Save?.Invoke();
            if (_summaryOverlay)
            {
                GameManager.Instance.EndRound();
                SetSummaryOverlay(false);
            }

            Switch(destination == Destination.Warehouse ? 2 : 0);
            if (destination == Destination.Orders)
            {
                _selected = Bag.lastOrder;
                ShowOrders();
            }
            else
                HideModal();
        }

        public void ShowPending()
        {
            CloseOverlays();
            if (Bag.HasReceipt)
            {
                Switch(2);
                ShowContents(Bag.receipt);
                return;
            }

            if (!Bag.pendingSummary)
                return;
            BeginDialog();
            var card = _summaryCard;
            card.SetAsLastSibling();
            card.gameObject.SetActive(true);
            Resize();
            DrawSummary(card, true);
            _dialogMotion.Open(_modal, card);
            PresentSummary(card);
        }

        private Sequence _summaryMotion;
        private RectTransform _summaryCard, _offer;
        private XYButton _backHome;
        private TMP_Text _homeLabel, _confirmLabel, _nextLabel;
        private Destination _confirmDestination;

        private void BindSummary()
        {
            _summaryCard = FindChildComponent<RectTransform>(_modal, "m_SummaryRoot");
            _offer = FindChildComponent<RectTransform>(_summaryCard, "m_OfferRoot");
            _backHome = CreateWidget<XYButton>(_summaryCard, "m_HomeRoot");
            _backHome.OnAddListener(() => FinishSummary(Destination.Home));
            var confirm = CreateWidget<XYButton>(_summaryCard, "m_ConfirmRoot");
            confirm.OnAddListener(() => FinishSummary(_confirmDestination));
            var next = CreateWidget<XYButton>(_summaryCard, "m_NextOrderRoot");
            next.OnAddListener(() => FinishSummary(Destination.Orders));
            _homeLabel = FindChildComponent<TMP_Text>(_backHome.transform, "m_Label");
            _confirmLabel = FindChildComponent<TMP_Text>(confirm.transform, "m_Label");
            _nextLabel = FindChildComponent<TMP_Text>(next.transform, "m_Label");
            CreateWidget<XYButton>(_offer, "m_VideoRoot").OnAddListener(ClaimOrderOffer);
        }

        private static TMP_Text SummaryText(Transform parent, string name) => parent.Find("m_" + name).GetComponent<TMP_Text>();
        private void RefreshSummary()
        {
            if (!Bag.pendingSummary || !_modal || !_modal.gameObject.activeInHierarchy)
                return;
            var card = _summaryCard;
            if (card.gameObject.activeSelf)
                DrawSummary(card, false);
        }

        private void DrawSummary(RectTransform card, bool animate)
        {
            _summaryMotion?.Kill();
            if (animate)
                _summaryMotion = DOTween.Sequence().SetUpdate(true).SetLink(card.gameObject).OnKill(() => _summaryMotion = null);
            var finished = _tables.TbOrder.GetOrDefault(Bag.lastOrder);
            int tier = (finished?.Tier ?? 1) - 1;
            SummaryText(card, "Title").text = L(K.ad_summary);
            SummaryText(card, "Order").text = finished == null ? Format(K.ad_wins, Bag.wins) : L(finished.TitleKey) + " / <color=#" + Inks[tier == 3 ? 4 : tier] + ">" + L(orderLevels[tier]) + "</color>";
            int n = Mathf.Clamp(Bag.lastBoxCount, 0, Bag.boxes.Count);
            DrawSummaryLoot(card, n);
            DrawSummaryProgress(card, n);
            DrawOrderOffer(_offer);
            _backHome.Visible = n > 0;
            _confirmDestination = n > 0 ? Destination.Warehouse : Destination.Home;
            _homeLabel.text = L(K.back_home_btn);
            _confirmLabel.text = L(n > 0 ? K.ad_to_stock : K.back_home_btn);
            _nextLabel.text = L(K.ad_next);
        }

        private void DrawSummaryLoot(RectTransform card, int n)
        {
            // 只统计本单追加到仓库末尾的箱子，包括里程碑和已领取的广告奖励。
            var stacks = Bag.boxes.Skip(Bag.boxes.Count - n).GroupBy(id => id).OrderBy(g => g.Key).ToArray();
            int total = stacks.Length + (Bag.bonusCoins > 0 ? 1 : 0);
            SummaryText(card, "Heading").text = L(total > 0 ? K.summary_loot : K.summary_all);
            var empty = card.Find("m_EmptyRoot");
            empty.gameObject.SetActive(total == 0);
            SummaryText(empty, "Label").text = L(K.ad_no_box);
            var rewards = card.Find("m_RewardsRoot");
            rewards.gameObject.SetActive(total > 0);
            var spark = (RectTransform)rewards.Find("m_SparkRoot");
            spark.gameObject.SetActive(false);
            for (int i = 0; i < 4; i++)
            {
                var slot = (RectTransform)rewards.Find("m_Item" + i + "Root");
                slot.gameObject.SetActive(i < total);
                if (i >= total)
                    continue;
                float x = (i - (total - 1) * .5f) * (total == 4 ? 178 : 225);
                slot.anchoredPosition = new Vector2(x, slot.anchoredPosition.y);
                int id = i < stacks.Length ? stacks[i].Key : 0;
                var icon = slot.Find("m_Icon").GetComponent<UnityEngine.UI.Image>();
                icon.sprite = art[id == 0 ? "clay-coin" : BoxIcon(id)];
                icon.rectTransform.sizeDelta = Vector2.one * (total == 4 ? 140 : 164);
                var label = SummaryText(slot, "Label");
                label.rectTransform.sizeDelta = new Vector2(total == 4 ? 170 : 212, label.rectTransform.sizeDelta.y);
                if (id > 0)
                    label.text = L(adBoxes[id - 1]) + " ×" + stacks[i].Count();
                else
                {
                    int amount = Bag.bonusCoins * (Bag.bonusCoinsClaimed ? 1 + Offer("order_coins").Amount : 1);
                    label.text = Format(K.summary_gold, amount);
                    if (_summaryMotion != null && amount > 0)
                    {
                        int displayed = 0;
                        label.text = Format(K.summary_gold, 0);
                        _summaryMotion.Insert(.17f + .065f * i, DOTween.To(() => displayed, value =>
                        {
                            if (value == displayed) return;
                            displayed = value;
                            label.text = Format(K.summary_gold, value);
                        }, amount, .38f).SetEase(Ease.OutQuad));
                    }
                }

                if (id == 3)
                {
                    spark.gameObject.SetActive(true);
                    spark.anchoredPosition = new Vector2(x + 70, spark.anchoredPosition.y);
                }

                slot.localScale = Vector3.one;
                _summaryMotion?.Insert(.12f + .065f * i, slot.DOScale(1, .25f).From(.75f).SetEase(Ease.OutBack));
            }
        }

        private static string GoalNumber(int value) => "<color=#CF510D>" + value + "</color>";
        private string MilestonePrize(Milestone step, bool highlight = false)
        {
            if (step.Coins <= 0) return L(adBoxes[step.Box - 1]);
            int coins = Bag.OrderCoins(step.Coins);
            return Format(K.summary_gold, highlight ? GoalNumber(coins) : coins.ToString());
        }
        private void DrawSummaryProgress(RectTransform card, int n)
        {
            // 本单属于刚完成的这一段，最后一单保留满格，下单再切换目标。
            int cycle = Rules.Cycle;
            int position = (Bag.wins - 1) % cycle + 1;
            var stored = card.Find("m_StoredRoot");
            stored.gameObject.SetActive(n > 0);
            SummaryText(stored, "Label").text = L(K.ad_stored);
            var stage = SummaryText(card, "Stage");
            stage.gameObject.SetActive(!stored.gameObject.activeSelf);
            stage.text = Format(K.ad_wins, Bag.wins);
            int start = 0;
            Milestone next = null;
            foreach (var step in _tables.TbMilestone.DataList)
            {
                if (step.Id < position)
                    start = Math.Max(start, step.Id);
                else if (step.Id <= cycle && (next == null || step.Id < next.Id))
                    next = step;
            }

            var track = card.Find("m_TrackRoot");
            track.gameObject.SetActive(next != null);
            var goal = SummaryText(card, "Goal");
            if (next == null)
            {
                goal.text = Format(K.ad_wins, Bag.wins);
                return;
            }

            int done = position - start, span = next.Id - start;
            bool complete = done == span;
            goal.text = complete ? Format(K.summary_bonus, Bag.wins, MilestonePrize(next, true)) : Format(K.summary_next, GoalNumber(next.Id - position), MilestonePrize(next, true));
            var prize = track.Find("m_Prize");
            prize.localScale = Vector3.one;
            prize.GetComponent<UnityEngine.UI.Image>().sprite = art[next.Coins > 0 ? "clay-coin" : BoxIcon(next.Box)];
            var count = SummaryText(track, "Count");
            var fill = (RectTransform)track.Find("m_Fill");
            bool animate = _summaryMotion != null && !Bag.bonusCoinsClaimed;
            int initial = animate ? done - 1 : done;
            count.text = initial + " / " + span;
            fill.sizeDelta = new Vector2(548f * initial / span, fill.sizeDelta.y);
            if (!animate)
                return;
            string previous = count.text, current = done + " / " + span;
            _summaryMotion.Insert(.2f, DOTween.To(() => (float)initial, value =>
            {
                fill.sizeDelta = new Vector2(548f * value / span, fill.sizeDelta.y);
                count.text = value >= done ? current : previous;
            }, done, .38f).SetEase(Ease.InOutSine));
            if (complete)
            {
                _summaryMotion.Append(prize.DOScale(1.28f, .15f).SetEase(Ease.OutQuad));
                _summaryMotion.Append(prize.DOScale(1f, .22f).SetEase(Ease.OutBack));
            }
        }

        private void ShowContents(BoxReceipt result, bool appended = false)
        {
            _opening = result;
            _revealIntro.Stop();
            _revealed = 0;
            var p = _lootPanel = Dialog("Loot", L(K.ad_loot), 1400, false);
            Bind(p, HideTips, false);
            int count = result.ids.Length;
            _searchStatus = Text(p, "Subtitle", "", 395, 130, 610, 38);
            int columns = _tables.TbBox.Get(result.type).Maximum;
            bool mystery = CanDrawExtra();
            var layout = new RectInt[count + (mystery ? 1 : 0)];
            // 最多六件 3×3 物品，六列九行可以容纳两列大件。
            if (!PackLoot(columns, layout))
            {
                columns = 6;
                for (int i = 0; i < layout.Length; i++)
                {
                    Vector2Int size = i == count ? new Vector2Int(2, 2) : LootSize(_tables.TbCollectible.Get(result.ids[i]).Key);
                    layout[i] = new RectInt(i % 2 * 3, i / 2 * 3, size.x, size.y);
                }
            }

            const int rows = 9;
            const float cell = 108f;
            var grid = Node(p, "GridRoot", 395, 664, columns * cell, rows * cell);
            HideChildren(grid);
            _dialogIntro.Pop(grid, .88f, .08f);
            _dialogIntro.Play();
            for (int y = 0; y < rows; y++)
                for (int x = 0; x < columns; x++)
                {
                    Pic(grid, "Cell" + (y * columns + x), "clay-cell", (x + .5f) * cell, (y + .5f) * cell, cell - 3, cell - 3, true);
                }

            for (int i = 0; i < count; i++)
            {
                RectInt area = layout[i];
                var slot = Node(grid, "Drop" + i + "Root", area.center.x * cell, area.center.y * cell, area.width * cell - 3, area.height * cell - 3);
                _lootSlots[i] = slot;
                // 复用槽位时先清除上一箱的点击事件，未知物品不能提前查看。
                Bind(slot, HideTips);
                slot.SetAsLastSibling();
                slot.localScale = Vector3.one;
                HideChildren(slot);
                Vector2 size = slot.sizeDelta;
                Pic(slot, "Frame", "collection-frame", size.x / 2, size.y / 2, size.x, size.y, true, "A69D94");
                Text(slot, "Unknown", "?", size.x / 2, size.y / 2, size.x, 76, "FFF1D6");
            }

            if (mystery)
            {
                var area = layout[count];
                var tile = Pic(grid, "Mystery", "collection-frame", area.center.x * cell, area.center.y * cell, area.width * cell - 3, area.height * cell - 3, true, "FFDC86").rectTransform;
                tile.SetAsLastSibling();
                Pic(tile, "Light", "detail-rays", 106, 106, 208, 208);
                Text(tile, "Question", "?", 106, 106, 165, 119, "D77B12");
                tile.gameObject.SetActive(false);
            }

            _continueButton = Btn(p, "Continue", L(K.ad_all), 395, 1305, 433, 120, () =>
            {
                if (_opening == null || _watching)
                    return;
                HideTips();
                if (_revealed < count)
                {
                    // 跳过只反馈本次未揭晓的最高品质，不逐件重启搜寻。
                    int highest = 0;
                    while (_revealed < count)
                        highest = Math.Max(highest, RevealItem(true));
                    GameFeedback.Reveal(highest);
                    return;
                }

                var completed = _opening;
                _opening = null;
                Bag.receipt = null;
                Save?.Invoke();
                RefreshHome();
                _dialogMotion.Close(() => Deliver(completed));
            });
            // 与格子共用网格顶部锚点，搜寻过程中只移动镜头，不跟随格子隐藏或缩放。
            _searchLens = Node(grid, "SearchRoot", 0, 0, 72, 72);
            _searchLens.SetAsLastSibling();
            Component<LootSearchIcon>(_searchLens).raycastTarget = false;
            var outline = Component<UnityEngine.UI.Outline>(_searchLens);
            outline.effectColor = new Color32(72, 43, 26, 235);
            outline.effectDistance = new Vector2(2, -2);
            if (appended)
                while (_revealed < count - 1)
                    RevealItem(true);
            BeginSearch();
        }

        // 物品外形决定占格，品质只影响底色和搜寻时间。
        private static Vector2Int LootSize(string key) => key switch
        {
            "key" or "bell" or "watch" or "ruby" => Vector2Int.one,
            "tv" or "gramophone" or "temple" => new Vector2Int(3, 3),
            "vase" or "guitar" or "scope" or "chime" or "lamp" => new Vector2Int(2, 3),
            "bike" or "trumpet" or "plane" or "carp" => new Vector2Int(3, 2),
            _ => new Vector2Int(2, 2)
        };
        private bool PackLoot(int columns, RectInt[] layout)
        {
            // 按存档顺序从左上向右下寻找空位，重播时无需重新抽奖。
            int cursor = 0;
            for (int i = 0; i < layout.Length; i++)
            {
                Vector2Int size = i == _opening.ids.Length ? new Vector2Int(2, 2) : LootSize(_tables.TbCollectible.Get(_opening.ids[i]).Key);
                bool placed = false;
                while (cursor < columns * 9)
                {
                    var area = new RectInt(cursor % columns, cursor / columns, size.x, size.y);
                    cursor++;
                    if (area.xMax > columns || area.yMax > 9)
                        continue;
                    bool occupied = false;
                    for (int j = 0; j < i; j++)
                        if (area.Overlaps(layout[j]))
                        {
                            occupied = true;
                            break;
                        }

                    if (occupied)
                        continue;
                    layout[i] = area;
                    placed = true;
                    break;
                }

                if (!placed)
                    return false;
            }

            return true;
        }

        private void BeginSearch()
        {
            var slot = _lootSlots[_revealed];
            slot.Find("m_Unknown").gameObject.SetActive(false);
            slot.Find("m_Frame").GetComponent<UnityEngine.UI.Image>().color = ColorOf("696563");
            _searchStatus.text = Format(K.ad_looking, _revealed + 1, _opening.ids.Length);
            _searchDuration = _searchSeconds[_tables.TbCollectible.Get(_opening.ids[_revealed]).Quality];
            _revealTime = _searchDuration;
            _nextRustle = .16f;
            _searchCenter = slot.anchoredPosition;
            _searchLens.anchoredPosition = _searchCenter + Vector2.right * 15f;
        }

        private float _nextRustle;
        private readonly UIAnimation _revealIntro = new();
        private void TickReveal()
        {
            if (_opening == null || !_lootPanel.gameObject.activeSelf || _dialogMotion.Entering)
                return;

            if (_revealed == _opening.ids.Length)
                return;
            _revealTime -= Time.unscaledDeltaTime;
            // 只移动中心点，镜柄始终朝右下方。
            float angle = (_searchDuration - _revealTime) * 2f * Mathf.PI / .85f;
            _searchLens.anchoredPosition = _searchCenter + new Vector2(Mathf.Cos(angle), -Mathf.Sin(angle)) * 15f;
            if (_revealTime <= 0)
            {
                int quality = RevealItem(false);
                GameFeedback.Reveal(quality);
                return;
            }

            // 跟随放大镜计时，无循环音源；最后留一点安静时间给揭晓声。
            if (_searchDuration - _revealTime >= _nextRustle && _revealTime > .15f)
            {
                GameFeedback.Search();
                _nextRustle += .48f;
            }
        }

        private int RevealItem(bool skip)
        {
            _revealIntro.Stop();
            var item = _tables.TbCollectible.Get(_opening.ids[_revealed]);
            var slot = _lootSlots[_revealed++];
            Vector2 size = slot.sizeDelta;
            slot.Find("m_Unknown").gameObject.SetActive(false);
            Bind(slot, () => ShowCollectibleTip(slot, item));
            slot.Find("m_Frame").GetComponent<UnityEngine.UI.Image>().color = ColorOf(Tints[item.Quality]);
            var icon = Pic(slot, "Icon", "col-" + item.Key, size.x / 2, size.y / 2, size.x * .82f, size.y * .82f);
            if (Relic.Find(item.Id) != null) RelicMark(slot, size.x);
            if (!skip)
            {
                _revealIntro.Pop(icon.rectTransform, .42f, 0, .22f);
                _revealIntro.Play();
            }
            if (_revealed < _opening.ids.Length)
            {
                if (!skip)
                    BeginSearch();
            }
            else
            {
                _searchLens.gameObject.SetActive(false);
                _searchStatus.text = Format(K.ad_found, _revealed);
                DrawLootActions();
            }

            return item.Quality;
        }
    }
}
