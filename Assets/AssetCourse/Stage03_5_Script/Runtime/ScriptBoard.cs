using System;
using AssetCourse.Stage035.Rewards;
using UnityEngine;

namespace AssetCourse.Stage035
{
    /// <summary>运行几段有代表性的代码，把结果显示在屏幕上，同时写进日志供实验窗口读取。</summary>
    public class ScriptBoard : MonoBehaviour
    {
        public string configuredReward = "AssetCourse.Stage035.Rewards.GemReward, AssetCourse.Stage035.Rewards";

        string m_Text = "";

        void Start()
        {
            Show("普通方法", () => Damage.Calculate(10, 4).ToString());
            Show("直接创建", () => new GoldReward().Describe());
            Show("反射创建", () => CreateByName(configuredReward));
            Show("伤害公式", () => DamageFormula.Create(3)(10, 4).ToString());
            Debug.Log("[Stage035] 完成");
            if (Application.isBatchMode)
                Application.Quit();
        }

        void Show(string title, Func<string> run)
        {
            string result;
            try { result = run(); }
            catch (Exception e) { result = $"失败，{e.GetType().Name}：{e.Message}"; }
            m_Text += $"{title}： {result}\n";
            Debug.Log($"[Stage035] {title}={result}");
        }

        static string CreateByName(string typeName)
        {
            var type = Type.GetType(typeName);
            return type == null ? "失败，找不到类型" : ((IReward)Activator.CreateInstance(type)).Describe();
        }

        void OnGUI() => GUI.Label(new Rect(20, 20, 1200, 400), m_Text, new GUIStyle(GUI.skin.label) { fontSize = 32 });
    }
}
