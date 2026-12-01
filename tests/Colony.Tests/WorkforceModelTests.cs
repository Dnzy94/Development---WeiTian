using System;
using System.IO;
using Colony.Core.Agriculture;
using Colony.Core.Needs;
using Colony.Core.Workforce;
using Xunit;

namespace Colony.Tests
{
    public class WorkforceModelTests
    {
        private static HealthRig Rig(ulong seed)
        {
            HealthRig rig = HealthRig.Create(seed, HealthFixture.Params());
            rig.Step(HealthRig.Calm);
            return rig;
        }

        private static WorkforceModel Model(HealthRig rig, Action<WorkforceParams> tweak)
        {
            WorkforceParams p = S5Fixture.Workforce();
            if (tweak != null) tweak(p);
            return new WorkforceModel(p, rig.Pop, rig.Needs, rig.Health);
        }

        private static void ZeroQuotas(WorkforceModel m)
        {
            for (int j = 1; j <= Job.Count; j++) Assert.True(m.SetQuota(j, 0));
        }

        private static int FitFree(HealthRig rig, WorkforceModel m)
        {
            int n = 0;
            for (int id = 1; id <= rig.Pop.PersonCount; id++)
            {
                if (rig.Pop.JobOf(id) == Job.None && !m.IsReserved(id) && m.IsFit(id)) n++;
            }
            return n;
        }

        [Fact]
        public void Constructor_ValidatesArgumentsAndParams()
        {
            HealthRig rig = Rig(1);
            WorkforceParams p = S5Fixture.Workforce();
            Assert.Throws<ArgumentNullException>(() => new WorkforceModel(null, rig.Pop, rig.Needs, rig.Health));
            Assert.Throws<ArgumentNullException>(() => new WorkforceModel(p, null, rig.Needs, rig.Health));
            Assert.Throws<ArgumentNullException>(() => new WorkforceModel(p, rig.Pop, null, rig.Health));
            Assert.Throws<ArgumentNullException>(() => new WorkforceModel(p, rig.Pop, rig.Needs, null));
            p.MinHealth = 2000;
            Assert.Throws<ArgumentException>(() => new WorkforceModel(p, rig.Pop, rig.Needs, rig.Health));
        }

        [Fact]
        public void NewModel_StartsWithDefaultQuotasAndPriorities()
        {
            HealthRig rig = Rig(1);
            WorkforceParams p = S5Fixture.Workforce();
            WorkforceModel m = Model(rig, null);
            for (int j = 1; j <= Job.Count; j++)
            {
                Assert.Equal(p.DefaultQuota[j - 1], m.Quota(j));
                Assert.Equal(p.DefaultPriority[j - 1], m.Priority(j));
            }
            Assert.Equal(0, m.ProcessedDays);
            Assert.Throws<ArgumentOutOfRangeException>(() => m.Quota(0));
            Assert.Throws<ArgumentOutOfRangeException>(() => m.Priority(Job.Count + 1));
        }

        [Fact]
        public void SetQuotaAndPriority_AcceptValidAndCountRejections()
        {
            WorkforceModel m = Model(Rig(1), null);
            Assert.True(m.SetQuota(Job.Farming, 5));
            Assert.Equal(5, m.Quota(Job.Farming));
            Assert.True(m.SetPriority(Job.Mining, 7));
            Assert.Equal(7, m.Priority(Job.Mining));
            Assert.False(m.SetQuota(0, 1));
            Assert.False(m.SetQuota(Job.Count + 1, 1));
            Assert.False(m.SetQuota(Job.Farming, -1));
            Assert.False(m.SetQuota(Job.Farming, WorkforceParams.MaxQuota + 1));
            Assert.False(m.SetPriority(Job.Farming, 0));
            Assert.False(m.SetPriority(Job.Farming, WorkforceParams.MaxPriority + 1));
            Assert.Equal(6, m.Rejected);
            Assert.Equal(5, m.Quota(Job.Farming));
        }

