using System;
using System.IO;
using Colony.Core.World;
using Colony.IO;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Colony.Tests
{
    /// <summary>水参数的解析、校验与指纹。技术测试只读取冻结的 params_v0。</summary>
    public class WaterParamTests
    {
        private static WaterParams V0()
        {
            return FixtureData.Params().ToWaterParams();
        }

        private static JArray Ints(params int[] values)
        {
            JArray array = new JArray();
            for (int i = 0; i < values.Length; i++) array.Add(new JValue(values[i]));
            return array;
        }

        [Fact]
        public void ToWaterParams_ParsesEveryFieldFromTheFrozenFile()
        {
            ParamFiles files = FixtureData.Params();
            WaterParams p = files.ToWaterParams();
            Assert.Equal(files.GetInt("water.snow.snow_below_01c"), p.SnowBelow01C);
            Assert.Equal(files.GetInt("water.snow.degree_day_01mm_per_c"), p.DegreeDay01mmPerC);
            Assert.Equal(files.GetInt("water.snow.rain_on_snow_permille"), p.RainOnSnowPermille);
            Assert.Equal(files.GetInt("water.runoff.soil_capacity_01mm"), p.SoilCapacity01mm);
            Assert.Equal(files.GetInt("water.runoff.runoff_min_permille"), p.RunoffMinPermille);
            Assert.Equal(files.GetInt("water.runoff.runoff_max_permille"), p.RunoffMaxPermille);
            Assert.Equal(files.GetInt("water.runoff.soil_leak_permille"), p.SoilLeakPermille);
            Assert.Equal(files.GetInt("water.runoff.et_coefficient"), p.EtCoefficient);
            Assert.Equal(files.GetInt("water.reservoirs.quick_k_permille"), p.QuickKPermille);
            Assert.Equal(files.GetInt("water.reservoirs.base_k_permille"), p.BaseKPermille);
            Assert.Equal(files.GetIntArray("water.rating.q_01mm_per_day"), p.RatingQ01mmPerDay);
            Assert.Equal(files.GetIntArray("water.rating.stage_mm"), p.RatingStageMm);
            Assert.Equal(files.GetInt("water.flood.bankfull_mm"), p.BankfullMm);
            Assert.Equal(files.GetInt("water.flood.ordinary_max_stage_mm"), p.OrdinaryMaxStageMm);
            Assert.Equal(files.GetInt("water.flood.serious_max_stage_mm"), p.SeriousMaxStageMm);
            Assert.Equal(files.GetInt("water.flood.spring_days"), p.SpringDays);
            Assert.Equal(files.GetIntArray("water.ground.drain_mm_per_day"), p.DrainMmPerDay);

            // 抽查：评级表、满槽、排水
            Assert.Equal(7, p.RatingQ01mmPerDay.Length);
            Assert.Equal(1500, p.BankfullMm);
            Assert.Equal(3, p.DrainMmPerDay.Length);
        }

        [Fact]
        public void ToWaterParams_IsRejectedWhenAnyParameterIsUnclassifiedOrMissing()
        {
            string dir = Path.Combine(Path.GetTempPath(), "colony_water_params_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string[] names = new string[] { "world.json", "climate.json", "water.json", "land.json" };
                for (int i = 0; i < names.Length; i++) File.Copy(Path.Combine(FixtureData.ParamsDir, names[i]), Path.Combine(dir, names[i]));
                string path = Path.Combine(dir, "water.json");
                JObject root = JObject.Parse(File.ReadAllText(path));
                ((JObject)root["flood"])["a_new_threshold"] = 7;
                File.WriteAllText(path, root.ToString());
                ParamFiles files = ParamFiles.Read(dir);
                InvalidDataException ex = Assert.Throws<InvalidDataException>(() => files.ToWaterParams());
                Assert.Contains("water.flood.a_new_threshold", ex.Message);
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        [Theory]
        [InlineData("water.snow.degree_day_01mm_per_c", -1)]
        [InlineData("water.snow.rain_on_snow_permille", -1)]
        [InlineData("water.runoff.soil_capacity_01mm", 0)]
        [InlineData("water.runoff.runoff_min_permille", -1)]
        [InlineData("water.runoff.runoff_min_permille", 900)]
        [InlineData("water.runoff.runoff_max_permille", 1001)]
        [InlineData("water.runoff.runoff_max_permille", 50)]
        [InlineData("water.runoff.soil_leak_permille", 1001)]
        [InlineData("water.runoff.soil_leak_permille", -1)]
        [InlineData("water.runoff.et_coefficient", -1)]
        [InlineData("water.reservoirs.quick_k_permille", 1001)]
        [InlineData("water.reservoirs.quick_k_permille", -1)]
        [InlineData("water.reservoirs.base_k_permille", 1001)]
        [InlineData("water.reservoirs.base_k_permille", -1)]
        [InlineData("water.flood.bankfull_mm", -1)]
        [InlineData("water.flood.spring_days", 361)]
        [InlineData("water.flood.spring_days", -1)]
        public void UnsupportedScalarValues_AreRejected(string path, int value)
        {
            ParamFiles files = FixtureData.Params();
            files.SetOverride(path, new JValue(value));
            Assert.Throws<ArgumentException>(() => files.ToWaterParams());
        }

        [Fact]
        public void UnsupportedTablesAndArrays_AreRejected()
        {
            // 评级表：长度不同、少于 2 个点、流量不严格递增、水位递减、起点为负
            ParamFiles f1 = FixtureData.Params();
            f1.SetOverride("water.rating.stage_mm", Ints(300, 700, 1100));
            Assert.Throws<ArgumentException>(() => f1.ToWaterParams());

            ParamFiles f2 = FixtureData.Params();
            f2.SetOverride("water.rating.q_01mm_per_day", Ints(0));
            f2.SetOverride("water.rating.stage_mm", Ints(300));
            Assert.Throws<ArgumentException>(() => f2.ToWaterParams());

            ParamFiles f3 = FixtureData.Params();
            f3.SetOverride("water.rating.q_01mm_per_day", Ints(0, 20, 20, 120, 200, 320, 500));
            Assert.Throws<ArgumentException>(() => f3.ToWaterParams());

            ParamFiles f4 = FixtureData.Params();
            f4.SetOverride("water.rating.stage_mm", Ints(300, 700, 1100, 1000, 2300, 3200, 4400));
            Assert.Throws<ArgumentException>(() => f4.ToWaterParams());

            ParamFiles f5 = FixtureData.Params();
            f5.SetOverride("water.rating.q_01mm_per_day", Ints(-1, 20, 60, 120, 200, 320, 500));
            Assert.Throws<ArgumentException>(() => f5.ToWaterParams());

            // 排水：必须 3 个、非负
            ParamFiles f6 = FixtureData.Params();
            f6.SetOverride("water.ground.drain_mm_per_day", Ints(120, 40));
            Assert.Throws<ArgumentException>(() => f6.ToWaterParams());

            ParamFiles f7 = FixtureData.Params();
            f7.SetOverride("water.ground.drain_mm_per_day", Ints(120, -1, 300));
            Assert.Throws<ArgumentException>(() => f7.ToWaterParams());

            // 类型错误：不是整数、不是数组
            ParamFiles f8 = FixtureData.Params();
            f8.SetOverride("water.runoff.et_coefficient", new JValue(1.5));
            Assert.Throws<InvalidDataException>(() => f8.ToWaterParams());

            ParamFiles f9 = FixtureData.Params();
            f9.SetOverride("water.rating.stage_mm", new JValue(5));
            Assert.Throws<InvalidDataException>(() => f9.ToWaterParams());
        }

        [Fact]
        public void Fingerprint_IsStable_AndChangesWithEveryParameter()
        {
            ulong baseline = V0().Fingerprint();
            Assert.Equal(baseline, V0().Fingerprint());

            Action<WaterParams>[] mutators = new Action<WaterParams>[]
            {
                p => p.SnowBelow01C++,
                p => p.DegreeDay01mmPerC++,
                p => p.RainOnSnowPermille++,
                p => p.SoilCapacity01mm++,
                p => p.RunoffMinPermille++,
                p => p.RunoffMaxPermille++,
                p => p.SoilLeakPermille++,
                p => p.EtCoefficient++,
                p => p.QuickKPermille++,
                p => p.BaseKPermille++,
                p => p.RatingQ01mmPerDay[0]++,
                p => p.RatingQ01mmPerDay[6]++,
                p => p.RatingStageMm[0]++,
                p => p.RatingStageMm[6]++,
                p => p.BankfullMm++,
                p => p.OrdinaryMaxStageMm++,
                p => p.SeriousMaxStageMm++,
                p => p.SpringDays++,
                p => p.DrainMmPerDay[0]++,
                p => p.DrainMmPerDay[2]++
            };
            System.Collections.Generic.HashSet<ulong> seen = new System.Collections.Generic.HashSet<ulong>();
            seen.Add(baseline);
            for (int i = 0; i < mutators.Length; i++)
            {
                WaterParams p = V0();
                mutators[i](p);
                ulong changed = p.Fingerprint();
                Assert.True(changed != baseline, "第 " + i + " 个变异没有改变指纹");
                Assert.True(seen.Add(changed), "第 " + i + " 个变异的指纹与其他变异重复");
            }
        }

        [Fact]
        public void WaterParams_DoNotDependOnWorldClimateOrLandParameters()
        {
            ParamFiles files = FixtureData.Params();
            files.SetOverride("climate.tendency.wet_range_permille", new JValue(250));
            files.SetOverride("land.flood_effect.silt_gain", new JValue(99));
            files.SetOverride("world.grid.width", new JValue(40));
            Assert.Equal(V0().Fingerprint(), files.ToWaterParams().Fingerprint());
        }
    }
}
