using System;
using Colony.Core.Kernel;
using Colony.Core.Workforce;

namespace Colony.Core.Skills
{
    /// <summary>
    /// S11.5 正式教育参数（只含数据），字段与 content/formal_education.json 一一对应（ADR-0035）。
    /// 学校是最小接口：座位数（0 = 没有学校）。每个岗位一门基础课程（按岗位编号 jobN 配置，不硬编码职业名称）。
    /// 教师资格、授课产能损失、学生资格、座位与距离都复用 S6 education.json；这里只放正式课程特有的数值。
    /// 所有数值 Provisional / Not User Frozen。全部课程关闭或座位为 0 时，与 S11.4 行为相同。
    /// </summary>
    public sealed class FormalEducationParams
    {
        /// <summary>school.seats：学校每天能接收的正式课程学生数（S6 课堂里真实上课的学生中按人 ID 先到先得）。0 = 没有学校。暂定 12。</summary>
        public int SchoolSeats;
        /// <summary>course.min_age_years：正式课程学生的最低年龄。暂定 12。</summary>
        public int MinAgeYears;
        /// <summary>course.teacher_min_skill：正式课程教师在该行业的最低技能（高于 S6 临时授课的门槛）。暂定 250。</summary>
        public int TeacherMinSkill;
        /// <summary>jobN.lesson_days：岗位 N 的基础课程需要的真实上课日数（0 = 没有这门课）。暂定 120。下标 = 岗位编号 − 1。</summary>
        public int[] LessonDays = new int[Job.Count];

        public static FormalEducationParams Neutral() { return new FormalEducationParams(); }

        public bool IsNeutral
        {
            get
            {
                if (SchoolSeats == 0) return true;
                for (int i = 0; i < Job.Count; i++) { if (LessonDays[i] != 0) return false; }
                return true;
            }
        }

        public void Validate()
        {
            Range(SchoolSeats, 0, 10000, "school.seats");
            Range(MinAgeYears, 0, 100, "course.min_age_years");
            Range(TeacherMinSkill, 0, 1000, "course.teacher_min_skill");
            if (LessonDays == null || LessonDays.Length != Job.Count) throw new ArgumentException("formal_education 需要 " + Job.Count + " 门课程");
            for (int i = 0; i < Job.Count; i++) Range(LessonDays[i], 0, 100000, "job" + (i + 1) + ".lesson_days");
        }

        private static void Range(int value, int min, int max, string name)
        {
            if (value < min || value > max) throw new ArgumentException("formal_education." + name + " 必须在 " + min + " 到 " + max + " 之间");
        }

        public ulong Fingerprint()
        {
            HashSerializer h = new HashSerializer();
            int a = SchoolSeats, b = MinAgeYears, c = TeacherMinSkill;
            h.Serialize(ref a);
            h.Serialize(ref b);
            h.Serialize(ref c);
            for (int i = 0; i < Job.Count; i++) { int v = LessonDays[i]; h.Serialize(ref v); }
            return h.Hash;
        }
    }
}
