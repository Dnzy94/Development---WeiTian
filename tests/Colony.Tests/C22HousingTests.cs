using System;
using System.Collections.Generic;
using System.IO;
using Colony.Core.Agriculture;
using Colony.Core.Construction;
using Colony.Core.Kernel;
using Colony.Core.Population;
using Colony.Core.Storage;
using Colony.Core.Workforce;
using Colony.IO;
using Colony.Runtime;
using Xunit;

namespace Colony.Tests
{
    /// <summary>
    /// C2.2A 住宅接入（DD-009，ADR-0049）：容量、住宅登记、家户占用、超员状态；与建造状态机同步；不影响模拟；存档与确定性。
    /// 分户与新家庭入住被人口模型阻塞（没有配偶 / 父母 / 子女字段，家户数固定），这里测试"不会发生"。
    /// </summary>
    public class C22HousingTests
    {
        private static string Content { get { return RepoPaths.Combine("content"); } }
        private const int Hut = 0, WoodHouse = 1, TileHouse = 2, Woodshed = 5;

        private static GameSession NewSession(ulong seed = 12345, string content = null) { return new GameSession(content ?? Content, seed, "normal"); }

        private static ConstructionSystem System(GameSession s)
        {
            foreach (ISystem sys in s.Simulation.Systems) { ConstructionSystem c = sys as ConstructionSystem; if (c != null) return c; }
            throw new InvalidOperationException();
        }

        private static ResourceModel Resources(GameSession s)
        {
            foreach (ISystem sys in s.Simulation.Systems) { StorageSystem st = sys as StorageSystem; if (st != null) return st.Resources; }
            throw new InvalidOperationException();
        }

        private static HousingModel Housing(GameSession s) { HousingModel h = System(s).Housing; h.Refresh(); return h; }
        private static PopulationOracleView Pop(GameSession s) { return s.Simulation.Oracle.Get<PopulationOracleView>(); }

        private static int PlaceNear(ConstructionModel m, int def)
        {
            int w = m.LotsWide / 4, cx = (m.CenterCell % w) * 4 + 2, cy = (m.CenterCell / w) * 4 + 2;
            foreach (int want in new[] { PlacementStatus.Valid, PlacementStatus.Warning })
                for (int r = 0; r < m.LotsWide + m.LotsHigh; r++)
                    for (int y = cy - r; y <= cy + r; y++)
                        for (int x = cx - r; x <= cx + r; x++)
                        {
                            if (Math.Abs(x - cx) + Math.Abs(y - cy) != r || !m.InMap(x, y)) continue;
                            if (m.CheckBuilding(def, x, y, 0).Status == want) return m.PlaceBuilding(def, x, y, 0, 0);
                        }
            throw new InvalidOperationException("找不到位置");
        }

        /// <summary>直接推进建造模型直到工地完成（施工者 1..6；材料充足）。</summary>
        private static void BuildToCompletion(GameSession s, int site)
        {
            ConstructionModel m = System(s).Model;
            ResourceModel res = Resources(s);
            for (int k = 0; k < BuildMaterial.Count; k++) res.Produce(BuildMaterial.KindOf(k), 200000, FlowCause.InOther);
            res.Produce(ResourceKind.Tools, 5000, FlowCause.InOther);
            for (int d = 1; d < 200 && m.SiteState(site) != ConstructionState.Complete; d++) m.Day(res, new[] { 1, 2, 3, 4, 5, 6 }, d);
            Assert.Equal(ConstructionState.Complete, m.SiteState(site));
        }

        [Fact]
        public void Content_HasExplicitCapacities_OnlyForTheThreeHouseTypes()
        {
            ConstructionParams p = ConstructionParamFile.Read(Path.Combine(Content, "construction.json"));
            Assert.Equal(6, p.InitialHomeCapacity);
            Assert.Equal(4, p.HousingCapacity[Hut]);
            Assert.Equal(6, p.HousingCapacity[WoodHouse]);
            Assert.Equal(8, p.HousingCapacity[TileHouse]);
            for (int d = 3; d < p.DefCount; d++) Assert.Equal(0, p.HousingCapacity[d]);
        }

