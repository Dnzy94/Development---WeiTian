# 《圩田》PROJECT_FACTS（仓库事实备份）

- 生成日期：2026-11-28。按 `D:\GameDev\Game Project Memory\PROJECT_FACTS_BOOTSTRAP.md` 生成。
- 仓库版本：**没有 Git**，没有修订号。状态以本文件生成时的工作目录为准：`D:\GameDev\colony-m1-s10`，U5.1 完成之后。
- **事实优先级**：代码 > 测试结果 > content 参数 > ADR > 进度 / 审计报告。冲突时以代码为准，并在本文件写明。
- 本文件只记录事实，没有修改任何游戏逻辑。

---

## 1. 仓库结构

| 路径 | 内容 |
|---|---|
| `Colony.slnx` | 解决方案（.NET）。`Directory.Build.props` 统一构建输出到 `artifacts/` |
| `src/Colony.Core/Colony.Core.csproj` | 确定性模拟 Core（整数运算，不依赖 Unity） |
| `src/Colony.IO/Colony.IO.csproj` | 参数与存档读写（JSON → typed Params，SaveFile） |
| `src/Colony.Runtime/Colony.Runtime.csproj` | 表现层读模型与玩家操作：`GameSession`、`SettlementView`、`ResidentView`、`WorldView`、`ManagementController`、`SimulationClock` |
| `src/Colony.Harness/Colony.Harness.csproj` | 命令行工具 `colony`：verify、审计、批量实验 |
| `tests/Colony.Tests/Colony.Tests.csproj` | xUnit 测试 |
| `tests/Fixtures/` | 冻结夹具（22 个 `*_v0` 目录） |
| `content/` | 游戏参数 JSON（30 个文件） |
| `unity/` | Unity 6 工程。脚本在 `unity/Assets/Scripts/{Runtime,Presentation,UI,Debug,Editor}`；`Packages/manifest.json` 以本地包形式引用 `src/` 下的 Core / IO / Runtime |
| `docs/adr/` | ADR-0001 至 ADR-0044 |
| `docs/U4_PROGRESS.md`、`docs/U5_PROGRESS.md` | 进度报告（U5.1 在 U5 文件第三部分） |
| `docs/audit/` | 审计与实验证据（CSV 与摘要） |
| `docs/design/` | 设计文档 |
| `tools/` | 参考脚本（`golden_ref.py`、`m1_ref.py`、`export_fixtures.py`、`verify_fixtures.py` 等）与 `u4_gui_test.ps1` 真实点击测试 |

## 2. 资源（权威定义：`src/Colony.Core/Agriculture/ResourceModel.cs`，`ResourceKind`）

**单位**：全部是千分整数（milli），1000 = 1 个单位。界面除以 1000 显示。

| ID | 名称 | 主要来源 | 主要消耗 |
|---:|---|---|---|
| 0 | Food | 收获 | 进食；腌制（配方 10）；腐败 |
| 1 | Seed | 收获（产量 × `seed_share_permille`） | 播种 |
| 2 | Fuel | 烧柴（配方 6） | 取暖；烧砖（配方 7）；腌制（配方 10） |
| 3 | Timber | 伐木（配方 0） | 烧柴（配方 6）；锯木（配方 4） |
| 4 | Fiber | 采纤维（配方 1） | 纺布（配方 5） |
| 5 | Lumber | 锯木（配方 4） | 制工具（配方 8） |
| 6 | Cloth | 纺布（配方 5） | 缝衣（配方 9） |
| 7 | Tools | 制工具（配方 8） | 远征的工具加成要求库存达标（`ExternalModel.Missions`） |
| 8 | Clothing | 缝衣（配方 9） | 未逐项核对 |
| 9 | Stone | 采石（配方 2） | 制工具（配方 8） |
| 10 | Clay | 挖黏土（配方 3） | 烧砖（配方 7） |
| 11 | Preserved | 腌制（配方 10） | 未逐项核对 |
| 12 | Brick | 烧砖（配方 7） | 未找到消耗方 |

- `Count = 9`（旧的基础资源数），`ExtendedCount = 13`。
- **确认不存在** wood、ore、coal：Core 里没有这些名字。木材是 `Timber`，木料是 `Lumber`。
- **初始库存**：
  - 开局预设（第 14 节）只给 food、seed、fuel、timber；
  - `legacy` 用 `content/agriculture.json` 的 `stock`（food 7500000、seed 800000、fuel 200000、timber 20000，其余为 0）。
