using System;
using System.IO;
using Colony.Core.Agriculture;
using Colony.Core.Education;
using Colony.Core.Health;
using Colony.Core.Kernel;
using Colony.Core.Needs;
using Colony.Core.Population;
using Colony.Core.Records;
using Colony.Core.Spatial;
using Colony.Core.World;

namespace Colony.Core.Lifecycle
{
    /// <summary>命令：调查一个事件（TypeId 35）。事件不存在则忽略并计数。</summary>
    public sealed class InvestigateEventCommand : ICommand
    {
        public const int Id = 35;
        public int EventId;

        public InvestigateEventCommand() { }
        public InvestigateEventCommand(int eventId) { EventId = eventId; }

        public int TypeId { get { return Id; } }
        public void Serialize(ISerializer s) { s.Serialize(ref EventId); }
    }

    /// <summary>命令：查看一个事件的后果（TypeId 36）。事件必须先被调查过，否则忽略并计数。</summary>
    public sealed class InspectConsequencesCommand : ICommand
    {
        public const int Id = 36;
        public int EventId;

        public InspectConsequencesCommand() { }
        public InspectConsequencesCommand(int eventId) { EventId = eventId; }

        public int TypeId { get { return Id; } }
        public void Serialize(ISerializer s) { s.Serialize(ref EventId); }
    }

    /// <summary>命令：查看一个死者的死因链（TypeId 37）。此人必须已经死亡，否则忽略并计数。</summary>
    public sealed class InspectCauseCommand : ICommand
    {
        public const int Id = 37;
        public int PersonId;

        public InspectCauseCommand() { }
        public InspectCauseCommand(int personId) { PersonId = personId; }

        public int TypeId { get { return Id; } }
        public void Serialize(ISerializer s) { s.Serialize(ref PersonId); }
    }

    /// <summary>
    /// 生命周期系统：排在记录系统之后（记录系统每天先观察、追加洪水与发病事件，这里再扫描它们并结算出生、死亡与后果）。
    /// 需要人口带预留出生位（reserve 等于 lifecycle.reserve.slots）、记录系统接受扩展事件类型。
    /// </summary>
    public sealed class LifecycleSystem : ISystem
    {
        private readonly LifecycleParams _params;
        private readonly PopulationSystem _population;
        private readonly SpatialSystem _spatial;
        private readonly NeedsSystem _needs;
        private readonly HealthSystem _health;
        private readonly AgricultureSystem _agriculture;
        private readonly WaterSystem _water;
        private readonly EducationSystem _education;
        private readonly RecordsSystem _records;
        private LifecycleModel _model;

        public LifecycleSystem(LifecycleParams parameters, PopulationSystem population, SpatialSystem spatial, NeedsSystem needs, HealthSystem health,
            AgricultureSystem agriculture, WaterSystem water, EducationSystem education, RecordsSystem records)
        {
            if (parameters == null) throw new ArgumentNullException("parameters");
            if (population == null) throw new ArgumentNullException("population");
            if (spatial == null) throw new ArgumentNullException("spatial");
            if (needs == null) throw new ArgumentNullException("needs");
            if (health == null) throw new ArgumentNullException("health");
            if (agriculture == null) throw new ArgumentNullException("agriculture");
            if (water == null) throw new ArgumentNullException("water");
            if (education == null) throw new ArgumentNullException("education");
            if (records == null) throw new ArgumentNullException("records");
            parameters.Validate();
            _params = parameters;
            _population = population;
            _spatial = spatial;
            _needs = needs;
            _health = health;
            _agriculture = agriculture;
            _water = water;
            _education = education;
            _records = records;
        }

        public string Name { get { return "lifecycle"; } }
        public LifecycleModel Model { get { return _model; } }
        internal RecordsModel RecordsModel { get { return _records.Model; } }
        public LifecycleParams Parameters { get { return _params; } }

