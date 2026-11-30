using System;
using Colony.Core.Needs;
using Colony.Core.Population;
using Colony.Core.Spatial;
using Colony.Core.Workforce;
using Xunit;

namespace Colony.Tests
{
    /// <summary>空间化的岗位匹配：近处优先、技能与距离的权衡、优先级、照料名额、稳定性、决策诊断、确定性。</summary>
    public class SpatialWorkforceTests
    {
        private static HealthRig Rig(ulong seed)
        {
            HealthRig rig = HealthRig.Create(seed, HealthFixture.Params());
            rig.Step(HealthRig.Calm);
            return rig;
        }

        private static SpatialModel Space(HealthRig rig)
        {
            return new SpatialModel(S51Fixture.Spatial(), S51Fixture.Terrain(rig.Seed), rig.Pop.HouseholdCount);
        }

        private static WorkforceModel Model(HealthRig rig, SpatialModel space, int distanceWeight, Action<WorkforceParams> tweak)
        {
            WorkforceParams p = S5Fixture.Workforce();
            p.MaxMovesPerDay = 1000;
            if (tweak != null) tweak(p);
            return space == null
                ? new WorkforceModel(p, rig.Pop, rig.Needs, rig.Health)
                : new WorkforceModel(p, rig.Pop, rig.Needs, rig.Health, space, distanceWeight);
        }

        private static void ZeroQuotas(WorkforceModel m)
        {
            for (int j = 1; j <= Job.Count; j++) Assert.True(m.SetQuota(j, 0));
        }

        /// <summary>期望的人选：在可选的人里按（效用高、编号小）。效用函数由调用方给。</summary>
        private static int Expected(HealthRig rig, WorkforceModel probe, Func<int, long> score)
        {
            int best = -1;
            long bestScore = long.MinValue;
            for (int id = 1; id <= rig.Pop.PersonCount; id++)
            {
                if (rig.Pop.JobOf(id) != Job.None || probe.IsReserved(id) || !probe.IsFit(id)) continue;
                long s = score(id);
                if (s > bestScore) { best = id; bestScore = s; }
            }
            return best;
        }

        private static int AssignedTo(HealthRig rig, int job)
        {
            for (int id = 1; id <= rig.Pop.PersonCount; id++) { if (rig.Pop.JobOf(id) == job) return id; }
            return -1;
        }

        [Fact]
        public void DistanceTo_IsTheGridDistanceFromHomeToWorkplace_AndMinusOneWithoutSpace()
        {
            HealthRig rig = Rig(3);
            SpatialModel space = Space(rig);
            WorkforceModel m = Model(rig, space, 1000, null);
            WorkforceModel plain = Model(rig, null, 0, null);
            Assert.True(m.HasSpatial);
            Assert.False(plain.HasSpatial);
            for (int id = 1; id <= rig.Pop.PersonCount; id++)
            {
                for (int job = 1; job <= Job.Count; job++)
                {
                    int expected = GridMetric.Distance(space.Width, space.HomeCell(rig.Pop.HouseholdOf(id)), space.WorkplaceCell(job));
                    Assert.Equal(expected, m.DistanceTo(id, job));
                    Assert.Equal(-1, plain.DistanceTo(id, job));
                }
            }
        }

        [Fact]
        public void Utility_SubtractsTheDistancePenaltyOnTopOfTheS5Formula()
        {
            HealthRig rig = Rig(3);
            SpatialModel space = Space(rig);
            WorkforceModel m = Model(rig, space, 700, null);
            WorkforceModel plain = Model(rig, null, 0, null);
            for (int id = 1; id <= rig.Pop.PersonCount; id++)
            {
                for (int job = 1; job <= Job.Count; job++)
                    Assert.Equal(plain.Utility(id, job) - 700L * m.DistanceTo(id, job), m.Utility(id, job));
            }
            Assert.Throws<ArgumentOutOfRangeException>(() => Model(rig, space, -1, null));
        }

