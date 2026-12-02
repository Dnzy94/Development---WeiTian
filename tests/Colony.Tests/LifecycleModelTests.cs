using System;
using System.IO;
using Colony.Core.Health;
using Colony.Core.Kernel;
using Colony.Core.Agriculture;
using Colony.Core.Lifecycle;
using Colony.Core.Needs;
using Colony.Core.Population;
using Colony.Core.Records;
using Colony.IO;
using Xunit;

namespace Colony.Tests
{
    /// <summary>S7 的模型层测试：参数、后果日志、出生、年龄段变化、死亡与死因链、家户变化、洪水与疾病与死亡的后果、记忆链接、存档往返。</summary>
    public class LifecycleModelTests
    {
        private static void Certain(LifecycleParams p)
        {
            p.BirthChance10k = 10000;
            p.BirthSpacingDays = 0;
            p.BirthMinHealth = 0;
            p.FertileMinYears = 12;
            p.FertileMaxYears = 60;
            p.HouseholdMax = 64;
        }

        private static void AllDie(LifecycleParams p)
        {
            p.AgeStartYears = 0;
            p.AgeHazard = 100000;
        }

        private static void DiseaseKills(LifecycleParams p)
        {
            p.AgeHazard = 0;
            p.CollapseHazard = 0;
            p.SeverityThreshold = 0;
            p.SeverityHazard = 100000;
        }

        private static int Mask(S7Rig r, int id) { return r.Records.Log.ChannelsOf(id); }

        private static int FirstOfType(S7Rig r, int type, int from)
        {
            for (int id = from; id <= r.Records.Log.Count; id++) { if (r.Records.Log.TypeOf(id) == type) return id; }
            return 0;
        }

        // ---------- 参数 ----------

        [Fact]
        public void Params_FixtureEqualsContent_ValidateRejectsOutOfRange_AndFingerprintTracksValues()
        {
            string content = File.ReadAllText(RepoPaths.Combine("content", "lifecycle.json"));
            string fixture = File.ReadAllText(S7Fixture.LifecyclePath);
            Assert.Equal(content, fixture);
            LifecycleParams ok = S7Fixture.Lifecycle();
            ok.Validate();
            Assert.Equal(LifecycleParams.Count, LifecycleParams.Names.Length);
            Assert.Equal(LifecycleParams.Count, LifecycleParamFile.RegisteredPaths().Length);
            ulong baseline = ok.Fingerprint();
            for (int i = 0; i < LifecycleParams.Count; i++)
            {
                LifecycleParams p = S7Fixture.Lifecycle();
                p.V[i] = int.MaxValue;
                Assert.Throws<ArgumentException>(() => p.Validate());
                p.V[i] = -1;
                Assert.Throws<ArgumentException>(() => p.Validate());
                LifecycleParams q = S7Fixture.Lifecycle();
                q.V[i] = q.V[i] == 0 ? 1 : q.V[i] - 1;
                Assert.NotEqual(baseline, q.Fingerprint());
            }
            LifecycleParams swapped = S7Fixture.Lifecycle();
            swapped.FertileMinYears = 50;
            swapped.FertileMaxYears = 20;
            Assert.Throws<ArgumentException>(() => swapped.Validate());
        }

        [Fact]
        public void ParamFile_RejectsUnregisteredAndMissingKeys()
        {
            Newtonsoft.Json.Linq.JObject root = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(S7Fixture.LifecyclePath));
            LifecycleParamFile.Parse(root);
            Newtonsoft.Json.Linq.JObject extra = (Newtonsoft.Json.Linq.JObject)root.DeepClone();
            ((Newtonsoft.Json.Linq.JObject)extra["birth"])["surprise"] = 1;
            Assert.ThrowsAny<Exception>(() => LifecycleParamFile.Parse(extra));
            Newtonsoft.Json.Linq.JObject missing = (Newtonsoft.Json.Linq.JObject)root.DeepClone();
            ((Newtonsoft.Json.Linq.JObject)missing["death"]).Remove("severity");
            Assert.ThrowsAny<Exception>(() => LifecycleParamFile.Parse(missing));
        }

        // ---------- 后果日志与知情位 ----------

