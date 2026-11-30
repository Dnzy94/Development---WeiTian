using Colony.Core.Kernel;

namespace Colony.Core.World
{
    /// <summary>地貌类别编号。</summary>
    public static class TerrainClass
    {
        public const int River = 0;
        public const int Floodplain = 1;
        public const int Terrace = 2;
        public const int Forest = 3;
        public const int Hills = 4;
        public const int Count = 5;
    }

    /// <summary>
    /// 静态地形（种子加参数的纯函数）。平铺数组，下标 cell = y * Width + x；高程相关量单位 mm。
    /// 地形不存档：存档只校验 Digest()。
    /// </summary>
    public sealed class TerrainData
    {
        public int Width;
        public int Height;
        public int RiverWidth;

        // 逐行量（长度 Height）
        public int[] Xc;
        public int[] Bed;
        public int[] FwL;
        public int[] FwR;
        public int[] TwL;
        public int[] TwR;

        // 逐格量（长度 Width * Height）
        public bool[] River;
        public int[] Cls;
        public int[] Rel;
        public int[] H;
        public int[] Soil;
        public int[] Dlat;

        /// <summary>水位必须高于它，才会有任意一个非河道格被河水漫溢。派生量，不存档。</summary>
        public int FloodThreshold;

        /// <summary>对每格 h（int32，小端）、地貌类别、土壤类型的 FNV-1a 64；与参考实现的 terrain_digest 一致。</summary>
        public ulong Digest()
        {
            HashSerializer hasher = new HashSerializer();
            int cells = Width * Height;
            for (int c = 0; c < cells; c++)
            {
                int h = H[c];
                hasher.Serialize(ref h);
                hasher.AddByte((byte)Cls[c]);
                hasher.AddByte((byte)Soil[c]);
            }
            return hasher.Hash;
        }
    }
}
