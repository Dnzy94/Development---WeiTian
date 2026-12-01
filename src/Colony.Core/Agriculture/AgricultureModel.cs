using System;
using System.IO;
using Colony.Core.Kernel;
using Colony.Core.World;

namespace Colony.Core.Agriculture
{
    /// <summary>
    /// 农田与作物状态。每块田一个地块（格），状态：空闲（可休耕恢复地力）、生长中、成熟待收。
    /// - 田的位置在构造时由确定性规则给出（地力排序），之后不变；所有田归聚落所有（ADR-0045，取代 ADR-0022 的按家户分田），归属记为聚落编号 SettlementId；
    ///   存档时只校验位置与归属与构造值一致。
    /// - 播种受季节窗口、种子、地力、劳力、积水限制；生长受温度（低于生长温度不长、低于霜冻线整株死亡）限制；
    ///   干旱日（土地湿度低于阈值）与积水日累计成减产；水深达到淹没线整株死亡；成熟后每等一天减产，超过最长等待则烂在地里。
    /// - 收获产量 = 基础产量 x 肥力系数 x 地力 x 干旱 x 积水 x 延误 x 连作，全部整数运算；其中一部分回种子库，其余入食物库。
    /// - 轮作与休耕基础：作物消耗（或恢复）田的「地力」（田自己的状态，不改动土地系统）；空闲田每天恢复地力；
    ///   选择作物时优先选与上一茬不同的作物，连作减产。
    /// - 劳力（ADR-0045）：每个聚落每天一个统一的「劳动池」（现在只有一个聚落，长度为 1；由系统层按工人数与病残给出）。
    ///   先收获、再播种：收获按（成熟等待天数降序，田编号升序），播种按田编号升序；劳动点用完即止。
    /// </summary>
    public sealed class AgricultureModel
    {
        public const int Idle = 0;
        public const int Growing = 1;
        public const int Ripe = 2;
        public const int NoCrop = -1;
        public const int DaysPerYear = 360;

        /// <summary>当前唯一聚落的编号（ADR-0045）。田的归属与劳动池都以聚落为单位。</summary>
        public const int SettlementId = 0;
        /// <summary>劳动池数 = 聚落数；现在只有一个聚落。</summary>
        public const int LaborPoolCount = 1;

        private readonly AgricultureParams _p;
        private readonly int[] _cell;
        private readonly int[] _owner;
        private int[] _stage;
        private int[] _crop;
        private int[] _growth;
        private int[] _ripeDays;
        private int[] _droughtDays;
        private int[] _floodDays;
        private int[] _rest;
        private int[] _lastCrop;
        private int[] _repeat;
        private long[] _lastYield;
        private int _processedDays;
        private int _harvests;
        private int _cropsLost;
        private int _deficitDays;
        private int _lastFoodPermille = -1;

        public AgricultureModel(AgricultureParams parameters, int[] cells)
        {
            if (parameters == null) throw new ArgumentNullException("parameters");
            if (cells == null) throw new ArgumentNullException("cells");
            parameters.Validate();
            if (cells.Length < 1 || cells.Length > AgricultureParams.MaxFields) throw new ArgumentException("田的数量必须在 1 到 " + AgricultureParams.MaxFields + " 之间");
            _p = parameters;
            int n = cells.Length;
            _cell = new int[n];
            _owner = new int[n];
            for (int i = 0; i < n; i++)
            {
                if (cells[i] < 0) throw new ArgumentException("田的格编号非法");
                for (int j = 0; j < i; j++) { if (cells[j] == cells[i]) throw new ArgumentException("田的格编号重复"); }
                _cell[i] = cells[i];
                _owner[i] = SettlementId;
            }
            _stage = new int[n];
            _crop = new int[n];
            _growth = new int[n];
            _ripeDays = new int[n];
            _droughtDays = new int[n];
            _floodDays = new int[n];
            _rest = new int[n];
            _lastCrop = new int[n];
            _repeat = new int[n];
            _lastYield = new long[n];
            for (int i = 0; i < n; i++)
            {
                _crop[i] = NoCrop;
                _lastCrop[i] = NoCrop;
                _rest[i] = parameters.InitialRest;
            }
        }

