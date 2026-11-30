using System;
using Colony.Core.Kernel;
using Colony.IO;
using Colony.Runtime;
using Xunit;

namespace Colony.Tests
{
    /// <summary>
    /// U0 Runtime：游戏时钟只决定"何时触发下一个 Core tick"。同样的 tick 数，无论 ×1/×2/×5/×10、暂停与否、帧率如何，Core 状态逐位相同。
    /// </summary>
    public class U0RuntimeTests
    {
        private static string Content { get { return RepoPaths.Combine("content"); } }

        private const int TicksPerDay = 4;
        private const int Days100 = 100 * TicksPerDay;

        private static ulong DirectHash(ulong seed, int ticks)
        {
            Simulation sim = SettlementFactory.Create(Content, seed, TicksPerDay);
            sim.Step(ticks);
            return sim.StateHash();
        }

        /// <summary>用一组帧长（微秒，循环使用）按现实时间驱动，直到恰好到达目标 tick（最后一帧不越过目标，模拟"停在同一游戏日"）。</summary>
        private static void DriveTo(GameSession session, long targetTick, long[] frameMicros)
        {
            int f = 0;
            int guard = 0;
            while (session.Simulation.Tick < targetTick)
            {
                int n = session.Clock.Advance(frameMicros[f % frameMicros.Length]);
                f++;
                long left = targetTick - session.Simulation.Tick;
                if (n > left) n = (int)left;
                session.StepTicks(n);
                if (++guard > 10000000) throw new InvalidOperationException("时钟没有推进");
            }
        }

        private static readonly long[] Frame60 = { 16667 };
        private static readonly long[] Frame30 = { 33333 };
        private static readonly long[] Frame144 = { 6944 };
        private static readonly long[] Jitter = { 16667, 3000, 41000, 8000, 100000, 16667, 250000, 1 };

        // ---------- 时钟本身 ----------

        [Fact]
        public void Clock_Multipliers_AreExact_AndPausedNeverTicks()
        {
            // 每年 1,440,000 微秒、1440 tick：×1 时每 tick 恰好 1000 微秒
            SimulationClock c = new SimulationClock(1440000, 1440, 1000);
            Assert.Equal(0, c.Advance(10000));                 // 默认暂停
            c.SetSpeed(SimSpeed.X1); Assert.Equal(10, c.Advance(10000));
            c.SetSpeed(SimSpeed.X2); Assert.Equal(20, c.Advance(10000));
            c.SetSpeed(SimSpeed.X5); Assert.Equal(50, c.Advance(10000));
            c.SetSpeed(SimSpeed.X10); Assert.Equal(100, c.Advance(10000));
            c.SetSpeed(SimSpeed.Paused); Assert.Equal(0, c.Advance(5000000));
            c.SetSpeed(SimSpeed.X1); Assert.Equal(1, c.Advance(1000)); // 恢复后不补跑暂停期间
            Assert.Throws<ArgumentOutOfRangeException>(() => c.SetSpeed((SimSpeed)99));
            Assert.Throws<ArgumentOutOfRangeException>(() => c.Advance(-1));
            Assert.Equal(10, SimSpeeds.Multiplier(SimSpeed.X10));
            Assert.Equal("Paused", SimSpeeds.Label(SimSpeed.Paused));
        }

        [Fact]
        public void Clock_FractionsAccumulate_AndBacklogIsBounded()
        {
            SimulationClock c = new SimulationClock(1440000, 1440, 64);
            c.SetSpeed(SimSpeed.X1);
            int total = 0;
            for (int i = 0; i < 1000; i++) total += c.Advance(333); // 每帧 0.333 tick
            Assert.Equal(333, total);                               // 不丢分数
            c.SetSpeed(SimSpeed.X10);
            Assert.Equal(64, c.Advance(1000000));                   // 单帧最多 64 tick
        }

        [Fact]
        public void ContentPacing_DayAtX1_IsAboutTwoAndAThirdSeconds()
        {
            GameSession s = new GameSession(Content, GameSession.DebugSeed);
            Assert.Equal(583334, s.Clock.MicrosPerTickAtX1); // 840 秒 / 1440 tick
            Assert.Equal(SimSpeed.Paused, s.Speed);            // 新游戏从暂停开始，由玩家开始
        }

        // ---------- 会话：暂停、恢复、倍率 ----------

        [Fact]
        public void Pause_DoesNotAdvanceCore_Resume_Does()
        {
            GameSession s = new GameSession(Content, GameSession.DebugSeed);
            s.SetSpeed(SimSpeed.X5);
            DriveTo(s, 10 * TicksPerDay, Frame60);
            ulong hash = s.StateHash();
            long tick = s.Simulation.Tick;
            s.SetSpeed(SimSpeed.Paused);
            for (int i = 0; i < 600; i++) Assert.Equal(0, s.Update(16667)); // 暂停 10 秒的帧
            Assert.Equal(tick, s.Simulation.Tick);
            Assert.Equal(hash, s.StateHash());
            s.TogglePause();
            Assert.Equal(SimSpeed.X5, s.Speed);                                // 恢复到暂停前的速度
            DriveTo(s, 20 * TicksPerDay, Frame60);
            Assert.Equal(DirectHash(GameSession.DebugSeed, 20 * TicksPerDay), s.StateHash());
        }

