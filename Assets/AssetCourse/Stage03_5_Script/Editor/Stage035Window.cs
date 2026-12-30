using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AssetCourse.Common.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static AssetCourse.Stage035.Editor.Stage035Lab;

namespace AssetCourse.Stage035.Editor
{
    public class Stage035Window : EditorWindow
    {
        [SerializeField] int[] m_AssemblyGuesses = new int[AssemblyQuiz.Length];
        [SerializeField] int[] m_VersionGuesses = new int[VersionQuiz.Length];
        [SerializeField] int[] m_SymptomGuesses = new int[SymptomQuiz.Length];
        [SerializeField] int[] m_BackendGuesses = new int[BackendQuiz.Length];
        [SerializeField] bool m_AssemblyShown, m_VersionShown, m_SymptomShown, m_BackendShown;
        [SerializeField] int m_Multiply, m_Shape, m_ClassName, m_IlVersion;
        [SerializeField] string m_CppName, m_TraceName = "GemReward", m_Il;
        readonly LabResult?[] m_Results = new LabResult?[8];
        readonly Dictionary<string[], int[]> m_Answers = new(); // 读 DLL 比较慢，每组题只算一次
        string m_Missing;
        bool[] m_Trace;
        Vector2 m_Scroll;

        [MenuItem("Asset Course/Stage 03.5 脚本构建")]
        static void Open() => GetWindow<Stage035Window>("Stage 03.5").minSize = new Vector2(560, 600);

        void OnEnable() => m_Missing = ScriptBuild.MissingTools();

        void OnGUI()
        {
            m_Scroll = EditorGUILayout.BeginScrollView(m_Scroll);
            EditorGUIUtility.labelWidth = 250;
            LabGui.Header(Stage035Lab.Space);
            DrawBuild();

            LabGui.Section("实验 1  哪个脚本进哪个 DLL", "路径都相对于 Stage03_5_Script 目录。全部选完再揭晓，答案取自 Unity 当前真实的划分。");
            DrawQuiz(ref m_AssemblyGuesses, ref m_AssemblyShown, AssemblyChoices, 230, AssemblyQuiz.Length, i => AssemblyQuiz[i].file, i => ActualAssembly(AssemblyQuiz[i].file), i => AssemblyQuiz[i].reason);

            LabGui.Section("实验 2  同一个 DLL 的三个版本", "Editor 版 → 打包时重新编译（裁剪前）→ 裁剪后。每一项在哪几个版本里？需要先打 IL2CPP 包。");
            DrawQuiz(ref m_VersionGuesses, ref m_VersionShown, VersionChoices, 150, VersionQuiz.Length, i => VersionQuiz[i].label, i => ActualVersion(VersionQuiz[i].name), i => VersionQuiz[i].reason, BuiltIl2Cpp);
            DrawTrace();

            LabGui.Section("实验 4  故障发生在哪一步", "只看现象，判断问题出在流程的第几步。");
            DrawQuiz(ref m_SymptomGuesses, ref m_SymptomShown, StepChoices, 130, SymptomQuiz.Length, i => SymptomQuiz[i].symptom, i => SymptomQuiz[i].step, i => SymptomQuiz[i].reason);

            DrawBackends();

            LabGui.Section("实验 6  事故：IL2CPP 包里公式失效", "修改 Runtime/Exercise/DamageFormula.cs，让它在 Editor 和 IL2CPP 包里都算对。");
            using (new EditorGUI.DisabledScope(m_Missing != null))
                if (GUILayout.Button("打 IL2CPP 包，运行并检查"))
                    Build(ScriptingImplementation.IL2CPP, r => m_Results[6] = CheckFormula(r));
            LabGui.Result(m_Results[6]);

            LabGui.Section("实验 7  程序集体积检查器", "完成 Editor/Exercise/AssemblyGuard.cs。");
            LabGui.Buttons(ref m_Results[7], null, CheckGuard);
            EditorGUILayout.EndScrollView();
        }

        static bool BuiltIl2Cpp => ScriptBuild.Load(ScriptingImplementation.IL2CPP) != null && Directory.Exists(ScriptBuild.Pipeline);

        void DrawBuild()
        {
            if (m_Missing != null)
            {
                EditorGUILayout.HelpBox(m_Missing + "\n装好后重新打开这个窗口。实验 1、4、7 不受影响。", MessageType.Error);
                return;
            }

            LabGui.Section("先做这一步  打一次 IL2CPP 包", "第一次约 5 分钟，期间 Editor 不能操作，正好用来读文档的第一部分。后面的实验都用这一次的结果。");
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(BuiltIl2Cpp ? "重新打 IL2CPP 包" : "打 IL2CPP 包"))
                    Build(ScriptingImplementation.IL2CPP, _ => { });
                if (GUILayout.Button("清理本阶段的包", GUILayout.Width(120)))
                    ScriptBuild.Clean();
            }

