using System;
using System.IO;
using Colony.Core.Kernel;
using Colony.Core.Population;

namespace Colony.Core.Needs
{
    /// <summary>
    /// 家户构成与每日需求（只有需求，没有供给：没有生产、仓库、交易，也不计算满足程度）。
    /// - 构成：每个家户在世成员的儿童、劳动者、老人人数（年龄段由当前年龄推出）。
    /// - 抚养负担：(儿童 + 老人) * 1000 / 劳动者；没有劳动者而有被抚养者时取 MaxLoadPermille；没有被抚养者为 0。
    /// - 需求：食物、水按每个人的年龄段求和；燃料 = 人数 * min(上限, 低于御寒阈值的度数 * 每度需求)。
    /// - 状态：最近一次结算的游戏日数、当日温度，以及每个家户的构成与需求。全部由人口与当日温度确定性推出，读档时逐项重算校验。
    /// 不读取视图、不读取环境系统：温度由系统层传入。全部整数运算。
    /// </summary>
    public sealed class NeedsModel : IHouseholdState
    {
        public const int MaxLoadPermille = 100000;

        private readonly NeedsParams _p;
        private readonly PopulationModel _pop;

        private int _processedDays;
        private int _temperature01C;
        private int[] _children;
        private int[] _workers;
        private int[] _elderly;
        private int[] _load;
        private int[] _food;
        private int[] _water;
        private int[] _fuel;

        public NeedsModel(NeedsParams parameters, PopulationModel population)
        {
            if (parameters == null) throw new ArgumentNullException("parameters");
            if (population == null) throw new ArgumentNullException("population");
            parameters.Validate();
            _p = parameters;
            _pop = population;
            int households = population.HouseholdCount;
            _children = new int[households];
            _workers = new int[households];
            _elderly = new int[households];
            _load = new int[households];
            _food = new int[households];
            _water = new int[households];
            _fuel = new int[households];
        }

        public int ProcessedDays { get { return _processedDays; } }
        public int Temperature01C { get { return _temperature01C; } }
        public int HouseholdCount { get { return _children.Length; } }

        /// <summary>K4（DD-014）：新家户没有成员，需求为 0（下一次日结照常重算）。</summary>
        void IHouseholdState.OnHouseholdCreated(int householdId)
        {
            if (householdId != _children.Length + 1) throw new InvalidOperationException("需求的家户数与新家户 ID 不连续: " + householdId);
            _children = Grow(_children, householdId);
            _workers = Grow(_workers, householdId);
            _elderly = Grow(_elderly, householdId);
            _load = Grow(_load, householdId);
            _food = Grow(_food, householdId);
            _water = Grow(_water, householdId);
            _fuel = Grow(_fuel, householdId);
        }

        /// <summary>K4：成员移动后立即按当日温度重算（需求是派生量，存档时必须与人口一致）。</summary>
        void IHouseholdState.OnMemberMoved(int personId, int from, int to)
        {
            Resync();
        }

        private static int[] Grow(int[] a, int length)
        {
            int[] b = new int[length];
            Array.Copy(a, b, a.Length);
            return b;
        }
        public int ColdThreshold01C { get { return _p.ColdThreshold01C; } }

        private void CheckHousehold(int householdId)
        {
            if (householdId < 1 || householdId > _children.Length) throw new ArgumentOutOfRangeException("householdId");
        }

        public int Band(int personId)
        {
            return AgeBand.Of(_pop.AgeDays(personId), _p.ChildMaxYears, _p.ElderlyMinYears);
        }

        public int FoodDemandOf(int personId)
        {
            int band = Band(personId);
            return band == AgeBand.Child ? _p.FoodChild : (band == AgeBand.Elderly ? _p.FoodElderly : _p.FoodWorker);
        }

        public int WaterDemandOf(int personId)
        {
            int band = Band(personId);
            return band == AgeBand.Child ? _p.WaterChild : (band == AgeBand.Elderly ? _p.WaterElderly : _p.WaterWorker);
        }

        public int Children(int householdId) { CheckHousehold(householdId); return _children[householdId - 1]; }
        public int Workers(int householdId) { CheckHousehold(householdId); return _workers[householdId - 1]; }
        public int Elderly(int householdId) { CheckHousehold(householdId); return _elderly[householdId - 1]; }
        public int LoadPermille(int householdId) { CheckHousehold(householdId); return _load[householdId - 1]; }
        public int Food(int householdId) { CheckHousehold(householdId); return _food[householdId - 1]; }
        public int Water(int householdId) { CheckHousehold(householdId); return _water[householdId - 1]; }
        public int Fuel(int householdId) { CheckHousehold(householdId); return _fuel[householdId - 1]; }

        public long TotalFood { get { return Sum(_food); } }
        public long TotalWater { get { return Sum(_water); } }
        public long TotalFuel { get { return Sum(_fuel); } }

        private static long Sum(int[] values)
        {
            long total = 0;
            for (int i = 0; i < values.Length; i++) total += values[i];
            return total;
        }

        /// <summary>结算一个游戏日：processedDays 是处理完这一天之后的已处理游戏日数；temperature01C 是当日温度。</summary>
        public void StepDay(int processedDays, int temperature01C)
        {
            if (processedDays < 1) throw new ArgumentOutOfRangeException("processedDays");
            Compute(_pop, _p, temperature01C, _children, _workers, _elderly, _load, _food, _water, _fuel);
            _processedDays = processedDays;
            _temperature01C = temperature01C;
        }

