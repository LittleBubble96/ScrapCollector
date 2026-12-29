using DG.Tweening;
using TEngine;
using UnityEngine;

namespace GameLogic
{
    // 复用窗口生命周期和主页淡入节奏，透明度单独控制，不改变适配后的根节点尺寸。
    public abstract class ClayPage : UIWindow
    {
        private protected EnergyBarWidget _energyBar;

        protected override void RegisterEvent()
        {
            base.RegisterEvent();
            AddUIEvent(EventDefine.Event_EnergyChanged, () =>
            {
                RefreshEnergy();
                _energyBar.Tick(true);
            });
        }

        internal abstract void RefreshEnergy();
        private CanvasGroup _page;
        private Tween _fade;
        private string[] _adSlots;
        protected void EnterAds(params string[] ids)
        {
            _adSlots = ids;
            AdSystem.EnterPage(ids);
        }

        // 主页和局内共用激励广告位，旧页必须在新页进入前释放，不能等淡出结束。
        internal void ExitAds()
        {
            if (_adSlots == null)
                return;
            AdSystem.ExitPage(_adSlots);
            _adSlots = null;
        }

        protected override void OnCreate()
        {
            base.OnCreate();
            if (!gameObject.TryGetComponent(out _page))
                _page = gameObject.AddComponent<CanvasGroup>();
        }

        protected override void OnInAnimation()
        {
            _fade?.Kill();
            _page.interactable = false;
            _page.alpha = 0;
            _fade = _page.DOFade(1f, .17f).SetUpdate(true).SetLink(gameObject).OnComplete(() =>
            {
                _page.interactable = true;
                CompleteInAnimation();
            });
        }

        protected override void OnOutAnimation()
        {
            ExitAds();
            _fade?.Kill();
            if (!_page)
            {
                CompleteOutAnimation();
                return;
            }

            _page.interactable = false;
            _fade = _page.DOFade(0f, .17f).SetUpdate(true).SetLink(gameObject).OnComplete(CompleteOutAnimation);
        }

        protected override void OnClose()
        {
            ExitAds();
            _fade?.Kill();
            _fade = null;
            base.OnClose();
        }
    }
}
