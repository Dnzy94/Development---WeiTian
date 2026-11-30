# U6 后续评估：中文界面、居民名字、承载力累计值（只读）

- 日期：2026-11-28（指令 009 阶段 1，补做 008 阶段 D）。
- 没有修改代码、参数或测试。

## 1. 中文界面

**现状**
- 没有本地化机制。玩家看到的文字都是代码里的英文字符串字面量。
- 粗略统计（排除注释和 `top.events` 一类的按钮编号）：

  | 文件 | 字符串数 |
  |---|---:|
  | `src/Colony.Runtime/SettlementView.cs` | 162 |
  | `unity/Assets/Scripts/UI/PlayerHud.cs` | 146 |
  | `src/Colony.Runtime/ManagementController.cs` | 96 |
  | `src/Colony.Runtime/WorldView.cs` | 34 |
  | `src/Colony.Runtime/EventFeedView.cs` | 32 |
  | `src/Colony.Runtime/ResidentView.cs` | 23 |
  | `src/Colony.Runtime/RulesText.cs` | 20 |
  | `unity/Assets/Scripts/Debug/DebugHud.cs`（调试层，可不翻译） | 20 |
  | `src/Colony.Runtime/HouseholdHistoryView.cs` | 15 |
  | `src/Colony.Runtime/VisitorView.cs` | 12 |
  | `unity/Assets/Scripts/Presentation/SelectionController.cs` | 3 |
  | **合计** | **约 560**（玩家可见约 540） |

  - 另有资源名（`StorageParamFile.ResourceName`，13 个）、岗位和工作点名（`WorldView.JobLabel / WorkplaceLabel`）。
  - 很多字符串是"文字 + 数字 + 文字"拼接，翻译时要改成带占位符的格式串（中文语序不同）。
- **测试依赖英文文字**：
  - 不少 dotnet 测试按英文断言，例如 `Contains("Order fuel")`、`"respiratory illness"`、`"Fuel order added"`；
  - 真点击脚本和自检按反馈文字前缀判断（例如 `StartsWith("Fuel order added")`）。
  - 改成中文默认后，这些断言要么改为检查字符串表的键，要么保持"测试用英文"。**按铁律，改测试断言需要 PM 同意**。

**字体（Unity IMGUI）**
- 现在用 IMGUI 的内置字体。它能不能显示中文，取决于 Unity 在 Windows 上的动态字体回退，**没有验证**。
- 方案：
  - 用 `Font.CreateDynamicFontFromOSFont("Microsoft YaHei", …)` 取系统字体：安装包不变大，但只适用于 Windows，换机器可能缺字；
  - 打包开源中文字体（例如思源黑体或 Noto Sans SC）：完整字体约 8–16 MB；只保留常用 3500–7000 字的子集约 2–4 MB（量级估计，没有实测）。
- **对构建的影响**：子集字体放进 `Assets/`，构建体积相应增加。
- **对真点击测试的影响**：中文字宽与英文不同，按钮宽度和行宽要重新检查。U5.1 已经出过"行太宽把按钮挤出可见区"的问题，真点击测试能发现这类问题。

**字符串表设计（建议）**
- `content/strings.zh.json`（默认）+ `strings.en.json`（回退），键如 `"warning.fuel_winter.title"`。
- 带参数的条目用 `{0}` 占位。缺键时回退英文，并在调试层计数。
- Runtime 读模型只产出键和参数，由 UI 层翻译。这样 Runtime 的单元测试可以断言键，而不是文字。

**规模与风险**
- 规模：**M–L**。约 560 处字符串，加上格式串改写、字体、测试断言迁移。
- 风险：
  - 测试大量按英文断言；
  - 字宽变化导致布局问题；
  - 字体授权：要选开源可再分发的字体。
- 建议分两步：
  1. 先建字符串表机制，把新面板（U6）迁过去（S–M）；
  2. 再迁旧 HUD（M）。

