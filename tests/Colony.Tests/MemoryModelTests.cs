using System;
using System.IO;
using Colony.Core.Kernel;
using Colony.Core.Records;
using Xunit;

namespace Colony.Tests
{
    /// <summary>个人记忆：来源与可信度、有序插入、上限与确定性替换、存档往返、损坏数据的事务性拒绝。</summary>
    public class MemoryModelTests
    {
        private const int People = 3;
        private const int Cap = 4;
        private const int Events = 50;
        private const int Households = 5;

        private static byte[] Save(MemoryModel m)
        {
            using (MemoryStream ms = new MemoryStream())
            {
                using (BinaryWriter w = new BinaryWriter(ms, System.Text.Encoding.UTF8, true))
                {
                    m.Serialize(new BinarySerializer(w), Events, Households);
                }
                return ms.ToArray();
            }
        }

        private static void Load(MemoryModel m, byte[] bytes, int eventCount)
        {
            using (MemoryStream ms = new MemoryStream(bytes, false))
            using (BinaryReader r = new BinaryReader(ms))
            {
                m.Serialize(new BinarySerializer(r), eventCount, Households);
            }
        }

        private static MemoryModel Filled()
        {
            MemoryModel m = new MemoryModel(People, Cap);
            m.Insert(1, 10, MemorySource.Firsthand, 900, 500, 100, 2);
            m.Insert(1, 20, MemorySource.Heard, 600, 300, 0, 3);
            m.Insert(2, 5, MemorySource.Tradition, 300, 100, 0, 0);
            return m;
        }

        [Fact]
        public void Insert_StoresAllFields_AndKeepsMemoriesOrderedByEvent()
        {
            MemoryModel m = new MemoryModel(People, 8);
            Assert.Equal(MemoryModel.Inserted, m.Insert(1, 30, MemorySource.Firsthand, 950, 700, 400, 4));
            Assert.Equal(MemoryModel.Inserted, m.Insert(1, 10, MemorySource.Heard, 500, 200, 0, 1));
            Assert.Equal(MemoryModel.Inserted, m.Insert(1, 20, MemorySource.Tradition, 250, 100, 0, 0));
            Assert.Equal(3, m.Count(1));
            Assert.Equal(10, m.EventAt(1, 0));
            Assert.Equal(20, m.EventAt(1, 1));
            Assert.Equal(30, m.EventAt(1, 2));
            Assert.Equal(MemorySource.Heard, m.SourceAt(1, 0));
            Assert.Equal(MemorySource.Tradition, m.SourceAt(1, 1));
            Assert.Equal(MemorySource.Firsthand, m.SourceAt(1, 2));
            Assert.Equal(950, m.ConfidenceAt(1, 2));
            Assert.Equal(700, m.EmotionAt(1, 2));
            Assert.Equal(400, m.LossAt(1, 2));
            Assert.Equal(4, m.LocationAt(1, 2));
            Assert.Equal(1, m.Find(1, 20));
            Assert.Equal(-1, m.Find(1, 21));
            Assert.Equal(0, m.Count(2));
            Assert.Equal(3, m.TotalCount());
        }

