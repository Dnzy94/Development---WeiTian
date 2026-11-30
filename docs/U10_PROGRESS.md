# U10 画面第三轮（指令 014）

只改显示层。没有改 Core、Runtime 的模拟规则、参数、content、测试断言，也没有改 Core 空间数据。Runtime 里只在字符串表（`UiText.cs`）加了新键。素材全是 CC0，来源与授权见 `docs/ASSET_LICENSES.md`，映射见 `docs/U10_ASSET_MAPPING.md`。

测试环境：GTX 1060 6GB，D3D12，Ultra 画质，种子 12345，Normal 预设。改动前备份在仓库外的 `scratchpad/before-014`。

## 做了什么

| 内容 | 文件 |
|---|---|
| 房屋与建筑换成 MegaKit 模型：同类建筑共用合并网格，位置、碰撞体、点选与 012 一致；门朝向聚落中心（取最接近的四个方向）；屋顶三种颜色；窗玻璃仍由聚落级燃料驱动 | `Presentation/MegaKit.cs`（新）、`WorldRenderer.cs`（`BuildModelShape`） |
| 选中建筑的白色描边（反向外壳着色器，法线按位置平均，描边宽度约 2.5 像素） | `Resources/WeitianOutline.shader`（新）、`WorldRenderer.UpdateOutline` |
| 细节物件：栅栏、木箱、板车、石块（只用包里有的）；确定性、不压路、不压建筑；近处才显示 | `WorldRenderer.BuildProps` |
| 踩出的泥土圈：画进地面贴图，取代 012 的方块院落 | `WorldRenderer.BuildDirtMask` / `PaintGround` |
| 图标化顶栏：分组小标题（时间 / 人口 / 库存）；粮食、燃料、木材的程序绘制图标（Kenney 包里没有）；人口、资源、工作按钮带 Kenney 图标；悬停显示本地化名称与昨天的收支 | `UI/IconSet.cs`（新）、`UI/PlayerHud.cs`（`DrawTopBar`，顶栏 44 → 56 px，抽屉底部边距 40 → 28 px 补回高度） |
| 字符串表：顶栏分组、按钮、资源名（13 个）、暂停；中英文键相同 | `src/Colony.Runtime/UiText.cs` |
| 导入设置与材质生成：贴图 1024 并压缩、FBX 开启 Read/Write、11 个材质开启 GPU 实例化 | `Editor/MegaKitEditor.cs`（新）；`ThirdParty/QuaterniusMedievalVillage/Resources/MedievalMats/` |
| 参数：`models`、`props`、`dirtRing` 三节（Provisional） | `Presentation/VisualConfig.cs`、`Resources/WeitianVisual.json` |
| 测试工具：`-weitianCaptureClose [-weitianCaptureDays …]`（各季近景，含选中描边） | `Debug/VisualCapture.cs` |

012 的炊烟同时调小了（球体半径 2.2 → 1.25，每根烟囱 5 → 7 团），因为换成真烟囱后原来的大白球显得突兀。

## 验收

| 项目 | 结果 |
|---|---|
| `dotnet test` | 1257/1257（已有测试不变，没有新增 .NET 测试） |
| verify | 全部通过 |
| Unity 构建 | 成功，116,013,998 字节（012 时 98,769,378，+16.4 MB） |
| Standalone 自检（1920×1080） | 74/74 |
| Editor Play Mode 自检 | 74/74 |
| 真实点击（英文 1280 / 1920，中文 1280 / 1920） | 各 34/34 |
| StateHash（与 012 相同） | 世界摘要 `50AF8C4EE5A7358F`、存读档 `C9FB418B83AC15D3`、界面 vs 直接推进 `AB22002A64546F0F`、U4 往返 `52C241D761A77C8E`、居民摘要 `C470C287023E64D7` |

真实点击第一次在 1280×720 英文下有 1 项失败（"Fewer protected"，教育按钮被顶栏加高后挤出抽屉可见区域）。把抽屉底部边距从 40 改成 28 后，4 种配置都是 34/34。

## 帧率（不锁帧，暂停，每个视角 5 秒；种子 12345）

| 分辨率 / 视角 | 012 完成时 | 014 | 014 ÷ 012 |
|---|---|---|---|
| 1920 overview | 1352–1496 | 1184–1325 | 87%–89% |
| 1920 wide | 1063–1139 | 996–1069 | 91%–94% |
| 1280 overview | 2061–2270 | 1845–1938 | 84%–91% |
| 1280 wide | 1750–1815 | 1625–1688 | 92%–94% |

开垂直同步：两种分辨率、四季、两个视角，平均都是 60.0，最低帧 53.6 FPS（没有出现 012 里偶发的 30 FPS）。数据：`unity/Logs/u10/after/`、`unity/Logs/u10/aftervsync/`。

## 截图

| 内容 | 路径 |
|---|---|
| 改前（012 的构建，同一视角）近景 | `unity/Logs/u10/before/` |
| 改后近景（房屋、仓库、各岗位建筑、聚落中心；四季 × 两种分辨率；含选中描边） | `unity/Logs/u10/afterclose/` |
| 改后 overview / wide（四季 × 两种分辨率） | `unity/Logs/u10/after/` |
| 012 完成时的 overview / wide（对照） | `unity/Logs/u9/after/` |
| 中文顶栏 | `unity/Logs/u9/c2z/` |

## 还差什么（对照参考截图的诚实评价）

- **建筑**：模块质量不错，木骨架、灰泥、瓦屋顶、烟囱、窗板都有，近看已经接近 Foundation 的感觉。差别：Foundation 的房屋形状多样（二层、挑檐、塔楼、老虎窗），我们现在是同一个长方形脊屋顶；所有建筑朝向只有四个方向，沿路成排而不是有机散落（这是 Danny 选的 Settlement Survival 式布局，所以问题不大）；免费版没有茅草屋顶，草棚做不出来；采石场和农田没有模型。
- **细节物件**：只有栅栏、木箱、板车、石块，数量也少（种子 12345 的开局共 119 件，分布在 6 座民居、仓库和各岗位建筑周围）。Foundation 的"生活感"靠的是木桶、摊位、水井、花丛、木料堆、晾晒架，这些免费版里都没有。这是目前和参考图差距最大的地方。
- **地面**：泥土圈和泥路有了，但分辨率低（每格 16 像素，约 3 米 / 像素），边缘是模糊的一圈，不像踩出来的草地；没有石块镶边、没有花丛、草地颜色变化很小。
- **树**：012 的低多边形树冠没有换。没有树干的团块在近景里很突兀，与新建筑的质感不匹配（近景图里最明显）。
- **界面**：顶栏有图标和分组了，方向对。差别：Foundation 的面板有更多纹理和装饰边，我们仍是纯色块；资源图标是程序画的，比较简单；右侧详情面板、抽屉都没有改（没有人物头像、没有图标按钮）。

## 已知问题

- 描边是反向外壳：屋顶瓦片边缘处偶有细小缺口，不是完美的轮廓线。
- 炊烟仍是低多边形的白球，近看比较粗糙。
- 相机高度在 200 m 上下时，实时阴影与画进地面的阴影互换（012 起的取舍），建筑投影的形状会有变化。
