using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using Colony.Core.Agriculture;
using Colony.Core.Health;
using Colony.Core.Kernel;
using Colony.Core.Needs;
using Colony.Core.Population;
using Colony.Core.Storage;
using Colony.Core.Workforce;
using Colony.Core.Workshop;
using Colony.Core.World;
using Colony.IO;
using Xunit;

namespace Colony.Tests
{
    /// <summary>仓储 + 工坊 + 劳动力接进完整十系统链路：顺序、真实消耗、食物→营养赤字→健康、收获入库、种子、岗位与配额、生产完工、账本与原因守恒、TicksPerDay 无关、存档损坏、回放、视图隔离。</summary>
    public class EconomySystemTests
    {
        private const int Nutrition = 3;

        private static Simulation Make(ulong seed, int tpd, Action<AgricultureParams> agri, Action<StorageParams> storage, Action<WorkforceParams> workforce, Action<WorkshopParams> workshop, HealthParams health)
        {
            return S5Fixture.Make(seed, tpd, agri, storage, workforce, workshop, health);
        }

        private static Simulation Make(ulong seed, int tpd, Action<AgricultureParams> agri, Action<WorkshopParams> workshop)
        {
            return Make(seed, tpd, agri, null, null, workshop, null);
        }

        private static void NoTargets(WorkshopParams p)
        {
            for (int r = 0; r < Craft.Count; r++) p.Target[r] = 0;
        }

        private static void NoFrost(AgricultureParams p)
        {
            for (int c = 0; c < AgricultureParams.CropCount; c++) p.FrostKill01C[c] = -1000;
        }

        private static void Starve(AgricultureParams p)
        {
            p.InitialStock[ResourceKind.Food] = 0;
            p.InitialStock[ResourceKind.Seed] = 0;
        }

        private static HealthParams NutritionOnly()
        {
            HealthParams h = HealthFixture.NoRisk();
            h.NutritionRisk10kAtFullDeficit = 10000;
            return h;
        }

        private static void AssertSame(Simulation expected, Simulation actual, string tag)
        {
            string diff = NeedsFixture.Diff(S5Fixture.Flatten(expected), S5Fixture.Flatten(actual));
            Assert.True(diff == null, tag + " 经济状态不同：" + diff);
            Assert.Equal(S5Fixture.StorageOracle(expected).Digest(), S5Fixture.StorageOracle(actual).Digest());
            Assert.Equal(S5Fixture.WorkshopOracle(expected).Digest(), S5Fixture.WorkshopOracle(actual).Digest());
            Assert.Equal(S5Fixture.WorkforceOracle(expected).Digest(), S5Fixture.WorkforceOracle(actual).Digest());
            Assert.Equal(AgriFixture.AgriOracle(expected).Digest(), AgriFixture.AgriOracle(actual).Digest());
            Assert.Equal(HealthFixture.Oracle(expected).Digest(), HealthFixture.Oracle(actual).Digest());
            Assert.Equal(NeedsFixture.Oracle(expected).Digest(), NeedsFixture.Oracle(actual).Digest());
            Assert.Equal(PopulationFixture.Oracle(expected).Digest(), PopulationFixture.Oracle(actual).Digest());
        }

        /// <summary>账本守恒、来源/去向流水等于累计、容器之和等于总库存、容器不超容量。</summary>
        private static void CheckLedger(StorageOracleView s)
        {
            for (int k = 0; k < ResourceKind.ExtendedCount; k++)
            {
                Assert.True(s.Stock(k) >= 0, "库存为负: " + k);
                Assert.Equal(s.Initial(k) + s.Produced(k) - s.Consumed(k), s.Stock(k));
                long ins = 0;
                long outs = 0;
                for (int c = 0; c < FlowCause.Count; c++)
                {
                    if (FlowCause.IsIn(c)) ins += s.Flow(k, c);
                    if (FlowCause.IsOut(c)) outs += s.Flow(k, c);
                }
                Assert.Equal(s.Produced(k), ins);
                Assert.Equal(s.Consumed(k), outs);
                long sum = 0;
                for (int c = 0; c < s.ContainerCount; c++) sum += s.ContainerStock(c, k);
                Assert.Equal(s.Stock(k), sum);
            }
            for (int c = 0; c < s.ContainerCount; c++) Assert.InRange(s.ContainerUsed(c), 0, s.ContainerCapacity(c));
        }

        private static byte[] Payload(Simulation sim)
        {
            using (MemoryStream compressed = new MemoryStream(SaveBytes.Save(sim), false))
            using (GZipStream gzip = new GZipStream(compressed, CompressionMode.Decompress))
            using (MemoryStream plain = new MemoryStream())
            {
                gzip.CopyTo(plain);
                return plain.ToArray();
            }
        }

        private static byte[] Recompress(byte[] payload)
        {
            using (MemoryStream output = new MemoryStream())
            {
                using (GZipStream gzip = new GZipStream(output, CompressionLevel.Optimal, true))
                {
                    gzip.Write(payload, 0, payload.Length);
                }
                return output.ToArray();
            }
        }

        private static int IndexOf(byte[] data, byte[] pattern)
        {
            for (int i = 0; i + pattern.Length <= data.Length; i++)
            {
                bool match = true;
                for (int k = 0; k < pattern.Length && match; k++) match = data[i + k] == pattern[k];
                if (match) return i;
            }
            return -1;
        }

        private static byte[] Eight(ulong value)
        {
            byte[] b = new byte[8];
            for (int i = 0; i < 8; i++) b[i] = (byte)(value >> (8 * i));
            return b;
        }

        private static byte[] Poke4(byte[] payload, int offset, int value)
        {
            byte[] bad = (byte[])payload.Clone();
            bad[offset] = (byte)value;
            bad[offset + 1] = (byte)(value >> 8);
            bad[offset + 2] = (byte)(value >> 16);
            bad[offset + 3] = (byte)(value >> 24);
            return bad;
        }

        // ---------- 顺序与装配 ----------

        [Fact]
        public void Signature_NamesTheTenSystemsInTheSpecifiedDailyOrder()
        {
            Assert.Equal("climate|water|land|population|needs|health|agriculture|storage|workshop|workforce", S5Fixture.Build(1UL, 4).SystemSignature());
        }

