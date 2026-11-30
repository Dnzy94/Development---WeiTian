using System;
using Colony.Core.Kernel;

namespace Colony.Core.Population
{
    /// <summary>
    /// 人口参数（只含数据，不含 JSON 依赖）。字段与 population.json 一一对应。
    /// 初始人口、年龄、健康、体力、家户大小与技能的取值范围是游戏设计参数，当前数值是暂定的占位值，不是最终设计。
    /// 年龄单位：年（每年 360 天，与世界日历一致）；健康、体力、技能是 0 到 1000 的相对量。
    /// </summary>
    public sealed class PopulationParams
    {
        public const int MaxSupportedPopulation = 1000;
        public const int MaxSkillCount = 16;
        public const int MaxAgeYears = 200;

        // initial
        public int CountMin;
        public int CountMax;
        public int AgeMinYears;
        public int AgeMaxYears;
        public int HealthMin;
        public int HealthMax;
        public int StaminaMin;
        public int StaminaMax;

        // household
        public int HouseholdSizeMin;
        public int HouseholdSizeMax;

        // skills
        public int SkillCount;
        public int SkillMin;
        public int SkillMax;

        /// <summary>只拒绝会导致崩溃、越界或违反 0 到 1000 相对量约定的取值；人口设计上的合理性不在这里判断。</summary>
        public void Validate()
        {
            if (CountMin < 1 || CountMin > CountMax || CountMax > MaxSupportedPopulation)
                throw new ArgumentException("初始人口范围必须满足 1 <= count_min <= count_max <= " + MaxSupportedPopulation);
            if (AgeMinYears < 0 || AgeMinYears > AgeMaxYears || AgeMaxYears > MaxAgeYears)
                throw new ArgumentException("初始年龄范围必须满足 0 <= age_min_years <= age_max_years <= " + MaxAgeYears);
            RequireVitalRange(HealthMin, HealthMax, "health");
            RequireVitalRange(StaminaMin, StaminaMax, "stamina");
            if (HouseholdSizeMin < 1 || HouseholdSizeMin > HouseholdSizeMax || HouseholdSizeMax > MaxSupportedPopulation)
                throw new ArgumentException("家户大小范围必须满足 1 <= size_min <= size_max <= " + MaxSupportedPopulation);
            if (SkillCount < 1 || SkillCount > MaxSkillCount)
                throw new ArgumentException("skills.count 必须在 1 到 " + MaxSkillCount + " 之间");
            RequireVitalRange(SkillMin, SkillMax, "skills.initial");
        }

        private static void RequireVitalRange(int min, int max, string name)
        {
            if (min < 0 || min > max || max > PopulationModel.MaxVital)
                throw new ArgumentException(name + " 的范围必须满足 0 <= min <= max <= " + PopulationModel.MaxVital);
        }

        /// <summary>全部人口参数的指纹（FNV-1a 64，顺序固定）。存档写入它，读档时校验。</summary>
        public ulong Fingerprint()
        {
            HashSerializer h = new HashSerializer();
            int v = CountMin; h.Serialize(ref v);
            v = CountMax; h.Serialize(ref v);
            v = AgeMinYears; h.Serialize(ref v);
            v = AgeMaxYears; h.Serialize(ref v);
            v = HealthMin; h.Serialize(ref v);
            v = HealthMax; h.Serialize(ref v);
            v = StaminaMin; h.Serialize(ref v);
            v = StaminaMax; h.Serialize(ref v);
            v = HouseholdSizeMin; h.Serialize(ref v);
            v = HouseholdSizeMax; h.Serialize(ref v);
            v = SkillCount; h.Serialize(ref v);
            v = SkillMin; h.Serialize(ref v);
            v = SkillMax; h.Serialize(ref v);
            return h.Hash;
        }
    }
}
