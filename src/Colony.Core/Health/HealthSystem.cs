using System;
using System.IO;
using Colony.Core.Kernel;
using Colony.Core.Needs;
using Colony.Core.Population;
using Colony.Core.World;

namespace Colony.Core.Health
{
    /// <summary>
    /// 健康与疾病系统。
    /// - 必须排在气候、水、人口、需求系统之后（顺序：气候、水、土地、人口、需求、健康）。
    /// - 每天的第一个 tick：当天的气候与水已经结算，人口与需求已推进到当天；这里直接读气候模型与水模型（不读视图、不改它们）。
    /// - 结果与 TicksPerDay 无关（随机键是全局日）。
    /// </summary>
    public sealed class HealthSystem : ISystem
    {
        private readonly HealthParams _params;
        private readonly ClimateSystem _climate;
        private readonly WaterSystem _water;
        private readonly PopulationSystem _population;
        private readonly NeedsSystem _needs;
        private HealthModel _model;
        private int _respiratoryAggravateCold01C;

        public HealthSystem(HealthParams parameters, ClimateSystem climate, WaterSystem water, PopulationSystem population, NeedsSystem needs)
        {
            if (parameters == null) throw new ArgumentNullException("parameters");
            if (climate == null) throw new ArgumentNullException("climate");
            if (water == null) throw new ArgumentNullException("water");
            if (population == null) throw new ArgumentNullException("population");
            if (needs == null) throw new ArgumentNullException("needs");
            parameters.Validate();
            _params = parameters;
            _climate = climate;
            _water = water;
            _population = population;
            _needs = needs;
        }

        public string Name { get { return "health"; } }
        public HealthModel Model { get { return _model; } }
        public HealthParams Parameters { get { return _params; } }

        /// <summary>
        /// S10 校准钩子（ADR-0030）：见 <see cref="HealthModel.RespiratoryAggravateCold01C"/>。
        /// 必须在装配时（Attach 之前）设置；0 = M0–S9 行为不变。只有 SettlementFactory 从 content/calibration.json 设置它。
        /// </summary>
        public void ConfigureRespiratoryAggravateCold01C(int value)
        {
            if (_model != null) throw new InvalidOperationException("校准必须在 Attach 之前设置");
            if (value < 0 || value > 1000) throw new ArgumentOutOfRangeException("value");
            _respiratoryAggravateCold01C = value;
        }

        /// <summary>
        /// 存档里的健康参数指纹。校准为 0 时与 M0–S9 逐字节相同（不改变任何既有哈希）；
        /// 非 0 时把校准值并入，使不同校准的存档互相拒绝。
        /// </summary>
        private ulong SaveFingerprint()
        {
            ulong f = _params.Fingerprint();
            if (_respiratoryAggravateCold01C == 0) return f;
            HashSerializer h = new HashSerializer();
            h.Serialize(ref f);
            int v = _respiratoryAggravateCold01C;
            h.Serialize(ref v);
            return h.Hash;
        }

        public void Attach(SimContext context)
        {
            if (_climate.Model == null || _water.Model == null || _population.Model == null || _needs.Model == null)
                throw new InvalidOperationException("健康系统必须排在气候、水、人口、需求系统之后");
            _model = new HealthModel(context.Seed, _params, _population.Model, _needs.Model);
            _model.SetRespiratoryAggravateCold01C(_respiratoryAggravateCold01C);
            context.Player.Register(new HealthPlayerView(this));
            context.Oracle.Register(new HealthOracleView(this));
        }

        public void Update(SimContext context)
        {
            int ticksPerDay = context.Config.TicksPerDay;
            if (context.Tick % ticksPerDay != 0) return;
            int gameDay = (int)(context.Tick / ticksPerDay);
            int globalDay = ClimateSystem.FirstGameYear * ClimateModel.DaysPerYear + gameDay;
            DayWeather weather = _climate.Model.Weather(globalDay);
            HealthDayEnv env = new HealthDayEnv(weather.Temperature01C, weather.Rain01mm, _water.Model.ExtentCells, _water.Model.WetCells);
            _model.StepDay(globalDay, gameDay + 1, env);
        }

        public bool TryHandle(ICommand command, SimContext context)
        {
            return false;
        }

        public void Serialize(ISerializer s)
        {
            ulong fingerprint = SaveFingerprint();
            s.Serialize(ref fingerprint);
            if (s.IsReading && fingerprint != SaveFingerprint())
                throw new InvalidDataException("健康参数与存档不一致：存档来自另一套健康参数");
            _model.Serialize(s);
        }
    }

    /// <summary>
    /// 玩家可知：有多少人病了、有多少人已无法劳动、每个家户有几个病人。
    /// 不暴露具体的病因、各类病的严重度、精确的健康值、风险或摘要（玩家看到的是症状，不是诊断）。
    /// </summary>
    public sealed class HealthPlayerView
    {
        private readonly HealthSystem _system;

        internal HealthPlayerView(HealthSystem system)
        {
            _system = system;
        }

        public int SickCount { get { return _system.Model.SickCount; } }
        public int IncapacitatedCount { get { return _system.Model.IncapacitatedCount; } }
        public int HouseholdSick(int householdId) { return _system.Model.HouseholdSick(householdId); }
    }

    /// <summary>真相：每个人每类病的严重度、各类病的人数、家户耦合量。仅供调试、测试与批量模拟。</summary>
    public sealed class HealthOracleView
    {
        private readonly HealthSystem _system;

        internal HealthOracleView(HealthSystem system)
        {
            _system = system;
        }

        public int ProcessedDays { get { return _system.Model.ProcessedDays; } }
        public int SickCount { get { return _system.Model.SickCount; } }
        /// <summary>当前食物满足度（千分比，1000 = 满足）。S10 的结局统计用它判断短缺；只读。</summary>
        public int FoodSupplyPermille { get { return _system.Model.FoodSupplyPermille; } }
        /// <summary>当前燃料满足度（千分比）。由工坊系统每天写入；只读。</summary>
        public int FuelSupplyPermille { get { return _system.Model.FuelSupplyPermille; } }
        /// <summary>安全水满足度（目前恒为参数值，没有系统写入）；只读。</summary>
        public int SafeWaterPermille { get { return _system.Model.SafeWaterPermille; } }
        public bool IsIncapacitated(int personId) { return _system.Model.IsIncapacitated(personId); }
        public int IncapacitatedCount { get { return _system.Model.IncapacitatedCount; } }
        public int CountWith(int disease) { return _system.Model.CountWith(disease); }
        public int Severity(int personId, int disease) { return _system.Model.Severity(personId, disease); }
        public int TotalSeverity(int personId) { return _system.Model.TotalSeverity(personId); }
        public bool IsInfected(int personId) { return _system.Model.IsInfected(personId); }
        public int HouseholdSick(int householdId) { return _system.Model.HouseholdSick(householdId); }
        public int HouseholdIncapacitatedWorkers(int householdId) { return _system.Model.HouseholdIncapacitatedWorkers(householdId); }
        public int EffectiveLoadPermille(int householdId) { return _system.Model.EffectiveLoadPermille(householdId); }
        public int NeedPressurePermille(int householdId) { return _system.Model.NeedPressurePermille(householdId); }
        public long EffectiveFood(int householdId) { return _system.Model.EffectiveFood(householdId); }
        public long EffectiveWater(int householdId) { return _system.Model.EffectiveWater(householdId); }
        public ulong Digest() { return _system.Model.Digest(); }
    }
}
