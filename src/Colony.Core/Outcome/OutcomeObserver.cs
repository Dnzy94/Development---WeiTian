using System;
using Colony.Core.Education;
using Colony.Core.External;
using Colony.Core.Health;
using Colony.Core.Kernel;
using Colony.Core.Lifecycle;
using Colony.Core.Needs;
using Colony.Core.Population;
using Colony.Core.Records;

namespace Colony.Core.Outcome
{
    /// <summary>
    /// 结局观察者：只读 Oracle 视图，不改变模拟（不入队命令、不进存档、不进哈希）。
    /// 终值（出生、死亡、迁入迁出、洪水、教育、远征、交易）在 Finish 时直接从权威账本读取；
    /// 只有"随时间变化的量"（峰值人口、短缺日）必须每个模拟日采样一次——它们是对权威状态的观测，不是模拟状态。
    /// 观察者要求系统链里有人口、生命周期、健康、教育与外部世界这五个系统的 Oracle 视图。
    /// </summary>
    public sealed class OutcomeObserver
    {
        private readonly Simulation _sim;
        private readonly Scenario _scenario;
        private readonly PopulationOracleView _pop;
        private readonly LifecycleOracleView _life;
        private readonly HealthOracleView _health;
        private readonly EducationOracleView _edu;
        private readonly ExternalOracleView _ext;
        private readonly ShortageCounter _shortage;
        private readonly DemographicProbe _probe;
        private readonly int _initial;
        private readonly int _startDay;
        private int _lastDay;
        private int _peak;
        private int _extinctDay = -1;
        private int _slotsExhaustedDay = -1;

        public OutcomeObserver(Simulation sim, Scenario scenario)
        {
            if (sim == null) throw new ArgumentNullException("sim");
            if (scenario == null) throw new ArgumentNullException("scenario");
            scenario.Validate();
            _sim = sim;
            _scenario = scenario;
            _pop = Need(sim.Oracle.Get<PopulationOracleView>(), "人口");
            _life = Need(sim.Oracle.Get<LifecycleOracleView>(), "生命周期");
            _health = Need(sim.Oracle.Get<HealthOracleView>(), "健康");
            _edu = Need(sim.Oracle.Get<EducationOracleView>(), "教育");
            _ext = Need(sim.Oracle.Get<ExternalOracleView>(), "外部世界");
            _shortage = new ShortageCounter(scenario.MajorShortageDays);
            NeedsOracleView needs = Need(sim.Oracle.Get<NeedsOracleView>(), "需求");
            RecordsOracleView records = Need(sim.Oracle.Get<RecordsOracleView>(), "记录");
            _initial = _pop.AliveCount;
            _peak = _initial;
            _startDay = _pop.ProcessedDays;
            _lastDay = _startDay;
            _probe = new DemographicProbe(_pop, _life, _health, needs, records, _ext, _startDay, sim.Config.DaysPerMonth * sim.Config.MonthsPerYear, scenario.Years);
        }

        private static T Need<T>(T view, string what) where T : class
        {
            if (view == null) throw new InvalidOperationException("结局观察者需要" + what + "系统的真相视图");
            return view;
        }

        /// <summary>每个 Step 之后调用。新的一天才采样；返回 false 表示人口已灭绝，可以停止。</summary>
        public bool Observe()
        {
            int day = _pop.ProcessedDays;
            if (day == _lastDay) return _extinctDay < 0;
            _lastDay = day;
            int alive = _pop.AliveCount;
            if (alive > _peak) _peak = alive;
            if (_slotsExhaustedDay < 0 && FreeSlots() <= 0) _slotsExhaustedDay = day - _startDay;
            _shortage.Day(_health.FoodSupplyPermille < _scenario.ShortageBelowPermille);
            _probe.Sample(day - _startDay - 1);
            if (alive == 0 && _extinctDay < 0) _extinctDay = day - _startDay;
            return _extinctDay < 0;
        }

        /// <summary>剩余人员槽位 = 总槽位 − 已分配的人数（NextPersonId − 1）。</summary>
        private int FreeSlots() { return _pop.PersonCount - (_pop.NextPersonId - 1); }

        public SettlementOutcome Finish()
        {
            SettlementOutcome o = new SettlementOutcome();
            o.ScenarioId = _scenario.Id;
            o.Seed = _sim.Seed;
            o.InitialPopulation = _initial;
            o.FinalPopulation = _pop.AliveCount;
            o.PeakPopulation = _peak > o.FinalPopulation ? _peak : o.FinalPopulation;
            o.Births = _life.BirthsTotal;
            o.Deaths = _life.DeathsTotal;
            o.Households = _pop.HouseholdCount;
            o.FreeSlots = FreeSlots();
            o.SlotsExhaustedDay = _slotsExhaustedDay;

            ExternalModel m = _ext.Model;
            for (int i = 0; i < m.ExternalCount; i++)
            {
                if (m.ExternalStatus(i) == VisitStatus.Accepted) o.MigrationIn++;
            }
            o.MigrationOut = m.DepartedCount;
            for (int d = 0; d < m.DepartedCount; d++)
            {
                if (m.DepartedReturned(d)) o.MigrationReturned++;
            }
            o.BalanceResidual = o.FinalPopulation - (o.InitialPopulation + o.Births + o.MigrationIn - o.MigrationOut - o.Deaths);

            o.Extinct = _extinctDay >= 0 || o.FinalPopulation == 0;
            o.ExtinctionDay = o.Extinct ? (_extinctDay >= 0 ? _extinctDay : _lastDay - _startDay) : -1;
            o.Survived = !o.Extinct;
            o.SurvivalDays = o.Extinct ? o.ExtinctionDay : _lastDay - _startDay;
            o.Victory = _scenario.IsVictory(o.InitialPopulation, o.FinalPopulation, o.Extinct);

            o.ShortageDays = _shortage.ShortageDays;
            o.MajorShortages = _shortage.MajorShortages;
            o.LongestShortageDays = _shortage.LongestStreak;
            o.Floods = _life.FloodsProcessed;
            o.Outbreaks = _life.Outbreaks;

            o.TeacherDays = _edu.TeacherDays;
            o.SkillGain = _edu.GainedBy(EducationModel.SourceTeach) + _edu.GainedBy(EducationModel.SourceApprentice);
            o.LostCapacityPermille = _edu.LostCapacityPermille;

            o.Expeditions = m.MissionCount;
            for (int k = 0; k < m.MissionCount; k++)
            {
                if (m.MissionStateOf(k) == MissionState.Returned) o.ExpeditionsReturned++;
            }
            o.Trades = m.TradeCount;
            _probe.Finish(o);
            return o;
        }
    }
}
