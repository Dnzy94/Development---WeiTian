using System;
using System.IO;
using Colony.Core.Agriculture;
using Xunit;

namespace Colony.Tests
{
    /// <summary>农业模型：用合成的肥力、湿度、水深逐日驱动，直接控制旱、涝、霜与劳动点。数值是暂定参数，这里测机制与精确算术。</summary>
    public class AgricultureModelTests
    {
        private const int Warm = 150;

        private static long Total(AgriRig rig, int kind) { return rig.R.Stock(kind); }

        private static void CheckLedger(ResourceModel r)
        {
            for (int k = 0; k < ResourceKind.Count; k++)
                Assert.Equal(r.Initial(k) + r.Produced(k) - r.Consumed(k), r.Stock(k));
        }

        // ---------- 播种窗口与季节边界 ----------

        [Fact]
        public void SowWindows_IncludeBothEnds_AndExcludeTheDaysAround()
        {
            AgriRig rig = AgriRig.Create(1, 1, null);
            Assert.False(rig.M.InSowWindow(0, 59));
            Assert.True(rig.M.InSowWindow(0, 60));
            Assert.True(rig.M.InSowWindow(0, 110));
            Assert.False(rig.M.InSowWindow(0, 111));
            Assert.False(rig.M.InSowWindow(1, 99));
            Assert.True(rig.M.InSowWindow(1, 100));
            Assert.True(rig.M.InSowWindow(1, 160));
            Assert.False(rig.M.InSowWindow(1, 161));
        }

        [Fact]
        public void Sowing_StartsOnTheFirstWindowDay_NotBefore()
        {
            AgriRig rig = AgriRig.Create(4, 4, null);
            for (int doy = 0; doy < 60; doy++) rig.Step(doy, Warm, 2);
            Assert.Equal(0, rig.M.CountInStage(AgricultureModel.Growing));
            rig.Step(60, Warm, 2);
            Assert.Equal(4, rig.M.CountInStage(AgricultureModel.Growing));
            for (int i = 0; i < 4; i++) Assert.Equal(0, rig.M.CropOf(i));
        }

        [Fact]
        public void Sowing_DoesNotHappenInTheGapBetweenWindows_AndResumesWhenCropOneOpens()
        {
            // 作物 0 窗口 60-110，作物 1 窗口 100-160；两者重叠，所以 111 天是作物 0 已关、作物 1 已开
            AgriRig rig = AgriRig.Create(2, 2, p => { p.SowStartDoy[1] = 120; p.SowEndDoy[1] = 160; });
            rig.Step(111, Warm, 2);
            Assert.Equal(0, rig.M.CountInStage(AgricultureModel.Growing));
            rig.Step(119, Warm, 2);
            Assert.Equal(0, rig.M.CountInStage(AgricultureModel.Growing));
            rig.Step(120, Warm, 2);
            Assert.Equal(2, rig.M.CountInStage(AgricultureModel.Growing));
            Assert.Equal(1, rig.M.CropOf(0));
        }

        [Fact]
        public void CropOne_IsChosenWhenOnlyItsWindowIsOpen()
        {
            AgriRig rig = AgriRig.Create(1, 1, null);
            rig.Step(120, Warm, 2);
            Assert.Equal(1, rig.M.CropOf(0));
            Assert.Equal(AgricultureModel.Growing, rig.M.StageOf(0));
        }

        // ---------- 作物生命周期 ----------

