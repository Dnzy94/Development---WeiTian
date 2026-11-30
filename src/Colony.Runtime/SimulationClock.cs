using System;

namespace Colony.Runtime
{
    /// <summary>游戏速度。只决定"现实时间多快触发下一个 Core tick"，Core 本身看不到它。</summary>
    public enum SimSpeed
    {
        Paused = 0,
        X1 = 1,
        X2 = 2,
        X5 = 3,
        X10 = 4
    }

    public static class SimSpeeds
    {
        public static bool IsValid(SimSpeed speed) { return speed >= SimSpeed.Paused && speed <= SimSpeed.X10; }

        /// <summary>整数倍率：Paused 0、×1 1、×2 2、×5 5、×10 10。</summary>
        public static int Multiplier(SimSpeed speed)
        {
            switch (speed)
            {
                case SimSpeed.Paused: return 0;
                case SimSpeed.X1: return 1;
                case SimSpeed.X2: return 2;
                case SimSpeed.X5: return 5;
                case SimSpeed.X10: return 10;
                default: throw new ArgumentOutOfRangeException("speed");
            }
        }

        public static string Label(SimSpeed speed)
        {
            return speed == SimSpeed.Paused ? "Paused" : "x" + Multiplier(speed);
        }
    }

    /// <summary>
    /// 游戏时钟（U0）：把现实时间（整数微秒）换算成"现在应该推进多少个 Core tick"。全部整数运算，没有浮点进入 Core。
    /// - ×1 时一个 tick 的现实时长 = 每年现实微秒数 / 每年 tick 数（来自 content/pacing.json 与 SimConfig）。
    ///   用分数累加避免取整误差：累计 现实微秒 × 倍率 × 每年 tick 数，每满 每年现实微秒数 就到一个 tick。
    /// - 暂停时不累计现实时间（恢复后不会"补跑"）。
    /// - 每次最多给出 MaxTicksPerAdvance 个 tick；超出的积压被丢弃（只影响体感速度，不影响模拟结果）。
    /// 时钟只产生"tick 数"；同样的 tick 数无论由什么速度、什么帧率产生，Core 的结果都相同。
    /// </summary>
    public sealed class SimulationClock
    {
        private readonly long _microsPerYear;
        private readonly long _ticksPerYear;
        private readonly int _maxTicksPerAdvance;
        private long _accumulator;
        private SimSpeed _speed;

        public SimulationClock(long microsPerYear, int ticksPerYear, int maxTicksPerAdvance)
        {
            if (microsPerYear <= 0) throw new ArgumentOutOfRangeException("microsPerYear");
            if (ticksPerYear <= 0) throw new ArgumentOutOfRangeException("ticksPerYear");
            if (maxTicksPerAdvance < 1) throw new ArgumentOutOfRangeException("maxTicksPerAdvance");
            _microsPerYear = microsPerYear;
            _ticksPerYear = ticksPerYear;
            _maxTicksPerAdvance = maxTicksPerAdvance;
            _speed = SimSpeed.Paused;
        }

        public SimSpeed Speed { get { return _speed; } }
        public bool IsPaused { get { return _speed == SimSpeed.Paused; } }
        public int MaxTicksPerAdvance { get { return _maxTicksPerAdvance; } }

        /// <summary>×1 时每个 tick 的现实微秒数（向上取整，仅供显示）。</summary>
        public long MicrosPerTickAtX1 { get { return (_microsPerYear + _ticksPerYear - 1) / _ticksPerYear; } }

        public void SetSpeed(SimSpeed speed)
        {
            if (!SimSpeeds.IsValid(speed)) throw new ArgumentOutOfRangeException("speed");
            _speed = speed;
        }

        /// <summary>距离下一个 tick 已经积累了多少（千分比，0–999）。只用于表现层插值，不影响推进。</summary>
        public int PendingPermille { get { return (int)(_accumulator * 1000 / _microsPerYear); } }

        /// <summary>清空未满一个 tick 的积累（读档、新游戏时调用）。</summary>
        public void Reset()
        {
            _accumulator = 0;
        }

        /// <summary>经过了 realMicros 现实微秒，返回现在应推进的 tick 数（0 到 MaxTicksPerAdvance）。</summary>
        public int Advance(long realMicros)
        {
            if (realMicros < 0) throw new ArgumentOutOfRangeException("realMicros");
            int multiplier = SimSpeeds.Multiplier(_speed);
            if (multiplier == 0 || realMicros == 0) return 0;
            // 单帧最多计入一秒现实时间，防止长时间卡顿后的溢出与雪崩
            if (realMicros > 1000000) realMicros = 1000000;
            _accumulator += realMicros * multiplier * _ticksPerYear;
            long ticks = _accumulator / _microsPerYear;
            if (ticks > _maxTicksPerAdvance)
            {
                ticks = _maxTicksPerAdvance;
                _accumulator = 0; // 积压丢弃：只影响体感，不影响模拟
            }
            else
            {
                _accumulator -= ticks * _microsPerYear;
            }
            return (int)ticks;
        }
    }
}
