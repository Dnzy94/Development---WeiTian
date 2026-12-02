using System;
using System.IO;
using Colony.Core.Health;
using Colony.Core.Kernel;
using Colony.Core.Needs;
using Colony.Core.Population;
using Colony.Core.World;

namespace Colony.Core.Records
{
    /// <summary>
    /// 命令：改变一条人际关系（TypeId 20）。Strength 为 0 表示删除；ParentEvent 只对积怨有意义（0 表示没有父事件）。
    /// 非法的命令被忽略并计数（RejectedCommands），不会让模拟失败。
    /// </summary>
    public sealed class RelationshipChangeCommand : ICommand
    {
        public const int Id = 20;
        public int From;
        public int To;
        public int Kind;
        public int Strength;
        public int ParentEvent;

        public RelationshipChangeCommand() { }

        public RelationshipChangeCommand(int from, int to, int kind, int strength, int parentEvent)
        {
            From = from;
            To = to;
            Kind = kind;
            Strength = strength;
            ParentEvent = parentEvent;
        }

        public int TypeId { get { return Id; } }

        public void Serialize(ISerializer s)
        {
            s.Serialize(ref From);
            s.Serialize(ref To);
            s.Serialize(ref Kind);
            s.Serialize(ref Strength);
            s.Serialize(ref ParentEvent);
        }
    }

    /// <summary>
    /// 关系 / 记忆 / 事件记录 / 编年史系统。
    /// - 必须排在气候、水、人口、需求、健康之后（顺序：气候、水、土地、人口、需求、健康、记录）。
    /// - 每天的第一个 tick（健康系统结算之后）观察一次；只读环境、人口与健康，不改它们。
    /// - 结果与 TicksPerDay 无关（时间与随机键都是全局日）。
    /// </summary>
    public sealed class RecordsSystem : ISystem
    {
        private readonly RecordsParams _params;
        private readonly ClimateSystem _climate;
        private readonly WaterSystem _water;
        private readonly PopulationSystem _population;
        private readonly NeedsSystem _needs;
        private readonly HealthSystem _health;
        private readonly bool _extended;
        private RecordsModel _model;

        public RecordsSystem(RecordsParams parameters, ClimateSystem climate, WaterSystem water, PopulationSystem population, NeedsSystem needs, HealthSystem health)
            : this(parameters, climate, water, population, needs, health, false)
        {
        }

        /// <summary>extendedEvents 为 true 时事件日志接受 S7 的生命周期事件类型（由生命周期系统写入）。</summary>
        public RecordsSystem(RecordsParams parameters, ClimateSystem climate, WaterSystem water, PopulationSystem population, NeedsSystem needs, HealthSystem health, bool extendedEvents)
        {
            _extended = extendedEvents;
            if (parameters == null) throw new ArgumentNullException("parameters");
            if (climate == null) throw new ArgumentNullException("climate");
            if (water == null) throw new ArgumentNullException("water");
            if (population == null) throw new ArgumentNullException("population");
            if (needs == null) throw new ArgumentNullException("needs");
            if (health == null) throw new ArgumentNullException("health");
            parameters.Validate();
            _params = parameters;
            _climate = climate;
            _water = water;
            _population = population;
            _needs = needs;
            _health = health;
        }

        public string Name { get { return "records"; } }
        public RecordsModel Model { get { return _model; } }
        /// <summary>事件日志是否接受 S7 的生命周期事件类型。</summary>
        public bool ExtendedEvents { get { return _extended; } }
        public RecordsParams Parameters { get { return _params; } }

        /// <summary>把本系统的命令登记进命令注册表（显式登记，不用反射）。</summary>
        public static void RegisterCommands(CommandRegistry registry)
        {
            if (registry == null) throw new ArgumentNullException("registry");
            registry.Register(RelationshipChangeCommand.Id, delegate { return new RelationshipChangeCommand(); });
        }

        public void Attach(SimContext context)
        {
            if (_climate.Model == null || _water.Model == null || _population.Model == null || _needs.Model == null || _health.Model == null)
                throw new InvalidOperationException("记录系统必须排在气候、水、人口、需求、健康系统之后");
            _model = new RecordsModel(context.Seed, _params, _population.Model, _extended);
            _population.RegisterHouseholdState(_model); // K4：家户故事与地点上限随新家户增长
            context.Player.Register(new RecordsPlayerView(this));
            context.Oracle.Register(new RecordsOracleView(this));
        }

        public void Update(SimContext context)
        {
            int ticksPerDay = context.Config.TicksPerDay;
            if (context.Tick % ticksPerDay != 0) return;
            int gameDay = (int)(context.Tick / ticksPerDay);
            int globalDay = ClimateSystem.FirstGameYear * ClimateModel.DaysPerYear + gameDay;
            _model.ObserveDay(globalDay, gameDay + 1, _water.Model.WetCells, _water.Model.CellCount, _health.Model);
        }

