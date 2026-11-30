using System;
using System.Collections.Generic;
using System.IO;
using Colony.Core.External;
using Colony.Core.Health;
using Colony.Core.Kernel;
using Colony.Core.Population;
using Colony.Core.Records;
using Colony.IO;
using Xunit;

namespace Colony.Tests
{
    /// <summary>S9 系统级测试：远征、来访者、贸易、迁出、确定性、存读续、回放、损坏。</summary>
    public class ExternalSystemTests
    {
        private static void AssertSame(Simulation expected, Simulation actual, string tag)
        {
            string diff = S9Fixture.Diff(expected, actual);
            Assert.True(diff == null, tag + "：" + diff);
            Assert.Equal(expected.StateHash(), actual.StateHash());
        }

        private static int LaunchFirst(Simulation sim, int purpose, int strategy)
        {
            int site, leader, crew;
            Assert.True(S9Fixture.FindLaunch(sim, out site, out leader, out crew), "测试前提：应有可出发的已知站点和两名成年居民");
            sim.Enqueue(new LaunchExpeditionCommand(site, purpose, strategy, -1, leader, crew, 0, 0));
            return site;
        }

        private static bool Returned(Simulation sim)
        {
            ExternalModel m = S9Fixture.Model(sim);
            return m.MissionCount > 0 && m.MissionStateOf(1) == MissionState.Returned;
        }

        // ---------- 远征 ----------

        [Fact]
        public void Expedition_RunsThroughDeparture_Away_Return_AndRecordsAnEvent()
        {
            Simulation sim = S9Fixture.Lively(13UL, 4);
            ExternalModel m = S9Fixture.Model(sim);
            int site = LaunchFirst(sim, MissionPurpose.Investigate, Strategy.Balanced);
            sim.Step(1);
            Assert.Equal(1, m.MissionCount);
            Assert.Equal(site, m.MissionSite(1));
            Assert.Equal(MissionState.Prepared, m.MissionStateOf(1));
            int leader = m.MissionLeader(1);
            Assert.True(S9Fixture.RunUntil(sim, 4, 40, delegate { return m.MissionStateOf(1) == MissionState.Away; }), "测试前提：应出发");
            Assert.True(m.IsAway(leader));
            Assert.True(m.MissionExpectedReturn(1) > m.MissionStartDay(1));
            Assert.True(S9Fixture.RunUntil(sim, 4, 400, delegate { return Returned(sim); }), "远征应在有限天数内结束");
            Assert.False(m.IsAway(leader), "归来之后领队应回到聚落");
            int result = m.MissionResultOf(1);
            Assert.InRange(result, MissionResult.Great, MissionResult.Failure);
            int ev = m.MissionEvent(1);
            Assert.True(ev > 0, "归来必须留下事件记录");
            RecordsOracleView records = S7Fixture.Records(sim);
            Assert.Equal(EventType.Expedition, records.Event(ev).Type);
            Assert.True(m.MissionLaunchEvent(1) > 0);
            Assert.True(m.MissionLaunchEvent(1) < ev);
            Assert.True(m.SiteVisits(site) >= 1 || result == MissionResult.Failure);
        }

        [Fact]
        public void Cancel_WorksOnlyBeforeDeparture()
        {
            Simulation sim = S9Fixture.Lively(13UL, 4);
            ExternalModel m = S9Fixture.Model(sim);
            LaunchFirst(sim, MissionPurpose.Investigate, Strategy.Conservative);
            sim.Enqueue(new CancelExpeditionCommand(1));
            sim.Step(4);
            Assert.Equal(MissionState.Cancelled, m.MissionStateOf(1));
            Assert.Equal(1, m.CancelledMissions);
            Assert.False(m.IsAway(m.MissionLeader(1)));
            Simulation second = S9Fixture.Lively(13UL, 4);
            ExternalModel m2 = S9Fixture.Model(second);
            LaunchFirst(second, MissionPurpose.Investigate, Strategy.Conservative);
            Assert.True(S9Fixture.RunUntil(second, 4, 40, delegate { return m2.MissionCount > 0 && m2.MissionStateOf(1) == MissionState.Away; }), "测试前提：应出发");
            int rejected = m2.Rejected;
            second.Enqueue(new CancelExpeditionCommand(1));
            second.Step(1);
            Assert.Equal(MissionState.Away, m2.MissionStateOf(1));
            Assert.Equal(rejected + 1, m2.Rejected);
        }

