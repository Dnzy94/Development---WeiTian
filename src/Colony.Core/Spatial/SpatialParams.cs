using System;
using Colony.Core.Kernel;

namespace Colony.Core.Spatial
{
    /// <summary>
    /// 空间参数（全部是游戏设计参数，暂定值）：聚落中心格、各容器与各岗位工作点相对中心的偏移、岗位匹配里每格距离的扣分。
    /// 坐标按世界格（x, y）；超出世界范围的位置在构造空间模型时夹到边界内。
    /// </summary>
    public sealed class SpatialParams
    {
        public const int MaxContainers = 8;
        public const int Jobs = 6;

        public int CenterX;
        public int CenterY;
        public int[] ContainerDx = new int[MaxContainers];
        public int[] ContainerDy = new int[MaxContainers];
        public int[] WorkDx = new int[Jobs];
        public int[] WorkDy = new int[Jobs];

        /// <summary>岗位效用里每格距离的扣分（与技能、体力、健康加权同一量纲）。</summary>
        public int DistanceWeight;

        public void Validate()
        {
            Range(CenterX, 0, 1023, "center.x");
            Range(CenterY, 0, 1023, "center.y");
            for (int c = 0; c < MaxContainers; c++)
            {
                Range(ContainerDx[c], -64, 64, "container" + c + ".dx");
                Range(ContainerDy[c], -64, 64, "container" + c + ".dy");
            }
            for (int j = 0; j < Jobs; j++)
            {
                Range(WorkDx[j], -64, 64, "work" + (j + 1) + ".dx");
                Range(WorkDy[j], -64, 64, "work" + (j + 1) + ".dy");
            }
            Range(DistanceWeight, 0, 1000000, "match.distance_weight");
        }

        private static void Range(long value, long min, long max, string name)
        {
            if (value < min || value > max) throw new ArgumentException(name + " 必须在 " + min + " 到 " + max + " 之间");
        }

        public ulong Fingerprint()
        {
            HashSerializer h = new HashSerializer();
            int v = CenterX; h.Serialize(ref v);
            v = CenterY; h.Serialize(ref v);
            for (int c = 0; c < MaxContainers; c++)
            {
                v = ContainerDx[c]; h.Serialize(ref v);
                v = ContainerDy[c]; h.Serialize(ref v);
            }
            for (int j = 0; j < Jobs; j++)
            {
                v = WorkDx[j]; h.Serialize(ref v);
                v = WorkDy[j]; h.Serialize(ref v);
            }
            v = DistanceWeight; h.Serialize(ref v);
            return h.Hash;
        }
    }
}
