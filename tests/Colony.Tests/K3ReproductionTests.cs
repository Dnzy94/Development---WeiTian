using System;
using System.Collections.Generic;
using System.Linq;
using Colony.Core.Construction;
using Colony.Core.Kernel;
using Colony.Core.Lifecycle;
using Colony.Core.Population;
using Colony.Runtime;
using Xunit;

namespace Colony.Tests
{
    /// <summary>
    /// K3 伴侣生育（DD-013，ADR-0053）：只有同住、在世、育龄、健康的一对有效伴侣能生育；出生写入两条生父母；
    /// 家户人数不再限制出生；伴侣死亡时结束关系、保留历史；全部确定、可存读档。
    /// </summary>
    public class K3ReproductionTests
    {
        private static string Content { get { return RepoPaths.Combine("content"); } }

        private static void Certain(LifecycleParams p)
        {
            p.BirthChance10k = 10000;
            p.BirthSpacingDays = 0;
            p.BirthMinHealth = 0;
            p.FertileMinYears = 12;
            p.FertileMaxYears = 60;
        }

        private static void EndAll(S7Rig r)
        {
            for (int id = 1; id <= r.Pop.BornCount; id++) if (r.Kin.ActivePartner(id) != 0) r.Kin.EndPartner(id, 0, KinshipEnd.Separation);
        }

        private static int Eligible(S7Rig r, bool ignoreSpacing)
        {
            int n = 0;
            for (int h = 1; h <= r.Pop.HouseholdCount; h++) n += r.Life.EligibleMothers(h, ignoreSpacing).Count;
            return n;
        }

        // 1–3 资格

        [Fact]
        public void HousematesWithoutPartnership_DoNotReproduce()
        {
            S7Rig r = S7Rig.Create(5UL, Certain, HealthFixture.NoRisk(), 0);
            EndAll(r);                                   // 同户仍有育龄男女，但没有有效伴侣
            Assert.Equal(0, Eligible(r, true));
            r.Days(30);
            Assert.Equal(0, r.Life.BirthsTotal);
        }

        [Fact]
        public void PartnersInDifferentHouseholds_DoNotReproduce_AndAreNotMoved()
        {
            S7Rig r = S7Rig.Create(5UL, Certain, HealthFixture.NoRisk(), 0);
            EndAll(r);
            int woman = 0, man = 0;
            for (int id = 1; id <= r.Pop.BornCount; id++)
            {
                if (r.Pop.AgeDays(id) < 18 * 360) continue;
                if (r.Kin.SexOf(id) == BiologicalSex.Female && woman == 0) woman = id;
            }
            for (int id = 1; id <= r.Pop.BornCount; id++)
                if (r.Pop.AgeDays(id) >= 18 * 360 && r.Kin.SexOf(id) == BiologicalSex.Male && r.Pop.HouseholdOf(id) != r.Pop.HouseholdOf(woman) && man == 0) man = id;
            Assert.True(woman > 0 && man > 0);
            Assert.Equal(KinshipResult.Ok, r.Kin.AddPartner(woman, man, 0));
            int hw = r.Pop.HouseholdOf(woman), hm = r.Pop.HouseholdOf(man);
            r.Days(30);
            Assert.Equal(0, r.Life.BirthsTotal);
            Assert.Equal(hw, r.Pop.HouseholdOf(woman));  // 不自动搬家、不合并家户
            Assert.Equal(hm, r.Pop.HouseholdOf(man));
        }

        [Fact]
        public void ActivePartnersLivingTogether_AreEligible_AndHaveChildren()
        {
            S7Rig r = S7Rig.Create(5UL, Certain, HealthFixture.NoRisk(), 0);
            Assert.True(Eligible(r, false) > 0);
            r.Days(5);
            Assert.True(r.Life.BirthsTotal > 0);
        }

        // 4–7

        [Fact]
        public void PartnerDeath_EndsThePartnership_KeepsHistory_AndStopsEligibility()
        {
            S7Rig r = S7Rig.Create(6UL, delegate (LifecycleParams p) { p.AgeStartYears = 0; p.AgeHazard = 100000; p.BirthChance10k = 0; }, HealthFixture.NoRisk(), 0);
            int partners = 0;
            for (int i = 1; i <= r.Kin.Count; i++) if (r.Kin.TypeOf(i) == KinshipType.Partner) partners++;
            Assert.True(partners > 0);
            r.Days(60);
            int ended = 0;
            for (int i = 1; i <= r.Kin.Count; i++)
            {
                if (r.Kin.TypeOf(i) != KinshipType.Partner) continue;
                int a = r.Kin.SubjectOf(i), b = r.Kin.TargetOf(i);
                if (r.Pop.IsAlive(a) && r.Pop.IsAlive(b)) continue;
                Assert.False(r.Kin.IsActive(i));                          // 有一方死亡 → 关系结束
                Assert.Equal(KinshipEnd.Death, r.Kin.EndReasonOf(i));
                Assert.True(r.Kin.EndDayOf(i) >= r.Kin.StartDayOf(i));
                ended++;
                foreach (int s in new[] { a, b }) if (r.Pop.IsAlive(s)) Assert.Equal(0, r.Kin.ActivePartner(s)); // 在世一方没有有效伴侣
            }
            Assert.True(ended > 0);
            Assert.Equal(partners, Enumerable.Range(1, r.Kin.Count).Count(i => r.Kin.TypeOf(i) == KinshipType.Partner)); // 历史保留
        }

