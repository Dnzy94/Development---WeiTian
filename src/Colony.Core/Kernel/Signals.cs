using System.Collections.Generic;

namespace Colony.Core.Kernel
{
    /// <summary>内核级 Signal 类型。各系统的 Signal 编号自行约定，避免与这里冲突（内核占用 1 到 999）。</summary>
    public static class SignalKind
    {
        public const int CommandRejected = 1;
    }

    /// <summary>
    /// 给表现层的「一次性通知」。它不是历史，不存档，不进哈希。
    /// 只是一个追加列表：Core 往里写，表现层每帧读完就清空。没有订阅者，没有处理器。
    /// </summary>
    public struct Signal
    {
        public readonly long Tick;
        public readonly int Kind;
        public readonly long A;
        public readonly long B;

        public Signal(long tick, int kind, long a, long b)
        {
            Tick = tick;
            Kind = kind;
            A = a;
            B = b;
        }
    }

    public sealed class SignalQueue
    {
        public const int MaxPending = 65536;

        private readonly List<Signal> _items = new List<Signal>();

        public int Count { get { return _items.Count; } }

        /// <summary>因队列已满而丢弃的 Signal 数量（无头批量模拟不读取 Signal 时用得上）。</summary>
        public long Dropped { get; private set; }

        public void Emit(long tick, int kind, long a, long b)
        {
            if (_items.Count >= MaxPending)
            {
                Dropped++;
                return;
            }
            _items.Add(new Signal(tick, kind, a, b));
        }

        public void Drain(List<Signal> into)
        {
            into.AddRange(_items);
            _items.Clear();
        }

        public void Clear()
        {
            _items.Clear();
        }
    }
}
