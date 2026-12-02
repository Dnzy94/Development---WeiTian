using System;
using System.IO;
using Colony.Core.Kernel;

namespace Colony.Core.Records
{
    /// <summary>
    /// 家户故事：每个家户一张有上限的「这个家记得什么」表，由成员的记忆被接受时累计而来。
    /// - 只引用事件 ID，不复制事件内容；保留来源：亲历 / 听说 / 传统各有几位成员记下、最先记下它的成员是谁。
    /// - 每个家户按事件 ID 升序，至多 StoryCap 条；每个事件在一个家户里至多一条。
    /// - 满时按权重（成员记忆里最高的突出度）替换最低的一条（相同取事件 ID 最小的），新条目权重不低于它才替换。
    /// - 个人记忆被挤掉后，家户故事仍然保留：它是家户层的、有界的、独立存档的状态，不是每次从个人记忆重算的视图。
    /// </summary>
    public sealed class HouseholdStories
    {
        private int _households; // K4：随新家户增长
        private readonly int _people;
        private readonly int _cap;
        private int[] _count;
        private int[] _event;
        private int[] _weight;
        private int[] _firsthand;
        private int[] _heard;
        private int[] _tradition;
        private int[] _first;

        public HouseholdStories(int households, int people, int cap)
        {
            if (households < 0) throw new ArgumentOutOfRangeException("households");
            if (cap < 1 || cap > RecordsParams.MaxStoryCap) throw new ArgumentOutOfRangeException("cap");
            _households = households;
            _people = people;
            _cap = cap;
            _count = new int[households];
            int size = households * cap;
            _event = new int[size];
            _weight = new int[size];
            _firsthand = new int[size];
            _heard = new int[size];
            _tradition = new int[size];
            _first = new int[size];
        }

        public int Cap { get { return _cap; } }

        /// <summary>K4（DD-014）：新家户 householdId 没有故事（条目区多 Cap 个空位）。已有家户的故事不动。</summary>
        internal void AddHousehold(int householdId)
        {
            if (householdId != _households + 1) throw new InvalidOperationException("家户故事的家户数与新家户 ID 不连续: " + householdId);
            _count = Grow(_count, householdId);
            int size = householdId * _cap;
            _event = Grow(_event, size);
            _weight = Grow(_weight, size);
            _firsthand = Grow(_firsthand, size);
            _heard = Grow(_heard, size);
            _tradition = Grow(_tradition, size);
            _first = Grow(_first, size);
            _households = householdId;
        }

        private static int[] Grow(int[] a, int length)
        {
            int[] b = new int[length];
            Array.Copy(a, b, a.Length);
            return b;
        }

        private int House(int householdId)
        {
            if (householdId < 1 || householdId > _households) throw new ArgumentOutOfRangeException("householdId");
            return householdId - 1;
        }

        private int Slot(int householdId, int position)
        {
            int h = House(householdId);
            if (position < 0 || position >= _count[h]) throw new ArgumentOutOfRangeException("position");
            return h * _cap + position;
        }

        public int Count(int householdId) { return _count[House(householdId)]; }
        public int EventAt(int householdId, int position) { return _event[Slot(householdId, position)]; }
        public int WeightAt(int householdId, int position) { return _weight[Slot(householdId, position)]; }
        public int FirsthandAt(int householdId, int position) { return _firsthand[Slot(householdId, position)]; }
        public int HeardAt(int householdId, int position) { return _heard[Slot(householdId, position)]; }
        public int TraditionAt(int householdId, int position) { return _tradition[Slot(householdId, position)]; }
        public int FirstPersonAt(int householdId, int position) { return _first[Slot(householdId, position)]; }

        public int Find(int householdId, int eventId)
        {
            int h = House(householdId);
            int low = 0;
            int high = _count[h] - 1;
            while (low <= high)
            {
                int mid = (low + high) / 2;
                int e = _event[h * _cap + mid];
                if (e == eventId) return mid;
                if (e < eventId) low = mid + 1; else high = mid - 1;
            }
            return -1;
        }

        public int TotalCount()
        {
            int n = 0;
            for (int i = 0; i < _households; i++) n += _count[i];
            return n;
        }

