# ADR-0054：K4 动态家户

状态：已实现（K4，2026-12-02）。依据：PM TASK — K4；设计决策 DD-014；审查 `docs/design/C2_2B_HOUSEHOLD_KINSHIP_REVIEW.md` 第 2、4、8 节。

## 1. 问题
K3 及以前，家户数在开局时一次确定；各系统在构造时按当时的家户数分配数组，并把它写进存档校验（"家户数必须与构造时相同"）。运行中无法新建家户，K5 的分户无从实现。

## 2. 18 个按家户索引的系统（源码重新核对）
"派生" = 每天或每次读取时从人口重算；"历史" = 只能累积、不能重算的状态。

| # | 系统 | 家户数据 | 属于家户 | 派生 | 新家户需初始化 | 历史 | 需迁移 | 存档 | StateHash | K4 改动 |
|---|---|---|---|---|---|---|---|---|---|---|
| 1 | 人口 `PopulationModel` | 家户数、下一个 ID、成员索引、每人家户 | 是（权威） | 成员索引派生 | 分配 ID、空成员表 | 否 | 成员移动 | 是 | 是 | `AddHousehold`；家户数上限 4096（不再受人员位限制）；新建家户可为空 |
| 2 | 空间 `SpatialModel` | 住所格 | 是 | 否 | 住所 = 无（-1） | 否 | 否 | 是 | 是 | 扩容；`HasHome` / `LocationCell` / `CenterCell`；读档家户数以人口为准 |
| 3 | 需求 `NeedsModel` | 7 个数组（儿童、劳力、老人、负担、粮、水、燃料） | 是 | 是（但存档并校验） | 0 | 否 | 移动后立即重算 | 是 | 是 | 扩容；`OnMemberMoved` → `Resync` |
| 4 | 生命周期 `LifecycleModel` | 困境、上次出生日、出生数、丧亲、最近事件、洪水次数 | 是 | 否 | 全部 0 | 是 | 不搬（留原家户） | 是 | 是 | 扩容；读档家户数以人口为准；洪水跳过没有住宅的家户（原有防护） |
| 5 | 规范 `NormModel` | 家户规范的持有者 ID 上限；地块证据 | 是（持有者） | 上限派生 | 无 | 规范历史 | 不搬 | 是 | 是 | 上限 = 人口家户数；地块证据只算有住宅的家户 |
| 6 | 事件日志 `EventLog` | 事件地点 = 家户 ID 的上限 | 否 | 上限 | 放宽上限 | 是（事件） | 否 | 是 | 是 | `SetHouseholdLimit` |
| 7 | 家户故事 `HouseholdStories` | 每户 ≤ StoryCap 条 | 是 | 否 | 空 | 是 | 不搬 | 是 | 是 | 扩容；读档以人口家户数分配 |
| 8 | 记忆 `MemoryModel` | 记忆地点 = 家户 ID 的上限 | 否（属于人） | 上限 | 无 | 是 | 跟人走 | 是 | 是 | 校验上限改为人口家户数 |
| 9 | 关系 `RelationshipModel` | 开局按家户生成的熟人 / 亲属 | 否（按人） | 否 | 无 | 是 | 不改 | 是 | 是 | 无 |
| 10 | 外部世界 `ExternalState` | Pref、ScarceBuys、StorageProposed、LastLeave；家户 ID 上限 | 是 | 否 | Pref = -1、LastLeave = -1、其余 0（= 开局初值） | 是 | 不搬 | 是 | 是 | `AddHousehold`；上限 = 人口家户数；选址时跳过没有住宅的家户 |
| 11 | 农业进食 `AgricultureSystem` | 每日按家户组装需求与位置 | — | 是 | 无 | 否 | 否 | 否 | — | 位置用 `LocationCell` |
| 12 | 工坊燃料 `WorkshopSystem` | 同上 | — | 是 | 无 | 否 | 否 | 否 | — | 位置用 `LocationCell` |
| 13 | 劳动力 `WorkforceModel` | 照料预留；住所到工作点距离 | — | 是 | 无 | 否 | 否 | 否 | — | 距离用 `LocationCell` |
| 14 | 健康 `HealthModel` | 家户病人、失能（从成员算） | — | 是 | 无 | 否 | 否 | 否 | — | 无 |
| 15 | 住宅 `HousingModel` | 开局住宅、占用、超员 | — | 是 | 无 | 否 | 否 | 否 | — | 开局住宅只属于开局家户；新增 `UnhousedResidents` |
| 16 | 建造 `ConstructionModel` | 住所格不可建 | — | 是 | 无 | 否 | 否 | 否 | — | 无（-1 不会命中任何格） |
| 17 | 教育 / 书 / 专精 / 天赋 / 创新 | 未出生判断；住所到工作点距离 | — | 是 | 无 | 否 | 否 | 否 | — | 距离用 `LocationCell` |
| 18 | 观察与诊断（`ObservableFactsPlayerView`、`DemographicProbe`、`OutcomeObserver`、界面视图） | 家户数、每户人数；诊断数组 | — | 是 | 诊断数组按需增长 | 否 | 否 | 否 | — | 探针按需扩容；界面对没有住宅的家户防护 |

