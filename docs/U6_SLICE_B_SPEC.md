# U6 切片 B 设计规格：事件流 + 来访者决定 + 居民（家户）小传

- 状态：**设计规格，未实现**。2026-11-28，依据诊断 A / B / C（`docs/audit/u6-diag-*.md`）。
- 原则：
  - 只用 Core 的 Player 层；不改 Core 模拟规则、参数、播种模型；
  - 只展示 Core 能证实的事实；
  - 没有 Player 视图的数据写"缺口"，不用 Oracle 顶替。

---

## 0. PM 决定（2026-11-28，指令 006；详见 ADR-0044，状态 Proposed）

| # | 问题 | PM 决定 |
|---|---|---|
| D1 | 是否开放来访者"接纳" | **现在不开放**。现有参数下接纳明显有害，做成按钮会变成"永远拒绝最优"的假选择。等找到可行的接纳策略或平衡方案再定（见 `docs/audit/u6-visitor-balance-006.md`）。在此之前，来访者面板只开放"拒绝 / 搁置 / 临时收留 7 天"，**Accept 按钮隐藏** |
| D2 | 逐人 Player 接口 | **原则上批准**，条件见下 |
| D3 | 新面板是否读 Oracle | **新面板一律不读 Oracle**。现有 HUD 的 Oracle 读取不整体重构，但诚实记录在 ADR-0044 的迁移清单里。死因先保持现状，以后改成"调查后才显示" |
| D4 | 编年史事件编号 | **批准**在 Player 编年史接口里加事件编号（只读），让命令 35 能在界面上使用。条件同 D2 |

**D2 / D4 的条件**：
- 只读，不改模拟规则，不进 StateHash。
- 字段只包含"村里人合理知道"的事实：姓名、年龄段、家户、当前岗位类别、已公开的资格、已公开的书和创新。
- 精确健康值、精确技能值、隐藏天赋，只给档位或不给。
- 必须有测试证明 StateHash、存档、回放逐位不变。

---|---|---|---|
| D1 | 来访者"接纳"在现有参数下明显有害（Normal 全部接纳灭绝 11/100；Hard 人口中位数 1）。在平衡前是否上线"接纳 / 拒绝"按钮？ | 不平衡就上线，玩家很快学会"一律拒绝"，选择失去意义 | 诊断 B |
| D2 | 居民小传：Core 没有任何逐人的 Player 视图（年龄、家户、岗位、技能都没有）。是否修订 ADR-0006，允许新增"可观察事实"的 Player 接口？ | 不修订：小传只能做成"家户小传" + 少数逐人事实（专业、人才、调查后的死因） | 诊断 C |
| D3 | 现有 HUD 读取 Oracle，与本切片"只用 Player 层"不一致。本切片的新面板是否也允许沿用 Oracle？（本规格按"不允许"写） | 新旧界面口径不一致 | 诊断 C |
| D4 | 编年史 Player 接口不给事件编号，调查命令 35 / 36 在界面上无法使用。是否允许在 `RecordsPlayerView` 新增"第 n 条公开事件的编号"（只读，Core 代码）？ | 不允许：事件流只能显示类型和日期，不能"调查" | 本规格第 2 节 |

---

## 1. 玩家看到什么

### 1.1 事件流面板（左侧新抽屉 "Events"，顶栏按钮 `top.events`）