        [Fact]
        public void EndedPartnership_AgeAndHealth_AreRequired()
        {
            S7Rig ended = S7Rig.Create(5UL, Certain, HealthFixture.NoRisk(), 0);
            Assert.True(Eligible(ended, true) > 0);
            EndAll(ended);
            Assert.Equal(0, Eligible(ended, true));                    // 关系失效 → 不再有资格

            S7Rig old = S7Rig.Create(5UL, delegate (LifecycleParams p) { Certain(p); p.FertileMinYears = 60; p.FertileMaxYears = 60; }, HealthFixture.NoRisk(), 0,
                delegate (PopulationParams pp) { pp.AgeMinYears = 0; pp.AgeMaxYears = 50; });
            old.Days(20);
            Assert.Equal(0, old.Life.BirthsTotal);                     // 年龄不满足

            S7Rig weak = S7Rig.Create(5UL, delegate (LifecycleParams p) { Certain(p); p.BirthMinHealth = 1000; }, HealthFixture.NoRisk(), 0,
                delegate (PopulationParams pp) { pp.HealthMin = 600; pp.HealthMax = 990; });
            weak.Days(20);
            Assert.Equal(0, weak.Life.BirthsTotal);                    // 健康不满足
        }

        // 8 家户人数不限制出生

        [Fact]
        public void HouseholdSize_DoesNotBlockBirths()
        {
            S7Rig r = S7Rig.Create(5UL, delegate (LifecycleParams p) { Certain(p); p.HouseholdMax = 2; }, HealthFixture.NoRisk(), 0);
            r.Days(40);
            Assert.True(r.Life.BirthsTotal > 0);
            bool bigHousehold = false;
            for (int h = 1; h <= r.Pop.HouseholdCount; h++)
            {
                int alive = 0;
                for (int i = 0; i < r.Pop.HouseholdMemberCount(h); i++) if (r.Pop.IsAlive(r.Pop.HouseholdMemberAt(h, i))) alive++;
                if (alive > 10) bigHousehold = true;
            }
            Assert.True(bigHousehold, "满 10 人的家户仍然有出生");
        }

        // 9–14 新生儿

        [Fact]
        public void Newborns_JoinTheirParentsHousehold_WithExactlyTwoParents_AndDeterministicIdAndSex()
        {
            S7Rig r = S7Rig.Create(5UL, Certain, HealthFixture.NoRisk(), 0);
            int initial = r.Pop.BornCount;
            int relationsBefore = r.Kin.Count;
            r.Days(20);
            int births = r.Life.BirthsTotal;
            Assert.True(births > 0);
            Assert.Equal(initial + births, r.Pop.BornCount);
            Assert.Equal(relationsBefore + 2 * births, r.Kin.Count);    // 每个新生儿正好 2 条，没有重复
            for (int baby = initial + 1; baby <= r.Pop.BornCount; baby++)
            {
                int[] parents = r.Kin.BiologicalParents(baby);
                Assert.Equal(2, parents.Length);
                Assert.NotEqual(r.Kin.SexOf(parents[0]), r.Kin.SexOf(parents[1]));
                Assert.Equal(parents[0], r.Kin.ActivePartner(parents[1]) == parents[0] ? parents[0] : -1);
                foreach (int p in parents) Assert.Equal(r.Pop.HouseholdOf(p), r.Pop.HouseholdOf(baby)); // 加入父母的家户
                Assert.Equal(KinshipModel.SexFor(5UL, baby), r.Kin.SexOf(baby));                      // K1 键控性别
                Assert.True(r.Pop.AgeDays(baby) < 20 * 1 + 1);
                Assert.Equal(PopulationModel.NoJob, r.Pop.JobOf(baby));
                for (int k = 0; k < r.Pop.SkillCount; k++) Assert.Equal(0, r.Pop.Skill(baby, k));
            }
            S7Rig twin = S7Rig.Create(5UL, Certain, HealthFixture.NoRisk(), 0);
            twin.Days(20);
            Assert.Equal(r.Kin.Digest(), twin.Kin.Digest());           // 同种子：同样的孩子 ID、性别、父母
            Assert.Equal(r.Pop.Digest(), twin.Pop.Digest());
        }

