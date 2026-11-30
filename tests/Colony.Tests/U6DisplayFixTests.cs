using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Colony.Core.Agriculture;
using Colony.Core.Education;
using Colony.Core.Kernel;
using Colony.Core.Storage;
using Colony.Core.Workforce;
using Colony.Runtime;
using Xunit;

namespace Colony.Tests
{
    /// <summary>U6-B 阶段 4B：只改显示与提示的修复（不改 Core 规则、参数、目标、订单逻辑）。</summary>
    public class U6DisplayFixTests
    {
        private static string Content { get { return RepoPaths.Combine("content"); } }

        private static SettlementWarning Find(SettlementView v, string code)
        {
            v.Refresh();
            foreach (SettlementWarning w in v.Warnings) if (w.Code == code) return w;
            return null;
        }

        // 4B.1
        [Fact]
        public void TeachingRules_ComeFromContent_AndTeachingNowIsThePlayerBand()
        {
            GameSession s = new GameSession(Content, 1, "normal");
            RulesText r = new RulesText(s);
            EducationParams e = Colony.IO.EducationParamFile.Read(Path.Combine(Content, "education.json"));
            Colony.Core.Skills.FormalEducationParams f = Colony.IO.FormalEducationParamFile.Read(Path.Combine(Content, "formal_education.json"));
            Assert.Contains("at least " + e.TeacherMinYears + " years", r.TeachingRules);
            Assert.Contains("skill " + e.TeacherMinSkill + " or more", r.TeachingRules);
            Assert.Contains(f.TeacherMinSkill + " or more for qualification courses", r.TeachingRules);
            Assert.Contains("not be the only worker in their job", r.TeachingRules);
            Assert.DoesNotContain("because", r.TeachingRules);   // 规则说明，不断言原因
            s.StepDays(30);
            int band = s.Simulation.Player.Get<EducationPlayerView>().TeachingBand;
            Assert.Equal(band == EducationPlayerView.BandNone, r.NobodyTeaching);
            Assert.Equal(band == EducationPlayerView.BandNone ? "none" : band == EducationPlayerView.BandSome ? "some" : "many", r.TeachingNow);
        }

        // 4B.2
        [Fact]
        public void WinterWarning_AtMostOncePerAutumn_DismissibleUntilNextAutumn()
        {
            GameSession s = new GameSession(Content, 2, "hard");
            ManagementController m = new ManagementController(s);
            SettlementView v = new SettlementView(s, new ResidentView(s), SettlementView.LoadUiParams(Content));
            v.AttachManagement(m);
            s.StepDays(185);
            Assert.NotNull(Find(v, "fuel_winter"));
            Assert.True(SettlementView.IsDismissible("fuel_winter"));
            Assert.False(SettlementView.IsDismissible("fuel_low"));
            Assert.True(v.Dismiss("fuel_winter"));
            Assert.Null(Find(v, "fuel_winter"));
            for (int d = 0; d < 80; d++) { s.StepDays(1); Assert.Null(Find(v, "fuel_winter")); }   // 这个秋季不再出现
            s.StepDays(360 - 80);                                                                  // 下一个秋季
            Assert.Equal(Season.Autumn, s.Simulation.Time.Season);
            Assert.NotNull(Find(v, "fuel_winter"));
        }

        [Fact]
        public void WinterWarning_OnceItEndsItDoesNotComeBackThatAutumn()
        {
            GameSession s = new GameSession(Content, 2, "hard");
            ManagementController m = new ManagementController(s);
            SettlementView v = new SettlementView(s, new ResidentView(s), SettlementView.LoadUiParams(Content));
            v.AttachManagement(m);
            s.StepDays(185);
            Assert.NotNull(Find(v, "fuel_winter"));
            for (int i = 0; i < 8 && Find(v, "fuel_winter") != null; i++) { m.OrderFuel(50); s.StepTicks(1); }
            Assert.Null(Find(v, "fuel_winter"));
            for (int d = 0; d < 80; d++) { s.StepDays(1); Assert.Null(Find(v, "fuel_winter")); }
        }

        // 4B.3
        [Fact]
        public void CrewShortfall_StatesRecipeCrewVersusJobTarget()
        {
            GameSession s = new GameSession(Content, 1, "normal");
            RulesText r = new RulesText(s);
            string mining = r.CrewShortfall(Job.Mining, 1);
            Assert.Contains("Quarry stone needs 2 workers; job target is 1.", mining);
            Assert.Contains("Dig clay needs 2 workers; job target is 1.", mining);
            Assert.Equal("", r.CrewShortfall(Job.Mining, 2));
            Assert.Equal("", r.CrewShortfall(Job.Forestry, 3));
            Assert.Contains("Gather fiber needs 2 workers", r.CrewShortfall(Job.Textile, 1));
        }

