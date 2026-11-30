using System;
using System.IO;
using Colony.Core.Records;
using Xunit;

namespace Colony.Tests
{
    /// <summary>事件记录：确定性 ID 与键、父事件链接、不可变、存档往返、损坏数据的事务性拒绝。</summary>
    public class EventLogTests
    {
        private const int People = 100;
        private const int Households = 10;

        private static EventLog Sample(ulong seed)
        {
            EventLog log = new EventLog(seed, People, Households);
            log.Append(360, EventType.Flood, 0, new int[0], 0, 500);
            log.Append(360, EventType.IllnessOnset, 3, new int[] { 7 }, 1, 200);
            log.Append(365, EventType.Recovery, 3, new int[] { 7 }, 2, 200);
            log.Append(370, EventType.Grievance, 4, new int[] { 9, 12 }, 0, 800);
            return log;
        }

        [Fact]
        public void Append_AssignsSequentialIds_AndStoresEveryField()
        {
            EventLog log = Sample(5UL);
            Assert.Equal(4, log.Count);
            Assert.Equal(4, log.ParticipantPoolCount);
            for (int id = 1; id <= 4; id++) Assert.Equal(id, log.Get(id).Id);
            EventRecord grievance = log.Get(4);
            Assert.Equal(370, grievance.Day);
            Assert.Equal(EventType.Grievance, grievance.Type);
            Assert.Equal(4, grievance.Location);
            Assert.Equal(0, grievance.Parent);
            Assert.Equal(800, grievance.Severity);
            Assert.Equal(0, grievance.Channels);
            Assert.Equal(2, grievance.ParticipantCount);
            Assert.Equal(9, log.ParticipantAt(4, 0));
            Assert.Equal(12, log.ParticipantAt(4, 1));
            Assert.Equal(0, log.ParticipantCount(1));
            Assert.True(log.HasParticipant(2, 7));
            Assert.False(log.HasParticipant(2, 8));
        }

        [Fact]
        public void ParentLinkage_PointsAtEarlierEvents_AndRejectsUnknownParents()
        {
            EventLog log = Sample(5UL);
            Assert.Equal(1, log.ParentOf(2));
            Assert.Equal(2, log.ParentOf(3));
            Assert.Equal(0, log.ParentOf(1));
            Assert.Throws<ArgumentException>(() => log.Append(371, EventType.Grievance, 1, new int[] { 1, 2 }, 5, 10));
            Assert.Equal(4, log.Count);
            int child = log.Append(371, EventType.Grievance, 1, new int[] { 1, 2 }, 4, 10);
            Assert.Equal(5, child);
            Assert.Equal(4, log.ParentOf(child));
        }

        [Fact]
        public void Append_RejectsInvalidArguments_AndLeavesTheLogUnchanged()
        {
            EventLog log = Sample(5UL);
            ulong before = log.Digest();
            Assert.Throws<ArgumentException>(() => log.Append(400, 4, 0, new int[0], 0, 0));
            Assert.Throws<ArgumentException>(() => log.Append(400, -1, 0, new int[0], 0, 0));
            Assert.Throws<ArgumentException>(() => log.Append(400, 0, 0, new int[0], 0, 1001));
            Assert.Throws<ArgumentException>(() => log.Append(400, 0, 0, new int[0], 0, -1));
            Assert.Throws<ArgumentException>(() => log.Append(400, 0, Households + 1, new int[0], 0, 0));
            Assert.Throws<ArgumentException>(() => log.Append(400, 0, 0, new int[] { 0 }, 0, 0));
            Assert.Throws<ArgumentException>(() => log.Append(400, 0, 0, new int[] { People + 1 }, 0, 0));
            Assert.Throws<ArgumentException>(() => log.Append(400, 0, 0, new int[EventLog.MaxParticipantsPerEvent + 1], 0, 0));
            Assert.Throws<ArgumentException>(() => log.Append(369, 0, 0, new int[0], 0, 0));
            Assert.Throws<ArgumentNullException>(() => log.Append(400, 0, 0, null, 0, 0));
            Assert.Equal(before, log.Digest());
        }

        [Fact]
        public void KeysAndIds_AreDeterministic_PerSeedIdAndType()
        {
            EventLog a = Sample(5UL);
            EventLog b = Sample(5UL);
            EventLog c = Sample(6UL);
            Assert.Equal(a.Digest(), b.Digest());
            Assert.NotEqual(a.Digest(), c.Digest());
            for (int id = 1; id <= 4; id++)
            {
                Assert.Equal(EventLog.KeyFor(5UL, id, a.TypeOf(id)), a.KeyOf(id));
                Assert.Equal(a.KeyOf(id), b.KeyOf(id));
                Assert.NotEqual(a.KeyOf(id), c.KeyOf(id));
            }
            Assert.NotEqual(a.KeyOf(1), a.KeyOf(2));
            Assert.NotEqual(EventLog.KeyFor(5UL, 1, 0), EventLog.KeyFor(5UL, 1, 1));
        }

