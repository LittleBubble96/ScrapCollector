using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Cysharp.Threading.Tasks;
using GameConfig;
using GameLogic.Data;
using GameLogic.GamePlay;
using GameLogic.GamePlay.CorePlay;
using GameLogic.GamePlay.CorePlay.View;
using TEngine;
using UnityEngine;
using UnityEngine.EventSystems;
using YooAsset;
using Object = UnityEngine.Object;

namespace GameLogic
{
    public class GameManager : Singleton<GameManager>
    {
        private CorePlayView _corePlayView;
        // 预加载句柄持有到模块释放。主页首帧之后才预建局内窗口。
        private readonly Dictionary<string, AssetHandle> _uiPreloadHandles = new Dictionary<string, AssetHandle>();
        // One handle per element for the lifetime of the gameplay views.
        private readonly Dictionary<int, AssetHandle> _scrapSprites = new Dictionary<int, AssetHandle>();
        internal double BoardPreloadStartedAt { get; private set; }
        internal double EntryViewWait { get; private set; }
        private bool _released;
        private const int FinishDelayMilliseconds = 700;
        private CancellationTokenSource _finishDelayCancellation;
        private bool _isStartingLevel;
        private bool _leavingRound;
        internal double EntryStartedAt { get; private set; }

        private GameCacheManager _cacheManager;
        public CorePlayGamePlay CurrentGamePlay { get; private set; }
        
        //当前视图
        public CorePlayView CurrentView => _corePlayView;

        private CorePlayGamePlay _corePlayGamePlay;

        // ================ Unity 生命周期 ================

        protected override void OnInit()
        {
            base.OnInit();
            CreateAppPauseBridge();
        }
        
        
        public UniTask InitMgr()
        {
            InitModules();
            _cacheManager?.Load();

            BoardPreloadStartedAt = Time.realtimeSinceStartupAsDouble;
            PreloadGameplayUI();
            var saved = Collection.board?.elements;
            if (saved != null)
            {
                foreach (int id in saved)
                {
                    if (_scrapSprites.ContainsKey(id)) continue;
                    try { RequestScrapSprite(id); }
                    catch (Exception e) { Log.Warning($"[Scrap] Sprite preload {id}: {e.Message}"); }
                }
            }
            return UniTask.CompletedTask;
        }

        internal AssetHandle RequestScrapSprite(int id)
        {
            if (_released) throw new ObjectDisposedException(nameof(GameManager));
            if (_scrapSprites.TryGetValue(id, out var existing))
            {
                if (existing.IsValid && existing.Status != EOperationStatus.Failed) return existing;
                _scrapSprites.Remove(id);
                existing.Dispose();
            }
            string name = ConfigSystem.Instance.Tables.TbScrapElement.Get(id).ResourceName;
            var handle = GameModule.Resource.LoadAssetAsyncHandle<Sprite>(name);
            _scrapSprites.Add(id, handle);
            return handle;
        }

        private void PreloadUIAsset(string location)
        {
            if (_released) return;
            if (_uiPreloadHandles.TryGetValue(location, out var existing))
            {
                if (existing.Status != EOperationStatus.Failed) return;
                existing.Dispose();
                _uiPreloadHandles.Remove(location);
            }
            try
            {
                _uiPreloadHandles.Add(location, GameModule.Resource.LoadAssetAsyncHandle<GameObject>(location));
            }
            catch (Exception exception)
            {
                // 预加载是可选优化；失败时仍由正式打开窗口的流程加载。
                Log.Warning($"[GameManager] UI 预加载未启动: {location}, {exception.Message}");
            }
        }

        private void PreloadGameplayUI()
        {
            PreloadUIAsset("UICorePlay");
            PreloadUIAsset("GameViewRoot");
        }


        /// <summary>创建 MonoBehaviour 桥接，监听 Unity OnApplicationPause 并转发</summary>
        private void CreateAppPauseBridge()
        {
            var go = new GameObject("[GameManagerBridge]");
            Object.DontDestroyOnLoad(go);
            go.hideFlags = HideFlags.HideAndDontSave;
            var bridge = go.AddComponent<AppPauseBridge>();
            bridge.OnAppPause += HandleAppPause;
            bridge.OnAppQuit += HandleAppQuit;
        }

        private void HandleAppPause(bool pauseStatus)
        {
            BiMgr.SetPaused(pauseStatus);
            if (pauseStatus)
            {
                SaveGameProgress();
            }
        }

        private void HandleAppQuit()
        {
            SaveGameProgress();
        }

        /// <summary>Monobehaviour 桥接：将 Unity OnApplicationPause / OnApplicationQuit 转发给 GameManager</summary>
        private class AppPauseBridge : MonoBehaviour
        {
            public event Action<bool> OnAppPause;
            public event Action OnAppQuit;

