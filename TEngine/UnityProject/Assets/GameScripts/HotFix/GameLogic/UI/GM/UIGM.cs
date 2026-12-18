using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using GameLogic.GamePlay.CorePlay;
using TEngine;
using UnityEngine;

namespace GameLogic
{
    [Window(UILayer.System)]
    class UIGM : UIWindow
    {
        private const string TopBtnRes = "TopBtn_GM";
        private const string GmGroupRes = "GmGroup";

        private RectTransform _topBtnTf;
        private RectTransform _scrollContent;

        private XYButton _closeBtn;

        protected override void OnCreate()
        {
            base.OnCreate();
            _topBtnTf = FindChildComponent<RectTransform>("Panel/UITopBtns");
            _scrollContent = FindChildComponent<RectTransform>("Panel/ScrollView/Viewport/Content");
            _closeBtn = CreateWidget<XYButton>("Panel/CloseBtn");
            _closeBtn.OnAddListener(Hide);
        }

        protected override void OnRefresh()
        {
            base.OnRefresh();
            if (_groupDic != null)
            {
                RefreshStatus();
                return;
            }
            // OnRefresh 由框架同步调用，无法 await；异步生成以 fire-and-forget 方式启动，
            // 内部按顺序 await 各 CreateWidgetByPathAsync，保证 _curTitle/_curGroup 状态流正确。
            GenerateGmItemsAsync().Forget();
        }

        #region 公共接口


        private string _curTitle;
        private GmGroupWidget _curGroup;
        private Dictionary<string, List<GmGroupWidget>> _groupDic;

        private async UniTask CreateTopBtnAsync(string title)
        {
            if (_groupDic == null)
                _groupDic = new Dictionary<string, List<GmGroupWidget>>();

            _curTitle = title;
            _groupDic.Add(title, new List<GmGroupWidget>());
            GmTopBtnWidget btnWidget = await CreateWidgetByPathAsync<GmTopBtnWidget>(_topBtnTf, TopBtnRes);
            btnWidget.Init(title, OnClickTopBtn);
        }

        private async UniTask<GmGroupWidget> CreateGmGroupAsync(string groupTitle)
        {
            if (_groupDic.TryGetValue(_curTitle, out var groups))
            {
                GmGroupWidget groupWidget = await CreateWidgetByPathAsync<GmGroupWidget>(_scrollContent, GmGroupRes);
                _curGroup = groupWidget;
                _curGroup.SetTitle(groupTitle);
                groups.Add(groupWidget);
            }
            return _curGroup;
        }

        private async UniTask CreateBtnAsync(string s, Action action)
        {
            if (_curGroup == null)
                return;
            await _curGroup.CreateBtnAsync(s, action);
        }

        private async UniTask CreateBtnAndInputAsync(string s, Action<string> action)
        {
            if (_curGroup == null)
                return;
            await _curGroup.CreateBtnAndInputAsync(s, action);
        }

        private void OnClickTopBtn(string title)
        {
            _selectedTab = title;
            RefreshStatus();
            foreach (var group in _groupDic)
            {
                foreach (var items in group.Value)
                {
                    items.Visible = false;
                }
            }
            if (_groupDic.TryGetValue(title, out var groups))
            {
                foreach (var group in groups)
                {
                    group.Visible = true;
                }
            }
        }

        #endregion

        // 资源页直接显示存档值，连续点击时不用关闭面板确认。
        private GmGroupWidget _energy, _coins, _tools, _orders, _warehouse;
        private string _selectedTab = "资源";

        private async UniTaskVoid GenerateGmItemsAsync()
        {
            await CreateTopBtnAsync("资源");
            _energy = await CreateGmGroupAsync("体力");
            await CreateBtnAsync("体力 +1", () => AddEnergy(1));
            await CreateBtnAsync("补满体力", () => AddEnergy(Math.Max(0, PropDefine.MaxEnergy - PropDefine.Energy)));
            await CreateNumberAsync("增加体力", AddEnergy, 1);
            _coins = await CreateGmGroupAsync("金币");
            await CreateBtnAsync("金币 +1000", () => SetCount(PropType.Coin,
                (int)Math.Min(int.MaxValue, (long)PropDefine.CoinCount + 1000)));
            await CreateNumberAsync("设置金币", n => SetCount(PropType.Coin, n));
            _tools = await CreateGmGroupAsync("道具");
            await CreateNumberAsync("设置移除", n => SetCount(PropType.Tip, n));
            await CreateNumberAsync("设置凑齐", n => SetCount(PropType.Next, n));
            await CreateNumberAsync("设置打乱", n => SetCount(PropType.Reset, n));
            await CreateBtnAsync("道具全 999", () =>
            {
                PropDefine.InitPropCounts(999, PropDefine.CoinCount, 999, 999);
                RefreshStatus();
            });

            await CreateTopBtnAsync("订单");
            _orders = await CreateGmGroupAsync("当前订单");
            await CreateBtnAsync("选择订单", () => Navigate(true));
            await CreateBtnAsync("返回主页", () => Navigate(false));
            await CreateBtnAsync("完成本单", FinishOrder);

            await CreateTopBtnAsync("仓库");
            _warehouse = await CreateGmGroupAsync("库存");
            foreach (var box in ConfigSystem.Instance.Tables.TbBox.DataList)
            {
                int id = box.Id;
                await CreateBtnAsync(HomeSurface.BoxName(box) + " +1", () =>
                {
                    var manager = GameManager.Instance;
                    // 待结算界面依赖仓库末尾的入库顺序。
                    if (manager.Collection.HasRewards)
                    {
                        _warehouse.SetTitle("请先领取结算或开箱奖励");
                        return;
                    }
                    manager.Collection.boxes.Add(id);
                    manager.Collection.unreadBoxes = true;
                    manager.CacheManager.Save();
                    GameModule.UI.GetUIAsync<UIHome>(home => home.RefreshInventory());
                    RefreshStatus();
                });
            }
            OnClickTopBtn(_selectedTab);
        }