## 2. 居民名字（仅显示层）

**做法**：`DisplayName(seed, personId)` 是纯函数，用固定的哈希（例如 FNV-1a 或 SplitMix64，**不用** `System.Random`，也不用 Core 的 RNG 流，以免误占随机序列），从姓氏表和名字表里挑字。

- **不进 Core 状态、不进 StateHash、不进存档**。读档后，同一个种子、同一个编号得到同样的名字。种子在存档里。
- 新生儿、落户者也有编号，所以同样有名字。

**ADR 里怎么写**（建议放进 ADR-0044 或新 ADR）
- 名字是**显示用标签，不是 Core 证实的事实**：
  - Core 不知道名字，事件、记忆、规范里都没有名字；
  - 两个居民可能同名（概率低，但不保证唯一）；
  - 界面在需要精确指代时同时显示编号（例如"王秀英（#12）"）。
- 不允许任何玩法逻辑读取名字。

**名字库**（假设中文）
- 姓氏约 100 个单字常见姓（约 100 字）；名约 150–200 个常用字，名字 1–2 字。
- 组合数约 100 × 200 × 200 ≈ 400 万。一局最多约 60–70 人（人员表上限），同名的概率很低。
- 总计约 300 个汉字，字体子集要包含它们。
- Core 有没有性别字段、名字要不要分性别，**没有核实**。不分性别更安全。

**规模与风险**
- 规模：**S**（纯函数 + 字表 + 界面替换"Resident #n"）。
- 风险：低。同名需要显示编号来消歧；在中文界面之前上线时，英文界面里显示拼音或汉字要看字体。
- **对测试的影响**：不改 Core，现有测试不受影响。新增测试：确定性（同种子、同编号得到同名）、读档后相同、不同种子不同、只用表内字符。

## 3. 承载力提示的实现路径

**核实结果**
- **不能**完全由现有 Player 层或事件数据推出：
  - `StoragePlayerView` 只有库存档位，没有精确数量，也没有每日账本；
  - 编年史事件（收获没有事件；出生、死亡等）不带数量；
  - `NeedsPlayerView.SettlementFoodDemand` 是当天需求，不是实际消耗；
  - 每块田的上次收成只在 Oracle。
- **但不需要新增状态**：
  - Core 的 `ResourceModel` 已经保存每种资源的累计流入 `_produced` 和累计流出 `_consumed`（`Produced(kind)` / `Consumed(kind)`）；
  - 它们本来就在存档里（`ResourceModel.Serialize` 读写这两个数组），也已经进 StateHash（`Digest` 用同一个序列化）。
  - 所以只需要**新增一个只读的 Player 取值方法**（例如在 `ObservableFactsPlayerView` 里加 `FoodInTotal` / `FoodOutTotal`，按整单位返回 int）。
  - **不改状态、不改存档、不改 StateHash**，现有测试和夹具都不受影响（与 007 的新视图同理）。
- **"去年"的算法**：
  - Runtime 在每年第 1 天记下累计值，下一年第 1 天相减；
  - 读档后，到下一个年初之前只能显示"今年至今"；"去年"要等过了一个年初才有。
  - 如果希望读档后立刻有"去年"，就要把年初快照写进 Runtime 存档信封，或者由 Core 记录，那属于新增状态，需要 PM 决定。
- **注意标签**：
  - 流入除了收获，还包括交易、远征带回的量；
  - 流出除了吃掉，还包括腐败、腌制原料、播种取种子（种子是另一种资源，不算在食物里）。
  - 应写成"去年食物流入 / 流出"，不能写成"收获 / 吃掉"。
- **替代方案**（不加任何 Core 接口）："Runtime 自己按每日库存差分累计"**行不通**，因为 Player 层没有精确库存。只能退回用 Oracle，而新代码禁止新增 Oracle 引用。
- **规模**：**S**（Core 只读方法 1 个 + Runtime 读模型 + 资源面板一行）。风险：低。
