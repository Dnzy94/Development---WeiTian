using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using Colony.Core.Health;
using Colony.Core.Kernel;
using Colony.Core.Needs;
using Colony.Core.Population;
using Colony.Core.Records;
using Colony.Core.World;
using Colony.IO;
using Xunit;

namespace Colony.Tests
{
    /// <summary>关系 / 记忆 / 事件 / 编年史系统接进完整链路：顺序、真实环境因果、TicksPerDay 无关、命令、视图、存档、回放、与既有系统的隔离。</summary>
    public class RecordsSystemTests
    {
        private static void AssertSame(Simulation expected, Simulation actual, string tag)
        {
            string diff = NeedsFixture.Diff(RecordsFixture.Flatten(expected), RecordsFixture.Flatten(actual));
            Assert.True(diff == null, tag + " 记录状态不同：" + diff);
            Assert.Equal(RecordsFixture.Oracle(expected).Digest(), RecordsFixture.Oracle(actual).Digest());
            Assert.Equal(HealthFixture.Oracle(expected).Digest(), HealthFixture.Oracle(actual).Digest());
            Assert.Equal(NeedsFixture.Oracle(expected).Digest(), NeedsFixture.Oracle(actual).Digest());
            Assert.Equal(PopulationFixture.Oracle(expected).Digest(), PopulationFixture.Oracle(actual).Digest());
        }

        /// <summary>只用 Oracle 视图核对记录系统的内部一致性与上限。</summary>
        private static void AssertConsistent(Simulation sim, RecordsParams p)
        {
            RecordsOracleView r = RecordsFixture.Oracle(sim);
            HealthOracleView health = HealthFixture.Oracle(sim);
            PopulationOracleView pop = PopulationFixture.Oracle(sim);
            int previousDay = 0;
            for (int id = 1; id <= r.EventCount; id++)
            {
                EventRecord e = r.Event(id);
                Assert.Equal(id, e.Id);
                Assert.True(e.Day >= previousDay, "事件时间递减: " + id);
                previousDay = e.Day;
                Assert.True(e.Parent >= 0 && e.Parent < id, "父事件必须早于自身: " + id);
                Assert.True(e.Severity >= 0 && e.Severity <= 1000);
                Assert.Equal(0, e.Channels);
                Assert.Equal(EventLog.KeyFor(sim.Seed, id, e.Type), e.Key);
                Assert.True(e.Location >= 0 && e.Location <= pop.HouseholdCount);
                for (int k = 0; k < e.ParticipantCount; k++)
                {
                    int person = r.EventParticipant(id, k);
                    Assert.True(person >= 1 && person <= pop.PersonCount);
                }
            }
            for (int person = 1; person <= pop.PersonCount; person++)
            {
                int count = r.MemoryCount(person);
                Assert.True(count <= p.MemoryCap, "个人记忆超过上限");
                for (int k = 0; k < count; k++)
                {
                    int ev = r.MemoryEvent(person, k);
                    Assert.True(ev >= 1 && ev <= r.EventCount);
                    if (k > 0) Assert.True(r.MemoryEvent(person, k - 1) < ev);
                    Assert.True(r.MemorySourceAt(person, k) >= MemorySource.Firsthand && r.MemorySourceAt(person, k) <= MemorySource.Tradition);
                    Assert.True(r.MemoryConfidence(person, k) >= 0 && r.MemoryConfidence(person, k) <= 1000);
                }
                for (int d = 0; d < RecordsModel.DiseaseCount; d++)
                {
                    Assert.Equal(health.Severity(person, d) > 0, r.OpenOnset(person, d) != 0);
                }
            }
            for (int h = 1; h <= pop.HouseholdCount; h++)
            {
                int count = r.StoryCount(h);
                Assert.True(count <= p.StoryCap, "家户故事超过上限");
                for (int k = 0; k < count; k++)
                {
                    int ev = r.StoryEvent(h, k);
                    Assert.True(ev >= 1 && ev <= r.EventCount);
                    if (k > 0) Assert.True(r.StoryEvent(h, k - 1) < ev);
                    Assert.True(r.StoryFirsthand(h, k) + r.StoryHeard(h, k) + r.StoryTradition(h, k) >= 1);
                }
            }
        }