        [Fact]
        public void InitialHomes_AreTheStartingHouseholds_CountedOnce_WithPopulationUnchanged()
        {
            GameSession s = NewSession();
            HousingModel h = Housing(s);
            PopulationOracleView pop = Pop(s);
            Assert.Equal(pop.HouseholdCount, h.HouseCount);       // 1 户 1 间，没有重复
            Assert.Equal(0, h.BuiltHouses);
            Assert.Equal(pop.HouseholdCount * 6, h.TotalCapacity);
            Assert.Equal(pop.AliveCount, h.HousedResidents);       // 每个在世的人都住在自家的住宅里
            Assert.Equal(25, pop.AliveCount);                      // Normal 开局 25 人不变
            for (int house = 0; house < h.HouseCount; house++)
            {
                Assert.Equal(HouseOrigin.Initial, h.Origin(house));
                Assert.Equal(house + 1, h.Occupant(house));
                Assert.Equal(pop.HouseholdMemberCount(house + 1), h.Residents(house));
                Assert.Equal(house, h.HomeOf(house + 1));
            }
            Assert.Equal(0, System(s).Model.SiteCount);           // 开局住宅不是工地
        }

        [Fact]
        public void HousingDoesNotChangeTheSimulation_PopulationIsIdenticalWithAnyCapacity()
        {
            // 容量只是状态：改变住宅容量不改变出生、死亡与家户成员
            string dir = Path.Combine(Path.GetTempPath(), "weitian-c22-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                foreach (string f in Directory.GetFiles(Content)) File.Copy(f, Path.Combine(dir, Path.GetFileName(f)));
                string p = Path.Combine(dir, "construction.json");
                // K2.1 起开局住宅容量也决定开局家户重组（DD-012），所以这里改变建成住宅（草棚）的容量：只改住房状态，不改模拟
                string json = File.ReadAllText(p);
                int at = json.IndexOf("\"housing_capacity\": 4");
                Assert.True(at > 0);
                File.WriteAllText(p, json.Substring(0, at) + "\"housing_capacity\": 1" + json.Substring(at + "\"housing_capacity\": 4".Length));
                GameSession a = NewSession(7), b = NewSession(7, dir);
                a.StepDays(720); b.StepDays(720);
                Assert.Equal(Pop(a).Digest(), Pop(b).Digest());
                Assert.Equal(Pop(a).HouseholdCount, Pop(b).HouseholdCount);
            }
            finally { Directory.Delete(dir, true); }
        }

        [Fact]
        public void OnlyCompleteHouses_AddCapacity_PlannedBuildingPausedCancelledDoNot()
        {
            GameSession s = NewSession();
            ConstructionModel m = System(s).Model;
            ResourceModel res = Resources(s);
            int start = Housing(s).TotalCapacity;
            int site = PlaceNear(m, Hut);
            Assert.Equal(ConstructionState.Planned, m.SiteState(site));
            Assert.Equal(start, Housing(s).TotalCapacity);                    // Planned
            for (int k = 0; k < BuildMaterial.Count; k++) res.Produce(BuildMaterial.KindOf(k), 200000, FlowCause.InOther);
            m.Day(res, new int[0], 1);
            Assert.Equal(ConstructionState.DeliveringMaterials, m.SiteState(site));
            Assert.Equal(start, Housing(s).TotalCapacity);                    // DeliveringMaterials
            m.Day(res, new[] { 1, 2, 3 }, 2);
            m.Day(res, new[] { 1, 2, 3 }, 3);
            Assert.Equal(ConstructionState.UnderConstruction, m.SiteState(site));
            Assert.Equal(start, Housing(s).TotalCapacity);                    // UnderConstruction
            Assert.True(m.SetPaused(site, true));
            Assert.Equal(start, Housing(s).TotalCapacity);                    // Paused（未完成）
            Assert.True(m.SetPaused(site, false));
            Assert.Equal(-1, Housing(s).HouseOfSite(site));
            BuildToCompletion(s, site);
            HousingModel h = Housing(s);
            Assert.Equal(start + 4, h.TotalCapacity);                         // Complete：草棚 + 4
            int house = h.HouseOfSite(site);
            Assert.True(house >= 0);
            Assert.Equal(HouseOrigin.Built, h.Origin(house));
            Assert.Equal(m.SiteCell(site), h.Cell(house));

            // 等材料的住宅（仓库没料）不加容量；取消后不留住宅记录
            GameSession s2 = NewSession();
            ConstructionModel m2 = System(s2).Model;
            ResourceModel r2 = Resources(s2);
            long lumber = r2.Stock(ResourceKind.Lumber);
            if (lumber > 0) r2.TakeUpTo(ResourceKind.Lumber, lumber, FlowCause.OutOther);
            r2.Produce(ResourceKind.Tools, 2000, FlowCause.InOther);
            int wood = PlaceNear(m2, WoodHouse);
            m2.Day(r2, new[] { 1 }, 1);
            Assert.Equal(ConstructionState.WaitingForMaterials, m2.SiteState(wood));
            int before = Housing(s2).TotalCapacity;
            Assert.True(m2.Cancel(wood, r2));
            Assert.Equal(before, Housing(s2).TotalCapacity);
            Assert.Equal(-1, Housing(s2).HouseOfSite(wood));
            Assert.Equal(Pop(s2).HouseholdCount, Housing(s2).HouseCount);
        }

