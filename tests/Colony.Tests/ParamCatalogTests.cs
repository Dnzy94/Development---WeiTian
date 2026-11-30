using System;
using System.Collections.Generic;
using System.IO;
using Colony.Core.World;
using Colony.IO;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Colony.Tests
{
    /// <summary>参数类别强制（tech / calib / design）与参数解析。技术测试只读取冻结的 params_v0。</summary>
    public class ParamCatalogTests
    {
        private static string CopyParamsToTemp()
        {
            string dir = Path.Combine(Path.GetTempPath(), "colony_params_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            string[] names = new string[] { "world.json", "climate.json", "water.json", "land.json" };
            for (int i = 0; i < names.Length; i++)
            {
                File.Copy(Path.Combine(FixtureData.ParamsDir, names[i]), Path.Combine(dir, names[i]));
            }
            return dir;
        }

        [Fact]
        public void Catalog_MatchesThePythonReferenceFixtureExactly()
        {
            JObject kinds = FixtureData.Expected("param_kinds.json");
            Assert.Equal(kinds.Count, ParamCatalog.Count);

            int tech = 0;
            int calib = 0;
            int design = 0;
            foreach (JProperty entry in kinds.Properties())
            {
                ParamKind actual;
                Assert.True(ParamCatalog.TryGetKind(entry.Name, out actual), "C# 登记表缺少参数 " + entry.Name);
                string expectedKind = (string)entry.Value;
                string actualKind = actual == ParamKind.Tech ? "tech" : actual == ParamKind.Calib ? "calib" : "design";
                Assert.True(expectedKind == actualKind, entry.Name + ": 期望类别 " + expectedKind + "，C# 登记为 " + actualKind);
                if (actual == ParamKind.Tech) tech++;
                else if (actual == ParamKind.Calib) calib++;
                else design++;
            }
            Assert.Equal(21, tech);
            Assert.Equal(16, calib);
            Assert.Equal(50, design);
            Assert.Equal(87, tech + calib + design);
        }

        [Fact]
        public void EveryParameter_HasExactlyOneDefinedKind()
        {
            string[] paths = ParamCatalog.SortedPaths();
            Assert.Equal(ParamCatalog.Count, paths.Length);
            for (int i = 1; i < paths.Length; i++)
            {
                Assert.True(string.CompareOrdinal(paths[i - 1], paths[i]) < 0, "参数路径重复或未排序：" + paths[i]);
            }
            for (int i = 0; i < paths.Length; i++)
            {
                ParamKind kind;
                Assert.True(ParamCatalog.TryGetKind(paths[i], out kind));
                Assert.True(Enum.IsDefined(typeof(ParamKind), kind), paths[i] + " 的类别不是 Tech / Calib / Design");
            }
        }

        [Fact]
        public void FrozenParams_AreFullyClassified()
        {
            ParamFiles files = FixtureData.Params();
            files.Validate();
            List<string> leaves = files.LeafPaths();
            leaves.Sort(StringComparer.Ordinal);
            Assert.Equal(ParamCatalog.SortedPaths(), leaves.ToArray());
        }

        [Fact]
        public void UnclassifiedParameter_IsRejectedAndNamed()
        {
            string dir = CopyParamsToTemp();
            try
            {
                string path = Path.Combine(dir, "world.json");
                JObject root = JObject.Parse(File.ReadAllText(path));
                ((JObject)root["grid"])["brand_new_knob"] = 7;
                File.WriteAllText(path, root.ToString());

                ParamFiles files = ParamFiles.Read(dir);
                InvalidDataException ex = Assert.Throws<InvalidDataException>(() => files.Validate());
                Assert.Contains("world.grid.brand_new_knob", ex.Message);
                Assert.Throws<InvalidDataException>(() => files.ToWorldParams());
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        [Fact]
        public void RegisteredButMissingParameter_IsRejectedAndNamed()
        {
            string dir = CopyParamsToTemp();
            try
            {
                string path = Path.Combine(dir, "water.json");
                JObject root = JObject.Parse(File.ReadAllText(path));
                ((JObject)root["flood"]).Remove("bankfull_mm");
                File.WriteAllText(path, root.ToString());

                ParamFiles files = ParamFiles.Read(dir);
                InvalidDataException ex = Assert.Throws<InvalidDataException>(() => files.Validate());
                Assert.Contains("water.flood.bankfull_mm", ex.Message);
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        [Fact]
        public void Overrides_RequireAnExistingPath()
        {
            ParamFiles files = FixtureData.Params();
            Assert.Throws<ArgumentException>(() => files.SetOverride("world.grid.no_such_param", new JValue(1)));
            Assert.Throws<ArgumentException>(() => files.SetOverride("world.nope.width", new JValue(1)));
            Assert.Throws<ArgumentException>(() => files.SetOverride("nofile.grid.width", new JValue(1)));
            Assert.Throws<ArgumentException>(() => files.SetOverride("world.grid", new JValue(1)));
            files.SetOverride("world.grid.width", new JValue(40));
            Assert.Equal(40, files.GetInt("world.grid.width"));
            Assert.Equal(40, files.ToWorldParams().Grid.Width);
        }

        [Fact]
        public void ToWorldParams_ParsesEveryFieldFromTheFrozenFile()
        {
            ParamFiles files = FixtureData.Params();
            WorldParams p = files.ToWorldParams();
            Assert.Equal(32, p.Grid.Width);
            Assert.Equal(32, p.Grid.Height);
            Assert.Equal(50, p.Grid.CellSizeM);
            Assert.Equal(files.GetInt("world.terrain.river_width_cells"), p.Terrain.RiverWidthCells);
            Assert.Equal(files.GetInt("world.terrain.river_x_min"), p.Terrain.RiverXMin);
            Assert.Equal(files.GetInt("world.terrain.river_x_max"), p.Terrain.RiverXMax);
            Assert.Equal(files.GetInt("world.terrain.meander_momentum_permille"), p.Terrain.MeanderMomentumPermille);
            Assert.Equal(files.GetInt("world.terrain.bed_top_mm"), p.Terrain.BedTopMm);
            Assert.Equal(files.GetInt("world.terrain.bed_drop_mm_per_row"), p.Terrain.BedDropMmPerRow);
            Assert.Equal(files.GetInt("world.terrain.bank_height_mm"), p.Terrain.BankHeightMm);
            Assert.Equal(files.GetInt("world.terrain.floodplain_width_base"), p.Terrain.FloodplainWidthBase);
            Assert.Equal(files.GetInt("world.terrain.floodplain_width_var"), p.Terrain.FloodplainWidthVar);
            Assert.Equal(files.GetInt("world.terrain.terrace_width_base"), p.Terrain.TerraceWidthBase);
            Assert.Equal(files.GetInt("world.terrain.terrace_width_var"), p.Terrain.TerraceWidthVar);
            Assert.Equal(files.GetInt("world.terrain.forest_band_cells"), p.Terrain.ForestBandCells);
            Assert.Equal(files.GetInt("world.terrain.floodplain_slope_mm"), p.Terrain.FloodplainSlopeMm);
            Assert.Equal(files.GetInt("world.terrain.terrace_scarp_mm"), p.Terrain.TerraceScarpMm);
            Assert.Equal(files.GetInt("world.terrain.terrace_slope_mm"), p.Terrain.TerraceSlopeMm);
            Assert.Equal(files.GetInt("world.terrain.hill_scarp_mm"), p.Terrain.HillScarpMm);
            Assert.Equal(files.GetInt("world.terrain.hill_slope_mm"), p.Terrain.HillSlopeMm);
            Assert.Equal(files.GetInt("world.terrain.width_noise_period_rows"), p.Terrain.WidthNoisePeriodRows);
            Assert.Equal(files.GetInt("world.terrain.elev_noise_period_cells"), p.Terrain.ElevNoisePeriodCells);
            Assert.Equal(files.GetInt("world.terrain.floodplain_noise_mm"), p.Terrain.FloodplainNoiseMm);
            Assert.Equal(files.GetInt("world.terrain.terrace_noise_mm"), p.Terrain.TerraceNoiseMm);
            Assert.Equal(files.GetInt("world.terrain.hill_noise_mm"), p.Terrain.HillNoiseMm);
            Assert.Equal(files.GetInt("world.soil.noise_period_cells"), p.Soil.NoisePeriodCells);

            JObject weights = (JObject)files.Get("world.soil.weights_permille");
            string[] names = new string[] { "river", "floodplain", "terrace", "forest", "hills" };
            for (int i = 0; i < names.Length; i++)
            {
                JArray row = (JArray)weights[names[i]];
                for (int j = 0; j < 3; j++) Assert.Equal((int)row[j], p.Soil.WeightsPermille[i][j]);
            }
        }

        [Fact]
        public void Parsing_RejectsNonIntegerAndOutOfRangeValues()
        {
            ParamFiles files = FixtureData.Params();
            files.SetOverride("world.grid.width", new JValue(3.5));
            Assert.Throws<InvalidDataException>(() => files.ToWorldParams());

            files = FixtureData.Params();
            files.SetOverride("world.grid.width", new JValue("32"));
            Assert.Throws<InvalidDataException>(() => files.ToWorldParams());

            files = FixtureData.Params();
            files.SetOverride("world.terrain.bed_top_mm", new JValue(5000000000L));
            Assert.Throws<InvalidDataException>(() => files.ToWorldParams());

            files = FixtureData.Params();
            files.SetOverride("world.soil.weights_permille", new JObject());
            Assert.Throws<InvalidDataException>(() => files.ToWorldParams());
        }

        [Fact]
        public void Technical_Parameters_AreKeptApartFromDesignParameters()
        {
            // 地形几何由设计参数决定，数值噪声周期由技术参数决定：登记类别必须如此区分
            ParamKind kind;
            Assert.True(ParamCatalog.TryGetKind("world.terrain.river_width_cells", out kind));
            Assert.Equal(ParamKind.Design, kind);
            Assert.True(ParamCatalog.TryGetKind("world.terrain.elev_noise_period_cells", out kind));
            Assert.Equal(ParamKind.Tech, kind);
            Assert.True(ParamCatalog.TryGetKind("water.flood.bankfull_mm", out kind));
            Assert.Equal(ParamKind.Design, kind);
            Assert.True(ParamCatalog.TryGetKind("water.snow.degree_day_01mm_per_c", out kind));
            Assert.Equal(ParamKind.Calib, kind);
        }
    }
}
