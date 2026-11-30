using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Colony.Core.Kernel;
using Colony.Core.Lifecycle;
using Colony.Core.Population;
using Colony.Core.Storage;
using Colony.Core.Agriculture;
using Colony.Core.Workforce;
using Colony.Core.Workshop;
using Colony.IO;
using Colony.Runtime;

namespace Colony.Harness
{
    /// <summary>
    /// U5.1 Hard Fuel Fairness Check（只读审计）：燃料"短缺"到底是什么、有多严重、伤不伤人、玩家现有手段能不能缓解。
    /// 取暖满足度 = WorkshopOracleView.LastFuelPermille（当天取暖需求被满足的千分比，Core 用它驱动寒冷的健康后果）。
    /// 玩家手段都走玩家路径（ManagementController）；"额外燃料订单"走 U5.1 开放的 ManagementController.OrderFuel（现有 Core 命令 33），与界面按钮同一路径。
    /// </summary>
    internal static partial class Program
    {
        private sealed class FuelLever
        {
            public string Name, Description, Preset;
            public Action<ManagementController> Setup;
            /// <summary>每年这些游戏日（年内日）提交一张额外烧柴订单（批数）。</summary>
            public int[] OrderDays = new int[0];
            public int OrderBatches;
            /// <summary>玩家代理：每 5 天看一次警告；出现燃料警告（fuel_winter / fuel_low / fuel_none）、且排着的燃料不到一张按钮单时，按一次 Order fuel。</summary>
            public bool ReactToWarnings;
        }

