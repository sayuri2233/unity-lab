# 阶段三：进包

**核心问题：点下 Build 之后，什么会进包？为什么是这些？怎样让它变小？**

- **学完能做到**：说出任意一个资源会不会进包、因为谁进包；读懂打包报告；给包体瘦身；避开“Editor 正常、打包后出错”的两类经典问题。
- **需要先会**：阶段一的引用关系，阶段二的贴图大小计算；简单的 C#。shader variant、代码裁剪、反射不用提前会，用到之前会讲。
- **用时**：约 3 小时，其中一部分是等待打包。
- **验证环境**：Unity 7000.0.0b2、Windows。标“实测”的结论来自这个版本，其他版本可能不同。

## 知识地图

每一步都建立在前一步上，建议按顺序做：

```text
① 哪些资源会进包      引用 + 特殊目录              实验 1
        ↓
② 进包后放在哪        产物文件、打包报告            实验 2
        ↓
③ 怎样变小            找大头 → 问为什么 → 切断      实验 3
        ↓
④ shader 怎样进包     关键字 → variant → 裁剪       实验 4
        ↓
⑤ 代码怎样进包        编译 → 裁剪 → 反射的坑        实验 5
        ↓
⑥ 怎样守住成果        打包流程回调、自动检查        实验 6
```

## 开始之前

菜单 `Asset Course > Stage 03 进包`，打开实验窗口。

- 本阶段会**真的打包**。第一次约 2 分钟，之后通常 10～50 秒，期间 Editor 不能操作。
- 包输出到 `Build/AssetCourse/Stage03/`，不会改动你的 Scene List 和 Player 设置。
- `Work/` 随便改，弄坏了点“重置环境”。`Exercise/` 里的代码不会被重置。

---

# 第一部分：资源怎么进包

## 1.1 打包在做什么

**打包**（Build）就是把项目变成玩家能直接运行的程序，这个程序叫 **Player**。玩家的电脑上没有 Unity Editor，也没有你的 `Assets/` 目录，所以要用的东西都得提前放进去。

项目里的资源往往远多于游戏真正用到的，全塞进去不现实。所以 Unity 首先要回答：**哪些该带上？**

## 1.2 两条路

资源进包只有两条路：

**第一条：被引用到。** 从要打包的场景出发，沿着阶段一学的引用一直往下找，走得到的都带上。

```text
场景 → prefab → 材质 → 贴图
```

- 场景直接引用的叫**直接依赖**，隔着别人引用到的叫**间接依赖**，两种都算。
- 起点是 **Scene List**（`File > Build Profiles` 里的场景列表）中勾选的场景。
- 项目设置也是起点，例如当前使用的 URP Asset。

**第二条：放在特殊目录里。** 不看引用，无条件带上。

| 目录 | 怎么进包 | 怎么读取 |
|---|---|---|
| `Resources/` | 和普通资源一样转换后进包 | `Resources.Load("名字")` |
| `StreamingAssets/`（只能在 `Assets/` 根目录） | 原样拷贝，不做任何转换 | 按文件路径读取 |

`Resources/` 可以有多个，放在任意位置都有效。

## 1.3 实验里会出现的几个词

- **未激活**：Inspector 里物体名字前的勾去掉了，物体存在但不显示、不运行。
- **tag**：物体的标签，在 Inspector 顶部设置。`EditorOnly` 是 Unity 自带的一个，表示“只在编辑器里使用”。
- **Instantiate**：在运行时用代码复制出一个 prefab，例如生成子弹。
- **`#if UNITY_EDITOR … #endif`**：夹在中间的代码只在 Editor 里存在，打包时会被当作没写。
- **残留的旧贴图**：材质换过 shader 后，原 shader 用的贴图记录可能还留在材质文件里，Inspector 里却看不到。

## 实验 1：什么会进包

窗口里有 12 种情况，每种用了一个独立的文件。**全部猜完**，再点“打包并揭晓”。

建议先点最上面的“打开场景”看看它们长什么样，再选中 `References` 物体，看看它的字段。

<details><summary>实测结果</summary>