        private static byte[] Payload(Simulation sim)
        {
            using (MemoryStream compressed = new MemoryStream(SaveBytes.Save(sim), false))
            using (GZipStream gzip = new GZipStream(compressed, CompressionMode.Decompress))
            using (MemoryStream plain = new MemoryStream())
            {
                gzip.CopyTo(plain);
                return plain.ToArray();
            }
        }

        private static byte[] Recompress(byte[] payload)
        {
            using (MemoryStream output = new MemoryStream())
            {
                using (GZipStream gzip = new GZipStream(output, CompressionLevel.Optimal, true))
                {
                    gzip.Write(payload, 0, payload.Length);
                }
                return output.ToArray();
            }
        }

        private static int IndexOf(byte[] data, byte[] pattern)
        {
            for (int i = 0; i + pattern.Length <= data.Length; i++)
            {
                bool match = true;
                for (int k = 0; k < pattern.Length && match; k++) match = data[i + k] == pattern[k];
                if (match) return i;
            }
            return -1;
        }

        private static byte[] Eight(ulong value)
        {
            byte[] b = new byte[8];
            for (int i = 0; i < 8; i++) b[i] = (byte)(value >> (8 * i));
            return b;
        }

        [Fact]
        public void Signature_NamesTheSevenSystemsInOrder()
        {
            Assert.Equal("climate|water|land|population|needs|health|records", RecordsFixture.BuildHarsh(1UL, 4).SystemSignature());
        }

        [Fact]
        public void Attach_RejectsRecordsPlacedBeforeItsInputs()
        {
            ParamFiles files = FixtureData.Params();
            TerrainData terrain = TerrainGen.Generate(1UL, files.ToWorldParams());
            ClimateSystem climate = new ClimateSystem(files.ToClimateParams());
            WaterSystem water = new WaterSystem(files.ToWaterParams(), terrain, climate);
            PopulationSystem pop = new PopulationSystem(PopulationFixture.Params());
            NeedsSystem needs = new NeedsSystem(NeedsFixture.Params(), climate, pop);
            HealthSystem health = new HealthSystem(HealthFixture.Params(), climate, water, pop, needs);
            RecordsSystem records = new RecordsSystem(RecordsFixture.Params(), climate, water, pop, needs, health);
            List<ISystem> systems = new List<ISystem>();
            systems.Add(climate);
            systems.Add(water);
            systems.Add(pop);
            systems.Add(needs);
            systems.Add(records);
            systems.Add(health);
            Assert.Throws<InvalidOperationException>(() => new Simulation(new SimConfig(), 1UL, systems, new CommandRegistry()));
        }

        [Fact]
        public void BeforeTheFirstDay_NothingIsRecorded_AndTheFirstTickProcessesDayOne()
        {
            Simulation sim = RecordsFixture.BuildHarsh(13UL, 4);
            RecordsOracleView r = RecordsFixture.Oracle(sim);
            Assert.Equal(0, r.ProcessedDays);
            Assert.Equal(0, r.EventCount);
            Assert.True(r.RelationshipCount > 0);
            sim.Step();
            Assert.Equal(1, r.ProcessedDays);
            sim.Step(3);
            Assert.Equal(1, r.ProcessedDays);
            sim.Step();
            Assert.Equal(2, r.ProcessedDays);
        }

