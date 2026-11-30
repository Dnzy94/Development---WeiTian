# U12 素材核对（指令 016 阶段 1，只读，没有下载任何东西）

核对日期 2026-11-30。方法：只读网页与公开 API（quaternius.com、itch.io、Poly Haven API、GitHub API / 原始授权文件），没有下载素材文件。"未写明"表示页面上找不到，需要下载后才能确认。

## 1. 汇总

| # | 素材 | 授权 | 免费？ | 版本 / 日期 | 下载体积 | 我们要用的东西 | 关键未知 |
|---|---|---|---|---|---|---|---|
| 1 | Quaternius **Fantasy Props MegaKit**（Standard 免费版） | CC0 1.0 | Standard 免费（itch "Name your own price"，没有写下限）；Pro $9.99、Source $14.99 | 2025 年 6 月；无版本号 | Standard 143 MB（Pro 249 MB、Source 545 MB） | 摊位、木桶、木箱、板车（页面文字与图片说明里提到） | 全套 211 个模型，免费版"94 个"，**页面没列出免费版具体有哪些**；水井、木料堆、花盆、灯笼、长凳、麻袋都"未写明" |
| 2 | Quaternius **Stylized Nature MegaKit**（Standard 免费版） | CC0 1.0 | Standard 免费；Pro $9.99、Source $14.99 | 2024 年 7 月 | Standard 99 MB（Pro 172 MB、Source 684 MB） | 40 种树、35 种植物和花、27 块岩石、草、灌木 | 免费版"81 个"，**具体是哪些未写明**；有无清楚树干、针叶树、冬季 / 积雪版本都未写明；风动着色器只在 Source（URP）里 |
| 3 | Poly Haven 纹理 3 张 | CC0（"Our assets are all licensed as CC0"，不要求署名） | 全部免费，无需登录 | — | 见第 4 节，每张 2k 漫反射 + 法线约 5–11 MB | 草地底色、泥路、泥土院子 | API 没有写是否无缝平铺（Poly Haven 纹理通常可平铺，导入后验证） |
| 4 | 风格化村民人物：推荐 Quaternius **Ultimate Modular Men Pack**；备选 **Universal Base Characters** + **Universal Animation Library** | 都是 CC0 1.0 | Modular Men：整包免费（"Just give me the Download"）；Universal Base：免费版只有 2 个基础人体 + 5 种发型（122 MB），完整版 $19.99 | Modular Men 2022 年 2 月；Universal Base 2025 年 8 月 | Modular Men 未写明；Universal Base Standard 122 MB | 走路 / 待机动画、可换衣服颜色 | Modular Men：11 个角色 × 4 个可换部件、24 段动画，但**动画名称、换色方法、面数未写明**；Universal Base 平均 1.3 万三角面、只是光身体（衣服要另一个包），动画包免费部分未写明 |
| 5 | **Noto Sans CJK SC**（= 思源黑体同源设计，Google Fonts 上叫 Noto Sans Simplified Chinese） | SIL OFL 1.1；授权文件里**没有声明保留字体名**，所以做子集后不必改名；子集必须附 OFL 授权文本 | 免费 | Sans 2.004（GitHub release 2022-01-27） | 只要简体：`18_NotoSansSC.zip` 50,077,940 字节（7 个字重的 SC 子集 OTF）；我们只用 Regular（可能加 Bold） | 界面中文统一字体 | 页面没写字形数；子集大小是估算（见第 6 节） |

## 2. Quaternius Fantasy Props MegaKit

- 来源：https://quaternius.com/packs/fantasypropsmegakit.html ，https://quaternius.itch.io/fantasy-props-megakit
- 授权原文：itch "Creative Commons Zero v1.0 Universal"，"Free to use in personal, educational and commercial projects. (CC0 License)"。
- 免费 / 付费：Standard "A portion of the kit is completely free"（图片说明 "94 completely free assets"）；Pro "The full kit but without any engine implementation or source files"；Source 含 Unity（URP）/ Unreal / Godot 工程和 .blend。
- 文件：`Fantasy Props MegaKit[Standard].zip` 143 MB。
- 内容：211 个模型；文字写明 "market stalls, chests, furniture"，图片说明提到 "carts, crates, barrels, market stalls"；"all 200 models use just 4 texture sets"。
- 格式：FBX、OBJ、glTF（Blend 只在 Source）。
- 导入方式：与 014 的 Medieval Village MegaKit 相同——解压到仓库外，只把用到的 FBX 和贴图复制进 `unity/Assets/ThirdParty/QuaterniusFantasyProps/`，用现有 `MegaKitEditor` 的导入设置（压缩贴图、开 Read/Write、GPU 实例化），用内置渲染管线的 Standard 材质（不用 URP 工程）。
- 风险：014 的经验是 Medieval Village 免费版"只含建筑模块和少量道具"。这次免费版具体有哪些也要下载后才知道；如果水井、木料堆不在免费版里，按指令写"缺"，不付费。

