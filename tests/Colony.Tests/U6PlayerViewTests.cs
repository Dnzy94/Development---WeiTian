using System.Collections.Generic;
using System.Reflection;
using Colony.Core.Kernel;
using Colony.Core.Lifecycle;
using Colony.Core.Needs;
using Colony.Core.Observable;
using Colony.Core.Population;
using Colony.Core.Records;
using Colony.Core.Skills;
using Colony.Runtime;
using Xunit;

namespace Colony.Tests
{
    /// <summary>
    /// U6-B（ADR-0044，Proposed）：新增的只读 Player 视图 ObservableFactsPlayerView。
    /// 内容与 Core 状态一致；只暴露 int；增量读取与按位置读取一致；命令 35 / 37 能用它给出的编号调用；查询不改变 StateHash、存档。
    /// </summary>
    public class U6PlayerViewTests
    {
        private static string Content { get { return RepoPaths.Combine("content"); } }

        private static ObservableFactsPlayerView Facts(GameSession s) { return s.Simulation.Player.Get<ObservableFactsPlayerView>(); }

        [Fact]
        public void View_IsRegisteredInPlayerOnly_AndExposesOnlyIntegers()
        {
            GameSession s = new GameSession(Content, 1, "normal");
            Assert.NotNull(Facts(s));
            Assert.Null(s.Simulation.Oracle.Get<ObservableFactsPlayerView>());
            foreach (PropertyInfo p in typeof(ObservableFactsPlayerView).GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
                Assert.True(p.PropertyType == typeof(int), p.Name);
            foreach (MethodInfo m in typeof(ObservableFactsPlayerView).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            {
                if (m.IsSpecialName) continue;
                Assert.True(m.ReturnType == typeof(int), m.Name);
                foreach (ParameterInfo a in m.GetParameters()) Assert.True(a.ParameterType == typeof(int), m.Name);
            }
            // 不提供精确年龄、健康、技能、天赋、死因
            foreach (string banned in new[] { "Age", "Health", "Skill", "Talent", "Cause", "Stamina" })
                foreach (MethodInfo m in typeof(ObservableFactsPlayerView).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
                    if (m.Name.Contains(banned)) Assert.Equal("AgeBandOf", m.Name);
        }

        [Fact]
        public void PersonFacts_MatchCore_AndHouseholdListingIsExact()
        {
            foreach (ulong seed in new ulong[] { 1, 2, 3 })
            {
                GameSession s = new GameSession(Content, seed, "normal");
                for (int step = 0; step < 6; step++)
                {
                    s.StepDays(120);
                    ObservableFactsPlayerView f = Facts(s);
                    PopulationOracleView po = s.Simulation.Oracle.Get<PopulationOracleView>();
                    NeedsOracleView no = s.Simulation.Oracle.Get<NeedsOracleView>();
                    LifecycleOracleView lo = s.Simulation.Oracle.Get<LifecycleOracleView>();
                    Assert.Equal(po.PersonCount, f.PersonSlots);
                    for (int id = 1; id <= po.PersonCount; id++)
                    {
                        bool exists = po.HouseholdOf(id) != 0;
                        bool alive = exists && po.IsAlive(id);
                        Assert.Equal(exists ? 1 : 0, f.Exists(id));
                        Assert.Equal(alive ? 1 : 0, f.IsAlive(id));
                        Assert.Equal(exists ? po.HouseholdOf(id) : 0, f.HouseholdOf(id));
                        Assert.Equal(alive ? po.JobOf(id) : 0, f.JobCategoryOf(id));
                        Assert.Equal(alive ? no.BandOf(id) : ObservableFactsPlayerView.Unknown, f.AgeBandOf(id));
                        Assert.Equal(exists && !alive && lo.DeathDay(id) > 0 ? lo.DeathDay(id) : ObservableFactsPlayerView.Unknown, f.DeathDayOf(id));
                    }
                    Assert.Equal(0, f.Exists(0));
                    Assert.Equal(0, f.Exists(po.PersonCount + 1));
                    for (int h = 1; h <= f.HouseholdCount; h++)
                    {
                        List<int> expected = new List<int>();
                        for (int id = 1; id <= po.PersonCount; id++) if (po.HouseholdOf(id) == h && po.IsAlive(id)) expected.Add(id);
                        List<int> got = new List<int>();
                        for (int k = 0; f.HouseholdMemberAt(h, k) != 0; k++) got.Add(f.HouseholdMemberAt(h, k));
                        Assert.Equal(expected, got);
                        Assert.Equal(expected.Count, f.HouseholdMemberCount(h));
                    }
                }
            }
        }

        [Fact]
        public void DeathIsPublic_CauseNeedsInspection_AndCommand37WorksWithPlayerIds()
        {
            GameSession s = null;
            for (ulong seed = 1; seed <= 10; seed++)
            {
                s = new GameSession(Content, seed, "hard");
                s.StepDays(3 * 360);
                if (s.Simulation.Oracle.Get<LifecycleOracleView>().DeathsTotal > 0) break;
            }
            ObservableFactsPlayerView f = Facts(s);
            LifecyclePlayerView lp = s.Simulation.Player.Get<LifecyclePlayerView>();
            LifecycleOracleView lo = s.Simulation.Oracle.Get<LifecycleOracleView>();
            int dead = 0;
            for (int id = 1; id <= f.PersonSlots && dead == 0; id++) if (f.Exists(id) == 1 && f.IsAlive(id) == 0) dead = id;
            Assert.True(dead > 0);
            Assert.True(f.DeathDayOf(dead) > 0);
            Assert.False(lp.CauseInspected(dead));
            Assert.Equal(LifecyclePlayerView.Unknown, lp.CauseAt(dead, 0));
            s.Simulation.Enqueue(new InspectCauseCommand(dead));
            s.StepTicks(1);
            Assert.True(lp.CauseInspected(dead));
            Assert.Equal(lo.CauseAt(dead, 0), lp.CauseAt(dead, 0));
        }

        [Fact]
        public void PublicEventIds_IncrementalCursor_MatchesPositionalChronicle_AndCommand35Works()
        {
            GameSession s = new GameSession(Content, 5, "normal");
            ObservableFactsPlayerView f = Facts(s);
            RecordsPlayerView rp = s.Simulation.Player.Get<RecordsPlayerView>();
            int cursor = 0, seen = 0;
            for (int chunk = 0; chunk < 8; chunk++)
            {
                s.StepDays(45);
                for (int id = f.NextPublicEventId(cursor); id != 0; id = f.NextPublicEventId(cursor))
                {
                    Assert.Equal(rp.PublicEventType(seen), f.PublicEventTypeById(id));
                    Assert.Equal(rp.PublicEventDay(seen), f.PublicEventDayById(id));
                    cursor = id;
                    seen++;
                }
                Assert.Equal(rp.PublicEventCount, seen);
            }
            Assert.True(seen > 10);
            RecordsOracleView ro = s.Simulation.Oracle.Get<RecordsOracleView>();
            for (int id = 1; id <= ro.EventCount; id++)
                if (!EventType.IsPublic(ro.Event(id).Type)) { Assert.Equal(-1, f.PublicEventTypeById(id)); Assert.Equal(-1, f.PublicEventDayById(id)); break; }
            Assert.Equal(-1, f.PublicEventTypeById(0));
            Assert.Equal(-1, f.PublicEventTypeById(ro.EventCount + 1));
            int first = f.NextPublicEventId(0);
            LifecyclePlayerView lp = s.Simulation.Player.Get<LifecyclePlayerView>();
            Assert.False(lp.Investigated(first));
            s.Simulation.Enqueue(new InvestigateEventCommand(first));
            s.StepTicks(1);
            Assert.True(lp.Investigated(first));
            Assert.Equal(f.PublicEventTypeById(first), lp.EventTypeOf(first));
        }

        [Fact]
        public void BooksAndInnovations_AuthorsMatchCore()
        {
            // K2.1：开局家户重组后 Hard 种子 1 两年内不再写书；取两年内写出书的第一个种子（要验证的是作者与 Core 一致）
            GameSession s = null;
            for (ulong seed = 1; seed <= 10; seed++)
            {
                s = new GameSession(Content, seed, "hard");
                s.StepDays(2 * 360);
                if (Facts(s).BookCount > 0) break;
            }
            ObservableFactsPlayerView f = Facts(s);
            SkillsOracleView so = s.Simulation.Oracle.Get<SkillsOracleView>();
            Assert.True(f.BookCount > 0, "a Hard seed writes books within 2 years (diagnosis A)");
            for (int b = 1; b <= f.BookCount; b++)
            {
                Assert.Equal(so.Library.BookAuthor(b), f.BookAuthor(b));
                Assert.Equal(so.Library.BookDay(b), f.BookDay(b));
                Assert.Equal(so.Library.BookJob(b), f.BookJob(b));
            }
            Assert.Equal(0, f.BookAuthor(f.BookCount + 1));
            Assert.Equal(so.Innovation.RecordCount, f.InnovationCount);
            for (int i = 1; i <= f.InnovationCount; i++) Assert.Equal(so.Innovation.RecordCreator(i), f.InnovationCreator(i));
        }

        /// <summary>查询新视图不改变模拟：同种子同命令，有无查询逐 tick StateHash 相同，存档字节相同，读档后视图仍在。</summary>
        [Fact]
        public void QueryingTheView_DoesNotChangeStateHashOrSave_AndSurvivesLoad()
        {
            GameSession a = new GameSession(Content, 9, "hard");
            GameSession b = new GameSession(Content, 9, "hard");
            int cursor = 0;
            for (int t = 0; t < 2 * 360 * 4; t++)
            {
                a.StepTicks(1);
                b.StepTicks(1);
                ObservableFactsPlayerView f = Facts(b);
                for (int id = 1; id <= f.PersonSlots; id++) { f.Exists(id); f.IsAlive(id); f.HouseholdOf(id); f.JobCategoryOf(id); f.AgeBandOf(id); f.DeathDayOf(id); }
                for (int h = 1; h <= f.HouseholdCount; h++) { f.HouseholdMemberCount(h); f.HouseholdMemberAt(h, 0); }
                for (int id = f.NextPublicEventId(cursor); id != 0; id = f.NextPublicEventId(cursor)) { f.PublicEventTypeById(id); f.PublicEventDayById(id); cursor = id; }
                for (int k = 1; k <= f.BookCount; k++) f.BookAuthor(k);
                for (int k = 1; k <= f.InnovationCount; k++) f.InnovationCreator(k);
                Assert.Equal(a.StateHash(), b.StateHash());
            }
            byte[] save = b.Save();
            Assert.Equal(a.Save(), save);
            GameSession c = new GameSession(Content, 9, "hard");
            c.Load(save);
            Assert.Equal(b.StateHash(), c.StateHash());
            Assert.NotNull(Facts(c));
            Assert.Equal(Facts(b).NextPublicEventId(0), Facts(c).NextPublicEventId(0));
        }
    }
}
