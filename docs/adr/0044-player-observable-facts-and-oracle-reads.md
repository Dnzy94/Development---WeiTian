# ADR-0044 玩家可观察事实与表现层的 Oracle 读取（修订 ADR-0006 的建议）

## 状态

**Accepted**（2026-11-28，PM 批准；指令 010 阶段 1 改状态）。

- 草稿：2026-11-28，指令 006（Proposed）。
- 自本日起，ADR-0006 中"表现层不得读取 Oracle"按第三节的修订执行。

## 一、如实记录：现状与 ADR-0006 的偏离

- **ADR-0006**（M0，已采纳）规定：
  - Core 对外的出口是 `Enqueue`、`Player`、`Signals`；
  - "`Oracle`（真相）仅用于调试、测试与批量模拟"；
  - "**表现层（包括 Unity）不得读取 `Oracle`**"。
- **实际情况**：从 U0 起，玩家界面的数据大多来自 Oracle 视图：
  - ADR-0038（U0 调试摘要）、ADR-0039（U1 农田阶段）、ADR-0040（U2 居民的年龄、家户、岗位、技能、授课）、ADR-0041（U3 库存、流水、人口、岗位、出生死亡）都写明了 Oracle 来源；
  - U4 / U5 / U5.1 延续了这一做法。
- **此前没有任何 ADR 记录这个偏离**，也没有说明理由。
- 根本原因：Core 的 Player 层是有意做粗的。
  - 没有逐人数据；库存只有档位；工坊只有排队数。
  - 按 ADR-0006 的字面要求，U1–U5 的界面做不出来。
- 审计表（指令 005 阶段 C，`docs/audit/u6-diag-C-oracle-reads.md`）摘要：

  | 位置 | 数据 | Player 层对应 | 难度 |
  |---|---|---|---|
  | `ResidentView.cs:105–111` | 每个人的年龄、家户、岗位、技能、健康、授课 / 学徒、天赋、专业 | 没有逐人视图 | L |
  | `SettlementView.cs:285–286` | 死因、死亡日、出生 | 死因要先调查（命令 37）；编年史没有"是谁" | M |
  | `SettlementView.cs:339–342` | 岗位在岗人数、暂停、合格与留作照料 | 有定额和优先级；没有在岗人数和暂停 | M |
  | `SettlementView.cs:257 / 576 / 723` | 精确库存、每日流水、容器用量 | 只有档位 | M–L |
  | `SettlementView.cs:411–412 / 630–640 / 764–780`、`WorldView.cs:268` | 工坊订单、逐田状态 | 只有汇总数 | M |
  | `WorldView.cs:123–131` | 家户数、容器容量 | 家户数有；容量没有 | S / M |
  | `ManagementController.cs`（多处） | 定额、优先级、暂停、合格者、工坊队列 | 部分有 | S / M |
  | `RuntimeHost.cs:52` | 存活人数 | `PopulationPlayerView.TotalPopulation` | S |

- 调试与测试代码（`DebugHud`、`GuiTestBridge`、`RuntimeSelfTest`、Harness）读取 Oracle，符合 ADR-0006，不在迁移范围内。

## 二、建议的修订

1. **定义"玩家可观察事实"**：
   - 村里人合理知道的事，可以进入 Player 层；
   - 隐藏的真相（精确健康、精确技能、隐藏天赋、未调查的死因、未来天气等）不进入，或只给档位。
2. **允许 Core 新增只读的 Player 接口**（PM 决定 D2、D4，条件原样写入）：
   - 只读，不改模拟规则，不进 StateHash；
   - 字段只包含"村里人合理知道"的事实：姓名、年龄段、家户、当前岗位类别、已公开的资格、已公开的书和创新；
   - 精确健康值、精确技能值、隐藏天赋只给档位，或者不给；
   - 编年史 Player 接口增加事件编号（只读），让 `InvestigateEventCommand`（35）能在界面上使用；
   - **必须有测试**证明：增加接口前后，同一种子的 StateHash、存档字节、回放结果逐位不变。
3. **新面板只用 Player 层**（D3）：U6 起新增的面板（事件流、来访者、小传）一律不读 Oracle。架构测试应检查新读模型的源文件里没有 `Oracle`。
4. **旧 HUD 的 Oracle 读取列入迁移清单**，不整体重构，按难度逐步替换：

   | 优先 | 项目 | 难度 | 说明 |
   |---:|---|---|---|
   | 1 | 新游戏提示、家户数等已有 Player 接口的项 | S | 直接替换 |
   | 2 | 死因 | M | 改为"调查后才显示"（命令 37）。PM 已决定"先保持现状，以后改" |
   | 3 | 岗位在岗人数、工作点暂停 | M | 需要新增 Player 接口（在岗人数是可观察事实） |
   | 4 | 库存与流水 | M–L | 需要 PM 决定库存实数算不算可观察事实 |
   | 5 | 居民详情 | L | 依赖第 2 条的逐人接口 |

## 三、影响

- 修订后，ADR-0006 的"表现层不得读取 Oracle"改为："新代码不得读取；旧代码按迁移清单逐步移除"。
- Core 的模拟、存档格式、StateHash 不变：只新增只读接口。
- 来访者"接纳"按钮暂不开放（PM 决定 D1），与本 ADR 无关，记录在 `docs/U6_SLICE_B_SPEC.md` 第 0 节。

## 四、待批准事项

