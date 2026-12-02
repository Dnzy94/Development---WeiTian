using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Colony.Core.Kernel;
using Colony.Core.Population;
using Colony.IO;
using Xunit;

namespace Colony.Tests
{
    /// <summary>人口系统接进 Simulation：视图、逐日推进、TicksPerDay 无关、存档、回放、状态哈希、与环境系统的隔离。</summary>
    public class PopulationSystemTests
    {
        private static string Diff(int[] a, int[] b)
        {
            if (a.Length != b.Length) return "长度 " + a.Length + " vs " + b.Length;
            for (int i = 0; i < a.Length; i++)
            {
                if (a[i] != b[i]) return "第 " + i + " 项 " + a[i] + " vs " + b[i];
            }
            return null;
        }

        private static void AssertSamePopulation(Simulation expected, Simulation actual, string tag)
        {
            PopulationOracleView e = PopulationFixture.Oracle(expected);
            PopulationOracleView a = PopulationFixture.Oracle(actual);
            string diff = Diff(PopulationFixture.Flatten(e), PopulationFixture.Flatten(a));
            Assert.True(diff == null, tag + " 人口状态不同：" + diff);
            Assert.Equal(e.Digest(), a.Digest());
        }

        [Fact]
        public void Signature_NamesThePopulationSystem()
        {
            Assert.Equal("population", PopulationFixture.Alone(1UL).SystemSignature());
            Assert.Equal("climate|water|land|population", PopulationFixture.WithEnvironment(1UL, 4).SystemSignature());
        }

        [Fact]
        public void InitialState_IsExactlyWhatTheModelGeneratesForTheSeed()
        {
            for (ulong seed = 0; seed < 25; seed++)
            {
                Simulation sim = PopulationFixture.Alone(seed);
                PopulationModel direct = new PopulationModel(seed, PopulationFixture.Params());
                Assert.Equal(direct.Digest(), PopulationFixture.Oracle(sim).Digest());
                Assert.Equal(direct.PersonCount, PopulationFixture.Oracle(sim).PersonCount);
            }
        }

        [Fact]
        public void SameSeed_SameRun_SameStateHashAtEveryCheckpoint()
        {
            Simulation a = PopulationFixture.Alone(77UL);
            Simulation b = PopulationFixture.Alone(77UL);
            Assert.Equal(a.StateHash(), b.StateHash());
            for (int i = 0; i < 60; i++)
            {
                a.Step(37);
                b.Step(37);
                Assert.Equal(a.StateHash(), b.StateHash());
            }
            AssertSamePopulation(a, b, "同种子");
        }

        [Fact]
        public void DifferentSeeds_DivergeInStateHash_AndInPopulation()
        {
            Simulation a = PopulationFixture.Alone(1UL);
            Simulation b = PopulationFixture.Alone(2UL);
            Assert.True(a.StateHash() != b.StateHash());
            a.Step(200);
            b.Step(200);
            Assert.True(a.StateHash() != b.StateHash());
            Assert.True(PopulationFixture.Oracle(a).Digest() != PopulationFixture.Oracle(b).Digest());
        }

        [Fact]
        public void PopulationParticipatesInTheStateHash()
        {
            PopulationParams changed = PopulationFixture.Params();
            changed.SkillMax = changed.SkillMax - 1;
            Simulation a = PopulationFixture.Alone(5UL, 4, PopulationFixture.Params());
            Simulation b = PopulationFixture.Alone(5UL, 4, changed);
            Assert.True(a.StateHash() != b.StateHash());

            ulong before = a.StateHash();
            a.Step(4);
            Assert.True(a.StateHash() != before, "过了一个游戏日人口状态变了，状态哈希却没变");
        }

