using System;
using Colony.Core.Agriculture;
using Colony.Core.Storage;
using Xunit;

namespace Colony.Tests
{
    public class StorageModelTests
    {
        /// <summary>A：只收粮和种子，容量 100，腐败系数 500；B：什么都收，容量 50，腐败系数 1000。粮的基础腐败率 1000/万。</summary>
        private static StorageParams Layout()
        {
            StorageParams p = new StorageParams();
            p.ContainerCount = 2;
            p.AcceptMask[0] = 3;
            p.Capacity[0] = 100;
            p.SpoilFactorPermille[0] = 500;
            p.AcceptMask[1] = (1 << ResourceKind.ExtendedCount) - 1;
            p.Capacity[1] = 50;
            p.SpoilFactorPermille[1] = 1000;
            p.SpoilBase10k[ResourceKind.Food] = 1000;
            return p;
        }

        private static ResourceModel Make(Action<StorageParams> tweak, long[] initial)
        {
            StorageParams p = Layout();
            if (tweak != null) tweak(p);
            return new ResourceModel(initial ?? new long[ResourceKind.ExtendedCount], p);
        }

        private static ResourceModel Make() { return Make(null, null); }

        private static long InSum(ResourceModel m, int kind)
        {
            long t = 0;
            for (int c = 0; c < FlowCause.Count; c++) { if (FlowCause.IsIn(c)) t += m.Flow(kind, c); }
            return t;
        }

        private static long OutSum(ResourceModel m, int kind)
        {
            long t = 0;
            for (int c = 0; c < FlowCause.Count; c++) { if (FlowCause.IsOut(c)) t += m.Flow(kind, c); }
            return t;
        }

        [Fact]
        public void Constructor_RequiresLayoutAndThirteenKinds()
        {
            Assert.Throws<ArgumentNullException>(() => new ResourceModel(new long[ResourceKind.ExtendedCount], null));
            Assert.Throws<ArgumentException>(() => new ResourceModel(new long[ResourceKind.Count], Layout()));
            Assert.True(Make().HasContainers);
            Assert.Equal(ResourceKind.ExtendedCount, Make().KindCount);
            Assert.False(new ResourceModel(new long[ResourceKind.Count]).HasContainers);
        }

        [Fact]
        public void Constructor_RejectsInitialStockThatDoesNotFit()
        {
            long[] initial = new long[ResourceKind.ExtendedCount];
            initial[ResourceKind.Food] = 151;
            Assert.Throws<ArgumentException>(() => new ResourceModel(initial, Layout()));
            initial[ResourceKind.Food] = 150;
            ResourceModel m = new ResourceModel(initial, Layout());
            Assert.Equal(150, m.Stock(ResourceKind.Food));
            Assert.Equal(100, m.ContainerStock(0, ResourceKind.Food));
            Assert.Equal(50, m.ContainerStock(1, ResourceKind.Food));
        }

        [Fact]
        public void Produce_FillsContainersInIndexOrder()
        {
            ResourceModel m = Make();
            Assert.Equal(70, m.Produce(ResourceKind.Food, 70, FlowCause.InHarvest));
            Assert.Equal(70, m.ContainerStock(0, ResourceKind.Food));
            Assert.Equal(0, m.ContainerStock(1, ResourceKind.Food));
            Assert.Equal(40, m.Produce(ResourceKind.Food, 40, FlowCause.InHarvest));
            Assert.Equal(100, m.ContainerStock(0, ResourceKind.Food));
            Assert.Equal(10, m.ContainerStock(1, ResourceKind.Food));
        }

        [Fact]
        public void Produce_OnlyUsesContainersThatAcceptTheKind()
        {
            ResourceModel m = Make();
            Assert.Equal(50, m.Produce(ResourceKind.Timber, 80, FlowCause.InGather));
            Assert.Equal(0, m.ContainerStock(0, ResourceKind.Timber));
            Assert.Equal(50, m.ContainerStock(1, ResourceKind.Timber));
            Assert.Equal(30, m.Flow(ResourceKind.Timber, FlowCause.Overflow));
            Assert.Equal(50, m.CapacityFor(ResourceKind.Timber));
            Assert.Equal(150, m.CapacityFor(ResourceKind.Food));
        }

