using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Colony.Core.Health;
using Colony.Core.Kernel;
using Colony.Core.Lifecycle;
using Colony.Core.Population;
using Colony.Core.Records;
using Colony.Core.Workforce;
using Xunit;

namespace Colony.Tests
{
    /// <summary>S7 接进完整十四系统链路：装配守卫、命令、玩家/真相视图、事件与后果的全程不变量、技能历史、确定性、步长无关、存读续、回放、存档损坏。</summary>
    public class LifecycleSystemTests
    {
        private static Func<HealthParams> Harsh { get { return delegate { return HealthFixture.Harsh(); }; } }
        private static Func<HealthParams> Calm { get { return delegate { return HealthFixture.NoRisk(); }; } }

        private static Simulation Lively(ulong seed, int tpd)
        {
            return S7Fixture.Make(seed, tpd, S7Fixture.Lively, Harsh);
        }

        private static void AssertSame(Simulation expected, Simulation actual, string tag)
        {
            string diff = S7Fixture.Diff(expected, actual);
            Assert.True(diff == null, tag + "：" + diff);
            Assert.Equal(expected.StateHash(), actual.StateHash());
        }

        // ---------- 装配 ----------

        [Fact]
        public void Chain_HasFourteenSystemsInOrder_AndGuardsRejectBadAssembly()
        {
            Simulation sim = S7Fixture.Build(13UL, 4);
            string signature = sim.SystemSignature();
            Assert.EndsWith("education|records|lifecycle", signature);
            Assert.Equal(14, signature.Split('|').Length);
            LifecycleParams life = S7Fixture.Lifecycle();
            Assert.Throws<InvalidOperationException>(() => S7Fixture.BuildMode(13UL, 4, life, HealthFixture.Params(), null, 1));
            Assert.Throws<InvalidOperationException>(() => S7Fixture.BuildMode(13UL, 4, life, HealthFixture.Params(), null, 2));
            Assert.Throws<InvalidOperationException>(() => S7Fixture.BuildMode(13UL, 4, life, HealthFixture.Params(), null, 3));
            Assert.Throws<ArgumentNullException>(() => new LifecycleSystem(life, null, null, null, null, null, null, null, null));
        }

        [Fact]
        public void BeforeAnyBirth_TheFrozenStateIsUnchanged_ReservedSlotsAreUnbornAndEmpty()
        {
            Simulation sim = S7Fixture.Make(13UL, 1, delegate (LifecycleParams p) { p.BirthChance10k = 0; p.AgeHazard = 0; }, Calm);
            PopulationOracleView pop = PopulationFixture.Oracle(sim);
            int reserve = S7Fixture.Lifecycle().ReserveSlots;
            Assert.Equal(pop.PersonCount - reserve, pop.AliveCount);
            for (int id = pop.PersonCount - reserve + 1; id <= pop.PersonCount; id++)
            {
                Assert.False(pop.IsAlive(id));
                Assert.Equal(0, pop.AgeDays(id));
            }
            sim.Step(120);
            Assert.Equal(0, S7Fixture.Oracle(sim).BirthsTotal);
            Assert.Equal(pop.PersonCount - reserve, pop.AliveCount);
        }

        // ---------- 命令 ----------