        public bool TryHandle(ICommand command, SimContext context)
        {
            RelationshipChangeCommand change = command as RelationshipChangeCommand;
            if (change == null) return false;
            int gameDay = (int)(context.Tick / context.Config.TicksPerDay);
            int globalDay = ClimateSystem.FirstGameYear * ClimateModel.DaysPerYear + gameDay;
            _model.ApplyCommand(globalDay, change.From, change.To, change.Kind, change.Strength, change.ParentEvent);
            return true;
        }

        public void Serialize(ISerializer s)
        {
            ulong fingerprint = _params.Fingerprint();
            s.Serialize(ref fingerprint);
            if (s.IsReading && fingerprint != _params.Fingerprint())
                throw new InvalidDataException("记录参数与存档不一致：存档来自另一套记录参数");
            _model.Serialize(s, _health.Model);
        }
    }

    /// <summary>
    /// 玩家可知（刻意粗略）：公开事件（洪水、发病、痊愈）的发生时间与类型，以及每个家户「记得几件事」。
    /// 不暴露参与者、严重度、因果链、积怨、关系强度、记忆内容与可信度、事件键。
    /// </summary>
    public sealed class RecordsPlayerView
    {
        private readonly RecordsSystem _system;

        internal RecordsPlayerView(RecordsSystem system)
        {
            _system = system;
        }

        public int PublicEventCount { get { return _system.Model.Chronicle.PublicCount(); } }

        public int PublicEventDay(int position)
        {
            return _system.Model.Log.DayOf(_system.Model.Chronicle.PublicAt(position));
        }

        public int PublicEventType(int position)
        {
            return _system.Model.Log.TypeOf(_system.Model.Chronicle.PublicAt(position));
        }

        public int HouseholdStoryCount(int householdId) { return _system.Model.Stories.Count(householdId); }
    }

    /// <summary>真相：全部关系、事件记录、个人记忆、家户故事与编年史查询。仅供调试、测试与批量模拟。</summary>
    public sealed class RecordsOracleView
    {
        private readonly RecordsSystem _system;

        internal RecordsOracleView(RecordsSystem system)
        {
            _system = system;
        }

        public int ProcessedDays { get { return _system.Model.ProcessedDays; } }
        public int RejectedCommands { get { return _system.Model.RejectedCommands; } }
        public int DroppedEvents { get { return _system.Model.Log.Dropped; } }
        public int OpenFlood { get { return _system.Model.OpenFlood; } }
        public int OpenOnset(int personId, int disease) { return _system.Model.OpenOnset(personId, disease); }

        public int RelationshipCount { get { return _system.Model.Relations.Count; } }
        public int RelationFrom(int index) { return _system.Model.Relations.FromAt(index); }
        public int RelationTo(int index) { return _system.Model.Relations.ToAt(index); }
        public int RelationKindAt(int index) { return _system.Model.Relations.KindAt(index); }
        public int RelationStrengthAt(int index) { return _system.Model.Relations.StrengthAt(index); }
        public int RelationStrength(int a, int b, int kind) { return _system.Model.Relations.Strength(a, b, kind); }

        public int EventCount { get { return _system.Model.Log.Count; } }
        public EventRecord Event(int id) { return _system.Model.Log.Get(id); }
        public int EventParticipant(int id, int position) { return _system.Model.Log.ParticipantAt(id, position); }

        public int MemoryCount(int personId) { return _system.Model.Memory.Count(personId); }
        public int MemoryEvent(int personId, int position) { return _system.Model.Memory.EventAt(personId, position); }
        public int MemorySourceAt(int personId, int position) { return _system.Model.Memory.SourceAt(personId, position); }
        public int MemoryConfidence(int personId, int position) { return _system.Model.Memory.ConfidenceAt(personId, position); }
        public int MemoryEmotion(int personId, int position) { return _system.Model.Memory.EmotionAt(personId, position); }
        public int MemoryLoss(int personId, int position) { return _system.Model.Memory.LossAt(personId, position); }
        public int MemoryLocation(int personId, int position) { return _system.Model.Memory.LocationAt(personId, position); }

        public int StoryCount(int householdId) { return _system.Model.Stories.Count(householdId); }
        public int StoryEvent(int householdId, int position) { return _system.Model.Stories.EventAt(householdId, position); }
        public int StoryWeight(int householdId, int position) { return _system.Model.Stories.WeightAt(householdId, position); }
        public int StoryFirsthand(int householdId, int position) { return _system.Model.Stories.FirsthandAt(householdId, position); }
        public int StoryHeard(int householdId, int position) { return _system.Model.Stories.HeardAt(householdId, position); }
        public int StoryTradition(int householdId, int position) { return _system.Model.Stories.TraditionAt(householdId, position); }
        public int StoryFirstPerson(int householdId, int position) { return _system.Model.Stories.FirstPersonAt(householdId, position); }

        public Chronicle Chronicle { get { return _system.Model.Chronicle; } }
        public ulong Digest() { return _system.Model.Digest(); }
    }
}
