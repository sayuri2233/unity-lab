using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AssetCourse.Common.Editor
{
    /// <summary>一个阶段的实验目录：Work 供学员修改，Golden~ 是带 .meta 的原始备份。</summary>
    public sealed class CourseWorkspace
    {
        public readonly string Root, Work, Golden, ScenePath;

        public CourseWorkspace(string root, string sceneName)
        {
            Root = root;
            Work = root + "/Work";
            Golden = root + "/Golden~";
            ScenePath = Work + "/" + sceneName;
        }

        /// <summary>用 Golden~ 覆盖 Work，guid 和导入设置都会回到初始值。</summary>
        public void Reset()
        {
            var reopen = SceneManager.GetActiveScene().path.StartsWith(Work + "/");
            if (reopen)
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            Directory.CreateDirectory(Work);
            foreach (var file in Directory.GetFiles(Work))
                File.Delete(file);
            foreach (var dir in Directory.GetDirectories(Work))
                Directory.Delete(dir, true);
            CopyFolder(Golden, Work);

            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            if (reopen)
                EditorSceneManager.OpenScene(ScenePath);
        }

        static void CopyFolder(string from, string to)
        {
            Directory.CreateDirectory(to);
            foreach (var file in Directory.GetFiles(from))
                File.Copy(file, Path.Combine(to, Path.GetFileName(file)));
            foreach (var dir in Directory.GetDirectories(from))
                CopyFolder(dir, Path.Combine(to, Path.GetFileName(dir)));
        }

        /// <summary>资源的原始 guid。用它查找，学员改名或移动后仍能找到。</summary>
        public string OriginalGuid(string fileName) =>
            Regex.Match(File.ReadAllText($"{Golden}/{fileName}.meta"), @"^guid: (\w+)", RegexOptions.Multiline).Groups[1].Value;

        public string PathOf(string fileName) => AssetDatabase.GUIDToAssetPath(OriginalGuid(fileName));

        public T Load<T>(string fileName) where T : Object => AssetDatabase.LoadAssetAtPath<T>(PathOf(fileName));
    }
}