        [Fact]
        public void EarlierSystems_AreCompletelyUnaffectedByTheRecordsSystem()
        {
            int[] ticks = new int[] { 1, 4, 500, 4000 };
            for (int i = 0; i < ticks.Length; i++)
            {
                Simulation without = HealthFixture.Build(13UL, 4, HealthFixture.Harsh());
                Simulation with = RecordsFixture.BuildHarsh(13UL, 4);
                without.Step(ticks[i]);
                with.Step(ticks[i]);
                string diff = NeedsFixture.Diff(HealthFixture.Flatten(without), HealthFixture.Flatten(with));
                Assert.True(diff == null, "tick " + ticks[i] + " 健康、人口状态不同：" + diff);
                Assert.Equal(HealthFixture.Oracle(without).Digest(), HealthFixture.Oracle(with).Digest());
                Assert.Equal(NeedsFixture.Oracle(without).Digest(), NeedsFixture.Oracle(with).Digest());
                Assert.Equal(PopulationFixture.Oracle(without).Digest(), PopulationFixture.Oracle(with).Digest());
                Assert.Equal(without.Oracle.Get<LandOracleView>().Digest(), with.Oracle.Get<LandOracleView>().Digest());
                Assert.Equal(without.Oracle.Get<WaterOracleView>().WetCells, with.Oracle.Get<WaterOracleView>().WetCells);
            }
        }

        /// <summary>
        /// 真实的水驱动洪水事件：把阈值设成 1 个积水格，逐日用水的 Oracle 视图独立判断「何时开始一场新洪水」，
        /// 核对编年史里的洪水事件正好出现在这些日子。seed 13 在游戏日 6510 到 6527 有春汛（见健康系统测试）。
        /// </summary>
        [Fact]
        public void RealWater_DrivesFloodEventsExactlyWhereAFloodBegins()
        {
            RecordsParams p = RecordsFixture.Params();
            p.FloodSeverityCells = 1;
            Simulation sim = RecordsFixture.Build(13UL, 1, HealthFixture.Params(), p);
            WaterOracleView water = sim.Oracle.Get<WaterOracleView>();
            List<int> expectedDays = new List<int>();
            bool open = false;
            for (int day = 0; day < 6600; day++)
            {
                sim.Step();
                int wet = water.WetCells;
                if (wet >= 1 && !open) expectedDays.Add(360 + day);
                open = wet >= 1;
            }
            Assert.True(expectedDays.Count > 0, "测试前提：这个种子在 6600 天里应出现积水");
            Chronicle chronicle = RecordsFixture.Oracle(sim).Chronicle;
            int[] buffer = new int[2000];
            int total = chronicle.Query(0, 1000000, EventType.Flood, buffer);
            Assert.Equal(expectedDays.Count, total);
            for (int i = 0; i < total; i++)
            {
                Assert.Equal(expectedDays[i], RecordsFixture.Oracle(sim).Event(buffer[i]).Day);
                Assert.Equal(0, RecordsFixture.Oracle(sim).Event(buffer[i]).Parent);
                Assert.True(RecordsFixture.Oracle(sim).Event(buffer[i]).Severity >= 0);
            }
            AssertConsistent(sim, p);
        }

        [Fact]
        public void RecordsAreIndependentOfTicksPerDay()
        {
            int[] tpds = new int[] { 1, 2, 4 };
            Simulation reference = RecordsFixture.BuildHarsh(13UL, 1);
            reference.Step(90);
            Assert.True(RecordsFixture.Oracle(reference).EventCount > 0, "测试前提：90 天内应有事件");
            for (int i = 1; i < tpds.Length; i++)
            {
                Simulation other = RecordsFixture.BuildHarsh(13UL, tpds[i]);
                other.Step(90 * tpds[i]);
                Assert.Equal(90, RecordsFixture.Oracle(other).ProcessedDays);
                string diff = NeedsFixture.Diff(RecordsFixture.Flatten(reference), RecordsFixture.Flatten(other));
                Assert.True(diff == null, "TicksPerDay=" + tpds[i] + " 与 1 的记录不同：" + diff);
            }
        }

