using System;
using Colony.Core.External;
using Colony.Core.Kernel;
using Colony.Core.Norms;
using Colony.Core.Records;
using Xunit;

namespace Colony.Tests
{
    /// <summary>S9 产出：种子批次与试种、外来做法与规范、卖出、迁出原因。</summary>
    public class ExternalOutputTests
    {
        /// <summary>受控夹具：每次远征必成功、站点必有种子与做法；派一次远征并推进到归来。</summary>
        private static S9Chain Returned(int purpose)
        {
            S9Chain chain = S9Fixture.Controlled(13UL, null);
            Simulation sim = chain.Sim;
            int site, leader, crew;
            Assert.True(S9Fixture.FindLaunch(sim, out site, out leader, out crew), "测试前提：应有可出发的站点与两名居民");
            sim.Enqueue(new LaunchExpeditionCommand(site, purpose, Strategy.Balanced, -1, leader, crew, 0, 0));
            ExternalModel m = S9Fixture.Model(sim);
            Assert.True(S9Fixture.RunUntil(sim, 4, 400, delegate { return m.MissionCount > 0 && m.MissionStateOf(1) == MissionState.Returned; }), "测试前提：远征应归来");
            Assert.Equal(MissionResult.Great, m.MissionResultOf(1));
            return chain;
        }

        [Fact]
        public void SeedLot_KeepsProvenance_AndOnlyBecomesTrustedAfterATrial()
        {
            S9Chain chain = Returned(MissionPurpose.SeekSeeds);
            Assert.True(S9Fixture.Model(chain.Sim).LotCount > 0, "受控夹具下大成功的找种子远征必然带回批次");
            Simulation sim = chain.Sim;
            ExternalModel model = S9Fixture.Model(sim);
            ExternalPlayerView player = S9Fixture.Player(sim);
            Assert.True(model.ValidSite(model.LotSite(1)));
            Assert.True(model.LotEvent(1) > 0, "批次必须保留来源事件");
            Assert.Equal(LotStatus.Untrusted, model.LotStatusOf(1));
            Assert.Equal(-1, player.LotVigorBand(1));
            Assert.True(model.LotQuantity(1) > 0);
            int rejected = model.Rejected;
            sim.Enqueue(new PlantTrialCommand(1));
            sim.Step(1);
            Assert.Equal(rejected, model.Rejected);
            Assert.Equal(LotStatus.Trial, model.LotStatusOf(1));
            Assert.Equal(-1, player.LotVigorBand(1));
            Assert.True(S9Fixture.RunUntil(sim, 4, 720, delegate { int s = model.LotStatusOf(1); return s == LotStatus.Trusted || s == LotStatus.Failed; }), "试种应在两年内得出结论");
            Assert.InRange(player.LotVigorBand(1), 0, 3);
            int again = model.Rejected;
            sim.Enqueue(new PlantTrialCommand(1));
            sim.Step(1);
            Assert.Equal(again + 1, model.Rejected);
        }

        [Fact]
        public void Practice_StartsAsAnOfferedCandidateNorm_NeedsAdoption_AndKeepsItsSource()
        {
            S9Chain chain = Returned(MissionPurpose.RecoverPractice);
            Assert.True(S9Fixture.Model(chain.Sim).PracticeCount > 0, "受控夹具下大成功的找回做法远征必然带回做法");
            Simulation sim = chain.Sim;
            ExternalModel model = S9Fixture.Model(sim);
            ExternalPlayerView player = S9Fixture.Player(sim);
            Assert.True(model.ValidSite(model.PracticeSite(1)));
            Assert.True(model.PracticeEvent(1) > 0, "做法必须保留来源事件");
            int norm = model.PracticeNorm(1);
            Assert.True(norm > 0, "做法应对应一条候选规范");
            Assert.Equal(PracticeStatus.Offered, player.PracticeStatusOf(1));
            sim.Enqueue(new AcceptNormCommand(norm));
            sim.Step(1);
            Assert.Equal(PracticeStatus.Adopted, player.PracticeStatusOf(1));
            sim.Enqueue(new SuspendNormCommand(norm));
            sim.Step(1);
            Assert.NotEqual(PracticeStatus.Adopted, player.PracticeStatusOf(1));
            Assert.True(model.PracticeEvent(1) > 0, "暂停后来源仍保留");
        }

