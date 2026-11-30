using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Colony.Core.Agriculture;
using Colony.Core.Kernel;
using Colony.Core.Lifecycle;
using Colony.Core.Population;
using Colony.Core.Storage;
using Colony.Core.Workforce;
using Colony.Core.Workshop;
using Colony.IO;
using Colony.Runtime;

namespace Colony.Harness
{
    /// <summary>
    /// U5.1 收尾：燃料公平性（Easy / Normal / Hard × 5 种玩家行为）。只读审计，所有玩家操作都走 ManagementController（与界面按钮相同的路径）。
    /// 玩家代理每 5 个游戏日看一次警告（SettlementView，玩家能看到的同一份警告）。
    /// 年内日：春 0–89、夏 90–179、秋 180–269、冬 270–359。"那个冬天的冷期" = 当年第 270 天到次年第 89 天。
    /// </summary>
    internal static partial class Program
    {
        private sealed class FuelBehavior
        {
            public string Name, Definition;
            public int[] OrderDays = new int[0];
            public int OrderBatches;
            public bool ReactToWarnings;
            public bool Forestry;
        }

        // 每个聚落的列
        private const int CExtinct = 0, CZeroDays = 1, CDeficitDays = 2, CColdDeaths = 3, CDeaths = 4, CEpisodes = 5, CEpisodeDaysRecovered = 6,
            CEpisodesRecovered = 7, CEpisodeMax = 8, CUnrecovered = 9, CPresses = 10, CFuelBatches = 11, CTimberBatches = 12, CLumberBatches = 13,
            CToolBatches = 14, CCancelled = 15, CTimberZeroDays = 16, CAutumnWarnYears = 17, CWinterWarnYears = 18, CFalseAlarmYears = 19,
            CMissedYears = 20, CYears = 21, CPopEnd = 22, CUnmet = 23, CColdYears = 24, CCount = 25;

        private static readonly string[] FuelCols = { "extinct", "zero_fuel_days", "deficit_days", "cold_deaths", "deaths", "episodes", "episode_days_recovered",
            "episodes_recovered", "episode_max", "episodes_unrecovered", "presses", "fuel_batches", "timber_batches", "lumber_batches", "tool_batches",
            "orders_cancelled", "timber_zero_days", "autumn_warn_years", "winter_warn_years", "autumn_false_alarm_years", "deficit_without_autumn_warn_years",
            "years", "pop_end", "unmet_fuel_units", "cold_period_deficit_years" };

        private static List<FuelBehavior> FuelBehaviors()
        {
            int b = ManagementController.FuelOrderBatches;
            return new List<FuelBehavior>
            {
                new FuelBehavior { Name = "1-none", Definition = "完全不操作" },
                new FuelBehavior { Name = "2-warnings", ReactToWarnings = true,
                    Definition = "只按警告：每 5 天看一次警告；出现 Prepare fuel for winter（秋季）或 Fuel is running low / No fuel left（任何季节），且没有正在等待的燃料单、已排的燃料单不足 " + b + " 批时，按一次 Order fuel（+" + b + " 批）" },
                new FuelBehavior { Name = "3-autumn-x3", OrderDays = new[] { 180, 210, 240 }, OrderBatches = b,
                    Definition = "每年秋季固定按 N = 3 次 Order fuel（年内第 180、210、240 天，每次 " + b + " 批），不看警告" },
                new FuelBehavior { Name = "4-autumn-x3+forestry", OrderDays = new[] { 180, 210, 240 }, OrderBatches = b, Forestry = true,
                    Definition = "第 3 行 + 开局把伐木设为 Critical、目标 5" },
                new FuelBehavior { Name = "5-autumn-3x45", OrderDays = new[] { 180, 210, 240 }, OrderBatches = 45,
                    Definition = "每年秋季 3 张 45 批单（共 135 批；早期汇报的\"69→4\"即此行为）：每年第 180、210、240 天各下一张 45 批烧柴单（同一 Core 命令 33，经 ManagementController.OrderFuel(45)；界面按钮每次 30 批，相当于每次按 1.5 下）" },
            };
        }

