using System;
using System.Collections.Generic;
using System.IO;
using Colony.Core.Agriculture;
using Colony.Core.Kernel;
using Colony.Core.Lifecycle;
using Colony.Core.Population;
using Colony.Core.Storage;
using Colony.Core.Workforce;
using Colony.Core.Workshop;
using Colony.Core.World;
using Colony.IO;

namespace Colony.Runtime
{
    public enum WarningLevel
    {
        Info = 0,
        Warning = 1,
        Critical = 2
    }

    /// <summary>一条玩家提示。只在 Core 数据满足 ui.json 阈值时出现；文字写清楚事实与数字，不渲染焦虑。</summary>
    public sealed class SettlementWarning
    {
        public WarningLevel Level;
        /// <summary>稳定的代码（测试与去重用）：food_none / food_low / fuel_none / fuel_low / fuel_winter / population_declining / idle_many。</summary>
        public string Code = "";
        public string Title = "";
        public string Detail = "";
    }

    /// <summary>一种资源（名称来自 Core 资源名称表）。数量单位 = Core 内部千分单位 / 1000。</summary>
    public sealed class ResourceRow
    {
        public int Kind;
        public string Name = "";
        public long StockMilli;
        /// <summary>上一日的实际流入 / 流出（Core 账本按原因记录的 LastDayFlow 之和，千分单位）。只有 Core 已结算过至少一天时有效。</summary>
        public long LastDayInMilli;
        public long LastDayOutMilli;
        /// <summary>U5：上一日流入 / 流出按 Core 账本原因分项的文字（"In: harvested 120\nOut: eaten 21.6, spoiled 0.4"）。</summary>
        public string LastDayBreakdown = "";
        public bool HasLastDay;
        public long Amount { get { return StockMilli / 1000; } }
        public long LastDayNetMilli { get { return LastDayInMilli - LastDayOutMilli; } }
    }

    /// <summary>人口概况（全部由 ResidentView 的 Core 数据计数）。</summary>
    public sealed class PopulationSummary
    {
        public int Total;
        public int Households;
        public int Children;
        public int Adults;
        public int Elders;
        public int Working;
        public int Idle;
        public int Students;
        public int Apprentices;
        public int Teachers;
        public int NoJob;
        /// <summary>儿童且当天没有学习安排（状态 Child）。</summary>
        public int ChildrenAtHome;
        public int BirthsInWindow;
        public int DeathsInWindow;
        /// <summary>U5：窗口内的死亡按 Core 记录的第一死因计数（下标 = Colony.Core.Lifecycle.Cause）。</summary>
        public int[] DeathsByCause = new int[Colony.Core.Lifecycle.Cause.Count];

        /// <summary>"cold 2, malnutrition 1"；没有死亡时为空。</summary>
        public string DeathCauseText()
        {
            string s = "";
            for (int c = 0; c < DeathsByCause.Length; c++)
                if (DeathsByCause[c] > 0) s += (s.Length > 0 ? ", " : "") + SettlementView.CauseLabel(c) + " " + DeathsByCause[c];
            return s;
        }
        public int WindowDays;
    }

    /// <summary>一个岗位（编号来自 Core 的岗位定义 1..Job.Count，显示名是表现层翻译表）。</summary>
    public sealed class JobRow
    {
        public int Job;
        public string Label = "";
        public int Assigned;
        public int Working;
        public int Idle;
        /// <summary>玩家要的目标人数（有待执行的命令时 = 待执行值）。</summary>
        public int Quota;
        /// <summary>Core 当前已生效的目标人数。</summary>
        public int AppliedQuota;
        public bool TargetPending;
        public bool PriorityPending;
        public bool PausePending;
        /// <summary>每日调整实际使用的目标（工作点暂停时为 0）。</summary>
        public int EffectiveQuota;
        public bool Paused;
        public int PriorityValue;
        public PriorityTier Tier;
        /// <summary>现在能被分配到这个岗位的人：适合劳动、没有岗位、没被留作照料、技能达到岗位门槛（Core 的同一组条件）。</summary>
        public int FreeEligible;
        /// <summary>说明目标为什么（还）没有达到；达到时为空。</summary>
        public string Shortfall = "";
    }

    /// <summary>劳动力概况（Core 的适合劳动判断、照料保留、岗位）。</summary>
    public sealed class LaborSummary
    {
        public int WorkingAgeAdults;
        public int FitAdults;
        public int Assigned;
        public int ReservedForCare;
        public int Unfit;
        /// <summary>适合劳动、没有岗位、没被留作照料。</summary>
        public int Free;
        public int TotalTarget;
        public int MaxMovesPerDay;
    }

    /// <summary>一个生产点（岗位工作点）。Active 只在上一日有人真实开工时为 true（S11.3 的最后实践日，与居民 Working 同一判断）。</summary>
    public sealed class WorkplaceRow
    {
        public int Job;
        public string Label = "";
        public int Cell;
        public int Assigned;
        public int WorkedYesterday;
        public int TeachingHere;
        public bool Paused;
        /// <summary>真实开工：上一日有人真的在这里干活，且现在没有被暂停。</summary>
        public bool Active { get { return WorkedYesterday > 0 && !Paused; } }
        /// <summary>缺原料的订单所缺的资源（名称来自 Core）；没有则为空。</summary>
        public List<string> MissingInputs = new List<string>();
        /// <summary>一行状态：Paused / Active / Waiting for inputs / Not working。</summary>
        public string Status = "";
        /// <summary>这个岗位的工坊配方（"原料 → 产物"，资源名来自 Core）。</summary>
        public List<string> Recipes = new List<string>();
        /// <summary>这个岗位当前的工坊订单（配方、批次、状态，来自 Core 工坊队列）。</summary>
        public List<string> Orders = new List<string>();
    }