        [Fact]
        public void Lifecycle_SowGrowRipenHarvest_WithExactYieldAndSplit()
        {
            AgriRig rig = AgriRig.Create(1, 1, null);
            long food0 = Total(rig, ResourceKind.Food);
            long seed0 = Total(rig, ResourceKind.Seed);
            int[] labor = rig.Step(60, Warm, 2);
            Assert.Equal(1, labor[0]);
            Assert.Equal(AgricultureModel.Growing, rig.M.StageOf(0));
            Assert.Equal(seed0 - 20000, Total(rig, ResourceKind.Seed));
            Assert.Equal(0, rig.M.GrowthOf(0));
            Assert.False(rig.M.RepeatOf(0));

            for (int doy = 61; doy <= 209; doy++) rig.Step(doy, Warm, 0);
            Assert.Equal(AgricultureModel.Growing, rig.M.StageOf(0));
            Assert.Equal(149, rig.M.GrowthOf(0));
            rig.Step(210, Warm, 0);
            Assert.Equal(AgricultureModel.Ripe, rig.M.StageOf(0));
            Assert.Equal(150, rig.M.GrowthOf(0));
            Assert.Equal(0, rig.M.RipeDaysOf(0));
            Assert.Equal(0, rig.M.Harvests);

            labor = rig.Step(211, Warm, 2);
            Assert.Equal(1, rig.M.Harvests);
            Assert.Equal(1, labor[0]);
            // 播种当天空闲田先恢复 IdleRecoveryPerDay(3)，所以收获时地力是 803 而不是初始的 800
            Assert.Equal(AgricultureModel.YieldOf(rig.P, 0, 1000, 803, 0, 0, 1, false), rig.M.LastYieldOf(0));
            Assert.Equal(472164, rig.M.LastYieldOf(0));
            Assert.Equal(0, rig.M.LastCropOf(0));
            Assert.Equal(AgricultureModel.Idle, rig.M.StageOf(0));
            Assert.Equal(AgricultureModel.NoCrop, rig.M.CropOf(0));
            Assert.Equal(553, rig.M.RestOf(0));
            Assert.Equal(seed0 - 20000 + 47216, Total(rig, ResourceKind.Seed));
            Assert.Equal(food0 + 424948, Total(rig, ResourceKind.Food));
            CheckLedger(rig.R);
        }

        [Fact]
        public void Growth_PausesBelowTheMinimumTemperature()
        {
            AgriRig rig = AgriRig.Create(1, 1, null);
            rig.Step(60, Warm, 2);
            for (int doy = 61; doy < 71; doy++) rig.Step(doy, 50, 0);
            Assert.Equal(0, rig.M.GrowthOf(0));
            Assert.Equal(AgricultureModel.Growing, rig.M.StageOf(0));
            rig.Step(71, 80, 0);
            Assert.Equal(1, rig.M.GrowthOf(0));
            rig.Step(72, 79, 0);
            Assert.Equal(1, rig.M.GrowthOf(0));
        }

        [Fact]
        public void LaborLimitsSowingAndHarvesting_SettlementPool()
        {
            AgriRig rig = AgriRig.Create(4, 1, null);
            int[] labor = rig.Step(60, Warm, 2);
            Assert.Equal(0, labor[0]);
            Assert.Equal(2, rig.M.CountInStage(AgricultureModel.Growing));
            Assert.Equal(AgricultureModel.Growing, rig.M.StageOf(0));
            Assert.Equal(AgricultureModel.Growing, rig.M.StageOf(1));
            Assert.Equal(AgricultureModel.Idle, rig.M.StageOf(2));
            rig.Step(61, Warm, 1);
            Assert.Equal(3, rig.M.CountInStage(AgricultureModel.Growing));
        }

        [Fact]
        public void Owners_AreTheSettlement_AndAllFieldsShareOneLaborPool()
        {
            // ADR-0045：所有田归聚落；劳动池只有一项，按田编号播种
            AgriRig rig = AgriRig.Create(4, 2, null);
            Assert.Equal(AgricultureModel.LaborPoolCount, rig.M.LaborPools);
            for (int i = 0; i < 4; i++) Assert.Equal(AgricultureModel.SettlementId, rig.M.OwnerOf(i));
            int[] labor = new int[] { 3 };
            rig.M.StepDay(360 + 60, Warm, rig.Fert, rig.Moist, rig.Depth, labor, rig.R);
            Assert.Equal(3, rig.M.CountInStage(AgricultureModel.Growing));
            Assert.Equal(AgricultureModel.Growing, rig.M.StageOf(0));
            Assert.Equal(AgricultureModel.Growing, rig.M.StageOf(1));
            Assert.Equal(AgricultureModel.Growing, rig.M.StageOf(2));
            Assert.Equal(AgricultureModel.Idle, rig.M.StageOf(3));
            Assert.Equal(0, labor[0]);
        }