            private void OnApplicationQuit()
            {
                OnAppQuit?.Invoke();
            }

            private void OnApplicationPause(bool pauseStatus)
            {
                OnAppPause?.Invoke(pauseStatus);
            }
        }
        
        // ================ 初始化 ================

        private void InitModules()
        {
            _cacheManager = new GameCacheManager();

            _corePlayGamePlay = new CorePlayGamePlay();
            CurrentGamePlay = _corePlayGamePlay;


            // 绑定全局通关事件 → 自动存档 + 弹出结算
            GameEvent.AddEventListener<int>(EventDefine.Event_LevelCompleted, OnLevelCompleted);

            Log.Info("[GameManager] 所有模块初始化完成");
        }

        // ================ 启动玩法 ================

        public CollectionData Collection => _cacheManager.CacheData.collection;
        public bool ChangingOrder => _isStartingLevel || _leavingRound;
        public UniTask StartOrder(int id)
        {
            if (id <= 0 || Collection.HasRewards || Collection.orderOffers == null || Array.IndexOf(Collection.orderOffers, id) < 0)
                return UniTask.CompletedTask;
            return StartCorePlay(id, "order");
        }

        public UniTask ResumeGame()
        {
            if (Collection.activeOrder <= 0 || Collection.HasRewards)
                return UniTask.CompletedTask;
            return StartCorePlay(Collection.activeOrder, "resume");
        }

        private async UniTask StartCorePlay(int levelId, string entry)
        {
            if (ChangingOrder) return;
            EntryStartedAt = Time.realtimeSinceStartupAsDouble;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            EntryPerf.Begin(entry, EntryStartedAt);
#endif
            if (ConfigSystem.Instance.Tables.TbOrder.GetOrDefault(levelId) == null) return;
            // 订单 ID 对应具体订单。选单确认一律新开，只有主页继续游戏才读取旧局。
            int previousOrder = Collection.activeOrder;
            var previousBoard = Collection.board;
            bool charge = entry != "resume";
            if (charge)
                using (EntryPerf.Sample(EntryPerf.Stage.EnergySync)) EnergySystem.Sync();
            int cost = charge ? ConfigSystem.Instance.Tables.TbRule.Get(1).Cost : 0;
            if (cost > PropDefine.Energy) return;
            _isStartingLevel = true;
            try
            {
                using (EntryPerf.Sample(EntryPerf.Stage.Preload))
                    PreloadGameplayUI();
                double viewStart = Time.realtimeSinceStartupAsDouble;
                await EnsureViewAsync();
                EntryViewWait = Time.realtimeSinceStartupAsDouble - viewStart;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                EntryPerf.ViewWait = EntryViewWait;
#endif
                if (_released) return;
                using (EntryPerf.Sample(EntryPerf.Stage.InitView))
                {
                    _corePlayView.gameObject.SetActive(true);
                    _corePlayView.Initialize(CurrentGamePlay);
                }
                if (charge)
                {
                    using (EntryPerf.Sample(EntryPerf.Stage.Charge))
                        if (!EnergySystem.Change(-cost, publish: false)) return;
                    Collection.activeOrder = levelId;
                    Collection.board = null;
                }
                bool started = false;
                try { started = TryLoadPlayableLevel(levelId, entry); }
                finally
                {
                    if (!started && charge)
                    {
                        EnergySystem.Change(cost, publish: false);
                        Collection.activeOrder = previousOrder;
                        Collection.board = previousBoard;
                        _cacheManager.Save();
                    }
                }
                if (!started) return;
                _corePlayView.OnEnterGameAnim();
                if (charge) EnergySystem.Publish();

                Log.Info($"[GameManager] CorePlay 启动，当前关卡: {levelId}");
                var home = await GameModule.UI.GetUIAsyncAwait<UIHome>();
                home?.ExitAds();
                try
                {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                    double uiStart = Time.realtimeSinceStartupAsDouble;
#endif
                    await GameModule.UI.ShowUIAsyncAwait<UICorePlay>();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                    EntryPerf.UIWait = Time.realtimeSinceStartupAsDouble - uiStart;
#endif
                    GameModule.UI.HideUI<UIHome>();
                }
                catch (Exception e)
                {
                    TEngine.Log.Error(e);
                    GameModule.UI.DestroyUI<UICorePlay>();
                    EndRound();
                    GameModule.UI.ShowUIAsync<UIHome>();
                }
                
                
            }
            finally
            {
                _isStartingLevel = false;
            }
        }

        private bool TryLoadPlayableLevel(int levelId, string entry)
        {
            bool loaded =
                    _corePlayGamePlay.BeginOrder(Collection, entry);
            if (!loaded) return false;
            if (entry == "order")
                using (EntryPerf.Sample(EntryPerf.Stage.ReplaceOrder)) Collection.ReplaceAccepted(ConfigSystem.Instance.Tables, levelId);
            // A complete resume changes neither energy nor orders. Keep pending gameplay saves queued.
            if (!_corePlayGamePlay.IsGameOver() && (entry != "resume" || Collection.board?.poses == null))
                using (EntryPerf.Sample(EntryPerf.Stage.SaveGame)) SaveGameProgress();
            return true;
        }
        