    /// <summary>
    /// U3 聚落视图模型：主 HUD、资源面板、人口与岗位概况、生产点、警告——全部从 Core 视图读，**只读**。
    /// 每个 Core tick 最多重算一次（同 U2 的原则：Core Step → 刷新视图模型 → UI 读视图模型）；读档换模拟对象时强制重算。
    /// 不估算任何东西：每日变化只用 Core 账本记录的上一日真实流水；警告只在 Core 数据满足 ui.json 阈值时出现。
    /// </summary>
    public sealed class SettlementView
    {
        private readonly GameSession _session;
        private readonly ResidentView _residents;
        private readonly UiParams _ui;
        private readonly WorkshopParams _workshop;
        private long _refreshedTick = -1;
        private object _simSeen;

        private readonly List<ResourceRow> _resources = new List<ResourceRow>();
        private readonly List<int> _primary = new List<int>();
        private readonly List<JobRow> _jobs = new List<JobRow>();
        private readonly List<WorkplaceRow> _workplaces = new List<WorkplaceRow>();
        private readonly List<SettlementWarning> _warnings = new List<SettlementWarning>();
        private readonly List<ResidentViewModel> _idle = new List<ResidentViewModel>();
        private PopulationSummary _population = new PopulationSummary();
        private LaborSummary _labor = new LaborSummary();
        private int _managementSeen;
        private ManagementController _management;

        /// <summary>U4：让岗位行显示玩家设置（含还没被 Core 执行的待执行值）。不设时显示 Core 当前值。</summary>
        public void AttachManagement(ManagementController management) { _management = management; _refreshedTick = -1; }

        public LaborSummary Labor { get { return _labor; } }

        public JobRow JobRowOf(int job)
        {
            foreach (JobRow j in _jobs) if (j.Job == job) return j;
            return null;
        }

        public SettlementView(GameSession session, ResidentView residents, UiParams ui)
        {
            if (session == null) throw new ArgumentNullException("session");
            if (residents == null) throw new ArgumentNullException("residents");
            if (ui == null) throw new ArgumentNullException("ui");
            ui.Validate();
            _session = session;
            _residents = residents;
            _ui = ui;
            _workshop = WorkshopParamFile.Read(Path.Combine(session.ContentDirectory, "workshop.json"));
            _storageParams = StorageParamFile.Read(Path.Combine(session.ContentDirectory, "storage.json"));
            foreach (string name in ui.Hud.PrimaryResources) _primary.Add(UiParams.ResourceKindOf(name));
            Refresh();
        }

        public static UiParams LoadUiParams(string contentDirectory) { return UiParamFile.Read(Path.Combine(contentDirectory, "ui.json")); }

        public UiParams Ui { get { return _ui; } }
        public ResidentView Residents { get { return _residents; } }
        public IList<ResourceRow> Resources { get { return _resources.AsReadOnly(); } }
        public IList<JobRow> Jobs { get { return _jobs.AsReadOnly(); } }
        public IList<WorkplaceRow> Workplaces { get { return _workplaces.AsReadOnly(); } }
        public IList<SettlementWarning> Warnings { get { return _warnings.AsReadOnly(); } }
        public IList<ResidentViewModel> IdleResidents { get { return _idle.AsReadOnly(); } }
        public PopulationSummary Population { get { return _population; } }

        /// <summary>主 HUD 的资源（ui.json 的 primary_resources，按 Core 名称查找）。</summary>
        public List<ResourceRow> PrimaryResources()
        {
            List<ResourceRow> rows = new List<ResourceRow>();
            foreach (int k in _primary) if (k < _resources.Count) rows.Add(_resources[k]);
            return rows;
        }

        public ResourceRow Resource(string name)
        {
            foreach (ResourceRow r in _resources) if (r.Name == name) return r;
            return null;
        }

        public WorkplaceRow Workplace(int job)
        {
            foreach (WorkplaceRow w in _workplaces) if (w.Job == job) return w;
            return null;
        }

        // ---------- 日期 ----------

        /// <summary>日期文字：Year / Month / Day 与季节都来自 Core 日历（GameTime）。</summary>
        public string DateLabel()
        {
            GameTime t = _session.Simulation.Time;
            return "Year " + t.Year + "  ·  Day " + t.DayOfYear + "  ·  " + t.Season;
        }

        public static string SpeedLabel(SimSpeed s) { return s == SimSpeed.Paused ? "Paused" : SimSpeeds.Label(s); }

        // ---------- 刷新 ----------

        public bool Refresh()
        {
            Simulation sim = _session.Simulation;
            int mv = _management == null ? 0 : _management.Version;
            if (_refreshedTick == sim.Tick && ReferenceEquals(_simSeen, sim) && mv == _managementSeen) return false;
            _managementSeen = mv;
            _residents.Refresh();
            ReadResources(sim);
            ReadPopulation(sim);
            ReadJobs(sim);
            ReadWorkplaces(sim);
            BuildWarnings();
            _refreshedTick = sim.Tick;
            _simSeen = sim;
            return true;
        }

