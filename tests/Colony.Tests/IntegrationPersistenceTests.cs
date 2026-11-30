using System;
using System.Collections.Generic;
using Colony.Core.Kernel;
using Colony.Core.World;
using Colony.IO;
using Xunit;

namespace Colony.Tests
{
    /// <summary>S2e 集成关卡：整条链在洪水进行中存档、读档、继续，与不间断运行对照；回放整条链；跨读档链式续跑。</summary>
    public class IntegrationPersistenceTests
    {
        private static void AssertSameChain(Chain expected, Chain actual, string tag)
        {
            Assert.True(expected.Sim.Tick == actual.Sim.Tick, tag + " tick 不同");
            string diff = DayState.Diff(expected.Capture(), actual.Capture());
            Assert.True(diff == null, tag + " 链状态不同：" + diff);
        }

        /// <summary>
        /// seed 13 的第 19 年春汛（全局日 6870 到 6887 为洪水日，其后残留积水陆续退尽，6893 起无水）。tick = (全局日 - 360) * 4。
        /// 26042：处理完 6870 的一天中间（水刚漫溢，土地登记了进行中的淹水）；26064：恰在处理峰值日 6876 之前；
        /// 26065：刚处理完峰值日；26090：涨水到退水之间（6882）；26114：6888 的一天中间（同一天里既有结算又有仍在淹水的格）；
        /// 26130：6892，残留积水的最后一天；26200：洪水之后。
        /// </summary>
        [Theory]
        [InlineData(26042, true)]
        [InlineData(26064, true)]
        [InlineData(26065, true)]
        [InlineData(26090, true)]
        [InlineData(26114, true)]
        [InlineData(26130, true)]
        [InlineData(26200, false)]
        public void SaveLoadContinue_DuringTheSeriousFlood_MatchesUninterruptedExecution(int saveAtTick, bool episodeActive)
        {
            Chain original = Chain.Create(13UL);
            original.Sim.Step(saveAtTick);
            if (episodeActive)
            {
                Assert.True(original.W.WetCells > 0, "测试前提：存档时水面上应仍有水");
            }
            else
            {
                Assert.Equal(0, original.W.WetCells);
            }
            byte[] bytes = SaveBytes.Save(original.Sim);

            Chain restored = Chain.Create(13UL);
            SaveBytes.Load(restored.Sim, bytes);
            Assert.Equal(original.Sim.StateHash(), restored.Sim.StateHash());
            AssertSameChain(original, restored, "刚读档");
            // 规范性：读档后立刻再存档，字节与原存档完全相同
            Assert.Equal(bytes, SaveBytes.Save(restored.Sim));

            for (int i = 0; i < 300; i++)
            {
                original.Sim.Step();
                restored.Sim.Step();
                AssertSameChain(original, restored, "读档后第 " + (i + 1) + " 个 tick");
                if (i % 25 == 0) Assert.True(original.Sim.StateHash() == restored.Sim.StateHash(), "读档后第 " + (i + 1) + " 个 tick 状态哈希不同");
            }
            Assert.Equal(original.Sim.StateHash(), restored.Sim.StateHash());
            Assert.Equal(SaveBytes.Save(original.Sim), SaveBytes.Save(restored.Sim));
        }

        /// <summary>TicksPerDay = 1 的世界：tick = 全局日 - 359。6511 = 刚处理完 6870（首个洪水日）；6520 = 6879（退水中）；6533 = 6892（残留积水最后一天）。</summary>
        [Theory]
        [InlineData(6511)]
        [InlineData(6520)]
        [InlineData(6533)]
        public void SaveLoadContinue_WithADifferentTicksPerDay_MatchesUninterruptedExecution(int saveAtTick)
        {
            Chain original = Chain.Create(13UL, 1, FixtureData.Params());
            original.Sim.Step(saveAtTick);
            Assert.True(original.W.WetCells > 0, "测试前提：存档时水面上应仍有水");
            byte[] bytes = SaveBytes.Save(original.Sim);

            Chain restored = Chain.Create(13UL, 1, FixtureData.Params());
            SaveBytes.Load(restored.Sim, bytes);
            AssertSameChain(original, restored, "刚读档");
            for (int i = 0; i < 120; i++)
            {
                original.Sim.Step();
                restored.Sim.Step();
                AssertSameChain(original, restored, "读档后第 " + (i + 1) + " 个 tick");
            }
            Assert.Equal(original.Sim.StateHash(), restored.Sim.StateHash());
        }

