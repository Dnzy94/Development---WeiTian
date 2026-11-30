using System;
using Colony.Core.External;
using Colony.Core.Health;
using Colony.Core.Records;
using Colony.Core.Kernel;
using Colony.Core.Kernel.Diagnostics;
using Colony.Core.Lifecycle;
using Colony.Core.Outcome;
using Colony.Core.Population;
using Colony.IO;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Colony.Tests
{
    /// <summary>S10：场景、结局、批量模拟骨架。结局全部来自权威账本；观察者不改变模拟。</summary>
    public class OutcomeTests
    {
        private static string Content { get { return RepoPaths.Combine("content"); } }

        private static Scenario OneYear() { return Scenario.Standard().WithYears(1); }

        [Fact]
        public void Standard_Scenario_Validates_AndBadValuesAreRejected()
        {
            Scenario s = Scenario.Standard();
            s.Validate();
            Assert.Equal("standard", s.Id);
            Assert.Equal(10, s.Years);
            Assert.Throws<ArgumentException>(delegate { Scenario.ById("nope"); });
            Assert.Throws<ArgumentException>(delegate { s.WithYears(0).Validate(); });
            Scenario bad = Scenario.Standard();
            bad.MajorShortageDays = 0;
            Assert.Throws<ArgumentException>(delegate { bad.Validate(); });
            bad = Scenario.Standard();
            bad.ShortageBelowPermille = 1001;
            Assert.Throws<ArgumentException>(delegate { bad.Validate(); });
            bad = Scenario.Standard();
            bad.TicksPerDay = 0;
            Assert.Throws<ArgumentException>(delegate { bad.Validate(); });
        }

        [Fact]
        public void Victory_IsAPureFunctionOfInitialFinalAndExtinction()
        {
            Scenario s = Scenario.Standard();
            Assert.True(s.IsVictory(24, 24, false));
            Assert.True(s.IsVictory(24, 60, false));
            Assert.False(s.IsVictory(24, 23, false));
            Assert.False(s.IsVictory(24, 0, true));
            Assert.False(s.IsVictory(24, 40, true));
            s.VictoryPopulation = 100;
            Assert.False(s.IsVictory(24, 99, false));
            Assert.True(s.IsVictory(24, 100, false));
        }

        [Fact]
        public void ShortageCounter_CountsDaysAndCountsEachMajorStreakOnce()
        {
            ShortageCounter c = new ShortageCounter(3);
            bool[] days = { true, true, false, true, true, true, true, false, true, true, true };
            for (int i = 0; i < days.Length; i++) c.Day(days[i]);
            Assert.Equal(9, c.ShortageDays);
            Assert.Equal(2, c.MajorShortages);
            Assert.Equal(4, c.LongestStreak);
            Assert.Throws<ArgumentOutOfRangeException>(delegate { new ShortageCounter(0); });
        }

        [Fact]
        public void Factory_BuildsTheFrozenChain_FromContent()
        {
            Simulation sim = SettlementFactory.Create(Content, 5UL, 4);
            Assert.NotNull(sim.Oracle.Get<PopulationOracleView>());
            Assert.NotNull(sim.Oracle.Get<LifecycleOracleView>());
            Assert.NotNull(sim.Oracle.Get<ExternalOracleView>());
            Assert.True(sim.Oracle.Get<PopulationOracleView>().AliveCount > 0);
            sim.Step(8);
            Simulation again = SettlementFactory.Create(Content, 5UL, 4);
            again.Step(8);
            Assert.Equal(sim.StateHash(), again.StateHash());
        }

        [Fact]
        public void Observer_NeedsTheFiveOracleViews()
        {
            Simulation probe = ProbeFactory.Create(1UL, new SimConfig());
            Assert.Throws<InvalidOperationException>(delegate { new OutcomeObserver(probe, Scenario.Standard()); });
        }

        [Fact]
        public void Observer_DoesNotChangeTheSimulation()
        {
            Scenario s = OneYear();
            Simulation watched = SettlementFactory.Create(Content, 7UL, s.TicksPerDay);
            Simulation plain = SettlementFactory.Create(Content, 7UL, s.TicksPerDay);
            ScenarioRunner.Run(watched, s);
            long ticks = watched.Tick;
            plain.Step((int)ticks);
            Assert.Equal(ticks, plain.Tick);
            Assert.Equal(plain.StateHash(), watched.StateHash());
        }

        [Fact]
        public void Outcome_AgreesWithTheAuthoritativeLedgers()
        {
            Scenario s = OneYear();
            Simulation sim = SettlementFactory.Create(Content, 11UL, s.TicksPerDay);
            int initial = sim.Oracle.Get<PopulationOracleView>().AliveCount;
            SettlementOutcome o = ScenarioRunner.Run(sim, s);
            PopulationOracleView pop = sim.Oracle.Get<PopulationOracleView>();
            LifecycleOracleView life = sim.Oracle.Get<LifecycleOracleView>();
            ExternalModel ext = sim.Oracle.Get<ExternalOracleView>().Model;

            Assert.Equal("standard", o.ScenarioId);
            Assert.Equal(11UL, o.Seed);
            Assert.Equal(initial, o.InitialPopulation);
            Assert.Equal(pop.AliveCount, o.FinalPopulation);
            Assert.True(o.PeakPopulation >= o.InitialPopulation);
            Assert.True(o.PeakPopulation >= o.FinalPopulation);
            Assert.Equal(life.BirthsTotal, o.Births);
            Assert.Equal(life.DeathsTotal, o.Deaths);
            Assert.Equal(pop.HouseholdCount, o.Households);
            Assert.Equal(pop.PersonCount - (pop.NextPersonId - 1), o.FreeSlots);
            Assert.Equal(o.FreeSlots > 0, o.SlotsExhaustedDay < 0);
            Assert.Equal(ext.DepartedCount, o.MigrationOut);
            int accepted = 0;
            for (int i = 0; i < ext.ExternalCount; i++) { if (ext.ExternalStatus(i) == VisitStatus.Accepted) accepted++; }
            Assert.Equal(accepted, o.MigrationIn);
            Assert.Equal(life.FloodsProcessed, o.Floods);
            Assert.Equal(life.Outbreaks, o.Outbreaks);
            Assert.Equal(ext.MissionCount, o.Expeditions);
            Assert.Equal(ext.TradeCount, o.Trades);
            Assert.Equal(o.FinalPopulation > 0, o.Survived);
            Assert.Equal(!o.Survived, o.Extinct);
            Assert.Equal(s.IsVictory(o.InitialPopulation, o.FinalPopulation, o.Extinct), o.Victory);
            if (o.Survived)
            {
                Assert.Equal(-1, o.ExtinctionDay);
                Assert.Equal(pop.ProcessedDays, o.SurvivalDays);
            }
            Assert.True(o.ShortageDays >= 0 && o.MajorShortages <= o.ShortageDays);
            Assert.True(o.LongestShortageDays <= o.ShortageDays);
        }

        [Fact]
        public void Runner_IsDeterministic_ForTheSameSeed()
        {
            Scenario s = OneYear();
            SettlementOutcome a = ScenarioRunner.Run(Content, s, 3UL);
            SettlementOutcome b = ScenarioRunner.Run(Content, s, 3UL);
            Assert.True(a.SameAs(b), a + " != " + b);
        }

        [Fact]
        public void Batch_Aggregates_AndIsByteStable()
        {
            Scenario s = OneYear();
            BatchReport a = Batch(s, 1UL, 3UL);
            BatchReport b = Batch(s, 1UL, 3UL);
            Assert.Equal(3, a.Runs);
            Assert.Equal(a.Runs, a.Survived + a.Extinctions);
            Assert.True(a.Victories <= a.Survived);
            int width;
            int[] histogram = a.FinalPopulationHistogram(out width);
            Assert.True(width >= 1);
            int total = 0;
            for (int i = 0; i < histogram.Length; i++) total += histogram[i];
            Assert.Equal(a.Runs, total);
            Assert.Equal(a.ToText(), b.ToText());
            Assert.Equal(a.ToJson(), b.ToJson());
            Assert.Contains("\"runs\": 3", a.ToJson());
            Assert.Contains("\"final_population_histogram\"", a.ToJson());
            Assert.Equal(0, new BatchReport(s).Permille(0));
        }

        // ---------- S10 人口学仪表：只验证"不改变模拟"与"记账一致"，不断言具体数值 ----------

        private static Scenario ThreeYears() { return Scenario.Standard().WithYears(3); }

        [Fact]
        public void Instrumented_Run_ReplaysToTheSameStateHash()
        {
            Scenario s = ThreeYears();
            Simulation watched = SettlementFactory.Create(Content, 21UL, s.TicksPerDay);
            ScenarioRunner.Run(watched, s);
            Simulation replayed = ReplayRunner.Replay(
                delegate { return SettlementFactory.Create(Content, 21UL, s.TicksPerDay); },
                watched.CommandLog, watched.Tick, null);
            Assert.Equal(watched.StateHash(), replayed.StateHash());
        }

        [Fact]
        public void DeathCounters_AgreeWithTheAuthoritativeDeathLedger()
        {
            Scenario s = ThreeYears();
            for (ulong seed = 1; seed <= 3; seed++)
            {
                SettlementOutcome o = ScenarioRunner.Run(Content, s, seed);
                Assert.Equal(o.Deaths, o.DeathsTallied);
                Assert.Equal(o.DeathsTallied, Sum(o.DeathsByCause));
                Assert.Equal(o.DeathsTallied, Sum(o.DeathsByBand));
                for (int c = 0; c < o.DeathsByCause.Length; c++) Assert.True(o.DeathsCauseInChain[c] >= o.DeathsByCause[c]);
                Assert.True(o.DeathsCollapseNoDisease <= o.DeathsCollapseTermActive);
                Assert.True(o.DeathsCollapseTermActive <= o.DeathsTallied);
                Assert.True(o.DeathsWithActiveRespiratory <= o.DeathsWithActiveDisease);
                Assert.True(o.DeathsWithActiveDisease <= o.DeathsTallied);
                Assert.True(o.DeathsDuringFoodDeficit <= o.DeathsTallied);
                Assert.True(o.DeathsDuringFuelDeficit <= o.DeathsTallied);
                Assert.True(o.DeathsDuringWaterDeficit <= o.DeathsTallied);
                Assert.Equal(0, o.DeathsOutsideObservedDays);
            }
        }

        [Fact]
        public void BirthFunnel_PartitionsHouseholdDays_AndAgreesWithTheBirthLedger()
        {
            Scenario s = ThreeYears();
            for (ulong seed = 1; seed <= 3; seed++)
            {
                SettlementOutcome o = ScenarioRunner.Run(Content, s, seed);
                Assert.Equal(o.Births, o.FunnelBirths);
                Assert.Equal(o.HouseholdDays,
                    o.BirthAttempts + o.BlockedReserve + o.BlockedSpacing + o.BlockedInsufficientAdults + o.BlockedHouseholdMax + o.BlockedZeroChance);
                Assert.True(o.BirthAttempts >= o.FunnelBirths);
                Assert.True(o.EligibleHouseholdDays <= o.HouseholdDays);
                if (o.FunnelUncertainDays == 0) Assert.True(o.BirthAttempts <= o.EligibleHouseholdDays);
            }
        }

        [Fact]
        public void ResourceDeficitCounters_AreReadFromTheActualHealthSupplyState()
        {
            Scenario s = Scenario.Standard().WithYears(2);
            Simulation sim = SettlementFactory.Create(Content, 5UL, s.TicksPerDay);
            OutcomeObserver observer = new OutcomeObserver(sim, s);
            HealthOracleView health = sim.Oracle.Get<HealthOracleView>();
            PopulationOracleView pop = sim.Oracle.Get<PopulationOracleView>();
            int food = 0, fuel = 0, water = 0, foodRun = 0, fuelRun = 0, foodMax = 0, fuelMax = 0;
            int lastDay = pop.ProcessedDays;
            long end = (long)s.Years * sim.Config.TicksPerYear;
            while (sim.Tick < end)
            {
                sim.Step();
                bool alive = observer.Observe();
                if (pop.ProcessedDays != lastDay)
                {
                    lastDay = pop.ProcessedDays;
                    Assert.True(health.FuelSupplyPermille >= 0 && health.FuelSupplyPermille <= 1000);
                    if (health.FoodSupplyPermille < 1000) { food++; foodRun++; if (foodRun > foodMax) foodMax = foodRun; } else foodRun = 0;
                    if (health.FuelSupplyPermille < 1000) { fuel++; fuelRun++; if (fuelRun > fuelMax) fuelMax = fuelRun; } else fuelRun = 0;
                    if (health.SafeWaterPermille < 1000) water++;
                }
                if (!alive) break;
            }
            SettlementOutcome o = observer.Finish();
            Assert.Equal(food, o.FoodDeficitDays);
            Assert.Equal(fuel, o.FuelDeficitDays);
            Assert.Equal(water, o.WaterDeficitDays);
            Assert.Equal(foodMax, o.MaxFoodDeficitStreak);
            Assert.Equal(fuelMax, o.MaxFuelDeficitStreak);
            Assert.Equal(o.ShortageDays, o.FoodDeficitDays);
        }

        [Fact]
        public void IllnessOnsetCounters_AgreeWithTheIllnessEventLog()
        {
            Scenario s = ThreeYears();
            Simulation sim = SettlementFactory.Create(Content, 8UL, s.TicksPerDay);
            SettlementOutcome o = ScenarioRunner.Run(sim, s);
            RecordsOracleView records = sim.Oracle.Get<RecordsOracleView>();
            Assert.Equal(o.IllnessOnsets, Sum(o.OnsetsByDisease));
            Assert.Equal(o.OnsetsByDisease[HealthModel.Respiratory], Sum(o.RespiratoryOnsetsByYear));
            Assert.Equal(s.Years, o.RespiratoryOnsetsByYear.Length);
            if (records.DroppedEvents == 0)
            {
                int events = 0;
                for (int id = 1; id <= records.EventCount; id++) { if (records.Event(id).Type == EventType.IllnessOnset) events++; }
                Assert.Equal(events, o.IllnessOnsets);
            }
        }

        [Fact]
        public void InstrumentationOutput_IsDeterministic_AndTheJsonParses()
        {
            Scenario s = OneYear();
            SettlementOutcome a = ScenarioRunner.Run(Content, s, 4UL);
            SettlementOutcome b = ScenarioRunner.Run(Content, s, 4UL);
            Assert.Equal(a.ToString(), b.ToString());
            BatchReport report = Batch(s, 1UL, 2UL);
            JToken parsed = JToken.Parse(report.ToJson());
            Assert.Equal(2, (int)parsed["runs"]);
            Assert.NotNull(parsed["demography"]);
            Assert.NotNull(parsed["demography"]["fuel_deficit_days"]);
            Assert.Contains("出生漏斗", report.ToText());
        }

        private static int Sum(int[] values)
        {
            int n = 0;
            for (int i = 0; i < values.Length; i++) n += values[i];
            return n;
        }

        private static BatchReport Batch(Scenario s, ulong first, ulong last)
        {
            BatchReport report = new BatchReport(s);
            for (ulong seed = first; seed <= last; seed++) report.Add(ScenarioRunner.Run(Content, s, seed));
            return report;
        }
    }
}
