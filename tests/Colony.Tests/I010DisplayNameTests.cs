using System.Collections.Generic;
using System.Linq;
using Colony.Runtime;
using Xunit;
using Xunit.Abstractions;

namespace Colony.Tests
{
    /// <summary>
    /// 指令 010 阶段 2：居民显示名。名字只是显示标签（ADR-0044 第六节），由（种子，编号）决定，不进 Core、不进存档、不进 StateHash。
    /// </summary>
    public class I010DisplayNameTests
    {
        private readonly ITestOutputHelper _out;
        public I010DisplayNameTests(ITestOutputHelper output) { _out = output; }

        private static string Content { get { return RepoPaths.Combine("content"); } }

        [Fact]
        public void SameSeedAndId_GiveSameName_DifferentSeedsUsuallyDiffer()
        {
            int differ = 0;
            for (int id = 1; id <= 50; id++)
            {
                Assert.Equal(DisplayNames.Name(7, id), DisplayNames.Name(7, id));
                if (DisplayNames.Name(7, id) != DisplayNames.Name(8, id)) differ++;
            }
            Assert.True(differ >= 45, "only " + differ + " of 50 differ between seeds");
            Assert.Equal(DisplayNames.Name(7, 12) + "（#12）", DisplayNames.Label(7, 12));
        }

        [Fact]
        public void Names_UseOnlyTableCharacters_AndAvoidBlockedNames()
        {
            HashSet<string> sur = new HashSet<string>(DisplayNames.Surnames), giv = new HashSet<string>(DisplayNames.GivenChars);
            Assert.Equal(40, sur.Count);
            Assert.Equal(100, giv.Count);
            for (ulong seed = 1; seed <= 50; seed++)
                for (int id = 0; id < 80; id++)
                {
                    string n = DisplayNames.Name(seed, id);
                    Assert.InRange(n.Length, 2, 3);
                    Assert.Contains(n.Substring(0, 1), sur);
                    for (int k = 1; k < n.Length; k++) Assert.Contains(n.Substring(k, 1), giv);
                    Assert.DoesNotContain(n, DisplayNames.Blocked);
                }
        }

        [Fact]
        public void Names_DoNotChangeStateHashOrSaveBytes_AndSurviveLoad()
        {
            GameSession a = new GameSession(Content, 5, "normal"), b = new GameSession(Content, 5, "normal");
            a.StepDays(40); b.StepDays(40);
            List<string> before = new List<string>();
            for (int id = 0; id < 80; id++) before.Add(DisplayNames.Name(a.Seed, id));   // 只在 a 上取名字
            Assert.Equal(b.StateHash(), a.StateHash());
            byte[] sa = a.Save(), sb = b.Save();
            Assert.Equal(sb, sa);
            a.StepDays(10); b.StepDays(10);
            Assert.Equal(b.StateHash(), a.StateHash());

            GameSession c = new GameSession(Content, 5, "normal");
            c.Load(sa);
            Assert.Equal(a.Seed, c.Seed);
            for (int id = 0; id < 80; id++) Assert.Equal(before[id], DisplayNames.Name(c.Seed, id));
        }

        /// <summary>同一聚落内的重名率（统计 100 个种子 × 编号 0–69，人员表上限量级）。只要求低于 5%；具体数字写在汇报里。</summary>
        [Fact]
        public void DuplicateRate_WithinOneSettlement_IsLow()
        {
            int people = 0, sharing = 0, settlementsWithDup = 0;
            for (ulong seed = 1; seed <= 100; seed++)
            {
                List<string> names = new List<string>();
                for (int id = 0; id < 70; id++) names.Add(DisplayNames.Name(seed, id));
                int dupPeople = names.GroupBy(n => n).Where(g => g.Count() > 1).Sum(g => g.Count());
                people += names.Count; sharing += dupPeople;
                if (dupPeople > 0) settlementsWithDup++;
            }
            _out.WriteLine("people " + people + ", sharing a name " + sharing + " (" + (100.0 * sharing / people).ToString("0.00") + "%), settlements with any duplicate " + settlementsWithDup + "/100");
            Assert.True(sharing * 20 < people);
        }

        [Fact]
        public void HouseholdHistory_AndResidentPanel_ShowNameWithId()
        {
            GameSession s = new GameSession(Content, 3, "normal");
            s.StepDays(5);
            HouseholdHistoryView hv = new HouseholdHistoryView(s);
            HouseholdHistory hh = hv.Build(1);
            Assert.True(hh.Members.Count > 0);
            HouseholdMemberFacts m = hh.Members[0];
            string line = HouseholdHistoryView.Describe(m, s.Seed);
            Assert.StartsWith(DisplayNames.Name(s.Seed, m.Person) + "（#" + m.Person + "）", line);
            Assert.StartsWith("Resident #" + m.Person, HouseholdHistoryView.Describe(m));   // 旧重载不变
        }
    }
}
