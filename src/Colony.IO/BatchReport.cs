using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Colony.Core.Lifecycle;
using Colony.Core.Outcome;

namespace Colony.IO
{
    /// <summary>
    /// 批量结果汇总：场景 × 种子范围 → 结构化统计。只做整数聚合（比率用千分比），输出与平台无关、可逐字节比较。
    /// 第一版只回答"发生了什么"，不做诊断。
    /// </summary>
    public sealed class BatchReport
    {
        public const int HistogramBuckets = 12;

        private readonly Scenario _scenario;
        private readonly List<SettlementOutcome> _outcomes = new List<SettlementOutcome>();

        public BatchReport(Scenario scenario)
        {
            if (scenario == null) throw new ArgumentNullException("scenario");
            _scenario = scenario;
        }

        public Scenario Scenario { get { return _scenario; } }
        public int Runs { get { return _outcomes.Count; } }
        public IList<SettlementOutcome> Outcomes { get { return _outcomes; } }

        public void Add(SettlementOutcome outcome)
        {
            if (outcome == null) throw new ArgumentNullException("outcome");
            _outcomes.Add(outcome);
        }

        public int Survived { get { return Count(delegate(SettlementOutcome o) { return o.Survived; }); } }
        public int Victories { get { return Count(delegate(SettlementOutcome o) { return o.Victory; }); } }
        public int Extinctions { get { return Count(delegate(SettlementOutcome o) { return o.Extinct; }); } }

        private delegate bool Pick(SettlementOutcome o);
        private delegate long Field(SettlementOutcome o);

        private int Count(Pick pick)
        {
            int n = 0;
            for (int i = 0; i < _outcomes.Count; i++) { if (pick(_outcomes[i])) n++; }
            return n;
        }

        public int Permille(int count)
        {
            return _outcomes.Count == 0 ? 0 : (int)((long)count * 1000 / _outcomes.Count);
        }

        private long Sum(Field f)
        {
            long s = 0;
            for (int i = 0; i < _outcomes.Count; i++) s += f(_outcomes[i]);
            return s;
        }

        private long[] Sorted(Field f)
        {
            long[] v = new long[_outcomes.Count];
            for (int i = 0; i < v.Length; i++) v[i] = f(_outcomes[i]);
            Array.Sort(v);
            return v;
        }

        private static long Percentile(long[] sorted, int percent)
        {
            if (sorted.Length == 0) return 0;
            int index = (int)((long)(sorted.Length - 1) * percent / 100);
            return sorted[index];
        }

        /// <summary>终局人口直方图：宽度 = 向上取整(最大值 / 12)，至少为 1；桶 i 覆盖从 i·宽度起的一个宽度（不含右端点），最后一桶含最大值。</summary>
        public int[] FinalPopulationHistogram(out int width)
        {
            long max = 0;
            for (int i = 0; i < _outcomes.Count; i++) { if (_outcomes[i].FinalPopulation > max) max = _outcomes[i].FinalPopulation; }
            width = (int)((max + HistogramBuckets - 1) / HistogramBuckets);
            if (width < 1) width = 1;
            int[] h = new int[HistogramBuckets];
            for (int i = 0; i < _outcomes.Count; i++)
            {
                int b = _outcomes[i].FinalPopulation / width;
                if (b >= HistogramBuckets) b = HistogramBuckets - 1;
                h[b]++;
            }
            return h;
        }

        private static string Pct(int permille)
        {
            return (permille / 10).ToString(CultureInfo.InvariantCulture) + "." + (permille % 10).ToString(CultureInfo.InvariantCulture) + "%";
        }

