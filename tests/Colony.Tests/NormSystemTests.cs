using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Colony.Core.Health;
using Colony.Core.Kernel;
using Colony.Core.Lifecycle;
using Colony.Core.Norms;
using Colony.Core.Population;
using Colony.Core.Records;
using Colony.Core.Workforce;
using Xunit;

namespace Colony.Tests
{
    /// <summary>S8 接进完整十五系统链路：装配守卫、行为钩子、命令、玩家/真相视图、不变量、确定性、步长无关、存读续、回放、存档损坏。</summary>
    public class NormSystemTests
    {
        private static Func<HealthParams> Harsh { get { return delegate { return HealthFixture.Harsh(); }; } }

        private static Simulation Lively(ulong seed, int tpd)
        {
            return S8Fixture.Make(seed, tpd, S7Fixture.Lively, Harsh, null);
        }

        private static void AssertSame(Simulation expected, Simulation actual, string tag)
        {
            string diff = S8Fixture.Diff(expected, actual);
            Assert.True(diff == null, tag + "：" + diff);
            Assert.Equal(expected.StateHash(), actual.StateHash());
        }

        private static int Band(int v) { return v < 150 ? 0 : (v < 400 ? 1 : (v < 700 ? 2 : 3)); }

        /// <summary>推进到玩家已经注意到至少一条规范，返回那条规范的编号。</summary>
        private static int RunToNoticed(Simulation sim, int tpd)
        {
            NormPlayerView player = S8Fixture.Player(sim);
            Assert.True(S7Fixture.RunUntil(sim, 1, tpd * 400, delegate { return player.NoticedCount > 0; }), "测试前提：恶劣环境下应出现被注意到的规范");
            return player.NoticedAt(0);
        }

        // ---------- 装配 ----------

        [Fact]
        public void Chain_HasFifteenSystemsInOrder_AndGuardsRejectBadAssembly()
        {
            Simulation sim = Lively(13UL, 4);
            string signature = sim.SystemSignature();
            Assert.EndsWith("education|records|lifecycle|norms", signature);
            Assert.Equal(15, signature.Split('|').Length);
            LifecycleParams life = S7Fixture.Lifecycle();
            Assert.Throws<InvalidOperationException>(() => S8Fixture.BuildChain(13UL, 4, life, HealthFixture.Params(), S8Fixture.Norms(), 1));
            Assert.Throws<ArgumentNullException>(() => new NormSystem(S8Fixture.Norms(), null, null, null, null, null, null, null));
            Assert.Throws<ArgumentNullException>(() => new NormSystem(null, null, null, null, null, null, null, null));
        }

        [Fact]
        public void BeforeAnyNormExists_TheFrozenStateIsUnchanged_ByTheNormLayer()
        {
            Simulation sim = S8Fixture.Make(13UL, 1, delegate (LifecycleParams p) { p.BirthChance10k = 0; p.AgeHazard = 0; }, delegate { return HealthFixture.NoRisk(); }, null);
            sim.Step(30);
            NormOracleView o = S8Fixture.Oracle(sim);
            RecordsOracleView records = S7Fixture.Records(sim);
            for (int id = 1; id <= o.Count; id++)
            {
                int type = records.Event(o.OriginOf(id)).Type;   // 这段时间没有发病/死亡，规范只可能来自洪水或技能里程碑
                Assert.True(type == EventType.Flood || type == EventType.SkillGrowth, "意外的起源事件类型 " + type);
                Assert.Equal(type == EventType.Flood ? NormType.Avoidance : NormType.Work, o.TypeOf(id));
            }
            Assert.Equal(30, o.ProcessedDays);
            Assert.Equal(0, o.InheritedMemories);
            Assert.Equal(0, o.CostTotal);
            Assert.True(S8Fixture.Player(sim).NoticedCount <= o.Count);
        }

        // ---------- 行为钩子 ----------

