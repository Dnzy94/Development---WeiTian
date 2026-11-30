using System;
using Colony.Core.Kernel;
using Xunit;

namespace Colony.Tests
{
    public class CalendarTests
    {
        [Fact]
        public void DefaultConfig_HasExpectedTickCounts()
        {
            SimConfig c = new SimConfig();
            Assert.Equal(120, c.TicksPerMonth);
            Assert.Equal(1440, c.TicksPerYear);
            Assert.Equal(3, c.MonthsPerSeason);
        }

        [Fact]
        public void Tick0_IsFirstSliceOfFirstDayOfSpring()
        {
            GameTime t = Calendar.FromTick(new SimConfig(), 0);
            Assert.Equal(1, t.Year);
            Assert.Equal(1, t.MonthOfYear);
            Assert.Equal(1, t.DayOfMonth);
            Assert.Equal(1, t.DayOfYear);
            Assert.Equal(0, t.Slice);
            Assert.Equal(Season.Spring, t.Season);
        }

        [Fact]
        public void LastTickOfYearOne_IsWinterAndYearRollsOver()
        {
            SimConfig c = new SimConfig();
            GameTime last = Calendar.FromTick(c, 1439);
            Assert.Equal(1, last.Year);
            Assert.Equal(12, last.MonthOfYear);
            Assert.Equal(30, last.DayOfMonth);
            Assert.Equal(360, last.DayOfYear);
            Assert.Equal(3, last.Slice);
            Assert.Equal(Season.Winter, last.Season);

            GameTime next = Calendar.FromTick(c, 1440);
            Assert.Equal(2, next.Year);
            Assert.Equal(1, next.MonthOfYear);
            Assert.Equal(Season.Spring, next.Season);
        }

        [Fact]
        public void SeasonBoundaries_FallOnQuarterYears()
        {
            SimConfig c = new SimConfig();
            Assert.Equal(Season.Spring, Calendar.FromTick(c, 359).Season);
            Assert.Equal(Season.Summer, Calendar.FromTick(c, 360).Season);
            Assert.Equal(Season.Autumn, Calendar.FromTick(c, 720).Season);
            Assert.Equal(Season.Winter, Calendar.FromTick(c, 1080).Season);
        }

        [Fact]
        public void CustomCalendar_IsDrivenEntirelyByConfig()
        {
            SimConfig c = new SimConfig();
            c.TicksPerDay = 1;
            c.DaysPerMonth = 10;
            c.MonthsPerYear = 8;
            c.Validate();
            Assert.Equal(80, c.TicksPerYear);
            Assert.Equal(2, c.MonthsPerSeason);
            Assert.Equal(Season.Spring, Calendar.FromTick(c, 19).Season);
            Assert.Equal(Season.Summer, Calendar.FromTick(c, 20).Season);
            Assert.Equal(2, Calendar.FromTick(c, 80).Year);
        }

        [Fact]
        public void Validate_RejectsBrokenCalendars()
        {
            SimConfig bad = new SimConfig();
            bad.MonthsPerYear = 10;
            Assert.Throws<ArgumentException>(() => bad.Validate());

            bad = new SimConfig();
            bad.TicksPerDay = 0;
            Assert.Throws<ArgumentException>(() => bad.Validate());

            bad = new SimConfig();
            bad.DaysPerMonth = 0;
            Assert.Throws<ArgumentException>(() => bad.Validate());
        }

        [Fact]
        public void NegativeTick_IsRejected()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => Calendar.FromTick(new SimConfig(), -1));
        }
    }
}
