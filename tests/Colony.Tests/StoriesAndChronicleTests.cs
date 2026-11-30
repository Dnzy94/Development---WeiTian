using System;
using System.IO;
using Colony.Core.Kernel;
using Colony.Core.Records;
using Xunit;

namespace Colony.Tests
{
    /// <summary>家户故事（来源保留、上限、存档）与编年史（时间线查询、因果链、派生而非存储）。</summary>
    public class StoriesAndChronicleTests
    {
        private const int Households = 3;
        private const int People = 20;
        private const int Cap = 3;
        private const int Events = 100;

        private static byte[] Save(HouseholdStories s)
        {
            using (MemoryStream ms = new MemoryStream())
            {
                using (BinaryWriter w = new BinaryWriter(ms, System.Text.Encoding.UTF8, true))
                {
                    s.Serialize(new BinarySerializer(w), Events);
                }
                return ms.ToArray();
            }
        }

        private static void Load(HouseholdStories s, byte[] bytes, int eventCount)
        {
            using (MemoryStream ms = new MemoryStream(bytes, false))
            using (BinaryReader r = new BinaryReader(ms))
            {
                s.Serialize(new BinarySerializer(r), eventCount);
            }
        }

        private static void Poke(byte[] bytes, int offset, int value)
        {
            bytes[offset] = (byte)value;
            bytes[offset + 1] = (byte)(value >> 8);
            bytes[offset + 2] = (byte)(value >> 16);
            bytes[offset + 3] = (byte)(value >> 24);
        }

        private static HouseholdStories Filled()
        {
            HouseholdStories s = new HouseholdStories(Households, People, Cap);
            s.Record(1, 10, MemorySource.Firsthand, 700, 4);
            s.Record(1, 10, MemorySource.Heard, 300, 5);
            s.Record(1, 30, MemorySource.Heard, 200, 6);
            s.Record(2, 20, MemorySource.Tradition, 100, 12);
            return s;
        }

        [Fact]
        public void Record_KeepsProvenance_ReferencesOnlyEventIds_AndAccumulatesMembers()
        {
            HouseholdStories s = Filled();
            Assert.Equal(2, s.Count(1));
            Assert.Equal(10, s.EventAt(1, 0));
            Assert.Equal(1, s.FirsthandAt(1, 0));
            Assert.Equal(1, s.HeardAt(1, 0));
            Assert.Equal(0, s.TraditionAt(1, 0));
            Assert.Equal(700, s.WeightAt(1, 0));
            Assert.Equal(4, s.FirstPersonAt(1, 0));
            Assert.Equal(30, s.EventAt(1, 1));
            Assert.Equal(0, s.FirsthandAt(1, 1));
            Assert.Equal(1, s.HeardAt(1, 1));
            Assert.Equal(6, s.FirstPersonAt(1, 1));
            Assert.Equal(1, s.Count(2));
            Assert.Equal(1, s.TraditionAt(2, 0));
            Assert.Equal(0, s.Count(3));
            Assert.Equal(3, s.TotalCount());
            Assert.Equal(1, s.Find(1, 30));
            Assert.Equal(-1, s.Find(1, 99));
        }

        [Fact]
        public void Record_KeepsEventsSorted_AndTheMaximumWeight()
        {
            HouseholdStories s = new HouseholdStories(Households, People, 5);
            s.Record(1, 40, MemorySource.Firsthand, 100, 1);
            s.Record(1, 10, MemorySource.Firsthand, 200, 2);
            s.Record(1, 25, MemorySource.Firsthand, 300, 3);
            s.Record(1, 25, MemorySource.Firsthand, 900, 4);
            s.Record(1, 25, MemorySource.Firsthand, 50, 5);
            Assert.Equal(3, s.Count(1));
            Assert.Equal(10, s.EventAt(1, 0));
            Assert.Equal(25, s.EventAt(1, 1));
            Assert.Equal(40, s.EventAt(1, 2));
            Assert.Equal(900, s.WeightAt(1, 1));
            Assert.Equal(3, s.FirsthandAt(1, 1));
            Assert.Equal(3, s.FirstPersonAt(1, 1));
        }

        [Fact]
        public void Cap_ReplacesTheLightestStory_RejectsLighterOnes_AndTiesFavourTheNewStory()
        {
            HouseholdStories s = new HouseholdStories(Households, People, Cap);
            s.Record(1, 5, MemorySource.Firsthand, 400, 1);
            s.Record(1, 6, MemorySource.Firsthand, 100, 1);
            s.Record(1, 7, MemorySource.Firsthand, 400, 1);
            Assert.False(s.Record(1, 8, MemorySource.Firsthand, 99, 2));
            Assert.Equal(-1, s.Find(1, 8));
            Assert.True(s.Record(1, 9, MemorySource.Heard, 100, 2));
            Assert.Equal(-1, s.Find(1, 6));
            Assert.Equal(Cap, s.Count(1));
            Assert.Equal(5, s.EventAt(1, 0));
            Assert.Equal(7, s.EventAt(1, 1));
            Assert.Equal(9, s.EventAt(1, 2));
            Assert.Equal(1, s.HeardAt(1, 2));
            Assert.Equal(0, s.FirsthandAt(1, 2));
        }

