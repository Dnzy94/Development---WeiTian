using System.Collections.Generic;
using Colony.Core.Skills;
using Newtonsoft.Json.Linq;

namespace Colony.IO
{
    /// <summary>S11.4 师徒参数文件（apprenticeship.json）。未登记、缺少、非整数都拒绝。</summary>
    public static class ApprenticeshipParamFile
    {
        private const string Prefix = "apprenticeship";

        private static readonly string[] Paths = new string[]
        {
            "apprenticeship.require.mentor_work",
            "apprenticeship.quality.crowd_decay_permille",
            "apprenticeship.work.workshop_assist_permille"
        };

        public static string[] RegisteredPaths() { return (string[])Paths.Clone(); }

        public static List<string> LeafPaths(JObject root) { return ParamJson.Leaves(Prefix, root); }

        public static ApprenticeshipParams Read(string path) { return Parse(ParamJson.ReadObject(path)); }

        public static ApprenticeshipParams Parse(JObject root)
        {
            ParamJson.RequireRegistered(Prefix, root, Paths);
            ApprenticeshipParams p = new ApprenticeshipParams();
            p.RequireMentorWork = ParamJson.GetInt(Prefix, root, "require", "mentor_work");
            p.CrowdDecayPermille = ParamJson.GetInt(Prefix, root, "quality", "crowd_decay_permille");
            p.WorkshopAssistPermille = ParamJson.GetInt(Prefix, root, "work", "workshop_assist_permille");
            p.Validate();
            return p;
        }
    }
}