        [Fact]
        public void Commands_GateInvestigationInspectionAndCause_AndCountRejections()
        {
            Simulation sim = S7Fixture.Make(13UL, 1, delegate (LifecycleParams p) { p.AgeStartYears = 0; p.AgeHazard = 100000; p.BirthChance10k = 0; }, Calm);
            sim.Step(2);
            LifecycleOracleView o = S7Fixture.Oracle(sim);
            LifecyclePlayerView pl = S7Fixture.Player(sim);
            int death = S7Fixture.FirstEvent(sim, EventType.Death);
            Assert.True(death > 0);
            int person = S7Fixture.Records(sim).EventParticipant(death, 0);
            Assert.False(pl.Investigated(death));
            Assert.Equal(-1, pl.EventTypeOf(death));
            Assert.Equal(-1, pl.ConsequenceCount(death));
            Assert.Equal(-1, pl.CauseCountOf(person));

            sim.Enqueue(new InspectConsequencesCommand(death));   // 还没调查：拒绝
            sim.Enqueue(new InvestigateEventCommand(999999));     // 不存在：拒绝
            sim.Enqueue(new InspectCauseCommand(9999));           // 不存在：拒绝
            sim.Step(1);
            Assert.Equal(3, o.Rejected);
            Assert.False(pl.Investigated(death));
            Assert.False(pl.ConsequencesInspected(death));

            sim.Enqueue(new InvestigateEventCommand(death));
            sim.Step(1);
            Assert.True(pl.Investigated(death));
            Assert.Equal(EventType.Death, pl.EventTypeOf(death));
            Assert.Equal(S7Fixture.Records(sim).Event(death).Day, pl.EventDayOf(death));
            Assert.Equal(-1, pl.ConsequenceCount(death));

            sim.Enqueue(new InspectConsequencesCommand(death));
            sim.Enqueue(new InspectCauseCommand(person));
            sim.Step(1);
            Assert.True(pl.ConsequencesInspected(death));
            Assert.True(pl.CauseInspected(person));
            Assert.Equal(o.ConsequenceCountOf(death), pl.ConsequenceCount(death));
            Assert.Equal(o.CauseCount(person), pl.CauseCountOf(person));
            Assert.Equal(o.CauseAt(person, 0), pl.CauseAt(person, 0));
            Assert.Equal(-1, pl.CauseAt(person, 5));
            Assert.Equal(3, o.Rejected);
            int first = o.ConsequenceFirstIndex(death);
            Assert.Equal(o.ConsequenceChannelAt(first), pl.ConsequenceChannelAt(death, 0));
            Assert.Equal(o.ConsequenceKindAt(first), pl.ConsequenceKindAt(death, 0));
            Assert.InRange(pl.ConsequenceBand(death, 0), 0, 3);
            Assert.Equal(-1, pl.ConsequenceBand(death, 99));
        }

        [Fact]
        public void InspectCause_RejectsAlivePeople()
        {
            Simulation sim = S7Fixture.Make(13UL, 1, delegate (LifecycleParams p) { p.BirthChance10k = 0; p.AgeHazard = 0; }, Calm);
            sim.Step(2);
            PopulationOracleView pop = PopulationFixture.Oracle(sim);
            int alive = 0;
            for (int id = 1; id <= pop.PersonCount && alive == 0; id++) { if (pop.IsAlive(id)) alive = id; }
            sim.Enqueue(new InspectCauseCommand(alive));
            sim.Step(1);
            Assert.Equal(1, S7Fixture.Oracle(sim).Rejected);
            Assert.False(S7Fixture.Player(sim).CauseInspected(alive));
        }

        // ---------- 视图隔离 ----------

        private static HashSet<string> PublicNames(Type type)
        {
            HashSet<string> names = new HashSet<string>();
            MemberInfo[] members = type.GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly);
            for (int i = 0; i < members.Length; i++)
            {
                MethodBase method = members[i] as MethodBase;
                if (method != null && method.IsSpecialName) continue;
                names.Add(members[i].Name);
            }
            return names;
        }

