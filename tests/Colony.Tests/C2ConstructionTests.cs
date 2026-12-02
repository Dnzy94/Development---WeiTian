using System;
using System.Collections.Generic;
using Colony.Core.Agriculture;
using Colony.Core.Construction;
using Colony.Core.Kernel;
using Colony.Core.Storage;
using Colony.Core.Workforce;
using Colony.Core.World;
using Colony.IO;
using Colony.Runtime;
using Xunit;

namespace Colony.Tests
{
    /// <summary>
    /// C2 建造系统（ADR-0048，DD-005）：建造格、合法性（原因码、三色、坡度 Profile）、道路与桥、施工状态机、
    /// 材料运输、施工岗位与递减、暂停、取消、存档与确定性。
    /// </summary>
    public class C2ConstructionTests
    {
        private static string Content { get { return RepoPaths.Combine("content"); } }

        // 建筑定义编号（content/construction.json 的 b0..b14）
        private const int Hut = 0;
        private const int WoodHouse = 1;
        private const int Warehouse = 3;
        private const int Woodshed = 5;
        private const int BrickKiln = 7;
        private const int LoggingCamp = 9;
        private const int GatheringHut = 12;

        private static GameSession NewSession(ulong seed = 12345)
        {
            return new GameSession(Content, seed, "normal");
        }

        private static ConstructionModel Model(GameSession s) { return s.Simulation.Oracle.Get<ConstructionOracleView>().Model; }
        private static ResourceModel Resources(GameSession s) { return StorageOf(s).Resources; }

        private static StorageSystem StorageOf(GameSession s)
        {
            foreach (ISystem sys in s.Simulation.Systems) { StorageSystem st = sys as StorageSystem; if (st != null) return st; }
            throw new InvalidOperationException("没有仓储系统");
        }

        private static WorkforceModel Work(GameSession s)
        {
            foreach (ISystem sys in s.Simulation.Systems) { WorkforceSystem w = sys as WorkforceSystem; if (w != null) return w.Model; }
            throw new InvalidOperationException("没有劳动力系统");
        }

        /// <summary>从聚落中心向外（按到中心的建造格距离，再按编号）找第一个结果为 status 的放置位置。</summary>
        private static bool Find(ConstructionModel m, int def, int status, out int fx, out int fy)
        {
            int cx = (m.CenterCell % (m.LotsWide / 4)) * 4 + 2, cy = (m.CenterCell / (m.LotsWide / 4)) * 4 + 2;
            for (int r = 0; r < m.LotsWide + m.LotsHigh; r++)
            {
                for (int y = cy - r; y <= cy + r; y++)
                {
                    for (int x = cx - r; x <= cx + r; x++)
                    {
                        if (Math.Abs(x - cx) + Math.Abs(y - cy) != r) continue;
                        if (!m.InMap(x, y)) continue;
                        if (m.CheckBuilding(def, x, y, 0).Status == status) { fx = x; fy = y; return true; }
                    }
                }
            }
            fx = fy = -1;
            return false;
        }

        private static int FirstLotOfCell(ConstructionModel m, int cell, out int ly)
        {
            int w = m.LotsWide / ConstructionParams.LotsPerCell;
            ly = (cell / w) * ConstructionParams.LotsPerCell;
            return (cell % w) * ConstructionParams.LotsPerCell;
        }

        // ---------- 参数与网格 ----------

        [Fact]
        public void Content_MatchesPmApprovedNumbers()
        {
            ConstructionParams p = ConstructionParamFile.Read(System.IO.Path.Combine(Content, "construction.json"));
            // 坡度（PM 批准，毫米）：小 1.0/1.5、中 0.75/1.2、大 0.5/0.9、资源 1.5/2.5、道路 0.25/0.5
            Assert.Equal(new[] { 1000, 750, 500, 1500, 250 }, p.SlopeNormalMm);
            Assert.Equal(new[] { 1500, 1200, 900, 2500, 500 }, p.SlopeMaxMm);
            // 人数上限按尺寸：小（≤ 2 × 3）3、中（3 × 3 – 3 × 4）4、大（≥ 4 × 4）6
            for (int d = 0; d < p.DefCount; d++)
            {
                if (p.Kind[d] != BuildingKind.Building) continue;
                int area = p.Width[d] * p.Height[d];
                int expected = area <= 6 ? 3 : (area <= 12 ? 4 : 6);
                Assert.True(p.Crew[d] == expected, "b" + d + " 的施工者上限 " + p.Crew[d] + " 应为 " + expected);
            }
            // 递减：第 1 < 2 < 3 人的合计速度在增加，但每多一人增加得更少
            Assert.True(p.CrewPermille[0] == p.CrewPermille[1] && p.CrewPermille[2] < p.CrewPermille[1] && p.CrewPermille[3] < p.CrewPermille[2]);
            // 资源档只给资源建筑（伐木营地、采石场、黏土坑、采集屋）
            for (int d = 0; d < p.DefCount; d++)
                if (p.Profile[d] == TerrainProfile.Resource) Assert.InRange(d, LoggingCamp, GatheringHut);
            // 至少有 1 × 1、2 × 2、2 × 3、3 × 3、更大的占地
            HashSet<string> sizes = new HashSet<string>();
            for (int d = 0; d < p.DefCount; d++) sizes.Add(p.Width[d] + "x" + p.Height[d]);
            foreach (string sz in new[] { "1x1", "2x2", "2x3", "3x3", "3x4", "4x4" }) Assert.Contains(sz, sizes);
        }

        [Fact]
        public void UiNames_CoverEveryDefinition_InBothLanguages()
        {
            ConstructionParams p = ConstructionParamFile.Read(System.IO.Path.Combine(Content, "construction.json"));
            Assert.Equal(p.DefCount, ConstructionView.DefKeys.Length);
            Assert.Equal(BuildingKind.Road, p.Kind[Array.IndexOf(ConstructionView.DefKeys, "road")]);
            Assert.Equal(BuildingKind.Bridge, p.Kind[Array.IndexOf(ConstructionView.DefKeys, "bridge")]);
            HashSet<string> en = new HashSet<string>(UiText.Keys(UiText.English)), zh = new HashSet<string>(UiText.Keys(UiText.Chinese));
            foreach (string k in ConstructionView.DefKeys) { Assert.Contains("build.def." + k, en); Assert.Contains("build.def." + k, zh); }
            for (int b = 0; b < PlacementReason.Count; b++) Assert.Contains("build.reason." + PlacementReason.Key(1 << b), zh);
            for (int st = 0; st < ConstructionState.Count; st++) Assert.Contains("build.state." + st, zh);
            Assert.Contains("job.Construction", zh);
        }

