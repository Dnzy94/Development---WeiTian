using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Colony.Core.Health;
using Colony.Core.Kernel;
using Colony.Core.Needs;
using Colony.Core.Population;
using Colony.Core.World;
using Colony.IO;
using Xunit;

namespace Colony.Tests
{
    /// <summary>健康与疾病系统接进完整链路：顺序、真实环境因果、TicksPerDay 无关、视图、存档、回放、与既有系统的隔离。</summary>
    public class HealthSystemTests
    {
        private static void AssertSame(Simulation expected, Simulation actual, string tag)
        {
            string diff = NeedsFixture.Diff(HealthFixture.Flatten(expected), HealthFixture.Flatten(actual));
            Assert.True(diff == null, tag + " 健康状态不同：" + diff);
            Assert.Equal(HealthFixture.Oracle(expected).Digest(), HealthFixture.Oracle(actual).Digest());
            Assert.Equal(NeedsFixture.Oracle(expected).Digest(), NeedsFixture.Oracle(actual).Digest());
            Assert.Equal(PopulationFixture.Oracle(expected).Digest(), PopulationFixture.Oracle(actual).Digest());
        }

        [Fact]
        public void Signature_NamesTheSixSystemsInOrder()
        {
            Assert.Equal("climate|water|land|population|needs|health", HealthFixture.Build(1UL, 4, HealthFixture.Params()).SystemSignature());
        }

        [Fact]
        public void Attach_RejectsHealthPlacedBeforeItsInputs()
        {
            ParamFiles files = FixtureData.Params();
            TerrainData terrain = TerrainGen.Generate(1UL, files.ToWorldParams());
            ClimateSystem climate = new ClimateSystem(files.ToClimateParams());
            WaterSystem water = new WaterSystem(files.ToWaterParams(), terrain, climate);
            PopulationSystem pop = new PopulationSystem(PopulationFixture.Params());
            NeedsSystem needs = new NeedsSystem(NeedsFixture.Params(), climate, pop);
            HealthSystem health = new HealthSystem(HealthFixture.Params(), climate, water, pop, needs);
            List<ISystem> systems = new List<ISystem>();
            systems.Add(climate);
            systems.Add(water);
            systems.Add(pop);
            systems.Add(health);
            systems.Add(needs);
            Assert.Throws<InvalidOperationException>(() => new Simulation(new SimConfig(), 1UL, systems, new CommandRegistry()));
        }

        [Fact]
        public void BeforeTheFirstDay_NobodyIsSick_AndTheFirstTickProcessesDayOne()
        {
            Simulation sim = HealthFixture.Build(13UL, 4, HealthFixture.Harsh());
            HealthOracleView h = HealthFixture.Oracle(sim);
            Assert.Equal(0, h.ProcessedDays);
            Assert.Equal(0, h.SickCount);
            sim.Step();
            Assert.Equal(1, h.ProcessedDays);
            sim.Step(3);
            Assert.Equal(1, h.ProcessedDays);
            sim.Step();
            Assert.Equal(2, h.ProcessedDays);
        }

