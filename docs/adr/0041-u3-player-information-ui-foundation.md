# ADR-0041 U3 Player Information & UI Foundation

状态：已实现，并已在 Unity 中实机验证。
- 本机 Windows / .NET 10：`dotnet test` 1152/1152（原 1144 + 新增 8），`verify` PASS。
- Unity 6000.6.11f1：Windows Standalone 构建成功；`Weitian.exe -weitianSelfTest` 实机自检 **RESULT: PASS**，44 项（U0 + U1 + U2 + U3，其中 U3 新增 21 项）。

## 一、只读检查结论：复用了哪些 Core 数据
| 玩家信息 | 来源（只读） |
|---|---|
| 日期、季节 | `Simulation.Time`（Core 日历 `GameTime`：Year、DayOfYear、Season） |
| 资源名称 | `StorageParamFile.ResourceName`（Core/IO 资源名称表，13 种） |
| 资源库存 | `StorageOracleView.Stock` |
| 每日变化 | `StorageOracleView.LastDayFlow(kind, cause)`：Core 账本按原因记录的上一日流入（来源 0–3）、流出（去向 4–9） |
| 短缺 | `LastDayFlow(kind, FlowCause.Shortage)`：需要但没拿到的量 |
| 仓库 | `ContainerCapacity` / `ContainerUsed` / `ContainerStock` |
| 人口、家户、岗位、技能 | `PopulationOracleView` |
| 年龄段 | `NeedsOracleView.BandOf`（Core 的儿童/劳动/老年阈值，UI 不重新定义） |
| 状态 | U2 `ResidentView`（Working = S11.3 最后实践日 = 上一日；教育安排） |
| 岗位列表 | `Job` 1..`Job.Count`；定额 `WorkforceOracleView.Quota` |
| 工坊 | `workshop.json` 配方（原料、产物），`WorkshopOracleView` 订单队列与状态 |
| 农田 | `AgricultureOracleView`：阶段、作物、所属家户、上次收成 |
| 出生、死亡 | `LifecycleOracleView.DeathDay` / `BirthEvent`，以及人口年龄 |

- 两年的实测中，每种资源每天的"上一日流入 − 流出"都等于真实的库存变化，0 处不符；dotnet 测试 400 天逐日再次验证。所以 HUD 上的 "±x/day" 是 Core 的真实数据，不是估算。
- 没有发现 Core 里已有的"警告"或"短缺提示"系统；只有短缺流水和农业的 `Hungry` 标志。
- Core 没有 "wood" 这种资源，只有 timber（原木）和 lumber（木板）。主 HUD 显示 Core 名称 timber。

## 二、架构
```
Core Step → ResidentView / SettlementView（每个 tick 最多重算一次）→ PlayerHud 每帧只画视图模型
```
- `Colony.Runtime.SettlementView`（新，只读）：
  - 资源行（名称、库存、上一日流入/流出）；
  - 人口概况（年龄段、各状态、家户数、近 N 天出生/死亡）；
  - 岗位行（在岗、上一日开工、Idle、定额）；
  - 生产点（在岗、上一日开工、Active、配方、订单）；
  - Idle 名单；
  - 警告；
  - 选中说明（房屋、仓库、工作点、农田）。
- `Colony.Runtime.TimeControls`（新）：按钮与键盘都先变成同一个动作，再调用同一个 `GameSession`（`SetSpeed` / `TogglePause`）。
- `ResidentView.Version`（新）：U2 的居民渲染与 U3 的聚落视图共享同一个 `ResidentView`，按版本号判断是否有新数据。
- `content/ui.json` + `Colony.IO.UiParamFile`（新）：主 HUD 显示哪些资源、警告阈值。只属于表现层，不进 Core、存档或 StateHash。未知字段、未知资源名直接报错。数值为 **Provisional / Not User Frozen**。

## 三、Player HUD
- **顶栏**：
  - 日期：`Year 2 · Day 25 · Spring`；
  - `Population 24` 按钮，点开人口面板；
  - 主资源 food / fuel / timber：数量、上一日净变化（绿 + / 橙 −），悬停显示流入与流出；
  - Resources、Work 两个按钮；
  - `PAUSED` 或当前速度；
  - 速度按钮 `II ×1 ×2 ×5 ×10`，当前项高亮。
