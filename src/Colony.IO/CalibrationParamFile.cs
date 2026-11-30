using System.Collections.Generic;
using Colony.Core.Outcome;
using Newtonsoft.Json.Linq;

namespace Colony.IO
{
    /// <summary>
    /// S10 校准参数文件（calibration.json）的读取与登记（ADR-0030）。独立于全部冻结的参数文件。
    /// 与其他参数文件一样：没有登记的键、缺少的键、非整数都拒绝。
    /// </summary>
    public static class CalibrationParamFile
    {
        private const string Prefix = "calibration";

        private static readonly string[] Paths = new string[]
        {
            "calibration.respiratory.aggravate_cold_01c"
        };

        public static string[] RegisteredPaths()
        {
            return (string[])Paths.Clone();
        }

        public static List<string> LeafPaths(JObject root)
        {
            return ParamJson.Leaves(Prefix, root);
        }

        public static CalibrationParams Read(string path)
        {
            return Parse(ParamJson.ReadObject(path));
        }

        public static CalibrationParams Parse(JObject root)
        {
            ParamJson.RequireRegistered(Prefix, root, Paths);
            CalibrationParams p = new CalibrationParams();
            p.RespiratoryAggravateCold01C = ParamJson.GetInt(Prefix, root, "respiratory", "aggravate_cold_01c");
            p.Validate();
            return p;
        }
    }
}
