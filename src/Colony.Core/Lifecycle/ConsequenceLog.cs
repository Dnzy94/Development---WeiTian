using System;
using System.IO;
using Colony.Core.Kernel;

namespace Colony.Core.Lifecycle
{
    /// <summary>后果通道（位掩码）。S7 只有这三条；集体规范不在其中。</summary>
    public static class Channel
    {
        public const int Land = 1;
        public const int People = 2;
        public const int Household = 4;
        public const int All = 7;

        public static bool IsValid(int channel) { return channel == Land || channel == People || channel == Household; }
    }

    /// <summary>
    /// 后果种类。每一种固定属于一条通道（见 ChannelOf）。magnitude 与 target 的含义随种类而定，写在每一项后面。
    /// </summary>
    public static class ConsequenceKind
    {
        /// <summary>土地：洪水损伤。magnitude=被淹格子数；target=被淹的田块数。</summary>
        public const int FloodLand = 0;
        /// <summary>家户：洪水波及。magnitude=受影响家户数；target=受影响家户里编号最小的。</summary>
        public const int FloodHouseholds = 1;
        /// <summary>人：健康损失。magnitude=相关者的疾病严重度总和；target=0。</summary>
        public const int HealthLoss = 2;
        /// <summary>人：劳动力损失。magnitude=相关者的劳动贡献千分比总和；target=0。</summary>
        public const int LaborLoss = 3;
        /// <summary>家户：疾病暴发影响。magnitude=受影响家户数；target=受影响家户里编号最小的。</summary>
        public const int OutbreakHouseholds = 4;
        /// <summary>人：死亡带来的劳动力损失。magnitude=死者的劳动贡献千分比；target=死者。</summary>
        public const int DeathLabor = 5;
        /// <summary>家户：抚养负担变化。magnitude=变化后的抚养比（千分比）；target=家户。</summary>
        public const int DependencyChange = 6;
        /// <summary>人：新增一个被抚养者。magnitude=1；target=新生儿。</summary>
        public const int NewDependent = 7;
        /// <summary>人：技能历史。magnitude=里程碑时的技能值；target=技能编号（从 1 起）。</summary>
        public const int SkillHistory = 8;
        /// <summary>人：年龄段变化带来的劳动贡献。magnitude=变化后的劳动贡献千分比；target=本人。</summary>
        public const int AgeLabor = 9;
        /// <summary>家户：年龄段变化带来的抚养比。magnitude=变化后的抚养比；target=家户。</summary>
        public const int AgeDependency = 10;
        /// <summary>家户：孤儿被收养。magnitude=被收养的孩子数；target=收养家户。</summary>
        public const int Adoption = 11;
        /// <summary>家户：出生后的抚养比。magnitude=抚养比；target=家户。</summary>
        public const int BirthDependency = 12;

        public const int Count = 13;

        private static readonly int[] Channels = new int[]
        {
            Channel.Land, Channel.Household, Channel.People, Channel.People, Channel.Household, Channel.People, Channel.Household,
            Channel.People, Channel.People, Channel.People, Channel.Household, Channel.Household, Channel.Household
        };

        public static bool IsValid(int kind) { return kind >= 0 && kind < Count; }
        public static int ChannelOf(int kind) { return Channels[kind]; }
    }

    /// <summary>死因。</summary>
    public static class Cause
    {
        public const int Age = 0;
        public const int Disease = 1;
        public const int Malnutrition = 2;
        public const int Cold = 3;
        public const int Injury = 4;
        public const int Flood = 5;
        public const int Count = 6;

        public static bool IsValid(int cause) { return cause >= 0 && cause < Count; }
    }

    /// <summary>
    /// 后果日志：一条记录是（事件，通道，种类，数值，对象）。同一个事件的记录连续存放、事件编号不降；
    /// 同一个事件最多 4 条。日志只追加，是持久的历史，不被改写。
    /// </summary>
    public sealed class ConsequenceLog
    {
        public const int MaxPerEvent = 4;
        public const int MaxRecords = 400000;

