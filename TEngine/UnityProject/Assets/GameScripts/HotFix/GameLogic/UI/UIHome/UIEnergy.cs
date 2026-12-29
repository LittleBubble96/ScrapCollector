using System;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace GameLogic
{
    [Window(UILayer.UI, location: "UIEnergy")]
    internal sealed class UIEnergy : UIWindow
    {
        private EnergyPopupWidget _popup;
        private IDisposable _inputLock;

        protected override void OnCreate()
        {
            base.OnCreate();
            _popup = CreateWidget<EnergyPopupWidget>("m_EnergyPopup", false);
            _popup.RequestClose = Hide;
        }

        protected override void RegisterEvent()
        {
            base.RegisterEvent();
            AddUIEvent(EventDefine.Event_EnergyChanged, () => _popup.Tick(true));
        }

        protected override void OnRefresh()
        {
            base.OnRefresh();
            _inputLock ??= UIInteractionLock.Acquire(this);
            _popup.Open(UserDatas is { Length: > 0 } ? UserDatas[0] as RectTransform : null);
        }

        protected override void OnClose()
        {
            _inputLock?.Dispose();
            _inputLock = null;
            base.OnClose();
        }

        protected override void OnOutAnimation() => _popup.Dismiss(CompleteOutAnimation);
    }

    // 商店、主页和局内弹窗共用发放入口。
    internal static class EnergyVideo
    {
        internal static GameConfig.gallery.AdPlacement Offer => ConfigSystem.Instance.Tables.TbAdPlacement.DataList.Find(ad => ad.Key == "energy");
        internal static int Reward => EnergySystem.Rules.EnergyAdReward * Offer.Amount;

        internal static int Left
        {
            get
            {
                var daily = GameManager.Instance.Collection.daily;
                daily.ResetIfNeeded(DateTime.Now);
                return daily.Remaining(Offer);
            }
        }

        private static bool busy;
        internal enum Result
        {
            Granted,
            Loading,
            Canceled,
            Unavailable
        }

        internal static async UniTask<Result> Watch(Func<bool> valid)
        {
            if (busy || Left <= 0)
                return Result.Unavailable;
            var owner = GameManager.Instance.Collection;
            string id = Offer.AdId;
            if (!AdSystem.IsAdAvailable(id))
            {
                AdSystem.Preload(id);
                return Result.Loading;
            }

            busy = true;
            try
            {
                if (!await AdSystem.ShowRewardedAdAsync(id))
                    return Result.Canceled;
                if (!valid() || owner != GameManager.Instance.Collection || Left <= 0 || Reward <= 0 || !EnergySystem.Change(Reward, publish: false))
                    return Result.Unavailable;
                owner.daily.Record(Offer);
                EnergySystem.Publish();
                return Result.Granted;
            }
            finally
            {
                busy = false;
            }
        }
    }
}
