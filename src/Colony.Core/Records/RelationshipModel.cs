using System;
using System.IO;
using Colony.Core.Kernel;
using Colony.Core.Population;

namespace Colony.Core.Records
{
    /// <summary>
    /// 社会关系类型（不是亲属）。同住者、邻居、朋友是对称关系；积怨有方向（持有者 → 对象）。
    /// K1（DD-010）：编号 1 原名 Kin（"亲属"），它的真实语义一直是"开局时同一家户的人"（按家户两两生成，没有方向，
    /// 新生儿、落户者都没有）。它不是血缘或伴侣，已改名 Housemate；真正的亲属关系在 Population.KinshipModel。
    /// 编号与生成方式不变（消息传播仍按它，保证模拟结果不变）；当前同住关系请从家户成员派生（PopulationModel.Housemates）。
    /// </summary>
    public static class RelationKind
    {
        /// <summary>开局同住者（社会纽带，不代表亲属）。原名 Kin。</summary>
        public const int Housemate = 1;
        public const int Neighbor = 2;
        public const int Friend = 3;
        public const int Grievance = 4;

        public static bool IsValid(int kind) { return kind >= Housemate && kind <= Grievance; }
        public static bool IsSymmetric(int kind) { return kind != Grievance; }
    }

    /// <summary>
    /// 人与人之间的关系：一张按 (from, to, kind) 严格升序排列的平面边表。
    /// - 全部用稳定的人 ID，没有对象引用；对称关系固定 from &lt; to；积怨 from 是持有者、to 是对象。
    /// - 每个 (from, to, kind) 至多一条边，强度 1 到 1000；强度 0 表示删除。
    /// - 初始关系由 (种子, 人口) 确定性生成：开局同家户成员互为开局同住者（Housemate，不是亲属）；相邻家户各取最小 ID 的在世成员互为邻居；每个人以一定概率与别的家户的一个人成为朋友。
    ///   「邻居」目前没有空间含义（没有位置系统），按家户 ID 相邻近似。
    /// - 之后只能通过显式的 Apply 改变（系统层的命令）。排序在存档往返后保持不变。
    /// </summary>
    public sealed class RelationshipModel
    {
        public const int MaxRelationships = 20000;

        private const int StreamKin = 0;
        private const int StreamNeighbor = 1;
        private const int StreamFriendChance = 2;
        private const int StreamFriendTarget = 3;
        private const int StreamFriendStrength = 4;

        private readonly int _people;
        private int _count;
        private int[] _from = new int[32];
        private int[] _to = new int[32];
        private int[] _kind = new int[32];
        private int[] _strength = new int[32];

        private RelationshipModel(int people)
        {
            _people = people;
        }

        /// <summary>空的关系表（读档时先读进它，校验通过后再替换）。</summary>
        public static RelationshipModel CreateEmpty(int people)
        {
            return new RelationshipModel(people);
        }

        public RelationshipModel(ulong seed, RecordsParams parameters, PopulationModel population)
        {
            if (parameters == null) throw new ArgumentNullException("parameters");
            if (population == null) throw new ArgumentNullException("population");
            parameters.Validate();
            _people = population.PersonCount;

            for (int h = 1; h <= population.HouseholdCount; h++)
            {
                int members = population.HouseholdMemberCount(h);
                for (int i = 0; i < members; i++)
                {
                    for (int j = i + 1; j < members; j++)
                    {
                        int a = population.HouseholdMemberAt(h, i);
                        int b = population.HouseholdMemberAt(h, j);
                        int strength = parameters.KinMin + Rng.Roll(seed, RngDomain.Relation, StreamKin, (long)a * 1024 + b, parameters.KinMax - parameters.KinMin + 1);
                        Apply(a, b, RelationKind.Housemate, strength);
                    }
                }
            }

            for (int h = 1; h < population.HouseholdCount; h++)
            {
                int a = population.HouseholdMemberAt(h, 0);
                int b = population.HouseholdMemberAt(h + 1, 0);
                int strength = parameters.NeighborMin + Rng.Roll(seed, RngDomain.Relation, StreamNeighbor, h, parameters.NeighborMax - parameters.NeighborMin + 1);
                Apply(a, b, RelationKind.Neighbor, strength);
            }

            int born = population.BornCount;
            for (int p = 1; p <= born; p++)
            {
                if (Rng.Roll(seed, RngDomain.Relation, StreamFriendChance, p, 1000) >= parameters.FriendChancePermille) continue;
                int target = 1 + Rng.Roll(seed, RngDomain.Relation, StreamFriendTarget, p, born);
                if (target == p || population.HouseholdOf(target) == population.HouseholdOf(p)) continue;
                int low = p < target ? p : target;
                int high = p < target ? target : p;
                if (Find(low, high, RelationKind.Friend) >= 0) continue;
                int strength = parameters.FriendMin + Rng.Roll(seed, RngDomain.Relation, StreamFriendStrength, (long)low * 1024 + high, parameters.FriendMax - parameters.FriendMin + 1);
                Apply(low, high, RelationKind.Friend, strength);
            }
        }

