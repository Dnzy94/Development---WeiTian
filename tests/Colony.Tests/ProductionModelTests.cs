using System;
using System.IO;
using Colony.Core.Agriculture;
using Colony.Core.Production;
using Xunit;

namespace Colony.Tests
{
    public class ProductionModelTests
    {
        private sealed class Rig
        {
            public ProductionParams P;
            public ProductionModel M;
            public ResourceModel R;
        }

        private static Rig Make(bool noTargets, Action<ProductionParams> tweak)
        {
            Rig rig = new Rig();
            rig.P = AgriFixture.Prod();
            if (noTargets) { for (int r = 0; r < Recipe.Count; r++) rig.P.Target[r] = 0; }
            if (tweak != null) tweak(rig.P);
            rig.M = new ProductionModel(rig.P);
            rig.R = new ResourceModel(AgriFixture.Agri().InitialStock);
            return rig;
        }

        private static void CheckLedger(ResourceModel r)
        {
            for (int k = 0; k < ResourceKind.Count; k++)
            {
                Assert.True(r.Stock(k) >= 0);
                Assert.Equal(r.Initial(k) + r.Produced(k) - r.Consumed(k), r.Stock(k));
            }
        }

        [Fact]
        public void RecipeStructure_IsTheDesignedChain()
        {
            Assert.Equal(ResourceKind.Timber, Recipe.OutputKind(Recipe.GatherTimber));
            Assert.Equal(ResourceKind.Fiber, Recipe.OutputKind(Recipe.GatherFiber));
            Assert.Equal(ResourceKind.Lumber, Recipe.OutputKind(Recipe.SawLumber));
            Assert.Equal(ResourceKind.Timber, Recipe.InputKind1(Recipe.SawLumber));
            Assert.Equal(ResourceKind.Cloth, Recipe.OutputKind(Recipe.SpinCloth));
            Assert.Equal(ResourceKind.Fiber, Recipe.InputKind1(Recipe.SpinCloth));
            Assert.Equal(ResourceKind.Fuel, Recipe.OutputKind(Recipe.BurnFuel));
            Assert.Equal(ResourceKind.Tools, Recipe.OutputKind(Recipe.MakeTool));
            Assert.Equal(ResourceKind.Lumber, Recipe.InputKind1(Recipe.MakeTool));
            Assert.Equal(ResourceKind.Fiber, Recipe.InputKind2(Recipe.MakeTool));
            Assert.Equal(ResourceKind.Clothing, Recipe.OutputKind(Recipe.SewClothing));
            Assert.Equal(ResourceKind.Cloth, Recipe.InputKind1(Recipe.SewClothing));
            Assert.True(Recipe.InputKind1(Recipe.GatherTimber) < 0);
            Assert.True(Recipe.InputKind2(Recipe.SawLumber) < 0);
            Assert.False(Recipe.IsValid(-1));
            Assert.False(Recipe.IsValid(Recipe.Count));
        }

        [Fact]
        public void LaborLimitsHowManyBatchesRunPerDay()
        {
            Rig rig = Make(true, null);
            long timber = rig.R.Stock(ResourceKind.Timber);
            Assert.True(rig.M.Enqueue(Recipe.GatherTimber, 10));
            rig.M.StepDay(7, rig.R);
            Assert.Equal(3, rig.M.BatchesDone(Recipe.GatherTimber));
            Assert.Equal(timber + 30000, rig.R.Stock(ResourceKind.Timber));
            Assert.Equal(1, rig.M.QueueLength);
            Assert.Equal(7, rig.M.OrderBatches(0));
            rig.M.StepDay(100, rig.R);
            Assert.Equal(10, rig.M.BatchesDone(Recipe.GatherTimber));
            Assert.Equal(0, rig.M.QueueLength);
            Assert.Equal(timber + 100000, rig.R.Stock(ResourceKind.Timber));
            CheckLedger(rig.R);
        }

