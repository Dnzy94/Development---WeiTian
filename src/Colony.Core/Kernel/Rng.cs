using System;

namespace Colony.Core.Kernel
{
    /// <summary>随机域编号。新增域只能追加，不能改已有编号，否则旧回放会失效。</summary>
    public static class RngDomain
    {
        public const uint Probe = 1;
        public const uint Terrain = 2;
        public const uint Soil = 3;
        public const uint Tend = 4;
        public const uint Temp = 5;
        public const uint Precip = 6;
        public const uint Land = 9;
        public const uint Population = 10;
        public const uint Disease = 11;
        public const uint Relation = 12;
        public const uint Event = 13;
        public const uint Memory = 14;
        public const uint Lifecycle = 15;
        public const uint External = 16;
        /// <summary>S11.1 人才（先天聪明的判定）。</summary>
        public const uint Talent = 17;
        /// <summary>S11.3 双专业资格（专业成长里程碑时的判定）。</summary>
        public const uint Dual = 18;
        /// <summary>S11.7 创新（进度攒满时的一次判定）。</summary>
        public const uint Innovation = 19;
        /// <summary>K1 亲属：生物学性别（按居民 ID，DD-010）。</summary>
        public const uint Kinship = 20;
    }

    /// <summary>
    /// 键控随机（Keyed RNG）：结果是 (种子, 域, 键 a, 键 b) 的纯函数，不依赖调用顺序，也没有任何可变状态。
    /// 好处：增删某个系统的随机调用不会让其他系统的结果漂移；同种子的气候序列与玩家行为无关。
    /// 算法：SplitMix64 终结函数。只使用整数运算，在所有运行时上逐位一致。
    /// </summary>
    public static class Rng
    {
        public static ulong Mix(ulong z)
        {
            unchecked
            {
                z += 0x9E3779B97F4A7C15UL;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return z ^ (z >> 31);
            }
        }

        public static ulong Hash(ulong seed, uint domain, long a, long b)
        {
            unchecked
            {
                ulong h = Mix(seed ^ (((ulong)domain + 1UL) * 0xD6E8FEB86659FD93UL));
                h = Mix(h ^ (ulong)a);
                h = Mix(h ^ (ulong)b);
                return h;
            }
        }

        /// <summary>把 64 位哈希映射到 [0, bound)。偏差小于 bound / 2^32，对本项目可忽略。</summary>
        public static int Range(ulong hash, int bound)
        {
            if (bound <= 0) throw new ArgumentOutOfRangeException("bound");
            uint hi = (uint)(hash >> 32);
            return (int)(((ulong)hi * (ulong)(uint)bound) >> 32);
        }

        public static int Roll(ulong seed, uint domain, long a, long b, int bound)
        {
            return Range(Hash(seed, domain, a, b), bound);
        }
    }
}