        /// <summary>
        /// 确定性选田：非河道的泛滥平原与阶地格，按初始肥力从高到低、格编号从小到大，取前 FieldCount 块（不足则全取）。
        /// </summary>
        public static int[] SelectFields(AgricultureParams parameters, TerrainData terrain, LandModel land)
        {
            if (parameters == null) throw new ArgumentNullException("parameters");
            if (terrain == null) throw new ArgumentNullException("terrain");
            if (land == null) throw new ArgumentNullException("land");
            int cells = terrain.Width * terrain.Height;
            bool[] used = new bool[cells];
            int[] picked = new int[parameters.FieldCount];
            int count = 0;
            while (count < parameters.FieldCount)
            {
                int best = -1;
                int bestFertility = -1;
                for (int c = 0; c < cells; c++)
                {
                    if (used[c] || terrain.River[c]) continue;
                    if (terrain.Cls[c] != TerrainClass.Floodplain && terrain.Cls[c] != TerrainClass.Terrace) continue;
                    int f = land.Fertility(c);
                    if (f > bestFertility) { best = c; bestFertility = f; }
                }
                if (best < 0) break;
                used[best] = true;
                picked[count++] = best;
            }
            if (count == 0) throw new InvalidOperationException("地形上没有可作田的格");
            int[] result = new int[count];
            for (int i = 0; i < count; i++) result[i] = picked[i];
            return result;
        }

        public int FieldCount { get { return _cell.Length; } }
        public int LaborPools { get { return LaborPoolCount; } }
        public int ProcessedDays { get { return _processedDays; } }
        public int Harvests { get { return _harvests; } }
        public int CropsLost { get { return _cropsLost; } }
        public int DeficitDays { get { return _deficitDays; } }

        /// <summary>最近一次进食的满足度（0 到 1000）；还没有进食过为 -1。</summary>
        public int LastFoodPermille { get { return _lastFoodPermille; } }

        private int F(int field)
        {
            if (field < 0 || field >= _cell.Length) throw new ArgumentOutOfRangeException("field");
            return field;
        }

        public int CellOf(int field) { return _cell[F(field)]; }
        public int OwnerOf(int field) { return _owner[F(field)]; }
        public int StageOf(int field) { return _stage[F(field)]; }
        public int CropOf(int field) { return _crop[F(field)]; }
        public int GrowthOf(int field) { return _growth[F(field)]; }
        public int RipeDaysOf(int field) { return _ripeDays[F(field)]; }
        public int DroughtDaysOf(int field) { return _droughtDays[F(field)]; }
        public int FloodDaysOf(int field) { return _floodDays[F(field)]; }
        public int RestOf(int field) { return _rest[F(field)]; }
        public int LastCropOf(int field) { return _lastCrop[F(field)]; }
        public bool RepeatOf(int field) { return _repeat[F(field)] == 1; }
        public long LastYieldOf(int field) { return _lastYield[F(field)]; }

        public int CountInStage(int stage)
        {
            int n = 0;
            for (int i = 0; i < _stage.Length; i++) { if (_stage[i] == stage) n++; }
            return n;
        }

        /// <summary>某作物在年内第 doy 天是否在播种窗口内（含两端）。</summary>
        public bool InSowWindow(int crop, int doy)
        {
            return doy >= _p.SowStartDoy[crop] && doy <= _p.SowEndDoy[crop];
        }

        /// <summary>收获产量（食物量纲）。纯函数，便于单独测试。</summary>
        public static long YieldOf(AgricultureParams p, int crop, int fertility, int rest, int droughtDays, int floodDays, int ripeDays, bool repeat)
        {
            long y = p.BaseYield[crop];
            long fertFactor = p.FertFloor + (long)(1000 - p.FertFloor) * fertility / 1000;
            y = y * fertFactor / 1000;
            y = y * rest / 1000;
            y = y * (1000 - Cap1000((long)droughtDays * p.DroughtPenaltyPerDay)) / 1000;
            y = y * (1000 - Cap1000((long)floodDays * p.FloodPenaltyPerDay)) / 1000;
            y = y * (1000 - Cap1000((long)ripeDays * p.LatePenaltyPerDay)) / 1000;
            if (repeat) y = y * (1000 - p.RepeatPenalty) / 1000;
            return y;
        }

        private static int Cap1000(long value)
        {
            return value > 1000 ? 1000 : (int)value;
        }

        private void Lose(int i)
        {
            _lastCrop[i] = _crop[i];
            _stage[i] = Idle;
            _crop[i] = NoCrop;
            _growth[i] = 0;
            _ripeDays[i] = 0;
            _droughtDays[i] = 0;
            _floodDays[i] = 0;
            _repeat[i] = 0;
            _cropsLost++;
        }