        private static int CmdFuelFairness(Dictionary<string, string> o)
        {
            string content = Opt(o, "content", "content");
            ulong first, last;
            ParseSeeds(Opt(o, "seeds", "1-100"), out first, out last);
            int years = int.Parse(Opt(o, "years", "5"), CultureInfo.InvariantCulture);
            string[] presets = Opt(o, "presets", "easy,normal,hard").Split(',');
            UiParams ui = UiParamFile.Read(Path.Combine(content, "ui.json"));
            List<FuelBehavior> behaviors = FuelBehaviors();

            StringBuilder csv = new StringBuilder("preset,behavior,seed," + string.Join(",", FuelCols) + "\n");
            Dictionary<string, List<long[]>> all = new Dictionary<string, List<long[]>>();
            foreach (string preset in presets)
                foreach (FuelBehavior b in behaviors)
                {
                    List<long[]> rows = new List<long[]>();
                    for (ulong seed = first; seed <= last; seed++)
                    {
                        long[] v = RunFuelOne(content, preset, b, seed, years, ui);
                        rows.Add(v);
                        csv.Append(preset).Append(',').Append(b.Name).Append(',').Append(seed.ToString(CultureInfo.InvariantCulture));
                        foreach (long x in v) csv.Append(',').Append(x.ToString(CultureInfo.InvariantCulture));
                        csv.Append('\n');
                    }
                    all[preset + "/" + b.Name] = rows;
                    Console.WriteLine(preset + " / " + b.Name + " 完成");
                }

            int n = (int)(last - first + 1);
            StringBuilder md = new StringBuilder("## U5.1 燃料公平性（种子 " + first + "–" + last + "，每个 " + years + " 年，预设 " + string.Join(" / ", presets) + "）\n\n");
            md.Append("- 零燃料日 = 当天结束时燃料库存为 0（不论有没有取暖需求）。缺口日 = 当天取暖需求没被完全满足（Core 账本 fuel Shortage > 0）。\n");
            md.Append("- 缺口恢复天数 = 一段连续缺口日从开始到第一个取暖被完全满足的日子为止的天数；表中给出已恢复缺口段的平均值、最长一段，以及到期末仍未恢复（或聚落灭绝）的段数。\n");
            md.Append("- 冻死 = Core 死亡记录的首要死因为 Cold。缺口聚落 = 至少有 1 个缺口日的聚落。\n\n");
            md.Append("### A1 结果\n\n| 预设 | 行为 | 有零燃料日的聚落 | 零燃料总日数 | 有缺口的聚落 | 缺口总日数 | 冻死总数 | 每个缺口聚落平均冻死 | 无缺口聚落平均冻死 | 缺口恢复天数（均值 / 最长） | 未恢复缺口段 | 灭绝 | 平均按钮次数 |\n");
            md.Append("|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|\n");
            foreach (string preset in presets)
                foreach (FuelBehavior b in behaviors)
                {
                    List<long[]> r = all[preset + "/" + b.Name];
                    int zeroS = 0, defS = 0, ext = 0; long zero = 0, def = 0, cold = 0, coldDef = 0, coldNo = 0, epDays = 0, epN = 0, epMax = 0, unrec = 0, presses = 0;
                    foreach (long[] x in r)
                    {
                        if (x[CZeroDays] > 0) zeroS++;
                        if (x[CDeficitDays] > 0) { defS++; coldDef += x[CColdDeaths]; } else coldNo += x[CColdDeaths];
                        if (x[CExtinct] == 1) ext++;
                        zero += x[CZeroDays]; def += x[CDeficitDays]; cold += x[CColdDeaths];
                        epDays += x[CEpisodeDaysRecovered]; epN += x[CEpisodesRecovered]; epMax = Math.Max(epMax, x[CEpisodeMax]); unrec += x[CUnrecovered]; presses += x[CPresses];
                    }
                    md.Append("| ").Append(preset).Append(" | ").Append(b.Name).Append(" | ").Append(zeroS).Append(" | ").Append(zero).Append(" | ").Append(defS).Append(" | ").Append(def)
                      .Append(" | ").Append(cold).Append(" | ").Append(defS == 0 ? "—" : F1u((double)coldDef / defS)).Append(" | ").Append(n - defS == 0 ? "—" : F1u((double)coldNo / (n - defS)))
                      .Append(" | ").Append(epN == 0 ? "—" : F1u((double)epDays / epN)).Append(" / ").Append(epMax).Append(" | ").Append(unrec).Append(" | ").Append(ext)
                      .Append(" | ").Append(F1u((double)presses / r.Count)).Append(" |\n");
                }

            md.Append("\n### A3 订单成本与挤占（均值，每个聚落 " + years + " 年）\n\n| 预设 | 行为 | 烧柴批数 | 伐木（GatherTimber）批数 | 锯木（SawLumber）批数 | 工具（MakeTool）批数 | 超时取消的订单 | 木材为 0 的日 |\n|---|---|---:|---:|---:|---:|---:|---:|\n");
            foreach (string preset in presets)
                foreach (FuelBehavior b in behaviors)
                {
                    List<long[]> r = all[preset + "/" + b.Name];
                    Func<int, string> mean = c => { double s = 0; foreach (long[] x in r) s += x[c]; return F1u(s / r.Count); };
                    md.Append("| ").Append(preset).Append(" | ").Append(b.Name).Append(" | ").Append(mean(CFuelBatches)).Append(" | ").Append(mean(CTimberBatches)).Append(" | ").Append(mean(CLumberBatches))
                      .Append(" | ").Append(mean(CToolBatches)).Append(" | ").Append(mean(CCancelled)).Append(" | ").Append(mean(CTimberZeroDays)).Append(" |\n");
                }

            md.Append("\n### A4 预警频率（按聚落-年计；一年 = 一个秋天 + 随后的冷期）\n\n");
            md.Append("秋季预警 = 秋天里至少一次看到 Prepare fuel for winter。冬季预警 = 那个冷期里至少一次看到 Fuel is running low / No fuel left。误报 = 出现了秋季预警、但随后的冷期一天缺口都没有。漏报 = 冷期有缺口、但秋天没有出现秋季预警。\n\n");
            md.Append("| 预设 | 行为 | 聚落-年 | 出现秋季预警 | 比例 | 出现冬季预警 | 比例 | 冷期有缺口 | 秋季误报 | 漏报 |\n|---|---|---:|---:|---:|---:|---:|---:|---:|---:|\n");
            foreach (string preset in presets)
                foreach (FuelBehavior b in behaviors)
                {
                    List<long[]> r = all[preset + "/" + b.Name];
                    long y = 0, a = 0, w = 0, f = 0, mi = 0, cy = 0;
                    foreach (long[] x in r) { y += x[CYears]; a += x[CAutumnWarnYears]; w += x[CWinterWarnYears]; f += x[CFalseAlarmYears]; mi += x[CMissedYears]; cy += x[CColdYears]; }
                    md.Append("| ").Append(preset).Append(" | ").Append(b.Name).Append(" | ").Append(y).Append(" | ").Append(a).Append(" | ").Append(Pct(a, y)).Append(" | ").Append(w).Append(" | ").Append(Pct(w, y))
                      .Append(" | ").Append(cy).Append(" | ").Append(f).Append(" | ").Append(mi).Append(" |\n");
                }

            md.Append("\n### 行为定义\n\n");
            foreach (FuelBehavior b in behaviors) md.Append("- **").Append(b.Name).Append("**：").Append(b.Definition).Append("\n");
            Console.WriteLine(md.ToString());
            string outPrefix = Opt(o, "out", null);
            if (outPrefix != null)
            {
                File.WriteAllText(outPrefix + ".csv", csv.ToString(), new UTF8Encoding(false));
                File.WriteAllText(outPrefix + "-summary.md", md.ToString(), new UTF8Encoding(false));
            }
            return 0;
        }

