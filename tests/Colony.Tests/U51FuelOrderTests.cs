using System.Linq;
using Colony.Core.Agriculture;
using Colony.Core.Kernel;
using Colony.Core.Storage;
using Colony.Core.Workshop;
using Colony.Runtime;
using Xunit;

namespace Colony.Tests
{
    /// <summary>
    /// U5.1：玩家可以下额外的燃料订单（现有 Core 命令 33，烧柴配方）。走 ManagementController 的玩家路径：
    /// 下一游戏日生效、真的增加燃料产量、非法批数 / 队列满被拒绝、存读档保留、确定性，以及 Hard 开局里确实减轻取暖缺口。
    /// </summary>
    public class U51FuelOrderTests
    {
        private static string Content { get { return RepoPaths.Combine("content"); } }

        private static WorkshopOracleView Shop(GameSession s) { return s.Simulation.Oracle.Get<WorkshopOracleView>(); }

        [Fact]
        public void OrderFuel_IsPendingUntilTheNextDay_ThenQueuedInCore()
        {
            GameSession s = new GameSession(Content, 3, "hard");
            ManagementController m = new ManagementController(s);
            int before = m.QueuedFuelBatches;
            CommandResult r = m.OrderFuel(ManagementController.FuelOrderBatches);
            Assert.True(r.Accepted && r.Submitted, r.Message);
            Assert.True(m.FuelOrderPending);
            Assert.Equal(before, m.QueuedFuelBatches);              // 还没生效
            s.StepTicks(1);
            Assert.False(m.FuelOrderPending);
            Assert.True(m.QueuedFuelBatches >= before + ManagementController.FuelOrderBatches - 1);
            CommandRecord rec = m.Records.Last(x => x.Kind == "Order");
            Assert.Equal(CommandState.Applied, rec.State);
            Assert.Contains(m.TakeNotices(), n => n.StartsWith("Fuel order added: 30 batches"));
        }