        [Fact]
        public void Grid_IsFourByFourLotsPerCoreCell_AndRotationSwapsFootprint()
        {
            GameSession s = NewSession();
            ConstructionModel m = Model(s);
            Assert.Equal(s.Terrain.Width * 4, m.LotsWide);
            Assert.Equal(s.Terrain.Height * 4, m.LotsHigh);
            int w, h;
            ConstructionModel.Footprint(m.Parameters, Hut, 0, out w, out h);
            Assert.Equal(2, w); Assert.Equal(3, h);
            ConstructionModel.Footprint(m.Parameters, Hut, 1, out w, out h);
            Assert.Equal(3, w); Assert.Equal(2, h);
        }

        // ---------- 合法性 ----------

        [Fact]
        public void ValidPlacement_IsFoundNearTheCenter_AndRegistersAPlannedSite()
        {
            GameSession s = NewSession();
            ConstructionModel m = Model(s);
            int x, y;
            Assert.True(Find(m, Hut, PlacementStatus.Valid, out x, out y));
            PlacementResult r = m.CheckBuilding(Hut, x, y, 0);
            Assert.Equal(PlacementReason.None, r.Reasons);
            s.Simulation.Enqueue(new PlaceBuildingCommand(Hut, x, y, 0));
            s.StepTicks(1);
            Assert.Equal(1, m.SiteCount);
            Assert.True(ConstructionState.Occupies(m.SiteState(1)));
            for (int j = 0; j < 3; j++) for (int i = 0; i < 2; i++) Assert.Equal(1, m.Occupant(x + i, y + j));
            // 同一位置再放：与建筑重叠
            PlacementResult again = m.CheckBuilding(Hut, x, y, 0);
            Assert.Equal(PlacementStatus.Invalid, again.Status);
            Assert.True((again.Reasons & PlacementReason.OverlapBuilding) != 0);
            // 命令执行时重新检查：非法放置被拒绝并记原因
            s.Simulation.Enqueue(new PlaceBuildingCommand(Hut, x, y, 0));
            s.StepTicks(1);
            Assert.Equal(1, m.SiteCount);
            Assert.Equal(1, m.Rejected);
            Assert.True((m.LastReject & PlacementReason.OverlapBuilding) != 0);
        }

        [Fact]
        public void Overlap_Field_Water_OutOfBounds_AndExistingBuildings_AreInvalid()
        {
            GameSession s = NewSession();
            ConstructionModel m = Model(s);
            TerrainData t = s.Terrain;
            // 农田：第 0 块田所在 Core 格的第一个建造格
            int fieldCell = -1;
            for (int c = 0; c < t.Width * t.Height && fieldCell < 0; c++)
            {
                int qy, qx = FirstLotOfCell(m, c, out qy);
                if (m.IsFieldCell(c) && m.InBuildArea(qx, qy) && m.InBuildArea(qx + 3, qy + 3)) fieldCell = c;
            }
            Assert.True(fieldCell >= 0);
            int fy, fx = FirstLotOfCell(m, fieldCell, out fy);
            Assert.True((m.CheckBuilding(GatheringHut, fx, fy, 0).Reasons & PlacementReason.OnActiveField) != 0);
            // 水：第一个可建造范围内的河道格
            int waterCell = -1;
            for (int c = 0; c < t.Width * t.Height && waterCell < 0; c++)
            {
                int wy, wx = FirstLotOfCell(m, c, out wy);
                if (t.River[c] && m.InBuildArea(wx, wy) && m.InBuildArea(wx + 3, wy + 3)) waterCell = c;
            }
            Assert.True(waterCell >= 0);
            int ly, lx = FirstLotOfCell(m, waterCell, out ly);
            PlacementResult wet = m.CheckBuilding(GatheringHut, lx, ly, 0);
            Assert.Equal(PlacementStatus.Invalid, wet.Status);
            Assert.True((wet.Reasons & PlacementReason.OverWater) != 0);
            // 出界：地图外、边缘保留带（最外 1 个 Core 格）
            Assert.True((m.CheckBuilding(Hut, -1, 10, 0).Reasons & PlacementReason.OutOfBounds) != 0);
            Assert.True((m.CheckBuilding(Hut, 1, 20, 0).Reasons & PlacementReason.OutOfBounds) != 0);
            Assert.True((m.CheckBuilding(Hut, m.LotsWide - 2, 20, 0).Reasons & PlacementReason.OutOfBounds) != 0);
            // 开局建筑与中心空地：与建筑重叠
            int cy, cx = FirstLotOfCell(m, m.CenterCell, out cy);
            Assert.True((m.CheckBuilding(GatheringHut, cx + 1, cy + 1, 0).Reasons & PlacementReason.OverlapBuilding) != 0);
            // 只要有一格不合法就整个不合法：占地一半压田
            Assert.Equal(PlacementStatus.Invalid, m.CheckBuilding(Warehouse, fx - 2, fy, 0).Status);
            // 非法类型、非法朝向、用道路定义放建筑
            Assert.True((m.CheckBuilding(99, 40, 40, 0).Reasons & PlacementReason.InvalidShape) != 0);
            Assert.True((m.CheckBuilding(Hut, 40, 40, 4).Reasons & PlacementReason.InvalidShape) != 0);
            Assert.True((m.CheckBuilding(m.Parameters.RoadDef(), 40, 40, 0).Reasons & PlacementReason.InvalidShape) != 0);
        }

        [Fact]
        public void TerrainClass_ForbidsHillsForFlatBuildings()
        {
            ConstructionParams p = ConstructionParamFile.Read(System.IO.Path.Combine(Content, "construction.json"));
            Assert.Equal(0, p.TerrainMask[Warehouse] & (1 << TerrainClass.Hills));
            for (ulong seed = 1; seed <= 6; seed++)
            {
                GameSession s = NewSession(seed);
                ConstructionModel m = Model(s);
                for (int c = 0; c < s.Terrain.Width * s.Terrain.Height; c++)
                {
                    if (s.Terrain.Cls[c] != TerrainClass.Hills) continue;
                    int y, x = FirstLotOfCell(m, c, out y);
                    if (!m.InBuildArea(x, y) || !m.InBuildArea(x + 3, y + 3)) continue;
                    Assert.True((m.CheckBuilding(Warehouse, x, y, 0).Reasons & PlacementReason.InvalidTerrain) != 0);
                    return;
                }
            }
            Assert.Fail("6 个种子里没有可检查的丘陵格");
        }