        [Fact]
        public void PlayerView_ExposesOnlyCoarseKnowledge_OracleViewExposesTheExactState()
        {
            HashSet<string> player = PublicNames(typeof(LifecyclePlayerView));
            Assert.True(player.SetEquals(new string[]
            {
                "Unknown", "Investigated", "ConsequencesInspected", "CauseInspected", "EventTypeOf", "EventDayOf", "ConsequenceCount",
                "ConsequenceChannelAt", "ConsequenceKindAt", "ConsequenceBand", "CauseCountOf", "CauseAt", "HouseholdHardshipBand"
            }), "玩家视图的公开成员: " + string.Join(",", player));
            HashSet<string> oracle = PublicNames(typeof(LifecycleOracleView));
            foreach (string name in new string[] { "Digest", "CauseMagnitudeAt", "Hardship", "LandDamage", "ConsequenceMagnitudeAt", "ConsequenceTargetAt", "Dependency", "Hazard", "DeathEvent", "BirthEvent", "FloodHitsOf" })
                Assert.Contains(name, oracle);
            Simulation sim = Lively(13UL, 1);
            sim.Step(120);
            LifecyclePlayerView pl = S7Fixture.Player(sim);
            LifecycleOracleView o = S7Fixture.Oracle(sim);
            for (int h = 1; h <= PopulationFixture.Oracle(sim).HouseholdCount; h++)
            {
                int v = o.Hardship(h);
                Assert.Equal(v < 100 ? 0 : (v < 400 ? 1 : (v < 700 ? 2 : 3)), pl.HouseholdHardshipBand(h));
            }
            // 没下过命令：任何事件都不可知
            for (int id = 1; id <= S7Fixture.Records(sim).EventCount; id++)
            {
                Assert.Equal(-1, pl.EventTypeOf(id));
                Assert.Equal(-1, pl.EventDayOf(id));
                Assert.Equal(-1, pl.ConsequenceCount(id));
                Assert.Equal(-1, pl.ConsequenceChannelAt(id, 0));
            }
        }

        // ---------- 全程不变量 ----------

