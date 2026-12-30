using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AssetCourse.Common.Editor;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace AssetCourse.Stage04.Editor
{
    /// <summary>各实验的打包和检查。不弹窗，方便自动化验证。</summary>
    [NoAutoStaticsCleanup] // 固定的路径与题目，不会变化
    public static class Stage04Lab
    {
        public const string Root = "Assets/AssetCourse/Stage04_AssetBundle";
        public static readonly CourseWorkspace Space = new(Root, "Stage04.unity");
        public const string LitShader = "Packages/com.unity.render-pipelines.universal/Shaders/Lit.shader";

        public static string W(string file) => Space.Work + "/" + file;

        static LabResult Fail(string message) => new(false, message);
        static LabResult Pass(string message) => new(true, message);
        public static string Kb(long bytes) => $"{bytes / 1024f:0} KB";

        // ---------- 实验 1：包里有什么 ----------

        public static readonly (string label, Func<BundleInfo, bool> actual, string reason)[] ContentQuiz =
        {
            ("Knight.prefab", b => Has(b, W("Knight.prefab")), "明确指定的。"),
            ("它用的材质 M_Knight、M_Metal", b => Has(b, W("M_Knight.mat")) && Has(b, W("M_Metal.mat")), "没指定，但被引用了，自动带进来。"),
            ("材质用的贴图 T_Knight、T_Metal", b => Has(b, W("T_Knight.png")) && Has(b, W("T_Metal.png")), "间接引用同样自动带进来。"),
            ("材质用的 URP Lit shader", b => Has(b, LitShader), "shader 也是资源，而且不小。"),
            ("HeroInfo 组件上填的数值", b => Has(b, W("Knight.prefab")), "它是 prefab 数据的一部分。"),
            ("HeroInfo.cs 的代码", b => b.items.Any(i => i.path.EndsWith("HeroInfo.cs") && i.size > 1024), "包里最多只登记一个类名，代码必须在 Player 里。"),
            ("另一个英雄 Mage.prefab", b => Has(b, W("Mage.prefab")), "没有指定，也没有被引用。"),
        };

        static bool Has(BundleInfo b, string path) => b.items.Any(i => i.path == path);

        public static BundleSet BuildFirst() => BundleTool.Build("First", new[] { BundleTool.Bundle("knight", W("Knight.prefab")) });

        // ---------- 实验 2：依赖 ----------

        /// <summary>两层依赖：knight / mage → materials → textures。</summary>
        public static BundleSet BuildChain() => BundleTool.Build("Chain", new[]
        {
            BundleTool.Bundle("knight", W("Knight.prefab")),
            BundleTool.Bundle("mage", W("Mage.prefab")),
            BundleTool.Bundle("materials", W("M_Knight.mat"), W("M_Mage.mat"), W("M_Metal.mat"), LitShader),
            BundleTool.Bundle("textures", W("T_Knight.png"), W("T_Mage.png"), W("T_Metal.png")),
        });

        /// <summary>在当前场景里显示从包里加载的 Knight，只打开指定的包。不会保存到场景。</summary>
        public static void ShowKnight(params string[] bundles)
        {
            ClearShown();
            var folder = $"{BundleTool.OutputRoot}/Chain";
            if (!File.Exists(folder + "/knight"))
                BuildChain();

            var opened = bundles.ToDictionary(b => b, b => AssetBundle.LoadFromFile($"{folder}/{b}"));
            var instance = Object.Instantiate(opened["knight"].LoadAsset<GameObject>("Knight"));
            instance.name = k_Shown;
            instance.hideFlags = HideFlags.DontSave;
            SceneView.RepaintAll();
        }

        const string k_Shown = "（来自 AssetBundle 的 Knight）";

        public static void ClearShown()
        {
            var shown = GameObject.Find(k_Shown);
            if (shown != null)
                Object.DestroyImmediate(shown);
            AssetBundle.UnloadAllAssetBundles(true);
        }

        public static LabResult CheckLoader()
        {
            ClearShown();
            var set = BuildChain();
            var errors = new List<string>();
            void OnLog(string message, string _, LogType type)
            {
                if (type is LogType.Error or LogType.Exception)
                    errors.Add(message);
            }

            Application.logMessageReceived += OnLog;
            try
            {
                foreach (var (bundle, asset) in new[] { ("knight", "Knight"), ("mage", "Mage"), ("knight", "Knight") })
                {
                    var prefab = BundleLoader.Load<GameObject>(set.folder, bundle, asset);
                    if (errors.Count > 0)
                        return Fail($"加载 {asset} 时 Unity 报错了，通常是同一个包打开了两次：\n{errors[0]}");
                    if (prefab == null)
                        return Fail($"没有加载到 {asset}，返回的是 null。");
                    foreach (var renderer in prefab.GetComponentsInChildren<MeshRenderer>())
                    {
                        if (renderer.sharedMaterial == null)
                            return Fail($"{asset} 加载到了，但 {renderer.name} 的材质是空的：materials 包没有打开。");
                        if (renderer.sharedMaterial.GetTexture("_BaseMap") == null)
                            return Fail($"{asset} 有材质，但 {renderer.sharedMaterial.name} 的贴图是空的：textures 包没有打开。它是“依赖的依赖”。");
                    }
                }

                return Pass("先后加载 Knight、Mage、Knight 都正确，两层依赖和重复打开的问题都处理好了。");
            }
            catch (Exception e)
            {
                return Fail(errors.Count > 0
                    ? $"Unity 先报了错，返回 null，你的代码接着抛出了异常。原因看这一句：\n{errors[0]}"
                    : "你的代码抛出了异常：" + e.Message);
            }
            finally
            {
                Application.logMessageReceived -= OnLog;
                AssetBundle.UnloadAllAssetBundles(true);
            }
        }

        // ---------- 分包方案（实验 3 和实验 7） ----------

        public static BundlePlan Plan => Space.Load<BundlePlan>("BundlePlan.asset");

        public static AssetBundleBuild[] ReadPlan() => Plan.entries
            .Where(e => e.asset != null && !string.IsNullOrWhiteSpace(e.bundle))
            .GroupBy(e => e.bundle.Trim().ToLowerInvariant())
            .Select(g => BundleTool.Bundle(g.Key, g.Select(e => AssetDatabase.GetAssetPath(e.asset)).ToArray())).ToArray();

        static readonly string[] k_Prefabs = { "Knight.prefab", "Mage.prefab", "Archer.prefab", "ShopPage.prefab" };

        static string MissingPrefabs(AssetBundleBuild[] plan)
        {
            var assigned = plan.SelectMany(b => b.assetNames).ToHashSet();
            return string.Join("、", k_Prefabs.Where(p => !assigned.Contains(W(p))));
        }

        public static BundleSet BuildPlan() => BundleTool.Build("Plan", ReadPlan());

        /// <summary>四个游戏里真正关心的数。</summary>
        public static (string label, long value, long limit, bool isSize)[] Measure(BundleSet set)
        {
            long Load(string prefab) => set.NeededFor(W(prefab)).Sum(b => b.size);
            return new[]
            {
                ("包的数量", (long)set.bundles.Count, 6L, false),
                ("全部包的总大小", set.TotalSize, 850L * 1024, true),
                ("只打开商店，要加载", Load("ShopPage.prefab"), 200L * 1024, true),
                ("只显示 Knight，要加载", Load("Knight.prefab"), 520L * 1024, true),
                ("修改 T_Metal 后，玩家要下载", set.Containing(W("T_Metal.png")).Sum(b => b.size), 300L * 1024, true),
            };
        }

        public static LabResult CheckDuplicates(BundleSet set)
        {
            var missing = MissingPrefabs(ReadPlan());
            if (missing != "")
                return Fail($"{missing} 没有放进任何包，游戏里就加载不到了。");

            var duplicates = set.Duplicates();
            return duplicates.Length == 0
                ? Pass($"没有重复资源了，总大小 {Kb(set.TotalSize)}。")
                : Fail($"总大小 {Kb(set.TotalSize)}，还有 {duplicates.Length} 个资源重复：\n" +
                       string.Join("\n", duplicates.Select(d => $"{Path.GetFileName(d.path)}（{Kb(d.size)}）：{string.Join("、", d.bundles)}")));
        }

        public static LabResult CheckDesign(BundleSet set)
        {
            var missing = MissingPrefabs(ReadPlan());
            if (missing != "")
                return Fail($"{missing} 没有放进任何包，游戏里就加载不到了。");
            var over = Measure(set).Where(m => m.value > m.limit).Select(m => m.label).ToArray();
            return over.Length == 0 ? Pass("五项指标全部达标。") : Fail("还没达标：" + string.Join("；", over));
        }

        // ---------- 实验 4：压缩 ----------

        public static (string name, long size, double openMs)[] MeasureCompression()
        {
            var result = new List<(string, long, double)>();
            foreach (var (name, option) in new[]
                     {
                         ("不压缩", BuildAssetBundleOptions.UncompressedAssetBundle),
                         ("LZ4", BuildAssetBundleOptions.ChunkBasedCompression),
                         ("LZMA", BuildAssetBundleOptions.None),
                     })
            {
                var set = BundleTool.Build("Compression", new[] { BundleTool.Bundle("metal", W("M_Metal.mat"), W("T_ShopBoard.png")) }, option);
                var watch = new System.Diagnostics.Stopwatch();
                const int rounds = 10;
                for (var i = -2; i < rounds; i++) // 前两次用来预热，不计入
                {
                    if (i == 0)
                        watch.Reset();
                    watch.Start();
                    var bundle = AssetBundle.LoadFromFile(set.folder + "/metal");
                    watch.Stop();
                    bundle.Unload(true);
                }

                result.Add((name, set.TotalSize, watch.Elapsed.TotalMilliseconds / rounds));
            }

            return result.ToArray();
        }

        // ---------- 实验 5：改动影响哪些包 ----------

        public static readonly (UpdateProbe.Change change, string label, string reason)[] UpdateQuiz =
        {
            (UpdateProbe.Change.Nothing, "什么都不改，重新打包", "输入相同，输出就完全相同。"),
            (UpdateProbe.Change.SharedTexture, "修改共享贴图的内容", "hero 包里只记着“材质在 common 里”，不关心内容。"),
            (UpdateProbe.Change.HeroMaterial, "修改 A 的材质颜色", "M_A 没有指定包，自动进了 hero_a。"),
            (UpdateProbe.Change.RenameSharedTexture, "给共享贴图改名", "资源名存在它所在的包里。"),
            (UpdateProbe.Change.AddToCommon, "往 common 包加一张新图", "hero 包引用的东西没有变。"),
            (UpdateProbe.Change.MoveMaterialOut, "把共享材质从 common 挪到 hero_a", "挪走和挪入的都变；hero_b 记的位置也要跟着改。"),
            (UpdateProbe.Change.RenameBundle, "把 common 包改名", "依赖它的包都记着它的名字。"),
        };

        public static readonly string[] UpdateChoices = { "先猜一下", "都不变", "只有 common", "只有 hero_a", "common 和 hero_a", "三个都变" };

        public static int ToChoice(string[] changed) => string.Join(",", changed) switch
        {
            "" => 1,
            "common" => 2,
            "hero_a" => 3,
            "common,hero_a" => 4,
            "common,hero_a,hero_b" => 5,
            _ => -1
        };

        // ---------- 实验 6：重复资源查找器 ----------

        public static LabResult CheckFinder()
        {
            var plans = new (string name, AssetBundleBuild[] plan)[]
            {
                ("每个英雄一个包，什么都不共享", new[] { BundleTool.Bundle("knight", W("Knight.prefab")), BundleTool.Bundle("mage", W("Mage.prefab")) }),
                ("M_Metal 单独放进 shared 包", new[]
                {
                    BundleTool.Bundle("knight", W("Knight.prefab")), BundleTool.Bundle("mage", W("Mage.prefab")), BundleTool.Bundle("shared", W("M_Metal.mat"))
                }),
                ("M_Metal 和 Lit 都放进 shared 包", new[]
                {
                    BundleTool.Bundle("knight", W("Knight.prefab")), BundleTool.Bundle("mage", W("Mage.prefab")), BundleTool.Bundle("shared", W("M_Metal.mat"), LitShader)
                }),
            };

            for (var i = 0; i < plans.Length; i++)
            {
                var (name, plan) = plans[i];
                // 标准答案来自真实打包的结果，而不是另一段推算代码。
                var expected = BundleTool.Build("Finder" + i, plan).Duplicates().ToDictionary(d => d.path, d => d.bundles);
                Dictionary<string, List<string>> actual;
                try
                {
                    actual = DuplicateFinder.Find(plan) ?? new();
                }
                catch (Exception e)
                {
                    return Fail("你的代码抛出了异常：" + e.Message);
                }

                actual = actual.Where(p => !p.Key.Contains("/Fallback")).ToDictionary(p => p.Key, p => p.Value);
                var missing = expected.Keys.Except(actual.Keys).Select(Path.GetFileName).ToArray();
                var extra = actual.Keys.Except(expected.Keys).Select(Path.GetFileName).ToArray();
                if (missing.Length > 0)
                    return Fail($"方案“{name}”：漏掉了 {string.Join("、", missing)}。");
                if (extra.Length > 0)
                    return Fail($"方案“{name}”：多算了 {string.Join("、", extra)}，实际打包时它们只有一份。");
                foreach (var (path, bundles) in expected)
                    if (!actual[path].OrderBy(b => b).SequenceEqual(bundles))
                        return Fail($"方案“{name}”：{Path.GetFileName(path)} 应该在 {string.Join("、", bundles)}，你写的是 {string.Join("、", actual[path])}。");
            }

            return Pass("三种方案的推算结果都和真实打包一致。");
        }

        // ---------- 实验 8：改了程序集名 ----------

        public const string SkinAsmdef = Root + "/Runtime/Skin/AssetCourse.Stage04.Skin.asmdef";
        const string k_SkinBundle = BundleTool.OutputRoot + "/OldSkin/skin";

        public static bool HasSkinBundle => File.Exists(k_SkinBundle);
        public static BundleSet BuildSkin() => BundleTool.Build("OldSkin", new[] { BundleTool.Bundle("skin", W("Skin.prefab")) });

        /// <summary>比较工程里的 prefab 和旧包里的同一个 prefab，看脚本还在不在。</summary>
        public static (string project, string bundle) CompareSkin()
        {
            var project = SkinOf(AssetDatabase.LoadAssetAtPath<GameObject>(W("Skin.prefab")));
            AssetBundle.UnloadAllAssetBundles(true);
            var bundle = AssetBundle.LoadFromFile(k_SkinBundle);
            var old = SkinOf(bundle.LoadAsset<GameObject>("Skin"));
            bundle.Unload(true);
            return (project, old);
        }

        // 这里没有引用 Skin 程序集，所以改名不会让课程代码编译失败；组件丢失时取到的是 null。
        static string SkinOf(GameObject prefab)
        {
            var component = prefab.GetComponents<MonoBehaviour>().FirstOrDefault();
            return component == null
                ? null
                : $"{component.GetType().Name}（在 {component.GetType().Assembly.GetName().Name} 里），skinName = {new SerializedObject(component).FindProperty("skinName").stringValue}";
        }

        /// <param name="seenMissing">是否已经看到过脚本丢失</param>
        public static LabResult CheckSkin(bool seenMissing)
        {
            if (!HasSkinBundle)
                return Fail("先点第一步，打出“旧包”。");
            var (_, bundle) = CompareSkin();
            if (bundle == null)
                return Fail("旧包里的脚本还是丢失的。玩家手上的旧包改不了，能改的只有工程。");
            return seenMissing
                ? Pass("旧包恢复正常了。上线之后，不要改程序集名、命名空间和类名。")
                : Fail("还没有制造出事故：先改程序集名，再点“加载旧包比较”。");
        }
    }
}
