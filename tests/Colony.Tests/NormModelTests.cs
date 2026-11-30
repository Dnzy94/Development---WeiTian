using System;
using System.Collections.Generic;
using System.IO;
using Colony.Core.Health;
using Colony.Core.Kernel;
using Colony.Core.Lifecycle;
using Colony.Core.Norms;
using Colony.Core.Records;
using Colony.Core.Workforce;
using Colony.IO;
using Xunit;

namespace Colony.Tests
{
    /// <summary>S8 模型级测试：规范的创建、强化、减弱、过时、玩家动作、传承、感知差距、调查、存档。</summary>
    public class NormModelTests
    {
        private static void Dry(S8Rig r)
        {
            for (int i = 0; i < 3000 && r.Base.Water.WetCells > 0; i++) r.Base.Water.StepDay(200, 0);
            Assert.Equal(0, r.Base.Water.WetCells);
        }

        private static int FloodNorm(S8Rig r)
        {
            int id = r.Norms.FindNorm(NormScope.Household, r.ExposedHousehold, NormType.Avoidance, 0);
            Assert.True(id > 0, "测试前提：被洪水波及的家户应已有避洪规范");
            return id;
        }

        /// <summary>一场洪水之后推进到规范生效。</summary>
        private static S8Rig Active(Action<NormParams> tweak)
        {
            S8Rig r = S8Rig.Calm(3UL, tweak);
            Assert.True(r.Base.Water.WetCells > 0, "测试前提：大雨后应有积水格");
            r.Flood();
            r.Days(12);
            int id = FloodNorm(r);
            Assert.Equal(NormStatus.Active, r.Norms.StatusOf(id));
            Assert.True(r.Norms.Noticed(id));
            return r;
        }

        private static List<int> Statuses(S8Rig r, int norm)
        {
            List<int> list = new List<int>();
            for (int i = 0; i < r.Norms.HistoryCount; i++)
            {
                if (r.Norms.HistoryNorm(i) == norm && (r.Norms.HistoryKind(i) == NormHistoryKind.Status || r.Norms.HistoryKind(i) == NormHistoryKind.Revived))
                    list.Add(r.Norms.HistoryB(i));
            }
            return list;
        }

        // ---------- 参数 ----------

        [Fact]
        public void Params_FixtureEqualsContent_ValidateRejectsOutOfRange_AndFingerprintTracksValues()
        {
            string content = File.ReadAllText(RepoPaths.Combine("content", "norms.json"));
            string fixture = File.ReadAllText(S8Fixture.NormsPath);
            Assert.Equal(content, fixture);
            NormParams ok = S8Fixture.Norms();
            ok.Validate();
            Assert.Equal(NormParams.Count, NormParams.Names.Length);
            Assert.Equal(NormParams.Count, NormParamFile.RegisteredPaths().Length);
            ulong baseline = ok.Fingerprint();
            for (int i = 0; i < NormParams.Count; i++)
            {
                NormParams p = S8Fixture.Norms();
                p.V[i] = int.MaxValue;
                Assert.Throws<ArgumentException>(() => p.Validate());
                p.V[i] = -1;
                Assert.Throws<ArgumentException>(() => p.Validate());
                NormParams q = S8Fixture.Norms();
                q.V[i] = q.V[i] == 0 ? 1 : q.V[i] - 1;
                Assert.NotEqual(baseline, q.Fingerprint());
            }
            NormParams order = S8Fixture.Norms();
            order.ObsoleteThreshold = order.WeakenThreshold;
            Assert.Throws<ArgumentException>(() => order.Validate());
        }

        [Fact]
        public void ParamFile_RejectsUnregisteredAndMissingKeys()
        {
            Newtonsoft.Json.Linq.JObject root = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(S8Fixture.NormsPath));
            NormParamFile.Parse(root);
            Newtonsoft.Json.Linq.JObject extra = (Newtonsoft.Json.Linq.JObject)root.DeepClone();
            ((Newtonsoft.Json.Linq.JObject)extra["evidence"])["surprise"] = 1;
            Assert.ThrowsAny<Exception>(() => NormParamFile.Parse(extra));
            Newtonsoft.Json.Linq.JObject missing = (Newtonsoft.Json.Linq.JObject)root.DeepClone();
            ((Newtonsoft.Json.Linq.JObject)missing["threshold"]).Remove("candidate");
            Assert.ThrowsAny<Exception>(() => NormParamFile.Parse(missing));
        }

        [Fact]
        public void Types_AreBounded_AndClassifiersAcceptOnlyTheirRange()
        {
            Assert.Equal(5, NormType.Count);
            Assert.Equal(4, NormStatus.Count);
            for (int t = 0; t < NormType.Count; t++) Assert.True(NormType.IsValid(t));
            Assert.False(NormType.IsValid(-1));
            Assert.False(NormType.IsValid(NormType.Count));
            Assert.False(NormStatus.IsValid(NormStatus.Count));
            Assert.False(NormStance.IsValid(NormStance.Count));
            Assert.False(InvestigationMethod.IsValid(InvestigationMethod.Count));
        }

        // ---------- 创建与强化 ----------

        [Fact]
        public void Flood_CreatesACandidateNorm_WithProvenance_ThenItBecomesActive()
        {
            S8Rig r = S8Rig.Calm(3UL, null);
            Assert.True(r.Base.Water.WetCells > 0, "测试前提：大雨后应有积水格");
            Assert.Equal(0, r.Norms.Count);
            int flood = r.Flood();
            Assert.True(flood > 0);
            int h = r.ExposedHousehold;
            Assert.True(r.Life.FloodHitsOf(h) > 0);
            int id = FloodNorm(r);
            Assert.Equal(NormScope.Household, r.Norms.ScopeOf(id));
            Assert.Equal(h, r.Norms.OwnerOf(id));
            Assert.Equal(flood, r.Norms.OriginOf(id));
            Assert.Equal(flood, r.Norms.SourceAt(id, 0));
            Assert.Equal(1, r.Norms.SourceCount(id));
            Assert.Equal(NormStatus.Candidate, r.Norms.StatusOf(id));
            Assert.True(r.Norms.StrengthOf(id) > r.Params.CandidateThreshold);
            Assert.True(r.Norms.StrengthOf(id) < r.Params.ActiveThreshold);
            Assert.False(r.Norms.InEffect(id));
            Assert.Equal(NormHistoryKind.Created, r.Norms.HistoryKind(0));
            Assert.Equal(id, r.Norms.HistoryNorm(0));
            r.Days(15);
            Assert.Equal(NormStatus.Active, r.Norms.StatusOf(id));
            Assert.True(r.Norms.StrengthOf(id) >= r.Params.ActiveThreshold);
            Assert.True(r.Norms.InEffect(id));
            Assert.True(r.Norms.Noticed(id));
            Assert.Equal(new List<int> { NormStatus.Active }, Statuses(r, id));
        }

