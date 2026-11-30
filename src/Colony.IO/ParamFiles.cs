using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Colony.Core.World;
using Newtonsoft.Json.Linq;

namespace Colony.IO
{
    /// <summary>
    /// 一个目录里的四个参数文件（world / climate / water / land）。
    /// 作用：读取、按参数路径（file.section.key）取值与覆盖、强制参数类别登记、把 world 部分解析成 Core 的 typed 数据。
    /// 使用 JObject 手工取值，不依赖基于反射的反序列化，对 IL2CPP 裁剪更稳。
    /// Core 不依赖 JSON；解析只发生在这一层。
    /// </summary>
    public sealed class ParamFiles
    {
        private static readonly string[] Names = new string[] { "world", "climate", "water", "land" };
        private static readonly string[] ClassNames = new string[] { "river", "floodplain", "terrace", "forest", "hills" };

        private readonly JObject[] _roots = new JObject[4];

        private ParamFiles()
        {
        }

        public static ParamFiles Read(string directory)
        {
            ParamFiles files = new ParamFiles();
            for (int i = 0; i < Names.Length; i++)
            {
                string path = Path.Combine(directory, Names[i] + ".json");
                string text = File.ReadAllText(path, Encoding.UTF8);
                JObject root = JToken.Parse(text) as JObject;
                if (root == null) throw new InvalidDataException(path + " 的顶层必须是对象");
                files._roots[i] = root;
            }
            return files;
        }

        private JToken Navigate(string[] parts, int count, string fullPath)
        {
            int fileIndex = Array.IndexOf(Names, parts[0]);
            if (fileIndex < 0) throw new ArgumentException("未知的参数文件: " + fullPath);
            JToken current = _roots[fileIndex];
            for (int i = 1; i < count; i++)
            {
                JObject obj = current as JObject;
                if (obj == null) throw new ArgumentException("参数路径不存在: " + fullPath);
                JToken next;
                if (!obj.TryGetValue(parts[i], out next)) throw new ArgumentException("参数路径不存在: " + fullPath);
                current = next;
            }
            return current;
        }

        private static string[] SplitPath(string path)
        {
            string[] parts = path.Split('.');
            if (parts.Length < 3) throw new ArgumentException("参数路径必须形如 file.section.key: " + path);
            return parts;
        }

        public JToken Get(string path)
        {
            string[] parts = SplitPath(path);
            return Navigate(parts, parts.Length, path);
        }

        public int GetInt(string path)
        {
            return ToInt(Get(path), path);
        }

        /// <summary>读取一个整数数组参数。</summary>
        public int[] GetIntArray(string path)
        {
            JArray array = Get(path) as JArray;
            if (array == null) throw new InvalidDataException("参数必须是数组: " + path);
            int[] values = new int[array.Count];
            for (int i = 0; i < values.Length; i++) values[i] = ToInt(array[i], path);
            return values;
        }

        /// <summary>覆盖一个已存在的参数（用于极端参数夹具）。路径不存在则抛异常，防止拼写错误被悄悄忽略。</summary>
        public void SetOverride(string path, JToken value)
        {
            string[] parts = SplitPath(path);
            Navigate(parts, parts.Length, path);
            JObject parent = Navigate(parts, parts.Length - 1, path) as JObject;
            if (parent == null) throw new ArgumentException("参数路径不存在: " + path);
            parent[parts[parts.Length - 1]] = value.DeepClone();
        }

        /// <summary>全部叶子参数的路径。规则与 Python 参考实现一致：展开到 file.section.key 三层，第三层的值（数字、数组、对象）整体算一个参数。</summary>
        public List<string> LeafPaths()
        {
            List<string> paths = new List<string>();
            for (int i = 0; i < Names.Length; i++) AddLeaves(Names[i], _roots[i], paths);
            return paths;
        }

        private static void AddLeaves(string prefix, JToken node, List<string> output)
        {
            JObject obj = node as JObject;
            int dots = 0;
            for (int i = 0; i < prefix.Length; i++)
            {
                if (prefix[i] == '.') dots++;
            }
            if (obj != null && dots < 2)
            {
                foreach (JProperty property in obj.Properties()) AddLeaves(prefix + "." + property.Name, property.Value, output);
            }
            else
            {
                output.Add(prefix);
            }
        }

