using System;
using System.IO;
using Colony.Core.Kernel;
using Colony.Core.Needs;
using Colony.Core.Population;

namespace Colony.Core.Health
{
    /// <summary>某一天的环境输入：由系统层从气候与水读出后传入（模型本身不读取任何系统或视图）。</summary>
    public struct HealthDayEnv
    {
        public readonly int Temperature01C;
        public readonly int Rain01mm;
        public readonly int FloodCells;
        public readonly int WetCells;

        public HealthDayEnv(int temperature01C, int rain01mm, int floodCells, int wetCells)
        {
            Temperature01C = temperature01C;
            Rain01mm = rain01mm;
            FloodCells = floodCells;
            WetCells = wetCells;
        }
    }

    /// <summary>
    /// 健康与疾病基础：五类疾病，每个人每类疾病一个严重度（0 = 没病，1 到 1000 = 病中）。
    /// 每个游戏日、对每个在世者、按人 ID 升序、按疾病编号升序：
    /// 1. 没病：按显式的暴露条件算出风险（万分之几），用键控随机（键 = 全局日、人、疾病）决定是否发病；发病严重度 = 参数。
    /// 2. 病中：病因条件仍然成立则严重度加 progress（上限 1000），否则减 recovery（到 0 就是痊愈）。
    /// 3. 健康：每种病按当日严重度扣 severity * drain / 1000；全部没病且没有营养缺口时每天恢复 regen。结果限制在 0 到 1000。
    /// 目前没有死亡：健康降到 0 就停在 0（见 ADR-0020）。没有治疗、没有医疗职业。
    /// 不读取视图，不读取气候、水、土地系统：环境输入由系统层传入；人口、需求只读它们的模型。全部整数运算。
    /// </summary>
    public sealed class HealthModel
    {
        public const int Intestinal = 0;
        public const int Respiratory = 1;
        public const int Wetland = 2;
        public const int Nutrition = 3;
        public const int Wound = 4;

        private readonly HealthParams _p;
        private readonly ulong _seed;
        private readonly PopulationModel _pop;
        private readonly NeedsModel _needs;

        private int _processedDays;
        private int[] _severity;
        private int _foodSupply;
        private int _fuelSupply;
        private int _respiratoryAggravateCold01C;

        public HealthModel(ulong seed, HealthParams parameters, PopulationModel population, NeedsModel needs)
        {
            if (parameters == null) throw new ArgumentNullException("parameters");
            if (population == null) throw new ArgumentNullException("population");
            if (needs == null) throw new ArgumentNullException("needs");
            parameters.Validate();
            _seed = seed;
            _p = parameters;
            _pop = population;
            _needs = needs;
            _severity = new int[population.PersonCount * HealthParams.DiseaseCount];
            _foodSupply = parameters.FoodSupplyPermille;
            _fuelSupply = parameters.FuelSupplyPermille;
        }

        /// <summary>
        /// 供给接入点（S4）：农业与生产系统每天把真实的食物、燃料满足度（0 到 1000）交给健康模型，次日的风险与病因条件据此计算。
        /// 没有接入时沿用参数里的固定供给（行为与 S3c 完全相同）。供给本身不存档：它由农业与生产系统的存档状态恢复。
        /// </summary>
        public void SetFoodSupplyPermille(int value)
        {
            if (value < 0 || value > 1000) throw new ArgumentOutOfRangeException("value");
            _foodSupply = value;
        }

        public void SetFuelSupplyPermille(int value)
        {
            if (value < 0 || value > 1000) throw new ArgumentOutOfRangeException("value");
            _fuelSupply = value;
        }

        /// <summary>
        /// S10 校准钩子（ADR-0030）：呼吸道病"加重"所需的有效寒冷下限（0.1°C）。
        /// 有效寒冷 = (寒冷阈值 − 气温) × (1 − 燃料满足度 × 燃料保护)。病中者只有在有效寒冷**超过**它时才加重，否则好转。
        /// 0（默认）= M0–S9 行为完全不变（任何一点有效寒冷都加重）。它是配置，不是状态：不存档，
        /// 但非 0 时并入健康参数指纹，防止用另一套校准读档。发病风险不受它影响。
        /// </summary>
        public int RespiratoryAggravateCold01C { get { return _respiratoryAggravateCold01C; } }

