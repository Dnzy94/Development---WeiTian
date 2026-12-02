using System;
using System.Collections.Generic;
using System.IO;
using Colony.Core.Kernel;

namespace Colony.Core.Population
{
    /// <summary>生物学性别（DD-010）：只服务于生育模拟，不是外观、服装或社会身份。</summary>
    public static class BiologicalSex
    {
        public const int Female = 1;
        public const int Male = 2;
        public static bool IsValid(int sex) { return sex == Female || sex == Male; }
    }

    /// <summary>亲属关系类型（DD-010）。编号只能追加。</summary>
    public static class KinshipType
    {
        /// <summary>生父母 → 子女（Subject = 父 / 母，Target = 子女）。</summary>
        public const int BiologicalParent = 1;
        /// <summary>伴侣（Subject &lt; Target；同一时刻每人最多一个有效伴侣）。</summary>
        public const int Partner = 2;
        /// <summary>监护人 → 被监护人（Subject = 监护人，Target = 被监护人）。与生父母严格区分。</summary>
        public const int Guardian = 3;
        public const int Count = 3;
        public static bool IsValid(int type) { return type >= BiologicalParent && type <= Count; }
    }

    /// <summary>关系结束的原因（只用于可结束的关系：伴侣、监护）。</summary>
    public static class KinshipEnd
    {
        public const int None = 0;
        public const int Death = 1;
        public const int Separation = 2;
        public const int Other = 3;
        public const int Count = 3;
    }

    /// <summary>亲属操作的结果。</summary>
    public static class KinshipResult
    {
        public const int Ok = 0;
        public const int InvalidPerson = 1;
        public const int Self = 2;
        public const int Duplicate = 3;
        public const int TooManyParents = 4;
        public const int SameSexParents = 5;
        public const int Cycle = 6;
        public const int AlreadyPartnered = 7;
        public const int CloseKin = 8;
        public const int NotFound = 9;
        public const int InvalidDay = 10;
        public const int Full = 11;
    }

    /// <summary>
    /// 居民亲属模型（K1，DD-010，ADR-0050）。与家户成员完全分开：这里只用居民 ID，不读、不写家户 ID。
    /// - 性别：每个人员位（含出生 / 落户的预留位）在构造时由（种子，居民 ID）键控确定（新随机域 Kinship），
    ///   与调用顺序无关，不消耗任何现有随机流。
    /// - 关系表：只追加的平面表，RelationId = 下标 + 1，永不删除、永不复用。每条：类型、Subject、Target、开始日、结束日（-1 = 有效）、结束原因。
    ///   生父母与监护是有方向的（Subject → Target）；伴侣固定 Subject &lt; Target，同一时刻每人最多一个有效伴侣。
    ///   子女、兄弟姐妹从生父母关系反向推导（不重复存储）。
    /// - 死亡不删除、不结束任何关系（历史保留）；伴侣 / 监护可以显式结束（记录结束日与原因）。
    /// - 遍历按 RelationId 升序；查询结果按居民 ID 升序：全部确定。
    /// K1 不改变任何模拟行为：现在没有系统写入关系（开局家庭生成在 K2，出生写入父母在 K3）。
    /// </summary>
    public sealed class KinshipModel
    {
        public const int MaxRelations = 65536;
        private const int StreamSex = 0;

        private readonly int _people;
        private byte[] _sex;
        private int _count;
        private int[] _type = new int[16];
        private int[] _subject = new int[16];
        private int[] _target = new int[16];
        private int[] _start = new int[16];
        private int[] _end = new int[16];
        private int[] _endReason = new int[16];
        private int _rejected;

        /// <summary>按（种子，居民 ID）为全部人员位（含预留位）确定性别。</summary>
        public KinshipModel(ulong seed, int personSlots)
        {
            if (personSlots < 0) throw new ArgumentOutOfRangeException("personSlots");
            _people = personSlots;
            _sex = new byte[personSlots];
            for (int id = 1; id <= personSlots; id++) _sex[id - 1] = (byte)SexFor(seed, id);
        }

        private KinshipModel(int personSlots)
        {
            _people = personSlots;
            _sex = new byte[personSlots];
        }

        /// <summary>同样性别、没有任何关系的副本（开局家庭规划在它上面试算）。</summary>
        public KinshipModel EmptyTwin()
        {
            KinshipModel twin = new KinshipModel(_people);
            twin._sex = (byte[])_sex.Clone();
            return twin;
        }

