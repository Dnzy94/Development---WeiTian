using System;
using Colony.Core.Kernel;

namespace Colony.Core.Needs
{
    /// <summary>
    /// 年龄段与每日需求参数（只含数据）。字段与 needs.json 一一对应。
    /// 年龄段阈值、各年龄段的食物与水需求、御寒燃料需求都是游戏设计参数，当前数值是暂定占位值，不是最终设计。
    /// 单位：食物是「口粮千分比」（1000 = 一份成年劳动者口粮）；水是升；燃料是「千分燃料单位」；温度是 0.1 摄氏度。
    /// </summary>
    public sealed class NeedsParams
    {
        public const int MaxDemandPerPerson = 100000;
        public const int MinTemperature01C = -1000;
        public const int MaxTemperature01C = 1000;

        // bands
        public int ChildMaxYears;
        public int ElderlyMinYears;

        // food (per person per day)
        public int FoodChild;
        public int FoodWorker;
        public int FoodElderly;

        // water (per person per day)
        public int WaterChild;
        public int WaterWorker;
        public int WaterElderly;

        // warmth
        public int ColdThreshold01C;
        public int FuelMilliPerPersonPer01C;
        public int FuelMaxMilliPerPerson;

        public void Validate()
        {
            if (ChildMaxYears < 1 || ChildMaxYears >= ElderlyMinYears || ElderlyMinYears > 200)
                throw new ArgumentException("年龄段必须满足 1 <= child_max_years < elderly_min_years <= 200");
            RequireDemand(FoodChild, "food.child");
            RequireDemand(FoodWorker, "food.worker");
            RequireDemand(FoodElderly, "food.elderly");
            RequireDemand(WaterChild, "water.child");
            RequireDemand(WaterWorker, "water.worker");
            RequireDemand(WaterElderly, "water.elderly");
            if (ColdThreshold01C < MinTemperature01C || ColdThreshold01C > MaxTemperature01C)
                throw new ArgumentException("warmth.cold_threshold_01c 必须在 " + MinTemperature01C + " 到 " + MaxTemperature01C + " 之间");
            RequireDemand(FuelMilliPerPersonPer01C, "warmth.fuel_milli_per_person_per_01c");
            RequireDemand(FuelMaxMilliPerPerson, "warmth.fuel_max_milli_per_person");
        }

        private static void RequireDemand(int value, string name)
        {
            if (value < 0 || value > MaxDemandPerPerson) throw new ArgumentException(name + " 必须在 0 到 " + MaxDemandPerPerson + " 之间");
        }

        public ulong Fingerprint()
        {
            HashSerializer h = new HashSerializer();
            int v = ChildMaxYears; h.Serialize(ref v);
            v = ElderlyMinYears; h.Serialize(ref v);
            v = FoodChild; h.Serialize(ref v);
            v = FoodWorker; h.Serialize(ref v);
            v = FoodElderly; h.Serialize(ref v);
            v = WaterChild; h.Serialize(ref v);
            v = WaterWorker; h.Serialize(ref v);
            v = WaterElderly; h.Serialize(ref v);
            v = ColdThreshold01C; h.Serialize(ref v);
            v = FuelMilliPerPersonPer01C; h.Serialize(ref v);
            v = FuelMaxMilliPerPerson; h.Serialize(ref v);
            return h.Hash;
        }
    }

    /// <summary>年龄段：由年龄（天）与阈值确定性推出，不存储。</summary>
    public static class AgeBand
    {
        public const int Child = 0;
        public const int Worker = 1;
        public const int Elderly = 2;

        public static int Of(int ageDays, int childMaxYears, int elderlyMinYears)
        {
            int years = ageDays / 360;
            if (years < childMaxYears) return Child;
            if (years >= elderlyMinYears) return Elderly;
            return Worker;
        }
    }
}
