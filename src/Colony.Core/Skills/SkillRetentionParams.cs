using System;
using Colony.Core.Kernel;

namespace Colony.Core.Skills
{
    /// <summary>
    /// S11.3 技能保持 / 遗忘与双专业参数（只含数据），字段与 content/skill_retention.json 一一对应。
    /// **全部数值都是 Provisional / Not User Frozen**（暂定，不是用户确认的数值）。
    /// 用户已确认的只有规则：遗忘是渐进的、短期不实践不下降、恢复实践可以重新成长、正式专业（含双专业）未使用时遗忘更慢、
    /// 双专业资格必须先有聪明能力并在专业成长中随机产生、双专业者最多占在世人口 1%（向下取整，代码常量，见 ADR-0033）。
    /// 全部取中性值（forget 0、chance 0、relearn 1000）时，模拟行为与 S11.2 相同。
    /// </summary>
    public sealed class SkillRetentionParams
    {
        /// <summary>retention.grace_days：一项技能连续多少天没有实践之后才开始遗忘。暂定 240（大于农闲季节，避免每年冬天都遗忘）。</summary>
        public int GraceDays;
        /// <summary>retention.forget_milli_per_day：超过宽限期后每天遗忘的千分之一技能点（普通、非正式专业的技能）。暂定 50（约 18 点/年）。</summary>
        public int ForgetMilliPerDay;
        /// <summary>retention.specialty_factor_permille：正式专业（单专业或双专业的任一专业）未实践时的遗忘速度（相对普通技能的千分比）。暂定 400。</summary>
        public int SpecialtyFactorPermille;
        /// <summary>retention.relearn_permille：技能低于历史最高值时，重新学习的进度倍率（千分比）。暂定 1500。</summary>
        public int RelearnPermille;
        /// <summary>dual.chance_permille：聪明人才某项技能首次达到新的百分位里程碑时，获得双专业资格的概率（千分比）。暂定 100。</summary>
        public int DualChancePermille;

        /// <summary>双专业者占在世人口的上限：floor(在世人数 × 1 / 100)。用户确认的规则，不是可调参数。</summary>
        public const int DualCapPercent = 1;
        /// <summary>双专业判定的里程碑步长（技能点）。与生命周期的技能里程碑步长相同的取值，技术规则。</summary>
        public const int MilestoneStep = 100;

        public static SkillRetentionParams Neutral()
        {
            SkillRetentionParams p = new SkillRetentionParams();
            p.GraceDays = 240;
            p.ForgetMilliPerDay = 0;
            p.SpecialtyFactorPermille = 1000;
            p.RelearnPermille = 1000;
            p.DualChancePermille = 0;
            return p;
        }

        public bool IsNeutral { get { return ForgetMilliPerDay == 0 && RelearnPermille == 1000 && DualChancePermille == 0; } }

        public void Validate()
        {
            Range(GraceDays, 0, 100000, "retention.grace_days");
            Range(ForgetMilliPerDay, 0, 1000000, "retention.forget_milli_per_day");
            Range(SpecialtyFactorPermille, 0, 1000, "retention.specialty_factor_permille");
            Range(RelearnPermille, 1000, 10000, "retention.relearn_permille");
            Range(DualChancePermille, 0, 1000, "dual.chance_permille");
        }

        private static void Range(int value, int min, int max, string name)
        {
            if (value < min || value > max) throw new ArgumentException("skill_retention." + name + " 必须在 " + min + " 到 " + max + " 之间");
        }

        public ulong Fingerprint()
        {
            HashSerializer h = new HashSerializer();
            int[] v = new int[] { GraceDays, ForgetMilliPerDay, SpecialtyFactorPermille, RelearnPermille, DualChancePermille, DualCapPercent, MilestoneStep };
            for (int i = 0; i < v.Length; i++)
            {
                int x = v[i];
                h.Serialize(ref x);
            }
            return h.Hash;
        }
    }
}