## 3. Quaternius Stylized Nature MegaKit

- 来源：https://quaternius.com/packs/stylizednaturemegakit.html ，https://quaternius.itch.io/stylized-nature-megakit
- 授权：CC0（同上）。
- 免费 / 付费：Standard 免费 "81 completely free assets"；Pro / Source 同上结构。
- 文件：`Stylized Nature MegaKit[Standard].zip` 99 MB。
- 内容：116 个模型（页面另有 110+ / 118 的说法，不一致）："40 Tree models, 35 plants and flowers, 27 rocks"，另有草、灌木；树叶可换 7 种；预览图说明提到 "dry trees"（枯树）。
- 格式：FBX、OBJ、glTF（Blend 只在 Source）。风与风格化着色只在 Source（URP 着色器），我们用不上，需要自己的着色器（012 的 Foliage 着色器可改）。
- 导入方式：同上，放 `unity/Assets/ThirdParty/QuaterniusNature/`；树用合并网格 + 两级细节（沿用 012 的区块 LOD）或 GPU 实例化。
- 风险：免费版里是否有针叶树、是否有清楚的树干，页面没写；冬季积雪要自己在着色器里做（012 起已有按法线积雪的做法）。

## 4. Poly Haven 纹理（CC0）

授权页 https://polyhaven.com/license ："Our assets are all licensed as CC0"，"You do not need to give credit or attribution"。

| 用途 | 素材 | 页面 | 作者 | 尺寸说明 | 1k 漫反射 / 法线（字节） | 2k 漫反射 / 法线（字节） |
|---|---|---|---|---|---|---|
| 草地底色（绿） | Leafy Grass `leafy_grass` | https://polyhaven.com/a/leafy_grass | 未在报告里列出 | 无实际尺寸字段 | 1,195,394 / 1,466,049 | 4,766,204 / 6,047,262 |
| 泥路 | Grass Path 2 `grass_path_2` | https://polyhaven.com/a/grass_path_2 | 未列出 | 无实际尺寸字段 | 716,010 / 831,959 | 2,788,295 / 2,506,245 |
| 院子泥土 | Dirt Aerial 02 `dirt_aerial_02` | https://polyhaven.com/a/dirt_aerial_02 | Rob Tuytel | 20 m × 20 m | 431,838 / 607,060 | 1,723,913 / 2,567,986 |
| 备选泥土 | Brown Mud 02 `brown_mud_02` | https://polyhaven.com/a/brown_mud_02 | 未列出 | 不明（"1,2"） | 527,741 / 1,397,011 | 2,163,682 / 4,234,657 |

- 建议下 2k 的漫反射 + 法线（共约 20 MB），导入时压缩到 1024，混合到现有地面贴图（贴图仍由 Core 地形决定颜色分区）。
- 注意：Leafy Grass 带落叶和小枝；Grass Path 2 带石子。导入后看效果，不合适就退回备选。

## 5. 村民人物

| 候选 | 页面 | 授权 | 免费部分 | 体积 | 动画 | 换衣服颜色 | 判断 |
|---|---|---|---|---|---|---|---|
| **Ultimate Modular Men Pack**（推荐先试） | https://quaternius.com/packs/ultimatemodularcharacters.html | CC0 | 整包（"Just give me the Download"，没有分级） | 未写明 | "24 animations"（名称未写明） | 未写明（11 个角色，每个分成 4 个可换部件） | 一个包就有人物和动画；风格与 MegaKit 是否搭要下载后看 |
| Universal Base Characters | https://quaternius.com/packs/universalbasecharacters.html ，https://quaternius.itch.io/universal-base-characters | CC0 | "2 base models and 5 hairstyles completely free" | Standard 122 MB | 本身没有，要配 Universal Animation Library（免费部分"a portion"，未写明有无走路） | 皮肤 / 眼睛换色只在 Source；衣服要另一个包（Modular Character Outfits - Fantasy，免费部分未写明） | 质量高但要三个包拼；平均 1.3 万三角面，35 个居民约 45 万三角面 |
| Ultimate Animated Character Pack（2019） | https://quaternius.com/packs/ultimatedanimatedcharacter.html | CC0 | 整包免费 | 未写明 | "50+ different animated characters" | 未写明 | 较老，没有 glTF |