        [Fact]
        public void TwoYears_KeepEventsConsequencesAndPopulationConsistent()
        {
            // K3：只有有效伴侣能生育；种子 13 的测试链在严酷健康设定下没有能生育的伴侣，改用两年内有出生与死亡的种子 2
            Simulation sim = Lively(2UL, 1);
            sim.Step(720);
            LifecycleOracleView o = S7Fixture.Oracle(sim);
            RecordsOracleView r = S7Fixture.Records(sim);
            PopulationOracleView pop = PopulationFixture.Oracle(sim);
            int reserve = S7Fixture.Lifecycle().ReserveSlots;
            int initial = pop.PersonCount - reserve;

            Assert.True(o.BirthsTotal > 0, "测试前提：活跃设定下应有出生");
            Assert.True(o.DeathsTotal > 0, "测试前提：活跃设定下应有死亡");
            Assert.Equal(initial + o.BirthsTotal - o.DeathsTotal, pop.AliveCount);
            Assert.Equal(0, o.DroppedConsequences);
            Assert.Equal(0, r.DroppedEvents);
            Assert.True(o.ScannedEvents <= r.EventCount);

            int[] consequenceCount = new int[r.EventCount + 1];
            int[] mask = new int[r.EventCount + 1];
            for (int i = 0; i < o.ConsequenceTotal; i++)
            {
                int e = o.ConsequenceEventAt(i);
                Assert.InRange(e, 1, r.EventCount);
                consequenceCount[e]++;
                mask[e] |= o.ConsequenceChannelAt(i);
                Assert.True(ConsequenceKind.IsValid(o.ConsequenceKindAt(i)));
                Assert.Equal(ConsequenceKind.ChannelOf(o.ConsequenceKindAt(i)), o.ConsequenceChannelAt(i));
            }
            int[] typeCount = new int[EventType.MaxTypes];
            int lastDay = int.MinValue;
            for (int id = 1; id <= r.EventCount; id++)
            {
                EventRecord e = r.Event(id);
                typeCount[e.Type]++;
                Assert.InRange(e.Type, 0, EventType.MaxTypes - 1);
                Assert.True(e.Day >= lastDay, "事件时间不应倒退");
                lastDay = e.Day;
                Assert.True(e.Parent >= 0 && e.Parent < id, "父事件必须更早");
                Assert.Equal(EventLog.KeyFor(2UL, id, e.Type), e.Key);
                Assert.InRange(e.Severity, 0, 1000);
                Assert.InRange(e.Channels, 0, 7);
                Assert.True(consequenceCount[id] <= ConsequenceLog.MaxPerEvent, "同一事件的后果不超过 4 条: 事件 " + id);
                Assert.Equal(mask[id], e.Channels);
                Assert.InRange(e.ParticipantCount, 0, EventLog.MaxParticipantsPerEvent);
                if (e.Parent != 0)
                {
                    int parentType = r.Event(e.Parent).Type;
                    if (e.Type == EventType.Death) Assert.True(parentType == EventType.IllnessOnset || parentType == EventType.Flood);
                    if (e.Type == EventType.Outbreak) Assert.Equal(EventType.IllnessOnset, parentType);
                    if (e.Type == EventType.HouseholdChange) Assert.Equal(EventType.Death, parentType);
                }
                if (e.Type == EventType.Birth || e.Type == EventType.Death || e.Type == EventType.Outbreak || e.Type == EventType.SkillGrowth || e.Type == EventType.AgeTransition)
                    Assert.True(e.Channels != 0, "生命周期事件应登记后果通道: 事件 " + id);
            }
            Assert.Equal(o.BirthsTotal, typeCount[EventType.Birth]);
            Assert.Equal(o.DeathsTotal, typeCount[EventType.Death]);
            Assert.Equal(o.Outbreaks, typeCount[EventType.Outbreak]);
            Assert.Equal(o.Transitions, typeCount[EventType.AgeTransition]);

            // 每个死者的死因链都满足：非空、有序、对应一个死亡事件，并且事件引用回这个人
            for (int id = 1; id <= pop.PersonCount; id++)
            {
                if (pop.IsAlive(id)) { Assert.Equal(0, o.CauseCount(id)); continue; }
                if (o.CauseCount(id) == 0) continue;   // 未出生的位置
                Assert.InRange(o.CauseCount(id), 1, 4);
                for (int k = 1; k < o.CauseCount(id); k++) Assert.True(o.CauseMagnitudeAt(id, k - 1) >= o.CauseMagnitudeAt(id, k));
                int e = o.DeathEvent(id);
                Assert.True(e > 0);
                Assert.Equal(EventType.Death, r.Event(e).Type);
                Assert.Equal(id, r.EventParticipant(e, 0));
                Assert.Equal(r.Event(e).Day, o.DeathDay(id));
                Assert.False(pop.IsAlive(id));
            }

            // 记忆只引用事件，生命周期事件的记忆是亲历且地点与事件一致
            int lifecycleMemories = 0;
            for (int id = 1; id <= pop.PersonCount; id++)
            {
                for (int k = 0; k < r.MemoryCount(id); k++)
                {
                    int e = r.MemoryEvent(id, k);
                    Assert.InRange(e, 1, r.EventCount);
                    int type = r.Event(e).Type;
                    if (type < 4 || type == EventType.AgeTransition) continue;
                    lifecycleMemories++;
                    Assert.Equal(MemorySource.Firsthand, r.MemorySourceAt(id, k));
                    Assert.Equal(r.Event(e).Location, r.MemoryLocation(id, k));
                }
            }
            Assert.True(lifecycleMemories > 0, "测试前提：生命周期事件应留下亲历记忆");

            // 家户：在世人数等于成员里在世的人数；收养后孩子的家户与成员表一致
            for (int h = 1; h <= pop.HouseholdCount; h++)
            {
                int alive = 0;
                for (int i = 0; i < pop.HouseholdMemberCount(h); i++)
                {
                    int m = pop.HouseholdMemberAt(h, i);
                    Assert.Equal(h, pop.HouseholdOf(m));
                    if (pop.IsAlive(m)) alive++;
                }
                Assert.Equal(alive, o.AliveCountOf(h));
            }
        }