- **仓储**：`content/storage.json` 有 5 个容器，各有可存资源掩码、容量和腐败系数。
  - 0、1 号仓：food、seed、preserved；
  - 2 号仓（容量 3000 单位）：fuel、timber、lumber、brick；
  - 3 号仓：timber、fiber、stone、clay、brick；
  - 4 号仓：fiber、cloth、tools、clothing。
- **交易**：外部商人的物品种类 `ExternalState.Kinds = 13`，覆盖全部 13 种资源。每个商人随机提供 3 种、想要 3 种。

## 3. 人口

| 项目 | 事实 | 来源 |
|---|---|---|
| 初始人数 | 预设决定：Easy 15 / Normal 25 / Hard 35；legacy 为 `population.json` 的 `count_min`–`count_max` 区间 20–30 | `content/start_presets.json`、`content/population.json` |
| 年龄 | Easy 12–50 岁；Normal / Hard 没有覆盖，用 `population.json` 的 0–60 岁 | 同上；`StartPresetFile`（`AgeMinYears` < 0 表示不覆盖） |
| 家户规模 | 2–6 人 | `population.json` 的 `household` |
| 初始技能 | 6 项技能，0–300 | `population.json` 的 `skills` |
| 健康 / 体力 | 600–1000 | `population.json` |
| 年龄段 | 儿童 ≤ 15 岁；老人 ≥ 55 岁 | `needs.json` 的 `bands` |
| 生物学性别（K1） | Female / Male，由（种子，居民 ID）键控确定（新随机域 `RngDomain.Kinship` = 20），覆盖全部人员位（含预留位）；只用于生育模拟（K3 起） | `KinshipModel`，DD-010 |
| 亲属关系（K1） | `KinshipModel`：生父母（有方向）、伴侣（每人最多一个有效）、监护（与生父母分开）；只追加、ID 不复用，死亡不删除；出生不写入父母（K3） | ADR-0050 |
| 初始家庭（K2.1） | 开局从全体居民出发建立伴侣与生父母，并**重组家户成员**（家户数、住宅、居民字段不变；每户 ≤ 开局住宅容量 6；伴侣同住，未成年人与父母同住）（`content/family.json`）。Normal 每种子均值：伴侣 6.7 对、亲子 25.1 条、有伴侣的家户 89%、单亲家户 3%、无父母未成年人 0、无任何亲属的居民 7%、未来分户候选 2.3 人 | DD-012、ADR-0052 |
| 出生（K3） | 只有同住、在世、育龄（16–45）、健康（≥ 400、未失能）的一对有效伴侣能生育；每对每天概率 `family.json` `reproduction.couple_chance_per_10k` = 11（取代冻结的 `lifecycle.json` 每户 8）× 困境削减；生育间隔 360 天按母亲；**家户人数不限制出生**（`household_max` 只用于收养与落户）；新生儿写入两条生父母、加入父母家户；伴侣死亡 / 离开时关系结束、历史保留 | DD-013、ADR-0053 |
| 动态家户（K4） | 家户数的唯一权威 = `PopulationModel.HouseholdCount`；`PopulationSystem.CreateHousehold()` 是唯一新建入口（ID 单调递增、永不复用、不重排、空家户不删除，上限 4096），按注册顺序让空间、需求、生命周期、记录、外部世界一起扩容（已有家户数据不变）；新家户为空、**没有住宅**（距离以聚落中心计，洪水 / 地块不计）、历史从 0 开始；`MoveMemberToHousehold` 带校验、不改亲属；**目前没有任何玩法会调用**（K5 分户才用），不建家户时与 K3 逐字节相同 | DD-014、ADR-0054 |
| 同住关系 | 从家户成员派生（`PopulationModel.Housemates`），**不代表亲属**。`RelationshipModel` 的类型 1 原名 Kin，真实语义是"开局同户的人"，已改名 `Housemate`（只用于消息传播，行为不变） | DD-010、ADR-0050 |
| 每日食物需求（千分） | 儿童 600、劳动者 1000、老人 800 | `needs.json` |

- 人口、家户、住所格子、田地归属由 `SettlementFactory` 加 `PopulationSystem` / `SpatialSystem` 生成，RNG 以种子为键。随机流的逐项细节没有在本文件复核（见第 21 节）。
- 资格、初始岗位、库存归属：库存是全聚落共有的，没有个人或家户所有权。初始岗位由 Workforce 第一天按目标分配。

## 4. 时间

