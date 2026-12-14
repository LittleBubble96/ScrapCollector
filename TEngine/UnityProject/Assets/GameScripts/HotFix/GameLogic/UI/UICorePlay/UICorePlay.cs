using System.Collections.Generic;
using GameLogic.GamePlay.CorePlay;
using Cysharp.Threading.Tasks;
using GameLogic.Localization;
using TEngine;
using TMPro;
using UnityEngine;
using RTLTMPro;
using DG.Tweening;
using Ease = DG.Tweening.Ease;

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

    // 不创建额外窗口。计数条、飞行图标和文字都在本局 HUD 中复用。
    internal sealed class ContainerTray : ClaySurface
    {
        readonly RectTransform panel, tray, flyer;
        readonly UnityEngine.UI.Image icon, flying;
        readonly TMP_Text count;
        Canvas canvas;

        public ContainerTray(RectTransform parent, TMP_FontAsset labelFont, Sprite background)
        {
            panel = parent;
            font = labelFont;
            art["tray"] = background;
            tray = Pic(panel,"PickupTray","tray",0,0,234,110,true).rectTransform;
            tray.anchorMin = tray.anchorMax = new Vector2(1,.5f);
            icon = Pic(tray,"Icon",null,63,54,92,92);
            count = Text(tray,"Count","×0",166,54,102,42);
            flying = Pic(panel,"FlyingBox",null,0,0,1,1);
            icon.preserveAspect = flying.preserveAspect = true;
            flyer = flying.rectTransform;
            flyer.anchorMin = flyer.anchorMax = Vector2.one*.5f;
            Hide();
        }

        public void Hide()
        {
            tray.gameObject.SetActive(false);
            flyer.gameObject.SetActive(false);
            icon.sprite = flying.sprite = null;
        }

        public void Play(ContainerFlight flight)
        {
            // 预加载时窗口还可能没有挂到正式画布上。
            if (!canvas) canvas = panel.GetComponentInParent<Canvas>(true).rootCanvas;
            Camera camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(panel,flight.Screen,camera,out var start);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(panel,flight.Screen+Vector2.right*flight.Pixels,camera,out var right);
            float scale = Mathf.Min(1f,panel.rect.width/1080f);
            float inset = (Screen.width-Screen.safeArea.xMax)*panel.rect.width/Screen.width;
            float endX = -129*scale-inset;
            float y = panel.rect.height*.16f;
            tray.anchoredPosition = new Vector2(144*scale,y);
            tray.localScale = Vector3.one*scale;
            icon.sprite = flying.sprite = flight.Sprite;
            icon.rectTransform.localScale = Vector3.one;
            count.text = "×"+flight.Count;
            flyer.anchoredPosition = start;
            flyer.sizeDelta = Vector2.one*Vector2.Distance(start,right);
            flyer.localEulerAngles = Vector3.forward*flight.Angle;
            flyer.localScale = Vector3.one;
            tray.gameObject.SetActive(true);
            flyer.gameObject.SetActive(true);

            var target = new Vector2(panel.rect.width*.5f+endX-54*scale,y);
            var seq = flight.Animation;
            seq.Append(tray.DOAnchorPosX(endX,.18f).SetEase(Ease.OutCubic));
            seq.Append(flyer.DOAnchorPos(target,.30f).SetEase(Ease.InOutSine));
            seq.Join(flyer.DOSizeDelta(Vector2.one*(92*scale),.30f));
            seq.Join(flyer.DOLocalRotate(Vector3.zero,.30f));
            seq.AppendCallback(() =>
            {
                flyer.gameObject.SetActive(false);
                count.text = "×"+(flight.Count+1);
            });
            seq.Append(icon.rectTransform.DOPunchScale(Vector3.one*.22f,.22f,2));
            seq.AppendInterval(.38f);
            seq.Append(tray.DOAnchorPosX(144*scale,.18f).SetEase(Ease.InCubic));
            seq.OnKill(Hide);
        }
    }

    /// <summary>
    /// CorePlay 的 Canvas UI 管理 —— 通过 IGamePlay 接口获取数据，不依赖具体实现
    /// </summary>
    [Window(UILayer.UI, location: "UICorePlay")]
    public class UICorePlay : UIWindow
    {
        private RTLTextMeshPro _levelNameText;

        private RTLTextMeshPro _energyText;
        private RectTransform _header;
        private RectTransform _footer;
        private Transform _energyIcon;
        private Transform _energyLoading;
        private bool _addingEnergy;
        private Vector2 _panelSize;
        private const string Header = "Panel/m_HeaderRoot/";
        private const string Footer = "Panel/m_FooterRoot/";
        private RTLTextMeshPro _titleDesText;
        private RTLTextMeshPro _submitBtnText;

        private XYButton _submitButton;
        private ReviveSurface _revivePopup;
        private ContainerTray _tray;
        private GameObject _propsRoot;
        private bool _reviving;
        private bool _guideRequested;
        

        private float _resultTipDuration = 1f;

        private Transform _toastRoot;
        private RTLTextMeshPro _toastTmp;
        private float _resultTipTimer;
        private bool _isShowingTip;

        private const string MotivationAsset = "MotivationInstance";
        private Transform _motivationPos;
        private GameObject _motivationInstance;
        private RTLTextMeshPro _motivationText;
        private Animation _motivationAnimation;
        private float _motivationTimeRemaining;
        private int _lastObservedAnswerCount;
        private string _lastMotivationKey;
        private bool _motivationLoading;

        public bool IsShowingMotivation => _motivationInstance != null &&
            _motivationInstance.activeInHierarchy && _motivationTimeRemaining > 0f;
        
        private CorePlayLayoutWidget _layoutWidget;
        private Vector2Int _layoutScreen;
        private ScrapRound _scrapRound;
        
        private CorePlayPropWidget _tipsPropWidget;

        private CorePlayPropWidget _resetPropWidget;
        
        //下一关道具
        private CorePlayPropWidget _nextPropWidget;

        protected override void ScriptGenerator()
        {
            base.ScriptGenerator();
            _header = FindChildComponent<RectTransform>("Panel/m_HeaderRoot");
            _footer = FindChildComponent<RectTransform>("Panel/m_FooterRoot");
            _levelNameText = FindChildComponent<RTLTextMeshPro>(Header + "TitleRoot/m_OrderText");
            _titleDesText = FindChildComponent<RTLTextMeshPro>(Header + "TitleRoot/m_RemainingText");
            _energyText = FindChildComponent<RTLTextMeshPro>(Header + "EnergyRoot/m_EnergyText");
            const string add = Header + "EnergyRoot/m_AddRoot";
            _energyIcon = FindChildComponent<Transform>(add + "/m_AddIcon");
            _energyLoading = FindChildComponent<Transform>(add + "/m_Loading");
            CreateWidget<XYButton>(add).OnAddListener(() => AddEnergyAsync().Forget());
            CreateWidget<XYButton>(Header + "m_SettingsRoot").OnAddListener(() => GameModule.UI.ShowUIAsync<UISetting>());
            CreateWidget<XYButton>(Header + "m_BackRoot").OnAddListener(() =>
            {
                if (GameManager.Instance.CurrentView?.ScrapView?.Busy == true) return;
                GameManager.Instance.ReturnToHome();
            });
            _submitBtnText = FindChildComponent<RTLTextMeshPro>(Footer + "m_SubmitRoot/m_SubmitText");
            _submitButton = CreateWidget<XYButton>(Footer + "m_SubmitRoot");
            _propsRoot = FindChildComponent<Transform>(Footer + "m_PropsRoot").gameObject;
            _toastRoot = FindChildComponent<Transform>("Panel/m_ToastRoot");
            var traySkin = FindChildComponent<UnityEngine.UI.Image>(Header + "EnergyRoot/energy-bg").sprite;
            _tray = new ContainerTray((RectTransform)_header.parent,_titleDesText.font,traySkin);
            _revivePopup = new ReviveSurface((RectTransform)_header.parent, _titleDesText.font,
                payCoins => ReviveAsync(payCoins).Forget(), () =>
                {
                    if (!_reviving) GameManager.Instance.ReturnToOrders();
                });
            _toastRoot.SetAsLastSibling();
            _toastTmp = FindChildComponent<RTLTextMeshPro>("Panel/m_ToastRoot/UIToastEffect/bg/m_text");
            _motivationPos = FindChildComponent<Transform>("Panel/Layout/MotivationPos");
            _layoutWidget = CreateWidget<CorePlayLayoutWidget>("Panel/Layout");
            _tipsPropWidget = CreateWidget<CorePlayPropWidget>(Footer + "m_PropsRoot/m_RemoveRoot");
            _tipsPropWidget.OnInit(PropType.Tip);
            _resetPropWidget = CreateWidget<CorePlayPropWidget>(Footer + "m_PropsRoot/m_ShuffleRoot");
            _resetPropWidget.OnInit(PropType.Reset);
            _nextPropWidget = CreateWidget<CorePlayPropWidget>(Footer + "m_PropsRoot/m_CollectRoot");
            _nextPropWidget.OnInit(PropType.Next);
            _submitButton.OnAddListener(OnSubmit);
        }
        
        // ================ 初始化 ================

        private async UniTask ReviveAsync(bool payCoins)
        {
            var round = _scrapRound;
            if (_reviving || round?.State != ScrapRoundState.Full) return;
            if (payCoins && PropDefine.CoinCount < GameDefine.PropTipCoinCost)
            {
                ShowResultTip(false, "金币不足");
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
                        ShowResultTip(false, "广告加载中，稍后再试");
                        return;
                    }
                    if (!await AdSystem.ShowRewardedAdAsync(AdIds.Tip)) return;
                }
                if (IsOpen && OpenVersion == version && _scrapRound == round &&
                    GameManager.Instance.TryReviveScrapRound(round, payCoins)) RefreshScrapHud();
            }
            finally
            {
                _reviving = false;
            }
        }

        private void OnSubmit()
        {
            if (_scrapRound != null) return;
            GameManager.Instance.CurrentView.OnSubmitClicked();
        }

        protected override void RegisterEvent()
        {
            base.RegisterEvent();
            AddUIEvent<bool, string, string>(EventDefine.Event_AnswerSubmitted, OnAnswerSubmitted);
            AddUIEvent<int>(EventDefine.Event_LevelCompleted, OnMotivationLevelCompleted);
            AddUIEvent(EventDefine.Event_PropResetDone, OnPropResetDone);
            AddUIEvent<ContainerFlight>(EventDefine.Event_ContainerPickup,flight=>_tray.Play(flight));
            AddUIEvent(EventDefine.Event_ScrapRoundChanged, RefreshScrapHud);
        }
        
        protected override void OnRefresh()
        {
            base.OnRefresh();
            _guideRequested = false;
            HideMotivation();
            _lastMotivationKey = null;
            var corePlay = GameManager.Instance.CurrentGamePlay as CorePlayGamePlay;
            _scrapRound = corePlay?.Scrap;
            _propsRoot.SetActive(true);
            _revivePopup.Show(false);
            _lastObservedAnswerCount = corePlay?.FoundAnswerIndices.Count ?? 0;
            _submitButton.gameObject.SetActive(_scrapRound == null);
            _toastRoot.gameObject.SetActive(false);

            GameEvent.Send(EventDefine.Event_UITopUpdate, new UITopData(showCoin: false, showBack: false));
            GameEvent.Send(EventDefine.Event_UITopCoinUpdate, PropDefine.CoinCount);
            AdSystem.EnterPage(AdIds.Tip, AdIds.Next);
            _tipsPropWidget.Refresh();
            _resetPropWidget.Refresh();
            _nextPropWidget.Refresh();
            RefreshEnergy();
            RefreshLayout();
            if (_scrapRound != null)
            {
                RefreshScrapHud();
                return;
            }

            if (corePlay != null)
            {
                _titleDesText.text = string.Format(LocalizationHelper.GetLocalText(LanguageKey.game_des), corePlay.GetRequiredAnswerCount());
            }
            RefreshText();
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
        }

        private void RefreshEnergy()
        {
            _energyText.text = $"{PropDefine.Energy}/{PropDefine.MaxEnergy}";
            bool loading = _addingEnergy || (PropDefine.Energy < PropDefine.MaxEnergy && AdSystem.IsLoading(AdIds.Tip));
            _energyIcon.gameObject.SetActive(!loading);
            _energyLoading.gameObject.SetActive(loading);
        }

        private async UniTask AddEnergyAsync()
        {
            if (_addingEnergy || AdSystem.IsBusy(AdIds.Tip)) return;
            if (PropDefine.Energy >= PropDefine.MaxEnergy)
            {
                ShowResultTip(false, "体力已满");
                return;
            }
            if (!AdSystem.IsAdAvailable(AdIds.Tip))
            {
                AdSystem.Preload(AdIds.Tip);
                ShowResultTip(false, "广告加载中，稍后再试");
                RefreshEnergy();
                return;
            }
            int version = OpenVersion;
            _addingEnergy = true;
            RefreshEnergy();
            try
            {
                bool earned = await AdSystem.ShowRewardedAdAsync(AdIds.Tip);
                if (!IsOpen || OpenVersion != version) return;
                if (earned && PropDefine.ChangeEnergy(1)) ShowResultTip(false, "体力 +1");
                else ShowResultTip(false, "未获得体力");
            }
            finally
            {
                _addingEnergy = false;
                if (IsOpen && !IsDestroyed) RefreshEnergy();
            }
        }

        private void RefreshScrapHud()
        {
            if (_scrapRound == null) return;
            var order = ConfigSystem.Instance.Tables.TbOrder.GetOrDefault(GameManager.Instance.Collection.activeOrder);
            _levelNameText.text = order != null ? order.Title : $"第 {GameManager.Instance.CurrentGamePlay.CurrentLevelId} 单";
            bool full = _scrapRound.State == ScrapRoundState.Full;
            _titleDesText.text = full ? "槽位已满" :
                _scrapRound.Remaining == 0 && _scrapRound.BoxesLeft > 0
                    ? $"待拾取 {_scrapRound.BoxesLeft}" : $"剩余 {_scrapRound.Remaining}";
            _revivePopup.Show(full);
        }

        private void RefreshText()
        {
            _submitBtnText.text = LocalizationHelper.GetLocalText(LanguageKey.submit_btn);
            SetLevelName();
        }

        protected override void OnUpdate()
        {
            if (_layoutScreen.x != Screen.width || _layoutScreen.y != Screen.height ||
                _panelSize != ((RectTransform)_header.parent).rect.size) RefreshLayout();
            if (_energyLoading.gameObject.activeSelf)
            {
                if (!_addingEnergy && !AdSystem.IsLoading(AdIds.Tip)) RefreshEnergy();
                else _energyLoading.Rotate(0, 0, -270f * Time.unscaledDeltaTime);
            }
            if (_isShowingTip)
            {
                _resultTipTimer -= Time.unscaledDeltaTime;
                if (_resultTipTimer <= 0) HideResultTip();
            }
            if (_scrapRound != null) return;

            var manager = GameManager.Instance;
            if (!_guideRequested && !manager.FirstLevelGuideCompleted && !manager.IsLevelCompleted(1) &&
                manager.CurrentGamePlay is CorePlayGamePlay game && game.CurrentLevelId == 1 &&
                manager.CurrentView != null && manager.CurrentView.GuideReady)
            {
                _guideRequested = true;
                GameModule.UI.ShowUIAsync<UIGuide>(game, manager.CurrentView,
                    _submitButton.rectTransform);
            }
            if (_motivationTimeRemaining > 0f)
            {
                _motivationTimeRemaining -= Time.deltaTime;
                if (_motivationTimeRemaining <= 0f) HideMotivation();
            }
        }
        
        // ================ 关卡信息 ================

        /// <summary>获取当前关卡名称</summary>
        private string GetLevelName()
        {
            if (GameManager.Instance.CurrentGamePlay == null) return "";
            int level = GameManager.Instance.CurrentGamePlay.CurrentLevelId;
            return string.Format(LocalizationHelper.GetLocalText(LanguageKey.level_title), level, GameManager.Instance.CurrentGamePlay.CurrentLevelData.baseCharacter);
        }
        
        private void OnAnswerSubmitted(bool success, string answerCharacter, string message)
        {
            ShowSubmitResult(success, answerCharacter, message);
            // 完成时由统一通关事件展示，兼容下一关道具补齐答案的流程。
            if (success && GameManager.Instance.CurrentGamePlay is CorePlayGamePlay game && !game.IsLevelComplete())
                ShowMotivationForProgressAsync(game).Forget();
        }

        private void OnMotivationLevelCompleted(int levelId)
        {
            if (_scrapRound == null && GameManager.Instance.CurrentGamePlay is CorePlayGamePlay game && game.CurrentLevelId == levelId)
                ShowMotivationForProgressAsync(game).Forget();
        }

        private async UniTask ShowMotivationForProgressAsync(CorePlayGamePlay game)
        {
            int foundCount = game.FoundAnswerIndices.Count;
            if (foundCount <= _lastObservedAnswerCount) return;
            _lastObservedAnswerCount = foundCount;
            var keys = CorePlayMotivationRules.GetKeys(foundCount, game.GetRequiredAnswerCount());
            if (keys == null) return;

            // 后续共用同一词库时，排除上一条，避免连续重复。
            int previousIndex = System.Array.IndexOf(keys, _lastMotivationKey);
            int index = Random.Range(0, keys.Length - (previousIndex >= 0 && keys.Length > 1 ? 1 : 0));
            if (previousIndex >= 0 && keys.Length > 1 && index >= previousIndex) index++;
            string key = keys[index];
            try
            {
                if (!await EnsureMotivationInstanceAsync()) return;
                _lastMotivationKey = key;
                _motivationText.text = LocalizationHelper.GetLocalText(key);
                _motivationInstance.SetActive(true);
                _motivationAnimation.Stop();
                var state = _motivationAnimation[MotivationAsset];
                state.wrapMode = WrapMode.Once;
                state.speed = 1f;
                state.time = 0f;
                _motivationAnimation.Play(MotivationAsset, PlayMode.StopAll);
                _motivationAnimation.Sample();
                _motivationTimeRemaining = state.length;
                AudioSystem.Instance.PlayAudio(AudioDefine.motivation_SFX);
            }
            catch (System.Exception error)
            {
                // 表现资源异常不能中断玩法层的通关与存档事件。
                HideMotivation();
                Log.Error("[UICorePlay] 激励展示失败: " + error);
            }
        }

        private async UniTask<bool> EnsureMotivationInstanceAsync()
        {
            if (_motivationInstance == null)
            {
                if (_motivationPos == null || _motivationLoading) return false;
                _motivationLoading = true;
                try
                {
                    _motivationInstance = await UIModule.Resource.LoadGameObjectAsync(MotivationAsset, _motivationPos);
                }
                finally
                {
                    _motivationLoading = false;
                }

                if (_motivationInstance == null) return false;
                _motivationInstance.SetActive(false);
                var rect = _motivationInstance.GetComponent<RectTransform>();
                rect.anchoredPosition3D = Vector3.zero;
                rect.localRotation = Quaternion.identity;
                rect.localScale = Vector3.one;
                _motivationText = _motivationInstance.transform.Find("bg/m_text").GetComponent<RTLTextMeshPro>();
                _motivationAnimation = _motivationInstance.GetComponent<Animation>();
                if (_motivationAnimation != null) _motivationAnimation.playAutomatically = false;
            }
            if (_motivationText != null && _motivationAnimation != null &&
                _motivationAnimation[MotivationAsset] != null) return true;
            Log.Error("[UICorePlay] MotivationInstance 缺少文字组件或同名动画。");
            return false;
        }

        private void HideMotivation()
        {
            _motivationTimeRemaining = 0f;
            if (_motivationAnimation != null) _motivationAnimation.Stop();
            if (_motivationInstance != null) _motivationInstance.SetActive(false);
        }

        /// <summary>重置道具使用完成</summary>
        private void OnPropResetDone()
        {
            
        }

        private void SetLevelName()
        {
            if (_levelNameText != null)
                _levelNameText.text = GetLevelName();
        }
        
        // ================ 提交结果 ================

        public void ShowSubmitResult(bool success, string answerCharacter, string message)
        {
            ShowResultTip(success, message);
        }

        private void ShowResultTip(bool success, string message)
        {
            if (_toastRoot == null || success) return;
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
            _tray.Hide();
            HideMotivation();
            AdSystem.ExitPage(AdIds.Tip, AdIds.Next);
            GameModule.UI.CloseUI<UIGuide>();
            base.OnClose();
        }

        // ================ 通关面板 ================
        
    }
}
