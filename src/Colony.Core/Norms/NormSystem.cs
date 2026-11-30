using System;
using System.IO;
using Colony.Core.Health;
using Colony.Core.Kernel;
using Colony.Core.Lifecycle;
using Colony.Core.Population;
using Colony.Core.Records;
using Colony.Core.Spatial;
using Colony.Core.Workforce;
using Colony.Core.World;

namespace Colony.Core.Norms
{
    /// <summary>命令：接受规范（TypeId 38）。只能对玩家已经注意到的规范下手，否则忽略并计数。</summary>
    public sealed class AcceptNormCommand : ICommand
    {
        public const int Id = 38;
        public int NormId;
        public AcceptNormCommand() { }
        public AcceptNormCommand(int normId) { NormId = normId; }
        public int TypeId { get { return Id; } }
        public void Serialize(ISerializer s) { s.Serialize(ref NormId); }
    }

    /// <summary>命令：修订规范强度（TypeId 39）。Strength 0 到 1000。</summary>
    public sealed class ReviseNormCommand : ICommand
    {
        public const int Id = 39;
        public int NormId;
        public int Strength;
        public ReviseNormCommand() { }
        public ReviseNormCommand(int normId, int strength) { NormId = normId; Strength = strength; }
        public int TypeId { get { return Id; } }
        public void Serialize(ISerializer s) { s.Serialize(ref NormId); s.Serialize(ref Strength); }
    }

    /// <summary>命令：暂停规范（TypeId 40）。</summary>
    public sealed class SuspendNormCommand : ICommand
    {
        public const int Id = 40;
        public int NormId;
        public SuspendNormCommand() { }
        public SuspendNormCommand(int normId) { NormId = normId; }
        public int TypeId { get { return Id; } }
        public void Serialize(ISerializer s) { s.Serialize(ref NormId); }
    }

    /// <summary>命令：拒绝规范（TypeId 41）。规范随即过时，但历史与来源保留。</summary>
    public sealed class RejectNormCommand : ICommand
    {
        public const int Id = 41;
        public int NormId;
        public RejectNormCommand() { }
        public RejectNormCommand(int normId) { NormId = normId; }
        public int TypeId { get { return Id; } }
        public void Serialize(ISerializer s) { s.Serialize(ref NormId); }
    }

    /// <summary>命令：先调查再决定（TypeId 42）。Method 见 InvestigationMethod。</summary>
    public sealed class InvestigateNormCommand : ICommand
    {
        public const int Id = 42;
        public int NormId;
        public int Method;
        public InvestigateNormCommand() { }
        public InvestigateNormCommand(int normId, int method) { NormId = normId; Method = method; }
        public int TypeId { get { return Id; } }
        public void Serialize(ISerializer s) { s.Serialize(ref NormId); s.Serialize(ref Method); }
    }

    /// <summary>
    /// 规范系统：排在生命周期系统之后（它们每天先结算，这里再读家户故事推出规范、处理成年传承）。
    /// 唯一的行为钩子是劳动力岗位效用（WorkforceModel.SetNormAdjust）。
    /// </summary>
    public sealed class NormSystem : ISystem
    {
        private readonly NormParams _params;
        private readonly PopulationSystem _population;
        private readonly SpatialSystem _spatial;
        private readonly HealthSystem _health;
        private readonly WaterSystem _water;
        private readonly WorkforceSystem _workforce;
        private readonly RecordsSystem _records;
        private readonly LifecycleSystem _lifecycle;
        private NormModel _model;

        public NormSystem(NormParams parameters, PopulationSystem population, SpatialSystem spatial, HealthSystem health, WaterSystem water,
            WorkforceSystem workforce, RecordsSystem records, LifecycleSystem lifecycle)
        {
            if (parameters == null) throw new ArgumentNullException("parameters");
            if (population == null) throw new ArgumentNullException("population");
            if (spatial == null) throw new ArgumentNullException("spatial");
            if (health == null) throw new ArgumentNullException("health");
            if (water == null) throw new ArgumentNullException("water");
            if (workforce == null) throw new ArgumentNullException("workforce");
            if (records == null) throw new ArgumentNullException("records");
            if (lifecycle == null) throw new ArgumentNullException("lifecycle");
            parameters.Validate();
            _params = parameters;
            _population = population;
            _spatial = spatial;
            _health = health;
            _water = water;
            _workforce = workforce;
            _records = records;
            _lifecycle = lifecycle;
        }