| 项目 | 值 | 来源 |
|---|---|---|
| tick | 1 tick = 1/4 天（`TicksPerDay` = 4）。日系统在 `tick % 4 == 0` 时运行 | `content/sim.json` |
| 月 / 年 | 30 天一个月，12 个月一年 = 360 天 | `content/sim.json` |
| 季节 | 春 = 年内第 0–89 天，夏 90–179，秋 180–269，冬 270–359 | `Colony.Core.Kernel.Season`、`Calendar` |
| 预热年 | `climate.json` 的 `spinup_years` = 1；游戏日历从 `ClimateSystem.FirstGameYear` 开始 | `content/climate.json` |
| 速度 | Paused 0、×1 1、×2 2、×5 5、×10 10（每真实时间推进的倍率） | `src/Colony.Runtime/SimulationClock.cs`（`SimSpeeds.Multiplier`，写死） |
| ×1 节奏 | 一年约 840 真实秒，一天约 2.33 秒 | `content/pacing.json` 的 `EarlySecondsPerYear` |

- **差异**：`pacing.json` 里的 `SpeedMultipliers` = [0, 1, 2, 4, 8] 只被读入和校验，**时钟没有使用**；实际倍率是代码里的 0 / 1 / 2 / 5 / 10。
- `MidSecondsPerYear` / `LateSecondsPerYear` 是否被使用，没有复核。

## 5. 世界

| 项目 | 值 | 来源 |
|---|---|---|
| 网格 | 32 × 32 格，每格 50 米（约 1.6 × 1.6 千米） | `content/world.json` |
| 河流 | 宽 2 格，x 在 9–20 之间蜿蜒（`meander_momentum_permille` 650） | `world.json` 的 `terrain` |
| 地形分级 | 河道、泛滥平原、阶地、丘陵、森林带（`forest_band_cells` 4） | `world.json`、`TerrainClass` |
| 水深、洪水 | 由 `water.json` / `WaterSystem` 计算，单位毫米 | ADR-0009、ADR-0015 |
| 住所、仓库、工作点、农田的位置 | `SpatialSystem`；田地 32 块（`agriculture.json` 的 `fields.count`）。C0 起：建筑只放在合法格（非河道、非开局农田、非中心空地、不重叠），首选 = 中心 + 偏移，不合法时取最近的合法格 | ADR-0024、ADR-0046 |
| 道路 | 只是 Unity 占位世界的表现，Core 不生成 | U1（ADR-0039） |

## 6. 农业（`content/agriculture.json`，读取的是现行文件）

| 参数 | crop0 | crop1 |
|---|---:|---:|
| 播种窗口（年内日） | 60–110 | 100–160 |
| 生长日（只计气温 ≥ 最低生长温度的日子） | 150 | 100 |
| 最低生长温度（0.1°C） | 80 | 100 |
| 霜冻致死（0.1°C；只杀**生长中**的田） | −20 | −10 |
| 淹死水深（毫米） | 300 | 200 |
| 基础产量（千分） | 600000 | 300000 |
| 每块田种子（千分） | 20000 | 15000 |
| 留种比例（‰） | 100 | 100 |
| 地力消耗（‰；负数为恢复） | 250 | −150 |

- **公共参数**：
  - `drought_penalty_per_day` = **6**（U5 从 8 改为 6，Provisional，已读取现行文件确认）；
  - `flood_penalty_per_day` = 15；`late_penalty_per_day` = 20；
  - `max_ripe_wait_days` = 30（成熟后超过 30 天未收则损失）；
  - `repeat_penalty` = 200；`fert_floor` = 300；`dry_moisture` = 250；
  - `min_sow_rest` = 400；`idle_recovery_per_day` = 3；
  - 劳动：`actions_per_worker` = 2。收获或播种一块田各用 1 个劳动点；劳动点按全体农民汇总成一个聚落劳动池（C0 起，ADR-0045：田归聚落，不再按家户拆分；收获按成熟等待天数降序、田编号升序）。
- **产量公式**（`AgricultureModel.YieldOf`）：基础产量 × 肥力系数 × 休耕度 ×（1 − 干旱日 × 6‰）×（1 − 洪水日 × 15‰）×（1 − 成熟等待日 × 20‰）×（连作时 × 0.8）。各惩罚项封顶 1000‰。
- 成熟的田不会被霜冻杀死，只会因洪水或等待超过 30 天而损失。

## 7. 劳动力（Workforce）

