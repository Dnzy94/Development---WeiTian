using System;
using System.Collections.Generic;
using System.IO;
using Colony.Core.Agriculture;
using Colony.Core.Spatial;
using Colony.Core.Storage;
using Colony.Core.World;
using Colony.IO;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Colony.Tests
{
    /// <summary>空间基础：格子距离、位置的确定性构造、存档；就近入库与出库（容量、平局、跨容器、守恒、腐败）；参数登记。</summary>
    public class SpatialStorageTests
    {
        private static TerrainData Terrain() { return S51Fixture.Terrain(1UL); }

        private static SpatialParams Params(Action<SpatialParams> tweak)
        {
            SpatialParams p = S51Fixture.Spatial();
            if (tweak != null) tweak(p);
            return p;
        }

        /// <summary>三个容器：c0 在中心偏西 5 格，c1 在中心偏东 5 格，c2 在中心偏南 10 格；中心 (16,16)。</summary>
        private static SpatialParams ThreeContainers()
        {
            return Params(p =>
            {
                p.CenterX = 16; p.CenterY = 16;
                p.ContainerDx[0] = -5; p.ContainerDy[0] = 0;
                p.ContainerDx[1] = 5; p.ContainerDy[1] = 0;
                p.ContainerDx[2] = 0; p.ContainerDy[2] = 10;
            });
        }

        private static StorageParams Layout(long capacity, int c1Mask)
        {
            StorageParams s = new StorageParams();
            s.ContainerCount = 3;
            int all = (1 << ResourceKind.ExtendedCount) - 1;
            for (int c = 0; c < 3; c++)
            {
                s.AcceptMask[c] = all;
                s.Capacity[c] = capacity;
            }
            s.AcceptMask[1] = c1Mask;
            s.SpoilBase10k[ResourceKind.Food] = 1000;
            s.SpoilFactorPermille[0] = 1000;
            s.SpoilFactorPermille[1] = 1000;
            s.SpoilFactorPermille[2] = 1000;
            return s;
        }

        private static ResourceModel Resources(long capacity, int c1Mask, long[] initial)
        {
            TerrainData t = Terrain();
            SpatialModel sp = new SpatialModel(ThreeContainers(), t, 4);
            ResourceModel m = new ResourceModel(initial ?? new long[ResourceKind.ExtendedCount], Layout(capacity, c1Mask));
            m.SetLocations(sp);
            return m;
        }

        private static ResourceModel Resources(long capacity) { return Resources(capacity, (1 << ResourceKind.ExtendedCount) - 1, null); }

        private static int At(int x, int y) { return S51Fixture.Cell(Terrain(), x, y); }

        // ---------- 距离 ----------

        [Fact]
        public void GridMetric_IsManhattanSymmetricAndZeroOnTheSameCell()
        {
            Assert.Equal(0, GridMetric.Distance(32, 5, 5));
            Assert.Equal(7, GridMetric.Distance(32, 0, 4 * 32 + 3));
            Assert.Equal(GridMetric.Distance(32, 17, 900), GridMetric.Distance(32, 900, 17));
            Assert.Equal(32, GridMetric.Distance(32, 31, 32)); // (31,0) 到 (0,1)：行首行尾不相邻
            Assert.Equal(62, GridMetric.Distance(32, 0, 32 * 32 - 1));
            for (int a = 0; a < 1024; a += 97)
            {
                for (int b = 0; b < 1024; b += 89)
                {
                    int c = (a * 7 + b * 3) % 1024;
                    Assert.True(GridMetric.Distance(32, a, b) <= GridMetric.Distance(32, a, c) + GridMetric.Distance(32, c, b));
                }
            }
        }

        // ---------- 空间模型 ----------

        [Fact]
        public void Model_PlacesEachBuildingAtItsPreferredCell_OrTheNearestLegalCell()
        {
            // ADR-0046：首选 = 中心 + 偏移；首选合法（非河道、非中心空地、未被占用）就用它，否则取最近的合法格（同距离取格号小者）
            TerrainData t = Terrain();
            SpatialParams p = S51Fixture.Spatial();
            SpatialModel m = new SpatialModel(p, t, 5);
            Assert.Equal(t.Width, m.Width);
            int cells = t.Width * t.Height;
            int center = S51Fixture.Cell(t, p.CenterX, p.CenterY);
            bool[] blocked = new bool[cells];
            for (int c = 0; c < cells; c++) blocked[c] = t.River[c];
            blocked[center] = true;
            List<int> placed = new List<int>();
            List<int> preferred = new List<int>();
            for (int c = 0; c < SpatialParams.MaxContainers; c++) { placed.Add(m.ContainerCell(c)); preferred.Add(S51Fixture.Cell(t, p.CenterX + p.ContainerDx[c], p.CenterY + p.ContainerDy[c])); }
            for (int j = 1; j <= SpatialParams.Jobs; j++) { placed.Add(m.WorkplaceCell(j)); preferred.Add(S51Fixture.Cell(t, p.CenterX + p.WorkDx[j - 1], p.CenterY + p.WorkDy[j - 1])); }
            for (int i = 0; i < placed.Count; i++)
            {
                int want = preferred[i];
                int expected = want;
                if (blocked[want])
                {
                    expected = -1;
                    int best = int.MaxValue;
                    for (int c = 0; c < cells; c++) { if (blocked[c]) continue; int d = m.Distance(want, c); if (d < best) { best = d; expected = c; } }
                }
                Assert.Equal(expected, placed[i]);
                Assert.False(t.River[placed[i]], "建筑在河道上: " + i);
                blocked[placed[i]] = true;
            }
        }

        [Fact]
        public void Model_AvoidsReservedCells_AndInactiveContainerSlotsAreNotBuildings()
        {
            TerrainData t = Terrain();
            SpatialParams p = S51Fixture.Spatial();
            SpatialModel open = new SpatialModel(p, t, 6);
            // 把所有工作点与前 5 个容器的首选格都列为保留格：它们必须全部挪开，且不重叠、不在河道、不在保留格
            List<int> reserved = new List<int>();
            for (int c = 0; c < 5; c++) reserved.Add(open.ContainerCell(c));
            for (int j = 1; j <= SpatialParams.Jobs; j++) reserved.Add(open.WorkplaceCell(j));
            SpatialModel m = new SpatialModel(p, t, 6, reserved.ToArray(), 5);
            Assert.Equal(5, m.ActiveContainers);
            HashSet<int> taken = new HashSet<int>();
            for (int c = 0; c < 5; c++) { int cell = m.ContainerCell(c); Assert.DoesNotContain(cell, reserved); Assert.False(t.River[cell]); Assert.True(taken.Add(cell)); }
            for (int j = 1; j <= SpatialParams.Jobs; j++) { int cell = m.WorkplaceCell(j); Assert.DoesNotContain(cell, reserved); Assert.False(t.River[cell]); Assert.True(taken.Add(cell)); }
            for (int h = 1; h <= 6; h++) { int cell = m.HomeCell(h); Assert.DoesNotContain(cell, reserved); Assert.False(t.River[cell]); Assert.True(taken.Add(cell)); }
            // 未启用的槽位（5–7）：位置 = 首选格（夹到网格内），不占格
            for (int c = 5; c < SpatialParams.MaxContainers; c++)
                Assert.Equal(S51Fixture.Cell(t, p.CenterX + p.ContainerDx[c], p.CenterY + p.ContainerDy[c]), m.ContainerCell(c));
            Assert.Equal(new SpatialModel(p, t, 6, reserved.ToArray(), 5).Digest(), m.Digest());
            Assert.Throws<ArgumentOutOfRangeException>(() => new SpatialModel(p, t, 6, null, SpatialParams.MaxContainers + 1));
            Assert.Throws<ArgumentException>(() => new SpatialModel(p, t, 6, new int[] { t.Width * t.Height }, 5));
        }

        [Fact]
        public void Model_ClampsOffsetsThatLeaveTheGrid()
        {
            TerrainData t = Terrain();
            SpatialModel m = new SpatialModel(Params(p => { p.CenterX = 2; p.CenterY = 2; p.ContainerDx[0] = -50; p.ContainerDy[0] = -50; p.ContainerDx[1] = 60; p.ContainerDy[1] = 60; }), t, 3);
            Assert.Equal(0, m.ContainerCell(0));
            Assert.Equal(t.Width * t.Height - 1, m.ContainerCell(1));
        }

        [Fact]
        public void Homes_AreUniqueOffRiverUnoccupiedAndOrderedByDistanceFromTheCenter()
        {
            TerrainData t = Terrain();
            SpatialParams p = S51Fixture.Spatial();
            SpatialModel m = new SpatialModel(p, t, 12);
            int center = S51Fixture.Cell(t, p.CenterX, p.CenterY);
            HashSet<int> taken = new HashSet<int>();
            for (int c = 0; c < SpatialParams.MaxContainers; c++) taken.Add(m.ContainerCell(c));
            for (int j = 1; j <= SpatialParams.Jobs; j++) taken.Add(m.WorkplaceCell(j));
            int previous = -1;
            for (int h = 1; h <= 12; h++)
            {
                int cell = m.HomeCell(h);
                Assert.False(t.River[cell]);
                Assert.True(taken.Add(cell), "住所与其他位置重叠: " + h);
                int d = m.Distance(center, cell);
                Assert.True(d >= previous, "住所没有按到中心的距离排序");
                previous = d;
            }
            Assert.Equal(12, m.HouseholdCount);
        }

        [Fact]
        public void Model_IsDeterministicAndDependsOnTheTerrain()
        {
            SpatialModel a = new SpatialModel(S51Fixture.Spatial(), Terrain(), 8);
            SpatialModel b = new SpatialModel(S51Fixture.Spatial(), Terrain(), 8);
            Assert.Equal(a.Digest(), b.Digest());
            SpatialModel moved = new SpatialModel(Params(p => p.CenterX = 12), Terrain(), 8);
            Assert.NotEqual(a.Digest(), moved.Digest());
        }

        [Fact]
        public void Model_RejectsBadArgumentsAndAccessors()
        {
            Assert.Throws<ArgumentNullException>(() => new SpatialModel(null, Terrain(), 1));
            Assert.Throws<ArgumentNullException>(() => new SpatialModel(S51Fixture.Spatial(), null, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => new SpatialModel(S51Fixture.Spatial(), Terrain(), -1));
            SpatialModel m = new SpatialModel(S51Fixture.Spatial(), Terrain(), 3);
            Assert.Throws<ArgumentOutOfRangeException>(() => m.HomeCell(0));
            Assert.Throws<ArgumentOutOfRangeException>(() => m.HomeCell(4));
            Assert.Throws<ArgumentOutOfRangeException>(() => m.ContainerCell(8));
            Assert.Throws<ArgumentOutOfRangeException>(() => m.WorkplaceCell(0));
            Assert.Throws<ArgumentOutOfRangeException>(() => m.WorkplaceCell(7));
            Assert.Throws<ArgumentOutOfRangeException>(() => m.Distance(-1, 0));
            Assert.Equal(3, m.HomeCell(1) >= 0 ? 3 : 0);
        }

        [Fact]
        public void Serialize_RoundTripsAndRejectsOutOfGridPositions()
        {
            SpatialModel a = new SpatialModel(S51Fixture.Spatial(), Terrain(), 6);
            byte[] bytes = S51Fixture.Save(a);
            SpatialModel b = new SpatialModel(S51Fixture.Spatial(), Terrain(), 6);
            S51Fixture.Load(b, bytes);
            Assert.Equal(a.Digest(), b.Digest());
            Assert.Equal(bytes, S51Fixture.Save(b));
            int rejected = 0;
            for (int i = 0; i < bytes.Length; i++)
            {
                byte[] copy = (byte[])bytes.Clone();
                copy[i] ^= 0x7F;
                SpatialModel target = new SpatialModel(S51Fixture.Spatial(), Terrain(), 6);
                ulong before = target.Digest();
                try
                {
                    S51Fixture.Load(target, copy);
                    for (int h = 1; h <= 6; h++) Assert.InRange(target.HomeCell(h), 0, target.Width * target.Height - 1);
                }
                catch (InvalidDataException)
                {
                    rejected++;
                    Assert.Equal(before, target.Digest());
                }
            }
            Assert.True(rejected > 0);
            SpatialModel wrongCount = new SpatialModel(S51Fixture.Spatial(), Terrain(), 5);
            Assert.Throws<InvalidDataException>(() => S51Fixture.Load(wrongCount, bytes));
        }

        // ---------- 就近入库 ----------

        [Fact]
        public void Deposit_GoesToTheNearestCompatibleContainer()
        {
            ResourceModel m = Resources(1000);
            Assert.Equal(100, m.Produce(ResourceKind.Food, 100, FlowCause.InHarvest, At(12, 16)));
            Assert.Equal(100, m.ContainerStock(0, ResourceKind.Food));
            Assert.Equal(100, m.Produce(ResourceKind.Food, 100, FlowCause.InHarvest, At(20, 16)));
            Assert.Equal(100, m.ContainerStock(1, ResourceKind.Food));
            Assert.Equal(100, m.Produce(ResourceKind.Food, 100, FlowCause.InHarvest, At(16, 27)));
            Assert.Equal(100, m.ContainerStock(2, ResourceKind.Food));
        }

        [Fact]
        public void Deposit_DistanceTieUsesTheLowerStorageId()
        {
            ResourceModel m = Resources(1000);
            m.Produce(ResourceKind.Food, 50, FlowCause.InHarvest, At(16, 16));
            Assert.Equal(50, m.ContainerStock(0, ResourceKind.Food));
            Assert.Equal(0, m.ContainerStock(1, ResourceKind.Food));
            int[] order = m.LocationOrder(At(16, 16));
            Assert.Equal(new[] { 0, 1, 2 }, order);
        }

        [Fact]
        public void Deposit_SkipsContainersThatDoNotAcceptTheKind()
        {
            int noFood = ((1 << ResourceKind.ExtendedCount) - 1) & ~(1 << ResourceKind.Food);
            ResourceModel m = Resources(1000, noFood, null);
            m.Produce(ResourceKind.Food, 70, FlowCause.InHarvest, At(20, 16));
            Assert.Equal(0, m.ContainerStock(1, ResourceKind.Food));
            Assert.Equal(70, m.ContainerStock(0, ResourceKind.Food));
            m.Produce(ResourceKind.Timber, 70, FlowCause.InGather, At(20, 16));
            Assert.Equal(70, m.ContainerStock(1, ResourceKind.Timber));
        }

        [Fact]
        public void Deposit_SplitsAcrossContainersByDistanceWhenTheNearestFillsUp()
        {
            ResourceModel m = Resources(100);
            Assert.Equal(250, m.Produce(ResourceKind.Food, 250, FlowCause.InHarvest, At(20, 16)));
            Assert.Equal(100, m.ContainerStock(1, ResourceKind.Food));
            Assert.Equal(100, m.ContainerStock(0, ResourceKind.Food));
            Assert.Equal(50, m.ContainerStock(2, ResourceKind.Food));
            Assert.Equal(250, m.Stock(ResourceKind.Food));
        }

        [Fact]
        public void Deposit_CapacityIsSharedAndOverflowIsRecorded()
        {
            ResourceModel m = Resources(100);
            m.Produce(ResourceKind.Timber, 100, FlowCause.InGather, At(20, 16));
            Assert.Equal(100, m.ContainerUsed(1));
            Assert.Equal(40, m.Produce(ResourceKind.Food, 40, FlowCause.InHarvest, At(20, 16)));
            Assert.Equal(0, m.ContainerStock(1, ResourceKind.Food));
            Assert.Equal(40, m.ContainerStock(0, ResourceKind.Food));
            Assert.Equal(300, m.CapacityFor(ResourceKind.Food));
            // 剩余空位：c0 还有 60，c1 已满，c2 有 100
            Assert.Equal(160, m.Produce(ResourceKind.Seed, 500, FlowCause.InHarvest, At(20, 16)));
            Assert.Equal(340, m.Flow(ResourceKind.Seed, FlowCause.Overflow));
            Assert.Equal(0, m.FreeSpaceFor(ResourceKind.Seed));
        }

        [Fact]
        public void Deposit_WithoutAnOriginUsesTheLegacyIndexOrder()
        {
            ResourceModel m = Resources(1000);
            m.Produce(ResourceKind.Food, 30, FlowCause.InHarvest);
            Assert.Equal(30, m.ContainerStock(0, ResourceKind.Food));
            Assert.Null(m.LocationOrder(-1));
            Assert.Equal(new[] { 1, 0, 2 }, m.LocationOrder(At(20, 16)));
        }

        // ---------- 就近出库 ----------

        [Fact]
        public void Withdrawal_TakesFromTheNearestContainerThatHoldsTheResource()
        {
            ResourceModel m = Resources(1000);
            m.Produce(ResourceKind.Food, 100, FlowCause.InHarvest, At(12, 16));
            m.Produce(ResourceKind.Food, 100, FlowCause.InHarvest, At(20, 16));
            Assert.Equal(60, m.TakeUpTo(ResourceKind.Food, 60, FlowCause.OutEat, false, At(20, 16)));
            Assert.Equal(100, m.ContainerStock(0, ResourceKind.Food));
            Assert.Equal(40, m.ContainerStock(1, ResourceKind.Food));
            Assert.True(m.TryTake(ResourceKind.Food, 30, FlowCause.OutInput, At(12, 16)));
            Assert.Equal(70, m.ContainerStock(0, ResourceKind.Food));
        }

        [Fact]
        public void Withdrawal_SkipsEmptyNearerContainersAndSpansSeveralWhenNeeded()
        {
            ResourceModel m = Resources(1000);
            m.Produce(ResourceKind.Food, 30, FlowCause.InHarvest, At(12, 16));
            m.Produce(ResourceKind.Food, 50, FlowCause.InHarvest, At(16, 27));
            Assert.Equal(60, m.TakeUpTo(ResourceKind.Food, 60, FlowCause.OutEat, false, At(20, 16)));
            Assert.Equal(0, m.ContainerStock(0, ResourceKind.Food));
            Assert.Equal(20, m.ContainerStock(2, ResourceKind.Food));
            Assert.Equal(20, m.Stock(ResourceKind.Food));
        }

        [Fact]
        public void Withdrawal_DistanceTieUsesTheLowerStorageId()
        {
            ResourceModel m = Resources(1000);
            m.Produce(ResourceKind.Food, 40, FlowCause.InHarvest, At(12, 16));
            m.Produce(ResourceKind.Food, 40, FlowCause.InHarvest, At(20, 16));
            m.TakeUpTo(ResourceKind.Food, 10, FlowCause.OutEat, false, At(16, 16));
            Assert.Equal(30, m.ContainerStock(0, ResourceKind.Food));
            Assert.Equal(40, m.ContainerStock(1, ResourceKind.Food));
        }

        [Fact]
        public void Withdrawal_ShortageIsRecordedAndNothingIsTakenByATryTake()
        {
            ResourceModel m = Resources(1000);
            m.Produce(ResourceKind.Food, 20, FlowCause.InHarvest, At(12, 16));
            Assert.False(m.TryTake(ResourceKind.Food, 50, FlowCause.OutInput, At(20, 16)));
            Assert.Equal(20, m.Stock(ResourceKind.Food));
            Assert.Equal(30, m.Flow(ResourceKind.Food, FlowCause.Shortage));
            Assert.Equal(20, m.TakeUpTo(ResourceKind.Food, 50, FlowCause.OutEat, true, At(20, 16)));
            Assert.Equal(60, m.Flow(ResourceKind.Food, FlowCause.Shortage));
        }

        [Fact]
        public void Withdrawal_WithoutAnOriginKeepsTheSpoilOrderRule()
        {
            ResourceModel m = Resources(1000);
            m.Produce(ResourceKind.Food, 10, FlowCause.InHarvest, At(12, 16));
            m.Produce(ResourceKind.Food, 10, FlowCause.InHarvest, At(20, 16));
            m.TakeUpTo(ResourceKind.Food, 5, FlowCause.OutEat);
            Assert.Equal(5, m.ContainerStock(0, ResourceKind.Food));
            Assert.Equal(10, m.ContainerStock(1, ResourceKind.Food));
        }

        // ---------- 守恒与腐败 ----------

        [Fact]
        public void Conservation_HoldsAcrossManyLocatedOperations()
        {
            ResourceModel m = Resources(120);
            int[] origins = new int[] { At(12, 16), At(20, 16), At(16, 27), At(16, 16), At(3, 3) };
            for (int i = 0; i < 60; i++)
            {
                int origin = origins[i % origins.Length];
                int kind = i % 4;
                if (i % 3 == 0) m.Produce(kind, 37 + i, FlowCause.InGather, origin);
                else m.TakeUpTo(kind, 23 + i, FlowCause.OutOther, true, origin);
                if (i % 10 == 9) m.ApplySpoilage();
            }
            for (int k = 0; k < ResourceKind.ExtendedCount; k++)
            {
                long sum = 0;
                for (int c = 0; c < m.ContainerCount; c++) sum += m.ContainerStock(c, k);
                Assert.Equal(m.Stock(k), sum);
                Assert.Equal(m.Initial(k) + m.Produced(k) - m.Consumed(k), m.Stock(k));
            }
            for (int c = 0; c < m.ContainerCount; c++) Assert.InRange(m.ContainerUsed(c), 0, m.ContainerCapacity(c));
        }

        [Fact]
        public void Spoilage_StillAppliesPerContainerWithTheSameRules()
        {
            ResourceModel m = Resources(100000);
            m.Produce(ResourceKind.Food, 20000, FlowCause.InHarvest, At(12, 16));
            m.Produce(ResourceKind.Food, 10000, FlowCause.InHarvest, At(20, 16));
            // 基础率 1000/万，系数 1000：每天 10%
            Assert.Equal(3000, m.ApplySpoilage());
            Assert.Equal(18000, m.ContainerStock(0, ResourceKind.Food));
            Assert.Equal(9000, m.ContainerStock(1, ResourceKind.Food));
            Assert.Equal(3000, m.Flow(ResourceKind.Food, FlowCause.OutSpoil));
        }

        [Fact]
        public void Locations_RoundTripThroughSerializeAndSurviveEmptyTwin()
        {
            ResourceModel a = Resources(500);
            a.Produce(ResourceKind.Food, 300, FlowCause.InHarvest, At(20, 16));
            byte[] bytes = S5Fixture.Save(a);
            ResourceModel b = Resources(500);
            S5Fixture.Load(b, bytes);
            Assert.Equal(a.Digest(), b.Digest());
            ResourceModel twin = a.EmptyTwin();
            Assert.True(twin.HasLocations);
            Assert.Equal(a.LocationOrder(At(20, 16)), twin.LocationOrder(At(20, 16)));
        }

        [Fact]
        public void SetLocations_RejectsLegacyModelsAndTooFewSlots()
        {
            SpatialModel sp = new SpatialModel(ThreeContainers(), Terrain(), 2);
            ResourceModel legacy = new ResourceModel(new long[ResourceKind.Count]);
            Assert.Throws<InvalidOperationException>(() => legacy.SetLocations(sp));
            Assert.Null(legacy.LocationOrder(5));
            ResourceModel m = new ResourceModel(new long[ResourceKind.ExtendedCount], Layout(100, 8191));
            Assert.Throws<ArgumentNullException>(() => m.SetLocations(null));
            Assert.False(m.HasLocations);
        }

        // ---------- 参数 ----------

        [Fact]
        public void SpatialParams_AreRegisteredParsedValidatedAndFingerprinted()
        {
            JObject root = JObject.Parse(File.ReadAllText(S51Fixture.SpatialPath));
            Assert.Equal(31, SpatialParamFile.RegisteredPaths().Length);
            List<string> leaves = SpatialParamFile.LeafPaths(root);
            List<string> registered = new List<string>(SpatialParamFile.RegisteredPaths());
            leaves.Sort(StringComparer.Ordinal);
            registered.Sort(StringComparer.Ordinal);
            Assert.Equal(registered, leaves);
            JObject content = JObject.Parse(File.ReadAllText(RepoPaths.Combine("content", "spatial.json")));
            Assert.Equal(File.ReadAllText(S51Fixture.SpatialPath), File.ReadAllText(RepoPaths.Combine("content", "spatial.json")));
            Assert.NotNull(SpatialParamFile.Parse(content));

            SpatialParams p = SpatialParamFile.Parse(root);
            Assert.Equal((int)root["center"]["x"], p.CenterX);
            Assert.Equal((int)root["container3"]["dy"], p.ContainerDy[3]);
            Assert.Equal((int)root["work5"]["dx"], p.WorkDx[4]);
            Assert.Equal((int)root["match"]["distance_weight"], p.DistanceWeight);

            JObject extra = JObject.Parse(File.ReadAllText(S51Fixture.SpatialPath));
            ((JObject)extra["match"])["surprise"] = 1;
            Assert.Throws<InvalidDataException>(() => SpatialParamFile.Parse(extra));
            JObject missing = JObject.Parse(File.ReadAllText(S51Fixture.SpatialPath));
            ((JObject)missing["center"]).Remove("y");
            Assert.Throws<InvalidDataException>(() => SpatialParamFile.Parse(missing));
            JObject fractional = JObject.Parse(File.ReadAllText(S51Fixture.SpatialPath));
            fractional["center"]["x"] = 1.5;
            Assert.Throws<InvalidDataException>(() => SpatialParamFile.Parse(fractional));

            Action<SpatialParams>[] bad =
            {
                q => q.CenterX = -1, q => q.CenterY = 1024, q => q.ContainerDx[0] = 65, q => q.ContainerDy[7] = -65,
                q => q.WorkDx[0] = 65, q => q.WorkDy[5] = -65, q => q.DistanceWeight = -1, q => q.DistanceWeight = 1000001,
            };
            foreach (Action<SpatialParams> t in bad)
            {
                SpatialParams q = S51Fixture.Spatial();
                t(q);
                Assert.Throws<ArgumentException>(() => q.Validate());
            }
            ulong baseline = S51Fixture.Spatial().Fingerprint();
            Action<SpatialParams>[] changes =
            {
                q => q.CenterX++, q => q.CenterY++, q => q.ContainerDx[2]++, q => q.ContainerDy[3]++, q => q.WorkDx[1]++, q => q.WorkDy[4]++, q => q.DistanceWeight++,
            };
            foreach (Action<SpatialParams> t in changes)
            {
                SpatialParams q = S51Fixture.Spatial();
                t(q);
                Assert.NotEqual(baseline, q.Fingerprint());
            }
        }
    }
}
