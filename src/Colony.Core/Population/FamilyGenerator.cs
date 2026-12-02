using System;
using System.Collections.Generic;
using Colony.Core.Kernel;

namespace Colony.Core.Population
{
    /// <summary>
    /// 初始家庭生成参数（content/family.json，K2 / K2.1，DD-011 / DD-012）。
    /// 成年年龄沿用 needs.json（儿童 ≤ child_max_years），住宅容量沿用 construction.json（housing.initial_home_capacity），
    /// 都由装配层传入，不在 family.json 里重复。
    /// </summary>
    public sealed class FamilyParams
    {
        /// <summary>成年年龄（= needs.child_max_years + 1）；装配时设置。</summary>
        public int AdultMinYears = 16;
        /// <summary>开局住宅容量（= construction.housing.initial_home_capacity）；装配时设置。家户人数不得超过它。</summary>
        public int HouseholdCapacity = 6;
        /// <summary>孩子出生时父 / 母的最低年龄（不得低于成年年龄）。</summary>
        public int ParentMinAgeAtBirth = 16;
        public int MotherMaxAgeGap = 45;
        public int FatherMaxAgeGap = 55;
        /// <summary>1 = 允许单亲。</summary>
        public int SingleParentAllowed = 1;
        /// <summary>找父母的人的年龄上限：未成年人与这个年龄以下的成年人（成年子女）。更年长的成年人视为父母情况不详。</summary>
        public int AdultChildMaxYears = 30;
        /// <summary>每人最多几个生子女（开局记录）。</summary>
        public int MaxChildrenPerParent = 5;
        public int PartnerMinAgeYears = 18;
        public int PartnerMaxAgeGap = 10;
        /// <summary>符合条件的两人结成伴侣的比例（千分比，键控随机，按两人 ID）。</summary>
        public int PartnerSharePermille = 1000;
        /// <summary>
        /// K3（DD-013）：一对能生育的伴侣每天生育的概率（万分比）。取代冻结的 lifecycle.json birth.chance_per_10k（那是"每户"的概率）；
        /// 困境削减等其余出生参数仍来自 lifecycle.json。
        /// </summary>
        public int CoupleBirthChance10k = 8;

        public void Validate()
        {
            Range(AdultMinYears, 1, 100, "adult_min_years");
            Range(HouseholdCapacity, 2, 64, "household_capacity");
            Range(ParentMinAgeAtBirth, AdultMinYears, 100, "parent.min_age_at_birth_years");
            Range(MotherMaxAgeGap, ParentMinAgeAtBirth, 100, "parent.mother_max_age_gap");
            Range(FatherMaxAgeGap, ParentMinAgeAtBirth, 100, "parent.father_max_age_gap");
            Range(SingleParentAllowed, 0, 1, "parent.single_parent_allowed");
            Range(AdultChildMaxYears, AdultMinYears, 100, "parent.adult_child_max_years");
            Range(MaxChildrenPerParent, 1, 20, "parent.max_children");
            Range(PartnerMinAgeYears, AdultMinYears, 100, "partner.min_age_years");
            Range(PartnerMaxAgeGap, 0, 100, "partner.max_age_gap");
            Range(PartnerSharePermille, 0, 1000, "partner.share_permille");
            Range(CoupleBirthChance10k, 0, 10000, "reproduction.couple_chance_per_10k");
            if (PartnerMaxAgeGap >= ParentMinAgeAtBirth) throw new ArgumentException("family：伴侣年龄差上限必须小于父母最低生育年龄（否则伴侣可能同时符合父母子女的年龄）");
        }

        public ulong Fingerprint()
        {
            HashSerializer h = new HashSerializer();
            int[] v = { AdultMinYears, HouseholdCapacity, ParentMinAgeAtBirth, MotherMaxAgeGap, FatherMaxAgeGap, SingleParentAllowed,
                AdultChildMaxYears, MaxChildrenPerParent, PartnerMinAgeYears, PartnerMaxAgeGap, PartnerSharePermille, CoupleBirthChance10k };
            for (int i = 0; i < v.Length; i++) { int x = v[i]; h.Serialize(ref x); }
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
        /// <summary>为了让家庭核心能放进固定数量、固定容量的住宅而放弃的候选伴侣对数。</summary>
        public int PartnershipsDropped;
        /// <summary>无亲属的家庭核心被迫合住的次数。</summary>
        public int UnrelatedMerges;
        public readonly List<int> UnresolvedMinorIds = new List<int>();
    }

