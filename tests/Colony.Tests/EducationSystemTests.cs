using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using Colony.Core.Agriculture;
using Colony.Core.Education;
using Colony.Core.Health;
using Colony.Core.Kernel;
using Colony.Core.Needs;
using Colony.Core.Population;
using Colony.Core.Spatial;
using Colony.Core.Storage;
using Colony.Core.Workforce;
using Colony.Core.Workshop;
using Colony.Core.World;
using Colony.IO;
using Xunit;

namespace Colony.Tests
{
    /// <summary>教育系统接进完整十二系统链路：顺序、命令、TicksPerDay 无关、确定性、存读续、回放、参数/组成不一致、存档损坏、视图隔离、长期稳定。</summary>
    public class EducationSystemTests
    {
        private static Simulation Make(ulong seed, int tpd, Action<EducationParams> education)
        {
            return S6Fixture.Make(seed, tpd, education, null);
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
                using (GZipStream gzip = new GZipStream(output, CompressionLevel.Optimal, true)) { gzip.Write(payload, 0, payload.Length); }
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

        private static byte[] Poke4(byte[] payload, int offset, int value)
        {
            byte[] bad = (byte[])payload.Clone();
            bad[offset] = (byte)value;
            bad[offset + 1] = (byte)(value >> 8);
            bad[offset + 2] = (byte)(value >> 16);
            bad[offset + 3] = (byte)(value >> 24);
            return bad;
        }

        private static void AssertSame(Simulation expected, Simulation actual, string tag)
        {
            string diff = NeedsFixture.Diff(S6Fixture.Flatten(expected), S6Fixture.Flatten(actual));
            Assert.True(diff == null, tag + " 状态不同：" + diff);
            Assert.Equal(S6Fixture.Oracle(expected).Digest(), S6Fixture.Oracle(actual).Digest());
            Assert.Equal(S5Fixture.WorkforceOracle(expected).Digest(), S5Fixture.WorkforceOracle(actual).Digest());
            Assert.Equal(S5Fixture.StorageOracle(expected).Digest(), S5Fixture.StorageOracle(actual).Digest());
            Assert.Equal(expected.StateHash(), actual.StateHash());
        }

        private static void CheckLedger(StorageOracleView s)
        {
            for (int k = 0; k < ResourceKind.ExtendedCount; k++)
            {
                Assert.True(s.Stock(k) >= 0, "库存为负: " + k);
                Assert.Equal(s.Initial(k) + s.Produced(k) - s.Consumed(k), s.Stock(k));
                long sum = 0;
                for (int c = 0; c < s.ContainerCount; c++) sum += s.ContainerStock(c, k);
                Assert.Equal(s.Stock(k), sum);
            }
            for (int c = 0; c < s.ContainerCount; c++) Assert.InRange(s.ContainerUsed(c), 0, s.ContainerCapacity(c));
        }

        // ---------- 装配 ----------

        [Fact]
        public void Signature_PutsEducationLast_AndEarlierChainsAreUnchanged()
        {
            Assert.Equal("climate|water|land|population|spatial|needs|health|agriculture|storage|workshop|workforce|education", S6Fixture.Build(1UL, 4).SystemSignature());
            Assert.Equal("climate|water|land|population|spatial|needs|health|agriculture|storage|workshop|workforce", S51Fixture.Build(1UL, 4).SystemSignature());
            Assert.Equal("climate|water|land|population|needs|health|agriculture|storage|workshop|workforce", S5Fixture.Build(1UL, 4).SystemSignature());
        }

        [Fact]
        public void EducationAttachedBeforeTheWorkforce_IsRejected()
        {
            ParamFiles files = FixtureData.Params();
            TerrainData terrain = TerrainGen.Generate(1UL, files.ToWorldParams());
            ClimateSystem climate = new ClimateSystem(files.ToClimateParams());
            WaterSystem water = new WaterSystem(files.ToWaterParams(), terrain, climate);
            LandSystem land = new LandSystem(files.ToLandParams(), terrain, climate, water);
            PopulationSystem pop = new PopulationSystem(PopulationFixture.Params());
            SpatialSystem spatial = new SpatialSystem(S51Fixture.Spatial(), terrain, pop);
            NeedsSystem needs = new NeedsSystem(NeedsFixture.Params(), climate, pop);
            HealthSystem health = new HealthSystem(HealthFixture.Params(), climate, water, pop, needs);
            AgricultureSystem agriculture = new AgricultureSystem(AgriFixture.Agri(), terrain, climate, water, land, pop, needs, health, spatial);
            StorageSystem storage = new StorageSystem(S5Fixture.Storage(), agriculture, spatial);
            WorkforceParams wp = S5Fixture.Workforce();
            WorkshopSystem workshop = new WorkshopSystem(S5Fixture.Workshop(), wp, pop, needs, health, storage, spatial);
            WorkforceSystem work = new WorkforceSystem(wp, pop, needs, health, agriculture, storage, workshop, spatial);
            EducationSystem edu = new EducationSystem(S6Fixture.Education(), pop, needs, work, workshop, spatial);
            List<ISystem> systems = new List<ISystem>();
            systems.Add(climate);
            systems.Add(water);
            systems.Add(land);
            systems.Add(pop);
            systems.Add(spatial);
            systems.Add(needs);
            systems.Add(health);
            systems.Add(agriculture);
            systems.Add(storage);
            systems.Add(workshop);
            systems.Add(edu);
            systems.Add(work);
            Assert.Throws<InvalidOperationException>(() => new Simulation(new SimConfig(), 1UL, systems, new CommandRegistry()));
        }

        // ---------- 命令与视图 ----------

        [Fact]
        public void PolicyCommand_ChangesThePolicy_AndInvalidCommandsAreCountedNotApplied()
        {
            Simulation sim = S6Fixture.Build(13UL, 1);
            EducationOracleView o = S6Fixture.Oracle(sim);
            EducationPlayerView p = S6Fixture.Player(sim);
            Assert.True(o.Enabled);
            sim.Enqueue(new SetEducationPolicyCommand(0, 700, 5, 250));
            sim.Step(1);
            Assert.False(o.Enabled);
            Assert.Equal(700, o.Intensity);
            Assert.Equal(5, o.Priority);
            Assert.Equal(250, o.CapPermille);
            Assert.False(p.Enabled);
            Assert.Equal(700, p.Intensity);
            sim.Enqueue(new SetEducationPolicyCommand(1, 5000, 5, 250));
            sim.Enqueue(new SetEducationPolicyCommand(1, 500, 0, 250));
            sim.Enqueue(new SetEducationPolicyCommand(3, 500, 5, 250));
            sim.Step(1);
            Assert.Equal(3, o.Rejected);
            Assert.False(o.Enabled);
            Assert.Equal(700, o.Intensity);
            sim.Enqueue(new SetEducationPolicyCommand(1, 300, 2, 500));
            sim.Step(2);
            Assert.True(p.Enabled);
            Assert.Equal(300, p.Intensity);
        }

        [Fact]
        public void PolicyOnAndOff_ChangeWhetherAnyoneTeachesAndWhatItCosts()
        {
            Simulation on = S6Fixture.Make(13UL, 1, S6Fixture.Permissive, null);
            Simulation off = S6Fixture.Make(13UL, 1, p => { S6Fixture.Permissive(p); p.PolicyEnabled = 0; }, null);
            on.Step(120);
            off.Step(120);
            EducationOracleView a = S6Fixture.Oracle(on);
            EducationOracleView b = S6Fixture.Oracle(off);
            Assert.True(a.TeacherDays > 0);
            Assert.True(a.LostCapacityPermille > 0);
            Assert.True(a.GainedBy(EducationModel.SourceTeach) > 0);
            Assert.Equal(0, b.TeacherDays);
            Assert.Equal(0, b.LostCapacityPermille);
            Assert.Equal(0, b.GainedBy(EducationModel.SourceTeach));
            Assert.Equal(0, b.GainedBy(EducationModel.SourceApprentice));
            Assert.True(b.GainedBy(EducationModel.SourceWork) > 0);
            Assert.NotEqual(on.StateHash(), off.StateHash());
            // 现有的工作任务与优先级仍由玩家的配额与优先级决定：关掉教育不改变配额
            for (int job = 1; job <= Job.Count; job++)
            {
                Assert.Equal(S5Fixture.WorkforceOracle(off).Quota(job), S5Fixture.WorkforceOracle(on).Quota(job));
                Assert.Equal(S5Fixture.WorkforceOracle(off).Priority(job), S5Fixture.WorkforceOracle(on).Priority(job));
            }
        }

        [Fact]
        public void PriorityCommands_StillDecideTheJobsTeachersMayComeFrom()
        {
            Simulation sim = S6Fixture.Make(13UL, 1, S6Fixture.Permissive, null);
            // 把教育优先级设到最不重要：所有岗位都比教育重要，没有人能被抽去授课
            sim.Enqueue(new SetEducationPolicyCommand(1, 400, 100, 1000));
            sim.Step(60);
            Assert.Equal(0, S6Fixture.Oracle(sim).TeacherDays);
            // 把某个岗位压到比教育更不重要：只有它能出教师
            sim.Enqueue(new SetEducationPolicyCommand(1, 400, 50, 1000));
            sim.Enqueue(new SetPriorityCommand(Job.Crafting, 100));
            sim.Enqueue(new SetQuotaCommand(Job.Crafting, 8));
            sim.Step(120);
            EducationOracleView o = S6Fixture.Oracle(sim);
            Assert.True(o.TeacherDays > 0, "测试前提：手工岗位放开后应该有人授课");
            PopulationOracleView pop = PopulationFixture.Oracle(sim);
            for (int id = 1; id <= pop.PersonCount; id++)
            {
                if (o.TeachingSkill(id) != 0) Assert.Equal(Job.Crafting, pop.JobOf(id));
            }
        }

        [Fact]
        public void PlayerView_ExposesOnlyThePolicyAndCoarseBands_WhileTheOracleExplainsEverything()
        {
            HashSet<string> player = PublicNames(typeof(EducationPlayerView));
            Assert.True(player.SetEquals(new string[] { "Enabled", "Intensity", "Priority", "CapPermille", "TeachingBand", "LearningBand", "BandNone", "BandSome", "BandMany" }),
                "教育玩家视图的公开成员应只有政策与粗略档位: " + string.Join(",", player));
            HashSet<string> oracle = PublicNames(typeof(EducationOracleView));
            foreach (string name in new string[] { "Digest", "Capacity", "TeacherReason", "LearnerReason", "LastGainSource", "DecisionRunnerUp", "DecisionScore", "LostCapacityPermille", "GainedBy", "Progress", "MentorOf" })
                Assert.Contains(name, oracle);
            Simulation sim = S6Fixture.Make(13UL, 1, S6Fixture.Permissive, null);
            sim.Step(80);
            EducationOracleView o = S6Fixture.Oracle(sim);
            EducationPlayerView p = S6Fixture.Player(sim);
            int teachers = o.TeacherCount;
            Assert.Equal(teachers == 0 ? EducationPlayerView.BandNone : (teachers < 3 ? EducationPlayerView.BandSome : EducationPlayerView.BandMany), p.TeachingBand);
            int learners = o.StudentCount + o.ApprenticeCount;
            Assert.Equal(learners == 0 ? EducationPlayerView.BandNone : (learners < 3 ? EducationPlayerView.BandSome : EducationPlayerView.BandMany), p.LearningBand);
        }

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

        // ---------- 与步长无关、确定性 ----------

        [Fact]
        public void TicksPerDay_DoesNotChangeTheDailyOutcome()
        {
            Simulation a = S6Fixture.Make(13UL, 1, S6Fixture.Permissive, null);
            Simulation b = S6Fixture.Make(13UL, 2, S6Fixture.Permissive, null);
            Simulation c = S6Fixture.Make(13UL, 4, S6Fixture.Permissive, null);
            a.Step(60);
            b.Step(60 * 2);
            c.Step(60 * 4);
            string d1 = NeedsFixture.Diff(S6Fixture.Flatten(a), S6Fixture.Flatten(b));
            string d2 = NeedsFixture.Diff(S6Fixture.Flatten(a), S6Fixture.Flatten(c));
            Assert.True(d1 == null, "TicksPerDay 1 与 2 不同：" + d1);
            Assert.True(d2 == null, "TicksPerDay 1 与 4 不同：" + d2);
            Assert.True(S6Fixture.Oracle(a).TeacherDays > 0, "测试前提：应该发生过授课");
        }

        [Fact]
        public void SameSeed_GivesTheSameStateEveryTick_AndDifferentSeedsDiverge()
        {
            Simulation a = S6Fixture.Make(21UL, 4, S6Fixture.Permissive, null);
            Simulation b = S6Fixture.Make(21UL, 4, S6Fixture.Permissive, null);
            for (int i = 0; i < 600; i++)
            {
                a.Step();
                b.Step();
                Assert.True(a.StateHash() == b.StateHash(), "第 " + (i + 1) + " 个 tick 哈希不同");
            }
            AssertSame(a, b, "同种子");
            Simulation other = S6Fixture.Make(22UL, 4, S6Fixture.Permissive, null);
            other.Step(600);
            Assert.NotEqual(a.StateHash(), other.StateHash());
            Assert.NotEqual(S6Fixture.Oracle(a).Digest(), S6Fixture.Oracle(other).Digest());
        }

        [Fact]
        public void EducationParameters_AreAnInputOfTheStateHash()
        {
            Simulation a = S6Fixture.Build(13UL, 4);
            Simulation b = Make(13UL, 4, p => p.TeachProgress = p.TeachProgress + 1);
            Simulation c = Make(13UL, 4, p => p.PolicyEnabled = 0);
            Assert.NotEqual(a.StateHash(), b.StateHash());
            Assert.NotEqual(a.StateHash(), c.StateHash());
            Assert.NotEqual(S51Fixture.Build(13UL, 4).StateHash(), a.StateHash());
        }

        [Fact]
        public void ThreeYears_KeepTheLedgerBalanced_SkillsBounded_AndNeverFalling()
        {
            Simulation sim = S6Fixture.Make(13UL, 1, S6Fixture.Permissive, null);
            PopulationOracleView pop = PopulationFixture.Oracle(sim);
            long previous = S6Fixture.TotalSkill(pop);
            for (int year = 0; year < 3; year++)
            {
                sim.Step(360);
                CheckLedger(S5Fixture.StorageOracle(sim));
                long total = S6Fixture.TotalSkill(pop);
                Assert.True(total >= previous, "全体技能总和不应下降");
                previous = total;
                for (int id = 1; id <= pop.PersonCount; id++)
                {
                    for (int k = 0; k < Job.Count; k++) Assert.InRange(pop.Skill(id, k), 0, 1000);
                }
                WorkforceOracleView w = S5Fixture.WorkforceOracle(sim);
                for (int j = 1; j <= Job.Count; j++) Assert.InRange(w.Filled(j), 0, w.Quota(j));
            }
            EducationOracleView final = S6Fixture.Oracle(sim);
            Assert.True(final.GainedBy(EducationModel.SourceWork) > 0);
            Assert.True(final.TeacherDays > 0);
        }

        // ---------- 存档 ----------

        [Fact]
        public void SaveLoadContinue_EqualsTheUninterruptedRun_AndRepeatedCyclesAreStable()
        {
            Simulation uninterrupted = S6Fixture.Make(13UL, 4, S6Fixture.Permissive, null);
            uninterrupted.Step(2400);
            Simulation current = S6Fixture.Make(13UL, 4, S6Fixture.Permissive, null);
            current.Step(400);
            for (int i = 0; i < 5; i++)
            {
                byte[] bytes = SaveBytes.Save(current);
                Simulation next = S6Fixture.Make(13UL, 4, S6Fixture.Permissive, null);
                SaveBytes.Load(next, bytes);
                Assert.Equal(current.StateHash(), next.StateHash());
                Assert.Equal(bytes, SaveBytes.Save(next));
                current = next;
                current.Step(400);
            }
            AssertSame(uninterrupted, current, "存读续");
            Assert.Equal(SaveBytes.Save(uninterrupted), SaveBytes.Save(current));
        }

        [Fact]
        public void Replay_ReproducesTheRunAtEveryTick_IncludingEducationPolicyCommands()
        {
            long total = 1200;
            List<ulong> expected = new List<ulong>();
            Simulation original = S6Fixture.Make(13UL, 4, S6Fixture.Permissive, null);
            for (long i = 0; i < total; i++)
            {
                if (i == 100) original.Enqueue(new SetEducationPolicyCommand(1, 800, 2, 400));
                if (i == 300) original.Enqueue(new SetQuotaCommand(Job.Mining, 4));
                if (i == 500) original.Enqueue(new SetEducationPolicyCommand(0, 800, 2, 400));
                if (i == 501) original.Enqueue(new SetEducationPolicyCommand(7, 800, 2, 400));
                if (i == 800) original.Enqueue(new SetEducationPolicyCommand(1, 300, 4, 1000));
                original.Step();
                expected.Add(original.StateHash());
            }
            Assert.Equal(5, original.CommandLog.Count);
            int index = 0;
            Simulation replayed = ReplayRunner.Replay(
                delegate { return S6Fixture.Make(13UL, 4, S6Fixture.Permissive, null); },
                original.CommandLog,
                total,
                delegate (Simulation s)
                {
                    Assert.True(expected[index] == s.StateHash(), "回放第 " + (index + 1) + " 个 tick 状态哈希不同");
                    index++;
                });
            AssertSame(original, replayed, "回放");
            Assert.Equal(1, S6Fixture.Oracle(replayed).Rejected);
        }

        [Fact]
        public void Load_RejectsDifferentEducationParameters_DifferentChains_AndDifferentSeeds()
        {
            Simulation original = S6Fixture.Build(13UL, 4);
            original.Step(100);
            byte[] bytes = SaveBytes.Save(original);
            Assert.Throws<InvalidDataException>(() => SaveBytes.Load(Make(13UL, 4, p => p.TeachProgress = p.TeachProgress + 1), bytes));
            Assert.Throws<InvalidDataException>(() => SaveBytes.Load(Make(13UL, 4, p => p.PolicyIntensity = p.PolicyIntensity + 1), bytes));
            Assert.Throws<InvalidDataException>(() => SaveBytes.Load(S51Fixture.Build(13UL, 4), bytes));
            Assert.Throws<InvalidDataException>(() => SaveBytes.Load(S5Fixture.Build(13UL, 4), bytes));
            Assert.Throws<InvalidDataException>(() => SaveBytes.Load(S6Fixture.Build(14UL, 4), bytes));
            Simulation s51 = S51Fixture.Build(13UL, 4);
            s51.Step(100);
            Assert.Throws<InvalidDataException>(() => SaveBytes.Load(S6Fixture.Build(13UL, 4), SaveBytes.Save(s51)));
        }

        [Fact]
        public void CorruptedEducationSection_IsRejected_AndTheEducationStateIsLeftUntouched()
        {
            Simulation original = S6Fixture.Make(13UL, 4, S6Fixture.Permissive, null);
            original.Step(1200);
            byte[] payload = Payload(original);
            int at = IndexOf(payload, Eight(PermissiveFingerprint()));
            Assert.True(at > 0, "测试前提：应能在存档里找到教育系统的参数指纹");
            int model = at + 8;
            int header = 7 * 4 + 5 * 8;
            int person = model + header + 4 * Job.Count;
            int unit = S6Fixture.Education().Threshold * 1000;
            int[][] cases = new int[][]
            {
                new int[] { model, 999 },                 // 人数与人口不一致
                new int[] { model + 4, 2 },               // 是否开启
                new int[] { model + 8, 1001 },            // 授课强度
                new int[] { model + 12, 0 },              // 教育优先级
                new int[] { model + 16, 1001 },           // 同时授课上限
                new int[] { model + 20, -1 },             // 处理天数
                new int[] { model + header, unit },       // 技能进度超出一点的门槛
                new int[] { person, 99 },                 // 授课技能
                new int[] { person + 4, 5000 },           // 授课占用
                new int[] { person + 8, -1 },             // 授课负荷
                new int[] { person + 12, 99999 },         // 师傅编号
                new int[] { person + 16, 99 },            // 学徒技能
                new int[] { person + 20, 99 }             // 听课技能
            };
            for (int i = 0; i < cases.Length; i++)
            {
                byte[] bad = Poke4(payload, cases[i][0], cases[i][1]);
                Simulation target = S6Fixture.Make(13UL, 4, S6Fixture.Permissive, null);
                ulong before = S6Fixture.Oracle(target).Digest();
                byte[] file = Recompress(bad);
                Assert.Throws<InvalidDataException>(() => SaveBytes.Load(target, file));
                Assert.True(before == S6Fixture.Oracle(target).Digest(), "第 " + i + " 个损坏用例拒绝后教育状态被改动");
            }
        }

        private static ulong PermissiveFingerprint()
        {
            EducationParams p = S6Fixture.Education();
            S6Fixture.Permissive(p);
            return p.Fingerprint();
        }
    }
}
