using GameLogic.GamePlay.CorePlay;
using Cysharp.Threading.Tasks;
using GameLogic.Localization;
using TMPro;
using UnityEngine;
using RTLTMPro;
using DG.Tweening;

namespace GameLogic
{
    internal sealed class ContainerFlight
    {
        public Sequence Animation;
        public Sprite Sprite;
        public Vector2 Screen;
        public float Pixels, Angle;
        public int Count;
    }

    /// <summary>
    /// CorePlay 的 Canvas UI 管理 —— 从回收玩法获取数据
    /// </summary>
    [Window(UILayer.UI, location: "UICorePlay")]
    public class UICorePlay : ClayPage
    {
        private RTLTextMeshPro _levelNameText;
        private RTLTextMeshPro _energyText;
        private RectTransform _header;
        private RectTransform _footer;
        private Vector2 _panelSize;
        private const string Header = "Panel/m_HeaderRoot/";
        private const string Footer = "Panel/m_FooterRoot/";
        private RTLTextMeshPro _titleDesText;
        private ReviveWidget _revivePopup;
        private ContainerTrayWidget _tray;
        private GameObject _propsRoot;
        private bool _reviving;
        private float _resultTipDuration = 1f;
        private Transform _toastRoot;
        private RTLTextMeshPro _toastTmp;
        private float _resultTipTimer;
        private bool _isShowingTip;
        private BoardLoadStatus _loading;
        private RectTransform _loadPanel;
        private RTLTextMeshPro _loadText;
        private double _nextLabelUpdate;
        private double _nextLayoutRetry;
        private CorePlayLayoutWidget _layoutWidget;
        private Vector2Int _layoutScreen;
        private ScrapRound _scrapRound;
        private CorePlayPropWidget _tipsPropWidget;
        private CorePlayPropWidget _resetPropWidget;
        //下一关道具
        private CorePlayPropWidget _nextPropWidget;

        protected override void OnCreate()
        {
            using var sample = EntryPerf.Sample(EntryPerf.Stage.BindUI);
            base.OnCreate();
            _header = FindChildComponent<RectTransform>("Panel/m_HeaderRoot");
            _footer = FindChildComponent<RectTransform>("Panel/m_FooterRoot");
            _levelNameText = FindChildComponent<RTLTextMeshPro>(Header + "TitleRoot/m_OrderText");
            _titleDesText = FindChildComponent<RTLTextMeshPro>(Header + "TitleRoot/m_RemainingText");
            _energyText = FindChildComponent<RTLTextMeshPro>(Header + "EnergyRoot/m_EnergyText");
            const string add = Header + "EnergyRoot/m_AddRoot";
            FindChildComponent<Transform>(add + "/m_AddIcon").gameObject.SetActive(true);
            FindChildComponent<Transform>(add + "/m_Loading").gameObject.SetActive(false);
            CreateWidget<XYButton>(add).OnAddListener(() => _energyBar.Open());
            CreateWidget<XYButton>(Header + "m_SettingsRoot").OnAddListener(() =>
            {
                if (GameManager.Instance.Collection.pendingSummary)
                    return;
                GameModule.UI.ShowUIAsync<UISetting>(UISetting.Source.Game);
            });
            _propsRoot = FindChildComponent<Transform>(Footer + "m_PropsRoot").gameObject;
            _toastRoot = FindChildComponent<Transform>("Panel/m_ToastRoot");
            _energyBar = CreateWidget<EnergyBarWidget>(Header + "EnergyRoot");
            _tray = CreateWidget<ContainerTrayWidget>("Panel");
            _revivePopup = CreateWidget<ReviveWidget>("Panel/m_ReviveRoot", false);
            _revivePopup.Revive = payCoins => ReviveAsync(payCoins).Forget();
            _revivePopup.Orders = ReturnToOrders;
            _toastRoot.SetAsLastSibling();
            _toastTmp = FindChildComponent<RTLTextMeshPro>("Panel/m_ToastRoot/UIToastEffect/bg/m_text");
            if (BoardLoadStatus.Enabled)
                CreateLoadPanel();
            _layoutWidget = CreateWidget<CorePlayLayoutWidget>("Panel/Layout");
            _tipsPropWidget = CreateWidget<CorePlayPropWidget>(Footer + "m_PropsRoot/m_RemoveRoot");
            _tipsPropWidget.OnInit(PropType.Tip);
            _resetPropWidget = CreateWidget<CorePlayPropWidget>(Footer + "m_PropsRoot/m_ShuffleRoot");
            _resetPropWidget.OnInit(PropType.Reset);
            _nextPropWidget = CreateWidget<CorePlayPropWidget>(Footer + "m_PropsRoot/m_CollectRoot");
            _nextPropWidget.OnInit(PropType.Next);
        }