        /// <summary>开局用：把另一个模型（同人员位、同性别）的全部关系按顺序写进当前这个空模型（重放并校验）。</summary>
        public void CopyRelationsFrom(KinshipModel other)
        {
            if (other == null) throw new ArgumentNullException("other");
            if (_count != 0) throw new InvalidOperationException("只能复制到没有关系的模型");
            if (other._people != _people) throw new ArgumentException("人员位数不同");
            for (int i = 0; i < _people; i++) if (other._sex[i] != _sex[i]) throw new ArgumentException("性别不同");
            for (int i = 0; i < other._count; i++)
            {
                int r;
                switch (other._type[i])
                {
                    case KinshipType.BiologicalParent: r = AddBiologicalParent(other._subject[i], other._target[i], other._start[i]); break;
                    case KinshipType.Partner: r = AddPartner(other._subject[i], other._target[i], other._start[i]); break;
                    default: r = AddGuardian(other._subject[i], other._target[i], other._start[i]); break;
                }
                if (r != KinshipResult.Ok) throw new InvalidOperationException("复制亲属关系失败: " + r);
                if (other._end[i] >= 0) { _end[_count - 1] = other._end[i]; _endReason[_count - 1] = other._endReason[i]; }
            }
            _rejected = 0;
        }

        /// <summary>某个居民 ID 的性别：（种子，ID）的纯函数（新随机域，不影响其他随机结果）。</summary>
        public static int SexFor(ulong seed, int personId)
        {
            return Rng.Roll(seed, RngDomain.Kinship, StreamSex, personId, 2) == 0 ? BiologicalSex.Female : BiologicalSex.Male;
        }

        public int People { get { return _people; } }
        public int Count { get { return _count; } }
        public int Rejected { get { return _rejected; } }

        private bool ValidPerson(int id) { return id >= 1 && id <= _people; }

        public int SexOf(int personId)
        {
            if (!ValidPerson(personId)) throw new ArgumentOutOfRangeException("personId");
            return _sex[personId - 1];
        }

        // ---------- 关系表读取（RelationId 从 1 开始） ----------

        private int I(int relationId)
        {
            if (relationId < 1 || relationId > _count) throw new ArgumentOutOfRangeException("relationId");
            return relationId - 1;
        }

        public int TypeOf(int relationId) { return _type[I(relationId)]; }
        public int SubjectOf(int relationId) { return _subject[I(relationId)]; }
        public int TargetOf(int relationId) { return _target[I(relationId)]; }
        public int StartDayOf(int relationId) { return _start[I(relationId)]; }
        /// <summary>结束日；-1 = 仍有效（生父母关系永远有效）。</summary>
        public int EndDayOf(int relationId) { return _end[I(relationId)]; }
        public int EndReasonOf(int relationId) { return _endReason[I(relationId)]; }
        public bool IsActive(int relationId) { return _end[I(relationId)] < 0; }

        // ---------- 查询（不依赖家户；结果按居民 ID 升序） ----------

        /// <summary>生父母（0–2 人，ID 升序）。</summary>
        public int[] BiologicalParents(int child)
        {
            if (!ValidPerson(child)) throw new ArgumentOutOfRangeException("child");
            return Collect(KinshipType.BiologicalParent, child, false, false);
        }

        /// <summary>生子女（ID 升序），从生父母关系反向推导。</summary>
        public int[] BiologicalChildren(int parent)
        {
            if (!ValidPerson(parent)) throw new ArgumentOutOfRangeException("parent");
            return Collect(KinshipType.BiologicalParent, parent, true, false);
        }

        /// <summary>当前有效的监护人（ID 升序）。</summary>
        public int[] Guardians(int ward)
        {
            if (!ValidPerson(ward)) throw new ArgumentOutOfRangeException("ward");
            return Collect(KinshipType.Guardian, ward, false, true);
        }

        /// <summary>当前有效监护的人（ID 升序）。</summary>
        public int[] Wards(int guardian)
        {
            if (!ValidPerson(guardian)) throw new ArgumentOutOfRangeException("guardian");
            return Collect(KinshipType.Guardian, guardian, true, true);
        }

        /// <summary>当前有效伴侣；没有为 0。</summary>
        public int ActivePartner(int person)
        {
            int r = ActivePartnerRelation(person);
            if (r == 0) return 0;
            return _subject[r - 1] == person ? _target[r - 1] : _subject[r - 1];
        }

        /// <summary>当前有效伴侣关系的 RelationId；没有为 0。</summary>
        public int ActivePartnerRelation(int person)
        {
            if (!ValidPerson(person)) throw new ArgumentOutOfRangeException("person");
            for (int i = 0; i < _count; i++)
                if (_type[i] == KinshipType.Partner && _end[i] < 0 && (_subject[i] == person || _target[i] == person)) return i + 1;
            return 0;
        }

