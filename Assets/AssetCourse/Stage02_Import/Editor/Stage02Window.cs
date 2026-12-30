using System.IO;
using AssetCourse.Common.Editor;
using UnityEditor;
using UnityEngine;

namespace AssetCourse.Stage02.Editor
{
    public class Stage02Window : EditorWindow
    {
        static readonly (ImportProbe.Operation op, string label, string reason)[] k_Quiz =
        {
            (ImportProbe.Operation.Touch, "只改文件的修改时间，内容不变", "Unity 发现时间变了，会再比较内容的 hash，内容没变就不导入。"),
            (ImportProbe.Operation.Content, "修改图片内容", "输入变了，旧结果不能用。"),
            (ImportProbe.Operation.Setting, "修改 .meta 里的 Max Size", "导入设置也是输入的一部分。"),
            (ImportProbe.Operation.SettingBack, "用 git 把 Max Size 还原成旧值", "这组输入以前导入过，结果还在 Library 里，直接取用。"),
            (ImportProbe.Operation.Move, "移动到别的文件夹，文件名不变", "内容和设置都没变，路径里的目录不影响结果。"),
            (ImportProbe.Operation.Rename, "只改文件名", "实测会重新导入，说明文件名也算输入。"),
            (ImportProbe.Operation.Reimport, "什么都没改，右键 Reimport", "Reimport 是强制导入，不查缓存。"),
        };

        static readonly string[] k_Choices = { "先猜一下", "会重新导入", "不会" };

        [SerializeField] float m_Raw, m_Mips, m_Dxt1;
        [SerializeField] bool m_ShowTable;
        [SerializeField] bool m_ShowPrimer = true;
        readonly TexturePrimer m_Primer = new();
        [SerializeField] int[] m_Guesses = new int[7];
        readonly bool?[] m_Actual = new bool?[7];
        LabResult? m_Lab1, m_Lab3, m_Lab4, m_Lab5;
        Vector2 m_Scroll;

        [MenuItem("Asset Course/Stage 02 导入")]
        static void Open() => GetWindow<Stage02Window>("Stage 02").minSize = new Vector2(460, 520);

        void OnDisable() => m_Primer.Dispose();

        void OnGUI()
        {
            m_Scroll = EditorGUILayout.BeginScrollView(m_Scroll);
            LabGui.Header(Stage02Lab.Space);

            LabGui.Section("前置  认识贴图", "不清楚压缩格式和 mipmap 的话，先看这里；已经会了就跳过。");
            m_ShowPrimer = EditorGUILayout.Foldout(m_ShowPrimer, "展开演示", true);
            if (m_ShowPrimer)
                m_Primer.Draw();

            LabGui.Section("实验 1  源文件 ≠ 导入结果", "一张 1024×1024 的贴图占多少内存？单位 MB，保留两位小数。");
            m_Raw = EditorGUILayout.FloatField("① RGBA32，无 mipmap", m_Raw);
            m_Mips = EditorGUILayout.FloatField("② RGBA32，有 mipmap", m_Mips);
            m_Dxt1 = EditorGUILayout.FloatField("③ DXT1，有 mipmap", m_Dxt1);
            LabGui.Buttons(ref m_Lab1, null, () => Stage02Lab.CheckMemory(m_Raw, m_Mips, m_Dxt1));
            m_ShowTable = EditorGUILayout.Foldout(m_ShowTable, "导入结果一览（做完实验 1 再看，后面的实验都会用到）", true);
            if (m_ShowTable)
                DrawTable();

            LabGui.Section("实验 2  什么会触发重新导入", "先猜，再点“揭晓”。结果是当场对一张临时贴图做这个操作测出来的。");
            for (var i = 0; i < k_Quiz.Length; i++)
                DrawQuiz(i);

            LabGui.Section("实验 3  事故：贴图体检", "画面不对，内存也偏高。五个问题，都出在导入设置上。");
            LabGui.Buttons(ref m_Lab3, Stage02Lab.BreakSettings, Stage02Lab.CheckSettings);

            LabGui.Section("实验 4  平台覆盖", "让 T_Wall 在电脑平台用 512 / BC7，其他平台不变。");
            LabGui.Buttons(ref m_Lab4, null, Stage02Lab.CheckOverride);

            LabGui.Section("实验 5  自动设置导入参数", "完成 Editor/Exercise/TextureRules.cs。");
            LabGui.Buttons(ref m_Lab5, null, Stage02Lab.CheckRules);
            EditorGUILayout.EndScrollView();
        }

        static void DrawTable()
        {
            foreach (var name in new[] { Stage02Lab.Wall, Stage02Lab.WallNormal, Stage02Lab.Icon })
            {
                var path = Stage02Lab.Space.PathOf(name);
                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                if (texture == null || !File.Exists(path))
                    continue;
                var readable = texture.isReadable ? "，可读写（CPU 内存再加一份）" : "";
                EditorGUILayout.LabelField(name,
                    $"源文件 {new FileInfo(path).Length / 1024f:0} KB  →  {texture.width}×{texture.height} {texture.format}，" +
                    $"{texture.mipmapCount} 层，{Stage02Lab.DataSize(texture) / 1048576f:0.00} MB{readable}", EditorStyles.wordWrappedMiniLabel);
            }
        }

        void DrawQuiz(int i)
        {
            var (op, label, reason) = k_Quiz[i];
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(label);
                using (new EditorGUI.DisabledScope(m_Actual[i].HasValue))
                    m_Guesses[i] = EditorGUILayout.Popup(m_Guesses[i], k_Choices, GUILayout.Width(100));
                using (new EditorGUI.DisabledScope(m_Guesses[i] == 0))
                    if (GUILayout.Button("揭晓", GUILayout.Width(50)))
                        m_Actual[i] = ImportProbe.Run(op);
            }

            if (m_Actual[i] is { } actual)
            {
                var right = actual == (m_Guesses[i] == 1);
                EditorGUILayout.HelpBox($"{(right ? "猜对了" : "猜错了")}：{(actual ? "会重新导入" : "不会重新导入")}。{reason}", MessageType.None);
            }
        }
    }
}
