using System;
using Colony.Core.Kernel;

namespace Colony.Core.Skills
{
    /// <summary>
    /// S11.4 师徒参数（只含数据），字段与 content/apprenticeship.json 一一对应（ADR-0034）。
    /// 师傅资格（技能门槛、技能差、年龄）、每师人数、师傅产能损失、学徒农事产出、在岗培养上限都**复用 S6 的 education.json**，这里不重复。
    /// 全部取 0 时与 S11.3 逐字节相同。
    /// </summary>
    public sealed class ApprenticeshipParams
    {
        /// <summary>require.mentor_work：1 = 学徒只在师傅当天真的在这一行干了活时才学习、才算实践（用户确认的规则：真实实践）；0 = S6 行为。</summary>
        public int RequireMentorWork;
        /// <summary>quality.crowd_decay_permille：同一师傅多带一个学徒时，每个学徒的教学质量 = 1000×1000/(1000+(n−1)×decay)。Provisional / Not User Frozen：500（1 人 100%、2 人 67%、3 人 50%）。</summary>
        public int CrowdDecayPermille;
        /// <summary>work.workshop_assist_permille：工坊学徒随师傅在班组里干活，每人计入的工作量（千分之一天，只在接入技能效率时生效）。Provisional / Not User Frozen：300（与 S6 学徒农事效率相同）。</summary>
        public int WorkshopAssistPermille;

        public static ApprenticeshipParams Neutral() { return new ApprenticeshipParams(); }

        public bool IsNeutral { get { return RequireMentorWork == 0 && CrowdDecayPermille == 0 && WorkshopAssistPermille == 0; } }

        public void Validate()
        {
            if (RequireMentorWork != 0 && RequireMentorWork != 1) throw new ArgumentException("apprenticeship.require.mentor_work 必须是 0 或 1");
            if (CrowdDecayPermille < 0 || CrowdDecayPermille > 10000) throw new ArgumentException("apprenticeship.quality.crowd_decay_permille 必须在 0 到 10000 之间");
            if (WorkshopAssistPermille < 0 || WorkshopAssistPermille > 1000) throw new ArgumentException("apprenticeship.work.workshop_assist_permille 必须在 0 到 1000 之间");
        }

        public ulong Fingerprint()
        {
            HashSerializer h = new HashSerializer();
            int a = RequireMentorWork, b = CrowdDecayPermille, c = WorkshopAssistPermille;
            h.Serialize(ref a);
            h.Serialize(ref b);
            h.Serialize(ref c);
            return h.Hash;
        }
    }
}
