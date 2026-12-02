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
            "family.partner.min_age_years", "family.partner.max_age_gap", "family.partner.share_permille",
        };

        public static string[] RegisteredPaths() { return (string[])Paths.Clone(); }

        public static FamilyParams Read(string path, int adultMinYears)
        {
            return Parse(ParamJson.ReadObject(path), adultMinYears);
        }

        public static FamilyParams Parse(JObject root, int adultMinYears)
        {
            ParamJson.RequireRegistered(Prefix, root, Paths);
            FamilyParams p = new FamilyParams();
            p.AdultMinYears = adultMinYears;
            p.ParentMinAgeAtBirth = ParamJson.GetInt(Prefix, root, "parent", "min_age_at_birth_years");
            p.MotherMaxAgeGap = ParamJson.GetInt(Prefix, root, "parent", "mother_max_age_gap");
            p.FatherMaxAgeGap = ParamJson.GetInt(Prefix, root, "parent", "father_max_age_gap");
            p.SingleParentAllowed = ParamJson.GetInt(Prefix, root, "parent", "single_parent_allowed");
            p.PartnerMinAgeYears = ParamJson.GetInt(Prefix, root, "partner", "min_age_years");
            p.PartnerMaxAgeGap = ParamJson.GetInt(Prefix, root, "partner", "max_age_gap");
            p.PartnerSharePermille = ParamJson.GetInt(Prefix, root, "partner", "share_permille");
            p.Validate();
            return p;
        }
    }
}
