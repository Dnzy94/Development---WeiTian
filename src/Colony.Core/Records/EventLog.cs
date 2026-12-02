using System;
using System.IO;
using Colony.Core.Kernel;

namespace Colony.Core.Records
{
    /// <summary>事件类型。编号同时是 RecordsParams 里每类事件权重数组的下标。</summary>
    public static class EventType
    {
        public const int Flood = 0;
        public const int IllnessOnset = 1;
        public const int Recovery = 2;
        public const int Grievance = 3;

        public const int Birth = 4;
        public const int Death = 5;
        public const int AgeTransition = 6;
        public const int SkillGrowth = 7;
        public const int Outbreak = 8;
        public const int HouseholdChange = 9;

        /// <summary>S9：外部世界事件。远征（含其子事件：受伤、发现）。</summary>
        public const int Expedition = 10;
        /// <summary>S9：外来者到达（接纳、收留）。</summary>
        public const int Arrival = 11;
        /// <summary>S9：离开（迁出）。</summary>
        public const int Departure = 12;
        /// <summary>S9：与来访商人的交易。</summary>
        public const int Trade = 13;

        /// <summary>事件类型总数：S3d 的 4 种加上 S7 的 6 种、S9 的 4 种。记忆的情绪与损失参数只覆盖前 4 种（RecordsParams.EventTypeCount），其余由生命周期系统自己给值。</summary>
        public const int MaxTypes = 14;

        /// <summary>S3d 的 4 种类型（旧日志只接受它们）。</summary>
        public static bool IsValid(int type) { return type >= 0 && type < RecordsParams.EventTypeCount; }

        /// <summary>扩展日志（S7）接受的类型：S3d 的 4 种加上生命周期的 6 种。</summary>
        public static bool IsValidExtended(int type) { return type >= 0 && type < MaxTypes; }

        /// <summary>玩家层可见的事件类型：洪水、发病、痊愈（积怨是私人的，只在真相层可见）。</summary>
        public static bool IsPublic(int type) { return type == Flood || type == IllnessOnset || type == Recovery || type == Birth || type == Death || type == Outbreak; }
    }

    /// <summary>一条不可变的历史事件（值拷贝）。参与者在 EventLog 的参与者池里，用 EventLog.ParticipantAt 取。</summary>
    public struct EventRecord
    {
        public int Id;
        public int Day;
        public int Type;
        public int Location;
        public int ParticipantStart;
        public int ParticipantCount;
        public int Parent;
        public int Severity;
        public int Channels;
        public ulong Key;
    }

    /// <summary>
    /// 事件日志：只追加的历史真相。
    /// - 事件 ID 从 1 开始连续递增，由创建顺序决定（同一天内的创建顺序是确定的），因此与存档、回放兼容。
    /// - Day 是全局日，整个日志不递减。Location 是家户 ID（0 表示不适用；目前没有空间系统，家户是唯一的「地点」，属暂定占位）。
    /// - Parent 是更早事件的 ID（0 表示没有父事件）。Severity 0 到 1000。
    /// - Channels 是后果通道占位（本里程碑不实现后果沉降，恒为 0；读档时非 0 视为损坏）。
    /// - Key 是确定性键 Rng.Hash(seed, Event, id, type)，读档时重算校验。
    /// - 容量满时丢弃新事件并计数（Dropped，参与哈希与存档）。事件一旦写入不可修改。
    /// </summary>
    public sealed class EventLog
    {
        public const int MaxEvents = 200000;
        public const int MaxParticipantsPerEvent = 8;
        public const int MaxParticipantPool = 800000;

        private readonly ulong _seed;
        private readonly int _people;
        private int _households; // K4：事件地点（家户 ID）的上限，随新家户增长
        private int _count;
        private int _poolCount;
        private int _dropped;
        private int[] _day = new int[64];
        private int[] _type = new int[64];
        private int[] _location = new int[64];
        private int[] _pStart = new int[64];
        private int[] _pCount = new int[64];
        private int[] _parent = new int[64];
        private int[] _severity = new int[64];
        private int[] _channels = new int[64];
        private ulong[] _key = new ulong[64];
        private int[] _pool = new int[128];
        private readonly bool _extended;

        private bool TypeOk(int type) { return _extended ? EventType.IsValidExtended(type) : EventType.IsValid(type); }

        public EventLog(ulong seed, int people, int households)
            : this(seed, people, households, false)
        {
        }

        /// <summary>extendedTypes 为 true 时接受 S7 的生命周期事件类型；false 与 S3d 完全一致。</summary>
        public EventLog(ulong seed, int people, int households, bool extendedTypes)
        {
            _extended = extendedTypes;
            _seed = seed;
            _people = people;
            _households = households;
        }

        /// <summary>K4：新家户建立后放宽地点上限（只增不减）。</summary>
        internal void SetHouseholdLimit(int households)
        {
            if (households < _households) throw new ArgumentOutOfRangeException("households");
            _households = households;
        }

