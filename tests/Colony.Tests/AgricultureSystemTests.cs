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
using Colony.Core.Production;
using Colony.Core.World;
using Colony.IO;
using Xunit;

namespace Colony.Tests
{
    /// <summary>农业 + 生产系统接进完整九系统链路：顺序、真实环境因果、食物与健康、账本守恒、TicksPerDay 无关、命令、视图、存档、回放、与既有系统的隔离。</summary>
    public class AgricultureSystemTests
    {
        private const int Nutrition = 3; // HealthModel 的疾病编号：Intestinal 0, Respiratory 1, Wetland 2, Nutrition 3, Wound 4

        private static Simulation Make(ulong seed, int tpd, Action<AgricultureParams> agri, Action<ProductionParams> prod, HealthParams health)
        {
            AgricultureParams a = AgriFixture.Agri();
            ProductionParams p = AgriFixture.Prod();
            if (agri != null) agri(a);
            if (prod != null) prod(p);
            return AgriFixture.Build(seed, tpd, health == null ? HealthFixture.Params() : health, a, p);
        }

        private static void NoTargets(ProductionParams p)
        {
            for (int r = 0; r < Recipe.Count; r++) p.Target[r] = 0;
        }

        private static void NoFrost(AgricultureParams p)
        {
            for (int c = 0; c < AgricultureParams.CropCount; c++) p.FrostKill01C[c] = -1000;
        }

        private static void AssertSame(Simulation expected, Simulation actual, string tag)
        {
            string diff = NeedsFixture.Diff(AgriFixture.Flatten(expected), AgriFixture.Flatten(actual));
            Assert.True(diff == null, tag + " 农业/生产状态不同：" + diff);
            Assert.Equal(AgriFixture.AgriOracle(expected).Digest(), AgriFixture.AgriOracle(actual).Digest());
            Assert.Equal(AgriFixture.ProdOracle(expected).Digest(), AgriFixture.ProdOracle(actual).Digest());
            Assert.Equal(HealthFixture.Oracle(expected).Digest(), HealthFixture.Oracle(actual).Digest());
            Assert.Equal(NeedsFixture.Oracle(expected).Digest(), NeedsFixture.Oracle(actual).Digest());
            Assert.Equal(PopulationFixture.Oracle(expected).Digest(), PopulationFixture.Oracle(actual).Digest());
        }