        public string ToText()
        {
            StringBuilder b = new StringBuilder();
            int n = _outcomes.Count;
            b.Append("场景: ").Append(_scenario.Name).Append(" (").Append(_scenario.Id).Append("), ").Append(_scenario.Years).Append(" 年, 运行 ").Append(n).AppendLine(" 次");
            b.Append("存活率: ").Append(Pct(Permille(Survived))).Append("  胜利率: ").Append(Pct(Permille(Victories))).Append("  灭绝: ").Append(Extinctions).AppendLine();
            AppendStat(b, "初始人口", delegate(SettlementOutcome o) { return o.InitialPopulation; });
            AppendStat(b, "终局人口", delegate(SettlementOutcome o) { return o.FinalPopulation; });
            AppendStat(b, "峰值人口", delegate(SettlementOutcome o) { return o.PeakPopulation; });
            AppendStat(b, "出生", delegate(SettlementOutcome o) { return o.Births; });
            AppendStat(b, "死亡", delegate(SettlementOutcome o) { return o.Deaths; });
            AppendStat(b, "迁入", delegate(SettlementOutcome o) { return o.MigrationIn; });
            AppendStat(b, "迁出", delegate(SettlementOutcome o) { return o.MigrationOut; });
            AppendStat(b, "剩余人员槽位", delegate(SettlementOutcome o) { return o.FreeSlots; });
            b.Append("槽位用完的运行数: ").Append(Count(delegate(SettlementOutcome o) { return o.SlotsExhaustedDay >= 0; })).AppendLine("（审计 A1 的症状）");
            AppendStat(b, "短缺日", delegate(SettlementOutcome o) { return o.ShortageDays; });
            AppendStat(b, "重大短缺", delegate(SettlementOutcome o) { return o.MajorShortages; });
            AppendStat(b, "洪水", delegate(SettlementOutcome o) { return o.Floods; });
            AppendStat(b, "疾病暴发", delegate(SettlementOutcome o) { return o.Outbreaks; });
            AppendStat(b, "教师日", delegate(SettlementOutcome o) { return o.TeacherDays; });
            AppendStat(b, "教学获得技能点", delegate(SettlementOutcome o) { return o.SkillGain; });
            AppendStat(b, "远征", delegate(SettlementOutcome o) { return o.Expeditions; });
            AppendStat(b, "交易", delegate(SettlementOutcome o) { return o.Trades; });
            int width;
            int[] h = FinalPopulationHistogram(out width);
            b.Append("终局人口分布 (桶宽 ").Append(width).Append("):");
            for (int i = 0; i < h.Length; i++) b.Append(' ').Append(h[i]);
            b.AppendLine();
            b.Append(DemographyText());
            long residual = Sum(delegate(SettlementOutcome o) { return Math.Abs(o.BalanceResidual); });
            b.Append("人口账目残差合计（预期 0）: ").Append(residual).AppendLine();
            return b.ToString();
        }

        private static readonly string[] CauseNames = { "age", "disease", "malnutrition", "cold(respiratory)", "injury", "flood" };
        private static readonly string[] BandNames = { "child", "worker", "elderly" };
        private static readonly string[] DiseaseNames = { "intestinal", "respiratory", "wetland", "nutrition", "wound" };

        private long Total(Field f) { return Sum(f); }

        private long MaxOf(Field f)
        {
            long m = 0;
            for (int i = 0; i < _outcomes.Count; i++) { long v = f(_outcomes[i]); if (v > m) m = v; }
            return m;
        }

        private static int At(int[] a, int i) { return i >= 0 && i < a.Length ? a[i] : 0; }

        /// <summary>每次运行的平均值，保留一位小数（整数运算）。</summary>
        private string Avg(long total)
        {
            if (_outcomes.Count == 0) return "0.0";
            long x = total * 10 / _outcomes.Count;
            return (x / 10).ToString(CultureInfo.InvariantCulture) + "." + (x % 10).ToString(CultureInfo.InvariantCulture);
        }

        private static string Share(long part, long whole)
        {
            return whole <= 0 ? "-" : Pct((int)(part * 1000 / whole));
        }