        [Fact]
        public void Flood_HouseholdsThatWereNotHit_DoNotGetAFloodNorm()
        {
            S8Rig r = S8Rig.Calm(3UL, null);
            r.Flood();
            r.Days(10);
            int exposed = 0;
            for (int h = 1; h <= r.Pop.HouseholdCount; h++)
            {
                int id = r.Norms.FindNorm(NormScope.Household, h, NormType.Avoidance, 0);
                if (r.Life.FloodHitsOf(h) > 0) { Assert.True(id > 0, "被波及的家户 " + h + " 应有规范"); exposed++; }
                else Assert.Equal(0, id);
            }
            Assert.True(exposed > 0);
        }

        [Fact]
        public void SecondFlood_ReinforcesEvidence_Supports_AndAddsASourceWithoutLosingTheOrigin()
        {
            S8Rig r = S8Rig.Calm(3UL, null);
            int first = r.Flood();
            r.Days(2);
            int id = FloodNorm(r);
            int evidence = r.Norms.EvidenceOf(id);
            Assert.Equal(1, r.Norms.SupportsOf(id));
            int day = r.Norms.LastSupportDay(id);
            int second = r.Flood();
            Assert.True(second > first);
            Assert.True(r.Norms.EvidenceOf(id) > evidence);
            Assert.Equal(2, r.Norms.SupportsOf(id));
            Assert.True(r.Norms.LastSupportDay(id) > day);
            Assert.Equal(2, r.Norms.SourceCount(id));
            Assert.Equal(first, r.Norms.OriginOf(id));
            Assert.Equal(first, r.Norms.SourceAt(id, 0));
            Assert.Equal(second, r.Norms.SourceAt(id, 1));
            Assert.True(r.Norms.TargetOf(id) > r.Params.ActiveThreshold);
        }

        [Fact]
        public void FirsthandEvidence_OutweighsHeard_WhichOutweighsTradition()
        {
            S8Rig r = S8Rig.Calm(3UL, null);
            int a = r.AliveMember(1, 0);
            int site = 2;
            int member = r.AliveMember(site, 0);
            Assert.True(a > 0 && member > 0);
            int h1 = r.Pop.HouseholdOf(a);
            int h2 = r.AliveMember(3, 0);
            int h3 = r.AliveMember(4, 0);
            Assert.True(h2 > 0 && h3 > 0);
            // 三个家户各自带着同样重的一条"某处发病"的故事：来源分别是亲历（本地发病）、听说、传统
            int e1 = r.Inject(EventType.IllnessOnset, 1, new int[] { a }, 500, a, MemorySource.Firsthand, 400, 300);
            int e2 = r.Inject(EventType.IllnessOnset, 2, new int[] { member }, 500, h2, MemorySource.Heard, 400, 300);
            int e3 = r.Inject(EventType.IllnessOnset, 2, new int[] { member }, 500, h3, MemorySource.Tradition, 400, 300);
            Assert.True(e1 > 0 && e2 > 0 && e3 > 0);
            r.Days(1);
            int safety = r.Norms.FindNorm(NormScope.Household, h1, NormType.Safety, 0);
            int heard = r.Norms.FindNorm(NormScope.Household, r.Pop.HouseholdOf(h2), NormType.Avoidance, 2);
            int tradition = r.Norms.FindNorm(NormScope.Household, r.Pop.HouseholdOf(h3), NormType.Avoidance, 2);
            Assert.True(safety > 0 && heard > 0 && tradition > 0);
            Assert.True(r.Norms.EvidenceOf(safety) > r.Norms.EvidenceOf(heard));
            Assert.True(r.Norms.EvidenceOf(heard) > r.Norms.EvidenceOf(tradition));
        }

        // ---------- 减弱、过时 ----------

        [Fact]
        public void WithoutNewEvidence_ANormWeakensThenBecomesObsolete_AndKeepsItsProvenance()
        {
            S8Rig r = S8Rig.Calm(3UL, delegate (NormParams p) { p.QuietUnit = 5; p.ContraStep = 400; p.Fall = 60; });
            int flood = r.Flood();
            int id = FloodNorm(r);
            r.Days(60);
            Assert.Equal(NormStatus.Obsolete, r.Norms.StatusOf(id));
            Assert.True(r.Norms.StrengthOf(id) <= r.Params.ObsoleteThreshold);
            List<int> path = Statuses(r, id);
            Assert.Equal(new List<int> { NormStatus.Active, NormStatus.Weakened, NormStatus.Obsolete }, path);
            Assert.Equal(flood, r.Norms.OriginOf(id));
            Assert.Equal(flood, r.Norms.SourceAt(id, 0));
            Assert.True(r.Norms.Exists(id));
            Assert.False(r.Norms.InEffect(id));
            int history = r.Norms.HistoryCount;
            r.Days(10);
            Assert.True(r.Norms.HistoryCount >= history, "历史只增不减");
            Assert.Equal(NormStatus.Obsolete, r.Norms.StatusOf(id));
        }

        [Fact]
        public void WeakenedNorm_HasLessEffectThanActive()
        {
            S8Rig r = Active(null);
            int id = FloodNorm(r);
            int person = r.AliveMember(r.ExposedHousehold, 0);
            long active = r.Norms.JobAdjust(person, Job.Farming);
            Assert.True(active < 0);
            Assert.True(r.Norms.Act(id, NormAction.Revise, 200, r.GlobalDay));
            r.Days(1);
            Assert.Equal(NormStatus.Weakened, r.Norms.StatusOf(id));
            long weak = r.Norms.JobAdjust(person, Job.Farming);
            Assert.True(weak < 0);
            Assert.True(weak > active, "减弱的规范约束更小");
        }

        [Fact]
        public void EnvironmentChange_DryingOut_MakesAFloodNormObsolete()
        {
            S8Rig r = Active(delegate (NormParams p) { p.DryUnit = 5; p.ContraStep = 400; p.Fall = 60; });
            int id = FloodNorm(r);
            Assert.Equal(0, r.Norms.DryDays);
            Dry(r);
            r.Days(60);
            Assert.True(r.Norms.DryDays >= 60);
            Assert.Equal(NormStatus.Obsolete, r.Norms.StatusOf(id));
            Assert.True(r.Norms.StrengthOf(id) <= r.Params.ObsoleteThreshold);
        }

        [Fact]
        public void NewEvidence_ContradictingANorm_LowersItsTarget_AndEventuallyMakesItObsolete()
        {
            S8Rig r = Active(delegate (NormParams p) { p.ContraStep = 900; p.Fall = 100; });
            int id = FloodNorm(r);
            Dry(r);
            int outcome = r.Norms.Investigate(id, InvestigationMethod.Environment, r.GlobalDay);
            Assert.Equal(InvestigationOutcome.Correct, outcome);
            Assert.Equal(r.Params.RefuteCount, r.Norms.ContradictionsOf(id));
            r.Days(30);
            Assert.Equal(NormStatus.Obsolete, r.Norms.StatusOf(id));
            Assert.Equal(InvestigationOutcome.Correct, r.Norms.EvidenceOutcome(0));
        }

