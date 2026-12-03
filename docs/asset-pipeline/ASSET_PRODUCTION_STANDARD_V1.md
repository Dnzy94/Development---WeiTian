# 《圩田》3D 资产生产标准 V1（Asset Production Standard V1）

状态：**正式 V1**（2026-12-03，由草案升级；第 1 节为 PM 已冻结的决策）。
配套文档：`ASSET_PIPELINE_DISCOVERY.md`（现状调查）、`ASSET_INVENTORY.md`（资产清单与第一批 20 类映射）。

本文中的规则分三类：

- **[冻结]**：PM 已决定，执行时不再讨论；修改须 PM 重新批准。
- **[规则]**：由冻结决策或现有代码直接推出，必须遵守。
- **PM Review / Calibration Pending**：需要实测或 PM 复核后才给数值；**本文不写死任何数值**，在此之前生产中遇到时一律按 WARNING 记录、由人确认。

不变的前提（DD-005、ADR-0048）：规则化网格；方形 / 矩形占地；只有网格道路；不引入自由摆放建筑与自由道路；不更换渲染管线（Built-in、Forward、Gamma）。

---

## 1. PM 冻结决策

### 1.1 视觉方向 [冻结]

- 方向：**Stylized Low-Poly Settlement**（风格化低多边形聚落）。
- 参考：Foundation、Settlement Survival、Banished、Survival: Aftermath（参考的是可读性、密度与氛围，不复制其中任何具体资产）。
- 禁止用写实扫描建筑作为主要建筑风格。
- 禁止风格明显冲突的写实资产混入村庄核心区。
- **Poly Haven** 只能用于：自然环境、地形材质、部分道具、部分贴图；**不能成为核心建筑风格**（`ASSET_INVENTORY.md` 已把 Poly Haven 的 Brick / Plaster-Concrete / Roofing 贴图与建筑模型标为 NOT_SUITABLE）。
- 建筑主体以 Quaternius MegaKit 模块（项目内已在用）为基准风格；Kenney、外部 Quaternius 资产进入村庄前必须统一材质（第 7 节）。

### 1.2 世界单位 [冻结]

| 项 | 值 |
|---|---|
| Unity 单位 | 1 单位 = 1 米 |
| 建造格（lot） | 3.5 米 |
| Core 格 | 4 × 4 建造格 = 1 个 Core 格；Core 格逻辑尺寸 50 米（`content` 的 `cell_size_m`），画面上 = 14 米 |

占地对应的画面尺寸：

| 占地（建造格） | 画面尺寸 | 使用者（`content/construction.json`） |
|---|---|---|
| 1×1 | 3.5 × 3.5 m | 道路 b13、桥 b14 |
| 2×2 | 7 × 7 m | 采集屋 b12 |
| 2×3 | 7 × 10.5 m | 草棚 / 木屋 / 瓦屋 b0–b2、柴棚 b5 |
| 3×3 | 10.5 × 10.5 m | 砖窑 b7、伐木营地 b9、黏土坑 b11 |
| 3×4 | 10.5 × 14 m | 粮仓 b4、木工坊 b6、学堂 b8 |
| 4×4 | 14 × 14 m | 仓库 b3、采石场 b10 |

说明：`WeitianVisual.json` 的 `display.metersPerCell = 14` 原标为 Provisional，现由 PM 冻结（14 m / 4 = 3.5 m 每建造格）。本次只冻结标准，**不修改配置文件**；配置里的 Provisional 注释由后续代码任务更新。

### 1.3 建筑原点与变换 [冻结]

- 原点（Pivot）在**占地矩形中心、地面高度**。
- 最低的实体点接近 y = 0（允许的埋入深度：PM Review / Calibration Pending）。
- 根节点旋转为 0、缩放为 1。
- 支持 0 / 90 / 180 / 270° 四个朝向（ADR-0048 离散朝向）；资产在 0° 时的正面方向必须固定，现有约定为**正面（门）朝本地 +x、屋脊沿 z**（`MegaKit`），新资产沿用。