        [Fact]
        public void LeaderAndCrew_CannotBeSentTwice_AndAwayPeopleAreMarked()
        {
            Simulation sim = S9Fixture.Lively(13UL, 4);
            ExternalModel m = S9Fixture.Model(sim);
            int site = LaunchFirst(sim, MissionPurpose.Collect, Strategy.Balanced);
            sim.Step(1);
            int leader = m.MissionLeader(1);
            int crew = m.MissionCrew(1, 1);
            int rejected = m.Rejected;
            sim.Enqueue(new LaunchExpeditionCommand(site, MissionPurpose.Collect, Strategy.Balanced, -1, leader, crew, 0, 0));
            sim.Step(1);
            Assert.Equal(1, m.MissionCount);
            Assert.Equal(rejected + 1, m.Rejected);
            Assert.Equal(1, m.MissionOfPerson(leader));
            Assert.Equal(1, m.MissionOfPerson(crew));
        }

        [Fact]
        public void PlayerView_HidesMissionResultUntilReturn_AndShowsOnlyEstimatesBeforeDeparture()
        {
            Simulation sim = S9Fixture.Lively(13UL, 4);
            ExternalPlayerView player = S9Fixture.Player(sim);
            ExternalModel m = S9Fixture.Model(sim);
            int site, leader, crew;
            Assert.True(S9Fixture.FindLaunch(sim, out site, out leader, out crew));
            int band = player.PreDepartureDangerBand(site, Strategy.Balanced, new int[] { leader, crew });
            Assert.InRange(band, 0, 3);
            Assert.True(player.PreDepartureUncertainty(site) >= 0);
            sim.Enqueue(new LaunchExpeditionCommand(site, MissionPurpose.Investigate, Strategy.Balanced, -1, leader, crew, 0, 0));
            sim.Step(4);
            Assert.Equal(-1, player.MissionResult(1));
            Assert.Equal(-1, player.MissionEvent(1));
            Assert.Equal(-1, player.MissionSeeds(1));
            Assert.True(S9Fixture.RunUntil(sim, 4, 400, delegate { return Returned(sim); }));
            Assert.Equal(m.MissionResultOf(1), player.MissionResult(1));
            Assert.Equal(m.MissionEvent(1), player.MissionEvent(1));
        }

        [Fact]
        public void EveryReturnedExpedition_HasAnEvent_AndTheEvidenceIsRecorded()
        {
            Simulation sim = S9Fixture.Lively(13UL, 4);
            ExternalModel m = S9Fixture.Model(sim);
            LaunchFirst(sim, MissionPurpose.Investigate, Strategy.Balanced);
            Assert.True(S9Fixture.RunUntil(sim, 4, 400, delegate { return Returned(sim); }));
            Assert.True(m.EvidenceCount > 0, "调查远征归来应留下证据");
            RecordsOracleView records = S7Fixture.Records(sim);
            for (int i = 0; i < m.EvidenceCount; i++)
            {
                Assert.True(m.ValidSite(m.EvidenceSite(i)));
                Assert.True(SiteClaim.IsValid(m.EvidenceClaim(i)));
                Assert.InRange(m.EvidenceOutcomeAt(i), 0, EvidenceOutcome.Count - 1);
                Assert.InRange(m.EvidenceConfidence(i), 0, 1000);
                int ev = m.EvidenceEvent(i);
                Assert.True(ev >= 0 && ev <= records.EventCount);
            }
        }

        // ---------- 贸易 ----------

