using System;
using System.Collections.Generic;
using System.IO;
using Colony.Core.Health;
using Colony.Core.Needs;
using Colony.Core.Population;
using Xunit;

namespace Colony.Tests
{
    /// <summary>健康与疾病模型：暴露条件、发病、进展、痊愈、健康扣减、环境因果、家户耦合、确定性、损坏存档。每条规则都用独立重算对照。</summary>
    public class HealthModelTests
    {
        private static HealthDayEnv Env(int temperature, int rain, int flood, int wet)
        {
            return new HealthDayEnv(temperature, rain, flood, wet);
        }

        private static int BandOf(NeedsParams np, int ageDays)
        {
            int years = ageDays / 360;
            return years < np.ChildMaxYears ? AgeBand.Child : (years >= np.ElderlyMinYears ? AgeBand.Elderly : AgeBand.Worker);
        }

        /// <summary>独立重算的发病风险：不调用被测的任何风险函数。</summary>
        private static int ExpectedRisk(HealthParams p, PopulationModel pop, int id, int disease, HealthDayEnv env)
        {
            NeedsParams np = NeedsFixture.Params();
            int household = pop.HouseholdOf(id);
            int band = BandOf(np, pop.AgeDays(id));
            int alive = 0, c = 0, w = 0, e = 0;
            for (int other = 1; other <= pop.PersonCount; other++)
            {
                if (pop.HouseholdOf(other) != household || !pop.IsAlive(other)) continue;
                alive++;
                int b = BandOf(np, pop.AgeDays(other));
                if (b == AgeBand.Child) c++; else if (b == AgeBand.Elderly) e++; else w++;
            }
            long load = (c + e) == 0 ? 0 : (w == 0 ? NeedsModel.MaxLoadPermille : Math.Min((long)NeedsModel.MaxLoadPermille, (long)(c + e) * 1000 / w));
            long risk;
            bool vulnerable = true;
            if (disease == 0)
            {
                risk = p.IntestinalBaseRisk10k + (1000L - p.SafeWaterPermille) * p.IntestinalUnsafeWaterRisk10k / 1000;
                if (env.FloodCells > 0) risk += p.IntestinalFloodRisk10k;
                if (alive > p.CrowdThreshold) risk += (long)(alive - p.CrowdThreshold) * p.CrowdRisk10kPerExtra;
            }
            else if (disease == 1)
            {
                long cold = Math.Max(0, np.ColdThreshold01C - env.Temperature01C);
                long effective = cold * (1000 - (long)p.FuelSupplyPermille * p.FuelProtectionPermille / 1000) / 1000;
                risk = p.RespiratoryBaseRisk10k + effective * p.ColdRisk10kPer01C;
            }
            else if (disease == 2)
            {
                risk = env.Temperature01C >= p.WetlandWarmThreshold01C ? Math.Min((long)p.WetRisk10kCap, (long)env.WetCells * p.WetRisk10kPerCell) : 0;
            }
            else if (disease == 3)
            {
                risk = (1000L - p.FoodSupplyPermille) * p.NutritionRisk10kAtFullDeficit / 1000;
                if (load >= p.HighLoadPermille) risk = risk * p.HighLoadMultiplierPermille / 1000;
            }
            else
            {
                risk = band == AgeBand.Worker ? p.WoundRisk10kWorker : p.WoundRisk10kOther;
                vulnerable = false;
            }
            if (vulnerable && band != AgeBand.Worker) risk = risk * p.VulnerableMultiplierPermille / 1000;
            return (int)Math.Min(10000L, risk);
        }

        private static IEnumerable<HealthParams> RiskVariants()
        {
            yield return HealthFixture.Params();
            yield return HealthFixture.Harsh();
            HealthParams crowded = HealthFixture.Harsh();
            crowded.CrowdThreshold = 1;
            crowded.CrowdRisk10kPerExtra = 37;
            crowded.HighLoadPermille = 0;
            crowded.HighLoadMultiplierPermille = 2500;
            crowded.VulnerableMultiplierPermille = 2300;
            yield return crowded;
            HealthParams partial = HealthFixture.Params();
            partial.SafeWaterPermille = 400;
            partial.FuelSupplyPermille = 300;
            partial.FoodSupplyPermille = 700;
            partial.FuelProtectionPermille = 650;
            yield return partial;
        }

        private static IEnumerable<HealthDayEnv> EnvGrid()
        {
            int[] temperatures = new int[] { -200, 0, 99, 100, 149, 150, 300 };
            int[] rains = new int[] { 0, 199, 200 };
            int[] floods = new int[] { 0, 5 };
            int[] wets = new int[] { 0, 1, 10, 100000 };
            for (int t = 0; t < temperatures.Length; t++)
                for (int r = 0; r < rains.Length; r++)
                    for (int f = 0; f < floods.Length; f++)
                        for (int w = 0; w < wets.Length; w++)
                            yield return Env(temperatures[t], rains[r], floods[f], wets[w]);
        }

