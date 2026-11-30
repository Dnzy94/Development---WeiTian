using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Colony.Core.Kernel;
using Colony.Core.World;
using Colony.IO;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Colony.Tests
{
    /// <summary>气候系统接入 Simulation：日界线、TicksPerDay 无关、日历守卫、视图分离、存档读档、回放。</summary>
    public class ClimateSystemTests
    {
        private static ClimateParams V0()
        {
            return FixtureData.Params().ToClimateParams();
        }

        private static Simulation CreateSim(ulong seed, ClimateParams parameters, int ticksPerDay)
        {
            SimConfig config = new SimConfig();
            config.TicksPerDay = ticksPerDay;
            List<ISystem> systems = new List<ISystem>();
            systems.Add(new ClimateSystem(parameters));
            return new Simulation(config, seed, systems, new CommandRegistry());
        }

        private static Simulation CreateSim(ulong seed)
        {
            return CreateSim(seed, V0(), 4);
        }

        private static void AssertDay(Simulation sim, JArray temp, JArray rain, JArray tend, string tag)
        {
            ClimatePlayerView player = sim.Player.Get<ClimatePlayerView>();
            ClimateOracleView oracle = sim.Oracle.Get<ClimateOracleView>();
            int g = oracle.CurrentGlobalDay;
            Assert.True(player.Temperature01C == (int)temp[g], tag + " tick " + sim.Tick + " 全局日 " + g + " 气温: 期望 " + (int)temp[g] + "，实际 " + player.Temperature01C);
            Assert.True(player.Precipitation01mm == (int)rain[g], tag + " tick " + sim.Tick + " 全局日 " + g + " 降水: 期望 " + (int)rain[g] + "，实际 " + player.Precipitation01mm);
            DayWeather today = oracle.Today;
            int year = g / ClimateModel.DaysPerYear;
            Assert.True(today.Warm01C == (int)tend[year][0] && today.WetPermille == (int)tend[year][1], tag + " 全局日 " + g + " 年度倾向不一致");
        }

        [Fact]
        public void Simulation_ReproducesTheFixtureTickByTick_OverTwoGameYears()
        {
            JObject fixture = FixtureData.Expected("climate_seed20261031.json");
            JArray temp = (JArray)fixture["temp"];
            JArray rain = (JArray)fixture["rain"];
            JArray tend = (JArray)fixture["tend"];

            Simulation sim = CreateSim(20261031UL);
            int ticks = 2 * 1440;
            for (int i = 0; i < ticks; i++)
            {
                AssertDay(sim, temp, rain, tend, "TicksPerDay=4");
                sim.Step();
            }
            Assert.Equal(ticks, (int)sim.Tick);
        }

        [Theory]
        [InlineData(1)]
        [InlineData(4)]
        [InlineData(24)]
        public void DayBoundaryFallsOnTickBoundary_AndTicksPerDayDoesNotChangeTheWeather(int ticksPerDay)
        {
            JObject fixture = FixtureData.Expected("climate_seed13.json");
            JArray temp = (JArray)fixture["temp"];
            JArray rain = (JArray)fixture["rain"];
            JArray tend = (JArray)fixture["tend"];

            Simulation sim = CreateSim(13UL, V0(), ticksPerDay);
            ClimateOracleView oracle = sim.Oracle.Get<ClimateOracleView>();
            int days = 40;
            int previousDay = oracle.CurrentGlobalDay;
            Assert.Equal(360, previousDay);
            for (int i = 0; i < days * ticksPerDay; i++)
            {
                AssertDay(sim, temp, rain, tend, "TicksPerDay=" + ticksPerDay);
                int day = oracle.CurrentGlobalDay;
                Assert.Equal(360 + (int)(sim.Tick / ticksPerDay), day);
                if (sim.Tick % ticksPerDay == 0 && sim.Tick > 0) Assert.Equal(previousDay + 1, day);
                else if (sim.Tick > 0) Assert.Equal(previousDay, day);
                previousDay = day;
                sim.Step();
            }
        }

        [Fact]
        public void WeatherIsConstantWithinADay_AndChangesAcrossDays()
        {
            Simulation sim = CreateSim(20261031UL);
            ClimatePlayerView player = sim.Player.Get<ClimatePlayerView>();
            int[] firstOfDay = new int[6];
            for (int day = 0; day < 6; day++)
            {
                int atDayStart = player.Temperature01C;
                firstOfDay[day] = atDayStart;
                for (int slice = 0; slice < 4; slice++)
                {
                    Assert.True(player.Temperature01C == atDayStart, "第 " + day + " 天第 " + slice + " 个 tick 的气温在一天之内变化了");
                    sim.Step();
                }
            }
            int distinct = 0;
            for (int i = 1; i < firstOfDay.Length; i++)
            {
                if (firstOfDay[i] != firstOfDay[i - 1]) distinct++;
            }
            Assert.True(distinct >= 3, "连续 6 天的气温几乎没有变化");
        }

        [Fact]
        public void OracleView_CanReadSpinupDays_ThatMatchTheFixture()
        {
            JObject fixture = FixtureData.Expected("climate_seed20261031.json");
            JArray temp = (JArray)fixture["temp"];
            JArray rain = (JArray)fixture["rain"];
            Simulation sim = CreateSim(20261031UL);
            ClimateOracleView oracle = sim.Oracle.Get<ClimateOracleView>();
            for (int g = 0; g < 360; g++)
            {
                DayWeather w = oracle.Weather(g);
                Assert.True(w.Year == 0, "预热年的年序号应为 0");
                Assert.True(w.Temperature01C == (int)temp[g] && w.Rain01mm == (int)rain[g], "预热年全局日 " + g + " 与夹具不一致");
            }
            Assert.Equal(new ClimateModel(20261031UL, V0()).Digest(10), oracle.Digest(10));
        }

        [Fact]
        public void CalendarThatDoesNotMatchTheClimateModel_IsRejected()
        {
            SimConfig shortMonths = new SimConfig();
            shortMonths.DaysPerMonth = 28;
            Assert.Throws<InvalidOperationException>(() => new Simulation(shortMonths, 1UL, new List<ISystem> { new ClimateSystem(V0()) }, new CommandRegistry()));

            SimConfig fewMonths = new SimConfig();
            fewMonths.MonthsPerYear = 8;
            Assert.Throws<InvalidOperationException>(() => new Simulation(fewMonths, 1UL, new List<ISystem> { new ClimateSystem(V0()) }, new CommandRegistry()));

            Assert.Throws<ArgumentNullException>(() => new ClimateSystem(null));
        }

        [Fact]
        public void ViewSeparation_PlayerSeesOnlyTodaysObservedWeather_NotTheTendency()
        {
            Simulation sim = CreateSim(1UL);
            Assert.NotNull(sim.Player.Get<ClimatePlayerView>());
            Assert.Null(sim.Player.Get<ClimateOracleView>());
            Assert.NotNull(sim.Oracle.Get<ClimateOracleView>());
            Assert.Null(sim.Oracle.Get<ClimatePlayerView>());

            List<string> names = new List<string>();
            foreach (PropertyInfo property in typeof(ClimatePlayerView).GetProperties(BindingFlags.Public | BindingFlags.Instance)) names.Add(property.Name);
            names.Sort(StringComparer.Ordinal);
            Assert.Equal(new string[] { "Precipitation01mm", "Temperature01C" }, names.ToArray());
        }

        [Fact]
        public void SameSeedGivesTheSameStateHashEveryTick_DifferentSeedsDiffer()
        {
            Simulation a = CreateSim(77UL);
            Simulation b = CreateSim(77UL);
            Simulation other = CreateSim(78UL);
            for (int i = 0; i < 400; i++)
            {
                Assert.True(a.StateHash() == b.StateHash(), "tick " + i + " 状态哈希不同");
                Assert.True(a.StateHash() != other.StateHash(), "不同种子的状态哈希相同");
                a.Step();
                b.Step();
                other.Step();
            }
        }

        private static byte[] Save(Simulation sim)
        {
            using (MemoryStream ms = new MemoryStream())
            {
                SaveFile.Write(sim, ms);
                return ms.ToArray();
            }
        }

        private static void Load(Simulation sim, byte[] bytes)
        {
            using (MemoryStream ms = new MemoryStream(bytes, false))
            {
                SaveFile.Read(sim, ms);
            }
        }

        [Theory]
        [InlineData(500)]
        [InlineData(503)]
        [InlineData(1439)]
        public void SaveThenLoad_ContinuesWithIdenticalWeather_EvenInTheMiddleOfADay(int saveAtTick)
        {
            Simulation original = CreateSim(20261031UL);
            original.Step(saveAtTick);
            byte[] bytes = Save(original);

            Simulation restored = CreateSim(20261031UL);
            Load(restored, bytes);
            Assert.Equal(original.Tick, restored.Tick);
            Assert.Equal(original.StateHash(), restored.StateHash());

            ClimatePlayerView pa = original.Player.Get<ClimatePlayerView>();
            ClimatePlayerView pb = restored.Player.Get<ClimatePlayerView>();
            ClimateOracleView oa = original.Oracle.Get<ClimateOracleView>();
            ClimateOracleView ob = restored.Oracle.Get<ClimateOracleView>();
            for (int i = 0; i < 700; i++)
            {
                Assert.True(pa.Temperature01C == pb.Temperature01C && pa.Precipitation01mm == pb.Precipitation01mm,
                    "读档后 tick " + original.Tick + " 的天气与不间断运行不同");
                Assert.True(oa.CurrentGlobalDay == ob.CurrentGlobalDay, "读档后全局日序号不同");
                DayWeather x = oa.Today;
                DayWeather y = ob.Today;
                Assert.True(x.Warm01C == y.Warm01C && x.WetPermille == y.WetPermille, "读档后年度倾向不同");
                original.Step();
                restored.Step();
            }
            Assert.Equal(original.StateHash(), restored.StateHash());
        }

        [Fact]
        public void Load_RejectsASaveFromDifferentClimateParameters()
        {
            Simulation original = CreateSim(5UL);
            original.Step(10);
            byte[] bytes = Save(original);

            ParamFiles files = FixtureData.Params();
            JArray months = (JArray)files.Get("climate.temperature.monthly_mean_01c");
            JArray changed = new JArray();
            for (int i = 0; i < months.Count; i++) changed.Add(new JValue((int)months[i] + (i == 0 ? 1 : 0)));
            files.SetOverride("climate.temperature.monthly_mean_01c", changed);

            Simulation other = CreateSim(5UL, files.ToClimateParams(), 4);
            InvalidDataException ex = Assert.Throws<InvalidDataException>(() => Load(other, bytes));
            Assert.Contains("气候参数", ex.Message);
        }

        [Fact]
        public void Load_StillRejectsADifferentSeed_AsInM0()
        {
            Simulation original = CreateSim(5UL);
            original.Step(10);
            byte[] bytes = Save(original);
            Simulation other = CreateSim(6UL);
            Assert.Throws<InvalidDataException>(() => Load(other, bytes));
        }

        [Fact]
        public void Replay_WithTheClimateSystem_ReproducesTheOriginalRun()
        {
            Simulation original = CreateSim(31UL);
            original.Step(900);
            Simulation replayed = ReplayRunner.Replay(() => CreateSim(31UL), original.CommandLog, 900, null);
            Assert.Equal(original.StateHash(), replayed.StateHash());
            Assert.Equal(original.Oracle.Get<ClimateOracleView>().Today.Temperature01C, replayed.Oracle.Get<ClimateOracleView>().Today.Temperature01C);
        }
    }
}
