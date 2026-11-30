using System.Collections.Generic;
using System.IO;
using Colony.Core.External;
using Colony.Core.Kernel;
using Colony.Core.Lifecycle;
using Colony.Core.Observable;
using Colony.Core.Records;
using Colony.Runtime;
using Xunit;

namespace Colony.Tests
{
    /// <summary>U6-B Runtime 读模型：事件流、来访者面板、家户小传。只读 Player 层；不改 StateHash。</summary>
    public class U6ReadModelTests
    {
        private static string Content { get { return RepoPaths.Combine("content"); } }
        private static Colony.IO.UiParams Ui { get { return SettlementView.LoadUiParams(Content); } }

        // ---------- 事件流 ----------

        [Fact]
        public void Feed_EmptyAtStart_ThenMatchesChronicle_WithWeeklyIllnessSummaries()
        {
            GameSession s = new GameSession(Content, 3, "normal");
            EventFeedView feed = new EventFeedView(s, Ui);
            Assert.Equal(0, feed.Count);
            Assert.False(feed.StartedAfterLoad);
            s.StepDays(200);
            RecordsPlayerView rp = s.Simulation.Player.Get<RecordsPlayerView>();
            int births = 0, deaths = 0, floods = 0, outbreaks = 0, ill = 0, rec = 0;
            for (int i = 0; i < rp.PublicEventCount; i++)
            {
                int t = rp.PublicEventType(i);
                if (t == EventType.Birth) births++; else if (t == EventType.Death) deaths++; else if (t == EventType.Flood) floods++;
                else if (t == EventType.Outbreak) outbreaks++; else if (t == EventType.IllnessOnset) ill++; else if (t == EventType.Recovery) rec++;
            }
            int fb = 0, fd = 0, ff = 0, fo = 0, fi = 0, fr = 0;
            HashSet<int> weeks = new HashSet<int>();
            foreach (FeedItem it in feed.Items)
            {
                if (it.Kind == FeedKind.Birth) fb++; else if (it.Kind == FeedKind.Death) fd++; else if (it.Kind == FeedKind.Flood) ff++; else if (it.Kind == FeedKind.Outbreak) fo++;
                else if (it.Kind == FeedKind.IllnessWeek) { fi += it.Ill; fr += it.Recovered; Assert.True(weeks.Add(it.GameDay / 7), "one row per week"); Assert.Equal(0, it.GameDay % 7); }
                Assert.InRange(it.Year, 1, 2);
                Assert.InRange(it.DayOfYear, 1, 360);
            }
            Assert.Equal(new[] { births, deaths, floods, outbreaks, ill, rec }, new[] { fb, fd, ff, fo, fi, fr });
            Assert.True(ill > 0);
            Assert.True(feed.Count < rp.PublicEventCount, "weekly summaries make the feed shorter than the raw chronicle");
            // 最新的在前；日期不晚于今天
            IList<FeedItem> items = feed.Items;
            for (int i = 1; i < items.Count; i++) Assert.True(items[i - 1].GameDay >= items[i].GameDay, "newest first, by date");
            HashSet<int> customWeeks = new HashSet<int>();
            foreach (FeedItem it in items) if (it.Kind == FeedKind.CustomNoticed) Assert.True(customWeeks.Add(it.GameDay / 7), "customs: one row per week");
            foreach (FeedItem it in items) Assert.True(it.GameDay <= EventFeedView.Today(s.Simulation));
        }

        /// <summary>第一次刷新时游戏已经走过若干天（界面晚一点才创建读模型）：这不是读档，不显示"读档前的记录不保留"。</summary>
        [Fact]
        public void Feed_FirstRefreshAfterSomeDays_IsNotTreatedAsALoad()
        {
            GameSession s = new GameSession(Content, 3, "normal");
            s.StepDays(40);
            EventFeedView feed = new EventFeedView(s, Ui);
            feed.Refresh();
            Assert.False(feed.StartedAfterLoad);
            Assert.DoesNotContain(feed.Items, i => i.Kind == FeedKind.Notice);
            Assert.True(feed.Count > 0);
        }

        [Fact]
        public void Feed_DateConversion_MatchesTheCalendar()
        {
            GameSession s = new GameSession(Content, 1, "normal");
            s.StepDays(400);
            int today = EventFeedView.Today(s.Simulation);
            GameTime t = s.Simulation.Time;
            Assert.Equal(t.Year, today / 360 + 1);
            Assert.Equal(t.DayOfYear, today % 360 + 1);
        }