        [Fact]
        public void NonHousingBuildings_AddNoHousingCapacity()
        {
            GameSession s = NewSession();
            int start = Housing(s).TotalCapacity;
            int site = PlaceNear(System(s).Model, Woodshed);
            BuildToCompletion(s, site);
            Assert.Equal(start, Housing(s).TotalCapacity);
            Assert.Equal(-1, Housing(s).HouseOfSite(site));
        }

        [Fact]
        public void BuiltHouse_IsRegisteredVacant_EachHouseHasAtMostOneHousehold_AndNoOneIsDuplicatedOrLost()
        {
            GameSession s = NewSession();
            int a = PlaceNear(System(s).Model, Hut);
            int b = PlaceNear(System(s).Model, TileHouse);
            BuildToCompletion(s, a);
            BuildToCompletion(s, b);
            s.StepDays(120);
            HousingModel h = Housing(s);
            PopulationOracleView pop = Pop(s);
            Assert.Equal(2, h.BuiltHouses);
            Assert.Equal(2, h.VacantHouses - CountEmptyInitial(h));
            Assert.True(h.IsVacant(h.HouseOfSite(a)) && h.IsVacant(h.HouseOfSite(b)));
            Assert.Equal(0, h.Residents(h.HouseOfSite(a)));
            HashSet<int> occupants = new HashSet<int>();
            for (int house = 0; house < h.HouseCount; house++)
            {
                int o = h.Occupant(house);
                if (o == 0) continue;
                Assert.True(occupants.Add(o), "家户 " + o + " 住了两间住宅");
                Assert.Equal(house, h.HomeOf(o));
            }
            // 每个在世的人恰好住在一间住宅里（居住人数之和 = 在世人数）
            Assert.Equal(pop.AliveCount, h.HousedResidents);
        }

        private static int CountEmptyInitial(HousingModel h)
        {
            int n = 0;
            for (int i = 0; i < h.HouseCount; i++) if (h.Origin(i) == HouseOrigin.Initial && h.IsVacant(i)) n++;
            return n;
        }

        [Fact]
        public void NoAutomaticSplit_NoNewHouseholds_NoOneMovedIntoVacantHouses()
        {
            // 分户被人口模型阻塞（DD-009）：即使有空置住宅、有家户超员，也不会凭空分户或搬家
            GameSession s = NewSession(3);
            int site = PlaceNear(System(s).Model, TileHouse);
            BuildToCompletion(s, site);
            int households = Pop(s).HouseholdCount;
            int[] homeBefore = new int[households + 1];
            for (int hh = 1; hh <= households; hh++) homeBefore[hh] = Housing(s).HomeOf(hh);
            s.StepDays(5 * 360);
            HousingModel h = Housing(s);
            Assert.Equal(households, Pop(s).HouseholdCount);
            Assert.True(h.IsVacant(h.HouseOfSite(site)));
            for (int hh = 1; hh <= households; hh++) if (h.HomeOf(hh) >= 0) Assert.Equal(homeBefore[hh], h.HomeOf(hh));
            Assert.Equal(Pop(s).AliveCount, h.HousedResidents);
        }

        [Fact]
        public void Overcrowding_IsReported_AsResidentsAboveCapacity()
        {
            for (ulong seed = 1; seed <= 30; seed++)
            {
                GameSession s = NewSession(seed);
                s.StepDays(5 * 360);
                HousingModel h = Housing(s);
                if (h.OvercrowdedHouseholds == 0) continue;
                int over = 0, shortfall = 0;
                for (int i = 0; i < h.HouseCount; i++)
                {
                    Assert.Equal(h.Residents(i) > h.Capacity(i), h.IsOvercrowded(i));
                    if (h.IsOvercrowded(i)) { over++; shortfall += h.Residents(i) - h.Capacity(i); }
                }
                Assert.Equal(over, h.OvercrowdedHouseholds);
                Assert.Equal(shortfall, h.Shortfall);
                return;
            }
            Assert.Fail("30 个种子 5 年里没有超员家户（开局容量 6、家户上限 10）");
        }

