using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.Rendering;
using UnityEditorInternal;
using UnityEngine;

namespace AssetCourse.Stage03.Editor
{
    public enum Scenario { Quiz, Shop, Variants, Rewards }

    /// <summary>一次打包里需要给学员看的信息。</summary>
    [Serializable]
    public class BuildRecord
    {
        [Serializable]
        public class Entry
        {
            public string file, path, type;
            public long size;
        }

        public List<Entry> entries = new();
        public List<string> variants = new();
        public bool streamingAssetsCopied;
        public bool gemRewardKept;
        public float seconds;

        public bool Contains(string path) => entries.Any(e => e.path == path);
        public long SizeOf(string pathPrefix) => entries.Where(e => e.path.StartsWith(pathPrefix)).Sum(e => e.size);
    }

    /// <summary>真实打包一个小场景，并保存报告。不会改动 Scene List，用到的 Player 设置打完就还原。</summary>
    public static class LabBuild
    {
        const string k_Output = "Build/AssetCourse/Stage03";
        const string k_Cache = "Library/AssetCourse/Stage03";
        const string k_StreamingFolder = "Assets/StreamingAssets";
        const string k_StreamingFile = "AssetCourseStage03.txt";

        public static string ExePath(Scenario s) => $"{k_Output}/{s}/Lab.exe";
        static string RecordPath(Scenario s) => $"{k_Cache}/{s}.json";
        static string ReportPath(Scenario s) => $"{k_Cache}/{s}.buildreport";

        public static BuildRecord Load(Scenario s) =>
            File.Exists(RecordPath(s)) ? JsonUtility.FromJson<BuildRecord>(File.ReadAllText(RecordPath(s))) : null;

        /// <summary>上次打包的原始 BuildReport，给实验 6 的代码使用。</summary>
        public static BuildReport LoadReport(Scenario s) =>
            File.Exists(ReportPath(s)) ? InternalEditorUtility.LoadSerializedFileAndForget(ReportPath(s)).OfType<BuildReport>().FirstOrDefault() : null;

        public static BuildRecord Run(Scenario scenario)
        {
            var target = NamedBuildTarget.Standalone;
            var backend = PlayerSettings.GetScriptingBackend(target);
            var stripping = PlayerSettings.GetManagedStrippingLevel(target);
            var createdStreaming = false;
            try
            {
                // CoreCLR 不用转 C++，打包快很多；裁剪级别固定为 High，让实验 5 的现象稳定。
                PlayerSettings.SetScriptingBackend(target, ScriptingImplementation.CoreCLR);
                PlayerSettings.SetManagedStrippingLevel(target, ManagedStrippingLevel.High);
                if (scenario == Scenario.Quiz)
                    createdStreaming = CreateStreamingAsset();

                var report = Build(scenario, BuildOptions.None);
                // 数据没有变化时 Unity 会跳过这一步，报告里也就没有资源列表，沿用上次保存的即可。
                if (report.packedAssets.Length == 0 && !File.Exists(ReportPath(scenario)))
                    report = Build(scenario, BuildOptions.CleanBuildCache);

                return Save(scenario, report);
            }
            finally
            {
                PlayerSettings.SetScriptingBackend(target, backend);
                PlayerSettings.SetManagedStrippingLevel(target, stripping);
                if (createdStreaming)
                    AssetDatabase.DeleteAsset(k_StreamingFolder);
                AssetDatabase.SaveAssets(); // 打包过程会把临时设置写进 ProjectSettings，这里写回原值
            }
        }

        static BuildReport Build(Scenario scenario, BuildOptions extra)
        {
            VariantRecorder.Variants.Clear();
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { $"{Stage03Lab.Space.Work}/{scenario}.unity" },
                locationPathName = ExePath(scenario),
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.DetailedBuildReport | extra
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException("打包失败，请看 Console 里的第一条红色错误。");
            return report;
        }

        static BuildRecord Save(Scenario scenario, BuildReport report)
        {
            Directory.CreateDirectory(k_Cache);
            var record = Load(scenario) ?? new BuildRecord();
            record.seconds = (float)report.summary.totalTime.TotalSeconds;
            if (report.packedAssets.Length > 0)
            {
                record.entries = report.packedAssets
                    .SelectMany(file => file.contents.Select(c => (file: file.shortPath, c)))
                    .GroupBy(x => (x.file, path: x.c.sourceAssetPath, type: x.c.type?.Name ?? "?"))
                    .Select(g => new BuildRecord.Entry { file = g.Key.file, path = g.Key.path, type = g.Key.type, size = g.Sum(x => (long)x.c.packedSize) })
                    .OrderByDescending(e => e.size).ToList();
                File.Copy("Library/LastBuild.buildreport", ReportPath(scenario), true); // Unity 每次打包都会写这个文件
            }
            if (VariantRecorder.Variants.Count > 0)
                record.variants = VariantRecorder.Variants.OrderBy(v => v.Length).ThenBy(v => v).ToList();

            var folder = $"{k_Output}/{scenario}";
            record.streamingAssetsCopied = File.Exists($"{folder}/Lab_Data/StreamingAssets/{k_StreamingFile}");
            var dll = Directory.GetFiles(folder, "AssetCourse.Stage03.dll", SearchOption.AllDirectories).FirstOrDefault();
            record.gemRewardKept = dll != null && Encoding.UTF8.GetString(File.ReadAllBytes(dll)).Contains("\0GemReward\0");

            File.WriteAllText(RecordPath(scenario), JsonUtility.ToJson(record));
            return record;
        }

        static bool CreateStreamingAsset()
        {
            if (AssetDatabase.IsValidFolder(k_StreamingFolder))
                return false; // 项目里已经有了，不动别人的目录
            AssetDatabase.CreateFolder("Assets", "StreamingAssets");
            File.WriteAllText($"{k_StreamingFolder}/{k_StreamingFile}", "没有任何东西引用我");
            AssetDatabase.Refresh();
            return true;
        }
    }

    /// <summary>记录本阶段的 shader 有哪些 variant 真的进了包。</summary>
    [NoAutoStaticsCleanup] // 每次打包前由 LabBuild 清空
    class VariantRecorder : IPreprocessShaders
    {
        public static readonly HashSet<string> Variants = new();

        public int callbackOrder => int.MaxValue; // 等别的裁剪都做完再记录

        public void OnProcessShader(Shader shader, ShaderSnippetData snippet, IList<ShaderCompilerData> data)
        {
            if (shader.name != Stage03Lab.ShaderName || snippet.shaderType != ShaderType.Fragment)
                return;
            foreach (var item in data)
            {
                var keywords = item.shaderKeywordSet.GetShaderKeywords().Select(k => k.name).Where(Stage03Lab.ShaderKeywords.Contains).OrderBy(k => k).ToArray();
                Variants.Add(keywords.Length == 0 ? "（全部关闭）" : string.Join(" ", keywords));
            }
        }
    }
}
