#!/usr/bin/env python3
"""
生成 Python -> C# 一致性对照夹具（reference fixtures）。

设计原则：
  * 夹具只从「冻结的参数夹具」生成（默认 tests/Fixtures/params_v0），**绝不读取 content/**。
    content/ 是以后游戏设计与平衡调整的地方；调整它不会改变任何夹具，也不会破坏技术测试。
  * 夹具能定位到「哪一天、哪一格」：逐日气候与水文状态、洪水日的逐格水深、土地的月末快照与逐次结算明细。
  * 全部是整数。64 位值（种子、哈希）用字符串，避免 JSON 解析器丢失精度。
  * 输出确定：同样的参数与代码，两次生成的字节完全相同（verify_fixtures.py 会检查）。

用法：python3 tools/export_fixtures.py [--params DIR] [--out DIR]
"""
import hashlib
import json
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import m1_ref as m  # noqa: E402
from golden_ref import roll, rhash  # noqa: E402

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
FORMAT = 1
TICKS_PER_DAY = 4  # 仅用于文档说明；世界随机的键是「全局日序号」，与 TicksPerDay 无关

# (种子, 年数)。20261031 与 13 是主要样本；13 的第 19 年有较严重春汛；0 与 2^64-1 是边界种子。
SEEDS = [(0, 5), (1, 5), (13, 30), (20261031, 10), (2 ** 64 - 1, 5)]
LAND_SEEDS = [(13, 30), (20261031, 10), (1, 6)]

EDGE_SETS = {
    "huge_flood": {"water.rating.q_01mm_per_day": [0, 5, 15, 30, 50, 80, 125]},
    "dry_world": {"climate.precipitation.wet_threshold_permille": [1000] * 12},
    "cold_world": {"climate.temperature.monthly_mean_01c": [-250] * 12,
                   "climate.temperature.noise_amp_01c": [0] * 12,
                   "climate.tendency.warm_range_01c": 1},
    "hot_world": {"climate.temperature.monthly_mean_01c": [300] * 12},
    "extreme_tendency": {"climate.tendency.wet_range_permille": 900, "climate.tendency.warm_range_01c": 150},
}
EDGE_TERRAIN_SETS = {
    "river_left_edge": {"world.terrain.river_x_min": 1, "world.terrain.river_x_max": 2},
    "river_right_edge": {"world.terrain.river_x_min": 29, "world.terrain.river_x_max": 29},
}


def hx(v):
    return "0x%016X" % v


def dump(path, obj):
    data = json.dumps(obj, sort_keys=True, separators=(",", ":"), ensure_ascii=True) + "\n"
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        f.write(data)
    return hashlib.sha256(data.encode("utf-8")).hexdigest()


def terrain_obj(seed, P):
    T = m.gen_terrain(seed, P)
    return {
        "seed": str(seed), "width": T.W, "height": T.H, "river_width": T.rw,
        "xc": T.xc, "bed": T.bed, "fwL": T.fwL, "fwR": T.fwR, "twL": T.twL, "twR": T.twR,
        "cls": T.cls, "soil": T.soil, "rel": T.rel, "h": T.h, "dlat": T.dlat,
        "river": [1 if x else 0 for x in T.river],
        "flood_threshold": T.flood_threshold,
        "digest": hx(m.terrain_digest(T)),
        "validation": {k: bool(v[0]) for k, v in sorted(m.validate_terrain(T, P).items())},
    }


