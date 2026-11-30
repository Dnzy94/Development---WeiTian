using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Colony.Core.Agriculture;
using Colony.Core.Education;
using Colony.Core.Kernel;
using Colony.Core.Lifecycle;
using Colony.Core.Needs;
using Colony.Core.Population;
using Colony.Core.Skills;
using Colony.Core.Storage;
using Colony.Core.Workforce;
using Colony.Core.Workshop;
using Colony.IO;
using Colony.Runtime;

namespace Colony.Harness
{
    /// <summary>
    /// U5 Alpha 可玩性审计（只读，不改任何模拟规则）。
    /// 每次运行 = 一个 GameSession（与游戏相同的装配），逐日推进；
    /// 场景只通过玩家路径影响模拟：ManagementController 提交的 Core 命令（31 / 32 / 34 / 52），
    /// 玩家代理只看玩家能看到的信息（SettlementView 的警告与缺员说明），按固定间隔检查。
    /// 确定性：没有墙钟、没有额外随机数；同样的种子 + 场景得到同样的结果。
    /// </summary>
    internal static class AlphaAudit
    {
        // ---------- 场景 ----------

        internal sealed class Scenario
        {
            public string Name = "";
            public string Description = "";
            /// <summary>开局与固定日程的操作（游戏日 → 操作）。</summary>
            public List<KeyValuePair<int, Action<ManagementController>>> Script = new List<KeyValuePair<int, Action<ManagementController>>>();
            /// <summary>玩家代理检查间隔（天），0 = 不干预。</summary>
            public int CheckEvery;
            /// <summary>代理第一次看到相关警告时先把被搞坏的设置恢复为默认（失败恢复实验）。</summary>
            public bool RepairOnWarning;
            public Scenario At(int day, Action<ManagementController> a) { Script.Add(new KeyValuePair<int, Action<ManagementController>>(day, a)); return this; }
        }

        private static readonly int[] DefaultTarget = new int[Job.Count + 1];

        private static void ResetDefaults(ManagementController m)
        {
            for (int j = 1; j <= Job.Count; j++)
            {
                m.SetTarget(j, DefaultTarget[j]);
                if (m.PriorityValue(j) > 9) m.SetTier(j, PriorityTier.Normal);
                if (m.Paused(j)) m.SetPaused(j, false);
            }
        }

        private static int Scaled(int v, int permille) { return Math.Max(v == 0 ? 0 : 1, (int)((v * (long)permille + 500) / 1000)); }

        public static List<Scenario> Suite(string suite)
        {
            List<Scenario> s = new List<Scenario>();
            switch (suite)
            {
                case "baseline":
                    s.Add(new Scenario { Name = "baseline", Description = "默认政策，不干预" });
                    break;
                case "workforce":
                    s.Add(new Scenario { Name = "W-A-default", Description = "默认目标（合计 16）" });
                    s.Add(new Scenario { Name = "W-B-minus20", Description = "全部目标 −20%（四舍五入，非零岗位至少 1）" }.At(0, m => { for (int j = 1; j <= Job.Count; j++) m.SetTarget(j, Scaled(DefaultTarget[j], 800)); }));
                    s.Add(new Scenario { Name = "W-C-minus30", Description = "全部目标 −30%" }.At(0, m => { for (int j = 1; j <= Job.Count; j++) m.SetTarget(j, Scaled(DefaultTarget[j], 700)); }));
                    s.Add(new Scenario { Name = "W-D-keep-food-fuel", Description = "农业 6、伐木 3 不变；采石 / 手工 / 纺织 / 烹饪各 1" }.At(0, m => { m.SetTarget(Job.Mining, 1); m.SetTarget(Job.Crafting, 1); m.SetTarget(Job.Textile, 1); m.SetTarget(Job.Cooking, 1); }));
                    s.Add(new Scenario { Name = "W-E-drop-lowest", Description = "只取消最低优先级岗位（采石 2 → 0）" }.At(0, m => m.SetTarget(Job.Mining, 0)));
                    break;
                case "failure":
                    s.Add(new Scenario { Name = "F1-normal", Description = "默认政策，代理每 15 天检查" , CheckEvery = 15 });
                    s.Add(new Scenario { Name = "F2-food-pressure", Description = "开局农业目标降到默认的三分之一；代理每 15 天检查，看到食物或人口警告后恢复默认并处理", CheckEvery = 15, RepairOnWarning = true }.At(0, m => m.SetTarget(Job.Farming, Math.Max(1, DefaultTarget[Job.Farming] / 3))));
                    s.Add(new Scenario { Name = "F3-fuel-pressure", Description = "开局伐木目标降到 1；看到燃料警告后恢复", CheckEvery = 15, RepairOnWarning = true }.At(0, m => m.SetTarget(Job.Forestry, 1)));
                    s.Add(new Scenario { Name = "F4-bad-allocation", Description = "采石 / 手工 / 纺织目标各 6 且 Critical，农业、伐木 Low；看到警告后恢复", CheckEvery = 15, RepairOnWarning = true }.At(0, m =>
                    {
                        m.SetTarget(Job.Mining, 6); m.SetTarget(Job.Crafting, 6); m.SetTarget(Job.Textile, 6);
                        m.SetTier(Job.Mining, PriorityTier.Critical); m.SetTier(Job.Crafting, PriorityTier.Critical); m.SetTier(Job.Textile, PriorityTier.Critical);
                        m.SetTier(Job.Farming, PriorityTier.Low); m.SetTier(Job.Forestry, PriorityTier.Low);
                    }));
                    s.Add(new Scenario { Name = "F5-pause-critical", Description = "第 270 天（入冬前）暂停伐木营地；看到燃料警告后恢复", CheckEvery = 15, RepairOnWarning = true }.At(270, m => m.SetPaused(Job.Forestry, true)));
                    s.Add(new Scenario { Name = "F6-short-crisis", Description = "第 60–90 天（播种期）暂停农场与伐木营地，第 90 天自行恢复；之后代理每 15 天检查", CheckEvery = 15 }
                        .At(60, m => { m.SetPaused(Job.Farming, true); m.SetPaused(Job.Forestry, true); })
                        .At(90, m => { m.SetPaused(Job.Farming, false); m.SetPaused(Job.Forestry, false); }));
                    break;
                case "micro":
                    s.Add(new Scenario { Name = "M-A-none", Description = "全程不干预" });
                    s.Add(new Scenario { Name = "M-B-30d", Description = "每 30 天检查一次", CheckEvery = 30 });
                    s.Add(new Scenario { Name = "M-C-15d", Description = "每 15 天检查一次", CheckEvery = 15 });
                    s.Add(new Scenario { Name = "M-D-7d", Description = "每 7 天检查一次", CheckEvery = 7 });
                    break;
                default: throw new ArgumentException("未知审计组: " + suite + "（baseline / workforce / failure / micro）");
            }
            return s;
        }

