using System;
using Colony.Core.Kernel;

namespace Colony.Core.Workforce
{
    /// <summary>岗位编号（1 开始；0 是未分配）。岗位 j 使用人口技能 j−1：这是 S5 的暂定约定（技能的含义在 S3a 没有定义）。</summary>
    public static class Job
    {
        public const int None = 0;
        public const int Farming = 1;
        public const int Forestry = 2;
        public const int Mining = 3;
        public const int Crafting = 4;
        public const int Textile = 5;
        public const int Cooking = 6;
        public const int Count = 6;

        /// <summary>
        /// C2（ADR-0048）：施工岗位。它在 6 个"技能岗位"之外：没有对应技能（技能下标 = 岗位编号 − 1 的规则不适用），
        /// 不参与技能成长、资格、师徒、正式教育、书、创新与规范。IsValid 仍然只认 1..Count；只有装配了建造系统的劳动力模型
        /// （WorkforceModel.HasConstruction）才接受这个编号。
        /// </summary>
        public const int Construction = 7;

        /// <summary>技能岗位（1..Count）：岗位编号 − 1 就是技能下标。施工岗位不是技能岗位。</summary>
        public static bool IsValid(int job) { return job >= 1 && job <= Count; }
    }

    /// <summary>
    /// 劳动力参数（只含数据）：各岗位的默认配额与优先级、上岗的最低技能、健康与体力门槛、家户照料约束、每天最多新分配几人、匹配效用的权重。
    /// 全部是游戏设计参数，当前数值是暂定的占位值。
    /// </summary>
    public sealed class WorkforceParams
    {
        public const int MaxQuota = 64;
        public const int MaxPriority = 100;

        public int[] DefaultQuota = new int[Job.Count];
        public int[] DefaultPriority = new int[Job.Count];
        public int[] MinSkill = new int[Job.Count];

        public int MinHealth;
        public int MinStamina;
        /// <summary>总严重度超过它的人当天不能干活（0 表示有任何病都不能）。</summary>
        public int MaxSickSeverity;
        /// <summary>家户抚养负担（千分比）达到它时，家户要留出 CareReserve 个劳动者照料家人，不分配工作。</summary>
        public int CareLoadPermille;
        public int CareReserve;
        public int MaxMovesPerDay;
        public int SkillWeight;
        public int StaminaWeight;
        public int HealthWeight;

        public void Validate()
        {
            for (int j = 0; j < Job.Count; j++)
            {
                string n = "job" + (j + 1) + ".";
                Range(DefaultQuota[j], 0, MaxQuota, n + "default_quota");
                Range(DefaultPriority[j], 1, MaxPriority, n + "default_priority");
                Range(MinSkill[j], 0, 1000, n + "min_skill");
            }
            Range(MinHealth, 0, 1000, "fit.min_health");
            Range(MinStamina, 0, 1000, "fit.min_stamina");
            Range(MaxSickSeverity, 0, 1000, "fit.max_sick_severity");
            Range(CareLoadPermille, 0, 100000, "care.load_permille");
            Range(CareReserve, 0, 8, "care.reserve");
            Range(MaxMovesPerDay, 0, 1000, "match.max_moves_per_day");
            Range(SkillWeight, 0, 1000, "match.skill_weight");
            Range(StaminaWeight, 0, 1000, "match.stamina_weight");
            Range(HealthWeight, 0, 1000, "match.health_weight");
            if (SkillWeight + StaminaWeight + HealthWeight < 1) throw new ArgumentException("match 权重之和必须大于 0");
        }

        private static void Range(long value, long min, long max, string name)
        {
            if (value < min || value > max) throw new ArgumentException(name + " 必须在 " + min + " 到 " + max + " 之间");
        }

        public ulong Fingerprint()
        {
            HashSerializer h = new HashSerializer();
            int v;
            for (int j = 0; j < Job.Count; j++)
            {
                v = DefaultQuota[j]; h.Serialize(ref v);
                v = DefaultPriority[j]; h.Serialize(ref v);
                v = MinSkill[j]; h.Serialize(ref v);
            }
            v = MinHealth; h.Serialize(ref v);
            v = MinStamina; h.Serialize(ref v);
            v = MaxSickSeverity; h.Serialize(ref v);
            v = CareLoadPermille; h.Serialize(ref v);
            v = CareReserve; h.Serialize(ref v);
            v = MaxMovesPerDay; h.Serialize(ref v);
            v = SkillWeight; h.Serialize(ref v);
            v = StaminaWeight; h.Serialize(ref v);
            v = HealthWeight; h.Serialize(ref v);
            return h.Hash;
        }
    }
}
