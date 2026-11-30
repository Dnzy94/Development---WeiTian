# U6 进度：方案 B 第一批（事件流 + 家户小传 + 来访者面板，Accept 隐藏）

- 日期：2026-11-28（指令 007）。
- 依据：`docs/U6_SLICE_B_SPEC.md`（本批与规格的差异见规格第 6 节开头）、ADR-0044（Proposed）。

## 一、实现了什么

| 层 | 文件 | 内容 |
|---|---|---|
| Core（只读） | `src/Colony.Core/Observable/ObservableFactsPlayerView.cs`（新） | 玩家可观察事实：居民是否存在 / 在世、家户、岗位类别、年龄段、死亡日；家户在世成员；公开事件编号与增量游标（可用于命令 35）；已公开的书与创新（作者、日期、行业）。只返回 int。不给精确年龄、健康、技能、天赋、死因；Core 没有姓名 |
| IO | `src/Colony.IO/SettlementFactory.cs` | 把上面的视图注册到 Player（只注册，不参与模拟） |
| IO | `src/Colony.IO/UiParamFile.cs`、`content/ui.json` | 新增 `event_feed.max_items` = 200、`warning.storage_full_permille` = 900（都是 Provisional） |
| Runtime | `EventFeedView.cs`（新） | 事件流：编年史公开事件；生病 / 康复、规范被注意按周合并；来访到达与结局；商人到达与离开；燃料库存档位降到低 / 空。按日期排序，保留最近 N 条。读档后只保留编年史，其余几类写一行"读档前的记录不保留" |
| Runtime | `VisitorView.cs`（新） | 来访者面板读模型：类型、人数、原因、截止天数、搁置次数、成员年龄 / 健康 / 技能档、空人员位 |
| Runtime | `HouseholdHistoryView.cs`（新） | 家户小传：人数构成、病人、困境档、故事条数；在世成员与已故成员。逐人只列 Player 层事实 |
| Runtime | `ManagementController.cs` | 命令桥：`DecideVisitor`（只开放拒绝、搁置、临时收留；接纳会被拒绝）、`InspectCause`（命令 37）；生命周期只读 Player 层判断 |
| Runtime | `RulesText.cs`（新）、`SettlementView.cs` | 阶段 4B 的显示修复（见第三节） |
| Unity | `PlayerHud.cs` | 顶栏下方的 Events / Visitors / Households 三个入口；事件抽屉；来访者面板（无 Accept）；家户小传面板（翻页、调查死因）；选中房屋时的 Household history 按钮；可关闭的冬前提示 |
| Unity | `GuiTestBridge.cs`、`RuntimeSelfTest.cs`、`tools/u4_gui_test.ps1` | 测试桥、自检 5 项、真实点击 10 项 |
| Harness | `HistoryAudit.cs` | `colony feed-quiet`：用事件流读模型测安静期 |

## 二、证据

**安静期**（`docs/audit/u6-feed-quiet-30x5-summary.md`；30 个种子 × 5 年，不操作）

| 预设 | 前 90 天的可见条目 | 每年可见条目 | 最长连续无条目（天） |
|---|---|---|---|
| Normal | 17（13–21） | 51（40–61） | **51**（39–78，最大 80） |
| Hard | 20（16–24） | 59（49–70） | **41**（34–65，最大 78） |

- 括号内为 P10–P90。
- 对照 004（Normal 100 × 5，只算编年史公开事件）：最长连续无公开事件的中位数是 97 天（65–143，最大 177）。事件流把最长空档大约减半。
- 指令 007 提到的"004 记录的安静期 261–961 天"**在 004 的文档里没有找到**，所以只和上面的实际记录对照。
- **组成**（Normal，每个聚落每年）：

  | 条目 | 每年 |
  |---|---:|
  | 生病周报 | 27.5 |
  | 来访到达 / 结局 | 5.5 / 5.4 |
  | 规范周报 | 3.8 |
  | 商人到达 / 离开 | 3 / 3 |
  | 燃料低 | 0.9 |
  | 出生 / 死亡 | 0.8 / 0.8 |

  - 一半以上是生病周报。真正需要玩家决定的只有来访（每年约 5.5 群）。
  - 事件流能让空档变短，但内容以周报为主。**是否算"填补了安静期"，需要 PM 判断**。