        // ---------- 玩家代理（只用玩家可见信息）----------

        private static readonly int[] NonEssential = { Job.Mining, Job.Textile, Job.Crafting, Job.Cooking };

        private sealed class Agent
        {
            public bool Repaired;
            public int FirstWarningDay = -1, RepairDay = -1;
            public int Submitted, Rejected;

            private void Count(CommandResult r) { if (r.Submitted) Submitted++; if (!r.Accepted) Rejected++; }

            /// <summary>
            /// 一次检查：看警告做战略决定。食物 / 燃料警告 → 该行业 Critical、目标 +1（最多默认 +2），没有空闲合格劳力就把非必要行业目标 −1；
            /// 没有食物与燃料警告 → 非必要行业目标逐次恢复 1 人。
            /// </summary>
            public void Check(int day, SettlementView v, ManagementController m, bool repair)
            {
                v.Refresh();
                bool food = false, fuel = false, decline = false;
                foreach (SettlementWarning w in v.Warnings)
                {
                    if (w.Code == "food_low" || w.Code == "food_none" || w.Code == "farming_stopped") food = true;
                    if (w.Code == "fuel_low" || w.Code == "fuel_none" || w.Code == "fuel_work_stopped") fuel = true;
                    if (w.Code == "population_declining") decline = true;
                }
                if ((food || fuel || decline) && FirstWarningDay < 0) FirstWarningDay = day;
                if (repair && !Repaired && (food || fuel || decline))
                {
                    int before = m.PendingCount;
                    ResetDefaults(m);
                    Submitted += m.PendingCount - before;
                    Repaired = true;
                    RepairDay = day;
                    return;
                }
                if (food) Push(Job.Farming, v, m);
                if (fuel) Push(Job.Forestry, v, m);
                if (!food && !fuel)
                {
                    foreach (int j in NonEssential)
                        if (m.Target(j) < DefaultTarget[j]) { Count(m.SetTarget(j, m.Target(j) + 1)); break; }
                }
            }

            private void Push(int job, SettlementView v, ManagementController m)
            {
                if (m.Tier(job) != PriorityTier.Critical) Count(m.SetTier(job, PriorityTier.Critical));
                if (m.Target(job) < DefaultTarget[job] + 2) Count(m.SetTarget(job, m.Target(job) + 1));
                JobRow row = v.JobRowOf(job);
                if (row != null && row.FreeEligible == 0)
                    foreach (int j in NonEssential)
                        if (m.Target(j) > 0) { Count(m.SetTarget(j, m.Target(j) - 1)); break; }
            }
        }

        // ---------- 指标 ----------

        private static readonly List<string> Columns = new List<string>();
        private static int C(string name) { int i = Columns.IndexOf(name); if (i < 0) throw new ArgumentException(name); return i; }

        private static void BuildColumns()
        {
            if (Columns.Count > 0) return;
            string[] fixedCols =
            {
                "extinct", "pop_start", "pop_end", "pop_min", "pop_max", "births", "deaths", "deaths_age", "deaths_disease", "deaths_malnutrition", "deaths_cold", "deaths_injury", "deaths_flood",
                "children_end", "workage_end", "elderly_end", "students_avg_x10", "teachers_avg_x10", "apprentices_avg_x10", "idle_assigned_avg_x10", "nojob_adults_avg_x10",
                "decline_longest_days",
                "target_avg_x10", "actual_avg_x10", "unmet_job_days", "idle_qualified_avg_x10", "job_changes", "teacher_days", "apprentice_days",
                "filled_farming_avg_x10", "filled_forestry_avg_x10", "filled_mining_avg_x10", "filled_crafting_avg_x10", "filled_textile_avg_x10", "filled_cooking_avg_x10",
                "food_shortage_days", "food_short_longest", "fuel_shortage_days", "fuel_short_longest", "food_short_first_day", "fuel_short_first_day", "last_short_day",
                "qualified_end", "graduates", "gain_work", "gain_teach", "gain_apprentice", "books", "book_reading_days", "innovations",
                "commands", "rejected_commands", "first_warning_day", "repair_day", "warning_days", "harvest_zero_years"
            };
            Columns.AddRange(fixedCols);
            for (int k = 0; k < ResourceKind.ExtendedCount; k++)
            {
                string n = StorageParamFile.ResourceName(k);
                Columns.Add(n + "_initial"); Columns.Add(n + "_min"); Columns.Add(n + "_max"); Columns.Add(n + "_final");
                Columns.Add(n + "_produced"); Columns.Add(n + "_consumed"); Columns.Add(n + "_short_days");
            }
            for (int j = 1; j <= Job.Count; j++)
            {
                string n = WorldView.JobLabel(j).ToLowerInvariant();
                Columns.Add(n + "_active_days"); Columns.Add(n + "_paused_days"); Columns.Add(n + "_noworker_days");
                Columns.Add(n + "_missinginput_days"); Columns.Add(n + "_noorder_days"); Columns.Add(n + "_productive_days");
            }
        }