- **警告卡片**：左上，最多 4 张，Critical 排在前面；左边色条区分 Info（蓝灰）、Warning（琥珀）、Critical（红）。
- **左侧抽屉**（三选一）：
  - **Resources**：全部 13 种 Core 资源；
  - **Population**：
    - 总数与家户数；
    - 成人、儿童、老人；
    - Working、Idle、Students、Apprentices、Teachers、Children at home、No job；
    - 近 60 天出生与死亡；
    - Idle 名单（"Resident #8 Farming Idle"，点击即选中该居民）；
  - **Work**：
    - 每个岗位的在岗（上一日开工 / Idle）与定额；
    - 每个生产点 Active 或 Not working。
- **右侧选中面板**：标题加真实数据，`x` 或 Esc 关闭。
- **页脚**：按键提示；F5/F9 存读档时显示几秒提示。
- **悬停提示**：资源、警告、按钮。只是 IMGUI 自带的 tooltip，不是框架。
- **视觉**：中性深色面板、清楚的字号层级、少量状态色；没有动画、渐变、着色器。资源"图标"是按资源编号上色的小方块占位。界面按屏幕高度等比缩放（≥ 900 像素时放大）。

## 四、选中
| 对象 | 显示 |
|---|---|
| 居民 | U2 说明：编号、年龄（年龄段）、家户、岗位、技能、资质、状态、住所、工作点、去处。脚下有黄色圆盘标记 |
| 房屋 | `House / Household h / Residents: n (adults, children, elders)` 及每个成员的岗位与状态 |
| 仓库 | 容量、已用、各资源库存（`ContainerStock`）、接收的资源 |
| 工坊 / 工作点 | 岗位、在岗人数、上一日开工人数、`Active: Yes/No (no real work yesterday)`、授课人数、配方（`timber → lumber` 等）、订单与状态（`waiting for inputs` 等） |
| 农田 | 所属家户、阶段、作物（content id）、上次收成 |
| 森林 / 地面 | 地形、位置、高程、植被（不显示任何"可采伐量"） |

"Active"与居民的 Working 用同一个判断（S11.3 的最后实践日）。工坊订单是"in progress"并不等于开工；没有人真实干活就显示 No。

## 五、警告（只显示 Core 能证明的问题）
| 等级 | 代码 | 条件（Core 数据） | 文字 |
|---|---|---|---|
| Critical | `food_none` / `fuel_none` | 上一日有短缺流水，或者库存为 0 且上一日有消耗 | `No food left` / `Short by X yesterday` / `Current stock: Y` |
| Warning | `food_low` / `fuel_low` | 库存 < 上一日实际流出 × `ui.warning.food_low_days`（20）/ `fuel_low_days`（15） | `Food is running low` / `Current stock: Y` / `Used yesterday: U (about D days)` |
| Warning | `population_declining` | 最近 `population_window_days`（60）天内死亡多于出生 | `Population is declining` / 出生、死亡、人口数 |
| Info | `idle_many` | 有岗位的人中，上一日没有真实开工的比例 ≥ `idle_info_permille`（300‰） | `6 residents idle` / `6 of 7 residents with a job did no real work yesterday` |

- 文字只陈述事实和数字，不用 "CRISIS"。不猜测 Idle 的原因（Core 没有逐人的"为什么没干活"数据）。
- 警告不修改 Core。

## 六、Debug 与 Player 分离
- `PlayerHud`（`Assets/Scripts/UI/`）是正式界面，只读 `SettlementView` 和 `ResidentView`。默认不显示 tick 和 StateHash。
- `DebugHud` 默认隐藏，F3 切换，只显示开发信息：
  - tick、StateHash、种子、速度；
  - 每帧推进的 tick 与耗时、FPS；
  - 世界摘要、居民摘要；
  - 快速存档状态。
- 玩家界面不依赖调试层的任何文字。
- 键盘统一由 `PlayerHud` 处理：Space、0/1/2/5/4、F3、F5/F9、Esc。速度按钮和键盘都走 `TimeControls`，没有第二套计时。
- 玩家在 U3 只能查看、选择、暂停、调速，没有任何管理操作。