**冬前提示改为"每个秋季最多一次、可关闭"前后对比**（30 个种子 × 5 年）

| 预设 | 行为 | 出现提示的年份（改前 → 改后） | 冬季警告的年份 | 缺口聚落 | 缺口日 | 冻死 | 平均按钮次数 |
|---|---|---|---|---|---|---|---|
| Normal | 不操作 | 2.5% → 2.5% | 2.5% → 2.5% | 1 → 1 | 37 → 37 | 94 → 94 | 0 |
| Normal | 只看警告 | 2.5% → 2.5% | 2.5% → 2.5% | 1 → 1 | 37 → 37 | 94 → 94 | 0.3 → 0.3 |
| Hard | 不操作 | 95.0% → 95.0% | 74.2% → 74.2% | 20 → 20 | 1050 → 1050 | 168 → 168 | 0 |
| Hard | 只看警告 | 94.2% → 94.2% | 66.7% → 69.2% | **6 → 7** | 317 → 334 | 148 → 149 | 12.9 → 11.1 |

- 触发条件本来就是"人数 × winter_fuel_per_person > 库存 + 已下单未到的量"，没有改。
- "每季最多一次"只减少同一个秋季里的重复出现，所以按年计的比例不变：**Hard 仍是 94–95% 的年份出现**。
- 代价：只看警告的玩家下单变少（每 5 年 12.9 → 11.1 次），缺口聚落 6 → 7。

**确定性**：
- 新程序和 007 之前的程序（004 的 CSV）比较 Normal、Hard × 4 种不受警告改动影响的行为 × 30 个种子，**240/240 行逐位相同**。
- 单元测试：同种子同命令，有无查询新视图、有无读模型，逐 tick StateHash 相同、存档字节相同。

## 三、阶段 4B 显示修复（只改显示与提示）

| # | 项目 | 做法 | 状态 |
|---|---|---|---|
| 1 | 教育无提示 | 人口抽屉显示 "Teaching now: none / some / many"（Player 层档位）。没人授课时显示规则说明：年龄、技能 150 / 250、岗位至少 2 人、受保护岗位。数值从 `education.json` / `formal_education.json` 读，只说明规则，不断言原因 | 完成 |
| 2 | 秋季备燃料提示 | 条件不变；每个秋季最多一次（出现过、消失后，这个秋季不再出现）；可关闭（卡片上的 x，到下个秋季） | 完成，比例仍高（见上表） |
| 3 | 超时订单误导 | Work 抽屉工作点下方显示 "Quarry stone needs 2 workers; job target is 1."（配方人数来自 `workshop.json`，目标来自玩家设置） | 完成 |
| 4 | 容器 2 挤占 | 放燃料的容器占用 ≥ `storage_full_permille`（900‰）时，警告 "Storage N is almost full"。复用旧 HUD 已有的仓储读取，没有新增 Oracle 引用行 | 完成 |
| 5 | 速度倍率 | 测试固定 0 / 1 / 2 / 5 / 10，并检查 PROJECT_FACTS 有记录；`pacing.json` 没改 | 完成 |
| 6 | Oracle 引用棘轮 | 测试统计 Runtime 和 Unity 脚本里引用 Oracle 的行数，按文件设上限（2026-11-28 的数值：Runtime 34 行、Unity 14 行；本批**没有增加**），新文件必须为 0 | 完成 |

## 四、阶段 4：承载力提示（"去年收获 / 去年消耗"）