        /// <summary>曾经与现在的全部伴侣关系（RelationId 升序）。</summary>
        public int[] PartnerRelations(int person)
        {
            if (!ValidPerson(person)) throw new ArgumentOutOfRangeException("person");
            List<int> list = new List<int>();
            for (int i = 0; i < _count; i++)
                if (_type[i] == KinshipType.Partner && (_subject[i] == person || _target[i] == person)) list.Add(i + 1);
            return list.ToArray();
        }

        /// <summary>同父或同母的兄弟姐妹（ID 升序，不含自己），从生父母推导。</summary>
        public int[] Siblings(int person)
        {
            int[] parents = BiologicalParents(person);
            SortedSet<int> set = new SortedSet<int>();
            foreach (int p in parents) foreach (int c in BiologicalChildren(p)) if (c != person) set.Add(c);
            int[] result = new int[set.Count];
            set.CopyTo(result);
            return result;
        }

        /// <summary>近亲（生父母、生子女、兄弟姐妹）：以后用于伴侣形成的排除规则。</summary>
        public bool AreCloseKin(int a, int b)
        {
            if (!ValidPerson(a) || !ValidPerson(b)) throw new ArgumentOutOfRangeException("a");
            if (a == b) return false;
            if (HasRelation(KinshipType.BiologicalParent, a, b, false) || HasRelation(KinshipType.BiologicalParent, b, a, false)) return true;
            return Array.IndexOf(Siblings(a), b) >= 0;
        }

        private int[] Collect(int type, int person, bool asSubject, bool activeOnly)
        {
            List<int> list = new List<int>();
            for (int i = 0; i < _count; i++)
            {
                if (_type[i] != type || (activeOnly && _end[i] >= 0)) continue;
                if (asSubject ? _subject[i] != person : _target[i] != person) continue;
                list.Add(asSubject ? _target[i] : _subject[i]);
            }
            list.Sort();
            return list.ToArray();
        }

        private bool HasRelation(int type, int subject, int target, bool activeOnly)
        {
            for (int i = 0; i < _count; i++)
                if (_type[i] == type && _subject[i] == subject && _target[i] == target && (!activeOnly || _end[i] < 0)) return true;
            return false;
        }

        /// <summary>ancestor 是否是 person 的祖先（沿生父母关系向上，有界）。</summary>
        private bool IsAncestor(int ancestor, int person)
        {
            Stack<int> stack = new Stack<int>();
            HashSet<int> seen = new HashSet<int>();
            stack.Push(person);
            while (stack.Count > 0)
            {
                int p = stack.Pop();
                if (!seen.Add(p)) continue;
                foreach (int parent in BiologicalParents(p))
                {
                    if (parent == ancestor) return true;
                    stack.Push(parent);
                }
            }
            return false;
        }

        // ---------- 写入（K2 开局家庭生成、K3 出生、K6 伴侣形成会调用；K1 没有模拟系统调用） ----------

        /// <summary>
        /// 登记生父母关系。规则：不能是自己；同一对不能重复；每人最多 2 名生父母且性别不同；不能形成祖先环；伴侣不能互为父母子女。
        /// 返回 KinshipResult；失败计入 Rejected，不改变状态。
        /// </summary>
        public int AddBiologicalParent(int parent, int child, int day)
        {
            int r = CheckParent(parent, child, day);
            if (r != KinshipResult.Ok) { _rejected++; return r; }
            Append(KinshipType.BiologicalParent, parent, child, day);
            return KinshipResult.Ok;
        }

        private int CheckParent(int parent, int child, int day)
        {
            if (!ValidPerson(parent) || !ValidPerson(child)) return KinshipResult.InvalidPerson;
            if (day < 0) return KinshipResult.InvalidDay;
            if (parent == child) return KinshipResult.Self;
            if (HasRelation(KinshipType.BiologicalParent, parent, child, false)) return KinshipResult.Duplicate;
            int[] parents = BiologicalParents(child);
            if (parents.Length >= 2) return KinshipResult.TooManyParents;
            if (parents.Length == 1 && _sex[parents[0] - 1] == _sex[parent - 1]) return KinshipResult.SameSexParents;
            if (IsAncestor(child, parent)) return KinshipResult.Cycle;
            if (ActivePartner(parent) == child) return KinshipResult.CloseKin;
            return KinshipResult.Ok;
        }

