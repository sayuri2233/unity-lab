using UnityEngine;

namespace AssetCourse.Stage01
{
    /// <summary>箱子图鉴：用来观察一个 .asset 怎样引用别的资源。</summary>
    [CreateAssetMenu(menuName = "Asset Course/Crate Catalog")]
    public class CrateCatalog : ScriptableObject
    {
        // 字段类型是 Crate，所以存的是 Crate 组件的 fileID，而不是根 GameObject 的。
        public Crate cratePrefab;
        public Texture2D icon;

        // private 且没有 [SerializeField]：不会写进文件，在 YAML 里找不到它。
        Material runtimeMaterial;

        public Material RuntimeMaterial
        {
            get => runtimeMaterial;
            set => runtimeMaterial = value;
        }
    }
}