        [Fact]
        public void TwoInputRecipe_WaitsForBothInputs_ThenConsumesBoth()
        {
            Rig rig = Make(true, null);
            Assert.True(rig.M.Enqueue(Recipe.MakeTool, 2));
            rig.M.StepDay(100, rig.R);
            Assert.Equal(0, rig.M.BatchesDone(Recipe.MakeTool));
            Assert.Equal(1, rig.M.OrderBlockedDays(0));
            rig.R.Produce(ResourceKind.Lumber, 4000);
            rig.R.Produce(ResourceKind.Fiber, 1000);
            rig.M.StepDay(100, rig.R);
            Assert.Equal(1, rig.M.BatchesDone(Recipe.MakeTool));
            Assert.Equal(1, rig.M.QueueLength);
            Assert.Equal(1000, rig.R.Stock(ResourceKind.Tools));
            Assert.Equal(2, rig.M.OrderBlockedDays(0));
            rig.R.Produce(ResourceKind.Fiber, 1000);
            rig.M.StepDay(100, rig.R);
            Assert.Equal(0, rig.M.QueueLength);
            Assert.Equal(2000, rig.R.Stock(ResourceKind.Tools));
            Assert.Equal(0, rig.R.Stock(ResourceKind.Lumber));
            Assert.Equal(0, rig.R.Stock(ResourceKind.Fiber));
            CheckLedger(rig.R);
        }

        [Fact]
        public void BlockedOrder_IsCancelledAfterTheTimeout()
        {
            Rig rig = Make(true, null);
            Assert.True(rig.M.Enqueue(Recipe.SawLumber, 1));
            long cutoff = rig.P.OrderTimeoutDays;
            Assert.Equal(0, rig.R.Stock(ResourceKind.Lumber));
            rig.R.TakeUpTo(ResourceKind.Timber, rig.R.Stock(ResourceKind.Timber));
            for (int d = 1; d <= cutoff; d++)
            {
                rig.M.StepDay(100, rig.R);
                Assert.Equal(1, rig.M.QueueLength);
                Assert.Equal(d, rig.M.OrderBlockedDays(0));
            }
            rig.M.StepDay(100, rig.R);
            Assert.Equal(0, rig.M.QueueLength);
            Assert.Equal(1, rig.M.Cancelled);
        }

        [Fact]
        public void ZeroLaborDays_DoNotCountAsBlockedByInputs()
        {
            Rig rig = Make(true, null);
            rig.R.TakeUpTo(ResourceKind.Timber, rig.R.Stock(ResourceKind.Timber));
            Assert.True(rig.M.Enqueue(Recipe.SawLumber, 1));
            for (int d = 0; d < 100; d++) rig.M.StepDay(0, rig.R);
            Assert.Equal(1, rig.M.QueueLength);
            Assert.Equal(0, rig.M.OrderBlockedDays(0));
            Assert.Equal(0, rig.M.Cancelled);
        }

        [Fact]
        public void Chain_RunsInQueueOrder_AndConservesEverything()
        {
            Rig rig = Make(true, null);
            Assert.True(rig.M.Enqueue(Recipe.GatherTimber, 5));
            Assert.True(rig.M.Enqueue(Recipe.SawLumber, 5));
            Assert.True(rig.M.Enqueue(Recipe.GatherFiber, 3));
            Assert.True(rig.M.Enqueue(Recipe.MakeTool, 4));
            rig.M.StepDay(1000, rig.R);
            Assert.Equal(0, rig.M.QueueLength);
            Assert.Equal(5, rig.M.BatchesDone(Recipe.GatherTimber));
            Assert.Equal(5, rig.M.BatchesDone(Recipe.SawLumber));
            Assert.Equal(3, rig.M.BatchesDone(Recipe.GatherFiber));
            Assert.Equal(4, rig.M.BatchesDone(Recipe.MakeTool));
            Assert.Equal(20000 + 50000 - 20000, rig.R.Stock(ResourceKind.Timber));
            Assert.Equal(10000 - 8000, rig.R.Stock(ResourceKind.Lumber));
            Assert.Equal(30000 - 4000, rig.R.Stock(ResourceKind.Fiber));
            Assert.Equal(4000, rig.R.Stock(ResourceKind.Tools));
            Assert.Equal(50000, rig.R.Produced(ResourceKind.Timber));
            Assert.Equal(20000, rig.R.Consumed(ResourceKind.Timber));
            CheckLedger(rig.R);
        }

