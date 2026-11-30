using System.Globalization;
using Colony.Core.World;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Colony.Tests
{
    /// <summary>逐字段对照气候夹具：年度倾向（每年两个值）、逐日气温、逐日降水、摘要。失败信息指出年、天、全局日序号、期望值与实际值。</summary>
    internal static class ClimateCompare
    {
        public static void AssertMatches(JObject expected, ClimateModel model)
        {
            int years = (int)expected["years"];
            int days = (years + 1) * ClimateModel.DaysPerYear;

            JArray tend = (JArray)expected["tend"];
            Assert.True(tend.Count == years + 1, "tend: 长度不一致，期望 " + (years + 1) + "，夹具 " + tend.Count);
            for (int y = 0; y <= years; y++)
            {
                int warm;
                int wet;
                model.Tendency(y, out warm, out wet);
                int expectedWarm = (int)tend[y][0];
                int expectedWet = (int)tend[y][1];
                Assert.True(expectedWarm == warm, "tend[年 " + y + "].温暖倾向(0.1℃): 期望 " + expectedWarm + "，实际 " + warm);
                Assert.True(expectedWet == wet, "tend[年 " + y + "].湿度倾向(‰): 期望 " + expectedWet + "，实际 " + wet);
            }

            Series("temp(日均温，0.1℃)", (JArray)expected["temp"], days, model, true);
            Series("rain(日降水，0.1mm)", (JArray)expected["rain"], days, model, false);

            string expectedDigest = (string)expected["digest"];
            string actualDigest = "0x" + model.Digest(years).ToString("X16", CultureInfo.InvariantCulture);
            Assert.True(expectedDigest == actualDigest, "climate digest: 期望 " + expectedDigest + "，实际 " + actualDigest
                + "（逐字段对照都通过时才会只有摘要不一致，说明摘要的字节布局有问题）");
        }

        private static void Series(string field, JArray expected, int days, ClimateModel model, bool temperature)
        {
            Assert.True(expected.Count == days, field + ": 长度不一致，期望 " + days + "，夹具 " + expected.Count);
            int mismatches = 0;
            int first = -1;
            int firstExpected = 0;
            int firstActual = 0;
            for (int g = 0; g < days; g++)
            {
                DayWeather w = model.Weather(g);
                int actual = temperature ? w.Temperature01C : w.Rain01mm;
                int exp = (int)expected[g];
                if (exp != actual)
                {
                    mismatches++;
                    if (first < 0)
                    {
                        first = g;
                        firstExpected = exp;
                        firstActual = actual;
                    }
                }
            }
            if (mismatches == 0) return;
            Assert.True(false, field + ": 共 " + mismatches + " 处不一致；第一处在全局日序号 " + first + "（第 "
                + (first / ClimateModel.DaysPerYear) + " 年第 " + (first % ClimateModel.DaysPerYear) + " 天），期望 "
                + firstExpected + "，实际 " + firstActual);
        }
    }
}