| 情况 | 进包 | 原因 |
|---|---|---|
| 正在显示的物体 | 会 | 沿引用收集 |
| 隐藏的物体 | **会** | 代码随时可能激活它 |
| tag 为 `EditorOnly` 的物体 | 不会 | 打包时整个物体被删掉 |
| 隔了一层配置 | 会 | 间接依赖也算 |
| 从未 Instantiate 的 prefab | **会** | Unity 只看引用，不分析代码会不会用 |
| 材质换 shader 后残留的旧贴图 | 不会 | 打包时清理掉当前 shader 没有的属性 |
| `#if UNITY_EDITOR` 字段 | 不会 | 打包时这个字段不存在 |
| 没有加入打包的场景 | 不会 | 起点里没有它 |
| 只写了路径字符串 | **不会** | 字符串不是引用 |
| 谁都没用 | 不会 | 两条路都不通 |
| `Resources` 里，谁都没用 | **会** | 特殊目录 |
| `StreamingAssets` 里，谁都没用 | **会** | 特殊目录 |

</details>

**结论，记住这三句**：

1. Unity 判断的是**有没有引用**，不是**有没有用到**。
2. 引用了就会进包，哪怕永远不显示。这是包体变大的主要原因。
3. 没引用就不进包，哪怕代码要用。这是“打包后加载不到资源”的主要原因。

---

# 第二部分：包里长什么样

## 2.1 产物文件

打开 `Build/AssetCourse/Stage03/Quiz/`，`Lab_Data/` 里是所有数据：

| 文件 | 内容 |
|---|---|
| `level0`、`level1`… | 第 N 个场景里的物体和组件 |
| `sharedassets0.assets`… | 对应场景用到的资源 |
| `resources.assets` | 来自 `Resources/` 的资源 |
| `globalgamemanagers` | 项目设置 |
| `globalgamemanagers.assets` | 项目设置引用的资源，以及脚本的登记信息 |
| `*.resS` | 贴图像素这类大块数据，单独存放，加载更快 |
| `StreamingAssets/` | 原样拷贝的文件 |

两点容易误解：

- **同一个资源被多个场景使用，只存一份**，不会重复。（阶段四的 AssetBundle 就不一定了。）
- **一张贴图会分成两块**：尺寸、格式等信息在 `.assets` 里，像素在 `.resS` 里。

包里不再有 `.png`、`.mat` 和 guid，它们已经变成了导入结果和内部编号。

## 2.2 打包报告

每次打包，Unity 都会生成一份 **Build Report**，记录每个资源放在哪个文件、占多少字节。查看方式：

- 实验窗口底部的“报告查看器”。
- `Editor.log` 里搜索 `Build Report`，有按类别的汇总和从大到小的清单。
- 代码里用 `BuildReport` 类读取（实验 6）。

## 实验 2：读懂报告

在“报告查看器”里选 `Quiz`，回答窗口里的五个问题。

第 ⑤ 题用“为什么”按钮：它会显示从场景到这个资源的**引用链**。

<details><summary>答案</summary>

① `level0`　② `sharedassets0.assets.resS`　③ `resources.assets.resS`　④ `globalgamemanagers.assets`　⑤ `NeverSpawned.prefab`

</details>

再取消勾选“只看本实验的资源”，看看包里还有什么。大部分来自 URP 和 Unity 自身，空项目也有，所以**优化前要先分清哪些是自己带来的**。

---

# 第三部分：包体瘦身

## 3.1 固定的三步

1. **找大头**：按大小排序，从最大的开始。前几名往往占了一大半，后面的小文件不值得花时间。
2. **问为什么**：它是被谁引用的，还是在特殊目录里？现在还用得上吗？
3. **选办法**：

| 情况 | 办法 |
|---|---|
| 已经没用了，在 `Resources/` 里 | 删除，或移出 `Resources/` |
| 已经没用了，但还被引用 | 清掉引用 |
| 只在开发时用 | 物体 tag 设为 `EditorOnly` |
| 确实要用，但太大 | 调整导入设置：压缩、尺寸、mipmap（阶段二） |
| 要用，但不是一开始就要 | 从包里拆出去，用时再下载（阶段四） |

> **为什么都说少用 `Resources/`？** 因为放进去就一定进包，时间久了没人敢删；而且所有内容会合在一起，启动时要先读取它的索引，东西越多启动越慢。它只适合少量启动时必需的资源。

