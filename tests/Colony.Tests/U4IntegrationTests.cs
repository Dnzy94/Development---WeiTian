using System;
using System.Collections.Generic;
using Colony.Core.Agriculture;
using Colony.Core.Education;
using Colony.Core.Kernel;
using Colony.Core.Population;
using Colony.Core.Skills;
using Colony.Core.Storage;
using Colony.Core.Workforce;
using Colony.Core.Workshop;
using Colony.Core.World;
using Colony.IO;
using Colony.Runtime;
using Xunit;

namespace Colony.Tests
{
    /// <summary>
    /// U4 完成阶段的补充测试：默认政策等价于 U3 链路、暂停与目标分离、不抢人、命令生命周期、存读档完整流程、命令回放、
    /// 速度与帧率无关、优先级改变带来的预期教育差异。
    /// </summary>
    public class U4IntegrationTests
    {
        private static string Content { get { return RepoPaths.Combine("content"); } }

        private sealed class Rig
        {
            public GameSession S;
            public ManagementController M;
            public SettlementView V;
            public Rig(ulong seed)
            {
                S = new GameSession(Content, seed);
                M = new ManagementController(S);
                V = new SettlementView(S, new ResidentView(S), SettlementView.LoadUiParams(Content));
                V.AttachManagement(M);
            }
            public Simulation Sim { get { return S.Simulation; } }
            public WorkforceOracleView Work { get { return Sim.Oracle.Get<WorkforceOracleView>(); } }
            public PopulationOracleView Pop { get { return Sim.Oracle.Get<PopulationOracleView>(); } }
            public WorkshopOracleView Shop { get { return Sim.Oracle.Get<WorkshopOracleView>(); } }
            public StorageOracleView Store { get { return Sim.Oracle.Get<StorageOracleView>(); } }
            public EducationOracleView Edu { get { return Sim.Oracle.Get<EducationOracleView>(); } }
        }

        /// <summary>把一个模拟里"社会结果"的全部可比数据串起来：每个人的在世、岗位、健康、各技能、授课/听课/师傅、资格，各资源库存，工坊完成批数，资格与创新。</summary>
        private static string Society(Simulation sim)
        {
            PopulationOracleView pop = sim.Oracle.Get<PopulationOracleView>();
            EducationOracleView edu = sim.Oracle.Get<EducationOracleView>();
            SkillsOracleView sk = sim.Oracle.Get<SkillsOracleView>();
            StorageOracleView st = sim.Oracle.Get<StorageOracleView>();
            WorkshopOracleView ws = sim.Oracle.Get<WorkshopOracleView>();
            System.Text.StringBuilder b = new System.Text.StringBuilder();
            for (int id = 1; id <= pop.PersonCount; id++)
            {
                b.Append(pop.IsAlive(id) ? 1 : 0).Append(',').Append(pop.JobOf(id)).Append(',').Append(pop.Health(id)).Append(',');
                for (int k = 0; k < pop.SkillCount; k++) b.Append(pop.Skill(id, k)).Append(',');
                b.Append(edu.TeachingSkill(id)).Append(',').Append(edu.AttendingSkill(id)).Append(',').Append(edu.MentorOf(id)).Append(',');
                b.Append(sk.Model.PrimarySpecialty(id)).Append(',').Append(sk.Model.SecondSpecialty(id)).Append(';');
            }
            for (int k = 0; k < ResourceKind.ExtendedCount; k++) b.Append(st.Stock(k)).Append(',');
            for (int r = 0; r < Craft.Count; r++) b.Append(ws.BatchesDone(r)).Append(',');
            b.Append(sk.TotalGraduates).Append(',').Append(edu.TeacherDays).Append(',').Append(sk.Library == null ? 0 : sk.Library.BookCount).Append(',');
            b.Append(sk.Innovation == null ? 0 : sk.Innovation.RecordCount);
            return b.ToString();
        }

        // ---------- 默认政策 = U3 链路 ----------

        [Fact]
        public void DefaultPolicy_WithWorksiteControlOn_BehavesExactlyLikeTheU3Chain_EveryDay()
        {
            for (ulong seed = 1; seed <= 3; seed++)
            {
                TerrainData t1, t2;
                Simulation withControl = SettlementFactory.Create(Content, seed, 4, true, out t1);
                Simulation u3 = SettlementFactory.Create(Content, seed, 4, false, out t2);
                Assert.True(withControl.Oracle.Get<WorkforceOracleView>().WorksiteControl);
                Assert.False(u3.Oracle.Get<WorkforceOracleView>().WorksiteControl);
                for (int day = 0; day < 360 * 2; day++)
                {
                    withControl.Step(4);
                    u3.Step(4);
                    Assert.Equal(Society(u3), Society(withControl));   // 岗位、教育、资源、人口、技能、生产、资格、书、创新逐日相同
                }
            }
        }

