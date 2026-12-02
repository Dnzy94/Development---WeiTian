using System;
using System.IO;
using Colony.Core.Kernel;
using Colony.Core.Population;
using Colony.Core.World;

namespace Colony.Core.Needs
{
    /// <summary>
    /// 需求系统：家户构成、抚养负担与每日食物、水、燃料需求。
    /// - 必须排在气候系统与人口系统之后（顺序：气候、水、土地、人口、需求）。
    /// - 每天的第一个 tick：人口已推进到当天，这里读取当天温度（直接读气候模型，不读视图）并结算。
    /// - 只有需求，没有供给；结果与 TicksPerDay 无关。
    /// </summary>
    public sealed class NeedsSystem : ISystem
    {
        private readonly NeedsParams _params;
        private readonly ClimateSystem _climate;
        private readonly PopulationSystem _population;
        private NeedsModel _model;
        private SimContext _context;

        public NeedsSystem(NeedsParams parameters, ClimateSystem climate, PopulationSystem population)
        {
            if (parameters == null) throw new ArgumentNullException("parameters");
            if (climate == null) throw new ArgumentNullException("climate");
            if (population == null) throw new ArgumentNullException("population");
            parameters.Validate();
            _params = parameters;
            _climate = climate;
            _population = population;
        }

        public string Name { get { return "needs"; } }
        public NeedsModel Model { get { return _model; } }
        public NeedsParams Parameters { get { return _params; } }

        public void Attach(SimContext context)
        {
            if (_climate.Model == null || _population.Model == null)
                throw new InvalidOperationException("需求系统必须排在气候系统与人口系统之后");
            _context = context;
            _model = new NeedsModel(_params, _population.Model);
            _population.RegisterHouseholdState(_model); // K4：需求数组随新家户增长；成员移动后重算
            context.Player.Register(new NeedsPlayerView(this));
            context.Oracle.Register(new NeedsOracleView(this));
        }

        public void Update(SimContext context)
        {
            int ticksPerDay = context.Config.TicksPerDay;
            if (context.Tick % ticksPerDay != 0) return;
            int gameDay = (int)(context.Tick / ticksPerDay);
            int globalDay = ClimateSystem.FirstGameYear * ClimateModel.DaysPerYear + gameDay;
            _model.StepDay(gameDay + 1, _climate.Model.Weather(globalDay).Temperature01C);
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
                throw new InvalidDataException("需求参数与存档不一致：存档来自另一套需求参数");
            _model.Serialize(s);
        }
    }

    /// <summary>
    /// 玩家可知：聚落的每日总需求（食物、水、燃料）与每个家户有几个儿童、劳动者、老人（日常可见）。
    /// 精确的抚养负担、个人的年龄与需求不暴露。
    /// </summary>
    public sealed class NeedsPlayerView
    {
        private readonly NeedsSystem _system;

        internal NeedsPlayerView(NeedsSystem system)
        {
            _system = system;
        }

        public int SettlementFoodDemand { get { return (int)_system.Model.TotalFood; } }
        public int SettlementWaterDemand { get { return (int)_system.Model.TotalWater; } }
        public int SettlementFuelDemand { get { return (int)_system.Model.TotalFuel; } }
        public int HouseholdChildren(int householdId) { return _system.Model.Children(householdId); }
        public int HouseholdWorkers(int householdId) { return _system.Model.Workers(householdId); }
        public int HouseholdElderly(int householdId) { return _system.Model.Elderly(householdId); }
    }

    /// <summary>真相：每个人的年龄段与需求、每个家户的构成、抚养负担与需求。仅供调试、测试与批量模拟。</summary>
    public sealed class NeedsOracleView
    {
        private readonly NeedsSystem _system;

        internal NeedsOracleView(NeedsSystem system)
        {
            _system = system;
        }

        public int ProcessedDays { get { return _system.Model.ProcessedDays; } }
        public int Temperature01C { get { return _system.Model.Temperature01C; } }
        public long TotalFood { get { return _system.Model.TotalFood; } }
        public long TotalWater { get { return _system.Model.TotalWater; } }
        public long TotalFuel { get { return _system.Model.TotalFuel; } }
        public int BandOf(int personId) { return _system.Model.Band(personId); }
        public int FoodDemandOf(int personId) { return _system.Model.FoodDemandOf(personId); }
        public int WaterDemandOf(int personId) { return _system.Model.WaterDemandOf(personId); }
        public int Children(int householdId) { return _system.Model.Children(householdId); }
        public int Workers(int householdId) { return _system.Model.Workers(householdId); }
        public int Elderly(int householdId) { return _system.Model.Elderly(householdId); }
        public int LoadPermille(int householdId) { return _system.Model.LoadPermille(householdId); }
        public int Food(int householdId) { return _system.Model.Food(householdId); }
        public int Water(int householdId) { return _system.Model.Water(householdId); }
        public int Fuel(int householdId) { return _system.Model.Fuel(householdId); }
        public ulong Digest() { return _system.Model.Digest(); }
    }
}
