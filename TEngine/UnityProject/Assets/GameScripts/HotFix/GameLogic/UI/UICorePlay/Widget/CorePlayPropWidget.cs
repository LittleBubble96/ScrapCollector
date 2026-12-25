using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using GameLogic.Data;
using GameLogic.GamePlay.CorePlay;
using GameLogic.Localization;
using RTLTMPro;
using TEngine;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Ease = DG.Tweening.Ease;

namespace GameLogic
{
    /// <summary>
    /// 回收局复用 Tip / Next / Reset 的库存和价格，分别对应移除、凑齐和打乱。
    /// 使用优先级（三档状态机，刷新与点击共用同一判定）：
    ///   1) 道具数量 > 0          → 显示数量节点，隐藏金币/广告节点，点击扣数量
    ///   2) 数量为 0 且金币足够   → 隐藏数量节点，显示金币节点，点击扣金币直接使用
    ///   3) 数量为 0、金币不足、有广告 → 隐藏数量/金币，显示广告，点击看激励广告
    ///   4) 广告未就绪时显示加载环，失败后可点击重新预载。
    /// 广告接入见 <see cref="AdSystem"/>。
    /// </summary>
    public class CorePlayPropWidget : UIWidget
    {
        private PropType _propType = PropType.Tip;

        private XYButton _propButton;
        private Transform _countRoot;          // 数量节点
        private TMP_Text _countText;          // 数量节点文字
        private RTLTextMeshPro _des;
        private Image _backgroundImage;       // 道具背景（置灰用）
        private Image _iconImage;             // 道具图标（置灰用）

        // 金币替代使用节点（数量为 0 且金币足够时显示）
        private Transform _coinRoot;
        private TMP_Text _coinText;

        // 广告节点（数量与金币都不可用时显示）
        private Transform _adRoot;
        private Transform _adLoading;
        private Transform _adComplete;

        private CorePlayGamePlay _corePlayGamePlay;
        private bool _isDestroyed;
        private bool _usingProp;
        private int _levelVersion;
        private ScrapTool Tool => _propType switch
        {
            PropType.Tip => ScrapTool.Remove,
            PropType.Next => ScrapTool.Collect,
            _ => ScrapTool.Shuffle
        };
        private string AdId => _propType == PropType.Next ? AdIds.Next : AdIds.Tip;

        /// <summary>该道具的金币消耗量</summary>
        private int CoinCost => _propType switch
        {
            PropType.Tip => GameDefine.PropTipCoinCost,
            PropType.Next => GameDefine.PropNextCoinCost,
            PropType.Reset => GameDefine.PropResetCoinCost,
            _ => int.MaxValue,
        };

        protected override void OnCreate()
        {
            base.OnCreate();
            _propButton = CreateWidget<XYButton>("");
            _countRoot = FindChildComponent<Transform>("m_CountRoot");
            _countText = FindChildComponent<TMP_Text>("m_CountRoot/m_CountText");
            _des = FindChildComponent<RTLTextMeshPro>("LabelRoot/m_LabelText");
            _backgroundImage = FindChildComponent<Image>("m_Background");
            _iconImage = FindChildComponent<Image>("m_Icon");

            _coinRoot = FindChildComponent<Transform>("m_CoinRoot");
            _coinText = FindChildComponent<TMP_Text>("m_CoinRoot/m_PriceText");

            _adRoot = FindChildComponent<Transform>("m_AdRoot");
            _adLoading = FindChildComponent<Transform>("m_AdRoot/m_Loading");
            _adComplete = FindChildComponent<Transform>("m_AdRoot/m_Ready");
            AdSystem.StateChanged += OnAdStateChanged;
            _propButton.OnAddListener(OnPropClicked);
        }

        public void OnInit(PropType propType)
        {
            _propType = propType;
        }

        protected override void RegisterEvent()
        {
            base.RegisterEvent();
            AddUIEvent<PropType, int>(EventDefine.Event_PropCountChanged, OnPropCountChanged);
        }

        public void Refresh()
        {
            _levelVersion++;
            _corePlayGamePlay = GameManager.Instance?.CurrentGamePlay;
            RefreshDisplay();
            RefreshDes();
        }

        protected override void OnClose()
        {
            _levelVersion++;
                _corePlayGamePlay = null;
            base.OnClose();
        }

        protected override void OnDestroy()
        {
            _isDestroyed = true;
            AdSystem.StateChanged -= OnAdStateChanged;
            base.OnDestroy();
        }

        private void OnAdStateChanged(string adId)
        {
            if (AdId == adId) RefreshDisplay();
        }


        private void OnPropClicked() { UsePropAsync().Forget(); }

        private async UniTaskVoid UsePropAsync()
        {
            if (_usingProp || AdSystem.IsBusy(AdId) || _isDestroyed) return;
            _usingProp = true;
            try
            {
                    await UseScrapToolAsync();
            }
            catch (System.OperationCanceledException) { }
            catch (System.Exception error) { Log.Error("[CorePlayPropWidget] 道具使用失败: " + error); }
            finally { _usingProp = false; if (!_isDestroyed) RefreshDisplay(); }
        }

