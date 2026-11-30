# ADR-0039 U1 World Map & Spatial Foundation

状态：已实现并在 Unity 中实机验证。
- 本机 Windows / .NET 10.0.403：`dotnet test` 1139/1139（之前 1132 + 新增 7），`verify` PASS。
- Unity 6000.6.11f1：batchmode 编译无错误；Windows Standalone（Mono，D3D12）构建成功；`Weitian.exe -weitianSelfTest` 实机自检 **RESULT: PASS**（U0 + U1 共 23 项）。

## 一、只读检查结论：Core 已经有真实的空间世界
- 网格：`content/world.json` 32 × 32 格、每格 50 米（约 1.6 km 见方）。这是冻结的 Core 地图，**U1 按它渲染，不另造 64×64 世界**。
- 地形：`TerrainData`（`TerrainGen.Generate(seed, worldParams)` 的纯函数结果）有每格地形类别（河道 / 河漫滩 / 阶地 / 森林 / 丘陵）与高程，但没有通过视图暴露。
- 动态空间：水深与淹没（`WaterPlayerView.DepthMm`）、植被（`LandPlayerView.VegetationAt`）、家户住所格 / 仓储容器格 / 岗位工作点格（`SpatialPlayerView`）、
  农田格与阶段（`AgricultureOracleView.FieldCell/FieldStage`）。
- 资源：13 种，**没有矿石、煤炭**；石料、黏土由采矿岗位的工坊配方产出（`workshop.json`）。资源名称表在 IO（`StorageParamFile.ResourceName`）。
- 没有建筑、建造、道路、寻路系统。

## 二、决定
- **世界来自 Core**：`Colony.Runtime.WorldView`（只读）把 Core 的空间数据整理成表现数据：
  - 地形与高程：`SettlementFactory.Create(..., out TerrainData)`——新增的重载只返回工厂本来就在生成的地形，构造结果不变；`GameSession.Terrain` 保存它（读档时一并更新）。
  - 建筑与场地全部来自 Core：House = 家户住所格；Storage = 容量 &gt; 0 的仓储容器格（标签"Stores:"列出容器接收的资源）；
    Workplace = 6 个岗位工作点（农场院落 / 伐木营地 / 采石·黏土坑 / 工坊×3，"Produces:"列出该岗位工坊配方的产出资源，农业为 food）；Field = 农田格（颜色随阶段：空闲 / 生长 / 成熟）。
  - 资源名一律来自 Core/IO 的资源名称表；地形、岗位、对象种类的显示名是表现层翻译表。
- **只有两样是表现层夹具（不是 Core 状态）**：道路（聚落中心到各对象的 L 形土路）与树木在格内的具体摆放（数量随森林类别与 Core 植被，位置用 Core 的纯函数键控随机 `Rng.Roll` + 表现层专用域常量 `0x55315650`，不在 Core 的 `RngDomain` 登记）。
  建筑下的夯土院落、聚落中心空地也是纯视觉。
- **没有发明矿点**：Core 没有矿床节点，地图上的"资源点"就是 Core 的岗位工作点（例如"Quarry / clay pit — Produces: stone, clay"），不显示任何产量数字。
- **比例**：1 Unity 单位 = 1 米；房屋约 8×6 米、仓库 12×8、工坊 14×10、农田约 42×42 米（一格减去边距）；建筑之间是 50 米格子的空地与道路——小型幸存者聚落，不放大建筑。
- **Unity 侧**：`WorldRenderer`（地面 = 每格一个像素的贴图：地形 + 植被 + 水，每个游戏日刷新；建筑、农田、工作点、树、道路；读档换模拟对象时重搭）、
  `SelectionController`（左键 → 射线 → 地面 / 树 / 对象 → 说明文字；HUD 区域内不选）、`WorldSelectable`（标记）、`TopDownCamera`（WASD/方向键平移、滚轮缩放 35–1100 米、焦点限制在地图内）、
  `CameraSetup`（相机对准聚落中心）。U0 的 `PlaceholderWorld` 只保留材质工具职责。HUD 增加 Selected（对象、位置 X,Y、地形、资源/阶段）。
- Core 未改；没有新的模拟规则、系统、参数、RNG 域；Unity 不写 Core。

## 三、验证
- dotnet（`tests/Colony.Tests/U1WorldViewTests.cs`，7 项）：同种子同世界；其他种子同样确定；地形与高程 = `TerrainGen` 结果、房屋 / 农田 / 工作点 = Core 视图；
  建立与刷新视图不改变 StateHash（与直接推进一致）、同一 tick 不重读；资源名都来自名称表、伐木营地产出含 timber；水面无树、森林 ≥ 6 棵、道路相邻连续且从中心出发；读档后世界相同。
- Unity 实机自检（Windows Standalone）：
  | 检查 | 结果 |
  |---|---|
  | 世界来自 Core | PASS（1024 格、49 个对象、1752 棵树、每格 50 m） |
  | 相机平移 / 拉远 / 最小高度 / 最大高度 | PASS |
  | 点选草地 / 森林 / 河流 | PASS（显示地形、位置、高程、植被） |
  | 点选房屋 / 采石场 / 农田 | PASS（"Quarry / clay pit (Mining) … Produces: stone, clay"、"Farm field 1 … Field: idle"） |
  | 暂停、×1/×2/×5/×10、存读档、帧循环 = 直接推进（U0 项目） | PASS |
  | 读档后重搭的世界与原世界相同 | PASS |
- **世界确定性**：两次 Unity 启动与 .NET 的世界摘要都是 `3ADB1F117B9AD4A0`（种子 12345）；StateHash 行为与 U0 相同（tick 96 = `45C4A46B5483330A`）。
- 截图：`unity/Logs/u1-selftest-run2-overview.png`、`-settlement.png`。
- 一次运行在截图后约 2 秒提前正常退出、没有写结果、日志里没有异常；原样重跑两次都完整 PASS，未能复现（最可能是窗口被外部关闭）。
- 开发中修复：自检取农田中心时对没有子物体的对象调用了 `GetChild(0)`（自检代码问题）。

## 四、已知限制
- **只是表现、尚未进入 Core**：道路、树木的具体位置与数量、夯土院落、聚落中心空地；建筑外形（Core 只有"格子"，没有建筑实体、占地、建造）。
- **没有矿石 / 煤炭**：Core 资源里没有；采石·黏土坑是岗位工作点，不是资源节点。
- 地面是平的（高程只在选中时显示）；一格 50 米，远景里建筑很小（用院落标示）。
- 没有在编辑器 Play Mode 里自动测试（编辑器只做了 batchmode 编译；运行验证在独立构建里完成）；IL2CPP 未验证。
- 1752 棵树各是两个 GameObject：64×64 以内没有问题；更大地图前需要合批或实例化（Future Architecture，先 benchmark）。
