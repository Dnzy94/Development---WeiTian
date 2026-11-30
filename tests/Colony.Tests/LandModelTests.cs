using System;
using System.Collections.Generic;
using System.IO;
using Colony.Core.Kernel;
using Colony.Core.World;
using Colony.IO;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Colony.Tests
{
    /// <summary>
    /// 土地模型：确定性、初始状态、数值与标签不变量、淹水结算规则（含冻结夹具里没有出现的 SCOUR 路径）、
    /// 标签环形缓冲、月更新、边界与极端参数、序列化。性质与合成场景测试，不依赖夹具里的具体数值。
    /// </summary>
    public class LandModelTests
    {
        private const int Cells = 32 * 32;

        private sealed class Rig
        {
            public TerrainData Terrain;
            public LandParams Params;
            public WaterModel Water;
            public LandModel Land;
            public int Day = ClimateSystem.FirstGameYear * ClimateModel.DaysPerYear;
            public List<LandSettlement> Settlements = new List<LandSettlement>();
        }

        private static Rig NewRig(ulong seed, ParamFiles files)
        {
            Rig r = new Rig();
            r.Terrain = TerrainGen.Generate(seed, files.ToWorldParams());
            r.Params = files.ToLandParams();
            r.Water = new WaterModel(files.ToWaterParams(), r.Terrain);
            r.Land = new LandModel(seed, r.Params, r.Terrain);
            return r;
        }

        private static Rig NewRig(ulong seed)
        {
            return NewRig(seed, FixtureData.Params());
        }

        /// <summary>合成的一天：水面直接取指定水位，再推进土地一天。</summary>
        private static void SyntheticDay(Rig r, int stageMm, int rain01mm)
        {
            r.Water.UpdateGrid(stageMm);
            r.Land.StepDay(r.Water, r.Day, rain01mm);
            for (int i = 0; i < r.Land.SettlementCount; i++) r.Settlements.Add(r.Land.SettlementAt(i));
            r.Day++;
        }

        private static int Clamp(int v)
        {
            return v < 0 ? 0 : (v > 1000 ? 1000 : v);
        }

        private static ParamFiles With(string path, JToken value)
        {
            ParamFiles files = FixtureData.Params();
            files.SetOverride(path, value);
            return files;
        }

        [Fact]
        public void InitialState_FollowsTheDocumentedFormulas_AndHasNoHistory()
        {
            LandParams p = FixtureData.Params().ToLandParams();
            for (ulong seed = 1; seed <= 20; seed++)
            {
                Rig r = NewRig(seed);
                for (int c = 0; c < Cells; c++)
                {
                    int drain = p.DrainageBySoilPermille[r.Terrain.Soil[c]];
                    Assert.True(r.Land.Moisture(c) == 700 - drain * 400 / 1000, "seed " + seed + " 格 " + c + " 初始湿度公式不符");
                    Assert.True(r.Land.Vegetation(c) == p.TargetByClass[r.Terrain.Cls[c]] * p.SeasonFactorPermille[0] / 1000, "seed " + seed + " 格 " + c + " 初始植被公式不符");
                    Assert.True(r.Land.Fertility(c) >= 0 && r.Land.Fertility(c) <= 1000, "初始肥力越界");
                    Assert.Equal(0, r.Land.TagCount(c));
                    Assert.Equal(0, r.Land.OngoingWetDays(c));
                    Assert.Equal(0, r.Land.OngoingMaxDepthMm(c));
                }
                Assert.Equal(0, r.Land.SettlementCount);
                Assert.Equal(0L, r.Land.MonthRain01mm);
                Assert.Equal(0L, r.Land.MonthEt01mm);
            }
        }

        [Fact]
        public void SameInputs_ProduceTheSameDigest_DifferentSeedsProduceDifferentLand()
        {
            ulong[] seeds = new ulong[] { 0UL, 1UL, 13UL, 20261031UL, ulong.MaxValue };
            for (int i = 0; i < seeds.Length; i++)
            {
                LandRunResult a = LandRunner.Run(seeds[i], FixtureData.Params(), 3);
                LandRunResult b = LandRunner.Run(seeds[i], FixtureData.Params(), 3);
                Assert.Equal(a.Land.Digest(), b.Land.Digest());
            }
            HashSet<ulong> digests = new HashSet<ulong>();
            for (ulong seed = 1; seed <= 20; seed++) digests.Add(NewRig(seed).Land.Digest());
            Assert.Equal(20, digests.Count);
        }

        [Fact]
        public void Invariants_HoldOverManySeedsAndYears_ForValuesTagsAndSettlements()
        {
            for (ulong seed = 1; seed <= 30; seed++)
            {
                LandRunResult r = LandRunner.Run(seed, FixtureData.Params(), 10);
                LandParams p = r.Params;
                TerrainData t = r.Terrain;
                for (int c = 0; c < Cells; c++)
                {
                    string tag = "seed " + seed + " 格 " + c;
                    Assert.True(r.Land.Fertility(c) >= 0 && r.Land.Fertility(c) <= 1000, tag + " 肥力越界");
                    Assert.True(r.Land.Moisture(c) >= 0 && r.Land.Moisture(c) <= 1000, tag + " 湿度越界");
                    Assert.True(r.Land.Vegetation(c) >= 0 && r.Land.Vegetation(c) <= 1000, tag + " 植被越界");
                    int count = r.Land.TagCount(c);
                    Assert.True(count <= p.MaxTagsPerCell, tag + " 标签数超过上限");
                    int previousDay = -1;
                    for (int i = 0; i < count; i++)
                    {
                        LandTag t1 = r.Land.TagAt(c, i);
                        Assert.True(t1.Kind >= LandTagKind.Flooded && t1.Kind <= LandTagKind.Scour, tag + " 标签种类非法");
                        Assert.True(t1.Day >= ClimateSystem.FirstGameYear * ClimateModel.DaysPerYear, tag + " 标签日期早于游戏开始（土地不应参与预热年）");
                        Assert.True(t1.Day >= previousDay, tag + " 标签日期不是非递减");
                        previousDay = t1.Day;
                        if (t1.Kind != LandTagKind.Flooded && i > 0)
                        {
                            LandTag before = r.Land.TagAt(c, i - 1);
                            Assert.True(before.Kind == LandTagKind.Flooded && before.Day == t1.Day && before.StrengthMm == t1.StrengthMm, tag + " 淤积或冲刷标签前面应紧跟同一次的 FLOODED 标签");
                        }
                    }
                }

                int previousSettlementDay = -1;
                int previousSettlementCell = -1;
                for (int i = 0; i < r.Settlements.Count; i++)
                {
                    LandSettlement s = r.Settlements[i];
                    string tag = "seed " + seed + " 第 " + i + " 条结算";
                    Assert.True(s.Day >= ClimateSystem.FirstGameYear * ClimateModel.DaysPerYear, tag + " 早于游戏开始");
                    if (s.Day == previousSettlementDay) Assert.True(s.Cell > previousSettlementCell, tag + " 同一天内的结算不是按格下标升序");
                    previousSettlementDay = s.Day;
                    previousSettlementCell = s.Cell;
                    Assert.True(s.NearChannel == (t.Dlat[s.Cell] <= p.ScourNearChannelCells), tag + " 近河道判定与地形不符");
                    Assert.True(s.WetDays >= 1 && s.MaxDepthMm >= 1, tag + " 淹水天数或最大水深非正");

                    bool scour = s.MaxDepthMm >= p.ScourDepthMm && s.NearChannel;
                    bool silt = !scour && s.MaxDepthMm <= p.SiltMaxDepthMm;
                    Assert.True(s.Outcome == (scour ? 3 : (silt ? 2 : 0)), tag + " 结算结果与规则不符");
                    int expectedFertility = s.FertilityBefore;
                    if (scour) expectedFertility = Clamp(s.FertilityBefore - p.ScourLoss);
                    else if (silt) expectedFertility = Clamp(s.FertilityBefore + p.SiltGain);
                    Assert.True(s.FertilityAfter == expectedFertility, tag + " 肥力变化不符：期望 " + expectedFertility + "，实际 " + s.FertilityAfter);
                    int expectedVegetation = s.WetDays >= p.VegDamageDays ? Clamp(s.VegetationBefore - p.VegDamage) : s.VegetationBefore;
                    Assert.True(s.VegetationAfter == expectedVegetation, tag + " 植被变化不符：期望 " + expectedVegetation + "，实际 " + s.VegetationAfter);
                }
            }
        }

        [Fact]
        public void SiltScenario_ShallowFloodsWithVaryingDurationsSettleAsSiltWithOptionalVegetationDamage()
        {
            Rig r = NewRig(20261031UL);
            LandParams p = r.Params;
            SyntheticDay(r, 3000, 0);
            for (int c = 0; c < Cells; c++)
            {
                if (r.Water.DepthMm(c) > 0) Assert.True(r.Land.Moisture(c) == p.FloodSaturation, "有水的格湿度应立即饱和，格 " + c);
            }
            SyntheticDay(r, 3000, 0);
            SyntheticDay(r, 3000, 0);
            for (int i = 0; i < 45; i++) SyntheticDay(r, 1000, 0);

            Assert.True(r.Settlements.Count > 200, "合成洪水应使大片格子被淹，结算只有 " + r.Settlements.Count + " 条");
            int damaged = 0;
            int undamaged = 0;
            for (int i = 0; i < r.Settlements.Count; i++)
            {
                LandSettlement s = r.Settlements[i];
                Assert.True(s.Outcome == 2, "最大水深 " + s.MaxDepthMm + " mm 不应触发冲刷或只记 FLOODED");
                Assert.True(s.FertilityAfter == Math.Min(1000, s.FertilityBefore + p.SiltGain), "淤积量不符");
                Assert.True(s.MaxDepthMm == 3000 - r.Terrain.Rel[s.Cell], "最大水深应等于首日水位减相对高程，格 " + s.Cell);
                Assert.True(s.WetDays >= 3, "水位保持 3 天，淹水天数不应少于 3");
                if (s.WetDays >= p.VegDamageDays)
                {
                    damaged++;
                    Assert.True(s.VegetationAfter == Clamp(s.VegetationBefore - p.VegDamage), "淹水 >= " + p.VegDamageDays + " 天应损伤植被");
                }
                else
                {
                    undamaged++;
                    Assert.True(s.VegetationAfter == s.VegetationBefore, "淹水不足 " + p.VegDamageDays + " 天不应损伤植被");
                }
                int n = r.Land.TagCount(s.Cell);
                Assert.True(n >= 2, "格 " + s.Cell + " 应有 FLOODED 与 SILT 两条标签");
                LandTag last = r.Land.TagAt(s.Cell, n - 1);
                LandTag before = r.Land.TagAt(s.Cell, n - 2);
                Assert.True(before.Kind == LandTagKind.Flooded && last.Kind == LandTagKind.Silt && last.Day == s.Day && last.StrengthMm == s.MaxDepthMm, "标签与结算不一致，格 " + s.Cell);
            }
            Assert.True(damaged > 0 && undamaged > 0, "场景应同时包含淹水 >= 5 天与 < 5 天的格子：损伤 " + damaged + "，未损伤 " + undamaged);
            for (int c = 0; c < Cells; c++) Assert.Equal(0, r.Land.OngoingWetDays(c));
        }

        [Fact]
        public void ScourScenario_DeepNearChannelFloodsScour_ShallowOnesSilt_TheRestAreOnlyMarkedFlooded()
        {
            // 冻结夹具里 SCOUR 一次也没有发生（ADR-0011 的已知限制）。这里用 4500 mm 的极端水位走通 SCOUR 路径。
            Rig r = NewRig(20261031UL);
            LandParams p = r.Params;
            SyntheticDay(r, 4500, 0);
            for (int i = 0; i < 80; i++) SyntheticDay(r, 1000, 0);

            int scour = 0;
            int silt = 0;
            int flooded = 0;
            for (int i = 0; i < r.Settlements.Count; i++)
            {
                LandSettlement s = r.Settlements[i];
                bool near = r.Terrain.Dlat[s.Cell] <= p.ScourNearChannelCells;
                Assert.True(s.NearChannel == near);
                int n = r.Land.TagCount(s.Cell);
                if (s.MaxDepthMm >= p.ScourDepthMm && near)
                {
                    scour++;
                    Assert.True(s.Outcome == 3 && s.FertilityAfter == Clamp(s.FertilityBefore - p.ScourLoss), "冲刷结算不符，格 " + s.Cell);
                    Assert.True(n == 2 && r.Land.TagAt(s.Cell, 0).Kind == LandTagKind.Flooded && r.Land.TagAt(s.Cell, 1).Kind == LandTagKind.Scour, "冲刷应留下 FLOODED 与 SCOUR，且没有 SILT，格 " + s.Cell);
                }
                else if (s.MaxDepthMm <= p.SiltMaxDepthMm)
                {
                    silt++;
                    Assert.True(s.Outcome == 2 && r.Land.TagAt(s.Cell, 1).Kind == LandTagKind.Silt, "淤积结算不符，格 " + s.Cell);
                }
                else
                {
                    flooded++;
                    Assert.True(s.Outcome == 0 && s.FertilityAfter == s.FertilityBefore && n == 1 && r.Land.TagAt(s.Cell, 0).Kind == LandTagKind.Flooded, "只记 FLOODED 的结算不符，格 " + s.Cell);
                }
            }
            Assert.True(scour >= 100, "冲刷格只有 " + scour);
            Assert.True(silt >= 300, "淤积格只有 " + silt);
            Assert.True(flooded >= 1, "应有既不冲刷也不淤积的格（水深超过淤积上限但不在近河道）：" + flooded);
        }

        [Fact]
        public void TagBuffer_KeepsOnlyTheMostRecentTags_AndTheCapIsConfigurable()
        {
            Rig r = NewRig(20261031UL);
            for (int cycle = 0; cycle < 5; cycle++)
            {
                SyntheticDay(r, 3000, 0);
                for (int i = 0; i < 45; i++) SyntheticDay(r, 1000, 0);
            }
            int cell = r.Settlements[0].Cell;
            List<LandSettlement> own = new List<LandSettlement>();
            for (int i = 0; i < r.Settlements.Count; i++)
            {
                if (r.Settlements[i].Cell == cell) own.Add(r.Settlements[i]);
            }
            Assert.Equal(5, own.Count);
            Assert.Equal(4, r.Land.TagCount(cell));
            int[] kinds = new int[] { LandTagKind.Flooded, LandTagKind.Silt, LandTagKind.Flooded, LandTagKind.Silt };
            int[] days = new int[] { own[3].Day, own[3].Day, own[4].Day, own[4].Day };
            for (int i = 0; i < 4; i++)
            {
                LandTag t = r.Land.TagAt(cell, i);
                Assert.True(t.Kind == kinds[i] && t.Day == days[i], "第 " + i + " 条标签应为最近两次洪水的记号");
            }
            Assert.True(own[3].Day < own[4].Day);

            // 上限为 1：只保留最新的一条
            Rig one = NewRig(20261031UL, With("land.tags.max_per_cell", new JValue(1)));
            for (int cycle = 0; cycle < 3; cycle++)
            {
                SyntheticDay(one, 3000, 0);
                for (int i = 0; i < 45; i++) SyntheticDay(one, 1000, 0);
            }
            for (int c = 0; c < Cells; c++)
            {
                Assert.True(one.Land.TagCount(c) <= 1);
            }
            Assert.Equal(1, one.Land.TagCount(one.Settlements[0].Cell));
            Assert.Equal(LandTagKind.Silt, one.Land.TagAt(one.Settlements[0].Cell, 0).Kind);
        }

        [Fact]
        public void TagAccessors_RejectOutOfRangeArguments()
        {
            Rig r = NewRig(1UL);
            Assert.Throws<ArgumentOutOfRangeException>(() => r.Land.Fertility(-1));
            Assert.Throws<ArgumentOutOfRangeException>(() => r.Land.Moisture(Cells));
            Assert.Throws<ArgumentOutOfRangeException>(() => r.Land.Vegetation(Cells));
            Assert.Throws<ArgumentOutOfRangeException>(() => r.Land.TagCount(-1));
            Assert.Throws<ArgumentOutOfRangeException>(() => r.Land.TagAt(0, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => r.Land.SettlementAt(0));
            Assert.Throws<ArgumentNullException>(() => r.Land.StepDay(null, 360, 0));
            Assert.Throws<ArgumentNullException>(() => new LandModel(1UL, null, r.Terrain));
            Assert.Throws<ArgumentNullException>(() => new LandModel(1UL, r.Params, null));
        }

        [Fact]
        public void MonthUpdate_HappensOnlyOnTheLastDayOfAMonth_AndFollowsTheDocumentedFormula()
        {
            Rig r = NewRig(20261031UL);
            LandParams p = r.Params;
            int[][] initial = LandRunner.Snapshot(r.Land, Cells);
            for (int k = 0; k < 29; k++)
            {
                SyntheticDay(r, 1000, 100);
                Assert.Equal((long)(100 * (k + 1)), r.Land.MonthRain01mm);
                int[][] now = LandRunner.Snapshot(r.Land, Cells);
                for (int f = 0; f < 3; f++) Assert.Equal(initial[f], now[f]);
            }
            SyntheticDay(r, 1000, 100);
            Assert.Equal(0L, r.Land.MonthRain01mm);
            Assert.Equal(0L, r.Land.MonthEt01mm);

            long gain = 3000 / p.RainGainDivisor;
            int sf = p.SeasonFactorPermille[0];
            int changed = 0;
            for (int c = 0; c < Cells; c += 37)
            {
                int drain = p.DrainageBySoilPermille[r.Terrain.Soil[c]];
                long leak = (long)initial[1][c] * drain * p.LeakPermilleOfDrainage / 1000000;
                long m = initial[1][c] + gain - leak;
                int moisture = m < 0 ? 0 : (m > 1000 ? 1000 : (int)m);
                Assert.True(r.Land.Moisture(c) == moisture, "月末湿度公式不符，格 " + c + "：期望 " + moisture + "，实际 " + r.Land.Moisture(c));
                int target = p.TargetByClass[r.Terrain.Cls[c]] * sf / 1000 * (500 + moisture / 2) / 1000;
                int v = initial[2][c];
                int vegetation = target > v ? v + (target - v) * p.ApproachPermille / 1000 : v - (v - target) * p.ApproachPermille / 1000;
                Assert.True(r.Land.Vegetation(c) == vegetation, "月末植被公式不符，格 " + c + "：期望 " + vegetation + "，实际 " + r.Land.Vegetation(c));
                if (moisture != initial[1][c] || vegetation != initial[2][c]) changed++;
            }
            Assert.True(changed > 0, "月更新应改变湿度或植被");
        }

        [Fact]
        public void MonthUpdate_UsesEvapotranspirationFromTheWaterModel_AndClampsAtBothEnds()
        {
            // 酷热无雨：水模型逐日产生蒸散，月末湿度下降，但不会低于 0
            Rig warm = NewRig(1UL);
            int[] before = new int[Cells];
            for (int c = 0; c < Cells; c++) before[c] = warm.Land.Moisture(c);
            for (int k = 0; k < 30; k++)
            {
                warm.Water.StepDay(200, 0);
                warm.Land.StepDay(warm.Water, warm.Day + k, 0);
                if (k == 28) Assert.True(warm.Land.MonthEt01mm > 0, "蒸散应在月内累计");
            }
            int lower = 0;
            for (int c = 0; c < Cells; c++)
            {
                Assert.True(warm.Land.Moisture(c) >= 0 && warm.Land.Moisture(c) <= before[c], "无雨月湿度不应上升");
                if (warm.Land.Moisture(c) < before[c]) lower++;
            }
            Assert.True(lower > 500, "大多数格的湿度应因蒸散与渗漏下降，只有 " + lower + " 格");

            // 蒸散除数取 1：损失量超过任何湿度，全部钳到 0
            Rig strong = NewRig(1UL, With("land.moisture.et_loss_divisor", new JValue(1)));
            for (int k = 0; k < 30; k++)
            {
                strong.Water.StepDay(200, 0);
                strong.Land.StepDay(strong.Water, strong.Day + k, 0);
            }
            for (int c = 0; c < Cells; c++) Assert.Equal(0, strong.Land.Moisture(c));

            // 海量降水：钳到 1000，也不溢出
            Rig wet = NewRig(1UL);
            for (int k = 0; k < 30; k++) SyntheticDay(wet, 1000, 2000000);
            for (int c = 0; c < Cells; c++) Assert.Equal(1000, wet.Land.Moisture(c));
        }

        [Fact]
        public void BoundaryParameters_KeepAllValuesInRange_AndBehaveAtTheirLimits()
        {
            // 植被逼近率 0：植被永不变化（月更新不动植被）；1000：一个月就等于目标
            Rig frozen = NewRig(20261031UL, With("land.vegetation.approach_permille", new JValue(0)));
            int[][] start = LandRunner.Snapshot(frozen.Land, Cells);
            for (int k = 0; k < 60; k++) SyntheticDay(frozen, 1000, 100);
            for (int c = 0; c < Cells; c++) Assert.Equal(start[2][c], frozen.Land.Vegetation(c));

            Rig instant = NewRig(20261031UL, With("land.vegetation.approach_permille", new JValue(1000)));
            for (int k = 0; k < 30; k++) SyntheticDay(instant, 1000, 100);
            LandParams ip = instant.Params;
            for (int c = 0; c < Cells; c += 29)
            {
                int target = ip.TargetByClass[instant.Terrain.Cls[c]] * ip.SeasonFactorPermille[0] / 1000 * (500 + instant.Land.Moisture(c) / 2) / 1000;
                Assert.True(instant.Land.Vegetation(c) == target, "逼近率 1000 时植被应等于目标，格 " + c);
            }

            // 洪水饱和度 0：有水的格湿度被设为 0
            Rig dry = NewRig(20261031UL, With("land.moisture.flood_saturation", new JValue(0)));
            SyntheticDay(dry, 3000, 0);
            for (int c = 0; c < Cells; c++)
            {
                if (dry.Water.DepthMm(c) > 0) Assert.Equal(0, dry.Land.Moisture(c));
            }

            // 植被损伤天数 0：每次结算都损伤植被
            Rig harsh = NewRig(20261031UL, With("land.flood_effect.veg_damage_days", new JValue(0)));
            SyntheticDay(harsh, 3000, 0);
            for (int i = 0; i < 45; i++) SyntheticDay(harsh, 1000, 0);
            Assert.True(harsh.Settlements.Count > 0);
            for (int i = 0; i < harsh.Settlements.Count; i++)
            {
                LandSettlement s = harsh.Settlements[i];
                Assert.True(s.VegetationAfter == Clamp(s.VegetationBefore - harsh.Params.VegDamage));
            }
        }

        // ------------------------------------------------------------------ 序列化

        private static byte[] Write(LandModel land)
        {
            using (MemoryStream ms = new MemoryStream())
            using (BinaryWriter writer = new BinaryWriter(ms))
            {
                land.Serialize(new BinarySerializer(writer));
                writer.Flush();
                return ms.ToArray();
            }
        }

        private static void Read(LandModel land, byte[] bytes)
        {
            using (MemoryStream ms = new MemoryStream(bytes, false))
            using (BinaryReader reader = new BinaryReader(ms))
            {
                land.Serialize(new BinarySerializer(reader));
            }
        }

        private static ulong Hash(LandModel land)
        {
            HashSerializer hasher = new HashSerializer();
            land.Serialize(hasher);
            return hasher.Hash;
        }

        [Fact]
        public void Serialization_RoundTripsWithOngoingFloodsAndSettlements_AndContinuesIdentically()
        {
            ParamFiles files = FixtureData.Params();
            TerrainData terrain = TerrainGen.Generate(13UL, files.ToWorldParams());
            ClimateModel climate = new ClimateModel(13UL, files.ToClimateParams());
            WaterModel water = new WaterModel(files.ToWaterParams(), terrain);
            LandParams parameters = files.ToLandParams();
            LandModel land = new LandModel(13UL, parameters, terrain);

            int g = 0;
            bool found = false;
            for (; g < 7200 && !found; g++)
            {
                DayWeather w = climate.Weather(g);
                water.StepDay(w.Temperature01C, w.Rain01mm);
                if (g < 360) continue;
                land.StepDay(water, g, w.Rain01mm);
                if (g >= 6870 && land.SettlementCount > 0)
                {
                    for (int c = 0; c < Cells; c++)
                    {
                        if (land.OngoingWetDays(c) > 0) found = true;
                    }
                }
            }
            Assert.True(found, "测试前提：应找到「同一天既有结算又有进行中淹水」的时刻");

            byte[] bytes = Write(land);
            LandModel restored = new LandModel(13UL, parameters, terrain);
            Read(restored, bytes);
            Assert.Equal(land.Digest(), restored.Digest());
            Assert.Equal(Hash(land), Hash(restored));
            Assert.Equal(land.SettlementCount, restored.SettlementCount);
            for (int i = 0; i < land.SettlementCount; i++)
            {
                LandSettlement a = land.SettlementAt(i);
                LandSettlement b = restored.SettlementAt(i);
                Assert.True(a.Day == b.Day && a.Cell == b.Cell && a.MaxDepthMm == b.MaxDepthMm && a.WetDays == b.WetDays && a.NearChannel == b.NearChannel
                    && a.Outcome == b.Outcome && a.FertilityBefore == b.FertilityBefore && a.FertilityAfter == b.FertilityAfter
                    && a.VegetationBefore == b.VegetationBefore && a.VegetationAfter == b.VegetationAfter, "结算记录读回后不同");
            }
            for (int c = 0; c < Cells; c++)
            {
                Assert.True(land.OngoingWetDays(c) == restored.OngoingWetDays(c) && land.OngoingMaxDepthMm(c) == restored.OngoingMaxDepthMm(c), "进行中的淹水读回后不同，格 " + c);
            }
            Assert.Equal(land.MonthRain01mm, restored.MonthRain01mm);
            Assert.Equal(land.MonthEt01mm, restored.MonthEt01mm);

            for (int d = g; d < g + 120; d++)
            {
                DayWeather w = climate.Weather(d);
                water.StepDay(w.Temperature01C, w.Rain01mm);
                land.StepDay(water, d, w.Rain01mm);
                restored.StepDay(water, d, w.Rain01mm);
                Assert.True(Hash(land) == Hash(restored), "读回后继续运行，全局日 " + d + " 状态哈希开始不同");
            }
            Assert.Equal(Write(land), Write(restored));
        }

        /// <summary>手工构造一份土地存档流，用于验证读档时的合法性校验。</summary>
        private sealed class LandStream
        {
            public int[] Fertility = Filled(500);
            public int[] Moisture = Filled(500);
            public int[] Vegetation = Filled(500);
            public int[] EventMaxDepth = new int[Cells];
            public int[] EventDays = new int[Cells];
            public long MonthRain;
            public long MonthEt;
            public Dictionary<int, int[]> Tags = new Dictionary<int, int[]>();
            public List<int[]> Settlements = new List<int[]>();
            public int? TagCountOverrideForCell0;

            private static int[] Filled(int value)
            {
                int[] a = new int[Cells];
                for (int i = 0; i < a.Length; i++) a[i] = value;
                return a;
            }

            private static void WriteArray(BinaryWriter w, int[] a)
            {
                w.Write(a.Length);
                for (int i = 0; i < a.Length; i++) w.Write(a[i]);
            }

            public byte[] ToBytes()
            {
                using (MemoryStream ms = new MemoryStream())
                using (BinaryWriter w = new BinaryWriter(ms))
                {
                    WriteArray(w, Fertility);
                    WriteArray(w, Moisture);
                    WriteArray(w, Vegetation);
                    WriteArray(w, EventMaxDepth);
                    WriteArray(w, EventDays);
                    w.Write(MonthRain);
                    w.Write(MonthEt);
                    for (int c = 0; c < Cells; c++)
                    {
                        int[] triples;
                        Tags.TryGetValue(c, out triples);
                        int count = triples == null ? 0 : triples.Length / 3;
                        if (c == 0 && TagCountOverrideForCell0.HasValue) count = TagCountOverrideForCell0.Value;
                        w.Write(count);
                        for (int i = 0; i < count && triples != null && i * 3 + 2 < triples.Length; i++)
                        {
                            w.Write(triples[i * 3]);
                            w.Write(triples[i * 3 + 1]);
                            w.Write(triples[i * 3 + 2]);
                        }
                    }
                    w.Write(Settlements.Count);
                    for (int i = 0; i < Settlements.Count; i++)
                    {
                        for (int k = 0; k < 10; k++) w.Write(Settlements[i][k]);
                    }
                    w.Flush();
                    return ms.ToArray();
                }
            }
        }

        [Fact]
        public void Serialization_AcceptsAValidHandmadeStream_AndRejectsEveryKindOfCorruption()
        {
            Rig r = NewRig(1UL);
            LandStream ok = new LandStream();
            ok.Tags[5] = new int[] { 1, 400, 120, 2, 400, 120 };
            ok.EventMaxDepth[7] = 300;
            ok.EventDays[7] = 2;
            ok.MonthRain = 12;
            ok.Settlements.Add(new int[] { 400, 5, 120, 1, 1, 2, 500, 540, 500, 500 });
            Read(r.Land, ok.ToBytes());
            Assert.Equal(500, r.Land.Fertility(0));
            Assert.Equal(2, r.Land.TagCount(5));
            Assert.Equal(LandTagKind.Silt, r.Land.TagAt(5, 1).Kind);
            Assert.Equal(2, r.Land.OngoingWetDays(7));
            Assert.Equal(12L, r.Land.MonthRain01mm);
            Assert.Equal(1, r.Land.SettlementCount);

            Action<Action<LandStream>> expectRejected = delegate (Action<LandStream> corrupt)
            {
                LandStream s = new LandStream();
                corrupt(s);
                Rig fresh = NewRig(1UL);
                Assert.Throws<InvalidDataException>(() => Read(fresh.Land, s.ToBytes()));
            };
            expectRejected(s => s.Fertility[3] = 1001);
            expectRejected(s => s.Moisture[3] = -1);
            expectRejected(s => s.Vegetation[3] = 1001);
            expectRejected(s => s.EventDays[4] = 1);
            expectRejected(s => s.EventMaxDepth[4] = 50);
            expectRejected(s => s.EventDays[4] = -1);
            expectRejected(s => s.MonthRain = -1);
            expectRejected(s => s.MonthEt = -1);
            expectRejected(s => s.TagCountOverrideForCell0 = 5);
            expectRejected(s => s.TagCountOverrideForCell0 = -1);
            expectRejected(s => s.Tags[2] = new int[] { 9, 400, 10 });
            expectRejected(s => s.Tags[2] = new int[] { 1, -1, 10 });
            expectRejected(s => s.Tags[2] = new int[] { 1, 400, -1 });
            expectRejected(s => s.Settlements.Add(new int[] { 400, Cells, 100, 1, 0, 0, 1, 1, 1, 1 }));
            expectRejected(s => s.Settlements.Add(new int[] { 400, 3, 100, 1, 2, 0, 1, 1, 1, 1 }));
            expectRejected(s => s.Settlements.Add(new int[] { 400, 3, 100, 1, 0, 1, 1, 1, 1, 1 }));
        }

        [Fact]
        public void Serialization_RejectsWrongArrayLengths()
        {
            Action<Action<LandStream>> expectRejected = delegate (Action<LandStream> corrupt)
            {
                LandStream stream = new LandStream();
                corrupt(stream);
                Rig fresh = NewRig(1UL);
                Assert.Throws<InvalidDataException>(() => Read(fresh.Land, stream.ToBytes()));
            };
            expectRejected(x => x.Fertility = new int[Cells - 1]);
            expectRejected(x => x.Moisture = new int[Cells + 1]);
            expectRejected(x => x.Vegetation = new int[0]);
            expectRejected(x => x.EventMaxDepth = new int[Cells - 1]);
            expectRejected(x => x.EventDays = new int[Cells + 1]);
        }
    }
}
