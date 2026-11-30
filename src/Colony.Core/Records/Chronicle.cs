using System;

namespace Colony.Core.Records
{
    /// <summary>
    /// 编年史：对事件日志的只读查询（时间线视角）。没有自己的存储，每次查询都直接读 EventLog，因此不是第二份真相；
    /// 不生成文字，不排序展示，只回答「某段时间有哪些事件」「某事件的因果链」「某人经历过哪些事件」。
    /// 时间线顺序就是事件 ID 顺序（同时也是时间顺序）。
    /// </summary>
    public sealed class Chronicle
    {
        private readonly EventLog _log;

        public Chronicle(EventLog log)
        {
            if (log == null) throw new ArgumentNullException("log");
            _log = log;
        }

        public int Count { get { return _log.Count; } }

        /// <summary>第一条发生在 day 当天或之后的事件 ID，没有返回 0。</summary>
        public int FirstOnOrAfter(int day)
        {
            int low = 1;
            int high = _log.Count;
            int found = 0;
            while (low <= high)
            {
                int mid = (low + high) / 2;
                if (_log.DayOf(mid) >= day) { found = mid; high = mid - 1; }
                else low = mid + 1;
            }
            return found;
        }

        /// <summary>
        /// 查询 [fromDay, toDay] 内（含两端）指定类型（-1 表示任意类型）的事件，按时间线顺序把前 buffer.Length 个 ID 写入 buffer，返回匹配总数。
        /// </summary>
        public int Query(int fromDay, int toDay, int type, int[] buffer)
        {
            if (buffer == null) throw new ArgumentNullException("buffer");
            int total = 0;
            int id = FirstOnOrAfter(fromDay);
            if (id == 0) return 0;
            for (; id <= _log.Count; id++)
            {
                if (_log.DayOf(id) > toDay) break;
                if (type >= 0 && _log.TypeOf(id) != type) continue;
                if (total < buffer.Length) buffer[total] = id;
                total++;
            }
            return total;
        }

        public int CountBetween(int fromDay, int toDay, int type)
        {
            return Query(fromDay, toDay, type, new int[0]);
        }

        /// <summary>某类型最近一条事件的 ID，没有返回 0。</summary>
        public int LatestOfType(int type)
        {
            for (int id = _log.Count; id >= 1; id--)
            {
                if (_log.TypeOf(id) == type) return id;
            }
            return 0;
        }

        /// <summary>直接以 parent 为父事件的事件，按时间线顺序写入 buffer，返回总数。</summary>
        public int Children(int parent, int[] buffer)
        {
            if (buffer == null) throw new ArgumentNullException("buffer");
            int total = 0;
            for (int id = parent + 1; id <= _log.Count; id++)
            {
                if (_log.ParentOf(id) != parent) continue;
                if (total < buffer.Length) buffer[total] = id;
                total++;
            }
            return total;
        }

        /// <summary>沿父事件一直追溯到根事件（没有父事件的那条）。</summary>
        public int Root(int id)
        {
            int current = id;
            while (_log.ParentOf(current) != 0) current = _log.ParentOf(current);
            return current;
        }

        /// <summary>事件在因果链中的深度，根事件为 0。</summary>
        public int Depth(int id)
        {
            int depth = 0;
            int current = id;
            while (_log.ParentOf(current) != 0) { current = _log.ParentOf(current); depth++; }
            return depth;
        }

        /// <summary>某人参与的事件，按时间线顺序写入 buffer，返回总数。</summary>
        public int ForParticipant(int person, int[] buffer)
        {
            if (buffer == null) throw new ArgumentNullException("buffer");
            int total = 0;
            for (int id = 1; id <= _log.Count; id++)
            {
                if (!_log.HasParticipant(id, person)) continue;
                if (total < buffer.Length) buffer[total] = id;
                total++;
            }
            return total;
        }

        /// <summary>玩家可见（公开类型）的事件总数。</summary>
        public int PublicCount()
        {
            int n = 0;
            for (int id = 1; id <= _log.Count; id++)
            {
                if (EventType.IsPublic(_log.TypeOf(id))) n++;
            }
            return n;
        }

        /// <summary>第 position 条（从 0 起）公开事件的 ID。</summary>
        public int PublicAt(int position)
        {
            if (position < 0) throw new ArgumentOutOfRangeException("position");
            int n = 0;
            for (int id = 1; id <= _log.Count; id++)
            {
                if (!EventType.IsPublic(_log.TypeOf(id))) continue;
                if (n == position) return id;
                n++;
            }
            throw new ArgumentOutOfRangeException("position");
        }
    }
}
