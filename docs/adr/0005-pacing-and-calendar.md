# ADR-0005：节奏与日历

状态：已采纳（M0）

- **日历结构**（`TicksPerDay`、`DaysPerMonth`、`MonthsPerYear`）在 `SimConfig`，来自 `content/sim.json`，属于模拟层。
  默认：每天 4 tick，每月 30 天，每年 12 个月，即每年 1440 tick；每 3 个月一个季节，春季为年初。
- **节奏**（每个阶段一游戏年等于多少真实秒、速度倍率）在 `PacingProfile`，来自 `content/pacing.json`，属于驱动层。
  默认 Early 840 秒、Mid 1200 秒、Late 1500 秒（即 14、20、25 分钟）。
- 节奏**不进入模拟核心**：修改它只改变每秒推进多少 tick，不改变模拟结果，也不破坏回放（`ContentTests` 验证）。
- 阶段（Early / Mid / Late）将是模拟状态，M0 尚无；`PacingProfile` 目前由调用方传入阶段。
- **对 v3 文档的更正**：D6 里的「游戏周」应读作「游戏月」。一年 52 周会使 Early 一周只有约 16 秒；
  一年 12 个月时 Early 一个月约 70 秒，与 D6 的体感描述一致。玩家的规划单位是「月」。