        [Fact]
        public void EachSpeed_AdvancesAtItsRate()
        {
            long secondMicros = 1000000;
            int[] expected = new int[5];
            SimSpeed[] speeds = { SimSpeed.X1, SimSpeed.X2, SimSpeed.X5, SimSpeed.X10 };
            int[] got = new int[4];
            for (int i = 0; i < speeds.Length; i++)
            {
                GameSession s = new GameSession(Content, GameSession.DebugSeed);
                s.SetSpeed(speeds[i]);
                for (int f = 0; f < 50 * 7; f++) s.Update(secondMicros / 50); // 正好 7 秒现实时间（50 帧/秒，每帧 20,000 微秒）
                got[i] = (int)s.Simulation.Tick;
            }
            // 7 秒 × 1440 / 840 = 12 tick（×1）；倍率按比例（×10 时受每帧上限不影响，因为每帧只有几个 tick）
            Assert.Equal(12, got[0]);
            Assert.Equal(24, got[1]);
            Assert.Equal(60, got[2]);
            Assert.Equal(120, got[3]);
        }

        // ---------- 确定性：倍率、帧率、暂停不改变结果 ----------

        [Fact]
        public void SameGameDays_DifferentSpeeds_IdenticalStateHash()
        {
            ulong direct = DirectHash(GameSession.DebugSeed, Days100);
            foreach (SimSpeed speed in new[] { SimSpeed.X1, SimSpeed.X2, SimSpeed.X5, SimSpeed.X10 })
            {
                GameSession s = new GameSession(Content, GameSession.DebugSeed);
                s.SetSpeed(speed);
                DriveTo(s, Days100, Frame60);
                Assert.Equal(direct, s.StateHash());
            }
        }

        [Fact]
        public void DifferentFrameRates_AndJitter_IdenticalStateHash()
        {
            ulong direct = DirectHash(GameSession.DebugSeed, Days100);
            foreach (long[] pattern in new[] { Frame30, Frame60, Frame144, Jitter })
            {
                GameSession s = new GameSession(Content, GameSession.DebugSeed);
                s.SetSpeed(SimSpeed.X10);
                DriveTo(s, Days100, pattern);
                Assert.Equal(direct, s.StateHash());
            }
        }

        [Fact]
        public void MixedSpeeds_WithPauses_IdenticalToUninterrupted()
        {
            GameSession s = new GameSession(Content, GameSession.DebugSeed);
            s.SetSpeed(SimSpeed.X5);
            DriveTo(s, 30 * TicksPerDay, Frame60);
            s.TogglePause();
            for (int i = 0; i < 300; i++) s.Update(16667);
            s.TogglePause();
            s.SetSpeed(SimSpeed.X1);
            DriveTo(s, 60 * TicksPerDay, Jitter);
            s.SetSpeed(SimSpeed.X10);
            DriveTo(s, Days100, Frame144);
            Assert.Equal(DirectHash(GameSession.DebugSeed, Days100), s.StateHash());
        }

        // ---------- 存读档 ----------

        [Fact]
        public void SaveLoad_RestoresTheSavedState_AndContinuesIdentically()
        {
            GameSession s = new GameSession(Content, GameSession.DebugSeed);
            s.SetSpeed(SimSpeed.X5);
            DriveTo(s, 40 * TicksPerDay, Frame60);
            byte[] save = s.Save();
            ulong saved = s.StateHash();
            DriveTo(s, 70 * TicksPerDay, Frame60);
            Assert.NotEqual(saved, s.StateHash());
            s.Load(save);
            Assert.Equal(40L * TicksPerDay, s.Simulation.Tick);
            Assert.Equal(saved, s.StateHash());
            Assert.Equal(SimSpeed.X5, s.Speed);                                         // 读档不改变速度
            DriveTo(s, Days100, Jitter);
            Assert.Equal(DirectHash(GameSession.DebugSeed, Days100), s.StateHash());
        }

        // ---------- 初始状态与摘要 ----------

        [Fact]
        public void InitialState_IsDeterministicPerSeed_AndSnapshotReadsCore()
        {
            GameSession a = new GameSession(Content, GameSession.DebugSeed);
            GameSession b = new GameSession(Content, GameSession.DebugSeed);
            GameSession c = new GameSession(Content, 54321UL);
            Assert.Equal(a.StateHash(), b.StateHash());
            Assert.NotEqual(a.StateHash(), c.StateHash());
            SessionSnapshot snap = a.Snapshot();
            Assert.Equal(1, snap.Year);
            Assert.Equal(1, snap.DayOfGame);
            Assert.True(snap.Population > 0);
            Assert.Equal(a.StateHash(), snap.StateHash);
            Assert.Equal(StorageParamFile.ResourceNameCount, snap.ResourceNames.Length);
            Assert.Equal("food", snap.ResourceNames[0]);
            a.StepDays(1);
            Assert.Equal(2, a.Snapshot().DayOfGame);
            Assert.Equal(a.StateHash(), a.Snapshot().StateHash);
            ulong before = a.StateHash();
            a.Snapshot();
            Assert.Equal(before, a.StateHash()); // 读取摘要不改变模拟
        }
    }
}
