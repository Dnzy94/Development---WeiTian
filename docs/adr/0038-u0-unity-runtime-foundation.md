# ADR-0038 U0 Unity Runtime Foundation

状态：已实现并在 Unity 中实机验证。
- 本机 Windows / .NET 10.0.403：`dotnet test` 1132/1132，`verify` PASS。
- Unity 6000.6.11f1（经用户授权用 winget 安装，用户本人登录并激活 Personal 许可证）：`unity/` 以 batchmode 打开、编译无错误；
  Windows Standalone（Mono，D3D12）构建成功；构建出的 `Weitian.exe` 窗口模式运行自检 **RESULT: PASS**（见六）。

## 一、只读检查结论
- Core 推进入口：`Simulation.Step()`（每次一个 tick，每天 4 个 tick）；生产链路 `SettlementFactory.Create(content, seed, ticksPerDay)`；存读档 `SaveFile.Write/Read`；`StateHash()`。
- 没有静态可变模拟状态；Core 与 IO 已是 netstandard2.1 的 Unity 本地包（`package.json` + asmdef，`noEngineReferences: true`）。
- 仓库里没有 Unity 项目，只有 M0 的 `unity-smoke/` 样例；节奏在 `content/pacing.json`（早期一年 840 真实秒）。

## 二、决定
- **Core 不改。** 新增引擎无关的适配程序集 `src/Colony.Runtime`（netstandard2.1，引用 Core 与 IO，不引用 Unity；有 `package.json` 与 asmdef，供 Unity 作本地包使用）。
  IO 只新增一个只读访问器 `StorageParamFile.ResourceName(kind)`（复用已有的资源名称表，给 HUD 显示用）。
- **`SimSpeed`**：`Paused / X1 / X2 / X5 / X10`，整数倍率 0/1/2/5/10（Runtime 自己定义；`pacing.json` 里旧的 `SpeedMultipliers` 未使用、未修改）。
- **`SimulationClock`**（全部整数）：现实时间以整数微秒输入；累加 `微秒 × 倍率 × 每年 tick 数`，每满 `每年现实微秒数` 给出一个 tick（分数不丢）。
  暂停时不累计（恢复不补跑）；单帧最多计入 1 秒、最多给出 64 个 tick，积压丢弃（只影响体感，不影响结果）。时钟只产生 tick 数。
- **`GameSession`**：持有 Simulation、时钟、种子（实例字段，不进静态状态）。`Update(realMicros)` 与 `StepTicks(n)` 都只调用 `Simulation.Step()`——
  **Core 不知道速度、帧率或是否暂停过**。存读档直接用 Core 的 `SaveFile`（读档 = 同内容同种子新建模拟后读入，Core 校验全部生效）；
  `Snapshot()` 只读 Oracle 视图生成调试摘要（日期、人口、资源、StateHash），每个 tick 最多重算一次。新游戏从暂停开始，调试种子 12345。
- **Unity 项目 `unity/`**（Unity 6）：`Packages/manifest.json` 引用三个本地包与 Newtonsoft；脚本在 `Assets/Scripts/`（Runtime / Presentation / Debug / Editor）。
  - `WeitianBootstrap`（`RuntimeInitializeOnLoadMethod`）在任何场景加载后搭建 Runtime + HUD + 占位世界 + 相机——不手写场景 YAML。
  - `RuntimeHost`：每帧 `Time.unscaledDeltaTime` → 整数微秒 → `GameSession.Update`。浮点只在 Unity 的现实时间一侧，从不进入 Core。
  - `DebugHud`（IMGUI）：日期、速度、暂停、人口、资源（读 Core 资源定义）、StateHash、上一帧 Core 用时与 FPS、存档/读档。
  - `TopDownCamera`：俯视略倾斜，WASD/方向键平移、滚轮缩放。输入统一读 IMGUI 事件（与旧输入系统和新 Input System 都兼容）。
  - `PlaceholderWorld`：32×32 的地面、聚落标记方块、方向光。
  - 编辑器菜单 `Weitian > Create U0 Scene`、`Weitian > Copy Content To StreamingAssets`；构建前自动复制 `content/`。
- 按键：Space 暂停/恢复，0 暂停，1 ×1，2 ×2，5 ×5，**4 ×10**（需求没有给 ×10 的按键，暂定 4），F5 存档，F9 读档。

