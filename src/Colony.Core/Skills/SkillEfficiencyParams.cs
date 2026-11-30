using System;
using Colony.Core.Kernel;

namespace Colony.Core.Skills
{
    /// <summary>
    /// S11.2 技能 → 工作速度曲线（只含数据与纯函数），字段与 content/skill_efficiency.json 一一对应。
    /// 已确认的设计：技能提高主要缩短完成工作所需的时间（工作速度），**不是**乘以每批产量；递增、边际收益递减；
    /// 技能只作用于对应的专业工作（技能下标 = 岗位编号 − 1）。
    /// 曲线是技能 0、100、…、1000 共 11 个点的速度（千分比，1000 = 1.0×），区间内做确定性整数线性插值。
    /// 当前数值是 S11.2 的**暂定值**，之后根据真实 batch 校准。全部 1000 = 中性（技能不影响速度）。
    /// </summary>
    public sealed class SkillEfficiencyParams
    {
        public const int Points = 11;
        public const int Step = 100;
        public const int MinSpeed = 1000;
        public const int MaxSpeed = 5000;

        /// <summary>SpeedAt[i] = 技能 i × 100 时的工作速度（千分比）。</summary>
        public int[] SpeedAt = new int[Points];

        /// <summary>中性曲线：所有技能都是 1.0×。</summary>
        public static SkillEfficiencyParams Neutral()
        {
            SkillEfficiencyParams p = new SkillEfficiencyParams();
            for (int i = 0; i < Points; i++) p.SpeedAt[i] = 1000;
            return p;
        }

        public void Validate()
        {
            if (SpeedAt == null || SpeedAt.Length != Points) throw new ArgumentException("skill_efficiency 必须有 " + Points + " 个点");
            if (SpeedAt[0] != 1000) throw new ArgumentException("skill_efficiency.curve.s0 必须为 1000（技能 0 = 1.0×）");
            for (int i = 0; i < Points; i++)
            {
                if (SpeedAt[i] < MinSpeed || SpeedAt[i] > MaxSpeed)
                    throw new ArgumentException("skill_efficiency.curve.s" + (i * Step) + " 必须在 " + MinSpeed + " 到 " + MaxSpeed + " 之间");
                if (i > 0 && SpeedAt[i] < SpeedAt[i - 1])
                    throw new ArgumentException("skill_efficiency 曲线必须单调不减: s" + (i * Step));
            }
        }

        /// <summary>某个技能值（0 到 1000）的工作速度（千分比）。区间内整数线性插值（向下取整），单调不减。</summary>
        public int SpeedPermille(int skill)
        {
            if (skill <= 0) return SpeedAt[0];
            if (skill >= (Points - 1) * Step) return SpeedAt[Points - 1];
            int i = skill / Step;
            int rem = skill % Step;
            return SpeedAt[i] + (SpeedAt[i + 1] - SpeedAt[i]) * rem / Step;
        }

        public bool IsNeutral
        {
            get
            {
                for (int i = 0; i < Points; i++) { if (SpeedAt[i] != 1000) return false; }
                return true;
            }
        }

        public ulong Fingerprint()
        {
            HashSerializer h = new HashSerializer();
            for (int i = 0; i < Points; i++)
            {
                int v = SpeedAt[i];
                h.Serialize(ref v);
            }
            return h.Hash;
        }
    }
}