        public static void RegisterCommands(CommandRegistry registry)
        {
            if (registry == null) throw new ArgumentNullException("registry");
            registry.Register(InvestigateEventCommand.Id, delegate { return new InvestigateEventCommand(); });
            registry.Register(InspectConsequencesCommand.Id, delegate { return new InspectConsequencesCommand(); });
            registry.Register(InspectCauseCommand.Id, delegate { return new InspectCauseCommand(); });
        }

        public void Attach(SimContext context)
        {
            if (_population.Model == null || _spatial.Model == null || _needs.Model == null || _health.Model == null || _agriculture.Model == null
                || _water.Model == null || _education.Model == null || _records.Model == null)
                throw new InvalidOperationException("生命周期系统必须排在人口、空间、需求、健康、农业、水、教育、记录系统之后");
            if (!_records.ExtendedEvents)
                throw new InvalidOperationException("生命周期系统需要接受扩展事件类型的记录系统");
            if (_population.Model.ReservedSlots != _params.ReserveSlots)
                throw new InvalidOperationException("人口系统的预留出生位必须等于 lifecycle.reserve.slots");
            _model = new LifecycleModel(context.Seed, _params, _population.Model, _needs.Model, _health.Model, _records.Model,
                _spatial.Model, _agriculture.Model, _water.Model, _population.Kinship);
            if (_population.Family != null) _model.SetCoupleBirthChance(_population.Family.CoupleBirthChance10k); // K3：伴侣生育概率（family.json）
            _population.RegisterHouseholdState(_model); // K4：家户数组随新家户增长
            context.Player.Register(new LifecyclePlayerView(this));
            context.Oracle.Register(new LifecycleOracleView(this));
        }

        public void Update(SimContext context)
        {
            int ticksPerDay = context.Config.TicksPerDay;
            if (context.Tick % ticksPerDay != 0) return;
            int gameDay = (int)(context.Tick / ticksPerDay);
            int globalDay = ClimateSystem.FirstGameYear * ClimateModel.DaysPerYear + gameDay;
            _model.StepDay(globalDay);
        }

        public bool TryHandle(ICommand command, SimContext context)
        {
            InvestigateEventCommand investigate = command as InvestigateEventCommand;
            if (investigate != null) { _model.Investigate(investigate.EventId); return true; }
            InspectConsequencesCommand consequences = command as InspectConsequencesCommand;
            if (consequences != null) { _model.InspectConsequences(consequences.EventId); return true; }
            InspectCauseCommand cause = command as InspectCauseCommand;
            if (cause != null) { _model.InspectCause(cause.PersonId); return true; }
            return false;
        }

        public void Serialize(ISerializer s)
        {
            ulong fingerprint = _params.Fingerprint();
            s.Serialize(ref fingerprint);
            if (s.IsReading && fingerprint != _params.Fingerprint())
                throw new InvalidDataException("生命周期参数与存档不一致：存档来自另一套生命周期参数");
            _model.Serialize(s);
        }
    }

    /// <summary>
    /// 玩家可知（刻意粗略）：只有玩家调查过的事件才有类型与时间；只有查看过后果的事件才有后果的通道与"大/中/小"；
    /// 只有查看过死因的人才有死因类别与主次。不暴露参与者、严重度、事件键、精确数值、死因贡献大小、他人的困境精确值。
    /// 未知一律返回 -1。
    /// </summary>
    public sealed class LifecyclePlayerView
    {
        public const int Unknown = -1;
        private readonly LifecycleSystem _system;

        internal LifecyclePlayerView(LifecycleSystem system)
        {
            _system = system;
        }

        private LifecycleModel M { get { return _system.Model; } }

        public bool Investigated(int eventId) { return (M.EventKnowledge(eventId) & LifecycleModel.KnownInvestigated) != 0; }
        public bool ConsequencesInspected(int eventId) { return (M.EventKnowledge(eventId) & LifecycleModel.KnownConsequences) != 0; }
        public bool CauseInspected(int personId) { return (M.CauseKnowledge(personId) & LifecycleModel.KnownCause) != 0; }