        // ================ 初始化 ================
        private void ReturnToOrders()
        {
            if (!_reviving)
                GameManager.Instance.ReturnToOrders();
        }

        private async UniTask ReviveAsync(bool payCoins)
        {
            var round = _scrapRound;
            if (_reviving || round?.State != ScrapRoundState.Full)
                return;
            if (payCoins && PropDefine.CoinCount < GameDefine.PropTipCoinCost)
            {
                ShowResultTip(LocalizationHelper.GetLocalText(LanguageKey.revive_no_coins));
                return;
            }

            int version = OpenVersion;
            _reviving = true;
            try
            {
                if (!payCoins)
                {
                    if (!AdSystem.IsAdAvailable(AdIds.Tip))
                    {
                        AdSystem.Preload(AdIds.Tip);
                        ShowResultTip(LocalizationHelper.GetLocalText(LanguageKey.recycle_loading));
                        return;
                    }

                    if (!await AdSystem.ShowRewardedAdAsync(AdIds.Tip))
                        return;
                }

                if (IsOpen && OpenVersion == version && _scrapRound == round && GameManager.Instance.TryReviveScrapRound(round, payCoins))
                    RefreshScrapHud();
            }
            finally
            {
                if (OpenVersion == version)
                    _reviving = false;
            }
        }

        protected override void RegisterEvent()
        {
            base.RegisterEvent();
            AddUIEvent<string>(EventDefine.Event_ScrapTip, ShowResultTip);
            AddUIEvent<ContainerFlight>(EventDefine.Event_ContainerPickup, flight => _tray.Play(flight));
            AddUIEvent(EventDefine.Event_ScrapRoundChanged, RefreshScrapHud);
        }

        protected override void OnRefresh()
        {
            using var sample = EntryPerf.Sample(EntryPerf.Stage.OpenUI);
            base.OnRefresh();
            var corePlay = GameManager.Instance.CurrentGamePlay as CorePlayGamePlay;
            _scrapRound = corePlay?.Scrap;
            _propsRoot.SetActive(true);
            _revivePopup.Reset();
            HidePreparation();
            _isShowingTip = false;
            _toastRoot.gameObject.SetActive(false);
            using (EntryPerf.Sample(EntryPerf.Stage.Ads))
                EnterAds(AdIds.Tip, AdIds.Next);
            using (EntryPerf.Sample(EntryPerf.Stage.Props))
            {
                _tipsPropWidget.Refresh();
                _resetPropWidget.Refresh();
                _nextPropWidget.Refresh();
                _energyBar.Tick(true);
                RefreshEnergy();
            }

            using (EntryPerf.Sample(EntryPerf.Stage.Layout))
                RefreshLayout();
            using (EntryPerf.Sample(EntryPerf.Stage.Hud))
                RefreshScrapHud();
            // Layout recovery must also run without the optional timing overlay.
            _nextLayoutRetry = _scrapRound?.State == ScrapRoundState.Playing
                ? Time.realtimeSinceStartupAsDouble + .5 : 0;
            var status = GameManager.Instance.CurrentView?.ScrapView?.LoadStatus;
            if (status != null && status.Active && _scrapRound?.State == ScrapRoundState.Playing)
            {
                _loading = status;
                _loading.Changed = DrawPreparation;
                DrawPreparation();
            }
        }

        private void RefreshLayout()
        {
            _layoutScreen = new Vector2Int(Screen.width, Screen.height);
            _layoutWidget.Activate();
            _panelSize = ((RectTransform)_header.parent).rect.size;
            float scale = Mathf.Clamp(_panelSize.x / 1080f, 0.01f, 1f);
            _header.localScale = _footer.localScale = Vector3.one * scale;
            _revivePopup.Resize(_panelSize);
            _toastRoot.localScale = Vector3.one * scale;
            if (_loadPanel)
                _loadPanel.localScale = Vector3.one * scale;
        }

        internal override void RefreshEnergy()
        {
            _energyText.text = $"{PropDefine.Energy}/{PropDefine.MaxEnergy}";
        }

