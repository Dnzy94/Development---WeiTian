using System.Collections.Generic;
using Colony.Core.Skills;
using Newtonsoft.Json.Linq;

namespace Colony.IO
{
    /// <summary>S11.7 创新参数文件（innovation.json）。未登记、缺少、非整数都拒绝。全部数值暂定（Provisional / Not User Frozen）。</summary>
    public static class InnovationParamFile
    {
        private const string Prefix = "innovation";

        private static readonly string[] Paths = new string[]
        {
            "innovation.tier1.min_skill",
            "innovation.tier2.min_skill",
            "innovation.tier3.min_skill",
            "innovation.progress.threshold_days",
            "innovation.factor.talent_permille",
            "innovation.factor.qualification_permille",
            "innovation.factor.book_permille",
            "innovation.roll.chance_permille",
            "innovation.effect.tier_bonus_permille",
            "innovation.use.min_skill"
        };

        public static string[] RegisteredPaths() { return (string[])Paths.Clone(); }

        public static List<string> LeafPaths(JObject root) { return ParamJson.Leaves(Prefix, root); }

        public static InnovationParams Read(string path) { return Parse(ParamJson.ReadObject(path)); }

        public static InnovationParams Parse(JObject root)
        {
            ParamJson.RequireRegistered(Prefix, root, Paths);
            InnovationParams p = new InnovationParams();
            for (int t = 1; t <= InnovationParams.MaxTiers; t++) p.TierMinSkill[t - 1] = ParamJson.GetInt(Prefix, root, "tier" + t, "min_skill");
            p.ThresholdDays = ParamJson.GetInt(Prefix, root, "progress", "threshold_days");
            p.TalentFactorPermille = ParamJson.GetInt(Prefix, root, "factor", "talent_permille");
            p.QualificationFactorPermille = ParamJson.GetInt(Prefix, root, "factor", "qualification_permille");
            p.BookFactorPermille = ParamJson.GetInt(Prefix, root, "factor", "book_permille");
            p.ChancePermille = ParamJson.GetInt(Prefix, root, "roll", "chance_permille");
            p.TierBonusPermille = ParamJson.GetInt(Prefix, root, "effect", "tier_bonus_permille");
            p.UseMinSkill = ParamJson.GetInt(Prefix, root, "use", "min_skill");
            p.Validate();
            return p;
        }
    }
}
