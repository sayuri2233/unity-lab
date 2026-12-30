# 阶段 3.5：脚本构建

**核心问题：你写的 C# 是怎样一步步变成玩家电脑上的机器码的？每一步会出什么问题？**

- **学完能做到**：说出一个脚本进哪个 DLL；讲清 IL2CPP 的完整流程，并亲手找到每一步的产物；看到报错，判断问题出在哪一步；为项目选择 backend。
- **需要先会**：阶段三的打包、裁剪和反射。C++、汇编不用会，只要能认出函数名。
- **用时**：约 2.5 小时，其中约 10 分钟是等待打包。
- **验证环境**：Unity 7000.0.0b2、Windows。标“实测”的数字来自这个版本。

## 知识地图

```text
① 代码按什么分组      程序集、DLL、IL                 实验 1
        ↓
② 为什么要编译两次    Editor 版、Player 版、裁剪后     实验 2
        ↓
③ IL2CPP 全流程       C# → IL → C++ → 机器码          实验 3
        ↓
④ 出错了看哪一步      从现象倒推                       实验 4
        ↓
⑤ 选哪种 backend      JIT 和 AOT 的取舍                实验 5
        ↓
⑥ IL2CPP 的限制       运行时不能产生新代码             实验 6
        ↓
⑦ 守住成果            自动检查程序集大小               实验 7
```

## 开始之前

1. 菜单 `Asset Course > Stage 03.5 脚本构建`，打开实验窗口。
2. **先点“打 IL2CPP 包”**。第一次约 5 分钟，期间 Editor 不能操作，正好用来读第一部分。
3. 如果窗口顶部提示缺少模块或 C++ 编译器，按提示安装。

后面的实验都用这一次的产物，不用反复打包。

> **磁盘空间**：输出目录会占用约 0.7 GB，学完可以点“清理本阶段的包”。`Library/Bee` 里还有约 3 GB 的中间文件，留着能让下次打包更快；空间不够时，关闭 Unity 后可以删除 `Library/Bee`。

---

# 第一部分：代码的单位

## 1.1 脚本也是资源，但很特殊

贴图、模型导入一次就变成了引擎数据。脚本不同：

| | 普通资源 | 脚本 |
|---|---|---|
| 处理单位 | 一个文件 | **一组文件一起编译** |
| 结果 | 引擎数据 | 可以运行的代码 |
| 打包时 | 用已有的导入结果 | **重新编译一遍** |
| 能放进 AssetBundle 吗 | 能 | 不能 |

## 1.2 几个必须分清的词

- **IL**：C# 编译后得到的中间指令。它不是给 CPU 执行的，而是一种与平台无关的“半成品”。
- **DLL**：装 IL 的文件，还带着类名、方法名等信息。
- **程序集**（assembly）：一次编译的结果，可以简单理解成“一个 DLL 就是一个程序集”。
- **机器码**：CPU 能直接执行的指令，不同 CPU 不一样。

> `.dll` 这个扩展名有两种完全不同的东西：装 IL 的（C# 编译出来的），和装机器码的（C++ 编译出来的，如 `UnityPlayer.dll`）。后者常叫 **native DLL**。

## 1.3 谁决定脚本怎么分组

`.asmdef` 文件。规则只有一条：**从脚本所在的目录往上找，遇到的第一个 `.asmdef` 就是它的归属。**

一直找不到，就进 Unity 的默认程序集：

| 位置 | 默认程序集 |
|---|---|
| 普通目录 | `Assembly-CSharp` |
| 名为 `Editor` 的目录 | `Assembly-CSharp-Editor`，不进包 |

**为什么要自己分？**

- **编译更快**：改一个脚本，只重新编译它所在的程序集，和引用了它的那些。
- **边界清楚**：没有写明引用，就用不了别人的类，不会越写越乱。

代价是要自己管理引用，而且**不能循环引用**：A 引用 B，B 就不能再引用 A。

## 1.4 csproj 和 slnx 又是什么