        /// <summary>
        /// S9：外部世界系统排在需求系统之后，同一天内会改变人口（落户、迁出、远征死亡）。
        /// 这里用已记录的当日温度重算家户需求，让存档里的需求与人口保持一致。尚未结算任何一天时什么也不做。internal。
        /// </summary>
        internal void Resync()
        {
            if (_processedDays < 1) return;
            Compute(_pop, _p, _temperature01C, _children, _workers, _elderly, _load, _food, _water, _fuel);
        }

        private static void Compute(PopulationModel pop, NeedsParams p, int temperature01C,
            int[] children, int[] workers, int[] elderly, int[] load, int[] food, int[] water, int[] fuel)
        {
            int cold = p.ColdThreshold01C - temperature01C;
            if (cold < 0) cold = 0;
            long perPerson = (long)cold * p.FuelMilliPerPersonPer01C;
            if (perPerson > p.FuelMaxMilliPerPerson) perPerson = p.FuelMaxMilliPerPerson;

            for (int h = 1; h <= children.Length; h++)
            {
                int c = 0, w = 0, e = 0, f = 0, wa = 0;
                int members = pop.HouseholdMemberCount(h);
                for (int i = 0; i < members; i++)
                {
                    int id = pop.HouseholdMemberAt(h, i);
                    if (!pop.IsAlive(id)) continue;
                    int band = AgeBand.Of(pop.AgeDays(id), p.ChildMaxYears, p.ElderlyMinYears);
                    if (band == AgeBand.Child) { c++; f += p.FoodChild; wa += p.WaterChild; }
                    else if (band == AgeBand.Elderly) { e++; f += p.FoodElderly; wa += p.WaterElderly; }
                    else { w++; f += p.FoodWorker; wa += p.WaterWorker; }
                }
                int index = h - 1;
                children[index] = c;
                workers[index] = w;
                elderly[index] = e;
                food[index] = f;
                water[index] = wa;
                fuel[index] = (int)((long)(c + w + e) * perPerson);
                int dependents = c + e;
                if (dependents == 0) load[index] = 0;
                else if (w == 0) load[index] = MaxLoadPermille;
                else
                {
                    long value = (long)dependents * 1000 / w;
                    load[index] = value > MaxLoadPermille ? MaxLoadPermille : (int)value;
                }
            }
        }

        public ulong Digest()
        {
            HashSerializer hasher = new HashSerializer();
            Serialize(hasher);
            return hasher.Hash;
        }

        /// <summary>
        /// 对称序列化。读模式下：家户数必须与人口一致；未结算时全部为 0；
        /// 已结算时全部数值必须等于由当前人口与存档里的当日温度重算的结果。校验通过后才整体替换。
        /// </summary>
        public void Serialize(ISerializer s)
        {
            int households = _children.Length;
            int processed = _processedDays;
            int temperature = _temperature01C;
            s.Serialize(ref households);
            s.Serialize(ref processed);
            s.Serialize(ref temperature);

            bool reading = s.IsReading;
            if (reading)
            {
                if (households != _pop.HouseholdCount) throw new InvalidDataException("需求存档的家户数与人口不一致: " + households);
                if (processed < 0) throw new InvalidDataException("已处理天数为负");
                if (temperature < NeedsParams.MinTemperature01C * 4 || temperature > NeedsParams.MaxTemperature01C * 4)
                    throw new InvalidDataException("存档里的温度超出合理范围: " + temperature);
            }

            int[] children = reading ? new int[households] : _children;
            int[] workers = reading ? new int[households] : _workers;
            int[] elderly = reading ? new int[households] : _elderly;
            int[] load = reading ? new int[households] : _load;
            int[] food = reading ? new int[households] : _food;
            int[] water = reading ? new int[households] : _water;
            int[] fuel = reading ? new int[households] : _fuel;
            for (int i = 0; i < households; i++)
            {
                s.Serialize(ref children[i]);
                s.Serialize(ref workers[i]);
                s.Serialize(ref elderly[i]);
                s.Serialize(ref load[i]);
                s.Serialize(ref food[i]);
                s.Serialize(ref water[i]);
                s.Serialize(ref fuel[i]);
            }

            if (!reading) return;

            int[] eChildren = new int[households];
            int[] eWorkers = new int[households];
            int[] eElderly = new int[households];
            int[] eLoad = new int[households];
            int[] eFood = new int[households];
            int[] eWater = new int[households];
            int[] eFuel = new int[households];
            if (processed > 0) Compute(_pop, _p, temperature, eChildren, eWorkers, eElderly, eLoad, eFood, eWater, eFuel);
            else if (temperature != 0) throw new InvalidDataException("尚未结算任何一天时温度必须为 0");
            for (int i = 0; i < households; i++)
            {
                if (children[i] != eChildren[i] || workers[i] != eWorkers[i] || elderly[i] != eElderly[i]
                    || load[i] != eLoad[i] || food[i] != eFood[i] || water[i] != eWater[i] || fuel[i] != eFuel[i])
                    throw new InvalidDataException("家户 " + (i + 1) + " 的构成或需求与人口状态不一致");
            }

            _processedDays = processed;
            _temperature01C = temperature;
            _children = children;
            _workers = workers;
            _elderly = elderly;
            _load = load;
            _food = food;
            _water = water;
            _fuel = fuel;
        }
    }
}
