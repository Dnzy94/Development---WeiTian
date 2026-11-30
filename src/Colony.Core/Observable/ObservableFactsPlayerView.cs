using System;
using Colony.Core.Lifecycle;
using Colony.Core.Needs;
using Colony.Core.Population;
using Colony.Core.Records;
using Colony.Core.Skills;

namespace Colony.Core.Observable
{
    /// <summary>
    /// U6-B（ADR-0044，Proposed）：玩家可观察事实（"村里人合理知道的事"）。只读，不改模拟，不进 StateHash，不存档。
    /// 与其他 Player 视图同一约定：只返回 int、参数只用 int（是 / 否用 1 / 0；未知用 -1）。
    ///
    /// 给：居民是否存在过 / 在世、所在家户、当前岗位类别、年龄段、死亡日（编年史已公开死亡）；
    ///     公开事件的编号（可用于命令 35）与增量读取；已公开的书与创新（作者 / 发明人、日期、行业）。
    /// 不给：精确年龄、健康、技能、天赋、死因（死因须用命令 37 调查，见 LifecyclePlayerView）。Core 没有姓名。
    ///
    /// 作为独立的类，不改动既有 Player 视图的公开成员（既有视图的成员白名单测试保持不变）。
    /// </summary>
    public sealed class ObservableFactsPlayerView
    {
        public const int Unknown = -1;

        private readonly PopulationSystem _population;
        private readonly NeedsSystem _needs;
        private readonly LifecycleSystem _lifecycle;
        private readonly SkillsSystem _skills;
        private readonly RecordsSystem _records;

        public ObservableFactsPlayerView(PopulationSystem population, NeedsSystem needs, LifecycleSystem lifecycle, SkillsSystem skills, RecordsSystem records)
        {
            if (population == null) throw new ArgumentNullException("population");
            if (needs == null) throw new ArgumentNullException("needs");
            if (lifecycle == null) throw new ArgumentNullException("lifecycle");
            if (skills == null) throw new ArgumentNullException("skills");
            if (records == null) throw new ArgumentNullException("records");
            _population = population;
            _needs = needs;
            _lifecycle = lifecycle;
            _skills = skills;
            _records = records;
        }

        private PopulationModel Pop { get { return _population.Model; } }

        // ---------- 居民 ----------

        /// <summary>居民编号的上限（含未使用的保留位）。</summary>
        public int PersonSlots { get { return Pop.PersonCount; } }

        /// <summary>1 = 这个编号是一个真实存在过的居民（开局、出生或落户）；0 = 无效或未使用的保留位。</summary>
        public int Exists(int personId) { return Valid(personId) && Pop.HouseholdOf(personId) != 0 ? 1 : 0; }

        public int IsAlive(int personId) { return Exists(personId) == 1 && Pop.IsAlive(personId) ? 1 : 0; }

        /// <summary>所在家户（不存在时 0）。</summary>
        public int HouseholdOf(int personId) { return Exists(personId) == 1 ? Pop.HouseholdOf(personId) : 0; }

        /// <summary>当前岗位类别（Job 编号；0 = 没有岗位；已故或不存在时 0）。</summary>
        public int JobCategoryOf(int personId) { return IsAlive(personId) == 1 ? Pop.JobOf(personId) : 0; }

        /// <summary>年龄段（AgeBand.Child / Worker / Elderly）；不在世时 -1。不给精确年龄。</summary>
        public int AgeBandOf(int personId) { return IsAlive(personId) == 1 ? _needs.Model.Band(personId) : Unknown; }

        /// <summary>死亡日（全局日；在世或不存在时 -1）。编年史已公开死亡；死因仍须调查。</summary>
        public int DeathDayOf(int personId)
        {
            if (Exists(personId) == 0 || Pop.IsAlive(personId)) return Unknown;
            int d = _lifecycle.Model.DeathDay(personId);
            return d > 0 ? d : Unknown;
        }

        // ---------- 家户 ----------

        public int HouseholdCount { get { return Pop.HouseholdCount; } }

        /// <summary>家户在世成员数（Core 的 PopulationModel.HouseholdMemberCount 含已故成员，这里只数在世的）。</summary>
        public int HouseholdMemberCount(int householdId)
        {
            if (householdId < 1 || householdId > Pop.HouseholdCount) return 0;
            int n = 0;
            for (int id = 1; id <= Pop.PersonCount; id++) if (Pop.HouseholdOf(id) == householdId && Pop.IsAlive(id)) n++;
            return n;
        }

        /// <summary>家户里第 position 个在世成员（按编号升序，从 0 起）；越界返回 0。</summary>
        public int HouseholdMemberAt(int householdId, int position)
        {
            if (position < 0 || householdId < 1 || householdId > Pop.HouseholdCount) return 0;
            int n = 0;
            for (int id = 1; id <= Pop.PersonCount; id++)
            {
                if (Pop.HouseholdOf(id) != householdId || !Pop.IsAlive(id)) continue;
                if (n == position) return id;
                n++;
            }
            return 0;
        }

        // ---------- 编年史（公开事件）----------

        /// <summary>编号大于 afterEventId 的下一条公开事件的编号；没有返回 0。调用方保存上一次读到的编号（增量读取；Core 不保存游标）。</summary>
        public int NextPublicEventId(int afterEventId)
        {
            EventLog log = _records.Model.Log;
            for (int id = Math.Max(1, afterEventId + 1); id <= log.Count; id++)
                if (EventType.IsPublic(log.TypeOf(id))) return id;
            return 0;
        }

        /// <summary>公开事件的类型；不是公开事件或编号无效时 -1。</summary>
        public int PublicEventTypeById(int eventId) { return IsPublicId(eventId) ? _records.Model.Log.TypeOf(eventId) : Unknown; }

        /// <summary>公开事件的日（全局日）；不是公开事件或编号无效时 -1。</summary>
        public int PublicEventDayById(int eventId) { return IsPublicId(eventId) ? _records.Model.Log.DayOf(eventId) : Unknown; }

        private bool IsPublicId(int eventId)
        {
            EventLog log = _records.Model.Log;
            return eventId >= 1 && eventId <= log.Count && EventType.IsPublic(log.TypeOf(eventId));
        }

        // ---------- 已公开的书与创新 ----------

        public int BookCount { get { return _skills.Library == null ? 0 : _skills.Library.BookCount; } }
        public int BookJob(int bookId) { return BookValid(bookId) ? _skills.Library.BookJob(bookId) : 0; }
        public int BookAuthor(int bookId) { return BookValid(bookId) ? _skills.Library.BookAuthor(bookId) : 0; }
        public int BookDay(int bookId) { return BookValid(bookId) ? _skills.Library.BookDay(bookId) : Unknown; }

        public int InnovationCount { get { return _skills.Innovation == null ? 0 : _skills.Innovation.RecordCount; } }
        public int InnovationJob(int id) { return InnovationValid(id) ? _skills.Innovation.RecordJob(id) : 0; }
        public int InnovationCreator(int id) { return InnovationValid(id) ? _skills.Innovation.RecordCreator(id) : 0; }
        public int InnovationDay(int id) { return InnovationValid(id) ? _skills.Innovation.RecordDay(id) : Unknown; }

        private bool Valid(int personId) { return personId >= 1 && personId <= Pop.PersonCount; }
        private bool BookValid(int id) { return _skills.Library != null && id >= 1 && id <= _skills.Library.BookCount; }
        private bool InnovationValid(int id) { return _skills.Innovation != null && id >= 1 && id <= _skills.Innovation.RecordCount; }
    }
}
