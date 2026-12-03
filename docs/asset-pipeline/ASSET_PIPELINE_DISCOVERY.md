# 《圩田》Asset Pipeline Discovery

状态：只读调查（2026-12-03）。本文只记录**当前项目实际是什么**；规范见 `ASSET_PRODUCTION_STANDARD_V1.md`，资产清单见 `ASSET_INVENTORY.md`。
调查期间没有修改任何代码、场景、Prefab、材质、模型或导入设置，没有启动 Blender / Blender MCP，没有下载任何东西。

无法从代码或配置确认、需要产品决定的内容标记为 **OPEN DECISION**；能读到但没有实测的标记为 **未实测**。

---

## 1. 仓库与工程

| 项 | 实际值 | 来源 |
|---|---|---|
| 仓库 | `D:/GameDev/colony-m1-s10` | `git rev-parse --show-toplevel` |
| 分支 / 提交 | `main` / `786131f`（K4） | `git log` |
| 工作区（调查开始时） | `content/education.json` 只有换行符差异；未跟踪 `.serena/`、`docs/HANDOFF_FOR_CHATGPT.md` | `git status` |
| Unity 版本 | **6000.6.11f1** | `unity/ProjectSettings/ProjectVersion.txt` |
| 渲染管线 | **Built-in Render Pipeline**（`m_CustomRenderPipeline: {fileID: 0}`，所有质量档 `customRenderPipeline` 为空；`Packages/manifest.json` 里没有 URP / HDRP） | `GraphicsSettings.asset`、`QualitySettings.asset` |
| 渲染路径 | Forward（`m_DefaultRenderingPath: 1`） | `GraphicsSettings.asset` |
| 色彩空间 | **Gamma**（`m_ActiveColorSpace: 0`） | `ProjectSettings.asset` |
| 质量档 | 6 档 Very Low … Ultra，当前 Ultra；`lodBias` 0.3 → 1；阴影距离 15–40（运行时由代码覆盖，见第 5 节） | `QualitySettings.asset` |
| 后处理 | **没有**（没有 Post-processing / Volume 包，代码里没有 `OnRenderImage` / Volume） | manifest、代码检索 |
| Addressables / AssetBundle 打包 | **没有**；全部用 `Resources.Load` | 代码检索 |
| 场景 | 只有 `Assets/Scenes/U0.unity`；世界在运行时用代码生成 | `Assets/Scenes` |
| Prefab | **项目里没有任何 `.prefab` 文件** | `find` |
| ScriptableObject 数据 | **没有**；建筑与参数定义在 `content/*.json`（Core 读取），显示参数在 `Assets/Resources/WeitianVisual.json` | `find`、代码 |

### 1.1 `unity/Assets` 内容

| 目录 | 内容 |
|---|---|
| `Scripts/Presentation` | 世界渲染（`WorldRenderer.cs` 2717 行）、`MegaKit.cs`（建筑模块拼装）、`TreeSystem.cs`（树木实例化 + 远景面片）、`ResidentModels.cs` / `ResidentRenderer.cs`、`ConstructionController.cs`（建造预览与工地显示）、`VisualMeshes.cs`、`VisualConfig.cs`、`TopDownCamera.cs`、选中 |
| `Scripts/Editor` | `WeitianEditorTools.cs`（构建）、`MegaKitEditor.cs`、`NatureEditor.cs` |
| `Scripts/Debug` | 自测、截图工具 `VisualCapture.cs` |
| `Resources` | 10 个自定义着色器（`Weitian/Ground`、`Field`、`Foliage`、`Tree`、`TreeImpostor`、`TreeMask`、`RoofSnow`、`Smoke`、`Glow`、`Outline`）、3 个材质、`WeitianVisual.json` |
| `ThirdParty` | 94 MB：6 个来源文件夹，共 94 个 FBX、39 张 PNG / 3 张 JPG、11 个 `.mat`，每个文件夹带原始授权文件 |
| `StreamingAssets/content` | Core 的 JSON 参数副本 |

### 1.2 项目内第三方素材（全部 CC0）