        [Fact]
        public void Feed_DenseEvents_AreCappedAtMaxItems()
        {
            GameSession s = new GameSession(Content, 2, "hard");
            EventFeedView feed = new EventFeedView(s, Ui);
            for (int d = 0; d < 5 * 360; d += 30) { s.StepDays(30); feed.Refresh(); }
            Assert.True(feed.Count <= Ui.EventFeed.MaxItems);
            Assert.True(feed.Count > 20);
        }

        [Fact]
        public void Feed_AfterLoad_RebuildsChronicle_AndSaysOlderChangeRecordsAreNotKept()
        {
            GameSession s = new GameSession(Content, 4, "normal");
            EventFeedView feed = new EventFeedView(s, Ui);
            s.StepDays(150);
            feed.Refresh();
            int chronicleItems = 0;
            foreach (FeedItem it in feed.Items) if (it.EventId != 0 || it.Kind == FeedKind.IllnessWeek) chronicleItems++;
            byte[] save = s.Save();
            s.StepDays(20);
            s.Load(save);
            Assert.True(feed.StartedAfterLoad);
            IList<FeedItem> after = feed.Items;
            Assert.Contains(after, i => i.Kind == FeedKind.Notice && i.Text == EventFeedView.LoadNotice);
            int rebuilt = 0;
            foreach (FeedItem it in after) if (it.EventId != 0 || it.Kind == FeedKind.IllnessWeek) rebuilt++;
            Assert.Equal(chronicleItems, rebuilt);
        }

        [Fact]
        public void ReadModels_DoNotChangeStateHash()
        {
            GameSession a = new GameSession(Content, 6, "hard");
            GameSession b = new GameSession(Content, 6, "hard");
            EventFeedView feed = new EventFeedView(b, Ui);
            VisitorView visitors = new VisitorView(b);
            HouseholdHistoryView houses = new HouseholdHistoryView(b);
            for (int d = 0; d < 400; d++)
            {
                a.StepDays(1); b.StepDays(1);
                feed.Refresh();
                foreach (VisitorGroupRow r in visitors.Groups) { }
                for (int h = 1; h <= houses.HouseholdCount; h++) houses.Build(h);
                Assert.Equal(a.StateHash(), b.StateHash());
            }
        }

        // ---------- 来访者 ----------

        private static GameSession UntilVisitors(ulong seed, string preset, out int group)
        {
            GameSession s = new GameSession(Content, seed, preset);
            ExternalPlayerView ext = s.Simulation.Player.Get<ExternalPlayerView>();
            for (int d = 0; d < 720; d++)
            {
                if (ext.PendingGroupCount > 0) { group = ext.PendingGroupAt(0); return s; }
                s.StepDays(1);
            }
            group = 0;
            return s;
        }

        [Fact]
        public void Visitors_RejectDeferHost_FollowPendingThenApplied_AndAcceptIsNotAvailable()
        {
            int g;
            GameSession s = UntilVisitors(1, "normal", out g);
            Assert.True(g > 0, "a visitor group should arrive within two years");
            ManagementController m = new ManagementController(s);
            VisitorView vv = new VisitorView(s);
            VisitorGroupRow row = vv.Find(g);
            Assert.NotNull(row);
            Assert.True(row.CanReject && row.CanDefer && row.CanHost);
            Assert.Equal(row.Size, row.AgeBand.Length);
            Assert.True(row.DaysLeft > 0);

            CommandResult acc = m.DecideVisitor(g, VisitAction.Accept);
            Assert.False(acc.Accepted);
            Assert.Equal(0, s.Simulation.PendingCommandCount);

            int defersBefore = row.Defers;
            Assert.True(m.DecideVisitor(g, VisitAction.Defer).Submitted);
            Assert.True(m.VisitorDecisionPending(g));
            Assert.False(m.DecideVisitor(g, VisitAction.Reject).Submitted);   // 一次只等一个决定
            s.StepTicks(1);
            Assert.False(m.VisitorDecisionPending(g));
            Assert.Equal(defersBefore + 1, vv.Find(g).Defers);
            Assert.Equal(CommandState.Applied, Last(m).State);

            Assert.True(m.DecideVisitor(g, VisitAction.Host).Submitted);
            s.StepTicks(1);
            CommandRecord host = Last(m);
            ExternalPlayerView ext = s.Simulation.Player.Get<ExternalPlayerView>();
            if (host.State == CommandState.Applied) Assert.Equal(VisitStatus.Hosted, ext.GroupStatus(g));
            else Assert.Equal(CommandState.Rejected, host.State);       // Core 拒绝（例如食物不够）时如实显示

            Assert.True(m.DecideVisitor(g, VisitAction.Reject).Submitted);
            s.StepTicks(1);
            Assert.Equal(CommandState.Applied, Last(m).State);
            Assert.Equal(VisitStatus.Rejected, ext.GroupStatus(g));
            Assert.False(m.DecideVisitor(g, VisitAction.Reject).Accepted);   // 已经不在等
        }

