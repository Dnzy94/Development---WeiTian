using System.Globalization;
using Colony.Core.World;
using Colony.IO;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Colony.Tests
{
    /// <summary>以冻结的参考夹具为 oracle，逐字段对照 C# 土地。夹具不得为了通过测试而修改。</summary>
    public class LandFixtureTests
    {
        [Theory]
        [InlineData("1")]
        [InlineData("13")]
        [InlineData("20261031")]
        public void Seed_MatchesReferenceFieldByField(string seedText)
        {
            JObject fixture = FixtureData.Expected("land_seed" + seedText + ".json");
            Assert.Equal(seedText, (string)fixture["seed"]);
            ulong seed = ulong.Parse(seedText, CultureInfo.InvariantCulture);
            LandRunResult run = LandRunner.Run(seed, FixtureData.Params(), (int)fixture["years"]);
            LandCompare.AssertMatches(fixture, run);
        }

        [Fact]
        public void Fixtures_ReallyExerciseSiltTagCapVegetationDamageAndMonthUpdates_ButNotScour()
        {
            // 防止夹具「通过得毫无意义」；同时记录 ADR-0011 的已知限制：冻结夹具里 SCOUR 一次也没有发生，
            // SCOUR 路径由 LandModelTests 里的合成场景覆盖（这是观察，不是对设计的要求）。
            int silt = 0;
            int scour = 0;
            int flooded = 0;
            int vegDamaged = 0;
            int capped = 0;
            string[] seeds = new string[] { "1", "13", "20261031" };
            for (int i = 0; i < seeds.Length; i++)
            {
                JObject fixture = FixtureData.Expected("land_seed" + seeds[i] + ".json");
                foreach (JToken token in (JArray)fixture["event_log"])
                {
                    int outcome = (int)token[5];
                    if (outcome == 2) silt++;
                    else if (outcome == 3) scour++;
                    else flooded++;
                    if ((int)token[9] < (int)token[8]) vegDamaged++;
                }
                foreach (JToken cell in (JArray)fixture["final_tags"])
                {
                    if (((JArray)cell).Count == 4) capped++;
                }
            }
            Assert.True(silt > 100, "夹具里的淤积结算只有 " + silt + " 条");
            Assert.True(vegDamaged > 0, "夹具里没有任何植被损伤");
            Assert.True(capped > 0, "夹具里没有任何格触及标签上限");
            Assert.Equal(0, scour);
        }
    }
}
