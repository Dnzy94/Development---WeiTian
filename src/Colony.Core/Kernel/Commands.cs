using System;
using System.Collections.Generic;

namespace Colony.Core.Kernel
{
    /// <summary>
    /// 玩家（或策略代理）进入模拟的唯一途径。命令在下一个 tick 边界生效，并写入命令日志。
    /// 实现必须用对称的 Serialize 读写自身全部字段。
    /// </summary>
    public interface ICommand
    {
        int TypeId { get; }
        void Serialize(ISerializer s);
    }

    /// <summary>TypeId 到命令工厂的映射。显式注册，不使用反射，保证 IL2CPP 与 AOT 兼容。</summary>
    public sealed class CommandRegistry
    {
        private readonly Dictionary<int, Func<ICommand>> _factories = new Dictionary<int, Func<ICommand>>();

        public void Register(int typeId, Func<ICommand> factory)
        {
            if (factory == null) throw new ArgumentNullException("factory");
            if (_factories.ContainsKey(typeId)) throw new ArgumentException("命令类型已注册: " + typeId);
            _factories.Add(typeId, factory);
        }

        public ICommand Create(int typeId)
        {
            Func<ICommand> factory;
            if (!_factories.TryGetValue(typeId, out factory))
                throw new InvalidOperationException("未注册的命令类型: " + typeId);
            return factory();
        }
    }

    /// <summary>命令日志的一条记录：命令在哪个 tick 的开头被执行、它是什么、序列化后的内容。</summary>
    public sealed class CommandLogEntry
    {
        public readonly long Tick;
        public readonly int TypeId;
        public readonly byte[] Payload;

        public CommandLogEntry(long tick, int typeId, byte[] payload)
        {
            Tick = tick;
            TypeId = typeId;
            Payload = payload;
        }
    }
}