- 我们的居民目前没有动画系统（位置由表现层插值）。人物模型接上走路动画需要 Animator，30–35 人的开销不大。
- 如果都不合适或没获批，按指令做程序人形（头、身体、腿、衣服颜色）。
- 女性角色包（Ultimate Modular Women）是否存在没有核对。

## 6. 中文字体（Noto Sans CJK SC，SIL OFL 1.1）

- 来源：https://github.com/notofonts/noto-cjk （授权文件 https://raw.githubusercontent.com/notofonts/noto-cjk/main/Sans/LICENSE ，release Sans2.004）。
- 授权要点（OFL 1.1）：可以随软件打包、嵌入（"can be bundled, embedded, redistributed and/or sold with any software"），但不能单独售卖字体；每份副本要附版权声明和授权文本；子集属于"修改版"，仍须用 OFL；授权文件里没有声明保留字体名（RFN），所以子集不必改名（保险起见可在文件名里写明 subset）。
- 下载：只需 `18_NotoSansSC.zip`（50,077,940 字节，7 个字重的简体子集 OTF），只取 Regular（Bold 视需要）。不用可变字体（release 说明里提醒 Windows 10/11 处理 CFF2 可变字体有显示错误）。
- 用到的字：现在 Runtime 与 Unity 脚本的字符串里共有 **455 个不同的汉字 / 全角符号**（扫描源码字符串得出；居民姓名也在其中）。
- 子集大小（估算，未实测）：只含这 455 个字加 ASCII 约 0.2–0.4 MB；如果为以后加字预留常用 3,500 字，约 1.5–2.5 MB。
- 生成子集：本机已装 fontTools 4.58.5（`pyftsubset`），不需要再下载工具；会附一个脚本，从源码扫描用到的字后重新生成。
- 导入：子集 OTF 放 `unity/Assets/ThirdParty/NotoSansSC/`（附 OFL.txt），界面字体从系统字体改成这个字体（IMGUI 的 Font 资源）。

## 7. 用了这些素材之后仍然缺的东西

- **码头 / 高脚仓**：几个包的页面都没写有码头、木桩平台。打算用现有 MegaKit 木板墙、木柱和程序网格拼（阶段 3）。
- **水井、木料堆、花盆、灯笼、火堆**：Fantasy Props 页面没写，免费版里有没有更不知道。木料堆可以用现有的原木圆柱或 Nature 包里的树干拼；火堆可以程序做。
- **冬季积雪树、落叶树枝**：Nature 包页面没写冬季版本，要自己在着色器里做积雪；落叶的枯枝要靠包里的"dry trees"（如果在免费版里）。
- **烟、火、暖光**：不靠素材，程序做（粒子 / 贴图）。
- **远山剪影**：不靠素材，程序做。
- **女性 / 儿童村民**：没核对；Modular Men 只有男性。
- **成块农田的作物模型**：Nature 包里有植物，但不一定有庄稼；可能只能用贴图画垄与作物行。

## 8. 需要 Danny 逐项批准的下载

| # | 文件 | 体积 | 放哪里 |
|---|---|---|---|
| 1 | `Fantasy Props MegaKit[Standard].zip`（免费版） | 143 MB | `D:\GameDev\_downloads\016\`（仓库外），只把用到的复制进仓库 |
| 2 | `Stylized Nature MegaKit[Standard].zip`（免费版） | 99 MB | 同上 |
| 3 | Poly Haven `leafy_grass`、`grass_path_2`、`dirt_aerial_02`（备选 `brown_mud_02`）2k 漫反射 + 法线 JPG | 约 20 MB（加备选约 27 MB） | 同上 |
| 4 | Ultimate Modular Men Pack（免费整包）；可选 Universal Base Characters Standard（122 MB） | Modular Men 体积未写明 | 同上 |
| 5 | `18_NotoSansSC.zip` | 50 MB | 同上，只取 Regular 做子集，子集与 OFL.txt 进仓库 |