        [Fact]
        public void Trade_MovesRealStock_RecordsAnEvent_AndNeverExceedsTheTraderInventory()
        {
            S9Chain chain = S9Fixture.LivelyChain(13UL, 4);
            Simulation sim = chain.Sim;
            ExternalModel m = S9Fixture.Model(sim);
            int trader = 0, kind = 0, pay = 0;
            Assert.True(S9Fixture.RunUntil(sim, 4, 720, delegate { return S9Fixture.FindBuy(chain, out trader, out kind, out pay); }), "测试前提：两年内应有商人在场并有可成交的组合");
            Assert.True(S9Fixture.FindBuy(chain, out trader, out kind, out pay));
            long before = chain.Storage.Resources.Stock(kind);
            long payBefore = chain.Storage.Resources.Stock(pay);
            int inventory = m.TraderInventory(trader, kind);
            int trades = m.TradeCount;
            sim.Enqueue(new BuyCommand(trader, kind, 1, pay));
            sim.Step(1);
            Assert.Equal(trades + 1, m.TradeCount);
            Assert.Equal(before + 1, chain.Storage.Resources.Stock(kind));
            Assert.True(chain.Storage.Resources.Stock(pay) < payBefore);
            Assert.Equal(inventory - 1, m.TraderInventory(trader, kind));
            Assert.True(m.TradeEvent(trades) > 0, "成交必须留下事件记录");
            Assert.Equal(EventType.Trade, S7Fixture.Records(sim).Event(m.TradeEvent(trades)).Type);
            Assert.True(m.TradeValue(trades) >= 0);
            int rejected = m.Rejected;
            sim.Enqueue(new BuyCommand(trader, kind, m.TraderInventory(trader, kind) + 1, pay));
            sim.Step(1);
            Assert.Equal(rejected + 1, m.Rejected);
            Assert.Equal(trades + 1, m.TradeCount);
        }

        [Fact]
        public void Trader_CannotBeUsedWhenAbsent_AndDeferOrRejectChangesNoStock()
        {
            S9Chain chain = S9Fixture.LivelyChain(13UL, 4);
            Simulation sim = chain.Sim;
            ExternalModel m = S9Fixture.Model(sim);
            int rejected = m.Rejected;
            for (int t = 1; t <= m.TraderCount; t++) Assert.False(m.TraderPresent(t), "测试前提：开局时没有商人在场");
            sim.Enqueue(new BuyCommand(1, 0, 1, 1));
            sim.Enqueue(new TradeDecisionCommand(1, TradeAction.Defer));
            sim.Step(1);
            Assert.Equal(rejected + 2, m.Rejected);
            Assert.Equal(0, m.TradeCount);
        }

        // ---------- 来访者 ----------

        [Fact]
        public void Visitors_ArriveAsGroups_AndRejectingLeavesPopulationUntouched()
        {
            Simulation sim = S9Fixture.Controlled(13UL, null).Sim;
            ExternalPlayerView player = S9Fixture.Player(sim);
            PopulationOracleView pop = sim.Oracle.Get<PopulationOracleView>();
            Assert.True(S9Fixture.RunUntil(sim, 4, 10, delegate { return player.PendingGroupCount > 0; }), "受控夹具（来访者每天必到）下十天内应有等待决定的来访者");
            int group = player.PendingGroupAt(0);
            Assert.True(group >= 0);
            Assert.True(player.GroupSize(group) >= 1);
            Assert.InRange(player.GroupKind(group), 0, VisitorKind.Count - 1);
            Assert.InRange(player.GroupReason(group), 0, ArrivalReason.Count - 1);
            Assert.InRange(player.HealthBand(group, 0), 0, 3);
            Assert.InRange(player.AgeBand(group, 0), 0, 2);
            Assert.Equal(-1, player.HealthBand(group, 99));
            ExternalModel model = S9Fixture.Model(sim);
            int first = model.FindGroup(group);
            Assert.True(first >= 0);
            sim.Enqueue(new DecideVisitorCommand(group, VisitAction.Reject));
            sim.Step(1);
            Assert.Equal(VisitStatus.Rejected, player.GroupStatus(group));
            for (int k = 0; k < model.ExternalGroupSize(first); k++) Assert.Equal(0, model.ExternalPerson(first + k));
            int rejected = model.Rejected;
            sim.Enqueue(new DecideVisitorCommand(group, VisitAction.Accept));
            sim.Step(1);
            Assert.Equal(rejected + 1, model.Rejected);
            Assert.Equal(VisitStatus.Rejected, player.GroupStatus(group));
            for (int k = 0; k < model.ExternalGroupSize(first); k++) Assert.Equal(0, model.ExternalPerson(first + k));
        }