    /// <summary>
    /// 开局家庭生成（K2.1，DD-012，ADR-0052）：从全体开局居民出发，确定性地建立伴侣与生父母关系，并把居民重新分进固定数量的开局家户。
    /// 不改变任何居民的 ID、年龄、性别、健康、技能、岗位；不改变家户数量与住宅；不创建监护；找不到合理父母的未成年人只记录。
    /// 全部顺序显式排序（年龄、ID），不依赖字典 / 集合遍历顺序；伴侣比例用键控随机（按两人 ID）。
    /// </summary>
    public static class FamilyGenerator
    {
        private const int StreamPartner = 1;
        private const int DaysPerYear = 360;
        private const int MaxAttempts = 64;

        /// <summary>
        /// 生成并写入：亲属关系写进 kin（必须为空），家户成员写进 pop（只在开局调用）。
        /// 如果固定数量与容量的家户放不下全部家庭核心，就放弃最年轻、没有共同子女的一对候选伴侣后重算（记入报告），绝不超容量或多建家户。
        /// </summary>
        public static FamilyReport Generate(ulong seed, PopulationModel pop, KinshipModel kin, FamilyParams p)
        {
            if (pop == null) throw new ArgumentNullException("pop");
            if (kin == null) throw new ArgumentNullException("kin");
            if (p == null) throw new ArgumentNullException("p");
            p.Validate();
            if (kin.Count != 0) throw new InvalidOperationException("初始家庭只能在没有亲属关系时生成");
            int households = pop.HouseholdCount;
            List<int> people = new List<int>();
            for (int id = 1; id <= pop.BornCount; id++) if (pop.IsAlive(id)) people.Add(id);
            if (people.Count > households * p.HouseholdCapacity) throw new InvalidOperationException("开局人口超过开局住宅总容量");

            HashSet<long> excluded = new HashSet<long>();
            for (int attempt = 0; attempt < MaxAttempts; attempt++)
            {
                KinshipModel scratch = kin.EmptyTwin();
                FamilyReport report = new FamilyReport();
                long drop;
                int[] home = Plan(seed, pop, scratch, p, people, households, excluded, report, out drop);
                if (home == null)
                {
                    excluded.Add(drop);
                    continue;
                }
                report.PartnershipsDropped = excluded.Count;
                kin.CopyRelationsFrom(scratch);
                pop.RecomposeInitialHouseholds(home);
                report.Households = households;
                report.Residents = people.Count;
                return report;
            }
            throw new InvalidOperationException("开局家庭无法放进固定的家户与住宅");
        }

        private static long Key(int a, int b) { return (long)Math.Min(a, b) * 1000000 + Math.Max(a, b); }

