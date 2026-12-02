using System;
using System.Collections.Generic;
using Colony.Core.Kernel;

namespace Colony.Core.Population
{
    /// <summary>
    /// 初始家庭生成参数（content/family.json，K2 / DD-011）。成年年龄不在这里：沿用 needs.json 的年龄段（儿童 ≤ child_max_years），
    /// 由装配层传入 <see cref="AdultMinYears"/>。
    /// </summary>
    public sealed class FamilyParams
    {
        /// <summary>成年年龄（= needs.child_max_years + 1）；装配时设置，不来自 family.json。</summary>
        public int AdultMinYears = 16;
        /// <summary>孩子出生时父 / 母的最低年龄（不得低于成年年龄）。</summary>
        public int ParentMinAgeAtBirth = 16;
        /// <summary>母亲与孩子的最大年龄差（生育年龄上限）。</summary>
        public int MotherMaxAgeGap = 45;
        /// <summary>父亲与孩子的最大年龄差。</summary>
        public int FatherMaxAgeGap = 55;
        /// <summary>1 = 允许单亲（同户里找不到符合的一对伴侣时，用一名符合的成年人）。</summary>
        public int SingleParentAllowed = 1;
        public int PartnerMinAgeYears = 18;
        public int PartnerMaxAgeGap = 10;
        /// <summary>符合条件的两人结成伴侣的比例（千分比，键控随机，按两人 ID）。</summary>
        public int PartnerSharePermille = 1000;

        public void Validate()
        {
            Range(AdultMinYears, 1, 100, "adult_min_years");
            Range(ParentMinAgeAtBirth, AdultMinYears, 100, "parent.min_age_at_birth_years");
            Range(MotherMaxAgeGap, ParentMinAgeAtBirth, 100, "parent.mother_max_age_gap");
            Range(FatherMaxAgeGap, ParentMinAgeAtBirth, 100, "parent.father_max_age_gap");
            Range(SingleParentAllowed, 0, 1, "parent.single_parent_allowed");
            Range(PartnerMinAgeYears, AdultMinYears, 100, "partner.min_age_years");
            Range(PartnerMaxAgeGap, 0, 100, "partner.max_age_gap");
            Range(PartnerSharePermille, 0, 1000, "partner.share_permille");
            if (PartnerMaxAgeGap >= ParentMinAgeAtBirth) throw new ArgumentException("family：伴侣年龄差上限必须小于父母最低生育年龄（否则伴侣可能同时符合父母子女的年龄）");
        }

        public ulong Fingerprint()
        {
            HashSerializer h = new HashSerializer();
            int v;
            v = AdultMinYears; h.Serialize(ref v);
            v = ParentMinAgeAtBirth; h.Serialize(ref v);
            v = MotherMaxAgeGap; h.Serialize(ref v);
            v = FatherMaxAgeGap; h.Serialize(ref v);
            v = SingleParentAllowed; h.Serialize(ref v);
            v = PartnerMinAgeYears; h.Serialize(ref v);
            v = PartnerMaxAgeGap; h.Serialize(ref v);
            v = PartnerSharePermille; h.Serialize(ref v);
            return h.Hash;
        }

        private static void Range(int value, int min, int max, string name)
        {
            if (value < min || value > max) throw new ArgumentException("family 参数超出范围: " + name + " = " + value);
        }
    }

    /// <summary>初始家庭生成的统计（诊断与报告用，不存档）。</summary>
    public sealed class FamilyReport
    {
        public int Households;
        public int Residents;
        public int Partners;
        public int ParentLinks;
        public int Minors;
        public int UnresolvedMinors;
        public readonly List<int> UnresolvedMinorIds = new List<int>();
    }

    /// <summary>
    /// 初始家庭生成（K2，DD-011，ADR-0051）：在每个现有开局家户内部，按真实年龄与性别确定性地建立伴侣与生父母关系。
    /// 不改变任何人的家户、年龄、性别、技能、岗位；不创建家户；不创建监护；找不到合理父母的未成年人只记录，不硬配。
    /// 顺序完全确定：家户按 ID；户内成员按（年龄降序或升序，ID 升序）显式排序；伴侣比例用键控随机（按两人 ID）。
    /// </summary>
    public static class FamilyGenerator
    {
        private const int StreamPartner = 1;
        private const int DaysPerYear = 360;

        /// <summary>为全部开局家户生成关系（家户 ID 升序）。只能在没有任何亲属关系时调用。</summary>
        public static FamilyReport Generate(ulong seed, PopulationModel pop, KinshipModel kin, FamilyParams p)
        {
            if (pop == null) throw new ArgumentNullException("pop");
            if (kin == null) throw new ArgumentNullException("kin");
            if (p == null) throw new ArgumentNullException("p");
            p.Validate();
            if (kin.Count != 0) throw new InvalidOperationException("初始家庭只能在没有亲属关系时生成");
            FamilyReport report = new FamilyReport();
            for (int h = 1; h <= pop.HouseholdCount; h++) GenerateHousehold(seed, pop, kin, p, h, report);
            report.Households = pop.HouseholdCount;
            return report;
        }

