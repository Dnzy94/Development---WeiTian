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
    /// <summary>水系统接入 Simulation：预热年、日界线、TicksPerDay 无关、系统顺序守卫、视图分离、存档读档（含洪水中途）、回放。</summary>
    public class WaterSystemTests
    {
        private static Simulation CreateSim(ulong seed, int ticksPerDay, ParamFiles files)
        {
            TerrainData terrain = TerrainGen.Generate(seed, files.ToWorldParams());
            ClimateSystem climate = new ClimateSystem(files.ToClimateParams());
            WaterSystem water = new WaterSystem(files.ToWaterParams(), terrain, climate);
            SimConfig config = new SimConfig();
            config.TicksPerDay = ticksPerDay;
            List<ISystem> systems = new List<ISystem>();
            systems.Add(climate);
            systems.Add(water);
            return new Simulation(config, seed, systems, new CommandRegistry());
        }

        private static Simulation CreateSim(ulong seed)
        {
            return CreateSim(seed, 4, FixtureData.Params());
        }

        /// <summary>夹具里的逐日水文序列（全局日序号索引）。</summary>
        private sealed class FixtureSeries
        {
            public JArray Snow;
            public JArray Soil;
            public JArray Quick;
            public JArray Base;
            public JArray Discharge;
            public JArray Stage;
            public JArray Melt;
            public JArray Et;
            public JArray Extent;
            public JArray Wet;
            public Dictionary<int, JArray> Cells = new Dictionary<int, JArray>();
            public JObject YearOneStart;

            public static FixtureSeries Load(string seedText)
            {
                JObject hydro = FixtureData.Expected("hydro_seed" + seedText + ".json");
                JObject water = FixtureData.Expected("water_seed" + seedText + ".json");
                FixtureSeries f = new FixtureSeries();
                f.Snow = (JArray)hydro["snow"];
                f.Soil = (JArray)hydro["G"];
                f.Quick = (JArray)hydro["R"];
                f.Base = (JArray)hydro["B"];
                f.Discharge = (JArray)hydro["Q"];
                f.Stage = (JArray)hydro["stage"];
                f.Melt = (JArray)hydro["melt"];
                f.Et = (JArray)hydro["et"];
                f.Extent = (JArray)water["extent"];
                f.Wet = (JArray)water["wet"];
                f.YearOneStart = (JObject)hydro["state_at_year1_start"];
                foreach (JToken token in (JArray)water["days"])
                {
                    JObject day = (JObject)token;
                    f.Cells[(int)day["g"]] = (JArray)day["cells"];
                }
                return f;
            }
        }

        private static void AssertScalars(WaterOracleView o, FixtureSeries f, string tag)
        {
            int g = o.ProcessedThroughGlobalDay;
            Assert.True(o.SnowSwe01mm == (long)f.Snow[g], tag + " 全局日 " + g + " 积雪: 期望 " + (long)f.Snow[g] + "，实际 " + o.SnowSwe01mm);
            Assert.True(o.SoilStore01mm == (long)f.Soil[g], tag + " 全局日 " + g + " 土壤蓄水: 期望 " + (long)f.Soil[g] + "，实际 " + o.SoilStore01mm);
            Assert.True(o.QuickStore01mm == (long)f.Quick[g], tag + " 全局日 " + g + " 快库: 期望 " + (long)f.Quick[g] + "，实际 " + o.QuickStore01mm);
            Assert.True(o.BaseStore01mm == (long)f.Base[g], tag + " 全局日 " + g + " 慢库: 期望 " + (long)f.Base[g] + "，实际 " + o.BaseStore01mm);
            Assert.True(o.Discharge01mmPerDay == (long)f.Discharge[g], tag + " 全局日 " + g + " 流量: 期望 " + (long)f.Discharge[g] + "，实际 " + o.Discharge01mmPerDay);
            Assert.True(o.StageMm == (int)f.Stage[g], tag + " 全局日 " + g + " 水位: 期望 " + (int)f.Stage[g] + "，实际 " + o.StageMm);
            Assert.True(o.LastMelt01mm == (long)f.Melt[g], tag + " 全局日 " + g + " 融雪: 期望 " + (long)f.Melt[g] + "，实际 " + o.LastMelt01mm);
            Assert.True(o.LastEt01mm == (long)f.Et[g], tag + " 全局日 " + g + " 蒸散: 期望 " + (long)f.Et[g] + "，实际 " + o.LastEt01mm);
            Assert.True(o.ExtentCells == (int)f.Extent[g], tag + " 全局日 " + g + " 淹没格数: 期望 " + (int)f.Extent[g] + "，实际 " + o.ExtentCells);
            Assert.True(o.WetCells == (int)f.Wet[g], tag + " 全局日 " + g + " 有水格数: 期望 " + (int)f.Wet[g] + "，实际 " + o.WetCells);
            Assert.True(o.IsFloodDay == ((int)f.Extent[g] > 0), tag + " 全局日 " + g + " 洪水日判定不一致");
        }

        private static void AssertWetCells(WaterOracleView o, FixtureSeries f, int cells, string tag)
        {
            int g = o.ProcessedThroughGlobalDay;
            JArray expected;
            if (!f.Cells.TryGetValue(g, out expected))
            {
                Assert.True(o.WetCells == 0, tag + " 全局日 " + g + " 夹具没有积水但 C# 有 " + o.WetCells + " 格");
                return;
            }
            int k = 0;
            for (int c = 0; c < cells; c++)
            {
                int depth = o.DepthMm(c);
                if (depth > 0)
                {
                    Assert.True(k + 1 < expected.Count && (int)expected[k] == c && (int)expected[k + 1] == depth,
                        tag + " 全局日 " + g + " 格 " + c + " 水深 " + depth + " 与夹具不一致");
                    k += 2;
                }
            }
            Assert.True(k == expected.Count, tag + " 全局日 " + g + " 有水格数与夹具不一致：夹具 " + (expected.Count / 2) + "，C# " + (k / 2));
        }

        [Fact]
        public void SpinupState_AtTickZero_MatchesTheFixture_AndNoGameDayHasBeenProcessed()
        {
            FixtureSeries f = FixtureSeries.Load("20261031");
            Simulation sim = CreateSim(20261031UL);
            WaterOracleView o = sim.Oracle.Get<WaterOracleView>();
            Assert.Equal(0L, sim.Tick);
            Assert.Equal(359, o.ProcessedThroughGlobalDay);
            Assert.True(o.SnowSwe01mm == (long)f.YearOneStart["snow"] && o.SoilStore01mm == (long)f.YearOneStart["G"]
                && o.QuickStore01mm == (long)f.YearOneStart["R"] && o.BaseStore01mm == (long)f.YearOneStart["B"]
                && o.Discharge01mmPerDay == (long)f.YearOneStart["Q"], "tick 0 的水状态与预热结束状态（夹具 state_at_year1_start）不一致");
            AssertScalars(o, f, "tick 0");
        }

        [Fact]
        public void Simulation_ReproducesTheFixtureTickByTick_SeedTwentyMillion_SixGameYears()
        {
            FixtureSeries f = FixtureSeries.Load("20261031");
            Simulation sim = CreateSim(20261031UL);
            WaterOracleView o = sim.Oracle.Get<WaterOracleView>();
            int cells = 32 * 32;
            int lastChecked = -1;
            int floodDays = 0;
            int ticks = 6 * 1440;
            for (int i = 0; i < ticks; i++)
            {
                AssertScalars(o, f, "TicksPerDay=4");
                if (o.ProcessedThroughGlobalDay != lastChecked)
                {
                    AssertWetCells(o, f, cells, "TicksPerDay=4");
                    lastChecked = o.ProcessedThroughGlobalDay;
                    if (o.IsFloodDay) floodDays++;
                }
                sim.Step();
            }
            Assert.True(floodDays > 0, "测试前提：这 6 个游戏年内 seed 20261031 应至少有一个洪水日");
        }

        [Fact]
        public void Simulation_ReproducesTheFixtureTickByTick_SeedThirteen_ThroughTheSeriousFlood()
        {
            FixtureSeries f = FixtureSeries.Load("13");
            Simulation sim = CreateSim(13UL);
            WaterOracleView o = sim.Oracle.Get<WaterOracleView>();
            int cells = 32 * 32;
            int lastChecked = -1;
            int widest = 0;
            int ticks = 20 * 1440;
            for (int i = 0; i < ticks; i++)
            {
                AssertScalars(o, f, "seed 13");
                if (o.ProcessedThroughGlobalDay != lastChecked)
                {
                    AssertWetCells(o, f, cells, "seed 13");
                    lastChecked = o.ProcessedThroughGlobalDay;
                    if (o.ExtentCells > widest) widest = o.ExtentCells;
                }
                sim.Step();
            }
            Assert.Equal(311, widest);
        }

        [Theory]
        [InlineData(1)]
        [InlineData(4)]
        [InlineData(24)]
        public void DayBoundaryFallsOnTickBoundary_AndTicksPerDayDoesNotChangeTheWater(int ticksPerDay)
        {
            FixtureSeries f = FixtureSeries.Load("13");
            Simulation sim = CreateSim(13UL, ticksPerDay, FixtureData.Params());
            WaterOracleView o = sim.Oracle.Get<WaterOracleView>();
            int previousDay = o.ProcessedThroughGlobalDay;
            Assert.Equal(359, previousDay);
            for (int i = 0; i < 150 * ticksPerDay; i++)
            {
                AssertScalars(o, f, "TicksPerDay=" + ticksPerDay);
                int day = o.ProcessedThroughGlobalDay;
                // 一天在它的第一个 tick 被处理：Update(tick) 之后，也就是 Step 之后 sim.Tick = tick + 1
                if (sim.Tick > 0 && (sim.Tick - 1) % ticksPerDay == 0) Assert.True(day == previousDay + 1, "日界线处水系统没有推进一天，tick " + sim.Tick);
                else Assert.True(day == previousDay, "一天之内水系统的已处理日序号发生变化，tick " + sim.Tick);
                previousDay = day;
                sim.Step();
            }
        }

        [Fact]
        public void WaterSystemMustBeAttachedAfterTheClimateSystem()
        {
            ParamFiles files = FixtureData.Params();
            TerrainData terrain = TerrainGen.Generate(1UL, files.ToWorldParams());
            ClimateSystem climate = new ClimateSystem(files.ToClimateParams());
            WaterSystem water = new WaterSystem(files.ToWaterParams(), terrain, climate);
            List<ISystem> wrongOrder = new List<ISystem>();
            wrongOrder.Add(water);
            wrongOrder.Add(climate);
            Assert.Throws<InvalidOperationException>(() => new Simulation(new SimConfig(), 1UL, wrongOrder, new CommandRegistry()));

            Assert.Throws<ArgumentNullException>(() => new WaterSystem(null, terrain, climate));
            Assert.Throws<ArgumentNullException>(() => new WaterSystem(files.ToWaterParams(), null, climate));
            Assert.Throws<ArgumentNullException>(() => new WaterSystem(files.ToWaterParams(), terrain, null));
        }

        [Fact]
        public void ViewSeparation_PlayerSeesTheGaugeAndTheFloodedGround_NotTheHydrology()
        {
            Simulation sim = CreateSim(1UL);
            Assert.NotNull(sim.Player.Get<WaterPlayerView>());
            Assert.Null(sim.Player.Get<WaterOracleView>());
            Assert.NotNull(sim.Oracle.Get<WaterOracleView>());
            Assert.Null(sim.Oracle.Get<WaterPlayerView>());

            List<string> names = new List<string>();
            foreach (PropertyInfo property in typeof(WaterPlayerView).GetProperties(BindingFlags.Public | BindingFlags.Instance)) names.Add(property.Name);
            names.Sort(StringComparer.Ordinal);
            Assert.Equal(new string[] { "FloodedCells", "RiverStageMm", "WetCells" }, names.ToArray());

            // 玩家视图与真相在洪水日一致（亲眼所见 == 真相），但只暴露水位与淹没，不暴露流量、积雪、蓄量
            Simulation flood = CreateSim(13UL);
            flood.Step((6876 - 360 + 1) * 4);
            WaterPlayerView player = flood.Player.Get<WaterPlayerView>();
            WaterOracleView oracle = flood.Oracle.Get<WaterOracleView>();
            Assert.Equal(6876, oracle.ProcessedThroughGlobalDay);
            Assert.Equal(3346, player.RiverStageMm);
            Assert.Equal(311, player.FloodedCells);
            Assert.Equal(oracle.WetCells, player.WetCells);
            for (int c = 0; c < 32 * 32; c++) Assert.Equal(oracle.DepthMm(c), player.DepthMm(c));
        }

        [Fact]
        public void SameSeedGivesTheSameStateHashEveryTick_AndTheHashCoversWaterParametersAndState()
        {
            Simulation a = CreateSim(77UL);
            Simulation b = CreateSim(77UL);
            Simulation other = CreateSim(78UL);

            // 同一个种子但水参数不同：tick 0 的状态哈希就不同（水参数指纹与预热后的水状态都进入哈希）
            ParamFiles otherWater = FixtureData.Params();
            otherWater.SetOverride("water.reservoirs.base_k_permille", new JValue(31));
            Assert.True(CreateSim(77UL, 4, otherWater).StateHash() != a.StateHash(), "水参数不同的世界状态哈希相同");

            ulong previousHash = a.StateHash();
            int hashChanges = 0;
            for (int i = 0; i < 800; i++)
            {
                Assert.True(a.StateHash() == b.StateHash(), "tick " + i + " 状态哈希不同");
                Assert.True(a.StateHash() != other.StateHash(), "不同种子的状态哈希相同");
                a.Step();
                b.Step();
                other.Step();
                if (a.StateHash() != previousHash) hashChanges++;
                previousHash = a.StateHash();
            }
            Assert.Equal(800, hashChanges);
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

        private static void AssertSameWater(Simulation a, Simulation b, string tag)
        {
            WaterOracleView x = a.Oracle.Get<WaterOracleView>();
            WaterOracleView y = b.Oracle.Get<WaterOracleView>();
            Assert.True(x.ProcessedThroughGlobalDay == y.ProcessedThroughGlobalDay, tag + " 已处理日序号不同");
            Assert.True(x.StageMm == y.StageMm && x.Discharge01mmPerDay == y.Discharge01mmPerDay, tag + " 水位或流量不同");
            Assert.True(x.SnowSwe01mm == y.SnowSwe01mm && x.SoilStore01mm == y.SoilStore01mm && x.QuickStore01mm == y.QuickStore01mm && x.BaseStore01mm == y.BaseStore01mm, tag + " 蓄量不同");
            Assert.True(x.LastMelt01mm == y.LastMelt01mm && x.LastEt01mm == y.LastEt01mm, tag + " 融雪或蒸散不同");
            Assert.True(x.ExtentCells == y.ExtentCells && x.WetCells == y.WetCells && x.ExtentDepthSumMm == y.ExtentDepthSumMm && x.MaxWetDepthMm == y.MaxWetDepthMm, tag + " 淹没统计不同");
            for (int c = 0; c < 32 * 32; c++) Assert.True(x.DepthMm(c) == y.DepthMm(c), tag + " 格 " + c + " 水深不同");
        }

        /// <summary>
        /// seed 13 的第 19 年春汛：全局日 6870 为首个洪水日，6876 为峰值，6887 为最后一个洪水日。
        /// tick = (全局日 - 360) * 4。26042 = 已处理到 6870 的一天中间；26064 = 恰在处理峰值日之前；26065 = 刚处理完峰值日。
        /// </summary>
        [Theory]
        [InlineData(26042)]
        [InlineData(26064)]
        [InlineData(26065)]
        public void SaveThenLoad_MidFlood_ContinuesIdentically_ThroughRecession(int saveAtTick)
        {
            Simulation original = CreateSim(13UL);
            original.Step(saveAtTick);
            Assert.True(original.Oracle.Get<WaterOracleView>().IsFloodDay, "测试前提：存档时应处于洪水日");
            byte[] bytes = Save(original);

            Simulation restored = CreateSim(13UL);
            Load(restored, bytes);
            Assert.Equal(original.Tick, restored.Tick);
            Assert.Equal(original.StateHash(), restored.StateHash());
            AssertSameWater(original, restored, "刚读档");

            for (int i = 0; i < 300; i++)
            {
                original.Step();
                restored.Step();
                AssertSameWater(original, restored, "读档后第 " + (i + 1) + " 个 tick");
            }
            Assert.Equal(original.StateHash(), restored.StateHash());
            Assert.Equal(0, original.Oracle.Get<WaterOracleView>().WetCells);
        }

        [Fact]
        public void SaveThenLoad_AfterSpinupAndInQuietTimes_AlsoContinuesIdentically()
        {
            Simulation original = CreateSim(20261031UL);
            original.Step(1000);
            byte[] bytes = Save(original);
            Simulation restored = CreateSim(20261031UL);
            Load(restored, bytes);
            for (int i = 0; i < 2000; i++)
            {
                original.Step();
                restored.Step();
            }
            AssertSameWater(original, restored, "安静期读档");
            Assert.Equal(original.StateHash(), restored.StateHash());
        }

        [Fact]
        public void Load_RejectsASaveFromDifferentWaterParametersOrADifferentTerrain()
        {
            Simulation original = CreateSim(5UL);
            original.Step(10);
            byte[] bytes = Save(original);

            ParamFiles otherWater = FixtureData.Params();
            otherWater.SetOverride("water.runoff.runoff_max_permille", new JValue(801));
            Simulation waterMismatch = CreateSim(5UL, 4, otherWater);
            InvalidDataException waterError = Assert.Throws<InvalidDataException>(() => Load(waterMismatch, bytes));
            Assert.Contains("水参数", waterError.Message);

            ParamFiles otherTerrain = FixtureData.Params();
            otherTerrain.SetOverride("world.terrain.floodplain_slope_mm", new JValue(401));
            Simulation terrainMismatch = CreateSim(5UL, 4, otherTerrain);
            InvalidDataException terrainError = Assert.Throws<InvalidDataException>(() => Load(terrainMismatch, bytes));
            Assert.Contains("地形", terrainError.Message);

            // 气候参数不一致仍由气候系统拒绝（S2b 行为不变）
            ParamFiles otherClimate = FixtureData.Params();
            otherClimate.SetOverride("climate.precipitation.amount_divisor", new JValue(431));
            Simulation climateMismatch = CreateSim(5UL, 4, otherClimate);
            InvalidDataException climateError = Assert.Throws<InvalidDataException>(() => Load(climateMismatch, bytes));
            Assert.Contains("气候参数", climateError.Message);
        }

        [Fact]
        public void Replay_WithClimateAndWater_ReproducesTheOriginalRun()
        {
            Simulation original = CreateSim(13UL);
            original.Step(26500);
            Simulation replayed = ReplayRunner.Replay(() => CreateSim(13UL), original.CommandLog, 26500, null);
            Assert.Equal(original.StateHash(), replayed.StateHash());
            AssertSameWater(original, replayed, "回放");
        }
    }
}
