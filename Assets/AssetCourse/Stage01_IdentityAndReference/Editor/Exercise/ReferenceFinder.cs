using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace AssetCourse.Stage01.Editor
{
    /// <summary>实验 5 的练习：找出“谁引用了这个资源”。只需要改这个文件。</summary>
    public static class ReferenceFinder
    {
        // ==================== API 清单 ====================
        // 每一组解决一件事，从中选一个就够，也有用不上的。需要的 using 已经加好。
        //
        // 【1】列出目录里的文件
        //   string[] Directory.GetFiles(folder)
        //       只列这一层，不含子目录。
        //   string[] Directory.GetFiles(folder, "*.mat", SearchOption.AllDirectories)
        //       含子目录，一次只能写一种通配符，"*" 表示全部。全部找完才返回。
        //   IEnumerable<string> Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
        //       同上，但边找边返回，文件很多时更省内存。
        //   string[] Directory.GetDirectories(folder)
        //       只列子目录，不列文件。
        //
        // 【2】处理路径
        //   string Path.GetExtension("Assets/A.mat")                  -> ".mat"（带点）
        //   string Path.GetFileName("Assets/A.mat")                   -> "A.mat"
        //   string Path.GetFileNameWithoutExtension("Assets/A.mat")   -> "A"
        //   string Path.GetFullPath("Assets/A.mat")                   -> "F:\...\Assets\A.mat"
        //   bool   path.EndsWith(".mat", StringComparison.OrdinalIgnoreCase)
        //   string path.Replace('\\', '/')
        //       Windows 返回的路径里会混入 '\'，而 Unity 的资源路径只用 '/'。
        //
        // 【3】读取文件内容
        //   string   File.ReadAllText(path)      整个文件读成一个字符串。
        //   string[] File.ReadAllLines(path)     读成一行一个的数组，想知道在第几行时用。
        //   IEnumerable<string> File.ReadLines(path)
        //       一行一行地读，找到就能提前停，适合大文件。
        //   byte[]   File.ReadAllBytes(path)     读原始字节，用于图片等二进制文件。
        //   bool     File.Exists(path)           文件是否存在。
        //
        // 【4】判断内容里有没有目标
        //   bool text.Contains("要找的内容")
        //   int  text.IndexOf("要找的内容", StringComparison.Ordinal)   返回位置，没有则是 -1。
        //   bool Regex.IsMatch(text, "正则表达式")                      规则复杂时用。
        //   bool lines.Any(line => line.Contains("要找的内容"))         配合按行读取。
        // ==================================================

        /// <param name="guid">被引用资源的 guid</param>
        /// <param name="folder">搜索范围，例如 "Assets/Foo"</param>
        /// <returns>所有直接引用它的资源路径，例如 "Assets/Foo/M_Crate.mat"</returns>
        public static List<string> FindReferencers(string guid, string folder)
        {
            var result = new List<string>();

            // TODO: 在这里写你的实现。
            // 动手前先想清楚：
            //   1. 哪些扩展名的文件值得读？.png 和 .meta 要不要读？
            //   2. 引用在文件里长什么样？回想实验 1 看到的 {fileID: ..., guid: ..., type: ...}
            //   3. 返回的路径格式对吗？
            var files1 = Directory.GetFiles(folder, "*.mat", SearchOption.AllDirectories);
            var files2 = Directory.GetFiles(folder, "*.prefab", SearchOption.AllDirectories);
            var files3 = Directory.GetFiles(folder, "*.unity", SearchOption.AllDirectories);
            var files4 = Directory.GetFiles(folder, "*.asset", SearchOption.AllDirectories);
            // var files5 = Directory.GetFiles(folder, "*.meta", SearchOption.AllDirectories);
            foreach (var file in files1)
            {
                var content = File.ReadAllText(file);
                if (content.Contains(guid)) result.Add(file.Replace('\\', '/'));
            }
            foreach (var file in files2)
            {
                var content = File.ReadAllText(file);
                if (content.Contains(guid)) result.Add(file.Replace('\\', '/'));
            }
            foreach (var file in files3)
            {
                var content = File.ReadAllText(file);
                if (content.Contains(guid)) result.Add(file.Replace('\\', '/'));
            }
            foreach (var file in files4)
            {
                var content = File.ReadAllText(file);
                if (content.Contains(guid)) result.Add(file.Replace('\\', '/'));
            }
            // foreach (var file in files5)
            // {
            //     var content = File.ReadAllText(file);
            //     if (content.Contains(guid)) result.Add(file.Replace('\\', '/'));
            // }
            return result;
        }
    }
}