        [Fact]
        public void WorkforceUtility_ChangesByExactlyTheNormAdjustment_AndNullHookRestoresTheOldBehavior()
        {
            S8Chain chain = S8Fixture.MakeChain(13UL, 4, S7Fixture.Lively, Harsh, null);
            Simulation sim = chain.Sim;
            NormOracleView o = S8Fixture.Oracle(sim);
            PopulationOracleView pop = PopulationFixture.Oracle(sim);
            int person = 0;
            int job = 0;
            long adjust = 0;
            for (int day = 0; day < 400 && person == 0; day++)
            {
                sim.Step(4);
                for (int p = 1; p <= pop.PersonCount && person == 0; p++)
                {
                    if (!pop.IsAlive(p)) continue;
                    for (int j = 1; j <= Job.Count; j++)
                    {
                        long a = o.JobAdjust(p, j);
                        if (a != 0) { person = p; job = j; adjust = a; break; }
                    }
                }
            }
            Assert.True(person > 0, "测试前提：应出现影响岗位选择的生效规范");
            long with = chain.Work.Model.Utility(person, job);
            chain.Work.Model.SetNormAdjust(null);
            long without = chain.Work.Model.Utility(person, job);
            chain.Work.Model.SetNormAdjust(chain.Norms.Model.JobAdjust);
            Assert.Equal(adjust, with - without);
            Assert.Equal(with, chain.Work.Model.Utility(person, job));
        }

        // ---------- 命令与视图 ----------

        [Fact]
        public void Commands_ActOnNoticedNorms_AndInvalidOnesAreIgnoredAndCounted()
        {
            Simulation sim = Lively(13UL, 4);
            int id = RunToNoticed(sim, 4);
            NormPlayerView player = S8Fixture.Player(sim);
            NormOracleView oracle = S8Fixture.Oracle(sim);
            Assert.Equal(-1, player.StatusOf(id));              // 没调查过，不知道实时状态
            Assert.Equal(0, player.Confidence(id));
            Assert.Equal(0, player.EvidenceCount(id));
            sim.Enqueue(new InvestigateNormCommand(id, InvestigationMethod.Memory));
            sim.Enqueue(new InvestigateNormCommand(id, InvestigationMethod.Environment));
            sim.Step();
            Assert.True(player.Confidence(id) > 0);
            Assert.Equal(2, player.EvidenceCount(id));
            Assert.InRange(player.StatusOf(id), 0, NormStatus.Count - 1);
            Assert.True(player.KnownResidentBand(id) >= 0);
            Assert.Equal(2, oracle.EvidenceCount);
            Assert.Equal(Band(oracle.EvidenceValue(1)), player.KnownTruthBand(id));
            int[] evidence = player.EvidenceAt(id, 0);
            Assert.NotNull(evidence);
            Assert.Equal(InvestigationMethod.Memory, evidence[0]);
            Assert.Null(player.EvidenceAt(id, 2));
            int rejected = oracle.Rejected;
            sim.Enqueue(new AcceptNormCommand(id));
            sim.Enqueue(new ReviseNormCommand(id, 500));
            sim.Enqueue(new SuspendNormCommand(id));
            sim.Enqueue(new AcceptNormCommand(99999));
            sim.Enqueue(new InvestigateNormCommand(id, 9));
            sim.Enqueue(new ReviseNormCommand(id, 5000));
            sim.Step();
            Assert.Equal(rejected + 3, oracle.Rejected);
            Assert.Equal(NormStance.Suspended, player.StanceOf(id));
            Assert.Equal(NormStance.Suspended, oracle.StanceOf(id));
            Assert.True(oracle.CostPaid(id) > 0);
            Assert.False(oracle.InEffect(id));
            Assert.Equal(1, oracle.Revisions(id));
            sim.Enqueue(new RejectNormCommand(id));
            sim.Step();
            Assert.Equal(NormStatus.Obsolete, oracle.StatusOf(id));
            Assert.True(oracle.SourceCount(id) >= 1);
        }