        /// <summary>一次规划；成功返回每人的家户（下标 = 人 ID − 1），放不下时返回 null 并给出要放弃的伴侣对。</summary>
        private static int[] Plan(ulong seed, PopulationModel pop, KinshipModel kin, FamilyParams p, List<int> people, int households,
            HashSet<long> excluded, FamilyReport report, out long drop)
        {
            drop = 0;
            int cap = p.HouseholdCapacity;
            int adultDays = p.AdultMinYears * DaysPerYear;

            // ---- ① 伴侣：年长者优先，选未配对、异性、年龄差最小者（同差取小 ID） ----
            List<int> oldestFirst = new List<int>(people);
            oldestFirst.Sort(delegate (int a, int b) { int c = pop.AgeDays(b).CompareTo(pop.AgeDays(a)); return c != 0 ? c : a.CompareTo(b); });
            int minPartnerDays = p.PartnerMinAgeYears * DaysPerYear;
            foreach (int a in oldestFirst)
            {
                if (pop.AgeDays(a) < minPartnerDays || kin.ActivePartner(a) != 0) continue;
                int best = 0, bestGap = int.MaxValue;
                foreach (int b in oldestFirst)
                {
                    if (b == a || pop.AgeDays(b) < minPartnerDays || kin.ActivePartner(b) != 0 || kin.SexOf(a) == kin.SexOf(b)) continue;
                    if (excluded.Contains(Key(a, b))) continue;
                    int gap = Math.Abs(pop.AgeDays(a) - pop.AgeDays(b));
                    if (gap > p.PartnerMaxAgeGap * DaysPerYear) continue;
                    if (gap < bestGap || (gap == bestGap && b < best)) { best = b; bestGap = gap; }
                }
                if (best == 0) continue;
                if (Rng.Roll(seed, RngDomain.Kinship, StreamPartner, (long)Math.Min(a, best) * 65536 + Math.Max(a, best), 1000) >= p.PartnerSharePermille) continue;
                if (kin.AddPartner(a, best, 0) == KinshipResult.Ok) report.Partners++;
            }

            // ---- ② 生父母：从最年轻的开始（未成年人先占家庭容量） ----
            List<int> youngestFirst = new List<int>(people);
            youngestFirst.Sort(delegate (int a, int b) { int c = pop.AgeDays(a).CompareTo(pop.AgeDays(b)); return c != 0 ? c : a.CompareTo(b); });
            int[] minorsOf = new int[pop.PersonCount + 1];   // 家庭核心（伴侣对按较小 ID，单亲按本人）里的未成年人数
            foreach (int child in youngestFirst)
            {
                bool minor = pop.AgeDays(child) < adultDays;
                if (minor) report.Minors++;
                if (pop.AgeDays(child) >= (p.AdultChildMaxYears + 1) * DaysPerYear) continue;
                int pa, pb;
                FindParents(pop, kin, p, people, child, minor, minorsOf, out pa, out pb);
                if (pa == 0)
                {
                    if (minor) { report.UnresolvedMinors++; report.UnresolvedMinorIds.Add(child); }
                    continue;
                }
                if (kin.AddBiologicalParent(pa, child, 0) == KinshipResult.Ok) report.ParentLinks++;
                if (pb != 0 && kin.AddBiologicalParent(pb, child, 0) == KinshipResult.Ok) report.ParentLinks++;
                if (minor) minorsOf[CoreOf(kin, pa)]++;
            }

            // ---- ③ 必须同住的家庭核心：伴侣 + 未成年人与其生父母（并查集） ----
            int n = pop.PersonCount + 1;
            int[] parent = new int[n];
            for (int i = 0; i < n; i++) parent[i] = i;
            foreach (int id in people)
            {
                int partner = kin.ActivePartner(id);
                if (partner != 0) Union(parent, id, partner);
                if (pop.AgeDays(id) < adultDays) foreach (int pr in kin.BiologicalParents(id)) Union(parent, id, pr);
            }
            Dictionary<int, List<int>> byRoot = new Dictionary<int, List<int>>();
            foreach (int id in people)
            {
                int r = Find(parent, id);
                List<int> list;
                if (!byRoot.TryGetValue(r, out list)) { list = new List<int>(); byRoot.Add(r, list); }
                list.Add(id);
            }
            List<List<int>> blocks = new List<List<int>>();
            List<int> free = new List<int>();
            List<int> roots = new List<int>(byRoot.Keys);
            roots.Sort();
            foreach (int r in roots)
            {
                List<int> g = byRoot[r];
                g.Sort();
                if (g.Count >= 2) blocks.Add(g); else free.Add(g[0]);
            }
            foreach (List<int> g in blocks) if (g.Count > cap) throw new InvalidOperationException("家庭核心超过住宅容量（生父母分配应已防止）");

            // ---- ④ 家庭核心多于家户数：亲属优先、容量允许地合并（成年子女的小家庭并入父母家 → 三代同堂） ----
            while (blocks.Count > households)
            {
                if (!MergeOne(kin, blocks, cap, true) && !MergeOne(kin, blocks, cap, false))
                {
                    drop = YoungestChildlessCouple(pop, kin, people);
                    if (drop == 0) throw new InvalidOperationException("开局家庭无法放进固定的家户（没有可以放弃的伴侣）");
                    return null;
                }
            }

            // ---- ⑤ 家庭核心少于家户数：没有家庭的成年人单独成户（年长者优先），不够时成年子女搬出 ----
            List<int> freeAdults = new List<int>();
            foreach (int id in free) if (pop.AgeDays(id) >= adultDays) freeAdults.Add(id);
            freeAdults.Sort(delegate (int a, int b) { int c = pop.AgeDays(b).CompareTo(pop.AgeDays(a)); return c != 0 ? c : a.CompareTo(b); });
            foreach (int id in freeAdults)
            {
                if (blocks.Count >= households) break;
                blocks.Add(new List<int> { id });
                free.Remove(id);
            }
            if (blocks.Count < households) throw new InvalidOperationException("开局成年人不够组成固定数量的家户");

            // ---- ⑥ 其余的人：有亲属的家庭优先，其次人少的家庭，再按最小成员 ID ----
            free.Sort(delegate (int a, int b) { int c = pop.AgeDays(b).CompareTo(pop.AgeDays(a)); return c != 0 ? c : a.CompareTo(b); });
            foreach (int id in free)
            {
                int best = -1;
                bool bestKin = false;
                for (int i = 0; i < blocks.Count; i++)
                {
                    if (blocks[i].Count >= cap) continue;
                    bool k = HasKin(kin, id, blocks[i]);
                    if (best < 0 || (k && !bestKin) || (k == bestKin && (blocks[i].Count < blocks[best].Count || (blocks[i].Count == blocks[best].Count && blocks[i][0] < blocks[best][0]))))
                    {
                        best = i;
                        bestKin = k;
                    }
                }
                if (best < 0) throw new InvalidOperationException("没有空位安置居民（总容量应已保证）");
                blocks[best].Add(id);
                blocks[best].Sort();
            }

            // ---- ⑦ 家户编号：按家庭最小成员 ID 排序后依次为 1..N（住宅位置不变，开局住宅按家户编号） ----
            blocks.Sort(delegate (List<int> a, List<int> b) { return a[0].CompareTo(b[0]); });
            int[] home = new int[pop.PersonCount];
            for (int h = 0; h < blocks.Count; h++) foreach (int id in blocks[h]) home[id - 1] = h + 1;
            return home;
        }