        [Fact]
        public void ObsoleteNorm_CanBeRevived_ByFreshEvidence_AfterTheGap()
        {
            S8Rig r = S8Rig.Calm(3UL, delegate (NormParams p) { p.QuietUnit = 5; p.ContraStep = 400; p.Fall = 60; p.ReviveGap = 5; });
            r.Flood();
            int id = FloodNorm(r);
            r.Days(60);
            Assert.Equal(NormStatus.Obsolete, r.Norms.StatusOf(id));
            r.Flood();
            r.Flood();
            r.Days(3);
            Assert.NotEqual(NormStatus.Obsolete, r.Norms.StatusOf(id));
            Assert.Contains(NormHistoryKind.Revived, HistoryKinds(r, id));
            Assert.Equal(3, r.Norms.SourceCount(id));
        }

        private static List<int> HistoryKinds(S8Rig r, int norm)
        {
            List<int> list = new List<int>();
            for (int i = 0; i < r.Norms.HistoryCount; i++) { if (r.Norms.HistoryNorm(i) == norm) list.Add(r.Norms.HistoryKind(i)); }
            return list;
        }

        // ---------- 感知差距 ----------

        [Fact]
        public void PerceptionGap_ResidentVersionDiffersFromTruth_AfterTheEnvironmentChanged()
        {
            S8Rig r = Active(null);
            int id = FloodNorm(r);
            Dry(r);
            int truth = r.Norms.Truth(id);
            int resident = r.Norms.ResidentVersion(id);
            Assert.True(truth <= 250, "水退后现实的危险很低");
            Assert.True(resident - truth >= r.Params.GapThreshold, "居民仍按旧印象行动：" + resident + " 对 " + truth);
            // 居民行为按居民版本（强度）而不是真相：仍然回避农耕
            int person = r.AliveMember(r.ExposedHousehold, 0);
            Assert.True(r.Norms.JobAdjust(person, Job.Farming) < 0);
        }

        [Fact]
        public void PerceptionGap_DirectionDependsOnTheHouseholdContext_AndIsDeterministic()
        {
            S8Rig r = S8Rig.Calm(3UL, null);
            int h = 0;
            for (int i = 1; i <= r.Pop.HouseholdCount && h == 0; i++)
            {
                if (r.Life.FloodHitsOf(i) == 0 && r.Life.Hardship(i) < r.Params.HardshipLow && r.AliveMember(i, 0) > 0 && i != 2) h = i;
            }
            Assert.True(h > 0, "测试前提：有安稳且没被洪水波及的家户");
            int holder = r.AliveMember(h, 0);
            int sufferer = r.AliveMember(2, 0);
            Assert.True(sufferer > 0);
            r.Inject(EventType.IllnessOnset, 2, new int[] { sufferer }, 500, holder, MemorySource.Heard, 400, 300);
            r.Days(12);
            int id = r.Norms.FindNorm(NormScope.Household, h, NormType.Avoidance, 2);
            Assert.True(id > 0);
            Assert.Equal(-1, r.Norms.ContextDirection(h));
            Assert.Equal(r.Norms.StrengthOf(id) - r.Params.Distortion, r.Norms.ResidentVersion(id));
            // 每条规范都满足：居民版本 = 强度 + 方向 × 偏移（夹在 0..1000）
            for (int n = 1; n <= r.Norms.Count; n++)
            {
                int owner = r.Norms.OwnerOf(n);
                long expected = r.Norms.StrengthOf(n) + (owner > 0 ? r.Norms.ContextDirection(owner) * r.Params.Distortion : 0);
                expected = expected < 0 ? 0 : (expected > 1000 ? 1000 : expected);
                Assert.Equal(expected, r.Norms.ResidentVersion(n));
            }
            // 同种子再来一遍结果相同
            S8Rig again = S8Rig.Calm(3UL, null);
            again.Inject(EventType.IllnessOnset, 2, new int[] { again.AliveMember(2, 0) }, 500, again.AliveMember(h, 0), MemorySource.Heard, 400, 300);
            again.Days(12);
            Assert.Equal(r.Norms.Digest(), again.Norms.Digest());
        }

        [Fact]
        public void Truth_IsNotChangedByPlayerActions_ButTheResidentVersionIs()
        {
            S8Rig r = Active(null);
            int id = FloodNorm(r);
            int truth = r.Norms.Truth(id);
            int resident = r.Norms.ResidentVersion(id);
            Assert.True(r.Norms.Act(id, NormAction.Revise, 300, r.GlobalDay));
            Assert.Equal(truth, r.Norms.Truth(id));
            Assert.NotEqual(resident, r.Norms.ResidentVersion(id));
        }

        // ---------- 玩家动作 ----------

        [Fact]
        public void PlayerActions_RequireANoticedNorm_AndRejectedOnesAreCounted()
        {
            S8Rig r = S8Rig.Calm(3UL, null);
            r.Flood();
            int id = FloodNorm(r);
            Assert.False(r.Norms.Noticed(id));
            Assert.False(r.Norms.Act(id, NormAction.Accept, 0, r.GlobalDay));
            Assert.Equal(-1, r.Norms.Investigate(id, InvestigationMethod.Events, r.GlobalDay));
            Assert.False(r.Norms.Act(0, NormAction.Accept, 0, r.GlobalDay));
            Assert.False(r.Norms.Act(999, NormAction.Reject, 0, r.GlobalDay));
            Assert.Equal(4, r.Norms.Rejected);
            Assert.Equal(0, r.Norms.CostPaid(id));
            Assert.Equal(NormStance.None, r.Norms.StanceOf(id));
            r.Days(12);
            Assert.True(r.Norms.Noticed(id));
            Assert.False(r.Norms.Act(id, NormAction.Revise, 1001, r.GlobalDay));
            Assert.False(r.Norms.Act(id, 9, 0, r.GlobalDay));
            Assert.Equal(-1, r.Norms.Investigate(id, 9, r.GlobalDay));
            Assert.Equal(7, r.Norms.Rejected);
        }

