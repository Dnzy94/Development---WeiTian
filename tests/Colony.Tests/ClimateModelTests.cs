using System;
using Colony.Core.World;
using Colony.IO;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Colony.Tests
{
    /// <summary>气候模型的确定性、边界、季节次序、极端参数与统计合理性。这些是性质测试，不依赖夹具里的具体数值。</summary>
    public class ClimateModelTests
    {
        private static readonly ulong[] SampleSeeds = new ulong[] { 0UL, 1UL, 13UL, 20261031UL, ulong.MaxValue };

        private static ClimateParams V0()
        {
            return FixtureData.Params().ToClimateParams();
        }

        private static ClimateParams With(string path, JToken value)
        {
            ParamFiles files = FixtureData.Params();
            files.SetOverride(path, value);
            return files.ToClimateParams();
        }

        private static ClimateParams With(string path1, JToken value1, string path2, JToken value2)
        {
            ParamFiles files = FixtureData.Params();
            files.SetOverride(path1, value1);
            files.SetOverride(path2, value2);
            return files.ToClimateParams();
        }

        private static JArray Repeat(int value, int count)
        {
            JArray array = new JArray();
            for (int i = 0; i < count; i++) array.Add(new JValue(value));
            return array;
        }

        private static ClimateParams ColdWithTinyWarmRange()
        {
            ParamFiles files = FixtureData.Params();
            files.SetOverride("climate.temperature.monthly_mean_01c", Repeat(-250, 12));
            files.SetOverride("climate.temperature.noise_amp_01c", Repeat(0, 12));
            files.SetOverride("climate.tendency.warm_range_01c", new JValue(1));
            return files.ToClimateParams();
        }

        [Fact]
        public void SameSeedSameParams_ProduceIdenticalWeatherAndDigest()
        {
            for (int i = 0; i < SampleSeeds.Length; i++)
            {
                ClimateModel a = new ClimateModel(SampleSeeds[i], V0());
                ClimateModel b = new ClimateModel(SampleSeeds[i], V0());
                for (int g = 0; g < 4 * ClimateModel.DaysPerYear; g++)
                {
                    DayWeather x = a.Weather(g);
                    DayWeather y = b.Weather(g);
                    Assert.True(x.Temperature01C == y.Temperature01C && x.Rain01mm == y.Rain01mm && x.Warm01C == y.Warm01C && x.WetPermille == y.WetPermille,
                        "seed " + SampleSeeds[i] + " 全局日 " + g + " 两次结果不同");
                }
                Assert.Equal(a.Digest(3), b.Digest(3));
            }
        }

        [Fact]
        public void QueryOrderAndCachingDoNotChangeTheResult()
        {
            // 年度倾向依赖上一年（「不连续极端年」规则），但结果必须只取决于 (种子, 年)，与先查哪一年无关
            ClimateModel jumpFirst = new ClimateModel(13UL, V0());
            ClimateModel sequential = new ClimateModel(13UL, V0());
            int jumpWarm;
            int jumpWet;
            jumpFirst.Tendency(25, out jumpWarm, out jumpWet);
            for (int y = 0; y <= 25; y++)
            {
                int w;
                int t;
                sequential.Tendency(y, out w, out t);
            }
            int seqWarm;
            int seqWet;
            sequential.Tendency(25, out seqWarm, out seqWet);
            Assert.Equal(seqWarm, jumpWarm);
            Assert.Equal(seqWet, jumpWet);

            ClimateModel scattered = new ClimateModel(13UL, V0());
            int[] days = new int[] { 9000, 3, 359, 360, 5000, 0, 7000, 361, 10 };
            for (int i = 0; i < days.Length; i++)
            {
                DayWeather a = scattered.Weather(days[i]);
                DayWeather b = new ClimateModel(13UL, V0()).Weather(days[i]);
                Assert.True(a.Temperature01C == b.Temperature01C && a.Rain01mm == b.Rain01mm, "全局日 " + days[i] + " 与查询顺序有关");
            }
        }

        [Fact]
        public void DifferentSeeds_ProduceDifferentWeather()
        {
            System.Collections.Generic.HashSet<ulong> digests = new System.Collections.Generic.HashSet<ulong>();
            for (ulong seed = 1; seed <= 50; seed++) digests.Add(new ClimateModel(seed, V0()).Digest(3));
            Assert.Equal(50, digests.Count);

            ClimateModel a = new ClimateModel(1UL, V0());
            ClimateModel b = new ClimateModel(2UL, V0());
            int different = 0;
            for (int g = ClimateModel.DaysPerYear; g < 2 * ClimateModel.DaysPerYear; g++)
            {
                if (a.Weather(g).Temperature01C != b.Weather(g).Temperature01C) different++;
            }
            Assert.True(different >= 300, "相邻种子在一年里只有 " + different + " 天气温不同");
        }

        [Fact]
        public void Precipitation_IsNeverNegative_AcrossManySeedsAndExtremeParameters()
        {
            ClimateParams normal = V0();
            for (ulong seed = 1; seed <= 100; seed++)
            {
                ClimateModel model = new ClimateModel(seed, normal);
                for (int g = 0; g < 6 * ClimateModel.DaysPerYear; g++)
                {
                    Assert.True(model.Weather(g).Rain01mm >= 0, "seed " + seed + " 全局日 " + g + " 降水为负");
                }
            }

            // 边界：湿度倾向幅度取上限 1000、除数取 1（单日降水最大），降水仍不得为负、也不得溢出
            ClimateParams extreme = With("climate.tendency.wet_range_permille", new JValue(1000), "climate.precipitation.amount_divisor", new JValue(1));
            for (ulong seed = 1; seed <= 20; seed++)
            {
                ClimateModel model = new ClimateModel(seed, extreme);
                for (int g = 0; g < 2 * ClimateModel.DaysPerYear; g++)
                {
                    int rain = model.Weather(g).Rain01mm;
                    Assert.True(rain >= 0 && rain < 1000000000, "极端参数下 seed " + seed + " 全局日 " + g + " 降水异常: " + rain);
                }
            }
        }

        [Fact]
        public void SeasonalOrdering_WinterIsColdestSummerIsWarmest()
        {
            // 一年从春初开始：春 = 第 0 到 89 天，夏 = 90 到 179，秋 = 180 到 269，冬 = 270 到 359
            long[] sum = new long[4];
            long[] count = new long[4];
            for (ulong seed = 1; seed <= 40; seed++)
            {
                ClimateModel model = new ClimateModel(seed, V0());
                for (int g = ClimateModel.DaysPerYear; g < 6 * ClimateModel.DaysPerYear; g++)
                {
                    int season = (g % ClimateModel.DaysPerYear) / 90;
                    sum[season] += model.Weather(g).Temperature01C;
                    count[season]++;
                }
            }
            long spring = sum[0] / count[0];
            long summer = sum[1] / count[1];
            long autumn = sum[2] / count[2];
            long winter = sum[3] / count[3];
            Assert.True(winter < spring && spring < autumn && autumn < summer,
                "季节均温次序不对：春 " + spring + "，夏 " + summer + "，秋 " + autumn + "，冬 " + winter + "（0.1℃）");
        }

        [Fact]
        public void TemperatureAndTendency_StayWithinTheirDeclaredBounds()
        {
            ClimateParams p = V0();
            int tendMax = 0;
            for (ulong seed = 1; seed <= 300; seed++)
            {
                ClimateModel model = new ClimateModel(seed, p);
                for (int y = 0; y <= 30; y++)
                {
                    int warm;
                    int wet;
                    model.Tendency(y, out warm, out wet);
                    Assert.True(Math.Abs(warm) <= p.WarmRange01C, "seed " + seed + " 年 " + y + " 温暖倾向越界: " + warm);
                    Assert.True(Math.Abs(wet) <= p.WetRangePermille, "seed " + seed + " 年 " + y + " 湿度倾向越界: " + wet);
                    tendMax = Math.Max(tendMax, Math.Abs(wet));
                }
            }
            Assert.True(tendMax > 150, "300 个种子 × 31 年的湿度倾向从未超过 150‰，分布可疑");
            for (ulong seed = 1; seed <= 40; seed++)
            {
                ClimateModel model = new ClimateModel(seed, p);
                for (int g = 0; g < 6 * ClimateModel.DaysPerYear; g++)
                {
                    int t = model.Weather(g).Temperature01C;
                    Assert.True(t >= -200 && t <= 400, "seed " + seed + " 全局日 " + g + " 气温超出合理范围: " + t);
                }
            }
        }

        [Fact]
        public void AnnualPrecipitation_IsInThePhysicalCalibrationBand()
        {
            // 技术校准目标（不是游戏设计目标）：温带年降水量级 600 到 900 mm
            long total = 0;
            int years = 0;
            for (ulong seed = 1; seed <= 40; seed++)
            {
                ClimateModel model = new ClimateModel(seed, V0());
                for (int y = 1; y <= 5; y++)
                {
                    long yearTotal = 0;
                    for (int d = 0; d < ClimateModel.DaysPerYear; d++) yearTotal += model.Weather(y * ClimateModel.DaysPerYear + d).Rain01mm;
                    total += yearTotal;
                    years++;
                }
            }
            long meanMm = total / years / 10;
            Assert.True(meanMm >= 600 && meanMm <= 900, "年降水均值 " + meanMm + " mm 超出 600 到 900 mm");
        }

        [Fact]
        public void ExtremeYearStreakRule_HoldsForBothTendencies()
        {
            ClimateParams p = V0();
            int extremeWet = p.WetRangePermille * p.ExtremeFractionPermille / 1000;
            int extremeWarm = p.WarmRange01C * p.ExtremeFractionPermille / 1000;
            Assert.Equal(1, p.MaxConsecutiveExtreme);
            for (ulong seed = 1; seed <= 300; seed++)
            {
                ClimateModel model = new ClimateModel(seed, p);
                int prevWarm;
                int prevWet;
                model.Tendency(0, out prevWarm, out prevWet);
                for (int y = 1; y <= 30; y++)
                {
                    int warm;
                    int wet;
                    model.Tendency(y, out warm, out wet);
                    Assert.False(prevWet >= extremeWet && wet >= extremeWet, "seed " + seed + " 年 " + y + " 连续极端湿年");
                    Assert.False(prevWet <= -extremeWet && wet <= -extremeWet, "seed " + seed + " 年 " + y + " 连续极端干年");
                    Assert.False(prevWarm >= extremeWarm && warm >= extremeWarm, "seed " + seed + " 年 " + y + " 连续极端暖年");
                    Assert.False(prevWarm <= -extremeWarm && warm <= -extremeWarm, "seed " + seed + " 年 " + y + " 连续极端冷年");
                    prevWarm = warm;
                    prevWet = wet;
                }
            }
        }

        [Fact]
        public void DayAndYearBoundaries_BelongToTheRightYearAndTendency()
        {
            ClimateModel model = new ClimateModel(13UL, V0());
            int warm0;
            int wet0;
            int warm1;
            int wet1;
            model.Tendency(0, out warm0, out wet0);
            model.Tendency(1, out warm1, out wet1);

            DayWeather lastOfSpinup = model.Weather(359);
            DayWeather firstOfGame = model.Weather(360);
            Assert.Equal(0, lastOfSpinup.Year);
            Assert.Equal(359, lastOfSpinup.DayOfYear);
            Assert.Equal(warm0, lastOfSpinup.Warm01C);
            Assert.Equal(wet0, lastOfSpinup.WetPermille);
            Assert.Equal(1, firstOfGame.Year);
            Assert.Equal(0, firstOfGame.DayOfYear);
            Assert.Equal(warm1, firstOfGame.Warm01C);
            Assert.Equal(wet1, firstOfGame.WetPermille);
            Assert.Equal(0, model.Weather(0).Year);
            Assert.Equal(360, firstOfGame.GlobalDay);

            Assert.Throws<ArgumentOutOfRangeException>(() => model.Weather(-1));
            int w;
            int t;
            Assert.Throws<ArgumentOutOfRangeException>(() => model.Tendency(-1, out w, out t));
            Assert.Throws<ArgumentNullException>(() => new ClimateModel(1UL, null));
        }

        [Fact]
        public void ExtremeClimateCases_StayInsideTheirMathematicalBounds()
        {
            // 严寒：全年 -25 ℃、无日噪声、温暖倾向幅度 1 → 气温只能在 -25.1 到 -24.9 ℃ 之间
            ClimateParams cold = ColdWithTinyWarmRange();
            // 酷热：全年 30 ℃，日噪声 ±9 ℃、温暖倾向 ±2 ℃ → 气温在 19 到 41 ℃ 之间
            ClimateParams hot = With("climate.temperature.monthly_mean_01c", Repeat(300, 12));
            // 干旱：所有月份的湿润阈值为 1000 → 湿度倾向 <= 0 的日子绝不会下雨
            ClimateParams dry = With("climate.precipitation.wet_threshold_permille", Repeat(1000, 12));
            // 极端倾向：幅度 900‰ 与 15 ℃
            ClimateParams wild = With("climate.tendency.wet_range_permille", new JValue(900), "climate.tendency.warm_range_01c", new JValue(150));

            for (ulong seed = 1; seed <= 20; seed++)
            {
                ClimateModel c = new ClimateModel(seed, cold);
                ClimateModel h = new ClimateModel(seed, hot);
                ClimateModel d = new ClimateModel(seed, dry);
                ClimateModel w = new ClimateModel(seed, wild);
                for (int g = 0; g < 3 * ClimateModel.DaysPerYear; g++)
                {
                    int tc = c.Weather(g).Temperature01C;
                    Assert.True(tc >= -252 && tc <= -248, "严寒世界 seed " + seed + " 全局日 " + g + " 气温 " + tc);
                    int th = h.Weather(g).Temperature01C;
                    Assert.True(th >= 190 && th <= 410, "酷热世界 seed " + seed + " 全局日 " + g + " 气温 " + th);
                    DayWeather wd = d.Weather(g);
                    if (wd.WetPermille <= 0) Assert.True(wd.Rain01mm == 0, "干旱世界 seed " + seed + " 全局日 " + g + " 在湿度倾向 <= 0 时下雨");
                    DayWeather ww = w.Weather(g);
                    Assert.True(Math.Abs(ww.Warm01C) <= 150 && Math.Abs(ww.WetPermille) <= 900, "极端倾向越界");
                    Assert.True(ww.Rain01mm >= 0);
                }
            }
        }

        [Fact]
        public void ZeroExtremeThreshold_ReproducesTheReferenceDegenerateBehavior()
        {
            // 温暖倾向幅度 1 时，极端门槛为 0（1 * 800 / 1000 整除），参考实现里每一年都算「极端」，
            // 于是「不连续极端年」规则会把倾向交替压成 -1 或 +1。这是参考行为（Model limitation），C# 必须忠实复现。
            // 冷世界夹具（edge_cold_world）已逐年对照；这里只确认它确实发生。
            ClimateParams p = ColdWithTinyWarmRange();
            int[] warms = new int[8];
            ClimateModel model = new ClimateModel(20261031UL, p);
            for (int y = 0; y < 8; y++)
            {
                int w;
                int t;
                model.Tendency(y, out w, out t);
                warms[y] = w;
                Assert.True(w >= -1 && w <= 1);
            }
            JObject fixture = FixtureData.Expected("edge_cold_world.json");
            JArray tend = (JArray)fixture["climate"]["tend"];
            for (int y = 0; y < 4; y++) Assert.Equal((int)tend[y][0], warms[y]);
        }
    }
}