            if (ScriptBuild.Load(ScriptingImplementation.IL2CPP) is { } record)
                EditorGUILayout.LabelField($"上次用时 {record.seconds:0} 秒。产物在 {ScriptBuild.Output}/", EditorStyles.wordWrappedMiniLabel);
        }

        void DrawTrace()
        {
            LabGui.Section("实验 3  追踪一个方法", "跟着 Damage.Calculate 走完全程。每个按钮打开一步的产物。");
            if (!BuiltIl2Cpp)
            {
                EditorGUILayout.HelpBox("请先打一次 IL2CPP 包。", MessageType.None);
                return;
            }

            using (new EditorGUILayout.HorizontalScope())
                foreach (var step in ScriptBuild.Steps)
                    if (GUILayout.Button(step))
                        OpenStep(step);

            using (new EditorGUILayout.HorizontalScope())
            {
                m_IlVersion = EditorGUILayout.Popup("看 Damage.Calculate 的 IL", m_IlVersion, new[] { "裁剪前", "裁剪后" });
                if (GUILayout.Button("显示", GUILayout.Width(60)))
                    m_Il = string.IsNullOrEmpty(m_Il) ? DllReader.Il($"{ScriptBuild.Pipeline}/{ScriptBuild.Steps[1 + m_IlVersion]}/AssetCourse.Stage035.dll", "Damage", "Calculate") : null;
            }

            if (!string.IsNullOrEmpty(m_Il))
                EditorGUILayout.TextArea(m_Il, EditorStyles.textArea);

            m_Multiply = EditorGUILayout.Popup("① IL 里做乘法的是哪条指令", m_Multiply, MultiplyChoices);
            m_CppName = EditorGUILayout.TextField(new GUIContent("② 它在 C++ 里的完整名字"), m_CppName);
            m_Shape = EditorGUILayout.Popup("③ 它在 C++ 里是什么", m_Shape, ShapeChoices);
            m_ClassName = EditorGUILayout.Popup("④ 类名 GoldReward 最后存在哪个文件", m_ClassName, NativeChoices);
            LabGui.Buttons(ref m_Results[3], null, () => CheckTrace(m_Multiply, m_CppName, m_Shape, m_ClassName));

            EditorGUILayout.Space(4);
            using (new EditorGUILayout.HorizontalScope())
            {
                m_TraceName = EditorGUILayout.TextField(new GUIContent("追踪器：输入类名或方法名"), m_TraceName);
                if (GUILayout.Button("查", GUILayout.Width(60)))
                    m_Trace = ScriptBuild.Trace(m_TraceName);
            }

            if (m_Trace != null)
                EditorGUILayout.HelpBox(string.Join("    ", m_Trace.Select((found, i) => $"{(found ? "✓" : "✗")} {ScriptBuild.Steps[i]}")), MessageType.None);
        }

        void DrawBackends()
        {
            LabGui.Section("实验 5  选择 backend", "再打一个 CoreCLR 包（约 1～2 分钟），和 IL2CPP 对比，然后给四种需求选 backend。");
            using (new EditorGUI.DisabledScope(m_Missing != null))
                if (GUILayout.Button("打 CoreCLR 包"))
                    Build(ScriptingImplementation.CoreCLR, _ => { });

            foreach (var backend in new[] { ScriptingImplementation.CoreCLR, ScriptingImplementation.IL2CPP })
                if (ScriptBuild.Load(backend) is { } r)
                    EditorGUILayout.LabelField(backend.ToString(), $"打包 {r.seconds:0} 秒，发布大小 {r.shippedSize / 1048576f:0} MB，其中代码 {r.codeSize / 1048576f:0} MB");
            DrawQuiz(ref m_BackendGuesses, ref m_BackendShown, BackendChoices, 100, BackendQuiz.Length, i => BackendQuiz[i].need, i => BackendQuiz[i].backend, i => BackendQuiz[i].reason);
        }

        /// <summary>先猜后揭晓的题目。ready 为 false 时不能揭晓。</summary>
        void DrawQuiz(ref int[] guesses, ref bool shown, string[] choices, float width, int count, Func<int, string> label, Func<int, int> actual, Func<int, string> reason, bool ready = true)
        {
            if (guesses.Length != count)
                guesses = new int[count]; // 课程更新后题目数量可能变化
            for (var i = 0; i < count; i++)
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField(label(i), EditorStyles.wordWrappedLabel);
                    using (new EditorGUI.DisabledScope(shown))
                        guesses[i] = EditorGUILayout.Popup(guesses[i], choices, GUILayout.Width(width));
                }

            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(guesses.Contains(0) || !ready || shown))
                    shown |= GUILayout.Button("揭晓");
                if (GUILayout.Button("重新猜", GUILayout.Width(80)))
                {
                    guesses = new int[count];
                    shown = false;
                    m_Answers.Remove(choices);
                }
            }

            if (!shown || !ready)
                return;
            if (!m_Answers.TryGetValue(choices, out var answers))
                m_Answers[choices] = answers = Enumerable.Range(0, count).Select(actual).ToArray();
            var right = 0;
            var text = "";
            for (var i = 0; i < count; i++)
            {
                var answer = answers[i];
                right += answer == guesses[i] ? 1 : 0;
                text += $"\n{(answer == guesses[i] ? "✓" : "✗")} {label(i)}：{(answer > 0 ? choices[answer] : "查不到")}。{reason(i)}";
            }
            EditorGUILayout.HelpBox($"答对 {right} / {count}{text}", MessageType.None);
        }

        // 打包会打断界面布局，所以等这一帧画完再开始。
        void Build(ScriptingImplementation backend, Action<ScriptRecord> done) => EditorApplication.delayCall += () =>
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            AssetDatabase.SaveAssets();
            try
            {
                done(ScriptBuild.Run(backend));
                m_Answers.Clear();
                m_Trace = null;
                m_Il = null;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorUtility.DisplayDialog("打包失败", e.Message, "知道了");
            }

            Repaint();
        };
    }
}
