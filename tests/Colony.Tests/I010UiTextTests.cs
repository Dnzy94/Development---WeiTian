using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Colony.Runtime;
using Xunit;

namespace Colony.Tests
{
    /// <summary>指令 010 阶段 4：字符串表（第一步）。</summary>
    public class I010UiTextTests
    {
        [Fact]
        public void EnglishAndChinese_HaveTheSameKeys_AndNoEmptyEntries()
        {
            HashSet<string> en = new HashSet<string>(UiText.Keys(UiText.English)), zh = new HashSet<string>(UiText.Keys(UiText.Chinese));
            Assert.Empty(en.Except(zh));
            Assert.Empty(zh.Except(en));
            foreach (string k in en) { Assert.False(string.IsNullOrEmpty(UiText.En[k]), k); Assert.False(string.IsNullOrEmpty(UiText.Zh[k]), k); }
        }

        [Fact]
        public void Placeholders_MatchBetweenLanguages()
        {
            Regex ph = new Regex(@"\{(\d+)\}");
            foreach (string k in UiText.Keys(UiText.English))
            {
                string a = string.Join(",", ph.Matches(UiText.En[k]).Cast<Match>().Select(m => m.Value).Distinct().OrderBy(x => x));
                string b = string.Join(",", ph.Matches(UiText.Zh[k]).Cast<Match>().Select(m => m.Value).Distinct().OrderBy(x => x));
                Assert.True(a == b, k + ": en {" + a + "} zh {" + b + "}");
            }
        }

        /// <summary>缺键测试：代码里写死的每个键（UiText.T / F / Msg / Format 的字面量）都在表里；动态键（岗位、死因、来访类型等）逐一核对。</summary>
        [Fact]
        public void EveryKeyUsedInCode_ExistsInBothTables()
        {
            Regex use = new Regex(@"UiText\.(?:T|F|Msg)\(\s*""([^""]+)""|UiText\.(?:T|Format)\(\s*\w+\s*,\s*""([^""]+)""|(?:\?|:)\s*""([a-z0-9_]+\.[a-z0-9_.]+)""");
            List<string> files = new List<string>();
            files.AddRange(Directory.GetFiles(RepoPaths.Combine("src", "Colony.Runtime"), "*.cs", SearchOption.AllDirectories));
            files.AddRange(Directory.GetFiles(RepoPaths.Combine("unity", "Assets", "Scripts"), "*.cs", SearchOption.AllDirectories));
            int used = 0;
            foreach (string f in files)
            {
                if (f.Contains("obj") && f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar)) continue;
                if (f.EndsWith("UiText.cs")) continue;
                foreach (Match m in use.Matches(File.ReadAllText(f)))
                {
                    string key = m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Success ? m.Groups[2].Value : m.Groups[3].Value;
                    if (!key.Contains(".") || key.EndsWith(".")) continue;
                    if (key.StartsWith("kind.") && !key.EndsWith(".one") && !key.EndsWith(".many")) { Assert.Contains(key + ".one", UiText.En.Keys); Assert.Contains(key + ".many", UiText.En.Keys); used++; continue; }
                    if (key.Contains(".cs") || key.Contains(".json") || key.Contains(".png") || key.Contains(".txt") || key.Contains(".log")) continue;
                    if (!UiText.En.ContainsKey(key) && !char.IsLower(key[0])) continue;
                    Assert.True(UiText.En.ContainsKey(key), Path.GetFileName(f) + ": missing key " + key);
                    Assert.True(UiText.Zh.ContainsKey(key), Path.GetFileName(f) + ": missing zh key " + key);
                    used++;
                }
            }
            Assert.True(used > 60, "only " + used + " key uses found");
            // 动态键
            foreach (int job in new[] { 1, 2, 3, 4, 5, 6 }) { Assert.Contains("job." + WorldView.JobLabel(job), UiText.Zh.Keys); }
            foreach (int cause in new[] { Colony.Core.Lifecycle.Cause.Age, Colony.Core.Lifecycle.Cause.Disease, Colony.Core.Lifecycle.Cause.Malnutrition, Colony.Core.Lifecycle.Cause.Cold, Colony.Core.Lifecycle.Cause.Injury, Colony.Core.Lifecycle.Cause.Flood })
                Assert.Contains("cause." + SettlementView.CauseLabel(cause), UiText.Zh.Keys);
            for (int b = 0; b < 4; b++) { Assert.Contains("band4." + b, UiText.Zh.Keys); Assert.Contains("hardship." + b, UiText.Zh.Keys); }
        }

        [Fact]
        public void DefaultLanguageIsEnglish_AndDeferredTextFollowsTheRequestedLanguage()
        {
            Assert.Equal(UiText.English, UiText.Language);   // .NET 测试在英文下跑
            UiText.Loc m = UiText.Msg("feed.visitor_arrived", 2, VisitorView.KindMsg(Colony.Core.External.VisitorKind.Refugee, 2), VisitorView.ReasonMsg(Colony.Core.External.ArrivalReason.Famine));
            Assert.Equal("2 refugees arrived (fleeing famine). A decision is waiting.", m.In(UiText.English));
            Assert.Equal("2 名难民到来（逃荒）。等待你的决定。", m.In(UiText.Chinese));
            UiText.Loc list = UiText.List(new[] { UiText.Job(1), UiText.Job(2) });
            Assert.Equal("Farming, Forestry", list.In(UiText.English));
            Assert.Equal("农业、林业", list.In(UiText.Chinese));
            Assert.Equal("unknown.key.x", UiText.T(UiText.Chinese, "unknown.key.x"));   // 缺键：显示键本身（并计数）
        }
    }
}