        [Fact]
        public void Record_RejectsInvalidArguments()
        {
            HouseholdStories s = new HouseholdStories(Households, People, Cap);
            Assert.Throws<ArgumentOutOfRangeException>(() => s.Record(0, 1, 1, 10, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => s.Record(Households + 1, 1, 1, 10, 1));
            Assert.Throws<ArgumentException>(() => s.Record(1, 0, 1, 10, 1));
            Assert.Throws<ArgumentException>(() => s.Record(1, 1, 0, 10, 1));
            Assert.Throws<ArgumentException>(() => s.Record(1, 1, 1, -1, 1));
            Assert.Throws<ArgumentException>(() => s.Record(1, 1, 1, 2001, 1));
            Assert.Throws<ArgumentException>(() => s.Record(1, 1, 1, 10, 0));
            Assert.Throws<ArgumentException>(() => s.Record(1, 1, 1, 10, People + 1));
            Assert.Equal(0, s.TotalCount());
        }

        [Fact]
        public void Persistence_RoundTripIsByteIdentical_AndContinuesIdentically()
        {
            HouseholdStories s = Filled();
            byte[] bytes = Save(s);
            HouseholdStories restored = new HouseholdStories(Households, People, Cap);
            Load(restored, bytes, Events);
            Assert.Equal(s.Digest(), restored.Digest());
            Assert.Equal(bytes, Save(restored));
            s.Record(3, 50, MemorySource.Firsthand, 250, 15);
            restored.Record(3, 50, MemorySource.Firsthand, 250, 15);
            Assert.Equal(s.Digest(), restored.Digest());
        }

        [Fact]
        public void CorruptedData_IsRejected_AndTheTargetStaysUntouched()
        {
            byte[] good = Save(Filled());
            // 头部：家户数 0，上限 4；家户 1：条数 8，第一条从 12 起（事件 12、权重 16、亲历 20、听说 24、传统 28、最先 32），第二条从 36 起
            int[][] cases = new int[][]
            {
                new int[] { 0, Households + 1 },
                new int[] { 4, Cap + 1 },
                new int[] { 8, Cap + 1 },
                new int[] { 8, -1 },
                new int[] { 12, 0 },
                new int[] { 12, Events + 1 },
                new int[] { 36, 10 },
                new int[] { 16, 2001 },
                new int[] { 16, -1 },
                new int[] { 20, -1 },
                new int[] { 20, People + 1 },
                new int[] { 32, 0 },
                new int[] { 32, People + 1 }
            };
            for (int i = 0; i < cases.Length; i++)
            {
                byte[] bad = (byte[])good.Clone();
                Poke(bad, cases[i][0], cases[i][1]);
                HouseholdStories target = Filled();
                target.Record(3, 60, MemorySource.Firsthand, 100, 3);
                ulong before = target.Digest();
                Assert.Throws<InvalidDataException>(() => Load(target, bad, Events));
                Assert.True(before == target.Digest(), "第 " + i + " 个损坏用例拒绝后家户故事被改动");
            }
        }

        // ---------------- 编年史 ----------------

        private static EventLog Timeline()
        {
            EventLog log = new EventLog(9UL, 50, 8);
            log.Append(360, EventType.Flood, 0, new int[0], 0, 400);                       // 1
            log.Append(361, EventType.IllnessOnset, 2, new int[] { 5 }, 1, 150);            // 2 父 1
            log.Append(361, EventType.IllnessOnset, 3, new int[] { 6 }, 1, 150);            // 3 父 1
            log.Append(366, EventType.Recovery, 2, new int[] { 5 }, 2, 150);                // 4 父 2
            log.Append(366, EventType.Grievance, 4, new int[] { 8, 9 }, 3, 600);            // 5 父 3
            log.Append(400, EventType.IllnessOnset, 2, new int[] { 5 }, 0, 120);            // 6
            log.Append(420, EventType.Grievance, 4, new int[] { 9, 8 }, 5, 300);           // 7 父 5
            return log;
        }

        [Fact]
        public void Chronicle_QueryReturnsTheTimelineInOrder_WithTypeFilter()
        {
            Chronicle c = new Chronicle(Timeline());
            int[] buffer = new int[20];
            Assert.Equal(7, c.Query(0, 10000, -1, buffer));
            for (int i = 0; i < 7; i++) Assert.Equal(i + 1, buffer[i]);
            Assert.Equal(2, c.Query(361, 361, -1, buffer));
            Assert.Equal(2, buffer[0]);
            Assert.Equal(3, buffer[1]);
            Assert.Equal(3, c.Query(0, 10000, EventType.IllnessOnset, buffer));
            Assert.Equal(2, buffer[0]);
            Assert.Equal(6, buffer[2]);
            Assert.Equal(0, c.Query(367, 399, -1, buffer));
            Assert.Equal(1, c.Query(366, 399, EventType.Recovery, buffer));
            Assert.Equal(4, buffer[0]);
            Assert.Equal(7, c.CountBetween(0, 10000, -1));
            Assert.Equal(2, c.CountBetween(0, 10000, EventType.Grievance));
            Assert.Equal(0, c.Query(500, 600, -1, buffer));
        }

        [Fact]
        public void Chronicle_QueryCountsEverythingEvenWhenTheBufferIsSmaller()
        {
            Chronicle c = new Chronicle(Timeline());
            int[] small = new int[2];
            Assert.Equal(7, c.Query(0, 10000, -1, small));
            Assert.Equal(1, small[0]);
            Assert.Equal(2, small[1]);
        }

        [Fact]
        public void Chronicle_FindsStartOfADay_AndLatestOfAType()
        {
            Chronicle c = new Chronicle(Timeline());
            Assert.Equal(1, c.FirstOnOrAfter(0));
            Assert.Equal(1, c.FirstOnOrAfter(360));
            Assert.Equal(4, c.FirstOnOrAfter(362));
            Assert.Equal(6, c.FirstOnOrAfter(367));
            Assert.Equal(0, c.FirstOnOrAfter(421));
            Assert.Equal(7, c.LatestOfType(EventType.Grievance));
            Assert.Equal(6, c.LatestOfType(EventType.IllnessOnset));
            Assert.Equal(1, c.LatestOfType(EventType.Flood));
        }

        [Fact]
        public void Chronicle_FollowsCausalChains_ChildrenRootAndDepth()
        {
            Chronicle c = new Chronicle(Timeline());
            int[] buffer = new int[10];
            Assert.Equal(2, c.Children(1, buffer));
            Assert.Equal(2, buffer[0]);
            Assert.Equal(3, buffer[1]);
            Assert.Equal(1, c.Children(5, buffer));
            Assert.Equal(7, buffer[0]);
            Assert.Equal(0, c.Children(7, buffer));
            Assert.Equal(1, c.Root(7));
            Assert.Equal(1, c.Root(4));
            Assert.Equal(6, c.Root(6));
            Assert.Equal(3, c.Depth(7));
            Assert.Equal(0, c.Depth(1));
            Assert.Equal(2, c.Depth(4));
        }

        [Fact]
        public void Chronicle_ListsTheEventsOfAPerson_AndThePublicTimeline()
        {
            Chronicle c = new Chronicle(Timeline());
            int[] buffer = new int[10];
            Assert.Equal(3, c.ForParticipant(5, buffer));
            Assert.Equal(2, buffer[0]);
            Assert.Equal(4, buffer[1]);
            Assert.Equal(6, buffer[2]);
            Assert.Equal(2, c.ForParticipant(9, buffer));
            Assert.Equal(5, buffer[0]);
            Assert.Equal(7, buffer[1]);
            Assert.Equal(0, c.ForParticipant(30, buffer));
            Assert.Equal(5, c.PublicCount());
            Assert.Equal(1, c.PublicAt(0));
            Assert.Equal(2, c.PublicAt(1));
            Assert.Equal(3, c.PublicAt(2));
            Assert.Equal(4, c.PublicAt(3));
            Assert.Equal(6, c.PublicAt(4));
            Assert.Throws<ArgumentOutOfRangeException>(() => c.PublicAt(5));
        }

        [Fact]
        public void Chronicle_IsDerived_ItReflectsLaterAppendsAndNeverStoresAnything()
        {
            EventLog log = Timeline();
            Chronicle c = new Chronicle(log);
            Assert.Equal(7, c.Count);
            ulong before = log.Digest();
            int[] buffer = new int[10];
            c.Query(0, 10000, -1, buffer);
            c.Children(1, buffer);
            c.PublicCount();
            Assert.Equal(before, log.Digest());
            log.Append(430, EventType.Flood, 0, new int[0], 0, 900);
            Assert.Equal(8, c.Count);
            Assert.Equal(8, c.LatestOfType(EventType.Flood));
            Assert.Equal(6, c.PublicCount());
        }

        [Fact]
        public void Chronicle_RejectsANullLog_AndNullBuffers()
        {
            Assert.Throws<ArgumentNullException>(() => new Chronicle(null));
            Chronicle c = new Chronicle(Timeline());
            Assert.Throws<ArgumentNullException>(() => c.Query(0, 10, -1, null));
            Assert.Throws<ArgumentNullException>(() => c.Children(1, null));
            Assert.Throws<ArgumentNullException>(() => c.ForParticipant(1, null));
        }
    }
}
