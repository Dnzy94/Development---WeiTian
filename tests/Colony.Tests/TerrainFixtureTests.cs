using System.Globalization;
using Colony.Core.World;
using Colony.IO;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Colony.Tests
{
    /// <summary>以冻结的参考夹具为 oracle，逐字段对照 C# 地形生成。夹具不得为了通过测试而修改。</summary>
    public class TerrainFixtureTests
    {
        [Theory]
        [InlineData("0")]
        [InlineData("1")]
        [InlineData("13")]
        [InlineData("20261031")]
        [InlineData("18446744073709551615")]
        public void Seed_MatchesReferenceFieldByField(string seedText)
        {
            JObject expected = FixtureData.Expected("terrain_seed" + seedText + ".json");
            Assert.Equal(seedText, (string)expected["seed"]);

            ParamFiles files = FixtureData.Params();
            WorldParams parameters = files.ToWorldParams();
            ulong seed = ulong.Parse(seedText, CultureInfo.InvariantCulture);

            TerrainData actual = TerrainGen.Generate(seed, parameters);
            TerrainCompare.AssertMatches(expected, actual, files.GetInt("water.flood.bankfull_mm"));
        }

        [Theory]
        [InlineData("river_left_edge")]
        [InlineData("river_right_edge")]
        public void EdgeTerrain_MatchesReferenceFieldByField(string name)
        {
            JObject fixture = FixtureData.Expected("edge_terrain_" + name + ".json");
            Assert.Equal(name, (string)fixture["name"]);
            JObject expected = (JObject)fixture["terrain"];

            ParamFiles files = FixtureData.Params();
            foreach (JProperty overridden in ((JObject)fixture["overrides"]).Properties())
            {
                files.SetOverride(overridden.Name, overridden.Value);
            }
            WorldParams parameters = files.ToWorldParams();
            ulong seed = ulong.Parse((string)expected["seed"], CultureInfo.InvariantCulture);

            TerrainData actual = TerrainGen.Generate(seed, parameters);
            TerrainCompare.AssertMatches(expected, actual, files.GetInt("water.flood.bankfull_mm"));
        }

        [Fact]
        public void RiverRightEdge_ReproducesTheReferenceBoundaryQuirk()
        {
            // 参考实现的边界处理：越界时只改变方向并按「回拉一格」放置，所以河道中心线可以比声明的
            // [river_x_min, river_x_max] 各多出一格（本夹具里出现 28 与 30）。这是参考行为（Model limitation），
            // C# 必须忠实复现，而不是「修正」它。
            JObject fixture = FixtureData.Expected("edge_terrain_river_right_edge.json");
            JArray xc = (JArray)fixture["terrain"]["xc"];
            bool reachedBeyond = false;
            for (int i = 0; i < xc.Count; i++)
            {
                if ((int)xc[i] > 29) reachedBeyond = true;
            }
            Assert.True(reachedBeyond, "夹具里应出现 xc = 30（参考实现的边界行为）；若没有，说明夹具被改动过");

            ParamFiles files = FixtureData.Params();
            foreach (JProperty overridden in ((JObject)fixture["overrides"]).Properties())
            {
                files.SetOverride(overridden.Name, overridden.Value);
            }
            TerrainData actual = TerrainGen.Generate(1UL, files.ToWorldParams());
            bool actualBeyond = false;
            for (int y = 0; y < actual.Height; y++)
            {
                if (actual.Xc[y] > 29) actualBeyond = true;
            }
            Assert.True(actualBeyond, "C# 地形应与参考实现一样出现 xc > river_x_max");
        }
    }
}
