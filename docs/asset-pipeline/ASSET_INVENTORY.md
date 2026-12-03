# 资产清单（Asset Inventory）V1

> 配套文档：`ASSET_PRODUCTION_STANDARD_V1.md`（规范）、`ASSET_PIPELINE_DISCOVERY.md`（现状调查）。
> 本清单只按文件名和目录做分类，没有打开、导入、修改任何原始资产，也没有下载新资产。
> 分类是"候选判断"，进入生产前每个资产仍要按标准第 9 节走 QA。

## 1. 范围与判定规则

| 来源 | 位置 | 本清单收录 |
|---|---|---|
| A 项目内 | `unity/Assets/ThirdParty/**.fbx` | 94 个 FBX（全部） |
| B Kenney | `D:\GameDev\3D-Asset-Library\Kenney\<套件>\Models\FBX format\` | 795 个 FBX（5 个套件全部；同名 GLB / OBJ / DAE / STL 不重复列） |
| C Poly Haven | `D:\GameDev\3D-Asset-Library\PolyHaven\` | 模型与贴图按资产文件夹各一行；HDRI 按资产名去重（每个 HDRI 文件夹里的预览 PNG 不单列） |
| D Quaternius 外部库 | `D:\GameDev\3D-Asset-Library\Quaternius\` | 44 个 FBX（Buildings 10 + Props 34；同名 OBJ / blend 不重复列） |

字段取值：

- **Style Fit**：Good = 符合 Stylized Low-Poly；Partial = 可用但需统一材质或只能做次要 / 远景；Bad = 写实或现代风格，不进村庄核心区。
- **Scale Fit**：Good = 已按 1 单位 = 1 米校准（A 组经 `MegaKit` 代码抵消 ×100 换算；Poly Haven 为真实尺寸）；Needs Scale = 未测量或已知需缩放（Kenney 以 1 单位为一格，D 组没有实测）。
- **License Status**：Verified = 有原始授权文件并已记录；`NEEDS_METADATA` = Poly Haven，本地没有授权文件和来源记录；`NEEDS_SOURCE_METADATA` = 外部 Quaternius，授权文件只有作者名和 CC0，没有包名、下载地址、日期。
- **Processing**：None / Combine（模块拼装）/ Material（重新材质或缩放）/ Blender（需要改几何、去底座、减面）。
- **Status**：表示**技术处理**状态，与许可分开判断：READY / NEEDS_COMBINE / NEEDS_SCALE / NEEDS_BLENDER / NOT_SUITABLE。
  **只有 Status = READY 且 License = Verified 的资产才算"可直接使用"。** 许可未核实的资产即使技术上 READY，也不能进入生产目录。

## 2. 汇总统计

| 分组 | 总数 | READY | NEEDS_COMBINE | NEEDS_SCALE | NEEDS_BLENDER | NOT_SUITABLE | 许可 Verified | 可直接使用（READY 且 Verified） |
|---|---|---|---|---|---|---|---|---|
| A 项目内 FBX | 94 | 50 | 44 | 0 | 0 | 0 | 94 | 50 |
| B Kenney | 795 | 0 | 170 | 423 | 17 | 185 | 795 | 0 |
| C Poly Haven 模型 | 376 | 0 | 0 | 0 | 122 | 254 | 0 | 0 |
| C Poly Haven 贴图 | 701 | 320 | 0 | 0 | 0 | 381 | 0 | 0 |
| C Poly Haven HDRI | 1019 | 1019 | 0 | 0 | 0 | 0 | 0 | 0 |
| D Quaternius（外部库） | 44 | 0 | 7 | 26 | 10 | 1 | 0 | 0 |
| **合计** | **3029** | **1389** | **221** | **449** | **149** | **821** | **889** | **50** |

许可状态分布：

| License Status | 数量 |
|---|---|
| NEEDS_METADATA | 2096 |
| Verified | 889 |
| NEEDS_SOURCE_METADATA | 44 |

## 3. 许可元数据问题

1. **Poly Haven（全部 `NEEDS_METADATA`）**：本地资产库里 0 份授权文件；每个资产没有记录原始 URL、作者、下载日期。只有项目内的 3 张地面贴图（`leafy_grass`、`grass_path_2`、`dirt_aerial_02`）在 `docs/ASSET_LICENSES.md` 第 4 节有记录。其余资产使用前必须逐个补：资产页 URL、作者、许可、下载日期。
2. **外部 Quaternius（全部 `NEEDS_SOURCE_METADATA`）**：`License.txt` 只写 "LowPoly Models by @Quaternius"、CC0；没有包名、下载页面、下载日期，也无法确认与官网哪个包对应。
3. **项目内 Quaternius Nature**：`docs/ASSET_LICENSES.md` 第 4 节写"17 个 FBX（CommonTree、Pine、DeadTree、Bush）"，但项目里实际有 27 个（另有 `Fern_1`、`Flower_3/4_Group`、`Grass_*`、`Plant_1`、`Rock_Medium_1–3`）。许可同包同为 CC0，但记录的文件清单没有更新。
4. **项目内 Quaternius Props（12 个 FBX）**：授权记录写 Fantasy Props MegaKit"阶段 2 还没有用"，现在已经导入使用，记录没有更新到具体文件。
5. **Kenney**：5 个套件都有 CC0 `License.txt`，状态 Verified，保留原文件即可。

## 4. 第一批 20 类映射

只做"现有资产 → 用途"的对应，不制作模型。占地来自 `content/construction.json`，换算为画面尺寸（1 建造格 = 3.5 m）。来源字母：A = 项目内，B = Kenney，C = Poly Haven，D = Quaternius 外部库。

| # | 类别（Core 编号，占地） | 推荐资产 | 备用资产 | 需要组合 | 需要重新材质 | 需要 Blender | 风格问题 |
|---|---|---|---|---|---|---|---|
| 1 | 草棚（b0，2×3 = 7 × 10.5 m） | A MegaKit：`Roof_Log` + `Corner_Exterior_Wood` + `Wall_Plaster_WoodGrid` + `Door_8_Flat` | B Survival `structure` / `structure-roof` / `tent-canvas`；D `Stable` | 是 | 是（`Roof_Log` 改茅草材质） | 可能（若要真正的茅草屋顶造型） | **没有任何茅草屋顶资产**；`Roof_Log` 只是原木顶的替代 |
| 2 | 木屋（b1，2×3） | A MegaKit：`Wall_Plaster_WoodGrid`、`Wall_Plaster_Door_Round`、`Wall_Plaster_Window_Wide_Flat`、`Corner_Exterior_Wood`、`Roof_RoundTiles_6x8`、`Window_Wide_Flat1`（开局住房已用 `MegaKit.Template()` 这样拼） | D `House_1` / `House_2`；B Fantasy Town `wall-wood-*` + `roof-*` | 是 | 否 | 否 | 无 |
| 3 | 瓦屋（b2，2×3） | A MegaKit：`Wall_Plaster_Straight_Base`、`Wall_UnevenBrick_Door_Round`、`Roof_RoundTiles_6x10`、`Roof_Front_Brick6`、`Prop_Chimney`、`WindowShutters_Wide_Round_Open` | D `House_3` / `House_4` | 是 | 否 | 否 | `Roof_RoundTiles` 是西式圆筒瓦，不是中式青瓦（低多边形下可接受，PM 定） |
| 4 | 仓库（b3，4×4 = 14 × 14 m） | A MegaKit：`Wall_Plaster_Straight`、`Wall_Plaster_Door_Flat`、`Corner_ExteriorWide_Wood`、`Roof_RoundTiles_8x12`；门口放 A `Prop_Crate`、Props `Crate_Wooden`、`Barrel` | D `Stable`；B Fantasy Town 墙体 + `roof-high-*` | 是 | 否 | 否 | 无；14 m 大跨度需按 2 m 墙段拼 7 段 |
| 5 | 粮仓（b4，3×4 = 10.5 × 14 m） | A MegaKit：`Wall_Plaster_WoodGrid`、`Roof_RoundTiles_6x10`、`Wall_BottomCover`；配 D `Hay`、`Bags`，A Props `Bag` | D `Mill`（风车需删） | 是 | 否 | 可能（若要架空防潮底座） | 现有模块拼出来像普通房子，粮仓辨识度低 |
| 6 | 柴棚（b5，2×3） | A `Roof_Log` + B Fantasy Town `pillar-wood` / `poles`（敞开棚架）；堆放 B Nature `log_stack` / `log_stackLarge`、B Survival `resource-wood` | D `Stable` | 是 | 是（Kenney 色板改成项目材质） | 否 | Kenney 立柱比 MegaKit 粗简，需统一材质 |
| 7 | 木工坊（b6，3×4） | A MegaKit 墙体 + `Roof_Log`；院内 A Props `Workbench`、B Survival `workbench`、B Nature `log` | D `Sawmill`、`Blacksmith` | 是 | 否 | 否 | 无 |
| 8 | 砖窑（b7，3×3 = 10.5 × 10.5 m） | A MegaKit `Wall_UnevenBrick_Straight` + `Prop_Chimney2` + `Prop_Brick1–4`（砖堆）；B Nature `campfire_bricks` | D `Blacksmith` | 是 | 否 | **是**（窑体 / 窑顶没有现成造型） | **没有窑的资产**，只能用砖墙 + 烟囱近似 |
| 9 | 学堂（b8，3×4） | A MegaKit：`Wall_Plaster_Window_Wide_Round`、`Door_8_Round`、`Roof_RoundTiles_6x12`、`Roof_Dormer_RoundTile`；院内 A Props `Bench` | D `Inn`（需加钟：D `Bell`） | 是 | 否 | 否 | 无 |
| 10 | 伐木营地（b9，3×3） | A `Roof_Log` 小棚 + B Nature `log_stackLarge`、`stump_round`、`stump_old`；B Survival `tool-axe`；D `Sawmill_saw` | D `Sawmill`；B Nature `tent_detailedOpen` | 是 | 是（Kenney 部分） | 否 | 无 |
| 11 | 采石场（b10，4×4） | A Nature `Rock_Medium_1–3` + B Nature `cliff_block_rock`、`rock_large*`、`stone_tall*`；B Survival `resource-stone`、`resource-stone-large`、`tool-pickaxe`；地面 C 贴图 `quarry_wall`、`rocky_terrain`（需许可元数据） | D `Rock_1–3` | 是 | 是 | **是**（采石坑 / 下挖地形没有资产） | 无采石坑造型；Kenney 崖块棱角很硬 |
| 12 | 黏土坑（b11，3×3） | 地面 C 贴图 `brown_mud`、`red_dirt_mud_01`（需许可元数据）+ A Props `Bucket_Wooden_1` + B Survival `tool-shovel` | B Nature `crops_dirtRow`（泥垄） | 是 | 是 | **是**（坑体地形） | **没有黏土坑资产** |
| 13 | 采集屋（b12，2×2 = 7 × 7 m） | A MegaKit 小屋：`Wall_Plaster_WoodGrid` + `Roof_Log`；门口 A Props `Barrel_Apples`、`FarmCrate_Apple`、`FarmCrate_Carrot` | D `House_1` 缩小（不推荐，比例会变） | 是 | 否 | 否 | 无 |
| 14 | 网格道路（b13，1×1 = 3.5 m） | B Nature `ground_pathStraight`、`ground_pathEnd`、`ground_pathCorner`、`ground_pathSplit`（T 字）、`ground_pathCross`（十字）——五种形状齐全；材质沿用 A 已有 `grass_path_2` / `dirt_aerial_02` 贴图 | B Fantasy Town `road*`（石板路）；D `Path_Straight`、`Path_Square`；保留现有代码生成的道路 | 否 | 是 | **是**（Kenney 地块自带草地底座，需去掉；再按 3.5 m 缩放） | 无；禁止 `ground_pathBend` 等曲线件（违反"只用网格道路"） |
| 15 | 木桥（b14，1×1） | B Nature `bridge_wood`、`bridge_woodNarrow`（直桥） | B Nature `bridge_side_wood` + `bridge_center_wood`（拼接）；C `modular_wooden_pier`（写实，需重做） | 否 | 是 | 否 | 不用 `*Round` 拱桥件做直线网格以外的形状 |
| 16 | 施工阶段（所有建筑） | 从最终模型拆：地基 = A `Floor_WoodDark` + `Prop_ExteriorBorder_*`；框架 = B Fantasy Town `poles` / `poles-horizontal`；材料 = B Survival `resource-planks`、D `Package_1/2` | B Nature `tent_smallOpen`（工棚） | 是 | 是（Kenney 部分） | 否（第一版）；后续可能需要每栋专用的半成品 | **没有施工阶段资产**，玩家建造现在是灰色方块 |
| 17 | 资源堆 | 木：B Nature `log_stack`、B Survival `resource-wood`；板：B Survival `resource-planks`；石：B Survival `resource-stone(-large)`；砖：A `Prop_Brick1–4`；粮：A Props `Bag`、D `Bags`、`Hay`；通用：A `Prop_Crate`、Props `Barrel`、`Crate_Wooden` | D `Barrel`、`Crate`、`Package_*` | 否 | 是（Kenney / D） | 否 | Kenney 与 Quaternius 并排时色调不同，需统一材质 |
| 18 | 资源节点 | 树：A Nature `CommonTree_1–5`、`Pine_1–5`（已在用）；石：A Nature `Rock_Medium_1–3`；浆果 / 采集：A Nature `Bush_Common_Flowers` | B Nature `tree_oak*`、`rock_large*`；D `Rock_1–3`；C `boulder_01` 等（写实，需减面） | 否 | 否 | 否 | 黏土节点无资产 |
| 19 | 农田作物 | B Nature `crops_wheatStageA/B`、`crops_cornStageA–D`、`crops_leafsStageA/B`、`crop_carrot`、`crop_turnip`、`crop_pumpkin`；垄沟 `crops_dirtRow*` | A Props `FarmCrate_Carrot`；现有 `WeitianField` 着色器 | 否 | 是 | 否 | **没有水稻 / 水田资产**（圩田的核心作物） |
| 20 | 院落道具 | A Props `Bench`、`Barrel`、`Bucket_Wooden_1`、`Workbench`、`Stall_Empty`、`Stall_Cart_Empty`；A `Prop_Wagon`、`Prop_WoodenFence_*` | D `Well`、`Cart`、`Bonfire`、`Fence`、`Cauldron`；B Fantasy Town `fence`、`lantern`、`cart` | 否 | 否（A）/ 是（B、D） | 否 | `Torch_Metal` 偏亮偏金属 |


### 4.1 当前最大缺口

1. **茅草屋顶**：草棚（最低级住房）没有匹配屋顶。
2. **砖窑窑体、采石坑、黏土坑**：三个生产建筑没有对应造型，只能用模块近似或需要 Blender 新做。
3. **水稻 / 水田作物**：圩田的核心作物完全没有资产；Kenney 只有麦、玉米、叶菜、根茎类。
4. **施工阶段**：没有任何半成品资产；玩家建造的建筑现在仍是灰色方块（C2 `ConstructionController`）。
5. **统一材质**：Kenney（色板图集）、外部 Quaternius（无贴图，材质色）、项目内 MegaKit（2k 基础色 + 法线）三种材质体系并存，混用前需统一。

## 5. 资产明细

### 5.1 A 项目内 FBX（94）

路径相对仓库根目录。

| Asset ID | Source | Original Name | Local Path | Type | Candidate For | Style Fit | Scale Fit | License Status | Processing | Status |
|---|---|---|---|---|---|---|---|---|---|---|
| A-001 | Project / QuaterniusCharacters | Farmer | unity/Assets/ThirdParty/QuaterniusCharacters/Resources/Characters/Farmer.fbx | Character | 居民（已在用） | Good | Good | Verified | None | READY |
| A-002 | Project / QuaterniusCharacters | Worker | unity/Assets/ThirdParty/QuaterniusCharacters/Resources/Characters/Worker.fbx | Character | 居民（已在用） | Good | Good | Verified | None | READY |
| A-003 | Project / QuaterniusMedievalVillage | Corner_ExteriorWide_Wood | unity/Assets/ThirdParty/QuaterniusMedievalVillage/Resources/Medieval/Corner_ExteriorWide_Wood.fbx | BuildingModule | 所有 MegaKit 建筑 转角 / 墙脚 | Good | Good | Verified | Combine | NEEDS_COMBINE |
| A-004 | Project / QuaterniusMedievalVillage | Corner_Exterior_Wood | unity/Assets/ThirdParty/QuaterniusMedievalVillage/Resources/Medieval/Corner_Exterior_Wood.fbx | BuildingModule | 所有 MegaKit 建筑 转角 / 墙脚 | Good | Good | Verified | Combine | NEEDS_COMBINE |
| A-005 | Project / QuaterniusMedievalVillage | Door_1_Round | unity/Assets/ThirdParty/QuaterniusMedievalVillage/Resources/Medieval/Door_1_Round.fbx | BuildingModule | 所有 MegaKit 建筑 门窗 | Good | Good | Verified | Combine | NEEDS_COMBINE |
| A-006 | Project / QuaterniusMedievalVillage | Door_2_Round | unity/Assets/ThirdParty/QuaterniusMedievalVillage/Resources/Medieval/Door_2_Round.fbx | BuildingModule | 所有 MegaKit 建筑 门窗 | Good | Good | Verified | Combine | NEEDS_COMBINE |
| A-007 | Project / QuaterniusMedievalVillage | Door_8_Flat | unity/Assets/ThirdParty/QuaterniusMedievalVillage/Resources/Medieval/Door_8_Flat.fbx | BuildingModule | 所有 MegaKit 建筑 门窗 | Good | Good | Verified | Combine | NEEDS_COMBINE |
| A-008 | Project / QuaterniusMedievalVillage | Door_8_Round | unity/Assets/ThirdParty/QuaterniusMedievalVillage/Resources/Medieval/Door_8_Round.fbx | BuildingModule | 所有 MegaKit 建筑 门窗 | Good | Good | Verified | Combine | NEEDS_COMBINE |
| A-009 | Project / QuaterniusMedievalVillage | Floor_UnevenBrick | unity/Assets/ThirdParty/QuaterniusMedievalVillage/Resources/Medieval/Floor_UnevenBrick.fbx | BuildingModule | 砖窑 / 瓦屋 墙体 | Good | Good | Verified | Combine | NEEDS_COMBINE |
| A-010 | Project / QuaterniusMedievalVillage | Floor_WoodDark | unity/Assets/ThirdParty/QuaterniusMedievalVillage/Resources/Medieval/Floor_WoodDark.fbx | BuildingModule | 施工阶段（地基）/ 室内地面 | Good | Good | Verified | Combine | NEEDS_COMBINE |
| A-011 | Project / QuaterniusMedievalVillage | Prop_Brick1 | unity/Assets/ThirdParty/QuaterniusMedievalVillage/Resources/Medieval/Prop_Brick1.fbx | Prop | 资源堆（砖）/ 砖窑 | Good | Good | Verified | None | READY |
| A-012 | Project / QuaterniusMedievalVillage | Prop_Brick2 | unity/Assets/ThirdParty/QuaterniusMedievalVillage/Resources/Medieval/Prop_Brick2.fbx | Prop | 资源堆（砖）/ 砖窑 | Good | Good | Verified | None | READY |
| A-013 | Project / QuaterniusMedievalVillage | Prop_Brick3 | unity/Assets/ThirdParty/QuaterniusMedievalVillage/Resources/Medieval/Prop_Brick3.fbx | Prop | 资源堆（砖）/ 砖窑 | Good | Good | Verified | None | READY |
| A-014 | Project / QuaterniusMedievalVillage | Prop_Brick4 | unity/Assets/ThirdParty/QuaterniusMedievalVillage/Resources/Medieval/Prop_Brick4.fbx | Prop | 资源堆（砖）/ 砖窑 | Good | Good | Verified | None | READY |
| A-015 | Project / QuaterniusMedievalVillage | Prop_Chimney | unity/Assets/ThirdParty/QuaterniusMedievalVillage/Resources/Medieval/Prop_Chimney.fbx | BuildingModule | 砖窑 / 住房烟囱 | Good | Good | Verified | Combine | NEEDS_COMBINE |
| A-016 | Project / QuaterniusMedievalVillage | Prop_Chimney2 | unity/Assets/ThirdParty/QuaterniusMedievalVillage/Resources/Medieval/Prop_Chimney2.fbx | BuildingModule | 砖窑 / 住房烟囱 | Good | Good | Verified | Combine | NEEDS_COMBINE |
| A-017 | Project / QuaterniusMedievalVillage | Prop_Crate | unity/Assets/ThirdParty/QuaterniusMedievalVillage/Resources/Medieval/Prop_Crate.fbx | Prop | 资源堆 / 仓库 | Good | Good | Verified | None | READY |
| A-018 | Project / QuaterniusMedievalVillage | Prop_ExteriorBorder_Corner | unity/Assets/ThirdParty/QuaterniusMedievalVillage/Resources/Medieval/Prop_ExteriorBorder_Corner.fbx | BuildingModule | 施工阶段（地基边）/ 建筑基座 | Good | Good | Verified | Combine | NEEDS_COMBINE |
| A-019 | Project / QuaterniusMedievalVillage | Prop_ExteriorBorder_Straight1 | unity/Assets/ThirdParty/QuaterniusMedievalVillage/Resources/Medieval/Prop_ExteriorBorder_Straight1.fbx | BuildingModule | 施工阶段（地基边）/ 建筑基座 | Good | Good | Verified | Combine | NEEDS_COMBINE |
| A-020 | Project / QuaterniusMedievalVillage | Prop_ExteriorBorder_Straight2 | unity/Assets/ThirdParty/QuaterniusMedievalVillage/Resources/Medieval/Prop_ExteriorBorder_Straight2.fbx | BuildingModule | 施工阶段（地基边）/ 建筑基座 | Good | Good | Verified | Combine | NEEDS_COMBINE |
| A-021 | Project / QuaterniusMedievalVillage | Prop_Wagon | unity/Assets/ThirdParty/QuaterniusMedievalVillage/Resources/Medieval/Prop_Wagon.fbx | Prop | 院落道具 | Good | Good | Verified | None | READY |
| A-022 | Project / QuaterniusMedievalVillage | Prop_WoodenFence_Extension1 | unity/Assets/ThirdParty/QuaterniusMedievalVillage/Resources/Medieval/Prop_WoodenFence_Extension1.fbx | Prop | 院落道具 / 农田围栏 | Good | Good | Verified | None | READY |
| A-023 | Project / QuaterniusMedievalVillage | Prop_WoodenFence_Extension2 | unity/Assets/ThirdParty/QuaterniusMedievalVillage/Resources/Medieval/Prop_WoodenFence_Extension2.fbx | Prop | 院落道具 / 农田围栏 | Good | Good | Verified | None | READY |
| A-024 | Project / QuaterniusMedievalVillage | Prop_WoodenFence_Single | unity/Assets/ThirdParty/QuaterniusMedievalVillage/Resources/Medieval/Prop_WoodenFence_Single.fbx | Prop | 院落道具 / 农田围栏 | Good | Good | Verified | None | READY |
| A-025 | Project / QuaterniusMedievalVillage | Roof_Dormer_RoundTile | unity/Assets/ThirdParty/QuaterniusMedievalVillage/Resources/Medieval/Roof_Dormer_RoundTile.fbx | BuildingModule | 瓦屋 / 学堂 山墙与老虎窗 | Good | Good | Verified | Combine | NEEDS_COMBINE |
| A-026 | Project / QuaterniusMedievalVillage | Roof_Front_Brick4 | unity/Assets/ThirdParty/QuaterniusMedievalVillage/Resources/Medieval/Roof_Front_Brick4.fbx | BuildingModule | 瓦屋 / 学堂 山墙与老虎窗 | Good | Good | Verified | Combine | NEEDS_COMBINE |
| A-027 | Project / QuaterniusMedievalVillage | Roof_Front_Brick6 | unity/Assets/ThirdParty/QuaterniusMedievalVillage/Resources/Medieval/Roof_Front_Brick6.fbx | BuildingModule | 瓦屋 / 学堂 山墙与老虎窗 | Good | Good | Verified | Combine | NEEDS_COMBINE |
| A-028 | Project / QuaterniusMedievalVillage | Roof_Front_Brick8 | unity/Assets/ThirdParty/QuaterniusMedievalVillage/Resources/Medieval/Roof_Front_Brick8.fbx | BuildingModule | 瓦屋 / 学堂 山墙与老虎窗 | Good | Good | Verified | Combine | NEEDS_COMBINE |
| A-029 | Project / QuaterniusMedievalVillage | Roof_Log | unity/Assets/ThirdParty/QuaterniusMedievalVillage/Resources/Medieval/Roof_Log.fbx | BuildingModule | 草棚 / 柴棚 / 伐木营地 屋顶 | Good | Good | Verified | Combine | NEEDS_COMBINE |
| A-030 | Project / QuaterniusMedievalVillage | Roof_RoundTiles_4x4 | unity/Assets/ThirdParty/QuaterniusMedievalVillage/Resources/Medieval/Roof_RoundTiles_4x4.fbx | BuildingModule | 瓦屋 / 仓库 / 粮仓 / 学堂 屋顶 | Good | Good | Verified | Combine | NEEDS_COMBINE |
| A-031 | Project / QuaterniusMedievalVillage | Roof_RoundTiles_4x6 | unity/Assets/ThirdParty/QuaterniusMedievalVillage/Resources/Medieval/Roof_RoundTiles_4x6.fbx | BuildingModule | 瓦屋 / 仓库 / 粮仓 / 学堂 屋顶 | Good | Good | Verified | Combine | NEEDS_COMBINE |
| A-032 | Project / QuaterniusMedievalVillage | Roof_RoundTiles_4x8 | unity/Assets/ThirdParty/QuaterniusMedievalVillage/Resources/Medieval/Roof_RoundTiles_4x8.fbx | BuildingModule | 瓦屋 / 仓库 / 粮仓 / 学堂 屋顶 | Good | Good | Verified | Combine | NEEDS_COMBINE |
| A-033 | Project / QuaterniusMedievalVillage | Roof_RoundTiles_6x10 | unity/Assets/ThirdParty/QuaterniusMedievalVillage/Resources/Medieval/Roof_RoundTiles_6x10.fbx | BuildingModule | 瓦屋 / 仓库 / 粮仓 / 学堂 屋顶 | Good | Good | Verified | Combine | NEEDS_COMBINE |
| A-034 | Project / QuaterniusMedievalVillage | Roof_RoundTiles_6x12 | unity/Assets/ThirdParty/QuaterniusMedievalVillage/Resources/Medieval/Roof_RoundTiles_6x12.fbx | BuildingModule | 瓦屋 / 仓库 / 粮仓 / 学堂 屋顶 | Good | Good | Verified | Combine | NEEDS_COMBINE |
| A-035 | Project / QuaterniusMedievalVillage | Roof_RoundTiles_6x6 | unity/Assets/ThirdParty/QuaterniusMedievalVillage/Resources/Medieval/Roof_RoundTiles_6x6.fbx | BuildingModule | 瓦屋 / 仓库 / 粮仓 / 学堂 屋顶 | Good | Good | Verified | Combine | NEEDS_COMBINE |
| A-036 | Project / QuaterniusMedievalVillage | Roof_RoundTiles_6x8 | unity/Assets/ThirdParty/QuaterniusMedievalVillage/Resources/Medieval/Roof_RoundTiles_6x8.fbx | BuildingModule | 瓦屋 / 仓库 / 粮仓 / 学堂 屋顶 | Good | Good | Verified | Combine | NEEDS_COMBINE |
| A-037 | Project / QuaterniusMedievalVillage | Roof_RoundTiles_8x10 | unity/Assets/ThirdParty/QuaterniusMedievalVillage/Resources/Medieval/Roof_RoundTiles_8x10.fbx | BuildingModule | 瓦屋 / 仓库 / 粮仓 / 学堂 屋顶 | Good | Good | Verified | Combine | NEEDS_COMBINE |
| A-038 | Project / QuaterniusMedievalVillage | Roof_RoundTiles_8x12 | unity/Assets/ThirdParty/QuaterniusMedievalVillage/Resources/Medieval/Roof_RoundTiles_8x12.fbx | BuildingModule | 瓦屋 / 仓库 / 粮仓 / 学堂 屋顶 | Good | Good | Verified | Combine | NEEDS_COMBINE |
| A-039 | Project / QuaterniusMedievalVillage | Roof_RoundTiles_8x8 | unity/Assets/ThirdParty/QuaterniusMedievalVillage/Resources/Medieval/Roof_RoundTiles_8x8.fbx | BuildingModule | 瓦屋 / 仓库 / 粮仓 / 学堂 屋顶 | Good | Good | Verified | Combine | NEEDS_COMBINE |
| A-040 | Project / QuaterniusMedievalVillage | Wall_BottomCover | unity/Assets/ThirdParty/QuaterniusMedievalVillage/Resources/Medieval/Wall_BottomCover.fbx | BuildingModule | 所有 MegaKit 建筑 转角 / 墙脚 | Good | Good | Verified | Combine | NEEDS_COMBINE |
| A-041 | Project / QuaterniusMedievalVillage | Wall_Plaster_Door_Flat | unity/Assets/ThirdParty/QuaterniusMedievalVillage/Resources/Medieval/Wall_Plaster_Door_Flat.fbx | BuildingModule | 木屋 / 瓦屋 / 仓库 / 学堂 / 采集屋 墙体 | Good | Good | Verified | Combine | NEEDS_COMBINE |
| A-042 | Project / QuaterniusMedievalVillage | Wall_Plaster_Door_Round | unity/Assets/ThirdParty/QuaterniusMedievalVillage/Resources/Medieval/Wall_Plaster_Door_Round.fbx | BuildingModule | 木屋 / 瓦屋 / 仓库 / 学堂 / 采集屋 墙体 | Good | Good | Verified | Combine | NEEDS_COMBINE |
| A-043 | Project / QuaterniusMedievalVillage | Wall_Plaster_Straight | unity/Assets/ThirdParty/QuaterniusMedievalVillage/Resources/Medieval/Wall_Plaster_Straight.fbx | BuildingModule | 木屋 / 瓦屋 / 仓库 / 学堂 / 采集屋 墙体 | Good | Good | Verified | Combine | NEEDS_COMBINE |
| A-044 | Project / QuaterniusMedievalVillage | Wall_Plaster_Straight_Base | unity/Assets/ThirdParty/QuaterniusMedievalVillage/Resources/Medieval/Wall_Plaster_Straight_Base.fbx | BuildingModule | 木屋 / 瓦屋 / 仓库 / 学堂 / 采集屋 墙体 | Good | Good | Verified | Combine | NEEDS_COMBINE |
| A-045 | Project / QuaterniusMedievalVillage | Wall_Plaster_Window_Wide_Flat | unity/Assets/ThirdParty/QuaterniusMedievalVillage/Resources/Medieval/Wall_Plaster_Window_Wide_Flat.fbx | BuildingModule | 木屋 / 瓦屋 / 仓库 / 学堂 / 采集屋 墙体 | Good | Good | Verified | Combine | NEEDS_COMBINE |
| A-046 | Project / QuaterniusMedievalVillage | Wall_Plaster_Window_Wide_Round | unity/Assets/ThirdParty/QuaterniusMedievalVillage/Resources/Medieval/Wall_Plaster_Window_Wide_Round.fbx | BuildingModule | 木屋 / 瓦屋 / 仓库 / 学堂 / 采集屋 墙体 | Good | Good | Verified | Combine | NEEDS_COMBINE |
| A-047 | Project / QuaterniusMedievalVillage | Wall_Plaster_WoodGrid | unity/Assets/ThirdParty/QuaterniusMedievalVillage/Resources/Medieval/Wall_Plaster_WoodGrid.fbx | BuildingModule | 木屋 / 瓦屋 / 仓库 / 学堂 / 采集屋 墙体 | Good | Good | Verified | Combine | NEEDS_COMBINE |
| A-048 | Project / QuaterniusMedievalVillage | Wall_UnevenBrick_Door_Flat | unity/Assets/ThirdParty/QuaterniusMedievalVillage/Resources/Medieval/Wall_UnevenBrick_Door_Flat.fbx | BuildingModule | 砖窑 / 瓦屋 墙体 | Good | Good | Verified | Combine | NEEDS_COMBINE |
| A-049 | Project / QuaterniusMedievalVillage | Wall_UnevenBrick_Door_Round | unity/Assets/ThirdParty/QuaterniusMedievalVillage/Resources/Medieval/Wall_UnevenBrick_Door_Round.fbx | BuildingModule | 砖窑 / 瓦屋 墙体 | Good | Good | Verified | Combine | NEEDS_COMBINE |
| A-050 | Project / QuaterniusMedievalVillage | Wall_UnevenBrick_Straight | unity/Assets/ThirdParty/QuaterniusMedievalVillage/Resources/Medieval/Wall_UnevenBrick_Straight.fbx | BuildingModule | 砖窑 / 瓦屋 墙体 | Good | Good | Verified | Combine | NEEDS_COMBINE |
| A-051 | Project / QuaterniusMedievalVillage | Wall_UnevenBrick_Window_Wide_Flat | unity/Assets/ThirdParty/QuaterniusMedievalVillage/Resources/Medieval/Wall_UnevenBrick_Window_Wide_Flat.fbx | BuildingModule | 砖窑 / 瓦屋 墙体 | Good | Good | Verified | Combine | NEEDS_COMBINE |
| A-052 | Project / QuaterniusMedievalVillage | WindowShutters_Wide_Flat_Open | unity/Assets/ThirdParty/QuaterniusMedievalVillage/Resources/Medieval/WindowShutters_Wide_Flat_Open.fbx | BuildingModule | 所有 MegaKit 建筑 门窗 | Good | Good | Verified | Combine | NEEDS_COMBINE |
| A-053 | Project / QuaterniusMedievalVillage | WindowShutters_Wide_Round_Open | unity/Assets/ThirdParty/QuaterniusMedievalVillage/Resources/Medieval/WindowShutters_Wide_Round_Open.fbx | BuildingModule | 所有 MegaKit 建筑 门窗 | Good | Good | Verified | Combine | NEEDS_COMBINE |
| A-054 | Project / QuaterniusMedievalVillage | Window_Wide_Flat1 | unity/Assets/ThirdParty/QuaterniusMedievalVillage/Resources/Medieval/Window_Wide_Flat1.fbx | BuildingModule | 所有 MegaKit 建筑 门窗 | Good | Good | Verified | Combine | NEEDS_COMBINE |
| A-055 | Project / QuaterniusMedievalVillage | Window_Wide_Round1 | unity/Assets/ThirdParty/QuaterniusMedievalVillage/Resources/Medieval/Window_Wide_Round1.fbx | BuildingModule | 所有 MegaKit 建筑 门窗 | Good | Good | Verified | Combine | NEEDS_COMBINE |
| A-056 | Project / QuaterniusNature | Bush_Common | unity/Assets/ThirdParty/QuaterniusNature/Resources/Nature/Bush_Common.fbx | Vegetation | 植被 / 院落点缀 | Good | Good | Verified | None | READY |
| A-057 | Project / QuaterniusNature | Bush_Common_Flowers | unity/Assets/ThirdParty/QuaterniusNature/Resources/Nature/Bush_Common_Flowers.fbx | Vegetation | 植被 / 院落点缀 | Good | Good | Verified | None | READY |
| A-058 | Project / QuaterniusNature | CommonTree_1 | unity/Assets/ThirdParty/QuaterniusNature/Resources/Nature/CommonTree_1.fbx | Vegetation | 资源节点（树）/ 植被（已在用，TreeSystem） | Good | Good | Verified | None | READY |
| A-059 | Project / QuaterniusNature | CommonTree_2 | unity/Assets/ThirdParty/QuaterniusNature/Resources/Nature/CommonTree_2.fbx | Vegetation | 资源节点（树）/ 植被（已在用，TreeSystem） | Good | Good | Verified | None | READY |
| A-060 | Project / QuaterniusNature | CommonTree_3 | unity/Assets/ThirdParty/QuaterniusNature/Resources/Nature/CommonTree_3.fbx | Vegetation | 资源节点（树）/ 植被（已在用，TreeSystem） | Good | Good | Verified | None | READY |
| A-061 | Project / QuaterniusNature | CommonTree_4 | unity/Assets/ThirdParty/QuaterniusNature/Resources/Nature/CommonTree_4.fbx | Vegetation | 资源节点（树）/ 植被（已在用，TreeSystem） | Good | Good | Verified | None | READY |
| A-062 | Project / QuaterniusNature | CommonTree_5 | unity/Assets/ThirdParty/QuaterniusNature/Resources/Nature/CommonTree_5.fbx | Vegetation | 资源节点（树）/ 植被（已在用，TreeSystem） | Good | Good | Verified | None | READY |
| A-063 | Project / QuaterniusNature | DeadTree_1 | unity/Assets/ThirdParty/QuaterniusNature/Resources/Nature/DeadTree_1.fbx | Vegetation | 资源节点（树）/ 植被（已在用，TreeSystem） | Good | Good | Verified | None | READY |
| A-064 | Project / QuaterniusNature | DeadTree_2 | unity/Assets/ThirdParty/QuaterniusNature/Resources/Nature/DeadTree_2.fbx | Vegetation | 资源节点（树）/ 植被（已在用，TreeSystem） | Good | Good | Verified | None | READY |
| A-065 | Project / QuaterniusNature | DeadTree_3 | unity/Assets/ThirdParty/QuaterniusNature/Resources/Nature/DeadTree_3.fbx | Vegetation | 资源节点（树）/ 植被（已在用，TreeSystem） | Good | Good | Verified | None | READY |
| A-066 | Project / QuaterniusNature | DeadTree_4 | unity/Assets/ThirdParty/QuaterniusNature/Resources/Nature/DeadTree_4.fbx | Vegetation | 资源节点（树）/ 植被（已在用，TreeSystem） | Good | Good | Verified | None | READY |
| A-067 | Project / QuaterniusNature | DeadTree_5 | unity/Assets/ThirdParty/QuaterniusNature/Resources/Nature/DeadTree_5.fbx | Vegetation | 资源节点（树）/ 植被（已在用，TreeSystem） | Good | Good | Verified | None | READY |
| A-068 | Project / QuaterniusNature | Fern_1 | unity/Assets/ThirdParty/QuaterniusNature/Resources/Nature/Fern_1.fbx | Vegetation | 植被 / 院落点缀 | Good | Good | Verified | None | READY |
| A-069 | Project / QuaterniusNature | Flower_3_Group | unity/Assets/ThirdParty/QuaterniusNature/Resources/Nature/Flower_3_Group.fbx | Vegetation | 植被 / 院落点缀 | Good | Good | Verified | None | READY |
| A-070 | Project / QuaterniusNature | Flower_4_Group | unity/Assets/ThirdParty/QuaterniusNature/Resources/Nature/Flower_4_Group.fbx | Vegetation | 植被 / 院落点缀 | Good | Good | Verified | None | READY |
| A-071 | Project / QuaterniusNature | Grass_Common_Short | unity/Assets/ThirdParty/QuaterniusNature/Resources/Nature/Grass_Common_Short.fbx | Vegetation | 植被 / 院落点缀 | Good | Good | Verified | None | READY |
| A-072 | Project / QuaterniusNature | Grass_Common_Tall | unity/Assets/ThirdParty/QuaterniusNature/Resources/Nature/Grass_Common_Tall.fbx | Vegetation | 植被 / 院落点缀 | Good | Good | Verified | None | READY |
| A-073 | Project / QuaterniusNature | Grass_Wispy_Short | unity/Assets/ThirdParty/QuaterniusNature/Resources/Nature/Grass_Wispy_Short.fbx | Vegetation | 植被 / 院落点缀 | Good | Good | Verified | None | READY |
| A-074 | Project / QuaterniusNature | Pine_1 | unity/Assets/ThirdParty/QuaterniusNature/Resources/Nature/Pine_1.fbx | Vegetation | 资源节点（树）/ 植被（已在用，TreeSystem） | Good | Good | Verified | None | READY |
| A-075 | Project / QuaterniusNature | Pine_2 | unity/Assets/ThirdParty/QuaterniusNature/Resources/Nature/Pine_2.fbx | Vegetation | 资源节点（树）/ 植被（已在用，TreeSystem） | Good | Good | Verified | None | READY |
| A-076 | Project / QuaterniusNature | Pine_3 | unity/Assets/ThirdParty/QuaterniusNature/Resources/Nature/Pine_3.fbx | Vegetation | 资源节点（树）/ 植被（已在用，TreeSystem） | Good | Good | Verified | None | READY |
| A-077 | Project / QuaterniusNature | Pine_4 | unity/Assets/ThirdParty/QuaterniusNature/Resources/Nature/Pine_4.fbx | Vegetation | 资源节点（树）/ 植被（已在用，TreeSystem） | Good | Good | Verified | None | READY |
| A-078 | Project / QuaterniusNature | Pine_5 | unity/Assets/ThirdParty/QuaterniusNature/Resources/Nature/Pine_5.fbx | Vegetation | 资源节点（树）/ 植被（已在用，TreeSystem） | Good | Good | Verified | None | READY |
| A-079 | Project / QuaterniusNature | Plant_1 | unity/Assets/ThirdParty/QuaterniusNature/Resources/Nature/Plant_1.fbx | Vegetation | 植被 / 院落点缀 | Good | Good | Verified | None | READY |
| A-080 | Project / QuaterniusNature | Rock_Medium_1 | unity/Assets/ThirdParty/QuaterniusNature/Resources/Nature/Rock_Medium_1.fbx | Rock | 资源节点（石）/ 采石场 | Good | Good | Verified | None | READY |
| A-081 | Project / QuaterniusNature | Rock_Medium_2 | unity/Assets/ThirdParty/QuaterniusNature/Resources/Nature/Rock_Medium_2.fbx | Rock | 资源节点（石）/ 采石场 | Good | Good | Verified | None | READY |
| A-082 | Project / QuaterniusNature | Rock_Medium_3 | unity/Assets/ThirdParty/QuaterniusNature/Resources/Nature/Rock_Medium_3.fbx | Rock | 资源节点（石）/ 采石场 | Good | Good | Verified | None | READY |
| A-083 | Project / QuaterniusProps | Bag | unity/Assets/ThirdParty/QuaterniusProps/Resources/Props/Bag.fbx | Prop | 资源堆（粮）/ 采集屋 | Good | Good | Verified | None | READY |
| A-084 | Project / QuaterniusProps | Barrel | unity/Assets/ThirdParty/QuaterniusProps/Resources/Props/Barrel.fbx | Prop | 资源堆 / 院落道具 | Good | Good | Verified | None | READY |
| A-085 | Project / QuaterniusProps | Barrel_Apples | unity/Assets/ThirdParty/QuaterniusProps/Resources/Props/Barrel_Apples.fbx | Prop | 采集屋 / 资源堆 | Good | Good | Verified | None | READY |
| A-086 | Project / QuaterniusProps | Bench | unity/Assets/ThirdParty/QuaterniusProps/Resources/Props/Bench.fbx | Prop | 院落道具 / 学堂 | Good | Good | Verified | None | READY |
| A-087 | Project / QuaterniusProps | Bucket_Wooden_1 | unity/Assets/ThirdParty/QuaterniusProps/Resources/Props/Bucket_Wooden_1.fbx | Prop | 院落道具 / 黏土坑 | Good | Good | Verified | None | READY |
| A-088 | Project / QuaterniusProps | Crate_Wooden | unity/Assets/ThirdParty/QuaterniusProps/Resources/Props/Crate_Wooden.fbx | Prop | 资源堆 / 仓库 | Good | Good | Verified | None | READY |
| A-089 | Project / QuaterniusProps | FarmCrate_Apple | unity/Assets/ThirdParty/QuaterniusProps/Resources/Props/FarmCrate_Apple.fbx | Prop | 采集屋 / 资源堆 | Good | Good | Verified | None | READY |
| A-090 | Project / QuaterniusProps | FarmCrate_Carrot | unity/Assets/ThirdParty/QuaterniusProps/Resources/Props/FarmCrate_Carrot.fbx | Prop | 农田 / 采集屋 | Good | Good | Verified | None | READY |
| A-091 | Project / QuaterniusProps | Stall_Cart_Empty | unity/Assets/ThirdParty/QuaterniusProps/Resources/Props/Stall_Cart_Empty.fbx | Prop | 院落道具 | Good | Good | Verified | None | READY |
| A-092 | Project / QuaterniusProps | Stall_Empty | unity/Assets/ThirdParty/QuaterniusProps/Resources/Props/Stall_Empty.fbx | Prop | 院落道具 | Good | Good | Verified | None | READY |
| A-093 | Project / QuaterniusProps | Torch_Metal | unity/Assets/ThirdParty/QuaterniusProps/Resources/Props/Torch_Metal.fbx | Prop | 院落道具（金属，偏亮） | Partial | Good | Verified | None | READY |
| A-094 | Project / QuaterniusProps | Workbench | unity/Assets/ThirdParty/QuaterniusProps/Resources/Props/Workbench.fbx | Prop | 木工坊 / 院落道具 | Good | Good | Verified | None | READY |

### 5.2 B Kenney（795）

路径相对 `D:\GameDev\3D-Asset-Library\`。

| Asset ID | Source | Original Name | Local Path | Type | Candidate For | Style Fit | Scale Fit | License Status | Processing | Status |
|---|---|---|---|---|---|---|---|---|---|---|
| B-001 | Kenney / Building Kit | barricade-doorway-a | Kenney/Building Kit/Models/FBX format/barricade-doorway-a.fbx | Prop | 不适合（现代 / 科幻构件） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-002 | Kenney / Building Kit | barricade-doorway-b | Kenney/Building Kit/Models/FBX format/barricade-doorway-b.fbx | Prop | 不适合（现代 / 科幻构件） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-003 | Kenney / Building Kit | barricade-doorway-c | Kenney/Building Kit/Models/FBX format/barricade-doorway-c.fbx | Prop | 不适合（现代 / 科幻构件） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-004 | Kenney / Building Kit | barricade-window-a | Kenney/Building Kit/Models/FBX format/barricade-window-a.fbx | Prop | 不适合（现代 / 科幻构件） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-005 | Kenney / Building Kit | barricade-window-b | Kenney/Building Kit/Models/FBX format/barricade-window-b.fbx | Prop | 不适合（现代 / 科幻构件） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-006 | Kenney / Building Kit | barricade-window-c | Kenney/Building Kit/Models/FBX format/barricade-window-c.fbx | Prop | 不适合（现代 / 科幻构件） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-007 | Kenney / Building Kit | border | Kenney/Building Kit/Models/FBX format/border.fbx | Prop | 不适合（现代 / 科幻构件） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-008 | Kenney / Building Kit | border-corner | Kenney/Building Kit/Models/FBX format/border-corner.fbx | Prop | 不适合（现代 / 科幻构件） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-009 | Kenney / Building Kit | border-corner-diagonal | Kenney/Building Kit/Models/FBX format/border-corner-diagonal.fbx | Prop | 不适合（现代 / 科幻构件） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-010 | Kenney / Building Kit | border-corner-round | Kenney/Building Kit/Models/FBX format/border-corner-round.fbx | Prop | 不适合（现代 / 科幻构件） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-011 | Kenney / Building Kit | border-corner-small | Kenney/Building Kit/Models/FBX format/border-corner-small.fbx | Prop | 不适合（现代 / 科幻构件） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-012 | Kenney / Building Kit | border-high | Kenney/Building Kit/Models/FBX format/border-high.fbx | Prop | 不适合（现代 / 科幻构件） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-013 | Kenney / Building Kit | border-high-corner | Kenney/Building Kit/Models/FBX format/border-high-corner.fbx | Prop | 不适合（现代 / 科幻构件） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-014 | Kenney / Building Kit | border-high-corner-diagonal | Kenney/Building Kit/Models/FBX format/border-high-corner-diagonal.fbx | Prop | 不适合（现代 / 科幻构件） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-015 | Kenney / Building Kit | border-high-corner-round | Kenney/Building Kit/Models/FBX format/border-high-corner-round.fbx | Prop | 不适合（现代 / 科幻构件） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-016 | Kenney / Building Kit | border-high-corner-small | Kenney/Building Kit/Models/FBX format/border-high-corner-small.fbx | Prop | 不适合（现代 / 科幻构件） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-017 | Kenney / Building Kit | column | Kenney/Building Kit/Models/FBX format/column.fbx | BuildingModule | MegaKit 墙体备用（风格偏现代） | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-018 | Kenney / Building Kit | column-thin | Kenney/Building Kit/Models/FBX format/column-thin.fbx | BuildingModule | MegaKit 墙体备用（风格偏现代） | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-019 | Kenney / Building Kit | column-wide | Kenney/Building Kit/Models/FBX format/column-wide.fbx | BuildingModule | MegaKit 墙体备用（风格偏现代） | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-020 | Kenney / Building Kit | detail-pipe | Kenney/Building Kit/Models/FBX format/detail-pipe.fbx | Prop | 不适合（现代 / 科幻构件） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-021 | Kenney / Building Kit | door-rotate-round-a | Kenney/Building Kit/Models/FBX format/door-rotate-round-a.fbx | Prop | 不适合（现代 / 科幻构件） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-022 | Kenney / Building Kit | door-rotate-round-b | Kenney/Building Kit/Models/FBX format/door-rotate-round-b.fbx | Prop | 不适合（现代 / 科幻构件） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-023 | Kenney / Building Kit | door-rotate-round-c | Kenney/Building Kit/Models/FBX format/door-rotate-round-c.fbx | Prop | 不适合（现代 / 科幻构件） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-024 | Kenney / Building Kit | door-rotate-round-d | Kenney/Building Kit/Models/FBX format/door-rotate-round-d.fbx | Prop | 不适合（现代 / 科幻构件） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-025 | Kenney / Building Kit | door-rotate-square-a | Kenney/Building Kit/Models/FBX format/door-rotate-square-a.fbx | Prop | 不适合（现代 / 科幻构件） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-026 | Kenney / Building Kit | door-rotate-square-b | Kenney/Building Kit/Models/FBX format/door-rotate-square-b.fbx | Prop | 不适合（现代 / 科幻构件） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-027 | Kenney / Building Kit | door-rotate-square-c | Kenney/Building Kit/Models/FBX format/door-rotate-square-c.fbx | Prop | 不适合（现代 / 科幻构件） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-028 | Kenney / Building Kit | door-rotate-square-d | Kenney/Building Kit/Models/FBX format/door-rotate-square-d.fbx | Prop | 不适合（现代 / 科幻构件） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-029 | Kenney / Building Kit | floor | Kenney/Building Kit/Models/FBX format/floor.fbx | BuildingModule | MegaKit 墙体备用（风格偏现代） | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-030 | Kenney / Building Kit | floor-corner-diagonal | Kenney/Building Kit/Models/FBX format/floor-corner-diagonal.fbx | BuildingModule | MegaKit 墙体备用（风格偏现代） | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-031 | Kenney / Building Kit | floor-corner-round | Kenney/Building Kit/Models/FBX format/floor-corner-round.fbx | BuildingModule | MegaKit 墙体备用（风格偏现代） | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-032 | Kenney / Building Kit | floor-half | Kenney/Building Kit/Models/FBX format/floor-half.fbx | BuildingModule | MegaKit 墙体备用（风格偏现代） | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-033 | Kenney / Building Kit | floor-quarter | Kenney/Building Kit/Models/FBX format/floor-quarter.fbx | BuildingModule | MegaKit 墙体备用（风格偏现代） | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-034 | Kenney / Building Kit | gutter-vertical | Kenney/Building Kit/Models/FBX format/gutter-vertical.fbx | Prop | 不适合（现代 / 科幻构件） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-035 | Kenney / Building Kit | gutter-vertical-bottom | Kenney/Building Kit/Models/FBX format/gutter-vertical-bottom.fbx | Prop | 不适合（现代 / 科幻构件） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-036 | Kenney / Building Kit | gutter-vertical-short | Kenney/Building Kit/Models/FBX format/gutter-vertical-short.fbx | Prop | 不适合（现代 / 科幻构件） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-037 | Kenney / Building Kit | gutter-vertical-top | Kenney/Building Kit/Models/FBX format/gutter-vertical-top.fbx | Prop | 不适合（现代 / 科幻构件） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-038 | Kenney / Building Kit | gutter-vertical-wall | Kenney/Building Kit/Models/FBX format/gutter-vertical-wall.fbx | Prop | 不适合（现代 / 科幻构件） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-039 | Kenney / Building Kit | plating | Kenney/Building Kit/Models/FBX format/plating.fbx | Prop | 不适合（现代 / 科幻构件） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-040 | Kenney / Building Kit | plating-detailed | Kenney/Building Kit/Models/FBX format/plating-detailed.fbx | Prop | 不适合（现代 / 科幻构件） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-041 | Kenney / Building Kit | plating-detailed-wide | Kenney/Building Kit/Models/FBX format/plating-detailed-wide.fbx | Prop | 不适合（现代 / 科幻构件） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-042 | Kenney / Building Kit | plating-wide | Kenney/Building Kit/Models/FBX format/plating-wide.fbx | Prop | 不适合（现代 / 科幻构件） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-043 | Kenney / Building Kit | roof-flat-center | Kenney/Building Kit/Models/FBX format/roof-flat-center.fbx | BuildingModule | MegaKit 墙体备用（风格偏现代） | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-044 | Kenney / Building Kit | roof-flat-corner | Kenney/Building Kit/Models/FBX format/roof-flat-corner.fbx | BuildingModule | MegaKit 墙体备用（风格偏现代） | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-045 | Kenney / Building Kit | roof-flat-corner-inner | Kenney/Building Kit/Models/FBX format/roof-flat-corner-inner.fbx | BuildingModule | MegaKit 墙体备用（风格偏现代） | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-046 | Kenney / Building Kit | roof-flat-patch | Kenney/Building Kit/Models/FBX format/roof-flat-patch.fbx | BuildingModule | MegaKit 墙体备用（风格偏现代） | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-047 | Kenney / Building Kit | roof-flat-patch-large | Kenney/Building Kit/Models/FBX format/roof-flat-patch-large.fbx | BuildingModule | MegaKit 墙体备用（风格偏现代） | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-048 | Kenney / Building Kit | roof-flat-side | Kenney/Building Kit/Models/FBX format/roof-flat-side.fbx | BuildingModule | MegaKit 墙体备用（风格偏现代） | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-049 | Kenney / Building Kit | roof-flat-square | Kenney/Building Kit/Models/FBX format/roof-flat-square.fbx | BuildingModule | MegaKit 墙体备用（风格偏现代） | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-050 | Kenney / Building Kit | stairs-center | Kenney/Building Kit/Models/FBX format/stairs-center.fbx | BuildingModule | MegaKit 墙体备用（风格偏现代） | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-051 | Kenney / Building Kit | stairs-center-short | Kenney/Building Kit/Models/FBX format/stairs-center-short.fbx | BuildingModule | MegaKit 墙体备用（风格偏现代） | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-052 | Kenney / Building Kit | stairs-closed | Kenney/Building Kit/Models/FBX format/stairs-closed.fbx | BuildingModule | MegaKit 墙体备用（风格偏现代） | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-053 | Kenney / Building Kit | stairs-closed-short | Kenney/Building Kit/Models/FBX format/stairs-closed-short.fbx | BuildingModule | MegaKit 墙体备用（风格偏现代） | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-054 | Kenney / Building Kit | stairs-open | Kenney/Building Kit/Models/FBX format/stairs-open.fbx | BuildingModule | MegaKit 墙体备用（风格偏现代） | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-055 | Kenney / Building Kit | stairs-open-short | Kenney/Building Kit/Models/FBX format/stairs-open-short.fbx | BuildingModule | MegaKit 墙体备用（风格偏现代） | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-056 | Kenney / Building Kit | stairs-sides | Kenney/Building Kit/Models/FBX format/stairs-sides.fbx | BuildingModule | MegaKit 墙体备用（风格偏现代） | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-057 | Kenney / Building Kit | stairs-sides-short | Kenney/Building Kit/Models/FBX format/stairs-sides-short.fbx | BuildingModule | MegaKit 墙体备用（风格偏现代） | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-058 | Kenney / Building Kit | wall | Kenney/Building Kit/Models/FBX format/wall.fbx | BuildingModule | MegaKit 墙体备用（风格偏现代） | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-059 | Kenney / Building Kit | wall-corner | Kenney/Building Kit/Models/FBX format/wall-corner.fbx | BuildingModule | MegaKit 墙体备用（风格偏现代） | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-060 | Kenney / Building Kit | wall-corner-column | Kenney/Building Kit/Models/FBX format/wall-corner-column.fbx | BuildingModule | MegaKit 墙体备用（风格偏现代） | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-061 | Kenney / Building Kit | wall-corner-column-bottom | Kenney/Building Kit/Models/FBX format/wall-corner-column-bottom.fbx | BuildingModule | MegaKit 墙体备用（风格偏现代） | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-062 | Kenney / Building Kit | wall-corner-column-small | Kenney/Building Kit/Models/FBX format/wall-corner-column-small.fbx | BuildingModule | MegaKit 墙体备用（风格偏现代） | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-063 | Kenney / Building Kit | wall-corner-column-small-bottom | Kenney/Building Kit/Models/FBX format/wall-corner-column-small-bottom.fbx | BuildingModule | MegaKit 墙体备用（风格偏现代） | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-064 | Kenney / Building Kit | wall-corner-diagonal | Kenney/Building Kit/Models/FBX format/wall-corner-diagonal.fbx | BuildingModule | MegaKit 墙体备用（风格偏现代） | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-065 | Kenney / Building Kit | wall-corner-round | Kenney/Building Kit/Models/FBX format/wall-corner-round.fbx | BuildingModule | MegaKit 墙体备用（风格偏现代） | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-066 | Kenney / Building Kit | wall-doorway-round | Kenney/Building Kit/Models/FBX format/wall-doorway-round.fbx | BuildingModule | MegaKit 墙体备用（风格偏现代） | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-067 | Kenney / Building Kit | wall-doorway-square | Kenney/Building Kit/Models/FBX format/wall-doorway-square.fbx | BuildingModule | MegaKit 墙体备用（风格偏现代） | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-068 | Kenney / Building Kit | wall-doorway-wide-round | Kenney/Building Kit/Models/FBX format/wall-doorway-wide-round.fbx | BuildingModule | MegaKit 墙体备用（风格偏现代） | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-069 | Kenney / Building Kit | wall-doorway-wide-square | Kenney/Building Kit/Models/FBX format/wall-doorway-wide-square.fbx | BuildingModule | MegaKit 墙体备用（风格偏现代） | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-070 | Kenney / Building Kit | wall-half | Kenney/Building Kit/Models/FBX format/wall-half.fbx | BuildingModule | MegaKit 墙体备用（风格偏现代） | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-071 | Kenney / Building Kit | wall-low | Kenney/Building Kit/Models/FBX format/wall-low.fbx | BuildingModule | MegaKit 墙体备用（风格偏现代） | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-072 | Kenney / Building Kit | wall-window-round | Kenney/Building Kit/Models/FBX format/wall-window-round.fbx | BuildingModule | MegaKit 墙体备用（风格偏现代） | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-073 | Kenney / Building Kit | wall-window-round-detailed | Kenney/Building Kit/Models/FBX format/wall-window-round-detailed.fbx | BuildingModule | MegaKit 墙体备用（风格偏现代） | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-074 | Kenney / Building Kit | wall-window-square | Kenney/Building Kit/Models/FBX format/wall-window-square.fbx | BuildingModule | MegaKit 墙体备用（风格偏现代） | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-075 | Kenney / Building Kit | wall-window-square-detailed | Kenney/Building Kit/Models/FBX format/wall-window-square-detailed.fbx | BuildingModule | MegaKit 墙体备用（风格偏现代） | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-076 | Kenney / Building Kit | wall-window-wide-round | Kenney/Building Kit/Models/FBX format/wall-window-wide-round.fbx | BuildingModule | MegaKit 墙体备用（风格偏现代） | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-077 | Kenney / Building Kit | wall-window-wide-round-detailed | Kenney/Building Kit/Models/FBX format/wall-window-wide-round-detailed.fbx | BuildingModule | MegaKit 墙体备用（风格偏现代） | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-078 | Kenney / Building Kit | wall-window-wide-square | Kenney/Building Kit/Models/FBX format/wall-window-wide-square.fbx | BuildingModule | MegaKit 墙体备用（风格偏现代） | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-079 | Kenney / Building Kit | wall-window-wide-square-detailed | Kenney/Building Kit/Models/FBX format/wall-window-wide-square-detailed.fbx | BuildingModule | MegaKit 墙体备用（风格偏现代） | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-080 | Kenney / Fantasy Town Kit | balcony-wall | Kenney/Fantasy Town Kit/Models/FBX format/balcony-wall.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-081 | Kenney / Fantasy Town Kit | balcony-wall-fence | Kenney/Fantasy Town Kit/Models/FBX format/balcony-wall-fence.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-082 | Kenney / Fantasy Town Kit | banner-green | Kenney/Fantasy Town Kit/Models/FBX format/banner-green.fbx | Prop | 装饰（不在第一批，偏城镇） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-083 | Kenney / Fantasy Town Kit | banner-red | Kenney/Fantasy Town Kit/Models/FBX format/banner-red.fbx | Prop | 装饰（不在第一批，偏城镇） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-084 | Kenney / Fantasy Town Kit | blade | Kenney/Fantasy Town Kit/Models/FBX format/blade.fbx | Prop | 院落道具 备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-085 | Kenney / Fantasy Town Kit | cart | Kenney/Fantasy Town Kit/Models/FBX format/cart.fbx | Prop | 院落道具 备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-086 | Kenney / Fantasy Town Kit | cart-high | Kenney/Fantasy Town Kit/Models/FBX format/cart-high.fbx | Prop | 院落道具 备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-087 | Kenney / Fantasy Town Kit | chimney | Kenney/Fantasy Town Kit/Models/FBX format/chimney.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-088 | Kenney / Fantasy Town Kit | chimney-base | Kenney/Fantasy Town Kit/Models/FBX format/chimney-base.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-089 | Kenney / Fantasy Town Kit | chimney-top | Kenney/Fantasy Town Kit/Models/FBX format/chimney-top.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-090 | Kenney / Fantasy Town Kit | fence | Kenney/Fantasy Town Kit/Models/FBX format/fence.fbx | Prop | 院落道具 备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-091 | Kenney / Fantasy Town Kit | fence-broken | Kenney/Fantasy Town Kit/Models/FBX format/fence-broken.fbx | Prop | 院落道具 备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-092 | Kenney / Fantasy Town Kit | fence-curved | Kenney/Fantasy Town Kit/Models/FBX format/fence-curved.fbx | Prop | 院落道具 备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-093 | Kenney / Fantasy Town Kit | fence-gate | Kenney/Fantasy Town Kit/Models/FBX format/fence-gate.fbx | Prop | 院落道具 备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-094 | Kenney / Fantasy Town Kit | fountain-center | Kenney/Fantasy Town Kit/Models/FBX format/fountain-center.fbx | Prop | 装饰（不在第一批，偏城镇） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-095 | Kenney / Fantasy Town Kit | fountain-corner | Kenney/Fantasy Town Kit/Models/FBX format/fountain-corner.fbx | Prop | 装饰（不在第一批，偏城镇） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-096 | Kenney / Fantasy Town Kit | fountain-corner-inner | Kenney/Fantasy Town Kit/Models/FBX format/fountain-corner-inner.fbx | Prop | 装饰（不在第一批，偏城镇） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-097 | Kenney / Fantasy Town Kit | fountain-corner-inner-square | Kenney/Fantasy Town Kit/Models/FBX format/fountain-corner-inner-square.fbx | Prop | 装饰（不在第一批，偏城镇） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-098 | Kenney / Fantasy Town Kit | fountain-curved | Kenney/Fantasy Town Kit/Models/FBX format/fountain-curved.fbx | Prop | 装饰（不在第一批，偏城镇） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-099 | Kenney / Fantasy Town Kit | fountain-edge | Kenney/Fantasy Town Kit/Models/FBX format/fountain-edge.fbx | Prop | 装饰（不在第一批，偏城镇） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-100 | Kenney / Fantasy Town Kit | fountain-round | Kenney/Fantasy Town Kit/Models/FBX format/fountain-round.fbx | Prop | 装饰（不在第一批，偏城镇） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-101 | Kenney / Fantasy Town Kit | fountain-round-detail | Kenney/Fantasy Town Kit/Models/FBX format/fountain-round-detail.fbx | Prop | 装饰（不在第一批，偏城镇） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-102 | Kenney / Fantasy Town Kit | fountain-square | Kenney/Fantasy Town Kit/Models/FBX format/fountain-square.fbx | Prop | 装饰（不在第一批，偏城镇） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-103 | Kenney / Fantasy Town Kit | fountain-square-detail | Kenney/Fantasy Town Kit/Models/FBX format/fountain-square-detail.fbx | Prop | 装饰（不在第一批，偏城镇） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-104 | Kenney / Fantasy Town Kit | hedge | Kenney/Fantasy Town Kit/Models/FBX format/hedge.fbx | Vegetation | 植被 备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-105 | Kenney / Fantasy Town Kit | hedge-curved | Kenney/Fantasy Town Kit/Models/FBX format/hedge-curved.fbx | Vegetation | 植被 备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-106 | Kenney / Fantasy Town Kit | hedge-gate | Kenney/Fantasy Town Kit/Models/FBX format/hedge-gate.fbx | Vegetation | 植被 备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-107 | Kenney / Fantasy Town Kit | hedge-large | Kenney/Fantasy Town Kit/Models/FBX format/hedge-large.fbx | Vegetation | 植被 备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-108 | Kenney / Fantasy Town Kit | hedge-large-curved | Kenney/Fantasy Town Kit/Models/FBX format/hedge-large-curved.fbx | Vegetation | 植被 备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-109 | Kenney / Fantasy Town Kit | hedge-large-gate | Kenney/Fantasy Town Kit/Models/FBX format/hedge-large-gate.fbx | Vegetation | 植被 备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-110 | Kenney / Fantasy Town Kit | lantern | Kenney/Fantasy Town Kit/Models/FBX format/lantern.fbx | Prop | 院落道具 备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-111 | Kenney / Fantasy Town Kit | overhang | Kenney/Fantasy Town Kit/Models/FBX format/overhang.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-112 | Kenney / Fantasy Town Kit | pillar-stone | Kenney/Fantasy Town Kit/Models/FBX format/pillar-stone.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-113 | Kenney / Fantasy Town Kit | pillar-wood | Kenney/Fantasy Town Kit/Models/FBX format/pillar-wood.fbx | BuildingModule | 施工阶段（脚手架）/ 柴棚立柱 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-114 | Kenney / Fantasy Town Kit | planks | Kenney/Fantasy Town Kit/Models/FBX format/planks.fbx | BuildingModule | 施工阶段（脚手架）/ 柴棚立柱 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-115 | Kenney / Fantasy Town Kit | planks-half | Kenney/Fantasy Town Kit/Models/FBX format/planks-half.fbx | BuildingModule | 施工阶段（脚手架）/ 柴棚立柱 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-116 | Kenney / Fantasy Town Kit | planks-opening | Kenney/Fantasy Town Kit/Models/FBX format/planks-opening.fbx | BuildingModule | 施工阶段（脚手架）/ 柴棚立柱 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-117 | Kenney / Fantasy Town Kit | poles | Kenney/Fantasy Town Kit/Models/FBX format/poles.fbx | BuildingModule | 施工阶段（脚手架）/ 柴棚立柱 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-118 | Kenney / Fantasy Town Kit | poles-horizontal | Kenney/Fantasy Town Kit/Models/FBX format/poles-horizontal.fbx | BuildingModule | 施工阶段（脚手架）/ 柴棚立柱 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-119 | Kenney / Fantasy Town Kit | road | Kenney/Fantasy Town Kit/Models/FBX format/road.fbx | Road | 网格道路 备用（石板路） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-120 | Kenney / Fantasy Town Kit | road-bend | Kenney/Fantasy Town Kit/Models/FBX format/road-bend.fbx | Road | 网格道路 备用（石板路） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-121 | Kenney / Fantasy Town Kit | road-corner | Kenney/Fantasy Town Kit/Models/FBX format/road-corner.fbx | Road | 网格道路 备用（石板路） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-122 | Kenney / Fantasy Town Kit | road-corner-inner | Kenney/Fantasy Town Kit/Models/FBX format/road-corner-inner.fbx | Road | 网格道路 备用（石板路） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-123 | Kenney / Fantasy Town Kit | road-curb | Kenney/Fantasy Town Kit/Models/FBX format/road-curb.fbx | Road | 网格道路 备用（石板路） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-124 | Kenney / Fantasy Town Kit | road-curb-end | Kenney/Fantasy Town Kit/Models/FBX format/road-curb-end.fbx | Road | 网格道路 备用（石板路） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-125 | Kenney / Fantasy Town Kit | road-edge | Kenney/Fantasy Town Kit/Models/FBX format/road-edge.fbx | Road | 网格道路 备用（石板路） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-126 | Kenney / Fantasy Town Kit | road-edge-slope | Kenney/Fantasy Town Kit/Models/FBX format/road-edge-slope.fbx | Road | 网格道路 备用（石板路） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-127 | Kenney / Fantasy Town Kit | road-slope | Kenney/Fantasy Town Kit/Models/FBX format/road-slope.fbx | Road | 网格道路 备用（石板路） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-128 | Kenney / Fantasy Town Kit | rock-large | Kenney/Fantasy Town Kit/Models/FBX format/rock-large.fbx | Rock | 资源节点（石）备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-129 | Kenney / Fantasy Town Kit | rock-small | Kenney/Fantasy Town Kit/Models/FBX format/rock-small.fbx | Rock | 资源节点（石）备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-130 | Kenney / Fantasy Town Kit | rock-wide | Kenney/Fantasy Town Kit/Models/FBX format/rock-wide.fbx | Rock | 资源节点（石）备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-131 | Kenney / Fantasy Town Kit | roof | Kenney/Fantasy Town Kit/Models/FBX format/roof.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-132 | Kenney / Fantasy Town Kit | roof-corner | Kenney/Fantasy Town Kit/Models/FBX format/roof-corner.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-133 | Kenney / Fantasy Town Kit | roof-corner-inner | Kenney/Fantasy Town Kit/Models/FBX format/roof-corner-inner.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-134 | Kenney / Fantasy Town Kit | roof-corner-round | Kenney/Fantasy Town Kit/Models/FBX format/roof-corner-round.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-135 | Kenney / Fantasy Town Kit | roof-flat | Kenney/Fantasy Town Kit/Models/FBX format/roof-flat.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-136 | Kenney / Fantasy Town Kit | roof-gable | Kenney/Fantasy Town Kit/Models/FBX format/roof-gable.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-137 | Kenney / Fantasy Town Kit | roof-gable-detail | Kenney/Fantasy Town Kit/Models/FBX format/roof-gable-detail.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-138 | Kenney / Fantasy Town Kit | roof-gable-end | Kenney/Fantasy Town Kit/Models/FBX format/roof-gable-end.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-139 | Kenney / Fantasy Town Kit | roof-gable-top | Kenney/Fantasy Town Kit/Models/FBX format/roof-gable-top.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-140 | Kenney / Fantasy Town Kit | roof-high | Kenney/Fantasy Town Kit/Models/FBX format/roof-high.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-141 | Kenney / Fantasy Town Kit | roof-high-corner | Kenney/Fantasy Town Kit/Models/FBX format/roof-high-corner.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-142 | Kenney / Fantasy Town Kit | roof-high-corner-round | Kenney/Fantasy Town Kit/Models/FBX format/roof-high-corner-round.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-143 | Kenney / Fantasy Town Kit | roof-high-cornerinner | Kenney/Fantasy Town Kit/Models/FBX format/roof-high-cornerinner.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-144 | Kenney / Fantasy Town Kit | roof-high-flat | Kenney/Fantasy Town Kit/Models/FBX format/roof-high-flat.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-145 | Kenney / Fantasy Town Kit | roof-high-gable | Kenney/Fantasy Town Kit/Models/FBX format/roof-high-gable.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-146 | Kenney / Fantasy Town Kit | roof-high-gable-detail | Kenney/Fantasy Town Kit/Models/FBX format/roof-high-gable-detail.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-147 | Kenney / Fantasy Town Kit | roof-high-gable-end | Kenney/Fantasy Town Kit/Models/FBX format/roof-high-gable-end.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-148 | Kenney / Fantasy Town Kit | roof-high-gable-top | Kenney/Fantasy Town Kit/Models/FBX format/roof-high-gable-top.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-149 | Kenney / Fantasy Town Kit | roof-high-left | Kenney/Fantasy Town Kit/Models/FBX format/roof-high-left.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-150 | Kenney / Fantasy Town Kit | roof-high-point | Kenney/Fantasy Town Kit/Models/FBX format/roof-high-point.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-151 | Kenney / Fantasy Town Kit | roof-high-right | Kenney/Fantasy Town Kit/Models/FBX format/roof-high-right.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-152 | Kenney / Fantasy Town Kit | roof-high-window | Kenney/Fantasy Town Kit/Models/FBX format/roof-high-window.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-153 | Kenney / Fantasy Town Kit | roof-left | Kenney/Fantasy Town Kit/Models/FBX format/roof-left.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-154 | Kenney / Fantasy Town Kit | roof-point | Kenney/Fantasy Town Kit/Models/FBX format/roof-point.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-155 | Kenney / Fantasy Town Kit | roof-right | Kenney/Fantasy Town Kit/Models/FBX format/roof-right.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-156 | Kenney / Fantasy Town Kit | roof-window | Kenney/Fantasy Town Kit/Models/FBX format/roof-window.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-157 | Kenney / Fantasy Town Kit | stairs-full | Kenney/Fantasy Town Kit/Models/FBX format/stairs-full.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-158 | Kenney / Fantasy Town Kit | stairs-full-corner-inner | Kenney/Fantasy Town Kit/Models/FBX format/stairs-full-corner-inner.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-159 | Kenney / Fantasy Town Kit | stairs-full-corner-outer | Kenney/Fantasy Town Kit/Models/FBX format/stairs-full-corner-outer.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-160 | Kenney / Fantasy Town Kit | stairs-stone | Kenney/Fantasy Town Kit/Models/FBX format/stairs-stone.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-161 | Kenney / Fantasy Town Kit | stairs-stone-corner | Kenney/Fantasy Town Kit/Models/FBX format/stairs-stone-corner.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-162 | Kenney / Fantasy Town Kit | stairs-stone-handrail | Kenney/Fantasy Town Kit/Models/FBX format/stairs-stone-handrail.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-163 | Kenney / Fantasy Town Kit | stairs-stone-round | Kenney/Fantasy Town Kit/Models/FBX format/stairs-stone-round.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-164 | Kenney / Fantasy Town Kit | stairs-wide-stone | Kenney/Fantasy Town Kit/Models/FBX format/stairs-wide-stone.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-165 | Kenney / Fantasy Town Kit | stairs-wide-stone-handrail | Kenney/Fantasy Town Kit/Models/FBX format/stairs-wide-stone-handrail.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-166 | Kenney / Fantasy Town Kit | stairs-wide-wood | Kenney/Fantasy Town Kit/Models/FBX format/stairs-wide-wood.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-167 | Kenney / Fantasy Town Kit | stairs-wide-wood-handrail | Kenney/Fantasy Town Kit/Models/FBX format/stairs-wide-wood-handrail.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-168 | Kenney / Fantasy Town Kit | stairs-wood | Kenney/Fantasy Town Kit/Models/FBX format/stairs-wood.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-169 | Kenney / Fantasy Town Kit | stairs-wood-handrail | Kenney/Fantasy Town Kit/Models/FBX format/stairs-wood-handrail.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-170 | Kenney / Fantasy Town Kit | stall | Kenney/Fantasy Town Kit/Models/FBX format/stall.fbx | Prop | 院落道具 备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-171 | Kenney / Fantasy Town Kit | stall-bench | Kenney/Fantasy Town Kit/Models/FBX format/stall-bench.fbx | Prop | 院落道具 备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-172 | Kenney / Fantasy Town Kit | stall-green | Kenney/Fantasy Town Kit/Models/FBX format/stall-green.fbx | Prop | 院落道具 备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-173 | Kenney / Fantasy Town Kit | stall-red | Kenney/Fantasy Town Kit/Models/FBX format/stall-red.fbx | Prop | 院落道具 备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-174 | Kenney / Fantasy Town Kit | stall-stool | Kenney/Fantasy Town Kit/Models/FBX format/stall-stool.fbx | Prop | 院落道具 备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-175 | Kenney / Fantasy Town Kit | tree | Kenney/Fantasy Town Kit/Models/FBX format/tree.fbx | Vegetation | 植被 备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-176 | Kenney / Fantasy Town Kit | tree-crooked | Kenney/Fantasy Town Kit/Models/FBX format/tree-crooked.fbx | Vegetation | 植被 备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-177 | Kenney / Fantasy Town Kit | tree-high | Kenney/Fantasy Town Kit/Models/FBX format/tree-high.fbx | Vegetation | 植被 备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-178 | Kenney / Fantasy Town Kit | tree-high-crooked | Kenney/Fantasy Town Kit/Models/FBX format/tree-high-crooked.fbx | Vegetation | 植被 备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-179 | Kenney / Fantasy Town Kit | tree-high-round | Kenney/Fantasy Town Kit/Models/FBX format/tree-high-round.fbx | Vegetation | 植被 备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-180 | Kenney / Fantasy Town Kit | wall | Kenney/Fantasy Town Kit/Models/FBX format/wall.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-181 | Kenney / Fantasy Town Kit | wall-arch | Kenney/Fantasy Town Kit/Models/FBX format/wall-arch.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-182 | Kenney / Fantasy Town Kit | wall-arch-top | Kenney/Fantasy Town Kit/Models/FBX format/wall-arch-top.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-183 | Kenney / Fantasy Town Kit | wall-arch-top-detail | Kenney/Fantasy Town Kit/Models/FBX format/wall-arch-top-detail.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-184 | Kenney / Fantasy Town Kit | wall-block | Kenney/Fantasy Town Kit/Models/FBX format/wall-block.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-185 | Kenney / Fantasy Town Kit | wall-block-half | Kenney/Fantasy Town Kit/Models/FBX format/wall-block-half.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-186 | Kenney / Fantasy Town Kit | wall-broken | Kenney/Fantasy Town Kit/Models/FBX format/wall-broken.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-187 | Kenney / Fantasy Town Kit | wall-corner | Kenney/Fantasy Town Kit/Models/FBX format/wall-corner.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-188 | Kenney / Fantasy Town Kit | wall-corner-detail | Kenney/Fantasy Town Kit/Models/FBX format/wall-corner-detail.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-189 | Kenney / Fantasy Town Kit | wall-corner-diagonal | Kenney/Fantasy Town Kit/Models/FBX format/wall-corner-diagonal.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-190 | Kenney / Fantasy Town Kit | wall-corner-diagonal-half | Kenney/Fantasy Town Kit/Models/FBX format/wall-corner-diagonal-half.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-191 | Kenney / Fantasy Town Kit | wall-corner-edge | Kenney/Fantasy Town Kit/Models/FBX format/wall-corner-edge.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-192 | Kenney / Fantasy Town Kit | wall-curved | Kenney/Fantasy Town Kit/Models/FBX format/wall-curved.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-193 | Kenney / Fantasy Town Kit | wall-detail-cross | Kenney/Fantasy Town Kit/Models/FBX format/wall-detail-cross.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-194 | Kenney / Fantasy Town Kit | wall-detail-diagonal | Kenney/Fantasy Town Kit/Models/FBX format/wall-detail-diagonal.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-195 | Kenney / Fantasy Town Kit | wall-detail-horizontal | Kenney/Fantasy Town Kit/Models/FBX format/wall-detail-horizontal.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-196 | Kenney / Fantasy Town Kit | wall-diagonal | Kenney/Fantasy Town Kit/Models/FBX format/wall-diagonal.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-197 | Kenney / Fantasy Town Kit | wall-door | Kenney/Fantasy Town Kit/Models/FBX format/wall-door.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-198 | Kenney / Fantasy Town Kit | wall-doorway-base | Kenney/Fantasy Town Kit/Models/FBX format/wall-doorway-base.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-199 | Kenney / Fantasy Town Kit | wall-doorway-round | Kenney/Fantasy Town Kit/Models/FBX format/wall-doorway-round.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-200 | Kenney / Fantasy Town Kit | wall-doorway-square | Kenney/Fantasy Town Kit/Models/FBX format/wall-doorway-square.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-201 | Kenney / Fantasy Town Kit | wall-doorway-square-wide | Kenney/Fantasy Town Kit/Models/FBX format/wall-doorway-square-wide.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-202 | Kenney / Fantasy Town Kit | wall-doorway-square-wide-curved | Kenney/Fantasy Town Kit/Models/FBX format/wall-doorway-square-wide-curved.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-203 | Kenney / Fantasy Town Kit | wall-half | Kenney/Fantasy Town Kit/Models/FBX format/wall-half.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-204 | Kenney / Fantasy Town Kit | wall-rounded | Kenney/Fantasy Town Kit/Models/FBX format/wall-rounded.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-205 | Kenney / Fantasy Town Kit | wall-side | Kenney/Fantasy Town Kit/Models/FBX format/wall-side.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-206 | Kenney / Fantasy Town Kit | wall-slope | Kenney/Fantasy Town Kit/Models/FBX format/wall-slope.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-207 | Kenney / Fantasy Town Kit | wall-window-glass | Kenney/Fantasy Town Kit/Models/FBX format/wall-window-glass.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-208 | Kenney / Fantasy Town Kit | wall-window-round | Kenney/Fantasy Town Kit/Models/FBX format/wall-window-round.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-209 | Kenney / Fantasy Town Kit | wall-window-shutters | Kenney/Fantasy Town Kit/Models/FBX format/wall-window-shutters.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-210 | Kenney / Fantasy Town Kit | wall-window-small | Kenney/Fantasy Town Kit/Models/FBX format/wall-window-small.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-211 | Kenney / Fantasy Town Kit | wall-window-stone | Kenney/Fantasy Town Kit/Models/FBX format/wall-window-stone.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-212 | Kenney / Fantasy Town Kit | wall-wood | Kenney/Fantasy Town Kit/Models/FBX format/wall-wood.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-213 | Kenney / Fantasy Town Kit | wall-wood-arch | Kenney/Fantasy Town Kit/Models/FBX format/wall-wood-arch.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-214 | Kenney / Fantasy Town Kit | wall-wood-arch-top | Kenney/Fantasy Town Kit/Models/FBX format/wall-wood-arch-top.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-215 | Kenney / Fantasy Town Kit | wall-wood-arch-top-detail | Kenney/Fantasy Town Kit/Models/FBX format/wall-wood-arch-top-detail.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-216 | Kenney / Fantasy Town Kit | wall-wood-block | Kenney/Fantasy Town Kit/Models/FBX format/wall-wood-block.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-217 | Kenney / Fantasy Town Kit | wall-wood-block-half | Kenney/Fantasy Town Kit/Models/FBX format/wall-wood-block-half.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-218 | Kenney / Fantasy Town Kit | wall-wood-broken | Kenney/Fantasy Town Kit/Models/FBX format/wall-wood-broken.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-219 | Kenney / Fantasy Town Kit | wall-wood-corner | Kenney/Fantasy Town Kit/Models/FBX format/wall-wood-corner.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-220 | Kenney / Fantasy Town Kit | wall-wood-corner-diagonal | Kenney/Fantasy Town Kit/Models/FBX format/wall-wood-corner-diagonal.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-221 | Kenney / Fantasy Town Kit | wall-wood-corner-diagonal-half | Kenney/Fantasy Town Kit/Models/FBX format/wall-wood-corner-diagonal-half.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-222 | Kenney / Fantasy Town Kit | wall-wood-corner-edge | Kenney/Fantasy Town Kit/Models/FBX format/wall-wood-corner-edge.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-223 | Kenney / Fantasy Town Kit | wall-wood-curved | Kenney/Fantasy Town Kit/Models/FBX format/wall-wood-curved.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-224 | Kenney / Fantasy Town Kit | wall-wood-detail-cross | Kenney/Fantasy Town Kit/Models/FBX format/wall-wood-detail-cross.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-225 | Kenney / Fantasy Town Kit | wall-wood-detail-diagonal | Kenney/Fantasy Town Kit/Models/FBX format/wall-wood-detail-diagonal.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-226 | Kenney / Fantasy Town Kit | wall-wood-detail-horizontal | Kenney/Fantasy Town Kit/Models/FBX format/wall-wood-detail-horizontal.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-227 | Kenney / Fantasy Town Kit | wall-wood-diagonal | Kenney/Fantasy Town Kit/Models/FBX format/wall-wood-diagonal.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-228 | Kenney / Fantasy Town Kit | wall-wood-door | Kenney/Fantasy Town Kit/Models/FBX format/wall-wood-door.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-229 | Kenney / Fantasy Town Kit | wall-wood-doorway-base | Kenney/Fantasy Town Kit/Models/FBX format/wall-wood-doorway-base.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-230 | Kenney / Fantasy Town Kit | wall-wood-doorway-round | Kenney/Fantasy Town Kit/Models/FBX format/wall-wood-doorway-round.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-231 | Kenney / Fantasy Town Kit | wall-wood-doorway-square | Kenney/Fantasy Town Kit/Models/FBX format/wall-wood-doorway-square.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-232 | Kenney / Fantasy Town Kit | wall-wood-doorway-square-wide | Kenney/Fantasy Town Kit/Models/FBX format/wall-wood-doorway-square-wide.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-233 | Kenney / Fantasy Town Kit | wall-wood-doorway-square-wide-curved | Kenney/Fantasy Town Kit/Models/FBX format/wall-wood-doorway-square-wide-curved.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-234 | Kenney / Fantasy Town Kit | wall-wood-half | Kenney/Fantasy Town Kit/Models/FBX format/wall-wood-half.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-235 | Kenney / Fantasy Town Kit | wall-wood-rounded | Kenney/Fantasy Town Kit/Models/FBX format/wall-wood-rounded.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-236 | Kenney / Fantasy Town Kit | wall-wood-side | Kenney/Fantasy Town Kit/Models/FBX format/wall-wood-side.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-237 | Kenney / Fantasy Town Kit | wall-wood-slope | Kenney/Fantasy Town Kit/Models/FBX format/wall-wood-slope.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-238 | Kenney / Fantasy Town Kit | wall-wood-window-glass | Kenney/Fantasy Town Kit/Models/FBX format/wall-wood-window-glass.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-239 | Kenney / Fantasy Town Kit | wall-wood-window-round | Kenney/Fantasy Town Kit/Models/FBX format/wall-wood-window-round.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-240 | Kenney / Fantasy Town Kit | wall-wood-window-shutters | Kenney/Fantasy Town Kit/Models/FBX format/wall-wood-window-shutters.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-241 | Kenney / Fantasy Town Kit | wall-wood-window-small | Kenney/Fantasy Town Kit/Models/FBX format/wall-wood-window-small.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-242 | Kenney / Fantasy Town Kit | wall-wood-window-stone | Kenney/Fantasy Town Kit/Models/FBX format/wall-wood-window-stone.fbx | BuildingModule | MegaKit 墙体 / 屋顶 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-243 | Kenney / Fantasy Town Kit | watermill | Kenney/Fantasy Town Kit/Models/FBX format/watermill.fbx | Building | 整栋建筑（不在第一批） | Partial | Needs Scale | Verified | Blender | NEEDS_BLENDER |
| B-244 | Kenney / Fantasy Town Kit | watermill-wide | Kenney/Fantasy Town Kit/Models/FBX format/watermill-wide.fbx | Building | 整栋建筑（不在第一批） | Partial | Needs Scale | Verified | Blender | NEEDS_BLENDER |
| B-245 | Kenney / Fantasy Town Kit | wheel | Kenney/Fantasy Town Kit/Models/FBX format/wheel.fbx | Prop | 院落道具 备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-246 | Kenney / Fantasy Town Kit | windmill | Kenney/Fantasy Town Kit/Models/FBX format/windmill.fbx | Building | 整栋建筑（不在第一批） | Partial | Needs Scale | Verified | Blender | NEEDS_BLENDER |
| B-247 | Kenney / Furniture Kit | bathroomCabinet | Kenney/Furniture Kit/Models/FBX format/bathroomCabinet.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-248 | Kenney / Furniture Kit | bathroomCabinetDrawer | Kenney/Furniture Kit/Models/FBX format/bathroomCabinetDrawer.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-249 | Kenney / Furniture Kit | bathroomMirror | Kenney/Furniture Kit/Models/FBX format/bathroomMirror.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-250 | Kenney / Furniture Kit | bathroomSink | Kenney/Furniture Kit/Models/FBX format/bathroomSink.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-251 | Kenney / Furniture Kit | bathroomSinkSquare | Kenney/Furniture Kit/Models/FBX format/bathroomSinkSquare.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-252 | Kenney / Furniture Kit | bathtub | Kenney/Furniture Kit/Models/FBX format/bathtub.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-253 | Kenney / Furniture Kit | bear | Kenney/Furniture Kit/Models/FBX format/bear.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-254 | Kenney / Furniture Kit | bedBunk | Kenney/Furniture Kit/Models/FBX format/bedBunk.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-255 | Kenney / Furniture Kit | bedDouble | Kenney/Furniture Kit/Models/FBX format/bedDouble.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-256 | Kenney / Furniture Kit | bedSingle | Kenney/Furniture Kit/Models/FBX format/bedSingle.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-257 | Kenney / Furniture Kit | bench | Kenney/Furniture Kit/Models/FBX format/bench.fbx | Prop | 室内 / 院落道具 备用（偏现代） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-258 | Kenney / Furniture Kit | benchCushion | Kenney/Furniture Kit/Models/FBX format/benchCushion.fbx | Prop | 室内 / 院落道具 备用（偏现代） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-259 | Kenney / Furniture Kit | benchCushionLow | Kenney/Furniture Kit/Models/FBX format/benchCushionLow.fbx | Prop | 室内 / 院落道具 备用（偏现代） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-260 | Kenney / Furniture Kit | bookcaseClosed | Kenney/Furniture Kit/Models/FBX format/bookcaseClosed.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-261 | Kenney / Furniture Kit | bookcaseClosedDoors | Kenney/Furniture Kit/Models/FBX format/bookcaseClosedDoors.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-262 | Kenney / Furniture Kit | bookcaseClosedWide | Kenney/Furniture Kit/Models/FBX format/bookcaseClosedWide.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-263 | Kenney / Furniture Kit | bookcaseOpen | Kenney/Furniture Kit/Models/FBX format/bookcaseOpen.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-264 | Kenney / Furniture Kit | bookcaseOpenLow | Kenney/Furniture Kit/Models/FBX format/bookcaseOpenLow.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-265 | Kenney / Furniture Kit | books | Kenney/Furniture Kit/Models/FBX format/books.fbx | Prop | 室内 / 院落道具 备用（偏现代） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-266 | Kenney / Furniture Kit | cabinetBed | Kenney/Furniture Kit/Models/FBX format/cabinetBed.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-267 | Kenney / Furniture Kit | cabinetBedDrawer | Kenney/Furniture Kit/Models/FBX format/cabinetBedDrawer.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-268 | Kenney / Furniture Kit | cabinetBedDrawerTable | Kenney/Furniture Kit/Models/FBX format/cabinetBedDrawerTable.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-269 | Kenney / Furniture Kit | cabinetTelevision | Kenney/Furniture Kit/Models/FBX format/cabinetTelevision.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-270 | Kenney / Furniture Kit | cabinetTelevisionDoors | Kenney/Furniture Kit/Models/FBX format/cabinetTelevisionDoors.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-271 | Kenney / Furniture Kit | cardboardBoxClosed | Kenney/Furniture Kit/Models/FBX format/cardboardBoxClosed.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-272 | Kenney / Furniture Kit | cardboardBoxOpen | Kenney/Furniture Kit/Models/FBX format/cardboardBoxOpen.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-273 | Kenney / Furniture Kit | ceilingFan | Kenney/Furniture Kit/Models/FBX format/ceilingFan.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-274 | Kenney / Furniture Kit | chair | Kenney/Furniture Kit/Models/FBX format/chair.fbx | Prop | 室内 / 院落道具 备用（偏现代） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-275 | Kenney / Furniture Kit | chairCushion | Kenney/Furniture Kit/Models/FBX format/chairCushion.fbx | Prop | 室内 / 院落道具 备用（偏现代） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-276 | Kenney / Furniture Kit | chairDesk | Kenney/Furniture Kit/Models/FBX format/chairDesk.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-277 | Kenney / Furniture Kit | chairModernCushion | Kenney/Furniture Kit/Models/FBX format/chairModernCushion.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-278 | Kenney / Furniture Kit | chairModernFrameCushion | Kenney/Furniture Kit/Models/FBX format/chairModernFrameCushion.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-279 | Kenney / Furniture Kit | chairRounded | Kenney/Furniture Kit/Models/FBX format/chairRounded.fbx | Prop | 室内 / 院落道具 备用（偏现代） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-280 | Kenney / Furniture Kit | coatRack | Kenney/Furniture Kit/Models/FBX format/coatRack.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-281 | Kenney / Furniture Kit | coatRackStanding | Kenney/Furniture Kit/Models/FBX format/coatRackStanding.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-282 | Kenney / Furniture Kit | computerKeyboard | Kenney/Furniture Kit/Models/FBX format/computerKeyboard.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-283 | Kenney / Furniture Kit | computerMouse | Kenney/Furniture Kit/Models/FBX format/computerMouse.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-284 | Kenney / Furniture Kit | computerScreen | Kenney/Furniture Kit/Models/FBX format/computerScreen.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-285 | Kenney / Furniture Kit | desk | Kenney/Furniture Kit/Models/FBX format/desk.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-286 | Kenney / Furniture Kit | deskCorner | Kenney/Furniture Kit/Models/FBX format/deskCorner.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-287 | Kenney / Furniture Kit | doorway | Kenney/Furniture Kit/Models/FBX format/doorway.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-288 | Kenney / Furniture Kit | doorwayFront | Kenney/Furniture Kit/Models/FBX format/doorwayFront.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-289 | Kenney / Furniture Kit | doorwayOpen | Kenney/Furniture Kit/Models/FBX format/doorwayOpen.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-290 | Kenney / Furniture Kit | dryer | Kenney/Furniture Kit/Models/FBX format/dryer.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-291 | Kenney / Furniture Kit | floorCorner | Kenney/Furniture Kit/Models/FBX format/floorCorner.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-292 | Kenney / Furniture Kit | floorCornerRound | Kenney/Furniture Kit/Models/FBX format/floorCornerRound.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-293 | Kenney / Furniture Kit | floorFull | Kenney/Furniture Kit/Models/FBX format/floorFull.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-294 | Kenney / Furniture Kit | floorHalf | Kenney/Furniture Kit/Models/FBX format/floorHalf.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-295 | Kenney / Furniture Kit | hoodLarge | Kenney/Furniture Kit/Models/FBX format/hoodLarge.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-296 | Kenney / Furniture Kit | hoodModern | Kenney/Furniture Kit/Models/FBX format/hoodModern.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-297 | Kenney / Furniture Kit | kitchenBar | Kenney/Furniture Kit/Models/FBX format/kitchenBar.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-298 | Kenney / Furniture Kit | kitchenBarEnd | Kenney/Furniture Kit/Models/FBX format/kitchenBarEnd.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-299 | Kenney / Furniture Kit | kitchenBlender | Kenney/Furniture Kit/Models/FBX format/kitchenBlender.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-300 | Kenney / Furniture Kit | kitchenCabinet | Kenney/Furniture Kit/Models/FBX format/kitchenCabinet.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-301 | Kenney / Furniture Kit | kitchenCabinetCornerInner | Kenney/Furniture Kit/Models/FBX format/kitchenCabinetCornerInner.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-302 | Kenney / Furniture Kit | kitchenCabinetCornerRound | Kenney/Furniture Kit/Models/FBX format/kitchenCabinetCornerRound.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-303 | Kenney / Furniture Kit | kitchenCabinetDrawer | Kenney/Furniture Kit/Models/FBX format/kitchenCabinetDrawer.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-304 | Kenney / Furniture Kit | kitchenCabinetUpper | Kenney/Furniture Kit/Models/FBX format/kitchenCabinetUpper.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-305 | Kenney / Furniture Kit | kitchenCabinetUpperCorner | Kenney/Furniture Kit/Models/FBX format/kitchenCabinetUpperCorner.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-306 | Kenney / Furniture Kit | kitchenCabinetUpperDouble | Kenney/Furniture Kit/Models/FBX format/kitchenCabinetUpperDouble.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-307 | Kenney / Furniture Kit | kitchenCabinetUpperLow | Kenney/Furniture Kit/Models/FBX format/kitchenCabinetUpperLow.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-308 | Kenney / Furniture Kit | kitchenCoffeeMachine | Kenney/Furniture Kit/Models/FBX format/kitchenCoffeeMachine.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-309 | Kenney / Furniture Kit | kitchenFridge | Kenney/Furniture Kit/Models/FBX format/kitchenFridge.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-310 | Kenney / Furniture Kit | kitchenFridgeBuiltIn | Kenney/Furniture Kit/Models/FBX format/kitchenFridgeBuiltIn.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-311 | Kenney / Furniture Kit | kitchenFridgeLarge | Kenney/Furniture Kit/Models/FBX format/kitchenFridgeLarge.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-312 | Kenney / Furniture Kit | kitchenFridgeSmall | Kenney/Furniture Kit/Models/FBX format/kitchenFridgeSmall.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-313 | Kenney / Furniture Kit | kitchenMicrowave | Kenney/Furniture Kit/Models/FBX format/kitchenMicrowave.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-314 | Kenney / Furniture Kit | kitchenSink | Kenney/Furniture Kit/Models/FBX format/kitchenSink.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-315 | Kenney / Furniture Kit | kitchenStove | Kenney/Furniture Kit/Models/FBX format/kitchenStove.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-316 | Kenney / Furniture Kit | kitchenStoveElectric | Kenney/Furniture Kit/Models/FBX format/kitchenStoveElectric.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-317 | Kenney / Furniture Kit | lampRoundFloor | Kenney/Furniture Kit/Models/FBX format/lampRoundFloor.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-318 | Kenney / Furniture Kit | lampRoundTable | Kenney/Furniture Kit/Models/FBX format/lampRoundTable.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-319 | Kenney / Furniture Kit | lampSquareCeiling | Kenney/Furniture Kit/Models/FBX format/lampSquareCeiling.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-320 | Kenney / Furniture Kit | lampSquareFloor | Kenney/Furniture Kit/Models/FBX format/lampSquareFloor.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-321 | Kenney / Furniture Kit | lampSquareTable | Kenney/Furniture Kit/Models/FBX format/lampSquareTable.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-322 | Kenney / Furniture Kit | lampWall | Kenney/Furniture Kit/Models/FBX format/lampWall.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-323 | Kenney / Furniture Kit | laptop | Kenney/Furniture Kit/Models/FBX format/laptop.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-324 | Kenney / Furniture Kit | loungeChair | Kenney/Furniture Kit/Models/FBX format/loungeChair.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-325 | Kenney / Furniture Kit | loungeChairRelax | Kenney/Furniture Kit/Models/FBX format/loungeChairRelax.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-326 | Kenney / Furniture Kit | loungeDesignChair | Kenney/Furniture Kit/Models/FBX format/loungeDesignChair.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-327 | Kenney / Furniture Kit | loungeDesignSofa | Kenney/Furniture Kit/Models/FBX format/loungeDesignSofa.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-328 | Kenney / Furniture Kit | loungeDesignSofaCorner | Kenney/Furniture Kit/Models/FBX format/loungeDesignSofaCorner.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-329 | Kenney / Furniture Kit | loungeSofa | Kenney/Furniture Kit/Models/FBX format/loungeSofa.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-330 | Kenney / Furniture Kit | loungeSofaCorner | Kenney/Furniture Kit/Models/FBX format/loungeSofaCorner.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-331 | Kenney / Furniture Kit | loungeSofaLong | Kenney/Furniture Kit/Models/FBX format/loungeSofaLong.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-332 | Kenney / Furniture Kit | loungeSofaOttoman | Kenney/Furniture Kit/Models/FBX format/loungeSofaOttoman.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-333 | Kenney / Furniture Kit | paneling | Kenney/Furniture Kit/Models/FBX format/paneling.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-334 | Kenney / Furniture Kit | pillow | Kenney/Furniture Kit/Models/FBX format/pillow.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-335 | Kenney / Furniture Kit | pillowBlue | Kenney/Furniture Kit/Models/FBX format/pillowBlue.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-336 | Kenney / Furniture Kit | pillowBlueLong | Kenney/Furniture Kit/Models/FBX format/pillowBlueLong.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-337 | Kenney / Furniture Kit | pillowLong | Kenney/Furniture Kit/Models/FBX format/pillowLong.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-338 | Kenney / Furniture Kit | plantSmall1 | Kenney/Furniture Kit/Models/FBX format/plantSmall1.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-339 | Kenney / Furniture Kit | plantSmall2 | Kenney/Furniture Kit/Models/FBX format/plantSmall2.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-340 | Kenney / Furniture Kit | plantSmall3 | Kenney/Furniture Kit/Models/FBX format/plantSmall3.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-341 | Kenney / Furniture Kit | pottedPlant | Kenney/Furniture Kit/Models/FBX format/pottedPlant.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-342 | Kenney / Furniture Kit | radio | Kenney/Furniture Kit/Models/FBX format/radio.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-343 | Kenney / Furniture Kit | rugDoormat | Kenney/Furniture Kit/Models/FBX format/rugDoormat.fbx | Prop | 室内 / 院落道具 备用（偏现代） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-344 | Kenney / Furniture Kit | rugRectangle | Kenney/Furniture Kit/Models/FBX format/rugRectangle.fbx | Prop | 室内 / 院落道具 备用（偏现代） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-345 | Kenney / Furniture Kit | rugRound | Kenney/Furniture Kit/Models/FBX format/rugRound.fbx | Prop | 室内 / 院落道具 备用（偏现代） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-346 | Kenney / Furniture Kit | rugRounded | Kenney/Furniture Kit/Models/FBX format/rugRounded.fbx | Prop | 室内 / 院落道具 备用（偏现代） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-347 | Kenney / Furniture Kit | rugSquare | Kenney/Furniture Kit/Models/FBX format/rugSquare.fbx | Prop | 室内 / 院落道具 备用（偏现代） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-348 | Kenney / Furniture Kit | shower | Kenney/Furniture Kit/Models/FBX format/shower.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-349 | Kenney / Furniture Kit | showerRound | Kenney/Furniture Kit/Models/FBX format/showerRound.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-350 | Kenney / Furniture Kit | sideTable | Kenney/Furniture Kit/Models/FBX format/sideTable.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-351 | Kenney / Furniture Kit | sideTableDrawers | Kenney/Furniture Kit/Models/FBX format/sideTableDrawers.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-352 | Kenney / Furniture Kit | speaker | Kenney/Furniture Kit/Models/FBX format/speaker.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-353 | Kenney / Furniture Kit | speakerSmall | Kenney/Furniture Kit/Models/FBX format/speakerSmall.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-354 | Kenney / Furniture Kit | stairs | Kenney/Furniture Kit/Models/FBX format/stairs.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-355 | Kenney / Furniture Kit | stairsCorner | Kenney/Furniture Kit/Models/FBX format/stairsCorner.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-356 | Kenney / Furniture Kit | stairsOpen | Kenney/Furniture Kit/Models/FBX format/stairsOpen.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-357 | Kenney / Furniture Kit | stairsOpenSingle | Kenney/Furniture Kit/Models/FBX format/stairsOpenSingle.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-358 | Kenney / Furniture Kit | stoolBar | Kenney/Furniture Kit/Models/FBX format/stoolBar.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-359 | Kenney / Furniture Kit | stoolBarSquare | Kenney/Furniture Kit/Models/FBX format/stoolBarSquare.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-360 | Kenney / Furniture Kit | table | Kenney/Furniture Kit/Models/FBX format/table.fbx | Prop | 室内 / 院落道具 备用（偏现代） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-361 | Kenney / Furniture Kit | tableCloth | Kenney/Furniture Kit/Models/FBX format/tableCloth.fbx | Prop | 室内 / 院落道具 备用（偏现代） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-362 | Kenney / Furniture Kit | tableCoffee | Kenney/Furniture Kit/Models/FBX format/tableCoffee.fbx | Prop | 室内 / 院落道具 备用（偏现代） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-363 | Kenney / Furniture Kit | tableCoffeeGlass | Kenney/Furniture Kit/Models/FBX format/tableCoffeeGlass.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-364 | Kenney / Furniture Kit | tableCoffeeGlassSquare | Kenney/Furniture Kit/Models/FBX format/tableCoffeeGlassSquare.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-365 | Kenney / Furniture Kit | tableCoffeeSquare | Kenney/Furniture Kit/Models/FBX format/tableCoffeeSquare.fbx | Prop | 室内 / 院落道具 备用（偏现代） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-366 | Kenney / Furniture Kit | tableCross | Kenney/Furniture Kit/Models/FBX format/tableCross.fbx | Prop | 室内 / 院落道具 备用（偏现代） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-367 | Kenney / Furniture Kit | tableCrossCloth | Kenney/Furniture Kit/Models/FBX format/tableCrossCloth.fbx | Prop | 室内 / 院落道具 备用（偏现代） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-368 | Kenney / Furniture Kit | tableGlass | Kenney/Furniture Kit/Models/FBX format/tableGlass.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-369 | Kenney / Furniture Kit | tableRound | Kenney/Furniture Kit/Models/FBX format/tableRound.fbx | Prop | 室内 / 院落道具 备用（偏现代） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-370 | Kenney / Furniture Kit | televisionAntenna | Kenney/Furniture Kit/Models/FBX format/televisionAntenna.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-371 | Kenney / Furniture Kit | televisionModern | Kenney/Furniture Kit/Models/FBX format/televisionModern.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-372 | Kenney / Furniture Kit | televisionVintage | Kenney/Furniture Kit/Models/FBX format/televisionVintage.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-373 | Kenney / Furniture Kit | toaster | Kenney/Furniture Kit/Models/FBX format/toaster.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-374 | Kenney / Furniture Kit | toilet | Kenney/Furniture Kit/Models/FBX format/toilet.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-375 | Kenney / Furniture Kit | toiletSquare | Kenney/Furniture Kit/Models/FBX format/toiletSquare.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-376 | Kenney / Furniture Kit | trashcan | Kenney/Furniture Kit/Models/FBX format/trashcan.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-377 | Kenney / Furniture Kit | wall | Kenney/Furniture Kit/Models/FBX format/wall.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-378 | Kenney / Furniture Kit | wallCorner | Kenney/Furniture Kit/Models/FBX format/wallCorner.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-379 | Kenney / Furniture Kit | wallCornerRond | Kenney/Furniture Kit/Models/FBX format/wallCornerRond.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-380 | Kenney / Furniture Kit | wallDoorway | Kenney/Furniture Kit/Models/FBX format/wallDoorway.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-381 | Kenney / Furniture Kit | wallDoorwayWide | Kenney/Furniture Kit/Models/FBX format/wallDoorwayWide.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-382 | Kenney / Furniture Kit | wallHalf | Kenney/Furniture Kit/Models/FBX format/wallHalf.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-383 | Kenney / Furniture Kit | wallWindow | Kenney/Furniture Kit/Models/FBX format/wallWindow.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-384 | Kenney / Furniture Kit | wallWindowSlide | Kenney/Furniture Kit/Models/FBX format/wallWindowSlide.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-385 | Kenney / Furniture Kit | washer | Kenney/Furniture Kit/Models/FBX format/washer.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-386 | Kenney / Furniture Kit | washerDryerStacked | Kenney/Furniture Kit/Models/FBX format/washerDryerStacked.fbx | Prop | 不适合（现代室内家具） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-387 | Kenney / Nature Kit | bed | Kenney/Nature Kit/Models/FBX format/bed.fbx | Prop | 不适合（雕像 / 地块平台） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-388 | Kenney / Nature Kit | bed_floor | Kenney/Nature Kit/Models/FBX format/bed_floor.fbx | Prop | 不适合（雕像 / 地块平台） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-389 | Kenney / Nature Kit | bridge_center_stone | Kenney/Nature Kit/Models/FBX format/bridge_center_stone.fbx | Bridge | 桥（石，备用） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-390 | Kenney / Nature Kit | bridge_center_stoneRound | Kenney/Nature Kit/Models/FBX format/bridge_center_stoneRound.fbx | Bridge | 桥（石，备用） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-391 | Kenney / Nature Kit | bridge_center_wood | Kenney/Nature Kit/Models/FBX format/bridge_center_wood.fbx | Bridge | 木桥 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-392 | Kenney / Nature Kit | bridge_center_woodRound | Kenney/Nature Kit/Models/FBX format/bridge_center_woodRound.fbx | Bridge | 木桥 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-393 | Kenney / Nature Kit | bridge_side_stone | Kenney/Nature Kit/Models/FBX format/bridge_side_stone.fbx | Bridge | 桥（石，备用） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-394 | Kenney / Nature Kit | bridge_side_stoneRound | Kenney/Nature Kit/Models/FBX format/bridge_side_stoneRound.fbx | Bridge | 桥（石，备用） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-395 | Kenney / Nature Kit | bridge_side_wood | Kenney/Nature Kit/Models/FBX format/bridge_side_wood.fbx | Bridge | 木桥 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-396 | Kenney / Nature Kit | bridge_side_woodRound | Kenney/Nature Kit/Models/FBX format/bridge_side_woodRound.fbx | Bridge | 木桥 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-397 | Kenney / Nature Kit | bridge_stone | Kenney/Nature Kit/Models/FBX format/bridge_stone.fbx | Bridge | 桥（石，备用） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-398 | Kenney / Nature Kit | bridge_stoneNarrow | Kenney/Nature Kit/Models/FBX format/bridge_stoneNarrow.fbx | Bridge | 桥（石，备用） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-399 | Kenney / Nature Kit | bridge_stoneRound | Kenney/Nature Kit/Models/FBX format/bridge_stoneRound.fbx | Bridge | 桥（石，备用） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-400 | Kenney / Nature Kit | bridge_stoneRoundNarrow | Kenney/Nature Kit/Models/FBX format/bridge_stoneRoundNarrow.fbx | Bridge | 桥（石，备用） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-401 | Kenney / Nature Kit | bridge_wood | Kenney/Nature Kit/Models/FBX format/bridge_wood.fbx | Bridge | 木桥 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-402 | Kenney / Nature Kit | bridge_woodNarrow | Kenney/Nature Kit/Models/FBX format/bridge_woodNarrow.fbx | Bridge | 木桥 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-403 | Kenney / Nature Kit | bridge_woodRound | Kenney/Nature Kit/Models/FBX format/bridge_woodRound.fbx | Bridge | 木桥 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-404 | Kenney / Nature Kit | bridge_woodRoundNarrow | Kenney/Nature Kit/Models/FBX format/bridge_woodRoundNarrow.fbx | Bridge | 木桥 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-405 | Kenney / Nature Kit | cactus_short | Kenney/Nature Kit/Models/FBX format/cactus_short.fbx | Vegetation | 不适合（热带 / 沙漠植被） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-406 | Kenney / Nature Kit | cactus_tall | Kenney/Nature Kit/Models/FBX format/cactus_tall.fbx | Vegetation | 不适合（热带 / 沙漠植被） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-407 | Kenney / Nature Kit | campfire_bricks | Kenney/Nature Kit/Models/FBX format/campfire_bricks.fbx | Prop | 院落道具 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-408 | Kenney / Nature Kit | campfire_logs | Kenney/Nature Kit/Models/FBX format/campfire_logs.fbx | Prop | 院落道具 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-409 | Kenney / Nature Kit | campfire_planks | Kenney/Nature Kit/Models/FBX format/campfire_planks.fbx | Prop | 院落道具 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-410 | Kenney / Nature Kit | campfire_stones | Kenney/Nature Kit/Models/FBX format/campfire_stones.fbx | Prop | 院落道具 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-411 | Kenney / Nature Kit | canoe | Kenney/Nature Kit/Models/FBX format/canoe.fbx | Prop | 院落道具 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-412 | Kenney / Nature Kit | canoe_paddle | Kenney/Nature Kit/Models/FBX format/canoe_paddle.fbx | Prop | 院落道具 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-413 | Kenney / Nature Kit | cliff_blockCave_rock | Kenney/Nature Kit/Models/FBX format/cliff_blockCave_rock.fbx | Terrain | 采石场（崖面）/ 地形 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-414 | Kenney / Nature Kit | cliff_blockCave_stone | Kenney/Nature Kit/Models/FBX format/cliff_blockCave_stone.fbx | Terrain | 采石场（崖面）/ 地形 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-415 | Kenney / Nature Kit | cliff_blockDiagonal_rock | Kenney/Nature Kit/Models/FBX format/cliff_blockDiagonal_rock.fbx | Terrain | 采石场（崖面）/ 地形 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-416 | Kenney / Nature Kit | cliff_blockDiagonal_stone | Kenney/Nature Kit/Models/FBX format/cliff_blockDiagonal_stone.fbx | Terrain | 采石场（崖面）/ 地形 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-417 | Kenney / Nature Kit | cliff_blockHalf_rock | Kenney/Nature Kit/Models/FBX format/cliff_blockHalf_rock.fbx | Terrain | 采石场（崖面）/ 地形 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-418 | Kenney / Nature Kit | cliff_blockHalf_stone | Kenney/Nature Kit/Models/FBX format/cliff_blockHalf_stone.fbx | Terrain | 采石场（崖面）/ 地形 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-419 | Kenney / Nature Kit | cliff_blockQuarter_rock | Kenney/Nature Kit/Models/FBX format/cliff_blockQuarter_rock.fbx | Terrain | 采石场（崖面）/ 地形 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-420 | Kenney / Nature Kit | cliff_blockQuarter_stone | Kenney/Nature Kit/Models/FBX format/cliff_blockQuarter_stone.fbx | Terrain | 采石场（崖面）/ 地形 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-421 | Kenney / Nature Kit | cliff_blockSlopeHalfWalls_rock | Kenney/Nature Kit/Models/FBX format/cliff_blockSlopeHalfWalls_rock.fbx | Terrain | 采石场（崖面）/ 地形 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-422 | Kenney / Nature Kit | cliff_blockSlopeHalfWalls_stone | Kenney/Nature Kit/Models/FBX format/cliff_blockSlopeHalfWalls_stone.fbx | Terrain | 采石场（崖面）/ 地形 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-423 | Kenney / Nature Kit | cliff_blockSlopeWalls_rock | Kenney/Nature Kit/Models/FBX format/cliff_blockSlopeWalls_rock.fbx | Terrain | 采石场（崖面）/ 地形 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-424 | Kenney / Nature Kit | cliff_blockSlopeWalls_stone | Kenney/Nature Kit/Models/FBX format/cliff_blockSlopeWalls_stone.fbx | Terrain | 采石场（崖面）/ 地形 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-425 | Kenney / Nature Kit | cliff_blockSlope_rock | Kenney/Nature Kit/Models/FBX format/cliff_blockSlope_rock.fbx | Terrain | 采石场（崖面）/ 地形 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-426 | Kenney / Nature Kit | cliff_blockSlope_stone | Kenney/Nature Kit/Models/FBX format/cliff_blockSlope_stone.fbx | Terrain | 采石场（崖面）/ 地形 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-427 | Kenney / Nature Kit | cliff_block_rock | Kenney/Nature Kit/Models/FBX format/cliff_block_rock.fbx | Terrain | 采石场（崖面）/ 地形 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-428 | Kenney / Nature Kit | cliff_block_stone | Kenney/Nature Kit/Models/FBX format/cliff_block_stone.fbx | Terrain | 采石场（崖面）/ 地形 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-429 | Kenney / Nature Kit | cliff_cave_rock | Kenney/Nature Kit/Models/FBX format/cliff_cave_rock.fbx | Terrain | 采石场（崖面）/ 地形 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-430 | Kenney / Nature Kit | cliff_cave_stone | Kenney/Nature Kit/Models/FBX format/cliff_cave_stone.fbx | Terrain | 采石场（崖面）/ 地形 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-431 | Kenney / Nature Kit | cliff_cornerInnerLarge_rock | Kenney/Nature Kit/Models/FBX format/cliff_cornerInnerLarge_rock.fbx | Terrain | 采石场（崖面）/ 地形 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-432 | Kenney / Nature Kit | cliff_cornerInnerLarge_stone | Kenney/Nature Kit/Models/FBX format/cliff_cornerInnerLarge_stone.fbx | Terrain | 采石场（崖面）/ 地形 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-433 | Kenney / Nature Kit | cliff_cornerInnerTop_rock | Kenney/Nature Kit/Models/FBX format/cliff_cornerInnerTop_rock.fbx | Terrain | 采石场（崖面）/ 地形 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-434 | Kenney / Nature Kit | cliff_cornerInnerTop_stone | Kenney/Nature Kit/Models/FBX format/cliff_cornerInnerTop_stone.fbx | Terrain | 采石场（崖面）/ 地形 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-435 | Kenney / Nature Kit | cliff_cornerInner_rock | Kenney/Nature Kit/Models/FBX format/cliff_cornerInner_rock.fbx | Terrain | 采石场（崖面）/ 地形 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-436 | Kenney / Nature Kit | cliff_cornerInner_stone | Kenney/Nature Kit/Models/FBX format/cliff_cornerInner_stone.fbx | Terrain | 采石场（崖面）/ 地形 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-437 | Kenney / Nature Kit | cliff_cornerLarge_rock | Kenney/Nature Kit/Models/FBX format/cliff_cornerLarge_rock.fbx | Terrain | 采石场（崖面）/ 地形 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-438 | Kenney / Nature Kit | cliff_cornerLarge_stone | Kenney/Nature Kit/Models/FBX format/cliff_cornerLarge_stone.fbx | Terrain | 采石场（崖面）/ 地形 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-439 | Kenney / Nature Kit | cliff_cornerTop_rock | Kenney/Nature Kit/Models/FBX format/cliff_cornerTop_rock.fbx | Terrain | 采石场（崖面）/ 地形 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-440 | Kenney / Nature Kit | cliff_cornerTop_stone | Kenney/Nature Kit/Models/FBX format/cliff_cornerTop_stone.fbx | Terrain | 采石场（崖面）/ 地形 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-441 | Kenney / Nature Kit | cliff_corner_rock | Kenney/Nature Kit/Models/FBX format/cliff_corner_rock.fbx | Terrain | 采石场（崖面）/ 地形 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-442 | Kenney / Nature Kit | cliff_corner_stone | Kenney/Nature Kit/Models/FBX format/cliff_corner_stone.fbx | Terrain | 采石场（崖面）/ 地形 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-443 | Kenney / Nature Kit | cliff_diagonal_rock | Kenney/Nature Kit/Models/FBX format/cliff_diagonal_rock.fbx | Terrain | 采石场（崖面）/ 地形 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-444 | Kenney / Nature Kit | cliff_diagonal_stone | Kenney/Nature Kit/Models/FBX format/cliff_diagonal_stone.fbx | Terrain | 采石场（崖面）/ 地形 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-445 | Kenney / Nature Kit | cliff_halfCornerInner_rock | Kenney/Nature Kit/Models/FBX format/cliff_halfCornerInner_rock.fbx | Terrain | 采石场（崖面）/ 地形 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-446 | Kenney / Nature Kit | cliff_halfCornerInner_stone | Kenney/Nature Kit/Models/FBX format/cliff_halfCornerInner_stone.fbx | Terrain | 采石场（崖面）/ 地形 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-447 | Kenney / Nature Kit | cliff_halfCorner_rock | Kenney/Nature Kit/Models/FBX format/cliff_halfCorner_rock.fbx | Terrain | 采石场（崖面）/ 地形 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-448 | Kenney / Nature Kit | cliff_halfCorner_stone | Kenney/Nature Kit/Models/FBX format/cliff_halfCorner_stone.fbx | Terrain | 采石场（崖面）/ 地形 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-449 | Kenney / Nature Kit | cliff_half_rock | Kenney/Nature Kit/Models/FBX format/cliff_half_rock.fbx | Terrain | 采石场（崖面）/ 地形 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-450 | Kenney / Nature Kit | cliff_half_stone | Kenney/Nature Kit/Models/FBX format/cliff_half_stone.fbx | Terrain | 采石场（崖面）/ 地形 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-451 | Kenney / Nature Kit | cliff_large_rock | Kenney/Nature Kit/Models/FBX format/cliff_large_rock.fbx | Terrain | 采石场（崖面）/ 地形 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-452 | Kenney / Nature Kit | cliff_large_stone | Kenney/Nature Kit/Models/FBX format/cliff_large_stone.fbx | Terrain | 采石场（崖面）/ 地形 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-453 | Kenney / Nature Kit | cliff_rock | Kenney/Nature Kit/Models/FBX format/cliff_rock.fbx | Terrain | 采石场（崖面）/ 地形 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-454 | Kenney / Nature Kit | cliff_stepsCornerInner_rock | Kenney/Nature Kit/Models/FBX format/cliff_stepsCornerInner_rock.fbx | Terrain | 采石场（崖面）/ 地形 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-455 | Kenney / Nature Kit | cliff_stepsCornerInner_stone | Kenney/Nature Kit/Models/FBX format/cliff_stepsCornerInner_stone.fbx | Terrain | 采石场（崖面）/ 地形 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-456 | Kenney / Nature Kit | cliff_stepsCorner_rock | Kenney/Nature Kit/Models/FBX format/cliff_stepsCorner_rock.fbx | Terrain | 采石场（崖面）/ 地形 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-457 | Kenney / Nature Kit | cliff_stepsCorner_stone | Kenney/Nature Kit/Models/FBX format/cliff_stepsCorner_stone.fbx | Terrain | 采石场（崖面）/ 地形 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-458 | Kenney / Nature Kit | cliff_steps_rock | Kenney/Nature Kit/Models/FBX format/cliff_steps_rock.fbx | Terrain | 采石场（崖面）/ 地形 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-459 | Kenney / Nature Kit | cliff_steps_stone | Kenney/Nature Kit/Models/FBX format/cliff_steps_stone.fbx | Terrain | 采石场（崖面）/ 地形 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-460 | Kenney / Nature Kit | cliff_stone | Kenney/Nature Kit/Models/FBX format/cliff_stone.fbx | Terrain | 采石场（崖面）/ 地形 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-461 | Kenney / Nature Kit | cliff_topDiagonal_rock | Kenney/Nature Kit/Models/FBX format/cliff_topDiagonal_rock.fbx | Terrain | 采石场（崖面）/ 地形 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-462 | Kenney / Nature Kit | cliff_topDiagonal_stone | Kenney/Nature Kit/Models/FBX format/cliff_topDiagonal_stone.fbx | Terrain | 采石场（崖面）/ 地形 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-463 | Kenney / Nature Kit | cliff_top_rock | Kenney/Nature Kit/Models/FBX format/cliff_top_rock.fbx | Terrain | 采石场（崖面）/ 地形 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-464 | Kenney / Nature Kit | cliff_top_stone | Kenney/Nature Kit/Models/FBX format/cliff_top_stone.fbx | Terrain | 采石场（崖面）/ 地形 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-465 | Kenney / Nature Kit | cliff_waterfallTop_rock | Kenney/Nature Kit/Models/FBX format/cliff_waterfallTop_rock.fbx | Terrain | 采石场（崖面）/ 地形 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-466 | Kenney / Nature Kit | cliff_waterfallTop_stone | Kenney/Nature Kit/Models/FBX format/cliff_waterfallTop_stone.fbx | Terrain | 采石场（崖面）/ 地形 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-467 | Kenney / Nature Kit | cliff_waterfall_rock | Kenney/Nature Kit/Models/FBX format/cliff_waterfall_rock.fbx | Terrain | 采石场（崖面）/ 地形 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-468 | Kenney / Nature Kit | cliff_waterfall_stone | Kenney/Nature Kit/Models/FBX format/cliff_waterfall_stone.fbx | Terrain | 采石场（崖面）/ 地形 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-469 | Kenney / Nature Kit | crop_carrot | Kenney/Nature Kit/Models/FBX format/crop_carrot.fbx | Crop | 农田作物 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-470 | Kenney / Nature Kit | crop_melon | Kenney/Nature Kit/Models/FBX format/crop_melon.fbx | Crop | 农田作物 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-471 | Kenney / Nature Kit | crop_pumpkin | Kenney/Nature Kit/Models/FBX format/crop_pumpkin.fbx | Crop | 农田作物 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-472 | Kenney / Nature Kit | crop_turnip | Kenney/Nature Kit/Models/FBX format/crop_turnip.fbx | Crop | 农田作物 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-473 | Kenney / Nature Kit | crops_bambooStageA | Kenney/Nature Kit/Models/FBX format/crops_bambooStageA.fbx | Crop | 农田作物 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-474 | Kenney / Nature Kit | crops_bambooStageB | Kenney/Nature Kit/Models/FBX format/crops_bambooStageB.fbx | Crop | 农田作物 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-475 | Kenney / Nature Kit | crops_cornStageA | Kenney/Nature Kit/Models/FBX format/crops_cornStageA.fbx | Crop | 农田作物 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-476 | Kenney / Nature Kit | crops_cornStageB | Kenney/Nature Kit/Models/FBX format/crops_cornStageB.fbx | Crop | 农田作物 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-477 | Kenney / Nature Kit | crops_cornStageC | Kenney/Nature Kit/Models/FBX format/crops_cornStageC.fbx | Crop | 农田作物 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-478 | Kenney / Nature Kit | crops_cornStageD | Kenney/Nature Kit/Models/FBX format/crops_cornStageD.fbx | Crop | 农田作物 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-479 | Kenney / Nature Kit | crops_dirtDoubleRow | Kenney/Nature Kit/Models/FBX format/crops_dirtDoubleRow.fbx | Crop | 农田作物 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-480 | Kenney / Nature Kit | crops_dirtDoubleRowCorner | Kenney/Nature Kit/Models/FBX format/crops_dirtDoubleRowCorner.fbx | Crop | 农田作物 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-481 | Kenney / Nature Kit | crops_dirtDoubleRowEnd | Kenney/Nature Kit/Models/FBX format/crops_dirtDoubleRowEnd.fbx | Crop | 农田作物 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-482 | Kenney / Nature Kit | crops_dirtRow | Kenney/Nature Kit/Models/FBX format/crops_dirtRow.fbx | Crop | 农田作物 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-483 | Kenney / Nature Kit | crops_dirtRowCorner | Kenney/Nature Kit/Models/FBX format/crops_dirtRowCorner.fbx | Crop | 农田作物 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-484 | Kenney / Nature Kit | crops_dirtRowEnd | Kenney/Nature Kit/Models/FBX format/crops_dirtRowEnd.fbx | Crop | 农田作物 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-485 | Kenney / Nature Kit | crops_dirtSingle | Kenney/Nature Kit/Models/FBX format/crops_dirtSingle.fbx | Crop | 农田作物 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-486 | Kenney / Nature Kit | crops_leafsStageA | Kenney/Nature Kit/Models/FBX format/crops_leafsStageA.fbx | Crop | 农田作物 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-487 | Kenney / Nature Kit | crops_leafsStageB | Kenney/Nature Kit/Models/FBX format/crops_leafsStageB.fbx | Crop | 农田作物 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-488 | Kenney / Nature Kit | crops_wheatStageA | Kenney/Nature Kit/Models/FBX format/crops_wheatStageA.fbx | Crop | 农田作物 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-489 | Kenney / Nature Kit | crops_wheatStageB | Kenney/Nature Kit/Models/FBX format/crops_wheatStageB.fbx | Crop | 农田作物 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-490 | Kenney / Nature Kit | fence_bend | Kenney/Nature Kit/Models/FBX format/fence_bend.fbx | Prop | 院落道具 / 农田围栏 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-491 | Kenney / Nature Kit | fence_bendCenter | Kenney/Nature Kit/Models/FBX format/fence_bendCenter.fbx | Prop | 院落道具 / 农田围栏 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-492 | Kenney / Nature Kit | fence_corner | Kenney/Nature Kit/Models/FBX format/fence_corner.fbx | Prop | 院落道具 / 农田围栏 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-493 | Kenney / Nature Kit | fence_gate | Kenney/Nature Kit/Models/FBX format/fence_gate.fbx | Prop | 院落道具 / 农田围栏 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-494 | Kenney / Nature Kit | fence_planks | Kenney/Nature Kit/Models/FBX format/fence_planks.fbx | Prop | 院落道具 / 农田围栏 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-495 | Kenney / Nature Kit | fence_planksDouble | Kenney/Nature Kit/Models/FBX format/fence_planksDouble.fbx | Prop | 院落道具 / 农田围栏 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-496 | Kenney / Nature Kit | fence_simple | Kenney/Nature Kit/Models/FBX format/fence_simple.fbx | Prop | 院落道具 / 农田围栏 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-497 | Kenney / Nature Kit | fence_simpleCenter | Kenney/Nature Kit/Models/FBX format/fence_simpleCenter.fbx | Prop | 院落道具 / 农田围栏 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-498 | Kenney / Nature Kit | fence_simpleDiagonal | Kenney/Nature Kit/Models/FBX format/fence_simpleDiagonal.fbx | Prop | 院落道具 / 农田围栏 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-499 | Kenney / Nature Kit | fence_simpleDiagonalCenter | Kenney/Nature Kit/Models/FBX format/fence_simpleDiagonalCenter.fbx | Prop | 院落道具 / 农田围栏 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-500 | Kenney / Nature Kit | fence_simpleHigh | Kenney/Nature Kit/Models/FBX format/fence_simpleHigh.fbx | Prop | 院落道具 / 农田围栏 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-501 | Kenney / Nature Kit | fence_simpleLow | Kenney/Nature Kit/Models/FBX format/fence_simpleLow.fbx | Prop | 院落道具 / 农田围栏 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-502 | Kenney / Nature Kit | flower_purpleA | Kenney/Nature Kit/Models/FBX format/flower_purpleA.fbx | Vegetation | 植被 / 院落点缀 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-503 | Kenney / Nature Kit | flower_purpleB | Kenney/Nature Kit/Models/FBX format/flower_purpleB.fbx | Vegetation | 植被 / 院落点缀 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-504 | Kenney / Nature Kit | flower_purpleC | Kenney/Nature Kit/Models/FBX format/flower_purpleC.fbx | Vegetation | 植被 / 院落点缀 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-505 | Kenney / Nature Kit | flower_redA | Kenney/Nature Kit/Models/FBX format/flower_redA.fbx | Vegetation | 植被 / 院落点缀 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-506 | Kenney / Nature Kit | flower_redB | Kenney/Nature Kit/Models/FBX format/flower_redB.fbx | Vegetation | 植被 / 院落点缀 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-507 | Kenney / Nature Kit | flower_redC | Kenney/Nature Kit/Models/FBX format/flower_redC.fbx | Vegetation | 植被 / 院落点缀 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-508 | Kenney / Nature Kit | flower_yellowA | Kenney/Nature Kit/Models/FBX format/flower_yellowA.fbx | Vegetation | 植被 / 院落点缀 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-509 | Kenney / Nature Kit | flower_yellowB | Kenney/Nature Kit/Models/FBX format/flower_yellowB.fbx | Vegetation | 植被 / 院落点缀 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-510 | Kenney / Nature Kit | flower_yellowC | Kenney/Nature Kit/Models/FBX format/flower_yellowC.fbx | Vegetation | 植被 / 院落点缀 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-511 | Kenney / Nature Kit | grass | Kenney/Nature Kit/Models/FBX format/grass.fbx | Vegetation | 植被 / 院落点缀 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-512 | Kenney / Nature Kit | grass_large | Kenney/Nature Kit/Models/FBX format/grass_large.fbx | Vegetation | 植被 / 院落点缀 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-513 | Kenney / Nature Kit | grass_leafs | Kenney/Nature Kit/Models/FBX format/grass_leafs.fbx | Vegetation | 植被 / 院落点缀 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-514 | Kenney / Nature Kit | grass_leafsLarge | Kenney/Nature Kit/Models/FBX format/grass_leafsLarge.fbx | Vegetation | 植被 / 院落点缀 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-515 | Kenney / Nature Kit | ground_grass | Kenney/Nature Kit/Models/FBX format/ground_grass.fbx | Prop | 不适合（雕像 / 地块平台） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-516 | Kenney / Nature Kit | ground_pathBend | Kenney/Nature Kit/Models/FBX format/ground_pathBend.fbx | Road | 网格道路（直 / 尽头 / 转角 / T / 十字） | Partial | Needs Scale | Verified | Blender | NEEDS_BLENDER |
| B-517 | Kenney / Nature Kit | ground_pathBendBank | Kenney/Nature Kit/Models/FBX format/ground_pathBendBank.fbx | Road | 网格道路（直 / 尽头 / 转角 / T / 十字） | Partial | Needs Scale | Verified | Blender | NEEDS_BLENDER |
| B-518 | Kenney / Nature Kit | ground_pathCorner | Kenney/Nature Kit/Models/FBX format/ground_pathCorner.fbx | Road | 网格道路（直 / 尽头 / 转角 / T / 十字） | Partial | Needs Scale | Verified | Blender | NEEDS_BLENDER |
| B-519 | Kenney / Nature Kit | ground_pathCornerSmall | Kenney/Nature Kit/Models/FBX format/ground_pathCornerSmall.fbx | Road | 网格道路（直 / 尽头 / 转角 / T / 十字） | Partial | Needs Scale | Verified | Blender | NEEDS_BLENDER |
| B-520 | Kenney / Nature Kit | ground_pathCross | Kenney/Nature Kit/Models/FBX format/ground_pathCross.fbx | Road | 网格道路（直 / 尽头 / 转角 / T / 十字） | Partial | Needs Scale | Verified | Blender | NEEDS_BLENDER |
| B-521 | Kenney / Nature Kit | ground_pathEnd | Kenney/Nature Kit/Models/FBX format/ground_pathEnd.fbx | Road | 网格道路（直 / 尽头 / 转角 / T / 十字） | Partial | Needs Scale | Verified | Blender | NEEDS_BLENDER |
| B-522 | Kenney / Nature Kit | ground_pathEndClosed | Kenney/Nature Kit/Models/FBX format/ground_pathEndClosed.fbx | Road | 网格道路（直 / 尽头 / 转角 / T / 十字） | Partial | Needs Scale | Verified | Blender | NEEDS_BLENDER |
| B-523 | Kenney / Nature Kit | ground_pathOpen | Kenney/Nature Kit/Models/FBX format/ground_pathOpen.fbx | Road | 网格道路（直 / 尽头 / 转角 / T / 十字） | Partial | Needs Scale | Verified | Blender | NEEDS_BLENDER |
| B-524 | Kenney / Nature Kit | ground_pathRocks | Kenney/Nature Kit/Models/FBX format/ground_pathRocks.fbx | Road | 网格道路（直 / 尽头 / 转角 / T / 十字） | Partial | Needs Scale | Verified | Blender | NEEDS_BLENDER |
| B-525 | Kenney / Nature Kit | ground_pathSide | Kenney/Nature Kit/Models/FBX format/ground_pathSide.fbx | Road | 网格道路（直 / 尽头 / 转角 / T / 十字） | Partial | Needs Scale | Verified | Blender | NEEDS_BLENDER |
| B-526 | Kenney / Nature Kit | ground_pathSideOpen | Kenney/Nature Kit/Models/FBX format/ground_pathSideOpen.fbx | Road | 网格道路（直 / 尽头 / 转角 / T / 十字） | Partial | Needs Scale | Verified | Blender | NEEDS_BLENDER |
| B-527 | Kenney / Nature Kit | ground_pathSplit | Kenney/Nature Kit/Models/FBX format/ground_pathSplit.fbx | Road | 网格道路（直 / 尽头 / 转角 / T / 十字） | Partial | Needs Scale | Verified | Blender | NEEDS_BLENDER |
| B-528 | Kenney / Nature Kit | ground_pathStraight | Kenney/Nature Kit/Models/FBX format/ground_pathStraight.fbx | Road | 网格道路（直 / 尽头 / 转角 / T / 十字） | Partial | Needs Scale | Verified | Blender | NEEDS_BLENDER |
| B-529 | Kenney / Nature Kit | ground_pathTile | Kenney/Nature Kit/Models/FBX format/ground_pathTile.fbx | Road | 网格道路（直 / 尽头 / 转角 / T / 十字） | Partial | Needs Scale | Verified | Blender | NEEDS_BLENDER |
| B-530 | Kenney / Nature Kit | ground_riverBend | Kenney/Nature Kit/Models/FBX format/ground_riverBend.fbx | Terrain | 水系（不在第一批） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-531 | Kenney / Nature Kit | ground_riverBendBank | Kenney/Nature Kit/Models/FBX format/ground_riverBendBank.fbx | Terrain | 水系（不在第一批） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-532 | Kenney / Nature Kit | ground_riverCorner | Kenney/Nature Kit/Models/FBX format/ground_riverCorner.fbx | Terrain | 水系（不在第一批） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-533 | Kenney / Nature Kit | ground_riverCornerSmall | Kenney/Nature Kit/Models/FBX format/ground_riverCornerSmall.fbx | Terrain | 水系（不在第一批） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-534 | Kenney / Nature Kit | ground_riverCross | Kenney/Nature Kit/Models/FBX format/ground_riverCross.fbx | Terrain | 水系（不在第一批） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-535 | Kenney / Nature Kit | ground_riverEnd | Kenney/Nature Kit/Models/FBX format/ground_riverEnd.fbx | Terrain | 水系（不在第一批） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-536 | Kenney / Nature Kit | ground_riverEndClosed | Kenney/Nature Kit/Models/FBX format/ground_riverEndClosed.fbx | Terrain | 水系（不在第一批） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-537 | Kenney / Nature Kit | ground_riverOpen | Kenney/Nature Kit/Models/FBX format/ground_riverOpen.fbx | Terrain | 水系（不在第一批） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-538 | Kenney / Nature Kit | ground_riverRocks | Kenney/Nature Kit/Models/FBX format/ground_riverRocks.fbx | Terrain | 水系（不在第一批） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-539 | Kenney / Nature Kit | ground_riverSide | Kenney/Nature Kit/Models/FBX format/ground_riverSide.fbx | Terrain | 水系（不在第一批） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-540 | Kenney / Nature Kit | ground_riverSideOpen | Kenney/Nature Kit/Models/FBX format/ground_riverSideOpen.fbx | Terrain | 水系（不在第一批） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-541 | Kenney / Nature Kit | ground_riverSplit | Kenney/Nature Kit/Models/FBX format/ground_riverSplit.fbx | Terrain | 水系（不在第一批） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-542 | Kenney / Nature Kit | ground_riverStraight | Kenney/Nature Kit/Models/FBX format/ground_riverStraight.fbx | Terrain | 水系（不在第一批） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-543 | Kenney / Nature Kit | ground_riverTile | Kenney/Nature Kit/Models/FBX format/ground_riverTile.fbx | Terrain | 水系（不在第一批） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-544 | Kenney / Nature Kit | hanging_moss | Kenney/Nature Kit/Models/FBX format/hanging_moss.fbx | Vegetation | 植被 / 院落点缀 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-545 | Kenney / Nature Kit | lily_large | Kenney/Nature Kit/Models/FBX format/lily_large.fbx | Terrain | 水系（不在第一批） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-546 | Kenney / Nature Kit | lily_small | Kenney/Nature Kit/Models/FBX format/lily_small.fbx | Terrain | 水系（不在第一批） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-547 | Kenney / Nature Kit | log | Kenney/Nature Kit/Models/FBX format/log.fbx | Prop | 伐木营地 / 资源堆（木） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-548 | Kenney / Nature Kit | log_large | Kenney/Nature Kit/Models/FBX format/log_large.fbx | Prop | 伐木营地 / 资源堆（木） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-549 | Kenney / Nature Kit | log_stack | Kenney/Nature Kit/Models/FBX format/log_stack.fbx | Prop | 伐木营地 / 资源堆（木） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-550 | Kenney / Nature Kit | log_stackLarge | Kenney/Nature Kit/Models/FBX format/log_stackLarge.fbx | Prop | 伐木营地 / 资源堆（木） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-551 | Kenney / Nature Kit | mushroom_red | Kenney/Nature Kit/Models/FBX format/mushroom_red.fbx | Vegetation | 植被 / 院落点缀 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-552 | Kenney / Nature Kit | mushroom_redGroup | Kenney/Nature Kit/Models/FBX format/mushroom_redGroup.fbx | Vegetation | 植被 / 院落点缀 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-553 | Kenney / Nature Kit | mushroom_redTall | Kenney/Nature Kit/Models/FBX format/mushroom_redTall.fbx | Vegetation | 植被 / 院落点缀 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-554 | Kenney / Nature Kit | mushroom_tan | Kenney/Nature Kit/Models/FBX format/mushroom_tan.fbx | Vegetation | 植被 / 院落点缀 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-555 | Kenney / Nature Kit | mushroom_tanGroup | Kenney/Nature Kit/Models/FBX format/mushroom_tanGroup.fbx | Vegetation | 植被 / 院落点缀 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-556 | Kenney / Nature Kit | mushroom_tanTall | Kenney/Nature Kit/Models/FBX format/mushroom_tanTall.fbx | Vegetation | 植被 / 院落点缀 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-557 | Kenney / Nature Kit | path_stone | Kenney/Nature Kit/Models/FBX format/path_stone.fbx | Road | 网格道路（直 / 尽头 / 转角 / T / 十字） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-558 | Kenney / Nature Kit | path_stoneCircle | Kenney/Nature Kit/Models/FBX format/path_stoneCircle.fbx | Road | 网格道路（直 / 尽头 / 转角 / T / 十字） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-559 | Kenney / Nature Kit | path_stoneCorner | Kenney/Nature Kit/Models/FBX format/path_stoneCorner.fbx | Road | 网格道路（直 / 尽头 / 转角 / T / 十字） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-560 | Kenney / Nature Kit | path_stoneEnd | Kenney/Nature Kit/Models/FBX format/path_stoneEnd.fbx | Road | 网格道路（直 / 尽头 / 转角 / T / 十字） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-561 | Kenney / Nature Kit | path_wood | Kenney/Nature Kit/Models/FBX format/path_wood.fbx | Road | 网格道路（直 / 尽头 / 转角 / T / 十字） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-562 | Kenney / Nature Kit | path_woodCorner | Kenney/Nature Kit/Models/FBX format/path_woodCorner.fbx | Road | 网格道路（直 / 尽头 / 转角 / T / 十字） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-563 | Kenney / Nature Kit | path_woodEnd | Kenney/Nature Kit/Models/FBX format/path_woodEnd.fbx | Road | 网格道路（直 / 尽头 / 转角 / T / 十字） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-564 | Kenney / Nature Kit | plant_bush | Kenney/Nature Kit/Models/FBX format/plant_bush.fbx | Vegetation | 植被 / 院落点缀 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-565 | Kenney / Nature Kit | plant_bushDetailed | Kenney/Nature Kit/Models/FBX format/plant_bushDetailed.fbx | Vegetation | 植被 / 院落点缀 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-566 | Kenney / Nature Kit | plant_bushLarge | Kenney/Nature Kit/Models/FBX format/plant_bushLarge.fbx | Vegetation | 植被 / 院落点缀 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-567 | Kenney / Nature Kit | plant_bushLargeTriangle | Kenney/Nature Kit/Models/FBX format/plant_bushLargeTriangle.fbx | Vegetation | 植被 / 院落点缀 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-568 | Kenney / Nature Kit | plant_bushSmall | Kenney/Nature Kit/Models/FBX format/plant_bushSmall.fbx | Vegetation | 植被 / 院落点缀 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-569 | Kenney / Nature Kit | plant_bushTriangle | Kenney/Nature Kit/Models/FBX format/plant_bushTriangle.fbx | Vegetation | 植被 / 院落点缀 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-570 | Kenney / Nature Kit | plant_flatShort | Kenney/Nature Kit/Models/FBX format/plant_flatShort.fbx | Vegetation | 植被 / 院落点缀 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-571 | Kenney / Nature Kit | plant_flatTall | Kenney/Nature Kit/Models/FBX format/plant_flatTall.fbx | Vegetation | 植被 / 院落点缀 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-572 | Kenney / Nature Kit | platform_beach | Kenney/Nature Kit/Models/FBX format/platform_beach.fbx | Prop | 不适合（雕像 / 地块平台） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-573 | Kenney / Nature Kit | platform_grass | Kenney/Nature Kit/Models/FBX format/platform_grass.fbx | Prop | 不适合（雕像 / 地块平台） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-574 | Kenney / Nature Kit | platform_stone | Kenney/Nature Kit/Models/FBX format/platform_stone.fbx | Prop | 不适合（雕像 / 地块平台） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-575 | Kenney / Nature Kit | pot_large | Kenney/Nature Kit/Models/FBX format/pot_large.fbx | Prop | 院落道具 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-576 | Kenney / Nature Kit | pot_small | Kenney/Nature Kit/Models/FBX format/pot_small.fbx | Prop | 院落道具 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-577 | Kenney / Nature Kit | rock_largeA | Kenney/Nature Kit/Models/FBX format/rock_largeA.fbx | Rock | 资源节点（石）/ 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-578 | Kenney / Nature Kit | rock_largeB | Kenney/Nature Kit/Models/FBX format/rock_largeB.fbx | Rock | 资源节点（石）/ 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-579 | Kenney / Nature Kit | rock_largeC | Kenney/Nature Kit/Models/FBX format/rock_largeC.fbx | Rock | 资源节点（石）/ 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-580 | Kenney / Nature Kit | rock_largeD | Kenney/Nature Kit/Models/FBX format/rock_largeD.fbx | Rock | 资源节点（石）/ 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-581 | Kenney / Nature Kit | rock_largeE | Kenney/Nature Kit/Models/FBX format/rock_largeE.fbx | Rock | 资源节点（石）/ 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-582 | Kenney / Nature Kit | rock_largeF | Kenney/Nature Kit/Models/FBX format/rock_largeF.fbx | Rock | 资源节点（石）/ 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-583 | Kenney / Nature Kit | rock_smallA | Kenney/Nature Kit/Models/FBX format/rock_smallA.fbx | Rock | 资源节点（石）/ 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-584 | Kenney / Nature Kit | rock_smallB | Kenney/Nature Kit/Models/FBX format/rock_smallB.fbx | Rock | 资源节点（石）/ 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-585 | Kenney / Nature Kit | rock_smallC | Kenney/Nature Kit/Models/FBX format/rock_smallC.fbx | Rock | 资源节点（石）/ 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-586 | Kenney / Nature Kit | rock_smallD | Kenney/Nature Kit/Models/FBX format/rock_smallD.fbx | Rock | 资源节点（石）/ 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-587 | Kenney / Nature Kit | rock_smallE | Kenney/Nature Kit/Models/FBX format/rock_smallE.fbx | Rock | 资源节点（石）/ 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-588 | Kenney / Nature Kit | rock_smallF | Kenney/Nature Kit/Models/FBX format/rock_smallF.fbx | Rock | 资源节点（石）/ 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-589 | Kenney / Nature Kit | rock_smallFlatA | Kenney/Nature Kit/Models/FBX format/rock_smallFlatA.fbx | Rock | 资源节点（石）/ 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-590 | Kenney / Nature Kit | rock_smallFlatB | Kenney/Nature Kit/Models/FBX format/rock_smallFlatB.fbx | Rock | 资源节点（石）/ 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-591 | Kenney / Nature Kit | rock_smallFlatC | Kenney/Nature Kit/Models/FBX format/rock_smallFlatC.fbx | Rock | 资源节点（石）/ 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-592 | Kenney / Nature Kit | rock_smallG | Kenney/Nature Kit/Models/FBX format/rock_smallG.fbx | Rock | 资源节点（石）/ 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-593 | Kenney / Nature Kit | rock_smallH | Kenney/Nature Kit/Models/FBX format/rock_smallH.fbx | Rock | 资源节点（石）/ 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-594 | Kenney / Nature Kit | rock_smallI | Kenney/Nature Kit/Models/FBX format/rock_smallI.fbx | Rock | 资源节点（石）/ 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-595 | Kenney / Nature Kit | rock_smallTopA | Kenney/Nature Kit/Models/FBX format/rock_smallTopA.fbx | Rock | 资源节点（石）/ 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-596 | Kenney / Nature Kit | rock_smallTopB | Kenney/Nature Kit/Models/FBX format/rock_smallTopB.fbx | Rock | 资源节点（石）/ 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-597 | Kenney / Nature Kit | rock_tallA | Kenney/Nature Kit/Models/FBX format/rock_tallA.fbx | Rock | 资源节点（石）/ 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-598 | Kenney / Nature Kit | rock_tallB | Kenney/Nature Kit/Models/FBX format/rock_tallB.fbx | Rock | 资源节点（石）/ 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-599 | Kenney / Nature Kit | rock_tallC | Kenney/Nature Kit/Models/FBX format/rock_tallC.fbx | Rock | 资源节点（石）/ 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-600 | Kenney / Nature Kit | rock_tallD | Kenney/Nature Kit/Models/FBX format/rock_tallD.fbx | Rock | 资源节点（石）/ 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-601 | Kenney / Nature Kit | rock_tallE | Kenney/Nature Kit/Models/FBX format/rock_tallE.fbx | Rock | 资源节点（石）/ 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-602 | Kenney / Nature Kit | rock_tallF | Kenney/Nature Kit/Models/FBX format/rock_tallF.fbx | Rock | 资源节点（石）/ 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-603 | Kenney / Nature Kit | rock_tallG | Kenney/Nature Kit/Models/FBX format/rock_tallG.fbx | Rock | 资源节点（石）/ 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-604 | Kenney / Nature Kit | rock_tallH | Kenney/Nature Kit/Models/FBX format/rock_tallH.fbx | Rock | 资源节点（石）/ 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-605 | Kenney / Nature Kit | rock_tallI | Kenney/Nature Kit/Models/FBX format/rock_tallI.fbx | Rock | 资源节点（石）/ 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-606 | Kenney / Nature Kit | rock_tallJ | Kenney/Nature Kit/Models/FBX format/rock_tallJ.fbx | Rock | 资源节点（石）/ 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-607 | Kenney / Nature Kit | sign | Kenney/Nature Kit/Models/FBX format/sign.fbx | Prop | 院落道具 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-608 | Kenney / Nature Kit | statue_block | Kenney/Nature Kit/Models/FBX format/statue_block.fbx | Prop | 不适合（雕像 / 地块平台） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-609 | Kenney / Nature Kit | statue_column | Kenney/Nature Kit/Models/FBX format/statue_column.fbx | Prop | 不适合（雕像 / 地块平台） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-610 | Kenney / Nature Kit | statue_columnDamaged | Kenney/Nature Kit/Models/FBX format/statue_columnDamaged.fbx | Prop | 不适合（雕像 / 地块平台） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-611 | Kenney / Nature Kit | statue_head | Kenney/Nature Kit/Models/FBX format/statue_head.fbx | Prop | 不适合（雕像 / 地块平台） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-612 | Kenney / Nature Kit | statue_obelisk | Kenney/Nature Kit/Models/FBX format/statue_obelisk.fbx | Prop | 不适合（雕像 / 地块平台） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-613 | Kenney / Nature Kit | statue_ring | Kenney/Nature Kit/Models/FBX format/statue_ring.fbx | Prop | 不适合（雕像 / 地块平台） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-614 | Kenney / Nature Kit | stone_largeA | Kenney/Nature Kit/Models/FBX format/stone_largeA.fbx | Rock | 资源节点（石）/ 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-615 | Kenney / Nature Kit | stone_largeB | Kenney/Nature Kit/Models/FBX format/stone_largeB.fbx | Rock | 资源节点（石）/ 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-616 | Kenney / Nature Kit | stone_largeC | Kenney/Nature Kit/Models/FBX format/stone_largeC.fbx | Rock | 资源节点（石）/ 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-617 | Kenney / Nature Kit | stone_largeD | Kenney/Nature Kit/Models/FBX format/stone_largeD.fbx | Rock | 资源节点（石）/ 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-618 | Kenney / Nature Kit | stone_largeE | Kenney/Nature Kit/Models/FBX format/stone_largeE.fbx | Rock | 资源节点（石）/ 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-619 | Kenney / Nature Kit | stone_largeF | Kenney/Nature Kit/Models/FBX format/stone_largeF.fbx | Rock | 资源节点（石）/ 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-620 | Kenney / Nature Kit | stone_smallA | Kenney/Nature Kit/Models/FBX format/stone_smallA.fbx | Rock | 资源节点（石）/ 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-621 | Kenney / Nature Kit | stone_smallB | Kenney/Nature Kit/Models/FBX format/stone_smallB.fbx | Rock | 资源节点（石）/ 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-622 | Kenney / Nature Kit | stone_smallC | Kenney/Nature Kit/Models/FBX format/stone_smallC.fbx | Rock | 资源节点（石）/ 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-623 | Kenney / Nature Kit | stone_smallD | Kenney/Nature Kit/Models/FBX format/stone_smallD.fbx | Rock | 资源节点（石）/ 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-624 | Kenney / Nature Kit | stone_smallE | Kenney/Nature Kit/Models/FBX format/stone_smallE.fbx | Rock | 资源节点（石）/ 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-625 | Kenney / Nature Kit | stone_smallF | Kenney/Nature Kit/Models/FBX format/stone_smallF.fbx | Rock | 资源节点（石）/ 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-626 | Kenney / Nature Kit | stone_smallFlatA | Kenney/Nature Kit/Models/FBX format/stone_smallFlatA.fbx | Rock | 资源节点（石）/ 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-627 | Kenney / Nature Kit | stone_smallFlatB | Kenney/Nature Kit/Models/FBX format/stone_smallFlatB.fbx | Rock | 资源节点（石）/ 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-628 | Kenney / Nature Kit | stone_smallFlatC | Kenney/Nature Kit/Models/FBX format/stone_smallFlatC.fbx | Rock | 资源节点（石）/ 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-629 | Kenney / Nature Kit | stone_smallG | Kenney/Nature Kit/Models/FBX format/stone_smallG.fbx | Rock | 资源节点（石）/ 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-630 | Kenney / Nature Kit | stone_smallH | Kenney/Nature Kit/Models/FBX format/stone_smallH.fbx | Rock | 资源节点（石）/ 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-631 | Kenney / Nature Kit | stone_smallI | Kenney/Nature Kit/Models/FBX format/stone_smallI.fbx | Rock | 资源节点（石）/ 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-632 | Kenney / Nature Kit | stone_smallTopA | Kenney/Nature Kit/Models/FBX format/stone_smallTopA.fbx | Rock | 资源节点（石）/ 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-633 | Kenney / Nature Kit | stone_smallTopB | Kenney/Nature Kit/Models/FBX format/stone_smallTopB.fbx | Rock | 资源节点（石）/ 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-634 | Kenney / Nature Kit | stone_tallA | Kenney/Nature Kit/Models/FBX format/stone_tallA.fbx | Rock | 资源节点（石）/ 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-635 | Kenney / Nature Kit | stone_tallB | Kenney/Nature Kit/Models/FBX format/stone_tallB.fbx | Rock | 资源节点（石）/ 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-636 | Kenney / Nature Kit | stone_tallC | Kenney/Nature Kit/Models/FBX format/stone_tallC.fbx | Rock | 资源节点（石）/ 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-637 | Kenney / Nature Kit | stone_tallD | Kenney/Nature Kit/Models/FBX format/stone_tallD.fbx | Rock | 资源节点（石）/ 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-638 | Kenney / Nature Kit | stone_tallE | Kenney/Nature Kit/Models/FBX format/stone_tallE.fbx | Rock | 资源节点（石）/ 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-639 | Kenney / Nature Kit | stone_tallF | Kenney/Nature Kit/Models/FBX format/stone_tallF.fbx | Rock | 资源节点（石）/ 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-640 | Kenney / Nature Kit | stone_tallG | Kenney/Nature Kit/Models/FBX format/stone_tallG.fbx | Rock | 资源节点（石）/ 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-641 | Kenney / Nature Kit | stone_tallH | Kenney/Nature Kit/Models/FBX format/stone_tallH.fbx | Rock | 资源节点（石）/ 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-642 | Kenney / Nature Kit | stone_tallI | Kenney/Nature Kit/Models/FBX format/stone_tallI.fbx | Rock | 资源节点（石）/ 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-643 | Kenney / Nature Kit | stone_tallJ | Kenney/Nature Kit/Models/FBX format/stone_tallJ.fbx | Rock | 资源节点（石）/ 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-644 | Kenney / Nature Kit | stump_old | Kenney/Nature Kit/Models/FBX format/stump_old.fbx | Prop | 伐木营地 / 资源堆（木） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-645 | Kenney / Nature Kit | stump_oldTall | Kenney/Nature Kit/Models/FBX format/stump_oldTall.fbx | Prop | 伐木营地 / 资源堆（木） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-646 | Kenney / Nature Kit | stump_round | Kenney/Nature Kit/Models/FBX format/stump_round.fbx | Prop | 伐木营地 / 资源堆（木） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-647 | Kenney / Nature Kit | stump_roundDetailed | Kenney/Nature Kit/Models/FBX format/stump_roundDetailed.fbx | Prop | 伐木营地 / 资源堆（木） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-648 | Kenney / Nature Kit | stump_square | Kenney/Nature Kit/Models/FBX format/stump_square.fbx | Prop | 伐木营地 / 资源堆（木） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-649 | Kenney / Nature Kit | stump_squareDetailed | Kenney/Nature Kit/Models/FBX format/stump_squareDetailed.fbx | Prop | 伐木营地 / 资源堆（木） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-650 | Kenney / Nature Kit | stump_squareDetailedWide | Kenney/Nature Kit/Models/FBX format/stump_squareDetailedWide.fbx | Prop | 伐木营地 / 资源堆（木） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-651 | Kenney / Nature Kit | tent_detailedClosed | Kenney/Nature Kit/Models/FBX format/tent_detailedClosed.fbx | Prop | 施工阶段（工棚）/ 伐木营地 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-652 | Kenney / Nature Kit | tent_detailedOpen | Kenney/Nature Kit/Models/FBX format/tent_detailedOpen.fbx | Prop | 施工阶段（工棚）/ 伐木营地 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-653 | Kenney / Nature Kit | tent_smallClosed | Kenney/Nature Kit/Models/FBX format/tent_smallClosed.fbx | Prop | 施工阶段（工棚）/ 伐木营地 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-654 | Kenney / Nature Kit | tent_smallOpen | Kenney/Nature Kit/Models/FBX format/tent_smallOpen.fbx | Prop | 施工阶段（工棚）/ 伐木营地 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-655 | Kenney / Nature Kit | tree_blocks | Kenney/Nature Kit/Models/FBX format/tree_blocks.fbx | Vegetation | 资源节点（树）备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-656 | Kenney / Nature Kit | tree_blocks_dark | Kenney/Nature Kit/Models/FBX format/tree_blocks_dark.fbx | Vegetation | 资源节点（树）备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-657 | Kenney / Nature Kit | tree_blocks_fall | Kenney/Nature Kit/Models/FBX format/tree_blocks_fall.fbx | Vegetation | 资源节点（树）备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-658 | Kenney / Nature Kit | tree_cone | Kenney/Nature Kit/Models/FBX format/tree_cone.fbx | Vegetation | 资源节点（树）备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-659 | Kenney / Nature Kit | tree_cone_dark | Kenney/Nature Kit/Models/FBX format/tree_cone_dark.fbx | Vegetation | 资源节点（树）备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-660 | Kenney / Nature Kit | tree_cone_fall | Kenney/Nature Kit/Models/FBX format/tree_cone_fall.fbx | Vegetation | 资源节点（树）备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-661 | Kenney / Nature Kit | tree_default | Kenney/Nature Kit/Models/FBX format/tree_default.fbx | Vegetation | 资源节点（树）备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-662 | Kenney / Nature Kit | tree_default_dark | Kenney/Nature Kit/Models/FBX format/tree_default_dark.fbx | Vegetation | 资源节点（树）备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-663 | Kenney / Nature Kit | tree_default_fall | Kenney/Nature Kit/Models/FBX format/tree_default_fall.fbx | Vegetation | 资源节点（树）备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-664 | Kenney / Nature Kit | tree_detailed | Kenney/Nature Kit/Models/FBX format/tree_detailed.fbx | Vegetation | 资源节点（树）备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-665 | Kenney / Nature Kit | tree_detailed_dark | Kenney/Nature Kit/Models/FBX format/tree_detailed_dark.fbx | Vegetation | 资源节点（树）备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-666 | Kenney / Nature Kit | tree_detailed_fall | Kenney/Nature Kit/Models/FBX format/tree_detailed_fall.fbx | Vegetation | 资源节点（树）备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-667 | Kenney / Nature Kit | tree_fat | Kenney/Nature Kit/Models/FBX format/tree_fat.fbx | Vegetation | 资源节点（树）备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-668 | Kenney / Nature Kit | tree_fat_darkh | Kenney/Nature Kit/Models/FBX format/tree_fat_darkh.fbx | Vegetation | 资源节点（树）备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-669 | Kenney / Nature Kit | tree_fat_fall | Kenney/Nature Kit/Models/FBX format/tree_fat_fall.fbx | Vegetation | 资源节点（树）备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-670 | Kenney / Nature Kit | tree_oak | Kenney/Nature Kit/Models/FBX format/tree_oak.fbx | Vegetation | 资源节点（树）备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-671 | Kenney / Nature Kit | tree_oak_dark | Kenney/Nature Kit/Models/FBX format/tree_oak_dark.fbx | Vegetation | 资源节点（树）备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-672 | Kenney / Nature Kit | tree_oak_fall | Kenney/Nature Kit/Models/FBX format/tree_oak_fall.fbx | Vegetation | 资源节点（树）备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-673 | Kenney / Nature Kit | tree_palm | Kenney/Nature Kit/Models/FBX format/tree_palm.fbx | Vegetation | 不适合（热带 / 沙漠植被） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-674 | Kenney / Nature Kit | tree_palmBend | Kenney/Nature Kit/Models/FBX format/tree_palmBend.fbx | Vegetation | 不适合（热带 / 沙漠植被） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-675 | Kenney / Nature Kit | tree_palmDetailedShort | Kenney/Nature Kit/Models/FBX format/tree_palmDetailedShort.fbx | Vegetation | 不适合（热带 / 沙漠植被） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-676 | Kenney / Nature Kit | tree_palmDetailedTall | Kenney/Nature Kit/Models/FBX format/tree_palmDetailedTall.fbx | Vegetation | 不适合（热带 / 沙漠植被） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-677 | Kenney / Nature Kit | tree_palmShort | Kenney/Nature Kit/Models/FBX format/tree_palmShort.fbx | Vegetation | 不适合（热带 / 沙漠植被） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-678 | Kenney / Nature Kit | tree_palmTall | Kenney/Nature Kit/Models/FBX format/tree_palmTall.fbx | Vegetation | 不适合（热带 / 沙漠植被） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-679 | Kenney / Nature Kit | tree_pineDefaultA | Kenney/Nature Kit/Models/FBX format/tree_pineDefaultA.fbx | Vegetation | 资源节点（树）备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-680 | Kenney / Nature Kit | tree_pineDefaultB | Kenney/Nature Kit/Models/FBX format/tree_pineDefaultB.fbx | Vegetation | 资源节点（树）备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-681 | Kenney / Nature Kit | tree_pineGroundA | Kenney/Nature Kit/Models/FBX format/tree_pineGroundA.fbx | Vegetation | 资源节点（树）备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-682 | Kenney / Nature Kit | tree_pineGroundB | Kenney/Nature Kit/Models/FBX format/tree_pineGroundB.fbx | Vegetation | 资源节点（树）备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-683 | Kenney / Nature Kit | tree_pineRoundA | Kenney/Nature Kit/Models/FBX format/tree_pineRoundA.fbx | Vegetation | 资源节点（树）备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-684 | Kenney / Nature Kit | tree_pineRoundB | Kenney/Nature Kit/Models/FBX format/tree_pineRoundB.fbx | Vegetation | 资源节点（树）备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-685 | Kenney / Nature Kit | tree_pineRoundC | Kenney/Nature Kit/Models/FBX format/tree_pineRoundC.fbx | Vegetation | 资源节点（树）备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-686 | Kenney / Nature Kit | tree_pineRoundD | Kenney/Nature Kit/Models/FBX format/tree_pineRoundD.fbx | Vegetation | 资源节点（树）备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-687 | Kenney / Nature Kit | tree_pineRoundE | Kenney/Nature Kit/Models/FBX format/tree_pineRoundE.fbx | Vegetation | 资源节点（树）备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-688 | Kenney / Nature Kit | tree_pineRoundF | Kenney/Nature Kit/Models/FBX format/tree_pineRoundF.fbx | Vegetation | 资源节点（树）备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-689 | Kenney / Nature Kit | tree_pineSmallA | Kenney/Nature Kit/Models/FBX format/tree_pineSmallA.fbx | Vegetation | 资源节点（树）备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-690 | Kenney / Nature Kit | tree_pineSmallB | Kenney/Nature Kit/Models/FBX format/tree_pineSmallB.fbx | Vegetation | 资源节点（树）备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-691 | Kenney / Nature Kit | tree_pineSmallC | Kenney/Nature Kit/Models/FBX format/tree_pineSmallC.fbx | Vegetation | 资源节点（树）备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-692 | Kenney / Nature Kit | tree_pineSmallD | Kenney/Nature Kit/Models/FBX format/tree_pineSmallD.fbx | Vegetation | 资源节点（树）备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-693 | Kenney / Nature Kit | tree_pineTallA | Kenney/Nature Kit/Models/FBX format/tree_pineTallA.fbx | Vegetation | 资源节点（树）备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-694 | Kenney / Nature Kit | tree_pineTallA_detailed | Kenney/Nature Kit/Models/FBX format/tree_pineTallA_detailed.fbx | Vegetation | 资源节点（树）备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-695 | Kenney / Nature Kit | tree_pineTallB | Kenney/Nature Kit/Models/FBX format/tree_pineTallB.fbx | Vegetation | 资源节点（树）备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-696 | Kenney / Nature Kit | tree_pineTallB_detailed | Kenney/Nature Kit/Models/FBX format/tree_pineTallB_detailed.fbx | Vegetation | 资源节点（树）备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-697 | Kenney / Nature Kit | tree_pineTallC | Kenney/Nature Kit/Models/FBX format/tree_pineTallC.fbx | Vegetation | 资源节点（树）备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-698 | Kenney / Nature Kit | tree_pineTallC_detailed | Kenney/Nature Kit/Models/FBX format/tree_pineTallC_detailed.fbx | Vegetation | 资源节点（树）备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-699 | Kenney / Nature Kit | tree_pineTallD | Kenney/Nature Kit/Models/FBX format/tree_pineTallD.fbx | Vegetation | 资源节点（树）备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-700 | Kenney / Nature Kit | tree_pineTallD_detailed | Kenney/Nature Kit/Models/FBX format/tree_pineTallD_detailed.fbx | Vegetation | 资源节点（树）备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-701 | Kenney / Nature Kit | tree_plateau | Kenney/Nature Kit/Models/FBX format/tree_plateau.fbx | Vegetation | 资源节点（树）备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-702 | Kenney / Nature Kit | tree_plateau_dark | Kenney/Nature Kit/Models/FBX format/tree_plateau_dark.fbx | Vegetation | 资源节点（树）备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-703 | Kenney / Nature Kit | tree_plateau_fall | Kenney/Nature Kit/Models/FBX format/tree_plateau_fall.fbx | Vegetation | 资源节点（树）备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-704 | Kenney / Nature Kit | tree_simple | Kenney/Nature Kit/Models/FBX format/tree_simple.fbx | Vegetation | 资源节点（树）备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-705 | Kenney / Nature Kit | tree_simple_dark | Kenney/Nature Kit/Models/FBX format/tree_simple_dark.fbx | Vegetation | 资源节点（树）备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-706 | Kenney / Nature Kit | tree_simple_fall | Kenney/Nature Kit/Models/FBX format/tree_simple_fall.fbx | Vegetation | 资源节点（树）备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-707 | Kenney / Nature Kit | tree_small | Kenney/Nature Kit/Models/FBX format/tree_small.fbx | Vegetation | 资源节点（树）备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-708 | Kenney / Nature Kit | tree_small_dark | Kenney/Nature Kit/Models/FBX format/tree_small_dark.fbx | Vegetation | 资源节点（树）备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-709 | Kenney / Nature Kit | tree_small_fall | Kenney/Nature Kit/Models/FBX format/tree_small_fall.fbx | Vegetation | 资源节点（树）备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-710 | Kenney / Nature Kit | tree_tall | Kenney/Nature Kit/Models/FBX format/tree_tall.fbx | Vegetation | 资源节点（树）备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-711 | Kenney / Nature Kit | tree_tall_dark | Kenney/Nature Kit/Models/FBX format/tree_tall_dark.fbx | Vegetation | 资源节点（树）备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-712 | Kenney / Nature Kit | tree_tall_fall | Kenney/Nature Kit/Models/FBX format/tree_tall_fall.fbx | Vegetation | 资源节点（树）备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-713 | Kenney / Nature Kit | tree_thin | Kenney/Nature Kit/Models/FBX format/tree_thin.fbx | Vegetation | 资源节点（树）备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-714 | Kenney / Nature Kit | tree_thin_dark | Kenney/Nature Kit/Models/FBX format/tree_thin_dark.fbx | Vegetation | 资源节点（树）备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-715 | Kenney / Nature Kit | tree_thin_fall | Kenney/Nature Kit/Models/FBX format/tree_thin_fall.fbx | Vegetation | 资源节点（树）备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-716 | Kenney / Survival Kit | barrel | Kenney/Survival Kit/Models/FBX format/barrel.fbx | Prop | 院落道具 / 资源堆 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-717 | Kenney / Survival Kit | barrel-open | Kenney/Survival Kit/Models/FBX format/barrel-open.fbx | Prop | 院落道具 / 资源堆 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-718 | Kenney / Survival Kit | bedroll | Kenney/Survival Kit/Models/FBX format/bedroll.fbx | Prop | 院落道具 / 资源堆 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-719 | Kenney / Survival Kit | bedroll-frame | Kenney/Survival Kit/Models/FBX format/bedroll-frame.fbx | Prop | 院落道具 / 资源堆 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-720 | Kenney / Survival Kit | bedroll-packed | Kenney/Survival Kit/Models/FBX format/bedroll-packed.fbx | Prop | 院落道具 / 资源堆 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-721 | Kenney / Survival Kit | bottle | Kenney/Survival Kit/Models/FBX format/bottle.fbx | Prop | 院落道具 / 资源堆 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-722 | Kenney / Survival Kit | bottle-large | Kenney/Survival Kit/Models/FBX format/bottle-large.fbx | Prop | 院落道具 / 资源堆 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-723 | Kenney / Survival Kit | box | Kenney/Survival Kit/Models/FBX format/box.fbx | Prop | 院落道具 / 资源堆 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-724 | Kenney / Survival Kit | box-large | Kenney/Survival Kit/Models/FBX format/box-large.fbx | Prop | 院落道具 / 资源堆 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-725 | Kenney / Survival Kit | box-large-open | Kenney/Survival Kit/Models/FBX format/box-large-open.fbx | Prop | 院落道具 / 资源堆 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-726 | Kenney / Survival Kit | box-open | Kenney/Survival Kit/Models/FBX format/box-open.fbx | Prop | 院落道具 / 资源堆 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-727 | Kenney / Survival Kit | bucket | Kenney/Survival Kit/Models/FBX format/bucket.fbx | Prop | 院落道具 / 资源堆 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-728 | Kenney / Survival Kit | campfire-fishing-stand | Kenney/Survival Kit/Models/FBX format/campfire-fishing-stand.fbx | Prop | 院落道具 / 资源堆 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-729 | Kenney / Survival Kit | campfire-pit | Kenney/Survival Kit/Models/FBX format/campfire-pit.fbx | Prop | 院落道具 / 资源堆 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-730 | Kenney / Survival Kit | campfire-stand | Kenney/Survival Kit/Models/FBX format/campfire-stand.fbx | Prop | 院落道具 / 资源堆 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-731 | Kenney / Survival Kit | chest | Kenney/Survival Kit/Models/FBX format/chest.fbx | Prop | 院落道具 / 资源堆 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-732 | Kenney / Survival Kit | fence | Kenney/Survival Kit/Models/FBX format/fence.fbx | Prop | 院落道具 / 资源堆 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-733 | Kenney / Survival Kit | fence-doorway | Kenney/Survival Kit/Models/FBX format/fence-doorway.fbx | Prop | 院落道具 / 资源堆 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-734 | Kenney / Survival Kit | fence-fortified | Kenney/Survival Kit/Models/FBX format/fence-fortified.fbx | Prop | 院落道具 / 资源堆 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-735 | Kenney / Survival Kit | fish | Kenney/Survival Kit/Models/FBX format/fish.fbx | Prop | 院落道具 / 资源堆 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-736 | Kenney / Survival Kit | fish-large | Kenney/Survival Kit/Models/FBX format/fish-large.fbx | Prop | 院落道具 / 资源堆 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-737 | Kenney / Survival Kit | floor | Kenney/Survival Kit/Models/FBX format/floor.fbx | BuildingModule | 施工阶段 / 草棚 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-738 | Kenney / Survival Kit | floor-hole | Kenney/Survival Kit/Models/FBX format/floor-hole.fbx | BuildingModule | 施工阶段 / 草棚 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-739 | Kenney / Survival Kit | floor-old | Kenney/Survival Kit/Models/FBX format/floor-old.fbx | BuildingModule | 施工阶段 / 草棚 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-740 | Kenney / Survival Kit | grass | Kenney/Survival Kit/Models/FBX format/grass.fbx | Vegetation | 资源节点（树）/ 植被 备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-741 | Kenney / Survival Kit | grass-large | Kenney/Survival Kit/Models/FBX format/grass-large.fbx | Vegetation | 资源节点（树）/ 植被 备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-742 | Kenney / Survival Kit | metal-panel | Kenney/Survival Kit/Models/FBX format/metal-panel.fbx | Prop | 不适合（金属 / 现代结构） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-743 | Kenney / Survival Kit | metal-panel-narrow | Kenney/Survival Kit/Models/FBX format/metal-panel-narrow.fbx | Prop | 不适合（金属 / 现代结构） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-744 | Kenney / Survival Kit | metal-panel-screws | Kenney/Survival Kit/Models/FBX format/metal-panel-screws.fbx | Prop | 不适合（金属 / 现代结构） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-745 | Kenney / Survival Kit | metal-panel-screws-half | Kenney/Survival Kit/Models/FBX format/metal-panel-screws-half.fbx | Prop | 不适合（金属 / 现代结构） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-746 | Kenney / Survival Kit | metal-panel-screws-narrow | Kenney/Survival Kit/Models/FBX format/metal-panel-screws-narrow.fbx | Prop | 不适合（金属 / 现代结构） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-747 | Kenney / Survival Kit | patch-grass | Kenney/Survival Kit/Models/FBX format/patch-grass.fbx | Vegetation | 资源节点（树）/ 植被 备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-748 | Kenney / Survival Kit | patch-grass-large | Kenney/Survival Kit/Models/FBX format/patch-grass-large.fbx | Vegetation | 资源节点（树）/ 植被 备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-749 | Kenney / Survival Kit | resource-planks | Kenney/Survival Kit/Models/FBX format/resource-planks.fbx | Prop | 资源堆（木 / 板 / 石） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-750 | Kenney / Survival Kit | resource-stone | Kenney/Survival Kit/Models/FBX format/resource-stone.fbx | Prop | 资源堆（木 / 板 / 石） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-751 | Kenney / Survival Kit | resource-stone-large | Kenney/Survival Kit/Models/FBX format/resource-stone-large.fbx | Prop | 资源堆（木 / 板 / 石） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-752 | Kenney / Survival Kit | resource-wood | Kenney/Survival Kit/Models/FBX format/resource-wood.fbx | Prop | 资源堆（木 / 板 / 石） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-753 | Kenney / Survival Kit | rock-a | Kenney/Survival Kit/Models/FBX format/rock-a.fbx | Rock | 资源节点（石） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-754 | Kenney / Survival Kit | rock-b | Kenney/Survival Kit/Models/FBX format/rock-b.fbx | Rock | 资源节点（石） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-755 | Kenney / Survival Kit | rock-c | Kenney/Survival Kit/Models/FBX format/rock-c.fbx | Rock | 资源节点（石） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-756 | Kenney / Survival Kit | rock-flat | Kenney/Survival Kit/Models/FBX format/rock-flat.fbx | Rock | 资源节点（石） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-757 | Kenney / Survival Kit | rock-flat-grass | Kenney/Survival Kit/Models/FBX format/rock-flat-grass.fbx | Rock | 资源节点（石） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-758 | Kenney / Survival Kit | rock-sand-a | Kenney/Survival Kit/Models/FBX format/rock-sand-a.fbx | Rock | 资源节点（石） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-759 | Kenney / Survival Kit | rock-sand-b | Kenney/Survival Kit/Models/FBX format/rock-sand-b.fbx | Rock | 资源节点（石） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-760 | Kenney / Survival Kit | rock-sand-c | Kenney/Survival Kit/Models/FBX format/rock-sand-c.fbx | Rock | 资源节点（石） | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-761 | Kenney / Survival Kit | signpost | Kenney/Survival Kit/Models/FBX format/signpost.fbx | Prop | 院落道具 / 资源堆 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-762 | Kenney / Survival Kit | signpost-single | Kenney/Survival Kit/Models/FBX format/signpost-single.fbx | Prop | 院落道具 / 资源堆 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-763 | Kenney / Survival Kit | structure | Kenney/Survival Kit/Models/FBX format/structure.fbx | BuildingModule | 施工阶段 / 草棚 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-764 | Kenney / Survival Kit | structure-canvas | Kenney/Survival Kit/Models/FBX format/structure-canvas.fbx | BuildingModule | 施工阶段 / 草棚 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-765 | Kenney / Survival Kit | structure-floor | Kenney/Survival Kit/Models/FBX format/structure-floor.fbx | BuildingModule | 施工阶段 / 草棚 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-766 | Kenney / Survival Kit | structure-metal | Kenney/Survival Kit/Models/FBX format/structure-metal.fbx | Prop | 不适合（金属 / 现代结构） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-767 | Kenney / Survival Kit | structure-metal-doorway | Kenney/Survival Kit/Models/FBX format/structure-metal-doorway.fbx | Prop | 不适合（金属 / 现代结构） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-768 | Kenney / Survival Kit | structure-metal-floor | Kenney/Survival Kit/Models/FBX format/structure-metal-floor.fbx | Prop | 不适合（金属 / 现代结构） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-769 | Kenney / Survival Kit | structure-metal-roof | Kenney/Survival Kit/Models/FBX format/structure-metal-roof.fbx | Prop | 不适合（金属 / 现代结构） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-770 | Kenney / Survival Kit | structure-metal-wall | Kenney/Survival Kit/Models/FBX format/structure-metal-wall.fbx | Prop | 不适合（金属 / 现代结构） | Bad | Needs Scale | Verified | None | NOT_SUITABLE |
| B-771 | Kenney / Survival Kit | structure-roof | Kenney/Survival Kit/Models/FBX format/structure-roof.fbx | BuildingModule | 施工阶段 / 草棚 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-772 | Kenney / Survival Kit | tent | Kenney/Survival Kit/Models/FBX format/tent.fbx | BuildingModule | 施工阶段 / 草棚 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-773 | Kenney / Survival Kit | tent-canvas | Kenney/Survival Kit/Models/FBX format/tent-canvas.fbx | BuildingModule | 施工阶段 / 草棚 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-774 | Kenney / Survival Kit | tent-canvas-half | Kenney/Survival Kit/Models/FBX format/tent-canvas-half.fbx | BuildingModule | 施工阶段 / 草棚 备用 | Partial | Needs Scale | Verified | Combine | NEEDS_COMBINE |
| B-775 | Kenney / Survival Kit | tool-axe | Kenney/Survival Kit/Models/FBX format/tool-axe.fbx | Prop | 院落道具（工具）/ 伐木营地 / 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-776 | Kenney / Survival Kit | tool-axe-upgraded | Kenney/Survival Kit/Models/FBX format/tool-axe-upgraded.fbx | Prop | 院落道具（工具）/ 伐木营地 / 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-777 | Kenney / Survival Kit | tool-hammer | Kenney/Survival Kit/Models/FBX format/tool-hammer.fbx | Prop | 院落道具（工具）/ 伐木营地 / 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-778 | Kenney / Survival Kit | tool-hammer-upgraded | Kenney/Survival Kit/Models/FBX format/tool-hammer-upgraded.fbx | Prop | 院落道具（工具）/ 伐木营地 / 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-779 | Kenney / Survival Kit | tool-hoe | Kenney/Survival Kit/Models/FBX format/tool-hoe.fbx | Prop | 院落道具（工具）/ 伐木营地 / 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-780 | Kenney / Survival Kit | tool-hoe-upgraded | Kenney/Survival Kit/Models/FBX format/tool-hoe-upgraded.fbx | Prop | 院落道具（工具）/ 伐木营地 / 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-781 | Kenney / Survival Kit | tool-pickaxe | Kenney/Survival Kit/Models/FBX format/tool-pickaxe.fbx | Prop | 院落道具（工具）/ 伐木营地 / 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-782 | Kenney / Survival Kit | tool-pickaxe-upgraded | Kenney/Survival Kit/Models/FBX format/tool-pickaxe-upgraded.fbx | Prop | 院落道具（工具）/ 伐木营地 / 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-783 | Kenney / Survival Kit | tool-shovel | Kenney/Survival Kit/Models/FBX format/tool-shovel.fbx | Prop | 院落道具（工具）/ 伐木营地 / 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-784 | Kenney / Survival Kit | tool-shovel-upgraded | Kenney/Survival Kit/Models/FBX format/tool-shovel-upgraded.fbx | Prop | 院落道具（工具）/ 伐木营地 / 采石场 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-785 | Kenney / Survival Kit | tree | Kenney/Survival Kit/Models/FBX format/tree.fbx | Vegetation | 资源节点（树）/ 植被 备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-786 | Kenney / Survival Kit | tree-autumn | Kenney/Survival Kit/Models/FBX format/tree-autumn.fbx | Vegetation | 资源节点（树）/ 植被 备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-787 | Kenney / Survival Kit | tree-autumn-tall | Kenney/Survival Kit/Models/FBX format/tree-autumn-tall.fbx | Vegetation | 资源节点（树）/ 植被 备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-788 | Kenney / Survival Kit | tree-autumn-trunk | Kenney/Survival Kit/Models/FBX format/tree-autumn-trunk.fbx | Vegetation | 资源节点（树）/ 植被 备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-789 | Kenney / Survival Kit | tree-log | Kenney/Survival Kit/Models/FBX format/tree-log.fbx | Vegetation | 资源节点（树）/ 植被 备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-790 | Kenney / Survival Kit | tree-log-small | Kenney/Survival Kit/Models/FBX format/tree-log-small.fbx | Vegetation | 资源节点（树）/ 植被 备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-791 | Kenney / Survival Kit | tree-tall | Kenney/Survival Kit/Models/FBX format/tree-tall.fbx | Vegetation | 资源节点（树）/ 植被 备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-792 | Kenney / Survival Kit | tree-trunk | Kenney/Survival Kit/Models/FBX format/tree-trunk.fbx | Vegetation | 资源节点（树）/ 植被 备用 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-793 | Kenney / Survival Kit | workbench | Kenney/Survival Kit/Models/FBX format/workbench.fbx | Prop | 木工坊 / 院落道具 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-794 | Kenney / Survival Kit | workbench-anvil | Kenney/Survival Kit/Models/FBX format/workbench-anvil.fbx | Prop | 木工坊 / 院落道具 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |
| B-795 | Kenney / Survival Kit | workbench-grind | Kenney/Survival Kit/Models/FBX format/workbench-grind.fbx | Prop | 木工坊 / 院落道具 | Partial | Needs Scale | Verified | Material | NEEDS_SCALE |

### 5.3 C Poly Haven 模型与贴图（1077）

路径相对 `D:\GameDev\3D-Asset-Library\`。`Models/Buildings` 与 `Models/Structures`、`Models/Plants` 与 `Models/Trees` 有同名资产，按文件夹分别列出。

| Asset ID | Source | Original Name | Local Path | Type | Candidate For | Style Fit | Scale Fit | License Status | Processing | Status |
|---|---|---|---|---|---|---|---|---|---|---|
| C-0001 | Poly Haven / Models / Buildings | gate_latch_01 | PolyHaven/Models/Buildings/gate_latch_01/gate_latch_01.fbx | Building | 院落道具 / 资源堆（写实，需减面与风格化） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0002 | Poly Haven / Models / Buildings | large_castle_door | PolyHaven/Models/Buildings/large_castle_door/large_castle_door.fbx | Building | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0003 | Poly Haven / Models / Buildings | large_iron_gate | PolyHaven/Models/Buildings/large_iron_gate/large_iron_gate.fbx | Building | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0004 | Poly Haven / Models / Buildings | modular_chainlink_fence | PolyHaven/Models/Buildings/modular_chainlink_fence/modular_chainlink_fence.fbx | Building | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0005 | Poly Haven / Models / Buildings | modular_factory_facade | PolyHaven/Models/Buildings/modular_factory_facade/modular_factory_facade.fbx | Building | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0006 | Poly Haven / Models / Buildings | modular_fort_01 | PolyHaven/Models/Buildings/modular_fort_01/modular_fort_01.fbx | Building | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0007 | Poly Haven / Models / Buildings | modular_metal_gutter | PolyHaven/Models/Buildings/modular_metal_gutter/modular_metal_gutter.fbx | Building | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0008 | Poly Haven / Models / Buildings | modular_urban_apartments_facade | PolyHaven/Models/Buildings/modular_urban_apartments_facade/modular_urban_apartments_facade.fbx | Building | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0009 | Poly Haven / Models / Buildings | rollershutter_door | PolyHaven/Models/Buildings/rollershutter_door/rollershutter_door.fbx | Building | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0010 | Poly Haven / Models / Buildings | rollershutter_window_01 | PolyHaven/Models/Buildings/rollershutter_window_01/rollershutter_window_01.fbx | Building | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0011 | Poly Haven / Models / Buildings | rollershutter_window_02 | PolyHaven/Models/Buildings/rollershutter_window_02/rollershutter_window_02.fbx | Building | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0012 | Poly Haven / Models / Buildings | rollershutter_window_03 | PolyHaven/Models/Buildings/rollershutter_window_03/rollershutter_window_03.fbx | Building | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0013 | Poly Haven / Models / Buildings | stone_fire_pit | PolyHaven/Models/Buildings/stone_fire_pit/stone_fire_pit.fbx | Building | 院落道具 / 资源堆（写实，需减面与风格化） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0014 | Poly Haven / Models / Containers | Barrel_01 | PolyHaven/Models/Containers/Barrel_01/Barrel_01.fbx | Prop | 院落道具 / 资源堆（写实，需减面与风格化） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0015 | Poly Haven / Models / Containers | Barrel_02 | PolyHaven/Models/Containers/Barrel_02/Barrel_02.fbx | Prop | 院落道具 / 资源堆（写实，需减面与风格化） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0016 | Poly Haven / Models / Containers | CheeseBox_01 | PolyHaven/Models/Containers/CheeseBox_01/CheeseBox_01.fbx | Prop | 院落道具 / 资源堆（写实，需减面与风格化） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0017 | Poly Haven / Models / Containers | all_purpose_cleaner | PolyHaven/Models/Containers/all_purpose_cleaner/all_purpose_cleaner.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0018 | Poly Haven / Models / Containers | antique_ceramic_vase_01 | PolyHaven/Models/Containers/antique_ceramic_vase_01/antique_ceramic_vase_01.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0019 | Poly Haven / Models / Containers | barrel_03 | PolyHaven/Models/Containers/barrel_03/barrel_03.fbx | Prop | 院落道具 / 资源堆（写实，需减面与风格化） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0020 | Poly Haven / Models / Containers | barrel_stove | PolyHaven/Models/Containers/barrel_stove/barrel_stove.fbx | Prop | 院落道具 / 资源堆（写实，需减面与风格化） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0021 | Poly Haven / Models / Containers | bleach_bottle | PolyHaven/Models/Containers/bleach_bottle/bleach_bottle.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0022 | Poly Haven / Models / Containers | brass_goblets | PolyHaven/Models/Containers/brass_goblets/brass_goblets.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0023 | Poly Haven / Models / Containers | brass_pan_01 | PolyHaven/Models/Containers/brass_pan_01/brass_pan_01.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0024 | Poly Haven / Models / Containers | brass_pot_01 | PolyHaven/Models/Containers/brass_pot_01/brass_pot_01.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0025 | Poly Haven / Models / Containers | brass_pot_02 | PolyHaven/Models/Containers/brass_pot_02/brass_pot_02.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0026 | Poly Haven / Models / Containers | brass_vase_03 | PolyHaven/Models/Containers/brass_vase_03/brass_vase_03.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0027 | Poly Haven / Models / Containers | brass_vase_04 | PolyHaven/Models/Containers/brass_vase_04/brass_vase_04.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0028 | Poly Haven / Models / Containers | can_rusted | PolyHaven/Models/Containers/can_rusted/can_rusted.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0029 | Poly Haven / Models / Containers | cardboard_box_01 | PolyHaven/Models/Containers/cardboard_box_01/cardboard_box_01.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0030 | Poly Haven / Models / Containers | ceramic_pot | PolyHaven/Models/Containers/ceramic_pot/ceramic_pot.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0031 | Poly Haven / Models / Containers | ceramic_vase_01 | PolyHaven/Models/Containers/ceramic_vase_01/ceramic_vase_01.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0032 | Poly Haven / Models / Containers | ceramic_vase_02 | PolyHaven/Models/Containers/ceramic_vase_02/ceramic_vase_02.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0033 | Poly Haven / Models / Containers | ceramic_vase_03 | PolyHaven/Models/Containers/ceramic_vase_03/ceramic_vase_03.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0034 | Poly Haven / Models / Containers | ceramic_vase_04 | PolyHaven/Models/Containers/ceramic_vase_04/ceramic_vase_04.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0035 | Poly Haven / Models / Containers | cigarette_pack | PolyHaven/Models/Containers/cigarette_pack/cigarette_pack.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0036 | Poly Haven / Models / Containers | cleaner_tin_01 | PolyHaven/Models/Containers/cleaner_tin_01/cleaner_tin_01.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0037 | Poly Haven / Models / Containers | compost_bag_02 | PolyHaven/Models/Containers/compost_bag_02/compost_bag_02.fbx | Prop | 院落道具 / 资源堆（写实，需减面与风格化） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0038 | Poly Haven / Models / Containers | industrial_pastic_container | PolyHaven/Models/Containers/industrial_pastic_container/industrial_pastic_container.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0039 | Poly Haven / Models / Containers | jug_01 | PolyHaven/Models/Containers/jug_01/jug_01.fbx | Prop | 院落道具 / 资源堆（写实，需减面与风格化） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0040 | Poly Haven / Models / Containers | leather_cleaner_can | PolyHaven/Models/Containers/leather_cleaner_can/leather_cleaner_can.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0041 | Poly Haven / Models / Containers | long_life_food | PolyHaven/Models/Containers/long_life_food/long_life_food.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0042 | Poly Haven / Models / Containers | lubricant_spray | PolyHaven/Models/Containers/lubricant_spray/lubricant_spray.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0043 | Poly Haven / Models / Containers | medical_box | PolyHaven/Models/Containers/medical_box/medical_box.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0044 | Poly Haven / Models / Containers | metal_jerrycan | PolyHaven/Models/Containers/metal_jerrycan/metal_jerrycan.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0045 | Poly Haven / Models / Containers | metal_jerrycan_green | PolyHaven/Models/Containers/metal_jerrycan_green/metal_jerrycan_green.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0046 | Poly Haven / Models / Containers | metal_jug | PolyHaven/Models/Containers/metal_jug/metal_jug.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0047 | Poly Haven / Models / Containers | metal_tool_chest | PolyHaven/Models/Containers/metal_tool_chest/metal_tool_chest.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0048 | Poly Haven / Models / Containers | metal_toolbox | PolyHaven/Models/Containers/metal_toolbox/metal_toolbox.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0049 | Poly Haven / Models / Containers | metal_trash_can | PolyHaven/Models/Containers/metal_trash_can/metal_trash_can.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0050 | Poly Haven / Models / Containers | modified_thermos | PolyHaven/Models/Containers/modified_thermos/modified_thermos.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0051 | Poly Haven / Models / Containers | multi_cleaner_5_litre | PolyHaven/Models/Containers/multi_cleaner_5_litre/multi_cleaner_5_litre.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0052 | Poly Haven / Models / Containers | multi_cleaner_bottle | PolyHaven/Models/Containers/multi_cleaner_bottle/multi_cleaner_bottle.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0053 | Poly Haven / Models / Containers | oil_tin | PolyHaven/Models/Containers/oil_tin/oil_tin.fbx | Prop | 不适合（写实建筑 / 室内） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0054 | Poly Haven / Models / Containers | old_military_crate | PolyHaven/Models/Containers/old_military_crate/old_military_crate.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0055 | Poly Haven / Models / Containers | planter_box_01 | PolyHaven/Models/Containers/planter_box_01/planter_box_01.fbx | Prop | 院落道具 / 资源堆（写实，需减面与风格化） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0056 | Poly Haven / Models / Containers | planter_box_02 | PolyHaven/Models/Containers/planter_box_02/planter_box_02.fbx | Prop | 院落道具 / 资源堆（写实，需减面与风格化） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0057 | Poly Haven / Models / Containers | planter_box_03 | PolyHaven/Models/Containers/planter_box_03/planter_box_03.fbx | Prop | 院落道具 / 资源堆（写实，需减面与风格化） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0058 | Poly Haven / Models / Containers | planter_pot_clay | PolyHaven/Models/Containers/planter_pot_clay/planter_pot_clay.fbx | Prop | 不适合（写实建筑 / 室内） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0059 | Poly Haven / Models / Containers | plastic_bottle_gallon | PolyHaven/Models/Containers/plastic_bottle_gallon/plastic_bottle_gallon.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0060 | Poly Haven / Models / Containers | plastic_container | PolyHaven/Models/Containers/plastic_container/plastic_container.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0061 | Poly Haven / Models / Containers | plastic_crate_01 | PolyHaven/Models/Containers/plastic_crate_01/plastic_crate_01.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0062 | Poly Haven / Models / Containers | plastic_crate_02 | PolyHaven/Models/Containers/plastic_crate_02/plastic_crate_02.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0063 | Poly Haven / Models / Containers | plastic_crate_03 | PolyHaven/Models/Containers/plastic_crate_03/plastic_crate_03.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0064 | Poly Haven / Models / Containers | plastic_jerrycan | PolyHaven/Models/Containers/plastic_jerrycan/plastic_jerrycan.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0065 | Poly Haven / Models / Containers | plastic_thermos | PolyHaven/Models/Containers/plastic_thermos/plastic_thermos.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0066 | Poly Haven / Models / Containers | portable_welding_cart | PolyHaven/Models/Containers/portable_welding_cart/portable_welding_cart.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0067 | Poly Haven / Models / Containers | russian_food_cans_01 | PolyHaven/Models/Containers/russian_food_cans_01/russian_food_cans_01.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0068 | Poly Haven / Models / Containers | seeding_tray_01 | PolyHaven/Models/Containers/seeding_tray_01/seeding_tray_01.fbx | Prop | 院落道具 / 资源堆（写实，需减面与风格化） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0069 | Poly Haven / Models / Containers | spray_paint_bottles | PolyHaven/Models/Containers/spray_paint_bottles/spray_paint_bottles.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0070 | Poly Haven / Models / Containers | treasure_chest | PolyHaven/Models/Containers/treasure_chest/treasure_chest.fbx | Prop | 不适合（写实建筑 / 室内） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0071 | Poly Haven / Models / Containers | watering_can_metal_01 | PolyHaven/Models/Containers/watering_can_metal_01/watering_can_metal_01.fbx | Prop | 院落道具 / 资源堆（写实，需减面与风格化） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0072 | Poly Haven / Models / Containers | wicker_basket_01 | PolyHaven/Models/Containers/wicker_basket_01/wicker_basket_01.fbx | Prop | 院落道具 / 资源堆（写实，需减面与风格化） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0073 | Poly Haven / Models / Containers | wicker_basket_02 | PolyHaven/Models/Containers/wicker_basket_02/wicker_basket_02.fbx | Prop | 院落道具 / 资源堆（写实，需减面与风格化） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0074 | Poly Haven / Models / Containers | wine_barrel_01 | PolyHaven/Models/Containers/wine_barrel_01/wine_barrel_01.fbx | Prop | 院落道具 / 资源堆（写实，需减面与风格化） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0075 | Poly Haven / Models / Containers | wine_bottles_01 | PolyHaven/Models/Containers/wine_bottles_01/wine_bottles_01.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0076 | Poly Haven / Models / Containers | wooden_barrels_01 | PolyHaven/Models/Containers/wooden_barrels_01/wooden_barrels_01.fbx | Prop | 院落道具 / 资源堆（写实，需减面与风格化） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0077 | Poly Haven / Models / Containers | wooden_bucket_01 | PolyHaven/Models/Containers/wooden_bucket_01/wooden_bucket_01.fbx | Prop | 院落道具 / 资源堆（写实，需减面与风格化） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0078 | Poly Haven / Models / Containers | wooden_bucket_02 | PolyHaven/Models/Containers/wooden_bucket_02/wooden_bucket_02.fbx | Prop | 院落道具 / 资源堆（写实，需减面与风格化） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0079 | Poly Haven / Models / Containers | wooden_crate_01 | PolyHaven/Models/Containers/wooden_crate_01/wooden_crate_01.fbx | Prop | 院落道具 / 资源堆（写实，需减面与风格化） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0080 | Poly Haven / Models / Containers | wooden_crate_02 | PolyHaven/Models/Containers/wooden_crate_02/wooden_crate_02.fbx | Prop | 院落道具 / 资源堆（写实，需减面与风格化） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0081 | Poly Haven / Models / Containers | wooden_military_crate | PolyHaven/Models/Containers/wooden_military_crate/wooden_military_crate.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0082 | Poly Haven / Models / Furniture | ArmChair_01 | PolyHaven/Models/Furniture/ArmChair_01/ArmChair_01.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0083 | Poly Haven / Models / Furniture | BarberShopChair_01 | PolyHaven/Models/Furniture/BarberShopChair_01/BarberShopChair_01.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0084 | Poly Haven / Models / Furniture | ClassicConsole_01 | PolyHaven/Models/Furniture/ClassicConsole_01/ClassicConsole_01.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0085 | Poly Haven / Models / Furniture | ClassicNightstand_01 | PolyHaven/Models/Furniture/ClassicNightstand_01/ClassicNightstand_01.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0086 | Poly Haven / Models / Furniture | CoffeeCart_01 | PolyHaven/Models/Furniture/CoffeeCart_01/CoffeeCart_01.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0087 | Poly Haven / Models / Furniture | CoffeeTable_01 | PolyHaven/Models/Furniture/CoffeeTable_01/CoffeeTable_01.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0088 | Poly Haven / Models / Furniture | GothicBed_01 | PolyHaven/Models/Furniture/GothicBed_01/GothicBed_01.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0089 | Poly Haven / Models / Furniture | GothicCabinet_01 | PolyHaven/Models/Furniture/GothicCabinet_01/GothicCabinet_01.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0090 | Poly Haven / Models / Furniture | GothicCommode_01 | PolyHaven/Models/Furniture/GothicCommode_01/GothicCommode_01.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0091 | Poly Haven / Models / Furniture | GreenChair_01 | PolyHaven/Models/Furniture/GreenChair_01/GreenChair_01.fbx | Prop | 不适合（写实建筑 / 室内） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0092 | Poly Haven / Models / Furniture | Ottoman_01 | PolyHaven/Models/Furniture/Ottoman_01/Ottoman_01.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0093 | Poly Haven / Models / Furniture | Rockingchair_01 | PolyHaven/Models/Furniture/Rockingchair_01/Rockingchair_01.fbx | Prop | 不适合（写实建筑 / 室内） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0094 | Poly Haven / Models / Furniture | SchoolChair_01 | PolyHaven/Models/Furniture/SchoolChair_01/SchoolChair_01.fbx | Prop | 不适合（写实建筑 / 室内） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0095 | Poly Haven / Models / Furniture | SchoolDesk_01 | PolyHaven/Models/Furniture/SchoolDesk_01/SchoolDesk_01.fbx | Prop | 不适合（写实建筑 / 室内） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0096 | Poly Haven / Models / Furniture | Shelf_01 | PolyHaven/Models/Furniture/Shelf_01/Shelf_01.fbx | Prop | 院落道具 / 资源堆（写实，需减面与风格化） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0097 | Poly Haven / Models / Furniture | Sofa_01 | PolyHaven/Models/Furniture/Sofa_01/Sofa_01.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0098 | Poly Haven / Models / Furniture | WoodenChair_01 | PolyHaven/Models/Furniture/WoodenChair_01/WoodenChair_01.fbx | Prop | 院落道具 / 资源堆（写实，需减面与风格化） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0099 | Poly Haven / Models / Furniture | WoodenTable_01 | PolyHaven/Models/Furniture/WoodenTable_01/WoodenTable_01.fbx | Prop | 院落道具 / 资源堆（写实，需减面与风格化） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0100 | Poly Haven / Models / Furniture | WoodenTable_02 | PolyHaven/Models/Furniture/WoodenTable_02/WoodenTable_02.fbx | Prop | 院落道具 / 资源堆（写实，需减面与风格化） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0101 | Poly Haven / Models / Furniture | WoodenTable_03 | PolyHaven/Models/Furniture/WoodenTable_03/WoodenTable_03.fbx | Prop | 院落道具 / 资源堆（写实，需减面与风格化） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0102 | Poly Haven / Models / Furniture | bar_chair_round_01 | PolyHaven/Models/Furniture/bar_chair_round_01/bar_chair_round_01.fbx | Prop | 不适合（写实建筑 / 室内） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0103 | Poly Haven / Models / Furniture | chinese_armchair | PolyHaven/Models/Furniture/chinese_armchair/chinese_armchair.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0104 | Poly Haven / Models / Furniture | chinese_cabinet | PolyHaven/Models/Furniture/chinese_cabinet/chinese_cabinet.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0105 | Poly Haven / Models / Furniture | chinese_commode | PolyHaven/Models/Furniture/chinese_commode/chinese_commode.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0106 | Poly Haven / Models / Furniture | chinese_console_table | PolyHaven/Models/Furniture/chinese_console_table/chinese_console_table.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0107 | Poly Haven / Models / Furniture | chinese_screen_panels | PolyHaven/Models/Furniture/chinese_screen_panels/chinese_screen_panels.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0108 | Poly Haven / Models / Furniture | chinese_sofa | PolyHaven/Models/Furniture/chinese_sofa/chinese_sofa.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0109 | Poly Haven / Models / Furniture | chinese_stool | PolyHaven/Models/Furniture/chinese_stool/chinese_stool.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0110 | Poly Haven / Models / Furniture | chinese_tea_table | PolyHaven/Models/Furniture/chinese_tea_table/chinese_tea_table.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0111 | Poly Haven / Models / Furniture | coffee_table_round_01 | PolyHaven/Models/Furniture/coffee_table_round_01/coffee_table_round_01.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0112 | Poly Haven / Models / Furniture | dining_chair_02 | PolyHaven/Models/Furniture/dining_chair_02/dining_chair_02.fbx | Prop | 不适合（写实建筑 / 室内） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0113 | Poly Haven / Models / Furniture | dining_table | PolyHaven/Models/Furniture/dining_table/dining_table.fbx | Prop | 不适合（写实建筑 / 室内） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0114 | Poly Haven / Models / Furniture | drawer_cabinet | PolyHaven/Models/Furniture/drawer_cabinet/drawer_cabinet.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0115 | Poly Haven / Models / Furniture | folding_wooden_stool | PolyHaven/Models/Furniture/folding_wooden_stool/folding_wooden_stool.fbx | Prop | 院落道具 / 资源堆（写实，需减面与风格化） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0116 | Poly Haven / Models / Furniture | gallinera_chair | PolyHaven/Models/Furniture/gallinera_chair/gallinera_chair.fbx | Prop | 不适合（写实建筑 / 室内） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0117 | Poly Haven / Models / Furniture | gallinera_table | PolyHaven/Models/Furniture/gallinera_table/gallinera_table.fbx | Prop | 不适合（写实建筑 / 室内） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0118 | Poly Haven / Models / Furniture | gothic_coffee_table | PolyHaven/Models/Furniture/gothic_coffee_table/gothic_coffee_table.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0119 | Poly Haven / Models / Furniture | industrial_coffee_table | PolyHaven/Models/Furniture/industrial_coffee_table/industrial_coffee_table.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0120 | Poly Haven / Models / Furniture | industrial_storage_cart | PolyHaven/Models/Furniture/industrial_storage_cart/industrial_storage_cart.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0121 | Poly Haven / Models / Furniture | metal_office_desk | PolyHaven/Models/Furniture/metal_office_desk/metal_office_desk.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0122 | Poly Haven / Models / Furniture | metal_stool_01 | PolyHaven/Models/Furniture/metal_stool_01/metal_stool_01.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0123 | Poly Haven / Models / Furniture | metal_stool_02 | PolyHaven/Models/Furniture/metal_stool_02/metal_stool_02.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0124 | Poly Haven / Models / Furniture | metal_stool_03 | PolyHaven/Models/Furniture/metal_stool_03/metal_stool_03.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0125 | Poly Haven / Models / Furniture | mid_century_lounge_chair | PolyHaven/Models/Furniture/mid_century_lounge_chair/mid_century_lounge_chair.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0126 | Poly Haven / Models / Furniture | modern_arm_chair_01 | PolyHaven/Models/Furniture/modern_arm_chair_01/modern_arm_chair_01.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0127 | Poly Haven / Models / Furniture | modern_coffee_table_01 | PolyHaven/Models/Furniture/modern_coffee_table_01/modern_coffee_table_01.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0128 | Poly Haven / Models / Furniture | modern_coffee_table_02 | PolyHaven/Models/Furniture/modern_coffee_table_02/modern_coffee_table_02.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0129 | Poly Haven / Models / Furniture | modern_wooden_cabinet | PolyHaven/Models/Furniture/modern_wooden_cabinet/modern_wooden_cabinet.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0130 | Poly Haven / Models / Furniture | modular_street_seating | PolyHaven/Models/Furniture/modular_street_seating/modular_street_seating.fbx | Prop | 不适合（写实建筑 / 室内） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0131 | Poly Haven / Models / Furniture | old_bed_frame | PolyHaven/Models/Furniture/old_bed_frame/old_bed_frame.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0132 | Poly Haven / Models / Furniture | ornate_mirror_01 | PolyHaven/Models/Furniture/ornate_mirror_01/ornate_mirror_01.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0133 | Poly Haven / Models / Furniture | outdoor_table_chair_set_01 | PolyHaven/Models/Furniture/outdoor_table_chair_set_01/outdoor_table_chair_set_01.fbx | Prop | 不适合（写实建筑 / 室内） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0134 | Poly Haven / Models / Furniture | painted_wooden_bench | PolyHaven/Models/Furniture/painted_wooden_bench/painted_wooden_bench.fbx | Prop | 院落道具 / 资源堆（写实，需减面与风格化） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0135 | Poly Haven / Models / Furniture | painted_wooden_cabinet | PolyHaven/Models/Furniture/painted_wooden_cabinet/painted_wooden_cabinet.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0136 | Poly Haven / Models / Furniture | painted_wooden_cabinet_02 | PolyHaven/Models/Furniture/painted_wooden_cabinet_02/painted_wooden_cabinet_02.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0137 | Poly Haven / Models / Furniture | painted_wooden_chair_01 | PolyHaven/Models/Furniture/painted_wooden_chair_01/painted_wooden_chair_01.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0138 | Poly Haven / Models / Furniture | painted_wooden_chair_02 | PolyHaven/Models/Furniture/painted_wooden_chair_02/painted_wooden_chair_02.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0139 | Poly Haven / Models / Furniture | painted_wooden_nightstand | PolyHaven/Models/Furniture/painted_wooden_nightstand/painted_wooden_nightstand.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0140 | Poly Haven / Models / Furniture | painted_wooden_shelves | PolyHaven/Models/Furniture/painted_wooden_shelves/painted_wooden_shelves.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0141 | Poly Haven / Models / Furniture | painted_wooden_sofa | PolyHaven/Models/Furniture/painted_wooden_sofa/painted_wooden_sofa.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0142 | Poly Haven / Models / Furniture | painted_wooden_stool | PolyHaven/Models/Furniture/painted_wooden_stool/painted_wooden_stool.fbx | Prop | 院落道具 / 资源堆（写实，需减面与风格化） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0143 | Poly Haven / Models / Furniture | painted_wooden_table | PolyHaven/Models/Furniture/painted_wooden_table/painted_wooden_table.fbx | Prop | 院落道具 / 资源堆（写实，需减面与风格化） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0144 | Poly Haven / Models / Furniture | plastic_monobloc_chair_01 | PolyHaven/Models/Furniture/plastic_monobloc_chair_01/plastic_monobloc_chair_01.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0145 | Poly Haven / Models / Furniture | round_wooden_table_01 | PolyHaven/Models/Furniture/round_wooden_table_01/round_wooden_table_01.fbx | Prop | 院落道具 / 资源堆（写实，需减面与风格化） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0146 | Poly Haven / Models / Furniture | round_wooden_table_02 | PolyHaven/Models/Furniture/round_wooden_table_02/round_wooden_table_02.fbx | Prop | 院落道具 / 资源堆（写实，需减面与风格化） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0147 | Poly Haven / Models / Furniture | side_table_01 | PolyHaven/Models/Furniture/side_table_01/side_table_01.fbx | Prop | 不适合（写实建筑 / 室内） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0148 | Poly Haven / Models / Furniture | side_table_tall_01 | PolyHaven/Models/Furniture/side_table_tall_01/side_table_tall_01.fbx | Prop | 不适合（写实建筑 / 室内） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0149 | Poly Haven / Models / Furniture | small_wooden_table_01 | PolyHaven/Models/Furniture/small_wooden_table_01/small_wooden_table_01.fbx | Prop | 院落道具 / 资源堆（写实，需减面与风格化） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0150 | Poly Haven / Models / Furniture | sofa_02 | PolyHaven/Models/Furniture/sofa_02/sofa_02.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0151 | Poly Haven / Models / Furniture | sofa_03 | PolyHaven/Models/Furniture/sofa_03/sofa_03.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0152 | Poly Haven / Models / Furniture | steel_frame_shelves_01 | PolyHaven/Models/Furniture/steel_frame_shelves_01/steel_frame_shelves_01.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0153 | Poly Haven / Models / Furniture | steel_frame_shelves_02 | PolyHaven/Models/Furniture/steel_frame_shelves_02/steel_frame_shelves_02.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0154 | Poly Haven / Models / Furniture | steel_frame_shelves_03 | PolyHaven/Models/Furniture/steel_frame_shelves_03/steel_frame_shelves_03.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0155 | Poly Haven / Models / Furniture | stone_fire_pit | PolyHaven/Models/Furniture/stone_fire_pit/stone_fire_pit.fbx | Prop | 院落道具 / 资源堆（写实，需减面与风格化） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0156 | Poly Haven / Models / Furniture | tool_cart | PolyHaven/Models/Furniture/tool_cart/tool_cart.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0157 | Poly Haven / Models / Furniture | vintage_cabinet_01 | PolyHaven/Models/Furniture/vintage_cabinet_01/vintage_cabinet_01.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0158 | Poly Haven / Models / Furniture | vintage_day_bed | PolyHaven/Models/Furniture/vintage_day_bed/vintage_day_bed.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0159 | Poly Haven / Models / Furniture | vintage_wooden_drawer_01 | PolyHaven/Models/Furniture/vintage_wooden_drawer_01/vintage_wooden_drawer_01.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0160 | Poly Haven / Models / Furniture | wooden_bookshelf_worn | PolyHaven/Models/Furniture/wooden_bookshelf_worn/wooden_bookshelf_worn.fbx | Prop | 不适合（写实建筑 / 室内） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0161 | Poly Haven / Models / Furniture | wooden_display_shelves_01 | PolyHaven/Models/Furniture/wooden_display_shelves_01/wooden_display_shelves_01.fbx | Prop | 不适合（写实建筑 / 室内） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0162 | Poly Haven / Models / Furniture | wooden_picnic_table | PolyHaven/Models/Furniture/wooden_picnic_table/wooden_picnic_table.fbx | Prop | 院落道具 / 资源堆（写实，需减面与风格化） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0163 | Poly Haven / Models / Furniture | wooden_stool_01 | PolyHaven/Models/Furniture/wooden_stool_01/wooden_stool_01.fbx | Prop | 院落道具 / 资源堆（写实，需减面与风格化） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0164 | Poly Haven / Models / Furniture | wooden_stool_02 | PolyHaven/Models/Furniture/wooden_stool_02/wooden_stool_02.fbx | Prop | 院落道具 / 资源堆（写实，需减面与风格化） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0165 | Poly Haven / Models / Furniture | wooden_table_02 | PolyHaven/Models/Furniture/wooden_table_02/wooden_table_02.fbx | Prop | 院落道具 / 资源堆（写实，需减面与风格化） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0166 | Poly Haven / Models / Furniture | worn_metal_rack | PolyHaven/Models/Furniture/worn_metal_rack/worn_metal_rack.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0167 | Poly Haven / Models / Plants | anthurium_botany_01 | PolyHaven/Models/Plants/anthurium_botany_01/anthurium_botany_01.fbx | Vegetation | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0168 | Poly Haven / Models / Plants | bark_debris_01 | PolyHaven/Models/Plants/bark_debris_01/bark_debris_01.fbx | Vegetation | 地图边缘植被（写实，需减面） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0169 | Poly Haven / Models / Plants | calathea_orbifolia_01 | PolyHaven/Models/Plants/calathea_orbifolia_01/calathea_orbifolia_01.fbx | Vegetation | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0170 | Poly Haven / Models / Plants | celandine_01 | PolyHaven/Models/Plants/celandine_01/celandine_01.fbx | Vegetation | 地图边缘植被（写实，需减面） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0171 | Poly Haven / Models / Plants | cheiridopsis_succulent | PolyHaven/Models/Plants/cheiridopsis_succulent/cheiridopsis_succulent.fbx | Vegetation | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0172 | Poly Haven / Models / Plants | crystalline_iceplant | PolyHaven/Models/Plants/crystalline_iceplant/crystalline_iceplant.fbx | Vegetation | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0173 | Poly Haven / Models / Plants | dandelion_01 | PolyHaven/Models/Plants/dandelion_01/dandelion_01.fbx | Vegetation | 地图边缘植被（写实，需减面） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0174 | Poly Haven / Models / Plants | dead_quiver_branch_01 | PolyHaven/Models/Plants/dead_quiver_branch_01/dead_quiver_branch_01.fbx | Vegetation | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0175 | Poly Haven / Models / Plants | dead_quiver_branch_02 | PolyHaven/Models/Plants/dead_quiver_branch_02/dead_quiver_branch_02.fbx | Vegetation | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0176 | Poly Haven / Models / Plants | dead_tree_trunk | PolyHaven/Models/Plants/dead_tree_trunk/dead_tree_trunk.fbx | Vegetation | 地图边缘植被（写实，需减面） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0177 | Poly Haven / Models / Plants | dead_tree_trunk_02 | PolyHaven/Models/Plants/dead_tree_trunk_02/dead_tree_trunk_02.fbx | Vegetation | 地图边缘植被（写实，需减面） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0178 | Poly Haven / Models / Plants | didelta_spinosa | PolyHaven/Models/Plants/didelta_spinosa/didelta_spinosa.fbx | Vegetation | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0179 | Poly Haven / Models / Plants | dry_branches_medium_01 | PolyHaven/Models/Plants/dry_branches_medium_01/dry_branches_medium_01.fbx | Vegetation | 地图边缘植被（写实，需减面） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0180 | Poly Haven / Models / Plants | dry_quiver_leaf | PolyHaven/Models/Plants/dry_quiver_leaf/dry_quiver_leaf.fbx | Vegetation | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0181 | Poly Haven / Models / Plants | fern_02 | PolyHaven/Models/Plants/fern_02/fern_02.fbx | Vegetation | 地图边缘植被（写实，需减面） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0182 | Poly Haven / Models / Plants | fir_sapling | PolyHaven/Models/Plants/fir_sapling/fir_sapling.fbx | Vegetation | 地图边缘植被（写实，需减面） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0183 | Poly Haven / Models / Plants | fir_sapling_medium | PolyHaven/Models/Plants/fir_sapling_medium/fir_sapling_medium.fbx | Vegetation | 地图边缘植被（写实，需减面） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0184 | Poly Haven / Models / Plants | fir_tree_01 | PolyHaven/Models/Plants/fir_tree_01/fir_tree_01.fbx | Vegetation | 地图边缘植被（写实，需减面） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0185 | Poly Haven / Models / Plants | flower_empodium | PolyHaven/Models/Plants/flower_empodium/flower_empodium.fbx | Vegetation | 地图边缘植被（写实，需减面） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0186 | Poly Haven / Models / Plants | flower_gazania | PolyHaven/Models/Plants/flower_gazania/flower_gazania.fbx | Vegetation | 地图边缘植被（写实，需减面） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0187 | Poly Haven / Models / Plants | flower_heliophila | PolyHaven/Models/Plants/flower_heliophila/flower_heliophila.fbx | Vegetation | 地图边缘植被（写实，需减面） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0188 | Poly Haven / Models / Plants | flower_stinkkruid | PolyHaven/Models/Plants/flower_stinkkruid/flower_stinkkruid.fbx | Vegetation | 地图边缘植被（写实，需减面） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0189 | Poly Haven / Models / Plants | flower_ursinia | PolyHaven/Models/Plants/flower_ursinia/flower_ursinia.fbx | Vegetation | 地图边缘植被（写实，需减面） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0190 | Poly Haven / Models / Plants | garden_hose_wall_mounted_01 | PolyHaven/Models/Plants/garden_hose_wall_mounted_01/garden_hose_wall_mounted_01.fbx | Vegetation | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0191 | Poly Haven / Models / Plants | grass_medium_02 | PolyHaven/Models/Plants/grass_medium_02/grass_medium_02.fbx | Vegetation | 地图边缘植被（写实，需减面） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0192 | Poly Haven / Models / Plants | island_tree_01 | PolyHaven/Models/Plants/island_tree_01/island_tree_01.fbx | Vegetation | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0193 | Poly Haven / Models / Plants | island_tree_02 | PolyHaven/Models/Plants/island_tree_02/island_tree_02.fbx | Vegetation | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0194 | Poly Haven / Models / Plants | island_tree_03 | PolyHaven/Models/Plants/island_tree_03/island_tree_03.fbx | Vegetation | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0195 | Poly Haven / Models / Plants | jacaranda_tree | PolyHaven/Models/Plants/jacaranda_tree/jacaranda_tree.fbx | Vegetation | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0196 | Poly Haven / Models / Plants | leipoldtia_schultzei | PolyHaven/Models/Plants/leipoldtia_schultzei/leipoldtia_schultzei.fbx | Vegetation | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0197 | Poly Haven / Models / Plants | moss_01 | PolyHaven/Models/Plants/moss_01/moss_01.fbx | Vegetation | 地图边缘植被（写实，需减面） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0198 | Poly Haven / Models / Plants | nettle_plant | PolyHaven/Models/Plants/nettle_plant/nettle_plant.fbx | Vegetation | 地图边缘植被（写实，需减面） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0199 | Poly Haven / Models / Plants | othonna_cerarioides | PolyHaven/Models/Plants/othonna_cerarioides/othonna_cerarioides.fbx | Vegetation | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0200 | Poly Haven / Models / Plants | pachira_aquatica_01 | PolyHaven/Models/Plants/pachira_aquatica_01/pachira_aquatica_01.fbx | Vegetation | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0201 | Poly Haven / Models / Plants | periwinkle_plant | PolyHaven/Models/Plants/periwinkle_plant/periwinkle_plant.fbx | Vegetation | 地图边缘植被（写实，需减面） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0202 | Poly Haven / Models / Plants | pine_roots | PolyHaven/Models/Plants/pine_roots/pine_roots.fbx | Vegetation | 地图边缘植被（写实，需减面） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0203 | Poly Haven / Models / Plants | pine_sapling_medium | PolyHaven/Models/Plants/pine_sapling_medium/pine_sapling_medium.fbx | Vegetation | 地图边缘植被（写实，需减面） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0204 | Poly Haven / Models / Plants | pine_sapling_small | PolyHaven/Models/Plants/pine_sapling_small/pine_sapling_small.fbx | Vegetation | 地图边缘植被（写实，需减面） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0205 | Poly Haven / Models / Plants | pine_tree_01 | PolyHaven/Models/Plants/pine_tree_01/pine_tree_01.fbx | Vegetation | 地图边缘植被（写实，需减面） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0206 | Poly Haven / Models / Plants | potted_plant_01 | PolyHaven/Models/Plants/potted_plant_01/potted_plant_01.fbx | Vegetation | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0207 | Poly Haven / Models / Plants | potted_plant_02 | PolyHaven/Models/Plants/potted_plant_02/potted_plant_02.fbx | Vegetation | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0208 | Poly Haven / Models / Plants | potted_plant_04 | PolyHaven/Models/Plants/potted_plant_04/potted_plant_04.fbx | Vegetation | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0209 | Poly Haven / Models / Plants | quiver_tree_01 | PolyHaven/Models/Plants/quiver_tree_01/quiver_tree_01.fbx | Vegetation | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0210 | Poly Haven / Models / Plants | quiver_tree_02 | PolyHaven/Models/Plants/quiver_tree_02/quiver_tree_02.fbx | Vegetation | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0211 | Poly Haven / Models / Plants | root_cluster_01 | PolyHaven/Models/Plants/root_cluster_01/root_cluster_01.fbx | Vegetation | 地图边缘植被（写实，需减面） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0212 | Poly Haven / Models / Plants | searsia_lucida | PolyHaven/Models/Plants/searsia_lucida/searsia_lucida.fbx | Vegetation | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0213 | Poly Haven / Models / Plants | shrub_01 | PolyHaven/Models/Plants/shrub_01/shrub_01.fbx | Vegetation | 地图边缘植被（写实，需减面） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0214 | Poly Haven / Models / Plants | shrub_02 | PolyHaven/Models/Plants/shrub_02/shrub_02.fbx | Vegetation | 地图边缘植被（写实，需减面） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0215 | Poly Haven / Models / Plants | shrub_03 | PolyHaven/Models/Plants/shrub_03/shrub_03.fbx | Vegetation | 地图边缘植被（写实，需减面） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0216 | Poly Haven / Models / Plants | shrub_04 | PolyHaven/Models/Plants/shrub_04/shrub_04.fbx | Vegetation | 地图边缘植被（写实，需减面） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0217 | Poly Haven / Models / Plants | shrub_sorrel_01 | PolyHaven/Models/Plants/shrub_sorrel_01/shrub_sorrel_01.fbx | Vegetation | 地图边缘植被（写实，需减面） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0218 | Poly Haven / Models / Plants | single_root | PolyHaven/Models/Plants/single_root/single_root.fbx | Vegetation | 地图边缘植被（写实，需减面） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0219 | Poly Haven / Models / Plants | tree_small_02 | PolyHaven/Models/Plants/tree_small_02/tree_small_02.fbx | Vegetation | 地图边缘植被（写实，需减面） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0220 | Poly Haven / Models / Plants | tree_stump_01 | PolyHaven/Models/Plants/tree_stump_01/tree_stump_01.fbx | Vegetation | 地图边缘植被（写实，需减面） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0221 | Poly Haven / Models / Plants | tree_stump_02 | PolyHaven/Models/Plants/tree_stump_02/tree_stump_02.fbx | Vegetation | 地图边缘植被（写实，需减面） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0222 | Poly Haven / Models / Plants | weed_plant_02 | PolyHaven/Models/Plants/weed_plant_02/weed_plant_02.fbx | Vegetation | 地图边缘植被（写实，需减面） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0223 | Poly Haven / Models / Plants | wild_rooibos_bush | PolyHaven/Models/Plants/wild_rooibos_bush/wild_rooibos_bush.fbx | Vegetation | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0224 | Poly Haven / Models / Rocks | boulder_01 | PolyHaven/Models/Rocks/boulder_01/boulder_01.fbx | Rock | 资源节点（石）/ 采石场 远景 | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0225 | Poly Haven / Models / Rocks | coast_land_rocks_02 | PolyHaven/Models/Rocks/coast_land_rocks_02/coast_land_rocks_02.fbx | Rock | 资源节点（石）/ 采石场 远景 | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0226 | Poly Haven / Models / Rocks | coast_land_rocks_03 | PolyHaven/Models/Rocks/coast_land_rocks_03/coast_land_rocks_03.fbx | Rock | 资源节点（石）/ 采石场 远景 | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0227 | Poly Haven / Models / Rocks | coast_land_rocks_04 | PolyHaven/Models/Rocks/coast_land_rocks_04/coast_land_rocks_04.fbx | Rock | 资源节点（石）/ 采石场 远景 | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0228 | Poly Haven / Models / Rocks | coast_line_01 | PolyHaven/Models/Rocks/coast_line_01/coast_line_01.fbx | Rock | 资源节点（石）/ 采石场 远景 | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0229 | Poly Haven / Models / Rocks | coast_line_02 | PolyHaven/Models/Rocks/coast_line_02/coast_line_02.fbx | Rock | 资源节点（石）/ 采石场 远景 | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0230 | Poly Haven / Models / Rocks | coast_rocks_01 | PolyHaven/Models/Rocks/coast_rocks_01/coast_rocks_01.fbx | Rock | 资源节点（石）/ 采石场 远景 | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0231 | Poly Haven / Models / Rocks | coast_rocks_02 | PolyHaven/Models/Rocks/coast_rocks_02/coast_rocks_02.fbx | Rock | 资源节点（石）/ 采石场 远景 | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0232 | Poly Haven / Models / Rocks | coast_rocks_03 | PolyHaven/Models/Rocks/coast_rocks_03/coast_rocks_03.fbx | Rock | 资源节点（石）/ 采石场 远景 | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0233 | Poly Haven / Models / Rocks | coast_rocks_05 | PolyHaven/Models/Rocks/coast_rocks_05/coast_rocks_05.fbx | Rock | 资源节点（石）/ 采石场 远景 | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0234 | Poly Haven / Models / Rocks | coastal_cliff_04 | PolyHaven/Models/Rocks/coastal_cliff_04/coastal_cliff_04.fbx | Rock | 资源节点（石）/ 采石场 远景 | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0235 | Poly Haven / Models / Rocks | moon_rock_01 | PolyHaven/Models/Rocks/moon_rock_01/moon_rock_01.fbx | Rock | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0236 | Poly Haven / Models / Rocks | moon_rock_02 | PolyHaven/Models/Rocks/moon_rock_02/moon_rock_02.fbx | Rock | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0237 | Poly Haven / Models / Rocks | moon_rock_03 | PolyHaven/Models/Rocks/moon_rock_03/moon_rock_03.fbx | Rock | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0238 | Poly Haven / Models / Rocks | moon_rock_04 | PolyHaven/Models/Rocks/moon_rock_04/moon_rock_04.fbx | Rock | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0239 | Poly Haven / Models / Rocks | moon_rock_05 | PolyHaven/Models/Rocks/moon_rock_05/moon_rock_05.fbx | Rock | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0240 | Poly Haven / Models / Rocks | moon_rock_06 | PolyHaven/Models/Rocks/moon_rock_06/moon_rock_06.fbx | Rock | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0241 | Poly Haven / Models / Rocks | moon_rock_07 | PolyHaven/Models/Rocks/moon_rock_07/moon_rock_07.fbx | Rock | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0242 | Poly Haven / Models / Rocks | mountainside | PolyHaven/Models/Rocks/mountainside/mountainside.fbx | Rock | 资源节点（石）/ 采石场 远景 | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0243 | Poly Haven / Models / Rocks | namaqualand_boulder_02 | PolyHaven/Models/Rocks/namaqualand_boulder_02/namaqualand_boulder_02.fbx | Rock | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0244 | Poly Haven / Models / Rocks | namaqualand_boulder_03 | PolyHaven/Models/Rocks/namaqualand_boulder_03/namaqualand_boulder_03.fbx | Rock | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0245 | Poly Haven / Models / Rocks | namaqualand_boulder_04 | PolyHaven/Models/Rocks/namaqualand_boulder_04/namaqualand_boulder_04.fbx | Rock | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0246 | Poly Haven / Models / Rocks | namaqualand_boulder_05 | PolyHaven/Models/Rocks/namaqualand_boulder_05/namaqualand_boulder_05.fbx | Rock | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0247 | Poly Haven / Models / Rocks | namaqualand_boulder_06 | PolyHaven/Models/Rocks/namaqualand_boulder_06/namaqualand_boulder_06.fbx | Rock | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0248 | Poly Haven / Models / Rocks | namaqualand_boulders_01 | PolyHaven/Models/Rocks/namaqualand_boulders_01/namaqualand_boulders_01.fbx | Rock | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0249 | Poly Haven / Models / Rocks | namaqualand_cliff_01 | PolyHaven/Models/Rocks/namaqualand_cliff_01/namaqualand_cliff_01.fbx | Rock | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0250 | Poly Haven / Models / Rocks | namaqualand_cliff_02 | PolyHaven/Models/Rocks/namaqualand_cliff_02/namaqualand_cliff_02.fbx | Rock | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0251 | Poly Haven / Models / Rocks | namaqualand_rocks_01 | PolyHaven/Models/Rocks/namaqualand_rocks_01/namaqualand_rocks_01.fbx | Rock | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0252 | Poly Haven / Models / Rocks | namaqualand_stones_01 | PolyHaven/Models/Rocks/namaqualand_stones_01/namaqualand_stones_01.fbx | Rock | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0253 | Poly Haven / Models / Rocks | rock_07 | PolyHaven/Models/Rocks/rock_07/rock_07.fbx | Rock | 资源节点（石）/ 采石场 远景 | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0254 | Poly Haven / Models / Rocks | rock_09 | PolyHaven/Models/Rocks/rock_09/rock_09.fbx | Rock | 资源节点（石）/ 采石场 远景 | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0255 | Poly Haven / Models / Rocks | rock_face_01 | PolyHaven/Models/Rocks/rock_face_01/rock_face_01.fbx | Rock | 资源节点（石）/ 采石场 远景 | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0256 | Poly Haven / Models / Rocks | rock_face_02 | PolyHaven/Models/Rocks/rock_face_02/rock_face_02.fbx | Rock | 资源节点（石）/ 采石场 远景 | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0257 | Poly Haven / Models / Rocks | rock_moss_set_01 | PolyHaven/Models/Rocks/rock_moss_set_01/rock_moss_set_01.fbx | Rock | 资源节点（石）/ 采石场 远景 | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0258 | Poly Haven / Models / Rocks | rock_moss_set_02 | PolyHaven/Models/Rocks/rock_moss_set_02/rock_moss_set_02.fbx | Rock | 资源节点（石）/ 采石场 远景 | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0259 | Poly Haven / Models / Rocks | sand_rocks_small_01 | PolyHaven/Models/Rocks/sand_rocks_small_01/sand_rocks_small_01.fbx | Rock | 资源节点（石）/ 采石场 远景 | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0260 | Poly Haven / Models / Rocks | stone_01 | PolyHaven/Models/Rocks/stone_01/stone_01.fbx | Rock | 资源节点（石）/ 采石场 远景 | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0261 | Poly Haven / Models / Structures | concrete_road_barrier | PolyHaven/Models/Structures/concrete_road_barrier/concrete_road_barrier.fbx | Structure | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0262 | Poly Haven / Models / Structures | concrete_road_barrier_02 | PolyHaven/Models/Structures/concrete_road_barrier_02/concrete_road_barrier_02.fbx | Structure | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0263 | Poly Haven / Models / Structures | fire_hydrant | PolyHaven/Models/Structures/fire_hydrant/fire_hydrant.fbx | Structure | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0264 | Poly Haven / Models / Structures | gate_latch_01 | PolyHaven/Models/Structures/gate_latch_01/gate_latch_01.fbx | Structure | 院落道具 / 资源堆（写实，需减面与风格化） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0265 | Poly Haven / Models / Structures | large_castle_door | PolyHaven/Models/Structures/large_castle_door/large_castle_door.fbx | Structure | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0266 | Poly Haven / Models / Structures | large_iron_gate | PolyHaven/Models/Structures/large_iron_gate/large_iron_gate.fbx | Structure | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0267 | Poly Haven / Models / Structures | modular_airduct_circular_01 | PolyHaven/Models/Structures/modular_airduct_circular_01/modular_airduct_circular_01.fbx | Structure | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0268 | Poly Haven / Models / Structures | modular_chainlink_fence | PolyHaven/Models/Structures/modular_chainlink_fence/modular_chainlink_fence.fbx | Structure | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0269 | Poly Haven / Models / Structures | modular_electricity_poles | PolyHaven/Models/Structures/modular_electricity_poles/modular_electricity_poles.fbx | Structure | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0270 | Poly Haven / Models / Structures | modular_factory_facade | PolyHaven/Models/Structures/modular_factory_facade/modular_factory_facade.fbx | Structure | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0271 | Poly Haven / Models / Structures | modular_fire_escape | PolyHaven/Models/Structures/modular_fire_escape/modular_fire_escape.fbx | Structure | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0272 | Poly Haven / Models / Structures | modular_fort_01 | PolyHaven/Models/Structures/modular_fort_01/modular_fort_01.fbx | Structure | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0273 | Poly Haven / Models / Structures | modular_industrial_pipes_01 | PolyHaven/Models/Structures/modular_industrial_pipes_01/modular_industrial_pipes_01.fbx | Structure | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0274 | Poly Haven / Models / Structures | modular_metal_gutter | PolyHaven/Models/Structures/modular_metal_gutter/modular_metal_gutter.fbx | Structure | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0275 | Poly Haven / Models / Structures | modular_pipes | PolyHaven/Models/Structures/modular_pipes/modular_pipes.fbx | Structure | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0276 | Poly Haven / Models / Structures | modular_pipes_plastic_01 | PolyHaven/Models/Structures/modular_pipes_plastic_01/modular_pipes_plastic_01.fbx | Structure | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0277 | Poly Haven / Models / Structures | modular_urban_apartments_facade | PolyHaven/Models/Structures/modular_urban_apartments_facade/modular_urban_apartments_facade.fbx | Structure | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0278 | Poly Haven / Models / Structures | modular_wooden_pier | PolyHaven/Models/Structures/modular_wooden_pier/modular_wooden_pier.fbx | Structure | 木桥 参考（写实，需重做） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0279 | Poly Haven / Models / Structures | rollershutter_door | PolyHaven/Models/Structures/rollershutter_door/rollershutter_door.fbx | Structure | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0280 | Poly Haven / Models / Structures | rollershutter_window_01 | PolyHaven/Models/Structures/rollershutter_window_01/rollershutter_window_01.fbx | Structure | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0281 | Poly Haven / Models / Structures | rollershutter_window_02 | PolyHaven/Models/Structures/rollershutter_window_02/rollershutter_window_02.fbx | Structure | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0282 | Poly Haven / Models / Structures | rollershutter_window_03 | PolyHaven/Models/Structures/rollershutter_window_03/rollershutter_window_03.fbx | Structure | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0283 | Poly Haven / Models / Structures | stone_fire_pit | PolyHaven/Models/Structures/stone_fire_pit/stone_fire_pit.fbx | Structure | 院落道具 / 资源堆（写实，需减面与风格化） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0284 | Poly Haven / Models / Structures | utility_box_01 | PolyHaven/Models/Structures/utility_box_01/utility_box_01.fbx | Structure | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0285 | Poly Haven / Models / Structures | utility_box_02 | PolyHaven/Models/Structures/utility_box_02/utility_box_02.fbx | Structure | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0286 | Poly Haven / Models / Structures | water_manhole_cover | PolyHaven/Models/Structures/water_manhole_cover/water_manhole_cover.fbx | Structure | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0287 | Poly Haven / Models / Tools | Drill_01 | PolyHaven/Models/Tools/Drill_01/Drill_01.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0288 | Poly Haven / Models / Tools | Megaphone_01 | PolyHaven/Models/Tools/Megaphone_01/Megaphone_01.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0289 | Poly Haven / Models / Tools | adjustable_wrench | PolyHaven/Models/Tools/adjustable_wrench/adjustable_wrench.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0290 | Poly Haven / Models / Tools | ammo_box | PolyHaven/Models/Tools/ammo_box/ammo_box.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0291 | Poly Haven / Models / Tools | bench_vice_01 | PolyHaven/Models/Tools/bench_vice_01/bench_vice_01.fbx | Prop | 不适合（写实建筑 / 室内） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0292 | Poly Haven / Models / Tools | binoculars | PolyHaven/Models/Tools/binoculars/binoculars.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0293 | Poly Haven / Models / Tools | bolt_cutters_01 | PolyHaven/Models/Tools/bolt_cutters_01/bolt_cutters_01.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0294 | Poly Haven / Models / Tools | brass_blowtorch | PolyHaven/Models/Tools/brass_blowtorch/brass_blowtorch.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0295 | Poly Haven / Models / Tools | bunsen_burner | PolyHaven/Models/Tools/bunsen_burner/bunsen_burner.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0296 | Poly Haven / Models / Tools | chemistry_set | PolyHaven/Models/Tools/chemistry_set/chemistry_set.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0297 | Poly Haven / Models / Tools | cleaner_tin_01 | PolyHaven/Models/Tools/cleaner_tin_01/cleaner_tin_01.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0298 | Poly Haven / Models / Tools | combination_wrench | PolyHaven/Models/Tools/combination_wrench/combination_wrench.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0299 | Poly Haven / Models / Tools | cross_pein_hammer | PolyHaven/Models/Tools/cross_pein_hammer/cross_pein_hammer.fbx | Prop | 院落道具 / 资源堆（写实，需减面与风格化） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0300 | Poly Haven / Models / Tools | crowbar_01 | PolyHaven/Models/Tools/crowbar_01/crowbar_01.fbx | Prop | 不适合（写实建筑 / 室内） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0301 | Poly Haven / Models / Tools | drain_cleaner | PolyHaven/Models/Tools/drain_cleaner/drain_cleaner.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0302 | Poly Haven / Models / Tools | drill_press_01 | PolyHaven/Models/Tools/drill_press_01/drill_press_01.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0303 | Poly Haven / Models / Tools | dustpan | PolyHaven/Models/Tools/dustpan/dustpan.fbx | Prop | 院落道具 / 资源堆（写实，需减面与风格化） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0304 | Poly Haven / Models / Tools | flathead_screwdriver | PolyHaven/Models/Tools/flathead_screwdriver/flathead_screwdriver.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0305 | Poly Haven / Models / Tools | garden_sprinkler_01 | PolyHaven/Models/Tools/garden_sprinkler_01/garden_sprinkler_01.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0306 | Poly Haven / Models / Tools | hand_plane_no4 | PolyHaven/Models/Tools/hand_plane_no4/hand_plane_no4.fbx | Prop | 院落道具 / 资源堆（写实，需减面与风格化） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0307 | Poly Haven / Models / Tools | handsaw_wood | PolyHaven/Models/Tools/handsaw_wood/handsaw_wood.fbx | Prop | 院落道具 / 资源堆（写实，需减面与风格化） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0308 | Poly Haven / Models / Tools | hatchet | PolyHaven/Models/Tools/hatchet/hatchet.fbx | Prop | 院落道具 / 资源堆（写实，需减面与风格化） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0309 | Poly Haven / Models / Tools | industrial_microscope | PolyHaven/Models/Tools/industrial_microscope/industrial_microscope.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0310 | Poly Haven / Models / Tools | ladder_sectioned_01 | PolyHaven/Models/Tools/ladder_sectioned_01/ladder_sectioned_01.fbx | Prop | 不适合（写实建筑 / 室内） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0311 | Poly Haven / Models / Tools | lubricant_spray | PolyHaven/Models/Tools/lubricant_spray/lubricant_spray.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0312 | Poly Haven / Models / Tools | magnifying_glass_01 | PolyHaven/Models/Tools/magnifying_glass_01/magnifying_glass_01.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0313 | Poly Haven / Models / Tools | measuring_tape_01 | PolyHaven/Models/Tools/measuring_tape_01/measuring_tape_01.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0314 | Poly Haven / Models / Tools | medical_tape | PolyHaven/Models/Tools/medical_tape/medical_tape.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0315 | Poly Haven / Models / Tools | metal_tool_chest | PolyHaven/Models/Tools/metal_tool_chest/metal_tool_chest.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0316 | Poly Haven / Models / Tools | metal_toolbox | PolyHaven/Models/Tools/metal_toolbox/metal_toolbox.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0317 | Poly Haven / Models / Tools | old_drill_press | PolyHaven/Models/Tools/old_drill_press/old_drill_press.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0318 | Poly Haven / Models / Tools | old_gas_mask | PolyHaven/Models/Tools/old_gas_mask/old_gas_mask.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0319 | Poly Haven / Models / Tools | old_military_compressor | PolyHaven/Models/Tools/old_military_compressor/old_military_compressor.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0320 | Poly Haven / Models / Tools | overhead_crane | PolyHaven/Models/Tools/overhead_crane/overhead_crane.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0321 | Poly Haven / Models / Tools | pastic_torch_6v | PolyHaven/Models/Tools/pastic_torch_6v/pastic_torch_6v.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0322 | Poly Haven / Models / Tools | picke_dirty_01 | PolyHaven/Models/Tools/picke_dirty_01/picke_dirty_01.fbx | Prop | 院落道具 / 资源堆（写实，需减面与风格化） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0323 | Poly Haven / Models / Tools | pipe_wrench | PolyHaven/Models/Tools/pipe_wrench/pipe_wrench.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0324 | Poly Haven / Models / Tools | plastic_broom | PolyHaven/Models/Tools/plastic_broom/plastic_broom.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0325 | Poly Haven / Models / Tools | pliers | PolyHaven/Models/Tools/pliers/pliers.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0326 | Poly Haven / Models / Tools | plunger | PolyHaven/Models/Tools/plunger/plunger.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0327 | Poly Haven / Models / Tools | portable_searchlight | PolyHaven/Models/Tools/portable_searchlight/portable_searchlight.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0328 | Poly Haven / Models / Tools | power_box_01 | PolyHaven/Models/Tools/power_box_01/power_box_01.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0329 | Poly Haven / Models / Tools | propane_torch | PolyHaven/Models/Tools/propane_torch/propane_torch.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0330 | Poly Haven / Models / Tools | propane_torch_02 | PolyHaven/Models/Tools/propane_torch_02/propane_torch_02.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0331 | Poly Haven / Models / Tools | ratchet_wrench | PolyHaven/Models/Tools/ratchet_wrench/ratchet_wrench.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0332 | Poly Haven / Models / Tools | retro_multimeter | PolyHaven/Models/Tools/retro_multimeter/retro_multimeter.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0333 | Poly Haven / Models / Tools | rusted_hacksaw | PolyHaven/Models/Tools/rusted_hacksaw/rusted_hacksaw.fbx | Prop | 院落道具 / 资源堆（写实，需减面与风格化） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0334 | Poly Haven / Models / Tools | rusted_spade_01 | PolyHaven/Models/Tools/rusted_spade_01/rusted_spade_01.fbx | Prop | 院落道具 / 资源堆（写实，需减面与风格化） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0335 | Poly Haven / Models / Tools | screwdriver | PolyHaven/Models/Tools/screwdriver/screwdriver.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0336 | Poly Haven / Models / Tools | screwdrivers_02 | PolyHaven/Models/Tools/screwdrivers_02/screwdrivers_02.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0337 | Poly Haven / Models / Tools | seadogs_compass | PolyHaven/Models/Tools/seadogs_compass/seadogs_compass.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0338 | Poly Haven / Models / Tools | sledgehammer_01 | PolyHaven/Models/Tools/sledgehammer_01/sledgehammer_01.fbx | Prop | 院落道具 / 资源堆（写实，需减面与风格化） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0339 | Poly Haven / Models / Tools | small_oil_can_01 | PolyHaven/Models/Tools/small_oil_can_01/small_oil_can_01.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0340 | Poly Haven / Models / Tools | small_plastic_torch | PolyHaven/Models/Tools/small_plastic_torch/small_plastic_torch.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0341 | Poly Haven / Models / Tools | spinning_wheel_01 | PolyHaven/Models/Tools/spinning_wheel_01/spinning_wheel_01.fbx | Prop | 院落道具 / 资源堆（写实，需减面与风格化） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0342 | Poly Haven / Models / Tools | spray_paint_bottles_02 | PolyHaven/Models/Tools/spray_paint_bottles_02/spray_paint_bottles_02.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0343 | Poly Haven / Models / Tools | tire_pump | PolyHaven/Models/Tools/tire_pump/tire_pump.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0344 | Poly Haven / Models / Tools | tongue_groove_pliers | PolyHaven/Models/Tools/tongue_groove_pliers/tongue_groove_pliers.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0345 | Poly Haven / Models / Tools | trowel_01 | PolyHaven/Models/Tools/trowel_01/trowel_01.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0346 | Poly Haven / Models / Tools | vintage_flashlight | PolyHaven/Models/Tools/vintage_flashlight/vintage_flashlight.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0347 | Poly Haven / Models / Tools | vintage_hand_drill | PolyHaven/Models/Tools/vintage_hand_drill/vintage_hand_drill.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0348 | Poly Haven / Models / Tools | vintage_lighter | PolyHaven/Models/Tools/vintage_lighter/vintage_lighter.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0349 | Poly Haven / Models / Tools | vintage_microscope | PolyHaven/Models/Tools/vintage_microscope/vintage_microscope.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0350 | Poly Haven / Models / Tools | vintage_stapler | PolyHaven/Models/Tools/vintage_stapler/vintage_stapler.fbx | Prop | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0351 | Poly Haven / Models / Tools | watering_can_metal_01 | PolyHaven/Models/Tools/watering_can_metal_01/watering_can_metal_01.fbx | Prop | 院落道具 / 资源堆（写实，需减面与风格化） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0352 | Poly Haven / Models / Tools | wooden_axe_03 | PolyHaven/Models/Tools/wooden_axe_03/wooden_axe_03.fbx | Prop | 院落道具 / 资源堆（写实，需减面与风格化） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0353 | Poly Haven / Models / Tools | wooden_broom | PolyHaven/Models/Tools/wooden_broom/wooden_broom.fbx | Prop | 院落道具 / 资源堆（写实，需减面与风格化） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0354 | Poly Haven / Models / Tools | wooden_hammer_01 | PolyHaven/Models/Tools/wooden_hammer_01/wooden_hammer_01.fbx | Prop | 院落道具 / 资源堆（写实，需减面与风格化） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0355 | Poly Haven / Models / Tools | wooden_ladder | PolyHaven/Models/Tools/wooden_ladder/wooden_ladder.fbx | Prop | 院落道具 / 资源堆（写实，需减面与风格化） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0356 | Poly Haven / Models / Tools | wooden_ladder_02 | PolyHaven/Models/Tools/wooden_ladder_02/wooden_ladder_02.fbx | Prop | 院落道具 / 资源堆（写实，需减面与风格化） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0357 | Poly Haven / Models / Trees | dead_quiver_trunk | PolyHaven/Models/Trees/dead_quiver_trunk/dead_quiver_trunk.fbx | Vegetation | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0358 | Poly Haven / Models / Trees | dead_tree_trunk_02 | PolyHaven/Models/Trees/dead_tree_trunk_02/dead_tree_trunk_02.fbx | Vegetation | 地图边缘植被（写实，需减面） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0359 | Poly Haven / Models / Trees | fir_sapling | PolyHaven/Models/Trees/fir_sapling/fir_sapling.fbx | Vegetation | 地图边缘植被（写实，需减面） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0360 | Poly Haven / Models / Trees | fir_sapling_medium | PolyHaven/Models/Trees/fir_sapling_medium/fir_sapling_medium.fbx | Vegetation | 地图边缘植被（写实，需减面） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0361 | Poly Haven / Models / Trees | fir_tree_01 | PolyHaven/Models/Trees/fir_tree_01/fir_tree_01.fbx | Vegetation | 地图边缘植被（写实，需减面） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0362 | Poly Haven / Models / Trees | island_tree_01 | PolyHaven/Models/Trees/island_tree_01/island_tree_01.fbx | Vegetation | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0363 | Poly Haven / Models / Trees | island_tree_02 | PolyHaven/Models/Trees/island_tree_02/island_tree_02.fbx | Vegetation | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0364 | Poly Haven / Models / Trees | island_tree_03 | PolyHaven/Models/Trees/island_tree_03/island_tree_03.fbx | Vegetation | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0365 | Poly Haven / Models / Trees | jacaranda_tree | PolyHaven/Models/Trees/jacaranda_tree/jacaranda_tree.fbx | Vegetation | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0366 | Poly Haven / Models / Trees | othonna_cerarioides | PolyHaven/Models/Trees/othonna_cerarioides/othonna_cerarioides.fbx | Vegetation | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0367 | Poly Haven / Models / Trees | pine_sapling_medium | PolyHaven/Models/Trees/pine_sapling_medium/pine_sapling_medium.fbx | Vegetation | 地图边缘植被（写实，需减面） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0368 | Poly Haven / Models / Trees | pine_sapling_small | PolyHaven/Models/Trees/pine_sapling_small/pine_sapling_small.fbx | Vegetation | 地图边缘植被（写实，需减面） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0369 | Poly Haven / Models / Trees | pine_tree_01 | PolyHaven/Models/Trees/pine_tree_01/pine_tree_01.fbx | Vegetation | 地图边缘植被（写实，需减面） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0370 | Poly Haven / Models / Trees | quiver_tree_01 | PolyHaven/Models/Trees/quiver_tree_01/quiver_tree_01.fbx | Vegetation | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0371 | Poly Haven / Models / Trees | quiver_tree_02 | PolyHaven/Models/Trees/quiver_tree_02/quiver_tree_02.fbx | Vegetation | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0372 | Poly Haven / Models / Trees | searsia_burchellii | PolyHaven/Models/Trees/searsia_burchellii/searsia_burchellii.fbx | Vegetation | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0373 | Poly Haven / Models / Trees | searsia_lucida | PolyHaven/Models/Trees/searsia_lucida/searsia_lucida.fbx | Vegetation | 不适合（现代 / 写实 / 非本地风格） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0374 | Poly Haven / Models / Trees | tree_small_02 | PolyHaven/Models/Trees/tree_small_02/tree_small_02.fbx | Vegetation | 地图边缘植被（写实，需减面） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0375 | Poly Haven / Models / Trees | tree_stump_01 | PolyHaven/Models/Trees/tree_stump_01/tree_stump_01.fbx | Vegetation | 地图边缘植被（写实，需减面） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0376 | Poly Haven / Models / Trees | tree_stump_02 | PolyHaven/Models/Trees/tree_stump_02/tree_stump_02.fbx | Vegetation | 地图边缘植被（写实，需减面） | Partial | Good | NEEDS_METADATA | Blender | NEEDS_BLENDER |
| C-0377 | Poly Haven / Textures / Brick | blue_floor_tiles_01 | PolyHaven/Textures/Brick/blue_floor_tiles_01/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0378 | Poly Haven / Textures / Brick | brick_4 | PolyHaven/Textures/Brick/brick_4/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0379 | Poly Haven / Textures / Brick | brick_crosswalk | PolyHaven/Textures/Brick/brick_crosswalk/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0380 | Poly Haven / Textures / Brick | brick_floor | PolyHaven/Textures/Brick/brick_floor/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0381 | Poly Haven / Textures / Brick | brick_floor_003 | PolyHaven/Textures/Brick/brick_floor_003/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0382 | Poly Haven / Textures / Brick | brick_floor_04 | PolyHaven/Textures/Brick/brick_floor_04/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0383 | Poly Haven / Textures / Brick | brick_gravel | PolyHaven/Textures/Brick/brick_gravel/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0384 | Poly Haven / Textures / Brick | brick_moss_001 | PolyHaven/Textures/Brick/brick_moss_001/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0385 | Poly Haven / Textures / Brick | brick_pavement | PolyHaven/Textures/Brick/brick_pavement/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0386 | Poly Haven / Textures / Brick | brick_pavement_02 | PolyHaven/Textures/Brick/brick_pavement_02/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0387 | Poly Haven / Textures / Brick | brick_pavement_03 | PolyHaven/Textures/Brick/brick_pavement_03/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0388 | Poly Haven / Textures / Brick | brick_wall_001 | PolyHaven/Textures/Brick/brick_wall_001/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0389 | Poly Haven / Textures / Brick | brick_wall_003 | PolyHaven/Textures/Brick/brick_wall_003/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0390 | Poly Haven / Textures / Brick | brick_wall_005 | PolyHaven/Textures/Brick/brick_wall_005/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0391 | Poly Haven / Textures / Brick | brick_wall_006 | PolyHaven/Textures/Brick/brick_wall_006/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0392 | Poly Haven / Textures / Brick | brick_wall_02 | PolyHaven/Textures/Brick/brick_wall_02/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0393 | Poly Haven / Textures / Brick | brick_wall_04 | PolyHaven/Textures/Brick/brick_wall_04/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0394 | Poly Haven / Textures / Brick | brick_wall_07 | PolyHaven/Textures/Brick/brick_wall_07/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0395 | Poly Haven / Textures / Brick | brick_wall_08 | PolyHaven/Textures/Brick/brick_wall_08/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0396 | Poly Haven / Textures / Brick | brick_wall_09 | PolyHaven/Textures/Brick/brick_wall_09/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0397 | Poly Haven / Textures / Brick | brick_wall_10 | PolyHaven/Textures/Brick/brick_wall_10/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0398 | Poly Haven / Textures / Brick | brick_wall_11 | PolyHaven/Textures/Brick/brick_wall_11/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0399 | Poly Haven / Textures / Brick | brick_wall_12 | PolyHaven/Textures/Brick/brick_wall_12/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0400 | Poly Haven / Textures / Brick | brick_wall_13 | PolyHaven/Textures/Brick/brick_wall_13/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0401 | Poly Haven / Textures / Brick | broken_brick_wall | PolyHaven/Textures/Brick/broken_brick_wall/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0402 | Poly Haven / Textures / Brick | brown_brick_02 | PolyHaven/Textures/Brick/brown_brick_02/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0403 | Poly Haven / Textures / Brick | castle_brick_01 | PolyHaven/Textures/Brick/castle_brick_01/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0404 | Poly Haven / Textures / Brick | castle_brick_02_red | PolyHaven/Textures/Brick/castle_brick_02_red/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0405 | Poly Haven / Textures / Brick | castle_brick_02_white | PolyHaven/Textures/Brick/castle_brick_02_white/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0406 | Poly Haven / Textures / Brick | castle_brick_07 | PolyHaven/Textures/Brick/castle_brick_07/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0407 | Poly Haven / Textures / Brick | castle_brick_broken_06 | PolyHaven/Textures/Brick/castle_brick_broken_06/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0408 | Poly Haven / Textures / Brick | church_bricks_02 | PolyHaven/Textures/Brick/church_bricks_02/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0409 | Poly Haven / Textures / Brick | church_bricks_03 | PolyHaven/Textures/Brick/church_bricks_03/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0410 | Poly Haven / Textures / Brick | concrete_brick_wall_001 | PolyHaven/Textures/Brick/concrete_brick_wall_001/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0411 | Poly Haven / Textures / Brick | cracked_concrete_wall | PolyHaven/Textures/Brick/cracked_concrete_wall/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0412 | Poly Haven / Textures / Brick | damaged_plaster | PolyHaven/Textures/Brick/damaged_plaster/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0413 | Poly Haven / Textures / Brick | dark_brick_wall | PolyHaven/Textures/Brick/dark_brick_wall/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0414 | Poly Haven / Textures / Brick | double_brick_floor | PolyHaven/Textures/Brick/double_brick_floor/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0415 | Poly Haven / Textures / Brick | exterior_wall_cladding | PolyHaven/Textures/Brick/exterior_wall_cladding/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0416 | Poly Haven / Textures / Brick | exterior_wall_cladding_02 | PolyHaven/Textures/Brick/exterior_wall_cladding_02/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0417 | Poly Haven / Textures / Brick | factory_brick | PolyHaven/Textures/Brick/factory_brick/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0418 | Poly Haven / Textures / Brick | floor_bricks_02 | PolyHaven/Textures/Brick/floor_bricks_02/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0419 | Poly Haven / Textures / Brick | floor_klinkers_01 | PolyHaven/Textures/Brick/floor_klinkers_01/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0420 | Poly Haven / Textures / Brick | floor_klinkers_04 | PolyHaven/Textures/Brick/floor_klinkers_04/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0421 | Poly Haven / Textures / Brick | floor_pavement | PolyHaven/Textures/Brick/floor_pavement/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0422 | Poly Haven / Textures / Brick | herringbone_brick | PolyHaven/Textures/Brick/herringbone_brick/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0423 | Poly Haven / Textures / Brick | herringbone_brick_02 | PolyHaven/Textures/Brick/herringbone_brick_02/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0424 | Poly Haven / Textures / Brick | herringbone_brick_03 | PolyHaven/Textures/Brick/herringbone_brick_03/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0425 | Poly Haven / Textures / Brick | herringbone_pavement | PolyHaven/Textures/Brick/herringbone_pavement/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0426 | Poly Haven / Textures / Brick | herringbone_pavement_03 | PolyHaven/Textures/Brick/herringbone_pavement_03/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0427 | Poly Haven / Textures / Brick | large_red_bricks | PolyHaven/Textures/Brick/large_red_bricks/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0428 | Poly Haven / Textures / Brick | large_sandstone_blocks_01 | PolyHaven/Textures/Brick/large_sandstone_blocks_01/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0429 | Poly Haven / Textures / Brick | medieval_blocks_03 | PolyHaven/Textures/Brick/medieval_blocks_03/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0430 | Poly Haven / Textures / Brick | medieval_red_brick | PolyHaven/Textures/Brick/medieval_red_brick/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0431 | Poly Haven / Textures / Brick | mixed_brick_wall | PolyHaven/Textures/Brick/mixed_brick_wall/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0432 | Poly Haven / Textures / Brick | mossy_brick | PolyHaven/Textures/Brick/mossy_brick/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0433 | Poly Haven / Textures / Brick | mossy_brick_floor | PolyHaven/Textures/Brick/mossy_brick_floor/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0434 | Poly Haven / Textures / Brick | painted_brick | PolyHaven/Textures/Brick/painted_brick/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0435 | Poly Haven / Textures / Brick | painted_worn_brick | PolyHaven/Textures/Brick/painted_worn_brick/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0436 | Poly Haven / Textures / Brick | patterned_brick_floor_02 | PolyHaven/Textures/Brick/patterned_brick_floor_02/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0437 | Poly Haven / Textures / Brick | patterned_brick_wall | PolyHaven/Textures/Brick/patterned_brick_wall/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0438 | Poly Haven / Textures / Brick | patterned_brick_wall_02 | PolyHaven/Textures/Brick/patterned_brick_wall_02/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0439 | Poly Haven / Textures / Brick | patterned_brick_wall_03 | PolyHaven/Textures/Brick/patterned_brick_wall_03/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0440 | Poly Haven / Textures / Brick | patterned_cobblestone | PolyHaven/Textures/Brick/patterned_cobblestone/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0441 | Poly Haven / Textures / Brick | pavement_03 | PolyHaven/Textures/Brick/pavement_03/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0442 | Poly Haven / Textures / Brick | pavement_04 | PolyHaven/Textures/Brick/pavement_04/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0443 | Poly Haven / Textures / Brick | pavement_05 | PolyHaven/Textures/Brick/pavement_05/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0444 | Poly Haven / Textures / Brick | pavement_06 | PolyHaven/Textures/Brick/pavement_06/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0445 | Poly Haven / Textures / Brick | pebble_bricks | PolyHaven/Textures/Brick/pebble_bricks/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0446 | Poly Haven / Textures / Brick | plaster_brick_01 | PolyHaven/Textures/Brick/plaster_brick_01/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0447 | Poly Haven / Textures / Brick | plaster_brick_pattern | PolyHaven/Textures/Brick/plaster_brick_pattern/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0448 | Poly Haven / Textures / Brick | random_bricks_thick | PolyHaven/Textures/Brick/random_bricks_thick/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0449 | Poly Haven / Textures / Brick | recycled_brick_floor | PolyHaven/Textures/Brick/recycled_brick_floor/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0450 | Poly Haven / Textures / Brick | red_brick | PolyHaven/Textures/Brick/red_brick/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0451 | Poly Haven / Textures / Brick | red_brick_03 | PolyHaven/Textures/Brick/red_brick_03/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0452 | Poly Haven / Textures / Brick | red_brick_plaster_patch_02 | PolyHaven/Textures/Brick/red_brick_plaster_patch_02/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0453 | Poly Haven / Textures / Brick | red_bricks_02 | PolyHaven/Textures/Brick/red_bricks_02/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0454 | Poly Haven / Textures / Brick | red_bricks_04 | PolyHaven/Textures/Brick/red_bricks_04/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0455 | Poly Haven / Textures / Brick | rough_block_wall | PolyHaven/Textures/Brick/rough_block_wall/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0456 | Poly Haven / Textures / Brick | rough_plaster_03 | PolyHaven/Textures/Brick/rough_plaster_03/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0457 | Poly Haven / Textures / Brick | rough_plaster_brick | PolyHaven/Textures/Brick/rough_plaster_brick/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0458 | Poly Haven / Textures / Brick | rough_plaster_brick_02 | PolyHaven/Textures/Brick/rough_plaster_brick_02/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0459 | Poly Haven / Textures / Brick | sandstone_blocks_04 | PolyHaven/Textures/Brick/sandstone_blocks_04/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0460 | Poly Haven / Textures / Brick | sandstone_blocks_05 | PolyHaven/Textures/Brick/sandstone_blocks_05/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0461 | Poly Haven / Textures / Brick | sandstone_brick_wall_01 | PolyHaven/Textures/Brick/sandstone_brick_wall_01/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0462 | Poly Haven / Textures / Brick | seaworn_sandstone_brick | PolyHaven/Textures/Brick/seaworn_sandstone_brick/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0463 | Poly Haven / Textures / Brick | seaworn_stone_tiles | PolyHaven/Textures/Brick/seaworn_stone_tiles/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0464 | Poly Haven / Textures / Brick | short_bricks_floor | PolyHaven/Textures/Brick/short_bricks_floor/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0465 | Poly Haven / Textures / Brick | slumped_mortar_brick | PolyHaven/Textures/Brick/slumped_mortar_brick/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0466 | Poly Haven / Textures / Brick | square_brick_floor | PolyHaven/Textures/Brick/square_brick_floor/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0467 | Poly Haven / Textures / Brick | square_brick_paving | PolyHaven/Textures/Brick/square_brick_paving/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0468 | Poly Haven / Textures / Brick | square_pavers | PolyHaven/Textures/Brick/square_pavers/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0469 | Poly Haven / Textures / Brick | stacked_brick_wall | PolyHaven/Textures/Brick/stacked_brick_wall/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0470 | Poly Haven / Textures / Brick | stenciled_brick_floor | PolyHaven/Textures/Brick/stenciled_brick_floor/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0471 | Poly Haven / Textures / Brick | stone_brick_wall_001 | PolyHaven/Textures/Brick/stone_brick_wall_001/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0472 | Poly Haven / Textures / Brick | t_brick_floor_002 | PolyHaven/Textures/Brick/t_brick_floor_002/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0473 | Poly Haven / Textures / Brick | t_concrete_wall_002 | PolyHaven/Textures/Brick/t_concrete_wall_002/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0474 | Poly Haven / Textures / Brick | wall_bricks_plaster | PolyHaven/Textures/Brick/wall_bricks_plaster/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0475 | Poly Haven / Textures / Brick | white_bricks | PolyHaven/Textures/Brick/white_bricks/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0476 | Poly Haven / Textures / Brick | white_sandstone_blocks_02 | PolyHaven/Textures/Brick/white_sandstone_blocks_02/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0477 | Poly Haven / Textures / Brick | white_sandstone_bricks | PolyHaven/Textures/Brick/white_sandstone_bricks/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0478 | Poly Haven / Textures / Brick | white_sandstone_bricks_03 | PolyHaven/Textures/Brick/white_sandstone_bricks_03/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0479 | Poly Haven / Textures / Brick | whitewashed_brick | PolyHaven/Textures/Brick/whitewashed_brick/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0480 | Poly Haven / Textures / Brick | worn_brick_floor | PolyHaven/Textures/Brick/worn_brick_floor/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0481 | Poly Haven / Textures / Brick | worn_brick_path | PolyHaven/Textures/Brick/worn_brick_path/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0482 | Poly Haven / Textures / Brick | worn_brick_wall | PolyHaven/Textures/Brick/worn_brick_wall/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0483 | Poly Haven / Textures / Brick | yellow_brick | PolyHaven/Textures/Brick/yellow_brick/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0484 | Poly Haven / Textures / Brick | yellow_bricks | PolyHaven/Textures/Brick/yellow_bricks/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0485 | Poly Haven / Textures / Cobblestone | brick_pavement | PolyHaven/Textures/Cobblestone/brick_pavement/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0486 | Poly Haven / Textures / Cobblestone | cobblestone_01 | PolyHaven/Textures/Cobblestone/cobblestone_01/ | Texture | 道路 / 地面材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0487 | Poly Haven / Textures / Cobblestone | cobblestone_02 | PolyHaven/Textures/Cobblestone/cobblestone_02/ | Texture | 道路 / 地面材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0488 | Poly Haven / Textures / Cobblestone | cobblestone_03 | PolyHaven/Textures/Cobblestone/cobblestone_03/ | Texture | 道路 / 地面材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0489 | Poly Haven / Textures / Cobblestone | cobblestone_04 | PolyHaven/Textures/Cobblestone/cobblestone_04/ | Texture | 道路 / 地面材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0490 | Poly Haven / Textures / Cobblestone | cobblestone_05 | PolyHaven/Textures/Cobblestone/cobblestone_05/ | Texture | 道路 / 地面材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0491 | Poly Haven / Textures / Cobblestone | cobblestone_color | PolyHaven/Textures/Cobblestone/cobblestone_color/ | Texture | 道路 / 地面材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0492 | Poly Haven / Textures / Cobblestone | cobblestone_floor_001 | PolyHaven/Textures/Cobblestone/cobblestone_floor_001/ | Texture | 道路 / 地面材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0493 | Poly Haven / Textures / Cobblestone | cobblestone_floor_01 | PolyHaven/Textures/Cobblestone/cobblestone_floor_01/ | Texture | 道路 / 地面材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0494 | Poly Haven / Textures / Cobblestone | cobblestone_floor_02 | PolyHaven/Textures/Cobblestone/cobblestone_floor_02/ | Texture | 道路 / 地面材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0495 | Poly Haven / Textures / Cobblestone | cobblestone_floor_03 | PolyHaven/Textures/Cobblestone/cobblestone_floor_03/ | Texture | 道路 / 地面材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0496 | Poly Haven / Textures / Cobblestone | cobblestone_floor_04 | PolyHaven/Textures/Cobblestone/cobblestone_floor_04/ | Texture | 道路 / 地面材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0497 | Poly Haven / Textures / Cobblestone | cobblestone_floor_05 | PolyHaven/Textures/Cobblestone/cobblestone_floor_05/ | Texture | 道路 / 地面材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0498 | Poly Haven / Textures / Cobblestone | cobblestone_floor_06 | PolyHaven/Textures/Cobblestone/cobblestone_floor_06/ | Texture | 道路 / 地面材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0499 | Poly Haven / Textures / Cobblestone | cobblestone_floor_07 | PolyHaven/Textures/Cobblestone/cobblestone_floor_07/ | Texture | 道路 / 地面材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0500 | Poly Haven / Textures / Cobblestone | cobblestone_floor_08 | PolyHaven/Textures/Cobblestone/cobblestone_floor_08/ | Texture | 道路 / 地面材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0501 | Poly Haven / Textures / Cobblestone | cobblestone_floor_09 | PolyHaven/Textures/Cobblestone/cobblestone_floor_09/ | Texture | 道路 / 地面材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0502 | Poly Haven / Textures / Cobblestone | cobblestone_floor_13 | PolyHaven/Textures/Cobblestone/cobblestone_floor_13/ | Texture | 道路 / 地面材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0503 | Poly Haven / Textures / Cobblestone | cobblestone_large_01 | PolyHaven/Textures/Cobblestone/cobblestone_large_01/ | Texture | 道路 / 地面材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0504 | Poly Haven / Textures / Cobblestone | cobblestone_pavement | PolyHaven/Textures/Cobblestone/cobblestone_pavement/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0505 | Poly Haven / Textures / Cobblestone | cobblestone_square | PolyHaven/Textures/Cobblestone/cobblestone_square/ | Texture | 道路 / 地面材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0506 | Poly Haven / Textures / Cobblestone | concrete_pavement_02 | PolyHaven/Textures/Cobblestone/concrete_pavement_02/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0507 | Poly Haven / Textures / Cobblestone | floor_pattern_01 | PolyHaven/Textures/Cobblestone/floor_pattern_01/ | Texture | 道路 / 地面材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0508 | Poly Haven / Textures / Cobblestone | floor_pattern_02 | PolyHaven/Textures/Cobblestone/floor_pattern_02/ | Texture | 道路 / 地面材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0509 | Poly Haven / Textures / Cobblestone | grass_concrete_pavement | PolyHaven/Textures/Cobblestone/grass_concrete_pavement/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0510 | Poly Haven / Textures / Cobblestone | grassy_cobblestone | PolyHaven/Textures/Cobblestone/grassy_cobblestone/ | Texture | 道路 / 地面材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0511 | Poly Haven / Textures / Cobblestone | mossy_cobblestone | PolyHaven/Textures/Cobblestone/mossy_cobblestone/ | Texture | 道路 / 地面材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0512 | Poly Haven / Textures / Cobblestone | multicolored_pebble_floor | PolyHaven/Textures/Cobblestone/multicolored_pebble_floor/ | Texture | 道路 / 地面材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0513 | Poly Haven / Textures / Cobblestone | patterned_cobblestone | PolyHaven/Textures/Cobblestone/patterned_cobblestone/ | Texture | 道路 / 地面材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0514 | Poly Haven / Textures / Cobblestone | patterned_cobblestone_02 | PolyHaven/Textures/Cobblestone/patterned_cobblestone_02/ | Texture | 道路 / 地面材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0515 | Poly Haven / Textures / Cobblestone | pavement_05 | PolyHaven/Textures/Cobblestone/pavement_05/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0516 | Poly Haven / Textures / Cobblestone | rock_embedded_concrete | PolyHaven/Textures/Cobblestone/rock_embedded_concrete/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0517 | Poly Haven / Textures / Cobblestone | rock_embedded_floor | PolyHaven/Textures/Cobblestone/rock_embedded_floor/ | Texture | 道路 / 地面材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0518 | Poly Haven / Textures / Cobblestone | slate_floor_02 | PolyHaven/Textures/Cobblestone/slate_floor_02/ | Texture | 道路 / 地面材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0519 | Poly Haven / Textures / Cobblestone | square_cobblestone | PolyHaven/Textures/Cobblestone/square_cobblestone/ | Texture | 道路 / 地面材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0520 | Poly Haven / Textures / Cobblestone | stone_embedded_concrete | PolyHaven/Textures/Cobblestone/stone_embedded_concrete/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0521 | Poly Haven / Textures / Cobblestone | stone_floor | PolyHaven/Textures/Cobblestone/stone_floor/ | Texture | 道路 / 地面材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0522 | Poly Haven / Textures / Cobblestone | stone_pathway_02 | PolyHaven/Textures/Cobblestone/stone_pathway_02/ | Texture | 道路 / 地面材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0523 | Poly Haven / Textures / Plaster-Concrete | anti_slip_concrete | PolyHaven/Textures/Plaster-Concrete/anti_slip_concrete/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0524 | Poly Haven / Textures / Plaster-Concrete | asphalt_floor | PolyHaven/Textures/Plaster-Concrete/asphalt_floor/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0525 | Poly Haven / Textures / Plaster-Concrete | beige_wall_001 | PolyHaven/Textures/Plaster-Concrete/beige_wall_001/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0526 | Poly Haven / Textures / Plaster-Concrete | beige_wall_002 | PolyHaven/Textures/Plaster-Concrete/beige_wall_002/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0527 | Poly Haven / Textures / Plaster-Concrete | blue_plaster_wall | PolyHaven/Textures/Plaster-Concrete/blue_plaster_wall/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0528 | Poly Haven / Textures / Plaster-Concrete | brick_wall_04 | PolyHaven/Textures/Plaster-Concrete/brick_wall_04/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0529 | Poly Haven / Textures / Plaster-Concrete | brushed_concrete | PolyHaven/Textures/Plaster-Concrete/brushed_concrete/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0530 | Poly Haven / Textures / Plaster-Concrete | brushed_concrete_03 | PolyHaven/Textures/Plaster-Concrete/brushed_concrete_03/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0531 | Poly Haven / Textures / Plaster-Concrete | brushed_concrete_04 | PolyHaven/Textures/Plaster-Concrete/brushed_concrete_04/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0532 | Poly Haven / Textures / Plaster-Concrete | brushed_concrete_2 | PolyHaven/Textures/Plaster-Concrete/brushed_concrete_2/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0533 | Poly Haven / Textures / Plaster-Concrete | chipped_concrete | PolyHaven/Textures/Plaster-Concrete/chipped_concrete/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0534 | Poly Haven / Textures / Plaster-Concrete | clay_floor_001 | PolyHaven/Textures/Plaster-Concrete/clay_floor_001/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0535 | Poly Haven / Textures / Plaster-Concrete | clay_plaster | PolyHaven/Textures/Plaster-Concrete/clay_plaster/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0536 | Poly Haven / Textures / Plaster-Concrete | climbing_wall_02 | PolyHaven/Textures/Plaster-Concrete/climbing_wall_02/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0537 | Poly Haven / Textures / Plaster-Concrete | cobblestone_04 | PolyHaven/Textures/Plaster-Concrete/cobblestone_04/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0538 | Poly Haven / Textures / Plaster-Concrete | concrete | PolyHaven/Textures/Plaster-Concrete/concrete/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0539 | Poly Haven / Textures / Plaster-Concrete | concrete_block_wall | PolyHaven/Textures/Plaster-Concrete/concrete_block_wall/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0540 | Poly Haven / Textures / Plaster-Concrete | concrete_block_wall_02 | PolyHaven/Textures/Plaster-Concrete/concrete_block_wall_02/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0541 | Poly Haven / Textures / Plaster-Concrete | concrete_block_wall_03 | PolyHaven/Textures/Plaster-Concrete/concrete_block_wall_03/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0542 | Poly Haven / Textures / Plaster-Concrete | concrete_debris | PolyHaven/Textures/Plaster-Concrete/concrete_debris/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0543 | Poly Haven / Textures / Plaster-Concrete | concrete_floor | PolyHaven/Textures/Plaster-Concrete/concrete_floor/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0544 | Poly Haven / Textures / Plaster-Concrete | concrete_floor_01 | PolyHaven/Textures/Plaster-Concrete/concrete_floor_01/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0545 | Poly Haven / Textures / Plaster-Concrete | concrete_floor_02 | PolyHaven/Textures/Plaster-Concrete/concrete_floor_02/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0546 | Poly Haven / Textures / Plaster-Concrete | concrete_floor_damaged_01 | PolyHaven/Textures/Plaster-Concrete/concrete_floor_damaged_01/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0547 | Poly Haven / Textures / Plaster-Concrete | concrete_floor_painted | PolyHaven/Textures/Plaster-Concrete/concrete_floor_painted/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0548 | Poly Haven / Textures / Plaster-Concrete | concrete_floor_worn_001 | PolyHaven/Textures/Plaster-Concrete/concrete_floor_worn_001/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0549 | Poly Haven / Textures / Plaster-Concrete | concrete_floor_worn_02 | PolyHaven/Textures/Plaster-Concrete/concrete_floor_worn_02/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0550 | Poly Haven / Textures / Plaster-Concrete | concrete_layers | PolyHaven/Textures/Plaster-Concrete/concrete_layers/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0551 | Poly Haven / Textures / Plaster-Concrete | concrete_layers_02 | PolyHaven/Textures/Plaster-Concrete/concrete_layers_02/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0552 | Poly Haven / Textures / Plaster-Concrete | concrete_moss | PolyHaven/Textures/Plaster-Concrete/concrete_moss/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0553 | Poly Haven / Textures / Plaster-Concrete | concrete_panels | PolyHaven/Textures/Plaster-Concrete/concrete_panels/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0554 | Poly Haven / Textures / Plaster-Concrete | concrete_pavement | PolyHaven/Textures/Plaster-Concrete/concrete_pavement/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0555 | Poly Haven / Textures / Plaster-Concrete | concrete_pavement_03 | PolyHaven/Textures/Plaster-Concrete/concrete_pavement_03/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0556 | Poly Haven / Textures / Plaster-Concrete | concrete_pavers_03 | PolyHaven/Textures/Plaster-Concrete/concrete_pavers_03/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0557 | Poly Haven / Textures / Plaster-Concrete | concrete_rock_path | PolyHaven/Textures/Plaster-Concrete/concrete_rock_path/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0558 | Poly Haven / Textures / Plaster-Concrete | concrete_slab_wall | PolyHaven/Textures/Plaster-Concrete/concrete_slab_wall/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0559 | Poly Haven / Textures / Plaster-Concrete | concrete_slab_wall_02 | PolyHaven/Textures/Plaster-Concrete/concrete_slab_wall_02/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0560 | Poly Haven / Textures / Plaster-Concrete | concrete_tile_facade | PolyHaven/Textures/Plaster-Concrete/concrete_tile_facade/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0561 | Poly Haven / Textures / Plaster-Concrete | concrete_tiles | PolyHaven/Textures/Plaster-Concrete/concrete_tiles/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0562 | Poly Haven / Textures / Plaster-Concrete | concrete_tiles_02 | PolyHaven/Textures/Plaster-Concrete/concrete_tiles_02/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0563 | Poly Haven / Textures / Plaster-Concrete | concrete_wall_001 | PolyHaven/Textures/Plaster-Concrete/concrete_wall_001/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0564 | Poly Haven / Textures / Plaster-Concrete | concrete_wall_003 | PolyHaven/Textures/Plaster-Concrete/concrete_wall_003/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0565 | Poly Haven / Textures / Plaster-Concrete | concrete_wall_004 | PolyHaven/Textures/Plaster-Concrete/concrete_wall_004/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0566 | Poly Haven / Textures / Plaster-Concrete | concrete_wall_005 | PolyHaven/Textures/Plaster-Concrete/concrete_wall_005/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0567 | Poly Haven / Textures / Plaster-Concrete | concrete_wall_006 | PolyHaven/Textures/Plaster-Concrete/concrete_wall_006/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0568 | Poly Haven / Textures / Plaster-Concrete | concrete_wall_007 | PolyHaven/Textures/Plaster-Concrete/concrete_wall_007/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0569 | Poly Haven / Textures / Plaster-Concrete | concrete_wall_008 | PolyHaven/Textures/Plaster-Concrete/concrete_wall_008/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0570 | Poly Haven / Textures / Plaster-Concrete | concrete_wall_009 | PolyHaven/Textures/Plaster-Concrete/concrete_wall_009/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0571 | Poly Haven / Textures / Plaster-Concrete | coral_fort_wall_01 | PolyHaven/Textures/Plaster-Concrete/coral_fort_wall_01/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0572 | Poly Haven / Textures / Plaster-Concrete | coral_fort_wall_02 | PolyHaven/Textures/Plaster-Concrete/coral_fort_wall_02/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0573 | Poly Haven / Textures / Plaster-Concrete | cracked_concrete | PolyHaven/Textures/Plaster-Concrete/cracked_concrete/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0574 | Poly Haven / Textures / Plaster-Concrete | cracked_concrete_02 | PolyHaven/Textures/Plaster-Concrete/cracked_concrete_02/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0575 | Poly Haven / Textures / Plaster-Concrete | cracked_concrete_wall | PolyHaven/Textures/Plaster-Concrete/cracked_concrete_wall/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0576 | Poly Haven / Textures / Plaster-Concrete | damaged_concrete_floor | PolyHaven/Textures/Plaster-Concrete/damaged_concrete_floor/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0577 | Poly Haven / Textures / Plaster-Concrete | damaged_concrete_floor_02 | PolyHaven/Textures/Plaster-Concrete/damaged_concrete_floor_02/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0578 | Poly Haven / Textures / Plaster-Concrete | damaged_concrete_floor_03 | PolyHaven/Textures/Plaster-Concrete/damaged_concrete_floor_03/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0579 | Poly Haven / Textures / Plaster-Concrete | damaged_plaster | PolyHaven/Textures/Plaster-Concrete/damaged_plaster/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0580 | Poly Haven / Textures / Plaster-Concrete | diamond_concrete_pavers | PolyHaven/Textures/Plaster-Concrete/diamond_concrete_pavers/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0581 | Poly Haven / Textures / Plaster-Concrete | dirty_concrete | PolyHaven/Textures/Plaster-Concrete/dirty_concrete/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0582 | Poly Haven / Textures / Plaster-Concrete | double_brick_floor | PolyHaven/Textures/Plaster-Concrete/double_brick_floor/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0583 | Poly Haven / Textures / Plaster-Concrete | embedded_plank_flooring | PolyHaven/Textures/Plaster-Concrete/embedded_plank_flooring/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0584 | Poly Haven / Textures / Plaster-Concrete | embedded_rock_floor | PolyHaven/Textures/Plaster-Concrete/embedded_rock_floor/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0585 | Poly Haven / Textures / Plaster-Concrete | exterior_wall_cladding_03 | PolyHaven/Textures/Plaster-Concrete/exterior_wall_cladding_03/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0586 | Poly Haven / Textures / Plaster-Concrete | garage_floor | PolyHaven/Textures/Plaster-Concrete/garage_floor/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0587 | Poly Haven / Textures / Plaster-Concrete | granular_concrete | PolyHaven/Textures/Plaster-Concrete/granular_concrete/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0588 | Poly Haven / Textures / Plaster-Concrete | gravel_concrete | PolyHaven/Textures/Plaster-Concrete/gravel_concrete/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0589 | Poly Haven / Textures / Plaster-Concrete | gravel_concrete_02 | PolyHaven/Textures/Plaster-Concrete/gravel_concrete_02/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0590 | Poly Haven / Textures / Plaster-Concrete | gravel_concrete_03 | PolyHaven/Textures/Plaster-Concrete/gravel_concrete_03/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0591 | Poly Haven / Textures / Plaster-Concrete | gravel_concrete_04 | PolyHaven/Textures/Plaster-Concrete/gravel_concrete_04/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0592 | Poly Haven / Textures / Plaster-Concrete | gravel_embedded_concrete | PolyHaven/Textures/Plaster-Concrete/gravel_embedded_concrete/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0593 | Poly Haven / Textures / Plaster-Concrete | gravel_embedded_concrete_02 | PolyHaven/Textures/Plaster-Concrete/gravel_embedded_concrete_02/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0594 | Poly Haven / Textures / Plaster-Concrete | grey_plaster | PolyHaven/Textures/Plaster-Concrete/grey_plaster/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0595 | Poly Haven / Textures / Plaster-Concrete | grey_plaster_02 | PolyHaven/Textures/Plaster-Concrete/grey_plaster_02/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0596 | Poly Haven / Textures / Plaster-Concrete | grey_plaster_03 | PolyHaven/Textures/Plaster-Concrete/grey_plaster_03/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0597 | Poly Haven / Textures / Plaster-Concrete | grooved_concrete_driveway | PolyHaven/Textures/Plaster-Concrete/grooved_concrete_driveway/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0598 | Poly Haven / Textures / Plaster-Concrete | hacked_concrete | PolyHaven/Textures/Plaster-Concrete/hacked_concrete/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0599 | Poly Haven / Textures / Plaster-Concrete | hangar_concrete_floor | PolyHaven/Textures/Plaster-Concrete/hangar_concrete_floor/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0600 | Poly Haven / Textures / Plaster-Concrete | herringbone_concrete_tile | PolyHaven/Textures/Plaster-Concrete/herringbone_concrete_tile/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0601 | Poly Haven / Textures / Plaster-Concrete | herringbone_concrete_tile_02 | PolyHaven/Textures/Plaster-Concrete/herringbone_concrete_tile_02/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0602 | Poly Haven / Textures / Plaster-Concrete | herringbone_concrete_tile_03 | PolyHaven/Textures/Plaster-Concrete/herringbone_concrete_tile_03/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0603 | Poly Haven / Textures / Plaster-Concrete | hexagonal_concrete_paving | PolyHaven/Textures/Plaster-Concrete/hexagonal_concrete_paving/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0604 | Poly Haven / Textures / Plaster-Concrete | interlocking_concrete_pavers | PolyHaven/Textures/Plaster-Concrete/interlocking_concrete_pavers/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0605 | Poly Haven / Textures / Plaster-Concrete | medieval_wall_01 | PolyHaven/Textures/Plaster-Concrete/medieval_wall_01/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0606 | Poly Haven / Textures / Plaster-Concrete | old_mosaic_floor | PolyHaven/Textures/Plaster-Concrete/old_mosaic_floor/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0607 | Poly Haven / Textures / Plaster-Concrete | painted_concrete | PolyHaven/Textures/Plaster-Concrete/painted_concrete/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0608 | Poly Haven / Textures / Plaster-Concrete | painted_concrete_02 | PolyHaven/Textures/Plaster-Concrete/painted_concrete_02/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0609 | Poly Haven / Textures / Plaster-Concrete | painted_plaster_wall | PolyHaven/Textures/Plaster-Concrete/painted_plaster_wall/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0610 | Poly Haven / Textures / Plaster-Concrete | patterned_brick_wall_02 | PolyHaven/Textures/Plaster-Concrete/patterned_brick_wall_02/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0611 | Poly Haven / Textures / Plaster-Concrete | patterned_clay_plaster | PolyHaven/Textures/Plaster-Concrete/patterned_clay_plaster/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0612 | Poly Haven / Textures / Plaster-Concrete | patterned_concrete_pavers | PolyHaven/Textures/Plaster-Concrete/patterned_concrete_pavers/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0613 | Poly Haven / Textures / Plaster-Concrete | patterned_concrete_wall | PolyHaven/Textures/Plaster-Concrete/patterned_concrete_wall/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0614 | Poly Haven / Textures / Plaster-Concrete | pavement_02 | PolyHaven/Textures/Plaster-Concrete/pavement_02/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0615 | Poly Haven / Textures / Plaster-Concrete | pebble_embedded_pavement | PolyHaven/Textures/Plaster-Concrete/pebble_embedded_pavement/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0616 | Poly Haven / Textures / Plaster-Concrete | plaster_brick_01 | PolyHaven/Textures/Plaster-Concrete/plaster_brick_01/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0617 | Poly Haven / Textures / Plaster-Concrete | plaster_brick_pattern | PolyHaven/Textures/Plaster-Concrete/plaster_brick_pattern/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0618 | Poly Haven / Textures / Plaster-Concrete | plaster_grey_04 | PolyHaven/Textures/Plaster-Concrete/plaster_grey_04/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0619 | Poly Haven / Textures / Plaster-Concrete | plaster_stone_wall_01 | PolyHaven/Textures/Plaster-Concrete/plaster_stone_wall_01/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0620 | Poly Haven / Textures / Plaster-Concrete | plaster_stone_wall_02 | PolyHaven/Textures/Plaster-Concrete/plaster_stone_wall_02/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0621 | Poly Haven / Textures / Plaster-Concrete | plastered_stone_wall | PolyHaven/Textures/Plaster-Concrete/plastered_stone_wall/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0622 | Poly Haven / Textures / Plaster-Concrete | plastered_wall_02 | PolyHaven/Textures/Plaster-Concrete/plastered_wall_02/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0623 | Poly Haven / Textures / Plaster-Concrete | plastered_wall_03 | PolyHaven/Textures/Plaster-Concrete/plastered_wall_03/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0624 | Poly Haven / Textures / Plaster-Concrete | plastered_wall_04 | PolyHaven/Textures/Plaster-Concrete/plastered_wall_04/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0625 | Poly Haven / Textures / Plaster-Concrete | plastered_wall_05 | PolyHaven/Textures/Plaster-Concrete/plastered_wall_05/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0626 | Poly Haven / Textures / Plaster-Concrete | precast_concrete_wall | PolyHaven/Textures/Plaster-Concrete/precast_concrete_wall/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0627 | Poly Haven / Textures / Plaster-Concrete | preconcrete_wall_001 | PolyHaven/Textures/Plaster-Concrete/preconcrete_wall_001/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0628 | Poly Haven / Textures / Plaster-Concrete | preconcrete_wall_001_long | PolyHaven/Textures/Plaster-Concrete/preconcrete_wall_001_long/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0629 | Poly Haven / Textures / Plaster-Concrete | rebar_reinforced_concrete | PolyHaven/Textures/Plaster-Concrete/rebar_reinforced_concrete/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0630 | Poly Haven / Textures / Plaster-Concrete | red_plaster_weathered | PolyHaven/Textures/Plaster-Concrete/red_plaster_weathered/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0631 | Poly Haven / Textures / Plaster-Concrete | ribbed_block_wall | PolyHaven/Textures/Plaster-Concrete/ribbed_block_wall/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0632 | Poly Haven / Textures / Plaster-Concrete | ribbed_concrete_wall | PolyHaven/Textures/Plaster-Concrete/ribbed_concrete_wall/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0633 | Poly Haven / Textures / Plaster-Concrete | rock_embedded_concrete_wall | PolyHaven/Textures/Plaster-Concrete/rock_embedded_concrete_wall/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0634 | Poly Haven / Textures / Plaster-Concrete | rock_wall_17 | PolyHaven/Textures/Plaster-Concrete/rock_wall_17/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0635 | Poly Haven / Textures / Plaster-Concrete | rough_concrete | PolyHaven/Textures/Plaster-Concrete/rough_concrete/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0636 | Poly Haven / Textures / Plaster-Concrete | rough_plaster_03 | PolyHaven/Textures/Plaster-Concrete/rough_plaster_03/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0637 | Poly Haven / Textures / Plaster-Concrete | rough_plaster_brick | PolyHaven/Textures/Plaster-Concrete/rough_plaster_brick/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0638 | Poly Haven / Textures / Plaster-Concrete | rough_plaster_brick_02 | PolyHaven/Textures/Plaster-Concrete/rough_plaster_brick_02/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0639 | Poly Haven / Textures / Plaster-Concrete | rough_plaster_brick_04 | PolyHaven/Textures/Plaster-Concrete/rough_plaster_brick_04/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0640 | Poly Haven / Textures / Plaster-Concrete | rough_plaster_broken | PolyHaven/Textures/Plaster-Concrete/rough_plaster_broken/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0641 | Poly Haven / Textures / Plaster-Concrete | rough_plasterbrick_05 | PolyHaven/Textures/Plaster-Concrete/rough_plasterbrick_05/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0642 | Poly Haven / Textures / Plaster-Concrete | scuffed_cement | PolyHaven/Textures/Plaster-Concrete/scuffed_cement/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0643 | Poly Haven / Textures / Plaster-Concrete | slumped_mortar_brick | PolyHaven/Textures/Plaster-Concrete/slumped_mortar_brick/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0644 | Poly Haven / Textures / Plaster-Concrete | smooth_concrete_floor | PolyHaven/Textures/Plaster-Concrete/smooth_concrete_floor/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0645 | Poly Haven / Textures / Plaster-Concrete | square_concrete_pavers | PolyHaven/Textures/Plaster-Concrete/square_concrete_pavers/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0646 | Poly Haven / Textures / Plaster-Concrete | stone_wall_03 | PolyHaven/Textures/Plaster-Concrete/stone_wall_03/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0647 | Poly Haven / Textures / Plaster-Concrete | wall_bricks_plaster | PolyHaven/Textures/Plaster-Concrete/wall_bricks_plaster/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0648 | Poly Haven / Textures / Plaster-Concrete | white_plaster_02 | PolyHaven/Textures/Plaster-Concrete/white_plaster_02/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0649 | Poly Haven / Textures / Plaster-Concrete | white_plaster_rough_01 | PolyHaven/Textures/Plaster-Concrete/white_plaster_rough_01/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0650 | Poly Haven / Textures / Plaster-Concrete | white_plaster_rough_02 | PolyHaven/Textures/Plaster-Concrete/white_plaster_rough_02/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0651 | Poly Haven / Textures / Plaster-Concrete | white_rough_plaster | PolyHaven/Textures/Plaster-Concrete/white_rough_plaster/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0652 | Poly Haven / Textures / Plaster-Concrete | white_stucco_02 | PolyHaven/Textures/Plaster-Concrete/white_stucco_02/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0653 | Poly Haven / Textures / Plaster-Concrete | wood_inlaid_concrete_wall | PolyHaven/Textures/Plaster-Concrete/wood_inlaid_concrete_wall/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0654 | Poly Haven / Textures / Plaster-Concrete | wood_textured_concrete | PolyHaven/Textures/Plaster-Concrete/wood_textured_concrete/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0655 | Poly Haven / Textures / Plaster-Concrete | worn_concrete_floor | PolyHaven/Textures/Plaster-Concrete/worn_concrete_floor/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0656 | Poly Haven / Textures / Plaster-Concrete | worn_cracked_plaster | PolyHaven/Textures/Plaster-Concrete/worn_cracked_plaster/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0657 | Poly Haven / Textures / Plaster-Concrete | worn_mossy_plasterwall | PolyHaven/Textures/Plaster-Concrete/worn_mossy_plasterwall/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0658 | Poly Haven / Textures / Plaster-Concrete | worn_plaster_wall | PolyHaven/Textures/Plaster-Concrete/worn_plaster_wall/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0659 | Poly Haven / Textures / Plaster-Concrete | yellow_plaster | PolyHaven/Textures/Plaster-Concrete/yellow_plaster/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0660 | Poly Haven / Textures / Plaster-Concrete | yellow_plaster_02 | PolyHaven/Textures/Plaster-Concrete/yellow_plaster_02/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0661 | Poly Haven / Textures / Rock | aerial_grass_rock | PolyHaven/Textures/Rock/aerial_grass_rock/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0662 | Poly Haven / Textures / Rock | aerial_rocks_01 | PolyHaven/Textures/Rock/aerial_rocks_01/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0663 | Poly Haven / Textures / Rock | aerial_rocks_02 | PolyHaven/Textures/Rock/aerial_rocks_02/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0664 | Poly Haven / Textures / Rock | aerial_rocks_04 | PolyHaven/Textures/Rock/aerial_rocks_04/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0665 | Poly Haven / Textures / Rock | broken_wall | PolyHaven/Textures/Rock/broken_wall/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0666 | Poly Haven / Textures / Rock | castle_wall_slates | PolyHaven/Textures/Rock/castle_wall_slates/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0667 | Poly Haven / Textures / Rock | castle_wall_varriation | PolyHaven/Textures/Rock/castle_wall_varriation/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0668 | Poly Haven / Textures / Rock | clean_pebbles | PolyHaven/Textures/Rock/clean_pebbles/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0669 | Poly Haven / Textures / Rock | cliff_side | PolyHaven/Textures/Rock/cliff_side/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0670 | Poly Haven / Textures / Rock | coast_sand_03 | PolyHaven/Textures/Rock/coast_sand_03/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0671 | Poly Haven / Textures / Rock | coast_sand_05 | PolyHaven/Textures/Rock/coast_sand_05/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0672 | Poly Haven / Textures / Rock | coast_sand_rocks_02 | PolyHaven/Textures/Rock/coast_sand_rocks_02/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0673 | Poly Haven / Textures / Rock | concrete_rock_path | PolyHaven/Textures/Rock/concrete_rock_path/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0674 | Poly Haven / Textures / Rock | coral_fort_wall_01 | PolyHaven/Textures/Rock/coral_fort_wall_01/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0675 | Poly Haven / Textures / Rock | coral_fort_wall_03 | PolyHaven/Textures/Rock/coral_fort_wall_03/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0676 | Poly Haven / Textures / Rock | coral_gravel | PolyHaven/Textures/Rock/coral_gravel/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0677 | Poly Haven / Textures / Rock | coral_ground_02 | PolyHaven/Textures/Rock/coral_ground_02/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0678 | Poly Haven / Textures / Rock | dark_rock | PolyHaven/Textures/Rock/dark_rock/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0679 | Poly Haven / Textures / Rock | dark_rock_02 | PolyHaven/Textures/Rock/dark_rock_02/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0680 | Poly Haven / Textures / Rock | defense_wall | PolyHaven/Textures/Rock/defense_wall/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0681 | Poly Haven / Textures / Rock | defense_wall_02 | PolyHaven/Textures/Rock/defense_wall_02/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0682 | Poly Haven / Textures / Rock | dry_river_pebbles | PolyHaven/Textures/Rock/dry_river_pebbles/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0683 | Poly Haven / Textures / Rock | dry_riverbed_rock | PolyHaven/Textures/Rock/dry_riverbed_rock/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0684 | Poly Haven / Textures / Rock | embedded_rock_floor | PolyHaven/Textures/Rock/embedded_rock_floor/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0685 | Poly Haven / Textures / Rock | forest_ground_04 | PolyHaven/Textures/Rock/forest_ground_04/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0686 | Poly Haven / Textures / Rock | ganges_river_pebbles | PolyHaven/Textures/Rock/ganges_river_pebbles/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0687 | Poly Haven / Textures / Rock | gravel_road | PolyHaven/Textures/Rock/gravel_road/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0688 | Poly Haven / Textures / Rock | gray_rocks | PolyHaven/Textures/Rock/gray_rocks/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0689 | Poly Haven / Textures / Rock | japanese_stone_wall | PolyHaven/Textures/Rock/japanese_stone_wall/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0690 | Poly Haven / Textures / Rock | leaf_scattered_gravel | PolyHaven/Textures/Rock/leaf_scattered_gravel/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0691 | Poly Haven / Textures / Rock | lichen_rock | PolyHaven/Textures/Rock/lichen_rock/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0692 | Poly Haven / Textures / Rock | marble_cliff_01 | PolyHaven/Textures/Rock/marble_cliff_01/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0693 | Poly Haven / Textures / Rock | marble_cliff_02 | PolyHaven/Textures/Rock/marble_cliff_02/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0694 | Poly Haven / Textures / Rock | marble_cliff_03 | PolyHaven/Textures/Rock/marble_cliff_03/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0695 | Poly Haven / Textures / Rock | marble_cliff_04 | PolyHaven/Textures/Rock/marble_cliff_04/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0696 | Poly Haven / Textures / Rock | marble_cliff_05 | PolyHaven/Textures/Rock/marble_cliff_05/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0697 | Poly Haven / Textures / Rock | marble_cliff_06 | PolyHaven/Textures/Rock/marble_cliff_06/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0698 | Poly Haven / Textures / Rock | marble_rock_01 | PolyHaven/Textures/Rock/marble_rock_01/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0699 | Poly Haven / Textures / Rock | marble_rock_02 | PolyHaven/Textures/Rock/marble_rock_02/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0700 | Poly Haven / Textures / Rock | marble_rock_03 | PolyHaven/Textures/Rock/marble_rock_03/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0701 | Poly Haven / Textures / Rock | medieval_blocks_02 | PolyHaven/Textures/Rock/medieval_blocks_02/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0702 | Poly Haven / Textures / Rock | medieval_blocks_05 | PolyHaven/Textures/Rock/medieval_blocks_05/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0703 | Poly Haven / Textures / Rock | medieval_blocks_06 | PolyHaven/Textures/Rock/medieval_blocks_06/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0704 | Poly Haven / Textures / Rock | medieval_wall_02 | PolyHaven/Textures/Rock/medieval_wall_02/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0705 | Poly Haven / Textures / Rock | mixed_rock_tiles | PolyHaven/Textures/Rock/mixed_rock_tiles/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0706 | Poly Haven / Textures / Rock | monastery_stone_floor | PolyHaven/Textures/Rock/monastery_stone_floor/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0707 | Poly Haven / Textures / Rock | mossy_rock | PolyHaven/Textures/Rock/mossy_rock/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0708 | Poly Haven / Textures / Rock | mossy_stone_wall | PolyHaven/Textures/Rock/mossy_stone_wall/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0709 | Poly Haven / Textures / Rock | old_stone_wall_02 | PolyHaven/Textures/Rock/old_stone_wall_02/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0710 | Poly Haven / Textures / Rock | plastered_stone_wall | PolyHaven/Textures/Rock/plastered_stone_wall/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0711 | Poly Haven / Textures / Rock | quarry_wall | PolyHaven/Textures/Rock/quarry_wall/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0712 | Poly Haven / Textures / Rock | quarry_wall_02 | PolyHaven/Textures/Rock/quarry_wall_02/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0713 | Poly Haven / Textures / Rock | rabdentse_ruins_wall | PolyHaven/Textures/Rock/rabdentse_ruins_wall/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0714 | Poly Haven / Textures / Rock | red_laterite_soil_stones | PolyHaven/Textures/Rock/red_laterite_soil_stones/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0715 | Poly Haven / Textures / Rock | red_sandstone_pavement | PolyHaven/Textures/Rock/red_sandstone_pavement/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0716 | Poly Haven / Textures / Rock | river_small_rocks | PolyHaven/Textures/Rock/river_small_rocks/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0717 | Poly Haven / Textures / Rock | rock_01 | PolyHaven/Textures/Rock/rock_01/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0718 | Poly Haven / Textures / Rock | rock_04 | PolyHaven/Textures/Rock/rock_04/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0719 | Poly Haven / Textures / Rock | rock_05 | PolyHaven/Textures/Rock/rock_05/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0720 | Poly Haven / Textures / Rock | rock_06 | PolyHaven/Textures/Rock/rock_06/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0721 | Poly Haven / Textures / Rock | rock_08 | PolyHaven/Textures/Rock/rock_08/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0722 | Poly Haven / Textures / Rock | rock_2 | PolyHaven/Textures/Rock/rock_2/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0723 | Poly Haven / Textures / Rock | rock_3 | PolyHaven/Textures/Rock/rock_3/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0724 | Poly Haven / Textures / Rock | rock_boulder_cracked | PolyHaven/Textures/Rock/rock_boulder_cracked/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0725 | Poly Haven / Textures / Rock | rock_boulder_dry | PolyHaven/Textures/Rock/rock_boulder_dry/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0726 | Poly Haven / Textures / Rock | rock_embedded_concrete_wall | PolyHaven/Textures/Rock/rock_embedded_concrete_wall/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0727 | Poly Haven / Textures / Rock | rock_embedded_floor | PolyHaven/Textures/Rock/rock_embedded_floor/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0728 | Poly Haven / Textures / Rock | rock_embedded_tiles | PolyHaven/Textures/Rock/rock_embedded_tiles/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0729 | Poly Haven / Textures / Rock | rock_face | PolyHaven/Textures/Rock/rock_face/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0730 | Poly Haven / Textures / Rock | rock_face_03 | PolyHaven/Textures/Rock/rock_face_03/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0731 | Poly Haven / Textures / Rock | rock_face_04 | PolyHaven/Textures/Rock/rock_face_04/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0732 | Poly Haven / Textures / Rock | rock_ground | PolyHaven/Textures/Rock/rock_ground/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0733 | Poly Haven / Textures / Rock | rock_ground_02 | PolyHaven/Textures/Rock/rock_ground_02/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0734 | Poly Haven / Textures / Rock | rock_pitted_mossy | PolyHaven/Textures/Rock/rock_pitted_mossy/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0735 | Poly Haven / Textures / Rock | rock_surface | PolyHaven/Textures/Rock/rock_surface/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0736 | Poly Haven / Textures / Rock | rock_tile_floor | PolyHaven/Textures/Rock/rock_tile_floor/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0737 | Poly Haven / Textures / Rock | rock_tile_floor_02 | PolyHaven/Textures/Rock/rock_tile_floor_02/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0738 | Poly Haven / Textures / Rock | rock_wall | PolyHaven/Textures/Rock/rock_wall/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0739 | Poly Haven / Textures / Rock | rock_wall_02 | PolyHaven/Textures/Rock/rock_wall_02/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0740 | Poly Haven / Textures / Rock | rock_wall_03 | PolyHaven/Textures/Rock/rock_wall_03/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0741 | Poly Haven / Textures / Rock | rock_wall_04 | PolyHaven/Textures/Rock/rock_wall_04/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0742 | Poly Haven / Textures / Rock | rock_wall_05 | PolyHaven/Textures/Rock/rock_wall_05/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0743 | Poly Haven / Textures / Rock | rock_wall_06 | PolyHaven/Textures/Rock/rock_wall_06/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0744 | Poly Haven / Textures / Rock | rock_wall_07 | PolyHaven/Textures/Rock/rock_wall_07/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0745 | Poly Haven / Textures / Rock | rock_wall_08 | PolyHaven/Textures/Rock/rock_wall_08/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0746 | Poly Haven / Textures / Rock | rock_wall_09 | PolyHaven/Textures/Rock/rock_wall_09/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0747 | Poly Haven / Textures / Rock | rock_wall_10 | PolyHaven/Textures/Rock/rock_wall_10/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0748 | Poly Haven / Textures / Rock | rock_wall_11 | PolyHaven/Textures/Rock/rock_wall_11/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0749 | Poly Haven / Textures / Rock | rock_wall_12 | PolyHaven/Textures/Rock/rock_wall_12/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0750 | Poly Haven / Textures / Rock | rock_wall_13 | PolyHaven/Textures/Rock/rock_wall_13/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0751 | Poly Haven / Textures / Rock | rock_wall_14 | PolyHaven/Textures/Rock/rock_wall_14/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0752 | Poly Haven / Textures / Rock | rock_wall_15 | PolyHaven/Textures/Rock/rock_wall_15/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0753 | Poly Haven / Textures / Rock | rock_wall_16 | PolyHaven/Textures/Rock/rock_wall_16/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0754 | Poly Haven / Textures / Rock | rock_wall_17 | PolyHaven/Textures/Rock/rock_wall_17/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0755 | Poly Haven / Textures / Rock | rocks_ground_01 | PolyHaven/Textures/Rock/rocks_ground_01/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0756 | Poly Haven / Textures / Rock | rocks_ground_02 | PolyHaven/Textures/Rock/rocks_ground_02/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0757 | Poly Haven / Textures / Rock | rocks_ground_03 | PolyHaven/Textures/Rock/rocks_ground_03/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0758 | Poly Haven / Textures / Rock | rocks_ground_04 | PolyHaven/Textures/Rock/rocks_ground_04/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0759 | Poly Haven / Textures / Rock | rocks_ground_05 | PolyHaven/Textures/Rock/rocks_ground_05/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0760 | Poly Haven / Textures / Rock | rocks_ground_06 | PolyHaven/Textures/Rock/rocks_ground_06/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0761 | Poly Haven / Textures / Rock | rocky_terrain | PolyHaven/Textures/Rock/rocky_terrain/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0762 | Poly Haven / Textures / Rock | rocky_terrain_03 | PolyHaven/Textures/Rock/rocky_terrain_03/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0763 | Poly Haven / Textures / Rock | rocky_trail | PolyHaven/Textures/Rock/rocky_trail/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0764 | Poly Haven / Textures / Rock | rustic_stone_wall | PolyHaven/Textures/Rock/rustic_stone_wall/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0765 | Poly Haven / Textures / Rock | rustic_stone_wall_02 | PolyHaven/Textures/Rock/rustic_stone_wall_02/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0766 | Poly Haven / Textures / Rock | seaside_rock | PolyHaven/Textures/Rock/seaside_rock/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0767 | Poly Haven / Textures / Rock | slab_tiles | PolyHaven/Textures/Rock/slab_tiles/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0768 | Poly Haven / Textures / Rock | slate_floor_02 | PolyHaven/Textures/Rock/slate_floor_02/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0769 | Poly Haven / Textures / Rock | square_cobblestone | PolyHaven/Textures/Rock/square_cobblestone/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0770 | Poly Haven / Textures / Rock | stacked_stone_wall | PolyHaven/Textures/Rock/stacked_stone_wall/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0771 | Poly Haven / Textures / Rock | stone_floor | PolyHaven/Textures/Rock/stone_floor/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0772 | Poly Haven / Textures / Rock | stone_pathway | PolyHaven/Textures/Rock/stone_pathway/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0773 | Poly Haven / Textures / Rock | stone_tiles_02 | PolyHaven/Textures/Rock/stone_tiles_02/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0774 | Poly Haven / Textures / Rock | stone_tiles_03 | PolyHaven/Textures/Rock/stone_tiles_03/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0775 | Poly Haven / Textures / Rock | stone_wall | PolyHaven/Textures/Rock/stone_wall/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0776 | Poly Haven / Textures / Rock | stone_wall_02 | PolyHaven/Textures/Rock/stone_wall_02/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0777 | Poly Haven / Textures / Rock | stone_wall_03 | PolyHaven/Textures/Rock/stone_wall_03/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0778 | Poly Haven / Textures / Rock | stone_wall_04 | PolyHaven/Textures/Rock/stone_wall_04/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0779 | Poly Haven / Textures / Rock | terrain_red_01 | PolyHaven/Textures/Rock/terrain_red_01/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0780 | Poly Haven / Textures / Rock | tiger_rock | PolyHaven/Textures/Rock/tiger_rock/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0781 | Poly Haven / Textures / Rock | volcanic_herringbone_01 | PolyHaven/Textures/Rock/volcanic_herringbone_01/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0782 | Poly Haven / Textures / Rock | wood_inlaid_stone_wall | PolyHaven/Textures/Rock/wood_inlaid_stone_wall/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0783 | Poly Haven / Textures / Rock | wood_stone_pathway | PolyHaven/Textures/Rock/wood_stone_pathway/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0784 | Poly Haven / Textures / Rock | worn_rock_natural_01 | PolyHaven/Textures/Rock/worn_rock_natural_01/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0785 | Poly Haven / Textures / Rock | yellow_stone_wall | PolyHaven/Textures/Rock/yellow_stone_wall/ | Texture | 地形 / 采石场材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0786 | Poly Haven / Textures / Roofing | bitumen | PolyHaven/Textures/Roofing/bitumen/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0787 | Poly Haven / Textures / Roofing | box_profile_metal_sheet | PolyHaven/Textures/Roofing/box_profile_metal_sheet/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0788 | Poly Haven / Textures / Roofing | ceramic_roof_01 | PolyHaven/Textures/Roofing/ceramic_roof_01/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0789 | Poly Haven / Textures / Roofing | clay_roof_tiles | PolyHaven/Textures/Roofing/clay_roof_tiles/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0790 | Poly Haven / Textures / Roofing | clay_roof_tiles_02 | PolyHaven/Textures/Roofing/clay_roof_tiles_02/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0791 | Poly Haven / Textures / Roofing | clay_roof_tiles_03 | PolyHaven/Textures/Roofing/clay_roof_tiles_03/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0792 | Poly Haven / Textures / Roofing | corrugated_iron | PolyHaven/Textures/Roofing/corrugated_iron/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0793 | Poly Haven / Textures / Roofing | factory_wall | PolyHaven/Textures/Roofing/factory_wall/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0794 | Poly Haven / Textures / Roofing | grey_roof_01 | PolyHaven/Textures/Roofing/grey_roof_01/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0795 | Poly Haven / Textures / Roofing | grey_roof_tiles | PolyHaven/Textures/Roofing/grey_roof_tiles/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0796 | Poly Haven / Textures / Roofing | grey_roof_tiles_02 | PolyHaven/Textures/Roofing/grey_roof_tiles_02/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0797 | Poly Haven / Textures / Roofing | red_slate_roof_tiles_01 | PolyHaven/Textures/Roofing/red_slate_roof_tiles_01/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0798 | Poly Haven / Textures / Roofing | reed_roof_03 | PolyHaven/Textures/Roofing/reed_roof_03/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0799 | Poly Haven / Textures / Roofing | reed_roof_04 | PolyHaven/Textures/Roofing/reed_roof_04/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0800 | Poly Haven / Textures / Roofing | riet_01 | PolyHaven/Textures/Roofing/riet_01/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0801 | Poly Haven / Textures / Roofing | roof_07 | PolyHaven/Textures/Roofing/roof_07/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0802 | Poly Haven / Textures / Roofing | roof_09 | PolyHaven/Textures/Roofing/roof_09/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0803 | Poly Haven / Textures / Roofing | roof_3 | PolyHaven/Textures/Roofing/roof_3/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0804 | Poly Haven / Textures / Roofing | roof_slates_02 | PolyHaven/Textures/Roofing/roof_slates_02/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0805 | Poly Haven / Textures / Roofing | roof_slates_03 | PolyHaven/Textures/Roofing/roof_slates_03/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0806 | Poly Haven / Textures / Roofing | roof_tiles | PolyHaven/Textures/Roofing/roof_tiles/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0807 | Poly Haven / Textures / Roofing | roof_tiles_14 | PolyHaven/Textures/Roofing/roof_tiles_14/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0808 | Poly Haven / Textures / Roofing | thatch_roof_angled | PolyHaven/Textures/Roofing/thatch_roof_angled/ | Texture | 不适合（写实建筑材质，禁止用于核心建筑） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0809 | Poly Haven / Textures / Terrain | aerial_beach_01 | PolyHaven/Textures/Terrain/aerial_beach_01/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0810 | Poly Haven / Textures / Terrain | aerial_beach_02 | PolyHaven/Textures/Terrain/aerial_beach_02/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0811 | Poly Haven / Textures / Terrain | aerial_beach_03 | PolyHaven/Textures/Terrain/aerial_beach_03/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0812 | Poly Haven / Textures / Terrain | aerial_grass_rock | PolyHaven/Textures/Terrain/aerial_grass_rock/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0813 | Poly Haven / Textures / Terrain | aerial_ground_rock | PolyHaven/Textures/Terrain/aerial_ground_rock/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0814 | Poly Haven / Textures / Terrain | aerial_mud_1 | PolyHaven/Textures/Terrain/aerial_mud_1/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0815 | Poly Haven / Textures / Terrain | aerial_rocks_01 | PolyHaven/Textures/Terrain/aerial_rocks_01/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0816 | Poly Haven / Textures / Terrain | aerial_rocks_02 | PolyHaven/Textures/Terrain/aerial_rocks_02/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0817 | Poly Haven / Textures / Terrain | aerial_rocks_04 | PolyHaven/Textures/Terrain/aerial_rocks_04/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0818 | Poly Haven / Textures / Terrain | aerial_sand | PolyHaven/Textures/Terrain/aerial_sand/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0819 | Poly Haven / Textures / Terrain | aerial_wood_snips | PolyHaven/Textures/Terrain/aerial_wood_snips/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0820 | Poly Haven / Textures / Terrain | asphalt_02 | PolyHaven/Textures/Terrain/asphalt_02/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0821 | Poly Haven / Textures / Terrain | baseball_playground | PolyHaven/Textures/Terrain/baseball_playground/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0822 | Poly Haven / Textures / Terrain | brown_mud | PolyHaven/Textures/Terrain/brown_mud/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0823 | Poly Haven / Textures / Terrain | brown_mud_02 | PolyHaven/Textures/Terrain/brown_mud_02/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0824 | Poly Haven / Textures / Terrain | brown_mud_03 | PolyHaven/Textures/Terrain/brown_mud_03/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0825 | Poly Haven / Textures / Terrain | brown_mud_dry | PolyHaven/Textures/Terrain/brown_mud_dry/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0826 | Poly Haven / Textures / Terrain | brown_mud_leaves_01 | PolyHaven/Textures/Terrain/brown_mud_leaves_01/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0827 | Poly Haven / Textures / Terrain | brown_mud_rocks_01 | PolyHaven/Textures/Terrain/brown_mud_rocks_01/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0828 | Poly Haven / Textures / Terrain | burned_ground_01 | PolyHaven/Textures/Terrain/burned_ground_01/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0829 | Poly Haven / Textures / Terrain | coast_land_rocks_01 | PolyHaven/Textures/Terrain/coast_land_rocks_01/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0830 | Poly Haven / Textures / Terrain | coast_sand_01 | PolyHaven/Textures/Terrain/coast_sand_01/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0831 | Poly Haven / Textures / Terrain | coast_sand_02 | PolyHaven/Textures/Terrain/coast_sand_02/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0832 | Poly Haven / Textures / Terrain | coast_sand_03 | PolyHaven/Textures/Terrain/coast_sand_03/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0833 | Poly Haven / Textures / Terrain | coast_sand_04 | PolyHaven/Textures/Terrain/coast_sand_04/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0834 | Poly Haven / Textures / Terrain | coast_sand_05 | PolyHaven/Textures/Terrain/coast_sand_05/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0835 | Poly Haven / Textures / Terrain | coast_sand_rocks_02 | PolyHaven/Textures/Terrain/coast_sand_rocks_02/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0836 | Poly Haven / Textures / Terrain | coral_gravel | PolyHaven/Textures/Terrain/coral_gravel/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0837 | Poly Haven / Textures / Terrain | coral_ground_02 | PolyHaven/Textures/Terrain/coral_ground_02/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0838 | Poly Haven / Textures / Terrain | coral_mud_01 | PolyHaven/Textures/Terrain/coral_mud_01/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0839 | Poly Haven / Textures / Terrain | dirt_aerial_02 | PolyHaven/Textures/Terrain/dirt_aerial_02/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0840 | Poly Haven / Textures / Terrain | dirt_aerial_03 | PolyHaven/Textures/Terrain/dirt_aerial_03/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0841 | Poly Haven / Textures / Terrain | dirt_floor | PolyHaven/Textures/Terrain/dirt_floor/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0842 | Poly Haven / Textures / Terrain | dry_decay_leaves | PolyHaven/Textures/Terrain/dry_decay_leaves/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0843 | Poly Haven / Textures / Terrain | dry_ground_01 | PolyHaven/Textures/Terrain/dry_ground_01/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0844 | Poly Haven / Textures / Terrain | dry_ground_rocks | PolyHaven/Textures/Terrain/dry_ground_rocks/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0845 | Poly Haven / Textures / Terrain | dry_mud_field_001 | PolyHaven/Textures/Terrain/dry_mud_field_001/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0846 | Poly Haven / Textures / Terrain | dry_riverbed_rock | PolyHaven/Textures/Terrain/dry_riverbed_rock/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0847 | Poly Haven / Textures / Terrain | floor_pebbles_01 | PolyHaven/Textures/Terrain/floor_pebbles_01/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0848 | Poly Haven / Textures / Terrain | forest_floor | PolyHaven/Textures/Terrain/forest_floor/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0849 | Poly Haven / Textures / Terrain | forest_ground_04 | PolyHaven/Textures/Terrain/forest_ground_04/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0850 | Poly Haven / Textures / Terrain | forest_ground_05 | PolyHaven/Textures/Terrain/forest_ground_05/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0851 | Poly Haven / Textures / Terrain | forest_ground_06 | PolyHaven/Textures/Terrain/forest_ground_06/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0852 | Poly Haven / Textures / Terrain | forest_leaves_02 | PolyHaven/Textures/Terrain/forest_leaves_02/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0853 | Poly Haven / Textures / Terrain | forest_leaves_03 | PolyHaven/Textures/Terrain/forest_leaves_03/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0854 | Poly Haven / Textures / Terrain | forest_leaves_04 | PolyHaven/Textures/Terrain/forest_leaves_04/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0855 | Poly Haven / Textures / Terrain | forrest_ground_01 | PolyHaven/Textures/Terrain/forrest_ground_01/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0856 | Poly Haven / Textures / Terrain | forrest_ground_03 | PolyHaven/Textures/Terrain/forrest_ground_03/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0857 | Poly Haven / Textures / Terrain | forrest_sand_01 | PolyHaven/Textures/Terrain/forrest_sand_01/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0858 | Poly Haven / Textures / Terrain | ganges_river_pebbles | PolyHaven/Textures/Terrain/ganges_river_pebbles/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0859 | Poly Haven / Textures / Terrain | grass_ground | PolyHaven/Textures/Terrain/grass_ground/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0860 | Poly Haven / Textures / Terrain | grass_path_2 | PolyHaven/Textures/Terrain/grass_path_2/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0861 | Poly Haven / Textures / Terrain | grass_path_3 | PolyHaven/Textures/Terrain/grass_path_3/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0862 | Poly Haven / Textures / Terrain | gravel_ground_01 | PolyHaven/Textures/Terrain/gravel_ground_01/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0863 | Poly Haven / Textures / Terrain | gravel_road | PolyHaven/Textures/Terrain/gravel_road/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0864 | Poly Haven / Textures / Terrain | gravelly_sand | PolyHaven/Textures/Terrain/gravelly_sand/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0865 | Poly Haven / Textures / Terrain | gray_rocks | PolyHaven/Textures/Terrain/gray_rocks/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0866 | Poly Haven / Textures / Terrain | ground_grey | PolyHaven/Textures/Terrain/ground_grey/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0867 | Poly Haven / Textures / Terrain | leaf_scattered_gravel | PolyHaven/Textures/Terrain/leaf_scattered_gravel/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0868 | Poly Haven / Textures / Terrain | leaves_forest_ground | PolyHaven/Textures/Terrain/leaves_forest_ground/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0869 | Poly Haven / Textures / Terrain | lichen_rock | PolyHaven/Textures/Terrain/lichen_rock/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0870 | Poly Haven / Textures / Terrain | moon_01 | PolyHaven/Textures/Terrain/moon_01/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0871 | Poly Haven / Textures / Terrain | moon_02 | PolyHaven/Textures/Terrain/moon_02/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0872 | Poly Haven / Textures / Terrain | moon_03 | PolyHaven/Textures/Terrain/moon_03/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0873 | Poly Haven / Textures / Terrain | moon_04 | PolyHaven/Textures/Terrain/moon_04/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0874 | Poly Haven / Textures / Terrain | moon_dusted_01 | PolyHaven/Textures/Terrain/moon_dusted_01/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0875 | Poly Haven / Textures / Terrain | moon_dusted_02 | PolyHaven/Textures/Terrain/moon_dusted_02/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0876 | Poly Haven / Textures / Terrain | moon_dusted_03 | PolyHaven/Textures/Terrain/moon_dusted_03/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0877 | Poly Haven / Textures / Terrain | moon_dusted_04 | PolyHaven/Textures/Terrain/moon_dusted_04/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0878 | Poly Haven / Textures / Terrain | moon_dusted_05 | PolyHaven/Textures/Terrain/moon_dusted_05/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0879 | Poly Haven / Textures / Terrain | moon_flat_macro_01 | PolyHaven/Textures/Terrain/moon_flat_macro_01/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0880 | Poly Haven / Textures / Terrain | moon_flat_macro_02 | PolyHaven/Textures/Terrain/moon_flat_macro_02/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0881 | Poly Haven / Textures / Terrain | moon_footprints_01 | PolyHaven/Textures/Terrain/moon_footprints_01/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0882 | Poly Haven / Textures / Terrain | moon_footprints_02 | PolyHaven/Textures/Terrain/moon_footprints_02/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0883 | Poly Haven / Textures / Terrain | moon_macro_01 | PolyHaven/Textures/Terrain/moon_macro_01/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0884 | Poly Haven / Textures / Terrain | moon_meteor_01 | PolyHaven/Textures/Terrain/moon_meteor_01/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0885 | Poly Haven / Textures / Terrain | moon_meteor_02 | PolyHaven/Textures/Terrain/moon_meteor_02/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0886 | Poly Haven / Textures / Terrain | moon_track_01 | PolyHaven/Textures/Terrain/moon_track_01/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0887 | Poly Haven / Textures / Terrain | moon_track_02 | PolyHaven/Textures/Terrain/moon_track_02/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0888 | Poly Haven / Textures / Terrain | moon_track_03 | PolyHaven/Textures/Terrain/moon_track_03/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0889 | Poly Haven / Textures / Terrain | moon_track_04 | PolyHaven/Textures/Terrain/moon_track_04/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0890 | Poly Haven / Textures / Terrain | mossy_rock | PolyHaven/Textures/Terrain/mossy_rock/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0891 | Poly Haven / Textures / Terrain | mud_cracked_dry_03 | PolyHaven/Textures/Terrain/mud_cracked_dry_03/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0892 | Poly Haven / Textures / Terrain | mud_cracked_dry_riverbed_002 | PolyHaven/Textures/Terrain/mud_cracked_dry_riverbed_002/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0893 | Poly Haven / Textures / Terrain | park_dirt | PolyHaven/Textures/Terrain/park_dirt/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0894 | Poly Haven / Textures / Terrain | pebble_ground_01 | PolyHaven/Textures/Terrain/pebble_ground_01/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0895 | Poly Haven / Textures / Terrain | red_dirt_mud_01 | PolyHaven/Textures/Terrain/red_dirt_mud_01/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0896 | Poly Haven / Textures / Terrain | red_laterite_soil_stones | PolyHaven/Textures/Terrain/red_laterite_soil_stones/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0897 | Poly Haven / Textures / Terrain | red_mud_stones | PolyHaven/Textures/Terrain/red_mud_stones/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0898 | Poly Haven / Textures / Terrain | river_small_rocks | PolyHaven/Textures/Terrain/river_small_rocks/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0899 | Poly Haven / Textures / Terrain | rock_01 | PolyHaven/Textures/Terrain/rock_01/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0900 | Poly Haven / Textures / Terrain | rock_04 | PolyHaven/Textures/Terrain/rock_04/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0901 | Poly Haven / Textures / Terrain | rock_05 | PolyHaven/Textures/Terrain/rock_05/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0902 | Poly Haven / Textures / Terrain | rock_06 | PolyHaven/Textures/Terrain/rock_06/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0903 | Poly Haven / Textures / Terrain | rock_08 | PolyHaven/Textures/Terrain/rock_08/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0904 | Poly Haven / Textures / Terrain | rock_2 | PolyHaven/Textures/Terrain/rock_2/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0905 | Poly Haven / Textures / Terrain | rock_3 | PolyHaven/Textures/Terrain/rock_3/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0906 | Poly Haven / Textures / Terrain | rock_boulder_cracked | PolyHaven/Textures/Terrain/rock_boulder_cracked/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0907 | Poly Haven / Textures / Terrain | rock_boulder_dry | PolyHaven/Textures/Terrain/rock_boulder_dry/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0908 | Poly Haven / Textures / Terrain | rock_face | PolyHaven/Textures/Terrain/rock_face/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0909 | Poly Haven / Textures / Terrain | rock_face_03 | PolyHaven/Textures/Terrain/rock_face_03/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0910 | Poly Haven / Textures / Terrain | rock_ground | PolyHaven/Textures/Terrain/rock_ground/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0911 | Poly Haven / Textures / Terrain | rock_ground_02 | PolyHaven/Textures/Terrain/rock_ground_02/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0912 | Poly Haven / Textures / Terrain | rock_pitted_mossy | PolyHaven/Textures/Terrain/rock_pitted_mossy/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0913 | Poly Haven / Textures / Terrain | rock_wall_02 | PolyHaven/Textures/Terrain/rock_wall_02/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0914 | Poly Haven / Textures / Terrain | rocks_ground_01 | PolyHaven/Textures/Terrain/rocks_ground_01/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0915 | Poly Haven / Textures / Terrain | rocks_ground_02 | PolyHaven/Textures/Terrain/rocks_ground_02/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0916 | Poly Haven / Textures / Terrain | rocks_ground_03 | PolyHaven/Textures/Terrain/rocks_ground_03/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0917 | Poly Haven / Textures / Terrain | rocks_ground_04 | PolyHaven/Textures/Terrain/rocks_ground_04/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0918 | Poly Haven / Textures / Terrain | rocks_ground_05 | PolyHaven/Textures/Terrain/rocks_ground_05/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0919 | Poly Haven / Textures / Terrain | rocks_ground_06 | PolyHaven/Textures/Terrain/rocks_ground_06/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0920 | Poly Haven / Textures / Terrain | rocks_ground_08 | PolyHaven/Textures/Terrain/rocks_ground_08/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0921 | Poly Haven / Textures / Terrain | rocks_ground_09 | PolyHaven/Textures/Terrain/rocks_ground_09/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0922 | Poly Haven / Textures / Terrain | rocky_terrain | PolyHaven/Textures/Terrain/rocky_terrain/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0923 | Poly Haven / Textures / Terrain | rocky_terrain_02 | PolyHaven/Textures/Terrain/rocky_terrain_02/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0924 | Poly Haven / Textures / Terrain | rocky_terrain_03 | PolyHaven/Textures/Terrain/rocky_terrain_03/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0925 | Poly Haven / Textures / Terrain | rocky_trail | PolyHaven/Textures/Terrain/rocky_trail/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0926 | Poly Haven / Textures / Terrain | sand_01 | PolyHaven/Textures/Terrain/sand_01/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0927 | Poly Haven / Textures / Terrain | sandstone_cracks | PolyHaven/Textures/Terrain/sandstone_cracks/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0928 | Poly Haven / Textures / Terrain | sandy_gravel_02 | PolyHaven/Textures/Terrain/sandy_gravel_02/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0929 | Poly Haven / Textures / Terrain | shell_floor_01 | PolyHaven/Textures/Terrain/shell_floor_01/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0930 | Poly Haven / Textures / Terrain | snow_01 | PolyHaven/Textures/Terrain/snow_01/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0931 | Poly Haven / Textures / Terrain | snow_02 | PolyHaven/Textures/Terrain/snow_02/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0932 | Poly Haven / Textures / Terrain | snow_03 | PolyHaven/Textures/Terrain/snow_03/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0933 | Poly Haven / Textures / Terrain | snow_04 | PolyHaven/Textures/Terrain/snow_04/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0934 | Poly Haven / Textures / Terrain | snow_05 | PolyHaven/Textures/Terrain/snow_05/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0935 | Poly Haven / Textures / Terrain | snow_field_aerial | PolyHaven/Textures/Terrain/snow_field_aerial/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0936 | Poly Haven / Textures / Terrain | terrain_red_01 | PolyHaven/Textures/Terrain/terrain_red_01/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0937 | Poly Haven / Textures / Terrain | tiger_rock | PolyHaven/Textures/Terrain/tiger_rock/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0938 | Poly Haven / Textures / Terrain | wood_chip_path | PolyHaven/Textures/Terrain/wood_chip_path/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0939 | Poly Haven / Textures / Terrain | worn_rock_natural_01 | PolyHaven/Textures/Terrain/worn_rock_natural_01/ | Texture | 地形材质 | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0940 | Poly Haven / Textures / Wood | american_walnut_veneer | PolyHaven/Textures/Wood/american_walnut_veneer/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0941 | Poly Haven / Textures / Wood | angli_veneer | PolyHaven/Textures/Wood/angli_veneer/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0942 | Poly Haven / Textures / Wood | ash_veneer | PolyHaven/Textures/Wood/ash_veneer/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0943 | Poly Haven / Textures / Wood | bamboo_veneer | PolyHaven/Textures/Wood/bamboo_veneer/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0944 | Poly Haven / Textures / Wood | bamboo_wall | PolyHaven/Textures/Wood/bamboo_wall/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0945 | Poly Haven / Textures / Wood | bamboo_wall_02 | PolyHaven/Textures/Wood/bamboo_wall_02/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0946 | Poly Haven / Textures / Wood | bamboo_wall_03 | PolyHaven/Textures/Wood/bamboo_wall_03/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0947 | Poly Haven / Textures / Wood | bark_brown_01 | PolyHaven/Textures/Wood/bark_brown_01/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0948 | Poly Haven / Textures / Wood | bark_brown_02 | PolyHaven/Textures/Wood/bark_brown_02/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0949 | Poly Haven / Textures / Wood | bark_willow | PolyHaven/Textures/Wood/bark_willow/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0950 | Poly Haven / Textures / Wood | bark_willow_02 | PolyHaven/Textures/Wood/bark_willow_02/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0951 | Poly Haven / Textures / Wood | beam_wall_01 | PolyHaven/Textures/Wood/beam_wall_01/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0952 | Poly Haven / Textures / Wood | black_oak_veneer | PolyHaven/Textures/Wood/black_oak_veneer/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0953 | Poly Haven / Textures / Wood | black_painted_planks | PolyHaven/Textures/Wood/black_painted_planks/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0954 | Poly Haven / Textures / Wood | black_walnut_veneer_01 | PolyHaven/Textures/Wood/black_walnut_veneer_01/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0955 | Poly Haven / Textures / Wood | black_walnut_veneer_02 | PolyHaven/Textures/Wood/black_walnut_veneer_02/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0956 | Poly Haven / Textures / Wood | black_walnut_veneer_03 | PolyHaven/Textures/Wood/black_walnut_veneer_03/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0957 | Poly Haven / Textures / Wood | blue_painted_planks | PolyHaven/Textures/Wood/blue_painted_planks/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0958 | Poly Haven / Textures / Wood | brown_planks_03 | PolyHaven/Textures/Wood/brown_planks_03/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0959 | Poly Haven / Textures / Wood | brown_planks_04 | PolyHaven/Textures/Wood/brown_planks_04/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0960 | Poly Haven / Textures / Wood | brown_planks_05 | PolyHaven/Textures/Wood/brown_planks_05/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0961 | Poly Haven / Textures / Wood | brown_planks_07 | PolyHaven/Textures/Wood/brown_planks_07/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0962 | Poly Haven / Textures / Wood | brown_planks_08 | PolyHaven/Textures/Wood/brown_planks_08/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0963 | Poly Haven / Textures / Wood | brown_planks_09 | PolyHaven/Textures/Wood/brown_planks_09/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0964 | Poly Haven / Textures / Wood | cherry_veneer | PolyHaven/Textures/Wood/cherry_veneer/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0965 | Poly Haven / Textures / Wood | coated_pine | PolyHaven/Textures/Wood/coated_pine/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0966 | Poly Haven / Textures / Wood | coated_pine_02 | PolyHaven/Textures/Wood/coated_pine_02/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0967 | Poly Haven / Textures / Wood | dark_paneled_wood | PolyHaven/Textures/Wood/dark_paneled_wood/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0968 | Poly Haven / Textures / Wood | dark_planks | PolyHaven/Textures/Wood/dark_planks/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0969 | Poly Haven / Textures / Wood | dark_wood | PolyHaven/Textures/Wood/dark_wood/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0970 | Poly Haven / Textures / Wood | dark_wooden_planks | PolyHaven/Textures/Wood/dark_wooden_planks/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0971 | Poly Haven / Textures / Wood | diagonal_parquet | PolyHaven/Textures/Wood/diagonal_parquet/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0972 | Poly Haven / Textures / Wood | distressed_painted_planks | PolyHaven/Textures/Wood/distressed_painted_planks/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0973 | Poly Haven / Textures / Wood | embedded_plank_flooring | PolyHaven/Textures/Wood/embedded_plank_flooring/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0974 | Poly Haven / Textures / Wood | european_walnut_veneer_04 | PolyHaven/Textures/Wood/european_walnut_veneer_04/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0975 | Poly Haven / Textures / Wood | european_walnut_veneer_05 | PolyHaven/Textures/Wood/european_walnut_veneer_05/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0976 | Poly Haven / Textures / Wood | fine_grained_wood | PolyHaven/Textures/Wood/fine_grained_wood/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0977 | Poly Haven / Textures / Wood | flamed_black_veneer | PolyHaven/Textures/Wood/flamed_black_veneer/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0978 | Poly Haven / Textures / Wood | green_rough_planks | PolyHaven/Textures/Wood/green_rough_planks/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0979 | Poly Haven / Textures / Wood | grey_lati_veneer | PolyHaven/Textures/Wood/grey_lati_veneer/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0980 | Poly Haven / Textures / Wood | grey_oak_veneer_01 | PolyHaven/Textures/Wood/grey_oak_veneer_01/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0981 | Poly Haven / Textures / Wood | grey_oak_veneer_02 | PolyHaven/Textures/Wood/grey_oak_veneer_02/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0982 | Poly Haven / Textures / Wood | herringbone_parquet | PolyHaven/Textures/Wood/herringbone_parquet/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0983 | Poly Haven / Textures / Wood | hinoki_planks | PolyHaven/Textures/Wood/hinoki_planks/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0984 | Poly Haven / Textures / Wood | japanese_cedar_planks | PolyHaven/Textures/Wood/japanese_cedar_planks/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0985 | Poly Haven / Textures / Wood | japanese_hackberry_bark | PolyHaven/Textures/Wood/japanese_hackberry_bark/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0986 | Poly Haven / Textures / Wood | japanese_sycamore | PolyHaven/Textures/Wood/japanese_sycamore/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0987 | Poly Haven / Textures / Wood | japanese_zelkova_bark | PolyHaven/Textures/Wood/japanese_zelkova_bark/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0988 | Poly Haven / Textures / Wood | kitchen_wood | PolyHaven/Textures/Wood/kitchen_wood/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0989 | Poly Haven / Textures / Wood | lacquered_cherry_wood | PolyHaven/Textures/Wood/lacquered_cherry_wood/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0990 | Poly Haven / Textures / Wood | laminate_floor | PolyHaven/Textures/Wood/laminate_floor/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0991 | Poly Haven / Textures / Wood | laminate_floor_02 | PolyHaven/Textures/Wood/laminate_floor_02/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0992 | Poly Haven / Textures / Wood | laminate_floor_03 | PolyHaven/Textures/Wood/laminate_floor_03/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0993 | Poly Haven / Textures / Wood | medieval_wood | PolyHaven/Textures/Wood/medieval_wood/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0994 | Poly Haven / Textures / Wood | mocha_oak_veneer | PolyHaven/Textures/Wood/mocha_oak_veneer/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0995 | Poly Haven / Textures / Wood | moss_wood | PolyHaven/Textures/Wood/moss_wood/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-0996 | Poly Haven / Textures / Wood | natural_walnut_veneer | PolyHaven/Textures/Wood/natural_walnut_veneer/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0997 | Poly Haven / Textures / Wood | oak_veneer_01 | PolyHaven/Textures/Wood/oak_veneer_01/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0998 | Poly Haven / Textures / Wood | oak_veneer_02 | PolyHaven/Textures/Wood/oak_veneer_02/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-0999 | Poly Haven / Textures / Wood | oak_veneer_03 | PolyHaven/Textures/Wood/oak_veneer_03/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-1000 | Poly Haven / Textures / Wood | oak_veneer_04 | PolyHaven/Textures/Wood/oak_veneer_04/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-1001 | Poly Haven / Textures / Wood | oak_veneer_05 | PolyHaven/Textures/Wood/oak_veneer_05/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-1002 | Poly Haven / Textures / Wood | oak_wood_planks | PolyHaven/Textures/Wood/oak_wood_planks/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-1003 | Poly Haven / Textures / Wood | okoume_veneer | PolyHaven/Textures/Wood/okoume_veneer/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-1004 | Poly Haven / Textures / Wood | old_planks_02 | PolyHaven/Textures/Wood/old_planks_02/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-1005 | Poly Haven / Textures / Wood | old_wood_floor | PolyHaven/Textures/Wood/old_wood_floor/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-1006 | Poly Haven / Textures / Wood | old_wooden_floor_01 | PolyHaven/Textures/Wood/old_wooden_floor_01/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-1007 | Poly Haven / Textures / Wood | old_wooden_floor_02 | PolyHaven/Textures/Wood/old_wooden_floor_02/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-1008 | Poly Haven / Textures / Wood | old_wooden_floor_03 | PolyHaven/Textures/Wood/old_wooden_floor_03/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-1009 | Poly Haven / Textures / Wood | olive_veneer | PolyHaven/Textures/Wood/olive_veneer/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-1010 | Poly Haven / Textures / Wood | oriented_strand_board | PolyHaven/Textures/Wood/oriented_strand_board/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-1011 | Poly Haven / Textures / Wood | palm_tree_bark | PolyHaven/Textures/Wood/palm_tree_bark/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-1012 | Poly Haven / Textures / Wood | pine_bark | PolyHaven/Textures/Wood/pine_bark/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-1013 | Poly Haven / Textures / Wood | plank_flooring | PolyHaven/Textures/Wood/plank_flooring/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-1014 | Poly Haven / Textures / Wood | plank_flooring_02 | PolyHaven/Textures/Wood/plank_flooring_02/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-1015 | Poly Haven / Textures / Wood | plank_flooring_03 | PolyHaven/Textures/Wood/plank_flooring_03/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-1016 | Poly Haven / Textures / Wood | plank_flooring_04 | PolyHaven/Textures/Wood/plank_flooring_04/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-1017 | Poly Haven / Textures / Wood | planks_brown_10 | PolyHaven/Textures/Wood/planks_brown_10/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-1018 | Poly Haven / Textures / Wood | plywood | PolyHaven/Textures/Wood/plywood/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-1019 | Poly Haven / Textures / Wood | raw_plank_wall | PolyHaven/Textures/Wood/raw_plank_wall/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-1020 | Poly Haven / Textures / Wood | raw_wooden_floor_01 | PolyHaven/Textures/Wood/raw_wooden_floor_01/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-1021 | Poly Haven / Textures / Wood | rectangular_parquet | PolyHaven/Textures/Wood/rectangular_parquet/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-1022 | Poly Haven / Textures / Wood | red_oak_veneer | PolyHaven/Textures/Wood/red_oak_veneer/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-1023 | Poly Haven / Textures / Wood | romantic_veneer | PolyHaven/Textures/Wood/romantic_veneer/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-1024 | Poly Haven / Textures / Wood | roof_planks | PolyHaven/Textures/Wood/roof_planks/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-1025 | Poly Haven / Textures / Wood | rosewood_veneer1 | PolyHaven/Textures/Wood/rosewood_veneer1/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-1026 | Poly Haven / Textures / Wood | rosewood_veneer_02 | PolyHaven/Textures/Wood/rosewood_veneer_02/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-1027 | Poly Haven / Textures / Wood | rough_pine_door | PolyHaven/Textures/Wood/rough_pine_door/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-1028 | Poly Haven / Textures / Wood | rough_wood | PolyHaven/Textures/Wood/rough_wood/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-1029 | Poly Haven / Textures / Wood | sakura_bark | PolyHaven/Textures/Wood/sakura_bark/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-1030 | Poly Haven / Textures / Wood | sapele_veneer | PolyHaven/Textures/Wood/sapele_veneer/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-1031 | Poly Haven / Textures / Wood | sapele_veneer_02 | PolyHaven/Textures/Wood/sapele_veneer_02/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-1032 | Poly Haven / Textures / Wood | silver_oak_veneer_01 | PolyHaven/Textures/Wood/silver_oak_veneer_01/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-1033 | Poly Haven / Textures / Wood | silver_oak_veneer_02 | PolyHaven/Textures/Wood/silver_oak_veneer_02/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-1034 | Poly Haven / Textures / Wood | smoke_speckled_veneer | PolyHaven/Textures/Wood/smoke_speckled_veneer/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-1035 | Poly Haven / Textures / Wood | smoked_walnut_veneer | PolyHaven/Textures/Wood/smoked_walnut_veneer/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-1036 | Poly Haven / Textures / Wood | stained_pine | PolyHaven/Textures/Wood/stained_pine/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-1037 | Poly Haven / Textures / Wood | stair_planks | PolyHaven/Textures/Wood/stair_planks/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-1038 | Poly Haven / Textures / Wood | synthetic_wood | PolyHaven/Textures/Wood/synthetic_wood/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-1039 | Poly Haven / Textures / Wood | teak_veneer | PolyHaven/Textures/Wood/teak_veneer/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-1040 | Poly Haven / Textures / Wood | tree_bark_03 | PolyHaven/Textures/Wood/tree_bark_03/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-1041 | Poly Haven / Textures / Wood | walnut_veneer | PolyHaven/Textures/Wood/walnut_veneer/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-1042 | Poly Haven / Textures / Wood | walnut_veneer_02 | PolyHaven/Textures/Wood/walnut_veneer_02/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-1043 | Poly Haven / Textures / Wood | washed_grey_oak_veneer | PolyHaven/Textures/Wood/washed_grey_oak_veneer/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-1044 | Poly Haven / Textures / Wood | weathered_brown_planks | PolyHaven/Textures/Wood/weathered_brown_planks/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-1045 | Poly Haven / Textures / Wood | weathered_peeling_timber | PolyHaven/Textures/Wood/weathered_peeling_timber/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-1046 | Poly Haven / Textures / Wood | weathered_plank_siding | PolyHaven/Textures/Wood/weathered_plank_siding/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-1047 | Poly Haven / Textures / Wood | weathered_planks | PolyHaven/Textures/Wood/weathered_planks/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-1048 | Poly Haven / Textures / Wood | white_maple_veneer | PolyHaven/Textures/Wood/white_maple_veneer/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-1049 | Poly Haven / Textures / Wood | white_oak_veneer | PolyHaven/Textures/Wood/white_oak_veneer/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-1050 | Poly Haven / Textures / Wood | white_planks_clean | PolyHaven/Textures/Wood/white_planks_clean/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-1051 | Poly Haven / Textures / Wood | wood_cabinet_worn_long | PolyHaven/Textures/Wood/wood_cabinet_worn_long/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-1052 | Poly Haven / Textures / Wood | wood_chips | PolyHaven/Textures/Wood/wood_chips/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-1053 | Poly Haven / Textures / Wood | wood_floor | PolyHaven/Textures/Wood/wood_floor/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-1054 | Poly Haven / Textures / Wood | wood_floor_deck | PolyHaven/Textures/Wood/wood_floor_deck/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-1055 | Poly Haven / Textures / Wood | wood_floor_worn | PolyHaven/Textures/Wood/wood_floor_worn/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-1056 | Poly Haven / Textures / Wood | wood_inlaid_concrete_wall | PolyHaven/Textures/Wood/wood_inlaid_concrete_wall/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-1057 | Poly Haven / Textures / Wood | wood_peeling_paint_weathered | PolyHaven/Textures/Wood/wood_peeling_paint_weathered/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-1058 | Poly Haven / Textures / Wood | wood_plank_wall | PolyHaven/Textures/Wood/wood_plank_wall/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-1059 | Poly Haven / Textures / Wood | wood_planks | PolyHaven/Textures/Wood/wood_planks/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-1060 | Poly Haven / Textures / Wood | wood_planks_dirt | PolyHaven/Textures/Wood/wood_planks_dirt/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-1061 | Poly Haven / Textures / Wood | wood_planks_grey | PolyHaven/Textures/Wood/wood_planks_grey/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-1062 | Poly Haven / Textures / Wood | wood_shutter | PolyHaven/Textures/Wood/wood_shutter/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-1063 | Poly Haven / Textures / Wood | wood_table | PolyHaven/Textures/Wood/wood_table/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-1064 | Poly Haven / Textures / Wood | wood_table_001 | PolyHaven/Textures/Wood/wood_table_001/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-1065 | Poly Haven / Textures / Wood | wood_table_large | PolyHaven/Textures/Wood/wood_table_large/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-1066 | Poly Haven / Textures / Wood | wood_table_worn | PolyHaven/Textures/Wood/wood_table_worn/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-1067 | Poly Haven / Textures / Wood | wood_trunk_wall | PolyHaven/Textures/Wood/wood_trunk_wall/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-1068 | Poly Haven / Textures / Wood | wooden_barrel | PolyHaven/Textures/Wood/wooden_barrel/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-1069 | Poly Haven / Textures / Wood | wooden_floor_01 | PolyHaven/Textures/Wood/wooden_floor_01/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-1070 | Poly Haven / Textures / Wood | wooden_floor_02 | PolyHaven/Textures/Wood/wooden_floor_02/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-1071 | Poly Haven / Textures / Wood | wooden_garage_door | PolyHaven/Textures/Wood/wooden_garage_door/ | Texture | 不适合（现代 / 室内 / 非本地地貌） | Bad | Good | NEEDS_METADATA | None | NOT_SUITABLE |
| C-1072 | Poly Haven / Textures / Wood | wooden_gate | PolyHaven/Textures/Wood/wooden_gate/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-1073 | Poly Haven / Textures / Wood | wooden_panels | PolyHaven/Textures/Wood/wooden_panels/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-1074 | Poly Haven / Textures / Wood | wooden_planks | PolyHaven/Textures/Wood/wooden_planks/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-1075 | Poly Haven / Textures / Wood | wooden_rough_planks | PolyHaven/Textures/Wood/wooden_rough_planks/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-1076 | Poly Haven / Textures / Wood | worn_planks | PolyHaven/Textures/Wood/worn_planks/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |
| C-1077 | Poly Haven / Textures / Wood | yellow_plaster_02 | PolyHaven/Textures/Wood/yellow_plaster_02/ | Texture | 木材贴图（道具 / 桥，需风格化校色） | Partial | Good | NEEDS_METADATA | Material | READY |

### 5.4 C Poly Haven HDRI（1019，按资产名去重）

| Asset ID | Source | Original Name | Local Path | Type | Candidate For | Style Fit | Scale Fit | License Status | Processing | Status |
|---|---|---|---|---|---|---|---|---|---|---|
| C-1078 | Poly Haven / HDRIs / Morning-Afternoon | aarfontein_dirt_road | PolyHaven/HDRIs/Morning-Afternoon/aarfontein_dirt_road_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1079 | Poly Haven / HDRIs / Morning-Afternoon | abandoned_church | PolyHaven/HDRIs/Morning-Afternoon/abandoned_church_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1080 | Poly Haven / HDRIs / Morning-Afternoon | abandoned_hopper_terminal_01 | PolyHaven/HDRIs/Morning-Afternoon/abandoned_hopper_terminal_01_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1081 | Poly Haven / HDRIs / Morning-Afternoon | abandoned_hopper_terminal_02 | PolyHaven/HDRIs/Morning-Afternoon/abandoned_hopper_terminal_02_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1082 | Poly Haven / HDRIs / Morning-Afternoon | abandoned_hopper_terminal_03 | PolyHaven/HDRIs/Morning-Afternoon/abandoned_hopper_terminal_03_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1083 | Poly Haven / HDRIs / Morning-Afternoon | abandoned_pathway | PolyHaven/HDRIs/Morning-Afternoon/abandoned_pathway_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1084 | Poly Haven / HDRIs / Morning-Afternoon | abandoned_tank_farm_01 | PolyHaven/HDRIs/Morning-Afternoon/abandoned_tank_farm_01_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1085 | Poly Haven / HDRIs / Morning-Afternoon | abandoned_tank_farm_02 | PolyHaven/HDRIs/Morning-Afternoon/abandoned_tank_farm_02_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1086 | Poly Haven / HDRIs / Morning-Afternoon | abandoned_tank_farm_04 | PolyHaven/HDRIs/Morning-Afternoon/abandoned_tank_farm_04_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1087 | Poly Haven / HDRIs / Morning-Afternoon | abandoned_waterworks | PolyHaven/HDRIs/Morning-Afternoon/abandoned_waterworks_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1088 | Poly Haven / HDRIs / Morning-Afternoon | acoustical_shell | PolyHaven/HDRIs/Morning-Afternoon/acoustical_shell_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1089 | Poly Haven / HDRIs / Morning-Afternoon | aerodynamics_workshop | PolyHaven/HDRIs/Morning-Afternoon/aerodynamics_workshop_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1090 | Poly Haven / HDRIs / Morning-Afternoon | afrikaans_church_exterior | PolyHaven/HDRIs/Morning-Afternoon/afrikaans_church_exterior_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1091 | Poly Haven / HDRIs / Morning-Afternoon | afrikaans_church_interior | PolyHaven/HDRIs/Morning-Afternoon/afrikaans_church_interior_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1092 | Poly Haven / HDRIs / Morning-Afternoon | air_museum_playground | PolyHaven/HDRIs/Morning-Afternoon/air_museum_playground_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1093 | Poly Haven / HDRIs / Morning-Afternoon | aircraft_workshop_01 | PolyHaven/HDRIs/Morning-Afternoon/aircraft_workshop_01_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1094 | Poly Haven / HDRIs / Morning-Afternoon | aloe_farm_shade_house | PolyHaven/HDRIs/Morning-Afternoon/aloe_farm_shade_house_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1095 | Poly Haven / HDRIs / Morning-Afternoon | alps_field | PolyHaven/HDRIs/Morning-Afternoon/alps_field_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1096 | Poly Haven / HDRIs / Morning-Afternoon | amphitheatre_zanzibar_fort | PolyHaven/HDRIs/Morning-Afternoon/amphitheatre_zanzibar_fort_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1097 | Poly Haven / HDRIs / Morning-Afternoon | approaching_storm | PolyHaven/HDRIs/Morning-Afternoon/approaching_storm_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1098 | Poly Haven / HDRIs / Morning-Afternoon | autumn_field | PolyHaven/HDRIs/Morning-Afternoon/autumn_field_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1099 | Poly Haven / HDRIs / Morning-Afternoon | autumn_field_puresky | PolyHaven/HDRIs/Morning-Afternoon/autumn_field_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1100 | Poly Haven / HDRIs / Morning-Afternoon | autumn_forest_01 | PolyHaven/HDRIs/Morning-Afternoon/autumn_forest_01_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1101 | Poly Haven / HDRIs / Morning-Afternoon | autumn_forest_03 | PolyHaven/HDRIs/Morning-Afternoon/autumn_forest_03_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1102 | Poly Haven / HDRIs / Morning-Afternoon | autumn_ground | PolyHaven/HDRIs/Morning-Afternoon/autumn_ground_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1103 | Poly Haven / HDRIs / Morning-Afternoon | autumn_hill_view | PolyHaven/HDRIs/Morning-Afternoon/autumn_hill_view_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1104 | Poly Haven / HDRIs / Morning-Afternoon | autumn_hilly_field | PolyHaven/HDRIs/Morning-Afternoon/autumn_hilly_field_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1105 | Poly Haven / HDRIs / Morning-Afternoon | autumn_meadow | PolyHaven/HDRIs/Morning-Afternoon/autumn_meadow_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1106 | Poly Haven / HDRIs / Morning-Afternoon | autumn_park | PolyHaven/HDRIs/Morning-Afternoon/autumn_park_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1107 | Poly Haven / HDRIs / Morning-Afternoon | autumn_road | PolyHaven/HDRIs/Morning-Afternoon/autumn_road_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1108 | Poly Haven / HDRIs / Morning-Afternoon | aviation_museum_hill | PolyHaven/HDRIs/Morning-Afternoon/aviation_museum_hill_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1109 | Poly Haven / HDRIs / Morning-Afternoon | balcony | PolyHaven/HDRIs/Morning-Afternoon/balcony_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1110 | Poly Haven / HDRIs / Morning-Afternoon | ballawley_park | PolyHaven/HDRIs/Morning-Afternoon/ballawley_park_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1111 | Poly Haven / HDRIs / Morning-Afternoon | belfast_farmhouse | PolyHaven/HDRIs/Morning-Afternoon/belfast_farmhouse_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1112 | Poly Haven / HDRIs / Morning-Afternoon | belfast_open_field | PolyHaven/HDRIs/Morning-Afternoon/belfast_open_field_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1113 | Poly Haven / HDRIs / Morning-Afternoon | bell_tower | PolyHaven/HDRIs/Morning-Afternoon/bell_tower_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1114 | Poly Haven / HDRIs / Morning-Afternoon | bellapais_abbey_cloister | PolyHaven/HDRIs/Morning-Afternoon/bellapais_abbey_cloister_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1115 | Poly Haven / HDRIs / Morning-Afternoon | belvedere | PolyHaven/HDRIs/Morning-Afternoon/belvedere_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1116 | Poly Haven / HDRIs / Morning-Afternoon | bergen | PolyHaven/HDRIs/Morning-Afternoon/bergen_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1117 | Poly Haven / HDRIs / Morning-Afternoon | bethnal_green_entrance | PolyHaven/HDRIs/Morning-Afternoon/bethnal_green_entrance_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1118 | Poly Haven / HDRIs / Morning-Afternoon | billiard_hall | PolyHaven/HDRIs/Morning-Afternoon/billiard_hall_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1119 | Poly Haven / HDRIs / Morning-Afternoon | binnenalster | PolyHaven/HDRIs/Morning-Afternoon/binnenalster_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1120 | Poly Haven / HDRIs / Morning-Afternoon | birbeck_street_underpass | PolyHaven/HDRIs/Morning-Afternoon/birbeck_street_underpass_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1121 | Poly Haven / HDRIs / Morning-Afternoon | blau_river | PolyHaven/HDRIs/Morning-Afternoon/blau_river_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1122 | Poly Haven / HDRIs / Morning-Afternoon | blaubeuren_hillside | PolyHaven/HDRIs/Morning-Afternoon/blaubeuren_hillside_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1123 | Poly Haven / HDRIs / Morning-Afternoon | blaubeuren_outskirts | PolyHaven/HDRIs/Morning-Afternoon/blaubeuren_outskirts_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1124 | Poly Haven / HDRIs / Morning-Afternoon | blinds | PolyHaven/HDRIs/Morning-Afternoon/blinds_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1125 | Poly Haven / HDRIs / Morning-Afternoon | bloem_train_track_clear | PolyHaven/HDRIs/Morning-Afternoon/bloem_train_track_clear_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1126 | Poly Haven / HDRIs / Morning-Afternoon | bloem_train_track_cloudy | PolyHaven/HDRIs/Morning-Afternoon/bloem_train_track_cloudy_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1127 | Poly Haven / HDRIs / Morning-Afternoon | blue_grotto | PolyHaven/HDRIs/Morning-Afternoon/blue_grotto_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1128 | Poly Haven / HDRIs / Morning-Afternoon | blue_lagoon | PolyHaven/HDRIs/Morning-Afternoon/blue_lagoon_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1129 | Poly Haven / HDRIs / Morning-Afternoon | boma | PolyHaven/HDRIs/Morning-Afternoon/boma_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1130 | Poly Haven / HDRIs / Morning-Afternoon | borghese_gardens | PolyHaven/HDRIs/Morning-Afternoon/borghese_gardens_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1131 | Poly Haven / HDRIs / Morning-Afternoon | brick_factory_01 | PolyHaven/HDRIs/Morning-Afternoon/brick_factory_01_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1132 | Poly Haven / HDRIs / Morning-Afternoon | brick_factory_02 | PolyHaven/HDRIs/Morning-Afternoon/brick_factory_02_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1133 | Poly Haven / HDRIs / Morning-Afternoon | brown_photostudio_03 | PolyHaven/HDRIs/Morning-Afternoon/brown_photostudio_03_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1134 | Poly Haven / HDRIs / Morning-Afternoon | brown_photostudio_05 | PolyHaven/HDRIs/Morning-Afternoon/brown_photostudio_05_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1135 | Poly Haven / HDRIs / Morning-Afternoon | buikslotermeerplein | PolyHaven/HDRIs/Morning-Afternoon/buikslotermeerplein_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1136 | Poly Haven / HDRIs / Morning-Afternoon | canary_wharf | PolyHaven/HDRIs/Morning-Afternoon/canary_wharf_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1137 | Poly Haven / HDRIs / Morning-Afternoon | castel_st_angelo_roof | PolyHaven/HDRIs/Morning-Afternoon/castel_st_angelo_roof_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1138 | Poly Haven / HDRIs / Morning-Afternoon | cave_wall | PolyHaven/HDRIs/Morning-Afternoon/cave_wall_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1139 | Poly Haven / HDRIs / Morning-Afternoon | cayley_lookout | PolyHaven/HDRIs/Morning-Afternoon/cayley_lookout_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1140 | Poly Haven / HDRIs / Morning-Afternoon | cedar_bridge | PolyHaven/HDRIs/Morning-Afternoon/cedar_bridge_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1141 | Poly Haven / HDRIs / Morning-Afternoon | chapmans_drive | PolyHaven/HDRIs/Morning-Afternoon/chapmans_drive_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1142 | Poly Haven / HDRIs / Morning-Afternoon | chinese_garden | PolyHaven/HDRIs/Morning-Afternoon/chinese_garden_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1143 | Poly Haven / HDRIs / Morning-Afternoon | christmas_photo_studio_05 | PolyHaven/HDRIs/Morning-Afternoon/christmas_photo_studio_05_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1144 | Poly Haven / HDRIs / Morning-Afternoon | church_meeting_room | PolyHaven/HDRIs/Morning-Afternoon/church_meeting_room_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1145 | Poly Haven / HDRIs / Morning-Afternoon | church_museum | PolyHaven/HDRIs/Morning-Afternoon/church_museum_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1146 | Poly Haven / HDRIs / Morning-Afternoon | church_stairway | PolyHaven/HDRIs/Morning-Afternoon/church_stairway_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1147 | Poly Haven / HDRIs / Morning-Afternoon | circus_maximus_1 | PolyHaven/HDRIs/Morning-Afternoon/circus_maximus_1_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1148 | Poly Haven / HDRIs / Morning-Afternoon | cobblestone_parish_road | PolyHaven/HDRIs/Morning-Afternoon/cobblestone_parish_road_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1149 | Poly Haven / HDRIs / Morning-Afternoon | colosseum | PolyHaven/HDRIs/Morning-Afternoon/colosseum_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1150 | Poly Haven / HDRIs / Morning-Afternoon | construction_yard | PolyHaven/HDRIs/Morning-Afternoon/construction_yard_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1151 | Poly Haven / HDRIs / Morning-Afternoon | country_club | PolyHaven/HDRIs/Morning-Afternoon/country_club_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1152 | Poly Haven / HDRIs / Morning-Afternoon | courtyard | PolyHaven/HDRIs/Morning-Afternoon/courtyard_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1153 | Poly Haven / HDRIs / Morning-Afternoon | cowboy_town_hall | PolyHaven/HDRIs/Morning-Afternoon/cowboy_town_hall_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1154 | Poly Haven / HDRIs / Morning-Afternoon | cowboy_town_saloon | PolyHaven/HDRIs/Morning-Afternoon/cowboy_town_saloon_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1155 | Poly Haven / HDRIs / Morning-Afternoon | crosswalk | PolyHaven/HDRIs/Morning-Afternoon/crosswalk_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1156 | Poly Haven / HDRIs / Morning-Afternoon | dalkey_view | PolyHaven/HDRIs/Morning-Afternoon/dalkey_view_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1157 | Poly Haven / HDRIs / Morning-Afternoon | decor_shop | PolyHaven/HDRIs/Morning-Afternoon/decor_shop_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1158 | Poly Haven / HDRIs / Morning-Afternoon | derelict_airfield_01 | PolyHaven/HDRIs/Morning-Afternoon/derelict_airfield_01_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1159 | Poly Haven / HDRIs / Morning-Afternoon | derelict_airfield_02 | PolyHaven/HDRIs/Morning-Afternoon/derelict_airfield_02_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1160 | Poly Haven / HDRIs / Morning-Afternoon | derelict_overpass | PolyHaven/HDRIs/Morning-Afternoon/derelict_overpass_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1161 | Poly Haven / HDRIs / Morning-Afternoon | dirt_bike_track_01 | PolyHaven/HDRIs/Morning-Afternoon/dirt_bike_track_01_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1162 | Poly Haven / HDRIs / Morning-Afternoon | distribution_board | PolyHaven/HDRIs/Morning-Afternoon/distribution_board_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1163 | Poly Haven / HDRIs / Morning-Afternoon | docklands_01 | PolyHaven/HDRIs/Morning-Afternoon/docklands_01_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1164 | Poly Haven / HDRIs / Morning-Afternoon | docklands_02 | PolyHaven/HDRIs/Morning-Afternoon/docklands_02_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1165 | Poly Haven / HDRIs / Morning-Afternoon | drakensberg_solitary_mountain | PolyHaven/HDRIs/Morning-Afternoon/drakensberg_solitary_mountain_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1166 | Poly Haven / HDRIs / Morning-Afternoon | drakensberg_solitary_mountain_puresky | PolyHaven/HDRIs/Morning-Afternoon/drakensberg_solitary_mountain_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1167 | Poly Haven / HDRIs / Morning-Afternoon | dresden_square | PolyHaven/HDRIs/Morning-Afternoon/dresden_square_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1168 | Poly Haven / HDRIs / Morning-Afternoon | driving_school | PolyHaven/HDRIs/Morning-Afternoon/driving_school_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1169 | Poly Haven / HDRIs / Morning-Afternoon | dry_cracked_lake | PolyHaven/HDRIs/Morning-Afternoon/dry_cracked_lake_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1170 | Poly Haven / HDRIs / Morning-Afternoon | dry_field | PolyHaven/HDRIs/Morning-Afternoon/dry_field_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1171 | Poly Haven / HDRIs / Morning-Afternoon | dry_meadow | PolyHaven/HDRIs/Morning-Afternoon/dry_meadow_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1172 | Poly Haven / HDRIs / Morning-Afternoon | dry_orchard_meadow | PolyHaven/HDRIs/Morning-Afternoon/dry_orchard_meadow_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1173 | Poly Haven / HDRIs / Morning-Afternoon | ehingen_hillside_02 | PolyHaven/HDRIs/Morning-Afternoon/ehingen_hillside_02_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1174 | Poly Haven / HDRIs / Morning-Afternoon | emmarentia | PolyHaven/HDRIs/Morning-Afternoon/emmarentia_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1175 | Poly Haven / HDRIs / Morning-Afternoon | empty_play_room | PolyHaven/HDRIs/Morning-Afternoon/empty_play_room_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1176 | Poly Haven / HDRIs / Morning-Afternoon | empty_warehouse_01 | PolyHaven/HDRIs/Morning-Afternoon/empty_warehouse_01_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1177 | Poly Haven / HDRIs / Morning-Afternoon | evening_meadow | PolyHaven/HDRIs/Morning-Afternoon/evening_meadow_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1178 | Poly Haven / HDRIs / Morning-Afternoon | evening_museum_courtyard | PolyHaven/HDRIs/Morning-Afternoon/evening_museum_courtyard_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1179 | Poly Haven / HDRIs / Morning-Afternoon | factory_yard | PolyHaven/HDRIs/Morning-Afternoon/factory_yard_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1180 | Poly Haven / HDRIs / Morning-Afternoon | farmland_overcast | PolyHaven/HDRIs/Morning-Afternoon/farmland_overcast_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1181 | Poly Haven / HDRIs / Morning-Afternoon | felsenlabyrinth | PolyHaven/HDRIs/Morning-Afternoon/felsenlabyrinth_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1182 | Poly Haven / HDRIs / Morning-Afternoon | flower_hillside | PolyHaven/HDRIs/Morning-Afternoon/flower_hillside_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1183 | Poly Haven / HDRIs / Morning-Afternoon | flower_road | PolyHaven/HDRIs/Morning-Afternoon/flower_road_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1184 | Poly Haven / HDRIs / Morning-Afternoon | forest_cave | PolyHaven/HDRIs/Morning-Afternoon/forest_cave_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1185 | Poly Haven / HDRIs / Morning-Afternoon | forest_slope | PolyHaven/HDRIs/Morning-Afternoon/forest_slope_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1186 | Poly Haven / HDRIs / Morning-Afternoon | fouriesburg_mountain_cloudy | PolyHaven/HDRIs/Morning-Afternoon/fouriesburg_mountain_cloudy_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1187 | Poly Haven / HDRIs / Morning-Afternoon | frozen_lake | PolyHaven/HDRIs/Morning-Afternoon/frozen_lake_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1188 | Poly Haven / HDRIs / Morning-Afternoon | furry_clouds | PolyHaven/HDRIs/Morning-Afternoon/furry_clouds_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1189 | Poly Haven / HDRIs / Morning-Afternoon | furstenstein | PolyHaven/HDRIs/Morning-Afternoon/furstenstein_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1190 | Poly Haven / HDRIs / Morning-Afternoon | future_parking | PolyHaven/HDRIs/Morning-Afternoon/future_parking_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1191 | Poly Haven / HDRIs / Morning-Afternoon | gamrig | PolyHaven/HDRIs/Morning-Afternoon/gamrig_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1192 | Poly Haven / HDRIs / Morning-Afternoon | garden_nook | PolyHaven/HDRIs/Morning-Afternoon/garden_nook_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1193 | Poly Haven / HDRIs / Morning-Afternoon | geislingen_an_der_steige | PolyHaven/HDRIs/Morning-Afternoon/geislingen_an_der_steige_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1194 | Poly Haven / HDRIs / Morning-Afternoon | german_town_street | PolyHaven/HDRIs/Morning-Afternoon/german_town_street_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1195 | Poly Haven / HDRIs / Morning-Afternoon | glasshouse_interior | PolyHaven/HDRIs/Morning-Afternoon/glasshouse_interior_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1196 | Poly Haven / HDRIs / Morning-Afternoon | golden_gate_hills | PolyHaven/HDRIs/Morning-Afternoon/golden_gate_hills_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1197 | Poly Haven / HDRIs / Morning-Afternoon | gothic_manor_02 | PolyHaven/HDRIs/Morning-Afternoon/gothic_manor_02_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1198 | Poly Haven / HDRIs / Morning-Afternoon | green_point_park | PolyHaven/HDRIs/Morning-Afternoon/green_point_park_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1199 | Poly Haven / HDRIs / Morning-Afternoon | green_sanctuary | PolyHaven/HDRIs/Morning-Afternoon/green_sanctuary_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1200 | Poly Haven / HDRIs / Morning-Afternoon | greenwich_park_02 | PolyHaven/HDRIs/Morning-Afternoon/greenwich_park_02_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1201 | Poly Haven / HDRIs / Morning-Afternoon | greenwich_park_03 | PolyHaven/HDRIs/Morning-Afternoon/greenwich_park_03_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1202 | Poly Haven / HDRIs / Morning-Afternoon | greenwich_park | PolyHaven/HDRIs/Morning-Afternoon/greenwich_park_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1203 | Poly Haven / HDRIs / Morning-Afternoon | gum_trees | PolyHaven/HDRIs/Morning-Afternoon/gum_trees_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1204 | Poly Haven / HDRIs / Morning-Afternoon | hamburg_hbf | PolyHaven/HDRIs/Morning-Afternoon/hamburg_hbf_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1205 | Poly Haven / HDRIs / Morning-Afternoon | harvest | PolyHaven/HDRIs/Morning-Afternoon/harvest_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1206 | Poly Haven / HDRIs / Morning-Afternoon | hausdorf_clear_sky | PolyHaven/HDRIs/Morning-Afternoon/hausdorf_clear_sky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1207 | Poly Haven / HDRIs / Morning-Afternoon | hausdorf_meadow | PolyHaven/HDRIs/Morning-Afternoon/hausdorf_meadow_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1208 | Poly Haven / HDRIs / Morning-Afternoon | hochsal_field | PolyHaven/HDRIs/Morning-Afternoon/hochsal_field_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1209 | Poly Haven / HDRIs / Morning-Afternoon | horn-koppe_snow | PolyHaven/HDRIs/Morning-Afternoon/horn-koppe_snow_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1210 | Poly Haven / HDRIs / Morning-Afternoon | illovo_beach_balcony | PolyHaven/HDRIs/Morning-Afternoon/illovo_beach_balcony_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1211 | Poly Haven / HDRIs / Morning-Afternoon | irish_institute | PolyHaven/HDRIs/Morning-Afternoon/irish_institute_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1212 | Poly Haven / HDRIs / Morning-Afternoon | je_gray_02 | PolyHaven/HDRIs/Morning-Afternoon/je_gray_02_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1213 | Poly Haven / HDRIs / Morning-Afternoon | je_gray_park | PolyHaven/HDRIs/Morning-Afternoon/je_gray_park_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1214 | Poly Haven / HDRIs / Morning-Afternoon | kiara_3_morning | PolyHaven/HDRIs/Morning-Afternoon/kiara_3_morning_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1215 | Poly Haven / HDRIs / Morning-Afternoon | kiara_6_afternoon | PolyHaven/HDRIs/Morning-Afternoon/kiara_6_afternoon_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1216 | Poly Haven / HDRIs / Morning-Afternoon | killesberg_park | PolyHaven/HDRIs/Morning-Afternoon/killesberg_park_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1217 | Poly Haven / HDRIs / Morning-Afternoon | kloetzle_blei | PolyHaven/HDRIs/Morning-Afternoon/kloetzle_blei_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1218 | Poly Haven / HDRIs / Morning-Afternoon | kloofendal_28d_misty | PolyHaven/HDRIs/Morning-Afternoon/kloofendal_28d_misty_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1219 | Poly Haven / HDRIs / Morning-Afternoon | kloofendal_28d_misty_puresky | PolyHaven/HDRIs/Morning-Afternoon/kloofendal_28d_misty_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1220 | Poly Haven / HDRIs / Morning-Afternoon | kloofendal_misty_morning | PolyHaven/HDRIs/Morning-Afternoon/kloofendal_misty_morning_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1221 | Poly Haven / HDRIs / Morning-Afternoon | kloofendal_misty_morning_puresky | PolyHaven/HDRIs/Morning-Afternoon/kloofendal_misty_morning_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1222 | Poly Haven / HDRIs / Morning-Afternoon | kloofendal_overcast | PolyHaven/HDRIs/Morning-Afternoon/kloofendal_overcast_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1223 | Poly Haven / HDRIs / Morning-Afternoon | kloofendal_overcast_puresky | PolyHaven/HDRIs/Morning-Afternoon/kloofendal_overcast_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1224 | Poly Haven / HDRIs / Morning-Afternoon | lakeside | PolyHaven/HDRIs/Morning-Afternoon/lakeside_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1225 | Poly Haven / HDRIs / Morning-Afternoon | large_corridor | PolyHaven/HDRIs/Morning-Afternoon/large_corridor_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1226 | Poly Haven / HDRIs / Morning-Afternoon | leadenhall_market | PolyHaven/HDRIs/Morning-Afternoon/leadenhall_market_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1227 | Poly Haven / HDRIs / Morning-Afternoon | lebombo | PolyHaven/HDRIs/Morning-Afternoon/lebombo_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1228 | Poly Haven / HDRIs / Morning-Afternoon | lenong_1 | PolyHaven/HDRIs/Morning-Afternoon/lenong_1_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1229 | Poly Haven / HDRIs / Morning-Afternoon | limehouse | PolyHaven/HDRIs/Morning-Afternoon/limehouse_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1230 | Poly Haven / HDRIs / Morning-Afternoon | limpopo_golf_course | PolyHaven/HDRIs/Morning-Afternoon/limpopo_golf_course_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1231 | Poly Haven / HDRIs / Morning-Afternoon | ludwikowice_farmland | PolyHaven/HDRIs/Morning-Afternoon/ludwikowice_farmland_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1232 | Poly Haven / HDRIs / Morning-Afternoon | lythwood_field | PolyHaven/HDRIs/Morning-Afternoon/lythwood_field_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1233 | Poly Haven / HDRIs / Morning-Afternoon | machine_shop_03 | PolyHaven/HDRIs/Morning-Afternoon/machine_shop_03_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1234 | Poly Haven / HDRIs / Morning-Afternoon | malagas_ferry_road | PolyHaven/HDRIs/Morning-Afternoon/malagas_ferry_road_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1235 | Poly Haven / HDRIs / Morning-Afternoon | mall_parking_lot | PolyHaven/HDRIs/Morning-Afternoon/mall_parking_lot_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1236 | Poly Haven / HDRIs / Morning-Afternoon | marry_hall | PolyHaven/HDRIs/Morning-Afternoon/marry_hall_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1237 | Poly Haven / HDRIs / Morning-Afternoon | meadow_2 | PolyHaven/HDRIs/Morning-Afternoon/meadow_2_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1238 | Poly Haven / HDRIs / Morning-Afternoon | medieval_cafe | PolyHaven/HDRIs/Morning-Afternoon/medieval_cafe_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1239 | Poly Haven / HDRIs / Morning-Afternoon | missile_launch_facility_02 | PolyHaven/HDRIs/Morning-Afternoon/missile_launch_facility_02_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1240 | Poly Haven / HDRIs / Morning-Afternoon | misty_farm_road | PolyHaven/HDRIs/Morning-Afternoon/misty_farm_road_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1241 | Poly Haven / HDRIs / Morning-Afternoon | misty_pines | PolyHaven/HDRIs/Morning-Afternoon/misty_pines_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1242 | Poly Haven / HDRIs / Morning-Afternoon | modern_buildings_2 | PolyHaven/HDRIs/Morning-Afternoon/modern_buildings_2_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1243 | Poly Haven / HDRIs / Morning-Afternoon | modern_evening_street | PolyHaven/HDRIs/Morning-Afternoon/modern_evening_street_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1244 | Poly Haven / HDRIs / Morning-Afternoon | monks_forest | PolyHaven/HDRIs/Morning-Afternoon/monks_forest_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1245 | Poly Haven / HDRIs / Morning-Afternoon | monkstown_castle | PolyHaven/HDRIs/Morning-Afternoon/monkstown_castle_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1246 | Poly Haven / HDRIs / Morning-Afternoon | monte_scherbelino | PolyHaven/HDRIs/Morning-Afternoon/monte_scherbelino_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1247 | Poly Haven / HDRIs / Morning-Afternoon | montorfano | PolyHaven/HDRIs/Morning-Afternoon/montorfano_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1248 | Poly Haven / HDRIs / Morning-Afternoon | mossy_forest | PolyHaven/HDRIs/Morning-Afternoon/mossy_forest_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1249 | Poly Haven / HDRIs / Morning-Afternoon | moulton_station_train_tunnel_west | PolyHaven/HDRIs/Morning-Afternoon/moulton_station_train_tunnel_west_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1250 | Poly Haven / HDRIs / Morning-Afternoon | museum_of_history | PolyHaven/HDRIs/Morning-Afternoon/museum_of_history_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1251 | Poly Haven / HDRIs / Morning-Afternoon | museumplein | PolyHaven/HDRIs/Morning-Afternoon/museumplein_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1252 | Poly Haven / HDRIs / Morning-Afternoon | mutianyu | PolyHaven/HDRIs/Morning-Afternoon/mutianyu_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1253 | Poly Haven / HDRIs / Morning-Afternoon | nagoya_wall_path | PolyHaven/HDRIs/Morning-Afternoon/nagoya_wall_path_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1254 | Poly Haven / HDRIs / Morning-Afternoon | near_the_river_01 | PolyHaven/HDRIs/Morning-Afternoon/near_the_river_01_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1255 | Poly Haven / HDRIs / Morning-Afternoon | nqweba_dawn | PolyHaven/HDRIs/Morning-Afternoon/nqweba_dawn_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1256 | Poly Haven / HDRIs / Morning-Afternoon | oberer_kuhberg | PolyHaven/HDRIs/Morning-Afternoon/oberer_kuhberg_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1257 | Poly Haven / HDRIs / Morning-Afternoon | old_depot | PolyHaven/HDRIs/Morning-Afternoon/old_depot_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1258 | Poly Haven / HDRIs / Morning-Afternoon | old_hall | PolyHaven/HDRIs/Morning-Afternoon/old_hall_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1259 | Poly Haven / HDRIs / Morning-Afternoon | old_room | PolyHaven/HDRIs/Morning-Afternoon/old_room_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1260 | Poly Haven / HDRIs / Morning-Afternoon | old_tree_in_city_park | PolyHaven/HDRIs/Morning-Afternoon/old_tree_in_city_park_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1261 | Poly Haven / HDRIs / Morning-Afternoon | ostrich_road | PolyHaven/HDRIs/Morning-Afternoon/ostrich_road_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1262 | Poly Haven / HDRIs / Morning-Afternoon | ouchy_pier | PolyHaven/HDRIs/Morning-Afternoon/ouchy_pier_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1263 | Poly Haven / HDRIs / Morning-Afternoon | outdoor_chapel | PolyHaven/HDRIs/Morning-Afternoon/outdoor_chapel_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1264 | Poly Haven / HDRIs / Morning-Afternoon | outdoor_workshop | PolyHaven/HDRIs/Morning-Afternoon/outdoor_workshop_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1265 | Poly Haven / HDRIs / Morning-Afternoon | overcast_industrial_courtyard | PolyHaven/HDRIs/Morning-Afternoon/overcast_industrial_courtyard_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1266 | Poly Haven / HDRIs / Morning-Afternoon | overcast_soil_2 | PolyHaven/HDRIs/Morning-Afternoon/overcast_soil_2_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1267 | Poly Haven / HDRIs / Morning-Afternoon | overcast_soil | PolyHaven/HDRIs/Morning-Afternoon/overcast_soil_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1268 | Poly Haven / HDRIs / Morning-Afternoon | overcast_soil_puresky | PolyHaven/HDRIs/Morning-Afternoon/overcast_soil_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1269 | Poly Haven / HDRIs / Morning-Afternoon | ox_bridge_morning | PolyHaven/HDRIs/Morning-Afternoon/ox_bridge_morning_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1270 | Poly Haven / HDRIs / Morning-Afternoon | palermo_park | PolyHaven/HDRIs/Morning-Afternoon/palermo_park_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1271 | Poly Haven / HDRIs / Morning-Afternoon | palermo_sidewalk | PolyHaven/HDRIs/Morning-Afternoon/palermo_sidewalk_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1272 | Poly Haven / HDRIs / Morning-Afternoon | parched_canal | PolyHaven/HDRIs/Morning-Afternoon/parched_canal_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1273 | Poly Haven / HDRIs / Morning-Afternoon | park_music_stage | PolyHaven/HDRIs/Morning-Afternoon/park_music_stage_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1274 | Poly Haven / HDRIs / Morning-Afternoon | passendorf_snow | PolyHaven/HDRIs/Morning-Afternoon/passendorf_snow_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1275 | Poly Haven / HDRIs / Morning-Afternoon | penguin_museum | PolyHaven/HDRIs/Morning-Afternoon/penguin_museum_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1276 | Poly Haven / HDRIs / Morning-Afternoon | peppermint_powerplant | PolyHaven/HDRIs/Morning-Afternoon/peppermint_powerplant_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1277 | Poly Haven / HDRIs / Morning-Afternoon | petit_port | PolyHaven/HDRIs/Morning-Afternoon/petit_port_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1278 | Poly Haven / HDRIs / Morning-Afternoon | phalzer_forest_01 | PolyHaven/HDRIs/Morning-Afternoon/phalzer_forest_01_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1279 | Poly Haven / HDRIs / Morning-Afternoon | photo_studio_broadway_hall | PolyHaven/HDRIs/Morning-Afternoon/photo_studio_broadway_hall_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1280 | Poly Haven / HDRIs / Morning-Afternoon | photo_studio_loft_hall | PolyHaven/HDRIs/Morning-Afternoon/photo_studio_loft_hall_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1281 | Poly Haven / HDRIs / Morning-Afternoon | piazza_bologni | PolyHaven/HDRIs/Morning-Afternoon/piazza_bologni_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1282 | Poly Haven / HDRIs / Morning-Afternoon | piazza_martin_lutero | PolyHaven/HDRIs/Morning-Afternoon/piazza_martin_lutero_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1283 | Poly Haven / HDRIs / Morning-Afternoon | pillars | PolyHaven/HDRIs/Morning-Afternoon/pillars_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1284 | Poly Haven / HDRIs / Morning-Afternoon | plac_wolnosci | PolyHaven/HDRIs/Morning-Afternoon/plac_wolnosci_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1285 | Poly Haven / HDRIs / Morning-Afternoon | pool | PolyHaven/HDRIs/Morning-Afternoon/pool_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1286 | Poly Haven / HDRIs / Morning-Afternoon | potsdamer_platz | PolyHaven/HDRIs/Morning-Afternoon/potsdamer_platz_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1287 | Poly Haven / HDRIs / Morning-Afternoon | pretville_street | PolyHaven/HDRIs/Morning-Afternoon/pretville_street_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1288 | Poly Haven / HDRIs / Morning-Afternoon | promenade_de_vidy | PolyHaven/HDRIs/Morning-Afternoon/promenade_de_vidy_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1289 | Poly Haven / HDRIs / Morning-Afternoon | pump_house | PolyHaven/HDRIs/Morning-Afternoon/pump_house_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1290 | Poly Haven / HDRIs / Morning-Afternoon | pump_station | PolyHaven/HDRIs/Morning-Afternoon/pump_station_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1291 | Poly Haven / HDRIs / Morning-Afternoon | pylons | PolyHaven/HDRIs/Morning-Afternoon/pylons_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1292 | Poly Haven / HDRIs / Morning-Afternoon | quarry_03 | PolyHaven/HDRIs/Morning-Afternoon/quarry_03_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1293 | Poly Haven / HDRIs / Morning-Afternoon | quarry_cloudy | PolyHaven/HDRIs/Morning-Afternoon/quarry_cloudy_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1294 | Poly Haven / HDRIs / Morning-Afternoon | qwantani | PolyHaven/HDRIs/Morning-Afternoon/qwantani_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1295 | Poly Haven / HDRIs / Morning-Afternoon | qwantani_afternoon | PolyHaven/HDRIs/Morning-Afternoon/qwantani_afternoon_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1296 | Poly Haven / HDRIs / Morning-Afternoon | qwantani_afternoon_puresky | PolyHaven/HDRIs/Morning-Afternoon/qwantani_afternoon_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1297 | Poly Haven / HDRIs / Morning-Afternoon | qwantani_late_afternoon | PolyHaven/HDRIs/Morning-Afternoon/qwantani_late_afternoon_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1298 | Poly Haven / HDRIs / Morning-Afternoon | qwantani_late_afternoon_puresky | PolyHaven/HDRIs/Morning-Afternoon/qwantani_late_afternoon_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1299 | Poly Haven / HDRIs / Morning-Afternoon | qwantani_mid_morning | PolyHaven/HDRIs/Morning-Afternoon/qwantani_mid_morning_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1300 | Poly Haven / HDRIs / Morning-Afternoon | qwantani_mid_morning_puresky | PolyHaven/HDRIs/Morning-Afternoon/qwantani_mid_morning_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1301 | Poly Haven / HDRIs / Morning-Afternoon | qwantani_morning | PolyHaven/HDRIs/Morning-Afternoon/qwantani_morning_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1302 | Poly Haven / HDRIs / Morning-Afternoon | qwantani_morning_puresky | PolyHaven/HDRIs/Morning-Afternoon/qwantani_morning_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1303 | Poly Haven / HDRIs / Morning-Afternoon | qwantani_patio | PolyHaven/HDRIs/Morning-Afternoon/qwantani_patio_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1304 | Poly Haven / HDRIs / Morning-Afternoon | qwantani_puresky | PolyHaven/HDRIs/Morning-Afternoon/qwantani_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1305 | Poly Haven / HDRIs / Morning-Afternoon | radkow_lake | PolyHaven/HDRIs/Morning-Afternoon/radkow_lake_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1306 | Poly Haven / HDRIs / Morning-Afternoon | reading_room | PolyHaven/HDRIs/Morning-Afternoon/reading_room_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1307 | Poly Haven / HDRIs / Morning-Afternoon | red_church | PolyHaven/HDRIs/Morning-Afternoon/red_church_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1308 | Poly Haven / HDRIs / Morning-Afternoon | red_hill_curve | PolyHaven/HDRIs/Morning-Afternoon/red_hill_curve_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1309 | Poly Haven / HDRIs / Morning-Afternoon | red_hill_straight | PolyHaven/HDRIs/Morning-Afternoon/red_hill_straight_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1310 | Poly Haven / HDRIs / Morning-Afternoon | red_wall | PolyHaven/HDRIs/Morning-Afternoon/red_wall_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1311 | Poly Haven / HDRIs / Morning-Afternoon | relax_inn_seaview_suite | PolyHaven/HDRIs/Morning-Afternoon/relax_inn_seaview_suite_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1312 | Poly Haven / HDRIs / Morning-Afternoon | resting_place_2 | PolyHaven/HDRIs/Morning-Afternoon/resting_place_2_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1313 | Poly Haven / HDRIs / Morning-Afternoon | resting_place | PolyHaven/HDRIs/Morning-Afternoon/resting_place_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1314 | Poly Haven / HDRIs / Morning-Afternoon | rhodes_memorial | PolyHaven/HDRIs/Morning-Afternoon/rhodes_memorial_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1315 | Poly Haven / HDRIs / Morning-Afternoon | river_rocks | PolyHaven/HDRIs/Morning-Afternoon/river_rocks_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1316 | Poly Haven / HDRIs / Morning-Afternoon | rogland_overcast | PolyHaven/HDRIs/Morning-Afternoon/rogland_overcast_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1317 | Poly Haven / HDRIs / Morning-Afternoon | roof_garden | PolyHaven/HDRIs/Morning-Afternoon/roof_garden_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1318 | Poly Haven / HDRIs / Morning-Afternoon | roofless_ruins | PolyHaven/HDRIs/Morning-Afternoon/roofless_ruins_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1319 | Poly Haven / HDRIs / Morning-Afternoon | rooftop_day | PolyHaven/HDRIs/Morning-Afternoon/rooftop_day_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1320 | Poly Haven / HDRIs / Morning-Afternoon | round_platform | PolyHaven/HDRIs/Morning-Afternoon/round_platform_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1321 | Poly Haven / HDRIs / Morning-Afternoon | rural_crossroads | PolyHaven/HDRIs/Morning-Afternoon/rural_crossroads_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1322 | Poly Haven / HDRIs / Morning-Afternoon | rural_graffiti_tower | PolyHaven/HDRIs/Morning-Afternoon/rural_graffiti_tower_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1323 | Poly Haven / HDRIs / Morning-Afternoon | rustig_koppie | PolyHaven/HDRIs/Morning-Afternoon/rustig_koppie_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1324 | Poly Haven / HDRIs / Morning-Afternoon | rustig_koppie_puresky | PolyHaven/HDRIs/Morning-Afternoon/rustig_koppie_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1325 | Poly Haven / HDRIs / Morning-Afternoon | san_giuseppe_bridge | PolyHaven/HDRIs/Morning-Afternoon/san_giuseppe_bridge_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1326 | Poly Haven / HDRIs / Morning-Afternoon | schachen_forest | PolyHaven/HDRIs/Morning-Afternoon/schachen_forest_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1327 | Poly Haven / HDRIs / Morning-Afternoon | school_hall | PolyHaven/HDRIs/Morning-Afternoon/school_hall_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1328 | Poly Haven / HDRIs / Morning-Afternoon | school_quad | PolyHaven/HDRIs/Morning-Afternoon/school_quad_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1329 | Poly Haven / HDRIs / Morning-Afternoon | secluded_beach | PolyHaven/HDRIs/Morning-Afternoon/secluded_beach_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1330 | Poly Haven / HDRIs / Morning-Afternoon | simons_town_harbour | PolyHaven/HDRIs/Morning-Afternoon/simons_town_harbour_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1331 | Poly Haven / HDRIs / Morning-Afternoon | simons_town_road | PolyHaven/HDRIs/Morning-Afternoon/simons_town_road_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1332 | Poly Haven / HDRIs / Morning-Afternoon | simons_town_rocks | PolyHaven/HDRIs/Morning-Afternoon/simons_town_rocks_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1333 | Poly Haven / HDRIs / Morning-Afternoon | skate_park | PolyHaven/HDRIs/Morning-Afternoon/skate_park_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1334 | Poly Haven / HDRIs / Morning-Afternoon | skidpan | PolyHaven/HDRIs/Morning-Afternoon/skidpan_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1335 | Poly Haven / HDRIs / Morning-Afternoon | small_cave | PolyHaven/HDRIs/Morning-Afternoon/small_cave_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1336 | Poly Haven / HDRIs / Morning-Afternoon | small_empty_house | PolyHaven/HDRIs/Morning-Afternoon/small_empty_house_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1337 | Poly Haven / HDRIs / Morning-Afternoon | small_empty_room_3 | PolyHaven/HDRIs/Morning-Afternoon/small_empty_room_3_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1338 | Poly Haven / HDRIs / Morning-Afternoon | small_hangar_01 | PolyHaven/HDRIs/Morning-Afternoon/small_hangar_01_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1339 | Poly Haven / HDRIs / Morning-Afternoon | small_hangar_02 | PolyHaven/HDRIs/Morning-Afternoon/small_hangar_02_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1340 | Poly Haven / HDRIs / Morning-Afternoon | small_harbour_morning | PolyHaven/HDRIs/Morning-Afternoon/small_harbour_morning_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1341 | Poly Haven / HDRIs / Morning-Afternoon | small_workshop | PolyHaven/HDRIs/Morning-Afternoon/small_workshop_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1342 | Poly Haven / HDRIs / Morning-Afternoon | snow_field_2 | PolyHaven/HDRIs/Morning-Afternoon/snow_field_2_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1343 | Poly Haven / HDRIs / Morning-Afternoon | snow_field_2_puresky | PolyHaven/HDRIs/Morning-Afternoon/snow_field_2_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1344 | Poly Haven / HDRIs / Morning-Afternoon | snow_field | PolyHaven/HDRIs/Morning-Afternoon/snow_field_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1345 | Poly Haven / HDRIs / Morning-Afternoon | snow_field_puresky | PolyHaven/HDRIs/Morning-Afternoon/snow_field_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1346 | Poly Haven / HDRIs / Morning-Afternoon | snowy_cemetery | PolyHaven/HDRIs/Morning-Afternoon/snowy_cemetery_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1347 | Poly Haven / HDRIs / Morning-Afternoon | snowy_field | PolyHaven/HDRIs/Morning-Afternoon/snowy_field_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1348 | Poly Haven / HDRIs / Morning-Afternoon | snowy_forest | PolyHaven/HDRIs/Morning-Afternoon/snowy_forest_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1349 | Poly Haven / HDRIs / Morning-Afternoon | snowy_forest_path_01 | PolyHaven/HDRIs/Morning-Afternoon/snowy_forest_path_01_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1350 | Poly Haven / HDRIs / Morning-Afternoon | snowy_forest_path_02 | PolyHaven/HDRIs/Morning-Afternoon/snowy_forest_path_02_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1351 | Poly Haven / HDRIs / Morning-Afternoon | snowy_hillside | PolyHaven/HDRIs/Morning-Afternoon/snowy_hillside_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1352 | Poly Haven / HDRIs / Morning-Afternoon | soliltude | PolyHaven/HDRIs/Morning-Afternoon/soliltude_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1353 | Poly Haven / HDRIs / Morning-Afternoon | solitude_interior | PolyHaven/HDRIs/Morning-Afternoon/solitude_interior_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1354 | Poly Haven / HDRIs / Morning-Afternoon | spaichingen_hill | PolyHaven/HDRIs/Morning-Afternoon/spaichingen_hill_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1355 | Poly Haven / HDRIs / Morning-Afternoon | spiaggia_di_mondello | PolyHaven/HDRIs/Morning-Afternoon/spiaggia_di_mondello_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1356 | Poly Haven / HDRIs / Morning-Afternoon | stadium_exterior | PolyHaven/HDRIs/Morning-Afternoon/stadium_exterior_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1357 | Poly Haven / HDRIs / Morning-Afternoon | stone_alley_02 | PolyHaven/HDRIs/Morning-Afternoon/stone_alley_02_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1358 | Poly Haven / HDRIs / Morning-Afternoon | stone_alley_03 | PolyHaven/HDRIs/Morning-Afternoon/stone_alley_03_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1359 | Poly Haven / HDRIs / Morning-Afternoon | stream | PolyHaven/HDRIs/Morning-Afternoon/stream_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1360 | Poly Haven / HDRIs / Morning-Afternoon | studio_country_hall | PolyHaven/HDRIs/Morning-Afternoon/studio_country_hall_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1361 | Poly Haven / HDRIs / Morning-Afternoon | suburban_field_02 | PolyHaven/HDRIs/Morning-Afternoon/suburban_field_02_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1362 | Poly Haven / HDRIs / Morning-Afternoon | suburban_soccer_park | PolyHaven/HDRIs/Morning-Afternoon/suburban_soccer_park_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1363 | Poly Haven / HDRIs / Morning-Afternoon | summer_stage_02 | PolyHaven/HDRIs/Morning-Afternoon/summer_stage_02_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1364 | Poly Haven / HDRIs / Morning-Afternoon | sundowner_deck | PolyHaven/HDRIs/Morning-Afternoon/sundowner_deck_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1365 | Poly Haven / HDRIs / Morning-Afternoon | sundowner_overlook | PolyHaven/HDRIs/Morning-Afternoon/sundowner_overlook_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1366 | Poly Haven / HDRIs / Morning-Afternoon | syferfontein_18d_clear | PolyHaven/HDRIs/Morning-Afternoon/syferfontein_18d_clear_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1367 | Poly Haven / HDRIs / Morning-Afternoon | syferfontein_18d_clear_puresky | PolyHaven/HDRIs/Morning-Afternoon/syferfontein_18d_clear_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1368 | Poly Haven / HDRIs / Morning-Afternoon | teufelsberg_ground_1 | PolyHaven/HDRIs/Morning-Afternoon/teufelsberg_ground_1_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1369 | Poly Haven / HDRIs / Morning-Afternoon | teufelsberg_ground_2 | PolyHaven/HDRIs/Morning-Afternoon/teufelsberg_ground_2_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1370 | Poly Haven / HDRIs / Morning-Afternoon | teufelsberg_lookout | PolyHaven/HDRIs/Morning-Afternoon/teufelsberg_lookout_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1371 | Poly Haven / HDRIs / Morning-Afternoon | teufelsberg_roof | PolyHaven/HDRIs/Morning-Afternoon/teufelsberg_roof_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1372 | Poly Haven / HDRIs / Morning-Afternoon | thatch_chapel | PolyHaven/HDRIs/Morning-Afternoon/thatch_chapel_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1373 | Poly Haven / HDRIs / Morning-Afternoon | tiber_2 | PolyHaven/HDRIs/Morning-Afternoon/tiber_2_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1374 | Poly Haven / HDRIs / Morning-Afternoon | tiber_island | PolyHaven/HDRIs/Morning-Afternoon/tiber_island_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1375 | Poly Haven / HDRIs / Morning-Afternoon | ticknock_03 | PolyHaven/HDRIs/Morning-Afternoon/ticknock_03_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1376 | Poly Haven / HDRIs / Morning-Afternoon | ticknock_04 | PolyHaven/HDRIs/Morning-Afternoon/ticknock_04_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1377 | Poly Haven / HDRIs / Morning-Afternoon | tief_etz | PolyHaven/HDRIs/Morning-Afternoon/tief_etz_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1378 | Poly Haven / HDRIs / Morning-Afternoon | turning_area | PolyHaven/HDRIs/Morning-Afternoon/turning_area_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1379 | Poly Haven / HDRIs / Morning-Afternoon | ulmer_muenster | PolyHaven/HDRIs/Morning-Afternoon/ulmer_muenster_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1380 | Poly Haven / HDRIs / Morning-Afternoon | unfinished_office | PolyHaven/HDRIs/Morning-Afternoon/unfinished_office_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1381 | Poly Haven / HDRIs / Morning-Afternoon | urban_alley_01 | PolyHaven/HDRIs/Morning-Afternoon/urban_alley_01_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1382 | Poly Haven / HDRIs / Morning-Afternoon | urban_courtyard_02 | PolyHaven/HDRIs/Morning-Afternoon/urban_courtyard_02_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1383 | Poly Haven / HDRIs / Morning-Afternoon | urban_courtyard | PolyHaven/HDRIs/Morning-Afternoon/urban_courtyard_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1384 | Poly Haven / HDRIs / Morning-Afternoon | urban_street_01 | PolyHaven/HDRIs/Morning-Afternoon/urban_street_01_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1385 | Poly Haven / HDRIs / Morning-Afternoon | urban_street_02 | PolyHaven/HDRIs/Morning-Afternoon/urban_street_02_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1386 | Poly Haven / HDRIs / Morning-Afternoon | urban_street_03 | PolyHaven/HDRIs/Morning-Afternoon/urban_street_03_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1387 | Poly Haven / HDRIs / Morning-Afternoon | urban_street_04 | PolyHaven/HDRIs/Morning-Afternoon/urban_street_04_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1388 | Poly Haven / HDRIs / Morning-Afternoon | valley_of_desolation | PolyHaven/HDRIs/Morning-Afternoon/valley_of_desolation_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1389 | Poly Haven / HDRIs / Morning-Afternoon | veranda | PolyHaven/HDRIs/Morning-Afternoon/veranda_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1390 | Poly Haven / HDRIs / Morning-Afternoon | victoria_curve_01 | PolyHaven/HDRIs/Morning-Afternoon/victoria_curve_01_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1391 | Poly Haven / HDRIs / Morning-Afternoon | victoria_curve_02 | PolyHaven/HDRIs/Morning-Afternoon/victoria_curve_02_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1392 | Poly Haven / HDRIs / Morning-Afternoon | voortrekker_interior | PolyHaven/HDRIs/Morning-Afternoon/voortrekker_interior_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1393 | Poly Haven / HDRIs / Morning-Afternoon | warm_reception_dinner | PolyHaven/HDRIs/Morning-Afternoon/warm_reception_dinner_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1394 | Poly Haven / HDRIs / Morning-Afternoon | warm_restaurant | PolyHaven/HDRIs/Morning-Afternoon/warm_restaurant_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1395 | Poly Haven / HDRIs / Morning-Afternoon | waterkloof_farm | PolyHaven/HDRIs/Morning-Afternoon/waterkloof_farm_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1396 | Poly Haven / HDRIs / Morning-Afternoon | white_cliff_top | PolyHaven/HDRIs/Morning-Afternoon/white_cliff_top_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1397 | Poly Haven / HDRIs / Morning-Afternoon | wide_street_02 | PolyHaven/HDRIs/Morning-Afternoon/wide_street_02_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1398 | Poly Haven / HDRIs / Morning-Afternoon | winter_river | PolyHaven/HDRIs/Morning-Afternoon/winter_river_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1399 | Poly Haven / HDRIs / Morning-Afternoon | winter_sky | PolyHaven/HDRIs/Morning-Afternoon/winter_sky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1400 | Poly Haven / HDRIs / Morning-Afternoon | witsand_woolshop | PolyHaven/HDRIs/Morning-Afternoon/witsand_woolshop_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1401 | Poly Haven / HDRIs / Morning-Afternoon | wobbly_bridge | PolyHaven/HDRIs/Morning-Afternoon/wobbly_bridge_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1402 | Poly Haven / HDRIs / Morning-Afternoon | wooden_motel | PolyHaven/HDRIs/Morning-Afternoon/wooden_motel_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1403 | Poly Haven / HDRIs / Morning-Afternoon | woods | PolyHaven/HDRIs/Morning-Afternoon/woods_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1404 | Poly Haven / HDRIs / Morning-Afternoon | wrestling_gym | PolyHaven/HDRIs/Morning-Afternoon/wrestling_gym_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1405 | Poly Haven / HDRIs / Morning-Afternoon | yellow_field | PolyHaven/HDRIs/Morning-Afternoon/yellow_field_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1406 | Poly Haven / HDRIs / Morning-Afternoon | zawiszy_czarnego | PolyHaven/HDRIs/Morning-Afternoon/zawiszy_czarnego_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1407 | Poly Haven / HDRIs / Morning-Afternoon | zhengyang_gate | PolyHaven/HDRIs/Morning-Afternoon/zhengyang_gate_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1408 | Poly Haven / HDRIs / Morning-Afternoon | zwartkops_curve_morning | PolyHaven/HDRIs/Morning-Afternoon/zwartkops_curve_morning_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1409 | Poly Haven / HDRIs / Morning-Afternoon | zwartkops_straight_morning | PolyHaven/HDRIs/Morning-Afternoon/zwartkops_straight_morning_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1410 | Poly Haven / HDRIs / Overcast | aarfontein_dusk | PolyHaven/HDRIs/Overcast/aarfontein_dusk_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1411 | Poly Haven / HDRIs / Overcast | abandoned_construction | PolyHaven/HDRIs/Overcast/abandoned_construction_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1412 | Poly Haven / HDRIs / Overcast | abandoned_garage | PolyHaven/HDRIs/Overcast/abandoned_garage_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1413 | Poly Haven / HDRIs / Overcast | abandoned_greenhouse | PolyHaven/HDRIs/Overcast/abandoned_greenhouse_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1414 | Poly Haven / HDRIs / Overcast | abandoned_slipway | PolyHaven/HDRIs/Overcast/abandoned_slipway_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1415 | Poly Haven / HDRIs / Overcast | abandoned_waterworks | PolyHaven/HDRIs/Overcast/abandoned_waterworks_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1416 | Poly Haven / HDRIs / Overcast | ahornsteig | PolyHaven/HDRIs/Overcast/ahornsteig_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1417 | Poly Haven / HDRIs / Overcast | alte_veste_station | PolyHaven/HDRIs/Overcast/alte_veste_station_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1418 | Poly Haven / HDRIs / Overcast | autumn_crossing | PolyHaven/HDRIs/Overcast/autumn_crossing_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1419 | Poly Haven / HDRIs / Overcast | autumn_forest_02 | PolyHaven/HDRIs/Overcast/autumn_forest_02_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1420 | Poly Haven / HDRIs / Overcast | autumn_forest_03 | PolyHaven/HDRIs/Overcast/autumn_forest_03_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1421 | Poly Haven / HDRIs / Overcast | autumn_hockey | PolyHaven/HDRIs/Overcast/autumn_hockey_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1422 | Poly Haven / HDRIs / Overcast | autumn_road | PolyHaven/HDRIs/Overcast/autumn_road_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1423 | Poly Haven / HDRIs / Overcast | beach_cloudy_bridge | PolyHaven/HDRIs/Overcast/beach_cloudy_bridge_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1424 | Poly Haven / HDRIs / Overcast | beach_parking | PolyHaven/HDRIs/Overcast/beach_parking_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1425 | Poly Haven / HDRIs / Overcast | belfast_open_field | PolyHaven/HDRIs/Overcast/belfast_open_field_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1426 | Poly Haven / HDRIs / Overcast | bethnal_green_entrance | PolyHaven/HDRIs/Overcast/bethnal_green_entrance_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1427 | Poly Haven / HDRIs / Overcast | binnenalster | PolyHaven/HDRIs/Overcast/binnenalster_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1428 | Poly Haven / HDRIs / Overcast | blaubeuren_church_square | PolyHaven/HDRIs/Overcast/blaubeuren_church_square_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1429 | Poly Haven / HDRIs / Overcast | blaubeuren_outskirts | PolyHaven/HDRIs/Overcast/blaubeuren_outskirts_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1430 | Poly Haven / HDRIs / Overcast | bloem_hill_01 | PolyHaven/HDRIs/Overcast/bloem_hill_01_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1431 | Poly Haven / HDRIs / Overcast | bloem_hill_02 | PolyHaven/HDRIs/Overcast/bloem_hill_02_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1432 | Poly Haven / HDRIs / Overcast | bloem_hill_03 | PolyHaven/HDRIs/Overcast/bloem_hill_03_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1433 | Poly Haven / HDRIs / Overcast | braustuble_alley | PolyHaven/HDRIs/Overcast/braustuble_alley_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1434 | Poly Haven / HDRIs / Overcast | cambridge | PolyHaven/HDRIs/Overcast/cambridge_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1435 | Poly Haven / HDRIs / Overcast | cannon | PolyHaven/HDRIs/Overcast/cannon_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1436 | Poly Haven / HDRIs / Overcast | castel_st_angelo_roof | PolyHaven/HDRIs/Overcast/castel_st_angelo_roof_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1437 | Poly Haven / HDRIs / Overcast | cloudy_cliffside_road | PolyHaven/HDRIs/Overcast/cloudy_cliffside_road_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1438 | Poly Haven / HDRIs / Overcast | cloudy_vondelpark | PolyHaven/HDRIs/Overcast/cloudy_vondelpark_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1439 | Poly Haven / HDRIs / Overcast | cobblestone_parish_road | PolyHaven/HDRIs/Overcast/cobblestone_parish_road_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1440 | Poly Haven / HDRIs / Overcast | dalkey_view | PolyHaven/HDRIs/Overcast/dalkey_view_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1441 | Poly Haven / HDRIs / Overcast | dam_bridge | PolyHaven/HDRIs/Overcast/dam_bridge_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1442 | Poly Haven / HDRIs / Overcast | donkin_reserve | PolyHaven/HDRIs/Overcast/donkin_reserve_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1443 | Poly Haven / HDRIs / Overcast | dresden_moat | PolyHaven/HDRIs/Overcast/dresden_moat_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1444 | Poly Haven / HDRIs / Overcast | eilenriede_labyrinth | PolyHaven/HDRIs/Overcast/eilenriede_labyrinth_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1445 | Poly Haven / HDRIs / Overcast | farm_road | PolyHaven/HDRIs/Overcast/farm_road_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1446 | Poly Haven / HDRIs / Overcast | farmland_overcast | PolyHaven/HDRIs/Overcast/farmland_overcast_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1447 | Poly Haven / HDRIs / Overcast | fish_hoek_beach | PolyHaven/HDRIs/Overcast/fish_hoek_beach_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1448 | Poly Haven / HDRIs / Overcast | fort_schanskop_morning | PolyHaven/HDRIs/Overcast/fort_schanskop_morning_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1449 | Poly Haven / HDRIs / Overcast | fouriesburg_mountain_cloudy | PolyHaven/HDRIs/Overcast/fouriesburg_mountain_cloudy_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1450 | Poly Haven / HDRIs / Overcast | glencairn_expressway | PolyHaven/HDRIs/Overcast/glencairn_expressway_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1451 | Poly Haven / HDRIs / Overcast | graffiti_shelter | PolyHaven/HDRIs/Overcast/graffiti_shelter_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1452 | Poly Haven / HDRIs / Overcast | gray_pier | PolyHaven/HDRIs/Overcast/gray_pier_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1453 | Poly Haven / HDRIs / Overcast | greenwich_park_03 | PolyHaven/HDRIs/Overcast/greenwich_park_03_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1454 | Poly Haven / HDRIs / Overcast | hanger_exterior_cloudy | PolyHaven/HDRIs/Overcast/hanger_exterior_cloudy_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1455 | Poly Haven / HDRIs / Overcast | hausdorf_meadow | PolyHaven/HDRIs/Overcast/hausdorf_meadow_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1456 | Poly Haven / HDRIs / Overcast | hochsal_forest | PolyHaven/HDRIs/Overcast/hochsal_forest_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1457 | Poly Haven / HDRIs / Overcast | hotel_rooftop_balcony | PolyHaven/HDRIs/Overcast/hotel_rooftop_balcony_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1458 | Poly Haven / HDRIs / Overcast | killesberg_park | PolyHaven/HDRIs/Overcast/killesberg_park_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1459 | Poly Haven / HDRIs / Overcast | kloetzle_blei | PolyHaven/HDRIs/Overcast/kloetzle_blei_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1460 | Poly Haven / HDRIs / Overcast | kloofendal_misty_morning | PolyHaven/HDRIs/Overcast/kloofendal_misty_morning_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1461 | Poly Haven / HDRIs / Overcast | kloofendal_misty_morning_puresky | PolyHaven/HDRIs/Overcast/kloofendal_misty_morning_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1462 | Poly Haven / HDRIs / Overcast | kloofendal_overcast | PolyHaven/HDRIs/Overcast/kloofendal_overcast_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1463 | Poly Haven / HDRIs / Overcast | kloofendal_overcast_puresky | PolyHaven/HDRIs/Overcast/kloofendal_overcast_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1464 | Poly Haven / HDRIs / Overcast | kloppenheim_01 | PolyHaven/HDRIs/Overcast/kloppenheim_01_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1465 | Poly Haven / HDRIs / Overcast | kloppenheim_01_puresky | PolyHaven/HDRIs/Overcast/kloppenheim_01_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1466 | Poly Haven / HDRIs / Overcast | kloppenheim_04 | PolyHaven/HDRIs/Overcast/kloppenheim_04_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1467 | Poly Haven / HDRIs / Overcast | kloppenheim_07 | PolyHaven/HDRIs/Overcast/kloppenheim_07_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1468 | Poly Haven / HDRIs / Overcast | kloppenheim_07_puresky | PolyHaven/HDRIs/Overcast/kloppenheim_07_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1469 | Poly Haven / HDRIs / Overcast | konzerthaus | PolyHaven/HDRIs/Overcast/konzerthaus_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1470 | Poly Haven / HDRIs / Overcast | lenong_1 | PolyHaven/HDRIs/Overcast/lenong_1_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1471 | Poly Haven / HDRIs / Overcast | lenong_3 | PolyHaven/HDRIs/Overcast/lenong_3_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1472 | Poly Haven / HDRIs / Overcast | limehouse | PolyHaven/HDRIs/Overcast/limehouse_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1473 | Poly Haven / HDRIs / Overcast | lythwood_field | PolyHaven/HDRIs/Overcast/lythwood_field_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1474 | Poly Haven / HDRIs / Overcast | lythwood_lounge | PolyHaven/HDRIs/Overcast/lythwood_lounge_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1475 | Poly Haven / HDRIs / Overcast | lythwood_room | PolyHaven/HDRIs/Overcast/lythwood_room_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1476 | Poly Haven / HDRIs / Overcast | lythwood_terrace | PolyHaven/HDRIs/Overcast/lythwood_terrace_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1477 | Poly Haven / HDRIs / Overcast | missile_launch_facility_02 | PolyHaven/HDRIs/Overcast/missile_launch_facility_02_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1478 | Poly Haven / HDRIs / Overcast | missile_launch_facility_03 | PolyHaven/HDRIs/Overcast/missile_launch_facility_03_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1479 | Poly Haven / HDRIs / Overcast | misty_farm_road | PolyHaven/HDRIs/Overcast/misty_farm_road_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1480 | Poly Haven / HDRIs / Overcast | misty_pines | PolyHaven/HDRIs/Overcast/misty_pines_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1481 | Poly Haven / HDRIs / Overcast | mud_road | PolyHaven/HDRIs/Overcast/mud_road_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1482 | Poly Haven / HDRIs / Overcast | mud_road_puresky | PolyHaven/HDRIs/Overcast/mud_road_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1483 | Poly Haven / HDRIs / Overcast | muddy_autumn_forest | PolyHaven/HDRIs/Overcast/muddy_autumn_forest_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1484 | Poly Haven / HDRIs / Overcast | niederwihl_forest | PolyHaven/HDRIs/Overcast/niederwihl_forest_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1485 | Poly Haven / HDRIs / Overcast | night_bridge | PolyHaven/HDRIs/Overcast/night_bridge_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1486 | Poly Haven / HDRIs / Overcast | nqweba_bridge | PolyHaven/HDRIs/Overcast/nqweba_bridge_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1487 | Poly Haven / HDRIs / Overcast | nqweba_dawn | PolyHaven/HDRIs/Overcast/nqweba_dawn_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1488 | Poly Haven / HDRIs / Overcast | old_quarry_gerlingen | PolyHaven/HDRIs/Overcast/old_quarry_gerlingen_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1489 | Poly Haven / HDRIs / Overcast | ouchy_pier | PolyHaven/HDRIs/Overcast/ouchy_pier_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1490 | Poly Haven / HDRIs / Overcast | overcast_soil_2 | PolyHaven/HDRIs/Overcast/overcast_soil_2_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1491 | Poly Haven / HDRIs / Overcast | overcast_soil | PolyHaven/HDRIs/Overcast/overcast_soil_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1492 | Poly Haven / HDRIs / Overcast | overcast_soil_puresky | PolyHaven/HDRIs/Overcast/overcast_soil_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1493 | Poly Haven / HDRIs / Overcast | paul_lobe_haus | PolyHaven/HDRIs/Overcast/paul_lobe_haus_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1494 | Poly Haven / HDRIs / Overcast | petit_port | PolyHaven/HDRIs/Overcast/petit_port_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1495 | Poly Haven / HDRIs / Overcast | photo_studio_broadway_hall | PolyHaven/HDRIs/Overcast/photo_studio_broadway_hall_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1496 | Poly Haven / HDRIs / Overcast | pine_picnic | PolyHaven/HDRIs/Overcast/pine_picnic_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1497 | Poly Haven / HDRIs / Overcast | plac_wolnosci | PolyHaven/HDRIs/Overcast/plac_wolnosci_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1498 | Poly Haven / HDRIs / Overcast | potsdamer_platz | PolyHaven/HDRIs/Overcast/potsdamer_platz_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1499 | Poly Haven / HDRIs / Overcast | promenade_de_vidy | PolyHaven/HDRIs/Overcast/promenade_de_vidy_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1500 | Poly Haven / HDRIs / Overcast | quadrangle_cloudy | PolyHaven/HDRIs/Overcast/quadrangle_cloudy_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1501 | Poly Haven / HDRIs / Overcast | rathaus | PolyHaven/HDRIs/Overcast/rathaus_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1502 | Poly Haven / HDRIs / Overcast | red_hill_cloudy | PolyHaven/HDRIs/Overcast/red_hill_cloudy_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1503 | Poly Haven / HDRIs / Overcast | reichstag_1 | PolyHaven/HDRIs/Overcast/reichstag_1_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1504 | Poly Haven / HDRIs / Overcast | residential_garden | PolyHaven/HDRIs/Overcast/residential_garden_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1505 | Poly Haven / HDRIs / Overcast | rogland_overcast | PolyHaven/HDRIs/Overcast/rogland_overcast_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1506 | Poly Haven / HDRIs / Overcast | round_platform | PolyHaven/HDRIs/Overcast/round_platform_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1507 | Poly Haven / HDRIs / Overcast | ruckenkreuz | PolyHaven/HDRIs/Overcast/ruckenkreuz_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1508 | Poly Haven / HDRIs / Overcast | rural_graffiti_tower | PolyHaven/HDRIs/Overcast/rural_graffiti_tower_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1509 | Poly Haven / HDRIs / Overcast | schachen_forest | PolyHaven/HDRIs/Overcast/schachen_forest_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1510 | Poly Haven / HDRIs / Overcast | schadowplatz | PolyHaven/HDRIs/Overcast/schadowplatz_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1511 | Poly Haven / HDRIs / Overcast | short_tunnel | PolyHaven/HDRIs/Overcast/short_tunnel_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1512 | Poly Haven / HDRIs / Overcast | shudu_lake | PolyHaven/HDRIs/Overcast/shudu_lake_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1513 | Poly Haven / HDRIs / Overcast | skate_park | PolyHaven/HDRIs/Overcast/skate_park_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1514 | Poly Haven / HDRIs / Overcast | snow_field_2 | PolyHaven/HDRIs/Overcast/snow_field_2_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1515 | Poly Haven / HDRIs / Overcast | snow_field_2_puresky | PolyHaven/HDRIs/Overcast/snow_field_2_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1516 | Poly Haven / HDRIs / Overcast | snow_field | PolyHaven/HDRIs/Overcast/snow_field_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1517 | Poly Haven / HDRIs / Overcast | snow_field_puresky | PolyHaven/HDRIs/Overcast/snow_field_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1518 | Poly Haven / HDRIs / Overcast | snowy_forest | PolyHaven/HDRIs/Overcast/snowy_forest_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1519 | Poly Haven / HDRIs / Overcast | snowy_hillside_02 | PolyHaven/HDRIs/Overcast/snowy_hillside_02_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1520 | Poly Haven / HDRIs / Overcast | snowy_park_01 | PolyHaven/HDRIs/Overcast/snowy_park_01_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1521 | Poly Haven / HDRIs / Overcast | soliltude | PolyHaven/HDRIs/Overcast/soliltude_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1522 | Poly Haven / HDRIs / Overcast | stadium_exterior | PolyHaven/HDRIs/Overcast/stadium_exterior_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1523 | Poly Haven / HDRIs / Overcast | stuttgart_hillside | PolyHaven/HDRIs/Overcast/stuttgart_hillside_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1524 | Poly Haven / HDRIs / Overcast | suburban_field_01 | PolyHaven/HDRIs/Overcast/suburban_field_01_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1525 | Poly Haven / HDRIs / Overcast | suburban_football_field | PolyHaven/HDRIs/Overcast/suburban_football_field_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1526 | Poly Haven / HDRIs / Overcast | suburban_soccer_park | PolyHaven/HDRIs/Overcast/suburban_soccer_park_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1527 | Poly Haven / HDRIs / Overcast | teufelsberg_inner | PolyHaven/HDRIs/Overcast/teufelsberg_inner_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1528 | Poly Haven / HDRIs / Overcast | tiergarten | PolyHaven/HDRIs/Overcast/tiergarten_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1529 | Poly Haven / HDRIs / Overcast | trekker_monument | PolyHaven/HDRIs/Overcast/trekker_monument_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1530 | Poly Haven / HDRIs / Overcast | tucker_wreck | PolyHaven/HDRIs/Overcast/tucker_wreck_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1531 | Poly Haven / HDRIs / Overcast | urban_courtyard_02 | PolyHaven/HDRIs/Overcast/urban_courtyard_02_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1532 | Poly Haven / HDRIs / Overcast | urban_street_01 | PolyHaven/HDRIs/Overcast/urban_street_01_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1533 | Poly Haven / HDRIs / Overcast | urban_street_02 | PolyHaven/HDRIs/Overcast/urban_street_02_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1534 | Poly Haven / HDRIs / Overcast | urban_street_03 | PolyHaven/HDRIs/Overcast/urban_street_03_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1535 | Poly Haven / HDRIs / Overcast | ushaka_dolphin_stadium | PolyHaven/HDRIs/Overcast/ushaka_dolphin_stadium_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1536 | Poly Haven / HDRIs / Overcast | vignaioli | PolyHaven/HDRIs/Overcast/vignaioli_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1537 | Poly Haven / HDRIs / Overcast | waterbuck_trail | PolyHaven/HDRIs/Overcast/waterbuck_trail_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1538 | Poly Haven / HDRIs / Overcast | whipple_creek_regional_park_01 | PolyHaven/HDRIs/Overcast/whipple_creek_regional_park_01_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1539 | Poly Haven / HDRIs / Overcast | whipple_creek_regional_park_04 | PolyHaven/HDRIs/Overcast/whipple_creek_regional_park_04_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1540 | Poly Haven / HDRIs / Overcast | winter_evening | PolyHaven/HDRIs/Overcast/winter_evening_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1541 | Poly Haven / HDRIs / Overcast | xanderklinge | PolyHaven/HDRIs/Overcast/xanderklinge_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1542 | Poly Haven / HDRIs / Overcast | zavelstein | PolyHaven/HDRIs/Overcast/zavelstein_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1543 | Poly Haven / HDRIs / Overcast | zwinger_night | PolyHaven/HDRIs/Overcast/zwinger_night_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1544 | Poly Haven / HDRIs / Partly-Cloudy | aarfontein_dawn_2 | PolyHaven/HDRIs/Partly-Cloudy/aarfontein_dawn_2_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1545 | Poly Haven / HDRIs / Partly-Cloudy | aarfontein_sunrise | PolyHaven/HDRIs/Partly-Cloudy/aarfontein_sunrise_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1546 | Poly Haven / HDRIs / Partly-Cloudy | abandoned_church | PolyHaven/HDRIs/Partly-Cloudy/abandoned_church_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1547 | Poly Haven / HDRIs / Partly-Cloudy | abandoned_hopper_terminal_01 | PolyHaven/HDRIs/Partly-Cloudy/abandoned_hopper_terminal_01_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1548 | Poly Haven / HDRIs / Partly-Cloudy | abandoned_hopper_terminal_03 | PolyHaven/HDRIs/Partly-Cloudy/abandoned_hopper_terminal_03_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1549 | Poly Haven / HDRIs / Partly-Cloudy | abandoned_parking | PolyHaven/HDRIs/Partly-Cloudy/abandoned_parking_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1550 | Poly Haven / HDRIs / Partly-Cloudy | abandoned_tank_farm_01 | PolyHaven/HDRIs/Partly-Cloudy/abandoned_tank_farm_01_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1551 | Poly Haven / HDRIs / Partly-Cloudy | abandoned_tank_farm_02 | PolyHaven/HDRIs/Partly-Cloudy/abandoned_tank_farm_02_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1552 | Poly Haven / HDRIs / Partly-Cloudy | abandoned_tank_farm_03 | PolyHaven/HDRIs/Partly-Cloudy/abandoned_tank_farm_03_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1553 | Poly Haven / HDRIs / Partly-Cloudy | abandoned_tank_farm_04 | PolyHaven/HDRIs/Partly-Cloudy/abandoned_tank_farm_04_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1554 | Poly Haven / HDRIs / Partly-Cloudy | abandoned_tank_farm_05 | PolyHaven/HDRIs/Partly-Cloudy/abandoned_tank_farm_05_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1555 | Poly Haven / HDRIs / Partly-Cloudy | acoustical_shell | PolyHaven/HDRIs/Partly-Cloudy/acoustical_shell_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1556 | Poly Haven / HDRIs / Partly-Cloudy | afrikaans_church_exterior | PolyHaven/HDRIs/Partly-Cloudy/afrikaans_church_exterior_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1557 | Poly Haven / HDRIs / Partly-Cloudy | air_museum_playground | PolyHaven/HDRIs/Partly-Cloudy/air_museum_playground_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1558 | Poly Haven / HDRIs / Partly-Cloudy | aloe_farm_shade_house | PolyHaven/HDRIs/Partly-Cloudy/aloe_farm_shade_house_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1559 | Poly Haven / HDRIs / Partly-Cloudy | alps_field | PolyHaven/HDRIs/Partly-Cloudy/alps_field_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1560 | Poly Haven / HDRIs / Partly-Cloudy | altanka | PolyHaven/HDRIs/Partly-Cloudy/altanka_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1561 | Poly Haven / HDRIs / Partly-Cloudy | amphitheatre_zanzibar_fort | PolyHaven/HDRIs/Partly-Cloudy/amphitheatre_zanzibar_fort_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1562 | Poly Haven / HDRIs / Partly-Cloudy | approaching_storm | PolyHaven/HDRIs/Partly-Cloudy/approaching_storm_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1563 | Poly Haven / HDRIs / Partly-Cloudy | arboretum | PolyHaven/HDRIs/Partly-Cloudy/arboretum_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1564 | Poly Haven / HDRIs / Partly-Cloudy | aristea_wreck | PolyHaven/HDRIs/Partly-Cloudy/aristea_wreck_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1565 | Poly Haven / HDRIs / Partly-Cloudy | aristea_wreck_puresky | PolyHaven/HDRIs/Partly-Cloudy/aristea_wreck_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1566 | Poly Haven / HDRIs / Partly-Cloudy | autumn_ground | PolyHaven/HDRIs/Partly-Cloudy/autumn_ground_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1567 | Poly Haven / HDRIs / Partly-Cloudy | autumn_hill_view | PolyHaven/HDRIs/Partly-Cloudy/autumn_hill_view_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1568 | Poly Haven / HDRIs / Partly-Cloudy | balcony | PolyHaven/HDRIs/Partly-Cloudy/balcony_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1569 | Poly Haven / HDRIs / Partly-Cloudy | ballawley_park | PolyHaven/HDRIs/Partly-Cloudy/ballawley_park_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1570 | Poly Haven / HDRIs / Partly-Cloudy | bambanani_sunset | PolyHaven/HDRIs/Partly-Cloudy/bambanani_sunset_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1571 | Poly Haven / HDRIs / Partly-Cloudy | barnaslingan_01 | PolyHaven/HDRIs/Partly-Cloudy/barnaslingan_01_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1572 | Poly Haven / HDRIs / Partly-Cloudy | barnaslingan_02 | PolyHaven/HDRIs/Partly-Cloudy/barnaslingan_02_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1573 | Poly Haven / HDRIs / Partly-Cloudy | belfast_farmhouse | PolyHaven/HDRIs/Partly-Cloudy/belfast_farmhouse_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1574 | Poly Haven / HDRIs / Partly-Cloudy | belfast_sunset | PolyHaven/HDRIs/Partly-Cloudy/belfast_sunset_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1575 | Poly Haven / HDRIs / Partly-Cloudy | belfast_sunset_puresky | PolyHaven/HDRIs/Partly-Cloudy/belfast_sunset_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1576 | Poly Haven / HDRIs / Partly-Cloudy | bell_park_dawn | PolyHaven/HDRIs/Partly-Cloudy/bell_park_dawn_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1577 | Poly Haven / HDRIs / Partly-Cloudy | bell_park_pier | PolyHaven/HDRIs/Partly-Cloudy/bell_park_pier_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1578 | Poly Haven / HDRIs / Partly-Cloudy | belvedere | PolyHaven/HDRIs/Partly-Cloudy/belvedere_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1579 | Poly Haven / HDRIs / Partly-Cloudy | between_bridges | PolyHaven/HDRIs/Partly-Cloudy/between_bridges_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1580 | Poly Haven / HDRIs / Partly-Cloudy | bismarckturm | PolyHaven/HDRIs/Partly-Cloudy/bismarckturm_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1581 | Poly Haven / HDRIs / Partly-Cloudy | bismarckturm_hillside | PolyHaven/HDRIs/Partly-Cloudy/bismarckturm_hillside_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1582 | Poly Haven / HDRIs / Partly-Cloudy | blau_river | PolyHaven/HDRIs/Partly-Cloudy/blau_river_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1583 | Poly Haven / HDRIs / Partly-Cloudy | blaubeuren_night | PolyHaven/HDRIs/Partly-Cloudy/blaubeuren_night_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1584 | Poly Haven / HDRIs / Partly-Cloudy | bloem_train_track_cloudy | PolyHaven/HDRIs/Partly-Cloudy/bloem_train_track_cloudy_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1585 | Poly Haven / HDRIs / Partly-Cloudy | blouberg_sunrise_1 | PolyHaven/HDRIs/Partly-Cloudy/blouberg_sunrise_1_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1586 | Poly Haven / HDRIs / Partly-Cloudy | blouberg_sunrise_2 | PolyHaven/HDRIs/Partly-Cloudy/blouberg_sunrise_2_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1587 | Poly Haven / HDRIs / Partly-Cloudy | blue_lagoon | PolyHaven/HDRIs/Partly-Cloudy/blue_lagoon_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1588 | Poly Haven / HDRIs / Partly-Cloudy | blue_lagoon_night | PolyHaven/HDRIs/Partly-Cloudy/blue_lagoon_night_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1589 | Poly Haven / HDRIs / Partly-Cloudy | borghese_gardens | PolyHaven/HDRIs/Partly-Cloudy/borghese_gardens_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1590 | Poly Haven / HDRIs / Partly-Cloudy | bryanston_park_sunrise | PolyHaven/HDRIs/Partly-Cloudy/bryanston_park_sunrise_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1591 | Poly Haven / HDRIs / Partly-Cloudy | buikslotermeerplein | PolyHaven/HDRIs/Partly-Cloudy/buikslotermeerplein_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1592 | Poly Haven / HDRIs / Partly-Cloudy | canary_wharf | PolyHaven/HDRIs/Partly-Cloudy/canary_wharf_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1593 | Poly Haven / HDRIs / Partly-Cloudy | cape_hill | PolyHaven/HDRIs/Partly-Cloudy/cape_hill_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1594 | Poly Haven / HDRIs / Partly-Cloudy | cayley_lookout | PolyHaven/HDRIs/Partly-Cloudy/cayley_lookout_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1595 | Poly Haven / HDRIs / Partly-Cloudy | cedar_bridge_2 | PolyHaven/HDRIs/Partly-Cloudy/cedar_bridge_2_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1596 | Poly Haven / HDRIs / Partly-Cloudy | cedar_bridge | PolyHaven/HDRIs/Partly-Cloudy/cedar_bridge_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1597 | Poly Haven / HDRIs / Partly-Cloudy | cedar_bridge_sunset_1 | PolyHaven/HDRIs/Partly-Cloudy/cedar_bridge_sunset_1_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1598 | Poly Haven / HDRIs / Partly-Cloudy | cedar_bridge_sunset_2 | PolyHaven/HDRIs/Partly-Cloudy/cedar_bridge_sunset_2_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1599 | Poly Haven / HDRIs / Partly-Cloudy | champagne_castle_1 | PolyHaven/HDRIs/Partly-Cloudy/champagne_castle_1_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1600 | Poly Haven / HDRIs / Partly-Cloudy | charolettenbrunn_park | PolyHaven/HDRIs/Partly-Cloudy/charolettenbrunn_park_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1601 | Poly Haven / HDRIs / Partly-Cloudy | circus_maximus_1 | PolyHaven/HDRIs/Partly-Cloudy/circus_maximus_1_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1602 | Poly Haven / HDRIs / Partly-Cloudy | citrus_orchard | PolyHaven/HDRIs/Partly-Cloudy/citrus_orchard_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1603 | Poly Haven / HDRIs / Partly-Cloudy | citrus_orchard_puresky | PolyHaven/HDRIs/Partly-Cloudy/citrus_orchard_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1604 | Poly Haven / HDRIs / Partly-Cloudy | citrus_orchard_road | PolyHaven/HDRIs/Partly-Cloudy/citrus_orchard_road_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1605 | Poly Haven / HDRIs / Partly-Cloudy | citrus_orchard_road_puresky | PolyHaven/HDRIs/Partly-Cloudy/citrus_orchard_road_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1606 | Poly Haven / HDRIs / Partly-Cloudy | clarens_midday | PolyHaven/HDRIs/Partly-Cloudy/clarens_midday_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1607 | Poly Haven / HDRIs / Partly-Cloudy | clarens_night_01 | PolyHaven/HDRIs/Partly-Cloudy/clarens_night_01_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1608 | Poly Haven / HDRIs / Partly-Cloudy | clarens_night_02 | PolyHaven/HDRIs/Partly-Cloudy/clarens_night_02_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1609 | Poly Haven / HDRIs / Partly-Cloudy | cloud_layers | PolyHaven/HDRIs/Partly-Cloudy/cloud_layers_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1610 | Poly Haven / HDRIs / Partly-Cloudy | cloudy_netted_nursery | PolyHaven/HDRIs/Partly-Cloudy/cloudy_netted_nursery_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1611 | Poly Haven / HDRIs / Partly-Cloudy | construction_yard | PolyHaven/HDRIs/Partly-Cloudy/construction_yard_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1612 | Poly Haven / HDRIs / Partly-Cloudy | dalkey_view | PolyHaven/HDRIs/Partly-Cloudy/dalkey_view_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1613 | Poly Haven / HDRIs / Partly-Cloudy | dam_road | PolyHaven/HDRIs/Partly-Cloudy/dam_road_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1614 | Poly Haven / HDRIs / Partly-Cloudy | dam_wall | PolyHaven/HDRIs/Partly-Cloudy/dam_wall_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1615 | Poly Haven / HDRIs / Partly-Cloudy | delta_2 | PolyHaven/HDRIs/Partly-Cloudy/delta_2_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1616 | Poly Haven / HDRIs / Partly-Cloudy | derelict_airfield_01 | PolyHaven/HDRIs/Partly-Cloudy/derelict_airfield_01_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1617 | Poly Haven / HDRIs / Partly-Cloudy | derelict_airfield_02 | PolyHaven/HDRIs/Partly-Cloudy/derelict_airfield_02_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1618 | Poly Haven / HDRIs / Partly-Cloudy | derelict_overpass | PolyHaven/HDRIs/Partly-Cloudy/derelict_overpass_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1619 | Poly Haven / HDRIs / Partly-Cloudy | dikhololo_sunset | PolyHaven/HDRIs/Partly-Cloudy/dikhololo_sunset_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1620 | Poly Haven / HDRIs / Partly-Cloudy | dirt_bike_track_01 | PolyHaven/HDRIs/Partly-Cloudy/dirt_bike_track_01_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1621 | Poly Haven / HDRIs / Partly-Cloudy | docklands_01 | PolyHaven/HDRIs/Partly-Cloudy/docklands_01_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1622 | Poly Haven / HDRIs / Partly-Cloudy | drackenstein_quarry | PolyHaven/HDRIs/Partly-Cloudy/drackenstein_quarry_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1623 | Poly Haven / HDRIs / Partly-Cloudy | drackenstein_quarry_puresky | PolyHaven/HDRIs/Partly-Cloudy/drackenstein_quarry_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1624 | Poly Haven / HDRIs / Partly-Cloudy | dresden_square | PolyHaven/HDRIs/Partly-Cloudy/dresden_square_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1625 | Poly Haven / HDRIs / Partly-Cloudy | driving_school | PolyHaven/HDRIs/Partly-Cloudy/driving_school_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1626 | Poly Haven / HDRIs / Partly-Cloudy | dry_cracked_lake | PolyHaven/HDRIs/Partly-Cloudy/dry_cracked_lake_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1627 | Poly Haven / HDRIs / Partly-Cloudy | dry_field | PolyHaven/HDRIs/Partly-Cloudy/dry_field_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1628 | Poly Haven / HDRIs / Partly-Cloudy | dry_hay_field | PolyHaven/HDRIs/Partly-Cloudy/dry_hay_field_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1629 | Poly Haven / HDRIs / Partly-Cloudy | dry_meadow | PolyHaven/HDRIs/Partly-Cloudy/dry_meadow_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1630 | Poly Haven / HDRIs / Partly-Cloudy | dry_orchard_meadow | PolyHaven/HDRIs/Partly-Cloudy/dry_orchard_meadow_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1631 | Poly Haven / HDRIs / Partly-Cloudy | dusseldorf_bridge | PolyHaven/HDRIs/Partly-Cloudy/dusseldorf_bridge_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1632 | Poly Haven / HDRIs / Partly-Cloudy | ehingen_hillside_02 | PolyHaven/HDRIs/Partly-Cloudy/ehingen_hillside_02_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1633 | Poly Haven / HDRIs / Partly-Cloudy | ehingen_hillside | PolyHaven/HDRIs/Partly-Cloudy/ehingen_hillside_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1634 | Poly Haven / HDRIs / Partly-Cloudy | eilenriede_park | PolyHaven/HDRIs/Partly-Cloudy/eilenriede_park_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1635 | Poly Haven / HDRIs / Partly-Cloudy | emmarentia | PolyHaven/HDRIs/Partly-Cloudy/emmarentia_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1636 | Poly Haven / HDRIs / Partly-Cloudy | epping_forest_01 | PolyHaven/HDRIs/Partly-Cloudy/epping_forest_01_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1637 | Poly Haven / HDRIs / Partly-Cloudy | epping_forest_02 | PolyHaven/HDRIs/Partly-Cloudy/epping_forest_02_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1638 | Poly Haven / HDRIs / Partly-Cloudy | etzwihl | PolyHaven/HDRIs/Partly-Cloudy/etzwihl_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1639 | Poly Haven / HDRIs / Partly-Cloudy | evening_field | PolyHaven/HDRIs/Partly-Cloudy/evening_field_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1640 | Poly Haven / HDRIs / Partly-Cloudy | evening_meadow | PolyHaven/HDRIs/Partly-Cloudy/evening_meadow_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1641 | Poly Haven / HDRIs / Partly-Cloudy | evening_museum_courtyard | PolyHaven/HDRIs/Partly-Cloudy/evening_museum_courtyard_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1642 | Poly Haven / HDRIs / Partly-Cloudy | evening_road_01 | PolyHaven/HDRIs/Partly-Cloudy/evening_road_01_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1643 | Poly Haven / HDRIs / Partly-Cloudy | evening_road_01_puresky | PolyHaven/HDRIs/Partly-Cloudy/evening_road_01_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1644 | Poly Haven / HDRIs / Partly-Cloudy | factory_yard | PolyHaven/HDRIs/Partly-Cloudy/factory_yard_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1645 | Poly Haven / HDRIs / Partly-Cloudy | farm_field | PolyHaven/HDRIs/Partly-Cloudy/farm_field_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1646 | Poly Haven / HDRIs / Partly-Cloudy | farm_field_puresky | PolyHaven/HDRIs/Partly-Cloudy/farm_field_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1647 | Poly Haven / HDRIs / Partly-Cloudy | fish_eagle_hill | PolyHaven/HDRIs/Partly-Cloudy/fish_eagle_hill_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1648 | Poly Haven / HDRIs / Partly-Cloudy | flamingo_pan | PolyHaven/HDRIs/Partly-Cloudy/flamingo_pan_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1649 | Poly Haven / HDRIs / Partly-Cloudy | flower_hillside | PolyHaven/HDRIs/Partly-Cloudy/flower_hillside_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1650 | Poly Haven / HDRIs / Partly-Cloudy | forgotten_miniland | PolyHaven/HDRIs/Partly-Cloudy/forgotten_miniland_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1651 | Poly Haven / HDRIs / Partly-Cloudy | fort_schanskop_morning | PolyHaven/HDRIs/Partly-Cloudy/fort_schanskop_morning_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1652 | Poly Haven / HDRIs / Partly-Cloudy | fouriesburg_mountain_lookout | PolyHaven/HDRIs/Partly-Cloudy/fouriesburg_mountain_lookout_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1653 | Poly Haven / HDRIs / Partly-Cloudy | fouriesburg_mountain_midday | PolyHaven/HDRIs/Partly-Cloudy/fouriesburg_mountain_midday_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1654 | Poly Haven / HDRIs / Partly-Cloudy | freight_station | PolyHaven/HDRIs/Partly-Cloudy/freight_station_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1655 | Poly Haven / HDRIs / Partly-Cloudy | furry_clouds | PolyHaven/HDRIs/Partly-Cloudy/furry_clouds_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1656 | Poly Haven / HDRIs / Partly-Cloudy | furstenstein | PolyHaven/HDRIs/Partly-Cloudy/furstenstein_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1657 | Poly Haven / HDRIs / Partly-Cloudy | future_parking | PolyHaven/HDRIs/Partly-Cloudy/future_parking_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1658 | Poly Haven / HDRIs / Partly-Cloudy | gamrig | PolyHaven/HDRIs/Partly-Cloudy/gamrig_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1659 | Poly Haven / HDRIs / Partly-Cloudy | garden_nook | PolyHaven/HDRIs/Partly-Cloudy/garden_nook_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1660 | Poly Haven / HDRIs / Partly-Cloudy | german_town_street | PolyHaven/HDRIs/Partly-Cloudy/german_town_street_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1661 | Poly Haven / HDRIs / Partly-Cloudy | glasshouse_interior | PolyHaven/HDRIs/Partly-Cloudy/glasshouse_interior_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1662 | Poly Haven / HDRIs / Partly-Cloudy | glasshouse_sunset | PolyHaven/HDRIs/Partly-Cloudy/glasshouse_sunset_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1663 | Poly Haven / HDRIs / Partly-Cloudy | goegap_road | PolyHaven/HDRIs/Partly-Cloudy/goegap_road_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1664 | Poly Haven / HDRIs / Partly-Cloudy | golden_gate_hills | PolyHaven/HDRIs/Partly-Cloudy/golden_gate_hills_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1665 | Poly Haven / HDRIs / Partly-Cloudy | grasslands_sunset | PolyHaven/HDRIs/Partly-Cloudy/grasslands_sunset_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1666 | Poly Haven / HDRIs / Partly-Cloudy | graveyard_pathways | PolyHaven/HDRIs/Partly-Cloudy/graveyard_pathways_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1667 | Poly Haven / HDRIs / Partly-Cloudy | green_point_park | PolyHaven/HDRIs/Partly-Cloudy/green_point_park_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1668 | Poly Haven / HDRIs / Partly-Cloudy | greenwich_park | PolyHaven/HDRIs/Partly-Cloudy/greenwich_park_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1669 | Poly Haven / HDRIs / Partly-Cloudy | harties | PolyHaven/HDRIs/Partly-Cloudy/harties_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1670 | Poly Haven / HDRIs / Partly-Cloudy | hay_bales | PolyHaven/HDRIs/Partly-Cloudy/hay_bales_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1671 | Poly Haven / HDRIs / Partly-Cloudy | herkulessaulen | PolyHaven/HDRIs/Partly-Cloudy/herkulessaulen_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1672 | Poly Haven / HDRIs / Partly-Cloudy | hilly_terrain_01 | PolyHaven/HDRIs/Partly-Cloudy/hilly_terrain_01_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1673 | Poly Haven / HDRIs / Partly-Cloudy | hilly_terrain_01_puresky | PolyHaven/HDRIs/Partly-Cloudy/hilly_terrain_01_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1674 | Poly Haven / HDRIs / Partly-Cloudy | horn-koppe_spring | PolyHaven/HDRIs/Partly-Cloudy/horn-koppe_spring_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1675 | Poly Haven / HDRIs / Partly-Cloudy | immenstadter_horn | PolyHaven/HDRIs/Partly-Cloudy/immenstadter_horn_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1676 | Poly Haven / HDRIs / Partly-Cloudy | industrial_sunset_02 | PolyHaven/HDRIs/Partly-Cloudy/industrial_sunset_02_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1677 | Poly Haven / HDRIs / Partly-Cloudy | industrial_sunset_02_puresky | PolyHaven/HDRIs/Partly-Cloudy/industrial_sunset_02_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1678 | Poly Haven / HDRIs / Partly-Cloudy | industrial_sunset | PolyHaven/HDRIs/Partly-Cloudy/industrial_sunset_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1679 | Poly Haven / HDRIs / Partly-Cloudy | industrial_sunset_puresky | PolyHaven/HDRIs/Partly-Cloudy/industrial_sunset_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1680 | Poly Haven / HDRIs / Partly-Cloudy | irish_institute | PolyHaven/HDRIs/Partly-Cloudy/irish_institute_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1681 | Poly Haven / HDRIs / Partly-Cloudy | je_gray_park | PolyHaven/HDRIs/Partly-Cloudy/je_gray_park_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1682 | Poly Haven / HDRIs / Partly-Cloudy | kiara_1_dawn | PolyHaven/HDRIs/Partly-Cloudy/kiara_1_dawn_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1683 | Poly Haven / HDRIs / Partly-Cloudy | kiara_2_sunrise | PolyHaven/HDRIs/Partly-Cloudy/kiara_2_sunrise_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1684 | Poly Haven / HDRIs / Partly-Cloudy | kiara_3_morning | PolyHaven/HDRIs/Partly-Cloudy/kiara_3_morning_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1685 | Poly Haven / HDRIs / Partly-Cloudy | klippad_dawn_1 | PolyHaven/HDRIs/Partly-Cloudy/klippad_dawn_1_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1686 | Poly Haven / HDRIs / Partly-Cloudy | klippad_dawn_2 | PolyHaven/HDRIs/Partly-Cloudy/klippad_dawn_2_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1687 | Poly Haven / HDRIs / Partly-Cloudy | klippad_sunrise_1 | PolyHaven/HDRIs/Partly-Cloudy/klippad_sunrise_1_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1688 | Poly Haven / HDRIs / Partly-Cloudy | klippad_sunrise_2 | PolyHaven/HDRIs/Partly-Cloudy/klippad_sunrise_2_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1689 | Poly Haven / HDRIs / Partly-Cloudy | kloofendal_28d_misty | PolyHaven/HDRIs/Partly-Cloudy/kloofendal_28d_misty_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1690 | Poly Haven / HDRIs / Partly-Cloudy | kloofendal_28d_misty_puresky | PolyHaven/HDRIs/Partly-Cloudy/kloofendal_28d_misty_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1691 | Poly Haven / HDRIs / Partly-Cloudy | kloofendal_38d_partly_cloudy | PolyHaven/HDRIs/Partly-Cloudy/kloofendal_38d_partly_cloudy_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1692 | Poly Haven / HDRIs / Partly-Cloudy | kloofendal_38d_partly_cloudy_puresky | PolyHaven/HDRIs/Partly-Cloudy/kloofendal_38d_partly_cloudy_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1693 | Poly Haven / HDRIs / Partly-Cloudy | kloofendal_43d_clear | PolyHaven/HDRIs/Partly-Cloudy/kloofendal_43d_clear_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1694 | Poly Haven / HDRIs / Partly-Cloudy | kloofendal_43d_clear_puresky | PolyHaven/HDRIs/Partly-Cloudy/kloofendal_43d_clear_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1695 | Poly Haven / HDRIs / Partly-Cloudy | kloofendal_48d_partly_cloudy | PolyHaven/HDRIs/Partly-Cloudy/kloofendal_48d_partly_cloudy_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1696 | Poly Haven / HDRIs / Partly-Cloudy | kloofendal_48d_partly_cloudy_puresky | PolyHaven/HDRIs/Partly-Cloudy/kloofendal_48d_partly_cloudy_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1697 | Poly Haven / HDRIs / Partly-Cloudy | kloppenheim_03 | PolyHaven/HDRIs/Partly-Cloudy/kloppenheim_03_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1698 | Poly Haven / HDRIs / Partly-Cloudy | kloppenheim_03_puresky | PolyHaven/HDRIs/Partly-Cloudy/kloppenheim_03_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1699 | Poly Haven / HDRIs / Partly-Cloudy | kloppenheim_05 | PolyHaven/HDRIs/Partly-Cloudy/kloppenheim_05_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1700 | Poly Haven / HDRIs / Partly-Cloudy | kloppenheim_05_puresky | PolyHaven/HDRIs/Partly-Cloudy/kloppenheim_05_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1701 | Poly Haven / HDRIs / Partly-Cloudy | kloppenheim_06 | PolyHaven/HDRIs/Partly-Cloudy/kloppenheim_06_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1702 | Poly Haven / HDRIs / Partly-Cloudy | kloppenheim_06_puresky | PolyHaven/HDRIs/Partly-Cloudy/kloppenheim_06_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1703 | Poly Haven / HDRIs / Partly-Cloudy | konigsallee | PolyHaven/HDRIs/Partly-Cloudy/konigsallee_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1704 | Poly Haven / HDRIs / Partly-Cloudy | lago_disola | PolyHaven/HDRIs/Partly-Cloudy/lago_disola_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1705 | Poly Haven / HDRIs / Partly-Cloudy | lake_pier | PolyHaven/HDRIs/Partly-Cloudy/lake_pier_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1706 | Poly Haven / HDRIs / Partly-Cloudy | lakes | PolyHaven/HDRIs/Partly-Cloudy/lakes_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1707 | Poly Haven / HDRIs / Partly-Cloudy | laufenurg_church | PolyHaven/HDRIs/Partly-Cloudy/laufenurg_church_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1708 | Poly Haven / HDRIs / Partly-Cloudy | learner_park | PolyHaven/HDRIs/Partly-Cloudy/learner_park_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1709 | Poly Haven / HDRIs / Partly-Cloudy | leibstadt | PolyHaven/HDRIs/Partly-Cloudy/leibstadt_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1710 | Poly Haven / HDRIs / Partly-Cloudy | lilienstein | PolyHaven/HDRIs/Partly-Cloudy/lilienstein_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1711 | Poly Haven / HDRIs / Partly-Cloudy | limpopo_golf_course | PolyHaven/HDRIs/Partly-Cloudy/limpopo_golf_course_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1712 | Poly Haven / HDRIs / Partly-Cloudy | lot_01 | PolyHaven/HDRIs/Partly-Cloudy/lot_01_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1713 | Poly Haven / HDRIs / Partly-Cloudy | lot_02 | PolyHaven/HDRIs/Partly-Cloudy/lot_02_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1714 | Poly Haven / HDRIs / Partly-Cloudy | ludwikowice_farmland | PolyHaven/HDRIs/Partly-Cloudy/ludwikowice_farmland_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1715 | Poly Haven / HDRIs / Partly-Cloudy | lush_dirt_path | PolyHaven/HDRIs/Partly-Cloudy/lush_dirt_path_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1716 | Poly Haven / HDRIs / Partly-Cloudy | malagas_ferry_road | PolyHaven/HDRIs/Partly-Cloudy/malagas_ferry_road_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1717 | Poly Haven / HDRIs / Partly-Cloudy | mall_parking_lot | PolyHaven/HDRIs/Partly-Cloudy/mall_parking_lot_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1718 | Poly Haven / HDRIs / Partly-Cloudy | meadow_2 | PolyHaven/HDRIs/Partly-Cloudy/meadow_2_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1719 | Poly Haven / HDRIs / Partly-Cloudy | meadow | PolyHaven/HDRIs/Partly-Cloudy/meadow_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1720 | Poly Haven / HDRIs / Partly-Cloudy | medieval_cafe | PolyHaven/HDRIs/Partly-Cloudy/medieval_cafe_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1721 | Poly Haven / HDRIs / Partly-Cloudy | minedump_flats | PolyHaven/HDRIs/Partly-Cloudy/minedump_flats_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1722 | Poly Haven / HDRIs / Partly-Cloudy | modern_buildings_2 | PolyHaven/HDRIs/Partly-Cloudy/modern_buildings_2_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1723 | Poly Haven / HDRIs / Partly-Cloudy | modern_buildings | PolyHaven/HDRIs/Partly-Cloudy/modern_buildings_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1724 | Poly Haven / HDRIs / Partly-Cloudy | modern_buildings_night | PolyHaven/HDRIs/Partly-Cloudy/modern_buildings_night_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1725 | Poly Haven / HDRIs / Partly-Cloudy | modern_evening_street | PolyHaven/HDRIs/Partly-Cloudy/modern_evening_street_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1726 | Poly Haven / HDRIs / Partly-Cloudy | monkstown_castle | PolyHaven/HDRIs/Partly-Cloudy/monkstown_castle_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1727 | Poly Haven / HDRIs / Partly-Cloudy | monte_scherbelino | PolyHaven/HDRIs/Partly-Cloudy/monte_scherbelino_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1728 | Poly Haven / HDRIs / Partly-Cloudy | montorfano | PolyHaven/HDRIs/Partly-Cloudy/montorfano_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1729 | Poly Haven / HDRIs / Partly-Cloudy | museum_of_history | PolyHaven/HDRIs/Partly-Cloudy/museum_of_history_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1730 | Poly Haven / HDRIs / Partly-Cloudy | museumplein | PolyHaven/HDRIs/Partly-Cloudy/museumplein_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1731 | Poly Haven / HDRIs / Partly-Cloudy | near_the_river_01 | PolyHaven/HDRIs/Partly-Cloudy/near_the_river_01_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1732 | Poly Haven / HDRIs / Partly-Cloudy | near_the_river_02 | PolyHaven/HDRIs/Partly-Cloudy/near_the_river_02_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1733 | Poly Haven / HDRIs / Partly-Cloudy | neuer_zollhof | PolyHaven/HDRIs/Partly-Cloudy/neuer_zollhof_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1734 | Poly Haven / HDRIs / Partly-Cloudy | neurathen_rock_castle | PolyHaven/HDRIs/Partly-Cloudy/neurathen_rock_castle_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1735 | Poly Haven / HDRIs / Partly-Cloudy | ninomaru_teien | PolyHaven/HDRIs/Partly-Cloudy/ninomaru_teien_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1736 | Poly Haven / HDRIs / Partly-Cloudy | nowhere_road | PolyHaven/HDRIs/Partly-Cloudy/nowhere_road_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1737 | Poly Haven / HDRIs / Partly-Cloudy | oberer_kuhberg | PolyHaven/HDRIs/Partly-Cloudy/oberer_kuhberg_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1738 | Poly Haven / HDRIs / Partly-Cloudy | old_outdoor_theater | PolyHaven/HDRIs/Partly-Cloudy/old_outdoor_theater_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1739 | Poly Haven / HDRIs / Partly-Cloudy | ostrich_road | PolyHaven/HDRIs/Partly-Cloudy/ostrich_road_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1740 | Poly Haven / HDRIs / Partly-Cloudy | ouchy_pier | PolyHaven/HDRIs/Partly-Cloudy/ouchy_pier_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1741 | Poly Haven / HDRIs / Partly-Cloudy | outdoor_umbrellas | PolyHaven/HDRIs/Partly-Cloudy/outdoor_umbrellas_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1742 | Poly Haven / HDRIs / Partly-Cloudy | outdoor_workshop | PolyHaven/HDRIs/Partly-Cloudy/outdoor_workshop_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1743 | Poly Haven / HDRIs / Partly-Cloudy | overcast_industrial_courtyard | PolyHaven/HDRIs/Partly-Cloudy/overcast_industrial_courtyard_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1744 | Poly Haven / HDRIs / Partly-Cloudy | palermo_square | PolyHaven/HDRIs/Partly-Cloudy/palermo_square_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1745 | Poly Haven / HDRIs / Partly-Cloudy | parched_canal | PolyHaven/HDRIs/Partly-Cloudy/parched_canal_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1746 | Poly Haven / HDRIs / Partly-Cloudy | park_music_stage | PolyHaven/HDRIs/Partly-Cloudy/park_music_stage_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1747 | Poly Haven / HDRIs / Partly-Cloudy | pedestrian_overpass | PolyHaven/HDRIs/Partly-Cloudy/pedestrian_overpass_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1748 | Poly Haven / HDRIs / Partly-Cloudy | piazza_bologni | PolyHaven/HDRIs/Partly-Cloudy/piazza_bologni_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1749 | Poly Haven / HDRIs / Partly-Cloudy | piazza_san_marco | PolyHaven/HDRIs/Partly-Cloudy/piazza_san_marco_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1750 | Poly Haven / HDRIs / Partly-Cloudy | pink_sunrise | PolyHaven/HDRIs/Partly-Cloudy/pink_sunrise_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1751 | Poly Haven / HDRIs / Partly-Cloudy | pisztyk | PolyHaven/HDRIs/Partly-Cloudy/pisztyk_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1752 | Poly Haven / HDRIs / Partly-Cloudy | pond_bridge_night | PolyHaven/HDRIs/Partly-Cloudy/pond_bridge_night_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1753 | Poly Haven / HDRIs / Partly-Cloudy | pool | PolyHaven/HDRIs/Partly-Cloudy/pool_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1754 | Poly Haven / HDRIs / Partly-Cloudy | poolbeg | PolyHaven/HDRIs/Partly-Cloudy/poolbeg_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1755 | Poly Haven / HDRIs / Partly-Cloudy | portland_landing_pad | PolyHaven/HDRIs/Partly-Cloudy/portland_landing_pad_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1756 | Poly Haven / HDRIs / Partly-Cloudy | preller_drive | PolyHaven/HDRIs/Partly-Cloudy/preller_drive_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1757 | Poly Haven / HDRIs / Partly-Cloudy | pretoria_gardens | PolyHaven/HDRIs/Partly-Cloudy/pretoria_gardens_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1758 | Poly Haven / HDRIs / Partly-Cloudy | pretville_street | PolyHaven/HDRIs/Partly-Cloudy/pretville_street_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1759 | Poly Haven / HDRIs / Partly-Cloudy | quadrangle_cloudy | PolyHaven/HDRIs/Partly-Cloudy/quadrangle_cloudy_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1760 | Poly Haven / HDRIs / Partly-Cloudy | quadrangle_sunny | PolyHaven/HDRIs/Partly-Cloudy/quadrangle_sunny_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1761 | Poly Haven / HDRIs / Partly-Cloudy | quarry_02 | PolyHaven/HDRIs/Partly-Cloudy/quarry_02_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1762 | Poly Haven / HDRIs / Partly-Cloudy | quarry_03 | PolyHaven/HDRIs/Partly-Cloudy/quarry_03_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1763 | Poly Haven / HDRIs / Partly-Cloudy | quarry_04 | PolyHaven/HDRIs/Partly-Cloudy/quarry_04_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1764 | Poly Haven / HDRIs / Partly-Cloudy | quarry_04_puresky | PolyHaven/HDRIs/Partly-Cloudy/quarry_04_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1765 | Poly Haven / HDRIs / Partly-Cloudy | quarry_cloudy | PolyHaven/HDRIs/Partly-Cloudy/quarry_cloudy_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1766 | Poly Haven / HDRIs / Partly-Cloudy | quattro_canti | PolyHaven/HDRIs/Partly-Cloudy/quattro_canti_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1767 | Poly Haven / HDRIs / Partly-Cloudy | qwantani_dusk_1 | PolyHaven/HDRIs/Partly-Cloudy/qwantani_dusk_1_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1768 | Poly Haven / HDRIs / Partly-Cloudy | qwantani_dusk_1_puresky | PolyHaven/HDRIs/Partly-Cloudy/qwantani_dusk_1_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1769 | Poly Haven / HDRIs / Partly-Cloudy | qwantani_dusk_2 | PolyHaven/HDRIs/Partly-Cloudy/qwantani_dusk_2_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1770 | Poly Haven / HDRIs / Partly-Cloudy | qwantani_dusk_2_puresky | PolyHaven/HDRIs/Partly-Cloudy/qwantani_dusk_2_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1771 | Poly Haven / HDRIs / Partly-Cloudy | qwantani_sunset | PolyHaven/HDRIs/Partly-Cloudy/qwantani_sunset_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1772 | Poly Haven / HDRIs / Partly-Cloudy | qwantani_sunset_puresky | PolyHaven/HDRIs/Partly-Cloudy/qwantani_sunset_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1773 | Poly Haven / HDRIs / Partly-Cloudy | red_hill_curve | PolyHaven/HDRIs/Partly-Cloudy/red_hill_curve_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1774 | Poly Haven / HDRIs / Partly-Cloudy | red_hill_straight | PolyHaven/HDRIs/Partly-Cloudy/red_hill_straight_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1775 | Poly Haven / HDRIs / Partly-Cloudy | resting_place | PolyHaven/HDRIs/Partly-Cloudy/resting_place_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1776 | Poly Haven / HDRIs / Partly-Cloudy | rhodes_memorial | PolyHaven/HDRIs/Partly-Cloudy/rhodes_memorial_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1777 | Poly Haven / HDRIs / Partly-Cloudy | river_rocks | PolyHaven/HDRIs/Partly-Cloudy/river_rocks_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1778 | Poly Haven / HDRIs / Partly-Cloudy | rocky_ridge | PolyHaven/HDRIs/Partly-Cloudy/rocky_ridge_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1779 | Poly Haven / HDRIs / Partly-Cloudy | rocky_ridge_puresky | PolyHaven/HDRIs/Partly-Cloudy/rocky_ridge_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1780 | Poly Haven / HDRIs / Partly-Cloudy | rogland_moonlit_night | PolyHaven/HDRIs/Partly-Cloudy/rogland_moonlit_night_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1781 | Poly Haven / HDRIs / Partly-Cloudy | roof_garden | PolyHaven/HDRIs/Partly-Cloudy/roof_garden_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1782 | Poly Haven / HDRIs / Partly-Cloudy | rooftop_day | PolyHaven/HDRIs/Partly-Cloudy/rooftop_day_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1783 | Poly Haven / HDRIs / Partly-Cloudy | rooftop_night | PolyHaven/HDRIs/Partly-Cloudy/rooftop_night_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1784 | Poly Haven / HDRIs / Partly-Cloudy | rosendal_plains_1 | PolyHaven/HDRIs/Partly-Cloudy/rosendal_plains_1_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1785 | Poly Haven / HDRIs / Partly-Cloudy | rosendal_plains_2 | PolyHaven/HDRIs/Partly-Cloudy/rosendal_plains_2_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1786 | Poly Haven / HDRIs / Partly-Cloudy | rural_asphalt_road | PolyHaven/HDRIs/Partly-Cloudy/rural_asphalt_road_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1787 | Poly Haven / HDRIs / Partly-Cloudy | rural_evening_road | PolyHaven/HDRIs/Partly-Cloudy/rural_evening_road_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1788 | Poly Haven / HDRIs / Partly-Cloudy | rural_landscape | PolyHaven/HDRIs/Partly-Cloudy/rural_landscape_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1789 | Poly Haven / HDRIs / Partly-Cloudy | rural_winter_roadside | PolyHaven/HDRIs/Partly-Cloudy/rural_winter_roadside_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1790 | Poly Haven / HDRIs / Partly-Cloudy | rustig_koppie | PolyHaven/HDRIs/Partly-Cloudy/rustig_koppie_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1791 | Poly Haven / HDRIs / Partly-Cloudy | rustig_koppie_puresky | PolyHaven/HDRIs/Partly-Cloudy/rustig_koppie_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1792 | Poly Haven / HDRIs / Partly-Cloudy | sandsloot | PolyHaven/HDRIs/Partly-Cloudy/sandsloot_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1793 | Poly Haven / HDRIs / Partly-Cloudy | scythian_tombs_2 | PolyHaven/HDRIs/Partly-Cloudy/scythian_tombs_2_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1794 | Poly Haven / HDRIs / Partly-Cloudy | scythian_tombs | PolyHaven/HDRIs/Partly-Cloudy/scythian_tombs_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1795 | Poly Haven / HDRIs / Partly-Cloudy | scythian_tombs_puresky | PolyHaven/HDRIs/Partly-Cloudy/scythian_tombs_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1796 | Poly Haven / HDRIs / Partly-Cloudy | secluded_beach | PolyHaven/HDRIs/Partly-Cloudy/secluded_beach_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1797 | Poly Haven / HDRIs / Partly-Cloudy | shanghai_bund | PolyHaven/HDRIs/Partly-Cloudy/shanghai_bund_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1798 | Poly Haven / HDRIs / Partly-Cloudy | signal_hill_sunrise | PolyHaven/HDRIs/Partly-Cloudy/signal_hill_sunrise_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1799 | Poly Haven / HDRIs / Partly-Cloudy | simons_town_harbour | PolyHaven/HDRIs/Partly-Cloudy/simons_town_harbour_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1800 | Poly Haven / HDRIs / Partly-Cloudy | simons_town_rocks | PolyHaven/HDRIs/Partly-Cloudy/simons_town_rocks_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1801 | Poly Haven / HDRIs / Partly-Cloudy | skidpan | PolyHaven/HDRIs/Partly-Cloudy/skidpan_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1802 | Poly Haven / HDRIs / Partly-Cloudy | small_cathedral_02 | PolyHaven/HDRIs/Partly-Cloudy/small_cathedral_02_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1803 | Poly Haven / HDRIs / Partly-Cloudy | small_harbor_01 | PolyHaven/HDRIs/Partly-Cloudy/small_harbor_01_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1804 | Poly Haven / HDRIs / Partly-Cloudy | small_harbor_02 | PolyHaven/HDRIs/Partly-Cloudy/small_harbor_02_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1805 | Poly Haven / HDRIs / Partly-Cloudy | small_rural_road | PolyHaven/HDRIs/Partly-Cloudy/small_rural_road_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1806 | Poly Haven / HDRIs / Partly-Cloudy | smelting_tower_01 | PolyHaven/HDRIs/Partly-Cloudy/smelting_tower_01_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1807 | Poly Haven / HDRIs / Partly-Cloudy | smelting_tower_02 | PolyHaven/HDRIs/Partly-Cloudy/smelting_tower_02_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1808 | Poly Haven / HDRIs / Partly-Cloudy | snowy_field | PolyHaven/HDRIs/Partly-Cloudy/snowy_field_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1809 | Poly Haven / HDRIs / Partly-Cloudy | snowy_hillside | PolyHaven/HDRIs/Partly-Cloudy/snowy_hillside_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1810 | Poly Haven / HDRIs / Partly-Cloudy | solitude_night | PolyHaven/HDRIs/Partly-Cloudy/solitude_night_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1811 | Poly Haven / HDRIs / Partly-Cloudy | spaichingen_hill | PolyHaven/HDRIs/Partly-Cloudy/spaichingen_hill_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1812 | Poly Haven / HDRIs / Partly-Cloudy | st_peters_square_night | PolyHaven/HDRIs/Partly-Cloudy/st_peters_square_night_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1813 | Poly Haven / HDRIs / Partly-Cloudy | stadium_exterior | PolyHaven/HDRIs/Partly-Cloudy/stadium_exterior_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1814 | Poly Haven / HDRIs / Partly-Cloudy | sterkspruit_falls | PolyHaven/HDRIs/Partly-Cloudy/sterkspruit_falls_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1815 | Poly Haven / HDRIs / Partly-Cloudy | stone_alley | PolyHaven/HDRIs/Partly-Cloudy/stone_alley_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1816 | Poly Haven / HDRIs / Partly-Cloudy | stone_pines | PolyHaven/HDRIs/Partly-Cloudy/stone_pines_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1817 | Poly Haven / HDRIs / Partly-Cloudy | straw_rolls_field_01 | PolyHaven/HDRIs/Partly-Cloudy/straw_rolls_field_01_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1818 | Poly Haven / HDRIs / Partly-Cloudy | street_lamp | PolyHaven/HDRIs/Partly-Cloudy/street_lamp_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1819 | Poly Haven / HDRIs / Partly-Cloudy | stuttgart_suburbs | PolyHaven/HDRIs/Partly-Cloudy/stuttgart_suburbs_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1820 | Poly Haven / HDRIs / Partly-Cloudy | suburban_field_02 | PolyHaven/HDRIs/Partly-Cloudy/suburban_field_02_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1821 | Poly Haven / HDRIs / Partly-Cloudy | sunflowers | PolyHaven/HDRIs/Partly-Cloudy/sunflowers_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1822 | Poly Haven / HDRIs / Partly-Cloudy | sunflowers_puresky | PolyHaven/HDRIs/Partly-Cloudy/sunflowers_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1823 | Poly Haven / HDRIs / Partly-Cloudy | sunny_country_road | PolyHaven/HDRIs/Partly-Cloudy/sunny_country_road_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1824 | Poly Haven / HDRIs / Partly-Cloudy | sunny_rose_garden | PolyHaven/HDRIs/Partly-Cloudy/sunny_rose_garden_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1825 | Poly Haven / HDRIs / Partly-Cloudy | sunny_vondelpark | PolyHaven/HDRIs/Partly-Cloudy/sunny_vondelpark_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1826 | Poly Haven / HDRIs / Partly-Cloudy | sunset_forest | PolyHaven/HDRIs/Partly-Cloudy/sunset_forest_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1827 | Poly Haven / HDRIs / Partly-Cloudy | sunset_in_the_chalk_quarry | PolyHaven/HDRIs/Partly-Cloudy/sunset_in_the_chalk_quarry_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1828 | Poly Haven / HDRIs / Partly-Cloudy | sunset_jhbcentral | PolyHaven/HDRIs/Partly-Cloudy/sunset_jhbcentral_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1829 | Poly Haven / HDRIs / Partly-Cloudy | sunset_meadow_path | PolyHaven/HDRIs/Partly-Cloudy/sunset_meadow_path_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1830 | Poly Haven / HDRIs / Partly-Cloudy | symmetrical_garden_02 | PolyHaven/HDRIs/Partly-Cloudy/symmetrical_garden_02_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1831 | Poly Haven / HDRIs / Partly-Cloudy | symmetrical_garden | PolyHaven/HDRIs/Partly-Cloudy/symmetrical_garden_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1832 | Poly Haven / HDRIs / Partly-Cloudy | table_mountain_1 | PolyHaven/HDRIs/Partly-Cloudy/table_mountain_1_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1833 | Poly Haven / HDRIs / Partly-Cloudy | table_mountain_1_puresky | PolyHaven/HDRIs/Partly-Cloudy/table_mountain_1_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1834 | Poly Haven / HDRIs / Partly-Cloudy | table_mountain_2 | PolyHaven/HDRIs/Partly-Cloudy/table_mountain_2_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1835 | Poly Haven / HDRIs / Partly-Cloudy | table_mountain_2_puresky | PolyHaven/HDRIs/Partly-Cloudy/table_mountain_2_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1836 | Poly Haven / HDRIs / Partly-Cloudy | tears_of_steel_bridge | PolyHaven/HDRIs/Partly-Cloudy/tears_of_steel_bridge_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1837 | Poly Haven / HDRIs / Partly-Cloudy | teatro_massimo | PolyHaven/HDRIs/Partly-Cloudy/teatro_massimo_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1838 | Poly Haven / HDRIs / Partly-Cloudy | teufelsberg_ground_1 | PolyHaven/HDRIs/Partly-Cloudy/teufelsberg_ground_1_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1839 | Poly Haven / HDRIs / Partly-Cloudy | teufelsberg_ground_2 | PolyHaven/HDRIs/Partly-Cloudy/teufelsberg_ground_2_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1840 | Poly Haven / HDRIs / Partly-Cloudy | teufelsberg_lookout | PolyHaven/HDRIs/Partly-Cloudy/teufelsberg_lookout_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1841 | Poly Haven / HDRIs / Partly-Cloudy | teufelsberg_roof | PolyHaven/HDRIs/Partly-Cloudy/teufelsberg_roof_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1842 | Poly Haven / HDRIs / Partly-Cloudy | the_lost_city | PolyHaven/HDRIs/Partly-Cloudy/the_lost_city_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1843 | Poly Haven / HDRIs / Partly-Cloudy | the_sky_is_on_fire | PolyHaven/HDRIs/Partly-Cloudy/the_sky_is_on_fire_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1844 | Poly Haven / HDRIs / Partly-Cloudy | tiber_2 | PolyHaven/HDRIs/Partly-Cloudy/tiber_2_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1845 | Poly Haven / HDRIs / Partly-Cloudy | tiber_island | PolyHaven/HDRIs/Partly-Cloudy/tiber_island_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1846 | Poly Haven / HDRIs / Partly-Cloudy | ticknock_03 | PolyHaven/HDRIs/Partly-Cloudy/ticknock_03_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1847 | Poly Haven / HDRIs / Partly-Cloudy | ticknock_04 | PolyHaven/HDRIs/Partly-Cloudy/ticknock_04_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1848 | Poly Haven / HDRIs / Partly-Cloudy | tree_lined_driveway | PolyHaven/HDRIs/Partly-Cloudy/tree_lined_driveway_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1849 | Poly Haven / HDRIs / Partly-Cloudy | treetop_balcony | PolyHaven/HDRIs/Partly-Cloudy/treetop_balcony_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1850 | Poly Haven / HDRIs / Partly-Cloudy | turning_area | PolyHaven/HDRIs/Partly-Cloudy/turning_area_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1851 | Poly Haven / HDRIs / Partly-Cloudy | twilight_sunset | PolyHaven/HDRIs/Partly-Cloudy/twilight_sunset_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1852 | Poly Haven / HDRIs / Partly-Cloudy | umhlanga_sunrise | PolyHaven/HDRIs/Partly-Cloudy/umhlanga_sunrise_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1853 | Poly Haven / HDRIs / Partly-Cloudy | under_bridge | PolyHaven/HDRIs/Partly-Cloudy/under_bridge_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1854 | Poly Haven / HDRIs / Partly-Cloudy | urban_courtyard | PolyHaven/HDRIs/Partly-Cloudy/urban_courtyard_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1855 | Poly Haven / HDRIs / Partly-Cloudy | urban_street_04 | PolyHaven/HDRIs/Partly-Cloudy/urban_street_04_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1856 | Poly Haven / HDRIs / Partly-Cloudy | venice_dawn_1 | PolyHaven/HDRIs/Partly-Cloudy/venice_dawn_1_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1857 | Poly Haven / HDRIs / Partly-Cloudy | victoria_curve_01 | PolyHaven/HDRIs/Partly-Cloudy/victoria_curve_01_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1858 | Poly Haven / HDRIs / Partly-Cloudy | victoria_curve_02 | PolyHaven/HDRIs/Partly-Cloudy/victoria_curve_02_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1859 | Poly Haven / HDRIs / Partly-Cloudy | victoria_sunset | PolyHaven/HDRIs/Partly-Cloudy/victoria_sunset_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1860 | Poly Haven / HDRIs / Partly-Cloudy | vignaioli_night | PolyHaven/HDRIs/Partly-Cloudy/vignaioli_night_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1861 | Poly Haven / HDRIs / Partly-Cloudy | wasteland_clouds | PolyHaven/HDRIs/Partly-Cloudy/wasteland_clouds_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1862 | Poly Haven / HDRIs / Partly-Cloudy | wasteland_clouds_puresky | PolyHaven/HDRIs/Partly-Cloudy/wasteland_clouds_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1863 | Poly Haven / HDRIs / Partly-Cloudy | waterkloof_farm | PolyHaven/HDRIs/Partly-Cloudy/waterkloof_farm_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1864 | Poly Haven / HDRIs / Partly-Cloudy | white_cliff_top | PolyHaven/HDRIs/Partly-Cloudy/white_cliff_top_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1865 | Poly Haven / HDRIs / Partly-Cloudy | winter_lake_01 | PolyHaven/HDRIs/Partly-Cloudy/winter_lake_01_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1866 | Poly Haven / HDRIs / Partly-Cloudy | winter_orchard | PolyHaven/HDRIs/Partly-Cloudy/winter_orchard_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1867 | Poly Haven / HDRIs / Partly-Cloudy | winter_river | PolyHaven/HDRIs/Partly-Cloudy/winter_river_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1868 | Poly Haven / HDRIs / Partly-Cloudy | yellow_field | PolyHaven/HDRIs/Partly-Cloudy/yellow_field_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1869 | Poly Haven / HDRIs / Partly-Cloudy | zawiszy_czarnego | PolyHaven/HDRIs/Partly-Cloudy/zawiszy_czarnego_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1870 | Poly Haven / HDRIs / Sunrise-Sunset | aarfontein_dawn_2 | PolyHaven/HDRIs/Sunrise-Sunset/aarfontein_dawn_2_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1871 | Poly Haven / HDRIs / Sunrise-Sunset | aarfontein_dawn | PolyHaven/HDRIs/Sunrise-Sunset/aarfontein_dawn_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1872 | Poly Haven / HDRIs / Sunrise-Sunset | aarfontein_dusk | PolyHaven/HDRIs/Sunrise-Sunset/aarfontein_dusk_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1873 | Poly Haven / HDRIs / Sunrise-Sunset | aarfontein_pan | PolyHaven/HDRIs/Sunrise-Sunset/aarfontein_pan_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1874 | Poly Haven / HDRIs / Sunrise-Sunset | aarfontein_sunrise | PolyHaven/HDRIs/Sunrise-Sunset/aarfontein_sunrise_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1875 | Poly Haven / HDRIs / Sunrise-Sunset | abandoned_tank_farm_05 | PolyHaven/HDRIs/Sunrise-Sunset/abandoned_tank_farm_05_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1876 | Poly Haven / HDRIs / Sunrise-Sunset | abandoned_tiled_room | PolyHaven/HDRIs/Sunrise-Sunset/abandoned_tiled_room_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1877 | Poly Haven / HDRIs / Sunrise-Sunset | aft_lounge | PolyHaven/HDRIs/Sunrise-Sunset/aft_lounge_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1878 | Poly Haven / HDRIs / Sunrise-Sunset | altanka | PolyHaven/HDRIs/Sunrise-Sunset/altanka_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1879 | Poly Haven / HDRIs / Sunrise-Sunset | arboretum | PolyHaven/HDRIs/Sunrise-Sunset/arboretum_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1880 | Poly Haven / HDRIs / Sunrise-Sunset | autumn_forest_04 | PolyHaven/HDRIs/Sunrise-Sunset/autumn_forest_04_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1881 | Poly Haven / HDRIs / Sunrise-Sunset | aviation_museum | PolyHaven/HDRIs/Sunrise-Sunset/aviation_museum_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1882 | Poly Haven / HDRIs / Sunrise-Sunset | bambanani_sunset | PolyHaven/HDRIs/Sunrise-Sunset/bambanani_sunset_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1883 | Poly Haven / HDRIs / Sunrise-Sunset | beach_parking | PolyHaven/HDRIs/Sunrise-Sunset/beach_parking_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1884 | Poly Haven / HDRIs / Sunrise-Sunset | belfast_sunset | PolyHaven/HDRIs/Sunrise-Sunset/belfast_sunset_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1885 | Poly Haven / HDRIs / Sunrise-Sunset | belfast_sunset_puresky | PolyHaven/HDRIs/Sunrise-Sunset/belfast_sunset_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1886 | Poly Haven / HDRIs / Sunrise-Sunset | bell_park_dawn | PolyHaven/HDRIs/Sunrise-Sunset/bell_park_dawn_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1887 | Poly Haven / HDRIs / Sunrise-Sunset | bell_park_pier | PolyHaven/HDRIs/Sunrise-Sunset/bell_park_pier_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1888 | Poly Haven / HDRIs / Sunrise-Sunset | between_bridges | PolyHaven/HDRIs/Sunrise-Sunset/between_bridges_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1889 | Poly Haven / HDRIs / Sunrise-Sunset | birchwood | PolyHaven/HDRIs/Sunrise-Sunset/birchwood_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1890 | Poly Haven / HDRIs / Sunrise-Sunset | bismarckturm | PolyHaven/HDRIs/Sunrise-Sunset/bismarckturm_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1891 | Poly Haven / HDRIs / Sunrise-Sunset | bismarckturm_hillside | PolyHaven/HDRIs/Sunrise-Sunset/bismarckturm_hillside_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1892 | Poly Haven / HDRIs / Sunrise-Sunset | bloem_field_sunrise | PolyHaven/HDRIs/Sunrise-Sunset/bloem_field_sunrise_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1893 | Poly Haven / HDRIs / Sunrise-Sunset | blouberg_sunrise_1 | PolyHaven/HDRIs/Sunrise-Sunset/blouberg_sunrise_1_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1894 | Poly Haven / HDRIs / Sunrise-Sunset | blouberg_sunrise_2 | PolyHaven/HDRIs/Sunrise-Sunset/blouberg_sunrise_2_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1895 | Poly Haven / HDRIs / Sunrise-Sunset | bryanston_park_sunrise | PolyHaven/HDRIs/Sunrise-Sunset/bryanston_park_sunrise_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1896 | Poly Haven / HDRIs / Sunrise-Sunset | camdeboo_road | PolyHaven/HDRIs/Sunrise-Sunset/camdeboo_road_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1897 | Poly Haven / HDRIs / Sunrise-Sunset | cape_hill | PolyHaven/HDRIs/Sunrise-Sunset/cape_hill_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1898 | Poly Haven / HDRIs / Sunrise-Sunset | cayley_interior | PolyHaven/HDRIs/Sunrise-Sunset/cayley_interior_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1899 | Poly Haven / HDRIs / Sunrise-Sunset | cedar_bridge_sunset_1 | PolyHaven/HDRIs/Sunrise-Sunset/cedar_bridge_sunset_1_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1900 | Poly Haven / HDRIs / Sunrise-Sunset | cedar_bridge_sunset_2 | PolyHaven/HDRIs/Sunrise-Sunset/cedar_bridge_sunset_2_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1901 | Poly Haven / HDRIs / Sunrise-Sunset | champagne_castle_1 | PolyHaven/HDRIs/Sunrise-Sunset/champagne_castle_1_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1902 | Poly Haven / HDRIs / Sunrise-Sunset | citrus_orchard | PolyHaven/HDRIs/Sunrise-Sunset/citrus_orchard_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1903 | Poly Haven / HDRIs / Sunrise-Sunset | citrus_orchard_puresky | PolyHaven/HDRIs/Sunrise-Sunset/citrus_orchard_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1904 | Poly Haven / HDRIs / Sunrise-Sunset | citrus_orchard_road | PolyHaven/HDRIs/Sunrise-Sunset/citrus_orchard_road_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1905 | Poly Haven / HDRIs / Sunrise-Sunset | citrus_orchard_road_puresky | PolyHaven/HDRIs/Sunrise-Sunset/citrus_orchard_road_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1906 | Poly Haven / HDRIs / Sunrise-Sunset | dam_road | PolyHaven/HDRIs/Sunrise-Sunset/dam_road_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1907 | Poly Haven / HDRIs / Sunrise-Sunset | dark_autumn_forest | PolyHaven/HDRIs/Sunrise-Sunset/dark_autumn_forest_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1908 | Poly Haven / HDRIs / Sunrise-Sunset | dikhololo_sunset | PolyHaven/HDRIs/Sunrise-Sunset/dikhololo_sunset_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1909 | Poly Haven / HDRIs / Sunrise-Sunset | drackenstein_quarry | PolyHaven/HDRIs/Sunrise-Sunset/drackenstein_quarry_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1910 | Poly Haven / HDRIs / Sunrise-Sunset | drackenstein_quarry_puresky | PolyHaven/HDRIs/Sunrise-Sunset/drackenstein_quarry_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1911 | Poly Haven / HDRIs / Sunrise-Sunset | dusseldorf_bridge | PolyHaven/HDRIs/Sunrise-Sunset/dusseldorf_bridge_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1912 | Poly Haven / HDRIs / Sunrise-Sunset | ehingen_hillside | PolyHaven/HDRIs/Sunrise-Sunset/ehingen_hillside_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1913 | Poly Haven / HDRIs / Sunrise-Sunset | eilenriede_park | PolyHaven/HDRIs/Sunrise-Sunset/eilenriede_park_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1914 | Poly Haven / HDRIs / Sunrise-Sunset | etzwihl | PolyHaven/HDRIs/Sunrise-Sunset/etzwihl_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1915 | Poly Haven / HDRIs / Sunrise-Sunset | evening_field | PolyHaven/HDRIs/Sunrise-Sunset/evening_field_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1916 | Poly Haven / HDRIs / Sunrise-Sunset | evening_road_01 | PolyHaven/HDRIs/Sunrise-Sunset/evening_road_01_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1917 | Poly Haven / HDRIs / Sunrise-Sunset | evening_road_01_puresky | PolyHaven/HDRIs/Sunrise-Sunset/evening_road_01_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1918 | Poly Haven / HDRIs / Sunrise-Sunset | farm_sunset | PolyHaven/HDRIs/Sunrise-Sunset/farm_sunset_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1919 | Poly Haven / HDRIs / Sunrise-Sunset | fish_eagle_hill | PolyHaven/HDRIs/Sunrise-Sunset/fish_eagle_hill_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1920 | Poly Haven / HDRIs / Sunrise-Sunset | fish_hoek_beach | PolyHaven/HDRIs/Sunrise-Sunset/fish_hoek_beach_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1921 | Poly Haven / HDRIs / Sunrise-Sunset | flamingo_pan | PolyHaven/HDRIs/Sunrise-Sunset/flamingo_pan_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1922 | Poly Haven / HDRIs / Sunrise-Sunset | forest_grove | PolyHaven/HDRIs/Sunrise-Sunset/forest_grove_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1923 | Poly Haven / HDRIs / Sunrise-Sunset | forgotten_miniland | PolyHaven/HDRIs/Sunrise-Sunset/forgotten_miniland_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1924 | Poly Haven / HDRIs / Sunrise-Sunset | fouriesburg_mountain_lookout_2 | PolyHaven/HDRIs/Sunrise-Sunset/fouriesburg_mountain_lookout_2_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1925 | Poly Haven / HDRIs / Sunrise-Sunset | fouriesburg_mountain_lookout | PolyHaven/HDRIs/Sunrise-Sunset/fouriesburg_mountain_lookout_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1926 | Poly Haven / HDRIs / Sunrise-Sunset | freight_station | PolyHaven/HDRIs/Sunrise-Sunset/freight_station_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1927 | Poly Haven / HDRIs / Sunrise-Sunset | glasshouse_sunset | PolyHaven/HDRIs/Sunrise-Sunset/glasshouse_sunset_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1928 | Poly Haven / HDRIs / Sunrise-Sunset | goegap_road | PolyHaven/HDRIs/Sunrise-Sunset/goegap_road_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1929 | Poly Haven / HDRIs / Sunrise-Sunset | golf_course_sunrise | PolyHaven/HDRIs/Sunrise-Sunset/golf_course_sunrise_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1930 | Poly Haven / HDRIs / Sunrise-Sunset | gothic_manor_01 | PolyHaven/HDRIs/Sunrise-Sunset/gothic_manor_01_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1931 | Poly Haven / HDRIs / Sunrise-Sunset | grasslands_sunset | PolyHaven/HDRIs/Sunrise-Sunset/grasslands_sunset_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1932 | Poly Haven / HDRIs / Sunrise-Sunset | hamburg_canal | PolyHaven/HDRIs/Sunrise-Sunset/hamburg_canal_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1933 | Poly Haven / HDRIs / Sunrise-Sunset | highway_bridge_sunset | PolyHaven/HDRIs/Sunrise-Sunset/highway_bridge_sunset_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1934 | Poly Haven / HDRIs / Sunrise-Sunset | hilly_terrain_01 | PolyHaven/HDRIs/Sunrise-Sunset/hilly_terrain_01_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1935 | Poly Haven / HDRIs / Sunrise-Sunset | hilly_terrain_01_puresky | PolyHaven/HDRIs/Sunrise-Sunset/hilly_terrain_01_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1936 | Poly Haven / HDRIs / Sunrise-Sunset | industrial_sunset_02 | PolyHaven/HDRIs/Sunrise-Sunset/industrial_sunset_02_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1937 | Poly Haven / HDRIs / Sunrise-Sunset | industrial_sunset_02_puresky | PolyHaven/HDRIs/Sunrise-Sunset/industrial_sunset_02_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1938 | Poly Haven / HDRIs / Sunrise-Sunset | industrial_sunset | PolyHaven/HDRIs/Sunrise-Sunset/industrial_sunset_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1939 | Poly Haven / HDRIs / Sunrise-Sunset | industrial_sunset_puresky | PolyHaven/HDRIs/Sunrise-Sunset/industrial_sunset_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1940 | Poly Haven / HDRIs / Sunrise-Sunset | kiara_1_dawn | PolyHaven/HDRIs/Sunrise-Sunset/kiara_1_dawn_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1941 | Poly Haven / HDRIs / Sunrise-Sunset | kiara_2_sunrise | PolyHaven/HDRIs/Sunrise-Sunset/kiara_2_sunrise_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1942 | Poly Haven / HDRIs / Sunrise-Sunset | kiara_7_late-afternoon | PolyHaven/HDRIs/Sunrise-Sunset/kiara_7_late-afternoon_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1943 | Poly Haven / HDRIs / Sunrise-Sunset | kiara_8_sunset | PolyHaven/HDRIs/Sunrise-Sunset/kiara_8_sunset_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1944 | Poly Haven / HDRIs / Sunrise-Sunset | kiara_9_dusk | PolyHaven/HDRIs/Sunrise-Sunset/kiara_9_dusk_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1945 | Poly Haven / HDRIs / Sunrise-Sunset | kiara_interior | PolyHaven/HDRIs/Sunrise-Sunset/kiara_interior_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1946 | Poly Haven / HDRIs / Sunrise-Sunset | klippad_dawn_1 | PolyHaven/HDRIs/Sunrise-Sunset/klippad_dawn_1_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1947 | Poly Haven / HDRIs / Sunrise-Sunset | klippad_dawn_2 | PolyHaven/HDRIs/Sunrise-Sunset/klippad_dawn_2_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1948 | Poly Haven / HDRIs / Sunrise-Sunset | klippad_sunrise_1 | PolyHaven/HDRIs/Sunrise-Sunset/klippad_sunrise_1_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1949 | Poly Haven / HDRIs / Sunrise-Sunset | klippad_sunrise_2 | PolyHaven/HDRIs/Sunrise-Sunset/klippad_sunrise_2_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1950 | Poly Haven / HDRIs / Sunrise-Sunset | kloppenheim_01 | PolyHaven/HDRIs/Sunrise-Sunset/kloppenheim_01_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1951 | Poly Haven / HDRIs / Sunrise-Sunset | kloppenheim_01_puresky | PolyHaven/HDRIs/Sunrise-Sunset/kloppenheim_01_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1952 | Poly Haven / HDRIs / Sunrise-Sunset | kloppenheim_06 | PolyHaven/HDRIs/Sunrise-Sunset/kloppenheim_06_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1953 | Poly Haven / HDRIs / Sunrise-Sunset | kloppenheim_06_puresky | PolyHaven/HDRIs/Sunrise-Sunset/kloppenheim_06_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1954 | Poly Haven / HDRIs / Sunrise-Sunset | konigsallee | PolyHaven/HDRIs/Sunrise-Sunset/konigsallee_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1955 | Poly Haven / HDRIs / Sunrise-Sunset | lake_pier | PolyHaven/HDRIs/Sunrise-Sunset/lake_pier_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1956 | Poly Haven / HDRIs / Sunrise-Sunset | lakes | PolyHaven/HDRIs/Sunrise-Sunset/lakes_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1957 | Poly Haven / HDRIs / Sunrise-Sunset | lakeside_dawn | PolyHaven/HDRIs/Sunrise-Sunset/lakeside_dawn_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1958 | Poly Haven / HDRIs / Sunrise-Sunset | lakeside_sunrise | PolyHaven/HDRIs/Sunrise-Sunset/lakeside_sunrise_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1959 | Poly Haven / HDRIs / Sunrise-Sunset | learner_park | PolyHaven/HDRIs/Sunrise-Sunset/learner_park_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1960 | Poly Haven / HDRIs / Sunrise-Sunset | leibstadt | PolyHaven/HDRIs/Sunrise-Sunset/leibstadt_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1961 | Poly Haven / HDRIs / Sunrise-Sunset | lenong_2 | PolyHaven/HDRIs/Sunrise-Sunset/lenong_2_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1962 | Poly Haven / HDRIs / Sunrise-Sunset | lilienstein | PolyHaven/HDRIs/Sunrise-Sunset/lilienstein_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1963 | Poly Haven / HDRIs / Sunrise-Sunset | little_paris_eiffel_tower | PolyHaven/HDRIs/Sunrise-Sunset/little_paris_eiffel_tower_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1964 | Poly Haven / HDRIs / Sunrise-Sunset | little_paris_under_tower | PolyHaven/HDRIs/Sunrise-Sunset/little_paris_under_tower_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1965 | Poly Haven / HDRIs / Sunrise-Sunset | lonely_road_afternoon | PolyHaven/HDRIs/Sunrise-Sunset/lonely_road_afternoon_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1966 | Poly Haven / HDRIs / Sunrise-Sunset | lonely_road_afternoon_puresky | PolyHaven/HDRIs/Sunrise-Sunset/lonely_road_afternoon_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1967 | Poly Haven / HDRIs / Sunrise-Sunset | lot_01 | PolyHaven/HDRIs/Sunrise-Sunset/lot_01_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1968 | Poly Haven / HDRIs / Sunrise-Sunset | lot_02 | PolyHaven/HDRIs/Sunrise-Sunset/lot_02_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1969 | Poly Haven / HDRIs / Sunrise-Sunset | magalies_field_sunset | PolyHaven/HDRIs/Sunrise-Sunset/magalies_field_sunset_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1970 | Poly Haven / HDRIs / Sunrise-Sunset | mealie_road | PolyHaven/HDRIs/Sunrise-Sunset/mealie_road_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1971 | Poly Haven / HDRIs / Sunrise-Sunset | minedump_flats | PolyHaven/HDRIs/Sunrise-Sunset/minedump_flats_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1972 | Poly Haven / HDRIs / Sunrise-Sunset | misty_dawn | PolyHaven/HDRIs/Sunrise-Sunset/misty_dawn_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1973 | Poly Haven / HDRIs / Sunrise-Sunset | modern_buildings | PolyHaven/HDRIs/Sunrise-Sunset/modern_buildings_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1974 | Poly Haven / HDRIs / Sunrise-Sunset | mpumalanga_veld | PolyHaven/HDRIs/Sunrise-Sunset/mpumalanga_veld_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1975 | Poly Haven / HDRIs / Sunrise-Sunset | mpumalanga_veld_puresky | PolyHaven/HDRIs/Sunrise-Sunset/mpumalanga_veld_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1976 | Poly Haven / HDRIs / Sunrise-Sunset | nature_reserve_forest | PolyHaven/HDRIs/Sunrise-Sunset/nature_reserve_forest_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1977 | Poly Haven / HDRIs / Sunrise-Sunset | near_the_river_02 | PolyHaven/HDRIs/Sunrise-Sunset/near_the_river_02_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1978 | Poly Haven / HDRIs / Sunrise-Sunset | netball_court | PolyHaven/HDRIs/Sunrise-Sunset/netball_court_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1979 | Poly Haven / HDRIs / Sunrise-Sunset | neurathen_rock_castle | PolyHaven/HDRIs/Sunrise-Sunset/neurathen_rock_castle_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1980 | Poly Haven / HDRIs / Sunrise-Sunset | ninomaru_teien | PolyHaven/HDRIs/Sunrise-Sunset/ninomaru_teien_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1981 | Poly Haven / HDRIs / Sunrise-Sunset | noga | PolyHaven/HDRIs/Sunrise-Sunset/noga_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1982 | Poly Haven / HDRIs / Sunrise-Sunset | northcliff | PolyHaven/HDRIs/Sunrise-Sunset/northcliff_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1983 | Poly Haven / HDRIs / Sunrise-Sunset | nqweba_bridge | PolyHaven/HDRIs/Sunrise-Sunset/nqweba_bridge_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1984 | Poly Haven / HDRIs / Sunrise-Sunset | orbita | PolyHaven/HDRIs/Sunrise-Sunset/orbita_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1985 | Poly Haven / HDRIs / Sunrise-Sunset | outdoor_umbrellas | PolyHaven/HDRIs/Sunrise-Sunset/outdoor_umbrellas_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1986 | Poly Haven / HDRIs / Sunrise-Sunset | palermo_square | PolyHaven/HDRIs/Sunrise-Sunset/palermo_square_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1987 | Poly Haven / HDRIs / Sunrise-Sunset | park_bench | PolyHaven/HDRIs/Sunrise-Sunset/park_bench_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1988 | Poly Haven / HDRIs / Sunrise-Sunset | pathway_morning | PolyHaven/HDRIs/Sunrise-Sunset/pathway_morning_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1989 | Poly Haven / HDRIs / Sunrise-Sunset | pedestrian_overpass | PolyHaven/HDRIs/Sunrise-Sunset/pedestrian_overpass_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1990 | Poly Haven / HDRIs / Sunrise-Sunset | peppermint_powerplant_2 | PolyHaven/HDRIs/Sunrise-Sunset/peppermint_powerplant_2_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1991 | Poly Haven / HDRIs / Sunrise-Sunset | piazza_san_marco | PolyHaven/HDRIs/Sunrise-Sunset/piazza_san_marco_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1992 | Poly Haven / HDRIs / Sunrise-Sunset | pink_sunrise | PolyHaven/HDRIs/Sunrise-Sunset/pink_sunrise_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1993 | Poly Haven / HDRIs / Sunrise-Sunset | pisztyk | PolyHaven/HDRIs/Sunrise-Sunset/pisztyk_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1994 | Poly Haven / HDRIs / Sunrise-Sunset | plains_sunset | PolyHaven/HDRIs/Sunrise-Sunset/plains_sunset_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1995 | Poly Haven / HDRIs / Sunrise-Sunset | quarry_01 | PolyHaven/HDRIs/Sunrise-Sunset/quarry_01_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1996 | Poly Haven / HDRIs / Sunrise-Sunset | quarry_01_puresky | PolyHaven/HDRIs/Sunrise-Sunset/quarry_01_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1997 | Poly Haven / HDRIs / Sunrise-Sunset | quarry_04 | PolyHaven/HDRIs/Sunrise-Sunset/quarry_04_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1998 | Poly Haven / HDRIs / Sunrise-Sunset | quarry_04_puresky | PolyHaven/HDRIs/Sunrise-Sunset/quarry_04_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-1999 | Poly Haven / HDRIs / Sunrise-Sunset | quattro_canti | PolyHaven/HDRIs/Sunrise-Sunset/quattro_canti_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2000 | Poly Haven / HDRIs / Sunrise-Sunset | qwantani_dawn | PolyHaven/HDRIs/Sunrise-Sunset/qwantani_dawn_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2001 | Poly Haven / HDRIs / Sunrise-Sunset | qwantani_dawn_puresky | PolyHaven/HDRIs/Sunrise-Sunset/qwantani_dawn_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2002 | Poly Haven / HDRIs / Sunrise-Sunset | qwantani_dusk_1 | PolyHaven/HDRIs/Sunrise-Sunset/qwantani_dusk_1_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2003 | Poly Haven / HDRIs / Sunrise-Sunset | qwantani_dusk_1_puresky | PolyHaven/HDRIs/Sunrise-Sunset/qwantani_dusk_1_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2004 | Poly Haven / HDRIs / Sunrise-Sunset | qwantani_dusk_2 | PolyHaven/HDRIs/Sunrise-Sunset/qwantani_dusk_2_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2005 | Poly Haven / HDRIs / Sunrise-Sunset | qwantani_dusk_2_puresky | PolyHaven/HDRIs/Sunrise-Sunset/qwantani_dusk_2_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2006 | Poly Haven / HDRIs / Sunrise-Sunset | qwantani_sunrise | PolyHaven/HDRIs/Sunrise-Sunset/qwantani_sunrise_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2007 | Poly Haven / HDRIs / Sunrise-Sunset | qwantani_sunrise_puresky | PolyHaven/HDRIs/Sunrise-Sunset/qwantani_sunrise_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2008 | Poly Haven / HDRIs / Sunrise-Sunset | qwantani_sunset | PolyHaven/HDRIs/Sunrise-Sunset/qwantani_sunset_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2009 | Poly Haven / HDRIs / Sunrise-Sunset | qwantani_sunset_puresky | PolyHaven/HDRIs/Sunrise-Sunset/qwantani_sunset_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2010 | Poly Haven / HDRIs / Sunrise-Sunset | railway_bridge_02 | PolyHaven/HDRIs/Sunrise-Sunset/railway_bridge_02_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2011 | Poly Haven / HDRIs / Sunrise-Sunset | railway_bridges | PolyHaven/HDRIs/Sunrise-Sunset/railway_bridges_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2012 | Poly Haven / HDRIs / Sunrise-Sunset | reinforced_concrete_01 | PolyHaven/HDRIs/Sunrise-Sunset/reinforced_concrete_01_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2013 | Poly Haven / HDRIs / Sunrise-Sunset | reinforced_concrete_02 | PolyHaven/HDRIs/Sunrise-Sunset/reinforced_concrete_02_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2014 | Poly Haven / HDRIs / Sunrise-Sunset | river_walk_1 | PolyHaven/HDRIs/Sunrise-Sunset/river_walk_1_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2015 | Poly Haven / HDRIs / Sunrise-Sunset | river_walk_2 | PolyHaven/HDRIs/Sunrise-Sunset/river_walk_2_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2016 | Poly Haven / HDRIs / Sunrise-Sunset | rocky_ridge | PolyHaven/HDRIs/Sunrise-Sunset/rocky_ridge_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2017 | Poly Haven / HDRIs / Sunrise-Sunset | rocky_ridge_puresky | PolyHaven/HDRIs/Sunrise-Sunset/rocky_ridge_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2018 | Poly Haven / HDRIs / Sunrise-Sunset | rogland_sunset | PolyHaven/HDRIs/Sunrise-Sunset/rogland_sunset_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2019 | Poly Haven / HDRIs / Sunrise-Sunset | rolling_hills | PolyHaven/HDRIs/Sunrise-Sunset/rolling_hills_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2020 | Poly Haven / HDRIs / Sunrise-Sunset | rooftop_night | PolyHaven/HDRIs/Sunrise-Sunset/rooftop_night_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2021 | Poly Haven / HDRIs / Sunrise-Sunset | rooitou_park | PolyHaven/HDRIs/Sunrise-Sunset/rooitou_park_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2022 | Poly Haven / HDRIs / Sunrise-Sunset | rosendal_park_sunset | PolyHaven/HDRIs/Sunrise-Sunset/rosendal_park_sunset_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2023 | Poly Haven / HDRIs / Sunrise-Sunset | rosendal_park_sunset_puresky | PolyHaven/HDRIs/Sunrise-Sunset/rosendal_park_sunset_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2024 | Poly Haven / HDRIs / Sunrise-Sunset | rotes_rathaus | PolyHaven/HDRIs/Sunrise-Sunset/rotes_rathaus_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2025 | Poly Haven / HDRIs / Sunrise-Sunset | rural_evening_road | PolyHaven/HDRIs/Sunrise-Sunset/rural_evening_road_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2026 | Poly Haven / HDRIs / Sunrise-Sunset | rural_landscape | PolyHaven/HDRIs/Sunrise-Sunset/rural_landscape_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2027 | Poly Haven / HDRIs / Sunrise-Sunset | rural_winter_roadside | PolyHaven/HDRIs/Sunrise-Sunset/rural_winter_roadside_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2028 | Poly Haven / HDRIs / Sunrise-Sunset | sabie_tent | PolyHaven/HDRIs/Sunrise-Sunset/sabie_tent_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2029 | Poly Haven / HDRIs / Sunrise-Sunset | safari_sunset | PolyHaven/HDRIs/Sunrise-Sunset/safari_sunset_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2030 | Poly Haven / HDRIs / Sunrise-Sunset | scythian_tombs_2 | PolyHaven/HDRIs/Sunrise-Sunset/scythian_tombs_2_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2031 | Poly Haven / HDRIs / Sunrise-Sunset | scythian_tombs | PolyHaven/HDRIs/Sunrise-Sunset/scythian_tombs_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2032 | Poly Haven / HDRIs / Sunrise-Sunset | scythian_tombs_puresky | PolyHaven/HDRIs/Sunrise-Sunset/scythian_tombs_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2033 | Poly Haven / HDRIs / Sunrise-Sunset | shanghai_riverside | PolyHaven/HDRIs/Sunrise-Sunset/shanghai_riverside_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2034 | Poly Haven / HDRIs / Sunrise-Sunset | signal_hill_dawn | PolyHaven/HDRIs/Sunrise-Sunset/signal_hill_dawn_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2035 | Poly Haven / HDRIs / Sunrise-Sunset | signal_hill_sunrise | PolyHaven/HDRIs/Sunrise-Sunset/signal_hill_sunrise_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2036 | Poly Haven / HDRIs / Sunrise-Sunset | sisulu | PolyHaven/HDRIs/Sunrise-Sunset/sisulu_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2037 | Poly Haven / HDRIs / Sunrise-Sunset | small_cathedral_02 | PolyHaven/HDRIs/Sunrise-Sunset/small_cathedral_02_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2038 | Poly Haven / HDRIs / Sunrise-Sunset | small_harbor_01 | PolyHaven/HDRIs/Sunrise-Sunset/small_harbor_01_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2039 | Poly Haven / HDRIs / Sunrise-Sunset | small_harbor_02 | PolyHaven/HDRIs/Sunrise-Sunset/small_harbor_02_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2040 | Poly Haven / HDRIs / Sunrise-Sunset | small_harbour_sunset | PolyHaven/HDRIs/Sunrise-Sunset/small_harbour_sunset_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2041 | Poly Haven / HDRIs / Sunrise-Sunset | small_rural_road_02 | PolyHaven/HDRIs/Sunrise-Sunset/small_rural_road_02_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2042 | Poly Haven / HDRIs / Sunrise-Sunset | spaichingen_hill | PolyHaven/HDRIs/Sunrise-Sunset/spaichingen_hill_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2043 | Poly Haven / HDRIs / Sunrise-Sunset | spooky_bamboo_morning | PolyHaven/HDRIs/Sunrise-Sunset/spooky_bamboo_morning_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2044 | Poly Haven / HDRIs / Sunrise-Sunset | spree_bank | PolyHaven/HDRIs/Sunrise-Sunset/spree_bank_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2045 | Poly Haven / HDRIs / Sunrise-Sunset | spruit_dawn | PolyHaven/HDRIs/Sunrise-Sunset/spruit_dawn_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2046 | Poly Haven / HDRIs / Sunrise-Sunset | spruit_sunrise | PolyHaven/HDRIs/Sunrise-Sunset/spruit_sunrise_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2047 | Poly Haven / HDRIs / Sunrise-Sunset | stadium_01 | PolyHaven/HDRIs/Sunrise-Sunset/stadium_01_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2048 | Poly Haven / HDRIs / Sunrise-Sunset | steinbach_field | PolyHaven/HDRIs/Sunrise-Sunset/steinbach_field_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2049 | Poly Haven / HDRIs / Sunrise-Sunset | sterkspruit_falls | PolyHaven/HDRIs/Sunrise-Sunset/sterkspruit_falls_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2050 | Poly Haven / HDRIs / Sunrise-Sunset | stierberg_sunrise | PolyHaven/HDRIs/Sunrise-Sunset/stierberg_sunrise_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2051 | Poly Haven / HDRIs / Sunrise-Sunset | straw_rolls_field_01 | PolyHaven/HDRIs/Sunrise-Sunset/straw_rolls_field_01_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2052 | Poly Haven / HDRIs / Sunrise-Sunset | stuttgart_suburbs | PolyHaven/HDRIs/Sunrise-Sunset/stuttgart_suburbs_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2053 | Poly Haven / HDRIs / Sunrise-Sunset | suburban_parking_area | PolyHaven/HDRIs/Sunrise-Sunset/suburban_parking_area_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2054 | Poly Haven / HDRIs / Sunrise-Sunset | summer_stage_01 | PolyHaven/HDRIs/Sunrise-Sunset/summer_stage_01_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2055 | Poly Haven / HDRIs / Sunrise-Sunset | sunny_vondelpark | PolyHaven/HDRIs/Sunrise-Sunset/sunny_vondelpark_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2056 | Poly Haven / HDRIs / Sunrise-Sunset | sunset_fairway | PolyHaven/HDRIs/Sunrise-Sunset/sunset_fairway_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2057 | Poly Haven / HDRIs / Sunrise-Sunset | sunset_forest | PolyHaven/HDRIs/Sunrise-Sunset/sunset_forest_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2058 | Poly Haven / HDRIs / Sunrise-Sunset | sunset_in_the_chalk_quarry | PolyHaven/HDRIs/Sunrise-Sunset/sunset_in_the_chalk_quarry_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2059 | Poly Haven / HDRIs / Sunrise-Sunset | sunset_jhbcentral | PolyHaven/HDRIs/Sunrise-Sunset/sunset_jhbcentral_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2060 | Poly Haven / HDRIs / Sunrise-Sunset | sunset_meadow_path | PolyHaven/HDRIs/Sunrise-Sunset/sunset_meadow_path_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2061 | Poly Haven / HDRIs / Sunrise-Sunset | syferfontein_0d_clear | PolyHaven/HDRIs/Sunrise-Sunset/syferfontein_0d_clear_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2062 | Poly Haven / HDRIs / Sunrise-Sunset | syferfontein_0d_clear_puresky | PolyHaven/HDRIs/Sunrise-Sunset/syferfontein_0d_clear_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2063 | Poly Haven / HDRIs / Sunrise-Sunset | syferfontein_1d_clear | PolyHaven/HDRIs/Sunrise-Sunset/syferfontein_1d_clear_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2064 | Poly Haven / HDRIs / Sunrise-Sunset | syferfontein_1d_clear_puresky | PolyHaven/HDRIs/Sunrise-Sunset/syferfontein_1d_clear_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2065 | Poly Haven / HDRIs / Sunrise-Sunset | syferfontein_6d_clear | PolyHaven/HDRIs/Sunrise-Sunset/syferfontein_6d_clear_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2066 | Poly Haven / HDRIs / Sunrise-Sunset | syferfontein_6d_clear_puresky | PolyHaven/HDRIs/Sunrise-Sunset/syferfontein_6d_clear_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2067 | Poly Haven / HDRIs / Sunrise-Sunset | table_mountain_1 | PolyHaven/HDRIs/Sunrise-Sunset/table_mountain_1_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2068 | Poly Haven / HDRIs / Sunrise-Sunset | table_mountain_1_puresky | PolyHaven/HDRIs/Sunrise-Sunset/table_mountain_1_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2069 | Poly Haven / HDRIs / Sunrise-Sunset | table_mountain_2 | PolyHaven/HDRIs/Sunrise-Sunset/table_mountain_2_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2070 | Poly Haven / HDRIs / Sunrise-Sunset | table_mountain_2_puresky | PolyHaven/HDRIs/Sunrise-Sunset/table_mountain_2_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2071 | Poly Haven / HDRIs / Sunrise-Sunset | tears_of_steel_bridge | PolyHaven/HDRIs/Sunrise-Sunset/tears_of_steel_bridge_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2072 | Poly Haven / HDRIs / Sunrise-Sunset | teatro_massimo | PolyHaven/HDRIs/Sunrise-Sunset/teatro_massimo_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2073 | Poly Haven / HDRIs / Sunrise-Sunset | the_lost_city | PolyHaven/HDRIs/Sunrise-Sunset/the_lost_city_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2074 | Poly Haven / HDRIs / Sunrise-Sunset | the_sky_is_on_fire | PolyHaven/HDRIs/Sunrise-Sunset/the_sky_is_on_fire_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2075 | Poly Haven / HDRIs / Sunrise-Sunset | ticknock_01 | PolyHaven/HDRIs/Sunrise-Sunset/ticknock_01_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2076 | Poly Haven / HDRIs / Sunrise-Sunset | ticknock_02 | PolyHaven/HDRIs/Sunrise-Sunset/ticknock_02_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2077 | Poly Haven / HDRIs / Sunrise-Sunset | toposcope_sunset | PolyHaven/HDRIs/Sunrise-Sunset/toposcope_sunset_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2078 | Poly Haven / HDRIs / Sunrise-Sunset | treetop_balcony | PolyHaven/HDRIs/Sunrise-Sunset/treetop_balcony_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2079 | Poly Haven / HDRIs / Sunrise-Sunset | twilight_sunset | PolyHaven/HDRIs/Sunrise-Sunset/twilight_sunset_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2080 | Poly Haven / HDRIs / Sunrise-Sunset | umhlanga_sunrise | PolyHaven/HDRIs/Sunrise-Sunset/umhlanga_sunrise_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2081 | Poly Haven / HDRIs / Sunrise-Sunset | under_bridge | PolyHaven/HDRIs/Sunrise-Sunset/under_bridge_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2082 | Poly Haven / HDRIs / Sunrise-Sunset | vatican_road | PolyHaven/HDRIs/Sunrise-Sunset/vatican_road_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2083 | Poly Haven / HDRIs / Sunrise-Sunset | venice_dawn_1 | PolyHaven/HDRIs/Sunrise-Sunset/venice_dawn_1_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2084 | Poly Haven / HDRIs / Sunrise-Sunset | venice_dawn_2 | PolyHaven/HDRIs/Sunrise-Sunset/venice_dawn_2_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2085 | Poly Haven / HDRIs / Sunrise-Sunset | venice_sunrise | PolyHaven/HDRIs/Sunrise-Sunset/venice_sunrise_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2086 | Poly Haven / HDRIs / Sunrise-Sunset | venice_sunset | PolyHaven/HDRIs/Sunrise-Sunset/venice_sunset_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2087 | Poly Haven / HDRIs / Sunrise-Sunset | victoria_sunset | PolyHaven/HDRIs/Sunrise-Sunset/victoria_sunset_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2088 | Poly Haven / HDRIs / Sunrise-Sunset | wasteland_clouds | PolyHaven/HDRIs/Sunrise-Sunset/wasteland_clouds_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2089 | Poly Haven / HDRIs / Sunrise-Sunset | wasteland_clouds_puresky | PolyHaven/HDRIs/Sunrise-Sunset/wasteland_clouds_puresky_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2090 | Poly Haven / HDRIs / Sunrise-Sunset | wildflower_field | PolyHaven/HDRIs/Sunrise-Sunset/wildflower_field_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2091 | Poly Haven / HDRIs / Sunrise-Sunset | winter_lake_01 | PolyHaven/HDRIs/Sunrise-Sunset/winter_lake_01_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2092 | Poly Haven / HDRIs / Sunrise-Sunset | winter_orchard | PolyHaven/HDRIs/Sunrise-Sunset/winter_orchard_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2093 | Poly Haven / HDRIs / Sunrise-Sunset | zwartkops_curve_sunset | PolyHaven/HDRIs/Sunrise-Sunset/zwartkops_curve_sunset_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2094 | Poly Haven / HDRIs / Sunrise-Sunset | zwartkops_start_morning | PolyHaven/HDRIs/Sunrise-Sunset/zwartkops_start_morning_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2095 | Poly Haven / HDRIs / Sunrise-Sunset | zwartkops_start_sunset | PolyHaven/HDRIs/Sunrise-Sunset/zwartkops_start_sunset_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |
| C-2096 | Poly Haven / HDRIs / Sunrise-Sunset | zwartkops_straight_sunset | PolyHaven/HDRIs/Sunrise-Sunset/zwartkops_straight_sunset_2k.hdr | HDRI | 光照 / 天空参考（当前内置管线未用 HDRI） | Partial | Good | NEEDS_METADATA | None | READY |

### 5.5 D Quaternius 外部库（44）

路径相对 `D:\GameDev\3D-Asset-Library\`。

| Asset ID | Source | Original Name | Local Path | Type | Candidate For | Style Fit | Scale Fit | License Status | Processing | Status |
|---|---|---|---|---|---|---|---|---|---|---|
| D-001 | Quaternius（外部库）/ Buildings | Bell_Tower | Quaternius/Buildings/FBX/Bell_Tower.fbx | Building | 地标（不在第一批） | Good | Needs Scale | NEEDS_SOURCE_METADATA | Blender | NEEDS_BLENDER |
| D-002 | Quaternius（外部库）/ Buildings | Blacksmith | Quaternius/Buildings/FBX/Blacksmith.fbx | Building | 木工坊 / 砖窑 备用 | Good | Needs Scale | NEEDS_SOURCE_METADATA | Blender | NEEDS_BLENDER |
| D-003 | Quaternius（外部库）/ Buildings | House_1 | Quaternius/Buildings/FBX/House_1.fbx | Building | 木屋 备用 | Good | Needs Scale | NEEDS_SOURCE_METADATA | Blender | NEEDS_BLENDER |
| D-004 | Quaternius（外部库）/ Buildings | House_2 | Quaternius/Buildings/FBX/House_2.fbx | Building | 木屋 备用 | Good | Needs Scale | NEEDS_SOURCE_METADATA | Blender | NEEDS_BLENDER |
| D-005 | Quaternius（外部库）/ Buildings | House_3 | Quaternius/Buildings/FBX/House_3.fbx | Building | 瓦屋 备用 | Good | Needs Scale | NEEDS_SOURCE_METADATA | Blender | NEEDS_BLENDER |
| D-006 | Quaternius（外部库）/ Buildings | House_4 | Quaternius/Buildings/FBX/House_4.fbx | Building | 瓦屋 备用 | Good | Needs Scale | NEEDS_SOURCE_METADATA | Blender | NEEDS_BLENDER |
| D-007 | Quaternius（外部库）/ Buildings | Inn | Quaternius/Buildings/FBX/Inn.fbx | Building | 学堂 备用 | Good | Needs Scale | NEEDS_SOURCE_METADATA | Blender | NEEDS_BLENDER |
| D-008 | Quaternius（外部库）/ Buildings | Mill | Quaternius/Buildings/FBX/Mill.fbx | Building | 粮仓 备用（风车磨坊，需改） | Good | Needs Scale | NEEDS_SOURCE_METADATA | Blender | NEEDS_BLENDER |
| D-009 | Quaternius（外部库）/ Buildings | Sawmill | Quaternius/Buildings/FBX/Sawmill.fbx | Building | 伐木营地 / 木工坊 备用 | Good | Needs Scale | NEEDS_SOURCE_METADATA | Blender | NEEDS_BLENDER |
| D-010 | Quaternius（外部库）/ Buildings | Stable | Quaternius/Buildings/FBX/Stable.fbx | Building | 柴棚 / 仓库 备用 | Good | Needs Scale | NEEDS_SOURCE_METADATA | Blender | NEEDS_BLENDER |
| D-011 | Quaternius（外部库）/ Props | Bag | Quaternius/Props/FBX/Bag.fbx | Prop | 资源堆（粮） | Good | Needs Scale | NEEDS_SOURCE_METADATA | Material | NEEDS_SCALE |
| D-012 | Quaternius（外部库）/ Props | Bag_Open | Quaternius/Props/FBX/Bag_Open.fbx | Prop | 资源堆（粮） | Good | Needs Scale | NEEDS_SOURCE_METADATA | Material | NEEDS_SCALE |
| D-013 | Quaternius（外部库）/ Props | Bags | Quaternius/Props/FBX/Bags.fbx | Prop | 资源堆（粮）/ 粮仓 | Good | Needs Scale | NEEDS_SOURCE_METADATA | Material | NEEDS_SCALE |
| D-014 | Quaternius（外部库）/ Props | Barrel | Quaternius/Props/FBX/Barrel.fbx | Prop | 资源堆 / 院落道具 | Good | Needs Scale | NEEDS_SOURCE_METADATA | Material | NEEDS_SCALE |
| D-015 | Quaternius（外部库）/ Props | Bell | Quaternius/Props/FBX/Bell.fbx | Prop | 学堂 | Good | Needs Scale | NEEDS_SOURCE_METADATA | Material | NEEDS_SCALE |
| D-016 | Quaternius（外部库）/ Props | Bench_1 | Quaternius/Props/FBX/Bench_1.fbx | Prop | 院落道具 / 学堂 | Good | Needs Scale | NEEDS_SOURCE_METADATA | Material | NEEDS_SCALE |
| D-017 | Quaternius（外部库）/ Props | Bench_2 | Quaternius/Props/FBX/Bench_2.fbx | Prop | 院落道具 / 学堂 | Good | Needs Scale | NEEDS_SOURCE_METADATA | Material | NEEDS_SCALE |
| D-018 | Quaternius（外部库）/ Props | Bonfire | Quaternius/Props/FBX/Bonfire.fbx | Prop | 院落道具 | Good | Needs Scale | NEEDS_SOURCE_METADATA | Material | NEEDS_SCALE |
| D-019 | Quaternius（外部库）/ Props | Bonfire_Lit | Quaternius/Props/FBX/Bonfire_Lit.fbx | Prop | 院落道具 | Good | Needs Scale | NEEDS_SOURCE_METADATA | Material | NEEDS_SCALE |
| D-020 | Quaternius（外部库）/ Props | Cart | Quaternius/Props/FBX/Cart.fbx | Prop | 院落道具 | Good | Needs Scale | NEEDS_SOURCE_METADATA | Material | NEEDS_SCALE |
| D-021 | Quaternius（外部库）/ Props | Cauldron | Quaternius/Props/FBX/Cauldron.fbx | Prop | 院落道具 | Good | Needs Scale | NEEDS_SOURCE_METADATA | Material | NEEDS_SCALE |
| D-022 | Quaternius（外部库）/ Props | Crate | Quaternius/Props/FBX/Crate.fbx | Prop | 资源堆 / 仓库 | Good | Needs Scale | NEEDS_SOURCE_METADATA | Material | NEEDS_SCALE |
| D-023 | Quaternius（外部库）/ Props | Door_Round | Quaternius/Props/FBX/Door_Round.fbx | BuildingModule | 门窗 / 台阶 备用 | Good | Needs Scale | NEEDS_SOURCE_METADATA | Combine | NEEDS_COMBINE |
| D-024 | Quaternius（外部库）/ Props | Door_Straight | Quaternius/Props/FBX/Door_Straight.fbx | BuildingModule | 门窗 / 台阶 备用 | Good | Needs Scale | NEEDS_SOURCE_METADATA | Combine | NEEDS_COMBINE |
| D-025 | Quaternius（外部库）/ Props | Fence | Quaternius/Props/FBX/Fence.fbx | Prop | 院落道具 / 农田围栏 | Good | Needs Scale | NEEDS_SOURCE_METADATA | Material | NEEDS_SCALE |
| D-026 | Quaternius（外部库）/ Props | Gazebo | Quaternius/Props/FBX/Gazebo.fbx | Prop | 装饰（不在第一批） | Good | Needs Scale | NEEDS_SOURCE_METADATA | Material | NEEDS_SCALE |
| D-027 | Quaternius（外部库）/ Props | Hay | Quaternius/Props/FBX/Hay.fbx | Prop | 粮仓 / 农田 | Good | Needs Scale | NEEDS_SOURCE_METADATA | Material | NEEDS_SCALE |
| D-028 | Quaternius（外部库）/ Props | MarketStand_1 | Quaternius/Props/FBX/MarketStand_1.fbx | Prop | 院落道具 | Good | Needs Scale | NEEDS_SOURCE_METADATA | Material | NEEDS_SCALE |
| D-029 | Quaternius（外部库）/ Props | MarketStand_2 | Quaternius/Props/FBX/MarketStand_2.fbx | Prop | 院落道具 | Good | Needs Scale | NEEDS_SOURCE_METADATA | Material | NEEDS_SCALE |
| D-030 | Quaternius（外部库）/ Props | Package_1 | Quaternius/Props/FBX/Package_1.fbx | Prop | 资源堆 / 施工阶段 | Good | Needs Scale | NEEDS_SOURCE_METADATA | Material | NEEDS_SCALE |
| D-031 | Quaternius（外部库）/ Props | Package_2 | Quaternius/Props/FBX/Package_2.fbx | Prop | 资源堆 / 施工阶段 | Good | Needs Scale | NEEDS_SOURCE_METADATA | Material | NEEDS_SCALE |
| D-032 | Quaternius（外部库）/ Props | Path_Square | Quaternius/Props/FBX/Path_Square.fbx | Prop | 网格道路 备用 | Good | Needs Scale | NEEDS_SOURCE_METADATA | Material | NEEDS_SCALE |
| D-033 | Quaternius（外部库）/ Props | Path_Straight | Quaternius/Props/FBX/Path_Straight.fbx | Prop | 网格道路 备用 | Good | Needs Scale | NEEDS_SOURCE_METADATA | Material | NEEDS_SCALE |
| D-034 | Quaternius（外部库）/ Props | Rock_1 | Quaternius/Props/FBX/Rock_1.fbx | Prop | 资源节点（石） | Good | Needs Scale | NEEDS_SOURCE_METADATA | Material | NEEDS_SCALE |
| D-035 | Quaternius（外部库）/ Props | Rock_2 | Quaternius/Props/FBX/Rock_2.fbx | Prop | 资源节点（石） | Good | Needs Scale | NEEDS_SOURCE_METADATA | Material | NEEDS_SCALE |
| D-036 | Quaternius（外部库）/ Props | Rock_3 | Quaternius/Props/FBX/Rock_3.fbx | Prop | 资源节点（石） | Good | Needs Scale | NEEDS_SOURCE_METADATA | Material | NEEDS_SCALE |
| D-037 | Quaternius（外部库）/ Props | Sawmill_saw | Quaternius/Props/FBX/Sawmill_saw.fbx | Prop | 伐木营地 | Good | Needs Scale | NEEDS_SOURCE_METADATA | Material | NEEDS_SCALE |
| D-038 | Quaternius（外部库）/ Props | Smoke | Quaternius/Props/FBX/Smoke.fbx | Effect | 不适合（特效网格，项目已有 WeitianSmoke） | Partial | Needs Scale | NEEDS_SOURCE_METADATA | None | NOT_SUITABLE |
| D-039 | Quaternius（外部库）/ Props | Stairs | Quaternius/Props/FBX/Stairs.fbx | BuildingModule | 门窗 / 台阶 备用 | Good | Needs Scale | NEEDS_SOURCE_METADATA | Combine | NEEDS_COMBINE |
| D-040 | Quaternius（外部库）/ Props | Well | Quaternius/Props/FBX/Well.fbx | Prop | 院落道具 | Good | Needs Scale | NEEDS_SOURCE_METADATA | Material | NEEDS_SCALE |
| D-041 | Quaternius（外部库）/ Props | Window_1 | Quaternius/Props/FBX/Window_1.fbx | BuildingModule | 门窗 / 台阶 备用 | Good | Needs Scale | NEEDS_SOURCE_METADATA | Combine | NEEDS_COMBINE |
| D-042 | Quaternius（外部库）/ Props | Window_2 | Quaternius/Props/FBX/Window_2.fbx | BuildingModule | 门窗 / 台阶 备用 | Good | Needs Scale | NEEDS_SOURCE_METADATA | Combine | NEEDS_COMBINE |
| D-043 | Quaternius（外部库）/ Props | Window_3 | Quaternius/Props/FBX/Window_3.fbx | BuildingModule | 门窗 / 台阶 备用 | Good | Needs Scale | NEEDS_SOURCE_METADATA | Combine | NEEDS_COMBINE |
| D-044 | Quaternius（外部库）/ Props | Window_4 | Quaternius/Props/FBX/Window_4.fbx | BuildingModule | 门窗 / 台阶 备用 | Good | Needs Scale | NEEDS_SOURCE_METADATA | Combine | NEEDS_COMBINE |