        private string DemographyText()
        {
            StringBuilder b = new StringBuilder();
            long deaths = Total(delegate(SettlementOutcome o) { return o.DeathsTallied; });
            b.AppendLine("--- 死亡（读生命周期已记录的死因链；总数 = " + deaths + "，平均每次 " + Avg(deaths) + "）---");
            for (int c = 0; c < Cause.Count; c++)
            {
                int cc = c;
                long primary = Total(delegate(SettlementOutcome o) { return At(o.DeathsByCause, cc); });
                long inChain = Total(delegate(SettlementOutcome o) { return At(o.DeathsCauseInChain, cc); });
                b.AppendLine("  死因 " + CauseNames[c] + ": 首位 " + primary + " (" + Share(primary, deaths) + ")  链内任一位 " + inChain + " (" + Share(inChain, deaths) + ")");
            }
            for (int k = 0; k < 3; k++)
            {
                int kk = k;
                long n = Total(delegate(SettlementOutcome o) { return At(o.DeathsByBand, kk); });
                b.AppendLine("  年龄段 " + BandNames[k] + ": " + n + " (" + Share(n, deaths) + ")");
            }
            long ageSum = Total(delegate(SettlementOutcome o) { return o.DeathAgeYearsSum; });
            b.AppendLine("  平均死亡年龄: " + (deaths == 0 ? "-" : (ageSum * 10 / deaths / 10).ToString(CultureInfo.InvariantCulture) + "." + (ageSum * 10 / deaths % 10).ToString(CultureInfo.InvariantCulture)));
            long collapse = Total(delegate(SettlementOutcome o) { return o.DeathsCollapseTermActive; });
            long collapseNone = Total(delegate(SettlementOutcome o) { return o.DeathsCollapseNoDisease; });
            long active = Total(delegate(SettlementOutcome o) { return o.DeathsWithActiveDisease; });
            long activeResp = Total(delegate(SettlementOutcome o) { return o.DeathsWithActiveRespiratory; });
            b.AppendLine("  死亡时健康崩溃项在起作用: " + collapse + " (" + Share(collapse, deaths) + ")  其中当时无任何活动疾病: " + collapseNone + " (" + Share(collapseNone, deaths) + ")");
            b.AppendLine("  死亡时有活动疾病: " + active + " (" + Share(active, deaths) + ")  其中呼吸道: " + activeResp + " (" + Share(activeResp, deaths) + ")");
            long df = Total(delegate(SettlementOutcome o) { return o.DeathsDuringFoodDeficit; });
            long du = Total(delegate(SettlementOutcome o) { return o.DeathsDuringFuelDeficit; });
            long dw = Total(delegate(SettlementOutcome o) { return o.DeathsDuringWaterDeficit; });
            b.AppendLine("  死亡当天食物不足: " + df + " (" + Share(df, deaths) + ")  燃料不足: " + du + " (" + Share(du, deaths) + ")  安全水不足: " + dw + " (" + Share(dw, deaths) + ")");

            b.AppendLine("--- 发病（读记录系统的未结束发病事件的变化）---");
            long onsets = Total(delegate(SettlementOutcome o) { return o.IllnessOnsets; });
            b.AppendLine("  发病总数: " + onsets + "，平均每次 " + Avg(onsets));
            for (int d = 0; d < DiseaseNames.Length; d++)
            {
                int dd = d;
                long n = Total(delegate(SettlementOutcome o) { return At(o.OnsetsByDisease, dd); });
                b.AppendLine("  " + DiseaseNames[d] + ": " + n + " (" + Share(n, onsets) + ")");
            }
            StringBuilder years = new StringBuilder();
            for (int y = 0; y < _scenario.Years; y++)
            {
                int yy = y;
                long n = Total(delegate(SettlementOutcome o) { return At(o.RespiratoryOnsetsByYear, yy); });
                years.Append(' ').Append(Avg(n));
            }
            b.AppendLine("  呼吸道发病，每次运行按年平均:" + years);

            b.AppendLine("--- 资源不足（读健康模型当天的实际满足度）---");
            AppendDeficit(b, "食物", delegate(SettlementOutcome o) { return o.FoodDeficitDays; }, delegate(SettlementOutcome o) { return o.MaxFoodDeficitStreak; });
            AppendDeficit(b, "燃料", delegate(SettlementOutcome o) { return o.FuelDeficitDays; }, delegate(SettlementOutcome o) { return o.MaxFuelDeficitStreak; });
            AppendDeficit(b, "安全水（目前没有系统写入，恒为参数值）", delegate(SettlementOutcome o) { return o.WaterDeficitDays; }, delegate(SettlementOutcome o) { return o.MaxWaterDeficitStreak; });

            b.AppendLine("--- 出生漏斗（按 Births() 的判断顺序，用每天结束时的权威状态重放）---");
            long hd = Total(delegate(SettlementOutcome o) { return o.HouseholdDays; });
            b.AppendLine("  适龄成年人·日: " + Total(delegate(SettlementOutcome o) { return o.FertileAdultDays; }));
            b.AppendLine("  家户·日: " + hd);
            long elig = Total(delegate(SettlementOutcome o) { return o.EligibleHouseholdDays; });
            b.AppendLine("  合格家户·日（同户适龄成年人 ≥ 2，不计其他门槛）: " + elig + " (" + Share(elig, hd) + ")");
            b.AppendLine("  被挡: 预留位用完 " + Total(delegate(SettlementOutcome o) { return o.BlockedReserve; })
                + "  生育间隔 " + Total(delegate(SettlementOutcome o) { return o.BlockedSpacing; })
                + "  适龄成年人不足 " + Total(delegate(SettlementOutcome o) { return o.BlockedInsufficientAdults; })
                + "  家户人数上限 " + Total(delegate(SettlementOutcome o) { return o.BlockedHouseholdMax; })
                + "  概率为零 " + Total(delegate(SettlementOutcome o) { return o.BlockedZeroChance; }));
            long attempts = Total(delegate(SettlementOutcome o) { return o.BirthAttempts; });
            long births = Total(delegate(SettlementOutcome o) { return o.FunnelBirths; });
            b.AppendLine("  通过所有门槛、掷了骰子的家户·日: " + attempts + "  其中出生: " + births + "（与出生账本一致才可信，见测试）");
            b.AppendLine("  同日有迁入/迁出而漏斗可能失真的天数: " + Total(delegate(SettlementOutcome o) { return o.FunnelUncertainDays; }));
            return b.ToString();
        }

