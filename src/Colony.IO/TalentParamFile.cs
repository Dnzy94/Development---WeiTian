using System.Collections.Generic;
using Colony.Core.Talent;
using Newtonsoft.Json.Linq;

namespace Colony.IO
{
    /// <summary>S11.1 人才参数文件（talent.json）的读取与登记。未登记、缺少、非整数的键都拒绝。</summary>
    public static class TalentParamFile
    {
        private const string Prefix = "talent";

        private static readonly string[] Paths = new string[]
        {
            "talent.innate.chance_permille",
            "talent.innate.cap_permille",
            "talent.effect.learn_speed_permille",
            "talent.effect.skill_cap",
            "talent.effect.teach_permille"
        };

        public static string[] RegisteredPaths() { return (string[])Paths.Clone(); }

        public static List<string> LeafPaths(JObject root) { return ParamJson.Leaves(Prefix, root); }

        public static TalentParams Read(string path) { return Parse(ParamJson.ReadObject(path)); }

        public static TalentParams Parse(JObject root)
        {
            ParamJson.RequireRegistered(Prefix, root, Paths);
            TalentParams p = new TalentParams();
            p.InnateChancePermille = ParamJson.GetInt(Prefix, root, "innate", "chance_permille");
            p.InnateCapPermille = ParamJson.GetInt(Prefix, root, "innate", "cap_permille");
            p.LearnSpeedPermille = ParamJson.GetInt(Prefix, root, "effect", "learn_speed_permille");
            p.SkillCap = ParamJson.GetInt(Prefix, root, "effect", "skill_cap");
            p.TeachPermille = ParamJson.GetInt(Prefix, root, "effect", "teach_permille");
            p.Validate();
            return p;
        }
    }
}