## 七、测试
- **dotnet**：`tests/Colony.Tests/U3SettlementViewTests.cs`，8 项，覆盖要求的 1–18 项。
  | # | 内容 |
  |---|---|
  | 1 | 资源：13 行 = Core 种类；名称来自名称表；库存 = Core；400 天逐日验证"上一日净变化 = 库存真实变化"；未结算前不显示变化；主资源 = ui.json |
  | 2 | ui.json：未知资源名或未知字段时报错 |
  | 3 | 人口：3 个种子 × 2 年，每 30 天比对总数、家户、儿童/成人/老人（Core `BandOf`）、教师、各岗位在岗与上一日开工、定额、Idle 名单、各状态之和 = 总数 |
  | 4 | 选中：每个房屋、工作点、农田、仓库的说明与 Core 一致；居民说明含 Core 的家户与岗位 |
  | 5 | 警告：两个会话结果相同；阈值关闭时不出现；`food_low` 恰好在阈值满足时出现；很高的阈值能触发 `Food is running low`；Critical 排在前面 |
  | 6 | 人口下降：死亡多于出生时出现，详情含 Core 人口数 |
  | 7 | 视图与选中说明不改变 StateHash，同一 tick 不重算 |
  | 8 | 时间控制：按键序列与按钮序列使速度、tick、StateHash 完全相同 |
- **Unity 实机自检，U3 部分**：
  | 检查 | 结果 |
  |---|---|
  | 屏幕日期 = Core 日历 | PASS（`Year 2 · Day 25 · Spring`） |
  | 屏幕人口 = Core 在世 | PASS（24） |
  | 屏幕 food / fuel / timber = Core 库存 | PASS（15918 / 271 / 0） |
  | 速度与暂停显示 | PASS |
  | 调试层默认隐藏；F3 显示 tick 与 StateHash；再按隐藏，StateHash 不变 | PASS |
  | 人口面板 = Core | PASS（儿童 11、成人 11、老人 2、Working 1、Idle 6） |
  | 速度按钮 = 键盘（×1 ×2 ×5 ×10） | PASS |
  | ⏸ 按钮 = Space（暂停期间 tick 与 StateHash 不变；恢复到暂停前速度） | PASS |
  | 点选居民 | PASS |
  | 点选房屋 | PASS |
  | 点选工坊 | PASS |
  | 点选农田 | PASS |
  | 点选仓库 | PASS |
  | 默认阈值下的警告 | 只有 `idle_many`（春季农闲，真实情况） |
  | 提高 UI 阈值后出现 `Food is running low` | PASS |
  | 警告不改变 StateHash | PASS |
  | 恢复默认阈值后 `food_low` 消失 | PASS |
  | UI 全程不改变 Core（StateHash = 直接推进） | PASS（tick 1563 `D4A6010B61EDA829`） |
- **截图**（`unity/Logs/`）：
  - `u3-selftest-hud.png`：主 HUD 与人口面板；
  - `u3-selftest-hud-resident.png`：选中居民；
  - `u3-selftest-hud-storage.png`：选中仓库，资源抽屉打开；
  - `u3-selftest-hud-warning.png`：警告状态。
  另有 U1/U2 的总览、聚落和居民截图。

## 八、已知限制（Core 尚未提供的信息）
- **Ore / Coal are not currently represented as Core resources.** 也没有 "wood"，主 HUD 显示 timber。
- 每日变化只有"上一日"一天的值。Core 不保存多日历史，所以没有趋势、平均值或预测。
- 每种资源只有总流入和总流出，原因分类（吃、播种、腐败……）存在于 Core 账本中，但 UI 尚未分项展示。
- 食物警告只看 food，不把 preserved（保存食物）算作口粮。是否计入需要设计确认。
- Idle 没有逐人原因，Core 不记录"为什么没开工"，所以只显示 Idle。
- 作物没有显示名，只显示 content id（crop0 / crop1）。岗位、地形、工作点的显示名是表现层翻译表，岗位列表本身由 `Job.Count` 动态生成。
- 森林没有木材存量或可采伐量。
- 书籍和创新尚未进入玩家界面，只能通过选中居民看到资质。
- 资源"图标"是色块占位；暂停按钮用 `II`，因为默认字体没有 ⏸ 字符。
- 自检中的按钮与键盘操作调用的是界面所用的同一个入口方法（`PressSpeedButton` / `PressKey`），并非由操作系统产生真实鼠标点击。真实点击需要手动验证。
- 自检截图时关闭了悬停提示，因为系统鼠标停在窗口里会留下提示框。
- 自检的警告截图是通过提高 UI 阈值（只改表现层参数）触发的。默认种子在这个时间点食物充足，只会出现 Info。
- 本阶段的阈值和布局都是 **Provisional / Not User Frozen**。
