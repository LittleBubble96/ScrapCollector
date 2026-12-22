using Cysharp.Threading.Tasks;
using DG.Tweening;
using TEngine;
using UnityEngine;

namespace GameLogic
{
    // 复用窗口生命周期和主页淡入节奏，透明度单独控制，不改变适配后的根节点尺寸。
    public abstract class ClayPage : UIWindow
    {
        internal EnergyBar energyBar;
        protected override void RegisterEvent()
        {
            base.RegisterEvent();
            AddUIEvent(EventDefine.Event_EnergyChanged, () =>
            {
                RefreshEnergy();
                energyBar.Tick(true);
            });
        }

        internal abstract void RefreshEnergy();

        CanvasGroup page;
        Tween fade;
        string[] adSlots;

        protected void EnterAds(params string[] ids)
        {
            adSlots = ids;
            AdSystem.EnterPage(ids);
        }

        // 主页和局内共用激励广告位，旧页必须在新页进入前释放，不能等淡出结束。
        internal void ExitAds()
        {
            if (adSlots == null) return;
            AdSystem.ExitPage(adSlots);
            adSlots = null;
        }

        protected override void OnInAnimation()
        {
            fade?.Kill();
            if (!gameObject.TryGetComponent(out page)) page = gameObject.AddComponent<CanvasGroup>();
            page.interactable = false;
            page.alpha = 0;
            fade = page.DOFade(1f, .17f).SetUpdate(true).SetLink(gameObject).OnComplete(() =>
            {
                page.interactable = true;
                CompleteInAnimation();
            });
        }

        protected override void OnOutAnimation()
        {
            ExitAds();
            fade?.Kill();
            if (!page) { CompleteOutAnimation(); return; }
            page.interactable = false;
            fade = page.DOFade(0f, .17f).SetUpdate(true).SetLink(gameObject).OnComplete(CompleteOutAnimation);
        }

        protected override void OnClose()
        {
            ExitAds();
            fade?.Kill();
            fade = null;
            base.OnClose();
        }
    }

    [Window(UILayer.UI, location:"UIHome")]
    class UIHome : ClayPage
    {
        internal enum Overlay { OrderSummary }
        HomeSurface _surface;


        protected override void ScriptGenerator()
        {
            var cache=GameManager.Instance.CacheManager;
            EnergySystem.Sync();
            _surface=new HomeSurface((RectTransform)transform,ConfigSystem.Instance.Tables,cache.CacheData)
            {
                Save=cache.Save,
                Settings=()=>GameModule.UI.ShowUIAsync<UISetting>(),
                Energy=()=>energyBar.Open(),
                StartOrder=id=>Start(id).Forget(),
                ResumeGame=()=>Start(null).Forget()
            };
            var bar = (RectTransform)transform.Find("m_ViewportRoot/m_HeaderRoot/m_EnergyRoot");
            energyBar = new EnergyBar(bar,(RectTransform)bar.Find("m_Icon"),
                bar.GetComponentInChildren<TMPro.TMP_Text>(true).font);
        }

        protected override void OnRefresh()
        {
            base.OnRefresh();
            GameEvent.Send(EventDefine.Event_UITopUpdate,new UITopData(showCoin:false,showBack:false));
            EnterAds(_surface.PageAds());
            energyBar.Tick(true);
            bool overlay = UserDatas is { Length: > 0 } && UserDatas[0] is Overlay.OrderSummary
                && GameManager.Instance.Collection.pendingSummary;
            _surface.SetSummaryOverlay(overlay);
            _surface.RefreshHome();
            if (UserDatas is { Length: > 0 } && UserDatas[0] is true && !GameManager.Instance.Collection.HasRewards)
                _surface.ShowOrders();
            else
                _surface.ShowPending();
        }

        async UniTask Start(int? orderId)
        {
            if(GameManager.Instance.ChangingOrder)return;
            int version=OpenVersion;
            if (orderId.HasValue) await GameManager.Instance.StartOrder(orderId.Value);
            else await GameManager.Instance.ResumeGame();
            if(IsOpen && OpenVersion==version && GameManager.Instance.Collection.activeOrder==0)
                _surface.Toast("订单暂时无法接取");
        }

        internal override void OnLanguageChanged() => _surface?.RefreshLanguage();
        internal override void RefreshEnergy() => _surface.RefreshWallet();

        protected override void OnUpdate()
        {
            energyBar.Tick();
            _surface.Tick();
        }

        internal void RefreshWallet() => _surface.RefreshWallet();
        internal void RefreshInventory() => _surface.RefreshInventory();
        internal void NavigateFromGm(bool select) => _surface.NavigateFromGm(select);

        protected override void OnClose()
        {
            _surface?.ReleaseDisplay();
            if (gameObject) _surface.CloseOverlays();
            base.OnClose();
        }
    }
}