        private void AppendDeficit(StringBuilder b, string name, Field days, Field streak)
        {
            long total = Total(days);
            long[] sorted = Sorted(streak);
            long maxStreak = sorted.Length == 0 ? 0 : sorted[sorted.Length - 1];
            int runsWith = 0;
            for (int i = 0; i < _outcomes.Count; i++) { if (days(_outcomes[i]) > 0) runsWith++; }
            b.AppendLine("  " + name + ": 不足天数合计 " + total + "，平均每次 " + Avg(total) + "，有不足的运行 " + runsWith + "/" + _outcomes.Count + "，最长连续 " + maxStreak + "（中位 " + Percentile(sorted, 50) + "）");
        }

        private void AppendStat(StringBuilder b, string name, Field f)
        {
            long[] v = Sorted(f);
            long sum = 0;
            for (int i = 0; i < v.Length; i++) sum += v[i];
            long mean10 = v.Length == 0 ? 0 : sum * 10 / v.Length;
            b.Append(name).Append(": 平均 ").Append(mean10 / 10).Append('.').Append(mean10 % 10)
                .Append(" 最小 ").Append(v.Length == 0 ? 0 : v[0])
                .Append(" P10 ").Append(Percentile(v, 10))
                .Append(" 中位 ").Append(Percentile(v, 50))
                .Append(" P90 ").Append(Percentile(v, 90))
                .Append(" 最大 ").Append(v.Length == 0 ? 0 : v[v.Length - 1]).AppendLine();
        }

        private static void Num(StringBuilder b, string name, long value, bool comma)
        {
            b.Append('"').Append(name).Append("\": ").Append(value.ToString(CultureInfo.InvariantCulture));
            if (comma) b.Append(", ");
        }

        private void JsonStat(StringBuilder b, string name, Field f, bool comma)
        {
            long[] v = Sorted(f);
            long sum = 0;
            for (int i = 0; i < v.Length; i++) sum += v[i];
            b.Append("    \"").Append(name).Append("\": {");
            Num(b, "sum", sum, true);
            Num(b, "min", v.Length == 0 ? 0 : v[0], true);
            Num(b, "p10", Percentile(v, 10), true);
            Num(b, "median", Percentile(v, 50), true);
            Num(b, "p90", Percentile(v, 90), true);
            Num(b, "max", v.Length == 0 ? 0 : v[v.Length - 1], false);
            b.Append('}').AppendLine(comma ? "," : "");
        }

