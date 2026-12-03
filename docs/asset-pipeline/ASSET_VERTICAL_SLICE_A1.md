# Asset Vertical Slice A1 — 第一批生产资产

基线：b7f20ac。范围：草棚 / 木屋 / 瓦屋 / 柴棚、施工阶段 1–2、土路 6 种形状、木桥 3 种。
只动表现层与资产，Core（施工、占地、住房、户、亲属、出生、道路逻辑）未改。

## 1. 链路

资产库（D:/GameDev/3D-Asset-Library 与项目内 ThirdParty）
→ `Assets/Scripts/Editor/ProductionAssetBuilder.cs`（菜单 Weitian/Build Production Assets，批处理 `-executeMethod Weitian.Unity.Editor.ProductionAssetBuilder.BuildAll`）
→ `Assets/Art/Production/{Meshes,Materials,Textures,Provenance}` + `Assets/Prefabs/{Buildings,Buildings/Construction,Roads}`
→ `Assets/Resources/ProductionCatalog.asset`（键 → Prefab）
→ `ConstructionController` 按 Core 的建筑定义键、占地、旋转、施工阶段、道路形状/掩码选 Prefab 并摆放
→ 玩家放置 → 施工 → 完工。

Prefab 只是显示模板，不是模拟真值；占地、合法性、进度都来自 Core。

## 2. 规则落实

| 规则 | 做法 |
|---|---|
| 1 建造格 = 3.5 m | `Lot = 3.5`；运行时用 `CellSize / 4` 校验（自检 A1 项） |
| 原点 = 占地中心、地面 | 所有 Prefab 由脚本按中心建模，最低点 y = 0（报告 `min y 0.000`） |
| 缩放 1、旋转 0/90/180/270 | Prefab 根缩放 1；摆放 yaw = rotation × 90；占地 w/h 随 1/3 互换 |
| 不超占地 | 8 个摆放全部 INSIDE（见截图报告） |
| 碰撞 | 只有完工建筑带 BoxCollider（占地 × 高度）；预览、施工阶段、道路、桥无碰撞 |
| 材质 | Standard shader，金属度 0，光泽 0.05–0.12；BaseColor sRGB；无 URP/HDRP/后处理 |
| 风格 | Stylized Low-Poly：Quaternius MegaKit + Kenney，不用 Poly Haven 做建筑主体 |

## 3. Prefab 清单（15 个）

| Prefab | Core 键 | 尺寸 (m) | 高 (m) | 三角面 | 来源 |
|---|---|---|---|---|---|
| BLD_Hut_T1_2x3 | hut (b0) | 4.87 × 6.00 | 5.16 | 3590 | MegaKit 木格墙/门/窗 + Kenney log_stack + Props 木桶；茅草屋顶程序生成 |
| BLD_WoodHouse_T2_2x3 | wood_house (b1) | 6.50 × 9.40 | 5.05 | 4627 | MegaKit 墙/圆门/窗/百叶/木地台 + Kenney pillar-wood；木瓦屋顶程序生成 |
| BLD_TileHouse_T3_2x3 | tile_house (b2) | 6.97 × 10.07 | 9.26 | 14810 | MegaKit 砖墙底层 + 抹灰二层 + Roof_RoundTiles_6x10 + 砖山墙 + 烟囱 |
| BLD_Woodshed_T1_2x3 | woodshed (b5) | 6.30 × 9.80 | 4.36 | 4930 | Kenney pillar-wood / log_stackLarge / log / tool-axe / resource-wood；屋顶程序生成 |
| BLD_Construction_Stage1_2x3 | stage1_2x3 | 6.22 × 9.02 | 0.90 | 508 | 程序土台 + MegaKit 边石 + Kenney 木桩 / 木板堆 / 原木堆 |
| BLD_Construction_Stage2_2x3 | stage2_2x3 | 6.22 × 9.02 | 6.02 | 1504 | Stage1 + MegaKit 角柱 + Roof_Log 脊梁 + Kenney poles 脚手架 |
| RD_Dirt_Single / End / Straight / Corner / T / Cross | road_* | ≤ 3.5 × 3.5 | 0.05 | 10–26 | 程序路面，贴图 Poly Haven dirt_aerial_02（CC0，已登记） |
| RD_Wood_Bridge_Single / End / Mid | bridge_* | 3.5 × 3.5 | 0.48–0.64 | 52–220 | Kenney Nature bridge_wood / bridge_side_wood / bridge_center_wood |

