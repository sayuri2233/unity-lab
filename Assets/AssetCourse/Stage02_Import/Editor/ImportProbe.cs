using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace AssetCourse.Stage02.Editor
{
    /// <summary>
    /// 记录“真正执行了导入”的贴图。只有 importer 真的运行时才会调用 OnPreprocessTexture，直接使用缓存时不会。
    /// 写文件而不是用静态变量，是因为导入可能发生在另一个进程（Import Worker）里。
    /// </summary>
    class ImportRecorder : AssetPostprocessor
    {
        public const string LogPath = "Library/AssetCourseImports.log";

        void OnPreprocessTexture()
        {
            if (assetPath.StartsWith(Stage02Lab.Space.Work + "/"))
                File.AppendAllText(LogPath, assetPath + "\n");
        }

        public static int CountProbe() =>
            File.Exists(LogPath) ? File.ReadLines(LogPath).Count(l => l.Contains("/T_Probe")) : 0;

        public static void Clear() => File.Delete(LogPath);
    }

    /// <summary>实验 2：对一张临时贴图做操作，看它有没有真的重新导入。</summary>
    public static class ImportProbe
    {
        public enum Operation { Touch, Content, Setting, SettingBack, Move, Rename, Reimport }

        static string ProbePath => Stage02Lab.Space.Work + "/T_Probe.png";
        static string RenamedPath => Stage02Lab.Space.Work + "/T_ProbeRenamed.png";
        static string MoveFolder => Stage02Lab.Space.Work + "/ProbeFolder";

        /// <returns>这次操作是否真的执行了导入</returns>
        public static bool Run(Operation operation)
        {
            Cleanup();
            try
            {
                // 每次都用全新的随机内容，避免命中之前实验留下的缓存。
                WriteRandomPng(ProbePath);
                AssetDatabase.ImportAsset(ProbePath);
                if (operation == Operation.SettingBack)
                    ReplaceInMeta("maxTextureSize: 2048", "maxTextureSize: 32", 1);

                ImportRecorder.Clear();
                switch (operation)
                {
                    case Operation.Touch:
                        RefreshChanged(ProbePath, 1);
                        break;
                    case Operation.Content:
                        WriteRandomPng(ProbePath);
                        RefreshChanged(ProbePath, 1);
                        break;
                    case Operation.Setting:
                        ReplaceInMeta("maxTextureSize: 2048", "maxTextureSize: 32", 1);
                        break;
                    case Operation.SettingBack:
                        ReplaceInMeta("maxTextureSize: 32", "maxTextureSize: 2048", 2);
                        break;
                    case Operation.Move:
                        AssetDatabase.CreateFolder(Stage02Lab.Space.Work, Path.GetFileName(MoveFolder));
                        AssetDatabase.MoveAsset(ProbePath, MoveFolder + "/T_Probe.png");
                        break;
                    case Operation.Rename:
                        AssetDatabase.RenameAsset(ProbePath, Path.GetFileNameWithoutExtension(RenamedPath));
                        break;
                    case Operation.Reimport:
                        AssetDatabase.ImportAsset(ProbePath, ImportAssetOptions.ForceUpdate);
                        break;
                }

                return ImportRecorder.CountProbe() > 0;
            }
            finally
            {
                Cleanup();
            }
        }

        // 直接改 .meta 再刷新，相当于用 git 切换设置；SaveAndReimport 会强制导入，看不到缓存的作用。
        static void ReplaceInMeta(string from, string to, int minutes)
        {
            var meta = ProbePath + ".meta";
            File.WriteAllText(meta, File.ReadAllText(meta).Replace(from, to));
            RefreshChanged(meta, minutes);
        }

        // 连续写文件时修改时间可能相同，Unity 会以为没变，所以明确往后拨。
        static void RefreshChanged(string path, int minutes)
        {
            File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddMinutes(minutes));
            AssetDatabase.Refresh();
        }

        static void WriteRandomPng(string path)
        {
            var texture = new Texture2D(64, 64, TextureFormat.RGB24, false);
            var bytes = new byte[64 * 64 * 3];
            new System.Random(Guid.NewGuid().GetHashCode()).NextBytes(bytes);
            texture.LoadRawTextureData(bytes);
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
        }

        static void Cleanup()
        {
            AssetDatabase.DeleteAsset(ProbePath);
            AssetDatabase.DeleteAsset(RenamedPath);
            AssetDatabase.DeleteAsset(MoveFolder);
        }
    }
}
