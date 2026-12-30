using System;
using System.IO;
using UnityEditor;
using UnityEditor.PackageManager.Requests;
using UnityEngine;

namespace AssetCourse.Stage02.Editor
{
    /// <summary>
    /// 实验 5 的练习：贴图放进指定目录，就自动用上正确的导入设置。只需要改这个文件。
    ///
    /// 规则 1：UI/ 目录下的贴图 -> Sprite，关闭 mipmap
    /// 规则 2：Scene/ 目录下的贴图 -> Max Size 为 1024
    /// 规则 3：文件名以 _N 结尾的贴图 -> Normal map
    /// 进阶：手工改过的设置，再次导入时不要被规则覆盖
    /// </summary>
    public class TextureRules : AssetPostprocessor
    {
        // ==================== API 清单 ====================
        // 每一组解决一件事，从中选合适的，也有用不上的。
        //
        // 【1】什么时候执行（继承 AssetPostprocessor 后，写出同名方法，Unity 就会自动调用）
        //   void OnPreprocessTexture()
        //       贴图导入之前。此时改设置，会用在这次导入上。
        //   void OnPostprocessTexture(Texture2D texture)
        //       贴图导入之后。可以改像素，这时再改设置已经晚了。
        //   void OnPreprocessModel()
        //       模型导入之前。
        //   static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        //       一批资源全部处理完之后，适合做统计和检查。
        //
        // 【2】拿到当前资源（继承来的属性，直接用）
        //   string        assetPath        例如 "Assets/.../UI/T_Button.png"，用 '/' 分隔
        //   AssetImporter assetImporter    当前的 importer，贴图要转换：(TextureImporter)assetImporter
        //
        // 【3】判断路径和名字
        //   bool   assetPath.StartsWith("Assets/...")
        //   bool   assetPath.Contains("/UI/")
        //   string Path.GetFileNameWithoutExtension(assetPath)     -> "T_Rock_N"
        //   bool   name.EndsWith("_N", StringComparison.Ordinal)
        //
        // 【4】修改 TextureImporter 的设置
        //   importer.textureType        = TextureImporterType.Default / NormalMap / Sprite
        //   importer.mipmapEnabled      = true / false
        //   importer.maxTextureSize     = 32 ~ 16384，取 2 的幂
        //   importer.sRGBTexture        = true（颜色图）/ false（数据图）
        //   importer.isReadable         = true / false
        //   importer.textureCompression = TextureImporterCompression.Compressed / Uncompressed ...
        //
        // 【5】进阶
        //   bool assetImporter.importSettingsMissing    还没有 .meta，也就是第一次导入时为 true
        //   uint GetVersion()                           override 它；规则变了就把返回值加 1
        // ==================================================

        const string k_Folder = "Assets/AssetCourse/Stage02_Import/Work/AutoImport/";

        void OnPreprocessTexture()
        {
            // 这个方法会对整个项目的贴图调用，所以第一步永远是限定范围。不要删掉这两行。
            if (!assetPath.StartsWith(k_Folder))
                return;
            if (!assetPath.EndsWith(".png") && !assetPath.EndsWith(".jpg") && !assetPath.EndsWith(".tga"))
                return;
            if (!assetImporter.importSettingsMissing)
                return;
            var importer = assetImporter as TextureImporter;
            // TODO: 在这里写你的规则。
            // ((TextureImporter)assetImporter).
            if (assetPath.Contains("/UI"))
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.mipmapEnabled = false;
            }
            else if (assetPath.Contains("/Scene"))
            {
                importer.maxTextureSize = 1024;
            }
            if (Path.GetFileNameWithoutExtension(assetPath).EndsWith("_N"))
            {
                importer.textureType = TextureImporterType.NormalMap;
            }
        }
        public override uint GetVersion()
        {
            return 1;
        }
    }
}
