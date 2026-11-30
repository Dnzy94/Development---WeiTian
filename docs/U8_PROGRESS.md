# U8 进度：画面与界面第一版（Foundation 风格方向）

- 日期：2026-11-28（指令 011）。
- 视觉规格、现状盘点、素材方案：见 `docs/U8_VISUAL_DIRECTION.md`。
- 本指令只改显示层。Core、Runtime、content、测试断言、Core 空间数据都没有改。没有下载任何东西。

## 一、改了哪些文件

| 文件 | 新 / 改 | 内容 |
|---|---|---|
| `unity/Assets/Scripts/Presentation/VisualConfig.cs` | 新 | 视觉配置：四季色板、森林密度、界面颜色与字体、雾、阴影。从 `Resources/WeitianVisual.json` 读取，缺字段时用默认值 |
| `unity/Assets/Scripts/Presentation/VisualMeshes.cs` | 新 | 程序网格：二十面体树冠、坡屋顶、Chaikin 平滑、合并网格构建器 |
| `unity/Assets/Scripts/Presentation/WorldRenderer.cs` | 重写 | 对外接口不变（`World`、`ObjectCount`、`TreeCount`、`CellSize`、`Build`、`CellCenter`、`ObjectPosition`、`CellAt`），新增 `DecorTreeCount`、`ShownSeason`、`WindowsLit`。内容见下 |
| `unity/Assets/Scripts/UI/PlayerHud.cs` | 改 | 皮肤（颜色与字体来自配置）、横幅、事件换行；`UiFontName` / `UiFontHasCjk` 两个只读属性 |
| `unity/Assets/Scripts/Debug/VisualCapture.cs` | 新 | 测试工具：四季 × 两个视角截图，并测帧率。只有带 `-weitianVisualCapture <目录>` 时才启用 |
| `unity/Assets/Scripts/Runtime/WeitianBootstrap.cs` | 改 | 一行：带上述参数时挂上 `VisualCapture` |
| `unity/Assets/Scripts/Debug/RuntimeSelfTest.cs` | 改（只加） | 新增 1 项检查：界面字体来自配置，并报告能否显示"圩" |
| `unity/Assets/Scripts/Editor/WeitianEditorTools.cs` | 改 | 生成 `Resources/WeitianUnlit.mat` 与 `WeitianVisual.json`；菜单 `Weitian/Write Visual Config Defaults` |
| `unity/ProjectSettings/GraphicsSettings.asset` | 改 | `m_FogStripping: 1`，让构建保留雾的着色器变体 |
| `unity/Assets/Resources/WeitianVisual.json`、`WeitianUnlit.mat` | 新（生成） | 可编辑的视觉配置；窗户用的无光照材质 |

- 改动前的备份在会话临时目录 `scratchpad/backup-011`，仓库外。

### WorldRenderer 的内容

- **地面**：
  - 16 px/格的贴图；
  - 格子颜色双线性插值，再加两层值噪声（粗噪声格距 8 px，权重 0.55；细噪声 0.45）；
  - 水与岸用平滑过渡（自写的 smoothstep；注意 Unity 的 `Mathf.SmoothStep` 是两个值之间插值，不是着色器意义上的 smoothstep）；
  - 地图外有一圈地面裙边。
- **道路**：Core 路径点经 Chaikin 3 次平滑后，生成宽 4.5 m 的条带。只改显示，不改路径。
- **房屋**：
  - 墙 8 × 3.6 × 6，加坡屋顶；
  - 瓦或草由（种子，格子，编号）哈希决定；
  - 4 扇窗共用一个材质。
- **Core 树**：
  - 树干加二十面体树冠；
  - 仍可点选、可伐；
  - 数量与位置和以前一样来自 Core。
- **装饰森林**：
  - 放在非水、未占用、Core 树数为 0 的格子上；
  - 密度随离聚落中心的距离升高，建筑 / 田 / 路的邻格乘 0.35；
  - 外圈 6 格林带；
  - 位置、大小、色调都由 `Hash01(种子, 坐标, salt)` 决定，不进存档；
  - 每 8×8 格合并成一个网格，两种色调；
  - 本局种子 12345：31,244 棵。
- **季节**：
  - 光色与强度、环境光、雾、树色、屋顶与路的积雪混合；
  - 进入新季节时切换。
- **暖窗**：秋冬季，且聚落燃料档位高于"空"档时亮。只读 `StoragePlayerView.StockBand`，不按户、不读 Oracle。

## 二、验收

| 项 | 结果 |
|---|---|
| `dotnet test` | **1244/1244**（与 009 相同，没有新增也没有改动 .NET 测试） |
| verify（`python tools/verify_fixtures.py`） | 全部通过 |
| Unity 构建（`BuildWindows`） | Success |
| Standalone 自检（1920×1080） | **71/71 PASS**（009 为 70；新增 1 项字体检查）。日志 `unity/Logs/u8-selftest.log` |
| Editor Play Mode 自检 | **71/71 PASS**。日志 `unity/Logs/u8-editor-selftest.log` |
| 真实点击 1280×720 | **34/34 PASS**。`unity/Logs/u4/gui-1280x720/gui-test-result.txt` |
| 真实点击 1920×1080 | **34/34 PASS**。`unity/Logs/u4/gui-1920x1080/gui-test-result.txt` |
| 新代码引用 Oracle | 没有（新文件和改动里都没有 `Oracle`） |

