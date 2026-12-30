using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEngine;

/// <summary>
/// 把打包后从 .slnx 里消失的 Editor 工程补回去。
/// Unity 7（7000.0.0b2）打 Player 或 AssetBundle 时会把 .slnx 改写成只含 Runtime 工程的版本，之后也不会恢复，
/// 导致 VS Code 把 Editor 脚本当成孤立文件，UnityEditor 的类型全都不能跳转。Unity 修复后可删除本文件。
/// </summary>
[InitializeOnLoad, Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
internal static class SolutionRepair
{
    private const double CheckSeconds = 2;

    private static readonly string Root = Directory.GetCurrentDirectory();
    private static readonly string SolutionPath = Path.Combine(Root, Path.GetFileName(Root) + ".slnx");

    private static double nextCheck;
    private static DateTime handled;

    static SolutionRepair()
    {
        // 导入 worker 也会执行 InitializeOnLoad，只让主进程处理。
        if (AssetDatabase.IsAssetImportWorkerProcess()) return;
        // 不用打包回调：AssetBundle 不触发、打包失败时也收不到，而看文件时间两种情况都能覆盖。
        EditorApplication.update += Check;
    }

    private static void Check()
    {
        if (EditorApplication.timeSinceStartup < nextCheck || EditorApplication.isCompiling) return;
        nextCheck = EditorApplication.timeSinceStartup + CheckSeconds;
        var written = File.GetLastWriteTimeUtc(SolutionPath);
        if (written == handled || !File.Exists(SolutionPath)) return;
        try { Repair(); }
        catch (IOException) { return; } // 正被 Unity 或 VS Code 占用，下次再试。
        catch (Exception e) { Debug.LogWarning($"[SolutionRepair] 无法补全 {Path.GetFileName(SolutionPath)}：{e.Message}"); }
        handled = File.GetLastWriteTimeUtc(SolutionPath);
    }

    private static void Repair()
    {
        var doc = XDocument.Load(SolutionPath);
        var present = new HashSet<string>(doc.Descendants("Project").Select(p => ((string)p.Attribute("Path") ?? "").Replace('\\', '/')), StringComparer.OrdinalIgnoreCase);
        var missing = CompilationPipeline.GetProjects(ProjectTarget.Editor).Select(p => InsideRoot(p.projectFilePath)).Where(p => p != null && !present.Contains(p)).OrderBy(p => p, StringComparer.Ordinal).ToArray();
        if (missing.Length == 0) return;

        var packages = doc.Root.Elements("Folder").FirstOrDefault(f => (string)f.Attribute("Name") == "/Packages/");
        foreach (var path in missing)
        {
            var project = new XElement("Project", new XAttribute("Path", path));
            if (path.StartsWith("Packages/", StringComparison.Ordinal) && packages != null) packages.Add(project);
            else doc.Root.Add(project);
        }
        File.WriteAllText(SolutionPath, doc.ToString());
        Debug.Log($"[SolutionRepair] 打包后 {Path.GetFileName(SolutionPath)} 缺少 {missing.Length} 个工程，已补回：{string.Join("、", missing.Select(Path.GetFileNameWithoutExtension))}");
    }

    /// <summary>转成相对工程根目录的路径；不在 Assets/ 或 Packages/ 下的（只读包缓存）、文件不存在的返回 null。</summary>
    private static string InsideRoot(string fullPath)
    {
        if (string.IsNullOrEmpty(fullPath)) return null;
        var path = Path.GetFullPath(fullPath).Replace('\\', '/');
        var root = Root.Replace('\\', '/') + "/";
        if (!path.StartsWith(root, StringComparison.OrdinalIgnoreCase) || !File.Exists(path)) return null;
        path = path.Substring(root.Length);
        return path.StartsWith("Assets/", StringComparison.Ordinal) || path.StartsWith("Packages/", StringComparison.Ordinal) ? path : null;
    }
}