        [Fact]
        public void Attach_RejectsStorageWorkshopAndWorkforceInTheWrongOrder()
        {
            ParamFiles files = FixtureData.Params();
            for (int variant = 0; variant < 4; variant++)
            {
                TerrainData terrain = TerrainGen.Generate(1UL, files.ToWorldParams());
                ClimateSystem climate = new ClimateSystem(files.ToClimateParams());
                WaterSystem water = new WaterSystem(files.ToWaterParams(), terrain, climate);
                LandSystem land = new LandSystem(files.ToLandParams(), terrain, climate, water);
                PopulationSystem pop = new PopulationSystem(PopulationFixture.Params());
                NeedsSystem needs = new NeedsSystem(NeedsFixture.Params(), climate, pop);
                HealthSystem health = new HealthSystem(HealthFixture.Params(), climate, water, pop, needs);
                AgricultureSystem agriculture = new AgricultureSystem(AgriFixture.Agri(), terrain, climate, water, land, pop, needs, health);
                StorageSystem storage = new StorageSystem(S5Fixture.Storage(), agriculture);
                WorkshopSystem workshop = new WorkshopSystem(S5Fixture.Workshop(), S5Fixture.Workforce(), pop, needs, health, storage);
                WorkforceSystem workforce = new WorkforceSystem(S5Fixture.Workforce(), pop, needs, health, agriculture, storage, workshop);
                List<ISystem> list = new List<ISystem>();
                list.Add(climate); list.Add(water); list.Add(land); list.Add(pop); list.Add(needs); list.Add(health);
                if (variant == 0) { list.Add(storage); list.Add(agriculture); list.Add(workshop); list.Add(workforce); }
                if (variant == 1) { list.Add(agriculture); list.Add(workshop); list.Add(storage); list.Add(workforce); }
                if (variant == 2) { list.Add(agriculture); list.Add(storage); list.Add(workforce); list.Add(workshop); }
                if (variant == 3) { list.Add(agriculture); list.Add(storage); list.Add(workforce); }
                Assert.Throws<InvalidOperationException>(() => new Simulation(new SimConfig(), 1UL, list, new CommandRegistry()));
            }
        }

        [Fact]
        public void BeforeTheFirstDay_NothingIsProcessed_AndTheFirstTickProcessesDayOneInEverySystem()
        {
            Simulation sim = S5Fixture.Build(13UL, 4);
            Assert.Equal(0, S5Fixture.StorageOracle(sim).ProcessedDays);
            Assert.Equal(-1, S5Fixture.WorkshopOracle(sim).LastFuelPermille);
            Assert.Equal(0, S5Fixture.WorkforceOracle(sim).ProcessedDays);
            sim.Step();
            Assert.Equal(1, AgriFixture.AgriOracle(sim).ProcessedDays);
            Assert.Equal(1, S5Fixture.StorageOracle(sim).ProcessedDays);
            Assert.Equal(1, S5Fixture.WorkshopOracle(sim).ProcessedDays);
            Assert.Equal(1, S5Fixture.WorkforceOracle(sim).ProcessedDays);
            sim.Step(3);
            Assert.Equal(1, S5Fixture.WorkforceOracle(sim).ProcessedDays);
            sim.Step();
            Assert.Equal(2, S5Fixture.StorageOracle(sim).ProcessedDays);
            Assert.Equal(2, S5Fixture.WorkforceOracle(sim).ProcessedDays);
        }

        [Fact]
        public void ThereIsOnlyOneResourcePool_AgricultureAndStorageReadTheSameNumbers()
        {
            Simulation sim = S5Fixture.Build(13UL, 1);
            sim.Step(30);
            AgricultureOracleView a = AgriFixture.AgriOracle(sim);
            StorageOracleView s = S5Fixture.StorageOracle(sim);
            for (int k = 0; k < ResourceKind.Count; k++)
            {
                Assert.Equal(s.Stock(k), a.Stock(k));
                Assert.Equal(s.Produced(k), a.Produced(k));
                Assert.Equal(s.Consumed(k), a.Consumed(k));
            }
        }

        [Fact]
        public void InitialStock_IsPlacedIntoContainersAndTheExtraKindsStartWhereTheStorageParamsSay()
        {
            Simulation sim = Make(13UL, 1, null, p => p.ExtraStock[0] = 1234, null, null, null);
            StorageOracleView s = S5Fixture.StorageOracle(sim);
            AgricultureParams agri = AgriFixture.Agri();
            for (int k = 0; k < ResourceKind.Count; k++) Assert.Equal(agri.InitialStock[k], s.Initial(k));
            Assert.Equal(1234, s.Initial(ResourceKind.Stone));
            Assert.Equal(1234, s.Stock(ResourceKind.Stone));
            CheckLedger(s);
        }

        [Fact]
        public void InitialStockThatDoesNotFitTheContainers_IsRejectedAtAttach()
        {
            Assert.ThrowsAny<ArgumentException>(() => Make(13UL, 1, p => p.InitialStock[ResourceKind.Fuel] = 3000001, null));
        }

        // ---------- 食物、赤字与健康 ----------

        [Fact]
        public void FoodConsumption_IsRealStockTakenFromStorage_FollowingTheNeedsDemandDayByDay()
        {
            Simulation sim = Make(13UL, 1, null, NoTargets);
            AgricultureOracleView a = AgriFixture.AgriOracle(sim);
            StorageOracleView s = S5Fixture.StorageOracle(sim);
            long eaten = 0;
            for (int day = 0; day < 15; day++)
            {
                sim.Step();
                long demand = a.FoodDemand;
                eaten += demand;
                Assert.Equal(1000, a.LastFoodPermille);
                Assert.Equal(demand, s.LastDayFlow(ResourceKind.Food, FlowCause.OutEat));
                Assert.Equal(0, s.LastDayFlow(ResourceKind.Food, FlowCause.Shortage));
            }
            Assert.True(eaten > 0);
            Assert.Equal(eaten, s.Flow(ResourceKind.Food, FlowCause.OutEat));
            Assert.Equal(s.Initial(ResourceKind.Food) - eaten, s.Stock(ResourceKind.Food));
            Assert.Equal(0, a.DeficitDays);
            CheckLedger(s);
        }

