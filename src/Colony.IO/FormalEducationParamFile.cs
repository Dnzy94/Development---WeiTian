using System.Collections.Generic;
using Colony.Core.Skills;
using Colony.Core.Workforce;
using Newtonsoft.Json.Linq;

namespace Colony.IO
{
    /// <summary>S11.5 正式教育参数文件（formal_education.json）：school.seats、course.*、job1..job6.lesson_days。未登记、缺少、非整数都拒绝。</summary>
    public static class FormalEducationParamFile
    {
        private const string Prefix = "formal_education";

        private static readonly string[] Paths = BuildPaths();

        private static string[] BuildPaths()
        {
            List<string> p = new List<string>();
            p.Add(Prefix + ".school.seats");
            p.Add(Prefix + ".course.min_age_years");
            p.Add(Prefix + ".course.teacher_min_skill");
            for (int j = 1; j <= Job.Count; j++) p.Add(Prefix + ".job" + j + ".lesson_days");
            return p.ToArray();
        }

        public static string[] RegisteredPaths() { return (string[])Paths.Clone(); }

        public static List<string> LeafPaths(JObject root) { return ParamJson.Leaves(Prefix, root); }

        public static FormalEducationParams Read(string path) { return Parse(ParamJson.ReadObject(path)); }

        public static FormalEducationParams Parse(JObject root)
        {
            ParamJson.RequireRegistered(Prefix, root, Paths);
            FormalEducationParams p = new FormalEducationParams();
            p.SchoolSeats = ParamJson.GetInt(Prefix, root, "school", "seats");
            p.MinAgeYears = ParamJson.GetInt(Prefix, root, "course", "min_age_years");
            p.TeacherMinSkill = ParamJson.GetInt(Prefix, root, "course", "teacher_min_skill");
            for (int j = 1; j <= Job.Count; j++) p.LessonDays[j - 1] = ParamJson.GetInt(Prefix, root, "job" + j, "lesson_days");
            p.Validate();
            return p;
        }
    }
}
