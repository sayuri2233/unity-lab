using System.Collections.Generic;
using System.Linq;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace AssetCourse.Stage03.Editor
{
    /// <summary>
    /// 实验 6 参考答案。先自己写，再来对照。
    /// </summary>
    public class BuildGuard : IPostprocessBuildWithReport
    {
        const long k_Limit = 2 * 1024 * 1024;

        public int callbackOrder => 0; // 有多个回调时，数字小的先执行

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
            return report.packedAssets
                .SelectMany(file => file.contents)
                .Where(info => !string.IsNullOrEmpty(info.sourceAssetPath))
                .GroupBy(info => info.sourceAssetPath)
                .Select(group => (path: group.Key, size: group.Sum(info => (long)info.packedSize)))
                .Where(asset => asset.size > maxBytes)
                .OrderByDescending(asset => asset.size)
                .Select(asset => asset.path)
                .ToList();
        }
    }
}
