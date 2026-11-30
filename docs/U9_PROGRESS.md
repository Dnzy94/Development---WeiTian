# U9 画面第二轮（指令 012）

只改显示层。没有改 Core、Runtime 的规则、参数、content、测试断言，也没有改 Core 空间数据。没有下载或导入任何外部资源：着色器、网格、纹理都由代码生成。所有数值都在 `unity/Assets/Resources/WeitianVisual.json`，标注为 **Provisional / Not User Frozen**。

测试环境：GTX 1060 6GB，D3D12，Quality Ultra，种子 12345，Normal 预设（25 人）。

## 改了什么

| 文件 | 内容 |
|---|---|
| `unity/Assets/Scripts/Presentation/WorldRenderer.cs` | 大改（备份在仓库外的 `scratchpad/before-012`）：分级细节区块、阴影策略、烘焙地面阴影、地图边缘林冠、田块配色与垄沟、屋顶分类型、烟囱与炊烟、暖色光晕、四种树形 |
| `unity/Assets/Scripts/Presentation/VisualMeshes.cs` | 合并网格加顶点色；新增圆锥、棱柱、八面体（低细节树冠） |
| `unity/Assets/Scripts/Presentation/VisualConfig.cs` | 新增 `lod`、`shadows`、`edge`、`smoke`、`glow` 五节；四季调色板新增树种色、林冠色、田块色；新增四种屋顶色；`forest.skirtCells` 从 6 改为 5 |
| `unity/Assets/Resources/WeitianFoliage.shader`（新） | 自写的植被着色器：顶点色调色板，雪只落在朝上的面，侧面略暗 |
| `unity/Assets/Resources/WeitianVisual.json` | 用编辑器菜单 `Write Visual Config Defaults` 重新生成：旧字段只有 `skirtCells` 改了，其余是新增字段 |
| `unity/Assets/Scripts/Debug/VisualCapture.cs` | 只用于测试。新增两种模式：`-weitianPerfBreakdown` 逐类关闭显示来量开销；`-weitianCaptureFuelOut` 用玩家命令暂停林业，让燃料自然耗尽后截图 |

## 方法要点

- **分级细节（LOD）**
  - 每 8×8 格是一个区块。装饰树和 Core 树都按区块合并成网格。
  - 区块离相机超过 430 m 时，换成低面数网格：阔叶树冠从二十面体换成八面体，针叶从两层七棱锥换成一个四棱锥；灌木和枯树换成最简形状。
- **Core 树**
  - 原来是 3504 个渲染器（每棵树一个树冠加一个树干），现在合并成每个区块三个网格。
  - 点选用的碰撞体仍然每棵一个，位置和大小与 011 相同，所以点选不受影响。
- **阴影**
  - 相机高于 200 m 时关闭实时阴影，改用烘进地面贴图的柔和阴影：每棵地图内的树和每座建筑一个影子，按同一个太阳角度偏移并拉长。
  - 相机低于 200 m 时开实时阴影：2 级级联，阴影距离为相机高度 × 1.6，近处的树用低细节网格投射阴影。
  - 地面、道路、田、院落、窗户不投射阴影。
- **地图边缘**
  - 地图外有一块起伏的远景林冠网格：近处每 25 m 一个点，越远越疏，一直延伸到 9 km。
  - 外围地面从"整块大平面"改成"只铺地图外的一圈"。实测这项和 LOD 距离收紧一起，在 1920 overview 省了约 0.23 ms。
  - 相机范围不变。
- **聚落级事实**
  - 炊烟、窗户暖光、地面暖色光晕用同一个条件：秋冬，并且 Player 层的燃料档位不是"空"。所有房屋一致，不分户。
- **田块**
  - 颜色只用现有的三种阶段（生长、成熟、空闲），按季节配色。
  - "播种"和"休耕"在 Player 层没有逐块的状态，所以不单独显示。
  - 地块的阶段来自 `WorldView` 原有的读取（011 之前就有）；本轮没有新增任何 Oracle 引用。

## 验收

| 项目 | 结果 |
|---|---|
| `dotnet test` | 1257/1257（没有新增 .NET 测试，已有测试不变） |
| verify | 全部通过 |
| Unity 构建 | Success，98,769,378 字节（010 时 98,685,966，+83 KB） |
| Standalone 自检 1920×1080 | 74/74 |
| Editor Play Mode 自检 | 74/74 |
| 真实点击（英文 1280 / 1920，中文 1280 / 1920） | 各 34/34 |
| StateHash（与 010 相同） | 世界摘要 `50AF8C4EE5A7358F`、存读档 `C9FB418B83AC15D3`、界面 vs 直接推进 `AB22002A64546F0F`、U4 往返 `52C241D761A77C8E`、居民摘要 `C470C287023E64D7` |

## 帧率（不锁帧，暂停，每个视角 5 秒）

| 分辨率 / 视角 | 011 之前 | 011 / 010 | 012 | 012 ÷ 011 之前 |
|---|---|---|---|---|
| 1920 overview | 1501–1509 | 574–584 | 1352–1496 | 90%–99% |
| 1920 wide | 683–686 | 539–552 | 1063–1139 | 155%–166% |
| 1280 overview | 1929–1994 | 1050–1054 | 2061–2270 | 103%–114% |
| 1280 wide | 715–723 | 689–697 | 1750–1815 | 242%–251% |

- 开垂直同步：两种分辨率、四季、两个视角，平均都是 60.0。
- 16 次测量中有 4 次最低帧为 30.0，即有一帧错过刷新，与 011 相同的现象；其余 12 次都在 59.9 以上。
- 原始数据：`unity/Logs/u9/{before,after,aftervsync,breakdown-before,breakdown-after}`。

## 截图

| 内容 | 路径 |
|---|---|
| 改前（011 / 010 的画面，从 u8 复制） | `unity/Logs/u9/before/` |
| 改后，四季 × overview / wide × 两种分辨率 | `unity/Logs/u9/after/` |
| 燃料有 / 无（同一局，第 180 / 255 天，秋） | `unity/Logs/u9/fuel/fuel-fuel-{lit,empty}-{overview,wide}-{1280x720,1920x1080}.png` |

## 已知问题

- 地图边缘：从一棵棵的树到平滑的林冠之间仍看得出一条分界。秋季远景林冠偏土黄、偏平，像平地。可以改 `WeitianVisual.json` 的 `autumn.canopyA`，不用改代码。
- 镜头跨过 200 m 高度时，实时阴影和地面阴影互换，会重画一次地面贴图（约十几毫秒，一次性），可能有一次轻微卡顿。没有专门测量。
- 烘焙阴影只画在地图内的地面上。地图外的装饰树没有地面阴影。