        [Fact]
        public void TieringPriorities_KeepsTeachersStudentsAndOutcomes_IdenticalToDefault()
        {
            // 把一个岗位设为 Normal（等于默认档位）：触发档位编码（全部岗位 30 + d、教育优先级 +30），社会结果逐日与默认相同
            Rig a = new Rig(4), b = new Rig(4);
            a.M.SetTier(Job.Mining, PriorityTier.Normal);
            for (int day = 0; day < 360; day++)
            {
                a.S.StepDays(1); b.S.StepDays(1);
                Assert.Equal(Society(b.Sim), Society(a.Sim));
            }
            Assert.Equal(33, a.Edu.Priority);
            Assert.Equal(3, b.Edu.Priority);
        }

        [Fact]
        public void LowFarmingPriority_HasTheExpectedEducationEffect_FarmersMayTeach()
        {
            // S6：岗位优先级 < 教育优先级的在岗者不被抽去授课。默认农业（1 < 3）受保护；改成 Low（41 > 33）后农民可以被安排授课。
            int defaultFarmerTeaching = 0, lowFarmerTeaching = 0;
            for (ulong seed = 1; seed <= 4; seed++)
            {
                Rig a = new Rig(seed), b = new Rig(seed);
                b.M.SetTier(Job.Farming, PriorityTier.Low);
                for (int day = 0; day < 360; day++)
                {
                    a.S.StepDays(1); b.S.StepDays(1);
                    for (int id = 1; id <= a.Pop.PersonCount; id++)
                    {
                        if (a.Pop.IsAlive(id) && a.Pop.JobOf(id) == Job.Farming && a.Edu.TeachingSkill(id) != 0) defaultFarmerTeaching++;
                        if (b.Pop.IsAlive(id) && b.Pop.JobOf(id) == Job.Farming && b.Edu.TeachingSkill(id) != 0) lowFarmerTeaching++;
                    }
                }
            }
            Assert.Equal(0, defaultFarmerTeaching);
            Assert.True(lowFarmerTeaching > 0, "农业 Low 后农民可以授课");
        }

        // ---------- 暂停与目标分离 ----------

        [Fact]
        public void Pause_KeepsThePlayersTarget_AndResumeUsesIt()
        {
            Rig r = new Rig(2);
            r.M.SetTarget(Job.Farming, 5);
            r.S.StepDays(3);
            r.M.SetPaused(Job.Farming, true);
            r.S.StepDays(3);
            r.V.Refresh();
            JobRow row = r.V.JobRowOf(Job.Farming);
            Assert.Equal(5, r.Work.Quota(Job.Farming));          // 玩家目标没被改成 0
            Assert.Equal(0, r.Work.EffectiveQuota(Job.Farming)); // 只是有效配额为 0
            Assert.True(row.Paused);
            Assert.Equal(5, row.Quota);
            Assert.Equal(0, row.EffectiveQuota);
            Assert.Equal(0, r.Work.Filled(Job.Farming));
            r.M.SetPaused(Job.Farming, false);
            r.S.StepDays(1);
            Assert.Equal(5, r.Work.EffectiveQuota(Job.Farming));
            Assert.Equal(5, r.Work.Quota(Job.Farming));
        }

        [Fact]
        public void PausingOneWorksite_DoesNotStopUnrelatedJobs()
        {
            Rig r = new Rig(3);
            r.S.StepDays(30);
            r.M.SetPaused(Job.Mining, true);
            r.S.StepDays(1);
            int[] before = new int[Craft.Count];
            for (int c = 0; c < Craft.Count; c++) before[c] = r.Shop.BatchesDone(c);
            long food = r.Store.Produced(ResourceKind.Food);
            int otherWorkingDays = 0;
            for (int day = 0; day < 120; day++)
            {
                r.S.StepDays(1);
                r.V.Refresh();
                foreach (ResidentViewModel p in r.V.Residents.Residents) if (p.Status == ResidentStatus.Working && p.Job != Job.Mining) otherWorkingDays++;
                Assert.Equal(0, r.Work.Filled(Job.Mining));
            }
            Assert.Equal(before[Craft.QuarryStone], r.Shop.BatchesDone(Craft.QuarryStone));
            Assert.Equal(before[Craft.DigClay], r.Shop.BatchesDone(Craft.DigClay));
            Assert.True(r.Shop.BatchesDone(Craft.GatherTimber) > before[Craft.GatherTimber], "伐木照常");
            Assert.True(otherWorkingDays > 0, "其他行业照常有人真实开工");
            Assert.True(r.Store.Produced(ResourceKind.Food) >= food);
        }