| 文件 | 说明 | 给谁看 |
|---|---|---|
| `.asmdef` | 你维护的分组规则 | Unity |
| `.gen.csproj` | 一个程序集的工程文件：有哪些源码、引用了谁 | 编译工具、VS Code、Rider |
| `.slnx` | 把所有 csproj 列在一起的清单 | VS Code、Rider |

后两种由 Unity **自动生成**，不要手改，也不用提交到 git。

VS Code 里突然满屏标红、不能跳转，而 Unity 编译正常，通常就是这两种文件没有更新，不是代码的问题。

## 实验 1：哪个脚本进哪个 DLL

窗口里有 7 个脚本，猜它们各进哪个程序集。可以先在 Project 窗口里看看目录结构。

<details><summary>答案</summary>

| 脚本 | 程序集 |
|---|---|
| `Runtime/ScriptBoard.cs` | `AssetCourse.Stage035` |
| `Runtime/Exercise/DamageFormula.cs` | `AssetCourse.Stage035`（往上一层找到） |
| `Runtime/Rewards/Rewards.cs` | `AssetCourse.Stage035.Rewards`（最近的优先） |
| `Editor/DllReader.cs` | `AssetCourse.Stage035.Editor` |
| `Loose/LooseScript.cs` | `Assembly-CSharp` |
| `Loose/Editor/LooseTool.cs` | `Assembly-CSharp-Editor` |
| `Solution~/DamageFormula.cs` | 哪个都不进 |

</details>

---

# 第二部分：同一份代码，编译两次

## 2.1 三个版本的 DLL

| 版本 | 在哪 | 什么时候产生 |
|---|---|---|
| Editor 版 | `Library/ScriptAssemblies/` | 每次保存脚本，Unity 编译 |
| Player 版（裁剪前） | `Library/PlayerScriptAssemblies/` | 打包时**重新编译** |
| 裁剪后 | 打包的中间目录 | 打包时，编译之后 |

重新编译是因为**宏不一样**：Editor 版里 `UNITY_EDITOR` 成立，Player 版里不成立。所以“Editor 能运行”不等于“打包能编译过”。

## 实验 2：同一个 DLL 的三个版本

五个类或方法，各在哪几个版本里？猜完揭晓，答案直接从三个版本的 DLL 里读出来。

<details><summary>实测结果</summary>

| 名字 | Editor 版 | 裁剪前 | 裁剪后 |
|---|---|---|---|
| `Damage.EditorOnlyNote`，写在 `#if UNITY_EDITOR` 里 | 有 | – | – |
| `Damage.NeverCalled`，没人调用 | 有 | 有 | – |
| `GemReward`，只有字符串提到 | 有 | 有 | – |
| `Damage.Calculate`，被调用 | 有 | 有 | 有 |
| `ScriptBoard.OnGUI`，没有代码调用 | 有 | 有 | **有** |

</details>

**结论**：

1. 编译器不关心有没有人用，**写了就编译**。删掉没用的代码，是裁剪那一步的工作。
2. `OnGUI` 是引擎调用的。Unity 会把场景用到的组件告诉裁剪工具，所以 `Start`、`Update` 这类方法不会被误删。

---

# 第三部分：IL2CPP 全流程

## 3.1 先看终点：CPU 不认识 IL

包里如果只有 IL，还需要有人把它翻译成机器码。区别只在**什么时候翻译**：

| | JIT | AOT |
|---|---|---|
| 意思 | 运行到哪，翻译到哪 | 打包时全部翻译好 |
| 对应的 backend | CoreCLR（旧版 Unity 是 Mono） | **IL2CPP** |

**IL2CPP** 的名字就是它的做法：把 **IL** 转成（to）**C++**，再用各平台现成的 C++ 编译器得到机器码。

> **为什么要绕道 C++？** 每个平台都有成熟的 C++ 编译器，优化也做得很好。Unity 只要写一次“IL 转 C++”，就能支持所有平台，不用为每种 CPU 各写一个翻译器。

## 3.2 七个步骤

