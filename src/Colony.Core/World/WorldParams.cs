using System;

namespace Colony.Core.World
{
    /// <summary>
    /// 世界参数（只含数据，不含任何 JSON 依赖）。数值来自 content 或冻结的参数夹具，由 IO 层解析后交给 Core。
    /// 长度单位 mm；比例 permille。字段与 world.json 一一对应。
    /// </summary>
    public sealed class GridParams
    {
        public int Width;
        public int Height;
        public int CellSizeM;
    }

    public sealed class TerrainParams
    {
        public int RiverWidthCells;
        public int RiverXMin;
        public int RiverXMax;
        public int MeanderMomentumPermille;
        public int BedTopMm;
        public int BedDropMmPerRow;
        public int BankHeightMm;
        public int FloodplainWidthBase;
        public int FloodplainWidthVar;
        public int TerraceWidthBase;
        public int TerraceWidthVar;
        public int ForestBandCells;
        public int FloodplainSlopeMm;
        public int TerraceScarpMm;
        public int TerraceSlopeMm;
        public int HillScarpMm;
        public int HillSlopeMm;
        public int WidthNoisePeriodRows;
        public int ElevNoisePeriodCells;
        public int FloodplainNoiseMm;
        public int TerraceNoiseMm;
        public int HillNoiseMm;
    }

    public sealed class SoilParams
    {
        public const int ClassCount = 5;
        public const int SoilTypeCount = 3;

        public int NoisePeriodCells;

        /// <summary>[地貌类别][土壤类型]，类别顺序：河道、河漫滩、台地、森林、丘陵；土壤顺序：壤土、黏土、沙。</summary>
        public int[][] WeightsPermille;
    }

    public sealed class WorldParams
    {
        public GridParams Grid = new GridParams();
        public TerrainParams Terrain = new TerrainParams();
        public SoilParams Soil = new SoilParams();

        /// <summary>只检查会导致崩溃（除零、越界）的取值；游戏设计上的合理性不在这里判断。</summary>
        public void Validate()
        {
            if (Grid.Width < 1 || Grid.Height < 1)
                throw new ArgumentException("格网宽高必须 >= 1");
            if (Terrain.RiverWidthCells < 1)
                throw new ArgumentException("河宽必须 >= 1");
            if (Terrain.RiverXMin > Terrain.RiverXMax)
                throw new ArgumentException("river_x_min 不得大于 river_x_max");
            if (Terrain.RiverXMin < 0)
                throw new ArgumentException("river_x_min 必须 >= 0");
            if (Terrain.WidthNoisePeriodRows < 1 || Terrain.ElevNoisePeriodCells < 1 || Soil.NoisePeriodCells < 1)
                throw new ArgumentException("噪声周期必须 >= 1");
            if (Terrain.FloodplainWidthVar < 0 || Terrain.TerraceWidthVar < 0)
                throw new ArgumentException("宽度变化量必须 >= 0");
            if (Soil.WeightsPermille == null || Soil.WeightsPermille.Length != SoilParams.ClassCount)
                throw new ArgumentException("土壤权重必须有 5 个地貌类别");
            for (int i = 0; i < Soil.WeightsPermille.Length; i++)
            {
                if (Soil.WeightsPermille[i] == null || Soil.WeightsPermille[i].Length != SoilParams.SoilTypeCount)
                    throw new ArgumentException("每个地貌类别必须有 3 个土壤权重");
            }
        }
    }
}
