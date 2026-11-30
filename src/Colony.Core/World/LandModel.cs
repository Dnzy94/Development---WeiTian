using System;
using System.Collections.Generic;
using System.IO;
using Colony.Core.Kernel;

namespace Colony.Core.World
{
    /// <summary>土地标签的种类（后果的「地层」记号）。</summary>
    public static class LandTagKind
    {
        public const int Flooded = 1;
        public const int Silt = 2;
        public const int Scour = 3;
    }

    /// <summary>
    /// 一格土地上的一条标签。Day 是全局日序号（不是 tick）；换算成游戏 tick：(Day - 360) * TicksPerDay。
    /// 与夹具、参考实现一致，且与 TicksPerDay 无关。
    /// </summary>
    public struct LandTag
    {
        public readonly int Kind;
        public readonly int Day;
        public readonly int StrengthMm;

        public LandTag(int kind, int day, int strengthMm)
        {
            Kind = kind;
            Day = day;
            StrengthMm = strengthMm;
        }
    }

    /// <summary>淹水过程结束（该格从有水变无水）时的一次结算：记录后果前后的肥力与植被。</summary>
    public struct LandSettlement
    {
        public readonly int Day;
        public readonly int Cell;
        public readonly int MaxDepthMm;
        public readonly int WetDays;
        public readonly bool NearChannel;
        /// <summary>0 = 只记 FLOODED；2 = 淤积；3 = 冲刷。</summary>
        public readonly int Outcome;
        public readonly int FertilityBefore;
        public readonly int FertilityAfter;
        public readonly int VegetationBefore;
        public readonly int VegetationAfter;

        public LandSettlement(int day, int cell, int maxDepthMm, int wetDays, bool nearChannel, int outcome,
            int fertilityBefore, int fertilityAfter, int vegetationBefore, int vegetationAfter)
        {
            Day = day;
            Cell = cell;
            MaxDepthMm = maxDepthMm;
            WetDays = wetDays;
            NearChannel = nearChannel;
            Outcome = outcome;
            FertilityBefore = fertilityBefore;
            FertilityAfter = fertilityAfter;
            VegetationBefore = vegetationBefore;
            VegetationAfter = vegetationAfter;
        }
    }

    /// <summary>
    /// 土地模型：每格的肥力、湿度、植被，以及洪水留下的后果标签。
    /// 每天：登记有水的格（湿度立即饱和）；水退后（某格从有水变无水）结算这次淹水过程的后果；
    /// 每月最后一天：按当月降水与蒸散更新湿度，植被向目标靠拢。
    /// 本阶段忠实移植参考实现 tools/m1_ref.py 的 Land，不是把当前规则永久锁定为最终游戏设计：
    /// SCOUR 极少发生、SILT 几乎总是增肥、湿度与植被仍是占位——见 ADR-0011。
    /// 结算顺序：参考实现按字典插入顺序结算，这只是实现细节（各格互相独立）；这里按格下标升序，结果相同。
    /// </summary>
    public sealed class LandModel
    {
        // 参考实现里硬编码的初始化常量（没有放进参数文件；Model limitation，见 ADR-0016）
        private const int FertilityNoisePeriod = 4;
        private const int InitialMoistureBase = 700;
        private const int InitialMoistureDrainFactor = 400;

        private readonly LandParams _p;
        private readonly TerrainData _terrain;
        private readonly int _cells;
        private readonly int[] _drain;

        private int[] _fertility;
        private int[] _moisture;
        private int[] _vegetation;

        // 进行中的淹水过程：最大水深与已持续天数（0 天 = 没有进行中的过程）
        private int[] _eventMaxDepth;
        private int[] _eventDays;

        // 标签：每格最多 MaxTagsPerCell 条，最旧的先被挤掉
        private readonly int[] _tagCount;
        private readonly int[] _tagKind;
        private readonly int[] _tagDay;
        private readonly int[] _tagStrength;

        // 本月累计的降水与蒸散（0.1 mm）
        private long _monthRain;
        private long _monthEt;

        // 最近一次 StepDay 产生的结算（每次 StepDay 开始时清空）
        private readonly List<LandSettlement> _settlements = new List<LandSettlement>();

