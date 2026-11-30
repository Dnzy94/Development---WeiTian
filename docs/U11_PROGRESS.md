# U11 比例与密度修正（指令 015）

只改显示层。Core、Runtime、content、测试断言、Core 空间数据都没改。规格见 `docs/U11_SCALE_SPEC.md`。
测试环境：GTX 1060 6GB，D3D12，Ultra，种子 12345，Normal 预设。改动前备份：仓库外 `scratchpad/before-015`。

**当前状态：阶段 1、2 完成，在检查点停下，等 PM 选格距后再做阶段 3–5。**

## 阶段 1：量出现状，写比例规格

1. 一句话结论：根因属实——Core 50 m/格、每格最多一座建筑，房屋间距 50 m 而房屋只有 8–10 m；房屋、门、栅栏、Core 树本身已接近规格，过大的是格距、中心空地（46 m）和装饰树（冠径 12–20 m）。
2. 做了什么：`docs/U11_SCALE_SPEC.md`（实测表、目标值、两个固定视角、三个候选格距的利弊）；量尺寸测试模式 `-weitianMeasure`（`Debug/VisualCapture.cs`）。
3. 证据：`unity/Logs/u11/scale-{50,24,14}/scale*-measure-1920x1080.txt`。
4. 测试结果：只读与文档，见阶段 2。
5. 问题分类：参数校准（格距、中心空地、装饰树尺寸、居民 / 门比 0.71）；Bug（居民站位与路线会穿进房屋，阶段 2 已修）。
6. 偏离计划与风险：门洞高度用水平射线逐 2 cm 测（2.25 m），不是从模型文件读的。
7. 需要决定的事：无（规格数值都标了 Provisional）。
8. 没有验证的事项：只量了种子 12345 的 Normal 开局。

## 阶段 2：显示格距换算（检查点）

1. 一句话结论：加了单一常数 `display.metersPerCell`，所有画面坐标都走 `WorldRenderer` 的同一个换算；三个候选（50 / 24 / 14）都通过自检，StateHash 与 014 相同；建议默认 **14**（已写入配置，等 PM 确认）。
2. 做了什么：
   - `Presentation/VisualConfig.cs`、`Resources/WeitianVisual.json`：新增 `display` 节（格距、「拉远」占比、「拉近」高度、俯角曲线、相机上限）；命令行 `-weitianMetersPerCell N` 只用于测试比较。
   - `Presentation/WorldRenderer.cs`：所有 `CellSizeM` 换成显示格距；格内槽位、田块、中心空地、暖色光晕随格距缩放；装饰树按面积保持密度，地图外树带按米保持；聚落旁的装饰树避开建筑与道路；关实时阴影的高度随格距换算；新增 `DisplayScale`、`ScaledHeight`、`FarViewHeight`、`NearViewHeight`、`MaxCameraHeight`、`SettlementBounds`、尺寸统计。
   - `Presentation/TopDownCamera.cs`、`Runtime/WeitianBootstrap.cs`：相机上限、开局高度（=「拉远」）、俯角随高度（高处 53.13° 不变，12 m 以下 45°）。
   - `Presentation/ResidentRenderer.cs`：站位偏移随格距（最少 ±4.8 m）；在家时站在房屋南侧 6 m 外；路线经过有建筑的格时绕开建筑；同路的人各走各的位置（±2 m）。
   - `Presentation/SelectionController.cs`：点击射线先打到建筑或树、但后面穿过居民时选居民。
   - `UI/PlayerHud.cs`：定位工作点的相机高度走同一换算。
   - `Debug/VisualCapture.cs`：截图一律用「拉远」「拉近」；`-weitianCaptureDays`；`-weitianMeasure`。
   - `tools/u11_side_by_side.py`（新，游戏截图与参考图并排）；`tools/u4_gui_test.ps1` 加可选参数 `-MetersPerCell`（不改测试步骤）。
3. 证据（1920×1080，种子 12345，Normal，夏季第 120 天；左游戏、右参考图）：

   | 格距 | 拉远 | 拉近 |
   |---|---|---|
   | 50 | `unity/Logs/u11/scale-50/scale50-far-vs-ref.png` | `unity/Logs/u11/scale-50/scale50-near-vs-ref.png` |
   | 24 | `unity/Logs/u11/scale-24/scale24-far-vs-ref.png` | `unity/Logs/u11/scale-24/scale24-near-vs-ref.png` |
   | 14 | `unity/Logs/u11/scale-14/scale14-far-vs-ref.png` | `unity/Logs/u11/scale-14/scale14-near-vs-ref.png` |

   帧率（暂停，每视角 5 秒）：

   | 格距 | 拉远 不锁帧 | 拉近 不锁帧 | 垂直同步 平均（最低） |
   |---|---|---|---|
   | 50 | 1137 | 902 | 60.0 / 60.0（55.6 / 30.0） |
   | 24 | 1126 | 780 | 60.0 / 60.0（58.5 / 54.7） |
   | 14 | 1098 | 687 | 60.0 / 60.0（57.3 / 58.2） |

   对照 014 夏季 overview 1292 FPS：14 的「拉远」为 85%（≥ 80%）。「拉近」014 没有对应视角。
4. 测试结果：
   - `dotnet test` 1257/1257；verify PASS。
   - Standalone 自检 1920×1080：格距 50 / 24 / 14 各 74/74；格距 14 另在 1280 与 1920 各重复 2 次，都是 74/74。
   - Editor Play Mode 自检（默认 14）：74/74。
   - StateHash（每次运行都与 014 相同）：世界摘要 `50AF8C4EE5A7358F`、存读档 `C9FB418B83AC15D3`、界面 vs 直接推进 `AB22002A64546F0F`、居民摘要 `C470C287023E64D7`。
   - 真点击（默认 14）：1920 英文、1920 中文、1280 中文、1280 英文最终各 34/34；1280 英文在格距 24、50 下也是 34/34。
5. 问题分类：
   - Bug（已修，显示层）：居民在家时可能站进房屋脚印里；路线经过建筑格时穿墙；同路居民叠成一个。格距小时这些问题更明显，第一次 D=24、D=14 自检各有 1 项"选中居民"失败，都已修好。
   - 设计决策：近景俯角改为 45°（40° 时邻居屋顶挡住小巷）。
   - 参数校准（留给阶段 3）：装饰树仍是冠径 12–20 m；居民 / 门 = 0.71；道路 4.5 m；「拉远」时居民放大到约 4 m。
6. 偏离计划的地方和风险：
   - 真点击并不稳定：第一轮 1280 英文 7 项、1920 英文 1 项、1920 中文 21 项失败；重跑后都是 34/34（1280 英文又失败过一次 3 项，之后连续 2 次 34/34）。失败都是界面按钮位置在报告和点击之间变化（例如点击落到地图上选中了森林）。这和格距无关（格距 24、50 也在用同一个界面），但我没有找到根因。014 的同类失败曾靠调抽屉边距解决。
   - 居民优先点选：点房屋时，如果射线正好穿过房屋后面的居民，会选中居民。
   - 改了 D=50 的画面：居民站位、路线、聚落旁的装饰树，所以 50 不完全等于 014。
   - 道路仍然从建筑底下穿过；格距越小越明显。
7. 需要 PM 决定的事：默认格距用 14（推荐）、24，还是另一个值（12–16 之间可调；≤ 12 时相邻建筑会相碰）。
8. 没有验证的事项：只截了夏季；只用种子 12345 的 Normal；没有在 1280×720 下截候选图；Hard / Easy 预设的布局密度没有看。
