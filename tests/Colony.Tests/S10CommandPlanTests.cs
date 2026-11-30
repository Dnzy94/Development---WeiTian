using System;
using System.IO;
using Colony.Core.Kernel;
using Colony.Core.Outcome;
using Colony.Core.Workforce;
using Colony.Core.Workshop;
using Colony.IO;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Colony.Tests
{
    /// <summary>S10 命令计划（运行外壳）：按日期、按顺序走正常命令路径；空计划与无命令运行逐 tick 相同；拒绝与未执行都有记录。</summary>
    public class S10CommandPlanTests
    {
        private static string Content { get { return RepoPaths.Combine("content"); } }

        private static Scenario Years(int years) { return Scenario.Standard().WithYears(years); }

        private static WorkshopParams Workshop() { return WorkshopParamFile.Read(Path.Combine(Content, "workshop.json")); }

        private static SettlementOutcome RunPlan(ulong seed, Scenario s, CommandPlan plan, out CommandPlanResult r, out Simulation sim)
        {
            return ScenarioRunner.Run(Content, s, seed, plan, out r, out sim);
        }

        [Fact]
        public void EmptyPlan_IsTickIdenticalToTheCommandlessRunner()
        {
            Scenario s = Years(1);
            Simulation plain = SettlementFactory.Create(Content, 13UL, s.TicksPerDay);
            SettlementOutcome a = ScenarioRunner.Run(plain, s);
            CommandPlanResult r;
            Simulation planned;
            SettlementOutcome b = RunPlan(13UL, s, ManagementStrategies.Build(ManagementStrategies.Default, 1), out r, out planned);
            Assert.Equal(plain.Tick, planned.Tick);
            Assert.Equal(plain.StateHash(), planned.StateHash());
            Assert.Equal(a.ToString(), b.ToString());
            Assert.Empty(planned.CommandLog);
            Assert.Empty(r.Outcomes);
        }

        [Fact]
        public void SameSeedSamePlan_IsDeterministic_AndSeedsStillDiverge()
        {
            Scenario s = Years(1);
            CommandPlanResult r1, r2, r3;
            Simulation a, b, c;
            SettlementOutcome o1 = RunPlan(4UL, s, ManagementStrategies.Build(ManagementStrategies.GoodWinter, 1), out r1, out a);
            SettlementOutcome o2 = RunPlan(4UL, s, ManagementStrategies.Build(ManagementStrategies.GoodWinter, 1), out r2, out b);
            RunPlan(5UL, s, ManagementStrategies.Build(ManagementStrategies.GoodWinter, 1), out r3, out c);
            Assert.Equal(a.StateHash(), b.StateHash());
            Assert.Equal(o1.ToString(), o2.ToString());
            Assert.Equal(r1.Accepted, r2.Accepted);
            Assert.NotEqual(a.StateHash(), c.StateHash());
        }

        [Fact]
        public void PlanChangesTheSimulation_OnlyThroughLoggedCommands_AndReplayReproducesIt()
        {
            Scenario s = Years(1);
            CommandPlanResult r;
            Simulation sim;
            RunPlan(6UL, s, ManagementStrategies.Build(ManagementStrategies.GoodWinter, 1), out r, out sim);
            Simulation plain = SettlementFactory.Create(Content, 6UL, s.TicksPerDay);
            ScenarioRunner.Run(plain, s);
            Assert.NotEqual(plain.StateHash(), sim.StateHash());
            Assert.Equal(r.Accepted + r.Rejected, sim.CommandLog.Count);
            Simulation replayed = ReplayRunner.Replay(() => SettlementFactory.Create(Content, 6UL, s.TicksPerDay), sim.CommandLog, sim.Tick, null);
            Assert.Equal(sim.StateHash(), replayed.StateHash());
        }

        [Fact]
        public void CommandsRunOnTheirDay_InPlanOrder_AtTheDaysFirstTick()
        {
            Scenario s = Years(1);
            CommandPlan plan = new CommandPlan("order");
            plan.SetPriority(20, Job.Forestry, 9);
            plan.SetPriority(5, Job.Forestry, 7);   // 加在后面但日期更早：应先执行
            plan.SetPriority(5, Job.Forestry, 8);   // 同一天：按加入顺序在 7 之后
            plan.SetQuota(20, Job.Mining, 1);
            Assert.Equal(5, plan.At(0).Day);
            Assert.Equal(7, ((SetPriorityCommand)plan.At(0).Command).Priority);
            Assert.Equal(8, ((SetPriorityCommand)plan.At(1).Command).Priority);
            Assert.Equal(20, plan.At(2).Day);
            Assert.Equal(SetPriorityCommand.Id, plan.At(2).Command.TypeId);
            Assert.Equal(SetQuotaCommand.Id, plan.At(3).Command.TypeId);

            CommandPlanResult r;
            Simulation sim;
            RunPlan(2UL, s, plan, out r, out sim);
            Assert.Equal(4, r.Accepted);
            Assert.Equal(4, sim.CommandLog.Count);
            long tpd = s.TicksPerDay;
            Assert.Equal(5 * tpd, sim.CommandLog[0].Tick);
            Assert.Equal(5 * tpd, sim.CommandLog[1].Tick);
            Assert.Equal(20 * tpd, sim.CommandLog[2].Tick);
            Assert.Equal(SetPriorityCommand.Id, sim.CommandLog[2].TypeId);
            Assert.Equal(SetQuotaCommand.Id, sim.CommandLog[3].TypeId);
            WorkforcePlayerView wf = sim.Player.Get<WorkforcePlayerView>();
            Assert.Equal(9, wf.Priority(Job.Forestry));
            Assert.Equal(1, wf.Quota(Job.Mining));
        }

        [Fact]
        public void RejectedCommands_AreRecordedWithReasons_AndCrossCheckedAgainstSystemCounters()
        {
            Scenario s = Years(1);
            WorkshopParams w = Workshop();
            CommandPlan plan = new CommandPlan("rejects");
            plan.SetQuota(3, 99, 1);
            plan.SetPriority(3, Job.Farming, 0);
            plan.WorkshopOrder(3, Craft.BurnFuel, 0);
            plan.WorkshopOrder(3, 99, 1);
            plan.SetEducationPolicy(3, 2, 400, 3, 150);
            for (int i = 0; i < w.QueueCap + 2; i++) plan.WorkshopOrder(4, Craft.FireBrick, 1);
            CommandPlanResult r;
            Simulation sim;
            RunPlan(3UL, s, plan, out r, out sim);
            Assert.Equal(plan.Count, r.Outcomes.Count);
            Assert.Equal(CommandStatus.Rejected, r.Outcomes[0].Status);
            Assert.Contains("岗位", r.Outcomes[0].Reason);
            Assert.Contains("优先级", r.Outcomes[1].Reason);
            Assert.Contains("批数", r.Outcomes[2].Reason);
            Assert.Contains("配方", r.Outcomes[3].Reason);
            Assert.Contains("教育", r.Outcomes[4].Reason);
            int queueFull = 0;
            for (int i = 5; i < r.Outcomes.Count; i++) { if (r.Outcomes[i].Reason.Contains("队列已满")) queueFull++; }
            Assert.True(queueFull >= 2);
            Assert.Equal(r.Accepted + r.Rejected, plan.Count);
            // 被拒绝的命令同样进入命令日志（与玩家下了一条无效命令相同），回放一致
            Assert.Equal(plan.Count, sim.CommandLog.Count);
        }

        [Fact]
        public void CommandsAfterTheRunEnds_AreReportedAsNotExecuted()
        {
            Scenario s = Years(1);
            CommandPlan plan = new CommandPlan("late");
            plan.SetQuota(10, Job.Mining, 1);
            plan.SetQuota(360 * 3, Job.Mining, 0);
            CommandPlanResult r;
            Simulation sim;
            RunPlan(1UL, s, plan, out r, out sim);
            Assert.Equal(1, r.Accepted);
            Assert.Equal(1, r.NotExecuted);
            Assert.Equal(CommandStatus.NotExecuted, r.Outcomes[1].Status);
            Assert.NotEqual("", r.Outcomes[1].Reason);
        }

        [Fact]
        public void Strategies_UseOnlyTheFourCommands_AndRestoreTheCalibrationV1Defaults()
        {
            JObject wf = JObject.Parse(File.ReadAllText(Path.Combine(Content, "workforce.json")));
            Assert.Equal(ManagementStrategies.DefaultFarmingPriority, (int)wf["job1"]["default_priority"]);
            Assert.Equal(ManagementStrategies.DefaultForestryPriority, (int)wf["job2"]["default_priority"]);
            Assert.Equal(ManagementStrategies.DefaultForestryQuota, (int)wf["job2"]["default_quota"]);
            for (int n = 0; n < ManagementStrategies.Names.Length; n++)
            {
                CommandPlan p = ManagementStrategies.Build(ManagementStrategies.Names[n], 5);
                for (int i = 0; i < p.Count; i++)
                {
                    int t = p.At(i).Command.TypeId;
                    Assert.True(t == SetQuotaCommand.Id || t == SetPriorityCommand.Id || t == WorkshopOrderCommand.Id || t == Colony.Core.Education.SetEducationPolicyCommand.Id);
                    Assert.True(p.At(i).Day < 5 * 360);
                    if (i > 0) Assert.True(p.At(i).Day >= p.At(i - 1).Day);
                }
            }
            Assert.Equal(0, ManagementStrategies.Build(ManagementStrategies.Default, 5).Count);
            Assert.Throws<ArgumentException>(() => ManagementStrategies.Build("excellent", 5));
        }
    }
}
