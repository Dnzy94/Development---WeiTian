using System.Collections.Generic;
using Colony.Core.Education;
using Colony.Core.Skills;
using Colony.Core.Workforce;
using Colony.Runtime;
using Xunit;

namespace Colony.Tests
{
    /// <summary>
    /// 009：教育政策（命令 34）的界面桥接。只改教育优先级（受保护岗位的级数），不改启用、强度、名额，不改默认值。
    /// Core 语义：岗位优先级数值 &lt; 教育优先级的在岗者不会被选为教师。
    /// </summary>
    public class U6EducationPolicyTests
    {
        private static string Content { get { return RepoPaths.Combine("content"); } }

        [Fact]
        public void Default_Normal_ProtectsFarmingAndForestry_FromThePlayerLayer()
        {
            GameSession s = new GameSession(Content, 1, "normal");
            ManagementController m = new ManagementController(s);
            EducationPlayerView edu = s.Simulation.Player.Get<EducationPlayerView>();
            Assert.Equal(edu.Priority, m.EducationPriority);
            Assert.Equal(new List<int> { Job.Farming, Job.Forestry }, m.ProtectedJobs(m.EducationPriority));
            Assert.Equal(2, m.EducationLevel);
            Assert.Equal(6, m.EducationMaxLevel);
            Assert.Equal("Protected from teaching: Farming, Forestry.", m.ProtectedText(m.EducationPriority));
        }

        [Fact]
        public void ChangeProtection_IsPendingThenAppliedInCore_KeepsOtherPolicyFields()
        {
            GameSession s = new GameSession(Content, 1, "normal");
            ManagementController m = new ManagementController(s);
            EducationPlayerView edu = s.Simulation.Player.Get<EducationPlayerView>();
            bool enabled = edu.Enabled; int intensity = edu.Intensity, cap = edu.CapPermille;

            CommandResult r = m.ChangeEducationProtection(-1);
            Assert.True(r.Submitted, r.Message);
            Assert.True(m.EducationPending);
            Assert.Equal(1, m.EducationLevel);                       // 已按待执行值显示
            Assert.Equal(3, edu.Priority);                           // Core 还没变
            s.StepTicks(1);
            Assert.False(m.EducationPending);
            Assert.Equal(2, edu.Priority);                           // 只保护 Farming（优先级 1）
            Assert.Equal(new List<int> { Job.Farming }, m.ProtectedJobs(edu.Priority));
            Assert.Equal(enabled, edu.Enabled);
            Assert.Equal(intensity, edu.Intensity);
            Assert.Equal(cap, edu.CapPermille);
            Assert.Contains(m.TakeNotices(), n => n.StartsWith("Education setting updated. Protected from teaching: Farming."));

            Assert.True(m.ChangeEducationProtection(-1).Submitted);
            s.StepTicks(1);
            Assert.Equal(1, edu.Priority);
            Assert.Empty(m.ProtectedJobs(edu.Priority));
            CommandResult floor = m.ChangeEducationProtection(-1);
            Assert.True(floor.Accepted);
            Assert.False(floor.Submitted);                           // 已经没有受保护岗位
        }

        [Fact]
        public void TopLevel_ProtectsEveryJob_AndCannotGoHigher()
        {
            GameSession s = new GameSession(Content, 1, "normal");
            ManagementController m = new ManagementController(s);
            for (int i = 0; i < 10; i++) { m.ChangeEducationProtection(+1); s.StepTicks(1); }
            Assert.Equal(m.EducationMaxLevel, m.EducationLevel);
            Assert.Equal(Job.Count, m.ProtectedJobs(m.EducationPriority).Count);
            Assert.False(m.ChangeEducationProtection(+1).Submitted);
        }

        /// <summary>改档位后，教育优先级与岗位优先级一起平移（等待中的教育设置也一起平移），受保护的岗位不变。</summary>
        [Fact]
        public void TierReencoding_KeepsTheProtectedJobs_EvenWhileTheEducationChangeIsPending()
        {
            GameSession s = new GameSession(Content, 2, "normal");
            ManagementController m = new ManagementController(s);
            m.ChangeEducationProtection(-1);                         // 待执行：只保护 Farming
            m.SetTier(Job.Mining, PriorityTier.Normal);             // 触发重编码（+30），不改相对次序
            s.StepTicks(1);
            EducationPlayerView edu = s.Simulation.Player.Get<EducationPlayerView>();
            Assert.Equal(new List<int> { Job.Farming }, m.ProtectedJobs(edu.Priority));
            Assert.True(edu.Priority > 9);
        }

        /// <summary>
        /// 3 个种子 × 3 年。C1 之前 Normal 默认没有毕业（008 实验）；C1 把开局目标调成"每个有目标的岗位人数不少于配方所需"
        /// （采矿、手工、纺织各 2 人），默认开局就有教师来源，出现毕业；取消保护后同样有毕业。
        /// </summary>
        [Fact]
        public void Graduates_AppearByDefaultAfterC1_AndAlsoWithNoProtectedJobs()
        {
            int defaultQualified = 0, openQualified = 0;
            for (ulong seed = 1; seed <= 3; seed++)
            {
                GameSession a = new GameSession(Content, seed, "normal");
                a.StepDays(3 * 360);
                defaultQualified += new RulesText(a).QualifiedResidents;

                GameSession b = new GameSession(Content, seed, "normal");
                ManagementController m = new ManagementController(b);
                m.ChangeEducationProtection(-2);   // 一次只能走一级：第二级在下一 tick 之后
                b.StepTicks(1);
                m.ChangeEducationProtection(-1);
                b.StepTicks(1);
                Assert.Equal(0, m.EducationLevel);
                b.StepDays(3 * 360);
                openQualified += new RulesText(b).QualifiedResidents;
                Assert.Equal(b.Simulation.Oracle.Get<SkillsOracleView>().TotalGraduates, new RulesText(b).QualifiedResidents);
            }
            Assert.True(defaultQualified > 0, "C1 default Normal should produce graduates: " + defaultQualified);
            Assert.True(openQualified > 0, "graduates with no protected jobs: " + openQualified);
        }

        [Fact]
        public void ReadingTheEducationRow_DoesNotChangeStateHash()
        {
            GameSession a = new GameSession(Content, 5, "normal");
            GameSession b = new GameSession(Content, 5, "normal");
            ManagementController m = new ManagementController(b);
            RulesText r = new RulesText(b);
            for (int d = 0; d < 200; d++)
            {
                a.StepDays(1); b.StepDays(1);
                m.ProtectedText(m.EducationPriority); int x = m.EducationLevel + m.EducationMaxLevel + r.QualifiedResidents + r.Books; string t = r.TeachingNow;
                Assert.Equal(a.StateHash(), b.StateHash());
            }
        }
    }
}