        [Fact]
        public void ConsequenceLog_LimitsFourPerEvent_KeepsOrder_AndRejectsBadInput()
        {
            ConsequenceLog log = new ConsequenceLog();
            Assert.Equal(-1, log.FirstIndexOf(1));
            for (int i = 0; i < 4; i++) Assert.True(log.Add(3, i, 10 + i, 1));
            Assert.False(log.Add(3, ConsequenceKind.Adoption, 1, 1));
            Assert.True(log.Add(5, ConsequenceKind.HealthLoss, 7, 0));
            Assert.Equal(5, log.Count);
            Assert.Equal(4, log.CountOf(3));
            Assert.Equal(1, log.CountOf(5));
            Assert.Equal(0, log.CountOf(4));
            Assert.Equal(0, log.FirstIndexOf(3));
            Assert.Equal(4, log.FirstIndexOf(5));
            Assert.Equal(ConsequenceKind.ChannelOf(ConsequenceKind.HealthLoss), log.ChannelAt(4));
            Assert.Throws<ArgumentException>(() => log.Add(4, ConsequenceKind.HealthLoss, 1, 0));
            Assert.Throws<ArgumentException>(() => log.Add(6, ConsequenceKind.Count, 1, 0));
            Assert.Throws<ArgumentException>(() => log.Add(6, 0, -1, 0));
            Assert.Throws<ArgumentException>(() => log.Add(0, 0, 1, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => log.KindAt(5));
        }

        [Fact]
        public void ConsequenceKinds_EachBelongToExactlyOneOfTheThreeChannels()
        {
            for (int k = 0; k < ConsequenceKind.Count; k++)
            {
                int channel = ConsequenceKind.ChannelOf(k);
                Assert.True(Channel.IsValid(channel));
                Assert.Equal(0, channel & ~Channel.All);
            }
            Assert.Equal(Channel.Land, ConsequenceKind.ChannelOf(ConsequenceKind.FloodLand));
            Assert.Equal(Channel.People, ConsequenceKind.ChannelOf(ConsequenceKind.HealthLoss));
            Assert.Equal(Channel.Household, ConsequenceKind.ChannelOf(ConsequenceKind.Adoption));
        }

        [Fact]
        public void ConsequenceLog_SerializationRoundTrips_AndRejectsCorruption()
        {
            ConsequenceLog log = new ConsequenceLog();
            log.Add(1, ConsequenceKind.FloodLand, 9, 2);
            log.Add(1, ConsequenceKind.FloodHouseholds, 3, 1);
            log.Add(4, ConsequenceKind.DeathLabor, 1000, 7);
            byte[] bytes = Write(log, 4);
            ConsequenceLog copy = new ConsequenceLog();
            Read(copy, bytes, 4);
            Assert.Equal(log.Count, copy.Count);
            Assert.Equal(bytes, Write(copy, 4));
            Assert.Throws<InvalidDataException>(() => Read(new ConsequenceLog(), bytes, 3));
            byte[] negative = (byte[])bytes.Clone();
            negative[0] = 0xFF; negative[1] = 0xFF; negative[2] = 0xFF; negative[3] = 0xFF;
            Assert.Throws<InvalidDataException>(() => Read(new ConsequenceLog(), negative, 4));
            byte[] wrongChannel = (byte[])bytes.Clone();
            wrongChannel[8] = 4;
            Assert.Throws<InvalidDataException>(() => Read(new ConsequenceLog(), wrongChannel, 4));
            ConsequenceLog five = new ConsequenceLog();
            for (int i = 0; i < 4; i++) five.Add(2, i, 1, 0);
            byte[] fiveBytes = Write(five, 2);
            // 把第 5 条伪造成同一事件：计数改 5 并追加一条
            using (MemoryStream ms = new MemoryStream())
            {
                using (BinaryWriter w = new BinaryWriter(ms, System.Text.Encoding.UTF8, true))
                {
                    w.Write(5);
                    for (int i = 0; i < 5; i++) { w.Write(2); w.Write(ConsequenceKind.ChannelOf(i % 4)); w.Write(i % 4); w.Write(1); w.Write(0); }
                }
                Assert.Throws<InvalidDataException>(() => Read(new ConsequenceLog(), ms.ToArray(), 2));
            }
            Assert.NotNull(fiveBytes);
        }

        private static byte[] Write(ConsequenceLog log, int events)
        {
            using (MemoryStream ms = new MemoryStream())
            {
                using (BinaryWriter w = new BinaryWriter(ms, System.Text.Encoding.UTF8, true)) { log.Serialize(new BinarySerializer(w), events); }
                return ms.ToArray();
            }
        }

        private static void Read(ConsequenceLog log, byte[] bytes, int events)
        {
            using (MemoryStream ms = new MemoryStream(bytes, false))
            using (BinaryReader r = new BinaryReader(ms)) { log.Serialize(new BinarySerializer(r), events); }
        }

        [Fact]
        public void KnowledgeSet_KeepsKeysSorted_AndAccumulatesBits()
        {
            KnowledgeSet set = new KnowledgeSet();
            set.Set(9, 1);
            set.Set(3, 1);
            set.Set(9, 2);
            set.Set(5, 2);
            Assert.Equal(3, set.Count);
            Assert.Equal(3, set.Get(9));
            Assert.Equal(1, set.Get(3));
            Assert.Equal(0, set.Get(4));
            using (MemoryStream ms = new MemoryStream())
            {
                using (BinaryWriter w = new BinaryWriter(ms, System.Text.Encoding.UTF8, true)) { set.Serialize(new BinarySerializer(w), 20, 3); }
                KnowledgeSet copy = new KnowledgeSet();
                using (MemoryStream rs = new MemoryStream(ms.ToArray(), false))
                using (BinaryReader r = new BinaryReader(rs)) { copy.Serialize(new BinarySerializer(r), 20, 3); }
                Assert.Equal(3, copy.Get(9));
                Assert.Equal(2, copy.Get(5));
                using (MemoryStream rs = new MemoryStream(ms.ToArray(), false))
                using (BinaryReader r = new BinaryReader(rs)) { Assert.Throws<InvalidDataException>(() => new KnowledgeSet().Serialize(new BinarySerializer(r), 8, 3)); }
            }
        }

        // ---------- 人口模型的预留位 ----------

        [Fact]
        public void PopulationReserve_ZeroIsLegacy_AndReserveKeepsTheInitialPeopleIdentical()
        {
            PopulationParams p = PopulationFixture.Params();
            PopulationModel legacy = new PopulationModel(7UL, p);
            PopulationModel zero = new PopulationModel(7UL, p, 0);
            Assert.Equal(legacy.Digest(), zero.Digest());
            Assert.Equal(legacy.PersonCount, legacy.BornCount);
            PopulationModel reserved = new PopulationModel(7UL, p, 5);
            Assert.Equal(legacy.PersonCount, reserved.BornCount);
            Assert.Equal(legacy.PersonCount + 5, reserved.PersonCount);
            Assert.Equal(5, reserved.ReservedSlots);
            Assert.Equal(legacy.AliveCount, reserved.AliveCount);
            for (int id = 1; id <= legacy.PersonCount; id++)
            {
                Assert.Equal(legacy.AgeDays(id), reserved.AgeDays(id));
                Assert.Equal(legacy.Health(id), reserved.Health(id));
                Assert.Equal(legacy.HouseholdOf(id), reserved.HouseholdOf(id));
                for (int k = 0; k < legacy.SkillCount; k++) Assert.Equal(legacy.Skill(id, k), reserved.Skill(id, k));
            }
            for (int id = legacy.PersonCount + 1; id <= reserved.PersonCount; id++) Assert.False(reserved.IsAlive(id));
        }

        [Fact]
        public void EventLog_PlainLogRejectsLifecycleTypes_ExtendedLogAcceptsThem()
        {
            EventLog plain = new EventLog(1UL, 10, 3);
            EventLog extended = new EventLog(1UL, 10, 3, true);
            for (int type = 0; type < EventType.MaxTypes; type++)
            {
                if (type < 4) Assert.True(plain.Append(400, type, 1, new int[] { 1 }, 0, 100) > 0);
                else Assert.Throws<ArgumentException>(() => plain.Append(400, type, 1, new int[] { 1 }, 0, 100));
                Assert.True(extended.Append(400, type, 1, new int[] { 1 }, 0, 100) > 0);
            }
            Assert.Throws<ArgumentException>(() => extended.Append(400, EventType.MaxTypes, 1, new int[] { 1 }, 0, 100));
            Assert.Equal(0, extended.ChannelsOf(1));
            extended.SetChannels(1, 5);
            Assert.Equal(5, extended.ChannelsOf(1));
        }

        // ---------- 出生 ----------

        [Fact]
        public void Birth_IsDeterministic_UsesReserveSlots_LinksParentsAndWritesConsequencesAndMemories()
        {
            S7Rig r = S7Rig.Create(5UL, Certain, HealthFixture.NoRisk(), 0);
            int initial = r.Pop.BornCount;
            r.Days(3);
            Assert.True(r.Life.BirthsTotal > 0, "测试前提：应该发生过出生");
            Assert.Equal(initial + r.Life.BirthsTotal, r.Pop.BornCount);
            int baby = initial + 1;
            Assert.True(r.Pop.IsAlive(baby));
            Assert.Equal(AgeBand.Child, r.Needs.Band(baby));
            int e = r.Life.BirthEvent(baby);
            Assert.True(e > 0);
            Assert.Equal(EventType.Birth, r.Records.Log.TypeOf(e));
            Assert.Equal(baby, r.Records.Log.ParticipantAt(e, 0));
            int household = r.Pop.HouseholdOf(baby);
            Assert.Equal(household, r.Records.Log.LocationOf(e));
            int p1 = r.Records.Log.ParticipantAt(e, 1);
            int p2 = r.Records.Log.ParticipantAt(e, 2);
            Assert.Equal(household, r.Pop.HouseholdOf(p1));
            Assert.Equal(household, r.Pop.HouseholdOf(p2));
            Assert.NotEqual(p1, p2);
            Assert.Equal(EventLog.KeyFor(5UL, e, EventType.Birth), r.Records.Log.KeyOf(e));
            Assert.Equal(Channel.People | Channel.Household, Mask(r, e));
            int first = r.Life.Consequences.FirstIndexOf(e);
            Assert.Equal(2, r.Life.Consequences.CountOf(e));
            Assert.Equal(ConsequenceKind.NewDependent, r.Life.Consequences.KindAt(first));
            Assert.Equal(baby, r.Life.Consequences.TargetAt(first));
            Assert.Equal(ConsequenceKind.BirthDependency, r.Life.Consequences.KindAt(first + 1));
            Assert.Equal(household, r.Life.Consequences.TargetAt(first + 1));
            Assert.True(r.Life.BirthsOf(household) >= 1);
            bool remembered = false;
            for (int i = 0; i < r.Records.Memory.Count(p1); i++) { if (r.Records.Memory.EventAt(p1, i) == e && r.Records.Memory.SourceAt(p1, i) == MemorySource.Firsthand) remembered = true; }
            Assert.True(remembered, "父母应有这次出生的亲历记忆");
            S7Rig again = S7Rig.Create(5UL, Certain, HealthFixture.NoRisk(), 0);
            again.Days(3);
            Assert.Equal(r.Life.Digest(), again.Life.Digest());
            Assert.Equal(r.Records.Digest(), again.Records.Digest());
        }

        [Fact]
        public void Birth_NeverExceedsTheReserveOrTheSpacing_ButIgnoresTheHouseholdCap()
        {
            S7Rig full = S7Rig.Create(5UL, Certain, HealthFixture.NoRisk(), 0);
            full.Days(80);
            Assert.Equal(full.Params.ReserveSlots, full.Life.BirthsTotal);
            Assert.Equal(full.Pop.PersonCount, full.Pop.BornCount);

            S7Rig spaced = S7Rig.Create(5UL, delegate (LifecycleParams p) { Certain(p); p.BirthSpacingDays = 1000; }, HealthFixture.NoRisk(), 0);
            spaced.Days(60);
            // K3：生育间隔按母亲计（一户可以有多对伴侣）：每个母亲在间隔内最多一个孩子
            for (int mother = 1; mother <= spaced.Pop.PersonCount; mother++)
                Assert.True(spaced.Kin.BiologicalChildren(mother).Length <= 1 || spaced.Kin.SexOf(mother) != BiologicalSex.Female, "间隔未到不应再出生: 母亲 " + mother);
            Assert.True(spaced.Life.BirthsTotal > 0);

            // K3（DD-013）：家户人数上限不再阻止出生（住房压力由住宅容量 → 超员表达）
            S7Rig capped = S7Rig.Create(5UL, delegate (LifecycleParams p) { Certain(p); p.HouseholdMax = 2; }, HealthFixture.NoRisk(), 0);
            capped.Days(30);
            Assert.True(capped.Life.BirthsTotal > 0);

            S7Rig none = S7Rig.Create(5UL, delegate (LifecycleParams p) { Certain(p); p.BirthChance10k = 0; }, HealthFixture.NoRisk(), 0);
            none.Days(60);
            Assert.Equal(0, none.Life.BirthsTotal);
        }

        [Fact]
        public void Birth_NeedsTwoFertileAdults_AndHardshipLowersTheChance()
        {
            S7Rig nobody = S7Rig.Create(5UL, delegate (LifecycleParams p) { Certain(p); p.FertileMinYears = 60; p.FertileMaxYears = 60; }, HealthFixture.NoRisk(), 0,
                delegate (PopulationParams pp) { pp.AgeMinYears = 0; pp.AgeMaxYears = 10; });
            nobody.Days(30);
            Assert.Equal(0, nobody.Life.BirthsTotal);

        }

        [Fact]
        public void Birth_IsSuppressedByHardship()
        {
            bool found = false;
            for (ulong seed = 1; seed <= 40 && !found; seed++)
            {
                Action<LifecycleParams> tweak = delegate (LifecycleParams p)
                {
                    Certain(p);
                    p.BirthSpacingDays = 5;
                    p.BirthHardshipCut = 1000;
                    p.HardshipDecay = 0;
                    p.HardshipFlood = 1000;
                };
                S7Rig control = S7Rig.Create(seed, tweak, HealthFixture.NoRisk(), 90);
                if (control.Water.WetCells == 0) continue;
                int owner = S7Rig.ExposedHousehold; // ADR-0045：住所被淹的家户
                control.Days(10);
                if (control.Life.BirthsOf(owner) == 0) continue;
                S7Rig flooded = S7Rig.Create(seed, tweak, HealthFixture.NoRisk(), 90);
                bool injected = false;
                flooded.BeforeLife = delegate
                {
                    if (!injected) { injected = true; flooded.Records.Log.Append(flooded.GlobalDay, EventType.Flood, 1, new int[0], 0, 500); }
                };
                flooded.Days(10);
                Assert.Equal(1000, flooded.Life.Hardship(owner));
                Assert.Equal(0, flooded.Life.BirthsOf(owner));
                found = true;
            }
            Assert.True(found, "在 40 个种子里应至少有一个种子的田主家户有生育资格且附近有积水");
        }

        // ---------- 年龄段变化 ----------

        [Fact]
        public void AgingTransition_HappensOncePerBandChange_WithEventAndConsequences()
        {
            int childMax = NeedsFixture.Params().ChildMaxYears;
            S7Rig r = S7Rig.Create(4UL, delegate (LifecycleParams p) { p.BirthChance10k = 0; }, HealthFixture.NoRisk(), 0,
                delegate (PopulationParams pp) { pp.AgeMinYears = childMax - 1; pp.AgeMaxYears = childMax - 1; });
            int people = r.Pop.BornCount;
            for (int id = 1; id <= people; id++) Assert.Equal(AgeBand.Child, r.Life.BandOf(id));
            r.Days(365);
            Assert.Equal(people, r.Life.Transitions);
            int events = 0;
            for (int id = 1; id <= r.Records.Log.Count; id++)
            {
                if (r.Records.Log.TypeOf(id) != EventType.AgeTransition) continue;
                events++;
                int person = r.Records.Log.ParticipantAt(id, 0);
                Assert.Equal(AgeBand.Worker, r.Life.BandOf(person));
                Assert.Equal(Channel.People | Channel.Household, Mask(r, id));
                int first = r.Life.Consequences.FirstIndexOf(id);
                Assert.Equal(ConsequenceKind.AgeLabor, r.Life.Consequences.KindAt(first));
                Assert.Equal(r.Params.WorkerLabor, r.Life.Consequences.MagnitudeAt(first));
                Assert.Equal(ConsequenceKind.AgeDependency, r.Life.Consequences.KindAt(first + 1));
                Assert.Equal(0, r.Records.Log.ParentOf(id));
            }
            Assert.Equal(people, events);
            r.Days(120);
            Assert.Equal(people, r.Life.Transitions);
        }

        // ---------- 死亡与死因链 ----------

        [Fact]
        public void Death_RecordsAnAgeCauseChain_Persistently()
        {
            S7Rig r = S7Rig.Create(6UL, delegate (LifecycleParams p) { AllDie(p); p.BirthChance10k = 0; }, HealthFixture.NoRisk(), 0);
            int people = r.Pop.BornCount;
            r.StepDay();
            Assert.Equal(people, r.Life.DeathsTotal);
            Assert.Equal(0, r.Pop.AliveCount);
            for (int id = 1; id <= people; id++)
            {
                Assert.False(r.Pop.IsAlive(id));
                Assert.Equal(PopulationModel.NoJob, r.Pop.JobOf(id));
                Assert.Equal(1, r.Life.CauseCount(id));
                Assert.Equal(Cause.Age, r.Life.CauseAt(id, 0));
                Assert.Equal((r.Pop.AgeDays(id) / 360 + 1) * 100000, r.Life.CauseMagnitudeAt(id, 0));
                int e = r.Life.DeathEvent(id);
                Assert.True(e > 0);
                Assert.Equal(EventType.Death, r.Records.Log.TypeOf(e));
                Assert.Equal(id, r.Records.Log.ParticipantAt(e, 0));
                Assert.Equal(r.GlobalDay, r.Records.Log.DayOf(e));
                Assert.Equal(r.Params.DeathSeverity, r.Records.Log.SeverityOf(e));
                Assert.Equal(r.GlobalDay, r.Life.DeathDay(id));
            }
            byte[] saved = r.Save();
            ulong digest = r.Life.Digest();
            S7Rig clone = S7Rig.Create(6UL, delegate (LifecycleParams p) { AllDie(p); p.BirthChance10k = 0; }, HealthFixture.NoRisk(), 0);
            clone.Days(1);
            Assert.Equal(digest, clone.Life.Digest());
            Assert.Equal(saved, clone.Save());
        }

        [Fact]
        public void Death_FromDisease_HasAnOrderedCauseChain_AndParentsTheOnsetEvent()
        {
            S7Rig r = S7Rig.Create(8UL, DiseaseKills, HealthFixture.Harsh(), 0);
            r.Days(80);
            Assert.True(r.Life.DeathsTotal > 0, "测试前提：恶劣环境下应有人病死");
            int linked = 0;
            for (int id = 1; id <= r.Pop.BornCount; id++)
            {
                if (r.Pop.IsAlive(id)) { Assert.Equal(0, r.Life.CauseCount(id)); continue; }
                int n = r.Life.CauseCount(id);
                Assert.InRange(n, 1, LifecycleModel.CauseSlots);
                Assert.NotEqual(Cause.Age, r.Life.CauseAt(id, 0));
                for (int k = 1; k < n; k++) Assert.True(r.Life.CauseMagnitudeAt(id, k - 1) >= r.Life.CauseMagnitudeAt(id, k), "死因应按贡献从大到小");
                for (int k = 0; k < n; k++) { Assert.True(Cause.IsValid(r.Life.CauseAt(id, k))); Assert.True(r.Life.CauseMagnitudeAt(id, k) > 0); }
                int e = r.Life.DeathEvent(id);
                int parent = r.Records.Log.ParentOf(e);
                if (parent == 0) continue;
                int parentType = r.Records.Log.TypeOf(parent);
                Assert.True(parentType == EventType.IllnessOnset || parentType == EventType.Flood, "死亡的父事件应是发病或洪水");
                Assert.True(parent < e);
                if (parentType == EventType.IllnessOnset)
                {
                    Assert.Equal(id, r.Records.Log.ParticipantAt(parent, 0));
                    linked++;
                }
            }
            Assert.True(linked > 0, "测试前提：至少有一例死亡链接到发病事件");
        }

        [Fact]
        public void Death_DuringAFlood_AddsTheEnvironmentalCause()
        {
            S7Rig r = S7Rig.Create(8UL, DiseaseKills, HealthFixture.Harsh(), 0);
            r.Env = new HealthDayEnv(200, 0, 600, 600);
            r.Days(60);
            Assert.True(r.Records.OpenFlood != 0 || r.Life.DeathsTotal > 0, "测试前提：洪水应被记录或有人死亡");
            int withFlood = 0;
            for (int id = 1; id <= r.Pop.BornCount; id++)
            {
                for (int k = 0; k < r.Life.CauseCount(id); k++) { if (r.Life.CauseAt(id, k) == Cause.Flood) withFlood++; }
            }
            Assert.True(withFlood > 0, "洪水期间的病死应带有洪水（环境）死因");
        }

        [Fact]
        public void Death_WritesLaborAndDependencyConsequences_AndFirsthandMemoriesForTheHousehold()
        {
            S7Rig r = S7Rig.Create(6UL, delegate (LifecycleParams p) { AllDie(p); p.BirthChance10k = 0; }, HealthFixture.NoRisk(), 0);
            r.StepDay();
            int withKin = 0;
            for (int e = 1; e <= r.Records.Log.Count; e++)
            {
                if (r.Records.Log.TypeOf(e) != EventType.Death) continue;
                int person = r.Records.Log.ParticipantAt(e, 0);
                int household = r.Pop.HouseholdOf(person);
                Assert.Equal(household, r.Records.Log.LocationOf(e));
                Assert.Equal(Channel.People | Channel.Household, Mask(r, e));
                int first = r.Life.Consequences.FirstIndexOf(e);
                Assert.Equal(2, r.Life.Consequences.CountOf(e));
                Assert.Equal(ConsequenceKind.DeathLabor, r.Life.Consequences.KindAt(first));
                Assert.Equal(r.Life.LaborShare(r.Needs.Band(person)), r.Life.Consequences.MagnitudeAt(first));
                Assert.Equal(person, r.Life.Consequences.TargetAt(first));
                Assert.Equal(ConsequenceKind.DependencyChange, r.Life.Consequences.KindAt(first + 1));
                Assert.Equal(household, r.Life.Consequences.TargetAt(first + 1));
                Assert.True(r.Life.BereavedOf(household) >= 1);
                if (r.Records.Log.ParticipantCount(e) < 2) continue;
                int kin = r.Records.Log.ParticipantAt(e, 1);
                bool remembered = false;
                for (int i = 0; i < r.Records.Memory.Count(kin); i++)
                {
                    if (r.Records.Memory.EventAt(kin, i) != e) continue;
                    remembered = true;
                    Assert.Equal(MemorySource.Firsthand, r.Records.Memory.SourceAt(kin, i));
                    Assert.Equal(household, r.Records.Memory.LocationAt(kin, i));
                }
                Assert.True(remembered, "同家户的在世者应有死亡的亲历记忆");
                withKin++;
            }
            Assert.True(withKin > 0, "测试前提：至少有一个家户在同一天有多人，先死者有亲属见证");
        }

        // ---------- 家户变化：孤儿收养 ----------

        [Fact]
        public void Orphans_AreAdoptedByAHouseholdWithAWorker_WithEventParentAndConsequence()
        {
            int childMax = NeedsFixture.Params().ChildMaxYears;
            bool found = false;
            for (ulong seed = 1; seed <= 80 && !found; seed++)
            {
                S7Rig r = S7Rig.Create(seed, delegate (LifecycleParams p)
                {
                    p.AgeStartYears = childMax;
                    p.AgeHazard = 3000;
                    p.BirthChance10k = 0;
                }, HealthFixture.NoRisk(), 0);
                int people = r.Pop.BornCount;
                int[] before = new int[people + 1];
                for (int id = 1; id <= people; id++) before[id] = r.Pop.HouseholdOf(id);
                r.StepDay();
                if (r.Life.Adoptions == 0) continue;
                found = true;
                int events = 0;
                for (int e = 1; e <= r.Records.Log.Count; e++)
                {
                    if (r.Records.Log.TypeOf(e) != EventType.HouseholdChange) continue;
                    events++;
                    int child = r.Records.Log.ParticipantAt(e, 0);
                    int target = r.Records.Log.LocationOf(e);
                    Assert.True(r.Pop.IsAlive(child));
                    Assert.Equal(AgeBand.Child, r.Needs.Band(child));
                    Assert.Equal(target, r.Pop.HouseholdOf(child));
                    Assert.NotEqual(before[child], target);
                    int parent = r.Records.Log.ParentOf(e);
                    Assert.True(parent == 0 || r.Records.Log.TypeOf(parent) == EventType.Death);
                    bool hasWorker = false;
                    for (int i = 0; i < r.Pop.HouseholdMemberCount(target); i++)
                    {
                        int m = r.Pop.HouseholdMemberAt(target, i);
                        if (r.Pop.IsAlive(m) && r.Needs.Band(m) == AgeBand.Worker) hasWorker = true;
                    }
                    Assert.True(hasWorker, "收养家户应有在世的劳动年龄者");
                    int first = r.Life.Consequences.FirstIndexOf(e);
                    Assert.Equal(ConsequenceKind.Adoption, r.Life.Consequences.KindAt(first));
                    Assert.Equal(target, r.Life.Consequences.TargetAt(first));
                    Assert.Equal(Channel.Household, Mask(r, e));
                    Assert.True(r.Life.LastEventOf(target) > 0);
                }
                Assert.True(events > 0);
                // 没有被收养的孤儿家户（没有人可收养时）只计入等待
                Assert.True(r.Life.OrphansWaiting >= 0);
            }
            Assert.True(found, "在 80 个种子里应至少有一个出现孤儿收养");
        }

        [Fact]
        public void Orphans_WaitWhenNoHouseholdCanAdopt_AndAdoptionCanBeSwitchedOff()
        {
            int childMax = NeedsFixture.Params().ChildMaxYears;
            S7Rig nobody = S7Rig.Create(3UL, delegate (LifecycleParams p) { p.AgeStartYears = childMax; p.AgeHazard = 100000; p.BirthChance10k = 0; }, HealthFixture.NoRisk(), 0);
            nobody.StepDay();
            Assert.Equal(0, nobody.Life.Adoptions);
            int children = 0;
            for (int id = 1; id <= nobody.Pop.BornCount; id++) { if (nobody.Pop.IsAlive(id)) children++; }
            Assert.True(children > 0, "测试前提：有孩子活着");
            Assert.True(nobody.Life.OrphansWaiting > 0);

            for (ulong seed = 1; seed <= 20; seed++)
            {
                S7Rig off = S7Rig.Create(seed, delegate (LifecycleParams p) { p.AgeStartYears = childMax; p.AgeHazard = 3000; p.OrphanAdoption = 0; p.BirthChance10k = 0; }, HealthFixture.NoRisk(), 0);
                off.Days(5);
                Assert.Equal(0, off.Life.Adoptions);
            }
        }

        [Fact]
        public void Dependency_CountsChildrenAndElderlyPerWorker()
        {
            S7Rig r = S7Rig.Create(2UL, delegate (LifecycleParams p) { p.BirthChance10k = 0; }, HealthFixture.NoRisk(), 0);
            for (int h = 1; h <= r.Pop.HouseholdCount; h++)
            {
                int dependents = 0;
                int workers = 0;
                for (int i = 0; i < r.Pop.HouseholdMemberCount(h); i++)
                {
                    int id = r.Pop.HouseholdMemberAt(h, i);
                    if (!r.Pop.IsAlive(id)) continue;
                    if (r.Needs.Band(id) == AgeBand.Worker) workers++; else dependents++;
                }
                Assert.Equal(dependents * 1000 / Math.Max(1, workers), r.Life.Dependency(h));
            }
        }

        // ---------- 洪水、疾病暴发 ----------

        [Fact]
        public void Flood_DamagesWetLand_AndAffectsOnlyHouseholdsWhoseHomesAreFlooded()
        {
            S7Rig r = S7Rig.Create(3UL, delegate (LifecycleParams p) { p.BirthChance10k = 0; }, HealthFixture.NoRisk(), 90);
            Assert.True(r.Water.WetCells > 0, "测试前提：大雨后应有积水格");
            int wetBefore = r.Water.WetCells;
            int floodEvent = 0;
            r.BeforeLife = delegate
            {
                if (floodEvent == 0) floodEvent = r.Records.Log.Append(r.GlobalDay, EventType.Flood, 1, new int[0], 0, 500);
            };
            r.StepDay();
            Assert.True(floodEvent > 0);
            Assert.Equal(1, r.Life.FloodsProcessed);
            // ADR-0045：田归聚落；被淹的田 0 只计入 FloodLand（聚落层面），受灾家户只来自住所被淹（测试台把家户 1 的住所放在积水格）
            Assert.Equal(AgricultureModel.SettlementId, r.Agri.OwnerOf(0));
            int owner = S7Rig.ExposedHousehold;
            Assert.True(r.Water.DepthMm(r.Space.HomeCell(owner)) > 0);
            int cell = r.Agri.CellOf(0);
            Assert.True(r.Water.DepthMm(cell) > 0);
            for (int h = 1; h <= r.Pop.HouseholdCount; h++)
                if (r.Water.DepthMm(r.Space.HomeCell(h)) <= 0) Assert.Equal(0, r.Life.FloodHitsOf(h));
            Assert.Equal(r.Params.LandDamage, r.Life.LandDamage(cell));
            Assert.Equal(1, r.Life.FloodHitsOf(owner));
            Assert.Equal(r.Params.HardshipFlood, r.Life.Hardship(owner));
            Assert.Equal(floodEvent, r.Life.LastEventOf(owner));
            Assert.Equal(Channel.Land | Channel.Household, Mask(r, floodEvent));
            int first = r.Life.Consequences.FirstIndexOf(floodEvent);
            Assert.Equal(2, r.Life.Consequences.CountOf(floodEvent));
            Assert.Equal(ConsequenceKind.FloodLand, r.Life.Consequences.KindAt(first));
            Assert.True(r.Life.Consequences.MagnitudeAt(first) >= 1);
            Assert.Equal(ConsequenceKind.FloodHouseholds, r.Life.Consequences.KindAt(first + 1));
            Assert.True(r.Life.Consequences.MagnitudeAt(first + 1) >= 1);
            Assert.True(wetBefore >= 1);
            // 没有积水的格子没有损伤；同一场洪水不会被处理两次
            for (int c = 0; c < r.Water.CellCount; c++) { if (r.Water.DepthMm(c) <= 0) Assert.Equal(0, r.Life.LandDamage(c)); }
            r.BeforeLife = null;
            r.Days(3);
            Assert.Equal(1, r.Life.FloodsProcessed);
            Assert.Equal(1, r.Life.FloodHitsOf(owner));
            Assert.True(r.Life.Hardship(owner) < r.Params.HardshipFlood, "困境应逐日衰减");
            // 持久：存读往返相同
            byte[] saved = r.Save();
            ulong digest = r.Life.Digest();
            r.Load(saved);
            Assert.Equal(digest, r.Life.Digest());
        }

        [Fact]
        public void Flood_DamageAccumulatesAndStopsAtTheCap()
        {
            S7Rig r = S7Rig.Create(3UL, delegate (LifecycleParams p) { p.BirthChance10k = 0; p.LandDamage = 400; }, HealthFixture.NoRisk(), 90);
            Assert.True(r.Water.WetCells > 0, "测试前提：大雨后应有积水格");
            int cell = r.Agri.CellOf(0);
            for (int i = 0; i < 4; i++)
            {
                r.BeforeLife = delegate { r.Records.Log.Append(r.GlobalDay, EventType.Flood, 1, new int[0], 0, 500); };
                r.StepDay();
            }
            Assert.Equal(1000, r.Life.LandDamage(cell));
            Assert.Equal(4, r.Life.FloodsProcessed);
        }

        [Fact]
        public void Outbreak_WritesHealthLaborAndHouseholdConsequences_AndLinksTheFirstOnset()
        {
            S7Rig r = S7Rig.Create(8UL, delegate (LifecycleParams p) { p.OutbreakMinOnsets = 2; p.BirthChance10k = 0; p.AgeHazard = 0; }, HealthFixture.Harsh(), 0);
            r.Days(40);
            Assert.True(r.Life.Outbreaks > 0, "测试前提：恶劣环境下应出现疾病暴发");
            int e = FirstOfType(r, EventType.Outbreak, 1);
            Assert.True(e > 0);
            int parent = r.Records.Log.ParentOf(e);
            Assert.Equal(EventType.IllnessOnset, r.Records.Log.TypeOf(parent));
            Assert.True(parent < e);
            Assert.Equal(r.Records.Log.DayOf(parent), r.Records.Log.DayOf(e));
            Assert.Equal(Channel.People | Channel.Household, Mask(r, e));
            int first = r.Life.Consequences.FirstIndexOf(e);
            Assert.Equal(3, r.Life.Consequences.CountOf(e));
            Assert.Equal(ConsequenceKind.HealthLoss, r.Life.Consequences.KindAt(first));
            Assert.True(r.Life.Consequences.MagnitudeAt(first) > 0);
            Assert.Equal(ConsequenceKind.LaborLoss, r.Life.Consequences.KindAt(first + 1));
            Assert.Equal(ConsequenceKind.OutbreakHouseholds, r.Life.Consequences.KindAt(first + 2));
            Assert.True(r.Life.Consequences.MagnitudeAt(first + 2) >= 1);
            int person = r.Records.Log.ParticipantAt(e, 0);
            int household = r.Pop.HouseholdOf(person);
            Assert.True(r.Life.LastEventOf(household) > 0);
            bool remembered = false;
            for (int i = 0; i < r.Records.Memory.Count(person); i++) { if (r.Records.Memory.EventAt(person, i) == e) remembered = true; }
            Assert.True(remembered || !r.Pop.IsAlive(person), "在世的参与者应有暴发的亲历记忆");
        }

        // ---------- 技能与教育的持久历史 ----------

        [Fact]
        public void SkillMilestones_InitialSkillsProduceNoEvents()
        {
            S7Rig r = S7Rig.Create(9UL, delegate (LifecycleParams p) { p.MilestoneStep = 10; p.BirthChance10k = 0; p.AgeHazard = 0; }, HealthFixture.NoRisk(), 0);
            // 模型层没有教育系统：直接用人口里已有的技能与初始里程碑，初始人口不产生事件
            r.Days(5);
            Assert.Equal(0, FirstOfType(r, EventType.SkillGrowth, 1));
            for (int id = 1; id <= r.Pop.BornCount; id++) Assert.Equal(0, r.Life.SkillHistoryCount(id));
        }

        // ---------- 记忆只引用事件 ----------

        [Fact]
        public void Memories_ReferenceEventIdsOnly_AndMatchTheEventLocation()
        {
            S7Rig r = S7Rig.Create(6UL, delegate (LifecycleParams p) { AllDie(p); p.BirthChance10k = 0; }, HealthFixture.NoRisk(), 0);
            r.StepDay();
            int checkedMemories = 0;
            for (int id = 1; id <= r.Pop.PersonCount; id++)
            {
                for (int i = 0; i < r.Records.Memory.Count(id); i++)
                {
                    int e = r.Records.Memory.EventAt(id, i);
                    Assert.True(r.Records.Log.Exists(e));
                    if (r.Records.Log.TypeOf(e) != EventType.Death) continue;
                    Assert.Equal(r.Records.Log.LocationOf(e), r.Records.Memory.LocationAt(id, i));
                    checkedMemories++;
                }
            }
            Assert.True(checkedMemories > 0);
        }

        // ---------- 存档 ----------

        [Fact]
        public void Serialization_RoundTripsAMidRunState_AndRejectsTheWrongWorld()
        {
            S7Rig r = S7Rig.Create(8UL, delegate (LifecycleParams p) { S7Fixture.Lively(p); }, HealthFixture.Harsh(), 0);
            r.Days(120);
            Assert.True(r.Life.BirthsTotal + r.Life.DeathsTotal > 0);
            byte[] saved = r.Save();
            ulong digest = r.Life.Digest();
            S7Rig same = S7Rig.Create(8UL, delegate (LifecycleParams p) { S7Fixture.Lively(p); }, HealthFixture.Harsh(), 0);
            // 另一份相同世界推进到同一天，再读档应不变
            same.Days(120);
            same.Load(saved);
            Assert.Equal(digest, same.Life.Digest());
            Assert.Equal(saved, same.Save());
            // 读档后继续与不间断一致
            r.Days(60);
            same.Days(60);
            Assert.Equal(r.Life.Digest(), same.Life.Digest());
            Assert.Equal(r.Records.Digest(), same.Records.Digest());
            // 另一个未推进的世界：事件日志短于存档里的引用，读档被拒绝
            S7Rig fresh = S7Rig.Create(8UL, delegate (LifecycleParams p) { S7Fixture.Lively(p); }, HealthFixture.Harsh(), 0);
            Assert.Throws<InvalidDataException>(() => fresh.Load(saved));
        }
    }
}
