using System.Collections.Generic;
using System.IO;
using Colony.Core.Needs;
using Colony.Core.Population;
using Xunit;

namespace Colony.Tests
{
    /// <summary>家户构成、抚养负担与每日需求：用独立重算对照模型，覆盖边界、年龄段切换与损坏存档。</summary>
    public class NeedsModelTests
    {
        private static PopulationModel Pop(ulong seed)
        {
            return new PopulationModel(seed, PopulationFixture.Params());
        }

        private static NeedsModel MakeNeeds(PopulationModel pop)
        {
            return new NeedsModel(NeedsFixture.Params(), pop);
        }

        /// <summary>独立重算：按人逐个累加，不复用被测代码里的任何函数。</summary>
        private static void AssertMatchesIndependentDerivation(PopulationModel pop, NeedsModel needs, NeedsParams p, int temperature)
        {
            int cold = System.Math.Max(0, p.ColdThreshold01C - temperature);
            long perPerson = System.Math.Min((long)p.FuelMaxMilliPerPerson, (long)cold * p.FuelMilliPerPersonPer01C);
            for (int h = 1; h <= pop.HouseholdCount; h++)
            {
                int c = 0, w = 0, e = 0, food = 0, water = 0;
                for (int id = 1; id <= pop.PersonCount; id++)
                {
                    if (pop.HouseholdOf(id) != h) continue;
                    int years = pop.AgeDays(id) / 360;
                    if (years < p.ChildMaxYears) { c++; food += p.FoodChild; water += p.WaterChild; }
                    else if (years >= p.ElderlyMinYears) { e++; food += p.FoodElderly; water += p.WaterElderly; }
                    else { w++; food += p.FoodWorker; water += p.WaterWorker; }
                }
                Assert.Equal(c, needs.Children(h));
                Assert.Equal(w, needs.Workers(h));
                Assert.Equal(e, needs.Elderly(h));
                Assert.Equal(food, needs.Food(h));
                Assert.Equal(water, needs.Water(h));
                Assert.Equal((int)((c + w + e) * perPerson), needs.Fuel(h));
                int expectedLoad = (c + e) == 0 ? 0 : (w == 0 ? NeedsModel.MaxLoadPermille : System.Math.Min(NeedsModel.MaxLoadPermille, (c + e) * 1000 / w));
                Assert.Equal(expectedLoad, needs.LoadPermille(h));
            }
        }

        [Fact]
        public void BeforeTheFirstDay_EverythingIsZero()
        {
            PopulationModel pop = Pop(13UL);
            NeedsModel needs = MakeNeeds(pop);
            Assert.Equal(0, needs.ProcessedDays);
            Assert.Equal(0, needs.Temperature01C);
            Assert.Equal(0L, needs.TotalFood + needs.TotalWater + needs.TotalFuel);
            for (int h = 1; h <= pop.HouseholdCount; h++) Assert.Equal(0, needs.Children(h) + needs.Workers(h) + needs.Elderly(h) + needs.LoadPermille(h));
        }

        [Fact]
        public void StepDay_MatchesAnIndependentDerivation_AcrossSeedsAndTemperatures()
        {
            NeedsParams p = NeedsFixture.Params();
            int[] temperatures = new int[] { 253, 100, 99, 50, 0, -50, -126, -300 };
            for (ulong seed = 0; seed < 12; seed++)
            {
                PopulationModel pop = Pop(seed);
                NeedsModel needs = MakeNeeds(pop);
                for (int t = 0; t < temperatures.Length; t++)
                {
                    needs.StepDay(t + 1, temperatures[t]);
                    Assert.Equal(t + 1, needs.ProcessedDays);
                    Assert.Equal(temperatures[t], needs.Temperature01C);
                    AssertMatchesIndependentDerivation(pop, needs, p, temperatures[t]);
                }
            }
        }