- **岗位**：1 Farming、2 Forestry、3 Mining、4 Crafting、5 Textile、6 Cooking（`Job`）。
- **住宅**（C2.2A，ADR-0049）：开局每户一间住宅（住所格，容量 6）；建成的草棚 / 木屋 / 瓦屋容量 4 / 6 / 8（`content/construction.json`，calibration pending）；只有 Complete 的住宅计入。住宅、占用、超员全部从建造、住所、家户推导，不存档。家户数固定、没有亲属字段，所以没有分户。
- **施工岗位**（C2 起，ADR-0048）：`Job.Construction` = 7，在 6 个技能岗位之外（`Job.Count` 仍为 6，没有施工技能）。默认目标 4、优先级 3（`content/construction.json`）；有效目标 = min(目标, 工地需求)，没有工地时为 0。
- **目标人数**：0–64（`WorkforceParams.MaxQuota` = 64）。Core 数值优先级 1–100，数值小的先补缺。默认优先级（C1 起，ADR-0047）：农业 1、林业 2、炊事 3、采矿 4、手工 5、纺织 6。
- **界面四档优先级**：Critical / High / Normal / Low，映射为 10 / 20 / 30 / 40 + 岗位默认优先级（`ManagementController.TierValue`）。
- **分配规则**：
  - 每天第一个 tick 执行：释放不合格者 → 释放超额者 → 按优先级从**空闲**合格者中补缺；
  - 每天最多换 `max_moves_per_day` = 8 人；
  - 优先级只决定补缺次序，不从其他岗位抢人（ADR-0042）。
- **合格条件**：健康 ≥ 400、体力 ≥ 300、没有病（`workforce.json` 的 `fit`）。有照料负担的人会被留在家（`care`）。
- **命令生效**：命令进入 Core 待处理队列，下一次 `Step` 开头执行，也就是下一个模拟日。游戏暂停时只排队。
- **界面命令生命周期**：Pending / Applied / Rejected / Superseded（`ManagementController`）。每个 tick 最多 64 条待处理。
- **工作点暂停**：命令 **52** `SetWorksitePausedCommand`（已读代码确认）。暂停时目标保留、有效配额为 0、不开工。

## 8. 生产（`content/workshop.json`，11 个配方）

| # | 配方 | 岗位 | 人数 | 天数 | 输入 | 输出 | 自动补货目标 |
|---:|---|---|---:|---:|---|---|---:|
| 0 | GatherTimber | Forestry | 1 | 1 | — | Timber 5 | 60 |
| 1 | GatherFiber | Textile | 2 | 1 | — | Fiber 10 | 40 |
| 2 | QuarryStone | Mining | 2 | 2 | — | Stone 8 | 20 |
| 3 | DigClay | Mining | 2 | 1 | — | Clay 8 | 20 |
| 4 | SawLumber | Crafting | 1 | 1 | Timber 4 | Lumber 2 | 20 |
| 5 | SpinCloth | Textile | 1 | 2 | Fiber 4 | Cloth 3 | 15 |
| 6 | BurnFuel | Forestry | 1 | 1 | Timber 3 | Fuel 4 | 400 |
| 7 | FireBrick | Crafting | 1 | 2 | Clay 4 + Fuel 1 | Brick 3 | 0（不自动） |
| 8 | MakeTool | Crafting | 1 | 3 | Lumber 2 + Stone 1 | Tools 1 | 5 |
| 9 | SewClothing | Textile | 1 | 2 | Cloth 3 | Clothing 1 | 10 |
| 10 | PreserveFood | Cooking | 2 | 1 | Food 12 + Fuel 0.5 | Preserved 12 | 0（不自动） |

- **队列**：上限 16 张；每张单最多 50 批；等待（不开工）超过 30 天自动取消（`order_timeout_days`）。
- 同一配方只自动排一张单（`IsQueued`）。工坊按队列顺序每天分配工人。
- **状态**：Idle / Working / WaitingInputs / WaitingWorkers / WaitingSpace / Paused。
- **技能**：接入后，按技能工作速度（ADR-0032）和创新加成（ADR-0037）累计进度（千分之一天）。
- **玩家下单**：命令 33 `WorkshopOrderCommand`。U5.1 起界面只开放烧柴（`ManagementController.OrderFuel`，每次 30 批）。
- **已知现象**：默认开局下，采纤维、采石、挖黏土每单要 2 人，而对应目标为 1，所以永远等工人；它们的下游也一直等原料。这些单每 31 天超时取消一次（`docs/U5_PROGRESS.md` AK 节）。

## 9. 生存与人口

