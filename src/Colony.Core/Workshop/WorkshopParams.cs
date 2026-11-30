using System;
using Colony.Core.Agriculture;
using Colony.Core.Kernel;
using Colony.Core.Workforce;

namespace Colony.Core.Workshop
{
    /// <summary>配方编号（S5 的生产框架）。配方的全部内容（岗位、技能、工人数、工期、原料、产物、目标库存）都在参数里。</summary>
    public static class Craft
    {
        public const int GatherTimber = 0;
        public const int GatherFiber = 1;
        public const int QuarryStone = 2;
        public const int DigClay = 3;
        public const int SawLumber = 4;
        public const int SpinCloth = 5;
        public const int BurnFuel = 6;
        public const int FireBrick = 7;
        public const int MakeTool = 8;
        public const int SewClothing = 9;
        public const int PreserveFood = 10;
        public const int Count = 11;

        public static bool IsValid(int recipe) { return recipe >= 0 && recipe < Count; }
    }

    /// <summary>
    /// 工坊（生产框架）参数（只含数据）：队列上限，以及每个配方的岗位、最低技能、需要的工人数、工期（天）、
    /// 至多两种原料、一种产物、自动排产目标。全部是游戏设计参数，当前数值是暂定的占位值。
    /// </summary>
    public sealed class WorkshopParams
    {
        public const int MaxQueue = 64;
        public const int MaxBatches = 1000;
        public const int NoKind = -1;

        public int QueueCap;
        public int MaxBatchesPerOrder;
        public int OrderTimeoutDays;

        public int[] Job = new int[Craft.Count];
        public int[] MinSkill = new int[Craft.Count];
        public int[] Workers = new int[Craft.Count];
        public int[] Days = new int[Craft.Count];
        public int[] In1Kind = new int[Craft.Count];
        public int[] In1Qty = new int[Craft.Count];
        public int[] In2Kind = new int[Craft.Count];
        public int[] In2Qty = new int[Craft.Count];
        public int[] OutKind = new int[Craft.Count];
        public int[] OutQty = new int[Craft.Count];
        /// <summary>自动排产目标：产物库存低于它就自动排一张单；0 表示不自动排产。</summary>
        public int[] Target = new int[Craft.Count];

        public void Validate()
        {
            Range(QueueCap, 1, MaxQueue, "queue.cap");
            Range(MaxBatchesPerOrder, 1, MaxBatches, "queue.max_batches_per_order");
            Range(OrderTimeoutDays, 1, 3600, "queue.order_timeout_days");
            for (int r = 0; r < Craft.Count; r++)
            {
                string n = "recipe" + r + ".";
                Range(Job[r], 1, Workforce.Job.Count, n + "job");
                Range(MinSkill[r], 0, 1000, n + "min_skill");
                Range(Workers[r], 1, 32, n + "workers");
                Range(Days[r], 1, 360, n + "days");
                Range(OutKind[r], 0, ResourceKind.ExtendedCount - 1, n + "out_kind");
                Range(OutQty[r], 1, 100000000, n + "out_qty");
                Range(In1Kind[r], NoKind, ResourceKind.ExtendedCount - 1, n + "in1_kind");
                Range(In2Kind[r], NoKind, ResourceKind.ExtendedCount - 1, n + "in2_kind");
                Range(In1Qty[r], 0, 100000000, n + "in1_qty");
                Range(In2Qty[r], 0, 100000000, n + "in2_qty");
                if ((In1Kind[r] == NoKind) != (In1Qty[r] == 0)) throw new ArgumentException(n + "in1_qty 与 in1_kind 不一致（没有原料时数量必须为 0，有则必须大于 0）");
                if ((In2Kind[r] == NoKind) != (In2Qty[r] == 0)) throw new ArgumentException(n + "in2_qty 与 in2_kind 不一致（没有原料时数量必须为 0，有则必须大于 0）");
                if (In2Kind[r] != NoKind && In1Kind[r] == NoKind) throw new ArgumentException(n + "有第二原料就必须有第一原料");
                if (In1Kind[r] != NoKind && In1Kind[r] == In2Kind[r]) throw new ArgumentException(n + "两种原料不能相同");
                if (OutKind[r] == In1Kind[r] || OutKind[r] == In2Kind[r]) throw new ArgumentException(n + "产物不能同时是原料");
                Range(Target[r], 0, int.MaxValue, n + "target");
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
            for (int r = 0; r < Craft.Count; r++)
            {
                v = Job[r]; h.Serialize(ref v);
                v = MinSkill[r]; h.Serialize(ref v);
                v = Workers[r]; h.Serialize(ref v);
                v = Days[r]; h.Serialize(ref v);
                v = In1Kind[r]; h.Serialize(ref v);
                v = In1Qty[r]; h.Serialize(ref v);
                v = In2Kind[r]; h.Serialize(ref v);
                v = In2Qty[r]; h.Serialize(ref v);
                v = OutKind[r]; h.Serialize(ref v);
                v = OutQty[r]; h.Serialize(ref v);
                v = Target[r]; h.Serialize(ref v);
            }
            return h.Hash;
        }
    }
}
