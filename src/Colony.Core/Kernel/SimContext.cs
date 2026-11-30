namespace Colony.Core.Kernel
{
    /// <summary>系统在 Attach / Update / TryHandle 时拿到的上下文。系统不得修改 Config。</summary>
    public sealed class SimContext
    {
        public SimConfig Config { get; private set; }
        public ulong Seed { get; private set; }
        public SignalQueue Signals { get; private set; }
        public PlayerView Player { get; private set; }
        public OracleView Oracle { get; internal set; }

        /// <summary>正在处理（或即将处理）的 tick。Step 结束后加 1。</summary>
        public long Tick { get; internal set; }

        public GameTime Time { get { return Calendar.FromTick(Config, Tick); } }

        internal SimContext(SimConfig config, ulong seed)
        {
            Config = config;
            Seed = seed;
            Signals = new SignalQueue();
            Player = new PlayerView(this);
        }
    }
}