        [Fact]
        public void PlayerView_ShowsOnlyNoticedNorms_AndNeverTheOraclePrivateFacts()
        {
            Simulation sim = Lively(13UL, 4);
            sim.Step(1200);
            NormPlayerView player = S8Fixture.Player(sim);
            NormOracleView oracle = S8Fixture.Oracle(sim);
            Assert.True(oracle.Count > 0, "测试前提：应已有规范");
            int noticed = 0;
            for (int id = 1; id <= oracle.Count; id++)
            {
                if (oracle.Noticed(id))
                {
                    noticed++;
                    Assert.True(player.Known(id));
                    Assert.Equal(oracle.TypeOf(id), player.TypeOf(id));
                    if (player.InvestigationCount(id) == 0)
                    {
                        Assert.Equal(-1, player.StatusOf(id));
                        Assert.Equal(-1, player.KnownTruthBand(id));
                        Assert.Equal(-1, player.KnownResidentBand(id));
                    }
                }
                else
                {
                    Assert.False(player.Known(id));
                    Assert.Equal(-1, player.TypeOf(id));
                    Assert.Equal(-1, player.KnownStrengthBand(id));
                    Assert.Equal(-1, player.StatusOf(id));
                    Assert.Null(player.EvidenceAt(id, 0));
                }
            }
            Assert.Equal(noticed, player.NoticedCount);
            Assert.Equal(-1, player.TypeOf(0));
            Assert.Equal(-1, player.TypeOf(oracle.Count + 1));
            // 玩家视图的公开成员里没有真相与来源
            string[] hidden = { "Truth", "ResidentVersion", "SourceAt", "SourceCount", "OriginOf", "StrengthOf", "TargetOf", "Digest", "TransPerson", "TransEvent", "HistoryNorm", "ContextDirection", "EvidenceOf", "JobAdjust" };
            foreach (MethodInfo m in typeof(NormPlayerView).GetMethods(BindingFlags.Public | BindingFlags.Instance))
                Assert.DoesNotContain(m.Name, hidden);
            foreach (PropertyInfo p in typeof(NormPlayerView).GetProperties(BindingFlags.Public | BindingFlags.Instance))
                Assert.DoesNotContain(p.Name, hidden);
        }

        [Fact]
        public void OracleView_ExposesExactProvenanceAndHistory_ForEveryNorm()
        {
            Simulation sim = Lively(13UL, 4);
            sim.Step(2000);
            NormOracleView o = S8Fixture.Oracle(sim);
            RecordsOracleView records = S7Fixture.Records(sim);
            Assert.True(o.Count > 0);
            Assert.Equal(0, o.DroppedNorms);
            for (int id = 1; id <= o.Count; id++)
            {
                Assert.InRange(o.TypeOf(id), 0, NormType.Count - 1);
                Assert.InRange(o.StatusOf(id), 0, NormStatus.Count - 1);
                Assert.InRange(o.StrengthOf(id), 0, 1000);
                Assert.InRange(o.Truth(id), 0, 1000);
                Assert.InRange(o.ResidentVersion(id), 0, 1000);
                Assert.InRange(o.OriginOf(id), 1, records.EventCount);
                Assert.Equal(o.OriginOf(id), o.SourceAt(id, 0));
                Assert.True(o.SourceCount(id) >= 1);
                for (int k = 0; k < Math.Min(o.SourceCount(id), NormModel.SourceSlots); k++) Assert.InRange(o.SourceAt(id, k), 1, records.EventCount);
                Assert.Equal(o.ScopeOf(id) == NormScope.Community, o.OwnerOf(id) == 0);
                bool created = false;
                for (int i = 0; i < o.HistoryCount; i++) { if (o.HistoryNorm(i) == id && o.HistoryKind(i) == NormHistoryKind.Created) created = true; }
                Assert.True(created, "每条规范都有创建历史");
            }
            for (int i = 1; i < o.HistoryCount; i++) Assert.True(o.HistoryDay(i) >= o.HistoryDay(i - 1), "历史按时间追加");
        }