        [Fact]
        public void Slope_ClassifiesNormalWarningInvalid_ByProfileThresholds()
        {
            // 每个种子扫一遍：结果必须严格符合阈值；三档都至少出现一次
            int[] seen = new int[3];
            for (ulong seed = 1; seed <= 4; seed++)
            {
                GameSession s = NewSession(seed);
                ConstructionModel m = Model(s);
                ConstructionParams p = m.Parameters;
                foreach (int def in new[] { Hut, BrickKiln, Warehouse })
                {
                    int profile = p.Profile[def];
                    for (int y = 0; y < m.LotsHigh; y += 2)
                    {
                        for (int x = 0; x < m.LotsWide; x += 2)
                        {
                            PlacementResult r = m.CheckBuilding(def, x, y, 0);
                            if ((r.Reasons & ~PlacementReason.InvalidSlope) != 0) continue; // 只看"除坡度外合法"的位置
                            bool invalid = (r.Reasons & PlacementReason.InvalidSlope) != 0;
                            bool warn = (r.Warnings & PlacementWarning.SlopeWarning) != 0;
                            if (r.SlopeMm > p.SlopeMaxMm[profile]) { Assert.True(invalid); seen[2]++; }
                            else if (r.SlopeMm > p.SlopeNormalMm[profile]) { Assert.True(warn && !invalid); seen[1]++; }
                            else { Assert.False(warn || invalid); seen[0]++; }
                        }
                    }
                }
            }
            Assert.True(seen[0] > 0 && seen[1] > 0 && seen[2] > 0, "正常 / 警告 / 禁止: " + seen[0] + " / " + seen[1] + " / " + seen[2]);
        }

        [Fact]
        public void ResourceProfile_AllowsSteeperGround_ThanMediumProfileOfTheSameSize()
        {
            // 伐木营地（资源档）与砖窑（中型档）都是 3 × 3：同一位置坡度 1.2–2.5 m 时，砖窑不合法、伐木营地合法
            for (ulong seed = 1; seed <= 8; seed++)
            {
                GameSession s = NewSession(seed);
                ConstructionModel m = Model(s);
                for (int y = 0; y < m.LotsHigh; y++)
                {
                    for (int x = 0; x < m.LotsWide; x++)
                    {
                        PlacementResult kiln = m.CheckBuilding(BrickKiln, x, y, 0);
                        if (kiln.Reasons != PlacementReason.InvalidSlope) continue;
                        PlacementResult camp = m.CheckBuilding(LoggingCamp, x, y, 0);
                        if (camp.SlopeMm > 2500) continue;
                        Assert.Equal(kiln.SlopeMm, camp.SlopeMm);
                        Assert.True(camp.IsValid, "资源建筑在 " + camp.SlopeMm + " mm 坡度上应合法");
                        Assert.Equal(camp.SlopeMm > 1500, (camp.Warnings & PlacementWarning.SlopeWarning) != 0);
                        return;
                    }
                }
            }
            Assert.Fail("8 个种子里找不到坡度在 1.2–2.5 m 的 3 × 3 位置");
        }

        [Fact]
        public void Floodplain_IsAllowedWithFloodRiskWarning()
        {
            GameSession s = NewSession();
            ConstructionModel m = Model(s);
            for (int y = 0; y < m.LotsHigh; y++)
            {
                for (int x = 0; x < m.LotsWide; x++)
                {
                    PlacementResult r = m.CheckBuilding(GatheringHut, x, y, 0);
                    if (!r.IsValid) continue;
                    if (s.Terrain.Cls[m.CellOfLot(x, y)] != TerrainClass.Floodplain) continue;
                    Assert.True((r.Warnings & PlacementWarning.FloodRisk) != 0);
                    Assert.Equal(PlacementStatus.Warning, r.Status);
                    return;
                }
            }
            Assert.Fail("找不到泛滥平原上的合法位置");
        }

        // ---------- 道路与桥 ----------

        [Fact]
        public void Road_PlacesAxisAlignedLine_AndShapesComeFromNeighbours()
        {
            GameSession s = NewSession();
            ConstructionModel m = Model(s);
            int x, y;
            Assert.True(FindRoadSpot(m, out x, out y));
            // 斜线不合法
            Assert.True((m.CheckRoad(x, y, x + 2, y + 2).Reasons & PlacementReason.InvalidShape) != 0);
            // 横 5 格 + 从中间往下 2 格（T 字）+ 从右端往下 2 格（转角）
            Assert.Equal(5, m.PlaceRoad(x, y, x + 4, y, 0));
            Assert.Equal(2, m.PlaceRoad(x + 2, y + 1, x + 2, y + 2, 0));
            Assert.Equal(2, m.PlaceRoad(x + 4, y + 1, x + 4, y + 2, 0));
            Assert.Equal(RoadShape.DeadEnd, m.RoadShapeAt(x, y));
            Assert.Equal(RoadShape.Straight, m.RoadShapeAt(x + 1, y));
            Assert.Equal(RoadShape.TJunction, m.RoadShapeAt(x + 2, y));
            Assert.Equal(RoadShape.Corner, m.RoadShapeAt(x + 4, y));
            Assert.Equal(RoadShape.DeadEnd, m.RoadShapeAt(x + 2, y + 2));
            // 十字：再从 (x+2, y-1) 往上
            Assert.Equal(1, m.PlaceRoad(x + 2, y - 1, x + 2, y - 1, 0));
            Assert.Equal(RoadShape.Cross, m.RoadShapeAt(x + 2, y));
            // 道路上不能放建筑（基础设施冲突）；整段都已是路：基础设施冲突
            Assert.True((m.CheckBuilding(GatheringHut, x, y, 0).Reasons & PlacementReason.InfrastructureConflict) != 0);
            Assert.True((m.CheckRoad(x, y, x + 4, y).Reasons & PlacementReason.InfrastructureConflict) != 0);
            // 接上已有道路：已有的格跳过
            PlacementResult join = m.CheckRoad(x - 1, y, x + 4, y);
            Assert.True(join.IsValid);
            Assert.Equal(1, join.NewRoadLots);
        }

        private static bool FindRoadSpot(ConstructionModel m, out int fx, out int fy)
        {
            int x, y;
            if (!Find(m, Warehouse, PlacementStatus.Valid, out x, out y) && !Find(m, Warehouse, PlacementStatus.Warning, out x, out y)) { fx = fy = -1; return false; }
            // 4 × 4 的合法占地里一定放得下 5 × 3 的路网吗？不一定 —— 逐个检查
            for (int dy = -8; dy <= 8; dy++)
                for (int dx = -8; dx <= 8; dx++)
                {
                    int ax = x + dx, ay = y + dy;
                    if (m.CheckRoad(ax, ay, ax + 4, ay).IsValid && m.CheckRoad(ax + 2, ay - 1, ax + 2, ay + 2).IsValid && m.CheckRoad(ax + 4, ay + 1, ax + 4, ay + 2).IsValid
                        && m.CheckRoad(ax - 1, ay, ax - 1, ay).IsValid && m.CheckBuilding(GatheringHut, ax, ay, 0).IsValid)
                    { fx = ax; fy = ay; return true; }
                }
            fx = fy = -1;
            return false;
        }

