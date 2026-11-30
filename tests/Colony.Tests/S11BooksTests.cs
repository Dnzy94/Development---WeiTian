using System;
using System.Collections.Generic;
using System.IO;
using Colony.Core.Education;
using Colony.Core.Kernel;
using Colony.Core.Population;
using Colony.Core.Skills;
using Colony.Core.Talent;
using Colony.Core.Workforce;
using Colony.IO;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Colony.Tests
{
    /// <summary>
    /// S11.6 书籍与知识保存（ADR-0036）：真实写作 → 书（绑定一个行业）→ 作者死亡后仍在 → 后人读书获得有限技能；
    /// 读书不算实践、不授予资格、不能单独完成课程。受控夹具；数值暂定。
    /// </summary>
    public class S11BooksTests
    {
        private static string Content { get { return RepoPaths.Combine("content"); } }
        private static string FixturePath { get { return RepoPaths.Combine("tests", "Fixtures", "books_v0", "books.json"); } }

        private static BookParams Books(int authorMin, int days, int share = 200, int readProgress = 4, int readCap = 400, int courseBonus = 250)
        {
            BookParams b = new BookParams();
            b.AuthorMinSkill = authorMin;
            b.AuthorMinAgeYears = 16;
            b.QualificationBonus = 150;
            b.WritingDays = days;
            b.WritingSharePermille = share;
            b.MinQuality = 100;
            b.Improvement = 50;
            b.ReaderMinAgeYears = 8;
            b.ReadingProgress = readProgress;
            b.ReadingCapSkill = readCap;
            b.CourseBookBonusPermille = courseBonus;
            return b;
        }

        private static TalentParams NoTalent()
        {
            TalentParams t = new TalentParams();
            t.InnateChancePermille = 0;
            t.InnateCapPermille = 80;
            t.LearnSpeedPermille = 1000;
            t.SkillCap = 900;
            t.TeachPermille = 1000;
            return t;
        }

        private static PopulationParams Pop(int n)
        {
            PopulationParams p = PopulationFixture.Params();
            p.CountMin = n;
            p.CountMax = n;
            return p;
        }

        private static FormalEducationParams Formal(int seats, int teacherMin, int days)
        {
            FormalEducationParams f = new FormalEducationParams();
            f.SchoolSeats = seats;
            f.MinAgeYears = 6;
            f.TeacherMinSkill = teacherMin;
            for (int i = 0; i < Job.Count; i++) f.LessonDays[i] = days;
            return f;
        }

        private static S9Chain Chain(ulong seed, BookParams books, PopulationParams pop = null, FormalEducationParams formal = null, SkillRetentionParams retention = null)
        {
            return S9Fixture.BuildChain(seed, 4, S7Fixture.Lifecycle(), HealthFixture.Params(), S8Fixture.Norms(), S9Fixture.External(), 0,
                NoTalent(), null, retention ?? SkillRetentionParams.Neutral(), pop, null, null, formal, books);
        }

        // ---------- 参数文件 ----------

        [Fact]
        public void ParamFile_IsRegistered_ContentEqualsFrozenFixture_AndRejectsBadValues()
        {
            JObject root = JObject.Parse(File.ReadAllText(FixturePath));
            List<string> leaves = BookParamFile.LeafPaths(root);
            List<string> registered = new List<string>(BookParamFile.RegisteredPaths());
            leaves.Sort(StringComparer.Ordinal);
            registered.Sort(StringComparer.Ordinal);
            Assert.Equal(registered, leaves);
            Assert.Equal(File.ReadAllText(FixturePath), File.ReadAllText(Path.Combine(Content, "books.json")));
            JObject bad = (JObject)root.DeepClone();
            bad["writing"]["min_quality"] = 0;
            Assert.Throws<ArgumentException>(() => BookParamFile.Parse(bad));
            bad = (JObject)root.DeepClone();
            bad["reading"]["cap_skill"] = 1001;
            Assert.Throws<ArgumentException>(() => BookParamFile.Parse(bad));
            bad = (JObject)root.DeepClone();
            ((JObject)bad["author"]).Remove("min_skill");
            Assert.Throws<InvalidDataException>(() => BookParamFile.Parse(bad));
            Assert.True(BookParams.Neutral().IsNeutral);
        }

        // ---------- 中性 ----------

        [Fact]
        public void NoWriting_IsIdenticalToS115()
        {
            S9Chain plain = Chain(3UL, null);
            S9Chain neutral = Chain(3UL, BookParams.Neutral());
            plain.Sim.Step(4 * 400);
            neutral.Sim.Step(4 * 400);
            Assert.Equal(plain.Sim.Oracle.Get<PopulationOracleView>().Digest(), neutral.Sim.Oracle.Get<PopulationOracleView>().Digest());
            Assert.Equal(plain.Sim.Oracle.Get<EducationOracleView>().Digest(), neutral.Sim.Oracle.Get<EducationOracleView>().Digest());
            Assert.Equal(0, neutral.Skills.Library.BookCount);
        }

        // ---------- 作者资格：技能 OR 资格 ----------

        [Fact]
        public void Authors_NeedHighSkill_OrTheQualification()
        {
            S9Chain c = Chain(5UL, Books(700, 10));
            LibraryModel lib = c.Skills.Library;
            PopulationOracleView pop = c.Sim.Oracle.Get<PopulationOracleView>();
            int adult = -1;
            for (int id = 1; id <= pop.PersonCount && adult < 0; id++)
                if (pop.HouseholdOf(id) != 0 && pop.IsAlive(id) && pop.AgeDays(id) / 360 >= 20 && pop.Skill(id, Job.Mining - 1) < 700) adult = id;
            Assert.True(adult > 0);
            Assert.False(lib.CanAuthor(adult, Job.Mining));                          // 技能不够、没有资格：不能写
            Assert.Equal(SpecializationModel.GrantOk, c.Skills.Model.GrantQualification(adult, Job.Mining));
            Assert.True(lib.CanAuthor(adult, Job.Mining));                           // 有资格：可以写（不要求"教授"）
            Assert.False(lib.CanAuthor(adult, Job.Textile));                         // 资格只对自己的行业有效
            Assert.Equal(pop.Skill(adult, Job.Mining - 1) + 150 > 1000 ? 1000 : pop.Skill(adult, Job.Mining - 1) + 150, lib.QualityOf(adult, Job.Mining));
        }

        // ---------- 写书是真实行为：占用时间、写满才成书、记录内容 ----------

        [Fact]
        public void Writing_TakesRealDays_CostsCapacity_AndRecordsTheBook()
        {
            BookParams b = Books(150, 8, 300);
            S9Chain c = Chain(7UL, b, Pop(60));
            LibraryModel lib = c.Skills.Library;
            EducationModel e = c.Education.Model;
            PopulationOracleView pop = c.Sim.Oracle.Get<PopulationOracleView>();
            int writer = 0, job = 0;
            for (int day = 0; day < 30 && writer == 0; day++)
            {
                c.Sim.Step(4);
                for (int j = 1; j <= Job.Count && writer == 0; j++) { if (lib.WriterOf(j) != 0) { writer = lib.WriterOf(j); job = j; } }
            }
            Assert.True(writer > 0, "前提：受控夹具中应有人开始写书");
            Assert.Equal(0, lib.BookCount);
            int expected = 1000 - e.TeachingShare(writer) - e.MenteeCount(writer) * S6Fixture.Education().MentorPenaltyPermille - 300;
            Assert.Equal(expected < 0 ? 0 : expected, e.Capacity(writer));           // 写作从本职产能扣除
            int books = 0;
            for (int day = 0; day < 60 && books == 0; day++) { c.Sim.Step(4); books = lib.BookCount; }
            Assert.True(books > 0);
            int id = 1;
            Assert.True(Job.IsValid(lib.BookJob(id)));
            Assert.True(lib.BookQuality(id) >= b.MinQuality && lib.BookQuality(id) <= 1000);
            Assert.True(lib.BookDay(id) >= b.WritingDays - 1);                         // 至少写了 WritingDays 个实际写作日
            Assert.Equal(lib.BookAuthorQualified(id) ? 1 : 0, lib.BookQuality(id) > lib.BookAuthorSkill(id) ? 1 : 0);
            Assert.Equal(lib.BookAuthorSkill(id) + (lib.BookAuthorQualified(id) ? 150 : 0) > 1000 ? 1000 : lib.BookAuthorSkill(id) + (lib.BookAuthorQualified(id) ? 150 : 0), lib.BookQuality(id));
        }

        // ---------- 书比作者活得久；后人读书；数量有界 ----------

        [Fact]
        public void BooksOutliveTheirAuthors_AreNeverLost_AndStayBounded()
        {
            bool outlived = false;
            for (ulong seed = 1; seed <= 4 && !outlived; seed++)
            {
                S9Chain c = Chain(seed, Books(150, 10), Pop(120));
                LibraryModel lib = c.Skills.Library;
                PopulationOracleView pop = c.Sim.Oracle.Get<PopulationOracleView>();
                List<ulong> snapshot = new List<ulong>();
                for (int day = 0; day < 360 * 4; day++)
                {
                    c.Sim.Step(4);
                    Assert.True(lib.BookCount >= snapshot.Count, "书不会消失");
                    for (int i = 0; i < snapshot.Count; i++)
                        Assert.Equal(snapshot[i], (ulong)lib.BookQuality(i + 1) * 100000UL + (ulong)lib.BookAuthor(i + 1)); // 内容不变
                    while (snapshot.Count < lib.BookCount) snapshot.Add((ulong)lib.BookQuality(snapshot.Count + 1) * 100000UL + (ulong)lib.BookAuthor(snapshot.Count + 1));
                    for (int i = 1; i <= lib.BookCount; i++) { if (!pop.IsAlive(lib.BookAuthor(i))) outlived = true; }
                }
                Assert.True(lib.BookCount <= BookParams.MaxBooks);
                // 同一行业的书按写成顺序质量严格提高（"新书必须更好"）
                for (int j = 1; j <= Job.Count; j++)
                {
                    int last = 0;
                    for (int i = 1; i <= lib.BookCount; i++) { if (lib.BookJob(i) == j) { Assert.True(lib.BookQuality(i) > last); last = lib.BookQuality(i); } }
                }
            }
            Assert.True(outlived, "受控夹具中应出现：作者死亡后书仍然存在");
        }

        // ---------- 读书：有限、不算实践、不授予资格 ----------

        [Fact]
        public void Reading_IsBounded_NotPractice_AndNeverGrantsQualification()
        {
            S9Chain c = Chain(9UL, Books(150, 10), Pop(60));
            LibraryModel lib = c.Skills.Library;
            SpecializationModel m = c.Skills.Model;
            PopulationOracleView pop = c.Sim.Oracle.Get<PopulationOracleView>();
            for (int day = 0; day < 360 && lib.BookCount == 0; day++) c.Sim.Step(4);
            Assert.True(lib.BookCount > 0, "前提：应有书");
            long readDays = lib.ReadingDays;
            for (int day = 0; day < 200; day++)
            {
                int alive = pop.AliveCount;
                long before = lib.ReadingDays;
                c.Sim.Step(4);
                Assert.True(lib.ReadingDays - before <= alive, "每人每天最多读一本");
            }
            Assert.True(lib.ReadingDays > readDays);
            for (int id = 1; id <= m.JudgedCount; id++) Assert.Equal(0, m.PrimarySpecialty(id)); // 没有学校：读书不授予资格
        }

        [Fact]
        public void BookProgress_RespectsTheCap_GivesSmallGains_AndIsNotPractice()
        {
            S9Chain c = Chain(11UL, Books(150, 10));
            EducationModel e = c.Education.Model;
            SpecializationModel m = c.Skills.Model;
            PopulationOracleView pop = c.Sim.Oracle.Get<PopulationOracleView>();
            int id = -1;
            for (int p = 1; p <= pop.PersonCount && id < 0; p++) if (pop.IsAlive(p) && pop.HouseholdOf(p) != 0 && pop.Skill(p, 0) < 200) id = p;
            int skill = pop.Skill(id, 0);
            int lastPractice = m.LastPracticeDay(id, 0);
            Assert.Equal(0, e.AddBookProgress(id, 0, 1000, skill));                  // 已达到上限：不涨
            int total = 0;
            for (int i = 0; i < 200; i++) total += e.AddBookProgress(id, 0, 4, 400);
            // 上界：200 × 4 × 1000 千分之一点（离上限越近越少，恢复倍率为中性）/ 每点 100 × 1000 = 8 点；做工同样 200 天约 24 点
            int threshold = S6Fixture.Education().Threshold;
            Assert.True(total >= 1 && total <= 200 * 4 * 1000 / (threshold * 1000), "200 次读书只带来少量技能: " + total);
            Assert.True(pop.Skill(id, 0) <= 400);
            Assert.Equal(lastPractice, m.LastPracticeDay(id, 0));                     // 读书不算实践
        }

        // ---------- 课程：书辅助但不能单独完成 ----------

        [Fact]
        public void Books_HelpCourses_ButCannotGraduateWithoutTeachers()
        {
            // 没有合格的课程教师（门槛 1000）：即使有书也没有任何毕业生
            S9Chain c = Chain(13UL, Books(150, 5), Pop(120), Formal(12, 1000, 5));
            c.Sim.Step(4 * 360 * 2);
            Assert.True(c.Skills.Library.BookCount > 0, "前提：应有书");
            Assert.Equal(0, c.Skills.Model.TotalGraduates);
            // 课程辅助倍率：有书 1250、没书 1000
            LibraryModel lib = c.Skills.Library;
            int withBook = 0;
            for (int j = 1; j <= Job.Count; j++) { if (lib.BestBook(j) != 0) { withBook = j; Assert.Equal(1250, lib.CourseBonusPermille(j)); } else Assert.Equal(1000, lib.CourseBonusPermille(j)); }
            Assert.True(withBook > 0);
        }

        [Fact]
        public void WithTeachersAndBooks_StudentsGraduateNoSlowerThanWithoutBooks()
        {
            S9Chain plain = Chain(15UL, Books(1000, 0), Pop(120), Formal(12, 0, 30));
            S9Chain books = Chain(15UL, Books(150, 5, 0, 0, 0, 1000), Pop(120), Formal(12, 0, 30)); // 写作不占时间、不读书：只看课程辅助
            plain.Sim.Step(4 * 360 * 2);
            books.Sim.Step(4 * 360 * 2);
            Assert.True(books.Skills.Library.BookCount > 0);
            Assert.True(books.Skills.Model.TotalGraduates >= plain.Skills.Model.TotalGraduates);
        }

        // ---------- 存档、回放、拒绝其他参数 ----------

        [Fact]
        public void SaveLoadContinue_WithBooksAndWriting_MatchesUninterrupted_AndOtherParamsAreRejected()
        {
            BookParams b = Books(150, 20);
            S9Chain uninterrupted = Chain(17UL, b, Pop(60));
            S9Chain first = Chain(17UL, b, Pop(60));
            uninterrupted.Sim.Step(4 * 300);
            first.Sim.Step(4 * 300);
            Assert.True(first.Skills.Library.BookCount > 0, "前提：存档时应有书");
            byte[] bytes = SaveBytes.Save(first.Sim);
            S9Chain loaded = Chain(17UL, b, Pop(60));
            SaveBytes.Load(loaded.Sim, bytes);
            Assert.Equal(first.Sim.StateHash(), loaded.Sim.StateHash());
            Assert.Equal(first.Skills.Library.Digest(), loaded.Skills.Library.Digest());
            uninterrupted.Sim.Step(4 * 200);
            loaded.Sim.Step(4 * 200);
            Assert.Equal(uninterrupted.Sim.StateHash(), loaded.Sim.StateHash());
            S9Chain other = Chain(17UL, Books(150, 21), Pop(60));
            Assert.ThrowsAny<Exception>(() => SaveBytes.Load(other.Sim, bytes));
        }

        [Fact]
        public void ProductionChain_DeterministicReplay()
        {
            Simulation a = SettlementFactory.Create(Content, 51UL, 4);
            Simulation b = SettlementFactory.Create(Content, 51UL, 4);
            a.Step(4 * 500);
            b.Step(4 * 500);
            Assert.Equal(a.StateHash(), b.StateHash());
            Simulation replayed = ReplayRunner.Replay(() => SettlementFactory.Create(Content, 51UL, 4), a.CommandLog, a.Tick, null);
            Assert.Equal(a.StateHash(), replayed.StateHash());
        }
    }
}
