using System;
using System.IO;
using Colony.Core.Agriculture;
using Colony.Core.Population;
using Colony.Core.Storage;
using Colony.Core.Workforce;
using Colony.Core.Workshop;
using Xunit;

namespace Colony.Tests
{
    public class WorkshopModelTests
    {
        private static PopulationModel Pop() { return HealthRig.Create(1, HealthFixture.Params()).Pop; }

        private static WorkshopParams Params(Action<WorkshopParams> tweak)
        {
            WorkshopParams p = S5Fixture.Workshop();
            for (int r = 0; r < Craft.Count; r++) p.Target[r] = 0;
            if (tweak != null) tweak(p);
            return p;
        }

        private static StorageParams Roomy(long capacity)
        {
            StorageParams s = new StorageParams();
            s.ContainerCount = 1;
            s.AcceptMask[0] = (1 << ResourceKind.ExtendedCount) - 1;
            s.Capacity[0] = capacity;
            return s;
        }

        private static ResourceModel Tight(long capacity, params long[] kindAndAmount)
        {
            long[] initial = new long[ResourceKind.ExtendedCount];
            for (int i = 0; i + 1 < kindAndAmount.Length; i += 2) initial[kindAndAmount[i]] = kindAndAmount[i + 1];
            return new ResourceModel(initial, Roomy(capacity));
        }

        private static ResourceModel Resources(params long[] kindAndAmount) { return Tight(1000000000L, kindAndAmount); }

        private static int[][] Crew(int job, params int[] ids)
        {
            int[][] result = new int[Job.Count + 1][];
            for (int j = 0; j <= Job.Count; j++) result[j] = new int[0];
            result[job] = ids;
            return result;
        }

        private static int[][] Crew2(int jobA, int[] a, int jobB, int[] b)
        {
            int[][] result = Crew(jobA, a);
            result[jobB] = b;
            return result;
        }

        private static int PersonWithSkill(PopulationModel pop, int skill, bool atLeast, int threshold, int not)
        {
            for (int id = 1; id <= pop.PersonCount; id++)
            {
                if (id == not) continue;
                bool ok = atLeast ? pop.Skill(id, skill) >= threshold : pop.Skill(id, skill) < threshold;
                if (ok) return id;
            }
            return -1;
        }

        [Fact]
        public void Enqueue_AcceptsValidOrdersAndRejectsBadOnes()
        {
            WorkshopParams p = Params(q => { q.QueueCap = 2; q.MaxBatchesPerOrder = 5; });
            WorkshopModel m = new WorkshopModel(p);
            Assert.True(m.Enqueue(Craft.GatherTimber, 3));
            Assert.True(m.IsQueued(Craft.GatherTimber));
            Assert.False(m.IsQueued(Craft.QuarryStone));
            Assert.False(m.Enqueue(-1, 1));
            Assert.False(m.Enqueue(Craft.Count, 1));
            Assert.False(m.Enqueue(Craft.QuarryStone, 0));
            Assert.False(m.Enqueue(Craft.QuarryStone, 6));
            Assert.True(m.Enqueue(Craft.QuarryStone, 5));
            Assert.False(m.Enqueue(Craft.DigClay, 1));
            Assert.Equal(2, m.QueueLength);
            Assert.Equal(5, m.Rejected);
            Assert.Equal(Craft.GatherTimber, m.OrderRecipe(0));
            Assert.Equal(3, m.OrderBatches(0));
            Assert.Throws<ArgumentOutOfRangeException>(() => m.OrderRecipe(2));
        }

        [Fact]
        public void GatherRecipe_WithEnoughWorkersCompletesOneBatchPerDay()
        {
            PopulationModel pop = Pop();
            WorkshopParams p = Params(null);
            WorkshopModel m = new WorkshopModel(p);
            ResourceModel r = Resources();
            m.Enqueue(Craft.GatherTimber, 1);
            m.StepDay(r, pop, Crew(Job.Forestry, 1, 2));
            Assert.Equal(p.OutQty[Craft.GatherTimber], r.Stock(ResourceKind.Timber));
            Assert.Equal(p.OutQty[Craft.GatherTimber], r.Flow(ResourceKind.Timber, FlowCause.InGather));
            Assert.Equal(1, m.BatchesDone(Craft.GatherTimber));
            Assert.Equal(0, m.QueueLength);
            Assert.Equal(1, m.ProcessedDays);
        }