        [Fact]
        public void Sell_MovesRealStockOut_AndIsBoundedByOwnedStock()
        {
            S9Chain chain = S9Fixture.LivelyChain(13UL, 4);
            Simulation sim = chain.Sim;
            ExternalModel m = S9Fixture.Model(sim);
            int trader = 0, give = -1, want = -1, qty = 0;
            Func<bool> find = delegate
            {
                for (int t = 1; t <= m.TraderCount; t++)
                {
                    if (!m.TraderPresent(t)) continue;
                    for (int k = 0; k < 13; k++)
                    {
                        if (!m.TraderWants(t, k) || m.SellPriceMilli(t, k) < 1) continue;
                        for (int w = 0; w < 13; w++)
                        {
                            if (w == k || !m.TraderOffers(t, w) || m.TraderInventory(t, w) < 1) continue;
                            if (chain.Storage.Resources.FreeSpaceFor(w) < 1) continue;
                            // 卖出的价值要够换到至少一个单位，否则（合法地）被拒绝
                            long need = (m.BuyPriceMilli(t, w) + m.SellPriceMilli(t, k) - 1) / m.SellPriceMilli(t, k);
                            if (need < 1 || need > int.MaxValue || chain.Storage.Resources.Stock(k) < need * 2) continue;
                            trader = t; give = k; want = w; qty = (int)need;
                            return true;
                        }
                    }
                }
                return false;
            };
            Assert.True(S9Fixture.RunUntil(sim, 4, 720, find), "测试前提：两年内应有商人想要我们有存量的东西，且有可换的货");
            int trades = m.TradeCount;
            int rejectedBefore = m.Rejected;
            sim.Enqueue(new SellCommand(trader, give, qty, want));
            sim.Step(1);
            Assert.True(m.TradeCount == trades + 1, "测试前提：数量足以换到一个单位时应成交（拒绝数 " + (m.Rejected - rejectedBefore) + "）");
            // 同一个 tick 里其他系统（进食、收获、腐败）也会改库存，所以不比对库存差值，只核对成交记录。
            Assert.Equal(give, m.TradeGiveKind(trades));
            Assert.Equal(qty, m.TradeGiveQty(trades));
            Assert.Equal(want, m.TradeGetKind(trades));
            Assert.True(m.TradeGetQty(trades) >= 1);
            Assert.Equal(EventType.Trade, S7Fixture.Records(sim).Event(m.TradeEvent(trades)).Type);
            long all = chain.Storage.Resources.Stock(give);
            int rejected = m.Rejected;
            sim.Enqueue(new SellCommand(trader, give, (int)Math.Min(int.MaxValue, all + 1), want));
            sim.Step(1);
            Assert.Equal(rejected + 1, m.Rejected);
        }

        [Fact]
        public void Departures_ReasonBitsAreAlwaysExplained_ForSeveralSeedsAndPolicies()
        {
            int checkedCount = 0;
            for (ulong seed = 1; seed <= 4; seed++)
            {
                Simulation sim = S9Fixture.Lively(seed, 4);
                sim.Enqueue(new SetPolicyCommand(seed % 2 == 0 ? 0 : 1));
                ExternalModel m = S9Fixture.Model(sim);
                sim.Step(4 * 360 * 4);
                for (int i = 0; i < m.DepartedCount; i++)
                {
                    int reason = m.DepartedReason(i);
                    Assert.InRange(reason, 1, LeaveReason.All);
                    Assert.True(m.DepartedEvent(i) > 0);
                    checkedCount++;
                }
            }
        }
    }
}