        [Fact]
        public void Accept_PushesTheNorm_CostsTheHousehold_AndCannotRepeat()
        {
            S8Rig r = Active(null);
            int id = FloodNorm(r);
            int h = r.ExposedHousehold;
            int hardship = r.Life.Hardship(h);
            int strength = r.Norms.StrengthOf(id);
            ulong memory = r.Records.Digest();
            Assert.True(r.Norms.Act(id, NormAction.Accept, 0, r.GlobalDay));
            Assert.Equal(NormStance.Accepted, r.Norms.StanceOf(id));
            Assert.True(r.Norms.StrengthOf(id) > strength);
            Assert.True(r.Norms.CostPaid(id) > 0);
            Assert.True(r.Life.Hardship(h) > hardship, "接受是有代价的");
            Assert.Equal(r.Norms.CostPaid(id), (int)r.Norms.CostTotal);
            Assert.Equal(memory, r.Records.Digest());   // 玩家不能直接改写居民记忆
            Assert.False(r.Norms.Act(id, NormAction.Accept, 0, r.GlobalDay));
            Assert.Equal(NormHistoryKind.Action, r.Norms.HistoryKind(r.Norms.HistoryCount - 1));
        }

        [Fact]
        public void Revise_HoldsTheNormAtTheRevisedLevel_AndCountsRevisions()
        {
            S8Rig r = Active(null);
            int id = FloodNorm(r);
            ulong memory = r.Records.Digest();
            Assert.True(r.Norms.Act(id, NormAction.Revise, 350, r.GlobalDay));
            Assert.Equal(memory, r.Records.Digest());
            Assert.Equal(350, r.Norms.StrengthOf(id));
            Assert.Equal(NormStance.Revised, r.Norms.StanceOf(id));
            Assert.Equal(1, r.Norms.Revisions(id));
            r.Days(20);
            Assert.True(r.Norms.StrengthOf(id) <= 350, "证据再强也不超过修订的水平");
            Assert.True(r.Norms.Act(id, NormAction.Revise, 600, r.GlobalDay));
            Assert.Equal(2, r.Norms.Revisions(id));
        }

        [Fact]
        public void Suspend_StopsTheEffect_ButKeepsTheNormAndItsHistory()
        {
            S8Rig r = Active(null);
            int id = FloodNorm(r);
            int person = r.AliveMember(r.ExposedHousehold, 0);
            long effect = r.Norms.JobAdjust(person, Job.Farming);
            Assert.True(effect < 0);
            Assert.True(r.Norms.Act(id, NormAction.Suspend, 0, r.GlobalDay));
            Assert.Equal(0, r.Norms.JobAdjust(person, Job.Farming));
            Assert.False(r.Norms.InEffect(id));
            Assert.Equal(NormStance.Suspended, r.Norms.StanceOf(id));
            Assert.NotEqual(NormStatus.Obsolete, r.Norms.StatusOf(id));
            Assert.True(r.Norms.CostPaid(id) > 0);
            Assert.False(r.Norms.Act(id, NormAction.Suspend, 0, r.GlobalDay));
            Assert.True(r.Norms.Act(id, NormAction.Accept, 0, r.GlobalDay));   // 可以再接受，恢复生效
            Assert.True(r.Norms.InEffect(id));
        }

        [Fact]
        public void Reject_MakesTheNormObsolete_ForGood_WithoutErasingProvenance()
        {
            S8Rig r = Active(null);
            int id = FloodNorm(r);
            int origin = r.Norms.OriginOf(id);
            int sources = r.Norms.SourceCount(id);
            int history = r.Norms.HistoryCount;
            Assert.True(r.Norms.Act(id, NormAction.Reject, 0, r.GlobalDay));
            Assert.Equal(NormStatus.Obsolete, r.Norms.StatusOf(id));
            Assert.True(r.Norms.StrengthOf(id) <= r.Params.RejectCap);
            Assert.Equal(origin, r.Norms.OriginOf(id));
            Assert.Equal(sources, r.Norms.SourceCount(id));
            Assert.True(r.Norms.HistoryCount > history);
            r.Flood();
            r.Flood();
            r.Days(30);
            Assert.Equal(NormStatus.Obsolete, r.Norms.StatusOf(id));   // 被拒绝的规范不会因新洪水复活
            Assert.Equal(0, r.Norms.JobAdjust(r.AliveMember(r.ExposedHousehold, 0), Job.Farming));
        }

        [Fact]
        public void ActionCosts_AreHigherWhenTheNormWasNotInvestigatedFirst()
        {
            int informed = CostOfAccept(true);
            int uninformed = CostOfAccept(false);
            Assert.True(informed > 0);
            Assert.True(uninformed > informed, "没调查就决定，社会代价更高");
        }

        private static int CostOfAccept(bool investigate)
        {
            S8Rig r = Active(null);
            int id = FloodNorm(r);
            if (investigate) Assert.True(r.Norms.Investigate(id, InvestigationMethod.Events, r.GlobalDay) >= 0);
            Assert.True(r.Norms.Act(id, NormAction.Accept, 0, r.GlobalDay));
            return r.Norms.CostPaid(id);
        }

        // ---------- 行为钩子 ----------

        [Fact]
        public void JobAdjust_OnlyAffectsTheOwnerHousehold_AndOnlyTheRightJobs()
        {
            S8Rig r = Active(null);
            int id = FloodNorm(r);
            int h = r.ExposedHousehold;
            int person = r.AliveMember(h, 0);
            long expected = -(long)r.Params.EffectAvoidFarming * r.Norms.StrengthOf(id) / 1000;
            Assert.Equal(expected, r.Norms.JobAdjust(person, Job.Farming));
            Assert.Equal(0, r.Norms.JobAdjust(person, Job.Mining));
            Assert.Equal(0, r.Norms.JobAdjust(person, Job.Cooking));
            for (int other = 1; other <= r.Pop.HouseholdCount; other++)
            {
                if (other == h || r.AliveMember(other, 0) == 0) continue;
                if (r.Norms.FindNorm(NormScope.Household, other, NormType.Avoidance, 0) != 0) continue;
                if (r.Norms.FindNorm(NormScope.Community, 0, NormType.Avoidance, 0) != 0) continue;
                Assert.Equal(0, r.Norms.JobAdjust(r.AliveMember(other, 0), Job.Farming));
            }
            Assert.Equal(0, r.Norms.JobAdjust(0, Job.Farming));
            Assert.Equal(0, r.Norms.JobAdjust(r.Pop.PersonCount + 5, Job.Farming));
        }

        [Fact]
        public void NoNorms_MeansNoAdjustment()
        {
            S8Rig r = S8Rig.Calm(3UL, null);
            r.Days(5);
            Assert.Equal(0, r.Norms.Count);
            for (int p = 1; p <= r.Pop.PersonCount; p++) Assert.Equal(0, r.Norms.JobAdjust(p, Job.Farming));
        }

        // ---------- 代际记忆 ----------

        private static void Prepare(S8Rig r, out int household, out int holder, out int newcomer, out int eventId)
        {
            household = 0;
            holder = 0;
            newcomer = 0;
            for (int h = 1; h <= r.Pop.HouseholdCount && household == 0; h++)
            {
                if (r.AliveMember(h, 1) > 0) household = h;
            }
            Assert.True(household > 0, "测试前提：有至少两位在世成员的家户");
            holder = r.AliveMember(household, 0);
            newcomer = r.AliveMember(household, 1);
            eventId = r.Inject(EventType.Flood, 0, new int[0], 500, holder, MemorySource.Firsthand, 600, 400);
        }