## 3. 新建家户 API（DD-014）
- `PopulationSystem.CreateHousehold()`：唯一入口。`PopulationModel.AddHousehold()` 分配 ID，然后按注册顺序调用每个 `IHouseholdState.OnHouseholdCreated(id)`。
- 注册（`internal`，只有 Core 内部可用）：空间、需求、记录、生命周期、外部世界在各自系统的 Attach 中调用 `PopulationSystem.RegisterHouseholdState(model)`；注册顺序 = 系统顺序，因此确定。规范、劳动力等只需要上限的模型直接读人口家户数，不需要注册。
- 每个实现都检查"新 ID = 自己的家户数 + 1"，不连续就抛异常（防止某个系统漏扩容）。
- 新家户：没有成员、没有住宅、历史为 0；没有玩家命令、没有界面能调用；不移动任何人、不改亲属、不分配住宅。
- `PopulationSystem.MoveMemberToHousehold(person, household)` → `HouseholdMoveResult`（Ok / InvalidPerson / NotAlive / InvalidHousehold / SameHousehold）。只改"人 → 家户"，通知 `OnMemberMoved`（需求立即重算，其余系统的历史不搬）。

## 4. ID 分配
- 新 ID = `NextHouseholdId` = 家户数 + 1；单调递增，永不复用，不压缩重排；家户为空时不删除。
- 开局家户 = 1 … `InitialHouseholdCount`（由种子与参数决定，不存档；读档时要求家户数 ≥ 它）。
- 上限 `PopulationModel.MaxHouseholds` = 4096（存档校验的硬上限）。

## 5. 扩容
- 按需逐个增长（每次 +1），不预留空位，所以不建家户时的内存、存档与 K3 完全一样。
- 增长 = 复制已有数据 + 末尾填初值；已有家户的数据逐项不变（测试 `Expansion_KeepsEveryExistingHouseholdsData_Unchanged`，在已有 400 天历史后一次新建 50 户）。
- 没有住宅的家户：`SpatialModel.HomeCell` 返回 `NoHome`（-1）；距离类计算（取粮、燃料、上工、学习、邻居）用 `LocationCell` = 聚落中心；洪水、地块损伤、选址阻挡、界面"房子"跳过它。开局家户的 `LocationCell` 等于 `HomeCell`。

## 6. 存读档
- 不增加任何字段。人口先读档（系统顺序），之后各系统按读出的人口家户数分配和校验数组（取代"等于构造时家户数"的校验）。
- 空家户、没有住宅（-1）的家户、家户数多于人员位都能存读档；读入一个家户更少的存档会把各系统缩回存档的状态。
- 不建家户时，读档再存档的字节完全相同（测试 `SaveBytes_WithoutNewHouseholds_DoNotDependOnK4`）。

## 7. 回归（100 种子 × 5 年，不操作）
**A：K3 → K4，不建家户**（K3 源码 `65aa5ee` 与 K4 源码各跑一遍，比较第 1 年与第 5 年末的 StateHash）：

| | Easy | Normal | Hard |
|---|---|---|---|
| StateHash 相同的种子（第 1 年 / 第 5 年） | 100 / 100 | 100 / 100 | 100 / 100 |
| 期末人口 / 出生 / 死亡 | 16.78 / 3.98 / 2.20（相同） | 24.83 / 4.05 / 4.22（相同） | 33.29 / 5.57 / 7.26（相同） |

