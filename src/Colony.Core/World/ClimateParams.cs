using System;
using Colony.Core.Kernel;

namespace Colony.Core.World
{
    /// <summary>
    /// 气候参数（只含数据，不含 JSON 依赖）。字段与 climate.json 的 calendar / temperature / tendency / precipitation 四段一一对应。
    /// forecast 与 signs 两段属于后续阶段，S2b 不解析。气温单位 0.1 ℃，降水单位 0.1 mm，比例 permille。
    /// </summary>
    public sealed class ClimateParams
    {
        public const int Months = 12;

        // calendar
        public int DaysPerYear;
        public int SpinupYears;

        // temperature
        public int[] MonthlyMean01C;
        public int TempNoisePeriodDays;
        public int[] TempNoiseAmp01C;

        // tendency
        public int WarmRange01C;
        public int WetRangePermille;
        public int ShapeRolls;
        public int ExtremeFractionPermille;
        public int MaxConsecutiveExtreme;

        // precipitation
        public int PrecipNoisePeriodDays;
        public int DailyJitterWeight;
        public int[] WetThresholdPermille;
        public int AmountDivisor;
        public int WetShiftDivisor;

        /// <summary>
        /// 只拒绝会导致崩溃、越界或产生负降水的取值。
        /// 参考实现把一年固定为 12 个月 × 30 天、预热年固定为 1 年，所以 days_per_year 与 spinup_years
        /// 只接受参考实现真正支持的取值（Model limitation：这两个参数在参考实现里存在但没有被使用）。
        /// </summary>
        public void Validate()
        {
            if (DaysPerYear != ClimateModel.DaysPerYear)
                throw new ArgumentException("days_per_year 必须是 " + ClimateModel.DaysPerYear + "：气候模型固定为 12 个月 × 30 天");
            if (SpinupYears != 1)
                throw new ArgumentException("spinup_years 必须是 1：参考实现固定使用 1 个预热年");
            RequireMonths(MonthlyMean01C, "monthly_mean_01c");
            RequireMonths(TempNoiseAmp01C, "noise_amp_01c");
            RequireMonths(WetThresholdPermille, "wet_threshold_permille");
            for (int i = 0; i < Months; i++)
            {
                if (MonthlyMean01C[i] <= -1000)
                    throw new ArgumentException("monthly_mean_01c 必须大于 -1000");
            }
            if (TempNoisePeriodDays < 1 || PrecipNoisePeriodDays < 1)
                throw new ArgumentException("噪声周期必须 >= 1");
            if (WarmRange01C < 0 || WetRangePermille < 0)
                throw new ArgumentException("倾向幅度必须 >= 0");
            if (WetRangePermille > 1000)
                throw new ArgumentException("wet_range_permille 不得超过 1000，否则降水量会变成负数");
            if (ShapeRolls < 1)
                throw new ArgumentException("shape_rolls 必须 >= 1");
            if (ExtremeFractionPermille < 0 || MaxConsecutiveExtreme < 0)
                throw new ArgumentException("极端年参数必须 >= 0");
            if (DailyJitterWeight < 0)
                throw new ArgumentException("daily_jitter_weight 必须 >= 0");
            if (AmountDivisor < 1 || WetShiftDivisor < 1)
                throw new ArgumentException("除数必须 >= 1");
        }

        private static void RequireMonths(int[] values, string name)
        {
            if (values == null || values.Length != Months)
                throw new ArgumentException(name + " 必须有 12 个值");
        }

        /// <summary>
        /// 全部气候参数的指纹（FNV-1a 64，顺序固定）。存档写入它，读档时校验：
        /// 用不同气候参数的世界去读档会被拒绝，而不是悄悄得到另一套天气。
        /// </summary>
        public ulong Fingerprint()
        {
            HashSerializer h = new HashSerializer();
            int v = DaysPerYear; h.Serialize(ref v);
            v = SpinupYears; h.Serialize(ref v);
            int[] a = MonthlyMean01C; h.Serialize(ref a);
            v = TempNoisePeriodDays; h.Serialize(ref v);
            a = TempNoiseAmp01C; h.Serialize(ref a);
            v = WarmRange01C; h.Serialize(ref v);
            v = WetRangePermille; h.Serialize(ref v);
            v = ShapeRolls; h.Serialize(ref v);
            v = ExtremeFractionPermille; h.Serialize(ref v);
            v = MaxConsecutiveExtreme; h.Serialize(ref v);
            v = PrecipNoisePeriodDays; h.Serialize(ref v);
            v = DailyJitterWeight; h.Serialize(ref v);
            a = WetThresholdPermille; h.Serialize(ref a);
            v = AmountDivisor; h.Serialize(ref v);
            v = WetShiftDivisor; h.Serialize(ref v);
            return h.Hash;
        }
    }
}
