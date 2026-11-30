# ADR-0042 U4 Player Control & Workforce Management

## 状态

- **dotnet**：`dotnet test` 1183/1183 PASS（U3 基线 1152 + U4 新增 31 项），`verify` PASS。
- **政策实验**：7 个场景 × 100 个种子 × 5 年，共 700 次运行，已完成（见第八节）。
- **Unity 6000.6.11f1**（用户重新登录 Unity 之后执行）：

  | 项目 | 结果 |
  |---|---|
  | Editor 编译（batchmode 构建时编译全部脚本） | 无错误 |
  | Editor Play Mode 自检（图形界面 Editor，平台 WindowsEditor） | **55/55 PASS** |
  | Windows Standalone 构建 | Succeeded |
  | Standalone 自检（U0–U4，UI 回调测试，平台 WindowsPlayer） | **55/55 PASS**（U0–U3 共 44 项 + U4 共 11 项） |
  | 真实点击测试（`tools/u4_gui_test.ps1`，操作系统鼠标 / 键盘事件，1280×720 / 1600×900 / 1920×1080） | **每个分辨率 16/16 PASS** |

- 真实点击测试第一次在 1920×1080 下有 8 项失败。原因是测试用的按钮位置登记有误：`GUIUtility.GUIToScreenRect` 在"区域 + 滚动视图 + 1.2 倍缩放矩阵"嵌套时算错了位置，游戏本身的点击没有问题。改成自己换算后，三种分辨率都通过。
- U4 完成。

## 一、只读检查结论（可复用的现有机制）

- **Core 现有命令**（都进存档和 StateHash）：
  - 31 `SetQuota`：目标人数；
  - 32 `SetPriority`：数值优先级 1–100，数值小的先补缺；
  - 33 `WorkshopOrder`：工坊订单；
  - 34 `SetEducationPolicy`：教育政策。
- **每日调整**（`WorkforceModel.AdjustDay`，每天第一个 tick、劳动力系统里执行）：
  1. 释放不合格的人：不适合劳动、被留作照料、技能不够。
  2. 释放超出配额的人：效用最低的先走。
  3. 按优先级次序补缺：只从**空闲**且合格的人里挑，按效用、距离、编号选人，每天最多 `MaxMovesPerDay` 人。
  - **优先级只决定空缺的补人次序，从不从其他行业抢人。**
- **教育政策的优先级和岗位优先级在同一个刻度上比较**（S6 规则）：岗位优先级小于教育优先级的在岗者受保护，不会被抽去授课。
- **劳动力、工坊、农业都只在每天第一个 tick 读取设置**，命令在下一次 `Step` 开头执行。所以玩家设置在下一个模拟日开始时生效；换岗发生在当天结算末尾，第二天开始干活。

## 二、Core 修改（只增加，不改变默认语义）

- **工作点暂停（新增命令 52 `SetWorksitePausedCommand`）**：
  - 暂停状态存在 `WorkforceModel` 的位图里，进存档和 StateHash。
  - 装配期用 `WorkforceSystem.EnableWorksiteControl()` 接入。存档指纹会混入 `U4MG` 标记，缺少这个字段的旧存档会被明确拒绝。
  - 不接入时，行为和存档布局与 U3 逐字节相同。
- **暂停与目标人数是分开的**：玩家的配额 `Quota` 不变，只有每日调整用的 `EffectiveQuota` 为 0。恢复后按原来的目标补缺。
- **工坊**（`WorkshopModel.SetJobPaused` 运行时接线）：
  - 暂停岗位的订单记为 `StatusPaused`：不开工、不扣原料、不推进、不产出、不记实践、不记短缺、不累计受阻天数，所以不会超时被取消。
  - 恢复后：没开工的订单照常检查原料、开工时扣一次原料；已开工的订单从原进度继续，不重复扣原料。
- **农业**：农场暂停时 `FarmLabor` 为 0，所以没有农事劳动，也就没有农事实践。作物的自然变化照现有规则进行。
- **技能、学徒、创新**：都只认真实工作，即当天开工的班组和真实被消耗的农事劳动。暂停期间没有真实工作，所以这三者都没有进度。
- **执行顺序**：工坊 → 劳动力（暂停当天就释放工人）→ 教育。被释放的人不会再拿到这个岗位的 S6 做工进度。
- **其他新增**：
  - `Simulation.PendingCommandCount` / `PendingCommandAt`：只读，供 Runtime 显示"待执行"。
  - `SettlementFactory.Create(..., worksiteControl, ...)`：对照用重载。
  - `ScenarioRunner` 加一个只读的 afterStep 重载，供实验统计。
  - `CommandPlan.SetWorksitePaused`。
  - `WorkforceOracleView` 新增 `IsPaused`、`EffectiveQuota`、`MinSkill`、`MaxMovesPerDay`、`WorksiteControl`。
  - 玩家视图的公开成员没有变：有守卫测试锁定它。