        [Fact]
        public void Harvest_TakesTheLongestWaitingRipeFieldFirst_ThenFieldId()
        {
            // ADR-0045：收获顺序 = 成熟等待天数降序，同天数按田编号
            AgriRig rig = AgriRig.Create(3, 1, p => p.GrowthDays[0] = 2);
            rig.M.StepDay(360 + 60, Warm, rig.Fert, rig.Moist, rig.Depth, new int[] { 1 }, rig.R); // 只播田 0
            rig.M.StepDay(360 + 61, Warm, rig.Fert, rig.Moist, rig.Depth, new int[] { 2 }, rig.R); // 播田 1、2
            for (int d = 62; d <= 64; d++) rig.M.StepDay(360 + d, Warm, rig.Fert, rig.Moist, rig.Depth, new int[] { 0 }, rig.R);
            Assert.Equal(3, rig.M.CountInStage(AgricultureModel.Ripe));
            Assert.True(rig.M.RipeDaysOf(0) > rig.M.RipeDaysOf(1));
            Assert.Equal(rig.M.RipeDaysOf(1), rig.M.RipeDaysOf(2));
            rig.M.StepDay(360 + 65, Warm, rig.Fert, rig.Moist, rig.Depth, new int[] { 1 }, rig.R);
            Assert.Equal(AgricultureModel.Idle, rig.M.StageOf(0));
            Assert.Equal(AgricultureModel.Ripe, rig.M.StageOf(1));
            rig.M.StepDay(360 + 66, Warm, rig.Fert, rig.Moist, rig.Depth, new int[] { 1 }, rig.R);
            Assert.Equal(AgricultureModel.Idle, rig.M.StageOf(1));
            Assert.Equal(AgricultureModel.Ripe, rig.M.StageOf(2));
        }

        // ---------- 种子 ----------

        [Fact]
        public void SeedShortage_LimitsSowing_AndSeedStockNeverGoesNegative()
        {
            AgriRig rig = AgriRig.Create(4, 4, p => p.InitialStock[ResourceKind.Seed] = 30000);
            rig.Step(60, Warm, 2);
            Assert.Equal(1, rig.M.CountInStage(AgricultureModel.Growing));
            Assert.Equal(10000, Total(rig, ResourceKind.Seed));
            rig.Step(61, Warm, 2);
            Assert.Equal(1, rig.M.CountInStage(AgricultureModel.Growing));
            Assert.Equal(10000, Total(rig, ResourceKind.Seed));
            CheckLedger(rig.R);
        }

        [Fact]
        public void NoSeed_NoSowing()
        {
            AgriRig rig = AgriRig.Create(3, 3, p => p.InitialStock[ResourceKind.Seed] = 0);
            for (int doy = 60; doy <= 160; doy++) rig.Step(doy, Warm, 2);
            Assert.Equal(0, rig.M.CountInStage(AgricultureModel.Growing));
            Assert.Equal(0, rig.R.Consumed(ResourceKind.Seed));
        }

        // ---------- 霜、洪水、旱 ----------

        [Fact]
        public void Frost_KillsOnlyBelowTheThreshold()
        {
            AgriRig rig = AgriRig.Create(1, 1, null);
            rig.Step(60, Warm, 2);
            rig.Step(61, -20, 0);
            Assert.Equal(AgricultureModel.Growing, rig.M.StageOf(0));
            Assert.Equal(0, rig.M.CropsLost);
            rig.Step(62, -21, 0);
            Assert.Equal(AgricultureModel.Idle, rig.M.StageOf(0));
            Assert.Equal(1, rig.M.CropsLost);
            Assert.Equal(0, rig.M.LastCropOf(0));
            Assert.Equal(0, rig.M.GrowthOf(0));
            Assert.Equal(0, rig.M.Harvests);
        }

