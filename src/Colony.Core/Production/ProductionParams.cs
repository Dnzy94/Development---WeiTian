using System;
using Colony.Core.Kernel;

namespace Colony.Core.Production
{
    /// <summary>
    /// 基础生产参数（只含数据）。配方的「结构」（谁是原料、谁是产物）固定在 Recipe 里，这里只给数量、劳动与自动排产目标。
    /// 全部是游戏设计参数，当前数值是暂定的占位值。
    /// </summary>
    public sealed class ProductionParams
    {
        public const int MaxQueue = 64;
        public const int MaxBatches = 1000;

        public int QueueCap;
        public int MaxBatchesPerOrder;
        public int OrderTimeoutDays;

        public int[] Labor = new int[Recipe.Count];
        public int[] In1Qty = new int[Recipe.Count];
        public int[] In2Qty = new int[Recipe.Count];
        public int[] OutQty = new int[Recipe.Count];
        /// <summary>自动排产目标：产物库存低于它就自动排一张单；0 表示不自动排产。</summary>
        public long[] Target = new long[Recipe.Count];

        public void Validate()
        {
            Range(QueueCap, 1, MaxQueue, "queue.cap");
            Range(MaxBatchesPerOrder, 1, MaxBatches, "queue.max_batches_per_order");
            Range(OrderTimeoutDays, 1, 3600, "queue.order_timeout_days");
            for (int r = 0; r < Recipe.Count; r++)
            {
                string n = "recipe" + r + ".";
                Range(Labor[r], 0, 1000, n + "labor");
                Range(OutQty[r], 1, 100000000, n + "out_qty");
                Range(In1Qty[r], 0, 100000000, n + "in1_qty");
                Range(In2Qty[r], 0, 100000000, n + "in2_qty");
                if ((Recipe.InputKind1(r) < 0) != (In1Qty[r] == 0)) throw new ArgumentException(n + "in1_qty 与配方结构不一致（没有该原料时必须为 0，有则必须大于 0）");
                if ((Recipe.InputKind2(r) < 0) != (In2Qty[r] == 0)) throw new ArgumentException(n + "in2_qty 与配方结构不一致（没有该原料时必须为 0，有则必须大于 0）");
                Range(Target[r], 0, 1000000000000L, n + "target");
            }
        }

        private static void Range(long value, long min, long max, string name)
        {
            if (value < min || value > max) throw new ArgumentException(name + " 必须在 " + min + " 到 " + max + " 之间");
        }

        public ulong Fingerprint()
        {
            HashSerializer h = new HashSerializer();
            int v = QueueCap; h.Serialize(ref v);
            v = MaxBatchesPerOrder; h.Serialize(ref v);
            v = OrderTimeoutDays; h.Serialize(ref v);
            for (int r = 0; r < Recipe.Count; r++)
            {
                v = Labor[r]; h.Serialize(ref v);
                v = In1Qty[r]; h.Serialize(ref v);
                v = In2Qty[r]; h.Serialize(ref v);
                v = OutQty[r]; h.Serialize(ref v);
                long t = Target[r]; h.Serialize(ref t);
            }
            return h.Hash;
        }
    }
}