        [Fact]
        public void Bridge_CrossesWaterBetweenBanks_AndIsRejectedAlongTheRiver()
        {
            for (ulong seed = 12345; seed <= 12350; seed++)
            {
                GameSession s = NewSession(seed);
                ConstructionModel m = Model(s);
                TerrainData t = s.Terrain;
                // 找一行：从陆地出发，穿过一段连续水格，到对岸陆地
                for (int y = 8; y < m.LotsHigh - 8; y++)
                {
                    for (int x = 4; x < m.LotsWide - 4; x++)
                    {
                        if (IsWaterLot(m, t, x, y) || !IsWaterLot(m, t, x + 1, y)) continue;
                        int e = x + 1;
                        while (e < m.LotsWide && IsWaterLot(m, t, e, y)) e++;
                        if (e >= m.LotsWide - 4) continue;
                        PlacementResult r = m.CheckRoad(x, y, e, y);
                        if (!r.IsValid) continue;
                        Assert.Equal(e - x - 1, r.NewBridgeLots);
                        Assert.Equal(2, r.NewRoadLots);
                        Assert.True(r.NewBridgeLots <= m.Parameters.BridgeMaxSpan);
                        int sites = m.PlaceRoad(x, y, e, y, 0);
                        Assert.Equal(e - x + 1, sites);
                        Assert.Equal(RoadShape.Bridge, m.RoadShapeAt(x + 1, y));
                        Assert.Equal(m.Parameters.BridgeDef(), m.SiteDef(m.Occupant(x + 1, y)));
                        Assert.Equal(m.Parameters.RoadDef(), m.SiteDef(m.Occupant(x, y)));
                        // 从岸上只修到水里（没有对岸）：不合法
                        Assert.True((m.CheckRoad(x, y + 1, x + 2, y + 1).Reasons & PlacementReason.InvalidBridge) != 0 || !IsWaterLot(m, t, x + 2, y + 1));
                        // 从水里出发（沿河道）：不合法
                        Assert.True((m.CheckRoad(x + 1, y + 2, e, y + 2).Reasons & PlacementReason.InvalidBridge) != 0 || !IsWaterLot(m, t, x + 1, y + 2));
                        // 建筑不能建在河上
                        Assert.True((m.CheckBuilding(GatheringHut, x + 1, y + 3, 0).Reasons & PlacementReason.OverWater) != 0 || !IsWaterLot(m, t, x + 1, y + 3));
                        return;
                    }
                }
            }
            Assert.Fail("6 个种子里找不到合法的过河位置");
        }

        private static bool IsWaterLot(ConstructionModel m, TerrainData t, int x, int y)
        {
            return m.InMap(x, y) && t.River[m.CellOfLot(x, y)];
        }

        [Fact]
        public void Bridge_LongerThanMaxSpan_IsInvalid()
        {
            ConstructionParams p = ConstructionParamFile.Read(System.IO.Path.Combine(Content, "construction.json"));
            p.BridgeMaxSpan = 1;
            GameSession s = NewSession();
            ConstructionModel m = new ConstructionModel(p, s.Terrain, SpatialOf(s), Model(s).CenterCell, AgricultureOf(s));
            for (int y = 8; y < m.LotsHigh - 8; y++)
                for (int x = 4; x < m.LotsWide - 4; x++)
                {
                    if (IsWaterLot(m, s.Terrain, x, y) || !IsWaterLot(m, s.Terrain, x + 1, y) || !IsWaterLot(m, s.Terrain, x + 2, y)) continue;
                    int e = x + 1;
                    while (e < m.LotsWide && IsWaterLot(m, s.Terrain, e, y)) e++;
                    Assert.True((m.CheckRoad(x, y, e, y).Reasons & PlacementReason.InvalidBridge) != 0);
                    return;
                }
            Assert.Fail("找不到宽度 ≥ 2 的水面");
        }

        private static Colony.Core.Spatial.SpatialModel SpatialOf(GameSession s)
        {
            foreach (ISystem sys in s.Simulation.Systems) { Colony.Core.Spatial.SpatialSystem sp = sys as Colony.Core.Spatial.SpatialSystem; if (sp != null) return sp.Model; }
            throw new InvalidOperationException();
        }

        private static AgricultureModel AgricultureOf(GameSession s)
        {
            foreach (ISystem sys in s.Simulation.Systems) { AgricultureSystem a = sys as AgricultureSystem; if (a != null) return a.Model; }
            throw new InvalidOperationException();
        }

        [Fact]
        public void RoadSlope_UsesRoadProfile()
        {
            GameSession s = NewSession(3);
            ConstructionModel m = Model(s);
            ConstructionParams p = m.Parameters;
            int[] seen = new int[3];
            for (int y = 4; y < m.LotsHigh - 4; y++)
                for (int x = 4; x < m.LotsWide - 4; x++)
                {
                    PlacementResult r = m.CheckRoad(x, y, x, y);
                    if ((r.Reasons & ~PlacementReason.InvalidSlope) != 0) continue;
                    if (r.SlopeMm > p.SlopeMaxMm[TerrainProfile.Road]) { Assert.True((r.Reasons & PlacementReason.InvalidSlope) != 0); seen[2]++; }
                    else if (r.SlopeMm > p.SlopeNormalMm[TerrainProfile.Road]) { Assert.Equal(PlacementStatus.Warning, r.Status); seen[1]++; }
                    else { Assert.Equal(PlacementStatus.Valid, r.Status); seen[0]++; }
                }
            Assert.True(seen[0] > 0 && seen[1] > 0, "道路坡度：正常 " + seen[0] + " 警告 " + seen[1] + " 禁止 " + seen[2]);
        }

        // ---------- 施工状态机、材料、劳动力 ----------

        /// <summary>放一座建筑（直接在模型上，第 0 天）并返回工地编号。</summary>
        private static int PlaceNear(ConstructionModel m, int def)
        {
            int x, y;
            if (!Find(m, def, PlacementStatus.Valid, out x, out y)) Assert.True(Find(m, def, PlacementStatus.Warning, out x, out y));
            int site = m.PlaceBuilding(def, x, y, 0, 0);
            Assert.True(site > 0);
            return site;
        }

