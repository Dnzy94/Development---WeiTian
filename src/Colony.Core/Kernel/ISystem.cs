namespace Colony.Core.Kernel
{
    /// <summary>
    /// 模拟系统。Simulation 按构造时给定的固定顺序每个 tick 调用一次 Update。
    /// 约束：状态只能放在自己的字段里，并在 Serialize 中完整读写；不得使用静态可变状态。
    /// </summary>
    public interface ISystem
    {
        /// <summary>稳定、唯一的名字，写入存档与状态哈希，用于检测系统集合不一致。</summary>
        string Name { get; }

        /// <summary>构造完成后调用一次：保存上下文，并向 Player / Oracle 视图注册自己的只读视图。</summary>
        void Attach(SimContext context);

        /// <summary>每个 tick 调用一次，顺序固定。</summary>
        void Update(SimContext context);

        /// <summary>处理一条命令。返回 true 表示已消耗；不得在此入队新命令。</summary>
        bool TryHandle(ICommand command, SimContext context);

        /// <summary>对称序列化本系统的全部状态。派生缓存不要放进来。</summary>
        void Serialize(ISerializer s);
    }
}