- 按时间倒序，每条一行："Year 2 · Day 140 · 图标 · 文字"。最多显示最近 200 条，可滚动。
- 事件来源和合并规则：

  | 事件 | 来源（Player 层） | 进流方式 |
  |---|---|---|
  | 出生 | 编年史公开类型 `Birth` | 每条一行："A child was born."（Player 层没有"是谁"） |
  | 死亡 | 编年史 `Death` | 每条一行："Someone died."；死因需要调查（见 D4 / 1.3） |
  | 洪水 | 编年史 `Flood` | 每条一行 |
  | 疫情爆发 | 编年史 `Outbreak` | 每条一行，警告色 |
  | 生病 / 康复 | 编年史 `IllnessOnset` / `Recovery` | **按游戏周（7 天）汇总**成一行："This week: 5 fell ill, 4 recovered"；当周为 0 不显示 |
  | 来访者到达 | `ExternalPlayerView.PendingGroupAt` 出现新的群编号 | 一行加 "Decide" 按钮，打开 1.2 面板 |
  | 来访者结局 | `ExternalPlayerView.GroupStatus` 变为 Accepted / Rejected / Expired | 一行："3 migrants joined household …"（接纳后的家户号来自 Player？**缺口**：Player 层只有状态，没有落户家户，只写"joined the settlement"） |
  | 商人到达 / 离开 | `ExternalPlayerView.TraderPresent(t)` 由假变真 / 由真变假 | 一行；交易按钮不在本切片 |
  | 规范被注意 | `NormPlayerView.NoticedCount` 增加 | 一行："A new custom was noticed: {type}"（`TypeOf`） |
  | 资格 | `SkillsPlayerView.QualificationDay` | **缺口**：Player 层没有"在世居民名单"，无法枚举是谁拿到资格（见 D2）。诊断 A：Normal 默认 10 年为 0 |

- 预期频率（Normal，100 个种子 × 5 年，不操作；来源 `docs/audit/u6-eval-history-normal-100x5-summary.md` 和诊断 B）：
  - 每年约 26 次生病、24 次康复（汇总后约每年 20–30 行周报）；
  - 出生约 1 次、死亡 0–2 次；
  - 来访约 5.6 群；商人 3 次；规范中位数 2 次；
  - 前 90 天公开事件中位数 15 条。

### 1.2 来访者决定面板（弹窗；来访者到达时自动打开，游戏自动暂停，暂停行为与现有的速度按钮一致）

- **显示**（全部来自 `ExternalPlayerView`）：
  - 类型（移民 / 难民 / 返乡者，`GroupKind`）；人数（`GroupSize`）；原因（`GroupReason`）；来源方向（`GroupOrigin`）；
  - 每个成员的年龄档、健康档、技能档（`AgeBand` / `HealthBand` / `SkillBand`，只有档位，不显示精确值）；
  - 截止日（`GroupDeadline` − 今天 = "Leaves in N days"）、已搁置次数（`GroupDefers`，上限 2）、是否在临时收留（`GroupHosted`）；
  - 空人员位（`FreeSlots`）："Room left for newcomers and births: N"。
- **代价提示**（只写可证实的规则，不写预测）：
  - "Each adult eats 1 food a day, each child 0.6"（`content/needs.json` 的 `food`）；
  - "In winter each person may need up to 0.4 fuel a day"（`needs.json` 的 `warmth.fuel_max_milli_per_person`）；
  - "Newcomers only work if a job target has room: raise targets in Work"（规则来自 ADR-0042）。
  - 档位与 `needs.json` 年龄段的对应关系**未核实**，要在实施第 2 步核对；核对不上就只显示通用规则。
- **按钮**（ID 用于真实点击测试）。按 D1，本切片只开放"拒绝 / 搁置 / 临时收留 7 天"，Accept 隐藏：

  | ID | 按钮 | 对应命令 | 可用条件（界面预判，最终以 Core 为准） |
  |---|---|---|---|
  | `visitor.accept` | Accept（**按 D1 隐藏，本切片不显示**） | 46，Action 0 | 以后开放时：`FreeSlots` ≥ 人数；家户能否容纳交给 Core 判定，被拒时如实显示 |
  | `visitor.reject` | Reject | 46，Action 1 | 总是可用 |
  | `visitor.defer` | Wait 10 days | 46，Action 2 | 搁置次数 < 2 且状态为待决定 |
  | `visitor.host` | Host for 7 days | 46，Action 3 | 未收留过；食物是否足够由 Core 判定（Player 只有库存档位） |
  | `visitor.close` | Decide later | 不提交命令 | 总是可用；过期前在事件流里保留提醒 |