        private static int Transition(S8Rig r, int household, int person)
        {
            return r.Records.Log.Append(r.GlobalDay, EventType.AgeTransition, household, new int[] { person }, 0, 300);
        }

        [Fact]
        public void ComingOfAge_InheritsTheHouseholdStory_AsLowerConfidenceTraditionMemory_WithProvenance()
        {
            S8Rig r = S8Rig.Calm(4UL, null);
            int household, holder, newcomer, e;
            Prepare(r, out household, out holder, out newcomer, out e);
            Assert.True(r.Records.Memory.Find(newcomer, e) < 0);
            int dir = r.Norms.ContextDirection(household);
            int holderAt = r.Records.Memory.Find(holder, e);
            int holderConf = r.Records.Memory.ConfidenceAt(holder, holderAt);
            int holderEmotion = r.Records.Memory.EmotionAt(holder, holderAt);
            int holderLoss = r.Records.Memory.LossAt(holder, holderAt);
            Assert.True(Transition(r, household, newcomer) > 0);
            r.Norms.StepDay(r.GlobalDay);
            Assert.True(r.Norms.HasInherited(newcomer));
            int at = r.Records.Memory.Find(newcomer, e);
            Assert.True(at >= 0, "继承的记忆保留事件号");
            Assert.Equal(MemorySource.Tradition, r.Records.Memory.SourceAt(newcomer, at));
            int conf = r.Records.Memory.ConfidenceAt(newcomer, at);
            Assert.Equal(holderConf * r.Params.InheritConf / 1000, conf);
            Assert.True(conf < holderConf, "亲历的置信度最高，传承的更低");
            Assert.True(conf <= r.Params.InheritConf);
            int emotion = holderEmotion * r.Params.InheritEmotion / 1000;
            int loss = holderLoss * r.Params.InheritLoss / 1000;
            emotion = (int)Math.Min(1000L, (long)emotion * (1000 + dir * r.Params.Distortion / 2) / 1000);
            loss = (int)Math.Min(1000L, (long)loss * (1000 + dir * r.Params.Distortion) / 1000);
            Assert.Equal(emotion, r.Records.Memory.EmotionAt(newcomer, at));
            Assert.Equal(loss, r.Records.Memory.LossAt(newcomer, at));
            // 传承记录：谁、哪个事件、从谁、第几代、置信度、方向
            Assert.Equal(1, r.Norms.TransmissionCount);
            Assert.Equal(newcomer, r.Norms.TransPerson(0));
            Assert.Equal(e, r.Norms.TransEvent(0));
            Assert.Equal(holder, r.Norms.TransHolder(0));
            Assert.Equal(1, r.Norms.TransDepth(0));
            Assert.Equal(conf, r.Norms.TransConfidence(0));
            Assert.Equal(dir, r.Norms.TransDirection(0));
            // 家户故事里多了一份传统来源
            int story = r.Records.Stories.Find(household, e);
            Assert.True(story >= 0);
            Assert.True(r.Records.Stories.TraditionAt(household, story) >= 1);
        }

        [Fact]
        public void Inheritance_IsOncePerPerson_Bounded_AndDeterministic()
        {
            S8Rig r = S8Rig.Calm(4UL, delegate (NormParams p) { p.InheritMax = 2; });
            int household, holder, newcomer, e;
            Prepare(r, out household, out holder, out newcomer, out e);
            for (int k = 0; k < 4; k++) r.Inject(EventType.Flood, 0, new int[0], 500 + k, holder, MemorySource.Firsthand, 600 + k, 400);
            Transition(r, household, newcomer);
            r.Norms.StepDay(r.GlobalDay);
            Assert.Equal(2, r.Norms.TransmissionCount);   // 上限 InheritMax
            Assert.Equal(2, r.Norms.InheritedMemories);
            Transition(r, household, newcomer);
            r.Norms.StepDay(r.GlobalDay);
            Assert.Equal(2, r.Norms.TransmissionCount);   // 同一个人不会再继承
            S8Rig again = S8Rig.Calm(4UL, delegate (NormParams p) { p.InheritMax = 2; });
            int h2, holder2, newcomer2, e2;
            Prepare(again, out h2, out holder2, out newcomer2, out e2);
            for (int k = 0; k < 4; k++) again.Inject(EventType.Flood, 0, new int[0], 500 + k, holder2, MemorySource.Firsthand, 600 + k, 400);
            Transition(again, h2, newcomer2);
            again.Norms.StepDay(again.GlobalDay);
            Transition(again, h2, newcomer2);
            again.Norms.StepDay(again.GlobalDay);
            for (int i = 0; i < 2; i++) Assert.Equal(r.Norms.TransEvent(i), again.Norms.TransEvent(i));
            Assert.Equal(r.Norms.Digest(), again.Norms.Digest());
        }

        [Fact]
        public void Inheritance_PicksTheHeaviestStoriesFirst_AndSkipsWhatThePersonAlreadyRemembers()
        {
            S8Rig r = S8Rig.Calm(4UL, delegate (NormParams p) { p.InheritMax = 1; });
            int household, holder, newcomer, e;
            Prepare(r, out household, out holder, out newcomer, out e);
            int heavy = r.Inject(EventType.Flood, 0, new int[0], 900, holder, MemorySource.Firsthand, 900, 900);
            int own = r.Inject(EventType.Flood, 0, new int[0], 900, newcomer, MemorySource.Firsthand, 1000, 1000);
            Assert.True(own > 0);
            Transition(r, household, newcomer);
            r.Norms.StepDay(r.GlobalDay);
            Assert.Equal(1, r.Norms.TransmissionCount);
            Assert.Equal(heavy, r.Norms.TransEvent(0));
        }

        [Fact]
        public void Inheritance_DistortionDirectionFollowsTheHouseholdContext_NotRandomness()
        {
            // 同一份故事，在受创家户里夸大，在安稳家户里淡化：方向只由家户处境决定
            S8Rig r = S8Rig.Calm(4UL, null);
            int calmHousehold = 0;
            for (int h = 1; h <= r.Pop.HouseholdCount && calmHousehold == 0; h++)
            {
                if (r.Norms.ContextDirection(h) == -1 && r.AliveMember(h, 1) > 0) calmHousehold = h;
            }
            Assert.True(calmHousehold > 0, "测试前提：有安稳的家户");
            int holder = r.AliveMember(calmHousehold, 0);
            int newcomer = r.AliveMember(calmHousehold, 1);
            int e = r.Inject(EventType.Flood, 0, new int[0], 500, holder, MemorySource.Firsthand, 600, 400);
            Transition(r, calmHousehold, newcomer);
            r.Norms.StepDay(r.GlobalDay);
            int at = r.Records.Memory.Find(newcomer, e);
            Assert.True(at >= 0);
            Assert.Equal(-1, r.Norms.TransDirection(r.Norms.TransmissionCount - 1));
            Assert.True(r.Records.Memory.LossAt(newcomer, at) < 400 * r.Params.InheritLoss / 1000, "安稳家户把损失淡化");
        }