        [Fact]
        public void ZeroDistanceWeight_BehavesLikeTheS5Matching()
        {
            for (int job = 1; job <= Job.Count; job++)
            {
                HealthRig a = Rig(5);
                HealthRig b = Rig(5);
                WorkforceModel spatial = Model(a, Space(a), 0, null);
                WorkforceModel plain = Model(b, null, 0, null);
                ZeroQuotas(spatial);
                ZeroQuotas(plain);
                spatial.SetQuota(job, 2);
                plain.SetQuota(job, 2);
                spatial.AdjustDay();
                plain.AdjustDay();
                for (int id = 1; id <= a.Pop.PersonCount; id++) Assert.Equal(b.Pop.JobOf(id), a.Pop.JobOf(id));
            }
        }

        [Fact]
        public void NearestSuitableWorker_WinsWhenDistanceDominatesTheScore()
        {
            for (int job = 1; job <= Job.Count; job++)
            {
                HealthRig rig = Rig(5);
                SpatialModel space = Space(rig);
                WorkforceModel m = Model(rig, space, 1000000, null);
                WorkforceModel plain = Model(rig, null, 0, null);
                ZeroQuotas(m);
                m.SetQuota(job, 1);
                int expected = Expected(rig, m, id => -(long)m.DistanceTo(id, job) * 1000000000L + plain.Utility(id, job));
                m.AdjustDay();
                Assert.Equal(expected, AssignedTo(rig, job));
                Assert.Equal(1, m.Filled(job));
            }
        }

        [Fact]
        public void SkillVersusDistance_TheWeightDecidesWhoWins()
        {
            HealthRig rig = Rig(5);
            SpatialModel space = Space(rig);
            int job = Job.Mining;
            WorkforceModel skillFirst = Model(rig, space, 0, null);
            WorkforceModel distanceFirst = Model(rig, space, 1000000, null);
            ZeroQuotas(skillFirst);
            skillFirst.SetQuota(job, 1);
            int bySkill = Expected(rig, skillFirst, id => skillFirst.Utility(id, job));
            int byDistance = Expected(rig, skillFirst, id => distanceFirst.Utility(id, job));
            Assert.True(bySkill > 0 && byDistance > 0);
            // 极端权重下各自选各自的最优人选；中间权重下选出的人必然是两个目标之间的折中（效用最高者）
            skillFirst.AdjustDay();
            Assert.Equal(bySkill, AssignedTo(rig, job));
            HealthRig rig2 = Rig(5);
            WorkforceModel far = Model(rig2, Space(rig2), 1000000, null);
            ZeroQuotas(far);
            far.SetQuota(job, 1);
            far.AdjustDay();
            Assert.Equal(byDistance, AssignedTo(rig2, job));
            for (int weight = 0; weight <= 60000; weight += 10000)
            {
                HealthRig r = Rig(5);
                WorkforceModel m = Model(r, Space(r), weight, null);
                ZeroQuotas(m);
                m.SetQuota(job, 1);
                int expected = Expected(r, m, id => m.Utility(id, job));
                m.AdjustDay();
                Assert.Equal(expected, AssignedTo(r, job));
            }
        }

        [Fact]
        public void EqualScores_ResolveToTheLowerPersonId()
        {
            HealthRig rig = Rig(5);
            SpatialModel space = Space(rig);
            // 技能、体力、健康权重都为 0 不被允许，只留 1 点体力权重，并让距离权重为 0：效用几乎全相等的人之间编号小的先
            WorkforceModel m = Model(rig, space, 0, p => { p.SkillWeight = 0; p.StaminaWeight = 1; p.HealthWeight = 0; });
            ZeroQuotas(m);
            m.SetQuota(Job.Forestry, 1);
            int expected = Expected(rig, m, id => m.Utility(id, Job.Forestry));
            m.AdjustDay();
            Assert.Equal(expected, AssignedTo(rig, Job.Forestry));
            int chosenStamina = rig.Pop.Stamina(expected);
            for (int id = 1; id < expected; id++)
            {
                if (m.IsFit(id) && !m.IsReserved(id) && rig.Pop.JobOf(id) == Job.None) Assert.True(rig.Pop.Stamina(id) < chosenStamina);
            }
        }

