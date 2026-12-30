using UnityEngine;

namespace AssetCourse.Stage03
{
    /// <summary>实验 4 用：每秒闪一次，模拟角色受击。关键字在运行时由代码打开。</summary>
    public class HitFlash : MonoBehaviour
    {
        void Update()
        {
            var material = GetComponent<MeshRenderer>().material;
            if (Time.time % 1f < 0.5f)
                material.EnableKeyword("_FLASH_ON");
            else
                material.DisableKeyword("_FLASH_ON");
        }
    }
}