```text
        ① 划分程序集     .asmdef → .csproj
                ↓
        ② C# 编译        .cs → DLL（IL）
                ↓
        ③ 裁剪           DLL → 更小的 DLL
                ↓
   ┌────────────┴────────────┐
CoreCLR 到此为止           IL2CPP 继续
DLL 直接放进包                ↓
                      ④ IL 转 C++      DLL → .cpp + global-metadata.dat
                              ↓
                      ⑤ C++ 编译       .cpp → .obj
                              ↓
                      ⑥ 链接           .obj → GameAssembly.dll
                              ↓
                      ⑦ 运行           Lab.exe 加载 GameAssembly.dll
```

**前三步两种 backend 完全一样。** 所以裁剪造成的问题，换成 CoreCLR 也同样存在。

逐步来看，时间是课程工程第一次打包的实测：

**① 划分程序集**　按 `.asmdef` 生成 csproj。几乎不花时间。

**② C# 编译**　编译器叫 **Roslyn**，几秒。得到的 DLL 里是 IL。

**③ 裁剪**　工具叫 **UnityLinker**，约 20 秒。从场景用到的组件和你写的 `link.xml`、`[Preserve]` 出发，沿着代码里的调用一直往下找，找不到的删掉。这和阶段三收集资源的思路一模一样。

**④ IL 转 C++**　工具叫 **il2cpp**，约 40 秒。产物分两部分：

- **`.cpp` 文件**：每个 C# 方法变成一个 C++ 函数。这个小工程就有约 **1100 万行**，绝大多数来自 .NET 类库、Unity 和 URP。
- **`global-metadata.dat`**：类名、方法名、字符串等**信息**。C++ 编译后不会保留这些名字，但反射需要，所以单独存放。

**⑤ C++ 编译**　用 Visual Studio 的编译器（`cl.exe`），约 **190 秒，是最慢的一步**。600 多个文件并行编译，CPU 会占满。

**⑥ 链接**　把几百个 `.obj` 拼成一个 `GameAssembly.dll`，约 10 秒。同时生成 `.pdb`，记录机器码和源码的对应关系，用来还原崩溃位置。

**⑦ 运行**　`Lab.exe` 启动引擎 `UnityPlayer.dll`，再加载 `GameAssembly.dll` 和 `global-metadata.dat`。

> **IL2CPP 不只是翻译器**。垃圾回收、异常、反射、线程这些 C# 的功能，C++ 里都没有。Unity 另写了一套支持代码（IL2CPP runtime），在第 ⑤ 步一起编译进 `GameAssembly.dll`。

## 3.3 第二次为什么快

每一步都会检查输入有没有变，没变就用上次的结果。只改了自己的一个脚本时，几百个类库的 `.cpp` 都不用重新编译。实测第一次约 4～6 分钟，改一行再打约 1.5 分钟。

所以不要随手删 `Library/`。打包服务器上也要保留它，否则每次都是第一次。

## 实验 3：追踪一个方法

跟着 `Damage.Calculate` 走完全程。真实的中间产物散落在 `Library/Bee/` 的随机目录里，窗口已经替你挑出课程用到的几个，按步骤编好了号：

| 目录 | 内容 | 用什么看 |
|---|---|---|
| `1_CSharp` | 源码 | VS Code |
| `2_Compiled` | 裁剪前的 DLL | 窗口里的“显示”按钮，或 ILSpy |
| `3_Stripped` | 裁剪后的 DLL | 同上 |
| `4_Cpp` | 生成的 C++ | VS Code |
| `5_Native` | `GameAssembly.dll`、`global-metadata.dat` | 用追踪器查名字 |

1. 打开 `1_CSharp/Damage.cs`，记住 `Calculate` 做了什么。
2. 点“显示”，看它的 IL，回答 ①。
3. 打开 `4_Cpp/AssetCourse.Stage035.cpp`，搜索 `Damage_Calculate`，回答 ② 和 ③。
4. 用追踪器查 `GoldReward`，再想想 3.2 的第 ④ 步，回答 ④。

<details><summary>IL 怎么读</summary>