        [Fact]
        public void DeepFlood_KillsGrowingAndRipeCrops_ShallowFloodOnlyHurts()
        {
            AgriRig rig = AgriRig.Create(1, 1, null);
            rig.Step(60, Warm, 2);
            rig.Depth[0] = 299;
            rig.Step(61, Warm, 0);
            Assert.Equal(AgricultureModel.Growing, rig.M.StageOf(0));
            Assert.Equal(1, rig.M.FloodDaysOf(0));
            rig.Depth[0] = 300;
            rig.Step(62, Warm, 0);
            Assert.Equal(AgricultureModel.Idle, rig.M.StageOf(0));
            Assert.Equal(1, rig.M.CropsLost);

            AgriRig ripe = AgriRig.Create(1, 1, p => { p.GrowthDays[0] = 2; });
            ripe.Step(60, Warm, 2);
            ripe.Step(61, Warm, 0);
            ripe.Step(62, Warm, 0);
            Assert.Equal(AgricultureModel.Ripe, ripe.M.StageOf(0));
            ripe.Depth[0] = 300;
            ripe.Step(63, Warm, 2);
            Assert.Equal(1, ripe.M.CropsLost);
            Assert.Equal(0, ripe.M.Harvests);
        }

        [Fact]
        public void NoSowingIntoStandingWater()
        {
            AgriRig rig = AgriRig.Create(1, 1, null);
            rig.Depth[0] = 1;
            rig.Step(60, Warm, 2);
            Assert.Equal(AgricultureModel.Idle, rig.M.StageOf(0));
            rig.Depth[0] = 0;
            rig.Step(61, Warm, 2);
            Assert.Equal(AgricultureModel.Growing, rig.M.StageOf(0));
        }

        [Fact]
        public void DroughtAndFloodDays_AreCountedExactly()
        {
            AgriRig rig = AgriRig.Create(1, 1, null);
            rig.Step(60, Warm, 2);
            rig.Moist[0] = 249;
            rig.Step(61, Warm, 0);
            rig.Step(62, Warm, 0);
            Assert.Equal(2, rig.M.DroughtDaysOf(0));
            rig.Moist[0] = 250;
            rig.Step(63, Warm, 0);
            Assert.Equal(2, rig.M.DroughtDaysOf(0));
            rig.Depth[0] = 100;
            rig.Step(64, Warm, 0);
            rig.Step(65, Warm, 0);
            rig.Step(66, Warm, 0);
            Assert.Equal(3, rig.M.FloodDaysOf(0));
            Assert.Equal(2, rig.M.DroughtDaysOf(0));
        }

        [Fact]
        public void DroughtAndFloodDays_ReduceTheHarvest_ExactlyAsYieldOfSays()
        {
            AgriRig rig = AgriRig.Create(1, 1, p => p.GrowthDays[0] = 6);
            rig.Step(60, Warm, 2);
            rig.Moist[0] = 100;
            rig.Step(61, Warm, 0);
            rig.Step(62, Warm, 0);
            rig.Moist[0] = 500;
            rig.Depth[0] = 50;
            rig.Step(63, Warm, 0);
            rig.Depth[0] = 0;
            rig.Step(64, Warm, 0);
            rig.Step(65, Warm, 0);
            rig.Step(66, Warm, 0);
            Assert.Equal(AgricultureModel.Ripe, rig.M.StageOf(0));
            Assert.Equal(2, rig.M.DroughtDaysOf(0));
            Assert.Equal(1, rig.M.FloodDaysOf(0));
            rig.Step(67, Warm, 2);
            long expected = AgricultureModel.YieldOf(rig.P, 0, 1000, 803, 2, 1, 1, false);
            Assert.Equal(expected, rig.M.LastYieldOf(0));
            long clean = AgricultureModel.YieldOf(rig.P, 0, 1000, 803, 0, 0, 1, false);
            Assert.True(expected < clean);
        }

        // ---------- 产量公式 ----------

        [Fact]
        public void YieldOf_ExactValues()
        {
            AgricultureParams p = AgriFixture.Agri();
            Assert.Equal(194268, AgricultureModel.YieldOf(p, 0, 500, 600, 10, 4, 2, false));
            Assert.Equal(155414, AgricultureModel.YieldOf(p, 0, 500, 600, 10, 4, 2, true));
            Assert.Equal(470400, AgricultureModel.YieldOf(p, 0, 1000, 800, 0, 0, 1, false));
        }