        internal sealed class Run
        {
            public string Scenario; public ulong Seed; public long[] V;
        }

        public static Run RunOne(string content, string preset, Scenario sc, ulong seed, int years, UiParams ui, WorkshopParams wsp)
        {
            BuildColumns();
            GameSession s = new GameSession(content, seed, preset);
            ManagementController m = new ManagementController(s);
            SettlementView view = new SettlementView(s, new ResidentView(s), ui);
            view.AttachManagement(m);
            Simulation sim = s.Simulation;
            PopulationOracleView pop = sim.Oracle.Get<PopulationOracleView>();
            StorageOracleView st = sim.Oracle.Get<StorageOracleView>();
            WorkforceOracleView wf = sim.Oracle.Get<WorkforceOracleView>();
            WorkshopOracleView ws = sim.Oracle.Get<WorkshopOracleView>();
            EducationOracleView ed = sim.Oracle.Get<EducationOracleView>();
            SkillsOracleView sk = sim.Oracle.Get<SkillsOracleView>();
            NeedsOracleView needs = sim.Oracle.Get<NeedsOracleView>();
            LifecycleOracleView life = sim.Oracle.Get<LifecycleOracleView>();

            long[] v = new long[Columns.Count];
            int kinds = ResourceKind.ExtendedCount;
            long[] min = new long[kinds], max = new long[kinds];
            for (int k = 0; k < kinds; k++) { min[k] = max[k] = st.Stock(k); v[C(StorageParamFile.ResourceName(k) + "_initial")] = st.Stock(k) / 1000; }
            v[C("pop_start")] = pop.AliveCount;
            int popMin = pop.AliveCount, popMax = pop.AliveCount, peak = pop.AliveCount, declineRun = 0, declineLongest = 0;
            long births0 = life.BirthsTotal, deaths0 = life.DeathsTotal, moves0 = wf.TotalMoves;
            long sumStudents = 0, sumTeachers = 0, sumApprentices = 0, sumIdle = 0, sumNoJob = 0, sumTarget = 0, sumActual = 0, sumIdleQ = 0, unmet = 0, warnDays = 0;
            long[] sumFilled = new long[Job.Count + 1];
            int foodRun = 0, fuelRun = 0, foodLongest = 0, fuelLongest = 0, foodFirst = -1, fuelFirst = -1, lastShort = -1;
            int[] jobBatches = new int[Job.Count + 1];
            long harvest0 = 0; long yearHarvest = 0; int zeroYears = 0;
            Agent agent = new Agent();
            int days = years * 360;
            int scriptAt = 0;
            List<KeyValuePair<int, Action<ManagementController>>> script = new List<KeyValuePair<int, Action<ManagementController>>>(sc.Script);
            script.Sort((a, b) => a.Key.CompareTo(b.Key));

            for (int day = 0; day < days; day++)
            {
                // 玩家在这一天开始前的操作（命令在下一次 Step 开头执行）
                while (scriptAt < script.Count && script[scriptAt].Key == day) { int before = m.PendingCount; script[scriptAt].Value(m); agent.Submitted += m.PendingCount - before; scriptAt++; }
                if (sc.CheckEvery > 0 && day > 0 && day % sc.CheckEvery == 0) agent.Check(day, view, m, sc.RepairOnWarning);
                s.StepDays(1);
                if (pop.AliveCount == 0) { v[C("extinct")] = 1; break; }

                // ---- 每日观察（只读）----
                int alive = pop.AliveCount;
                popMin = Math.Min(popMin, alive); popMax = Math.Max(popMax, alive);
                if (alive >= peak) { peak = alive; declineRun = 0; } else { declineRun++; declineLongest = Math.Max(declineLongest, declineRun); }
                sumStudents += ed.StudentCount; sumTeachers += ed.TeacherCount; sumApprentices += ed.ApprenticeCount;
                int skDay = sk.Model.Day;
                bool[] worked = new bool[Job.Count + 1];
                for (int id = 1; id <= pop.PersonCount; id++)
                {
                    if (!pop.IsAlive(id) || pop.HouseholdOf(id) == 0) continue;
                    int j = pop.JobOf(id);
                    if (Job.IsValid(j))
                    {
                        if (skDay > 0 && sk.Model.LastPracticeDay(id, j - 1) == skDay - 1) worked[j] = true; else sumIdle++;
                    }
                    else if (needs.BandOf(id) == AgeBand.Worker) sumNoJob++;
                }
                sumIdleQ += wf.IdleWorkers;
                for (int j = 1; j <= Job.Count; j++)
                {
                    int eq = wf.EffectiveQuota(j), filled = wf.Filled(j);
                    sumTarget += eq; sumActual += filled; sumFilled[j] += filled;
                    if (filled < eq) unmet++;
                    string n = WorldView.JobLabel(j).ToLowerInvariant();
                    if (worked[j]) v[C(n + "_active_days")]++;
                    if (wf.IsPaused(j)) v[C(n + "_paused_days")]++;
                    else if (eq > 0 && filled == 0) v[C(n + "_noworker_days")]++;
                    bool hasRecipe = false, hasOrder = false, waiting = false;
                    for (int r = 0; r < Craft.Count; r++) if (wsp.Job[r] == j) hasRecipe = true;
                    for (int i = 0; i < ws.QueueLength; i++)
                    {
                        if (wsp.Job[ws.OrderRecipe(i)] != j) continue;
                        hasOrder = true;
                        if (ws.OrderStatus(i) == WorkshopModel.StatusWaitingInputs) waiting = true;
                    }
                    if (waiting) v[C(n + "_missinginput_days")]++;
                    if (hasRecipe && !hasOrder) v[C(n + "_noorder_days")]++;
                    int batches = 0;
                    for (int r = 0; r < Craft.Count; r++) if (wsp.Job[r] == j) batches += ws.BatchesDone(r);
                    bool productive = batches > jobBatches[j];
                    jobBatches[j] = batches;
                    if (j == Job.Farming) productive = st.LastDayFlow(ResourceKind.Food, FlowCause.InHarvest) + st.LastDayFlow(ResourceKind.Seed, FlowCause.InHarvest) > 0;
                    if (productive) v[C(n + "_productive_days")]++;
                }
                for (int k = 0; k < kinds; k++)
                {
                    long stock = st.Stock(k);
                    if (stock < min[k]) min[k] = stock;
                    if (stock > max[k]) max[k] = stock;
                    if (st.LastDayFlow(k, FlowCause.Shortage) > 0) v[C(StorageParamFile.ResourceName(k) + "_short_days")]++;
                }
                bool foodShort = st.LastDayFlow(ResourceKind.Food, FlowCause.Shortage) > 0, fuelShort = st.LastDayFlow(ResourceKind.Fuel, FlowCause.Shortage) > 0;
                foodRun = foodShort ? foodRun + 1 : 0; fuelRun = fuelShort ? fuelRun + 1 : 0;
                foodLongest = Math.Max(foodLongest, foodRun); fuelLongest = Math.Max(fuelLongest, fuelRun);
                if (foodShort && foodFirst < 0) foodFirst = day;
                if (fuelShort && fuelFirst < 0) fuelFirst = day;
                if (foodShort || fuelShort) lastShort = day;
                long h = st.Flow(ResourceKind.Food, FlowCause.InHarvest) + st.Flow(ResourceKind.Seed, FlowCause.InHarvest);
                if (day % 360 == 359) { yearHarvest = h - harvest0; harvest0 = h; if (yearHarvest == 0) zeroYears++; }
                if (sc.CheckEvery > 0 && day % 15 == 0)
                {
                    // 每 15 天抽样一次"界面上是否有警告"（与代理是否检查无关，只用于统计）
                    view.Refresh();
                    foreach (SettlementWarning w in view.Warnings) if (w.Level != WarningLevel.Info) { warnDays += 15; break; }
                }
            }

            int observed = (int)Math.Max(1, sk.Model.Day);
            v[C("pop_end")] = pop.AliveCount; v[C("pop_min")] = popMin; v[C("pop_max")] = popMax;
            v[C("births")] = life.BirthsTotal - births0; v[C("deaths")] = life.DeathsTotal - deaths0;
            for (int id = 1; id <= pop.PersonCount; id++)
            {
                if (pop.HouseholdOf(id) == 0) continue;
                if (pop.IsAlive(id))
                {
                    int band = needs.BandOf(id);
                    if (band == AgeBand.Child) v[C("children_end")]++; else if (band == AgeBand.Elderly) v[C("elderly_end")]++; else v[C("workage_end")]++;
                    if (sk.Model.PrimarySpecialty(id) != 0) v[C("qualified_end")]++;
                    continue;
                }
                if (life.CauseCount(id) == 0) continue;
                switch (life.CauseAt(id, 0))
                {
                    case Cause.Age: v[C("deaths_age")]++; break;
                    case Cause.Disease: v[C("deaths_disease")]++; break;
                    case Cause.Malnutrition: v[C("deaths_malnutrition")]++; break;
                    case Cause.Cold: v[C("deaths_cold")]++; break;
                    case Cause.Injury: v[C("deaths_injury")]++; break;
                    case Cause.Flood: v[C("deaths_flood")]++; break;
                }
            }
            v[C("students_avg_x10")] = sumStudents * 10 / observed; v[C("teachers_avg_x10")] = sumTeachers * 10 / observed;
            v[C("apprentices_avg_x10")] = sumApprentices * 10 / observed; v[C("idle_assigned_avg_x10")] = sumIdle * 10 / observed;
            v[C("nojob_adults_avg_x10")] = sumNoJob * 10 / observed; v[C("decline_longest_days")] = declineLongest;
            v[C("target_avg_x10")] = sumTarget * 10 / observed; v[C("actual_avg_x10")] = sumActual * 10 / observed;
            v[C("unmet_job_days")] = unmet; v[C("idle_qualified_avg_x10")] = sumIdleQ * 10 / observed;
            v[C("job_changes")] = wf.TotalMoves - moves0; v[C("teacher_days")] = ed.TeacherDays; v[C("apprentice_days")] = sumApprentices;
            for (int j = 1; j <= Job.Count; j++) v[C("filled_" + WorldView.JobLabel(j).ToLowerInvariant() + "_avg_x10")] = sumFilled[j] * 10 / observed;
            v[C("food_shortage_days")] = v[C(StorageParamFile.ResourceName(ResourceKind.Food) + "_short_days")];
            v[C("fuel_shortage_days")] = v[C(StorageParamFile.ResourceName(ResourceKind.Fuel) + "_short_days")];
            v[C("food_short_longest")] = foodLongest; v[C("fuel_short_longest")] = fuelLongest;
            v[C("food_short_first_day")] = foodFirst; v[C("fuel_short_first_day")] = fuelFirst; v[C("last_short_day")] = lastShort;
            v[C("graduates")] = sk.TotalGraduates;
            v[C("gain_work")] = ed.GainedBy(EducationModel.SourceWork); v[C("gain_teach")] = ed.GainedBy(EducationModel.SourceTeach);
            v[C("gain_apprentice")] = ed.GainedBy(EducationModel.SourceApprentice);   // 技能点（不是千分单位）
            v[C("books")] = sk.Library == null ? 0 : sk.Library.BookCount;
            v[C("book_reading_days")] = sk.Library == null ? 0 : sk.Library.ReadingDays;
            v[C("innovations")] = sk.Innovation == null ? 0 : sk.Innovation.RecordCount;
            int rejected = 0;
            foreach (CommandRecord r in m.Records) if (r.State == CommandState.Rejected) rejected++;
            v[C("commands")] = agent.Submitted; v[C("rejected_commands")] = agent.Rejected + rejected;
            v[C("first_warning_day")] = agent.FirstWarningDay; v[C("repair_day")] = agent.RepairDay; v[C("warning_days")] = warnDays;
            v[C("harvest_zero_years")] = zeroYears;
            for (int k = 0; k < kinds; k++)
            {
                string n = StorageParamFile.ResourceName(k);
                v[C(n + "_min")] = min[k] / 1000; v[C(n + "_max")] = max[k] / 1000; v[C(n + "_final")] = st.Stock(k) / 1000;
                v[C(n + "_produced")] = st.Produced(k) / 1000; v[C(n + "_consumed")] = st.Consumed(k) / 1000;
            }
            return new Run { Scenario = sc.Name, Seed = seed, V = v };
        }