IL 用一个“栈”来计算：先把数放上去，再取出来算。

```text
ldarg.0        把第 1 个参数 attack 放上去
ldc.i4.3       把常数 3 放上去
mul            取出两个数，相乘，结果放回去
ldarg.1        把第 2 个参数 defense 放上去
sub            取出两个数，相减，结果放回去
```

`ld` 是 load（放上去），`st` 是 store（取下来存好），`br`、`bgt` 是跳转。

</details>

<details><summary>生成的 C++ 怎么读</summary>

```cpp
int32_t Damage_Calculate_m一长串字母数字 (int32_t ___0_p, int32_t ___1_p, const RuntimeMethod* method)
{
    ...
    int32_t L_0 = ___0_p;
    int32_t L_1 = ___1_p;
    V_0 = ((int32_t)il2cpp_codegen_subtract(((int32_t)il2cpp_codegen_multiply(L_0, 3)), L_1));
```

- 名字是 `类名_方法名_m编号`。C++ 里不能重名，所以加上编号。
- `___0_p`、`___1_p` 是第 1、2 个参数。原来的名字 `attack`、`defense` 没有保留下来。
- `L_0`、`L_1` 就是 IL 里那个“栈”上的数，几乎是逐条翻译。
- 每个方法最后都多一个 `method` 参数，供反射和泛型使用。

看起来啰嗦，但 C++ 编译器会把它优化掉，最后只剩几条机器指令。

</details>

<details><summary>答案</summary>

① `mul`　② 从文件里复制，形如 `Damage_Calculate_m…`　③ 一个普通的全局函数　④ `global-metadata.dat`

</details>

**想一想**：用追踪器查 `GemReward`，它在哪一步消失？为什么在阶段三，你要到运行时才发现？

<details><summary>答案</summary>

在 `3_Stripped` 消失，后面自然都没有了。裁剪工具认为它没人用，删除是正常行为，所以不报错；直到运行时按名字找它，才返回 null。

</details>

---

# 第四部分：出错了，看哪一步

不同步骤的错误，出现的**时间**和**样子**都不同。先判断是哪一步，再去查，能省下大量时间：

| 什么时候出现 | 可能是 |
|---|---|
| 保存脚本后立刻报红 | ① ② |
| 点了打包，几秒后就失败 | ②，多半是 `UnityEditor` 没包在 `#if` 里 |
| 打包到一半失败，日志里有 `cl.exe`、`.cpp`、`.obj` | ⑤ ⑥ |
| 打包成功，运行时出错 | ③（东西被删了）或 ⑦（做了不支持的事） |

> **看哪一条错误？** 一个错误常会引出一大串后续错误。永远先看**第一条**。

## 实验 4：故障发生在哪一步

六个真实项目里常见的现象，判断问题出在第几步。

<details><summary>答案</summary>

| 现象 | 步骤 |
|---|---|
| Editor 里报红，找不到 `GoldReward`，但文件存在 | ① asmdef 缺少引用 |
| 打包几秒后报错，找不到 `UnityEditor` | ② |
| 打包成功，`Type.GetType` 返回 null | ③ |
| 日志里是 `cl.exe` 和某个 `.cpp`，有 `error C…` | ⑤ |
| `unresolved external symbol`，提到 `[DllImport]` 的函数 | ⑥ |
| 打包成功，运行时说不支持 `DynamicMethod` | ⑦ |

</details>

---

# 第五部分：选择 backend

## 实验 5：选择 backend

再打一个 CoreCLR 包，和 IL2CPP 对比，然后给四种需求选 backend。

<details><summary>实测参考</summary>

同一个场景、High 裁剪级别：

| | CoreCLR | IL2CPP |
|---|---|---|
| 第一次打包 | 约 1 分钟 | 约 4～6 分钟 |
| 改一行再打 | 约 0.5 分钟 | 约 1.5 分钟 |
| 发布大小 | 79 MB | 96 MB |
| 其中代码 | 22 MB，包括 .NET 运行环境 | 38 MB，包括 `global-metadata.dat` |