        [Fact]
        public void ParentDeath_KeepsTheChildsParents()
        {
            S7Rig r = S7Rig.Create(5UL, Certain, HealthFixture.NoRisk(), 0);
            r.Days(10);
            int initial = r.Pop.PersonCount - r.Params.ReserveSlots;
            Dictionary<int, int[]> parentsOf = new Dictionary<int, int[]>();
            for (int baby = initial + 1; baby <= r.Pop.BornCount; baby++) parentsOf[baby] = r.Kin.BiologicalParents(baby);
            Assert.NotEmpty(parentsOf);
            // 之后的日子让所有人高龄死亡
            r.Params.AgeStartYears = 0;
            r.Params.AgeHazard = 100000;
            r.Days(60);
            bool someParentDead = false;
            foreach (KeyValuePair<int, int[]> kv in parentsOf)
            {
                Assert.Equal(kv.Value, r.Kin.BiologicalParents(kv.Key));
                foreach (int p in kv.Value) if (!r.Pop.IsAlive(p)) someParentDead = true;
            }
            Assert.True(someParentDead);
        }

        // 15–22 游戏装配：存档、确定性、住宅、其余居民不受影响

        private static PopulationSystem Pop(GameSession s)
        {
            foreach (ISystem sys in s.Simulation.Systems) { PopulationSystem p = sys as PopulationSystem; if (p != null) return p; }
            throw new InvalidOperationException();
        }

        [Fact]
        public void Game_UsesTheFamilyBirthChance_AndBirthsRecordParents()
        {
            GameSession s = new GameSession(Content, 3, "normal");
            LifecycleOracleView life = s.Simulation.Oracle.Get<LifecycleOracleView>();
            Assert.Equal(11, life.CoupleBirthChance10k);               // family.json reproduction.couple_chance_per_10k
            Assert.Equal(8, life.BirthChance10k);                      // 冻结的 lifecycle.json 不变
            PopulationModel pop = Pop(s).Model;
            KinshipModel kin = Pop(s).Kinship;
            int initial = pop.BornCount;
            int[] ages = new int[initial + 1];
            for (int id = 1; id <= initial; id++) ages[id] = pop.AgeDays(id);
            for (int d = 0; d < 5 * 360 && life.BirthsTotal == 0; d += 30) s.StepDays(30);
            Assert.True(life.BirthsTotal > 0);
            for (int baby = initial + 1; baby <= pop.BornCount; baby++)
            {
                int[] parents = kin.BiologicalParents(baby);
                Assert.Equal(2, parents.Length);
                Assert.True(parents.All(p => p <= initial || p < baby));
            }
        }

        [Fact]
        public void SaveLoad_KeepsBirthParents_AndContinuesIdentically()
        {
            GameSession a = new GameSession(Content, 12345, "normal");
            LifecycleOracleView life = a.Simulation.Oracle.Get<LifecycleOracleView>();
            for (int d = 0; d < 5 * 360 && life.BirthsTotal == 0; d += 30) a.StepDays(30);
            Assert.True(life.BirthsTotal > 0);
            GameSession b = new GameSession(Content, 12345, "normal");
            b.Load(a.Save());
            Assert.Equal(Pop(a).Kinship.Digest(), Pop(b).Kinship.Digest());
            Assert.Equal(a.StateHash(), b.StateHash());
            for (int id = 1; id <= Pop(a).Model.BornCount; id++) Assert.Equal(Pop(a).Kinship.BiologicalParents(id), Pop(b).Kinship.BiologicalParents(id));
            a.StepDays(360); b.StepDays(360);
            Assert.Equal(a.StateHash(), b.StateHash());
            Assert.Equal(Pop(a).Kinship.Digest(), Pop(b).Kinship.Digest());
        }

        [Fact]
        public void SameSeed_SameBirths_ExistingResidentsUntouched_HousingStillConsistent()
        {
            GameSession a = new GameSession(Content, 9, "hard"), b = new GameSession(Content, 9, "hard");
            PopulationModel pa = Pop(a).Model;
            int initial = pa.BornCount;
            PopulationModel direct = new PopulationModel(9, Pop(a).Parameters, pa.ReservedSlots);
            a.StepDays(3 * 360); b.StepDays(3 * 360);
            Assert.Equal(a.StateHash(), b.StateHash());
            Assert.Equal(Pop(a).Kinship.Digest(), Pop(b).Kinship.Digest());
            for (int id = 1; id <= initial; id++) Assert.Equal(direct.AgeDays(id) + 3 * 360, pa.IsAlive(id) ? pa.AgeDays(id) : direct.AgeDays(id) + 3 * 360); // 已有居民 ID 不变、年龄照常增长
            for (int id = initial + 1; id <= pa.BornCount; id++) Assert.Equal(KinshipModel.SexFor(9, id), Pop(a).Kinship.SexOf(id)); // 性别来自独立的键控随机域
            HousingPlayerView h = a.Simulation.Player.Get<HousingPlayerView>();
            h.Refresh();
            Assert.Equal(pa.AliveCount, h.HousedResidents);              // 新生儿住在父母的住宅里，超员只是状态
        }
    }
}
