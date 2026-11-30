# 《圩田》Unity 项目（U0 Runtime + U1 World + U2 Residents + U3 Player UI + U4 Management）

> **U4 状态**：Work 抽屉（目标人数 − / +、四档优先级、工作点 Pause / Resume、Pending 与已生效分开显示、缺员原因）已完成。
> - Editor Play Mode 自检 55/55 PASS；
> - Standalone 自检 55/55 PASS；
> - 真实点击测试在 1280×720、1600×900、1920×1080 下各 16/16 PASS。
>
> 见 ADR-0042。

## U5 New Settlement（开局规模）
- 启动时弹出 New Settlement 面板：Easy 15 / Normal 25（默认）/ Hard 35。人数、标签和说明都从 `content/start_presets.json` 读取，界面里没有写死。
- 右下角 "New Settlement" 按钮可以随时开一局新游戏；"Keep current game" 关闭面板。
- 命令行 `-weitianPreset easy|normal|hard|legacy` 可以直接指定开局；自检时不弹出面板。

## U10 画面第三轮（指令 014）
- 第三方素材在 `Assets/ThirdParty/`（Quaternius MegaKit 与 Kenney Game Icons，都是 CC0；授权文件在各自文件夹里，汇总见 `docs/ASSET_LICENSES.md`）。
- 改了素材或导入设置后，用菜单 Weitian > Build MegaKit Materials 重新生成材质（需要用过一次才有 `MedievalMats`）。
- `WeitianVisual.json` 新增 `models`、`props`、`dirtRing` 三节（Provisional）；`models.enabled = false` 回退到 012 的方块建筑。
- 测试工具：`-weitianVisualCapture <目录> -weitianCaptureClose [-weitianCaptureDays 30,120,210,300]` 截各季近景（含选中描边）。

## U9 画面第二轮（指令 012）
- 参数都在 `Assets/Resources/WeitianVisual.json`，新增 `lod`、`shadows`、`edge`、`smoke`、`glow` 五节，标为 Provisional。改代码默认值后，用菜单 Weitian > Write Visual Config Defaults 重新生成。
- 相机高于 `shadows.offAboveHeight`（200 m）时关闭实时阴影，改用烘进地面贴图的阴影。
- 测试工具（只在命令行参数下启用）：
  - `-weitianVisualCapture <目录> -weitianPerfBreakdown`：逐类关闭显示，量出每一类的帧耗；
  - `-weitianVisualCapture <目录> -weitianCaptureFuelOut`：用玩家命令暂停林业，等燃料耗尽后截"有燃料 / 无燃料"两组图。
- 新着色器 `Assets/Resources/WeitianFoliage.shader`（自写，顶点色调色板），所有装饰树和远景林冠共用。

## 010 语言、名字、粮食流入 / 流出
- 构建默认中文。右下角"中文 / EN"按钮切换语言（目前只翻译了事件、来访者、家户、教育四块，以及粮食流入 / 流出）。
- 命令行 `-weitianLang en|zh` 指定语言；带 `-weitianSelfTest`、`-weitianGuiTest`、`-weitianVisualCapture` 时默认英文，现有测试不变。
- 真实点击可以用中文界面跑：`tools\u4_gui_test.ps1 -Width 1280 -Height 720 -Lang zh`，结果在 `unity\Logs\u4\gui-1280x720-zh`。
- 居民名字是显示标签（种子 + 编号），界面写成"名字（#编号）"。
- 自检共 74 项；真实点击共 34 项。

## U8 画面与界面（指令 011）
- 视觉数值都在 `Assets/Resources/WeitianVisual.json`：四季色板、森林密度、雾、阴影、界面颜色、字体。改完重新进 Play 即生效，不用改代码。
- 菜单 `Weitian/Write Visual Config Defaults` 用代码默认值重写这个文件（会覆盖手改的内容）。
- 字体用操作系统字体（`ui.fontNames` / `ui.titleFontNames`，按顺序回退），不打包字体文件。
- 截图与测帧率：`Weitian.exe -weitianVisualCapture <绝对路径目录> -weitianCaptureTag <名字>`（默认关闭垂直同步；加 `-weitianCaptureKeepVsync` 按游戏默认设置测）。
- 自检共 71 项；真实点击共 34 项。

## 009 教育设置
- 人口抽屉的 EDUCATION 部分：显示哪些岗位受保护（不会被选为教师），可以用 `Fewer protected` / `More protected` 调整。只改教育优先级（命令 34），下一游戏日生效。
- 同时显示资格获得人数和书的数量。

