using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Colony.Core.Kernel;
using Colony.Core.Kernel.Diagnostics;
using Colony.Core.Outcome;
using Colony.Core.Agriculture;
using Colony.Core.Skills;
using Colony.Core.Storage;
using Colony.Core.Population;
using Colony.Core.Workshop;
using Colony.IO;
using System.Text;

namespace Colony.Harness
{
    internal static partial class Program
    {
        private static int Main(string[] args)
        {
            if (args.Length == 0)
            {
                PrintUsage();
                return 2;
            }

            try
            {
                Dictionary<string, string> options = ParseOptions(args, 1);
                switch (args[0])
                {
                    case "run": return CmdRun(options);
                    case "verify": return CmdVerify();
                    case "replay": return CmdReplay(options);
                    case "batch": return CmdBatch(options);
                    case "u4policies": return CmdU4Policies(options);
                    case "alpha-audit": return CmdAlphaAudit(options);
                    case "hard-fuel": return CmdHardFuel(options);
                    case "fuel-fairness": return CmdFuelFairness(options);
                    case "fuel-deaths": return CmdFuelDeaths(options);
                    case "history-audit": return CmdHistoryAudit(options);
                    case "feed-quiet": return CmdFeedQuiet(options);
                    default:
                        PrintUsage();
                        return 2;
                }
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("错误: " + ex.Message);
                return 1;
            }
        }

        private static void PrintUsage()
        {
            Console.WriteLine("colony run    --seed N --years Y [--config sim.json] [--script golden]");
            Console.WriteLine("              [--load save.bin] [--save save.bin] [--log commands.bin] [--every season|year]");
            Console.WriteLine("colony verify                       运行 M0 烟雾检查（与 xUnit、Unity 共用）");
            Console.WriteLine("colony replay --log commands.bin    从种子与命令日志重放，打印最终哈希");
            Console.WriteLine("colony batch  [--scenario standard] [--seeds 1-100] [--years 10] [--content content] [--strategy default|good-winter|good-labor|poor] [--csv seeds.csv] [--json out.json] [--quiet true]");
            Console.WriteLine("              [--json out.json] [--quiet true]    场景 × 种子范围 × 时长 的批量模拟，输出结构化结果");
        }

        private static Dictionary<string, string> ParseOptions(string[] args, int start)
        {
            Dictionary<string, string> map = new Dictionary<string, string>();
            for (int i = start; i < args.Length; i++)
            {
                string a = args[i];
                if (!a.StartsWith("--", StringComparison.Ordinal))
                    throw new ArgumentException("无法识别的参数: " + a);
                if (i + 1 >= args.Length) throw new ArgumentException("参数缺少取值: " + a);
                map[a.Substring(2)] = args[i + 1];
                i++;
            }
            return map;
        }

        private static string Opt(Dictionary<string, string> o, string key, string fallback)
        {
            string v;
            return o.TryGetValue(key, out v) ? v : fallback;
        }

        private static string Hex(ulong v)
        {
            return "0x" + v.ToString("X16", CultureInfo.InvariantCulture);
        }

        private static int CmdRun(Dictionary<string, string> o)
        {
            ulong seed = ulong.Parse(Opt(o, "seed", "1"), CultureInfo.InvariantCulture);
            int years = int.Parse(Opt(o, "years", "2"), CultureInfo.InvariantCulture);
            string configPath = Opt(o, "config", null);
            string every = Opt(o, "every", "season");

            SimConfig config = configPath == null ? new SimConfig() : ContentLoader.LoadSimConfig(configPath);
            Simulation sim = ProbeFactory.Create(seed, config);

            string loadPath = Opt(o, "load", null);
            if (loadPath != null)
            {
                SaveHeader header = SaveFile.ReadFromFile(sim, loadPath);
                Console.WriteLine("已读档: tick=" + header.Tick + " hash=" + Hex(sim.StateHash()));
            }

            long checkpoint = every == "year"
                ? config.TicksPerYear
                : config.TicksPerMonth * config.MonthsPerSeason;
            long end = sim.Tick + (long)years * config.TicksPerYear;
            bool golden = Opt(o, "script", null) == "golden";

            while (sim.Tick < end)
            {
                if (golden) SmokeChecks.ApplyScript(sim);
                sim.Step();
                if (sim.Tick % checkpoint == 0)
                {
                    GameTime t = sim.Time;
                    Console.WriteLine("tick=" + sim.Tick + " " + t + " hash=" + Hex(sim.StateHash()));
                }
            }
            Console.WriteLine("完成: tick=" + sim.Tick + " hash=" + Hex(sim.StateHash()));

            string savePath = Opt(o, "save", null);
            if (savePath != null)
            {
                SaveFile.WriteToFile(sim, savePath);
                Console.WriteLine("已存档: " + savePath + " (" + new FileInfo(savePath).Length + " 字节)");
            }
            string logPath = Opt(o, "log", null);
            if (logPath != null)
            {
                CommandLogFile.WriteToFile(sim, logPath);
                Console.WriteLine("已写命令日志: " + logPath + " (" + sim.CommandLog.Count + " 条)");
            }
            return 0;
        }