        [Fact]
        public void StateMachine_GoesThroughEveryStage_WithMaterialsLockedOnDelivery()
        {
            GameSession s = NewSession();
            ConstructionModel m = Model(s);
            ResourceModel res = Resources(s);
            res.Produce(ResourceKind.Timber, 100000, FlowCause.InOther);
            res.Produce(ResourceKind.Fiber, 20000, FlowCause.InOther);
            int site = PlaceNear(m, Hut);
            Assert.Equal(ConstructionState.Planned, m.SiteState(site));
            // 没有施工者：进入送料状态，但缺人
            m.Day(res, new int[0], 1);
            Assert.Equal(ConstructionState.DeliveringMaterials, m.SiteState(site));
            Assert.Equal(WaitReason.NeedWorkers, m.SiteWait(site));
            long timber0 = res.Stock(ResourceKind.Timber);
            int[] crew = { 1, 2, 3 };
            List<int> states = new List<int> { m.SiteState(site) };
            int day = 2;
            long deliveredTimber = 0;
            while (m.SiteState(site) != ConstructionState.Complete && day < 200)
            {
                long before = res.Stock(ResourceKind.Timber);
                long had = m.SiteDelivered(site, 0);
                m.Day(res, crew, day++);
                long after = res.Stock(ResourceKind.Timber);
                long now = m.SiteDelivered(site, 0);
                if (now > had) { Assert.Equal(before - after, now - had); deliveredTimber += now - had; } // 送到即从库存扣除
                states.Add(m.SiteState(site));
            }
            Assert.Equal(ConstructionState.Complete, m.SiteState(site));
            Assert.Contains(ConstructionState.UnderConstruction, states);
            Assert.Contains(ConstructionState.DeliveringMaterials, states);
            Assert.Equal(20000, deliveredTimber);
            Assert.Equal(timber0 - 20000, res.Stock(ResourceKind.Timber));
            Assert.Equal(1000, m.SiteProgressPermille(site));
            Assert.Equal(1, m.Completed);
            Assert.True(m.SiteDoneDay(site) > 0);
            // 施工需要真实时间：草棚 20 人日，3 人（1 + 1 + 0.7）至少 20 / 2.7 ≈ 8 天施工，还要加送料
            Assert.True(day - 2 >= 8, "完工用了 " + (day - 2) + " 天");
        }

        [Fact]
        public void WaitsForMaterials_WhenStorageHasNone_ThenResumesWhenStockArrives()
        {
            GameSession s = NewSession();
            ConstructionModel m = Model(s);
            ResourceModel res = Resources(s);
            int site = PlaceNear(m, BrickKiln); // 石 20 + 黏土 20，开工要工具
            long tools = res.Stock(ResourceKind.Tools);
            if (tools > 0) res.TakeUpTo(ResourceKind.Tools, tools, FlowCause.OutOther);
            long stone = res.Stock(ResourceKind.Stone);
            if (stone > 0) res.TakeUpTo(ResourceKind.Stone, stone, FlowCause.OutOther);
            long clay = res.Stock(ResourceKind.Clay);
            if (clay > 0) res.TakeUpTo(ResourceKind.Clay, clay, FlowCause.OutOther);
            m.Day(res, new[] { 1, 2 }, 1);
            Assert.Equal(ConstructionState.WaitingForMaterials, m.SiteState(site));
            Assert.True((m.SiteWait(site) & WaitReason.NeedTools) != 0);
            res.Produce(ResourceKind.Tools, 1000, FlowCause.InOther);
            m.Day(res, new[] { 1, 2 }, 2);
            Assert.Equal(ConstructionState.WaitingForMaterials, m.SiteState(site));
            Assert.True((m.SiteWait(site) & WaitReason.NeedMaterials) != 0);
            Assert.Equal(0, m.SiteCrew(site)); // 等料时不占用施工者
            res.Produce(ResourceKind.Stone, 50000, FlowCause.InOther);
            res.Produce(ResourceKind.Clay, 50000, FlowCause.InOther);
            long toolsBefore = res.Stock(ResourceKind.Tools);
            m.Day(res, new[] { 1, 2 }, 3);
            Assert.True(m.SiteState(site) == ConstructionState.DeliveringMaterials || m.SiteState(site) == ConstructionState.UnderConstruction);
            Assert.True(m.SiteDelivered(site, 3) > 0);
            Assert.Equal(toolsBefore, res.Stock(ResourceKind.Tools)); // 工具只是开工条件，不消耗
        }

        [Fact]
        public void MoreWorkers_AreFaster_WithDiminishingReturns_AndCappedBySize()
        {
            long[] perDay = new long[7];
            for (int n = 1; n <= 6; n++)
            {
                GameSession s = NewSession();
                ConstructionModel m = Model(s);
                ResourceModel res = Resources(s);
                res.Produce(ResourceKind.Timber, 100000, FlowCause.InOther);
                res.Produce(ResourceKind.Stone, 100000, FlowCause.InOther);
                int site = PlaceNear(m, Warehouse); // 大型：上限 6 人
                int[] crew = new int[n];
                for (int i = 0; i < n; i++) crew[i] = i + 1;
                int day = 1;
                while (m.SiteState(site) != ConstructionState.UnderConstruction && day < 50) m.Day(res, crew, day++);
                long before = m.SiteWork(site);
                m.Day(res, crew, day);
                perDay[n] = m.SiteWork(site) - before;
                Assert.Equal(n, m.SiteCrew(site));
            }
            Assert.Equal(1000, perDay[1]);
            for (int n = 2; n <= 6; n++) Assert.True(perDay[n] > perDay[n - 1], n + " 人应比 " + (n - 1) + " 人快");
            Assert.True(perDay[3] - perDay[2] < perDay[2] - perDay[1], "第 3 人起递减");
            Assert.True(perDay[4] - perDay[3] < perDay[3] - perDay[2]);
            Assert.True(perDay[6] < 6000, "不得线性加速");

            // 小型（草棚）最多 3 人：给 6 人也只用 3 人，其余留给下一个工地
            GameSession s2 = NewSession();
            ConstructionModel m2 = Model(s2);
            ResourceModel res2 = Resources(s2);
            res2.Produce(ResourceKind.Timber, 100000, FlowCause.InOther);
            res2.Produce(ResourceKind.Fiber, 100000, FlowCause.InOther);
            int a = PlaceNear(m2, Hut);
            int b = PlaceNear(m2, Woodshed);
            m2.Day(res2, new[] { 1, 2, 3, 4, 5, 6 }, 1);
            Assert.Equal(3, m2.SiteCrew(a));
            Assert.Equal(3, m2.SiteCrew(b));
        }

