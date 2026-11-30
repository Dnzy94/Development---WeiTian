using System;
using System.IO;
using Colony.Core.Kernel;
using Colony.Core.Outcome;
using Colony.Core.Workshop;

namespace Colony.IO
{
    /// <summary>
    /// 场景运行器：一个种子、一个场景 → 一个结局。
    /// 没有命令计划时不发任何玩家命令（"让聚落自己过"的基线）；灭绝后立即停止。
    /// 有命令计划时（S10 配对实验），在指定日期通过正常命令路径执行现有玩家命令，见 <see cref="CommandPlan"/>。
    /// 运行器不拥有模拟状态：每次运行新建一个 Simulation，结局全部由 OutcomeObserver 从权威状态读出。
    /// </summary>
    public static class ScenarioRunner
    {
        public static SettlementOutcome Run(string contentDirectory, Scenario scenario, ulong seed)
        {
            scenario.Validate();
            Simulation sim = SettlementFactory.Create(contentDirectory, seed, scenario.TicksPerDay);
            return Run(sim, scenario);
        }

        /// <summary>在已有的模拟上跑完场景时长（测试可以传入自己装配的链路）。</summary>
        public static SettlementOutcome Run(Simulation sim, Scenario scenario)
        {
            OutcomeObserver observer = new OutcomeObserver(sim, scenario);
            long end = sim.Tick + (long)scenario.Years * sim.Config.TicksPerYear;
            while (sim.Tick < end)
            {
                sim.Step();
                if (!observer.Observe()) break;
            }
            return observer.Finish();
        }

        /// <summary>带命令计划的运行：新建模拟、执行计划、返回结局与命令记录；sim 交给调用者读取期末状态（只读）。</summary>
        public static SettlementOutcome Run(string contentDirectory, Scenario scenario, ulong seed, CommandPlan plan, out CommandPlanResult commands, out Simulation sim)
        {
            scenario.Validate();
            sim = SettlementFactory.Create(contentDirectory, seed, scenario.TicksPerDay);
            WorkshopParams workshop = WorkshopParamFile.Read(Path.Combine(contentDirectory, "workshop.json"));
            return Run(sim, scenario, plan, workshop.QueueCap, workshop.MaxBatchesPerOrder, out commands);
        }

        /// <summary>
        /// 在已有的模拟上带命令计划运行。空计划与 <see cref="Run(Simulation, Scenario)"/> 逐 tick 相同（不发任何命令）。
        /// queueCap / maxBatchesPerOrder 必须与模拟的工坊参数一致（用于逐条判定工坊订单的接受与拒绝）。
        /// </summary>
        public static SettlementOutcome Run(Simulation sim, Scenario scenario, CommandPlan plan, int queueCap, int maxBatchesPerOrder, out CommandPlanResult commands)
        {
            return Run(sim, scenario, plan, queueCap, maxBatchesPerOrder, null, out commands);
        }

        /// <summary>U4：同上，每个 Step 之后调用 afterStep（只读观察，用于实验统计；不得发命令或改状态）。null 时与上面逐 tick 相同。</summary>
        public static SettlementOutcome Run(Simulation sim, Scenario scenario, CommandPlan plan, int queueCap, int maxBatchesPerOrder, Action<Simulation> afterStep, out CommandPlanResult commands)
        {
            CommandPlanExecutor executor = new CommandPlanExecutor(plan, sim, queueCap, maxBatchesPerOrder);
            OutcomeObserver observer = new OutcomeObserver(sim, scenario);
            long end = sim.Tick + (long)scenario.Years * sim.Config.TicksPerYear;
            while (sim.Tick < end)
            {
                executor.BeforeStep();
                sim.Step();
                executor.AfterStep();
                if (afterStep != null) afterStep(sim);
                if (!observer.Observe()) break;
            }
            executor.Finish();
            commands = executor.Result;
            return observer.Finish();
        }
    }
}