        [Fact]
        public void SkillGrowth_LeavesAPersistentPersonHistoryLinkedToAnEvent()
        {
            Simulation sim = S7Fixture.Make(13UL, 1, S7Fixture.Lively, Calm, S6Fixture.Permissive);
            sim.Step(720);
            LifecycleOracleView o = S7Fixture.Oracle(sim);
            RecordsOracleView r = S7Fixture.Records(sim);
            int events = S7Fixture.CountEvents(sim, EventType.SkillGrowth);
            Assert.True(events > 0, "测试前提：两年内应有技能里程碑");
            int checkedPeople = 0;
            int total = 0;
            for (int id = 1; id <= PopulationFixture.Oracle(sim).PersonCount; id++) total += o.SkillHistoryCount(id);
            Assert.Equal(events, total);
            for (int e = 1; e <= r.EventCount; e++)
            {
                if (r.Event(e).Type != EventType.SkillGrowth) continue;
                int person = r.EventParticipant(e, 0);
                Assert.Equal(1, r.Event(e).ParticipantCount);
                Assert.True(o.SkillHistoryCount(person) >= 1);
                Assert.Equal(EventType.SkillGrowth, r.Event(o.LastSkillEvent(person)).Type);
                Assert.Equal(person, r.EventParticipant(o.LastSkillEvent(person), 0));
                int first = o.ConsequenceFirstIndex(e);
                Assert.Equal(1, o.ConsequenceCountOf(e));
                Assert.Equal(ConsequenceKind.SkillHistory, o.ConsequenceKindAt(first));
                Assert.Equal(Channel.People, o.ConsequenceChannelAt(first));
                Assert.InRange(o.ConsequenceTargetAt(first), 1, PopulationFixture.Oracle(sim).SkillCount);
                Assert.True(o.ConsequenceMagnitudeAt(first) >= 10);
                if (!PopulationFixture.Oracle(sim).IsAlive(person)) continue;
                bool remembered = false;
                for (int k = 0; k < r.MemoryCount(person); k++) { if (r.MemoryEvent(person, k) == e) remembered = true; }
                if (remembered) checkedPeople++;
            }
            Assert.True(checkedPeople > 0, "测试前提：至少有一位在世者记得自己的技能里程碑");
        }

        // ---------- 确定性与步长 ----------

        [Fact]
        public void TicksPerDay_DoesNotChangeTheDailyOutcome()
        {
            Simulation a = Lively(13UL, 1);
            Simulation b = Lively(13UL, 2);
            Simulation c = Lively(13UL, 4);
            a.Step(150);
            b.Step(150 * 2);
            c.Step(150 * 4);
            string d1 = S7Fixture.Diff(a, b);
            string d2 = S7Fixture.Diff(a, c);
            Assert.True(d1 == null, "TicksPerDay 1 与 2 不同：" + d1);
            Assert.True(d2 == null, "TicksPerDay 1 与 4 不同：" + d2);
            LifecycleOracleView o = S7Fixture.Oracle(a);
            Assert.True(o.BirthsTotal + o.DeathsTotal + o.Transitions > 0, "测试前提：这段时间里应发生过生命周期事件");
        }

        [Fact]
        public void SameSeed_GivesTheSameStateEveryTick_AndDifferentSeedsDiverge()
        {
            Simulation a = Lively(21UL, 4);
            Simulation b = Lively(21UL, 4);
            for (int i = 0; i < 600; i++)
            {
                a.Step();
                b.Step();
                Assert.True(a.StateHash() == b.StateHash(), "第 " + (i + 1) + " 个 tick 哈希不同");
            }
            AssertSame(a, b, "同种子");
            Simulation other = Lively(22UL, 4);
            other.Step(600);
            Assert.NotEqual(a.StateHash(), other.StateHash());
            Assert.NotEqual(S7Fixture.Oracle(a).Digest(), S7Fixture.Oracle(other).Digest());
        }