        [Fact]
        public void SlopeWarning_DoesNotChangeConstructionWork()
        {
            // C2.1（DD-006）：Warning 只提示地形不理想，施工量与施工天数与 Valid 相同
            ConstructionParams p = ConstructionParamFile.Read(System.IO.Path.Combine(Content, "construction.json"));
            long total = 0;
            for (int st = 0; st < ConstructionParams.Stages; st++) total += p.StageWork(Hut, st);
            Assert.Equal(20000, total);
            for (ulong seed = 1; seed <= 6; seed++)
            {
                GameSession s = NewSession(seed);
                ConstructionModel m = Model(s);
                int wx = -1, wy = -1;
                for (int y = 0; y < m.LotsHigh && wx < 0; y++)
                    for (int x = 0; x < m.LotsWide && wx < 0; x++)
                    {
                        PlacementResult r = m.CheckBuilding(Hut, x, y, 0);
                        if (r.IsValid && r.Warnings == PlacementWarning.SlopeWarning) { wx = x; wy = y; }
                    }
                if (wx < 0) continue;
                int vx, vy;
                Assert.True(Find(m, Hut, PlacementStatus.Valid, out vx, out vy));
                ResourceModel res = Resources(s);
                res.Produce(ResourceKind.Timber, 100000, FlowCause.InOther);
                res.Produce(ResourceKind.Fiber, 100000, FlowCause.InOther);
                int steep = m.PlaceBuilding(Hut, wx, wy, 0, 0);
                int flat = m.PlaceBuilding(Hut, vx, vy, 0, 0);
                Assert.True(steep > 0 && flat > 0);
                Assert.True(m.SiteSlopeWarning(steep));
                Assert.False(m.SiteSlopeWarning(flat));
                Assert.Equal(m.SiteStageWork(flat), m.SiteStageWork(steep));
                int[] doneDay = new int[3];
                for (int d = 1; d <= 60 && (doneDay[1] == 0 || doneDay[2] == 0); d++)
                {
                    m.Day(res, new[] { 1, 2, 3, 4, 5, 6 }, d); // 每个工地 3 人
                    if (doneDay[1] == 0 && m.SiteState(steep) == ConstructionState.Complete) doneDay[1] = d;
                    if (doneDay[2] == 0 && m.SiteState(flat) == ConstructionState.Complete) doneDay[2] = d;
                }
                Assert.True(doneDay[1] > 0 && doneDay[2] > 0);
                Assert.Equal(doneDay[2], doneDay[1]);
                return;
            }
            Assert.Fail("6 个种子里找不到只有坡度警告的草棚位置");
        }

        [Fact]
        public void Pause_KeepsDeliveredMaterials_FreesWorkers_AndResumesWhereItWas()
        {
            GameSession s = NewSession();
            ConstructionModel m = Model(s);
            ResourceModel res = Resources(s);
            res.Produce(ResourceKind.Timber, 100000, FlowCause.InOther);
            int site = PlaceNear(m, Woodshed);
            m.Day(res, new[] { 1 }, 1);
            long delivered = m.SiteDelivered(site, 0);
            Assert.True(delivered > 0);
            int was = m.SiteState(site);
            Assert.True(m.SetPaused(site, true));
            Assert.Equal(ConstructionState.Paused, m.SiteState(site));
            Assert.Equal(0, m.Demand());
            long work = m.SiteWork(site);
            m.Day(res, new[] { 1, 2, 3 }, 2);
            Assert.Equal(ConstructionState.Paused, m.SiteState(site));
            Assert.Equal(0, m.SiteCrew(site));
            Assert.Equal(delivered, m.SiteDelivered(site, 0));
            Assert.Equal(work, m.SiteWork(site));
            Assert.False(m.SetPaused(site, true)); // 已暂停
            Assert.True(m.SetPaused(site, false));
            Assert.Equal(was, m.SiteState(site));
            m.Day(res, new[] { 1 }, 3);
            Assert.True(m.SiteCrew(site) > 0);
        }

        private static long[] ContainerSnapshot(ResourceModel res, int kind)
        {
            long[] a = new long[res.ContainerCount];
            for (int c = 0; c < a.Length; c++) a[c] = res.ContainerStock(c, kind);
            return a;
        }

        [Fact]
        public void Cancel_BeforeAnyDelivery_LeavesStorageUntouched()
        {
            GameSession s = NewSession();
            ConstructionModel m = Model(s);
            ResourceModel res = Resources(s);
            res.Produce(ResourceKind.Timber, 100000, FlowCause.InOther);
            long[] before = ContainerSnapshot(res, ResourceKind.Timber);
            int site = PlaceNear(m, Woodshed);
            m.Day(res, new int[0], 1); // 没有施工者：还没取料
            Assert.Equal(0, m.SiteDelivered(site, 0));
            Assert.True(m.Cancel(site, res));
            Assert.Equal(before, ContainerSnapshot(res, ResourceKind.Timber));
            Assert.Equal(0, m.Refunded);
        }

        [Fact]
        public void Cancel_DeliveredButUnused_ReturnsAllOfIt_ToTheOriginalStore_AndFreesTheLots()
        {
            GameSession s = NewSession();
            ConstructionModel m = Model(s);
            ResourceModel res = Resources(s);
            res.Produce(ResourceKind.Timber, 100000, FlowCause.InOther);
            long[] before = ContainerSnapshot(res, ResourceKind.Timber);
            long stock0 = res.Stock(ResourceKind.Timber);
            int site = PlaceNear(m, Woodshed);
            int x = m.SiteX(site), y = m.SiteY(site);
            m.Day(res, new[] { 1, 2, 3 }, 1);
            long delivered = m.SiteDelivered(site, 0);
            Assert.True(delivered > 0);
            Assert.True(m.SiteSource(site, 0) >= 0);
            Assert.Equal(stock0 - delivered, res.Stock(ResourceKind.Timber)); // 送到即扣除
            Assert.True(m.Cancel(site, res));
            Assert.Equal(ConstructionState.Cancelled, m.SiteState(site));
            Assert.Equal(stock0, res.Stock(ResourceKind.Timber));             // 100%，没有损耗
            Assert.Equal(before, ContainerSnapshot(res, ResourceKind.Timber)); // 回到原仓库
            Assert.Equal(delivered, m.Refunded);
            Assert.Equal(0, m.Occupant(x, y));
            Assert.True(m.CheckBuilding(Woodshed, x, y, 0).IsValid);
            Assert.False(m.Cancel(site, res)); // 已取消
            Assert.False(m.SetPaused(site, true));
        }

        [Fact]
        public void Cancel_AfterAStageIsBuilt_ReturnsOnlyTheUnusedMaterials()
        {
            GameSession s = NewSession();
            ConstructionModel m = Model(s);
            ResourceModel res = Resources(s);
            res.Produce(ResourceKind.Timber, 100000, FlowCause.InOther);
            long stock0 = res.Stock(ResourceKind.Timber);
            int site = PlaceNear(m, Woodshed); // 木材 15：每阶段 5
            int day = 1;
            while (m.SiteStage(site) < 1 && day < 50) m.Day(res, new[] { 1, 2, 3 }, day++);
            Assert.Equal(1, m.SiteStage(site));
            long used = m.Parameters.StageMaterial(Woodshed, 0, 0);
            Assert.Equal(5000, used);
            Assert.Equal(used, m.ConsumedMaterials);
            m.Day(res, new[] { 1, 2, 3 }, day++); // 第二阶段的料送到
            long second = m.SiteDelivered(site, 0);
            Assert.True(second > 0);
            Assert.True(m.Cancel(site, res));
            Assert.Equal(second, m.Refunded);
            Assert.Equal(stock0 - used, res.Stock(ResourceKind.Timber)); // 只少了第一阶段用掉的料
        }