        /// <summary>是否接受 S7 的生命周期事件类型。</summary>
        public bool Extended { get { return _extended; } }

        public int Count { get { return _count; } }
        public int Dropped { get { return _dropped; } }
        public int ParticipantPoolCount { get { return _poolCount; } }

        public static ulong KeyFor(ulong seed, int id, int type)
        {
            return Rng.Hash(seed, RngDomain.Event, id, type);
        }

        /// <summary>
        /// 追加一条事件，返回它的 ID；参数非法抛异常；日志已满返回 0（Dropped 加一）。
        /// 参与者按给定顺序保存（调用方负责确定性的顺序）。
        /// </summary>
        public int Append(int day, int type, int location, int[] participants, int parent, int severity)
        {
            if (participants == null) throw new ArgumentNullException("participants");
            if (!TypeOk(type)) throw new ArgumentException("事件类型非法: " + type);
            if (participants.Length > MaxParticipantsPerEvent) throw new ArgumentException("参与者过多");
            if (severity < 0 || severity > 1000) throw new ArgumentException("严重度必须在 0 到 1000 之间");
            if (location < 0 || location > _households) throw new ArgumentException("地点（家户 ID）非法: " + location);
            if (parent < 0 || parent > _count) throw new ArgumentException("父事件必须是已存在的事件: " + parent);
            if (_count > 0 && day < _day[_count - 1]) throw new ArgumentException("事件时间不能早于上一条事件");
            for (int i = 0; i < participants.Length; i++)
            {
                if (participants[i] < 1 || participants[i] > _people) throw new ArgumentException("参与者 ID 非法: " + participants[i]);
            }
            if (_count >= MaxEvents || _poolCount + participants.Length > MaxParticipantPool)
            {
                _dropped++;
                return 0;
            }
            if (_count == _day.Length) Grow();
            while (_poolCount + participants.Length > _pool.Length) Array.Resize(ref _pool, _pool.Length * 2);

            int index = _count;
            int id = index + 1;
            _day[index] = day;
            _type[index] = type;
            _location[index] = location;
            _pStart[index] = _poolCount;
            _pCount[index] = participants.Length;
            _parent[index] = parent;
            _severity[index] = severity;
            _channels[index] = 0;
            _key[index] = KeyFor(_seed, id, type);
            for (int i = 0; i < participants.Length; i++) _pool[_poolCount + i] = participants[i];
            _poolCount += participants.Length;
            _count++;
            return id;
        }

        private void Grow()
        {
            int size = _day.Length * 2;
            Array.Resize(ref _day, size);
            Array.Resize(ref _type, size);
            Array.Resize(ref _location, size);
            Array.Resize(ref _pStart, size);
            Array.Resize(ref _pCount, size);
            Array.Resize(ref _parent, size);
            Array.Resize(ref _severity, size);
            Array.Resize(ref _channels, size);
            Array.Resize(ref _key, size);
        }

        private int Index(int id)
        {
            if (id < 1 || id > _count) throw new ArgumentOutOfRangeException("id");
            return id - 1;
        }

        public bool Exists(int id) { return id >= 1 && id <= _count; }
        public int DayOf(int id) { return _day[Index(id)]; }
        public int TypeOf(int id) { return _type[Index(id)]; }
        public int LocationOf(int id) { return _location[Index(id)]; }
        public int ParentOf(int id) { return _parent[Index(id)]; }
        public int SeverityOf(int id) { return _severity[Index(id)]; }
        public int ChannelsOf(int id) { return _channels[Index(id)]; }
        public ulong KeyOf(int id) { return _key[Index(id)]; }

        /// <summary>
        /// 登记事件的后果通道位掩码（1 土地、2 人、4 家户社会状态）。只能在事件刚追加之后、写入后果的同一次调用里设置一次（原来是 0 才可设置），之后事件不可变。
        /// </summary>
        public void SetChannels(int id, int mask)
        {
            int i = Index(id);
            if (mask < 0 || mask > 7) throw new ArgumentOutOfRangeException("mask");
            if (_channels[i] != 0) throw new InvalidOperationException("事件的后果通道已登记，事件是不可变的历史");
            _channels[i] = mask;
        }
        public int ParticipantCount(int id) { return _pCount[Index(id)]; }

        public int ParticipantAt(int id, int position)
        {
            int i = Index(id);
            if (position < 0 || position >= _pCount[i]) throw new ArgumentOutOfRangeException("position");
            return _pool[_pStart[i] + position];
        }

        public bool HasParticipant(int id, int person)
        {
            int i = Index(id);
            for (int k = 0; k < _pCount[i]; k++)
            {
                if (_pool[_pStart[i] + k] == person) return true;
            }
            return false;
        }