        public int Count { get { return _count; } }
        public int People { get { return _people; } }

        private void CheckIndex(int index)
        {
            if (index < 0 || index >= _count) throw new ArgumentOutOfRangeException("index");
        }

        public int FromAt(int index) { CheckIndex(index); return _from[index]; }
        public int ToAt(int index) { CheckIndex(index); return _to[index]; }
        public int KindAt(int index) { CheckIndex(index); return _kind[index]; }
        public int StrengthAt(int index) { CheckIndex(index); return _strength[index]; }

        private static int Compare(int f1, int t1, int k1, int f2, int t2, int k2)
        {
            if (f1 != f2) return f1 < f2 ? -1 : 1;
            if (t1 != t2) return t1 < t2 ? -1 : 1;
            if (k1 != k2) return k1 < k2 ? -1 : 1;
            return 0;
        }

        /// <summary>二分查找：找到返回下标，找不到返回 ~插入位置。</summary>
        private int Search(int src, int dst, int kind)
        {
            int low = 0;
            int high = _count - 1;
            while (low <= high)
            {
                int mid = (low + high) / 2;
                int c = Compare(_from[mid], _to[mid], _kind[mid], src, dst, kind);
                if (c == 0) return mid;
                if (c < 0) low = mid + 1; else high = mid - 1;
            }
            return ~low;
        }

        /// <summary>某条关系的下标，没有返回 -1。对称关系的两个人顺序无关。</summary>
        public int Find(int a, int b, int kind)
        {
            if (!RelationKind.IsValid(kind)) return -1;
            int src = a;
            int dst = b;
            if (RelationKind.IsSymmetric(kind) && src > dst) { src = b; dst = a; }
            int index = Search(src, dst, kind);
            return index >= 0 ? index : -1;
        }

        /// <summary>某条关系的强度，没有则为 0。</summary>
        public int Strength(int a, int b, int kind)
        {
            int index = Find(a, b, kind);
            return index < 0 ? 0 : _strength[index];
        }

        /// <summary>与某个人有关的边数（作为 from 或 to）。</summary>
        public int CountOf(int person)
        {
            int n = 0;
            for (int i = 0; i < _count; i++)
            {
                if (_from[i] == person || _to[i] == person) n++;
            }
            return n;
        }

        /// <summary>
        /// 显式的关系变更。返回 -1：参数非法（人不存在、自己对自己、类型非法、强度超出 0 到 1000、表已满）；
        /// 0：没有变化；1：创建、更新或删除了一条边。强度 0 表示删除。
        /// </summary>
        public int Apply(int src, int dst, int kind, int strength)
        {
            if (src < 1 || src > _people || dst < 1 || dst > _people || src == dst) return -1;
            if (!RelationKind.IsValid(kind)) return -1;
            if (strength < 0 || strength > 1000) return -1;
            if (RelationKind.IsSymmetric(kind) && src > dst) { int t = src; src = dst; dst = t; }

            int index = Search(src, dst, kind);
            if (index >= 0)
            {
                if (strength == 0)
                {
                    for (int i = index; i < _count - 1; i++)
                    {
                        _from[i] = _from[i + 1];
                        _to[i] = _to[i + 1];
                        _kind[i] = _kind[i + 1];
                        _strength[i] = _strength[i + 1];
                    }
                    _count--;
                    return 1;
                }
                if (_strength[index] == strength) return 0;
                _strength[index] = strength;
                return 1;
            }
            if (strength == 0) return 0;
            if (_count >= MaxRelationships) return -1;

            int position = ~index;
            if (_count == _from.Length)
            {
                int size = _from.Length * 2;
                Array.Resize(ref _from, size);
                Array.Resize(ref _to, size);
                Array.Resize(ref _kind, size);
                Array.Resize(ref _strength, size);
            }
            for (int i = _count; i > position; i--)
            {
                _from[i] = _from[i - 1];
                _to[i] = _to[i - 1];
                _kind[i] = _kind[i - 1];
                _strength[i] = _strength[i - 1];
            }
            _from[position] = src;
            _to[position] = dst;
            _kind[position] = kind;
            _strength[position] = strength;
            _count++;
            return 1;
        }