        internal void SetRespiratoryAggravateCold01C(int value)
        {
            if (value < 0 || value > 1000) throw new ArgumentOutOfRangeException("value");
            _respiratoryAggravateCold01C = value;
        }

        /// <summary>今天呼吸道病是否加重（只读诊断与测试用；与 StepDay 使用同一判断）。</summary>
        public bool RespiratoryAggravatedToday(HealthDayEnv env) { return Aggravated(Respiratory, env); }

        /// <summary>今天的有效寒冷（0.1°C，已扣除燃料保护）。只读诊断与测试用。</summary>
        public int EffectiveColdToday01C(HealthDayEnv env) { return EffectiveCold01C(env); }

        public int FoodSupplyPermille { get { return _foodSupply; } }
        public int FuelSupplyPermille { get { return _fuelSupply; } }
        /// <summary>安全水满足度：目前没有任何系统写入它，恒为参数值（只读观测用）。</summary>
        public int SafeWaterPermille { get { return _p.SafeWaterPermille; } }

        public int ProcessedDays { get { return _processedDays; } }

        private int Index(int personId, int disease)
        {
            if (personId < 1 || personId > _pop.PersonCount) throw new ArgumentOutOfRangeException("personId");
            if (disease < 0 || disease >= HealthParams.DiseaseCount) throw new ArgumentOutOfRangeException("disease");
            return (personId - 1) * HealthParams.DiseaseCount + disease;
        }

        public int Severity(int personId, int disease)
        {
            return _severity[Index(personId, disease)];
        }

        public int TotalSeverity(int personId)
        {
            int total = 0;
            for (int d = 0; d < HealthParams.DiseaseCount; d++) total += _severity[Index(personId, d)];
            return total;
        }

        public bool IsSick(int personId) { return TotalSeverity(personId) > 0; }

        /// <summary>
        /// S9：外部暴露（远征带回的伤病）。只对在世者生效；严重度只升不降（取较大值）。之后按既有疾病规则演变。
        /// internal：只有 Core 里的系统可以调用。返回实际增加的严重度。
        /// </summary>
        internal int Expose(int personId, int disease, int severity)
        {
            int at = Index(personId, disease);
            if (!_pop.IsAlive(personId) || severity <= 0) return 0;
            if (severity > HealthParams.MaxSeverity) severity = HealthParams.MaxSeverity;
            int before = _severity[at];
            if (severity <= before) return 0;
            _severity[at] = severity;
            return severity - before;
        }

        public bool IsIncapacitated(int personId) { return TotalSeverity(personId) >= _p.IncapacitatedSeverity; }

        public bool IsInfected(int personId) { return Severity(personId, Wound) >= _p.InfectedSeverity; }

        public int SickCount
        {
            get
            {
                int n = 0;
                for (int id = 1; id <= _pop.PersonCount; id++) { if (IsSick(id)) n++; }
                return n;
            }
        }

        public int IncapacitatedCount
        {
            get
            {
                int n = 0;
                for (int id = 1; id <= _pop.PersonCount; id++) { if (IsIncapacitated(id)) n++; }
                return n;
            }
        }

        /// <summary>患某一类病的人数。</summary>
        public int CountWith(int disease)
        {
            int n = 0;
            for (int id = 1; id <= _pop.PersonCount; id++) { if (Severity(id, disease) > 0) n++; }
            return n;
        }

        // ---- 家户耦合（派生量，不存储）----

        public int HouseholdSick(int householdId)
        {
            int n = 0;
            int members = _pop.HouseholdMemberCount(householdId);
            for (int i = 0; i < members; i++) { if (IsSick(_pop.HouseholdMemberAt(householdId, i))) n++; }
            return n;
        }

        /// <summary>家户里丧失劳动能力的劳动者人数（劳动者年龄段且总严重度达到阈值）。</summary>
        public int HouseholdIncapacitatedWorkers(int householdId)
        {
            int n = 0;
            int members = _pop.HouseholdMemberCount(householdId);
            for (int i = 0; i < members; i++)
            {
                int id = _pop.HouseholdMemberAt(householdId, i);
                if (_needs.Band(id) == AgeBand.Worker && IsIncapacitated(id)) n++;
            }
            return n;
        }

