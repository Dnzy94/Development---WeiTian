#!/usr/bin/env python3
"""
参考模型（Python）自身的测试。C# 实现之前，先证明「规格」是自洽、确定、边界稳健的。
运行：python3 tools/test_reference.py
注意：不对洪水频率、淹没范围、预报可靠度这类「游戏设计结果」做断言，只检查技术正确性与宽松的物理合理性。
"""
import collections
import os
import statistics
import sys
import unittest

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import m1_ref as m  # noqa: E402

P0 = m.load_params()
SEEDS_EDGE = [0, 1, 13, 20261031, 2 ** 64 - 1]


class TestDefinitions(unittest.TestCase):
    def test_flood_day_year_and_threshold_are_consistent(self):
        for s in range(1, 61):
            r = m.run_years(s, 30, P0)
            thr = r["terrain"].flood_threshold
            for y in r["years"]:
                self.assertEqual(y["flood"], y["flood_days"] > 0)
                self.assertEqual(y["flood"], y["max_extent"] > 0)
                if y["flood"]:
                    self.assertGreater(y["peak_stage"], thr)
                if y["peak_stage"] <= thr:
                    self.assertFalse(y["flood"])
                self.assertEqual(y["near_flood"], y["class"] >= 1 and not y["flood"])

    def test_severity_metrics_are_continuous_and_consistent(self):
        for s in range(1, 41):
            r = m.run_years(s, 30, P0)
            for y in r["years"]:
                if y["flood"]:
                    self.assertGreaterEqual(y["cell_days"], y["flood_days"])
                    self.assertGreaterEqual(y["cell_days"], y["max_extent"])
                    self.assertGreaterEqual(y["depth_cell_days"], y["cell_days"])
                    self.assertGreater(y["max_depth"], 0)
                    self.assertGreater(y["peak_q"], 0)
                else:
                    self.assertEqual((y["cell_days"], y["depth_cell_days"], y["max_extent"]), (0, 0, 0))
            for e in r["events"]:
                self.assertGreaterEqual(e["end"] - e["start"] + 1, e["days"])
                self.assertGreaterEqual(e["cell_days"], e["days"])
                self.assertLessEqual(e["max_extent"], e["cell_days"])
                self.assertGreaterEqual(e["peak_stage"], r["terrain"].flood_threshold)

    def test_flooded_cells_are_connected_to_the_river_and_monotone_in_stage(self):
        for s in range(1, 41):
            T = m.gen_terrain(s, P0)
            wg = m.WaterGrid(T, P0)
            prev = None
            for stage in range(1400, 4601, 100):
                wg.wet = {}
                wg.update(stage)
                ext = set(wg.wet)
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
                self.assertEqual(reach, len(ext))
                if prev is not None:
                    self.assertTrue(prev.issubset(ext))
                prev = ext

    def test_recession_never_increases_without_new_overbank(self):
        for s in range(1, 21):
            d = m.run_years(s, 30, P0, daily=True)["daily"]
            for i in range(1, len(d)):
                if d[i]["extent"] == 0 and d[i]["wet"] > d[i - 1]["wet"]:
                    self.fail("无漫溢时积水格数上升：seed %d day %d" % (s, i))