        [Fact]
        public void SaveLoadContinue_RightAfterTheFirstGameDay_RebuildsTheWarmupStateAndContinues()
        {
            Chain original = Chain.Create(20261031UL);
            original.Sim.Step(1);
            byte[] bytes = SaveBytes.Save(original.Sim);
            Chain restored = Chain.Create(20261031UL);
            SaveBytes.Load(restored.Sim, bytes);
            AssertSameChain(original, restored, "刚读档");
            for (int i = 0; i < 1500; i++)
            {
                original.Sim.Step();
                restored.Sim.Step();
            }
            AssertSameChain(original, restored, "继续 1500 个 tick 之后");
            Assert.Equal(original.Sim.StateHash(), restored.Sim.StateHash());
        }

        [Fact]
        public void ChainedResumes_SaveLoadSixTimesAcrossTheFlood_MatchUninterruptedExecution()
        {
            int total = 26600;
            Chain uninterrupted = Chain.Create(13UL);
            uninterrupted.Sim.Step(total);

            Chain current = Chain.Create(13UL);
            current.Sim.Step(26000);
            for (int resume = 0; resume < 6; resume++)
            {
                byte[] bytes = SaveBytes.Save(current.Sim);
                Chain next = Chain.Create(13UL);
                SaveBytes.Load(next.Sim, bytes);
                current = next;
                current.Sim.Step(100);
            }
            Assert.Equal((long)total, current.Sim.Tick);
            AssertSameChain(uninterrupted, current, "六次读档续跑之后");
            Assert.Equal(uninterrupted.Sim.StateHash(), current.Sim.StateHash());
            Assert.Equal(SaveBytes.Save(uninterrupted.Sim), SaveBytes.Save(current.Sim));
        }

        [Fact]
        public void Load_RejectsASaveWhoseSystemCompositionDiffersFromTheChain()
        {
            Chain full = Chain.Create(5UL);
            full.Sim.Step(10);
            byte[] bytes = SaveBytes.Save(full.Sim);

            // 只有气候与水的世界（没有土地）不能读取三系统存档
            ParamFiles files = FixtureData.Params();
            TerrainData terrain = TerrainGen.Generate(5UL, files.ToWorldParams());
            ClimateSystem climate = new ClimateSystem(files.ToClimateParams());
            WaterSystem water = new WaterSystem(files.ToWaterParams(), terrain, climate);
            List<ISystem> two = new List<ISystem>();
            two.Add(climate);
            two.Add(water);
            Simulation partial = new Simulation(new SimConfig(), 5UL, two, new CommandRegistry());
            Assert.Throws<System.IO.InvalidDataException>(() => SaveBytes.Load(partial, bytes));
        }

        [Theory]
        [InlineData("20261031", 14400)]
        [InlineData("13", 28800)]
        public void Replay_OfTheIntegratedChain_ReproducesTheFinalStateHashAndSaveBytes(string seedText, int ticks)
        {
            ulong seed = ulong.Parse(seedText, System.Globalization.CultureInfo.InvariantCulture);
            Chain original = Chain.Create(seed);
            original.Sim.Step(ticks);

            Simulation replayed = ReplayRunner.Replay(() => Chain.Create(seed).Sim, original.Sim.CommandLog, ticks, null);
            Assert.Equal(original.Sim.StateHash(), replayed.StateHash());
            string diff = DayState.Diff(original.Capture(), Probe.Capture(replayed));
            Assert.True(diff == null, "回放的链状态不同：" + diff);
            Assert.Equal(SaveBytes.Save(original.Sim), SaveBytes.Save(replayed));
        }
    }
}
