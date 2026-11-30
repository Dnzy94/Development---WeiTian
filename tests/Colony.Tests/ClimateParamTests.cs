using System;
using System.IO;
using Colony.Core.World;
using Colony.IO;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Colony.Tests
{
    /// <summary>气候参数的解析、校验与指纹。技术测试只读取冻结的 params_v0。</summary>
    public class ClimateParamTests
    {
        private static ClimateParams V0()
        {
            return FixtureData.Params().ToClimateParams();
        }

        private static void AssertArray(ParamFiles files, string path, int[] actual)
        {
            int[] expected = files.GetIntArray(path);
            Assert.Equal(expected, actual);
        }

        [Fact]
        public void ToClimateParams_ParsesEveryFieldFromTheFrozenFile()
        {
            ParamFiles files = FixtureData.Params();
            ClimateParams p = files.ToClimateParams();
            Assert.Equal(files.GetInt("climate.calendar.days_per_year"), p.DaysPerYear);
            Assert.Equal(files.GetInt("climate.calendar.spinup_years"), p.SpinupYears);
            AssertArray(files, "climate.temperature.monthly_mean_01c", p.MonthlyMean01C);
            Assert.Equal(files.GetInt("climate.temperature.noise_period_days"), p.TempNoisePeriodDays);
            AssertArray(files, "climate.temperature.noise_amp_01c", p.TempNoiseAmp01C);
            Assert.Equal(files.GetInt("climate.tendency.warm_range_01c"), p.WarmRange01C);
            Assert.Equal(files.GetInt("climate.tendency.wet_range_permille"), p.WetRangePermille);
            Assert.Equal(files.GetInt("climate.tendency.shape_rolls"), p.ShapeRolls);
            Assert.Equal(files.GetInt("climate.tendency.extreme_fraction_permille"), p.ExtremeFractionPermille);
            Assert.Equal(files.GetInt("climate.tendency.max_consecutive_extreme"), p.MaxConsecutiveExtreme);
            Assert.Equal(files.GetInt("climate.precipitation.noise_period_days"), p.PrecipNoisePeriodDays);
            Assert.Equal(files.GetInt("climate.precipitation.daily_jitter_weight"), p.DailyJitterWeight);
            AssertArray(files, "climate.precipitation.wet_threshold_permille", p.WetThresholdPermille);
            Assert.Equal(files.GetInt("climate.precipitation.amount_divisor"), p.AmountDivisor);
            Assert.Equal(files.GetInt("climate.precipitation.wet_shift_divisor"), p.WetShiftDivisor);

            // 抽查：负数（冬季月均温）被正确解析
            Assert.Equal(-20, p.MonthlyMean01C[10]);
            Assert.Equal(-30, p.MonthlyMean01C[11]);
            Assert.Equal(12, p.MonthlyMean01C.Length);
        }

        [Fact]
        public void ToClimateParams_IsRejectedWhenAnyParameterIsUnclassifiedOrMissing()
        {
            string dir = Path.Combine(Path.GetTempPath(), "colony_climate_params_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string[] names = new string[] { "world.json", "climate.json", "water.json", "land.json" };
                for (int i = 0; i < names.Length; i++) File.Copy(Path.Combine(FixtureData.ParamsDir, names[i]), Path.Combine(dir, names[i]));
                string path = Path.Combine(dir, "climate.json");
                JObject root = JObject.Parse(File.ReadAllText(path));
                ((JObject)root["tendency"]).Remove("shape_rolls");
                File.WriteAllText(path, root.ToString());
                ParamFiles files = ParamFiles.Read(dir);
                InvalidDataException ex = Assert.Throws<InvalidDataException>(() => files.ToClimateParams());
                Assert.Contains("climate.tendency.shape_rolls", ex.Message);
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        [Theory]
        [InlineData("climate.calendar.days_per_year", 359)]
        [InlineData("climate.calendar.days_per_year", 361)]
        [InlineData("climate.calendar.spinup_years", 0)]
        [InlineData("climate.calendar.spinup_years", 2)]
        [InlineData("climate.temperature.noise_period_days", 0)]
        [InlineData("climate.precipitation.noise_period_days", 0)]
        [InlineData("climate.tendency.warm_range_01c", -1)]
        [InlineData("climate.tendency.wet_range_permille", -1)]
        [InlineData("climate.tendency.wet_range_permille", 1001)]
        [InlineData("climate.tendency.shape_rolls", 0)]
        [InlineData("climate.tendency.extreme_fraction_permille", -1)]
        [InlineData("climate.tendency.max_consecutive_extreme", -1)]
        [InlineData("climate.precipitation.daily_jitter_weight", -1)]
        [InlineData("climate.precipitation.amount_divisor", 0)]
        [InlineData("climate.precipitation.wet_shift_divisor", 0)]
        public void UnsupportedValues_AreRejected(string path, int value)
        {
            ParamFiles files = FixtureData.Params();
            files.SetOverride(path, new JValue(value));
            Assert.Throws<ArgumentException>(() => files.ToClimateParams());
        }

        [Fact]
        public void WrongArrayLengthsAndOutOfRangeMonthlyMeans_AreRejected()
        {
            string[] arrays = new string[]
            {
                "climate.temperature.monthly_mean_01c",
                "climate.temperature.noise_amp_01c",
                "climate.precipitation.wet_threshold_permille"
            };
            for (int i = 0; i < arrays.Length; i++)
            {
                ParamFiles files = FixtureData.Params();
                JArray shortArray = new JArray();
                for (int j = 0; j < 11; j++) shortArray.Add(new JValue(1));
                files.SetOverride(arrays[i], shortArray);
                Assert.Throws<ArgumentException>(() => files.ToClimateParams());
            }

            ParamFiles tooCold = FixtureData.Params();
            JArray cold = new JArray();
            for (int j = 0; j < 12; j++) cold.Add(new JValue(-1000));
            tooCold.SetOverride("climate.temperature.monthly_mean_01c", cold);
            Assert.Throws<ArgumentException>(() => tooCold.ToClimateParams());

            ParamFiles notInteger = FixtureData.Params();
            notInteger.SetOverride("climate.tendency.shape_rolls", new JValue(2.5));
            Assert.Throws<InvalidDataException>(() => notInteger.ToClimateParams());

            ParamFiles notArray = FixtureData.Params();
            notArray.SetOverride("climate.temperature.monthly_mean_01c", new JValue(5));
            Assert.Throws<InvalidDataException>(() => notArray.ToClimateParams());
        }

        [Fact]
        public void Fingerprint_IsStable_AndChangesWithEveryParameter()
        {
            ulong baseline = V0().Fingerprint();
            Assert.Equal(baseline, V0().Fingerprint());

            Action<ClimateParams>[] mutators = new Action<ClimateParams>[]
            {
                p => p.DaysPerYear++,
                p => p.SpinupYears++,
                p => p.MonthlyMean01C[0]++,
                p => p.MonthlyMean01C[11]++,
                p => p.TempNoisePeriodDays++,
                p => p.TempNoiseAmp01C[0]++,
                p => p.TempNoiseAmp01C[11]++,
                p => p.WarmRange01C++,
                p => p.WetRangePermille++,
                p => p.ShapeRolls++,
                p => p.ExtremeFractionPermille++,
                p => p.MaxConsecutiveExtreme++,
                p => p.PrecipNoisePeriodDays++,
                p => p.DailyJitterWeight++,
                p => p.WetThresholdPermille[0]++,
                p => p.WetThresholdPermille[11]++,
                p => p.AmountDivisor++,
                p => p.WetShiftDivisor++
            };
            System.Collections.Generic.HashSet<ulong> seen = new System.Collections.Generic.HashSet<ulong>();
            seen.Add(baseline);
            for (int i = 0; i < mutators.Length; i++)
            {
                ClimateParams p = V0();
                mutators[i](p);
                ulong changed = p.Fingerprint();
                Assert.True(changed != baseline, "第 " + i + " 个变异没有改变指纹");
                Assert.True(seen.Add(changed), "第 " + i + " 个变异的指纹与其他变异重复");
            }
        }

        [Fact]
        public void ClimateParams_DoNotDependOnWorldWaterOrLandParameters()
        {
            ParamFiles files = FixtureData.Params();
            files.SetOverride("water.snow.degree_day_01mm_per_c", new JValue(99));
            files.SetOverride("land.flood_effect.silt_gain", new JValue(99));
            files.SetOverride("world.grid.width", new JValue(40));
            Assert.Equal(V0().Fingerprint(), files.ToClimateParams().Fingerprint());
        }
    }
}
