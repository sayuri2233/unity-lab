using System.IO;
using System.Linq;
using UnityEngine;

namespace AssetCourse.Stage04
{
    /// <summary>实验 2 的练习：加载一个资源，并自动处理好它的依赖。只需要完成 Load。</summary>
    public static class BundleLoader
    {
        // ==================== API 清单 ====================
        // 每一组解决一件事，从中选合适的，也有用不上的。
        //
        // 【1】打开一个包
        //   AssetBundle AssetBundle.LoadFromFile(path)          从硬盘打开。失败返回 null。同一个包不能重复打开
        //   AssetBundle AssetBundle.LoadFromMemory(byte[])      从内存打开，多占一份内存，加密时才用
        //   AssetBundleCreateRequest AssetBundle.LoadFromFileAsync(path)   异步，不卡住画面（阶段五会讲）
        //
        // 【2】查有没有打开过
        //   IEnumerable<AssetBundle> AssetBundle.GetAllLoadedAssetBundles()   当前打开着的所有包
        //   string bundle.name                                                包名，例如 "knight"
        //                                                                     注意：总清单包的 name 是空的，查不到
        //
        // 【3】从包里取资源
        //   T        bundle.LoadAsset<T>("Knight")              按名字取一个
        //   T[]      bundle.LoadAllAssets<T>()                  取出这种类型的全部资源
        //   string[] bundle.GetAllAssetNames()                  列出包里可以按名字加载的资源
        //
        // 【4】查依赖
        //   总清单也是一个包，文件名和输出目录同名；里面只有一个资源，名字固定是 "AssetBundleManifest"：
        //       var manifest = manifestBundle.LoadAsset<AssetBundleManifest>("AssetBundleManifest");
        //   string[] manifest.GetDirectDependencies("knight")   只有直接依赖的包
        //   string[] manifest.GetAllDependencies("knight")      直接和间接依赖的包
        //   string[] manifest.GetAllAssetBundles()              所有包的名字
        //   void     manifestBundle.Unload(false)               关掉包，但保留已经取出的资源（阶段五会详细讲）
        //
        // 【5】拼路径
        //   string Path.Combine(folder, bundleName)
        //   string Path.GetFileName("Build/Demo/Bundles")       -> "Bundles"
        // ==================================================

        /// <param name="folder">包所在的目录，例如 "Build/AssetCourse/Stage04/Chain"</param>
        /// <param name="bundleName">资源在哪个包里，例如 "knight"</param>
        /// <param name="assetName">资源的名字，例如 "Knight"</param>
        public static T Load<T>(string folder, string bundleName, string assetName) where T : Object
        {
            // TODO: 在这里写你的实现。
            // 动手前先想清楚：
            //   1. 要先打开哪些包？怎么知道的？
            //   2. 先加载 Knight 再加载 Mage，它们共用的包会不会被打开两次？
            //   3. 依赖的包还依赖别的包，怎么办？

            return null;
        }
    }
}