        [Fact]
        public void InheritedStories_FeedTheNormEvidence_AsTradition()
        {
            S8Rig r = S8Rig.Calm(4UL, null);
            int household, holder, newcomer, e;
            Prepare(r, out household, out holder, out newcomer, out e);
            Transition(r, household, newcomer);
            r.Norms.StepDay(r.GlobalDay);
            int story = r.Records.Stories.Find(household, e);
            Assert.True(story >= 0);
            Assert.True(r.Records.Stories.FirsthandAt(household, story) >= 1);
            Assert.True(r.Records.Stories.TraditionAt(household, story) >= 1);
        }

        // ---------- 疾病、技能、死亡链路 ----------

        [Fact]
        public void Disease_OnsetInTheHousehold_BecomesASafetyNorm_WithTheOnsetAsOrigin()
        {
            S8Rig r = S8Rig.Calm(4UL, null);
            int patient = r.AliveMember(3, 0);
            int h = r.Pop.HouseholdOf(patient);
            int e = r.Inject(EventType.IllnessOnset, h, new int[] { patient }, 600, patient, MemorySource.Firsthand, 400, 300);
            r.Days(15);
            int id = r.Norms.FindNorm(NormScope.Household, h, NormType.Safety, 0);
            Assert.True(id > 0);
            Assert.Equal(e, r.Norms.OriginOf(id));
            Assert.Equal(NormStatus.Active, r.Norms.StatusOf(id));
            int worker = r.AliveMember(h, 0);
            Assert.True(r.Norms.JobAdjust(worker, Job.Mining) < 0, "安全规范让人回避危险的岗位");
            Assert.True(r.Norms.JobAdjust(worker, Job.Forestry) < 0);
            Assert.Equal(0, r.Norms.JobAdjust(worker, Job.Farming));
        }

        [Fact]
        public void Disease_HeardAboutAnotherHouseholdsSite_BecomesALocationAvoidanceNorm_ThatTheTruthDoesNotSupport()
        {
            S8Rig r = S8Rig.Calm(4UL, null);
            int sufferer = r.AliveMember(2, 0);
            int site = r.Pop.HouseholdOf(sufferer);
            int listener = 0;
            for (int h = 1; h <= r.Pop.HouseholdCount && listener == 0; h++) { if (h != site && r.AliveMember(h, 0) > 0) listener = r.AliveMember(h, 0); }
            int home = r.Pop.HouseholdOf(listener);
            int e = r.Inject(EventType.IllnessOnset, site, new int[] { sufferer }, 700, listener, MemorySource.Heard, 400, 300);
            r.Days(20);
            int id = r.Norms.FindNorm(NormScope.Household, home, NormType.Avoidance, site);
            Assert.True(id > 0);
            Assert.Equal(e, r.Norms.OriginOf(id));
            Assert.Equal(NormStatus.Active, r.Norms.StatusOf(id));
            Assert.Equal(0, r.Norms.Truth(id));     // 那里现在没有人生病
            Assert.True(r.Norms.ResidentVersion(id) >= r.Params.GapThreshold, "旧的发病处在居民印象里仍然不安全");
            Assert.Equal(InvestigationOutcome.Correct, r.Norms.Investigate(id, InvestigationMethod.Environment, r.GlobalDay));
        }

        [Fact]
        public void Skill_Milestones_BecomeAWorkNormCandidate_ThatFavorsTheBestJob()
        {
            S8Rig r = S8Rig.Calm(4UL, null);
            int person = r.AliveMember(5, 0);
            int h = r.Pop.HouseholdOf(person);
            r.Inject(EventType.SkillGrowth, h, new int[] { person }, 300, person, MemorySource.Firsthand, 300, 0);
            r.Inject(EventType.SkillGrowth, h, new int[] { person }, 300, person, MemorySource.Firsthand, 300, 0);
            r.Days(1);
            int id = r.Norms.FindNorm(NormScope.Household, h, NormType.Work, 0);
            Assert.True(id > 0, "技能经历应成为工作/教育候选规范");
            Assert.Equal(NormStatus.Candidate, r.Norms.StatusOf(id));
            r.Days(15);
            Assert.Equal(NormStatus.Active, r.Norms.StatusOf(id));
            int best = 1;
            int bestSkill = -1;
            for (int j = 1; j <= Job.Count; j++)
            {
                int s = r.Pop.Skill(person, j - 1);
                if (s > bestSkill) { bestSkill = s; best = j; }
            }
            long bonus = r.Norms.JobAdjust(person, best);
            Assert.True(bonus > 0);
            for (int j = 1; j <= Job.Count; j++) { if (j != best) Assert.True(r.Norms.JobAdjust(person, j) < bonus); }
        }

        [Fact]
        public void Death_FromDisease_LeavesAHouseholdTendency_ThroughMemoryAndStory()
        {
            S8Rig r = S8Rig.Create(8UL, delegate (LifecycleParams p)
            {
                p.AgeHazard = 0; p.CollapseHazard = 0; p.SeverityThreshold = 0; p.SeverityHazard = 100000; p.BirthChance10k = 0;
            }, HealthFixture.Harsh(), 0, null);
            r.Days(80);
            Assert.True(r.Life.DeathsTotal > 0, "测试前提：恶劣环境下应有人病死");
            int found = 0;
            for (int id = 1; id <= r.Norms.Count; id++)
            {
                if (r.Norms.OwnerOf(id) == 0 || r.Norms.ContextOf(id) < 10 || r.Norms.ContextOf(id) >= 100) continue;
                found++;
                int origin = r.Norms.OriginOf(id);
                Assert.Equal(EventType.Death, r.Records.Log.TypeOf(origin));
                int person = r.Records.Log.ParticipantAt(origin, 0);
                Assert.Equal(r.Norms.ContextOf(id), 10 + r.Life.CauseAt(person, 0));
                Assert.NotEqual(Cause.Age, r.Life.CauseAt(person, 0));
                Assert.True(r.Records.Stories.Find(r.Norms.OwnerOf(id), origin) >= 0 || r.Norms.SourceCount(id) > 1, "规范的来源在家户故事里");
            }
            Assert.True(found > 0, "死亡经由死因链和记忆应产生家户的规范候选");
        }

        // ---------- 社区规范 ----------