        [Fact]
        public void FoodShortage_IsRecordedWithItsCause_AndTheDeficitReachesTheHealthSystem()
        {
            Simulation starving = Make(13UL, 1, Starve, null, null, NoTargets, NutritionOnly());
            Simulation fed = Make(13UL, 1, null, null, null, NoTargets, NutritionOnly());
            starving.Step(30);
            fed.Step(30);
            StorageOracleView s = S5Fixture.StorageOracle(starving);
            AgricultureOracleView a = AgriFixture.AgriOracle(starving);
            Assert.Equal(0, s.Stock(ResourceKind.Food));
            Assert.Equal(0, a.LastFoodPermille);
            Assert.True(a.DeficitDays >= 25);
            Assert.Equal(a.FoodDemand, s.LastDayFlow(ResourceKind.Food, FlowCause.Shortage));
            Assert.Equal(0, s.LastDayFlow(ResourceKind.Food, FlowCause.OutEat));
            Assert.True(HealthFixture.Oracle(starving).CountWith(Nutrition) > 0, "断粮应让人出现营养不良");
            Assert.Equal(0, HealthFixture.Oracle(fed).CountWith(Nutrition));
            Assert.Equal(0, S5Fixture.StorageOracle(fed).Flow(ResourceKind.Food, FlowCause.Shortage));
            Assert.True(AgriFixture.AgriPlayer(starving).Hungry);
            Assert.Equal(StoragePlayerView.BandEmpty, S5Fixture.StoragePlayer(starving).StockBand(ResourceKind.Food));
            CheckLedger(s);
        }

        [Fact]
        public void PartialSupply_EatsEverythingThatIsLeft_AndRecordsOnlyTheMissingPart()
        {
            Simulation probe = Make(13UL, 1, null, NoTargets);
            probe.Step();
            long firstDemand = AgriFixture.AgriOracle(probe).FoodDemand;
            Assert.True(firstDemand > 4);
            long stock = firstDemand * 2 + firstDemand / 2;
            Simulation sim = Make(13UL, 1, p => { p.InitialStock[ResourceKind.Food] = stock; p.InitialStock[ResourceKind.Seed] = 0; }, NoTargets);
            StorageOracleView s = S5Fixture.StorageOracle(sim);
            AgricultureOracleView a = AgriFixture.AgriOracle(sim);
            long demandSum = 0;
            for (int day = 0; day < 6; day++)
            {
                sim.Step();
                demandSum += a.FoodDemand;
            }
            Assert.True(demandSum > stock);
            Assert.Equal(0, s.Stock(ResourceKind.Food));
            Assert.Equal(stock, s.Flow(ResourceKind.Food, FlowCause.OutEat));
            Assert.Equal(demandSum - stock, s.Flow(ResourceKind.Food, FlowCause.Shortage));
            CheckLedger(s);
        }

        [Fact]
        public void PreservedFood_IsEatenOnlyAfterFreshFoodRunsOut()
        {
            Simulation probe = Make(13UL, 1, null, NoTargets);
            probe.Step();
            long fresh = AgriFixture.AgriOracle(probe).FoodDemand / 2;
            Assert.True(fresh > 0);
            Simulation sim = Make(13UL, 1, p => { p.InitialStock[ResourceKind.Food] = fresh; p.InitialStock[ResourceKind.Seed] = 0; },
                s => s.ExtraStock[ResourceKind.Preserved - ResourceKind.Count] = 1000000, null, NoTargets, null);
            StorageOracleView st = S5Fixture.StorageOracle(sim);
            sim.Step();
            long demand = AgriFixture.AgriOracle(sim).FoodDemand;
            Assert.Equal(0, st.Stock(ResourceKind.Food));
            Assert.Equal(fresh, st.LastDayFlow(ResourceKind.Food, FlowCause.OutEat));
            Assert.Equal(demand - fresh, st.LastDayFlow(ResourceKind.Preserved, FlowCause.OutEat));
            Assert.Equal(0, st.LastDayFlow(ResourceKind.Food, FlowCause.Shortage));
            Assert.Equal(1000, AgriFixture.AgriOracle(sim).LastFoodPermille);
            sim.Step();
            Assert.Equal(0, st.LastDayFlow(ResourceKind.Food, FlowCause.OutEat));
            Assert.True(st.LastDayFlow(ResourceKind.Preserved, FlowCause.OutEat) > 0);
            CheckLedger(st);
        }

        [Fact]
        public void FedHouseholds_DoNotSuffer_WhileTheStoreLasts()
        {
            Simulation sim = Make(13UL, 1, null, null, null, NoTargets, NutritionOnly());
            sim.Step(60);
            Assert.Equal(0, HealthFixture.Oracle(sim).CountWith(Nutrition));
            Assert.Equal(0, AgriFixture.AgriOracle(sim).DeficitDays);
        }

        [Fact]
        public void Spoilage_WhenTheDesignerEnablesIt_IsRecordedAsItsOwnCause()
        {
            Simulation sim = Make(13UL, 1, null, s => s.SpoilBase10k[ResourceKind.Food] = 50, null, NoTargets, null);
            StorageOracleView st = S5Fixture.StorageOracle(sim);
            sim.Step(30);
            Assert.True(st.Flow(ResourceKind.Food, FlowCause.OutSpoil) > 0);
            Assert.Equal(st.Flow(ResourceKind.Food, FlowCause.OutSpoil) + st.Flow(ResourceKind.Food, FlowCause.OutEat), st.Consumed(ResourceKind.Food));
            CheckLedger(st);
            Simulation none = Make(13UL, 1, null, NoTargets);
            none.Step(30);
            Assert.Equal(0, S5Fixture.StorageOracle(none).Flow(ResourceKind.Food, FlowCause.OutSpoil));
        }

        // ---------- 农业接入 ----------

        [Fact]
        public void Harvests_PutFoodAndSeedIntoTheInventory_WithTheHarvestCause()
        {
            Simulation sim = Make(13UL, 1, NoFrost, NoTargets);
            AgricultureOracleView a = AgriFixture.AgriOracle(sim);
            StorageOracleView s = S5Fixture.StorageOracle(sim);
            sim.Step(1080);
            Assert.True(a.Harvests > 0, "三年里应至少收获一次");
            Assert.True(s.Flow(ResourceKind.Food, FlowCause.InHarvest) > 0);
            Assert.True(s.Flow(ResourceKind.Seed, FlowCause.InHarvest) > 0);
            Assert.Equal(s.Produced(ResourceKind.Food), s.Flow(ResourceKind.Food, FlowCause.InHarvest) + s.Flow(ResourceKind.Food, FlowCause.InProcess) + s.Flow(ResourceKind.Food, FlowCause.InGather) + s.Flow(ResourceKind.Food, FlowCause.InOther));
            CheckLedger(s);
        }

