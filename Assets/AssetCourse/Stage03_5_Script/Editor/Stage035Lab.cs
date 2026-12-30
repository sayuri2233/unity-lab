using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using AssetCourse.Common.Editor;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEditor.Compilation;

namespace AssetCourse.Stage035.Editor
{
    /// <summary>各实验的题目和检查。不弹窗，方便自动化验证。</summary>
    [NoAutoStaticsCleanup] // 固定的路径与题目，不会变化
    public static class Stage035Lab
    {
        public static readonly CourseWorkspace Space = new("Assets/AssetCourse/Stage03_5_Script", "Script.unity");

        /// <summary>本阶段会进包的程序集。</summary>
        public static readonly string[] Assemblies = { "AssetCourse.Stage035", "AssetCourse.Stage035.Rewards" };

        static LabResult Fail(string message) => new(false, message);
        static LabResult Pass(string message) => new(true, message);

        // ---------- 实验 1：哪个脚本进哪个 DLL ----------

        public static readonly string[] AssemblyChoices =
            { "先猜一下", "AssetCourse.Stage035", "AssetCourse.Stage035.Rewards", "AssetCourse.Stage035.Editor", "Assembly-CSharp", "Assembly-CSharp-Editor", "哪个都不进" };

        public static readonly (string file, string reason)[] AssemblyQuiz =
        {
            ("Runtime/ScriptBoard.cs", "同目录就有 asmdef。"),
            ("Runtime/Exercise/DamageFormula.cs", "自己的目录没有 asmdef，往上找，遇到的第一个就是。"),
            ("Runtime/Rewards/Rewards.cs", "往上找最近的一个，Rewards 目录自己有 asmdef，不再归上一层。"),
            ("Editor/DllReader.cs", "Editor 目录有自己的 asmdef，并且只勾选了 Editor 平台。"),
            ("Loose/LooseScript.cs", "一直往上都没有 asmdef，进默认的 Assembly-CSharp。"),
            ("Loose/Editor/LooseTool.cs", "没有 asmdef，但在名为 Editor 的目录里，进默认的 Editor 程序集。"),
            ("Solution~/DamageFormula.cs", "以 ~ 结尾的目录 Unity 完全不看。"),
        };

        /// <summary>按 Unity 当前真实的工程划分得出答案。</summary>
        public static int ActualAssembly(string file)
        {
            var path = $"{Space.Root}/{file}";
            var owner = CompilationPipeline.GetProjects(ProjectTarget.Editor)
                .FirstOrDefault(p => p.sourceFileRelativePaths.Any(s => s.Replace('\\', '/').Equals(path, StringComparison.OrdinalIgnoreCase)));
            return owner == null ? AssemblyChoices.Length - 1 : Array.IndexOf(AssemblyChoices, owner.name);
        }

        // ---------- 实验 2：同一个 DLL 的三个版本 ----------

        public static readonly string[] VersionChoices = { "先猜一下", "只有 Editor 版", "Editor 版和裁剪前", "三个版本都有" };

        public static readonly (string name, string label, string reason)[] VersionQuiz =
        {
            ("Damage.EditorOnlyNote", "Damage.EditorOnlyNote，写在 #if UNITY_EDITOR 里", "Player 版编译时 UNITY_EDITOR 不成立，等于没写。"),
            ("Damage.NeverCalled", "Damage.NeverCalled，没有任何地方调用", "编译器不管有没有人用，都会编译；裁剪时才删掉。"),
            ("Damage.Calculate", "Damage.Calculate，被 ScriptBoard 调用", "有代码直接用它。"),
            ("GemReward", "GemReward，只有场景里的字符串提到", "裁剪工具看不懂字符串，认为没人用。"),
            ("ScriptBoard.OnGUI", "ScriptBoard.OnGUI，也没有任何代码调用", "它由引擎调用。Unity 知道场景用了这个组件，会保留 OnGUI 这类引擎会找的方法。"),
        };

        /// <summary>返回 1～3，对应 VersionChoices；还没有打过包时返回 0。</summary>
        public static int ActualVersion(string name)
        {
            if (!Directory.Exists(ScriptBuild.Pipeline))
                return 0;
            bool In(string folder) => Assemblies.Select(a => $"{folder}/{a}.dll").Any(f => DllReader.Names(f).Contains(name));
            return In($"{ScriptBuild.Pipeline}/3_Stripped") ? 3 : In($"{ScriptBuild.Pipeline}/2_Compiled") ? 2 : In("Library/ScriptAssemblies") ? 1 : 0;
        }

        // ---------- 实验 3：追踪一个方法 ----------

        public static readonly string[] MultiplyChoices = { "请选择", "mul", "call Multiply", "imul", "star.s" };
        public static readonly string[] ShapeChoices = { "请选择", "一个 C++ 类的成员函数", "一个普通的全局函数", "一段字符串，运行时再解释" };
        public static readonly string[] NativeChoices = { "请选择", "GameAssembly.dll", "global-metadata.dat", "Lab.exe" };

        public static LabResult CheckTrace(int multiply, string cppName, int shape, int className)
        {
            if (!Directory.Exists(ScriptBuild.Pipeline))
                return Fail("请先打一次 IL2CPP 包。");

            var wrong = new List<string>();
            if (MultiplyChoices[multiply] != "mul") wrong.Add("①");
            var cpp = File.ReadAllText($"{ScriptBuild.Pipeline}/4_Cpp/AssetCourse.Stage035.cpp");
            if (!Regex.IsMatch((cppName ?? "").Trim(), @"^Damage_Calculate_m[0-9A-F]{20,}$") || !cpp.Contains(cppName.Trim())) wrong.Add("②");
            if (shape != 2) wrong.Add("③");
            if (NativeChoices[className] != "global-metadata.dat") wrong.Add("④");
            return wrong.Count == 0
                ? Pass("全对。你已经亲眼看到同一个方法的四种样子：C#、IL、C++、机器码。")
                : Fail("还不对：" + string.Join("，", wrong));
        }

