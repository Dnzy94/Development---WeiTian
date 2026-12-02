using System;
using System.Collections.Generic;
using Colony.Core.External;
using Colony.Core.Health;
using Colony.Core.Lifecycle;
using Colony.Core.Needs;
using Colony.Core.Population;
using Colony.Core.Records;
using Colony.Core.World;

namespace Colony.Core.Outcome
{
    /// <summary>
    /// 人口学观测（S10 仪表）：只读 Oracle 视图，每个模拟日采样一次，汇总成聚合计数器。
    /// 不改变任何模拟状态、不增加随机、不进存档、不进哈希。没有第二套死因或疾病模拟：
    /// - 死亡与死因：直接读生命周期已经记录的死因链、死亡日、年龄段、冻结的健康与疾病严重度（死者不再被更新）。
    /// - 发病：读记录系统的"未结束发病事件"（OpenOnset）的变化；疾病种类由该槽位决定。
    /// - 资源：读健康模型当天的食物、燃料、安全水满足度（农业与工坊每天写入的实际结果）。
    /// - 出生漏斗：不改 Births()；按它的判断顺序，用当天结束时的权威状态重放"哪一道门挡住了哪个家户"。
    ///   它在没有同日外部人口变化时与 Births() 完全一致；有同日迁入/迁出时记入 FunnelUncertainDays。
    /// </summary>
    internal sealed class DemographicProbe
    {
        private const byte FoodBit = 1;
        private const byte FuelBit = 2;
        private const byte WaterBit = 4;

        private readonly PopulationOracleView _pop;
        private readonly LifecycleOracleView _life;
        private readonly HealthOracleView _health;
        private readonly NeedsOracleView _needs;
        private readonly RecordsOracleView _records;
        private readonly ExternalOracleView _ext;
        private readonly int _startProcessed;
        private readonly int _daysPerYear;
        private readonly List<byte> _flags = new List<byte>();
        private readonly ShortageCounter _food = new ShortageCounter(1);
        private readonly ShortageCounter _fuel = new ShortageCounter(1);
        private readonly ShortageCounter _water = new ShortageCounter(1);

        private int[] _prevOpen;
        private int[] _prevBirths;
        private int[] _lastBirthDay;
        private int _prevNext;
        private int _prevAccepted;
        private int _prevDeparted;

        // 汇总
        public int IllnessOnsets;
        public readonly int[] OnsetsByDisease = new int[RecordsModel.DiseaseCount];
        public readonly int[] RespiratoryOnsetsByYear;
        public int FertileAdultDays;
        public int HouseholdDays;
        public int EligibleHouseholdDays;
        public int BirthAttempts;
        public int FunnelBirths;
        public int BlockedReserve;
        public int BlockedSpacing;
        public int BlockedInsufficientAdults;
        public int BlockedHouseholdMax;
        public int BlockedZeroChance;
        public int FunnelUncertainDays;

        public DemographicProbe(PopulationOracleView pop, LifecycleOracleView life, HealthOracleView health, NeedsOracleView needs,
            RecordsOracleView records, ExternalOracleView ext, int startProcessed, int daysPerYear, int years)
        {
            _pop = pop;
            _life = life;
            _health = health;
            _needs = needs;
            _records = records;
            _ext = ext;
            _startProcessed = startProcessed;
            _daysPerYear = daysPerYear;
            RespiratoryOnsetsByYear = new int[years];
            _prevOpen = new int[pop.PersonCount * RecordsModel.DiseaseCount];
            for (int id = 1; id < pop.NextPersonId; id++)
            {
                for (int d = 0; d < RecordsModel.DiseaseCount; d++) _prevOpen[(id - 1) * RecordsModel.DiseaseCount + d] = records.OpenOnset(id, d);
            }
            _prevBirths = new int[pop.HouseholdCount];
            _lastBirthDay = new int[pop.HouseholdCount];
            for (int h = 1; h <= pop.HouseholdCount; h++) _prevBirths[h - 1] = life.BirthsOf(h);
            _prevNext = pop.NextPersonId;
            _prevAccepted = Accepted();
            _prevDeparted = ext.Model.DepartedCount;
        }

        private int Accepted()
        {
            ExternalModel m = _ext.Model;
            int n = 0;
            for (int i = 0; i < m.ExternalCount; i++) { if (m.ExternalStatus(i) == VisitStatus.Accepted) n++; }
            return n;
        }