        [Fact]
        public void SameSeedSameRecords_DifferentSeedDifferentRecords()
        {
            Simulation a = RecordsFixture.BuildHarsh(13UL, 4);
            Simulation b = RecordsFixture.BuildHarsh(13UL, 4);
            Simulation c = RecordsFixture.BuildHarsh(14UL, 4);
            a.Step(1200);
            b.Step(1200);
            c.Step(1200);
            Assert.Equal(a.StateHash(), b.StateHash());
            AssertSame(a, b, "同种子");
            Assert.NotEqual(RecordsFixture.Oracle(a).Digest(), RecordsFixture.Oracle(c).Digest());
            Assert.NotEqual(a.StateHash(), c.StateHash());
            Assert.True(RecordsFixture.Oracle(a).EventCount > 0);
        }

        [Fact]
        public void RelationshipCommand_TakesEffectAtItsTick_AndIsRecordedInTheCommandLog()
        {
            Simulation sim = RecordsFixture.BuildHarsh(13UL, 4);
            sim.Step(10);
            RecordsOracleView r = RecordsFixture.Oracle(sim);
            int eventsBefore = r.EventCount;
            Assert.Equal(0, r.RelationStrength(3, 5, RelationKind.Grievance));
            sim.Enqueue(new RelationshipChangeCommand(3, 5, RelationKind.Grievance, 700, 0));
            Assert.Equal(0, r.RelationStrength(3, 5, RelationKind.Grievance));
            sim.Step();
            Assert.Equal(700, r.RelationStrength(3, 5, RelationKind.Grievance));
            Assert.Equal(eventsBefore + 1, r.EventCount);
            EventRecord e = r.Event(r.EventCount);
            Assert.Equal(EventType.Grievance, e.Type);
            Assert.Equal(360 + 10 / 4, e.Day);
            Assert.Equal(700, e.Severity);
            Assert.Equal(3, r.EventParticipant(r.EventCount, 0));
            Assert.Equal(5, r.EventParticipant(r.EventCount, 1));
            Assert.Equal(1, sim.CommandLog.Count);
            Assert.Equal(10L, sim.CommandLog[0].Tick);
            Assert.Equal(RelationshipChangeCommand.Id, sim.CommandLog[0].TypeId);
        }

        [Fact]
        public void InvalidRelationshipCommands_AreIgnoredAndCounted_TheRunContinues()
        {
            Simulation sim = RecordsFixture.BuildHarsh(13UL, 4);
            sim.Step(8);
            RecordsOracleView r = RecordsFixture.Oracle(sim);
            int relations = r.RelationshipCount;
            int events = r.EventCount;
            sim.Enqueue(new RelationshipChangeCommand(1, 1, RelationKind.Grievance, 100, 0));
            sim.Enqueue(new RelationshipChangeCommand(1, 2, 99, 100, 0));
            sim.Enqueue(new RelationshipChangeCommand(1, 2, RelationKind.Grievance, 100, 100000));
            sim.Step();
            Assert.Equal(3, r.RejectedCommands);
            Assert.Equal(relations, r.RelationshipCount);
            sim.Step(20);
            Assert.True(r.EventCount >= events);
            AssertConsistent(sim, RecordsFixture.Params());
        }