        [Fact]
        public void RiskFormulas_MatchAnIndependentDerivation_ForEveryDiseaseAndEnvironment()
        {
            int checkedCases = 0;
            foreach (HealthParams p in RiskVariants())
            {
                for (ulong seed = 1; seed <= 3; seed++)
                {
                    HealthRig rig = HealthRig.Create(seed, p);
                    rig.Needs.StepDay(1, 100);
                    foreach (HealthDayEnv env in EnvGrid())
                    {
                        for (int id = 1; id <= rig.Pop.PersonCount; id++)
                        {
                            for (int d = 0; d < HealthParams.DiseaseCount; d++)
                            {
                                int expected = ExpectedRisk(p, rig.Pop, id, d, env);
                                int actual = rig.Health.ComputeRisk10k(id, d, env);
                                Assert.True(expected == actual,
                                    "风险不一致：种子 " + seed + " 人 " + id + " 病 " + d + " 环境(温度 " + env.Temperature01C + ", 雨 " + env.Rain01mm
                                    + ", 洪水格 " + env.FloodCells + ", 积水格 " + env.WetCells + ")：期望 " + expected + "，实际 " + actual);
                                checkedCases++;
                            }
                        }
                    }
                }
            }
            Assert.True(checkedCases > 10000);
        }

        [Fact]
        public void Risk_ChangesInTheExpectedDirection_WithEachCause()
        {
            HealthParams p = HealthFixture.NoRisk();
            p.IntestinalUnsafeWaterRisk10k = 200;
            p.IntestinalFloodRisk10k = 150;
            p.ColdRisk10kPer01C = 4;
            p.WetRisk10kPerCell = 3;
            p.WetRisk10kCap = 500;
            p.NutritionRisk10kAtFullDeficit = 800;
            HealthRig rig = HealthRig.Create(5UL, p);
            rig.Needs.StepDay(1, 100);
            int worker = -1;
            for (int id = 1; id <= rig.Pop.PersonCount && worker < 0; id++) { if (rig.Needs.Band(id) == AgeBand.Worker) worker = id; }
            Assert.True(worker > 0);
            HealthDayEnv calm = Env(200, 0, 0, 0);
            Assert.Equal(0, rig.Health.ComputeRisk10k(worker, HealthModel.Intestinal, calm));
            Assert.True(rig.Health.ComputeRisk10k(worker, HealthModel.Intestinal, Env(200, 0, 3, 0)) > 0);
            Assert.True(rig.Health.ComputeRisk10k(worker, HealthModel.Respiratory, Env(0, 0, 0, 0)) > rig.Health.ComputeRisk10k(worker, HealthModel.Respiratory, Env(90, 0, 0, 0)));
            Assert.Equal(0, rig.Health.ComputeRisk10k(worker, HealthModel.Wetland, Env(149, 0, 0, 50)));
            Assert.True(rig.Health.ComputeRisk10k(worker, HealthModel.Wetland, Env(150, 0, 0, 50)) > 0);
            Assert.True(rig.Health.ComputeRisk10k(worker, HealthModel.Wetland, Env(150, 0, 0, 100)) > rig.Health.ComputeRisk10k(worker, HealthModel.Wetland, Env(150, 0, 0, 50)));
            Assert.Equal(0, rig.Health.ComputeRisk10k(worker, HealthModel.Nutrition, calm));
        }