        [Fact]
        public void Composition_CoversEveryoneExactlyOnce_AndTotalsAreSumsOfHouseholds()
        {
            PopulationModel pop = Pop(7UL);
            NeedsModel needs = MakeNeeds(pop);
            needs.StepDay(1, 20);
            int people = 0;
            long food = 0, water = 0, fuel = 0;
            for (int h = 1; h <= pop.HouseholdCount; h++)
            {
                people += needs.Children(h) + needs.Workers(h) + needs.Elderly(h);
                food += needs.Food(h);
                water += needs.Water(h);
                fuel += needs.Fuel(h);
            }
            Assert.Equal(pop.PersonCount, people);
            Assert.Equal(food, needs.TotalFood);
            Assert.Equal(water, needs.TotalWater);
            Assert.Equal(fuel, needs.TotalFuel);
        }

        [Fact]
        public void PerPersonDemands_FollowTheAgeBand()
        {
            NeedsParams p = NeedsFixture.Params();
            PopulationModel pop = Pop(5UL);
            NeedsModel needs = MakeNeeds(pop);
            for (int id = 1; id <= pop.PersonCount; id++)
            {
                int band = needs.Band(id);
                int years = pop.AgeDays(id) / 360;
                int expectedBand = years < p.ChildMaxYears ? AgeBand.Child : (years >= p.ElderlyMinYears ? AgeBand.Elderly : AgeBand.Worker);
                Assert.Equal(expectedBand, band);
                int food = band == AgeBand.Child ? p.FoodChild : (band == AgeBand.Elderly ? p.FoodElderly : p.FoodWorker);
                int water = band == AgeBand.Child ? p.WaterChild : (band == AgeBand.Elderly ? p.WaterElderly : p.WaterWorker);
                Assert.Equal(food, needs.FoodDemandOf(id));
                Assert.Equal(water, needs.WaterDemandOf(id));
            }
        }

        [Fact]
        public void Fuel_IsZeroAtOrAboveTheThreshold_GrowsWithColdAndIsCapped()
        {
            NeedsParams p = NeedsFixture.Params();
            PopulationModel pop = Pop(3UL);
            NeedsModel needs = MakeNeeds(pop);
            needs.StepDay(1, p.ColdThreshold01C);
            Assert.Equal(0L, needs.TotalFuel);
            needs.StepDay(2, p.ColdThreshold01C + 150);
            Assert.Equal(0L, needs.TotalFuel);
            needs.StepDay(3, p.ColdThreshold01C - 10);
            long mild = needs.TotalFuel;
            Assert.Equal((long)pop.PersonCount * 10 * p.FuelMilliPerPersonPer01C, mild);
            needs.StepDay(4, p.ColdThreshold01C - 50);
            Assert.True(needs.TotalFuel > mild);
            needs.StepDay(5, -1000);
            Assert.Equal((long)pop.PersonCount * p.FuelMaxMilliPerPerson, needs.TotalFuel);
        }

        [Fact]
        public void LoadPermille_HandlesNoDependentsNoWorkersAndMixedHouseholds()
        {
            PopulationParams allChildren = PopulationFixture.Params();
            allChildren.AgeMinYears = 0;
            allChildren.AgeMaxYears = 10;
            PopulationModel pop = new PopulationModel(1UL, allChildren);
            NeedsModel needs = MakeNeeds(pop);
            needs.StepDay(1, 200);
            for (int h = 1; h <= pop.HouseholdCount; h++)
            {
                Assert.Equal(0, needs.Workers(h));
                Assert.Equal(NeedsModel.MaxLoadPermille, needs.LoadPermille(h));
            }

            PopulationParams allWorkers = PopulationFixture.Params();
            allWorkers.AgeMinYears = 20;
            allWorkers.AgeMaxYears = 40;
            pop = new PopulationModel(1UL, allWorkers);
            needs = MakeNeeds(pop);
            needs.StepDay(1, 200);
            for (int h = 1; h <= pop.HouseholdCount; h++) Assert.Equal(0, needs.LoadPermille(h));

            // 1 个劳动者养 1 个儿童 = 1000；1 个劳动者养 2 个依赖者 = 2000（由构成直接给出）
            PopulationParams mixed = PopulationFixture.Params();
            mixed.AgeMinYears = 0;
            mixed.AgeMaxYears = 60;
            pop = new PopulationModel(11UL, mixed);
            needs = MakeNeeds(pop);
            needs.StepDay(1, 200);
            bool sawPositive = false;
            for (int h = 1; h <= pop.HouseholdCount; h++)
            {
                if (needs.Workers(h) > 0 && needs.Children(h) + needs.Elderly(h) > 0)
                {
                    Assert.Equal((needs.Children(h) + needs.Elderly(h)) * 1000 / needs.Workers(h), needs.LoadPermille(h));
                    sawPositive = true;
                }
            }
            Assert.True(sawPositive, "测试前提：应至少有一个同时有劳动者与被抚养者的家户");
        }