### 1.4 占地 [冻结]

- **Core 的占地是唯一真相**（`content/construction.json` 的 `width × height`）。
- 视觉模型不得改变：放置合法性、占用、升级占地、道路净空、与农田的冲突。
- 屋顶、屋檐、门廊可以在视觉上超出占地，但**不增加逻辑占地**。超出的具体数值：PM Review / Calibration Pending。
- 资产不得自带"自己的"逻辑占地；资产元数据里写的占地只用于 QA 比对，值必须等于 Core 定义。

### 1.5 建筑系列 [冻结]

同一系列的所有等级都使用**最高等级的占地**（沿用 DD-003）。例：草棚 / 木屋 / 瓦屋都按 2×3 制作；低等级模型在 2×3 内的摆放方式（居中、靠门、院落填充）：PM Review。

### 1.6 道路 [冻结]

- 只能是**网格道路**，每块 = 1 个建造格（3.5 m）。
- 必须支持的形状：直路、尽头、转角、T 字、十字、桥。
- 禁止样条（spline）、贝塞尔（bezier）、自由曲线道路；资产库里的曲线件（如 Kenney `ground_pathBend`、`fence-curved`）不得用于道路。

### 1.7 原始资产 [冻结]

原始资产不得直接修改。流程：

```
Raw → Copy → Process → QA → Approved → Unity production asset
```