        [Fact]
        public void BadIndicesAndDayCounts_AreRejected()
        {
            HealthRig rig = HealthRig.Create(5UL, HealthFixture.NoRisk());
            rig.Needs.StepDay(1, 100);
            Assert.Throws<ArgumentOutOfRangeException>(() => rig.Health.ComputeRisk10k(0, 0, HealthRig.Calm));
            Assert.Throws<ArgumentOutOfRangeException>(() => rig.Health.ComputeRisk10k(1, 5, HealthRig.Calm));
            Assert.Throws<ArgumentOutOfRangeException>(() => rig.Health.Severity(rig.Pop.PersonCount + 1, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => rig.Health.StepDay(360, 0, HealthRig.Calm));
        }

        [Fact]
        public void NoExposureConditions_MeansNoDisease_EvenInHarshWeather()
        {
            HealthRig rig = HealthRig.Create(13UL, HealthFixture.NoRisk());
            HealthDayEnv[] envs = new HealthDayEnv[] { Env(-300, 1000, 50, 1000), Env(300, 0, 0, 100000), Env(100, 500, 3, 10), Env(150, 200, 1, 1) };
            for (int day = 0; day < 300; day++) rig.Step(envs[day % envs.Length]);
            Assert.Equal(0, rig.Health.SickCount);
            for (int d = 0; d < HealthParams.DiseaseCount; d++) Assert.Equal(0, rig.Health.CountWith(d));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        [InlineData(2)]
        [InlineData(3)]
        [InlineData(4)]
        public void Exposure_CausesOnset_OnlyWhenItsConditionHolds(int disease)
        {
            HealthParams p = HealthFixture.NoRisk();
            p.CrowdThreshold = 1000;
            p.FuelSupplyPermille = 0;
            p.FuelProtectionPermille = 0;
            HealthDayEnv on;
            HealthDayEnv off;
            if (disease == HealthModel.Intestinal) { p.IntestinalFloodRisk10k = 10000; on = Env(200, 0, 4, 0); off = Env(200, 0, 0, 0); }
            else if (disease == HealthModel.Respiratory) { p.ColdRisk10kPer01C = 10000; on = Env(99, 0, 0, 0); off = Env(100, 0, 0, 0); }
            else if (disease == HealthModel.Wetland) { p.WetRisk10kPerCell = 10000; p.WetRisk10kCap = 10000; on = Env(150, 0, 0, 1); off = Env(150, 0, 0, 0); }
            else if (disease == HealthModel.Nutrition) { p.NutritionRisk10kAtFullDeficit = 10000; p.FoodSupplyPermille = 0; on = Env(200, 0, 0, 0); off = on; }
            else { p.WoundRisk10kWorker = 10000; p.WoundRisk10kOther = 10000; on = Env(200, 0, 0, 0); off = on; }

            HealthRig sick = HealthRig.Create(7UL, p);
            sick.Step(on);
            Assert.Equal(sick.Pop.PersonCount, sick.Health.CountWith(disease));
            for (int other = 0; other < HealthParams.DiseaseCount; other++)
            {
                if (other != disease) Assert.Equal(0, sick.Health.CountWith(other));
            }
            for (int id = 1; id <= sick.Pop.PersonCount; id++) Assert.Equal(p.OnsetSeverity[disease], sick.Health.Severity(id, disease));

            if (disease == HealthModel.Nutrition)
            {
                // 条件由供给参数给定：满足供给就没有营养缺口，也就没有发病
                HealthParams fed = HealthFixture.NoRisk();
                fed.NutritionRisk10kAtFullDeficit = 10000;
                HealthRig rig = HealthRig.Create(7UL, fed);
                rig.Step(on);
                Assert.Equal(0, rig.Health.CountWith(disease));
            }
            else if (disease != HealthModel.Wound)
            {
                HealthRig well = HealthRig.Create(7UL, p);
                well.Step(off);
                Assert.Equal(0, well.Health.SickCount);
            }
            else
            {
                HealthRig well = HealthRig.Create(7UL, HealthFixture.NoRisk());
                well.Step(off);
                Assert.Equal(0, well.Health.SickCount);
            }
        }

        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        [InlineData(2)]
        [InlineData(4)]
        public void Progression_RisesWhileTheCauseHolds_AndRecoveryFallsWhenItStops(int disease)
        {
            HealthParams p = HealthFixture.NoRisk();
            p.CrowdThreshold = 1000;
            p.FuelSupplyPermille = 0;
            p.FuelProtectionPermille = 0;
            for (int d = 0; d < HealthParams.DiseaseCount; d++) { p.OnsetSeverity[d] = 200; p.ProgressPerDay[d] = 17; p.RecoveryPerDay[d] = 11; }
            HealthDayEnv on;
            HealthDayEnv off;
            if (disease == HealthModel.Intestinal) { p.IntestinalFloodRisk10k = 10000; on = Env(200, 0, 4, 0); off = Env(200, 0, 0, 0); }
            else if (disease == HealthModel.Respiratory) { p.ColdRisk10kPer01C = 10000; on = Env(50, 0, 0, 0); off = Env(200, 0, 0, 0); }
            else if (disease == HealthModel.Wetland) { p.WetRisk10kPerCell = 10000; p.WetRisk10kCap = 10000; on = Env(200, 0, 0, 5); off = Env(200, 0, 0, 0); }
            else { p.WoundRisk10kWorker = 10000; p.WoundRisk10kOther = 10000; on = Env(200, 300, 0, 0); off = Env(200, 0, 0, 0); }
            if (disease == HealthModel.Wound) p.InfectionRain01mm = 200;

            HealthRig up = HealthRig.Create(9UL, p);
            up.Step(on);
            up.Step(on);
            up.Step(on);
            for (int id = 1; id <= up.Pop.PersonCount; id++) Assert.Equal(200 + 2 * 17, up.Health.Severity(id, disease));

            HealthRig down = HealthRig.Create(9UL, p);
            down.Step(on);
            down.Step(off);
            for (int id = 1; id <= down.Pop.PersonCount; id++) Assert.Equal(200 - 11, down.Health.Severity(id, disease));
        }

        [Fact]
        public void IntestinalCourse_RisesToTheCap_ThenRecoversToZero_AndStaysWell()
        {
            HealthParams p = HealthFixture.NoRisk();
            p.IntestinalFloodRisk10k = 10000;
            HealthRig rig = HealthRig.Create(13UL, p);
            HealthDayEnv flood = Env(200, 0, 3, 0);
            for (int day = 1; day <= 30; day++)
            {
                rig.Step(flood);
                int expected = Math.Min(HealthParams.MaxSeverity, p.OnsetSeverity[0] + (day - 1) * p.ProgressPerDay[0]);
                for (int id = 1; id <= rig.Pop.PersonCount; id++) Assert.Equal(expected, rig.Health.Severity(id, 0));
            }
            int level = HealthParams.MaxSeverity;
            for (int day = 1; day <= 60; day++)
            {
                rig.Step(HealthRig.Calm);
                level = Math.Max(0, level - p.RecoveryPerDay[0]);
                for (int id = 1; id <= rig.Pop.PersonCount; id++) Assert.Equal(level, rig.Health.Severity(id, 0));
            }
            Assert.Equal(0, level);
            Assert.Equal(0, rig.Health.SickCount);
        }

        [Fact]
        public void Nutrition_PersistsWhileTheDeficitPersists_AndCapsAtTheMaximum()
        {
            HealthParams p = HealthFixture.NoRisk();
            p.FoodSupplyPermille = 0;
            p.NutritionRisk10kAtFullDeficit = 10000;
            HealthRig rig = HealthRig.Create(13UL, p);
            for (int day = 1; day <= 120; day++) rig.Step(HealthRig.Calm);
            for (int id = 1; id <= rig.Pop.PersonCount; id++) Assert.Equal(HealthParams.MaxSeverity, rig.Health.Severity(id, HealthModel.Nutrition));
            Assert.Equal(rig.Pop.PersonCount, rig.Health.IncapacitatedCount);
        }

        [Fact]
        public void HealthDrainAndRegen_FollowTheirExactFormulas_DayByDay()
        {
            HealthParams p = HealthFixture.Harsh();
            HealthDayEnv[] envs = new HealthDayEnv[] { Env(-100, 300, 4, 40), Env(180, 0, 0, 60), Env(30, 250, 0, 0), Env(220, 0, 2, 0) };
            int drainDays = 0;
            foreach (HealthParams variant in new HealthParams[] { p, HealthFixture.Params() })
            {
                HealthRig rig = HealthRig.Create(21UL, variant);
                bool deficit = variant.FoodSupplyPermille < 1000;
                for (int day = 0; day < 150; day++)
                {
                    int n = rig.Pop.PersonCount;
                    int[] before = new int[n];
                    for (int id = 1; id <= n; id++) before[id - 1] = rig.Pop.Health(id);
                    rig.Step(envs[day % envs.Length]);
                    for (int id = 1; id <= n; id++)
                    {
                        long delta = 0;
                        int total = 0;
                        for (int d = 0; d < HealthParams.DiseaseCount; d++)
                        {
                            int sev = rig.Health.Severity(id, d);
                            total += sev;
                            int rate = variant.DrainPermille[d];
                            if (d == HealthModel.Wound && sev >= variant.InfectedSeverity) rate = variant.InfectedDrainPermille;
                            delta -= (long)sev * rate / 1000;
                        }
                        if (total == 0 && !deficit) delta += variant.RegenPerDay;
                        long expected = Math.Max(0, Math.Min(1000, before[id - 1] + delta));
                        Assert.True(expected == rig.Pop.Health(id), "第 " + (day + 1) + " 天人 " + id + " 的健康：期望 " + expected + "，实际 " + rig.Pop.Health(id));
                        if (delta < 0) drainDays++;
                    }
                }
            }
            Assert.True(drainDays > 0, "测试前提：应该出现过因疾病扣健康的情况");
        }

        [Fact]
        public void Regen_RaisesHealthToTheCap_ButOnlyWithoutDiseaseAndWithoutANutritionDeficit()
        {
            HealthParams p = HealthFixture.NoRisk();
            p.RegenPerDay = 7;
            HealthRig fed = HealthRig.Create(4UL, p);
            int n = fed.Pop.PersonCount;
            int[] start = new int[n];
            for (int id = 1; id <= n; id++) start[id - 1] = fed.Pop.Health(id);
            for (int day = 1; day <= 40; day++)
            {
                fed.Step(HealthRig.Calm);
                for (int id = 1; id <= n; id++) Assert.Equal(Math.Min(1000, start[id - 1] + 7 * day), fed.Pop.Health(id));
            }

            HealthParams hungry = HealthFixture.NoRisk();
            hungry.RegenPerDay = 7;
            hungry.FoodSupplyPermille = 900;
            HealthRig rig = HealthRig.Create(4UL, hungry);
            for (int day = 1; day <= 40; day++) rig.Step(HealthRig.Calm);
            for (int id = 1; id <= n; id++) Assert.Equal(start[id - 1], rig.Pop.Health(id));
        }

        [Fact]
        public void WoundInfection_UsesTheInfectedDrainOnlyWhileSeverityIsAtOrAboveTheThreshold()
        {
            HealthParams p = HealthFixture.NoRisk();
            p.WoundRisk10kWorker = 10000;
            p.WoundRisk10kOther = 10000;
            p.OnsetSeverity[4] = 400;
            p.InfectedSeverity = 400;
            p.InfectedDrainPermille = 100;
            p.DrainPermille[4] = 10;
            p.RecoveryPerDay[4] = 20;
            HealthRig rig = HealthRig.Create(6UL, p);
            int n = rig.Pop.PersonCount;
            int[] h0 = new int[n];
            for (int id = 1; id <= n; id++) h0[id - 1] = rig.Pop.Health(id);
            rig.Step(HealthRig.Calm);
            for (int id = 1; id <= n; id++)
            {
                Assert.True(rig.Health.IsInfected(id));
                Assert.Equal(Math.Max(0, h0[id - 1] - 40), rig.Pop.Health(id));
                h0[id - 1] = rig.Pop.Health(id);
            }
            rig.Step(HealthRig.Calm);
            for (int id = 1; id <= n; id++)
            {
                Assert.False(rig.Health.IsInfected(id));
                Assert.Equal(380, rig.Health.Severity(id, HealthModel.Wound));
                Assert.Equal(Math.Max(0, h0[id - 1] - 3), rig.Pop.Health(id));
            }
        }

        [Fact]
        public void ExtremeParameters_KeepHealthBounded_AndNobodyDies()
        {
            HealthParams p = HealthFixture.Params();
            p.IntestinalBaseRisk10k = 10000;
            p.RespiratoryBaseRisk10k = 10000;
            p.NutritionRisk10kAtFullDeficit = 10000;
            p.FoodSupplyPermille = 0;
            p.WoundRisk10kWorker = 10000;
            p.WoundRisk10kOther = 10000;
            for (int d = 0; d < HealthParams.DiseaseCount; d++) { p.OnsetSeverity[d] = 1000; p.DrainPermille[d] = 1000; }
            HealthRig rig = HealthRig.Create(3UL, p);
            int n = rig.Pop.PersonCount;
            for (int day = 0; day < 200; day++)
            {
                rig.Step(Env(-200, 500, 10, 100));
                for (int id = 1; id <= n; id++) Assert.InRange(rig.Pop.Health(id), 0, 1000);
            }
            for (int id = 1; id <= n; id++)
            {
                Assert.Equal(0, rig.Pop.Health(id));
                Assert.True(rig.Pop.IsAlive(id), "S3c 不实现死亡：健康为 0 的人仍然在世");
            }
            Assert.Equal(n, rig.Pop.AliveCount);
        }

        [Fact]
        public void Disease_DoesNotChangeAgeHouseholdOrNeeds()
        {
            HealthRig sick = HealthRig.Create(13UL, HealthFixture.Harsh());
            HealthRig healthy = HealthRig.Create(13UL, HealthFixture.NoRisk());
            for (int day = 0; day < 120; day++)
            {
                HealthDayEnv env = Env(-50 + day, 100, day % 7 == 0 ? 3 : 0, 20);
                sick.Step(env);
                healthy.Step(env);
            }
            Assert.True(sick.Health.SickCount > 0, "测试前提：Harsh 世界应有病人");
            Assert.Equal(healthy.Needs.Digest(), sick.Needs.Digest());
            for (int id = 1; id <= sick.Pop.PersonCount; id++)
            {
                Assert.Equal(healthy.Pop.AgeDays(id), sick.Pop.AgeDays(id));
                Assert.Equal(healthy.Pop.HouseholdOf(id), sick.Pop.HouseholdOf(id));
                Assert.Equal(healthy.Pop.Stamina(id), sick.Pop.Stamina(id));
                Assert.Equal(healthy.Pop.JobOf(id), sick.Pop.JobOf(id));
            }
        }

        private static int CountOnsets(HealthRig rig, HealthDayEnv env, int days, int disease)
        {
            int onsets = 0;
            for (int day = 0; day < days; day++)
            {
                int n = rig.Pop.PersonCount;
                bool[] was = new bool[n];
                for (int id = 1; id <= n; id++) was[id - 1] = rig.Health.Severity(id, disease) > 0;
                rig.Step(env);
                for (int id = 1; id <= n; id++)
                {
                    if (!was[id - 1] && rig.Health.Severity(id, disease) > 0) onsets++;
                }
            }
            return onsets;
        }

        [Fact]
        public void EnvironmentalCausality_FloodWarmthWetnessFuelAndFoodChangeTheCaseCounts()
        {
            // 洪水 → 肠道病
            HealthParams water = HealthFixture.NoRisk();
            water.IntestinalFloodRisk10k = 1500;
            Assert.True(CountOnsets(HealthRig.Create(13UL, water), Env(200, 0, 5, 0), 100, 0) > 5);
            Assert.Equal(0, CountOnsets(HealthRig.Create(13UL, water), Env(200, 0, 0, 0), 100, 0));

            // 暖 + 积水 → 湿地病；冷或没有积水则没有
            HealthParams wet = HealthFixture.NoRisk();
            wet.WetRisk10kPerCell = 20;
            wet.WetRisk10kCap = 10000;
            Assert.True(CountOnsets(HealthRig.Create(13UL, wet), Env(200, 0, 0, 50), 100, 2) > 5);
            Assert.Equal(0, CountOnsets(HealthRig.Create(13UL, wet), Env(100, 0, 0, 50), 100, 2));
            Assert.Equal(0, CountOnsets(HealthRig.Create(13UL, wet), Env(200, 0, 0, 0), 100, 2));

            // 燃料保护 → 呼吸道病（同样的寒冷，燃料充足病例严格更少）
            HealthParams cold = HealthFixture.NoRisk();
            cold.ColdRisk10kPer01C = 3;
            HealthParams noFuel = HealthFixture.NoRisk();
            noFuel.ColdRisk10kPer01C = 3;
            noFuel.FuelSupplyPermille = 0;
            HealthDayEnv freezing = Env(-100, 0, 0, 0);
            PopulationParams big = PopulationFixture.Params();
            big.CountMin = 200;
            big.CountMax = 200;
            int withFuel = CountOnsets(HealthRig.Create(13UL, big, cold), freezing, 10, 1);
            int withoutFuel = CountOnsets(HealthRig.Create(13UL, big, noFuel), freezing, 10, 1);
            Assert.True(withoutFuel > withFuel * 2, "燃料保护没有明显减少呼吸道病：有燃料 " + withFuel + "，无燃料 " + withoutFuel);

            // 食物 → 营养缺乏
            HealthParams food = HealthFixture.NoRisk();
            food.NutritionRisk10kAtFullDeficit = 300;
            HealthParams hungry = HealthFixture.NoRisk();
            hungry.NutritionRisk10kAtFullDeficit = 300;
            hungry.FoodSupplyPermille = 200;
            Assert.Equal(0, CountOnsets(HealthRig.Create(13UL, food), HealthRig.Calm, 100, 3));
            Assert.True(CountOnsets(HealthRig.Create(13UL, hungry), HealthRig.Calm, 100, 3) > 5);
        }

        [Fact]
        public void VulnerableAgeBands_GetMoreCases_ThanWorkers_WhenTheMultiplierIsLarge()
        {
            HealthParams p = HealthFixture.NoRisk();
            p.IntestinalFloodRisk10k = 1000;
            p.VulnerableMultiplierPermille = 3000;
            PopulationParams population = PopulationFixture.Params();
            population.CountMin = 200;
            population.CountMax = 200;
            population.AgeMinYears = 0;
            population.AgeMaxYears = 70;
            HealthRig rig = HealthRig.Create(2UL, population, p);
            int vulnerableIds = 0, workerIds = 0;
            rig.Needs.StepDay(1, 100);
            for (int id = 1; id <= rig.Pop.PersonCount; id++) { if (rig.Needs.Band(id) == AgeBand.Worker) workerIds++; else vulnerableIds++; }
            Assert.True(vulnerableIds > 20 && workerIds > 20);
            int w = rig.Health.ComputeRisk10k(FirstWithBand(rig, AgeBand.Worker), 0, Env(200, 0, 3, 0));
            int v = rig.Health.ComputeRisk10k(FirstWithBand(rig, AgeBand.Child), 0, Env(200, 0, 3, 0));
            Assert.Equal(1000, w);
            Assert.Equal(3000, v);
        }

        private static int FirstWithBand(HealthRig rig, int band)
        {
            for (int id = 1; id <= rig.Pop.PersonCount; id++)
            {
                if (rig.Needs.Band(id) == band) return id;
            }
            throw new InvalidOperationException("没有这个年龄段的人");
        }

        private static void AssertHouseholdCoupling(HealthRig rig, HealthParams p)
        {
            NeedsParams np = NeedsFixture.Params();
            for (int h = 1; h <= rig.Pop.HouseholdCount; h++)
            {
                int sick = 0, incapacitatedWorkers = 0, c = 0, w = 0, e = 0;
                for (int i = 0; i < rig.Pop.HouseholdMemberCount(h); i++)
                {
                    int id = rig.Pop.HouseholdMemberAt(h, i);
                    int band = BandOf(np, rig.Pop.AgeDays(id));
                    int total = 0;
                    for (int d = 0; d < HealthParams.DiseaseCount; d++) total += rig.Health.Severity(id, d);
                    if (total > 0) sick++;
                    if (band == AgeBand.Child) c++; else if (band == AgeBand.Elderly) e++; else w++;
                    if (band == AgeBand.Worker && total >= p.IncapacitatedSeverity) incapacitatedWorkers++;
                }
                Assert.Equal(sick, rig.Health.HouseholdSick(h));
                Assert.Equal(incapacitatedWorkers, rig.Health.HouseholdIncapacitatedWorkers(h));
                int dependents = c + e + incapacitatedWorkers;
                int workers = w - incapacitatedWorkers;
                int load = dependents == 0 ? 0 : (workers <= 0 ? NeedsModel.MaxLoadPermille : (int)Math.Min((long)NeedsModel.MaxLoadPermille, (long)dependents * 1000 / workers));
                Assert.Equal(load, rig.Health.EffectiveLoadPermille(h));
                int pressure = 1000 + sick * p.SickPressurePermillePerSick;
                Assert.Equal(pressure, rig.Health.NeedPressurePermille(h));
                Assert.Equal((long)rig.Needs.Food(h) * pressure / 1000, rig.Health.EffectiveFood(h));
                Assert.Equal((long)rig.Needs.Water(h) * pressure / 1000, rig.Health.EffectiveWater(h));
                Assert.True(rig.Health.EffectiveLoadPermille(h) >= rig.Needs.LoadPermille(h), "疾病不会让抚养负担下降");
                Assert.True(rig.Health.EffectiveFood(h) >= rig.Needs.Food(h));
            }
        }

        [Fact]
        public void HouseholdCoupling_MatchesAnIndependentDerivation_ForEveryoneAndForPartOfThePopulationSick()
        {
            HealthParams everyone = HealthFixture.NoRisk();
            everyone.IntestinalFloodRisk10k = 10000;
            everyone.OnsetSeverity[0] = 400;
            everyone.IncapacitatedSeverity = 300;
            HealthRig all = HealthRig.Create(13UL, everyone);
            all.Step(Env(200, 0, 3, 0));
            AssertHouseholdCoupling(all, everyone);
            for (int h = 1; h <= all.Pop.HouseholdCount; h++) Assert.Equal(all.Pop.HouseholdMemberCount(h), all.Health.HouseholdSick(h));

            HealthParams half = HealthFixture.NoRisk();
            half.IntestinalFloodRisk10k = 4000;
            half.OnsetSeverity[0] = 400;
            half.IncapacitatedSeverity = 300;
            half.VulnerableMultiplierPermille = 1000;
            bool sawLoadIncrease = false;
            for (ulong seed = 1; seed <= 8; seed++)
            {
                HealthRig rig = HealthRig.Create(seed, half);
                rig.Step(Env(200, 0, 3, 0));
                AssertHouseholdCoupling(rig, half);
                for (int h = 1; h <= rig.Pop.HouseholdCount; h++)
                {
                    if (rig.Health.EffectiveLoadPermille(h) > rig.Needs.LoadPermille(h)) sawLoadIncrease = true;
                }
            }
            Assert.True(sawLoadIncrease, "测试前提：应至少有一个家户因劳动者病倒而抚养负担上升");
        }

        [Fact]
        public void HealthyHouseholds_HaveNoEffectOnLoadOrNeeds()
        {
            HealthRig rig = HealthRig.Create(13UL, HealthFixture.NoRisk());
            rig.Step(HealthRig.Calm);
            for (int h = 1; h <= rig.Pop.HouseholdCount; h++)
            {
                Assert.Equal(rig.Needs.LoadPermille(h), rig.Health.EffectiveLoadPermille(h));
                Assert.Equal(1000, rig.Health.NeedPressurePermille(h));
                Assert.Equal((long)rig.Needs.Food(h), rig.Health.EffectiveFood(h));
                Assert.Equal((long)rig.Needs.Water(h), rig.Health.EffectiveWater(h));
            }
        }

        [Fact]
        public void SameSeedSameCourse_DifferentSeedsDiverge()
        {
            HealthRig a = HealthRig.Create(13UL, HealthFixture.Harsh());
            HealthRig b = HealthRig.Create(13UL, HealthFixture.Harsh());
            HashSet<ulong> digests = new HashSet<ulong>();
            for (int day = 0; day < 150; day++)
            {
                HealthDayEnv env = Env(60 - day, 120, day % 11 == 0 ? 2 : 0, day % 5);
                a.Step(env);
                b.Step(env);
                Assert.Equal(a.Health.Digest(), b.Health.Digest());
            }
            Assert.Equal(HealthFixture.SerializeModel(a.Health), HealthFixture.SerializeModel(b.Health));
            Assert.True(a.Health.SickCount > 0);
            for (ulong seed = 20; seed < 26; seed++)
            {
                HealthRig other = HealthRig.Create(seed, HealthFixture.Harsh());
                for (int day = 0; day < 150; day++) other.Step(Env(60 - day, 120, day % 11 == 0 ? 2 : 0, day % 5));
                digests.Add(other.Health.Digest());
            }
            Assert.Equal(6, digests.Count);
        }

        [Fact]
        public void Randomness_IsKeyedByGlobalDay_NotByTheOrderOfCalls()
        {
            // 同一个状态、同一天、同一个环境，结果相同；换一天（键不同）结果可以不同
            HealthParams p = HealthFixture.NoRisk();
            p.IntestinalFloodRisk10k = 3000;
            HealthDayEnv flood = Env(200, 0, 3, 0);
            HealthRig a = HealthRig.Create(5UL, p);
            HealthRig b = HealthRig.Create(5UL, p);
            a.Pop.StepDay(); a.Needs.StepDay(1, 200); a.Health.StepDay(400, 1, flood);
            b.Pop.StepDay(); b.Needs.StepDay(1, 200); b.Health.StepDay(400, 1, flood);
            Assert.Equal(a.Health.Digest(), b.Health.Digest());
            HealthRig c = HealthRig.Create(5UL, p);
            c.Pop.StepDay(); c.Needs.StepDay(1, 200); c.Health.StepDay(401, 1, flood);
            Assert.True(a.Health.Digest() != c.Health.Digest(), "换一个全局日，随机结果应当不同");
        }

        [Fact]
        public void Serialize_RoundTripsExactly_AndContinuesIdentically()
        {
            HealthRig original = HealthRig.Create(13UL, HealthFixture.Harsh());
            for (int day = 0; day < 80; day++) original.Step(Env(50 - day, 150, day % 9 == 0 ? 2 : 0, day % 6));
            Assert.True(original.Health.SickCount > 0);
            byte[] bytes = HealthFixture.SerializeModel(original.Health);

            HealthRig restored = HealthRig.Create(13UL, HealthFixture.Harsh());
            // 人口与需求在系统里由各自的存档段恢复；这里把它们推进到同一状态
            for (int day = 0; day < 80; day++) { restored.Day++; restored.Pop.StepDay(); }
            restored.Needs.StepDay(80, original.Needs.Temperature01C);
            HealthFixture.DeserializeModel(restored.Health, bytes);
            Assert.Equal(original.Health.Digest(), restored.Health.Digest());
            Assert.Equal(bytes, HealthFixture.SerializeModel(restored.Health));
        }

        [Fact]
        public void Deserialize_RejectsCorruptedState_AndLeavesTheModelUntouched()
        {
            HealthRig source = HealthRig.Create(13UL, HealthFixture.Harsh());
            for (int day = 0; day < 40; day++) source.Step(Env(0, 150, 2, 5));
            byte[] good = HealthFixture.SerializeModel(source.Health);
            // 布局：people, processedDays，之后每个人 5 个 int（严重度）
            int header = 8;

            byte[][] bads = new byte[6][];
            for (int i = 0; i < bads.Length; i++) bads[i] = (byte[])good.Clone();
            NeedsFixture.WriteInt(bads[0], header, 1001);
            NeedsFixture.WriteInt(bads[1], header + 4 * 7, -1);
            NeedsFixture.WriteInt(bads[2], 4, -1);
            NeedsFixture.WriteInt(bads[3], 0, source.Pop.PersonCount + 1);
            NeedsFixture.WriteInt(bads[4], header + 4 * (source.Pop.PersonCount * 5 - 1), 1000000);
            NeedsFixture.WriteInt(bads[5], 0, 0);
            for (int i = 0; i < bads.Length; i++)
            {
                HealthRig target = HealthRig.Create(13UL, HealthFixture.Harsh());
                target.Step(HealthRig.Calm);
                ulong before = target.Health.Digest();
                bool threw = false;
                try { HealthFixture.DeserializeModel(target.Health, bads[i]); }
                catch (InvalidDataException) { threw = true; }
                catch (EndOfStreamException) { threw = true; }
                Assert.True(threw, "第 " + i + " 种损坏没有被拒绝");
                Assert.Equal(before, target.Health.Digest());
            }
        }

        [Fact]
        public void UnprocessedState_MustBeAllZero()
        {
            HealthRig fresh = HealthRig.Create(13UL, HealthFixture.Harsh());
            byte[] bytes = HealthFixture.SerializeModel(fresh.Health);
            NeedsFixture.WriteInt(bytes, 8 + 4 * 3, 5);
            HealthRig target = HealthRig.Create(13UL, HealthFixture.Harsh());
            Assert.Throws<InvalidDataException>(() => HealthFixture.DeserializeModel(target.Health, bytes));
        }
    }
}
