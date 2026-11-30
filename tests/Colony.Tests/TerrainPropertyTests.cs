using System;
using System.Reflection;
using System.Text;
using Colony.Core.Kernel;
using Colony.Core.World;
using Xunit;

namespace Colony.Tests
{
    /// <summary>地形的确定性、形状不变量、边界与参数校验。这些是性质测试，不依赖参考夹具里的具体数值。</summary>
    public class TerrainPropertyTests
    {
        private static readonly ulong[] SampleSeeds = new ulong[] { 0UL, 1UL, 13UL, 20261031UL, ulong.MaxValue };

        private static WorldParams V0()
        {
            return FixtureData.Params().ToWorldParams();
        }

        private static int Bankfull()
        {
            return FixtureData.Params().GetInt("water.flood.bankfull_mm");
        }

        private static void AssertSame(TerrainData a, TerrainData b, string label)
        {
            Assert.True(a.Digest() == b.Digest(), label + ": digest 不同");
            Assert.True(a.FloodThreshold == b.FloodThreshold, label + ": FloodThreshold 不同");
            Assert.Equal(a.Xc, b.Xc);
            Assert.Equal(a.Bed, b.Bed);
            Assert.Equal(a.Cls, b.Cls);
            Assert.Equal(a.Soil, b.Soil);
            Assert.Equal(a.Rel, b.Rel);
            Assert.Equal(a.H, b.H);
            Assert.Equal(a.Dlat, b.Dlat);
            Assert.Equal(a.River, b.River);
        }

        [Fact]
        public void SameSeedAndParams_ProduceIdenticalTerrain()
        {
            WorldParams p = V0();
            for (int i = 0; i < SampleSeeds.Length; i++)
            {
                TerrainData a = TerrainGen.Generate(SampleSeeds[i], p);
                TerrainData b = TerrainGen.Generate(SampleSeeds[i], p);
                AssertSame(a, b, "seed " + SampleSeeds[i]);
            }
        }

        [Fact]
        public void SeparateParameterObjectsFromTheSameFiles_ProduceIdenticalTerrain()
        {
            TerrainData a = TerrainGen.Generate(20261031UL, V0());
            TerrainData b = TerrainGen.Generate(20261031UL, V0());
            AssertSame(a, b, "两次独立解析");
        }

        [Fact]
        public void Generation_DoesNotMutateTheParameters()
        {
            WorldParams p = V0();
            string before = Dump(p);
            TerrainGen.Generate(13UL, p);
            Assert.Equal(before, Dump(p));
        }

        [Fact]
        public void DifferentSeeds_ProduceDifferentTerrain()
        {
            WorldParams p = V0();
            System.Collections.Generic.HashSet<ulong> digests = new System.Collections.Generic.HashSet<ulong>();
            System.Collections.Generic.HashSet<int> startColumns = new System.Collections.Generic.HashSet<int>();
            for (ulong seed = 1; seed <= 50; seed++)
            {
                TerrainData t = TerrainGen.Generate(seed, p);
                digests.Add(t.Digest());
                startColumns.Add(t.Xc[0]);
            }
            Assert.Equal(50, digests.Count);
            Assert.True(startColumns.Count >= 6, "50 个种子的河道起点只有 " + startColumns.Count + " 种取值，随机性不足");
        }

