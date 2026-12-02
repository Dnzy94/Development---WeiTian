# ADR-0050：K1 居民亲属数据模型

状态：已实现（K1，2026-12-02）。依据：PM TASK — K1 Kinship Data Model；设计决策 DD-010；架构审查 `docs/design/C2_2B_HOUSEHOLD_KINSHIP_REVIEW.md`。
范围：只建立数据模型。**不改变出生、死亡、家户分配与人口增长**（100 种子 × 5 年三个难度与 C2.2A 逐行相同）。

## 1. 源码核对结论（开工前）
- 居民 ID：从 1 起顺序分配、永不复用；死亡 / 迁出只把在世置 0；人员表 = 开局 + 32 个预留位。
- 家户：开局按 ID 顺序随机分组，户数固定（K4 才做动态家户）；18 处依赖家户的系统与审查报告第 2 节一致（本次没有改动任何一处的数组）。
- `RelationshipModel` 类型 1（原名 Kin）：开局同户两两生成，没有方向；新生儿、落户者、被收养者都没有；只用于 `RecordsModel.SpreadNews` 的消息传播和关系命令 / 只读视图。**它的真实语义是"开局同住者"，不是亲属。**
- 全库没有配偶、婚姻、生父母的隐藏实现。

## 2. 数据结构：`src/Colony.Core/Population/KinshipModel.cs`（由 `PopulationSystem` 持有）
**性别**：每个人员位（含预留位）一个字节，`BiologicalSex.Female / Male`。`SexFor(seed, id) = Rng.Roll(seed, RngDomain.Kinship(20), 0, id, 2)`：键控随机，是（种子，ID）的纯函数，与调用顺序无关，不消耗、不影响任何现有随机流（测试：人口摘要与不带亲属模型构造的人口逐字节相同）。未来出生 / 落户的人用他们的 ID 取到同一个结果。

**关系表**（只追加的平面表，RelationId = 下标 + 1，永不删除、不复用）：

| 字段 | 含义 |
|---|---|
| Type | `BiologicalParent`（1）、`Partner`（2）、`Guardian`（3）；编号只能追加（以后 `AdoptiveParent`） |
| Subject / Target | 生父母：父 / 母 → 子女；监护：监护人 → 被监护人；伴侣：较小 ID / 较大 ID（一条，不分方向） |
| StartDay / EndDay | EndDay = −1 表示有效；生父母关系永不结束 |
| EndReason | 死亡、分开、其他（伴侣、监护可结束；结束的伴侣关系就是 PM 说的 FormerPartner 历史，不另设类型） |

为什么不照抄"每条关系有 IsActive"：`IsActive` 由 `EndDay` 推导，存两份会有不一致的可能。
为什么不放进 `RelationshipModel`：那是有强度、会变化的社会关系（情绪、积怨），按 (from, to, kind) 排序且只允许一条；血缘与伴侣是事实，需要方向、开始 / 结束历史和"同一对可以先后两段伴侣关系"。

**规则（写入与读档都检查）**：
- 生父母：不能是自己；同一对不重复；每人最多 2 名、且性别不同；不能形成祖先环；不能与当前伴侣互为父母子女。
- 伴侣：不能是自己；双方都没有有效伴侣（→ 不会重复、不会同时多个）；不能是近亲（父母、子女、兄弟姐妹）。
- 监护：不能是自己；同一对有效监护不重复；与生父母完全独立（同一人可以同时是生父母与监护人，两条关系互不覆盖）。
- 子女、兄弟姐妹、近亲：从生父母关系反向推导，不重复存储。
- 查询不读家户：结果按居民 ID 升序；遍历按 RelationId 升序（确定）。
- 死亡：不删除、不结束任何关系。`EndPartner / EndGuardian` 可记录结束（K3 起由死亡、分开调用）。

**为 K2–K6 准备的 API**：`AddBiologicalParent`、`AddPartner`、`EndPartner`、`AddGuardian`、`EndGuardian`、`BiologicalParents / BiologicalChildren / Siblings / AreCloseKin / ActivePartner / PartnerRelations / Guardians / Wards`。K1 中没有任何模拟系统调用写入接口。

