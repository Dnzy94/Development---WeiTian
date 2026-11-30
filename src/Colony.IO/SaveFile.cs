using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using Colony.Core.Kernel;

namespace Colony.IO
{
    public sealed class SaveHeader
    {
        public int Version;
        public ulong Seed;
        public long Tick;
        public string Signature;
    }

    /// <summary>
    /// 存档：单个 GZip 压缩的二进制文件。整个文件是一个 GZip 流，里面依次是：
    /// 魔数、格式版本、种子、tick、系统签名、Simulation 状态。
    /// Phase 1A 不做迁移：版本不匹配直接拒绝。
    /// </summary>
    public static class SaveFile
    {
        public const uint Magic = 0x31565341;
        public const int FormatVersion = 1;

        public static void Write(Simulation sim, Stream output)
        {
            if (sim == null) throw new ArgumentNullException("sim");
            if (output == null) throw new ArgumentNullException("output");

            using (GZipStream gzip = new GZipStream(output, CompressionLevel.Optimal, true))
            using (BinaryWriter writer = new BinaryWriter(gzip, Encoding.UTF8, true))
            {
                BinarySerializer s = new BinarySerializer(writer);

                uint magic = Magic;
                int version = FormatVersion;
                ulong seed = sim.Seed;
                long tick = sim.Tick;
                string signature = sim.SystemSignature();

                s.Serialize(ref magic);
                s.Serialize(ref version);
                s.Serialize(ref seed);
                s.Serialize(ref tick);
                s.Serialize(ref signature);

                sim.Serialize(s);
                writer.Flush();
            }
        }

        public static SaveHeader Read(Simulation sim, Stream input)
        {
            if (sim == null) throw new ArgumentNullException("sim");
            if (input == null) throw new ArgumentNullException("input");

            using (GZipStream gzip = new GZipStream(input, CompressionMode.Decompress, true))
            using (BinaryReader reader = new BinaryReader(gzip, Encoding.UTF8, true))
            {
                BinarySerializer s = new BinarySerializer(reader);

                uint magic = 0;
                s.Serialize(ref magic);
                if (magic != Magic) throw new InvalidDataException("不是有效的存档文件");

                SaveHeader header = new SaveHeader();
                s.Serialize(ref header.Version);
                if (header.Version != FormatVersion)
                    throw new InvalidDataException(
                        "存档版本 " + header.Version + " 与程序版本 " + FormatVersion + " 不兼容（Phase 1A 不做存档迁移）");

                s.Serialize(ref header.Seed);
                s.Serialize(ref header.Tick);
                s.Serialize(ref header.Signature);

                if (header.Seed != sim.Seed)
                    throw new InvalidDataException("种子不匹配：存档 " + header.Seed + "，当前 " + sim.Seed);
                if (header.Signature != sim.SystemSignature())
                    throw new InvalidDataException(
                        "系统集合不匹配：存档 [" + header.Signature + "]，当前 [" + sim.SystemSignature() + "]");

                sim.Serialize(s);

                if (sim.Tick != header.Tick) throw new InvalidDataException("存档头的 tick 与状态内的 tick 不一致");
                return header;
            }
        }

        public static void WriteToFile(Simulation sim, string path)
        {
            using (FileStream fs = new FileStream(path, FileMode.Create, FileAccess.Write))
            {
                Write(sim, fs);
            }
        }

        public static SaveHeader ReadFromFile(Simulation sim, string path)
        {
            using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read))
            {
                return Read(sim, fs);
            }
        }
    }
}
