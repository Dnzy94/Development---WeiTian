using System.Collections.Generic;
using Colony.Core.Skills;
using Newtonsoft.Json.Linq;

namespace Colony.IO
{
    /// <summary>S11.6 书籍参数文件（books.json）。未登记、缺少、非整数都拒绝。全部数值暂定（Provisional / Not User Frozen）。</summary>
    public static class BookParamFile
    {
        private const string Prefix = "books";

        private static readonly string[] Paths = new string[]
        {
            "books.author.min_skill",
            "books.author.min_age_years",
            "books.author.qualification_bonus",
            "books.writing.days",
            "books.writing.share_permille",
            "books.writing.min_quality",
            "books.writing.improvement",
            "books.reading.min_age_years",
            "books.reading.progress",
            "books.reading.cap_skill",
            "books.course.book_bonus_permille"
        };

        public static string[] RegisteredPaths() { return (string[])Paths.Clone(); }

        public static List<string> LeafPaths(JObject root) { return ParamJson.Leaves(Prefix, root); }

        public static BookParams Read(string path) { return Parse(ParamJson.ReadObject(path)); }

        public static BookParams Parse(JObject root)
        {
            ParamJson.RequireRegistered(Prefix, root, Paths);
            BookParams p = new BookParams();
            p.AuthorMinSkill = ParamJson.GetInt(Prefix, root, "author", "min_skill");
            p.AuthorMinAgeYears = ParamJson.GetInt(Prefix, root, "author", "min_age_years");
            p.QualificationBonus = ParamJson.GetInt(Prefix, root, "author", "qualification_bonus");
            p.WritingDays = ParamJson.GetInt(Prefix, root, "writing", "days");
            p.WritingSharePermille = ParamJson.GetInt(Prefix, root, "writing", "share_permille");
            p.MinQuality = ParamJson.GetInt(Prefix, root, "writing", "min_quality");
            p.Improvement = ParamJson.GetInt(Prefix, root, "writing", "improvement");
            p.ReaderMinAgeYears = ParamJson.GetInt(Prefix, root, "reading", "min_age_years");
            p.ReadingProgress = ParamJson.GetInt(Prefix, root, "reading", "progress");
            p.ReadingCapSkill = ParamJson.GetInt(Prefix, root, "reading", "cap_skill");
            p.CourseBookBonusPermille = ParamJson.GetInt(Prefix, root, "course", "book_bonus_permille");
            p.Validate();
            return p;
        }
    }
}