        /// <summary>家庭核心的代表：伴侣对取较小 ID，单人取本人。</summary>
        private static int CoreOf(KinshipModel kin, int person)
        {
            int partner = kin.ActivePartner(person);
            return partner != 0 && partner < person ? partner : person;
        }

        private static int CoreSize(KinshipModel kin, int person, int[] minorsOf)
        {
            return (kin.ActivePartner(person) != 0 ? 2 : 1) + minorsOf[CoreOf(kin, person)];
        }

        private static bool CanBeParent(PopulationModel pop, KinshipModel kin, FamilyParams p, int parent, int child)
        {
            if (parent == child) return false;
            int gapDays = pop.AgeDays(parent) - pop.AgeDays(child);
            int maxGap = kin.SexOf(parent) == BiologicalSex.Female ? p.MotherMaxAgeGap : p.FatherMaxAgeGap;
            if (gapDays < p.ParentMinAgeAtBirth * DaysPerYear || gapDays > (maxGap + 1) * DaysPerYear - 1) return false;
            if (kin.BiologicalChildren(parent).Length >= p.MaxChildrenPerParent) return false;
            int partner = kin.ActivePartner(child);
            if (partner != 0 && Array.IndexOf(kin.BiologicalParents(partner), parent) >= 0) return false; // 不让兄弟姐妹成伴侣
            return true;
        }

