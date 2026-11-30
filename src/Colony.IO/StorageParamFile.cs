using System.Collections.Generic;
using Colony.Core.Agriculture;
using Colony.Core.Storage;
using Newtonsoft.Json.Linq;

namespace Colony.IO
{
    /// <summary>
    /// 仓储参数文件（storage.json）的读取与登记。独立于 ParamFiles / ParamCatalog（冻结）。
    /// 全部是游戏设计参数（暂定值，不是最终设计）。容器位置固定 8 个，count 之后的位置被忽略（填 0）。
    /// </summary>
    public static class StorageParamFile
    {
        private const string Prefix = "storage";
        private static readonly string[] KindNames = new string[] { "food", "seed", "fuel", "timber", "fiber", "lumber", "cloth", "tools", "clothing", "stone", "clay", "preserved", "brick" };
        /// <summary>资源种类在内容文件里的名称（food、seed、fuel……），供驱动层显示。不改变任何读取规则。</summary>
        public static string ResourceName(int kind)
        {
            if (kind < 0 || kind >= KindNames.Length) throw new System.ArgumentOutOfRangeException("kind");
            return KindNames[kind];
        }

        public static int ResourceNameCount { get { return KindNames.Length; } }

        private static readonly string[] ExtraNames = new string[] { "stone", "clay", "preserved", "brick" };
        private static readonly string[] ContainerKeys = new string[] { "accept_mask", "capacity", "spoil_factor_permille" };

        private static readonly string[] Paths = BuildPaths();

        private static string[] BuildPaths()
        {
            List<string> paths = new List<string>();
            paths.Add("storage.containers.count");
            for (int c = 0; c < StorageParams.MaxContainers; c++)
            {
                for (int k = 0; k < ContainerKeys.Length; k++) paths.Add("storage.container" + c + "." + ContainerKeys[k]);
            }
            for (int k = 0; k < KindNames.Length; k++) paths.Add("storage.spoil." + KindNames[k]);
            for (int k = 0; k < ExtraNames.Length; k++) paths.Add("storage.stock." + ExtraNames[k]);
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

        public static StorageParams Read(string path)
        {
            return Parse(ParamJson.ReadObject(path));
        }

        public static StorageParams Parse(JObject root)
        {
            ParamJson.RequireRegistered(Prefix, root, Paths);
            StorageParams p = new StorageParams();
            p.ContainerCount = G(root, "containers", "count");
            for (int c = 0; c < StorageParams.MaxContainers; c++)
            {
                string s = "container" + c;
                p.AcceptMask[c] = G(root, s, "accept_mask");
                p.Capacity[c] = G(root, s, "capacity");
                p.SpoilFactorPermille[c] = G(root, s, "spoil_factor_permille");
            }
            for (int k = 0; k < KindNames.Length; k++) p.SpoilBase10k[k] = G(root, "spoil", KindNames[k]);
            for (int k = 0; k < ExtraNames.Length; k++) p.ExtraStock[k] = G(root, "stock", ExtraNames[k]);
            p.Validate();
            return p;
        }

        private static int G(JObject root, string section, string key)
        {
            return ParamJson.GetInt(Prefix, root, section, key);
        }
    }
}