| 文件夹 | 内容 | 授权文件 |
|---|---|---|
| `QuaterniusMedievalVillage` | 53 个 FBX（墙段、屋顶、门窗、角柱、烟囱、栅栏、道具）+ 11 个 `MI_*` 材质 + 12 张贴图（6 套 BaseColor + Normal，2048²） | `License_Standard.txt`（CC0） |
| `QuaterniusNature` | 27 个 FBX（阔叶 5、针叶 5、枯树 5、灌木 2、草 3、花 2、蕨、植物、岩石 3）+ 9 张贴图（512–2048） | `License_Standard.txt`（CC0） |
| `QuaterniusProps` | 12 个 FBX（Fantasy Props MegaKit 免费版）+ 4 张 Trim BaseColor（2048²） | `License_Standard.txt`（CC0） |
| `QuaterniusCharacters` | `Farmer.fbx`、`Worker.fbx`（Ultimate Modular Men，Legacy 动画） | `License.txt`（CC0） |
| `PolyHaven` | 3 张地面漫反射 JPG（2048²） | `License_CC0.txt` |
| `KenneyGameIcons` | 14 张界面图标 PNG（100²） | `license.txt`（CC0） |

授权记录：`docs/ASSET_LICENSES.md`（来源 URL、下载日期、文件大小、校验、使用的部分）。**目前只有 CC0 素材。**

---

## 2. 网格、单位与占地（从代码读取）

| 项 | 实际值 | 来源 |
|---|---|---|
| Core 格 | **50 m**（`cell_size_m = 50`），地图 32 × 32 格 | content、`WorldView.CellSizeM`、ADR-0048 |
| 建造格（lot） | **每个 Core 格 = 4 × 4 个建造格**（`ConstructionParams.LotsPerCell = 4`），地图 128 × 128 建造格；Core 里一个建造格 = 12.5 m | `ConstructionParams.cs:65`、ADR-0048 |
| Unity 单位 | **1 Unity 单位 = 1 m** | `WorldRenderer.cs:13` |
| 显示格距 | `WeitianVisual.json` `display.metersPerCell = 14`（标注 "Provisional / Not User Frozen"），所以**画面上 1 个 Core 格 = 14 m、1 个建造格 = 3.5 m**；Core 的 50 m 不变，显示是压缩的（约 3.57 倍） | `WeitianVisual.json`、`WorldRenderer.cs:243`、`docs/U11_SCALE_SPEC.md` |
| 建筑占地 | 矩形，`content/construction.json` 的 `width × height`（单位：建造格）；离散朝向 0..3 × 90°，奇数朝向宽高互换；左上角建造格对齐 | ADR-0048 |
| 占地清单 | 草棚 / 木屋 / 瓦屋 2×3、仓库 4×4、粮仓 3×4、柴棚 2×3、木工坊 3×4、砖窑 3×3、学堂 3×4、伐木营地 3×3、采石场 4×4、黏土坑 3×3、采集屋 2×2、道路 1×1、桥 1×1 | `content/construction.json` |
| 画面尺寸（按 14 m 格距） | 2×3 = 7 × 10.5 m；3×4 = 10.5 × 14 m；4×4 = 14 × 14 m；道路格 3.5 m | 由上面两项换算 |
| 开局建筑 | 住所、5 个仓储、6 个工作点、中心空地**各占整个 Core 格（16 个建造格）** | ADR-0048 |
| 合法性 | 河道 / 水域（桥除外）、坡度三档（小 / 中 / 大 / 资源 / 道路分别有正常与上限，单位 mm）、与道路冲突、地图边缘保留 1 格、桥跨度 ≤ 12 格 | `content/construction.json`、ADR-0048 |
| 道路 | **只有网格道路**：每个道路格是 1×1 工地；横平竖直拖线；形状由四邻自动推导（孤立 / 尽头 / 直 / 转角 / T / 十字）；水上的格自动成为桥 | ADR-0048 §4、DD-005 |
| 升级占地 | DD-003（PM 已批准，**尚未实现**）：同一系列各级共用最高等级的预留占地；目前三种住房都是 2×3，所以数据上已经一致，但没有升级命令 | DESIGN_DECISIONS DD-003 |
| 建造预览 | 鼠标射线与 **y = 0 平面**求交得到建造格（不是与地形求交）；每格一块绿 / 黄 / 红 Quad（高 0.35 m） | `ConstructionController.cs:104-118, 215-224` |

