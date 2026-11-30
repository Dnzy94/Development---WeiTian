using System.Collections.Generic;
using Colony.Core.Production;
using Newtonsoft.Json.Linq;

namespace Colony.IO
{
    /// <summary>
    /// 生产参数文件（production.json）的读取与登记。独立于 ParamFiles / ParamCatalog（冻结）。
    /// 全部是游戏设计参数（暂定值，不是最终设计）。配方结构（原料与产物是什么）固定在代码里，这里只有数量、劳动与排产目标。
    /// </summary>
    public static class ProductionParamFile
    {
        private const string Prefix = "production";
        private static readonly string[] RecipeKeys = new string[] { "labor", "in1_qty", "in2_qty", "out_qty", "target" };

        private static readonly string[] Paths = BuildPaths();

        private static string[] BuildPaths()
        {
            List<string> paths = new List<string>();
            paths.Add("production.queue.cap");
            paths.Add("production.queue.max_batches_per_order");
            paths.Add("production.queue.order_timeout_days");
            for (int r = 0; r < Recipe.Count; r++)
            {
                for (int k = 0; k < RecipeKeys.Length; k++) paths.Add("production.recipe" + r + "." + RecipeKeys[k]);
            }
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

        public static ProductionParams Read(string path)
        {
            return Parse(ParamJson.ReadObject(path));
        }

        public static ProductionParams Parse(JObject root)
        {
            ParamJson.RequireRegistered(Prefix, root, Paths);
            ProductionParams p = new ProductionParams();
            p.QueueCap = G(root, "queue", "cap");
            p.MaxBatchesPerOrder = G(root, "queue", "max_batches_per_order");
            p.OrderTimeoutDays = G(root, "queue", "order_timeout_days");
            for (int r = 0; r < Recipe.Count; r++)
            {
                string s = "recipe" + r;
                p.Labor[r] = G(root, s, "labor");
                p.In1Qty[r] = G(root, s, "in1_qty");
                p.In2Qty[r] = G(root, s, "in2_qty");
                p.OutQty[r] = G(root, s, "out_qty");
                p.Target[r] = G(root, s, "target");
            }
            p.Validate();
            return p;
        }

        private static int G(JObject root, string section, string key)
        {
            return ParamJson.GetInt(Prefix, root, section, key);
        }
    }
}