        private void ReadResources(Simulation sim)
        {
            _resources.Clear();
            StorageOracleView storage = sim.Oracle.Get<StorageOracleView>();
            int kinds = ResourceKind.ExtendedCount;
            if (kinds > StorageParamFile.ResourceNameCount) kinds = StorageParamFile.ResourceNameCount;
            for (int k = 0; k < kinds; k++)
            {
                ResourceRow r = new ResourceRow();
                r.Kind = k;
                r.Name = StorageParamFile.ResourceName(k);
                r.StockMilli = storage.Stock(k);
                r.HasLastDay = storage.ProcessedDays > 0;
                string ins = "", outs = "";
                for (int c = 0; c < FlowCause.Count; c++)
                {
                    long f = storage.LastDayFlow(k, c);
                    if (FlowCause.IsIn(c)) { r.LastDayInMilli += f; if (f > 0) ins += (ins.Length > 0 ? ", " : "") + FlowLabel(c) + " " + Units(f); }
                    else if (FlowCause.IsOut(c)) { r.LastDayOutMilli += f; if (f > 0) outs += (outs.Length > 0 ? ", " : "") + FlowLabel(c) + " " + Units(f); }
                }
                long shortMilli = storage.LastDayFlow(k, FlowCause.Shortage);
                // U5：上一日流入 / 流出按 Core 账本原因分项（界面悬停提示用）
                r.LastDayBreakdown = (ins.Length > 0 ? "In: " + ins : "In: none") + "\n" + (outs.Length > 0 ? "Out: " + outs : "Out: none")
                    + (shortMilli > 0 ? "\nShort by " + Units(shortMilli) : "");
                _resources.Add(r);
            }
            // U6-B 4B.4：放燃料的容器里占用最高的一个（千分比）。复用上面已有的 storage 读取，不新增 Oracle 引用
            _fuelContainer = -1;
            _fuelContainerPermille = 0;
            for (int c = 0; c < storage.ContainerCount && c < _storageParams.ContainerCount; c++)
            {
                if (!_storageParams.Accepts(c, ResourceKind.Fuel)) continue;
                long cap = storage.ContainerCapacity(c);
                if (cap <= 0) continue;
                int permille = (int)(storage.ContainerUsed(c) * 1000 / cap);
                if (permille > _fuelContainerPermille) { _fuelContainerPermille = permille; _fuelContainer = c; }
            }
        }

        private Colony.Core.Storage.StorageParams _storageParams;
        private int _fuelContainer = -1, _fuelContainerPermille;
        /// <summary>放燃料的容器中占用最高的一个（编号，没有时 -1）与占用千分比。</summary>
        public int FuelContainer { get { return _fuelContainer; } }
        public int FuelContainerPermille { get { return _fuelContainerPermille; } }

        private void ReadPopulation(Simulation sim)
        {
            PopulationSummary p = new PopulationSummary();
            PopulationOracleView pop = sim.Oracle.Get<PopulationOracleView>();
            LifecycleOracleView life = sim.Oracle.Get<LifecycleOracleView>();
            HashSet<int> households = new HashSet<int>();
            _idle.Clear();
            foreach (ResidentViewModel r in _residents.Residents)
            {
                p.Total++;
                households.Add(r.HouseholdId);
                if (r.AgeBand == Colony.Core.Needs.AgeBand.Child) p.Children++;
                else if (r.AgeBand == Colony.Core.Needs.AgeBand.Elderly) p.Elders++;
                else p.Adults++;
                switch (r.Status)
                {
                    case ResidentStatus.Working: p.Working++; break;
                    case ResidentStatus.Idle: p.Idle++; _idle.Add(r); break;
                    case ResidentStatus.Student: p.Students++; break;
                    case ResidentStatus.Apprentice: p.Apprentices++; break;
                    case ResidentStatus.Teacher: p.Teachers++; break;
                    case ResidentStatus.Child: p.ChildrenAtHome++; break;
                    default: p.NoJob++; break;
                }
            }
            p.Households = households.Count;

            // 最近 N 天的出生与死亡：Core 的死亡日（全局日）与出生事件；全局日 = 第一年 × 360 + 游戏日（与 Lifecycle 相同）
            p.WindowDays = _ui.Warning.PopulationWindowDays;
            if (life != null && sim.Tick > 0)
            {
                int today = ClimateSystem.FirstGameYear * ClimateModel.DaysPerYear + (int)((sim.Tick - 1) / _session.TicksPerDay);
                int from = today - p.WindowDays;
                for (int id = 1; id <= pop.PersonCount; id++)
                {
                    if (pop.HouseholdOf(id) == 0) continue;
                    bool alive = pop.IsAlive(id);
                    int deathDay = alive ? 0 : life.DeathDay(id);
                    if (!alive && deathDay > from)
                    {
                        p.DeathsInWindow++;
                        // U5：死因来自 Core（Lifecycle 记录的第一死因），不推测
                        int cause = life.CauseCount(id) > 0 ? life.CauseAt(id, 0) : -1;
                        if (cause >= 0 && cause < p.DeathsByCause.Length) p.DeathsByCause[cause]++;
                    }
                    if (life.BirthEvent(id) != 0)
                    {
                        int birthDay = (alive ? today : deathDay) - pop.AgeDays(id);
                        if (birthDay > from) p.BirthsInWindow++;
                    }
                }
            }
            _population = p;
        }

