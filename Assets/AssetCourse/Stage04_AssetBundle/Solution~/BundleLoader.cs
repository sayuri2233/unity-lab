using System.IO;
using System.Linq;
using UnityEngine;

namespace AssetCourse.Stage04
{
    /// <summary>实验 2 参考答案。先自己写，再来对照。</summary>
    public static class BundleLoader
    {
        public static T Load<T>(string folder, string bundleName, string assetName) where T : Object
        {
            // 清单包的 name 是空的，没法判断是否已经打开，所以取出清单后马上关掉它。
            var manifestBundle = AssetBundle.LoadFromFile(Path.Combine(folder, Path.GetFileName(folder)));
            var manifest = manifestBundle.LoadAsset<AssetBundleManifest>("AssetBundleManifest");
            manifestBundle.Unload(false);

            // GetAllDependencies 包含间接依赖，GetDirectDependencies 会漏掉“依赖的依赖”。
            foreach (var dependency in manifest.GetAllDependencies(bundleName))
                Open(folder, dependency);

            return Open(folder, bundleName).LoadAsset<T>(assetName);
        }

        // 同一个包不能打开两次，所以先看看是不是已经打开了。
        static AssetBundle Open(string folder, string bundleName) =>
            AssetBundle.GetAllLoadedAssetBundles().FirstOrDefault(b => b.name == bundleName)
            ?? AssetBundle.LoadFromFile(Path.Combine(folder, bundleName));
    }
}