        /// <summary>强制参数类别：文件里的每个参数都必须已在 ParamCatalog 登记，登记的每个参数也必须在文件里出现。</summary>
        public void Validate()
        {
            List<string> leaves = LeafPaths();
            HashSet<string> leafSet = new HashSet<string>(leaves);
            List<string> unknown = new List<string>();
            for (int i = 0; i < leaves.Count; i++)
            {
                ParamKind kind;
                if (!ParamCatalog.TryGetKind(leaves[i], out kind)) unknown.Add(leaves[i]);
            }
            List<string> missing = new List<string>();
            string[] catalog = ParamCatalog.SortedPaths();
            for (int i = 0; i < catalog.Length; i++)
            {
                if (!leafSet.Contains(catalog[i])) missing.Add(catalog[i]);
            }
            if (unknown.Count > 0 || missing.Count > 0)
            {
                throw new InvalidDataException("参数登记不一致。未登记类别的参数：[" + string.Join(", ", unknown.ToArray())
                    + "]；登记了但文件里没有的参数：[" + string.Join(", ", missing.ToArray()) + "]");
            }
        }

        private static int ToInt(JToken token, string what)
        {
            if (token == null || token.Type != JTokenType.Integer) throw new InvalidDataException("参数必须是整数: " + what);
            long value = token.Value<long>();
            if (value < int.MinValue || value > int.MaxValue) throw new InvalidDataException("参数超出 int 范围: " + what);
            return (int)value;
        }

        /// <summary>校验类别登记后，把 world.json 解析成 Core 的 typed 数据。</summary>
        public WorldParams ToWorldParams()
        {
            Validate();
            WorldParams p = new WorldParams();

            p.Grid.Width = GetInt("world.grid.width");
            p.Grid.Height = GetInt("world.grid.height");
            p.Grid.CellSizeM = GetInt("world.grid.cell_size_m");

            TerrainParams t = p.Terrain;
            t.RiverWidthCells = GetInt("world.terrain.river_width_cells");
            t.RiverXMin = GetInt("world.terrain.river_x_min");
            t.RiverXMax = GetInt("world.terrain.river_x_max");
            t.MeanderMomentumPermille = GetInt("world.terrain.meander_momentum_permille");
            t.BedTopMm = GetInt("world.terrain.bed_top_mm");
            t.BedDropMmPerRow = GetInt("world.terrain.bed_drop_mm_per_row");
            t.BankHeightMm = GetInt("world.terrain.bank_height_mm");
            t.FloodplainWidthBase = GetInt("world.terrain.floodplain_width_base");
            t.FloodplainWidthVar = GetInt("world.terrain.floodplain_width_var");
            t.TerraceWidthBase = GetInt("world.terrain.terrace_width_base");
            t.TerraceWidthVar = GetInt("world.terrain.terrace_width_var");
            t.ForestBandCells = GetInt("world.terrain.forest_band_cells");
            t.FloodplainSlopeMm = GetInt("world.terrain.floodplain_slope_mm");
            t.TerraceScarpMm = GetInt("world.terrain.terrace_scarp_mm");
            t.TerraceSlopeMm = GetInt("world.terrain.terrace_slope_mm");
            t.HillScarpMm = GetInt("world.terrain.hill_scarp_mm");
            t.HillSlopeMm = GetInt("world.terrain.hill_slope_mm");
            t.WidthNoisePeriodRows = GetInt("world.terrain.width_noise_period_rows");
            t.ElevNoisePeriodCells = GetInt("world.terrain.elev_noise_period_cells");
            t.FloodplainNoiseMm = GetInt("world.terrain.floodplain_noise_mm");
            t.TerraceNoiseMm = GetInt("world.terrain.terrace_noise_mm");
            t.HillNoiseMm = GetInt("world.terrain.hill_noise_mm");

            p.Soil.NoisePeriodCells = GetInt("world.soil.noise_period_cells");
            JObject weights = Get("world.soil.weights_permille") as JObject;
            if (weights == null || weights.Count != ClassNames.Length)
                throw new InvalidDataException("world.soil.weights_permille 必须是包含 5 个地貌类别的对象");
            p.Soil.WeightsPermille = new int[ClassNames.Length][];
            for (int i = 0; i < ClassNames.Length; i++)
            {
                JArray row = weights[ClassNames[i]] as JArray;
                if (row == null || row.Count != SoilParams.SoilTypeCount)
                    throw new InvalidDataException("world.soil.weights_permille." + ClassNames[i] + " 必须有 3 个整数");
                int[] values = new int[SoilParams.SoilTypeCount];
                for (int j = 0; j < values.Length; j++) values[j] = ToInt(row[j], "world.soil.weights_permille." + ClassNames[i]);
                p.Soil.WeightsPermille[i] = values;
            }

            p.Validate();
            return p;
        }