        /// <summary>登记伴侣关系：两人都没有有效伴侣、不是近亲、不是同一个人。保存为 Subject = 较小 ID（一条，不分方向）。</summary>
        public int AddPartner(int a, int b, int day)
        {
            int r = CheckPartner(a, b, day);
            if (r != KinshipResult.Ok) { _rejected++; return r; }
            Append(KinshipType.Partner, a < b ? a : b, a < b ? b : a, day);
            return KinshipResult.Ok;
        }

        private int CheckPartner(int a, int b, int day)
        {
            if (!ValidPerson(a) || !ValidPerson(b)) return KinshipResult.InvalidPerson;
            if (day < 0) return KinshipResult.InvalidDay;
            if (a == b) return KinshipResult.Self;
            if (ActivePartnerRelation(a) != 0 || ActivePartnerRelation(b) != 0) return KinshipResult.AlreadyPartnered;
            if (AreCloseKin(a, b)) return KinshipResult.CloseKin;
            return KinshipResult.Ok;
        }

        /// <summary>结束某人当前的伴侣关系（记录结束日与原因；关系本身保留为历史）。</summary>
        public int EndPartner(int person, int day, int reason)
        {
            if (!ValidPerson(person)) { _rejected++; return KinshipResult.InvalidPerson; }
            int r = ActivePartnerRelation(person);
            if (r == 0) { _rejected++; return KinshipResult.NotFound; }
            if (day < _start[r - 1] || reason < 1 || reason > KinshipEnd.Count) { _rejected++; return KinshipResult.InvalidDay; }
            _end[r - 1] = day;
            _endReason[r - 1] = reason;
            return KinshipResult.Ok;
        }

        /// <summary>登记监护：监护人不能是被监护人本人；同一对有效监护不能重复。与生父母关系独立（可以同时存在，不覆盖）。</summary>
        public int AddGuardian(int guardian, int ward, int day)
        {
            int r;
            if (!ValidPerson(guardian) || !ValidPerson(ward)) r = KinshipResult.InvalidPerson;
            else if (day < 0) r = KinshipResult.InvalidDay;
            else if (guardian == ward) r = KinshipResult.Self;
            else if (HasRelation(KinshipType.Guardian, guardian, ward, true)) r = KinshipResult.Duplicate;
            else r = KinshipResult.Ok;
            if (r != KinshipResult.Ok) { _rejected++; return r; }
            Append(KinshipType.Guardian, guardian, ward, day);
            return KinshipResult.Ok;
        }

        /// <summary>结束一段有效监护。</summary>
        public int EndGuardian(int guardian, int ward, int day, int reason)
        {
            for (int i = 0; i < _count; i++)
            {
                if (_type[i] != KinshipType.Guardian || _subject[i] != guardian || _target[i] != ward || _end[i] >= 0) continue;
                if (day < _start[i] || reason < 1 || reason > KinshipEnd.Count) { _rejected++; return KinshipResult.InvalidDay; }
                _end[i] = day;
                _endReason[i] = reason;
                return KinshipResult.Ok;
            }
            _rejected++;
            return KinshipResult.NotFound;
        }

        private void Append(int type, int subject, int target, int day)
        {
            if (_count >= MaxRelations) throw new InvalidOperationException("亲属关系表已满");
            if (_count == _type.Length)
            {
                int size = _type.Length * 2;
                Array.Resize(ref _type, size);
                Array.Resize(ref _subject, size);
                Array.Resize(ref _target, size);
                Array.Resize(ref _start, size);
                Array.Resize(ref _end, size);
                Array.Resize(ref _endReason, size);
            }
            _type[_count] = type;
            _subject[_count] = subject;
            _target[_count] = target;
            _start[_count] = day;
            _end[_count] = -1;
            _endReason[_count] = KinshipEnd.None;
            _count++;
        }

        // ---------- 存档 ----------

        public ulong Digest()
        {
            HashSerializer h = new HashSerializer();
            Serialize(h);
            return h.Hash;
        }