        private int _count;
        private int[] _event = new int[64];
        private int[] _channel = new int[64];
        private int[] _kind = new int[64];
        private int[] _magnitude = new int[64];
        private int[] _target = new int[64];

        public int Count { get { return _count; } }

        /// <summary>读档提交：把另一份已校验的日志整体换进来。</summary>
        internal void CopyFrom(ConsequenceLog other)
        {
            _count = other._count;
            _event = other._event;
            _channel = other._channel;
            _kind = other._kind;
            _magnitude = other._magnitude;
            _target = other._target;
        }

        public int EventAt(int index) { Check(index); return _event[index]; }
        public int ChannelAt(int index) { Check(index); return _channel[index]; }
        public int KindAt(int index) { Check(index); return _kind[index]; }
        public int MagnitudeAt(int index) { Check(index); return _magnitude[index]; }
        public int TargetAt(int index) { Check(index); return _target[index]; }

        private void Check(int index)
        {
            if (index < 0 || index >= _count) throw new ArgumentOutOfRangeException("index");
        }

        /// <summary>某事件的第一条记录的下标；没有返回 -1。</summary>
        public int FirstIndexOf(int eventId)
        {
            int lo = 0;
            int hi = _count - 1;
            int found = -1;
            while (lo <= hi)
            {
                int mid = lo + (hi - lo) / 2;
                if (_event[mid] >= eventId)
                {
                    if (_event[mid] == eventId) found = mid;
                    hi = mid - 1;
                }
                else lo = mid + 1;
            }
            return found;
        }

        public int CountOf(int eventId)
        {
            int first = FirstIndexOf(eventId);
            if (first < 0) return 0;
            int n = 0;
            while (first + n < _count && _event[first + n] == eventId) n++;
            return n;
        }

        /// <summary>追加一条。事件编号必须不小于最后一条；同事件已满 4 条返回 false；日志满返回 false。非法参数抛异常。</summary>
        public bool Add(int eventId, int kind, int magnitude, int target)
        {
            if (eventId < 1) throw new ArgumentException("事件编号非法");
            if (!ConsequenceKind.IsValid(kind)) throw new ArgumentException("后果种类非法");
            if (magnitude < 0 || target < 0) throw new ArgumentException("后果数值不能为负");
            if (_count > 0 && eventId < _event[_count - 1]) throw new ArgumentException("后果记录的事件编号不能倒退");
            if (_count >= MaxRecords) return false;
            if (_count > 0 && _event[_count - 1] == eventId && CountOf(eventId) >= MaxPerEvent) return false;
            if (_count == _event.Length)
            {
                int cap = _count * 2;
                Array.Resize(ref _event, cap);
                Array.Resize(ref _channel, cap);
                Array.Resize(ref _kind, cap);
                Array.Resize(ref _magnitude, cap);
                Array.Resize(ref _target, cap);
            }
            _event[_count] = eventId;
            _channel[_count] = ConsequenceKind.ChannelOf(kind);
            _kind[_count] = kind;
            _magnitude[_count] = magnitude;
            _target[_count] = target;
            _count++;
            return true;
        }

