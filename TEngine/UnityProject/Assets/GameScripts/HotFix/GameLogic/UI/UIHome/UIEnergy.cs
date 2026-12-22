using System;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using TEngine;
using UnityEngine;

namespace GameLogic
{
    [Window(UILayer.UI, location: "UIEnergy")]
    internal sealed class UIEnergy : UIWindow
    {
        EnergySurface surface;

        protected override void ScriptGenerator()
        {
            surface = new EnergySurface(rectTransform, Hide);
        }

        protected override void RegisterEvent()
        {
            base.RegisterEvent();
            AddUIEvent(EventDefine.Event_EnergyChanged, () => surface.Tick(true));
        }

        protected override void OnRefresh()
        {
            base.OnRefresh();
            surface.Open(UserDatas is { Length: > 0 } ? UserDatas[0] as RectTransform : null);
        }

        protected override void OnUpdate() => surface.Tick();

        protected override void OnOutAnimation() => surface.Dismiss(CompleteOutAnimation);

        protected override void OnClose()
        {
            surface.Reset();
            base.OnClose();
        }
    }

    // 只有顶部体力栏跟随各自页面。弹窗关闭后释放对来源图标的引用。
    internal sealed class EnergyBar : ClaySurface
    {
        readonly RectTransform target;
        readonly TMPro.TMP_Text timer;
        long lastSecond;

        public EnergyBar(RectTransform bar, RectTransform icon, TMPro.TMP_FontAsset face)
        {
            font = face;
            target = icon;
            timer = Text(bar,"RestoreTime","",bar.sizeDelta.x / 2,bar.sizeDelta.y + 17,168,28,"FFF5CF");
            var outline = Component<UnityEngine.UI.Outline>(timer.rectTransform);
            outline.effectColor = ColorOf("542B12");
            outline.effectDistance = new Vector2(2,-2);

        }

        public void Open()
        {
            if (!GameModule.UI.HasWindow<UIEnergy>())
                GameModule.UI.ShowUIAsync<UIEnergy>(target);
        }

        public void Tick(bool force = false)
        {
            long now = EnergySystem.Now;
            if (!force && lastSecond == now) return;
            lastSecond = now;
            EnergySystem.Sync();
            long left = EnergySystem.Wallet.nextEnergyAt - now;
            timer.gameObject.SetActive(left > 0);
            if (left > 0) timer.text = $"{left/60:00}:{left%60:00}";
        }
    }

    // 商店、主页和局内弹窗都通过同一个入口发放体力并保存次数。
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

