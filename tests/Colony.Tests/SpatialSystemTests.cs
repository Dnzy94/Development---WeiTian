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
using Colony.Core.Spatial;
using Colony.Core.Storage;
using Colony.Core.Workforce;
using Colony.Core.Workshop;
using Colony.Core.World;
using Colony.IO;
using Xunit;

namespace Colony.Tests
{
    /// <summary>空间系统接进完整十一系统链路：装配顺序、位置落盘与校验、就近入库/出库、就近匹配、命令、确定性、存档损坏、回放、视图隔离、与 S5 链路的差异。</summary>
    public class SpatialSystemTests
    {
        private static Simulation Make(ulong seed, int tpd, Action<SpatialParams> spatial)
        {
            return S51Fixture.Make(seed, tpd, null, null, null, null, spatial, null);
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
                using (GZipStream gzip = new GZipStream(output, CompressionLevel.Optimal, true)) { gzip.Write(payload, 0, payload.Length); }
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

        private static void AssertSame(Simulation expected, Simulation actual, string tag)
        {
            string diff = NeedsFixture.Diff(S51Fixture.Flatten(expected), S51Fixture.Flatten(actual));
            Assert.True(diff == null, tag + " 状态不同：" + diff);
            Assert.Equal(S51Fixture.SpatialOracle(expected).Digest(), S51Fixture.SpatialOracle(actual).Digest());
            Assert.Equal(S5Fixture.StorageOracle(expected).Digest(), S5Fixture.StorageOracle(actual).Digest());
            Assert.Equal(S5Fixture.WorkforceOracle(expected).Digest(), S5Fixture.WorkforceOracle(actual).Digest());
            Assert.Equal(S5Fixture.WorkshopOracle(expected).Digest(), S5Fixture.WorkshopOracle(actual).Digest());
            Assert.Equal(expected.StateHash(), actual.StateHash());
        }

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

        // ---------- 装配与顺序 ----------

        [Fact]
        public void Signature_PutsSpatialRightAfterPopulation()
        {
            Assert.Equal("climate|water|land|population|spatial|needs|health|agriculture|storage|workshop|workforce", S51Fixture.Build(1UL, 4).SystemSignature());
            Assert.Equal("climate|water|land|population|needs|health|agriculture|storage|workshop|workforce", S5Fixture.Build(1UL, 4).SystemSignature());
        }

        [Fact]
        public void SpatialSystemAttachedTooLate_IsRejected()
        {
            ParamFiles files = FixtureData.Params();
            TerrainData terrain = TerrainGen.Generate(1UL, files.ToWorldParams());
            ClimateSystem climate = new ClimateSystem(files.ToClimateParams());
            WaterSystem water = new WaterSystem(files.ToWaterParams(), terrain, climate);
            LandSystem land = new LandSystem(files.ToLandParams(), terrain, climate, water);
            PopulationSystem pop = new PopulationSystem(PopulationFixture.Params());
            SpatialSystem spatial = new SpatialSystem(S51Fixture.Spatial(), terrain, pop);
            NeedsSystem needs = new NeedsSystem(NeedsFixture.Params(), climate, pop);
            HealthSystem health = new HealthSystem(HealthFixture.Params(), climate, water, pop, needs);
            AgricultureSystem agriculture = new AgricultureSystem(AgriFixture.Agri(), terrain, climate, water, land, pop, needs, health, spatial);
            List<ISystem> systems = new List<ISystem>();
            systems.Add(climate);
            systems.Add(water);
            systems.Add(land);
            systems.Add(pop);
            systems.Add(needs);
            systems.Add(health);
            systems.Add(agriculture);
            systems.Add(spatial);
            Assert.Throws<InvalidOperationException>(() => new Simulation(new SimConfig(), 1UL, systems, new CommandRegistry()));
        }

        // ---------- 位置 ----------

        [Fact]
        public void Positions_AreInsideTheGrid_AndDistinctFromEachOther()
        {
            Simulation sim = S51Fixture.Build(13UL, 4);
            SpatialOracleView sp = S51Fixture.SpatialOracle(sim);
            int cells = sp.Width * sp.Height;
            Assert.Equal(32, sp.Width);
            Assert.Equal(32, sp.Height);
            Assert.True(sp.HouseholdCount > 0);
            HashSet<int> homes = new HashSet<int>();
            for (int h = 1; h <= sp.HouseholdCount; h++)
            {
                Assert.InRange(sp.HomeCell(h), 0, cells - 1);
                Assert.True(homes.Add(sp.HomeCell(h)), "两户住在同一格: " + h);
            }
            for (int c = 0; c < S5Fixture.StorageOracle(sim).ContainerCount; c++) Assert.InRange(sp.ContainerCell(c), 0, cells - 1);
            for (int j = 1; j <= SpatialParams.Jobs; j++) Assert.InRange(sp.WorkplaceCell(j), 0, cells - 1);
        }

        [Fact]
        public void Positions_DoNotChangeWhileTheSimulationRuns_AndPlayerAndOracleAgree()
        {
            Simulation sim = S51Fixture.Build(13UL, 4);
            SpatialOracleView first = S51Fixture.SpatialOracle(sim);
            int n = first.HouseholdCount;
            int[] homes = new int[n + 1];
            for (int h = 1; h <= n; h++) homes[h] = first.HomeCell(h);
            int[] work = new int[SpatialParams.Jobs + 1];
            for (int j = 1; j <= SpatialParams.Jobs; j++) work[j] = first.WorkplaceCell(j);
            ulong digest = first.Digest();
            sim.Step(4 * 360);
            SpatialOracleView sp = S51Fixture.SpatialOracle(sim);
            SpatialPlayerView pv = S51Fixture.SpatialPlayer(sim);
            Assert.Equal(n, sp.HouseholdCount);
            for (int h = 1; h <= n; h++) Assert.Equal(sp.HomeCell(h), pv.HomeCell(h));
            for (int j = 1; j <= SpatialParams.Jobs; j++) Assert.Equal(sp.WorkplaceCell(j), pv.WorkplaceCell(j));
            for (int h = 1; h <= n; h++) Assert.Equal(homes[h], sp.HomeCell(h));
            for (int j = 1; j <= SpatialParams.Jobs; j++) Assert.Equal(work[j], sp.WorkplaceCell(j));
            Assert.Equal(digest, sp.Digest());
        }

        [Fact]
        public void DifferentSpatialParameters_MoveThePositions_AndChangeTheStateHash()
        {
            Simulation a = Make(13UL, 4, null);
            Simulation b = Make(13UL, 4, p => p.CenterX = p.CenterX + 2);
            Simulation c = Make(13UL, 4, p => p.DistanceWeight = p.DistanceWeight + 1);
            Assert.NotEqual(a.StateHash(), b.StateHash());
            Assert.NotEqual(a.StateHash(), c.StateHash());
            Assert.NotEqual(S51Fixture.SpatialOracle(a).WorkplaceCell(1), S51Fixture.SpatialOracle(b).WorkplaceCell(1));
        }

        [Fact]
        public void SpatialState_IsPartOfTheStateHash()
        {
            Simulation a = S51Fixture.Build(13UL, 4);
            Simulation b = S51Fixture.Build(13UL, 4);
            Assert.Equal(a.StateHash(), b.StateHash());
            a.Step(10);
            b.Step(10);
            Assert.Equal(a.StateHash(), b.StateHash());
            Assert.NotEqual(S5Fixture.Build(13UL, 4).StateHash(), S51Fixture.Build(13UL, 4).StateHash());
        }

        // ---------- 就近入库 / 出库 ----------

        [Fact]
        public void FiredBricks_GoToTheContainerNearestTheCraftWorkplace_ButToTheLegacyOrderInS5()
        {
            Action<StorageParams> clay = p => p.ExtraStock[1] = 50000;
            Simulation near = S51Fixture.Make(13UL, 1, null, clay, w => { w.DefaultQuota[Job.Crafting - 1] = 4; }, null, null, null);
            Simulation legacy = S5Fixture.Make(13UL, 1, null, clay, w => { w.DefaultQuota[Job.Crafting - 1] = 4; }, null, null);
            near.Enqueue(new WorkshopOrderCommand(Craft.FireBrick, 3));
            legacy.Enqueue(new WorkshopOrderCommand(Craft.FireBrick, 3));
            near.Step(120);
            legacy.Step(120);
            StorageOracleView n = S5Fixture.StorageOracle(near);
            StorageOracleView l = S5Fixture.StorageOracle(legacy);
            Assert.True(n.Produced(ResourceKind.Brick) > 0, "测试前提：空间链路里应烧出砖");
            Assert.True(l.Produced(ResourceKind.Brick) > 0, "测试前提：S5 链路里应烧出砖");
            SpatialOracleView sp = S51Fixture.SpatialOracle(near);
            int work = sp.WorkplaceCell(Job.Crafting);
            int nearest = 0;
            for (int c = 1; c < n.ContainerCount; c++)
            {
                if (sp.ContainerCell(c) == sp.ContainerCell(nearest)) continue;
                if (sp.Distance(work, sp.ContainerCell(c)) < sp.Distance(work, sp.ContainerCell(nearest))) nearest = c;
            }
            Assert.Equal(n.Stock(ResourceKind.Brick), n.ContainerStock(nearest, ResourceKind.Brick));
            Assert.Equal(l.Stock(ResourceKind.Brick), l.ContainerStock(2, ResourceKind.Brick));
            CheckLedger(n);
            CheckLedger(l);
        }

        [Fact]
        public void Eating_DrawsFromEachHouseholdsNearestContainer_AndKeepsTheLedger()
        {
            Action<AgricultureParams> rich = p => p.InitialStock[ResourceKind.Food] = 7000000;
            Simulation sim = S51Fixture.Make(13UL, 1, rich, null, null, null, null, null);
            StorageOracleView s = S5Fixture.StorageOracle(sim);
            long cellar = s.ContainerStock(0, ResourceKind.Food);
            long granary = s.ContainerStock(1, ResourceKind.Food);
            Assert.True(cellar > 0 && granary > 0, "测试前提：两个食物容器一开始都有食物");
            sim.Step(10);
            Assert.True(s.ContainerStock(0, ResourceKind.Food) < cellar, "西边的容器应有人来取");
            Assert.True(s.ContainerStock(1, ResourceKind.Food) < granary, "东边的容器应有人来取");
            CheckLedger(s);
        }

        // ---------- 劳动力 ----------

        [Fact]
        public void Workforce_ChoosesTheBestScoredWorker_AndExplainsItThroughTheOracle()
        {
            Simulation sim = S51Fixture.Build(13UL, 1);
            for (int j = 1; j <= Job.Count; j++) sim.Enqueue(new SetQuotaCommand(j, j == Job.Mining ? 1 : 0));
            WorkforceOracleView w = S5Fixture.WorkforceOracle(sim);
            Assert.True(w.HasSpatial);
            bool found = false;
            for (int day = 0; day < 6 && !found; day++)
            {
                sim.Step(1);
                for (int i = 0; i < w.DecisionCount && !found; i++)
                {
                    if (w.DecisionKind(i) != WorkforceModel.DecisionAssigned || w.DecisionJob(i) != Job.Mining) continue;
                    found = true;
                    int person = w.DecisionPerson(i);
                    Assert.Equal(w.Utility(person, Job.Mining), w.DecisionScore(i));
                    Assert.Equal(w.DistanceTo(person, Job.Mining), w.DecisionDistance(i));
                    PopulationOracleView pop = PopulationFixture.Oracle(sim);
                    for (int other = 1; other <= pop.PersonCount; other++)
                    {
                        if (other == person || pop.JobOf(other) != Job.None || w.IsReserved(other) || !w.IsFit(other)) continue;
                        long u = w.Utility(other, Job.Mining);
                        Assert.True(u < w.DecisionScore(i) || (u == w.DecisionScore(i) && other > person), "有人比被选中者更合适: " + other);
                    }
                }
            }
            Assert.True(found, "应在前几天里看到一次采矿的分配决定");
        }

        [Fact]
        public void PlayerQuotaAndPriorityCommands_StillDecideWhoWorksWhere()
        {
            Simulation sim = S51Fixture.Build(13UL, 1);
            for (int j = 1; j <= Job.Count; j++) sim.Enqueue(new SetQuotaCommand(j, 0));
            sim.Enqueue(new SetQuotaCommand(Job.Crafting, WorkforceParams.MaxQuota));
            sim.Enqueue(new SetQuotaCommand(Job.Textile, WorkforceParams.MaxQuota));
            sim.Enqueue(new SetPriorityCommand(Job.Crafting, 2));
            sim.Enqueue(new SetPriorityCommand(Job.Textile, 1));
            sim.Step(5);
            WorkforceOracleView w = S5Fixture.WorkforceOracle(sim);
            Assert.Equal(2, w.Priority(Job.Crafting));
            Assert.Equal(1, w.Priority(Job.Textile));
            Assert.True(w.Filled(Job.Textile) > 0);
            Assert.Equal(0, w.Filled(Job.Crafting));
            Assert.Equal(0, w.Filled(Job.Farming));
            Assert.Equal(0, w.Rejected);
            sim.Enqueue(new SetQuotaCommand(Job.Textile, 0));
            sim.Step(5);
            Assert.Equal(0, w.Filled(Job.Textile));
            Assert.True(w.Filled(Job.Crafting) > 0, "纺织名额撤掉后，优先级较低的手工岗位该补上");
        }

        // ---------- 与步长无关、确定性 ----------

        [Fact]
        public void TicksPerDay_DoesNotChangeTheDailyOutcome()
        {
            Simulation a = S51Fixture.Build(13UL, 1);
            Simulation b = S51Fixture.Build(13UL, 2);
            Simulation c = S51Fixture.Build(13UL, 4);
            a.Step(60);
            b.Step(60 * 2);
            c.Step(60 * 4);
            string d1 = NeedsFixture.Diff(S51Fixture.Flatten(a), S51Fixture.Flatten(b));
            string d2 = NeedsFixture.Diff(S51Fixture.Flatten(a), S51Fixture.Flatten(c));
            Assert.True(d1 == null, "TicksPerDay 1 与 2 不同：" + d1);
            Assert.True(d2 == null, "TicksPerDay 1 与 4 不同：" + d2);
        }

        [Fact]
        public void SameSeed_GivesTheSameStateEveryTick_AndDifferentSeedsDiffer()
        {
            Simulation a = S51Fixture.Build(21UL, 4);
            Simulation b = S51Fixture.Build(21UL, 4);
            for (int i = 0; i < 600; i++)
            {
                a.Step();
                b.Step();
                Assert.True(a.StateHash() == b.StateHash(), "第 " + (i + 1) + " 个 tick 哈希不同");
            }
            AssertSame(a, b, "同种子");
            Simulation other = S51Fixture.Build(22UL, 4);
            other.Step(600);
            Assert.NotEqual(a.StateHash(), other.StateHash());
        }

        [Fact]
        public void ThreeYears_KeepTheLedgerBalanced_AndTheStatesBounded()
        {
            Simulation sim = S51Fixture.Build(13UL, 1);
            for (int year = 0; year < 3; year++)
            {
                sim.Step(360);
                CheckLedger(S5Fixture.StorageOracle(sim));
                WorkforceOracleView w = S5Fixture.WorkforceOracle(sim);
                for (int j = 1; j <= Job.Count; j++) Assert.InRange(w.Filled(j), 0, w.Quota(j));
            }
        }

        // ---------- 存档 ----------

        [Fact]
        public void SaveLoadContinue_EqualsTheUninterruptedRun_AndRepeatedCyclesAreStable()
        {
            Simulation uninterrupted = S51Fixture.Build(13UL, 4);
            uninterrupted.Step(2400);
            Simulation current = S51Fixture.Build(13UL, 4);
            current.Step(400);
            for (int i = 0; i < 5; i++)
            {
                byte[] bytes = SaveBytes.Save(current);
                Simulation next = S51Fixture.Build(13UL, 4);
                SaveBytes.Load(next, bytes);
                Assert.Equal(current.StateHash(), next.StateHash());
                Assert.Equal(bytes, SaveBytes.Save(next));
                current = next;
                current.Step(400);
            }
            AssertSame(uninterrupted, current, "存读续");
            Assert.Equal(SaveBytes.Save(uninterrupted), SaveBytes.Save(current));
        }

        [Fact]
        public void Replay_ReproducesTheRunAtEveryTick_IncludingQuotaAndPriorityCommands()
        {
            long total = 1200;
            List<ulong> expected = new List<ulong>();
            Simulation original = S51Fixture.Build(13UL, 4);
            for (long i = 0; i < total; i++)
            {
                if (i == 40) original.Enqueue(new WorkshopOrderCommand(Craft.GatherTimber, 6));
                if (i == 200) original.Enqueue(new SetQuotaCommand(Job.Mining, 5));
                if (i == 201) original.Enqueue(new SetPriorityCommand(Job.Mining, 1));
                if (i == 600) original.Enqueue(new SetQuotaCommand(Job.Farming, 2));
                original.Step();
                expected.Add(original.StateHash());
            }
            Assert.Equal(4, original.CommandLog.Count);
            int index = 0;
            Simulation replayed = ReplayRunner.Replay(
                delegate { return S51Fixture.Build(13UL, 4); },
                original.CommandLog,
                total,
                delegate (Simulation s)
                {
                    Assert.True(expected[index] == s.StateHash(), "回放第 " + (index + 1) + " 个 tick 状态哈希不同");
                    index++;
                });
            AssertSame(original, replayed, "回放");
        }

        [Fact]
        public void Load_RejectsDifferentSpatialParameters_DifferentChains_AndDifferentSeeds()
        {
            Simulation original = S51Fixture.Build(13UL, 4);
            original.Step(100);
            byte[] bytes = SaveBytes.Save(original);
            Assert.Throws<InvalidDataException>(() => SaveBytes.Load(Make(13UL, 4, p => p.CenterX = p.CenterX + 1), bytes));
            Assert.Throws<InvalidDataException>(() => SaveBytes.Load(Make(13UL, 4, p => p.DistanceWeight = p.DistanceWeight + 1), bytes));
            Assert.Throws<InvalidDataException>(() => SaveBytes.Load(S5Fixture.Build(13UL, 4), bytes));
            Assert.Throws<InvalidDataException>(() => SaveBytes.Load(S51Fixture.Build(14UL, 4), bytes));
            Simulation s5 = S5Fixture.Build(13UL, 4);
            s5.Step(100);
            Assert.Throws<InvalidDataException>(() => SaveBytes.Load(S51Fixture.Build(13UL, 4), SaveBytes.Save(s5)));
        }

        [Fact]
        public void CorruptedSpatialSection_IsRejected_AndTheSpatialStateIsLeftUntouched()
        {
            Simulation original = S51Fixture.Build(13UL, 4);
            original.Step(400);
            byte[] payload = Payload(original);
            int at = IndexOf(payload, Eight(S51Fixture.Spatial().Fingerprint()));
            Assert.True(at > 0, "测试前提：应能在存档里找到空间系统的参数指纹");
            int[][] cases = new int[][]
            {
                new int[] { at + 8, 33 },       // 宽度不是 32
                new int[] { at + 12, 0 },       // 高度
                new int[] { at + 16, 999 },     // 户数与人口不一致
                new int[] { at + 20, 99999 },   // 住所格子超出网格
                new int[] { at + 20, -1 }       // 住所格子为负
            };
            for (int i = 0; i < cases.Length; i++)
            {
                byte[] bad = Poke4(payload, cases[i][0], cases[i][1]);
                Simulation target = S51Fixture.Build(13UL, 4);
                ulong before = S51Fixture.SpatialOracle(target).Digest();
                byte[] file = Recompress(bad);
                Assert.Throws<InvalidDataException>(() => SaveBytes.Load(target, file));
                Assert.True(before == S51Fixture.SpatialOracle(target).Digest(), "第 " + i + " 个损坏用例拒绝后空间状态被改动");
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
        public void PlayerView_ExposesOnlyPositions_WhileTheOracleAlsoExposesDistanceAndDigest()
        {
            Assert.True(PublicNames(typeof(SpatialPlayerView)).SetEquals(new string[] { "Width", "Height", "HomeCell", "HasHome", "LocationCell", "ContainerCell", "WorkplaceCell" }), // K4：有没有住宅、住在哪里也是位置事实
                "空间玩家视图的公开成员应只有位置相关的几项: " + string.Join(",", PublicNames(typeof(SpatialPlayerView))));
            HashSet<string> oracle = PublicNames(typeof(SpatialOracleView));
            Assert.Contains("Distance", oracle);
            Assert.Contains("Digest", oracle);
            Assert.Contains("DistanceWeight", oracle);
            Simulation sim = S51Fixture.Build(13UL, 4);
            WorkforcePlayerView wp = S5Fixture.WorkforcePlayer(sim);
            Assert.DoesNotContain("DecisionCount", PublicNames(typeof(WorkforcePlayerView)));
            Assert.Equal(Job.Count, wp.JobCount);
        }
    }
}
