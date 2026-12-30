using System;
using System.IO;
using UnityEditor;

namespace AssetCourse.Stage02.Editor
{
    /// <summary>实验 5 参考答案。先自己写，再来对照。</summary>
    public class TextureRules : AssetPostprocessor
    {
        const string k_Folder = "Assets/AssetCourse/Stage02_Import/Work/AutoImport/";

        // 规则变了就加 1，Unity 会让贴图重新导入，用上新规则。
        public override uint GetVersion() => 1;

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(k_Folder))
                return;

            // 进阶：已经有 .meta 说明不是第一次导入，保留手工修改。
            if (!assetImporter.importSettingsMissing)
                return;

            var importer = (TextureImporter)assetImporter;

            if (assetPath.Contains("/UI/"))
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.mipmapEnabled = false;
            }

            if (assetPath.Contains("/Scene/"))
                importer.maxTextureSize = 1024;

            if (Path.GetFileNameWithoutExtension(assetPath).EndsWith("_N", StringComparison.Ordinal))
                importer.textureType = TextureImporterType.NormalMap;
        }
    }
}
