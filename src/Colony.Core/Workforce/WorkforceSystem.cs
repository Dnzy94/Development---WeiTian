using System;
using System.IO;
using Colony.Core.Agriculture;
using Colony.Core.Construction;
using Colony.Core.Health;
using Colony.Core.Kernel;
using Colony.Core.Needs;
using Colony.Core.Population;
using Colony.Core.Spatial;
using Colony.Core.Skills;
using Colony.Core.Storage;
using Colony.Core.Workshop;

namespace Colony.Core.Workforce
{
    /// <summary>命令：设置岗位配额（TypeId 31）。岗位或数量非法时被忽略并计数（Rejected）。</summary>
    public sealed class SetQuotaCommand : ICommand
    {
        public const int Id = 31;
        public int JobId;
        public int Quota;

        public SetQuotaCommand() { }

        public SetQuotaCommand(int job, int quota)
        {
            JobId = job;
            Quota = quota;
        }

        public int TypeId { get { return Id; } }

        public void Serialize(ISerializer s)
        {
            s.Serialize(ref JobId);
            s.Serialize(ref Quota);
        }
    }

    /// <summary>命令：设置岗位优先级（TypeId 32）。数字小的先补缺。岗位或数值非法时被忽略并计数（Rejected）。</summary>
    public sealed class SetPriorityCommand : ICommand
    {
        public const int Id = 32;
        public int JobId;
        public int Priority;

        public SetPriorityCommand() { }

        public SetPriorityCommand(int job, int priority)
        {
            JobId = job;
            Priority = priority;
        }

        public int TypeId { get { return Id; } }

        public void Serialize(ISerializer s)
        {
            s.Serialize(ref JobId);
            s.Serialize(ref Priority);
        }
    }

    /// <summary>
    /// 命令：暂停 / 恢复一个岗位的工作点（TypeId 52，U4）。Paused = 1 暂停、0 恢复。
    /// 只在装配时接入了工作点暂停（WorkforceSystem.EnableWorksiteControl）时有效；岗位或数值非法时被忽略并计数（Rejected）。
    /// </summary>
    public sealed class SetWorksitePausedCommand : ICommand
    {
        public const int Id = 52;
        public int JobId;
        public int Paused;

        public SetWorksitePausedCommand() { }

        public SetWorksitePausedCommand(int job, bool paused)
        {
            JobId = job;
            Paused = paused ? 1 : 0;
        }

        public int TypeId { get { return Id; } }

        public void Serialize(ISerializer s)
        {
            s.Serialize(ref JobId);
            s.Serialize(ref Paused);
        }
    }

    /// <summary>
    /// 劳动力系统：每天最后一个结算的系统（顺序：…、农业、仓储、工坊、劳动力）。
    /// - 每天第一个 tick 做完岗位调整，再把资源的「当天流水」封存为「上一天」。所以今天的调整从明天起生效（明确的一天滞后，没有 tick 顺序歧义）。
    /// - Attach 时把农业的劳动来源接到「农民共享劳动池」。
    /// - 工作分配存在人口模型里；这里存配额、优先级与计数。
    /// </summary>
    public sealed class WorkforceSystem : ISystem
    {
        private readonly WorkforceParams _params;
        private readonly PopulationSystem _population;
        private readonly NeedsSystem _needs;
        private readonly HealthSystem _health;
        private readonly AgricultureSystem _agriculture;
        private readonly StorageSystem _storage;
        private readonly WorkshopSystem _workshop;
        private readonly SpatialSystem _spatial;
        private WorkforceModel _model;

        public WorkforceSystem(WorkforceParams parameters, PopulationSystem population, NeedsSystem needs, HealthSystem health,
            AgricultureSystem agriculture, StorageSystem storage, WorkshopSystem workshop)
            : this(parameters, population, needs, health, agriculture, storage, workshop, null)
        {
        }

        /// <summary>带空间系统的构造：岗位匹配把住所到工作点的距离计入效用。spatial 为 null 时与 S5 完全一致。</summary>
        public WorkforceSystem(WorkforceParams parameters, PopulationSystem population, NeedsSystem needs, HealthSystem health,
            AgricultureSystem agriculture, StorageSystem storage, WorkshopSystem workshop, SpatialSystem spatial)
        {
            if (parameters == null) throw new ArgumentNullException("parameters");
            if (population == null) throw new ArgumentNullException("population");
            if (needs == null) throw new ArgumentNullException("needs");
            if (health == null) throw new ArgumentNullException("health");
            if (agriculture == null) throw new ArgumentNullException("agriculture");
            if (storage == null) throw new ArgumentNullException("storage");
            if (workshop == null) throw new ArgumentNullException("workshop");
            parameters.Validate();
            _params = parameters;
            _population = population;
            _needs = needs;
            _health = health;
            _agriculture = agriculture;
            _storage = storage;
            _workshop = workshop;
            _spatial = spatial;
        }

        public string Name { get { return "workforce"; } }
        public WorkforceModel Model { get { return _model; } }
        public WorkforceParams Parameters { get { return _params; } }

