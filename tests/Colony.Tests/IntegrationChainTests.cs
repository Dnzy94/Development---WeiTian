using System;
using System.Collections.Generic;
using Colony.Core.Kernel;
using Colony.Core.World;
using Colony.IO;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Colony.Tests
{
    /// <summary>
    /// S2e 集成关卡：气候 → 水 → 土地作为一条确定性链运行。
    /// 这里不重复各系统自己的单元测试，只验证链：系统顺序、同一个全局日映射、逐日因果、TicksPerDay 等价、确定性、
    /// 洪水到土地后果的完整链路、预热年的边界行为。
    /// </summary>
    public class IntegrationChainTests
    {
        private const int Cells = Chain.Cells;

        // ------------------------------------------------------------------ 1. 系统顺序

        [Theory]
        [InlineData("CWL", true)]
        [InlineData("CLW", false)]
        [InlineData("WCL", false)]
        [InlineData("WLC", false)]
        [InlineData("LCW", false)]
        [InlineData("LWC", false)]
        public void OnlyTheExactOrder_ClimateWaterLand_BuildsAWorkingChain(string order, bool valid)
        {
            ParamFiles files = FixtureData.Params();
            TerrainData terrain = TerrainGen.Generate(1UL, files.ToWorldParams());
            ClimateSystem climate = new ClimateSystem(files.ToClimateParams());
            WaterSystem water = new WaterSystem(files.ToWaterParams(), terrain, climate);
            LandSystem land = new LandSystem(files.ToLandParams(), terrain, climate, water);
            List<ISystem> systems = new List<ISystem>();
            for (int i = 0; i < order.Length; i++)
            {
                if (order[i] == 'C') systems.Add(climate);
                else if (order[i] == 'W') systems.Add(water);
                else systems.Add(land);
            }

            if (!valid)
            {
                Assert.Throws<InvalidOperationException>(() => new Simulation(new SimConfig(), 1UL, systems, new CommandRegistry()));
                return;
            }
            Simulation sim = new Simulation(new SimConfig(), 1UL, systems, new CommandRegistry());
            Assert.Equal("climate|water|land", sim.SystemSignature());
            sim.Step(8);
            Assert.Equal(361, sim.Oracle.Get<WaterOracleView>().ProcessedThroughGlobalDay);
            Assert.Equal(361, sim.Oracle.Get<LandOracleView>().ProcessedThroughGlobalDay);
        }

        // ------------------------------------------------------------------ 2. 同一个全局日映射

        [Theory]
        [InlineData(1)]
        [InlineData(4)]
        [InlineData(24)]
        public void AllThreeSystemsShareOneGlobalDayMapping_AtEveryTick(int ticksPerDay)
        {
            Chain chain = Chain.Create(13UL, ticksPerDay, FixtureData.Params());
            for (int i = 0; i < 3 * ticksPerDay + 2; i++)
            {
                int tick = (int)chain.Sim.Tick;
                // 已处理的最后一个全局日：游戏日在它的第一个 tick 被处理，tick 0 时只有预热年的最后一天 359
                int processed = 360 + (tick + ticksPerDay - 1) / ticksPerDay - 1;
                Assert.True(chain.W.ProcessedThroughGlobalDay == processed, "tick " + tick + " 水系统的已处理日序号");
                Assert.True(chain.L.ProcessedThroughGlobalDay == processed, "tick " + tick + " 土地系统的已处理日序号");
                int today = chain.C.CurrentGlobalDay;
                Assert.True(today == 360 + tick / ticksPerDay, "tick " + tick + " 气候的「今天」");
                // 日界线之前（tick % TicksPerDay == 0）气候的「今天」是下一个尚未处理的日子；日内则就是已处理的那一天
                Assert.True(today == (tick % ticksPerDay == 0 ? processed + 1 : processed), "tick " + tick + " 三个系统的日序号关系不对");
                chain.Sim.Step();
            }
        }

        // ------------------------------------------------------------------ 3. 逐日因果：水读当天气候，土地读更新后的水

        [Theory]
        [InlineData("13", 6910)]
        [InlineData("20261031", 2520)]
        public void EveryDay_TheSimulationAgreesWithAHandAssembledChain(string seedText, int throughDay)
        {
            ulong seed = ulong.Parse(seedText, System.Globalization.CultureInfo.InvariantCulture);
            Chain chain = Chain.Create(seed);
            ShadowChain shadow = new ShadowChain(seed, FixtureData.Params());
            shadow.StepThrough(359);

            string diff = DayState.Diff(chain.Capture(), shadow.Capture());
            Assert.True(diff == null, "tick 0（预热结束）链与手工链不同：" + diff);

            int floodDays = 0;
            while (chain.ProcessedDay < throughDay)
            {
                int day = chain.StepToNextDay();
                shadow.StepThrough(day);
                DayState actual = chain.Capture();
                diff = DayState.Diff(actual, shadow.Capture());
                Assert.True(diff == null, "seed " + seed + " 全局日 " + day + " 链与手工链不同：" + diff);
                if (actual.Extent > 0) floodDays++;
            }
            Assert.True(floodDays > 0, "测试前提：这段时间内应至少有一个洪水日，否则链上的水与土地后果没有被检验");
        }

        [Fact]
        public void NegativeControl_LandReadingYesterdaysWater_WouldDiffer_SoTheChainTestsAreSensitiveToOrdering()
        {
            // 如果土地读的是「昨天的水」，土地状态在洪水期间会不同。这个对照证明上面的逐日一致性测试对顺序是敏感的。
            ParamFiles files = FixtureData.Params();
            ulong seed = 13UL;
            TerrainData terrain = TerrainGen.Generate(seed, files.ToWorldParams());
            ClimateModel climate = new ClimateModel(seed, files.ToClimateParams());
            WaterModel lagging = new WaterModel(files.ToWaterParams(), terrain);
            LandModel stale = new LandModel(seed, files.ToLandParams(), terrain);
            for (int g = 0; g < 360; g++)
            {
                DayWeather w = climate.Weather(g);
                lagging.StepDay(w.Temperature01C, w.Rain01mm);
            }

            Chain chain = Chain.Create(seed);
            int[] probes = new int[] { 6870, 6876, 6887, 6890, 6893, 6900 };
            int next = 0;
            int differing = 0;
            for (int g = 360; g <= 6900; g++)
            {
                DayWeather w = climate.Weather(g);
                stale.StepDay(lagging, g, w.Rain01mm);          // 土地先读「昨天的水」
                lagging.StepDay(w.Temperature01C, w.Rain01mm);  // 然后水才追上今天
                chain.StepToNextDay();
                if (next < probes.Length && g == probes[next])
                {
                    if (stale.Digest() != chain.L.Digest()) differing++;
                    next++;
                }
            }
            Assert.Equal(probes.Length, differing);
        }

        // ------------------------------------------------------------------ 4. TicksPerDay 等价

        private static List<DayState> RunDaily(ulong seed, int ticksPerDay, int throughDay)
        {
            Chain chain = Chain.Create(seed, ticksPerDay, FixtureData.Params());
            List<DayState> states = new List<DayState>();
            states.Add(chain.Capture());
            while (chain.ProcessedDay < throughDay)
            {
                chain.StepToNextDay();
                states.Add(chain.Capture());
            }
            return states;
        }

        [Fact]
        public void TicksPerDay_1_4_24_ProduceEquivalentDailyResults_ThroughTheSeriousFlood()
        {
            List<DayState> one = RunDaily(13UL, 1, 6900);
            List<DayState> four = RunDaily(13UL, 4, 6900);
            List<DayState> twentyFour = RunDaily(13UL, 24, 6900);
            Assert.Equal(four.Count, one.Count);
            Assert.Equal(four.Count, twentyFour.Count);
            int floodDays = 0;
            for (int i = 0; i < four.Count; i++)
            {
                string d1 = DayState.Diff(four[i], one[i]);
                Assert.True(d1 == null, "全局日 " + four[i].Day + "：TicksPerDay=4 与 1 不同：" + d1);
                string d24 = DayState.Diff(four[i], twentyFour[i]);
                Assert.True(d24 == null, "全局日 " + four[i].Day + "：TicksPerDay=4 与 24 不同：" + d24);
                if (four[i].Extent > 0) floodDays++;
            }
            Assert.True(floodDays >= 18, "测试前提：应包含第 19 年的春汛，洪水日只有 " + floodDays);
        }

        // ------------------------------------------------------------------ 5. 确定性

        [Fact]
        public void SameSeedAndConfig_GiveIdenticalChainResultsAndStateHash_EveryTick()
        {
            Chain a = Chain.Create(20261031UL);
            Chain b = Chain.Create(20261031UL);
            int ticks = 2 * 1440;
            for (int i = 0; i < ticks; i++)
            {
                Assert.True(a.Sim.StateHash() == b.Sim.StateHash(), "tick " + i + " 状态哈希不同");
                a.Sim.Step();
                b.Sim.Step();
            }
            Assert.Equal(a.Sim.StateHash(), b.Sim.StateHash());
            string diff = DayState.Diff(a.Capture(), b.Capture());
            Assert.True(diff == null, "两次运行的链状态不同：" + diff);
        }

        [Fact]
        public void DifferentSeeds_GiveDifferentChainResults()
        {
            List<DayState> a = RunDaily(13UL, 4, 1079);
            List<DayState> b = RunDaily(14UL, 4, 1079);
            Assert.Equal(a.Count, b.Count);
            int landDiffers = 0;
            int stageDiffers = 0;
            int rainDiffers = 0;
            for (int i = 0; i < a.Count; i++)
            {
                if (a[i].LandDigest != b[i].LandDigest) landDiffers++;
                if (a[i].Stage != b[i].Stage) stageDiffers++;
                if (a[i].Rain != b[i].Rain) rainDiffers++;
            }
            Assert.Equal(a.Count, landDiffers);
            Assert.True(stageDiffers > a.Count * 8 / 10, "两个种子的水位在 " + stageDiffers + " / " + a.Count + " 天不同，随机性不足");
            Assert.True(rainDiffers > a.Count / 5, "两个种子的降水几乎相同");
            Chain x = Chain.Create(13UL);
            Chain y = Chain.Create(14UL);
            Assert.NotEqual(x.Sim.StateHash(), y.Sim.StateHash());
        }

        // ------------------------------------------------------------------ 6. 洪水 → 土地后果的完整链路

        [Fact]
        public void FloodChain_ClimateToWaterToInundationToLandEpisodeToSettlement_ForEveryFloodedCell()
        {
            // seed 13 的第 19 年春汛：全局日 6870 起漫溢，6876 峰值，6887 最后一个洪水日，其后残留积水陆续退尽
            LandParams landParams = FixtureData.Params().ToLandParams();
            Chain chain = Chain.Create(13UL);
            chain.StepThroughDay(6865);
            Assert.Equal(0, chain.W.WetCells);
            for (int c = 0; c < Cells; c++) Assert.Equal(0, chain.L.OngoingWetDays(c));

            int first = 6866;
            int last = 6900;
            int days = last - first + 1;
            int[][] depth = new int[days][];
            int[] extent = new int[days];
            List<LandSettlement> observed = new List<LandSettlement>();
            long rainBeforeFlood = 0;
            long meltBeforeFlood = 0;
            for (int g = first; g <= last; g++)
            {
                chain.StepToNextDay();
                int k = g - first;
                depth[k] = new int[Cells];
                extent[k] = chain.W.ExtentCells;
                if (g <= 6870)
                {
                    rainBeforeFlood += chain.C.Weather(g).Rain01mm;
                    meltBeforeFlood += chain.W.LastMelt01mm;
                }
                for (int c = 0; c < Cells; c++)
                {
                    depth[k][c] = chain.W.DepthMm(c);
                    if (depth[k][c] > 0)
                    {
                        // 土地读到的是「更新后的水」：当天有水的格，湿度已饱和，淹水过程已登记且最大水深不小于今天的水深
                        Assert.True(chain.L.MoistureAt(c) == landParams.FloodSaturation, "全局日 " + g + " 格 " + c + " 有水但湿度没有饱和");
                        Assert.True(chain.L.OngoingWetDays(c) > 0 && chain.L.OngoingMaxDepthMm(c) >= depth[k][c], "全局日 " + g + " 格 " + c + " 的淹水过程没有登记");
                    }
                    else
                    {
                        Assert.True(chain.L.OngoingWetDays(c) == 0, "全局日 " + g + " 格 " + c + " 已经无水，淹水过程却没有结算");
                    }
                }
                for (int i = 0; i < chain.L.SettlementCount; i++) observed.Add(chain.L.SettlementAt(i));
            }

            // 因果起点：洪水前几天是降水加融雪，水位越过地形门槛后才有淹没；峰值日淹没整个河漫滩
            Assert.True(rainBeforeFlood > 1000 && meltBeforeFlood > 500, "洪水前 5 天的降水 " + rainBeforeFlood + "、融雪 " + meltBeforeFlood + " 不足以解释洪水");
            Assert.Equal(0, extent[6869 - first]);
            Assert.True(extent[6870 - first] > 0);
            Assert.Equal(311, extent[6876 - first]);

            // 只由水的逐日水深推导出「应该」有哪些结算：每个格每次从有水变无水时结算一次，最大水深与淹水天数由水深序列决定
            List<int[]> expected = new List<int[]>();
            HashSet<int> floodedCells = new HashSet<int>();
            for (int c = 0; c < Cells; c++)
            {
                int run = 0;
                int max = 0;
                for (int k = 0; k < days; k++)
                {
                    int d = depth[k][c];
                    if (d > 0)
                    {
                        run++;
                        if (d > max) max = d;
                        floodedCells.Add(c);
                    }
                    else if (run > 0)
                    {
                        expected.Add(new int[] { first + k, c, max, run });
                        run = 0;
                        max = 0;
                    }
                }
                Assert.Equal(0, run);
            }
            expected.Sort(delegate (int[] a, int[] b) { return a[0] != b[0] ? a[0].CompareTo(b[0]) : a[1].CompareTo(b[1]); });
            List<LandSettlement> sorted = new List<LandSettlement>(observed);
            sorted.Sort(delegate (LandSettlement a, LandSettlement b) { return a.Day != b.Day ? a.Day.CompareTo(b.Day) : a.Cell.CompareTo(b.Cell); });
            Assert.True(expected.Count == sorted.Count, "土地的结算数 " + sorted.Count + " 与水的淹水序列推导出的 " + expected.Count + " 不同");
            Assert.True(floodedCells.Count >= 311, "被淹过的格应不少于峰值日的淹没格数");
            for (int i = 0; i < expected.Count; i++)
            {
                LandSettlement s = sorted[i];
                Assert.True(s.Day == expected[i][0] && s.Cell == expected[i][1] && s.MaxDepthMm == expected[i][2] && s.WetDays == expected[i][3],
                    "第 " + i + " 条结算与水的淹水序列不一致：土地 (日 " + s.Day + ", 格 " + s.Cell + ", 最大水深 " + s.MaxDepthMm + ", 天数 " + s.WetDays
                    + ")，水推导 (日 " + expected[i][0] + ", 格 " + expected[i][1] + ", 最大水深 " + expected[i][2] + ", 天数 " + expected[i][3] + ")");
            }

            // 后果留在土地上，并且只通过现有的土地视图可观察（没有 Ledger）：每个被淹格的最后一条标签与肥力对应它的最后一次结算
            Dictionary<int, LandSettlement> lastByCell = new Dictionary<int, LandSettlement>();
            for (int i = 0; i < sorted.Count; i++) lastByCell[sorted[i].Cell] = sorted[i];
            foreach (KeyValuePair<int, LandSettlement> pair in lastByCell)
            {
                int cell = pair.Key;
                LandSettlement s = pair.Value;
                int n = chain.L.TagCount(cell);
                Assert.True(n >= 1, "格 " + cell + " 没有留下标签");
                LandTag tag = chain.L.TagAt(cell, n - 1);
                int expectedKind = s.Outcome == 2 ? LandTagKind.Silt : (s.Outcome == 3 ? LandTagKind.Scour : LandTagKind.Flooded);
                Assert.True(tag.Kind == expectedKind && tag.Day == s.Day && tag.StrengthMm == s.MaxDepthMm, "格 " + cell + " 的最后一条标签与最后一次结算不符");
                Assert.True(chain.L.FertilityAt(cell) == s.FertilityAfter, "格 " + cell + " 的肥力与最后一次结算不符");
            }
        }

        [Theory]
        [InlineData("13", 6900, 19)]
        [InlineData("20261031", 2520, 6)]
        public void DryWorldCounterfactual_WithoutFloodsTheLandHasNoConsequences(string seedText, int throughDay, int fixtureYears)
        {
            ulong seed = ulong.Parse(seedText, System.Globalization.CultureInfo.InvariantCulture);

            // 对照：正常世界在这段时间里确实有洪水（夹具里的洪水年记录）
            JObject water = FixtureData.Expected("water_seed" + seedText + ".json");
            int normalFloodDays = 0;
            foreach (JToken record in (JArray)water["year_records"])
            {
                if ((int)record["year"] <= fixtureYears) normalFloodDays += (int)record["flood_days"];
            }
            Assert.True(normalFloodDays > 0, "测试前提：正常世界应有洪水");

            JObject edge = FixtureData.Expected("edge_dry_world.json");
            ParamFiles files = FixtureData.Params();
            foreach (JProperty overridden in ((JObject)edge["overrides"]).Properties())
            {
                files.SetOverride(overridden.Name, overridden.Value);
            }
            Chain chain = Chain.Create(seed, 4, files);
            while (chain.ProcessedDay < throughDay)
            {
                chain.StepToNextDay();
                Assert.True(chain.W.ExtentCells == 0, "干旱世界出现洪水，全局日 " + chain.ProcessedDay);
                Assert.True(chain.L.SettlementCount == 0, "干旱世界出现土地结算，全局日 " + chain.ProcessedDay);
            }
            for (int c = 0; c < Cells; c++) Assert.Equal(0, chain.L.TagCount(c));
        }

        // ------------------------------------------------------------------ 7. 预热年

        [Theory]
        [InlineData("13")]
        [InlineData("20261031")]
        public void Spinup_ClimateAndWaterWarmUp_LandStartsFresh_AndTheFirstGameDayContinuesFromTheWarmedUpState(string seedText)
        {
            ulong seed = ulong.Parse(seedText, System.Globalization.CultureInfo.InvariantCulture);
            JObject hydro = FixtureData.Expected("hydro_seed" + seedText + ".json");
            JObject climateFixture = FixtureData.Expected("climate_seed" + seedText + ".json");
            Chain chain = Chain.Create(seed);

            // 气候：预热年（年序号 0）的 360 天天气可读，且与夹具一致
            JArray temp = (JArray)climateFixture["temp"];
            JArray rain = (JArray)climateFixture["rain"];
            for (int g = 0; g < 360; g++)
            {
                DayWeather w = chain.C.Weather(g);
                Assert.True(w.Year == 0 && w.Temperature01C == (int)temp[g] && w.Rain01mm == (int)rain[g], "预热年全局日 " + g + " 的天气与夹具不同");
            }

            // 水：tick 0 的状态就是预热年结束时的状态
            JObject start = (JObject)hydro["state_at_year1_start"];
            Assert.Equal(0L, chain.Sim.Tick);
            Assert.Equal(359, chain.W.ProcessedThroughGlobalDay);
            Assert.True(chain.W.SnowSwe01mm == (long)start["snow"] && chain.W.SoilStore01mm == (long)start["G"] && chain.W.QuickStore01mm == (long)start["R"]
                && chain.W.BaseStore01mm == (long)start["B"] && chain.W.Discharge01mmPerDay == (long)start["Q"], "tick 0 的水状态不是预热结束状态");

            // 土地：没有任何历史，与一个全新的土地模型完全相同
            LandModel fresh = new LandModel(seed, FixtureData.Params().ToLandParams(), chain.Terrain);
            Assert.Equal(fresh.Digest(), chain.L.Digest());
            Assert.Equal(0, chain.L.SettlementCount);
            Assert.Equal(0L, chain.L.MonthRain01mm);
            Assert.Equal(0L, chain.L.MonthEt01mm);

            // 第一个游戏日（全局日 360）：水从预热状态继续，土地从当天开始累计（月累计降水只含这一天，不含预热年）
            chain.Sim.Step();
            Assert.Equal(360, chain.W.ProcessedThroughGlobalDay);
            Assert.Equal(360, chain.L.ProcessedThroughGlobalDay);
            JArray stage = (JArray)hydro["stage"];
            JArray discharge = (JArray)hydro["Q"];
            Assert.Equal((int)stage[360], chain.W.StageMm);
            Assert.Equal((long)discharge[360], chain.W.Discharge01mmPerDay);
            Assert.Equal((long)(int)rain[360], chain.L.MonthRain01mm);
        }

        [Theory]
        [InlineData(97UL)]
        [InlineData(27UL)]
        [InlineData(38UL)]
        [InlineData(90UL)]
        [InlineData(101UL)]
        public void FloodsThatEndedInsideTheWarmupYear_LeaveNoMarkOnTheLand(ulong seed)
        {
            WaterRunResult warmup = WaterRunner.Run(seed, FixtureData.Params(), 0);
            int floodDays = 0;
            for (int g = 0; g < 360; g++)
            {
                if (warmup.Extent[g] > 0) floodDays++;
            }
            Assert.True(floodDays > 0, "测试前提：种子 " + seed + " 在预热年发生洪水");

            Chain chain = Chain.Create(seed);
            Assert.Equal(0, chain.W.WetCells);
            LandModel fresh = new LandModel(seed, FixtureData.Params().ToLandParams(), chain.Terrain);
            Assert.Equal(fresh.Digest(), chain.L.Digest());
            for (int c = 0; c < Cells; c++) Assert.Equal(0, chain.L.TagCount(c));

            // 之后游戏年里的所有标签与结算都发生在游戏开始之后
            chain.StepThroughDay(360 + 720);
            for (int c = 0; c < Cells; c++)
            {
                for (int i = 0; i < chain.L.TagCount(c); i++) Assert.True(chain.L.TagAt(c, i).Day >= 360, "标签早于游戏开始");
            }
        }

        /// <summary>
        /// 观察（Model limitation，详见报告）：预热年的洪水如果在预热年最后一天仍在持续，水是连续的，
        /// 所以第一个游戏日土地会看到仍有水的格，并把它们登记为一次「从游戏第 1 天开始」的淹水过程。
        /// 土地没有处理任何预热日（淹水天数只从全局日 360 起算），但预热洪水的尾巴仍会在游戏第 1 年产生结算。
        /// 这是水的连续性与「土地不参与预热」同时成立时的边界效应，不是实现错误；是否需要抑制它是游戏设计决定。
        /// </summary>
        [Theory]
        [InlineData(1276UL)]
        [InlineData(1990UL)]
        [InlineData(1992UL)]
        [InlineData(2996UL)]
        [InlineData(3531UL)]
        public void AWarmupFloodStillPondingAtTickZero_AppearsAsAGameYearOneEpisode_CountedFromTheFirstGameDay(ulong seed)
        {
            Chain chain = Chain.Create(seed);
            Assert.True(chain.W.WetCells > 0, "测试前提：种子 " + seed + " 在预热结束时仍有积水");
            for (int c = 0; c < Cells; c++)
            {
                Assert.Equal(0, chain.L.OngoingWetDays(c));
                Assert.Equal(0, chain.L.TagCount(c));
            }

            chain.Sim.Step();
            Assert.Equal(360, chain.L.ProcessedThroughGlobalDay);
            int wet = 0;
            for (int c = 0; c < Cells; c++)
            {
                int depth = chain.W.DepthMm(c);
                if (depth > 0)
                {
                    wet++;
                    Assert.True(chain.L.OngoingWetDays(c) == 1 && chain.L.OngoingMaxDepthMm(c) == depth, "格 " + c + " 应从游戏第 1 天起登记为一次新的淹水过程");
                }
            }
            Assert.True(wet > 0, "测试前提：第一个游戏日仍有水");
            Assert.Equal(chain.W.WetCells, wet);

            List<LandSettlement> settlements = new List<LandSettlement>();
            for (int day = 0; day < 80; day++)
            {
                chain.StepToNextDay();
                for (int i = 0; i < chain.L.SettlementCount; i++) settlements.Add(chain.L.SettlementAt(i));
            }
            Assert.True(settlements.Count > 0, "预热洪水的尾巴应在游戏第 1 年里结算");
            for (int i = 0; i < settlements.Count; i++)
            {
                Assert.True(settlements[i].Day >= 361, "结算不应早于游戏第 2 天");
                Assert.True(settlements[i].WetDays <= settlements[i].Day - 360, "淹水天数只应从游戏第 1 天（全局日 360）起算，不含预热年");
            }
        }
    }
}