        [Fact]
        public void AcceptingAGroup_AddsExactlyThoseMembers_UsingFreeReserveSlotsOnly()
        {
            Simulation sim = S9Fixture.Controlled(13UL, null).Sim;
            ExternalPlayerView player = S9Fixture.Player(sim);
            PopulationOracleView pop = sim.Oracle.Get<PopulationOracleView>();
            Assert.True(S9Fixture.RunUntil(sim, 4, 10, delegate { return player.PendingGroupCount > 0 && player.FreeSlots >= player.GroupSize(player.PendingGroupAt(0)); }), "受控夹具下应有一组来访者且有足够的空位");
            int group = player.PendingGroupAt(0);
            int size = player.GroupSize(group);
            ExternalModel model = S9Fixture.Model(sim);
            int first = model.FindGroup(group);
            Assert.True(first >= 0);
            sim.Enqueue(new DecideVisitorCommand(group, VisitAction.Accept));
            sim.Step(1);
            Assert.Equal(VisitStatus.Accepted, player.GroupStatus(group));
            Assert.Equal(size, model.ExternalGroupSize(first));
            for (int k = 0; k < size; k++)
            {
                int person = model.ExternalPerson(first + k);
                Assert.True(person > 0, "接纳的每个成员都应有居民编号");
                Assert.True(pop.IsAlive(person) || pop.AgeDays(person) >= 0);
                Assert.True(pop.HouseholdOf(person) > 0);
            }
        }

        [Fact]
        public void NaturalEmergence_VisitorsAndTradersEventuallyAppear_WithDefaultParameters()
        {
            // 这是"随机过程最终会不会产生条件"的统计检查，和上面的"系统是否正确处理已有条件"分开。
            int seedsWithVisitors = 0;
            int seedsWithTraders = 0;
            for (ulong seed = 1; seed <= 6; seed++)
            {
                Simulation sim = S9Fixture.Lively(seed, 4);
                ExternalPlayerView player = S9Fixture.Player(sim);
                ExternalModel m = S9Fixture.Model(sim);
                bool visitors = false, traders = false;
                for (int day = 0; day < 360 * 3; day++)
                {
                    sim.Step(4);
                    if (player.PendingGroupCount > 0) visitors = true;
                    for (int t = 1; t <= m.TraderCount; t++) { if (m.TraderPresent(t)) traders = true; }
                }
                if (visitors) seedsWithVisitors++;
                if (traders) seedsWithTraders++;
            }
            Assert.True(seedsWithTraders == 6, "商人的到场日由几何确定，三年内每个种子都应见到商人：" + seedsWithTraders);
            Assert.True(seedsWithVisitors >= 1, "默认参数下 6 个种子三年内至少一个出现来访者：" + seedsWithVisitors);
        }

        // ---------- 政策与迁出 ----------

        [Fact]
        public void PolicyCommand_ChangesOnlyThePolicyLevel()
        {
            Simulation sim = S9Fixture.Lively(13UL, 4);
            ExternalPlayerView player = S9Fixture.Player(sim);
            Assert.Equal(0, player.Policy);
            sim.Enqueue(new SetPolicyCommand(2));
            sim.Step(1);
            Assert.Equal(2, player.Policy);
            sim.Enqueue(new SetPolicyCommand(1));
            sim.Step(1);
            Assert.Equal(1, player.Policy);
        }