        [Fact]
        public void AdjustDay_NeverExceedsQuotaAndOnlyAssignsFitWorkers()
        {
            HealthRig rig = Rig(3);
            WorkforceModel m = Model(rig, p => p.MaxMovesPerDay = 1000);
            m.AdjustDay();
            int assigned = 0;
            for (int j = 1; j <= Job.Count; j++)
            {
                Assert.True(m.Filled(j) <= m.Quota(j));
                assigned += m.Filled(j);
            }
            Assert.True(assigned > 0);
            for (int id = 1; id <= rig.Pop.PersonCount; id++)
            {
                if (rig.Pop.JobOf(id) == Job.None) continue;
                Assert.True(m.IsFit(id));
                Assert.False(m.IsReserved(id));
                Assert.Equal(AgeBand.Worker, rig.Needs.Band(id));
                Assert.True(rig.Pop.IsAlive(id));
            }
            Assert.Equal(assigned, m.LastMoves);
            Assert.Equal(1, m.ProcessedDays);
        }

        [Fact]
        public void AdjustDay_WithZeroQuotasLeavesEveryoneUnassigned()
        {
            HealthRig rig = Rig(3);
            WorkforceModel m = Model(rig, null);
            ZeroQuotas(m);
            m.AdjustDay();
            for (int id = 1; id <= rig.Pop.PersonCount; id++) Assert.Equal(Job.None, rig.Pop.JobOf(id));
            Assert.Equal(0, m.LastMoves);
            Assert.Equal(FitFree(rig, m), m.IdleWorkers);
        }

        [Fact]
        public void AdjustDay_FillsHigherPriorityJobFirstWhenWorkersAreScarce()
        {
            HealthRig rig = Rig(3);
            WorkforceModel m = Model(rig, p => p.MaxMovesPerDay = 1000);
            ZeroQuotas(m);
            int free = FitFree(rig, m);
            Assert.True(free >= 2);
            m.SetQuota(Job.Mining, WorkforceParams.MaxQuota);
            m.SetQuota(Job.Forestry, WorkforceParams.MaxQuota);
            m.SetPriority(Job.Mining, 1);
            m.SetPriority(Job.Forestry, 2);
            m.AdjustDay();
            Assert.Equal(Math.Min(free, WorkforceParams.MaxQuota), m.Filled(Job.Mining));
            Assert.Equal(Math.Min(Math.Max(0, free - WorkforceParams.MaxQuota), WorkforceParams.MaxQuota), m.Filled(Job.Forestry));

            HealthRig rig2 = Rig(3);
            WorkforceModel m2 = Model(rig2, p => p.MaxMovesPerDay = 1000);
            ZeroQuotas(m2);
            m2.SetQuota(Job.Mining, 1);
            m2.SetQuota(Job.Forestry, WorkforceParams.MaxQuota);
            m2.SetPriority(Job.Mining, 2);
            m2.SetPriority(Job.Forestry, 1);
            m2.AdjustDay();
            // 林业优先级更高且配额大于全部空闲人手：它先把人全部拿走，矿业一个也分不到。
            Assert.True(free < WorkforceParams.MaxQuota);
            Assert.Equal(free, m2.Filled(Job.Forestry));
            Assert.Equal(0, m2.Filled(Job.Mining));
        }

        [Fact]
        public void PriorityOrder_SortsByPriorityThenJobId()
        {
            WorkforceModel m = Model(Rig(1), null);
            for (int j = 1; j <= Job.Count; j++) m.SetPriority(j, 5);
            Assert.Equal(new[] { 1, 2, 3, 4, 5, 6 }, m.PriorityOrder());
            m.SetPriority(Job.Cooking, 1);
            m.SetPriority(Job.Textile, 9);
            Assert.Equal(new[] { 6, 1, 2, 3, 4, 5 }, m.PriorityOrder());
            m.SetPriority(Job.Farming, 9);
            Assert.Equal(new[] { 6, 2, 3, 4, 1, 5 }, m.PriorityOrder());
        }