        [Fact]
        public void OrderOfEnqueueMatters_ConsumerBeforeProducerWaitsADay()
        {
            Rig rig = Make(true, null);
            rig.R.TakeUpTo(ResourceKind.Timber, rig.R.Stock(ResourceKind.Timber));
            Assert.True(rig.M.Enqueue(Recipe.SawLumber, 1));
            Assert.True(rig.M.Enqueue(Recipe.GatherTimber, 1));
            rig.M.StepDay(1000, rig.R);
            Assert.Equal(0, rig.M.BatchesDone(Recipe.SawLumber));
            Assert.Equal(1, rig.M.BatchesDone(Recipe.GatherTimber));
            rig.M.StepDay(1000, rig.R);
            Assert.Equal(1, rig.M.BatchesDone(Recipe.SawLumber));
            Assert.Equal(0, rig.M.QueueLength);
        }

        [Fact]
        public void Queue_IsBounded_AndInvalidOrdersAreRejectedAndCounted()
        {
            Rig rig = Make(true, null);
            int cap = rig.P.QueueCap;
            for (int i = 0; i < cap; i++) Assert.True(rig.M.Enqueue(i % Recipe.Count, 1));
            Assert.False(rig.M.Enqueue(0, 1));
            Assert.Equal(cap, rig.M.QueueLength);
            Assert.Equal(1, rig.M.Rejected);

            Rig fresh = Make(true, null);
            Assert.False(fresh.M.Enqueue(-1, 1));
            Assert.False(fresh.M.Enqueue(Recipe.Count, 1));
            Assert.False(fresh.M.Enqueue(0, 0));
            Assert.False(fresh.M.Enqueue(0, fresh.P.MaxBatchesPerOrder + 1));
            Assert.Equal(4, fresh.M.Rejected);
            Assert.Equal(0, fresh.M.QueueLength);
            Assert.True(fresh.M.Enqueue(0, fresh.P.MaxBatchesPerOrder));
        }

        [Fact]
        public void AutoQueue_FillsTheGapToTarget_WithoutDuplicates()
        {
            Rig rig = Make(false, null);
            rig.M.StepDay(0, rig.R);
            int[] expectedBatches = new int[] { 4, 4, 10, 5, 50, 5, 10 };
            Assert.Equal(Recipe.Count, rig.M.QueueLength);
            for (int i = 0; i < Recipe.Count; i++)
            {
                Assert.Equal(i, rig.M.OrderRecipe(i));
                Assert.Equal(expectedBatches[i], rig.M.OrderBatches(i));
            }
            rig.M.StepDay(0, rig.R);
            Assert.Equal(Recipe.Count, rig.M.QueueLength);
            Assert.Equal(0, rig.M.Rejected);
        }

        [Fact]
        public void AutoQueue_SkipsZeroTargetsAndMetTargets()
        {
            Rig rig = Make(false, p => p.Target[Recipe.SpinCloth] = 0);
            rig.R.Produce(ResourceKind.Timber, 100000);
            rig.M.StepDay(0, rig.R);
            for (int i = 0; i < rig.M.QueueLength; i++)
            {
                Assert.NotEqual(Recipe.SpinCloth, rig.M.OrderRecipe(i));
                Assert.NotEqual(Recipe.GatherTimber, rig.M.OrderRecipe(i));
            }
            Assert.Equal(Recipe.Count - 2, rig.M.QueueLength);
        }

        [Fact]
        public void RunningWithTargets_StopsOnceTargetsAreMet_AndNeverGoesNegative()
        {
            Rig rig = Make(false, null);
            for (int d = 0; d < 200; d++)
            {
                rig.M.StepDay(40, rig.R);
                CheckLedger(rig.R);
            }
            Assert.True(rig.R.Stock(ResourceKind.Timber) >= 1);
            Assert.True(rig.M.BatchesDone(Recipe.GatherTimber) > 0);
            Assert.True(rig.M.BatchesDone(Recipe.SewClothing) > 0);
            Assert.Equal(200, rig.M.ProcessedDays);
        }

