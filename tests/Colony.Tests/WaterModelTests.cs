using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Colony.Core.Kernel;
using Colony.Core.World;
using Colony.IO;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Colony.Tests
{
    /// <summary>水模型的确定性、物理不变量、淹没传播、退水、边界与序列化。这些是性质测试，不依赖夹具里的具体数值。</summary>
    public class WaterModelTests
    {
        private static WaterParams V0()
        {
            return FixtureData.Params().ToWaterParams();
        }

        private static TerrainData Terrain(ulong seed)
        {
            return TerrainGen.Generate(seed, FixtureData.Params().ToWorldParams());
        }

        private static ParamFiles EdgeFiles(string name)
        {
            JObject fixture = FixtureData.Expected("edge_" + name + ".json");
            ParamFiles files = FixtureData.Params();
            foreach (JProperty overridden in ((JObject)fixture["overrides"]).Properties())
            {
                files.SetOverride(overridden.Name, overridden.Value);
            }
            return files;
        }

        /// <summary>运行到某个全局日（含）为止，返回水模型本身。</summary>
        private static WaterModel RunModel(ulong seed, ParamFiles files, int throughGlobalDay)
        {
            TerrainData terrain = TerrainGen.Generate(seed, files.ToWorldParams());
            ClimateModel climate = new ClimateModel(seed, files.ToClimateParams());
            WaterModel model = new WaterModel(files.ToWaterParams(), terrain);
            for (int g = 0; g <= throughGlobalDay; g++)
            {
                DayWeather w = climate.Weather(g);
                model.StepDay(w.Temperature01C, w.Rain01mm);
            }
            return model;
        }

        [Fact]
        public void Rating_InterpolatesExtrapolatesAndIsMonotone()
        {
            WaterParams p = V0();
            Assert.Equal(300, p.StageOf(0));
            Assert.Equal(300, p.StageOf(-5));
            Assert.Equal(900, p.StageOf(40));
            Assert.Equal(1500, p.StageOf(120));
            Assert.Equal(4400, p.StageOf(500));
            Assert.Equal(5066, p.StageOf(600));
            Assert.Equal(6667733, p.StageOf(1000000));
            for (int i = 0; i < p.RatingQ01mmPerDay.Length; i++)
            {
                Assert.Equal(p.RatingStageMm[i], p.StageOf(p.RatingQ01mmPerDay[i]));
            }
            int previous = p.StageOf(0);
            for (long q = 1; q <= 3000; q++)
            {
                int stage = p.StageOf(q);
                Assert.True(stage >= previous, "流量 " + q + " 处水位下降");
                previous = stage;
            }
        }

        [Fact]
        public void StageClass_BoundariesAreInclusiveOnTheUpperSide()
        {
            WaterParams p = V0();
            Assert.Equal(0, p.StageClass(1500));
            Assert.Equal(1, p.StageClass(1501));
            Assert.Equal(1, p.StageClass(2500));
            Assert.Equal(2, p.StageClass(2501));
            Assert.Equal(2, p.StageClass(3500));
            Assert.Equal(3, p.StageClass(3501));
            Assert.Equal(0, p.StageClass(0));
        }

        [Fact]
        public void SameInputs_ProduceIdenticalRuns_AndSeparateRunsAgree()
        {
            ulong[] seeds = new ulong[] { 0UL, 13UL, 20261031UL, ulong.MaxValue };
            for (int i = 0; i < seeds.Length; i++)
            {
                WaterRunResult a = WaterRunner.Run(seeds[i], FixtureData.Params(), 3);
                WaterRunResult b = WaterRunner.Run(seeds[i], FixtureData.Params(), 3);
                Assert.Equal(a.Snow, b.Snow);
                Assert.Equal(a.Soil, b.Soil);
                Assert.Equal(a.Quick, b.Quick);
                Assert.Equal(a.Base, b.Base);
                Assert.Equal(a.Discharge, b.Discharge);
                Assert.Equal(a.Stage, b.Stage);
                Assert.Equal(a.Extent, b.Extent);
                Assert.Equal(a.Wet, b.Wet);
                Assert.Equal(WaterCompare.Digest(a), WaterCompare.Digest(b));
            }
        }

        [Fact]
        public void DifferentSeeds_ProduceDifferentHydrology()
        {
            HashSet<ulong> digests = new HashSet<ulong>();
            for (ulong seed = 1; seed <= 20; seed++) digests.Add(WaterCompare.Digest(WaterRunner.Run(seed, FixtureData.Params(), 2)));
            Assert.Equal(20, digests.Count);
        }

        [Fact]
        public void PhysicalInvariants_HoldOverManySeedsAndYears()
        {
            ParamFiles files = FixtureData.Params();
            for (ulong seed = 1; seed <= 60; seed++)
            {
                WaterRunResult r = WaterRunner.Run(seed, files, 10);
                ClimateModel climate = new ClimateModel(seed, files.ToClimateParams());
                WaterParams p = r.Params;
                TerrainData t = r.Terrain;
                int nonRiver = 0;
                for (int c = 0; c < t.Width * t.Height; c++)
                {
                    if (!t.River[c]) nonRiver++;
                }

                long cumulativeSnowfall = 0;
                long cumulativeMelt = 0;
                int runningMaxStage = 0;
                for (int g = 0; g < r.Days; g++)
                {
                    if (r.Stage[g] > runningMaxStage) runningMaxStage = r.Stage[g];
                    string tag = "seed " + seed + " 全局日 " + g;
                    Assert.True(r.Snow[g] >= 0 && r.Soil[g] >= 0 && r.Quick[g] >= 0 && r.Base[g] >= 0 && r.Discharge[g] >= 0, tag + " 出现负的蓄量或流量");
                    Assert.True(r.Soil[g] <= p.SoilCapacity01mm, tag + " 土壤蓄水超过容量");
                    Assert.True(r.Stage[g] >= p.RatingStageMm[0], tag + " 水位低于评级表起点");
                    Assert.True(r.Melt[g] >= 0, tag + " 融雪为负");

                    DayWeather w = climate.Weather(g);
                    if (w.Temperature01C < p.SnowBelow01C) cumulativeSnowfall += w.Rain01mm;
                    cumulativeMelt += r.Melt[g];
                    Assert.True(cumulativeMelt <= cumulativeSnowfall, tag + " 累计融雪超过累计降雪");

                    if (g > 0 && r.Discharge[g] != r.Discharge[g - 1])
                    {
                        Assert.True((r.Discharge[g] > r.Discharge[g - 1]) == (r.Stage[g] > r.Stage[g - 1]), tag + " 流量与水位变化方向不一致");
                    }

                    Assert.True(r.Extent[g] <= r.Wet[g] && r.Wet[g] <= nonRiver, tag + " 淹没格数、有水格数与非河道格数的关系不对");
                    if (r.Stage[g] <= t.FloodThreshold) Assert.True(r.Extent[g] == 0, tag + " 水位不超过首个会被淹的水位却有淹没");
                    if (r.Extent[g] > 0)
                    {
                        Assert.True(r.ExtentDepth[g] >= r.Extent[g], tag + " 淹没水深之和小于淹没格数");
                        Assert.True(r.MaxWet[g] >= 1 && r.MaxWet[g] <= runningMaxStage, tag + " 最大水深越界（超过此前出现过的最高水位）");
                    }
                    else
                    {
                        Assert.True(r.ExtentDepth[g] == 0, tag + " 无淹没却有淹没水深");
                    }
                }
            }
        }

        [Fact]
        public void FloodedCells_AreConnectedToTheRiver_AndGrowMonotonicallyWithStage()
        {
            WaterParams p = V0();
            for (ulong seed = 1; seed <= 40; seed++)
            {
                TerrainData t = Terrain(seed);
                int w = t.Width;
                int h = t.Height;
                bool[] previous = new bool[w * h];
                for (int stage = 1400; stage <= 4600; stage += 100)
                {
                    WaterModel model = new WaterModel(p, t);
                    model.UpdateGrid(stage);
                    bool[] flooded = new bool[w * h];
                    int count = 0;
                    for (int c = 0; c < w * h; c++)
                    {
                        if (model.DepthMm(c) > 0)
                        {
                            flooded[c] = true;
                            count++;
                            Assert.True(!t.River[c], "seed " + seed + " 水位 " + stage + " 河道格被记为淹没");
                            Assert.True(model.DepthMm(c) == stage - t.Rel[c], "seed " + seed + " 格 " + c + " 水深不等于水位减相对高程");
                        }
                    }
                    Assert.Equal(count, model.ExtentCells);
                    Assert.Equal(count, model.WetCells);

                    // 从河道出发，只经过被淹格，必须能到达每一个被淹格
                    bool[] reached = new bool[w * h];
                    Stack<int> stack = new Stack<int>();
                    for (int c = 0; c < w * h; c++)
                    {
                        if (t.River[c])
                        {
                            reached[c] = true;
                            stack.Push(c);
                        }
                    }
                    int reachedFlooded = 0;
                    while (stack.Count > 0)
                    {
                        int c = stack.Pop();
                        int cx = c % w;
                        int cy = c / w;
                        for (int dir = 0; dir < 4; dir++)
                        {
                            int nx = cx;
                            int ny = cy;
                            if (dir == 0) ny = cy - 1;
                            else if (dir == 1) nx = cx + 1;
                            else if (dir == 2) ny = cy + 1;
                            else nx = cx - 1;
                            if (nx < 0 || nx >= w || ny < 0 || ny >= h) continue;
                            int n = ny * w + nx;
                            if (!reached[n] && flooded[n])
                            {
                                reached[n] = true;
                                reachedFlooded++;
                                stack.Push(n);
                            }
                        }
                    }
                    Assert.True(reachedFlooded == count, "seed " + seed + " 水位 " + stage + "：有 " + (count - reachedFlooded) + " 个被淹格不与河道连通");

                    for (int c = 0; c < w * h; c++)
                    {
                        if (previous[c]) Assert.True(flooded[c], "seed " + seed + " 水位升高后格 " + c + " 反而不再被淹");
                    }
                    previous = flooded;
                }
            }
        }

        [Fact]
        public void FloodThreshold_IsExactlyWhereFloodingStarts()
        {
            WaterParams p = V0();
            for (ulong seed = 1; seed <= 100; seed++)
            {
                TerrainData t = Terrain(seed);
                WaterModel at = new WaterModel(p, t);
                at.UpdateGrid(t.FloodThreshold);
                Assert.True(at.ExtentCells == 0 && at.WetCells == 0 && !at.IsFloodDay, "seed " + seed + " 水位等于首个会被淹的水位时不应有淹没");
                WaterModel above = new WaterModel(p, t);
                above.UpdateGrid(t.FloodThreshold + 1);
                Assert.True(above.ExtentCells >= 1 && above.IsFloodDay, "seed " + seed + " 水位刚高于首个会被淹的水位时应至少淹一格");
            }
        }

        [Fact]
        public void Recession_DrainsEveryCellBySoilRate_UntilDry()
        {
            WaterParams p = V0();
            TerrainData t = Terrain(20261031UL);
            WaterModel model = new WaterModel(p, t);
            model.UpdateGrid(3000);
            Assert.True(model.ExtentCells > 100, "测试前提：3000 mm 水位应淹没大片地形");
            int cells = t.Width * t.Height;
            int[] before = new int[cells];
            for (int c = 0; c < cells; c++) before[c] = model.DepthMm(c);

            for (int day = 1; day <= 40; day++)
            {
                model.UpdateGrid(1000);
                Assert.Equal(0, model.ExtentCells);
                Assert.False(model.IsFloodDay);
                int wet = 0;
                for (int c = 0; c < cells; c++)
                {
                    int expected = before[c] - p.DrainMmPerDay[t.Soil[c]];
                    if (expected < 0) expected = 0;
                    Assert.True(model.DepthMm(c) == expected, "退水第 " + day + " 天，格 " + c + " 水深期望 " + expected + "，实际 " + model.DepthMm(c));
                    before[c] = expected;
                    if (expected > 0) wet++;
                }
                Assert.Equal(wet, model.WetCells);
            }
            Assert.Equal(0, model.WetCells);
        }

        [Fact]
        public void Recession_InADailyRun_NeverIncreasesWetCellsWithoutANewOverbank()
        {
            for (ulong seed = 1; seed <= 15; seed++)
            {
                WaterRunResult r = WaterRunner.Run(seed, FixtureData.Params(), 30);
                for (int g = 1; g < r.Days; g++)
                {
                    if (r.Extent[g] == 0) Assert.True(r.Wet[g] <= r.Wet[g - 1], "seed " + seed + " 全局日 " + g + " 无漫溢时有水格数上升");
                }
            }
        }

        [Fact]
        public void FastRiseSlowRecession_ShowsInTheFlowSeries()
        {
            // 春汛的流量过程：涨水快（融雪加暴雨叠加，几天内陡涨），退水慢（快库与慢库逐日缓慢释放）。
            // 以 seed 13 的第 19 年春汛为例（峰值日 = 全局日 6876）：流量从峰值的 10% 涨到峰值用 8 天，从峰值回落到 10% 用 21 天。
            WaterRunResult r = WaterRunner.Run(13UL, FixtureData.Params(), 20);
            int peak = 6876;
            long peakQ = r.Discharge[peak];
            for (int g = peak - 30; g <= peak + 30; g++)
            {
                Assert.True(r.Discharge[g] <= peakQ, "全局日 " + g + " 的流量超过了峰值日");
            }
            int rise = 0;
            while (r.Discharge[peak - rise - 1] * 10 >= peakQ) rise++;
            int fall = 0;
            while (r.Discharge[peak + fall] * 10 > peakQ) fall++;
            Assert.True(rise >= 3 && rise <= 10, "涨水用了 " + rise + " 天，不算「快」");
            Assert.True(fall >= 15, "回落到峰值的 10% 只用了 " + fall + " 天，退水不够缓慢");
            Assert.True(fall > 2 * rise, "退水（" + fall + " 天）应明显慢于涨水（" + rise + " 天）");
            Assert.True(peakQ > 50 * r.Discharge[peak - 10], "峰值流量应远大于 10 天前的基流");
        }

        [Fact]
        public void ExtremeParameterWorlds_StayPhysical()
        {
            // 干旱：没有降水补给，流量逐步衰减到接近 0，也没有洪水
            WaterRunResult dry = WaterRunner.Run(20261031UL, EdgeFiles("dry_world"), 3);
            Assert.True(dry.Discharge[dry.Days - 1] < 20, "干旱世界 3 年后流量仍是 " + dry.Discharge[dry.Days - 1]);
            for (int g = 0; g < dry.Days; g++) Assert.True(dry.Extent[g] == 0, "干旱世界出现洪水，全局日 " + g);

            // 严寒：积雪只增不融，没有洪水
            WaterRunResult cold = WaterRunner.Run(20261031UL, EdgeFiles("cold_world"), 3);
            Assert.True(cold.Snow[cold.Days - 1] > 0, "严寒世界没有积雪");
            for (int g = 0; g < cold.Days; g++) Assert.True(cold.Extent[g] == 0 && cold.Melt[g] == 0, "严寒世界出现融雪或洪水，全局日 " + g);

            // 酷热：从不积雪
            WaterRunResult hot = WaterRunner.Run(20261031UL, EdgeFiles("hot_world"), 3);
            for (int g = 0; g < hot.Days; g++) Assert.True(hot.Snow[g] == 0, "酷热世界出现积雪，全局日 " + g);

            // 巨洪：评级曲线外推，淹没格数永远不超过全部非河道格
            WaterRunResult huge = WaterRunner.Run(20261031UL, EdgeFiles("huge_flood"), 3);
            int nonRiver = 0;
            for (int c = 0; c < huge.Terrain.Width * huge.Terrain.Height; c++)
            {
                if (!huge.Terrain.River[c]) nonRiver++;
            }
            for (int g = 0; g < huge.Days; g++) Assert.True(huge.Extent[g] <= nonRiver, "巨洪世界淹没格数超过非河道格数");
        }

        [Fact]
        public void Guards_RejectNullsOutOfRangeCellsAndInvalidParameters()
        {
            WaterParams p = V0();
            TerrainData t = Terrain(1UL);
            Assert.Throws<ArgumentNullException>(() => new WaterModel(null, t));
            Assert.Throws<ArgumentNullException>(() => new WaterModel(p, null));
            WaterModel model = new WaterModel(p, t);
            Assert.Throws<ArgumentOutOfRangeException>(() => model.DepthMm(-1));
            Assert.Throws<ArgumentOutOfRangeException>(() => model.DepthMm(t.Width * t.Height));

            WaterParams bad = V0();
            bad.SoilCapacity01mm = 0;
            Assert.Throws<ArgumentException>(() => new WaterModel(bad, t));
        }

        [Fact]
        public void InitialState_IsTheReferenceHardCodedStartingState()
        {
            WaterModel model = new WaterModel(V0(), Terrain(1UL));
            Assert.Equal(0L, model.SnowSwe01mm);
            Assert.Equal((long)WaterModel.InitialSoilStore01mm, model.SoilStore01mm);
            Assert.Equal(0L, model.QuickStore01mm);
            Assert.Equal((long)WaterModel.InitialBaseStore01mm, model.BaseStore01mm);
            Assert.Equal(0L, model.Discharge01mmPerDay);
            Assert.Equal(0, model.ExtentCells);
            Assert.Equal(0, model.WetCells);
            Assert.False(model.IsFloodDay);
            Assert.Equal(300, model.StageMm);
        }

        private static byte[] Write(WaterModel model)
        {
            using (MemoryStream ms = new MemoryStream())
            using (BinaryWriter writer = new BinaryWriter(ms))
            {
                BinarySerializer s = new BinarySerializer(writer);
                model.Serialize(s);
                writer.Flush();
                return ms.ToArray();
            }
        }

        private static void Read(WaterModel model, byte[] bytes)
        {
            using (MemoryStream ms = new MemoryStream(bytes, false))
            using (BinaryReader reader = new BinaryReader(ms))
            {
                model.Serialize(new BinarySerializer(reader));
            }
        }

        private static ulong Hash(WaterModel model)
        {
            HashSerializer hasher = new HashSerializer();
            model.Serialize(hasher);
            return hasher.Hash;
        }

        [Fact]
        public void Serialization_RoundTripsMidFlood_AndTheRestoredModelContinuesIdentically()
        {
            ParamFiles files = FixtureData.Params();
            WaterModel original = RunModel(13UL, files, 6876);
            Assert.True(original.IsFloodDay && original.WetCells > 200, "测试前提：应停在洪水峰值日");
            byte[] bytes = Write(original);

            WaterModel restored = new WaterModel(files.ToWaterParams(), Terrain(13UL));
            Read(restored, bytes);
            Assert.Equal(Hash(original), Hash(restored));
            Assert.Equal(original.ExtentCells, restored.ExtentCells);
            Assert.Equal(original.ExtentDepthSum, restored.ExtentDepthSum);
            Assert.Equal(original.WetCells, restored.WetCells);
            Assert.Equal(original.MaxWetDepthMm, restored.MaxWetDepthMm);
            Assert.Equal(original.StageMm, restored.StageMm);

            ClimateModel climate = new ClimateModel(13UL, files.ToClimateParams());
            for (int g = 6877; g <= 6910; g++)
            {
                DayWeather w = climate.Weather(g);
                original.StepDay(w.Temperature01C, w.Rain01mm);
                restored.StepDay(w.Temperature01C, w.Rain01mm);
                Assert.True(Hash(original) == Hash(restored), "读回后继续运行，全局日 " + g + " 状态哈希开始不同");
            }
            Assert.Equal(0, original.ExtentCells);
        }

        private static byte[] Handmade(int wetCount, int[] pairs)
        {
            using (MemoryStream ms = new MemoryStream())
            using (BinaryWriter writer = new BinaryWriter(ms))
            {
                for (int i = 0; i < 7; i++) writer.Write(0L);
                writer.Write(0);
                writer.Write(0L);
                writer.Write(wetCount);
                for (int i = 0; i < pairs.Length; i++) writer.Write(pairs[i]);
                writer.Flush();
                return ms.ToArray();
            }
        }

        [Fact]
        public void Serialization_RejectsCorruptWaterState()
        {
            ParamFiles files = FixtureData.Params();
            TerrainData t = Terrain(1UL);
            int cells = t.Width * t.Height;

            Assert.Throws<InvalidDataException>(() => Read(new WaterModel(files.ToWaterParams(), t), Handmade(-1, new int[0])));
            Assert.Throws<InvalidDataException>(() => Read(new WaterModel(files.ToWaterParams(), t), Handmade(cells + 1, new int[0])));
            Assert.Throws<InvalidDataException>(() => Read(new WaterModel(files.ToWaterParams(), t), Handmade(1, new int[] { cells, 5 })));
            Assert.Throws<InvalidDataException>(() => Read(new WaterModel(files.ToWaterParams(), t), Handmade(1, new int[] { -1, 5 })));
            Assert.Throws<InvalidDataException>(() => Read(new WaterModel(files.ToWaterParams(), t), Handmade(1, new int[] { 10, 0 })));
            Assert.Throws<InvalidDataException>(() => Read(new WaterModel(files.ToWaterParams(), t), Handmade(2, new int[] { 10, 5, 9, 5 })));
            Assert.Throws<InvalidDataException>(() => Read(new WaterModel(files.ToWaterParams(), t), Handmade(2, new int[] { 10, 5, 10, 5 })));

            // 合法的手工数据可以读入
            WaterModel ok = new WaterModel(files.ToWaterParams(), t);
            Read(ok, Handmade(2, new int[] { 10, 5, 20, 7 }));
            Assert.Equal(2, ok.WetCells);
            Assert.Equal(5, ok.DepthMm(10));
            Assert.Equal(7, ok.DepthMm(20));
            Assert.Equal(0, ok.DepthMm(11));
        }

        [Fact]
        public void Serialization_IsCanonical_ReadThenWriteGivesTheSameBytes()
        {
            // 有水格以稀疏列表、按格下标升序写出：先淹后退得到的残留积水状态，读回再写出必须逐字节相同
            WaterParams p = V0();
            TerrainData t = Terrain(20261031UL);
            WaterModel a = new WaterModel(p, t);
            a.UpdateGrid(3000);
            a.UpdateGrid(1000);
            Assert.True(a.WetCells > 0 && a.ExtentCells == 0, "测试前提：应处于只剩残留积水的状态");
            byte[] first = Write(a);

            WaterModel b = new WaterModel(p, t);
            Read(b, first);
            Assert.Equal(first, Write(b));
            Assert.Equal(Hash(a), Hash(b));
        }
    }
}