- **现有 Player 层不够**：
  - `StoragePlayerView` 只有库存档位；
  - `AgriculturePlayerView` 只有田块阶段数、`FoodBand`、`Hungry`；
  - `NeedsPlayerView.SettlementFoodDemand` 是当天的**需求**，不是实际消耗；
  - 收获量只在 Oracle 层（账本、每块田的上次收成）。
- **需要新增的只读接口（S）**：在 Player 层给出"累计流入的食物"和"累计消耗的食物"（Core 账本已有 `Produced` / `Consumed` 累计值，按 int 单位给出）。Runtime 每年初记一次，相减就是"去年"。读档后仍然正确，因为累计值在存档里。
  - 只读，不改模拟，**不影响 StateHash**。
  - 注意：累计流入除了收获还包括交易和远征带回的食物；累计消耗除了吃掉还包括腐败和腌制原料。标签必须写成"流入 / 流出"，不能写成"收获 / 吃掉"。
- **本批没有做**：需要改 Core（新增接口），超出"只用现有 Player 数据"的条件。Accept 继续隐藏。

## 五、阶段 4C 诊断

- **创新几乎为 0**：见 `docs/audit/u6-diag-innovation.md`。原因是"在本行真正干了活"的天数太少：农民只在播种 / 收获日计入，伐木每单只要 1 人，采矿 / 手工 / 纺织凑不齐班组；而进度要按人攒满 180 天。分类：参数校准 + 模型交互，不是 Bug。
- **安静期**：见第二节。

## 六、测试与验收

| 项目 | 结果 |
|---|---|
| `dotnet test` | **1238/1238**（007 前 1215，已有测试全部不变；新增 23：Player 视图 6、读模型 10、显示修复 7） |
| `verify` | PASS（18 项） |
| 确定性对照 | 与 007 之前的程序逐位相同（240/240 行）；单元测试中有无查询的 StateHash、存档字节逐位相同 |
| Unity 构建 | Succeeded（6000.6.11f1） |
| Standalone 自检 | **69/69 PASS**（007 前 64；U6 新增 5） |
| 真实点击 1280×720 | **30/30 PASS**（原 20 + U6 新增 10） |
| 真实点击 1920×1080 | **30/30 PASS** |
| Editor Play Mode 自检 | **69/69 PASS**（这次登录令牌正常） |

- 截图：
  - `unity/Logs/u4/u6-events.png`、`u6-visitors.png`、`u6-history.png`（自检）；
  - `unity/Logs/u4/gui-1280x720/` 与 `gui-1920x1080/` 下的 `gui-8-events.png`、`gui-9-visitors.png`、`gui-10-household.png`（真实点击）。
- 自检请用**绝对路径**传 `-weitianSelfTestLog`，否则 Standalone 截图不会写到 `unity/Logs/u4/`。

## 七、本批没有实现什么

- **Accept**（接纳来访者）：隐藏。现有参数下是陷阱选项（006）。
- **承载力提示**：没有做，需要新增 Core 只读接口（第四节）。
- **居民逐人详情的更多字段**：只做了年龄段、岗位类别、资格、书、创新、死亡日、调查过的死因。没有姓名（Core 没有）、亲属、经历过的事件。
- 没有处理教育、创新的数值校准。
- 没有冻结任何 Provisional 参数：`winter_fuel_per_person` 13、`FuelOrderBatches` 30、`event_feed.max_items` 200、`storage_full_permille` 900。
- 没有应用平衡候选（燃料上限随人口、人员位）。
- 没有中文文字：现有 HUD 没有本地化机制。
- 没有迁移旧 HUD 的 Oracle 读取（只加了棘轮）。
- 没有点击世界里的房屋：真实点击测试用 Households 按钮和翻页覆盖家户小传，选中房屋后的 "Household history" 按钮只在代码里接好，没有真实点击过。

---

# 指令 009：教育政策接入（2026-11-28）

## 做了什么