        [Fact]
        public void YieldOf_IsMonotonicInFertilityAndRest_AndCapsPenalties()
        {
            AgricultureParams p = AgriFixture.Agri();
            long last = -1;
            for (int fert = 0; fert <= 1000; fert += 100)
            {
                long y = AgricultureModel.YieldOf(p, 0, fert, 800, 0, 0, 0, false);
                Assert.True(y >= last);
                last = y;
            }
            last = -1;
            for (int rest = 0; rest <= 1000; rest += 100)
            {
                long y = AgricultureModel.YieldOf(p, 1, 700, rest, 0, 0, 0, false);
                Assert.True(y >= last);
                last = y;
            }
            Assert.Equal(0, AgricultureModel.YieldOf(p, 0, 1000, 0, 0, 0, 0, false));
            Assert.Equal(0, AgricultureModel.YieldOf(p, 0, 1000, 1000, 1000, 0, 0, false));
            Assert.Equal(0, AgricultureModel.YieldOf(p, 0, 1000, 1000, 0, 1000, 0, false));
            Assert.Equal(0, AgricultureModel.YieldOf(p, 0, 1000, 1000, 0, 0, 1000, false));
            // 肥力为 0 时仍有 FertFloor 的底
            Assert.Equal(p.BaseYield[0] * p.FertFloor / 1000, AgricultureModel.YieldOf(p, 0, 0, 1000, 0, 0, 0, false));
        }

        // ---------- 晚收与腐烂 ----------

        [Fact]
        public void LateHarvest_PaysThePenalty_AndRipeCropSpoilsAfterTheMaximumWait()
        {
            AgriRig rig = AgriRig.Create(1, 1, p => p.GrowthDays[0] = 2);
            rig.Step(60, Warm, 2);
            rig.Step(61, Warm, 0);
            rig.Step(62, Warm, 0);
            Assert.Equal(AgricultureModel.Ripe, rig.M.StageOf(0));
            int max = rig.P.MaxRipeWaitDays;
            for (int d = 1; d <= max; d++)
            {
                rig.Step(62 + d, Warm, 0);
                Assert.Equal(AgricultureModel.Ripe, rig.M.StageOf(0));
                Assert.Equal(d, rig.M.RipeDaysOf(0));
            }
            rig.Step(62 + max + 1, Warm, 0);
            Assert.Equal(AgricultureModel.Idle, rig.M.StageOf(0));
            Assert.Equal(1, rig.M.CropsLost);
            Assert.Equal(0, rig.M.Harvests);

            AgriRig late = AgriRig.Create(1, 1, p => p.GrowthDays[0] = 2);
            late.Step(60, Warm, 2);
            late.Step(61, Warm, 0);
            late.Step(62, Warm, 0);
            for (int d = 1; d <= 4; d++) late.Step(62 + d, Warm, 0);
            late.Step(67, Warm, 2);
            Assert.Equal(AgricultureModel.YieldOf(late.P, 0, 1000, 803, 0, 0, 5, false), late.M.LastYieldOf(0));
        }

        // ---------- 轮作、休耕与地力 ----------

        [Fact]
        public void Rotation_PrefersTheOtherCrop_WhenBothWindowsAreOpen()
        {
            AgriRig rig = AgriRig.Create(1, 1, p =>
            {
                p.GrowthDays[0] = 3;
                p.SowStartDoy[1] = 60;
                p.SowEndDoy[1] = 110;
            });
            rig.Step(60, Warm, 2);
            Assert.Equal(0, rig.M.CropOf(0));
            rig.Step(61, Warm, 0);
            rig.Step(62, Warm, 0);
            rig.Step(63, Warm, 2);
            Assert.Equal(1, rig.M.Harvests);
            Assert.Equal(0, rig.M.LastCropOf(0));
            Assert.Equal(1, rig.M.CropOf(0));
            Assert.False(rig.M.RepeatOf(0));
        }

        [Fact]
        public void Monoculture_IsAllowedButFlaggedAsRepeat_AndYieldsLess()
        {
            AgriRig rig = AgriRig.Create(1, 1, p => { p.GrowthDays[0] = 3; p.InitialRest = 1000; });
            rig.Step(60, Warm, 2);
            rig.Step(61, Warm, 0);
            rig.Step(62, Warm, 0);
            rig.Step(63, Warm, 2);
            Assert.Equal(0, rig.M.CropOf(0));
            Assert.True(rig.M.RepeatOf(0));
            rig.Step(64, Warm, 0);
            rig.Step(65, Warm, 0);
            rig.Step(66, Warm, 0);
            rig.Step(67, Warm, 2);
            long expected = AgricultureModel.YieldOf(rig.P, 0, 1000, rig.M.RestOf(0) + rig.P.DepletionPermille[0], 0, 0, 1, true);
            Assert.Equal(expected, rig.M.LastYieldOf(0));
        }