        /// <summary>
        /// 真实的气候与水驱动健康系统：把三类有环境条件的病设成「条件成立就必然发病」，其余风险置零，
        /// 然后逐日用气候与水的 Oracle 视图独立判断条件，核对发病与条件完全一致。
        /// seed 13 在全局日 6870 到 6887 有春汛（TicksPerDay = 1 时是游戏日 6510 到 6527，水温 4 到 9 摄氏度，所以洪水与寒冷条件同时成立）。
        /// 湿地病需要同时暖（15 摄氏度以上）与有积水；这一段春汛不暖，所以这里只核对「条件不成立就没有发病、成立就必然发病」，
        /// 不要求出现过病例；湿地病的正反两面由模型层测试用人工环境精确覆盖。
        /// </summary>
        [Fact]
        public void RealFloodsAndRealCold_DriveOnsetExactlyWhereTheirConditionsHold()
        {
            HealthParams p = HealthFixture.NoRisk();
            p.IntestinalFloodRisk10k = 10000;
            p.ColdRisk10kPer01C = 10000;
            p.FuelSupplyPermille = 0;
            p.WetRisk10kPerCell = 10000;
            p.WetRisk10kCap = 10000;
            Simulation sim = HealthFixture.Build(13UL, 1, p);
            ClimateOracleView climate = sim.Oracle.Get<ClimateOracleView>();
            WaterOracleView water = sim.Oracle.Get<WaterOracleView>();
            HealthOracleView health = HealthFixture.Oracle(sim);
            PopulationOracleView pop = PopulationFixture.Oracle(sim);
            NeedsParams np = NeedsFixture.Params();
            int people = pop.PersonCount;
            int[] diseases = new int[] { HealthModel.Intestinal, HealthModel.Respiratory, HealthModel.Wetland };
            int[] onsets = new int[3];
            int[] conditionDays = new int[3];
            int[,] before = new int[people, 3];

            for (int tick = 0; tick < 6540; tick++)
            {
                for (int id = 1; id <= people; id++)
                {
                    for (int k = 0; k < 3; k++) before[id - 1, k] = health.Severity(id, diseases[k]);
                }
                sim.Step();
                int globalDay = 360 + health.ProcessedDays - 1;
                DayWeather weather = climate.Weather(globalDay);
                bool[] condition = new bool[3];
                condition[0] = water.ExtentCells > 0;
                condition[1] = weather.Temperature01C < np.ColdThreshold01C;
                condition[2] = weather.Temperature01C >= p.WetlandWarmThreshold01C && water.WetCells > 0;
                for (int k = 0; k < 3; k++)
                {
                    if (condition[k]) conditionDays[k]++;
                    for (int id = 1; id <= people; id++)
                    {
                        int after = health.Severity(id, diseases[k]);
                        bool onset = before[id - 1, k] == 0 && after > 0;
                        if (onset) onsets[k]++;
                        if (!condition[k])
                            Assert.False(onset, "第 " + (tick + 1) + " 天条件不成立，病 " + diseases[k] + " 却对人 " + id + " 发病");
                        else if (before[id - 1, k] == 0)
                            Assert.True(after > 0, "第 " + (tick + 1) + " 天条件成立，病 " + diseases[k] + " 对健康的人 " + id + " 没有发病");
                    }
                }
            }
            Assert.True(conditionDays[0] > 0 && onsets[0] > 0, "测试前提：应出现过洪水日与肠道病");
            Assert.True(conditionDays[1] > 0 && onsets[1] > 0, "测试前提：应出现过寒冷日与呼吸道病");
            Assert.True(conditionDays[1] < 6540 && conditionDays[0] < conditionDays[1], "寒冷应只占一部分天数，洪水日更少");
        }

        [Theory]
        [InlineData(1)]
        [InlineData(3)]
        [InlineData(8)]
        public void HealthAtDayLevel_IsIndependentOfTicksPerDay(int ticksPerDay)
        {
            Simulation reference = HealthFixture.Build(21UL, 4, HealthFixture.Harsh());
            Simulation other = HealthFixture.Build(21UL, ticksPerDay, HealthFixture.Harsh());
            int[] days = new int[] { 0, 1, 2, 30, 200, 400 };
            int done = 0;
            for (int i = 0; i < days.Length; i++)
            {
                reference.Step((days[i] - done) * 4);
                other.Step((days[i] - done) * ticksPerDay);
                done = days[i];
                Assert.Equal(days[i], HealthFixture.Oracle(other).ProcessedDays);
                AssertSame(reference, other, "第 " + days[i] + " 个游戏日 TicksPerDay=" + ticksPerDay);
            }
            Assert.True(HealthFixture.Oracle(reference).SickCount > 0, "测试前提：Harsh 世界应有病人");
        }

        [Fact]
        public void SameSeedSameRun_DifferentSeedsDiverge()
        {
            Simulation a = HealthFixture.Build(77UL, 4, HealthFixture.Harsh());
            Simulation b = HealthFixture.Build(77UL, 4, HealthFixture.Harsh());
            Simulation c = HealthFixture.Build(78UL, 4, HealthFixture.Harsh());
            for (int i = 0; i < 15; i++)
            {
                a.Step(131);
                b.Step(131);
                c.Step(131);
                Assert.Equal(a.StateHash(), b.StateHash());
                Assert.True(a.StateHash() != c.StateHash());
            }
            AssertSame(a, b, "同种子");
            Assert.True(HealthFixture.Oracle(a).Digest() != HealthFixture.Oracle(c).Digest());
        }

