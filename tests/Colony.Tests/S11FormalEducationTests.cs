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
    /// S11.5 正式教育与专业资格（ADR-0035）：真实上课 → 课程进度 → 毕业 → 授予资格（复用 S11.3 的资格规则）。
    /// 受控夹具；数值暂定，这里测规则与因果。
    /// </summary>
    public class S11FormalEducationTests
    {
        private static string Content { get { return RepoPaths.Combine("content"); } }
        private static string FixturePath { get { return RepoPaths.Combine("tests", "Fixtures", "formal_education_v0", "formal_education.json"); } }

        private static FormalEducationParams Formal(int seats, int minAge, int teacherMin, int days)
        {
            FormalEducationParams f = new FormalEducationParams();
            f.SchoolSeats = seats;
            f.MinAgeYears = minAge;
            f.TeacherMinSkill = teacherMin;
            for (int i = 0; i < Job.Count; i++) f.LessonDays[i] = days;
            return f;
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

        private static SkillRetentionParams Retention(int forget, int dual)
        {
            SkillRetentionParams r = SkillRetentionParams.Neutral();
            r.ForgetMilliPerDay = forget;
            r.GraceDays = 0;
            r.DualChancePermille = dual;
            return r;
        }

        private static PopulationParams Pop120()
        {
            PopulationParams p = PopulationFixture.Params();
            p.CountMin = 120;
            p.CountMax = 120;
            return p;
        }

        private static EducationParams EasyTeachers()
        {
            EducationParams e = S6Fixture.Education();
            e.TeacherMinSkill = 100;
            e.MinGap = 20;
            return e;
        }

        private static S9Chain Chain(ulong seed, FormalEducationParams formal, int talentChance = 0, SkillRetentionParams retention = null,
            PopulationParams pop = null, EducationParams edu = null, ApprenticeshipParams appr = null)
        {
            return S9Fixture.BuildChain(seed, 4, S7Fixture.Lifecycle(), HealthFixture.Params(), S8Fixture.Norms(), S9Fixture.External(), 0,
                Talent(talentChance), null, retention ?? SkillRetentionParams.Neutral(), pop, appr, edu, formal);
        }

        // ---------- 模型级受控夹具 ----------

        private sealed class Bench
        {
            public PopulationModel Pop;
            public TalentModel Talent;
            public SpecializationModel Model;
        }

        private static Bench NewBench(FormalEducationParams formal, SkillRetentionParams retention = null)
        {
            Bench b = new Bench();
            b.Pop = new PopulationModel(21UL, PopulationFixture.Params());
            b.Talent = new TalentModel(21UL, Talent(0), b.Pop, 900);
            b.Talent.JudgeNewPeople(0);
            b.Model = new SpecializationModel(21UL, retention ?? SkillRetentionParams.Neutral(), b.Pop, b.Talent);
            b.Model.JudgeNewPeople();
            b.Model.SetFormalEducation(formal);
            return b;
        }

        private static int Adult(PopulationModel pop, int minYears, int skip)
        {
            for (int id = 1; id <= pop.PersonCount; id++)
            {
                if (pop.HouseholdOf(id) == 0 || !pop.IsAlive(id) || pop.AgeDays(id) / 360 < minYears) continue;
                if (skip-- == 0) return id;
            }
            throw new InvalidOperationException("夹具里没有足够的成年人");
        }

        private static int TeacherFor(PopulationModel pop, int skill, int min, int notId)
        {
            for (int id = 1; id <= pop.PersonCount; id++)
                if (id != notId && pop.HouseholdOf(id) != 0 && pop.IsAlive(id) && pop.Skill(id, skill) >= min) return id;
            throw new InvalidOperationException("夹具里没有合格教师");
        }

        // ---------- 参数文件 ----------

        [Fact]
        public void ParamFile_IsRegistered_ContentEqualsFrozenFixture_AndRejectsBadValues()
        {
            JObject root = JObject.Parse(File.ReadAllText(FixturePath));
            List<string> leaves = FormalEducationParamFile.LeafPaths(root);
            List<string> registered = new List<string>(FormalEducationParamFile.RegisteredPaths());
            leaves.Sort(StringComparer.Ordinal);
            registered.Sort(StringComparer.Ordinal);
            Assert.Equal(registered, leaves);
            Assert.Equal(File.ReadAllText(FixturePath), File.ReadAllText(Path.Combine(Content, "formal_education.json")));
            JObject bad = (JObject)root.DeepClone();
            bad["school"]["seats"] = -1;
            Assert.Throws<ArgumentException>(() => FormalEducationParamFile.Parse(bad));
            bad = (JObject)root.DeepClone();
            bad["course"]["teacher_min_skill"] = 1001;
            Assert.Throws<ArgumentException>(() => FormalEducationParamFile.Parse(bad));
            bad = (JObject)root.DeepClone();
            ((JObject)bad["job3"]).Remove("lesson_days");
            Assert.Throws<InvalidDataException>(() => FormalEducationParamFile.Parse(bad));
            Assert.True(FormalEducationParams.Neutral().IsNeutral);
        }

        // ---------- 1 没有学校时原有系统不变 ----------

        [Fact]
        public void NoSchool_IsIdenticalToS114()
        {
            S9Chain plain = Chain(3UL, null);
            S9Chain noSchool = Chain(3UL, Formal(0, 12, 250, 120));
            plain.Sim.Step(4 * 400);
            noSchool.Sim.Step(4 * 400);
            Assert.Equal(plain.Sim.Oracle.Get<PopulationOracleView>().Digest(), noSchool.Sim.Oracle.Get<PopulationOracleView>().Digest());
            Assert.Equal(plain.Sim.Oracle.Get<EducationOracleView>().Digest(), noSchool.Sim.Oracle.Get<EducationOracleView>().Digest());
            Assert.Equal(0, noSchool.Skills.Model.TotalGraduates);
        }

        // ---------- 2–4 真实上课才有进度 ----------

        [Fact]
        public void LessonEvents_AreOnlyRealLessons_AndSchoolGraduatesStudents()
        {
            S9Chain c = Chain(5UL, Formal(12, 6, 0, 20), 0, null, Pop120(), EasyTeachers());
            EducationModel e = c.Education.Model;
            SpecializationModel m = c.Skills.Model;
            PopulationOracleView pop = c.Sim.Oracle.Get<PopulationOracleView>();
            int lessons = 0;
            e.SetLessonObserver(delegate (int student, int teacher, int skill)
            {
                lessons++;
                Assert.Equal(skill + 1, e.AttendingSkill(student));      // 学生今天真的登记在这门课
                Assert.Equal(teacher, e.AttendingTeacher(student));      // 跟着这位教师
                Assert.Equal(skill + 1, e.TeachingSkill(teacher));       // 教师今天真的在讲这门课
                Assert.True(pop.IsAlive(teacher));
                m.AddLesson(student, teacher, skill, 1000);
            });
            c.Sim.Step(4 * 360);
            Assert.True(lessons > 0, "前提：受控夹具中应有真实课程");
            Assert.True(m.TotalGraduates > 0, "受控夹具中应有毕业生");
        }

        [Fact]
        public void NoLessonOrUnqualifiedTeacher_MeansNoProgress_AndSeatsAreLimited()
        {
            Bench b = NewBench(Formal(2, 10, 200, 5));
            int s1 = Adult(b.Pop, 15, 0), s2 = Adult(b.Pop, 15, 1), s3 = Adult(b.Pop, 15, 2);
            int k = Job.Crafting - 1;
            int weak = -1;
            for (int id = 1; id <= b.Pop.PersonCount && weak < 0; id++) { if (b.Pop.IsAlive(id) && b.Pop.HouseholdOf(id) != 0 && b.Pop.Skill(id, k) < 200) weak = id; }
            Assert.False(b.Model.AddLesson(s1, weak, k, 1000));                     // 教师不具备专业
            Assert.Equal(0, b.Model.CourseProgress(s1, k));
            int teacher = TeacherFor(b.Pop, k, 200, s1);
            Assert.True(b.Model.AddLesson(s1, teacher, k, 1000));
            Assert.True(b.Model.AddLesson(s2, teacher, k, 1000));
            Assert.False(b.Model.AddLesson(s3, teacher, k, 1000));                  // 座位已满
            Assert.Equal(1000, b.Model.CourseProgress(s1, k));
            Assert.Equal(0, b.Model.CourseProgress(s3, k));
            b.Model.EndDay();
            Assert.True(b.Model.AddLesson(s3, teacher, k, 1000));                   // 第二天座位重新可用
            Bench closed = NewBench(Formal(2, 10, 200, 0));
            Assert.False(closed.Model.AddLesson(s1, teacher, k, 1000));              // 没有这门课
        }

        // ---------- 5–7、11 毕业：只授予这门课的资格、普通人只有一个、技能不变 ----------

        [Fact]
        public void Graduation_GrantsOnlyThatCoursesQualification_OnceForNormalPeople_SkillsUntouched()
        {
            Bench b = NewBench(Formal(10, 10, 0, 3));
            int student = Adult(b.Pop, 15, 0);
            int teacher = TeacherFor(b.Pop, Job.Textile - 1, 0, student);
            int[] before = new int[b.Pop.SkillCount];
            for (int s = 0; s < before.Length; s++) before[s] = b.Pop.Skill(student, s);
            for (int d = 0; d < 3; d++) { Assert.True(b.Model.AddLesson(student, teacher, Job.Textile - 1, 1000)); b.Model.EndDay(); }
            Assert.Equal(Job.Textile, b.Model.PrimarySpecialty(student));
            Assert.Equal(2, b.Model.QualificationDay(student, 1));
            Assert.Equal(1, b.Model.Graduates(Job.Textile));
            for (int s = 0; s < before.Length; s++) Assert.Equal(before[s], b.Pop.Skill(student, s)); // 毕业不改变任何技能
            // 普通人不能再拿第二个：别的课程不累计进度
            Assert.False(b.Model.AddLesson(student, teacher, Job.Mining - 1, 1000));
            Assert.False(b.Model.AddLesson(student, teacher, Job.Textile - 1, 1000));
            Assert.Equal(0, b.Model.SecondSpecialty(student));
            Assert.Equal(0, b.Model.CourseProgress(student, Job.Mining - 1));
        }

        [Fact]
        public void TooYoungStudents_DoNotEarnCourseProgress()
        {
            Bench b = NewBench(Formal(10, 100, 0, 3));
            int student = Adult(b.Pop, 0, 0);
            int teacher = TeacherFor(b.Pop, 0, 0, student);
            Assert.False(b.Model.AddLesson(student, teacher, 0, 1000));
        }

        // ---------- 8–9 双专业 ----------

        [Fact]
        public void DualEligible_CanEarnASecondDifferentQualification()
        {
            S9Chain c = Chain(31UL, Formal(10, 10, 0, 3), 1000, Retention(0, 1000), Pop120());
            SpecializationModel m = c.Skills.Model;
            for (int day = 0; day < 360 && m.DualGranted == 0; day++) c.Sim.Step(4);
            Assert.Equal(1, m.DualGranted);
            int dual = -1;
            for (int id = 1; id <= m.JudgedCount; id++) { if (m.IsDualEligible(id)) dual = id; }
            PopulationOracleView pop = c.Sim.Oracle.Get<PopulationOracleView>();
            int teacher = -1;
            for (int id = 1; id <= pop.PersonCount && teacher < 0; id++) { if (id != dual && pop.IsAlive(id) && pop.HouseholdOf(id) != 0) teacher = id; }
            int first = m.PrimarySpecialty(dual) != 0 ? m.PrimarySpecialty(dual) : Job.Farming;
            if (m.PrimarySpecialty(dual) == 0) { for (int i = 0; i < 3; i++) { m.AddLesson(dual, teacher, Job.Farming - 1, 1000); m.EndDay(); } }
            Assert.Equal(first, m.PrimarySpecialty(dual));
            int second = first == Job.Textile ? Job.Mining : Job.Textile;
            Assert.False(m.CanEarnQualification(dual, first));   // 第二专业不能与第一专业相同
            for (int i = 0; i < 3; i++) { Assert.True(m.AddLesson(dual, teacher, second - 1, 1000)); m.EndDay(); }
            Assert.Equal(second, m.SecondSpecialty(dual));
            Assert.False(m.CanEarnQualification(dual, Job.Crafting)); // 两个都满了
        }

        // ---------- 10、14 师徒制不授予资格且仍正常 ----------

        [Fact]
        public void Apprenticeship_StillWorks_AndNeverGrantsQualifications()
        {
            S9Chain c = Chain(7UL, Formal(0, 12, 250, 120), 0, null, Pop120(), EasyTeachers(), ApprenticeshipParams.Neutral());
            c.Sim.Step(4 * 360);
            Assert.True(c.Sim.Oracle.Get<EducationOracleView>().GainedBy(EducationModel.SourceApprentice) > 0);
            SpecializationModel m = c.Skills.Model;
            for (int id = 1; id <= m.JudgedCount; id++) Assert.Equal(0, m.PrimarySpecialty(id));
        }

        // ---------- 12、13、15、16 毕业后仍靠实践成长；产能损失；资格不被撤销 ----------

        [Fact]
        public void AfterGraduation_SkillsGrowOnlyGradually_CapacityFormulaHolds_QualificationsNeverRevoked()
        {
            EducationParams edu = EasyTeachers();
            S9Chain c = Chain(9UL, Formal(12, 6, 0, 15), 0, Retention(3000, 0), Pop120(), edu);
            SpecializationModel m = c.Skills.Model;
            EducationModel e = c.Education.Model;
            PopulationOracleView pop = c.Sim.Oracle.Get<PopulationOracleView>();
            int n = pop.PersonCount, k = pop.SkillCount;
            int[] spec = new int[n + 1];
            int[] prev = new int[(n + 1) * k];
            int grads = 0;
            for (int id = 1; id <= n; id++) for (int s = 0; s < k; s++) prev[id * k + s] = pop.Skill(id, s);
            for (int day = 0; day < 360 * 2; day++)
            {
                c.Sim.Step(4);
                for (int id = 1; id <= n; id++)
                {
                    if (spec[id] != 0) Assert.Equal(spec[id], m.PrimarySpecialty(id)); // 遗忘、死亡、换师傅都不撤销资格
                    if (spec[id] == 0 && m.PrimarySpecialty(id) != 0) grads++;
                    spec[id] = m.PrimarySpecialty(id);
                    for (int s = 0; s < k; s++)
                    {
                        int now = pop.Skill(id, s);
                        Assert.True(now - prev[id * k + s] <= 3, "不能出现技能跳升（毕业不加技能）");
                        prev[id * k + s] = now;
                    }
                    int expected = 1000 - e.TeachingShare(id) - e.MenteeCount(id) * edu.MentorPenaltyPermille;
                    Assert.Equal(expected < 0 ? 0 : expected, e.Capacity(id));
                }
            }
            Assert.True(grads > 0, "前提：受控夹具中应有毕业生");
            Assert.True(m.TotalForgotten > 0, "前提：遗忘确实发生");
        }

        // ---------- 17–20 存档、回放、哈希、参数拒绝 ----------

        [Fact]
        public void SaveLoadContinue_MidCourse_MatchesUninterrupted_AndOtherFormalParamsAreRejected()
        {
            FormalEducationParams f = Formal(12, 6, 0, 40);
            S9Chain uninterrupted = Chain(11UL, f, 0, null, Pop120(), EasyTeachers());
            S9Chain first = Chain(11UL, f, 0, null, Pop120(), EasyTeachers());
            uninterrupted.Sim.Step(4 * 200);
            first.Sim.Step(4 * 200);
            bool midCourse = false;
            for (int id = 1; id <= first.Skills.Model.JudgedCount && !midCourse; id++)
                for (int s = 0; s < 6; s++) if (first.Skills.Model.CourseProgress(id, s) > 0) midCourse = true;
            Assert.True(midCourse, "前提：存档时应有进行中的课程");
            byte[] bytes = SaveBytes.Save(first.Sim);
            S9Chain loaded = Chain(11UL, f, 0, null, Pop120(), EasyTeachers());
            SaveBytes.Load(loaded.Sim, bytes);
            Assert.Equal(first.Sim.StateHash(), loaded.Sim.StateHash());
            uninterrupted.Sim.Step(4 * 200);
            loaded.Sim.Step(4 * 200);
            Assert.Equal(uninterrupted.Sim.StateHash(), loaded.Sim.StateHash());
            S9Chain other = Chain(11UL, Formal(12, 6, 0, 41), 0, null, Pop120(), EasyTeachers());
            Assert.ThrowsAny<Exception>(() => SaveBytes.Load(other.Sim, bytes));
        }

        [Fact]
        public void ProductionChain_DeterministicReplay()
        {
            Simulation a = SettlementFactory.Create(Content, 49UL, 4);
            Simulation b = SettlementFactory.Create(Content, 49UL, 4);
            a.Enqueue(new SetEducationPolicyCommand(1, 500, 3, 200));
            b.Enqueue(new SetEducationPolicyCommand(1, 500, 3, 200));
            a.Step(4 * 400);
            b.Step(4 * 400);
            Assert.Equal(a.StateHash(), b.StateHash());
            Simulation replayed = ReplayRunner.Replay(() => SettlementFactory.Create(Content, 49UL, 4), a.CommandLog, a.Tick, null);
            Assert.Equal(a.StateHash(), replayed.StateHash());
        }

        // ---------- 21 多 seed 没有资格暴涨 ----------

        [Fact]
        public void MultipleSeeds_QualificationsStayBounded()
        {
            FormalEducationParams f = Formal(12, 12, 250, 120);
            for (ulong seed = 1; seed <= 6; seed++)
            {
                S9Chain c = Chain(seed, f, 300, SkillRetentionParams.Neutral());
                c.Sim.Step(4 * 360 * 2);
                SpecializationModel m = c.Skills.Model;
                PopulationOracleView pop = c.Sim.Oracle.Get<PopulationOracleView>();
                int qualified = 0;
                for (int id = 1; id <= m.JudgedCount; id++)
                {
                    if (m.PrimarySpecialty(id) != 0) qualified++;
                    if (m.SecondSpecialty(id) != 0) Assert.True(m.IsDualEligible(id));
                }
                Assert.Equal(m.TotalGraduates, qualified + CountSecond(m));
                // 上界：每天最多 seats 人上课、每门课至少 120 个上课日 → 两年最多 12 × 720 / 120 = 72 人次；实际远低于人数
                Assert.True(m.TotalGraduates <= 12 * 720 / 120);
                Assert.True(qualified <= m.JudgedCount);
                Assert.True(pop.AliveCount > 0);
            }
        }

        private static int CountSecond(SpecializationModel m)
        {
            int n = 0;
            for (int id = 1; id <= m.JudgedCount; id++) { if (m.SecondSpecialty(id) != 0) n++; }
            return n;
        }
    }
}
