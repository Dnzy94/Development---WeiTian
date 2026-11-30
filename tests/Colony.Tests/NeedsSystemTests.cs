using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Colony.Core.Kernel;
using Colony.Core.Needs;
using Colony.Core.Population;
using Colony.Core.World;
using Colony.IO;
using Xunit;

namespace Colony.Tests
{
    /// <summary>需求系统接进 Simulation：顺序、日对齐、TicksPerDay 无关、视图、存档、回放、与既有系统的隔离。</summary>
    public class NeedsSystemTests
    {
        private static void AssertSame(Simulation expected, Simulation actual, string tag)
        {
            string diff = NeedsFixture.Diff(NeedsFixture.Flatten(expected), NeedsFixture.Flatten(actual));
            Assert.True(diff == null, tag + " 需求状态不同：" + diff);
            Assert.Equal(NeedsFixture.Oracle(expected).Digest(), NeedsFixture.Oracle(actual).Digest());
            Assert.Equal(PopulationFixture.Oracle(expected).Digest(), PopulationFixture.Oracle(actual).Digest());
        }

        [Fact]
        public void Signature_NamesTheFiveSystemsInOrder()
        {
            Assert.Equal("climate|water|land|population|needs", NeedsFixture.Build(1UL, 4).SystemSignature());
        }

        [Fact]
        public void Attach_RejectsNeedsPlacedBeforeItsInputs()
        {
            ParamFiles files = FixtureData.Params();
            ClimateSystem climate = new ClimateSystem(files.ToClimateParams());
            PopulationSystem pop = new PopulationSystem(PopulationFixture.Params());
            NeedsSystem needs = new NeedsSystem(NeedsFixture.Params(), climate, pop);
            List<ISystem> systems = new List<ISystem>();
            systems.Add(climate);
            systems.Add(needs);
            systems.Add(pop);
            Assert.Throws<InvalidOperationException>(() => new Simulation(new SimConfig(), 1UL, systems, new CommandRegistry()));
        }

        [Fact]
        public void BeforeTheFirstDay_NothingIsProcessed_AndTheFirstTickProcessesDayOne()
        {
            Simulation sim = NeedsFixture.Build(13UL, 4);
            NeedsOracleView n = NeedsFixture.Oracle(sim);
            Assert.Equal(0, n.ProcessedDays);
            Assert.Equal(0L, n.TotalFood);
            sim.Step();
            Assert.Equal(1, n.ProcessedDays);
            Assert.True(n.TotalFood > 0);
            sim.Step(3);
            Assert.Equal(1, n.ProcessedDays);
            sim.Step();
            Assert.Equal(2, n.ProcessedDays);
        }

        [Fact]
        public void EachProcessedDay_UsesThatDaysTemperature_AndThePopulationOfThatDay()
        {
            Simulation sim = NeedsFixture.Build(13UL, 4);
            NeedsOracleView n = NeedsFixture.Oracle(sim);
            ClimateOracleView c = sim.Oracle.Get<ClimateOracleView>();
            PopulationOracleView p = PopulationFixture.Oracle(sim);
            NeedsParams np = NeedsFixture.Params();
            for (int day = 1; day <= 400; day++)
            {
                sim.Step(4);
                Assert.Equal(day, n.ProcessedDays);
                Assert.Equal(day, p.ProcessedDays);
                int globalDay = 360 + day - 1;
                Assert.Equal(c.Weather(globalDay).Temperature01C, n.Temperature01C);
                // 人口与需求在同一天对齐：每个人的年龄段与当天年龄一致
                if (day % 37 == 1 || day > 395)
                {
                    long food = 0;
                    for (int id = 1; id <= p.PersonCount; id++)
                    {
                        int years = p.AgeDays(id) / 360;
                        food += years < np.ChildMaxYears ? np.FoodChild : (years >= np.ElderlyMinYears ? np.FoodElderly : np.FoodWorker);
                    }
                    Assert.Equal(food, n.TotalFood);
                }
            }
        }

