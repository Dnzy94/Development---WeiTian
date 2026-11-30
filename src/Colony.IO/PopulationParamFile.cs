using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Colony.Core.Population;
using Newtonsoft.Json.Linq;

namespace Colony.IO
{
    /// <summary>
    /// 人口参数文件（population.json）的读取与类别登记。
    /// 它独立于 ParamFiles / ParamCatalog：后两者与冻结的 params_v0 及 param_kinds.json 一一对应（87 项），S3a 不改动它们。
    /// 这里同样强制「每个参数必须登记类别，登记的参数必须在文件里出现」。
    /// 全部人口参数目前都是游戏设计参数（暂定值，不是最终设计）。
    /// </summary>
    public static class PopulationParamFile
    {
        private static readonly string[] Paths = new string[]
        {
            "population.initial.count_min", "population.initial.count_max",
            "population.initial.age_min_years", "population.initial.age_max_years",
            "population.initial.health_min", "population.initial.health_max",
            "population.initial.stamina_min", "population.initial.stamina_max",
            "population.household.size_min", "population.household.size_max",
            "population.skills.count", "population.skills.initial_min", "population.skills.initial_max"
        };

        /// <summary>登记的全部人口参数路径（全部是游戏设计参数）。</summary>
        public static string[] RegisteredPaths()
        {
            return (string[])Paths.Clone();
        }

        public static PopulationParams Read(string path)
        {
            string text = File.ReadAllText(path, Encoding.UTF8);
            JObject root = JToken.Parse(text) as JObject;
            if (root == null) throw new InvalidDataException(path + " 的顶层必须是对象");
            return Parse(root);
        }

        public static PopulationParams Parse(JObject root)
        {
            List<string> leaves = new List<string>();
            AddLeaves("population", root, leaves);
            for (int i = 0; i < leaves.Count; i++)
            {
                if (Array.IndexOf(Paths, leaves[i]) < 0) throw new InvalidDataException("population.json 里有没有登记的参数: " + leaves[i]);
            }
            for (int i = 0; i < Paths.Length; i++)
            {
                if (!leaves.Contains(Paths[i])) throw new InvalidDataException("population.json 缺少登记的参数: " + Paths[i]);
            }

            PopulationParams p = new PopulationParams();
            p.CountMin = Get(root, "initial", "count_min");
            p.CountMax = Get(root, "initial", "count_max");
            p.AgeMinYears = Get(root, "initial", "age_min_years");
            p.AgeMaxYears = Get(root, "initial", "age_max_years");
            p.HealthMin = Get(root, "initial", "health_min");
            p.HealthMax = Get(root, "initial", "health_max");
            p.StaminaMin = Get(root, "initial", "stamina_min");
            p.StaminaMax = Get(root, "initial", "stamina_max");
            p.HouseholdSizeMin = Get(root, "household", "size_min");
            p.HouseholdSizeMax = Get(root, "household", "size_max");
            p.SkillCount = Get(root, "skills", "count");
            p.SkillMin = Get(root, "skills", "initial_min");
            p.SkillMax = Get(root, "skills", "initial_max");
            p.Validate();
            return p;
        }

        /// <summary>文件里的全部叶子参数路径（用于测试对照登记表）。</summary>
        public static List<string> LeafPaths(JObject root)
        {
            List<string> leaves = new List<string>();
            AddLeaves("population", root, leaves);
            return leaves;
        }

        private static void AddLeaves(string prefix, JToken node, List<string> output)
        {
            JObject obj = node as JObject;
            if (obj != null)
            {
                foreach (JProperty property in obj.Properties()) AddLeaves(prefix + "." + property.Name, property.Value, output);
            }
            else
            {
                output.Add(prefix);
            }
        }

        private static int Get(JObject root, string section, string key)
        {
            JObject s = root[section] as JObject;
            JToken token = s == null ? null : s[key];
            string what = "population." + section + "." + key;
            if (token == null || token.Type != JTokenType.Integer) throw new InvalidDataException("参数必须是整数: " + what);
            long value = token.Value<long>();
            if (value < int.MinValue || value > int.MaxValue) throw new InvalidDataException("参数超出 int 范围: " + what);
            return (int)value;
        }
    }
}
