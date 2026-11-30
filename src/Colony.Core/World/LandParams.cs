using System;
using Colony.Core.Kernel;

namespace Colony.Core.World
{
    /// <summary>
    /// 土地参数（只含数据，不含 JSON 依赖）。字段与 land.json 一一对应。肥力、湿度、植被与权重均为 0 到 1000 的相对量；
    /// 水深与长度单位 mm；降水与蒸散单位 0.1 mm。
    /// 注意：本阶段忠实移植参考实现的规则，不是把这些参数永久锁定为最终游戏设计（ADR-0011）。
    /// </summary>
    public sealed class LandParams
    {
        // fertility
        public int[] BaseBySoil;
        public int[] BonusByClass;
        public int NoiseRange;

        // drainage
        public int[] DrainageBySoilPermille;

        // flood_effect
        public int SiltMaxDepthMm;
        public int SiltGain;
        public int ScourDepthMm;
        public int ScourNearChannelCells;
        public int ScourLoss;
        public int VegDamageDays;
        public int VegDamage;

        // vegetation
        public int[] TargetByClass;
        public int[] SeasonFactorPermille;
        public int ApproachPermille;

        // moisture
        public int RainGainDivisor;
        public int EtLossDivisor;
        public int LeakPermilleOfDrainage;
        public int FloodSaturation;

        // tags
        public int MaxTagsPerCell;

        /// <summary>
        /// 只拒绝会导致崩溃、越界或使肥力、湿度、植被跑出 0 到 1000 的取值；游戏设计上的合理性不在这里判断。
        /// </summary>
        public void Validate()
        {
            RequireLength(BaseBySoil, SoilParams.SoilTypeCount, "base_by_soil");
            RequireLength(BonusByClass, TerrainClass.Count, "bonus_by_class");
            RequireLength(DrainageBySoilPermille, SoilParams.SoilTypeCount, "by_soil_permille");
            RequireLength(TargetByClass, TerrainClass.Count, "target_by_class");
            RequireLength(SeasonFactorPermille, ClimateParams.Months, "season_factor_permille");

            if (NoiseRange < 0)
                throw new ArgumentException("noise_range 必须 >= 0");
            for (int i = 0; i < DrainageBySoilPermille.Length; i++)
            {
                if (DrainageBySoilPermille[i] < 0 || DrainageBySoilPermille[i] > 1000)
                    throw new ArgumentException("by_soil_permille 必须在 0 到 1000 之间");
            }
            if (SiltGain < 0 || ScourLoss < 0 || VegDamage < 0)
                throw new ArgumentException("淤积、冲刷、植被损伤量必须 >= 0");
            if (SiltMaxDepthMm < 0 || ScourDepthMm < 0 || ScourNearChannelCells < 0 || VegDamageDays < 0)
                throw new ArgumentException("水深门槛、范围、天数必须 >= 0");
            for (int i = 0; i < TargetByClass.Length; i++)
            {
                if (TargetByClass[i] < 0 || TargetByClass[i] > 1000)
                    throw new ArgumentException("target_by_class 必须在 0 到 1000 之间");
            }
            for (int i = 0; i < SeasonFactorPermille.Length; i++)
            {
                if (SeasonFactorPermille[i] < 0 || SeasonFactorPermille[i] > 1000)
                    throw new ArgumentException("season_factor_permille 必须在 0 到 1000 之间");
            }
            if (ApproachPermille < 0 || ApproachPermille > 1000)
                throw new ArgumentException("approach_permille 必须在 0 到 1000 之间");
            if (RainGainDivisor < 1 || EtLossDivisor < 1)
                throw new ArgumentException("湿度的除数必须 >= 1");
            if (LeakPermilleOfDrainage < 0)
                throw new ArgumentException("leak_permille_of_drainage 必须 >= 0");
            if (FloodSaturation < 0 || FloodSaturation > 1000)
                throw new ArgumentException("flood_saturation 必须在 0 到 1000 之间");
            if (MaxTagsPerCell < 1)
                throw new ArgumentException("max_per_cell 必须 >= 1");
        }

        private static void RequireLength(int[] values, int length, string name)
        {
            if (values == null || values.Length != length)
                throw new ArgumentException(name + " 必须有 " + length + " 个值");
        }

        /// <summary>全部土地参数的指纹（FNV-1a 64，顺序固定）。存档写入它，读档时校验。</summary>
        public ulong Fingerprint()
        {
            HashSerializer h = new HashSerializer();
            int[] a = BaseBySoil; h.Serialize(ref a);
            a = BonusByClass; h.Serialize(ref a);
            int v = NoiseRange; h.Serialize(ref v);
            a = DrainageBySoilPermille; h.Serialize(ref a);
            v = SiltMaxDepthMm; h.Serialize(ref v);
            v = SiltGain; h.Serialize(ref v);
            v = ScourDepthMm; h.Serialize(ref v);
            v = ScourNearChannelCells; h.Serialize(ref v);
            v = ScourLoss; h.Serialize(ref v);
            v = VegDamageDays; h.Serialize(ref v);
            v = VegDamage; h.Serialize(ref v);
            a = TargetByClass; h.Serialize(ref a);
            a = SeasonFactorPermille; h.Serialize(ref a);
            v = ApproachPermille; h.Serialize(ref v);
            v = RainGainDivisor; h.Serialize(ref v);
            v = EtLossDivisor; h.Serialize(ref v);
            v = LeakPermilleOfDrainage; h.Serialize(ref v);
            v = FloodSaturation; h.Serialize(ref v);
            v = MaxTagsPerCell; h.Serialize(ref v);
            return h.Hash;
        }
    }
}
