using System.Globalization;
using Colony.IO;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Colony.Tests
{
    /// <summary>以冻结的参考夹具为 oracle，逐字段对照 C# 水模型。夹具不得为了通过测试而修改。</summary>
    public class WaterFixtureTests
    {
        [Theory]
        [InlineData("0")]
        [InlineData("1")]
        [InlineData("13")]
        [InlineData("20261031")]
        [InlineData("18446744073709551615")]
        public void Seed_MatchesReferenceFieldByField(string seedText)
        {
            JObject hydro = FixtureData.Expected("hydro_seed" + seedText + ".json");
            JObject water = FixtureData.Expected("water_seed" + seedText + ".json");
            Assert.Equal(seedText, (string)hydro["seed"]);
            Assert.Equal(seedText, (string)water["seed"]);

            WaterRunResult run = WaterRunner.Run(ulong.Parse(seedText, CultureInfo.InvariantCulture), FixtureData.Params(), (int)hydro["years"]);
            WaterCompare.AssertMatches(hydro, water, run);
        }

        /// <summary>
        /// 巨洪（评级曲线外推）、干旱、严寒、酷热、极端倾向。每个夹具既覆盖气候参数也覆盖水位参数，
        /// 同一个覆盖集同时作用于气候与水（与参考实现的 load_params 覆盖语义一致）。
        /// </summary>
        [Theory]
        [InlineData("huge_flood")]
        [InlineData("dry_world")]
        [InlineData("cold_world")]
        [InlineData("hot_world")]
        [InlineData("extreme_tendency")]
        public void EdgeParameterSet_MatchesReferenceFieldByField(string name)
        {
            JObject fixture = FixtureData.Expected("edge_" + name + ".json");
            Assert.Equal(name, (string)fixture["name"]);

            ParamFiles files = FixtureData.Params();
            foreach (JProperty overridden in ((JObject)fixture["overrides"]).Properties())
            {
                files.SetOverride(overridden.Name, overridden.Value);
            }
            ulong seed = ulong.Parse((string)fixture["seed"], CultureInfo.InvariantCulture);
            JObject hydro = (JObject)fixture["hydro"];
            JObject water = (JObject)fixture["water"];

            WaterRunResult run = WaterRunner.Run(seed, files, (int)hydro["years"]);
            WaterCompare.AssertMatches(hydro, water, run);
        }

        [Fact]
        public void HugeFloodFixture_ReallyExercisesRatingExtrapolationAndWideInundation()
        {
            // 防止夹具「通过得毫无意义」：巨洪夹具必须真的越过评级表末端，并淹没大片地形
            JObject fixture = FixtureData.Expected("edge_huge_flood.json");
            ParamFiles files = FixtureData.Params();
            foreach (JProperty overridden in ((JObject)fixture["overrides"]).Properties())
            {
                files.SetOverride(overridden.Name, overridden.Value);
            }
            WaterRunResult run = WaterRunner.Run(20261031UL, files, 3);
            int lastTableStage = run.Params.RatingStageMm[run.Params.RatingStageMm.Length - 1];
            int top = 0;
            int widest = 0;
            for (int g = 0; g < run.Days; g++)
            {
                if (run.Stage[g] > top) top = run.Stage[g];
                if (run.Extent[g] > widest) widest = run.Extent[g];
            }
            Assert.True(top > lastTableStage, "巨洪夹具的最高水位 " + top + " 没有越过评级表末端 " + lastTableStage);
            Assert.True(widest > 300, "巨洪夹具最大淹没格数只有 " + widest);
        }

        [Fact]
        public void SeedThirteen_ContainsTheSeriousSpringFlood_ThatTheTraceDescribes()
        {
            // 第 19 年春汛：全局日 6870 到 6887 为洪水日，峰值日 6876，水位 3346 mm，淹没 311 格
            JObject hydro = FixtureData.Expected("hydro_seed13.json");
            JObject water = FixtureData.Expected("water_seed13.json");
            WaterRunResult run = WaterRunner.Run(13UL, FixtureData.Params(), (int)hydro["years"]);
            Assert.Equal(0, run.Extent[6869]);
            Assert.Equal(64, run.Extent[6870]);
            Assert.Equal(3346, run.Stage[6876]);
            Assert.Equal(311, run.Extent[6876]);
            Assert.Equal(8, run.Extent[6887]);
            Assert.Equal(0, run.Extent[6888]);
            Assert.True(run.Wet[6888] > 0, "河水回槽后应仍有残留积水");
            int days = 0;
            while (run.Wet[6888 + days] > 0) days++;
            Assert.True(days >= 3 && days <= 10, "残留积水排干用了 " + days + " 天");
        }
    }
}