        private UniTaskCompletionSource<CorePlayView> _creatingView;

        internal async UniTask WarmBoardAsync()
        {
            await UniTask.NextFrame();
            if (_released || _isStartingLevel || CurrentGamePlay?.IsGameRunning == true) return;
            try
            {
                WarmCoreWindowAsync().Forget();
                await EnsureViewAsync();
                if (!_released && !_isStartingLevel) await _corePlayView.ScrapView.WarmAsync();
            }
            catch (Exception e)
            {
                Log.Warning($"[Scrap] 预热中断，进关时按需加载: {e.Message}");
            }
        }

        private async UniTask WarmCoreWindowAsync()
        {
            if (!_uiPreloadHandles.TryGetValue(nameof(UICorePlay), out var handle)) return;
            try
            {
                // 避开首页淡入和启动遮罩，快速接单时让正常打开流程接管。
                while (!_released && !ChangingOrder && !handle.IsDone && GameModule.UI.HasWindow<UIHome>())
                    await UniTask.NextFrame();
                if (_released || ChangingOrder || handle.Status != EOperationStatus.Succeed) return;
                var home = await GameModule.UI.GetUIAsyncAwait<UIHome>();
                while (!_released && !ChangingOrder && home != null && home.IsOpen && home.IsAnimating)
                    await UniTask.NextFrame();
                if (_released || ChangingOrder || home == null || !home.Visible || GameModule.UI.HasWindow<UICorePlay>()) return;
                using (EntryPerf.Sample(EntryPerf.Stage.WarmUI))
                    GameModule.UI.WarmWindow<UICorePlay>(handle.AssetObject as GameObject);
            }
            catch (Exception e)
            {
                Log.Warning($"[Scrap] 局内窗口预热失败，进局时按需创建: {e.Message}");
            }
        }

        // 主界面和快速进关共用同一次实例化，进关无需等对象池填满。
        private async UniTask EnsureViewAsync()
        {
            if (_corePlayView != null) return;
            if (_creatingView != null)
            {
                await _creatingView.Task;
                return;
            }
            var pending = _creatingView = new UniTaskCompletionSource<CorePlayView>();
            var go = new GameObject("CorePlayView");
            try
            {
                var view = go.AddComponent<CorePlayView>();
                await view.OnCreateAsync();
                if (view.ScrapView == null || _released) throw new InvalidOperationException("GameViewRoot unavailable");
                // 初始化时需要读取激活状态下的 Renderer.bounds，完成后再隐藏预热视图。
                go.SetActive(false);
                _corePlayView = view;
                pending.TrySetResult(view);
            }
            catch (Exception e)
            {
                Object.Destroy(go);
                pending.TrySetException(e);
                throw;
            }
            finally { _creatingView = null; }
        }

        // ================ 通关处理 ================
        private void OnLevelCompleted(int levelId)
        {
            if (Collection.activeOrder > 0)
            {
                if (_corePlayGamePlay.Scrap?.State != ScrapRoundState.Won) return;
                Collection.Complete(ConfigSystem.Instance.Tables, _cacheManager.CacheData.gamePropData, _corePlayGamePlay.Scrap.PickedBoxes);
                _cacheManager.Save();
                ShowFinishAfterAnimationAsync().Forget();
                return;

            }
        }

        private async UniTask ShowFinishAfterAnimationAsync()
        {
            if (_finishDelayCancellation != null) return;
            var cancellation = _finishDelayCancellation = new CancellationTokenSource();
            var eventSystem = EventSystem.current;
            bool restoreEventSystem = eventSystem != null && eventSystem.enabled;
            using (UIInteractionLock.Acquire())
            {
                // 同时拦截普通 Button 等未接入交互锁的 UI 输入。
                if (restoreEventSystem) eventSystem.enabled = false;
                try
                {
                    await UniTask.Delay(FinishDelayMilliseconds, ignoreTimeScale: true,
                        cancellationToken: cancellation.Token);
                    var coreUI = await GameModule.UI.GetUIAsyncAwait<UICorePlay>(cancellation.Token);
                    if (Collection.pendingSummary)
                    {
                        // 仅显示结算弹层，选择去向后再释放棋盘。
                        coreUI?.ExitAds();
                        await GameModule.UI.ShowUIAsyncAwait<UIHome>(UIHome.Overlay.OrderSummary);
                    }
                }
                catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
                {
                    // 返回主页或释放管理器时取消等待，不再弹出旧关卡结算。
                }
                finally
                {
                    if (restoreEventSystem && eventSystem != null) eventSystem.enabled = true;
                    if (ReferenceEquals(_finishDelayCancellation, cancellation))
                        _finishDelayCancellation = null;
                    cancellation.Dispose();
                }
            }
        }