        /// <summary>
        /// 一个家户。只读本户成员，只写本户成员之间的关系，所以各户之间互不影响（按任意家户顺序调用结果相同）。
        /// </summary>
        public static void GenerateHousehold(ulong seed, PopulationModel pop, KinshipModel kin, FamilyParams p, int household, FamilyReport report)
        {
            int n = pop.HouseholdMemberCount(household);
            List<int> members = new List<int>(n);
            for (int i = 0; i < n; i++)
            {
                int id = pop.HouseholdMemberAt(household, i);
                if (pop.IsAlive(id)) members.Add(id);
            }
            if (report != null) report.Residents += members.Count;

            // 年龄降序（同龄按 ID 升序）
            List<int> oldestFirst = new List<int>(members);
            oldestFirst.Sort(delegate (int a, int b)
            {
                int c = pop.AgeDays(b).CompareTo(pop.AgeDays(a));
                return c != 0 ? c : a.CompareTo(b);
            });

            // ---- 伴侣：年长者优先，选未配对、异性、年龄差最小者（同差取小 ID） ----
            int minPartnerDays = p.PartnerMinAgeYears * DaysPerYear;
            foreach (int a in oldestFirst)
            {
                if (pop.AgeDays(a) < minPartnerDays || kin.ActivePartner(a) != 0) continue;
                int best = 0;
                int bestGap = int.MaxValue;
                foreach (int b in oldestFirst)
                {
                    if (b == a || pop.AgeDays(b) < minPartnerDays || kin.ActivePartner(b) != 0) continue;
                    if (kin.SexOf(a) == kin.SexOf(b)) continue;
                    int gap = Math.Abs(pop.AgeDays(a) - pop.AgeDays(b));
                    if (gap > p.PartnerMaxAgeGap * DaysPerYear) continue;
                    if (gap < bestGap || (gap == bestGap && b < best)) { best = b; bestGap = gap; }
                }
                if (best == 0) continue;
                int low = a < best ? a : best, high = a < best ? best : a;
                if (Rng.Roll(seed, RngDomain.Kinship, StreamPartner, (long)low * 65536 + high, 1000) >= p.PartnerSharePermille) continue;
                if (kin.AddPartner(low, high, 0) == KinshipResult.Ok && report != null) report.Partners++;
            }

            // ---- 生父母：孩子从年轻到年长；优先一对伴侣（两人都符合），否则单亲；同类选年轻的一代 ----
            List<int> youngestFirst = new List<int>(oldestFirst);
            youngestFirst.Reverse();
            youngestFirst.Sort(delegate (int a, int b)
            {
                int c = pop.AgeDays(a).CompareTo(pop.AgeDays(b));
                return c != 0 ? c : a.CompareTo(b);
            });
            int adultDays = p.AdultMinYears * DaysPerYear;
            foreach (int child in youngestFirst)
            {
                bool minor = pop.AgeDays(child) < adultDays;
                if (minor && report != null) report.Minors++;
                int pa, pb;
                FindParents(pop, kin, p, members, child, out pa, out pb);
                if (pa == 0)
                {
                    if (minor && report != null) { report.UnresolvedMinors++; report.UnresolvedMinorIds.Add(child); }
                    continue;
                }
                if (kin.AddBiologicalParent(pa, child, 0) == KinshipResult.Ok && report != null) report.ParentLinks++;
                if (pb != 0 && kin.AddBiologicalParent(pb, child, 0) == KinshipResult.Ok && report != null) report.ParentLinks++;
            }
        }

        private static bool CanBeParent(PopulationModel pop, KinshipModel kin, FamilyParams p, int parent, int child)
        {
            int gapDays = pop.AgeDays(parent) - pop.AgeDays(child);
            int maxGap = kin.SexOf(parent) == BiologicalSex.Female ? p.MotherMaxAgeGap : p.FatherMaxAgeGap;
            if (gapDays < p.ParentMinAgeAtBirth * DaysPerYear || gapDays > (maxGap + 1) * DaysPerYear - 1) return false;
            // 孩子的伴侣不能同时是这名父 / 母的孩子（否则兄弟姐妹成了伴侣）
            int partner = kin.ActivePartner(child);
            if (partner != 0 && Array.IndexOf(kin.BiologicalParents(partner), parent) >= 0) return false;
            return true;
        }

        private static void FindParents(PopulationModel pop, KinshipModel kin, FamilyParams p, List<int> members, int child, out int pa, out int pb)
        {
            pa = pb = 0;
            int bestGap = int.MaxValue;
            // 一对伴侣：两人都在本户、都符合
            foreach (int x in members)
            {
                int y = kin.ActivePartner(x);
                if (y == 0 || y < x || !members.Contains(y)) continue;
                if (!CanBeParent(pop, kin, p, x, child) || !CanBeParent(pop, kin, p, y, child)) continue;
                int gap = Math.Max(pop.AgeDays(x), pop.AgeDays(y)) - pop.AgeDays(child);
                if (gap < bestGap) { bestGap = gap; pa = x; pb = y; }
            }
            if (pa != 0 || p.SingleParentAllowed == 0) return;
            // 单亲：任何符合的成年人（伴侣对里只有一人符合时也走这里）
            foreach (int x in members)
            {
                if (x == child || !CanBeParent(pop, kin, p, x, child)) continue;
                int gap = pop.AgeDays(x) - pop.AgeDays(child);
                if (gap < bestGap || (gap == bestGap && x < pa)) { bestGap = gap; pa = x; }
            }
        }
    }
}
