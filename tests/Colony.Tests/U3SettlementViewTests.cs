using System;
using System.Collections.Generic;
using Colony.Core.Agriculture;
using Colony.Core.Education;
using Colony.Core.Kernel;
using Colony.Core.Needs;
using Colony.Core.Population;
using Colony.Core.Skills;
using Colony.Core.Storage;
using Colony.Core.Workforce;
using Colony.IO;
using Colony.Runtime;
using Xunit;

namespace Colony.Tests
{
    /// <summary>U3 玩家信息层：资源、人口、岗位、生产点、选中说明、警告、时间控制——都与 Core 一致，且只读。</summary>
    public class U3SettlementViewTests
    {
        private static string Content { get { return RepoPaths.Combine("content"); } }

        private static UiParams Ui(int foodDays = 20, int fuelDays = 15, int window = 60, int idle = 300, int unstaffed = 1)
        {
            return UiParamFile.Parse("{\"hud\":{\"primary_resources\":[\"food\",\"fuel\",\"timber\"]},\"warning\":{\"food_low_days\":" + foodDays
                + ",\"fuel_low_days\":" + fuelDays + ",\"population_window_days\":" + window + ",\"idle_info_permille\":" + idle + ",\"unstaffed_critical\":" + unstaffed + "}}");
        }

        private static SettlementView View(GameSession s, UiParams ui = null)
        {
            return new SettlementView(s, new ResidentView(s), ui ?? SettlementView.LoadUiParams(Content));
        }

        private static bool Practiced(Simulation sim, int id, int job)
        {
            SkillsOracleView skills = sim.Oracle.Get<SkillsOracleView>();
            return skills.Model.Day > 0 && skills.Model.LastPracticeDay(id, job - 1) == skills.Model.Day - 1;
        }

        // ---------- 资源 ----------

        [Fact]
        public void Resources_MatchCore_NamesFromCore_NoFakeResources_RatesAreTheRealLedger()
        {
            GameSession s = new GameSession(Content, 2);
            SettlementView v = View(s);
            StorageOracleView st = s.Simulation.Oracle.Get<StorageOracleView>();
            Assert.Equal(ResourceKind.ExtendedCount, v.Resources.Count);           // 不多不少：Core 的资源种类
            Assert.Equal(ResourceKind.ExtendedCount, StorageParamFile.ResourceNameCount);
            Assert.False(v.Resources[0].HasLastDay);                                // 还没结算过一天：不显示每日变化
            Assert.Equal("", SettlementView.RateLabel(v.Resources[0]));
            long[] prev = new long[v.Resources.Count];
            for (int day = 1; day <= 400; day++)
            {
                for (int k = 0; k < prev.Length; k++) prev[k] = st.Stock(k);
                s.StepDays(1);
                Assert.True(v.Refresh());
                for (int k = 0; k < v.Resources.Count; k++)
                {
                    ResourceRow r = v.Resources[k];
                    Assert.Equal(k, r.Kind);
                    Assert.Equal(StorageParamFile.ResourceName(k), r.Name);
                    Assert.Equal(st.Stock(k), r.StockMilli);
                    Assert.Equal(st.Stock(k) / 1000, r.Amount);
                    Assert.True(r.HasLastDay);
                    Assert.Equal(st.Stock(k) - prev[k], r.LastDayNetMilli);         // 每日变化 = 真实库存变化（账本守恒）
                }
            }
            List<ResourceRow> primary = v.PrimaryResources();
            Assert.Equal(new[] { "food", "fuel", "timber" }, new[] { primary[0].Name, primary[1].Name, primary[2].Name });
        }

        [Fact]
        public void UiParams_RejectUnknownResourceAndUnknownFields()
        {
            Assert.ThrowsAny<Exception>(() => UiParamFile.Parse("{\"hud\":{\"primary_resources\":[\"wood\"]},\"warning\":{\"food_low_days\":1,\"fuel_low_days\":1,\"population_window_days\":1,\"idle_info_permille\":1}}"));
            Assert.ThrowsAny<Exception>(() => UiParamFile.Parse("{\"hud\":{\"primary_resources\":[\"food\"]},\"warning\":{\"food_low_days\":1,\"fuel_low_days\":1,\"population_window_days\":1,\"idle_info_permille\":1,\"typo\":2}}"));
            UiParams ui = SettlementView.LoadUiParams(Content);
            Assert.Equal(new[] { "food", "fuel", "timber" }, ui.Hud.PrimaryResources.ToArray());
        }