        [Fact]
        public void SaveLoadContinue_EqualsUninterruptedExecution_WithEventsMemoriesAndCommands()
        {
            int[] saveTicks = new int[] { 0, 1, 4, 399, 1000, 2500 };
            for (int s = 0; s < saveTicks.Length; s++)
            {
                Simulation original = RecordsFixture.BuildHarsh(13UL, 4);
                original.Step(saveTicks[s]);
                original.Enqueue(new RelationshipChangeCommand(2, 8, RelationKind.Grievance, 450, 0));
                original.Step(2);
                byte[] bytes = SaveBytes.Save(original);
                Simulation restored = RecordsFixture.BuildHarsh(13UL, 4);
                SaveBytes.Load(restored, bytes);
                Assert.Equal(original.StateHash(), restored.StateHash());
                AssertSame(original, restored, "刚读档 tick " + saveTicks[s]);
                Assert.Equal(bytes, SaveBytes.Save(restored));
                for (int i = 0; i < 20; i++)
                {
                    if (i == 7)
                    {
                        original.Enqueue(new RelationshipChangeCommand(4, 6, RelationKind.Friend, 333, 0));
                        restored.Enqueue(new RelationshipChangeCommand(4, 6, RelationKind.Friend, 333, 0));
                    }
                    original.Step(13);
                    restored.Step(13);
                    Assert.True(original.StateHash() == restored.StateHash(), "存档 tick " + saveTicks[s] + " 读档后第 " + (i + 1) + " 步状态哈希不同");
                }
                AssertSame(original, restored, "读档继续之后 tick " + saveTicks[s]);
                Assert.Equal(SaveBytes.Save(original), SaveBytes.Save(restored));
            }
        }

        [Fact]
        public void SaveLoadContinue_ChainedResumes_EqualAnUninterruptedRun()
        {
            Simulation uninterrupted = RecordsFixture.BuildHarsh(8UL, 4);
            uninterrupted.Step(3000);
            Simulation current = RecordsFixture.BuildHarsh(8UL, 4);
            current.Step(500);
            for (int i = 0; i < 5; i++)
            {
                byte[] saved = SaveBytes.Save(current);
                Simulation next = RecordsFixture.BuildHarsh(8UL, 4);
                SaveBytes.Load(next, saved);
                current = next;
                current.Step(500);
            }
            Assert.Equal(3000L, current.Tick);
            Assert.Equal(uninterrupted.StateHash(), current.StateHash());
            Assert.Equal(SaveBytes.Save(uninterrupted), SaveBytes.Save(current));
            Assert.True(RecordsFixture.Oracle(current).EventCount > 0);
        }

        [Fact]
        public void Replay_ReproducesTheRunAtEveryTick_IncludingRelationshipCommands()
        {
            long total = 1200;
            List<ulong> expected = new List<ulong>();
            Simulation original = RecordsFixture.BuildHarsh(13UL, 4);
            for (long i = 0; i < total; i++)
            {
                if (i == 40) original.Enqueue(new RelationshipChangeCommand(3, 9, RelationKind.Grievance, 800, 0));
                if (i == 41) original.Enqueue(new RelationshipChangeCommand(9, 3, RelationKind.Grievance, 300, 1));
                if (i == 600) original.Enqueue(new RelationshipChangeCommand(1, 7, RelationKind.Friend, 500, 0));
                original.Step();
                expected.Add(original.StateHash());
            }
            Assert.Equal(3, original.CommandLog.Count);
            int index = 0;
            Simulation replayed = ReplayRunner.Replay(
                delegate { return RecordsFixture.BuildHarsh(13UL, 4); },
                original.CommandLog,
                total,
                delegate (Simulation s)
                {
                    Assert.True(expected[index] == s.StateHash(), "回放第 " + (index + 1) + " 个 tick 状态哈希不同");
                    index++;
                });
            Assert.Equal(original.StateHash(), replayed.StateHash());
            AssertSame(original, replayed, "回放");
        }

        [Fact]
        public void Load_RejectsDifferentRecordsParameters_AndDifferentSystemComposition()
        {
            Simulation original = RecordsFixture.BuildHarsh(13UL, 4);
            original.Step(100);
            byte[] bytes = SaveBytes.Save(original);

            RecordsParams changed = RecordsFixture.Params();
            changed.MemoryCap = changed.MemoryCap - 1;
            Simulation other = RecordsFixture.Build(13UL, 4, HealthFixture.Harsh(), changed);
            Assert.Throws<InvalidDataException>(() => SaveBytes.Load(other, bytes));

            Simulation withoutRecords = HealthFixture.Build(13UL, 4, HealthFixture.Harsh());
            Assert.Throws<InvalidDataException>(() => SaveBytes.Load(withoutRecords, bytes));

            Simulation differentSeed = RecordsFixture.BuildHarsh(14UL, 4);
            Assert.Throws<InvalidDataException>(() => SaveBytes.Load(differentSeed, bytes));
        }

