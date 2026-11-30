using System.Collections.Generic;
using Colony.Core.Workforce;
using Newtonsoft.Json.Linq;

namespace Colony.IO
{
    /// <summary>劳动力参数文件（workforce.json）的读取与登记。全部是游戏设计参数（暂定值，不是最终设计）。</summary>
    public static class WorkforceParamFile
    {
        private const string Prefix = "workforce";
        private static readonly string[] JobKeys = new string[] { "default_quota", "default_priority", "min_skill" };

        private static readonly string[] Paths = BuildPaths();

        private static string[] BuildPaths()
        {
            List<string> paths = new List<string>();
            for (int j = 1; j <= Job.Count; j++)
            {
                for (int k = 0; k < JobKeys.Length; k++) paths.Add("workforce.job" + j + "." + JobKeys[k]);
            }
            paths.Add("workforce.fit.min_health");
            paths.Add("workforce.fit.min_stamina");
            paths.Add("workforce.fit.max_sick_severity");
            paths.Add("workforce.care.load_permille");
            paths.Add("workforce.care.reserve");
            paths.Add("workforce.match.max_moves_per_day");
            paths.Add("workforce.match.skill_weight");
            paths.Add("workforce.match.stamina_weight");
            paths.Add("workforce.match.health_weight");
            return paths.ToArray();
        }

        public static string[] RegisteredPaths()
        {
            return (string[])Paths.Clone();
        }

        public static List<string> LeafPaths(JObject root)
        {
            return ParamJson.Leaves(Prefix, root);
        }

        public static WorkforceParams Read(string path)
        {
            return Parse(ParamJson.ReadObject(path));
        }

        public static WorkforceParams Parse(JObject root)
        {
            ParamJson.RequireRegistered(Prefix, root, Paths);
            WorkforceParams p = new WorkforceParams();
            for (int j = 0; j < Job.Count; j++)
            {
                string s = "job" + (j + 1);
                p.DefaultQuota[j] = G(root, s, "default_quota");
                p.DefaultPriority[j] = G(root, s, "default_priority");
                p.MinSkill[j] = G(root, s, "min_skill");
            }
            p.MinHealth = G(root, "fit", "min_health");
            p.MinStamina = G(root, "fit", "min_stamina");
            p.MaxSickSeverity = G(root, "fit", "max_sick_severity");
            p.CareLoadPermille = G(root, "care", "load_permille");
            p.CareReserve = G(root, "care", "reserve");
            p.MaxMovesPerDay = G(root, "match", "max_moves_per_day");
            p.SkillWeight = G(root, "match", "skill_weight");
            p.StaminaWeight = G(root, "match", "stamina_weight");
            p.HealthWeight = G(root, "match", "health_weight");
            p.Validate();
            return p;
        }

        private static int G(JObject root, string section, string key)
        {
            return ParamJson.GetInt(Prefix, root, section, key);
        }
    }
}