        // ---------- 命令入口 ----------

        // ---------- 节奏审计 ----------

        private static readonly string[] PhaseNames = { "D1-30", "D31-90", "D91-360", "Year 2", "Year 3", "Year 4", "Year 5" };
        private static int PhaseOf(int day) { return day < 30 ? 0 : day < 90 ? 1 : day < 360 ? 2 : Math.Min(6, 2 + day / 360); }

        /// <summary>
        /// 逐日观察（默认政策 + 每 15 天检查的代理）：每个阶段里有警告的天数、新出现的警告次数、玩家命令、出生、死亡、短缺天数，
        /// 以及最长"空转期"（连续没有警告、没有命令、没有出生死亡的天数）。只读。
        /// </summary>
        public static string Pacing(string content, string preset, ulong first, ulong last, UiParams ui)
        {
            int phases = PhaseNames.Length;
            long[] warnDays = new long[phases], onsets = new long[phases], cmds = new long[phases], births = new long[phases], deaths = new long[phases], shortDays = new long[phases], quiet = new long[phases], len = new long[phases];
            StringBuilder perSeed = new StringBuilder();
            for (ulong seed = first; seed <= last; seed++)
            {
                GameSession s = new GameSession(content, seed, preset);
                ManagementController m = new ManagementController(s);
                SettlementView v = new SettlementView(s, new ResidentView(s), ui);
                v.AttachManagement(m);
                LifecycleOracleView life = s.Simulation.Oracle.Get<LifecycleOracleView>();
                StorageOracleView st = s.Simulation.Oracle.Get<StorageOracleView>();
                Agent agent = new Agent();
                HashSet<string> active = new HashSet<string>();
                int quietRun = 0; long longestQuiet = 0; int longestQuietStart = 0, runStart = 0;
                for (int day = 0; day < 5 * 360; day++)
                {
                    int ph = PhaseOf(day);
                    len[ph]++;
                    int before = agent.Submitted;
                    if (day > 0 && day % 15 == 0) agent.Check(day, v, m, false);
                    long b0 = life.BirthsTotal, d0 = life.DeathsTotal;
                    s.StepDays(1);
                    if (s.Simulation.Oracle.Get<PopulationOracleView>().AliveCount == 0) break;
                    v.Refresh();
                    bool warn = false;
                    HashSet<string> now = new HashSet<string>();
                    foreach (SettlementWarning w in v.Warnings) if (w.Level != WarningLevel.Info) { warn = true; now.Add(w.Code); if (!active.Contains(w.Code)) onsets[ph]++; }
                    active = now;
                    if (warn) warnDays[ph]++;
                    int c = agent.Submitted - before;
                    cmds[ph] += c;
                    long nb = life.BirthsTotal - b0, nd = life.DeathsTotal - d0;
                    births[ph] += nb; deaths[ph] += nd;
                    bool sh = st.LastDayFlow(ResourceKind.Food, FlowCause.Shortage) > 0 || st.LastDayFlow(ResourceKind.Fuel, FlowCause.Shortage) > 0;
                    if (sh) shortDays[ph]++;
                    bool eventful = warn || c > 0 || nb > 0 || nd > 0 || sh;
                    if (eventful) quietRun = 0;
                    else { if (quietRun == 0) runStart = day; quietRun++; quiet[ph]++; if (quietRun > longestQuiet) { longestQuiet = quietRun; longestQuietStart = runStart; } }
                }
                perSeed.Append("| ").Append(seed).Append(" | ").Append(longestQuiet).Append(" | day ").Append(longestQuietStart).Append("–").Append(longestQuietStart + longestQuiet - 1).Append(" |\n");
            }
            int n = (int)(last - first + 1);
            StringBuilder md = new StringBuilder("## pacing\n\n种子 " + first + "–" + last + "，默认政策，代理每 15 天检查。每格是各种子的平均值（天数或次数）；\"安静天\" = 没有 Warning / Critical 警告、没有命令、没有出生死亡、没有短缺。\n\n");
            md.Append("| 阶段 | 天数 | 有警告的天 | 新警告 | 玩家命令 | 出生 | 死亡 | 短缺天 | 安静天 |\n|---|---|---|---|---|---|---|---|---|\n");
            for (int p = 0; p < phases; p++)
            {
                md.Append("| ").Append(PhaseNames[p]).Append(" | ").Append(len[p] / n);
                foreach (long[] a in new[] { warnDays, onsets, cmds, births, deaths, shortDays, quiet }) md.Append(" | ").Append(F1((double)a[p] / n));
                md.Append(" |\n");
            }
            md.Append("\n最长连续安静期（每个种子）：\n\n| 种子 | 天数 | 区间 |\n|---|---|---|\n").Append(perSeed);
            return md.ToString();
        }

