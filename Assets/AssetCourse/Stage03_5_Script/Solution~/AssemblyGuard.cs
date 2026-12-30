using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace AssetCourse.Stage035.Editor
{
    /// <summary>实验 7 的参考答案：每次打包后，找出哪些程序集突然变大了。</summary>
    public class AssemblyGuard : IPostprocessBuildWithReport
    {
        // ==================== API 清单 ====================
        // 每一组解决一件事，从中选合适的，也有用不上的。
        //
        // 【1】读字典（名字 -> 大小）
        //   foreach (var (name, size) in after)              遍历每一项
        //   before.TryGetValue(name, out var old)            找不到时返回 false，old 为 0
        //   before.ContainsKey(name)                         只问有没有
        //   before.GetValueOrDefault(name)                   找不到时得到 0
        //
        // 【2】筛选、排序、取出结果（LINQ）
        //   .Where(x => 条件)                                 只保留符合条件的
        //   .OrderBy(x => 值) / .OrderByDescending(x => 值)   从小到大 / 从大到小
        //   .Select(x => (x.Key, x.Value))                   变成别的形式
        //   .ToList()                                        变成 List
        //
        // 【3】读 DLL 文件
        //   Directory.GetFiles(folder, "*.dll")              目录里的所有 DLL
        //   Path.GetFileNameWithoutExtension(path)           "x/A.dll" -> "A"
        //   new FileInfo(path).Length                        文件大小，字节
        // ==================================================

        const long k_Limit = 20 * 1024;
        const string k_LastSizes = "Library/AssetCourse/Stage03_5/LastAssemblySizes.txt";

        public int callbackOrder => 0;

        // 这部分已经写好，完成 FindGrown 后就会生效。
        public void OnPostprocessBuild(BuildReport report)
        {
            if (!report.summary.outputPath.Replace('\\', '/').Contains(ScriptBuild.Output))
                return; // 只管本阶段的打包，不影响别的

            var after = Directory.GetFiles("Library/PlayerScriptAssemblies", "*.dll").ToDictionary(Path.GetFileNameWithoutExtension, f => new FileInfo(f).Length);
            if (File.Exists(k_LastSizes))
            {
                var before = File.ReadAllLines(k_LastSizes).Select(l => l.Split('\t')).ToDictionary(p => p[0], p => long.Parse(p[1]));
                var grown = FindGrown(before, after, k_Limit);
                if (grown.Count > 0)
                    Debug.LogWarning($"[程序集体积] 比上次多了 {k_Limit / 1024} KB 以上：\n" + string.Join("\n", grown));
            }

            Directory.CreateDirectory(Path.GetDirectoryName(k_LastSizes));
            File.WriteAllLines(k_LastSizes, after.Select(p => $"{p.Key}\t{p.Value}"));
        }

        /// <param name="before">上一次：程序集名 -> 字节数</param>
        /// <param name="after">这一次：程序集名 -> 字节数</param>
        /// <param name="limit">允许增长的字节数</param>
        /// <returns>增长超过上限的程序集名，增长最多的排在最前</returns>
        public static List<string> FindGrown(Dictionary<string, long> before, Dictionary<string, long> after, long limit)
        {
            // 新增的程序集在 before 里找不到，当成从 0 开始增长。
            return after
                .Select(p => (name: p.Key, growth: p.Value - before.GetValueOrDefault(p.Key)))
                .Where(x => x.growth > limit)
                .OrderByDescending(x => x.growth)
                .Select(x => x.name)
                .ToList();
        }
    }
}