## 三、确定性（`tests/Colony.Tests/U0RuntimeTests.cs`，10 项）
- 时钟：倍率精确（×1/×2/×5/×10 = 10/20/50/100 tick）、暂停永不推进、恢复不补跑、分数累积不丢、单帧上限、非法速度拒绝。
- 节奏：×1 每 tick 583,334 微秒（一天约 2.33 秒）；新游戏从暂停开始。
- 暂停 10 秒的帧期间 tick 与 StateHash 不变；恢复回到暂停前的速度并与直接推进一致。
- 7 秒现实时间：×1/×2/×5/×10 = 12/24/60/120 tick。
- **100 游戏日：×1、×2、×5、×10 的 StateHash 与直接 `Step(400)` 完全相同。**
- **30 / 60 / 144 FPS 与抖动帧（1 微秒到 250 毫秒混合）的 StateHash 完全相同。**
- ×5 → 暂停 → ×1（抖动帧）→ ×10 与不中断推进完全相同。
- 存档 → 继续 30 天 → 读档：tick 与 StateHash 回到存档时；读档后继续到 100 天与不中断一致；读档不改变速度。
- 同种子初始状态相同、不同种子不同；摘要读取不改变模拟。
开发中修复：直接 `SetSpeed(Paused)` 之后"恢复"会回到 ×1 而不是暂停前的速度——改为在 `SetSpeed` 里统一记录最近的非暂停速度。

## 四、限制与后续
- **Must Fix Now**：无。
- Known Calibration：×1 的一天约 2.33 秒（沿用 `pacing.json`）；×10 的按键暂定为 4；单帧上限 64 tick（×10 时约 17 tick/秒，远低于上限）。
- Model Limitation：存档只保存在内存（一份快速存档）；没有存档文件选择界面。HUD 是 IMGUI，中文字体未处理（HUD 用英文）。IL2CPP 后端尚未构建验证（本阶段只验证了 Mono）。
- Future Architecture：U1 地图与建筑显示应从 `GameSession.Simulation` 的 PlayerView 读取；如果以后需要更快的速度，单帧上限与"每帧计算 StateHash"的调试开销需要重新评估。

## 五、边界确认
没有新增模拟规则、系统、参数、RNG 域；Core 与 S11 内容未改；Core 不依赖 Unity；没有 ECS、DI、EventBus、多线程、缓存框架。

## 六、Unity 实机验证（Unity 6000.6.11f1，Windows Standalone，Mono，NVIDIA GTX 1060 / D3D12）
- 首次 batchmode 打开：Unity 生成 ProjectSettings/Library，把默认模板包写进 `manifest.json`；已删去与本项目无关的包（内购、分析、协作代理、多人中心、2D、导航、XR 旧输入、Timeline）。`com.unity.nuget.newtonsoft-json` 被 Unity 升到 3.2.2。
- 编译：Colony.Core / Colony.IO / Colony.Runtime 本地包与 Weitian.Unity、Weitian.Unity.Editor 程序集无错误。
- 构建：`Unity -batchmode -quit -projectPath unity -executeMethod Weitian.Unity.Editor.WeitianEditorTools.BuildWindows` → `unity/Builds/Windows/Weitian.exe`。
- 运行时自检（`Weitian.exe -weitianSelfTest -weitianSelfTestLog <路径>`，真实帧循环，约 25 秒后自动退出）：

| 检查 | 结果 |
|---|---|
| 新游戏从暂停开始，暂停 1 秒不推进 | PASS（tick 0） |
| ×1 推进 5 秒，日期增加 | PASS（8 tick，第 1 天 → 第 3 天，1.59 tick/秒；理论 1.71） |
| 暂停 3 秒 tick 与 StateHash 不变 | PASS |
| ×2 / ×5 / ×10 依次更快 | PASS（3.31 / 8.62 / 17.24 tick/秒；理论 3.43 / 8.57 / 17.14） |
| 存档 → ×10 继续 → 读档，tick 与 StateHash 回到存档时 | PASS（tick 96，45C4A46B5483330A） |
| 帧循环驱动的状态 = 新会话直接推进同样 tick | PASS |

- 截图：HUD 显示日期、速度、人口 23、StateHash、13 种资源、"Loaded OK"，FPS 59–60；占位地面与聚落标记正常渲染。
- **跨运行时**：Unity 构建（Mono）在 tick 96 的 StateHash `45C4A46B5483330A` 与 .NET 命令行直接推进的结果逐位相同。
- 开发中修复：
  1. 独立构建默认失焦即暂停帧循环，后台启动的自检卡住——自检模式下设 `Application.runInBackground = true`（只在自检时）。
  2. 运行时创建的占位物体在构建中显示洋红色（Standard 着色器没有被任何场景引用而被剔除）——构建前生成 `Assets/Resources/WeitianPlaceholder.mat`，运行时用它上色。
- 自检模式只在命令行参数 `-weitianSelfTest` 存在时启用，不改变任何游戏规则；正常启动不受影响。