        /// <summary>
        /// 结算一个游戏日。fertility / moisture / depthMm 是每块田所在格今天的土地肥力、湿度与水深（长度等于田数）；
        /// labor 是每个聚落今天的劳动池（长度等于 LaborPools，现在为 1），收获与播种会扣减它，剩余的由调用方交给生产系统。
        /// </summary>
        public void StepDay(int globalDay, int temperature01C, int[] fertility, int[] moisture, int[] depthMm, int[] labor, ResourceModel resources)
        {
            if (globalDay < 0) throw new ArgumentOutOfRangeException("globalDay");
            int n = _cell.Length;
            if (fertility == null || moisture == null || depthMm == null || fertility.Length != n || moisture.Length != n || depthMm.Length != n)
                throw new ArgumentException("每块田都需要肥力、湿度与水深");
            if (labor == null || labor.Length != LaborPoolCount) throw new ArgumentException("劳动池数组长度必须等于聚落数");
            if (resources == null) throw new ArgumentNullException("resources");
            int doy = globalDay % DaysPerYear;

            for (int i = 0; i < n; i++)
            {
                if (_stage[i] == Idle)
                {
                    _rest[i] += _p.IdleRecoveryPerDay;
                    if (_rest[i] > 1000) _rest[i] = 1000;
                }
                else if (_stage[i] == Growing)
                {
                    int c = _crop[i];
                    if (temperature01C < _p.FrostKill01C[c] || depthMm[i] >= _p.FloodKillDepthMm[c]) { Lose(i); continue; }
                    if (temperature01C >= _p.MinGrowTemp01C[c]) _growth[i]++;
                    if (moisture[i] < _p.DryMoisture) _droughtDays[i]++;
                    if (depthMm[i] > 0) _floodDays[i]++;
                    if (_growth[i] >= _p.GrowthDays[c]) { _stage[i] = Ripe; _ripeDays[i] = 0; }
                }
                else
                {
                    if (depthMm[i] >= _p.FloodKillDepthMm[_crop[i]]) { Lose(i); continue; }
                    _ripeDays[i]++;
                    if (_ripeDays[i] > _p.MaxRipeWaitDays) Lose(i);
                }
            }

            // 收获顺序：等得越久越先收（减少超期损失），同等待天数按田编号；确定性插入排序，田数不超过 64
            int[] order = new int[n];
            int ripeCount = 0;
            for (int i = 0; i < n; i++)
            {
                if (_stage[i] != Ripe) continue;
                int k = ripeCount++;
                while (k > 0 && _ripeDays[order[k - 1]] < _ripeDays[i]) { order[k] = order[k - 1]; k--; }
                order[k] = i;
            }
            for (int oi = 0; oi < ripeCount; oi++)
            {
                int i = order[oi];
                if (labor[_owner[i]] < 1) continue; // 以后多聚落时各池独立，所以不用 break
                labor[_owner[i]]--;
                int c = _crop[i];
                long yield = YieldOf(_p, c, fertility[i], _rest[i], _droughtDays[i], _floodDays[i], _ripeDays[i], _repeat[i] == 1);
                long seedBack = yield * _p.SeedSharePermille[c] / 1000;
                resources.Produce(ResourceKind.Seed, seedBack, FlowCause.InHarvest, _cell[i]);
                resources.Produce(ResourceKind.Food, yield - seedBack, FlowCause.InHarvest, _cell[i]);
                _rest[i] -= _p.DepletionPermille[c];
                if (_rest[i] < 0) _rest[i] = 0;
                if (_rest[i] > 1000) _rest[i] = 1000;
                _lastYield[i] = yield;
                _lastCrop[i] = c;
                _stage[i] = Idle;
                _crop[i] = NoCrop;
                _growth[i] = 0;
                _ripeDays[i] = 0;
                _droughtDays[i] = 0;
                _floodDays[i] = 0;
                _repeat[i] = 0;
                _harvests++;
            }

            for (int i = 0; i < n; i++)
            {
                if (_stage[i] != Idle || labor[_owner[i]] < 1) continue;
                if (depthMm[i] > 0 || _rest[i] < _p.MinSowRest) continue;
                int choice = NoCrop;
                for (int pass = 0; pass < 2 && choice == NoCrop; pass++)
                {
                    for (int c = 0; c < AgricultureParams.CropCount; c++)
                    {
                        if (!InSowWindow(c, doy)) continue;
                        if (pass == 0 && c == _lastCrop[i]) continue;
                        if (resources.Stock(ResourceKind.Seed) < _p.SeedPerField[c]) continue;
                        choice = c;
                        break;
                    }
                }
                if (choice == NoCrop) continue;
                resources.TryTake(ResourceKind.Seed, _p.SeedPerField[choice], FlowCause.OutSow, _cell[i]);
                labor[_owner[i]]--;
                _repeat[i] = _lastCrop[i] == choice ? 1 : 0;
                _stage[i] = Growing;
                _crop[i] = choice;
                _growth[i] = 0;
                _ripeDays[i] = 0;
                _droughtDays[i] = 0;
                _floodDays[i] = 0;
            }
            _processedDays++;
        }