        [Fact]
        public void Rest_IsDepletedByHarvest_ClampedAtZero_AndRecoversWhenIdle()
        {
            AgriRig rig = AgriRig.Create(1, 1, p => { p.GrowthDays[0] = 2; p.DepletionPermille[0] = 1000; });
            rig.Step(60, Warm, 2);
            rig.Step(61, Warm, 0);
            rig.Step(62, Warm, 0);
            rig.Step(63, Warm, 2);
            Assert.Equal(1, rig.M.Harvests);
            Assert.Equal(0, rig.M.RestOf(0));
            // 地力不足以再播种（休耕），之后每天恢复
            rig.Step(64, Warm, 2);
            Assert.Equal(AgricultureModel.Idle, rig.M.StageOf(0));
            Assert.Equal(rig.P.IdleRecoveryPerDay, rig.M.RestOf(0));
            rig.Step(65, Warm, 2);
            Assert.Equal(2 * rig.P.IdleRecoveryPerDay, rig.M.RestOf(0));
        }

        [Fact]
        public void Fallow_FieldsBelowMinimumRestAreNotSown_AndRecoveryIsCapped()
        {
            AgriRig tired = AgriRig.Create(1, 1, p => p.InitialRest = 300);
            tired.Step(60, Warm, 2);
            Assert.Equal(AgricultureModel.Idle, tired.M.StageOf(0));
            Assert.Equal(303, tired.M.RestOf(0));

            AgriRig full = AgriRig.Create(1, 1, p => p.InitialRest = 999);
            for (int doy = 0; doy < 10; doy++) full.Step(doy, Warm, 0);
            Assert.Equal(1000, full.M.RestOf(0));
        }

        [Fact]
        public void CropOne_RestoresFertility()
        {
            AgriRig rig = AgriRig.Create(1, 1, p => { p.GrowthDays[1] = 2; p.InitialRest = 700; });
            rig.Step(120, Warm, 2);
            Assert.Equal(1, rig.M.CropOf(0));
            rig.Step(121, Warm, 0);
            rig.Step(122, Warm, 0);
            rig.Step(123, Warm, 0);
            int before = rig.M.RestOf(0);
            rig.Step(124, Warm, 2);
            Assert.Equal(1, rig.M.Harvests);
            Assert.Equal(703, before); // 播种当天先恢复 3
            Assert.Equal(853, rig.M.RestOf(0));
        }

        // ---------- 进食 ----------

        [Fact]
        public void EatDay_ConsumesFood_AndReportsSatisfaction()
        {
            AgriRig rig = AgriRig.Create(1, 1, null);
            long food = Total(rig, ResourceKind.Food);
            Assert.Equal(-1, rig.M.LastFoodPermille);
            Assert.Equal(1000, rig.M.EatDay(1000000, rig.R));
            Assert.Equal(food - 1000000, Total(rig, ResourceKind.Food));
            Assert.Equal(0, rig.M.DeficitDays);
            Assert.Equal(1000, rig.M.LastFoodPermille);
            Assert.Equal(1000, rig.M.EatDay(0, rig.R));
            Assert.Equal(0, rig.M.DeficitDays);
        }

        [Fact]
        public void EatDay_Deficit_IsCountedAndStockHitsZeroNotBelow()
        {
            AgriRig rig = AgriRig.Create(1, 1, p => p.InitialStock[ResourceKind.Food] = 500);
            Assert.Equal(500, rig.M.EatDay(1000, rig.R));
            Assert.Equal(0, Total(rig, ResourceKind.Food));
            Assert.Equal(1, rig.M.DeficitDays);
            Assert.Equal(500, rig.M.LastFoodPermille);
            Assert.Equal(0, rig.M.EatDay(1000, rig.R));
            Assert.Equal(2, rig.M.DeficitDays);
            Assert.Equal(0, Total(rig, ResourceKind.Food));
            Assert.Throws<ArgumentOutOfRangeException>(() => rig.M.EatDay(-1, rig.R));
            CheckLedger(rig.R);
        }

