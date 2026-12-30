using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace AssetCourse.Stage02.Editor
{
    /// <summary>前置知识演示：压缩格式和 mipmap。直接读取源 PNG，不受导入设置影响。</summary>
    public sealed class TexturePrimer
    {
        const int k_Crop = 32;      // 放大观察的区域，单位像素
        const int k_Shrunk = 32;    // 模拟“远处的墙”只占这么多像素
        const int k_ShrunkMip = 5;  // 1024 >> 5 = 32

        static readonly (string label, TextureFormat format, string note)[] k_Formats =
        {
            ("RGBA32", TextureFormat.RGBA32, "不压缩。每像素 4 字节，红绿蓝和透明各 1 字节。"),
            ("DXT1", TextureFormat.DXT1, "每 4×4 像素共 8 字节，平均每像素 0.5 字节。每格只能用 4 种颜色，没有透明通道。"),
            ("DXT5", TextureFormat.DXT5, "每 4×4 像素共 16 字节，平均每像素 1 字节。颜色同 DXT1，多了透明通道。"),
            ("BC7", TextureFormat.BC7, "每 4×4 像素共 16 字节，平均每像素 1 字节。质量明显更好，也支持透明。"),
        };

        readonly List<Object> m_Owned = new();
        readonly Texture2D[] m_Compressed = new Texture2D[k_Formats.Length];
        Texture2D m_Source, m_WithoutMips, m_WithMips;
        int m_Format = 1;
        int m_CameraOffset;

        public void Dispose()
        {
            foreach (var obj in m_Owned)
                Object.DestroyImmediate(obj);
            m_Owned.Clear();
            m_Source = null;
        }

        public void Draw()
        {
            if (m_Source == null)
                Build();

            // ---------- 压缩 ----------
            EditorGUILayout.LabelField($"压缩：把砖墙上 {k_Crop}×{k_Crop} 像素的一小块放大来看", EditorStyles.boldLabel);
            m_Format = GUILayout.Toolbar(m_Format, System.Array.ConvertAll(k_Formats, f => f.label));
            var row = GUILayoutUtility.GetRect(0, 200, GUILayout.ExpandWidth(true));
            var left = new Rect(row.x, row.y, 200, 200);
            var right = new Rect(row.x + 210, row.y, 200, 200);
            GUI.DrawTexture(left, m_Compressed[0]);
            GUI.DrawTexture(right, m_Compressed[m_Format]);
            if (m_Format != 0)
                DrawGrid(right, k_Crop / 4);
            Captions(row, 210, "原图", k_Formats[m_Format].label + (m_Format == 0 ? "" : "，每格是 4×4 像素"));
            EditorGUILayout.HelpBox(k_Formats[m_Format].note, MessageType.None);

            // ---------- mipmap ----------
            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("mipmap：同一张图，预先准备好一串越来越小的副本", EditorStyles.boldLabel);
            row = GUILayoutUtility.GetRect(0, 128, GUILayout.ExpandWidth(true));
            for (int size = 128, x = 0; size >= 8; x += size + 4, size /= 2)
                GUI.DrawTexture(new Rect(row.x + x, row.yMax - size, size, size), m_Source);
            EditorGUILayout.HelpBox("1024 → 512 → 256 → 128 → … → 1，每一级的宽高减半，像素数是上一级的 1/4。\n" +
                                    "总量 = 1 + 1/4 + 1/16 + 1/64 + … ≈ 4/3，也就是只多占 1/3。", MessageType.None);

            EditorGUILayout.LabelField($"为什么需要它：墙离得很远，在屏幕上只占 {k_Shrunk}×{k_Shrunk} 像素时", EditorStyles.boldLabel);
            using (var change = new EditorGUI.ChangeCheckScope())
            {
                m_CameraOffset = EditorGUILayout.IntSlider("拖动：镜头平移", m_CameraOffset, 0, k_Shrunk);
                if (change.changed)
                    SampleFarWall();
            }
            row = GUILayoutUtility.GetRect(0, 200, GUILayout.ExpandWidth(true));
            GUI.DrawTexture(new Rect(row.x, row.y, 200, 200), m_WithoutMips);
            GUI.DrawTexture(new Rect(row.x + 210, row.y, 200, 200), m_WithMips);
            Captions(row, 210, "没有 mipmap：从大图里隔着取点", $"有 mipmap：用 {k_Shrunk}×{k_Shrunk} 那一级");
            EditorGUILayout.HelpBox("左图每 32 个像素只取 1 个，其余都跳过。镜头稍微一动，灰色的砖缝就会突然消失或出现，这就是画面闪烁。\n" +
                                    "右图的每个像素都是一片区域的平均值，移动时变化很平缓。", MessageType.None);
        }

        static void Captions(Rect row, float offset, string left, string right)
        {
            var line = GUILayoutUtility.GetRect(0, 16, GUILayout.ExpandWidth(true));
            GUI.Label(new Rect(row.x, line.y, offset, 16), left, EditorStyles.miniLabel);
            GUI.Label(new Rect(row.x + offset, line.y, 300, 16), right, EditorStyles.miniLabel);
        }

        static void DrawGrid(Rect rect, int cells)
        {
            var color = new Color(1, 1, 1, 0.25f);
            for (var i = 0; i <= cells; i++)
            {
                EditorGUI.DrawRect(new Rect(rect.x + rect.width * i / cells, rect.y, 1, rect.height), color);
                EditorGUI.DrawRect(new Rect(rect.x, rect.y + rect.height * i / cells, rect.width, 1), color);
            }
        }

        void Build()
        {
            m_Source = Own(new Texture2D(2, 2, TextureFormat.RGBA32, true));
            m_Source.LoadImage(File.ReadAllBytes($"{Stage02Lab.Space.Golden}/{Stage02Lab.Wall}"));

            var crop = m_Source.GetPixels(240, 112, k_Crop, k_Crop); // 砖块的一角，颜色变化多
            for (var i = 0; i < k_Formats.Length; i++)
            {
                m_Compressed[i] = Create(k_Crop, crop);
                if (i > 0)
                    EditorUtility.CompressTexture(m_Compressed[i], k_Formats[i].format, TextureCompressionQuality.Normal);
            }

            m_WithoutMips = Create(k_Shrunk, new Color[k_Shrunk * k_Shrunk]);
            m_WithMips = Create(k_Shrunk, new Color[k_Shrunk * k_Shrunk]);
            SampleFarWall();
        }

        /// <summary>镜头平移 m_CameraOffset 个贴图像素后，屏幕上每个像素看到的颜色。</summary>
        void SampleFarWall()
        {
            var size = m_Source.width;
            var step = size / k_Shrunk;
            for (var y = 0; y < k_Shrunk; y++)
                for (var x = 0; x < k_Shrunk; x++)
                {
                    int px = x * step + m_CameraOffset, py = y * step + m_CameraOffset;
                    m_WithoutMips.SetPixel(x, y, m_Source.GetPixel(px % size, py % size));
                    m_WithMips.SetPixel(x, y, m_Source.GetPixelBilinear((float)px / size, (float)py / size, k_ShrunkMip));
                }
            m_WithoutMips.Apply();
            m_WithMips.Apply();
        }

        Texture2D Create(int size, Color[] pixels)
        {
            var texture = Own(new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point });
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }

        T Own<T>(T obj) where T : Object
        {
            obj.hideFlags = HideFlags.HideAndDontSave;
            m_Owned.Add(obj);
            return obj;
        }
    }
}
