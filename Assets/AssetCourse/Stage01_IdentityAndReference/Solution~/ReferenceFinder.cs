using System;
using System.Collections.Generic;
using System.IO;

namespace AssetCourse.Stage01.Editor
{
    /// <summary>实验 5 参考答案。先自己写，再来对照。</summary>
    public static class ReferenceFinder
    {
        static readonly HashSet<string> k_TextAssets = new(StringComparer.OrdinalIgnoreCase)
        {
            ".unity", ".prefab", ".mat", ".asset"
        };

        public static List<string> FindReferencers(string guid, string folder)
        {
            var result = new List<string>();
            if (string.IsNullOrEmpty(guid))
                return result;

            foreach (var file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories))
            {
                // 白名单同时排除了 .meta：那里的 guid 是资源自己的身份，不是引用。
                if (!k_TextAssets.Contains(Path.GetExtension(file)))
                    continue;

                if (File.ReadAllText(file).Contains("guid: " + guid))
                    result.Add(file.Replace('\\', '/'));
            }

            return result;
        }
    }
}