- **Runtime**：
  - `ManagementController`：教育政策（命令 34）的桥接 `ChangeEducationProtection(±1)`，以及 `EducationPriority / EducationLevel / EducationMaxLevel / ProtectedJobs / ProtectedText`。只读 Player 层（`EducationPlayerView`、`WorkforcePlayerView`）。
  - 只改教育优先级，不改启用、强度、名额，不改默认值，不加任何代价。
  - `RulesText`：`QualifiedResidents`（Player 层资格获得日）、`Books`、`EducationEffect`。
- **Core 语义**（`EducationModel` 安排教师）：
  - 岗位优先级数值 < 教育优先级的在岗者不会被选为教师；
  - 界面的"级"就是受保护岗位的级数：0 级没有岗位受保护；Normal 默认是 2 级，Farming 和 Forestry 受保护。
- **顺带修正**：
  - U4 的 `SetTier` 第一次重编码时，会把教育优先级一起 +30；但原来只在"教育没有待执行设置"时平移，教育设置待执行时就会打乱相对次序。现在待执行的教育值也一起平移。
  - 这一行原来读的是 Oracle（`EducationOracleView`），现在改读 Player 层，ManagementController 的 Oracle 引用行数 6 → 5。
- **Unity**：
  - 人口抽屉加"EDUCATION"部分：受保护的岗位、按钮 `Fewer protected` / `More protected`（`edu.less` / `edu.more`）、作用说明（按代码语义）、"Qualified residents"、"Books kept"。
  - 007 的授课规则说明保留。
- 测试桥 `edu=` 行；自检 1 项；真点击 4 项。

## 证据

- 008 实验（Normal，30 个种子 × 10 年）：教育优先级 3 → 1 后，毕业 0 → 中位数 10、书 0 → 5，人口和死亡不变。
- 本次单元测试（3 个种子 × 3 年）方向一致：默认没有资格获得者，取消保护后出现资格获得者。

## 测试与验收

| 项目 | 结果 |
|---|---|
| `dotnet test` | **1244/1244**（007 后的 1238 个不变，新增 `U6EducationPolicyTests` 6 个） |
| `verify` | PASS（18 项） |
| Unity 构建 | Succeeded |
| Standalone 自检 | **70/70** |
| Editor Play Mode 自检 | **70/70** |
| 真实点击 1280×720 | **34/34** |
| 真实点击 1920×1080 | **34/34** |

- 截图：`unity/Logs/u4/u6-education.png`；`unity/Logs/u4/gui-*/gui-11-education.png`。

## 同批文档（只读评估）

- `docs/U6_NEXT_ASSESSMENTS.md`：中文界面、居民名字、承载力累计值。
- `docs/audit/u6-trade-expedition-units.md`：交易和远征的数量单位诊断。
- `docs/U6_SEASONAL_CHOICE_SPEC.md`：秋季抉择规格。附实验，结论是"收粮还是备柴"在现有 Core 里有明显最优解。

---

# 指令 010（2026-11-28）：名字、承载力提示、中文界面第一步、春季筹划实验

所有阶段都做了，没有因条件不满足而跳过：

| 阶段 | 结果 |
|---|---|
| 1 ADR-0044 → Accepted | 已改（仅文档） |
| 2 居民名字 | **已实现**。条件满足：009 评估为 S、只在显示层 |
| 3 承载力提示 | **已实现**。条件满足：新增只读 Player 视图，读已在存档里的累计值，不新增状态 |
| 4 中文界面第一步 | **已实现**。条件满足：构建只增加 25.6 KB（用系统字体），真点击正常 |
| 5 春季筹划区分度 | 已完成实验。结论：现在不适合做成抉择（见 `docs/audit/u6-spring-planning-diff.md`） |

## 改动