        [Fact]
        public void Records_AreImmutableHistory_LaterAppendsNeverChangeEarlierOnes()
        {
            EventLog log = Sample(5UL);
            EventRecord first = log.Get(2);
            int participantBefore = log.ParticipantAt(2, 0);
            for (int i = 0; i < 50; i++) log.Append(400 + i, EventType.Grievance, 1, new int[] { 1 + i % 5, 6 + i % 5 }, 0, i);
            EventRecord again = log.Get(2);
            Assert.Equal(first.Day, again.Day);
            Assert.Equal(first.Type, again.Type);
            Assert.Equal(first.Parent, again.Parent);
            Assert.Equal(first.Severity, again.Severity);
            Assert.Equal(first.Key, again.Key);
            Assert.Equal(first.ParticipantStart, again.ParticipantStart);
            Assert.Equal(participantBefore, log.ParticipantAt(2, 0));
        }

        [Fact]
        public void Persistence_RoundTripIsByteIdentical_AndAppendsContinueTheSameWay()
        {
            EventLog log = Sample(5UL);
            byte[] bytes = RecordsFixture.SerializeEventLog(log);
            EventLog restored = new EventLog(5UL, People, Households);
            RecordsFixture.DeserializeEventLog(restored, bytes);
            Assert.Equal(log.Digest(), restored.Digest());
            Assert.Equal(bytes, RecordsFixture.SerializeEventLog(restored));
            Assert.Equal(log.Append(380, EventType.Flood, 0, new int[0], 0, 1), restored.Append(380, EventType.Flood, 0, new int[0], 0, 1));
            Assert.Equal(log.Digest(), restored.Digest());
        }

        [Fact]
        public void Persistence_RejectsALogFromAnotherSeed()
        {
            EventLog log = Sample(5UL);
            byte[] bytes = RecordsFixture.SerializeEventLog(log);
            EventLog other = new EventLog(6UL, People, Households);
            Assert.Throws<InvalidDataException>(() => RecordsFixture.DeserializeEventLog(other, bytes));
            Assert.Equal(0, other.Count);
        }

        private static void Poke(byte[] bytes, int offset, int value)
        {
            bytes[offset] = (byte)value;
            bytes[offset + 1] = (byte)(value >> 8);
            bytes[offset + 2] = (byte)(value >> 16);
            bytes[offset + 3] = (byte)(value >> 24);
        }

        [Fact]
        public void CorruptedData_IsRejected_AndTheTargetLogStaysUntouched()
        {
            byte[] good = RecordsFixture.SerializeEventLog(Sample(5UL));
            const int Header = 12;
            const int Stride = 40;
            int pool = Header + 4 * Stride;
            // 每个损坏：偏移与新值（事件 i 的字段偏移：日 0，类型 4，地点 8，池起点 12，人数 16，父 20，严重度 24，通道 28，键 32）
            int[][] cases = new int[][]
            {
                new int[] { 0, EventLog.MaxEvents + 1 },
                new int[] { 0, -1 },
                new int[] { 4, 99999999 },
                new int[] { Header + 4, 9 },
                new int[] { Header + 40 + 0, 100 },
                new int[] { Header + 40 + 8, Households + 1 },
                new int[] { Header + 40 + 12, 1 },
                new int[] { Header + 40 + 16, 99 },
                new int[] { Header + 40 + 20, 2 },
                new int[] { Header + 40 + 20, 7 },
                new int[] { Header + 40 + 24, 1001 },
                new int[] { Header + 40 + 28, 1 },
                new int[] { Header + 40 + 32, 12345 },
                new int[] { pool, 0 },
                new int[] { pool + 4, People + 1 },
                new int[] { 4, 3 }
            };
            for (int i = 0; i < cases.Length; i++)
            {
                byte[] bad = (byte[])good.Clone();
                Poke(bad, cases[i][0], cases[i][1]);
                EventLog target = Sample(5UL);
                ulong before = target.Digest();
                Assert.Throws<InvalidDataException>(() => RecordsFixture.DeserializeEventLog(target, bad));
                Assert.True(before == target.Digest(), "第 " + i + " 个损坏用例拒绝后日志被改动");
            }
        }

        [Fact]
        public void CapacityIsBounded_AndOverflowIsCountedNotSilentlyLost()
        {
            EventLog log = new EventLog(1UL, People, Households);
            for (int i = 0; i < EventLog.MaxEvents; i++) Assert.True(log.Append(360, EventType.Flood, 0, new int[0], 0, 0) == i + 1);
            Assert.Equal(EventLog.MaxEvents, log.Count);
            Assert.Equal(0, log.Dropped);
            Assert.Equal(0, log.Append(360, EventType.Flood, 0, new int[0], 0, 0));
            Assert.Equal(0, log.Append(361, EventType.Flood, 0, new int[0], 0, 0));
            Assert.Equal(EventLog.MaxEvents, log.Count);
            Assert.Equal(2, log.Dropped);
            EventLog twin = new EventLog(1UL, People, Households);
            Assert.NotEqual(twin.Digest(), log.Digest());
        }
    }
}
