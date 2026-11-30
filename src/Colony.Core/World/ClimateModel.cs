using System;
using System.Collections.Generic;
using Colony.Core.Kernel;

namespace Colony.Core.World
{
    /// <summary>某一天的天气。Warm01C / WetPermille 是该日所在年份的年度倾向。</summary>
    public struct DayWeather
    {
        public readonly int GlobalDay;
        public readonly int Year;
        public readonly int DayOfYear;
        public readonly int Warm01C;
        public readonly int WetPermille;
        public readonly int Temperature01C;
        public readonly int Rain01mm;

        public DayWeather(int globalDay, int year, int dayOfYear, int warm01C, int wetPermille, int temperature01C, int rain01mm)
        {
            GlobalDay = globalDay;
            Year = year;
            DayOfYear = dayOfYear;
            Warm01C = warm01C;
            WetPermille = wetPermille;
            Temperature01C = temperature01C;
            Rain01mm = rain01mm;
        }
    }

    /// <summary>
    /// 气候模型：年度倾向加每日气温与降水。纯函数：结果只由 (种子, 参数, 全局日序号) 决定，与玩家行为、TicksPerDay、调用顺序无关。
    /// 全局日序号 g = 年序号 * 360 + 年内第几天；年序号 0 是预热年，游戏第 1 年从 g = 360 开始（ADR-0008）。
    /// 全部整数运算：C# 的整数除法向零截断，等同参考实现里的 tdiv；其余被除数均非负。
    /// 本实现忠实对应 tools/m1_ref.py 的 tendency_all 与 make_weather，两者之间的任何差异都是 bug。
    /// 实例内只有「年度倾向缓存」：它是派生量（可由种子与参数重建），不存档。
    /// </summary>
    public sealed class ClimateModel
    {
        public const int DaysPerYear = 360;
        public const int DaysPerMonth = 30;

        // 与参考实现一致的随机键
        private const int WarmRollKeyOffset = 10;
        private const int JitterSalt = 99;

        private readonly ulong _seed;
        private readonly ClimateParams _p;
        private readonly int _extremeWet;
        private readonly int _extremeWarm;

        private readonly List<int> _warm = new List<int>();
        private readonly List<int> _wet = new List<int>();
        private int _wetPositiveRun;
        private int _wetNegativeRun;
        private int _warmPositiveRun;
        private int _warmNegativeRun;

        public ClimateModel(ulong seed, ClimateParams parameters)
        {
            if (parameters == null) throw new ArgumentNullException("parameters");
            parameters.Validate();
            _seed = seed;
            _p = parameters;
            _extremeWet = _p.WetRangePermille * _p.ExtremeFractionPermille / 1000;
            _extremeWarm = _p.WarmRange01C * _p.ExtremeFractionPermille / 1000;
        }

        public ulong Seed { get { return _seed; } }

        /// <summary>某一年的年度倾向。倾向按年份顺序生成（「不连续极端年」规则依赖上一年），结果缓存。</summary>
        public void Tendency(int year, out int warm01C, out int wetPermille)
        {
            if (year < 0) throw new ArgumentOutOfRangeException("year");
            while (_warm.Count <= year) ComputeNextYear();
            warm01C = _warm[year];
            wetPermille = _wet[year];
        }

        private void ComputeNextYear()
        {
            int y = _warm.Count;
            int n = _p.ShapeRolls;

            int wetSum = 0;
            for (int i = 0; i < n; i++) wetSum += Rng.Roll(_seed, RngDomain.Tend, y, i, 2 * _p.WetRangePermille + 1);
            int wet = wetSum / n - _p.WetRangePermille;

            int warmSum = 0;
            for (int i = 0; i < n; i++) warmSum += Rng.Roll(_seed, RngDomain.Tend, y, WarmRollKeyOffset + i, 2 * _p.WarmRange01C + 1);
            int warm = warmSum / n - _p.WarmRange01C;

            wet = CapStreak(wet, _extremeWet, ref _wetPositiveRun, ref _wetNegativeRun);
            warm = CapStreak(warm, _extremeWarm, ref _warmPositiveRun, ref _warmNegativeRun);

            _wet.Add(wet);
            _warm.Add(warm);
        }