        private static int CmdHardFuel(Dictionary<string, string> o)
        {
            string content = Opt(o, "content", "content");
            ulong first, last;
            ParseSeeds(Opt(o, "seeds", "1-100"), out first, out last);
            int years = int.Parse(Opt(o, "years", "5"), CultureInfo.InvariantCulture);
            List<FuelLever> levers = new List<FuelLever>
            {
                new FuelLever { Name = "normal-default", Preset = "normal", Description = "Normal 默认（参照）" },
                new FuelLever { Name = "hard-default", Preset = "hard", Description = "Hard 默认，不干预" },
                new FuelLever { Name = "hard-forestry-critical", Preset = "hard", Description = "伐木 Critical（U4 优先级）", Setup = m => m.SetTier(Job.Forestry, PriorityTier.Critical) },
                new FuelLever { Name = "hard-forestry-5", Preset = "hard", Description = "伐木目标 3 → 5（U4 目标）", Setup = m => m.SetTarget(Job.Forestry, 5) },
                new FuelLever { Name = "hard-forestry-all-in", Preset = "hard", Description = "伐木 Critical + 目标 6，采石 / 纺织 0（U4 全部手段）", Setup = m => { m.SetTier(Job.Forestry, PriorityTier.Critical); m.SetTarget(Job.Forestry, 6); m.SetTarget(Job.Mining, 0); m.SetTarget(Job.Textile, 0); } },
                new FuelLever { Name = "hard-extra-orders", Preset = "hard", Description = "每年夏末秋初（第 180、210、240 天）各按一次 Order fuel（U5.1 界面按钮，每次 30 批）", OrderDays = new[] { 180, 210, 240 }, OrderBatches = ManagementController.FuelOrderBatches },
                new FuelLever { Name = "hard-orders+forestry", Preset = "hard", Description = "额外订单 + 伐木 Critical + 目标 5", Setup = m => { m.SetTier(Job.Forestry, PriorityTier.Critical); m.SetTarget(Job.Forestry, 5); }, OrderDays = new[] { 180, 210, 240 }, OrderBatches = ManagementController.FuelOrderBatches },
                new FuelLever { Name = "hard-warning-reactive", Preset = "hard", Description = "只看警告：出现 Prepare fuel for winter / 燃料不足警告时按 Order fuel（每 5 天看一次）", ReactToWarnings = true },
            };
            UiParams ui = UiParamFile.Read(Path.Combine(content, "ui.json"));
            string wpp = Opt(o, "winter-per-person", null);   // 只为校准冬前提示阈值（不改 content）
            if (wpp != null) ui.Warning.WinterFuelPerPerson = int.Parse(wpp, CultureInfo.InvariantCulture);
            string only = Opt(o, "levers", null);
            if (only != null) levers = levers.FindAll(x => Array.IndexOf(only.Split(','), x.Name) >= 0);
            string[] cols = { "extinct", "pop_start", "pop_end", "deaths", "deaths_cold", "deficit_days", "deficit_lt500_days", "zero_fuel_days", "unmet_fuel_units",
                              "episodes", "episode_longest", "fuel_produced", "forestry_workers_x10", "fuel_batches", "winter_warn_days", "presses" };
            StringBuilder csv = new StringBuilder("lever,seed," + string.Join(",", cols) + "\n");
            Dictionary<string, List<long[]>> all = new Dictionary<string, List<long[]>>();
            foreach (FuelLever l in levers)
            {
                List<long[]> rows = new List<long[]>();
                for (ulong seed = first; seed <= last; seed++)
                {
                    GameSession s = new GameSession(content, seed, l.Preset);
                    ManagementController m = new ManagementController(s);
                    if (l.Setup != null) l.Setup(m);
                    SettlementView view = new SettlementView(s, new ResidentView(s), ui);
                    view.AttachManagement(m);
                    Simulation sim = s.Simulation;
                    PopulationOracleView pop = sim.Oracle.Get<PopulationOracleView>();
                    StorageOracleView st = sim.Oracle.Get<StorageOracleView>();
                    WorkshopOracleView ws = sim.Oracle.Get<WorkshopOracleView>();
                    WorkforceOracleView wf = sim.Oracle.Get<WorkforceOracleView>();
                    LifecycleOracleView life = sim.Oracle.Get<LifecycleOracleView>();
                    long[] v = new long[cols.Length];
                    v[1] = pop.AliveCount;
                    long d0 = life.DeathsTotal;
                    int run = 0;
                    long forestry = 0;
                    int days = 0;
                    for (int day = 0; day < years * 360; day++)
                    {
                        foreach (int od in l.OrderDays) if (day % 360 == od && m.OrderFuel(l.OrderBatches).Submitted) v[15]++;   // 玩家路径（与界面按钮相同）
                        if (day % 5 == 0)
                        {
                            view.Refresh();
                            bool fuelWarning = false;
                            foreach (SettlementWarning w in view.Warnings)
                            {
                                if (w.Code == "fuel_winter") v[14] += 5;
                                if (w.Code == "fuel_low" || w.Code == "fuel_none" || w.Code == "fuel_winter") fuelWarning = true;
                            }
                            if (l.ReactToWarnings && fuelWarning && !m.FuelOrderPending && m.QueuedFuelBatches < ManagementController.FuelOrderBatches
                                && m.OrderFuel(ManagementController.FuelOrderBatches).Submitted) v[15]++;
                        }
                        s.StepDays(1);
                        days++;
                        if (pop.AliveCount == 0) { v[0] = 1; break; }
                        int sat = ws.LastFuelPermille;
                        long shortMilli = st.LastDayFlow(ResourceKind.Fuel, FlowCause.Shortage);
                        bool deficit = shortMilli > 0;
                        if (deficit) { v[5]++; v[8] += shortMilli; run++; if (run == 1) v[9]++; v[10] = Math.Max(v[10], run); } else run = 0;
                        if (deficit && sat < 500) v[6]++;
                        if (st.Stock(ResourceKind.Fuel) == 0) v[7]++;
                        forestry += wf.Filled(Job.Forestry);
                    }
                    v[2] = pop.AliveCount; v[3] = life.DeathsTotal - d0;
                    for (int id = 1; id <= pop.PersonCount; id++)
                        if (pop.HouseholdOf(id) != 0 && !pop.IsAlive(id) && life.CauseCount(id) > 0 && life.CauseAt(id, 0) == Colony.Core.Lifecycle.Cause.Cold) v[4]++;
                    v[8] /= 1000;
                    v[11] = st.Produced(ResourceKind.Fuel) / 1000;
                    v[12] = forestry * 10 / Math.Max(1, days);
                    v[13] = ws.BatchesDone(Craft.BurnFuel);
                    rows.Add(v);
                    csv.Append(l.Name).Append(',').Append(seed.ToString(CultureInfo.InvariantCulture));
                    foreach (long x in v) csv.Append(',').Append(x.ToString(CultureInfo.InvariantCulture));
                    csv.Append('\n');
                }
                all[l.Name] = rows;
                Console.WriteLine(l.Name + " 完成");
            }

            StringBuilder md = new StringBuilder("## Hard Fuel Fairness Check（种子 " + first + "–" + last + "，每个 " + years + " 年）\n\n");
            md.Append("取暖满足度 = Core 当天取暖需求被满足的比例；\"缺口日\" = 当天取暖需求没被完全满足（Core 账本 fuel Shortage > 0）。\n\n");
            md.Append("| Lever | 描述 | 有缺口的聚落 | 缺口日（均值） | 满足度 < 50% 的日（均值） | 燃料为 0 的日（均值） | 最长连续缺口（均值 / 最大） | 缺口段数（均值） | 缺口总量（均值） | 寒冷死亡（均值） | 死亡（均值） | 期末人口 | 灭绝 | 烧柴批数 | 伐木人数（日均） | 冬前提示天数（均值） | 按钮次数（均值） |\n");
            md.Append("|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|\n");
            foreach (FuelLever l in levers)
            {
                List<long[]> r = all[l.Name];
                Func<int, double> mean = c => { double s = 0; foreach (long[] x in r) s += x[c]; return s / r.Count; };
                int withDeficit = 0, extinct = 0; long maxRun = 0;
                foreach (long[] x in r) { if (x[5] > 0) withDeficit++; if (x[0] == 1) extinct++; maxRun = Math.Max(maxRun, x[10]); }
                md.Append("| ").Append(l.Name).Append(" | ").Append(l.Description).Append(" | ").Append(withDeficit)
                  .Append(" | ").Append(F1u(mean(5))).Append(" | ").Append(F1u(mean(6))).Append(" | ").Append(F1u(mean(7)))
                  .Append(" | ").Append(F1u(mean(10))).Append(" / ").Append(maxRun).Append(" | ").Append(F1u(mean(9))).Append(" | ").Append(F1u(mean(8)))
                  .Append(" | ").Append(F1u(mean(4))).Append(" | ").Append(F1u(mean(3))).Append(" | ").Append(F1u(mean(2))).Append(" | ").Append(extinct)
                  .Append(" | ").Append(F1u(mean(13))).Append(" | ").Append(F1u(mean(12) / 10)).Append(" | ").Append(F1u(mean(14))).Append(" | ").Append(F1u(mean(15))).Append(" |\n");
            }
            // Hard 默认：有缺口 vs 没缺口的聚落，寒冷死亡对比（缺口是否真的伤人）
            List<long[]> hd = all.ContainsKey("hard-default") ? all["hard-default"] : new List<long[]>();
            double coldWith = 0, coldWithout = 0; int nWith = 0, nWithout = 0;
            foreach (long[] x in hd) { if (x[5] > 0) { coldWith += x[4]; nWith++; } else { coldWithout += x[4]; nWithout++; } }
            md.Append("\nHard 默认：有取暖缺口的聚落 ").Append(nWith).Append(" 个，平均寒冷死亡 ").Append(F1u(nWith == 0 ? 0 : coldWith / nWith))
              .Append("；没有缺口的 ").Append(nWithout).Append(" 个，平均寒冷死亡 ").Append(F1u(nWithout == 0 ? 0 : coldWithout / nWithout)).Append("。\n");
            Console.WriteLine(md.ToString());
            string outPrefix = Opt(o, "out", null);
            if (outPrefix != null)
            {
                File.WriteAllText(outPrefix + ".csv", csv.ToString(), new UTF8Encoding(false));
                File.WriteAllText(outPrefix + "-summary.md", md.ToString(), new UTF8Encoding(false));
            }
            return 0;
        }

        private static string F1u(double x) { return x.ToString("0.0", CultureInfo.InvariantCulture); }
    }
}
