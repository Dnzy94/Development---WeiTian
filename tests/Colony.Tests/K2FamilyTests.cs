using System;
using System.Collections.Generic;
using System.IO;
using Colony.Core.Kernel;
using Colony.Core.Population;
using Colony.IO;
using Colony.Runtime;
using Xunit;

namespace Colony.Tests
{
    /// <summary>
    /// K2 初始家庭生成（DD-011，ADR-0051）：在现有开局家户内部按年龄与性别建立伴侣与生父母；人口本身（ID、年龄、技能、岗位、家户）完全不变。
    /// </summary>
    public class K2FamilyTests
    {
        private static string Content { get { return RepoPaths.Combine("content"); } }
        private static readonly string[] Presets = { "easy", "normal", "hard" };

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

        private static FamilyParams Family(GameSession s)
        {
            return FamilyParamFile.Read(Path.Combine(Content, "family.json"), 16);
        }

        // 1–7 人口本身不变

        [Fact]
        public void PopulationIsUnchanged_IdsAgesSkillsHealthHouseholdsAndJobs()
        {
            foreach (GameSession s in Sessions(10))
            {
                PopulationSystem ps = Pop(s);
                PopulationModel direct = new PopulationModel(s.Seed, ps.Parameters, ps.Model.ReservedSlots);
                // 人口存档段（ID、在世、年龄、健康、体力、家户、岗位、技能、家户成员表）逐字节相同 = 全部不变
                Assert.Equal(direct.Digest(), ps.Model.Digest());
                Assert.Equal(direct.HouseholdCount, ps.Model.HouseholdCount);
                Assert.Equal(direct.BornCount, ps.Model.BornCount);
                for (int id = 1; id <= ps.Model.BornCount; id++)
                {
                    int h = ps.Model.HouseholdOf(id);
                    Assert.InRange(h, 1, ps.Model.HouseholdCount);       // 每人一个合法家户
                    Assert.Equal(PopulationModel.NoJob, ps.Model.JobOf(id)); // 岗位在第一天由劳动力系统分配（与 K1 相同）
                }
                Assert.NotNull(ps.FamilyReport);
                Assert.Equal(ps.Model.BornCount, ps.FamilyReport.Residents);
            }
        }

        [Fact]
        public void Generator_DoesNotTouchThePopulation()
        {
            GameSession s = new GameSession(Content, 21, "normal");
            PopulationModel pop = Pop(s).Model;
            ulong before = pop.Digest();
            KinshipModel fresh = new KinshipModel(21, pop.PersonCount);
            FamilyGenerator.Generate(21, pop, fresh, Family(s));
            Assert.Equal(before, pop.Digest());
            Assert.Equal(Pop(s).Kinship.Digest(), fresh.Digest());          // 与游戏装配生成的完全相同
        }

        // 8–16 关系规则

        [Fact]
        public void Relations_FollowAgeSexAndHouseholdRules()
        {
            int partners = 0, parentLinks = 0, siblingsChecked = 0, unrelatedAdults = 0;
            foreach (GameSession s in Sessions(30))
            {
                PopulationModel pop = Pop(s).Model;
                KinshipModel k = Pop(s).Kinship;
                FamilyReport report = Pop(s).FamilyReport;
                for (int r = 1; r <= k.Count; r++)
                {
                    int a = k.SubjectOf(r), b = k.TargetOf(r);
                    Assert.True(a <= pop.BornCount && b <= pop.BornCount);
                    Assert.Equal(pop.HouseholdOf(a), pop.HouseholdOf(b));      // 只在同一开局家户内部
                    Assert.Equal(0, k.StartDayOf(r));
                    Assert.True(k.IsActive(r));
                    if (k.TypeOf(r) == KinshipType.Partner)
                    {
                        partners++;
                        Assert.True(pop.AgeDays(a) >= 18 * 360 && pop.AgeDays(b) >= 18 * 360, "伴侣必须成年");
                        Assert.NotEqual(k.SexOf(a), k.SexOf(b));
                        Assert.True(Math.Abs(pop.AgeDays(a) - pop.AgeDays(b)) <= 10 * 360);
                    }
                    else
                    {
                        Assert.Equal(KinshipType.BiologicalParent, k.TypeOf(r)); // 没有自动创建监护
                        parentLinks++;
                        int gap = pop.AgeDays(a) - pop.AgeDays(b);
                        Assert.True(gap >= 16 * 360, "父母出生时至少成年");
                        Assert.True(gap < (k.SexOf(a) == BiologicalSex.Female ? 46 : 56) * 360);
                    }
                }
                for (int id = 1; id <= pop.BornCount; id++)
                {
                    // 每人最多一个有效伴侣；最多两个生父母且异性；没有环（父母一定更年长）
                    int partner = k.ActivePartner(id);
                    if (partner != 0) Assert.Equal(id, k.ActivePartner(partner));
                    int[] parents = k.BiologicalParents(id);
                    Assert.True(parents.Length <= 2);
                    if (parents.Length == 2) Assert.NotEqual(k.SexOf(parents[0]), k.SexOf(parents[1]));
                    foreach (int p in parents) Assert.True(pop.AgeDays(p) > pop.AgeDays(id));
                    Assert.False(partner != 0 && k.AreCloseKin(id, partner), "伴侣不能是近亲");
                    // 兄弟姐妹从共同父母推导
                    foreach (int sib in k.Siblings(id))
                    {
                        bool shared = false;
                        foreach (int p in parents) if (Array.IndexOf(k.BiologicalParents(sib), p) >= 0) shared = true;
                        Assert.True(shared);
                        siblingsChecked++;
                    }
                    // 同住的成年人可以没有任何亲属关系
                    if (pop.AgeDays(id) >= 16 * 360)
                        foreach (int m in pop.Housemates(id))
                            if (m > id && pop.AgeDays(m) >= 16 * 360 && partner != m && !k.AreCloseKin(id, m)) unrelatedAdults++;
                }
                // 没找到父母的未成年人：确实没有生父母，且是未成年
                foreach (int minor in report.UnresolvedMinorIds)
                {
                    Assert.Empty(k.BiologicalParents(minor));
                    Assert.True(pop.AgeDays(minor) < 16 * 360);
                    Assert.Empty(k.Guardians(minor));
                }
            }
            Assert.True(partners > 0 && parentLinks > 0 && siblingsChecked > 0 && unrelatedAdults > 0,
                "伴侣 " + partners + "，亲子 " + parentLinks + "，兄弟姐妹 " + siblingsChecked + "，无亲属同住成年人对 " + unrelatedAdults);
        }