        /// <summary>
        /// 阶段 1.3：死亡按"当天有没有取暖缺口"分开统计（Easy / Normal / Hard × 不操作 / 只按警告）。
        /// 缺口日 = Core 账本当天 fuel Shortage > 0。死亡日 = Core 记录的死亡日。Core 只记录当天全聚落的取暖是否满足，
        /// 不记录个人或家户的取暖，也不记录"这次死亡由缺口造成"，所以这里只能给"发生在缺口日的死亡"，不是因果。
        /// 比率 = 每 100 人年的死亡数（人日 = 当天在世人数之和）。
        /// </summary>
        private static int CmdFuelDeaths(Dictionary<string, string> o)
        {
            string content = Opt(o, "content", "content");
            ulong first, last;
            ParseSeeds(Opt(o, "seeds", "1-100"), out first, out last);
            int years = int.Parse(Opt(o, "years", "5"), CultureInfo.InvariantCulture);
            string[] presets = Opt(o, "presets", "easy,normal,hard").Split(',');
            int lag = int.Parse(Opt(o, "lag", "14"), CultureInfo.InvariantCulture);
            UiParams ui = UiParamFile.Read(Path.Combine(content, "ui.json"));
            List<FuelBehavior> behaviors = FuelBehaviors().FindAll(b => b.Name == "1-none" || b.Name == "2-warnings");
            // 统计桶：0 缺口日；1 缺口后 lag 天内（不含缺口日）；2 冷季无缺口（且不在 lag 窗口）；3 暖季无缺口
            string[] bucket = { "缺口日当天", "缺口结束后 " + lag + " 天内", "冷季、无缺口", "暖季、无缺口" };
            StringBuilder md = new StringBuilder("## U5.1 死亡与取暖缺口（种子 " + first + "–" + last + "，每个 " + years + " 年）\n\n");
            md.Append("- 缺口日 = Core 账本当天 fuel Shortage > 0（全聚落）。冷季 = 年内第 270 天到次年第 89 天。比率 = 每 100 人年。\n");
            md.Append("- \"呼吸道\" = Core 首要死因 Cause.Cold（呼吸道疾病，界面原显示为 cold）。\n");
            md.Append("- Core 不记录个人 / 家户的取暖，也不记录死亡与缺口的因果，这里只是\"发生在什么日子\"。\n\n");
            md.Append("| 预设 | 行为 | 缺燃料聚落 | 零燃料日 | 时段 | 人年 | 死亡（全部） | 每 100 人年 | 呼吸道死亡 | 每 100 人年 |\n|---|---|---:|---:|---|---:|---:|---:|---:|---:|\n");
            StringBuilder csv = new StringBuilder("preset,behavior,seed,bucket,person_days,deaths,resp_deaths\n");
            foreach (string preset in presets)
                foreach (FuelBehavior b in behaviors)
                {
                    long[] pd = new long[4], dAll = new long[4], dResp = new long[4];
                    int defSettlements = 0; long zeroDays = 0;
                    for (ulong seed = first; seed <= last; seed++)
                    {
                        GameSession s = new GameSession(content, seed, preset);
                        ManagementController m = new ManagementController(s);
                        SettlementView view = new SettlementView(s, new ResidentView(s), ui);
                        view.AttachManagement(m);
                        Simulation sim = s.Simulation;
                        PopulationOracleView pop = sim.Oracle.Get<PopulationOracleView>();
                        StorageOracleView st = sim.Oracle.Get<StorageOracleView>();
                        LifecycleOracleView life = sim.Oracle.Get<LifecycleOracleView>();
                        bool[] dead = new bool[pop.PersonCount + 1];
                        for (int id = 1; id <= pop.PersonCount; id++) dead[id] = !pop.IsAlive(id);
                        int sinceDeficit = int.MaxValue / 2;
                        bool anyDeficit = false;
                        long[] spd = new long[4], sAll = new long[4], sResp = new long[4];
                        for (int day = 0; day < years * 360; day++)
                        {
                            int doy = day % 360;
                            if (b.ReactToWarnings && day % 5 == 0 && !m.FuelOrderPending && m.QueuedFuelBatches < ManagementController.FuelOrderBatches)
                            {
                                view.Refresh();
                                foreach (SettlementWarning w in view.Warnings)
                                    if (w.Code == "fuel_low" || w.Code == "fuel_none" || w.Code == "fuel_winter") { m.OrderFuel(ManagementController.FuelOrderBatches); break; }
                            }
                            int alive = pop.AliveCount;
                            s.StepDays(1);
                            bool deficit = st.LastDayFlow(ResourceKind.Fuel, FlowCause.Shortage) > 0;
                            if (deficit) { sinceDeficit = 0; anyDeficit = true; } else sinceDeficit++;
                            if (st.Stock(ResourceKind.Fuel) == 0) zeroDays++;
                            int k = deficit ? 0 : (sinceDeficit <= lag ? 1 : ((doy >= 270 || doy < 90) ? 2 : 3));
                            spd[k] += alive;
                            if (dead.Length < pop.PersonCount + 1) Array.Resize(ref dead, pop.PersonCount + 1);
                            for (int id = 1; id <= pop.PersonCount; id++)
                            {
                                if (dead[id] || pop.IsAlive(id) || pop.HouseholdOf(id) == 0) continue;
                                dead[id] = true;
                                sAll[k]++;
                                if (life.CauseCount(id) > 0 && life.CauseAt(id, 0) == Colony.Core.Lifecycle.Cause.Cold) sResp[k]++;
                            }
                            if (pop.AliveCount == 0) break;
                        }
                        if (anyDeficit) defSettlements++;
                        for (int k = 0; k < 4; k++)
                        {
                            pd[k] += spd[k]; dAll[k] += sAll[k]; dResp[k] += sResp[k];
                            csv.Append(preset).Append(',').Append(b.Name).Append(',').Append(seed.ToString(CultureInfo.InvariantCulture)).Append(',').Append(k)
                               .Append(',').Append(spd[k]).Append(',').Append(sAll[k]).Append(',').Append(sResp[k]).Append('\n');
                        }
                    }
                    for (int k = 0; k < 4; k++)
                    {
                        double py = pd[k] / 360.0;
                        md.Append("| ").Append(preset).Append(" | ").Append(b.Name).Append(" | ").Append(k == 0 ? defSettlements.ToString() : "").Append(" | ").Append(k == 0 ? zeroDays.ToString() : "")
                          .Append(" | ").Append(bucket[k]).Append(" | ").Append(F1u(py)).Append(" | ").Append(dAll[k]).Append(" | ").Append(py == 0 ? "—" : F1u(dAll[k] * 100.0 / py))
                          .Append(" | ").Append(dResp[k]).Append(" | ").Append(py == 0 ? "—" : F1u(dResp[k] * 100.0 / py)).Append(" |\n");
                    }
                    Console.WriteLine(preset + " / " + b.Name + " 完成");
                }
            Console.WriteLine(md.ToString());
            string outPrefix = Opt(o, "out", null);
            if (outPrefix != null)
            {
                File.WriteAllText(outPrefix + ".csv", csv.ToString(), new UTF8Encoding(false));
                File.WriteAllText(outPrefix + "-summary.md", md.ToString(), new UTF8Encoding(false));
            }
            return 0;
        }

