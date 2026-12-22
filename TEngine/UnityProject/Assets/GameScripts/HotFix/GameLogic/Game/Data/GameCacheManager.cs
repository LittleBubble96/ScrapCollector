using GameLogic.GamePlay.CorePlay;
using TEngine;
using UnityEngine;

namespace GameLogic.Data
{
    // Demo 独立存档。订单、棋盘和结算都以 collection 为准。
    public class GameCacheManager
    {
        public GameCacheData CacheData { get; private set; }
        // 旧选关界面只使用会话内状态。
        public CorePlayRestore CorePlayRestore { get; } = new CorePlayRestore();

#if UNITY_EDITOR
        private readonly IReadCacheFileSystem _storage = new WindowReadCacheFileSystem();
#else
        private readonly IReadCacheFileSystem _storage = new WeChatReadCacheFileSystem();
#endif

        public GameCacheManager() => Initialize(new GameCacheData());

        private void Initialize(GameCacheData data)
        {
            data.InitAll();
            CacheData = data;
            CorePlayRestore.InitOrResetData();
        }

        public void Load()
        {
            try
            {
                string json = _storage.ReadCache();
                if (!string.IsNullOrWhiteSpace(json))
                {
                    Initialize(JsonUtility.FromJson<GameCacheData>(json));
                    return;
                }
            }
            catch (System.Exception e)
            {
                Log.Error($"[ScrapDemo] 读取存档失败: {e.Message}");
            }
            Initialize(new GameCacheData());
        }

        public void Save()
        {
            try
            {
                _storage.WriteCache(JsonUtility.ToJson(CacheData));
            }
            catch (System.Exception e)
            {
                Log.Error($"[ScrapDemo] 写入存档失败: {e.Message}");
            }
        }

        public int RecordLevelEntry() => CorePlayRestore.RecordLevelEntry();

        public void Reset()
        {
            Initialize(new GameCacheData());
            Save();
        }
    }
}