        /// <summary>一天的进食：从食物库按需求取，返回满足度（0 到 1000，需求为 0 记 1000）。</summary>
        public int EatDay(long demand, ResourceModel resources)
        {
            if (demand < 0) throw new ArgumentOutOfRangeException("demand");
            if (resources == null) throw new ArgumentNullException("resources");
            int satisfaction;
            if (demand == 0) satisfaction = 1000;
            else
            {
                long eaten;
                if (resources.KindCount > ResourceKind.Count)
                {
                    // 扩展模式：先吃新鲜食物（容易坏），不够再吃保存食物；缺口记为食物短缺
                    eaten = resources.TakeUpTo(ResourceKind.Food, demand, FlowCause.OutEat, false);
                    if (eaten < demand) eaten += resources.TakeUpTo(ResourceKind.Preserved, demand - eaten, FlowCause.OutEat, false);
                    resources.RecordShortage(ResourceKind.Food, demand - eaten);
                }
                else
                {
                    eaten = resources.TakeUpTo(ResourceKind.Food, demand, FlowCause.OutEat);
                }
                satisfaction = (int)(eaten * 1000 / demand);
            }
            if (satisfaction < 1000) _deficitDays++;
            _lastFoodPermille = satisfaction;
            return satisfaction;
        }

        /// <summary>
        /// 分家户进食（有位置信息时使用）：家户按编号从小到大，各自从离住所最近的容器取，先新鲜食物后保存食物；
        /// 缺口合计记为食物短缺，满足度按全聚落合计。只用于扩展模式。
        /// </summary>
        public int EatDayAt(long[] demandByHousehold, int[] homeCells, ResourceModel resources)
        {
            if (demandByHousehold == null) throw new ArgumentNullException("demandByHousehold");
            if (homeCells == null || homeCells.Length != demandByHousehold.Length) throw new ArgumentException("每个家户需要一个住所格");
            if (resources == null) throw new ArgumentNullException("resources");
            if (resources.KindCount <= ResourceKind.Count) throw new InvalidOperationException("分家户进食只用于扩展模式");
            long demand = 0;
            long eaten = 0;
            for (int h = 0; h < demandByHousehold.Length; h++)
            {
                long d = demandByHousehold[h];
                if (d < 0) throw new ArgumentOutOfRangeException("demandByHousehold");
                demand += d;
                long got = resources.TakeUpTo(ResourceKind.Food, d, FlowCause.OutEat, false, homeCells[h]);
                if (got < d) got += resources.TakeUpTo(ResourceKind.Preserved, d - got, FlowCause.OutEat, false, homeCells[h]);
                eaten += got;
            }
            int satisfaction;
            if (demand == 0) satisfaction = 1000;
            else
            {
                resources.RecordShortage(ResourceKind.Food, demand - eaten);
                satisfaction = (int)(eaten * 1000 / demand);
            }
            if (satisfaction < 1000) _deficitDays++;
            _lastFoodPermille = satisfaction;
            return satisfaction;
        }

        public ulong Digest()
        {
            HashSerializer hasher = new HashSerializer();
            Serialize(hasher);
            return hasher.Hash;
        }