        private static void CheckLedger(AgricultureOracleView a)
        {
            for (int k = 0; k < ResourceKind.Count; k++)
            {
                Assert.True(a.Stock(k) >= 0, "库存为负: " + k);
                Assert.Equal(a.Initial(k) + a.Produced(k) - a.Consumed(k), a.Stock(k));
            }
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
        public void Signature_NamesTheEightSystemsInOrder()
        {
            Assert.Equal("climate|water|land|population|needs|health|agriculture|production", AgriFixture.Build(1UL, 4).SystemSignature());
        }

        [Fact]
        public void Attach_RejectsAgricultureBeforeItsInputs_AndProductionBeforeAgriculture()
        {
            ParamFiles files = FixtureData.Params();
            TerrainData terrain = TerrainGen.Generate(1UL, files.ToWorldParams());
            ClimateSystem climate = new ClimateSystem(files.ToClimateParams());
            WaterSystem water = new WaterSystem(files.ToWaterParams(), terrain, climate);
            LandSystem land = new LandSystem(files.ToLandParams(), terrain, climate, water);
            PopulationSystem pop = new PopulationSystem(PopulationFixture.Params());
            NeedsSystem needs = new NeedsSystem(NeedsFixture.Params(), climate, pop);
            HealthSystem health = new HealthSystem(HealthFixture.Params(), climate, water, pop, needs);
            AgricultureSystem agriculture = new AgricultureSystem(AgriFixture.Agri(), terrain, climate, water, land, pop, needs, health);
            ProductionSystem production = new ProductionSystem(AgriFixture.Prod(), agriculture, needs, health);

            List<ISystem> early = new List<ISystem>();
            early.Add(climate); early.Add(water); early.Add(land); early.Add(pop); early.Add(needs);
            early.Add(agriculture);
            early.Add(health);
            Assert.Throws<InvalidOperationException>(() => new Simulation(new SimConfig(), 1UL, early, new CommandRegistry()));

            // 重新装配一套新的系统实例（上面失败的装配可能已部分附着）
            climate = new ClimateSystem(files.ToClimateParams());
            water = new WaterSystem(files.ToWaterParams(), terrain, climate);
            land = new LandSystem(files.ToLandParams(), terrain, climate, water);
            pop = new PopulationSystem(PopulationFixture.Params());
            needs = new NeedsSystem(NeedsFixture.Params(), climate, pop);
            health = new HealthSystem(HealthFixture.Params(), climate, water, pop, needs);
            agriculture = new AgricultureSystem(AgriFixture.Agri(), terrain, climate, water, land, pop, needs, health);
            production = new ProductionSystem(AgriFixture.Prod(), agriculture, needs, health);
            List<ISystem> swapped = new List<ISystem>();
            swapped.Add(climate); swapped.Add(water); swapped.Add(land); swapped.Add(pop); swapped.Add(needs); swapped.Add(health);
            swapped.Add(production);
            swapped.Add(agriculture);
            Assert.Throws<InvalidOperationException>(() => new Simulation(new SimConfig(), 1UL, swapped, new CommandRegistry()));
        }

        [Fact]
        public void BeforeTheFirstDay_NothingIsProcessed_AndTheFirstTickProcessesDayOne()
        {
            Simulation sim = AgriFixture.Build(13UL, 4);
            AgricultureOracleView a = AgriFixture.AgriOracle(sim);
            ProductionOracleView p = AgriFixture.ProdOracle(sim);
            Assert.Equal(0, a.ProcessedDays);
            Assert.Equal(-1, a.LastFoodPermille);
            Assert.Equal(-1, p.LastFuelPermille);
            sim.Step();
            Assert.Equal(1, a.ProcessedDays);
            Assert.Equal(1, p.ProcessedDays);
            sim.Step(3);
            Assert.Equal(1, a.ProcessedDays);
            sim.Step();
            Assert.Equal(2, a.ProcessedDays);
            Assert.Equal(2, p.ProcessedDays);
        }

        [Fact]
        public void RealFieldSelection_UsesCultivableCellsOrderedByFertility_OwnedByTheSettlement()
        {
            Simulation sim = AgriFixture.Build(13UL, 4);
            AgricultureOracleView a = AgriFixture.AgriOracle(sim);
            LandOracleView land = sim.Oracle.Get<LandOracleView>();
            PopulationOracleView pop = PopulationFixture.Oracle(sim);
            TerrainData terrain = TerrainGen.Generate(13UL, FixtureData.Params().ToWorldParams());
            Assert.True(a.FieldCount >= 1 && a.FieldCount <= AgriFixture.Agri().FieldCount);
            HashSet<int> seen = new HashSet<int>();
            for (int i = 0; i < a.FieldCount; i++)
            {
                int cell = a.FieldCell(i);
                Assert.True(seen.Add(cell), "田重复: " + cell);
                Assert.False(terrain.River[cell]);
                Assert.True(terrain.Cls[cell] == TerrainClass.Floodplain || terrain.Cls[cell] == TerrainClass.Terrace);
                Assert.Equal(AgricultureModel.SettlementId, a.FieldOwner(i)); // ADR-0045：田归聚落
                if (i > 0)
                {
                    int previous = land.FertilityAt(a.FieldCell(i - 1));
                    int current = land.FertilityAt(cell);
                    Assert.True(previous > current || (previous == current && a.FieldCell(i - 1) < cell), "选田顺序不是肥力降序、同肥力格号升序: " + i);
                }
                Assert.Equal(AgricultureModel.Idle, a.FieldStage(i));
                Assert.Equal(AgriFixture.Agri().InitialRest, a.FieldRest(i));
            }
        }

        // ---------- 与环境、种植 ----------

        [Fact]
        public void Sowing_StartsOnTheWindowDay_WithRealSeedConsumption()
        {
            Simulation sim = AgriFixture.Build(13UL, 1);
            AgricultureOracleView a = AgriFixture.AgriOracle(sim);
            AgriculturePlayerView player = AgriFixture.AgriPlayer(sim);
            sim.Step(60);
            Assert.Equal(60, a.ProcessedDays);
            Assert.Equal(0, player.GrowingFields);
            Assert.Equal(0, a.Consumed(ResourceKind.Seed));
            sim.Step(1);
            Assert.Equal(61, a.ProcessedDays);
            int growing = player.GrowingFields;
            Assert.True(growing > 0, "第 60 天应开始播种");
            Assert.True(growing <= a.FieldCount);
            Assert.Equal(growing * AgriFixture.Agri().SeedPerField[0], a.Consumed(ResourceKind.Seed));
            for (int i = 0; i < a.FieldCount; i++)
            {
                if (a.FieldStage(i) == AgricultureModel.Growing) Assert.Equal(0, a.FieldCrop(i));
            }
            CheckLedger(a);
        }

        [Fact]
        public void Harvests_MatchYieldOfOnRealLandFertility_AndTheLedgerBalances()
        {
            // ADR-0045：聚落劳动池足够时田在成熟当天就被收掉；本测试只核对"成熟后等过几天才收"的产量算术，所以把劳力压到每人每天 1 点，让部分田要等
            Simulation sim = Make(13UL, 1, delegate (AgricultureParams p) { NoFrost(p); p.ActionsPerWorker = 1; }, NoTargets, null);
            AgricultureOracleView a = AgriFixture.AgriOracle(sim);
            LandOracleView land = sim.Oracle.Get<LandOracleView>();
            AgricultureParams p = AgriFixture.Agri();
            int n = a.FieldCount;
            int verified = 0;
            for (int day = 0; day < 1080; day++)
            {
                int[] stage = new int[n], crop = new int[n], ripe = new int[n], drought = new int[n], flood = new int[n], rest = new int[n];
                bool[] repeat = new bool[n];
                for (int i = 0; i < n; i++)
                {
                    stage[i] = a.FieldStage(i); crop[i] = a.FieldCrop(i); ripe[i] = a.FieldRipeDays(i);
                    drought[i] = a.FieldDroughtDays(i); flood[i] = a.FieldFloodDays(i); rest[i] = a.FieldRest(i); repeat[i] = a.FieldRepeat(i);
                }
                int lostBefore = a.CropsLost;
                sim.Step();
                for (int i = 0; i < n; i++)
                {
                    if (stage[i] != AgricultureModel.Ripe) continue;
                    bool done = a.FieldStage(i) != AgricultureModel.Ripe && a.CropsLost == lostBefore;
                    if (!done) continue;
                    long expected = AgricultureModel.YieldOf(p, crop[i], land.FertilityAt(a.FieldCell(i)), rest[i], drought[i], flood[i], ripe[i] + 1, repeat[i]);
                    Assert.Equal(expected, a.FieldLastYield(i));
                    verified++;
                }
            }
            Assert.True(verified > 0, "三年里应至少收获一次（本测试关闭了霜冻致死，只验证产量算术）");
            CheckLedger(a);
        }

        [Fact]
        public void Crops_ActuallyGrowAndRipenOnTheRealClimate()
        {
            Simulation sim = Make(13UL, 1, NoFrost, NoTargets, null);
            AgricultureOracleView a = AgriFixture.AgriOracle(sim);
            bool sawGrowth = false;
            bool sawRipe = false;
            for (int day = 0; day < 360; day++)
            {
                sim.Step();
                for (int i = 0; i < a.FieldCount; i++)
                {
                    if (a.FieldStage(i) == AgricultureModel.Growing && a.FieldGrowth(i) > 0) sawGrowth = true;
                    if (a.FieldStage(i) == AgricultureModel.Ripe) sawRipe = true;
                }
            }
            Assert.True(sawGrowth);
            Assert.True(sawRipe || a.Harvests > 0);
        }

        // ---------- 食物、赤字与健康 ----------

        [Fact]
        public void FoodConsumption_FollowsTheNeedsDemandDayByDay_WhileStockLasts()
        {
            Simulation sim = AgriFixture.Build(13UL, 1);
            AgricultureOracleView a = AgriFixture.AgriOracle(sim);
            long eaten = 0;
            for (int day = 0; day < 15; day++)
            {
                sim.Step();
                eaten += a.FoodDemand;
                Assert.Equal(1000, a.LastFoodPermille);
            }
            Assert.True(eaten > 0);
            Assert.Equal(eaten, a.Consumed(ResourceKind.Food));
            Assert.Equal(0, a.DeficitDays);
            Assert.Equal(a.Initial(ResourceKind.Food) - eaten, a.Stock(ResourceKind.Food));
            CheckLedger(a);
        }

        [Fact]
        public void FoodDeficit_IsCountedWhenStockRunsOut_AndPlayerSeesHunger()
        {
            Simulation sim = Make(13UL, 1, p => { p.InitialStock[ResourceKind.Food] = 100000; p.InitialStock[ResourceKind.Seed] = 0; }, NoTargets, null);
            AgricultureOracleView a = AgriFixture.AgriOracle(sim);
            AgriculturePlayerView player = AgriFixture.AgriPlayer(sim);
            Assert.False(player.Hungry);
            sim.Step(40);
            Assert.Equal(0, a.Stock(ResourceKind.Food));
            Assert.Equal(100000, a.Consumed(ResourceKind.Food));
            Assert.Equal(0, a.LastFoodPermille);
            Assert.True(a.DeficitDays >= 25, "断粮后每天都应记赤字天: " + a.DeficitDays);
            Assert.True(player.Hungry);
            Assert.Equal(AgriculturePlayerView.BandEmpty, player.FoodBand);
            CheckLedger(a);
        }

        [Fact]
        public void FoodDeficit_MakesPeopleSick_WhileAFedControlStaysHealthy()
        {
            HealthParams nutritionOnly = HealthFixture.NoRisk();
            nutritionOnly.NutritionRisk10kAtFullDeficit = 10000;
            Simulation starving = Make(13UL, 1, p => { p.InitialStock[ResourceKind.Food] = 0; p.InitialStock[ResourceKind.Seed] = 0; }, NoTargets, nutritionOnly);
            HealthParams controlParams = HealthFixture.NoRisk();
            controlParams.NutritionRisk10kAtFullDeficit = 10000;
            Simulation fed = Make(13UL, 1, null, NoTargets, controlParams);
            starving.Step(30);
            fed.Step(30);
            HealthOracleView sick = HealthFixture.Oracle(starving);
            HealthOracleView control = HealthFixture.Oracle(fed);
            Assert.True(sick.CountWith(Nutrition) > 0, "断粮应让人出现营养不良");
            Assert.Equal(0, control.CountWith(Nutrition));
            Assert.Equal(0, control.SickCount);
            Assert.True(AgriFixture.AgriOracle(starving).DeficitDays > 0);
            Assert.Equal(0, AgriFixture.AgriOracle(fed).DeficitDays);
        }

        [Fact]
        public void HealthResponse_LagsFoodByOneDay()
        {
            HealthParams nutritionOnly = HealthFixture.NoRisk();
            nutritionOnly.NutritionRisk10kAtFullDeficit = 10000;
            Simulation sim = Make(13UL, 1, p => { p.InitialStock[ResourceKind.Food] = 0; p.InitialStock[ResourceKind.Seed] = 0; }, NoTargets, nutritionOnly);
            sim.Step();
            Assert.Equal(0, AgriFixture.AgriOracle(sim).LastFoodPermille);
            Assert.Equal(0, HealthFixture.Oracle(sim).CountWith(Nutrition));
            sim.Step(4);
            Assert.True(HealthFixture.Oracle(sim).CountWith(Nutrition) > 0);
        }

        // ---------- 生产账本 ----------

        [Fact]
        public void ProductionLedger_EqualsRecipeBatchesTimesQuantities()
        {
            Simulation sim = AgriFixture.Build(13UL, 1);
            sim.Step(180);
            AgricultureOracleView a = AgriFixture.AgriOracle(sim);
            ProductionOracleView prod = AgriFixture.ProdOracle(sim);
            ProductionParams p = AgriFixture.Prod();
            long[] produced = new long[ResourceKind.Count];
            long[] consumed = new long[ResourceKind.Count];
            int totalBatches = 0;
            for (int r = 0; r < Recipe.Count; r++)
            {
                int done = prod.BatchesDone(r);
                totalBatches += done;
                produced[Recipe.OutputKind(r)] += p.OutQty[r] * done;
                int k1 = Recipe.InputKind1(r);
                int k2 = Recipe.InputKind2(r);
                if (k1 >= 0) consumed[k1] += p.In1Qty[r] * done;
                if (k2 >= 0) consumed[k2] += p.In2Qty[r] * done;
            }
            Assert.True(totalBatches > 0, "半年里生产系统应至少完成一批");
            for (int k = ResourceKind.Fuel; k < ResourceKind.Count; k++)
            {
                Assert.Equal(produced[k], a.Produced(k));
                if (k != ResourceKind.Fuel) Assert.Equal(consumed[k], a.Consumed(k));
            }
            CheckLedger(a);
        }

        [Fact]
        public void Production_UsesOnlyLaborLeftAfterFarming()
        {
            Simulation sim = Make(13UL, 1, null, NoTargets, null);
            sim.Enqueue(new ProductionOrderCommand(Recipe.GatherTimber, 50));
            sim.Step(1);
            ProductionOracleView prod = AgriFixture.ProdOracle(sim);
            int done = prod.BatchesDone(Recipe.GatherTimber);
            Assert.True(done > 0);
            Assert.True(done < 50);
            Assert.Equal(50 - done, prod.OrderBatches(0));
            PopulationOracleView pop = PopulationFixture.Oracle(sim);
            NeedsOracleView needs = NeedsFixture.Oracle(sim);
            long workers = 0;
            for (int h = 1; h <= pop.HouseholdCount; h++) workers += needs.Workers(h);
            Assert.True(done * AgriFixture.Prod().Labor[Recipe.GatherTimber] <= workers * AgriFixture.Agri().ActionsPerWorker);
        }

        // ---------- 命令 ----------

        [Fact]
        public void ProductionOrder_TakesEffectAtItsTick_AndIsRecordedInTheCommandLog()
        {
            Simulation sim = Make(13UL, 4, null, NoTargets, null);
            sim.Step();
            ProductionOracleView prod = AgriFixture.ProdOracle(sim);
            Assert.Equal(0, prod.QueueLength);
            sim.Enqueue(new ProductionOrderCommand(Recipe.GatherTimber, 5));
            sim.Step();
            Assert.Equal(1, prod.QueueLength);
            Assert.Equal(0, prod.BatchesDone(Recipe.GatherTimber));
            Assert.Equal(1, AgriFixture.ProdPlayer(sim).QueueLength);
            sim.Step(3);
            int done = prod.BatchesDone(Recipe.GatherTimber);
            int waiting = prod.QueueLength > 0 ? prod.OrderBatches(0) : 0;
            Assert.Equal(5, done + waiting);
            Assert.Equal(1, sim.CommandLog.Count);
        }

        [Fact]
        public void InvalidProductionOrders_AreRejectedAndCounted_TheRunContinues()
        {
            Simulation sim = Make(13UL, 4, null, NoTargets, null);
            sim.Enqueue(new ProductionOrderCommand(99, 1));
            sim.Enqueue(new ProductionOrderCommand(Recipe.GatherFiber, 0));
            sim.Step();
            ProductionOracleView prod = AgriFixture.ProdOracle(sim);
            Assert.Equal(2, prod.Rejected);
            Assert.Equal(0, prod.QueueLength);
            Assert.Equal(2, sim.CommandLog.Count);
            sim.Step(40);
            Assert.True(AgriFixture.AgriOracle(sim).ProcessedDays >= 10);
        }

        // ---------- 确定性 ----------

        [Fact]
        public void Results_AreIndependentOfTicksPerDay()
        {
            int[] rates = new int[] { 1, 2, 4 };
            List<Simulation> sims = new List<Simulation>();
            for (int i = 0; i < rates.Length; i++)
            {
                Simulation sim = AgriFixture.Build(13UL, rates[i]);
                sim.Enqueue(new ProductionOrderCommand(Recipe.MakeTool, 3));
                sim.Step(200 * rates[i]);
                sims.Add(sim);
            }
            for (int i = 1; i < sims.Count; i++) AssertSame(sims[0], sims[i], "每日 tick 数 " + rates[i]);
        }

        [Fact]
        public void SameSeedSameState_DifferentSeedDifferentState()
        {
            Simulation a = AgriFixture.Build(13UL, 4);
            Simulation b = AgriFixture.Build(13UL, 4);
            Simulation c = AgriFixture.Build(14UL, 4);
            a.Step(1000);
            b.Step(1000);
            c.Step(1000);
            AssertSame(a, b, "同种子");
            Assert.Equal(a.StateHash(), b.StateHash());
            Assert.NotEqual(a.StateHash(), c.StateHash());
            Assert.NotEqual(AgriFixture.AgriOracle(a).Digest(), AgriFixture.AgriOracle(c).Digest());
        }

        [Fact]
        public void EarlierSystems_AreCompletelyUnaffectedByAgricultureAndProduction_WhenSuppliesAreAbundant()
        {
            int[] ticks = new int[] { 1, 4, 500, 4000 };
            for (int i = 0; i < ticks.Length; i++)
            {
                Simulation without = HealthFixture.Build(13UL, 4, HealthFixture.Params());
                Simulation with = Make(13UL, 4, p => { p.InitialStock[ResourceKind.Food] = 100000000000L; p.InitialStock[ResourceKind.Fuel] = 100000000000L; }, null, null);
                without.Step(ticks[i]);
                with.Step(ticks[i]);
                string diff = NeedsFixture.Diff(HealthFixture.Flatten(without), HealthFixture.Flatten(with));
                Assert.True(diff == null, "tick " + ticks[i] + " 健康、人口状态不同：" + diff);
                Assert.Equal(HealthFixture.Oracle(without).Digest(), HealthFixture.Oracle(with).Digest());
                Assert.Equal(NeedsFixture.Oracle(without).Digest(), NeedsFixture.Oracle(with).Digest());
                Assert.Equal(PopulationFixture.Oracle(without).Digest(), PopulationFixture.Oracle(with).Digest());
                Assert.Equal(without.Oracle.Get<LandOracleView>().Digest(), with.Oracle.Get<LandOracleView>().Digest());
                Assert.Equal(without.Oracle.Get<WaterOracleView>().WetCells, with.Oracle.Get<WaterOracleView>().WetCells);
            }
        }

        // ---------- 存档、回放 ----------

        [Fact]
        public void SaveLoadContinue_EqualsUninterruptedExecution_WithCommands()
        {
            int[] saveTicks = new int[] { 0, 1, 5, 239, 241, 600, 1500 };
            for (int s = 0; s < saveTicks.Length; s++)
            {
                Simulation original = AgriFixture.Build(13UL, 4);
                original.Step(saveTicks[s]);
                original.Enqueue(new ProductionOrderCommand(Recipe.SawLumber, 4));
                original.Step(2);
                byte[] bytes = SaveBytes.Save(original);
                Simulation restored = AgriFixture.Build(13UL, 4);
                SaveBytes.Load(restored, bytes);
                Assert.Equal(original.StateHash(), restored.StateHash());
                AssertSame(original, restored, "刚读档 tick " + saveTicks[s]);
                Assert.Equal(bytes, SaveBytes.Save(restored));
                for (int i = 0; i < 12; i++)
                {
                    if (i == 5)
                    {
                        original.Enqueue(new ProductionOrderCommand(Recipe.GatherFiber, 2));
                        restored.Enqueue(new ProductionOrderCommand(Recipe.GatherFiber, 2));
                    }
                    original.Step(37);
                    restored.Step(37);
                    Assert.True(original.StateHash() == restored.StateHash(), "存档 tick " + saveTicks[s] + " 读档后第 " + (i + 1) + " 步状态哈希不同");
                }
                AssertSame(original, restored, "读档继续之后 tick " + saveTicks[s]);
            }
        }

        [Fact]
        public void SaveLoadContinue_ChainedResumes_EqualAnUninterruptedRun()
        {
            Simulation uninterrupted = AgriFixture.Build(13UL, 4);
            Simulation current = AgriFixture.Build(13UL, 4);
            for (int leg = 0; leg < 6; leg++)
            {
                uninterrupted.Step(333);
                current.Step(333);
                byte[] saved = SaveBytes.Save(current);
                Simulation next = AgriFixture.Build(13UL, 4);
                SaveBytes.Load(next, saved);
                current = next;
            }
            Assert.Equal(uninterrupted.StateHash(), current.StateHash());
            Assert.Equal(SaveBytes.Save(uninterrupted), SaveBytes.Save(current));
        }

        [Fact]
        public void Loading_RestoresTheHealthSupplyThatTheSystemsHadSet()
        {
            HealthParams nutritionOnly = HealthFixture.NoRisk();
            nutritionOnly.NutritionRisk10kAtFullDeficit = 10000;
            Simulation original = Make(13UL, 1, p => { p.InitialStock[ResourceKind.Food] = 0; p.InitialStock[ResourceKind.Seed] = 0; }, NoTargets, nutritionOnly);
            original.Step(10);
            byte[] bytes = SaveBytes.Save(original);
            Simulation restored = Make(13UL, 1, p => { p.InitialStock[ResourceKind.Food] = 0; p.InitialStock[ResourceKind.Seed] = 0; }, NoTargets, nutritionOnly);
            SaveBytes.Load(restored, bytes);
            original.Step(15);
            restored.Step(15);
            Assert.Equal(HealthFixture.Oracle(original).Digest(), HealthFixture.Oracle(restored).Digest());
            Assert.Equal(original.StateHash(), restored.StateHash());
        }

        [Fact]
        public void Replay_ReproducesTheRunAtEveryTick_IncludingProductionOrders()
        {
            long total = 1200;
            List<ulong> expected = new List<ulong>();
            Simulation original = AgriFixture.Build(13UL, 4);
            for (long i = 0; i < total; i++)
            {
                if (i == 40) original.Enqueue(new ProductionOrderCommand(Recipe.GatherTimber, 6));
                if (i == 41) original.Enqueue(new ProductionOrderCommand(77, 1));
                if (i == 600) original.Enqueue(new ProductionOrderCommand(Recipe.SewClothing, 2));
                original.Step();
                expected.Add(original.StateHash());
            }
            Assert.Equal(3, original.CommandLog.Count);
            int index = 0;
            Simulation replayed = ReplayRunner.Replay(
                delegate { return AgriFixture.Build(13UL, 4); },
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
            Simulation original = AgriFixture.Build(13UL, 4);
            original.Step(100);
            byte[] bytes = SaveBytes.Save(original);

            Simulation otherAgri = Make(13UL, 4, p => p.SeedPerField[0] = p.SeedPerField[0] + 1, null, null);
            Assert.Throws<InvalidDataException>(() => SaveBytes.Load(otherAgri, bytes));

            Simulation otherProd = Make(13UL, 4, null, p => p.Target[0] = p.Target[0] + 1, null);
            Assert.Throws<InvalidDataException>(() => SaveBytes.Load(otherProd, bytes));

            Simulation withoutFarming = HealthFixture.Build(13UL, 4, HealthFixture.Params());
            Assert.Throws<InvalidDataException>(() => SaveBytes.Load(withoutFarming, bytes));

            Simulation differentSeed = AgriFixture.Build(14UL, 4);
            Assert.Throws<InvalidDataException>(() => SaveBytes.Load(differentSeed, bytes));
        }

        [Fact]
        public void CorruptedAgricultureSection_IsRejected_AndTheAgricultureModelIsLeftUntouched()
        {
            Simulation original = AgriFixture.Build(13UL, 4);
            original.Step(1200);
            Assert.True(AgriFixture.AgriOracle(original).Harvests + AgriFixture.AgriPlayer(original).GrowingFields > 0, "测试前提：应已有作物");
            byte[] payload = Payload(original);
            int at = IndexOf(payload, Eight(AgriFixture.Agri().Fingerprint()));
            Assert.True(at > 0, "测试前提：应能在存档里找到农业系统的参数指纹");
            int header = at + 8 + ResourceKind.Count * 24;
            int[][] cases = new int[][]
            {
                new int[] { at + 8, 1 },          // 食物库存与账本不守恒（低 4 字节被改）
                new int[] { header, 99999 },      // 田数
                new int[] { header + 4, -1 },     // 处理天数
                new int[] { header + 8, -1 },     // 收获次数
                new int[] { header + 20, 5000 },  // 进食满足度
                new int[] { header + 24 + 4, 99 } // 第一块田的归属
            };
            for (int i = 0; i < cases.Length; i++)
            {
                byte[] bad = Poke4(payload, cases[i][0], cases[i][1]);
                Simulation target = AgriFixture.Build(13UL, 4);
                ulong before = AgriFixture.AgriOracle(target).Digest();
                byte[] file = Recompress(bad);
                Assert.Throws<InvalidDataException>(() => SaveBytes.Load(target, file));
                Assert.True(before == AgriFixture.AgriOracle(target).Digest(), "第 " + i + " 个损坏用例拒绝后农业模型被改动");
            }
        }

        [Fact]
        public void CorruptedProductionSection_IsRejected_AndTheProductionModelIsLeftUntouched()
        {
            Simulation original = AgriFixture.Build(13UL, 4);
            original.Step(600);
            byte[] payload = Payload(original);
            int at = IndexOf(payload, Eight(AgriFixture.Prod().Fingerprint()));
            Assert.True(at > 0, "测试前提：应能在存档里找到生产系统的参数指纹");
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
                Simulation target = AgriFixture.Build(13UL, 4);
                ulong before = AgriFixture.ProdOracle(target).Digest();
                byte[] file = Recompress(bad);
                Assert.Throws<InvalidDataException>(() => SaveBytes.Load(target, file));
                Assert.True(before == AgriFixture.ProdOracle(target).Digest(), "第 " + i + " 个损坏用例拒绝后生产模型被改动");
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
            Simulation sim = AgriFixture.Build(13UL, 4);
            sim.Step(1200);
            AgriculturePlayerView player = AgriFixture.AgriPlayer(sim);
            AgricultureOracleView oracle = AgriFixture.AgriOracle(sim);

            HashSet<string> allowed = new HashSet<string>(new string[] { "FieldCount", "GrowingFields", "RipeFields", "Hungry", "FoodBand", "BandEmpty", "BandLow", "BandOk", "BandPlenty" });
            HashSet<string> names = PublicNames(typeof(AgriculturePlayerView));
            Assert.True(names.SetEquals(allowed), "农业玩家视图的公开成员应只有刻意粗略的几项: " + string.Join(",", names));
            HashSet<string> prodAllowed = new HashSet<string>(new string[] { "QueueLength" });
            HashSet<string> prodNames = PublicNames(typeof(ProductionPlayerView));
            Assert.True(prodNames.SetEquals(prodAllowed), "生产玩家视图的公开成员应只有 QueueLength: " + string.Join(",", prodNames));

            Assert.Equal(oracle.FieldCount, player.FieldCount);
            int growing = 0;
            int ripe = 0;
            for (int i = 0; i < oracle.FieldCount; i++)
            {
                if (oracle.FieldStage(i) == AgricultureModel.Growing) growing++;
                if (oracle.FieldStage(i) == AgricultureModel.Ripe) ripe++;
            }
            Assert.Equal(growing, player.GrowingFields);
            Assert.Equal(ripe, player.RipeFields);
            Assert.Equal(oracle.LastFoodPermille >= 0 && oracle.LastFoodPermille < 1000, player.Hungry);
            Assert.Equal(AgriFixture.ProdOracle(sim).QueueLength, AgriFixture.ProdPlayer(sim).QueueLength);

            Assert.Null(sim.Player.Get<AgricultureOracleView>());
            Assert.Null(sim.Oracle.Get<AgriculturePlayerView>());
            Assert.Null(sim.Player.Get<ProductionOracleView>());
            Assert.Null(sim.Oracle.Get<ProductionPlayerView>());
            Assert.NotNull(sim.Player.Get<AgriculturePlayerView>());
            Assert.NotNull(sim.Oracle.Get<AgricultureOracleView>());
            Assert.NotNull(sim.Player.Get<ProductionPlayerView>());
            Assert.NotNull(sim.Oracle.Get<ProductionOracleView>());
        }

        [Fact]
        public void FoodBand_FollowsTheDaysOfFoodLeft()
        {
            Simulation plenty = Make(13UL, 1, p => p.InitialStock[ResourceKind.Food] = 1000000000L, NoTargets, null);
            plenty.Step(3);
            Assert.Equal(AgriculturePlayerView.BandPlenty, AgriFixture.AgriPlayer(plenty).FoodBand);

            Simulation empty = Make(13UL, 1, p => { p.InitialStock[ResourceKind.Food] = 0; p.InitialStock[ResourceKind.Seed] = 0; }, NoTargets, null);
            empty.Step(3);
            Assert.Equal(AgriculturePlayerView.BandEmpty, AgriFixture.AgriPlayer(empty).FoodBand);

            Simulation low = Make(13UL, 1, p => { p.InitialStock[ResourceKind.Seed] = 0; }, NoTargets, null);
            low.Step(1);
            long demand = AgriFixture.AgriOracle(low).FoodDemand;
            Assert.True(demand > 0);
            // 按第一天的需求把库存设成几天的量，再走一天后看档位
            Simulation tuned = Make(13UL, 1, p => { p.InitialStock[ResourceKind.Food] = demand * 4; p.InitialStock[ResourceKind.Seed] = 0; }, NoTargets, null);
            tuned.Step(1);
            Assert.Equal(AgriculturePlayerView.BandLow, AgriFixture.AgriPlayer(tuned).FoodBand);
            Simulation ok = Make(13UL, 1, p => { p.InitialStock[ResourceKind.Food] = demand * 21; p.InitialStock[ResourceKind.Seed] = 0; }, NoTargets, null);
            ok.Step(1);
            Assert.Equal(AgriculturePlayerView.BandOk, AgriFixture.AgriPlayer(ok).FoodBand);
        }

        // ---------- 长跑 ----------

        [Fact]
        public void DefaultParameters_ThreeYearsOnTheFullChain_StayBoundedAndConsistent()
        {
            Simulation sim = AgriFixture.Build(20261031UL, 4);
            AgricultureOracleView a = AgriFixture.AgriOracle(sim);
            ProductionOracleView prod = AgriFixture.ProdOracle(sim);
            ProductionParams pp = AgriFixture.Prod();
            for (int day = 0; day < 1080; day++)
            {
                sim.Step(4);
                if (day % 60 == 59)
                {
                    CheckLedger(a);
                    for (int i = 0; i < a.FieldCount; i++)
                    {
                        Assert.InRange(a.FieldRest(i), 0, 1000);
                        Assert.InRange(a.FieldStage(i), 0, 2);
                    }
                    Assert.True(prod.QueueLength <= pp.QueueCap);
                    Assert.InRange(a.LastFoodPermille, 0, 1000);
                }
            }
            Assert.Equal(1080, a.ProcessedDays);
            Assert.Equal(1080, prod.ProcessedDays);
            CheckLedger(a);
        }
    }
}