        private void RefreshScrapHud()
        {
            if (_scrapRound == null)
                return;
            var order = ConfigSystem.Instance.Tables.TbOrder.GetOrDefault(GameManager.Instance.Collection.activeOrder);
            _levelNameText.text = order != null ? LocalizationHelper.GetLocalText(order.TitleKey) : $"第 {GameManager.Instance.CurrentGamePlay.CurrentLevelId} 单";
            string status = _scrapRound.State == ScrapRoundState.Full ? LanguageKey.revive_full : _scrapRound.Remaining == 0 && _scrapRound.BoxesLeft > 0 ? LanguageKey.round_boxes_left : LanguageKey.round_remaining;
            _titleDesText.text = string.Format(LocalizationHelper.GetLocalText(status), status == LanguageKey.round_boxes_left ? _scrapRound.BoxesLeft : _scrapRound.Remaining);
            _revivePopup.Show(_scrapRound);
        }

        internal override void OnLanguageChanged()
        {
            base.OnLanguageChanged();
            if (_scrapRound != null)
                RefreshScrapHud();
        }

        protected override void OnUpdate()
        {
            if (_loading != null)
                UpdatePreparation();
            if (_nextLayoutRetry > 0) RetryPendingLayout();
            if (_layoutScreen.x != Screen.width || _layoutScreen.y != Screen.height || _panelSize != ((RectTransform)_header.parent).rect.size)
                RefreshLayout();
            if (_isShowingTip)
            {
                _resultTipTimer -= Time.unscaledDeltaTime;
                if (_resultTipTimer <= 0)
                    HideResultTip();
            }
        }

        private void CreateLoadPanel()
        {
            // 只复用 Toast 的九宫格和文字，不复制父节点的循环淡出动画。
            _loadPanel = (RectTransform)UnityEngine.Object.Instantiate(_toastTmp.transform.parent, _toastRoot.parent, false);
            _loadPanel.name = "BoardLoading";
            _loadPanel.gameObject.SetActive(false);
            _loadPanel.SetSiblingIndex(_toastRoot.GetSiblingIndex());
            _loadPanel.anchorMin = _loadPanel.anchorMax = new Vector2(.035f, .53f);
            _loadPanel.pivot = new Vector2(0f, .5f);
            _loadPanel.anchoredPosition = Vector2.zero;
            var image = _loadPanel.GetComponent<UnityEngine.UI.Image>();
            image.color = new Color(.12f, .085f, .055f, .92f);
            image.raycastTarget = false;
            _loadText = _loadPanel.GetComponentInChildren<RTLTextMeshPro>(true);
            _loadText.raycastTarget = false;
            _loadText.alignment = TextAlignmentOptions.Left;
            _loadText.enableAutoSizing = true;
            _loadText.fontSizeMin = 22;
            _loadText.rectTransform.offsetMin = new Vector2(25, 14);
            _loadText.rectTransform.offsetMax = new Vector2(-25, -14);
        }

        private void DrawPreparation()
        {
            double now = Time.realtimeSinceStartupAsDouble;
            _loadPanel.sizeDelta = new Vector2(630, 42 + _loading.LineCount * 48);
            _loadText.fontSizeMax = 35;
            _loadText.text = _loading.Describe(now);
            if (!_loadPanel.gameObject.activeSelf)
                _loadPanel.gameObject.SetActive(true);
            _nextLabelUpdate = now + .1;
        }

        private void UpdatePreparation()
        {
            if (!_loading.Active)
            {
                HidePreparation();
                return;
            }

            if (_loading.Current == BoardLoadStatus.Step.Ready)
                return;
            double now = Time.realtimeSinceStartupAsDouble;
            if (now >= _nextLabelUpdate)
                DrawPreparation();
        }

        private void RetryPendingLayout()
        {
            double now = Time.realtimeSinceStartupAsDouble;
            if (now < _nextLayoutRetry)
                return;
            _nextLayoutRetry = now + .25;
            if (GameManager.Instance.CurrentView?.ScrapView?.NeedsLayout == true)
                RefreshLayout();
            else
                _nextLayoutRetry = 0;
        }

        private void HidePreparation()
        {
            if (_loading != null)
                _loading.Changed = null;
            _loading = null;
            if (_loadPanel)
                _loadPanel.gameObject.SetActive(false);
        }

        private void ShowResultTip(string message)
        {
            if (_toastRoot == null)
                return;
            _toastRoot.gameObject.SetActive(false);
            _toastRoot.gameObject.SetActive(true);
            _toastTmp.text = message;
            _resultTipTimer = _resultTipDuration;
            _isShowingTip = true;
        }

        private void HideResultTip()
        {
            _isShowingTip = false;
            _toastRoot.gameObject.SetActive(false);
        }

        protected override void OnClose()
        {
            _reviving = false;
            _scrapRound = null;
            _nextLayoutRetry = 0;
            HidePreparation();
            HideResultTip();
            base.OnClose();
        }
    }
}