        [Fact]
        public void NormsAndHistory_OnlyGrow_OverTime_NothingIsDeleted()
        {
            Simulation sim = Lively(13UL, 4);
            int norms = 0;
            int history = 0;
            int[] origins = new int[0];
            for (int chunk = 0; chunk < 10; chunk++)
            {
                sim.Step(200);
                NormOracleView o = S8Fixture.Oracle(sim);
                Assert.True(o.Count >= norms);
                Assert.True(o.HistoryCount >= history);
                for (int id = 1; id <= Math.Min(norms, origins.Length); id++) Assert.Equal(origins[id - 1], o.OriginOf(id));
                norms = o.Count;
                history = o.HistoryCount;
                origins = new int[norms];
                for (int id = 1; id <= norms; id++) origins[id - 1] = o.OriginOf(id);
            }
            Assert.True(norms > 0);
        }

        // ---------- 确定性 ----------

        [Fact]
        public void SameSeed_IsIdentical_DifferentSeeds_Differ()
        {
            Simulation a = Lively(13UL, 4);
            Simulation b = Lively(13UL, 4);
            a.Step(1600);
            b.Step(1600);
            AssertSame(a, b, "同种子");
            Simulation c = Lively(14UL, 4);
            c.Step(1600);
            Assert.NotEqual(a.StateHash(), c.StateHash());
            Assert.NotNull(S8Fixture.Diff(a, c));
        }

        [Fact]
        public void TicksPerDay_DoesNotChangeTheNormsOrTheirHistory()
        {
            Simulation one = Lively(13UL, 1);
            Simulation four = Lively(13UL, 4);
            one.Step(300);
            four.Step(1200);
            Assert.True(S8Fixture.Oracle(one).Count > 0);
            string diff = S8Fixture.Diff(one, four);
            Assert.True(diff == null, "步长无关：" + diff);
        }

        // ---------- 存读续、回放、损坏 ----------

        [Fact]
        public void SaveLoadContinue_EqualsTheUninterruptedRun_AndRepeatedCyclesAreStable()
        {
            Simulation uninterrupted = Lively(13UL, 4);
            uninterrupted.Step(2400);
            Simulation current = Lively(13UL, 4);
            current.Step(400);
            for (int i = 0; i < 5; i++)
            {
                byte[] bytes = SaveBytes.Save(current);
                Simulation next = Lively(13UL, 4);
                SaveBytes.Load(next, bytes);
                Assert.Equal(current.StateHash(), next.StateHash());
                Assert.Equal(bytes, SaveBytes.Save(next));
                current = next;
                current.Step(400);
            }
            AssertSame(uninterrupted, current, "存读续");
            Assert.Equal(SaveBytes.Save(uninterrupted), SaveBytes.Save(current));
            Assert.True(S8Fixture.Oracle(current).Count > 0);
        }

        [Fact]
        public void SaveLoadContinue_KeepsPlayerKnowledge_Evidence_AndActions()
        {
            Simulation original = Lively(13UL, 4);
            int id = RunToNoticed(original, 4);
            original.Enqueue(new InvestigateNormCommand(id, InvestigationMethod.Environment));
            original.Enqueue(new AcceptNormCommand(id));
            original.Step(8);
            byte[] bytes = SaveBytes.Save(original);
            Simulation loaded = Lively(13UL, 4);
            SaveBytes.Load(loaded, bytes);
            NormPlayerView before = S8Fixture.Player(original);
            NormPlayerView after = S8Fixture.Player(loaded);
            Assert.Equal(before.Confidence(id), after.Confidence(id));
            Assert.Equal(before.StanceOf(id), after.StanceOf(id));
            Assert.Equal(NormStance.Accepted, after.StanceOf(id));
            Assert.Equal(before.EvidenceCount(id), after.EvidenceCount(id));
            Assert.Equal(before.KnownTruthBand(id), after.KnownTruthBand(id));
            original.Step(400);
            loaded.Step(400);
            AssertSame(original, loaded, "续跑");
        }

