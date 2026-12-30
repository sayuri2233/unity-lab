using UnityEngine;

namespace AssetCourse.Stage03
{
    /// <summary>实验 3 用：商店配置。</summary>
    public class ShopConfig : ScriptableObject
    {
        public Texture2D[] itemIcons;

        [Tooltip("去年活动用的高清背景，代码里已经没有地方使用它了")]
        public Texture2D lastYearBackground;
    }
}
