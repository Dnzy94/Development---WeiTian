using System;

namespace Colony.Core.Kernel
{
    public enum Season
    {
        Spring = 0,
        Summer = 1,
        Autumn = 2,
        Winter = 3
    }

    /// <summary>由 tick 推导出的日历时间。年、月、日均从 1 开始，Slice 从 0 开始。</summary>
    public struct GameTime
    {
        public readonly long Tick;
        public readonly int Year;
        public readonly int MonthOfYear;
        public readonly int DayOfMonth;
        public readonly int DayOfYear;
        public readonly int Slice;
        public readonly Season Season;

        public GameTime(long tick, int year, int monthOfYear, int dayOfMonth, int dayOfYear, int slice, Season season)
        {
            Tick = tick;
            Year = year;
            MonthOfYear = monthOfYear;
            DayOfMonth = dayOfMonth;
            DayOfYear = dayOfYear;
            Slice = slice;
            Season = season;
        }

        public override string ToString()
        {
            return "Y" + Year + " M" + MonthOfYear + " D" + DayOfMonth + " s" + Slice + " " + Season;
        }
    }

    public static class Calendar
    {
        public static GameTime FromTick(SimConfig cfg, long tick)
        {
            if (cfg == null) throw new ArgumentNullException("cfg");
            if (tick < 0) throw new ArgumentOutOfRangeException("tick");

            long ticksPerYear = cfg.TicksPerYear;
            long yearIndex = tick / ticksPerYear;
            long inYear = tick % ticksPerYear;

            int dayIndexInYear = (int)(inYear / cfg.TicksPerDay);
            int slice = (int)(inYear % cfg.TicksPerDay);
            int monthIndex = dayIndexInYear / cfg.DaysPerMonth;
            int dayIndexInMonth = dayIndexInYear % cfg.DaysPerMonth;
            Season season = (Season)(monthIndex / cfg.MonthsPerSeason);

            return new GameTime(
                tick,
                (int)yearIndex + 1,
                monthIndex + 1,
                dayIndexInMonth + 1,
                dayIndexInYear + 1,
                slice,
                season);
        }
    }
}