- **死因类别**（`Colony.Core.Lifecycle.Cause`）：0 Age、1 Disease、2 Malnutrition、3 Cold、4 Injury、5 Flood。
  - `Cold` = 呼吸道疾病致死（`LifecycleModel.CauseOfDisease`）。
  - 呼吸道风险 = 基础风险 + 有效寒冷 × 系数。有效寒冷 = 寒冷 ×（1 − 取暖满足度 × 0.8）（`health.json` 的 `fuel_protection_permille` = 800）。所以取暖充足时也会发生。
  - 界面显示为 "respiratory illness"（U5.1）。
- **取暖需求**：每人每天 =（10.0°C − 气温）× 2 千分 / 0.1°C，封顶 400 千分（`needs.json` 的 `warmth`）。取暖满足度是全聚落统一的，只保存最近一天。
- 出生、衰老、饥饿的具体公式见 ADR-0026、ADR-0030 与 `content/lifecycle.json`、`health.json`、`calibration.json`，本文件没有逐项复核。

## 10. 技能与知识（只记录接入状态与参数文件；公式见对应 ADR，本文件没有逐项复核）

| 系统 | 参数文件 | ADR | 默认开局下的实测（Normal，不操作） |
|---|---|---|---|
| Talent | `talent.json` | 0031 | — |
| Skill Efficiency | `skill_efficiency.json` | 0032 | — |
| Specialization / Retention | `skill_retention.json` | 0033 | 资格获得 0（3 个种子 × 10 年） |
| Apprenticeship | `apprenticeship.json` | 0034 | U5：师傅真干活的日子仅约 3.6% |
| Formal Education | `formal_education.json`（seats 12、教师技能门槛 250） | 0035 | 毕业 0（3 个种子 × 10 年） |
| Books | `books.json`（作者技能 ≥ 600、16 岁以上） | 0036 | 书 0（3 个种子 × 10 年；100 个种子 × 5 年也是 0） |
| Innovation | `innovation.json` | 0037 | 100 个种子 × 5 年共 7 次 |

## 11. 存档

- **Core 存档**（`Colony.IO.SaveFile`）：
  - 魔数 `0x31565341`，`FormatVersion` = 1，包含种子；
  - 各系统自行序列化，参数指纹不一致时拒绝读档；
  - 不做版本迁移（Phase 1A）。
- **Runtime 信封**（`GameSession.Save`）：`WTSP` 魔数 + 信封版本 1 + 预设名，后面接 Core 存档。legacy / 旧存档没有信封，按原格式读。
- 存档内容包括：待处理命令、工坊订单、工作点暂停位、岗位目标、优先级、人口、库存，以及技能、书、创新等知识状态（各系统 Serialize）。
- 存档与 StateHash 的确定性由 `SaveReplayTests`、`IntegrationPersistenceTests` 等测试覆盖。

## 12. 开局预设（`content/start_presets.json`，代码：`StartPresetFile`、`SettlementFactory`）

| 预设 | 人数 | 年龄 | Food | Seed | Fuel | Timber | Farming / Forestry / Mining / Crafting / Textile / Cooking |
|---|---:|---|---:|---:|---:|---:|---|
| easy | 15 | 12–50 | 8000 | 1500 | 150 | 20 | 2 / 2 / 2 / 1 / 2 / 0（C2.1，DD-007；C1 为 3 / …） |
| normal（默认） | 25 | 0–60（默认） | 7500 | 800 | 200 | 20 | 3 / 3 / 2 / 2 / 2 / 0（C2.1，DD-007；C1 为 4 / …） |
| hard | 35 | 0–60（默认） | 9500 | 800 | 280 | 20 | 7 / 3 / 2 / 2 / 2 / 0（C2.1，DD-007；C1 为 8 / …） |

- 与引导文件给出的基线**一致**（"Workshop" 对应 `crafting`）。
- `legacy` 预设 = 引入预设之前的游戏（`workforce.json` 的默认目标为 6 / 3 / 2 / 2 / 2 / 1）。

## 13. 命令（`public const int Id`，全部进入 Core 待处理队列、存档和回放日志）

