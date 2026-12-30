using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Process = System.Diagnostics.Process;
using ProcessStartInfo = System.Diagnostics.ProcessStartInfo;

namespace AssetCourse.Stage035.Editor
{
    /// <summary>一次打包里需要给学员看的信息。</summary>
    [Serializable]
    public class ScriptRecord
    {
        public float seconds;
        public long shippedSize, codeSize;
        public List<string> results = new(); // "名称=结果"，来自真正运行这个包

        public string Result(string title) => results.FirstOrDefault(r => r.StartsWith(title + "="))?.Substring(title.Length + 1);
    }

    /// <summary>用两种 backend 真实打包，把 IL2CPP 每一步的中间产物整理到一起。用到的 Player 设置打完就还原。</summary>
    public static class ScriptBuild
    {
        public const string Output = "Build/AssetCourse/Stage03_5";
        public const string Pipeline = Output + "/Pipeline";
        const string k_Bee = "Library/Bee/artifacts";
        const string k_Backup = "Lab_BackUpThisFolder_ButDontShipItWithYourGame";

        /// <summary>流程里能打开看的几步，按先后排列。</summary>
        public static readonly string[] Steps = { "1_CSharp", "2_Compiled", "3_Stripped", "4_Cpp", "5_Native" };

        public static string Folder(ScriptingImplementation backend) => $"{Output}/{backend}";
        public static string ExePath(ScriptingImplementation backend) => Folder(backend) + "/Lab.exe";
        static string RecordPath(ScriptingImplementation backend) => $"Library/AssetCourse/Stage03_5/{backend}.json";

        public static ScriptRecord Load(ScriptingImplementation backend) =>
            File.Exists(RecordPath(backend)) && File.Exists(ExePath(backend)) ? JsonUtility.FromJson<ScriptRecord>(File.ReadAllText(RecordPath(backend))) : null;

        /// <summary>缺少 IL2CPP 需要的东西时返回说明，都齐了返回 null。</summary>
        public static string MissingTools()
        {
            if (Application.platform != RuntimePlatform.WindowsEditor)
                return "本阶段的打包实验只支持 Windows。";
            var player = BuildPipeline.GetPlaybackEngineDirectory(BuildTarget.StandaloneWindows64, BuildOptions.None);
            if (!Directory.Exists(player + "/Variations/il2cpp"))
                return "没有安装 IL2CPP 模块。在 Unity Hub 的 Installs 里给这个版本添加 Windows Build Support (IL2CPP)。";

            var vswhere = Environment.ExpandEnvironmentVariables(@"%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe");
            const string advice = "没有找到 C++ 编译器。用 Visual Studio Installer 安装“使用 C++ 的桌面开发”。";
            if (!File.Exists(vswhere))
                return advice;
            using var process = Process.Start(new ProcessStartInfo(vswhere, "-products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath")
                { UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true });
            var found = process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            return string.IsNullOrWhiteSpace(found) ? advice : null;
        }

        public static ScriptRecord Run(ScriptingImplementation backend)
        {
            var target = NamedBuildTarget.Standalone;
            var oldBackend = PlayerSettings.GetScriptingBackend(target);
            var oldStripping = PlayerSettings.GetManagedStrippingLevel(target);
            try
            {
                PlayerSettings.SetScriptingBackend(target, backend);
                PlayerSettings.SetManagedStrippingLevel(target, ManagedStrippingLevel.High);
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { Stage035Lab.Space.ScenePath },
                    locationPathName = ExePath(backend),
                    target = BuildTarget.StandaloneWindows64
                });
                if (report.summary.result != BuildResult.Succeeded)
                    throw new BuildFailedException("打包失败，请看 Console 里的第一条红色错误。");