        [Fact]
        public void AgeBandsChangeAsPeopleAge_AndNeedsFollowThem()
        {
            PopulationParams p = PopulationFixture.Params();
            p.AgeMinYears = 14;
            p.AgeMaxYears = 14;
            PopulationModel pop = new PopulationModel(2UL, p);
            NeedsModel needs = MakeNeeds(pop);
            needs.StepDay(1, 200);
            int childrenBefore = 0;
            for (int h = 1; h <= pop.HouseholdCount; h++) childrenBefore += needs.Children(h);
            Assert.True(childrenBefore > 0 && childrenBefore <= pop.PersonCount);
            long foodBefore = needs.TotalFood;

            for (int day = 0; day < 360; day++) pop.StepDay();
            needs.StepDay(2, 200);
            int childrenAfter = 0;
            int workers = 0;
            for (int h = 1; h <= pop.HouseholdCount; h++) { childrenAfter += needs.Children(h); workers += needs.Workers(h); }
            Assert.Equal(0, childrenAfter);
            Assert.Equal(pop.PersonCount, workers);
            Assert.True(needs.TotalFood > foodBefore || childrenBefore == 0);
        }

        [Fact]
        public void SameInputs_SameDigest_DifferentInputs_DifferentDigest()
        {
            PopulationModel a = Pop(13UL);
            PopulationModel b = Pop(13UL);
            NeedsModel na = MakeNeeds(a);
            NeedsModel nb = MakeNeeds(b);
            na.StepDay(1, 50);
            nb.StepDay(1, 50);
            Assert.Equal(na.Digest(), nb.Digest());
            Assert.Equal(NeedsFixture.SerializeModel(na), NeedsFixture.SerializeModel(nb));

            nb.StepDay(2, 51);
            Assert.True(na.Digest() != nb.Digest());

            HashSet<ulong> digests = new HashSet<ulong>();
            for (ulong seed = 0; seed < 6; seed++)
            {
                PopulationModel pop = Pop(seed);
                NeedsModel needs = MakeNeeds(pop);
                needs.StepDay(1, 50);
                digests.Add(needs.Digest());
            }
            Assert.Equal(6, digests.Count);
        }