        public string Name { get { return "norms"; } }
        public NormModel Model { get { return _model; } }
        public NormParams Parameters { get { return _params; } }

        public static void RegisterCommands(CommandRegistry registry)
        {
            if (registry == null) throw new ArgumentNullException("registry");
            registry.Register(AcceptNormCommand.Id, delegate { return new AcceptNormCommand(); });
            registry.Register(ReviseNormCommand.Id, delegate { return new ReviseNormCommand(); });
            registry.Register(SuspendNormCommand.Id, delegate { return new SuspendNormCommand(); });
            registry.Register(RejectNormCommand.Id, delegate { return new RejectNormCommand(); });
            registry.Register(InvestigateNormCommand.Id, delegate { return new InvestigateNormCommand(); });
        }

        public void Attach(SimContext context)
        {
            if (_population.Model == null || _spatial.Model == null || _health.Model == null || _water.Model == null || _workforce.Model == null
                || _records.Model == null || _lifecycle.Model == null)
                throw new InvalidOperationException("规范系统必须排在人口、空间、健康、水、劳动力、记录、生命周期系统之后");
            _model = new NormModel(_params, _records.Parameters, _population.Model, _health.Model, _records.Model, _lifecycle.Model, _spatial.Model, _water.Model);
            _workforce.Model.SetNormAdjust(_model.JobAdjust);
            context.Player.Register(new NormPlayerView(this));
            context.Oracle.Register(new NormOracleView(this));
        }

        private static int GlobalDay(SimContext context)
        {
            int ticksPerDay = context.Config.TicksPerDay;
            int gameDay = (int)(context.Tick / ticksPerDay);
            return ClimateSystem.FirstGameYear * ClimateModel.DaysPerYear + gameDay;
        }

        public void Update(SimContext context)
        {
            if (context.Tick % context.Config.TicksPerDay != 0) return;
            _model.StepDay(GlobalDay(context));
        }

        public bool TryHandle(ICommand command, SimContext context)
        {
            int day = GlobalDay(context);
            AcceptNormCommand accept = command as AcceptNormCommand;
            if (accept != null) { _model.Act(accept.NormId, NormAction.Accept, 0, day); return true; }
            ReviseNormCommand revise = command as ReviseNormCommand;
            if (revise != null) { _model.Act(revise.NormId, NormAction.Revise, revise.Strength, day); return true; }
            SuspendNormCommand suspend = command as SuspendNormCommand;
            if (suspend != null) { _model.Act(suspend.NormId, NormAction.Suspend, 0, day); return true; }
            RejectNormCommand reject = command as RejectNormCommand;
            if (reject != null) { _model.Act(reject.NormId, NormAction.Reject, 0, day); return true; }
            InvestigateNormCommand investigate = command as InvestigateNormCommand;
            if (investigate != null) { _model.Investigate(investigate.NormId, investigate.Method, day); return true; }
            return false;
        }

        public void Serialize(ISerializer s)
        {
            ulong fingerprint = _params.Fingerprint();
            s.Serialize(ref fingerprint);
            if (s.IsReading && fingerprint != _params.Fingerprint())
                throw new InvalidDataException("规范参数与存档不一致：存档来自另一套规范参数");
            _model.Serialize(s);
        }
    }

    /// <summary>
    /// 玩家可知（刻意不完整）：只有被"注意到"的规范才可见（强度越过注意线或生效或玩家动过手）。
    /// 可见的是注意时的强度粗档（不随居民变化实时更新）、玩家的动作立场、调查得到的置信度与证据；
    /// 实时状态与居民版本只有调查过才知道。不给来源事件、精确强度、持有者之外的信息。未知一律 -1。
    /// </summary>
    public sealed class NormPlayerView
    {
        public const int Unknown = -1;
        private readonly NormSystem _system;
        internal NormPlayerView(NormSystem system) { _system = system; }
        private NormModel M { get { return _system.Model; } }

        /// <summary>已注意到的规范条数。</summary>
        public int NoticedCount
        {
            get
            {
                int n = 0;
                for (int id = 1; id <= M.Count; id++) { if (M.Noticed(id)) n++; }
                return n;
            }
        }

