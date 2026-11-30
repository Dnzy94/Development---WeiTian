using System.IO;
using System.Text;
using Colony.IO;
using Newtonsoft.Json.Linq;

namespace Colony.Tests
{
    /// <summary>
    /// 技术测试的数据来源。只读 tests/Fixtures：冻结的参数（params_v0）与参考模型的预期输出（expected_v0）。
    /// 绝不读取 content/world|climate|water|land.json —— 那是游戏设计与平衡调整的地方（见 ADR-0012 与 FixtureIsolationTests）。
    /// </summary>
    internal static class FixtureData
    {
        public static string ParamsDir
        {
            get { return RepoPaths.Combine("tests", "Fixtures", "params_v0"); }
        }

        public static string ExpectedDir
        {
            get { return RepoPaths.Combine("tests", "Fixtures", "expected_v0"); }
        }

        public static ParamFiles Params()
        {
            return ParamFiles.Read(ParamsDir);
        }

        public static JObject Expected(string fileName)
        {
            string text = File.ReadAllText(Path.Combine(ExpectedDir, fileName), Encoding.UTF8);
            return JObject.Parse(text);
        }
    }
}