        private async UniTask UseScrapToolAsync()
        {
            var round = _corePlayGamePlay?.Scrap;
            if (round == null) return;
            var view = GameManager.Instance.CurrentView?.ScrapView;
            if (view == null || !view.CanUseTool(round, Tool))
            {
                if (!round.CanUse(Tool))
                    GameEvent.Send(EventDefine.Event_ScrapTip,
                        Tool == ScrapTool.Shuffle ? "当前无法打乱" : "请先收集物件");
                return;
            }

            string source = Tool.ToString().ToLowerInvariant();
            bool SpendItem() => _propType switch
            {
                PropType.Tip => PropDefine.UseTip(source),
                PropType.Next => PropDefine.UseNext(source),
                _ => PropDefine.UseReset(source)
            };
            // 广告层超时关闭时，原生回调仍可能在路上。等待期间冻结本局，防止槽位变动。
            (bool paid, string payment, int cost) result;
            using (UIInteractionLock.Acquire())
                result = await PayPropAsync(SpendItem);
            var (paid, payment, cost) = result;
            if (!paid || _isDestroyed || OwnerWindow?.IsOpen != true ||
                view == null || !view.CanUseTool(round, Tool)) return;
            view.UseTool(Tool);
            BiMgr.PropUsed(source, payment, cost, true, "");
        }
        private async UniTask<(bool paid, string payment, int cost)> PayPropAsync(System.Func<bool> useByCount)
        {
            if (PropDefine.IsPropAvailable(_propType))
            {
                bool paid = useByCount();
                return (paid, "inventory", paid ? 1 : 0);
            }
            if (PropDefine.CoinCount >= CoinCost)
            {
                bool paid = PropDefine.UsePropByCoin(CoinCost, Tool.ToString().ToLowerInvariant());
                return (paid, "coin", paid ? CoinCost : 0);
            }
            int version = _levelVersion;
            var round = _corePlayGamePlay?.Scrap;
            if (round == null) return (false, "stale", 0);
            if (!AdSystem.IsAdAvailable(AdId))
            {
                AdSystem.Preload(AdId);
                GameEvent.Send(EventDefine.Event_ScrapTip, "广告加载中，稍后再试");
                return (false, "ad", 0);
            }
            bool rewarded = await AdSystem.ShowRewardedAdAsync(AdId);
            // 超时后可能已退出或切关；迟到奖励不能作用于另一局。
            if (_isDestroyed || version != _levelVersion || _corePlayGamePlay == null ||
                round != _corePlayGamePlay.Scrap || (round == null && !_corePlayGamePlay.IsGameRunning))
                return (false, "stale", 0);
            if (!rewarded)
                GameEvent.Send(EventDefine.Event_ScrapTip, LocalizationHelper.GetLocalText(LanguageKey.game_tips5));
            return (rewarded, "ad", 0);
        }

        // ================ 显示刷新 ================

        /// <summary>道具数量变化回调</summary>
        private void OnPropCountChanged(PropType propType, int newCount)
        {
            // 金币变化或自身数量变化都需刷新（金币影响金币节点显示）
            if (propType == _propType || propType == PropType.Coin)
            {
                RefreshDisplay();
            }
        }

        private void RefreshDes()
        {
                _des.text = Tool == ScrapTool.Remove ? "移除" : Tool == ScrapTool.Collect ? "凑齐" : "打乱";
        }

        /// <summary>刷新数量/金币/广告三档显示与按钮置灰</summary>
        private void RefreshDisplay()
        {
            if (_isDestroyed || OwnerWindow?.IsOpen != true) return;
            bool hasCount = PropDefine.IsPropAvailable(_propType);
            bool hasCoin = PropDefine.CoinCount >= CoinCost;
            bool hasAd = AdSystem.IsAdAvailable(AdId);
            bool loading = AdSystem.IsLoading(AdId);
            SetActive(_adLoading, loading);
            SetActive(_adComplete, !loading);

            bool canUse;
            if (hasCount)
            {
                // 数量优先：显示数量，隐藏金币/广告
                SetActive(_countRoot, true);
                if (_countText != null) _countText.text = PropDefine.GetPropCount(_propType).ToString();
                SetActive(_coinRoot, false);
                SetActive(_adRoot, false);
                canUse = true;
            }
            else if (hasCoin)
            {
                // 金币替代：隐藏数量，显示金币节点
                SetActive(_countRoot, false);
                SetActive(_coinRoot, true);
                if (_coinText != null) _coinText.text = CoinCost.ToString();
                SetActive(_adRoot, false);
                canUse = true;
            }
            else
            {
                // 广告替代：隐藏数量/金币，显示广告
                SetActive(_countRoot, false);
                SetActive(_coinRoot, false);
                SetActive(_adRoot, true);
                canUse = hasAd || (!loading && !AdSystem.IsBusy(AdId));
            }

            ApplyAvailability(canUse);
        }

        protected override void OnUpdate()
        {
            if (_adLoading != null && _adLoading.gameObject.activeInHierarchy)
                _adLoading.Rotate(0, 0, -270f * Time.unscaledDeltaTime);
        }

        private void ApplyAvailability(bool canUse)
        {
            Color displayColor = canUse ? Color.white : Color.gray;
            if (_backgroundImage != null) _backgroundImage.color = displayColor;
            if (_iconImage != null) _iconImage.color = displayColor;
            if (_propButton != null) _propButton.Interactable = canUse;
        }

        /// <summary>安全切换节点显隐（节点可能未在 Prefab 配置）</summary>
        private void SetActive(Component comp, bool active)
        {
            if (comp != null && comp.gameObject != null)
            {
                comp.gameObject.SetActive(active);
            }
        }

        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        private void DebugLog(string msg)
        {
            Log.Info($"[CorePlayPropWidget] {msg}");
        }

        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        private void DebugLogError(string msg)
        {
            Log.Error($"[CorePlayPropWidget] {msg}");
        }
    }
}
