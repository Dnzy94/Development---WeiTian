using System;
using System.Collections.Generic;

namespace Colony.IO
{
    /// <summary>参数类别：技术 / 物理校准 / 游戏设计。每个参数有且只有一个类别。</summary>
    public enum ParamKind
    {
        Tech = 0,
        Calib = 1,
        Design = 2
    }

    /// <summary>
    /// 参数登记表。本文件由 tools/m1_ref.py 的 PARAM_KINDS 生成（见 tools/gen_param_catalog.py），
    /// 并由测试与 tests/Fixtures/expected_v0/param_kinds.json 逐项对照；不要手工编辑单条登记。
    /// 没有登记的参数（或登记了但文件里没有的参数）一律拒绝加载。
    /// </summary>
    public static class ParamCatalog
    {
        private static readonly Dictionary<string, ParamKind> Kinds = Build();

        public static int Count { get { return Kinds.Count; } }

        public static bool TryGetKind(string path, out ParamKind kind)
        {
            return Kinds.TryGetValue(path, out kind);
        }

        /// <summary>按字典序排列的全部参数路径（排序是为了让输出与比较与插入顺序无关）。</summary>
        public static string[] SortedPaths()
        {
            string[] paths = new string[Kinds.Count];
            int i = 0;
            foreach (KeyValuePair<string, ParamKind> pair in Kinds)
            {
                paths[i] = pair.Key;
                i++;
            }
            Array.Sort(paths, StringComparer.Ordinal);
            return paths;
        }