        // ---------- 人口与岗位 ----------

        [Fact]
        public void PopulationAgeGroupsJobsAndStatuses_MatchCore()
        {
            for (ulong seed = 1; seed <= 3; seed++)
            {
                GameSession s = new GameSession(Content, seed);
                SettlementView v = View(s);
                for (int step = 0; step < 24; step++)
                {
                    s.StepDays(30);
                    v.Refresh();
                    Simulation sim = s.Simulation;
                    PopulationOracleView pop = sim.Oracle.Get<PopulationOracleView>();
                    NeedsOracleView needs = sim.Oracle.Get<NeedsOracleView>();
                    EducationOracleView edu = sim.Oracle.Get<EducationOracleView>();
                    int alive = 0, children = 0, elders = 0, teachers = 0;
                    int[] assigned = new int[Job.Count + 1], working = new int[Job.Count + 1];
                    HashSet<int> households = new HashSet<int>();
                    for (int id = 1; id <= pop.PersonCount; id++)
                    {
                        if (pop.HouseholdOf(id) == 0 || !pop.IsAlive(id)) continue;
                        alive++;
                        households.Add(pop.HouseholdOf(id));
                        if (needs.BandOf(id) == AgeBand.Child) children++;
                        if (needs.BandOf(id) == AgeBand.Elderly) elders++;
                        if (edu.TeachingSkill(id) != 0) teachers++;
                        int j = pop.JobOf(id);
                        if (Job.IsValid(j)) { assigned[j]++; if (edu.TeachingSkill(id) == 0 && Practiced(sim, id, j)) working[j]++; }
                    }
                    PopulationSummary p = v.Population;
                    Assert.Equal(alive, p.Total);
                    Assert.Equal(pop.AliveCount, p.Total);
                    Assert.Equal(households.Count, p.Households);
                    Assert.Equal(children, p.Children);
                    Assert.Equal(elders, p.Elders);
                    Assert.Equal(alive - children - elders, p.Adults);
                    Assert.Equal(teachers, p.Teachers);
                    Assert.Equal(p.Total, p.Working + p.Idle + p.Students + p.Apprentices + p.Teachers + p.ChildrenAtHome + p.NoJob);
                    Assert.Equal(p.Idle, v.IdleResidents.Count);
                    foreach (ResidentViewModel r in v.IdleResidents) { Assert.True(Job.IsValid(r.Job)); Assert.False(Practiced(sim, r.ResidentId, r.Job)); }
                    Assert.Equal(Job.Count, v.Jobs.Count);                           // 所有 Core 岗位都列出（含 0 人）
                    int sumWorking = 0;
                    foreach (JobRow row in v.Jobs)
                    {
                        Assert.Equal(assigned[row.Job], row.Assigned);
                        Assert.Equal(working[row.Job], row.Working);
                        Assert.Equal(sim.Oracle.Get<WorkforceOracleView>().Quota(row.Job), row.Quota);
                        sumWorking += row.Working;
                    }
                    Assert.Equal(p.Working, sumWorking);
                }
            }
        }

        // ---------- 选中 ----------

