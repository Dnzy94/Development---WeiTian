# ADR-0040 U2 Residents & Workforce Visualization

状态：已实现，并已在 Unity 中实机验证。
- 本机 Windows / .NET 10：`dotnet test` 1144/1144（原有 1139 项 + 新增 5 项），`verify` PASS。
- Unity 6000.6.11f1：Windows Standalone 构建成功，`Weitian.exe -weitianSelfTest` 实机自检 **RESULT: PASS**，共 U0 + U1 + U2 28 项。连续运行三次结果相同，居民摘要每次都是 `69B8FD0D4245A657`（tick 1537）。

## 一、只读检查结论
- **人口**：`PopulationOracleView` 提供每个人的在世状态、年龄（天）、家户、岗位（`JobOf`）和各岗位技能（`Skill`）。死者保留编号，但 `IsAlive` 为 false。
- **住所与工作点**：家户住所格来自 `SpatialPlayerView.HomeCell(household)`，岗位工作点格来自 `WorkplaceCell(job)`。农田格及其所属家户来自 `AgricultureOracleView.FieldCell/FieldOwner`。
- **教育**：`EducationOracleView` 提供授课技能（`TeachingSkill`）、听课技能（`AttendingSkill`）和师傅（`MentorOf`）。
- **专长与资质**：技能模型提供 `PrimarySpecialty`、第二专长、双专长资格（≤1%），以及 `LastPracticeDay`（某人某岗位最后一次真实实践的日子）。
- **天赋**：talent 视图提供天赋。健康：needs 视图提供健康状态。
- **Core 没有的东西**：没有"一天之内的时刻"（一个 tick 就是一整天），没有个人坐标、寻路、搬运和物流。所以一天内"出门 → 工作 → 回家"的位置变化只能放在表现层，**不进入 Core**。

## 二、居民模型
`Colony.Runtime.ResidentView` 是只读的：每个 Core tick 重读一次；同一 tick 内不重读；换了模拟对象（读档）时重建。每个在世居民生成一个 `ResidentViewModel`，字段包括：
- 编号、年龄（年）、年龄段、家户、住所格；
- 岗位、工作点格、岗位技能、第一/第二专长、双专长资格、天赋、健康；
- 状态、课程技能、师傅编号，以及当天的目的地格。

状态全部由 Core 数据推出，按下表顺序判断，先满足的为准：
| 状态 | 判断依据（Core） | 目的地 |
|---|---|---|
| Teacher | `TeachingSkill ≠ 0` | 所授技能的岗位工作点 |
| Working | 有岗位，且 `LastPracticeDay(id, job) == Day − 1`（上一日真的干过活） | 工作点；农民去自家家户的农田（`fields[id % n]`） |
| Apprentice | `MentorOf ≠ 0` | 师傅的工作点 |
| Student | `AttendingSkill ≠ 0` | 所学技能的岗位工作点 |
| Idle | 有岗位，但上一日没有真实实践（例如冬天无农活） | 同 Working（到工作点，以灰色显示） |
| Child / NoJob | 无岗位 | 留在住所 |

Working 与 Idle 的区分只看 Core 记录的真实实践，不做任何推测。

## 三、移动（表现层）
- **当天进度**：`GameSession.DayFractionPermille` = (tick 在当天中的位置 + 时钟累计的未满一个 tick 的部分) / 每天 tick 数，单位为千分比。暂停时时钟不累计，所以进度冻结。它只读时钟，不改变任何 Core 状态。
- **阶段**（千分比）：
  - 0–199：在家；
  - 200–349：出门；
  - 350–699：在目的地；
  - 700–849：回家；
  - 850–999：在家。
  `ResidentView.Phase` 是纯函数。