        /// <summary>
        /// 对称序列化：格式标记、人员位数、每人性别、关系表、拒绝计数。读档校验全部不变量（性别合法、关系类型与人合法、
        /// 伴侣 Subject &lt; Target 且每人最多一个有效伴侣、生父母不重复且每人最多 2 名异性生父母、无祖先环、生父母关系永不结束）；
        /// 通过后才替换。不会根据家户 ID 推测任何关系。
        /// </summary>
        public void Serialize(ISerializer s)
        {
            int tag = FormatTag;
            s.Serialize(ref tag);
            if (s.IsReading && tag != FormatTag) throw new InvalidDataException("存档没有亲属数据（来自 K1 之前的版本），不能读取");
            int people = _people, count = _count, rejected = _rejected;
            s.Serialize(ref people);
            if (s.IsReading && people != _people) throw new InvalidDataException("亲属存档的人员位数与当前人口不一致: " + people);
            byte[] sex = s.IsReading ? null : _sex;
            s.Serialize(ref sex);
            s.Serialize(ref count);
            if (s.IsReading && (count < 0 || count > MaxRelations)) throw new InvalidDataException("亲属关系数量非法: " + count);
            int[] type = s.IsReading ? new int[count] : _type;
            int[] subject = s.IsReading ? new int[count] : _subject;
            int[] target = s.IsReading ? new int[count] : _target;
            int[] start = s.IsReading ? new int[count] : _start;
            int[] end = s.IsReading ? new int[count] : _end;
            int[] reason = s.IsReading ? new int[count] : _endReason;
            for (int i = 0; i < count; i++)
            {
                s.Serialize(ref type[i]);
                s.Serialize(ref subject[i]);
                s.Serialize(ref target[i]);
                s.Serialize(ref start[i]);
                s.Serialize(ref end[i]);
                s.Serialize(ref reason[i]);
            }
            s.Serialize(ref rejected);
            if (!s.IsReading) return;
            if (sex == null || sex.Length != _people) throw new InvalidDataException("亲属存档的性别数量不对");
            for (int i = 0; i < sex.Length; i++) if (!BiologicalSex.IsValid(sex[i])) throw new InvalidDataException("性别非法: 人 " + (i + 1));
            if (rejected < 0) throw new InvalidDataException("亲属拒绝计数非法");
            // 用一个空模型按顺序重放全部关系，复用写入时的同一套校验（保证读回的表本身就是合法写入序列的结果）
            KinshipModel staged = new KinshipModel(_people);
            staged._sex = sex;
            for (int i = 0; i < count; i++)
            {
                int r;
                switch (type[i])
                {
                    case KinshipType.BiologicalParent:
                        if (end[i] != -1 || reason[i] != KinshipEnd.None) throw new InvalidDataException("生父母关系不能结束: 关系 " + (i + 1));
                        r = staged.CheckParent(subject[i], target[i], start[i]);
                        break;
                    case KinshipType.Partner:
                        if (subject[i] >= target[i]) throw new InvalidDataException("伴侣关系必须 Subject < Target: 关系 " + (i + 1));
                        r = staged.CheckPartnerHistoric(subject[i], target[i], start[i]);
                        break;
                    case KinshipType.Guardian:
                        r = !staged.ValidPerson(subject[i]) || !staged.ValidPerson(target[i]) ? KinshipResult.InvalidPerson
                            : (subject[i] == target[i] ? KinshipResult.Self : (start[i] < 0 ? KinshipResult.InvalidDay
                            : (staged.HasRelation(KinshipType.Guardian, subject[i], target[i], true) ? KinshipResult.Duplicate : KinshipResult.Ok)));
                        break;
                    default:
                        throw new InvalidDataException("亲属关系类型非法: 关系 " + (i + 1));
                }
                if (r != KinshipResult.Ok) throw new InvalidDataException("亲属关系不合法（" + r + "）: 关系 " + (i + 1));
                staged.Append(type[i], subject[i], target[i], start[i]);
                if (end[i] != -1)
                {
                    if (end[i] < start[i] || reason[i] < 1 || reason[i] > KinshipEnd.Count) throw new InvalidDataException("关系结束日或原因非法: 关系 " + (i + 1));
                    staged._end[staged._count - 1] = end[i];
                    staged._endReason[staged._count - 1] = reason[i];
                }
                else if (reason[i] != KinshipEnd.None) throw new InvalidDataException("有效关系不能有结束原因: 关系 " + (i + 1));
            }
            _sex = sex;
            _count = staged._count;
            _type = staged._type;
            _subject = staged._subject;
            _target = staged._target;
            _start = staged._start;
            _end = staged._end;
            _endReason = staged._endReason;
            _rejected = rejected;
        }

        /// <summary>读档重放伴侣关系时的检查：与写入相同（重放到这一条时双方都不能已有有效伴侣、不能是近亲）。</summary>
        private int CheckPartnerHistoric(int a, int b, int day)
        {
            return CheckPartner(a, b, day);
        }

        /// <summary>存档格式标记 "KIN1"：K1 之前的存档在这个位置没有它，会被明确拒绝。</summary>
        private const int FormatTag = 0x314E494B;
    }
}