        [Fact]
        public void CorruptedRecordsSection_IsRejected_AndTheRecordsModelIsLeftUntouched()
        {
            Simulation original = RecordsFixture.BuildHarsh(13UL, 4);
            original.Step(600);
            Assert.True(RecordsFixture.Oracle(original).EventCount > 0, "测试前提：应已有事件");
            byte[] payload = Payload(original);
            int at = IndexOf(payload, Eight(RecordsFixture.Params().Fingerprint()));
            Assert.True(at > 0, "测试前提：应能在存档里找到记录系统的参数指纹");
            int[][] cases = new int[][]
            {
                new int[] { at + 8, 99999999 },
                new int[] { at + 8, -7 },
                new int[] { at + 12, -1 },
                new int[] { at + 16, -1 },
                new int[] { at + 20, 99999999 }
            };
            for (int i = 0; i < cases.Length; i++)
            {
                byte[] bad = (byte[])payload.Clone();
                int v = cases[i][1];
                bad[cases[i][0]] = (byte)v;
                bad[cases[i][0] + 1] = (byte)(v >> 8);
                bad[cases[i][0] + 2] = (byte)(v >> 16);
                bad[cases[i][0] + 3] = (byte)(v >> 24);
                Simulation target = RecordsFixture.BuildHarsh(13UL, 4);
                ulong before = RecordsFixture.Oracle(target).Digest();
                byte[] file = Recompress(bad);
                Assert.Throws<InvalidDataException>(() => SaveBytes.Load(target, file));
                Assert.True(before == RecordsFixture.Oracle(target).Digest(), "第 " + i + " 个损坏用例拒绝后记录模型被改动");
            }
        }

        [Fact]
        public void PlayerView_IsDeliberatelyCoarse_AndOracleViewIsExact()
        {
            Simulation sim = RecordsFixture.BuildHarsh(13UL, 4);
            sim.Step(1200);
            RecordsPlayerView player = RecordsFixture.Player(sim);
            RecordsOracleView oracle = RecordsFixture.Oracle(sim);

            HashSet<string> names = new HashSet<string>();
            MemberInfo[] members = typeof(RecordsPlayerView).GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly);
            for (int i = 0; i < members.Length; i++)
            {
                MethodBase method = members[i] as MethodBase;
                if (method != null && method.IsSpecialName) continue;
                names.Add(members[i].Name);
            }
            HashSet<string> allowed = new HashSet<string>(new string[] { "PublicEventCount", "PublicEventDay", "PublicEventType", "HouseholdStoryCount" });
            Assert.True(names.SetEquals(allowed), "玩家视图的公开成员应只有刻意粗略的四项: " + string.Join(",", names));

            int publicEvents = 0;
            for (int id = 1; id <= oracle.EventCount; id++)
            {
                if (oracle.Event(id).Type != EventType.Grievance) publicEvents++;
            }
            Assert.True(publicEvents > 0);
            Assert.Equal(publicEvents, player.PublicEventCount);
            int position = 0;
            for (int id = 1; id <= oracle.EventCount; id++)
            {
                if (oracle.Event(id).Type == EventType.Grievance) continue;
                Assert.Equal(oracle.Event(id).Day, player.PublicEventDay(position));
                Assert.Equal(oracle.Event(id).Type, player.PublicEventType(position));
                position++;
            }
            PopulationOracleView pop = PopulationFixture.Oracle(sim);
            for (int h = 1; h <= pop.HouseholdCount; h++) Assert.Equal(oracle.StoryCount(h), player.HouseholdStoryCount(h));

