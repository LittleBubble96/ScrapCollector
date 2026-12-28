using System;
using System.Globalization;
using System.Text;

namespace GameSDK
{
    public enum LevelReportResult { Success = 1, Enter = 5, Exit = 6, UseProp = 7 }

    /// <summary>微信关卡事件的不可变快照；仅包含已启用的字段与动作。</summary>
    public sealed class LevelReport
    {
        public const string EventId = "10000003";
        public string EventID => EventId;
        public int LevelId { get; }
        public string LevelName { get; }
        public int LevelAction => 1;
        public int Result { get; }
        public int Progress { get; }
        public int GameVersion { get; }
        public int? LevelTime { get; }
        public int? LoginCount { get; }

        public LevelReport(int levelId, string levelName, LevelReportResult result, int progress,
            int gameVersion, int levelTime = 0, int loginCount = 1)
        {
            if (levelId <= 0) throw new ArgumentOutOfRangeException(nameof(levelId));
            if (string.IsNullOrWhiteSpace(levelName)) throw new ArgumentException("关卡名称不能为空", nameof(levelName));
            if (result != LevelReportResult.Success && result != LevelReportResult.Enter &&
                result != LevelReportResult.Exit && result != LevelReportResult.UseProp)
                throw new ArgumentOutOfRangeException(nameof(result));
            LevelId = levelId;
            LevelName = levelName;
            Result = (int)result;
            Progress = Math.Max(0, Math.Min(100, progress));
            GameVersion = Math.Max(0, gameVersion);
            if (result == LevelReportResult.Success) LevelTime = Math.Max(0, levelTime);
            if (result == LevelReportResult.Enter) LoginCount = Math.Max(1, loginCount);
        }

        // 微信固定字段协议。保留数值类型和可选字段，避免首次上报触发反射建模。
        public string ToJson()
        {
            var json = new StringBuilder(180 + LevelName.Length);
            json.Append("{\"eventID\":\"").Append(EventId).Append("\",\"levelID\":")
                .Append(LevelId.ToString(CultureInfo.InvariantCulture)).Append(",\"levelName\":\"");
            foreach (char ch in LevelName)
            {
                switch (ch)
                {
                    case '"': json.Append("\\\""); break;
                    case '\\': json.Append("\\\\"); break;
                    case '\b': json.Append("\\b"); break;
                    case '\f': json.Append("\\f"); break;
                    case '\n': json.Append("\\n"); break;
                    case '\r': json.Append("\\r"); break;
                    case '\t': json.Append("\\t"); break;
                    default:
                        if (ch < ' ' || ch == '\u0085' || ch == '\u2028' || ch == '\u2029')
                            json.Append("\\u").Append(((int)ch).ToString("x4", CultureInfo.InvariantCulture));
                        else json.Append(ch);
                        break;
                }
            }
            json.Append("\",\"levelAction\":").Append(LevelAction.ToString(CultureInfo.InvariantCulture))
                .Append(",\"levelResult\":").Append(Result.ToString(CultureInfo.InvariantCulture))
                .Append(",\"levelProgress\":").Append(Progress.ToString(CultureInfo.InvariantCulture))
                .Append(",\"gameVersion\":").Append(GameVersion.ToString(CultureInfo.InvariantCulture));
            if (LevelTime.HasValue)
                json.Append(",\"levelTime\":").Append(LevelTime.Value.ToString(CultureInfo.InvariantCulture));
            if (LoginCount.HasValue)
                json.Append(",\"loginCount\":").Append(LoginCount.Value.ToString(CultureInfo.InvariantCulture));
            return json.Append('}').ToString();
        }

        /// <summary>major * 10000 + minor * 100 + patch；未知版本为0。</summary>
        public static int EncodeVersion(string value)
        {
            if (!Version.TryParse(value, out var version) || version.Minor > 99 || version.Build > 99) return 0;
            long encoded = (long)version.Major * 10000 + version.Minor * 100 + Math.Max(0, version.Build);
            return encoded <= int.MaxValue ? (int)encoded : 0;
        }
    }
}