        [Fact]
        public void Insert_RejectsInvalidArguments()
        {
            MemoryModel m = new MemoryModel(People, Cap);
            Assert.Throws<ArgumentOutOfRangeException>(() => m.Insert(0, 1, 1, 0, 0, 0, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => m.Insert(People + 1, 1, 1, 0, 0, 0, 0));
            Assert.Throws<ArgumentException>(() => m.Insert(1, 0, 1, 0, 0, 0, 0));
            Assert.Throws<ArgumentException>(() => m.Insert(1, 1, 0, 0, 0, 0, 0));
            Assert.Throws<ArgumentException>(() => m.Insert(1, 1, 4, 0, 0, 0, 0));
            Assert.Throws<ArgumentException>(() => m.Insert(1, 1, 1, 1001, 0, 0, 0));
            Assert.Throws<ArgumentException>(() => m.Insert(1, 1, 1, 0, -1, 0, 0));
            Assert.Throws<ArgumentException>(() => m.Insert(1, 1, 1, 0, 0, 1001, 0));
            Assert.Throws<ArgumentException>(() => m.Insert(1, 1, 1, 0, 0, 0, -1));
            Assert.Equal(0, m.TotalCount());
        }

        [Fact]
        public void SameEvent_MoreDirectSourceUpgrades_LessDirectOrLowerConfidenceDoesNot()
        {
            MemoryModel m = new MemoryModel(People, Cap);
            Assert.Equal(MemoryModel.Inserted, m.Insert(1, 7, MemorySource.Heard, 500, 300, 0, 1));
            Assert.Equal(MemoryModel.Unchanged, m.Insert(1, 7, MemorySource.Heard, 400, 999, 999, 1));
            Assert.Equal(500, m.ConfidenceAt(1, 0));
            Assert.Equal(MemoryModel.Upgraded, m.Insert(1, 7, MemorySource.Heard, 700, 350, 0, 1));
            Assert.Equal(700, m.ConfidenceAt(1, 0));
            Assert.Equal(350, m.EmotionAt(1, 0));
            Assert.Equal(MemoryModel.Upgraded, m.Insert(1, 7, MemorySource.Firsthand, 100, 800, 200, 1));
            Assert.Equal(MemorySource.Firsthand, m.SourceAt(1, 0));
            Assert.Equal(MemoryModel.Unchanged, m.Insert(1, 7, MemorySource.Tradition, 1000, 1000, 1000, 1));
            Assert.Equal(MemorySource.Firsthand, m.SourceAt(1, 0));
            Assert.Equal(1, m.Count(1));
        }

        [Fact]
        public void Cap_IsNeverExceeded_AndTheLeastSalientMemoryIsReplaced()
        {
            MemoryModel m = new MemoryModel(People, Cap);
            m.Insert(1, 1, MemorySource.Firsthand, 900, 300, 100, 0);
            m.Insert(1, 2, MemorySource.Firsthand, 900, 100, 50, 0);
            m.Insert(1, 3, MemorySource.Firsthand, 900, 500, 0, 0);
            m.Insert(1, 4, MemorySource.Firsthand, 900, 200, 200, 0);
            Assert.Equal(Cap, m.Count(1));
            Assert.Equal(MemoryModel.Replaced, m.Insert(1, 5, MemorySource.Heard, 500, 400, 0, 0));
            Assert.Equal(Cap, m.Count(1));
            Assert.Equal(-1, m.Find(1, 2));
            Assert.Equal(1, m.EventAt(1, 0));
            Assert.Equal(3, m.EventAt(1, 1));
            Assert.Equal(4, m.EventAt(1, 2));
            Assert.Equal(5, m.EventAt(1, 3));
        }

        [Fact]
        public void Cap_RejectsAMemoryLessSalientThanEveryStoredOne_AndTiesFavourTheNewOne()
        {
            MemoryModel m = new MemoryModel(People, Cap);
            for (int e = 1; e <= Cap; e++) m.Insert(1, e, MemorySource.Firsthand, 900, 300, 0, 0);
            Assert.Equal(MemoryModel.Rejected, m.Insert(1, 9, MemorySource.Firsthand, 900, 299, 0, 0));
            Assert.Equal(Cap, m.Count(1));
            Assert.Equal(-1, m.Find(1, 9));
            Assert.Equal(MemoryModel.Replaced, m.Insert(1, 10, MemorySource.Firsthand, 900, 300, 0, 0));
            Assert.Equal(-1, m.Find(1, 1));
            Assert.Equal(2, m.EventAt(1, 0));
            Assert.Equal(10, m.EventAt(1, Cap - 1));
        }

        [Fact]
        public void Cap_TiesAmongStoredMemoriesReplaceTheOldestEvent()
        {
            MemoryModel m = new MemoryModel(People, Cap);
            m.Insert(1, 8, MemorySource.Firsthand, 900, 100, 0, 0);
            m.Insert(1, 4, MemorySource.Firsthand, 900, 100, 0, 0);
            m.Insert(1, 6, MemorySource.Firsthand, 900, 500, 0, 0);
            m.Insert(1, 2, MemorySource.Firsthand, 900, 100, 0, 0);
            Assert.Equal(MemoryModel.Replaced, m.Insert(1, 12, MemorySource.Firsthand, 900, 100, 0, 0));
            Assert.Equal(-1, m.Find(1, 2));
            Assert.True(m.Find(1, 4) >= 0 && m.Find(1, 6) >= 0 && m.Find(1, 8) >= 0 && m.Find(1, 12) >= 0);
        }

        [Fact]
        public void ManyInsertions_AreDeterministic_BoundedAndAlwaysSortedWithoutDuplicates()
        {
            MemoryModel a = new MemoryModel(People, Cap);
            MemoryModel b = new MemoryModel(People, Cap);
            for (int i = 0; i < 500; i++)
            {
                int person = 1 + Rng.Roll(3UL, RngDomain.Memory, 1, i, People);
                int ev = 1 + Rng.Roll(3UL, RngDomain.Memory, 2, i, Events);
                int source = 1 + Rng.Roll(3UL, RngDomain.Memory, 3, i, 3);
                int conf = Rng.Roll(3UL, RngDomain.Memory, 4, i, 1001);
                int emotion = Rng.Roll(3UL, RngDomain.Memory, 5, i, 1001);
                int loss = Rng.Roll(3UL, RngDomain.Memory, 6, i, 1001);
                int ra = a.Insert(person, ev, source, conf, emotion, loss, 0);
                int rb = b.Insert(person, ev, source, conf, emotion, loss, 0);
                Assert.Equal(ra, rb);
            }
            Assert.Equal(a.Digest(), b.Digest());
            for (int person = 1; person <= People; person++)
            {
                Assert.True(a.Count(person) <= Cap);
                for (int k = 1; k < a.Count(person); k++) Assert.True(a.EventAt(person, k - 1) < a.EventAt(person, k));
            }
        }

        [Fact]
        public void Persistence_RoundTripIsByteIdentical_AndContinuesIdentically()
        {
            MemoryModel m = Filled();
            byte[] bytes = Save(m);
            MemoryModel restored = new MemoryModel(People, Cap);
            Load(restored, bytes, Events);
            Assert.Equal(m.Digest(), restored.Digest());
            Assert.Equal(bytes, Save(restored));
            Assert.Equal(m.Insert(1, 15, MemorySource.Heard, 450, 250, 0, 1), restored.Insert(1, 15, MemorySource.Heard, 450, 250, 0, 1));
            Assert.Equal(m.Digest(), restored.Digest());
        }

        private static void Poke(byte[] bytes, int offset, int value)
        {
            bytes[offset] = (byte)value;
            bytes[offset + 1] = (byte)(value >> 8);
            bytes[offset + 2] = (byte)(value >> 16);
            bytes[offset + 3] = (byte)(value >> 24);
        }

        [Fact]
        public void CorruptedData_IsRejected_AndTheTargetModelStaysUntouched()
        {
            byte[] good = Save(Filled());
            // 头部：人数 0，上限 4；人 1：条数 8，第一条从 12 起（事件 12、来源 16、可信 20、情绪 24、损失 28、地点 32），第二条从 36 起
            int[][] cases = new int[][]
            {
                new int[] { 0, People + 1 },
                new int[] { 4, Cap + 1 },
                new int[] { 8, Cap + 1 },
                new int[] { 8, -1 },
                new int[] { 12, 0 },
                new int[] { 12, Events + 1 },
                new int[] { 36, 10 },
                new int[] { 36, 3 },
                new int[] { 16, 0 },
                new int[] { 16, 4 },
                new int[] { 20, 1001 },
                new int[] { 24, -1 },
                new int[] { 28, 1001 },
                new int[] { 32, Households + 1 },
                new int[] { 32, -1 }
            };
            for (int i = 0; i < cases.Length; i++)
            {
                byte[] bad = (byte[])good.Clone();
                Poke(bad, cases[i][0], cases[i][1]);
                MemoryModel target = Filled();
                target.Insert(3, 40, MemorySource.Firsthand, 800, 600, 0, 0);
                ulong before = target.Digest();
                Assert.Throws<InvalidDataException>(() => Load(target, bad, Events));
                Assert.True(before == target.Digest(), "第 " + i + " 个损坏用例拒绝后记忆被改动");
            }
        }

        [Fact]
        public void LoadingMemoriesThatReferenceMissingEvents_IsRejected()
        {
            byte[] good = Save(Filled());
            MemoryModel target = new MemoryModel(People, Cap);
            Assert.Throws<InvalidDataException>(() => Load(target, good, 19));
            Assert.Equal(0, target.TotalCount());
            Load(target, good, 20);
            Assert.Equal(3, target.TotalCount());
        }
    }
}
