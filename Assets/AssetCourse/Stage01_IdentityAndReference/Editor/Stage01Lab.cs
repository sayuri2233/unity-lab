using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace AssetCourse.Stage01.Editor
{
    public readonly struct LabResult
    {
        public readonly bool Passed;
        public readonly string Message;

        public LabResult(bool passed, string message)
        {
            Passed = passed;
            Message = message;
        }
    }

    /// <summary>实验环境的重置、制造事故和检查。不弹窗，方便自动化验证。</summary>
    public static class Stage01Lab
    {
        public const string Root = "Assets/AssetCourse/Stage01_IdentityAndReference";
        public const string Work = Root + "/Work";
        const string k_Golden = Root + "/Golden~";

        public const string Texture = "T_Crate.png";
        public const string Material = "M_Crate.mat";
        public const string Prefab = "Crate.prefab";
        public const string Catalog = "CrateCatalog.asset";
        public const string Scene = "Stage01.unity";

        // ---------- 环境 ----------

        /// <summary>用 Golden~ 里的原始文件（含 .meta）覆盖 Work，guid 和 fileID 都会回到初始值。</summary>
        public static void ResetWork()
        {
            var reopen = SceneManager.GetActiveScene().path.StartsWith(Work + "/");
            if (reopen)
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            foreach (var file in Directory.GetFiles(Work))
                File.Delete(file);
            foreach (var dir in Directory.GetDirectories(Work))
                Directory.Delete(dir, true);
            foreach (var file in Directory.GetFiles(k_Golden))
                File.Copy(file, Path.Combine(Work, Path.GetFileName(file)));

            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            if (reopen)
                EditorSceneManager.OpenScene(Work + "/" + Scene);
        }

        /// <summary>资源的原始 guid，从 Golden~ 的 .meta 读取。</summary>
        public static string OriginalGuid(string fileName) =>
            Regex.Match(File.ReadAllText($"{k_Golden}/{fileName}.meta"), @"^guid: (\w+)", RegexOptions.Multiline).Groups[1].Value;

        static long OriginalCrateFileId() =>
            long.Parse(Regex.Match(File.ReadAllText($"{k_Golden}/{Catalog}"), @"cratePrefab: \{fileID: (-?\d+)").Groups[1].Value);

        static T LoadOriginal<T>(string fileName) where T : Object =>
            AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(OriginalGuid(fileName)));

        static long FileIdOf(Object obj) =>
            obj != null && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(obj, out _, out long id) ? id : 0;

        /// <summary>
        /// 引用在 Missing 时被 C# 读取过，已加载的对象会一直缓存空值；修好目标后，
        /// 重新导入也不会替换它。所以检查前先保存未存盘的改动，再卸载，让它重新加载。
        /// </summary>
        static void ReloadFromDisk(string fileName)
        {
            var asset = LoadOriginal<Object>(fileName);
            if (asset == null)
                return;
            AssetDatabase.SaveAssetIfDirty(asset);
            Resources.UnloadAsset(asset);
        }

        // ---------- 实验 1：读 YAML ----------

        public static LabResult CheckReading(string textureGuid, string rendererId, string catalogTargetId, string sceneSourceId)
        {
            var prefab = LoadOriginal<GameObject>(Prefab);
            if (prefab == null)
                return new LabResult(false, "找不到 Crate.prefab，请先重置环境。");

            var checks = new (string label, string answer, string expected)[]
            {
                ("① 贴图 guid", textureGuid, OriginalGuid(Texture)),
                ("② MeshRenderer 的 fileID", rendererId, FileIdOf(prefab.GetComponent<MeshRenderer>()).ToString()),
                ("③ 图鉴指向的 fileID", catalogTargetId, FileIdOf(prefab.GetComponent<Crate>()).ToString()),
                ("④ 场景里 m_SourcePrefab 的 fileID", sceneSourceId, "100100000"),
            };
            var wrong = checks.Where(c => (c.answer ?? "").Trim() != c.expected).Select(c => c.label).ToArray();
            return wrong.Length == 0
                ? new LabResult(true, "四个 ID 全对，你已经能从 YAML 里读出引用关系了。")
                : new LabResult(false, "还不对：" + string.Join("，", wrong));
        }

        // ---------- 实验 2：改名和移动 ----------

        public static LabResult CheckRename()
        {
            var path = AssetDatabase.GUIDToAssetPath(OriginalGuid(Material));
            if (path != Work + "/Materials/M_Box.mat")
                return new LabResult(false, $"原来的材质现在在：{(string.IsNullOrEmpty(path) ? "找不到" : path)}\n目标是 Work/Materials/M_Box.mat，并且 guid 不变。");

            var renderer = LoadOriginal<GameObject>(Prefab).GetComponent<MeshRenderer>();
            return renderer.sharedMaterial != null
                ? new LabResult(true, "名字和位置都变了，guid 没变，prefab 的引用仍然有效。")
                : new LabResult(false, "材质位置正确，但 prefab 的材质引用断了。");
        }

        // ---------- 实验 3：移动文件时漏掉 .meta ----------

        public static void BreakTexture()
        {
            ResetWork();
            Directory.CreateDirectory(Work + "/Textures");
            File.Move($"{Work}/{Texture}", $"{Work}/Textures/{Texture}"); // 故意不移动 .meta
            AssetDatabase.Refresh();
        }

        public static LabResult CheckTexture()
        {
            var path = $"{Work}/Textures/{Texture}";
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(path) == null)
                return new LabResult(false, "Work/Textures/T_Crate.png 不存在。请先点“制造事故”，并让贴图留在 Textures 目录。");

            ReloadFromDisk(Material);
            ReloadFromDisk(Catalog);
            var material = LoadOriginal<Material>(Material);
            var catalog = LoadOriginal<CrateCatalog>(Catalog);
            var materialOk = material != null && material.GetTexture("_BaseMap") != null;
            var iconOk = catalog != null && catalog.icon != null;
            var guidOk = AssetDatabase.AssetPathToGUID(path) == OriginalGuid(Texture);

            if (materialOk && iconOk && guidOk)
                return new LabResult(true, "改一处 guid，两处引用同时恢复。这就是从根源修复。");
            if (materialOk && iconOk)
                return new LabResult(false, "引用都恢复了，但你是逐个重新拖的。真实项目里可能有几百处，试试只改一个文件。");
            return new LabResult(false, $"材质的贴图：{(materialOk ? "正常" : "丢失")}；图鉴的 icon：{(iconOk ? "正常" : "丢失")}");
        }

        // ---------- 实验 4：组件删掉重加 ----------

        public static void BreakComponent()
        {
            ResetWork();
            var path = $"{Work}/{Prefab}";
            var root = PrefabUtility.LoadPrefabContents(path);
            var old = root.GetComponent<Crate>();
            var (displayName, capacity) = (old.displayName, old.capacity);
            Object.DestroyImmediate(old);
            var added = root.AddComponent<Crate>();
            (added.displayName, added.capacity) = (displayName, capacity);
            PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
            ReloadFromDisk(Catalog);
        }

        public static LabResult CheckComponent()
        {
            var crate = LoadOriginal<GameObject>(Prefab)?.GetComponent<Crate>();
            if (crate == null)
                return new LabResult(false, "Crate.prefab 上没有 Crate 组件，prefab 可能改坏了。可以重新“制造事故”再来。");

            ReloadFromDisk(Catalog);
            var catalog = LoadOriginal<CrateCatalog>(Catalog);
            if (catalog == null || catalog.cratePrefab == null)
                return new LabResult(false, "图鉴的 Crate Prefab 仍然是 Missing。");

            return FileIdOf(crate) == OriginalCrateFileId()
                ? new LabResult(true, "你把组件的 fileID 改回了原值，所有引用它的地方都会恢复。")
                : new LabResult(true, "引用恢复了，方法是重新拖入。只有一处引用时这样最快；想挑战就再来一次，只改 prefab。");
        }

        // ---------- 实验 5：查找引用 ----------

        public static LabResult CheckFinder()
        {
            var candidates = AssetDatabase.FindAssets("", new[] { Work })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => !AssetDatabase.IsValidFolder(p)).Distinct().ToArray();

            foreach (var name in new[] { Texture, Material, Prefab })
            {
                var target = AssetDatabase.GUIDToAssetPath(OriginalGuid(name));
                var expected = candidates
                    .Where(p => p != target && AssetDatabase.GetDependencies(p, false).Contains(target))
                    .OrderBy(p => p, StringComparer.Ordinal).ToArray();

                string[] actual;
                try
                {
                    actual = (ReferenceFinder.FindReferencers(OriginalGuid(name), Work) ?? new())
                        .OrderBy(p => p, StringComparer.Ordinal).ToArray();
                }
                catch (Exception e)
                {
                    return new LabResult(false, "你的代码抛出了异常：" + e.Message);
                }

                if (!expected.SequenceEqual(actual))
                    return new LabResult(false, $"查找 {name} 的引用者时结果不对。\n应该是 {expected.Length} 个，你返回了 {actual.Length} 个：\n" +
                                                (actual.Length == 0 ? "（空）" : string.Join("\n", actual)));
            }

            return new LabResult(true, "三个资源的引用者都找对了。你刚写出了一个可用的引用查找工具。");
        }
    }
}