- ~~PM 与 Danny 批准本 ADR（Proposed → Accepted）~~：PM 已于 2026-11-28 批准。
- "库存实数是否算可观察事实"需要单独决定，它决定迁移清单第 4 项的做法。

## 五、第一批实现（指令 007，2026-11-28；当时状态为 Proposed）

**实际接口**：`Colony.Core.Observable.ObservableFactsPlayerView`。这是新类，只注册到 Player（`SettlementFactory`），不进 Oracle。

| 成员 | 内容 |
|---|---|
| `PersonSlots`、`Exists(id)`、`IsAlive(id)` | 人员表大小；是否真实存在过 / 在世（1 / 0） |
| `HouseholdOf(id)`、`JobCategoryOf(id)`、`AgeBandOf(id)` | 所在家户；当前岗位类别；年龄段（Child / Worker / Elderly，不给精确年龄） |
| `DeathDayOf(id)` | 死亡日（编年史已公开死亡）。死因仍须用命令 37 调查，见 `LifecyclePlayerView.CauseAt` |
| `HouseholdCount`、`HouseholdMemberCount(h)`、`HouseholdMemberAt(h, k)` | 家户在世成员。注意：Core 的 `PopulationModel.HouseholdMemberCount` 包含已故成员，这里只数在世的 |
| `NextPublicEventId(after)`、`PublicEventTypeById(id)`、`PublicEventDayById(id)` | 公开事件编号与增量游标（D4）；编号可直接用于命令 35 |
| `BookCount`、`BookJob / BookAuthor / BookDay(id)` | 已公开的书 |
| `InnovationCount`、`InnovationJob / InnovationCreator / InnovationDay(id)` | 已公开的创新 |

- 约定与既有 Player 视图一致：只返回 int，参数只用 int。
- 不提供精确健康、技能、天赋、死因；Core 没有姓名，界面显示居民编号。

**与草稿的差异**：草稿写"在既有 Player 视图里新增"。实际改成独立的新类，原因是既有视图有成员白名单测试（例如 `RecordsSystemTests` 的"玩家视图的公开成员应只有刻意粗略的四项"），铁律不允许改测试断言。第一次尝试导致这 4 个测试失败，已经回退；它们都不是 StateHash、存档、回放测试。

**测试证据**：
- `U6PlayerViewTests`：内容与 Core 一致；只暴露 int；命令 35 / 37 能用 Player 层拿到的编号调用；同种子同命令下，有无查询逐 tick StateHash 相同、存档字节相同；读档后视图仍在。
- `U6ReadModelTests`：新读模型源文件里没有 Oracle 引用；读模型不改 StateHash。
- 007 之前与之后的程序在 240 行实验结果上逐位相同（`docs/U6_PROGRESS.md`）。
- `U6DisplayFixTests.OracleReferences_DoNotGrow`：棘轮。007 没有新增 Oracle 引用行（Runtime 34、Unity 14）。

## 六、居民显示名（指令 010 阶段 2，2026-11-28）

- **名字是显示标签，不是 Core 证实的事实。**
  - Core 没有姓名；事件、记忆、规范里都没有名字。
  - 名字由 `Colony.Runtime.DisplayNames.Name(种子, 居民编号)` 用固定哈希（SplitMix64）算出：不进 Core 状态、不进 StateHash、不进存档，也不占用任何模拟随机序列。
  - 读档后种子相同，名字也相同。
- **不得用于任何游戏逻辑**：不能用来判断、排序、匹配或存储。
- 中文，不分性别（PM 决定）：
  - 40 个常见单姓，100 个常用名用字，名 1–2 字；
  - 有一份已知名人 / 敏感姓名的回避表（尽力而为，不保证完整）。
- 可能重名。统计 100 个种子 × 编号 0–69：7000 人中 4 人与他人同名（0.06%），2/100 个聚落出现过重名。所以界面统一显示"名字（#编号）"。
- 显示位置：
  - 家户小传（在世与已故成员）；
  - 选中居民面板（第一行 "Resident #编号 · 名字"，保留原前缀，因为自检按这个前缀判断）；
  - 选中房屋的成员列表；
  - 人口抽屉的 Idle 名单。
- 不显示的位置：
  - 事件流：Player 层的公开事件只有类型和日期，没有当事人编号，无法对应名字；
  - 来访者：来访者在加入之前没有居民编号。

## 七、累计流入 / 流出的只读视图（指令 010 阶段 3，2026-11-28，PM 批准）

- 新类 `Colony.Core.Observable.ResourceFlowPlayerView`，只注册到 Player：
  - `InTotal(kind)` / `OutTotal(kind)`：开局以来的累计流入 / 流出（整单位）。
  - 只返回 int，参数只用 int。
- 读的是 `ResourceModel` 已有的 `_produced` / `_consumed`。它们本来就在存档里、本来就进 StateHash，所以**不新增状态**，存档格式与 StateHash 都不变。
- 口径：流入是一切入库（收获、交易、远征带回、工坊产出），流出是一切出库（吃掉、腐坏、作原料、交易）。界面必须写"流入 / 流出"，不能写成"收获 / 吃掉"。
- Runtime 读模型 `FoodFlowView` 用它显示三行：
  - "近 30 天净变化"；
  - "近 360 天流入 / 流出"；
  - "开局以来"。
- 窗口值的计算：Runtime 每天记一笔累计值。这些记录不进存档，所以读档后从当时重新记，界面写明"读档前的日子不计"。"开局以来"直接取 Core 值，读档后仍然准确。