        [Fact]
        public void MultipleBatches_TakeOneDayEachAndAllComplete()
        {
            PopulationModel pop = Pop();
            WorkshopParams p = Params(null);
            WorkshopModel m = new WorkshopModel(p);
            ResourceModel r = Resources();
            m.Enqueue(Craft.GatherTimber, 3);
            for (int day = 1; day <= 3; day++)
            {
                m.StepDay(r, pop, Crew(Job.Forestry, 1, 2));
                Assert.Equal(day * (long)p.OutQty[Craft.GatherTimber], r.Stock(ResourceKind.Timber));
            }
            Assert.Equal(0, m.QueueLength);
            Assert.Equal(3, m.BatchesDone(Craft.GatherTimber));
        }

        [Fact]
        public void MultiDayRecipe_ProducesOnlyOnTheLastDay()
        {
            PopulationModel pop = Pop();
            WorkshopParams p = Params(null);
            Assert.Equal(2, p.Days[Craft.QuarryStone]);
            WorkshopModel m = new WorkshopModel(p);
            ResourceModel r = Resources();
            m.Enqueue(Craft.QuarryStone, 1);
            m.StepDay(r, pop, Crew(Job.Mining, 1, 2));
            Assert.Equal(0, r.Stock(ResourceKind.Stone));
            Assert.Equal(1, m.OrderProgress(0));
            Assert.Equal(WorkshopModel.StatusWorking, m.OrderStatus(0));
            m.StepDay(r, pop, Crew(Job.Mining, 1, 2));
            Assert.Equal(p.OutQty[Craft.QuarryStone], r.Stock(ResourceKind.Stone));
            Assert.Equal(0, m.QueueLength);
        }

        [Fact]
        public void TooFewWorkers_BlockTheOrderAndNothingIsConsumedOrProduced()
        {
            PopulationModel pop = Pop();
            WorkshopModel m = new WorkshopModel(Params(null));
            ResourceModel r = Resources();
            m.Enqueue(Craft.GatherTimber, 1);
            m.StepDay(r, pop, Crew(Job.Forestry, 1));
            Assert.Equal(1, m.QueueLength);
            Assert.Equal(WorkshopModel.StatusWaitingWorkers, m.OrderStatus(0));
            Assert.Equal(1, m.OrderBlockedDays(0));
            Assert.Equal(0, r.Stock(ResourceKind.Timber));
            m.StepDay(r, pop, Crew(Job.Forestry));
            Assert.Equal(2, m.OrderBlockedDays(0));
        }

        [Fact]
        public void WorkersOfTheWrongJobDoNotCount()
        {
            PopulationModel pop = Pop();
            WorkshopModel m = new WorkshopModel(Params(null));
            ResourceModel r = Resources();
            m.Enqueue(Craft.GatherTimber, 1);
            m.StepDay(r, pop, Crew(Job.Mining, 1, 2, 3));
            Assert.Equal(WorkshopModel.StatusWaitingWorkers, m.OrderStatus(0));
        }

        [Fact]
        public void MissingInputs_WaitAndRecordAShortage()
        {
            PopulationModel pop = Pop();
            WorkshopParams p = Params(null);
            WorkshopModel m = new WorkshopModel(p);
            ResourceModel r = Resources(ResourceKind.Timber, p.In1Qty[Craft.SawLumber] - 1);
            m.Enqueue(Craft.SawLumber, 1);
            m.StepDay(r, pop, Crew(Job.Crafting, 1));
            Assert.Equal(WorkshopModel.StatusWaitingInputs, m.OrderStatus(0));
            Assert.Equal(1, r.Flow(ResourceKind.Timber, FlowCause.Shortage));
            Assert.Equal(p.In1Qty[Craft.SawLumber] - 1, r.Stock(ResourceKind.Timber));
            Assert.Equal(0, r.Stock(ResourceKind.Lumber));
        }

        [Fact]
        public void ProcessingRecipe_ConsumesInputsAndProducesOutputWithCauses()
        {
            PopulationModel pop = Pop();
            WorkshopParams p = Params(null);
            WorkshopModel m = new WorkshopModel(p);
            ResourceModel r = Resources(ResourceKind.Timber, 10000);
            m.Enqueue(Craft.SawLumber, 1);
            m.StepDay(r, pop, Crew(Job.Crafting, 1));
            Assert.Equal(10000 - p.In1Qty[Craft.SawLumber], r.Stock(ResourceKind.Timber));
            Assert.Equal(p.OutQty[Craft.SawLumber], r.Stock(ResourceKind.Lumber));
            Assert.Equal(p.In1Qty[Craft.SawLumber], r.Flow(ResourceKind.Timber, FlowCause.OutInput));
            Assert.Equal(p.OutQty[Craft.SawLumber], r.Flow(ResourceKind.Lumber, FlowCause.InProcess));
            Assert.Equal(0, r.Flow(ResourceKind.Lumber, FlowCause.InGather));
        }

