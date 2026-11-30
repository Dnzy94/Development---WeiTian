using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Colony.Core.Education;
using Colony.Core.Kernel;
using Colony.Core.Outcome;
using Colony.Core.Population;
using Colony.Core.Skills;
using Colony.Core.Storage;
using Colony.Core.Agriculture;
using Colony.Core.Workforce;
using Colony.Core.Workshop;
using Colony.IO;

namespace Colony.Harness
{
    /// <summary>
    /// U4 多种子政策对比：同一批种子、同一初始状态，分别在第 0 天通过正常命令路径执行一组玩家管理设置（Core 命令 31 / 32 / 34 / 52，
    /// 与 U4 界面经 ManagementController 发出的命令相同），运行若干年，比较结果。
    /// 优先级档位的数值与 Runtime ManagementController 相同：Critical = 10 + d、High = 20 + d、Normal = 30 + d（d = workforce.json 默认优先级），
    /// 进入档位编码时教育优先级同步 +30（与界面一致）。这是实验设定，不是游戏设计；政策在第一次运行前定好，不为结果回调。
    /// </summary>
    internal static class U4Policies
    {
        public static readonly string[] Names = { "A-default", "B-food-priority", "C-lumber-priority", "D-reduced-nonessential", "E-paused-worksite", "F-food-target", "G-lumber-target" };

        public static string Describe(string name)
        {
            switch (name)
            {
                case "A-default": return "默认政策（不发任何命令）";
                case "B-food-priority": return "农业 Critical、烹饪 High，其余 Normal（优先级，命令 32 + 34 平移）";
                case "C-lumber-priority": return "伐木 Critical，其余 Normal（优先级，命令 32 + 34 平移）";
                case "D-reduced-nonessential": return "采石目标 2 → 1、纺织目标 2 → 1（命令 31）";
                case "E-paused-worksite": return "暂停采石场（命令 52，全程）";
                case "F-food-target": return "农业目标 6 → 9（命令 31；检查提高目标是否挤垮其他生产）";
                case "G-lumber-target": return "伐木目标 3 → 5（命令 31；同上）";
                default: throw new ArgumentException("未知政策: " + name);
            }
        }

        private static void Tiers(CommandPlan plan, WorkforceParams wf, EducationParams ed, int[] tierBase)
        {
            for (int j = 1; j <= Job.Count; j++) plan.SetPriority(0, j, tierBase[j] + wf.DefaultPriority[j - 1]);
            plan.SetEducationPolicy(0, ed.PolicyEnabled, ed.PolicyIntensity, ed.PolicyPriority + 30, ed.PolicyCapPermille);
        }

        public static CommandPlan Build(string name, WorkforceParams wf, EducationParams ed)
        {
            CommandPlan plan = new CommandPlan(name);
            int[] normal = { 0, 30, 30, 30, 30, 30, 30 };
            switch (name)
            {
                case "A-default": return plan;
                case "B-food-priority":
                    normal[Job.Farming] = 10; normal[Job.Cooking] = 20;
                    Tiers(plan, wf, ed, normal);
                    return plan;
                case "C-lumber-priority":
                    normal[Job.Forestry] = 10;
                    Tiers(plan, wf, ed, normal);
                    return plan;
                case "D-reduced-nonessential": return plan.SetQuota(0, Job.Mining, 1).SetQuota(0, Job.Textile, 1);
                case "E-paused-worksite": return plan.SetWorksitePaused(0, Job.Mining, true);
                case "F-food-target": return plan.SetQuota(0, Job.Farming, 9);
                case "G-lumber-target": return plan.SetQuota(0, Job.Forestry, 5);
                default: throw new ArgumentException("未知政策: " + name);
            }
        }
    }

    internal static partial class Program
    {
        private sealed class U4Row
        {
            public string Policy; public ulong Seed;
            public long[] V;
        }

        private static readonly string[] U4Columns =
        {
            "extinct", "initial_pop", "final_pop", "births", "deaths", "deaths_cold", "deaths_malnut", "food_def_days", "fuel_def_days",
            "food_final", "fuel_final", "timber_final", "lumber_final", "food_produced", "fuel_produced", "timber_produced", "lumber_produced",
            "batches_total", "idle_free_end", "idle_assigned_end", "idle_assigned_avg_x10",
            "filled_farming", "filled_forestry", "filled_mining", "filled_crafting", "filled_textile", "filled_cooking",
            "inactive_job_days", "failed_staffing_job_days", "paused_job_days",
            "teacher_days", "apprentice_gain", "graduates", "innovations"
        };