- 游戏和实验用的生产链都接入暂停。

## 三、Runtime：`ManagementController`（最小命令接口）

```
玩家输入 → 校验（非法即拒绝并说明原因；与当前设置相同则不提交；Core 队列已有 64 条管理命令时拒绝）
        → 现有 Core 命令进入 Core 自己的待处理队列（进存档）
        → 下一次 Step 开头由 Core 执行（FIFO，同一 tick 的多条命令按提交顺序）
        → 劳动力 / 工坊 / 农业在下一个模拟日开始时读取
```

- **"待执行"状态直接从 Core 队列读出**，Runtime 不另存副本。读档后，存档里的待执行命令照样显示为 Pending。
- **生命周期**（`CommandRecord`）：
  - Pending：在 Core 队列里；
  - Applied：Core 里的值等于提交的值；
  - Rejected：Core 里的值不等于提交的值；
  - Superseded：同一 tick 又改了同一项设置，前一条被后一条覆盖。
- **玩家看到的设置与已生效设置分开提供**：`Target` 对 `AppliedTarget`，`Tier` 对 `AppliedTier`，`Paused` 对 `AppliedPaused`。界面同时显示两者，不把待执行的值当作已生效。
- **反馈文案**：
  - `… target change pending: n — effective next game day.`
  - `Farming target updated: n.`
  - `… priority updated: Critical. No additional qualified workers are currently available.`
  - `…: worksite paused. Workers are released to other jobs.`
  - `…: worksite resumed. No available qualified workers. Reduce another job's target to free workers.`
  - `Invalid command: …`
- **四档优先级**（Critical / High / Normal / Low）映射到 Core 数值：`10 + d`、`20 + d`、`30 + d`、`40 + d`，d 为 `content/workforce.json` 的默认优先级（1–6），所以同一档内保持默认次序。
  - 默认数值 1–9 显示为 Normal。
  - 第一次设置档位时，其余仍是默认数值的岗位一并改成 `30 + d`，教育政策的优先级同步 +30（3 → 33）。
  - 测试逐日验证：这样改写后，岗位、授课、听课、资源、技能、生产都与默认完全相同。
  - 修正前只平移岗位数值，授课天数曾从 27 变成 162。
  - 有意保留的效果：把某行业调到 Low（例如农业 41 > 33）后，该行业的工人可以被安排授课。这符合 S6 的语义，有测试覆盖。

## 四、Unity（已编译，在 Editor Play Mode、独立版、真实点击三种方式下都验证过）

- **Work 抽屉**（`PlayerHud`）：
  - 顶部是 WORKFORCE 标题、优先级说明（`Priority affects the order in which vacancies are filled. It does not automatically take workers from other active jobs.`），以及劳力概况：适合劳动、在岗、空闲、照料家人。
  - 每个 Core 岗位一块：
    - 名称、`Workers 实际 / 已生效目标`；有待执行的值时显示 `→ n pending`；`Site` 按钮；
    - Critical / High / Normal / Low 四个按钮：当前档高亮，待执行的档用另一种颜色；`− 目标 +`；
    - Pending 说明、暂停说明或缺员说明。
  - 下方是 WORKSITES 列表：名称（点击即选中并移动相机）、真实状态（Paused / Active / Waiting for inputs / Not working）、Pause / Resume 按钮。
- **选中工作点的右侧面板**：
  - 显示 Workers、Target（暂停时注明 kept while paused; effective quota 0）、Priority、Status、配方、订单。
  - 底部是 `Pause Work` / `Resume Work` 按钮，待执行时注明 pending。
- **反馈**：屏幕底部最多同时显示 3 条，每条约 4.5 秒后消失。
- **测试支持**：
  - `GuiTestBridge`：只在 `-weitianGuiTest <目录>` 时启用，只报告状态和按钮的屏幕位置，按请求截图，不替测试操作游戏。
  - `tools/u4_gui_test.ps1`：用操作系统的鼠标和键盘事件执行任务书第 12 节的流程。
  - `RuntimeSelfTest.RunU4`：UI 回调测试，调用的是按钮点击时执行的同一个方法。
  - `WeitianEditorTools.PlayModeSelfTest`：Editor Play Mode 自检入口。