        private void ReadJobs(Simulation sim)
        {
            _jobs.Clear();
            WorkforceOracleView wf = sim.Oracle.Get<WorkforceOracleView>();
            PopulationOracleView pop = sim.Oracle.Get<PopulationOracleView>();
            Colony.Core.Needs.NeedsOracleView needs = sim.Oracle.Get<Colony.Core.Needs.NeedsOracleView>();

            // 劳动力概况：与 Core 每日调整用的条件相同（IsFit 含年龄段、健康、体力、病情、外出；照料保留；岗位）
            LaborSummary labor = new LaborSummary();
            labor.MaxMovesPerDay = wf.MaxMovesPerDay;
            List<int> free = new List<int>();
            for (int id = 1; id <= pop.PersonCount; id++)
            {
                if (pop.HouseholdOf(id) == 0 || !pop.IsAlive(id)) continue;
                if (needs.BandOf(id) == Colony.Core.Needs.AgeBand.Worker) labor.WorkingAgeAdults++;
                bool fit = wf.IsFit(id);
                if (Job.IsValid(pop.JobOf(id)) || pop.JobOf(id) == Job.Construction) labor.Assigned++; // C2：施工者也是有岗位的人
                if (!fit) { if (needs.BandOf(id) == Colony.Core.Needs.AgeBand.Worker) labor.Unfit++; continue; }
                labor.FitAdults++;
                if (pop.JobOf(id) != Job.None) continue;
                if (wf.IsReserved(id)) { labor.ReservedForCare++; continue; }
                labor.Free++;
                free.Add(id);
            }

            for (int j = 1; j <= Job.Count; j++)
            {
                JobRow row = new JobRow();
                row.Job = j;
                row.Label = WorldView.JobLabel(j);
                row.AppliedQuota = wf.Quota(j);
                row.Quota = _management != null ? _management.Target(j) : row.AppliedQuota;
                row.Paused = _management != null ? _management.Paused(j) : wf.IsPaused(j);
                if (_management != null)
                {
                    row.TargetPending = _management.TargetPending(j);
                    row.PriorityPending = _management.PriorityPending(j);
                    row.PausePending = _management.PausePending(j);
                }
                row.EffectiveQuota = row.Paused ? 0 : row.Quota;
                row.PriorityValue = _management != null ? _management.PriorityValue(j) : wf.Priority(j);
                bool custom;
                row.Tier = ManagementController.TierOf(row.PriorityValue, out custom);
                foreach (ResidentViewModel r in _residents.Residents)
                {
                    if (r.Job != j) continue;
                    row.Assigned++;
                    if (r.Status == ResidentStatus.Working) row.Working++;
                    else if (r.Status == ResidentStatus.Idle) row.Idle++;
                }
                foreach (int id in free) if (pop.Skill(id, j - 1) >= wf.MinSkill(j)) row.FreeEligible++;
                labor.TotalTarget += row.EffectiveQuota;
                row.Shortfall = ShortfallText(row, labor);
                _jobs.Add(row);
            }
            _labor = labor;
        }

        /// <summary>目标与实际的差距说明（只用 Core 的条件；不猜测）。</summary>
        private static string ShortfallText(JobRow row, LaborSummary labor)
        {
            if (row.Paused) return row.Assigned > 0 ? "Worksite paused: workers are being released" : "Worksite paused";
            if (row.Assigned > row.EffectiveQuota) return "Above target: " + (row.Assigned - row.EffectiveQuota) + " will be released at the end of the day";
            if (row.Assigned >= row.EffectiveQuota) return "";
            int gap = row.EffectiveQuota - row.Assigned;
            if (row.FreeEligible == 0)
                return "Cannot fulfil target. Current: " + row.Assigned + ", Requested: " + row.EffectiveQuota + ". " + ManagementController.NoWorkersHelp;
            return "Short by " + gap + ": " + row.FreeEligible + " qualified worker(s) free; vacancies are filled by priority, at most " + labor.MaxMovesPerDay + " new per day";
        }

        private void ReadWorkplaces(Simulation sim)
        {
            _workplaces.Clear();
            Colony.Core.Spatial.SpatialPlayerView spatial = sim.Player.Get<Colony.Core.Spatial.SpatialPlayerView>();
            WorkshopOracleView ws = sim.Oracle.Get<WorkshopOracleView>();
            AgricultureOracleView agri = sim.Oracle.Get<AgricultureOracleView>();
            for (int j = 1; j <= Job.Count; j++)
            {
                WorkplaceRow w = new WorkplaceRow();
                w.Job = j;
                w.Label = WorldView.WorkplaceLabel(j);
                w.Cell = spatial.WorkplaceCell(j);
                foreach (ResidentViewModel r in _residents.Residents)
                {
                    if (r.Job == j) w.Assigned++;
                    if (r.Job == j && r.Status == ResidentStatus.Working) w.WorkedYesterday++;
                    if (r.Status == ResidentStatus.Teacher && r.LessonSkill == j) w.TeachingHere++;
                }
                for (int c = 0; c < Craft.Count; c++) if (_workshop.Job[c] == j) w.Recipes.Add(RecipeLabel(c));
                if (j == Job.Farming && agri != null)
                {
                    int growing = 0, ripe = 0;
                    for (int f = 0; f < agri.FieldCount; f++)
                    {
                        if (agri.FieldStage(f) == AgricultureModel.Growing) growing++;
                        else if (agri.FieldStage(f) == AgricultureModel.Ripe) ripe++;
                    }
                    w.Orders.Add("Fields: " + agri.FieldCount + " (growing " + growing + ", ripe " + ripe + ")");
                }
                StorageOracleView storage = sim.Oracle.Get<StorageOracleView>();
                if (ws != null)
                {
                    for (int i = 0; i < ws.QueueLength; i++)
                    {
                        int recipe = ws.OrderRecipe(i);
                        if (!Craft.IsValid(recipe) || _workshop.Job[recipe] != j) continue;
                        w.Orders.Add(RecipeLabel(recipe) + ": " + ws.OrderBatches(i) + " batch(es), " + OrderStatusLabel(ws.OrderStatus(i)));
                        if (ws.OrderStatus(i) != WorkshopModel.StatusWaitingInputs) continue;
                        // 缺哪种原料：配方原料量 > 现有库存（Core 的同一判断）
                        int[] kinds = { _workshop.In1Kind[recipe], _workshop.In2Kind[recipe] };
                        int[] qty = { _workshop.In1Qty[recipe], _workshop.In2Qty[recipe] };
                        for (int x = 0; x < 2; x++)
                        {
                            if (kinds[x] == WorkshopParams.NoKind || storage.Stock(kinds[x]) >= qty[x]) continue;
                            string name = StorageParamFile.ResourceName(kinds[x]);
                            if (!w.MissingInputs.Contains(name)) w.MissingInputs.Add(name);
                        }
                    }
                }
                WorkforceOracleView wf = sim.Oracle.Get<WorkforceOracleView>();
                w.Paused = _management != null ? _management.Paused(j) : wf.IsPaused(j);
                if (w.Paused) w.Status = "Paused";
                else if (w.Active) w.Status = "Active";
                else if (w.MissingInputs.Count > 0) w.Status = "Waiting for inputs (" + string.Join(", ", w.MissingInputs.ToArray()) + ")";
                else if (w.Assigned == 0) w.Status = "Not working (no workers)";
                else if (w.Recipes.Count > 0 && !HasOrders(ws, j)) w.Status = "Not working (no orders)";   // U5：工坊有配方但队列里没有这个岗位的订单
                else w.Status = "Not working (no real work yesterday)";
                _workplaces.Add(w);
            }
        }