        public LandModel(ulong seed, LandParams parameters, TerrainData terrain)
        {
            if (parameters == null) throw new ArgumentNullException("parameters");
            if (terrain == null) throw new ArgumentNullException("terrain");
            parameters.Validate();
            _p = parameters;
            _terrain = terrain;
            _cells = terrain.Width * terrain.Height;

            _fertility = new int[_cells];
            _moisture = new int[_cells];
            _vegetation = new int[_cells];
            _drain = new int[_cells];
            _eventMaxDepth = new int[_cells];
            _eventDays = new int[_cells];
            _tagCount = new int[_cells];
            _tagKind = new int[_cells * _p.MaxTagsPerCell];
            _tagDay = new int[_cells * _p.MaxTagsPerCell];
            _tagStrength = new int[_cells * _p.MaxTagsPerCell];

            for (int y = 0; y < terrain.Height; y++)
            {
                for (int x = 0; x < terrain.Width; x++)
                {
                    int c = y * terrain.Width + x;
                    _drain[c] = _p.DrainageBySoilPermille[terrain.Soil[c]];
                    int n = KeyedNoise.Smooth2(seed, RngDomain.Land, x, y, FertilityNoisePeriod, 0) * _p.NoiseRange / 1000;
                    int f = _p.BaseBySoil[terrain.Soil[c]] + _p.BonusByClass[terrain.Cls[c]] + n - _p.NoiseRange / 2;
                    _fertility[c] = Clamp(f);
                    _moisture[c] = InitialMoistureBase - _drain[c] * InitialMoistureDrainFactor / 1000;
                    _vegetation[c] = _p.TargetByClass[terrain.Cls[c]] * _p.SeasonFactorPermille[0] / 1000;
                }
            }
        }

        private static int Clamp(int value)
        {
            if (value < 0) return 0;
            if (value > 1000) return 1000;
            return value;
        }

        private void CheckCell(int cell)
        {
            if (cell < 0 || cell >= _cells) throw new ArgumentOutOfRangeException("cell");
        }

        public int Fertility(int cell) { CheckCell(cell); return _fertility[cell]; }
        public int Moisture(int cell) { CheckCell(cell); return _moisture[cell]; }
        public int Vegetation(int cell) { CheckCell(cell); return _vegetation[cell]; }

        public int TagCount(int cell) { CheckCell(cell); return _tagCount[cell]; }

        public LandTag TagAt(int cell, int index)
        {
            CheckCell(cell);
            if (index < 0 || index >= _tagCount[cell]) throw new ArgumentOutOfRangeException("index");
            int i = cell * _p.MaxTagsPerCell + index;
            return new LandTag(_tagKind[i], _tagDay[i], _tagStrength[i]);
        }

        /// <summary>进行中的淹水过程（该格目前有水）的最大水深与已持续天数；没有则为 0。</summary>
        public int OngoingMaxDepthMm(int cell) { CheckCell(cell); return _eventMaxDepth[cell]; }
        public int OngoingWetDays(int cell) { CheckCell(cell); return _eventDays[cell]; }

        public long MonthRain01mm { get { return _monthRain; } }
        public long MonthEt01mm { get { return _monthEt; } }

        public int SettlementCount { get { return _settlements.Count; } }

        public LandSettlement SettlementAt(int index)
        {
            if (index < 0 || index >= _settlements.Count) throw new ArgumentOutOfRangeException("index");
            return _settlements[index];
        }

        /// <summary>
        /// 推进一天（全局日序号 globalDay，该天的降水 rain01mm）。水模型必须已经推进到同一天。
        /// 顺序：登记有水格与结算 → 累计降水与蒸散 → 若是本月最后一天则做月更新（与参考实现 run_years 一致）。
        /// </summary>
        public void StepDay(WaterModel water, int globalDay, int rain01mm)
        {
            if (water == null) throw new ArgumentNullException("water");
            _settlements.Clear();
            DayUpdate(water, globalDay);
            _monthRain += rain01mm;
            _monthEt += water.LastEt01mm;
            int dayOfYear = globalDay % ClimateModel.DaysPerYear;
            if (dayOfYear % ClimateModel.DaysPerMonth == ClimateModel.DaysPerMonth - 1)
            {
                MonthUpdate(dayOfYear / ClimateModel.DaysPerMonth);
                _monthRain = 0;
                _monthEt = 0;
            }
        }

        private void DayUpdate(WaterModel water, int globalDay)
        {
            int saturation = _p.FloodSaturation;
            for (int c = 0; c < _cells; c++)
            {
                int depth = water.DepthMm(c);
                if (depth <= 0) continue;
                if (_eventDays[c] == 0)
                {
                    _eventMaxDepth[c] = depth;
                    _eventDays[c] = 1;
                }
                else
                {
                    if (depth > _eventMaxDepth[c]) _eventMaxDepth[c] = depth;
                    _eventDays[c]++;
                }
                _moisture[c] = saturation;
            }

            for (int c = 0; c < _cells; c++)
            {
                if (_eventDays[c] > 0 && water.DepthMm(c) == 0) Settle(c, globalDay);
            }
        }