        /// <summary>校验类别登记后，把 climate.json 的 calendar / temperature / tendency / precipitation 四段解析成 Core 的 typed 数据。forecast 与 signs 属于后续阶段，此处不解析。</summary>
        public ClimateParams ToClimateParams()
        {
            Validate();
            ClimateParams p = new ClimateParams();

            p.DaysPerYear = GetInt("climate.calendar.days_per_year");
            p.SpinupYears = GetInt("climate.calendar.spinup_years");

            p.MonthlyMean01C = GetIntArray("climate.temperature.monthly_mean_01c");
            p.TempNoisePeriodDays = GetInt("climate.temperature.noise_period_days");
            p.TempNoiseAmp01C = GetIntArray("climate.temperature.noise_amp_01c");

            p.WarmRange01C = GetInt("climate.tendency.warm_range_01c");
            p.WetRangePermille = GetInt("climate.tendency.wet_range_permille");
            p.ShapeRolls = GetInt("climate.tendency.shape_rolls");
            p.ExtremeFractionPermille = GetInt("climate.tendency.extreme_fraction_permille");
            p.MaxConsecutiveExtreme = GetInt("climate.tendency.max_consecutive_extreme");

            p.PrecipNoisePeriodDays = GetInt("climate.precipitation.noise_period_days");
            p.DailyJitterWeight = GetInt("climate.precipitation.daily_jitter_weight");
            p.WetThresholdPermille = GetIntArray("climate.precipitation.wet_threshold_permille");
            p.AmountDivisor = GetInt("climate.precipitation.amount_divisor");
            p.WetShiftDivisor = GetInt("climate.precipitation.wet_shift_divisor");

            p.Validate();
            return p;
        }

        /// <summary>校验类别登记后，把 water.json 解析成 Core 的 typed 数据。</summary>
        public WaterParams ToWaterParams()
        {
            Validate();
            WaterParams p = new WaterParams();

            p.SnowBelow01C = GetInt("water.snow.snow_below_01c");
            p.DegreeDay01mmPerC = GetInt("water.snow.degree_day_01mm_per_c");
            p.RainOnSnowPermille = GetInt("water.snow.rain_on_snow_permille");

            p.SoilCapacity01mm = GetInt("water.runoff.soil_capacity_01mm");
            p.RunoffMinPermille = GetInt("water.runoff.runoff_min_permille");
            p.RunoffMaxPermille = GetInt("water.runoff.runoff_max_permille");
            p.SoilLeakPermille = GetInt("water.runoff.soil_leak_permille");
            p.EtCoefficient = GetInt("water.runoff.et_coefficient");

            p.QuickKPermille = GetInt("water.reservoirs.quick_k_permille");
            p.BaseKPermille = GetInt("water.reservoirs.base_k_permille");

            p.RatingQ01mmPerDay = GetIntArray("water.rating.q_01mm_per_day");
            p.RatingStageMm = GetIntArray("water.rating.stage_mm");

            p.BankfullMm = GetInt("water.flood.bankfull_mm");
            p.OrdinaryMaxStageMm = GetInt("water.flood.ordinary_max_stage_mm");
            p.SeriousMaxStageMm = GetInt("water.flood.serious_max_stage_mm");
            p.SpringDays = GetInt("water.flood.spring_days");

            p.DrainMmPerDay = GetIntArray("water.ground.drain_mm_per_day");

            p.Validate();
            return p;
        }

        /// <summary>校验类别登记后，把 land.json 解析成 Core 的 typed 数据。</summary>
        public LandParams ToLandParams()
        {
            Validate();
            LandParams p = new LandParams();

            p.BaseBySoil = GetIntArray("land.fertility.base_by_soil");
            p.BonusByClass = GetIntArray("land.fertility.bonus_by_class");
            p.NoiseRange = GetInt("land.fertility.noise_range");

            p.DrainageBySoilPermille = GetIntArray("land.drainage.by_soil_permille");

            p.SiltMaxDepthMm = GetInt("land.flood_effect.silt_max_depth_mm");
            p.SiltGain = GetInt("land.flood_effect.silt_gain");
            p.ScourDepthMm = GetInt("land.flood_effect.scour_depth_mm");
            p.ScourNearChannelCells = GetInt("land.flood_effect.scour_near_channel_cells");
            p.ScourLoss = GetInt("land.flood_effect.scour_loss");
            p.VegDamageDays = GetInt("land.flood_effect.veg_damage_days");
            p.VegDamage = GetInt("land.flood_effect.veg_damage");

            p.TargetByClass = GetIntArray("land.vegetation.target_by_class");
            p.SeasonFactorPermille = GetIntArray("land.vegetation.season_factor_permille");
            p.ApproachPermille = GetInt("land.vegetation.approach_permille");

            p.RainGainDivisor = GetInt("land.moisture.rain_gain_divisor");
            p.EtLossDivisor = GetInt("land.moisture.et_loss_divisor");
            p.LeakPermilleOfDrainage = GetInt("land.moisture.leak_permille_of_drainage");
            p.FloodSaturation = GetInt("land.moisture.flood_saturation");

            p.MaxTagsPerCell = GetInt("land.tags.max_per_cell");

            p.Validate();
            return p;
        }
    }
}