        [Fact]
        public void AdjustDay_PicksTheHighestUtilityCandidate()
        {
            for (int job = 1; job <= Job.Count; job++)
            {
                HealthRig rig = Rig(5);
                WorkforceModel m = Model(rig, null);
                ZeroQuotas(m);
                m.SetQuota(job, 1);
                int expected = -1;
                long best = -1;
                for (int id = 1; id <= rig.Pop.PersonCount; id++)
                {
                    if (!m.IsFit(id) || m.IsReserved(id)) continue;
                    long u = m.Utility(id, job);
                    if (u > best) { best = u; expected = id; }
                }
                m.AdjustDay();
                if (expected < 0) { Assert.Equal(0, m.Filled(job)); continue; }
                Assert.Equal(1, m.Filled(job));
                Assert.Equal(job, rig.Pop.JobOf(expected));
            }
        }

        [Fact]
        public void Utility_WeightsSkillStaminaAndHealth()
        {
            HealthRig rig = Rig(5);
            WorkforceParams p = S5Fixture.Workforce();
            WorkforceModel m = Model(rig, null);
            int id = 1;
            long expected = (long)rig.Pop.Skill(id, 0) * p.SkillWeight + (long)rig.Pop.Stamina(id) * p.StaminaWeight + (long)rig.Pop.Health(id) * p.HealthWeight;
            Assert.Equal(expected, m.Utility(id, Job.Farming));
            WorkforceModel skillOnly = Model(rig, q => { q.SkillWeight = 1000; q.StaminaWeight = 0; q.HealthWeight = 0; });
            Assert.Equal((long)rig.Pop.Skill(id, 2) * 1000, skillOnly.Utility(id, Job.Mining));
        }

        [Fact]
        public void MinSkill_BlocksUnderSkilledWorkers()
        {
            HealthRig rig = Rig(5);
            WorkforceModel m = Model(rig, q => { q.MinSkill[Job.Crafting - 1] = 1000; q.MaxMovesPerDay = 1000; });
            m.SetQuota(Job.Crafting, 10);
            m.AdjustDay();
            for (int id = 1; id <= rig.Pop.PersonCount; id++)
            {
                if (rig.Pop.JobOf(id) == Job.Crafting) Assert.True(rig.Pop.Skill(id, Job.Crafting - 1) >= 1000);
            }
        }

        [Fact]
        public void MaxMovesPerDay_LimitsNewAssignmentsAndLaterDaysContinue()
        {
            HealthRig rig = Rig(3);
            WorkforceModel m = Model(rig, q => q.MaxMovesPerDay = 2);
            m.AdjustDay();
            Assert.Equal(2, m.LastMoves);
            int total = 2;
            for (int day = 0; day < 30; day++)
            {
                m.AdjustDay();
                Assert.True(m.LastMoves <= 2);
                total += m.LastMoves;
            }
            Assert.Equal(total, m.TotalMoves);
            int filled = 0;
            for (int j = 1; j <= Job.Count; j++) filled += m.Filled(j);
            Assert.True(filled > 2);
        }

        [Fact]
        public void MaxMovesZero_NeverAssigns()
        {
            HealthRig rig = Rig(3);
            WorkforceModel m = Model(rig, q => q.MaxMovesPerDay = 0);
            for (int i = 0; i < 5; i++) m.AdjustDay();
            for (int id = 1; id <= rig.Pop.PersonCount; id++) Assert.Equal(Job.None, rig.Pop.JobOf(id));
        }

