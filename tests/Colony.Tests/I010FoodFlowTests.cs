using System.IO;
using System.Reflection;
using Colony.Core.Agriculture;
using Colony.Core.Observable;
using Colony.Core.Storage;
using Colony.Runtime;
using Xunit;

namespace Colony.Tests
{
    /// <summary>
    /// 指令 010 阶段 3：承载力提示。新只读视图 ResourceFlowPlayerView 读的是 ResourceModel 已有的累计值（已在存档与 StateHash 里），不新增状态。
    /// </summary>
    public class I010FoodFlowTests
    {
        private static string Content { get { return RepoPaths.Combine("content"); } }

        private static ResourceFlowPlayerView Flow(GameSession s) { return s.Simulation.Player.Get<ResourceFlowPlayerView>(); }

        [Fact]
        public void View_IsPlayerOnly_IntOnly_AndMatchesCoreTotals()
        {
            GameSession s = new GameSession(Content, 2, "normal");
            Assert.NotNull(Flow(s));
            Assert.Null(s.Simulation.Oracle.Get<ResourceFlowPlayerView>());
            foreach (MethodInfo m in typeof(ResourceFlowPlayerView).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            {
                Assert.True(m.ReturnType == typeof(int), m.Name);
                foreach (ParameterInfo a in m.GetParameters()) Assert.True(a.ParameterType == typeof(int), m.Name);
            }
            s.StepDays(300);   // 走过第一次收获
            StorageOracleView st = s.Simulation.Oracle.Get<StorageOracleView>();   // 测试里用 Oracle 核对
            for (int k = 0; k < ResourceKind.Count; k++)
            {
                Assert.Equal(st.Produced(k) / 1000, Flow(s).InTotal(k));
                Assert.Equal(st.Consumed(k) / 1000, Flow(s).OutTotal(k));
            }
            Assert.True(Flow(s).InTotal(ResourceKind.Food) > 0 && Flow(s).OutTotal(ResourceKind.Food) > 0);
            Assert.Equal(-1, Flow(s).InTotal(-1));
            Assert.Equal(-1, Flow(s).OutTotal(ResourceKind.Count));
        }

        [Fact]
        public void Reading_DoesNotChangeStateHashOrSaveBytes()
        {
            GameSession a = new GameSession(Content, 4, "hard"), b = new GameSession(Content, 4, "hard");
            FoodFlowView fa = new FoodFlowView(a);
            for (int d = 0; d < 60; d++)
            {
                a.StepDays(1); b.StepDays(1);
                fa.Refresh();
                int i, o; fa.Window(FoodFlowView.RecentDays, out i, out o);
                Assert.Equal(b.StateHash(), a.StateHash());
            }
            Assert.Equal(b.Save(), a.Save());
        }

        [Fact]
        public void Window_EqualsCoreDifference_AndRestartsAfterLoad()
        {
            GameSession s = new GameSession(Content, 6, "normal");
            FoodFlowView v = new FoodFlowView(s);
            v.Refresh();
            Assert.False(v.StartedAfterLoad);
            StorageOracleView st = s.Simulation.Oracle.Get<StorageOracleView>();
            long in10 = 0, out10 = 0;
            for (int d = 1; d <= 45; d++)
            {
                s.StepDays(1);
                v.Refresh();
                if (d == 15) { in10 = st.Produced(ResourceKind.Food) / 1000; out10 = st.Consumed(ResourceKind.Food) / 1000; }
            }
            int i, o;
            Assert.Equal(30, v.Window(30, out i, out o));
            st = s.Simulation.Oracle.Get<StorageOracleView>();
            Assert.Equal(st.Produced(ResourceKind.Food) / 1000 - in10, i);
            Assert.Equal(st.Consumed(ResourceKind.Food) / 1000 - out10, o);
            Assert.Equal(45, v.Window(360, out i, out o));   // 不足一年：显示实际天数
            Assert.StartsWith("Last 30 days: net ", v.RecentText());
            Assert.StartsWith("Last 45 days: in ", v.YearText());
            Assert.StartsWith("Since the start: in ", v.SinceStartText());

            byte[] save = s.Save();
            s.StepDays(3); v.Refresh();
            s.Load(save);
            Assert.True(v.StartedAfterLoad);
            Assert.Equal(0, v.Window(30, out i, out o));
            Assert.Equal("Recording starts today.", v.RecentText());
            int sinceIn = v.InSinceStart;
            Assert.Equal(s.Simulation.Oracle.Get<StorageOracleView>().Produced(ResourceKind.Food) / 1000, sinceIn);   // 开局以来的累计值在存档里，读档后仍准确
            for (int d = 0; d < 5; d++) { s.StepDays(1); v.Refresh(); }
            Assert.Equal(5, v.Window(30, out i, out o));
        }

        [Fact]
        public void NewSources_DoNotReferenceOracle()
        {
            foreach (string f in new[] { "FoodFlowView.cs", "UiText.cs", "DisplayNames.cs" })
            {
                string text = File.ReadAllText(RepoPaths.Combine("src", "Colony.Runtime", f));
                Assert.DoesNotContain("OracleView", text);
                Assert.DoesNotContain(".Oracle", text);
            }
            string core = File.ReadAllText(RepoPaths.Combine("src", "Colony.Core", "Observable", "ResourceFlowPlayerView.cs"));
            Assert.DoesNotContain("OracleView", core);
            Assert.DoesNotContain(".Oracle", core);
        }
    }
}
