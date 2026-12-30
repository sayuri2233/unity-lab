using System.Collections.Generic;
using System.Linq;
using UnityEditor;

namespace AssetCourse.Stage03.Editor
{
    /// <summary>回答“这个资源为什么在包里”：从场景和 Resources 出发，找出通向它的最短引用链。</summary>
    public static class WhyInBuild
    {
        public static List<string> FindChain(string scenePath, string target)
        {
            if (target.Contains("/Resources/"))
                return new List<string> { "Resources 目录（无条件进包）", target };

            // 广度优先：一层一层往外找，第一次碰到目标时，走过的路就是最短的。
            var cameFrom = new Dictionary<string, string> { [scenePath] = null };
            var queue = new Queue<string>();
            queue.Enqueue(scenePath);
            while (queue.Count > 0)
            {
                var current = queue.Dequeue();
                if (current == target)
                {
                    var chain = new List<string>();
                    for (var p = target; p != null; p = cameFrom[p])
                        chain.Insert(0, p);
                    return chain;
                }

                foreach (var next in AssetDatabase.GetDependencies(current, false).Where(n => !cameFrom.ContainsKey(n)))
                {
                    cameFrom[next] = current;
                    queue.Enqueue(next);
                }
            }

            return null;
        }
    }
}