施工阶段：Core `SiteStage == 0` 显示 Stage1，1–2 显示 Stage2，Complete 显示建筑。
道路：由 Core `RoadMask` 选形状（掩码 → 规范形状 + 旋转步数，16 种掩码表在自检里核对）。
桥：按相邻桥格数选 Single / End / Mid，End 的岸侧朝局部 −z。

## 4. 加工方式

- **没有使用 Blender。** 全部在 Unity 编辑器脚本里组装：源 FBX 读 mesh → 变换 → 按材质合并 → 写 mesh 资产。
- 只缩放 / 换材质：Kenney 桥三件（缩放到 3.5 m 一格，材质映射到项目木/石材质）；Kenney 木料、斧头、柱子（换 M_Timber / M_TimberDark / M_KenneyColormap）。
- 组装 + 程序补件：四座建筑与两阶段施工（墙体 MegaKit 统一 ×0.85；屋顶、山花、脊、梁、土台为脚本生成）。
- 程序贴图（256 px，sRGB，原创）：T_Straw_BC、T_WoodShingle_BC、T_PlankWall_BC。

## 5. 许可与元数据

- 每个 Prefab 在 `Assets/Art/Production/Provenance/<名>.json` 记录：来源、原文件名、作者、URL、许可（CC0-1.0）、许可证据文件、获取日期、加工说明、加工者、包围盒、三角面。
- 新复制进项目的 Kenney 原件放在 `Assets/ThirdParty/Kenney{Nature,Survival,FantasyTown}Kit/`，各带 License.txt（CC0）。
- `docs/ASSET_LICENSES.md` 已修正：Nature 17 → 27 个 FBX；Fantasy Props 改为"已在使用"；dirt_aerial_02 标为已在使用。
- 未使用任何外部 Quaternius 或元数据不全的 Poly Haven 资产。

## 6. 验证

- 截图：`unity/Logs/a1/a1-*.png`（1920×1080）+ `a1-a1-report.txt`（每座状态、占地、包围盒、边距、每格道路形状/掩码/模型/yaw、StateHash）。
- 瓦屋需要砖 30，开局砖为 0，砖链（黏土坑 → 砖窑）在截图天数内没走完：报告如实写 `Waiting for materials`，完工外观用放置预览展示，文件名 `a1-05-tile_house-showcase-preview`。
- 自检新增两项：A1 柴棚用生产 Prefab 且在占地内贴地；道路掩码旋转表一致。（道路项在自检场景里没有已完工路格，只核对了 16 种掩码表；逐格形状由截图报告核对）
- 装饰植物：表现层装饰树、草、花、石不在 Core 里，原本会穿进新建筑；现在施工/完工模型摆下时，占地内的装饰植物不再绘制（`TreeSystem.RemoveDecorIn`）。Core 树不动。
- 哈希：自检 93/93；与 b7f20ac 构建的同一自检对比，世界摘要 4DF95BCA41DC08CF、居民摘要 12D59524026B7F9E（tick 1537）、帧驱动 01FFA6D2926E3353（tick 96）、C2 8C87DD9429FD59A0（tick 40）完全一致；仅按实时帧推进的两项 tick 数本身不同（1560/1561、14/13），哈希随之不同，两边"画面驱动 == 直接步进"均通过。A1 截图运行两次 StateHash 相同（C750B97ACA9A89B6，tick 4284），清理装饰植物前后也相同。
- Core 测试（dotnet test）1378/1378。

## 7. TODO / 缺口

- LOD：未做（A1 不在范围）。瓦屋 14.8k 面是最重的，LOD 阶段优先。
- Core 森林格上的树不随工地移除（归 Core 管）；建筑之间空地上的装饰树仍在，低机位时会挡住部分建筑。
- 程序树回退路径（没有 Nature MegaKit 时）是合并网格，不做占地清理。
- 开局世界的弯曲小路只是表现层地面路径，不是 Core 道路，保留原样。
- 其他建筑（仓库、工坊、学校、采石场、黏土坑等）仍是灰盒。
- 生产 Prefab 的夜间窗光未接入。
- 桥只有木桥一种外观；施工阶段只有 2×3 一种尺寸。
