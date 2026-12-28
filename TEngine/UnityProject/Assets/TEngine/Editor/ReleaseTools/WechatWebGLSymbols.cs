#if UNITY_2021_2_OR_NEWER && WEIXINMINIGAME && !PLATFORM_WEIXINMINIGAME && !PLATFORM_PLAYABLEADS
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using WeChatWASM;

namespace TEngine
{
    // SDK 根据微信宏寻找 Bee 目录，但标准 Unity 按实际 BuildTarget.WebGL 写入。
    // 在 BuildPlayer 返回给 SDK 之前同步原始符号，保留项目的微信宏。
    public sealed class WechatWebGLSymbols : IPostprocessBuildWithReport
    {
        public int callbackOrder => 1000;

        public void OnPostprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.WebGL || !WXConvertCore.UseIL2CPP) return;

            var config = WXConvertCore.config;
            if (config == null || config.CompileOptions.DevelopBuild ||
                string.IsNullOrEmpty(config.ProjectConf.DST)) return;

            var export = Path.Combine(config.ProjectConf.DST, WXConvertCore.webglDir);
            if (!IsExportPath(report.summary.outputPath, export)) return;

            var project = Directory.GetParent(UnityEngine.Application.dataPath).FullName;
            Sync(Path.Combine(project, "Library", "Bee", "artifacts"), config.CompileOptions.enableRenderThread);
        }

        internal static bool IsExportPath(string output, string export)
        {
            return !string.IsNullOrEmpty(output) && string.Equals(
                Path.GetFullPath(output).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
                Path.GetFullPath(export).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
                StringComparison.OrdinalIgnoreCase);
        }

        internal static void Sync(string artifacts, bool multiThreaded)
        {
            var folder = multiThreaded ? "debug_WebGL_wasm_mt" : "debug_WebGL_wasm";
            var relative = Path.Combine("build", folder, "build.js.symbols");
            var source = Path.Combine(artifacts, "WebGL", relative);
            var target = Path.Combine(artifacts, "WeixinMiniGame", relative);
            if (!File.Exists(source))
                throw new BuildFailedException("微信导出缺少本次 WebGL 原始符号文件，无法生成符号表：" + source);

            Directory.CreateDirectory(Path.GetDirectoryName(target));
            File.Copy(source, target, true);
        }
    }
}
#endif