        // ---------- 实验 4：故障发生在哪一步 ----------

        public static readonly string[] StepChoices = { "请选择", "① 划分程序集", "② C# 编译", "③ 裁剪", "④ IL 转 C++", "⑤ C++ 编译", "⑥ 链接", "⑦ 运行" };

        public static readonly (string symptom, int step, string reason)[] SymptomQuiz =
        {
            ("Editor 里就报红：找不到类型 GoldReward，可是 Rewards.cs 明明存在", 1, "类在另一个程序集里，自己的 asmdef 没有引用它。"),
            ("Editor 里正常，打包几秒后报错：找不到命名空间 UnityEditor", 2, "Player 版重新编译时，没有 UnityEditor 可用。"),
            ("打包成功，运行时 Type.GetType 返回 null", 3, "类只被字符串提到，裁剪时删掉了。错误在运行时才看到，原因却在第 ③ 步。"),
            ("打包报错，日志里是 cl.exe 和某个 .cpp 文件，有 error C 开头的编号", 5, "cl.exe 是 C++ 编译器，常见原因是工具链缺失或 native 插件的源码有错。"),
            ("打包报错：unresolved external symbol，提到一个 [DllImport] 的函数", 6, "C++ 都编译好了，拼到一起时找不到这个函数的实现，多半是漏放了 native 库。"),
            ("打包成功，运行到某个功能时抛出异常，说不支持 DynamicMethod", 7, "要在运行时生成新代码，而 IL2CPP 包里没有能编译它的东西。"),
        };

        // ---------- 实验 5：选择 backend ----------

        public static readonly string[] BackendChoices = { "请选择", "CoreCLR", "IL2CPP" };

        public static readonly (string need, int backend, string reason)[] BackendQuiz =
        {
            ("开发期间，每天要打很多次包来测试", 1, "打包快得多。"),
            ("iOS 正式版", 2, "iOS 不允许运行时生成机器码，只能用 IL2CPP。"),
            ("PC 游戏支持玩家用 C# 写 mod，运行时加载 mod 的 DLL", 1, "加载新的 DLL 需要能在运行时编译 IL，IL2CPP 做不到。"),
            ("PC 正式版，不希望别人用工具直接看到 C# 源码", 2, "包里没有带 IL 的 DLL。只是更难，不是不能破解。"),
        };

        // ---------- 实验 6：IL2CPP 包里的事故 ----------

        public static LabResult CheckFormula(ScriptRecord record)
        {
            foreach (var (rate, attack, defense) in new[] { (3, 10, 4), (2, 7, 1), (5, 0, 3), (-1, 8, -2) })
            {
                int actual;
                try { actual = DamageFormula.Create(rate)(attack, defense); }
                catch (Exception e) { return Fail("在 Editor 里就抛出了异常：" + e.Message); }
                if (actual != attack * rate - defense)
                    return Fail($"算错了：rate={rate}，攻击 {attack}，防御 {defense}，应该是 {attack * rate - defense}，你的结果是 {actual}。");
            }

            var result = record?.Result("伤害公式");
            if (result == null)
                return Fail("还没有打过 IL2CPP 包。");
            return result == "26"
                ? Pass("IL2CPP 包里也算对了：10 × 3 − 4 = 26。")
                : Fail("Editor 里正确，IL2CPP 包里却是：" + result);
        }

        // ---------- 实验 7：程序集体积检查 ----------

        public static LabResult CheckGuard()
        {
            var cases = new (string name, Dictionary<string, long> before, Dictionary<string, long> after, long limit, string[] expected)[]
            {
                ("没有变化", new() { ["A"] = 100 }, new() { ["A"] = 100 }, 10, new string[0]),
                ("变小了", new() { ["A"] = 100 }, new() { ["A"] = 50 }, 10, new string[0]),
                ("刚好等于上限", new() { ["A"] = 100 }, new() { ["A"] = 110 }, 10, new string[0]),
                ("新增的程序集", new() { ["A"] = 100 }, new() { ["A"] = 100, ["B"] = 30 }, 10, new[] { "B" }),
                ("被删掉的程序集", new() { ["A"] = 100, ["B"] = 30 }, new() { ["A"] = 100 }, 10, new string[0]),
                ("按增长量排序", new() { ["A"] = 1000, ["B"] = 10, ["C"] = 5 }, new() { ["A"] = 1020, ["B"] = 100, ["C"] = 5, ["D"] = 40 }, 10, new[] { "B", "D", "A" }),
            };
            foreach (var (name, before, after, limit, expected) in cases)
            {
                List<string> actual;
                try { actual = AssemblyGuard.FindGrown(before, after, limit) ?? new(); }
                catch (Exception e) { return Fail($"“{name}”时抛出了异常：{e.Message}"); }
                if (!actual.SequenceEqual(expected))
                    return Fail($"“{name}”时，应该是 [{string.Join(", ", expected)}]，你返回了 [{string.Join(", ", actual)}]。");
            }

            return Pass("六种情况都对。现在每次打课程的包，都会和上一次比较程序集大小。");
        }

        /// <summary>打开某一步的产物目录。</summary>
        public static void OpenStep(string step) => EditorUtility.RevealInFinder(Directory.GetFiles($"{ScriptBuild.Pipeline}/{step}")[0]);
    }
}