### 2.1 建筑的显示方式（两套并存）
1. **开局建筑**（住所、仓储、工作点）：`MegaKit.Template()` 在运行时把 Quaternius 2 m 宽 × 3 m 高的模块拼成一栋房子，**每种材质合并成一个网格**，同类建筑共用；原点在占地中心的地面；正面（门）朝本地 +x；四个方向里取最接近聚落中心的方向（确定性）。尺寸以米为单位固定（民居 8.2 × 9.7 m，屋脊 7.9 m），**与建造格占地没有绑定**。
2. **玩家在 C2 建造的建筑**：`ConstructionController` 用**灰色方块**按占地画（地基 + 随进度升高的框架 + 四角立柱；完工为实心方块）；道路 / 桥为平板。**没有任何模型。**

### 2.2 资源节点与环境物件
- Core 森林 / 植被格的树：可点选（每棵一个 `SphereCollider`），位置、种类由（种子，坐标）决定；采石岩石为 012 的程序方块 / 岩石。
- 装饰树、小植物、石块：只用于显示，不可点选。
- 资源建筑（伐木营地、采石场、黏土坑、采集屋）在 C2 里只有灰色方块。

---

## 3. 模型导入设置（94 个 FBX 的 `.meta` 统计）

| 设置 | 值 | 说明 |
|---|---|---|
| `globalScale` / `useFileScale` / `useFileUnits` | 1 / 1 / 1（全部） | Quaternius FBX 根节点带 −90° 轴转换与 ×100 单位换算，`MegaKit` 用节点完整矩阵抵消（代码注释） |
| `bakeAxisConversion` | 0（全部） | 没有烘焙轴转换 |
| `isReadable` | **1（全部）** | `MegaKit` 合并网格、描边网格、角色换色都要读顶点 |
| `meshCompression` | 0 | 未压缩 |
| `weldVertices` | 1 | — |
| `addColliders` | 0 | 碰撞体全部在代码里加 |
| `generateSecondaryUV` | 0 | 没有光照贴图 UV（项目不烘焙光照） |
| `materialImportMode` | 2（92 个）/ 1（2 个角色） | 建筑材质另存为 `MedievalMats/*.mat`；Props 材质在运行时生成 |
| `importAnimation` / `animationType` | 92 个 0 / Generic；2 个角色 1 / Legacy | — |
| `importCameras` / `importLights` / `importBlendShapes` | 0 | — |
| LOD | **FBX 里没有 LOD 组**；项目里没有 `LODGroup`（只在截图工具里检测） | — |

## 4. 贴图导入设置

| 类别 | 分辨率 | 设置 |
|---|---|---|
| 建筑 BaseColor / Normal | 2048² PNG | 默认平台 max 1024、Standalone max 2048，压缩 Normal Quality（自动格式），mipmap 开；Normal 为 `textureType: 1`、`sRGB: 0` |
| 植被 | 512–2048 PNG | 同上 |
| Props Trim | 2048² PNG | 同上 |
| Poly Haven 地面 | 2048² JPG（只有漫反射） | 同上 |
| 界面图标 | 100² PNG | 无 mipmap，未压缩 |
| 平台覆盖 | 没有任何 `overridden: 1` | — |
| 通道打包（Mask / ORM） | **没有**：所有素材只有 BaseColor（+ Normal） | — |

## 5. 材质与着色器

- 建筑材质：11 个 `MI_*.mat` 全部是 **Built-in `Standard`**。屋顶在运行时复制成 3 种颜色；窗户玻璃用 `Unlit`。
- Props 材质：运行时 `new Material(Standard)`，开启 GPU Instancing，`_Glossiness = 0.12`。
- 地面、田、树、树远景面片、树遮罩、植物、屋顶积雪、炊烟、光晕、描边：**10 个自定义着色器**（`Resources/Weitian*.shader`）。
- 占位与程序物体：`WeitianPlaceholder.mat`（Standard）+ 代码改颜色。
- 金属度 / 粗糙度：没有贴图，只有材质常量。