        [Fact]
        public void Visitors_FeedMarksArrivalsForAttention_AndRecordsOutcome()
        {
            int g;
            GameSession s = UntilVisitors(2, "normal", out g);
            Assert.True(g > 0);
            EventFeedView feed = new EventFeedView(s, Ui);
            feed.Refresh();
            ManagementController m = new ManagementController(s);
            m.DecideVisitor(g, VisitAction.Reject);
            s.StepDays(1);
            IList<FeedItem> items = feed.Items;
            Assert.Contains(items, i => i.Kind == FeedKind.VisitorArrived && i.Group == g && i.Attention);
            Assert.Contains(items, i => i.Kind == FeedKind.VisitorOutcome && i.Group == g && i.Text.Contains("turned away"));
        }

        // ---------- 家户小传 ----------

        [Fact]
        public void HouseholdHistory_ListsOnlyPlayerFacts_AndInspectCauseFlows()
        {
            GameSession s = null;
            for (ulong seed = 1; seed <= 10; seed++)
            {
                s = new GameSession(Content, seed, "hard");
                s.StepDays(3 * 360);
                if (s.Simulation.Oracle.Get<LifecycleOracleView>().DeathsTotal > 0) break;
            }
            HouseholdHistoryView hv = new HouseholdHistoryView(s);
            ObservableFactsPlayerView f = s.Simulation.Player.Get<ObservableFactsPlayerView>();
            HouseholdMemberFacts departed = null;
            for (int h = 1; h <= hv.HouseholdCount; h++)
            {
                HouseholdHistory hh = hv.Build(h);
                Assert.Equal(f.HouseholdMemberCount(h), hh.Members.Count);
                for (int k = 0; k < hh.Members.Count; k++) Assert.Equal(f.HouseholdMemberAt(h, k), hh.Members[k].Person);
                foreach (HouseholdMemberFacts m in hh.Members) { Assert.True(m.Alive); Assert.Equal(f.AgeBandOf(m.Person), m.AgeBand); Assert.Equal(f.JobCategoryOf(m.Person), m.Job); }
                foreach (HouseholdMemberFacts m in hh.Departed) { Assert.False(m.Alive); Assert.True(m.DeathGameDay >= 0); Assert.False(m.CauseInspected); Assert.Equal(-1, m.Cause); if (departed == null) departed = m; }
                Assert.DoesNotContain("not looked", HouseholdHistoryView.Describe(hh.Members.Count > 0 ? hh.Members[0] : new HouseholdMemberFacts { Alive = true }));
            }
            Assert.Null(hv.Build(0));
            Assert.NotNull(departed);
            Assert.Contains("cause: not looked into", HouseholdHistoryView.Describe(departed));
            ManagementController mc = new ManagementController(s);
            Assert.True(mc.InspectCause(departed.Person).Submitted);
            s.StepTicks(1);
            HouseholdHistory again = hv.Build(f.HouseholdOf(departed.Person));
            HouseholdMemberFacts d2 = again.Departed.Find(x => x.Person == departed.Person);
            Assert.True(d2.CauseInspected);
            Assert.Equal(s.Simulation.Oracle.Get<LifecycleOracleView>().CauseAt(departed.Person, 0), d2.Cause);
            Assert.False(mc.InspectCause(departed.Person).Submitted);
        }

        // ---------- 口径守卫：新读模型不读 Oracle ----------

        [Fact]
        public void NewReadModels_DoNotReferenceOracle()
        {
            foreach (string f in new[] { "EventFeedView.cs", "VisitorView.cs", "HouseholdHistoryView.cs" })
            {
                string text = File.ReadAllText(RepoPaths.Combine("src", "Colony.Runtime", f));
                Assert.DoesNotContain("OracleView", text);   // 代码引用（类型名）；注释里说"不读 Oracle"不算
                Assert.DoesNotContain(".Oracle", text);
            }
            string core = File.ReadAllText(RepoPaths.Combine("src", "Colony.Core", "Observable", "ObservableFactsPlayerView.cs"));
            Assert.DoesNotContain("OracleView", core);
            Assert.DoesNotContain(".Oracle", core);
        }

        private static CommandRecord Last(ManagementController m) { IList<CommandRecord> r = m.Records; return r[r.Count - 1]; }
    }
}