class TestDeterminism(unittest.TestCase):
    def test_same_seed_same_everything_and_different_seed_differs(self):
        a = (m.terrain_digest(m.gen_terrain(7, P0)), m.climate_digest(7, 5, P0), m.hydro_digest(7, 5, P0))
        b = (m.terrain_digest(m.gen_terrain(7, P0)), m.climate_digest(7, 5, P0), m.hydro_digest(7, 5, P0))
        c = (m.terrain_digest(m.gen_terrain(8, P0)), m.climate_digest(8, 5, P0), m.hydro_digest(8, 5, P0))
        self.assertEqual(a, b)
        self.assertTrue(all(x != y for x, y in zip(a, c)))

    def test_edge_seeds_run_and_repeat(self):
        for s in SEEDS_EDGE:
            r1 = m.run_years(s, 3, P0, land=True)
            r2 = m.run_years(s, 3, P0, land=True)
            self.assertEqual([y["peak_stage"] for y in r1["years"]], [y["peak_stage"] for y in r2["years"]])
            self.assertEqual(m.land_digest(r1["land"]), m.land_digest(r2["land"]))

    def test_one_way_dependency_between_layers(self):
        seed = 20261031
        base = (m.terrain_digest(m.gen_terrain(seed, P0)), m.climate_digest(seed, 6, P0), m.hydro_digest(seed, 6, P0))
        Pl = m.load_params({"land.flood_effect.silt_gain": 90, "land.vegetation.approach_permille": 400})
        a = (m.terrain_digest(m.gen_terrain(seed, Pl)), m.climate_digest(seed, 6, Pl), m.hydro_digest(seed, 6, Pl))
        self.assertEqual(a, base)
        Pw = m.load_params({"water.rating.q_01mm_per_day": [q * 2 for q in P0["water"]["rating"]["q_01mm_per_day"]]})
        b = (m.terrain_digest(m.gen_terrain(seed, Pw)), m.climate_digest(seed, 6, Pw), m.hydro_digest(seed, 6, Pw))
        self.assertEqual(b[:2], base[:2])
        self.assertNotEqual(b[2], base[2])


class TestForecastAndSigns(unittest.TestCase):
    def test_T8_dry_run_equals_actual_spring_peak(self):
        n = bad = 0
        for s in range(1, 61):
            for r in m.spring_forecast_check(s, 30, P0):
                n += 1
                if r[2] != r[3]:
                    bad += 1
        self.assertEqual(bad, 0)
        self.assertEqual(n, 60 * 30)

    def test_elder_forecast_is_uncertain_and_improves_with_experience(self):
        rows = []
        for s in range(1, 121):
            for y, r in enumerate(m.spring_forecast_check(s, 30, P0), 1):
                rows.append((s, y, r[3]))
        acc = {}
        for e in (0, 15, 30):
            right = sum(1 for s, y, act in rows if m.elder_forecast(s, y, act, e, P0)[1] == m.flood_class(act, P0["water"]))
            acc[e] = right / len(rows)
        self.assertLess(acc[0], 0.97)       # 新手必须会错
        self.assertLess(acc[30], 1.0)       # 老手也不是 100%
        self.assertLess(acc[0], acc[15] + 1e-9)
        self.assertLess(acc[15], acc[30] + 1e-9)
        # 同一年的「运气」与经验无关：噪声归一化值相同
        a = m.elder_forecast(5, 3, 3000, 0, P0)
        b = m.elder_forecast(5, 3, 3000, 30, P0)
        self.assertTrue(abs((a[0] - 3000) * b[2] - (b[0] - 3000) * a[2]) <= max(a[2], b[2]))  # 噪声与 sd 成比例（取整误差内）

    def test_signs_can_hit_miss_and_false_alarm(self):
        agg = [[0, 0, 0, 0] for _ in range(3)]
        for s in range(1, 21):
            for k, v in enumerate(m.sign_stats(s, 10, P0)):
                for i in range(4):
                    agg[k][i] += v[i]
        for k in range(3):
            td, hit, qd, fa = agg[k]
            self.assertGreater(td, 0)
            self.assertGreater(hit, 0)
            self.assertGreater(td - hit, 0, "必须有漏报")
            self.assertGreater(fa, 0, "必须有误报")
            self.assertLess(hit / td, 1.0)

    def test_sign_dry_run_truth_equals_array_truth_and_leaks_nothing_beyond_window(self):
        for s in (1, 2, 20261031):
            arr = m.sign_arrays(s, 6, P0)
            dry = m.sign_truth_dryrun(s, 6, P0)
            for k in range(3):
                self.assertEqual(arr[k][0], dry[k])

    def test_signs_use_global_day_keys(self):
        s = 20261031
        sg = P0["climate"]["signs"]
        arr = m.sign_arrays(s, 4, P0)
        for k in range(3):
            tr, sh = arr[k]
            for d in (0, 1, 100, 500, 1000):
                r = m.roll(s, m.DOM_SIGN, m.DAYS + d, k, 1000)   # 独立重算：键必须是「全局日序号」
                expect = r < (sg["detect_permille"][k] if tr[d] else sg["false_alarm_permille"][k])
                self.assertEqual(sh[d], 1 if expect else 0)