        public int EventTypeOf(int eventId)
        {
            if (!Investigated(eventId)) return Unknown;
            return _system.RecordsModel.Log.TypeOf(eventId);
        }

        public int EventDayOf(int eventId)
        {
            if (!Investigated(eventId)) return Unknown;
            return _system.RecordsModel.Log.DayOf(eventId);
        }

        /// <summary>已知的后果条数（未查看返回 -1）。</summary>
        public int ConsequenceCount(int eventId)
        {
            if (!ConsequencesInspected(eventId)) return Unknown;
            return M.Consequences.CountOf(eventId);
        }

        public int ConsequenceChannelAt(int eventId, int position)
        {
            int index = Locate(eventId, position);
            return index < 0 ? Unknown : M.Consequences.ChannelAt(index);
        }

        public int ConsequenceKindAt(int eventId, int position)
        {
            int index = Locate(eventId, position);
            return index < 0 ? Unknown : M.Consequences.KindAt(index);
        }

        /// <summary>后果大小的粗档：0 无、1 小、2 中、3 大。</summary>
        public int ConsequenceBand(int eventId, int position)
        {
            int index = Locate(eventId, position);
            if (index < 0) return Unknown;
            int kind = M.Consequences.KindAt(index);
            int magnitude = M.Consequences.MagnitudeAt(index);
            return LifecycleOracleView.BandOf(kind, magnitude);
        }

        private int Locate(int eventId, int position)
        {
            if (!ConsequencesInspected(eventId)) return -1;
            int first = M.Consequences.FirstIndexOf(eventId);
            if (first < 0 || position < 0 || position >= M.Consequences.CountOf(eventId)) return -1;
            return first + position;
        }

        public int CauseCountOf(int personId)
        {
            if (!CauseInspected(personId)) return Unknown;
            return M.CauseCount(personId);
        }

        /// <summary>第 position 个死因类别（0 为主因）。不给贡献大小。</summary>
        public int CauseAt(int personId, int position)
        {
            if (!CauseInspected(personId) || position < 0 || position >= M.CauseCount(personId)) return Unknown;
            return M.CauseAt(personId, position);
        }

        /// <summary>家户困境的粗档：0 平稳、1 吃紧、2 艰难、3 危急。</summary>
        public int HouseholdHardshipBand(int householdId)
        {
            int v = M.Hardship(householdId);
            return v < 100 ? 0 : (v < 400 ? 1 : (v < 700 ? 2 : 3));
        }
    }

    /// <summary>真相视图：生命周期的全部精确状态、后果日志、死因链（含贡献）、家户困境、土地损伤与玩家知情位。</summary>
    public sealed class LifecycleOracleView
    {
        private readonly LifecycleSystem _system;

        internal LifecycleOracleView(LifecycleSystem system)
        {
            _system = system;
        }

        private LifecycleModel M { get { return _system.Model; } }

        /// <summary>后果大小的粗档（玩家视图共用）：按种类的大致量级分 0 到 3 档。</summary>
        public static int BandOf(int kind, int magnitude)
        {
            if (magnitude <= 0) return 0;
            int unit;
            if (kind == ConsequenceKind.HealthLoss) unit = 500;
            else if (kind == ConsequenceKind.LaborLoss || kind == ConsequenceKind.DeathLabor || kind == ConsequenceKind.AgeLabor) unit = 1000;
            else if (kind == ConsequenceKind.DependencyChange || kind == ConsequenceKind.AgeDependency || kind == ConsequenceKind.BirthDependency) unit = 500;
            else unit = 2;
            return magnitude < unit ? 1 : (magnitude < unit * 3 ? 2 : 3);
        }

        public int ProcessedDays { get { return M.ProcessedDays; } }
        public int ScannedEvents { get { return M.ScannedEvents; } }
        public int Rejected { get { return M.Rejected; } }
        public int DroppedConsequences { get { return M.DroppedConsequences; } }
        public int BirthsTotal { get { return M.BirthsTotal; } }
        public int DeathsTotal { get { return M.DeathsTotal; } }
        public int Adoptions { get { return M.Adoptions; } }
        public int Transitions { get { return M.Transitions; } }
        public int Outbreaks { get { return M.Outbreaks; } }
        public int FloodsProcessed { get { return M.FloodsProcessed; } }
        public int OrphansWaiting { get { return M.OrphansWaiting; } }