- 过期提示：截止日前 3 天，在警告卡片里出现 "Visitors leave in N days"（新警告代码 `visitors_waiting`）。

### 1.3 小传

- **家户小传**（选中房屋时，在右侧面板追加 "History" 部分）。全部来自 Player 层：
  - 家户人数（`PopulationPlayerView.HouseholdSize`）；
  - 儿童 / 劳动者 / 老人（`NeedsPlayerView.HouseholdChildren/Workers/Elderly`）；
  - 病人数（`HealthPlayerView.HouseholdSick`）；
  - 困境档（`LifecyclePlayerView.HouseholdHardshipBand`：平稳 / 吃紧 / 艰难 / 危急）；
  - 故事条数（`RecordsPlayerView.HouseholdStoryCount`）；
  - 住所位置（`SpatialPlayerView.HomeCell`）。
- **居民小传**（选中居民时）：
  - Player 层能证实的只有：
    - 专业与获得日（`SkillsPlayerView.PrimarySpecialty/SecondSpecialty/QualificationDay`）；
    - 是否双专业（`IsDualEligible`）；
    - 是否有天赋（`TalentPlayerView.IsTalented`）；
    - 死因（调查后，`LifecyclePlayerView.CauseAt`）。
  - **缺口**：出生日 / 年龄、家户、亲属、岗位、技能、教过谁 / 带过谁、写过的书、参与的创新、经历过的事件。
  - 这些不在本切片实现，等 D2 决定。
  - 诊断 A 表明默认 Normal 10 年内没有资格和书，所以即使接入，大多数居民小传也只有"天赋"一项。
- **调查死因**：选中已故居民时显示 "Look into the cause" 按钮，提交 `InspectCauseCommand`（37），下一日显示死因。
  - 但 Player 层没有"已故居民名单"（逐人缺口），玩家无从选中已故居民。本切片只有在 D2 通过后才做这一项。

---

## 2. 数据来源（Core Player 视图与字段）

| 面板 | Player 视图 | 字段 | 缺口 |
|---|---|---|---|
| 事件流 | `RecordsPlayerView` | `PublicEventCount`、`PublicEventDay(pos)`、`PublicEventType(pos)` | 没有事件编号（D4）、没有参与者 |
| 事件流 | `ExternalPlayerView` | `PendingGroupCount/At`、`GroupStatus`、`TraderCount`、`TraderPresent` | 接纳后的落户家户 |
| 事件流 | `NormPlayerView` | `NoticedCount`、`NoticedAt`、`TypeOf` | — |
| 来访者 | `ExternalPlayerView` | `GroupKind/Size/Reason/Origin/Status/Deadline/Defers/Hosted`、`AgeBand/HealthBand/SkillBand`、`FreeSlots` | 精确年龄、技能、健康；能否放进某个家户 |
| 家户小传 | `PopulationPlayerView`、`NeedsPlayerView`、`HealthPlayerView`、`LifecyclePlayerView`、`RecordsPlayerView`、`SpatialPlayerView` | 见 1.3 | 故事内容、家户成员名单 |
| 居民小传 | `SkillsPlayerView`、`TalentPlayerView`、`LifecyclePlayerView` | 见 1.3 | 绝大部分逐人事实（D2） |
| 日期 | `Simulation.Player.Time` | Year、DayOfYear、Season | — |

**性能注意**：`Chronicle.PublicCount()` 与 `PublicAt(pos)` 每次都从头遍历日志。读模型必须**增量读取**（记住已读到的公开事件位置），并且每个 tick 最多刷新一次。5 年约 350 条事件，影响很小，但长局要注意。

---

## 3. Runtime 与 Unity 的新增内容