class TestLand(unittest.TestCase):
    def test_land_is_excluded_from_spinup_and_stays_in_range(self):
        spinup_flood_seeds = 0
        for s in range(1, 61):
            seen = []

            def hook(y, doy, g, temp, rain, melt, hy, stage, ext_n, wet_n, wg, ld):
                if y == 0 and ext_n > 0:
                    seen.append(g)

            m.run_years(s, 1, P0, day_hook=hook)
            if seen:
                spinup_flood_seeds += 1
        self.assertGreater(spinup_flood_seeds, 0, "测试样本必须包含预热年发生洪水的种子，否则无判别力")
        for s in range(1, 61):
            T = m.gen_terrain(s, P0)
            r = m.run_years(s, 30, P0, T=T, land=True)
            ld = r["land"]
            for e in ld.log:
                self.assertGreaterEqual(e[0], m.DAYS)
            for c in range(T.W * T.H):
                self.assertTrue(0 <= ld.fert[c] <= 1000 and 0 <= ld.moist[c] <= 1000 and 0 <= ld.veg[c] <= 1000)
                self.assertLessEqual(len(ld.tags[c]), P0["land"]["tags"]["max_per_cell"])
                for k, g, st in ld.tags[c]:
                    self.assertGreaterEqual(g, m.DAYS)

    def test_scour_path_works_when_threshold_is_low(self):
        P = m.load_params({"land.flood_effect.scour_depth_mm": 500})
        n = 0
        for s in range(1, 11):
            T = m.gen_terrain(s, P)
            ld = m.run_years(s, 30, P, T=T, land=True)["land"]
            for e in ld.log:
                if e[5] == 3:
                    n += 1
                    self.assertEqual(e[4], 1)
                    self.assertGreaterEqual(e[2], 500)
                    self.assertLessEqual(e[7], e[6])
        self.assertGreater(n, 0)