**B：合成测试，第 0 天新建 N 个空家户后运行 5 年**（与 A 的 K4 结果比较）：

| N | 不变式（成员不重复不丢失、ID 连续） | 期末人口、出生、死亡、收养、最高技能与 N = 0 相同的种子（Easy / Normal / Hard） | 期末空家户 | 单局耗时（ms，Hard） |
|---:|---|---|---:|---:|
| 0 | 全部通过 | — | 基线 0.0 / 0.1 / 0.2 | 56 |
| 1 | 300 / 300 | 100 / 100 / 100 | N + 基线 | 73 |
| 10 | 300 / 300 | 100 / 100 / 100 | N + 基线 | 74 |
| 50 | 300 / 300 | 100 / 100 / 100 | N + 基线 | 78 |
| 100 | 300 / 300 | 100 / 100 / 100 | N + 基线 | 82 |

- StateHash 与 N = 0 不同（家户数、各系统的数组是状态的一部分），这是预期的。
- 新建的空家户在 5 年里一直是空的：出生只发生在伴侣所在的家户；孤儿收养与外来者落户只选"有在世成员"的家户。
- 居民层面的结果与不建家户时完全相同；扩容的耗时随家户数线性增长，100 户时 Hard 每局约多 26 ms（5 年）。

## 8. StateHash
不建家户时模拟没有任何变化（A 组 300 局逐局相同），所以基线与 K3 相同：

| 项（Unity Standalone 自测，种子 12345，Normal） | K3 | K4 |
|---|---|---|
| World digest | `4DF95BCA41DC08CF` | `4DF95BCA41DC08CF` |
| Resident digest（tick 1537） | `12D59524026B7F9E` | `12D59524026B7F9E` |
| Save / Load（tick 96） | `01FFA6D2926E3353` | `01FFA6D2926E3353` |
| UI vs direct stepping | `B7E12276D80433EE`（tick 1560） | `BF158117EBFCC3FB`（tick 1561；检查点随实时帧推进，两边都与直接推进一致） |
| U4 save round-trip | `02034CC24742090A` | `02034CC24742090A` |
| C2 建造场景（tick 40） | `8C87DD9429FD59A0` | `8C87DD9429FD59A0` |

新建家户后 StateHash 会变化（家户数进入人口、空间、需求、生命周期、记录、外部世界的存档）；同种子、同一建户时间表的 StateHash 相同（测试 `SameSeed_SameCreationSchedule_SameState`）。

## 9. 测试
- 新增 `K4HouseholdTests`（19 个）：ID 唯一 / 单调 / 不复用；空家户不删除；超过开局数与人员位；扩容不改动已有数据；新家户初值（空、无住宅、历史 0、外部初值、不分配住宅）；100 个空家户运行 2 年；空家户存读档；读入更少家户的存档；移动后立即存读档；不建家户时存档字节不变；移动校验（无效人、未出生、死者、无效家户、同一家户）；移动只改家户、不改亲属 / 年龄 / 技能 / 岗位，需求立即重算，计入未入住人数；没有住宅的家户从中心上工；K3 新生儿留在父母家户、不进入新建的空家户；确定性；居民不重复不丢失（多轮建户 + 移动 + 推进）；所有按家户索引的系统同步扩容；事件可以引用新家户；只注册不建户时不变化。
- 修改：`SpatialSystemTests`（空间玩家视图新增 `HasHome`、`LocationCell` 两个位置事实）。
- dotnet test 1378 / 1378；`colony verify` PASS；Unity Windows 构建成功；Standalone 自测 91 / 91 PASS。

## 10. 剩余限制
- 没有任何玩法调用 `CreateHousehold` / `MoveMemberToHousehold`（K5 分户才会用）；新家户入住住宅（`SetHome`）没有实现，新家户一直暂住在聚落中心。
- 规范的"储粮"需求证据按全部家户平均困境（空家户困境为 0，会稀释平均值）。B 组 5 年里没有造成任何差别；为保持 A 组与 K3 逐字节相同没有改，K5 出现真实空家户前建议改为只平均有人的家户（需要 PM 决定）。
- 新家户的困境从 0 开始（审查文档建议"继承原家户困境"属于分户规则，留给 K5）。
- 家户上限 4096；每次建户复制一次各系统的家户数组（O(家户数)），对上千户的规模足够。