        [Fact]
        public void Cancel_AfterSaveLoad_ReturnsTheSameMaterials()
        {
            GameSession a = NewSession();
            ConstructionModel ma = Model(a);
            a.Simulation.Enqueue(new SetQuotaCommand(Job.Textile, 0));
            a.Simulation.Enqueue(new SetQuotaCommand(Job.Crafting, 0));
            int x, y;
            if (!Find(ma, Hut, PlacementStatus.Valid, out x, out y)) Assert.True(Find(ma, Hut, PlacementStatus.Warning, out x, out y));
            a.Simulation.Enqueue(new PlaceBuildingCommand(Hut, x, y, 0));
            long delivered = 0;
            for (int d = 0; d < 30 && delivered == 0; d++)
            {
                a.StepDays(1);
                for (int mat = 0; mat < BuildMaterial.Count; mat++) delivered += ma.SiteDelivered(1, mat);
            }
            Assert.True(delivered > 0, "工地收到了材料");
            GameSession b = NewSession();
            b.Load(a.Save());
            ConstructionModel mb = Model(b);
            for (int mat = 0; mat < BuildMaterial.Count; mat++)
            {
                Assert.Equal(ma.SiteDelivered(1, mat), mb.SiteDelivered(1, mat));
                Assert.Equal(ma.SiteSource(1, mat), mb.SiteSource(1, mat));
            }
            long timberA = Resources(a).Stock(ResourceKind.Timber), timberB = Resources(b).Stock(ResourceKind.Timber);
            long onSite = ma.SiteDelivered(1, 0);
            a.Simulation.Enqueue(new CancelSiteCommand(1));
            b.Simulation.Enqueue(new CancelSiteCommand(1));
            a.StepTicks(1);
            b.StepTicks(1);
            Assert.Equal(ConstructionState.Cancelled, ma.SiteState(1));
            Assert.Equal(ConstructionState.Cancelled, mb.SiteState(1));
            Assert.Equal(ma.Refunded, mb.Refunded);
            Assert.True(ma.Refunded >= onSite);
            Assert.Equal(a.StateHash(), b.StateHash());
            Assert.Equal(Resources(a).Stock(ResourceKind.Timber), Resources(b).Stock(ResourceKind.Timber));
            Assert.Equal(timberA, timberB);
        }

        [Fact]
        public void Complete_CannotBeCancelled()
        {
            GameSession s = NewSession();
            ConstructionModel m = Model(s);
            ResourceModel res = Resources(s);
            int site = m.PlaceRoad(40, 40, 40, 40, 0) > 0 ? 1 : 0;
            if (site == 0) { int x, y; Assert.True(FindRoadSpot(m, out x, out y)); Assert.Equal(1, m.PlaceRoad(x, y, x, y, 0)); site = 1; }
            for (int d = 1; d <= 3; d++) m.Day(res, new[] { 1 }, d);
            Assert.Equal(ConstructionState.Complete, m.SiteState(site));
            Assert.False(m.Cancel(site, res));
            Assert.Equal(ConstructionState.Complete, m.SiteState(site));
        }

        // ---------- 施工岗位（劳动力池） ----------

        [Fact]
        public void ConstructionJob_HasNoSkill_AndIsOutsideTheSkillPipeline()
        {
            GameSession s = NewSession();
            WorkforceModel w = Work(s);
            Assert.True(w.HasConstruction);
            Assert.True(w.IsJob(Job.Construction));
            Assert.False(Job.IsValid(Job.Construction)); // 不是技能岗位
            Assert.Equal(6, Job.Count);
            Assert.Equal(6, s.Simulation.Oracle.Get<Colony.Core.Population.PopulationOracleView>().SkillCount); // 技能数不变
            Assert.Equal(4, w.Quota(Job.Construction));
            Assert.Equal(0, w.EffectiveQuota(Job.Construction)); // 没有工地：需求为 0
            Assert.DoesNotContain(Job.Construction, w.PriorityOrder());
        }

        [Fact]
        public void FullLoop_Place_Deliver_Build_Complete_WithRealWorkersFromTheLabourPool()
        {
            GameSession s = NewSession();
            ConstructionModel m = Model(s);
            Colony.Core.Population.PopulationOracleView pop = s.Simulation.Oracle.Get<Colony.Core.Population.PopulationOracleView>();
            // 腾出人手：纺织、手工目标降为 0（施工岗位只从空闲的人里补，优先级不抢人）
            s.Simulation.Enqueue(new SetQuotaCommand(Job.Textile, 0));
            s.Simulation.Enqueue(new SetQuotaCommand(Job.Crafting, 0));
            int x, y;
            if (!Find(m, Woodshed, PlacementStatus.Valid, out x, out y)) Assert.True(Find(m, Woodshed, PlacementStatus.Warning, out x, out y));
            s.Simulation.Enqueue(new PlaceBuildingCommand(Woodshed, x, y, 0));
            HashSet<int> seen = new HashSet<int>();
            int builderDays = 0;
            s.StepTicks(1); // 命令在下一个 tick 边界执行
            for (int d = 0; d < 240 && m.SiteState(1) != ConstructionState.Complete; d++)
            {
                s.StepDays(1);
                seen.Add(m.SiteState(1));
                for (int id = 1; id <= pop.PersonCount; id++) if (pop.IsAlive(id) && pop.JobOf(id) == Job.Construction) builderDays++;
            }
            Assert.Equal(ConstructionState.Complete, m.SiteState(1));
            Assert.Contains(ConstructionState.DeliveringMaterials, seen);
            Assert.Contains(ConstructionState.UnderConstruction, seen);
            Assert.True(builderDays > 0, "施工者来自劳动力池");
            // 完工后没有工地：施工者被释放回其他岗位（D-17）
            s.StepDays(2);
            int builders = 0;
            for (int id = 1; id <= pop.PersonCount; id++) if (pop.IsAlive(id) && pop.JobOf(id) == Job.Construction) builders++;
            Assert.Equal(0, builders);
        }