class TestBoundaryAndExtremeParameters(unittest.TestCase):
    def _hydro_invariants(self, P, seed=20261031, years=3):
        W = P["water"]
        tend = m.tendency_all(seed, years + 1, P)
        wx = m.make_weather(seed, P)
        hy = m.Hydro()
        prev_q = prev_s = None
        for y in range(years + 1):
            for doy in range(m.DAYS):
                t, r = wx(y, doy, tend[y])
                self.assertGreaterEqual(r, 0)
                melt = m.hydro_step(hy, t, r, W)
                self.assertTrue(hy.snow >= 0 and hy.G >= 0 and hy.R >= 0 and hy.B >= 0 and hy.Q >= 0 and melt >= 0)
                st = m.stage_of(hy.Q, W)
                self.assertGreaterEqual(st, W["rating"]["stage_mm"][0])
                if prev_q is not None and hy.Q != prev_q:
                    self.assertEqual(hy.Q > prev_q, st > prev_s)  # 流量变化时水位必须同向严格变化
                prev_q, prev_s = hy.Q, st
        return hy

    def test_huge_flood_world_extrapolates_rating_and_floods_everything_connected(self):
        P = m.load_params({"water.rating.q_01mm_per_day": [q // 4 if q > 0 else 0 for q in P0["water"]["rating"]["q_01mm_per_day"]]})
        self._hydro_invariants(P)
        r = m.run_years(20261031, 5, P, daily=True)
        T = r["terrain"]
        top = max(d["stage"] for d in r["daily"])
        self.assertGreater(top, P["water"]["rating"]["stage_mm"][-1], "应触发评级曲线外推")
        N = T.W * T.H
        self.assertGreater(max(d["extent"] for d in r["daily"]), 300)
        for d in r["daily"]:
            self.assertLessEqual(d["extent"], N - len(T.river_cells))

    def test_dry_world_has_no_rain_no_flood_and_q_decays(self):
        P = m.load_params({"climate.precipitation.wet_threshold_permille": [1000] * 12})
        hy = self._hydro_invariants(P)
        r = m.run_years(20261031, 3, P)
        self.assertTrue(all(y["precip"] == 0 and not y["flood"] for y in r["years"]))
        self.assertLess(hy.Q, 20)

    def test_cold_world_accumulates_snow_without_melt(self):
        P = m.load_params({"climate.temperature.monthly_mean_01c": [-250] * 12,
                           "climate.temperature.noise_amp_01c": [0] * 12,
                           "climate.tendency.warm_range_01c": 1})
        hy = self._hydro_invariants(P)
        self.assertGreater(hy.snow, 0)
        r = m.run_years(20261031, 3, P)
        self.assertTrue(all(not y["flood"] for y in r["years"]))

    def test_hot_world_has_no_snow(self):
        P = m.load_params({"climate.temperature.monthly_mean_01c": [300] * 12})
        hy = self._hydro_invariants(P)
        self.assertEqual(hy.snow, 0)

    def test_extreme_tendency_ranges_stay_valid(self):
        P = m.load_params({"climate.tendency.wet_range_permille": 900, "climate.tendency.warm_range_01c": 150})
        r = m.run_years(20261031, 5, P)
        for y in r["years"]:
            self.assertTrue(-900 <= y["tend"][1] <= 900 and -150 <= y["tend"][0] <= 150)
            self.assertGreaterEqual(y["precip"], 0)

    def test_terrain_valid_for_extreme_river_bounds(self):
        for xmin, xmax in ((1, 2), (29, 29), (0, 29)):
            P = m.load_params({"world.terrain.river_x_min": xmin, "world.terrain.river_x_max": xmax})
            for s in (1, 2, 3):
                T = m.gen_terrain(s, P)
                for y in range(T.H):
                    xs = [x for x in range(T.W) if T.river[y * T.W + x]]
                    self.assertEqual(len(xs), T.rw)
                self.assertTrue(m.validate_terrain(T, P)["河道只有一个连通分量（无断河、无孤立河段）"][0])


class TestStatisticalSanity(unittest.TestCase):
    """只检查技术正确性与物理量级（校准目标），不检查洪水频率。"""

    def test_climatology_and_water_balance(self):
        precip, seas = [], [[], [], [], []]
        melt_gt = 0
        for s in range(1, 41):
            tend = m.tendency_all(s, 6, P0)
            wx = m.make_weather(s, P0)
            for y in range(1, 6):
                tp = 0
                for doy in range(m.DAYS):
                    t, r = wx(y, doy, tend[y])
                    tp += r
                    seas[doy // 90].append(t)
                precip.append(tp)
        self.assertTrue(600 <= statistics.mean(precip) / 10 <= 900)
        means = [statistics.mean(x) for x in seas]
        self.assertTrue(means[3] < means[0] < means[2] < means[1])

    def test_flood_frequency_is_neither_zero_nor_always(self):
        n = nf = 0
        for s in range(1, 61):
            for y in m.run_years(s, 30, P0)["years"]:
                n += 1
                nf += y["flood"]
        self.assertTrue(0 < nf < n)

    def test_tendency_streak_rule(self):
        ext = P0["climate"]["tendency"]["wet_range_permille"] * P0["climate"]["tendency"]["extreme_fraction_permille"] // 1000
        for s in range(1, 301):
            t = m.tendency_all(s, 31, P0)
            for i in range(1, 31):
                a, b = t[i - 1][1], t[i][1]
                self.assertFalse(a >= ext and b >= ext)
                self.assertFalse(a <= -ext and b <= -ext)

    def test_terrain_validation_for_many_seeds(self):
        for s in range(1, 201):
            T = m.gen_terrain(s, P0)
            for k, (ok, note) in m.validate_terrain(T, P0).items():
                self.assertTrue(ok, "seed %d: %s %s" % (s, k, note))

    def test_every_parameter_is_classified(self):
        self.assertEqual(set(m.PARAM_KINDS.values()), {"tech", "calib", "design"})
        with self.assertRaises(SystemExit):
            # 删掉一个分类，加载必须拒绝
            saved = m.PARAM_KINDS.pop("water.flood.bankfull_mm")
            try:
                m.load_params()
            finally:
                m.PARAM_KINDS["water.flood.bankfull_mm"] = saved


if __name__ == "__main__":
    unittest.main(verbosity=1)
