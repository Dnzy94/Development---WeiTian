using System;
using Colony.Core.Kernel;

namespace Colony.Core.Talent
{
    /// <summary>
    /// S11.1 人才参数（只含数据），字段与 content/talent.json 一一对应。
    /// 已确认的规则：先天聪明最多约占人口 8%（cap_permille 的含义）；聪明能力永久保留；四项优势 Speed / Ceiling / Innovation / Teaching。
    /// 其余数值（判定概率、三项作用的幅度）是 S11.1 的**暂定占位值**，不是最终设计（见 docs/design/S11_DESIGN_BASELINE.md）。
    /// Innovation 在 S11.1 没有作用对象（还没有可研究的技术），没有参数。
    /// </summary>
    public sealed class TalentParams
    {
        /// <summary>innate.chance_permille：每个新出现的人（初始幸存者、新生儿、落户者）判定为先天聪明的概率（千分比）。暂定。</summary>
        public int InnateChancePermille;
        /// <summary>innate.cap_permille：在世人口中先天聪明者的占比上限（千分比）。已确认约 8%（80）。超过上限时不再判定为先天聪明。</summary>
        public int InnateCapPermille;
        /// <summary>effect.learn_speed_permille：聪明者的学习进度倍率（千分比，1000 = 与普通人相同）。暂定。</summary>
        public int LearnSpeedPermille;
        /// <summary>effect.skill_cap：聪明者的个人技能上限（普通人用 education.growth.skill_cap）。暂定。</summary>
        public int SkillCap;
        /// <summary>effect.teach_permille：聪明者当教师或师傅时，其学生与学徒的进度倍率（千分比）。暂定。</summary>
        public int TeachPermille;

        public void Validate()
        {
            Range(InnateChancePermille, 0, 1000, "innate.chance_permille");
            Range(InnateCapPermille, 0, 1000, "innate.cap_permille");
            Range(LearnSpeedPermille, 0, 10000, "effect.learn_speed_permille");
            Range(SkillCap, 1, 1000, "effect.skill_cap");
            Range(TeachPermille, 0, 10000, "effect.teach_permille");
        }

        private static void Range(int value, int min, int max, string name)
        {
            if (value < min || value > max) throw new ArgumentException("talent." + name + " 必须在 " + min + " 到 " + max + " 之间");
        }

        public ulong Fingerprint()
        {
            HashSerializer h = new HashSerializer();
            int[] v = new int[] { InnateChancePermille, InnateCapPermille, LearnSpeedPermille, SkillCap, TeachPermille };
            for (int i = 0; i < v.Length; i++)
            {
                int x = v[i];
                h.Serialize(ref x);
            }
            return h.Hash;
        }
    }
}