        [Fact]
        public void Priority_DoesNotTakeWorkersFromOtherActiveJobs()
        {
            for (ulong seed = 1; seed <= 3; seed++)
            {
                Rig r = new Rig(seed);
                r.S.StepDays(40);
                r.M.SetTarget(Job.Forestry, 20);
                r.M.SetTier(Job.Forestry, PriorityTier.Critical);
                for (int day = 0; day < 60; day++)
                {
                    int[] jobs = new int[r.Pop.PersonCount + 1];
                    int[] quota = new int[Job.Count + 1];
                    for (int id = 1; id <= r.Pop.PersonCount; id++) jobs[id] = r.Pop.JobOf(id);
                    r.S.StepDays(1);
                    for (int id = 1; id <= r.Pop.PersonCount; id++)
                    {
                        if (!Job.IsValid(jobs[id]) || jobs[id] == Job.Forestry) continue;
                        // 其他行业的配额没变、没超额：这个人不会被直接改派到伐木
                        Assert.NotEqual(Job.Forestry, r.Pop.JobOf(id));
                    }
                }
            }
        }

        // ---------- 命令生命周期 ----------

        [Fact]
        public void CommandLifecycle_PendingThenApplied_SupersededAndRejectedAreExplicit()
        {
            Rig r = new Rig(1);
            r.S.SetSpeed(SimSpeed.Paused);
            r.M.SetTarget(Job.Farming, 7);
            r.M.SetTarget(Job.Farming, 8);   // 同一 tick 再改：前一条被覆盖
            List<string> notices = r.M.TakeNotices();
            Assert.Contains(notices, n => n.Contains("target change pending: 8") && n.Contains("effective next game day"));
            Assert.Equal(CommandState.Superseded, r.M.Records[0].State);
            Assert.Equal(CommandState.Pending, r.M.Records[1].State);
            Assert.True(r.V.Refresh());
            JobRow row = r.V.JobRowOf(Job.Farming);
            Assert.True(row.TargetPending);
            Assert.Equal(8, row.Quota);
            Assert.Equal(6, row.AppliedQuota);                  // 待执行不冒充已生效
            r.S.Update(5000000);
            Assert.Equal(CommandState.Pending, r.M.Records[1].State); // 游戏暂停：不推进、不执行
            r.S.StepTicks(1);
            Assert.Equal(CommandState.Applied, r.M.Records[1].State);
            Assert.Contains(r.M.TakeNotices(), n => n.StartsWith("Farming target updated: 8."));
            r.V.Refresh();
            Assert.False(r.V.JobRowOf(Job.Farming).TargetPending);
            Assert.Equal(8, r.V.JobRowOf(Job.Farming).AppliedQuota);

            // 非法命令：明确拒绝
            CommandResult bad = r.M.SetTarget(Job.Farming, -3);
            Assert.False(bad.Accepted);
            Assert.StartsWith("Invalid command:", bad.Message);
            // 队列上限：明确提示
            int accepted = 0;
            string rejected = null;
            for (int i = 0; i < 200; i++)
            {
                CommandResult x = r.M.SetTarget(Job.Mining, i % 2 == 0 ? 3 : 4);
                if (x.Submitted) accepted++;
                if (!x.Accepted) rejected = x.Message;
            }
            Assert.Equal(ManagementController.MaxPendingPerTick, r.M.PendingCount);
            Assert.Equal(ManagementController.MaxPendingPerTick, accepted);
            Assert.Equal("Invalid command: too many changes waiting; resume the game to apply them", rejected);
        }

        [Fact]
        public void PendingCommands_SurviveSaveLoad_AndStillShowAsPending()
        {
            Rig r = new Rig(2);
            r.S.StepDays(2);
            r.M.SetTarget(Job.Cooking, 3);
            r.M.SetPaused(Job.Textile, true);
            byte[] save = r.S.Save();
            r.S.StepTicks(1);
            Assert.Equal(3, r.Work.Quota(Job.Cooking));
            r.S.Load(save);
            Assert.True(r.M.TargetPending(Job.Cooking));        // 从 Core 队列读出：读档后照样显示为待执行
            Assert.True(r.M.PausePending(Job.Textile));
            Assert.Equal(1, r.Work.Quota(Job.Cooking));
            r.S.StepTicks(1);
            Assert.Equal(3, r.Work.Quota(Job.Cooking));
            Assert.True(r.Work.IsPaused(Job.Textile));
            Assert.Equal(0, r.M.PendingCount);
        }

        // ---------- 存读档完整流程 ----------