        [Fact]
        public void EventKeys_DependOnTheSeed_AndLifecycleParameters_AreAnInputOfTheStateHash()
        {
            Simulation a = Lively(21UL, 4);
            Simulation b = Lively(22UL, 4);
            a.Step(400);
            b.Step(400);
            int ea = S7Fixture.FirstEvent(a, EventType.Death);
            int eb = S7Fixture.FirstEvent(b, EventType.Death);
            if (ea > 0 && eb > 0) Assert.NotEqual(S7Fixture.Records(a).Event(ea).Key, S7Fixture.Records(b).Event(eb).Key);
            Simulation baseline = S7Fixture.Build(13UL, 4);
            Simulation changed = S7Fixture.Make(13UL, 4, delegate (LifecycleParams p) { p.BirthChance10k = p.BirthChance10k + 1; }, null);
            Assert.NotEqual(baseline.StateHash(), changed.StateHash());
        }

        // ---------- 存读续与回放 ----------

        [Fact]
        public void SaveLoadContinue_EqualsTheUninterruptedRun_AndRepeatedCyclesAreStable()
        {
            // K3：只有有效伴侣能生育；种子 13 的测试链在严酷健康设定下没有能生育的伴侣，改用两年内有出生与死亡的种子 2
            Simulation uninterrupted = Lively(2UL, 4);
            uninterrupted.Step(2400);
            Simulation current = Lively(2UL, 4);
            current.Step(400);
            for (int i = 0; i < 5; i++)
            {
                byte[] bytes = SaveBytes.Save(current);
                Simulation next = Lively(2UL, 4);
                SaveBytes.Load(next, bytes);
                Assert.Equal(current.StateHash(), next.StateHash());
                Assert.Equal(bytes, SaveBytes.Save(next));
                current = next;
                current.Step(400);
            }
            AssertSame(uninterrupted, current, "存读续");
            Assert.Equal(SaveBytes.Save(uninterrupted), SaveBytes.Save(current));
            LifecycleOracleView o = S7Fixture.Oracle(current);
            Assert.True(o.BirthsTotal > 0 && o.DeathsTotal > 0);
        }

        [Fact]
        public void Replay_ReproducesTheRunAtEveryTick_IncludingInvestigationCommands()
        {
            Simulation probe = Lively(13UL, 4);
            probe.Step(1000);
            int death = S7Fixture.FirstEvent(probe, EventType.Death);
            Assert.True(death > 0);
            int person = S7Fixture.Records(probe).EventParticipant(death, 0);
            long total = 1200;
            List<ulong> expected = new List<ulong>();
            Simulation original = Lively(13UL, 4);
            for (long i = 0; i < total; i++)
            {
                if (i == 1010) original.Enqueue(new InvestigateEventCommand(death));
                if (i == 1011) original.Enqueue(new InspectConsequencesCommand(death));
                if (i == 1012) original.Enqueue(new InspectCauseCommand(person));
                if (i == 1013) original.Enqueue(new InvestigateEventCommand(999999));
                original.Step();
                expected.Add(original.StateHash());
            }
            Assert.Equal(4, original.CommandLog.Count);
            int index = 0;
            Simulation replayed = ReplayRunner.Replay(
                delegate { return Lively(13UL, 4); },
                original.CommandLog,
                total,
                delegate (Simulation s)
                {
                    Assert.True(expected[index] == s.StateHash(), "回放第 " + (index + 1) + " 个 tick 状态哈希不同");
                    index++;
                });
            AssertSame(original, replayed, "回放");
            Assert.Equal(1, S7Fixture.Oracle(replayed).Rejected);
            Assert.True(S7Fixture.Player(replayed).Investigated(death));
            Assert.True(S7Fixture.Player(replayed).ConsequencesInspected(death));
            Assert.True(S7Fixture.Player(replayed).CauseInspected(person));
        }