        [Fact]
        public void Age_AdvancesExactlyOneDayPerGameDay_AndWithinADayItDoesNotMove()
        {
            Simulation sim = PopulationFixture.Alone(13UL);
            PopulationOracleView o = PopulationFixture.Oracle(sim);
            int n = o.PersonCount;
            int[] start = new int[n];
            for (int id = 1; id <= n; id++) start[id - 1] = o.AgeDays(id);
            Assert.Equal(0, o.ProcessedDays);

            for (int tick = 1; tick <= 4 * 400; tick++)
            {
                sim.Step();
                int days = (tick + 3) / 4;
                Assert.Equal(days, o.ProcessedDays);
                if (tick % 53 == 0 || tick <= 12)
                {
                    for (int id = 1; id <= n; id++) Assert.Equal(start[id - 1] + days, o.AgeDays(id));
                }
            }
        }

        [Theory]
        [InlineData(1)]
        [InlineData(2)]
        [InlineData(3)]
        [InlineData(8)]
        public void PopulationAtDayLevel_IsIndependentOfTicksPerDay(int ticksPerDay)
        {
            Simulation reference = PopulationFixture.Alone(21UL, 4, PopulationFixture.Params());
            Simulation other = PopulationFixture.Alone(21UL, ticksPerDay, PopulationFixture.Params());
            int[] days = new int[] { 0, 1, 2, 30, 360, 731 };
            int done = 0;
            for (int i = 0; i < days.Length; i++)
            {
                reference.Step((days[i] - done) * 4);
                other.Step((days[i] - done) * ticksPerDay);
                done = days[i];
                Assert.Equal(days[i], PopulationFixture.Oracle(reference).ProcessedDays);
                Assert.Equal(days[i], PopulationFixture.Oracle(other).ProcessedDays);
                AssertSamePopulation(reference, other, "第 " + days[i] + " 个游戏日 TicksPerDay=" + ticksPerDay);
            }
        }

        [Fact]
        public void VitalsStayInBounds_AndIdsStable_OverManyYearsOfSimulation()
        {
            Simulation sim = PopulationFixture.Alone(3UL);
            PopulationOracleView o = PopulationFixture.Oracle(sim);
            int n = o.PersonCount;
            int households = o.HouseholdCount;
            int[] house = new int[n];
            for (int id = 1; id <= n; id++) house[id - 1] = o.HouseholdOf(id);
            for (int year = 0; year < 5; year++)
            {
                sim.Step(4 * 360);
                Assert.Equal(n, o.PersonCount);
                Assert.Equal(households, o.HouseholdCount);
                for (int id = 1; id <= n; id++)
                {
                    Assert.InRange(o.Health(id), 0, PopulationModel.MaxVital);
                    Assert.InRange(o.Stamina(id), 0, PopulationModel.MaxVital);
                    Assert.Equal(house[id - 1], o.HouseholdOf(id));
                    Assert.True(o.IsAlive(id));
                }
            }
        }