| ID | 命令 | ID | 命令 |
|---:|---|---:|---|
| 20 | RelationshipChangeCommand | 40 | SuspendNormCommand |
| 30 | ProductionOrderCommand | 41 | RejectNormCommand |
| 31 | SetQuotaCommand | 42 | InvestigateNormCommand |
| 32 | SetPriorityCommand | 43 | InspectSiteCommand |
| 33 | WorkshopOrderCommand | 44 | LaunchExpeditionCommand |
| 34 | SetEducationPolicyCommand | 45 | CancelExpeditionCommand |
| 35 | InvestigateEventCommand | 46 | DecideVisitorCommand |
| 36 | InspectConsequencesCommand | 47 | BuyCommand |
| 37 | InspectCauseCommand | 48 | SellCommand |
| 38 | AcceptNormCommand | 49 | TradeDecisionCommand |
| 39 | ReviseNormCommand | 50 | SetPolicyCommand（迁出政策） |
| 52 | SetWorksitePausedCommand | 51 | PlantTrialCommand |
| 60 | PlaceBuildingCommand（C2） | 61 | PlaceRoadCommand（C2） |
| 62 | SetSitePausedCommand（C2） | 63 | CancelSiteCommand（C2） |
| 9001 | ProbeAddCommand（诊断） | | |

- 界面已开放的命令：31、32、33（只开放烧柴）、34（教育优先级同步）、52；C2 起建造面板开放 60–63 与施工岗位的 31。其余命令 Core 已有，界面没有接入。
- 参数校验在各系统的 `TryHandle` / 模型方法里；非法命令计入各系统的 `Rejected` 计数。回放由 `ReplayRunner` 按命令日志重放。

## 14. Unity

- 版本 **6000.6.11f1**（`unity/ProjectSettings/ProjectVersion.txt`），Windows Standalone（Mono）。
- **启动与桥接**：`WeitianBootstrap` → `RuntimeHost`（持有 `GameSession`）→ `PlayerHud`（IMGUI）。另有 `WorldRenderer`、`ResidentRenderer`、`SelectionController`、`TopDownCamera`。
- **热键**：
  - Space 暂停 / 恢复；0 / 1 / 2 / 5 / 4 设速度；
  - F3 调试层；F5 存档、F9 读档（内存中一份）；
  - Esc 取消选择、关闭抽屉；WASD / 方向键平移，滚轮缩放。
- **界面**：
  - 顶栏：日期、人口、food / fuel / timber、Resources / Work / Population 按钮、速度按钮；
  - 左侧抽屉：Resources、Population、Work（WORKFORCE + WORKSITES）；
  - 右侧选中面板：工作点有 Pause / Resume；伐木营地有 Order fuel；
  - 右下角 New Settlement 预设选择。
- **自检**：
  - `RuntimeSelfTest`（`-weitianSelfTest`）64 项，覆盖 U0–U5.1；
  - Editor Play Mode：`WeitianEditorTools.PlayModeSelfTest`；
  - 真实点击：`tools/u4_gui_test.ps1` 20 项（`-weitianGuiTest`，`GuiTestBridge`）。
- 构建：`WeitianEditorTools.BuildWindows` 输出 `unity/Builds/Windows/Weitian.exe`，需要有效的 Unity 登录。

## 15. 测试清单（`dotnet test tests\Colony.Tests`，2026-11-28 实测）

- **总数：1215/1215 PASS**（旧基线 1199；U5.1 新增 16）。`colony verify`：PASS（18 项）。
- **指令 010 之后：1257/1257**（新增 13：`I010DisplayNameTests` 5、`I010FoodFlowTests` 4、`I010UiTextTests` 4）。新增只读 Player 视图 `ResourceFlowPlayerView`（ADR-0044 第七节）；居民显示名（ADR-0044 第六节）；字符串表 `UiText`。
- **指令 009 之后：1244/1244**（新增 `U6EducationPolicyTests` 6 个）。界面开放命令 34（只调教育优先级）。
- **2026-11-28 指令 007（U6-B 第一批）之后：1238/1238**（新增 23：`U6PlayerViewTests` 6、`U6ReadModelTests` 10、`U6DisplayFixTests` 7）。新增只读 Player 视图 `ObservableFactsPlayerView`（ADR-0044）。界面新开放的命令：35（经编号可用）、37（调查死因）、46（只开放拒绝 / 搁置 / 临时收留）。
- 按测试类分组（节选）：

  | 方面 | 测试类（项数） |
  |---|---|
  | 确定性 / 存档 / 回放 | SaveReplayTests 13、IntegrationPersistenceTests 15、SimulationTests 12、RngTests 6、SerializerTests 5、S10HouseholdSaveLoadTests 6 |
  | 劳动力 | WorkforceModelTests 25、SpatialWorkforceTests 13、U4ManagementTests 20、U4IntegrationTests 11 |
  | 农业 | AgricultureModelTests 32、AgricultureSystemTests 28、AgricultureParamTests 7 |
  | 人口 / 生命周期 | PopulationSystemTests 22、PopulationModelTests 16、LifecycleModelTests 26、LifecycleSystemTests 14 |
  | 教育 / 学徒 / 书 / 创新 | EducationModelTests 29、EducationSystemTests 14、S11ApprenticeshipTests 14、S11FormalEducationTests 12、S11BooksTests 11、S11InnovationTests 11 |
  | 预设 / U5 | U5StartPresetTests 9、U5AlphaAuditTests 7、U51FuelOrderTests 16 |