        /// <summary>同方向的极端年最多连续 MaxConsecutiveExtreme 年：超过就把倾向压到极端门槛以内一格。</summary>
        private int CapStreak(int v, int extreme, ref int positiveRun, ref int negativeRun)
        {
            if (v >= extreme && positiveRun >= _p.MaxConsecutiveExtreme) v = extreme - 1;
            if (v <= -extreme && negativeRun >= _p.MaxConsecutiveExtreme) v = -extreme + 1;
            positiveRun = v >= extreme ? positiveRun + 1 : 0;
            negativeRun = v <= -extreme ? negativeRun + 1 : 0;
            return v;
        }

        /// <summary>全局日序号 g 的天气（g >= 0，包含预热年）。</summary>
        public DayWeather Weather(int globalDay)
        {
            if (globalDay < 0) throw new ArgumentOutOfRangeException("globalDay");
            int year = globalDay / DaysPerYear;
            int doy = globalDay % DaysPerYear;
            int warm;
            int wet;
            Tendency(year, out warm, out wet);

            // 气温：月均温在月中锚点之间线性插值（跨年首尾相接）+ 年度温暖倾向 + 5 天平滑噪声
            int month = doy / DaysPerMonth;
            int u = doy + 345;
            int lo = (u / DaysPerMonth) % ClimateParams.Months;
            int frac = u % DaysPerMonth;
            int hi = (lo + 1) % ClimateParams.Months;
            int baseTemp = ((_p.MonthlyMean01C[lo] + 1000) * (DaysPerMonth - frac) + (_p.MonthlyMean01C[hi] + 1000) * frac) / DaysPerMonth - 1000;
            int noise = KeyedNoise.Smooth(_seed, RngDomain.Temp, globalDay, _p.TempNoisePeriodDays, 0) - 500;
            int temp = baseTemp + warm + noise * _p.TempNoiseAmp01C[month] / 500;

            // 降水：平滑噪声加每日抖动超过阈值后，按超出量的平方计量；湿度倾向同时移动阈值并缩放总量
            int smooth = KeyedNoise.Smooth(_seed, RngDomain.Precip, globalDay, _p.PrecipNoisePeriodDays, 0);
            int jitter = KeyedNoise.Lat(_seed, RngDomain.Precip, globalDay, JitterSalt);
            int level = (smooth * 3 + jitter * _p.DailyJitterWeight) / (3 + _p.DailyJitterWeight);
            int threshold = _p.WetThresholdPermille[month] - wet / _p.WetShiftDivisor;
            int rain = 0;
            if (level > threshold)
            {
                int excess = level - threshold;
                long amount = (long)excess * excess / _p.AmountDivisor;
                rain = (int)(amount * (1000 + wet) / 1000);
            }
            return new DayWeather(globalDay, year, doy, warm, wet, temp, rain);
        }

        /// <summary>
        /// 气候摘要（FNV-1a 64）：对年 0 到 years 的每一年，先写 (温暖倾向, 湿度倾向)，再逐日写 (气温, 降水)。
        /// 字节布局与参考实现的 climate_digest 一致。
        /// </summary>
        public ulong Digest(int years)
        {
            HashSerializer hasher = new HashSerializer();
            for (int y = 0; y <= years; y++)
            {
                int warm;
                int wet;
                Tendency(y, out warm, out wet);
                hasher.Serialize(ref warm);
                hasher.Serialize(ref wet);
                for (int doy = 0; doy < DaysPerYear; doy++)
                {
                    DayWeather w = Weather(y * DaysPerYear + doy);
                    int t = w.Temperature01C;
                    int r = w.Rain01mm;
                    hasher.Serialize(ref t);
                    hasher.Serialize(ref r);
                }
            }
            return hasher.Hash;
        }
    }
}
