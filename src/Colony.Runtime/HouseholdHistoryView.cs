using System;
using System.Collections.Generic;
using Colony.Core.Health;
using Colony.Core.Lifecycle;
using Colony.Core.Needs;
using Colony.Core.Observable;
using Colony.Core.Records;
using Colony.Core.Skills;
using Colony.Core.Spatial;

namespace Colony.Runtime
{
    public sealed class HouseholdMemberFacts
    {
        public int Person;
        public bool Alive;
        /// <summary>AgeBand.Child / Worker / Elderly；已故时 -1。</summary>
        public int AgeBand = -1;
        /// <summary>当前岗位类别（0 = 没有岗位）。</summary>
        public int Job;
        /// <summary>已公开的资格（岗位编号；0 = 没有）。</summary>
        public int Qualification1, Qualification2;
        public int BooksWritten, Innovations;
        /// <summary>已故：游戏日（从 0 起）；在世为 -1。</summary>
        public int DeathGameDay = -1;
        /// <summary>已故且已调查：死因（Core Cause）；未调查为 -1。</summary>
        public int Cause = -1;
        public bool CauseInspected;
    }

    public sealed class HouseholdHistory
    {
        public int Household;
        public int Alive, Children, Workers, Elderly, Sick, HardshipBand, StoryCount, HomeCell;
        public List<HouseholdMemberFacts> Members = new List<HouseholdMemberFacts>();
        public List<HouseholdMemberFacts> Departed = new List<HouseholdMemberFacts>();
    }

    /// <summary>
    /// U6-B 家户小传读模型。**只读 Player 层**，不读 Oracle，不写 Core。
    /// 逐人只列 Player 层能证实的项（年龄段、岗位类别、已公开的资格、书、创新、死亡日、调查过的死因）。
    /// Core 没有姓名：界面用居民编号。没有的项不显示。
    /// </summary>
    public sealed class HouseholdHistoryView
    {
        private readonly GameSession _session;

        public HouseholdHistoryView(GameSession session)
        {
            if (session == null) throw new ArgumentNullException("session");
            _session = session;
        }

        public int HouseholdCount { get { ObservableFactsPlayerView f = Facts; return f == null ? 0 : f.HouseholdCount; } }

        private ObservableFactsPlayerView Facts { get { return _session.Simulation.Player.Get<ObservableFactsPlayerView>(); } }

        public HouseholdHistory Build(int household)
        {
            var p = _session.Simulation.Player;
            ObservableFactsPlayerView f = Facts;
            if (f == null || household < 1 || household > f.HouseholdCount) return null;
            NeedsPlayerView needs = p.Get<NeedsPlayerView>();
            HealthPlayerView health = p.Get<HealthPlayerView>();
            LifecyclePlayerView life = p.Get<LifecyclePlayerView>();
            RecordsPlayerView records = p.Get<RecordsPlayerView>();
            SpatialPlayerView spatial = p.Get<SpatialPlayerView>();
            SkillsPlayerView skills = p.Get<SkillsPlayerView>();

            HouseholdHistory h = new HouseholdHistory();
            h.Household = household;
            h.Alive = f.HouseholdMemberCount(household);
            h.Children = needs == null ? 0 : needs.HouseholdChildren(household);
            h.Workers = needs == null ? 0 : needs.HouseholdWorkers(household);
            h.Elderly = needs == null ? 0 : needs.HouseholdElderly(household);
            h.Sick = health == null ? 0 : health.HouseholdSick(household);
            h.HardshipBand = life == null ? 0 : life.HouseholdHardshipBand(household);
            h.StoryCount = records == null ? 0 : records.HouseholdStoryCount(household);
            h.HomeCell = spatial == null ? -1 : spatial.HomeCell(household);

            for (int id = 1; id <= f.PersonSlots; id++)
            {
                if (f.Exists(id) == 0 || f.HouseholdOf(id) != household) continue;
                HouseholdMemberFacts m = new HouseholdMemberFacts();
                m.Person = id;
                m.Alive = f.IsAlive(id) == 1;
                if (m.Alive) { m.AgeBand = f.AgeBandOf(id); m.Job = f.JobCategoryOf(id); }
                if (skills != null)
                {
                    m.Qualification1 = skills.PrimarySpecialty(id);
                    m.Qualification2 = skills.SecondSpecialty(id);
                }
                for (int b = 1; b <= f.BookCount; b++) if (f.BookAuthor(b) == id) m.BooksWritten++;
                for (int k = 1; k <= f.InnovationCount; k++) if (f.InnovationCreator(k) == id) m.Innovations++;
                if (!m.Alive)
                {
                    int d = f.DeathDayOf(id);
                    m.DeathGameDay = d < 0 ? -1 : EventFeedView.ToGameDay(d);
                    m.CauseInspected = life != null && life.CauseInspected(id);
                    m.Cause = m.CauseInspected ? life.CauseAt(id, 0) : -1;
                    h.Departed.Add(m);
                }
                else h.Members.Add(m);
            }
            return h;
        }