        private static int Col(string name) { return Array.IndexOf(U4Columns, name); }

        /// <summary>每日（每天第一个 tick 处理完之后）只读统计。</summary>
        private sealed class U4Daily
        {
            public long Days, IdleSum, Inactive, Failed, Paused;

            public void Observe(Simulation sim)
            {
                int tpd = sim.Config.TicksPerDay;
                if ((sim.Tick - 1) % tpd != 0) return;
                PopulationOracleView pop = sim.Oracle.Get<PopulationOracleView>();
                WorkforceOracleView wf = sim.Oracle.Get<WorkforceOracleView>();
                SkillsOracleView sk = sim.Oracle.Get<SkillsOracleView>();
                int day = sk.Model.Day;
                bool[] worked = new bool[Job.Count + 1];
                for (int id = 1; id <= pop.PersonCount; id++)
                {
                    if (!pop.IsAlive(id) || pop.HouseholdOf(id) == 0) continue;
                    int j = pop.JobOf(id);
                    if (!Job.IsValid(j)) continue;
                    bool practiced = day > 0 && sk.Model.LastPracticeDay(id, j - 1) == day - 1;
                    if (practiced) worked[j] = true; else IdleSum++;
                }
                for (int j = 1; j <= Job.Count; j++)
                {
                    if (wf.IsPaused(j)) { Paused++; continue; }
                    if (wf.EffectiveQuota(j) == 0) continue;
                    if (!worked[j]) Inactive++;                                  // 想要人干活（目标 > 0、没暂停），但上一日没有任何真实开工
                    if (wf.Filled(j) < wf.EffectiveQuota(j)) Failed++;          // 目标没达到
                }
                Days++;
            }
        }

        private static int CmdU4Policies(Dictionary<string, string> o)
        {
            Scenario scenario = Scenario.ById(Opt(o, "scenario", "standard"));
            scenario = scenario.WithYears(int.Parse(Opt(o, "years", "5"), CultureInfo.InvariantCulture));
            scenario.Validate();
            string content = Opt(o, "content", "content");
            ulong first, last;
            ParseSeeds(Opt(o, "seeds", "1-100"), out first, out last);
            WorkforceParams wf = WorkforceParamFile.Read(Path.Combine(content, "workforce.json"));
            EducationParams ed = EducationParamFile.Read(Path.Combine(content, "education.json"));
            WorkshopParams wsp = WorkshopParamFile.Read(Path.Combine(content, "workshop.json"));
            string only = Opt(o, "policy", null);
            List<string> policies = new List<string>();
            foreach (string p in U4Policies.Names) if (only == null || only == p) policies.Add(p);
            List<U4Row> rows = new List<U4Row>();
            System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
            foreach (string policy in policies)
            {
                for (ulong seed = first; seed <= last; seed++)
                {
                    CommandPlan plan = U4Policies.Build(policy, wf, ed);
                    Simulation sim = SettlementFactory.Create(content, seed, scenario.TicksPerDay);
                    U4Daily daily = new U4Daily();
                    CommandPlanResult commands;
                    SettlementOutcome outcome = ScenarioRunner.Run(sim, scenario, plan, wsp.QueueCap, wsp.MaxBatchesPerOrder, daily.Observe, out commands);
                    if (commands.Rejected != 0 || commands.NotExecuted != 0) throw new InvalidOperationException("政策命令没有全部执行: " + policy + " 种子 " + seed);
                    rows.Add(new U4Row { Policy = policy, Seed = seed, V = U4Metrics(outcome, sim, daily) });
                }
                Console.WriteLine(policy + " 完成（" + clock.ElapsedMilliseconds + " ms）");
            }

            string csvPath = Opt(o, "csv", null);
            if (csvPath != null)
            {
                StringBuilder csv = new StringBuilder("policy,seed," + string.Join(",", U4Columns) + "\n");
                foreach (U4Row r in rows)
                {
                    csv.Append(r.Policy).Append(',').Append(r.Seed.ToString(CultureInfo.InvariantCulture));
                    foreach (long v in r.V) csv.Append(',').Append(v.ToString(CultureInfo.InvariantCulture));
                    csv.Append('\n');
                }
                File.WriteAllText(csvPath, csv.ToString(), new UTF8Encoding(false));
                Console.WriteLine("已写逐种子结果: " + csvPath);
            }

            string md = U4Summary(rows, policies, first, last, scenario.Years);
            Console.WriteLine();
            Console.Write(md);
            string mdPath = Opt(o, "md", null);
            if (mdPath != null) { File.WriteAllText(mdPath, md, new UTF8Encoding(false)); Console.WriteLine("已写摘要: " + mdPath); }
            Console.WriteLine("用时: " + clock.ElapsedMilliseconds + " ms（" + rows.Count + " 次）");
            return 0;
        }