- Unity：Standalone 自检 64/64；真实点击 1280×720 与 1920×1080 各 20/20。Editor Play Mode 在最终代码上未验证（Unity 登录令牌问题）。

## 16. ADR 清单（44 个）

| 编号 | 标题（简） | 主要系统 |
|---|---|---|
| 0001–0008 | 目标框架、语言版本、确定性、存档格式、节奏与日历、视图、世界数据、日历映射 | 基础 |
| 0009–0017 | 洪水定义、预报规格、土地规则、夹具策略、S2a–S2e 地形 / 气候 / 水 / 土地 | 世界 |
| 0018–0021 | 人口、家户需求、健康疾病、关系 / 事件 / 记忆 / 编年史 | 人口 / 记录 |
| 0022–0024 | 农业生产、资源经济 / 仓储 / 劳动力 / 工坊、空间化 | 经济 |
| 0025 | S6 教育、学徒、技能成长 | 教育 |
| 0026–0028 | 生命周期与后果、规范与调查、外部世界 | 社会 |
| 0029–0030 | S10 场景骨架、生存校准 v1 | 校准 |
| 0031–0037 | S11 人才、技能效率、专业资格 / 保持、师徒、正式教育、书、创新 | 知识 |
| 0038–0042 | U0 Runtime、U1 世界、U2 居民、U3 HUD、U4 管理 | Unity |
| 0043 | U5.1 燃料订单、冬前提示、等木材警告、死因文字 | U5.1 |
| 0044 | 玩家可观察事实与表现层的 Oracle 读取（Accepted 2026-11-28） | U6 / Player 层 |
| 0045–0046 | C0：聚落所有的农田与全聚落农业劳动、确定性的合法开局选址 | 农业 / 空间 |
| 0047 | C1：开局经济校准 | 校准 |
| 0048 | C2：建造系统（建造格、合法性、道路与桥、施工状态机、施工岗位） | 建造 |
| 0049 | C2.2A：住宅容量、住宅登记、家户占用与超员（分户被人口模型阻塞） | 建造 / 人口 |
| 0050 | K1：居民性别与亲属关系数据模型（与家户分开；不改变模拟） | 人口 |
| 0051 | K2：初始家庭生成（现有家户内部；已被 ADR-0052 取代） | 人口 |
| 0052 | K2.1：开局家户重组（全体居民 → 家庭 → 固定数量家户） | 人口 |
| 0053 | K3：伴侣生育、出生写入生父母、伴侣死亡结束关系 | 人口 / 生命周期 |
| 0054 | K4：动态家户（统一家户数权威、CreateHousehold 编排扩容、成员移动接口） | 人口 / 全部按家户索引的系统 |

- U5 本身没有单独的 ADR，记录在 `docs/U5_PROGRESS.md`。

## 17. 进度清单

| 阶段 | 状态 | 依据 |
|---|---|---|
| U0 | Complete | ADR-0038 |
| U1 | Complete | ADR-0039 |
| U2 | Complete | ADR-0040 |
| U3 | Complete | ADR-0041 |
| U4 | Complete | ADR-0042、`docs/U4_PROGRESS.md` |
| U5 | Complete | `docs/U5_PROGRESS.md` 第一、二部分 |
| U5.1 | 实现与验收完成，公平性结论待 PM | `docs/U5_PROGRESS.md` 第三部分、ADR-0043 |
| U6 | 方案 B 第一批已实现（事件流、家户小传、来访者面板，Accept 隐藏） | `docs/U6_PROGRESS.md` |

## 18. 当前已知问题