        [Fact]
        public void LoweringAQuota_ReleasesTheLowestUtilityWorkersFirst()
        {
            HealthRig rig = Rig(3);
            WorkforceModel m = Model(rig, q => q.MaxMovesPerDay = 1000);
            m.SetQuota(Job.Farming, 6);
            m.AdjustDay();
            int before = m.Filled(Job.Farming);
            Assert.True(before >= 3);
            int[] farmers = m.FitWorkersOf(Job.Farming);
            m.SetQuota(Job.Farming, 2);
            m.AdjustDay();
            Assert.Equal(2, m.Filled(Job.Farming));
            long minKept = long.MaxValue;
            long maxReleased = long.MinValue;
            foreach (int id in farmers)
            {
                long u = m.Utility(id, Job.Farming);
                if (rig.Pop.JobOf(id) == Job.Farming) { if (u < minKept) minKept = u; }
                else { if (u > maxReleased) maxReleased = u; }
            }
            Assert.True(minKept >= maxReleased);
            Assert.True(m.LastReleased >= before - 2);
        }

        [Fact]
        public void UnfitWorkers_AreReleasedByAStricterModel()
        {
            HealthRig rig = Rig(3);
            WorkforceModel loose = Model(rig, q => q.MaxMovesPerDay = 1000);
            loose.AdjustDay();
            int assigned = 0;
            for (int j = 1; j <= Job.Count; j++) assigned += loose.Filled(j);
            Assert.True(assigned > 0);
            WorkforceModel strict = Model(rig, q => q.MinHealth = 1000);
            bool anyFit = false;
            for (int id = 1; id <= rig.Pop.PersonCount; id++) { if (strict.IsFit(id)) anyFit = true; }
            strict.AdjustDay();
            if (!anyFit)
            {
                for (int id = 1; id <= rig.Pop.PersonCount; id++) Assert.Equal(Job.None, rig.Pop.JobOf(id));
                Assert.Equal(assigned, strict.LastReleased);
            }
            else
            {
                for (int id = 1; id <= rig.Pop.PersonCount; id++) { if (rig.Pop.JobOf(id) != Job.None) Assert.True(strict.IsFit(id)); }
            }
        }

        [Fact]
        public void IsFit_RequiresWorkerAgeAndThresholds()
        {
            HealthRig rig = Rig(7);
            WorkforceParams p = S5Fixture.Workforce();
            for (int id = 1; id <= rig.Pop.PersonCount; id++)
            {
                bool expected = rig.Pop.IsAlive(id) && rig.Needs.Band(id) == AgeBand.Worker
                    && rig.Pop.Health(id) >= p.MinHealth && rig.Pop.Stamina(id) >= p.MinStamina
                    && rig.Health.TotalSeverity(id) <= p.MaxSickSeverity;
                Assert.Equal(expected, WorkforceModel.IsFit(p, rig.Pop, rig.Needs, rig.Health, id));
            }
            bool sawChildOrElder = false;
            for (int id = 1; id <= rig.Pop.PersonCount; id++)
            {
                if (rig.Needs.Band(id) != AgeBand.Worker) { sawChildOrElder = true; Assert.False(WorkforceModel.IsFit(p, rig.Pop, rig.Needs, rig.Health, id)); }
            }
            Assert.True(sawChildOrElder);
        }

        [Fact]
        public void CareReserve_KeepsWorkersOutOfJobs()
        {
            HealthRig rig = Rig(7);
            WorkforceModel off = Model(rig, q => q.CareReserve = 0);
            for (int id = 1; id <= rig.Pop.PersonCount; id++) Assert.False(off.IsReserved(id));
            WorkforceModel on = Model(rig, q => { q.CareLoadPermille = 0; q.CareReserve = 1; q.MaxMovesPerDay = 1000; });
            int reserved = 0;
            for (int id = 1; id <= rig.Pop.PersonCount; id++) { if (on.IsReserved(id)) reserved++; }
            Assert.True(reserved > 0);
            Assert.True(reserved <= rig.Pop.HouseholdCount);
            on.AdjustDay();
            for (int id = 1; id <= rig.Pop.PersonCount; id++)
            {
                if (on.IsReserved(id)) Assert.Equal(Job.None, rig.Pop.JobOf(id));
            }
            Assert.Throws<ArgumentOutOfRangeException>(() => on.IsReserved(0));
        }