## U6-B 事件流、来访者、家户小传
- 顶栏下方居中有三个入口：
  - `Events`：事件抽屉。新的在前；生病 / 康复与规范按周合并；需要注意的条目高亮，按钮上显示新增条数；不会自动弹窗。
  - `Visitors n`：等待决定的来访群。只能"Turn away / Wait 10 d / Host 7 d"，没有接纳。
  - `Households`：家户小传，可以翻页；已故成员可点 "Look into cause"，调查死因。
- 选中房屋时，面板上有 "Household history"。
- 冬前提示（Prepare fuel for winter）卡片右上角的 x 可关闭到下个秋季。
- 自检共 69 项；真实点击共 30 项。

## U5.1 燃料订单
- 选中伐木营地（Logging camp）后，面板上有 `Order fuel (+30)`：额外下一张烧柴单（30 批，每批 3 木材 → 4 燃料）。Work 抽屉的 Logging camp 下方也有同样的按钮。下一游戏日生效；同一时间只能有一张在等待。
- 秋天燃料储备偏少时，出现 "Prepare fuel for winter"。燃料警告会写明库存、已排订单、按昨天速度还能撑几天，以及烧柴单是否在等木材。
- 自检新增 3 项（共 64 项）；真实点击测试新增 "click Order fuel"（共 20 项）。

## U5 补充的界面信息（只用 Core 已有的数据）
- **即时警告**：农业或伐木 0 人、或工作点被暂停时，立即出现 "Farming has stopped" / "Wood and fuel work has stopped"（`content/ui.json` 的 `warning.unstaffed_critical`）。
- **人口**：人口面板和人口下降警告显示死因（寒冷、营养不良、衰老……）。
- **资源**：资源的悬停提示按 Core 账本分项显示上一日流水（吃掉、取暖、腐败、做原料、收获……）。
- **工作点状态**：新增 "Not working (no orders)"。
- **选中居民**：附上他所在工作点的状态。
- **点选修复**：点击正在走动的居民不再点空（`Physics.SyncTransforms`）。

## U4 玩家管理（Work 抽屉）
- 顶栏 `Work` 打开 WORKFORCE。每个岗位显示：
  - `Workers 实际 / 已生效目标`；待执行时另显示 `→ n pending`；
  - 四档优先级按钮；
  - `− 目标 +`；
  - `Site` 按钮：选中该工作点，并把相机移过去。
- 优先级的含义：**Priority affects the order in which vacancies are filled. It does not automatically take workers from other active jobs.**
- 目标无法满足时提示：**No available qualified workers. Reduce another job's target to free workers.**
- 选中工作点后，右侧面板有 `Pause Work` / `Resume Work`。暂停不改目标人数，工人被释放到其他行业；恢复后只从空闲劳力里补人。
- 所有改动在**下一个模拟日开始时生效**。游戏暂停时只排队，不会生效。

## U4 验证（需要有效的 Unity 登录授权；batchmode 构建同样需要）
```
"C:\Program Files\Unity 6000.6.11f1\Editor\Unity.exe" -batchmode -quit -projectPath unity -executeMethod Weitian.Unity.Editor.WeitianEditorTools.BuildWindows -logFile unity/Logs/u4-build.log
unity\Builds\Windows\Weitian.exe -screen-fullscreen 0 -screen-width 1280 -screen-height 720 -weitianSelfTest -weitianSelfTestLog unity/Logs/u4-selftest.log
powershell -ExecutionPolicy Bypass -File tools\u4_gui_test.ps1 -Width 1280 -Height 720
```
- 第 2 步是自检，属于 UI 回调测试：调用的是按钮点击时执行的同一个方法。截图输出到 `unity/Logs/u4/`。
- 第 3 步是真实点击测试：用操作系统的鼠标和键盘事件点击独立版窗口。结果与截图输出到 `unity/Logs/u4/gui-1280x720/`。运行期间不要动鼠标。
- Editor Play Mode 自检（非 batchmode）：

  ```
  Unity.exe -projectPath unity -executeMethod Weitian.Unity.Editor.WeitianEditorTools.PlayModeSelfTest -weitianSelfTest -weitianSelfTestLog unity/Logs/u4-editor-selftest.log
  ```

最小 Unity 6 项目：由 Unity 驱动现有确定性 Core。**没有美术、没有新游戏规则**，包括：
- Runtime 与游戏时钟；
- 玩家信息界面与调试层；
- 占位世界与居民；
- 俯视相机。

