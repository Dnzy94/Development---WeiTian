using System;
using Colony.Core.Kernel;

namespace Colony.Core.Education
{
    /// <summary>
    /// 教育与技能成长参数（全部是游戏设计参数，暂定值）。按 (节, 键) 登记在 Names 里，属性按下标读取 V。
    /// PolicyXxx 是开局的教育政策，运行中由玩家命令改变（改后的值存档）。
    /// </summary>
    public sealed class EducationParams
    {
        public const int Count = 30;
        public static readonly string[] Names = new string[]
        {
            "policy.enabled",
            "policy.intensity",
            "policy.priority",
            "policy.cap_permille",
            "growth.skill_cap",
            "growth.threshold",
            "growth.work_progress",
            "growth.teach_progress",
            "growth.apprentice_progress",
            "growth.min_gap",
            "growth.gap_full",
            "eligibility.student_min_years",
            "eligibility.apprentice_min_years",
            "eligibility.student_max_skill",
            "eligibility.teacher_min_skill",
            "eligibility.teacher_min_years",
            "capacity.seats_per_teacher",
            "capacity.mentor_slots",
            "capacity.max_learn_distance",
            "capacity.mentor_penalty_permille",
            "capacity.apprentice_efficiency_permille",
            "capacity.crew_min_permille",
            "match.capacity_weight",
            "match.teacher_skill_weight",
            "match.teacher_stamina_weight",
            "match.teacher_health_weight",
            "match.teacher_distance_weight",
            "match.teacher_load_weight",
            "match.teacher_priority_weight",
            "match.load_decay_permille"
        };
        private static readonly int[] Min = new int[] { 0, 0, 1, 0, 1, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 1, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 };
        private static readonly int[] Max = new int[] { 1, 1000, 100, 1000, 1000, 100000, 10000, 10000, 10000, 1000, 1000, 60, 60, 1000, 1000, 80, 32, 8, 200, 1000, 1000, 1000, 1000000, 10000, 10000, 10000, 1000000, 100000, 10000, 1000 };

        public int[] V = new int[Count];

