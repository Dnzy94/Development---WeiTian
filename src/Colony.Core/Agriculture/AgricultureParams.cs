using System;
using Colony.Core.Kernel;

namespace Colony.Core.Agriculture
{
    /// <summary>
    /// 农业参数（只含数据）。全部是游戏设计参数，当前数值是暂定的占位值。
    /// 单位：产量与库存与需求系统同一量纲（食物需求 工人每天 1000）；温度 0.1 摄氏度；日期是年内第几天（0 到 359）；
    /// 肥力、湿度、地力、各种惩罚是 0 到 1000 的相对量。
    /// </summary>
    public sealed class AgricultureParams
    {
        public const int CropCount = 2;
        public const int MaxFields = 64;
        public const long MaxUnits = 100000000L;

        // fields / labor
        public int FieldCount;
        public int ActionsPerWorker;
        public int InitialRest;
        public int MinSowRest;
        public int IdleRecoveryPerDay;

        // yield
        public int FertFloor;
        public int DryMoisture;
        public int DroughtPenaltyPerDay;
        public int FloodPenaltyPerDay;
        public int LatePenaltyPerDay;
        public int RepeatPenalty;
        public int MaxRipeWaitDays;

        // crops
        public int[] SowStartDoy = new int[CropCount];
        public int[] SowEndDoy = new int[CropCount];
        public int[] GrowthDays = new int[CropCount];
        public int[] MinGrowTemp01C = new int[CropCount];
        public int[] FrostKill01C = new int[CropCount];
        public int[] FloodKillDepthMm = new int[CropCount];
        public long[] BaseYield = new long[CropCount];
        public long[] SeedPerField = new long[CropCount];
        public int[] SeedSharePermille = new int[CropCount];
        public int[] DepletionPermille = new int[CropCount];

        // initial stock
        public long[] InitialStock = new long[ResourceKind.Count];

        public void Validate()
        {
            Range(FieldCount, 1, MaxFields, "fields.count");
            Range(ActionsPerWorker, 1, 100, "labor.actions_per_worker");
            Range(InitialRest, 0, 1000, "fields.initial_rest");
            Range(MinSowRest, 0, 1000, "fields.min_sow_rest");
            Range(IdleRecoveryPerDay, 0, 1000, "fields.idle_recovery_per_day");
            Range(FertFloor, 0, 1000, "yield.fert_floor");
            Range(DryMoisture, 0, 1000, "yield.dry_moisture");
            Range(DroughtPenaltyPerDay, 0, 1000, "yield.drought_penalty_per_day");
            Range(FloodPenaltyPerDay, 0, 1000, "yield.flood_penalty_per_day");
            Range(LatePenaltyPerDay, 0, 1000, "yield.late_penalty_per_day");
            Range(RepeatPenalty, 0, 1000, "yield.repeat_penalty");
            Range(MaxRipeWaitDays, 0, 360, "yield.max_ripe_wait_days");
            for (int c = 0; c < CropCount; c++)
            {
                string n = "crop" + c + ".";
                Range(SowStartDoy[c], 0, 359, n + "sow_start_doy");
                Range(SowEndDoy[c], SowStartDoy[c], 359, n + "sow_end_doy");
                Range(GrowthDays[c], 1, 360, n + "growth_days");
                Range(MinGrowTemp01C[c], -1000, 1000, n + "min_grow_temp_01c");
                Range(FrostKill01C[c], -1000, 1000, n + "frost_kill_01c");
                Range(FloodKillDepthMm[c], 1, 100000, n + "flood_kill_depth_mm");
                Range(BaseYield[c], 0, MaxUnits, n + "base_yield");
                Range(SeedPerField[c], 0, MaxUnits, n + "seed_per_field");
                Range(SeedSharePermille[c], 0, 1000, n + "seed_share_permille");
                Range(DepletionPermille[c], -1000, 1000, n + "depletion_permille");
            }
            for (int k = 0; k < ResourceKind.Count; k++) Range(InitialStock[k], 0, ResourceModel.MaxStock, "stock.initial[" + k + "]");
        }

        private static void Range(long value, long min, long max, string name)
        {
            if (value < min || value > max) throw new ArgumentException(name + " 必须在 " + min + " 到 " + max + " 之间");
        }

        public ulong Fingerprint()
        {
            HashSerializer h = new HashSerializer();
            int[] scalars = new int[] { FieldCount, ActionsPerWorker, InitialRest, MinSowRest, IdleRecoveryPerDay, FertFloor, DryMoisture,
                DroughtPenaltyPerDay, FloodPenaltyPerDay, LatePenaltyPerDay, RepeatPenalty, MaxRipeWaitDays };
            for (int i = 0; i < scalars.Length; i++) { int v = scalars[i]; h.Serialize(ref v); }
            for (int c = 0; c < CropCount; c++)
            {
                int a = SowStartDoy[c]; h.Serialize(ref a);
                a = SowEndDoy[c]; h.Serialize(ref a);
                a = GrowthDays[c]; h.Serialize(ref a);
                a = MinGrowTemp01C[c]; h.Serialize(ref a);
                a = FrostKill01C[c]; h.Serialize(ref a);
                a = FloodKillDepthMm[c]; h.Serialize(ref a);
                long b = BaseYield[c]; h.Serialize(ref b);
                b = SeedPerField[c]; h.Serialize(ref b);
                a = SeedSharePermille[c]; h.Serialize(ref a);
                a = DepletionPermille[c]; h.Serialize(ref a);
            }
            for (int k = 0; k < ResourceKind.Count; k++) { long b = InitialStock[k]; h.Serialize(ref b); }
            return h.Hash;
        }
    }
}
