using System.IO;
using Colony.Core.Kernel;
using Colony.Core.Kernel.Diagnostics;
using Colony.IO;
using Xunit;

namespace Colony.Tests
{
    public class SaveReplayTests
    {
        private static readonly SimConfig Config = new SimConfig();

        private static Simulation NewSim(ulong seed)
        {
            return ProbeFactory.Create(seed, Config);
        }

        private static byte[] SaveToBytes(Simulation sim)
        {
            using (MemoryStream ms = new MemoryStream())
            {
                SaveFile.Write(sim, ms);
                return ms.ToArray();
            }
        }

        [Fact]
        public void SaveFile_IsASingleGZipStream()
        {
            Simulation sim = NewSim(1UL);
            sim.Step(10);
            byte[] bytes = SaveToBytes(sim);
            Assert.True(bytes.Length > 2);
            Assert.Equal(0x1F, bytes[0]);
            Assert.Equal(0x8B, bytes[1]);
        }

        [Fact]
        public void SaveThenLoad_RestoresIdenticalState()
        {
            Simulation original = NewSim(99UL);
            original.Step(777);
            byte[] bytes = SaveToBytes(original);

            Simulation restored = NewSim(99UL);
            using (MemoryStream ms = new MemoryStream(bytes, false))
            {
                SaveHeader header = SaveFile.Read(restored, ms);
                Assert.Equal(SaveFile.FormatVersion, header.Version);
                Assert.Equal(777L, header.Tick);
            }
            Assert.Equal(original.StateHash(), restored.StateHash());
            Assert.Equal(777L, restored.Tick);
        }

        [Fact]
        public void LoadedSimulation_ContinuesExactlyLikeTheOriginal()
        {
            Simulation original = NewSim(99UL);
            original.Step(500);
            byte[] bytes = SaveToBytes(original);

            Simulation restored = NewSim(99UL);
            using (MemoryStream ms = new MemoryStream(bytes, false))
            {
                SaveFile.Read(restored, ms);
            }

            for (int i = 0; i < 1000; i++)
            {
                original.Step();
                restored.Step();
            }
            Assert.Equal(original.StateHash(), restored.StateHash());
        }

        [Fact]
        public void PendingCommands_SurviveSaveAndLoad()
        {
            Simulation original = NewSim(5UL);
            original.Step(50);
            original.Enqueue(new ProbeAddCommand(2, 300));
            original.Enqueue(new ProbeAddCommand(999, 1));
            byte[] bytes = SaveToBytes(original);

            Simulation restored = NewSim(5UL);
            using (MemoryStream ms = new MemoryStream(bytes, false))
            {
                SaveFile.Read(restored, ms);
            }
            Assert.Equal(original.StateHash(), restored.StateHash());

            original.Step(100);
            restored.Step(100);
            Assert.Equal(original.StateHash(), restored.StateHash());
        }

        [Fact]
        public void Load_ClearsSignalsAndCommandLog()
        {
            Simulation original = NewSim(5UL);
            original.Step(2000);
            byte[] bytes = SaveToBytes(original);

            Simulation target = NewSim(5UL);
            target.Enqueue(new ProbeAddCommand(1, 1));
            target.Step(20);
            Assert.True(target.CommandLog.Count > 0);

            using (MemoryStream ms = new MemoryStream(bytes, false))
            {
                SaveFile.Read(target, ms);
            }
            Assert.Equal(0, target.CommandLog.Count);
            Assert.Equal(0, target.Signals.Count);
        }

        [Fact]
        public void Load_RejectsDifferentSeed()
        {
            Simulation original = NewSim(1UL);
            original.Step(10);
            byte[] bytes = SaveToBytes(original);

            Simulation other = NewSim(2UL);
            using (MemoryStream ms = new MemoryStream(bytes, false))
            {
                Assert.Throws<InvalidDataException>(() => SaveFile.Read(other, ms));
            }
        }

        [Fact]
        public void Load_RejectsDifferentCalendarConfig()
        {
            Simulation original = NewSim(1UL);
            original.Step(10);
            byte[] bytes = SaveToBytes(original);

            SimConfig other = new SimConfig();
            other.DaysPerMonth = 28;
            Simulation target = ProbeFactory.Create(1UL, other);
            using (MemoryStream ms = new MemoryStream(bytes, false))
            {
                Assert.Throws<InvalidDataException>(() => SaveFile.Read(target, ms));
            }
        }

