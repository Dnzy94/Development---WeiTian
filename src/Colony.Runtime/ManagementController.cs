using System;
using System.Collections.Generic;
using System.IO;
using Colony.Core.Education;
using Colony.Core.External;
using Colony.Core.Kernel;
using Colony.Core.Lifecycle;
using Colony.Core.Observable;
using Colony.Core.Population;
using Colony.Core.Workforce;
using Colony.IO;

namespace Colony.Runtime
{
    /// <summary>行业优先级的四档（玩家政策）。数字越小越先补缺。</summary>
    public enum PriorityTier
    {
        Critical = 0,
        High = 1,
        Normal = 2,
        Low = 3
    }

    /// <summary>一次玩家操作的结果：接受与否、给玩家看的说明（拒绝时写明原因）。</summary>
    public sealed class CommandResult
    {
        public bool Accepted;
        /// <summary>true = 真的向 Core 提交了命令（"没有变化"时为 false）。</summary>
        public bool Submitted;
        public string Message = "";

        internal static CommandResult Reject(string why) { CommandResult r = new CommandResult(); r.Message = "Invalid command: " + why; return r; }
        internal static CommandResult Ok(string msg, bool submitted) { CommandResult r = new CommandResult(); r.Accepted = true; r.Submitted = submitted; r.Message = msg; return r; }
    }

    public enum CommandState
    {
        /// <summary>已进入 Core 待处理队列，下一次 Step 开头执行。</summary>
        Pending = 0,
        /// <summary>Core 已执行，Core 里的值等于提交的值。</summary>
        Applied = 1,
        /// <summary>Core 执行后值不等于提交的值（Core 拒绝了它）。</summary>
        Rejected = 2,
        /// <summary>同一 tick 里玩家又提交了同一设置的新值，这条被后一条覆盖（FIFO，最后一条生效）。</summary>
        Superseded = 3
    }

    /// <summary>一条玩家管理命令的生命周期记录（只为玩家反馈与测试；命令本身在 Core 队列与命令日志里）。</summary>
    public sealed class CommandRecord
    {
        public int Sequence;
        public string Kind = "";
        public int Job;
        public int Value;
        public long SubmittedTick;
        public long ResolvedTick = -1;
        public CommandState State;
        public string Message = "";
        /// <summary>随档位编码一起提交的附带命令（其他岗位改为 Normal、教育优先级平移）：不单独提示玩家。</summary>
        public bool Silent;
        internal int RejectedBefore;
        /// <summary>U6-B：提交前的 Player 层数值（来访群已搁置次数），用于判断是否生效。</summary>
        internal int Before;
        internal object Sim;
        internal ICommand Command;
        internal int QueuedAt;
    }

    /// <summary>
    /// U4 玩家管理的最小命令接口（不是通用命令框架）：
    /// 玩家输入 → 这里校验（非法即拒绝并说明原因；与当前设置相同则不提交）→ 现有 Core 命令（31 配额、32 优先级、34 教育政策、52 工作点暂停）
    /// 进入 Core 自己的待处理队列 → 下一次 Step 开头由 Core 执行。劳动力 / 工坊 / 农业只在每天第一个 tick 读取这些设置，所以**在下一个模拟日开始时生效**；
    /// 岗位调整在当天结算末尾发生，换岗后的人第二天开始干活（Core 原有的一天滞后）。
    /// "待执行"状态直接读 Core 的待处理队列（会进存档），不另存副本：读档后保存的待执行命令仍显示为 Pending。
    /// 暂停游戏时命令留在队列里，不推进模拟。同一天多个命令按提交顺序执行（Core 的 FIFO），所以确定。
    /// 居民仍由 Core 自主分配：玩家只改目标人数、优先级、工作点开关；资格、年龄、健康、照料、技能门槛、每日换岗上限都不绕过；优先级只决定空缺的补人次序，不从其他行业抢人。
    ///
    /// 四档优先级映射到 Core 的数值优先级（1–100，小的先补缺）：Critical = 10 + d、High = 20 + d、Normal = 30 + d、Low = 40 + d，
    /// d = 该岗位在 content/workforce.json 里的默认优先级（1–6），所以同一档内仍按默认顺序、再按岗位编号。
    /// 默认数值（1–9）显示为 Normal：玩家第一次设置任何一档时，仍在默认数值的岗位一并改写为 Normal（30 + d），
    /// 同时教育政策的优先级同步 +30（它与岗位优先级在同一刻度比较："岗位优先级 &lt; 教育优先级的在岗者不被抽去授课"）——相对次序不变，分配与授课结果不变。
    /// </summary>
    public sealed class ManagementController
    {
        public const int TierStep = 10;
        /// <summary>Core 待处理队列里最多积累的管理命令数（暂停中狂点也不会把队列塞满）。</summary>
        public const int MaxPendingPerTick = 64;
        public const int MaxRecords = 32;