        private static string Pct(long a, long b) { return b == 0 ? "—" : (a * 100.0 / b).ToString("0.0", CultureInfo.InvariantCulture) + "%"; }

        private static long[] RunFuelOne(string content, string preset, FuelBehavior b, ulong seed, int years, UiParams ui)
        {
            GameSession s = new GameSession(content, seed, preset);
            ManagementController m = new ManagementController(s);
            if (b.Forestry) { m.SetTier(Job.Forestry, PriorityTier.Critical); m.SetTarget(Job.Forestry, 5); }
            SettlementView view = new SettlementView(s, new ResidentView(s), ui);
            view.AttachManagement(m);
            Simulation sim = s.Simulation;
            PopulationOracleView pop = sim.Oracle.Get<PopulationOracleView>();
            StorageOracleView st = sim.Oracle.Get<StorageOracleView>();
            WorkshopOracleView ws = sim.Oracle.Get<WorkshopOracleView>();
            LifecycleOracleView life = sim.Oracle.Get<LifecycleOracleView>();
            long[] v = new long[CCount];
            long d0 = life.DeathsTotal;
            int run = 0;
            // 每个"秋 + 冷期"年：下标 y 覆盖年内日 180（第 y 年）到次年第 89 天
            bool[] autumnWarn = new bool[years + 1], winterWarn = new bool[years + 1], coldDeficit = new bool[years + 1], seen = new bool[years + 1];
            int total = years * 360;
            for (int day = 0; day < total; day++)
            {
                int doy = day % 360;
                int yIdx = doy >= 180 ? day / 360 : day / 360 - 1;       // 归属的"秋 + 冷期"年（第一年春夏不属于任何一年）
                foreach (int od in b.OrderDays) if (doy == od && m.OrderFuel(b.OrderBatches).Submitted) v[CPresses]++;
                if (day % 5 == 0)
                {
                    view.Refresh();
                    bool any = false;
                    foreach (SettlementWarning w in view.Warnings)
                    {
                        bool autumn = w.Code == "fuel_winter", low = w.Code == "fuel_low" || w.Code == "fuel_none";
                        if (autumn || low) any = true;
                        if (yIdx >= 0 && yIdx < years)
                        {
                            if (autumn) autumnWarn[yIdx] = true;
                            if (low && (doy >= 270 || doy < 90)) winterWarn[yIdx] = true;
                        }
                    }
                    if (b.ReactToWarnings && any && !m.FuelOrderPending && m.QueuedFuelBatches < ManagementController.FuelOrderBatches
                        && m.OrderFuel(ManagementController.FuelOrderBatches).Submitted) v[CPresses]++;
                }
                if (yIdx >= 0 && yIdx < years) seen[yIdx] = true;
                s.StepDays(1);
                if (pop.AliveCount == 0) { v[CExtinct] = 1; break; }
                long shortMilli = st.LastDayFlow(ResourceKind.Fuel, FlowCause.Shortage);
                if (shortMilli > 0)
                {
                    v[CDeficitDays]++; v[CUnmet] += shortMilli; run++;
                    if (run == 1) v[CEpisodes]++;
                    v[CEpisodeMax] = Math.Max(v[CEpisodeMax], run);
                    if (yIdx >= 0 && yIdx < years && (doy >= 270 || doy < 90)) coldDeficit[yIdx] = true;
                }
                else if (run > 0) { v[CEpisodesRecovered]++; v[CEpisodeDaysRecovered] += run; run = 0; }
                if (st.Stock(ResourceKind.Fuel) == 0) v[CZeroDays]++;
                if (st.Stock(ResourceKind.Timber) == 0) v[CTimberZeroDays]++;
            }
            if (run > 0) v[CUnrecovered]++;
            v[CPopEnd] = pop.AliveCount;
            v[CDeaths] = life.DeathsTotal - d0;
            for (int id = 1; id <= pop.PersonCount; id++)
                if (pop.HouseholdOf(id) != 0 && !pop.IsAlive(id) && life.CauseCount(id) > 0 && life.CauseAt(id, 0) == Colony.Core.Lifecycle.Cause.Cold) v[CColdDeaths]++;
            v[CUnmet] /= 1000;
            v[CFuelBatches] = ws.BatchesDone(Craft.BurnFuel);
            v[CTimberBatches] = ws.BatchesDone(Craft.GatherTimber);
            v[CLumberBatches] = ws.BatchesDone(Craft.SawLumber);
            v[CToolBatches] = ws.BatchesDone(Craft.MakeTool);
            v[CCancelled] = ws.Cancelled;
            // 只统计完整经历过的年（最后一年的冷期跨到模拟结束之后，不算；灭绝后的年不算）
            for (int y = 0; y < years - 1; y++)
            {
                if (!seen[y] || (v[CExtinct] == 1 && !seen[y + 1])) continue;
                v[CYears]++;
                if (autumnWarn[y]) v[CAutumnWarnYears]++;
                if (winterWarn[y]) v[CWinterWarnYears]++;
                if (coldDeficit[y]) v[CColdYears]++;
                if (autumnWarn[y] && !coldDeficit[y]) v[CFalseAlarmYears]++;
                if (coldDeficit[y] && !autumnWarn[y]) v[CMissedYears]++;
            }
            return v;
        }
    }
}