        [Fact]
        public void SaveLoad_FullFlow_RestoresSettings_AndContinuesIdenticallyToAControl()
        {
            Rig r = new Rig(6);
            r.S.StepDays(10);
            r.M.SetTarget(Job.Farming, 8);
            r.M.SetTier(Job.Forestry, PriorityTier.Low);
            r.M.SetPaused(Job.Mining, true);
            r.S.StepDays(1);
            byte[] save = r.S.Save();
            ulong savedHash = r.S.StateHash();
            r.S.StepDays(30);
            r.M.SetTarget(Job.Farming, 3);
            r.M.SetTier(Job.Forestry, PriorityTier.Critical);
            r.M.SetPaused(Job.Mining, false);
            r.M.SetPaused(Job.Textile, true);
            r.S.StepDays(5);
            r.S.Load(save);
            Assert.Equal(savedHash, r.S.StateHash());
            Assert.Equal(8, r.M.Target(Job.Farming));
            Assert.Equal(PriorityTier.Low, r.M.Tier(Job.Forestry));
            Assert.True(r.M.Paused(Job.Mining));
            Assert.False(r.M.Paused(Job.Textile));
            Assert.Equal(0, r.M.PendingCount);
            r.S.StepDays(50);

            GameSession control = new GameSession(Content, 6);
            control.Load(save);
            control.StepDays(50);
            Assert.Equal(control.StateHash(), r.S.StateHash());
            Assert.Equal(Society(control.Simulation), Society(r.Sim));
        }

        // ---------- 命令回放与速度 ----------

        private static void Script(Rig r, Action<Rig> runDays30, Action<Rig> runDays70)
        {
            r.M.SetTarget(Job.Farming, 8);
            r.M.SetTier(Job.Forestry, PriorityTier.Low);
            r.M.SetPaused(Job.Mining, true);
            runDays30(r);
            r.M.SetPaused(Job.Mining, false);
            r.M.SetTier(Job.Farming, PriorityTier.Critical);
            runDays70(r);
        }

        private static void RunFramesTo(Rig r, long tick, SimSpeed[] speeds)
        {
            int frame = 0;
            while (r.Sim.Tick < tick)
            {
                r.S.SetSpeed(speeds[(frame / 37) % speeds.Length]);
                long before = r.Sim.Tick;
                r.S.Update(4000 + (frame % 5) * 3000);           // 不均匀的帧间隔；每帧最多推进 1 个 tick，所以能正好停在目标 tick
                Assert.True(r.Sim.Tick - before <= 1);
                frame++;
            }
            r.S.SetSpeed(SimSpeed.Paused);
        }

        [Fact]
        public void CommandScript_Replays_AndIsIndependentOfSpeedAndFrameRate()
        {
            Rig a = new Rig(9), b = new Rig(9), c = new Rig(9);
            Script(a, x => x.S.StepDays(30), x => x.S.StepDays(70));
            Script(b, x => x.S.StepDays(30), x => x.S.StepDays(70));
            SimSpeed[] speeds = { SimSpeed.X1, SimSpeed.X2, SimSpeed.Paused, SimSpeed.X5, SimSpeed.X10 };
            Script(c, x => RunFramesTo(x, 30 * 4, speeds), x => RunFramesTo(x, 100 * 4, speeds));
            Assert.Equal(400, a.Sim.Tick);
            Assert.Equal(a.Sim.Tick, c.Sim.Tick);
            Assert.Equal(a.S.StateHash(), b.S.StateHash());
            Assert.Equal(a.S.StateHash(), c.S.StateHash());
            Assert.Equal(Society(a.Sim), Society(c.Sim));
            for (int j = 1; j <= Job.Count; j++) Assert.Equal(a.Work.Filled(j), c.Work.Filled(j));
            Simulation replay = ReplayRunner.Replay(delegate { return SettlementFactory.Create(Content, 9UL, 4); }, a.Sim.CommandLog, a.Sim.Tick, null);
            Assert.Equal(a.S.StateHash(), replay.StateHash());
            // 每条命令只执行一次：命令日志里 Mining 的暂停 / 恢复各一条
            int pauses = 0;
            foreach (CommandLogEntry e in a.Sim.CommandLog) if (e.TypeId == SetWorksitePausedCommand.Id) pauses++;
            Assert.Equal(2, pauses);
        }

        [Fact]
        public void ReadingViewsAndUi_DoesNotChangeStateHash()
        {
            Rig a = new Rig(3);
            GameSession plain = new GameSession(Content, 3);
            ManagementController m2 = new ManagementController(plain);
            a.M.SetPaused(Job.Mining, true);
            m2.SetPaused(Job.Mining, true);
            for (int d = 0; d < 60; d++)
            {
                a.S.StepDays(1); plain.StepDays(1);
                a.V.Refresh();
                a.M.TakeNotices();
                for (int j = 1; j <= Job.Count; j++) { a.M.FreeEligible(j); a.M.Target(j); a.M.Tier(j); }
                Assert.Equal(plain.StateHash(), a.S.StateHash());
            }
        }
    }
}