## 实验 3：包体瘦身

**情景**：小商店场景的资源有 8.2 MB，要求减到 **1 MB 以内**。商店正在显示的三张图不能少，背景图要保持 1024 的尺寸。

1. 点“打开场景”，再点“打包并检查”，看看现在最大的是什么。
2. 在“报告查看器”里选 `Shop`，对每个大文件点“为什么”。
3. 按上表选办法修改，重新打包验证。

<details><summary>提示：一共有四处浪费</summary>

- 一张活动图，没有任何东西引用它
- 一张图被配置引用着，但代码里已经不用了
- 一个开发时用的面板
- 一张正在用的图，设置不对

</details>

<details><summary>答案</summary>

- `Resources/T_OldEvent`：删除
- `ShopConfig` 的 `Last Year Background`：清成 None
- 场景里的 `DebugPanel`：tag 改为 `EditorOnly`
- `T_ShopBackground`：Compression 改为 Normal Quality

实测结果为 0.85 MB。

</details>

**想一想**：为什么不直接删掉 `T_LastYearBackground.png`？

<details><summary>答案</summary>

可以删，但删完后配置里会留下 Missing。先清引用再删，才干净。如果不确定以后还用不用，只清引用就够了：没有引用，它就不会进包。

</details>

---

# 第四部分：shader 怎么进包

## 4.1 关键字和 variant

**shader** 是在显卡上运行的程序，决定物体画成什么样。一个 shader 常常带有多个开关，比如要不要边缘光、要不要灰度。这些开关叫**关键字**（keyword）。

显卡不擅长在运行时反复判断开关，所以 Unity 的做法是：**把每种开关组合都提前编译成一个独立的小程序**，这就是 **variant**。

```text
1 个开关 → 开、关        → 2 个 variant
2 个开关 → 2 × 2         → 4 个
4 个开关 → 2 × 2 × 2 × 2 → 16 个
10 个开关                → 1024 个
```

数量是**翻倍**增长的，所以 shader 常常是打包最慢的一步，也会占用包体和内存。

## 4.2 两种声明方式

```hlsl
#pragma multi_compile        _ _RIM_ON    // 所有组合都进包
#pragma shader_feature_local _ _RIM_ON    // 只有材质用到的组合才进包
```

（`_` 表示“关闭”这种情况；`_local` 表示只在这个 shader 内部使用，不占用全局名额。）

怎么选，只看一个问题：**这个开关会不会在运行时由代码改变？**

- 不会，只在材质上勾选 → `shader_feature_local`
- 会，代码里有 `EnableKeyword` → `multi_compile`

因为打包时 Unity 能看到材质，却看不懂你的代码。

## 实验 4：减少 variant

`Work/Hero.shader` 有四个开关，全部写成了 `multi_compile`，共 16 个 variant。

1. 点“打开场景”并运行，左边的角色每秒会闪白一次，由 `HitFlash.cs` 控制。
2. 修改 shader，把 variant 减到 **6 个**，闪白不能失效。
3. **故意试一次错的**：把四个全改成 `shader_feature_local`，打包后点“运行这个包”，看看会发生什么。

<details><summary>第 3 步会看到什么</summary>

实测：角色该闪白的时候变成了**洋红色**，日志里反复出现：

```text
Shader AssetCourse/Stage03/Hero ... variant _FLASH_ON _RIM_ON not found.
```

代码要的 variant 不在包里。**在 Editor 里却完全正常**，因为 Editor 缺哪个就现场编译哪个。

本项目开启了 `Player Settings > Strict Shader Variant Matching`，所以会明确报错。如果没开，Unity 会改用一个相近的 variant，表现为“没有效果”，更难发现。

</details>

<details><summary>答案</summary>

前三个改成 `shader_feature_local`，`_FLASH_ON` 保留 `multi_compile`。

为什么是 6 个：材质用到了“边缘光”和“条纹 + 灰度”两种组合，Unity 还会保留“全部关闭”，共 3 种；闪白有开、关两种，3 × 2 = 6。

</details>

## 4.3 其他控制手段

