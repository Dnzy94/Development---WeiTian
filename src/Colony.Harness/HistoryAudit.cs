using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Colony.Core.External;
using Colony.Core.Kernel;
using Colony.Core.Norms;
using Colony.Core.Population;
using Colony.Core.Records;
using Colony.Core.Skills;
using Colony.Core.World;
using Colony.Runtime;

namespace Colony.Harness
{
    /// <summary>
    /// 阶段 4（只读评估）：社会历史事件的频率。不操作的聚落（只推进时间），统计 Core 已记录的事件。
    /// 事件类型来自 EventLog（14 类）；另计书、创新、资格（毕业 / 出师）、规范、商人来访。
    /// "公开"= EventType.IsPublic（Core 的编年史 RecordsPlayerView 只给公开事件）。
    /// </summary>
    internal static partial class Program
    {
        private static readonly string[] HistTypes = { "Flood", "IllnessOnset", "Recovery", "Grievance", "Birth", "Death", "AgeTransition", "SkillGrowth",
            "Outbreak", "HouseholdChange", "Expedition", "Arrival", "Departure", "Trade", "Book", "Innovation", "Qualification", "NormCreated", "NormNoticed", "TraderVisit" };

        private static int CmdHistoryAudit(Dictionary<string, string> o)
        {
            string content = Opt(o, "content", "content");
            ulong first, last;
            ParseSeeds(Opt(o, "seeds", "1-100"), out first, out last);
            int years = int.Parse(Opt(o, "years", "5"), CultureInfo.InvariantCulture);
            string preset = Opt(o, "preset", "normal");
            int T = HistTypes.Length;
            List<int[]> perYear = new List<int[]>();          // 每个聚落-年：各类计数
            List<int> first90Public = new List<int>(), first90All = new List<int>(), maxGapPublic = new List<int>(), maxGapAll = new List<int>();
            int dropped = 0;
            StringBuilder csv = new StringBuilder("seed,year," + string.Join(",", HistTypes) + "\n");
            for (ulong seed = first; seed <= last; seed++)
            {
                GameSession s = new GameSession(content, seed, preset);
                Simulation sim = s.Simulation;
                int baseDay = ClimateSystem.FirstGameYear * ClimateModel.DaysPerYear;
                PlayerView pv = sim.Player;
                ExternalPlayerView ep = pv.Get<ExternalPlayerView>();
                int[][] c = new int[years][];
                for (int y = 0; y < years; y++) c[y] = new int[T];
                List<int> publicDays = new List<int>(), allDays = new List<int>();
                bool[] present = new bool[ep.TraderCount + 1];
                NormOracleView normsO = sim.Oracle.Get<NormOracleView>();
                NormPlayerView normsP = pv.Get<NormPlayerView>();
                int normsSeen = 0, noticedSeen = 0;
                for (int day = 0; day < years * 360; day++)
                {
                    s.StepDays(1);
                    int y = day / 360;
                    for (int t = 1; t <= ep.TraderCount; t++)
                    {
                        bool now = ep.TraderPresent(t);
                        if (now && !present[t]) { c[y][19]++; allDays.Add(day); }
                        present[t] = now;
                    }
                    if (normsO.Count > normsSeen) { c[y][17] += normsO.Count - normsSeen; normsSeen = normsO.Count; }
                    if (normsP.NoticedCount > noticedSeen) { c[y][18] += normsP.NoticedCount - noticedSeen; for (int k = noticedSeen; k < normsP.NoticedCount; k++) allDays.Add(day); noticedSeen = normsP.NoticedCount; }
                }
                RecordsOracleView rec = sim.Oracle.Get<RecordsOracleView>();
                dropped += rec.DroppedEvents;
                for (int id = 1; id <= rec.EventCount; id++)
                {
                    EventRecord e = rec.Event(id);
                    int d = e.Day - baseDay;
                    if (d < 0 || d >= years * 360) continue;
                    c[d / 360][e.Type]++;
                    allDays.Add(d);
                    if (EventType.IsPublic(e.Type)) publicDays.Add(d);
                }
                SkillsOracleView sk = sim.Oracle.Get<SkillsOracleView>();
                if (sk.Library != null)
                    for (int b = 1; b <= sk.Library.BookCount; b++) { int d = sk.Library.BookDay(b) - baseDay; if (d >= 0 && d < years * 360) { c[d / 360][14]++; allDays.Add(d); } }
                if (sk.Innovation != null)
                    for (int r = 1; r <= sk.Innovation.RecordCount; r++) { int d = sk.Innovation.RecordDay(r) - baseDay; if (d >= 0 && d < years * 360) { c[d / 360][15]++; allDays.Add(d); } }
                SkillsPlayerView skp = pv.Get<SkillsPlayerView>();
                PopulationOracleView pop = sim.Oracle.Get<PopulationOracleView>();
                for (int id = 1; id <= pop.PersonCount; id++)
                    for (int w = 1; w <= 2; w++)
                    {
                        int qd = skp.QualificationDay(id, w);
                        if (qd <= 0) continue;
                        int d = qd - baseDay;
                        if (d >= 0 && d < years * 360) { c[d / 360][16]++; allDays.Add(d); }
                    }
                for (int y = 0; y < years; y++)
                {
                    perYear.Add(c[y]);
                    csv.Append(seed.ToString(CultureInfo.InvariantCulture)).Append(',').Append(y + 1);
                    foreach (int x in c[y]) csv.Append(',').Append(x);
                    csv.Append('\n');
                }
                first90Public.Add(publicDays.FindAll(d => d < 90).Count);
                first90All.Add(allDays.FindAll(d => d < 90).Count);
                maxGapPublic.Add(MaxGap(publicDays, years * 360));
                maxGapAll.Add(MaxGap(allDays, years * 360));
            }
            StringBuilder md = new StringBuilder("## 社会历史事件频率（预设 " + preset + "，种子 " + first + "–" + last + "，每个 " + years + " 年，不操作）\n\n");
            md.Append("每个聚落-年的计数（" + perYear.Count + " 个聚落-年）：中位数、P10–P90、最小–最大。公开 = Core 编年史给玩家的事件类型。\n\n| 类型 | 公开 | 中位数 | P10–P90 | 最小–最大 | 合计 |\n|---|---|---:|---:|---:|---:|\n");
            for (int t = 0; t < T; t++)
            {
                List<int> v = new List<int>();
                long sum = 0;
                foreach (int[] x in perYear) { v.Add(x[t]); sum += x[t]; }
                v.Sort();
                bool isPublic = t < EventType.MaxTypes && EventType.IsPublic(t);
                md.Append("| ").Append(HistTypes[t]).Append(" | ").Append(t < EventType.MaxTypes ? (isPublic ? "是" : "否") : "—").Append(" | ").Append(v[v.Count / 2])
                  .Append(" | ").Append(v[v.Count / 10]).Append("–").Append(v[v.Count * 9 / 10]).Append(" | ").Append(v[0]).Append("–").Append(v[v.Count - 1]).Append(" | ").Append(sum).Append(" |\n");
            }
            md.Append("\n| 指标（每个聚落） | 中位数 | P10–P90 | 最小–最大 |\n|---|---:|---:|---:|\n");
            Row(md, "前 90 天的公开事件数", first90Public);
            Row(md, "前 90 天的全部候选事件数（含非公开、书、创新、资格、规范、商人）", first90All);
            Row(md, "最长连续无公开事件的天数", maxGapPublic);
            Row(md, "最长连续无任何候选事件的天数", maxGapAll);
            md.Append("\nEventLog 丢弃的事件（容量已满）：").Append(dropped).Append("\n");
            Console.WriteLine(md.ToString());
            string outPrefix = Opt(o, "out", null);
            if (outPrefix != null)
            {
                File.WriteAllText(outPrefix + ".csv", csv.ToString(), new UTF8Encoding(false));
                File.WriteAllText(outPrefix + "-summary.md", md.ToString(), new UTF8Encoding(false));
            }
            return 0;
        }