        private static Dictionary<string, ParamKind> Build()
        {
            Dictionary<string, ParamKind> d = new Dictionary<string, ParamKind>();
            d.Add("world.grid.width", ParamKind.Tech);
            d.Add("world.grid.height", ParamKind.Tech);
            d.Add("world.grid.cell_size_m", ParamKind.Design);
            d.Add("world.terrain.river_width_cells", ParamKind.Design);
            d.Add("world.terrain.river_x_min", ParamKind.Tech);
            d.Add("world.terrain.river_x_max", ParamKind.Tech);
            d.Add("world.terrain.meander_momentum_permille", ParamKind.Design);
            d.Add("world.terrain.bed_top_mm", ParamKind.Tech);
            d.Add("world.terrain.bed_drop_mm_per_row", ParamKind.Design);
            d.Add("world.terrain.bank_height_mm", ParamKind.Design);
            d.Add("world.terrain.floodplain_width_base", ParamKind.Design);
            d.Add("world.terrain.floodplain_width_var", ParamKind.Design);
            d.Add("world.terrain.terrace_width_base", ParamKind.Design);
            d.Add("world.terrain.terrace_width_var", ParamKind.Design);
            d.Add("world.terrain.forest_band_cells", ParamKind.Design);
            d.Add("world.terrain.floodplain_slope_mm", ParamKind.Design);
            d.Add("world.terrain.terrace_scarp_mm", ParamKind.Design);
            d.Add("world.terrain.terrace_slope_mm", ParamKind.Design);
            d.Add("world.terrain.hill_scarp_mm", ParamKind.Design);
            d.Add("world.terrain.hill_slope_mm", ParamKind.Design);
            d.Add("world.terrain.width_noise_period_rows", ParamKind.Tech);
            d.Add("world.terrain.elev_noise_period_cells", ParamKind.Tech);
            d.Add("world.terrain.floodplain_noise_mm", ParamKind.Design);
            d.Add("world.terrain.terrace_noise_mm", ParamKind.Design);
            d.Add("world.terrain.hill_noise_mm", ParamKind.Design);
            d.Add("world.soil.noise_period_cells", ParamKind.Tech);
            d.Add("world.soil.weights_permille", ParamKind.Design);
            d.Add("climate.calendar.days_per_year", ParamKind.Tech);
            d.Add("climate.calendar.spinup_years", ParamKind.Tech);
            d.Add("climate.temperature.monthly_mean_01c", ParamKind.Calib);
            d.Add("climate.temperature.noise_period_days", ParamKind.Tech);
            d.Add("climate.temperature.noise_amp_01c", ParamKind.Calib);
            d.Add("climate.tendency.warm_range_01c", ParamKind.Design);
            d.Add("climate.tendency.wet_range_permille", ParamKind.Design);
            d.Add("climate.tendency.shape_rolls", ParamKind.Tech);
            d.Add("climate.tendency.extreme_fraction_permille", ParamKind.Design);
            d.Add("climate.tendency.max_consecutive_extreme", ParamKind.Design);
            d.Add("climate.precipitation.noise_period_days", ParamKind.Tech);
            d.Add("climate.precipitation.daily_jitter_weight", ParamKind.Tech);
            d.Add("climate.precipitation.wet_threshold_permille", ParamKind.Calib);
            d.Add("climate.precipitation.amount_divisor", ParamKind.Calib);
            d.Add("climate.precipitation.wet_shift_divisor", ParamKind.Tech);
            d.Add("climate.forecast.elder_noise_sd_novice_mm", ParamKind.Design);
            d.Add("climate.forecast.elder_noise_sd_per_year_mm", ParamKind.Design);
            d.Add("climate.forecast.elder_noise_sd_min_mm", ParamKind.Design);
            d.Add("climate.signs.lead_days", ParamKind.Design);
            d.Add("climate.signs.heavy_rain_01mm", ParamKind.Design);
            d.Add("climate.signs.strong_melt_01mm", ParamKind.Design);
            d.Add("climate.signs.hard_frost_01c", ParamKind.Design);
            d.Add("climate.signs.detect_permille", ParamKind.Design);
            d.Add("climate.signs.false_alarm_permille", ParamKind.Design);
            d.Add("water.snow.snow_below_01c", ParamKind.Tech);
            d.Add("water.snow.degree_day_01mm_per_c", ParamKind.Calib);
            d.Add("water.snow.rain_on_snow_permille", ParamKind.Calib);
            d.Add("water.runoff.soil_capacity_01mm", ParamKind.Calib);
            d.Add("water.runoff.runoff_min_permille", ParamKind.Calib);
            d.Add("water.runoff.runoff_max_permille", ParamKind.Calib);
            d.Add("water.runoff.soil_leak_permille", ParamKind.Calib);
            d.Add("water.runoff.et_coefficient", ParamKind.Calib);
            d.Add("water.reservoirs.quick_k_permille", ParamKind.Calib);
            d.Add("water.reservoirs.base_k_permille", ParamKind.Calib);
            d.Add("water.rating.q_01mm_per_day", ParamKind.Design);
            d.Add("water.rating.stage_mm", ParamKind.Design);
            d.Add("water.flood.bankfull_mm", ParamKind.Design);
            d.Add("water.flood.ordinary_max_stage_mm", ParamKind.Design);
            d.Add("water.flood.serious_max_stage_mm", ParamKind.Design);
            d.Add("water.flood.spring_days", ParamKind.Tech);
            d.Add("water.ground.drain_mm_per_day", ParamKind.Design);
            d.Add("land.fertility.base_by_soil", ParamKind.Design);
            d.Add("land.fertility.bonus_by_class", ParamKind.Design);
            d.Add("land.fertility.noise_range", ParamKind.Tech);
            d.Add("land.drainage.by_soil_permille", ParamKind.Design);
            d.Add("land.flood_effect.silt_max_depth_mm", ParamKind.Design);
            d.Add("land.flood_effect.silt_gain", ParamKind.Design);
            d.Add("land.flood_effect.scour_depth_mm", ParamKind.Design);
            d.Add("land.flood_effect.scour_near_channel_cells", ParamKind.Design);
            d.Add("land.flood_effect.scour_loss", ParamKind.Design);
            d.Add("land.flood_effect.veg_damage_days", ParamKind.Design);
            d.Add("land.flood_effect.veg_damage", ParamKind.Design);
            d.Add("land.vegetation.target_by_class", ParamKind.Design);
            d.Add("land.vegetation.season_factor_permille", ParamKind.Design);
            d.Add("land.vegetation.approach_permille", ParamKind.Tech);
            d.Add("land.moisture.rain_gain_divisor", ParamKind.Calib);
            d.Add("land.moisture.et_loss_divisor", ParamKind.Calib);
            d.Add("land.moisture.leak_permille_of_drainage", ParamKind.Calib);
            d.Add("land.moisture.flood_saturation", ParamKind.Tech);
            d.Add("land.tags.max_per_cell", ParamKind.Tech);
            return d;
        }
    }
}