| 手段 | 用途 |
|---|---|
| URP Asset 里关掉不用的功能 | URP 会自动去掉相关 variant，**通常效果最大** |
| `IPreprocessShaders` | 用代码在打包时剔除指定的 variant |
| Shader Variant Collection | 列出必须保留的 variant，也可用来预热，避免首次使用时卡顿 |
| `Project Settings > Graphics > Always Included Shaders` | 强制某个 shader 进包，给 `Shader.Find("名字")` 用；会带上全部 variant，慎用 |

`Shader.Find` 也是用字符串查找，所以同样有“没引用就不进包”的问题。

---

# 第五部分：代码怎么进包

## 5.1 打包会重新编译代码

Editor 里用的 DLL 不能直接放进包里，打包时会重新编译一份：

- 去掉 `Editor` 目录和只用于 Editor 的 assembly。
- `UNITY_EDITOR` 不再成立，换成目标平台的宏。

所以运行时脚本里用了 `UnityEditor` 而没有包在 `#if UNITY_EDITOR` 里，**打包时才会报错**。

## 5.2 代码裁剪

.NET 类库很大，游戏只用到一小部分。打包时 Unity 会分析代码，**把没用到的类和方法删掉**，这叫**代码裁剪**（Managed Stripping）。

力度在 `Player Settings > Managed Stripping Level` 设置，越高包越小，误删的风险也越大。

## 5.3 反射为什么会出事

**反射**是在运行时按名字查找并使用类型：

```csharp
var type = Type.GetType("AssetCourse.Stage03.GemReward");   // 类名是字符串
var reward = Activator.CreateInstance(type);
```

裁剪工具找的是代码里的直接使用，看不懂字符串，于是认为 `GemReward` 没人用，把它删了。

是不是很眼熟？资源、shader、代码，**犯的是同一个错**：

| | 打包时能看到 | 看不到 |
|---|---|---|
| 资源 | 引用 | 路径字符串 |
| shader variant | 材质上的开关 | `EnableKeyword` |
| 代码 | 直接调用 | 类名字符串 |

JSON 反序列化、依赖注入、按配置创建对象，内部常常用到反射，都要留意。

## 实验 5：代码裁剪

1. 点“打开场景”并运行，两个奖励都正常。
2. 点“打包并检查”，再点“运行这个包”：宝石奖励创建失败。
3. 修改 `Runtime/Exercise/Rewards.cs`，让 `GemReward` 留在包里。

<details><summary>可用的办法</summary>

| 办法 | 适合 |
|---|---|
| 给类加 `[UnityEngine.Scripting.Preserve]` | 自己的代码，个别类 |
| 在 `Assets/` 下写 `link.xml` | 第三方 DLL，或要保留一整批 |
| 降低 Managed Stripping Level | 临时排查，确认是不是裁剪造成的 |

`link.xml` 的写法：

```xml
<linker>
  <assembly fullname="AssetCourse.Stage03">
    <type fullname="AssetCourse.Stage03.GemReward" preserve="all"/>
  </assembly>
</linker>
```

</details>

## 5.4 脚本后端

代码以什么形式进包，由 `Scripting Backend` 决定：

| | CoreCLR（旧版为 Mono） | IL2CPP |
|---|---|---|
| 包里是什么 | C# 的 DLL，运行时再编译 | 转成 C++ 后编译好的机器码 |
| 打包速度 | 快 | 慢 |
| 反编译难度 | 容易 | 较难 |
| 常见用途 | 开发测试 | 正式发布；iOS 必须用 |

两种后端都会裁剪。本阶段的实验统一用 CoreCLR 和 High 级别，让打包快一些、现象稳定。

---

# 第六部分：守住成果

## 6.1 打包流程里的时机

瘦身一次不难，难的是不反弹。办法是让每次打包**自动检查**。Unity 在打包过程中会依次调用这些接口：

```text
IPreprocessBuildWithReport    开始之前：检查配置、写入版本号
        ↓
IProcessSceneWithReport       处理每个场景：删掉调试物体
        ↓
IPreprocessShaders            编译 shader 之前：剔除 variant
        ↓
IPostprocessBuildWithReport   完成之后：检查结果、上传文件
```

（顺序是大致的，场景和 shader 的处理会穿插进行。）写一个类实现对应的接口，Unity 就会自动调用。想让打包失败，抛出 `BuildFailedException`。

## 实验 6：包体守门员