        [Fact]
        public void Sowing_ConsumesRealSeed_AndTheNextHarvestReturnsSeed()
        {
            Simulation sim = Make(13UL, 1, NoFrost, NoTargets);
            StorageOracleView s = S5Fixture.StorageOracle(sim);
            sim.Step(59);
            Assert.Equal(0, s.Flow(ResourceKind.Seed, FlowCause.OutSow));
            sim.Step(60);
            Assert.True(s.Flow(ResourceKind.Seed, FlowCause.OutSow) > 0, "播种窗口里应已消耗种子");
            Assert.Equal(s.Consumed(ResourceKind.Seed), s.Flow(ResourceKind.Seed, FlowCause.OutSow));
            sim.Step(400);
            Assert.True(s.Flow(ResourceKind.Seed, FlowCause.InHarvest) > 0);
            CheckLedger(s);
        }

        [Fact]
        public void WithoutSeed_NothingIsSown()
        {
            Simulation sim = Make(13UL, 1, p => p.InitialStock[ResourceKind.Seed] = 0, NoTargets);
            sim.Step(200);
            Assert.Equal(0, AgriFixture.AgriPlayer(sim).GrowingFields);
            Assert.Equal(0, S5Fixture.StorageOracle(sim).Flow(ResourceKind.Seed, FlowCause.OutSow));
        }

        [Fact]
        public void Farmers_AreTheOnlySourceOfFarmLabor()
        {
            Simulation noFarmers = Make(13UL, 1, null, null, w => w.DefaultQuota[Job.Farming - 1] = 0, NoTargets, null);
            noFarmers.Step(200);
            Assert.Equal(0, S5Fixture.StorageOracle(noFarmers).Flow(ResourceKind.Seed, FlowCause.OutSow));
            Assert.Equal(0, S5Fixture.WorkforceOracle(noFarmers).Filled(Job.Farming));
            Simulation farmers = Make(13UL, 1, null, null, null, NoTargets, null);
            farmers.Step(200);
            Assert.True(S5Fixture.WorkforceOracle(farmers).Filled(Job.Farming) > 0);
            Assert.True(S5Fixture.StorageOracle(farmers).Flow(ResourceKind.Seed, FlowCause.OutSow) > 0);
        }

        // ---------- 劳动力 ----------

        [Fact]
        public void Assignments_RespectQuotasFitnessAndAgeBand()
        {
            Simulation sim = S5Fixture.Build(13UL, 1);
            sim.Step(10);
            WorkforceOracleView w = S5Fixture.WorkforceOracle(sim);
            PopulationOracleView pop = PopulationFixture.Oracle(sim);
            NeedsOracleView needs = NeedsFixture.Oracle(sim);
            int assigned = 0;
            for (int j = 1; j <= Job.Count; j++)
            {
                Assert.True(w.Filled(j) <= w.Quota(j));
                assigned += w.Filled(j);
            }
            Assert.True(assigned > 0);
            int counted = 0;
            for (int id = 1; id <= pop.PersonCount; id++)
            {
                int job = pop.JobOf(id);
                if (job == Job.None) continue;
                counted++;
                Assert.InRange(job, 1, Job.Count);
                Assert.True(pop.IsAlive(id));
                Assert.Equal(AgeBand.Worker, needs.BandOf(id));
                Assert.False(w.IsReserved(id));
            }
            Assert.Equal(assigned, counted);
            Assert.True(w.LastMoves <= S5Fixture.Workforce().MaxMovesPerDay);
        }

        [Fact]
        public void QuotaAndPriorityCommands_ChangeTheAssignmentsAndAreLogged()
        {
            Simulation sim = Make(13UL, 1, null, NoTargets);
            for (int j = 1; j <= Job.Count; j++) sim.Enqueue(new SetQuotaCommand(j, 0));
            sim.Enqueue(new SetQuotaCommand(Job.Mining, 3));
            sim.Enqueue(new SetPriorityCommand(Job.Mining, 1));
            sim.Step(4);
            WorkforceOracleView w = S5Fixture.WorkforceOracle(sim);
            WorkforcePlayerView player = S5Fixture.WorkforcePlayer(sim);
            Assert.Equal(3, w.Quota(Job.Mining));
            Assert.Equal(1, w.Priority(Job.Mining));
            Assert.Equal(3, w.Filled(Job.Mining));
            for (int j = 1; j <= Job.Count; j++) { if (j != Job.Mining) Assert.Equal(0, w.Filled(j)); }
            Assert.Equal(WorkforcePlayerView.FillMet, player.FillBand(Job.Mining));
            Assert.Equal(WorkforcePlayerView.FillNoQuota, player.FillBand(Job.Farming));
            Assert.Equal(Job.Count + 2, sim.CommandLog.Count);
            sim.Enqueue(new SetQuotaCommand(Job.Mining, 1));
            sim.Step(2);
            Assert.Equal(1, w.Filled(Job.Mining));
            Assert.True(w.IdleWorkers > 0);
        }

        [Fact]
        public void InvalidWorkforceCommands_AreRejectedAndCounted_TheRunContinues()
        {
            Simulation sim = S5Fixture.Build(13UL, 4);
            sim.Enqueue(new SetQuotaCommand(0, 1));
            sim.Enqueue(new SetQuotaCommand(Job.Farming, -5));
            sim.Enqueue(new SetQuotaCommand(Job.Farming, WorkforceParams.MaxQuota + 1));
            sim.Enqueue(new SetPriorityCommand(Job.Farming, 0));
            sim.Enqueue(new SetPriorityCommand(99, 5));
            sim.Step();
            WorkforceOracleView w = S5Fixture.WorkforceOracle(sim);
            Assert.Equal(5, w.Rejected);
            Assert.Equal(S5Fixture.Workforce().DefaultQuota[Job.Farming - 1], w.Quota(Job.Farming));
            Assert.Equal(5, sim.CommandLog.Count);
            sim.Step(40);
            Assert.True(S5Fixture.WorkforceOracle(sim).ProcessedDays >= 10);
        }

