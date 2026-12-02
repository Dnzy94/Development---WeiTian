using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Colony.Core.Construction;
using Colony.Core.Kernel;
using Colony.Core.Population;
using Colony.IO;
using Colony.Runtime;
using Xunit;

namespace Colony.Tests
{
    /// <summary>
    /// K2.1 开局家户重组（DD-012，ADR-0052；取代 K2.0 的"只在现有家户内部找关系"）：
    /// 从全体开局居民出发建立伴侣与生父母，并把居民重新分进固定数量、固定容量的开局家户。居民本身与家户数、住宅不变。
    /// </summary>
    public class K2FamilyTests
    {
        private static string Content { get { return RepoPaths.Combine("content"); } }
        private static readonly string[] Presets = { "easy", "normal", "hard" };
        private const int Capacity = 6;

        private static PopulationSystem Pop(GameSession s)
        {
            foreach (ISystem sys in s.Simulation.Systems) { PopulationSystem p = sys as PopulationSystem; if (p != null) return p; }
            throw new InvalidOperationException();
        }

        private static IEnumerable<GameSession> Sessions(int seeds)
        {
            foreach (string preset in Presets)
                for (ulong seed = 1; seed <= (ulong)seeds; seed++) yield return new GameSession(Content, seed, preset);
        }

        private static FamilyParams Family() { return FamilyParamFile.Read(Path.Combine(Content, "family.json"), 16, Capacity); }

        private static List<int> Members(PopulationModel pop, int h)
        {
            List<int> m = new List<int>();
            for (int i = 0; i < pop.HouseholdMemberCount(h); i++) m.Add(pop.HouseholdMemberAt(h, i));
            return m;
        }

        // 1–5 居民、家户数、住宅、容量

        [Fact]
        public void ResidentsHouseholdsAndHomesAreUnchanged_OnlyMembershipMoves()
        {
            foreach (GameSession s in Sessions(15))
            {
                PopulationSystem ps = Pop(s);
                PopulationModel pop = ps.Model;
                PopulationModel direct = new PopulationModel(s.Seed, ps.Parameters, pop.ReservedSlots);
                Assert.Equal(direct.BornCount, pop.BornCount);               // 1 人数
                Assert.Equal(direct.HouseholdCount, pop.HouseholdCount);     // 2 家户数
                for (int id = 1; id <= pop.BornCount; id++)
                {
                    Assert.Equal(direct.AgeDays(id), pop.AgeDays(id));       // ID、年龄、健康、体力、技能、岗位不变
                    Assert.Equal(direct.Health(id), pop.Health(id));
                    Assert.Equal(direct.Stamina(id), pop.Stamina(id));
                    Assert.Equal(direct.JobOf(id), pop.JobOf(id));
                    for (int k = 0; k < pop.SkillCount; k++) Assert.Equal(direct.Skill(id, k), pop.Skill(id, k));
                    Assert.Equal(KinshipModel.SexFor(s.Seed, id), ps.Kinship.SexOf(id));
                    Assert.InRange(pop.HouseholdOf(id), 1, pop.HouseholdCount); // 3 每人一个家户
                }
                int total = 0;
                for (int h = 1; h <= pop.HouseholdCount; h++)
                {
                    int n = pop.HouseholdMemberCount(h);
                    Assert.InRange(n, 1, Capacity);                           // 4、5 每户有人、不超过住宅容量
                    total += n;
                }
                Assert.Equal(pop.BornCount, total);
                HousingPlayerView housing = s.Simulation.Player.Get<HousingPlayerView>();
                housing.Refresh();
                Assert.Equal(pop.HouseholdCount, housing.HouseCount);         // 4 每户一间现有住宅（开局住宅数不变）
                Assert.Equal(0, housing.OvercrowdedHouseholds);
                for (int h = 1; h <= pop.HouseholdCount; h++) Assert.Equal(h - 1, housing.HomeOf(h));
            }
        }

        // 6–10 亲属与同住