        private bool HasOrders(WorkshopOracleView ws, int job)
        {
            if (ws == null) return false;
            for (int i = 0; i < ws.QueueLength; i++) if (Craft.IsValid(ws.OrderRecipe(i)) && _workshop.Job[ws.OrderRecipe(i)] == job) return true;
            return false;
        }

        /// <summary>U5：Core 死因的显示名（表现层翻译表）。</summary>
        public static string CauseLabel(int cause)
        {
            switch (cause)
            {
                case Colony.Core.Lifecycle.Cause.Age: return "old age";
                case Colony.Core.Lifecycle.Cause.Disease: return "disease";
                case Colony.Core.Lifecycle.Cause.Malnutrition: return "malnutrition";
                // U5.1：Core 的 Cause.Cold = 呼吸道疾病死亡（风险随有效寒冷上升，取暖充足时也会发生）。
                // 显示 "cold" 会让玩家以为是缺燃料；Core 的取暖满足度是全聚落、只保存最近一天，无法证实死者当时取暖不足，所以不附加这句话。
                case Colony.Core.Lifecycle.Cause.Cold: return "respiratory illness";
                case Colony.Core.Lifecycle.Cause.Injury: return "injury";
                case Colony.Core.Lifecycle.Cause.Flood: return "flood";
                default: return "cause " + cause;
            }
        }

        /// <summary>U5：Core 资源流出原因的显示名。</summary>
        public static string FlowLabel(int cause)
        {
            switch (cause)
            {
                case FlowCause.OutEat: return "eaten";
                case FlowCause.OutSow: return "sown";
                case FlowCause.OutInput: return "used in workshops";
                case FlowCause.OutHeat: return "burned for heat";
                case FlowCause.OutSpoil: return "spoiled";
                case FlowCause.InHarvest: return "harvested";
                case FlowCause.InGather: return "gathered";
                case FlowCause.InProcess: return "made";
                default: return "other";
            }
        }

        /// <summary>配方说明：原料 → 产物，资源名来自 Core。</summary>
        public string RecipeLabel(int recipe)
        {
            string inputs = "";
            if (_workshop.In1Kind[recipe] != WorkshopParams.NoKind) inputs = StorageParamFile.ResourceName(_workshop.In1Kind[recipe]);
            if (_workshop.In2Kind[recipe] != WorkshopParams.NoKind) inputs += (inputs.Length > 0 ? " + " : "") + StorageParamFile.ResourceName(_workshop.In2Kind[recipe]);
            string output = StorageParamFile.ResourceName(_workshop.OutKind[recipe]);
            return inputs.Length == 0 ? "gather " + output : inputs + " → " + output;
        }

        public static string OrderStatusLabel(int status)
        {
            switch (status)
            {
                case WorkshopModel.StatusIdle: return "not started";
                case WorkshopModel.StatusWorking: return "in progress";
                case WorkshopModel.StatusWaitingInputs: return "waiting for inputs";
                case WorkshopModel.StatusWaitingWorkers: return "waiting for workers";
                case WorkshopModel.StatusWaitingSpace: return "waiting for storage space";
                case WorkshopModel.StatusPaused: return "paused";
                default: return "status " + status;
            }
        }

        // ---------- 警告 ----------

        private void BuildWarnings()
        {
            _warnings.Clear();
            UiWarningParams w = _ui.Warning;
            ResourceCheck(ResourceKind.Food, "food", "Food", w.FoodLowDays);
            ResourceCheck(ResourceKind.Fuel, "fuel", "Fuel", w.FuelLowDays);
            WinterFuelCheck(w.WinterFuelPerPerson);
            StorageFullCheck(w.StorageFullPermille);
            // U5：关键生产停止的即时警告（库存类警告是滞后的：要到库存不够 N 天才出现）。只看 Core 的岗位人数与暂停状态。
            if (w.UnstaffedCritical != 0)
            {
                StaffingCheck(Job.Farming, "farming_stopped", "Farming has stopped", "No sowing or harvest until farmers return.", ResourceKind.Food);
                StaffingCheck(Job.Forestry, "fuel_work_stopped", "Wood and fuel work has stopped", "No timber or fuel is being made.", ResourceKind.Fuel);
            }
            PopulationSummary p = _population;
            if (p.DeathsInWindow > p.BirthsInWindow)
                Add(WarningLevel.Warning, "population_declining", "Population is declining",
                    "Last " + p.WindowDays + " days: " + p.DeathsInWindow + " death(s) (" + p.DeathCauseText() + "), " + p.BirthsInWindow + " birth(s)\nPopulation: " + p.Total);
            int assigned = p.Working + p.Idle;
            if (p.Idle > 0 && assigned > 0 && (long)p.Idle * 1000 >= (long)w.IdleInfoPermille * assigned)
                Add(WarningLevel.Info, "idle_many", p.Idle + " residents idle",
                    p.Idle + " of " + assigned + " residents with a job did no real work yesterday");
            _warnings.Sort(delegate (SettlementWarning a, SettlementWarning b) { return ((int)b.Level).CompareTo((int)a.Level); });
        }