        [Fact]
        public void HigherPriorityJobs_AreFilledFirstWhenWorkersAreScarce()
        {
            HealthRig rig = Rig(3);
            SpatialModel space = Space(rig);
            WorkforceModel m = Model(rig, space, 15000, null);
            ZeroQuotas(m);
            int free = 0;
            for (int id = 1; id <= rig.Pop.PersonCount; id++) { if (m.IsFit(id) && !m.IsReserved(id)) free++; }
            Assert.True(free >= 2);
            m.SetQuota(Job.Crafting, WorkforceParams.MaxQuota);
            m.SetQuota(Job.Textile, WorkforceParams.MaxQuota);
            m.SetPriority(Job.Crafting, 2);
            m.SetPriority(Job.Textile, 1);
            m.AdjustDay();
            Assert.Equal(free, m.Filled(Job.Textile));
            Assert.Equal(0, m.Filled(Job.Crafting));
        }

        [Fact]
        public void HouseholdConstraints_StillHoldWithDistance()
        {
            HealthRig rig = Rig(7);
            SpatialModel space = Space(rig);
            WorkforceModel m = Model(rig, space, 15000, p => { p.CareLoadPermille = 0; p.CareReserve = 1; });
            int reserved = 0;
            for (int id = 1; id <= rig.Pop.PersonCount; id++) { if (m.IsReserved(id)) reserved++; }
            Assert.True(reserved > 0);
            m.AdjustDay();
            for (int id = 1; id <= rig.Pop.PersonCount; id++)
            {
                if (m.IsReserved(id)) Assert.Equal(Job.None, rig.Pop.JobOf(id));
                if (rig.Pop.JobOf(id) != Job.None)
                {
                    Assert.True(m.IsFit(id));
                    Assert.Equal(AgeBand.Worker, rig.Needs.Band(id));
                }
            }
        }

        [Fact]
        public void SuitableExistingWorkers_AreNeverReshuffled()
        {
            HealthRig rig = Rig(3);
            SpatialModel space = Space(rig);
            WorkforceModel first = Model(rig, space, 0, null);
            first.AdjustDay();
            int[] before = new int[rig.Pop.PersonCount + 1];
            for (int id = 1; id <= rig.Pop.PersonCount; id++) before[id] = rig.Pop.JobOf(id);
            // 同一批人、同一份配额：第二天什么都不动
            first.AdjustDay();
            Assert.Equal(0, first.LastReleased);
            Assert.Equal(0, first.LastMoves);
            // 换成一个把距离看得极重的模型：已有的、仍然合适的人不会因为别人更近而被换掉
            WorkforceModel strict = Model(rig, space, 1000000, null);
            strict.AdjustDay();
            Assert.Equal(0, strict.LastReleased);
            for (int id = 1; id <= rig.Pop.PersonCount; id++) Assert.Equal(before[id], rig.Pop.JobOf(id));
        }

        [Fact]
        public void ReducingAQuota_ReleasesTheWorkersWithTheLowestScoreIncludingDistance()
        {
            HealthRig rig = Rig(3);
            SpatialModel space = Space(rig);
            WorkforceModel m = Model(rig, space, 20000, null);
            ZeroQuotas(m);
            m.SetQuota(Job.Farming, 6);
            m.AdjustDay();
            int[] farmers = m.FitWorkersOf(Job.Farming);
            Assert.True(farmers.Length >= 3);
            m.SetQuota(Job.Farming, 2);
            m.AdjustDay();
            long minKept = long.MaxValue;
            long maxReleased = long.MinValue;
            foreach (int id in farmers)
            {
                long u = m.Utility(id, Job.Farming);
                if (rig.Pop.JobOf(id) == Job.Farming) { if (u < minKept) minKept = u; }
                else if (u > maxReleased) maxReleased = u;
            }
            Assert.Equal(2, m.Filled(Job.Farming));
            Assert.True(minKept >= maxReleased);
        }

