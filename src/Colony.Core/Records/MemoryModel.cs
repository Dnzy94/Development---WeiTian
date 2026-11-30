using System;
using System.IO;
using Colony.Core.Kernel;

namespace Colony.Core.Records
{
    /// <summary>记忆来源：亲历、听说、传统。数值越小来源越直接。</summary>
    public static class MemorySource
    {
        public const int Firsthand = 1;
        public const int Heard = 2;
        public const int Tradition = 3;

        public static bool IsValid(int source) { return source >= Firsthand && source <= Tradition; }
    }

    /// <summary>
    /// 个人记忆：每人至多 MemoryCap 条，只引用事件 ID，不复制事件内容。
    /// - 每人每个事件至多一条；每人的记忆按事件 ID 升序排列（即时间顺序）。
    /// - 字段：事件、来源、可信度（0 到 1000，对事实的准确程度）、情绪强度（0 到 1000）、个人损失（0 到 1000）、地点（家户 ID，0 表示不适用）。
    /// - 插入规则（确定性）：
    ///   * 同一事件已有记忆：来源更直接则覆盖；来源相同则保留可信度更高者（相等时保持原样）；否则不变。
    ///   * 没有满：按事件 ID 有序插入。
    ///   * 已满：突出度 = 情绪强度 + 个人损失；找突出度最低的一条（相同则取事件 ID 最小的），新记忆突出度不低于它才替换，否则被拒绝。
    /// - 暂不做衰减与代际传递；Salience 是替换规则的唯一扩展点。
    /// </summary>
    public sealed class MemoryModel
    {
        public const int Rejected = 0;
        public const int Inserted = 1;
        public const int Replaced = 2;
        public const int Upgraded = 3;
        public const int Unchanged = 4;

        private readonly int _people;
        private readonly int _cap;
        private int[] _count;
        private int[] _event;
        private int[] _source;
        private int[] _conf;
        private int[] _emotion;
        private int[] _loss;
        private int[] _location;

        public MemoryModel(int people, int cap)
        {
            if (people < 0) throw new ArgumentOutOfRangeException("people");
            if (cap < 1 || cap > RecordsParams.MaxMemoryCap) throw new ArgumentOutOfRangeException("cap");
            _people = people;
            _cap = cap;
            _count = new int[people];
            int size = people * cap;
            _event = new int[size];
            _source = new int[size];
            _conf = new int[size];
            _emotion = new int[size];
            _loss = new int[size];
            _location = new int[size];
        }

        public int People { get { return _people; } }
        public int Cap { get { return _cap; } }

        public int Count(int personId)
        {
            return _count[Person(personId)];
        }

        private int Person(int personId)
        {
            if (personId < 1 || personId > _people) throw new ArgumentOutOfRangeException("personId");
            return personId - 1;
        }

        private int Slot(int personId, int position)
        {
            int p = Person(personId);
            if (position < 0 || position >= _count[p]) throw new ArgumentOutOfRangeException("position");
            return p * _cap + position;
        }

        public int EventAt(int personId, int position) { return _event[Slot(personId, position)]; }
        public int SourceAt(int personId, int position) { return _source[Slot(personId, position)]; }
        public int ConfidenceAt(int personId, int position) { return _conf[Slot(personId, position)]; }
        public int EmotionAt(int personId, int position) { return _emotion[Slot(personId, position)]; }
        public int LossAt(int personId, int position) { return _loss[Slot(personId, position)]; }
        public int LocationAt(int personId, int position) { return _location[Slot(personId, position)]; }

        /// <summary>该人对某事件的记忆位置，没有返回 -1。</summary>
        public int Find(int personId, int eventId)
        {
            int p = Person(personId);
            int low = 0;
            int high = _count[p] - 1;
            while (low <= high)
            {
                int mid = (low + high) / 2;
                int e = _event[p * _cap + mid];
                if (e == eventId) return mid;
                if (e < eventId) low = mid + 1; else high = mid - 1;
            }
            return -1;
        }

        /// <summary>替换规则用的突出度（扩展点：以后可加入衰减、来源权重）。</summary>
        public static int Salience(int emotion, int loss)
        {
            return emotion + loss;
        }

