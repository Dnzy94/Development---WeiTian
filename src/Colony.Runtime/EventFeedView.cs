using System;
using System.Collections.Generic;
using Colony.Core.Agriculture;
using Colony.Core.External;
using Colony.Core.Kernel;
using Colony.Core.Norms;
using Colony.Core.Observable;
using Colony.Core.Records;
using Colony.Core.Storage;
using Colony.Core.World;
using Colony.IO;

namespace Colony.Runtime
{
    public enum FeedKind
    {
        Birth = 0,
        Death = 1,
        Flood = 2,
        Outbreak = 3,
        IllnessWeek = 4,
        VisitorArrived = 5,
        VisitorOutcome = 6,
        TraderArrived = 7,
        TraderLeft = 8,
        CustomNoticed = 9,
        FuelLow = 10,
        Notice = 11
    }

    public sealed class FeedItem
    {
        /// <summary>游戏开始后的第几天（从 0 起；与 Year / Day 对应）。</summary>
        public int GameDay;
        public int Year;
        public int DayOfYear;
        public FeedKind Kind;
        private string _text = "";
        private UiText.Loc _message;
        /// <summary>条目文字，按当前界面语言生成（010：字符串表；英文与之前逐字相同）。</summary>
        public string Text { get { return _message != null ? _message.ToString() : _text; } set { _text = value ?? ""; _message = null; } }
        /// <summary>延迟翻译的条目文字（键 + 参数）。</summary>
        public UiText.Loc Message { get { return _message; } set { _message = value; } }
        /// <summary>需要玩家注意（来访者、燃料）。界面高亮，不自动弹窗。</summary>
        public bool Attention;
        /// <summary>编年史事件编号（可用于调查命令 35）；不是编年史条目时为 0。</summary>
        public int EventId;
        /// <summary>来访群编号；不是来访条目时为 0。</summary>
        public int Group;
        /// <summary>疾病周报：本周生病 / 康复人数。</summary>
        public int Ill, Recovered;
        public string DateText { get { return UiText.F("feed.date", Year, DayOfYear); } }
    }

    /// <summary>
    /// U6-B 事件流（只读读模型）。**只读 Core 的 Player 层**（ADR-0044：新面板不读 Oracle），不写 Core。
    /// 来源：
    /// - 编年史公开事件（ObservableFactsPlayerView 的增量游标）；生病 / 康复按游戏周（7 天）合并成一行；
    /// - 来访群到达与结局、商人到达与离开（ExternalPlayerView）；
    /// - 规范被注意（NormPlayerView）；
    /// - 燃料库存档位降到"低 / 空"（StoragePlayerView）。
    /// 每个 tick 最多刷新一次。读档或新游戏后：编年史条目从 Core 重新生成；来访、商人、规范、燃料这几类"变化检测"条目
    /// 只能从读档那一刻继续检测，读档前的这些条目不保留（界面会写一行说明）。
    /// </summary>
    public sealed class EventFeedView
    {
        public const int DaysPerWeek = 7;
        public const string LoadNotice = "Visitor, trader and custom records from before loading are not kept.";

        private readonly GameSession _session;
        private readonly int _maxItems;
        private readonly List<FeedItem> _items = new List<FeedItem>();   // 旧的在前，新的在后
        private Simulation _sim;
        private long _refreshedTick = -1;
        private int _cursor;
        private readonly Dictionary<int, FeedItem> _illWeek = new Dictionary<int, FeedItem>();
        private readonly Dictionary<int, FeedItem> _customWeek = new Dictionary<int, FeedItem>();
        private readonly Dictionary<FeedItem, List<UiText.Loc>> _customTypes = new Dictionary<FeedItem, List<UiText.Loc>>();
        private readonly Dictionary<int, int> _groupStatus = new Dictionary<int, int>();
        private bool[] _traderPresent = new bool[0];
        private int _noticed;
        private int _fuelBand = -1;
        private int _version;

        public EventFeedView(GameSession session, UiParams ui)
        {
            if (session == null) throw new ArgumentNullException("session");
            _session = session;
            _maxItems = ui == null ? 200 : ui.EventFeed.MaxItems;
        }

