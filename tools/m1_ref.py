#!/usr/bin/env python3
"""
M1 / S1 独立参考实现（Python）：Seed -> Calendar -> Season -> Climate -> Water -> Land。

规则（与 C# 将来的实现一一对应）：
  * 全部整数运算。需要处理负数的地方显式使用 tdiv（向零截断，等同 C# 的 /）。
    其余除法的被除数一律保证非负，所以 Python 的 // 与 C# 的 / 一致。
  * 随机全部来自 golden_ref.roll / rhash（键控随机）：世界随机只依赖 (种子, 域, 键)，与玩家行为无关。
  * 所有数值参数来自 content/*.json，本文件里没有玩法数值。
  * 每个参数都必须在 PARAM_KINDS 里标注类别（tech / calib / design），没标注就拒绝运行。

用法：python3 tools/m1_ref.py <子命令> [选项]，见文件末尾的 main()。
"""
import collections
import copy
import json
import os
import statistics
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from golden_ref import roll, fnv1a, i32, u64  # noqa: E402

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
CONTENT = os.path.join(ROOT, "content")

# 随机域（只能追加，不能改已有编号；与 C# 的 RngDomain 对应）
DOM_TERRAIN = 2
DOM_SOIL = 3
DOM_TEND = 4
DOM_TEMP = 5
DOM_PRECIP = 6
DOM_SIGN = 7
DOM_ELDER = 8
DOM_LAND = 9

DAYS = 360
SEASONS = ["春", "夏", "秋", "冬"]
CLASS_CHARS = ["~", ".", "=", "f", "^"]  # 河道 河漫滩 台地 森林 丘陵
CLASS_NAMES = ["河道", "河漫滩", "台地", "森林", "丘陵"]
SOIL_NAMES = ["壤土", "黏土", "沙"]
STAGE_NAMES = ["水位≤满槽", "水位等级·普通", "水位等级·较严重", "水位等级·严重"]  # 水位等级的名字；与「洪水日/洪水年」是两个概念
TAG_NAMES = {1: "FLOODED", 2: "SILT", 3: "SCOUR"}


# --------------------------------------------------------------------------- 工具

def tdiv(a, b):
    """向零截断的整数除法（等同 C# 的 /）。"""
    q = abs(a) // abs(b)
    return q if (a >= 0) == (b > 0) else -q


def clamp(v, lo, hi):
    return lo if v < lo else hi if v > hi else v


def interp_table(xs, ys, x):
    """分段线性插值（ys 递增，x >= 0）；超出末端用最后一段的斜率外推。全部非负整数运算。"""
    if x <= xs[0]:
        return ys[0]
    for i in range(1, len(xs)):
        if x <= xs[i]:
            return ys[i - 1] + (ys[i] - ys[i - 1]) * (x - xs[i - 1]) // (xs[i] - xs[i - 1])
    n = len(xs)
    return ys[n - 1] + (x - xs[n - 1]) * (ys[n - 1] - ys[n - 2]) // (xs[n - 1] - xs[n - 2])


# --------------------------------------------------------------------------- 参数

PARAM_KINDS = {
    # ---- world.json
    "world.grid.width": "tech", "world.grid.height": "tech", "world.grid.cell_size_m": "design",
    "world.terrain.river_width_cells": "design", "world.terrain.river_x_min": "tech",
    "world.terrain.river_x_max": "tech", "world.terrain.meander_momentum_permille": "design",
    "world.terrain.bed_top_mm": "tech", "world.terrain.bed_drop_mm_per_row": "design",
    "world.terrain.bank_height_mm": "design",
    "world.terrain.floodplain_width_base": "design", "world.terrain.floodplain_width_var": "design",
    "world.terrain.terrace_width_base": "design", "world.terrain.terrace_width_var": "design",
    "world.terrain.forest_band_cells": "design",
    "world.terrain.floodplain_slope_mm": "design", "world.terrain.terrace_scarp_mm": "design",
    "world.terrain.terrace_slope_mm": "design", "world.terrain.hill_scarp_mm": "design",
    "world.terrain.hill_slope_mm": "design",
    "world.terrain.width_noise_period_rows": "tech", "world.terrain.elev_noise_period_cells": "tech",
    "world.terrain.floodplain_noise_mm": "design", "world.terrain.terrace_noise_mm": "design",
    "world.terrain.hill_noise_mm": "design",
    "world.soil.noise_period_cells": "tech", "world.soil.weights_permille": "design",
    # ---- climate.json
    "climate.calendar.days_per_year": "tech", "climate.calendar.spinup_years": "tech",
    "climate.temperature.monthly_mean_01c": "calib", "climate.temperature.noise_period_days": "tech",
    "climate.temperature.noise_amp_01c": "calib",
    "climate.tendency.warm_range_01c": "design", "climate.tendency.wet_range_permille": "design",
    "climate.tendency.shape_rolls": "tech", "climate.tendency.extreme_fraction_permille": "design",
    "climate.tendency.max_consecutive_extreme": "design",
    "climate.precipitation.noise_period_days": "tech", "climate.precipitation.daily_jitter_weight": "tech",
    "climate.precipitation.wet_threshold_permille": "calib",
    "climate.precipitation.amount_divisor": "calib", "climate.precipitation.wet_shift_divisor": "tech",
    "climate.forecast.elder_noise_sd_novice_mm": "design",
    "climate.forecast.elder_noise_sd_per_year_mm": "design",
    "climate.forecast.elder_noise_sd_min_mm": "design",
    "climate.signs.lead_days": "design", "climate.signs.heavy_rain_01mm": "design",
    "climate.signs.strong_melt_01mm": "design", "climate.signs.hard_frost_01c": "design",
    "climate.signs.detect_permille": "design", "climate.signs.false_alarm_permille": "design",
    # ---- water.json
    "water.snow.snow_below_01c": "tech", "water.snow.degree_day_01mm_per_c": "calib",
    "water.snow.rain_on_snow_permille": "calib",
    "water.runoff.soil_capacity_01mm": "calib", "water.runoff.runoff_min_permille": "calib",
    "water.runoff.runoff_max_permille": "calib", "water.runoff.soil_leak_permille": "calib",
    "water.runoff.et_coefficient": "calib",
    "water.reservoirs.quick_k_permille": "calib", "water.reservoirs.base_k_permille": "calib",
    "water.rating.q_01mm_per_day": "design", "water.rating.stage_mm": "design",
    "water.flood.bankfull_mm": "design", "water.flood.ordinary_max_stage_mm": "design",
    "water.flood.serious_max_stage_mm": "design", "water.flood.spring_days": "tech",
    "water.ground.drain_mm_per_day": "design",
    # ---- land.json
    "land.fertility.base_by_soil": "design", "land.fertility.bonus_by_class": "design",
    "land.fertility.noise_range": "tech", "land.drainage.by_soil_permille": "design",
    "land.flood_effect.silt_max_depth_mm": "design", "land.flood_effect.silt_gain": "design",
    "land.flood_effect.scour_depth_mm": "design", "land.flood_effect.scour_near_channel_cells": "design",
    "land.flood_effect.scour_loss": "design", "land.flood_effect.veg_damage_days": "design",
    "land.flood_effect.veg_damage": "design",
    "land.vegetation.target_by_class": "design", "land.vegetation.season_factor_permille": "design",
    "land.vegetation.approach_permille": "tech",
    "land.moisture.rain_gain_divisor": "calib", "land.moisture.et_loss_divisor": "calib",
    "land.moisture.leak_permille_of_drainage": "calib", "land.moisture.flood_saturation": "tech",
    "land.tags.max_per_cell": "tech",
}