        [Fact]
        public void SelectionTexts_ShowCoreData_ForResidentHouseWorkshopFarmAndStorage()
        {
            GameSession s = new GameSession(Content, GameSession.DebugSeed);
            s.StepDays(100);
            SettlementView v = View(s);
            WorldView w = new WorldView(s);
            Simulation sim = s.Simulation;
            PopulationOracleView pop = sim.Oracle.Get<PopulationOracleView>();
            StorageOracleView st = sim.Oracle.Get<StorageOracleView>();
            AgricultureOracleView agri = sim.Oracle.Get<AgricultureOracleView>();
            bool house = false, workplace = false, field = false, storage = false;
            foreach (WorldObject o in w.Objects)
            {
                string text = v.DescribeObject(o, w);
                switch (o.Kind)
                {
                    case WorldObjectKind.House:
                        int members = 0;
                        for (int id = 1; id <= pop.PersonCount; id++) if (pop.HouseholdOf(id) == o.Id && pop.IsAlive(id)) members++;
                        Assert.StartsWith("House\nHousehold " + o.Id + "\nResidents: " + members + " ", text);
                        house = true;
                        break;
                    case WorldObjectKind.Workplace:
                        int assigned = 0, worked = 0;
                        for (int id = 1; id <= pop.PersonCount; id++)
                        {
                            if (pop.HouseholdOf(id) == 0 || !pop.IsAlive(id) || pop.JobOf(id) != o.Id) continue;
                            assigned++;
                            if (v.Residents.Get(id).Status == ResidentStatus.Working) worked++;
                        }
                        Assert.Contains("Workers assigned: " + assigned + "\n", text);
                        Assert.Contains("Worked yesterday: " + worked + "\n", text);
                        Assert.Contains("Active: " + (worked > 0 ? "Yes" : "No"), text);  // 没有真实开工不显示为在生产
                        workplace = true;
                        break;
                    case WorldObjectKind.Field:
                        Assert.Contains("Household: " + agri.FieldOwner(o.Id) + "\n", text);
                        Assert.Contains("Field state: " + WorldView.FieldStageLabel(agri.FieldStage(o.Id)), text);
                        field = true;
                        break;
                    case WorldObjectKind.Storage:
                        Assert.Contains("Capacity: " + st.ContainerCapacity(o.Id) / 1000 + "\n", text);
                        for (int k = 0; k < ResourceKind.ExtendedCount; k++)
                            if (st.ContainerStock(o.Id, k) > 0) Assert.Contains("\n  " + StorageParamFile.ResourceName(k) + "  " + st.ContainerStock(o.Id, k) / 1000, text);
                        storage = true;
                        break;
                }
            }
            Assert.True(house && workplace && field && storage);
            ResidentViewModel r = v.Residents.Residents[0];
            string rt = v.Residents.Describe(r, w);
            Assert.Contains("Household: " + pop.HouseholdOf(r.ResidentId), rt);
            Assert.Contains("Job: " + (Job.IsValid(pop.JobOf(r.ResidentId)) ? WorldView.JobLabel(pop.JobOf(r.ResidentId)) : "none"), rt);
        }

        // ---------- 警告 ----------

        [Fact]
        public void Warnings_AreDeterministic_AndOnlyAppearWhenThresholdIsMet()
        {
            GameSession a = new GameSession(Content, 3), b = new GameSession(Content, 3);
            SettlementView va = View(a, Ui()), vb = View(b, Ui());
            SettlementView off = View(a, Ui(0, 0, 60, 1001, 0));
            SettlementView forced = View(a, Ui(100000, 100000, 60, 0));
            bool sawForced = false;
            for (int day = 0; day < 400; day++)
            {
                a.StepDays(1); b.StepDays(1);
                va.Refresh(); vb.Refresh(); off.Refresh(); forced.Refresh();
                Assert.Equal(Codes(va), Codes(vb));
                foreach (SettlementWarning x in off.Warnings) Assert.True(x.Code.EndsWith("_none") || x.Code == "population_declining", x.Code); // 低库存 / Idle 阈值关闭
                StorageOracleView st = a.Simulation.Oracle.Get<StorageOracleView>();
                ResourceRow food = va.Resource("food");
                bool lowNow = food.LastDayOutMilli > 0 && food.StockMilli < food.LastDayOutMilli * 20 && st.LastDayFlow(ResourceKind.Food, FlowCause.Shortage) == 0 && food.StockMilli > 0;
                Assert.Equal(lowNow, Codes(va).Contains("food_low"));                 // 正好在阈值满足时出现
                if (Codes(forced).Contains("food_low"))
                {
                    sawForced = true;
                    SettlementWarning fw = Find(forced, "food_low");
                    Assert.Equal(WarningLevel.Warning, fw.Level);
                    Assert.Equal("Food is running low", fw.Title);
                    Assert.Contains("Current stock: " + food.Amount, fw.Detail);
                }
                PopulationSummary p = va.Population;
                Assert.Equal(p.DeathsInWindow > p.BirthsInWindow, Codes(va).Contains("population_declining"));
                for (int i = 1; i < va.Warnings.Count; i++) Assert.True(va.Warnings[i - 1].Level >= va.Warnings[i].Level); // Critical 在前
            }
            Assert.True(sawForced, "阈值很高时应出现 Food is running low");
        }