        /// <summary>第 position 个已注意到的规范编号（按编号升序），越界返回 -1。</summary>
        public int NoticedAt(int position)
        {
            if (position < 0) return Unknown;
            int seen = 0;
            for (int id = 1; id <= M.Count; id++)
            {
                if (!M.Noticed(id)) continue;
                if (seen == position) return id;
                seen++;
            }
            return Unknown;
        }

        public bool Known(int normId) { return M.Exists(normId) && M.Noticed(normId); }
        public int TypeOf(int normId) { return Known(normId) ? M.TypeOf(normId) : Unknown; }
        public int ScopeOf(int normId) { return Known(normId) ? M.ScopeOf(normId) : Unknown; }
        public int OwnerOf(int normId) { return Known(normId) ? M.OwnerOf(normId) : Unknown; }
        public int StanceOf(int normId) { return Known(normId) ? M.StanceOf(normId) : Unknown; }
        public int Confidence(int normId) { return Known(normId) ? M.PlayerConfidence(normId) : Unknown; }
        public int InvestigationCount(int normId) { return Known(normId) ? M.InvestigationCount(normId) : Unknown; }

        /// <summary>注意到时的强度粗档：0 微弱、1 一般、2 明显、3 强烈。</summary>
        public int KnownStrengthBand(int normId)
        {
            if (!Known(normId)) return Unknown;
            return Band(M.KnownStrength(normId));
        }

        /// <summary>实时状态：只有调查过才知道（Candidate / Active / Weakened / Obsolete）。</summary>
        public int StatusOf(int normId)
        {
            if (!Known(normId) || M.InvestigationCount(normId) == 0) return Unknown;
            return M.StatusOf(normId);
        }

        /// <summary>调查测得的现实危险档（来自事件/地形/环境证据），没测过返回 -1。</summary>
        public int KnownTruthBand(int normId)
        {
            if (!Known(normId) || M.KnownTruth(normId) < 0) return Unknown;
            return Band(M.KnownTruth(normId));
        }

        /// <summary>访谈得到的居民版本档，没访谈过返回 -1。</summary>
        public int KnownResidentBand(int normId)
        {
            if (!Known(normId) || M.KnownResident(normId) < 0) return Unknown;
            return Band(M.KnownResident(normId));
        }

        /// <summary>已知的差距方向：居民版本比已知真相高 +1、低 -1、相近 0；信息不全返回 -1000。</summary>
        public int KnownGapDirection(int normId)
        {
            if (!Known(normId) || M.KnownTruth(normId) < 0 || M.KnownResident(normId) < 0) return -1000;
            int gap = M.KnownResident(normId) - M.KnownTruth(normId);
            if (Math.Abs(gap) < M.Parameters.GapThreshold) return 0;
            return gap > 0 ? 1 : -1;
        }

        /// <summary>该规范的调查证据条数（只给玩家自己做过的）。</summary>
        public int EvidenceCount(int normId)
        {
            if (!Known(normId)) return Unknown;
            int n = 0;
            for (int i = 0; i < M.EvidenceCount; i++) { if (M.EvidenceNorm(i) == normId) n++; }
            return n;
        }

        /// <summary>规范 normId 的第 position 条证据的（方式, 结果, 置信度）；越界返回 null。值只给档。</summary>
        public int[] EvidenceAt(int normId, int position)
        {
            if (!Known(normId) || position < 0) return null;
            int seen = 0;
            for (int i = 0; i < M.EvidenceCount; i++)
            {
                if (M.EvidenceNorm(i) != normId) continue;
                if (seen == position)
                    return new int[] { M.EvidenceMethod(i), M.EvidenceOutcome(i), M.EvidenceConfidence(i), Band(M.EvidenceValue(i)), M.EvidenceDay(i) };
                seen++;
            }
            return null;
        }

        private static int Band(int v) { return v < 150 ? 0 : (v < 400 ? 1 : (v < 700 ? 2 : 3)); }
    }

    /// <summary>真相视图：全部规范的精确状态、来源、传承记录、居民版本与真相、证据与历史。</summary>
    public sealed class NormOracleView
    {
        private readonly NormSystem _system;
        internal NormOracleView(NormSystem system) { _system = system; }
        private NormModel M { get { return _system.Model; } }

