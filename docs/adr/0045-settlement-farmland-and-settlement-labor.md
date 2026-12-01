# ADR-0045：聚落所有的农田与全聚落农业劳动

状态：已实现（C0，2026-12-01）。依据：PM 决策 DD-001（`docs/design/DESIGN_DECISIONS.md`）。
取代：ADR-0022（S4 农业）"已知限制 3：田按家户轮流分配（`i % households + 1`）"，以及同一 ADR 存档一节"归属必须等于确定性构造值"中的家户归属部分。

## 决定
1. **所有权**：开局 32 块田与以后新开垦的田都归聚落（Settlement）所有，不使用私人家庭土地所有权。`AgricultureModel.SettlementId = 0`（现在只有一个聚落）；`OwnerOf(field)` 恒为 `SettlementId`。
2. **田的位置、数量、农业周期不变**：选田仍是 `AgricultureModel.SelectFields`（非河道的泛滥平原与阶地，按初始肥力从高到低、格号从小到大，取 `fields.count` 块）。播种窗口、生长、成熟、损失、产量公式都不变。
3. **劳动池**：每个聚落每天一个统一的劳动池（`LaborPools` = 聚落数 = 1），不再按家户拆分。
   - 有劳动力系统时：`WorkforceModel.FarmLabor` 把全体农民的劳动点（每人 `actions_per_worker`，乘技能效率与创新加成，加学徒工作量）汇成一个池返回（长度 1）。
   - 夹具链路（没有劳动力系统）：全体家户的可劳动工人 × `actions_per_worker` 汇成一个池。
4. **处理顺序（确定性）**：先收获、再播种。
   - 收获：成熟田按"成熟等待天数降序，田编号升序"处理（等得最久的先收，减少超期损失）；
   - 播种：空闲田按田编号升序；
   - 劳动点用完即止（多聚落时各池独立）。
5. **洪水**：田被淹是聚落层面的损失，照常计入 `FloodLand` 后果（受损格数、被淹田数）；**不再**给"田主家户"记受灾、困境与 `FloodHits`。家户受灾只来自自家住所被淹。
6. **存档**：格式不变（每块田仍写"格、归属"两个整数），归属的值改为 `SettlementId`。读档校验"归属 = 构造值"保留，因此旧存档（归属为家户编号）会被明确拒绝（"田的位置或归属与确定性规则不一致"），符合 C0 接受旧 StateHash 不保持、建立新基线的决定。

## 不受影响（核对过）
- 家户的吃饭与取暖：以住所为来源、取用全聚落共有的库存（ADR-0024），与田的归属无关。
- 出生、家户人数上限、家户困境中洪水以外的来源、家户小传：不读取田的归属。
- 100 个种子 × 5 年（`colony batch --seeds 1-100 --years 5`，C0 前后对比）：期末人口、出生、死亡、灭绝、呼吸道死亡、饥饿死亡的均值与中位数全部相同（个别种子相差 1 人）；产粮均值 +0.03%；燃料短缺日均值 9.6 → 10.4（3 个种子不同）；教学日均值 602 → 619。

## Runtime / 显示层
- 农田标签：`WorldView.FieldLabel(f)` = "Farm field N (settlement)"；选中说明为 "Owner: settlement"。
- 农民的日常显示路线：不再只去"自家的田"，而是在离自家住所最近的 4 块田里按人员编号轮流挑一块（确定性，只影响显示）。

## 测试
- 改写：`AgricultureModelTests`（所有权与单一劳动池、构造与参数校验）、`AgricultureSystemTests`（选田归属；收获算术测试把劳力压到每人每天 1 点，因为聚落劳动池下田在成熟当天就会被收掉）、`WorkforceModelTests`（`FarmLabor` 返回长度 1）、`LifecycleModelTests` 与 `NormTestSupport`（洪水受灾家户改为"住所被淹"：测试台经公开读档路径把家户 1 的住所放在积水格）、`U2ResidentViewTests`、`U3SettlementViewTests`。
- 新增：`Harvest_TakesTheLongestWaitingRipeFieldFirst_ThenFieldId`；`C0SpatialFarmlandTests.Farming_StillSowsAndHarvests_WithTheSettlementPool`（6 个种子）。

## StateHash（新基线）
见 ADR-0046 的表格（两项改动在同一次提交中实施，共用一组新基线）。

## 已知限制
- 现在只有一个聚落，所以劳动池长度为 1；多聚落时每个聚落一个池，农田的 `SettlementId` 区分所属聚落（多地图兼容，Construction V1.1 第 18 节）。
- 规范（S8）与家户困境中"洪水受灾家户"的数量会因此减少（只有住所被淹才算）；这是 DD-001 的直接后果，不是 Bug。
