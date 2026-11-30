# 诊断 C：Runtime 与 Unity 读取 Oracle 的位置（只读）

- 日期：2026-11-28。没有修改代码。

## 结论

- **ADR-0006 规定"表现层（包括 Unity）不得读取 Oracle"**。但从 U0 起，玩家界面的数据就几乎都来自 Oracle 视图：
  - ADR-0038 / 0039 / 0040 / 0041 都写明了用 Oracle，却没有任何 ADR 记录这个偏离。
- Core 的 Player 层是**有意做粗的**：
  - 只有总人口、家户数和家户人数，**没有任何逐人数据**；
  - 库存只有档位（空 / 低 / 正常 / 高 / 满），**没有精确数量**；
  - 工坊只有排队数和开工数。
- 所以"只读 Player 层"不是替换几行代码的问题：
  - 现有 HUD 的精确库存、每日流水、居民详情、岗位人数、死因都会消失，或者变成档位；
  - 要保留它们，需要先由 PM 决定哪些事实算"玩家已知"（ADR 修订），再在 Core 里**新增 Player 视图的只读接口**。这不改模拟规则，但属于 Core 代码。
- 调试和测试代码（`GuiTestBridge`、`RuntimeSelfTest`、`DebugHud`）读取 Oracle，符合 ADR-0006（"Oracle 仅用于调试、测试与批量模拟"），不需要替换。

## 表：玩家界面相关的 Oracle 读取

| 文件:行 | 读取的数据 | 玩家可见 | 对应的 Player 视图 | 替换难度 |
|---|---|---|---|---|
| `src/Colony.Runtime/ResidentView.cs:105–111` | 每个人：在世、年龄（天）、家户、岗位、健康、各技能、年龄段（`NeedsOracleView.BandOf`）、授课 / 听课 / 学徒 / 师傅、人才、专业（`SkillsOracleView.Model`）、田地归属与位置 | 是（居民小人、选中居民的说明、人口面板名单） | **没有逐人的 Player 视图**。只有 `SkillsPlayerView` 的专业 / 资格日、`TalentPlayerView.IsTalented`（逐人），以及 `PopulationPlayerView.HouseholdSize` | **L** |
| `src/Colony.Runtime/SettlementView.cs:285–286` | **死因**（`LifecycleOracleView.CauseAt`）、死亡日、出生事件、年龄、家户 | 是（人口面板的死因与出生死亡数） | 死因：`LifecyclePlayerView.CauseAt`，**要先执行调查命令 37** 才有；出生 / 死亡：`RecordsPlayerView` 编年史只有日期和类型，没有是谁 | **M**（需要界面上的"调查"操作；数量可以用编年史计数） |
| `SettlementView.cs:339–342` | 岗位：在岗人数（逐人 `JobOf`）、定额、优先级、适合劳动、留作照料、暂停、最低技能、年龄段 | 是（Work 抽屉、人口面板） | `WorkforcePlayerView`：`Quota`、`Priority`、`FillBand`（档位）、`IdleWorkers`。**没有精确在岗人数、暂停状态、逐人数据** | **M**（定额、优先级可以直接换；在岗人数和暂停要加接口） |
| `SettlementView.cs:257` 及 `576`、`723` | 精确库存、上一日按原因的流水、容器用量与容量 | 是（顶栏资源、资源面板、警告、仓库说明） | `StoragePlayerView`：`StockBand`、`FillBand`（**只有档位**） | **M–L**（要么改成只显示档位，要么加接口） |
| `SettlementView.cs:411–412`、`630–640` | 工坊订单的配方、批数、状态；农田阶段 | 是（工作点状态、等木材提示） | `WorkshopPlayerView`：`QueueLength`、`WorkingOrders`；`AgriculturePlayerView`：`GrowingFields`、`RipeFields`、`FoodBand` | **M** |
| `SettlementView.cs:764–780` | 每块田：位置、作物、阶段、上次收成、所属家户 | 是（选中农田的说明） | 没有逐田的 Player 接口 | **M** |
| `src/Colony.Runtime/WorldView.cs:123–131` | 家户数、容器数与容量 | 是（世界对象与说明） | 家户数：`PopulationPlayerView.HouseholdCount`；住所 / 容器 / 工作点的格子：`SpatialPlayerView`（已在使用）；容量没有接口 | **S**（家户数）/ **M**（容量） |
| `WorldView.cs:268` | 农田阶段（地图上的颜色） | 是 | 没有逐田接口 | **M** |
| `src/Colony.Runtime/GameSession.cs:191–193` | 存活人数、库存（调试摘要 `Snapshot`） | 否（调试） | — | 不需要 |
| `src/Colony.Runtime/ManagementController.cs:112、195–196、236、358、374` | 定额、优先级、暂停、在岗、空闲合格者（逐人）、教育优先级、工坊队列、拒绝计数 | 间接（命令生命周期、缺员说明、燃料订单反馈） | 定额 / 优先级：`WorkforcePlayerView`；教育优先级：`EducationPlayerView.Priority`；暂停、逐人合格者、工坊队列与拒绝计数没有接口 | **S**（定额、优先级、教育）/ **M**（其余） |
| `unity/Assets/Scripts/Runtime/RuntimeHost.cs:52` | 存活人数（新游戏提示） | 是 | `PopulationPlayerView.TotalPopulation` | **S** |
| `unity/Assets/Scripts/Debug/GuiTestBridge.cs:73、80、93` | 人口、订单 | 否（测试） | — | 不需要 |
| `unity/Assets/Scripts/Debug/RuntimeSelfTest.cs`（多处） | 人口、岗位、订单、库存、农田 | 否（测试） | — | 不需要 |

## 重点项

- **死因**：Core 设计是死因要先调查才可知（`InspectCauseCommand` 37 → `LifecyclePlayerView.CauseAt`）。现在的人口面板直接显示 Oracle 死因，等于跳过了这个玩法。替换后，玩家要对每个死者点"调查"。这是设计决策，不只是技术替换。
- **居民详情**：选中居民时显示的年龄、家户、岗位、技能、健康、授课等都来自 Oracle，Player 层没有逐人接口。
- **家户信息**：Player 层有家户人数（`PopulationPlayerView.HouseholdSize`）、儿童 / 劳动者 / 老人人数（`NeedsPlayerView`）、病人数（`HealthPlayerView.HouseholdSick`）、困境档（`LifecyclePlayerView.HouseholdHardshipBand`）、故事条数（`RecordsPlayerView.HouseholdStoryCount`）。家户层面相对完整，可以作为小传的主体。

## 需要 PM 决定

1. **是否修订 ADR-0006**：定义一组"可观察事实"，例如人能看见的年龄段、岗位、所在家户、库存实数，并允许在 Core 里新增对应的 Player 视图接口（只读、不改模拟）。
2. 或者坚持 ADR-0006：界面改成只显示档位，HUD 会退化很多。
3. 死因是否改为"要先调查"。
