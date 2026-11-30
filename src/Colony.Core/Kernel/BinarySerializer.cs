using System;
using System.IO;
using System.Text;

namespace Colony.Core.Kernel
{
    /// <summary>
    /// 二进制布局（小端，与 HashSerializer 喂入的字节完全一致）：
    /// bool/byte = 1 字节；int/uint = 4 字节；long/ulong = 8 字节；
    /// string = 存在标志(1 字节) + [UTF-8 字节数(int) + 字节]；
    /// byte[]/int[] = 长度(int，-1 表示 null) + 元素。
    /// </summary>
    public sealed class BinarySerializer : ISerializer
    {
        private const int MaxLength = 1 << 28;

        private readonly BinaryWriter _writer;
        private readonly BinaryReader _reader;

        public BinarySerializer(BinaryWriter writer)
        {
            if (writer == null) throw new ArgumentNullException("writer");
            _writer = writer;
        }

        public BinarySerializer(BinaryReader reader)
        {
            if (reader == null) throw new ArgumentNullException("reader");
            _reader = reader;
        }

        public bool IsReading { get { return _reader != null; } }

        public void Serialize(ref bool value)
        {
            if (_reader != null) value = _reader.ReadByte() != 0;
            else _writer.Write((byte)(value ? 1 : 0));
        }

        public void Serialize(ref byte value)
        {
            if (_reader != null) value = _reader.ReadByte();
            else _writer.Write(value);
        }

        public void Serialize(ref int value)
        {
            if (_reader != null) value = _reader.ReadInt32();
            else _writer.Write(value);
        }

        public void Serialize(ref uint value)
        {
            if (_reader != null) value = _reader.ReadUInt32();
            else _writer.Write(value);
        }

        public void Serialize(ref long value)
        {
            if (_reader != null) value = _reader.ReadInt64();
            else _writer.Write(value);
        }

        public void Serialize(ref ulong value)
        {
            if (_reader != null) value = _reader.ReadUInt64();
            else _writer.Write(value);
        }

        public void Serialize(ref string value)
        {
            if (_reader != null)
            {
                byte present = _reader.ReadByte();
                if (present == 0)
                {
                    value = null;
                    return;
                }
                int length = _reader.ReadInt32();
                if (length < 0 || length > MaxLength) throw new InvalidDataException("字符串长度非法: " + length);
                byte[] bytes = _reader.ReadBytes(length);
                if (bytes.Length != length) throw new EndOfStreamException();
                value = Encoding.UTF8.GetString(bytes);
            }
            else
            {
                if (value == null)
                {
                    _writer.Write((byte)0);
                    return;
                }
                byte[] bytes = Encoding.UTF8.GetBytes(value);
                _writer.Write((byte)1);
                _writer.Write(bytes.Length);
                _writer.Write(bytes);
            }
        }

        public void Serialize(ref byte[] value)
        {
            if (_reader != null)
            {
                int length = _reader.ReadInt32();
                if (length == -1)
                {
                    value = null;
                    return;
                }
                if (length < 0 || length > MaxLength) throw new InvalidDataException("数组长度非法: " + length);
                byte[] bytes = _reader.ReadBytes(length);
                if (bytes.Length != length) throw new EndOfStreamException();
                value = bytes;
            }
            else
            {
                if (value == null)
                {
                    _writer.Write(-1);
                    return;
                }
                _writer.Write(value.Length);
                _writer.Write(value);
            }
        }

        public void Serialize(ref int[] value)
        {
            if (_reader != null)
            {
                int length = _reader.ReadInt32();
                if (length == -1)
                {
                    value = null;
                    return;
                }
                if (length < 0 || length > MaxLength) throw new InvalidDataException("数组长度非法: " + length);
                int[] items = new int[length];
                for (int i = 0; i < length; i++) items[i] = _reader.ReadInt32();
                value = items;
            }
            else
            {
                if (value == null)
                {
                    _writer.Write(-1);
                    return;
                }
                _writer.Write(value.Length);
                for (int i = 0; i < value.Length; i++) _writer.Write(value[i]);
            }
        }
    }
}