        static bool busy;
        internal enum Result { Granted, Loading, Canceled, Unavailable }
        internal static async UniTask<Result> Watch(Func<bool> valid)
        {
            if (busy || Left <= 0) return Result.Unavailable;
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
                if (!await AdSystem.ShowRewardedAdAsync(id)) return Result.Canceled;
                if (!valid() || owner != GameManager.Instance.Collection || Left <= 0 ||
                    Reward <= 0 || !EnergySystem.Change(Reward, publish:false)) return Result.Unavailable;
                owner.daily.Record(Offer);
                EnergySystem.Publish();
                return Result.Granted;
            }
            finally { busy = false; }
        }
    }

    internal sealed class EnergySurface : ClaySurface
    {
        readonly PopupMotion popup = new PopupMotion();
        readonly RectTransform overlay, card, hero, bolt;
        RectTransform target;
        readonly Action hide;
        readonly TMPro.TMP_Text balance, next, feedback, claimLabel;
        readonly UnityEngine.UI.Button buy, claim;
        System.IDisposable inputLock;
        Sequence flight;
        bool watching;
        int version;
        long lastSecond;

        public EnergySurface(RectTransform parent, Action hide)
        {
            this.hide = hide;
            var library = parent.Find("m_ArtRoot");
            LoadArt(library);
            font = library.GetComponent<TMPro.TMP_Text>().font;
            overlay = Node(parent,"EnergyPopup",0,0,0,0);
            overlay.anchorMin = Vector2.zero;
            overlay.anchorMax = Vector2.one;
            overlay.anchoredPosition = Vector2.zero;
            var shade = Pic(overlay,"Shade",null,0,0,0,0,false,"160F0BBF");
            shade.rectTransform.anchorMin = Vector2.zero;
            shade.rectTransform.anchorMax = Vector2.one;
            shade.raycastTarget = true;
            card = Node(overlay,"Card",0,0,790,690);
            card.anchorMin = card.anchorMax = Vector2.one * .5f;
            card.anchoredPosition = Vector2.down * 24;
            DrawPanel(card,"补充体力",690);
            Bind(Pic(card,"Close","clay-close",720,64,80,80).rectTransform,Close);
            hero = Pic(card,"Energy","clay-energy",395,185,170,170).rectTransform;
            balance = Text(card,"Count","",177,342,220,71);
            Pic(card,"Divider",null,305,342,4,62,false,"DD9149");
            next = Text(card,"Next","",515,342,385,43);
            var rules = EnergySystem.Rules;
            int seconds = rules.EnergyRecoverTime;
            string period = seconds % 60 == 0 ? $"{seconds/60} 分钟" : $"{seconds} 秒";
            Text(card,"Rule",$"每 {period}恢复 1 点，满额后暂停",395,425,700,32);
            feedback = Text(card,"Feedback","",395,479,695,30,"A64D23");
            buy = Choice("Buy","collection-action","clay-coin",207,
                $"{rules.EnergyCoinCost}金币 +{rules.EnergyCoinReward}体力",Brown,Buy);
            claim = Choice("Claim","clay-green","clay-video",583,
                "","FFF8DD",()=>Watch().Forget());
            claimLabel = claim.transform.Find("m_Label").GetComponent<TMPro.TMP_Text>();
            bolt = Pic(overlay,"Reward","clay-energy",0,0,112,112).rectTransform;
            bolt.gameObject.SetActive(false);
            overlay.gameObject.SetActive(false);
        }

        UnityEngine.UI.Button Choice(string name,string skin,string icon,float x,string label,string color,Action action)
        {
            var button = Pic(card,name,skin,x,568,350,120,true).rectTransform;
            Pic(button,"Icon",icon,57,56,66,66);
            Text(button,"Label",label,212,55,246,39,color);
            Bind(button,action);
            return button.GetComponent<UnityEngine.UI.Button>();
        }

        public void Open(RectTransform destination)
        {
            if (inputLock != null) return;
            target = destination;
            inputLock = UIInteractionLock.Acquire();
            feedback.text = "";
            overlay.SetAsLastSibling();
            FitCard();
            popup.Open(overlay,card);
            Tick(true);
        }

        void FitCard()
        {
            var size = overlay.rect.size;
            popup.Resize(Mathf.Min(size.x / 900f, size.y / 920f));
        }

        public void Tick(bool force = false)
        {
            if (popup.Visible) FitCard();
            long now = EnergySystem.Now;
            if (!force && now == lastSecond) return;
            lastSecond = now;
            EnergySystem.Sync();
            long left = Math.Max(0, EnergySystem.Wallet.nextEnergyAt - now);
            if (!popup.Visible) return;
            int remaining = EnergyVideo.Left;
            claim.interactable = !watching && flight == null && remaining > 0;
            claimLabel.text = remaining > 0 ? $"+{EnergyVideo.Reward}  ({remaining}/{EnergyVideo.Offer.DailyLimit})" :
                Localization.LocalizationHelper.GetLocalText(Localization.LanguageKey.recycle_got);
            balance.text = $"{PropDefine.Energy}/{PropDefine.MaxEnergy}";
            next.text = left > 0 ? $"下次恢复  <color=#C9500B>{left/60:00}:{left%60:00}</color>" : "体力已满";
        }

        void Buy()
        {
            if (watching || flight != null || !popup.Visible) return;
            if (!EnergySystem.TryBuy())
            {
                feedback.text = PropDefine.CoinCount < EnergySystem.Rules.EnergyCoinCost
                    ? $"金币不足，当前有 {PropDefine.CoinCount} 金币" : "暂时无法购买";
                return;
            }
            FlyReward();
        }

        async UniTask Watch()
        {
            if (watching || flight != null) return;
            int request = version;
            watching = true;
            buy.interactable = claim.interactable = false;
            feedback.text = "";
            try
            {
                var result = await EnergyVideo.Watch(() => request == version && popup.Visible);
                if (request != version) return;
                if (result != EnergyVideo.Result.Granted)
                {
                    feedback.text = result == EnergyVideo.Result.Loading ? "广告加载中，请稍后再试" : "未获得体力";
                    return;
                }
                FlyReward();
            }
            finally
            {
                if (request == version)
                {
                    watching = false;
                    buy.interactable = flight == null;
                    Tick(true);
                }
            }
        }

        void FlyReward()
        {
            GameFeedback.Energy();
            feedback.text = "";
            buy.interactable = claim.interactable = false;
            if (!target || !target.gameObject.activeInHierarchy) { hide(); return; }
            bolt.gameObject.SetActive(true);
            bolt.position = hero.position;
            bolt.localScale = card.localScale;
            flight = DOTween.Sequence().SetUpdate(true).SetLink(overlay.gameObject);
            flight.Append(bolt.DOMove(target.position,.42f).SetEase(DG.Tweening.Ease.InOutQuad));
            flight.Join(bolt.DOScale(card.localScale * .5f,.42f));
            flight.OnComplete(() =>
            {
                flight = null;
                bolt.gameObject.SetActive(false);
                Close();
            });
        }

        void Close()
        {
            if (!watching && flight == null) hide();
        }

        public void Dismiss(Action done) => popup.Close(done);

        public void Reset()
        {
            target = null;
            version++;
            inputLock?.Dispose();
            inputLock = null;
            flight?.Kill();
            flight = null;
            watching = false;
            if (!overlay) return;
            buy.interactable = claim.interactable = true;
            bolt.gameObject.SetActive(false);
            popup.Reset();
        }
    }
}
