using UnityEngine;

namespace AssetCourse.Stage04
{
    /// <summary>挂在英雄 prefab 上，用来观察脚本会不会被打进 AssetBundle。</summary>
    public class HeroInfo : MonoBehaviour
    {
        public string displayName;
        public int attack = 10;
    }
}