        [Fact]
        public void HigherPriorityJobsAreStaffedFirst_WhenWorkersAreScarce()
        {
            Simulation sim = Make(13UL, 1, null, NoTargets);
            for (int j = 1; j <= Job.Count; j++) sim.Enqueue(new SetQuotaCommand(j, 0));
            sim.Enqueue(new SetQuotaCommand(Job.Textile, WorkforceParams.MaxQuota));
            sim.Enqueue(new SetQuotaCommand(Job.Cooking, WorkforceParams.MaxQuota));
            sim.Enqueue(new SetPriorityCommand(Job.Textile, 1));
            sim.Enqueue(new SetPriorityCommand(Job.Cooking, 2));
            sim.Step(30);
            WorkforceOracleView w = S5Fixture.WorkforceOracle(sim);
            Assert.True(w.Filled(Job.Textile) > 0);
            Assert.True(w.Filled(Job.Textile) >= w.Filled(Job.Cooking));
            Assert.Equal(0, w.IdleWorkers);
        }

        [Fact]
        public void WorkforceAdjustments_ArriveAtMostMaxMovesPerDay()
        {
            Simulation sim = Make(13UL, 1, null, null, w => w.MaxMovesPerDay = 2, NoTargets, null);
            WorkforceOracleView w2 = S5Fixture.WorkforceOracle(sim);
            for (int day = 0; day < 10; day++)
            {
                sim.Step();
                Assert.True(w2.LastMoves <= 2);
            }
            Assert.True(w2.TotalMoves <= 20);
        }

        // ---------- 工坊 ----------

        [Fact]
        public void WorkshopOrder_CompletesWithRealWorkersInputsAndOutputs()
        {
            Simulation sim = Make(13UL, 1, null, NoTargets);
            sim.Enqueue(new WorkshopOrderCommand(Craft.GatherTimber, 3));
            sim.Step(12);
            WorkshopOracleView ws = S5Fixture.WorkshopOracle(sim);
            StorageOracleView s = S5Fixture.StorageOracle(sim);
            WorkshopParams p = S5Fixture.Workshop();
            Assert.Equal(3, ws.BatchesDone(Craft.GatherTimber));
            Assert.Equal(0, ws.QueueLength);
            Assert.Equal(3L * p.OutQty[Craft.GatherTimber], s.Flow(ResourceKind.Timber, FlowCause.InGather));
            Assert.Equal(AgriFixture.Agri().InitialStock[ResourceKind.Timber] + 3L * p.OutQty[Craft.GatherTimber], s.Stock(ResourceKind.Timber));
            CheckLedger(s);
        }

        [Fact]
        public void ProcessingChain_ConsumesGatheredMaterialsIntoLumberAndTools()
        {
            Simulation sim = Make(13UL, 1, null, NoTargets);
            sim.Enqueue(new WorkshopOrderCommand(Craft.SawLumber, 4));
            sim.Enqueue(new WorkshopOrderCommand(Craft.QuarryStone, 2));
            sim.Step(20);
            StorageOracleView s = S5Fixture.StorageOracle(sim);
            WorkshopOracleView ws = S5Fixture.WorkshopOracle(sim);
            WorkshopParams p = S5Fixture.Workshop();
            Assert.Equal(4, ws.BatchesDone(Craft.SawLumber));
            Assert.Equal(4L * p.OutQty[Craft.SawLumber], s.Flow(ResourceKind.Lumber, FlowCause.InProcess));
            Assert.Equal(4L * p.In1Qty[Craft.SawLumber], s.Flow(ResourceKind.Timber, FlowCause.OutInput));
            Assert.Equal(2, ws.BatchesDone(Craft.QuarryStone));
            Assert.Equal(2L * p.OutQty[Craft.QuarryStone], s.Flow(ResourceKind.Stone, FlowCause.InGather));
            CheckLedger(s);
        }

        [Fact]
        public void MissingInputs_BlockTheOrderAndShowUpAsAShortage()
        {
            Simulation sim = Make(13UL, 1, p => p.InitialStock[ResourceKind.Timber] = 0, NoTargets);
            sim.Enqueue(new WorkshopOrderCommand(Craft.SawLumber, 2));
            sim.Step(10);
            WorkshopOracleView ws = S5Fixture.WorkshopOracle(sim);
            StorageOracleView s = S5Fixture.StorageOracle(sim);
            Assert.Equal(1, ws.QueueLength);
            Assert.Equal(WorkshopModel.StatusWaitingInputs, ws.OrderStatus(0));
            Assert.Equal(0, s.Stock(ResourceKind.Lumber));
            Assert.True(s.Flow(ResourceKind.Timber, FlowCause.Shortage) > 0);
            Assert.True(ws.OrderBlockedDays(0) > 0);
        }

        [Fact]
        public void MissingWorkers_BlockTheOrder_UntilTheQuotaProvidesThem()
        {
            Simulation sim = Make(13UL, 1, null, NoTargets);
            sim.Enqueue(new SetQuotaCommand(Job.Forestry, 0));
            sim.Enqueue(new WorkshopOrderCommand(Craft.GatherTimber, 1));
            sim.Step(8);
            WorkshopOracleView ws = S5Fixture.WorkshopOracle(sim);
            Assert.Equal(1, ws.QueueLength);
            Assert.Equal(WorkshopModel.StatusWaitingWorkers, ws.OrderStatus(0));
            Assert.Equal(0, ws.BatchesDone(Craft.GatherTimber));
            sim.Enqueue(new SetQuotaCommand(Job.Forestry, 3));
            sim.Step(8);
            Assert.Equal(1, ws.BatchesDone(Craft.GatherTimber));
            Assert.Equal(0, ws.QueueLength);
        }

        [Fact]
        public void InvalidWorkshopOrders_AreRejectedAndCounted()
        {
            Simulation sim = Make(13UL, 4, null, NoTargets);
            sim.Enqueue(new WorkshopOrderCommand(99, 1));
            sim.Enqueue(new WorkshopOrderCommand(Craft.GatherFiber, 0));
            sim.Step();
            WorkshopOracleView ws = S5Fixture.WorkshopOracle(sim);
            Assert.Equal(2, ws.Rejected);
            Assert.Equal(0, ws.QueueLength);
            Assert.Equal(2, sim.CommandLog.Count);
        }

