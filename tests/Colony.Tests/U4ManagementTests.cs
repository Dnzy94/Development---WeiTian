using System;
using System.Collections.Generic;
using Colony.Core.Agriculture;
using Colony.Core.Kernel;
using Colony.Core.Needs;
using Colony.Core.Population;
using Colony.Core.Skills;
using Colony.Core.Storage;
using Colony.Core.Workforce;
using Colony.Core.Workshop;
using Colony.IO;
using Colony.Runtime;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Colony.Tests
{
    /// <summary>U4 玩家管理：目标人数、优先级、工作点暂停——经 ManagementController → Core 命令；居民仍由 Core 自主分配。</summary>
    public class U4ManagementTests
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
        }

        private static WorkshopParams Workshop() { return WorkshopParamFile.Read(RepoPaths.Combine("content", "workshop.json")); }

        // ---------- Workforce ----------

        [Fact]
        public void T01_InitialTargets_AreTheCoreDefaults_NormalTier_NotPaused()
        {
            Rig r = new Rig(1);
            JObject wf = JObject.Parse(System.IO.File.ReadAllText(RepoPaths.Combine("content", "workforce.json")));
            for (int j = 1; j <= Job.Count; j++)
            {
                Assert.Equal((int)wf["job" + j]["default_quota"], r.M.Target(j));
                Assert.Equal(r.Work.Quota(j), r.V.JobRowOf(j).Quota);
                Assert.Equal(PriorityTier.Normal, r.M.Tier(j));
                Assert.False(r.M.Paused(j));
                Assert.False(r.Work.IsPaused(j));
            }
            Assert.True(r.M.WorksiteControl);
        }

        [Fact]
        public void T02_SetTarget_IsAppliedByCoreOnTheNextStep()
        {
            Rig r = new Rig(1);
            CommandResult c = r.M.SetTarget(Job.Farming, 8);
            Assert.True(c.Accepted && c.Submitted);
            Assert.Contains("target change pending: 8", c.Message);
            Assert.Equal(8, r.M.Target(Job.Farming));        // 玩家看到的设置（待执行）
            Assert.Equal(6, r.Work.Quota(Job.Farming));      // Core 还没执行
            r.S.StepTicks(1);
            Assert.Equal(8, r.Work.Quota(Job.Farming));
            Assert.Equal(1, r.M.ChangeTarget(Job.Farming, 1).Accepted ? 1 : 0);
            r.S.StepTicks(1);
            Assert.Equal(9, r.Work.Quota(Job.Farming));
        }

        [Fact]
        public void T03_InvalidTargetsAndJobs_AreRejectedWithAReason_AndNothingReachesCore()
        {
            Rig r = new Rig(1);
            Rig clean = new Rig(1);
            CommandResult[] bad = { r.M.SetTarget(Job.Farming, -1), r.M.SetTarget(Job.Farming, WorkforceParams.MaxQuota + 1), r.M.SetTarget(0, 3),
                r.M.SetTarget(Job.Count + 1, 3), r.M.SetPaused(0, true), r.M.SetTier(9, PriorityTier.High), r.M.ChangeTarget(Job.Mining, -10) };
            foreach (CommandResult c in bad) { Assert.False(c.Accepted); Assert.NotEqual("", c.Message); }
            Assert.Equal(0, r.M.PendingCount);
            r.S.StepDays(3); clean.S.StepDays(3);
            Assert.Equal(clean.S.StateHash(), r.S.StateHash());
            Assert.Equal(0, r.Work.Rejected);
        }

        [Fact]
        public void T04_T06_AssignedWorkers_NeverExceedEligibleLabor_AndQualificationRulesHold()
        {
            for (ulong seed = 1; seed <= 3; seed++)
            {
                Rig r = new Rig(seed);
                for (int j = 1; j <= Job.Count; j++) r.M.SetTarget(j, WorkforceParams.MaxQuota); // 远超人口
                NeedsOracleView needs = r.Sim.Oracle.Get<NeedsOracleView>();
                for (int day = 0; day < 200; day++)
                {
                    r.S.StepDays(1);
                    r.V.Refresh();
                    int assigned = 0;
                    for (int id = 1; id <= r.Pop.PersonCount; id++)
                    {
                        if (r.Pop.HouseholdOf(id) == 0 || !r.Pop.IsAlive(id) || !Job.IsValid(r.Pop.JobOf(id))) continue;
                        assigned++;
                        Assert.Equal(AgeBand.Worker, needs.BandOf(id));                  // 儿童、老人不会被分配
                        Assert.True(r.Pop.Skill(id, r.Pop.JobOf(id) - 1) >= r.Work.MinSkill(r.Pop.JobOf(id)));
                    }
                    int workingAge = 0;
                    for (int id = 1; id <= r.Pop.PersonCount; id++) if (r.Pop.HouseholdOf(id) != 0 && r.Pop.IsAlive(id) && needs.BandOf(id) == AgeBand.Worker) workingAge++;
                    Assert.True(assigned <= workingAge, "实际工人数不超过劳动年龄人口");
                    int sum = 0;
                    foreach (JobRow row in r.V.Jobs) { sum += row.Assigned; Assert.True(row.Assigned <= r.Work.Quota(row.Job)); }
                    Assert.Equal(assigned, sum);
                }
            }
        }

        [Fact]
        public void T05_Priority_DecidesWhoGetsScarceLabor_WithinCoreRules()
        {
            int critical = 0, low = 0;
            for (ulong seed = 1; seed <= 4; seed++)
            {
                Rig a = new Rig(seed), b = new Rig(seed);
                foreach (Rig r in new[] { a, b }) { r.M.SetTarget(Job.Mining, 20); r.M.SetTarget(Job.Textile, 20); }
                a.M.SetTier(Job.Mining, PriorityTier.Critical); a.M.SetTier(Job.Textile, PriorityTier.Low);
                b.M.SetTier(Job.Mining, PriorityTier.Low); b.M.SetTier(Job.Textile, PriorityTier.Critical);
                a.S.StepDays(30); b.S.StepDays(30);
                critical += a.Work.Filled(Job.Mining);
                low += b.Work.Filled(Job.Mining);
                Assert.True(a.Work.Priority(Job.Mining) < a.Work.Priority(Job.Textile));
                Assert.Equal(PriorityTier.Critical, a.M.Tier(Job.Mining));
                Assert.Equal(PriorityTier.Low, a.M.Tier(Job.Textile));
                Assert.Equal(PriorityTier.Normal, a.M.Tier(Job.Farming));              // 其他岗位改写为 Normal，顺序不变
                for (int j = 1; j < Job.Count; j++)
                    if (j != Job.Mining && j != Job.Textile)
                        Assert.Equal(30 + WorkforceParamFile.Read(RepoPaths.Combine("content", "workforce.json")).DefaultPriority[j - 1], a.Work.Priority(j));
            }
            Assert.True(critical > low, "Critical 的行业拿到更多稀缺劳力: " + critical + " vs " + low);
        }

        [Fact]
        public void T05b_TieringPreservesTheDefaultAllocation()
        {
            // 把一个岗位设为 Normal：所有岗位进入档位编码，相对顺序不变 → 分配与默认完全相同
            Rig a = new Rig(2), b = new Rig(2);
            a.M.SetTier(Job.Cooking, PriorityTier.Normal);
            for (int d = 0; d < 300; d++)
            {
                a.S.StepDays(1); b.S.StepDays(1);
                Colony.Core.Education.EducationOracleView ea = a.Sim.Oracle.Get<Colony.Core.Education.EducationOracleView>(), eb = b.Sim.Oracle.Get<Colony.Core.Education.EducationOracleView>();
                for (int id = 1; id <= a.Pop.PersonCount; id++)
                {
                    Assert.Equal(b.Pop.JobOf(id), a.Pop.JobOf(id));
                    Assert.Equal(eb.TeachingSkill(id), ea.TeachingSkill(id));      // 授课安排也不变（教育优先级同步平移）
                    Assert.Equal(eb.AttendingSkill(id), ea.AttendingSkill(id));
                }
                for (int k = 0; k < ResourceKind.ExtendedCount; k++) Assert.Equal(b.Store.Stock(k), a.Store.Stock(k));
            }
        }

        [Fact]
        public void T07_LoweringOneTargetAndRaisingAnother_MovesResidentsBetweenJobs()
        {
            Rig r = new Rig(1);
            r.S.StepDays(20);
            HashSet<int> farmers = new HashSet<int>();
            for (int id = 1; id <= r.Pop.PersonCount; id++) if (r.Pop.IsAlive(id) && r.Pop.JobOf(id) == Job.Farming) farmers.Add(id);
            Assert.NotEmpty(farmers);
            r.M.SetTarget(Job.Farming, 0);
            r.M.SetTarget(Job.Forestry, 10);
            r.M.SetTier(Job.Forestry, PriorityTier.Critical);
            r.S.StepDays(10);
            int moved = 0;
            foreach (int id in farmers) if (r.Pop.IsAlive(id) && r.Pop.JobOf(id) == Job.Forestry) moved++;
            Assert.Equal(0, r.Work.Filled(Job.Farming));
            Assert.True(moved > 0, "原来的农民换到了伐木");
        }

        [Fact]
        public void T08_UnfulfillableTarget_IsExplainedWithCurrentAndRequested()
        {
            Rig r = new Rig(1);
            r.M.SetTarget(Job.Farming, 40);
            r.S.StepDays(30);
            r.V.Refresh();
            JobRow row = r.V.JobRowOf(Job.Farming);
            Assert.True(row.Assigned < 40);
            Assert.Equal(0, row.FreeEligible);
            Assert.Contains("Cannot fulfil target. Current: " + row.Assigned + ", Requested: 40. No available qualified workers. Reduce another job's target to free workers.", row.Shortfall);
            Assert.Equal(row.Assigned, r.Work.Filled(Job.Farming));
            Rig ok = new Rig(1);
            ok.S.StepDays(30);
            ok.V.Refresh();
            foreach (JobRow j in ok.V.Jobs) if (j.Assigned == j.Quota) Assert.Equal("", j.Shortfall);
        }

        // ---------- Production ----------

        [Fact]
        public void T09_T11_PausingEverything_StopsProduction_InputUse_AndRealWork()
        {
            Rig r = new Rig(3);
            r.S.StepDays(60);
            WorkshopParams wp = Workshop();
            for (int j = 1; j <= Job.Count; j++) Assert.True(r.M.SetPaused(j, true).Submitted);
            r.S.StepDays(1);
            for (int j = 1; j <= Job.Count; j++) Assert.True(r.Work.IsPaused(j));
            int[] done = new int[Craft.Count];
            for (int c = 0; c < Craft.Count; c++) done[c] = r.Shop.BatchesDone(c);
            int[] innovation = new int[Job.Count + 1];
            SkillsPlayerView sp = r.Sim.Player.Get<SkillsPlayerView>();
            for (int j = 1; j <= Job.Count; j++) innovation[j] = sp.InnovationTiers(j);
            for (int day = 0; day < 60; day++)
            {
                r.S.StepDays(1);
                r.V.Refresh();
                for (int c = 0; c < Craft.Count; c++) Assert.Equal(done[c], r.Shop.BatchesDone(c));              // 不开始新生产
                for (int k = 0; k < ResourceKind.ExtendedCount; k++)
                {
                    Assert.Equal(0, r.Store.LastDayFlow(k, FlowCause.OutInput));                                // 不消耗原料
                    Assert.Equal(0, r.Store.LastDayFlow(k, FlowCause.InProcess));
                    Assert.Equal(0, r.Store.LastDayFlow(k, FlowCause.InGather));
                }
                for (int i = 0; i < r.Shop.QueueLength; i++) Assert.Equal(WorkshopModel.StatusPaused, r.Shop.OrderStatus(i));
                Assert.Equal(0, r.V.Population.Working);                                                         // 没有人真实工作
                for (int j = 1; j <= Job.Count; j++)
                {
                    Assert.Equal(0, r.Work.Filled(j));                                                           // 工人被释放
                    Assert.Equal("Paused", r.V.Workplace(j).Status);
                    Assert.False(r.V.Workplace(j).Active);
                    Assert.Equal(innovation[j], sp.InnovationTiers(j));
                }
            }
        }

        [Fact]
        public void T10_PausedOrders_KeepTheirProgress_AndDoNotTimeOut()
        {
            Rig r = new Rig(1);
            r.S.StepDays(40);
            r.Sim.Enqueue(new WorkshopOrderCommand(Craft.MakeTool, 3)); // 现有玩家命令 33：确保有一张手工订单
            r.S.StepDays(1);
            int craftOrders = 0;
            for (int i = 0; i < r.Shop.QueueLength; i++) if (Workshop().Job[r.Shop.OrderRecipe(i)] == Job.Crafting) craftOrders++;
            Assert.True(craftOrders > 0, "前提：有手工订单");
            r.M.SetPaused(Job.Crafting, true);
            r.S.StepDays(1);
            List<string> before = Orders(r, Job.Crafting);
            r.S.StepDays(90); // 远超订单超时 30 天
            Assert.Equal(before, Orders(r, Job.Crafting));
        }

        private static List<string> Orders(Rig r, int job)
        {
            List<string> o = new List<string>();
            for (int i = 0; i < r.Shop.QueueLength; i++)
            {
                int rc = r.Shop.OrderRecipe(i);
                if (Workshop().Job[rc] != job) continue;
                o.Add(rc + ":" + r.Shop.OrderBatches(i) + ":" + r.Shop.OrderProgress(i) + ":" + r.Shop.OrderCredit(i) + ":" + r.Shop.OrderBlockedDays(i));
            }
            return o;
        }

        [Fact]
        public void T12_Resume_RestoresWorkersAndProduction()
        {
            Rig r = new Rig(3);
            r.S.StepDays(30);
            r.M.SetPaused(Job.Forestry, true);
            r.S.StepDays(20);
            Assert.Equal(0, r.Work.Filled(Job.Forestry));
            int done = r.Shop.BatchesDone(Craft.GatherTimber) + r.Shop.BatchesDone(Craft.BurnFuel);
            Assert.True(r.M.SetPaused(Job.Forestry, false).Submitted);
            r.S.StepDays(5);
            r.V.Refresh();
            Assert.False(r.Work.IsPaused(Job.Forestry));
            JobRow row = r.V.JobRowOf(Job.Forestry);
            if (row.Assigned < row.Quota)
            {
                // Core 不从其他行业抢人：暂停期间放出的人已被别的行业补走，就要说明原因；玩家降低别的目标后才有人可补
                Assert.True(row.FreeEligible > 0 || row.Shortfall.Contains("No available qualified workers"), row.Shortfall);
                r.M.SetTarget(Job.Farming, 2);
            }
            r.S.StepDays(35);
            Assert.True(r.Work.Filled(Job.Forestry) > 0, "恢复后重新补人");
            Assert.True(r.Shop.BatchesDone(Craft.GatherTimber) + r.Shop.BatchesDone(Craft.BurnFuel) > done, "恢复后重新生产");
        }

        [Fact]
        public void T13_T14_WorksiteStatus_MatchesCore_InputsAndRealWork()
        {
            bool sawMissing = false, sawActive = false;
            WorkshopParams wp = Workshop();
            for (ulong seed = 1; seed <= 3; seed++)
            {
                Rig r = new Rig(seed);
                for (int day = 0; day < 400; day++)
                {
                    r.S.StepDays(1);
                    r.V.Refresh();
                    foreach (WorkplaceRow w in r.V.Workplaces)
                    {
                        bool worked = false;
                        foreach (ResidentViewModel p in r.V.Residents.Residents) if (p.Job == w.Job && p.Status == ResidentStatus.Working) worked = true;
                        Assert.Equal(worked && !r.Work.IsPaused(w.Job), w.Active);                       // Active ⇔ 上一日真实开工
                        HashSet<string> missing = new HashSet<string>();
                        for (int i = 0; i < r.Shop.QueueLength; i++)
                        {
                            int rc = r.Shop.OrderRecipe(i);
                            if (wp.Job[rc] != w.Job || r.Shop.OrderStatus(i) != WorkshopModel.StatusWaitingInputs) continue;
                            if (wp.In1Kind[rc] >= 0 && r.Store.Stock(wp.In1Kind[rc]) < wp.In1Qty[rc]) missing.Add(StorageParamFile.ResourceName(wp.In1Kind[rc]));
                            if (wp.In2Kind[rc] >= 0 && r.Store.Stock(wp.In2Kind[rc]) < wp.In2Qty[rc]) missing.Add(StorageParamFile.ResourceName(wp.In2Kind[rc]));
                        }
                        Assert.True(missing.SetEquals(w.MissingInputs));
                        if (!w.Active && missing.Count > 0) { Assert.StartsWith("Waiting for inputs (", w.Status); sawMissing = true; }
                        if (w.Active) { Assert.Equal("Active", w.Status); sawActive = true; }
                    }
                }
            }
            Assert.True(sawMissing && sawActive);
        }

        // ---------- Commands ----------

        [Fact]
        public void T15_CommandsTakeEffectAtTheNextSimulationDay()
        {
            Rig r = new Rig(1);
            r.S.StepDays(10);
            r.S.StepTicks(1);                                    // 一天中间（tick % 4 == 1）
            int tpd = r.S.TicksPerDay;
            Assert.NotEqual(0, r.Sim.Tick % tpd);
            int[] jobs = new int[r.Pop.PersonCount + 1];
            for (int id = 1; id <= r.Pop.PersonCount; id++) jobs[id] = r.Pop.JobOf(id);
            r.M.SetTarget(Job.Farming, 0);
            while (r.Sim.Tick % tpd != 0)
            {
                r.S.StepTicks(1);
                Assert.Equal(0, r.Work.Quota(Job.Farming));     // 配额已写入 Core，但
                for (int id = 1; id <= r.Pop.PersonCount; id++) Assert.Equal(jobs[id], r.Pop.JobOf(id)); // 日内不调整任何人
            }
            r.S.StepTicks(1);                                    // 下一天的第一个 tick：每日调整
            Assert.Equal(0, r.Work.Filled(Job.Farming));
        }

        [Fact]
        public void T16_PausedGame_DoesNotAdvanceCore_CommandsWait()
        {
            Rig r = new Rig(1);
            r.S.SetSpeed(SimSpeed.Paused);
            long tick = r.Sim.Tick;
            r.M.SetTarget(Job.Farming, 3);
            r.M.SetPaused(Job.Mining, true);
            Assert.Contains("effective next game day (game is paused)", r.M.LastMessage);
            r.S.Update(10000000);
            Assert.Equal(tick, r.Sim.Tick);
            Assert.Equal(6, r.Work.Quota(Job.Farming));
            Assert.False(r.Work.IsPaused(Job.Mining));
            Assert.Equal(2, r.M.PendingCount);
            r.S.SetSpeed(SimSpeed.X1);
            while (r.Sim.Tick == tick) r.S.Update(100000);
            Assert.Equal(3, r.Work.Quota(Job.Farming));
            Assert.True(r.Work.IsPaused(Job.Mining));
            Assert.Equal(0, r.M.PendingCount);
        }

        [Fact]
        public void T17_RepeatedSubmissions_AreNotDuplicated()
        {
            Rig r = new Rig(1);
            int submitted = 0;
            for (int frame = 0; frame < 200; frame++)
            {
                if (r.M.SetTarget(Job.Farming, 8).Submitted) submitted++;
                if (r.M.SetPaused(Job.Textile, true).Submitted) submitted++;
                if (r.M.SetTier(Job.Cooking, PriorityTier.High).Submitted) submitted++;
            }
            Assert.Equal(3, submitted);
            r.S.StepTicks(1);
            int quota = 0, pause = 0;
            foreach (CommandLogEntry e in r.Sim.CommandLog) { if (e.TypeId == SetQuotaCommand.Id) quota++; if (e.TypeId == SetWorksitePausedCommand.Id) pause++; }
            Assert.Equal(1, quota);
            Assert.Equal(1, pause);
            for (int i = 0; i < 10000; i++) r.M.ChangeTarget(Job.Mining, (i % 2) == 0 ? 1 : -1); // 暂停中狂点：受上限保护，不会塞满 Core 队列
            Assert.True(r.M.PendingCount <= ManagementController.MaxPendingPerTick);
        }

        [Fact]
        public void T18_MultipleCommandsInOneDay_AreAppliedInSubmissionOrder()
        {
            Rig a = new Rig(1), b = new Rig(1), c = new Rig(1);
            a.M.SetTarget(Job.Farming, 8); a.M.SetTarget(Job.Farming, 9); a.M.SetPaused(Job.Mining, true); a.M.SetPaused(Job.Mining, false);
            b.M.SetTarget(Job.Farming, 8); b.M.SetTarget(Job.Farming, 9); b.M.SetPaused(Job.Mining, true); b.M.SetPaused(Job.Mining, false);
            c.M.SetTarget(Job.Farming, 9); c.M.SetTarget(Job.Farming, 8);
            foreach (Rig r in new[] { a, b, c }) r.S.StepDays(50);
            Assert.Equal(9, a.Work.Quota(Job.Farming));
            Assert.False(a.Work.IsPaused(Job.Mining));
            Assert.Equal(8, c.Work.Quota(Job.Farming));
            Assert.Equal(a.S.StateHash(), b.S.StateHash());
        }

        // ---------- Persistence ----------

        [Fact]
        public void T19_SaveLoad_RestoresManagementSettings()
        {
            Rig r = new Rig(2);
            r.M.SetTarget(Job.Farming, 8);
            r.M.SetTier(Job.Forestry, PriorityTier.Low);
            r.M.SetPaused(Job.Mining, true);
            r.S.StepDays(5);
            byte[] save = r.S.Save();
            ulong hash = r.S.StateHash();
            r.M.SetTarget(Job.Farming, 2);
            r.M.SetTier(Job.Forestry, PriorityTier.Critical);
            r.M.SetPaused(Job.Mining, false);
            r.S.StepDays(5);
            Assert.Equal(2, r.Work.Quota(Job.Farming));
            r.S.Load(save);
            Assert.Equal(hash, r.S.StateHash());
            Assert.Equal(8, r.M.Target(Job.Farming));
            Assert.Equal(PriorityTier.Low, r.M.Tier(Job.Forestry));
            Assert.True(r.M.Paused(Job.Mining));
            Assert.True(r.Work.IsPaused(Job.Mining));
            // 待执行的命令也进存档：暂停时提交、立即存档，读档后照样在下一次 Step 执行
            r.M.SetTarget(Job.Cooking, 4);
            byte[] withPending = r.S.Save();
            r.S.Load(withPending);
            r.S.StepTicks(1);
            Assert.Equal(4, r.Work.Quota(Job.Cooking));
        }

        [Fact]
        public void T20_StateHash_ReflectsManagementPolicy()
        {
            Rig a = new Rig(5), b = new Rig(5);
            a.S.StepDays(2); b.S.StepDays(2);
            Assert.Equal(a.S.StateHash(), b.S.StateHash());
            a.M.SetPaused(Job.Textile, true);
            a.S.StepTicks(1); b.S.StepTicks(1);
            Assert.NotEqual(a.S.StateHash(), b.S.StateHash());              // 暂停位图进 StateHash
            Rig c = new Rig(5), d = new Rig(5);
            c.M.SetTier(Job.Mining, PriorityTier.High);
            c.S.StepTicks(1); d.S.StepTicks(1);
            Assert.NotEqual(c.S.StateHash(), d.S.StateHash());              // 优先级进 StateHash
        }

        [Fact]
        public void T21_SameCommandSequence_SameResult_IndependentOfFrameRate_AndReplayable()
        {
            Rig a = new Rig(7), b = new Rig(7);
            foreach (Rig r in new[] { a, b })
            {
                r.M.SetTarget(Job.Farming, 8);
                r.M.SetTier(Job.Forestry, PriorityTier.Low);
                r.M.SetPaused(Job.Mining, true);
            }
            a.S.StepDays(100);
            b.S.SetSpeed(SimSpeed.X10);
            int frame = 0;
            while (b.Sim.Tick < 400 - 8) b.S.Update(16000 + (frame++ % 7) * 9000);   // 不均匀帧率
            b.S.SetSpeed(SimSpeed.Paused);
            b.S.StepTicks((int)(400 - b.Sim.Tick));
            Assert.Equal(400, b.Sim.Tick);
            Assert.Equal(a.S.StateHash(), b.S.StateHash());
            Simulation replay = ReplayRunner.Replay(delegate { return SettlementFactory.Create(Content, 7UL, a.S.TicksPerDay); }, a.Sim.CommandLog, a.Sim.Tick, null);
            Assert.Equal(a.S.StateHash(), replay.StateHash());
        }

        [Fact]
        public void OldStyleChain_WithoutWorksiteControl_RejectsPauseCommand()
        {
            Rig r = new Rig(1);
            Assert.True(r.Work.WorksiteControl);
            // S5 夹具链路没有接入暂停：命令不被处理（Core 发出 CommandRejected），状态与没发命令时相同
            Simulation sim = S5Fixture.Build(3UL, 4);
            Simulation clean = S5Fixture.Build(3UL, 4);
            sim.Enqueue(new SetWorksitePausedCommand(Job.Mining, true));
            sim.Step(8); clean.Step(8);
            Assert.False(sim.Oracle.Get<WorkforceOracleView>().IsPaused(Job.Mining));
        }
    }
}
