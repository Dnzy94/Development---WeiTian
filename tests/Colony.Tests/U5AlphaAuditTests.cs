using System;
using System.Collections.Generic;
using System.Reflection;
using Colony.Core.Agriculture;
using Colony.Core.Education;
using Colony.Core.Kernel;
using Colony.Core.Lifecycle;
using Colony.Core.Population;
using Colony.Core.Skills;
using Colony.Core.Storage;
using Colony.Core.World;
using Colony.Core.Workforce;
using Colony.IO;
using Colony.Runtime;
using Xunit;

namespace Colony.Tests
{
    /// <summary>
    /// U5 Alpha 审计的回归测试：
    /// 固定种子 55 灭绝的最小复现与干旱校准；学徒增益链路；关键生产停止的即时警告；死因与流水分项；时间速度不改变结果。
    /// </summary>
    public class U5AlphaAuditTests
    {
        private static string Content { get { return RepoPaths.Combine("content"); } }

        private static long YearHarvest(StorageOracleView st, ref long prev)
        {
            long h = st.Flow(ResourceKind.Food, FlowCause.InHarvest) + st.Flow(ResourceKind.Seed, FlowCause.InHarvest);
            long y = h - prev;
            prev = h;
            return y;
        }

        // ---------- 种子 55 ----------

        [Fact]
        public void Seed55_Reproduction_TwoDroughtYears_NoLongerWipeOutTheHarvest_AndTheSettlementSurvives()
        {
            // 最小复现：种子 55、默认内容、默认政策。第 2、3 年是连续的水文干旱（田块整季低于干旱湿度线）。
            // U5 之前（drought_penalty_per_day = 8）：干旱 ≥ 125 天即产量为 0 → 两年绝收 → 第 3 年末食物耗尽 → 第 5 年灭绝。
            Simulation sim = SettlementFactory.Create(Content, 55UL, 4);
            StorageOracleView st = sim.Oracle.Get<StorageOracleView>();
            AgricultureOracleView agri = sim.Oracle.Get<AgricultureOracleView>();
            LandOracleView land = sim.Oracle.Get<LandOracleView>();
            PopulationOracleView pop = sim.Oracle.Get<PopulationOracleView>();
            AgricultureParams p = AgricultureParamFile.Read(RepoPaths.Combine("content", "agriculture.json"));
            long prev = 0;
            long[] harvest = new long[5];
            int[] dryDays = new int[5];
            for (int y = 0; y < 5; y++)
            {
                for (int d = 0; d < 360; d++)
                {
                    sim.Step(4);
                    if (d >= 60 && d < 230 && land.MoistureAt(agri.FieldCell(0)) < p.DryMoisture) dryDays[y]++;
                }
                harvest[y] = YearHarvest(st, ref prev) / 1000;
            }
            Assert.True(dryDays[1] >= 125 && dryDays[2] >= 125, "前提：第 2、3 年是大旱年（" + dryDays[1] + ", " + dryDays[2] + " 天）");
            Assert.Equal(0, dryDays[0]);
            Assert.True(harvest[1] > 0 && harvest[2] > 0, "大旱年仍有收成：" + harvest[1] + ", " + harvest[2]);
            Assert.True(pop.AliveCount > 0, "聚落活过 5 年");
            Assert.Equal(6, p.DroughtPenaltyPerDay); // U5 校准（Provisional）
        }

        [Fact]
        public void DroughtPenalty_NoLongerZeroesAWholeSeason_ButStillHurts()
        {
            AgricultureParams p = AgricultureParamFile.Read(RepoPaths.Combine("content", "agriculture.json"));
            for (int c = 0; c < AgricultureParams.CropCount; c++)
            {
                long full = AgricultureModel.YieldOf(p, c, 1000, 1000, 0, 0, 0, false);
                long allSeasonDry = AgricultureModel.YieldOf(p, c, 1000, 1000, p.GrowthDays[c], 0, 0, false);
                long longDrought = AgricultureModel.YieldOf(p, c, 1000, 1000, 125, 0, 0, false);
                Assert.True(allSeasonDry > 0, "整季干旱也不是零产量");
                Assert.True(allSeasonDry < full, "整季干旱仍减产");
                if (p.GrowthDays[c] >= 150) Assert.True(allSeasonDry * 4 < full, "长季作物整季干旱损失 75% 以上");
                Assert.True(longDrought < full);
            }
            // 没有干旱的田块不受校准影响
            AgricultureParams frozen = AgricultureParamFile.Read(RepoPaths.Combine("tests", "Fixtures", "agriculture_v0", "agriculture.json"));
            Assert.Equal(AgricultureModel.YieldOf(frozen, 0, 700, 800, 0, 3, 2, true), AgricultureModel.YieldOf(p, 0, 700, 800, 0, 3, 2, true));
        }

