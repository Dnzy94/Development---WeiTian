using System;
using System.Collections.Generic;
using System.IO;
using Colony.Core.Kernel;
using Colony.Core.Kernel.Diagnostics;

namespace Colony.IO
{
    public sealed class SmokeReport
    {
        public readonly List<string> Passed = new List<string>();
        public readonly List<string> Failed = new List<string>();

        public bool Ok { get { return Failed.Count == 0; } }

        public void Check(bool condition, string name, string detail)
        {
            if (condition) Passed.Add(name);
            else Failed.Add(name + "  [" + detail + "]");
        }

        public override string ToString()
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            for (int i = 0; i < Passed.Count; i++) sb.AppendLine("PASS  " + Passed[i]);
            for (int i = 0; i < Failed.Count; i++) sb.AppendLine("FAIL  " + Failed[i]);
            sb.AppendLine(Ok ? "RESULT: PASS" : "RESULT: FAIL");
            return sb.ToString();
        }
    }

    /// <summary>
    /// M0 烟雾测试。同一份检查在三个地方运行：xUnit、Harness 的 verify 命令、Unity。
    /// 金色值由独立的 Python 参考实现生成（tools/golden_ref.py），与 C# 实现互为验证：
    /// 在 .NET 与 Unity（Mono / IL2CPP）上得到同样的哈希，才说明确定性成立。
    /// </summary>
    public static class SmokeChecks
    {
        public const ulong GoldenSeed = 20261031UL;
        public const ulong GoldenHashYear1 = 0xEF31C23682A6A451UL;
        public const ulong GoldenHashYear2 = 0x4F3C2C7494B8F967UL;
        public const ulong GoldenHashAt1500WithPending = 0x8E14240D59D6E8BBUL;
        public const int GoldenThresholdSignals = 134;
        public const int GoldenRejectedSignals = 1;

        /// <summary>固定的命令脚本，必须在每次 Step 之前以当前 tick 调用。</summary>
        public static void ApplyScript(Simulation sim)
        {
            long t = sim.Tick;
            if (t == 100) sim.Enqueue(new ProbeAddCommand(3, 250));
            if (t == 700) sim.Enqueue(new ProbeAddCommand(7, 120));
            if (t == 1500)
            {
                sim.Enqueue(new ProbeAddCommand(3, 250));
                sim.Enqueue(new ProbeAddCommand(999, 1));
            }
        }

        public static void RunScript(Simulation sim, long endTick)
        {
            while (sim.Tick < endTick)
            {
                ApplyScript(sim);
                sim.Step();
            }
        }

        private static string Hex(ulong v)
        {
            return "0x" + v.ToString("X16");
        }

        public static SmokeReport Run()
        {
            SmokeReport r = new SmokeReport();
            SimConfig config = new SimConfig();
            long year1 = config.TicksPerYear;
            long year2 = 2 * year1;

            // A. 金色哈希与 Signal 数量
            Simulation a = ProbeFactory.Create(GoldenSeed, config);
            RunScript(a, year1);
            ulong h1 = a.StateHash();
            RunScript(a, year2);
            ulong h2 = a.StateHash();
            r.Check(h1 == GoldenHashYear1, "golden hash after year 1", Hex(h1) + " vs " + Hex(GoldenHashYear1));
            r.Check(h2 == GoldenHashYear2, "golden hash after year 2", Hex(h2) + " vs " + Hex(GoldenHashYear2));

            List<Signal> signals = new List<Signal>();
            a.Signals.Drain(signals);
            int threshold = 0;
            int rejected = 0;
            for (int i = 0; i < signals.Count; i++)
            {
                if (signals[i].Kind == ProbeSystem.SignalThresholdReached) threshold++;
                if (signals[i].Kind == SignalKind.CommandRejected) rejected++;
            }
            r.Check(threshold == GoldenThresholdSignals && rejected == GoldenRejectedSignals,
                "signal counts",
                "threshold " + threshold + "/" + GoldenThresholdSignals + ", rejected " + rejected + "/" + GoldenRejectedSignals);
            r.Check(a.StateHash() == h2, "draining signals does not change state hash", "hash changed");

            // B. 确定性：同种子、同命令，逐季度哈希一致；不同种子不同
            Simulation b1 = ProbeFactory.Create(GoldenSeed, config);
            Simulation b2 = ProbeFactory.Create(GoldenSeed, config);
            bool sameEverywhere = true;
            long seasonTicks = config.TicksPerMonth * config.MonthsPerSeason;
            for (long t = seasonTicks; t <= year2; t += seasonTicks)
            {
                RunScript(b1, t);
                RunScript(b2, t);
                if (b1.StateHash() != b2.StateHash()) sameEverywhere = false;
            }
            r.Check(sameEverywhere, "two runs agree at every season checkpoint", "diverged");

            Simulation other = ProbeFactory.Create(GoldenSeed + 1, config);
            RunScript(other, year2);
            r.Check(other.StateHash() != h2, "different seed gives different hash", "identical");

            // C. 存档读档：在 tick 1500 命令入队后、执行前保存，读入新实例后继续，必须与不间断运行一致
            Simulation s1 = ProbeFactory.Create(GoldenSeed, config);
            RunScript(s1, 1500);
            ApplyScript(s1);
            r.Check(s1.StateHash() == GoldenHashAt1500WithPending,
                "golden hash at tick 1500 with 2 pending commands",
                Hex(s1.StateHash()) + " vs " + Hex(GoldenHashAt1500WithPending));

            byte[] saved;
            using (MemoryStream ms = new MemoryStream())
            {
                SaveFile.Write(s1, ms);
                saved = ms.ToArray();
            }
            r.Check(saved.Length > 2 && saved[0] == 0x1F && saved[1] == 0x8B, "save file is a GZip stream", "bad magic");

            Simulation s2 = ProbeFactory.Create(GoldenSeed, config);
            using (MemoryStream ms = new MemoryStream(saved, false))
            {
                SaveFile.Read(s2, ms);
            }
            r.Check(s2.Tick == 1500 && s2.StateHash() == s1.StateHash(), "loaded state equals saved state", "mismatch after load");
            s2.Step();
            RunScript(s2, year2);
            r.Check(s2.StateHash() == h2, "save, load and continue equals uninterrupted run", Hex(s2.StateHash()) + " vs " + Hex(h2));

            bool rejectedWrongSeed = false;
            try
            {
                Simulation wrong = ProbeFactory.Create(GoldenSeed + 1, config);
                using (MemoryStream ms = new MemoryStream(saved, false))
                {
                    SaveFile.Read(wrong, ms);
                }
            }
            catch (InvalidDataException)
            {
                rejectedWrongSeed = true;
            }
            r.Check(rejectedWrongSeed, "loading into a different seed is rejected", "accepted");

            // D. 回放：从种子加命令日志重放，哈希一致
            Simulation replayed = ReplayRunner.Replay(
                delegate { return ProbeFactory.Create(GoldenSeed, config); }, a.CommandLog, year2, null);
            r.Check(replayed.StateHash() == h2, "replaying the command log reproduces the hash", Hex(replayed.StateHash()) + " vs " + Hex(h2));
            r.Check(a.CommandLog.Count == 4, "command log has 4 entries", "count " + a.CommandLog.Count);

            // E. 视图分离：玩家只看到取整到 10 的值，Oracle 看到精确值
            ProbePlayerView player = a.Player.Get<ProbePlayerView>();
            ProbeOracleView oracle = a.Oracle.Get<ProbeOracleView>();
            bool allRounded = true;
            bool anyDiffers = false;
            for (int i = 0; i < player.CellCount; i++)
            {
                if (player.GetCell(i) % 10 != 0) allRounded = false;
                if (player.GetCell(i) != oracle.GetCell(i)) anyDiffers = true;
            }
            r.Check(allRounded && anyDiffers, "player view is coarser than oracle view", "allRounded=" + allRounded + " anyDiffers=" + anyDiffers);
            r.Check(a.Oracle.StateHash == h2, "oracle exposes the state hash", "mismatch");

            // F. 内容加载：Newtonsoft 加反射，在 IL2CPP 上最容易出问题，所以放进烟雾测试
            try
            {
                SimConfig parsed = ContentLoader.ParseSimConfig("{\"TicksPerDay\": 2, \"DaysPerMonth\": 20, \"MonthsPerYear\": 8}");
                r.Check(parsed.TicksPerYear == 320, "JSON content loads into SimConfig", "TicksPerYear " + parsed.TicksPerYear);

                bool unknownRejected = false;
                try
                {
                    ContentLoader.ParseSimConfig("{\"TicksPerDya\": 2}");
                }
                catch (Exception)
                {
                    unknownRejected = true;
                }
                r.Check(unknownRejected, "unknown JSON member is rejected", "accepted");

                PacingProfile pacing = ContentLoader.ParsePacing("{\"EarlySecondsPerYear\": 840}");
                double expected = 1440.0 / 840.0;
                double actual = pacing.TicksPerRealSecond(config, PacingStage.Early, 1);
                r.Check(Math.Abs(actual - expected) < 1e-9, "pacing converts year length to ticks per second", actual + " vs " + expected);
            }
            catch (Exception ex)
            {
                r.Check(false, "JSON content loading", ex.GetType().Name + ": " + ex.Message);
            }

            return r;
        }
    }
}