| 问题 | 分类 | 严重度 | 证据 | 状态 |
|---|---|---|---|---|
| Hard 冬季燃料缺口（不操作 69/100） | Calibration / Game Design | 中 | `u5-1-fuel-fairness-100x5` | 已开放燃料订单，只按警告降到 14；待 PM |
| Hard 秋季提示 93% 的年份出现 | UX | 低 | 同上 A4 | 待 PM |
| 开局目标小于配方所需人数，订单循环超时 | Calibration / UX | 低 | U5_PROGRESS AK 节 | 未改 |
| 2 号仓燃料、木料、砖共用 | Model Limitation | 低 | U5_PROGRESS AL 节 | 未改 |
| 界面读取 Oracle 视图（死因等） | Game Design | 中 | `SettlementView` 读取 `LifecycleOracleView` | 待 PM |
| 默认开局 10 年内没有毕业、资格和书 | Pacing / Calibration | 中 | 阶段 4 评估 | 原因没有查 |
| 春耕停工导致晚播冻死与种子耗尽 | Model Limitation | 中 | U5 F 节 | 未改 |
| `pacing.json` 的 `SpeedMultipliers` 未被使用 | UX（参数与代码不一致） | 低 | 第 4 节 | 未改 |
| 新游戏固定种子 12345 | Game Design | 低 | U5 T 节 | 未改 |
| 人员表可增长、家户形成 | Future Scalability | 高（1500 人规模前必须解决） | `docs/audit/2026-11-27-scale-locality-education-audit.md` | 未开始 |
| C2 建成建筑的功能：住宅容量已接入（C2.2A，`PARTIAL`）；**住宅建成后不形成新家户、没有人口迁移、没有家庭入住**（人口模型没有配偶 / 父母 / 子女字段、家户数固定，DD-009）；仓库不增加储存容量；生产建筑没有接入生产系统；学堂没有接入教育系统 | Game Design / 系统缺口 | 高 | ADR-0048 第 9 节、ADR-0049 | 住宅容量 `PARTIAL`；分户与入住、其余功能 `PLANNED` |
| C2 道路没有物流收益：道路在 Core 里存在，但通勤、搬运、入库出库仍用 `GridMetric` 直线（曼哈顿）距离；道路距离、通行成本、物流路径待接入（R-b） | Model Limitation | 中 | ADR-0048 第 4 节 | `PLANNED`（不在 C2 / C2.1 范围，未重写寻路） |
| C2 道路施工粒度：每个道路格是一个独立工地（每格 1 名施工者），长路会产生很多小工地、占满工地列表 | UX / 系统限制 | 中 | ADR-0048 第 9 节 | `PLANNED`：以后评估把连续道路作为一个逻辑施工订单 |
| C2.1 游戏中期施工者：所有岗位补满后，部分种子没有空闲的人可以施工（第 360 天放工地，Normal 15% 的种子 60 天内没有施工者） | Calibration / Game Design | 中 | DD-007、ADR-0048 第 10 节 | 待 PM |

## 19. UNKNOWN / NEEDS DESIGN DECISION

- 人口生成的 RNG 流与键的逐项细节；初始资格的生成规则（本次没有复核）。
- 出生、衰老、饥饿、疾病的完整公式（只记录了呼吸道与取暖部分）。
- `Clothing`、`Preserved`、`Brick` 的实际消耗方（本次没有找到 Brick 的消耗方；Preserved 是否比 Food 腐败得慢，没有复核）。
- `MidSecondsPerYear` / `LateSecondsPerYear` 是否被使用。
- 默认开局 10 年内毕业为 0 的原因：教育政策、教师门槛，还是年龄？
- 设计决策：
  - `winter_fuel_per_person` = 13 与 `FuelOrderBatches` = 30（Provisional）；
  - 是否改为只读 Player 层；
  - Hard 公平性的最终判定。

## Verified On

2026-11-28（本地时间），工作目录 `D:\GameDev\colony-m1-s10`。

## Verification

- `dotnet test tests\Colony.Tests` → 1215/1215 PASS；`dotnet test --list-tests` → 1215 项。
- `dotnet run --project src\Colony.Harness -- verify` → RESULT: PASS（18 项）。
- 读取 `content/*.json`、`ResourceModel.cs`、`WorkshopParams.cs`、`WorkforceParams.cs`、`SimulationClock.cs`、`SaveFile.cs`、`GameSession.cs`、各系统的命令定义。
- 诊断：
  - 100 个种子 × 5 年的初霜日；
  - 商人来访与卖粮；
  - 3 个种子 × 10 年的毕业、书、创新计数。

## Notes

- 第 9、10 节的公式只记录了与 U5.1 相关的部分，其余以 ADR 为准，没有逐项对照代码。
- 第 3 节的 RNG 细节没有复核。
- 本文件不改变任何游戏逻辑；生成过程中没有修改 Core、Runtime、Unity、参数或测试。
