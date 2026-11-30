using System;
using System.Collections.Generic;

namespace Colony.Core.Kernel.Diagnostics
{
    /// <summary>
    /// 诊断用系统，不是游戏玩法。它的唯一目的是让 M0 的确定性、存档、回放、命令、Signal、
    /// 视图分离与 Unity 烟雾测试有一个可以运行的对象。M1 起真正的系统出现后，它只保留作测试夹具。
    ///
    /// 行为：16 个格子。每个 tick 用键控随机选一个格子加上一个随机增量；格子达到阈值时清零并发出 Signal。
    /// 玩家视图只能看到四舍五入到 10 的数值（模拟「玩家只知道版本，不知道真相」）；Oracle 视图是精确值。
    /// </summary>
    public sealed class ProbeSystem : ISystem
    {
        public const int CellCount = 16;
        public const int Threshold = 1000;

        /// <summary>某格子越过阈值时发出的 Signal 类型。A = 格子编号，B = 越过时的数值。</summary>
        public const int SignalThresholdReached = 1001;

        private readonly int[] _cells = new int[CellCount];
        private long _updates;

        public string Name { get { return "probe"; } }

        public void Attach(SimContext context)
        {
            context.Player.Register(new ProbePlayerView(this));
            context.Oracle.Register(new ProbeOracleView(this));
        }

        public bool TryHandle(ICommand command, SimContext context)
        {
            ProbeAddCommand add = command as ProbeAddCommand;
            if (add == null) return false;

            if (add.Cell < 0 || add.Cell >= CellCount)
            {
                context.Signals.Emit(context.Tick, SignalKind.CommandRejected, add.TypeId, add.Cell);
                return true;
            }
            unchecked
            {
                _cells[add.Cell] += add.Delta;
            }
            return true;
        }

        public void Update(SimContext context)
        {
            int cell = Rng.Roll(context.Seed, RngDomain.Probe, context.Tick, 0, CellCount);
            int delta = 1 + Rng.Roll(context.Seed, RngDomain.Probe, context.Tick, 1, 100);
            unchecked
            {
                _cells[cell] += delta;
            }
            if (_cells[cell] >= Threshold)
            {
                context.Signals.Emit(context.Tick, SignalThresholdReached, cell, _cells[cell]);
                _cells[cell] = 0;
            }
            _updates++;
        }

        public void Serialize(ISerializer s)
        {
            s.Serialize(ref _updates);
            for (int i = 0; i < _cells.Length; i++) s.Serialize(ref _cells[i]);
        }

        internal int RawCell(int index)
        {
            if (index < 0 || index >= CellCount) throw new ArgumentOutOfRangeException("index");
            return _cells[index];
        }

        internal long Updates { get { return _updates; } }
    }

    /// <summary>玩家可知：数值只精确到 10。</summary>
    public sealed class ProbePlayerView
    {
        private readonly ProbeSystem _system;

        internal ProbePlayerView(ProbeSystem system)
        {
            _system = system;
        }

        public int CellCount { get { return ProbeSystem.CellCount; } }

        public int GetCell(int index)
        {
            return (_system.RawCell(index) / 10) * 10;
        }
    }

    /// <summary>真相：精确数值与内部计数。仅供调试、测试与批量模拟。</summary>
    public sealed class ProbeOracleView
    {
        private readonly ProbeSystem _system;

        internal ProbeOracleView(ProbeSystem system)
        {
            _system = system;
        }

        public int CellCount { get { return ProbeSystem.CellCount; } }
        public long Updates { get { return _system.Updates; } }

        public int GetCell(int index)
        {
            return _system.RawCell(index);
        }
    }

    /// <summary>诊断命令：给某个格子加上一个数值。格子编号越界时被拒绝并发出 CommandRejected。</summary>
    public sealed class ProbeAddCommand : ICommand
    {
        public const int Id = 9001;

        public int Cell;
        public int Delta;

        public ProbeAddCommand()
        {
        }

        public ProbeAddCommand(int cell, int delta)
        {
            Cell = cell;
            Delta = delta;
        }

        public int TypeId { get { return Id; } }

        public void Serialize(ISerializer s)
        {
            s.Serialize(ref Cell);
            s.Serialize(ref Delta);
        }
    }

    /// <summary>创建诊断模拟的统一入口，供测试、Harness、SmokeChecks 与 Unity 共用。</summary>
    public static class ProbeFactory
    {
        public static Simulation Create(ulong seed, SimConfig config)
        {
            CommandRegistry registry = new CommandRegistry();
            registry.Register(ProbeAddCommand.Id, delegate { return new ProbeAddCommand(); });

            List<ISystem> systems = new List<ISystem>();
            systems.Add(new ProbeSystem());
            return new Simulation(config, seed, systems, registry);
        }
    }
}
