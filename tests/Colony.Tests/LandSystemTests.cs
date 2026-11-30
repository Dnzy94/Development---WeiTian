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
    /// <summary>
    /// 土地系统接入 Simulation（系统顺序：气候、水、土地）：初始状态、预热年不影响土地、逐月与逐年对照夹具、
    /// TicksPerDay 无关、顺序守卫、视图分离、存档读档（含洪水中途与结算当天）、回放，以及土地对水没有反馈。
    /// </summary>
    public class LandSystemTests
    {
        private const int Cells = 32 * 32;

        private sealed class Built
        {
            public Simulation Sim;
            public ClimateSystem Climate;
            public WaterSystem Water;
            public LandSystem Land;
            public TerrainData Terrain;
        }

        private static Built Create(ulong seed, int ticksPerDay, ParamFiles files)
        {
            Built w = new Built();
            w.Terrain = TerrainGen.Generate(seed, files.ToWorldParams());
            w.Climate = new ClimateSystem(files.ToClimateParams());
            w.Water = new WaterSystem(files.ToWaterParams(), w.Terrain, w.Climate);
            w.Land = new LandSystem(files.ToLandParams(), w.Terrain, w.Climate, w.Water);
            SimConfig config = new SimConfig();
            config.TicksPerDay = ticksPerDay;
            List<ISystem> systems = new List<ISystem>();
            systems.Add(w.Climate);
            systems.Add(w.Water);
            systems.Add(w.Land);
            w.Sim = new Simulation(config, seed, systems, new CommandRegistry());
            return w;
        }

        private static Built Create(ulong seed)
        {
            return Create(seed, 4, FixtureData.Params());
        }

        private static int[][] Snap(LandOracleView o)
        {
            int[][] snap = new int[3][];
            snap[0] = new int[Cells];
            snap[1] = new int[Cells];
            snap[2] = new int[Cells];
            for (int c = 0; c < Cells; c++)
            {
                snap[0][c] = o.FertilityAt(c);
                snap[1][c] = o.MoistureAt(c);
                snap[2][c] = o.VegetationAt(c);
            }
            return snap;
        }

        [Fact]
        public void Tick0_EqualsTheFixtureInitialState_AndNothingHasBeenProcessed()
        {
            JObject fixture = FixtureData.Expected("land_seed20261031.json");
            Built w = Create(20261031UL);
            LandOracleView o = w.Sim.Oracle.Get<LandOracleView>();
            LandPlayerView p = w.Sim.Player.Get<LandPlayerView>();
            Assert.Equal(0L, w.Sim.Tick);
            Assert.Equal(359, o.ProcessedThroughGlobalDay);
            Assert.Equal(0, o.SettlementCount);
            Assert.Equal(0L, o.MonthRain01mm);
            LandCompare.Snapshot("tick 0 的土地", (JObject)fixture["initial"], Snap(o), Cells, 32);
            for (int c = 0; c < Cells; c++)
            {
                Assert.Equal(0, o.TagCount(c));
                Assert.Equal(o.VegetationAt(c), p.VegetationAt(c));
            }
        }

        [Theory]
        [InlineData(97UL)]
        [InlineData(27UL)]
        [InlineData(38UL)]
        [InlineData(90UL)]
        [InlineData(101UL)]
        public void FloodsDuringTheSpinupYear_DoNotTouchTheLand(ulong seed)
        {
            // 这些种子在预热年（年序号 0）里发生了洪水（参考实现里土地曾经参与预热；ADR-0008 规定土地不参与）
            WaterRunResult spinup = WaterRunner.Run(seed, FixtureData.Params(), 0);
            int floodDays = 0;
            for (int g = 0; g < ClimateModel.DaysPerYear; g++)
            {
                if (spinup.Extent[g] > 0) floodDays++;
            }
            Assert.True(floodDays > 0, "测试前提：种子 " + seed + " 的预热年应发生洪水");

            Built w = Create(seed);
            LandOracleView o = w.Sim.Oracle.Get<LandOracleView>();
            ParamFiles files = FixtureData.Params();
            LandModel fresh = new LandModel(seed, files.ToLandParams(), w.Terrain);
            Assert.Equal(fresh.Digest(), o.Digest());
            for (int c = 0; c < Cells; c++)
            {
                Assert.Equal(0, o.TagCount(c));
                Assert.Equal(0, o.OngoingWetDays(c));
            }
            Assert.Equal(0, o.SettlementCount);
        }

        [Theory]
        [InlineData("20261031")]
        [InlineData("13")]
        public void Simulation_ReproducesTheFixture_AtEveryMonthAndYearEnd_AndForEverySettlement(string seedText)
        {
            JObject fixture = FixtureData.Expected("land_seed" + seedText + ".json");
            ulong seed = ulong.Parse(seedText, System.Globalization.CultureInfo.InvariantCulture);
            int years = (int)fixture["years"];
            Built w = Create(seed);
            LandOracleView o = w.Sim.Oracle.Get<LandOracleView>();
            JObject monthEnd = (JObject)fixture["month_end_years_1_2"];
            JObject yearEnd = (JObject)fixture["year_end"];

            List<LandSettlement> settlements = new List<LandSettlement>();
            int last = o.ProcessedThroughGlobalDay;
            int monthChecks = 0;
            int yearChecks = 0;
            int ticks = years * 1440;
            for (int i = 0; i < ticks; i++)
            {
                w.Sim.Step();
                int g = o.ProcessedThroughGlobalDay;
                if (g == last) continue;
                Assert.True(g == last + 1, "土地一次推进了不止一天");
                last = g;
                for (int k = 0; k < o.SettlementCount; k++) settlements.Add(o.SettlementAt(k));
                int year = g / ClimateModel.DaysPerYear;
                int doy = g % ClimateModel.DaysPerYear;
                if (doy % ClimateModel.DaysPerMonth == ClimateModel.DaysPerMonth - 1)
                {
                    string key = year + "-" + (doy / ClimateModel.DaysPerMonth + 1);
                    if (year <= 2)
                    {
                        LandCompare.Snapshot("month_end[" + key + "]", (JObject)monthEnd[key], Snap(o), Cells, 32);
                        monthChecks++;
                    }
                    if (doy == ClimateModel.DaysPerYear - 1)
                    {
                        LandCompare.Snapshot("year_end[" + year + "]", (JObject)yearEnd[year.ToString(System.Globalization.CultureInfo.InvariantCulture)], Snap(o), Cells, 32);
                        yearChecks++;
                    }
                }
            }
            Assert.Equal(24, monthChecks);
            Assert.Equal(years, yearChecks);
            LandCompare.Tags((JArray)fixture["final_tags"], w.Land.Model, Cells, 32);
            LandCompare.EventLog((JArray)fixture["event_log"], settlements);
            string expectedDigest = (string)fixture["digest"];
            Assert.Equal(expectedDigest, "0x" + o.Digest().ToString("X16", System.Globalization.CultureInfo.InvariantCulture));
        }

        [Theory]
        [InlineData(1)]
        [InlineData(4)]
        [InlineData(24)]
        public void DayBoundaryFallsOnTickBoundary_AndTicksPerDayDoesNotChangeTheLand(int ticksPerDay)
        {
            JObject fixture = FixtureData.Expected("land_seed13.json");
            JObject monthEnd = (JObject)fixture["month_end_years_1_2"];
            Built w = Create(13UL, ticksPerDay, FixtureData.Params());
            LandOracleView o = w.Sim.Oracle.Get<LandOracleView>();
            int last = o.ProcessedThroughGlobalDay;
            int checkedMonths = 0;
            for (int i = 0; i < 125 * ticksPerDay; i++)
            {
                int tickBefore = (int)w.Sim.Tick;
                w.Sim.Step();
                int g = o.ProcessedThroughGlobalDay;
                if (tickBefore % ticksPerDay == 0) Assert.True(g == last + 1, "日界线处土地没有推进一天，tick " + tickBefore);
                else Assert.True(g == last, "一天之内土地的已处理日序号发生变化，tick " + tickBefore);
                last = g;
                int doy = g % ClimateModel.DaysPerYear;
                if (tickBefore % ticksPerDay == 0 && g / ClimateModel.DaysPerYear == 1 && doy % ClimateModel.DaysPerMonth == ClimateModel.DaysPerMonth - 1)
                {
                    LandCompare.Snapshot("TicksPerDay=" + ticksPerDay + " month_end[1-" + (doy / ClimateModel.DaysPerMonth + 1) + "]",
                        (JObject)monthEnd["1-" + (doy / ClimateModel.DaysPerMonth + 1)], Snap(o), Cells, 32);
                    checkedMonths++;
                }
            }
            Assert.Equal(4, checkedMonths);
        }

        [Fact]
        public void LandSystemMustBeAttachedAfterClimateAndWater_AndRejectsNulls()
        {
            ParamFiles files = FixtureData.Params();
            TerrainData terrain = TerrainGen.Generate(1UL, files.ToWorldParams());

            ClimateSystem c1 = new ClimateSystem(files.ToClimateParams());
            WaterSystem w1 = new WaterSystem(files.ToWaterParams(), terrain, c1);
            LandSystem l1 = new LandSystem(files.ToLandParams(), terrain, c1, w1);
            List<ISystem> landBeforeWater = new List<ISystem>();
            landBeforeWater.Add(c1);
            landBeforeWater.Add(l1);
            landBeforeWater.Add(w1);
            Assert.Throws<InvalidOperationException>(() => new Simulation(new SimConfig(), 1UL, landBeforeWater, new CommandRegistry()));

            ClimateSystem c2 = new ClimateSystem(files.ToClimateParams());
            WaterSystem w2 = new WaterSystem(files.ToWaterParams(), terrain, c2);
            LandSystem l2 = new LandSystem(files.ToLandParams(), terrain, c2, w2);
            List<ISystem> landFirst = new List<ISystem>();
            landFirst.Add(l2);
            landFirst.Add(c2);
            landFirst.Add(w2);
            Assert.Throws<InvalidOperationException>(() => new Simulation(new SimConfig(), 1UL, landFirst, new CommandRegistry()));

            Assert.Throws<ArgumentNullException>(() => new LandSystem(null, terrain, c1, w1));
            Assert.Throws<ArgumentNullException>(() => new LandSystem(files.ToLandParams(), null, c1, w1));
            Assert.Throws<ArgumentNullException>(() => new LandSystem(files.ToLandParams(), terrain, null, w1));
            Assert.Throws<ArgumentNullException>(() => new LandSystem(files.ToLandParams(), terrain, c1, null));
        }

        [Fact]
        public void ViewSeparation_PlayerSeesOnlyTheVegetation_TruthLivesInTheOracleView()
        {
            Built w = Create(13UL);
            Assert.NotNull(w.Sim.Player.Get<LandPlayerView>());
            Assert.Null(w.Sim.Player.Get<LandOracleView>());
            Assert.NotNull(w.Sim.Oracle.Get<LandOracleView>());
            Assert.Null(w.Sim.Oracle.Get<LandPlayerView>());

            List<string> members = new List<string>();
            foreach (MethodInfo method in typeof(LandPlayerView).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)) members.Add(method.Name);
            foreach (PropertyInfo property in typeof(LandPlayerView).GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)) members.Add("prop:" + property.Name);
            members.Sort(StringComparer.Ordinal);
            // 属性的 getter 也是方法；这里只关心公开成员：目前只有 VegetationAt
            Assert.Equal(new string[] { "VegetationAt" }, members.ToArray());

            w.Sim.Step(26120);
            LandPlayerView player = w.Sim.Player.Get<LandPlayerView>();
            LandOracleView oracle = w.Sim.Oracle.Get<LandOracleView>();
            for (int c = 0; c < Cells; c++) Assert.Equal(oracle.VegetationAt(c), player.VegetationAt(c));
        }

        [Fact]
        public void SameSeedGivesTheSameStateHashEveryTick_AndTheHashCoversLandParameters()
        {
            Built a = Create(77UL);
            Built b = Create(77UL);
            Built other = Create(78UL);
            ParamFiles changed = FixtureData.Params();
            changed.SetOverride("land.flood_effect.silt_gain", new JValue(41));
            Assert.True(Create(77UL, 4, changed).Sim.StateHash() != a.Sim.StateHash(), "土地参数不同的世界状态哈希相同");
            for (int i = 0; i < 800; i++)
            {
                Assert.True(a.Sim.StateHash() == b.Sim.StateHash(), "tick " + i + " 状态哈希不同");
                Assert.True(a.Sim.StateHash() != other.Sim.StateHash(), "不同种子的状态哈希相同");
                a.Sim.Step();
                b.Sim.Step();
                other.Sim.Step();
            }
        }

        [Fact]
        public void Land_HasNoFeedbackOnClimateOrWater()
        {
            ParamFiles changed = FixtureData.Params();
            changed.SetOverride("land.flood_effect.silt_gain", new JValue(41));
            changed.SetOverride("land.vegetation.approach_permille", new JValue(700));
            changed.SetOverride("land.moisture.flood_saturation", new JValue(900));
            Built a = Create(13UL);
            Built b = Create(13UL, 4, changed);
            a.Sim.Step(26200);
            b.Sim.Step(26200);
            WaterOracleView wa = a.Sim.Oracle.Get<WaterOracleView>();
            WaterOracleView wb = b.Sim.Oracle.Get<WaterOracleView>();
            Assert.True(wa.StageMm == wb.StageMm && wa.Discharge01mmPerDay == wb.Discharge01mmPerDay && wa.SnowSwe01mm == wb.SnowSwe01mm
                && wa.SoilStore01mm == wb.SoilStore01mm && wa.QuickStore01mm == wb.QuickStore01mm && wa.BaseStore01mm == wb.BaseStore01mm
                && wa.ExtentCells == wb.ExtentCells && wa.WetCells == wb.WetCells, "土地参数改变不应影响水");
            for (int c = 0; c < Cells; c++) Assert.Equal(wa.DepthMm(c), wb.DepthMm(c));
            Assert.Equal(a.Sim.Oracle.Get<ClimateOracleView>().Today.Temperature01C, b.Sim.Oracle.Get<ClimateOracleView>().Today.Temperature01C);
            Assert.NotEqual(a.Sim.Oracle.Get<LandOracleView>().Digest(), b.Sim.Oracle.Get<LandOracleView>().Digest());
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

        private static void AssertSameLand(LandOracleView x, LandOracleView y, string tag)
        {
            Assert.True(x.ProcessedThroughGlobalDay == y.ProcessedThroughGlobalDay, tag + " 已处理日序号不同");
            Assert.True(x.Digest() == y.Digest(), tag + " 土地摘要不同");
            Assert.True(x.MonthRain01mm == y.MonthRain01mm && x.MonthEt01mm == y.MonthEt01mm, tag + " 月累计量不同");
            Assert.True(x.SettlementCount == y.SettlementCount, tag + " 结算数量不同");
            for (int i = 0; i < x.SettlementCount; i++)
            {
                LandSettlement a = x.SettlementAt(i);
                LandSettlement b = y.SettlementAt(i);
                Assert.True(a.Day == b.Day && a.Cell == b.Cell && a.MaxDepthMm == b.MaxDepthMm && a.WetDays == b.WetDays && a.Outcome == b.Outcome
                    && a.FertilityAfter == b.FertilityAfter && a.VegetationAfter == b.VegetationAfter, tag + " 第 " + i + " 条结算不同");
            }
            for (int c = 0; c < Cells; c++)
            {
                Assert.True(x.OngoingWetDays(c) == y.OngoingWetDays(c) && x.OngoingMaxDepthMm(c) == y.OngoingMaxDepthMm(c), tag + " 格 " + c + " 进行中的淹水不同");
            }
        }

        /// <summary>
        /// seed 13 的第 19 年春汛：全局日 6870 为首个洪水日，6887 为最后一个洪水日，6888 起水退后各格陆续结算。
        /// 26042：处理完 6870 的一天中间（洪水刚开始，进行中的淹水过程已登记）；26064：恰在处理峰值日之前；
        /// 26114：处理完 6888 的一天中间（同一天里既有结算又有仍在淹水的格）；26200：洪水结束之后。
        /// </summary>
        [Theory]
        [InlineData(26042)]
        [InlineData(26064)]
        [InlineData(26114)]
        [InlineData(26200)]
        public void SaveThenLoad_AroundTheSeriousFlood_ContinuesIdentically(int saveAtTick)
        {
            Built original = Create(13UL);
            original.Sim.Step(saveAtTick);
            LandOracleView oa = original.Sim.Oracle.Get<LandOracleView>();
            if (saveAtTick == 26042 || saveAtTick == 26064)
            {
                bool ongoing = false;
                for (int c = 0; c < Cells; c++)
                {
                    if (oa.OngoingWetDays(c) > 0) ongoing = true;
                }
                Assert.True(ongoing, "测试前提：存档时应有进行中的淹水过程");
            }
            if (saveAtTick == 26114) Assert.True(oa.SettlementCount > 0, "测试前提：存档当天应有结算");
            byte[] bytes = Save(original.Sim);

            Built restored = Create(13UL);
            Load(restored.Sim, bytes);
            Assert.Equal(original.Sim.Tick, restored.Sim.Tick);
            Assert.Equal(original.Sim.StateHash(), restored.Sim.StateHash());
            LandOracleView ob = restored.Sim.Oracle.Get<LandOracleView>();
            AssertSameLand(oa, ob, "刚读档");

            for (int i = 0; i < 400; i++)
            {
                original.Sim.Step();
                restored.Sim.Step();
                AssertSameLand(oa, ob, "读档后第 " + (i + 1) + " 个 tick");
            }
            Assert.Equal(original.Sim.StateHash(), restored.Sim.StateHash());
        }

        [Fact]
        public void Load_RejectsASaveFromDifferentLandParameters()
        {
            Built original = Create(5UL);
            original.Sim.Step(10);
            byte[] bytes = Save(original.Sim);

            ParamFiles changed = FixtureData.Params();
            changed.SetOverride("land.flood_effect.silt_gain", new JValue(41));
            Built other = Create(5UL, 4, changed);
            InvalidDataException ex = Assert.Throws<InvalidDataException>(() => Load(other.Sim, bytes));
            Assert.Contains("土地参数", ex.Message);
        }

        [Fact]
        public void Replay_WithClimateWaterAndLand_ReproducesTheOriginalRun()
        {
            Built original = Create(13UL);
            original.Sim.Step(26500);
            Simulation replayed = ReplayRunner.Replay(() => Create(13UL).Sim, original.Sim.CommandLog, 26500, null);
            Assert.Equal(original.Sim.StateHash(), replayed.StateHash());
            Assert.Equal(original.Sim.Oracle.Get<LandOracleView>().Digest(), replayed.Oracle.Get<LandOracleView>().Digest());
        }
    }
}