        private static void FindParents(PopulationModel pop, KinshipModel kin, FamilyParams p, List<int> people, int child, bool minor, int[] minorsOf, out int pa, out int pb)
        {
            pa = pb = 0;
            int cap = p.HouseholdCapacity;
            int bestKids = int.MaxValue, bestGap = int.MaxValue;
            foreach (int x in people)
            {
                int y = kin.ActivePartner(x);
                if (y == 0 || y < x) continue;
                if (!CanBeParent(pop, kin, p, x, child) || !CanBeParent(pop, kin, p, y, child)) continue;
                if (minor && CoreSize(kin, x, minorsOf) + 1 > cap) continue;
                int kids = kin.BiologicalChildren(x).Length;
                int gap = Math.Max(pop.AgeDays(x), pop.AgeDays(y)) - pop.AgeDays(child);
                if (kids < bestKids || (kids == bestKids && gap < bestGap)) { bestKids = kids; bestGap = gap; pa = x; pb = y; }
            }
            if (pa != 0 || p.SingleParentAllowed == 0) return;
            foreach (int x in people)
            {
                if (!CanBeParent(pop, kin, p, x, child)) continue;
                if (minor && CoreSize(kin, x, minorsOf) + 1 > cap) continue;
                int kids = kin.BiologicalChildren(x).Length;
                int gap = pop.AgeDays(x) - pop.AgeDays(child);
                if (kids < bestKids || (kids == bestKids && (gap < bestGap || (gap == bestGap && x < pa)))) { bestKids = kids; bestGap = gap; pa = x; }
            }
        }

        private static bool HasKin(KinshipModel kin, int person, List<int> group)
        {
            foreach (int m in group) if (kin.ActivePartner(person) == m || kin.AreCloseKin(person, m)) return true;
            return false;
        }

        private static bool GroupsAreKin(KinshipModel kin, List<int> a, List<int> b)
        {
            foreach (int x in a) if (HasKin(kin, x, b)) return true;
            return false;
        }

        /// <summary>合并一次：最小的家庭核心并入一个容量够的家庭（kinOnly 时只并入有亲属关系的家庭）。成功返回 true。</summary>
        private static bool MergeOne(KinshipModel kin, List<List<int>> blocks, int cap, bool kinOnly)
        {
            List<int> order = new List<int>();
            for (int i = 0; i < blocks.Count; i++) order.Add(i);
            order.Sort(delegate (int a, int b) { int c = blocks[a].Count.CompareTo(blocks[b].Count); return c != 0 ? c : blocks[a][0].CompareTo(blocks[b][0]); });
            foreach (int d in order)
            {
                int best = -1;
                for (int t = 0; t < blocks.Count; t++)
                {
                    if (t == d || blocks[t].Count + blocks[d].Count > cap) continue;
                    if (kinOnly && !GroupsAreKin(kin, blocks[d], blocks[t])) continue;
                    if (best < 0 || blocks[t].Count < blocks[best].Count || (blocks[t].Count == blocks[best].Count && blocks[t][0] < blocks[best][0])) best = t;
                }
                if (best < 0) continue;
                blocks[best].AddRange(blocks[d]);
                blocks[best].Sort();
                blocks.RemoveAt(d);
                return true;
            }
            return false;
        }

        /// <summary>要放弃的伴侣对：没有共同子女、两人中较年轻者最年轻的一对（同龄取小 ID）。没有返回 0。</summary>
        private static long YoungestChildlessCouple(PopulationModel pop, KinshipModel kin, List<int> people)
        {
            long best = 0;
            int bestAge = int.MaxValue, bestId = int.MaxValue;
            foreach (int x in people)
            {
                int y = kin.ActivePartner(x);
                if (y == 0 || y < x) continue;
                bool shared = false;
                foreach (int c in kin.BiologicalChildren(x)) if (Array.IndexOf(kin.BiologicalParents(c), y) >= 0) shared = true;
                if (shared) continue;
                int age = Math.Min(pop.AgeDays(x), pop.AgeDays(y));
                if (age < bestAge || (age == bestAge && x < bestId)) { bestAge = age; bestId = x; best = Key(x, y); }
            }
            return best;
        }

        private static int Find(int[] parent, int x)
        {
            while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; }
            return x;
        }

        private static void Union(int[] parent, int a, int b)
        {
            int ra = Find(parent, a), rb = Find(parent, b);
            if (ra == rb) return;
            if (ra < rb) parent[rb] = ra; else parent[ra] = rb;
        }
    }
}
