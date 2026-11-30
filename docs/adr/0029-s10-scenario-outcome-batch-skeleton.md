# ADR-0029 S10 最小骨架：场景、结局、批量模拟

状态：已实现（静态检查通过；**未在本环境编译或运行**，等待 Windows 上的 `dotnet test` 与 `colony batch`）。
范围：只增加观察与运行外壳；**不改 M0–S9 的任何模拟行为**（唯一改动是给 `HealthOracleView` 加一个只读属性 `FoodSupplyPermille`）。

## 决定
1. **`Scenario`**（Core/Outcome）：Id、Name、Years、TicksPerDay、胜利人口（-1 = 不少于初始人数）、短缺判定阈值与"重大短缺"连续天数。
   不进存档、不进哈希、不是模拟状态。当前只有一个场景 `standard`（10 年）。胜利/短缺阈值是**暂定的游戏设计参数**。
2. **`SettlementOutcome`**（Core/Outcome）：初始/期末/峰值人口、出生、死亡、迁入、迁出、返乡者、家户数、剩余人员槽位与用完日、存续天数与灭绝日、
   短缺日/重大短缺/最长短缺、洪水、疾病暴发、教学（教师日、技能获得、损失产能）、远征、交易，另有一个诊断量 `BalanceResidual`（人口账目残差，预期 0，**不作为断言前提**）。
3. **`OutcomeObserver`**：只读 Oracle 视图。**没有第二套模拟状态**：
   - 终值直接读权威账本（`LifecycleOracleView.BirthsTotal/DeathsTotal/FloodsProcessed/Outbreaks`、`ExternalModel` 的来访者/迁出/远征/交易、`EducationOracleView`）。
   - 只有"随时间变化的量"（峰值人口、短缺日、槽位用完日）每个模拟日采样一次——这是对权威状态的观测，不进存档、不进哈希。
   - 迁入 = 外部世界里状态为 `Accepted` 的来访者数；返乡者被接纳时是以新人身份计入迁入的（`ExternalDeath`/`ExternalExit` 的语义见 LifecycleModel）。
4. **`SettlementFactory`**（IO）：从 `content/` 装配冻结的十六系统链路（与测试夹具 `S9Fixture.BuildChain` 同序）。
5. **`ScenarioRunner`**（IO）：一个种子、一个场景 → 一个结局。没有任何玩家命令（"让聚落自己过"的基线）；灭绝后立即停止。
   因此基线下远征与交易恒为 0（它们由玩家命令驱动）；字段已就位，等玩家/脚本策略出现后才有数据。
6. **`BatchReport` + `colony batch`**（IO / Harness）：场景 × 种子范围 × 年数 → 存活率、胜利率、灭绝、终局/峰值人口及分位数、
   终局人口直方图、出生/死亡/迁入/迁出、短缺、洪水、疾病、教学、远征、交易、槽位用完的运行数。只用整数聚合（比率为千分比），文本与 JSON 输出逐字节稳定；
   Harness 只在控制台额外打印墙钟用时，不写进 JSON。
   用法：`dotnet run --project src\Colony.Harness -- batch --scenario standard --seeds 1-100 --years 10 --json out.json`。

## 与审计的关系
批量结果要能**看见** A1/A2 的症状：`FreeSlots`/`SlotsExhaustedDay`（槽位用完）、`Households`（恒定）、出生与迁入的数量。
**不**在本阶段修复它们，**不**加缓存、聚合或多线程：先用批量模拟测出真实瓶颈，再决定是否优化。

## 明确不做
- 不设计"玩家策略"或自动统治者；不做多区域；不做诊断（"为什么灭绝"）。
- 不把任何未来架构提案当作已确认设计。

## 相关记录：需求状态过期窗口
S9 的外部系统在同一天改变人口（死亡、迁入、迁出）后，`NeedsModel` 已保存的逐家户数组会过期，读档时曾因此失败。
修复是 `NeedsModel.Resync()`（内部方法，外部系统每日末尾及每次人口变化后调用）。
**同样的窗口理论上也存在于生命周期的出生/死亡之后**；目前由外部系统的每日重算覆盖，生命周期自己没有调用。这是已知的、未单独证明的限制。

## 验证状态
- 静态检查：`/tmp/static_check.py` 无问题。
- 未编译、未运行（本环境没有 .NET）。新增测试见 `tests/Colony.Tests/OutcomeTests.cs`。

## 附录：人口学仪表（S10 Minimal Demographic Instrumentation）
目的：用真实 C# 批量数据验证人口审计里的假设（Python 移植只是假设，未与 C# 对拍）。**只读、只汇总，不改任何模拟行为。**

新增（全部是只读观测钩子或结局汇总，不进存档、不进哈希、不参与任何模拟决定）：
- `HealthOracleView`：`FuelSupplyPermille`、`SafeWaterPermille`、`IsIncapacitated(person)`（后者读现有判断）；`HealthModel.SafeWaterPermille`（只读属性）。
- `LifecycleOracleView`：只读参数访问器 `CollapseHealth`、`FertileMinYears/MaxYears`、`BirthMinHealth`、`BirthSpacingDays`、`BirthHouseholdMax`、`BirthChance10k`、`BirthHardshipCut`。
- `Colony.Core/Outcome/DemographicProbe.cs`：每个模拟日采样一次的聚合计数器；`OutcomeObserver` 调用它。
- `SettlementOutcome` 新字段；`BatchReport` 的文本与 JSON 新增 `demography` 部分。

数据来源：
- 死亡：读生命周期已记录的死因链（`CauseAt`，`Cause.Cold` 即呼吸道）、`DeathDay`、Needs 的年龄段、死者冻结的健康与疾病严重度。排除迁出者（他们"不再在世"但不是死亡）。
- 发病：读记录系统的未结束发病事件（`OpenOnset`）的变化，疾病种类由槽位给出（事件本身不带疾病种类）。
- 资源：读健康模型当天的食物、燃料满足度（农业、工坊每天写入的实际结果）；安全水目前没有任何系统写入，恒为参数值。
- 出生漏斗：不改 `Births()`；按它的判断顺序，用每天结束时的权威状态重放哪一道门挡住了哪个家户（预留位 → 间隔 → 适龄成年人不足 → 家户人数上限 → 概率为零 → 掷骰）。

已知的观测限制（明确不能可靠观察的部分）：
- 死因链按"贡献最大者"给出首位原因；"健康崩溃项"与"严重度项"的贡献在同一死因里相加，无法拆分。因此只报告"死亡时健康 ≤ 崩溃阈值"（崩溃项在起作用），不是"由崩溃项造成"。
- 食物/燃料满足度是当天采样值；健康系统在链条里排在农业与工坊之前，它用的是前一天的值。"死亡当天不足"按当天值，是近似。
- 出生漏斗在同一天有迁入/迁出时可能与 `Births()` 的判断时刻不一致，这些天记入 `FunnelUncertainDays`。
- 概率为零（困境削减到 0）在现有参数下不可能发生（最小概率 = 8 × 0.3 万分比），计数恒为 0，是结构性的。
- 未区分"同一出生机会失败是因为掷骰没中"与别的原因之外的情形：通过所有门槛但没有出生的家户·日 = `BirthAttempts − FunnelBirths`，即掷骰没中。