        public static string Preset = StartPreset.Legacy;

        public static void Init(string content, string preset)
        {
            Preset = string.IsNullOrEmpty(preset) ? StartPreset.Legacy : preset;
            WorkforceParams p = WorkforceParamFile.Read(Path.Combine(content, "workforce.json"));
            StartPresetFile.Load(content, Preset).ApplyTo(p); // 代理"恢复默认"用这一档的默认目标
            for (int j = 1; j <= Job.Count; j++) DefaultTarget[j] = p.DefaultQuota[j - 1];
        }

        /// <summary>U5：各开局预设的横向对照（同一组种子）。scenarioSuffix 选每个预设下要比较的场景（例如 "M-A-none"）。</summary>
        public static string PresetComparison(List<Run> runs, List<string> presets, string scenarioSuffix, string title)
        {
            StringBuilder md = new StringBuilder("### " + title + "（场景 " + scenarioSuffix + "）\n\n| Metric |");
            foreach (string p in presets) md.Append(' ').Append(p).Append(" |");
            md.Append("\n|---|");
            foreach (string p in presets) md.Append("---:|");
            md.Append('\n');
            Func<string, string, double> mean = (p, col) => Mean(Values(runs, p + "/" + scenarioSuffix, col));
            Func<string, Func<long[], bool>, int> count = (p, pred) => CountWhere(runs, p + "/" + scenarioSuffix, pred);
            List<KeyValuePair<string, Func<string, string>>> rows = new List<KeyValuePair<string, Func<string, string>>>
            {
                Kv("Starting population (mean)", p => F1(mean(p, "pop_start"))),
                Kv("Survival (not extinct)", p => (Values(runs, p + "/" + scenarioSuffix, "pop_end").Count - count(p, x => x[C("extinct")] == 1)) + " / " + Values(runs, p + "/" + scenarioSuffix, "pop_end").Count),
                Kv("Population halved", p => count(p, x => x[C("pop_end")] * 2 < x[C("pop_start")]).ToString()),
                Kv("Population declined (end < start)", p => count(p, x => x[C("pop_end")] < x[C("pop_start")]).ToString()),
                Kv("Final population (mean)", p => F1(mean(p, "pop_end"))),
                Kv("Final / starting population", p => F1(100.0 * mean(p, "pop_end") / Math.Max(1, mean(p, "pop_start"))) + "%"),
                Kv("Deaths (mean)", p => F1(mean(p, "deaths"))),
                Kv("Deaths per starting resident", p => (mean(p, "deaths") / Math.Max(1, mean(p, "pop_start"))).ToString("0.000", CultureInfo.InvariantCulture)),
                Kv("Deaths: cold / malnutrition / age", p => F1(mean(p, "deaths_cold")) + " / " + F1(mean(p, "deaths_malnutrition")) + " / " + F1(mean(p, "deaths_age"))),
                Kv("Births (mean)", p => F1(mean(p, "births"))),
                Kv("Settlements with food shortage", p => count(p, x => x[C("food_shortage_days")] > 0).ToString()),
                Kv("Settlements with fuel shortage", p => count(p, x => x[C("fuel_shortage_days")] > 0).ToString()),
                Kv("Fuel shortage days (mean)", p => F1(mean(p, "fuel_shortage_days"))),
                Kv("Longest fuel shortage (mean / max)", p => F1(mean(p, "fuel_short_longest")) + " / " + Values(runs, p + "/" + scenarioSuffix, "fuel_short_longest")[Values(runs, p + "/" + scenarioSuffix, "fuel_short_longest").Count - 1]),
                Kv("Food at start per resident", p => F1(mean(p, "food_initial") / Math.Max(1, mean(p, "pop_start")))),
                Kv("Fuel at start per resident", p => F1(mean(p, "fuel_initial") / Math.Max(1, mean(p, "pop_start")))),
                Kv("Min food per resident (mean)", p => F1(mean(p, "food_min") / Math.Max(1, mean(p, "pop_start")))),
                Kv("Target workers (daily mean)", p => F1(mean(p, "target_avg_x10") / 10)),
                Kv("Actual workers (daily mean)", p => F1(mean(p, "actual_avg_x10") / 10)),
                Kv("Actual workers per resident", p => (mean(p, "actual_avg_x10") / 10 / Math.Max(1, mean(p, "pop_start"))).ToString("0.00", CultureInfo.InvariantCulture)),
                Kv("Unmet job-days (mean)", p => F1(mean(p, "unmet_job_days"))),
                Kv("Unmet job-days per day (≈ rows showing 'Cannot fulfil')", p => (mean(p, "unmet_job_days") / 1800).ToString("0.00", CultureInfo.InvariantCulture)),
                Kv("Idle qualified workers (daily mean)", p => F1(mean(p, "idle_qualified_avg_x10") / 10)),
                Kv("Idle assigned (no real work, daily mean)", p => F1(mean(p, "idle_assigned_avg_x10") / 10)),
                Kv("Teacher days / apprentice days", p => F1(mean(p, "teacher_days")) + " / " + F1(mean(p, "apprentice_days"))),
                Kv("Player commands (mean)", p => F1(mean(p, "commands"))),
            };
            foreach (KeyValuePair<string, Func<string, string>> r in rows)
            {
                md.Append("| ").Append(r.Key).Append(" |");
                foreach (string p in presets) md.Append(' ').Append(r.Value(p)).Append(" |");
                md.Append('\n');
            }
            return md.Append('\n').ToString();
        }