        /// <summary>考虑疾病后的抚养负担：丧失劳动能力的劳动者从劳动者转为被抚养者。公式与 NeedsModel 相同。</summary>
        public int EffectiveLoadPermille(int householdId)
        {
            int incapacitated = HouseholdIncapacitatedWorkers(householdId);
            int dependents = _needs.Children(householdId) + _needs.Elderly(householdId) + incapacitated;
            int workers = _needs.Workers(householdId) - incapacitated;
            if (dependents == 0) return 0;
            if (workers <= 0) return NeedsModel.MaxLoadPermille;
            long value = (long)dependents * 1000 / workers;
            return value > NeedsModel.MaxLoadPermille ? NeedsModel.MaxLoadPermille : (int)value;
        }

        /// <summary>家户的需求压力（千分比，1000 = 无额外压力）：每个病人增加 sick_pressure。</summary>
        public int NeedPressurePermille(int householdId)
        {
            return 1000 + HouseholdSick(householdId) * _p.SickPressurePermillePerSick;
        }

        public long EffectiveFood(int householdId) { return (long)_needs.Food(householdId) * NeedPressurePermille(householdId) / 1000; }

        public long EffectiveWater(int householdId) { return (long)_needs.Water(householdId) * NeedPressurePermille(householdId) / 1000; }

        // ---- 暴露条件 ----

        private int AliveMembers(int householdId)
        {
            int n = 0;
            int members = _pop.HouseholdMemberCount(householdId);
            for (int i = 0; i < members; i++) { if (_pop.IsAlive(_pop.HouseholdMemberAt(householdId, i))) n++; }
            return n;
        }

        private int EffectiveCold01C(HealthDayEnv env)
        {
            int cold = _needs.ColdThreshold01C - env.Temperature01C;
            if (cold <= 0) return 0;
            return (int)((long)cold * (1000 - (long)_fuelSupply * _p.FuelProtectionPermille / 1000) / 1000);
        }

        /// <summary>某人某类病今天的发病风险（每万分之几）。没有在世、或没有暴露条件时为 0。</summary>
        public int ComputeRisk10k(int personId, int disease, HealthDayEnv env)
        {
            Index(personId, disease);
            if (!_pop.IsAlive(personId)) return 0;
            int household = _pop.HouseholdOf(personId);
            int band = _needs.Band(personId);
            long risk = 0;
            bool vulnerableApplies = true;

            if (disease == Intestinal)
            {
                risk = _p.IntestinalBaseRisk10k;
                risk += (long)(1000 - _p.SafeWaterPermille) * _p.IntestinalUnsafeWaterRisk10k / 1000;
                if (env.FloodCells > 0) risk += _p.IntestinalFloodRisk10k;
                int extra = AliveMembers(household) - _p.CrowdThreshold;
                if (extra > 0) risk += (long)extra * _p.CrowdRisk10kPerExtra;
            }
            else if (disease == Respiratory)
            {
                risk = _p.RespiratoryBaseRisk10k + (long)EffectiveCold01C(env) * _p.ColdRisk10kPer01C;
            }
            else if (disease == Wetland)
            {
                if (env.Temperature01C >= _p.WetlandWarmThreshold01C)
                {
                    risk = (long)env.WetCells * _p.WetRisk10kPerCell;
                    if (risk > _p.WetRisk10kCap) risk = _p.WetRisk10kCap;
                }
            }
            else if (disease == Nutrition)
            {
                risk = (long)(1000 - _foodSupply) * _p.NutritionRisk10kAtFullDeficit / 1000;
                if (_needs.LoadPermille(household) >= _p.HighLoadPermille) risk = risk * _p.HighLoadMultiplierPermille / 1000;
            }
            else
            {
                risk = band == AgeBand.Worker ? _p.WoundRisk10kWorker : _p.WoundRisk10kOther;
                vulnerableApplies = false;
            }

            if (vulnerableApplies && band != AgeBand.Worker) risk = risk * _p.VulnerableMultiplierPermille / 1000;
            if (risk > 10000) risk = 10000;
            return (int)risk;
        }