def world_obj(seed, years, P):
    """逐日气候、水文、水面（含预热年 y=0）。第 g 天 = y*360 + doy。"""
    days = (years + 1) * m.DAYS
    temp, rain, melt, snow, G, R, B, Q, stage, et, ext, wetn, extd = ([0] * days for _ in range(13))
    water_days = []
    state_year1 = {}

    def hook(y, doy, g, t, r, mlt, hy, stg, ext_n, wet_n, wg, ld):
        temp[g], rain[g], melt[g] = t, r, mlt
        snow[g], G[g], R[g], B[g], Q[g] = hy.snow, hy.G, hy.R, hy.B, hy.Q
        stage[g], et[g], ext[g], wetn[g] = stg, hy.last_et, ext_n, wet_n
        if ext_n > 0 or wet_n > 0:
            flat = []
            for c in sorted(wg.wet):
                flat += [c, wg.wet[c]]
            water_days.append({"g": g, "extent": ext_n, "wet": wet_n, "cells": flat})
        if y == 0 and doy == m.DAYS - 1:
            state_year1.update({"snow": hy.snow, "G": hy.G, "R": hy.R, "B": hy.B, "Q": hy.Q})

    run = m.run_years(seed, years, P, day_hook=hook)
    tend = m.tendency_all(seed, years + 1, P)
    clim = {"seed": str(seed), "years": years, "tend": [list(t) for t in tend], "temp": temp, "rain": rain,
            "digest": hx(m.climate_digest(seed, years, P))}
    hyd = {"seed": str(seed), "years": years, "melt": melt, "snow": snow, "G": G, "R": R, "B": B, "Q": Q,
           "stage": stage, "et": et, "state_at_year1_start": state_year1, "digest": hx(m.hydro_digest(seed, years, P)),
           "spring_peak_dry_run": [], "spring_peak_actual": []}
    for r_ in m.spring_forecast_check(seed, years, P):
        hyd["spring_peak_dry_run"].append(r_[2])
        hyd["spring_peak_actual"].append(r_[3])
    keep = ("year", "peak_stage", "peak_q", "peak_doy", "flood_days", "max_extent", "max_wet", "max_depth",
            "cell_days", "depth_cell_days", "spring_peak", "spring_flood_days", "precip", "class", "spring_class")
    wat = {"seed": str(seed), "years": years, "flood_threshold": run["terrain"].flood_threshold,
           "extent": ext, "wet": wetn, "days": water_days,
           "year_records": [{k: (y[k]) for k in keep} | {"flood": 1 if y["flood"] else 0, "near_flood": 1 if y["near_flood"] else 0}
                            for y in run["years"]],
           "events": [{k: e[k] for k in ("start", "end", "peak_g", "peak_stage", "peak_q", "max_extent", "max_depth",
                                          "days", "cell_days", "depth_cell_days", "year")} for e in run["events"]]}
    return clim, hyd, wat


def forecast_obj(seed, years, P):
    rows = m.spring_forecast_check(seed, years, P)
    out = {"seed": str(seed), "years": years, "sd_by_experience": {}, "samples": []}
    exps = [0, 3, 8, 15, 30]
    for e in exps:
        out["sd_by_experience"][str(e)] = m.elder_noise_sd(e, P)
    for y, r_ in enumerate(rows, 1):
        item = {"year": y, "dry_run_stage": r_[2], "actual_stage": r_[3], "actual_class": r_[1], "elder": {}}
        for e in exps:
            est, cls, sd = m.elder_forecast(seed, y, r_[3], e, P)
            item["elder"][str(e)] = [est, cls]
        out["samples"].append(item)
    return out


def signs_obj(seed, years, P):
    arr = m.sign_arrays(seed, years, P)
    dry = m.sign_truth_dryrun(seed, years, P)
    return {"seed": str(seed), "years": years, "first_global_day": m.DAYS, "lead_days": P["climate"]["signs"]["lead_days"],
            "truth": ["".join(str(x) for x in arr[k][0]) for k in range(3)],
            "shown": ["".join(str(x) for x in arr[k][1]) for k in range(3)],
            "dry_run_truth_equals": all(arr[k][0] == dry[k] for k in range(3))}


def land_obj(seed, years, P):
    T = m.gen_terrain(seed, P)
    init = m.Land(seed, T, P)
    snaps_month, snaps_year = {}, {}

    def month_hook(y, mon, ld):
        snap = {"fert": list(ld.fert), "moist": list(ld.moist), "veg": list(ld.veg)}
        if y <= 2:
            snaps_month["%d-%d" % (y, mon + 1)] = snap
        if mon == 11:
            snaps_year[str(y)] = snap

    run = m.run_years(seed, years, P, T=T, land=True, month_hook=month_hook)
    ld = run["land"]
    return {
        "seed": str(seed), "years": years,
        "note": "标签与日志里的时间是「全局日序号」；C# 里的 tick = 日序号 * TicksPerDay。土地不参与预热年（y=0）。",
        "initial": {"fert": list(init.fert), "moist": list(init.moist), "veg": list(init.veg)},
        "month_end_years_1_2": snaps_month, "year_end": snaps_year,
        "final_tags": [[list(t) for t in ld.tags[c]] for c in range(T.W * T.H)],
        "event_log": [list(e) for e in ld.log],
        "digest": hx(m.land_digest(ld)),
    }


def rng_vectors():
    out = []
    seeds = [0, 1, 13, 20261031, 2 ** 63, 2 ** 64 - 1]
    domains = [1, 2, 3, 4, 5, 6, 7, 8, 9]
    n = 0
    for s in seeds:
        for d in domains:
            for a, b in ((0, 0), (1, 2), (359, 99), (3600, 1), (4095, 63 * 64 + 23), (4000000, 1000)):
                out.append({"seed": str(s), "domain": d, "a": a, "b": b, "hash": hx(rhash(s, d, a, b)),
                            "rolls": {str(bound): roll(s, d, a, b, bound) for bound in (2, 3, 16, 100, 1000, 1001)}})
                n += 1
    return {"count": n, "vectors": out}