        /// <summary>每个新的模拟日之后调用一次。dayIndex 是相对开始的第几天（从 0 起）。</summary>
        public void Sample(int dayIndex)
        {
            int gameDay = _startProcessed + dayIndex;
            int globalDay = ClimateSystem.FirstGameYear * ClimateModel.DaysPerYear + gameDay;

            // 资源满足度：读健康模型里农业、工坊当天写入的实际值
            bool food = _health.FoodSupplyPermille < 1000;
            bool fuel = _health.FuelSupplyPermille < 1000;
            bool water = _health.SafeWaterPermille < 1000;
            _food.Day(food);
            _fuel.Day(fuel);
            _water.Day(water);
            _flags.Add((byte)((food ? FoodBit : 0) | (fuel ? FuelBit : 0) | (water ? WaterBit : 0)));

            ScanOnsets(dayIndex);
            ScanBirthFunnel(globalDay);
        }

        private void ScanOnsets(int dayIndex)
        {
            int born = _pop.NextPersonId - 1;
            if (_prevOpen.Length < _pop.PersonCount * RecordsModel.DiseaseCount) Array.Resize(ref _prevOpen, _pop.PersonCount * RecordsModel.DiseaseCount);
            int year = _daysPerYear > 0 ? dayIndex / _daysPerYear : 0;
            for (int id = 1; id <= born; id++)
            {
                for (int d = 0; d < RecordsModel.DiseaseCount; d++)
                {
                    int at = (id - 1) * RecordsModel.DiseaseCount + d;
                    int cur = _records.OpenOnset(id, d);
                    if (cur == _prevOpen[at]) continue;
                    _prevOpen[at] = cur;
                    if (cur == 0) continue;
                    IllnessOnsets++;
                    OnsetsByDisease[d]++;
                    if (d == HealthModel.Respiratory && year < RespiratoryOnsetsByYear.Length) RespiratoryOnsetsByYear[year]++;
                }
            }
        }

        private void ScanBirthFunnel(int globalDay)
        {
            int accepted = Accepted();
            int departed = _ext.Model.DepartedCount;
            if (accepted != _prevAccepted || departed != _prevDeparted) FunnelUncertainDays++;
            _prevAccepted = accepted;
            _prevDeparted = departed;

            int households = _pop.HouseholdCount;
            if (_prevBirths.Length < households)
            {
                // K4：运行中新建的家户（诊断数组按需增长；新家户出生数从 0 开始）
                int[] pb = new int[households];
                int[] lb = new int[households];
                Array.Copy(_prevBirths, pb, _prevBirths.Length);
                Array.Copy(_lastBirthDay, lb, _lastBirthDay.Length);
                _prevBirths = pb;
                _lastBirthDay = lb;
            }
            // Births() 运行时已经占用的槽位 = 前一天结束时的已出生数（同日迁入发生在它之后）
            int free = _pop.PersonCount - (_prevNext - 1);
            int minYears = _life.FertileMinYears;
            int maxYears = _life.FertileMaxYears;
            for (int h = 1; h <= households; h++)
            {
                HouseholdDays++;
                int births = _life.BirthsOf(h);
                bool bornHere = births > _prevBirths[h - 1];
                if (bornHere)
                {
                    _prevBirths[h - 1] = births;
                    _lastBirthDay[h - 1] = globalDay;
                }
                int members = _pop.HouseholdMemberCount(h);
                int fertile = 0;
                for (int i = 0; i < members; i++)
                {
                    int id = _pop.HouseholdMemberAt(h, i);
                    if (!_pop.IsAlive(id)) continue;
                    int years = _pop.AgeDays(id) / 360;
                    if (years < minYears || years > maxYears) continue;
                    if (_pop.Health(id) < _life.BirthMinHealth || _health.IsIncapacitated(id)) continue;
                    fertile++;
                }
                FertileAdultDays += fertile;
                // K3（DD-013）：出生资格 = 同户一对有效伴侣（都在育龄、健康）；生育间隔按母亲；家户人数不再限制
                int couples = _life.EligibleCouples(h, true);
                int ready = _life.EligibleCouples(h, false);
                if (couples > 0) EligibleHouseholdDays++;
                if (bornHere)
                {
                    BirthAttempts++;
                    FunnelBirths++;
                    free--;
                    continue;
                }
                if (free <= 0) { BlockedReserve++; continue; }
                if (couples == 0) { BlockedInsufficientAdults++; continue; }   // 没有能生育的伴侣
                if (ready == 0) { BlockedSpacing++; continue; }                // 有伴侣，但母亲都在生育间隔内
                long chance = (long)_life.CoupleBirthChance10k * (1000 - (long)_life.BirthHardshipCut * _life.Hardship(h) / 1000) / 1000;
                if (chance <= 0) { BlockedZeroChance++; continue; }
                BirthAttempts++;
            }
            _prevNext = _pop.NextPersonId;
        }

