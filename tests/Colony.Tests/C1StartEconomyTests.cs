using System.IO;
using Colony.Core.Skills;
using Colony.Core.Workforce;
using Colony.Core.Workshop;
using Colony.IO;
using Colony.Runtime;
using Xunit;

namespace Colony.Tests
{
    /// <summary>
    /// C1：开局经济校准（content/start_presets.json）。
    /// 规则：每个开局预设里，目标人数 &gt; 0 的岗位，人数不得少于该岗位任何一个工坊配方所需的工人数
    /// （否则订单永远"等工人"，例如采石 / 挖黏土 / 采纤维各需 2 人而目标只有 1 人）。
    /// </summary>
    public class C1StartEconomyTests
    {
        private static string Content { get { return RepoPaths.Combine("content"); } }

        [Theory]
        [InlineData("easy")]
        [InlineData("normal")]
        [InlineData("hard")]
        public void EveryStaffedJob_HasAtLeastTheCrewItsRecipesNeed(string preset)
        {
            StartPreset p = StartPresetFile.Load(Content, preset);
            WorkshopParams w = WorkshopParamFile.Read(Path.Combine(Content, "workshop.json"));
            Assert.NotNull(p.Quota);
            for (int r = 0; r < Craft.Count; r++)
            {
                int job = w.Job[r];
                if (job < 1 || job > Job.Count || p.Quota[job] == 0) continue;
                Assert.True(p.Quota[job] >= w.Workers[r],
                    preset + "：岗位 " + job + " 的开局目标 " + p.Quota[job] + " 少于配方 " + r + " 所需的 " + w.Workers[r] + " 人");
            }
        }

        [Fact]
        public void NormalDefault_StartsMiningAndToolsWithinTwoYears_AndProducesGraduatesOnSomeSeeds()
        {
            // 只检查"链条能启动"，不断言具体数量（平衡数字由 100 种子实验评估）
            int stoneSeeds = 0, toolSeeds = 0, graduateSeeds = 0;
            for (ulong seed = 1; seed <= 5; seed++)
            {
                GameSession s = new GameSession(Content, seed, "normal");
                s.StepDays(2 * 360);
                WorkshopOracleView ws = s.Simulation.Oracle.Get<WorkshopOracleView>();
                if (ws.BatchesDone(Craft.QuarryStone) > 0) stoneSeeds++;
                if (ws.BatchesDone(Craft.MakeTool) > 0) toolSeeds++;
                if (s.Simulation.Oracle.Get<SkillsOracleView>().TotalGraduates > 0) graduateSeeds++;
            }
            Assert.True(stoneSeeds >= 4, "采石启动的种子数: " + stoneSeeds);
            Assert.True(toolSeeds >= 4, "做出工具的种子数: " + toolSeeds);
            Assert.True(graduateSeeds >= 2, "两年内有毕业的种子数: " + graduateSeeds);
        }
    }
}