        /// <summary>
        /// U6-B 4C.2：用玩家实际看到的事件流（EventFeedView，只读 Player 层）测安静期。不操作，每天刷新一次。
        /// "可见条目" = 事件流里的一行（生病 / 康复、规范被注意已按周合并）。只统计这一段运行里的条目（不读档）。
        /// </summary>
        private static int CmdFeedQuiet(Dictionary<string, string> o)
        {
            string content = Opt(o, "content", "content");
            ulong first, last;
            ParseSeeds(Opt(o, "seeds", "1-30"), out first, out last);
            int years = int.Parse(Opt(o, "years", "5"), CultureInfo.InvariantCulture);
            string[] presets = Opt(o, "presets", "normal,hard").Split(',');
            Colony.IO.UiParams ui = SettlementView.LoadUiParams(content);
            ui.EventFeed.MaxItems = 5000;   // 只为统计不截断；界面仍用 ui.json 的值
            StringBuilder md = new StringBuilder("## 事件流安静期实测（EventFeedView，种子 " + first + "–" + last + "，每个 " + years + " 年，不操作）\n\n");
            md.Append("| 预设 | 指标 | 中位数 | P10–P90 | 最小–最大 |\n|---|---|---:|---:|---:|\n");
            StringBuilder kinds = new StringBuilder("\n| 预设 | 条目类型 | 每个聚落每年（均值） |\n|---|---|---:|\n");
            foreach (string preset in presets)
            {
                List<int> first90 = new List<int>(), perYear = new List<int>(), maxGap = new List<int>(), maxGapAttention = new List<int>();
                Dictionary<FeedKind, long> byKind = new Dictionary<FeedKind, long>();
                int n = 0;
                for (ulong seed = first; seed <= last; seed++)
                {
                    GameSession s = new GameSession(content, seed, preset);
                    EventFeedView feed = new EventFeedView(s, ui);
                    for (int d = 0; d < years * 360; d++) { s.StepDays(1); feed.Refresh(); }
                    List<int> days = new List<int>();
                    int[] yearCount = new int[years];
                    int f90 = 0;
                    foreach (FeedItem it in feed.Items)
                    {
                        days.Add(it.GameDay);
                        if (it.GameDay < 90) f90++;
                        if (it.GameDay / 360 < years) yearCount[it.GameDay / 360]++;
                        long c; byKind.TryGetValue(it.Kind, out c); byKind[it.Kind] = c + 1;
                    }
                    first90.Add(f90);
                    foreach (int y in yearCount) perYear.Add(y);
                    maxGap.Add(MaxGap(days, years * 360));
                    n++;
                }
                Row(md, preset + " | 前 90 天的可见条目", first90);
                Row(md, preset + " | 每年的可见条目（每个聚落-年）", perYear);
                Row(md, preset + " | 最长连续无条目的天数", maxGap);
                foreach (KeyValuePair<FeedKind, long> kv in byKind)
                    kinds.Append("| ").Append(preset).Append(" | ").Append(kv.Key).Append(" | ").Append(((double)kv.Value / n / years).ToString("0.0", CultureInfo.InvariantCulture)).Append(" |\n");
                Console.WriteLine(preset + " 完成");
            }
            md.Append(kinds);
            Console.WriteLine(md.ToString());
            string outPrefix = Opt(o, "out", null);
            if (outPrefix != null) File.WriteAllText(outPrefix + "-summary.md", md.ToString(), new UTF8Encoding(false));
            return 0;
        }

        private static void Row(StringBuilder md, string name, List<int> v)
        {
            v.Sort();
            md.Append("| ").Append(name).Append(" | ").Append(v[v.Count / 2]).Append(" | ").Append(v[v.Count / 10]).Append("–").Append(v[v.Count * 9 / 10])
              .Append(" | ").Append(v[0]).Append("–").Append(v[v.Count - 1]).Append(" |\n");
        }

        private static int MaxGap(List<int> days, int total)
        {
            days.Sort();
            int prev = -1, gap = 0;
            foreach (int d in days) { gap = Math.Max(gap, d - prev - 1); prev = d; }
            return Math.Max(gap, total - prev - 1);
        }
    }
}