        [Fact]
        public void TwoInputRecipe_NeedsBothInputs()
        {
            PopulationModel pop = Pop();
            WorkshopParams p = Params(null);
            WorkshopModel m = new WorkshopModel(p);
            ResourceModel r = Resources(ResourceKind.Clay, 50000);
            m.Enqueue(Craft.FireBrick, 1);
            m.StepDay(r, pop, Crew(Job.Crafting, 1));
            Assert.Equal(WorkshopModel.StatusWaitingInputs, m.OrderStatus(0));
            Assert.Equal(p.In2Qty[Craft.FireBrick], r.Flow(ResourceKind.Fuel, FlowCause.Shortage));
            Assert.Equal(50000, r.Stock(ResourceKind.Clay));
            r.Produce(ResourceKind.Fuel, 10000, FlowCause.InOther);
            for (int day = 0; day < p.Days[Craft.FireBrick]; day++) m.StepDay(r, pop, Crew(Job.Crafting, 1));
            Assert.Equal(p.OutQty[Craft.FireBrick], r.Stock(ResourceKind.Brick));
            Assert.Equal(50000 - p.In1Qty[Craft.FireBrick], r.Stock(ResourceKind.Clay));
            Assert.Equal(10000 - p.In2Qty[Craft.FireBrick], r.Stock(ResourceKind.Fuel));
        }

        [Fact]
        public void InputsAreConsumedOnlyOncePerBatchAtStart()
        {
            PopulationModel pop = Pop();
            WorkshopParams p = Params(null);
            Assert.True(p.Days[Craft.MakeTool] > 1);
            WorkshopModel m = new WorkshopModel(p);
            ResourceModel r = Resources(ResourceKind.Lumber, 10000, ResourceKind.Stone, 10000);
            int skilled = PersonWithSkill(pop, Job.Crafting - 1, true, p.MinSkill[Craft.MakeTool], 0);
            Assert.True(skilled > 0);
            m.Enqueue(Craft.MakeTool, 1);
            m.StepDay(r, pop, Crew(Job.Crafting, skilled));
            long lumberAfterStart = r.Stock(ResourceKind.Lumber);
            Assert.Equal(10000 - p.In1Qty[Craft.MakeTool], lumberAfterStart);
            for (int day = 1; day < p.Days[Craft.MakeTool]; day++) m.StepDay(r, pop, Crew(Job.Crafting, skilled));
            Assert.Equal(lumberAfterStart, r.Stock(ResourceKind.Lumber));
            Assert.Equal(p.OutQty[Craft.MakeTool], r.Stock(ResourceKind.Tools));
        }

        [Fact]
        public void MinSkill_RejectsUnderSkilledWorkers()
        {
            PopulationModel pop = Pop();
            WorkshopParams p = Params(null);
            WorkshopModel m = new WorkshopModel(p);
            ResourceModel r = Resources(ResourceKind.Lumber, 10000, ResourceKind.Stone, 10000);
            int unskilled = PersonWithSkill(pop, Job.Crafting - 1, false, p.MinSkill[Craft.MakeTool], 0);
            int skilled = PersonWithSkill(pop, Job.Crafting - 1, true, p.MinSkill[Craft.MakeTool], 0);
            Assert.True(unskilled > 0 && skilled > 0);
            m.Enqueue(Craft.MakeTool, 1);
            m.StepDay(r, pop, Crew(Job.Crafting, unskilled));
            Assert.Equal(WorkshopModel.StatusWaitingWorkers, m.OrderStatus(0));
            Assert.Equal(10000, r.Stock(ResourceKind.Lumber));
            m.StepDay(r, pop, Crew(Job.Crafting, unskilled, skilled));
            Assert.Equal(WorkshopModel.StatusWorking, m.OrderStatus(0));
        }