        private void StaffingCheck(int job, string code, string title, string consequence, int stockKind)
        {
            JobRow row = JobRowOf(job);
            if (row == null || row.Assigned > 0) return;
            if (_resources.Count == 0 || !_resources[0].HasLastDay) return; // 开局第一次每日分配之前，所有人都还没有岗位
            string stock = stockKind < _resources.Count ? "\n" + _resources[stockKind].Name + " stock: " + _resources[stockKind].Amount : "";
            if (row.Paused)
                Add(WarningLevel.Warning, code, title, "The " + WorldView.WorkplaceLabel(job) + " is paused. " + consequence + stock);
            else if (row.EffectiveQuota > 0)
                Add(WarningLevel.Warning, code, title, "No " + row.Label + " workers (target " + row.EffectiveQuota + "). " + consequence + (row.FreeEligible == 0 ? " Reduce another job's target to free workers." : "") + stock);
        }

        private void ResourceCheck(int kind, string code, string title, int lowDays)
        {
            if (kind >= _resources.Count) return;
            ResourceRow r = _resources[kind];
            if (!r.HasLastDay) return;
            StorageOracleView storage = _session.Simulation.Oracle.Get<StorageOracleView>();
            long shortMilli = storage.LastDayFlow(kind, FlowCause.Shortage);
            if (shortMilli > 0 || (r.StockMilli == 0 && r.LastDayOutMilli > 0))
            {
                Add(WarningLevel.Critical, code + "_none", "No " + r.Name + " left",
                    (shortMilli > 0 ? "Short by " + Units(shortMilli) + " yesterday\n" : "") + "Current stock: " + r.Amount + (kind == ResourceKind.Fuel ? FuelFacts(r) : ""));
                return;
            }
            if (lowDays > 0 && r.LastDayOutMilli > 0 && r.StockMilli < r.LastDayOutMilli * lowDays)
                Add(WarningLevel.Warning, code + "_low", title + " is running low",
                    kind == ResourceKind.Fuel
                        ? "Current stock: " + r.Amount + "\nYesterday: used " + Units(r.LastDayOutMilli) + ", made " + Units(r.LastDayInMilli) + FuelFacts(r)
                        : "Current stock: " + r.Amount + "\nUsed yesterday: " + Units(r.LastDayOutMilli) + " (about " + (r.StockMilli / r.LastDayOutMilli) + " days)");
        }

        /// <summary>
        /// U5.1：燃料警告里只写 Core 能证实的事：已排订单还会产出多少（批数 × 每批产量）、按昨天的净变化还能撑几天（库存 ÷ 昨日净减少；
        /// 这是按昨天速度的推算，不含天气变化）、玩家能做什么。
        /// </summary>
        private string FuelFacts(ResourceRow r)
        {
            string s = "";
            if (_management != null && _management.QueuedFuelBatches > 0)
                s += "\nQueued fuel orders: +" + Units(_management.QueuedFuelMilli) + " (" + _management.QueuedFuelBatches + " batches)";
            s += TimberBlockedText();
            long net = r.LastDayNetMilli;
            if (net < 0 && r.StockMilli > 0)
                s += "\nAt yesterday's net change (" + Units(net) + "/day) the stock runs out in about " + (r.StockMilli / -net) + " days.";
            return s + "\n" + FuelOrderHint;
        }

        /// <summary>
        /// U5.1 冬前提示：秋天里，燃料库存加上已排的燃料单低于"人数 × winter_fuel_per_person"时出现。
        /// 原因：自动补货只把燃料补到库存目标，冬天的取暖需求随人数增长，人多时需要在冬天前额外下单备货。
        /// 已经有燃料不足 / 用完的警告时不重复。
        /// </summary>
        // U6-B 4B.2：冬前提示每个秋季最多出现一次（一旦消失或被玩家关闭，这个秋季不再出现）。Runtime 状态，不存档：读档后按当时情况重新判断
        private int _winterShownYear = -1, _winterEndedYear = -1;

        /// <summary>玩家关闭某条可关闭的警告（目前只有 fuel_winter）。返回是否关闭了。</summary>
        public bool Dismiss(string code)
        {
            if (code != "fuel_winter") return false;
            _winterEndedYear = _session.Simulation.Time.Year;
            _refreshedTick = -1;
            Refresh();
            return true;
        }

        public static bool IsDismissible(string code) { return code == "fuel_winter"; }

