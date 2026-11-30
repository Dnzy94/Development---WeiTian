using System.IO;
using Xunit;

namespace Colony.Tests
{
    /// <summary>
    /// 技术测试只读 tests/Fixtures（ADR-0012）。content/ 是游戏设计与平衡调整的地方，
    /// 这里自动保证没有任何测试文件读取 content/ 里的 world / climate / water / land 参数。
    /// （M0 的 ContentTests 读取 content/sim.json 与 pacing.json，它们不属于世界参数，不在此限。）
    /// </summary>
    public class FixtureIsolationTests
    {
        [Fact]
        public void NoTestReadsWorldParametersFromContent()
        {
            string dir = RepoPaths.Combine("tests", "Colony.Tests");
            string self = "FixtureIsolationTests.cs";
            string[] worldFiles = new string[] { "world.json", "climate.json", "water.json", "land.json" };
            System.Collections.Generic.List<string> violations = new System.Collections.Generic.List<string>();
            foreach (string path in Directory.GetFiles(dir, "*.cs", SearchOption.TopDirectoryOnly))
            {
                if (Path.GetFileName(path) == self) continue;
                string text = File.ReadAllText(path);
                if (!text.Contains("\"content\"")) continue;
                for (int i = 0; i < worldFiles.Length; i++)
                {
                    if (text.Contains("\"" + worldFiles[i] + "\"")) violations.Add(Path.GetFileName(path) + " 引用了 content 与 " + worldFiles[i]);
                }
            }
            Assert.True(violations.Count == 0, string.Join(System.Environment.NewLine, violations.ToArray()));
        }

        [Fact]
        public void FrozenParametersAndReferenceFixturesExist()
        {
            string[] names = new string[] { "world.json", "climate.json", "water.json", "land.json" };
            for (int i = 0; i < names.Length; i++)
            {
                Assert.True(File.Exists(Path.Combine(FixtureData.ParamsDir, names[i])), "缺少冻结参数 " + names[i]);
            }
            Assert.True(File.Exists(Path.Combine(FixtureData.ExpectedDir, "manifest.json")), "缺少 manifest.json");
            Assert.True(File.Exists(Path.Combine(FixtureData.ExpectedDir, "param_kinds.json")), "缺少 param_kinds.json");
        }
    }
}
