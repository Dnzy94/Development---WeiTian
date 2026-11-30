
#### 技术参数（21 个）
| 参数 | 当前值 |
|---|---|
| `world.grid.width` | `32` |
| `world.grid.height` | `32` |
| `world.terrain.river_x_min` | `9` |
| `world.terrain.river_x_max` | `20` |
| `world.terrain.bed_top_mm` | `30000` |
| `world.terrain.width_noise_period_rows` | `6` |
| `world.terrain.elev_noise_period_cells` | `4` |
| `world.soil.noise_period_cells` | `4` |
| `climate.calendar.days_per_year` | `360` |
| `climate.calendar.spinup_years` | `1` |
| `climate.temperature.noise_period_days` | `5` |
| `climate.tendency.shape_rolls` | `2` |
| `climate.precipitation.noise_period_days` | `5` |
| `climate.precipitation.daily_jitter_weight` | `1` |
| `climate.precipitation.wet_shift_divisor` | `10` |
| `water.snow.snow_below_01c` | `0` |
| `water.flood.spring_days` | `90` |
| `land.fertility.noise_range` | `100` |
| `land.vegetation.approach_permille` | `200` |
| `land.moisture.flood_saturation` | `1000` |
| `land.tags.max_per_cell` | `4` |

#### 校准参数（16 个）
| 参数 | 当前值 |
|---|---|
| `climate.temperature.monthly_mean_01c` | `[15, 60, 105, 145, 175, 190, 170, 125, 75, 25, -20, -30]` |
| `climate.temperature.noise_amp_01c` | `[90, 80, 70, 60, 60, 60, 60, 60, 70, 80, 90, 90]` |
| `climate.precipitation.wet_threshold_permille` | `[560, 570, 590, 600, 610, 620, 610, 590, 570, 560, 570, 580]` |
| `climate.precipitation.amount_divisor` | `430` |
| `water.snow.degree_day_01mm_per_c` | `30` |
| `water.snow.rain_on_snow_permille` | `100` |
| `water.runoff.soil_capacity_01mm` | `2500` |
| `water.runoff.runoff_min_permille` | `100` |
| `water.runoff.runoff_max_permille` | `800` |
| `water.runoff.soil_leak_permille` | `20` |
| `water.runoff.et_coefficient` | `15` |
| `water.reservoirs.quick_k_permille` | `300` |
| `water.reservoirs.base_k_permille` | `30` |
| `land.moisture.rain_gain_divisor` | `7` |
| `land.moisture.et_loss_divisor` | `8` |
| `land.moisture.leak_permille_of_drainage` | `150` |

#### 游戏设计参数（50 个）
| 参数 | 当前值 |
|---|---|
| `world.grid.cell_size_m` | `50` |
| `world.terrain.river_width_cells` | `2` |
| `world.terrain.meander_momentum_permille` | `650` |
| `world.terrain.bed_drop_mm_per_row` | `120` |
| `world.terrain.bank_height_mm` | `1500` |
| `world.terrain.floodplain_width_base` | `3` |
| `world.terrain.floodplain_width_var` | `3` |
| `world.terrain.terrace_width_base` | `3` |
| `world.terrain.terrace_width_var` | `3` |
| `world.terrain.forest_band_cells` | `4` |
| `world.terrain.floodplain_slope_mm` | `400` |
| `world.terrain.terrace_scarp_mm` | `600` |
| `world.terrain.terrace_slope_mm` | `150` |
| `world.terrain.hill_scarp_mm` | `400` |
| `world.terrain.hill_slope_mm` | `1100` |
| `world.terrain.floodplain_noise_mm` | `300` |
| `world.terrain.terrace_noise_mm` | `250` |
| `world.terrain.hill_noise_mm` | `700` |
| `world.soil.weights_permille` | `{'river': [0, 0, 1000], 'floodplain': [550, 300, 150], 'terrace': [750, 100, 150], 'forest': [600, 100, 300], 'hills': [300, 50, 650]}` |
| `climate.tendency.warm_range_01c` | `20` |
| `climate.tendency.wet_range_permille` | `300` |
| `climate.tendency.extreme_fraction_permille` | `800` |
| `climate.tendency.max_consecutive_extreme` | `1` |
| `climate.forecast.elder_noise_sd_novice_mm` | `1200` |
| `climate.forecast.elder_noise_sd_per_year_mm` | `45` |
| `climate.forecast.elder_noise_sd_min_mm` | `250` |
| `climate.signs.lead_days` | `3` |
| `climate.signs.heavy_rain_01mm` | `200` |
| `climate.signs.strong_melt_01mm` | `100` |
| `climate.signs.hard_frost_01c` | `-100` |
| `climate.signs.detect_permille` | `[750, 800, 850]` |
| `climate.signs.false_alarm_permille` | `[60, 50, 40]` |
| `water.rating.q_01mm_per_day` | `[0, 20, 60, 120, 200, 320, 500]` |
| `water.rating.stage_mm` | `[300, 700, 1100, 1500, 2300, 3200, 4400]` |
| `water.flood.bankfull_mm` | `1500` |
| `water.flood.ordinary_max_stage_mm` | `2500` |
| `water.flood.serious_max_stage_mm` | `3500` |
| `water.ground.drain_mm_per_day` | `[120, 40, 300]` |
| `land.fertility.base_by_soil` | `[700, 600, 300]` |
| `land.fertility.bonus_by_class` | `[0, 150, 0, -100, -250]` |
| `land.drainage.by_soil_permille` | `[550, 200, 850]` |
| `land.flood_effect.silt_max_depth_mm` | `2000` |
| `land.flood_effect.silt_gain` | `40` |
| `land.flood_effect.scour_depth_mm` | `2200` |
| `land.flood_effect.scour_near_channel_cells` | `2` |
| `land.flood_effect.scour_loss` | `60` |
| `land.flood_effect.veg_damage_days` | `5` |
| `land.flood_effect.veg_damage` | `250` |
| `land.vegetation.target_by_class` | `[0, 700, 500, 900, 600]` |
| `land.vegetation.season_factor_permille` | `[700, 850, 1000, 1000, 1000, 1000, 950, 850, 700, 450, 300, 400]` |
