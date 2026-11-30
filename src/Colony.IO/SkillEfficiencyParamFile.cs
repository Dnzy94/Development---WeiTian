using System.Collections.Generic;
using Colony.Core.Skills;
using Newtonsoft.Json.Linq;

namespace Colony.IO
{
    /// <summary>S11.2 技能效率参数文件（skill_efficiency.json）：curve.s0、curve.s100 … curve.s1000。未登记、缺少、非整数都拒绝。</summary>
    public static class SkillEfficiencyParamFile
    {
        private const string Prefix = "skill_efficiency";

        private static readonly string[] Paths = BuildPaths();

        private static string[] BuildPaths()
        {
            string[] p = new string[SkillEfficiencyParams.Points];
            for (int i = 0; i < p.Length; i++) p[i] = Prefix + ".curve.s" + (i * SkillEfficiencyParams.Step);
            return p;
        }

        public static string[] RegisteredPaths() { return (string[])Paths.Clone(); }

        public static List<string> LeafPaths(JObject root) { return ParamJson.Leaves(Prefix, root); }

        public static SkillEfficiencyParams Read(string path) { return Parse(ParamJson.ReadObject(path)); }

        public static SkillEfficiencyParams Parse(JObject root)
        {
            ParamJson.RequireRegistered(Prefix, root, Paths);
            SkillEfficiencyParams p = new SkillEfficiencyParams();
            for (int i = 0; i < SkillEfficiencyParams.Points; i++)
                p.SpeedAt[i] = ParamJson.GetInt(Prefix, root, "curve", "s" + (i * SkillEfficiencyParams.Step));
            p.Validate();
            return p;
        }
    }
}