## 五、存读档

- 存档包含：配额、数值优先级、暂停位图（新）、教育政策、工坊订单，以及 **Core 待处理队列里的命令**。
- 测试覆盖的流程：
  1. 改农业目标、伐木优先级，暂停采石场，然后存档；
  2. 继续运行 30 天，再改其他设置；
  3. 读档，确认全部恢复；
  4. 继续运行 50 天，结果与"同一存档读出后运行 50 天"的对照完全相同（StateHash 和社会结果）；
  5. 另外验证：在 Pending 状态下存档，读档后仍显示 Pending，并在下一次 Step 执行。

## 六、确定性与回放

- **测试脚本**：
  1. 农业目标 8、伐木 Low、暂停采石；
  2. 运行 30 天；
  3. 恢复采石、农业 Critical；
  4. 运行 70 天。
- **对比方式**：
  - 两次直接推进；
  - 一次用不均匀帧间隔、在 ×1 / ×2 / 暂停 / ×5 / ×10 之间切换的帧驱动；
  - `ReplayRunner` 按命令日志回放。
- **结果**：四种方式的 tick、人口、资源、岗位、生产和 StateHash 全部相同；命令日志里暂停和恢复各只有一条。
- 读取视图、提示和 UI 状态都不改变 StateHash。

## 七、测试（新增 31 项）

### `U4ManagementTests`（20 项）

- 初始目标、改目标、非法目标、实际人数不超过合格劳力、资格与年龄限制、优先级生效、档位编码不改变默认分配；
- 换岗、目标无法满足时的说明；
- 全部暂停时无生产、无原料消耗、无真实工作、无创新；暂停订单不超时；恢复；
- 缺料显示与真实开工一致；
- 下一天生效、游戏暂停不推进、重复提交不重复、多命令顺序、存读档、StateHash 反映政策、帧率无关与回放；
- 旧链路不接受命令 52。

### `U4IntegrationTests`（11 项）

- **默认政策等价于 U3**：接入暂停但不使用时，3 个种子 × 2 年逐日比对，以下内容与 U3 链路完全相同：每个人的岗位、健康、各技能、授课 / 听课 / 师傅、资格，各资源、工坊批次、毕业、书、创新。
- **教育回归**：档位编码不改变授课、听课和结果；农业 Low 时农民可授课（预期差异）。
- **暂停与目标**：暂停保留目标、恢复用原目标；暂停一个工作点不影响无关行业；优先级不抢走其他行业的在岗者。
- **命令生命周期**：Pending → Applied、Superseded、Invalid、队列上限。
- **存读档与回放**：Pending 命令跨存读档；存读档完整流程；命令脚本回放加速度与帧率无关；读视图不改 StateHash。

## 八、政策实验：100 个种子 × 5 年

- **命令**：

  ```
  dotnet run -c Release --project src/Colony.Harness -- u4policies --seeds 1-100 --years 5 --csv docs/audit/u4-policy-100x5.csv --md docs/audit/u4-policy-100x5-summary.md
  ```

- **输出**：逐种子 CSV 是 `docs/audit/u4-policy-100x5.csv`，每个场景的 Mean / Median / Min / Max 和聚落计数见 `docs/audit/u4-policy-100x5-summary.md`。
- **场景差异只来自第 0 天的玩家命令**：经正常命令路径执行，全部被接受、全部执行。

| 场景 | 命令 | 期末人口均值 | 死亡均值 | 食物短缺聚落 | 燃料短缺聚落 | 人口下降聚落 | 崩溃 |
|---|---|---|---|---|---|---|---|
| A 默认 | 无 | 24.1 | 4.5 | 1 | 12 | 40 | 1 |
| B 食物优先 | 农业 Critical、烹饪 High | 23.8 | 4.8 | 1 | 17 | 41 | 1 |
| C 伐木优先 | 伐木 Critical | 24.4 | 4.3 | 1 | **8** | 41 | 1 |
| D 减少非必要 | 采石 2→1、纺织 2→1 | 24.3 | 4.4 | 1 | 9 | 41 | 1 |
| E 暂停工作点 | 暂停采石场 | 24.2 | 4.4 | 1 | 8 | 41 | 1 |
| F 提高农业目标 | 农业 6→9 | **22.7** | **5.8** | 1 | **28** | **48** | 1 |
| G 提高伐木目标 | 伐木 3→5 | 24.3 | 4.3 | 1 | 8 | 40 | **0** |