        private static int CmdVerify()
        {
            SmokeReport report = SmokeChecks.Run();
            Console.Write(report.ToString());
            return report.Ok ? 0 : 1;
        }

        private static int CmdReplay(Dictionary<string, string> o)
        {
            string logPath = Opt(o, "log", null);
            if (logPath == null) throw new ArgumentException("replay 需要 --log");

            CommandLogData data = CommandLogFile.ReadFromFile(logPath);
            Simulation sim = ReplayRunner.Replay(
                delegate { return ProbeFactory.Create(data.Seed, data.Config); },
                data.Entries,
                data.TotalTicks,
                null);
            Console.WriteLine("重放完成: seed=" + data.Seed + " tick=" + sim.Tick + " hash=" + Hex(sim.StateHash()));
            return 0;
        }

        private static void ParseSeeds(string text, out ulong first, out ulong last)
        {
            int dash = text.IndexOf('-');
            if (dash < 0)
            {
                first = ulong.Parse(text, CultureInfo.InvariantCulture);
                last = first;
            }
            else
            {
                first = ulong.Parse(text.Substring(0, dash), CultureInfo.InvariantCulture);
                last = ulong.Parse(text.Substring(dash + 1), CultureInfo.InvariantCulture);
            }
            if (last < first) throw new ArgumentException("种子范围的终点不能小于起点: " + text);
            if (last - first >= 100000UL) throw new ArgumentException("一次批量最多 100000 个种子");
        }

        /// <summary>逐种子 CSV 一行：结局字段 + 期末资源账（只读 Oracle 视图，运行结束后读取，不影响模拟）+ 命令计数。</summary>
        private static void AppendCsv(StringBuilder b, string strategy, SettlementOutcome o, CommandPlanResult commands, Simulation sim)
        {
            StorageOracleView st = sim.Oracle.Get<StorageOracleView>();
            long[] v = new long[]
            {
                (long)o.Seed, o.InitialPopulation, o.FinalPopulation, o.PeakPopulation, o.Births, o.Deaths, o.Extinct ? 1 : 0,
                Cause(o, Colony.Core.Lifecycle.Cause.Cold), Cause(o, Colony.Core.Lifecycle.Cause.Age), Cause(o, Colony.Core.Lifecycle.Cause.Malnutrition),
                o.DeathsCollapseTermActive, o.FuelDeficitDays, o.FoodDeficitDays, o.MaxFuelDeficitStreak, o.TeacherDays, o.SkillGain,
                st.Produced(ResourceKind.Fuel) / 1000, st.Initial(ResourceKind.Fuel) / 1000, st.Stock(ResourceKind.Fuel) / 1000,
                st.Produced(ResourceKind.Food) / 1000, st.Initial(ResourceKind.Food) / 1000, st.Stock(ResourceKind.Food) / 1000,
                st.Produced(ResourceKind.Timber) / 1000,
                commands.Accepted, commands.Rejected, commands.NotExecuted
            };
            b.Append(strategy);
            for (int i = 0; i < v.Length; i++) b.Append(',').Append(v[i].ToString(CultureInfo.InvariantCulture));
            WorkshopOracleView ws = sim.Oracle.Get<WorkshopOracleView>();
            for (int r = 0; r < Craft.Count; r++) b.Append(',').Append(ws.BatchesDone(r).ToString(CultureInfo.InvariantCulture));
            SkillsOracleView sk = sim.Oracle.Get<SkillsOracleView>();
            PopulationOracleView pv = sim.Oracle.Get<PopulationOracleView>();
            int[] byJob = new int[7];
            int qualified = 0;
            for (int id = 1; id <= pv.PersonCount; id++)
            {
                if (!pv.IsAlive(id)) continue;
                int s1 = sk.Model.PrimarySpecialty(id), s2 = sk.Model.SecondSpecialty(id);
                if (s1 != 0) { qualified++; byJob[s1]++; }
                if (s2 != 0) byJob[s2]++;
            }
            b.Append(',').Append(sk.TotalGraduates.ToString(CultureInfo.InvariantCulture)).Append(',').Append(qualified.ToString(CultureInfo.InvariantCulture));
            for (int j = 1; j <= 6; j++) b.Append(',').Append(byJob[j].ToString(CultureInfo.InvariantCulture));
            LibraryModel lib = sk.Library;
            b.Append(',').Append((lib == null ? 0 : lib.BookCount).ToString(CultureInfo.InvariantCulture));
            b.Append(',').Append((lib == null ? 0L : lib.ReadingGain).ToString(CultureInfo.InvariantCulture));
            b.Append(',').Append((lib == null ? 0L : lib.ReadingDays).ToString(CultureInfo.InvariantCulture));
            InnovationModel inno = sk.Innovation;
            int records = inno == null ? 0 : inno.RecordCount;
            int firstDay = records == 0 ? -1 : inno.RecordDay(1);
            int mask = 0;
            for (int i = 1; i <= records; i++) mask |= 1 << inno.RecordJob(i);
            b.Append(',').Append(records.ToString(CultureInfo.InvariantCulture));
            b.Append(',').Append((inno == null ? 0 : inno.Attempts).ToString(CultureInfo.InvariantCulture));
            b.Append(',').Append(firstDay.ToString(CultureInfo.InvariantCulture));
            b.Append(',').Append(mask.ToString(CultureInfo.InvariantCulture));
            b.AppendLine();
        }

