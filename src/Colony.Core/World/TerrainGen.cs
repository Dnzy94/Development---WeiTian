using System;
using Colony.Core.Kernel;

namespace Colony.Core.World
{
    /// <summary>
    /// 地形生成：河道中心线（带惯性的随机游走）、两侧河漫滩 / 台地 / 森林 / 丘陵、土壤。
    /// 纯函数：同样的种子与参数永远得到同样的地形。全部整数运算，被除数均非负。
    /// 本实现忠实对应 tools/m1_ref.py 的 gen_terrain；两者之间的任何差异都是 bug，不是设计选择。
    /// </summary>
    public static class TerrainGen
    {
        // 键控噪声的盐（技术常量，与参考实现一致）
        private const int SaltFloodplainLeft = 10;
        private const int SaltFloodplainRight = 11;
        private const int SaltTerraceLeft = 12;
        private const int SaltTerraceRight = 13;
        private const int SaltElevFloodplain = 21;
        private const int SaltElevTerrace = 22;
        private const int SaltElevHill = 23;

        public static TerrainData Generate(ulong seed, WorldParams p)
        {
            if (p == null) throw new ArgumentNullException("p");
            p.Validate();

            TerrainParams t = p.Terrain;
            int w = p.Grid.Width;
            int h = p.Grid.Height;
            int rw = t.RiverWidthCells;
            int xmin = t.RiverXMin;
            int xmax = t.RiverXMax;

            // 河道中心线：每行最多偏移 1 格，保证相邻行的河道格 4 连通
            int[] xc = new int[h];
            xc[0] = xmin + Rng.Roll(seed, RngDomain.Terrain, 0, 1, xmax - xmin + 1);
            int dirn = 0;
            for (int y = 1; y < h; y++)
            {
                int r = Rng.Roll(seed, RngDomain.Terrain, y, 2, 1000);
                int d;
                if (dirn != 0 && r < t.MeanderMomentumPermille)
                {
                    d = dirn;
                }
                else
                {
                    d = Rng.Roll(seed, RngDomain.Terrain, y, 3, 3) - 1;
                }
                int nx = xc[y - 1] + d;
                if (nx < xmin)
                {
                    d = 1;
                    nx = xc[y - 1] + 1;
                }
                else if (nx > xmax)
                {
                    d = -1;
                    nx = xc[y - 1] - 1;
                }
                xc[y] = nx;
                dirn = d;
            }

            TerrainData data = new TerrainData();
            data.Width = w;
            data.Height = h;
            data.RiverWidth = rw;
            data.Xc = xc;
            data.FwL = new int[h];
            data.FwR = new int[h];
            data.TwL = new int[h];
            data.TwR = new int[h];
            data.Bed = new int[h];
            for (int y = 0; y < h; y++)
            {
                data.FwL[y] = RowWidth(seed, SaltFloodplainLeft, t.FloodplainWidthBase, t.FloodplainWidthVar, y, t.WidthNoisePeriodRows);
                data.FwR[y] = RowWidth(seed, SaltFloodplainRight, t.FloodplainWidthBase, t.FloodplainWidthVar, y, t.WidthNoisePeriodRows);
                data.TwL[y] = RowWidth(seed, SaltTerraceLeft, t.TerraceWidthBase, t.TerraceWidthVar, y, t.WidthNoisePeriodRows);
                data.TwR[y] = RowWidth(seed, SaltTerraceRight, t.TerraceWidthBase, t.TerraceWidthVar, y, t.WidthNoisePeriodRows);
                data.Bed[y] = t.BedTopMm - y * t.BedDropMmPerRow;
            }

            int cells = w * h;
            data.River = new bool[cells];
            data.Cls = new int[cells];
            data.Rel = new int[cells];
            data.H = new int[cells];
            data.Soil = new int[cells];
            data.Dlat = new int[cells];

            int period = t.ElevNoisePeriodCells;
            int bank = t.BankHeightMm;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int c = y * w + x;
                    if (xc[y] <= x && x <= xc[y] + rw - 1)
                    {
                        data.River[c] = true;
                        data.Cls[c] = TerrainClass.River;
                        data.Rel[c] = 0;
                        data.Dlat[c] = 0;
                    }
                    else
                    {
                        int d;
                        int fw;
                        int tw;
                        if (x < xc[y])
                        {
                            d = xc[y] - x;
                            fw = data.FwL[y];
                            tw = data.TwL[y];
                        }
                        else
                        {
                            d = x - (xc[y] + rw - 1);
                            fw = data.FwR[y];
                            tw = data.TwR[y];
                        }
                        data.Dlat[c] = d;
                        int fpTop = bank + t.FloodplainSlopeMm * (fw - 1);
                        if (d <= fw)
                        {
                            data.Cls[c] = TerrainClass.Floodplain;
                            int n = KeyedNoise.Smooth2(seed, RngDomain.Terrain, x, y, period, SaltElevFloodplain);
                            data.Rel[c] = bank + t.FloodplainSlopeMm * (d - 1) + n * t.FloodplainNoiseMm / 1000;
                        }
                        else if (d <= fw + tw)
                        {
                            data.Cls[c] = TerrainClass.Terrace;
                            int n = KeyedNoise.Smooth2(seed, RngDomain.Terrain, x, y, period, SaltElevTerrace);
                            data.Rel[c] = fpTop + t.TerraceScarpMm + t.TerraceSlopeMm * (d - fw - 1)
                                + n * t.TerraceNoiseMm / 1000;
                        }
                        else
                        {
                            int tTop = fpTop + t.TerraceScarpMm + t.TerraceSlopeMm * (tw - 1);
                            int k = d - fw - tw;
                            data.Cls[c] = k <= t.ForestBandCells ? TerrainClass.Forest : TerrainClass.Hills;
                            int n = KeyedNoise.Smooth2(seed, RngDomain.Terrain, x, y, period, SaltElevHill);
                            data.Rel[c] = tTop + t.HillScarpMm + t.HillSlopeMm * (k - 1) + n * t.HillNoiseMm / 1000;
                        }
                    }
                    data.H[c] = data.Bed[y] + data.Rel[c];
                }
            }

            // 土壤（成片分布）
            int soilPeriod = p.Soil.NoisePeriodCells;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int c = y * w + x;
                    int[] weights = p.Soil.WeightsPermille[data.Cls[c]];
                    int v = KeyedNoise.Smooth2(seed, RngDomain.Soil, x, y, soilPeriod, 0) * 1000 / 1001;
                    int acc = 0;
                    int soil = weights.Length - 1;
                    for (int i = 0; i < weights.Length; i++)
                    {
                        acc += weights[i];
                        if (v < acc)
                        {
                            soil = i;
                            break;
                        }
                    }
                    data.Soil[c] = soil;
                }
            }

            // 派生量：首个会被淹的水位 = 全部非河道格相对高程的最小值
            int threshold = int.MaxValue;
            for (int c = 0; c < cells; c++)
            {
                if (!data.River[c] && data.Rel[c] < threshold) threshold = data.Rel[c];
            }
            data.FloodThreshold = threshold;
            return data;
        }

        private static int RowWidth(ulong seed, int salt, int baseWidth, int variation, int y, int period)
        {
            int n = KeyedNoise.Smooth(seed, RngDomain.Terrain, y, period, salt);
            return baseWidth + n * (variation + 1) / 1001;
        }
    }
}
