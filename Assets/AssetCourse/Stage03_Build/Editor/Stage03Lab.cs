using System;
using System.Collections.Generic;
using System.Linq;
using AssetCourse.Common.Editor;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace AssetCourse.Stage03.Editor
{
    /// <summary>各实验的检查。不弹窗，方便自动化验证。</summary>
    [NoAutoStaticsCleanup] // 固定的路径与题目，不会变化
    public static class Stage03Lab
    {
        public static readonly CourseWorkspace Space = new("Assets/AssetCourse/Stage03_Build", "Quiz.unity");

        public const string ShaderName = "AssetCourse/Stage03/Hero";
        public static readonly string[] ShaderKeywords = { "_RIM_ON", "_DETAIL_ON", "_GRAY_ON", "_FLASH_ON" };
        public const long ShopBudget = 1024 * 1024;

        static string W(string file) => Space.Work + "/" + file;

        // ---------- 实验 1：猜猜什么会进包 ----------

        public static readonly (string label, Func<BuildRecord, bool> actual, string reason)[] Quiz =
        {
            ("场景里正在显示的物体用的贴图", r => r.Contains(W("T_InScene.png")), "场景 → 材质 → 贴图，沿引用收集。"),
            ("场景里隐藏的物体（未激活）用的贴图", r => r.Contains(W("T_Inactive.png")), "代码随时可能把它激活，所以必须带上。"),
            ("tag 为 EditorOnly 的物体用的贴图", r => r.Contains(W("T_EditorOnlyTag.png")), "打包时整个物体会被删掉，它的引用也就没了。"),
            ("场景 → 配置 → 贴图，隔了一层", r => r.Contains(W("T_Config.png")), "引用会一直往下追，不管隔几层。"),
            ("被引用但从未 Instantiate 的 prefab 用的贴图", r => r.Contains(W("T_NeverSpawned.png")), "Unity 只看有没有引用，不分析代码会不会用。"),
            ("材质换 shader 后残留的旧贴图", r => r.Contains(W("T_OldProperty.png")), "当前 shader 没有这个属性，打包时会被清理。不过它还留在材质文件里，查引用时会误报。"),
            ("#if UNITY_EDITOR 字段引用的贴图", r => r.Contains(W("T_EditorField.png")), "打包时这个字段不存在，引用也就不存在。"),
            ("没有加入打包的场景用的贴图", r => r.Contains(W("T_DisabledScene.png")), "场景没进列表，它引用的东西也不会被收集。"),
            ("代码里只写了路径字符串的贴图", r => r.Contains(W("T_StringPath.png")), "字符串不是引用，Unity 认不出来。"),
            ("项目里谁都没用的贴图", r => r.Contains(W("T_Unused.png")), "没有引用，也不在特殊目录里。"),
            ("放在 Resources 目录、谁都没用的贴图", r => r.Contains(W("Resources/T_InResources.png")), "Resources 里的东西无条件进包。"),
            ("放在 StreamingAssets 目录、谁都没用的文件", r => r.streamingAssetsCopied, "StreamingAssets 会原样拷贝进去。"),
        };

        // ---------- 实验 2：读报告 ----------

        public static readonly string[] FileChoices =
            { "请选择", "level0", "sharedassets0.assets", "sharedassets0.assets.resS", "resources.assets.resS", "globalgamemanagers.assets" };

        public static LabResult CheckReading(int scene, int pixels, int resource, int script, string prefabParent)
        {
            var wrong = new List<string>();
            if (FileChoices[scene] != "level0") wrong.Add("①");
            if (FileChoices[pixels] != "sharedassets0.assets.resS") wrong.Add("②");
            if (FileChoices[resource] != "resources.assets.resS") wrong.Add("③");
            if (FileChoices[script] != "globalgamemanagers.assets") wrong.Add("④");
            if ((prefabParent ?? "").Trim() != "NeverSpawned.prefab") wrong.Add("⑤");
            return wrong.Count == 0
                ? new LabResult(true, "全对，你已经能从报告里查出一个资源在哪、为什么在。")
                : new LabResult(false, "还不对：" + string.Join("，", wrong));
        }

        // ---------- 实验 3：包体瘦身 ----------

        public static LabResult CheckShop(BuildRecord r)
        {
            if (r == null)
                return new LabResult(false, "还没有打过包。");

            var missing = new[] { "T_ShopBackground.png", "T_Potion.png", "T_Sword.png" }.Where(f => !r.Contains(W(f))).ToArray();
            if (missing.Length > 0)
                return new LabResult(false, "删过头了，商店正在用的贴图没有进包：" + string.Join("、", missing));

            var background = AssetDatabase.LoadAssetAtPath<Texture2D>(W("T_ShopBackground.png"));
            if (background.width < 1024)
                return new LabResult(false, "背景图不能缩小，美术要求保持 1024。换个办法减小它。");

            var size = r.SizeOf(Space.Work);
            if (size <= ShopBudget)
                return new LabResult(true, $"资源从 8.2 MB 减到 {size / 1048576f:0.00} MB，商店正在用的图一张没少。");

            var biggest = r.entries.Where(e => e.path.StartsWith(Space.Work)).GroupBy(e => e.path).Select(g => (g.Key, size: g.Sum(e => e.size)))
                .OrderByDescending(x => x.size).Take(3).Select(x => $"{System.IO.Path.GetFileName(x.Key)}  {x.size / 1048576f:0.00} MB");
            return new LabResult(false, $"现在 {size / 1048576f:0.00} MB，目标 1 MB 以内。最大的几个：\n" + string.Join("\n", biggest));
        }

        // ---------- 实验 4：shader variant ----------

        public static LabResult CheckVariants(BuildRecord r)
        {
            if (r == null || r.variants.Count == 0)
                return new LabResult(false, "还没有打过包。");
            if (!r.variants.Any(v => v.Contains("_FLASH_ON")))
                return new LabResult(false, $"只剩 {r.variants.Count} 个 variant，但受击闪白的没有了！代码在运行时打开 _FLASH_ON，打包时却没有材质用到它。点“运行这个包”，看看角色受击时变成什么样。");
            return r.variants.Count > 6
                ? new LabResult(false, $"现在有 {r.variants.Count} 个 variant，目标是 6 个。想想哪些开关只在材质里设置、运行时不会变。")
                : new LabResult(true, $"从 16 个减到 {r.variants.Count} 个，受击闪白也保留了。");
        }

        // ---------- 实验 5：代码裁剪 ----------

        public static LabResult CheckStripping(BuildRecord r)
        {
            if (r == null)
                return new LabResult(false, "还没有打过包。");
            return r.gemRewardKept
                ? new LabResult(true, "GemReward 留在包里了，反射可以找到它。")
                : new LabResult(false, "包里的 AssetCourse.Stage03.dll 没有 GemReward：没有代码直接用它，被裁剪掉了。");
        }

        // ---------- 实验 6：包体守门员 ----------

        public static LabResult CheckGuard()
        {
            var report = LabBuild.LoadReport(Scenario.Quiz);
            if (report == null)
                return new LabResult(false, "需要用到实验 1 的报告，请先完成实验 1 的打包。");

            foreach (var limit in new long[] { 5 * 1024, 100 * 1024, 100L * 1024 * 1024 })
            {
                var expected = report.packedAssets.SelectMany(f => f.contents)
                    .Where(c => !string.IsNullOrEmpty(c.sourceAssetPath))
                    .GroupBy(c => c.sourceAssetPath)
                    .Select(g => (path: g.Key, size: g.Sum(c => (long)c.packedSize)))
                    .Where(x => x.size > limit).ToDictionary(x => x.path, x => x.size);

                List<string> actual;
                try
                {
                    actual = BuildGuard.FindOversized(report, limit) ?? new();
                }
                catch (Exception e)
                {
                    return new LabResult(false, "你的代码抛出了异常：" + e.Message);
                }

                var name = $"上限 {limit / 1024} KB 时";
                if (actual.Count != actual.Distinct().Count())
                    return new LabResult(false, $"{name}，同一个资源出现了多次。它的数据可能分散在几个文件里，要先加起来。");
                if (!expected.Keys.ToHashSet().SetEquals(actual))
                    return new LabResult(false, $"{name}，应该找出 {expected.Count} 个资源，你返回了 {actual.Count} 个。");
                for (var i = 1; i < actual.Count; i++)
                    if (expected[actual[i - 1]] < expected[actual[i]])
                        return new LabResult(false, $"{name}，内容对了，但没有按从大到小排序。");
            }

            return new LabResult(true, "三种上限都找对了。现在每次打包都会自动检查超标资源。");
        }
    }
}
