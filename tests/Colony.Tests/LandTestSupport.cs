using System;
using System.Collections.Generic;
using Colony.Core.Kernel;
using Colony.Core.World;
using Colony.IO;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Colony.Tests
{
    /// <summary>一次完整的气候 + 水 + 土地运行（土地不参与预热年），记录快照与结算，供对照夹具与性质测试使用。</summary>
    internal sealed class LandRunResult
    {
        public int Years;
        public TerrainData Terrain;
        public LandParams Params;
        public LandModel Land;
        public int[][] Initial;
        public Dictionary<string, int[][]> MonthEnd = new Dictionary<string, int[][]>();
        public Dictionary<int, int[][]> YearEnd = new Dictionary<int, int[][]>();
        public List<LandSettlement> Settlements = new List<LandSettlement>();
    }

    internal static class LandRunner
    {
        public static int[][] Snapshot(LandModel land, int cells)
        {
            int[][] snap = new int[3][];
            snap[0] = new int[cells];
            snap[1] = new int[cells];
            snap[2] = new int[cells];
            for (int c = 0; c < cells; c++)
            {
                snap[0][c] = land.Fertility(c);
                snap[1][c] = land.Moisture(c);
                snap[2][c] = land.Vegetation(c);
            }
            return snap;
        }

        public static LandRunResult Run(ulong seed, ParamFiles files, int years)
        {
            TerrainData terrain = TerrainGen.Generate(seed, files.ToWorldParams());
            ClimateModel climate = new ClimateModel(seed, files.ToClimateParams());
            WaterModel water = new WaterModel(files.ToWaterParams(), terrain);
            LandParams parameters = files.ToLandParams();
            LandModel land = new LandModel(seed, parameters, terrain);
            int cells = terrain.Width * terrain.Height;

            LandRunResult r = new LandRunResult();
            r.Years = years;
            r.Terrain = terrain;
            r.Params = parameters;
            r.Land = land;
            r.Initial = Snapshot(land, cells);

            int days = (years + 1) * ClimateModel.DaysPerYear;
            for (int g = 0; g < days; g++)
            {
                DayWeather w = climate.Weather(g);
                water.StepDay(w.Temperature01C, w.Rain01mm);
                if (g < ClimateSystem.FirstGameYear * ClimateModel.DaysPerYear) continue;
                land.StepDay(water, g, w.Rain01mm);
                for (int i = 0; i < land.SettlementCount; i++) r.Settlements.Add(land.SettlementAt(i));
                int year = g / ClimateModel.DaysPerYear;
                int doy = g % ClimateModel.DaysPerYear;
                if (doy % ClimateModel.DaysPerMonth == ClimateModel.DaysPerMonth - 1)
                {
                    int[][] snap = Snapshot(land, cells);
                    if (year <= 2) r.MonthEnd[year + "-" + (doy / ClimateModel.DaysPerMonth + 1)] = snap;
                    if (doy == ClimateModel.DaysPerYear - 1) r.YearEnd[year] = snap;
                }
            }
            return r;
        }
    }

    /// <summary>逐字段对照土地夹具。失败信息指出字段、快照、格坐标、期望值与实际值。</summary>
    internal static class LandCompare
    {
        public static void AssertMatches(JObject fixture, LandRunResult r)
        {
            int cells = r.Terrain.Width * r.Terrain.Height;
            int width = r.Terrain.Width;
            Assert.True((int)fixture["years"] == r.Years, "years 不一致：夹具 " + (int)fixture["years"] + "，运行 " + r.Years);

            JObject initial = (JObject)fixture["initial"];
            Snapshot("initial", initial, r.Initial, cells, width);

            JObject monthEnd = (JObject)fixture["month_end_years_1_2"];
            Assert.True(monthEnd.Count == r.MonthEnd.Count, "month_end_years_1_2: 快照数量不一致，夹具 " + monthEnd.Count + "，运行 " + r.MonthEnd.Count);
            foreach (JProperty property in monthEnd.Properties())
            {
                Assert.True(r.MonthEnd.ContainsKey(property.Name), "month_end_years_1_2: C# 没有快照 " + property.Name);
                Snapshot("month_end[" + property.Name + "]", (JObject)property.Value, r.MonthEnd[property.Name], cells, width);
            }

            JObject yearEnd = (JObject)fixture["year_end"];
            Assert.True(yearEnd.Count == r.YearEnd.Count, "year_end: 快照数量不一致，夹具 " + yearEnd.Count + "，运行 " + r.YearEnd.Count);
            foreach (JProperty property in yearEnd.Properties())
            {
                int year = int.Parse(property.Name, System.Globalization.CultureInfo.InvariantCulture);
                Assert.True(r.YearEnd.ContainsKey(year), "year_end: C# 没有第 " + year + " 年的快照");
                Snapshot("year_end[" + property.Name + "]", (JObject)property.Value, r.YearEnd[year], cells, width);
            }

            Tags((JArray)fixture["final_tags"], r.Land, cells, width);
            EventLog((JArray)fixture["event_log"], r.Settlements);

            string expectedDigest = (string)fixture["digest"];
            string actualDigest = "0x" + r.Land.Digest().ToString("X16", System.Globalization.CultureInfo.InvariantCulture);
            Assert.True(expectedDigest == actualDigest, "land digest: 期望 " + expectedDigest + "，实际 " + actualDigest
                + "（逐字段对照都通过时才会只有摘要不一致，说明摘要的字节布局有问题）");
        }

        internal static void Snapshot(string label, JObject expected, int[][] actual, int cells, int width)
        {
            string[] names = new string[] { "fert(肥力)", "moist(湿度)", "veg(植被)" };
            string[] keys = new string[] { "fert", "moist", "veg" };
            for (int f = 0; f < 3; f++)
            {
                JArray array = (JArray)expected[keys[f]];
                Assert.True(array != null && array.Count == cells, label + "." + names[f] + ": 长度不一致");
                int mismatches = 0;
                int first = -1;
                for (int c = 0; c < cells; c++)
                {
                    if ((int)array[c] != actual[f][c])
                    {
                        mismatches++;
                        if (first < 0) first = c;
                    }
                }
                if (mismatches > 0)
                {
                    Assert.True(false, label + "." + names[f] + ": 共 " + mismatches + " 格不一致；第一处在格 " + first + "（x=" + (first % width)
                        + ", y=" + (first / width) + "），期望 " + (int)array[first] + "，实际 " + actual[f][first]);
                }
            }
        }

        internal static void Tags(JArray expected, LandModel land, int cells, int width)
        {
            Assert.True(expected.Count == cells, "final_tags: 长度不一致");
            for (int c = 0; c < cells; c++)
            {
                JArray list = (JArray)expected[c];
                Assert.True(list.Count == land.TagCount(c), "final_tags: 格 " + c + "（x=" + (c % width) + ", y=" + (c / width) + "）标签数期望 " + list.Count + "，实际 " + land.TagCount(c));
                for (int i = 0; i < list.Count; i++)
                {
                    LandTag tag = land.TagAt(c, i);
                    Assert.True((int)list[i][0] == tag.Kind && (int)list[i][1] == tag.Day && (int)list[i][2] == tag.StrengthMm,
                        "final_tags: 格 " + c + " 第 " + i + " 条期望 (" + (int)list[i][0] + "," + (int)list[i][1] + "," + (int)list[i][2]
                        + ")，实际 (" + tag.Kind + "," + tag.Day + "," + tag.StrengthMm + ")");
                }
            }
        }

        /// <summary>
        /// 结算日志：参考实现按字典插入顺序记录同一天内的结算（实现细节，各格互相独立），C# 按格下标升序。
        /// 因此两边都按 (日, 格) 排序后逐条对照。
        /// </summary>
        internal static void EventLog(JArray expected, List<LandSettlement> actual)
        {
            Assert.True(expected.Count == actual.Count, "event_log: 条数不一致，期望 " + expected.Count + "，实际 " + actual.Count);
            List<int[]> sortedExpected = new List<int[]>();
            for (int i = 0; i < expected.Count; i++)
            {
                int[] row = new int[10];
                for (int k = 0; k < 10; k++) row[k] = (int)expected[i][k];
                sortedExpected.Add(row);
            }
            sortedExpected.Sort(delegate (int[] a, int[] b)
            {
                if (a[0] != b[0]) return a[0].CompareTo(b[0]);
                return a[1].CompareTo(b[1]);
            });
            List<LandSettlement> sortedActual = new List<LandSettlement>(actual);
            sortedActual.Sort(delegate (LandSettlement a, LandSettlement b)
            {
                if (a.Day != b.Day) return a.Day.CompareTo(b.Day);
                return a.Cell.CompareTo(b.Cell);
            });
            string[] fields = new string[] { "日", "格", "最大水深", "淹水天数", "近河道", "结果", "肥力前", "肥力后", "植被前", "植被后" };
            for (int i = 0; i < sortedExpected.Count; i++)
            {
                LandSettlement a = sortedActual[i];
                int[] e = sortedExpected[i];
                int[] actualRow = new int[] { a.Day, a.Cell, a.MaxDepthMm, a.WetDays, a.NearChannel ? 1 : 0, a.Outcome,
                    a.FertilityBefore, a.FertilityAfter, a.VegetationBefore, a.VegetationAfter };
                for (int k = 0; k < 10; k++)
                {
                    Assert.True(e[k] == actualRow[k], "event_log 第 " + i + " 条（按 (日,格) 排序）字段「" + fields[k] + "」: 期望 " + e[k] + "，实际 " + actualRow[k]
                        + "（期望日 " + e[0] + " 格 " + e[1] + "，实际日 " + a.Day + " 格 " + a.Cell + "）");
                }
            }
        }
    }
}