        private void WinterFuelCheck(int perPerson)
        {
            int year = _session.Simulation.Time.Year;
            if (perPerson <= 0 || _session.Simulation.Time.Season != Season.Autumn) return;
            if (_winterEndedYear == year) return;
            bool shownNow = false;
            foreach (SettlementWarning x in _warnings) if (x.Code == "fuel_none" || x.Code == "fuel_low") shownNow = true;
            long need = (long)_population.Total * perPerson * 1000;
            long have = ResourceKind.Fuel < _resources.Count ? _resources[ResourceKind.Fuel].StockMilli + (_management != null ? _management.QueuedFuelMilli : 0) : 0;
            // 条件：预计冬季需求（人数 × winter_fuel_per_person）大于库存 + 已下单未到的量
            bool condition = !shownNow && ResourceKind.Fuel < _resources.Count && _population.Total > 0 && need > have;
            if (!condition)
            {
                if (_winterShownYear == year) _winterEndedYear = year;   // 出现过、现在消失：这个秋季不再出现
                return;
            }
            _winterShownYear = year;
            ResourceRow r = _resources[ResourceKind.Fuel];
            // 冬季的真实取暖需求取决于每天的气温（带随机的年份冷暖与日间波动），Core 无法事先证实，所以这里只给"建议储备"（界面经验值），不说成预测
            Add(WarningLevel.Warning, "fuel_winter", "Prepare fuel for winter",
                "Fuel stock " + Units(r.StockMilli) + (_management != null && _management.QueuedFuelBatches > 0 ? " + queued orders " + Units(_management.QueuedFuelMilli) : "") + " = " + Units(have)
                + "\nSuggested winter reserve for " + _population.Total + " people: " + Units(need) + " (rule of thumb, " + perPerson + " per person; not a forecast: winter heating depends on the weather). Short of it by " + Units(need - have) + "."
                + (_management != null ? "\nAuto-restock only refills fuel to " + Units(_management.FuelStockTargetMilli) + "." : "")
                + (r.HasLastDay && r.LastDayNetMilli < 0 && r.StockMilli > 0 ? "\nAt yesterday's net change (" + Units(r.LastDayNetMilli) + "/day) the stock runs out in about " + (r.StockMilli / -r.LastDayNetMilli) + " days." : "")
                + TimberBlockedText()
                + "\n" + FuelOrderHint);
        }

        /// <summary>Core 订单状态：烧柴单在等原料 = 木材不够，再下燃料单没用，要先补木材（伐木人手）。</summary>
        private string TimberBlockedText()
        {
            WorkshopOracleView shop = _session.Simulation.Oracle.Get<WorkshopOracleView>();
            for (int i = 0; i < shop.QueueLength; i++)
                if (shop.OrderRecipe(i) == Craft.BurnFuel && shop.OrderStatus(i) == WorkshopModel.StatusWaitingInputs)
                    return "\n" + TimberBlockedHint + " (timber stock " + Units(_session.Simulation.Oracle.Get<StorageOracleView>().Stock(ResourceKind.Timber)) + ").";
            return "";
        }

        public const string TimberBlockedHint = "Fuel orders are waiting for timber. More fuel orders will not help until timber comes in: raise the Forestry target or priority";

        /// <summary>U6-B 4B.4：放燃料的容器快满时提示（阈值 ui.json 的 storage_full_permille，Provisional）。</summary>
        private void StorageFullCheck(int thresholdPermille)
        {
            if (thresholdPermille <= 0 || _fuelContainer < 0 || _fuelContainerPermille < thresholdPermille) return;
            Add(WarningLevel.Warning, "storage_fuel_full", "Storage " + _fuelContainer + " is almost full",
                "Storage container " + _fuelContainer + " is " + (_fuelContainerPermille / 10) + "% full. Fuel may not fit; fuel orders wait for space when it is full.");
        }

        /// <summary>U5.1：燃料警告写明玩家能做什么（自动补货只补到库存目标，冬天可能不够）。</summary>
        public const string FuelOrderHint = "Order more fuel: select the Logging camp (or Work › Logging camp) and press Order fuel. Needs timber and forestry workers.";

        private void Add(WarningLevel level, string code, string title, string detail)
        {
            SettlementWarning x = new SettlementWarning();
            x.Level = level;
            x.Code = code;
            x.Title = title;
            x.Detail = detail;
            _warnings.Add(x);
        }

        /// <summary>千分单位 → 显示文字（一位小数，整数运算，无浮点）。</summary>
        public static string Units(long milli)
        {
            bool neg = milli < 0;
            long a = neg ? -milli : milli;
            long tenths = (a + 50) / 100;
            string s = (tenths / 10).ToString() + (tenths % 10 != 0 ? "." + (tenths % 10).ToString() : "");
            return neg ? "-" + s : s;
        }

        /// <summary>上一日净变化（"+4/day"、"-21.6/day"）；Core 还没结算过一天时返回空串。</summary>
        public static string RateLabel(ResourceRow r)
        {
            if (!r.HasLastDay) return "";
            long net = r.LastDayNetMilli;
            if (net == 0) return "±0/day";
            return (net > 0 ? "+" : "") + Units(net) + "/day";
        }

        // ---------- 选中对象说明（只显示 Core 真实数据）----------

        public string DescribeObject(WorldObject o, WorldView world)
        {
            Simulation sim = _session.Simulation;
            string pos = "\nPosition: " + world.CellX(o.Cell) + "," + world.CellY(o.Cell);
            switch (o.Kind)
            {
                case WorldObjectKind.House: return DescribeHouse(o.Id) + pos;
                case WorldObjectKind.Storage: return DescribeStorage(o.Id, o.Resources) + pos;
                case WorldObjectKind.Workplace: return DescribeWorkplace(o.Id) + pos;
                case WorldObjectKind.Field: return DescribeField(o.Id, world) + pos;
            }
            return world.DescribeObject(o);
        }

        /// <summary>
        /// U5：选中居民的说明 = U2 说明 +（有岗位时）他所在工作点的 Core 状态。
        /// Core 不记录"这个人为什么没干活"，所以这里只给工作点的真实状态（缺原料、没订单、没人、暂停），不替个人编造原因。
        /// </summary>
        public string DescribeResident(ResidentViewModel r, WorldView world)
        {
            string text = _residents.Describe(r, world);
            // K3（DD-013）：家庭关系（伴侣、生父母、子女数），来自 Core 的玩家视图
            Colony.Core.Population.KinshipPlayerView kin = _session.Simulation.Player.Get<Colony.Core.Population.KinshipPlayerView>();
            if (kin != null)
            {
                int partner = kin.ActivePartner(r.ResidentId);
                int[] parents = kin.BiologicalParents(r.ResidentId);
                List<string> names = new List<string>();
                foreach (int p in parents) names.Add(DisplayNames.Label(_session.Seed, p));
                text += "\nFamily: partner " + (partner == 0 ? "none" : DisplayNames.Label(_session.Seed, partner))
                    + " · parents " + (names.Count == 0 ? "unknown" : string.Join(", ", names.ToArray()))
                    + " · children " + kin.ChildrenCount(r.ResidentId);
            }
            if (!Job.IsValid(r.Job)) return text;
            WorkplaceRow w = Workplace(r.Job);
            if (w != null) text += "\nWorksite: " + w.Label + " — " + w.Status;
            return text;
        }

