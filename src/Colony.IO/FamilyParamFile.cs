using Colony.Core.Population;
using Newtonsoft.Json.Linq;

namespace Colony.IO
{
    /// <summary>
    /// 初始家庭生成参数（content/family.json，K2 / DD-011）的读取与登记。全部是游戏设计参数（暂定值）。
    /// 成年年龄不在这个文件里：装配层用 needs.json 的 child_max_years + 1 设置 <see cref="FamilyParams.AdultMinYears"/>。
    /// （放在独立文件而不是 population.json：population.json 被冻结夹具 population_v0 锁定。）
    /// </summary>
    public static class FamilyParamFile
    {
        private const string Prefix = "family";
        private static readonly string[] Paths =
        {
            "family.parent.min_age_at_birth_years", "family.parent.mother_max_age_gap", "family.parent.father_max_age_gap", "family.parent.single_parent_allowed",
            "family.parent.adult_child_max_years", "family.parent.max_children",
            "family.partner.min_age_years", "family.partner.max_age_gap", "family.partner.share_permille",
            "family.reproduction.couple_chance_per_10k",
        };

        public static string[] RegisteredPaths() { return (string[])Paths.Clone(); }

        /// <param name="adultMinYears">成年年龄（needs.json：child_max_years + 1）。</param>
        /// <param name="householdCapacity">开局住宅容量（construction.json：housing.initial_home_capacity）。</param>
        public static FamilyParams Read(string path, int adultMinYears, int householdCapacity)
        {
            return Parse(ParamJson.ReadObject(path), adultMinYears, householdCapacity);
        }

        public static FamilyParams Parse(JObject root, int adultMinYears, int householdCapacity)
        {
            ParamJson.RequireRegistered(Prefix, root, Paths);
            FamilyParams p = new FamilyParams();
            p.AdultMinYears = adultMinYears;
            p.HouseholdCapacity = householdCapacity;
            p.AdultChildMaxYears = ParamJson.GetInt(Prefix, root, "parent", "adult_child_max_years");
            p.MaxChildrenPerParent = ParamJson.GetInt(Prefix, root, "parent", "max_children");
            p.ParentMinAgeAtBirth = ParamJson.GetInt(Prefix, root, "parent", "min_age_at_birth_years");
            p.MotherMaxAgeGap = ParamJson.GetInt(Prefix, root, "parent", "mother_max_age_gap");
            p.FatherMaxAgeGap = ParamJson.GetInt(Prefix, root, "parent", "father_max_age_gap");
            p.SingleParentAllowed = ParamJson.GetInt(Prefix, root, "parent", "single_parent_allowed");
            p.PartnerMinAgeYears = ParamJson.GetInt(Prefix, root, "partner", "min_age_years");
            p.PartnerMaxAgeGap = ParamJson.GetInt(Prefix, root, "partner", "max_age_gap");
            p.PartnerSharePermille = ParamJson.GetInt(Prefix, root, "partner", "share_permille");
            p.CoupleBirthChance10k = ParamJson.GetInt(Prefix, root, "reproduction", "couple_chance_per_10k");
            p.Validate();
            return p;
        }
    }
}