        public const string PriorityHelp = "Priority affects the order in which vacancies are filled. It does not automatically take workers from other active jobs.";
        public const string NoWorkersHelp = "No available qualified workers. Reduce another job's target to free workers.";

        private readonly GameSession _session;
        private readonly int[] _defaultPriority = new int[Job.Count + 1];
        private readonly int[] _minSkill = new int[Job.Count + 1];
        private readonly List<CommandRecord> _records = new List<CommandRecord>();
        private readonly List<string> _notices = new List<string>();
        private int _sequence;
        private string _last = "";
        private int _version;

        public ManagementController(GameSession session)
        {
            if (session == null) throw new ArgumentNullException("session");
            _session = session;
            WorkforceParams p = WorkforceParamFile.Read(Path.Combine(session.ContentDirectory, "workforce.json"));
            for (int j = 1; j <= Job.Count; j++) { _defaultPriority[j] = p.DefaultPriority[j - 1]; _minSkill[j] = p.MinSkill[j - 1]; }
            _workshop = WorkshopParamFile.Read(Path.Combine(session.ContentDirectory, "workshop.json"));
        }

        public string LastMessage { get { return _last; } }
        /// <summary>每提交一个命令、每有命令被 Core 执行，都会加一（视图据此刷新）。</summary>
        public int Version { get { Poll(); return _version; } }
        public IList<CommandRecord> Records { get { Poll(); return _records.AsReadOnly(); } }

        private Simulation Sim { get { return _session.Simulation; } }
        private WorkforceOracleView Work { get { return Sim.Oracle.Get<WorkforceOracleView>(); } }

        // ---------- Core 待处理队列（唯一的"待执行"来源）----------

