using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace AssetCourse.Stage04.Editor
{
    /// <summary>
    /// 实验 5：在一套临时资源上做一个改动，前后各打一次包，比较哪些包的内容变了。
    /// 结构：hero_a（A.prefab）和 hero_b（B.prefab）都依赖 common（共享材质、贴图和 shader）。
    /// </summary>
    public static class UpdateProbe
    {
        public enum Change { Nothing, SharedTexture, HeroMaterial, RenameSharedTexture, AddToCommon, MoveMaterialOut, RenameBundle }

        const string k_Folder = Stage04Lab.Root + "/Probe";
        const string k_Shader = "Packages/com.unity.render-pipelines.universal/Shaders/Unlit.shader";
        static readonly string k_Output = BundleTool.OutputRoot + "/UpdateProbe";

        static string P(string file) => k_Folder + "/" + file;

        /// <returns>内容发生变化的包</returns>
        public static string[] Run(Change change)
        {
            try
            {
                CreateAssets();
                var heroA = new[] { P("A.prefab") };
                var common = new[] { P("M_Common.mat"), k_Shader };
                var before = Build(heroA, common, "common");

                var commonName = "common";
                switch (change)
                {
                    case Change.SharedTexture:
                        WritePng("T_Common.png", 99);
                        break;
                    case Change.HeroMaterial:
                        var material = AssetDatabase.LoadAssetAtPath<Material>(P("M_A.mat"));
                        material.SetColor("_BaseColor", Color.red);
                        EditorUtility.SetDirty(material);
                        break;
                    case Change.RenameSharedTexture:
                        AssetDatabase.RenameAsset(P("T_Common.png"), "T_Renamed");
                        break;
                    case Change.AddToCommon:
                        common = common.Append(P("T_Extra.png")).ToArray();
                        break;
                    case Change.MoveMaterialOut:
                        heroA = heroA.Append(P("M_Common.mat")).ToArray();
                        common = new[] { k_Shader };
                        break;
                    case Change.RenameBundle:
                        commonName = "shared";
                        break;
                }

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                var after = Build(heroA, common, commonName);
                return before.Keys.Where(k => before[k] != after[k]).OrderBy(k => k).ToArray();
            }
            finally
            {
                AssetDatabase.DeleteAsset(k_Folder);
            }
        }

        static Dictionary<string, string> Build(string[] heroA, string[] common, string commonName)
        {
            if (Directory.Exists(k_Output))
                Directory.Delete(k_Output, true);
            Directory.CreateDirectory(k_Output);
            BuildPipeline.BuildAssetBundles(k_Output,
                new[] { BundleTool.Bundle("hero_a", heroA), BundleTool.Bundle("hero_b", P("B.prefab")), BundleTool.Bundle(commonName, common) },
                BuildAssetBundleOptions.ChunkBasedCompression, EditorUserBuildSettings.activeBuildTarget);

            using var md5 = MD5.Create();
            string Hash(string name) => BitConverter.ToString(md5.ComputeHash(File.ReadAllBytes($"{k_Output}/{name}")));
            return new Dictionary<string, string> { ["common"] = Hash(commonName), ["hero_a"] = Hash("hero_a"), ["hero_b"] = Hash("hero_b") };
        }

        static void CreateAssets()
        {
            AssetDatabase.DeleteAsset(k_Folder);
            AssetDatabase.CreateFolder(Stage04Lab.Root, "Probe");
            WritePng("T_A.png", 1);
            WritePng("T_B.png", 2);
            WritePng("T_Common.png", 3);
            WritePng("T_Extra.png", 4);
            AssetDatabase.Refresh();

            var common = CreateMaterial("M_Common.mat", "T_Common.png");
            foreach (var hero in new[] { "A", "B" })
            {
                var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                quad.GetComponent<MeshRenderer>().sharedMaterials = new[] { CreateMaterial($"M_{hero}.mat", $"T_{hero}.png"), common };
                PrefabUtility.SaveAsPrefabAsset(quad, P(hero + ".prefab"));
                Object.DestroyImmediate(quad);
            }

            AssetDatabase.SaveAssets();
        }

        static Material CreateMaterial(string file, string texture)
        {
            var material = new Material(AssetDatabase.LoadAssetAtPath<Shader>(k_Shader));
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(P(texture)));
            AssetDatabase.CreateAsset(material, P(file));
            return material;
        }

        static void WritePng(string file, int seed)
        {
            var texture = new Texture2D(64, 64, TextureFormat.RGB24, false);
            var bytes = new byte[64 * 64 * 3];
            new System.Random(seed).NextBytes(bytes);
            texture.LoadRawTextureData(bytes);
            File.WriteAllBytes(P(file), texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
        }
    }
}