        [Fact]
        public void Capacity_IsSharedByEveryKindInAContainer()
        {
            ResourceModel m = Make();
            m.Produce(ResourceKind.Timber, 30, FlowCause.InGather);
            Assert.Equal(20, m.FreeSpaceFor(ResourceKind.Timber));
            Assert.Equal(120, m.FreeSpaceFor(ResourceKind.Food));
            m.Produce(ResourceKind.Food, 130, FlowCause.InHarvest);
            Assert.Equal(20, m.ContainerStock(1, ResourceKind.Food));
            Assert.Equal(50, m.ContainerUsed(1));
            Assert.Equal(0, m.FreeSpaceFor(ResourceKind.Timber));
            Assert.Equal(0, m.Produce(ResourceKind.Timber, 5, FlowCause.InGather));
        }

        [Fact]
        public void Overflow_IsRecordedAndNeverEntersTheLedger()
        {
            ResourceModel m = Make();
            Assert.Equal(150, m.Produce(ResourceKind.Food, 200, FlowCause.InHarvest));
            Assert.Equal(150, m.Stock(ResourceKind.Food));
            Assert.Equal(150, m.Produced(ResourceKind.Food));
            Assert.Equal(50, m.Flow(ResourceKind.Food, FlowCause.Overflow));
            Assert.Equal(50, m.DayFlow(ResourceKind.Food, FlowCause.Overflow));
        }

        [Fact]
        public void Take_RemovesFromTheMostPerishableContainerFirst()
        {
            ResourceModel m = Make();
            m.Produce(ResourceKind.Food, 130, FlowCause.InHarvest);
            Assert.Equal(30, m.ContainerStock(1, ResourceKind.Food));
            Assert.Equal(20, m.TakeUpTo(ResourceKind.Food, 20, FlowCause.OutEat));
            Assert.Equal(100, m.ContainerStock(0, ResourceKind.Food));
            Assert.Equal(10, m.ContainerStock(1, ResourceKind.Food));
            Assert.Equal(30, m.TakeUpTo(ResourceKind.Food, 30, FlowCause.OutEat));
            Assert.Equal(0, m.ContainerStock(1, ResourceKind.Food));
            Assert.Equal(80, m.ContainerStock(0, ResourceKind.Food));
        }

        [Fact]
        public void ConsumeOrder_SortsBySpoilFactorThenIndex()
        {
            StorageParams p = Layout();
            Assert.Equal(new[] { 1, 0 }, p.ConsumeOrder());
            p.SpoilFactorPermille[0] = 1000;
            Assert.Equal(new[] { 0, 1 }, p.ConsumeOrder());
            p.SpoilFactorPermille[0] = 0;
            p.SpoilFactorPermille[1] = 0;
            Assert.Equal(new[] { 0, 1 }, p.ConsumeOrder());
        }

        [Fact]
        public void TryTake_RefusesAndRecordsShortageWhenShort()
        {
            ResourceModel m = Make();
            m.Produce(ResourceKind.Food, 10, FlowCause.InHarvest);
            Assert.False(m.TryTake(ResourceKind.Food, 15, FlowCause.OutInput));
            Assert.Equal(10, m.Stock(ResourceKind.Food));
            Assert.Equal(5, m.Flow(ResourceKind.Food, FlowCause.Shortage));
            Assert.True(m.TryTake(ResourceKind.Food, 10, FlowCause.OutInput));
            Assert.Equal(0, m.Stock(ResourceKind.Food));
            Assert.Equal(10, m.Flow(ResourceKind.Food, FlowCause.OutInput));
        }

        [Fact]
        public void TakeUpTo_RecordsShortageOnlyWhenAsked()
        {
            ResourceModel m = Make();
            m.Produce(ResourceKind.Food, 10, FlowCause.InHarvest);
            Assert.Equal(10, m.TakeUpTo(ResourceKind.Food, 25, FlowCause.OutEat, false));
            Assert.Equal(0, m.Flow(ResourceKind.Food, FlowCause.Shortage));
            m.Produce(ResourceKind.Food, 10, FlowCause.InHarvest);
            Assert.Equal(10, m.TakeUpTo(ResourceKind.Food, 25, FlowCause.OutEat));
            Assert.Equal(15, m.Flow(ResourceKind.Food, FlowCause.Shortage));
            m.RecordShortage(ResourceKind.Food, 7);
            Assert.Equal(22, m.Flow(ResourceKind.Food, FlowCause.Shortage));
        }

