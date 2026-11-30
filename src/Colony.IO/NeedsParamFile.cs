using System.Collections.Generic;
using Colony.Core.Needs;
using Newtonsoft.Json.Linq;

namespace Colony.IO
{
    /// <summary>
    /// 需求参数文件（needs.json）的读取与登记。独立于 ParamFiles / ParamCatalog（冻结）。
    /// 全部是游戏设计参数（暂定值，不是最终设计）。
    /// </summary>
    public static class NeedsParamFile
    {
        private const string Prefix = "needs";

        private static readonly string[] Paths = new string[]
        {
            "needs.bands.child_max_years", "needs.bands.elderly_min_years",
            "needs.food.child", "needs.food.worker", "needs.food.elderly",
            "needs.water.child", "needs.water.worker", "needs.water.elderly",
            "needs.warmth.cold_threshold_01c", "needs.warmth.fuel_milli_per_person_per_01c", "needs.warmth.fuel_max_milli_per_person"
        };

        public static string[] RegisteredPaths()
        {
            return (string[])Paths.Clone();
        }

        public static List<string> LeafPaths(JObject root)
        {
            return ParamJson.Leaves(Prefix, root);
        }

        public static NeedsParams Read(string path)
        {
            return Parse(ParamJson.ReadObject(path));
        }

        public static NeedsParams Parse(JObject root)
        {
            ParamJson.RequireRegistered(Prefix, root, Paths);
            NeedsParams p = new NeedsParams();
            p.ChildMaxYears = ParamJson.GetInt(Prefix, root, "bands", "child_max_years");
            p.ElderlyMinYears = ParamJson.GetInt(Prefix, root, "bands", "elderly_min_years");
            p.FoodChild = ParamJson.GetInt(Prefix, root, "food", "child");
            p.FoodWorker = ParamJson.GetInt(Prefix, root, "food", "worker");
            p.FoodElderly = ParamJson.GetInt(Prefix, root, "food", "elderly");
            p.WaterChild = ParamJson.GetInt(Prefix, root, "water", "child");
            p.WaterWorker = ParamJson.GetInt(Prefix, root, "water", "worker");
            p.WaterElderly = ParamJson.GetInt(Prefix, root, "water", "elderly");
            p.ColdThreshold01C = ParamJson.GetInt(Prefix, root, "warmth", "cold_threshold_01c");
            p.FuelMilliPerPersonPer01C = ParamJson.GetInt(Prefix, root, "warmth", "fuel_milli_per_person_per_01c");
            p.FuelMaxMilliPerPerson = ParamJson.GetInt(Prefix, root, "warmth", "fuel_max_milli_per_person");
            p.Validate();
            return p;
        }
    }
}
