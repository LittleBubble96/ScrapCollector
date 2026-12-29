using System.IO;
using UnityEngine;

namespace GameLogic
{
    public class WindowReadCacheFileSystem : IReadCacheFileSystem
    {
        private const string SaveFileName = "scrap_orders_demo_v1.json";

        public string ReadCache()
        {
            string filePath = GetSaveFilePath();
            if (File.Exists(filePath))
            {
                return File.ReadAllText(filePath);
            }
            return null;
        }

        public void WriteCache(string cacheJson)
        {
            string filePath = GetSaveFilePath();
            File.WriteAllText(filePath, cacheJson);
        }

        /// <summary>获取存档文件路径</summary>
        private string GetSaveFilePath()
        {
            return Path.Combine(Application.persistentDataPath, SaveFileName);
        }
    }
}
