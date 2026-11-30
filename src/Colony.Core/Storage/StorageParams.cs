using System;
using Colony.Core.Agriculture;
using Colony.Core.Kernel;

namespace Colony.Core.Storage
{
    /// <summary>
    /// 仓储参数（只含数据）：容器类型（可存哪些资源、容量、腐败系数）、各资源的基础腐败率、S5 新增资源的初始库存。
    /// 容器是聚落已有的固定设施：建筑系统还没有，所以这里不会有新增或拆除容器。
    /// 全部是游戏设计参数，当前数值是暂定的占位值。
    /// </summary>
    public sealed class StorageParams
    {
        public const int MaxContainers = 8;
        /// <summary>腐败的整数分母：基础腐败率（每万分之几每天）x 容器系数（千分比）。</summary>
        public const long SpoilDenominator = 10000000L;
        public const int MaxSpoilBase10k = 1000;
        public const int MaxSpoilFactorPermille = 2000;
        /// <summary>S5 新增资源的数量（石、黏土、保存食物、砖），初始库存按 ResourceKind.Stone 起的顺序给出。</summary>
        public const int ExtraKinds = ResourceKind.ExtendedCount - ResourceKind.Count;

        public int ContainerCount;
        /// <summary>第 c 个容器可存的资源：第 k 位为 1 表示接受资源 k。</summary>
        public int[] AcceptMask = new int[MaxContainers];
        public long[] Capacity = new long[MaxContainers];
        public int[] SpoilFactorPermille = new int[MaxContainers];
        /// <summary>每种资源每天的基础腐败率（万分比）。</summary>
        public int[] SpoilBase10k = new int[ResourceKind.ExtendedCount];
        public long[] ExtraStock = new long[ExtraKinds];

        public bool Accepts(int container, int kind)
        {
            return (AcceptMask[container] & (1 << kind)) != 0;
        }

        public void Validate()
        {
            Range(ContainerCount, 1, MaxContainers, "containers.count");
            int all = (1 << ResourceKind.ExtendedCount) - 1;
            int covered = 0;
            for (int c = 0; c < ContainerCount; c++)
            {
                string n = "container" + c + ".";
                Range(AcceptMask[c], 1, all, n + "accept_mask");
                Range(Capacity[c], 0, ResourceModel.MaxStock, n + "capacity");
                Range(SpoilFactorPermille[c], 0, MaxSpoilFactorPermille, n + "spoil_factor_permille");
                covered |= AcceptMask[c];
            }
            if (covered != all) throw new ArgumentException("每种资源都必须至少被一个容器接受");
            for (int k = 0; k < ResourceKind.ExtendedCount; k++) Range(SpoilBase10k[k], 0, MaxSpoilBase10k, "spoil.kind" + k);
            for (int k = 0; k < ExtraKinds; k++) Range(ExtraStock[k], 0, ResourceModel.MaxStock, "stock.extra" + k);
        }

        /// <summary>取用顺序：腐败系数大的容器先出（先吃容易坏的），系数相同按容器编号。由参数推出，不存档。</summary>
        public int[] ConsumeOrder()
        {
            int[] order = new int[ContainerCount];
            for (int i = 0; i < order.Length; i++) order[i] = i;
            for (int i = 1; i < order.Length; i++)
            {
                int c = order[i];
                int j = i - 1;
                while (j >= 0 && (SpoilFactorPermille[order[j]] < SpoilFactorPermille[c]))
                {
                    order[j + 1] = order[j];
                    j--;
                }
                order[j + 1] = c;
            }
            return order;
        }

        private static void Range(long value, long min, long max, string name)
        {
            if (value < min || value > max) throw new ArgumentException(name + " 必须在 " + min + " 到 " + max + " 之间");
        }

        public ulong Fingerprint()
        {
            HashSerializer h = new HashSerializer();
            int v = ContainerCount; h.Serialize(ref v);
            for (int c = 0; c < ContainerCount; c++)
            {
                v = AcceptMask[c]; h.Serialize(ref v);
                long l = Capacity[c]; h.Serialize(ref l);
                v = SpoilFactorPermille[c]; h.Serialize(ref v);
            }
            for (int k = 0; k < ResourceKind.ExtendedCount; k++) { v = SpoilBase10k[k]; h.Serialize(ref v); }
            for (int k = 0; k < ExtraKinds; k++) { long l = ExtraStock[k]; h.Serialize(ref l); }
            return h.Hash;
        }
    }
}