        [Fact]
        public void Departures_AreExplainedByAnEvent_AndRecorded()
        {
            Simulation sim = S9Fixture.Make(13UL, 4, S7Fixture.Lively, delegate { return HealthFixture.Harsh(); }, null);
            ExternalModel m = S9Fixture.Model(sim);
            sim.Step(4 * 360 * 4);
            RecordsOracleView records = S7Fixture.Records(sim);
            for (int i = 0; i < m.DepartedCount; i++)
            {
                int ev = m.DepartedEvent(i);
                Assert.True(ev > 0 && ev <= records.EventCount);
                Assert.Equal(EventType.Departure, records.Event(ev).Type);
                Assert.InRange(m.DepartedReason(i), 1, LeaveReason.All);
            }
        }

        // ---------- 不变量 ----------

        [Fact]
        public void Invariants_HoldEveryDay_ForFourYears()
        {
            Simulation sim = S9Fixture.Lively(13UL, 1);
            ExternalModel m = S9Fixture.Model(sim);
            PopulationOracleView pop = sim.Oracle.Get<PopulationOracleView>();
            int lastEvents = 0;
            int maxActive = S9Fixture.Get(S9Fixture.External(), "mission.max_active");
            for (int day = 0; day < 360 * 4; day++)
            {
                sim.Step(1);
                for (int s = 1; s <= m.SiteCount; s++)
                {
                    for (int k = 0; k < 3; k++) Assert.InRange(m.PoolRemaining(s, k), 0, m.PoolInitial(s, k));
                    Assert.InRange(m.SiteState(s), 0, ExternalSiteState.Count - 1);
                }
                for (int p = 1; p <= pop.PersonCount; p++)
                {
                    if (m.IsAway(p)) Assert.True(pop.IsAlive(p), "不在聚落的人必须活着：" + p);
                }
                int events = S7Fixture.Records(sim).EventCount;
                Assert.True(events >= lastEvents);
                lastEvents = events;
                Assert.True(m.ActiveMissions <= maxActive);
            }
            Assert.Equal(360 * 4, m.ProcessedDays);
        }

        // ---------- 确定性 ----------

        [Fact]
        public void SameSeed_IsIdentical_DifferentSeeds_Differ()
        {
            Simulation a = S9Fixture.Lively(13UL, 4);
            Simulation b = S9Fixture.Lively(13UL, 4);
            LaunchFirst(a, MissionPurpose.Investigate, Strategy.Balanced);
            LaunchFirst(b, MissionPurpose.Investigate, Strategy.Balanced);
            a.Step(4 * 400);
            b.Step(4 * 400);
            AssertSame(a, b, "同种子");
            Simulation c = S9Fixture.Lively(14UL, 4);
            c.Step(4 * 400);
            Assert.NotEqual(a.StateHash(), c.StateHash());
        }

        [Fact]
        public void TicksPerDay_DoesNotChangeTheExternalWorld()
        {
            Simulation one = S9Fixture.Lively(13UL, 1);
            Simulation four = S9Fixture.Lively(13UL, 4);
            LaunchFirst(one, MissionPurpose.Investigate, Strategy.Balanced);
            LaunchFirst(four, MissionPurpose.Investigate, Strategy.Balanced);
            one.Step(400);
            four.Step(1600);
            Assert.True(S9Fixture.Model(one).MissionCount > 0);
            string diff = S9Fixture.Diff(one, four);
            Assert.True(diff == null, "步长无关：" + diff);
        }

        // ---------- 存读续、回放、损坏 ----------