        [Fact]
        public void NoAncestorCycles()
        {
            foreach (GameSession s in Sessions(20))
            {
                KinshipModel k = Pop(s).Kinship;
                for (int id = 1; id <= Pop(s).Model.BornCount; id++)
                {
                    HashSet<int> seen = new HashSet<int>();
                    Stack<int> stack = new Stack<int>();
                    stack.Push(id);
                    while (stack.Count > 0)
                        foreach (int p in k.BiologicalParents(stack.Pop()))
                        {
                            Assert.NotEqual(id, p);
                            if (seen.Add(p)) stack.Push(p);
                        }
                }
            }
        }

        // 17–18 确定性

        [Fact]
        public void SameSeed_SameFamilies()
        {
            foreach (string preset in Presets)
            {
                GameSession a = new GameSession(Content, 77, preset), b = new GameSession(Content, 77, preset);
                Assert.Equal(Pop(a).Kinship.Digest(), Pop(b).Kinship.Digest());
                Assert.Equal(Pop(a).Kinship.Count, Pop(b).Kinship.Count);
            }
            Assert.NotEqual(Pop(new GameSession(Content, 77, "normal")).Kinship.Digest(), Pop(new GameSession(Content, 78, "normal")).Kinship.Digest());
        }

        private static SortedSet<string> RelationSet(KinshipModel k)
        {
            SortedSet<string> set = new SortedSet<string>(StringComparer.Ordinal);
            for (int r = 1; r <= k.Count; r++) set.Add(k.TypeOf(r) + ":" + k.SubjectOf(r) + ">" + k.TargetOf(r));
            return set;
        }

        [Fact]
        public void HouseholdOrder_DoesNotChangeTheResult()
        {
            foreach (GameSession s in Sessions(10))
            {
                PopulationModel pop = Pop(s).Model;
                FamilyParams fp = Family(s);
                KinshipModel reverse = new KinshipModel(s.Seed, pop.PersonCount);
                for (int h = pop.HouseholdCount; h >= 1; h--) FamilyGenerator.GenerateHousehold(s.Seed, pop, reverse, fp, h, null);
                Assert.Equal(RelationSet(Pop(s).Kinship), RelationSet(reverse));
            }
        }

        // 19–20 存档与哈希

        [Fact]
        public void SaveLoad_KeepsFamilies_AndStateHashIsDeterministic()
        {
            GameSession a = new GameSession(Content, 12345, "normal");
            a.StepDays(45);
            GameSession b = new GameSession(Content, 12345, "normal");
            b.Load(a.Save());
            Assert.Equal(Pop(a).Kinship.Digest(), Pop(b).Kinship.Digest());
            Assert.Equal(RelationSet(Pop(a).Kinship), RelationSet(Pop(b).Kinship));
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
            FamilyParams p = FamilyParamFile.Read(Path.Combine(Content, "family.json"), 16);
            Assert.Equal(16, p.ParentMinAgeAtBirth);
            p.PartnerMaxAgeGap = 16;
            Assert.Throws<ArgumentException>(() => p.Validate());           // 伴侣年龄差不能达到父母年龄差
            FamilyParams q = FamilyParamFile.Read(Path.Combine(Content, "family.json"), 16);
            q.ParentMinAgeAtBirth = 15;
            Assert.Throws<ArgumentException>(() => q.Validate());           // 不能低于成年年龄
            FamilyParams r = FamilyParamFile.Read(Path.Combine(Content, "family.json"), 16);
            r.PartnerSharePermille = 500;
            Assert.NotEqual(FamilyParamFile.Read(Path.Combine(Content, "family.json"), 16).Fingerprint(), r.Fingerprint());
        }
    }
}
