using System.Collections.Generic;
using System.Linq;
using UnityEditor;

namespace AssetCourse.Stage04.Editor
{
    /// <summary>实验 6 的练习：不用真的打包，就能算出哪些资源会重复。只需要完成 Find。</summary>
    public static class DuplicateFinder
    {
        // ==================== API 清单 ====================
        // 每一组解决一件事，从中选合适的，也有用不上的。
        //
        // 【1】读分包方案
        //   string   build.assetBundleName      包名
        //   string[] build.assetNames           明确指定放进这个包的资源路径
        //
        // 【2】查依赖
        //   string[] AssetDatabase.GetDependencies(path, false)    只有直接依赖，不包含自己
        //   string[] AssetDatabase.GetDependencies(path, true)     直接和间接依赖，包含自己
        //
        // 【3】记录“看过没有”（不重复的集合）
        //   var set = new HashSet<string>();
        //   bool set.Add(path)                  加入；如果已经有了，返回 false
        //   bool set.Contains(path)
        //
        // 【4】一层一层往外找（阶段三的“引用链”也是这样做的）
        //   var queue = new Queue<string>(初始内容);
        //   queue.Enqueue(path);                排到队尾
        //   string queue.Dequeue()              取出队首
        //   while (queue.Count > 0) { ... }
        //
        // 【5】记录每个资源在哪些包里
        //   var map = new Dictionary<string, List<string>>();
        //   if (!map.TryGetValue(path, out var list)) map[path] = list = new List<string>();
        //   list.Add(包名);
        //   map.Where(p => 条件).ToDictionary(p => p.Key, p => p.Value)     筛选
        // ==================================================

        /// <param name="plan">分包方案</param>
        /// <returns>会重复的资源路径 -> 它会出现在哪些包里。脚本（.cs）不用算。</returns>
        public static Dictionary<string, List<string>> Find(AssetBundleBuild[] plan)
        {
            // TODO: 在这里写你的实现。
            // 动手前先想清楚：
            //   1. 明确指定了包的资源，会不会重复？
            //   2. 顺着依赖往下找，碰到一个“已经指定在别的包里”的资源时，还要继续往下找吗？
            //      例如 M_Metal 在 shared 包里，那么它用的 T_Metal 会进 knight 包吗？

            return new Dictionary<string, List<string>>();
        }
    }
}