        [Fact]
        public void SaveLoadContinue_MidMission_EqualsTheUninterruptedRun()
        {
            Simulation uninterrupted = S9Fixture.Lively(13UL, 4);
            LaunchFirst(uninterrupted, MissionPurpose.Investigate, Strategy.Balanced);
            uninterrupted.Step(4 * 500);
            Simulation current = S9Fixture.Lively(13UL, 4);
            LaunchFirst(current, MissionPurpose.Investigate, Strategy.Balanced);
            ExternalModel cm = S9Fixture.Model(current);
            Assert.True(S9Fixture.RunUntil(current, 4, 40, delegate { return cm.MissionCount > 0 && cm.MissionStateOf(1) == MissionState.Away; }), "测试前提：存档时远征应在途中");
            long ticks = current.Tick;
            for (int i = 0; i < 4; i++)
            {
                byte[] bytes = SaveBytes.Save(current);
                Simulation next = S9Fixture.Lively(13UL, 4);
                SaveBytes.Load(next, bytes);
                Assert.Equal(current.StateHash(), next.StateHash());
                Assert.Equal(bytes, SaveBytes.Save(next));
                current = next;
                current.Step(4 * 5);
            }
            current.Step(4 * 500 - (int)current.Tick);
            AssertSame(uninterrupted, current, "存读续");
            Assert.Equal(SaveBytes.Save(uninterrupted), SaveBytes.Save(current));
            Assert.True(ticks > 0);
        }

        [Fact]
        public void SaveAtEveryThirdDay_LoadsCleanly_ForHalfAYear()
        {
            Simulation sim = S9Fixture.Lively(13UL, 4);
            for (int day = 3; day <= 180; day += 3)
            {
                sim.Step(4 * 3);
                byte[] bytes = SaveBytes.Save(sim);
                Simulation next = S9Fixture.Lively(13UL, 4);
                try { SaveBytes.Load(next, bytes); }
                catch (InvalidDataException e) { Assert.Fail("第 " + day + " 天存档读不回来：" + e.Message); }
                Assert.Equal(sim.StateHash(), next.StateHash());
            }
        }

        [Fact]
        public void SaveLoadContinue_KeepsPlayerKnowledge_AndTradeHistory()
        {
            S9Chain chain = S9Fixture.LivelyChain(13UL, 4);
            Simulation original = chain.Sim;
            ExternalPlayerView before = S9Fixture.Player(original);
            int site = before.KnownSiteAt(0);
            original.Enqueue(new InspectSiteCommand(site));
            original.Step(4 * 200);
            byte[] bytes = SaveBytes.Save(original);
            Simulation loaded = S9Fixture.Lively(13UL, 4);
            SaveBytes.Load(loaded, bytes);
            ExternalPlayerView after = S9Fixture.Player(loaded);
            Assert.Equal(before.KnownSiteCount, after.KnownSiteCount);
            Assert.True(after.Inspected(site));
            for (int c = 0; c < SiteClaim.Count; c++)
            {
                Assert.Equal(before.Fact(site, c), after.Fact(site, c));
                Assert.Equal(before.Confidence(site, c), after.Confidence(site, c));
                Assert.Equal(before.ResidentVersion(site, c), after.ResidentVersion(site, c));
            }
            Assert.Equal(before.TradeCount, after.TradeCount);
            original.Step(4 * 200);
            loaded.Step(4 * 200);
            AssertSame(original, loaded, "续跑");
        }

        [Fact]
        public void Replay_ReproducesTheRunAtEveryTick_IncludingExternalCommands()
        {
            Simulation probe = S9Fixture.Lively(13UL, 4);
            int site, leader, crew;
            Assert.True(S9Fixture.FindLaunch(probe, out site, out leader, out crew));
            long total = 4 * 120;
            List<ulong> expected = new List<ulong>();
            Simulation original = S9Fixture.Lively(13UL, 4);
            for (long i = 0; i < total; i++)
            {
                if (i == 0) original.Enqueue(new InspectSiteCommand(site));
                if (i == 8) original.Enqueue(new LaunchExpeditionCommand(site, MissionPurpose.Investigate, Strategy.Balanced, -1, leader, crew, 0, 0));
                if (i == 12) original.Enqueue(new SetPolicyCommand(1));
                if (i == 16) original.Enqueue(new CancelExpeditionCommand(55));
                if (i == 20) original.Enqueue(new BuyCommand(1, 0, 1, 1));
                original.Step();
                expected.Add(original.StateHash());
            }
            Assert.Equal(5, original.CommandLog.Count);
            int index = 0;
            Simulation replayed = ReplayRunner.Replay(
                delegate { return S9Fixture.Lively(13UL, 4); },
                original.CommandLog,
                total,
                delegate (Simulation s)
                {
                    Assert.True(expected[index] == s.StateHash(), "回放第 " + (index + 1) + " 个 tick 状态哈希不同");
                    index++;
                });
            AssertSame(original, replayed, "回放");
            Assert.Equal(1, S9Fixture.Player(replayed).Policy);
        }