        [Fact]
        public void SameNorm_InEnoughHouseholds_FormsACommunityNorm()
        {
            S8Rig r = S8Rig.Calm(4UL, null);
            int sufferer = r.AliveMember(2, 0);
            int site = r.Pop.HouseholdOf(sufferer);
            List<int> listeners = new List<int>();
            for (int h = 1; h <= r.Pop.HouseholdCount && listeners.Count < 2; h++) { if (h != site && r.AliveMember(h, 0) > 0) listeners.Add(r.AliveMember(h, 0)); }
            Assert.Equal(2, listeners.Count);
            for (int i = 0; i < 2; i++) r.Inject(EventType.IllnessOnset, site, new int[] { sufferer }, 700, listeners[i], MemorySource.Heard, 400, 300);
            Assert.Equal(0, r.Norms.FindNorm(NormScope.Community, 0, NormType.Avoidance, site));
            r.Days(40);
            int community = r.Norms.FindNorm(NormScope.Community, 0, NormType.Avoidance, site);
            Assert.True(community > 0);
            Assert.Equal(0, r.Norms.OwnerOf(community));
            Assert.True(r.Norms.SupportsOf(community) >= r.Params.CommunityMin);
            Assert.Equal(NormStatus.Active, r.Norms.StatusOf(community));
            Assert.True(r.Norms.SourceCount(community) >= 1);
        }

        [Fact]
        public void CommunityNorm_Actions_CostEveryHousehold()
        {
            S8Rig r = S8Rig.Calm(4UL, null);
            int sufferer = r.AliveMember(2, 0);
            int site = r.Pop.HouseholdOf(sufferer);
            List<int> listeners = new List<int>();
            for (int h = 1; h <= r.Pop.HouseholdCount && listeners.Count < 2; h++) { if (h != site && r.AliveMember(h, 0) > 0) listeners.Add(r.AliveMember(h, 0)); }
            for (int i = 0; i < 2; i++) r.Inject(EventType.IllnessOnset, site, new int[] { sufferer }, 700, listeners[i], MemorySource.Heard, 400, 300);
            r.Days(40);
            int community = r.Norms.FindNorm(NormScope.Community, 0, NormType.Avoidance, site);
            Assert.True(community > 0 && r.Norms.Noticed(community));
            int[] before = new int[r.Pop.HouseholdCount];
            for (int h = 1; h <= before.Length; h++) before[h - 1] = r.Life.Hardship(h);
            Assert.True(r.Norms.Act(community, NormAction.Reject, 0, r.GlobalDay));
            for (int h = 1; h <= before.Length; h++) Assert.True(r.Life.Hardship(h) > before[h - 1], "家户 " + h + " 应分担社区规范的代价");
        }

        // ---------- 调查 ----------

        [Fact]
        public void Investigation_MethodsProduceEvidence_ConfidenceGrows_AndTheDailyLimitHolds()
        {
            S8Rig r = Active(null);
            int id = FloodNorm(r);
            Dry(r);
            int h = r.ExposedHousehold;
            Assert.Equal(0, r.Norms.PlayerConfidence(id));
            Assert.Equal(-1, r.Norms.KnownTruth(id));
            int hardship = r.Life.Hardship(h);
            Assert.Equal(InvestigationOutcome.Confirm, r.Norms.Investigate(id, InvestigationMethod.Memory, r.GlobalDay));
            Assert.Equal(r.Params.GainMemory, r.Norms.PlayerConfidence(id));
            Assert.Equal(r.Norms.ResidentVersion(id), r.Norms.KnownResident(id));
            Assert.True(r.Life.Hardship(h) > hardship, "访谈居民本身有一点社会成本");
            int c1 = r.Norms.PlayerConfidence(id);
            int outcome = r.Norms.Investigate(id, InvestigationMethod.Terrain, r.GlobalDay);
            Assert.Equal(InvestigationOutcome.Correct, outcome);
            Assert.True(r.Norms.PlayerConfidence(id) > c1);
            Assert.True(r.Norms.KnownTruth(id) >= 0);
            Assert.True(r.Norms.Investigate(id, InvestigationMethod.Events, r.GlobalDay) >= 0);
            int c3 = r.Norms.PlayerConfidence(id);
            Assert.True(c3 < 1000);
            Assert.Equal(-1, r.Norms.Investigate(id, InvestigationMethod.Environment, r.GlobalDay));   // 每天最多 InvestigatePerDay 次
            Assert.Equal(3, r.Norms.InvestigationCount(id));
            Assert.Equal(3, r.Norms.EvidenceCount);
            r.Days(1);
            Assert.True(r.Norms.Investigate(id, InvestigationMethod.Environment, r.GlobalDay) >= 0);
            Assert.True(r.Norms.PlayerConfidence(id) > c3);
            Assert.Equal(r.Norms.Truth(id), r.Norms.KnownTruth(id));
            for (int i = 0; i < r.Norms.EvidenceCount; i++)
            {
                Assert.Equal(id, r.Norms.EvidenceNorm(i));
                Assert.InRange(r.Norms.EvidenceConfidence(i), 0, 1000);
            }
        }

        [Fact]
        public void Investigation_OfTheEventRecord_ConfirmsWhenResidentsMatch_AndCorrectsWhenTheyDoNot()
        {
            S8Rig r = Active(null);
            int id = FloodNorm(r);
            int outcome = r.Norms.Investigate(id, InvestigationMethod.Events, r.GlobalDay);
            int gap = r.Norms.ResidentVersion(id) - r.Norms.EvidenceValue(0);
            Assert.Equal(Math.Abs(gap) >= r.Params.GapThreshold ? InvestigationOutcome.Correct : InvestigationOutcome.Confirm, outcome);
            Assert.Equal(r.Norms.ResidentVersion(id), r.Norms.EvidenceResident(0));
        }

        [Fact]
        public void Investigation_OfFloodEvents_FindsASeasonalPattern_AndProposesACommunityCandidate()
        {
            S8Rig r = S8Rig.Calm(3UL, null);
            r.Flood();
            r.Flood();
            r.Days(12);
            int id = FloodNorm(r);
            Assert.True(r.Norms.Noticed(id));
            Assert.Equal(0, r.Norms.FindNorm(NormScope.Community, 0, NormType.Seasonal, 100));
            Assert.True(r.Norms.Investigate(id, InvestigationMethod.Events, r.GlobalDay) >= 0);
            int proposed = r.Norms.EvidenceNewNorm(0);
            Assert.True(proposed > 0, "两场同季节的洪水应提示季节性候选规范");
            Assert.Equal(NormType.Seasonal, r.Norms.TypeOf(proposed));
            Assert.Equal(NormScope.Community, r.Norms.ScopeOf(proposed));
            Assert.Equal(NormStatus.Candidate, r.Norms.StatusOf(proposed));
            Assert.Equal(1, r.Norms.SourceCount(proposed));
            Assert.Equal(EventType.Flood, r.Records.Log.TypeOf(r.Norms.OriginOf(proposed)));
            // 同一个模式不会重复提议
            r.Days(1);
            Assert.True(r.Norms.Investigate(id, InvestigationMethod.Events, r.GlobalDay) >= 0);
            Assert.Equal(0, r.Norms.EvidenceNewNorm(1));
        }