        [Fact]
        public void Replay_ReproducesTheRunAtEveryTick_IncludingNormCommands()
        {
            Simulation probe = Lively(13UL, 4);
            int id = RunToNoticed(probe, 4);
            long start = probe.Tick + 10;
            long total = start + 400;
            List<ulong> expected = new List<ulong>();
            Simulation original = Lively(13UL, 4);
            for (long i = 0; i < total; i++)
            {
                if (i == start) original.Enqueue(new InvestigateNormCommand(id, InvestigationMethod.Terrain));
                if (i == start + 1) original.Enqueue(new AcceptNormCommand(id));
                if (i == start + 40) original.Enqueue(new ReviseNormCommand(id, 500));
                if (i == start + 41) original.Enqueue(new AcceptNormCommand(99999));
                if (i == start + 42) original.Enqueue(new InvestigateNormCommand(id, 9));
                original.Step();
                expected.Add(original.StateHash());
            }
            Assert.Equal(5, original.CommandLog.Count);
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
            Assert.Equal(2, S8Fixture.Oracle(replayed).Rejected);
            Assert.Equal(NormStance.Revised, S8Fixture.Player(replayed).StanceOf(id));
            Assert.True(S8Fixture.Player(replayed).InvestigationCount(id) >= 1);
        }

        [Fact]
        public void Load_RejectsDifferentNormParameters_DifferentChains_AndDifferentSeeds()
        {
            Simulation original = Lively(13UL, 4);
            original.Step(200);
            byte[] bytes = SaveBytes.Save(original);
            Assert.Throws<InvalidDataException>(() => SaveBytes.Load(S8Fixture.Make(13UL, 4, S7Fixture.Lively, Harsh, delegate (NormParams p) { p.Rise = p.Rise + 1; }), bytes));
            Assert.Throws<InvalidDataException>(() => SaveBytes.Load(S8Fixture.Make(13UL, 4, S7Fixture.Lively, Harsh, delegate (NormParams p) { p.InheritMax = 3; }), bytes));
            Assert.Throws<InvalidDataException>(() => SaveBytes.Load(S7Fixture.Make(13UL, 4, S7Fixture.Lively, Harsh), bytes));
            Assert.Throws<InvalidDataException>(() => SaveBytes.Load(Lively(14UL, 4), bytes));
            Simulation s7 = S7Fixture.Make(13UL, 4, S7Fixture.Lively, Harsh);
            s7.Step(100);
            Assert.Throws<InvalidDataException>(() => SaveBytes.Load(Lively(13UL, 4), SaveBytes.Save(s7)));
        }

        [Fact]
        public void CorruptedNormSection_IsRejected_AndTheNormStateIsLeftUntouched()
        {
            Simulation original = Lively(13UL, 4);
            original.Step(1600);
            Assert.True(S8Fixture.Oracle(original).Count > 0, "测试前提：应已有规范");
            byte[] payload = S7Fixture.Payload(original);
            NormParams norms = S8Fixture.Norms();
            int at = S7Fixture.IndexOf(payload, S7Fixture.Eight(norms.Fingerprint()));
            Assert.True(at > 0, "测试前提：应能在存档里找到规范系统的参数指纹");
            int model = at + 8;
            int[][] cases = new int[][]
            {
                new int[] { model, 999 },            // 人数
                new int[] { model + 4, 999 },        // 家户数
                new int[] { model + 8, 999999 },     // 规范条数
                new int[] { model + 12, 99999 },     // 历史条数
                new int[] { model + 24, -1 },        // 已处理天数
                new int[] { model + 28, 2000000000 },// 扫描位置
                new int[] { model + 60, 5000 },      // 年内日
                new int[] { model + 76, 9 },         // 第一条规范类型
                new int[] { model + 92, 2000000000 },// 起源事件
                new int[] { model + 104, 5000 },     // 强度
                new int[] { model + 108, 9 }         // 状态
            };
            for (int i = 0; i < cases.Length; i++)
            {
                byte[] bad = S7Fixture.Poke4(payload, cases[i][0], cases[i][1]);
                Simulation target = Lively(13UL, 4);
                ulong before = S8Fixture.Oracle(target).Digest();
                byte[] file = S7Fixture.Recompress(bad);
                Assert.Throws<InvalidDataException>(() => SaveBytes.Load(target, file));
                Assert.True(before == S8Fixture.Oracle(target).Digest(), "第 " + i + " 个损坏用例拒绝后规范状态被改动");
            }
        }
    }
}
