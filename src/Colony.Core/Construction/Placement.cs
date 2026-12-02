namespace Colony.Core.Construction
{
    /// <summary>放置结果的三色（第 3.1 节）：绿 Valid、黄 Warning（合法但有提示）、红 Invalid。</summary>
    public static class PlacementStatus
    {
        public const int Valid = 0;
        public const int Warning = 1;
        public const int Invalid = 2;
    }

    /// <summary>
    /// 不合法原因码（位图，可同时有多个；检查顺序见第 7.1 节）。界面把它翻译成文字。
    /// </summary>
    public static class PlacementReason
    {
        public const int None = 0;
        /// <summary>占地有格在地图外或在地图边缘保留带里（第 7.5 节）。</summary>
        public const int OutOfBounds = 1;
        /// <summary>占地有格是河道 / 水域（桥除外）。</summary>
        public const int OverWater = 2;
        /// <summary>与建筑重叠：已登记的建筑 / 工地，或开局建筑（住所、仓库、工作点）与聚落中心空地。</summary>
        public const int OverlapBuilding = 4;
        /// <summary>与道路 / 桥冲突（建筑压路，或整段路都已存在）。</summary>
        public const int InfrastructureConflict = 8;
        /// <summary>压在正在使用的农田上。</summary>
        public const int OnActiveField = 16;
        /// <summary>地形类别不允许（例如仓库、工坊不建在丘陵上）。</summary>
        public const int InvalidTerrain = 32;
        /// <summary>坡度超过该建筑 Terrain Profile 的禁止线。</summary>
        public const int InvalidSlope = 64;
        /// <summary>桥不合法：两端不是陆地、跨度超过上限、或沿着河道走。</summary>
        public const int InvalidBridge = 128;
        /// <summary>形状不合法：道路不是横平竖直的一条线、旋转值或建筑类型非法。</summary>
        public const int InvalidShape = 256;
        /// <summary>工地数量达到上限。</summary>
        public const int TooManySites = 512;

        public const int Count = 10;

        /// <summary>原因的英文键（界面翻译用）。</summary>
        public static string Key(int bit)
        {
            switch (bit)
            {
                case OutOfBounds: return "OutOfBounds";
                case OverWater: return "OverWater";
                case OverlapBuilding: return "OverlapBuilding";
                case InfrastructureConflict: return "InfrastructureConflict";
                case OnActiveField: return "OnActiveField";
                case InvalidTerrain: return "InvalidTerrain";
                case InvalidSlope: return "InvalidSlope";
                case InvalidBridge: return "InvalidBridge";
                case InvalidShape: return "InvalidShape";
                case TooManySites: return "TooManySites";
                default: return "None";
            }
        }
    }

    /// <summary>黄色提示（合法，但要让玩家知道）。</summary>
    public static class PlacementWarning
    {
        public const int None = 0;
        /// <summary>坡度在"正常线"与"禁止线"之间：合法，施工量 + 平整地基（第 7.6 节）。</summary>
        public const int SlopeWarning = 1;
        /// <summary>占地在泛滥平原上：洪水风险（P-8：只警告，V1 不损坏建筑）。</summary>
        public const int FloodRisk = 2;
    }

    /// <summary>一次放置检查的结果（建造格坐标，已按旋转换算的占地）。</summary>
    public struct PlacementResult
    {
        public int Status;
        public int Reasons;
        public int Warnings;
        /// <summary>占地内最大高差（毫米）；道路为相邻陆地建造格的最大高差。</summary>
        public int SlopeMm;
        public int X;
        public int Y;
        public int W;
        public int H;
        /// <summary>道路检查：要新修的道路格、桥格数量。</summary>
        public int NewRoadLots;
        public int NewBridgeLots;

        public bool IsValid { get { return Status != PlacementStatus.Invalid; } }

        /// <summary>第一个（按检查顺序）不合法原因；没有为 0。</summary>
        public int PrimaryReason
        {
            get
            {
                for (int b = 0; b < PlacementReason.Count; b++) if ((Reasons & (1 << b)) != 0) return 1 << b;
                return PlacementReason.None;
            }
        }
    }

    /// <summary>道路格的形状：由四邻的道路格自动得出（DD-005：只有网格道路）。</summary>
    public static class RoadShape
    {
        public const int None = 0;
        public const int Isolated = 1;
        public const int DeadEnd = 2;
        public const int Straight = 3;
        public const int Corner = 4;
        public const int TJunction = 5;
        public const int Cross = 6;
        public const int Bridge = 7;

        /// <summary>四邻位图：1 = 北（y − 1），2 = 东（x + 1），4 = 南（y + 1），8 = 西（x − 1）。</summary>
        public static int FromMask(int mask)
        {
            int n = 0;
            for (int b = 0; b < 4; b++) if ((mask & (1 << b)) != 0) n++;
            switch (n)
            {
                case 0: return Isolated;
                case 1: return DeadEnd;
                case 2: return mask == 5 || mask == 10 ? Straight : Corner;
                case 3: return TJunction;
                default: return Cross;
            }
        }
    }
}