        [Fact]
        public void Load_RejectsGarbage()
        {
            Simulation sim = NewSim(1UL);
            using (MemoryStream ms = new MemoryStream(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 }, false))
            {
                Assert.Throws<InvalidDataException>(() => SaveFile.Read(sim, ms));
            }
        }

        [Fact]
        public void Load_RejectsNewerOrOlderFormatVersion()
        {
            // 手工构造一个版本号不对的存档：Phase 1A 不做迁移，必须明确拒绝
            byte[] bytes;
            using (MemoryStream raw = new MemoryStream())
            {
                using (System.IO.Compression.GZipStream gz = new System.IO.Compression.GZipStream(raw, System.IO.Compression.CompressionLevel.Fastest, true))
                using (BinaryWriter w = new BinaryWriter(gz, System.Text.Encoding.UTF8, true))
                {
                    w.Write(SaveFile.Magic);
                    w.Write(SaveFile.FormatVersion + 1);
                    w.Flush();
                }
                bytes = raw.ToArray();
            }
            Simulation sim = NewSim(1UL);
            using (MemoryStream ms = new MemoryStream(bytes, false))
            {
                InvalidDataException ex = Assert.Throws<InvalidDataException>(() => SaveFile.Read(sim, ms));
                Assert.Contains("不兼容", ex.Message);
            }
        }

        [Fact]
        public void SaveFile_RoundTripsThroughARealFile()
        {
            string path = Path.Combine(Path.GetTempPath(), "colony_m0_" + System.Guid.NewGuid().ToString("N") + ".sav");
            try
            {
                Simulation original = NewSim(8UL);
                original.Step(321);
                SaveFile.WriteToFile(original, path);

                Simulation restored = NewSim(8UL);
                SaveFile.ReadFromFile(restored, path);
                Assert.Equal(original.StateHash(), restored.StateHash());
            }
            finally
            {
                if (File.Exists(path)) File.Delete(path);
            }
        }

        [Fact]
        public void Replay_ReproducesTheOriginalRunAtEveryCheckpoint()
        {
            Simulation original = NewSim(2026UL);
            System.Collections.Generic.List<ulong> hashes = new System.Collections.Generic.List<ulong>();
            while (original.Tick < 1500)
            {
                SmokeChecks.ApplyScript(original);
                original.Step();
                if (original.Tick % 100 == 0) hashes.Add(original.StateHash());
            }

            int index = 0;
            Simulation replayed = ReplayRunner.Replay(
                () => NewSim(2026UL),
                original.CommandLog,
                1500,
                sim =>
                {
                    if (sim.Tick % 100 == 0)
                    {
                        Assert.Equal(hashes[index], sim.StateHash());
                        index++;
                    }
                });
            Assert.Equal(hashes.Count, index);
            Assert.Equal(original.StateHash(), replayed.StateHash());
        }

        [Fact]
        public void CommandLogFile_RoundTripsAndReplaysFromDisk()
        {
            Simulation original = NewSim(2026UL);
            while (original.Tick < 1600)
            {
                SmokeChecks.ApplyScript(original);
                original.Step();
            }

            using (MemoryStream ms = new MemoryStream())
            {
                CommandLogFile.Write(original, ms);
                ms.Position = 0;
                CommandLogData data = CommandLogFile.Read(ms);

                Assert.Equal(2026UL, data.Seed);
                Assert.Equal(1600L, data.TotalTicks);
                Assert.True(data.Config.ValueEquals(Config));
                Assert.Equal(original.CommandLog.Count, data.Entries.Count);

                Simulation replayed = ReplayRunner.Replay(
                    () => ProbeFactory.Create(data.Seed, data.Config), data.Entries, data.TotalTicks, null);
                Assert.Equal(original.StateHash(), replayed.StateHash());
            }
        }

        [Fact]
        public void Replay_RejectsAnOutOfOrderLog()
        {
            Simulation original = NewSim(1UL);
            while (original.Tick < 800)
            {
                SmokeChecks.ApplyScript(original);
                original.Step();
            }
            System.Collections.Generic.List<CommandLogEntry> reversed =
                new System.Collections.Generic.List<CommandLogEntry>(original.CommandLog);
            reversed.Reverse();
            Assert.Throws<InvalidDataException>(() =>
                ReplayRunner.Replay(() => NewSim(1UL), reversed, 800, null));
        }
    }
}
