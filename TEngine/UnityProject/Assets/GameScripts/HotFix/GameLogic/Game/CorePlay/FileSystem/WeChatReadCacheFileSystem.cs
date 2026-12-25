using WeChatWASM;

namespace GameLogic
{
    public class WeChatReadCacheFileSystem : IReadCacheFileSystem
    {
        private readonly string _gameKey = "scrap_orders_demo_v1";
        
        public string ReadCache()
        {
            return WXBase.StorageGetStringSync(_gameKey , "");
        }

        public void WriteCache(string cacheJson)
        {
            WXBase.StorageSetStringSync(_gameKey, cacheJson);
        }
    }
}
