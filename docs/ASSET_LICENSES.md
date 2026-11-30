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
