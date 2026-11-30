using System;
using Colony.Core.Kernel;

namespace Colony.Core.Skills
{
    /// <summary>
    /// S11.7 创新与工艺改进参数（只含数据），字段与 content/innovation.json 一一对应（ADR-0037）。
    /// 每个行业最多 3 个层级（Tier 1/2/3，用户要求的上限），每个层级是一条"工艺改进记录"，唯一的生产效果是缩短工时（工作速度加成）。
    /// 所有数值 Provisional / Not User Frozen。progress.threshold_days = 0 时不产生任何创新（与 S11.6 相同）。
    /// </summary>
    public sealed class InnovationParams
    {
        public const int MaxTiers = 3;

        /// <summary>tierN.min_skill：参与第 N 层创新所需的该行业技能。暂定 300 / 450 / 600。</summary>
        public int[] TierMinSkill = new int[MaxTiers];
        /// <summary>progress.threshold_days：候选人需要积累的创新进度（以"基础实践日"计，乘以下面的因子）。0 = 关闭。暂定 180。</summary>
        public int ThresholdDays;
        /// <summary>factor.talent_permille：聪明人才每个实践日的进度倍率。暂定 2000。</summary>
        public int TalentFactorPermille;
        /// <summary>factor.qualification_permille：持有该行业正式资格时的进度倍率。暂定 1500。</summary>
        public int QualificationFactorPermille;
        /// <summary>factor.book_permille：该行业有书时的进度倍率。暂定 1250。</summary>
        public int BookFactorPermille;
        /// <summary>roll.chance_permille：进度攒满时一次判定成功的概率（失败则清零重来，不记录失败）。暂定 300。</summary>
        public int ChancePermille;
        /// <summary>effect.tier_bonus_permille：每一层工艺改进带来的工作速度加成（千分比，可叠加至 3 层）。暂定 50（每层 +5%，最多 +15%）。</summary>
        public int TierBonusPermille;
        /// <summary>use.min_skill：完整使用工艺改进所需的该行业技能；低于它时按 技能 / 门槛 比例得到部分收益。暂定 300。</summary>
        public int UseMinSkill;

        public static InnovationParams Neutral()
        {
            InnovationParams p = new InnovationParams();
            p.TierMinSkill[0] = 300;
            p.TierMinSkill[1] = 450;
            p.TierMinSkill[2] = 600;
            p.TalentFactorPermille = 1000;
            p.QualificationFactorPermille = 1000;
            p.BookFactorPermille = 1000;
            p.UseMinSkill = 1;
            return p;
        }

        public bool IsNeutral { get { return ThresholdDays == 0; } }

        public void Validate()
        {
            if (TierMinSkill == null || TierMinSkill.Length != MaxTiers) throw new ArgumentException("innovation 需要 " + MaxTiers + " 个层级");
            for (int t = 0; t < MaxTiers; t++)
            {
                Range(TierMinSkill[t], 0, 1000, "tier" + (t + 1) + ".min_skill");
                if (t > 0 && TierMinSkill[t] < TierMinSkill[t - 1]) throw new ArgumentException("innovation 层级技能门槛必须单调不减");
            }
            Range(ThresholdDays, 0, 100000, "progress.threshold_days");
            Range(TalentFactorPermille, 1000, 10000, "factor.talent_permille");
            Range(QualificationFactorPermille, 1000, 10000, "factor.qualification_permille");
            Range(BookFactorPermille, 1000, 10000, "factor.book_permille");
            Range(ChancePermille, 0, 1000, "chance_permille");
            Range(TierBonusPermille, 0, 1000, "effect.tier_bonus_permille");
            Range(UseMinSkill, 1, 1000, "use.min_skill");
        }

        private static void Range(int value, int min, int max, string name)
        {
            if (value < min || value > max) throw new ArgumentException("innovation." + name + " 必须在 " + min + " 到 " + max + " 之间");
        }

        public ulong Fingerprint()
        {
            HashSerializer h = new HashSerializer();
            int[] v = { TierMinSkill[0], TierMinSkill[1], TierMinSkill[2], ThresholdDays, TalentFactorPermille, QualificationFactorPermille,
                BookFactorPermille, ChancePermille, TierBonusPermille, UseMinSkill, MaxTiers };
            for (int i = 0; i < v.Length; i++) { int x = v[i]; h.Serialize(ref x); }
            return h.Hash;
        }
    }
}