        /// <summary>
        /// S11.2 技能效率（ADR-0032）：装配期配置（Attach 之前）。没有配置时与 M0–S10 行为、存档逐字节相同；
        /// 配置后农事劳动按农业技能折算，曲线指纹并入本系统的存档指纹。
        /// </summary>
        public void ConfigureSkillEfficiency(SkillEfficiencyParams efficiency)
        {
            if (_model != null) throw new InvalidOperationException("技能效率必须在 Attach 之前设置");
            if (efficiency == null) throw new ArgumentNullException("efficiency");
            efficiency.Validate();
            _efficiency = efficiency;
        }

        private SkillEfficiencyParams _efficiency;

        private bool _worksiteControl;
        private ConstructionSystem _construction;

        /// <summary>
        /// C2（ADR-0048）：接入施工岗位（装配期，由 ConstructionSystem.ConnectWorkforce 调用）。接入后劳动力模型多一个岗位 Job.Construction
        /// （没有技能），目标人数与优先级进存档，存档指纹随之改变。不接入时与 C1 及以前逐字节相同。
        /// </summary>
        public void ConfigureConstruction(ConstructionSystem construction)
        {
            if (_model != null) throw new InvalidOperationException("施工岗位必须在 Attach 之前接入");
            if (construction == null) throw new ArgumentNullException("construction");
            _construction = construction;
        }

        public bool HasConstruction { get { return _construction != null; } }

        /// <summary>
        /// U4：接入工作点暂停（装配期，Attach 之前）。接入后劳动力模型多存一个暂停位图，工坊与农事劳动读取它；
        /// 存档指纹随之改变（没有暂停字段的旧存档会被明确拒绝）。不接入时与 U3 及以前逐字节相同。
        /// </summary>
        public void EnableWorksiteControl()
        {
            if (_model != null) throw new InvalidOperationException("工作点暂停必须在 Attach 之前接入");
            _worksiteControl = true;
        }

        private ulong SaveFingerprint()
        {
            ulong f = _params.Fingerprint();
            if (_efficiency == null && !_worksiteControl && _construction == null) return f;
            HashSerializer h = new HashSerializer();
            h.Serialize(ref f);
            if (_efficiency != null)
            {
                ulong e = _efficiency.Fingerprint();
                h.Serialize(ref e);
            }
            if (_worksiteControl)
            {
                int tag = 0x55344D47; // "U4MG"：存档带工作点暂停字段
                h.Serialize(ref tag);
            }
            if (_construction != null)
            {
                int tag = 0x43324342; // "C2CB"：存档带施工岗位字段
                h.Serialize(ref tag);
                ulong c = _construction.Parameters.Fingerprint();
                h.Serialize(ref c);
            }
            return h.Hash;
        }

        public static void RegisterCommands(CommandRegistry registry)
        {
            if (registry == null) throw new ArgumentNullException("registry");
            registry.Register(SetQuotaCommand.Id, delegate { return new SetQuotaCommand(); });
            registry.Register(SetPriorityCommand.Id, delegate { return new SetPriorityCommand(); });
            registry.Register(SetWorksitePausedCommand.Id, delegate { return new SetWorksitePausedCommand(); });
        }

        public void Attach(SimContext context)
        {
            if (_population.Model == null || _needs.Model == null || _health.Model == null || _agriculture.Model == null
                || _storage.Resources == null || _workshop.Model == null)
                throw new InvalidOperationException("劳动力系统必须排在人口、需求、健康、农业、仓储、工坊系统之后");
            if (_spatial != null && _spatial.Model == null) throw new InvalidOperationException("劳动力系统必须排在空间系统之后");
            _model = _spatial == null
                ? new WorkforceModel(_params, _population.Model, _needs.Model, _health.Model)
                : new WorkforceModel(_params, _population.Model, _needs.Model, _health.Model, _spatial.Model, _spatial.Parameters.DistanceWeight);
            if (_efficiency != null) _model.SetSkillEfficiency(_efficiency);
            if (_worksiteControl)
            {
                _model.EnableWorksiteControl();
                _workshop.Model.SetJobPaused(_model.IsPaused); // 运行时接线：工坊读暂停状态（状态本身存在劳动力模型里）
            }
            if (_construction != null)
            {
                if (_construction.Model == null) throw new InvalidOperationException("劳动力系统必须排在建造系统之后");
                ConstructionSystem c = _construction;
                _model.EnableConstruction(c.Parameters.DefaultQuota, c.Parameters.DefaultPriority,
                    delegate { return c.Model.Demand(); }, delegate { return c.Model.WorkCell(); });
            }
            int actions = _agriculture.Parameters.ActionsPerWorker;
            _agriculture.LaborSource = delegate (AgricultureModel agriculture) { return _model.FarmLabor(agriculture, actions); };
            context.Player.Register(new WorkforcePlayerView(this));
            context.Oracle.Register(new WorkforceOracleView(this));
        }

        public void Update(SimContext context)
        {
            if (context.Tick % context.Config.TicksPerDay != 0) return;
            _model.AdjustDay();
            _storage.Resources.EndDay();
        }

