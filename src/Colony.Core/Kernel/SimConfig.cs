using System;

namespace Colony.Core.Kernel
{
    /// <summary>
    /// 日历结构参数（模拟层）。全部是数据，不是常量；由 content/sim.json 提供。
    /// 注意：「每年多少真实秒」属于节奏（Pacing），不在这里，见 Colony.IO.PacingProfile。
    /// </summary>
    public sealed class SimConfig
    {
        public int TicksPerDay = 4;
        public int DaysPerMonth = 30;
        public int MonthsPerYear = 12;

        public int TicksPerMonth { get { return TicksPerDay * DaysPerMonth; } }
        public int TicksPerYear { get { return TicksPerMonth * MonthsPerYear; } }
        public int MonthsPerSeason { get { return MonthsPerYear / 4; } }

        public SimConfig Clone()
        {
            SimConfig c = new SimConfig();
            c.TicksPerDay = TicksPerDay;
            c.DaysPerMonth = DaysPerMonth;
            c.MonthsPerYear = MonthsPerYear;
            return c;
        }

        public bool ValueEquals(SimConfig other)
        {
            return other != null
                && TicksPerDay == other.TicksPerDay
                && DaysPerMonth == other.DaysPerMonth
                && MonthsPerYear == other.MonthsPerYear;
        }

        public void Validate()
        {
            if (TicksPerDay < 1 || TicksPerDay > 24)
                throw new ArgumentException("TicksPerDay 必须在 1 到 24 之间");
            if (DaysPerMonth < 1)
                throw new ArgumentException("DaysPerMonth 必须 >= 1");
            if (MonthsPerYear < 4 || MonthsPerYear % 4 != 0)
                throw new ArgumentException("MonthsPerYear 必须是 4 的倍数且 >= 4");
        }

        public void Serialize(ISerializer s)
        {
            s.Serialize(ref TicksPerDay);
            s.Serialize(ref DaysPerMonth);
            s.Serialize(ref MonthsPerYear);
        }
    }
}