        [Fact]
        public void HealthStateParticipatesInTheStateHash()
        {
            Simulation a = HealthFixture.Build(5UL, 4, HealthFixture.Harsh());
            Simulation b = HealthFixture.Build(5UL, 4, HealthFixture.Params());
            Assert.True(a.StateHash() != b.StateHash());
            a.Step(4 * 100);
            ulong hash = a.StateHash();
            ulong digest = HealthFixture.Oracle(a).Digest();
            Assert.True(HealthFixture.Oracle(a).SickCount > 0);
            a.Step(4 * 5);
            Assert.True(a.StateHash() != hash);
            Assert.True(HealthFixture.Oracle(a).Digest() != digest);
        }

        [Fact]
        public void HealthDoesNotChangeEnvironmentNeedsAgesOrHouseholds_ButDoesChangeHealthValues()
        {
            Simulation withHealth = HealthFixture.Build(13UL, 4, HealthFixture.Harsh());
            Simulation withoutHealth = NeedsFixture.Build(13UL, 4);
            int[] checkpoints = new int[] { 1, 800, 4000 };
            int done = 0;
            bool healthDiffers = false;
            for (int i = 0; i < checkpoints.Length; i++)
            {
                withHealth.Step(checkpoints[i] - done);
                withoutHealth.Step(checkpoints[i] - done);
                done = checkpoints[i];
                Assert.Equal(withoutHealth.Oracle.Get<LandOracleView>().Digest(), withHealth.Oracle.Get<LandOracleView>().Digest());
                Assert.Equal(withoutHealth.Oracle.Get<WaterOracleView>().WetCells, withHealth.Oracle.Get<WaterOracleView>().WetCells);
                Assert.Equal(NeedsFixture.Oracle(withoutHealth).Digest(), NeedsFixture.Oracle(withHealth).Digest());
                PopulationOracleView a = PopulationFixture.Oracle(withHealth);
                PopulationOracleView b = PopulationFixture.Oracle(withoutHealth);
                Assert.Equal(b.PersonCount, a.PersonCount);
                for (int id = 1; id <= a.PersonCount; id++)
                {
                    Assert.Equal(b.AgeDays(id), a.AgeDays(id));
                    Assert.Equal(b.HouseholdOf(id), a.HouseholdOf(id));
                    Assert.Equal(b.Stamina(id), a.Stamina(id));
                    Assert.True(a.IsAlive(id));
                    Assert.InRange(a.Health(id), 0, 1000);
                    if (a.Health(id) != b.Health(id)) healthDiffers = true;
                }
            }
            Assert.True(healthDiffers, "测试前提：有病的世界里健康值应当与没有健康系统的世界不同");
        }

        [Fact]
        public void HouseholdCouplingHolds_OnTheRealChain_EveryMonth()
        {
            Simulation sim = HealthFixture.Build(13UL, 4, HealthFixture.Harsh());
            HealthOracleView h = HealthFixture.Oracle(sim);
            NeedsOracleView n = NeedsFixture.Oracle(sim);
            PopulationOracleView p = PopulationFixture.Oracle(sim);
            bool sawIncapacitation = false;
            for (int month = 0; month < 18; month++)
            {
                sim.Step(4 * 30);
                for (int hh = 1; hh <= p.HouseholdCount; hh++)
                {
                    Assert.True(h.EffectiveLoadPermille(hh) >= n.LoadPermille(hh));
                    Assert.True(h.EffectiveFood(hh) >= n.Food(hh));
                    Assert.True(h.EffectiveWater(hh) >= n.Water(hh));
                    Assert.Equal(1000 + h.HouseholdSick(hh) * HealthFixture.Harsh().SickPressurePermillePerSick, h.NeedPressurePermille(hh));
                    if (h.HouseholdIncapacitatedWorkers(hh) > 0) sawIncapacitation = true;
                }
            }
            Assert.True(sawIncapacitation, "测试前提：Harsh 世界里应有劳动者因病丧失劳动能力");
        }