        [Fact]
        public void CauseTotals_AlwaysMatchTheLedger()
        {
            ResourceModel m = Make();
            m.Produce(ResourceKind.Food, 90, FlowCause.InHarvest);
            m.Produce(ResourceKind.Food, 30, FlowCause.InProcess);
            m.TakeUpTo(ResourceKind.Food, 40, FlowCause.OutEat);
            m.TryTake(ResourceKind.Food, 10, FlowCause.OutSow);
            m.ApplySpoilage();
            m.Produce(ResourceKind.Timber, 20, FlowCause.InGather);
            m.TakeUpTo(ResourceKind.Timber, 5, FlowCause.OutHeat);
            for (int k = 0; k < ResourceKind.ExtendedCount; k++)
            {
                Assert.Equal(m.Produced(k), InSum(m, k));
                Assert.Equal(m.Consumed(k), OutSum(m, k));
                Assert.Equal(m.Initial(k) + m.Produced(k) - m.Consumed(k), m.Stock(k));
            }
        }

        [Fact]
        public void Containers_SumToStock()
        {
            ResourceModel m = Make();
            m.Produce(ResourceKind.Food, 120, FlowCause.InHarvest);
            m.Produce(ResourceKind.Seed, 20, FlowCause.InHarvest);
            m.TakeUpTo(ResourceKind.Food, 33, FlowCause.OutEat);
            for (int k = 0; k < ResourceKind.ExtendedCount; k++)
            {
                long sum = 0;
                for (int c = 0; c < m.ContainerCount; c++) sum += m.ContainerStock(c, k);
                Assert.Equal(m.Stock(k), sum);
            }
            for (int c = 0; c < m.ContainerCount; c++) Assert.True(m.ContainerUsed(c) <= m.ContainerCapacity(c));
        }

        [Fact]
        public void Spoilage_UsesBaseRateTimesContainerFactor()
        {
            ResourceModel m = Make(null, Initial(ResourceKind.Food, 150));
            // A: 100 * 1000 * 500 / 1e7 = 5 ；B: 50 * 1000 * 1000 / 1e7 = 5
            Assert.Equal(10, m.ApplySpoilage());
            Assert.Equal(95, m.ContainerStock(0, ResourceKind.Food));
            Assert.Equal(45, m.ContainerStock(1, ResourceKind.Food));
            Assert.Equal(10, m.Flow(ResourceKind.Food, FlowCause.OutSpoil));
            Assert.Equal(140, m.Stock(ResourceKind.Food));
        }

        private static long[] Initial(int kind, long amount)
        {
            long[] v = new long[ResourceKind.ExtendedCount];
            v[kind] = amount;
            return v;
        }

        [Fact]
        public void Spoilage_CarriesTheRemainderInsteadOfLosingIt()
        {
            ResourceModel m = Make(p => p.SpoilBase10k[ResourceKind.Food] = 10, Initial(ResourceKind.Food, 30));
            // 30 在 A：30 * 10 * 500 = 150000 / 1e7 = 0 余 150000；
            long total = 0;
            int days = 0;
            while (total == 0 && days < 100) { total += m.ApplySpoilage(); days++; }
            Assert.Equal(1, total);
            Assert.True(days > 1);
            Assert.True(m.ContainerCarry(0, ResourceKind.Food) >= 0);
            Assert.True(m.ContainerCarry(0, ResourceKind.Food) < StorageParams.SpoilDenominator);
        }

        [Fact]
        public void Spoilage_NeverTakesMoreThanTheStock()
        {
            ResourceModel m = Make(p =>
            {
                p.SpoilBase10k[ResourceKind.Food] = StorageParams.MaxSpoilBase10k;
                p.SpoilFactorPermille[0] = StorageParams.MaxSpoilFactorPermille;
                p.SpoilFactorPermille[1] = StorageParams.MaxSpoilFactorPermille;
            }, Initial(ResourceKind.Food, 150));
            for (int i = 0; i < 40; i++) m.ApplySpoilage();
            Assert.True(m.Stock(ResourceKind.Food) >= 0);
            Assert.Equal(m.Initial(ResourceKind.Food) + m.Produced(ResourceKind.Food) - m.Consumed(ResourceKind.Food), m.Stock(ResourceKind.Food));
        }

        [Fact]
        public void Spoilage_SkipsKindsWithZeroBaseRate()
        {
            ResourceModel m = Make();
            m.Produce(ResourceKind.Timber, 40, FlowCause.InGather);
            Assert.Equal(0, m.ApplySpoilage());
            Assert.Equal(40, m.Stock(ResourceKind.Timber));
        }

