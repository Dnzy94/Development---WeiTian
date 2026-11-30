using System.Collections.Generic;
using System.Globalization;
using Colony.Core.World;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Colony.Tests
{
    /// <summary>逐字段对照参考夹具。失败信息指出具体字段、下标（以及格坐标）、期望值与实际值，而不只是「哈希不一致」。</summary>
    internal static class TerrainCompare
    {
        public static void AssertMatches(JObject expected, TerrainData actual, int bankfullMm)
        {
            Assert.True((int)expected["width"] == actual.Width, "width: 期望 " + (int)expected["width"] + "，实际 " + actual.Width);
            Assert.True((int)expected["height"] == actual.Height, "height: 期望 " + (int)expected["height"] + "，实际 " + actual.Height);
            Assert.True((int)expected["river_width"] == actual.RiverWidth, "river_width: 期望 " + (int)expected["river_width"] + "，实际 " + actual.RiverWidth);

            Row("xc", expected["xc"], actual.Xc);
            Row("bed", expected["bed"], actual.Bed);
            Row("fwL（左侧河漫滩宽度）", expected["fwL"], actual.FwL);
            Row("fwR（右侧河漫滩宽度）", expected["fwR"], actual.FwR);
            Row("twL（左侧台地宽度）", expected["twL"], actual.TwL);
            Row("twR（右侧台地宽度）", expected["twR"], actual.TwR);

            int w = actual.Width;
            Cells("cls", expected["cls"], actual.Cls, w);
            Cells("soil", expected["soil"], actual.Soil, w);
            Cells("rel", expected["rel"], actual.Rel, w);
            Cells("h", expected["h"], actual.H, w);
            Cells("dlat", expected["dlat"], actual.Dlat, w);

            int[] river = new int[actual.River.Length];
            for (int i = 0; i < river.Length; i++) river[i] = actual.River[i] ? 1 : 0;
            Cells("river", expected["river"], river, w);

            Assert.True((int)expected["flood_threshold"] == actual.FloodThreshold,
                "flood_threshold: 期望 " + (int)expected["flood_threshold"] + "，实际 " + actual.FloodThreshold);

            string expectedDigest = (string)expected["digest"];
            string actualDigest = "0x" + actual.Digest().ToString("X16", CultureInfo.InvariantCulture);
            Assert.True(expectedDigest == actualDigest, "terrain digest: 期望 " + expectedDigest + "，实际 " + actualDigest
                + "（逐字段对照都通过时才会只有摘要不一致，说明摘要的字节布局有问题）");

            Validation((JObject)expected["validation"], TerrainValidation.Run(actual, bankfullMm));
        }

        private static void Row(string field, JToken expectedToken, int[] actual)
        {
            Compare(field, expectedToken, actual, 0);
        }

        private static void Cells(string field, JToken expectedToken, int[] actual, int width)
        {
            Compare(field, expectedToken, actual, width);
        }

        private static void Compare(string field, JToken expectedToken, int[] actual, int width)
        {
            JArray expected = expectedToken as JArray;
            Assert.True(expected != null, field + ": 夹具里没有这个字段");
            Assert.True(expected.Count == actual.Length, field + ": 长度不一致，期望 " + expected.Count + "，实际 " + actual.Length);
            int mismatches = 0;
            int first = -1;
            for (int i = 0; i < actual.Length; i++)
            {
                int e = (int)expected[i];
                if (e != actual[i])
                {
                    mismatches++;
                    if (first < 0) first = i;
                }
            }
            if (mismatches == 0) return;
            string where = width > 0
                ? "下标 " + first + "（x=" + (first % width) + ", y=" + (first / width) + "）"
                : "下标 y=" + first;
            Assert.True(false, field + ": 共 " + mismatches + " 处不一致；第一处在 " + where
                + "，期望 " + (int)expected[first] + "，实际 " + actual[first]);
        }

        private static void Validation(JObject expected, List<TerrainCheck> actual)
        {
            Assert.True(expected != null, "validation: 夹具里没有这个字段");
            int checkedCount = 0;
            foreach (JProperty property in expected.Properties())
            {
                TerrainCheck? found = null;
                for (int i = 0; i < actual.Count; i++)
                {
                    if (actual[i].Name == property.Name) found = actual[i];
                }
                Assert.True(found.HasValue, "validation: C# 没有名为「" + property.Name + "」的检查项");
                bool expectedPassed = (bool)property.Value;
                Assert.True(found.Value.Passed == expectedPassed,
                    "validation「" + property.Name + "」: 期望 " + expectedPassed + "，实际 " + found.Value.Passed + "（" + found.Value.Note + "）");
                checkedCount++;
            }
            Assert.True(checkedCount == actual.Count, "validation: 检查项数量不一致，夹具 " + checkedCount + "，C# " + actual.Count);
        }
    }
}