        private static List<long> Values(List<U4Row> rows, string policy, string column)
        {
            int c = Col(column);
            List<long> v = new List<long>();
            foreach (U4Row r in rows) if (r.Policy == policy) v.Add(r.V[c]);
            v.Sort();
            return v;
        }

        private static string F1(double x) { return x.ToString("0.0", CultureInfo.InvariantCulture); }

        private static string U4Summary(List<U4Row> rows, List<string> policies, ulong first, ulong last, int years)
        {
            StringBuilder md = new StringBuilder();
            md.Append("种子 ").Append(first).Append("–").Append(last).Append("，每个 ").Append(years).Append(" 年；所有场景从同一初始状态出发，差异只来自第 0 天的玩家命令。\n\n");
            string[][] metrics =
            {
                new[] { "Population (final)", "final_pop" }, new[] { "Food (final stock)", "food_final" }, new[] { "Fuel (final stock)", "fuel_final" },
                new[] { "Timber (final stock)", "timber_final" }, new[] { "Lumber (final stock)", "lumber_final" }, new[] { "Births", "births" },
                new[] { "Deaths", "deaths" }, new[] { "Idle (assigned, no real work; daily avg ×10)", "idle_assigned_avg_x10" },
                new[] { "Food produced", "food_produced" }, new[] { "Fuel produced", "fuel_produced" }, new[] { "Timber produced", "timber_produced" },
                new[] { "Lumber produced", "lumber_produced" }, new[] { "Workshop batches", "batches_total" },
                new[] { "Food shortage days", "food_def_days" }, new[] { "Fuel shortage days", "fuel_def_days" },
                new[] { "Worksite inactive job-days", "inactive_job_days" }, new[] { "Failed staffing job-days", "failed_staffing_job_days" },
                new[] { "Teacher days", "teacher_days" }, new[] { "Apprentice skill gain", "apprentice_gain" }, new[] { "Graduates", "graduates" },
                new[] { "Innovations", "innovations" }
            };
            foreach (string p in policies)
            {
                md.Append("### ").Append(p).Append(" — ").Append(U4Policies.Describe(p)).Append("\n\n| Metric | Mean | Median | Min | Max |\n|---|---|---|---|---|\n");
                foreach (string[] m in metrics)
                {
                    List<long> v = Values(rows, p, m[1]);
                    long sum = 0;
                    foreach (long x in v) sum += x;
                    md.Append("| ").Append(m[0]).Append(" | ").Append(F1((double)sum / v.Count)).Append(" | ").Append(v[v.Count / 2])
                      .Append(" | ").Append(v[0]).Append(" | ").Append(v[v.Count - 1]).Append(" |\n");
                }
                int foodShort = 0, fuelShort = 0, declined = 0, collapsed = 0;
                foreach (U4Row r in rows)
                {
                    if (r.Policy != p) continue;
                    if (r.V[Col("food_def_days")] > 0) foodShort++;
                    if (r.V[Col("fuel_def_days")] > 0) fuelShort++;
                    if (r.V[Col("final_pop")] < r.V[Col("initial_pop")]) declined++;
                    if (r.V[Col("extinct")] == 1) collapsed++;
                }
                md.Append("\n聚落数（共 ").Append(Values(rows, p, "final_pop").Count).Append("）：食物短缺 ").Append(foodShort).Append("，燃料短缺 ").Append(fuelShort)
                  .Append("，人口下降 ").Append(declined).Append("，完全崩溃 ").Append(collapsed).Append("\n\n");
                md.Append("期末岗位人数均值：");
                string[] jobs = { "filled_farming", "filled_forestry", "filled_mining", "filled_crafting", "filled_textile", "filled_cooking" };
                foreach (string j in jobs)
                {
                    List<long> v = Values(rows, p, j);
                    long sum = 0;
                    foreach (long x in v) sum += x;
                    md.Append(j.Substring(7)).Append(' ').Append(F1((double)sum / v.Count)).Append("  ");
                }
                md.Append("\n\n");
            }
            // 与 A 的均值差
            if (policies.Contains("A-default"))
            {
                md.Append("### 与 A-default 的均值差\n\n| Metric |");
                foreach (string p in policies) if (p != "A-default") md.Append(' ').Append(p).Append(" |");
                md.Append("\n|---|");
                foreach (string p in policies) if (p != "A-default") md.Append("---|");
                md.Append('\n');
                foreach (string[] m in metrics)
                {
                    md.Append("| ").Append(m[0]).Append(" |");
                    double a = Mean(Values(rows, "A-default", m[1]));
                    foreach (string p in policies) if (p != "A-default") { double d = Mean(Values(rows, p, m[1])) - a; md.Append(' ').Append(d >= 0 ? "+" : "").Append(F1(d)).Append(" |"); }
                    md.Append('\n');
                }
            }
            return md.ToString();
        }

