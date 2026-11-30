using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Colony.Core.Kernel;

namespace Colony.IO
{
    public sealed class CommandLogData
    {
        public ulong Seed;
        public SimConfig Config = new SimConfig();
        public long TotalTicks;
        public List<CommandLogEntry> Entries = new List<CommandLogEntry>();
    }

    /// <summary>命令日志文件（未压缩二进制）：种子、日历配置、总 tick 数、全部命令。用于回放与错误报告。</summary>
    public static class CommandLogFile
    {
        public const uint Magic = 0x31474C43;
        public const int FormatVersion = 1;

        public static void Write(Simulation sim, Stream output)
        {
            using (BinaryWriter writer = new BinaryWriter(output, Encoding.UTF8, true))
            {
                BinarySerializer s = new BinarySerializer(writer);

                uint magic = Magic;
                int version = FormatVersion;
                ulong seed = sim.Seed;
                long totalTicks = sim.Tick;
                s.Serialize(ref magic);
                s.Serialize(ref version);
                s.Serialize(ref seed);
                sim.Config.Clone().Serialize(s);
                s.Serialize(ref totalTicks);

                int count = sim.CommandLog.Count;
                s.Serialize(ref count);
                for (int i = 0; i < count; i++)
                {
                    CommandLogEntry entry = sim.CommandLog[i];
                    long tick = entry.Tick;
                    int typeId = entry.TypeId;
                    byte[] payload = entry.Payload;
                    s.Serialize(ref tick);
                    s.Serialize(ref typeId);
                    s.Serialize(ref payload);
                }
                writer.Flush();
            }
        }

        public static CommandLogData Read(Stream input)
        {
            using (BinaryReader reader = new BinaryReader(input, Encoding.UTF8, true))
            {
                BinarySerializer s = new BinarySerializer(reader);

                uint magic = 0;
                s.Serialize(ref magic);
                if (magic != Magic) throw new InvalidDataException("不是有效的命令日志文件");
                int version = 0;
                s.Serialize(ref version);
                if (version != FormatVersion) throw new InvalidDataException("命令日志版本不兼容: " + version);

                CommandLogData data = new CommandLogData();
                s.Serialize(ref data.Seed);
                data.Config.Serialize(s);
                data.Config.Validate();
                s.Serialize(ref data.TotalTicks);

                int count = 0;
                s.Serialize(ref count);
                if (count < 0 || count > 10000000) throw new InvalidDataException("命令数量非法: " + count);
                for (int i = 0; i < count; i++)
                {
                    long tick = 0;
                    int typeId = 0;
                    byte[] payload = null;
                    s.Serialize(ref tick);
                    s.Serialize(ref typeId);
                    s.Serialize(ref payload);
                    data.Entries.Add(new CommandLogEntry(tick, typeId, payload));
                }
                return data;
            }
        }

        public static void WriteToFile(Simulation sim, string path)
        {
            using (FileStream fs = new FileStream(path, FileMode.Create, FileAccess.Write))
            {
                Write(sim, fs);
            }
        }

        public static CommandLogData ReadFromFile(string path)
        {
            using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read))
            {
                return Read(fs);
            }
        }
    }
}