        public bool TryHandle(ICommand command, SimContext context)
        {
            SetQuotaCommand quota = command as SetQuotaCommand;
            if (quota != null)
            {
                _model.SetQuota(quota.JobId, quota.Quota);
                return true;
            }
            SetPriorityCommand priority = command as SetPriorityCommand;
            if (priority != null)
            {
                _model.SetPriority(priority.JobId, priority.Priority);
                return true;
            }
            SetWorksitePausedCommand pause = command as SetWorksitePausedCommand;
            if (pause != null && _worksiteControl)
            {
                if (pause.Paused != 0 && pause.Paused != 1) _model.SetPaused(0, false); // 非法数值：按非法岗位计入 Rejected
                else _model.SetPaused(pause.JobId, pause.Paused == 1);
                return true;
            }
            return false;
        }

        public void Serialize(ISerializer s)
        {
            ulong fingerprint = SaveFingerprint();
            s.Serialize(ref fingerprint);
            if (s.IsReading && fingerprint != SaveFingerprint())
                throw new InvalidDataException("劳动力参数与存档不一致：存档来自另一套劳动力参数（或另一条技能效率曲线）");
            _model.Serialize(s);
        }
    }

    /// <summary>玩家可知（刻意粗略）：各岗位的配额与人手的档位，闲着的人数。不暴露效用、技能、门槛与每个人的分配。</summary>
    public sealed class WorkforcePlayerView
    {
        public const int FillNoQuota = 0;
        public const int FillUnstaffed = 1;
        public const int FillShort = 2;
        public const int FillMet = 3;

        private readonly WorkforceSystem _system;

        internal WorkforcePlayerView(WorkforceSystem system)
        {
            _system = system;
        }

        public int JobCount { get { return Job.Count; } }
        public int Quota(int job) { return _system.Model.Quota(job); }
        public int Priority(int job) { return _system.Model.Priority(job); }

        /// <summary>岗位人手档位：0 没有配额；1 有配额但没人；2 人手不足；3 配额已满。</summary>
        public int FillBand(int job)
        {
            int quota = _system.Model.Quota(job);
            if (quota == 0) return FillNoQuota;
            int filled = _system.Model.Filled(job);
            if (filled == 0) return FillUnstaffed;
            return filled < quota ? FillShort : FillMet;
        }

        public int IdleWorkers { get { return _system.Model.IdleWorkers; } }
    }

    /// <summary>真相视图：每个人的工作与是否适合劳动、效用、被留作照料，各岗位的实际人数，计数。</summary>
    public sealed class WorkforceOracleView
    {
        private readonly WorkforceSystem _system;

        internal WorkforceOracleView(WorkforceSystem system)
        {
            _system = system;
        }

        public int ProcessedDays { get { return _system.Model.ProcessedDays; } }
        public int Quota(int job) { return _system.Model.Quota(job); }
        public int Priority(int job) { return _system.Model.Priority(job); }
        public int Filled(int job) { return _system.Model.Filled(job); }
        public int IdleWorkers { get { return _system.Model.IdleWorkers; } }
        /// <summary>U4：是否接入了工作点暂停；某岗位工作点是否暂停；每日调整实际使用的配额；上岗最低技能；每天最多新分配人数。</summary>
        public bool WorksiteControl { get { return _system.Model.WorksiteControl; } }
        public bool IsPaused(int job) { return _system.Model.IsPaused(job); }
        public int EffectiveQuota(int job) { return _system.Model.EffectiveQuota(job); }
        public int MinSkill(int job) { if (!Job.IsValid(job)) throw new ArgumentOutOfRangeException("job"); return _system.Parameters.MinSkill[job - 1]; }
        public int MaxMovesPerDay { get { return _system.Parameters.MaxMovesPerDay; } }
        public bool IsFit(int person) { return _system.Model.IsFit(person); }
        public bool IsReserved(int person) { return _system.Model.IsReserved(person); }
        public long Utility(int person, int job) { return _system.Model.Utility(person, job); }
        public int TotalMoves { get { return _system.Model.TotalMoves; } }
        public int TotalReleased { get { return _system.Model.TotalReleased; } }
        public int LastMoves { get { return _system.Model.LastMoves; } }
        public int LastReleased { get { return _system.Model.LastReleased; } }
        public int Rejected { get { return _system.Model.Rejected; } }
        public bool HasSpatial { get { return _system.Model.HasSpatial; } }
        public int DistanceTo(int person, int job) { return _system.Model.DistanceTo(person, job); }
        public int DecisionCount { get { return _system.Model.DecisionCount; } }
        public int DecisionPerson(int i) { return _system.Model.DecisionPerson(i); }
        public int DecisionJob(int i) { return _system.Model.DecisionJob(i); }
        public int DecisionKind(int i) { return _system.Model.DecisionKind(i); }
        public long DecisionScore(int i) { return _system.Model.DecisionScore(i); }
        public int DecisionDistance(int i) { return _system.Model.DecisionDistance(i); }
        public int DecisionCandidates(int i) { return _system.Model.DecisionCandidates(i); }
        public ulong Digest() { return _system.Model.Digest(); }
    }
}