        [Fact]
        public void Load_RejectsDifferentExternalParameters_DifferentChains_AndDifferentSeeds()
        {
            Simulation original = S9Fixture.Lively(13UL, 4);
            original.Step(200);
            byte[] bytes = SaveBytes.Save(original);
            Func<HealthParams> harsh = delegate { return HealthFixture.Harsh(); };
            Assert.Throws<InvalidDataException>(() => SaveBytes.Load(S9Fixture.Make(13UL, 4, S7Fixture.Lively, harsh, delegate (ExternalParams p) { p.GapThreshold = p.GapThreshold + 1; }), bytes));
            Assert.Throws<InvalidDataException>(() => SaveBytes.Load(S8Fixture.Make(13UL, 4, S7Fixture.Lively, harsh, null), bytes));
            Assert.Throws<InvalidDataException>(() => SaveBytes.Load(S9Fixture.Lively(14UL, 4), bytes));
            Simulation s8 = S8Fixture.Make(13UL, 4, S7Fixture.Lively, harsh, null);
            s8.Step(100);
            Assert.Throws<InvalidDataException>(() => SaveBytes.Load(S9Fixture.Lively(13UL, 4), SaveBytes.Save(s8)));
        }

        [Fact]
        public void CorruptedExternalSection_IsRejectedTransactionally_WhenValidationCatchesIt()
        {
            Simulation original = S9Fixture.Lively(13UL, 4);
            LaunchFirst(original, MissionPurpose.Investigate, Strategy.Balanced);
            original.Step(4 * 60);
            byte[] payload = S7Fixture.Payload(original);
            ExternalParams p = S9Fixture.External();
            int at = S7Fixture.IndexOf(payload, S7Fixture.Eight(p.Fingerprint()));
            Assert.True(at > 0, "测试前提：应能在存档里找到外部世界系统的参数指纹");
            int rejectedCount = 0;
            for (int i = 0; i < 40; i++)
            {
                int offset = at + 8 + 4 * i;
                byte[] bad = S7Fixture.Poke4(payload, offset, 2000000000);
                Simulation target = S9Fixture.Lively(13UL, 4);
                ulong before = S9Fixture.Oracle(target).Digest();
                byte[] file = S7Fixture.Recompress(bad);
                try
                {
                    SaveBytes.Load(target, file);
                }
                catch (InvalidDataException)
                {
                    rejectedCount++;
                    Assert.True(before == S9Fixture.Oracle(target).Digest(), "第 " + i + " 个损坏用例拒绝后外部世界状态被改动");
                }
            }
            Assert.True(rejectedCount >= 10, "头部 40 个字里至少应有 10 个被校验拒绝：" + rejectedCount);
        }

        [Fact]
        public void TruncatedSave_IsRejected_AndLeavesTheExternalStateUntouched()
        {
            Simulation original = S9Fixture.Lively(13UL, 4);
            original.Step(4 * 30);
            byte[] payload = S7Fixture.Payload(original);
            byte[] cut = new byte[payload.Length - 64];
            Array.Copy(payload, cut, cut.Length);
            Simulation target = S9Fixture.Lively(13UL, 4);
            ulong digest = S9Fixture.Oracle(target).Digest();
            Assert.ThrowsAny<Exception>(() => SaveBytes.Load(target, S7Fixture.Recompress(cut)));
            // 整个模拟不保证原子（靠前的系统可能已经读入）；项目约定是每个系统自己的段先校验再提交。
            Assert.True(digest == S9Fixture.Oracle(target).Digest(), "截断存档被拒绝后外部世界状态被改动");
        }
    }
}