> 状态：U0–U3 均已在 Unity 6000.6.11f1 中编译、构建 Windows Standalone（Mono），并实机运行自检 RESULT: PASS（见 ADR-0038–0041）。
>
> **U3**：正式玩家 HUD。
> - 顶栏：日期与季节、人口、food / fuel / timber 及上一日变化、速度按钮；
> - 警告卡片；
> - 左侧 Resources / Population / Work 抽屉；
> - 右侧选中面板。
>
> 调试信息（tick、StateHash 等）用 F3 打开。U3 只能查看、选择、暂停、调速，没有管理操作。
>
> **U2**：每个 Core 在世居民一个小人，躯干颜色表示状态：
> - 橙：Working；
> - 灰：Idle；
> - 紫：Teacher；
> - 青：Apprentice；
> - 蓝：Student；
> - 黄：Child。
>
> 一天内按当天进度往返工作点，暂停时冻结。
>
> **U1**：世界按 Core 的 32×32（每格 50 米）地图渲染。

## 打开
1. Unity Hub → Add project from disk → 选择本目录 `unity/`，用 Unity 6（6000.x）打开。首次打开会生成 `ProjectSettings/` 和 `Library/`。
   包管理器从 `Packages/manifest.json` 读取本地包 `com.colony.core`、`com.colony.io`、`com.colony.runtime`（`../../src/...`）以及 Newtonsoft。
2. 等待编译，Console 不应有红色错误。
3. 打开任意场景（默认空场景即可）点 Play：`WeitianBootstrap` 会自动搭建 Runtime、世界、居民、玩家 HUD、调试层和相机。
4. 可选：菜单 `Weitian > Create U0 Scene` 保存 `Assets/Scenes/U0.unity` 并加入构建。构建前会自动把仓库的 `content/`（含 `ui.json`）复制到 `StreamingAssets/content`。

## 操作
- **时间**：Space 暂停/恢复，0 暂停，1 ×1，2 ×2，5 ×5，4 ×10。顶栏按钮 `II ×1 ×2 ×5 ×10` 与这些键走同一个入口（`TimeControls`）。
- **界面**：
  - 顶栏 `Population` 打开人口面板，`Resources` 打开全部资源，`Work` 打开岗位与生产点；再点一次关闭。
  - 人口面板里的 Idle 名单可以点击，点击即选中该居民。
- **选择**：左键点选居民、房屋、仓库、工坊、农田、森林或地面。点在 UI 面板上不会选到世界。Esc 关闭。
- **相机**：WASD / 方向键平移，滚轮缩放（高度 8–1100 米）。
- **存读档**：F5 存档，F9 读档（使用现有 Core 存档格式，内存中保存一份）。
- **调试层**：F3 显示/隐藏 tick、StateHash、耗时、摘要。
- **阈值**：警告阈值和主 HUD 资源在 `content/ui.json`，只属于表现层（Provisional）。

## 手动验证清单
1. 启动后，顶栏应显示 `Year 1 · Day 1 · Spring`、`Population`、food / fuel / timber 和 `PAUSED`。
2. 点 ×1：Day 增加（约每 2.33 秒一天）。
3. 点 `II` 或按 Space：Day 不再增加。按 F3，StateHash 不变。
4. 依次按 ×2 / ×5 / ×10：推进明显变快。
5. 点一个居民、房屋、工坊、农田、仓库：右侧面板显示对应的 Core 数据。
6. 按 F5，继续运行，再按 F9：页脚提示 `Loaded OK`，tick 与 StateHash 回到存档时的值（F3 中可见）。

## 命令行构建与自检
```
"C:\Program Files\Unity 6000.6.11f1\Editor\Unity.exe" -batchmode -quit -projectPath unity -executeMethod Weitian.Unity.Editor.WeitianEditorTools.BuildWindows -logFile unity/Logs/u3-build.log
unity\Builds\Windows\Weitian.exe -screen-fullscreen 0 -screen-width 1280 -screen-height 720 -weitianSelfTest -weitianSelfTestLog unity/Logs/u3-selftest.log
```
自检约 50 秒后自动退出，结果写入日志。截图与日志同名，后缀如下：
- `-overview`、`-settlement`、`-residents`、`-selected`；
- `-hud`、`-hud-resident`、`-hud-storage`、`-hud-warning`。

## 边界
- 规则全部在 Core。Unity 只把现实经过的时间（整数微秒）交给 `Colony.Runtime.GameSession`，由整数时钟决定推进几个 Core tick。
- 数据流：Core Step → `ResidentView` / `SettlementView`（每个 tick 最多重算一次）→ `PlayerHud` 每帧只画视图模型。UI 不写 Core。
- 新游戏从暂停开始。×1 时一游戏日约 2.33 真实秒（`content/pacing.json` 的 EarlySecondsPerYear = 840）。
- 输入读 IMGUI 事件，与旧输入系统、新 Input System 都兼容。