        public int Count { get { return M.Count; } }
        public int ProcessedDays { get { return M.ProcessedDays; } }
        public int Rejected { get { return M.Rejected; } }
        public int DroppedNorms { get { return M.DroppedNorms; } }
        public int DroppedLog { get { return M.DroppedLog; } }
        public long CostTotal { get { return M.CostTotal; } }
        public int InheritedMemories { get { return M.InheritedMemories; } }
        public int DryDays { get { return M.DryDays; } }
        public int HistoryCount { get { return M.HistoryCount; } }
        public int EvidenceCount { get { return M.EvidenceCount; } }
        public int TransmissionCount { get { return M.TransmissionCount; } }

        public int TypeOf(int id) { return M.TypeOf(id); }
        public int ScopeOf(int id) { return M.ScopeOf(id); }
        public int OwnerOf(int id) { return M.OwnerOf(id); }
        public int ContextOf(int id) { return M.ContextOf(id); }
        public int OriginOf(int id) { return M.OriginOf(id); }
        public int SourceCount(int id) { return M.SourceCount(id); }
        public int SourceAt(int id, int position) { return M.SourceAt(id, position); }
        public int StrengthOf(int id) { return M.StrengthOf(id); }
        public int TargetOf(int id) { return M.TargetOf(id); }
        public int StatusOf(int id) { return M.StatusOf(id); }
        public int StanceOf(int id) { return M.StanceOf(id); }
        public bool InEffect(int id) { return M.InEffect(id); }
        public int CreatedDay(int id) { return M.CreatedDay(id); }
        public int LastSupportDay(int id) { return M.LastSupportDay(id); }
        public int SupportsOf(int id) { return M.SupportsOf(id); }
        public int EvidenceOf(int id) { return M.EvidenceOf(id); }
        public int ContradictionsOf(int id) { return M.ContradictionsOf(id); }
        public int CostPaid(int id) { return M.CostPaid(id); }
        public int Revisions(int id) { return M.Revisions(id); }
        public bool Noticed(int id) { return M.Noticed(id); }
        public int PlayerConfidence(int id) { return M.PlayerConfidence(id); }
        public int Truth(int id) { return M.Truth(id); }
        public int ResidentVersion(int id) { return M.ResidentVersion(id); }
        public int ContextDirection(int household) { return M.ContextDirection(household); }
        public int FindNorm(int scope, int owner, int type, int context) { return M.FindNorm(scope, owner, type, context); }
        public long JobAdjust(int person, int job) { return M.JobAdjust(person, job); }

        public int HistoryNorm(int i) { return M.HistoryNorm(i); }
        public int HistoryDay(int i) { return M.HistoryDay(i); }
        public int HistoryKind(int i) { return M.HistoryKind(i); }
        public int HistoryA(int i) { return M.HistoryA(i); }
        public int HistoryB(int i) { return M.HistoryB(i); }
        public int HistoryStrength(int i) { return M.HistoryStrength(i); }

        public int EvidenceNorm(int i) { return M.EvidenceNorm(i); }
        public int EvidenceMethod(int i) { return M.EvidenceMethod(i); }
        public int EvidenceValue(int i) { return M.EvidenceValue(i); }
        public int EvidenceResident(int i) { return M.EvidenceResident(i); }
        public int EvidenceOutcome(int i) { return M.EvidenceOutcome(i); }
        public int EvidenceConfidence(int i) { return M.EvidenceConfidence(i); }
        public int EvidenceNewNorm(int i) { return M.EvidenceNewNorm(i); }

        public int TransPerson(int i) { return M.TransPerson(i); }
        public int TransEvent(int i) { return M.TransEvent(i); }
        public int TransHolder(int i) { return M.TransHolder(i); }
        public int TransDepth(int i) { return M.TransDepth(i); }
        public int TransDay(int i) { return M.TransDay(i); }
        public int TransConfidence(int i) { return M.TransConfidence(i); }
        public int TransDirection(int i) { return M.TransDirection(i); }
        public bool HasInherited(int person) { return M.HasInherited(person); }

        public ulong Digest() { return M.Digest(); }
    }
}