        [Fact]
        public void ManySeeds_SatisfyShapeInvariants()
        {
            WorldParams p = V0();
            int bank = p.Terrain.BankHeightMm;
            for (ulong seed = 1; seed <= 200; seed++)
            {
                TerrainData t = TerrainGen.Generate(seed, p);
                int w = t.Width;
                int h = t.Height;
                string tag = "seed " + seed;
                Assert.Equal(w * h, t.Cls.Length);
                Assert.Equal(w * h, t.H.Length);
                int minRel = int.MaxValue;
                for (int y = 0; y < h; y++)
                {
                    int riverCount = 0;
                    for (int x = 0; x < w; x++)
                    {
                        if (t.River[y * w + x]) riverCount++;
                    }
                    Assert.True(riverCount == t.RiverWidth, tag + " 第 " + y + " 行河道格数 " + riverCount);
                    Assert.True(t.Xc[y] >= p.Terrain.RiverXMin - 1 && t.Xc[y] <= p.Terrain.RiverXMax + 1, tag + " xc 越出声明范围一格以上");
                    if (y > 0)
                    {
                        Assert.True(t.Bed[y] < t.Bed[y - 1], tag + " 河床没有逐行降低");
                        Assert.True(Math.Abs(t.Xc[y] - t.Xc[y - 1]) <= 1, tag + " 河道中心线一行内偏移超过 1 格");
                    }
                }
                for (int c = 0; c < w * h; c++)
                {
                    int y = c / w;
                    Assert.True(t.Cls[c] >= 0 && t.Cls[c] < TerrainClass.Count, tag + " 地貌类别越界");
                    Assert.True(t.Soil[c] >= 0 && t.Soil[c] < SoilParams.SoilTypeCount, tag + " 土壤类型越界");
                    Assert.True(t.H[c] == t.Bed[y] + t.Rel[c], tag + " h != bed + rel，格 " + c);
                    if (t.River[c])
                    {
                        Assert.True(t.Rel[c] == 0 && t.Dlat[c] == 0 && t.Cls[c] == TerrainClass.River, tag + " 河道格属性不对，格 " + c);
                    }
                    else
                    {
                        Assert.True(t.Dlat[c] >= 1, tag + " 非河道格的 dlat < 1");
                        Assert.True(t.Cls[c] != TerrainClass.River, tag + " 非河道格被标为河道");
                        Assert.True(t.Rel[c] >= bank, tag + " 非河道格相对高程低于河槽高度，格 " + c);
                        if (t.Rel[c] < minRel) minRel = t.Rel[c];
                    }
                }
                Assert.True(t.FloodThreshold == minRel, tag + " FloodThreshold 不等于最低非河道格相对高程");
                Assert.True(t.FloodThreshold >= bank, tag + " FloodThreshold 低于河槽高度");
            }
        }

        [Fact]
        public void ManySeeds_PassAllValidationChecks()
        {
            WorldParams p = V0();
            int bank = Bankfull();
            for (ulong seed = 1; seed <= 200; seed++)
            {
                TerrainData t = TerrainGen.Generate(seed, p);
                System.Collections.Generic.List<TerrainCheck> checks = TerrainValidation.Run(t, bank);
                Assert.Equal(9, checks.Count);
                for (int i = 0; i < checks.Count; i++)
                {
                    Assert.True(checks[i].Passed, "seed " + seed + "：" + checks[i].Name + " " + checks[i].Note);
                }
            }
        }

        [Fact]
        public void SmallGrid_GeneratesWithoutErrorAndKeepsTheRiverWidth()
        {
            WorldParams p = V0();
            p.Grid.Width = 16;
            p.Grid.Height = 8;
            p.Terrain.RiverXMin = 2;
            p.Terrain.RiverXMax = 10;
            for (ulong seed = 1; seed <= 20; seed++)
            {
                TerrainData t = TerrainGen.Generate(seed, p);
                Assert.Equal(16 * 8, t.Cls.Length);
                for (int y = 0; y < 8; y++)
                {
                    int riverCount = 0;
                    for (int x = 0; x < 16; x++)
                    {
                        if (t.River[y * 16 + x]) riverCount++;
                    }
                    Assert.True(riverCount == p.Terrain.RiverWidthCells, "seed " + seed + " 第 " + y + " 行河道格数 " + riverCount);
                }
            }
        }

        [Fact]
        public void SingleRowGrid_Works()
        {
            WorldParams p = V0();
            p.Grid.Height = 1;
            TerrainData t = TerrainGen.Generate(7UL, p);
            Assert.Equal(1, t.Xc.Length);
            Assert.Equal(p.Grid.Width, t.Cls.Length);
        }

