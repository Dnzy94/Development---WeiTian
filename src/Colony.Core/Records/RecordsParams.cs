using System;
using Colony.Core.Kernel;

namespace Colony.Core.Records
{
    /// <summary>
    /// 关系、事件、记忆与家户故事的参数（只含数据）。字段与 records.json 一一对应。
    /// 全部是游戏设计参数，当前数值是暂定占位值，不是最终设计。强度、置信度、情绪、损失都是 0 到 1000 的相对量。
    /// 事件类型下标（用于每类事件的权重）：0 洪水、1 疾病发作、2 痊愈、3 积怨。
    /// </summary>
    public sealed class RecordsParams
    {
        public const int EventTypeCount = 4;
        public const int MaxMemoryCap = 64;
        public const int MaxStoryCap = 64;

        // relationships
        public int KinMin;
        public int KinMax;
        public int NeighborMin;
        public int NeighborMax;
        public int FriendChancePermille;
        public int FriendMin;
        public int FriendMax;

        // events
        public int FloodSeverityCells;

        // memory
        public int MemoryCap;
        public int FirsthandConfMin;
        public int FirsthandConfMax;
        public int HeardConfMin;
        public int HeardConfMax;
        public int TraditionConfMin;
        public int TraditionConfMax;
        public int HeardEmotionPermille;
        public int[] EmotionPermille = new int[EventTypeCount];
        public int[] LossPermille = new int[EventTypeCount];

        // stories
        public int StoryCap;

        public void Validate()
        {
            Pair(KinMin, KinMax, 1, 1000, "relationships.kin_strength");
            Pair(NeighborMin, NeighborMax, 1, 1000, "relationships.neighbor_strength");
            Pair(FriendMin, FriendMax, 1, 1000, "relationships.friend_strength");
            Single(FriendChancePermille, 0, 1000, "relationships.friend_chance_permille");
            Single(FloodSeverityCells, 1, 100000, "events.flood_severity_cells");
            Single(MemoryCap, 1, MaxMemoryCap, "memory.cap");
            Pair(FirsthandConfMin, FirsthandConfMax, 0, 1000, "memory.firsthand_conf");
            Pair(HeardConfMin, HeardConfMax, 0, 1000, "memory.heard_conf");
            Pair(TraditionConfMin, TraditionConfMax, 0, 1000, "memory.tradition_conf");
            Single(HeardEmotionPermille, 0, 1000, "memory.heard_emotion_permille");
            for (int t = 0; t < EventTypeCount; t++)
            {
                Single(EmotionPermille[t], 0, 1000, "memory.emotion[" + t + "]");
                Single(LossPermille[t], 0, 1000, "memory.loss[" + t + "]");
            }
            Single(StoryCap, 1, MaxStoryCap, "stories.cap");
        }

        private static void Single(int value, int min, int max, string name)
        {
            if (value < min || value > max) throw new ArgumentException(name + " 必须在 " + min + " 到 " + max + " 之间");
        }

        private static void Pair(int low, int high, int min, int max, string name)
        {
            if (low < min || high > max || low > high) throw new ArgumentException(name + " 的范围必须满足 " + min + " <= min <= max <= " + max);
        }

        public ulong Fingerprint()
        {
            HashSerializer h = new HashSerializer();
            int[] scalars = new int[]
            {
                KinMin, KinMax, NeighborMin, NeighborMax, FriendChancePermille, FriendMin, FriendMax,
                FloodSeverityCells,
                MemoryCap, FirsthandConfMin, FirsthandConfMax, HeardConfMin, HeardConfMax, TraditionConfMin, TraditionConfMax, HeardEmotionPermille,
                StoryCap
            };
            for (int i = 0; i < scalars.Length; i++)
            {
                int v = scalars[i];
                h.Serialize(ref v);
            }
            for (int t = 0; t < EventTypeCount; t++)
            {
                int v = EmotionPermille[t]; h.Serialize(ref v);
                v = LossPermille[t]; h.Serialize(ref v);
            }
            return h.Hash;
        }
    }
}