def _leaf_paths(prefix, node, out):
    # 约定：字典向下展开；列表与「按名字分组的字典」（weights_permille）视为一个参数
    if isinstance(node, dict) and prefix.count(".") < 2:
        for k, v in node.items():
            _leaf_paths(prefix + "." + k if prefix else k, v, out)
    else:
        out.append(prefix)


def load_params(overrides=None):
    P = {}
    for name in ("world", "climate", "water", "land"):
        with open(os.path.join(CONTENT, name + ".json"), encoding="utf-8") as f:
            P[name] = json.load(f)
    if overrides:
        for path, value in overrides.items():
            parts = path.split(".")
            node = P
            for k in parts[:-1]:
                node = node[k]
            node[parts[-1]] = value
    paths = []
    for name in P:
        _leaf_paths(name, P[name], paths)
    unknown = [p for p in paths if p not in PARAM_KINDS]
    if unknown:
        raise SystemExit("参数没有标注类别（tech / calib / design）：" + ", ".join(unknown))
    missing = [p for p in PARAM_KINDS if p not in paths]
    if missing:
        raise SystemExit("PARAM_KINDS 里有但 JSON 里没有的参数：" + ", ".join(missing))
    return P


# --------------------------------------------------------------------------- 噪声

class Noise:
    """键控格点噪声，全部非负整数运算。每个种子一个实例，仅做缓存，不影响结果。"""

    def __init__(self, seed):
        self.seed = seed
        self.cache = {}

    def lat(self, dom, k, salt=0):
        key = (dom, k, salt)
        v = self.cache.get(key)
        if v is None:
            v = roll(self.seed, dom, k, salt, 1001)
            self.cache[key] = v
        return v

    def smooth(self, dom, x, period, salt=0):
        k = x // period
        r = x % period
        a = self.lat(dom, k, salt)
        b = self.lat(dom, k + 1, salt)
        return (a * (period - r) + b * r) // period

    def lat2(self, dom, i, j, salt):
        key = (dom, i, j, salt)
        v = self.cache.get(key)
        if v is None:
            v = roll(self.seed, dom, i, j * 64 + salt, 1001)
            self.cache[key] = v
        return v

    def smooth2(self, dom, x, y, period, salt=0):
        kx, rx = x // period, x % period
        ky, ry = y // period, y % period
        v00 = self.lat2(dom, kx, ky, salt)
        v10 = self.lat2(dom, kx + 1, ky, salt)
        v01 = self.lat2(dom, kx, ky + 1, salt)
        v11 = self.lat2(dom, kx + 1, ky + 1, salt)
        top = (v00 * (period - rx) + v10 * rx) // period
        bot = (v01 * (period - rx) + v11 * rx) // period
        return (top * (period - ry) + bot * ry) // period


# --------------------------------------------------------------------------- 地形

class Terrain:
    pass