## 6. 渲染、光照与环境（运行时代码）

| 项 | 实际 |
|---|---|
| 地形 | **不是 Unity Terrain**：`WorldRenderer` 生成网格，`Weitian/Ground` 着色器；地面遮罩贴图（院子泥土、道路、烘焙阴影、暖光），每像素约 0.6 m；地面有 `MeshCollider` |
| 水 / 河 | 地面网格里的水格颜色（浅 / 深两色）；没有专门的水着色器、反射或流动 |
| 道路显示 | 画进地面贴图（泥土色、噪声边缘）；路线来自 `WorldView.Roads`（表现层"猜出来的路"）；C2 的 Core 道路是平板方块 |
| 天空 / 环境光 | 没有 Skybox 资产；`RenderSettings` 由代码按季节设置环境光、雾（`fogStartBase` 450、`fogEndBase` 1600） |
| 阴影 | 运行时按相机高度开关；近景阴影距离 60、2 级级联，远景关阴影改用烘进地面的软阴影 |
| 树 | `TreeSystem`：近处真模型 + GPU 实例化，远处相机朝向的面片（用真模型烘焙图集）；冬季换枯树、积雪 |
| 合批 | 没有静态合批；建筑按材质合并网格、树用 `DrawMeshInstanced`、Props 材质开实例化 |
| 碰撞体 | 建筑：`BoxCollider`（`MegaKit.Built.Size`）；Core 森林树：`SphereCollider`；居民：`CapsuleCollider`；地面：`MeshCollider`；点选用 `Physics.Raycast` |
| 相机 | 俯角 53.13°（低于 70 m 渐变到 38°），高度 8 – 约 308 m（按格距换算的上限）；「拉远」185.6 m、「拉近」17 m |
| 性能记录（016 阶段 4，1920×1080） | 拉远 / 最远约 690–850 FPS；树林近景约 89 FPS；村边约 185 FPS（`docs/screenshots/016-stage4/S4-perf-1920x1080.txt`） |

## 7. 当前视觉基线（截图）

依据 `docs/screenshots/016-stage4/*`、C2 自测截图：

- 已有：低多边形 Quaternius 风格民居（统一木屋、3 种屋顶色）、程序泥土路、程序垄沟农田、浓密的低多边形树林、Legacy 动画居民、炊烟、季节色与冬季积雪。
- 与目标（Settlement Survival / Banished / Survival: Aftermath 的规则网格聚落）的主要差距：
  1. **玩家建造的建筑是灰色方块**，15 种 C2 建筑都没有模型。
  2. 建筑种类少：所有住房同一外观；没有升级等级的视觉区分（草棚 / 木屋 / 瓦屋）。
  3. 道路有两套：显示层的弯曲泥土路（"猜出来的路"）与 Core 的网格道路平板，**视觉不符合"规则化道路"**。
  4. 水体只是颜色，没有岸线、材质与动态。
  5. 资源节点（森林、石料、黏土）没有专门的节点资产，资源建筑周围没有堆料 / 工作道具。
  6. 地面只有 3 张漫反射贴图，没有法线 / 粗糙度，近景平。
  7. 没有后处理（色调映射、AO、景深），Gamma 色彩空间。
  8. 中心空地、院落缺少生活道具（推车、木桶、篱笆、晾晒等）。
  9. 居民只有 2 套模型（农夫 / 工匠），没有职业与季节服装区分。
  10. 开局建筑与 C2 建筑的尺寸规则不同（米制模板 vs 建造格方块）。

---

## 8. 外部资产库 `D:\GameDev\3D-Asset-Library`

### 8.1 总体（`ASSET_INVENTORY.csv`）

| 库 | 文件数 | 大小 | .blend | FBX | PNG | HDR | 授权文件 |
|---|---:|---:|---:|---:|---:|---:|---:|
| Kenney | 6830 | 0.06 GB | 0 | 795 | 2689 | 0 | 5 |
| PolyHaven | 14118 | 67.02 GB | 1077 | 376 | 10441 | 1019 | **0** |
| Quaternius | 178 | 0.04 GB | 44 | 44 | 0 | 0 | 1 |