            sim.Step();
            Assert.NotEqual(0L, sim.Tick % 4);
            int before = player.PublicEventCount;
            sim.Enqueue(new RelationshipChangeCommand(3, 9, RelationKind.Grievance, 900, 0));
            sim.Step();
            Assert.Equal(before, player.PublicEventCount);
            Assert.Equal(900, oracle.RelationStrength(3, 9, RelationKind.Grievance));
            Assert.Equal(EventType.Grievance, oracle.Event(oracle.EventCount).Type);
            Assert.Equal(3, oracle.EventParticipant(oracle.EventCount, 0));
            Assert.True(oracle.MemoryCount(3) > 0);

            Assert.Null(sim.Player.Get<RecordsOracleView>());
            Assert.Null(sim.Oracle.Get<RecordsPlayerView>());
            Assert.NotNull(sim.Player.Get<RecordsPlayerView>());
            Assert.NotNull(sim.Oracle.Get<RecordsOracleView>());
        }

        [Fact]
        public void Oracle_ExposesExactKinRelationships_ForEveryHousemate()
        {
            Simulation sim = RecordsFixture.BuildHarsh(13UL, 4);
            sim.Step(400);
            RecordsOracleView oracle = RecordsFixture.Oracle(sim);
            PopulationOracleView pop = PopulationFixture.Oracle(sim);
            Assert.True(oracle.RelationshipCount > 0);
            int person = 1;
            int household = pop.HouseholdOf(person);
            int housemates = 0;
            for (int q = 2; q <= pop.PersonCount; q++)
            {
                if (pop.HouseholdOf(q) == household) housemates++;
            }
            Assert.True(housemates > 0, "测试前提：1 号所在家户应有其他成员");
            int kinFound = 0;
            for (int i = 0; i < oracle.RelationshipCount; i++)
            {
                if (oracle.RelationKindAt(i) != RelationKind.Housemate || oracle.RelationFrom(i) != person) continue;
                kinFound++;
                Assert.Equal(household, pop.HouseholdOf(oracle.RelationTo(i)));
                Assert.True(oracle.RelationStrengthAt(i) >= 1 && oracle.RelationStrengthAt(i) <= 1000);
                Assert.Equal(oracle.RelationStrengthAt(i), oracle.RelationStrength(person, oracle.RelationTo(i), RelationKind.Housemate));
                Assert.Equal(oracle.RelationStrengthAt(i), oracle.RelationStrength(oracle.RelationTo(i), person, RelationKind.Housemate));
            }
            Assert.Equal(housemates, kinFound);
        }

        [Fact]
        public void DefaultParameters_ThreeYearsOnTheFullChain_StayBoundedAndConsistent()
        {
            RecordsParams p = RecordsFixture.Params();
            Simulation sim = RecordsFixture.Build(20261031UL, 4, HealthFixture.Params(), p);
            for (int year = 0; year < 3; year++)
            {
                sim.Step(4 * 360);
                AssertConsistent(sim, p);
            }
            RecordsOracleView r = RecordsFixture.Oracle(sim);
            Assert.Equal(0, r.DroppedEvents);
            Assert.Equal(3 * 360, r.ProcessedDays);
        }

        [Fact]
        public void HarshWorld_MemoriesStayWithinTheCap_AndStoriesWithinTheirCap()
        {
            RecordsParams p = RecordsFixture.Params();
            p.MemoryCap = 4;
            p.StoryCap = 3;
            Simulation sim = RecordsFixture.Build(13UL, 4, HealthFixture.Harsh(), p);
            sim.Step(4 * 400);
            AssertConsistent(sim, p);
            RecordsOracleView r = RecordsFixture.Oracle(sim);
            PopulationOracleView pop = PopulationFixture.Oracle(sim);
            int full = 0;
            for (int person = 1; person <= pop.PersonCount; person++)
            {
                if (r.MemoryCount(person) == 4) full++;
            }
            Assert.True(full > 0, "测试前提：Harsh 世界里应有人记满了");
        }
    }
}