        private static KeyValuePair<string, Func<string, string>> Kv(string k, Func<string, string> f) { return new KeyValuePair<string, Func<string, string>>(k, f); }

        public static string Csv(List<Run> runs)
        {
            BuildColumns();
            StringBuilder b = new StringBuilder("scenario,seed," + string.Join(",", Columns.ToArray()) + "\n");
            foreach (Run r in runs)
            {
                b.Append(r.Scenario).Append(',').Append(r.Seed.ToString(CultureInfo.InvariantCulture));
                foreach (long x in r.V) b.Append(',').Append(x.ToString(CultureInfo.InvariantCulture));
                b.Append('\n');
            }
            return b.ToString();
        }

        public static List<long> Values(List<Run> runs, string scenario, string column)
        {
            int c = C(column);
            List<long> v = new List<long>();
            foreach (Run r in runs) if (r.Scenario == scenario) v.Add(r.V[c]);
            v.Sort();
            return v;
        }

        private static string F1(double x) { return x.ToString("0.0", CultureInfo.InvariantCulture); }
        private static double Mean(List<long> v) { long s = 0; foreach (long x in v) s += x; return v.Count == 0 ? 0 : (double)s / v.Count; }
        private static int CountWhere(List<Run> runs, string sc, Func<long[], bool> pred) { int n = 0; foreach (Run r in runs) if (r.Scenario == sc && pred(r.V)) n++; return n; }