时间和电脑性能关系很大，看比例就好。

需求的答案：开发测试 → CoreCLR；iOS → IL2CPP；支持 C# mod → CoreCLR；PC 上不希望被直接看到源码 → IL2CPP。

</details>

两个常见的误解：

- **“IL2CPP 的包一定更小”**：不一定。机器码通常比 IL 大；CoreCLR 则要额外带上一套 .NET 运行环境。哪个更小，要看项目。
- **“IL2CPP 能防止破解”**：只是更难。类名、方法名还完整地存在 `global-metadata.dat` 里，有现成的工具可以读出来。重要的判断应当放在服务器上。

| | CoreCLR | IL2CPP |
|---|---|---|
| 打包 | 快 | 慢，第一次尤其慢 |
| 运行时加载新的 C# DLL | 可以 | **不可以** |
| 看到源码 | 用 ILSpy 直接看 | 只能看到名字和机器码 |
| 能用在哪 | 桌面平台 | 所有平台，iOS、主机必须用 |
| 常见用法 | 开发和测试 | 正式发布 |

不管平时用哪种，**发布前必须用 IL2CPP 包完整测试一遍**，不要等到最后一天才第一次打。

---

# 第六部分：IL2CPP 的限制

## 6.1 根源只有一个

IL2CPP 包里**没有能把 IL 变成机器码的东西**。所以，凡是“运行时才产生新代码”的写法，都不能用。

| 写法 | IL2CPP 实测 |
|---|---|
| 普通反射：按名字找类型、创建对象、调用方法 | 可以，前提是没被裁剪 |
| 泛型，包括用反射拼出来的泛型 | 可以（旧版本 Unity 可能报错） |
| `Expression.Compile()` | 可以，但它不生成机器码，而是逐步解释，比较慢 |
| `DynamicMethod`、`System.Reflection.Emit` | **不可以** |
| `Assembly.Load` 加载新的 DLL | **不可以**，实测这个版本会直接崩溃 |

一些第三方库会用这类写法来加速，比如 JSON、依赖注入、对象映射。选库时，看它的说明里有没有写支持 IL2CPP 或 AOT。

> **这也是“代码热更新”困难的原因**：资源可以下载新的 AssetBundle，代码却不能直接下载新的 DLL 来运行。各种热更新方案，都是在绕开这个限制，阶段八会讲到。

## 实验 6：事故，公式失效

**情景**：为了“更快”，同事让伤害公式在运行时现场生成代码。Editor 里一切正常，IL2CPP 包里却报错。

1. 点“打开场景”并运行，“伤害公式”显示 26。
2. 打开 `Build/AssetCourse/Stage03_5/IL2CPP/Lab.exe`，看它显示什么。
3. 修改 `Runtime/Exercise/DamageFormula.cs`，保持功能不变，让两边都算对。
4. 点“打 IL2CPP 包，运行并检查”。

<details><summary>会看到什么</summary>

```text
伤害公式=失败，PlatformNotSupportedException：Dynamic code generation is not supported on this platform.
```

意思是：这个平台不支持动态生成代码。同一份代码，打成 CoreCLR 包则完全正常。

另外，“反射创建”也会失败，那是第 ③ 步的裁剪造成的，和这个事故无关。它在两种包里都会失败。

</details>

<details><summary>思路</summary>

公式的**形状**是固定的，变化的只有倍率 `rate`。变化的是数据，不是代码，所以不需要生成新代码。

</details>

参考答案在 `Solution~/DamageFormula.cs`。

## 6.2 崩溃了怎么找位置

IL2CPP 包崩溃时，日志里往往只有一串地址，要靠 `.pdb`（Windows）、符号文件（Android）或 dSYM（iOS）才能还原成函数名。

- 它们在输出目录旁的 `Lab_BackUpThisFolder_ButDontShipItWithYourGame/` 里。名字说得很清楚：**自己保存好，不要发给玩家**。
- **每次发布都要存档**。重新打包得到的符号，对不上已经发出去的包。

---

# 第七部分：守住成果

