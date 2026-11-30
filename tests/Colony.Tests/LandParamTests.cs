using System;
using System.IO;
using Colony.Core.World;
using Colony.IO;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Colony.Tests
{
    /// <summary>土地参数的解析、校验与指纹。技术测试只读取冻结的 params_v0；参数类别沿用已有的 ParamCatalog。</summary>
    public class LandParamTests
    {
        private static LandParams V0()
        {
            return FixtureData.Params().ToLandParams();
        }

        private static JArray Ints(params int[] values)
        {
            JArray array = new JArray();
            for (int i = 0; i < values.Length; i++) array.Add(new JValue(values[i]));
            return array;
        }

        [Fact]
        public void ToLandParams_ParsesEveryFieldFromTheFrozenFile()
        {
            ParamFiles files = FixtureData.Params();
            LandParams p = files.ToLandParams();
            Assert.Equal(files.GetIntArray("land.fertility.base_by_soil"), p.BaseBySoil);
            Assert.Equal(files.GetIntArray("land.fertility.bonus_by_class"), p.BonusByClass);
            Assert.Equal(files.GetInt("land.fertility.noise_range"), p.NoiseRange);
            Assert.Equal(files.GetIntArray("land.drainage.by_soil_permille"), p.DrainageBySoilPermille);
            Assert.Equal(files.GetInt("land.flood_effect.silt_max_depth_mm"), p.SiltMaxDepthMm);
            Assert.Equal(files.GetInt("land.flood_effect.silt_gain"), p.SiltGain);
            Assert.Equal(files.GetInt("land.flood_effect.scour_depth_mm"), p.ScourDepthMm);
            Assert.Equal(files.GetInt("land.flood_effect.scour_near_channel_cells"), p.ScourNearChannelCells);
            Assert.Equal(files.GetInt("land.flood_effect.scour_loss"), p.ScourLoss);
            Assert.Equal(files.GetInt("land.flood_effect.veg_damage_days"), p.VegDamageDays);
            Assert.Equal(files.GetInt("land.flood_effect.veg_damage"), p.VegDamage);
            Assert.Equal(files.GetIntArray("land.vegetation.target_by_class"), p.TargetByClass);
            Assert.Equal(files.GetIntArray("land.vegetation.season_factor_permille"), p.SeasonFactorPermille);
            Assert.Equal(files.GetInt("land.vegetation.approach_permille"), p.ApproachPermille);
            Assert.Equal(files.GetInt("land.moisture.rain_gain_divisor"), p.RainGainDivisor);
            Assert.Equal(files.GetInt("land.moisture.et_loss_divisor"), p.EtLossDivisor);
            Assert.Equal(files.GetInt("land.moisture.leak_permille_of_drainage"), p.LeakPermilleOfDrainage);
            Assert.Equal(files.GetInt("land.moisture.flood_saturation"), p.FloodSaturation);
            Assert.Equal(files.GetInt("land.tags.max_per_cell"), p.MaxTagsPerCell);

            // 抽查：已知的冻结值（ADR-0011 记录的规则门槛）
            Assert.Equal(2000, p.SiltMaxDepthMm);
            Assert.Equal(2200, p.ScourDepthMm);
            Assert.Equal(4, p.MaxTagsPerCell);
            Assert.Equal(12, p.SeasonFactorPermille.Length);
            Assert.Equal(5, p.TargetByClass.Length);
        }

        [Fact]
        public void ToLandParams_IsRejectedWhenAnyParameterIsUnclassifiedOrMissing()
        {
            string dir = Path.Combine(Path.GetTempPath(), "colony_land_params_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string[] names = new string[] { "world.json", "climate.json", "water.json", "land.json" };
                for (int i = 0; i < names.Length; i++) File.Copy(Path.Combine(FixtureData.ParamsDir, names[i]), Path.Combine(dir, names[i]));
                string path = Path.Combine(dir, "land.json");
                JObject root = JObject.Parse(File.ReadAllText(path));
                ((JObject)root["tags"]).Remove("max_per_cell");
                ((JObject)root["moisture"])["a_new_knob"] = 3;
                File.WriteAllText(path, root.ToString());
                ParamFiles files = ParamFiles.Read(dir);
                InvalidDataException ex = Assert.Throws<InvalidDataException>(() => files.ToLandParams());
                Assert.Contains("land.tags.max_per_cell", ex.Message);
                Assert.Contains("land.moisture.a_new_knob", ex.Message);
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        [Theory]
        [InlineData("land.fertility.noise_range", -1)]
        [InlineData("land.flood_effect.silt_max_depth_mm", -1)]
        [InlineData("land.flood_effect.silt_gain", -1)]
        [InlineData("land.flood_effect.scour_depth_mm", -1)]
        [InlineData("land.flood_effect.scour_near_channel_cells", -1)]
        [InlineData("land.flood_effect.scour_loss", -1)]
        [InlineData("land.flood_effect.veg_damage_days", -1)]
        [InlineData("land.flood_effect.veg_damage", -1)]
        [InlineData("land.vegetation.approach_permille", -1)]
        [InlineData("land.vegetation.approach_permille", 1001)]
        [InlineData("land.moisture.rain_gain_divisor", 0)]
        [InlineData("land.moisture.et_loss_divisor", 0)]
        [InlineData("land.moisture.leak_permille_of_drainage", -1)]
        [InlineData("land.moisture.flood_saturation", -1)]
        [InlineData("land.moisture.flood_saturation", 1001)]
        [InlineData("land.tags.max_per_cell", 0)]
        public void UnsupportedScalarValues_AreRejected(string path, int value)
        {
            ParamFiles files = FixtureData.Params();
            files.SetOverride(path, new JValue(value));
            Assert.Throws<ArgumentException>(() => files.ToLandParams());
        }

        [Fact]
        public void UnsupportedArrays_AreRejected()
        {
            string[] arrays = new string[]
            {
                "land.fertility.base_by_soil",
                "land.fertility.bonus_by_class",
                "land.drainage.by_soil_permille",
                "land.vegetation.target_by_class",
                "land.vegetation.season_factor_permille"
            };
            for (int i = 0; i < arrays.Length; i++)
            {
                ParamFiles files = FixtureData.Params();
                files.SetOverride(arrays[i], Ints(1, 2));
                Assert.Throws<ArgumentException>(() => files.ToLandParams());
            }

            ParamFiles f1 = FixtureData.Params();
            f1.SetOverride("land.drainage.by_soil_permille", Ints(550, 200, 1001));
            Assert.Throws<ArgumentException>(() => f1.ToLandParams());

            ParamFiles f2 = FixtureData.Params();
            f2.SetOverride("land.drainage.by_soil_permille", Ints(550, -1, 850));
            Assert.Throws<ArgumentException>(() => f2.ToLandParams());

            ParamFiles f3 = FixtureData.Params();
            f3.SetOverride("land.vegetation.target_by_class", Ints(0, 700, 500, 1001, 600));
            Assert.Throws<ArgumentException>(() => f3.ToLandParams());

            ParamFiles f4 = FixtureData.Params();
            f4.SetOverride("land.vegetation.season_factor_permille", Ints(700, 850, 1000, 1000, 1000, 1000, 950, 850, 700, 450, 300, 1001));
            Assert.Throws<ArgumentException>(() => f4.ToLandParams());

            ParamFiles f5 = FixtureData.Params();
            f5.SetOverride("land.flood_effect.veg_damage", new JValue(2.5));
            Assert.Throws<InvalidDataException>(() => f5.ToLandParams());

            ParamFiles f6 = FixtureData.Params();
            f6.SetOverride("land.fertility.base_by_soil", new JValue(7));
            Assert.Throws<InvalidDataException>(() => f6.ToLandParams());
        }

        [Fact]
        public void Fingerprint_IsStable_AndChangesWithEveryParameter()
        {
            ulong baseline = V0().Fingerprint();
            Assert.Equal(baseline, V0().Fingerprint());

            Action<LandParams>[] mutators = new Action<LandParams>[]
            {
                p => p.BaseBySoil[0]++,
                p => p.BaseBySoil[2]++,
                p => p.BonusByClass[0]++,
                p => p.BonusByClass[4]++,
                p => p.NoiseRange++,
                p => p.DrainageBySoilPermille[0]++,
                p => p.DrainageBySoilPermille[2]++,
                p => p.SiltMaxDepthMm++,
                p => p.SiltGain++,
                p => p.ScourDepthMm++,
                p => p.ScourNearChannelCells++,
                p => p.ScourLoss++,
                p => p.VegDamageDays++,
                p => p.VegDamage++,
                p => p.TargetByClass[0]++,
                p => p.TargetByClass[4]++,
                p => p.SeasonFactorPermille[0]++,
                p => p.SeasonFactorPermille[11]++,
                p => p.ApproachPermille++,
                p => p.RainGainDivisor++,
                p => p.EtLossDivisor++,
                p => p.LeakPermilleOfDrainage++,
                p => p.FloodSaturation++,
                p => p.MaxTagsPerCell++
            };
            System.Collections.Generic.HashSet<ulong> seen = new System.Collections.Generic.HashSet<ulong>();
            seen.Add(baseline);
            for (int i = 0; i < mutators.Length; i++)
            {
                LandParams p = V0();
                mutators[i](p);
                ulong changed = p.Fingerprint();
                Assert.True(changed != baseline, "第 " + i + " 个变异没有改变指纹");
                Assert.True(seen.Add(changed), "第 " + i + " 个变异的指纹与其他变异重复");
            }
        }

        [Fact]
        public void LandParams_DoNotDependOnWorldClimateOrWaterParameters()
        {
            ParamFiles files = FixtureData.Params();
            files.SetOverride("climate.tendency.wet_range_permille", new JValue(250));
            files.SetOverride("water.runoff.runoff_max_permille", new JValue(801));
            files.SetOverride("world.grid.width", new JValue(40));
            Assert.Equal(V0().Fingerprint(), files.ToLandParams().Fingerprint());
        }
    }
}