        public EventRecord Get(int id)
        {
            int i = Index(id);
            EventRecord r = new EventRecord();
            r.Id = id;
            r.Day = _day[i];
            r.Type = _type[i];
            r.Location = _location[i];
            r.ParticipantStart = _pStart[i];
            r.ParticipantCount = _pCount[i];
            r.Parent = _parent[i];
            r.Severity = _severity[i];
            r.Channels = _channels[i];
            r.Key = _key[i];
            return r;
        }

        public ulong Digest()
        {
            HashSerializer hasher = new HashSerializer();
            Serialize(hasher);
            return hasher.Hash;
        }

        /// <summary>
        /// 对称序列化。读模式下校验：ID 连续、时间不递减、类型、地点、父事件早于自身、严重度、通道为 0、参与者池连续且 ID 合法、确定性键与重算一致；
        /// 全部通过后才替换内部数组。
        /// </summary>
        public void Serialize(ISerializer s)
        {
            int count = _count;
            int pool = _poolCount;
            int dropped = _dropped;
            s.Serialize(ref count);
            s.Serialize(ref pool);
            s.Serialize(ref dropped);
            bool reading = s.IsReading;
            if (reading)
            {
                if (count < 0 || count > MaxEvents) throw new InvalidDataException("事件数量非法: " + count);
                if (pool < 0 || pool > MaxParticipantPool) throw new InvalidDataException("参与者池大小非法: " + pool);
                if (dropped < 0) throw new InvalidDataException("丢弃计数非法: " + dropped);
            }
            int[] day = reading ? new int[count] : _day;
            int[] type = reading ? new int[count] : _type;
            int[] location = reading ? new int[count] : _location;
            int[] pStart = reading ? new int[count] : _pStart;
            int[] pCount = reading ? new int[count] : _pCount;
            int[] parent = reading ? new int[count] : _parent;
            int[] severity = reading ? new int[count] : _severity;
            int[] channels = reading ? new int[count] : _channels;
            ulong[] key = reading ? new ulong[count] : _key;
            int[] poolData = reading ? new int[pool] : _pool;
            int running = 0;
            for (int i = 0; i < count; i++)
            {
                s.Serialize(ref day[i]);
                s.Serialize(ref type[i]);
                s.Serialize(ref location[i]);
                s.Serialize(ref pStart[i]);
                s.Serialize(ref pCount[i]);
                s.Serialize(ref parent[i]);
                s.Serialize(ref severity[i]);
                s.Serialize(ref channels[i]);
                s.Serialize(ref key[i]);
                if (!reading) continue;
                int id = i + 1;
                if (!TypeOk(type[i])) throw new InvalidDataException("事件类型非法: 事件 " + id);
                if (i > 0 && day[i] < day[i - 1]) throw new InvalidDataException("事件时间递减: 事件 " + id);
                if (day[i] < 0) throw new InvalidDataException("事件时间为负: 事件 " + id);
                if (location[i] < 0 || location[i] > _households) throw new InvalidDataException("事件地点非法: 事件 " + id);
                if (parent[i] < 0 || parent[i] >= id) throw new InvalidDataException("父事件必须早于自身: 事件 " + id);
                if (severity[i] < 0 || severity[i] > 1000) throw new InvalidDataException("事件严重度非法: 事件 " + id);
                if (channels[i] < 0 || channels[i] > 7 || (!_extended && channels[i] != 0)) throw new InvalidDataException("后果通道位掩码非法: 事件 " + id);
                if (pCount[i] < 0 || pCount[i] > MaxParticipantsPerEvent) throw new InvalidDataException("参与者数量非法: 事件 " + id);
                if (pStart[i] != running) throw new InvalidDataException("参与者池不连续: 事件 " + id);
                running += pCount[i];
                if (key[i] != KeyFor(_seed, id, type[i])) throw new InvalidDataException("事件确定性键与种子不一致: 事件 " + id);
            }
            if (reading && running != pool) throw new InvalidDataException("参与者池大小与事件不一致");
            for (int i = 0; i < pool; i++)
            {
                s.Serialize(ref poolData[i]);
                if (reading && (poolData[i] < 1 || poolData[i] > _people)) throw new InvalidDataException("参与者 ID 非法: 池位置 " + i);
            }
            if (!reading) return;
            int capacity = count < 64 ? 64 : count;
            Array.Resize(ref day, capacity);
            Array.Resize(ref type, capacity);
            Array.Resize(ref location, capacity);
            Array.Resize(ref pStart, capacity);
            Array.Resize(ref pCount, capacity);
            Array.Resize(ref parent, capacity);
            Array.Resize(ref severity, capacity);
            Array.Resize(ref channels, capacity);
            Array.Resize(ref key, capacity);
            int poolCapacity = pool < 128 ? 128 : pool;
            Array.Resize(ref poolData, poolCapacity);
            _day = day;
            _type = type;
            _location = location;
            _pStart = pStart;
            _pCount = pCount;
            _parent = parent;
            _severity = severity;
            _channels = channels;
            _key = key;
            _pool = poolData;
            _count = count;
            _poolCount = pool;
            _dropped = dropped;
        }
    }
}