        [Theory]
        [InlineData(1)]
        [InlineData(3)]
        [InlineData(8)]
        public void NeedsAtDayLevel_AreIndependentOfTicksPerDay(int ticksPerDay)
        {
            Simulation reference = NeedsFixture.Build(21UL, 4);
            Simulation other = NeedsFixture.Build(21UL, ticksPerDay);
            int[] days = new int[] { 0, 1, 2, 30, 200, 400 };
            int done = 0;
            for (int i = 0; i < days.Length; i++)
            {
                reference.Step((days[i] - done) * 4);
                other.Step((days[i] - done) * ticksPerDay);
                done = days[i];
                Assert.Equal(days[i], NeedsFixture.Oracle(other).ProcessedDays);
                AssertSame(reference, other, "第 " + days[i] + " 个游戏日 TicksPerDay=" + ticksPerDay);
            }
        }

        [Fact]
        public void SameSeedSameRun_AndDifferentSeedsDiverge()
        {
            Simulation a = NeedsFixture.Build(77UL, 4);
            Simulation b = NeedsFixture.Build(77UL, 4);
            Simulation c = NeedsFixture.Build(78UL, 4);
            for (int i = 0; i < 20; i++)
            {
                a.Step(97);
                b.Step(97);
                c.Step(97);
                Assert.Equal(a.StateHash(), b.StateHash());
                Assert.True(a.StateHash() != c.StateHash());
            }
            AssertSame(a, b, "同种子");
            Assert.True(NeedsFixture.Oracle(a).Digest() != NeedsFixture.Oracle(c).Digest());
        }

        [Fact]
        public void NeedsStateParticipatesInTheStateHash()
        {
            NeedsParams changed = NeedsFixture.Params();
            changed.FoodWorker = changed.FoodWorker + 1;
            Simulation a = NeedsFixture.Build(5UL, 4, PopulationFixture.Params(), NeedsFixture.Params());
            Simulation b = NeedsFixture.Build(5UL, 4, PopulationFixture.Params(), changed);
            Assert.True(a.StateHash() != b.StateHash());
            a.Step(4);
            b.Step(4);
            Assert.True(NeedsFixture.Oracle(a).Digest() != NeedsFixture.Oracle(b).Digest());

            // 同一份状态再走一天：需求摘要变了，状态哈希也变
            ulong before = a.StateHash();
            ulong digestBefore = NeedsFixture.Oracle(a).Digest();
            a.Step(4);
            Assert.True(a.StateHash() != before);
            Assert.True(NeedsFixture.Oracle(a).Digest() != digestBefore);
        }

        [Fact]
        public void NeedsDoNotChangePopulationOrEnvironment()
        {
            Simulation withNeeds = NeedsFixture.Build(13UL, 4);
            Simulation withoutNeeds = PopulationFixture.WithEnvironment(13UL, 4);
            int[] checkpoints = new int[] { 1, 700, 3000 };
            int done = 0;
            for (int i = 0; i < checkpoints.Length; i++)
            {
                withNeeds.Step(checkpoints[i] - done);
                withoutNeeds.Step(checkpoints[i] - done);
                done = checkpoints[i];
                Assert.Equal(PopulationFixture.Oracle(withoutNeeds).Digest(), PopulationFixture.Oracle(withNeeds).Digest());
                Assert.Equal(withoutNeeds.Oracle.Get<LandOracleView>().Digest(), withNeeds.Oracle.Get<LandOracleView>().Digest());
                Assert.Equal(withoutNeeds.Oracle.Get<WaterOracleView>().WetCells, withNeeds.Oracle.Get<WaterOracleView>().WetCells);
            }
        }

