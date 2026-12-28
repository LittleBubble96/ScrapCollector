using GameLogic.GamePlay.CorePlay;
using TEngine;
using UnityEngine;

namespace GameLogic.Data
{
    // Demo 独立存档。订单、棋盘和结算都以 collection 为准。
    public class GameCacheManager
    {
        public GameCacheData CacheData { get; private set; }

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

        // 只合并普通拾取。道具交易、退关、暂停等调用 Save 时立即提交最新快照。
        private float _firstDirty, _due;
        internal void QueueBoardSave()
        {
            float now = Time.realtimeSinceStartup;
            if (_due == 0f) _firstDirty = now;
            _due = Mathf.Min(now + .65f, _firstDirty + 2f);
        }

        internal void FlushIfDue()
        {
            if (_due != 0f && Time.realtimeSinceStartup >= _due) Save();
        }

        public void Save()
        {
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            double start = Time.realtimeSinceStartupAsDouble;
#endif
            try
            {
                _storage.WriteCache(JsonUtility.ToJson(CacheData));
                _due = 0f;
#if DEVELOPMENT_BUILD || UNITY_EDITOR
                double ms = (Time.realtimeSinceStartupAsDouble - start) * 1000;
                if (ms >= 4) TEngine.Log.Info($"[ScrapPerf] saveMs={ms:F2}");
#endif
            }
            catch (System.Exception e)
            {
                _due = Time.realtimeSinceStartup + 2f;
                Log.Error($"[ScrapDemo] 写入存档失败: {e.Message}");
            }
        }

        private int _entryCount;
        public int RecordLevelEntry() => ++_entryCount;

        public void Reset()
        {
            Initialize(new GameCacheData());
            Save();
        }
    }
}