        /// <summary>最近的在前。</summary>
        public IList<FeedItem> Items
        {
            get
            {
                Refresh();
                List<KeyValuePair<int, FeedItem>> keyed = new List<KeyValuePair<int, FeedItem>>();
                for (int i = 0; i < _items.Count; i++) keyed.Add(new KeyValuePair<int, FeedItem>(i, _items[i]));
                keyed.Sort((a, b) => b.Value.GameDay != a.Value.GameDay ? b.Value.GameDay.CompareTo(a.Value.GameDay) : b.Key.CompareTo(a.Key));
                List<FeedItem> r = new List<FeedItem>(keyed.Count);
                foreach (KeyValuePair<int, FeedItem> kv in keyed) r.Add(kv.Value);
                return r.AsReadOnly();
            }
        }
        public int Count { get { Refresh(); return _items.Count; } }
        public int AttentionCount { get { Refresh(); int n = 0; foreach (FeedItem i in _items) if (i.Attention) n++; return n; } }
        /// <summary>内容每变化一次加一（界面用来判断要不要重画）。</summary>
        public int Version { get { Refresh(); return _version; } }
        /// <summary>这一段记录是读档后开始的（读档前的来访 / 商人 / 规范记录没有保留）。</summary>
        public bool StartedAfterLoad { get { Refresh(); return _startedAfterLoad; } private set { _startedAfterLoad = value; } }
        private bool _startedAfterLoad;

        public void Refresh()
        {
            Simulation sim = _session.Simulation;
            if (!ReferenceEquals(sim, _sim)) Reset(sim);
            if (_refreshedTick == sim.Tick) return;
            _refreshedTick = sim.Tick;
            int before = _items.Count;
            int changed = _version;
            ReadChronicle(sim);
            ReadVisitors(sim);
            ReadTraders(sim);
            ReadCustoms(sim);
            ReadFuel(sim);
            while (_items.Count > _maxItems) { FeedItem old = _items[0]; _items.RemoveAt(0); if (old.Kind == FeedKind.IllnessWeek || old.Kind == FeedKind.CustomNoticed) RemoveWeek(old); }
            if (_items.Count != before) _version++;
            if (changed == _version) { /* 疾病周报原地更新时也算变化，在 AddIll 里已加 */ }
        }

        private void Reset(Simulation sim)
        {
            bool afterLoad = _sim != null;   // 之前接过一个模拟、现在换了（读档）；第一次接上时不算
            _sim = sim;
            _items.Clear();
            _illWeek.Clear();
            _customWeek.Clear();
            _customTypes.Clear();
            _groupStatus.Clear();
            _cursor = 0;
            _refreshedTick = -1;
            ExternalPlayerView ext = sim.Player.Get<ExternalPlayerView>();
            _traderPresent = new bool[(ext == null ? 0 : ext.TraderCount) + 1];
            if (ext != null) for (int t = 1; t <= ext.TraderCount; t++) _traderPresent[t] = ext.TraderPresent(t);
            if (ext != null) for (int i = 0; i < ext.PendingGroupCount; i++) { int g = ext.PendingGroupAt(i); _groupStatus[g] = ext.GroupStatus(g); }
            NormPlayerView norms = sim.Player.Get<NormPlayerView>();
            _noticed = norms == null ? 0 : norms.NoticedCount;
            StoragePlayerView st = sim.Player.Get<StoragePlayerView>();
            _fuelBand = st == null ? -1 : st.StockBand(ResourceKind.Fuel);
            StartedAfterLoad = afterLoad;
            if (StartedAfterLoad) Add(Today(sim), FeedKind.Notice, UiText.Msg("feed.load_notice"), false, 0, 0);
            // 读档时已在等待的来访群：仍然列出（它们此刻确实在等，玩家需要知道）
            if (ext != null) for (int i = 0; i < ext.PendingGroupCount; i++) AddVisitor(sim, ext, ext.PendingGroupAt(i));
            _version++;
        }

        // ---------- 编年史 ----------

