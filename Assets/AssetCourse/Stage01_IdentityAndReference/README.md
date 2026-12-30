# 阶段一：身份与引用

**核心问题：Unity 怎么认出一个资源，又怎么记住“谁用了谁”？**

- **学完能做到**：只看文本文件就能说出资源之间的引用关系；引用丢失时，能找到根源并修好。
- **需要先会**：创建物体、材质和 prefab，能看懂简单的 C#。
- **用时**：约 1.5 小时。
- **验证环境**：Unity 7000.0.0b2、Windows。其他版本的现象可能略有不同。

## 开始之前

1. 菜单 `Asset Course > Stage 01 身份与引用`，打开实验窗口。
2. 点“打开场景”，会看到两个木箱。
3. 准备一个文本编辑器，例如 VS Code。

| 目录 | 用途 |
|---|---|
| `Work/` | **你的实验场**，随便改，弄坏了点“重置环境” |
| `Editor/Exercise/` | 实验 5 要写的代码，重置不会动它 |
| `Golden~/` | 原始备份，不要修改 |
| `Solution~/` | 实验 5 的参考答案 |

以 `~` 结尾的目录 Unity 不会导入，在 Project 窗口里看不到，要到资源管理器里看。

---

## 一分钟原理

木箱由几个文件组成，箭头表示“引用了”：

```text
Stage01.unity ──→ Crate.prefab ──→ M_Crate.mat ──→ T_Crate.png
                       ↑                               ↑
                       └────── CrateCatalog.asset ─────┘
```

文件之间不用文件名互相查找，而是用两个 ID：

| ID | 作用 | 比喻 | 存在哪 |
|---|---|---|---|
| `guid` | 找到是哪个**文件** | 门牌号 | 文件旁边的 `.meta` |
| `fileID` | 找到文件里的哪个**对象** | 房间号 | prefab、材质等文件里 `&` 后面的数字；图片这类文件由 Unity 按规则得出 |

两种写法：

```yaml
{fileID: 123}                            # 目标在同一个文件里
{fileID: 123, guid: abc..., type: 3}     # 目标在另一个文件里
```

知道这些就够了，下面动手验证。

---

## 实验 1：顺藤摸瓜

**目标**：不靠 Unity 界面，从文本里读出引用关系。

用文本编辑器打开 `Work/` 里的文件，找出四个 ID，填进实验窗口：

1. `M_Crate.mat` 用的贴图，**guid** 是多少？
2. `Crate.prefab` 里 MeshRenderer 的 **fileID** 是多少？
3. `CrateCatalog.asset` 的 `cratePrefab` 指向哪个 **fileID**？
4. `Stage01.unity` 里，`m_SourcePrefab` 的 **fileID** 是多少？

<details><summary>提示</summary>

- 1：搜索 `_BaseMap`，看下一行。再打开 `T_Crate.png.meta`，核对 guid 是否一致。
- 2：找到 `MeshRenderer:`，它的上一行是 `--- !u!23 &数字`，`&` 后面就是 fileID。
- 3：直接搜索 `cratePrefab`。

</details>

**想一想**

- 第 3 题的 fileID 对应 `Crate.prefab` 里的哪个对象？为什么不是根 GameObject？
- `CrateCatalog.cs` 里还有一个 `runtimeMaterial` 字段，为什么在 `.asset` 里找不到它？

<details><summary>答案</summary>

- 对应的是 `Crate` 脚本组件。字段类型是 `Crate`，存的就是这个组件。如果字段类型是 `GameObject`，存的才是根物体。
- 它是 `private`，也没有 `[SerializeField]`，不会被序列化。**只有写进文件的字段才算引用。**
- 第 4 题的 `100100000` 是固定值，表示“整个 prefab”，而不是其中某个对象。

</details>

---

## 实验 2：改名和移动

**先猜**：把材质改名并移到别的目录，木箱会变成什么样？

1. 在 **Project 窗口**里，把 `M_Crate` 改名为 `M_Box`。
2. 在 `Work/` 下新建 `Materials` 文件夹，把 `M_Box` 拖进去。
3. 看场景里的木箱，再点“检查”。

**你应该看到**：木箱没有任何变化。

**原因**：prefab 记的是 guid，不是路径。在 Unity 里操作时，`.meta` 会跟着一起改名和移动，所以 guid 不变。

---

## 实验 3：事故，贴图丢了

**情景**：同事在资源管理器里整理文件，把 `T_Crate.png` 移进了 `Textures/`，却漏掉了 `.meta`。

1. 点“制造事故”。打开场景，木箱变成了**没有贴图的纯色**。
2. 选中 `CrateCatalog`，它的 `Icon` 也丢了。
3. 修好它。**要求：只改一个文件，让两处引用同时恢复。**
4. 改完切回 Unity，等它刷新，再点“检查”。

<details><summary>提示 1：先弄清发生了什么</summary>

比较这两个值：

- `M_Crate.mat` 里 `_BaseMap` 记的 guid
- `Textures/T_Crate.png.meta` 里的 guid

</details>

<details><summary>提示 2：旧 guid 去哪找</summary>

旧的 `.meta` 已经被 Unity 清理掉了，但**引用它的文件里还记着旧 guid**。

</details>

