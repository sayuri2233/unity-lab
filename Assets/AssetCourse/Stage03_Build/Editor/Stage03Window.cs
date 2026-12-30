using System;
using System.IO;
using System.Linq;
using AssetCourse.Common.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AssetCourse.Stage03.Editor
{
    public class Stage03Window : EditorWindow
    {
        static readonly string[] k_Choices = { "先猜一下", "会进包", "不会" };

        [SerializeField] int[] m_Guesses = new int[Stage03Lab.Quiz.Length];
        [SerializeField] bool m_QuizRevealed;
        [SerializeField] int m_SceneFile, m_PixelFile, m_ResourceFile, m_ScriptFile;
        [SerializeField] string m_PrefabParent;
        [SerializeField] Scenario m_Viewing;
        [SerializeField] bool m_OnlyCourse = true;
        [SerializeField] string m_Chain;
        readonly LabResult?[] m_Results = new LabResult?[7];
        Vector2 m_Scroll;

        [MenuItem("Asset Course/Stage 03 进包")]
        static void Open() => GetWindow<Stage03Window>("Stage 03").minSize = new Vector2(500, 560);

        void OnGUI()
        {
            m_Scroll = EditorGUILayout.BeginScrollView(m_Scroll);
            EditorGUIUtility.labelWidth = 210;
            LabGui.Header(Stage03Lab.Space);
            EditorGUILayout.HelpBox("本阶段会真的打包。第一次约 2 分钟，之后通常 10～40 秒，期间 Editor 不能操作。\n" +
                                    "包在 Build/AssetCourse/Stage03/，不会改动你的 Scene List 和 Player 设置。", MessageType.None);

            DrawQuiz();

            LabGui.Section("实验 2  读懂报告", "用下面的“报告查看器”看 Quiz 的报告，找出它们各在哪个文件里。");
            FilePopup("① Quiz 场景里的物体", ref m_SceneFile);
            FilePopup("② T_InScene 的像素", ref m_PixelFile);
            FilePopup("③ T_InResources 的像素", ref m_ResourceFile);
            FilePopup("④ QuizReferences.cs", ref m_ScriptFile);
            m_PrefabParent = EditorGUILayout.TextField(new GUIContent("⑤ 谁引用了 M_NeverSpawned"), m_PrefabParent);
            LabGui.Buttons(ref m_Results[2], null, () => Stage03Lab.CheckReading(m_SceneFile, m_PixelFile, m_ResourceFile, m_ScriptFile, m_PrefabParent));

            LabGui.Section("实验 3  包体瘦身", "商店场景的资源有 8.2 MB，减到 1 MB 以内，正在用的图不能少。");
            BuildButtons(Scenario.Shop, 3, Stage03Lab.CheckShop);

            LabGui.Section("实验 4  shader variant", "修改 Work/Hero.shader，把 16 个 variant 减到 6 个，受击闪白不能失效。");
            BuildButtons(Scenario.Variants, 4, Stage03Lab.CheckVariants);
            if (LabBuild.Load(Scenario.Variants) is { variants: { Count: > 0 } } v)
                EditorGUILayout.LabelField($"上次打包有 {v.variants.Count} 个：" + string.Join("，", v.variants), EditorStyles.wordWrappedMiniLabel);

            LabGui.Section("实验 5  代码裁剪", "Editor 里正常，打包后宝石奖励创建失败。修改 Runtime/Exercise/Rewards.cs 修好它。");
            BuildButtons(Scenario.Rewards, 5, Stage03Lab.CheckStripping);

            LabGui.Section("实验 6  包体守门员", "完成 Editor/Exercise/BuildGuard.cs。");
            LabGui.Buttons(ref m_Results[6], null, Stage03Lab.CheckGuard);

            DrawViewer();
            EditorGUILayout.EndScrollView();
        }

        void DrawQuiz()
        {
            LabGui.Section("实验 1  什么会进包", "全部猜完再打包，结果取自真实的打包报告。");
            for (var i = 0; i < Stage03Lab.Quiz.Length; i++)
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField(Stage03Lab.Quiz[i].label);
                    using (new EditorGUI.DisabledScope(m_QuizRevealed))
                        m_Guesses[i] = EditorGUILayout.Popup(m_Guesses[i], k_Choices, GUILayout.Width(100));
                }

            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(m_Guesses.Contains(0)))
                    if (GUILayout.Button("打包并揭晓"))
                        Build(Scenario.Quiz, _ => m_QuizRevealed = true);
                if (GUILayout.Button("重新猜", GUILayout.Width(80)))
                {
                    m_Guesses = new int[Stage03Lab.Quiz.Length];
                    m_QuizRevealed = false;
                }
            }

            if (!m_QuizRevealed || LabBuild.Load(Scenario.Quiz) is not { } record)
                return;
            var right = 0;
            var text = "";
            for (var i = 0; i < Stage03Lab.Quiz.Length; i++)
            {
                var (label, actual, reason) = Stage03Lab.Quiz[i];
                var included = actual(record);
                var ok = included == (m_Guesses[i] == 1);
                right += ok ? 1 : 0;
                text += $"\n{(ok ? "✓" : "✗")} {label}：{(included ? "会" : "不会")}。{reason}";
            }
            EditorGUILayout.HelpBox($"猜对 {right} / {Stage03Lab.Quiz.Length}{text}", MessageType.None);
        }

        static void FilePopup(string label, ref int value) => value = EditorGUILayout.Popup(label, value, Stage03Lab.FileChoices);

        void BuildButtons(Scenario scenario, int index, Func<BuildRecord, LabResult> check)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("打开场景") && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                    EditorSceneManager.OpenScene($"{Stage03Lab.Space.Work}/{scenario}.unity");
                if (GUILayout.Button("打包并检查"))
                    Build(scenario, record => m_Results[index] = check(record));
                using (new EditorGUI.DisabledScope(!File.Exists(LabBuild.ExePath(scenario))))
                    if (GUILayout.Button("运行这个包"))
                        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Path.GetFullPath(LabBuild.ExePath(scenario)),
                            "-screen-fullscreen 0 -screen-width 1280 -screen-height 720") { UseShellExecute = true });
            }

            LabGui.Result(m_Results[index]);
        }

        // 打包会打断界面布局，所以等这一帧画完再开始。
        void Build(Scenario scenario, Action<BuildRecord> done) => EditorApplication.delayCall += () =>
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            AssetDatabase.SaveAssets();
            try
            {
                done(LabBuild.Run(scenario));
                m_Viewing = scenario;
                m_Chain = null;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorUtility.DisplayDialog("打包失败", e.Message, "知道了");
            }

            Repaint();
        };

        void DrawViewer()
        {
            LabGui.Section("报告查看器", "最近一次打包的内容，从大到小。点“为什么”查看是谁把它带进来的。");
            using (new EditorGUILayout.HorizontalScope())
            {
                m_Viewing = (Scenario)EditorGUILayout.EnumPopup(m_Viewing);
                m_OnlyCourse = EditorGUILayout.ToggleLeft("只看本实验的资源", m_OnlyCourse, GUILayout.Width(140));
            }

            if (LabBuild.Load(m_Viewing) is not { } record)
            {
                EditorGUILayout.HelpBox("这个场景还没有打过包。", MessageType.None);
                return;
            }

            if (!string.IsNullOrEmpty(m_Chain))
                EditorGUILayout.HelpBox(m_Chain, MessageType.Info);

            foreach (var e in record.entries.Where(e => !m_OnlyCourse || e.path.StartsWith(Stage03Lab.Space.Root)).Take(40))
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField(string.IsNullOrEmpty(e.path) ? "（内置）" : Path.GetFileName(e.path), GUILayout.MinWidth(130));
                    EditorGUILayout.LabelField(e.type, GUILayout.Width(95));
                    EditorGUILayout.LabelField(e.size >= 1024 ? $"{e.size / 1024f:0.0} KB" : $"{e.size} B", GUILayout.Width(75));
                    EditorGUILayout.LabelField(e.file, GUILayout.Width(170));
                    if (GUILayout.Button("为什么", GUILayout.Width(52)))
                    {
                        var chain = WhyInBuild.FindChain($"{Stage03Lab.Space.Work}/{m_Viewing}.unity", e.path);
                        m_Chain = chain == null
                            ? $"从 {m_Viewing}.unity 找不到通向它的引用，它来自项目设置或引擎本身。"
                            : string.Join("\n    ↓ 引用了\n", chain.Select(Path.GetFileName));
                    }
                }
        }
    }
}