        [Fact]
        public void OrderFuel_ProducesMoreFuelThanAControl()
        {
            // C2.1（DD-007）：Hard 农业目标 8 → 7 后，林业烧柴本来就接近上限，订单的增量很小（约 +1%），
            // 单个种子可能持平（种子 7：73 / 73），所以看 5 个种子的合计
            int batchesA = 0, batchesB = 0;
            long fuelA = 0, fuelB = 0;
            for (ulong seed = 1; seed <= 5; seed++)
            {
                GameSession a = new GameSession(Content, seed, "hard");
                GameSession b = new GameSession(Content, seed, "hard");
                new ManagementController(b).OrderFuel(ManagementController.FuelOrderBatches);
                a.StepDays(60); b.StepDays(60);
                batchesA += Shop(a).BatchesDone(Craft.BurnFuel);
                batchesB += Shop(b).BatchesDone(Craft.BurnFuel);
                fuelA += a.Simulation.Oracle.Get<StorageOracleView>().Produced(ResourceKind.Fuel);
                fuelB += b.Simulation.Oracle.Get<StorageOracleView>().Produced(ResourceKind.Fuel);
            }
            Assert.True(batchesB > batchesA, batchesB + " vs " + batchesA);
            Assert.True(fuelB > fuelA);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        [InlineData(51)]
        public void OrderFuel_RejectsInvalidBatchCounts_WithoutTouchingCore(int batches)
        {
            GameSession s = new GameSession(Content, 1, "hard");
            ManagementController m = new ManagementController(s);
            CommandResult r = m.OrderFuel(batches);
            Assert.False(r.Accepted);
            Assert.StartsWith("Invalid command: fuel order must be 1–50", r.Message);
            Assert.Equal(0, s.Simulation.PendingCommandCount);
        }

        [Fact]
        public void OrderFuel_SecondClickWhilePending_IsNotSubmittedTwice()
        {
            GameSession s = new GameSession(Content, 1, "hard");
            ManagementController m = new ManagementController(s);
            Assert.True(m.OrderFuel(10).Submitted);
            CommandResult again = m.OrderFuel(10);
            Assert.True(again.Accepted);
            Assert.False(again.Submitted);
            Assert.Contains("already waiting", again.Message);
            Assert.Equal(1, s.Simulation.PendingCommandCount);
        }

        [Fact]
        public void OrderFuel_RejectsWhenTheWorkshopQueueIsFull()
        {
            GameSession s = new GameSession(Content, 1, "hard");
            ManagementController m = new ManagementController(s);
            CommandResult last = null;
            for (int i = 0; i < 40; i++)
            {
                last = m.OrderFuel(50);
                if (!last.Accepted) break;
                s.StepTicks(1);                                    // 生效（日系统每 4 tick 才跑一次，单子不会做完）
            }
            Assert.False(last.Accepted);
            Assert.Contains("workshop order queue is full", last.Message);
            Assert.Equal(16, Shop(s).QueueLength);
            // 每张被提交的单都有如实的结局：要么 Applied，要么（被 Core 拒绝时）Rejected——不会把拒绝说成成功
            foreach (CommandRecord r in m.Records)
                if (r.Kind == "Order") Assert.True(r.State == CommandState.Applied || r.State == CommandState.Rejected);
        }

        [Fact]
        public void FuelOrder_SurvivesSaveLoad_AndRunsIdentically()
        {
            GameSession a = new GameSession(Content, 11, "hard");
            ManagementController m = new ManagementController(a);
            m.OrderFuel(ManagementController.FuelOrderBatches);
            a.StepDays(3);
            byte[] save = a.Save();
            GameSession b = new GameSession(Content, 11, "normal");
            b.Load(save);
            Assert.Equal(a.StateHash(), b.StateHash());
            Assert.Equal(new ManagementController(a).QueuedFuelBatches, new ManagementController(b).QueuedFuelBatches);
            a.StepDays(40); b.StepDays(40);
            Assert.Equal(a.StateHash(), b.StateHash());
        }

        [Fact]
        public void FuelOrder_IsDeterministic()
        {
            ulong[] h = new ulong[2];
            for (int k = 0; k < 2; k++)
            {
                GameSession s = new GameSession(Content, 5, "hard");
                ManagementController m = new ManagementController(s);
                s.StepDays(10);
                m.OrderFuel(20);
                s.StepDays(50);
                h[k] = s.StateHash();
            }
            Assert.Equal(h[0], h[1]);
        }

        private static SettlementWarning Find(SettlementView v, string code)
        {
            v.Refresh();
            foreach (SettlementWarning w in v.Warnings) if (w.Code == code) return w;
            return null;
        }

        /// <summary>冬前提示：Hard（35 人，库存目标 400 &lt; 35 × 13 = 455）秋天出现；春天不出现；下单后排着的燃料计入，提示消失。</summary>
        [Fact]
        public void WinterFuelWarning_AppearsInAutumnForHard_AndClearsOnceFuelIsOrdered()
        {
            GameSession s = new GameSession(Content, 2, "hard");
            ManagementController m = new ManagementController(s);
            SettlementView v = new SettlementView(s, new ResidentView(s), SettlementView.LoadUiParams(Content));
            v.AttachManagement(m);
            s.StepDays(30);
            Assert.Null(Find(v, "fuel_winter"));                          // 春天
            s.StepDays(185 - 30);                                         // 秋天（年内第 180–269 天）
            Assert.Equal(Season.Autumn, s.Simulation.Time.Season);
            SettlementWarning w = Find(v, "fuel_winter");
            Assert.NotNull(w);
            Assert.Equal(WarningLevel.Warning, w.Level);
            Assert.Contains("Order fuel", w.Detail);
            // 只写 Core 能证实的：库存、已排订单、自动补货目标；建议储备明确标成经验值，不说成预测
            Assert.Contains("Fuel stock " + SettlementView.Units(s.Simulation.Oracle.Get<StorageOracleView>().Stock(ResourceKind.Fuel)), w.Detail);
            Assert.Contains("not a forecast", w.Detail);
            Assert.Contains("Auto-restock only refills fuel to 400", w.Detail);
            Assert.Contains("Short of it by", w.Detail);
            for (int i = 0; i < 6 && Find(v, "fuel_winter") != null; i++) { m.OrderFuel(50); s.StepTicks(1); }
            Assert.Null(Find(v, "fuel_winter"));
        }

        /// <summary>Normal 默认（25 人，库存补满 400 ≥ 25 × 13 = 325）在补满后不出现冬前提示，避免对不需要的人制造噪音。</summary>
        [Fact]
        public void WinterFuelWarning_IsQuietForAFullyStockedNormalSettlement()
        {
            GameSession s = new GameSession(Content, 2, "normal");
            SettlementView v = new SettlementView(s, new ResidentView(s), SettlementView.LoadUiParams(Content));
            s.StepDays(200);
            StorageOracleView st = s.Simulation.Oracle.Get<StorageOracleView>();
            if (st.Stock(ResourceKind.Fuel) >= 400000 && s.Simulation.Oracle.Get<Colony.Core.Population.PopulationOracleView>().AliveCount <= 25)
                Assert.Null(Find(v, "fuel_winter"));
        }

        /// <summary>木材断了时，烧柴单处于 Core 的"等原料"状态；燃料警告如实说明再下单没用，要先补伐木。</summary>
        [Fact]
        public void FuelWarning_SaysWhenFuelOrdersAreWaitingForTimber()
        {
            // Hard 种子 22：燃料公平性实验里木材断档最多的聚落之一（只按警告下单时约 231 天木材为 0）
            GameSession s = new GameSession(Content, 22, "hard");
            ManagementController m = new ManagementController(s);
            SettlementView v = new SettlementView(s, new ResidentView(s), SettlementView.LoadUiParams(Content));
            v.AttachManagement(m);
            int checkedDays = 0;
            for (int d = 0; d < 5 * 360; d++)
            {
                // 与实验的"只按警告"玩家相同：有燃料警告、且排着的燃料单不足一张按钮单时下单
                if (d % 5 == 0 && !m.FuelOrderPending && m.QueuedFuelBatches < 30
                    && (Find(v, "fuel_winter") ?? Find(v, "fuel_low") ?? Find(v, "fuel_none")) != null) m.OrderFuel(30);
                s.StepDays(1);
                WorkshopOracleView shop = Shop(s);
                bool blocked = false;
                for (int i = 0; i < shop.QueueLength; i++)
                    if (shop.OrderRecipe(i) == Craft.BurnFuel && shop.OrderStatus(i) == WorkshopModel.StatusWaitingInputs) blocked = true;
                if (!blocked) continue;
                SettlementWarning w = Find(v, "fuel_winter") ?? Find(v, "fuel_low") ?? Find(v, "fuel_none");
                if (w == null) continue;
                Assert.Contains(SettlementView.TimberBlockedHint, w.Detail);
                if (++checkedDays >= 5) break;
            }
            Assert.True(checkedDays > 0, "expected days with a fuel warning while fuel orders wait for timber");
        }

        [Fact]
        public void WinterFuelWarning_ParameterIsValidated()
        {
            Assert.Equal(13, Colony.IO.UiParamFile.Read(System.IO.Path.Combine(Content, "ui.json")).Warning.WinterFuelPerPerson);
            Assert.Throws<System.IO.InvalidDataException>(() => Colony.IO.UiParamFile.Parse("{\"hud\":{\"primary_resources\":[\"food\"]},\"warning\":{\"food_low_days\":1,\"fuel_low_days\":1,\"population_window_days\":1,\"idle_info_permille\":1,\"winter_fuel_per_person\":-1}}"));
        }

        /// <summary>死因文字与 Core 语义一致：Cause.Cold 是呼吸道疾病死亡，不写成"冻死 / 缺燃料"。</summary>
        [Fact]
        public void ColdCause_IsShownAsRespiratoryIllness_NotAsFuelShortage()
        {
            string label = SettlementView.CauseLabel(Colony.Core.Lifecycle.Cause.Cold);
            Assert.Equal("respiratory illness", label);
            Assert.DoesNotContain("cold", label);
            Assert.DoesNotContain("fuel", label);
            Assert.DoesNotContain("heat", label);
        }

        [Fact]
        public void FuelWarnings_TellThePlayerHowToFixIt()
        {
            Assert.Contains("Order fuel", SettlementView.FuelOrderHint);
            Assert.Contains("Logging camp", SettlementView.FuelOrderHint);
        }

        /// <summary>Hard 开局：秋天下两张燃料订单（界面按钮的同一路径），取暖缺口日比不干预少（小样本，完整实验见 docs/audit/u5-1-hard-fuel-100x5）。</summary>
        [Fact]
        public void Hard_PlayerFuelOrders_ReduceHeatingDeficit()
        {
            long baseDays = 0, orderedDays = 0;
            for (ulong seed = 1; seed <= 6; seed++)
            {
                baseDays += DeficitDays(seed, false);
                orderedDays += DeficitDays(seed, true);
            }
            Assert.True(baseDays > 0, "Hard should have some heating deficit without intervention");
            Assert.True(orderedDays < baseDays, "ordered " + orderedDays + " vs base " + baseDays);
        }

        private static long DeficitDays(ulong seed, bool order)
        {
            GameSession s = new GameSession(Content, seed, "hard");
            ManagementController m = new ManagementController(s);
            StorageOracleView st = s.Simulation.Oracle.Get<StorageOracleView>();
            long n = 0;
            for (int day = 0; day < 2 * 360; day++)
            {
                if (order && (day % 360 == 180 || day % 360 == 220)) m.OrderFuel(ManagementController.FuelOrderBatches);
                s.StepDays(1);
                if (st.LastDayFlow(ResourceKind.Fuel, FlowCause.Shortage) > 0) n++;
            }
            return n;
        }
    }
}
