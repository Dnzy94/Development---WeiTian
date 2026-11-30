namespace Colony.Core.Kernel
{
    /// <summary>
    /// 键控格点噪声（纯函数，无状态，无缓存）：结果只由 (种子, 域, 坐标, 盐) 决定。
    /// 格点值取自键控随机，格点之间做整数线性插值。所有被除数都非负，所以整数除法在任何运行时上结果一致。
    /// 要求坐标 x、y 非负。
    /// </summary>
    public static class KeyedNoise
    {
        public const int LatticeRange = 1001;

        /// <summary>一维格点值，范围 [0, 1000]。</summary>
        public static int Lat(ulong seed, uint domain, long k, long salt)
        {
            return Rng.Roll(seed, domain, k, salt, LatticeRange);
        }

        /// <summary>一维平滑噪声，范围 [0, 1000]，周期 period。</summary>
        public static int Smooth(ulong seed, uint domain, int x, int period, int salt)
        {
            int k = x / period;
            int r = x % period;
            int a = Lat(seed, domain, k, salt);
            int b = Lat(seed, domain, k + 1, salt);
            return (a * (period - r) + b * r) / period;
        }

        /// <summary>二维格点值。键为 (i, j * 64 + salt)，盐必须小于 64。</summary>
        public static int Lat2(ulong seed, uint domain, int i, int j, int salt)
        {
            return Rng.Roll(seed, domain, i, (long)j * 64 + salt, LatticeRange);
        }

        /// <summary>二维平滑噪声（双线性插值），范围 [0, 1000]。</summary>
        public static int Smooth2(ulong seed, uint domain, int x, int y, int period, int salt)
        {
            int kx = x / period;
            int rx = x % period;
            int ky = y / period;
            int ry = y % period;
            int v00 = Lat2(seed, domain, kx, ky, salt);
            int v10 = Lat2(seed, domain, kx + 1, ky, salt);
            int v01 = Lat2(seed, domain, kx, ky + 1, salt);
            int v11 = Lat2(seed, domain, kx + 1, ky + 1, salt);
            int top = (v00 * (period - rx) + v10 * rx) / period;
            int bot = (v01 * (period - rx) + v11 * rx) / period;
            return (top * (period - ry) + bot * ry) / period;
        }
    }
}
