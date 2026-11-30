# ADR-0014：S2b——气候的 C# 移植

状态：已采纳（S2b）　类别：技术决定；其中三项是对参考实现已知限制的忠实处理（见末尾）

- **`ClimateModel` 是纯函数**：结果只由 (种子, 气候参数, 全局日序号) 决定，与玩家行为、`TicksPerDay`、调用顺序无关。
  实例里只有年度倾向缓存（派生量，可重建，不存档）。全局日序号 `g = 年序号 * 360 + 年内第几天`，年序号 0 是预热年。
- **`ClimateSystem` 没有会变化的状态，`Update` 什么也不做**：「今天」由当前 tick 推导，`g = 360 + tick / TicksPerDay`，
  所以日界线正好落在 `tick % TicksPerDay == 0`，改变 `TicksPerDay` 不会改变任何一天的天气，
  读档后（包括在一天中间读档）不需要重建任何缓存。
- **存档只写入气候参数的指纹**（FNV-1a 64，覆盖全部气候参数）。读档时不一致则抛 `InvalidDataException`：
  用另一套气候参数的世界去读档会被明确拒绝，而不是悄悄得到另一套天气。
- **日历守卫**：气候模型固定为 12 个月 × 30 天。`SimConfig` 的 `DaysPerMonth` 与 `MonthsPerYear` 不是 30 与 12 时，
  `ClimateSystem.Attach` 抛 `InvalidOperationException`，不让两套日历悄悄错位。
- **视图**：玩家视图只有「今天的实际气温与降水」（亲眼所见）；年度倾向与任意一天的天气只在 Oracle 视图里。
- **解析**：`ParamFiles.ToClimateParams()` 只解析 calendar / temperature / tendency / precipitation 四段；
  forecast 与 signs 属于后续阶段（老人预报、强融雪干跑等），此阶段只做类别登记校验，不解析。
- **整数语义**：C# 的 `/` 向零截断，等同参考实现的 `tdiv`，所以气温噪声与湿度对阈值的位移不需要额外的除法辅助函数；
  降水量的两次取整（先按除数、再按湿度缩放）保持与参考实现相同的顺序，并用 `long` 防止中间量溢出。

## 忠实处理的参考实现限制（均为 Model limitation，未改动 Python 参考与夹具）

1. **极端门槛为 0 的退化行为**：`warm_range_01c = 1` 时 `1 * 800 / 1000 = 0`，每一年都算「极端」，
   「不连续极端年」规则把温暖倾向交替压成 -1 与 +1（夹具 `edge_cold_world` 前 4 年为 0, 1, -1, 1）。C# 完全复现。
2. **`days_per_year` 与 `spinup_years` 两个参数在参考实现里存在却没有被使用**（代码固定为 360 天、1 个预热年）。
   C# 把它们解析进 `ClimateParams`，但只接受 360 与 1，其他取值在 `Validate` 里被拒绝，而不是被悄悄忽略。
3. **`wet_range_permille > 1000` 在参考实现里会产生负降水**。C# 的 `Validate` 拒绝该取值（此守卫不影响任何有效参数）。