        [Fact]
        public void IdleWorkers_CountsFitUnassignedUnreservedPeople()
        {
            HealthRig rig = Rig(3);
            WorkforceModel m = Model(rig, q => q.MaxMovesPerDay = 1000);
            int before = m.IdleWorkers;
            Assert.Equal(FitFree(rig, m), before);
            m.AdjustDay();
            Assert.Equal(FitFree(rig, m), m.IdleWorkers);
            Assert.True(m.IdleWorkers <= before);
        }

        [Fact]
        public void AdjustDay_IsDeterministicForTheSameSeed()
        {
            HealthRig a = Rig(11);
            HealthRig b = Rig(11);
            WorkforceModel ma = Model(a, null);
            WorkforceModel mb = Model(b, null);
            for (int day = 0; day < 20; day++) { ma.AdjustDay(); mb.AdjustDay(); }
            Assert.Equal(ma.Digest(), mb.Digest());
            for (int id = 1; id <= a.Pop.PersonCount; id++) Assert.Equal(a.Pop.JobOf(id), b.Pop.JobOf(id));
        }

        [Fact]
        public void AdjustDay_DiffersAcrossSeeds()
        {
            bool differs = false;
            for (ulong seed = 20; seed < 26 && !differs; seed++)
            {
                HealthRig a = Rig(seed);
                HealthRig b = Rig(seed + 100);
                WorkforceModel ma = Model(a, q => q.MaxMovesPerDay = 1000);
                WorkforceModel mb = Model(b, q => q.MaxMovesPerDay = 1000);
                ma.AdjustDay();
                mb.AdjustDay();
                int n = Math.Min(a.Pop.PersonCount, b.Pop.PersonCount);
                for (int id = 1; id <= n; id++) { if (a.Pop.JobOf(id) != b.Pop.JobOf(id)) differs = true; }
                if (a.Pop.PersonCount != b.Pop.PersonCount) differs = true;
            }
            Assert.True(differs);
        }

        [Fact]
        public void FarmLabor_SharesTheFarmerPoolAcrossFieldOwners()
        {
            HealthRig rig = Rig(3);
            WorkforceModel m = Model(rig, q => q.MaxMovesPerDay = 1000);
            m.SetQuota(Job.Farming, 5);
            m.AdjustDay();
            int farmers = m.FitWorkersOf(Job.Farming).Length;
            Assert.True(farmers > 0);
            AgriRig agri = AgriRig.Create(7, 3, null);
            int[] labor = m.FarmLabor(agri.M, 4);
            Assert.Equal(AgricultureModel.LaborPoolCount, labor.Length); // ADR-0045：一个聚落劳动池，不再按家户拆分
            long sum = 0;
            for (int h = 0; h < labor.Length; h++) { Assert.True(labor[h] >= 0); sum += labor[h]; }
            Assert.Equal(farmers * 4L, sum);
            Assert.Equal(labor, m.FarmLabor(agri.M, 4));
            Assert.Throws<ArgumentNullException>(() => m.FarmLabor(null, 4));
        }

        [Fact]
        public void FarmLabor_IsZeroWithoutFarmers()
        {
            HealthRig rig = Rig(3);
            WorkforceModel m = Model(rig, null);
            ZeroQuotas(m);
            m.AdjustDay();
            AgriRig agri = AgriRig.Create(4, 2, null);
            int[] labor = m.FarmLabor(agri.M, 4);
            for (int h = 0; h < labor.Length; h++) Assert.Equal(0, labor[h]);
        }

        [Fact]
        public void SerializeRoundTrip_RestoresStateAndIsStable()
        {
            HealthRig rig = Rig(3);
            WorkforceModel a = Model(rig, null);
            a.SetQuota(Job.Mining, 4);
            a.SetPriority(Job.Mining, 1);
            a.SetQuota(Job.Count + 1, 1);
            for (int i = 0; i < 6; i++) a.AdjustDay();
            byte[] bytes = S5Fixture.Save(a);
            WorkforceModel b = Model(rig, null);
            S5Fixture.Load(b, bytes);
            Assert.Equal(a.Digest(), b.Digest());
            Assert.Equal(bytes, S5Fixture.Save(b));
            Assert.Equal(a.Quota(Job.Mining), b.Quota(Job.Mining));
            Assert.Equal(a.TotalMoves, b.TotalMoves);
            Assert.Equal(a.Rejected, b.Rejected);
        }

