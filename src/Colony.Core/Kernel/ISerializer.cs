namespace Colony.Core.Kernel
{
    /// <summary>
    /// 对称序列化接口：读与写走同一份代码，字段只写一遍，读写不会不同步。
    /// 实现有两个：BinarySerializer（存档与命令日志）和 HashSerializer（状态哈希）。
    /// 写模式下传入的 ref 值不会被修改；读模式下会被覆盖。
    /// </summary>
    public interface ISerializer
    {
        bool IsReading { get; }

        void Serialize(ref bool value);
        void Serialize(ref byte value);
        void Serialize(ref int value);
        void Serialize(ref uint value);
        void Serialize(ref long value);
        void Serialize(ref ulong value);
        void Serialize(ref string value);
        void Serialize(ref byte[] value);
        void Serialize(ref int[] value);
    }
}