        [Fact]
        public void InvalidParameters_AreRejectedBeforeGeneration()
        {
            WorldParams p = V0();
            p.Grid.Width = 0;
            Assert.Throws<ArgumentException>(() => TerrainGen.Generate(1UL, p));

            p = V0();
            p.Terrain.RiverXMin = 20;
            p.Terrain.RiverXMax = 9;
            Assert.Throws<ArgumentException>(() => TerrainGen.Generate(1UL, p));

            p = V0();
            p.Terrain.ElevNoisePeriodCells = 0;
            Assert.Throws<ArgumentException>(() => TerrainGen.Generate(1UL, p));

            p = V0();
            p.Soil.WeightsPermille = null;
            Assert.Throws<ArgumentException>(() => TerrainGen.Generate(1UL, p));

            p = V0();
            p.Soil.WeightsPermille[2] = new int[] { 1, 2 };
            Assert.Throws<ArgumentException>(() => TerrainGen.Generate(1UL, p));

            Assert.Throws<ArgumentNullException>(() => TerrainGen.Generate(1UL, null));
        }

        [Fact]
        public void KeyedNoise_IsPureBoundedAndInterpolatesBetweenLatticePoints()
        {
            for (int i = 0; i < SampleSeeds.Length; i++)
            {
                ulong seed = SampleSeeds[i];
                for (int x = 0; x < 200; x++)
                {
                    int v = KeyedNoise.Smooth(seed, RngDomain.Terrain, x, 5, 10);
                    Assert.True(v >= 0 && v <= 1000, "Smooth 越界");
                    Assert.Equal(v, KeyedNoise.Smooth(seed, RngDomain.Terrain, x, 5, 10));
                    if (x % 5 == 0)
                    {
                        Assert.Equal(KeyedNoise.Lat(seed, RngDomain.Terrain, x / 5, 10), v);
                    }
                    int a = KeyedNoise.Lat(seed, RngDomain.Terrain, x / 5, 10);
                    int b = KeyedNoise.Lat(seed, RngDomain.Terrain, x / 5 + 1, 10);
                    Assert.True(v >= Math.Min(a, b) && v <= Math.Max(a, b), "Smooth 应落在相邻两个格点值之间");
                }
                for (int y = 0; y < 30; y++)
                {
                    for (int x = 0; x < 30; x++)
                    {
                        int v = KeyedNoise.Smooth2(seed, RngDomain.Soil, x, y, 4, 0);
                        Assert.True(v >= 0 && v <= 1000, "Smooth2 越界");
                        if (x % 4 == 0 && y % 4 == 0)
                        {
                            Assert.Equal(KeyedNoise.Lat2(seed, RngDomain.Soil, x / 4, y / 4, 0), v);
                        }
                    }
                }
            }
        }

        [Fact]
        public void KeyedNoise_DifferentSaltsAndDomainsGiveDifferentFields()
        {
            int differentSalt = 0;
            int differentDomain = 0;
            for (int x = 0; x < 100; x++)
            {
                if (KeyedNoise.Smooth(1UL, RngDomain.Terrain, x, 5, 10) != KeyedNoise.Smooth(1UL, RngDomain.Terrain, x, 5, 11)) differentSalt++;
                if (KeyedNoise.Smooth(1UL, RngDomain.Terrain, x, 5, 10) != KeyedNoise.Smooth(1UL, RngDomain.Soil, x, 5, 10)) differentDomain++;
            }
            Assert.True(differentSalt > 50, "不同盐的噪声几乎相同");
            Assert.True(differentDomain > 50, "不同域的噪声几乎相同");
        }

        private static string Dump(object value)
        {
            StringBuilder sb = new StringBuilder();
            DumpInto(sb, value);
            return sb.ToString();
        }

        private static void DumpInto(StringBuilder sb, object value)
        {
            if (value == null)
            {
                sb.Append("null;");
                return;
            }
            Type type = value.GetType();
            if (type.IsArray)
            {
                foreach (object item in (Array)value) DumpInto(sb, item);
                sb.Append('|');
                return;
            }
            if (type.IsPrimitive)
            {
                sb.Append(value.ToString()).Append(';');
                return;
            }
            foreach (FieldInfo field in type.GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                sb.Append(field.Name).Append('=');
                DumpInto(sb, field.GetValue(value));
            }
        }
    }
}