        [Fact]
        public void PlayerView_ExposesOnlyIntegerObservations_AndOracleStructuresStayOut()
        {
            Type type = typeof(NeedsPlayerView);
            List<string> exposed = new List<string>();
            foreach (PropertyInfo property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            {
                Assert.True(property.PropertyType == typeof(int), property.Name + " 不是 int");
                exposed.Add(property.Name);
            }
            foreach (MethodInfo method in type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            {
                if (method.IsSpecialName) continue;
                Assert.True(method.ReturnType == typeof(int), method.Name + " 的返回类型不是 int");
                exposed.Add(method.Name);
            }
            exposed.Sort(StringComparer.Ordinal);
            Assert.Equal(new string[]
            {
                "HouseholdChildren", "HouseholdElderly", "HouseholdWorkers",
                "SettlementFoodDemand", "SettlementFuelDemand", "SettlementWaterDemand"
            }, exposed.ToArray());

            Simulation sim = NeedsFixture.Build(13UL, 4);
            Assert.NotNull(sim.Player.Get<NeedsPlayerView>());
            Assert.NotNull(sim.Oracle.Get<NeedsOracleView>());
            Assert.Null(sim.Player.Get<NeedsOracleView>());
            Assert.Null(sim.Oracle.Get<NeedsPlayerView>());
        }

        [Fact]
        public void PlayerView_AgreesWithTheOracleTotals_AndHouseholdComposition()
        {
            Simulation sim = NeedsFixture.Build(13UL, 4);
            sim.Step(4 * 200);
            NeedsPlayerView player = NeedsFixture.Player(sim);
            NeedsOracleView oracle = NeedsFixture.Oracle(sim);
            PopulationOracleView pop = PopulationFixture.Oracle(sim);
            Assert.Equal((int)oracle.TotalFood, player.SettlementFoodDemand);
            Assert.Equal((int)oracle.TotalWater, player.SettlementWaterDemand);
            Assert.Equal((int)oracle.TotalFuel, player.SettlementFuelDemand);
            for (int h = 1; h <= pop.HouseholdCount; h++)
            {
                Assert.Equal(oracle.Children(h), player.HouseholdChildren(h));
                Assert.Equal(oracle.Workers(h), player.HouseholdWorkers(h));
                Assert.Equal(oracle.Elderly(h), player.HouseholdElderly(h));
            }
        }

        [Fact]
        public void NeedsSourcesNeverReadViews_OrEnvironmentBeyondTheClimateModel()
        {
            string dir = RepoPaths.Combine("src", "Colony.Core", "Needs");
            string[] banned = new string[] { ".Get<", "OracleView>", "PlayerView>", "WaterSystem", "LandSystem", "WaterModel", "LandModel", "TerrainData" };
            int checkedFiles = 0;
            foreach (string path in Directory.GetFiles(dir, "*.cs", SearchOption.TopDirectoryOnly))
            {
                checkedFiles++;
                string[] lines = File.ReadAllLines(path);
                for (int i = 0; i < lines.Length; i++)
                {
                    if (lines[i].TrimStart().StartsWith("//", StringComparison.Ordinal)) continue;
                    for (int b = 0; b < banned.Length; b++)
                    {
                        if (lines[i].Contains(banned[b])) Assert.True(false, Path.GetFileName(path) + ":" + (i + 1) + " 需求逻辑不得读取视图或水、土地（" + banned[b] + "）");
                    }
                    if (Path.GetFileName(path) != "NeedsSystem.cs" && lines[i].Contains("ClimateSystem"))
                        Assert.True(false, Path.GetFileName(path) + ":" + (i + 1) + " 只有 NeedsSystem 可以接触气候系统");
                }
            }
            Assert.Equal(3, checkedFiles);
        }

        [Fact]
        public void SaveLoadContinue_EqualsUninterruptedExecution()
        {
            int[] saveTicks = new int[] { 0, 1, 2, 4, 5, 1001, 1002, 2879, 5000 };
            for (int s = 0; s < saveTicks.Length; s++)
            {
                Simulation original = NeedsFixture.Build(13UL, 4);
                original.Step(saveTicks[s]);
                byte[] bytes = SaveBytes.Save(original);
                Simulation restored = NeedsFixture.Build(13UL, 4);
                SaveBytes.Load(restored, bytes);
                Assert.Equal(original.StateHash(), restored.StateHash());
                AssertSame(original, restored, "刚读档 tick " + saveTicks[s]);
                Assert.Equal(bytes, SaveBytes.Save(restored));
                for (int i = 0; i < 30; i++)
                {
                    original.Step(11);
                    restored.Step(11);
                    Assert.True(original.StateHash() == restored.StateHash(), "存档 tick " + saveTicks[s] + " 读档后第 " + (i + 1) + " 步状态哈希不同");
                }
                AssertSame(original, restored, "读档继续之后 tick " + saveTicks[s]);
                Assert.Equal(SaveBytes.Save(original), SaveBytes.Save(restored));
            }
        }

        [Fact]
        public void SaveLoadContinue_WithADifferentTicksPerDay_AndChainedResumes()
        {
            Simulation original = NeedsFixture.Build(13UL, 1);
            original.Step(900);
            byte[] bytes = SaveBytes.Save(original);
            Simulation restored = NeedsFixture.Build(13UL, 1);
            SaveBytes.Load(restored, bytes);
            original.Step(700);
            restored.Step(700);
            Assert.Equal(original.StateHash(), restored.StateHash());
            AssertSame(original, restored, "TicksPerDay=1");

            Simulation uninterrupted = NeedsFixture.Build(8UL, 4);
            uninterrupted.Step(4000);
            Simulation current = NeedsFixture.Build(8UL, 4);
            current.Step(500);
            for (int i = 0; i < 7; i++)
            {
                byte[] saved = SaveBytes.Save(current);
                Simulation next = NeedsFixture.Build(8UL, 4);
                SaveBytes.Load(next, saved);
                current = next;
                current.Step(500);
            }
            Assert.Equal(4000L, current.Tick);
            Assert.Equal(uninterrupted.StateHash(), current.StateHash());
            Assert.Equal(SaveBytes.Save(uninterrupted), SaveBytes.Save(current));
        }

        [Fact]
        public void Load_RejectsDifferentNeedsParameters_AndDifferentSystemComposition()
        {
            Simulation original = NeedsFixture.Build(13UL, 4);
            original.Step(100);
            byte[] bytes = SaveBytes.Save(original);

            NeedsParams changed = NeedsFixture.Params();
            changed.WaterChild = changed.WaterChild + 1;
            Simulation other = NeedsFixture.Build(13UL, 4, PopulationFixture.Params(), changed);
            Assert.Throws<InvalidDataException>(() => SaveBytes.Load(other, bytes));

            Simulation withoutNeeds = PopulationFixture.WithEnvironment(13UL, 4);
            Assert.Throws<InvalidDataException>(() => SaveBytes.Load(withoutNeeds, bytes));
        }

        [Fact]
        public void Replay_ReproducesTheRunAtEveryTick()
        {
            long total = 1000;
            List<ulong> expected = new List<ulong>();
            Simulation original = NeedsFixture.Build(13UL, 4);
            for (long i = 0; i < total; i++)
            {
                original.Step();
                expected.Add(original.StateHash());
            }
            int index = 0;
            Simulation replayed = ReplayRunner.Replay(
                delegate { return NeedsFixture.Build(13UL, 4); },
                original.CommandLog,
                total,
                delegate (Simulation s)
                {
                    Assert.True(expected[index] == s.StateHash(), "回放第 " + (index + 1) + " 个 tick 状态哈希不同");
                    index++;
                });
            Assert.Equal(original.StateHash(), replayed.StateHash());
            AssertSame(original, replayed, "回放");
        }
    }
}