        [Fact]
        public void NoSpaceForTheOutput_WaitsInsteadOfStarting()
        {
            PopulationModel pop = Pop();
            WorkshopParams p = Params(null);
            WorkshopModel m = new WorkshopModel(p);
            long cap = 10000;
            ResourceModel r = Tight(cap, ResourceKind.Timber, 9000);
            Assert.True(p.OutQty[Craft.SawLumber] > cap - 9000);
            m.Enqueue(Craft.SawLumber, 1);
            m.StepDay(r, pop, Crew(Job.Crafting, 1));
            Assert.Equal(WorkshopModel.StatusWaitingSpace, m.OrderStatus(0));
            Assert.Equal(9000, r.Stock(ResourceKind.Timber));
            Assert.Equal(0, r.Stock(ResourceKind.Lumber));
        }

        [Fact]
        public void BlockedOrders_AreCancelledAfterTheTimeout()
        {
            PopulationModel pop = Pop();
            WorkshopModel m = new WorkshopModel(Params(q => q.OrderTimeoutDays = 3));
            ResourceModel r = Resources();
            m.Enqueue(Craft.GatherTimber, 1);
            for (int day = 1; day <= 3; day++)
            {
                m.StepDay(r, pop, Crew(Job.Forestry));
                Assert.Equal(1, m.QueueLength);
                Assert.Equal(day, m.OrderBlockedDays(0));
            }
            m.StepDay(r, pop, Crew(Job.Forestry));
            Assert.Equal(0, m.QueueLength);
            Assert.Equal(1, m.Cancelled);
        }

        [Fact]
        public void ABlockedDayCounterResetsWhenWorkStarts()
        {
            PopulationModel pop = Pop();
            WorkshopModel m = new WorkshopModel(Params(null));
            ResourceModel r = Resources();
            m.Enqueue(Craft.QuarryStone, 2);
            m.StepDay(r, pop, Crew(Job.Mining));
            m.StepDay(r, pop, Crew(Job.Mining));
            Assert.Equal(2, m.OrderBlockedDays(0));
            m.StepDay(r, pop, Crew(Job.Mining, 1, 2));
            Assert.Equal(0, m.OrderBlockedDays(0));
            Assert.Equal(1, m.OrderProgress(0));
        }

        [Fact]
        public void EachWorkerIsUsedOncePerDay_EarlierOrdersWin()
        {
            PopulationModel pop = Pop();
            WorkshopModel m = new WorkshopModel(Params(null));
            ResourceModel r = Resources(ResourceKind.Timber, 100000);
            m.Enqueue(Craft.SawLumber, 1);
            m.Enqueue(Craft.SawLumber, 1);
            m.StepDay(r, pop, Crew(Job.Crafting, 1));
            Assert.Equal(1, m.QueueLength);
            Assert.Equal(1, m.BatchesDone(Craft.SawLumber));
            m.StepDay(r, pop, Crew(Job.Crafting, 1));
            Assert.Equal(0, m.QueueLength);
            Assert.Equal(2, m.BatchesDone(Craft.SawLumber));
        }

        [Fact]
        public void DifferentJobsWorkInParallel()
        {
            PopulationModel pop = Pop();
            WorkshopModel m = new WorkshopModel(Params(null));
            ResourceModel r = Resources(ResourceKind.Timber, 100000, ResourceKind.Fiber, 100000);
            m.Enqueue(Craft.SawLumber, 1);
            m.Enqueue(Craft.GatherFiber, 1);
            m.StepDay(r, pop, Crew2(Job.Crafting, new[] { 1 }, Job.Textile, new[] { 2, 3 }));
            Assert.Equal(1, m.BatchesDone(Craft.SawLumber));
            Assert.Equal(1, m.BatchesDone(Craft.GatherFiber));
            Assert.Equal(0, m.WorkingOrders);
        }

        [Fact]
        public void AutoQueue_OrdersMissingStockTowardTheTargetOnce()
        {
            PopulationModel pop = Pop();
            WorkshopParams p = Params(q => q.Target[Craft.GatherTimber] = 25000);
            WorkshopModel m = new WorkshopModel(p);
            ResourceModel r = Resources();
            m.StepDay(r, pop, Crew(Job.Forestry));
            Assert.Equal(1, m.QueueLength);
            Assert.Equal(Craft.GatherTimber, m.OrderRecipe(0));
            int expectedBatches = (int)((25000 + p.OutQty[Craft.GatherTimber] - 1) / p.OutQty[Craft.GatherTimber]);
            Assert.Equal(expectedBatches, m.OrderBatches(0));
            m.StepDay(r, pop, Crew(Job.Forestry));
            Assert.Equal(1, m.QueueLength);
        }

