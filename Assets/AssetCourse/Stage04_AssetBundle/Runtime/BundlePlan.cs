using System;
using UnityEngine;

namespace AssetCourse.Stage04
{
    /// <summary>分包方案：每个资源放进哪个包。包名留空表示不指定，由 Unity 自动处理。</summary>
    public class BundlePlan : ScriptableObject
    {
        [Serializable]
        public class Entry
        {
            public UnityEngine.Object asset;
            public string bundle;
        }

        public Entry[] entries;
    }
}