def gen_terrain(seed, P):
    w = P["world"]
    g = w["grid"]
    t = w["terrain"]
    W, H = g["width"], g["height"]
    nz = Noise(seed)
    rw = t["river_width_cells"]
    xmin, xmax = t["river_x_min"], t["river_x_max"]

    # 河道中心线：带惯性的随机游走，每行最多偏移 1 格，保证相邻行的河道格 4 连通
    xc = [0] * H
    xc[0] = xmin + roll(seed, DOM_TERRAIN, 0, 1, xmax - xmin + 1)
    dirn = 0
    for y in range(1, H):
        r = roll(seed, DOM_TERRAIN, y, 2, 1000)
        if dirn != 0 and r < t["meander_momentum_permille"]:
            d = dirn
        else:
            d = roll(seed, DOM_TERRAIN, y, 3, 3) - 1
        nx = xc[y - 1] + d
        if nx < xmin:
            d = 1
            nx = xc[y - 1] + 1
        elif nx > xmax:
            d = -1
            nx = xc[y - 1] - 1
        xc[y] = nx
        dirn = d

    def row_width(salt, base, var, y):
        n = nz.smooth(DOM_TERRAIN, y, t["width_noise_period_rows"], salt)
        return base + n * (var + 1) // 1001

    fwL = [row_width(10, t["floodplain_width_base"], t["floodplain_width_var"], y) for y in range(H)]
    fwR = [row_width(11, t["floodplain_width_base"], t["floodplain_width_var"], y) for y in range(H)]
    twL = [row_width(12, t["terrace_width_base"], t["terrace_width_var"], y) for y in range(H)]
    twR = [row_width(13, t["terrace_width_base"], t["terrace_width_var"], y) for y in range(H)]

    T = Terrain()
    T.W, T.H, T.rw = W, H, rw
    T.xc = xc
    T.fwL, T.fwR, T.twL, T.twR = fwL, fwR, twL, twR  # 每行两侧的河漫滩/台地宽度（对照夹具用）
    N = W * H
    T.river = [False] * N
    T.cls = [0] * N
    T.rel = [0] * N
    T.h = [0] * N
    T.soil = [0] * N
    T.dlat = [0] * N
    T.bed = [t["bed_top_mm"] - y * t["bed_drop_mm_per_row"] for y in range(H)]
    period = t["elev_noise_period_cells"]
    bank = t["bank_height_mm"]
    for y in range(H):
        for x in range(W):
            c = y * W + x
            if xc[y] <= x <= xc[y] + rw - 1:
                T.river[c] = True
                T.cls[c] = 0
                T.rel[c] = 0
                T.dlat[c] = 0
            else:
                if x < xc[y]:
                    d = xc[y] - x
                    fw, tw = fwL[y], twL[y]
                else:
                    d = x - (xc[y] + rw - 1)
                    fw, tw = fwR[y], twR[y]
                T.dlat[c] = d
                fp_top = bank + t["floodplain_slope_mm"] * (fw - 1)
                if d <= fw:
                    T.cls[c] = 1
                    n = nz.smooth2(DOM_TERRAIN, x, y, period, 21)
                    T.rel[c] = bank + t["floodplain_slope_mm"] * (d - 1) + n * t["floodplain_noise_mm"] // 1000
                elif d <= fw + tw:
                    T.cls[c] = 2
                    n = nz.smooth2(DOM_TERRAIN, x, y, period, 22)
                    T.rel[c] = (fp_top + t["terrace_scarp_mm"] + t["terrace_slope_mm"] * (d - fw - 1)
                                + n * t["terrace_noise_mm"] // 1000)
                else:
                    t_top = fp_top + t["terrace_scarp_mm"] + t["terrace_slope_mm"] * (tw - 1)
                    k = d - fw - tw
                    T.cls[c] = 3 if k <= t["forest_band_cells"] else 4
                    n = nz.smooth2(DOM_TERRAIN, x, y, period, 23)
                    T.rel[c] = t_top + t["hill_scarp_mm"] + t["hill_slope_mm"] * (k - 1) + n * t["hill_noise_mm"] // 1000
            T.h[c] = T.bed[y] + T.rel[c]
    # 土壤（成片分布）
    sp = w["soil"]["noise_period_cells"]
    for y in range(H):
        for x in range(W):
            c = y * W + x
            weights = w["soil"]["weights_permille"][["river", "floodplain", "terrace", "forest", "hills"][T.cls[c]]]
            v = nz.smooth2(DOM_SOIL, x, y, sp, 0) * 1000 // 1001
            acc = 0
            soil = len(weights) - 1
            for i, wt in enumerate(weights):
                acc += wt
                if v < acc:
                    soil = i
                    break
            T.soil[c] = soil
    # 邻接表（北、东、南、西）
    T.nbrs = []
    for y in range(H):
        for x in range(W):
            lst = []
            if y > 0:
                lst.append((y - 1) * W + x)
            if x < W - 1:
                lst.append(y * W + x + 1)
            if y < H - 1:
                lst.append((y + 1) * W + x)
            if x > 0:
                lst.append(y * W + x - 1)
            T.nbrs.append(lst)
    T.river_cells = [c for c in range(N) if T.river[c]]
    # 派生量：水位必须高于它，才会有任意一个非河道格被河水漫溢（与 bankfull_mm 不同：它由地形决定）
    T.flood_threshold = min(T.rel[c] for c in range(N) if not T.river[c])
    return T


def validate_terrain(T, P):
    """返回 {检查名: (是否通过, 说明)}。"""
    res = {}
    W, H = T.W, T.H
    rc = T.river_cells
    # 1 每行河道宽度
    ok = all(sum(1 for x in range(W) if T.river[y * W + x]) == T.rw for y in range(H))
    res["每行河道宽度 == river_width"] = (ok, "")
    # 2 河道 4 连通且只有一个连通分量（无孤立河段）
    seen = {rc[0]}
    stack = [rc[0]]
    while stack:
        c = stack.pop()
        for n in T.nbrs[c]:
            if T.river[n] and n not in seen:
                seen.add(n)
                stack.append(n)
    res["河道只有一个连通分量（无断河、无孤立河段）"] = (len(seen) == len(rc), "%d/%d 个河道格连通" % (len(seen), len(rc)))
    # 3 上下游贯通
    top = [c for c in rc if c // W == 0]
    bot = [c for c in rc if c // W == H - 1]
    res["河道从北缘贯通到南缘"] = (bool(top) and bool(bot) and any(c in seen for c in top) and any(c in seen for c in bot), "")
    # 4 河床逐行降低
    ok = all(T.bed[y + 1] < T.bed[y] for y in range(H - 1))
    res["河床逐行严格降低（总体向下游降低）"] = (ok, "总落差 %d mm" % (T.bed[0] - T.bed[H - 1]))
    # 5 河漫滩存在
    nfp = sum(1 for c in range(W * H) if T.cls[c] == 1)
    res["河漫滩存在（>= 50 格）"] = (nfp >= 50, "%d 格" % nfp)
    # 6 五类地貌齐全
    counts = collections.Counter(T.cls)
    res["五类地貌都出现"] = (all(counts[i] > 0 for i in range(5)), " ".join("%s%d" % (CLASS_NAMES[i], counts[i]) for i in range(5)))
    # 7 河漫滩与河道相邻：每个河道格至少一侧有河漫滩邻格（洪水能从河道出发）
    adj = sum(1 for c in rc if any(T.cls[n] == 1 for n in T.nbrs[c]))
    res["每个河道格都紧邻河漫滩"] = (adj == len(rc), "%d/%d" % (adj, len(rc)))
    # 8 地势由河向外总体抬升：每行内，离河越远的河漫滩平均 rel 更高
    ok = True
    for y in range(H):
        row = sorted((T.dlat[y * W + x], T.rel[y * W + x]) for x in range(W) if T.cls[y * W + x] == 1)
        if len(row) >= 2 and row[0][1] > row[-1][1]:
            ok = False
    res["河漫滩由河向外抬升"] = (ok, "")
    # 9 首个会被淹的水位不低于满槽水位（保证「水位 <= 满槽」时一定没有漫溢，可安全跳过水面计算）
    bank = P["water"]["flood"]["bankfull_mm"]
    res["首个会被淹的水位 >= bankfull_mm"] = (T.flood_threshold >= bank, "%d mm（bankfull %d mm）" % (T.flood_threshold, bank))
    return res


def ascii_terrain(T):
    lines = []
    for y in range(T.H):
        lines.append("".join(CLASS_CHARS[T.cls[y * T.W + x]] for x in range(T.W)))
    return lines


def ascii_rel(T):
    """相对河床高度，单位米，取整，>=10 显示为 +。"""
    lines = []
    for y in range(T.H):
        row = ""
        for x in range(T.W):
            m = T.rel[y * T.W + x] // 1000
            row += "~" if T.river[y * T.W + x] else (str(m) if m < 10 else "+")
        lines.append(row)
    return lines


def ascii_soil(T):
    chars = ["L", "C", "S"]
    return ["".join("~" if T.river[y * T.W + x] else chars[T.soil[y * T.W + x]] for x in range(T.W)) for y in range(T.H)]


# --------------------------------------------------------------------------- 气候

def tendency_all(seed, nyears, P):
    c = P["climate"]["tendency"]
    ww, wt = c["wet_range_permille"], c["warm_range_01c"]
    n = c["shape_rolls"]
    ext_w = ww * c["extreme_fraction_permille"] // 1000
    ext_t = wt * c["extreme_fraction_permille"] // 1000
    maxc = c["max_consecutive_extreme"]
    out = []
    run_w = [0, 0]  # [正向连续极端年数, 负向连续极端年数]
    run_t = [0, 0]
    for y in range(nyears):
        s = 0
        for i in range(n):
            s += roll(seed, DOM_TEND, y, i, 2 * ww + 1)
        wet = s // n - ww
        s = 0
        for i in range(n):
            s += roll(seed, DOM_TEND, y, 10 + i, 2 * wt + 1)
        warm = s // n - wt

        def cap(v, ext, run):
            if v >= ext and run[0] >= maxc:
                v = ext - 1
            if v <= -ext and run[1] >= maxc:
                v = -ext + 1
            run[0] = run[0] + 1 if v >= ext else 0
            run[1] = run[1] + 1 if v <= -ext else 0
            return v

        wet = cap(wet, ext_w, run_w)
        warm = cap(warm, ext_t, run_t)
        out.append((warm, wet))
    return out


def make_weather(seed, P):
    cl = P["climate"]
    tmp, pr = cl["temperature"], cl["precipitation"]
    nz = Noise(seed)
    tbl = [v + 1000 for v in tmp["monthly_mean_01c"]]
    amp = tmp["noise_amp_01c"]
    tp = tmp["noise_period_days"]
    pp = pr["noise_period_days"]
    jw = pr["daily_jitter_weight"]
    thrs = pr["wet_threshold_permille"]
    div = pr["amount_divisor"]
    shift_div = pr["wet_shift_divisor"]

    def weather(y, doy, tend):
        g = y * DAYS + doy
        m = doy // 30
        u = doy + 345
        mlo = (u // 30) % 12
        frac = u % 30
        mhi = (mlo + 1) % 12
        base = (tbl[mlo] * (30 - frac) + tbl[mhi] * frac) // 30 - 1000
        n = nz.smooth(DOM_TEMP, g, tp) - 500
        temp = base + tend[0] + tdiv(n * amp[m], 500)
        ps = nz.smooth(DOM_PRECIP, g, pp)
        jit = nz.lat(DOM_PRECIP, g, 99)
        p = (ps * 3 + jit * jw) // (3 + jw)
        thr = thrs[m] - tdiv(tend[1], shift_div)
        rain = 0
        if p > thr:
            ex = p - thr
            rain = ex * ex // div
            rain = rain * (1000 + tend[1]) // 1000
        return temp, rain

    return weather


# --------------------------------------------------------------------------- 水文

class Hydro:
    def __init__(self):
        self.snow = 0
        self.G = 1000
        self.R = 0
        self.B = 300
        self.Q = 0
        self.last_et = 0

    def copy(self):
        h = Hydro()
        h.snow, h.G, h.R, h.B, h.Q, h.last_et = self.snow, self.G, self.R, self.B, self.Q, self.last_et
        return h


def hydro_step(h, temp, precip, W):
    sn, ro, rs = W["snow"], W["runoff"], W["reservoirs"]
    if temp < sn["snow_below_01c"]:
        h.snow += precip
        rain = 0
    else:
        rain = precip
    melt = 0
    if temp > 0 and h.snow > 0:
        melt = sn["degree_day_01mm_per_c"] * temp // 10 + rain * sn["rain_on_snow_permille"] // 1000
        if melt > h.snow:
            melt = h.snow
        h.snow -= melt
    win = rain + melt
    et = temp * ro["et_coefficient"] // 100 if temp > 0 else 0
    cap = ro["soil_capacity_01mm"]
    rho = ro["runoff_min_permille"] + (ro["runoff_max_permille"] - ro["runoff_min_permille"]) * h.G // cap
    rin = win * rho // 1000
    h.G += win - rin
    if et > h.G:
        et = h.G
    h.G -= et
    h.last_et = et
    leak = h.G * ro["soil_leak_permille"] // 1000
    h.G -= leak
    if h.G > cap:
        rin += h.G - cap
        h.G = cap
    h.R += rin
    qq = h.R * rs["quick_k_permille"] // 1000
    h.R -= qq
    h.B += leak
    qb = h.B * rs["base_k_permille"] // 1000
    h.B -= qb
    h.Q = qq + qb
    return melt


def stage_of(q, W):
    return interp_table(W["rating"]["q_01mm_per_day"], W["rating"]["stage_mm"], q)


def flood_class(stage, W):
    f = W["flood"]
    if stage <= f["bankfull_mm"]:
        return 0
    if stage <= f["ordinary_max_stage_mm"]:
        return 1
    if stage <= f["serious_max_stage_mm"]:
        return 2
    return 3


class WaterGrid:
    def __init__(self, T, P):
        self.T = T
        self.thr = T.flood_threshold
        drain = P["water"]["ground"]["drain_mm_per_day"]
        self.drain = [drain[T.soil[c]] for c in range(T.W * T.H)]
        self.wet = {}

    def update(self, stage):
        T = self.T
        extent = {}
        if stage > self.thr:
            seen = set(T.river_cells)
            stack = list(T.river_cells)
            rel = T.rel
            while stack:
                c = stack.pop()
                for n in T.nbrs[c]:
                    if n in seen:
                        continue
                    if rel[n] < stage:
                        seen.add(n)
                        extent[n] = stage - rel[n]
                        stack.append(n)
        new = dict(extent)
        for c, d in self.wet.items():
            if c not in extent:
                nd = d - self.drain[c]
                if nd > 0:
                    new[c] = nd
        self.wet = new
        return len(extent), len(new), sum(extent.values())


# --------------------------------------------------------------------------- 土地

class Land:
    def __init__(self, seed, T, P):
        self.T = T
        self.P = P["land"]
        lp = self.P
        N = T.W * T.H
        nz = Noise(seed)
        self.fert = [0] * N
        self.moist = [0] * N
        self.veg = [0] * N
        self.drain = [lp["drainage"]["by_soil_permille"][T.soil[c]] for c in range(N)]
        self.tags = [[] for _ in range(N)]
        self.ev = {}
        self.log = []  # (day, cell, max_depth, wet_days, near_channel, outcome, fert_before, fert_after, veg_before, veg_after)
        fr = lp["fertility"]
        for y in range(T.H):
            for x in range(T.W):
                c = y * T.W + x
                n = nz.smooth2(DOM_LAND, x, y, 4, 0) * fr["noise_range"] // 1000
                f = fr["base_by_soil"][T.soil[c]] + fr["bonus_by_class"][T.cls[c]] + n - fr["noise_range"] // 2
                self.fert[c] = clamp(f, 0, 1000)
                self.moist[c] = 700 - self.drain[c] * 400 // 1000
                self.veg[c] = lp["vegetation"]["target_by_class"][T.cls[c]] * lp["vegetation"]["season_factor_permille"][0] // 1000

    def add_tag(self, c, kind, g, strength):
        lst = self.tags[c]
        if len(lst) >= self.P["tags"]["max_per_cell"]:
            lst.pop(0)
        lst.append((kind, g, strength))

    def day_update(self, wet, g):
        """每天：登记淹水过程；水退后（单元格从有水变无水）结算淹水后果。"""
        sat = self.P["moisture"]["flood_saturation"]
        for c, d in wet.items():
            e = self.ev.get(c)
            if e is None:
                self.ev[c] = [d, 1]
            else:
                if d > e[0]:
                    e[0] = d
                e[1] += 1
            self.moist[c] = sat
        done = [c for c in self.ev if c not in wet]
        fe = self.P["flood_effect"]
        for c in done:
            maxd, days = self.ev.pop(c)
            near = self.T.dlat[c] <= fe["scour_near_channel_cells"]
            fb, vb = self.fert[c], self.veg[c]
            self.add_tag(c, 1, g, maxd)
            outcome = 0  # 0 仅 FLOODED；2 SILT；3 SCOUR
            if maxd >= fe["scour_depth_mm"] and near:
                self.fert[c] = clamp(self.fert[c] - fe["scour_loss"], 0, 1000)
                self.add_tag(c, 3, g, maxd)
                outcome = 3
            elif maxd <= fe["silt_max_depth_mm"]:
                self.fert[c] = clamp(self.fert[c] + fe["silt_gain"], 0, 1000)
                self.add_tag(c, 2, g, maxd)
                outcome = 2
            if days >= fe["veg_damage_days"]:
                self.veg[c] = clamp(self.veg[c] - fe["veg_damage"], 0, 1000)
            self.log.append((g, c, maxd, days, 1 if near else 0, outcome, fb, self.fert[c], vb, self.veg[c]))

    def month_update(self, month, rain_sum, et_sum):
        mp, vp = self.P["moisture"], self.P["vegetation"]
        gain = rain_sum // mp["rain_gain_divisor"]
        loss = et_sum // mp["et_loss_divisor"]
        sf = vp["season_factor_permille"][month]
        rate = vp["approach_permille"]
        T = self.T
        for c in range(T.W * T.H):
            m = self.moist[c] + gain - loss - self.moist[c] * self.drain[c] * mp["leak_permille_of_drainage"] // 1000000
            self.moist[c] = clamp(m, 0, 1000)
            target = vp["target_by_class"][T.cls[c]] * sf // 1000 * (500 + self.moist[c] // 2) // 1000
            v = self.veg[c]
            if target > v:
                v += (target - v) * rate // 1000
            else:
                v -= (v - target) * rate // 1000
            self.veg[c] = v


# --------------------------------------------------------------------------- 模拟主循环

def run_years(seed, nyears, P, T=None, land=False, daily=False, arrays=False, month_hook=None, day_hook=None):
    """
    模拟「预热年 y=0」+ nyears 年；统计从第 1 年开始。
    日历映射（与 C# 一致）：游戏 tick 0 = y=1、第 0 天；预热年 y=0 只属于气候/水文/水面，土地不参与预热。
    定义（S2-0）：
      * 洪水日  = 至少一个非河道格被河水漫溢（extent > 0）。
      * 洪水年  = 该年至少有一个洪水日。
      * 严重程度 = 连续指标向量（峰值水位、峰值流量、最大淹没格数、最大水深、持续天数、淹没格·日、水深·格·日），
                  不是 yes/no；「水位等级」只是由峰值水位派生的分类，用于预报与展示。
    """
    W = P["water"]
    spring_days = W["flood"]["spring_days"]
    if T is None:
        T = gen_terrain(seed, P)
    thr = T.flood_threshold
    tend = tendency_all(seed, nyears + 1, P)
    wx = make_weather(seed, P)
    hy = Hydro()
    wg = WaterGrid(T, P)
    ld = Land(seed, T, P) if land else None
    years, events, daily_rows = [], [], []
    arr_T, arr_P, arr_M = [], [], []
    cur = None
    rain_sum = et_sum = 0
    for y in range(nyears + 1):
        rec = {"year": y, "peak_stage": 0, "peak_q": 0, "peak_doy": 0, "flood_days": 0, "max_extent": 0, "max_wet": 0,
               "max_depth": 0, "cell_days": 0, "depth_cell_days": 0, "spring_peak": 0, "spring_flood_days": 0,
               "tend": tend[y], "precip": 0}
        for doy in range(DAYS):
            g = y * DAYS + doy
            temp, rain = wx(y, doy, tend[y])
            melt = hydro_step(hy, temp, rain, W)
            stage = stage_of(hy.Q, W)
            if stage > thr or wg.wet:
                ext_n, wet_n, ext_depth = wg.update(stage)
            else:
                ext_n = wet_n = ext_depth = 0
            if ld is not None and y >= 1:
                ld.day_update(wg.wet, g)
                rain_sum += rain
                et_sum += hy.last_et
                if doy % 30 == 29:
                    ld.month_update(doy // 30, rain_sum, et_sum)
                    rain_sum = et_sum = 0
                    if month_hook is not None:
                        month_hook(y, doy // 30, ld)
            rec["precip"] += rain
            if stage > rec["peak_stage"]:
                rec["peak_stage"], rec["peak_doy"] = stage, doy
            if hy.Q > rec["peak_q"]:
                rec["peak_q"] = hy.Q
            if doy < spring_days and stage > rec["spring_peak"]:
                rec["spring_peak"] = stage
            md = max(wg.wet.values()) if wg.wet else 0
            if ext_n > 0:
                rec["flood_days"] += 1
                rec["cell_days"] += ext_n
                rec["depth_cell_days"] += ext_depth
                if doy < spring_days:
                    rec["spring_flood_days"] += 1
                if ext_n > rec["max_extent"]:
                    rec["max_extent"] = ext_n
                if md > rec["max_depth"]:
                    rec["max_depth"] = md
                if cur is None:
                    cur = {"start": g, "peak_g": g, "peak_stage": stage, "peak_q": hy.Q, "max_extent": ext_n,
                           "max_depth": 0, "days": 0, "year": y, "cell_days": 0, "depth_cell_days": 0}
                cur["days"] += 1
                cur["cell_days"] += ext_n
                cur["depth_cell_days"] += ext_depth
                if stage > cur["peak_stage"]:
                    cur["peak_stage"], cur["peak_g"] = stage, g
                if hy.Q > cur["peak_q"]:
                    cur["peak_q"] = hy.Q
                if ext_n > cur["max_extent"]:
                    cur["max_extent"] = ext_n
                if md > cur["max_depth"]:
                    cur["max_depth"] = md
            elif cur is not None:
                cur["end"] = g - 1
                events.append(cur)
                cur = None
            if wet_n > rec["max_wet"]:
                rec["max_wet"] = wet_n
            if daily:
                daily_rows.append({"g": g, "y": y, "doy": doy, "T": temp, "P": rain, "melt": melt, "snow": hy.snow,
                                   "Q": hy.Q, "stage": stage, "extent": ext_n, "wet": wet_n,
                                   "wet_map": dict(wg.wet) if wg.wet else {}})
            if arrays and y >= 1:
                arr_T.append(temp)
                arr_P.append(rain)
                arr_M.append(melt)
            if day_hook is not None:
                day_hook(y, doy, g, temp, rain, melt, hy, stage, ext_n, wet_n, wg, ld)
        rec["class"] = flood_class(rec["peak_stage"], W)          # 水位等级（由峰值水位派生）
        rec["spring_class"] = flood_class(rec["spring_peak"], W)  # 预报的真值（水位等级）
        rec["flood"] = rec["flood_days"] > 0                      # 洪水年：至少一个洪水日
        rec["near_flood"] = (rec["class"] >= 1) and not rec["flood"]  # 水位超过满槽但没有任何格被淹
        years.append(rec)
    if cur is not None:
        cur["end"] = (nyears + 1) * DAYS - 1
        events.append(cur)
    out = {"years": years[1:], "events": [e for e in events if e["year"] >= 1], "terrain": T, "tend": tend, "land": ld}
    if daily:
        out["daily"] = daily_rows
    if arrays:
        out["arrays"] = (arr_T, arr_P, arr_M)
    return out


def dry_run_spring_peak(seed, y, P, wx, tend, hy):
    """干跑：从某年第 0 天的水文状态出发，用同一套纯函数推演春季，返回春季最大水位（mm）。"""
    W = P["water"]
    h = hy.copy()
    mx = 0
    for doy in range(W["flood"]["spring_days"]):
        temp, rain = wx(y, doy, tend[y])
        hydro_step(h, temp, rain, W)
        s = stage_of(h.Q, W)
        if s > mx:
            mx = s
    return mx


def spring_forecast_check(seed, nyears, P):
    """T8：干跑预报 == 实际春季最大水位。返回 (年数, 不一致年数, 逐年(干跑class, 实际class, 干跑stage, 实际stage))。"""
    W = P["water"]
    tend = tendency_all(seed, nyears + 1, P)
    wx = make_weather(seed, P)
    hy = Hydro()
    rows = []
    for y in range(nyears + 1):
        pre = dry_run_spring_peak(seed, y, P, wx, tend, hy)
        actual = 0
        for doy in range(DAYS):
            temp, rain = wx(y, doy, tend[y])
            hydro_step(hy, temp, rain, W)
            s = stage_of(hy.Q, W)
            if doy < W["flood"]["spring_days"] and s > actual:
                actual = s
        if y >= 1:
            rows.append((flood_class(pre, W), flood_class(actual, W), pre, actual))
    return rows


def elder_noise_sd(exp_years, P):
    f = P["climate"]["forecast"]
    sd = f["elder_noise_sd_novice_mm"] - f["elder_noise_sd_per_year_mm"] * exp_years
    return max(sd, f["elder_noise_sd_min_mm"])


def elder_forecast(seed, y, true_stage, exp_years, P):
    """
    老人预报 = 对「春季最高水位」的带噪估计，再套用同一套等级边界。
    噪声幅度随经验年数下降；同一 (种子, 年) 的「运气」与经验年数无关（用归一化的三个键控随机数求和，近似钟形）。
    这样错误集中在等级边界附近，并且不会凭空制造大量远离真值的「严重洪水」预报。
    返回 (估计水位 mm, 预报等级, 噪声幅度 mm)。
    """
    sd = elder_noise_sd(exp_years, P)
    u = sum(roll(seed, DOM_ELDER, y, i, 1001) for i in range(3))
    noise = tdiv((u - 1500) * sd, 1500)
    est = max(0, true_stage + noise)
    return est, flood_class(est, P["water"]), sd


def sign_truth_from_arrays(aT, aP, aM, d, kind, sg):
    """窗口 [d+1, d+lead] 内事件是否真的发生（数组下标 d，数组从第 1 年第 0 天开始）。"""
    L = sg["lead_days"]
    win = range(d + 1, d + L + 1)
    if kind == 0:
        return any(aP[i] >= sg["heavy_rain_01mm"] for i in win)
    if kind == 1:
        return any(aM[i] >= sg["strong_melt_01mm"] for i in win)
    return any(aT[i] <= sg["hard_frost_01c"] for i in win)


def sign_shown(seed, g, kind, truth, sg):
    """征兆是否亮起。键 = (种子, 域, 全局日序号 g, 征兆类型)；B2 修复：不再使用数组下标。"""
    r = roll(seed, DOM_SIGN, g, kind, 1000)
    return r < (sg["detect_permille"][kind] if truth else sg["false_alarm_permille"][kind])


def sign_arrays(seed, nyears, P):
    """返回 [kind] -> (truth 列表, shown 列表)，覆盖全局日序号 DAYS .. DAYS + n - L - 1（第 1 年起）。"""
    run = run_years(seed, nyears, P, arrays=True)
    aT, aP, aM = run["arrays"]
    sg = P["climate"]["signs"]
    n = len(aT) - sg["lead_days"]
    out = []
    for kind in range(3):
        tr, sh = [], []
        for d in range(n):
            t = sign_truth_from_arrays(aT, aP, aM, d, kind, sg)
            tr.append(1 if t else 0)
            sh.append(1 if sign_shown(seed, DAYS + d, kind, t, sg) else 0)
        out.append((tr, sh))
    return out


def sign_stats(seed, nyears, P):
    """短期征兆：返回每类征兆的 (有事件日数, 命中, 无事件日数, 误报)。"""
    out = []
    for tr, sh in sign_arrays(seed, nyears, P):
        td = sum(tr)
        hit = sum(1 for t, s_ in zip(tr, sh) if t and s_)
        qd = len(tr) - td
        fa = sum(1 for t, s_ in zip(tr, sh) if (not t) and s_)
        out.append((td, hit, qd, fa))
    return out


def sign_truth_dryrun(seed, nyears, P):
    """
    B3：不借助整段数组，而是在每一天的水文状态副本上向前干跑 lead 天来判定「事件是否会发生」。
    强融雪依赖积雪状态，不是 (种子, 日) 的纯函数，所以必须这样做。返回与 sign_arrays 同形的 truth 列表。
    """
    W = P["water"]
    sg = P["climate"]["signs"]
    L = sg["lead_days"]
    tend = tendency_all(seed, nyears + 1, P)
    wx = make_weather(seed, P)
    hy = Hydro()
    total = nyears * DAYS - L
    truths = [[], [], []]
    for y in range(nyears + 1):
        for doy in range(DAYS):
            temp, rain = wx(y, doy, tend[y])
            hydro_step(hy, temp, rain, W)
            d = y * DAYS + doy - DAYS  # 数组下标（第 1 年第 0 天 = 0）
            if y == 0 or d >= total:
                continue
            h = hy.copy()          # 干跑只用副本，绝不修改真实状态
            ts = [False, False, False]
            for k in range(1, L + 1):
                gg = y * DAYS + doy + k
                yy, dd = gg // DAYS, gg % DAYS
                t2, r2 = wx(yy, dd, tend[yy])
                m2 = hydro_step(h, t2, r2, W)
                if r2 >= sg["heavy_rain_01mm"]:
                    ts[0] = True
                if m2 >= sg["strong_melt_01mm"]:
                    ts[1] = True
                if t2 <= sg["hard_frost_01c"]:
                    ts[2] = True
            for kind in range(3):
                truths[kind].append(1 if ts[kind] else 0)
    return truths


# --------------------------------------------------------------------------- 摘要哈希（C# 的金色目标）

def terrain_digest(T):
    b = bytearray()
    for c in range(T.W * T.H):
        b += i32(T.h[c]) + bytes([T.cls[c], T.soil[c]])
    return fnv1a(bytes(b))


def climate_digest(seed, nyears, P):
    tend = tendency_all(seed, nyears + 1, P)
    wx = make_weather(seed, P)
    b = bytearray()
    for y in range(nyears + 1):
        b += i32(tend[y][0]) + i32(tend[y][1])
        for doy in range(DAYS):
            t, r = wx(y, doy, tend[y])
            b += i32(t) + i32(r)
    return fnv1a(bytes(b))


def hydro_digest(seed, nyears, P):
    W = P["water"]
    tend = tendency_all(seed, nyears + 1, P)
    wx = make_weather(seed, P)
    hy = Hydro()
    b = bytearray()
    for y in range(nyears + 1):
        for doy in range(DAYS):
            t, r = wx(y, doy, tend[y])
            hydro_step(hy, t, r, W)
            b += i32(hy.snow) + i32(hy.G) + i32(hy.R) + i32(hy.B) + i32(hy.Q) + i32(stage_of(hy.Q, W))
    return fnv1a(bytes(b))


def land_digest(land):
    b = bytearray()
    N = land.T.W * land.T.H
    for c in range(N):
        b += i32(land.fert[c]) + i32(land.moist[c]) + i32(land.veg[c])
        b += i32(len(land.tags[c]))
        for kind, g, st in land.tags[c]:
            b += i32(kind) + i32(g) + i32(st)
    return fnv1a(bytes(b))
