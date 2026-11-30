using System.Globalization;
using Colony.Core.World;
using Colony.IO;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Colony.Tests
{
    /// <summary>以冻结的参考夹具为 oracle，逐字段对照 C# 气候。夹具不得为了通过测试而修改。</summary>
    public class ClimateFixtureTests
    {
        [Theory]
        [InlineData("0")]
        [InlineData("1")]
        [InlineData("13")]
        [InlineData("20261031")]
        [InlineData("18446744073709551615")]
        public void Seed_MatchesReferenceFieldByField(string seedText)
        {
            JObject expected = FixtureData.Expected("climate_seed" + seedText + ".json");
            Assert.Equal(seedText, (string)expected["seed"]);

            ClimateParams parameters = FixtureData.Params().ToClimateParams();
            ClimateModel model = new ClimateModel(ulong.Parse(seedText, CultureInfo.InvariantCulture), parameters);
            ClimateCompare.AssertMatches(expected, model);
        }

        /// <summary>寒冷、酷热、干旱、极端倾向，以及与气候无关的水位参数覆盖（气候必须不变）。</summary>
        [Theory]
        [InlineData("cold_world")]
        [InlineData("hot_world")]
        [InlineData("dry_world")]
        [InlineData("extreme_tendency")]
        [InlineData("huge_flood")]
        public void EdgeParameterSet_MatchesReferenceFieldByField(string name)
        {
            JObject fixture = FixtureData.Expected("edge_" + name + ".json");
            Assert.Equal(name, (string)fixture["name"]);

            ParamFiles files = FixtureData.Params();
            foreach (JProperty overridden in ((JObject)fixture["overrides"]).Properties())
            {
                files.SetOverride(overridden.Name, overridden.Value);
            }
            ClimateParams parameters = files.ToClimateParams();
            ulong seed = ulong.Parse((string)fixture["seed"], CultureInfo.InvariantCulture);

            ClimateModel model = new ClimateModel(seed, parameters);
            ClimateCompare.AssertMatches((JObject)fixture["climate"], model);
        }

        [Fact]
        public void WaterParameterOverride_DoesNotChangeClimate_AtFixtureLevelAndModelLevel()
        {
            // 夹具层面：巨洪夹具（只覆盖水位参数）的气候序列必须等于基线夹具的前 4 年
            JObject huge = FixtureData.Expected("edge_huge_flood.json");
            JObject baseline = FixtureData.Expected("climate_seed20261031.json");
            JArray hugeTemp = (JArray)huge["climate"]["temp"];
            JArray baseTemp = (JArray)baseline["temp"];
            JArray hugeRain = (JArray)huge["climate"]["rain"];
            JArray baseRain = (JArray)baseline["rain"];
            for (int g = 0; g < hugeTemp.Count; g++)
            {
                Assert.True((int)hugeTemp[g] == (int)baseTemp[g], "夹具 temp[" + g + "] 与基线不同");
                Assert.True((int)hugeRain[g] == (int)baseRain[g], "夹具 rain[" + g + "] 与基线不同");
            }

            // 模型层面：覆盖水位参数后，气候参数的指纹与气候摘要都不变
            ParamFiles files = FixtureData.Params();
            foreach (JProperty overridden in ((JObject)huge["overrides"]).Properties())
            {
                files.SetOverride(overridden.Name, overridden.Value);
            }
            ClimateParams changed = files.ToClimateParams();
            ClimateParams original = FixtureData.Params().ToClimateParams();
            Assert.Equal(original.Fingerprint(), changed.Fingerprint());
            Assert.Equal(new ClimateModel(20261031UL, original).Digest(3), new ClimateModel(20261031UL, changed).Digest(3));
        }
    }
}