        [Fact]
        public void PartnersLiveTogether_MinorsLiveWithTheirParents_RelationsAreConsistent()
        {
            int unresolved = 0, minors = 0;
            foreach (GameSession s in Sessions(30))
            {
                PopulationModel pop = Pop(s).Model;
                KinshipModel k = Pop(s).Kinship;
                FamilyReport report = Pop(s).FamilyReport;
                Assert.Equal(report.Partners + report.ParentLinks, k.Count);   // 6 规划的关系一条不少地写入
                for (int id = 1; id <= pop.BornCount; id++)
                {
                    int partner = k.ActivePartner(id);
                    if (partner != 0)
                    {
                        Assert.Equal(id, k.ActivePartner(partner));            // 7 不重复、对称
                        Assert.Equal(pop.HouseholdOf(id), pop.HouseholdOf(partner)); // 8 伴侣同住
                        Assert.NotEqual(k.SexOf(id), k.SexOf(partner));
                        Assert.True(pop.AgeDays(id) >= 18 * 360);
                    }
                    int[] parents = k.BiologicalParents(id);
                    foreach (int p in parents) Assert.True(pop.AgeDays(p) - pop.AgeDays(id) >= 16 * 360); // 父母年龄合理
                    if (pop.AgeDays(id) < 16 * 360)
                    {
                        minors++;
                        if (parents.Length == 0) unresolved++;
                        foreach (int p in parents) Assert.Equal(pop.HouseholdOf(id), pop.HouseholdOf(p)); // 9、10 未成年人与父母同住
                    }
                }
                foreach (int m in report.UnresolvedMinorIds) Assert.Empty(k.BiologicalParents(m));
                Assert.Empty(Enumerable.Range(1, pop.BornCount).Where(id => k.Guardians(id).Length > 0)); // 不自动创建监护
            }
            Assert.True(unresolved * 20 <= minors, "无生父母的未成年人 " + unresolved + " / " + minors + " 应 ≤ 5%");
        }

        // 11–14 家庭结构多样

        [Fact]
        public void FamilyStructures_AreVaried_WithAdultChildrenAtHome_AndFewUnrelatedHouseholds()
        {
            int adultChildrenAtHome = 0, singleParent = 0, singleAdults = 0, noKin = 0, households = 0, partnered = 0;
            foreach (GameSession s in Sessions(30))
            {
                PopulationModel pop = Pop(s).Model;
                KinshipModel k = Pop(s).Kinship;
                for (int h = 1; h <= pop.HouseholdCount; h++)
                {
                    households++;
                    List<int> m = Members(pop, h);
                    bool couple = m.Any(x => m.Contains(k.ActivePartner(x)));
                    bool parentChild = m.Any(x => k.BiologicalParents(x).Any(p => m.Contains(p)));
                    bool anyKin = m.Any(x => m.Any(y => y != x && (k.ActivePartner(x) == y || k.AreCloseKin(x, y))));
                    if (couple) partnered++;
                    if (!couple && parentChild) singleParent++;
                    if (m.Count > 1 && !anyKin) noKin++;
                    foreach (int x in m)
                    {
                        if (pop.AgeDays(x) >= 18 * 360 && k.BiologicalParents(x).Any(p => m.Contains(p))) adultChildrenAtHome++; // 11
                        if (pop.AgeDays(x) >= 16 * 360 && k.ActivePartner(x) == 0) singleAdults++;                              // 13
                    }
                }
            }
            Assert.True(adultChildrenAtHome > 0, "应有成年子女留在父母家（K5 分户候选）");
            Assert.True(singleParent > 0, "应允许单亲家户");                                  // 12
            Assert.True(singleAdults > 0, "应允许单身成年人");                                // 13
            Assert.True(noKin * 10 <= households, "无亲属家户 " + noKin + " / " + households + " 应 ≤ 10%"); // 14
            Assert.True(partnered * 2 > households, "有伴侣的家户应是主要类型");
        }

        // 15、18 确定性与顺序无关

