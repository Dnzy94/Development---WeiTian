using System.Collections.Generic;
using Colony.Core.Agriculture;
using Colony.Core.Spatial;
using Colony.Core.World;
using Colony.Runtime;
using Xunit;

namespace Colony.Tests
{
    /// <summary>
    /// C0（ADR-0045 / ADR-0046）：真实游戏链路（content）上的空间合法性与聚落农田。
    /// PM 指定的种子：1、2、3、55、12345、99999。只检查规则（合法、确定、在运转），不断言具体坐标或平衡数值。
    /// </summary>
    public class C0SpatialFarmlandTests
    {
        private static string Content { get { return RepoPaths.Combine("content"); } }

        public static IEnumerable<object[]> Seeds()
        {
            foreach (ulong s in new ulong[] { 1, 2, 3, 55, 12345, 99999 }) yield return new object[] { s };
        }

        [Theory]
        [MemberData(nameof(Seeds))]
        public void InitialBuildings_AreNotOnRiverOrFields_AndDoNotOverlap(ulong seed)
        {
            GameSession s = new GameSession(Content, seed, "normal");
            WorldView w = new WorldView(s);
            HashSet<int> fields = new HashSet<int>();
            foreach (WorldObject o in w.Objects) if (o.Kind == WorldObjectKind.Field) fields.Add(o.Cell);
            Assert.Equal(32, fields.Count);
            HashSet<int> buildings = new HashSet<int>();
            foreach (WorldObject o in w.Objects)
            {
                if (o.Kind == WorldObjectKind.Field) continue;
                Assert.True(w.TerrainClassAt(o.Cell) != TerrainClass.River, "建筑在河道上: " + o.Label);
                Assert.False(fields.Contains(o.Cell), "建筑压在农田上: " + o.Label);
                Assert.True(buildings.Add(o.Cell), "建筑重叠: " + o.Label);
            }
            // 道路：不以河道为终点（过河只在两岸都是陆地时出现，显示层画桥）；道路汇集点不在农田或河道上
            Assert.False(fields.Contains(w.CenterCell));
            Assert.True(w.TerrainClassAt(w.CenterCell) != TerrainClass.River);
            foreach (int[] road in w.Roads) Assert.True(w.TerrainClassAt(road[road.Length - 1]) != TerrainClass.River, "道路终点在河道上");
        }

        [Theory]
        [MemberData(nameof(Seeds))]
        public void Placement_IsDeterministic_AndFieldsKeepTheirSelectionRule(ulong seed)
        {
            GameSession a = new GameSession(Content, seed, "normal");
            GameSession b = new GameSession(Content, seed, "normal");
            Assert.Equal(a.StateHash(), b.StateHash());
            SpatialOracleView sa = a.Simulation.Oracle.Get<SpatialOracleView>();
            SpatialOracleView sb = b.Simulation.Oracle.Get<SpatialOracleView>();
            Assert.Equal(sa.Digest(), sb.Digest());
            AgricultureOracleView agri = a.Simulation.Oracle.Get<AgricultureOracleView>();
            for (int f = 0; f < agri.FieldCount; f++) Assert.Equal(AgricultureModel.SettlementId, agri.FieldOwner(f));
        }

        [Theory]
        [MemberData(nameof(Seeds))]
        public void Farming_StillSowsAndHarvests_WithTheSettlementPool(ulong seed)
        {
            GameSession s = new GameSession(Content, seed, "normal");
            AgricultureOracleView agri = s.Simulation.Oracle.Get<AgricultureOracleView>();
            s.StepDays(360);
            Assert.True(agri.Harvests > 0, "第一年应有收获");
            Assert.True(agri.Harvests >= agri.FieldCount / 2, "全聚落劳动池下大部分田在第一年收获");
        }
    }
}