                if (backend == ScriptingImplementation.IL2CPP)
                    CollectPipeline();
                var record = new ScriptRecord { seconds = (float)report.summary.totalTime.TotalSeconds, results = Play(backend) };
                Measure(backend, record);
                Directory.CreateDirectory(Path.GetDirectoryName(RecordPath(backend)));
                File.WriteAllText(RecordPath(backend), JsonUtility.ToJson(record));
                return record;
            }
            finally
            {
                PlayerSettings.SetScriptingBackend(target, oldBackend);
                PlayerSettings.SetManagedStrippingLevel(target, oldStripping);
                AssetDatabase.SaveAssets(); // 打包过程会把临时设置写进 ProjectSettings，这里写回原值
            }
        }

        /// <summary>真正的中间产物散落在 Library/Bee 里，路径带随机目录名。这里只挑出本课程的几个文件，按步骤编号放好。</summary>
        static void CollectPipeline()
        {
            if (Directory.Exists(Pipeline))
                Directory.Delete(Pipeline, true);
            foreach (var step in Steps)
                Directory.CreateDirectory($"{Pipeline}/{step}");

            var source = Stage035Lab.Space.Root + "/Runtime";
            foreach (var file in Directory.GetFiles(source, "*.cs", SearchOption.AllDirectories))
                File.Copy(file, $"{Pipeline}/1_CSharp/{Path.GetFileName(file)}");
            foreach (var dll in Stage035Lab.Assemblies)
            {
                File.Copy($"Library/PlayerScriptAssemblies/{dll}.dll", $"{Pipeline}/2_Compiled/{dll}.dll");
                File.Copy(Newest(k_Bee, "ManagedStripped", dll + ".dll"), $"{Pipeline}/3_Stripped/{dll}.dll");
                File.Copy(Newest(k_Bee, "il2cppOutput", dll + ".cpp"), $"{Pipeline}/4_Cpp/{dll}.cpp");
            }

            var player = Folder(ScriptingImplementation.IL2CPP);
            File.Copy(player + "/GameAssembly.dll", $"{Pipeline}/5_Native/GameAssembly.dll");
            File.Copy(Directory.GetFiles(player, "global-metadata.dat", SearchOption.AllDirectories)[0], $"{Pipeline}/5_Native/global-metadata.dat");

            // Unity 会把全部 C++ 备份到输出目录，有几百 MB；课程用到的已经挑出来了。
            var copies = $"{player}/{k_Backup}/il2cppOutput";
            if (Directory.Exists(copies))
                Directory.Delete(copies, true);
        }

        static string Newest(string root, string folder, string file) =>
            Directory.GetFiles(root, file, SearchOption.AllDirectories).Where(p => p.Replace('\\', '/').Contains($"/{folder}/"))
                .OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault()
            ?? throw new FileNotFoundException($"在 {root} 里找不到 {folder}/**/{file}，这个 Unity 版本的目录结构可能不同。");

        /// <summary>不显示窗口地运行一次，读出每段代码的结果。</summary>
        static List<string> Play(ScriptingImplementation backend)
        {
            var log = Path.GetFullPath($"{Output}/{backend}.log");
            using var process = Process.Start(new ProcessStartInfo(Path.GetFullPath(ExePath(backend)), $"-batchmode -nographics -logFile \"{log}\"") { UseShellExecute = false });
            if (!process.WaitForExit(30000))
                process.Kill();
            const string prefix = "[Stage035] ";
            return File.ReadAllLines(log).Where(l => l.StartsWith(prefix)).Select(l => l.Substring(prefix.Length)).ToList();
        }

        static void Measure(ScriptingImplementation backend, ScriptRecord record)
        {
            foreach (var file in new DirectoryInfo(Folder(backend)).GetFiles("*", SearchOption.AllDirectories))
            {
                var path = file.FullName.Substring(Path.GetFullPath(Folder(backend)).Length).Replace('\\', '/'); // 只看包内路径，输出目录自己也叫 CoreCLR
                if (path.Contains(k_Backup))
                    continue; // 只给开发者用，不发布
                record.shippedSize += file.Length;
                if (path.Contains("/Managed/") || path.Contains("/CoreCLR/") || path.Contains("/il2cpp_data/") || file.Name == "GameAssembly.dll")
                    record.codeSize += file.Length;
            }
        }

        // ---------- 追踪器 ----------

        /// <summary>一个名字在每一步还在不在。返回 null 表示还没有打过 IL2CPP 包。</summary>
        public static bool[] Trace(string name)
        {
            if (!Directory.Exists(Pipeline) || string.IsNullOrWhiteSpace(name))
                return null;
            name = name.Trim().Split('.').Last();
            bool Text(string step) => Directory.GetFiles($"{Pipeline}/{step}").Any(f => System.Text.RegularExpressions.Regex.IsMatch(File.ReadAllText(f), $@"(?<![A-Za-z0-9]){System.Text.RegularExpressions.Regex.Escape(name)}(?![A-Za-z0-9])"));
            bool Dll(string step) => Directory.GetFiles($"{Pipeline}/{step}", "*.dll").Any(f => DllReader.Names(f).Any(n => n == name || n.EndsWith("." + name)));
            return new[] { Text(Steps[0]), Dll(Steps[1]), Dll(Steps[2]), Text(Steps[3]), InMetadata(name) };
        }

        /// <summary>类名、方法名以 UTF-8 存在 global-metadata.dat 里，前后都是 0。</summary>
        public static bool InMetadata(string name) => Holds("global-metadata.dat", "\0" + name + "\0");
        public static bool Holds(string nativeFile, string text)
        {
            var file = $"{Pipeline}/5_Native/{nativeFile}";
            return File.Exists(file) && File.ReadAllBytes(file).AsSpan().IndexOf(Encoding.UTF8.GetBytes(text)) >= 0;
        }

        public static void Clean()
        {
            if (Directory.Exists(Output))
                Directory.Delete(Output, true);
        }
    }
}
