using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Colony.Core.Kernel
{
    /// <summary>
    /// 一个实例就是一局游戏。线程封闭，没有静态可变状态，时间只由 Step 推进。
    /// 每个 tick：先按入队顺序执行命令（并写入命令日志），再按固定顺序调用各系统的 Update。
    /// </summary>
    public sealed class Simulation
    {
        private const uint StateMagic = 0x31434F4C;
        private const int MaxPendingCommands = 100000;

        private readonly SimConfig _config;
        private readonly ulong _seed;
        private readonly ISystem[] _systems;

        /// <summary>系统集合（固定顺序，只读）。供测试与开发工具读取系统模型；游戏界面只用 Player 视图。</summary>
        public IReadOnlyList<ISystem> Systems { get { return _systems; } }
        private readonly CommandRegistry _registry;
        private readonly SimContext _context;
        private readonly List<ICommand> _pending = new List<ICommand>();
        private readonly List<CommandLogEntry> _log = new List<CommandLogEntry>();
        private long _tick;

        public Simulation(SimConfig config, ulong seed, IList<ISystem> systems, CommandRegistry registry)
        {
            if (config == null) throw new ArgumentNullException("config");
            if (systems == null) throw new ArgumentNullException("systems");
            if (registry == null) throw new ArgumentNullException("registry");
            config.Validate();

            _config = config.Clone();
            _seed = seed;
            _registry = registry;
            _systems = new ISystem[systems.Count];
            for (int i = 0; i < _systems.Length; i++) _systems[i] = systems[i];

            _context = new SimContext(_config, seed);
            _context.Oracle = new OracleView(_context, StateHash);
            for (int i = 0; i < _systems.Length; i++) _systems[i].Attach(_context);
        }

        public long Tick { get { return _tick; } }
        public ulong Seed { get { return _seed; } }
        public SimConfig Config { get { return _config; } }
        public GameTime Time { get { return Calendar.FromTick(_config, _tick); } }
        public PlayerView Player { get { return _context.Player; } }
        public OracleView Oracle { get { return _context.Oracle; } }
        public SignalQueue Signals { get { return _context.Signals; } }
        public CommandRegistry Registry { get { return _registry; } }

        /// <summary>自本实例创建（或最近一次读档）以来被执行的全部命令。</summary>
        public IList<CommandLogEntry> CommandLog { get { return _log; } }

        /// <summary>系统名按顺序拼接，用于存档头校验。</summary>
        public string SystemSignature()
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < _systems.Length; i++)
            {
                if (i > 0) sb.Append('|');
                sb.Append(_systems[i].Name);
            }
            return sb.ToString();
        }

        /// <summary>U4：待处理（下一次 Step 开头执行）的命令数与内容，只读。待处理命令会进存档。</summary>
        public int PendingCommandCount { get { return _pending.Count; } }
        public ICommand PendingCommandAt(int index) { return _pending[index]; }

        /// <summary>命令在下一次 Step 的开头执行。</summary>
        public void Enqueue(ICommand command)
        {
            if (command == null) throw new ArgumentNullException("command");
            if (_pending.Count >= MaxPendingCommands) throw new InvalidOperationException("待处理命令过多");
            _pending.Add(command);
        }

        public void Step()
        {
            _context.Tick = _tick;

            int count = _pending.Count;
            for (int i = 0; i < count; i++)
            {
                ICommand command = _pending[i];
                RecordCommand(command);

                bool handled = false;
                for (int j = 0; j < _systems.Length; j++)
                {
                    if (_systems[j].TryHandle(command, _context))
                    {
                        handled = true;
                        break;
                    }
                }
                if (!handled) _context.Signals.Emit(_tick, SignalKind.CommandRejected, command.TypeId, 0);
            }
            _pending.Clear();

            for (int k = 0; k < _systems.Length; k++) _systems[k].Update(_context);

            _tick++;
            _context.Tick = _tick;
        }

        public void Step(int ticks)
        {
            for (int i = 0; i < ticks; i++) Step();
        }

        private void RecordCommand(ICommand command)
        {
            using (MemoryStream ms = new MemoryStream())
            {
                using (BinaryWriter bw = new BinaryWriter(ms, Encoding.UTF8, true))
                {
                    command.Serialize(new BinarySerializer(bw));
                    bw.Flush();
                }
                _log.Add(new CommandLogEntry(_tick, command.TypeId, ms.ToArray()));
            }
        }

        /// <summary>把命令日志中的一条还原成命令对象（回放用）。</summary>
        public ICommand DecodeCommand(CommandLogEntry entry)
        {
            ICommand command = _registry.Create(entry.TypeId);
            using (MemoryStream ms = new MemoryStream(entry.Payload, false))
            using (BinaryReader br = new BinaryReader(ms, Encoding.UTF8, true))
            {
                command.Serialize(new BinarySerializer(br));
            }
            return command;
        }

        public ulong StateHash()
        {
            HashSerializer hasher = new HashSerializer();
            Serialize(hasher);
            return hasher.Hash;
        }

        /// <summary>
        /// 对称序列化全部模拟状态：魔数、种子、日历配置、tick、待处理命令、各系统状态。
        /// 读模式下会校验种子、配置、系统集合与存档一致，并清空 Signal 与命令日志。
        /// </summary>
        public void Serialize(ISerializer s)
        {
            uint magic = StateMagic;
            s.Serialize(ref magic);
            if (s.IsReading && magic != StateMagic) throw new InvalidDataException("状态数据头不匹配");

            ulong seed = _seed;
            s.Serialize(ref seed);
            if (s.IsReading && seed != _seed)
                throw new InvalidDataException("种子不匹配：存档 " + seed + "，当前 " + _seed);

            SimConfig config = _config.Clone();
            config.Serialize(s);
            if (s.IsReading && !config.ValueEquals(_config)) throw new InvalidDataException("日历配置不匹配");

            s.Serialize(ref _tick);

            int pendingCount = _pending.Count;
            s.Serialize(ref pendingCount);
            if (s.IsReading)
            {
                if (pendingCount < 0 || pendingCount > MaxPendingCommands)
                    throw new InvalidDataException("待处理命令数量非法: " + pendingCount);
                _pending.Clear();
                for (int i = 0; i < pendingCount; i++)
                {
                    int typeId = 0;
                    s.Serialize(ref typeId);
                    ICommand command = _registry.Create(typeId);
                    command.Serialize(s);
                    _pending.Add(command);
                }
            }
            else
            {
                for (int i = 0; i < _pending.Count; i++)
                {
                    int typeId = _pending[i].TypeId;
                    s.Serialize(ref typeId);
                    _pending[i].Serialize(s);
                }
            }

            int systemCount = _systems.Length;
            s.Serialize(ref systemCount);
            if (s.IsReading && systemCount != _systems.Length)
                throw new InvalidDataException("系统数量不匹配：存档 " + systemCount + "，当前 " + _systems.Length);
            for (int i = 0; i < _systems.Length; i++)
            {
                string name = _systems[i].Name;
                s.Serialize(ref name);
                if (s.IsReading && name != _systems[i].Name)
                    throw new InvalidDataException("系统不匹配：存档 " + name + "，当前 " + _systems[i].Name);
                _systems[i].Serialize(s);
            }

            if (s.IsReading)
            {
                _context.Tick = _tick;
                _context.Signals.Clear();
                _log.Clear();
            }
        }
    }
}