        [Fact]
        public void PlayerView_ExposesOnlyCoarseCounts_AndTheViewsAreSeparate()
        {
            Type type = typeof(HealthPlayerView);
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
            Assert.Equal(new string[] { "HouseholdSick", "IncapacitatedCount", "SickCount" }, exposed.ToArray());

            Simulation sim = HealthFixture.Build(13UL, 4, HealthFixture.Harsh());
            Assert.NotNull(sim.Player.Get<HealthPlayerView>());
            Assert.NotNull(sim.Oracle.Get<HealthOracleView>());
            Assert.Null(sim.Player.Get<HealthOracleView>());
            Assert.Null(sim.Oracle.Get<HealthPlayerView>());
            sim.Step(4 * 120);
            HealthPlayerView player = HealthFixture.Player(sim);
            HealthOracleView oracle = HealthFixture.Oracle(sim);
            Assert.True(oracle.SickCount > 0);
            Assert.Equal(oracle.SickCount, player.SickCount);
            Assert.Equal(oracle.IncapacitatedCount, player.IncapacitatedCount);
            for (int hh = 1; hh <= PopulationFixture.Oracle(sim).HouseholdCount; hh++) Assert.Equal(oracle.HouseholdSick(hh), player.HouseholdSick(hh));
        }

        [Fact]
        public void HealthSourcesNeverReadViews_NorLandNorTheEnvironmentFromTheModel()
        {
            string dir = RepoPaths.Combine("src", "Colony.Core", "Health");
            string[] bannedEverywhere = new string[] { ".Get<", "OracleView>", "PlayerView>", "LandSystem", "LandModel", "TerrainData" };
            string[] bannedInModelAndParams = new string[] { "ClimateSystem", "WaterSystem", "ClimateModel", "WaterModel", "Colony.Core.World" };
            int checkedFiles = 0;
            foreach (string path in Directory.GetFiles(dir, "*.cs", SearchOption.TopDirectoryOnly))
            {
                checkedFiles++;
                string name = Path.GetFileName(path);
                string[] lines = File.ReadAllLines(path);
                for (int i = 0; i < lines.Length; i++)
                {
                    if (lines[i].TrimStart().StartsWith("//", StringComparison.Ordinal)) continue;
                    for (int b = 0; b < bannedEverywhere.Length; b++)
                    {
                        if (lines[i].Contains(bannedEverywhere[b])) Assert.True(false, name + ":" + (i + 1) + " 健康逻辑不得读取视图或土地（" + bannedEverywhere[b] + "）");
                    }
                    if (name == "HealthSystem.cs") continue;
                    for (int b = 0; b < bannedInModelAndParams.Length; b++)
                    {
                        if (lines[i].Contains(bannedInModelAndParams[b])) Assert.True(false, name + ":" + (i + 1) + " 模型只接收环境输入，不得接触气候与水系统（" + bannedInModelAndParams[b] + "）");
                    }
                }
            }
            Assert.Equal(3, checkedFiles);
        }

        [Fact]
        public void SaveLoadContinue_EqualsUninterruptedExecution_WithActiveDisease()
        {
            int[] saveTicks = new int[] { 0, 1, 3, 4, 1001, 1002, 2879, 5000 };
            for (int s = 0; s < saveTicks.Length; s++)
            {
                Simulation original = HealthFixture.Build(13UL, 4, HealthFixture.Harsh());
                original.Step(saveTicks[s]);
                byte[] bytes = SaveBytes.Save(original);
                Simulation restored = HealthFixture.Build(13UL, 4, HealthFixture.Harsh());
                SaveBytes.Load(restored, bytes);
                Assert.Equal(original.StateHash(), restored.StateHash());
                AssertSame(original, restored, "刚读档 tick " + saveTicks[s]);
                Assert.Equal(bytes, SaveBytes.Save(restored));
                for (int i = 0; i < 25; i++)
                {
                    original.Step(13);
                    restored.Step(13);
                    Assert.True(original.StateHash() == restored.StateHash(), "存档 tick " + saveTicks[s] + " 读档后第 " + (i + 1) + " 步状态哈希不同");
                }
                AssertSame(original, restored, "读档继续之后 tick " + saveTicks[s]);
                Assert.Equal(SaveBytes.Save(original), SaveBytes.Save(restored));
            }
        }