        // ---------- 构造与参数 ----------

        [Fact]
        public void Constructor_RejectsBadFieldLists()
        {
            AgricultureParams p = AgriFixture.Agri();
            Assert.Throws<ArgumentException>(() => new AgricultureModel(p, new int[0]));
            Assert.Throws<ArgumentException>(() => new AgricultureModel(p, new int[] { 5, 5 }));
            Assert.Throws<ArgumentException>(() => new AgricultureModel(p, new int[] { -1 }));
            Assert.Throws<ArgumentNullException>(() => new AgricultureModel(p, null));
            Assert.Throws<ArgumentException>(() => new AgricultureModel(p, new int[AgricultureParams.MaxFields + 1]));
        }

        [Fact]
        public void StepDay_RejectsMalformedInputs()
        {
            AgriRig rig = AgriRig.Create(2, 2, null);
            Assert.Throws<ArgumentException>(() => rig.M.StepDay(400, Warm, new int[1], rig.Moist, rig.Depth, new int[1], rig.R));
            Assert.Throws<ArgumentException>(() => rig.M.StepDay(400, Warm, rig.Fert, rig.Moist, rig.Depth, new int[2], rig.R)); // 劳动池长度必须 = 聚落数
            Assert.Throws<ArgumentNullException>(() => rig.M.StepDay(400, Warm, rig.Fert, rig.Moist, rig.Depth, new int[1], null));
            Assert.Throws<ArgumentOutOfRangeException>(() => rig.M.StepDay(-1, Warm, rig.Fert, rig.Moist, rig.Depth, new int[1], rig.R));
        }

        // ---------- 存档 ----------

        private static AgriRig Busy()
        {
            AgriRig rig = AgriRig.Create(4, 2, null);
            for (int doy = 60; doy < 200; doy++)
            {
                for (int i = 0; i < 4; i++) rig.Moist[i] = (i * 37 + doy * 11) % 1000;
                rig.Step(doy, 60 + (doy * 7) % 180, 2);
            }
            rig.M.EatDay(777, rig.R);
            return rig;
        }

        [Fact]
        public void SaveLoad_RoundTrips_AndContinuesIdentically()
        {
            AgriRig a = Busy();
            byte[] bytes = AgriRig.Save(a.M);
            byte[] resBytes = AgriRig.Save(a.R);
            AgriRig b = AgriRig.Create(4, 2, null);
            AgriRig.Load(b.M, bytes);
            AgriRig.Load(b.R, resBytes);
            Assert.Equal(a.M.Digest(), b.M.Digest());
            Assert.Equal(a.R.Digest(), b.R.Digest());
            Assert.Equal(bytes, AgriRig.Save(b.M));
            for (int doy = 200; doy < 330; doy++)
            {
                for (int i = 0; i < 4; i++) { a.Moist[i] = (i * 37 + doy * 11) % 1000; b.Moist[i] = a.Moist[i]; }
                a.Step(doy, 60 + (doy * 7) % 180, 2);
                b.Step(doy, 60 + (doy * 7) % 180, 2);
                Assert.Equal(a.M.Digest(), b.M.Digest());
                Assert.Equal(a.R.Digest(), b.R.Digest());
            }
        }

        [Fact]
        public void CorruptedSave_IsRejected_AndTheModelIsUntouched()
        {
            AgriRig rig = AgriRig.Create(2, 2, null);
            rig.Step(60, Warm, 2);
            byte[] good = AgriRig.Save(rig.M);
            ulong before = rig.M.Digest();
            // 表头 24 字节；每块田 52 字节：cell,owner,stage,crop,growth,ripe,drought,flood,rest,lastCrop,repeat (int) + lastYield (long，实际 8 字节)
            int[,] pokes = new int[,]
            {
                { 0, 3 }, { 4, -1 }, { 8, -1 }, { 12, -1 }, { 16, -1 }, { 20, 2000 }, { 20, -2 },
                { 24, 999 }, { 28, 2 }, { 32, 3 }, { 32, 0 }, { 36, 5 }, { 36, -1 },
                { 40, 150 }, { 44, 1 }, { 48, -1 }, { 52, -1 }, { 56, 1001 }, { 56, -1 }, { 60, 9 }, { 64, 2 }
            };
            for (int i = 0; i < pokes.GetLength(0); i++)
            {
                byte[] bad = (byte[])good.Clone();
                AgriRig.Poke(bad, pokes[i, 0], pokes[i, 1], 4);
                Assert.Throws<InvalidDataException>(() => AgriRig.Load(rig.M, bad));
                Assert.Equal(before, rig.M.Digest());
            }
            byte[] negYield = (byte[])good.Clone();
            AgriRig.Poke(negYield, 68, -1L, 8);
            Assert.Throws<InvalidDataException>(() => AgriRig.Load(rig.M, negYield));
            Assert.Equal(before, rig.M.Digest());
            byte[] truncated = new byte[good.Length - 3];
            Array.Copy(good, truncated, truncated.Length);
            Assert.ThrowsAny<Exception>(() => AgriRig.Load(rig.M, truncated));
            Assert.Equal(before, rig.M.Digest());
        }

