using System.Collections.Generic;
using Colony.Core.Agriculture;
using Newtonsoft.Json.Linq;

namespace Colony.IO
{
    /// <summary>
    /// 农业参数文件（agriculture.json）的读取与登记。独立于 ParamFiles / ParamCatalog（冻结）。
    /// 全部是游戏设计参数（暂定值，不是最终设计）。库存参数单位与需求系统同一量纲，取值须在 int 范围内。
    /// </summary>
    public static class AgricultureParamFile
    {
        private const string Prefix = "agriculture";
        private static readonly string[] StockNames = new string[] { "food", "seed", "fuel", "timber", "fiber", "lumber", "cloth", "tools", "clothing" };
        private static readonly string[] CropKeys = new string[] { "sow_start_doy", "sow_end_doy", "growth_days", "min_grow_temp_01c", "frost_kill_01c", "flood_kill_depth_mm", "base_yield", "seed_per_field", "seed_share_permille", "depletion_permille" };

        private static readonly string[] Paths = BuildPaths();

        private static string[] BuildPaths()
        {
            List<string> paths = new List<string>();
            paths.Add("agriculture.fields.count");
            paths.Add("agriculture.fields.initial_rest");
            paths.Add("agriculture.fields.min_sow_rest");
            paths.Add("agriculture.fields.idle_recovery_per_day");
            paths.Add("agriculture.labor.actions_per_worker");
            paths.Add("agriculture.yield.fert_floor");
            paths.Add("agriculture.yield.dry_moisture");
            paths.Add("agriculture.yield.drought_penalty_per_day");
            paths.Add("agriculture.yield.flood_penalty_per_day");
            paths.Add("agriculture.yield.late_penalty_per_day");
            paths.Add("agriculture.yield.repeat_penalty");
            paths.Add("agriculture.yield.max_ripe_wait_days");
            for (int c = 0; c < AgricultureParams.CropCount; c++)
            {
                for (int k = 0; k < CropKeys.Length; k++) paths.Add("agriculture.crop" + c + "." + CropKeys[k]);
            }
            for (int k = 0; k < StockNames.Length; k++) paths.Add("agriculture.stock." + StockNames[k]);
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

        public static AgricultureParams Read(string path)
        {
            return Parse(ParamJson.ReadObject(path));
        }

        public static AgricultureParams Parse(JObject root)
        {
            ParamJson.RequireRegistered(Prefix, root, Paths);
            AgricultureParams p = new AgricultureParams();
            p.FieldCount = G(root, "fields", "count");
            p.InitialRest = G(root, "fields", "initial_rest");
            p.MinSowRest = G(root, "fields", "min_sow_rest");
            p.IdleRecoveryPerDay = G(root, "fields", "idle_recovery_per_day");
            p.ActionsPerWorker = G(root, "labor", "actions_per_worker");
            p.FertFloor = G(root, "yield", "fert_floor");
            p.DryMoisture = G(root, "yield", "dry_moisture");
            p.DroughtPenaltyPerDay = G(root, "yield", "drought_penalty_per_day");
            p.FloodPenaltyPerDay = G(root, "yield", "flood_penalty_per_day");
            p.LatePenaltyPerDay = G(root, "yield", "late_penalty_per_day");
            p.RepeatPenalty = G(root, "yield", "repeat_penalty");
            p.MaxRipeWaitDays = G(root, "yield", "max_ripe_wait_days");
            for (int c = 0; c < AgricultureParams.CropCount; c++)
            {
                string s = "crop" + c;
                p.SowStartDoy[c] = G(root, s, "sow_start_doy");
                p.SowEndDoy[c] = G(root, s, "sow_end_doy");
                p.GrowthDays[c] = G(root, s, "growth_days");
                p.MinGrowTemp01C[c] = G(root, s, "min_grow_temp_01c");
                p.FrostKill01C[c] = G(root, s, "frost_kill_01c");
                p.FloodKillDepthMm[c] = G(root, s, "flood_kill_depth_mm");
                p.BaseYield[c] = G(root, s, "base_yield");
                p.SeedPerField[c] = G(root, s, "seed_per_field");
                p.SeedSharePermille[c] = G(root, s, "seed_share_permille");
                p.DepletionPermille[c] = G(root, s, "depletion_permille");
            }
            for (int k = 0; k < StockNames.Length; k++) p.InitialStock[k] = G(root, "stock", StockNames[k]);
            p.Validate();
            return p;
        }

        private static int G(JObject root, string section, string key)
        {
            return ParamJson.GetInt(Prefix, root, section, key);
        }
    }
}