程序集会悄悄变大：引入一个库、改了裁剪设置，都可能让包多出几 MB。办法和阶段三一样，让每次打包自动比较。

## 实验 7：程序集体积检查器

完成 `Editor/Exercise/AssemblyGuard.cs` 里的 `FindGrown`：比较两次打包，找出增长超过上限的程序集，增长最多的排最前。

<details><summary>思路</summary>

1. 以**这一次**的列表为准，逐个去上一次里查大小。
2. 查不到，说明是新增的，从 0 开始算。
3. 算出增长量，筛选，排序，取出名字。

</details>

参考答案在 `Solution~/AssemblyGuard.cs`。

---

# 补充：还应该知道的

**脚本后端在哪里设置**：`Project Settings > Player > Other Settings > Scripting Backend`。每个平台单独设置。

**IL2CPP Code Generation**：同一处的选项。`Faster runtime` 运行更快；`Faster (smaller) builds` 生成的代码更少，打包更快，包也更小。

**Android 的 CPU 架构**：同一份 C++ 要为每种 CPU 各编译一次。勾选两种架构，第 ⑤ 步的时间和代码大小都差不多翻倍。

**native 插件**：C++ 写好的库，C# 用 `[DllImport]` 调用。它不经过前四步，在第 ⑥ 步链接，或在运行时加载。每个平台都要准备各自的文件。

**Burst 是另一条路**：带 `[BurstCompile]` 的代码由 Burst 直接变成机器码，不经过 C++。打包日志里会看到它单独的步骤。

---

# 过关标准

1. 一个脚本在 `Assets/A/B/C.cs`，`A` 和 `B` 目录都有 asmdef，它进哪个程序集？
2. 为什么打包时要重新编译 C#，不能直接用 Editor 的 DLL？
3. 按顺序说出 IL2CPP 的七个步骤。哪一步最慢？CoreCLR 到哪一步就结束了？
4. 类名在 IL2CPP 包的哪个文件里？没有它，什么功能会失效？
5. 打包日志里出现 `cl.exe` 报错，要检查 C# 代码吗？
6. 一个 JSON 库在 Editor 里正常，IL2CPP 包里报错。可能是哪两步的问题？怎么区分？
7. 为什么 IL2CPP 包不能靠下载新的 DLL 来更新代码？

<details><summary>参考答案</summary>

1. `B` 目录的那个，往上找最近的一个。
2. 宏和平台不同：`UNITY_EDITOR` 不成立，也不能包含只用于 Editor 的程序集。
3. 划分程序集、C# 编译、裁剪、IL 转 C++、C++ 编译、链接、运行。C++ 编译最慢。CoreCLR 做完裁剪，就把 DLL 放进包了。
4. `global-metadata.dat`。没有它，反射找不到任何类型，包根本无法启动。
5. 通常不用。先看第一条错误，检查 C++ 工具链是否安装、native 插件的源码是否正确。
6. 第 ③ 步裁剪删掉了要用的类型，或第 ⑦ 步用了 `Reflection.Emit`。看错误内容：找不到类型或构造函数是前者，说不支持是后者；也可以打一个 CoreCLR 包对比，裁剪问题在两种包里都会出现。
7. DLL 里是 IL，IL2CPP 包里没有能把它变成机器码的东西。

</details>

# 排查口诀

```text
类明明存在却找不到       → asmdef 引用了吗？类是 public 吗？
IDE 标红但 Unity 正常     → 工程文件没更新，不是代码的错
打包几秒就失败           → 运行时代码用了 UnityEditor
日志里有 cl.exe / .cpp    → C++ 工具链或 native 插件，看第一条错误
打包成功，运行找不到类型 → 裁剪：Preserve / link.xml
打包成功，运行说不支持   → 运行时生成代码：换写法或换库
只有一串地址的崩溃       → 找这次打包存档的符号文件
```

**下一步**：资源和代码都在包里了，但改一张图仍要重新发布整个游戏。阶段四把**资源**从包里拆出来。代码能不能也拆出来？带着这个问题，到阶段八再回答。