        [Fact]
        public void StepDay_RejectsANonPositiveDayCount()
        {
            NeedsModel needs = MakeNeeds(Pop(1UL));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => needs.StepDay(0, 0));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => needs.Children(0));
        }

        [Fact]
        public void Serialize_RoundTripsExactly_AndContinuesIdentically()
        {
            PopulationModel popA = Pop(13UL);
            NeedsModel original = MakeNeeds(popA);
            original.StepDay(1, 30);
            original.StepDay(2, -40);
            byte[] bytes = NeedsFixture.SerializeModel(original);

            PopulationModel popB = Pop(13UL);
            NeedsModel restored = MakeNeeds(popB);
            NeedsFixture.DeserializeModel(restored, bytes);
            Assert.Equal(original.Digest(), restored.Digest());
            Assert.Equal(bytes, NeedsFixture.SerializeModel(restored));
            popA.StepDay();
            popB.StepDay();
            original.StepDay(3, 10);
            restored.StepDay(3, 10);
            Assert.Equal(original.Digest(), restored.Digest());
        }

        [Fact]
        public void Deserialize_RejectsCorruptedState_AndLeavesTheModelUntouched()
        {
            PopulationModel source = Pop(13UL);
            NeedsModel good = MakeNeeds(source);
            good.StepDay(1, -60);
            byte[] bytes = NeedsFixture.SerializeModel(good);
            // 布局：3 个头字段（households, processedDays, temperature）；之后每个家户 7 个 int：children, workers, elderly, load, food, water, fuel
            int header = 12;
            int householdSize = 7 * 4;
            string[] fields = new string[] { "children", "workers", "elderly", "load", "food", "water", "fuel" };
            for (int f = 0; f < 7; f++)
            {
                byte[] bad = (byte[])bytes.Clone();
                int original = System.BitConverter.ToInt32(bad, header + householdSize + f * 4);
                NeedsFixture.WriteInt(bad, header + householdSize + f * 4, original + 1);
                PopulationModel pop = Pop(13UL);
                NeedsModel target = MakeNeeds(pop);
                target.StepDay(1, 5);
                ulong before = target.Digest();
                Assert.True(Throws(() => NeedsFixture.DeserializeModel(target, bad)), "篡改家户 2 的 " + fields[f] + " 没有被拒绝");
                Assert.Equal(before, target.Digest());
            }

            byte[] wrongTemperature = (byte[])bytes.Clone();
            NeedsFixture.WriteInt(wrongTemperature, 8, 200);
            Assert.True(Throws(() => NeedsFixture.DeserializeModel(MakeNeeds(Pop(13UL)), wrongTemperature)), "温度与燃料不一致没有被拒绝");

            byte[] wrongHouseholds = (byte[])bytes.Clone();
            NeedsFixture.WriteInt(wrongHouseholds, 0, source.HouseholdCount + 1);
            Assert.True(Throws(() => NeedsFixture.DeserializeModel(MakeNeeds(Pop(13UL)), wrongHouseholds)), "家户数不一致没有被拒绝");

            byte[] negativeDays = (byte[])bytes.Clone();
            NeedsFixture.WriteInt(negativeDays, 4, -1);
            Assert.True(Throws(() => NeedsFixture.DeserializeModel(MakeNeeds(Pop(13UL)), negativeDays)), "负的已处理天数没有被拒绝");

            byte[] absurdTemperature = (byte[])bytes.Clone();
            NeedsFixture.WriteInt(absurdTemperature, 8, 1000000);
            Assert.True(Throws(() => NeedsFixture.DeserializeModel(MakeNeeds(Pop(13UL)), absurdTemperature)), "离谱的温度没有被拒绝");
        }

        [Fact]
        public void Deserialize_RejectsStateThatDoesNotMatchTheLoadedPopulation()
        {
            PopulationModel popA = Pop(13UL);
            NeedsModel a = MakeNeeds(popA);
            a.StepDay(1, 30);
            byte[] bytes = NeedsFixture.SerializeModel(a);
            // 另一个种子的人口：家户数可能相同也可能不同，但构成不可能处处一致
            for (ulong seed = 100; seed < 106; seed++)
            {
                PopulationModel other = Pop(seed);
                Assert.True(Throws(() => NeedsFixture.DeserializeModel(MakeNeeds(other), bytes)), "种子 " + seed + " 的人口接受了种子 13 的需求状态");
            }
        }

        [Fact]
        public void UnprocessedState_RequiresAZeroTemperatureAndZeroValues()
        {
            PopulationModel pop = Pop(13UL);
            byte[] bytes = NeedsFixture.SerializeModel(MakeNeeds(pop));
            byte[] bad = (byte[])bytes.Clone();
            NeedsFixture.WriteInt(bad, 8, 5);
            Assert.True(Throws(() => NeedsFixture.DeserializeModel(MakeNeeds(Pop(13UL)), bad)));
            bad = (byte[])bytes.Clone();
            NeedsFixture.WriteInt(bad, 12, 1);
            Assert.True(Throws(() => NeedsFixture.DeserializeModel(MakeNeeds(Pop(13UL)), bad)));
        }

        private static bool Throws(System.Action action)
        {
            try
            {
                action();
            }
            catch (InvalidDataException)
            {
                return true;
            }
            return false;
        }
    }
}
