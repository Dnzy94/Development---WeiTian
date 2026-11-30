using System;
using System.Collections.Generic;
using System.IO;
using Colony.Core.Education;
using Colony.Core.Kernel;
using Colony.Core.Population;
using Colony.Core.Skills;
using Colony.Core.Talent;
using Colony.Core.Workforce;
using Colony.Core.Workshop;
using Colony.IO;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Colony.Tests
{
    /// <summary>
    /// S11.3 专业资格、双专业资格、技能保持 / 遗忘。受控夹具：不依赖自然随机碰运气
    /// （双专业用概率 1000 与 120 人的受控规模；遗忘用精确的天数与速度）。数值都是暂定的，这里测规则与因果。
    /// </summary>
    public class S11SkillRetentionTests
    {
        private static string Content { get { return RepoPaths.Combine("content"); } }
        private static string FixturePath { get { return RepoPaths.Combine("tests", "Fixtures", "skill_retention_v0", "skill_retention.json"); } }

        private static SkillRetentionParams Retention(int grace, int forget, int specialty, int relearn, int dual)
        {
            SkillRetentionParams p = new SkillRetentionParams();
            p.GraceDays = grace;
            p.ForgetMilliPerDay = forget;
            p.SpecialtyFactorPermille = specialty;
            p.RelearnPermille = relearn;
            p.DualChancePermille = dual;
            return p;
        }

        private static TalentParams Talent(int chance)
        {
            TalentParams t = new TalentParams();
            t.InnateChancePermille = chance;
            t.InnateCapPermille = 1000;
            t.LearnSpeedPermille = 1500;
            t.SkillCap = 1000;
            t.TeachPermille = 1300;
            return t;
        }

        // ---------- 模型级受控夹具 ----------

        private sealed class Bench
        {
            public PopulationModel Pop;
            public TalentModel Talent;
            public SpecializationModel Model;
        }

        private static Bench NewBench(SkillRetentionParams retention, int talentChance)
        {
            Bench b = new Bench();
            b.Pop = new PopulationModel(21UL, PopulationFixture.Params());
            b.Talent = new TalentModel(21UL, Talent(talentChance), b.Pop, 900);
            b.Talent.JudgeNewPeople(0);
            b.Model = new SpecializationModel(21UL, retention, b.Pop, b.Talent);
            b.Model.JudgeNewPeople();
            return b;
        }

        private static void Days(Bench b, int days) { for (int d = 0; d < days; d++) b.Model.EndDay(); }

        private static void PersonAndSkillAtLeast(PopulationModel pop, int min, out int person, out int skill)
        {
            for (int id = 1; id <= pop.PersonCount; id++)
                for (int k = 0; k < pop.SkillCount; k++)
                    if (pop.HouseholdOf(id) != 0 && pop.IsAlive(id) && pop.Skill(id, k) >= min) { person = id; skill = k; return; }
            throw new InvalidOperationException("夹具里没有足够高的技能");
        }

        // ---------- 参数文件 ----------

        [Fact]
        public void ParamFile_IsRegistered_ContentEqualsFrozenFixture_AndRejectsBadValues()
        {
            JObject root = JObject.Parse(File.ReadAllText(FixturePath));
            List<string> leaves = SkillRetentionParamFile.LeafPaths(root);
            List<string> registered = new List<string>(SkillRetentionParamFile.RegisteredPaths());
            leaves.Sort(StringComparer.Ordinal);
            registered.Sort(StringComparer.Ordinal);
            Assert.Equal(registered, leaves);
            Assert.Equal(File.ReadAllText(FixturePath), File.ReadAllText(Path.Combine(Content, "skill_retention.json")));
            JObject bad = (JObject)root.DeepClone();
            bad["retention"]["relearn_permille"] = 999;
            Assert.Throws<ArgumentException>(() => SkillRetentionParamFile.Parse(bad));
            bad = (JObject)root.DeepClone();
            bad["retention"]["specialty_factor_permille"] = 1001;
            Assert.Throws<ArgumentException>(() => SkillRetentionParamFile.Parse(bad));
            bad = (JObject)root.DeepClone();
            ((JObject)bad["dual"]).Remove("chance_permille");
            Assert.Throws<InvalidDataException>(() => SkillRetentionParamFile.Parse(bad));
            Assert.True(SkillRetentionParams.Neutral().IsNeutral);
        }

        // ---------- 1–5 专业资格 ----------

        [Fact]
        public void NormalPerson_GetsAtMostOneQualification_SkillsUntouched()
        {
            Bench b = NewBench(Retention(240, 50, 400, 1500, 0), 0);
            int id = 1;
            int[] before = new int[b.Pop.SkillCount];
            for (int k = 0; k < before.Length; k++) before[k] = b.Pop.Skill(id, k);
            Assert.Equal(SpecializationModel.GrantOk, b.Model.GrantQualification(id, Job.Farming));
            Assert.Equal(SpecializationModel.GrantAlreadyQualified, b.Model.GrantQualification(id, Job.Farming));
            Assert.Equal(SpecializationModel.GrantNeedsDualEligibility, b.Model.GrantQualification(id, Job.Textile));
            Assert.Equal(SpecializationModel.GrantInvalidJob, b.Model.GrantQualification(id, 0));
            Assert.Equal(SpecializationModel.GrantInvalidJob, b.Model.GrantQualification(id, Job.Count + 1));
            Assert.Equal(Job.Farming, b.Model.PrimarySpecialty(id));
            Assert.Equal(0, b.Model.SecondSpecialty(id));
            for (int k = 0; k < before.Length; k++) Assert.Equal(before[k], b.Pop.Skill(id, k)); // 专业化不清除任何技能
            Assert.True(b.Model.IsSpecialty(id, Job.Farming - 1));
            Assert.False(b.Model.IsSpecialty(id, Job.Textile - 1));
        }

        [Fact]
        public void Qualification_IsIndependentOfSkillValue()
        {
            Bench b = NewBench(Retention(240, 50, 400, 1500, 0), 0);
            int high, k;
            PersonAndSkillAtLeast(b.Pop, 250, out high, out k);
            Assert.Equal(0, b.Model.PrimarySpecialty(high)); // 高技能不会自动获得资格
            Days(b, 30);
            Assert.Equal(0, b.Model.PrimarySpecialty(high));
            int low = -1;
            for (int id = 1; id <= b.Pop.PersonCount && low < 0; id++) { if (b.Pop.IsAlive(id) && b.Pop.Skill(id, Job.Mining - 1) < 50) low = id; }
            Assert.Equal(SpecializationModel.GrantOk, b.Model.GrantQualification(low, Job.Mining)); // 低技能也可以被授予（资格 ≠ 技能值）
            Assert.True(b.Pop.Skill(low, Job.Mining - 1) < 50);
        }

        // ---------- 13–18 遗忘 ----------

        [Fact]
        public void NoForgettingDuringGrace_ThenExactGradualLoss()
        {
            Bench b = NewBench(Retention(30, 250, 400, 1500, 0), 0);
            int id, k;
            PersonAndSkillAtLeast(b.Pop, 100, out id, out k);
            int start = b.Pop.Skill(id, k);
            Days(b, 31); // 第 0..30 天：空闲天数 ≤ 30，不遗忘
            Assert.Equal(start, b.Pop.Skill(id, k));
            int previous = start;
            for (int d = 0; d < 40; d++)
            {
                Days(b, 1);
                int now = b.Pop.Skill(id, k);
                Assert.True(previous - now <= 1, "遗忘必须是渐进的（每天最多 1 点）");
                previous = now;
            }
            Assert.Equal(start - 10, b.Pop.Skill(id, k)); // 40 天 × 0.25 点
            Assert.True(b.Model.ForgetRemainder(id, k) >= 0 && b.Model.ForgetRemainder(id, k) < 1000);
        }

        [Fact]
        public void SubPointRates_AccumulateInsteadOfBeingRoundedAway()
        {
            Bench b = NewBench(Retention(0, 7, 400, 1500, 0), 0);
            int id, k;
            PersonAndSkillAtLeast(b.Pop, 50, out id, out k);
            int start = b.Pop.Skill(id, k);
            Days(b, 1 + 1000); // 第 1..1000 天每天 0.007 点 → 7 点
            Assert.Equal(start - 7, b.Pop.Skill(id, k));
        }

        [Fact]
        public void Practice_KeepsSkill_AndResumingStopsForgetting()
        {
            Bench b = NewBench(Retention(10, 500, 400, 1500, 0), 0);
            int id, k;
            PersonAndSkillAtLeast(b.Pop, 100, out id, out k);
            int start = b.Pop.Skill(id, k);
            for (int d = 0; d < 100; d++) { b.Model.MarkPractice(id, k); b.Model.EndDay(); }
            Assert.Equal(start, b.Pop.Skill(id, k)); // 持续实践：不遗忘
            Days(b, 50);
            int afterPause = b.Pop.Skill(id, k);
            Assert.True(afterPause < start);
            Assert.Equal(1500, b.Model.RelearnPermille(id, k)); // 低于历史最高：重新学习更快
            for (int d = 0; d < 50; d++) { b.Model.MarkPractice(id, k); b.Model.EndDay(); }
            Assert.Equal(afterPause, b.Pop.Skill(id, k)); // 恢复实践：遗忘停止
            Assert.Equal(start, b.Model.PeakSkill(id, k)); // 历史最高保留
        }

        [Fact]
        public void SkillNeverGoesBelowZero()
        {
            Bench b = NewBench(Retention(0, 1000000, 400, 1500, 0), 0);
            Days(b, 30);
            for (int id = 1; id <= b.Pop.PersonCount; id++)
                for (int k = 0; k < b.Pop.SkillCount; k++) Assert.True(b.Pop.Skill(id, k) >= 0);
            Assert.True(b.Model.TotalForgotten > 0);
        }

        [Fact]
        public void FormalSpecialty_ForgetsSlowerThanOrdinarySkills()
        {
            Bench b = NewBench(Retention(0, 500, 400, 1500, 0), 0);
            int id = -1;
            for (int p = 1; p <= b.Pop.PersonCount && id < 0; p++)
                if (b.Pop.IsAlive(p) && b.Pop.Skill(p, Job.Farming - 1) >= 120 && b.Pop.Skill(p, Job.Textile - 1) >= 120) id = p;
            Assert.True(id > 0);
            b.Model.GrantQualification(id, Job.Farming);
            int farm0 = b.Pop.Skill(id, Job.Farming - 1);
            int tex0 = b.Pop.Skill(id, Job.Textile - 1);
            Days(b, 101);
            int farmLoss = farm0 - b.Pop.Skill(id, Job.Farming - 1);
            int texLoss = tex0 - b.Pop.Skill(id, Job.Textile - 1);
            Assert.Equal(50, texLoss);   // 100 天 × 0.5
            Assert.Equal(20, farmLoss);  // 100 天 × 0.5 × 0.4
        }

        [Fact]
        public void TalentSurvivesForgetting()
        {
            Bench b = NewBench(Retention(0, 1000000, 400, 1500, 0), 1000);
            int talented = b.Talent.TalentedAlive;
            Assert.True(talented > 0);
            Days(b, 20);
            Assert.Equal(talented, b.Talent.TalentedAlive);
        }

        // ---------- 6–12 双专业（受控 120 人链路，概率 1000）----------

        private static PopulationParams Pop120()
        {
            PopulationParams p = PopulationFixture.Params();
            p.CountMin = 120;
            p.CountMax = 120;
            return p;
        }

        private static S9Chain Chain(ulong seed, int talentChance, SkillRetentionParams retention, PopulationParams pop)
        {
            return S9Fixture.BuildChain(seed, 4, S7Fixture.Lifecycle(), HealthFixture.Params(), S8Fixture.Norms(), S9Fixture.External(), 0,
                Talent(talentChance), null, retention, pop);
        }

        [Fact]
        public void NormalPeople_NeverBecomeDual_EvenWithCertainChance()
        {
            S9Chain c = Chain(31UL, 0, Retention(240, 50, 400, 1500, 1000), Pop120());
            c.Sim.Step(4 * 360);
            Assert.Equal(0, c.Skills.Model.DualGranted);
        }

        [Fact]
        public void TalentedPeople_GainDualAtGrowthMilestones_CappedAtOnePercent_AndSecondSpecialtyNeedsIt()
        {
            S9Chain c = Chain(31UL, 1000, Retention(240, 50, 400, 1500, 1000), Pop120());
            SpecializationModel m = c.Skills.Model;
            PopulationOracleView pop = c.Sim.Oracle.Get<PopulationOracleView>();
            Assert.Equal(1, m.DualCap); // floor(120 / 100)
            // 推进到第一次授予为止（受控：120 人全部聪明、概率 1000；授予必然发生在技能成长里程碑上）
            for (int day = 0; day < 360 && m.DualGranted == 0; day++) c.Sim.Step(4);
            Assert.Equal(1, m.DualGranted);
            // 上限在授予的那一刻检查：floor(在世人数 / 100)（之后有人死亡不撤销资格，见 ADR-0033）
            Assert.True((long)m.DualAlive * 100 <= (long)pop.AliveCount, "授予时双专业者不能超过在世人口的 1%");
            int dual = -1;
            for (int id = 1; id <= m.JudgedCount; id++) { if (m.IsDualEligible(id)) dual = id; }
            Assert.True(c.Sim.Oracle.Get<TalentOracleView>().IsTalented(dual));
            Assert.True(m.DualDay(dual) > 0);
            // 资格 ≠ 已掌握两个专业：获得双专业资格时没有任何专业
            Assert.Equal(0, m.PrimarySpecialty(dual));
            Assert.Equal(SpecializationModel.GrantOk, m.GrantQualification(dual, Job.Farming));
            Assert.Equal(SpecializationModel.GrantOk, m.GrantQualification(dual, Job.Textile));
            Assert.Equal(SpecializationModel.GrantBothFilled, m.GrantQualification(dual, Job.Mining));
            // 两个专业分别实践：只实践农业，纺织照样（更慢地）遗忘；资格不被撤销
            int tex0 = pop.Skill(dual, Job.Textile - 1);
            for (int day = 0; day < 400 && pop.IsAlive(dual); day++) { m.MarkPractice(dual, Job.Farming - 1); c.Sim.Step(4); }
            // 上限已用满：之后不会再授予第二个（在世人数仍在 100–199 之间时）
            if (pop.IsAlive(dual) && pop.AliveCount < 200) Assert.Equal(1, m.DualGranted);
            Assert.True(m.IsDualEligible(dual));
            Assert.Equal(Job.Textile, m.SecondSpecialty(dual));
            Assert.True(m.LastPracticeDay(dual, Job.Farming - 1) >= m.Day - 1);
            if (tex0 > 0) Assert.True(pop.Skill(dual, Job.Textile - 1) <= tex0);
        }

        [Fact]
        public void PopulationDecline_NeverRevokesDual_AndPausesNewGrantsUntilTheCapAllowsAgain()
        {
            // 已确认的 Game Design Decision（ADR-0033）：1% 只在授予时检查；既有资格永久保留；超限时暂停新增授予。
            // 受控夹具：120 人全部聪明、双专业概率 1000（判定必然通过，结果只取决于上限）；种子固定、模拟确定。
            S9Chain c = Chain(31UL, 1000, Retention(240, 50, 400, 1500, 1000), Pop120());
            SpecializationModel m = c.Skills.Model;
            PopulationOracleView pop = c.Sim.Oracle.Get<PopulationOracleView>();
            bool[] eligible = new bool[pop.PersonCount + 1];
            int granted = 0;
            int overCapDays = 0;
            for (int day = 0; day < 720; day++)
            {
                int dualBefore = m.DualAlive;
                bool overCapBefore = dualBefore * 100 > pop.AliveCount;
                c.Sim.Step(4);
                for (int id = 1; id <= m.JudgedCount; id++)
                {
                    if (eligible[id]) Assert.True(m.IsDualEligible(id), "双专业资格不能被撤销: 人 " + id);
                    eligible[id] = m.IsDualEligible(id);
                }
                if (m.DualGranted > granted)
                {
                    Assert.Equal(granted + 1, m.DualGranted); // 一天最多一人，且只在上限允许时
                    Assert.False(overCapBefore, "超限期间不能新增授予");
                    Assert.True((long)m.DualAlive * 100 <= (long)pop.AliveCount, "授予时必须满足 在世双专业 ≤ floor(在世人数 / 100)");
                    granted = m.DualGranted;
                }
                if (m.DualAlive * 100 > pop.AliveCount) overCapDays++;
            }
            Assert.True(granted >= 1, "前提：受控夹具中应发生授予");
            Assert.True(overCapDays > 0, "前提：受控夹具中人口应下降到使既有双专业者超过 1%");
        }

        [Fact]
        public void DualJudgement_IsDeterministic()
        {
            S9Chain a = Chain(33UL, 1000, Retention(240, 50, 400, 1500, 500), Pop120());
            S9Chain b = Chain(33UL, 1000, Retention(240, 50, 400, 1500, 500), Pop120());
            a.Sim.Step(4 * 300);
            b.Sim.Step(4 * 300);
            Assert.Equal(a.Skills.Model.Digest(), b.Skills.Model.Digest());
            Assert.Equal(a.Sim.StateHash(), b.Sim.StateHash());
        }

        // ---------- 实践判定（真实工作）----------

        [Fact]
        public void WorkshopPractice_OnlyWhenTheCrewActuallyWorks()
        {
            WorkshopParams wp = S5Fixture.Workshop();
            for (int r = 0; r < Craft.Count; r++) wp.Target[r] = 0;
            WorkshopModel w = new WorkshopModel(wp);
            List<long> calls = new List<long>();
            w.SetPracticeObserver(delegate (int person, int skill) { calls.Add((long)person * 100 + skill); });
            Colony.Core.Agriculture.ResourceModel res = S5Fixture.NewResources();
            PopulationModel pop = new PopulationModel(21UL, PopulationFixture.Params());
            int[][] workers = new int[Job.Count + 1][];
            for (int j = 0; j <= Job.Count; j++) workers[j] = new int[0];
            workers[Job.Forestry] = new int[] { 3 };
            w.StepDay(res, pop, workers); // 没有订单：被分配了岗位也不算实践
            Assert.Empty(calls);
            res.Produce(Colony.Core.Agriculture.ResourceKind.Timber, 100000);
            w.Enqueue(Craft.BurnFuel, 2);
            w.StepDay(res, pop, workers);
            Assert.Equal(new List<long> { 3L * 100 + (Job.Forestry - 1) }, calls);
            calls.Clear();
            workers[Job.Forestry] = new int[0]; // 没人能干：不算任何人实践
            w.StepDay(res, pop, workers);
            Assert.Empty(calls);
        }

        [Fact]
        public void ChainPractice_ComesFromRealWork()
        {
            S9Chain c = Chain(35UL, 0, Retention(240, 50, 400, 1500, 0), null);
            c.Sim.Step(4 * 200);
            SpecializationModel m = c.Skills.Model;
            PopulationOracleView pop = c.Sim.Oracle.Get<PopulationOracleView>();
            bool farmer = false, forester = false;
            for (int id = 1; id <= m.JudgedCount; id++)
            {
                if (m.LastPracticeDay(id, Job.Farming - 1) > 0) farmer = true;
                if (m.LastPracticeDay(id, Job.Forestry - 1) > 0) forester = true;
                for (int k = 0; k < pop.SkillCount; k++) Assert.True(m.LastPracticeDay(id, k) < m.Day);
            }
            Assert.True(farmer, "农事劳动被消耗时，农民应被记为实践");
            Assert.True(forester, "工坊班组开工时，伐木工应被记为实践");
        }

        // ---------- 19 上限 / 21 效率曲线 / 25 中性 ----------

        [Fact]
        public void Caps_AndS112Curve_AreUnchanged()
        {
            SkillEfficiencyParams curve = SkillEfficiencyParamFile.Read(Path.Combine(Content, "skill_efficiency.json"));
            int[] expected = { 1000, 1178, 1299, 1405, 1503, 1595, 1682, 1765, 1846, 1924, 2000 };
            for (int i = 0; i < expected.Length; i++) Assert.Equal(expected[i], curve.SpeedAt[i]);
            S9Chain c = Chain(37UL, 300, Retention(240, 50, 400, 1500, 0), null);
            c.Sim.Step(4 * 360);
            TalentOracleView t = c.Sim.Oracle.Get<TalentOracleView>();
            PopulationOracleView pop = c.Sim.Oracle.Get<PopulationOracleView>();
            for (int id = 1; id <= t.JudgedCount; id++)
                for (int k = 0; k < pop.SkillCount; k++) Assert.True(pop.Skill(id, k) <= t.SkillCapOf(id));
        }

        [Fact]
        public void NeutralRetention_LeavesTheChainIdenticalToNoRetentionSystem()
        {
            S9Chain plain = S9Fixture.BuildChain(39UL, 4, S7Fixture.Lifecycle(), HealthFixture.Params(), S8Fixture.Norms(), S9Fixture.External(), 0, Talent(300));
            S9Chain neutral = Chain(39UL, 300, SkillRetentionParams.Neutral(), null);
            plain.Sim.Step(4 * 400);
            neutral.Sim.Step(4 * 400);
            Assert.Equal(plain.Sim.Oracle.Get<PopulationOracleView>().Digest(), neutral.Sim.Oracle.Get<PopulationOracleView>().Digest());
            Assert.Equal(plain.Sim.Oracle.Get<EducationOracleView>().Digest(), neutral.Sim.Oracle.Get<EducationOracleView>().Digest());
            Assert.Equal(plain.Storage.Resources.Digest(), neutral.Storage.Resources.Digest());
            Assert.Equal(0, neutral.Skills.Model.TotalForgotten);
        }

        [Fact]
        public void Relearning_IsFasterAfterForgetting()
        {
            S9Chain slow = Chain(41UL, 0, Retention(0, 3000, 400, 1000, 0), null);
            S9Chain fast = Chain(41UL, 0, Retention(0, 3000, 400, 3000, 0), null);
            slow.Sim.Step(4 * 360);
            fast.Sim.Step(4 * 360);
            EducationOracleView a = slow.Sim.Oracle.Get<EducationOracleView>();
            EducationOracleView b = fast.Sim.Oracle.Get<EducationOracleView>();
            long ga = a.GainedBy(EducationModel.SourceWork) + a.GainedBy(EducationModel.SourceTeach) + a.GainedBy(EducationModel.SourceApprentice);
            long gb = b.GainedBy(EducationModel.SourceWork) + b.GainedBy(EducationModel.SourceTeach) + b.GainedBy(EducationModel.SourceApprentice);
            Assert.True(gb > ga, "低于历史最高时重新学习应更快: " + gb + " vs " + ga);
        }

        // ---------- 22–24 存档、回放、确定性 ----------

        [Fact]
        public void ChainSaveLoadContinue_MatchesUninterrupted_AndOtherParamsAreRejected()
        {
            SkillRetentionParams r = Retention(30, 400, 400, 1500, 1000);
            S9Chain uninterrupted = Chain(43UL, 1000, r, Pop120());
            S9Chain first = Chain(43UL, 1000, r, Pop120());
            uninterrupted.Sim.Step(4 * 200);
            first.Sim.Step(4 * 200);
            first.Skills.Model.GrantQualification(1, Job.Farming);
            uninterrupted.Skills.Model.GrantQualification(1, Job.Farming);
            byte[] bytes = SaveBytes.Save(first.Sim);
            S9Chain loaded = Chain(43UL, 1000, r, Pop120());
            SaveBytes.Load(loaded.Sim, bytes);
            Assert.Equal(first.Sim.StateHash(), loaded.Sim.StateHash());
            Assert.Equal(Job.Farming, loaded.Skills.Model.PrimarySpecialty(1));
            uninterrupted.Sim.Step(4 * 200);
            loaded.Sim.Step(4 * 200);
            Assert.Equal(uninterrupted.Sim.StateHash(), loaded.Sim.StateHash());
            S9Chain other = Chain(43UL, 1000, Retention(30, 401, 400, 1500, 1000), Pop120());
            Assert.ThrowsAny<Exception>(() => SaveBytes.Load(other.Sim, bytes));
        }

        [Fact]
        public void ProductionChain_SaveLoadContinue_AndReplay()
        {
            Simulation uninterrupted = SettlementFactory.Create(Content, 45UL, 4);
            Simulation first = SettlementFactory.Create(Content, 45UL, 4);
            first.Enqueue(new WorkshopOrderCommand(Craft.BurnFuel, 10));
            uninterrupted.Enqueue(new WorkshopOrderCommand(Craft.BurnFuel, 10));
            uninterrupted.Step(4 * 300);
            first.Step(4 * 300);
            Simulation loaded = SettlementFactory.Create(Content, 45UL, 4);
            SaveBytes.Load(loaded, SaveBytes.Save(first));
            Assert.Equal(first.StateHash(), loaded.StateHash());
            uninterrupted.Step(4 * 100);
            loaded.Step(4 * 100);
            Assert.Equal(uninterrupted.StateHash(), loaded.StateHash());
            Assert.True(uninterrupted.Oracle.Get<SkillsOracleView>().TotalForgotten > 0, "400 天后应当有遗忘发生（宽限 240 天）");
            Simulation replayed = ReplayRunner.Replay(() => SettlementFactory.Create(Content, 45UL, 4), first.CommandLog, first.Tick, null);
            Assert.Equal(first.StateHash(), replayed.StateHash());
        }

        [Fact]
        public void Reader_RejectsSecondSpecialtyWithoutDualEligibility()
        {
            Bench b = NewBench(Retention(240, 50, 400, 1500, 0), 0);
            b.Model.GrantQualification(1, Job.Farming);
            byte[] raw;
            using (MemoryStream ms = new MemoryStream())
            {
                using (BinaryWriter w = new BinaryWriter(ms)) b.Model.Serialize(new BinarySerializer(w));
                raw = ms.ToArray();
            }
            // 布局：人数 技能数 天 已登记(4×4) 累计遗忘(8) 授予数(4) = 28 字节；然后人 1：spec1(4) spec2(4)…
            BitConverter.GetBytes(Job.Textile).CopyTo(raw, 28 + 4);
            Bench c = NewBench(Retention(240, 50, 400, 1500, 0), 0);
            using (MemoryStream ms = new MemoryStream(raw, false))
            using (BinaryReader r = new BinaryReader(ms))
            {
                Assert.Throws<InvalidDataException>(() => c.Model.Serialize(new BinarySerializer(r)));
            }
        }
    }
}