        [Fact]
        public void Load_RejectsDifferentLifecycleParameters_DifferentChains_AndDifferentSeeds()
        {
            Simulation original = Lively(13UL, 4);
            original.Step(200);
            byte[] bytes = SaveBytes.Save(original);
            Assert.Throws<InvalidDataException>(() => SaveBytes.Load(S7Fixture.Make(13UL, 4, delegate (LifecycleParams p) { S7Fixture.Lively(p); p.DeathSeverity = p.DeathSeverity + 1; }, Harsh), bytes));
            Assert.Throws<InvalidDataException>(() => SaveBytes.Load(S7Fixture.Make(13UL, 4, delegate (LifecycleParams p) { S7Fixture.Lively(p); p.OrphanAdoption = 0; }, Harsh), bytes));
            Assert.Throws<InvalidDataException>(() => SaveBytes.Load(S6Fixture.Build(13UL, 4), bytes));
            Assert.Throws<InvalidDataException>(() => SaveBytes.Load(Lively(14UL, 4), bytes));
            Simulation s6 = S6Fixture.Build(13UL, 4);
            s6.Step(100);
            Assert.Throws<InvalidDataException>(() => SaveBytes.Load(Lively(13UL, 4), SaveBytes.Save(s6)));
        }

        [Fact]
        public void CorruptedLifecycleSection_IsRejected_AndTheLifecycleStateIsLeftUntouched()
        {
            Simulation original = Lively(13UL, 4);
            original.Step(1600);
            byte[] payload = S7Fixture.Payload(original);
            LifecycleParams life = S7Fixture.Lifecycle();
            S7Fixture.Lively(life);
            int at = S7Fixture.IndexOf(payload, S7Fixture.Eight(life.Fingerprint()));
            Assert.True(at > 0, "测试前提：应能在存档里找到生命周期系统的参数指纹");
            int model = at + 8;
            int persons = PopulationFixture.Oracle(original).PersonCount;
            int households = PopulationFixture.Oracle(original).HouseholdCount;
            int skills = PopulationFixture.Params().SkillCount;
            int cells = payload[model + 8] | (payload[model + 9] << 8) | (payload[model + 10] << 16) | (payload[model + 11] << 24);
            int header = 15 * 4;
            int personBytes = (7 + 8 + skills) * 4;
            int householdBase = model + header + persons * personBytes;
            int landBase = householdBase + households * 6 * 4;
            int logBase = landBase + cells * 4;
            int[][] cases = new int[][]
            {
                new int[] { model, 999 },                       // 人数与世界不一致
                new int[] { model + 4, 999 },                   // 家户数
                new int[] { model + 20, 2000000000 },           // 扫描位置超出事件日志
                new int[] { model + 28, -1 },                   // 丢弃计数为负
                new int[] { model + header, 7 },                // 年龄段
                new int[] { model + header + 4, 2000000000 },   // 死亡事件引用
                new int[] { model + header + 12, 9 },           // 死因条数
                new int[] { model + header + 16, 2000000000 },  // 出生事件引用
                new int[] { householdBase, 5000 },              // 家户困境
                new int[] { householdBase + 4, -3 },            // 上次出生日
                new int[] { landBase, 5000 },                   // 土地损伤
                new int[] { logBase, -1 }                       // 后果记录数
            };
            for (int i = 0; i < cases.Length; i++)
            {
                byte[] bad = S7Fixture.Poke4(payload, cases[i][0], cases[i][1]);
                Simulation target = Lively(13UL, 4);
                ulong before = S7Fixture.Oracle(target).Digest();
                byte[] file = S7Fixture.Recompress(bad);
                Assert.Throws<InvalidDataException>(() => SaveBytes.Load(target, file));
                Assert.True(before == S7Fixture.Oracle(target).Digest(), "第 " + i + " 个损坏用例拒绝后生命周期状态被改动");
            }
        }
    }
}