| 阶段 | 位置 | 规则 |
|---|---|---|
| Raw | `D:\GameDev\3D-Asset-Library\`、`unity/Assets/ThirdParty/` | 只读；不覆盖、不移动、不删除；记录源文件 SHA-256 |
| Copy | 工作目录 `10_Source_Copies\` | 从 Raw 复制，保持原文件名 |
| Process | 工作目录 `20_Process\` | Blender / 材质处理，只动副本 |
| QA | 工作目录 `40_Reports\` | 第 9 节检查；FAIL 即停止 |
| Approved | 工作目录 `50_Approved\` | QA 为 PASS，或 WARNING 已由人确认 |
| Unity production asset | 仓库内生产目录（位置待定，见第 10 节） | 只放 Approved 资产 |

### 1.8 来源元数据 [冻结]

每个生产资产必须保存以下字段（缺任一项 = QA FAIL）：

| 字段 | 说明 |
|---|---|
| `source` | 来源库：Kenney / Poly Haven / Quaternius / 原创 |
| `original_name` | 原始资产名（文件名或资产 ID） |
| `author` | 作者 / 发布者 |
| `url` | 原始页面 URL |
| `license` | 许可标识（如 CC0-1.0）及证据（授权文件路径或官方许可页） |
| `acquired_date` | 下载或获取日期 |
| `processing_notes` | 处理说明（缩放、组合、重新材质、Blender 操作） |
| `derived_from` | 衍生关系：由哪些原始资产 / 中间资产组合或修改而来 |

建议另加：`source_sha256`、`processor`（处理人 / 工具版本）、`destination`（Unity 路径）。存放方式：每个生产资产一个 JSON（文件位置随第 10 节目录决定）。

### 1.9 命名 [冻结]

只用 ASCII 字母、数字、下划线；不用空格、中文。

| 前缀 | 用于 | 例子 |
|---|---|---|
| `BLD_` | 建筑 | `BLD_House_T1_2x3`、`BLD_Warehouse_T1_4x4` |
| `RD_` | 道路与桥 | `RD_Dirt_Straight`、`RD_Dirt_End`、`RD_Dirt_Corner`、`RD_Dirt_T`、`RD_Dirt_Cross`、`RD_Wood_Bridge` |
| `VEG_` | 植被与作物 | `VEG_Pine_03`、`VEG_Crop_Wheat_Stage2` |
| `RES_` | 资源节点与资源堆 | `RES_Stone_01`、`RES_Clay_02`、`RES_LogPile_01` |
| `PRP_` | 道具 | `PRP_Barrel_01`、`PRP_Cart_01` |
| `M_` | 材质 | `M_Plaster`、`M_RoofTiles_Brown` |
| `T_` | 贴图 | `T_Plaster_BC`、`T_Plaster_N` |

[规则] 现有 `MI_*` 材质与 Quaternius 原名**不改名**（代码按名字 `Resources.Load`）；新规则只用于新生产资产。系列英文名、等级名（T1/T2/T3）与 `b0..b14` 的对照表：PM Review。

---

## 2. 不冻结的内容（PM Review / Calibration Pending）

以下项目本版**不给数值**，不得凭感觉写死：

| 项目 | 状态 | 需要的输入 |
|---|---|---|
| 最终面数预算（各类资产） | PM Review / Calibration Pending | 目标人口、同屏建筑数、相机范围（8–308 m）下的实测帧时间；先用 Blender 只读统计现有 MegaKit 民居、Quaternius 树、Kenney 资产三角面数作基线 |
| LOD 级数与切换距离 | PM Review / Calibration Pending | 相机高度 8–308 m、俯角 38–53° 下的实测；树继续用 `TreeSystem` 实例化 + 面片方案 |
| 精确贴图分辨率 | PM Review / Calibration Pending | 近景相机下的像素密度目标；Poly Haven 原始均为 2k，入库时降采样，源文件不动 |
| 屋檐超出占地的具体数值 | PM Review / Calibration Pending | 与道路净空、相邻建筑视觉重叠的实测 |
| 精确碰撞体几何 | PM Review / Calibration Pending | 点选手感测试；原则见第 6 节 |
| 地基埋入深度 | PM Review / Calibration Pending | 坡地缝隙实测 |
| 每栋建筑材质数上限 | PM Review / Calibration Pending | 合批 / Draw call 实测 |

---

## 3. 几何规则 [规则]

| 编号 | 内容 |
|---|---|
| G1 | 建筑保持"模块化源 + 整体导出"：用模块拼装，导出为每栋建筑一个模型，按材质分子网格 |
| G2 | 无非流形边、无退化面、无重复顶点、法线朝外、无未应用缩放 |
| G3 | 堆料、木桶、栅栏等可随状态显示 / 隐藏的小道具为**独立网格**，不并进建筑网格；固定装饰（烟囱、门窗）并进建筑 |
| G4 | UV0 用于贴图；项目不烘焙光照，不需要 UV1 |
| G5 | 被现有代码读取顶点的模型（合并、描边、角色换色）保持 `isReadable = 1` |
| G6 | 是否保留 `MegaKit` 运行时拼装与预制模型并存：PM Review（本版两者并存，开局建筑不动） |

## 4. 施工阶段 [规则]

- 每个建筑的施工阶段由**同一最终模型的部件**分层显示（地基 → 框架 → 墙体 → 屋顶），不另做风格不同的模型。
- 施工阶段与最终模型共用原点与占地。
- 阶段数与 Core 施工进度的对应：PM Review。

## 5. Prefab 策略 [规则]

- 本次**不大量创建 Prefab**。
- 未来生产资产结构：

```
Production Model → Material → Collider → Prefab → BuildingDefinition reference
```

| 层 | 内容 |
|---|---|
| Production Model | Approved 的 FBX；根节点缩放 1、旋转 0，原点在占地中心地面 |
| Material | 统一后的 `M_*` 材质（Built-in Standard 或现有 `Weitian/*` 着色器） |
| Collider | 第 6 节规则 |
| Prefab | 组合以上三者，附来源元数据引用；**Prefab 是最终生产资产的模板，不是 Core 的模拟数据** |
| BuildingDefinition reference | 由 Core 的建筑定义（`b0..b14`）指向 Prefab；占地、成本、升级等**只存在 Core**，Prefab 不保存任何玩法数值 |

- 表现层按 Core 的建筑编号查 Prefab；找不到时退回现有灰色方块（不影响模拟）。
- Prefab 的加载方式（继续 `Resources` 还是新目录 / Addressables）：PM Review（属于代码变更，不在本阶段）。

## 6. 碰撞体 [规则]

| 类型 | 规则 |
|---|---|
| 建筑 | 只用于点选；一个 `BoxCollider`，水平尺寸 = 逻辑占地；不用 MeshCollider。高度与精确形状：PM Review |
| 道具 | 默认不加碰撞体；需要点选的才加 Box |
| 资源节点 | 可点选的节点一个简单碰撞体（现在树为 `SphereCollider`） |
| 地面 | 由代码生成 `MeshCollider`，资产不自带地面碰撞 |
| 建造预览 | 不使用碰撞体；合法性只问 Core（ADR-0048） |
| 来源 | 在 Unity 里由代码或 Prefab 添加；FBX 不导出碰撞网格（`addColliders = 0`） |

## 7. 材质与贴图 [规则]

| 编号 | 内容 |
|---|---|
| X1 | 不换管线；使用 Built-in `Standard` 或现有 `Weitian/*` 着色器 |
| X2 | BaseColor：sRGB 开 |
| X3 | Normal：`textureType = Normal map`、sRGB 关；OpenGL（Y+）——Poly Haven `nor_gl` 可直接用 |
| X4 | Mask / 粗糙度 / AO：sRGB 关；需要时按 Standard 的 MetallicSmoothness 打包（粗糙度反相写入 A） |
| X5 | 世界贴图开 Mipmap；界面图标关 |
| X6 | 风格统一：Kenney 色板图集、外部 Quaternius 材质色、项目内 MegaKit 贴图三种体系混用前，必须重新材质到同一套 `M_*` 调色 |
| X7 | 写实 Poly Haven 贴图只用于地面 / 自然 / 部分道具，不用于核心建筑 |
| X8 | 色彩空间保持 Gamma；改 Linear 属于渲染决定，不在本标准里改 |

## 8. 目录 [规则]

```
D:\GameDev\3D-Asset-Library\     ← Raw（只读）
unity/Assets/ThirdParty/         ← Raw（只读，现有代码在用，不动）
<工作目录>\                       ← 位置 PM Review（建议仓库外）
  10_Source_Copies\  20_Process\  30_Export\  40_Reports\  50_Approved\
<Unity 生产目录>\                 ← 位置 PM Review
  Buildings\ Roads\ Vegetation\ Resources\ Props\ Materials\ Textures\ Prefabs\ Provenance\
```

Git LFS 是否引入：PM Review（大量 FBX / PNG 进仓库之前要定）。

## 9. QA 标准

本版只定义，不执行批量 QA。

- **PASS**：全部检查通过，可进入 Approved。
- **WARNING**：可进入 Approved，但必须在报告里列出并由人确认；包括所有"PM Review / Calibration Pending"项目未定数值时的情况。
- **FAIL**：不能进入 Approved，必须修复。

| 检查项 | FAIL | WARNING | PASS |
|---|---|---|---|
| Scale（尺度） | 根节点缩放 ≠ 1；尺寸明显与占地画面尺寸不符（如 2×3 建筑不在 7 × 10.5 m 量级） | 尺寸偏差待校准（容差 PM Review） | 缩放 1，尺寸与占地画面尺寸一致 |
| Rotation（旋转） | 根节点旋转 ≠ 0；0° 时正面不朝 +x | 子节点有未应用旋转 | 根旋转 0，正面朝 +x |
| Origin（原点） | 原点不在占地中心或不在地面 | 偏差在容差边缘（容差 PM Review） | 在占地中心、y = 0 |
| Grounding（着地） | 模型悬空（最低点明显 > 0）或整体沉入地下 | 埋入深度待校准 | 最低实体点接近 y = 0 |
| Footprint（占地） | 主体墙体超出 Core 占地；缺占地元数据；元数据与 Core 不一致 | 屋檐 / 门廊超出（数值 PM Review） | 主体在占地内，元数据与 Core 一致 |
| Material（材质） | 使用非 Built-in 管线着色器；引用的贴图缺失 | 材质未统一到 `M_*` 调色；材质名不合规 | 材质合规、贴图齐全 |
| Texture sRGB | Normal / Mask 标为 sRGB；BaseColor 未标 sRGB | — | 全部正确 |
| Normal orientation（法线朝向） | 法线翻转；非流形 / 退化面 | 局部平滑组异常、n-gon | 法线朝外，网格干净 |
| Collider（碰撞体） | 建筑用 MeshCollider；预览物体带碰撞体 | 道具带碰撞体；建筑 Box 高度待定 | 符合第 6 节 |
| Naming（命名） | 含空格 / 非 ASCII；前缀不在第 1.9 节列表 | 缺编号 | 合规 |
| License metadata（来源元数据） | 第 1.8 节任一必填字段缺失；许可状态为 `NEEDS_METADATA` / `NEEDS_SOURCE_METADATA` | 缺建议字段（哈希、处理人） | 字段齐全，许可已核实 |

附加检查（同样分级）：Unity 导入报错 = FAIL，导入警告 = WARNING；Raw 文件哈希变化 = FAIL；面数 / LOD / 贴图尺寸在数值冻结前一律 WARNING。

## 10. 许可状态

| 来源 | 状态 | 说明 |
|---|---|---|
| Kenney（5 个套件） | Verified | 每个套件附 CC0 `License.txt`，保留原文件 |
| 项目内 Quaternius / Kenney Icons / 3 张 Poly Haven 地面贴图 | Verified | 记录在 `docs/ASSET_LICENSES.md`；Nature 与 Props 的文件清单需要补全（见 `ASSET_INVENTORY.md` 第 3 节） |
| Poly Haven（外部库） | **`NEEDS_METADATA`** | 本地 0 份授权文件，没有 URL、作者、日期；**不判断为"可以上传"**，逐个补齐第 1.8 节字段前不得进入生产 |
| Quaternius（外部库） | **`NEEDS_SOURCE_METADATA`** | 授权文件只有作者名和 CC0，没有包名、下载地址、日期；补齐前不得进入生产 |

许可未核实的资产，即使技术上可用，也不进入 Approved。

## 11. Blender 规则

- Blender 只打开 Copy / Process 目录里的副本，不打开 Raw。
- Blender MCP 的 `execute_blender_code` 保持"每次询问"，不改为自动允许。
- 优先用后台 CLI 跑写在仓库或工作目录里、可审阅的脚本；不执行来源不明的脚本；不安装新插件；不从网络下载。

## 12. 第一批 20 类

见 `ASSET_INVENTORY.md` 第 4 节（推荐资产、备用资产、是否组合、是否重新材质、是否需要 Blender、风格问题）。

## 13. 仍待 PM 决定的事项

1. 第 2 节全部数值项（面数、LOD、贴图分辨率、屋檐超出、碰撞体几何、埋入深度、材质数上限）。
2. 低等级建筑在最高等级占地里的摆放方式（1.5）。
3. 系列英文名 / 等级名与 `b0..b14` 对照表（1.9）。
4. 是否继续保留 `MegaKit` 运行时拼装（G6）。
5. 施工阶段数与施工进度对应（第 4 节）。
6. 工作目录、Unity 生产目录、加载方式、Git LFS（第 5、8 节）。
7. 瓦屋使用西式圆筒瓦（MegaKit `Roof_RoundTiles`）是否可接受，还是需要中式青瓦造型。
8. 发行版是否自愿署名第三方来源。
