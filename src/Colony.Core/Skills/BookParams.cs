using System;
using Colony.Core.Kernel;

namespace Colony.Core.Skills
{
    /// <summary>
    /// S11.6 书籍与知识保存参数（只含数据），字段与 content/books.json 一一对应（ADR-0036）。
    /// 所有数值 Provisional / Not User Frozen。writing.days = 0 时不会写出任何书，读书与课程辅助也就不会发生（与 S11.5 相同）。
    /// </summary>
    public sealed class BookParams
    {
        /// <summary>author.min_skill：没有正式资格的作者需要的该行业技能。暂定 600。</summary>
        public int AuthorMinSkill;
        /// <summary>author.min_age_years：作者最低年龄。暂定 16。</summary>
        public int AuthorMinAgeYears;
        /// <summary>author.qualification_bonus：有该行业正式资格时，书的质量额外加上的点数。暂定 150。</summary>
        public int QualificationBonus;
        /// <summary>writing.days：写完一本书需要的实际写作日（作者当天在世且身体能行才算）。0 = 不写书。暂定 60。</summary>
        public int WritingDays;
        /// <summary>writing.share_permille：写作期间从本职产能扣除的时间（与授课同一公式）。暂定 200。</summary>
        public int WritingSharePermille;
        /// <summary>writing.min_quality：书的最低质量，低于它不值得写。暂定 300。</summary>
        public int MinQuality;
        /// <summary>writing.improvement：新书必须比该行业现有最好的书至少高出这么多质量才会写。暂定 100（限制书的数量，避免雪球）。</summary>
        public int Improvement;
        /// <summary>reading.min_age_years：读书最低年龄。暂定 8。</summary>
        public int ReaderMinAgeYears;
        /// <summary>reading.progress：每天读一本书的学习进度（与 education.work_progress 同一单位）。暂定 4（做工为 12）。</summary>
        public int ReadingProgress;
        /// <summary>reading.cap_skill：读书最多把技能带到这里（且不超过书的质量）。暂定 400。</summary>
        public int ReadingCapSkill;
        /// <summary>course.book_bonus_permille：真实上课当天，如果有该行业的书，课程进度额外增加的千分比。暂定 250。书不能单独完成课程。</summary>
        public int CourseBookBonusPermille;

        /// <summary>一个聚落最多保存的书数（技术上限，有界存档）。</summary>
        public const int MaxBooks = 64;

        public static BookParams Neutral()
        {
            BookParams p = new BookParams();
            p.AuthorMinSkill = 600;
            p.AuthorMinAgeYears = 16;
            p.MinQuality = 300;
            p.Improvement = 1;
            return p;
        }

        public bool IsNeutral { get { return WritingDays == 0; } }

        public void Validate()
        {
            Range(AuthorMinSkill, 0, 1000, "author.min_skill");
            Range(AuthorMinAgeYears, 0, 100, "author.min_age_years");
            Range(QualificationBonus, 0, 1000, "author.qualification_bonus");
            Range(WritingDays, 0, 10000, "writing.days");
            Range(WritingSharePermille, 0, 1000, "writing.share_permille");
            Range(MinQuality, 1, 1000, "writing.min_quality");
            Range(Improvement, 1, 1000, "writing.improvement");
            Range(ReaderMinAgeYears, 0, 100, "reading.min_age_years");
            Range(ReadingProgress, 0, 1000, "reading.progress");
            Range(ReadingCapSkill, 0, 1000, "reading.cap_skill");
            Range(CourseBookBonusPermille, 0, 1000, "course.book_bonus_permille");
        }

        private static void Range(int value, int min, int max, string name)
        {
            if (value < min || value > max) throw new ArgumentException("books." + name + " 必须在 " + min + " 到 " + max + " 之间");
        }

        public ulong Fingerprint()
        {
            HashSerializer h = new HashSerializer();
            int[] v = { AuthorMinSkill, AuthorMinAgeYears, QualificationBonus, WritingDays, WritingSharePermille, MinQuality, Improvement,
                ReaderMinAgeYears, ReadingProgress, ReadingCapSkill, CourseBookBonusPermille, MaxBooks };
            for (int i = 0; i < v.Length; i++) { int x = v[i]; h.Serialize(ref x); }
            return h.Hash;
        }
    }
}