        /// <summary>存档读写。读档时 eventCount 是事件日志的事件数，记录引用的事件必须存在。</summary>
        public void Serialize(ISerializer s, int eventCount)
        {
            bool reading = s.IsReading;
            int count = _count;
            s.Serialize(ref count);
            if (reading && (count < 0 || count > MaxRecords)) throw new InvalidDataException("后果记录数非法: " + count);
            int[] ev = reading ? new int[Math.Max(count, 64)] : _event;
            int[] ch = reading ? new int[Math.Max(count, 64)] : _channel;
            int[] kd = reading ? new int[Math.Max(count, 64)] : _kind;
            int[] mg = reading ? new int[Math.Max(count, 64)] : _magnitude;
            int[] tg = reading ? new int[Math.Max(count, 64)] : _target;
            int run = 0;
            for (int i = 0; i < count; i++)
            {
                s.Serialize(ref ev[i]);
                s.Serialize(ref ch[i]);
                s.Serialize(ref kd[i]);
                s.Serialize(ref mg[i]);
                s.Serialize(ref tg[i]);
                if (!reading) continue;
                if (ev[i] < 1 || ev[i] > eventCount) throw new InvalidDataException("后果引用的事件不存在: " + ev[i]);
                if (i > 0 && ev[i] < ev[i - 1]) throw new InvalidDataException("后果记录的事件编号倒退");
                if (!ConsequenceKind.IsValid(kd[i]) || ch[i] != ConsequenceKind.ChannelOf(kd[i])) throw new InvalidDataException("后果种类或通道非法");
                if (mg[i] < 0 || tg[i] < 0) throw new InvalidDataException("后果数值为负");
                run = (i > 0 && ev[i] == ev[i - 1]) ? run + 1 : 1;
                if (run > MaxPerEvent) throw new InvalidDataException("同一事件的后果超过 " + MaxPerEvent + " 条: " + ev[i]);
            }
            if (!reading) return;
            _count = count;
            _event = ev;
            _channel = ch;
            _kind = kd;
            _magnitude = mg;
            _target = tg;
        }
    }

    /// <summary>
    /// 玩家知情位：按键（事件编号或人编号）升序存放的稀疏位集合。只记录玩家下过命令的键。
    /// </summary>
    public sealed class KnowledgeSet
    {
        private int _count;
        private int[] _key = new int[16];
        private int[] _bits = new int[16];

        public int Count { get { return _count; } }

        internal void CopyFrom(KnowledgeSet other)
        {
            _count = other._count;
            _key = other._key;
            _bits = other._bits;
        }

        private int Find(int key)
        {
            int lo = 0;
            int hi = _count - 1;
            while (lo <= hi)
            {
                int mid = lo + (hi - lo) / 2;
                if (_key[mid] == key) return mid;
                if (_key[mid] < key) lo = mid + 1; else hi = mid - 1;
            }
            return ~lo;
        }

        public int Get(int key)
        {
            int at = Find(key);
            return at >= 0 ? _bits[at] : 0;
        }

        public void Set(int key, int bit)
        {
            int at = Find(key);
            if (at >= 0) { _bits[at] |= bit; return; }
            at = ~at;
            if (_count == _key.Length)
            {
                Array.Resize(ref _key, _count * 2);
                Array.Resize(ref _bits, _count * 2);
            }
            for (int i = _count; i > at; i--) { _key[i] = _key[i - 1]; _bits[i] = _bits[i - 1]; }
            _key[at] = key;
            _bits[at] = bit;
            _count++;
        }

        public void Serialize(ISerializer s, int maxKey, int bitMask)
        {
            bool reading = s.IsReading;
            int count = _count;
            s.Serialize(ref count);
            if (reading && (count < 0 || count > maxKey)) throw new InvalidDataException("知情记录数非法: " + count);
            int[] key = reading ? new int[Math.Max(count, 16)] : _key;
            int[] bits = reading ? new int[Math.Max(count, 16)] : _bits;
            for (int i = 0; i < count; i++)
            {
                s.Serialize(ref key[i]);
                s.Serialize(ref bits[i]);
                if (!reading) continue;
                if (key[i] < 1 || key[i] > maxKey || (i > 0 && key[i] <= key[i - 1])) throw new InvalidDataException("知情记录的键非法或未升序");
                if (bits[i] <= 0 || (bits[i] & ~bitMask) != 0) throw new InvalidDataException("知情位非法");
            }
            if (!reading) return;
            _count = count;
            _key = key;
            _bits = bits;
        }
    }
}
