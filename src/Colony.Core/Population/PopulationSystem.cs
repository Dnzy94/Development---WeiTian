using System;
using System.IO;
using Colony.Core.Kernel;

namespace Colony.Core.Population
{
    /// <summary>
    /// 人口系统：把 PopulationModel 接进 Simulation。
    /// - 与环境系统（气候、水、土地）没有耦合，也不读取 PlayerView / OracleView；可以放在系统列表的任何位置（约定放在环境系统之后）。
    /// - 每天的第一个 tick（tick % TicksPerDay == 0）推进一个游戏日：与 TicksPerDay 无关，同一个游戏日的结果相同。
    /// - 初始人口由 (种子, 参数) 在 Attach 时一次生成。
    /// - 存档写入：人口参数指纹与人口状态。
    /// </summary>
    public sealed class PopulationSystem : ISystem
    {
        private readonly PopulationParams _params;
        private readonly int _reserve;
        private PopulationModel _model;
        private SimContext _context;

        public PopulationSystem(PopulationParams parameters)
            : this(parameters, 0)
        {
        }

        /// <summary>带预留出生位的构造（S7 的生命周期系统需要）。reserve 为 0 与旧行为一致。</summary>
        public PopulationSystem(PopulationParams parameters, int reserve)
        {
            if (parameters == null) throw new ArgumentNullException("parameters");
            if (reserve < 0 || reserve > 4096) throw new ArgumentOutOfRangeException("reserve");
            parameters.Validate();
            _params = parameters;
            _reserve = reserve;
        }

        public string Name { get { return "population"; } }

        public PopulationModel Model { get { return _model; } }

        public PopulationParams Parameters { get { return _params; } }

        /// <summary>已经推进过的游戏日数（tick 0 尚未处理任何一天时为 0）。</summary>
        public int ProcessedDays
        {
            get
            {
                int ticksPerDay = _context.Config.TicksPerDay;
                return (int)((_context.Tick + ticksPerDay - 1) / ticksPerDay);
            }
        }

        public void Attach(SimContext context)
        {
            _context = context;
            _model = new PopulationModel(context.Seed, _params, _reserve);
            context.Player.Register(new PopulationPlayerView(this));
            context.Oracle.Register(new PopulationOracleView(this));
        }

        public void Update(SimContext context)
        {
            if (context.Tick % context.Config.TicksPerDay != 0) return;
            _model.StepDay();
        }

        public bool TryHandle(ICommand command, SimContext context)
        {
            return false;
        }

        public void Serialize(ISerializer s)
        {
            ulong fingerprint = _params.Fingerprint();
            s.Serialize(ref fingerprint);
            if (s.IsReading && fingerprint != _params.Fingerprint())
                throw new InvalidDataException("人口参数与存档不一致：存档来自另一套人口参数");
            _model.Serialize(s);
        }
    }

    /// <summary>
    /// 玩家可知：总人口与家户数，以及每个家户住着几个人（日常可见）。
    /// 年龄、健康、体力、技能的精确值与具体到人的信息目前不对玩家暴露：玩家应该知道多少是游戏设计决定，尚未做出，先取最保守的一项。
    /// </summary>
    public sealed class PopulationPlayerView
    {
        private readonly PopulationSystem _system;

        internal PopulationPlayerView(PopulationSystem system)
        {
            _system = system;
        }

        /// <summary>在世的总人数。</summary>
        public int TotalPopulation { get { return _system.Model.AliveCount; } }

        /// <summary>家户数。</summary>
        public int HouseholdCount { get { return _system.Model.HouseholdCount; } }

        /// <summary>某个家户的人数（家户 ID 从 1 开始）。</summary>
        public int HouseholdSize(int householdId)
        {
            return _system.Model.HouseholdMemberCount(householdId);
        }
    }

    /// <summary>真相：每个人与每个家户的精确状态。仅供调试、测试与批量模拟。</summary>
    public sealed class PopulationOracleView
    {
        private readonly PopulationSystem _system;

        internal PopulationOracleView(PopulationSystem system)
        {
            _system = system;
        }

        public int ProcessedDays { get { return _system.ProcessedDays; } }
        public int PersonCount { get { return _system.Model.PersonCount; } }
        public int AliveCount { get { return _system.Model.AliveCount; } }
        public int HouseholdCount { get { return _system.Model.HouseholdCount; } }
        public int NextPersonId { get { return _system.Model.NextPersonId; } }
        public int NextHouseholdId { get { return _system.Model.NextHouseholdId; } }
        public int SkillCount { get { return _system.Model.SkillCount; } }

        public bool IsAlive(int personId) { return _system.Model.IsAlive(personId); }
        public int AgeDays(int personId) { return _system.Model.AgeDays(personId); }
        public int Health(int personId) { return _system.Model.Health(personId); }
        public int Stamina(int personId) { return _system.Model.Stamina(personId); }
        public int HouseholdOf(int personId) { return _system.Model.HouseholdOf(personId); }
        public int JobOf(int personId) { return _system.Model.JobOf(personId); }
        public int Skill(int personId, int skill) { return _system.Model.Skill(personId, skill); }
        public int HouseholdMemberCount(int householdId) { return _system.Model.HouseholdMemberCount(householdId); }
        public int HouseholdMemberAt(int householdId, int index) { return _system.Model.HouseholdMemberAt(householdId, index); }
        public ulong Digest() { return _system.Model.Digest(); }
    }
}