<details><summary>答案</summary>

从 `M_Crate.mat` 里复制旧 guid，替换 `Textures/T_Crate.png.meta` 里 `guid:` 那一行，保存。

逐个重新拖贴图也能恢复，但有几百处引用时就不现实了。实际项目里更简单的办法是从 git 里找回原来的 `.meta`。

</details>

**补充实验：只删 `.meta` 会怎样？**

先重置环境，在资源管理器里只删除 `Work/T_Crate.png.meta`，不移动图片，再切回 Unity。

实测结果是**引用不会断**：Unity 会重新生成 `.meta`，而且 guid 和原来一样，因为 `Library` 还记得这个路径对应的 guid。

不要因此放心：`Library` 不提交到 git。如果 `.meta` 没有提交，同事的电脑上没有这份记录，就会生成不同的 guid。

---

## 实验 4：事故，组件引用丢了

**情景**：有人把 `Crate.prefab` 上的 `Crate` 组件删掉，又加了回来，参数也填得一模一样。

1. 点“制造事故”。
2. 选中 `CrateCatalog`，`Crate Prefab` 显示为 Missing。
3. 先回答：这次 guid 变了吗？变的是什么？
4. 修好它，点“检查”。

有两种修法，都试一试：

- **A**：在 Inspector 里把 `Crate.prefab` 重新拖进去。只有一处引用时最快。
- **B**：不动 `CrateCatalog`，只改 `Crate.prefab`。引用的地方很多时只能这样做。

<details><summary>修法 B 的步骤</summary>

1. 从 `CrateCatalog.asset` 里找到旧的 fileID。
2. 在 `Crate.prefab` 里找到 `Crate` 组件现在的 fileID：它在 `m_Component` 列表的最后一项，也在对应的 `--- !u!114 &` 后面。
3. 把这**两处**都替换成旧的 fileID，保存。

</details>

**结论**：删除再重加的组件是一个**新对象**，会得到新的 fileID，哪怕看上去完全一样。所以要修改原来的组件，不要删了重加。

> **修好后代码仍读到 null？** 如果 C# 在引用断开时读过这个字段，已经加载的对象会缓存空值，修好文件后，Inspector 显示正常，代码里却可能还是 null。实测重新导入没有用，要卸载后重新加载。检查按钮已经处理了这种情况。

---

## 实验 5：写一个引用查找器

**目标**：给一个资源，找出谁引用了它。Unity 能查“它引用了谁”，反过来却没有现成的 API，所以很多项目都会自己写。

1. 打开 `Editor/Exercise/ReferenceFinder.cs`，完成 `FindReferencers`。文件开头列好了可能用到的 API，按“列文件、处理路径、读内容、判断”分组，从每组里选合适的用。
2. 等 Unity 编译完，点“检查”。它会用三个资源来测试你的代码。

<details><summary>思路</summary>

1. 遍历目录下的所有文件，只看 `.unity`、`.prefab`、`.mat`、`.asset`。
2. 文件内容里包含 `guid: 目标guid`，就说明它引用了目标。
3. 不要算 `.meta`：那里的 guid 是资源自己的身份，不是引用。

</details>

参考答案在 `Solution~/ReferenceFinder.cs`，自己写完再对照。

**进阶**：你的工具有哪些查不到的情况？

<details><summary>答案</summary>

- 用字符串加载的资源，例如 `Resources.Load("Crate")`，文件里没有 guid。
- FBX 等资源的 `.meta` 里也可能有真正的引用，例如 `externalObjects` 里的材质映射。
- 以二进制保存的资源，读不出文本。
- 文件很多时，每次全部读一遍会很慢，实际工具会建立缓存。

所以“没查到引用”不等于“可以放心删除”。

</details>

---

## 过关标准

不看文档，能回答下面的问题，就可以进入阶段二：

1. `guid` 和 `fileID` 各定位什么？分别存在哪里？
2. 为什么在 Unity 里改文件名，引用不会断？
3. 哪些操作会让 guid 变？哪些会让 fileID 变？
4. 看到 Missing，第一步查什么？
5. 为什么 `.meta` 必须和资源一起提交？

<details><summary>参考答案</summary>

1. guid 定位文件，存在 `.meta`；fileID 定位文件里的对象，存在资源文件的 `&` 后面，图片等外部文件则由 Unity 按规则得出。
2. 引用记的是 guid，改名时 `.meta` 会一起改名，guid 不变。
3. 移动文件漏掉 `.meta`，guid 会变；删除组件再重加，组件的 fileID 会变。
4. 打开引用方的文件，看它记的 guid 还能不能找到文件。找不到是 guid 的问题，找得到就再查 fileID。
5. guid 只存在 `.meta` 里。不提交，别人的 Unity 会生成不同的 guid，引用就断了。

</details>

## 排查口诀

```text
引用丢了 → 看引用方记的 guid
  ├─ 项目里没有这个 guid → 文件被删，或 .meta 丢了   → 恢复 .meta
  └─ 有这个 guid         → 再查文件里有没有这个 fileID
       ├─ 没有 → 对象被删除或重建                    → 恢复 fileID 或重新拖
       └─ 有   → 类型对不上，或还没刷新              → 检查字段类型，重新加载
```
