using System;
using Colony.Core.Kernel;

namespace Colony.IO
{
    public enum PacingStage
    {
        Early = 0,
        Mid = 1,
        Late = 2
    }

    /// <summary>
    /// 节奏：每个阶段「一游戏年等于多少真实秒」，以及可选的速度倍率。
    /// 它只属于驱动层（Harness、Unity），不进入模拟核心：
    /// 修改节奏只改变玩家体感与每秒推进多少 tick，不会改变模拟结果，也不会破坏回放。
    /// 阶段（Early / Mid / Late）本身是模拟状态，M0 还没有它，所以这里由调用方传入。
    /// </summary>
    public sealed class PacingProfile
    {
        public double EarlySecondsPerYear = 840;
        public double MidSecondsPerYear = 1200;
        public double LateSecondsPerYear = 1500;
        public int[] SpeedMultipliers = new int[] { 0, 1, 2, 4, 8 };

        public double SecondsPerYear(PacingStage stage)
        {
            switch (stage)
            {
                case PacingStage.Early: return EarlySecondsPerYear;
                case PacingStage.Mid: return MidSecondsPerYear;
                case PacingStage.Late: return LateSecondsPerYear;
                default: throw new ArgumentOutOfRangeException("stage");
            }
        }

        /// <summary>每个真实秒应推进多少 tick（可以是小数，由驱动层自行累积取整）。</summary>
        public double TicksPerRealSecond(SimConfig config, PacingStage stage, int speedMultiplier)
        {
            if (config == null) throw new ArgumentNullException("config");
            if (speedMultiplier < 0) throw new ArgumentOutOfRangeException("speedMultiplier");
            return config.TicksPerYear / SecondsPerYear(stage) * speedMultiplier;
        }

        public void Validate()
        {
            if (EarlySecondsPerYear <= 0 || MidSecondsPerYear <= 0 || LateSecondsPerYear <= 0)
                throw new ArgumentException("每年秒数必须为正");
            if (SpeedMultipliers == null || SpeedMultipliers.Length == 0)
                throw new ArgumentException("SpeedMultipliers 不能为空");
        }
    }
}
