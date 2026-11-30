using System.Collections.Generic;
using Colony.Core.Kernel;
using Colony.Core.World;
using Colony.IO;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Colony.Tests
{
    /// <summary>一次完整的气候 + 水运行：逐日记录水文状态与淹没结果，供对照夹具与性质测试使用。</summary>
    internal sealed class WaterRunResult
    {
        public int Years;
        public int Days;
        public WaterParams Params;
        public TerrainData Terrain;
        public int[] Rain;
        public int[] Stage;
        public int[] Extent;
        public int[] Wet;
        public int[] MaxWet;
        public long[] Melt;
        public long[] Snow;
        public long[] Soil;
        public long[] Quick;
        public long[] Base;
        public long[] Discharge;
        public long[] Et;
        public long[] ExtentDepth;

        /// <summary>有水的日子：全局日序号 -> [格, 水深, 格, 水深, ...]（按格下标升序）。</summary>
        public Dictionary<int, int[]> WetCells = new Dictionary<int, int[]>();
    }

    internal static class WaterRunner
    {
        public static WaterRunResult Run(ulong seed, ParamFiles files, int years)
        {
            TerrainData terrain = TerrainGen.Generate(seed, files.ToWorldParams());
            ClimateModel climate = new ClimateModel(seed, files.ToClimateParams());
            WaterParams parameters = files.ToWaterParams();
            WaterModel model = new WaterModel(parameters, terrain);

            int days = (years + 1) * ClimateModel.DaysPerYear;
            WaterRunResult r = new WaterRunResult();
            r.Years = years;
            r.Days = days;
            r.Params = parameters;
            r.Terrain = terrain;
            r.Rain = new int[days];
            r.Stage = new int[days];
            r.Extent = new int[days];
            r.Wet = new int[days];
            r.MaxWet = new int[days];
            r.Melt = new long[days];
            r.Snow = new long[days];
            r.Soil = new long[days];
            r.Quick = new long[days];
            r.Base = new long[days];
            r.Discharge = new long[days];
            r.Et = new long[days];
            r.ExtentDepth = new long[days];

            int cells = terrain.Width * terrain.Height;
            for (int g = 0; g < days; g++)
            {
                DayWeather weather = climate.Weather(g);
                long melt = model.StepDay(weather.Temperature01C, weather.Rain01mm);
                r.Rain[g] = weather.Rain01mm;
                r.Melt[g] = melt;
                r.Snow[g] = model.SnowSwe01mm;
                r.Soil[g] = model.SoilStore01mm;
                r.Quick[g] = model.QuickStore01mm;
                r.Base[g] = model.BaseStore01mm;
                r.Discharge[g] = model.Discharge01mmPerDay;
                r.Et[g] = model.LastEt01mm;
                r.Stage[g] = model.StageMm;
                r.Extent[g] = model.ExtentCells;
                r.Wet[g] = model.WetCells;
                r.ExtentDepth[g] = model.ExtentDepthSum;
                r.MaxWet[g] = model.MaxWetDepthMm;
                if (model.WetCells > 0)
                {
                    int[] flat = new int[model.WetCells * 2];
                    int k = 0;
                    for (int c = 0; c < cells; c++)
                    {
                        int depth = model.DepthMm(c);
                        if (depth > 0)
                        {
                            flat[k] = c;
                            flat[k + 1] = depth;
                            k += 2;
                        }
                    }
                    r.WetCells[g] = flat;
                }
            }
            return r;
        }
    }

    internal sealed class YearRecord
    {
        public long Year;
        public long PeakStage;
        public long PeakQ;
        public long PeakDoy;
        public long FloodDays;
        public long MaxExtent;
        public long MaxWet;
        public long MaxDepth;
        public long CellDays;
        public long DepthCellDays;
        public long SpringPeak;
        public long SpringFloodDays;
        public long Precip;
        public long StageClass;
        public long SpringClass;
        public long Flood;
        public long NearFlood;

        public long Get(string key)
        {
            switch (key)
            {
                case "year": return Year;
                case "peak_stage": return PeakStage;
                case "peak_q": return PeakQ;
                case "peak_doy": return PeakDoy;
                case "flood_days": return FloodDays;
                case "max_extent": return MaxExtent;
                case "max_wet": return MaxWet;
                case "max_depth": return MaxDepth;
                case "cell_days": return CellDays;
                case "depth_cell_days": return DepthCellDays;
                case "spring_peak": return SpringPeak;
                case "spring_flood_days": return SpringFloodDays;
                case "precip": return Precip;
                case "class": return StageClass;
                case "spring_class": return SpringClass;
                case "flood": return Flood;
                case "near_flood": return NearFlood;
                default: throw new KeyNotFoundException("年度记录没有字段 " + key);
            }
        }
    }

    internal sealed class FloodEvent
    {
        public long Start;
        public long End;
        public long PeakG;
        public long PeakStage;
        public long PeakQ;
        public long MaxExtent;
        public long MaxDepth;
        public long Days;
        public long CellDays;
        public long DepthCellDays;
        public long Year;

        public long Get(string key)
        {
            switch (key)
            {
                case "start": return Start;
                case "end": return End;
                case "peak_g": return PeakG;
                case "peak_stage": return PeakStage;
                case "peak_q": return PeakQ;
                case "max_extent": return MaxExtent;
                case "max_depth": return MaxDepth;
                case "days": return Days;
                case "cell_days": return CellDays;
                case "depth_cell_days": return DepthCellDays;
                case "year": return Year;
                default: throw new KeyNotFoundException("洪水事件没有字段 " + key);
            }
        }
    }

    /// <summary>
    /// 由逐日水输出汇总年度记录与洪水事件（ADR-0009 的洪水日、洪水年、严重程度定义）。
    /// 汇总放在测试里：它是对水模型输出的统计，Core 暂时不需要它；一旦后续系统需要严重程度，再把它移入 Core。
    /// </summary>
    internal static class WaterAggregator
    {
        public static void Compute(WaterRunResult r, out List<YearRecord> records, out List<FloodEvent> events)
        {
            records = new List<YearRecord>();
            events = new List<FloodEvent>();
            int spring = r.Params.SpringDays;
            List<FloodEvent> all = new List<FloodEvent>();
            FloodEvent current = null;
            for (int y = 0; y <= r.Years; y++)
            {
                YearRecord rec = new YearRecord();
                rec.Year = y;
                for (int doy = 0; doy < ClimateModel.DaysPerYear; doy++)
                {
                    int g = y * ClimateModel.DaysPerYear + doy;
                    int stage = r.Stage[g];
                    long q = r.Discharge[g];
                    int extent = r.Extent[g];
                    rec.Precip += r.Rain[g];
                    if (stage > rec.PeakStage)
                    {
                        rec.PeakStage = stage;
                        rec.PeakDoy = doy;
                    }
                    if (q > rec.PeakQ) rec.PeakQ = q;
                    if (doy < spring && stage > rec.SpringPeak) rec.SpringPeak = stage;
                    int maxDepth = r.MaxWet[g];
                    if (extent > 0)
                    {
                        rec.FloodDays++;
                        rec.CellDays += extent;
                        rec.DepthCellDays += r.ExtentDepth[g];
                        if (doy < spring) rec.SpringFloodDays++;
                        if (extent > rec.MaxExtent) rec.MaxExtent = extent;
                        if (maxDepth > rec.MaxDepth) rec.MaxDepth = maxDepth;
                        if (current == null)
                        {
                            current = new FloodEvent();
                            current.Start = g;
                            current.PeakG = g;
                            current.PeakStage = stage;
                            current.PeakQ = q;
                            current.MaxExtent = extent;
                            current.MaxDepth = 0;
                            current.Days = 0;
                            current.Year = y;
                        }
                        current.Days++;
                        current.CellDays += extent;
                        current.DepthCellDays += r.ExtentDepth[g];
                        if (stage > current.PeakStage)
                        {
                            current.PeakStage = stage;
                            current.PeakG = g;
                        }
                        if (q > current.PeakQ) current.PeakQ = q;
                        if (extent > current.MaxExtent) current.MaxExtent = extent;
                        if (maxDepth > current.MaxDepth) current.MaxDepth = maxDepth;
                    }
                    else if (current != null)
                    {
                        current.End = g - 1;
                        all.Add(current);
                        current = null;
                    }
                    if (r.Wet[g] > rec.MaxWet) rec.MaxWet = r.Wet[g];
                }
                rec.StageClass = r.Params.StageClass((int)rec.PeakStage);
                rec.SpringClass = r.Params.StageClass((int)rec.SpringPeak);
                rec.Flood = rec.FloodDays > 0 ? 1 : 0;
                rec.NearFlood = (rec.StageClass >= 1 && rec.Flood == 0) ? 1 : 0;
                if (y >= 1) records.Add(rec);
            }
            if (current != null)
            {
                current.End = r.Days - 1;
                all.Add(current);
            }
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i].Year >= 1) events.Add(all[i]);
            }
        }
    }

    /// <summary>逐字段对照水夹具：水文逐日状态、逐日淹没格数、有水格的逐格水深、年度记录与洪水事件、预热结束状态、摘要。</summary>
    internal static class WaterCompare
    {
        public static void AssertMatches(JObject hydro, JObject water, WaterRunResult r)
        {
            Assert.True((int)hydro["years"] == r.Years && (int)water["years"] == r.Years, "years 不一致：夹具 " + (int)hydro["years"] + "，运行 " + r.Years);
            Assert.True((int)water["flood_threshold"] == r.Terrain.FloodThreshold,
                "flood_threshold: 期望 " + (int)water["flood_threshold"] + "，实际 " + r.Terrain.FloodThreshold);

            Long("melt(日融雪，0.1mm)", hydro["melt"], r.Melt);
            Long("snow(积雪水当量，0.1mm)", hydro["snow"], r.Snow);
            Long("G(土壤蓄水，0.1mm)", hydro["G"], r.Soil);
            Long("R(快库，0.1mm)", hydro["R"], r.Quick);
            Long("B(慢库，0.1mm)", hydro["B"], r.Base);
            Long("Q(流量，0.1mm/日)", hydro["Q"], r.Discharge);
            Int("stage(水位，mm)", hydro["stage"], r.Stage);
            Long("et(蒸散，0.1mm)", hydro["et"], r.Et);
            Int("extent(当日淹没格数)", water["extent"], r.Extent);
            Int("wet(当日有水格数)", water["wet"], r.Wet);

            JObject state = (JObject)hydro["state_at_year1_start"];
            Assert.True((long)state["snow"] == r.Snow[359], "预热结束时 snow: 期望 " + (long)state["snow"] + "，实际 " + r.Snow[359]);
            Assert.True((long)state["G"] == r.Soil[359], "预热结束时 G: 期望 " + (long)state["G"] + "，实际 " + r.Soil[359]);
            Assert.True((long)state["R"] == r.Quick[359], "预热结束时 R: 期望 " + (long)state["R"] + "，实际 " + r.Quick[359]);
            Assert.True((long)state["B"] == r.Base[359], "预热结束时 B: 期望 " + (long)state["B"] + "，实际 " + r.Base[359]);
            Assert.True((long)state["Q"] == r.Discharge[359], "预热结束时 Q: 期望 " + (long)state["Q"] + "，实际 " + r.Discharge[359]);

            WetMaps(water, r);

            string expectedDigest = (string)hydro["digest"];
            string actualDigest = "0x" + Digest(r).ToString("X16", System.Globalization.CultureInfo.InvariantCulture);
            Assert.True(expectedDigest == actualDigest, "hydro digest: 期望 " + expectedDigest + "，实际 " + actualDigest
                + "（逐字段对照都通过时才会只有摘要不一致，说明摘要的字节布局有问题）");

            List<YearRecord> records;
            List<FloodEvent> events;
            WaterAggregator.Compute(r, out records, out events);
            YearRecords((JArray)water["year_records"], records);
            Events((JArray)water["events"], events);

            // 夹具自身的一致性（T8 的夹具层面）：干跑得到的春季峰值水位 == 实际春季峰值水位。干跑本身不属于水模型。
            JArray dry = (JArray)hydro["spring_peak_dry_run"];
            JArray actual = (JArray)hydro["spring_peak_actual"];
            Assert.True(dry.Count == r.Years && actual.Count == r.Years, "春季峰值水位列表长度不对");
            for (int y = 1; y <= r.Years; y++)
            {
                Assert.True((int)actual[y - 1] == (int)records[y - 1].SpringPeak,
                    "第 " + y + " 年春季峰值水位: 夹具 " + (int)actual[y - 1] + "，C# 汇总 " + records[y - 1].SpringPeak);
                Assert.True((int)dry[y - 1] == (int)actual[y - 1], "夹具里第 " + y + " 年干跑与实际春季峰值不一致（夹具自身矛盾）");
            }
        }

        public static ulong Digest(WaterRunResult r)
        {
            HashSerializer hasher = new HashSerializer();
            for (int g = 0; g < r.Days; g++)
            {
                int v = unchecked((int)r.Snow[g]);
                hasher.Serialize(ref v);
                v = unchecked((int)r.Soil[g]);
                hasher.Serialize(ref v);
                v = unchecked((int)r.Quick[g]);
                hasher.Serialize(ref v);
                v = unchecked((int)r.Base[g]);
                hasher.Serialize(ref v);
                v = unchecked((int)r.Discharge[g]);
                hasher.Serialize(ref v);
                v = r.Stage[g];
                hasher.Serialize(ref v);
            }
            return hasher.Hash;
        }

        private static string Where(int g)
        {
            return "全局日序号 " + g + "（第 " + (g / ClimateModel.DaysPerYear) + " 年第 " + (g % ClimateModel.DaysPerYear) + " 天）";
        }

        private static void Long(string field, JToken expectedToken, long[] actual)
        {
            JArray expected = (JArray)expectedToken;
            Assert.True(expected.Count == actual.Length, field + ": 长度不一致，期望 " + expected.Count + "，实际 " + actual.Length);
            int mismatches = 0;
            int first = -1;
            for (int g = 0; g < actual.Length; g++)
            {
                if ((long)expected[g] != actual[g])
                {
                    mismatches++;
                    if (first < 0) first = g;
                }
            }
            if (mismatches == 0) return;
            Assert.True(false, field + ": 共 " + mismatches + " 处不一致；第一处在 " + Where(first) + "，期望 " + (long)expected[first] + "，实际 " + actual[first]);
        }

        private static void Int(string field, JToken expectedToken, int[] actual)
        {
            JArray expected = (JArray)expectedToken;
            Assert.True(expected.Count == actual.Length, field + ": 长度不一致，期望 " + expected.Count + "，实际 " + actual.Length);
            int mismatches = 0;
            int first = -1;
            for (int g = 0; g < actual.Length; g++)
            {
                if ((int)expected[g] != actual[g])
                {
                    mismatches++;
                    if (first < 0) first = g;
                }
            }
            if (mismatches == 0) return;
            Assert.True(false, field + ": 共 " + mismatches + " 处不一致；第一处在 " + Where(first) + "，期望 " + (int)expected[first] + "，实际 " + actual[first]);
        }

        private static void WetMaps(JObject water, WaterRunResult r)
        {
            Dictionary<int, JObject> fixtureDays = new Dictionary<int, JObject>();
            foreach (JToken token in (JArray)water["days"])
            {
                JObject day = (JObject)token;
                fixtureDays[(int)day["g"]] = day;
            }
            foreach (int g in r.WetCells.Keys)
            {
                Assert.True(fixtureDays.ContainsKey(g), Where(g) + ": C# 有水（" + (r.WetCells[g].Length / 2) + " 格），夹具没有这一天");
            }
            int width = r.Terrain.Width;
            foreach (KeyValuePair<int, JObject> pair in fixtureDays)
            {
                int g = pair.Key;
                Assert.True(r.WetCells.ContainsKey(g), Where(g) + ": 夹具有水，C# 没有");
                int[] actual = r.WetCells[g];
                JArray expected = (JArray)pair.Value["cells"];
                Assert.True((int)pair.Value["extent"] == r.Extent[g] && (int)pair.Value["wet"] == r.Wet[g], Where(g) + ": 夹具记录的 extent/wet 与逐日序列不一致");
                Assert.True(expected.Count == actual.Length, Where(g) + ": 有水格数不一致，期望 " + (expected.Count / 2) + "，实际 " + (actual.Length / 2));
                for (int i = 0; i < actual.Length; i += 2)
                {
                    int ec = (int)expected[i];
                    int ed = (int)expected[i + 1];
                    Assert.True(ec == actual[i] && ed == actual[i + 1],
                        Where(g) + ": 第 " + (i / 2) + " 个有水格不一致；期望 格 " + ec + "(x=" + (ec % width) + ", y=" + (ec / width) + ") 水深 " + ed
                        + "，实际 格 " + actual[i] + "(x=" + (actual[i] % width) + ", y=" + (actual[i] / width) + ") 水深 " + actual[i + 1]);
                }
            }
        }

        private static void YearRecords(JArray expected, List<YearRecord> actual)
        {
            Assert.True(expected.Count == actual.Count, "year_records: 数量不一致，期望 " + expected.Count + "，实际 " + actual.Count);
            for (int i = 0; i < expected.Count; i++)
            {
                JObject record = (JObject)expected[i];
                foreach (JProperty property in record.Properties())
                {
                    long e = (long)property.Value;
                    long a = actual[i].Get(property.Name);
                    Assert.True(e == a, "year_records[年 " + actual[i].Year + "]." + property.Name + ": 期望 " + e + "，实际 " + a);
                }
            }
        }

        private static void Events(JArray expected, List<FloodEvent> actual)
        {
            Assert.True(expected.Count == actual.Count, "events: 数量不一致，期望 " + expected.Count + "，实际 " + actual.Count);
            for (int i = 0; i < expected.Count; i++)
            {
                JObject record = (JObject)expected[i];
                foreach (JProperty property in record.Properties())
                {
                    long e = (long)property.Value;
                    long a = actual[i].Get(property.Name);
                    Assert.True(e == a, "events[" + i + "]." + property.Name + ": 期望 " + e + "，实际 " + a);
                }
            }
        }
    }
}