完成 `Editor/Exercise/BuildGuard.cs` 里的 `FindOversized`：从报告中找出超过上限的资源，**从大到小**排列。文件开头按用途列好了 API。

需要先完成实验 1 的打包，检查时会用它的报告测试三种上限。

<details><summary>思路</summary>

1. 报告是两层：若干数据文件，每个文件里有若干对象。先摊平成一层。
2. 同一个资源会出现多次（回想 2.1，贴图分成了两块），要按路径分组再求和。
3. 去掉路径为空的，留下超过上限的，排序，取出路径。

</details>

参考答案在 `Solution~/BuildGuard.cs`。

**进阶**：真实项目还会检查什么？

<details><summary>参考</summary>

- 和上一次打包比，总大小涨了多少，超过阈值就报警
- 有没有未压缩的贴图、开着 Read/Write 的贴图
- `Resources/` 里有没有新增文件
- shader variant 的总数

</details>

---

# 补充：还应该知道的

**压缩方式**（Build Profiles 里的 Compression Method）

| 选项 | 包体 | 打包 | 加载 | 用途 |
|---|---|---|---|---|
| Default | 看平台 | 快 | 看平台 | 日常 |
| LZ4 | 较小 | 较快 | 快 | 开发测试 |
| LZ4HC | 更小 | 慢 | 快 | 正式发布 |

它压缩的是**硬盘上的大小**，不影响贴图在显存里的占用。

**StreamingAssets 的平台差异**：电脑上是普通文件；Android 上它在安装包内部，不能用 `File` 读取，要用 `UnityWebRequest`。

**其他资源的瘦身方向**

| 资源 | 检查什么 |
|---|---|
| 音频 | 长音乐用 Vorbis（一种有损压缩格式）和 Streaming（边放边读，不整首载入内存）；音效可以用单声道 |
| 模型 | 关闭 Read/Write；开启 Mesh Compression；不用的动画不导入 |
| 字体 | 中文字体动辄十几 MB，只保留用到的字，或用动态字体 |

**两种“大小”不要混淆**：玩家下载的安装包大小、安装后占用的空间、运行时占用的内存，是三个不同的数，要分别优化。

---

# 过关标准

1. 一个 prefab 被场景引用，但代码从不创建它，会进包吗？
2. `Resources.Load("Icon")` 能加载到 `Assets/UI/Icon.png` 吗？为什么？
3. 发现包里有一张很大的旧贴图，接下来做哪几步？
4. 一个开关由代码在运行时打开，应该用 `multi_compile` 还是 `shader_feature`？用错会怎样？
5. JSON 解析在 Editor 里正常，打包后报找不到构造函数，最可能是什么原因？怎么确认？
6. 为什么说资源、shader、代码的“打包后出错”是同一类问题？

<details><summary>参考答案</summary>

1. 会。Unity 只看有没有引用。
2. 不能。它不在 `Resources/` 目录里，字符串也不会让它进包。
3. 查引用链，弄清谁带进来的；确认还用不用；按情况清引用、移出 `Resources/`、标记 `EditorOnly` 或调整导入设置；重新打包验证。
4. `multi_compile`。用 `shader_feature` 时，如果没有材质打开它，对应的 variant 就不进包，运行时变成洋红色或没有效果。
5. 代码裁剪删掉了只通过反射使用的构造函数。把 Managed Stripping Level 调低再打包，如果好了就能确认，然后用 `[Preserve]` 或 `link.xml` 修复。
6. 打包工具只认得写明的引用、材质开关和直接调用，看不懂运行时才决定的字符串。凡是“运行时才决定”的，都要另外告诉它保留。

</details>

# 排查口诀

```text
包太大             → 报告里按大小排序 → 查“为什么” → 四种办法选一个
打包后加载不到资源 → 有引用吗？在 Resources 里吗？场景进列表了吗？
打包后变洋红色     → 日志搜 variant ... not found → multi_compile 或保留 variant
打包后找不到类型   → 是不是反射？→ Preserve / link.xml
打包时编译报错     → 运行时代码里用了 UnityEditor 吗？
```

**下一步**：现在所有东西都塞在一个包里，改一张图就要重新发布整个游戏。阶段四的 AssetBundle 就是来解决这个问题的。
