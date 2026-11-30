using System.Text;

namespace Colony.Core.Kernel
{
    /// <summary>
    /// 状态哈希：对序列化字节流计算 FNV-1a 64。
    /// 字节布局与 BinarySerializer 完全一致，所以「哈希 == 存档正文字节的 FNV」，
    /// 哈希覆盖的恰好就是会被存档的状态，不多不少。
    /// FNV-1a 用于回归检测，不是密码学哈希。
    /// </summary>
    public sealed class HashSerializer : ISerializer
    {
        private ulong _hash = 0xCBF29CE484222325UL;

        public bool IsReading { get { return false; } }

        public ulong Hash { get { return _hash; } }

        public void AddByte(byte b)
        {
            unchecked
            {
                _hash ^= b;
                _hash *= 0x100000001B3UL;
            }
        }

        private void AddUInt32(uint v)
        {
            unchecked
            {
                AddByte((byte)v);
                AddByte((byte)(v >> 8));
                AddByte((byte)(v >> 16));
                AddByte((byte)(v >> 24));
            }
        }

        private void AddUInt64(ulong v)
        {
            unchecked
            {
                AddUInt32((uint)v);
                AddUInt32((uint)(v >> 32));
            }
        }

        public void Serialize(ref bool value) { AddByte(value ? (byte)1 : (byte)0); }
        public void Serialize(ref byte value) { AddByte(value); }
        public void Serialize(ref int value) { AddUInt32(unchecked((uint)value)); }
        public void Serialize(ref uint value) { AddUInt32(value); }
        public void Serialize(ref long value) { AddUInt64(unchecked((ulong)value)); }
        public void Serialize(ref ulong value) { AddUInt64(value); }

        public void Serialize(ref string value)
        {
            if (value == null)
            {
                AddByte(0);
                return;
            }
            byte[] bytes = Encoding.UTF8.GetBytes(value);
            AddByte(1);
            AddUInt32(unchecked((uint)bytes.Length));
            for (int i = 0; i < bytes.Length; i++) AddByte(bytes[i]);
        }

        public void Serialize(ref byte[] value)
        {
            if (value == null)
            {
                AddUInt32(unchecked((uint)-1));
                return;
            }
            AddUInt32(unchecked((uint)value.Length));
            for (int i = 0; i < value.Length; i++) AddByte(value[i]);
        }

        public void Serialize(ref int[] value)
        {
            if (value == null)
            {
                AddUInt32(unchecked((uint)-1));
                return;
            }
            AddUInt32(unchecked((uint)value.Length));
            for (int i = 0; i < value.Length; i++) AddUInt32(unchecked((uint)value[i]));
        }
    }
}
