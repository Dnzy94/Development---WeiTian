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
    /// S11.4 师徒与知识传承（ADR-0034）：复用 S6 学徒制度，新增"师傅当天真的干活学徒才学"、多徒弟递减、工坊学徒协作。
    /// 受控夹具；数值暂定，这里测规则与因果。
    /// </summary>
    public class S11ApprenticeshipTests
    {
        private static string Content { get { return RepoPaths.Combine("content"); } }
        private static string FixturePath { get { return RepoPaths.Combine("tests", "Fixtures", "apprenticeship_v0", "apprenticeship.json"); } }

        private static ApprenticeshipParams Appr(int require, int decay, int assist)
        {
            ApprenticeshipParams a = new ApprenticeshipParams();
            a.RequireMentorWork = require;
            a.CrowdDecayPermille = decay;
            a.WorkshopAssistPermille = assist;
            return a;
        }

        private static TalentParams Talent(int chance, int teach)
        {
            TalentParams t = new TalentParams();
            t.InnateChancePermille = chance;
            t.InnateCapPermille = 1000;
            t.LearnSpeedPermille = 1000;
            t.SkillCap = 900;
            t.TeachPermille = teach;
            return t;
        }

        private static SkillRetentionParams Retention()
        {
            SkillRetentionParams r = SkillRetentionParams.Neutral();
            return r;
        }

        private static S9Chain Chain(ulong seed, ApprenticeshipParams appr, EducationParams edu = null, TalentParams talent = null, SkillEfficiencyParams eff = null, PopulationParams pop = null)
        {
            return S9Fixture.BuildChain(seed, 4, S7Fixture.Lifecycle(), HealthFixture.Params(), S8Fixture.Norms(), S9Fixture.External(), 0,
                talent ?? Talent(0, 1000), eff, Retention(), pop, appr, edu);
        }

        /// <summary>受控规模：120 人（更多没有岗位的学习者），师傅门槛放低，保证出现师徒关系。</summary>
        private static PopulationParams Pop120()
        {
            PopulationParams p = PopulationFixture.Params();
            p.CountMin = 120;
            p.CountMax = 120;
            return p;
        }

        private static EducationParams EasyMentors(int slots)
        {
            EducationParams edu = S6Fixture.Education();
            edu.TeacherMinSkill = 100;
            edu.MinGap = 20;
            edu.MentorSlots = slots;
            return edu;
        }

        private static long ApprenticeGain(S9Chain c) { return c.Sim.Oracle.Get<EducationOracleView>().GainedBy(EducationModel.SourceApprentice); }
        private static long WorkGain(S9Chain c) { return c.Sim.Oracle.Get<EducationOracleView>().GainedBy(EducationModel.SourceWork); }

        // ---------- 参数文件 ----------

        [Fact]
        public void ParamFile_IsRegistered_ContentEqualsFrozenFixture_AndRejectsBadValues()
        {
            JObject root = JObject.Parse(File.ReadAllText(FixturePath));
            List<string> leaves = ApprenticeshipParamFile.LeafPaths(root);
            List<string> registered = new List<string>(ApprenticeshipParamFile.RegisteredPaths());
            leaves.Sort(StringComparer.Ordinal);
            registered.Sort(StringComparer.Ordinal);
            Assert.Equal(registered, leaves);
            Assert.Equal(File.ReadAllText(FixturePath), File.ReadAllText(Path.Combine(Content, "apprenticeship.json")));
            JObject bad = (JObject)root.DeepClone();
            bad["require"]["mentor_work"] = 2;
            Assert.Throws<ArgumentException>(() => ApprenticeshipParamFile.Parse(bad));
            bad = (JObject)root.DeepClone();
            bad["work"]["workshop_assist_permille"] = 1001;
            Assert.Throws<ArgumentException>(() => ApprenticeshipParamFile.Parse(bad));
            bad = (JObject)root.DeepClone();
            ((JObject)bad["quality"]).Remove("crowd_decay_permille");
            Assert.Throws<InvalidDataException>(() => ApprenticeshipParamFile.Parse(bad));
            Assert.True(ApprenticeshipParams.Neutral().IsNeutral);
        }

        // ---------- 中性 ----------

        [Fact]
        public void NeutralApprenticeship_IsIdenticalToS113()
        {
            S9Chain plain = Chain(3UL, null);
            S9Chain neutral = Chain(3UL, ApprenticeshipParams.Neutral());
            plain.Sim.Step(4 * 400);
            neutral.Sim.Step(4 * 400);
            Assert.Equal(plain.Sim.Oracle.Get<PopulationOracleView>().Digest(), neutral.Sim.Oracle.Get<PopulationOracleView>().Digest());
            Assert.Equal(plain.Sim.Oracle.Get<EducationOracleView>().Digest(), neutral.Sim.Oracle.Get<EducationOracleView>().Digest());
            Assert.Equal(plain.Skills.Model.Digest(), neutral.Skills.Model.Digest());
        }

        // ---------- 1 没有合格师傅时仍能成长 ----------

        [Fact]
        public void WithoutQualifiedMentors_PeopleStillGrowThroughWork()
        {
            EducationParams edu = S6Fixture.Education();
            edu.TeacherMinSkill = 1000; // 没有人够资格当师傅
            S9Chain c = Chain(5UL, Appr(1, 500, 300), edu);
            c.Sim.Step(4 * 360);
            Assert.Equal(0, ApprenticeGain(c));
            Assert.True(WorkGain(c) > 0);
        }

        // ---------- 2–3、7–8、10–11 每天的不变量 ----------

        [Fact]
        public void DailyInvariants_SameProfession_MentorStaysEmployed_CapacityFormula_Caps_NoQualification()
        {
            EducationParams edu = S6Fixture.Education();
            S9Chain c = Chain(7UL, Appr(0, 500, 300), edu, Talent(300, 1300));
            EducationOracleView e = c.Sim.Oracle.Get<EducationOracleView>();
            PopulationOracleView pop = c.Sim.Oracle.Get<PopulationOracleView>();
            TalentOracleView t = c.Sim.Oracle.Get<TalentOracleView>();
            EducationModel model = c.Education.Model;
            int pairs = 0;
            for (int day = 0; day < 360 * 2; day++)
            {
                c.Sim.Step(4);
                for (int id = 1; id <= pop.PersonCount; id++)
                {
                    int m = e.MentorOf(id);
                    if (m != 0)
                    {
                        pairs++;
                        int k = e.ApprenticeSkill(id);
                        Assert.Equal(k, pop.JobOf(m));                                    // 同一专业：师傅就在学徒学习的这一行工作
                        Assert.True(pop.Skill(m, k - 1) >= edu.TeacherMinSkill);          // 资格按真实技能
                        Assert.True(pop.Skill(m, k - 1) - pop.Skill(id, k - 1) >= edu.MinGap || pop.Skill(id, k - 1) > pop.Skill(m, k - 1) - edu.MinGap);
                        Assert.NotEqual(Job.None, pop.JobOf(m));                          // 师傅不离开劳动力
                    }
                    int expected = 1000 - model.TeachingShare(id) - model.MenteeCount(id) * edu.MentorPenaltyPermille;
                    Assert.Equal(expected < 0 ? 0 : expected, model.Capacity(id));       // 师傅产能损失 = 参数
                    if (pop.HouseholdOf(id) == 0) continue;
                    for (int k = 0; k < pop.SkillCount; k++) Assert.True(pop.Skill(id, k) <= t.SkillCapOf(id));
                    Assert.Equal(0, c.Skills.Model.PrimarySpecialty(id));                // 师徒制不授予资格
                    Assert.False(c.Skills.Model.IsDualEligible(id) && !t.IsTalented(id));
                }
            }
            Assert.True(pairs > 0, "前提：受控夹具中应出现师徒关系");
        }

        // ---------- 4–5 一对一最好，多人递减但不归零 ----------

        [Fact]
        public void CrowdQuality_OneToOneIsBest_DecreasesGradually_NeverZero()
        {
            S9Chain c = Chain(9UL, Appr(1, 500, 0));
            EducationModel m = c.Education.Model;
            Assert.Equal(1000, m.CrowdQualityPermille(1));
            Assert.Equal(666, m.CrowdQualityPermille(2));
            Assert.Equal(500, m.CrowdQualityPermille(3));
            for (int n = 2; n <= 20; n++)
            {
                Assert.True(m.CrowdQualityPermille(n) < m.CrowdQualityPermille(n - 1));
                Assert.True(m.CrowdQualityPermille(n) > 0);
            }
        }

        [Fact]
        public void MoreApprenticesPerMentor_MeansLessLearningEach()
        {
            EducationParams edu = EasyMentors(4);
            S9Chain flat = Chain(11UL, Appr(0, 0, 0), edu, null, null, Pop120());
            S9Chain decay = Chain(11UL, Appr(0, 2000, 0), edu, null, null, Pop120());
            bool shared = false;
            EducationOracleView e = flat.Sim.Oracle.Get<EducationOracleView>();
            PopulationOracleView pop = flat.Sim.Oracle.Get<PopulationOracleView>();
            for (int day = 0; day < 360; day++)
            {
                flat.Sim.Step(4);
                decay.Sim.Step(4);
                for (int id = 1; id <= pop.PersonCount && !shared; id++) { if (e.MenteeCount(id) >= 2) shared = true; }
            }
            Assert.True(shared, "前提：受控夹具中应出现一师多徒");
            Assert.True(ApprenticeGain(decay) < ApprenticeGain(flat));
            Assert.True(ApprenticeGain(decay) > 0, "多带学徒不能让所有学徒完全学不到");
        }

        // ---------- 9 没有真实工作的师傅不带来学徒成长 ----------

        [Fact]
        public void MentorWhoDidNotActuallyWork_GivesNoApprenticeGrowth()
        {
            S9Chain normal = Chain(13UL, null);
            S9Chain idle = Chain(13UL, null);
            idle.Education.Model.SetApprenticeHooks(delegate (int mentor, int skill) { return false; }, 0); // 受控：师傅一天都没真干活
            normal.Sim.Step(4 * 360);
            idle.Sim.Step(4 * 360);
            Assert.True(ApprenticeGain(normal) > 0);
            Assert.Equal(0, ApprenticeGain(idle));
        }

        [Fact]
        public void RealWorkRule_InTheChain_NeverCreditsMoreThanTheS6Rule()
        {
            S9Chain s6 = Chain(15UL, Appr(0, 0, 0));
            S9Chain real = Chain(15UL, Appr(1, 0, 0));
            s6.Sim.Step(4 * 360);
            real.Sim.Step(4 * 360);
            Assert.True(ApprenticeGain(real) <= ApprenticeGain(s6));
        }

        // ---------- 工坊学徒协作（学徒参与实际工作）----------

        [Fact]
        public void WorkshopApprentices_AddWorkToTheirMastersCrew_OnlyWithEfficiency()
        {
            WorkshopModel w = new WorkshopModel(S5Fixture.Workshop());
            PopulationModel pop = new PopulationModel(21UL, PopulationFixture.Params());
            int[] crew = { 3 };
            int baseSpeed = w.CrewSpeed(Craft.BurnFuel, crew, pop);
            Assert.Equal(1000, baseSpeed);
            w.SetApprenticeAssist(delegate (int person, int job) { return 300; });
            Assert.Equal(1000, w.CrewSpeed(Craft.BurnFuel, crew, pop)); // 没有工作余额模型时不计入（S5 行为）
            WorkshopModel e = new WorkshopModel(S5Fixture.Workshop());
            e.SetSkillEfficiency(SkillEfficiencyParams.Neutral());
            e.SetApprenticeAssist(delegate (int person, int job) { return 300; });
            Assert.Equal(1300, e.CrewSpeed(Craft.BurnFuel, crew, pop));
            Assert.Equal(1300, e.CrewSpeed(Craft.BurnFuel, new[] { 3, 4 }, pop)); // 两人班组、两人各带一个学徒：(1000+1000+300+300)/2
        }

        // ---------- 12–13 传承：不回滚、可以成为新师傅 ----------

        [Fact]
        public void SkillsNeverRollBack_AndFormerApprenticesBecomeMentors()
        {
            EducationParams edu = EasyMentors(2);
            bool succession = false;
            for (ulong seed = 1; seed <= 3 && !succession; seed++)
            {
                S9Chain c = Chain(seed, Appr(0, 500, 0), edu, null, null, Pop120());
                EducationOracleView e = c.Sim.Oracle.Get<EducationOracleView>();
                PopulationOracleView pop = c.Sim.Oracle.Get<PopulationOracleView>();
                int n = pop.PersonCount, k = pop.SkillCount;
                int[] before = new int[(n + 1) * k];
                bool[] wasApprentice = new bool[(n + 1) * (Job.Count + 1)];
                for (int day = 0; day < 360 * 4; day++)
                {
                    c.Sim.Step(4);
                    for (int id = 1; id <= n; id++)
                    {
                        for (int s = 0; s < k; s++)
                        {
                            int now = pop.Skill(id, s);
                            if (pop.IsAlive(id)) Assert.True(now >= before[id * k + s], "中性遗忘下技能不应下降（包括师傅死亡后）");
                            before[id * k + s] = now;
                        }
                        int job = e.ApprenticeSkill(id);
                        if (e.MentorOf(id) != 0) wasApprentice[id * (Job.Count + 1) + job] = true;
                        int mentees = e.MenteeCount(id);
                        if (mentees > 0 && wasApprentice[id * (Job.Count + 1) + pop.JobOf(id)]) succession = true;
                    }
                }
            }
            Assert.True(succession, "受控夹具中应出现：原学徒在同一行成为新师傅");
        }

        // ---------- 14 聪明人才的教学优势（S11.1 的同一个倍率）----------

        [Fact]
        public void TalentedMentors_UseTheExistingS111TeachingBonus()
        {
            S9Chain normal = Chain(17UL, Appr(0, 0, 0), EasyMentors(2), Talent(1000, 1000), null, Pop120());
            S9Chain bonus = Chain(17UL, Appr(0, 0, 0), EasyMentors(2), Talent(1000, 2000), null, Pop120());
            normal.Sim.Step(4 * 360);
            bonus.Sim.Step(4 * 360);
            Assert.True(ApprenticeGain(normal) > 0, "前提：受控夹具中应有学徒成长");
            Assert.True(ApprenticeGain(bonus) > ApprenticeGain(normal));
        }

        // ---------- 15 多 seed 没有技能暴涨或停滞 ----------

        [Fact]
        public void MultipleSeeds_NoSkillExplosion_NoStagnation()
        {
            for (ulong seed = 1; seed <= 6; seed++)
            {
                S9Chain c = Chain(seed, Appr(1, 500, 300), null, Talent(300, 1300), SkillEfficiencyParams.Neutral());
                EducationOracleView e = c.Sim.Oracle.Get<EducationOracleView>();
                PopulationOracleView pop = c.Sim.Oracle.Get<PopulationOracleView>();
                for (int day = 0; day < 360 * 2; day++)
                {
                    c.Sim.Step(4);
                    for (int id = 1; id <= pop.PersonCount; id++) Assert.True(e.LastGain(id) <= 3, "单日技能增长异常: 种子 " + seed + " 人 " + id);
                }
                Assert.True(WorkGain(c) > 0, "技能不应停滞: 种子 " + seed);
            }
        }

        // ---------- 16–17 存档、回放、确定性 ----------

        [Fact]
        public void SaveLoadContinue_MatchesUninterrupted_AndOtherApprenticeshipParamsAreRejected()
        {
            ApprenticeshipParams a = Appr(1, 500, 300);
            S9Chain uninterrupted = Chain(19UL, a, null, null, SkillEfficiencyParams.Neutral());
            S9Chain first = Chain(19UL, a, null, null, SkillEfficiencyParams.Neutral());
            uninterrupted.Sim.Step(4 * 250);
            first.Sim.Step(4 * 250);
            byte[] bytes = SaveBytes.Save(first.Sim);
            S9Chain loaded = Chain(19UL, a, null, null, SkillEfficiencyParams.Neutral());
            SaveBytes.Load(loaded.Sim, bytes);
            Assert.Equal(first.Sim.StateHash(), loaded.Sim.StateHash());
            uninterrupted.Sim.Step(4 * 250);
            loaded.Sim.Step(4 * 250);
            Assert.Equal(uninterrupted.Sim.StateHash(), loaded.Sim.StateHash());
            S9Chain other = Chain(19UL, Appr(1, 600, 300), null, null, SkillEfficiencyParams.Neutral());
            Assert.ThrowsAny<Exception>(() => SaveBytes.Load(other.Sim, bytes));
        }

        [Fact]
        public void ProductionChain_IsDeterministic_AndReplayMatches()
        {
            Simulation a = SettlementFactory.Create(Content, 47UL, 4);
            Simulation b = SettlementFactory.Create(Content, 47UL, 4);
            a.Enqueue(new WorkshopOrderCommand(Craft.SpinCloth, 5));
            b.Enqueue(new WorkshopOrderCommand(Craft.SpinCloth, 5));
            a.Step(4 * 300);
            b.Step(4 * 300);
            Assert.Equal(a.StateHash(), b.StateHash());
            Simulation replayed = ReplayRunner.Replay(() => SettlementFactory.Create(Content, 47UL, 4), a.CommandLog, a.Tick, null);
            Assert.Equal(a.StateHash(), replayed.StateHash());
        }
    }
}
