using Cysharp.Threading.Tasks;
using TEngine;
using UnityEngine;

namespace GameLogic
{
    [Window(UILayer.UI, location:"UIHome")]
    class UIHome : UIWindow
    {
        HomeSurface _surface;
        bool _watching;

        protected override void ScriptGenerator()
        {
            var cache=GameManager.Instance.CacheManager;
            _surface=new HomeSurface((RectTransform)transform,ConfigSystem.Instance.Tables,cache.CacheData)
            {
                Save=cache.Save,
                Settings=()=>GameModule.UI.ShowUIAsync<UISetting>(),
                Energy=()=>Refill().Forget(),
                StartOrder=id=>Start(id).Forget()
            };
        }

        protected override void OnRefresh()
        {
            base.OnRefresh();
            GameEvent.Send(EventDefine.Event_UITopUpdate,new UITopData(showCoin:false,showBack:false));
            AdSystem.EnterPage(AdIds.Tip);
            _surface.RefreshHome();
            if (UserDatas is { Length: > 0 } && UserDatas[0] is true && !GameManager.Instance.Collection.HasRewards)
                _surface.ShowOrders();
            else
                _surface.ShowPending();
        }

        async UniTask Start(int id)
        {
            if(_watching||GameManager.Instance.ChangingOrder)return;
            int version=OpenVersion;
            await GameManager.Instance.StartOrder(id);
            if(IsOpen && OpenVersion==version && GameManager.Instance.Collection.activeOrder==0)
                _surface.Toast("订单暂时无法接取");
        }

        async UniTask Refill()
        {
            if(_watching || GameManager.Instance.ChangingOrder)return;
            if(PropDefine.Energy>=PropDefine.MaxEnergy){_surface.Toast("体力已满");return;}
            if(!AdSystem.IsAdAvailable(AdIds.Tip))
            {
                AdSystem.Preload(AdIds.Tip);
                _surface.Toast("广告加载中，稍后再试");
                return;
            }
            int version=OpenVersion;
            _watching=true;
            try
            {
                bool earned=await AdSystem.ShowRewardedAdAsync(AdIds.Tip);
                if(!IsOpen || OpenVersion!=version)return;
                _surface.Toast(earned && PropDefine.ChangeEnergy(1)?"体力 +1":"未获得体力");
                _surface.RefreshHome();
            }
            finally { _watching=false; }
        }

        protected override void OnUpdate() => _surface?.Tick();

        protected override void OnClose()
        {
            AdSystem.ExitPage(AdIds.Tip);
            base.OnClose();
        }
    }
}
