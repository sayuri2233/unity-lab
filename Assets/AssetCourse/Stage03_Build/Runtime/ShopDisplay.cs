using UnityEngine;

namespace AssetCourse.Stage03
{
    /// <summary>实验 3 用：把配置里的图标显示到货架上。</summary>
    public class ShopDisplay : MonoBehaviour
    {
        public ShopConfig config;
        public MeshRenderer[] slots;

        void Start()
        {
            for (var i = 0; i < slots.Length && i < config.itemIcons.Length; i++)
                slots[i].material.SetTexture("_BaseMap", config.itemIcons[i]);
        }
    }
}