        [Fact]
        public void CorruptedSave_RejectsAnythingThatContradictsTheFixedFieldRules()
        {
            AgriRig rig = AgriRig.Create(2, 2, null);
            byte[] good = AgriRig.Save(rig.M);
            ulong before = rig.M.Digest();
            byte[] bad = (byte[])good.Clone();
            AgriRig.Poke(bad, 4, 0, 4);
            AgriRig.Poke(bad, 20, 500, 4);
            Assert.Throws<InvalidDataException>(() => AgriRig.Load(rig.M, bad));
            Assert.Equal(before, rig.M.Digest());
            byte[] idleWithGrowth = (byte[])good.Clone();
            AgriRig.Poke(idleWithGrowth, 40, 3, 4);
            Assert.Throws<InvalidDataException>(() => AgriRig.Load(rig.M, idleWithGrowth));
            Assert.Equal(before, rig.M.Digest());
        }

        // ---------- 确定性与守恒 ----------

        [Fact]
        public void Determinism_SameInputsGiveSameState_DifferentWeatherDiffers()
        {
            AgriRig a = Busy();
            AgriRig b = Busy();
            Assert.Equal(a.M.Digest(), b.M.Digest());
            Assert.Equal(a.R.Digest(), b.R.Digest());
            AgriRig c = AgriRig.Create(4, 2, null);
            for (int doy = 60; doy < 200; doy++)
            {
                for (int i = 0; i < 4; i++) c.Moist[i] = (i * 53 + doy * 3) % 1000;
                c.Step(doy, 60 + (doy * 5) % 180, 2);
            }
            c.M.EatDay(777, c.R);
            Assert.NotEqual(a.M.Digest(), c.M.Digest());
        }

        [Fact]
        public void LongRun_ConservesTheLedger_KeepsRangesAndHarvestsSomething()
        {
            AgriRig rig = AgriRig.Create(8, 3, null);
            for (int year = 0; year < 5; year++)
            {
                for (int doy = 0; doy < 360; doy++)
                {
                    for (int i = 0; i < 8; i++)
                    {
                        rig.Fert[i] = 400 + (i * 71) % 600;
                        rig.Moist[i] = (i * 37 + doy * 11 + year * 5) % 1000;
                        rig.Depth[i] = (doy + i * 13 + year) % 97 == 0 ? 120 : 0;
                    }
                    int temp = 50 + (int)(((long)doy * 37 + year * 11) % 200);
                    rig.M.StepDay(360 * (year + 1) + doy, temp, rig.Fert, rig.Moist, rig.Depth, AgriRig.Labor(3, 3), rig.R);
                    rig.M.EatDay(20000, rig.R);
                    CheckLedger(rig.R);
                    for (int i = 0; i < 8; i++)
                    {
                        Assert.InRange(rig.M.RestOf(i), 0, 1000);
                        Assert.InRange(rig.M.StageOf(i), 0, 2);
                    }
                }
            }
            Assert.True(rig.M.Harvests > 0);
            Assert.Equal(1800, rig.M.ProcessedDays);
            Assert.Equal(rig.R.Initial(ResourceKind.Seed) + rig.R.Produced(ResourceKind.Seed) - rig.R.Consumed(ResourceKind.Seed), rig.R.Stock(ResourceKind.Seed));
        }
    }
}