def main():
    args = sys.argv[1:]
    params_dir = os.path.join(ROOT, "tests", "Fixtures", "params_v0")
    out_dir = os.path.join(ROOT, "tests", "Fixtures", "expected_v0")
    i = 0
    while i < len(args):
        if args[i] == "--params":
            params_dir = os.path.abspath(args[i + 1]); i += 2
        elif args[i] == "--out":
            out_dir = os.path.abspath(args[i + 1]); i += 2
        else:
            raise SystemExit("未知参数 " + args[i])
    if os.path.realpath(params_dir) == os.path.realpath(os.path.join(ROOT, "content")):
        raise SystemExit("拒绝：技术夹具不得由 content/ 生成。请使用冻结的 tests/Fixtures/params_v0。")
    m.CONTENT = params_dir          # 之后 load_params 只会读取这个目录
    os.makedirs(out_dir, exist_ok=True)
    P = m.load_params()
    files = {}

    files["rng_vectors.json"] = dump(os.path.join(out_dir, "rng_vectors.json"), rng_vectors())
    for seed, years in SEEDS:
        files["terrain_seed%s.json" % seed] = dump(os.path.join(out_dir, "terrain_seed%s.json" % seed), terrain_obj(seed, P))
        clim, hyd, wat = world_obj(seed, years, P)
        files["climate_seed%s.json" % seed] = dump(os.path.join(out_dir, "climate_seed%s.json" % seed), clim)
        files["hydro_seed%s.json" % seed] = dump(os.path.join(out_dir, "hydro_seed%s.json" % seed), hyd)
        files["water_seed%s.json" % seed] = dump(os.path.join(out_dir, "water_seed%s.json" % seed), wat)
        files["forecast_seed%s.json" % seed] = dump(os.path.join(out_dir, "forecast_seed%s.json" % seed), forecast_obj(seed, years, P))
        files["signs_seed%s.json" % seed] = dump(os.path.join(out_dir, "signs_seed%s.json" % seed), signs_obj(seed, min(years, 10), P))
    for seed, years in LAND_SEEDS:
        files["land_seed%s.json" % seed] = dump(os.path.join(out_dir, "land_seed%s.json" % seed), land_obj(seed, years, P))
    for name, ov in sorted(EDGE_SETS.items()):
        PE = m.load_params(ov)
        clim, hyd, wat = world_obj(20261031, 3, PE)
        obj = {"name": name, "overrides": ov, "seed": "20261031", "climate": clim, "hydro": hyd, "water": wat}
        files["edge_%s.json" % name] = dump(os.path.join(out_dir, "edge_%s.json" % name), obj)
    for name, ov in sorted(EDGE_TERRAIN_SETS.items()):
        PE = m.load_params(ov)
        obj = {"name": name, "overrides": ov, "terrain": terrain_obj(1, PE)}
        files["edge_terrain_%s.json" % name] = dump(os.path.join(out_dir, "edge_terrain_%s.json" % name), obj)

    params_hash = {}
    for fn in ("world.json", "climate.json", "water.json", "land.json"):
        with open(os.path.join(params_dir, fn), "rb") as f:
            params_hash[fn] = hashlib.sha256(f.read()).hexdigest()
    kinds = {k: v for k, v in sorted(m.PARAM_KINDS.items())}
    files["param_kinds.json"] = dump(os.path.join(out_dir, "param_kinds.json"), kinds)
    manifest = {
        "format": FORMAT, "generator": "tools/export_fixtures.py", "reference": "tools/m1_ref.py",
        "params_sha256": params_hash,
        "seeds": [[str(s), y] for s, y in SEEDS], "land_seeds": [[str(s), y] for s, y in LAND_SEEDS],
        "ticks_per_day_for_documentation": TICKS_PER_DAY,
        "definitions": {
            "day": "global day g = year_index*360 + day_of_year; year_index 0 is the spin-up year, game year 1 starts at tick 0 = g 360",
            "flood_day": "at least one non-river cell is inundated by overbank river water (extent > 0)",
            "flood_year": "at least one flood day in the year",
            "severity": "continuous metrics: peak_stage, peak_q, max_extent, max_depth, flood_days, cell_days, depth_cell_days",
            "stage_class": "category derived from the year's peak stage; used by the elder forecast; not the same as flood year",
            "units": "elevation/stage/depth in mm; temperature in 0.1 C; precipitation/snow/discharge in 0.1 mm; fertility/moisture/vegetation 0..1000",
        },
        "files": files,
    }
    dump(os.path.join(out_dir, "manifest.json"), manifest)
    print("写入 %d 个夹具文件到 %s" % (len(files) + 1, out_dir))


if __name__ == "__main__":
    main()