        [Fact]
        public void TargetsAutoQueueOrders_AndFuelBurnsForHeat()
        {
            Simulation sim = S5Fixture.Build(13UL, 1);
            sim.Step(120);
            WorkshopOracleView ws = S5Fixture.WorkshopOracle(sim);
            int done = 0;
            for (int r = 0; r < Craft.Count; r++) done += ws.BatchesDone(r);
            Assert.True(done > 0, "默认目标应让工坊自动排单并完成至少一批");
            Assert.InRange(ws.LastFuelPermille, 0, 1000);
            CheckLedger(S5Fixture.StorageOracle(sim));
        }

        [Fact]
        public void HeatingBurnsFuelWithItsOwnCause_AndFeedsTheHealthSupply()
        {
            Simulation sim = Make(13UL, 1, null, NoTargets);
            sim.Step(360);
            StorageOracleView s = S5Fixture.StorageOracle(sim);
            Assert.True(s.Flow(ResourceKind.Fuel, FlowCause.OutHeat) > 0, "一年里应有取暖烧掉燃料");
            Simulation cold = Make(13UL, 1, p => p.InitialStock[ResourceKind.Fuel] = 0, NoTargets);
            cold.Step(360);
            Assert.True(S5Fixture.StorageOracle(cold).Flow(ResourceKind.Fuel, FlowCause.Shortage) > 0, "没有燃料时取暖需求应记为短缺");
            Assert.Equal(0, S5Fixture.StorageOracle(cold).Flow(ResourceKind.Fuel, FlowCause.OutHeat));
        }

        // ---------- 确定性 ----------

        [Fact]
        public void Results_AreIndependentOfTicksPerDay()
        {
            int[] rates = new int[] { 1, 2, 4 };
            List<Simulation> sims = new List<Simulation>();
            for (int i = 0; i < rates.Length; i++)
            {
                Simulation sim = S5Fixture.Build(13UL, rates[i]);
                sim.Enqueue(new WorkshopOrderCommand(Craft.SawLumber, 3));
                sim.Enqueue(new SetQuotaCommand(Job.Mining, 3));
                sim.Step(200 * rates[i]);
                sims.Add(sim);
            }
            for (int i = 1; i < sims.Count; i++) AssertSame(sims[0], sims[i], "每日 tick 数 " + rates[i]);
        }

        [Fact]
        public void SameSeedSameState_DifferentSeedDifferentState()
        {
            Simulation a = S5Fixture.Build(13UL, 4);
            Simulation b = S5Fixture.Build(13UL, 4);
            Simulation c = S5Fixture.Build(14UL, 4);
            a.Step(1000);
            b.Step(1000);
            c.Step(1000);
            AssertSame(a, b, "同种子");
            Assert.Equal(a.StateHash(), b.StateHash());
            Assert.NotEqual(a.StateHash(), c.StateHash());
            Assert.NotEqual(S5Fixture.StorageOracle(a).Digest(), S5Fixture.StorageOracle(c).Digest());
        }

        [Fact]
        public void ThreeYearsOnTheFullChain_StayBoundedAndConsistent()
        {
            Simulation sim = S5Fixture.Build(20261031UL, 4);
            StorageOracleView s = S5Fixture.StorageOracle(sim);
            WorkforceOracleView w = S5Fixture.WorkforceOracle(sim);
            PopulationOracleView pop = PopulationFixture.Oracle(sim);
            for (int day = 0; day < 1080; day++)
            {
                sim.Step(4);
                if (day % 60 == 59)
                {
                    CheckLedger(s);
                    for (int j = 1; j <= Job.Count; j++) Assert.True(w.Filled(j) <= w.Quota(j));
                    for (int id = 1; id <= pop.PersonCount; id++) Assert.InRange(pop.JobOf(id), 0, Job.Count);
                }
            }
            Assert.Equal(1080, s.ProcessedDays);
            Assert.Equal(1080, w.ProcessedDays);
        }

        // ---------- 存档与回放 ----------

        [Fact]
        public void SaveLoadContinue_MatchesAnUninterruptedRun()
        {
            Simulation original = S5Fixture.Build(13UL, 4);
            original.Enqueue(new WorkshopOrderCommand(Craft.SewClothing, 2));
            original.Step(400);
            byte[] bytes = SaveBytes.Save(original);
            Simulation restored = S5Fixture.Build(13UL, 4);
            SaveBytes.Load(restored, bytes);
            Assert.Equal(original.StateHash(), restored.StateHash());
            Assert.Equal(bytes, SaveBytes.Save(restored));
            AssertSame(original, restored, "读档后");
            original.Step(800);
            restored.Step(800);
            AssertSame(original, restored, "续跑后");
            Assert.Equal(original.StateHash(), restored.StateHash());
        }

        [Fact]
        public void RepeatedSaveLoadCycles_NeverDriftFromTheUninterruptedRun()
        {
            Simulation uninterrupted = S5Fixture.Build(13UL, 4);
            Simulation current = S5Fixture.Build(13UL, 4);
            for (int i = 0; i < 8; i++)
            {
                uninterrupted.Step(200);
                current.Step(200);
                byte[] saved = SaveBytes.Save(current);
                Simulation next = S5Fixture.Build(13UL, 4);
                SaveBytes.Load(next, saved);
                current = next;
            }
            AssertSame(uninterrupted, current, "多次存读");
            Assert.Equal(SaveBytes.Save(uninterrupted), SaveBytes.Save(current));
        }

        [Fact]
        public void Loading_RestoresTheHealthSuppliesTheSystemsHadSet()
        {
            Simulation original = Make(13UL, 1, Starve, null, null, NoTargets, NutritionOnly());
            original.Step(10);
            byte[] bytes = SaveBytes.Save(original);
            Simulation restored = Make(13UL, 1, Starve, null, null, NoTargets, NutritionOnly());
            SaveBytes.Load(restored, bytes);
            original.Step(15);
            restored.Step(15);
            Assert.Equal(HealthFixture.Oracle(original).Digest(), HealthFixture.Oracle(restored).Digest());
            Assert.Equal(original.StateHash(), restored.StateHash());
        }