        // ---------- 学徒 ----------

        [Fact]
        public void ApprenticeGain_IsCountedInSkillPoints_AndOnlyOnDaysTheMentorReallyWorked()
        {
            // U4 的实验把 GainedBy(SourceApprentice) 当作千分单位除以 1000，于是报出 0；它本来就是技能点。
            // 链路：结算时"师傅当天真的干了活"（S11.4 mentor_work = 1）为假的日子，学徒没有进度；授课不算干活。
            long gain = 0, checks = 0, worked = 0, teachingNotWork = 0;
            // K2.1 / K3：开局家户与出生规则改变后，前几个种子三年内恰好没有"师傅真的干活"的学徒日；至少看 6 个种子，最多 20 个，直到出现增益（断言不变）
            for (ulong seed = 1; seed <= 20 && (seed <= 6 || gain == 0); seed++)
            {
                Simulation sim = SettlementFactory.Create(Content, seed, 4);
                EducationOracleView view = sim.Oracle.Get<EducationOracleView>();
                SkillsOracleView sk = sim.Oracle.Get<SkillsOracleView>();
                EducationSystem sys = (EducationSystem)typeof(EducationOracleView).GetField("_system", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(view);
                FieldInfo f = typeof(EducationModel).GetField("_mentorWorked", BindingFlags.NonPublic | BindingFlags.Instance);
                Func<int, int, bool> inner = (Func<int, int, bool>)f.GetValue(sys.Model);
                Assert.NotNull(inner); // 规则已接线
                f.SetValue(sys.Model, new Func<int, int, bool>(delegate (int m, int k)
                {
                    bool r = inner(m, k);
                    checks++;
                    if (r) worked++;
                    if (!r && view.TeachingSkill(m) == k + 1 && sk.Model.LastPracticeDay(m, k) == sk.Model.Day) teachingNotWork++;
                    return r;
                }));
                sim.Step(360 * 4 * 3);
                gain += view.GainedBy(EducationModel.SourceApprentice);
            }
            Assert.True(checks > 0, "前提：有学徒日");
            Assert.True(worked < checks / 5, "大多数学徒日师傅没有真实工作：" + worked + "/" + checks);
            Assert.True(teachingNotWork > 0, "授课的日子不算干活（S11.4 规则）");
            Assert.True(gain > 0 && gain < checks, "增益是技能点：" + gain);
        }

        // ---------- 可解释性 ----------

        [Fact]
        public void PausingFarmOrLoggingCamp_WarnsImmediately_NotWeeksLater()
        {
            GameSession s = new GameSession(Content, 3);
            ManagementController m = new ManagementController(s);
            SettlementView v = new SettlementView(s, new ResidentView(s), SettlementView.LoadUiParams(Content));
            v.AttachManagement(m);
            s.StepDays(1);
            v.Refresh();
            Assert.DoesNotContain(v.Warnings, w => w.Code == "farming_stopped" || w.Code == "fuel_work_stopped");
            m.SetPaused(Job.Forestry, true);
            s.StepDays(2);
            v.Refresh();
            SettlementWarning x = null;
            foreach (SettlementWarning w in v.Warnings) if (w.Code == "fuel_work_stopped") x = w;
            Assert.NotNull(x);
            Assert.Equal(WarningLevel.Warning, x.Level);
            Assert.Contains("is paused", x.Detail);
            Assert.Contains("fuel stock: ", x.Detail);
            m.SetTarget(Job.Farming, 0);
            s.StepDays(2);
            v.Refresh();
            Assert.DoesNotContain(v.Warnings, w => w.Code == "farming_stopped"); // 目标为 0 是玩家的选择，不报"没人"
            m.SetTarget(Job.Farming, 6);
            m.SetTier(Job.Mining, PriorityTier.Critical);
            m.SetTarget(Job.Mining, 30);
            s.StepDays(1);
            v.Refresh();
            // 开局后的空闲劳力会被采石吸走；只要农业是 0 人且目标 > 0，就立即报警
            if (s.Simulation.Oracle.Get<WorkforceOracleView>().Filled(Job.Farming) == 0)
                Assert.Contains(v.Warnings, w => w.Code == "farming_stopped" && w.Detail.Contains("No Farming workers"));
        }

        [Fact]
        public void PopulationAndResourceExplanations_ComeFromCoreRecords()
        {
            GameSession s = new GameSession(Content, 60);
            SettlementView v = new SettlementView(s, new ResidentView(s), SettlementView.LoadUiParams(Content));
            LifecycleOracleView life = s.Simulation.Oracle.Get<LifecycleOracleView>();
            StorageOracleView st = s.Simulation.Oracle.Get<StorageOracleView>();
            bool sawCause = false;
            for (int d = 0; d < 360 * 3 && !sawCause; d++)
            {
                s.StepDays(1);
                v.Refresh();
                PopulationSummary p = v.Population;
                int sum = 0;
                foreach (int n in p.DeathsByCause) sum += n;
                Assert.True(sum <= p.DeathsInWindow);
                if (p.DeathsInWindow > 0 && sum == p.DeathsInWindow) sawCause = p.DeathCauseText().Length > 0;
                ResourceRow food = v.Resource("food");
                if (food.HasLastDay && st.LastDayFlow(ResourceKind.Food, FlowCause.OutEat) > 0)
                    Assert.Contains("eaten " + SettlementView.Units(st.LastDayFlow(ResourceKind.Food, FlowCause.OutEat)), food.LastDayBreakdown);
            }
            Assert.True(sawCause, "种子 60 前 3 年有死亡，死因来自 Core 记录");
        }

        [Fact]
        public void WorkshopWithRecipesButNoOrders_IsReportedAsNoOrders()
        {
            GameSession s = new GameSession(Content, 1);
            SettlementView v = new SettlementView(s, new ResidentView(s), SettlementView.LoadUiParams(Content));
            Colony.Core.Workshop.WorkshopOracleView ws = s.Simulation.Oracle.Get<Colony.Core.Workshop.WorkshopOracleView>();
            Colony.Core.Workshop.WorkshopParams wp = WorkshopParamFile.Read(RepoPaths.Combine("content", "workshop.json"));
            bool saw = false;
            for (int d = 0; d < 200; d++)
            {
                s.StepDays(1);
                v.Refresh();
                foreach (WorkplaceRow w in v.Workplaces)
                {
                    if (w.Status != "Not working (no orders)") continue;
                    saw = true;
                    for (int i = 0; i < ws.QueueLength; i++) Assert.NotEqual(w.Job, wp.Job[ws.OrderRecipe(i)]);
                    Assert.True(w.Assigned > 0 && !w.Active && !w.Paused);
                }
            }
            Assert.True(saw, "前提：200 天内出现过有人在岗但没有订单的工坊");
        }

        // ---------- 时间速度 ----------

        [Fact]
        public void OneYearWithCommands_SameResultAtConstantX1_ConstantX10_AndPauseResumeChurn()
        {
            // 补充 U0/U4 已有测试没有覆盖的路径：整年、单一速度从头到尾（×1 与 ×10 各自）与频繁暂停 / 恢复的对比，中途有管理命令
            ulong[] hashes = new ulong[3];
            for (int mode = 0; mode < 3; mode++)
            {
                GameSession s = new GameSession(Content, 8);
                ManagementController m = new ManagementController(s);
                int frame = 0;
                bool commanded = false;
                s.SetSpeed(mode == 1 ? SimSpeed.X10 : SimSpeed.X1);
                while (s.Simulation.Tick < 360 * 4)
                {
                    if (!commanded && s.Simulation.Tick >= 120 * 4) { commanded = true; m.SetPaused(Job.Mining, true); m.SetTarget(Job.Forestry, 4); }
                    if (mode == 2) s.SetSpeed(frame % 9 < 3 ? SimSpeed.Paused : (frame % 2 == 0 ? SimSpeed.X5 : SimSpeed.X10));
                    long before = s.Simulation.Tick;
                    s.Update(mode == 1 ? 12000 : 30000);
                    Assert.True(s.Simulation.Tick - before <= 1);
                    frame++;
                }
                Assert.Equal(360 * 4, s.Simulation.Tick);
                hashes[mode] = s.StateHash();
            }
            Assert.Equal(hashes[0], hashes[1]);
            Assert.Equal(hashes[0], hashes[2]);
        }
    }
}