另有 `Security-Reports/`（工具安全审计：Blender 5.3.0 已安装；Blender MCP 能在 Blender 里执行任意 Python，结论是用权限提示控制，不删除工具）。

### 8.2 Kenney（5 个套件，全部附 `License.txt`，CC0）
每个模型同时有 FBX / GLB / OBJ（Nature Kit 另有 DAE / STL）；配色用一张 `colormap.png` 图集（扁平色）。

| 套件 | 模型 | 与《圩田》相关的内容 |
|---|---:|---|
| Nature Kit 2.1 | 329 | 树 35+、岩石 / 石头 60、作物 21、栅栏 12、桥 16、小路 7、树桩、原木、营火、蘑菇、花 |
| Fantasy Town Kit 2.0 | 167 | 墙 63、屋顶 26、道路 9、摊位 5、栅栏、树篱、风车、水车、推车、灯笼、烟囱 |
| Survival Kit 2.0 | 80 | 帐篷、营火、工作台（砧、磨）、工具 10、**资源堆（木材、木板、石块）**、木桶、木箱、栅栏、路标、树、岩石 |
| Building Kit 1.0 | 79 | 偏现代 / 城市（墙板、护栏、排水沟）——风格不符 |
| Furniture Kit | 140 | 室内家具——俯视视角几乎不可见 |

### 8.3 Quaternius（低多边形中世纪村庄模型；`License.txt` 只写 "LowPoly Models by @Quaternius"、CC0，包名与下载来源没有记录）
- Buildings 10：Bell_Tower、Blacksmith、House_1–4、Inn、Mill、Sawmill、Stable（FBX + OBJ + .blend，无贴图，材质色）。
- Props 34：木桶、袋子、长椅、营火、推车、大锅、木箱、门窗、栅栏、凉亭、干草、摊位 2、包裹、石板路、岩石 3、锯、烟、台阶、水井。
- 与项目内的 Medieval Village **MegaKit**（模块化、带贴图）是**不同的包**、不同风格（这个是整体式、纯色低多边形）。

### 8.4 Poly Haven（CC0，但**库里没有任何授权文件**）
每个资产一个文件夹，**全部是 2k**（8156 个 `_2k` 文件，没有 1k / 4k），贴图 PNG：`diff`、`nor_gl`（OpenGL 法线）、`rough`、`ao`、`disp`（部分有 `arm` / `mask` / `alpha`），模型同时有 `.blend` 与 `.fbx`。

| 分类 | 资产数 | 大小 |
|---|---:|---:|
| HDRIs（4 组：Morning-Afternoon / Overcast / Partly-Cloudy / Sunrise-Sunset） | 约 1019 个 HDR 文件（每个含 `_2k.hdr` + 预览图） | 10.5 GB |
| Models / Buildings | 13（多为现代：卷帘门、工厂立面、公寓立面；有 `modular_fort_01`、`stone_fire_pit`） | 0.8 GB |
| Models / Containers | 68 | 1.5 GB |
| Models / Furniture | 85 | 1.6 GB |
| Models / Plants | 57 | 5.4 GB |
| Models / Rocks | 37 | 2.4 GB |
| Models / Structures | 26（部分现代：消防栓、电线杆；可用：`modular_wooden_pier`、`stone_fire_pit`） | 1.5 GB |
| Models / Tools | 70 | 1.2 GB |
| Models / Trees | 20（写实：`fir_tree_01`、`pine_tree_01`、树桩、幼树） | 4.5 GB |
| Textures：Brick 108、Cobblestone 38、Plaster-Concrete 138、Rock 125、Roofing 23、Terrain 131、Wood 138 | 701 | 38.7 GB |

**注意**：Poly Haven 是写实扫描资产（单棵树 2k 贴图十几张、模型几十万面级，**未实测**），与项目当前的低多边形风格不同；直接用在中远距离俯视镜头上代价高。