        [Fact]
        public void Replay_ReproducesTheRunAtEveryTick_IncludingEconomyCommands()
        {
            long total = 1200;
            List<ulong> expected = new List<ulong>();
            Simulation original = S5Fixture.Build(13UL, 4);
            for (long i = 0; i < total; i++)
            {
                if (i == 40) original.Enqueue(new WorkshopOrderCommand(Craft.GatherTimber, 6));
                if (i == 41) original.Enqueue(new WorkshopOrderCommand(77, 1));
                if (i == 200) original.Enqueue(new SetQuotaCommand(Job.Mining, 5));
                if (i == 201) original.Enqueue(new SetPriorityCommand(Job.Mining, 1));
                if (i == 600) original.Enqueue(new WorkshopOrderCommand(Craft.SewClothing, 2));
                original.Step();
                expected.Add(original.StateHash());
            }
            Assert.Equal(5, original.CommandLog.Count);
            int index = 0;
            Simulation replayed = ReplayRunner.Replay(
                delegate { return S5Fixture.Build(13UL, 4); },
                original.CommandLog,
                total,
                delegate (Simulation s)
                {
                    Assert.True(expected[index] == s.StateHash(), "回放第 " + (index + 1) + " 个 tick 状态哈希不同");
                    index++;
                });
            Assert.Equal(original.StateHash(), replayed.StateHash());
            AssertSame(original, replayed, "回放");
        }

        [Fact]
        public void Load_RejectsDifferentParameters_AndDifferentSystemComposition()
        {
            Simulation original = S5Fixture.Build(13UL, 4);
            original.Step(100);
            byte[] bytes = SaveBytes.Save(original);

            Simulation otherStorage = Make(13UL, 4, null, s => s.Capacity[0] = s.Capacity[0] + 1, null, null, null);
            Assert.Throws<InvalidDataException>(() => SaveBytes.Load(otherStorage, bytes));
            Simulation otherWorkforce = Make(13UL, 4, null, null, w => w.MinHealth = w.MinHealth + 1, null, null);
            Assert.Throws<InvalidDataException>(() => SaveBytes.Load(otherWorkforce, bytes));
            Simulation otherWorkshop = Make(13UL, 4, null, null, null, p => p.Days[0] = p.Days[0] + 1, null);
            Assert.Throws<InvalidDataException>(() => SaveBytes.Load(otherWorkshop, bytes));
            Simulation otherAgri = Make(13UL, 4, p => p.SeedPerField[0] = p.SeedPerField[0] + 1, null);
            Assert.Throws<InvalidDataException>(() => SaveBytes.Load(otherAgri, bytes));

            Simulation s4Chain = AgriFixture.Build(13UL, 4);
            Assert.Throws<InvalidDataException>(() => SaveBytes.Load(s4Chain, bytes));
            Simulation differentSeed = S5Fixture.Build(14UL, 4);
            Assert.Throws<InvalidDataException>(() => SaveBytes.Load(differentSeed, bytes));
        }

        [Fact]
        public void CorruptedStorageSection_IsRejected_AndTheStorageIsLeftUntouched()
        {
            Simulation original = S5Fixture.Build(13UL, 4);
            original.Step(1200);
            byte[] payload = Payload(original);
            int at = IndexOf(payload, Eight(S5Fixture.Storage().Fingerprint()));
            Assert.True(at > 0, "测试前提：应能在存档里找到仓储系统的参数指纹");
            int ledger = at + 12;
            int containers = ledger + ResourceKind.ExtendedCount * 24;
            int[][] cases = new int[][]
            {
                new int[] { at + 8, -1 },          // 处理天数
                new int[] { ledger, 1 },           // 食物库存与账本不守恒
                new int[] { containers, 1 },       // 第一个容器里的食物与总库存不一致
                new int[] { containers + 8, -1 }   // 腐败余数超出范围
            };
            for (int i = 0; i < cases.Length; i++)
            {
                byte[] bad = Poke4(payload, cases[i][0], cases[i][1]);
                Simulation target = S5Fixture.Build(13UL, 4);
                ulong before = S5Fixture.StorageOracle(target).Digest();
                byte[] file = Recompress(bad);
                Assert.Throws<InvalidDataException>(() => SaveBytes.Load(target, file));
                Assert.True(before == S5Fixture.StorageOracle(target).Digest(), "第 " + i + " 个损坏用例拒绝后仓储被改动");
            }
        }

        [Fact]
        public void CorruptedWorkforceSection_IsRejected_AndTheWorkforceIsLeftUntouched()
        {
            Simulation original = S5Fixture.Build(13UL, 4);
            original.Step(400);
            byte[] payload = Payload(original);
            int at = IndexOf(payload, Eight(S5Fixture.Workforce().Fingerprint()));
            Assert.True(at > 0, "测试前提：应能在存档里找到劳动力系统的参数指纹");
            int counters = at + 8 + Job.Count * 8;
            int[][] cases = new int[][]
            {
                new int[] { at + 8, 999 },        // 配额
                new int[] { at + 12, 0 },         // 优先级
                new int[] { counters, -1 },       // 处理天数
                new int[] { counters + 4, -1 },   // 累计分配
                new int[] { counters + 12, 9999 } // 当天新分配人数超过上限
            };
            for (int i = 0; i < cases.Length; i++)
            {
                byte[] bad = Poke4(payload, cases[i][0], cases[i][1]);
                Simulation target = S5Fixture.Build(13UL, 4);
                ulong before = S5Fixture.WorkforceOracle(target).Digest();
                byte[] file = Recompress(bad);
                Assert.Throws<InvalidDataException>(() => SaveBytes.Load(target, file));
                Assert.True(before == S5Fixture.WorkforceOracle(target).Digest(), "第 " + i + " 个损坏用例拒绝后劳动力被改动");
            }
        }

        [Fact]
        public void CorruptedWorkshopSection_IsRejected_AndTheWorkshopIsLeftUntouched()
        {
            Simulation original = S5Fixture.Build(13UL, 4);
            original.Step(400);
            byte[] payload = Payload(original);
            int at = IndexOf(payload, Eight(S5Fixture.Workshop().Fingerprint()));
            Assert.True(at > 0, "测试前提：应能在存档里找到工坊系统的参数指纹");
            int[][] cases = new int[][]
            {
                new int[] { at + 8, 99999999 },
                new int[] { at + 8, -3 },
                new int[] { at + 12, -1 },
                new int[] { at + 16, -1 },
                new int[] { at + 20, -1 },
                new int[] { at + 24, 5000 }
            };
            for (int i = 0; i < cases.Length; i++)
            {
                byte[] bad = Poke4(payload, cases[i][0], cases[i][1]);
                Simulation target = S5Fixture.Build(13UL, 4);
                ulong before = S5Fixture.WorkshopOracle(target).Digest();
                byte[] file = Recompress(bad);
                Assert.Throws<InvalidDataException>(() => SaveBytes.Load(target, file));
                Assert.True(before == S5Fixture.WorkshopOracle(target).Digest(), "第 " + i + " 个损坏用例拒绝后工坊被改动");
            }
        }