        public string ToJson()
        {
            StringBuilder b = new StringBuilder();
            b.AppendLine("{");
            b.Append("  \"scenario\": \"").Append(_scenario.Id).AppendLine("\",");
            b.Append("  \"years\": ").Append(_scenario.Years).AppendLine(",");
            b.Append("  \"runs\": ").Append(_outcomes.Count).AppendLine(",");
            b.Append("  \"survived\": ").Append(Survived).AppendLine(",");
            b.Append("  \"victories\": ").Append(Victories).AppendLine(",");
            b.Append("  \"slots_exhausted_runs\": ").Append(Count(delegate(SettlementOutcome o) { return o.SlotsExhaustedDay >= 0; })).AppendLine(",");
            b.Append("  \"extinctions\": ").Append(Extinctions).AppendLine(",");
            b.Append("  \"survival_permille\": ").Append(Permille(Survived)).AppendLine(",");
            b.Append("  \"victory_permille\": ").Append(Permille(Victories)).AppendLine(",");
            b.AppendLine("  \"stats\": {");
            JsonStat(b, "initial_population", delegate(SettlementOutcome o) { return o.InitialPopulation; }, true);
            JsonStat(b, "final_population", delegate(SettlementOutcome o) { return o.FinalPopulation; }, true);
            JsonStat(b, "peak_population", delegate(SettlementOutcome o) { return o.PeakPopulation; }, true);
            JsonStat(b, "births", delegate(SettlementOutcome o) { return o.Births; }, true);
            JsonStat(b, "deaths", delegate(SettlementOutcome o) { return o.Deaths; }, true);
            JsonStat(b, "migration_in", delegate(SettlementOutcome o) { return o.MigrationIn; }, true);
            JsonStat(b, "migration_out", delegate(SettlementOutcome o) { return o.MigrationOut; }, true);
            JsonStat(b, "households", delegate(SettlementOutcome o) { return o.Households; }, true);
            JsonStat(b, "free_slots", delegate(SettlementOutcome o) { return o.FreeSlots; }, true);
            JsonStat(b, "survival_days", delegate(SettlementOutcome o) { return o.SurvivalDays; }, true);
            JsonStat(b, "shortage_days", delegate(SettlementOutcome o) { return o.ShortageDays; }, true);
            JsonStat(b, "major_shortages", delegate(SettlementOutcome o) { return o.MajorShortages; }, true);
            JsonStat(b, "floods", delegate(SettlementOutcome o) { return o.Floods; }, true);
            JsonStat(b, "outbreaks", delegate(SettlementOutcome o) { return o.Outbreaks; }, true);
            JsonStat(b, "teacher_days", delegate(SettlementOutcome o) { return o.TeacherDays; }, true);
            JsonStat(b, "skill_gain", delegate(SettlementOutcome o) { return o.SkillGain; }, true);
            JsonStat(b, "expeditions", delegate(SettlementOutcome o) { return o.Expeditions; }, true);
            JsonStat(b, "trades", delegate(SettlementOutcome o) { return o.Trades; }, false);
            b.AppendLine("  },");
            b.AppendLine("  \"demography\": {");
            b.Append("    ");
            Num(b, "deaths_tallied", Total(delegate(SettlementOutcome o) { return o.DeathsTallied; }), true);
            Num(b, "death_age_years_sum", Total(delegate(SettlementOutcome o) { return o.DeathAgeYearsSum; }), true);
            Num(b, "deaths_collapse_term_active", Total(delegate(SettlementOutcome o) { return o.DeathsCollapseTermActive; }), true);
            Num(b, "deaths_collapse_no_active_disease", Total(delegate(SettlementOutcome o) { return o.DeathsCollapseNoDisease; }), true);
            Num(b, "deaths_with_active_disease", Total(delegate(SettlementOutcome o) { return o.DeathsWithActiveDisease; }), true);
            Num(b, "deaths_with_active_respiratory", Total(delegate(SettlementOutcome o) { return o.DeathsWithActiveRespiratory; }), true);
            Num(b, "deaths_during_food_deficit", Total(delegate(SettlementOutcome o) { return o.DeathsDuringFoodDeficit; }), true);
            Num(b, "deaths_during_fuel_deficit", Total(delegate(SettlementOutcome o) { return o.DeathsDuringFuelDeficit; }), true);
            Num(b, "deaths_during_water_deficit", Total(delegate(SettlementOutcome o) { return o.DeathsDuringWaterDeficit; }), false);
            b.AppendLine(",");
            for (int c = 0; c < Cause.Count; c++)
            {
                int cc = c;
                b.Append("    ");
                Num(b, "death_primary_" + CauseNames[c].Replace("(", "_").Replace(")", ""), Total(delegate(SettlementOutcome o) { return At(o.DeathsByCause, cc); }), true);
                Num(b, "death_in_chain_" + CauseNames[c].Replace("(", "_").Replace(")", ""), Total(delegate(SettlementOutcome o) { return At(o.DeathsCauseInChain, cc); }), false);
                b.AppendLine(",");
            }
            for (int k = 0; k < 3; k++)
            {
                int kk = k;
                b.Append("    ");
                Num(b, "deaths_band_" + BandNames[k], Total(delegate(SettlementOutcome o) { return At(o.DeathsByBand, kk); }), false);
                b.AppendLine(",");
            }
            for (int d = 0; d < DiseaseNames.Length; d++)
            {
                int dd = d;
                b.Append("    ");
                Num(b, "onsets_" + DiseaseNames[d], Total(delegate(SettlementOutcome o) { return At(o.OnsetsByDisease, dd); }), false);
                b.AppendLine(",");
            }
            for (int y = 0; y < _scenario.Years; y++)
            {
                int yy = y;
                b.Append("    ");
                Num(b, "respiratory_onsets_year_" + (y + 1), Total(delegate(SettlementOutcome o) { return At(o.RespiratoryOnsetsByYear, yy); }), false);
                b.AppendLine(",");
            }
            b.Append("    ");
            Num(b, "food_deficit_days", Total(delegate(SettlementOutcome o) { return o.FoodDeficitDays; }), true);
            Num(b, "fuel_deficit_days", Total(delegate(SettlementOutcome o) { return o.FuelDeficitDays; }), true);
            Num(b, "water_deficit_days", Total(delegate(SettlementOutcome o) { return o.WaterDeficitDays; }), true);
            Num(b, "max_food_deficit_streak", MaxOf(delegate(SettlementOutcome o) { return o.MaxFoodDeficitStreak; }), true);
            Num(b, "max_fuel_deficit_streak", MaxOf(delegate(SettlementOutcome o) { return o.MaxFuelDeficitStreak; }), true);
            Num(b, "max_water_deficit_streak", MaxOf(delegate(SettlementOutcome o) { return o.MaxWaterDeficitStreak; }), false);
            b.AppendLine(",");
            b.Append("    ");
            Num(b, "fertile_adult_days", Total(delegate(SettlementOutcome o) { return o.FertileAdultDays; }), true);
            Num(b, "household_days", Total(delegate(SettlementOutcome o) { return o.HouseholdDays; }), true);
            Num(b, "eligible_household_days", Total(delegate(SettlementOutcome o) { return o.EligibleHouseholdDays; }), true);
            Num(b, "birth_attempts", Total(delegate(SettlementOutcome o) { return o.BirthAttempts; }), true);
            Num(b, "funnel_births", Total(delegate(SettlementOutcome o) { return o.FunnelBirths; }), true);
            Num(b, "blocked_reserve", Total(delegate(SettlementOutcome o) { return o.BlockedReserve; }), true);
            Num(b, "blocked_spacing", Total(delegate(SettlementOutcome o) { return o.BlockedSpacing; }), true);
            Num(b, "blocked_insufficient_adults", Total(delegate(SettlementOutcome o) { return o.BlockedInsufficientAdults; }), true);
            Num(b, "blocked_household_max", Total(delegate(SettlementOutcome o) { return o.BlockedHouseholdMax; }), true);
            Num(b, "blocked_zero_chance", Total(delegate(SettlementOutcome o) { return o.BlockedZeroChance; }), true);
            Num(b, "funnel_uncertain_days", Total(delegate(SettlementOutcome o) { return o.FunnelUncertainDays; }), false);
            b.AppendLine();
            b.AppendLine("  },");
            int width;
            int[] h = FinalPopulationHistogram(out width);
            b.Append("  \"final_population_histogram\": {\"bucket_width\": ").Append(width).Append(", \"counts\": [");
            for (int i = 0; i < h.Length; i++) { if (i > 0) b.Append(", "); b.Append(h[i]); }
            b.AppendLine("]},");
            b.AppendLine("  \"seeds\": [");
            for (int i = 0; i < _outcomes.Count; i++)
            {
                SettlementOutcome o = _outcomes[i];
                b.Append("    {");
                Num(b, "seed", (long)o.Seed, true);
                Num(b, "survived", o.Survived ? 1 : 0, true);
                Num(b, "victory", o.Victory ? 1 : 0, true);
                Num(b, "initial", o.InitialPopulation, true);
                Num(b, "final", o.FinalPopulation, true);
                Num(b, "peak", o.PeakPopulation, true);
                Num(b, "births", o.Births, true);
                Num(b, "deaths", o.Deaths, true);
                Num(b, "in", o.MigrationIn, true);
                Num(b, "out", o.MigrationOut, true);
                Num(b, "shortage_days", o.ShortageDays, true);
                Num(b, "major_shortages", o.MajorShortages, false);
                b.Append('}').AppendLine(i + 1 < _outcomes.Count ? "," : "");
            }
            b.AppendLine("  ]");
            b.AppendLine("}");
            return b.ToString();
        }
    }
}