## 3. 旧"同户亲属"的处理
- `RelationKind.Kin` 改名 `RelationKind.Housemate`（编号 1、生成方式、强度、消息传播都不变），注释写明"开局同住者，不是亲属"。它没有被转换成生父母或伴侣。
- 当前同住关系：`PopulationModel.Housemates(id)`（同一家户的在世成员，不含自己），从家户成员派生，界面以后用它。
- **曾实测"消息改按当前同住传播"**：Easy、Hard 100 个种子不变，Normal 有 2 个种子的经济 / 教育数据变化（新生儿与被收养的孩子也会听到消息 → 记忆 → 家户故事 → 家规 → 岗位效用；出生、死亡、人口不变）。因为 K1 要求经济数据不变，**没有采用**。建议在 K2（开局家户重新生成、基线反正会变）时再切换，**待 PM 决定**。

## 4. 存档与 StateHash
- 人口存档段在家户数据之后追加亲属段：格式标记 `KIN1`、人员位数、每人性别、关系表、拒绝计数。
- 读档：标记不对（K1 之前的存档）→ 明确拒绝"存档没有亲属数据"；人员位数不一致 → 拒绝；按写入顺序在空模型上重放全部关系、用同一套规则校验（非法关系、重复伴侣、同性生父母、祖先环、生父母被结束……都拒绝）；**不根据家户 ID 猜任何关系**。
- StateHash：人口段多了亲属数据 → 存档相关哈希变化；模拟行为不变（居民摘要、生存回归不变）。基线见第 6 节。

## 5. 测试（`tests/Colony.Tests/K1KinshipTests.cs`，15 项）
性别确定性与覆盖全部人员位；与初始化顺序和人员位数无关；不改变现有随机流（人口摘要相同、随机域不冲突）；生父母方向、子女反向推导、不存两份；重复 / 第三个 / 同性 / 自指 / 祖先环被拒绝；伴侣只存一条、每人最多一个有效、结束后历史保留；伴侣不能是近亲；监护与生父母分开、不覆盖；死者的关系保留且不被改写；家户成员不产生任何亲属（三个难度开局与两年后关系数都是 0）；旧 Housemate 边就是开局同户、没有变成亲属；存读档（含已结束关系）与继续推进一致；缺标记 / 人员位不符 / 非法关系的存档被拒绝；同种子同哈希、写入关系会改变哈希；写入亲属关系不改变人口、出生与住宅。
另：`PopulationSystemTests` 的"人口目录源文件数"3 → 4（新增文件同样不读视图与环境）；Records / Relationship 测试里的 `RelationKind.Kin` 改名为 `Housemate`。

## 6. 回归与基线
- dotnet test 1341 / 1341；`colony verify` PASS。
- 100 种子 × 5 年（Easy / Normal / Hard，不操作）：与 C2.2A **逐行完全相同**（人口、出生、死亡、灭绝、缺粮、燃料、产出、毕业、岗位……全部列）。
- StateHash（Unity Standalone 自测，种子 12345，Normal）：见下方追加表。

| 项 | C2.2A | K1 |
|---|---|---|
| World digest | `4DF95BCA41DC08CF` | `4DF95BCA41DC08CF`（不变） |
| Resident digest（tick 1537） | `D57CD13FFD3F204C` | `D57CD13FFD3F204C`（不变：模拟行为不变） |
| Save / Load（tick 96） | `E6DF45C364E90315` | `F1F40D5FA15C1AA2` |
| UI vs direct stepping | `8BF6D1116B87FE33`（tick 1561） | `F60E0DF73BC312EE`（tick 1563；检查点 tick 随实时帧推进变化，同一次运行内 UI 与直接推进相等） |
| U4 save round-trip | `E41B5BB764615A10` | `B42BEC96F6F6AD29`（随帧率变化） |
| C2 建造场景（tick 40） | `61B485AC729A96D4` | `F9DC8B963AA775D1` |

Unity Windows 构建成功；Standalone 自测 91 / 91 PASS。哈希变化只来自存档里新增的亲属段（性别 + 空关系表 + 格式标记）。