        public static string Summary(List<Run> runs, List<Scenario> scenarios, string title, ulong first, ulong last, int years, string content)
        {
            StringBuilder md = new StringBuilder();
            md.Append("## ").Append(title).Append("\n\n种子 ").Append(first).Append("–").Append(last).Append("，每个 ").Append(years).Append(" 年；内容目录 `").Append(content)
              .Append("`。各场景从同一初始状态出发，差异只来自玩家命令（ManagementController → Core 命令）。数值带 `_x10` 的是 ×10 的日均值。\n\n");
            string[][] metrics =
            {
                new[] { "Population (end)", "pop_end" }, new[] { "Population (min)", "pop_min" }, new[] { "Births", "births" }, new[] { "Deaths", "deaths" },
                new[] { "Deaths: malnutrition", "deaths_malnutrition" }, new[] { "Deaths: cold", "deaths_cold" }, new[] { "Deaths: age", "deaths_age" }, new[] { "Deaths: disease", "deaths_disease" },
                new[] { "Food (end)", "food_final" }, new[] { "Food (min)", "food_min" }, new[] { "Fuel (end)", "fuel_final" }, new[] { "Fuel (min)", "fuel_min" },
                new[] { "Timber (end)", "timber_final" }, new[] { "Lumber (end)", "lumber_final" },
                new[] { "Food shortage days", "food_shortage_days" }, new[] { "Longest food shortage", "food_short_longest" },
                new[] { "Fuel shortage days", "fuel_shortage_days" }, new[] { "Longest fuel shortage", "fuel_short_longest" },
                new[] { "Longest population decline (days)", "decline_longest_days" },
                new[] { "Idle (assigned, no real work) ×10", "idle_assigned_avg_x10" }, new[] { "Idle qualified (free) ×10", "idle_qualified_avg_x10" },
                new[] { "Target workers ×10", "target_avg_x10" }, new[] { "Actual workers ×10", "actual_avg_x10" }, new[] { "Unmet job-days", "unmet_job_days" },
                new[] { "Job changes", "job_changes" }, new[] { "Teacher days", "teacher_days" }, new[] { "Apprentice days", "apprentice_days" },
                new[] { "Skill gain: apprentice", "gain_apprentice" }, new[] { "Skill gain: teaching", "gain_teach" }, new[] { "Qualified (end)", "qualified_end" },
                new[] { "Books", "books" }, new[] { "Innovations", "innovations" }, new[] { "Zero-harvest years", "harvest_zero_years" },
                new[] { "Player commands", "commands" }, new[] { "Rejected commands", "rejected_commands" }, new[] { "First warning day", "first_warning_day" }, new[] { "Repair day", "repair_day" }
            };
            foreach (Scenario sc in scenarios)
            {
                List<long> pops = Values(runs, sc.Name, "pop_end");
                if (pops.Count == 0) continue;
                md.Append("### ").Append(sc.Name).Append(" — ").Append(sc.Description).Append("\n\n| Metric | Mean | Median | Min | Max |\n|---|---|---|---|---|\n");
                foreach (string[] m in metrics)
                {
                    List<long> v = Values(runs, sc.Name, m[1]);
                    md.Append("| ").Append(m[0]).Append(" | ").Append(F1(Mean(v))).Append(" | ").Append(v[v.Count / 2]).Append(" | ").Append(v[0]).Append(" | ").Append(v[v.Count - 1]).Append(" |\n");
                }
                int n = pops.Count;
                md.Append("\n聚落（共 ").Append(n).Append("）：食物短缺 ").Append(CountWhere(runs, sc.Name, x => x[C("food_shortage_days")] > 0))
                  .Append("，燃料短缺 ").Append(CountWhere(runs, sc.Name, x => x[C("fuel_shortage_days")] > 0))
                  .Append("，人口下降（期末 < 期初）").Append(CountWhere(runs, sc.Name, x => x[C("pop_end")] < x[C("pop_start")]))
                  .Append("，人口减半 ").Append(CountWhere(runs, sc.Name, x => x[C("pop_end")] * 2 < x[C("pop_start")]))
                  .Append("，完全崩溃 ").Append(CountWhere(runs, sc.Name, x => x[C("extinct")] == 1))
                  .Append("，出现过全田绝收年份 ").Append(CountWhere(runs, sc.Name, x => x[C("harvest_zero_years")] > 0)).Append("\n\n");
                List<string> extinct = new List<string>();
                foreach (Run r in runs) if (r.Scenario == sc.Name && r.V[C("extinct")] == 1) extinct.Add(r.Seed.ToString(CultureInfo.InvariantCulture));
                if (extinct.Count > 0) md.Append("崩溃的种子：").Append(string.Join(", ", extinct.ToArray())).Append("\n\n");
            }
            return md.ToString();
        }
    }