### 8.5 资源分类（现有资产映射）

| 类别 | 项目内 | 外部库 |
|---|---|---|
| source asset | `unity/Assets/ThirdParty/*`（直接导入的原包文件） | 全部三个库 |
| processed asset | **没有**（项目里没有经过 Blender 处理的资产；建筑是运行时代码拼装） | 没有 |
| texture | 建筑 6 套、植被 9、Props 4、地面 3 | Poly Haven 701 套（2k PNG）；Kenney colormap |
| material | 11 个 `MI_*.mat` + 运行时材质 | Poly Haven `.blend` 内材质 |
| HDRI | 没有 | Poly Haven ~1019 |
| environment | 程序地面、水色、雾 | Poly Haven Terrain 131 套 |
| building | MegaKit 模块（53） | Quaternius 10 栋、Kenney Fantasy Town 模块 |
| prop | MegaKit / Props 少量 | Quaternius 34、Kenney Survival / Nature / Town、Poly Haven Containers / Tools |
| vegetation | Quaternius Nature 27 | Kenney Nature 树 35+ / 作物 21；Poly Haven Plants 57 / Trees 20 |
| resource node | 程序岩石 + 树 | Kenney Survival `resource-*`、Nature 岩石 / 原木 / 树桩；Poly Haven Rocks 37 |
| road | 程序泥土贴图 + 平板 | Kenney Fantasy Town `road-*`、Nature `path-*`；Quaternius `Path_*`；Poly Haven Cobblestone 38 |
| terrain | 3 张漫反射 | Poly Haven Terrain 131 |
| UI / icon | Kenney Game Icons 14 | Kenney 套件里的 Isometric / Previews 图（非图标） |

### 8.6 最适合第一批的候选（按与现有风格的兼容度）
1. **建筑**：继续用项目内 MegaKit 模块（已经导入、已有材质与运行时合并），补 Quaternius Medieval Village Pack 的 Blacksmith / Sawmill / Mill / Stable / Inn 做工坊类参考。
2. **资源节点与堆料**：Kenney Survival Kit `resource-wood`、`resource-planks`、`resource-stone*`；Nature Kit 原木、树桩、岩石。
3. **农田作物**：Kenney Nature Kit `crops*`（21）。
4. **道路 / 桥**：Kenney Fantasy Town `road-*` 与 Nature Kit `bridge*` 作为形状参考（需要贴合 3.5 m 建造格）。
5. **地面贴图**：Poly Haven Terrain（泥土、草地）的 diff + nor_gl + rough（需要降到 512–1024）。
6. **道具**：Quaternius Props（木桶、袋子、推车、干草、水井、大锅、摊位）。
7. **HDRI**：只适合作为 look-dev 参考（Built-in + 自定义着色器的项目目前不用 HDRI 光照）。

---

## 9. 工具（只记录，不使用）
- Blender 5.3.0：`C:\Program Files\Blender Foundation\Blender 5.3\`。
- blender-core、blender-modeler 等 Blender Agent Skills 已安装；Blender MCP 已注册（`execute_blender_code` 为 ask）——本次没有启动。
- 项目里已有的处理工具：`Scripts/Editor/MegaKitEditor.cs`、`NatureEditor.cs`（编辑器内检查用）。

## 10. 无法从项目确认的事项（OPEN DECISION / 未实测）
- 显示格距：调查时标注 Provisional；**已由 PM 冻结**为 1 建造格 = 3.5 m（1 Core 格 = 14 m 画面），见 `ASSET_PRODUCTION_STANDARD_V1.md` 1.2。配置文件里的 Provisional 注释尚未更新。
- 开局建筑（占整个 Core 格）与 C2 建筑（按建造格）是否统一到同一套占地规则——**OPEN DECISION**。
- 目标人口、同屏建筑数、最远相机高度是否会变——**OPEN DECISION**（决定 LOD 与面数预算）。
- 各 FBX 的面数——**未实测**（需要用 Blender 或 Unity 统计，本次没有打开模型）。
- 地形高差在画面上有多大、建造预览与 y = 0 平面求交是否会在坡地上偏移——**未实测**。
