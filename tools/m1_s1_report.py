#!/usr/bin/env python3
"""
S1 调参报告的数据生成脚本。只读取 m1_ref.py 与 content/*.json，不含任何新的模型逻辑。
用法：python3 tools/m1_s1_report.py <section> [选项]
section: floods | terrain | tendency | forecast | signs | trace | land | sens | kinds | digests | independence
"""
import collections
import statistics
import sys
import os

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import m1_ref as m  # noqa: E402

N_SEEDS = 300
N_YEARS = 30


def pct(a, b):
    return "%5.1f%%" % (100.0 * a / b) if b else "   -  "


def med(xs):
    return statistics.median(xs) if xs else 0


def run_all(P, seeds=range(1, N_SEEDS + 1), years=N_YEARS, **kw):
    for s in seeds:
        yield s, m.run_years(s, years, P, **kw)


def streaks(flags):
    out, run = [], 0
    for f in flags:
        if f:
            run += 1
        elif run:
            out.append(run)
            run = 0
    if run:
        out.append(run)
    return out


# ---------------------------------------------------------------------------

def sec_floods(P):
    W = P["water"]
    total = 0
    stage_cls = collections.Counter()      # 全部年份按「水位等级」
    flood_years = 0
    near_years = 0
    flood_by_stage_cls = collections.Counter()
    sev = collections.defaultdict(list)     # 洪水年的连续严重程度指标
    by_cls_extent = collections.defaultdict(list)
    by_cls_days = collections.defaultdict(list)
    peak_season = collections.Counter()
    event_season = collections.Counter()
    event_cls = collections.Counter()
    event_days, event_extent = [], []
    run_hist = collections.Counter()
    serious_runs = collections.Counter()
    longest = []
    next_after_flood = [0, 0]
    next_after_quiet = [0, 0]
    gap = []
    spring_share = [0, 0]
    all_events = 0
    never = 0
    for s, r in run_all(P):
        flags = [y["flood"] for y in r["years"]]
        sflags = [y["flood"] and y["class"] >= 2 for y in r["years"]]
        for k in streaks(flags):
            run_hist[k] += 1
        for k in streaks(sflags):
            serious_runs[k] += 1
        longest.append(max(streaks(flags), default=0))
        if not any(flags):
            never += 1
        last = None
        for i, y in enumerate(r["years"]):
            total += 1
            c = y["class"]
            stage_cls[c] += 1
            if y["near_flood"]:
                near_years += 1
            if y["flood"]:
                flood_years += 1
                flood_by_stage_cls[c] += 1
                by_cls_extent[c].append(y["max_extent"])
                by_cls_days[c].append(y["flood_days"])
                for key in ("peak_stage", "peak_q", "max_extent", "max_depth", "flood_days", "cell_days", "depth_cell_days"):
                    sev[key].append(y[key])
                peak_season[y["peak_doy"] // 90] += 1
                spring_share[1] += 1
                if y["peak_doy"] < 90:
                    spring_share[0] += 1
                if last is not None:
                    gap.append(i - last)
                last = i
            if i + 1 < len(r["years"]):
                tgt = next_after_flood if flags[i] else next_after_quiet
                tgt[1] += 1
                if flags[i + 1]:
                    tgt[0] += 1
        for e in r["events"]:
            all_events += 1
            event_season[(e["peak_g"] % m.DAYS) // 90] += 1
            event_cls[m.flood_class(e["peak_stage"], W)] += 1
            event_days.append(e["days"])
            event_extent.append(e["max_extent"])
    nf = flood_years
    print("### 样本：%d 个种子 × %d 年 = %d 个种子年（不含预热年）" % (N_SEEDS, N_YEARS, total))
    print("\n#### 定义（S2-0）")
    print("- **洪水日** = 至少一个非河道格被河水漫溢；**洪水年** = 该年至少有一个洪水日。")
    print("- **严重程度** = 连续指标（峰值水位、峰值流量、最大淹没格数、最大水深、洪水天数、淹没格·日、水深·格·日），不是 yes/no。")
    print("- **水位等级**（无 / 普通 / 较严重 / 严重）只是由年内峰值水位派生的分类，用于预报与展示，不再等同于「洪水」。")
    print("\n#### 洪水年 vs 水位等级")
    print("| 类别 | 年数 | 比例 |")
    print("|---|---|---|")
    print("| 洪水年（至少一格被淹） | %d | %s |" % (nf, pct(nf, total).strip()))
    print("| 水位超过满槽但没有任何格被淹（近漫溢） | %d | %s |" % (near_years, pct(near_years, total).strip()))
    print("| 其余（水位 ≤ 满槽） | %d | %s |" % (total - nf - near_years, pct(total - nf - near_years, total).strip()))
    print("\n#### 水位等级（全部年份，按年内最高水位）")
    print("| 等级 | 水位定义 (mm) | 年数 | 比例 | 其中洪水年 | 年最高水位均值 mm |")
    print("|---|---|---|---|---|---|")
    defs = ["≤ %d" % W["flood"]["bankfull_mm"],
            "%d – %d" % (W["flood"]["bankfull_mm"], W["flood"]["ordinary_max_stage_mm"]),
            "%d – %d" % (W["flood"]["ordinary_max_stage_mm"], W["flood"]["serious_max_stage_mm"]),
            "> %d" % W["flood"]["serious_max_stage_mm"]]
    means = {}
    for c in range(4):
        means[c] = []
    for s, r in run_all(P, range(1, 61)):
        for y in r["years"]:
            means[y["class"]].append(y["peak_stage"])
    for c in range(4):
        print("| %s | %s | %d | %s | %d | %d |" % (m.STAGE_NAMES[c], defs[c], stage_cls[c], pct(stage_cls[c], total).strip(),
                                                   flood_by_stage_cls[c], statistics.mean(means[c]) if means[c] else 0))
    print("\n换算成一局：30 年平均 %.1f 个洪水年，50 年平均 %.1f 个；300 个种子里有 %d 个种子 30 年内从未发生洪水。" % (
        30.0 * nf / total, 50.0 * nf / total, never))
    print("\n#### 严重程度的连续指标（仅洪水年；n=%d）" % nf)
    print("| 指标 | 均值 | 中位数 | p90 | 最大 |")
    print("|---|---|---|---|---|")
    names = [("peak_stage", "峰值水位 mm"), ("peak_q", "峰值流量（0.1 mm/日）"), ("max_extent", "最大淹没格数"),
             ("max_depth", "最大水深 mm"), ("flood_days", "洪水天数"), ("cell_days", "淹没格·日"), ("depth_cell_days", "水深·格·日（mm）")]
    for key, label in names:
        xs = sorted(sev[key])
        print("| %s | %.1f | %d | %d | %d |" % (label, statistics.mean(xs), xs[len(xs) // 2], xs[int(len(xs) * 0.9)], xs[-1]))
    print("\n#### 淹没格数（非河道淹没格；全图河漫滩约 306 格；仅洪水年，按水位等级分）")
    print("| 水位等级 | 洪水年数 | 平均 | 中位数 | 最大 | 平均洪水天数 |")
    print("|---|---|---|---|---|---|")
    for c in (1, 2, 3):
        e = by_cls_extent[c]
        if e:
            print("| %s | %d | %.1f | %d | %d | %.1f |" % (m.STAGE_NAMES[c], len(e), statistics.mean(e), med(e), max(e), statistics.mean(by_cls_days[c])))
    allx = sev["max_extent"]
    print("| 全部洪水年 | %d | %.1f | %d | %d | - |" % (len(allx), statistics.mean(allx), med(allx), max(allx)))
    print("\n#### 洪水发生的季节（按年内最高水位日 / 按洪水事件的峰值日）")
    print("| 季节 | 洪水年（按年峰值） | 洪水事件（按事件峰值） |")
    print("|---|---|---|")
    for i in range(4):
        print("| %s | %d (%s) | %d (%s) |" % (m.SEASONS[i], peak_season[i], pct(peak_season[i], sum(peak_season.values())).strip(),
                                            event_season[i], pct(event_season[i], all_events).strip()))
    print("\n洪水事件总数 %d；平均每个洪水年 %.2f 次；事件持续天数 中位 %d 最长 %d；事件最大淹没格 中位 %d 最大 %d" % (
        all_events, all_events / max(1, nf), med(event_days), max(event_days), med(event_extent), max(event_extent)))
    print("事件按峰值水位分级：" + "，".join("%s %d" % (m.STAGE_NAMES[c], event_cls[c]) for c in (1, 2, 3)))
    print("\n#### 连续洪水年份（各种子 30 年序列内；洪水年按新定义）")
    print("| 连续长度 | 出现次数（任意洪水年） | 出现次数（仅较严重及以上） |")
    print("|---|---|---|")
    for k in range(1, max(list(run_hist) + list(serious_runs) + [1]) + 1):
        print("| %d 年 | %d | %d |" % (k, run_hist[k], serious_runs[k]))
    print("\n各种子最长连续洪水年数：均值 %.2f，最大 %d；从未发生洪水的种子 %d / %d" % (
        statistics.mean(longest), max(longest), never, N_SEEDS))
    print("洪水年之间的间隔（年）：均值 %.2f 中位 %d" % (statistics.mean(gap), med(gap)))
    print("P(次年有洪水 | 今年有洪水) = %s；P(次年有洪水 | 今年没有) = %s" % (
        pct(*next_after_flood).strip(), pct(*next_after_quiet).strip()))
    print("洪水年中，年内最高水位出现在春季的比例：%s" % pct(*spring_share).strip())


def sec_terrain(P):
    seeds_ok = collections.Counter()
    fails = []
    for s in range(1, N_SEEDS + 1):
        T = m.gen_terrain(s, P)
        for k, (ok, note) in m.validate_terrain(T, P).items():
            if ok:
                seeds_ok[k] += 1
            else:
                fails.append((s, k, note))
    print("### 地形结构校验（%d 个种子）" % N_SEEDS)
    print("| 校验项 | 通过种子数 |")
    print("|---|---|")
    for k in m.validate_terrain(m.gen_terrain(1, P), P):
        print("| %s | %d / %d |" % (k, seeds_ok[k], N_SEEDS))
    if fails:
        print("\n失败样例：", fails[:5])
    # 洪水连通性：对每个种子、一系列水位验证
    bad = mono = 0
    checked = 0
    W = P["water"]
    for s in range(1, 101):
        T = m.gen_terrain(s, P)
        wg = m.WaterGrid(T, P)
        prev = None
        for stage in range(1500, 4401, 100):
            ext = {}
            wg.wet = {}
            wg.update(stage)
            ext = dict(wg.wet)
            # 独立检验：只允许经过已淹没格从河道走到每个淹没格
            seen = set(T.river_cells)
            stack = list(T.river_cells)
            reach = 0
            while stack:
                c = stack.pop()
                for n in T.nbrs[c]:
                    if n in ext and n not in seen:
                        seen.add(n)
                        reach += 1
                        stack.append(n)
            checked += 1
            if reach != len(ext):
                bad += 1
            if prev is not None and not set(prev).issubset(set(ext)):
                mono += 1
            prev = ext
    print("\n洪水连通性：100 个种子 × 30 个水位（1500–4400 mm）共 %d 次检验，淹没格无法经淹没格连回河道的次数 = %d；" % (checked, bad))
    print("水位升高时淹没范围不是上一水位范围的超集的次数 = %d" % mono)
    for seed in (20261031, 7, 123):
        T = m.gen_terrain(seed, P)
        print("\n#### seed=%d  （~ 河道  . 河漫滩  = 台地  f 森林  ^ 丘陵）" % seed)
        for i, l in enumerate(m.ascii_terrain(T)):
            print("%2d %s" % (i, l))
        if seed == 20261031:
            print("\n#### 相对河床高度（米，+ 表示 ≥10）")
            for i, l in enumerate(m.ascii_rel(T)):
                print("%2d %s" % (i, l))
            print("\n#### 土壤（L 壤土  C 黏土  S 沙）")
            for i, l in enumerate(m.ascii_soil(T)):
                print("%2d %s" % (i, l))


def sec_tendency(P):
    ww = P["climate"]["tendency"]["wet_range_permille"]
    ext = ww * P["climate"]["tendency"]["extreme_fraction_permille"] // 1000
    wets, warms = [], []
    runs_with = 0
    for s in range(1, N_SEEDS + 1):
        t = m.tendency_all(s, N_YEARS + 1, P)[1:]
        wets += [x[1] for x in t]
        warms += [x[0] for x in t]
        for k in streaks([abs(x[1]) >= ext for x in t]):
            if k >= 2:
                runs_with += 1
    print("湿度倾向（permille）：均值 %.1f 标准差 %.1f 范围 [%d, %d]" % (statistics.mean(wets), statistics.pstdev(wets), min(wets), max(wets)))
    print("温暖倾向（0.1℃）：均值 %.1f 标准差 %.1f 范围 [%d, %d]" % (statistics.mean(warms), statistics.pstdev(warms), min(warms), max(warms)))
    n_ext = sum(1 for x in wets if abs(x) >= ext)
    print("湿度倾向「极端」(|值| ≥ %d) 的年份比例：%s；连续 ≥2 年的极端段数（规则 max_consecutive_extreme=%d）= %d" % (
        ext, pct(n_ext, len(wets)).strip(), P["climate"]["tendency"]["max_consecutive_extreme"], runs_with))
    P2 = m.load_params({"climate.tendency.max_consecutive_extreme": 99})
    runs_wo = 0
    for s in range(1, N_SEEDS + 1):
        t = m.tendency_all(s, N_YEARS + 1, P2)[1:]
        for k in streaks([abs(x[1]) >= ext for x in t]):
            if k >= 2:
                runs_wo += 1
    print("对照（关闭防连续规则）：连续 ≥2 年的极端段数 = %d" % runs_wo)
    # 倾向是否能提示洪水风险
    tern = collections.defaultdict(lambda: [0, 0])
    warm_tern = collections.defaultdict(lambda: [0, 0])
    for s, r in run_all(P, range(1, N_SEEDS + 1)):
        for y in r["years"]:
            w, wt = y["tend"][1], y["tend"][0]
            b = 0 if w < -100 else 2 if w > 100 else 1
            bw = 0 if wt < -7 else 2 if wt > 7 else 1
            tern[b][1] += 1
            warm_tern[bw][1] += 1
            if y["flood"]:
                tern[b][0] += 1
                warm_tern[bw][0] += 1
    print("\n| 当年湿度倾向 | 年数 | 有洪水的比例 |")
    print("|---|---|---|")
    for b, name in ((0, "偏干 (< -100)"), (1, "正常"), (2, "偏湿 (> +100)")):
        print("| %s | %d | %s |" % (name, tern[b][1], pct(*tern[b]).strip()))
    print("\n| 当年温暖倾向 | 年数 | 有洪水的比例 |")
    print("|---|---|---|")
    for b, name in ((0, "偏冷 (< -0.7℃)"), (1, "正常"), (2, "偏暖 (> +0.7℃)")):
        print("| %s | %d | %s |" % (name, warm_tern[b][1], pct(*warm_tern[b]).strip()))


def sec_forecast(P):
    W = P["water"]
    rows = []
    mism = 0
    for s in range(1, N_SEEDS + 1):
        for y, r in enumerate(m.spring_forecast_check(s, N_YEARS, P), 1):
            if r[2] != r[3]:
                mism += 1
            rows.append((s, y) + r)
    total = len(rows)
    print("### T8（技术正确性）：干跑预报 == 实际春季最大水位")
    print("检验 %d 个种子年；水位（mm）不一致 %d 个；等级不一致 %d 个" % (total, mism, sum(1 for r in rows if r[2] != r[3])))
    spring_cls = collections.Counter(r[3] for r in rows)
    print("\n春季最高水位等级分布：" + "，".join("%s %d (%s)" % (m.STAGE_NAMES[c], spring_cls[c], pct(spring_cls[c], total).strip()) for c in range(4)))
    print("\n### 老人预报（设计层）：对春季最高水位的带噪估计，按老人的经验年数")
    print("| 经验年数 | 估计误差幅度（±mm） | 总体说对 | **有洪水的年份被提前说中**（召回） | 说「有洪水」时真的有（精确率） | 较严重及以上被漏报 | 无洪水年被误报为有洪水 |")
    print("|---|---|---|---|---|---|---|")
    mats = {}
    for e in (0, 3, 8, 15, 30):
        conf = [[0] * 4 for _ in range(4)]
        for s, y, c_dry, c_act, pre, act in rows:
            _, fc, sd = m.elder_forecast(s, y, act, e, P)
            conf[c_act][fc] += 1
        mats[e] = conf
        n = sum(sum(r) for r in conf)
        right = sum(conf[i][i] for i in range(4))
        fl_n = sum(sum(conf[i]) for i in (1, 2, 3))
        fl_hit = sum(conf[i][j] for i in (1, 2, 3) for j in (1, 2, 3))
        said_fl = sum(conf[i][j] for i in range(4) for j in (1, 2, 3))
        said_fl_true = fl_hit
        ser_n = sum(conf[2]) + sum(conf[3])
        ser_miss = sum(conf[i][j] for i in (2, 3) for j in (0, 1))
        none_n = sum(conf[0])
        false_alarm = sum(conf[0][j] for j in (1, 2, 3))
        print("| %d | ±%d | %s | %s | %s | %s | %s |" % (e, m.elder_noise_sd(e, P), pct(right, n).strip(), pct(fl_hit, fl_n).strip(),
                                                      pct(said_fl_true, said_fl).strip(), pct(ser_miss, ser_n).strip(), pct(false_alarm, none_n).strip()))
    print("\n对照：永远回答「无洪水」的总体准确率 = %s（总体准确率不能单独作为预报好坏的标准，因为 %s 的年份本来就没有洪水）" % (pct(spring_cls[0], total).strip(), pct(spring_cls[0], total).strip()))
    for e in (3, 15):
        conf = mats[e]
        print("\n经验 %d 年的混淆矩阵（行=实际，列=老人预报）：" % e)
        print("| 实际＼预报 | 无 | 普通 | 较严重 | 严重 |")
        print("|---|---|---|---|---|")
        for i in range(4):
            print("| %s | %d | %d | %d | %d |" % ((m.STAGE_NAMES[i],) + tuple(conf[i])))
    # 同一个老人在一年内的表现示例
    print("\n同一个种子前 12 年（seed=1）：实际春季最高水位 vs 经验 3 年 / 15 年老人的估计（mm → 预报）")
    print("| 年 | 实际水位 | 实际等级 | 经验3年 估计→预报 | 经验15年 估计→预报 |")
    print("|---|---|---|---|---|")
    for s, y, c_dry, c_act, pre, act in rows[:12]:
        a = m.elder_forecast(s, y, act, 3, P)
        b = m.elder_forecast(s, y, act, 15, P)
        print("| %d | %d | %s | %d → %s | %d → %s |" % (y, act, m.STAGE_NAMES[c_act], a[0], m.STAGE_NAMES[a[1]], b[0], m.STAGE_NAMES[b[1]]))


def sec_signs(P):
    names = ["强降雨（≥%.0f mm/日）" % (P["climate"]["signs"]["heavy_rain_01mm"] / 10.0),
             "强融雪（≥%.0f mm/日）" % (P["climate"]["signs"]["strong_melt_01mm"] / 10.0),
             "严寒（日均温 ≤ %.0f ℃）" % (P["climate"]["signs"]["hard_frost_01c"] / 10.0)]
    L = P["climate"]["signs"]["lead_days"]
    agg = [[0, 0, 0, 0] for _ in range(3)]
    for s in range(1, 101):
        for k, v in enumerate(m.sign_stats(s, 10, P)):
            for i in range(4):
                agg[k][i] += v[i]
    print("### 短期征兆（预警窗口 %d 天；100 个种子 × 10 年 = 1000 年）" % L)
    print("| 征兆 | 事件窗口占全部天数 | 命中率（有事件时亮起） | 漏报率 | 误报率（无事件的日子里亮起） | 亮起时真的发生（精确率） | 每年平均亮起天数 | 其中误报 |")
    print("|---|---|---|---|---|---|---|---|")
    for k in range(3):
        td, hit, qd, fa = agg[k]
        shown = hit + fa
        print("| %s | %s | %s | %s | %s | %s | %.1f | %.1f |" % (
            names[k], pct(td, td + qd).strip(), pct(hit, td).strip(), pct(td - hit, td).strip(), pct(fa, qd).strip(),
            pct(hit, shown).strip(), shown / 1000.0, fa / 1000.0))
    # 征兆与洪水的关系
    flood_pre = collections.Counter()
    floods = 0
    base = collections.Counter()
    base_n = 0
    for s in range(1, 101):
        r = m.run_years(s, 10, P, arrays=True)
        aT, aP, aM = r["arrays"]
        for e in r["events"]:
            g0 = e["start"] - m.DAYS  # 数组从第 1 年开始
            if g0 < 6:
                continue
            floods += 1
            for kind in range(3):
                shown = False
                for d in range(g0 - 5, g0):
                    win = range(d + 1, d + L + 1)
                    sig = P["climate"]["signs"]
                    if kind == 0:
                        truth = any(aP[i] >= sig["heavy_rain_01mm"] for i in win)
                    elif kind == 1:
                        truth = any(aM[i] >= sig["strong_melt_01mm"] for i in win)
                    else:
                        truth = any(aT[i] <= sig["hard_frost_01c"] for i in win)
                    rr = m.roll(s, m.DOM_SIGN, m.DAYS + d, kind, 1000)
                    if (truth and rr < sig["detect_permille"][kind]) or ((not truth) and rr < sig["false_alarm_permille"][kind]):
                        shown = True
                if shown:
                    flood_pre[kind] += 1
    # 基线：任意一个 5 天窗口里「曾亮起」该征兆的比例
    base_hit = collections.Counter()
    base_n = 0
    for s in range(1, 41):
        r = m.run_years(s, 10, P, arrays=True)
        aT, aP, aM = r["arrays"]
        sig = P["climate"]["signs"]
        for g0 in range(6, len(aT) - 5, 5):
            base_n += 1
            for kind in range(3):
                shown = False
                for d in range(g0 - 5, g0):
                    win = range(d + 1, d + L + 1)
                    if kind == 0:
                        truth = any(aP[i] >= sig["heavy_rain_01mm"] for i in win)
                    elif kind == 1:
                        truth = any(aM[i] >= sig["strong_melt_01mm"] for i in win)
                    else:
                        truth = any(aT[i] <= sig["hard_frost_01c"] for i in win)
                    rr = m.roll(s, m.DOM_SIGN, m.DAYS + d, kind, 1000)
                    if (truth and rr < sig["detect_permille"][kind]) or ((not truth) and rr < sig["false_alarm_permille"][kind]):
                        shown = True
                if shown:
                    base_hit[kind] += 1
    print("\n洪水开始前 5 天内曾亮起的征兆（%d 次洪水事件），与「任意 5 天窗口」的基线对比：" % floods)
    print("| 征兆 | 洪水前 5 天内亮起 | 任意 5 天窗口内亮起（基线） |")
    print("|---|---|---|")
    for k in range(3):
        print("| %s | %s | %s |" % (names[k], pct(flood_pre[k], floods).strip(), pct(base_hit[k], base_n).strip()))


def sec_trace(P, pick="serious"):
    W = P["water"]
    best = None
    for s in range(1, 400):
        r = m.run_years(s, 30, P)
        for e in r["events"]:
            c = m.flood_class(e["peak_stage"], W)
            spring = (e["peak_g"] % m.DAYS) < 90
            if c == 2 and spring and e["days"] >= 6:
                if best is None or e["max_extent"] > best[1]["max_extent"]:
                    best = (s, e)
        if best and s > 60:
            break
    seed, ev = best
    r = m.run_years(seed, 30, P, daily=True)
    T = r["terrain"]
    d = {x["g"]: x for x in r["daily"]}
    g0, g1, gp = ev["start"], ev["end"], ev["peak_g"]
    print("### 选定事件：seed=%d  第 %d 年  持续 %d 天  峰值水位 %d mm（%s）  最大淹没 %d 格  最大水深 %d mm" % (
        seed, ev["year"], ev["days"], ev["peak_stage"], m.STAGE_NAMES[m.flood_class(ev["peak_stage"], W)], ev["max_extent"], ev["max_depth"]))
    print("年度倾向：温暖 %+.1f ℃，湿度 %+d‰" % (r["tend"][ev["year"]][0] / 10.0, r["tend"][ev["year"]][1]))
    lo, hi = g0 - 24, g1 + 24
    print("\n| 日期（年-月-日） | 日均温 ℃ | 降水 mm | 积雪 mm | 融雪 mm | 流量 | 水位 mm | 淹没格 | 积水格 | 最大水深 mm |")
    print("|---|---|---|---|---|---|---|---|---|---|")
    for g in range(lo, hi + 1):
        x = d[g]
        mark = ""
        if g == g0:
            mark = " ←开始漫溢"
        if g == gp:
            mark = " ←峰值"
        if g == g1:
            mark = " ←最后一个漫溢日"
        wd = max(x["wet_map"].values()) if x["wet_map"] else 0
        step = 2 if (g < g0 - 4 or g > g1 + 8) else 1
        if step == 2 and (g - lo) % 2:
            continue
        print("| %d-%02d-%02d | %.1f | %.1f | %.1f | %.1f | %.1f | %d | %d | %d | %d%s |" % (
            x["y"], x["doy"] // 30 + 1, x["doy"] % 30 + 1, x["T"] / 10.0, x["P"] / 10.0, x["snow"] / 10.0, x["melt"] / 10.0,
            x["Q"] / 10.0, x["stage"], x["extent"], x["wet"], wd, mark))
    def flood_map(g, title):
        wet = d[g]["wet_map"]
        print("\n%s（第 %d 年 %d 月 %d 日，水位 %d mm，淹没 %d 格，积水合计 %d 格）" % (
            title, d[g]["y"], d[g]["doy"] // 30 + 1, d[g]["doy"] % 30 + 1, d[g]["stage"], d[g]["extent"], d[g]["wet"]))
        for y in range(T.H):
            row = ""
            for x in range(T.W):
                c = y * T.W + x
                if T.river[c]:
                    row += "~"
                elif c in wet:
                    dep = wet[c] // 500
                    row += str(min(dep, 9))
                else:
                    row += m.CLASS_CHARS[T.cls[c]]
            print("%2d %s" % (y, row))
    print("\n图例：~ 河道；数字 = 水深（每格 500 mm，0 表示 < 0.5 m，9 表示 ≥ 4.5 m）；其余字符同地貌图")
    flood_map(g0, "【A】刚开始漫溢")
    flood_map(gp, "【B】峰值")
    mid = min(g1, gp + max(1, (g1 - gp) // 2))
    flood_map(mid, "【C】退水中途")
    flood_map(g1, "【D】最后一个漫溢日")
    # 退水后的积水
    after = g1 + 1
    n = 0
    while d[after]["wet"] > 0 and n < 40:
        after += 1
        n += 1
    flood_map(g1 + 1, "【E】河水回槽后第 1 天（残留积水）")
    print("\n河水回槽后积水完全排干用了 %d 天" % (after - g1 - 1))
    # 土地后果
    r2 = m.run_years(seed, 30, P, land=True)
    ld = r2["land"]
    print("\n该种子 30 年末，本事件淹没过的格子的土地标签与肥力变化（仅取本事件峰值淹没的前 8 格示例）")
    wet = d[gp]["wet_map"]
    cells = sorted(wet, key=lambda c: -wet[c])[:8]
    print("| 格 (x,y) | 地貌 | 土壤 | 峰值水深 mm | 标签（类型@tick,强度） |")
    print("|---|---|---|---|---|")
    for c in cells:
        tags = ", ".join("%s@%d,%d" % (m.TAG_NAMES[k], gg, st) for k, gg, st in ld.tags[c])
        print("| (%d,%d) | %s | %s | %d | %s |" % (c % T.W, c // T.W, m.CLASS_NAMES[T.cls[c]], m.SOIL_NAMES[T.soil[c]], wet[c], tags))
    return seed, ev


def sec_land(P):
    n = 12
    by_cls0 = collections.defaultdict(list)
    by_cls1 = collections.defaultdict(list)
    tag_total = collections.Counter()
    cells_total = 0
    ever_flooded = collections.Counter()
    cls_total = collections.Counter()
    silt_cells = scour_cells = 0
    fert_delta_flooded, fert_delta_dry = [], []
    ranges_ok = True
    cap_ok = True
    veg_by_month = [[] for _ in range(12)]
    moist_by_cls = collections.defaultdict(list)
    for s in range(1, n + 1):
        T = m.gen_terrain(s, P)
        l0 = m.Land(s, T, P)
        r = m.run_years(s, 30, P, T=T, land=True)
        ld = r["land"]
        N = T.W * T.H
        for c in range(N):
            cls_total[T.cls[c]] += 1
            cells_total += 1
            by_cls0[T.cls[c]].append(l0.fert[c])
            by_cls1[T.cls[c]].append(ld.fert[c])
            moist_by_cls[T.cls[c]].append(ld.moist[c])
            if not (0 <= ld.fert[c] <= 1000 and 0 <= ld.moist[c] <= 1000 and 0 <= ld.veg[c] <= 1000):
                ranges_ok = False
            if len(ld.tags[c]) > P["land"]["tags"]["max_per_cell"]:
                cap_ok = False
            kinds = {t[0] for t in ld.tags[c]}
            for t in ld.tags[c]:
                tag_total[t[0]] += 1
            if 1 in kinds:
                ever_flooded[T.cls[c]] += 1
                fert_delta_flooded.append(ld.fert[c] - l0.fert[c])
            elif T.cls[c] != 0:
                fert_delta_dry.append(ld.fert[c] - l0.fert[c])
            if 2 in kinds:
                silt_cells += 1
            if 3 in kinds:
                scour_cells += 1
    print("### 土地状态：%d 个种子 × 30 年（含地形 %d 格/种子）" % (n, 32 * 32))
    print("| 地貌 | 初始肥力均值 | 30 年末肥力均值 | 末期湿度均值 | 曾被淹过（保留标签）的格比例 |")
    print("|---|---|---|---|---|")
    for c in range(5):
        print("| %s | %.0f | %.0f | %.0f | %s |" % (m.CLASS_NAMES[c], statistics.mean(by_cls0[c]), statistics.mean(by_cls1[c]),
                                                    statistics.mean(moist_by_cls[c]), pct(ever_flooded[c], cls_total[c]).strip()))
    print("\n淹过的非河道格肥力变化均值 %+.1f（n=%d）；没淹过的 %+.1f（n=%d）" % (
        statistics.mean(fert_delta_flooded) if fert_delta_flooded else 0, len(fert_delta_flooded),
        statistics.mean(fert_delta_dry) if fert_delta_dry else 0, len(fert_delta_dry)))
    print("标签总数：FLOODED %d，SILT %d，SCOUR %d；带 SILT 的格 %d，带 SCOUR 的格 %d" % (tag_total[1], tag_total[2], tag_total[3], silt_cells, scour_cells))
    print("数值始终在 [0,1000]：%s；每格标签数 ≤ %d：%s" % (ranges_ok, P["land"]["tags"]["max_per_cell"], cap_ok))
    # 植被与湿度的季节曲线：seed=1，第 10 年各月末，按地貌取平均（真实模拟结果）
    T = m.gen_terrain(1, P)
    veg_m = collections.defaultdict(lambda: [0] * 12)
    moist_m = collections.defaultdict(lambda: [0] * 12)

    def hook(y, mon, ld):
        if y == 10:
            for c in range(1, 5):
                cells = [i for i in range(T.W * T.H) if T.cls[i] == c]
                veg_m[c][mon] = sum(ld.veg[i] for i in cells) // len(cells)
                moist_m[c][mon] = sum(ld.moist[i] for i in cells) // len(cells)

    m.run_years(1, 10, P, T=T, land=True, month_hook=hook)
    print("\n植被季节曲线（seed=1 第 10 年各月末，按地貌平均，0–1000）")
    print("| 地貌 | " + " | ".join("%d月" % i for i in range(1, 13)) + " |")
    print("|---|" + "---|" * 12)
    for c in range(1, 5):
        print("| %s | %s |" % (m.CLASS_NAMES[c], " | ".join(str(v) for v in veg_m[c])))
    print("\n土壤湿度季节曲线（同上）")
    print("| 地貌 | " + " | ".join("%d月" % i for i in range(1, 13)) + " |")
    print("|---|" + "---|" * 12)
    for c in range(1, 5):
        print("| %s | %s |" % (m.CLASS_NAMES[c], " | ".join(str(v) for v in moist_m[c])))


def sec_sens(P):
    def stats(over, label, seeds=range(1, 101)):
        P2 = m.load_params(over)
        cls = collections.Counter()
        ext = []
        total = 0
        long_run = []
        for s in seeds:
            r = m.run_years(s, 30, P2)
            fl = []
            for y in r["years"]:
                total += 1
                # 洪水年按新定义；等级仅在洪水年里区分
                cls[y["class"] if y["flood"] else 0] += 1
                fl.append(y["flood"])
                if y["flood"]:
                    ext.append(y["max_extent"])
            long_run.append(max(streaks(fl), default=0))
        nf = total - cls[0]
        print("| %s | %s | %s | %s | %s | %s | %.1f |" % (
            label, pct(cls[0], total).strip(), pct(cls[1], total).strip(), pct(cls[2] + cls[3], total).strip(),
            "%d / %d" % (med(ext), max(ext)) if ext else "-", pct(nf, total).strip(), statistics.mean(long_run)))

    print("| 变体 | 无洪水 | 普通 | 较严重及以上 | 淹没格 中位/最大 | 有洪水合计 | 各种子最长连续洪水年 |")
    print("|---|---|---|---|---|---|---|")
    stats({}, "**v0 基线**")
    base_q = P["water"]["rating"]["q_01mm_per_day"]
    for f in (70, 85, 115, 130, 160):
        stats({"water.rating.q_01mm_per_day": [q * f // 100 for q in base_q]}, "河槽过流能力 ×%.2f（满槽流量 %d）" % (f / 100.0, base_q[3] * f // 100))
    for dd in (20, 40):
        stats({"water.snow.degree_day_01mm_per_c": dd}, "融雪速率 %.1f mm/℃/日（基线 3.0）" % (dd / 10.0))
    for wr in (150, 450):
        stats({"climate.tendency.wet_range_permille": wr}, "湿度倾向幅度 ±%d‰（基线 ±300‰）" % wr)
    for wp in (200, 500):
        stats({"water.runoff.runoff_max_permille": 800 * wp // 500 if wp == 200 else 950}, "满饱和径流系数 %s（基线 800）" % ("500" if wp == 200 else "950"))
    for sl in (300, 500):
        stats({"world.terrain.floodplain_slope_mm": sl}, "河漫滩坡度 %d mm/格（基线 400）" % sl)
    stats({"climate.tendency.max_consecutive_extreme": 99}, "关闭「不连续极端年」规则")


def sec_kinds(P):
    kinds = {"tech": "技术参数", "calib": "校准参数", "design": "游戏设计参数"}
    for k in ("tech", "calib", "design"):
        print("\n#### %s（%d 个）" % (kinds[k], sum(1 for v in m.PARAM_KINDS.values() if v == k)))
        print("| 参数 | 当前值 |")
        print("|---|---|")
        for path, kind in m.PARAM_KINDS.items():
            if kind != k:
                continue
            node = P
            for part in path.split("."):
                node = node[part]
            print("| `%s` | `%s` |" % (path, node))


def sec_digests(P):
    seed = 20261031
    T = m.gen_terrain(seed, P)
    print("seed = %d（临时金色值；设计决定后参数会变，需要重新生成）" % seed)
    print("terrain_digest      = 0x%016X" % m.terrain_digest(T))
    print("climate_digest(10y) = 0x%016X" % m.climate_digest(seed, 10, P))
    print("hydro_digest(10y)   = 0x%016X" % m.hydro_digest(seed, 10, P))
    r = m.run_years(seed, 10, P, T=T, land=True)
    print("land_digest(10y)    = 0x%016X" % m.land_digest(r["land"]))
    ys = r["years"]
    print("前 10 年逐年（等级, 年最高水位 mm, 最大淹没格）：" + "; ".join("%d,%d,%d" % (y["class"], y["peak_stage"], y["max_extent"]) for y in ys))


def sec_independence(P):
    seed = 20261031
    base = (m.terrain_digest(m.gen_terrain(seed, P)), m.climate_digest(seed, 10, P), m.hydro_digest(seed, 10, P))
    Pl = m.load_params({"land.flood_effect.silt_gain": 90, "land.vegetation.approach_permille": 400, "land.fertility.noise_range": 200})
    Pw = m.load_params({"water.rating.q_01mm_per_day": [q * 2 for q in P["water"]["rating"]["q_01mm_per_day"]]})
    a = (m.terrain_digest(m.gen_terrain(seed, Pl)), m.climate_digest(seed, 10, Pl), m.hydro_digest(seed, 10, Pl))
    b = (m.terrain_digest(m.gen_terrain(seed, Pw)), m.climate_digest(seed, 10, Pw), m.hydro_digest(seed, 10, Pw))
    print("改土地参数：地形哈希不变 %s，气候哈希不变 %s，水文哈希不变 %s" % (a[0] == base[0], a[1] == base[1], a[2] == base[2]))
    print("改水位流量表：地形哈希不变 %s，气候哈希不变 %s，水文哈希不变（预期会变）%s" % (b[0] == base[0], b[1] == base[1], b[2] == base[2]))


if __name__ == "__main__":
    P = m.load_params()
    sec = sys.argv[1] if len(sys.argv) > 1 else ""
    fn = globals().get("sec_" + sec)
    if fn is None:
        raise SystemExit(__doc__)
    fn(P)