        /// <summary>病因条件今天是否仍然成立（成立则加重，不成立则好转）。</summary>
        private bool Aggravated(int disease, HealthDayEnv env)
        {
            if (disease == Intestinal) return _p.SafeWaterPermille < 1000 || env.FloodCells > 0;
            if (disease == Respiratory) return EffectiveCold01C(env) > _respiratoryAggravateCold01C;
            if (disease == Wetland) return env.Temperature01C >= _p.WetlandWarmThreshold01C && env.WetCells > 0;
            if (disease == Nutrition) return _foodSupply < 1000;
            return env.Rain01mm >= _p.InfectionRain01mm || env.FloodCells > 0;
        }

        /// <summary>结算一个游戏日。globalDay 是当天的全局日序号（随机键）；processedDays 是处理完这一天之后的已处理游戏日数。</summary>
        public void StepDay(int globalDay, int processedDays, HealthDayEnv env)
        {
            if (processedDays < 1) throw new ArgumentOutOfRangeException("processedDays");
            bool[] aggravated = new bool[HealthParams.DiseaseCount];
            for (int d = 0; d < HealthParams.DiseaseCount; d++) aggravated[d] = Aggravated(d, env);
            bool deficit = _foodSupply < 1000;

            for (int id = 1; id <= _pop.PersonCount; id++)
            {
                if (!_pop.IsAlive(id)) continue;
                long drain = 0;
                int total = 0;
                for (int d = 0; d < HealthParams.DiseaseCount; d++)
                {
                    int index = (id - 1) * HealthParams.DiseaseCount + d;
                    int severity = _severity[index];
                    if (severity == 0)
                    {
                        int risk = ComputeRisk10k(id, d, env);
                        if (risk > 0 && Rng.Roll(_seed, RngDomain.Disease, globalDay, (long)id * HealthParams.DiseaseCount + d, 10000) < risk)
                            severity = _p.OnsetSeverity[d];
                    }
                    else if (aggravated[d])
                    {
                        severity += _p.ProgressPerDay[d];
                        if (severity > HealthParams.MaxSeverity) severity = HealthParams.MaxSeverity;
                    }
                    else
                    {
                        severity -= _p.RecoveryPerDay[d];
                        if (severity < 0) severity = 0;
                    }
                    _severity[index] = severity;
                    total += severity;
                    int rate = _p.DrainPermille[d];
                    if (d == Wound && severity >= _p.InfectedSeverity) rate = _p.InfectedDrainPermille;
                    drain += (long)severity * rate / 1000;
                }
                long delta = -drain;
                if (total == 0 && !deficit) delta += _p.RegenPerDay;
                if (delta != 0) _pop.AddHealth(id, (int)(delta < -1000 ? -1000 : (delta > 1000 ? 1000 : delta)));
            }
            _processedDays = processedDays;
        }

        public ulong Digest()
        {
            HashSerializer hasher = new HashSerializer();
            Serialize(hasher);
            return hasher.Hash;
        }

        /// <summary>对称序列化疾病状态（健康值本身在人口状态里）。读模式下校验人数、取值范围，未处理任何一天时必须全部为 0。</summary>
        public void Serialize(ISerializer s)
        {
            int people = _pop.PersonCount;
            int processed = _processedDays;
            s.Serialize(ref people);
            s.Serialize(ref processed);
            bool reading = s.IsReading;
            if (reading)
            {
                if (people != _pop.PersonCount) throw new InvalidDataException("疾病存档的人数与人口不一致: " + people);
                if (processed < 0) throw new InvalidDataException("已处理天数为负");
            }
            int[] severity = reading ? new int[people * HealthParams.DiseaseCount] : _severity;
            for (int i = 0; i < severity.Length; i++)
            {
                s.Serialize(ref severity[i]);
                if (reading)
                {
                    if (severity[i] < 0 || severity[i] > HealthParams.MaxSeverity) throw new InvalidDataException("严重度超出 0 到 " + HealthParams.MaxSeverity + ": 下标 " + i);
                    if (processed == 0 && severity[i] != 0) throw new InvalidDataException("尚未处理任何一天时严重度必须为 0");
                }
            }
            if (!reading) return;
            _processedDays = processed;
            _severity = severity;
        }
    }
}