        [Fact]
        public void SaveLoadContinue_WithADifferentTicksPerDay_AndChainedResumes()
        {
            Simulation original = HealthFixture.Build(13UL, 1, HealthFixture.Harsh());
            original.Step(900);
            byte[] bytes = SaveBytes.Save(original);
            Simulation restored = HealthFixture.Build(13UL, 1, HealthFixture.Harsh());
            SaveBytes.Load(restored, bytes);
            original.Step(700);
            restored.Step(700);
            Assert.Equal(original.StateHash(), restored.StateHash());
            AssertSame(original, restored, "TicksPerDay=1");

            Simulation uninterrupted = HealthFixture.Build(8UL, 4, HealthFixture.Harsh());
            uninterrupted.Step(4000);
            Simulation current = HealthFixture.Build(8UL, 4, HealthFixture.Harsh());
            current.Step(500);
            for (int i = 0; i < 7; i++)
            {
                byte[] saved = SaveBytes.Save(current);
                Simulation next = HealthFixture.Build(8UL, 4, HealthFixture.Harsh());
                SaveBytes.Load(next, saved);
                current = next;
                current.Step(500);
            }
            Assert.Equal(4000L, current.Tick);
            Assert.Equal(uninterrupted.StateHash(), current.StateHash());
            Assert.Equal(SaveBytes.Save(uninterrupted), SaveBytes.Save(current));
            Assert.True(HealthFixture.Oracle(current).SickCount > 0);
        }

        [Fact]
        public void Load_RejectsDifferentHealthParameters_AndDifferentSystemComposition()
        {
            Simulation original = HealthFixture.Build(13UL, 4, HealthFixture.Harsh());
            original.Step(100);
            byte[] bytes = SaveBytes.Save(original);

            HealthParams changed = HealthFixture.Harsh();
            changed.RegenPerDay = changed.RegenPerDay + 1;
            Simulation other = HealthFixture.Build(13UL, 4, changed);
            Assert.Throws<InvalidDataException>(() => SaveBytes.Load(other, bytes));

            Simulation withoutHealth = NeedsFixture.Build(13UL, 4);
            Assert.Throws<InvalidDataException>(() => SaveBytes.Load(withoutHealth, bytes));
        }

        [Fact]
        public void Replay_ReproducesTheRunAtEveryTick()
        {
            long total = 1000;
            List<ulong> expected = new List<ulong>();
            Simulation original = HealthFixture.Build(13UL, 4, HealthFixture.Harsh());
            for (long i = 0; i < total; i++)
            {
                original.Step();
                expected.Add(original.StateHash());
            }
            int index = 0;
            Simulation replayed = ReplayRunner.Replay(
                delegate { return HealthFixture.Build(13UL, 4, HealthFixture.Harsh()); },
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

        [Fact]
        public void DefaultParameters_ThreeYearsOnTheFullChain_StayBoundedAndStable()
        {
            Simulation sim = HealthFixture.Build(20261031UL, 4, HealthFixture.Params());
            PopulationOracleView pop = PopulationFixture.Oracle(sim);
            HealthOracleView health = HealthFixture.Oracle(sim);
            int people = pop.PersonCount;
            int households = pop.HouseholdCount;
            for (int month = 0; month < 36; month++)
            {
                sim.Step(4 * 30);
                Assert.Equal(people, pop.PersonCount);
                Assert.Equal(households, pop.HouseholdCount);
                Assert.InRange(health.SickCount, 0, people);
                Assert.InRange(health.IncapacitatedCount, 0, health.SickCount);
                for (int id = 1; id <= people; id++)
                {
                    Assert.InRange(pop.Health(id), 0, 1000);
                    for (int d = 0; d < HealthParams.DiseaseCount; d++) Assert.InRange(health.Severity(id, d), 0, HealthParams.MaxSeverity);
                }
            }
            Assert.Equal(36 * 30, health.ProcessedDays);
        }
    }
}