### 确定性（显示层不影响 Core）

- 自检里的 Core 数值和 009（`unity/Logs/u6-selftest.log`）、011 界面改动前（`u8-selftest-pre.log`）、011 最终（`u8-selftest.log`、`u8-editor-selftest.log`）**完全相同**：

| 检查 | 值 |
|---|---|
| 世界摘要（seed 12345） | `50AF8C4EE5A7358F` |
| 存读档后的 StateHash（tick 96） | `C9FB418B83AC15D3` |
| 界面操作 vs 直接推进（tick 1563） | `AB22002A64546F0F` |
| U4 存读档往返 | `52C241D761A77C8E` |

- 装饰物只由（种子，坐标）决定，不写进存档，也不调用 Core 的随机数。

## 三、性能

### 统计方法

- 用 `VisualCapture` 在 Windows Standalone 构建、窗口模式下测量。
- 游戏暂停。依次推进到春第 30 天、夏 120、秋 210、冬 300，每季在两个固定视角各测 5 秒：
  - overview：相机高度 260，对准聚落中心；
  - wide：相机高度 900，整张地图。
- 平均 = 帧数 / 时间；最低 = 1 / 最长的一帧。
- 下表是四季的平均（最低取四季中最小的）。
- 机器：NVIDIA GeForce GTX 1060 6GB，显示器 60 Hz，画质 Ultra（`vSyncCount` 1）。

### 不锁帧（关闭垂直同步，测真实的渲染开销）

| 分辨率 | 视角 | 改动前 平均 / 最低 | 改动后 平均 / 最低 | 改动后 / 改动前 |
|---|---|---|---|---|
| 1920×1080 | overview | 1504 / 565 | 578 / 370 | **38%** |
| 1920×1080 | wide | 684 / 286 | 547 / 326 | **80%** |
| 1280×720 | overview | 1971 / 602 | 1051 / 519 | **53%** |
| 1280×720 | wide | 718 / 345 | 693 / 413 | **96%** |

### 按游戏默认设置（Ultra，开垂直同步，玩家实际看到的帧率）

| 分辨率 | 改动后 平均 | 改动后 最低 |
|---|---|---|
| 1920×1080 | 60.0（8 个场景都是） | 30.0 |
| 1280×720 | 60.0（8 个场景都是） | 30.0 |

- 最低 30.0 是开垂直同步时有一帧错过刷新（一帧 33 ms）。不锁帧时最低的一帧也在 326 FPS 以上。
- 改动前没有在开垂直同步的条件下测过（旧构建已被覆盖）。改动前不锁帧时平均 ≥ 684，所以开垂直同步时也应该是 60。这是推断，不是测量。

### 是否达到性能底线

- **最低不低于 30 FPS**：两种口径都达到。开垂直同步时最低正好 30.0。
- **平均不低于改动前的 90%**：
  - 按玩家实际看到的帧率（垂直同步，60 Hz）：改动后也是 60，达到；
  - 按不锁帧的渲染开销：**没有达到**。overview 视角降到 38%（1920）和 53%（1280）；wide 视角为 80% 和 96%。
- 主要开销：3 万棵装饰树（已合并网格，但没有 LOD）、软阴影、16 px/格的地面贴图。
- 要按哪种口径判断，列在"需要 PM 决定"里。
- 如果要按不锁帧的口径，可以调的数值（都在 json 里，不用改代码）：
  - `forest.maxPerCell`、`forest.skirtPerCell`（树的数量）；
  - `shadowDistance`、`shadowStrength`；
  - 或者给装饰树关掉投影（这一项要改一行代码）。

## 四、截图

所有截图都在 `unity/Logs/u8/`，文件名里有季节和分辨率。

| 目录 | 内容 |
|---|---|
| `before/before-<季节>-<视角>-<分辨率>.png` | 改动前，四季 × 两视角 × 1280 和 1920 |
| `after/after-<季节>-<视角>-<分辨率>.png` | 改动后（世界与界面都改完），四季 × 两视角 × 1280 和 1920；帧率见 `after-perf-*.txt` |
| `after-vsync/aftervsync-*.png` | 同上，开垂直同步时测的帧率（`aftervsync-perf-*.txt`） |
| `ui-before/uibefore-*-1920x1080.png` | 界面改动前（已是新世界画面）：事件、来访者、家户、教育、Work、燃料订单、开局面板 |
| `ui-after/uiafter-*-1920x1080.png` | 界面改动后的同一组面板 |
| `ui-after/uiafter-gui-*-1280x720.png` | 1280×720 真实点击测试里的 Work 抽屉和事件抽屉 |

## 五、已知问题

- 窗户在 overview 视角下很小，暖窗效果不明显。
- 季节切换是瞬时的，没有过渡。
- 装饰树没有 LOD。
- 地形是平的。
- 资源图标仍是色块。
- 事件抽屉的高度是按字数估算的，有时会留出一些空白。
