using System.Collections.Generic;
using Colony.Core.Skills;
using Newtonsoft.Json.Linq;

namespace Colony.IO
{
    /// <summary>S11.3 技能保持参数文件（skill_retention.json）。未登记、缺少、非整数都拒绝。全部数值暂定（Provisional / Not User Frozen）。</summary>
    public static class SkillRetentionParamFile
    {
        private const string Prefix = "skill_retention";

        private static readonly string[] Paths = new string[]
        {
            "skill_retention.retention.grace_days",
            "skill_retention.retention.forget_milli_per_day",
            "skill_retention.retention.specialty_factor_permille",
            "skill_retention.retention.relearn_permille",
            "skill_retention.dual.chance_permille"
        };

        public static string[] RegisteredPaths() { return (string[])Paths.Clone(); }

        public static List<string> LeafPaths(JObject root) { return ParamJson.Leaves(Prefix, root); }

        public static SkillRetentionParams Read(string path) { return Parse(ParamJson.ReadObject(path)); }

        public static SkillRetentionParams Parse(JObject root)
        {
            ParamJson.RequireRegistered(Prefix, root, Paths);
            SkillRetentionParams p = new SkillRetentionParams();
            p.GraceDays = ParamJson.GetInt(Prefix, root, "retention", "grace_days");
            p.ForgetMilliPerDay = ParamJson.GetInt(Prefix, root, "retention", "forget_milli_per_day");
            p.SpecialtyFactorPermille = ParamJson.GetInt(Prefix, root, "retention", "specialty_factor_permille");
            p.RelearnPermille = ParamJson.GetInt(Prefix, root, "retention", "relearn_permille");
            p.DualChancePermille = ParamJson.GetInt(Prefix, root, "dual", "chance_permille");
            p.Validate();
            return p;
        }
    }
}
