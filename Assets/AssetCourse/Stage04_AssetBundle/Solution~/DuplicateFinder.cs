using System.Collections.Generic;
using System.Linq;
using UnityEditor;

namespace AssetCourse.Stage04.Editor
{
    /// <summary>实验 6 参考答案。先自己写，再来对照。</summary>
    public static class DuplicateFinder
    {
        public static Dictionary<string, List<string>> Find(AssetBundleBuild[] plan)
        {
            var assigned = plan.SelectMany(b => b.assetNames).ToHashSet();
            var owners = new Dictionary<string, List<string>>();

            foreach (var build in plan)
            {
                var visited = new HashSet<string>();
                var queue = new Queue<string>(build.assetNames);
                while (queue.Count > 0)
                    foreach (var dependency in AssetDatabase.GetDependencies(queue.Dequeue(), false))
                    {
                        // 已经指定了包的资源只会记成依赖，它下面的东西也跟着它走，所以到此为止。
                        // 用 GetDependencies(path, true) 会一路找到底，把 T_Metal 误算进 knight。
                        if (dependency.EndsWith(".cs") || assigned.Contains(dependency) || !visited.Add(dependency))
                            continue;

                        queue.Enqueue(dependency);
                        if (!owners.TryGetValue(dependency, out var list))
                            owners[dependency] = list = new List<string>();
                        list.Add(build.assetBundleName);
                    }
            }

            return owners.Where(p => p.Value.Count > 1).ToDictionary(p => p.Key, p => p.Value);
        }
    }
}