        [Fact]
        public void Load_RejectsOutOfRangeQuotaPriorityAndCounters()
        {
            HealthRig rig = Rig(3);
            WorkforceModel a = Model(rig, null);
            byte[] good = S5Fixture.Save(a);
            int rejected = 0;
            for (int i = 0; i < good.Length; i++)
            {
                byte[] copy = (byte[])good.Clone();
                copy[i] ^= 0x80;
                WorkforceModel b = Model(rig, null);
                try
                {
                    S5Fixture.Load(b, copy);
                    for (int j = 1; j <= Job.Count; j++)
                    {
                        Assert.InRange(b.Quota(j), 0, WorkforceParams.MaxQuota);
                        Assert.InRange(b.Priority(j), 1, WorkforceParams.MaxPriority);
                    }
                }
                catch (InvalidDataException) { rejected++; }
            }
            Assert.True(rejected > 0);
        }

        [Fact]
        public void Load_FailureLeavesTheModelUntouched()
        {
            HealthRig rig = Rig(3);
            WorkforceModel a = Model(rig, null);
            a.AdjustDay();
            byte[] good = S5Fixture.Save(a);
            for (int i = 0; i < good.Length; i++)
            {
                byte[] copy = (byte[])good.Clone();
                copy[i] ^= 0x80;
                WorkforceModel b = Model(rig, null);
                b.SetQuota(Job.Farming, 9);
                ulong before = b.Digest();
                try { S5Fixture.Load(b, copy); }
                catch (InvalidDataException) { Assert.Equal(before, b.Digest()); }
            }
        }

        [Fact]
        public void WorkforceParams_ValidateRejectsBadValuesAndFingerprintTracksFields()
        {
            Action<WorkforceParams>[] bad =
            {
                p => p.DefaultQuota[0] = -1,
                p => p.DefaultQuota[0] = WorkforceParams.MaxQuota + 1,
                p => p.DefaultPriority[0] = 0,
                p => p.DefaultPriority[0] = WorkforceParams.MaxPriority + 1,
                p => p.MinSkill[0] = 1001,
                p => p.MinHealth = -1,
                p => p.MinStamina = 1001,
                p => p.MaxSickSeverity = 1001,
                p => p.CareLoadPermille = 100001,
                p => p.CareReserve = 9,
                p => p.MaxMovesPerDay = 1001,
                p => p.SkillWeight = 1001,
                p => p.StaminaWeight = -1,
                p => p.HealthWeight = 1001,
            };
            foreach (Action<WorkforceParams> t in bad)
            {
                WorkforceParams p = S5Fixture.Workforce();
                t(p);
                Assert.Throws<ArgumentException>(() => p.Validate());
            }
            ulong baseline = S5Fixture.Workforce().Fingerprint();
            Action<WorkforceParams>[] good =
            {
                p => p.DefaultQuota[1]++,
                p => p.DefaultPriority[2]++,
                p => p.MinSkill[3] = 7,
                p => p.MinHealth++,
                p => p.MinStamina++,
                p => p.MaxSickSeverity++,
                p => p.CareLoadPermille++,
                p => p.CareReserve++,
                p => p.MaxMovesPerDay++,
                p => p.SkillWeight++,
                p => p.StaminaWeight++,
                p => p.HealthWeight++,
            };
            foreach (Action<WorkforceParams> t in good)
            {
                WorkforceParams p = S5Fixture.Workforce();
                t(p);
                Assert.NotEqual(baseline, p.Fingerprint());
            }
        }
    }
}