        private static double Mean(List<long> v) { long s = 0; foreach (long x in v) s += x; return v.Count == 0 ? 0 : (double)s / v.Count; }

        private static long[] U4Metrics(SettlementOutcome o, Simulation sim, U4Daily daily)
        {
            StorageOracleView st = sim.Oracle.Get<StorageOracleView>();
            WorkshopOracleView ws = sim.Oracle.Get<WorkshopOracleView>();
            WorkforceOracleView wf = sim.Oracle.Get<WorkforceOracleView>();
            PopulationOracleView pop = sim.Oracle.Get<PopulationOracleView>();
            SkillsOracleView sk = sim.Oracle.Get<SkillsOracleView>();
            EducationOracleView ed = sim.Oracle.Get<EducationOracleView>();
            long batches = 0;
            for (int r = 0; r < Craft.Count; r++) batches += ws.BatchesDone(r);
            long idleAssigned = 0;
            for (int id = 1; id <= pop.PersonCount; id++)
            {
                if (!pop.IsAlive(id) || pop.HouseholdOf(id) == 0) continue;
                int j = pop.JobOf(id);
                if (!Job.IsValid(j)) continue;
                if (!(sk.Model.Day > 0 && sk.Model.LastPracticeDay(id, j - 1) == sk.Model.Day - 1)) idleAssigned++;
            }
            InnovationModel inno = sk.Innovation;
            return new long[]
            {
                o.Extinct ? 1 : 0, o.InitialPopulation, o.FinalPopulation, o.Births, o.Deaths, Cause(o, Colony.Core.Lifecycle.Cause.Cold), Cause(o, Colony.Core.Lifecycle.Cause.Malnutrition),
                o.FoodDeficitDays, o.FuelDeficitDays,
                st.Stock(ResourceKind.Food) / 1000, st.Stock(ResourceKind.Fuel) / 1000, st.Stock(ResourceKind.Timber) / 1000, st.Stock(ResourceKind.Lumber) / 1000,
                st.Produced(ResourceKind.Food) / 1000, st.Produced(ResourceKind.Fuel) / 1000, st.Produced(ResourceKind.Timber) / 1000, st.Produced(ResourceKind.Lumber) / 1000,
                batches, wf.IdleWorkers, idleAssigned, daily.Days == 0 ? 0 : daily.IdleSum * 10 / daily.Days,
                wf.Filled(Job.Farming), wf.Filled(Job.Forestry), wf.Filled(Job.Mining), wf.Filled(Job.Crafting), wf.Filled(Job.Textile), wf.Filled(Job.Cooking),
                daily.Inactive, daily.Failed, daily.Paused,
                o.TeacherDays, ed.GainedBy(EducationModel.SourceApprentice) /* U5 修正：这是技能点，U4 曾误除以 1000 */, sk.TotalGraduates, inno == null ? 0 : inno.RecordCount
            };
        }
    }
}
