using System;
using System.IO;
using System.Linq;
using AssetCourse.Common.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AssetCourse.Stage04.Editor
{
    public class Stage04Window : EditorWindow
    {
        static readonly string[] k_YesNo = { "先猜一下", "在包里", "不在" };

        [SerializeField] int[] m_ContentGuesses = new int[Stage04Lab.ContentQuiz.Length];
        [SerializeField] int[] m_UpdateGuesses = new int[Stage04Lab.UpdateQuiz.Length];
        [SerializeField] BundleSet m_First, m_PlanSet;
        [SerializeField] bool m_SkinWasMissing;
        [SerializeField] string m_SkinCompare;
        [SerializeField] bool m_HasFirst, m_HasPlanSet, m_ShowContents;
        readonly int[] m_UpdateActual = new int[Stage04Lab.UpdateQuiz.Length];
        readonly LabResult?[] m_Results = new LabResult?[9];
        (string name, long size, double openMs)[] m_Compression;
        Vector2 m_Scroll;

        [MenuItem("Asset Course/Stage 04 AssetBundle")]
        static void Open() => GetWindow<Stage04Window>("Stage 04").minSize = new Vector2(520, 560);

        void OnGUI()
        {
            m_Scroll = EditorGUILayout.BeginScrollView(m_Scroll);
            EditorGUIUtility.labelWidth = 240;
            LabGui.Header(Stage04Lab.Space);
            EditorGUILayout.HelpBox("这里只打 AssetBundle，不打整个游戏，每次几秒。输出在 Build/AssetCourse/Stage04/。", MessageType.None);

            DrawContentQuiz();
            DrawDependency();

            LabGui.Section("实验 3  消灭重复资源", "修改下面的分包方案，让每个资源只存一份。");
            DrawPlan();
            if (GUILayout.Button("打包并检查重复"))
                Later(() => m_Results[3] = Stage04Lab.CheckDuplicates(BuildPlan()));
            LabGui.Result(m_Results[3]);
            DrawContents();

            DrawCompression();
            DrawUpdateQuiz();

            LabGui.Section("实验 6  重复资源查找器", "完成 Editor/Exercise/DuplicateFinder.cs。");
            if (GUILayout.Button("检查"))
                Later(() => m_Results[6] = Stage04Lab.CheckFinder());
            LabGui.Result(m_Results[6]);

            LabGui.Section("实验 7  设计分包方案", "继续修改实验 3 的方案，让五项指标同时达标。");
            if (GUILayout.Button("打包并检查指标"))
                Later(() => m_Results[7] = Stage04Lab.CheckDesign(BuildPlan()));
            if (m_HasPlanSet)
                foreach (var (label, value, limit, isSize) in Stage04Lab.Measure(m_PlanSet))
                    EditorGUILayout.LabelField((value <= limit ? "✓ " : "✗ ") + label,
                        isSize ? $"{Stage04Lab.Kb(value)}（目标 {Stage04Lab.Kb(limit)} 以内）" : $"{value}（目标不超过 {limit}）");
            LabGui.Result(m_Results[7]);

            DrawSkin();
            EditorGUILayout.EndScrollView();
        }

        void DrawSkin()
        {
            LabGui.Section("实验 8  事故：改了程序集名", "程序员把 AssetCourse.Stage04.Skin.asmdef 里的 name 改了，工程里一切正常，玩家手上的旧包却出了问题。");
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("1. 打出“旧包”"))
                    Later(() => { Stage04Lab.BuildSkin(); m_SkinWasMissing = false; m_SkinCompare = null; });
                if (GUILayout.Button("2. 找到 asmdef"))
                    EditorGUIUtility.PingObject(AssetDatabase.LoadMainAssetAtPath(Stage04Lab.SkinAsmdef));
                using (new EditorGUI.DisabledScope(!Stage04Lab.HasSkinBundle))
                    if (GUILayout.Button("3. 加载旧包比较"))
                        Later(() =>
                        {
                            var (project, bundle) = Stage04Lab.CompareSkin();
                            m_SkinWasMissing |= bundle == null;
                            m_SkinCompare = $"工程里的 prefab：{project ?? "脚本丢失"}\n旧包里的 prefab：{bundle ?? "脚本丢失"}";
                        });
            }

            if (!string.IsNullOrEmpty(m_SkinCompare))
                EditorGUILayout.HelpBox(m_SkinCompare, MessageType.None);
            if (GUILayout.Button("4. 修好之后检查"))
                Later(() => m_Results[8] = Stage04Lab.CheckSkin(m_SkinWasMissing));
            LabGui.Result(m_Results[8]);
        }

        void OnDisable() => Stage04Lab.ClearShown();

        void DrawContentQuiz()
        {
            LabGui.Section("实验 1  包里有什么", "只指定了 Knight.prefab 一个资源，打成 knight 包。下面这些在不在包里？");
            for (var i = 0; i < Stage04Lab.ContentQuiz.Length; i++)
                m_ContentGuesses[i] = EditorGUILayout.Popup(Stage04Lab.ContentQuiz[i].label, m_ContentGuesses[i], k_YesNo);
            using (new EditorGUI.DisabledScope(m_ContentGuesses.Contains(0)))
                if (GUILayout.Button("打包并揭晓"))
                    Later(() =>
                    {
                        m_First = Stage04Lab.BuildFirst();
                        m_HasFirst = true;
                    });
            if (!m_HasFirst)
                return;

            var bundle = m_First.bundles[0];
            var text = $"knight 包共 {Stage04Lab.Kb(bundle.size)}（压缩后）";
            for (var i = 0; i < Stage04Lab.ContentQuiz.Length; i++)
            {
                var (label, actual, reason) = Stage04Lab.ContentQuiz[i];
                var inside = actual(bundle);
                text += $"\n{(inside == (m_ContentGuesses[i] == 1) ? "✓" : "✗")} {label}：{(inside ? "在" : "不在")}。{reason}";
            }

            EditorGUILayout.HelpBox(text, MessageType.None);
        }

        void DrawDependency()
        {
            LabGui.Section("实验 2  依赖", "knight 包只有 prefab，材质和 shader 在 materials 包，贴图在 textures 包。先打开场景，再依次点下面的按钮。");
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("只开 knight"))
                    Later(() => Stage04Lab.ShowKnight("knight"));
                if (GUILayout.Button("+ materials"))
                    Later(() => Stage04Lab.ShowKnight("materials", "knight"));
                if (GUILayout.Button("+ textures"))
                    Later(() => Stage04Lab.ShowKnight("textures", "materials", "knight"));
                if (GUILayout.Button("清除"))
                    Later(Stage04Lab.ClearShown);
            }

            EditorGUILayout.LabelField("然后完成 Runtime/Exercise/BundleLoader.cs，让它自动处理依赖。", EditorStyles.miniLabel);
            if (GUILayout.Button("检查我的加载代码"))
                Later(() => m_Results[2] = Stage04Lab.CheckLoader());
            LabGui.Result(m_Results[2]);
        }

        void DrawPlan()
        {
            var plan = Stage04Lab.Plan;
            if (plan == null)
            {
                EditorGUILayout.HelpBox("找不到 BundlePlan.asset，请重置环境。", MessageType.Warning);
                return;
            }

            EditorGUILayout.LabelField("资源", "包名（留空 = 不指定，由 Unity 自动处理）", EditorStyles.miniBoldLabel);
            var serialized = new SerializedObject(plan);
            var entries = serialized.FindProperty("entries");
            for (var i = 0; i < entries.arraySize; i++)
            {
                var entry = entries.GetArrayElementAtIndex(i);
                var asset = entry.FindPropertyRelative("asset").objectReferenceValue;
                EditorGUILayout.DelayedTextField(entry.FindPropertyRelative("bundle"),
                    new GUIContent(asset == null ? "（丢失）" : Path.GetFileName(AssetDatabase.GetAssetPath(asset))));
            }

            serialized.ApplyModifiedProperties();
        }

        BundleSet BuildPlan()
        {
            AssetDatabase.SaveAssetIfDirty(Stage04Lab.Plan);
            m_PlanSet = Stage04Lab.BuildPlan();
            m_HasPlanSet = true;
            return m_PlanSet;
        }

        void DrawContents()
        {
            if (!m_HasPlanSet)
                return;
            m_ShowContents = EditorGUILayout.Foldout(m_ShowContents, "查看每个包的内容", true);
            if (!m_ShowContents)
                return;
            foreach (var b in m_PlanSet.bundles)
                EditorGUILayout.HelpBox($"{b.name}  {Stage04Lab.Kb(b.size)}（压缩后）" +
                                        (b.dependencies.Length > 0 ? "，依赖 " + string.Join("、", b.dependencies) : "") + "\n" +
                                        string.Join("\n", b.items.Where(i => i.size > 500 && (i.path.StartsWith("Assets/") || i.path.StartsWith("Packages/")))
                                            .Select(i => $"    {Path.GetFileName(i.path)}  {i.size / 1024f:0.0} KB")), MessageType.None);
        }

        void DrawCompression()
        {
            LabGui.Section("实验 4  压缩方式", "先猜：三种方式里哪种最小？哪种打开最慢？再点按钮实测。");
            if (GUILayout.Button("测一测"))
                Later(() => m_Compression = Stage04Lab.MeasureCompression());
            if (m_Compression == null)
                return;
            foreach (var (name, size, ms) in m_Compression)
                EditorGUILayout.LabelField(name, $"{Stage04Lab.Kb(size)}，打开耗时 {ms:0.0} ms");
        }

        void DrawUpdateQuiz()
        {
            LabGui.Section("实验 5  改动会影响哪些包", "hero_a 和 hero_b 都依赖 common（共享材质、贴图、shader）。变了的包，玩家就要重新下载。");
            for (var i = 0; i < Stage04Lab.UpdateQuiz.Length; i++)
            {
                var (change, label, reason) = Stage04Lab.UpdateQuiz[i];
                var index = i;
                using (new EditorGUILayout.HorizontalScope())
                {
                    using (new EditorGUI.DisabledScope(m_UpdateActual[i] != 0))
                        m_UpdateGuesses[i] = EditorGUILayout.Popup(label, m_UpdateGuesses[i], Stage04Lab.UpdateChoices);
                    using (new EditorGUI.DisabledScope(m_UpdateGuesses[i] == 0))
                        if (GUILayout.Button("揭晓", GUILayout.Width(50)))
                            Later(() => m_UpdateActual[index] = Stage04Lab.ToChoice(UpdateProbe.Run(change)));
                }

                if (m_UpdateActual[i] > 0)
                    EditorGUILayout.HelpBox($"{(m_UpdateActual[i] == m_UpdateGuesses[i] ? "猜对了" : "猜错了")}：{Stage04Lab.UpdateChoices[m_UpdateActual[i]]}。{reason}", MessageType.None);
            }
        }

        // 打包会打断界面布局，所以等这一帧画完再开始。
        void Later(Action action) => EditorApplication.delayCall += () =>
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            try
            {
                action();
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorUtility.DisplayDialog("没有完成", e.Message, "知道了");
            }

            Repaint();
        };
    }
}