        // 4B.4
        [Fact]
        public void StorageFull_WarningAppearsWhenTheFuelContainerPassesTheThreshold()
        {
            GameSession s = new GameSession(Content, 22, "hard");
            ManagementController m = new ManagementController(s);
            SettlementView v = new SettlementView(s, new ResidentView(s), SettlementView.LoadUiParams(Content));
            v.AttachManagement(m);
            Assert.Null(Find(v, "storage_fuel_full"));
            int threshold = v.Ui.Warning.StorageFullPermille;
            bool seen = false;
            for (int d = 0; d < 900 && !seen; d++)
            {
                if (!m.FuelOrderPending && m.QueuedFuelBatches < 30) m.OrderFuel(30);
                s.StepDays(1);
                v.Refresh();
                SettlementWarning w = Find(v, "storage_fuel_full");
                Assert.Equal(v.FuelContainerPermille >= threshold, w != null);
                if (w != null) { seen = true; Assert.Contains("Fuel may not fit", w.Detail); }
            }
            Assert.True(seen, "constant fuel orders fill the fuel container (diagnosis 004: about 2974 of 3000)");
        }

        // 4B.5
        [Fact]
        public void SpeedMultipliers_AreFixedAt_0_1_2_5_10()
        {
            Assert.Equal(new[] { 0, 1, 2, 5, 10 }, new[] { SimSpeeds.Multiplier(SimSpeed.Paused), SimSpeeds.Multiplier(SimSpeed.X1), SimSpeeds.Multiplier(SimSpeed.X2), SimSpeeds.Multiplier(SimSpeed.X5), SimSpeeds.Multiplier(SimSpeed.X10) });
            Assert.Contains("SpeedMultipliers", File.ReadAllText(RepoPaths.Combine("docs", "PROJECT_FACTS.md")));
        }

        // 4B.6
        /// <summary>
        /// Oracle 引用棘轮：Runtime 与 Unity 脚本里引用 Oracle 视图的行数（含 "Oracle.Get&lt;" 或 "OracleView" 的行）不得超过 2026-11-28 的数值；
        /// 不在表里的文件（新文件）必须为 0。以后迁移旧引用时把数值调低。
        /// </summary>
        [Fact]
        public void OracleReferences_DoNotGrow()
        {
            Dictionary<string, int> ceiling = new Dictionary<string, int>
            {
                { "src/Colony.Runtime/GameSession.cs", 2 },
                { "src/Colony.Runtime/ManagementController.cs", 6 },
                { "src/Colony.Runtime/ResidentView.cs", 6 },
                { "src/Colony.Runtime/SettlementView.cs", 16 },
                { "src/Colony.Runtime/WorldView.cs", 4 },
                { "unity/Assets/Scripts/Debug/GuiTestBridge.cs", 3 },
                { "unity/Assets/Scripts/Debug/RuntimeSelfTest.cs", 10 },
                { "unity/Assets/Scripts/Runtime/RuntimeHost.cs", 1 },
            };
            Regex oracle = new Regex(@"Oracle\.Get<|OracleView");
            List<string> files = new List<string>();
            files.AddRange(Directory.GetFiles(RepoPaths.Combine("src", "Colony.Runtime"), "*.cs", SearchOption.AllDirectories));
            files.AddRange(Directory.GetFiles(RepoPaths.Combine("unity", "Assets", "Scripts"), "*.cs", SearchOption.AllDirectories));
            int checkedFiles = 0;
            foreach (string path in files)
            {
                if (path.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar) || path.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar)) continue;
                string rel = path.Substring(RepoPaths.Combine("").Length).TrimStart('/', '\\').Replace('\\', '/');
                int count = 0;
                foreach (string line in File.ReadAllLines(path)) if (oracle.IsMatch(line)) count++;
                int max;
                if (!ceiling.TryGetValue(rel, out max)) max = 0;
                Assert.True(count <= max, rel + " references Oracle on " + count + " lines (ceiling " + max + ")");
                checkedFiles++;
            }
            Assert.True(checkedFiles > 15);
        }
    }
}