        [Fact]
        public void SaveLoad_DuringAndAfterConstruction_RestoresHousingExactly()
        {
            GameSession a = NewSession();
            ConstructionModel m = System(a).Model;
            a.Simulation.Enqueue(new SetQuotaCommand(Job.Textile, 0));
            int x = -1, y = -1;
            int w = m.LotsWide / 4, cx = (m.CenterCell % w) * 4 + 2, cy = (m.CenterCell / w) * 4 + 2;
            for (int r = 0; r < 60 && x < 0; r++)
                for (int dy = -r; dy <= r && x < 0; dy++)
                    for (int dx = -r; dx <= r && x < 0; dx++)
                        if (Math.Abs(dx) + Math.Abs(dy) == r && m.CheckBuilding(Hut, cx + dx, cy + dy, 0).Status == PlacementStatus.Valid) { x = cx + dx; y = cy + dy; }
            a.Simulation.Enqueue(new PlaceBuildingCommand(Hut, x, y, 0));
            a.StepDays(3);
            // 施工中存读档
            GameSession b = NewSession();
            b.Load(a.Save());
            Assert.Equal(a.StateHash(), b.StateHash());
            AssertSameHousing(Housing(a), Housing(b));
            Assert.Equal(-1, Housing(b).HouseOfSite(1));
            // 补料让草棚建完（两边同样的命令与推进）
            for (int d = 0; d < 200 && System(a).Model.SiteState(1) != ConstructionState.Complete; d++)
            {
                if (Resources(a).Stock(ResourceKind.Fiber) < 10000) { Resources(a).Produce(ResourceKind.Fiber, 10000, FlowCause.InOther); Resources(b).Produce(ResourceKind.Fiber, 10000, FlowCause.InOther); }
                a.StepDays(1); b.StepDays(1);
            }
            Assert.Equal(ConstructionState.Complete, System(a).Model.SiteState(1));
            Assert.Equal(a.StateHash(), b.StateHash());
            AssertSameHousing(Housing(a), Housing(b));
            // 建成后存读档、继续推进
            GameSession c = NewSession();
            c.Load(a.Save());
            AssertSameHousing(Housing(a), Housing(c));
            Assert.True(Housing(c).HouseOfSite(1) >= 0);
            a.StepDays(60); c.StepDays(60);
            Assert.Equal(a.StateHash(), c.StateHash());
            AssertSameHousing(Housing(a), Housing(c));
        }

        private static void AssertSameHousing(HousingModel x, HousingModel y)
        {
            Assert.Equal(x.HouseCount, y.HouseCount);
            for (int i = 0; i < x.HouseCount; i++)
            {
                Assert.Equal(x.Origin(i), y.Origin(i));
                Assert.Equal(x.Reference(i), y.Reference(i));
                Assert.Equal(x.Cell(i), y.Cell(i));
                Assert.Equal(x.Capacity(i), y.Capacity(i));
                Assert.Equal(x.Occupant(i), y.Occupant(i));
                Assert.Equal(x.Residents(i), y.Residents(i));
            }
        }

        [Fact]
        public void SameSeedSameCommands_SameHousingAndStateHash()
        {
            GameSession a = NewSession(9), b = NewSession(9);
            foreach (GameSession s in new[] { a, b })
            {
                s.Simulation.Enqueue(new SetQuotaCommand(Job.Textile, 0));
                ConstructionModel m = System(s).Model;
                int site = PlaceNear(m, Woodshed); // 直接放（两边同一时刻、同一位置）
                Assert.Equal(1, site);
                s.StepDays(90);
            }
            Assert.Equal(a.StateHash(), b.StateHash());
            AssertSameHousing(Housing(a), Housing(b));
        }

        [Fact]
        public void UiText_ExplainsCapacityResidentsAndVacancy()
        {
            GameSession s = NewSession();
            ConstructionView v = new ConstructionView(s);
            string en = v.HousingText();
            Assert.Contains("Housing: capacity " + Housing(s).TotalCapacity, en);
            HousingPlayerView hv = v.Housing;
            hv.Refresh();
            Assert.StartsWith("Housing: capacity 6 · ", ConstructionView.HouseLine(hv, 0));
        }
    }
}