        internal bool TryReviveScrapRound(ScrapRound round, bool payCoins)
        {
            var view = CurrentView?.ScrapView;
            if (round == null || round != _corePlayGamePlay.Scrap || round.State != ScrapRoundState.Full ||
                view == null || !view.CanUseTool(round, ScrapTool.Remove) || Collection.board == null) return false;
            if (payCoins && PropDefine.CoinCount < GameDefine.PropTipCoinCost) return false;

            // 移除会立即更新槽位。沿用上次落定的桶内坐标，让动画中断也能恢复。
            var poses = Collection.board.poses;
            view.UseTool(ScrapTool.Remove);
            Collection.board = round.Snapshot(poses);
            // 金币接口会保存整份存档，盘面和余额在同一次写入生效。
            if (payCoins) PropDefine.UseCoin(GameDefine.PropTipCoinCost, "scrap_revive");
            else _cacheManager.Save();
            return true;
        }

        public void RetryScrapRound()
        {
            if (ChangingOrder || _corePlayGamePlay.Scrap?.State != ScrapRoundState.Full || PropDefine.Energy <= 0) return;
            EntryStartedAt = Time.realtimeSinceStartupAsDouble;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            EntryPerf.Begin("retry", EntryStartedAt);
#endif
            EntryViewWait = 0;
            var previous = Collection.board;
            Collection.board = null;
            if (TryLoadPlayableLevel(_corePlayGamePlay.CurrentLevelId, "retry"))
            {
                PropDefine.ChangeEnergy(-1);
                GameModule.UI.ShowUIAsync<UICorePlay>();
            }
            else Collection.board = previous;
        }

        /// <summary>返回主界面</summary>
        public void ReturnToHome() => LeaveRound(false);

        internal void ReturnToOrders() => LeaveRound(true);

        private void LeaveRound(bool showOrders)
        {
            if (ChangingOrder || _released) return;
            LeaveRoundAsync(showOrders).Forget();
        }

        private async UniTask LeaveRoundAsync(bool showOrders)
        {
            _leavingRound = true;
            var events = EventSystem.current;
            bool restore = events != null && events.enabled;
            using var interaction = UIInteractionLock.Acquire();
            try
            {
                if (restore) events.enabled = false;
                var core = await GameModule.UI.GetUIAsyncAwait<UICorePlay>();
                core?.ExitAds();
                // 缓存的主页也要完成刷新和淡入，才能撤掉旧盘面。
                var home = await GameModule.UI.ShowUIAsyncAwait<UIHome>(showOrders);
                float deadline = Time.realtimeSinceStartup + 2f;
                while (!_released && home.IsOpen && home.IsAnimating && Time.realtimeSinceStartup < deadline)
                    await UniTask.NextFrame();
                if (_released) return;
                if (!home.Visible || home.IsAnimating)
                    throw new InvalidOperationException("UIHome did not become visible");
                EndRound();
            }
            catch (Exception e)
            {
                TEngine.Log.Error(e);
                if (_released || CurrentView == null || !GameModule.UI.HasWindow<UICorePlay>()) return;
                GameModule.UI.DestroyUI<UIHome>();
                GameModule.UI.ShowUIAsync<UICorePlay>();
            }
            finally
            {
                if (restore && events != null) events.enabled = true;
                _leavingRound = false;
            }
        }

        internal void EndRound()
        {
            _finishDelayCancellation?.Cancel();
            BiMgr.LeaveLevelForHome(_corePlayGamePlay.CompletedGroupCount);
            SaveGameProgress();

            _corePlayView?.OnEndGameAnim();
            CurrentGamePlay?.EndGame();
            
            GameModule.UI.CloseUI<UICorePlay>();
            
            
        }

        // ================ 存档管理 ================


        public void SaveGameProgress()
        {
            if (_corePlayGamePlay == null || _cacheManager == null) return;

            _cacheManager.Save();
        }

        protected override void OnRelease()
        {
            _released = true;
            if (_corePlayView != null) Object.Destroy(_corePlayView.gameObject);
            foreach (var handle in _uiPreloadHandles.Values) handle.Dispose();
            _uiPreloadHandles.Clear();
            foreach (var handle in _scrapSprites.Values) handle.Dispose();
            _scrapSprites.Clear();
            _finishDelayCancellation?.Cancel();
            GameEvent.RemoveEventListener<int>(EventDefine.Event_LevelCompleted, OnLevelCompleted);
            base.OnRelease();
        }

        // ================ 公共接口 ================

        public GameCacheManager CacheManager => _cacheManager;
    }
}
