using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace AssetCourse.Stage04.Editor
{
    /// <summary>一个打好的包：大小、依赖和里面的资源。</summary>
    [Serializable]
    public class BundleInfo
    {
        [Serializable]
        public class Item
        {
            public string path;
            public long size;
        }

        public string name;
        public long size;
        public string[] dependencies;
        public List<Item> items = new();
    }

    [Serializable]
    public class BundleSet
    {
        public string folder;
        public List<BundleInfo> bundles = new();

        public long TotalSize => bundles.Sum(b => b.size);
        public IEnumerable<BundleInfo> Containing(string path) => bundles.Where(b => b.items.Any(i => i.path == path));

        /// <summary>要显示某个资源，一共得打开哪些包。</summary>
        public BundleInfo[] NeededFor(string path)
        {
            var home = Containing(path).First();
            return bundles.Where(b => b == home || home.dependencies.Contains(b.name)).ToArray();
        }

        /// <summary>同时存在于多个包里的资源。引擎自带的 Fallback shader 很小，忽略。</summary>
        public (string path, long size, string[] bundles)[] Duplicates() =>
            bundles.SelectMany(b => b.items.Select(i => (b.name, i)))
                .Where(x => !x.i.path.EndsWith(".cs") && !x.i.path.Contains("/Fallback") && (x.i.path.StartsWith("Assets/") || x.i.path.StartsWith("Packages/")))
                .GroupBy(x => x.i.path).Where(g => g.Count() > 1)
                .Select(g => (g.Key, g.Max(x => x.i.size), g.Select(x => x.name).OrderBy(n => n).ToArray()))
                .OrderByDescending(d => d.Item2 * (d.Item3.Length - 1)).ToArray();
    }

    public static class BundleTool
    {
        public const string OutputRoot = "Build/AssetCourse/Stage04";

        public static AssetBundleBuild Bundle(string name, params string[] assets) => new() { assetBundleName = name, assetNames = assets };

        public static BundleSet Build(string setName, AssetBundleBuild[] plan, BuildAssetBundleOptions compression = BuildAssetBundleOptions.ChunkBasedCompression)
        {
            // Unity 会生成一个和输出目录同名的清单包，用户的包不能和它重名。
            if (plan.Any(b => string.Equals(b.assetBundleName, setName, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException($"包名不能叫 {setName}，它和输出目录同名，会与 Unity 自动生成的清单包冲突。");

            AssetBundle.UnloadAllAssetBundles(true);
            var folder = $"{OutputRoot}/{setName}";
            if (Directory.Exists(folder))
                Directory.Delete(folder, true); // 换了方案后，旧包不会被自动删除
            Directory.CreateDirectory(folder);

            var manifest = BuildPipeline.BuildAssetBundles(folder, plan,
                compression | BuildAssetBundleOptions.ForceRebuildAssetBundle, EditorUserBuildSettings.activeBuildTarget);
            if (manifest == null)
                throw new InvalidOperationException("打包失败，请看 Console 里的第一条红色错误。");

            var set = new BundleSet { folder = folder };
            var files = BuildReport.GetLatestReport().packedAssets;
            foreach (var build in plan)
            {
                var info = new BundleInfo
                {
                    name = build.assetBundleName,
                    size = new FileInfo($"{folder}/{build.assetBundleName}").Length,
                    dependencies = manifest.GetAllDependencies(build.assetBundleName)
                };

                // 报告里用的是内部文件名（CAB-xxxx），通过“指定进这个包的资源”反查它对应哪个包。
                var main = files.First(f => !f.shortPath.EndsWith(".resS") && f.contents.Any(c => c.sourceAssetPath == build.assetNames[0]));
                foreach (var group in files.Where(f => f.shortPath == main.shortPath || f.shortPath == main.shortPath + ".resS")
                             .SelectMany(f => f.contents).GroupBy(c => c.sourceAssetPath))
                    info.items.Add(new BundleInfo.Item { path = group.Key, size = group.Sum(c => (long)c.packedSize) });
                info.items = info.items.OrderByDescending(i => i.size).ToList();
                set.bundles.Add(info);
            }

            return set;
        }
    }
}