**Runtime（`src/Colony.Runtime/`）**：
1. `EventFeedView`（只读读模型）：
   - 每个 tick 最多刷新一次；增量读取编年史；按周汇总生病 / 康复；
   - 记录来访群、商人、规范被注意的变化；
   - 只保留最近 N 条；不写 Core。
2. `VisitorView`（只读读模型）：待决定群的列表与成员档位；`FreeSlots`；截止天数。
3. `ManagementController` 扩展命令桥：
   - `DecideVisitor(group, action)` 提交 `DecideVisitorCommand`（46）；
   - 生命周期：Pending → 下一日检查 `GroupStatus`：Accept → Accepted、Reject → Rejected、Defer → 截止日推后、Host → Hosted 即为 Applied，否则为 Rejected；
   - 文字说明原因，但只写 Core 能证实的。
4. `HouseholdHistoryView`（只读）：1.3 的家户字段。
5. `SettlementView`：新增警告代码 `visitors_waiting`。

**Unity（`unity/Assets/Scripts/UI/PlayerHud.cs`）**：
- 顶栏 `Events` 按钮与事件流抽屉；
- 来访者弹窗；
- 房屋选中面板的 History 部分；
- 所有按钮都通过 `Btn` / `LayoutBtn` 登记屏幕位置，供真实点击测试使用。

**`GuiTestBridge`**：输出 `events=` 条数、`visitors=` 待决定的群、`visitor.<group>=status:..;deadline:..`。

---

## 4. 对 StateHash、存档、回放的影响

- **读模型**（`EventFeedView`、`VisitorView`、`HouseholdHistoryView`）只读 Player 视图，不调用 `Enqueue`，不改 Core 状态，所以不影响 StateHash。
  - 测试：同一种子开着 / 不开读模型，逐 tick 比较 StateHash，要相同。
- **来访者决定**使用 Core 已有的命令 46，与 U4 的命令一样进入待处理队列、StateHash、存档和回放日志。没有新增 Core 状态，Core 存档格式不变。
- **事件流缓存**是派生数据：读档后从 Core 编年史重新生成。
  - 来访群、商人、规范这三类"变化检测"事件，在读档后只能从当前状态继续检测。读档前的这三类条目不会恢复（编年史里的 6 类公开事件会恢复）。
  - 如果要求读档后完全恢复，需要把缓存写进 Runtime 存档信封（WTSP 版本 +1），这属于设计决定。
- **不新增**任何 Runtime 存档字段（按上述处理）。

---

## 5. 测试与验收

**dotnet（新文件 `tests/Colony.Tests/U6EventFeedTests.cs` 等）**：
1. 事件流的公开事件数 = `RecordsPlayerView.PublicEventCount`；每条的类型和日期与 Player 接口一致；增量读取与全量读取结果相同。
2. 周汇总：任选 3 个种子 × 1 年，逐周的生病 / 康复数等于编年史里该周的计数。
3. 读模型不改 StateHash：开 / 关读模型逐 tick 比较。
4. 来访者：每种决定 → 下一日的状态与生命周期（Applied / Rejected）一致；过期；搁置上限；收留时食物不够被 Core 拒绝时如实显示。
5. 来访者决定的存读档与回放：决定后存档、读档，继续 60 天，StateHash 与不中断的运行相同；回放日志重放结果相同。
6. 家户小传字段与对应 Player 接口逐项相等。
7. **口径守卫**：新读模型的源文件里不出现 `Oracle`（用测试读取源文件文本断言，或在架构规则测试里加一条）。
8. 回归：重跑 `colony history-audit` 和诊断 B 的两种玩法（经 `ManagementController.DecideVisitor`），数字与 `docs/audit/u6-diag-B-visitors.md` 一致。