        [Fact]
        public void Investigation_OfTheEnvironment_CanProposeACommunityCandidate_WhenTheDangerIsReal()
        {
            // 把"现实危险"的门槛降到 0，只为让这条路径可以被确定性地触发；门槛本身是设计参数
            // 同时把形成社区规范所需的家户数调到上限，避免社区规范自然形成而占掉这条提议
            S8Rig r = Active(delegate (NormParams p) { p.DangerThreshold = 0; p.CommunityMin = 64; });
            int id = FloodNorm(r);
            Assert.Equal(0, r.Norms.FindNorm(NormScope.Community, 0, NormType.Avoidance, 0));
            Assert.True(r.Norms.Investigate(id, InvestigationMethod.Environment, r.GlobalDay) >= 0);
            int proposed = r.Norms.EvidenceNewNorm(0);
            Assert.True(proposed > 0);
            Assert.Equal(NormScope.Community, r.Norms.ScopeOf(proposed));
            Assert.Equal(r.Norms.OriginOf(id), r.Norms.OriginOf(proposed));
        }

        // ---------- 存档 ----------

        private static byte[] Save(S8Rig r)
        {
            using (MemoryStream ms = new MemoryStream())
            {
                using (BinaryWriter w = new BinaryWriter(ms, System.Text.Encoding.UTF8, true)) { r.Norms.Serialize(new BinarySerializer(w)); }
                return ms.ToArray();
            }
        }

        private static void Load(S8Rig r, byte[] bytes)
        {
            using (MemoryStream ms = new MemoryStream(bytes, false))
            using (BinaryReader reader = new BinaryReader(ms)) { r.Norms.Serialize(new BinarySerializer(reader)); }
        }

        private static S8Rig Busy()
        {
            S8Rig r = Active(null);
            int id = FloodNorm(r);
            Dry(r);
            r.Norms.Investigate(id, InvestigationMethod.Environment, r.GlobalDay);
            r.Norms.Act(id, NormAction.Accept, 0, r.GlobalDay);
            int household, holder, newcomer, e;
            Prepare(r, out household, out holder, out newcomer, out e);
            Transition(r, household, newcomer);
            r.Days(2);
            Assert.True(r.Norms.TransmissionCount > 0);
            return r;
        }

        [Fact]
        public void Serialize_RoundTripsEverything_AndTheDigestIsStable()
        {
            S8Rig r = Busy();
            byte[] bytes = Save(r);
            ulong digest = r.Norms.Digest();
            int norms = r.Norms.Count;
            int evidence = r.Norms.EvidenceCount;
            int transmissions = r.Norms.TransmissionCount;
            int history = r.Norms.HistoryCount;
            r.Days(5);
            Assert.NotEqual(digest, r.Norms.Digest());
            Load(r, bytes);
            Assert.Equal(digest, r.Norms.Digest());
            Assert.Equal(bytes, Save(r));
            Assert.Equal(norms, r.Norms.Count);
            Assert.Equal(evidence, r.Norms.EvidenceCount);
            Assert.Equal(transmissions, r.Norms.TransmissionCount);
            Assert.Equal(history, r.Norms.HistoryCount);
        }

        [Fact]
        public void CorruptedNormSection_IsRejected_AndTheLiveStateIsLeftUntouched()
        {
            S8Rig r = Busy();
            byte[] good = Save(r);
            ulong before = r.Norms.Digest();
            int[][] cases = new int[][]
            {
                new int[] { 0, 999 },            // 人数
                new int[] { 4, 999 },            // 家户数
                new int[] { 8, 999999 },         // 规范条数
                new int[] { 12, 99999 },         // 历史条数
                new int[] { 24, -1 },            // 已处理天数
                new int[] { 28, 2000000000 },    // 扫描位置
                new int[] { 60, 5000 },          // 年内日
                new int[] { 76, 9 },             // 第一条规范类型
                new int[] { 80, 7 },             // 范围
                new int[] { 92, 2000000000 },    // 起源事件
                new int[] { 96, 0 },             // 来源条数
                new int[] { 104, 5000 },         // 强度
                new int[] { 108, 9 },            // 状态
                new int[] { 112, 9 }             // 立场
            };
            for (int i = 0; i < cases.Length; i++)
            {
                byte[] bad = S7Fixture.Poke4(good, cases[i][0], cases[i][1]);
                Assert.Throws<InvalidDataException>(() => Load(r, bad));
                Assert.True(before == r.Norms.Digest(), "第 " + i + " 个损坏用例拒绝后规范状态被改动");
            }
            byte[] truncated = new byte[good.Length / 2];
            Array.Copy(good, truncated, truncated.Length);
            Assert.ThrowsAny<Exception>(() => Load(r, truncated));
            Assert.Equal(before, r.Norms.Digest());
            Load(r, good);
            Assert.Equal(before, r.Norms.Digest());
        }

        [Fact]
        public void SameSeedSameHistory_GivesTheSameNorms_AndDifferentSeedsDiffer()
        {
            S8Rig a = Busy();
            S8Rig b = Busy();
            Assert.Equal(a.Norms.Digest(), b.Norms.Digest());
            S8Rig c = S8Rig.Calm(5UL, null);
            if (c.Base.Water.WetCells > 0) { c.Flood(); c.Days(12); }
            Assert.NotEqual(a.Norms.Digest(), c.Norms.Digest());
        }

        [Fact]
        public void Constructor_RejectsNulls_AndStepDayIsIdempotentlyBounded()
        {
            S8Rig r = S8Rig.Calm(3UL, null);
            Assert.Throws<ArgumentNullException>(() => new NormModel(null, RecordsFixture.Params(), r.Pop, r.Base.Health, r.Records, r.Life, r.Base.Space, r.Base.Water));
            Assert.Throws<ArgumentNullException>(() => new NormModel(r.Params, null, r.Pop, r.Base.Health, r.Records, r.Life, r.Base.Space, r.Base.Water));
            Assert.Throws<ArgumentNullException>(() => new NormModel(r.Params, RecordsFixture.Params(), null, r.Base.Health, r.Records, r.Life, r.Base.Space, r.Base.Water));
            Assert.Throws<ArgumentOutOfRangeException>(() => r.Norms.StrengthOf(1));
            Assert.Throws<ArgumentOutOfRangeException>(() => r.Norms.HasInherited(0));
            r.Days(400);
            Assert.Equal(400, r.Norms.ProcessedDays);
            Assert.Equal(0, r.Norms.DroppedNorms);
        }
    }
}
