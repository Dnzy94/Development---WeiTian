using System;
using System.Collections.Generic;
using Colony.Core.Agriculture;
using Colony.Core.Kernel;
using Colony.Core.Spatial;
using Colony.Core.World;
using Colony.IO;
using Colony.Runtime;
using Xunit;

namespace Colony.Tests
{
    /// <summary>U1 世界视图：只读 Core 的空间数据；同种子同世界；不改变模拟；资源名来自名称表；道路与树木摆放确定。</summary>
    public class U1WorldViewTests
    {
        private static string Content { get { return RepoPaths.Combine("content"); } }

        private static GameSession Session(ulong seed) { return new GameSession(Content, seed); }

        [Fact]
        public void SameSeed_SameWorld_AcrossSessions()
        {
            WorldView a = new WorldView(Session(GameSession.DebugSeed));
            WorldView b = new WorldView(Session(GameSession.DebugSeed));
            Assert.Equal(a.Digest(), b.Digest());
            Assert.Equal(32, a.Width);
            Assert.Equal(32, a.Height);
            Assert.Equal(50, a.CellSizeM);
        }

        [Fact]
        public void OtherSeeds_AreDeterministicToo()
        {
            for (ulong seed = 1; seed <= 3; seed++)
            {
                Assert.Equal(new WorldView(Session(seed)).Digest(), new WorldView(Session(seed)).Digest());
            }
        }

        [Fact]
        public void World_IsReadFromCore_NotInvented()
        {
            GameSession s = Session(GameSession.DebugSeed);
            WorldView w = new WorldView(s);
            TerrainData terrain = TerrainGen.Generate(GameSession.DebugSeed, ParamFiles.Read(Content).ToWorldParams());
            for (int c = 0; c < w.CellCount; c++)
            {
                Assert.Equal(terrain.Cls[c], w.TerrainClassAt(c));
                Assert.Equal(terrain.H[c], w.ElevationMmAt(c));
            }
            SpatialOracleView spatial = s.Simulation.Oracle.Get<SpatialOracleView>();
            AgricultureOracleView agri = s.Simulation.Oracle.Get<AgricultureOracleView>();
            int houses = 0, fields = 0, workplaces = 0;
            foreach (WorldObject o in w.Objects)
            {
                if (o.Kind == WorldObjectKind.House) { houses++; Assert.Equal(spatial.HomeCell(o.Id), o.Cell); }
                if (o.Kind == WorldObjectKind.Field) { fields++; Assert.Equal(agri.FieldCell(o.Id), o.Cell); }
                if (o.Kind == WorldObjectKind.Workplace) { workplaces++; Assert.Equal(spatial.WorkplaceCell(o.Id), o.Cell); }
            }
            Assert.Equal(spatial.HouseholdCount, houses);
            Assert.Equal(agri.FieldCount, fields);
            Assert.Equal(6, workplaces);
        }

        [Fact]
        public void BuildingAndRefreshingTheView_DoesNotChangeTheSimulation()
        {
            GameSession s = Session(GameSession.DebugSeed);
            ulong before = s.StateHash();
            WorldView w = new WorldView(s);
            w.Refresh();
            w.DescribeCell(0);
            foreach (WorldObject o in w.Objects) w.DescribeObject(o);
            Assert.Equal(before, s.StateHash());
            Assert.False(w.Refresh());                 // 同一个 tick 不重复读取
            s.StepDays(30);
            Assert.True(w.Refresh());
            GameSession direct = Session(GameSession.DebugSeed);
            direct.StepDays(30);
            Assert.Equal(direct.StateHash(), s.StateHash());
        }

        [Fact]
        public void ResourceNames_ComeFromTheCoreNameTable()
        {
            WorldView w = new WorldView(Session(GameSession.DebugSeed));
            HashSet<string> names = new HashSet<string>();
            for (int k = 0; k < StorageParamFile.ResourceNameCount; k++) names.Add(StorageParamFile.ResourceName(k));
            bool sawTimber = false;
            foreach (WorldObject o in w.Objects)
            {
                foreach (string r in o.Resources) Assert.Contains(r, names);
                if (o.Kind == WorldObjectKind.Workplace && o.Id == Colony.Core.Workforce.Job.Forestry)
                    sawTimber = Array.IndexOf(o.Resources, StorageParamFile.ResourceName(ResourceKind.Timber)) >= 0;
            }
            Assert.True(sawTimber, "伐木营地的产出应来自工坊配方（木材）");
        }

        [Fact]
        public void WaterHasNoTrees_ForestsHaveTrees_RoadsAreContiguous()
        {
            WorldView w = new WorldView(Session(GameSession.DebugSeed));
            int forestTrees = 0;
            for (int c = 0; c < w.CellCount; c++)
            {
                if (w.IsWater(c)) Assert.Equal(0, w.TreeCount(c));
                if (w.TerrainClassAt(c) == TerrainClass.Forest && !w.IsWater(c)) { Assert.True(w.TreeCount(c) >= 6); forestTrees += w.TreeCount(c); }
                for (int i = 0; i < w.TreeCount(c); i++)
                {
                    int x, y; w.Scatter(c, i, out x, out y);
                    Assert.InRange(x, 0, 999);
                    Assert.InRange(y, 0, 999);
                }
            }
            Assert.True(forestTrees > 0);
            Assert.True(w.Roads.Count > 0);
            foreach (int[] road in w.Roads)
            {
                Assert.Equal(w.CenterCell, road[0]);
                for (int i = 1; i < road.Length; i++)
                    Assert.Equal(1, Math.Abs(w.CellX(road[i]) - w.CellX(road[i - 1])) + Math.Abs(w.CellY(road[i]) - w.CellY(road[i - 1])));
            }
        }

        [Fact]
        public void LoadKeepsTheSameWorld()
        {
            GameSession s = Session(GameSession.DebugSeed);
            ulong world = new WorldView(s).Digest();
            s.StepDays(10);
            byte[] save = s.Save();
            s.StepDays(5);
            s.Load(save);
            Assert.Equal(world, new WorldView(s).Digest());
        }
    }
}