        // ---------- 视图 ----------

        private static HashSet<string> PublicNames(Type type)
        {
            HashSet<string> names = new HashSet<string>();
            MemberInfo[] members = type.GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly);
            for (int i = 0; i < members.Length; i++)
            {
                MethodBase method = members[i] as MethodBase;
                if (method != null && method.IsSpecialName) continue;
                names.Add(members[i].Name);
            }
            return names;
        }

        [Fact]
        public void PlayerViews_AreDeliberatelyCoarse_AndOracleViewsAreExact()
        {
            Simulation sim = S5Fixture.Build(13UL, 4);
            sim.Step(1200);
            Assert.True(PublicNames(typeof(StoragePlayerView)).SetEquals(new string[] { "ContainerCount", "FillBand", "StockBand", "BandEmpty", "BandLow", "BandOk", "BandHigh", "BandFull" }),
                "仓储玩家视图的公开成员应只有粗略的几项: " + string.Join(",", PublicNames(typeof(StoragePlayerView))));
            Assert.True(PublicNames(typeof(WorkforcePlayerView)).SetEquals(new string[] { "JobCount", "Quota", "Priority", "FillBand", "IdleWorkers", "FillNoQuota", "FillUnstaffed", "FillShort", "FillMet" }),
                "劳动力玩家视图的公开成员应只有粗略的几项: " + string.Join(",", PublicNames(typeof(WorkforcePlayerView))));
            Assert.True(PublicNames(typeof(WorkshopPlayerView)).SetEquals(new string[] { "QueueLength", "WorkingOrders" }),
                "工坊玩家视图的公开成员应只有 QueueLength 与 WorkingOrders: " + string.Join(",", PublicNames(typeof(WorkshopPlayerView))));

            StoragePlayerView sp = S5Fixture.StoragePlayer(sim);
            StorageOracleView so = S5Fixture.StorageOracle(sim);
            Assert.Equal(so.ContainerCount, sp.ContainerCount);
            for (int c = 0; c < so.ContainerCount; c++)
            {
                long used = so.ContainerUsed(c);
                long cap = so.ContainerCapacity(c);
                int band = sp.FillBand(c);
                if (used == 0) Assert.Equal(StoragePlayerView.BandEmpty, band);
                else if (used >= cap) Assert.Equal(StoragePlayerView.BandFull, band);
                else Assert.InRange(band, StoragePlayerView.BandLow, StoragePlayerView.BandHigh);
            }
            for (int k = 0; k < ResourceKind.ExtendedCount; k++)
            {
                Assert.Equal(so.Stock(k) == 0, sp.StockBand(k) == StoragePlayerView.BandEmpty);
            }

            WorkforcePlayerView wp = S5Fixture.WorkforcePlayer(sim);
            WorkforceOracleView wo = S5Fixture.WorkforceOracle(sim);
            Assert.Equal(Job.Count, wp.JobCount);
            for (int j = 1; j <= Job.Count; j++)
            {
                Assert.Equal(wo.Quota(j), wp.Quota(j));
                int band = wp.FillBand(j);
                if (wo.Quota(j) == 0) Assert.Equal(WorkforcePlayerView.FillNoQuota, band);
                else if (wo.Filled(j) == 0) Assert.Equal(WorkforcePlayerView.FillUnstaffed, band);
                else if (wo.Filled(j) < wo.Quota(j)) Assert.Equal(WorkforcePlayerView.FillShort, band);
                else Assert.Equal(WorkforcePlayerView.FillMet, band);
            }
            Assert.Equal(wo.IdleWorkers, wp.IdleWorkers);
            Assert.Equal(S5Fixture.WorkshopOracle(sim).QueueLength, S5Fixture.WorkshopPlayer(sim).QueueLength);
            Assert.InRange(S5Fixture.WorkshopPlayer(sim).WorkingOrders, 0, S5Fixture.WorkshopPlayer(sim).QueueLength);

            Assert.Null(sim.Player.Get<StorageOracleView>());
            Assert.Null(sim.Oracle.Get<StoragePlayerView>());
            Assert.Null(sim.Player.Get<WorkforceOracleView>());
            Assert.Null(sim.Oracle.Get<WorkforcePlayerView>());
            Assert.Null(sim.Player.Get<WorkshopOracleView>());
            Assert.Null(sim.Oracle.Get<WorkshopPlayerView>());
            Assert.NotNull(sim.Player.Get<StoragePlayerView>());
            Assert.NotNull(sim.Oracle.Get<StorageOracleView>());
            Assert.NotNull(sim.Player.Get<WorkforcePlayerView>());
            Assert.NotNull(sim.Oracle.Get<WorkforceOracleView>());
            Assert.NotNull(sim.Player.Get<WorkshopPlayerView>());
            Assert.NotNull(sim.Oracle.Get<WorkshopOracleView>());
        }

        [Fact]
        public void TheOracleExplainsEveryResourceChange_WithAStructuredCause()
        {
            Simulation sim = S5Fixture.Build(13UL, 1);
            StorageOracleView s = S5Fixture.StorageOracle(sim);
            for (int day = 0; day < 200; day++)
            {
                long[] before = new long[ResourceKind.ExtendedCount];
                for (int k = 0; k < ResourceKind.ExtendedCount; k++) before[k] = s.Stock(k);
                sim.Step();
                for (int k = 0; k < ResourceKind.ExtendedCount; k++)
                {
                    long ins = 0;
                    long outs = 0;
                    for (int c = 0; c < FlowCause.Count; c++)
                    {
                        if (FlowCause.IsIn(c)) ins += s.LastDayFlow(k, c);
                        if (FlowCause.IsOut(c)) outs += s.LastDayFlow(k, c);
                    }
                    Assert.Equal(s.Stock(k) - before[k], ins - outs);
                }
            }
        }
    }
}