        [Fact]
        public void PopulationDeclining_AppearsWhenDeathsExceedBirthsInWindow()
        {
            bool saw = false;
            for (ulong seed = 1; seed <= 12 && !saw; seed++)
            {
                GameSession s = new GameSession(Content, seed);
                SettlementView v = View(s, Ui(20, 15, 360, 300));
                PopulationOracleView pop = s.Simulation.Oracle.Get<PopulationOracleView>();
                for (int day = 0; day < 360 * 4 && !saw; day++)
                {
                    s.StepDays(1);
                    v.Refresh();
                    if (Codes(v).Contains("population_declining"))
                    {
                        saw = true;
                        SettlementWarning x = Find(v, "population_declining");
                        Assert.Contains("Population: " + pop.AliveCount, x.Detail);
                        Assert.True(v.Population.DeathsInWindow > v.Population.BirthsInWindow);
                    }
                }
            }
            Assert.True(saw, "前提：多个种子 4 年内应至少出现一次死亡多于出生");
        }

        [Fact]
        public void Views_DoNotChangeStateHash()
        {
            GameSession plain = new GameSession(Content, 4);
            GameSession withUi = new GameSession(Content, 4);
            SettlementView v = View(withUi, Ui(100000, 100000, 60, 0));
            WorldView w = new WorldView(withUi);
            for (int day = 0; day < 200; day++)
            {
                plain.StepDays(1);
                withUi.StepDays(1);
                v.Refresh();
                foreach (WorldObject o in w.Objects) v.DescribeObject(o, w);
                v.DateLabel();
                Assert.Equal(plain.StateHash(), withUi.StateHash());
            }
            Assert.False(v.Refresh()); // 同一 tick 不重算
        }

        // ---------- 时间控制 ----------

        [Fact]
        public void TimeButtons_AndKeyboard_DriveTheSameSessionClock()
        {
            GameSession byKey = new GameSession(Content, GameSession.DebugSeed);
            GameSession byButton = new GameSession(Content, GameSession.DebugSeed);
            string[] keys = { "Alpha1", "Space", "Space", "Alpha2", "Alpha5", "Alpha4", "Space", "Alpha0", "Alpha1" };
            SimSpeed[] buttons = { SimSpeed.X1, SimSpeed.Paused, SimSpeed.Paused, SimSpeed.X2, SimSpeed.X5, SimSpeed.X10, SimSpeed.Paused, SimSpeed.Paused, SimSpeed.X1 };
            for (int i = 0; i < keys.Length; i++)
            {
                Assert.True(TimeControls.Apply(byKey, TimeControls.ForKey(keys[i])));
                if (keys[i] == "Alpha0") byButton.SetSpeed(SimSpeed.Paused); // 0 键 = 直接暂停；⏸ 按钮在已暂停时会恢复，所以这里不点按钮
                else Assert.True(TimeControls.Apply(byButton, TimeControls.ForButton(buttons[i])));
                Assert.Equal(byKey.Speed, byButton.Speed);
                byKey.Update(700000);
                byButton.Update(700000);
                Assert.Equal(byKey.Simulation.Tick, byButton.Simulation.Tick);
                Assert.Equal(byKey.StateHash(), byButton.StateHash());
            }
            Assert.Equal(TimeAction.None, TimeControls.ForKey("F3"));
            Assert.Equal("Paused", SettlementView.SpeedLabel(SimSpeed.Paused));
        }

        private static List<string> Codes(SettlementView v)
        {
            List<string> c = new List<string>();
            foreach (SettlementWarning x in v.Warnings) c.Add(x.Code);
            return c;
        }

        private static SettlementWarning Find(SettlementView v, string code)
        {
            foreach (SettlementWarning x in v.Warnings) if (x.Code == code) return x;
            return null;
        }
    }
}