        /// <summary>
        /// 一位成员第一次记下某事件时调用（由系统层在个人记忆被接受后调用）。
        /// 返回 true 表示故事有变化（新增、替换或累计），false 表示被拒绝（满且权重过低）。
        /// </summary>
        public bool Record(int householdId, int eventId, int source, int weight, int person)
        {
            int h = House(householdId);
            if (eventId < 1 || !MemorySource.IsValid(source) || weight < 0 || weight > 2000 || person < 1 || person > _people)
                throw new ArgumentException("家户故事参数非法");
            int baseIndex = h * _cap;
            int existing = Find(householdId, eventId);
            if (existing >= 0)
            {
                int slot = baseIndex + existing;
                Add(slot, source);
                if (weight > _weight[slot]) _weight[slot] = weight;
                return true;
            }

            int count = _count[h];
            if (count >= _cap)
            {
                int victim = 0;
                int victimWeight = _weight[baseIndex];
                for (int i = 1; i < count; i++)
                {
                    if (_weight[baseIndex + i] < victimWeight) { victim = i; victimWeight = _weight[baseIndex + i]; }
                }
                if (weight < victimWeight) return false;
                for (int i = victim; i < count - 1; i++) Copy(baseIndex + i + 1, baseIndex + i);
                count--;
            }
            int position = count;
            while (position > 0 && _event[baseIndex + position - 1] > eventId) position--;
            for (int i = count; i > position; i--) Copy(baseIndex + i - 1, baseIndex + i);
            int target = baseIndex + position;
            _event[target] = eventId;
            _weight[target] = weight;
            _firsthand[target] = 0;
            _heard[target] = 0;
            _tradition[target] = 0;
            _first[target] = person;
            Add(target, source);
            _count[h] = count + 1;
            return true;
        }

        private void Add(int slot, int source)
        {
            if (source == MemorySource.Firsthand) _firsthand[slot]++;
            else if (source == MemorySource.Heard) _heard[slot]++;
            else _tradition[slot]++;
        }

        private void Copy(int from, int to)
        {
            _event[to] = _event[from];
            _weight[to] = _weight[from];
            _firsthand[to] = _firsthand[from];
            _heard[to] = _heard[from];
            _tradition[to] = _tradition[from];
            _first[to] = _first[from];
        }

        public ulong Digest()
        {
            HashSerializer hasher = new HashSerializer();
            Serialize(hasher, int.MaxValue);
            return hasher.Hash;
        }

        /// <summary>对称序列化。读模式校验：家户数与上限一致、条数不超上限、事件 ID 严格升序且存在、计数非负且至少一位成员、最先记下的人合法；通过后才替换。</summary>
        public void Serialize(ISerializer s, int eventCount)
        {
            int households = _households;
            int cap = _cap;
            s.Serialize(ref households);
            s.Serialize(ref cap);
            bool reading = s.IsReading;
            if (reading && (households != _households || cap != _cap)) throw new InvalidDataException("家户故事存档的家户数或上限与当前不一致");
            int[] count = reading ? new int[_households] : _count;
            int[] ev = reading ? new int[_event.Length] : _event;
            int[] weight = reading ? new int[_event.Length] : _weight;
            int[] fh = reading ? new int[_event.Length] : _firsthand;
            int[] hd = reading ? new int[_event.Length] : _heard;
            int[] tr = reading ? new int[_event.Length] : _tradition;
            int[] first = reading ? new int[_event.Length] : _first;
            for (int h = 0; h < _households; h++)
            {
                s.Serialize(ref count[h]);
                if (reading && (count[h] < 0 || count[h] > _cap)) throw new InvalidDataException("家户故事条数超过上限: 家户 " + (h + 1));
                for (int i = 0; i < count[h]; i++)
                {
                    int slot = h * _cap + i;
                    s.Serialize(ref ev[slot]);
                    s.Serialize(ref weight[slot]);
                    s.Serialize(ref fh[slot]);
                    s.Serialize(ref hd[slot]);
                    s.Serialize(ref tr[slot]);
                    s.Serialize(ref first[slot]);
                    if (!reading) continue;
                    if (ev[slot] < 1 || ev[slot] > eventCount) throw new InvalidDataException("家户故事引用了不存在的事件: 家户 " + (h + 1));
                    if (i > 0 && ev[slot] <= ev[slot - 1]) throw new InvalidDataException("家户故事没有按事件 ID 严格升序: 家户 " + (h + 1));
                    if (weight[slot] < 0 || weight[slot] > 2000) throw new InvalidDataException("家户故事权重非法: 家户 " + (h + 1));
                    if (fh[slot] < 0 || hd[slot] < 0 || tr[slot] < 0 || fh[slot] + hd[slot] + tr[slot] < 1 || fh[slot] + hd[slot] + tr[slot] > _people)
                        throw new InvalidDataException("家户故事来源计数非法: 家户 " + (h + 1));
                    if (first[slot] < 1 || first[slot] > _people) throw new InvalidDataException("家户故事的最先记录者非法: 家户 " + (h + 1));
                }
            }
            if (!reading) return;
            _count = count;
            _event = ev;
            _weight = weight;
            _firsthand = fh;
            _heard = hd;
            _tradition = tr;
            _first = first;
        }
    }
}