        [Fact]
        public void AutoQueue_SkipsRecipesAtOrAboveTarget()
        {
            PopulationModel pop = Pop();
            WorkshopModel m = new WorkshopModel(Params(q => q.Target[Craft.GatherTimber] = 5000));
            ResourceModel r = Resources(ResourceKind.Timber, 5000);
            m.StepDay(r, pop, Crew(Job.Forestry));
            Assert.Equal(0, m.QueueLength);
        }

        [Fact]
        public void AutoQueue_CapsBatchesAtTheMaximum()
        {
            PopulationModel pop = Pop();
            WorkshopParams p = Params(q => { q.Target[Craft.GatherTimber] = 100000000; q.MaxBatchesPerOrder = 7; });
            WorkshopModel m = new WorkshopModel(p);
            m.StepDay(Resources(), pop, Crew(Job.Forestry));
            Assert.Equal(7, m.OrderBatches(0));
        }

        [Fact]
        public void BurnFuel_TakesDemandAndReportsSatisfaction()
        {
            WorkshopModel m = new WorkshopModel(Params(null));
            ResourceModel r = Resources(ResourceKind.Fuel, 600);
            Assert.Equal(1000, m.BurnFuel(0, r));
            Assert.Equal(1000, m.BurnFuel(200, r));
            Assert.Equal(400, r.Stock(ResourceKind.Fuel));
            Assert.Equal(200, r.Flow(ResourceKind.Fuel, FlowCause.OutHeat));
            Assert.Equal(500, m.BurnFuel(800, r));
            Assert.Equal(0, r.Stock(ResourceKind.Fuel));
            Assert.Equal(500, m.LastFuelPermille);
            Assert.Equal(0, m.BurnFuel(100, r));
            Assert.Throws<ArgumentOutOfRangeException>(() => m.BurnFuel(-1, r));
            Assert.Throws<ArgumentNullException>(() => m.BurnFuel(1, null));
        }

        [Fact]
        public void StepDay_RejectsBadArguments()
        {
            PopulationModel pop = Pop();
            WorkshopModel m = new WorkshopModel(Params(null));
            Assert.Throws<ArgumentNullException>(() => m.StepDay(null, pop, Crew(1)));
            Assert.Throws<ArgumentNullException>(() => m.StepDay(Resources(), null, Crew(1)));
            Assert.Throws<ArgumentException>(() => m.StepDay(Resources(), pop, null));
            Assert.Throws<ArgumentException>(() => m.StepDay(Resources(), pop, new int[3][]));
            Assert.Throws<ArgumentNullException>(() => new WorkshopModel(null));
        }

        [Fact]
        public void ResourceConservation_HoldsAfterManyRandomishDays()
        {
            PopulationModel pop = Pop();
            WorkshopModel m = new WorkshopModel(Params(q => { q.Target[Craft.GatherTimber] = 60000; q.Target[Craft.SawLumber] = 20000; q.Target[Craft.BurnFuel] = 30000; }));
            ResourceModel r = Resources(ResourceKind.Timber, 3000);
            int[][] crew = Crew2(Job.Forestry, new[] { 1, 2, 3, 4 }, Job.Crafting, new[] { 5, 6 });
            for (int day = 0; day < 60; day++) m.StepDay(r, pop, crew);
            for (int k = 0; k < ResourceKind.ExtendedCount; k++) Assert.Equal(r.Initial(k) + r.Produced(k) - r.Consumed(k), r.Stock(k));
            Assert.True(r.Stock(ResourceKind.Timber) > 0 || r.Consumed(ResourceKind.Timber) > 0);
        }

        [Fact]
        public void SerializeRoundTrip_RestoresTheQueue()
        {
            PopulationModel pop = Pop();
            WorkshopParams p = Params(null);
            WorkshopModel a = new WorkshopModel(p);
            ResourceModel r = Resources(ResourceKind.Lumber, 10000, ResourceKind.Stone, 10000);
            a.Enqueue(Craft.QuarryStone, 4);
            a.Enqueue(Craft.MakeTool, 2);
            a.Enqueue(Craft.Count - 1, 1);
            a.Enqueue(-1, 1);
            a.StepDay(r, pop, Crew(Job.Mining, 1, 2));
            a.BurnFuel(10, r);
            byte[] bytes = S5Fixture.Save(a);
            WorkshopModel b = new WorkshopModel(p);
            S5Fixture.Load(b, bytes);
            Assert.Equal(a.Digest(), b.Digest());
            Assert.Equal(bytes, S5Fixture.Save(b));
            Assert.Equal(a.QueueLength, b.QueueLength);
            Assert.Equal(a.OrderProgress(0), b.OrderProgress(0));
            Assert.Equal(a.LastFuelPermille, b.LastFuelPermille);
            Assert.Equal(a.Rejected, b.Rejected);
        }