        private void Settle(int c, int globalDay)
        {
            int maxDepth = _eventMaxDepth[c];
            int days = _eventDays[c];
            _eventMaxDepth[c] = 0;
            _eventDays[c] = 0;

            bool near = _terrain.Dlat[c] <= _p.ScourNearChannelCells;
            int fertilityBefore = _fertility[c];
            int vegetationBefore = _vegetation[c];
            AddTag(c, LandTagKind.Flooded, globalDay, maxDepth);
            int outcome = 0;
            if (maxDepth >= _p.ScourDepthMm && near)
            {
                _fertility[c] = Clamp(_fertility[c] - _p.ScourLoss);
                AddTag(c, LandTagKind.Scour, globalDay, maxDepth);
                outcome = LandTagKind.Scour;
            }
            else if (maxDepth <= _p.SiltMaxDepthMm)
            {
                _fertility[c] = Clamp(_fertility[c] + _p.SiltGain);
                AddTag(c, LandTagKind.Silt, globalDay, maxDepth);
                outcome = LandTagKind.Silt;
            }
            if (days >= _p.VegDamageDays) _vegetation[c] = Clamp(_vegetation[c] - _p.VegDamage);
            _settlements.Add(new LandSettlement(globalDay, c, maxDepth, days, near, outcome,
                fertilityBefore, _fertility[c], vegetationBefore, _vegetation[c]));
        }

        private void AddTag(int c, int kind, int day, int strength)
        {
            int max = _p.MaxTagsPerCell;
            int start = c * max;
            int n = _tagCount[c];
            if (n >= max)
            {
                for (int i = 1; i < n; i++)
                {
                    _tagKind[start + i - 1] = _tagKind[start + i];
                    _tagDay[start + i - 1] = _tagDay[start + i];
                    _tagStrength[start + i - 1] = _tagStrength[start + i];
                }
                n--;
            }
            _tagKind[start + n] = kind;
            _tagDay[start + n] = day;
            _tagStrength[start + n] = strength;
            _tagCount[c] = n + 1;
        }

        private void MonthUpdate(int month)
        {
            long gain = _monthRain / _p.RainGainDivisor;
            long loss = _monthEt / _p.EtLossDivisor;
            int seasonFactor = _p.SeasonFactorPermille[month];
            int rate = _p.ApproachPermille;
            for (int c = 0; c < _cells; c++)
            {
                long leak = (long)_moisture[c] * _drain[c] * _p.LeakPermilleOfDrainage / 1000000;
                long m = _moisture[c] + gain - loss - leak;
                _moisture[c] = m < 0 ? 0 : (m > 1000 ? 1000 : (int)m);

                int target = _p.TargetByClass[_terrain.Cls[c]] * seasonFactor / 1000 * (500 + _moisture[c] / 2) / 1000;
                int v = _vegetation[c];
                if (target > v) v += (target - v) * rate / 1000;
                else v -= (v - target) * rate / 1000;
                _vegetation[c] = v;
            }
        }

        /// <summary>土地摘要（FNV-1a 64）：逐格写 (肥力, 湿度, 植被, 标签数, 每条标签的 (种类, 日, 强度))。字节布局与参考实现的 land_digest 一致。</summary>
        public ulong Digest()
        {
            HashSerializer hasher = new HashSerializer();
            for (int c = 0; c < _cells; c++)
            {
                int v = _fertility[c];
                hasher.Serialize(ref v);
                v = _moisture[c];
                hasher.Serialize(ref v);
                v = _vegetation[c];
                hasher.Serialize(ref v);
                int n = _tagCount[c];
                hasher.Serialize(ref n);
                for (int i = 0; i < n; i++)
                {
                    int k = _tagKind[c * _p.MaxTagsPerCell + i];
                    int d = _tagDay[c * _p.MaxTagsPerCell + i];
                    int s = _tagStrength[c * _p.MaxTagsPerCell + i];
                    hasher.Serialize(ref k);
                    hasher.Serialize(ref d);
                    hasher.Serialize(ref s);
                }
            }
            return hasher.Hash;
        }

