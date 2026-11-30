using System.Collections.Generic;
using Colony.Core.Kernel;
using Colony.Core.Kernel.Diagnostics;
using Colony.IO;
using Xunit;

namespace Colony.Tests
{
    public class SimulationTests
    {
        private static Simulation NewSim(ulong seed)
        {
            return ProbeFactory.Create(seed, new SimConfig());
        }

        [Fact]
        public void SmokeChecks_AllPass()
        {
            SmokeReport report = SmokeChecks.Run();
            Assert.True(report.Ok, report.ToString());
        }

        [Fact]
        public void SameSeed_GivesIdenticalHashAtEveryTick()
        {
            Simulation a = NewSim(42UL);
            Simulation b = NewSim(42UL);
            Assert.Equal(a.StateHash(), b.StateHash());
            for (int i = 0; i < 500; i++)
            {
                a.Step();
                b.Step();
                Assert.Equal(a.StateHash(), b.StateHash());
            }
        }

        [Fact]
        public void DifferentSeeds_Diverge()
        {
            Simulation a = NewSim(1UL);
            Simulation b = NewSim(2UL);
            a.Step(100);
            b.Step(100);
            Assert.NotEqual(a.StateHash(), b.StateHash());
        }

        [Fact]
        public void Step_AdvancesTickAndChangesState()
        {
            Simulation sim = NewSim(7UL);
            ulong before = sim.StateHash();
            sim.Step();
            Assert.Equal(1L, sim.Tick);
            Assert.NotEqual(before, sim.StateHash());
        }

        [Fact]
        public void Command_TakesEffectAtTheNextTickBoundary_NotImmediately()
        {
            Simulation sim = NewSim(7UL);
            ProbeOracleView oracle = sim.Oracle.Get<ProbeOracleView>();
            int before = oracle.GetCell(5);

            sim.Enqueue(new ProbeAddCommand(5, 500));
            Assert.Equal(before, oracle.GetCell(5));

            ulong pendingHash = sim.StateHash();
            sim.Step();
            Assert.NotEqual(pendingHash, sim.StateHash());
            // 起始为 0，命令加 500，同一个 tick 内随机更新最多再给某个格子加 100，且不会触发阈值（1000）
            Assert.InRange(oracle.GetCell(5), 500, 600);
            Assert.Single(sim.CommandLog);
            Assert.Equal(0L, sim.CommandLog[0].Tick);
        }

        [Fact]
        public void InvalidCommand_IsRejectedWithASignal_AndDoesNotThrow()
        {
            Simulation sim = NewSim(7UL);
            sim.Enqueue(new ProbeAddCommand(999, 1));
            sim.Step();
            List<Signal> signals = new List<Signal>();
            sim.Signals.Drain(signals);
            bool found = false;
            for (int i = 0; i < signals.Count; i++)
            {
                if (signals[i].Kind == SignalKind.CommandRejected && signals[i].B == 999) found = true;
            }
            Assert.True(found);
        }

        [Fact]
        public void UnhandledCommand_EmitsRejection()
        {
            CommandRegistry registry = new CommandRegistry();
            registry.Register(1, () => new UnhandledCommand());
            Simulation sim = new Simulation(new SimConfig(), 1UL, new List<ISystem>(), registry);
            sim.Enqueue(new UnhandledCommand());
            sim.Step();
            List<Signal> signals = new List<Signal>();
            sim.Signals.Drain(signals);
            Assert.Single(signals);
            Assert.Equal(SignalKind.CommandRejected, signals[0].Kind);
        }

        private sealed class UnhandledCommand : ICommand
        {
            public int TypeId { get { return 1; } }
            public void Serialize(ISerializer s) { }
        }

        [Fact]
        public void Signals_AreNotPartOfState()
        {
            Simulation a = NewSim(11UL);
            Simulation b = NewSim(11UL);
            a.Step(2000);
            b.Step(2000);
            List<Signal> drained = new List<Signal>();
            a.Signals.Drain(drained);
            Assert.True(drained.Count > 0);
            Assert.Equal(b.StateHash(), a.StateHash());
        }

        [Fact]
        public void PlayerView_IsCoarserThanOracleView()
        {
            Simulation sim = NewSim(3UL);
            sim.Step(900);
            ProbePlayerView player = sim.Player.Get<ProbePlayerView>();
            ProbeOracleView oracle = sim.Oracle.Get<ProbeOracleView>();
            Assert.NotNull(player);
            Assert.NotNull(oracle);
            bool anyDiffers = false;
            for (int i = 0; i < player.CellCount; i++)
            {
                Assert.Equal(0, player.GetCell(i) % 10);
                if (player.GetCell(i) != oracle.GetCell(i)) anyDiffers = true;
            }
            Assert.True(anyDiffers);
            Assert.Equal(sim.StateHash(), sim.Oracle.StateHash);
        }

        [Fact]
        public void PlayerHub_DoesNotExposeOracleViews()
        {
            Simulation sim = NewSim(3UL);
            Assert.Null(sim.Player.Get<ProbeOracleView>());
            Assert.Null(sim.Oracle.Get<ProbePlayerView>());
        }

        [Fact]
        public void Time_FollowsTheCalendar()
        {
            Simulation sim = NewSim(3UL);
            sim.Step(360);
            Assert.Equal(Season.Summer, sim.Time.Season);
            Assert.Equal(sim.Time.Tick, sim.Player.Tick);
            Assert.Equal(sim.Tick, sim.Player.Time.Tick);
        }

        [Fact]
        public void KeyedRandom_DoesNotDependOnPlayerCommands()
        {
            // 键控随机的核心性质：玩家的命令不会改变「世界」的随机序列。
            // Probe 每个 tick 选哪个格子、加多少，只由 (种子, tick) 决定，与状态和命令无关。
            // 所以：一局在格子 0 上多发了一条命令，另一局没有，则其余 15 个格子必须完全一致。
            Simulation a = NewSim(5UL);
            Simulation b = NewSim(5UL);
            b.Enqueue(new ProbeAddCommand(0, 10));
            a.Step(300);
            b.Step(300);
            ProbeOracleView oa = a.Oracle.Get<ProbeOracleView>();
            ProbeOracleView ob = b.Oracle.Get<ProbeOracleView>();
            for (int i = 1; i < ProbeSystem.CellCount; i++) Assert.Equal(oa.GetCell(i), ob.GetCell(i));
        }
    }
}