        private UniTask CreateNumberAsync(string label, Action<int> apply, int minimum = 0)
        {
            var group = _curGroup;
            return CreateBtnAndInputAsync(label, input =>
            {
                if (int.TryParse(input, out int value) && value >= minimum) apply(value);
                else group.SetTitle($"{label}请输入不小于 {minimum} 的整数");
            });
        }

        private void AddEnergy(int amount)
        {
            if (amount > 0 && !PropDefine.ChangeEnergy(amount))
            {
                _energy.SetTitle("体力数量过大");
                return;
            }
            RefreshStatus();
        }

        // 老存档沿用 Tip / Next / Reset，分别对应移除、凑齐、打乱。
        private void SetCount(PropType type, int count)
        {
            PropDefine.InitPropCounts(
                type == PropType.Tip ? count : PropDefine.TipCount,
                type == PropType.Coin ? count : PropDefine.CoinCount,
                type == PropType.Reset ? count : PropDefine.ResetCount,
                type == PropType.Next ? count : PropDefine.NextCount);
            if (type == PropType.Coin) RefreshWallet();
            else RefreshStatus();
        }

        private void RefreshWallet()
        {
            GameModule.UI.GetUIAsync<UIHome>(home => home.RefreshWallet());
            RefreshStatus();
        }

        private void RefreshStatus()
        {
            var bag = GameManager.Instance.Collection;
            _energy?.SetTitle($"体力  {PropDefine.Energy}/{PropDefine.MaxEnergy}");
            _coins?.SetTitle($"金币  {PropDefine.CoinCount}");
            _tools?.SetTitle($"移除 {PropDefine.TipCount}    凑齐 {PropDefine.NextCount}    打乱 {PropDefine.ResetCount}");
            var order = ConfigSystem.Instance.Tables.TbOrder.GetOrDefault(bag.activeOrder);
            _orders?.SetTitle($"{order?.Title ?? "暂无订单"}    已完成 {bag.wins} 单");
            _warehouse?.SetTitle($"库存 {bag.boxes.Count} 件    距上次金或红 {bag.goldDry} 次    距上次红 {bag.redDry} 次");
        }

        private bool CanLeave()
        {
            var manager = GameManager.Instance;
            if (!manager.ChangingOrder && manager.CurrentView?.ScrapView?.Busy != true &&
                !GameModule.UI.HasWindow<UISetting>() && !GameModule.UI.HasWindow<UIEnergy>()) return true;
            _orders.SetTitle("请先关闭弹窗或等待动画结束");
            return false;
        }

        private void Navigate(bool select)
        {
            if (!CanLeave()) return;
            Hide();
            if (GameModule.UI.HasWindow<UIHome>())
                GameModule.UI.GetUIAsync<UIHome>(home => home.NavigateFromGm(select));
            else if (select) GameManager.Instance.ReturnToOrders();
            else GameManager.Instance.ReturnToHome();
        }

        private void FinishOrder()
        {
            if (!CanLeave()) return;
            var manager = GameManager.Instance;
            var game = manager.CurrentGamePlay as CorePlayGamePlay;
            var round = game?.Scrap;
            if (!GameModule.UI.HasWindow<UICorePlay>() || manager.Collection.activeOrder <= 0 ||
                round == null || round.State == ScrapRoundState.Won)
            {
                _orders.SetTitle("请先进入订单");
                return;
            }
            // 按正常三消规则清空，再拾取剩余容器，沿用游戏的通关和入库流程。
            while (round.CanUse(ScrapTool.Collect))
                if (round.CompleteGroup() == null) return;
            for (int i = round.OrdinaryCount; i < round.Pieces.Count; i++)
                if (!round.Pieces[i].Collected) round.TryPickBox(i);
            Hide();
            game.SettleScrapTool();
        }
    }
}