        /// <summary>对称序列化全部土地状态。读模式下校验长度、取值范围与标签合法性，并整体替换当前状态。</summary>
        public void Serialize(ISerializer s)
        {
            s.Serialize(ref _fertility);
            s.Serialize(ref _moisture);
            s.Serialize(ref _vegetation);
            s.Serialize(ref _eventMaxDepth);
            s.Serialize(ref _eventDays);
            s.Serialize(ref _monthRain);
            s.Serialize(ref _monthEt);

            if (s.IsReading)
            {
                RequireArray(_fertility, "肥力");
                RequireArray(_moisture, "湿度");
                RequireArray(_vegetation, "植被");
                RequireArray(_eventMaxDepth, "进行中淹水的最大水深");
                RequireArray(_eventDays, "进行中淹水的天数");
                for (int c = 0; c < _cells; c++)
                {
                    if (_fertility[c] < 0 || _fertility[c] > 1000 || _moisture[c] < 0 || _moisture[c] > 1000 || _vegetation[c] < 0 || _vegetation[c] > 1000)
                        throw new InvalidDataException("土地数值超出 0 到 1000: 格 " + c);
                    if (_eventMaxDepth[c] < 0 || _eventDays[c] < 0 || (_eventDays[c] > 0) != (_eventMaxDepth[c] > 0))
                        throw new InvalidDataException("进行中的淹水过程不合法: 格 " + c);
                }
                if (_monthRain < 0 || _monthEt < 0) throw new InvalidDataException("月累计降水或蒸散为负");
            }

            int max = _p.MaxTagsPerCell;
            for (int c = 0; c < _cells; c++)
            {
                int n = _tagCount[c];
                s.Serialize(ref n);
                if (s.IsReading)
                {
                    if (n < 0 || n > max) throw new InvalidDataException("标签数量非法: 格 " + c + "，数量 " + n);
                    _tagCount[c] = n;
                }
                for (int i = 0; i < n; i++)
                {
                    int index = c * max + i;
                    int kind = _tagKind[index];
                    int day = _tagDay[index];
                    int strength = _tagStrength[index];
                    s.Serialize(ref kind);
                    s.Serialize(ref day);
                    s.Serialize(ref strength);
                    if (s.IsReading)
                    {
                        if (kind < LandTagKind.Flooded || kind > LandTagKind.Scour) throw new InvalidDataException("标签种类非法: " + kind);
                        if (day < 0 || strength < 0) throw new InvalidDataException("标签的日或强度为负");
                        _tagKind[index] = kind;
                        _tagDay[index] = day;
                        _tagStrength[index] = strength;
                    }
                }
            }

            int count = _settlements.Count;
            s.Serialize(ref count);
            if (s.IsReading)
            {
                if (count < 0 || count > _cells) throw new InvalidDataException("结算数量非法: " + count);
                _settlements.Clear();
            }
            for (int i = 0; i < count; i++)
            {
                LandSettlement item = s.IsReading ? default(LandSettlement) : _settlements[i];
                int day = item.Day;
                int cell = item.Cell;
                int maxDepth = item.MaxDepthMm;
                int wetDays = item.WetDays;
                int near = item.NearChannel ? 1 : 0;
                int outcome = item.Outcome;
                int fertilityBefore = item.FertilityBefore;
                int fertilityAfter = item.FertilityAfter;
                int vegetationBefore = item.VegetationBefore;
                int vegetationAfter = item.VegetationAfter;
                s.Serialize(ref day);
                s.Serialize(ref cell);
                s.Serialize(ref maxDepth);
                s.Serialize(ref wetDays);
                s.Serialize(ref near);
                s.Serialize(ref outcome);
                s.Serialize(ref fertilityBefore);
                s.Serialize(ref fertilityAfter);
                s.Serialize(ref vegetationBefore);
                s.Serialize(ref vegetationAfter);
                if (s.IsReading)
                {
                    if (cell < 0 || cell >= _cells || (near != 0 && near != 1) || (outcome != 0 && outcome != 2 && outcome != 3))
                        throw new InvalidDataException("结算记录非法: 第 " + i + " 条");
                    _settlements.Add(new LandSettlement(day, cell, maxDepth, wetDays, near == 1, outcome,
                        fertilityBefore, fertilityAfter, vegetationBefore, vegetationAfter));
                }
            }
        }

        private void RequireArray(int[] array, string name)
        {
            if (array == null || array.Length != _cells) throw new InvalidDataException(name + " 数组长度与地形不一致");
        }
    }
}
