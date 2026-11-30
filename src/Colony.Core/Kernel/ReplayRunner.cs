using System;
using System.Collections.Generic;
using System.IO;

namespace Colony.Core.Kernel
{
    /// <summary>
    /// 从初始状态（种子加日历配置）出发，按命令日志重放。
    /// 回放与原始运行必须逐 tick 状态哈希一致，这是确定性的最直接证明。
    /// </summary>
    public static class ReplayRunner
    {
        public static Simulation Replay(
            Func<Simulation> factory,
            IList<CommandLogEntry> log,
            long totalTicks,
            Action<Simulation> afterStep)
        {
            if (factory == null) throw new ArgumentNullException("factory");
            if (log == null) throw new ArgumentNullException("log");

            Simulation sim = factory();
            int index = 0;
            while (sim.Tick < totalTicks)
            {
                while (index < log.Count && log[index].Tick == sim.Tick)
                {
                    sim.Enqueue(sim.DecodeCommand(log[index]));
                    index++;
                }
                if (index < log.Count && log[index].Tick < sim.Tick)
                    throw new InvalidDataException("命令日志顺序非法：第 " + index + " 条的 tick 早于当前 tick");

                sim.Step();
                if (afterStep != null) afterStep(sim);
            }
            return sim;
        }
    }
}