        [Fact]
        public void BurnFuel_ReturnsSatisfactionAndConsumesWhatIsThere()
        {
            Rig rig = Make(true, null);
            Assert.Equal(1000, rig.M.BurnFuel(0, rig.R));
            Assert.Equal(1000, rig.M.BurnFuel(100000, rig.R));
            Assert.Equal(100000, rig.R.Stock(ResourceKind.Fuel));
            Assert.Equal(250, rig.M.BurnFuel(400000, rig.R));
            Assert.Equal(0, rig.R.Stock(ResourceKind.Fuel));
            Assert.Equal(250, rig.M.LastFuelPermille);
            Assert.Equal(0, rig.M.BurnFuel(1000, rig.R));
            Assert.Throws<ArgumentOutOfRangeException>(() => rig.M.BurnFuel(-1, rig.R));
            CheckLedger(rig.R);
        }

        [Fact]
        public void SaveLoad_RoundTrips_AndContinuesIdentically()
        {
            Rig a = Make(false, null);
            for (int d = 0; d < 20; d++) a.M.StepDay(5, a.R);
            a.M.Enqueue(Recipe.SewClothing, 3);
            byte[] bytes = AgriRig.Save(a.M);
            Rig b = Make(false, null);
            AgriRig.Load(b.M, bytes);
            Assert.Equal(a.M.Digest(), b.M.Digest());
            b.R.CopyFrom(a.R);
            for (int d = 0; d < 30; d++)
            {
                a.M.StepDay(6, a.R);
                b.M.StepDay(6, b.R);
                Assert.Equal(a.M.Digest(), b.M.Digest());
                Assert.Equal(a.R.Digest(), b.R.Digest());
            }
        }

        [Fact]
        public void CorruptedSave_IsRejected_AndTheModelIsUntouched()
        {
            Rig rig = Make(true, null);
            rig.M.Enqueue(Recipe.GatherFiber, 4);
            rig.M.StepDay(0, rig.R);
            byte[] good = AgriRig.Save(rig.M);
            ulong before = rig.M.Digest();
            int[,] pokes = new int[,]
            {
                { 0, 999 },
                { 0, -1 },
                { 4, -1 },
                { 8, -1 },
                { 12, -1 },
                { 16, 5000 },
                { 20, 77 },
                { 24, 0 },
                { 24, 100000 },
                { 28, -1 },
                { 28, 1000000 }
            };
            for (int i = 0; i < pokes.GetLength(0); i++)
            {
                byte[] bad = (byte[])good.Clone();
                AgriRig.Poke(bad, pokes[i, 0], pokes[i, 1], 4);
                Assert.Throws<InvalidDataException>(() => AgriRig.Load(rig.M, bad));
                Assert.Equal(before, rig.M.Digest());
            }
            byte[] negDone = (byte[])good.Clone();
            AgriRig.Poke(negDone, negDone.Length - 4, -1, 4);
            Assert.Throws<InvalidDataException>(() => AgriRig.Load(rig.M, negDone));
            Assert.Equal(before, rig.M.Digest());
        }

        [Fact]
        public void Determinism_SameInputsSameDigest_DifferentInputsDiffer()
        {
            Rig a = Make(false, null);
            Rig b = Make(false, null);
            for (int d = 0; d < 100; d++)
            {
                a.M.StepDay(d % 7, a.R);
                b.M.StepDay(d % 7, b.R);
            }
            Assert.Equal(a.M.Digest(), b.M.Digest());
            Assert.Equal(a.R.Digest(), b.R.Digest());

            // 不同的劳动序列在目标补满之前就会走出不同的状态（跑太久两边都会补满而殊途同归，所以只跑 3 天）
            Rig x = Make(false, null);
            Rig y = Make(false, null);
            for (int d = 0; d < 3; d++)
            {
                x.M.StepDay(d % 7, x.R);
                y.M.StepDay((d + 3) % 7, y.R);
            }
            Assert.NotEqual(x.R.Digest(), y.R.Digest());
            Assert.NotEqual(x.M.Digest(), y.M.Digest());
        }

        [Fact]
        public void StepDay_RejectsNegativeLaborAndNullResources()
        {
            Rig rig = Make(true, null);
            Assert.Throws<ArgumentOutOfRangeException>(() => rig.M.StepDay(-1, rig.R));
            Assert.Throws<ArgumentNullException>(() => rig.M.StepDay(1, null));
        }
    }
}