    internal static partial class Program
    {
        private static int CmdAlphaAudit(Dictionary<string, string> o)
        {
            string content = Opt(o, "content", "content");
            int years = int.Parse(Opt(o, "years", "5"), CultureInfo.InvariantCulture);
            ulong first, last;
            ParseSeeds(Opt(o, "seeds", "1-100"), out first, out last);
            string suite = Opt(o, "suite", "baseline");
            string outPrefix = Opt(o, "out", null);
            string presetArg = Opt(o, "presets", Opt(o, "preset", StartPreset.Legacy));
            UiParams ui = UiParamFile.Read(Path.Combine(content, "ui.json"));
            WorkshopParams wsp = WorkshopParamFile.Read(Path.Combine(content, "workshop.json"));
            List<string> presets = new List<string>(presetArg.Split(','));
            if (suite == "pacing")
            {
                StringBuilder pace = new StringBuilder();
                foreach (string p in presets)
                {
                    AlphaAudit.Init(content, p);
                    pace.Append("# preset: ").Append(p).Append("\n\n").Append(AlphaAudit.Pacing(content, p, first, last, ui)).Append('\n');
                }
                Console.WriteLine(pace);
                if (outPrefix != null) File.WriteAllText(outPrefix + "-summary.md", pace.ToString(), new UTF8Encoding(false));
                return 0;
            }
            List<string> suites = suite == "all" ? new List<string> { "baseline", "workforce", "failure", "micro" }
                : suite == "presets" ? new List<string> { "micro", "failure" } : new List<string> { suite };
            bool prefix = presets.Count > 1 || presets[0] != StartPreset.Legacy;
            StringBuilder md = new StringBuilder();
            List<AlphaAudit.Run> all = new List<AlphaAudit.Run>();
            foreach (string p in presets)
            {
                AlphaAudit.Init(content, p);
                if (prefix) md.Append("# preset: ").Append(p).Append("\n\n");
                foreach (string su in suites)
                {
                    List<AlphaAudit.Scenario> scenarios = AlphaAudit.Suite(su);
                    if (prefix) foreach (AlphaAudit.Scenario sc in scenarios) sc.Name = p + "/" + sc.Name;
                    List<AlphaAudit.Run> runs = new List<AlphaAudit.Run>();
                    foreach (AlphaAudit.Scenario sc in scenarios)
                    {
                        for (ulong seed = first; seed <= last; seed++) runs.Add(AlphaAudit.RunOne(content, p, sc, seed, years, ui, wsp));
                        Console.WriteLine(su + " / " + sc.Name + " 完成");
                    }
                    all.AddRange(runs);
                    md.Append(AlphaAudit.Summary(runs, scenarios, su, first, last, years, content));
                }
            }
            if (presets.Count > 1)
            {
                StringBuilder cmp = new StringBuilder("# 开局预设对照（同一组种子 " + first + "–" + last + "，每个 " + years + " 年）\n\n");
                foreach (string sc in new[] { "M-A-none", "M-B-30d", "M-C-15d", "M-D-7d", "F2-food-pressure", "F3-fuel-pressure", "F4-bad-allocation", "F5-pause-critical", "F6-short-crisis" })
                    if (AlphaAudit.Values(all, presets[0] + "/" + sc, "pop_end").Count > 0) cmp.Append(AlphaAudit.PresetComparison(all, presets, sc, sc));
                md.Insert(0, cmp.ToString());
            }
            Console.WriteLine(md.ToString());
            if (outPrefix != null)
            {
                File.WriteAllText(outPrefix + ".csv", AlphaAudit.Csv(all), new UTF8Encoding(false));
                File.WriteAllText(outPrefix + "-summary.md", md.ToString(), new UTF8Encoding(false));
                Console.WriteLine("已写: " + outPrefix + ".csv / " + outPrefix + "-summary.md");
            }
            return 0;
        }
    }
}