- **路线**：`WorldView.Route(from, to)` 在 32×32 格子上用 4 邻接 Dijkstra 求路，代价为陆地 10、森林 14、丘陵 16、河道 400。有陆路时不会穿水。结果是确定性的，并做了缓存。没有使用 A* 或 navmesh 框架。U1 的 L 形道路也改用同一条路线，**因此 U1 的世界摘要从旧值变为 `50AF8C4EE5A7358F`**（只涉及道路的表现数据，Core 不变）。
- **站位**：住所和目的地附近的散开偏移用 `Rng.Roll` 加表现层专用域 `0x55325256` 计算。这个域不在 Core 的 `RngDomain` 中登记。
- **体型与比例**：1 单位 = 1 米。成人由胶囊躯干（高 1.25 米）加头部（直径 0.38 米）组成，总高约 1.75 米；儿童缩放到 0.65。相机高度超过 260 米时按比例放大，以便远景可见（LOD，最大 6 倍）。躯干颜色表示状态：教师头顶有金色球，学徒头顶有青色方块。

## 四、家户
居民的住所 = Core 家户住所格对应的房屋，测试逐日比对。家户编号显示在 HUD 中。

## 五、岗位
岗位、工作点、技能都与 Core 逐一比对。换岗后，工作点随 Core 更新（测试中观察到了换岗）。HUD 上的 "Work:" 是岗位工作点；"Going to:" 是当天的目的地，农民的目的地是自家农田。

## 六、点选
左键射线命中居民的躯干或头部后，HUD 显示：
- 编号、年龄（年龄段）、家户、岗位、岗位技能、资质（专长）；
- 状态说明、住所、工作点、当天目的地。

每帧都会刷新这些信息。居民死亡后显示"no longer alive"。

## 七、确定性
- Core 未改，没有新增模拟规则、参数或 Core RNG 域。
- 建立和刷新 `ResidentView` 不改变 StateHash。两个会话的居民摘要相同。
- 暂停时居民不动，StateHash 不变。
- 存档 → 运行 → 读档后，世界和居民都会重建，StateHash 与存档时相同（U0 检查项）。

## 八、测试
- **dotnet**（`tests/Colony.Tests/U2ResidentViewTests.cs`，5 项）：
  1. 种子 1–4 各运行 3 年，逐日检查：人数 = Core 在世人数，死者不显示；每 30 天全量比对年龄、家户、住所、岗位、工作点、技能、专长、状态依据和目的地。同时确认出现了出生、死亡和换岗。
  2. 读取居民不改变模拟，结果确定。
  3. 观察到的状态包括 Working、Idle、Child，以及教育相关状态。
  4. 当天进度在暂停时冻结，阶段边界正确。
  5. 路线连续，有陆路时不穿水。
- **Unity 实机自检，U2 部分**：
  | 检查 | 结果 |
  |---|---|
  | 居民数 = Core 在世人数 | PASS（23 = 23） |
  | 有岗位的居民在 Core 工作点 | PASS（当天进度 421 时 7/7） |
  | 暂停时居民不动 | PASS |
  | 点选居民 | PASS（Resident #8，Farming，household 2，与 Core 一致） |
  | 一年后出生死亡与 Core 同步 | PASS（23 → 24，出生 1，Core 在世 24） |
- **截图**（`unity/Logs/`）：
  - `u2-selftest-overview.png`：总览；
  - `u2-selftest-settlement.png`：聚落近景；
  - `u2-selftest-residents.png`：农民在农田；
  - `u2-selftest-selected.png`：选中居民。

## 九、已知缺口
- **Ore / Coal are not currently represented as Core resources.**（Core 的 13 种资源中没有矿石和煤。）
- 一天内的位置、路线和站位都只是表现，Core 中没有个人坐标，也没有通勤时间成本。
- 搬运和物流没有表现，因为 Core 是就近入库的抽象模型。
- 冬季大量 Idle 是 Core 的真实情况（没有农活）。Idle 也会去工作点，仅以颜色区分。
- 尚无可视化的 Core 功能：书籍、创新、需求细节、疾病。
- 小人是占位几何体，没有动画和美术。
- Unity 中的 resident digest 没有与 .NET 逐位对照；Unity 三次运行之间是一致的。

本阶段的数值（阶段边界、LOD、颜色等）为 Provisional / Not User Frozen。