        [Fact]
        public void Load_RejectsCorruptionAndLeavesTheModelUntouched()
        {
            PopulationModel pop = Pop();
            WorkshopParams p = Params(null);
            WorkshopModel a = new WorkshopModel(p);
            ResourceModel r = Resources(ResourceKind.Lumber, 10000, ResourceKind.Stone, 10000);
            a.Enqueue(Craft.QuarryStone, 4);
            a.Enqueue(Craft.MakeTool, 2);
            a.StepDay(r, pop, Crew(Job.Mining, 1, 2));
            byte[] good = S5Fixture.Save(a);
            int rejected = 0;
            for (int i = 0; i < good.Length; i++)
            {
                byte[] copy = (byte[])good.Clone();
                copy[i] ^= 0x7F;
                WorkshopModel b = new WorkshopModel(p);
                b.Enqueue(Craft.DigClay, 1);
                ulong before = b.Digest();
                try { S5Fixture.Load(b, copy); }
                catch (InvalidDataException)
                {
                    rejected++;
                    Assert.Equal(before, b.Digest());
                }
            }
            Assert.True(rejected > 0);
        }

        [Fact]
        public void WorkshopParams_ValidateRejectsBadRecipes()
        {
            Action<WorkshopParams>[] bad =
            {
                p => p.QueueCap = 0,
                p => p.MaxBatchesPerOrder = 0,
                p => p.OrderTimeoutDays = 0,
                p => p.Job[0] = 0,
                p => p.Job[0] = Job.Count + 1,
                p => p.Workers[0] = 0,
                p => p.Days[0] = 0,
                p => p.OutQty[0] = 0,
                p => p.OutKind[0] = ResourceKind.ExtendedCount,
                p => p.In1Kind[Craft.SawLumber] = WorkshopParams.NoKind,
                p => p.In2Kind[Craft.SawLumber] = p.In1Kind[Craft.SawLumber],
                p => p.OutKind[Craft.SawLumber] = p.In1Kind[Craft.SawLumber],
                p => p.In1Qty[Craft.SawLumber] = 0,
                p => p.Target[0] = -1,
            };
            foreach (Action<WorkshopParams> t in bad)
            {
                WorkshopParams p = S5Fixture.Workshop();
                t(p);
                Assert.Throws<ArgumentException>(() => p.Validate());
            }
            S5Fixture.Workshop().Validate();
        }

        [Fact]
        public void WorkshopParams_FingerprintTracksEveryRecipeField()
        {
            ulong baseline = S5Fixture.Workshop().Fingerprint();
            Action<WorkshopParams>[] tweaks =
            {
                p => p.QueueCap--,
                p => p.MaxBatchesPerOrder--,
                p => p.OrderTimeoutDays++,
                p => p.MinSkill[0]++,
                p => p.Workers[0]++,
                p => p.Days[0]++,
                p => p.OutQty[0]++,
                p => p.Target[0]++,
                p => p.In1Qty[Craft.SawLumber]++,
                p => p.In2Qty[Craft.FireBrick]++,
            };
            foreach (Action<WorkshopParams> t in tweaks)
            {
                WorkshopParams p = S5Fixture.Workshop();
                t(p);
                Assert.NotEqual(baseline, p.Fingerprint());
            }
        }

        [Fact]
        public void SameInputs_GiveIdenticalDigests()
        {
            PopulationModel pop = Pop();
            WorkshopParams p = Params(q => q.Target[Craft.GatherTimber] = 40000);
            WorkshopModel a = new WorkshopModel(p);
            WorkshopModel b = new WorkshopModel(p);
            ResourceModel ra = Resources();
            ResourceModel rb = Resources();
            for (int day = 0; day < 30; day++)
            {
                a.StepDay(ra, pop, Crew(Job.Forestry, 1, 2, 3));
                b.StepDay(rb, pop, Crew(Job.Forestry, 1, 2, 3));
            }
            Assert.Equal(a.Digest(), b.Digest());
            Assert.Equal(ra.Digest(), rb.Digest());
        }
    }
}
