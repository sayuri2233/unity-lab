using UnityEngine;

namespace AssetCourse.Stage03
{
    /// <summary>实验 1 用：用几种不同的方式引用贴图，看哪些会进包。</summary>
    public class QuizReferences : MonoBehaviour
    {
        // 引用一份配置，配置再引用贴图（间接引用）。
        public QuizConfig config;

        // prefab 从来没有被 Instantiate。
        public GameObject neverSpawned;

        // 只是一个字符串，Unity 不知道它和资源有关。
        public string texturePath = "Assets/AssetCourse/Stage03_Build/Work/T_StringPath.png";

#if UNITY_EDITOR
        // 打包时这个字段不存在。
        public Texture2D editorOnlyTexture;
#endif
    }
}