        private void ReadChronicle(Simulation sim)
        {
            ObservableFactsPlayerView f = sim.Player.Get<ObservableFactsPlayerView>();
            if (f == null) return;
            for (int id = f.NextPublicEventId(_cursor); id != 0; id = f.NextPublicEventId(_cursor))
            {
                _cursor = id;
                int type = f.PublicEventTypeById(id);
                int day = ToGameDay(f.PublicEventDayById(id));
                switch (type)
                {
                    case EventType.Birth: Add(day, FeedKind.Birth, UiText.Msg("feed.birth"), false, id, 0); break;
                    case EventType.Death: Add(day, FeedKind.Death, UiText.Msg("feed.death"), false, id, 0); break;
                    case EventType.Flood: Add(day, FeedKind.Flood, UiText.Msg("feed.flood"), false, id, 0); break;
                    case EventType.Outbreak: Add(day, FeedKind.Outbreak, UiText.Msg("feed.outbreak"), true, id, 0); break;
                    case EventType.IllnessOnset: AddIll(day, 1, 0); break;
                    case EventType.Recovery: AddIll(day, 0, 1); break;
                }
            }
        }

        private void AddIll(int day, int ill, int rec)
        {
            int week = day / DaysPerWeek;
            FeedItem it;
            if (!_illWeek.TryGetValue(week, out it))
            {
                it = Add(week * DaysPerWeek, FeedKind.IllnessWeek, null, false, 0, 0);
                _illWeek[week] = it;
            }
            it.Ill += ill;
            it.Recovered += rec;
            it.Message = UiText.Msg("feed.illness_week", it.Ill, it.Recovered);
            _version++;
        }

        private void AddCustom(int day, UiText.Loc label)
        {
            int week = day / DaysPerWeek;
            FeedItem it;
            if (!_customWeek.TryGetValue(week, out it))
            {
                it = Add(week * DaysPerWeek, FeedKind.CustomNoticed, null, false, 0, 0);
                _customWeek[week] = it;
                _customTypes[it] = new List<UiText.Loc>();
            }
            List<UiText.Loc> types = _customTypes[it];
            it.Ill++;   // 本周被注意的规范数（复用计数字段）
            if (!types.Exists(t => t.Key == label.Key)) types.Add(label);
            it.Message = it.Ill == 1 ? UiText.Msg("feed.custom_one", label) : UiText.Msg("feed.custom_many", it.Ill, UiText.List(types.ToArray()));
            _version++;
        }

        private void RemoveWeek(FeedItem item)
        {
            if (item.Kind == FeedKind.CustomNoticed)
            {
                int cw = item.GameDay / DaysPerWeek;
                FeedItem c;
                if (_customWeek.TryGetValue(cw, out c) && ReferenceEquals(c, item)) _customWeek.Remove(cw);
                _customTypes.Remove(item);
                return;
            }
            int week = item.GameDay / DaysPerWeek;
            FeedItem cur;
            if (_illWeek.TryGetValue(week, out cur) && ReferenceEquals(cur, item)) _illWeek.Remove(week);
        }

        // ---------- 来访者 ----------

        private void ReadVisitors(Simulation sim)
        {
            ExternalPlayerView ext = sim.Player.Get<ExternalPlayerView>();
            if (ext == null) return;
            for (int i = 0; i < ext.PendingGroupCount; i++)
            {
                int g = ext.PendingGroupAt(i);
                if (!_groupStatus.ContainsKey(g)) { _groupStatus[g] = ext.GroupStatus(g); AddVisitor(sim, ext, g); }
            }
            List<int> keys = new List<int>(_groupStatus.Keys);
            foreach (int g in keys)
            {
                int now = ext.GroupStatus(g);
                int was = _groupStatus[g];
                if (now == was) continue;
                _groupStatus[g] = now;
                string what = now == VisitStatus.Accepted ? "outcome.joined" : now == VisitStatus.Rejected ? "outcome.rejected"
                    : now == VisitStatus.Expired ? "outcome.expired" : now == VisitStatus.Hosted ? "outcome.hosted" : now == VisitStatus.Pending ? "outcome.pending" : null;
                if (what == null) continue;
                Add(Today(sim), FeedKind.VisitorOutcome, UiText.Msg("feed.visitor_outcome", g, UiText.Msg(what)), now == VisitStatus.Pending, 0, g);
            }
        }