        /// <summary>
        /// 与某个人有指定类型对称关系的人（只用于亲属、邻居、朋友），按边表顺序写入 buffer，返回总数。
        /// </summary>
        public int Related(int person, int kind, int[] buffer)
        {
            if (buffer == null) throw new ArgumentNullException("buffer");
            if (!RelationKind.IsValid(kind) || !RelationKind.IsSymmetric(kind)) return 0;
            int total = 0;
            for (int i = 0; i < _count; i++)
            {
                if (_kind[i] != kind) continue;
                int other;
                if (_from[i] == person) other = _to[i];
                else if (_to[i] == person) other = _from[i];
                else continue;
                if (total < buffer.Length) buffer[total] = other;
                total++;
            }
            return total;
        }

        public ulong Digest()
        {
            HashSerializer hasher = new HashSerializer();
            Serialize(hasher);
            return hasher.Hash;
        }

        /// <summary>对称序列化。读模式下校验：人数一致、边数上限、严格升序、人 ID 范围、类型与对称约定、强度范围；通过后才替换。</summary>
        public void Serialize(ISerializer s)
        {
            int people = _people;
            int count = _count;
            s.Serialize(ref people);
            s.Serialize(ref count);
            bool reading = s.IsReading;
            if (reading)
            {
                if (people != _people) throw new InvalidDataException("关系存档的人数与人口不一致: " + people);
                if (count < 0 || count > MaxRelationships) throw new InvalidDataException("关系数量非法: " + count);
            }
            int[] src = reading ? new int[count] : _from;
            int[] dst = reading ? new int[count] : _to;
            int[] kind = reading ? new int[count] : _kind;
            int[] strength = reading ? new int[count] : _strength;
            for (int i = 0; i < count; i++)
            {
                s.Serialize(ref src[i]);
                s.Serialize(ref dst[i]);
                s.Serialize(ref kind[i]);
                s.Serialize(ref strength[i]);
                if (!reading) continue;
                if (src[i] < 1 || src[i] > _people || dst[i] < 1 || dst[i] > _people || src[i] == dst[i]) throw new InvalidDataException("关系的人 ID 非法: 第 " + i + " 条");
                if (!RelationKind.IsValid(kind[i])) throw new InvalidDataException("关系类型非法: 第 " + i + " 条");
                if (RelationKind.IsSymmetric(kind[i]) && src[i] > dst[i]) throw new InvalidDataException("对称关系必须 from < to: 第 " + i + " 条");
                if (strength[i] < 1 || strength[i] > 1000) throw new InvalidDataException("关系强度超出 1 到 1000: 第 " + i + " 条");
                if (i > 0 && Compare(src[i - 1], dst[i - 1], kind[i - 1], src[i], dst[i], kind[i]) >= 0) throw new InvalidDataException("关系没有严格升序: 第 " + i + " 条");
            }
            if (!reading) return;
            int capacity = count < 32 ? 32 : count;
            Array.Resize(ref src, capacity);
            Array.Resize(ref dst, capacity);
            Array.Resize(ref kind, capacity);
            Array.Resize(ref strength, capacity);
            _from = src;
            _to = dst;
            _kind = kind;
            _strength = strength;
            _count = count;
        }
    }
}