        public string DescribeHouse(int household)
        {
            int c = 0, a = 0, e = 0;
            List<string> members = new List<string>();
            foreach (ResidentViewModel r in _residents.Residents)
            {
                if (r.HouseholdId != household) continue;
                if (r.AgeBand == Colony.Core.Needs.AgeBand.Child) c++;
                else if (r.AgeBand == Colony.Core.Needs.AgeBand.Elderly) e++;
                else a++;
                members.Add(DisplayNames.Label(_session.Seed, r.ResidentId) + " " + (Job.IsValid(r.Job) ? WorldView.JobLabel(r.Job) : ResidentView.BandLabel(r.AgeBand)) + ", " + ShortStatus(r.Status));
            }
            string text = "House\nHousehold " + household + "\nResidents: " + (c + a + e) + "  (adults " + a + ", children " + c + ", elders " + e + ")";
            foreach (string m in members) text += "\n  " + m;
            // C2.2A（DD-009）：住宅容量与是否超员（Core 的住宅视图，从建造、住所、家户推导）
            Colony.Core.Construction.HousingPlayerView housing = _session.Simulation.Player.Get<Colony.Core.Construction.HousingPlayerView>();
            if (housing != null)
            {
                housing.Refresh();
                int house = housing.HomeOf(household);
                if (house >= 0) text += "\n" + ConstructionView.HouseLine(housing, house);
            }
            return text;
        }

        public string DescribeStorage(int container, string[] accepts)
        {
            StorageOracleView storage = _session.Simulation.Oracle.Get<StorageOracleView>();
            string text = "Storage (container " + container + ")\nCapacity: " + storage.ContainerCapacity(container) / 1000
                + "\nUsed: " + storage.ContainerUsed(container) / 1000 + "\nStored:";
            bool any = false;
            for (int k = 0; k < _resources.Count; k++)
            {
                long s = storage.ContainerStock(container, k);
                if (s <= 0) continue;
                text += "\n  " + _resources[k].Name + "  " + s / 1000;
                any = true;
            }
            if (!any) text += " nothing";
            if (accepts != null && accepts.Length > 0) text += "\nAccepts: " + string.Join(", ", accepts);
            return text;
        }

        public string DescribeWorkplace(int job)
        {
            WorkplaceRow w = Workplace(job);
            if (w == null) return "Workplace";
            JobRow jr = JobRowOf(job);
            string text = w.Label + "\nJob: " + WorldView.JobLabel(job) + "\nWorkers assigned: " + w.Assigned + (w.Paused ? " (released while paused)" : "")
                + "\nWorked yesterday: " + w.WorkedYesterday + "\nActive: " + (w.Active ? "Yes" : w.Paused ? "No (worksite paused)" : "No (no real work yesterday)")
                + "\nStatus: " + w.Status;
            if (jr != null)
            {
                // 玩家目标、实际人数、暂停状态分开写：暂停不改目标
                text += "\nTarget: " + jr.AppliedQuota + (jr.TargetPending ? " → " + jr.Quota + " (pending, next game day)" : "")
                    + (w.Paused ? "  (kept while paused; effective quota 0)" : "");
                text += "\nPriority: " + jr.Tier + (jr.PriorityPending ? " (pending)" : "");
                if (jr.PausePending) text += "\n" + (w.Paused ? "Pause" : "Resume") + " pending — effective next game day";
                if (!w.Paused && jr.Shortfall.Length > 0) text += "\n" + jr.Shortfall;
            }
            if (w.TeachingHere > 0) text += "\nTeaching here: " + w.TeachingHere;
            if (job == Job.Farming) text += "\nProduction: " + StorageParamFile.ResourceName(ResourceKind.Food) + " (fields)";
            if (w.Recipes.Count > 0) text += "\nRecipes: " + string.Join("; ", w.Recipes.ToArray());
            if (w.Orders.Count > 0) { text += "\nOrders:"; foreach (string o in w.Orders) text += "\n  " + o; }
            else if (w.Recipes.Count > 0) text += "\nOrders: none queued";
            return text;
        }

        public string DescribeField(int field, WorldView world)
        {
            AgricultureOracleView agri = _session.Simulation.Oracle.Get<AgricultureOracleView>();
            int crop = agri.FieldCrop(field);
            string text = "Farm field " + (field + 1) + "\nOwner: settlement\nField state: " + WorldView.FieldStageLabel(agri.FieldStage(field))
                + "\nCrop: " + (crop == AgricultureModel.NoCrop ? "none" : "crop" + crop + " (content id)");
            long last = agri.FieldLastYield(field);
            if (last > 0) text += "\nLast harvest: " + last / 1000 + " " + StorageParamFile.ResourceName(ResourceKind.Food);
            text += "\nTerrain: " + WorldView.TerrainLabel(world.TerrainClassAt(agri.FieldCell(field)));
            return text;
        }

        public static string ShortStatus(ResidentStatus s)
        {
            return s == ResidentStatus.Idle ? "Idle" : s == ResidentStatus.NoJob ? "no job" : ResidentView.StatusLabel(s);
        }
    }
}