        [Fact]
        public void Spoilage_IsNoOpInLegacyMode()
        {
            ResourceModel m = new ResourceModel(new long[ResourceKind.Count]);
            m.Produce(ResourceKind.Food, 10);
            Assert.Equal(0, m.ApplySpoilage());
            Assert.Equal(10, m.Stock(ResourceKind.Food));
        }

        [Fact]
        public void EndDay_MovesDayFlowsToLastDayAndClearsToday()
        {
            ResourceModel m = Make();
            m.Produce(ResourceKind.Food, 10, FlowCause.InHarvest);
            Assert.Equal(10, m.DayFlow(ResourceKind.Food, FlowCause.InHarvest));
            Assert.Equal(0, m.LastDayFlow(ResourceKind.Food, FlowCause.InHarvest));
            m.EndDay();
            Assert.Equal(0, m.DayFlow(ResourceKind.Food, FlowCause.InHarvest));
            Assert.Equal(10, m.LastDayFlow(ResourceKind.Food, FlowCause.InHarvest));
            Assert.Equal(10, m.Flow(ResourceKind.Food, FlowCause.InHarvest));
            m.EndDay();
            Assert.Equal(0, m.LastDayFlow(ResourceKind.Food, FlowCause.InHarvest));
        }

        [Fact]
        public void InvalidArguments_Throw()
        {
            ResourceModel m = Make();
            Assert.Throws<ArgumentOutOfRangeException>(() => m.Produce(-1, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => m.Produce(ResourceKind.ExtendedCount, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => m.Produce(ResourceKind.Food, -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => m.Produce(ResourceKind.Food, 1, FlowCause.OutEat));
            Assert.Throws<ArgumentOutOfRangeException>(() => m.TakeUpTo(ResourceKind.Food, 1, FlowCause.InHarvest));
            Assert.Throws<ArgumentOutOfRangeException>(() => m.TryTake(ResourceKind.Food, 1, FlowCause.Overflow));
            Assert.Throws<ArgumentOutOfRangeException>(() => m.Flow(ResourceKind.Food, FlowCause.Count));
            Assert.Throws<ArgumentOutOfRangeException>(() => m.ContainerStock(2, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => m.RecordShortage(ResourceKind.Food, -1));
        }

        [Fact]
        public void SerializeRoundTrip_RestoresEverything()
        {
            ResourceModel a = Make();
            a.Produce(ResourceKind.Food, 120, FlowCause.InHarvest);
            a.TakeUpTo(ResourceKind.Food, 33, FlowCause.OutEat);
            a.Produce(ResourceKind.Timber, 60, FlowCause.InGather);
            a.RecordShortage(ResourceKind.Fuel, 9);
            a.ApplySpoilage();
            a.EndDay();
            a.Produce(ResourceKind.Seed, 4, FlowCause.InHarvest);
            byte[] bytes = S5Fixture.Save(a);
            ResourceModel b = Make();
            S5Fixture.Load(b, bytes);
            Assert.Equal(a.Digest(), b.Digest());
            Assert.Equal(bytes, S5Fixture.Save(b));
            for (int k = 0; k < ResourceKind.ExtendedCount; k++)
            {
                Assert.Equal(a.Stock(k), b.Stock(k));
                for (int c = 0; c < FlowCause.Count; c++)
                {
                    Assert.Equal(a.Flow(k, c), b.Flow(k, c));
                    Assert.Equal(a.DayFlow(k, c), b.DayFlow(k, c));
                    Assert.Equal(a.LastDayFlow(k, c), b.LastDayFlow(k, c));
                }
            }
        }

        [Fact]
        public void Load_RejectsInconsistentContainerStock()
        {
            ResourceModel a = Make();
            a.Produce(ResourceKind.Food, 60, FlowCause.InHarvest);
            byte[] bytes = S5Fixture.Save(a);
            // 对每个字节翻转一位，凡是能读回的结果必须仍然满足全部不变量。
            int rejected = 0;
            for (int i = 0; i < bytes.Length; i++)
            {
                byte[] copy = (byte[])bytes.Clone();
                copy[i] ^= 0x40;
                ResourceModel b = Make();
                try
                {
                    S5Fixture.Load(b, copy);
                    for (int k = 0; k < ResourceKind.ExtendedCount; k++)
                    {
                        Assert.Equal(b.Initial(k) + b.Produced(k) - b.Consumed(k), b.Stock(k));
                        long sum = 0;
                        for (int c = 0; c < b.ContainerCount; c++) sum += b.ContainerStock(c, k);
                        Assert.Equal(b.Stock(k), sum);
                    }
                }
                catch (System.IO.InvalidDataException) { rejected++; }
            }
            Assert.True(rejected > 0);
        }

        [Fact]
        public void Load_FailureLeavesTheModelUntouched()
        {
            ResourceModel a = Make();
            a.Produce(ResourceKind.Food, 60, FlowCause.InHarvest);
            byte[] bytes = S5Fixture.Save(a);
            ResourceModel b = Make();
            b.Produce(ResourceKind.Seed, 3, FlowCause.InHarvest);
            ulong before = b.Digest();
            for (int i = 0; i < bytes.Length; i++)
            {
                byte[] copy = (byte[])bytes.Clone();
                copy[i] ^= 0x7F;
                ResourceModel probe = Make();
                probe.Produce(ResourceKind.Seed, 3, FlowCause.InHarvest);
                ulong d = probe.Digest();
                try { S5Fixture.Load(probe, copy); }
                catch (System.IO.InvalidDataException) { Assert.Equal(d, probe.Digest()); }
            }
            Assert.Equal(before, b.Digest());
        }

        [Fact]
        public void CopyFromAndEmptyTwin_BehaveAsClones()
        {
            ResourceModel a = Make();
            a.Produce(ResourceKind.Food, 70, FlowCause.InHarvest);
            a.ApplySpoilage();
            ResourceModel b = Make();
            b.CopyFrom(a);
            Assert.Equal(a.Digest(), b.Digest());
            ResourceModel t = a.EmptyTwin();
            Assert.Equal(0, t.Stock(ResourceKind.Food));
            Assert.Equal(a.ContainerCount, t.ContainerCount);
            Assert.Throws<ArgumentException>(() => a.CopyFrom(new ResourceModel(new long[ResourceKind.Count])));
        }

        [Fact]
        public void LegacyMode_StillBehavesLikeS4()
        {
            long[] initial = new long[ResourceKind.Count];
            initial[ResourceKind.Food] = 10;
            ResourceModel m = new ResourceModel(initial);
            Assert.Equal(ResourceKind.Count, m.KindCount);
            Assert.Equal(5, m.TakeUpTo(ResourceKind.Food, 5));
            Assert.False(m.TryTake(ResourceKind.Food, 50));
            Assert.Equal(5, m.Stock(ResourceKind.Food));
            Assert.Equal(ResourceModel.MaxStock, m.CapacityFor(ResourceKind.Food) );
            Assert.Throws<ArgumentOutOfRangeException>(() => m.Produce(ResourceKind.Stone, 1));
        }

        [Fact]
        public void StorageParams_ValidateRejectsBadLayouts()
        {
            Assert.Throws<ArgumentException>(() => Mutate(p => p.ContainerCount = 0));
            Assert.Throws<ArgumentException>(() => Mutate(p => p.ContainerCount = StorageParams.MaxContainers + 1));
            Assert.Throws<ArgumentException>(() => Mutate(p => p.AcceptMask[1] = 3));
            Assert.Throws<ArgumentException>(() => Mutate(p => p.AcceptMask[0] = 0));
            Assert.Throws<ArgumentException>(() => Mutate(p => p.Capacity[0] = -1));
            Assert.Throws<ArgumentException>(() => Mutate(p => p.SpoilFactorPermille[0] = StorageParams.MaxSpoilFactorPermille + 1));
            Assert.Throws<ArgumentException>(() => Mutate(p => p.SpoilBase10k[0] = StorageParams.MaxSpoilBase10k + 1));
            Assert.Throws<ArgumentException>(() => Mutate(p => p.ExtraStock[0] = -1));
            Layout().Validate();
        }

        private static void Mutate(Action<StorageParams> tweak)
        {
            StorageParams p = Layout();
            tweak(p);
            p.Validate();
        }

        [Fact]
        public void StorageParams_FingerprintTracksEveryField()
        {
            ulong baseline = Layout().Fingerprint();
            Assert.Equal(baseline, Layout().Fingerprint());
            Action<StorageParams>[] tweaks =
            {
                p => p.ContainerCount = 1,
                p => p.AcceptMask[0] = 1,
                p => p.Capacity[1] = 51,
                p => p.SpoilFactorPermille[0] = 501,
                p => p.SpoilBase10k[ResourceKind.Food] = 1001,
                p => p.ExtraStock[0] = 1,
            };
            foreach (Action<StorageParams> t in tweaks)
            {
                StorageParams p = Layout();
                t(p);
                Assert.NotEqual(baseline, p.Fingerprint());
            }
        }
    }
}