        [Fact]
        public void PlayerView_ExposesOnlyCoarsePopulationInformation()
        {
            Simulation sim = PopulationFixture.Alone(13UL);
            sim.Step(100);
            PopulationPlayerView player = PopulationFixture.Player(sim);
            PopulationOracleView oracle = PopulationFixture.Oracle(sim);
            Assert.NotNull(player);
            Assert.Equal(oracle.AliveCount, player.TotalPopulation);
            Assert.Equal(oracle.HouseholdCount, player.HouseholdCount);
            for (int h = 1; h <= oracle.HouseholdCount; h++) Assert.Equal(oracle.HouseholdMemberCount(h), player.HouseholdSize(h));

            // 公开成员恰好是这三个：没有任何年龄、健康、体力、技能、工作、人 ID 或摘要
            List<string> names = new List<string>();
            foreach (MemberInfo member in typeof(PopulationPlayerView).GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            {
                if (member.MemberType == MemberTypes.Constructor) continue;
                names.Add(member.Name);
            }
            names.Sort(StringComparer.Ordinal);
            string[] allowed = new string[] { "HouseholdCount", "HouseholdSize", "TotalPopulation", "get_HouseholdCount", "get_TotalPopulation" };
            Array.Sort(allowed, StringComparer.Ordinal);
            Assert.Equal(allowed, names.ToArray());
        }

        [Fact]
        public void PlayerAndOracleViews_AreSeparate()
        {
            Simulation sim = PopulationFixture.Alone(13UL);
            Assert.NotNull(sim.Player.Get<PopulationPlayerView>());
            Assert.NotNull(sim.Oracle.Get<PopulationOracleView>());
            Assert.Null(sim.Player.Get<PopulationOracleView>());
            Assert.Null(sim.Oracle.Get<PopulationPlayerView>());
        }

        [Fact]
        public void PopulationSourcesNeverReadViewsOrEnvironment()
        {
            string dir = RepoPaths.Combine("src", "Colony.Core", "Population");
            string[] banned = new string[]
            {
                ".Get<", "OracleView>", "PlayerView>", "ClimateSystem", "WaterSystem", "LandSystem",
                "ClimateModel", "WaterModel", "LandModel", "TerrainData", "Colony.Core.World"
            };
            int checkedFiles = 0;
            foreach (string path in Directory.GetFiles(dir, "*.cs", SearchOption.TopDirectoryOnly))
            {
                checkedFiles++;
                string[] lines = File.ReadAllLines(path);
                for (int i = 0; i < lines.Length; i++)
                {
                    string t = lines[i].TrimStart();
                    if (t.StartsWith("//", StringComparison.Ordinal)) continue;
                    for (int b = 0; b < banned.Length; b++)
                    {
                        if (lines[i].Contains(banned[b]))
                            Assert.True(false, Path.GetFileName(path) + ":" + (i + 1) + " 人口逻辑不得读取视图或环境系统（" + banned[b] + "）");
                    }
                }
            }
            Assert.Equal(5, checkedFiles); // K1 起多了 KinshipModel.cs，K2 起多了 FamilyGenerator.cs（同样不得读取视图或环境）
        }

        [Fact]
        public void PopulationDoesNotChangeTheEnvironment_AndTheEnvironmentDoesNotChangeThePopulation()
        {
            Chain environmentOnly = Chain.Create(13UL);
            Simulation together = PopulationFixture.WithEnvironment(13UL, 4);
            Simulation populationOnly = PopulationFixture.Alone(13UL);
            int[] checkpoints = new int[] { 1, 500, 4000, 9000 };
            int done = 0;
            for (int i = 0; i < checkpoints.Length; i++)
            {
                int ticks = checkpoints[i] - done;
                environmentOnly.Sim.Step(ticks);
                together.Step(ticks);
                populationOnly.Step(ticks);
                done = checkpoints[i];
                Assert.Equal(environmentOnly.L.Digest(), together.Oracle.Get<Colony.Core.World.LandOracleView>().Digest());
                Assert.Equal(environmentOnly.W.WetCells, together.Oracle.Get<Colony.Core.World.WaterOracleView>().WetCells);
                AssertSamePopulation(populationOnly, together, "tick " + checkpoints[i]);
            }
        }

        [Fact]
        public void SaveLoadContinue_EqualsUninterruptedExecution_AtManySaveTicks()
        {
            int[] saveTicks = new int[] { 0, 1, 2, 3, 4, 5, 1001, 1002, 1440, 2879, 5000 };
            for (int s = 0; s < saveTicks.Length; s++)
            {
                Simulation original = PopulationFixture.Alone(13UL);
                original.Step(saveTicks[s]);
                byte[] bytes = SaveBytes.Save(original);

                Simulation restored = PopulationFixture.Alone(13UL);
                SaveBytes.Load(restored, bytes);
                Assert.Equal(original.StateHash(), restored.StateHash());
                AssertSamePopulation(original, restored, "刚读档 tick " + saveTicks[s]);
                Assert.Equal(bytes, SaveBytes.Save(restored));

                for (int i = 0; i < 40; i++)
                {
                    original.Step(7);
                    restored.Step(7);
                    Assert.True(original.StateHash() == restored.StateHash(), "存档 tick " + saveTicks[s] + " 读档后第 " + (i + 1) + " 步状态哈希不同");
                }
                AssertSamePopulation(original, restored, "读档继续之后 tick " + saveTicks[s]);
                Assert.Equal(SaveBytes.Save(original), SaveBytes.Save(restored));
            }
        }

        [Fact]
        public void SaveLoadContinue_WorksInTheFullEnvironmentChain_AndWithADifferentTicksPerDay()
        {
            int[] tpds = new int[] { 4, 1 };
            for (int t = 0; t < tpds.Length; t++)
            {
                Simulation original = PopulationFixture.WithEnvironment(13UL, tpds[t]);
                original.Step(3000);
                byte[] bytes = SaveBytes.Save(original);
                Simulation restored = PopulationFixture.WithEnvironment(13UL, tpds[t]);
                SaveBytes.Load(restored, bytes);
                Assert.Equal(original.StateHash(), restored.StateHash());
                original.Step(2500);
                restored.Step(2500);
                Assert.Equal(original.StateHash(), restored.StateHash());
                AssertSamePopulation(original, restored, "整条链 TicksPerDay=" + tpds[t]);
                Assert.Equal(SaveBytes.Save(original), SaveBytes.Save(restored));
            }
        }

        [Fact]
        public void ChainedResumes_MatchUninterruptedExecution()
        {
            Simulation uninterrupted = PopulationFixture.Alone(8UL);
            uninterrupted.Step(5000);
            Simulation current = PopulationFixture.Alone(8UL);
            current.Step(1000);
            for (int i = 0; i < 8; i++)
            {
                byte[] bytes = SaveBytes.Save(current);
                Simulation next = PopulationFixture.Alone(8UL);
                SaveBytes.Load(next, bytes);
                current = next;
                current.Step(500);
            }
            Assert.Equal(5000L, current.Tick);
            Assert.Equal(uninterrupted.StateHash(), current.StateHash());
            Assert.Equal(SaveBytes.Save(uninterrupted), SaveBytes.Save(current));
        }

        [Fact]
        public void Load_RejectsASaveFromDifferentPopulationParameters()
        {
            Simulation original = PopulationFixture.Alone(13UL);
            original.Step(100);
            byte[] bytes = SaveBytes.Save(original);

            PopulationParams changed = PopulationFixture.Params();
            changed.HealthMin = changed.HealthMin - 1;
            Simulation other = PopulationFixture.Alone(13UL, 4, changed);
            Assert.Throws<InvalidDataException>(() => SaveBytes.Load(other, bytes));
        }

        [Fact]
        public void Load_RejectsASaveFromADifferentSystemComposition()
        {
            Simulation populationOnly = PopulationFixture.Alone(13UL);
            populationOnly.Step(10);
            byte[] bytes = SaveBytes.Save(populationOnly);
            Simulation full = PopulationFixture.WithEnvironment(13UL, 4);
            Assert.Throws<InvalidDataException>(() => SaveBytes.Load(full, bytes));
        }

        [Fact]
        public void Load_RejectsASaveFromADifferentSeed()
        {
            Simulation a = PopulationFixture.Alone(1UL);
            a.Step(10);
            byte[] bytes = SaveBytes.Save(a);
            Simulation b = PopulationFixture.Alone(2UL);
            Assert.Throws<InvalidDataException>(() => SaveBytes.Load(b, bytes));
        }

        [Fact]
        public void Replay_ReproducesTheRunAtEveryTick()
        {
            long total = 1200;
            List<ulong> expected = new List<ulong>();
            Simulation original = PopulationFixture.Alone(13UL);
            for (long i = 0; i < total; i++)
            {
                original.Step();
                expected.Add(original.StateHash());
            }
            int index = 0;
            Simulation replayed = ReplayRunner.Replay(
                delegate { return PopulationFixture.Alone(13UL); },
                original.CommandLog,
                total,
                delegate (Simulation s)
                {
                    Assert.True(expected[index] == s.StateHash(), "回放第 " + (index + 1) + " 个 tick 状态哈希不同");
                    index++;
                });
            Assert.Equal(total, replayed.Tick);
            Assert.Equal(original.StateHash(), replayed.StateHash());
            AssertSamePopulation(original, replayed, "回放");
        }
    }
}