        /// <summary>
        /// 插入一条记忆，返回 Rejected / Inserted / Replaced / Upgraded / Unchanged。
        /// 参数非法抛异常。事件是否存在由调用方（系统层）保证。
        /// </summary>
        public int Insert(int personId, int eventId, int source, int confidence, int emotion, int loss, int location)
        {
            int p = Person(personId);
            if (eventId < 1) throw new ArgumentException("事件 ID 非法");
            if (!MemorySource.IsValid(source)) throw new ArgumentException("记忆来源非法");
            if (confidence < 0 || confidence > 1000 || emotion < 0 || emotion > 1000 || loss < 0 || loss > 1000) throw new ArgumentException("记忆数值必须在 0 到 1000 之间");
            if (location < 0) throw new ArgumentException("地点非法");

            int baseIndex = p * _cap;
            int existing = Find(personId, eventId);
            if (existing >= 0)
            {
                int slot = baseIndex + existing;
                bool better = source < _source[slot] || (source == _source[slot] && confidence > _conf[slot]);
                if (!better) return Unchanged;
                _source[slot] = source;
                _conf[slot] = confidence;
                _emotion[slot] = emotion;
                _loss[slot] = loss;
                _location[slot] = location;
                return Upgraded;
            }

            int count = _count[p];
            int result = Inserted;
            if (count >= _cap)
            {
                int victim = 0;
                int victimSalience = Salience(_emotion[baseIndex], _loss[baseIndex]);
                for (int i = 1; i < count; i++)
                {
                    int sal = Salience(_emotion[baseIndex + i], _loss[baseIndex + i]);
                    if (sal < victimSalience) { victim = i; victimSalience = sal; }
                }
                if (Salience(emotion, loss) < victimSalience) return Rejected;
                RemoveAt(p, victim);
                count--;
                result = Replaced;
            }

            int position = count;
            while (position > 0 && _event[baseIndex + position - 1] > eventId) position--;
            for (int i = count; i > position; i--) CopySlot(baseIndex + i - 1, baseIndex + i);
            int target = baseIndex + position;
            _event[target] = eventId;
            _source[target] = source;
            _conf[target] = confidence;
            _emotion[target] = emotion;
            _loss[target] = loss;
            _location[target] = location;
            _count[p] = count + 1;
            return result;
        }

        private void RemoveAt(int p, int position)
        {
            int baseIndex = p * _cap;
            for (int i = position; i < _count[p] - 1; i++) CopySlot(baseIndex + i + 1, baseIndex + i);
            _count[p]--;
        }

        private void CopySlot(int from, int to)
        {
            _event[to] = _event[from];
            _source[to] = _source[from];
            _conf[to] = _conf[from];
            _emotion[to] = _emotion[from];
            _loss[to] = _loss[from];
            _location[to] = _location[from];
        }

        public int TotalCount()
        {
            int n = 0;
            for (int i = 0; i < _people; i++) n += _count[i];
            return n;
        }

        public ulong Digest()
        {
            HashSerializer hasher = new HashSerializer();
            Serialize(hasher, int.MaxValue, int.MaxValue);
            return hasher.Hash;
        }

        /// <summary>
        /// 对称序列化。读模式下校验：人数与上限一致、每人条数不超过上限、事件 ID 严格升序且存在（不超过 eventCount）、来源与数值范围、地点范围；通过后才替换。
        /// </summary>
        public void Serialize(ISerializer s, int eventCount, int households)
        {
            int people = _people;
            int cap = _cap;
            s.Serialize(ref people);
            s.Serialize(ref cap);
            bool reading = s.IsReading;
            if (reading && (people != _people || cap != _cap)) throw new InvalidDataException("记忆存档的人数或上限与当前不一致");
            int[] count = reading ? new int[_people] : _count;
            int[] ev = reading ? new int[_event.Length] : _event;
            int[] source = reading ? new int[_event.Length] : _source;
            int[] conf = reading ? new int[_event.Length] : _conf;
            int[] emotion = reading ? new int[_event.Length] : _emotion;
            int[] loss = reading ? new int[_event.Length] : _loss;
            int[] location = reading ? new int[_event.Length] : _location;
            for (int p = 0; p < _people; p++)
            {
                s.Serialize(ref count[p]);
                if (reading && (count[p] < 0 || count[p] > _cap)) throw new InvalidDataException("个人记忆条数超过上限: 人 " + (p + 1));
                for (int i = 0; i < count[p]; i++)
                {
                    int slot = p * _cap + i;
                    s.Serialize(ref ev[slot]);
                    s.Serialize(ref source[slot]);
                    s.Serialize(ref conf[slot]);
                    s.Serialize(ref emotion[slot]);
                    s.Serialize(ref loss[slot]);
                    s.Serialize(ref location[slot]);
                    if (!reading) continue;
                    if (ev[slot] < 1 || ev[slot] > eventCount) throw new InvalidDataException("记忆引用了不存在的事件: 人 " + (p + 1));
                    if (i > 0 && ev[slot] <= ev[slot - 1]) throw new InvalidDataException("个人记忆没有按事件 ID 严格升序: 人 " + (p + 1));
                    if (!MemorySource.IsValid(source[slot])) throw new InvalidDataException("记忆来源非法: 人 " + (p + 1));
                    if (conf[slot] < 0 || conf[slot] > 1000 || emotion[slot] < 0 || emotion[slot] > 1000 || loss[slot] < 0 || loss[slot] > 1000)
                        throw new InvalidDataException("记忆数值超出 0 到 1000: 人 " + (p + 1));
                    if (location[slot] < 0 || location[slot] > households) throw new InvalidDataException("记忆地点非法: 人 " + (p + 1));
                }
            }
            if (!reading) return;
            _count = count;
            _event = ev;
            _source = source;
            _conf = conf;
            _emotion = emotion;
            _loss = loss;
            _location = location;
        }
    }
}