        private static int Cause(SettlementOutcome o, int cause)
        {
            return cause < o.DeathsByCause.Length ? o.DeathsByCause[cause] : 0;
        }

        private static int CmdBatch(Dictionary<string, string> o)
        {
            Scenario scenario = Scenario.ById(Opt(o, "scenario", "standard"));
            string years = Opt(o, "years", null);
            if (years != null) scenario = scenario.WithYears(int.Parse(years, CultureInfo.InvariantCulture));
            scenario.Validate();
            string content = Opt(o, "content", "content");
            ulong first, last;
            ParseSeeds(Opt(o, "seeds", "1-10"), out first, out last);
            bool quiet = Opt(o, "quiet", "false") == "true";

            BatchReport report = new BatchReport(scenario);
            System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
            string strategy = Opt(o, "strategy", ManagementStrategies.Default);
            string csvPath = Opt(o, "csv", null);
            StringBuilder csv = new StringBuilder();
            csv.AppendLine("strategy,seed,initial,final,peak,births,deaths,extinct,deaths_resp,deaths_age,deaths_malnut,deaths_collapse,fuel_def_days,food_def_days,max_fuel_streak,teacher_days,skill_gain,fuel_produced,fuel_initial,fuel_final,food_produced,food_initial,food_final,timber_produced,cmd_accepted,cmd_rejected,cmd_not_executed,batches_timber,batches_fiber,batches_stone,batches_clay,batches_lumber,batches_cloth,batches_fuel,batches_brick,batches_tools,batches_clothing,batches_preserved,graduates,qualified_alive,qualified_alive_job1,qualified_alive_job2,qualified_alive_job3,qualified_alive_job4,qualified_alive_job5,qualified_alive_job6,books,book_reading_gain,book_reading_days,innovations,innovation_attempts,innovation_first_day,innovation_jobs_mask");
            Dictionary<string, int> reasons = new Dictionary<string, int>();
            int accepted = 0, rejected = 0, notExecuted = 0;
            for (ulong seed = first; seed <= last; seed++)
            {
                // 每个种子新建计划（计划只是日程，不带状态）；default 策略是空计划，与无命令运行逐 tick 相同
                CommandPlan plan = ManagementStrategies.Build(strategy, scenario.Years);
                CommandPlanResult commands;
                Simulation sim;
                SettlementOutcome outcome = ScenarioRunner.Run(content, scenario, seed, plan, out commands, out sim);
                report.Add(outcome);
                if (!quiet) Console.WriteLine(outcome.ToString());
                accepted += commands.Accepted;
                rejected += commands.Rejected;
                notExecuted += commands.NotExecuted;
                for (int i = 0; i < commands.Outcomes.Count; i++)
                {
                    CommandOutcome c = commands.Outcomes[i];
                    if (c.Status == CommandStatus.Accepted) continue;
                    string key = c.Status + " " + c.Entry.Describe() + ": " + c.Reason;
                    int n;
                    reasons.TryGetValue(key, out n);
                    reasons[key] = n + 1;
                }
                if (csvPath != null) AppendCsv(csv, strategy, outcome, commands, sim);
            }
            clock.Stop();
            Console.WriteLine();
            Console.Write(report.ToText());
            // 耗时只在 Harness 里读墙钟；它不进入任何模拟状态，也不进入 JSON 结果。
            Console.WriteLine("用时: " + clock.ElapsedMilliseconds + " ms（" + report.Runs + " 次）");
            Console.WriteLine("策略: " + strategy + "  命令: 接受 " + accepted + "  拒绝 " + rejected + "  未执行 " + notExecuted);
            List<string> keys = new List<string>(reasons.Keys);
            keys.Sort(StringComparer.Ordinal);
            for (int i = 0; i < keys.Count; i++) Console.WriteLine("  " + keys[i] + " ×" + reasons[keys[i]]);
            if (csvPath != null)
            {
                File.WriteAllText(csvPath, csv.ToString(), new System.Text.UTF8Encoding(false));
                Console.WriteLine("已写逐种子结果: " + csvPath);
            }
            string jsonPath = Opt(o, "json", null);
            if (jsonPath != null)
            {
                File.WriteAllText(jsonPath, report.ToJson(), new System.Text.UTF8Encoding(false));
                Console.WriteLine("已写结果: " + jsonPath);
            }
            return 0;
        }
    }
}
