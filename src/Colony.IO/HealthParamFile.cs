using System.Collections.Generic;
using Colony.Core.Health;
using Newtonsoft.Json.Linq;

namespace Colony.IO
{
    /// <summary>
    /// 健康参数文件（health.json）的读取与登记。独立于 ParamFiles / ParamCatalog（冻结）。
    /// 全部是游戏设计参数（暂定值，不是最终设计）。
    /// </summary>
    public static class HealthParamFile
    {
        private const string Prefix = "health";
        private static readonly string[] Diseases = new string[] { "intestinal", "respiratory", "wetland", "nutrition", "wound" };

        private static readonly string[] Paths = BuildPaths();

        private static string[] BuildPaths()
        {
            List<string> paths = new List<string>();
            paths.Add("health.general.regen_per_day");
            paths.Add("health.general.vulnerable_multiplier_permille");
            paths.Add("health.general.incapacitated_severity");
            paths.Add("health.general.sick_pressure_permille_per_sick");
            paths.Add("health.supply.food_permille");
            paths.Add("health.supply.safe_water_permille");
            paths.Add("health.supply.fuel_permille");
            paths.Add("health.intestinal.base_risk10k");
            paths.Add("health.intestinal.unsafe_water_risk10k");
            paths.Add("health.intestinal.flood_risk10k");
            paths.Add("health.intestinal.crowd_threshold");
            paths.Add("health.intestinal.crowd_risk10k_per_extra");
            paths.Add("health.respiratory.base_risk10k");
            paths.Add("health.respiratory.cold_risk10k_per_01c");
            paths.Add("health.respiratory.fuel_protection_permille");
            paths.Add("health.wetland.warm_threshold_01c");
            paths.Add("health.wetland.wet_risk10k_per_cell");
            paths.Add("health.wetland.wet_risk10k_cap");
            paths.Add("health.nutrition.risk10k_at_full_deficit");
            paths.Add("health.nutrition.high_load_permille");
            paths.Add("health.nutrition.high_load_multiplier_permille");
            paths.Add("health.wound.risk10k_worker");
            paths.Add("health.wound.risk10k_other");
            paths.Add("health.wound.infection_rain_01mm");
            paths.Add("health.wound.infected_severity");
            paths.Add("health.wound.infected_drain_permille");
            for (int d = 0; d < Diseases.Length; d++)
            {
                paths.Add("health." + Diseases[d] + ".onset_severity");
                paths.Add("health." + Diseases[d] + ".progress_per_day");
                paths.Add("health." + Diseases[d] + ".recovery_per_day");
                paths.Add("health." + Diseases[d] + ".drain_permille");
            }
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

        public static HealthParams Read(string path)
        {
            return Parse(ParamJson.ReadObject(path));
        }

        public static HealthParams Parse(JObject root)
        {
            ParamJson.RequireRegistered(Prefix, root, Paths);
            HealthParams p = new HealthParams();
            p.RegenPerDay = G(root, "general", "regen_per_day");
            p.VulnerableMultiplierPermille = G(root, "general", "vulnerable_multiplier_permille");
            p.IncapacitatedSeverity = G(root, "general", "incapacitated_severity");
            p.SickPressurePermillePerSick = G(root, "general", "sick_pressure_permille_per_sick");
            p.FoodSupplyPermille = G(root, "supply", "food_permille");
            p.SafeWaterPermille = G(root, "supply", "safe_water_permille");
            p.FuelSupplyPermille = G(root, "supply", "fuel_permille");
            p.IntestinalBaseRisk10k = G(root, "intestinal", "base_risk10k");
            p.IntestinalUnsafeWaterRisk10k = G(root, "intestinal", "unsafe_water_risk10k");
            p.IntestinalFloodRisk10k = G(root, "intestinal", "flood_risk10k");
            p.CrowdThreshold = G(root, "intestinal", "crowd_threshold");
            p.CrowdRisk10kPerExtra = G(root, "intestinal", "crowd_risk10k_per_extra");
            p.RespiratoryBaseRisk10k = G(root, "respiratory", "base_risk10k");
            p.ColdRisk10kPer01C = G(root, "respiratory", "cold_risk10k_per_01c");
            p.FuelProtectionPermille = G(root, "respiratory", "fuel_protection_permille");
            p.WetlandWarmThreshold01C = G(root, "wetland", "warm_threshold_01c");
            p.WetRisk10kPerCell = G(root, "wetland", "wet_risk10k_per_cell");
            p.WetRisk10kCap = G(root, "wetland", "wet_risk10k_cap");
            p.NutritionRisk10kAtFullDeficit = G(root, "nutrition", "risk10k_at_full_deficit");
            p.HighLoadPermille = G(root, "nutrition", "high_load_permille");
            p.HighLoadMultiplierPermille = G(root, "nutrition", "high_load_multiplier_permille");
            p.WoundRisk10kWorker = G(root, "wound", "risk10k_worker");
            p.WoundRisk10kOther = G(root, "wound", "risk10k_other");
            p.InfectionRain01mm = G(root, "wound", "infection_rain_01mm");
            p.InfectedSeverity = G(root, "wound", "infected_severity");
            p.InfectedDrainPermille = G(root, "wound", "infected_drain_permille");
            for (int d = 0; d < Diseases.Length; d++)
            {
                p.OnsetSeverity[d] = G(root, Diseases[d], "onset_severity");
                p.ProgressPerDay[d] = G(root, Diseases[d], "progress_per_day");
                p.RecoveryPerDay[d] = G(root, Diseases[d], "recovery_per_day");
                p.DrainPermille[d] = G(root, Diseases[d], "drain_permille");
            }
            p.Validate();
            return p;
        }

        private static int G(JObject root, string section, string key)
        {
            return ParamJson.GetInt(Prefix, root, section, key);
        }
    }
}
