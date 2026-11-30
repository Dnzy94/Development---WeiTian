using System;
using System.IO;
using Colony.Core.Agriculture;
using Xunit;

namespace Colony.Tests
{
    public class ResourceModelTests
    {
        private static ResourceModel Make()
        {
            return new ResourceModel(AgriFixture.Agri().InitialStock);
        }

        [Fact]
        public void Constructor_RejectsWrongLengthNegativeAndOversizedStocks()
        {
            Assert.Throws<ArgumentException>(() => new ResourceModel(null));
            Assert.Throws<ArgumentException>(() => new ResourceModel(new long[ResourceKind.Count - 1]));
            long[] neg = new long[ResourceKind.Count];
            neg[3] = -1;
            Assert.Throws<ArgumentException>(() => new ResourceModel(neg));
            long[] big = new long[ResourceKind.Count];
            big[0] = ResourceModel.MaxStock + 1;
            Assert.Throws<ArgumentException>(() => new ResourceModel(big));
        }

        [Fact]
        public void ProduceAndTake_KeepTheLedgerBalanced()
        {
            ResourceModel m = Make();
            long food = m.Stock(ResourceKind.Food);
            Assert.Equal(500, m.Produce(ResourceKind.Food, 500));
            Assert.Equal(300, m.TakeUpTo(ResourceKind.Food, 300));
            Assert.True(m.TryTake(ResourceKind.Food, 100));
            Assert.Equal(food + 100, m.Stock(ResourceKind.Food));
            Assert.Equal(500, m.Produced(ResourceKind.Food));
            Assert.Equal(400, m.Consumed(ResourceKind.Food));
            for (int k = 0; k < ResourceKind.Count; k++)
                Assert.Equal(m.Initial(k) + m.Produced(k) - m.Consumed(k), m.Stock(k));
        }

        [Fact]
        public void TakeUpTo_ReturnsWhatIsThere_AndTryTakeIsAllOrNothing()
        {
            ResourceModel m = Make();
            long fuel = m.Stock(ResourceKind.Fuel);
            Assert.Equal(fuel, m.TakeUpTo(ResourceKind.Fuel, fuel + 999));
            Assert.Equal(0, m.Stock(ResourceKind.Fuel));
            Assert.False(m.TryTake(ResourceKind.Fuel, 1));
            Assert.Equal(0, m.Stock(ResourceKind.Fuel));
            Assert.Equal(fuel, m.Consumed(ResourceKind.Fuel));
            Assert.Equal(0, m.TakeUpTo(ResourceKind.Fuel, 10));
        }

        [Fact]
        public void Produce_IsCappedAtMaxStock_AndOnlyTheStoredPartIsBooked()
        {
            long[] init = new long[ResourceKind.Count];
            init[ResourceKind.Timber] = ResourceModel.MaxStock - 10;
            ResourceModel m = new ResourceModel(init);
            Assert.Equal(10, m.Produce(ResourceKind.Timber, 1000));
            Assert.Equal(ResourceModel.MaxStock, m.Stock(ResourceKind.Timber));
            Assert.Equal(10, m.Produced(ResourceKind.Timber));
            Assert.Equal(0, m.Produce(ResourceKind.Timber, 5));
        }

        [Fact]
        public void InvalidKindOrNegativeAmount_Throws()
        {
            ResourceModel m = Make();
            Assert.Throws<ArgumentOutOfRangeException>(() => m.Stock(-1));
            Assert.Throws<ArgumentOutOfRangeException>(() => m.Produced(ResourceKind.Count));
            Assert.Throws<ArgumentOutOfRangeException>(() => m.Produce(0, -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => m.TakeUpTo(0, -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => m.TryTake(0, -1));
        }

        [Fact]
        public void EmptyTwin_AndCopyFrom()
        {
            ResourceModel m = Make();
            m.Produce(ResourceKind.Lumber, 77);
            m.TakeUpTo(ResourceKind.Food, 123);
            ResourceModel twin = m.EmptyTwin();
            for (int k = 0; k < ResourceKind.Count; k++)
            {
                Assert.Equal(m.Initial(k), twin.Stock(k));
                Assert.Equal(0, twin.Produced(k));
                Assert.Equal(0, twin.Consumed(k));
            }
            twin.CopyFrom(m);
            Assert.Equal(m.Digest(), twin.Digest());
        }

        [Fact]
        public void SaveLoad_RoundTrips_AndTheDigestTracksEveryChange()
        {
            ResourceModel m = Make();
            ulong d0 = m.Digest();
            m.Produce(ResourceKind.Tools, 5);
            Assert.NotEqual(d0, m.Digest());
            m.TakeUpTo(ResourceKind.Seed, 11);
            byte[] bytes = AgriRig.Save(m);
            ResourceModel restored = m.EmptyTwin();
            AgriRig.Load(restored, bytes);
            Assert.Equal(m.Digest(), restored.Digest());
            Assert.Equal(bytes, AgriRig.Save(restored));
        }

        [Fact]
        public void CorruptedLedger_IsRejected_AndTheModelIsUntouched()
        {
            ResourceModel m = Make();
            m.Produce(ResourceKind.Food, 1000);
            byte[] good = AgriRig.Save(m);
            ulong before = m.Digest();
            int stride = 24;
            int[] offsets = new int[] { 0, 8, 16, 3 * stride, 3 * stride + 8, 8 * stride + 16 };
            for (int i = 0; i < offsets.Length; i++)
            {
                byte[] bad = (byte[])good.Clone();
                long current = BitConverter.ToInt64(bad, offsets[i]);
                AgriRig.Poke(bad, offsets[i], current + 1, 8);
                Assert.Throws<InvalidDataException>(() => AgriRig.Load(m, bad));
                Assert.Equal(before, m.Digest());
            }
            byte[] negative = (byte[])good.Clone();
            AgriRig.Poke(negative, 0, -1L, 8);
            Assert.Throws<InvalidDataException>(() => AgriRig.Load(m, negative));
            Assert.Equal(before, m.Digest());
            byte[] truncated = new byte[good.Length - 5];
            Array.Copy(good, truncated, truncated.Length);
            Assert.ThrowsAny<Exception>(() => AgriRig.Load(m, truncated));
            Assert.Equal(before, m.Digest());
        }
    }
}