        [Fact]
        public void SameSeed_SameFamiliesAndHouseholds()
        {
            foreach (string preset in Presets)
            {
                GameSession a = new GameSession(Content, 77, preset), b = new GameSession(Content, 77, preset);
                Assert.Equal(Pop(a).Kinship.Digest(), Pop(b).Kinship.Digest());
                Assert.Equal(Pop(a).Model.Digest(), Pop(b).Model.Digest());
            }
        }

        private static SortedSet<string> RelationSet(KinshipModel k)
        {
            SortedSet<string> set = new SortedSet<string>(StringComparer.Ordinal);
            for (int r = 1; r <= k.Count; r++) set.Add(k.TypeOf(r) + ":" + k.SubjectOf(r) + ">" + k.TargetOf(r));
            return set;
        }

        [Fact]
        public void InitialMembershipOrder_DoesNotChangeTheResult()
        {
            // 同一批人，先把开局家户成员打乱（轮换到别的家户），生成结果（亲属与家户成员）完全相同：结果只取决于居民本身
            MethodInfo recompose = typeof(PopulationModel).GetMethod("RecomposeInitialHouseholds", BindingFlags.Instance | BindingFlags.NonPublic);
            foreach (GameSession s in Sessions(8))
            {
                PopulationSystem ps = Pop(s);
                PopulationModel a = new PopulationModel(s.Seed, ps.Parameters, ps.Model.ReservedSlots);
                PopulationModel b = new PopulationModel(s.Seed, ps.Parameters, ps.Model.ReservedSlots);
                int[] rotated = new int[b.PersonCount];
                for (int id = 1; id <= b.BornCount; id++) rotated[id - 1] = b.HouseholdOf(id) % b.HouseholdCount + 1;
                recompose.Invoke(b, new object[] { rotated });
                KinshipModel ka = new KinshipModel(s.Seed, a.PersonCount), kb = new KinshipModel(s.Seed, b.PersonCount);
                FamilyGenerator.Generate(s.Seed, a, ka, Family());
                FamilyGenerator.Generate(s.Seed, b, kb, Family());
                Assert.Equal(RelationSet(ka), RelationSet(kb));
                Assert.Equal(a.Digest(), b.Digest());
                Assert.Equal(RelationSet(ps.Kinship), RelationSet(ka));                    // 与游戏装配相同
            }
        }

        // 16–17 存档与哈希

        [Fact]
        public void SaveLoad_KeepsFamiliesAndHouseholds_AndStateHashIsDeterministic()
        {
            GameSession a = new GameSession(Content, 12345, "normal");
            a.StepDays(45);
            GameSession b = new GameSession(Content, 12345, "normal");
            b.Load(a.Save());
            Assert.Equal(Pop(a).Kinship.Digest(), Pop(b).Kinship.Digest());
            Assert.Equal(Pop(a).Model.Digest(), Pop(b).Model.Digest());
            Assert.Equal(a.StateHash(), b.StateHash());
            a.StepDays(90); b.StepDays(90);
            Assert.Equal(a.StateHash(), b.StateHash());
            GameSession c = new GameSession(Content, 12345, "normal");
            c.StepDays(135);
            Assert.Equal(a.StateHash(), c.StateHash());
        }

        [Fact]
        public void FamilyParameters_AreValidated_AndPartOfTheSaveFingerprint()
        {
            FamilyParams p = Family();
            Assert.Equal(Capacity, p.HouseholdCapacity);
            p.PartnerMaxAgeGap = 16;
            Assert.Throws<ArgumentException>(() => p.Validate());
            FamilyParams q = Family();
            q.ParentMinAgeAtBirth = 15;
            Assert.Throws<ArgumentException>(() => q.Validate());
            FamilyParams r = Family();
            r.PartnerSharePermille = 500;
            Assert.NotEqual(Family().Fingerprint(), r.Fingerprint());
            Assert.Throws<ArgumentException>(() => FamilyParamFile.Read(Path.Combine(Content, "family.json"), 16, 1)); // 容量至少 2
        }
    }
}