        private void AddVisitor(Simulation sim, ExternalPlayerView ext, int g)
        {
            int n = ext.GroupSize(g);
            Add(Today(sim), FeedKind.VisitorArrived, UiText.Msg("feed.visitor_arrived", n, VisitorView.KindMsg(ext.GroupKind(g), n), VisitorView.ReasonMsg(ext.GroupReason(g))), true, 0, g);
        }

        // ---------- 商人、规范、燃料 ----------

        private void ReadTraders(Simulation sim)
        {
            ExternalPlayerView ext = sim.Player.Get<ExternalPlayerView>();
            if (ext == null) return;
            for (int t = 1; t <= ext.TraderCount && t < _traderPresent.Length; t++)
            {
                bool now = ext.TraderPresent(t);
                if (now == _traderPresent[t]) continue;
                _traderPresent[t] = now;
                Add(Today(sim), now ? FeedKind.TraderArrived : FeedKind.TraderLeft, UiText.Msg(now ? "feed.trader_arrived" : "feed.trader_left"), false, 0, 0);
            }
        }

        private void ReadCustoms(Simulation sim)
        {
            NormPlayerView norms = sim.Player.Get<NormPlayerView>();
            if (norms == null) return;
            for (int k = _noticed; k < norms.NoticedCount; k++)
            {
                int id = norms.NoticedAt(k);
                AddCustom(Today(sim), UiText.Msg(CustomKey(norms.TypeOf(id))));
            }
            if (norms.NoticedCount > _noticed) _noticed = norms.NoticedCount;
        }

        private void ReadFuel(Simulation sim)
        {
            StoragePlayerView st = sim.Player.Get<StoragePlayerView>();
            if (st == null) return;
            int band = st.StockBand(ResourceKind.Fuel);
            if (band == _fuelBand) return;
            int was = _fuelBand;
            _fuelBand = band;
            if (was < 0) return;
            if (band == StoragePlayerView.BandEmpty && was != StoragePlayerView.BandEmpty) Add(Today(sim), FeedKind.FuelLow, UiText.Msg("feed.fuel_empty"), true, 0, 0);
            else if (band == StoragePlayerView.BandLow && was > StoragePlayerView.BandLow) Add(Today(sim), FeedKind.FuelLow, UiText.Msg("feed.fuel_low"), true, 0, 0);
        }

        // ---------- 工具 ----------

        private FeedItem Add(int gameDay, FeedKind kind, UiText.Loc text, bool attention, int eventId, int group)
        {
            FeedItem it = new FeedItem();
            it.GameDay = gameDay < 0 ? 0 : gameDay;
            it.Year = it.GameDay / ClimateModel.DaysPerYear + 1;
            it.DayOfYear = it.GameDay % ClimateModel.DaysPerYear + 1;
            it.Kind = kind;
            it.Message = text;
            it.Attention = attention;
            it.EventId = eventId;
            it.Group = group;
            _items.Add(it);
            _version++;
            return it;
        }

        /// <summary>Core 的全局日（含预热年）→ 游戏开始后的第几天。</summary>
        public static int ToGameDay(int globalDay) { return globalDay - ClimateSystem.FirstGameYear * ClimateModel.DaysPerYear; }

        /// <summary>今天（已经结算完的最后一天）。</summary>
        public static int Today(Simulation sim)
        {
            GameTime t = sim.Time;
            return (t.Year - 1) * ClimateModel.DaysPerYear + (t.DayOfYear - 1);
        }

        /// <summary>规范类型的字符串表键。</summary>
        public static string CustomKey(int normType)
        {
            switch (normType)
            {
                case NormType.Avoidance: return "custom.avoidance";
                case NormType.Seasonal: return "custom.seasonal";
                case NormType.Storage: return "custom.storage";
                case NormType.Safety: return "custom.safety";
                case NormType.Work: return "custom.work";
                default: return "custom.unknown";
            }
        }

        public static string CustomLabel(int normType)
        {
            switch (normType)
            {
                case NormType.Avoidance: return "avoid a place";
                case NormType.Seasonal: return "a seasonal practice";
                case NormType.Storage: return "how to keep stores";
                case NormType.Safety: return "a safety practice";
                case NormType.Work: return "a way of working";
                default: return "unknown";
            }
        }
    }
}
