# ADR-0013：S2a——参数加载、类别强制与地形移植

状态：已采纳（S2a）　类别：技术决定

- **Core 只接收 typed 数据，不依赖 JSON。** `WorldParams` 是纯数据类（字段与 `world.json` 一一对应）；
  解析放在 IO 层的 `ParamFiles`，用 `JObject` 手工取值，**不用基于反射的反序列化**（对 IL2CPP 裁剪更稳）。
  架构规则测试新增一条：Core 源码里不得出现 `Newtonsoft`、`JObject`、`JToken`、`JsonConvert`。
- **参数类别强制**：`ParamCatalog`（IO 层）登记全部 87 个参数的类别（tech 21 / calib 16 / design 50）。
  `ParamFiles.Validate()` 要求「文件里的每个参数都已登记，登记的每个参数文件里都有」，否则抛异常并列出具体路径。
  **登记表由 `tools/gen_param_catalog.py` 从 Python 的 `PARAM_KINDS` 生成**，避免手抄出错；
  测试再与 `expected_v0/param_kinds.json` 逐项对照。类别变化需要先写 ADR。
- **叶子参数的定义与 Python 一致**：展开到 `file.section.key` 三层，第三层的值（数字、数组、对象）整体算一个参数。
- **`KeyedNoise` 无缓存、无状态**：Python 参考实现里的噪声缓存只是性能优化，不影响结果；C# 直接重算，避免引入实例状态。
- **`TerrainGen.Generate(seed, params)` 是纯函数**，忠实对应 `m1_ref.gen_terrain`，不「改进」任何行为。
  `TerrainValidation` 的 9 个检查项名字与参考实现完全一致，测试按名字逐项对照。
- **忠实移植的已知边界行为（Model limitation，保持原样）**：越界回拉的实现使河道中心线在 `river_x_min == river_x_max` 时
  可以比声明范围各多出一格（夹具 `edge_terrain_river_right_edge` 中 xc 出现 28 与 30）；默认参数下不会发生。
- 技术测试只读 `tests/Fixtures/params_v0` 与 `expected_v0`（ADR-0012）。`FixtureIsolationTests` 自动保证没有测试文件读取
  `content/` 里的 world / climate / water / land 参数。
