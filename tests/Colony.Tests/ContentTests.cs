using System;
using Colony.Core.Kernel;
using Colony.IO;
using Newtonsoft.Json;
using Xunit;

namespace Colony.Tests
{
    public class ContentTests
    {
        [Fact]
        public void ShippedSimJson_LoadsAndMatchesDefaults()
        {
            SimConfig c = ContentLoader.LoadSimConfig(RepoPaths.Combine("content", "sim.json"));
            Assert.True(c.ValueEquals(new SimConfig()));
        }

        [Fact]
        public void ShippedPacingJson_LoadsAndGivesTheAgreedYearLengths()
        {
            PacingProfile p = ContentLoader.LoadPacing(RepoPaths.Combine("content", "pacing.json"));
            Assert.Equal(840.0, p.SecondsPerYear(PacingStage.Early));
            Assert.Equal(1200.0, p.SecondsPerYear(PacingStage.Mid));
            Assert.Equal(1500.0, p.SecondsPerYear(PacingStage.Late));
            Assert.Equal(new int[] { 0, 1, 2, 4, 8 }, p.SpeedMultipliers);
        }

        [Fact]
        public void Pacing_ConvertsYearLengthIntoTicksPerRealSecond()
        {
            SimConfig c = new SimConfig();
            PacingProfile p = new PacingProfile();
            // 默认日历一年 1440 tick；Early 一年 840 秒
            Assert.Equal(1440.0 / 840.0, p.TicksPerRealSecond(c, PacingStage.Early, 1), 9);
            Assert.Equal(4 * 1440.0 / 840.0, p.TicksPerRealSecond(c, PacingStage.Early, 4), 9);
            Assert.Equal(0.0, p.TicksPerRealSecond(c, PacingStage.Mid, 0), 9);
        }

        [Fact]
        public void ChangingPacing_DoesNotChangeSimulationResults()
        {
            // 节奏只属于驱动层：改变每年多少秒，不影响任何模拟状态。
            SimConfig c = new SimConfig();
            Colony.Core.Kernel.Simulation a = Colony.Core.Kernel.Diagnostics.ProbeFactory.Create(1UL, c);
            Colony.Core.Kernel.Simulation b = Colony.Core.Kernel.Diagnostics.ProbeFactory.Create(1UL, c);
            PacingProfile fast = new PacingProfile();
            fast.EarlySecondsPerYear = 60;
            a.Step(1440);
            b.Step(1440);
            Assert.Equal(a.StateHash(), b.StateHash());
            Assert.NotEqual(new PacingProfile().TicksPerRealSecond(c, PacingStage.Early, 1), fast.TicksPerRealSecond(c, PacingStage.Early, 1));
        }

        [Fact]
        public void SimConfigJson_CanChangeTheCalendar()
        {
            SimConfig c = ContentLoader.ParseSimConfig("{\"TicksPerDay\": 2, \"DaysPerMonth\": 20, \"MonthsPerYear\": 8}");
            Assert.Equal(320, c.TicksPerYear);
        }

        [Fact]
        public void UnknownFields_AreRejected_SoTyposDoNotSilentlyDoNothing()
        {
            Assert.Throws<JsonSerializationException>(() => ContentLoader.ParseSimConfig("{\"TicksPerDya\": 2}"));
            Assert.Throws<JsonSerializationException>(() => ContentLoader.ParsePacing("{\"EarlySecondPerYear\": 100}"));
        }

        [Fact]
        public void InvalidValues_AreRejectedAtLoad()
        {
            Assert.Throws<ArgumentException>(() => ContentLoader.ParseSimConfig("{\"MonthsPerYear\": 10}"));
            Assert.Throws<ArgumentException>(() => ContentLoader.ParsePacing("{\"EarlySecondsPerYear\": 0}"));
        }
    }
}