        /// <summary>期末汇总：死亡（读冻结的死因链、年龄、健康、严重度）与资源满足度统计。</summary>
        public void Finish(SettlementOutcome o)
        {
            o.IllnessOnsets = IllnessOnsets;
            o.OnsetsByDisease = (int[])OnsetsByDisease.Clone();
            o.RespiratoryOnsetsByYear = (int[])RespiratoryOnsetsByYear.Clone();

            o.FoodDeficitDays = _food.ShortageDays;
            o.FuelDeficitDays = _fuel.ShortageDays;
            o.WaterDeficitDays = _water.ShortageDays;
            o.MaxFoodDeficitStreak = _food.LongestStreak;
            o.MaxFuelDeficitStreak = _fuel.LongestStreak;
            o.MaxWaterDeficitStreak = _water.LongestStreak;

            o.FertileAdultDays = FertileAdultDays;
            o.HouseholdDays = HouseholdDays;
            o.EligibleHouseholdDays = EligibleHouseholdDays;
            o.BirthAttempts = BirthAttempts;
            o.FunnelBirths = FunnelBirths;
            o.BlockedReserve = BlockedReserve;
            o.BlockedSpacing = BlockedSpacing;
            o.BlockedInsufficientAdults = BlockedInsufficientAdults;
            o.BlockedHouseholdMax = BlockedHouseholdMax;
            o.BlockedZeroChance = BlockedZeroChance;
            o.FunnelUncertainDays = FunnelUncertainDays;

            // 迁出者"不再在世"但不是死亡：从死亡统计里排除
            ExternalModel m = _ext.Model;
            bool[] departed = new bool[_pop.NextPersonId + 1];
            for (int i = 0; i < m.DepartedCount; i++)
            {
                int person = m.DepartedPerson(i);
                if (person >= 1 && person < departed.Length) departed[person] = true;
            }

            o.DeathsByCause = new int[Cause.Count];
            o.DeathsCauseInChain = new int[Cause.Count];
            o.DeathsByBand = new int[3];
            int origin = ClimateSystem.FirstGameYear * ClimateModel.DaysPerYear;
            for (int id = 1; id < _pop.NextPersonId; id++)
            {
                if (_pop.IsAlive(id) || departed[id]) continue;
                int chain = _life.CauseCount(id);
                if (chain == 0) continue;
                o.DeathsTallied++;
                o.DeathsByCause[_life.CauseAt(id, 0)]++;
                bool[] seen = new bool[Cause.Count];
                for (int k = 0; k < chain; k++) seen[_life.CauseAt(id, k)] = true;
                for (int c = 0; c < Cause.Count; c++) { if (seen[c]) o.DeathsCauseInChain[c]++; }
                int band = _needs.BandOf(id);
                if (band >= 0 && band < 3) o.DeathsByBand[band]++;
                o.DeathAgeYearsSum += _pop.AgeDays(id) / 360;

                // 死者的健康与疾病严重度在死后不再被更新，读到的是死亡当时的值
                int totalSeverity = 0;
                for (int d = 0; d < RecordsModel.DiseaseCount; d++) totalSeverity += _health.Severity(id, d);
                bool collapse = _pop.Health(id) <= _life.CollapseHealth;
                if (collapse) o.DeathsCollapseTermActive++;
                if (collapse && totalSeverity == 0) o.DeathsCollapseNoDisease++;
                if (totalSeverity > 0) o.DeathsWithActiveDisease++;
                if (_health.Severity(id, HealthModel.Respiratory) > 0) o.DeathsWithActiveRespiratory++;

                int index = _life.DeathDay(id) - origin - _startProcessed;
                if (index >= 0 && index < _flags.Count)
                {
                    byte f = _flags[index];
                    if ((f & FoodBit) != 0) o.DeathsDuringFoodDeficit++;
                    if ((f & FuelBit) != 0) o.DeathsDuringFuelDeficit++;
                    if ((f & WaterBit) != 0) o.DeathsDuringWaterDeficit++;
                }
                else
                {
                    o.DeathsOutsideObservedDays++;
                }
            }
        }
    }
}
