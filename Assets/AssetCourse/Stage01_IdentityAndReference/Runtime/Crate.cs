using UnityEngine;

namespace AssetCourse.Stage01
{
    /// <summary>挂在箱子 prefab 上的组件，图鉴会直接引用它。</summary>
    public class Crate : MonoBehaviour
    {
        public string displayName = "木箱";
        public int capacity = 10;
    }
}