        /// <summary>Core 待处理队列里的管理命令数。</summary>
        public int PendingCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < Sim.PendingCommandCount; i++) if (IsManagement(Sim.PendingCommandAt(i))) n++;
                return n;
            }
        }

        private static bool IsManagement(ICommand c)
        {
            return c is SetQuotaCommand || c is SetPriorityCommand || c is SetWorksitePausedCommand || c is SetEducationPolicyCommand
                || c is Colony.Core.Workshop.WorkshopOrderCommand
                || c is Colony.Core.External.DecideVisitorCommand || c is Colony.Core.Lifecycle.InspectCauseCommand;
        }

        /// <summary>队列里该岗位最后一条同类命令的值（FIFO，最后一条生效）；没有返回 false。</summary>
        private bool PendingValue(int kind, int job, out int value)
        {
            value = 0;
            bool found = false;
            for (int i = 0; i < Sim.PendingCommandCount; i++)
            {
                ICommand c = Sim.PendingCommandAt(i);
                SetQuotaCommand q = c as SetQuotaCommand;
                if (kind == KindQuota && q != null && q.JobId == job) { value = q.Quota; found = true; }
                SetPriorityCommand p = c as SetPriorityCommand;
                if (kind == KindPriority && p != null && p.JobId == job) { value = p.Priority; found = true; }
                SetWorksitePausedCommand w = c as SetWorksitePausedCommand;
                if (kind == KindPause && w != null && w.JobId == job) { value = w.Paused; found = true; }
                SetEducationPolicyCommand e = c as SetEducationPolicyCommand;
                if (kind == KindEducation && e != null) { value = e.Priority; found = true; }
            }
            return found;
        }

        private const int KindQuota = 1, KindPriority = 2, KindPause = 3, KindEducation = 4;

        public bool TargetPending(int job) { int v; return PendingValue(KindQuota, job, out v); }
        public bool PriorityPending(int job) { int v; return PendingValue(KindPriority, job, out v); }
        public bool PausePending(int job) { int v; return PendingValue(KindPause, job, out v); }
        public bool HasPending(int job) { return TargetPending(job) || PriorityPending(job) || PausePending(job); }

        // ---------- 读取 ----------

        /// <summary>Core 当前已生效的目标人数（配额）。</summary>
        public int AppliedTarget(int job) { CheckJob(job); return Work.Quota(job); }
        /// <summary>玩家要的目标人数：有待执行的就是待执行值，否则 = 已生效值。界面要同时显示两者，不把待执行冒充成已生效。</summary>
        public int Target(int job) { CheckJob(job); int v; return PendingValue(KindQuota, job, out v) ? v : Work.Quota(job); }
        public int AppliedPriorityValue(int job) { CheckJob(job); return Work.Priority(job); }
        public int PriorityValue(int job) { CheckJob(job); int v; return PendingValue(KindPriority, job, out v) ? v : Work.Priority(job); }
        public bool AppliedPaused(int job) { CheckJob(job); return Work.IsPaused(job); }
        public bool Paused(int job) { CheckJob(job); int v; return PendingValue(KindPause, job, out v) ? v == 1 : Work.IsPaused(job); }
        public bool WorksiteControl { get { return Work.WorksiteControl; } }

        public PriorityTier Tier(int job) { bool custom; return TierOf(PriorityValue(job), out custom); }
        public PriorityTier AppliedTier(int job) { bool custom; return TierOf(AppliedPriorityValue(job), out custom); }

        /// <summary>数值优先级 → 档位。1–9（默认数值）= Normal；11–19 Critical；21–29 High；31–39 Normal；41–49 Low；其他数值按最近的档位显示并标记 custom。</summary>
        public static PriorityTier TierOf(int value, out bool custom)
        {
            custom = false;
            if (value >= 1 && value <= 9) return PriorityTier.Normal;
            int band = value / TierStep;
            int rest = value % TierStep;
            if (rest == 0 || band < 1 || band > 4) custom = true;
            if (band <= 1) return PriorityTier.Critical;
            if (band == 2) return PriorityTier.High;
            if (band == 3) return PriorityTier.Normal;
            return PriorityTier.Low;
        }

        public int TierValue(int job, PriorityTier tier) { CheckJob(job); return ((int)tier + 1) * TierStep + _defaultPriority[job]; }

        /// <summary>现在能被分配到这个岗位的人：在世、适合劳动、没有岗位、没被留作照料、技能达到门槛（Core 每日调整的同一组条件）。</summary>
        public int FreeEligible(int job)
        {
            CheckJob(job);
            PopulationOracleView pop = Sim.Oracle.Get<PopulationOracleView>();
            WorkforceOracleView wf = Work;
            int n = 0;
            for (int id = 1; id <= pop.PersonCount; id++)
            {
                if (pop.HouseholdOf(id) == 0 || !pop.IsAlive(id) || pop.JobOf(id) != Job.None) continue;
                if (!wf.IsFit(id) || wf.IsReserved(id)) continue;
                if (pop.Skill(id, job - 1) >= _minSkill[job]) n++;
            }
            return n;
        }

        // ---------- 生命周期与反馈 ----------

        /// <summary>取出还没给玩家看过的反馈（提交、生效、拒绝），先进先出。</summary>
        public List<string> TakeNotices()
        {
            Poll();
            List<string> n = new List<string>(_notices);
            _notices.Clear();
            return n;
        }

        /// <summary>把已离开 Core 队列的记录标为 Applied / Rejected（Core 里的值是否等于提交的值）。</summary>
        public void Poll()
        {
            for (int i = _records.Count - 1; i >= 0; i--)
                if (!ReferenceEquals(_records[i].Sim, Sim)) { _records.RemoveAt(i); _version++; } // 读档或新局：旧时间线的记录作废（存档里的待执行命令照样留在 Core 队列，并显示为 Pending）
            for (int i = 0; i < _records.Count; i++)
            {
                CommandRecord r = _records[i];
                if (r.State != CommandState.Pending) continue;
                if (StillQueued(r)) continue;
                int now;
                switch (r.Kind)
                {
                    case "Target": now = Work.Quota(r.Job); break;
                    case "Priority": now = Work.Priority(r.Job); break;
                    case "Pause": now = Work.IsPaused(r.Job) ? 1 : 0; break;
                    // U5.1：订单没有"当前值"可比；工坊的拒绝计数没增加 = Core 接受了这张单
                    case "Order": now = Shop.Rejected == r.RejectedBefore ? r.Value : -1; break;
                    // U6-B：只读 Player 层判断是否生效
                    case "Visitor": now = VisitorOutcome(r); break;
                    case "Inspect": now = LifePlayer.CauseInspected(r.Job) ? 1 : 0; break;
                    default: now = Sim.Oracle.Get<EducationOracleView>().Priority; break;
                }
                r.ResolvedTick = Sim.Tick;
                if (now == r.Value)
                {
                    r.State = CommandState.Applied;
                    r.Message = AppliedText(r);
                }
                else
                {
                    r.State = CommandState.Rejected;
                    r.Message = "Command not applied: " + r.Kind + " " + Label(r) + " is " + now + ", requested " + r.Value;
                }
                if (!r.Silent) _notices.Add(r.Message);
                _version++;
            }
        }

        private bool StillQueued(CommandRecord r)
        {
            // 记录还在 Core 队列里 ⇔ 提交时的 tick 还没被 Step 过（同一个模拟对象）；读档或 Step 之后都已离开
            return ReferenceEquals(r.Sim, Sim) && r.SubmittedTick == Sim.Tick && r.QueuedAt < Sim.PendingCommandCount && ReferenceEquals(Sim.PendingCommandAt(r.QueuedAt), r.Command);
        }

        private string Label(CommandRecord r)
        {
            if (r.Kind == "Visitor") return "visitor group " + r.Job;
            if (r.Kind == "Inspect") return "resident #" + r.Job;
            return r.Job > 0 ? WorldView.JobLabel(r.Job) : "education";
        }

        private string AppliedText(CommandRecord r)
        {
            switch (r.Kind)
            {
                case "Target":
                    string t = WorldView.JobLabel(r.Job) + " target updated: " + r.Value + ".";
                    if (Work.Filled(r.Job) < Work.EffectiveQuota(r.Job) && FreeEligible(r.Job) == 0) t += " Cannot fulfil target now. " + NoWorkersHelp;
                    return t;
                case "Priority":
                    bool custom;
                    string p = WorldView.JobLabel(r.Job) + " priority updated: " + TierOf(r.Value, out custom) + ".";
                    if (Work.Filled(r.Job) < Work.EffectiveQuota(r.Job) && FreeEligible(r.Job) == 0) p += " No additional qualified workers are currently available.";
                    return p;
                case "Order":
                    return "Fuel order added: " + r.Value + " batches (about " + (long)r.Value * _workshop.OutQty[Colony.Core.Workshop.Craft.BurnFuel] / 1000
                        + " fuel, uses " + (long)r.Value * _workshop.In1Qty[Colony.Core.Workshop.Craft.BurnFuel] / 1000 + " timber). Queued fuel: " + QueuedFuelBatches + " batches.";
                case "Visitor":
                    return "Visitors (group " + r.Job + "): " + (r.Value == VisitAction.Reject ? "turned away." : r.Value == VisitAction.Defer ? "asked to wait." : "hosted for a few days.");
                case "Inspect":
                    return "Resident #" + r.Job + ": cause of death looked into: " + SettlementView.CauseLabel(LifePlayer.CauseAt(r.Job, 0)) + ".";
                case "Pause":
                    return WorldView.WorkplaceLabel(r.Job) + (r.Value == 1 ? ": worksite paused. Workers are released to other jobs." : ": worksite resumed." + (FreeEligible(r.Job) == 0 && Work.Filled(r.Job) < Work.EffectiveQuota(r.Job) ? " " + NoWorkersHelp : ""));
                default:
                    return "Education setting updated. " + ProtectedText(r.Value);
            }
        }

        // ---------- 操作 ----------

        private static void CheckJob(int job) { if (!Job.IsValid(job)) throw new ArgumentOutOfRangeException("job"); }

        private CommandResult Done(CommandResult r) { _last = r.Message; if (r.Submitted || !r.Accepted) _notices.Add(r.Message); return r; }

        private CommandRecord Submit(string kind, int job, int value, ICommand command, bool silent)
        {
            Poll();
            if (PendingCount >= MaxPendingPerTick) return null;
            foreach (CommandRecord old in _records)
                if (kind != "Order" && old.State == CommandState.Pending && old.Kind == kind && old.Job == job) { old.State = CommandState.Superseded; old.Message = "superseded by a later change"; }
            Sim.Enqueue(command);
            CommandRecord r = new CommandRecord();
            r.Sequence = ++_sequence;
            r.Kind = kind;
            r.Job = job;
            r.Value = value;
            r.SubmittedTick = Sim.Tick;
            r.State = CommandState.Pending;
            r.Sim = Sim;
            r.Command = command;
            r.QueuedAt = Sim.PendingCommandCount - 1;
            r.Silent = silent;
            if (kind == "Order") r.RejectedBefore = Shop.Rejected;   // 只有燃料订单需要（U6-B：其他命令的路径不读 Oracle）
            r.Message = "pending";
            _records.Add(r);
            if (_records.Count > MaxRecords && _records[0].State != CommandState.Pending) _records.RemoveAt(0);
            _version++;
            return r;
        }

        private string When { get { return _session.Speed == SimSpeed.Paused ? " — effective next game day (game is paused)." : " — effective next game day."; } }

        private bool QueueFull(int need) { return PendingCount + need > MaxPendingPerTick; }
        private const string QueueFullText = "too many changes waiting; resume the game to apply them";

        /// <summary>设置行业目标人数（Core 配额）。0–64；不保证能达到——Core 只在有合适的空闲劳力时才分配。</summary>
        public CommandResult SetTarget(int job, int target)
        {
            if (!Job.IsValid(job)) return Done(CommandResult.Reject("unknown job " + job));
            if (target < 0) return Done(CommandResult.Reject("target cannot be negative"));
            if (target > WorkforceParams.MaxQuota) return Done(CommandResult.Reject("target cannot exceed " + WorkforceParams.MaxQuota));
            if (target == Target(job)) return Done(CommandResult.Ok(WorldView.JobLabel(job) + " target is already " + target + (TargetPending(job) ? " (pending)" : ""), false));
            if (QueueFull(1)) return Done(CommandResult.Reject(QueueFullText));
            Submit("Target", job, target, new SetQuotaCommand(job, target), false);
            return Done(CommandResult.Ok(WorldView.JobLabel(job) + " target change pending: " + target + When, true));
        }

        public CommandResult ChangeTarget(int job, int delta)
        {
            if (!Job.IsValid(job)) return Done(CommandResult.Reject("unknown job " + job));
            return SetTarget(job, Target(job) + delta);
        }

        /// <summary>设置行业优先级档位。第一次从默认数值切到档位时，其他仍是默认数值的岗位一并改为 Normal，教育优先级同步平移（相对次序不变）。</summary>
        public CommandResult SetTier(int job, PriorityTier tier)
        {
            if (!Job.IsValid(job)) return Done(CommandResult.Reject("unknown job " + job));
            if (tier < PriorityTier.Critical || tier > PriorityTier.Low) return Done(CommandResult.Reject("unknown priority"));
            int value = TierValue(job, tier);
            if (PriorityValue(job) == value) return Done(CommandResult.Ok(WorldView.JobLabel(job) + " priority is already " + tier + (PriorityPending(job) ? " (pending)" : ""), false));
            if (QueueFull(Job.Count + 2)) return Done(CommandResult.Reject(QueueFullText));
            bool reencode = false;
            for (int j = 1; j <= Job.Count; j++) if (PriorityValue(j) <= 9) reencode = true;
            if (reencode)
            {
                for (int j = 1; j <= Job.Count; j++)
                {
                    if (j == job || PriorityValue(j) > 9) continue;
                    int normal = TierValue(j, PriorityTier.Normal);
                    Submit("Priority", j, normal, new SetPriorityCommand(j, normal), true); // 岗位编号升序，确定
                }
                EducationPlayerView edu = EduPlayer;
                int pendingEdu;
                bool eduPending = PendingValue(KindEducation, 0, out pendingEdu);
                int effective = eduPending ? pendingEdu : (edu == null ? 99 : edu.Priority);
                if (edu != null && effective <= 9)
                {
                    int p = effective + 3 * TierStep;   // 009：等待中的教育设置也一起平移，相对次序不变
                    Submit("Education", 0, p, new SetEducationPolicyCommand(edu.Enabled ? 1 : 0, edu.Intensity, p, edu.CapPermille), true);
                }
            }
            Submit("Priority", job, value, new SetPriorityCommand(job, value), false);
            return Done(CommandResult.Ok(WorldView.JobLabel(job) + " priority change pending: " + tier + When, true));
        }

        // ---------- U5.1 燃料订单（现有 Core 命令 33：WorkshopOrderCommand，烧柴配方）----------

        private readonly Colony.Core.Workshop.WorkshopParams _workshop;
        private Colony.Core.Workshop.WorkshopOracleView Shop { get { return Sim.Oracle.Get<Colony.Core.Workshop.WorkshopOracleView>(); } }

        /// <summary>Core 工坊队列里烧柴订单剩余的批数（已生效的）。</summary>
        public int QueuedFuelBatches
        {
            get
            {
                int n = 0;
                for (int i = 0; i < Shop.QueueLength; i++) if (Shop.OrderRecipe(i) == Colony.Core.Workshop.Craft.BurnFuel) n += Shop.OrderBatches(i);
                return n;
            }
        }

        /// <summary>已排的烧柴订单还会产出的燃料（千分单位，按每批产量估算）。</summary>
        public long QueuedFuelMilli { get { return (long)QueuedFuelBatches * _workshop.OutQty[Colony.Core.Workshop.Craft.BurnFuel]; } }

        /// <summary>自动补货的燃料库存目标（千分单位，Core 工坊参数）：库存低于它才自动排烧柴单。</summary>
        public long FuelStockTargetMilli { get { return _workshop.Target[Colony.Core.Workshop.Craft.BurnFuel]; } }

        /// <summary>界面"Order fuel"按钮一次下单的批数（每批 3 木材 → 4 燃料）。Provisional / Not User Frozen。</summary>
        public const int FuelOrderBatches = 30;

        /// <summary>有燃料订单还在等下一个游戏日生效。</summary>
        public bool FuelOrderPending { get { return PendingOrders > 0; } }

        /// <summary>还没被 Core 执行的订单数。</summary>
        private int PendingOrders
        {
            get
            {
                int n = 0;
                for (int i = 0; i < Sim.PendingCommandCount; i++) if (Sim.PendingCommandAt(i) is Colony.Core.Workshop.WorkshopOrderCommand) n++;
                return n;
            }
        }

        /// <summary>
        /// U5.1：额外下一张烧柴订单（木材 → 燃料）。这是 Core 已有的工坊订单机制（命令 33），不改燃料系统：
        /// 工坊照常需要伐木工人、木材原料与仓储空间；自动补货只把燃料补到库存目标，额外订单让玩家为冬天多备燃料。
        /// 批数 1–每单上限；工坊队列已满时拒绝。
        /// </summary>
        public CommandResult OrderFuel(int batches)
        {
            int craft = Colony.Core.Workshop.Craft.BurnFuel;
            if (batches < 1 || batches > _workshop.MaxBatchesPerOrder) return Done(CommandResult.Reject("fuel order must be 1–" + _workshop.MaxBatchesPerOrder + " batches"));
            // 一次只等一张：Core 只给出工坊的总拒绝计数，同一天多张单无法逐张判断谁被拒
            if (FuelOrderPending) return Done(CommandResult.Ok("A fuel order is already waiting for the next game day", false));
            if (Shop.QueueLength + PendingOrders >= _workshop.QueueCap) return Done(CommandResult.Reject("the workshop order queue is full (" + _workshop.QueueCap + ")"));
            if (QueueFull(1)) return Done(CommandResult.Reject(QueueFullText));
            Submit("Order", _workshop.Job[craft], batches, new Colony.Core.Workshop.WorkshopOrderCommand(craft, batches), false);
            return Done(CommandResult.Ok("Fuel order pending: " + batches + " batches" + When, true));
        }

        // ---------- 009：教育政策（命令 34）。只读 Player 层 ----------
        //
        // Core 语义（EducationModel 安排教师）：岗位优先级数值 < 教育优先级的在岗者"受保护"，不会被选为教师。
        // 所以界面上的"档位" = 受保护的岗位有几级：0 级 = 没有受保护的岗位（教育优先级 1），
        // 第 k 级 = 优先级数值最小的 k 种取值的岗位受保护（教育优先级 = 第 k 个取值 + 1）。只改优先级，不改启用、强度、名额。

        private EducationPlayerView EduPlayer { get { return Sim.Player.Get<EducationPlayerView>(); } }
        private WorkforcePlayerView WorkPlayer { get { return Sim.Player.Get<WorkforcePlayerView>(); } }

        /// <summary>岗位当前的优先级数值（含待执行的设置；只读 Player 层）。</summary>
        private int JobPriorityPlayer(int job) { int v; return PendingValue(KindPriority, job, out v) ? v : WorkPlayer.Priority(job); }

        /// <summary>教育优先级（含待执行的设置）。</summary>
        public int EducationPriority { get { int v; return PendingValue(KindEducation, 0, out v) ? v : EduPlayer.Priority; } }
        public bool EducationPending { get { int v; return PendingValue(KindEducation, 0, out v); } }

        /// <summary>按某个教育优先级，哪些岗位受保护（岗位优先级数值 &lt; 教育优先级）。</summary>
        public List<int> ProtectedJobs(int educationPriority)
        {
            List<int> jobs = new List<int>();
            for (int j = 1; j <= Job.Count; j++) if (JobPriorityPlayer(j) < educationPriority) jobs.Add(j);
            return jobs;
        }

        private List<int> PriorityLevels()
        {
            List<int> v = new List<int>();
            for (int j = 1; j <= Job.Count; j++) { int p = JobPriorityPlayer(j); if (!v.Contains(p)) v.Add(p); }
            v.Sort();
            return v;
        }

        /// <summary>受保护的级数（0 = 没有岗位受保护）与最大级数。</summary>
        public int EducationLevel { get { int n = 0; int e = EducationPriority; foreach (int p in PriorityLevels()) if (p < e) n++; return n; } }
        public int EducationMaxLevel { get { return PriorityLevels().Count; } }

        private int EducationValueForLevel(int level)
        {
            List<int> v = PriorityLevels();
            if (level <= 0) return 1;
            return Math.Min(WorkforceParams.MaxPriority, v[Math.Min(level, v.Count) - 1] + 1);
        }

        /// <summary>010：同 <see cref="ProtectedText"/>，按当前界面语言。</summary>
        public string ProtectedTextLocalized(int educationPriority)
        {
            List<int> jobs = ProtectedJobs(educationPriority);
            if (jobs.Count == 0) return UiText.T("edu.none");
            List<UiText.Loc> names = new List<UiText.Loc>();
            foreach (int j in jobs) names.Add(UiText.Job(j));
            return UiText.F("edu.protected", UiText.List(names));
        }

        public string ProtectedText(int educationPriority)
        {
            List<int> jobs = ProtectedJobs(educationPriority);
            if (jobs.Count == 0) return "No jobs are protected from teaching.";
            string s = "";
            foreach (int j in jobs) s += (s.Length > 0 ? ", " : "") + WorldView.JobLabel(j);
            return "Protected from teaching: " + s + ".";
        }

        /// <summary>改变受保护的级数（delta = -1 少保护一级，+1 多保护一级）。只改教育优先级。</summary>
        public CommandResult ChangeEducationProtection(int delta)
        {
            EducationPlayerView edu = EduPlayer;
            if (edu == null) return Done(CommandResult.Reject("education is not available"));
            int level = EducationLevel;
            int target = Math.Max(0, Math.Min(EducationMaxLevel, level + delta));
            if (target == level) return Done(CommandResult.Ok(level == 0 && delta < 0 ? "No jobs are protected already" : "All jobs are protected already", false));
            if (QueueFull(1)) return Done(CommandResult.Reject(QueueFullText));
            int value = EducationValueForLevel(target);
            Submit("Education", 0, value, new SetEducationPolicyCommand(edu.Enabled ? 1 : 0, edu.Intensity, value, edu.CapPermille), false);
            return Done(CommandResult.Ok("Education setting pending: " + ProtectedText(value) + When, true));
        }

        // ---------- U6-B：来访者决定（命令 46）与死因调查（命令 37）。只读 Player 层 ----------

        private ExternalPlayerView ExtPlayer { get { return Sim.Player.Get<ExternalPlayerView>(); } }
        private LifecyclePlayerView LifePlayer { get { return Sim.Player.Get<LifecyclePlayerView>(); } }

        private int VisitorOutcome(CommandRecord r)
        {
            ExternalPlayerView ext = ExtPlayer;
            int status = ext.GroupStatus(r.Job);
            switch (r.Value)
            {
                case VisitAction.Reject: return status == VisitStatus.Rejected ? r.Value : -1;
                case VisitAction.Defer: return ext.GroupDefers(r.Job) > r.Before ? r.Value : -1;
                case VisitAction.Host: return status == VisitStatus.Hosted ? r.Value : -1;
                default: return -1;
            }
        }

        /// <summary>这个来访群有决定正在等下一个游戏日生效。</summary>
        public bool VisitorDecisionPending(int group)
        {
            for (int i = 0; i < Sim.PendingCommandCount; i++)
            {
                DecideVisitorCommand d = Sim.PendingCommandAt(i) as DecideVisitorCommand;
                if (d != null && d.Group == group) return true;
            }
            return false;
        }

        /// <summary>
        /// 对一个来访群做决定：只开放拒绝 / 搁置 / 临时收留（PM 决定 D1：本批不开放接纳）。
        /// 界面先按 Player 层预判；能否执行最终由 Core 决定（例如收留需要的食物），不成功时如实显示 not applied。
        /// </summary>
        public CommandResult DecideVisitor(int group, int action)
        {
            if (action == VisitAction.Accept) return Done(CommandResult.Reject("accepting visitors is not available"));
            if (action != VisitAction.Reject && action != VisitAction.Defer && action != VisitAction.Host) return Done(CommandResult.Reject("unknown visitor decision"));
            ExternalPlayerView ext = ExtPlayer;
            int status = ext.GroupStatus(group);
            bool pending = status == VisitStatus.Pending;
            if (!pending && status != VisitStatus.Hosted) return Done(CommandResult.Reject("these visitors are no longer waiting"));
            if (action != VisitAction.Reject && !pending) return Done(CommandResult.Reject("visitors being hosted can only be turned away"));
            if (action == VisitAction.Host && ext.GroupHosted(group)) return Done(CommandResult.Reject("these visitors have already been hosted once"));
            if (VisitorDecisionPending(group)) return Done(CommandResult.Ok("A decision for these visitors is already waiting for the next game day", false));
            if (QueueFull(1)) return Done(CommandResult.Reject(QueueFullText));
            CommandRecord r = Submit("Visitor", group, action, new DecideVisitorCommand(group, action), false);
            if (r != null) r.Before = ext.GroupDefers(group);
            string what = action == VisitAction.Reject ? "turn away" : action == VisitAction.Defer ? "ask to wait" : "host";
            return Done(CommandResult.Ok("Visitors (group " + group + "): " + what + " pending" + When, true));
        }

        /// <summary>调查一位已故居民的死因（命令 37）。下一个游戏日起，死因出现在 Player 层。</summary>
        public CommandResult InspectCause(int personId)
        {
            ObservableFactsPlayerView f = Sim.Player.Get<ObservableFactsPlayerView>();
            if (f == null || f.Exists(personId) == 0) return Done(CommandResult.Reject("unknown resident"));
            if (f.IsAlive(personId) == 1) return Done(CommandResult.Reject("this resident is alive"));
            if (LifePlayer.CauseInspected(personId)) return Done(CommandResult.Ok("Cause already looked into", false));
            if (InspectPending(personId)) return Done(CommandResult.Ok("Already being looked into", false));
            if (QueueFull(1)) return Done(CommandResult.Reject(QueueFullText));
            Submit("Inspect", personId, 1, new InspectCauseCommand(personId), false);
            return Done(CommandResult.Ok("Resident #" + personId + ": looking into the cause of death" + When, true));
        }

        public bool InspectPending(int personId)
        {
            for (int i = 0; i < Sim.PendingCommandCount; i++)
            {
                InspectCauseCommand c = Sim.PendingCommandAt(i) as InspectCauseCommand;
                if (c != null && c.PersonId == personId) return true;
            }
            return false;
        }

        /// <summary>暂停 / 恢复一个岗位的工作点。目标人数不变；暂停期间每日调整把有效配额当作 0。</summary>
        public CommandResult SetPaused(int job, bool paused)
        {
            if (!Job.IsValid(job)) return Done(CommandResult.Reject("unknown job " + job));
            if (!WorksiteControl) return Done(CommandResult.Reject("worksite control is not available in this simulation"));
            if (Paused(job) == paused) return Done(CommandResult.Ok(WorldView.WorkplaceLabel(job) + (paused ? " is already paused" : " is already working") + (PausePending(job) ? " (pending)" : ""), false));
            if (QueueFull(1)) return Done(CommandResult.Reject(QueueFullText));
            Submit("Pause", job, paused ? 1 : 0, new SetWorksitePausedCommand(job, paused), false);
            return Done(CommandResult.Ok(WorldView.WorkplaceLabel(job) + (paused ? ": pause pending" : ": resume pending") + When, true));
        }
    }
}
