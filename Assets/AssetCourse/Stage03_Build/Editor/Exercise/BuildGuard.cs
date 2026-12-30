using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace AssetCourse.Stage03.Editor
{
    /// <summary>
    /// 实验 6 的练习：每次打包后，自动找出过大的资源。只需要完成 FindOversized。
    /// </summary>
    public class BuildGuard : IPostprocessBuildWithReport
    {
        // ==================== API 清单 ====================
        // 每一组解决一件事，从中选合适的，也有用不上的。
        //
        // 【1】从报告里取数据
        //   PackedAssets[]     report.packedAssets          包里的每个数据文件，如 sharedassets0.assets
        //   string             packed.shortPath             这个数据文件的名字
        //   PackedAssetInfo[]  packed.contents              文件里的每个对象
        //   string             info.sourceAssetPath         来自哪个资源，如 "Assets/.../T_A.png"；内置资源可能为空
        //   ulong              info.packedSize              占多少字节（注意是 ulong）
        //   Type               info.type                    对象类型，如 Texture2D
        //   BuildSummary       report.summary               总体信息：totalSize、totalTime、result、outputPath
        //
        // 【2】累加同一个资源的大小（一张贴图的信息和像素分在两个文件里，会出现两次）
        //   var sizes = new Dictionary<string, long>();
        //   sizes.TryGetValue(path, out var old);            没有时 old 为 0
        //   sizes[path] = old + 新的大小;
        //   或者：contents.GroupBy(c => c.sourceAssetPath)   按资源分组，再对每组求和
        //
        // 【3】筛选、排序、取出结果（LINQ）
        //   .SelectMany(p => p.contents)                     把多个列表摊平成一个
        //   .Where(x => 条件)                                只保留符合条件的
        //   .Sum(x => (long)x.packedSize)                    求和
        //   .OrderBy(x => 值) / .OrderByDescending(x => 值)  从小到大 / 从大到小
        //   .Select(x => x.Key)                              只取其中一项
        //   .ToList()                                        变成 List
        //
        // 【4】打包流程里的时机（实现对应的接口，Unity 自动调用）
        //   IPreprocessBuildWithReport.OnPreprocessBuild      打包开始前，适合检查配置、改版本号
        //   IProcessSceneWithReport.OnProcessScene            处理每个场景时
        //   IPreprocessShaders.OnProcessShader                编译 shader 前，可以剔除 variant
        //   IPostprocessBuildWithReport.OnPostprocessBuild    打包完成后，适合检查结果、上传文件
        //   throw new BuildFailedException("原因")             让这次打包失败
        // ==================================================

        const long k_Limit = 2 * 1024 * 1024;

        public int callbackOrder => 0; // 有多个回调时，数字小的先执行

        // 这部分已经写好，完成 FindOversized 后就会生效。
        public void OnPostprocessBuild(BuildReport report)
        {
            if (!report.summary.outputPath.Replace('\\', '/').Contains("Build/AssetCourse/"))
                return; // 只管课程的打包，不影响别的

            var oversized = FindOversized(report, k_Limit);
            if (oversized.Count > 0)
                Debug.LogWarning($"[包体守门员] 有 {oversized.Count} 个资源超过 {k_Limit / 1024 / 1024} MB：\n" + string.Join("\n", oversized));
        }

        /// <param name="report">打包报告</param>
        /// <param name="maxBytes">单个资源的上限，字节</param>
        /// <returns>超过上限的资源路径，不重复，从大到小排列</returns>
        public static List<string> FindOversized(BuildReport report, long maxBytes)
        {
            var result = new List<string>();
            var map = new Dictionary<string, long>();
            foreach (var pack in report.packedAssets)
            {
                // foreach (var obj in pack.c)
                // {

                // }
            }
            // TODO: 在这里写你的实现。
            // 动手前先想清楚：
            //   1. 同一张贴图在报告里出现几次？
            //   2. sourceAssetPath 为空的怎么处理？
            //   3. “超过”是大于，还是大于等于？

            return result;
        }
    }
}