        // 只读参数访问器（S10 仪表用；不暴露可变的参数对象）
        public int CollapseHealth { get { return _system.Parameters.CollapseHealth; } }
        public int FertileMinYears { get { return _system.Parameters.FertileMinYears; } }
        public int FertileMaxYears { get { return _system.Parameters.FertileMaxYears; } }
        public int BirthMinHealth { get { return _system.Parameters.BirthMinHealth; } }
        public int BirthSpacingDays { get { return _system.Parameters.BirthSpacingDays; } }
        /// <summary>K3 起只用于孤儿收养与外来者落户的家户人数上限；不再限制出生（DD-013）。</summary>
        public int BirthHouseholdMax { get { return _system.Parameters.HouseholdMax; } }
        /// <summary>K3：家户 h 里此刻能生育的伴侣对数（按母亲；ignoreSpacing 为 true 时不看生育间隔）。诊断用。</summary>
        public int EligibleCouples(int h, bool ignoreSpacing) { return M.EligibleMothers(h, ignoreSpacing).Count; }
        public int BirthChance10k { get { return _system.Parameters.BirthChance10k; } }
        /// <summary>K3：实际使用的每对伴侣每天生育概率（万分比）。</summary>
        public int CoupleBirthChance10k { get { return M.CoupleBirthChance10k; } }
        public int BirthHardshipCut { get { return _system.Parameters.BirthHardshipCut; } }

        public int BandOfPerson(int id) { return M.BandOf(id); }
        public int DeathEvent(int id) { return M.DeathEvent(id); }
        public int DeathDay(int id) { return M.DeathDay(id); }
        public int CauseCount(int id) { return M.CauseCount(id); }
        public int CauseAt(int id, int position) { return M.CauseAt(id, position); }
        public int CauseMagnitudeAt(int id, int position) { return M.CauseMagnitudeAt(id, position); }
        public int BirthEvent(int id) { return M.BirthEvent(id); }
        public int SkillHistoryCount(int id) { return M.SkillHistoryCount(id); }
        public int LastSkillEvent(int id) { return M.LastSkillEvent(id); }
        public long Hazard(int id) { return M.HazardOf(id, new int[Cause.Count]); }

        public int Hardship(int household) { return M.Hardship(household); }
        public int BirthsOf(int household) { return M.BirthsOf(household); }
        public int BereavedOf(int household) { return M.BereavedOf(household); }
        public int LastEventOf(int household) { return M.LastEventOf(household); }
        public int FloodHitsOf(int household) { return M.FloodHitsOf(household); }
        public int AliveCountOf(int household) { return M.AliveCountOf(household); }
        public int Dependency(int household) { return M.Dependency(household); }
        public int LandDamage(int cell) { return M.LandDamage(cell); }

        public int ConsequenceTotal { get { return M.Consequences.Count; } }
        public int ConsequenceEventAt(int index) { return M.Consequences.EventAt(index); }
        public int ConsequenceChannelAt(int index) { return M.Consequences.ChannelAt(index); }
        public int ConsequenceKindAt(int index) { return M.Consequences.KindAt(index); }
        public int ConsequenceMagnitudeAt(int index) { return M.Consequences.MagnitudeAt(index); }
        public int ConsequenceTargetAt(int index) { return M.Consequences.TargetAt(index); }
        public int ConsequenceCountOf(int eventId) { return M.Consequences.CountOf(eventId); }
        public int ConsequenceFirstIndex(int eventId) { return M.Consequences.FirstIndexOf(eventId); }

        public int EventKnowledge(int eventId) { return M.EventKnowledge(eventId); }
        public int CauseKnowledge(int personId) { return M.CauseKnowledge(personId); }
        public ulong Digest() { return M.Digest(); }
    }
}
