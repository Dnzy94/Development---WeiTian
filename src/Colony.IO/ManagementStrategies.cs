using System;
using Colony.Core.Workforce;
using Colony.Core.Workshop;

namespace Colony.IO
{
    /// <summary>
    /// S10 配对实验的四种管理策略：只用现有玩家命令（31–34），固定日程，不读取任何视图。
    /// 日期：一年 360 天、一月 30 天；第 y 年第 m 月第 1 天 = y × 360 + (m − 1) × 30（游戏日，0 起）。
    /// 恢复用的数值等于 Calibration v1 的默认值（content/workforce.json），测试会核对。
    /// 这些策略是实验设定，不是游戏设计；数值在第一次运行前定好，不为结果回调。
    /// </summary>
    public static class ManagementStrategies
    {
        public const string Default = "default";
        public const string GoodWinter = "good-winter";
        public const string GoodLabor = "good-labor";
        public const string Poor = "poor";

        /// <summary>Calibration v1 默认值（workforce.json）。</summary>
        public const int DefaultFarmingPriority = 1;
        public const int DefaultForestryPriority = 2;
        public const int DefaultForestryQuota = 3;

        public static readonly string[] Names = new string[] { Default, GoodWinter, GoodLabor, Poor };

        private static int Day(int year, int month) { return year * 360 + (month - 1) * 30; }

        public static CommandPlan Build(string name, int years)
        {
            if (years < 1) throw new ArgumentOutOfRangeException("years");
            CommandPlan plan = new CommandPlan(name);
            if (name == Default) return plan;
            if (name == GoodWinter)
            {
                for (int y = 0; y < years; y++)
                {
                    // 夏末开始额外的燃料订单（第二个燃料班组），入冬前再加一张
                    plan.WorkshopOrder(Day(y, 7), Craft.BurnFuel, 45);
                    plan.WorkshopOrder(Day(y, 9), Craft.BurnFuel, 45);
                    // 收获季过后，伐木排到农业之前
                    plan.SetPriority(Day(y, 10), Job.Forestry, 1);
                    plan.SetPriority(Day(y, 10), Job.Farming, 2);
                    // 来年 3 月（春耕前）恢复
                    if (y + 1 < years)
                    {
                        plan.SetPriority(Day(y + 1, 3), Job.Farming, DefaultFarmingPriority);
                        plan.SetPriority(Day(y + 1, 3), Job.Forestry, DefaultForestryPriority);
                    }
                }
                return plan;
            }
            if (name == GoodLabor)
            {
                // 第 0 天：取消没有生存或发展用途的岗位（采石、手工、纺织），把人放到农业；伐木保持 3（木材 1 + 燃料 1 + 1 人病假冗余）
                plan.SetQuota(0, Job.Mining, 0);
                plan.SetQuota(0, Job.Crafting, 0);
                plan.SetQuota(0, Job.Textile, 0);
                plan.SetQuota(0, Job.Farming, 8);
                return plan;
            }
            if (name == Poor)
            {
                for (int y = 0; y < years; y++)
                {
                    // 入冬准备期把伐木减到 1 人、排到最后（忘了准备过冬）
                    plan.SetQuota(Day(y, 9), Job.Forestry, 1);
                    plan.SetPriority(Day(y, 9), Job.Forestry, 6);
                    // 来年 3 月恢复默认
                    if (y + 1 < years)
                    {
                        plan.SetQuota(Day(y + 1, 3), Job.Forestry, DefaultForestryQuota);
                        plan.SetPriority(Day(y + 1, 3), Job.Forestry, DefaultForestryPriority);
                    }
                }
                return plan;
            }
            throw new ArgumentException("未知策略: " + name + "（可用: default, good-winter, good-labor, poor）");
        }
    }
}