        [Fact]
        public void Decisions_ExplainEveryAssignmentAndRelease()
        {
            HealthRig rig = Rig(3);
            SpatialModel space = Space(rig);
            WorkforceModel m = Model(rig, space, 15000, null);
            ZeroQuotas(m);
            m.SetQuota(Job.Farming, 4);
            m.SetQuota(Job.Mining, 2);
            m.AdjustDay();
            Assert.Equal(m.LastMoves + m.LastReleased, m.DecisionCount);
            Assert.True(m.DecisionCount > 0);
            for (int i = 0; i < m.DecisionCount; i++)
            {
                Assert.Equal(WorkforceModel.DecisionAssigned, m.DecisionKind(i));
                int person = m.DecisionPerson(i);
                int job = m.DecisionJob(i);
                Assert.Equal(job, rig.Pop.JobOf(person));
                Assert.Equal(m.DistanceTo(person, job), m.DecisionDistance(i));
                Assert.Equal(m.Utility(person, job), m.DecisionScore(i));
                Assert.True(m.DecisionCandidates(i) >= 1);
            }
            Assert.True(m.Filled(Job.Farming) + m.Filled(Job.Mining) > 1);
            m.SetQuota(Job.Farming, 1);
            m.SetQuota(Job.Mining, 0);
            m.AdjustDay();
            int overQuota = 0;
            for (int i = 0; i < m.DecisionCount; i++)
            {
                if (m.DecisionKind(i) == WorkforceModel.DecisionReleasedOverQuota)
                {
                    overQuota++;
                    Assert.Equal(Job.None, rig.Pop.JobOf(m.DecisionPerson(i)));
                    Assert.Equal(0, m.DecisionCandidates(i));
                }
            }
            Assert.True(overQuota > 0);
            Assert.Throws<ArgumentOutOfRangeException>(() => m.DecisionPerson(m.DecisionCount));
        }

        [Fact]
        public void Decisions_ExplainReleasesOfPeopleWhoNoLongerQualify()
        {
            HealthRig rig = Rig(3);
            SpatialModel space = Space(rig);
            WorkforceModel loose = Model(rig, space, 15000, null);
            ZeroQuotas(loose);
            loose.SetQuota(Job.Farming, 3);
            loose.AdjustDay();
            int assigned = 0;
            for (int j = 1; j <= Job.Count; j++) assigned += loose.Filled(j);
            Assert.True(assigned > 0);
            WorkforceModel strict = Model(rig, space, 15000, p => p.MinHealth = 1000);
            strict.AdjustDay();
            int unfit = 0;
            for (int i = 0; i < strict.DecisionCount; i++)
            {
                int kind = strict.DecisionKind(i);
                if (kind == WorkforceModel.DecisionReleasedUnfit) unfit++;
                if (kind != WorkforceModel.DecisionAssigned) Assert.Equal(Job.None, rig.Pop.JobOf(strict.DecisionPerson(i)));
            }
            Assert.True(unfit > 0);
        }

        [Fact]
        public void SpatialMatching_IsDeterministicForTheSameSeed()
        {
            HealthRig a = Rig(11);
            HealthRig b = Rig(11);
            WorkforceModel ma = Model(a, Space(a), 15000, null);
            WorkforceModel mb = Model(b, Space(b), 15000, null);
            for (int day = 0; day < 20; day++) { ma.AdjustDay(); mb.AdjustDay(); }
            Assert.Equal(ma.Digest(), mb.Digest());
            for (int id = 1; id <= a.Pop.PersonCount; id++) Assert.Equal(a.Pop.JobOf(id), b.Pop.JobOf(id));
        }
    }
}