### 解读

- **D、E 确实改变了劳动力和生产**：
  - 采石人数降到 0.5 / 0.0；
  - "目标未达成岗位·天"减少 1037 / 1467，"Idle 均值"下降；
  - 木板产出减少 6.5，因为工具配方需要石料。
  - 释放出的人流向农业和伐木。
- **B 对食物几乎没有影响**：农业在默认里就排第一，提为 Critical 只是保持第一。但烹饪升到 High 后排到了伐木前面，燃料短缺聚落从 12 增加到 17。这是"优先级只影响补缺次序"的直接后果。
- **C 改善燃料**：燃料短缺聚落 12 → 8，燃料短缺天数 −8.2。
- **F 是这次实验里唯一明显的"死亡螺旋"倾向**：
  - 燃料短缺聚落 12 → 28，人口下降 40 → 48，死亡 +1.3。
  - 原因：农业的补缺次序在伐木前面，多出的 3 个农业空缺先吃掉空闲劳力；Core 从不把人还给别的行业，伐木因此长期缺员，冬季燃料不足。
  - 分类：**玩家政策的合理后果 + 现有模型（不抢人、没有自动平衡）**，不是实现错误。
  - 界面里，伐木行会显示 `Cannot fulfil target … Reduce another job's target to free workers.`。
- **G 提高伐木目标**：唯一一个 0 崩溃的场景，但木板库存下降，"目标未达成岗位·天"增加 1520。
- **所有场景共有的情况**：
  - 种子 1–100 里有 1 个聚落在每个场景都崩溃，默认政策下也一样，说明是初始条件和校准问题，不是政策造成的。
  - 学徒技能增益在全部 700 次运行（含默认）中都是 0，是 S11.4 原有的情况，不是 U4 引入的。

### 默认对照的范围

我没有历史 U3 的逐日数据文件。"默认政策与 U3 一致"的证据来自同一份代码里的对照：接入暂停但不使用，与不接入暂停（即 U3 链路）比较，3 个种子 × 2 年逐日完全相同（测试 `DefaultPolicy_WithWorksiteControlOn_BehavesExactlyLikeTheU3Chain_EveryDay`）。没有和其他历史运行逐日比对。

## 九、已知问题

### Must Fix Now

- 无。

### 界面小问题（不影响功能）

- 鼠标停在按钮上时出现的悬停提示，可能盖住右侧面板的标题（1080p 截图里可见）。
- Work 抽屉在 720p 下需要滚动才能看到 WORKSITES 列表。

### 截图

- 自检截图在 `unity/Logs/u4/`：
  1. `1-workforce-panel.png`
  2. `2-target-pending.png`
  3. `3-priority.png`
  4. `4-paused-worksite.png`
  5. `5-resumed-production.png`
  6. `6-no-qualified-workers.png`
  7. `7-after-load.png`
- 真实点击测试截图在 `unity/Logs/u4/gui-1280x720/`、`gui-1600x900/`、`gui-1920x1080/`，每个目录里是 `gui-1`…`gui-7` 共 7 张，外加 `gui-test-result.txt`。
- 全部使用正常游戏参数，没有为了截图修改内容参数。

### Known Calibration（Provisional，未冻结）

- 默认目标人数合计 16，适合劳动的成人约 11 人，所以长期存在"目标未达成"。
- 1 个种子在所有场景都崩溃。
- 提高农业目标会挤压伐木，冬季燃料变得脆弱（F）。
- 学徒技能增益恒为 0，需要在 Alpha 准备时检查 S11.4 的参数。
- 四档的数值间隔 10、教育优先级平移 +30、待执行命令上限 64、反馈显示 4.5 秒，都是 Provisional。

### Model Limitation

- **恢复工作点不保证马上有人**：暂停期间放出的人会被其他行业补走，恢复后只能从空闲劳力里补人。
- **优先级不抢人**：只决定空缺的补人次序。没有空闲合格劳力时目标无法满足，玩家需要降低别的行业目标来腾出人手。界面会说明原因。
- 岗位名称来自表现层翻译表，Core 只有岗位编号。
- 教育政策本身不在 U4 界面里，只在档位编码时同步平移它的优先级。

### Future Architecture

- 命令生命周期是轻量记录（最多 32 条），不是通用事件系统。
- 如果以后要"自动平衡劳力"或"从低优先级行业抢人"，需要改动 S6 的分配语义，应另开设计讨论。
