using System.Collections.Generic;
using Colony.Core.Records;
using Newtonsoft.Json.Linq;

namespace Colony.IO
{
    /// <summary>
    /// 记录参数文件（records.json）的读取与登记。独立于 ParamFiles / ParamCatalog（冻结）。
    /// 全部是游戏设计参数（暂定值，不是最终设计）。
    /// </summary>
    public static class RecordsParamFile
    {
        private const string Prefix = "records";
        private static readonly string[] EventNames = new string[] { "flood", "onset", "recovery", "grievance" };

        private static readonly string[] Paths = BuildPaths();

        private static string[] BuildPaths()
        {
            List<string> paths = new List<string>();
            paths.Add("records.relationships.kin_min");
            paths.Add("records.relationships.kin_max");
            paths.Add("records.relationships.neighbor_min");
            paths.Add("records.relationships.neighbor_max");
            paths.Add("records.relationships.friend_chance_permille");
            paths.Add("records.relationships.friend_min");
            paths.Add("records.relationships.friend_max");
            paths.Add("records.events.flood_severity_cells");
            paths.Add("records.memory.cap");
            paths.Add("records.memory.firsthand_conf_min");
            paths.Add("records.memory.firsthand_conf_max");
            paths.Add("records.memory.heard_conf_min");
            paths.Add("records.memory.heard_conf_max");
            paths.Add("records.memory.tradition_conf_min");
            paths.Add("records.memory.tradition_conf_max");
            paths.Add("records.memory.heard_emotion_permille");
            for (int t = 0; t < EventNames.Length; t++)
            {
                paths.Add("records.memory.emotion_" + EventNames[t]);
                paths.Add("records.memory.loss_" + EventNames[t]);
            }
            paths.Add("records.stories.cap");
            return paths.ToArray();
        }

        public static string[] RegisteredPaths()
        {
            return (string[])Paths.Clone();
        }

        public static List<string> LeafPaths(JObject root)
        {
            return ParamJson.Leaves(Prefix, root);
        }

        public static RecordsParams Read(string path)
        {
            return Parse(ParamJson.ReadObject(path));
        }

        public static RecordsParams Parse(JObject root)
        {
            ParamJson.RequireRegistered(Prefix, root, Paths);
            RecordsParams p = new RecordsParams();
            p.KinMin = G(root, "relationships", "kin_min");
            p.KinMax = G(root, "relationships", "kin_max");
            p.NeighborMin = G(root, "relationships", "neighbor_min");
            p.NeighborMax = G(root, "relationships", "neighbor_max");
            p.FriendChancePermille = G(root, "relationships", "friend_chance_permille");
            p.FriendMin = G(root, "relationships", "friend_min");
            p.FriendMax = G(root, "relationships", "friend_max");
            p.FloodSeverityCells = G(root, "events", "flood_severity_cells");
            p.MemoryCap = G(root, "memory", "cap");
            p.FirsthandConfMin = G(root, "memory", "firsthand_conf_min");
            p.FirsthandConfMax = G(root, "memory", "firsthand_conf_max");
            p.HeardConfMin = G(root, "memory", "heard_conf_min");
            p.HeardConfMax = G(root, "memory", "heard_conf_max");
            p.TraditionConfMin = G(root, "memory", "tradition_conf_min");
            p.TraditionConfMax = G(root, "memory", "tradition_conf_max");
            p.HeardEmotionPermille = G(root, "memory", "heard_emotion_permille");
            for (int t = 0; t < EventNames.Length; t++)
            {
                p.EmotionPermille[t] = G(root, "memory", "emotion_" + EventNames[t]);
                p.LossPermille[t] = G(root, "memory", "loss_" + EventNames[t]);
            }
            p.StoryCap = G(root, "stories", "cap");
            p.Validate();
            return p;
        }

        private static int G(JObject root, string section, string key)
        {
            return ParamJson.GetInt(Prefix, root, section, key);
        }
    }
}