| 层 | 文件 | 内容 |
|---|---|---|
| Core（只读） | `src/Colony.Core/Observable/ResourceFlowPlayerView.cs`（新） | 累计流入 / 流出（ADR-0044 第七节） |
| IO | `src/Colony.IO/SettlementFactory.cs` | 把上面的视图注册到 Player（一行） |
| Runtime | `DisplayNames.cs`（新） | 显示名：（种子，编号）→ 中文名，SplitMix64；40 个姓、100 个名用字、回避表（ADR-0044 第六节） |
| Runtime | `FoodFlowView.cs`（新） | 粮食近 30 天 / 近 360 天 / 开局以来；读档后窗口从当时起算 |
| Runtime | `UiText.cs`（新） | 字符串表（英文 + 中文，144 个键）；语言可注入，默认英文；缺键回退英文 |
| Runtime | `EventFeedView.cs`、`VisitorView.cs`、`HouseholdHistoryView.cs`、`ManagementController.cs`、`ResidentView.cs`、`SettlementView.cs` | 新面板的文字改用字符串表（英文逐字不变）；家户小传、选中居民、选中房屋显示名字 |
| Unity | `PlayerHud.cs` | 事件 / 来访者 / 家户 / 教育改用字符串表；资源抽屉加粮食流入 / 流出；右下角语言切换按钮（中文 / EN） |
| Unity | `WeitianBootstrap.cs` | 启动语言：`-weitianLang en\|zh` 优先；带测试参数时用英文；否则中文 |
| Unity | `GuiTestBridge.cs`、`RuntimeSelfTest.cs` | 状态多报一行 `lang`；自检新增 3 项 |
| 工具 | `tools/u4_gui_test.ps1` | 新增可选参数 `-Lang zh`（默认不传，现有测试不变） |

## 中文界面：迁移范围与剩余

- 已迁移：
  - 顶栏下方三个入口；
  - 事件抽屉与全部事件条目；
  - 来访者面板；
  - 家户小传；
  - 人口抽屉的教育部分；
  - 资源抽屉新增的粮食流入 / 流出；
  - 岗位名与死因（只在上面这些面板里）。
- **未迁移**：旧 HUD 的硬编码英文，约 **520 处**（粗略统计，口径同 009 评估）：
  - `SettlementView` 185；
  - `PlayerHud` 135（其余部分）；
  - `ManagementController` 107；
  - `WorldView` 37；
  - `ResidentView` 26；
  - `RulesText` 25；
  - `SelectionController` 3。
  - 调试层 `DebugHud` 20 处不打算翻译。
  - 包括顶栏、Work 抽屉、选中面板、警告、开局面板、管理命令的提示条。
- 中文模式下的已知混排：
  - 管理命令的提示条（例如教育设置生效）仍是英文，因为 `PlayerHud` 按英文前缀过滤这些提示，迁移要一起改；
  - 选中居民面板第一行仍以 "Resident #编号" 开头，因为自检按这个前缀判断。

## 验收

| 项目 | 结果 |
|---|---|
| `dotnet test` | **1257/1257**（原 1244 个不变；新增 13 个：`I010DisplayNameTests` 5、`I010FoodFlowTests` 4、`I010UiTextTests` 4） |
| verify | PASS |
| Unity 构建 | Succeeded；构建 98,685,966 字节（011 为 98,660,366，+25,600） |
| Standalone 自检（英文） | **74/74**（原 71 + 新 3） |
| Editor Play Mode 自检（英文） | **74/74** |
| 真实点击 1280×720 / 1920×1080（英文） | **34/34**、**34/34** |
| 真实点击 1280×720 / 1920×1080（中文，`-Lang zh`） | **34/34**、**34/34** |
| StateHash | 与 011 完成时相同：世界摘要 `50AF8C4EE5A7358F`；存读档 `C9FB418B83AC15D3`；界面 vs 直接推进 `AB22002A64546F0F`；U4 存读档往返 `52C241D761A77C8E` |
| 重名率 | 100 个种子 × 编号 0–69：7000 人中 4 人与他人同名（0.06%）；2/100 个聚落出现重名 |

- 截图：`unity/Logs/i010/`
  - 中英文的事件、来访者、家户、教育面板，各两种分辨率；
  - 粮食流入 / 流出；
  - 011 画面对照（`selftest-overview-1920x1080.png`）。
