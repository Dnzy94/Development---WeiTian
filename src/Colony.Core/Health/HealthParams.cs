using System;
using Colony.Core.Kernel;

namespace Colony.Core.Health
{
    /// <summary>
    /// 健康与疾病参数（只含数据）。字段与 health.json 一一对应。
    /// 全部是游戏设计参数，当前数值是暂定占位值，不是最终设计。
    /// 风险单位是「每万分之一每人每天」（risk10k）；严重度与健康是 0 到 1000 的相对量；供给是千分比。
    /// 供给（food / safe_water / fuel）是食物、水、燃料系统出现之前的假设：目前没有任何生产或仓库，所以由参数给出，
    /// 默认是「全部满足」；经济系统出现后它们会被真实的满足程度取代。
    /// </summary>
    public sealed class HealthParams
    {
        public const int DiseaseCount = 5;
        public const int MaxSeverity = 1000;

        // general
        public int RegenPerDay;
        public int VulnerableMultiplierPermille;
        public int IncapacitatedSeverity;
        public int SickPressurePermillePerSick;

        // supply assumptions
        public int FoodSupplyPermille;
        public int SafeWaterPermille;
        public int FuelSupplyPermille;

        // intestinal / water-related
        public int IntestinalBaseRisk10k;
        public int IntestinalUnsafeWaterRisk10k;
        public int IntestinalFloodRisk10k;
        public int CrowdThreshold;
        public int CrowdRisk10kPerExtra;

        // respiratory
        public int RespiratoryBaseRisk10k;
        public int ColdRisk10kPer01C;
        public int FuelProtectionPermille;

        // wetland / environment
        public int WetlandWarmThreshold01C;
        public int WetRisk10kPerCell;
        public int WetRisk10kCap;

        // nutrition deficiency
        public int NutritionRisk10kAtFullDeficit;
        public int HighLoadPermille;
        public int HighLoadMultiplierPermille;

        // wound / infection
        public int WoundRisk10kWorker;
        public int WoundRisk10kOther;
        public int InfectionRain01mm;
        public int InfectedSeverity;
        public int InfectedDrainPermille;

        // per disease (index: Intestinal, Respiratory, Wetland, Nutrition, Wound)
        public int[] OnsetSeverity = new int[DiseaseCount];
        public int[] ProgressPerDay = new int[DiseaseCount];
        public int[] RecoveryPerDay = new int[DiseaseCount];
        public int[] DrainPermille = new int[DiseaseCount];

        public void Validate()
        {
            Range(RegenPerDay, 0, 1000, "regen_per_day");
            Range(VulnerableMultiplierPermille, 0, 10000, "vulnerable_multiplier_permille");
            Range(IncapacitatedSeverity, 1, 5000, "incapacitated_severity");
            Range(SickPressurePermillePerSick, 0, 10000, "sick_pressure_permille_per_sick");
            Range(FoodSupplyPermille, 0, 1000, "supply.food_permille");
            Range(SafeWaterPermille, 0, 1000, "supply.safe_water_permille");
            Range(FuelSupplyPermille, 0, 1000, "supply.fuel_permille");
            Range(IntestinalBaseRisk10k, 0, 10000, "intestinal.base_risk10k");
            Range(IntestinalUnsafeWaterRisk10k, 0, 10000, "intestinal.unsafe_water_risk10k");
            Range(IntestinalFloodRisk10k, 0, 10000, "intestinal.flood_risk10k");
            Range(CrowdThreshold, 1, 1000, "intestinal.crowd_threshold");
            Range(CrowdRisk10kPerExtra, 0, 10000, "intestinal.crowd_risk10k_per_extra");
            Range(RespiratoryBaseRisk10k, 0, 10000, "respiratory.base_risk10k");
            Range(ColdRisk10kPer01C, 0, 10000, "respiratory.cold_risk10k_per_01c");
            Range(FuelProtectionPermille, 0, 1000, "respiratory.fuel_protection_permille");
            Range(WetlandWarmThreshold01C, -1000, 1000, "wetland.warm_threshold_01c");
            Range(WetRisk10kPerCell, 0, 10000, "wetland.wet_risk10k_per_cell");
            Range(WetRisk10kCap, 0, 10000, "wetland.wet_risk10k_cap");
            Range(NutritionRisk10kAtFullDeficit, 0, 10000, "nutrition.risk10k_at_full_deficit");
            Range(HighLoadPermille, 0, 100000, "nutrition.high_load_permille");
            Range(HighLoadMultiplierPermille, 0, 10000, "nutrition.high_load_multiplier_permille");
            Range(WoundRisk10kWorker, 0, 10000, "wound.risk10k_worker");
            Range(WoundRisk10kOther, 0, 10000, "wound.risk10k_other");
            Range(InfectionRain01mm, 0, 100000, "wound.infection_rain_01mm");
            Range(InfectedSeverity, 1, MaxSeverity, "wound.infected_severity");
            Range(InfectedDrainPermille, 0, 1000, "wound.infected_drain_permille");
            for (int d = 0; d < DiseaseCount; d++)
            {
                Range(OnsetSeverity[d], 1, MaxSeverity, "onset_severity[" + d + "]");
                Range(ProgressPerDay[d], 0, MaxSeverity, "progress_per_day[" + d + "]");
                Range(RecoveryPerDay[d], 0, MaxSeverity, "recovery_per_day[" + d + "]");
                Range(DrainPermille[d], 0, 1000, "drain_permille[" + d + "]");
            }
        }

        private static void Range(int value, int min, int max, string name)
        {
            if (value < min || value > max) throw new ArgumentException(name + " 必须在 " + min + " 到 " + max + " 之间");
        }

        public ulong Fingerprint()
        {
            HashSerializer h = new HashSerializer();
            int[] scalars = new int[]
            {
                RegenPerDay, VulnerableMultiplierPermille, IncapacitatedSeverity, SickPressurePermillePerSick,
                FoodSupplyPermille, SafeWaterPermille, FuelSupplyPermille,
                IntestinalBaseRisk10k, IntestinalUnsafeWaterRisk10k, IntestinalFloodRisk10k, CrowdThreshold, CrowdRisk10kPerExtra,
                RespiratoryBaseRisk10k, ColdRisk10kPer01C, FuelProtectionPermille,
                WetlandWarmThreshold01C, WetRisk10kPerCell, WetRisk10kCap,
                NutritionRisk10kAtFullDeficit, HighLoadPermille, HighLoadMultiplierPermille,
                WoundRisk10kWorker, WoundRisk10kOther, InfectionRain01mm, InfectedSeverity, InfectedDrainPermille
            };
            for (int i = 0; i < scalars.Length; i++)
            {
                int v = scalars[i];
                h.Serialize(ref v);
            }
            for (int d = 0; d < DiseaseCount; d++)
            {
                int v = OnsetSeverity[d]; h.Serialize(ref v);
                v = ProgressPerDay[d]; h.Serialize(ref v);
                v = RecoveryPerDay[d]; h.Serialize(ref v);
                v = DrainPermille[d]; h.Serialize(ref v);
            }
            return h.Hash;
        }
    }
}
