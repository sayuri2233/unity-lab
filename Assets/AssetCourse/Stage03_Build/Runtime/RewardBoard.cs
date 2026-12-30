using System;
using UnityEngine;

namespace AssetCourse.Stage03
{
    /// <summary>实验 5 用：一个奖励直接创建，另一个按配置里的类名用反射创建。</summary>
    public class RewardBoard : MonoBehaviour
    {
        public string configuredReward = "AssetCourse.Stage03.GemReward";

        string m_Text;

        void Start()
        {
            IReward gold = new GoldReward();
            IReward gem = new GemReward();

            m_Text = "直接创建： " + gold.Describe() + "\n反射创建： " + CreateByName(configuredReward);
            Debug.Log(m_Text);
        }

        static string CreateByName(string typeName)
        {
            var type = Type.GetType(typeName);
            return type == null ? "失败，找不到类型 " + typeName : ((IReward)Activator.CreateInstance(type)).Describe();
        }

        void OnGUI() => GUI.Label(new Rect(20, 20, 1000, 200), m_Text, new GUIStyle(GUI.skin.label) { fontSize = 32 });
    }
}