        /// <summary>教育政策初始是否开启（玩家可用命令改）</summary>
        public int PolicyEnabled { get { return V[0]; } set { V[0] = value; } }
        /// <summary>教师被安排授课时，一天里用于授课的千分比（其余时间做本职）</summary>
        public int PolicyIntensity { get { return V[1]; } set { V[1] = value; } }
        /// <summary>教育在岗位优先级量表上的位置：优先级数字小于它的岗位（更重要）不出教师</summary>
        public int PolicyPriority { get { return V[2]; } set { V[2] = value; } }
        /// <summary>同时授课的教师占全部在岗适合劳动者的千分比上限</summary>
        public int PolicyCapPermille { get { return V[3]; } set { V[3] = value; } }
        /// <summary>练习与教学能把技能练到的上限</summary>
        public int SkillCap { get { return V[4]; } set { V[4] = value; } }
        /// <summary>每涨一点技能需要的进度</summary>
        public int Threshold { get { return V[5]; } set { V[5] = value; } }
        /// <summary>在岗做满一天的进度</summary>
        public int WorkProgress { get { return V[6]; } set { V[6] = value; } }
        /// <summary>听满一天课的进度</summary>
        public int TeachProgress { get { return V[7]; } set { V[7] = value; } }
        /// <summary>跟着师傅干满一天活的进度</summary>
        public int ApprenticeProgress { get { return V[8]; } set { V[8] = value; } }
        /// <summary>师傅/教师技能至少比学生高这么多才能带</summary>
        public int MinGap { get { return V[9]; } set { V[9] = value; } }
        /// <summary>技能差达到这么多时进度全额；越小的差按比例打折</summary>
        public int GapFull { get { return V[10]; } set { V[10] = value; } }
        /// <summary>可以上课的最小年龄（岁）</summary>
        public int StudentMinYears { get { return V[11]; } set { V[11] = value; } }
        /// <summary>可以当学徒的最小年龄（岁）</summary>
        public int ApprenticeMinYears { get { return V[12]; } set { V[12] = value; } }
        /// <summary>目标技能已达到这个值的人不再当学生或学徒</summary>
        public int StudentMaxSkill { get { return V[13]; } set { V[13] = value; } }
        /// <summary>当教师或师傅的最低相关技能</summary>
        public int TeacherMinSkill { get { return V[14]; } set { V[14] = value; } }
        /// <summary>当教师或师傅的最小年龄（岁）</summary>
        public int TeacherMinYears { get { return V[15]; } set { V[15] = value; } }
        /// <summary>每位教师同时教几个学生</summary>
        public int SeatsPerTeacher { get { return V[16]; } set { V[16] = value; } }
        /// <summary>每位师傅同时带几个学徒</summary>
        public int MentorSlots { get { return V[17]; } set { V[17] = value; } }
        /// <summary>学生或学徒的住所到学习地点的最大格子距离</summary>
        public int MaxLearnDistance { get { return V[18]; } set { V[18] = value; } }
        /// <summary>师傅每带一个学徒损失的产能千分比</summary>
        public int MentorPenaltyPermille { get { return V[19]; } set { V[19] = value; } }
        /// <summary>学徒相对正式工人的产出千分比</summary>
        public int ApprenticeEfficiencyPermille { get { return V[20]; } set { V[20] = value; } }
        /// <summary>工坊班组要求的最低产能千分比；低于它的人这一天不能进班组</summary>
        public int CrewMinPermille { get { return V[21]; } set { V[21] = value; } }
        /// <summary>岗位效用里每损失 1000 产能千分比的扣分（授课/带徒的机会成本）</summary>
        public int CapacityWeight { get { return V[22]; } set { V[22] = value; } }
        /// <summary>教师评分：相关技能权重</summary>
        public int TeacherSkillWeight { get { return V[23]; } set { V[23] = value; } }
        /// <summary>教师评分：体力权重</summary>
        public int TeacherStaminaWeight { get { return V[24]; } set { V[24] = value; } }
        /// <summary>教师评分：健康权重</summary>
        public int TeacherHealthWeight { get { return V[25]; } set { V[25] = value; } }
        /// <summary>教师评分：本职工作点到授课地点每格距离的扣分</summary>
        public int TeacherDistanceWeight { get { return V[26]; } set { V[26] = value; } }
        /// <summary>教师评分：近期授课负荷的扣分（轮换）</summary>
        public int TeacherLoadWeight { get { return V[27]; } set { V[27] = value; } }
        /// <summary>教师评分：本职岗位优先级数字每大一点的加分（越不重要越适合抽调）</summary>
        public int TeacherPriorityWeight { get { return V[28]; } set { V[28] = value; } }
        /// <summary>授课负荷每天衰减的千分比</summary>
        public int LoadDecayPermille { get { return V[29]; } set { V[29] = value; } }

        public static int IndexOf(string section, string key)
        {
            string name = section + "." + key;
            for (int i = 0; i < Count; i++) { if (Names[i] == name) return i; }
            return -1;
        }

        public void Validate()
        {
            if (V == null || V.Length != Count) throw new ArgumentException("教育参数数量不对");
            for (int i = 0; i < Count; i++)
            {
                if (V[i] < Min[i] || V[i] > Max[i]) throw new ArgumentException("education." + Names[i] + " 必须在 " + Min[i] + " 到 " + Max[i] + " 之间");
            }
            if (SkillCap < StudentMaxSkill) throw new ArgumentException("education.growth.skill_cap 不能小于 eligibility.student_max_skill");
        }

        public ulong Fingerprint()
        {
            HashSerializer h = new HashSerializer();
            for (int i = 0; i < Count; i++) { int v = V[i]; h.Serialize(ref v); }
            return h.Hash;
        }
    }
}
