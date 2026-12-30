using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AssetCourse.Common.Editor;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using Object = UnityEngine.Object;

namespace AssetCourse.Stage02.Editor
{
    /// <summary>制造事故和检查。不弹窗，方便自动化验证。</summary>
    [NoAutoStaticsCleanup] // 固定路径，不会变化
    public static class Stage02Lab
    {
        public static readonly CourseWorkspace Space = new("Assets/AssetCourse/Stage02_Import", "Stage02.unity");

        public const string Wall = "T_Wall.png";
        public const string WallNormal = "T_Wall_N.png";
        public const string Icon = "T_Icon.png";

        static TextureImporter Importer(string fileName) => AssetImporter.GetAtPath(Space.PathOf(fileName)) as TextureImporter;

        /// <summary>贴图数据的大小：由尺寸、格式和 mipmap 层数决定，与源文件大小无关。</summary>
        public static long DataSize(Texture2D t) => GraphicsFormatUtility.ComputeMipChainSize(t.width, t.height, t.format, t.mipmapCount);

        // ---------- 实验 1：源文件 ≠ 导入结果 ----------

        public static LabResult CheckMemory(float raw, float withMips, float dxt1)
        {
            var wrong = new List<string>();
            if (Mathf.Abs(raw - 4f) > 0.05f) wrong.Add("①");
            if (Mathf.Abs(withMips - 5.33f) > 0.05f) wrong.Add("②");
            if (Mathf.Abs(dxt1 - 0.67f) > 0.05f) wrong.Add("③");
            return wrong.Count == 0
                ? new LabResult(true, "全对。源文件是 PNG 还是 JPG、压得多小，都不影响这几个数。")
                : new LabResult(false, "还不对：" + string.Join("，", wrong));
        }

        // ---------- 实验 3：贴图体检 ----------

        public static void BreakSettings()
        {
            Space.Reset();

            var normal = Importer(WallNormal);
            normal.textureType = TextureImporterType.Default;
            normal.sRGBTexture = true;
            normal.SaveAndReimport();

            var icon = Importer(Icon);
            icon.maxTextureSize = 32;
            icon.mipmapEnabled = true;
            icon.SaveAndReimport();

            var wall = Importer(Wall);
            wall.isReadable = true;
            wall.textureCompression = TextureImporterCompression.Uncompressed;
            wall.SaveAndReimport();
        }

        public static LabResult CheckSettings()
        {
            if (new[] { Wall, WallNormal, Icon }.Any(f => Importer(f) == null))
                return new LabResult(false, "有贴图找不到了，请先重置环境。");

            var problems = new List<string>();
            if (Importer(WallNormal).textureType != TextureImporterType.NormalMap)
                problems.Add("墙面的明暗不对：有一张贴图没被当成它真正的用途。");
            if (Importer(Icon).maxTextureSize < 256)
                problems.Add("图标还是糊的。");
            if (Importer(Icon).mipmapEnabled)
                problems.Add("图标按固定大小显示，却多带了一份用不上的数据。");
            if (Importer(Wall).isReadable)
                problems.Add("墙面贴图在 CPU 内存里多存了一份。");
            if (Importer(Wall).textureCompression == TextureImporterCompression.Uncompressed)
                problems.Add("墙面贴图没有压缩，占用是正常的好几倍。");

            return problems.Count == 0
                ? new LabResult(true, "五个问题都修好了。")
                : new LabResult(false, $"还剩 {problems.Count} 个问题：\n· " + string.Join("\n· ", problems));
        }

        // ---------- 实验 4：平台覆盖 ----------

        public static LabResult CheckOverride()
        {
            var wall = Importer(Wall);
            if (wall == null)
                return new LabResult(false, "找不到 T_Wall，请先重置环境。");

            var platform = wall.GetPlatformTextureSettings("Standalone");
            if (!platform.overridden)
                return new LabResult(false, "电脑平台还没有勾选 Override。");
            if (platform.maxTextureSize != 512 || platform.format != TextureImporterFormat.BC7)
                return new LabResult(false, $"电脑平台现在是 {platform.maxTextureSize} / {platform.format}，目标是 512 / BC7。");
            if (wall.maxTextureSize < 1024)
                return new LabResult(false, "Default 页签也被改小了，其他平台会受影响。请改回 1024 以上。");

            var texture = Space.Load<Texture2D>(Wall);
            return new LabResult(true, $"当前平台的导入结果是 {texture.width}×{texture.height} {texture.format}，其他平台仍用 Default 的设置。");
        }

        // ---------- 实验 5：自动设置 ----------

        static string AutoFolder => Space.Work + "/AutoImport";

        public static LabResult CheckRules()
        {
            var button = AutoFolder + "/UI/T_Button.png";
            var rock = AutoFolder + "/Scene/T_Rock.png";
            var rockNormal = AutoFolder + "/Scene/T_Rock_N.png";
            var outside = Space.Work + "/T_Outside.png";
            try
            {
                CleanupRules();
                Directory.CreateDirectory(AutoFolder + "/UI");
                Directory.CreateDirectory(AutoFolder + "/Scene");
                foreach (var path in new[] { button, rock, rockNormal, outside })
                    File.Copy($"{Space.Golden}/{Icon}", path);
                AssetDatabase.Refresh();

                TextureImporter At(string path) => (TextureImporter)AssetImporter.GetAtPath(path);
                var problems = new List<string>();
                if (At(button).textureType != TextureImporterType.Sprite)
                    problems.Add("规则 1：UI/T_Button.png 应该是 Sprite。");
                if (At(button).mipmapEnabled)
                    problems.Add("规则 1：UI/T_Button.png 应该关闭 mipmap。");
                if (At(rock).maxTextureSize != 1024)
                    problems.Add($"规则 2：Scene/T_Rock.png 的 Max Size 应该是 1024，现在是 {At(rock).maxTextureSize}。");
                if (At(rockNormal).textureType != TextureImporterType.NormalMap)
                    problems.Add("规则 3：Scene/T_Rock_N.png 应该是 Normal map。");
                if (At(rock).textureType != TextureImporterType.Default)
                    problems.Add("规则 3：没有 _N 后缀的 T_Rock.png 不应该变成别的类型。");
                if (At(outside).textureType != TextureImporterType.Default || At(outside).maxTextureSize != 2048 || !At(outside).mipmapEnabled)
                    problems.Add("AutoImport 目录外的贴图也被改了，规则的范围太大。");
                if (problems.Count > 0)
                    return new LabResult(false, string.Join("\n", problems));

                // 进阶：手工改过的设置，再次导入时不应该被规则覆盖。
                var importer = At(rock);
                importer.maxTextureSize = 256;
                importer.SaveAndReimport();
                return At(rock).maxTextureSize == 256
                    ? new LabResult(true, "三条规则都生效，也没有影响别处；手工修改能保留下来，进阶要求也达到了。")
                    : new LabResult(true, "三条规则都生效，也没有影响别处。\n进阶：把 T_Rock 手工改成 256 后又被规则改回 1024 了，试试让规则只在第一次导入时生效。");
            }
            finally
            {
                CleanupRules();
            }
        }

        static void CleanupRules()
        {
            AssetDatabase.DeleteAsset(AutoFolder);
            AssetDatabase.DeleteAsset(Space.Work + "/T_Outside.png");
        }
    }
}
