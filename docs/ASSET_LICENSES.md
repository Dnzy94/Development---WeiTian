# 第三方素材授权记录

本项目只使用 CC0（公有领域）素材，没有其他来源。素材放在 `unity/Assets/ThirdParty/` 下的独立文件夹，每个文件夹里附有原始授权文件。

## 1. Quaternius「Medieval Village MegaKit」Standard 免费版

| 项目 | 内容 |
|---|---|
| 来源 | https://quaternius.itch.io/medieval-village-megakit （页面上的 "Download Now"，价格选项为"自定价格"，下限 0，没有付费、注册或登录）；官网页 https://quaternius.com/packs/medievalvillagemegakit.html 链接到同一个 itch 页面 |
| 下载日期 | 2026-11-30 |
| 文件 | `Medieval Village MegaKit[Standard].zip`，161,003,471 字节（约 153 MiB），与页面标注的 153 MB 相符 |
| 授权 | CC0 1.0 Universal（包内 `License_Standard.txt` 原文："CC0 1.0 Universal (CC0 1.0) Public Domain Dedication"，网页同样写 CC0）。可用于个人、教育和商业项目，不要求署名 |
| 作者 | Quaternius |
| 下载位置 | `D:\GameDev\_downloads\014\`（仓库外，全新的空文件夹；只解压，没有运行包内任何文件） |
| 校验 | zip 通过完整性测试（942 个条目，没有绝对路径或 `..` 路径）；包内只有 FBX / OBJ / glTF 模型、PNG / JPG 贴图、txt |
| 包里没有的 | 免费版只含建筑模块和少量道具：没有木桶、摊位、水井、花、灌木、木料堆 |
| 项目里使用的部分 | 53 个 FBX 和 12 张贴图（6 套材质的基础色与法线），位于 `unity/Assets/ThirdParty/QuaterniusMedievalVillage/`；没有使用 glTF、OBJ，也没有安装任何插件 |

## 2. Kenney「Game Icons」

| 项目 | 内容 |
|---|---|
| 来源 | https://kenney.nl/assets/game-icons （页面上的 "Continue without donating..."，没有付费、注册或登录） |
| 下载日期 | 2026-11-30 |
| 文件 | `KenneyGameIcons.zip`，1,045,980 字节（约 1 MB） |
| 授权 | Creative Commons CC0（包内 `license.txt`："You may use these graphics in personal and commercial projects. Credit ... would be nice but is not mandatory."） |
| 作者 | Kenney Vleugels (www.kenney.nl) |
| 下载位置 | `D:\GameDev\_downloads\014\`（仓库外） |
| 校验 | zip 通过完整性测试（443 个条目，路径安全） |
| 包里没有的 | 这是通用界面图标（箭头、人物、齿轮、星、房子……），**没有粮食、燃料、木材一类的资源图标** |
| 项目里使用的部分 | 14 张白色 2x PNG，位于 `unity/Assets/ThirdParty/KenneyGameIcons/` |

## 3. 没有下载的东西

- 指令里批准的第二项写作"Game Icons 和 UI Pack"。只下载了 Game Icons；UI Pack 没有下载（本轮界面沿用现有木色面板，用不到）。
- 没有下载其他任何文件（字体、插件、其他素材包）。资源栏里缺的资源图标由代码程序绘制。

## 4. 016 下载（Danny 批准，DESIGN_IDEAS.md 第 21 节；2026-11-30；全部放在仓库外 `D:\GameDev\_downloads\016\`）

| 素材 | 文件 / 体积 | 授权（包内原文） | 进仓库的部分 |
|---|---|---|---|
| Quaternius Stylized Nature MegaKit（Standard 免费版，68/116 个模型） | `Stylized Nature MegaKit[Standard].zip`，104,088,529 字节 | `License_Standard.txt`："CC0 1.0 Universal (CC0 1.0) Public Domain Dedication" | 27 个 FBX 与 9 张贴图，`unity/Assets/ThirdParty/QuaterniusNature/`（附授权文件）：CommonTree 1–5、Pine 1–5、DeadTree 1–5、Bush_Common、Bush_Common_Flowers（016 首批 17 个），以及后续加入的 Fern_1、Flower_3_Group、Flower_4_Group、Grass_Common_Short、Grass_Common_Tall、Grass_Wispy_Short、Plant_1、Rock_Medium_1–3（10 个）；贴图 Bark_DeadTree、Bark_NormalTree、Flowers、Grass、Leaf_Pine、Leaves、Leaves_NormalTree、Leaves_TwistedTree、Rocks_Diffuse（2026-12-03 按实际文件核对更正） |
| Quaternius Fantasy Props MegaKit（Standard 免费版，94 个模型） | `Fantasy Props MegaKit[Standard].zip`，150,213,360 字节 | 同上，CC0 1.0 | **已在使用**：12 个 FBX（Bag、Barrel、Barrel_Apples、Bench、Bucket_Wooden_1、Crate_Wooden、FarmCrate_Apple、FarmCrate_Carrot、Stall_Cart_Empty、Stall_Empty、Torch_Metal、Workbench）与 4 张 Trim 贴图，`unity/Assets/ThirdParty/QuaterniusProps/`（附授权文件）；用于中心空地道具和 A1 生产资产（2026-12-03 更正） |
| Quaternius Ultimate Modular Men（2022 年 2 月，整包免费） | Google Drive 公开文件夹（官网链接）打包，54,497,775 字节 | `License.txt`：CC0 1.0 | 阶段 4：只用了 Farmer、Worker 两个角色的 FBX（含 Legacy 动画 Walk / Idle / Interact，居民模型），`unity/Assets/ThirdParty/QuaterniusCharacters/`（附授权文件）；其余现代服装角色没有导入 |
| Poly Haven `leafy_grass`、`grass_path_2`、`dirt_aerial_02`（2k 漫反射 + 法线 JPG，6 个文件，MD5 与 API 一致） | 共 20,399,905 字节 | CC0（polyhaven.com/license） | **已在使用**：`unity/Assets/ThirdParty/PolyHaven/Resources/Ground/`，地面着色器的草地 / 土路 / 泥土贴图；A1 道路材质用 `dirt_aerial_02`（2026-12-03 更正） |
| Noto Sans CJK SC 2.004（`18_NotoSansSC.zip`，只解压 Regular、Bold、LICENSE） | 50,077,940 字节 | SIL OFL 1.1（包内 LICENSE） | 阶段 2 还没有用 |

所有 zip 通过完整性测试，没有绝对路径或 `..` 路径；没有运行包内任何文件。免费版里**没有**水井、木料堆；Ultimate Modular Women 只核对（存在，CC0，10 个角色），没有下载。