        /// <summary>对称序列化。读模式下校验田的位置与归属等于构造值、各状态取值与阶段一致，通过后才替换。</summary>
        public void Serialize(ISerializer s)
        {
            int n = _cell.Length;
            int fields = n;
            s.Serialize(ref fields);
            bool reading = s.IsReading;
            if (reading && fields != n) throw new InvalidDataException("农田数量与存档不一致: " + fields);
            int processed = _processedDays;
            int harvests = _harvests;
            int lost = _cropsLost;
            int deficit = _deficitDays;
            int lastFood = _lastFoodPermille;
            s.Serialize(ref processed);
            s.Serialize(ref harvests);
            s.Serialize(ref lost);
            s.Serialize(ref deficit);
            s.Serialize(ref lastFood);
            if (reading)
            {
                if (processed < 0 || harvests < 0 || lost < 0 || deficit < 0) throw new InvalidDataException("农业计数非法");
                if (lastFood < -1 || lastFood > 1000) throw new InvalidDataException("进食满足度非法: " + lastFood);
                if (processed == 0 && lastFood != -1) throw new InvalidDataException("未处理任何一天却有进食记录");
            }
            int[] stage = reading ? new int[n] : _stage;
            int[] crop = reading ? new int[n] : _crop;
            int[] growth = reading ? new int[n] : _growth;
            int[] ripe = reading ? new int[n] : _ripeDays;
            int[] drought = reading ? new int[n] : _droughtDays;
            int[] flood = reading ? new int[n] : _floodDays;
            int[] rest = reading ? new int[n] : _rest;
            int[] lastCrop = reading ? new int[n] : _lastCrop;
            int[] repeat = reading ? new int[n] : _repeat;
            long[] lastYield = reading ? new long[n] : _lastYield;
            for (int i = 0; i < n; i++)
            {
                int cell = _cell[i];
                int owner = _owner[i];
                s.Serialize(ref cell);
                s.Serialize(ref owner);
                s.Serialize(ref stage[i]);
                s.Serialize(ref crop[i]);
                s.Serialize(ref growth[i]);
                s.Serialize(ref ripe[i]);
                s.Serialize(ref drought[i]);
                s.Serialize(ref flood[i]);
                s.Serialize(ref rest[i]);
                s.Serialize(ref lastCrop[i]);
                s.Serialize(ref repeat[i]);
                s.Serialize(ref lastYield[i]);
                if (!reading) continue;
                if (cell != _cell[i] || owner != _owner[i]) throw new InvalidDataException("田的位置或归属与确定性规则不一致: 田 " + i);
                if (stage[i] < Idle || stage[i] > Ripe) throw new InvalidDataException("田的阶段非法: 田 " + i);
                if (crop[i] < NoCrop || crop[i] >= AgricultureParams.CropCount || lastCrop[i] < NoCrop || lastCrop[i] >= AgricultureParams.CropCount)
                    throw new InvalidDataException("作物编号非法: 田 " + i);
                if ((stage[i] == Idle) != (crop[i] == NoCrop)) throw new InvalidDataException("阶段与作物不一致: 田 " + i);
                if (rest[i] < 0 || rest[i] > 1000) throw new InvalidDataException("地力非法: 田 " + i);
                if (growth[i] < 0 || ripe[i] < 0 || drought[i] < 0 || flood[i] < 0 || lastYield[i] < 0) throw new InvalidDataException("田的计数非法: 田 " + i);
                if (repeat[i] != 0 && repeat[i] != 1) throw new InvalidDataException("连作标记非法: 田 " + i);
                if (stage[i] == Idle && (growth[i] != 0 || ripe[i] != 0 || drought[i] != 0 || flood[i] != 0)) throw new InvalidDataException("空闲田带有生长状态: 田 " + i);
                if (stage[i] == Growing && (growth[i] >= _p.GrowthDays[crop[i]] || ripe[i] != 0)) throw new InvalidDataException("生长中的田进度非法: 田 " + i);
                if (stage[i] == Ripe && (growth[i] < _p.GrowthDays[crop[i]] || ripe[i] > _p.MaxRipeWaitDays)) throw new InvalidDataException("成熟田状态非法: 田 " + i);
            }
            if (!reading) return;
            _processedDays = processed;
            _harvests = harvests;
            _cropsLost = lost;
            _deficitDays = deficit;
            _lastFoodPermille = lastFood;
            _stage = stage;
            _crop = crop;
            _growth = growth;
            _ripeDays = ripe;
            _droughtDays = drought;
            _floodDays = flood;
            _rest = rest;
            _lastCrop = lastCrop;
            _repeat = repeat;
            _lastYield = lastYield;
        }
    }
}
