# ADR-0031 S11.1 人才基础（先天聪明 + Speed / Ceiling / Teaching）

状态：已实现，本机 Windows / .NET 10.0.403 实测：`dotnet test` 1038/1038（之前 1025 + 新增 13），`verify` PASS。
设计依据：`docs/design/S11_DESIGN_BASELINE.md`（第二节）。

## 用户决定（2026-11-27，"按推荐定"）
1. 8% 的含义：**两者都有**——每人按概率判定，同时 8% 作为在世人口中先天聪明者占比的硬上限（判定时检查）。
2. 初始幸存者按同一规则判定。
3. 聪明能力对玩家**可见**（PlayerView）；"通过表现被发现"留待以后。
4. 三项作用先用**暂定占位值**（`content/talent.json`），以后校准。

## 决定
- 新增 `Colony.Core/Talent`：`TalentParams`、`TalentModel`、`TalentSystem`（含 Player/Oracle 视图）；`Colony.IO/TalentParamFile`；`content/talent.json`。
- **人才数据不放进 `PopulationModel`**：放在新模型里，冻结的人口存档格式与所有夹具哈希不变。
- `TalentSystem` **追加在生产链路最后**（第 17 个，external 之后）：当天的新生儿、落户者在当天结束时判定；教育在次日通过钩子读取。冻结的 16 系统顺序不变。测试夹具链路默认不含它。
- 判定：每个新出现的人只判定一次（人 ID 升序）；键控随机 `Rng.Roll(seed, RngDomain.Talent, 人ID, 0, 1000) < chance_permille` 为候选；
  再要求 `(在世先天聪明者 + 1) × 1000 ≤ cap_permille × 在世人数`。初始幸存者在 Attach 时判定（获得日 0）。
- 聪明能力永久保留：死亡后仍保留为历史记录；占比只按在世者计算。
- 三项作用通过 `EducationModel.SetTalentHooks(learnPermille, capOf, teachPermille)` 生效（运行时接线，不存档）：
  - Speed：学习者三种来源（做工、授课、学徒）的进度 × 倍率；
  - Ceiling：个人技能上限（普通人仍用 `education.growth.skill_cap`），同时用于"离上限越近越慢"；
  - Teaching：教师（授课）与师傅（学徒）对学生的进度 × 倍率；不作用于做工。
  - Innovation：S11.1 没有作用对象（还没有可研究的技术），只是聪明能力的一部分，等 S11.7。
- 钩子为 null 时 `EducationModel` 与 S6 **逐字节相同**（null 分支不做任何乘除）。
- 存档：`TalentSystem` 写入人才参数指纹（不一致拒绝读档）与 `TalentModel`（人数、已判定人数、每人类型与获得日；读档校验取值、未判定位置必须为空、S11.1 不接受"后天"类型）。
- Kernel 唯一改动：`RngDomain.Talent = 17`（新常量，不影响其他域）。
- 没有新的玩家命令。

## 暂定参数（不是最终设计）
| 参数 | 值 | 状态 |
|---|---|---|
| innate.chance_permille | 60（6%） | 暂定 |
| innate.cap_permille | 80（8%） | 已确认的上限 |
| effect.learn_speed_permille | 1500 | 暂定 |
| effect.skill_cap | 1000（普通人 900） | 暂定 |
| effect.teach_permille | 1300 | 暂定 |

## 影响
- **StateHash**：生产链路多了一个系统，生产链路的 StateHash 与以前不同；M0–S9 夹具、golden hash、所有既有测试不变。
- **中性验证**：`chance_permille = 0` 时，`batch 1–100 × 5 年` 的结果 JSON 与 Calibration v1 基线 `demo5-calibrated.json` **逐字节相同**；
  测试另证：没有人聪明、或人人聪明但三项作用都等于普通人时，S9 链路的人口与教育摘要与没有人才系统时相同。
- **暂定参数下的 5 年 batch**：存活、终局人口、出生、死亡与 v1 完全相同（24.03 / 4.62 / 3.91）；教学获得技能点 126.6 → 132.0。
  原因：技能目前不影响任何产出（S10 结论），人才只改变技能，所以人口指标不动——这是阶段顺序决定的，要等 S11.2。
- 初始幸存者中先天聪明者：100 个聚落共 103/2477（4.2%）；每个聚落 0 人 22%、1 人 53%、2 人 25%（20–30 人的聚落里 8% 上限最多允许 2 人）。

## 已知限制
- 8% 上限只在判定时检查；之后普通人死亡可能让在世先天聪明者占比暂时高于 8%（不剥夺聪明能力，符合"永久保留"）。
- 人才系统在链路最后，初始判定在 Attach，读档后由存档覆盖；新生儿当天的学习不受影响（新生儿技能为 0，不学习）。
- 后天聪明、双专业资格、专业资格都不在本阶段。
