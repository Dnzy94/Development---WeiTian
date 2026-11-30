using System;
using Colony.Core.Kernel;

namespace Colony.Core.World
{
    /// <summary>
    /// 水参数（只含数据，不含 JSON 依赖）。字段与 water.json 一一对应。
    /// 长度单位 mm；降水、积雪、流量单位 0.1 mm；气温单位 0.1 ℃；比例 permille。
    /// </summary>
    public sealed class WaterParams
    {
        // snow
        public int SnowBelow01C;
        public int DegreeDay01mmPerC;
        public int RainOnSnowPermille;

        // runoff
        public int SoilCapacity01mm;
        public int RunoffMinPermille;
        public int RunoffMaxPermille;
        public int SoilLeakPermille;
        public int EtCoefficient;

        // reservoirs
        public int QuickKPermille;
        public int BaseKPermille;

        // rating：流量（0.1 mm/日）到水位（mm）的分段线性对照表
        public int[] RatingQ01mmPerDay;
        public int[] RatingStageMm;

        // flood：水位等级分界与春季窗口
        public int BankfullMm;
        public int OrdinaryMaxStageMm;
        public int SeriousMaxStageMm;
        public int SpringDays;

        // ground：残留积水的排干速度，按土壤类型（壤土、黏土、沙）
        public int[] DrainMmPerDay;

        /// <summary>
        /// 只拒绝会导致崩溃、越界或让水量为负的取值；游戏设计上的合理性（洪水多久一次等）不在这里判断。
        /// 流量与水位表必须单调：这保证对照表的插值运算只涉及非负数，C# 的整数除法与参考实现一致。
        /// </summary>
        public void Validate()
        {
            if (DegreeDay01mmPerC < 0 || RainOnSnowPermille < 0)
                throw new ArgumentException("融雪参数必须 >= 0");
            if (SoilCapacity01mm < 1)
                throw new ArgumentException("soil_capacity_01mm 必须 >= 1");
            if (RunoffMinPermille < 0 || RunoffMaxPermille > 1000 || RunoffMinPermille > RunoffMaxPermille)
                throw new ArgumentException("径流系数必须满足 0 <= runoff_min <= runoff_max <= 1000");
            if (SoilLeakPermille < 0 || SoilLeakPermille > 1000)
                throw new ArgumentException("soil_leak_permille 必须在 0 到 1000 之间");
            if (EtCoefficient < 0)
                throw new ArgumentException("et_coefficient 必须 >= 0");
            if (QuickKPermille < 0 || QuickKPermille > 1000 || BaseKPermille < 0 || BaseKPermille > 1000)
                throw new ArgumentException("水库退水系数必须在 0 到 1000 之间");

            if (RatingQ01mmPerDay == null || RatingStageMm == null || RatingQ01mmPerDay.Length != RatingStageMm.Length || RatingQ01mmPerDay.Length < 2)
                throw new ArgumentException("流量-水位表必须有至少 2 个点，且两列长度相同");
            if (RatingQ01mmPerDay[0] < 0)
                throw new ArgumentException("流量-水位表的流量必须 >= 0");
            for (int i = 1; i < RatingQ01mmPerDay.Length; i++)
            {
                if (RatingQ01mmPerDay[i] <= RatingQ01mmPerDay[i - 1])
                    throw new ArgumentException("流量-水位表的流量必须严格递增");
                if (RatingStageMm[i] < RatingStageMm[i - 1])
                    throw new ArgumentException("流量-水位表的水位必须不递减");
            }

            if (BankfullMm < 0)
                throw new ArgumentException("bankfull_mm 必须 >= 0");
            if (SpringDays < 0 || SpringDays > ClimateModel.DaysPerYear)
                throw new ArgumentException("spring_days 必须在 0 到 360 之间");
            if (DrainMmPerDay == null || DrainMmPerDay.Length != SoilParams.SoilTypeCount)
                throw new ArgumentException("drain_mm_per_day 必须有 3 个值（壤土、黏土、沙）");
            for (int i = 0; i < DrainMmPerDay.Length; i++)
            {
                if (DrainMmPerDay[i] < 0)
                    throw new ArgumentException("drain_mm_per_day 必须 >= 0");
            }
        }

        /// <summary>流量（0.1 mm/日）到水位（mm）：分段线性插值，超出末端用最后一段的斜率外推。</summary>
        public int StageOf(long discharge)
        {
            int n = RatingQ01mmPerDay.Length;
            if (discharge <= RatingQ01mmPerDay[0]) return RatingStageMm[0];
            for (int i = 1; i < n; i++)
            {
                if (discharge <= RatingQ01mmPerDay[i])
                {
                    long rise = (long)(RatingStageMm[i] - RatingStageMm[i - 1]) * (discharge - RatingQ01mmPerDay[i - 1]);
                    return (int)(RatingStageMm[i - 1] + rise / (RatingQ01mmPerDay[i] - RatingQ01mmPerDay[i - 1]));
                }
            }
            long beyond = (discharge - RatingQ01mmPerDay[n - 1]) * (RatingStageMm[n - 1] - RatingStageMm[n - 2]);
            return (int)(RatingStageMm[n - 1] + beyond / (RatingQ01mmPerDay[n - 1] - RatingQ01mmPerDay[n - 2]));
        }

        /// <summary>水位等级：0 = 不超过满槽，1 = 普通，2 = 较严重，3 = 严重。它只是由水位派生的分类，不等同于「洪水」（ADR-0009）。</summary>
        public int StageClass(int stageMm)
        {
            if (stageMm <= BankfullMm) return 0;
            if (stageMm <= OrdinaryMaxStageMm) return 1;
            if (stageMm <= SeriousMaxStageMm) return 2;
            return 3;
        }

        /// <summary>全部水参数的指纹（FNV-1a 64，顺序固定）。存档写入它，读档时校验。</summary>
        public ulong Fingerprint()
        {
            HashSerializer h = new HashSerializer();
            int v = SnowBelow01C; h.Serialize(ref v);
            v = DegreeDay01mmPerC; h.Serialize(ref v);
            v = RainOnSnowPermille; h.Serialize(ref v);
            v = SoilCapacity01mm; h.Serialize(ref v);
            v = RunoffMinPermille; h.Serialize(ref v);
            v = RunoffMaxPermille; h.Serialize(ref v);
            v = SoilLeakPermille; h.Serialize(ref v);
            v = EtCoefficient; h.Serialize(ref v);
            v = QuickKPermille; h.Serialize(ref v);
            v = BaseKPermille; h.Serialize(ref v);
            int[] a = RatingQ01mmPerDay; h.Serialize(ref a);
            a = RatingStageMm; h.Serialize(ref a);
            v = BankfullMm; h.Serialize(ref v);
            v = OrdinaryMaxStageMm; h.Serialize(ref v);
            v = SeriousMaxStageMm; h.Serialize(ref v);
            v = SpringDays; h.Serialize(ref v);
            a = DrainMmPerDay; h.Serialize(ref a);
            return h.Hash;
        }
    }
}
