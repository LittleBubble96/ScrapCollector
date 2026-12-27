using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace TEngine
{
    // Prevent direct SDK exports from silently building a player without the staged package.
    public sealed class WechatEmbeddedBuildGuard : IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
#if WEIXINMINIGAME
            if (report.summary.platform != BuildTarget.WebGL || !Settings.UpdateSetting.WechatEmbedResources) return;
            // HybridCLR Generate/All 会先构建临时 Player 来裁剪 AOT DLL，此时还未准备微信包内资源。
            if (IsHybridClrAotBuild(report.summary.outputPath)) return;
            if (!File.Exists("Assets/Resources/EmbeddedYooAssets/DefaultPackage/DefaultPackage.version.bytes"))
                throw new BuildFailedException("微信包内资源尚未准备。请使用 TEngine/Build/一键打包Webgl(Release/Develop)，不要直接使用微信转换面板。恢复CDN模式可关闭 UpdateSetting.WechatEmbedResources。");
#endif
        }

#if WEIXINMINIGAME
        private static bool IsHybridClrAotBuild(string outputPath)
        {
            if (string.IsNullOrEmpty(outputPath)) return false;
            // 与 HybridCLR StripAOTDllCommand 的 WebGL 输出目录精确匹配，避免放行普通脚本构建。
            var project = Directory.GetParent(UnityEngine.Application.dataPath).FullName;
            var expected = Path.Combine(project, "HybridCLRData", "StrippedAOTDllsTempProj", "WebGL");
            var actual = Path.GetFullPath(Path.Combine(project, outputPath))
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            return string.Equals(actual, expected, System.StringComparison.OrdinalIgnoreCase);
        }
#endif
    }
}