        public static string AgeBandLabel(int band) { return band == AgeBand.Child ? "child" : band == AgeBand.Worker ? "adult" : band == AgeBand.Elderly ? "elder" : "?"; }
        public static string HardshipLabel(int band) { return band == 0 ? "steady" : band == 1 ? "strained" : band == 2 ? "hard" : band == 3 ? "desperate" : "?"; }

        /// <summary>一个居民的一行事实（只写有的项；没有的不写）。</summary>
        public static string Describe(HouseholdMemberFacts m) { return DescribeAs("Resident #" + m.Person, m, UiText.English); }

        /// <summary>同上，开头用显示名"名字（#编号）"（名字只是显示标签，见 <see cref="DisplayNames"/>）。</summary>
        public static string Describe(HouseholdMemberFacts m, ulong seed) { return DescribeAs(DisplayNames.Label(seed, m.Person), m, UiText.Language); }

        /// <summary>一行事实（010：字符串表；英文与之前逐字相同）。</summary>
        private static string DescribeAs(string who, HouseholdMemberFacts m, string lang)
        {
            string s = who;
            if (m.Alive)
            {
                s += UiText.T(lang, "member.sep") + HageMsg(m.AgeBand).In(lang) + UiText.T(lang, "member.sep") + (m.Job == 0 ? UiText.T(lang, "member.no_job") : UiText.Job(m.Job).In(lang));
            }
            else
            {
                s += UiText.T(lang, "member.died") + (m.DeathGameDay < 0 ? "" : UiText.Format(lang, "member.died_on", m.DeathGameDay / 360 + 1, m.DeathGameDay % 360 + 1))
                    + UiText.Format(lang, "member.cause", m.CauseInspected ? UiText.Cause(m.Cause).In(lang) : UiText.T(lang, "member.cause_unknown"));
            }
            if (m.Qualification1 != 0)
                s += m.Qualification2 != 0 ? UiText.Format(lang, "member.qualified_two", UiText.Job(m.Qualification1), UiText.Job(m.Qualification2)) : UiText.Format(lang, "member.qualified", UiText.Job(m.Qualification1));
            if (m.BooksWritten > 0) s += UiText.Format(lang, m.BooksWritten == 1 ? "member.books.one" : "member.books.many", m.BooksWritten);
            if (m.Innovations > 0) s += UiText.Format(lang, m.Innovations == 1 ? "member.innov.one" : "member.innov.many", m.Innovations);
            return s;
        }

        private static UiText.Loc HageMsg(int band) { return UiText.Msg(band == AgeBand.Child ? "hage.child" : band == AgeBand.Worker ? "hage.adult" : band == AgeBand.Elderly ? "hage.elder" : "unknown.short"); }
        public static UiText.Loc HardshipMsg(int band) { return UiText.Msg(band >= 0 && band <= 3 ? "hardship." + band : "unknown.short"); }
    }
}
