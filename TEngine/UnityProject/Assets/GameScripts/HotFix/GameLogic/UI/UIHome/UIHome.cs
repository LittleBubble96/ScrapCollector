using Cysharp.Threading.Tasks;

namespace GameLogic
{
    [Window(UILayer.UI, location: "UIHome")]
    class UIHome : ClayPage
    {
        internal enum Overlay
        {
            OrderSummary
        }

        private HomeSurface _surface;

        protected override void OnCreate()
        {
            base.OnCreate();
            _surface = CreateWidget<HomeSurface>(gameObject);
            _energyBar = CreateWidget<EnergyBarWidget>(_surface.EnergyRoot.gameObject);
            _surface.Save = GameManager.Instance.CacheManager.Save;
            _surface.Settings = () => GameModule.UI.ShowUIAsync<UISetting>();
            _surface.Energy = _energyBar.Open;
            _surface.StartOrder = id => StartAsync(id).Forget();
            _surface.ResumeGame = () => StartAsync(null).Forget();
        }

        protected override void OnRefresh()
        {
            base.OnRefresh();
            EnergySystem.Sync();
            EnterAds(_surface.PageAds());
            _energyBar.Tick(true);
            bool overlay = UserDatas is { Length: > 0 } && UserDatas[0] is Overlay.OrderSummary && GameManager.Instance.Collection.pendingSummary;
            _surface.SetSummaryOverlay(overlay);
            _surface.RefreshHome();
            GameManager.Instance.WarmBoardAsync().Forget();
            if (UserDatas is { Length: > 0 } && UserDatas[0] is true && !GameManager.Instance.Collection.HasRewards)
                _surface.ShowOrders();
            else
                _surface.ShowPending();
            _surface.PresentHome();
        }

        private async UniTask StartAsync(int? orderId)
        {
            if (GameManager.Instance.ChangingOrder)
                return;
            int version = OpenVersion;
            if (orderId.HasValue)
                await GameManager.Instance.StartOrder(orderId.Value);
            else
                await GameManager.Instance.ResumeGame();
            if (IsOpen && OpenVersion == version && GameManager.Instance.Collection.activeOrder == 0)
                _surface.Toast("订单暂时无法接取");
        }

        internal override void OnLanguageChanged() => _surface?.RefreshLanguage();
        internal override void RefreshEnergy() => _surface.RefreshWallet();
        internal void RefreshWallet() => _surface.RefreshWallet();
        internal void RefreshInventory() => _surface.RefreshInventory();
        internal void NavigateFromGm(bool select) => _surface.NavigateFromGm(select);
    }
}