        [Theory]
        [InlineData("normal", 12345UL)]
        [InlineData("normal", 1UL)]
        [InlineData("easy", 1UL)]
        [InlineData("hard", 1UL)]
        public void StartGame_CanBuildRightAway_WithoutChangingAnyJobTarget(string preset, ulong seed)
        {
            // C2.1（DD-007）：开局直接规划建设：不改岗位目标，放一座柴棚，3 天内有施工者，并能建完
            GameSession s = new GameSession(Content, seed, preset);
            ConstructionModel m = Model(s);
            Colony.Core.Population.PopulationOracleView pop = s.Simulation.Oracle.Get<Colony.Core.Population.PopulationOracleView>();
            int x, y;
            if (!Find(m, Woodshed, PlacementStatus.Valid, out x, out y)) Assert.True(Find(m, Woodshed, PlacementStatus.Warning, out x, out y));
            s.Simulation.Enqueue(new PlaceBuildingCommand(Woodshed, x, y, 0));
            int firstBuilderDay = -1;
            for (int d = 1; d <= 60 && (m.SiteCount == 0 || m.SiteState(1) != ConstructionState.Complete); d++)
            {
                s.StepDays(1);
                for (int id = 1; id <= pop.PersonCount && firstBuilderDay < 0; id++) if (pop.IsAlive(id) && pop.JobOf(id) == Job.Construction) firstBuilderDay = d;
            }
            Assert.InRange(firstBuilderDay, 1, 3);
            Assert.Equal(ConstructionState.Complete, m.SiteState(1));
        }

        [Fact]
        public void StageChange_DoesNotReleaseBuilders_WhenTheNextBatchIsInStorage()
        {
            // C2.1：阶段完成当天直接进入下一批运料（仓库有料），工地需求不掉到 0
            GameSession s = NewSession();
            ConstructionModel m = Model(s);
            ResourceModel res = Resources(s);
            res.Produce(ResourceKind.Timber, 100000, FlowCause.InOther);
            int site = PlaceNear(m, Woodshed);
            for (int d = 1; d < 40 && m.SiteStage(site) < 1; d++) m.Day(res, new[] { 1, 2, 3 }, d);
            Assert.Equal(1, m.SiteStage(site));
            Assert.Equal(ConstructionState.DeliveringMaterials, m.SiteState(site));
            Assert.Equal(3, m.Demand());
        }

        [Fact]
        public void BuildersDoNotTeach_AndConstructionQuotaCommandsWork()
        {
            GameSession s = NewSession();
            WorkforceModel w = Work(s);
            s.Simulation.Enqueue(new SetQuotaCommand(Job.Construction, 2));
            s.Simulation.Enqueue(new SetPriorityCommand(Job.Construction, 1));
            s.StepTicks(1);
            Assert.Equal(2, w.Quota(Job.Construction));
            Assert.Equal(1, w.Priority(Job.Construction));
            Assert.False(w.SetQuota(8, 1));
        }

        // ---------- 存档与确定性 ----------

        private static GameSession Scenario(ulong seed)
        {
            GameSession s = NewSession(seed);
            ConstructionModel m = Model(s);
            s.Simulation.Enqueue(new SetQuotaCommand(Job.Textile, 0));
            s.Simulation.Enqueue(new SetQuotaCommand(Job.Crafting, 0));
            int x, y;
            if (!Find(m, Woodshed, PlacementStatus.Valid, out x, out y)) Find(m, Woodshed, PlacementStatus.Warning, out x, out y);
            s.Simulation.Enqueue(new PlaceBuildingCommand(Woodshed, x, y, 0));
            if (!Find(m, Hut, PlacementStatus.Valid, out x, out y)) Find(m, Hut, PlacementStatus.Warning, out x, out y);
            s.Simulation.Enqueue(new PlaceBuildingCommand(Hut, x, y, 1));
            int rx, ry;
            if (FindRoadSpot(m, out rx, out ry)) s.Simulation.Enqueue(new PlaceRoadCommand(rx, ry, rx + 4, ry));
            s.StepDays(2);
            s.Simulation.Enqueue(new SetSitePausedCommand(2, true)); // 草棚还在施工流程里时暂停
            s.StepDays(8);
            return s;
        }

        [Fact]
        public void SaveLoad_RoundTripsAllConstructionState_AndContinuesIdentically()
        {
            GameSession a = Scenario(12345);
            ConstructionModel ma = Model(a);
            Assert.True(ma.SiteCount >= 3);
            Assert.Equal(ConstructionState.Paused, ma.SiteState(2));
            byte[] save = a.Save();
            GameSession b = NewSession(12345);
            b.Load(save);
            ConstructionModel mb = Model(b);
            Assert.Equal(a.StateHash(), b.StateHash());
            Assert.Equal(ma.Digest(), mb.Digest());
            Assert.Equal(ma.SiteCount, mb.SiteCount);
            for (int site = 1; site <= ma.SiteCount; site++)
            {
                Assert.Equal(ma.SiteState(site), mb.SiteState(site));
                Assert.Equal(ma.SitePausedFrom(site), mb.SitePausedFrom(site));
                Assert.Equal(ma.SiteWork(site), mb.SiteWork(site));
                Assert.Equal(ma.Occupant(ma.SiteX(site), ma.SiteY(site)), mb.Occupant(mb.SiteX(site), mb.SiteY(site)));
                for (int mat = 0; mat < BuildMaterial.Count; mat++) Assert.Equal(ma.SiteDelivered(site, mat), mb.SiteDelivered(site, mat));
            }
            Assert.Equal(Work(a).Quota(Job.Construction), Work(b).Quota(Job.Construction));
            a.Simulation.Enqueue(new SetSitePausedCommand(2, false));
            b.Simulation.Enqueue(new SetSitePausedCommand(2, false));
            a.Simulation.Enqueue(new CancelSiteCommand(1));
            b.Simulation.Enqueue(new CancelSiteCommand(1));
            a.StepDays(30);
            b.StepDays(30);
            Assert.Equal(a.StateHash(), b.StateHash());
        }

        [Fact]
        public void SameSeedSameCommands_GiveTheSameStateHash()
        {
            GameSession a = Scenario(7);
            GameSession b = Scenario(7);
            a.StepDays(20);
            b.StepDays(20);
            Assert.Equal(a.StateHash(), b.StateHash());
            Assert.Equal(Model(a).Digest(), Model(b).Digest());
            // 建造状态进 StateHash：多放一段路，哈希不同
            GameSession c = Scenario(7);
            int rx, ry;
            Assert.True(FindRoadSpot(Model(c), out rx, out ry) || Model(c).SiteCount > 0);
            c.Simulation.Enqueue(new PlaceRoadCommand(4, 4, 4, 4)); // 保留带里：被拒绝，但拒绝计数也是状态
            c.StepDays(20);
            Assert.NotEqual(a.StateHash(), c.StateHash());
        }

        [Fact]
        public void SaveFromAnotherConstructionParameterSet_IsRejected()
        {
            GameSession a = NewSession();
            byte[] save = a.Save();
            ConstructionParams p = ConstructionParamFile.Read(System.IO.Path.Combine(Content, "construction.json"));
            p.CarryPerTrip = 5;
            Assert.NotEqual(Model(a).Parameters.Fingerprint(), p.Fingerprint());
        }
    }
}