**Unity**：
- `RuntimeSelfTest` 增加：事件抽屉能打开；有来访时弹窗出现并自动暂停；Accept / Reject 走 Pending → Applied。
- 真实点击（`tools/u4_gui_test.ps1` 扩展，1280×720 与 1920×1080）：
  - 点击 `top.events`，确认抽屉打开；
  - 推进到第一次来访（可以用固定种子加 ×10 加速），点击 `visitor.reject`，下一日状态为 Rejected；
  - 再到下一次来访，点击 `visitor.defer`，截止日推后 10 天；
  - 选中房屋，History 部分可见。
- 验收数字：`dotnet test` 全部通过（基线 1215 + 新增）；`verify` PASS；Standalone 和 Editor 自检通过；真实点击两种分辨率全部通过。

---

## 6. 分步实施计划

> **第一批实现（指令 007）与本规格的差异**（以指令 007 为准）：
> - **来访者不自动弹窗**：规格 1.2 原写"到达时自动打开并暂停"；007 要求不打断，改为顶栏下方的 Visitors 按钮高亮，加上事件流里的高亮条目。
> - **入口位置**：1280 宽时顶栏已满，Events / Visitors / Households 三个入口放在顶栏下方居中的一排小按钮。
> - **新接口的位置**：规格写"在 `RecordsPlayerView` 新增事件编号"；实际做成独立类 `ObservableFactsPlayerView`，原因是既有 Player 视图有成员白名单测试，不能改断言。
> - **没有本地化机制**：现有 HUD 只有英文，新面板也用英文；中文文字没有地方可写。
> - **来访者代价提示**（规格 1.2）没有做：来访者年龄档（<15 / <60 / ≥60）与需求年龄段（≤15 / ≥55）对不上，按"未核实就不写"处理。
> - **规范被注意**也按周合并，规格只要求合并生病 / 康复。原因：实测规范被注意在 23 天内出现 6 次，太吵。

| 步 | 内容 | 规模 | 停止条件（出现就停下汇报） |
|---|---|---|---|
| 1 | `EventFeedView`（编年史 + 周汇总 + 商人 + 规范）+ 测试 1–3、7 | S | 读模型改变了 StateHash；或者周汇总与编年史对不上 |
| 2 | Unity 事件抽屉 + 自检 + 真实点击 `top.events` | S | 真实点击失败，或行宽超出抽屉（U5.1 的教训） |
| 3 | `VisitorView` + `DecideVisitor` 命令桥 + 测试 4–5 | M | 生命周期判断不唯一（同一天多个群，参考 U5.1 的燃料订单，一次只等一个） |
| 4 | 来访者面板 + 真实点击 | M | 按 D1（已决定）：只开放 Reject / Defer / Host，Accept 隐藏 |
| 5 | 家户小传（History）+ 测试 6 | S | 任一字段需要 Oracle 才能显示 |
| 6 | 居民小传与死因调查 | M–L | D2 / D4 已原则批准（2026-11-28）。第一批只做了家户小传里的逐人事实、死因调查按钮；更多逐人字段待后续批次 |

---

## 7. 风险

| 风险 | 说明 | 处理 |
|---|---|---|
| 接纳有害 | 诊断 B：现有参数下接纳导致缺粮、缺燃料、人员位耗尽 | D1；先不开放 Accept，或配合平衡 |
| 小传单薄 | Player 层没有逐人事实；默认 Normal 没有资格和书（诊断 A） | D2；先做家户小传 |
| 事件太吵 | 生病 / 康复每年约 50 条 | 按周汇总；可以在事件流里加过滤 |
| 口径不一致 | 旧 HUD 读 Oracle，新面板只读 Player | D3 |
| 读档后变化类事件丢失 | 来访、商人、规范的历史条目不恢复 | 写明；或者存进信封（另行决定） |
| 人员位耗尽 | 出生与移民共用 32 个位置，用完后不再有出生 | 面板显示 `FreeSlots`；数值调整属于 PM |
| 性能 | 编年史接口每次都遍历日志 | 增量读取 |
