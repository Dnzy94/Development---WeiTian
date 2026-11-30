using System.Collections.Generic;
using Colony.Core.Workshop;
using Newtonsoft.Json.Linq;

namespace Colony.IO
{
    /// <summary>
    /// 工坊（生产框架）参数文件（workshop.json）的读取与登记。全部是游戏设计参数（暂定值，不是最终设计）。
    /// 原料与产物用资源编号（见 ResourceKind），没有原料写 -1。
    /// </summary>
    public static class WorkshopParamFile
    {
        private const string Prefix = "workshop";
        private static readonly string[] RecipeKeys = new string[] { "job", "min_skill", "workers", "days", "in1_kind", "in1_qty", "in2_kind", "in2_qty", "out_kind", "out_qty", "target" };

        private static readonly string[] Paths = BuildPaths();

        private static string[] BuildPaths()
        {
            List<string> paths = new List<string>();
            paths.Add("workshop.queue.cap");
            paths.Add("workshop.queue.max_batches_per_order");
            paths.Add("workshop.queue.order_timeout_days");
            for (int r = 0; r < Craft.Count; r++)
            {
                for (int k = 0; k < RecipeKeys.Length; k++) paths.Add("workshop.recipe" + r + "." + RecipeKeys[k]);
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

        public static WorkshopParams Read(string path)
        {
            return Parse(ParamJson.ReadObject(path));
        }

        public static WorkshopParams Parse(JObject root)
        {
            ParamJson.RequireRegistered(Prefix, root, Paths);
            WorkshopParams p = new WorkshopParams();
            p.QueueCap = G(root, "queue", "cap");
            p.MaxBatchesPerOrder = G(root, "queue", "max_batches_per_order");
            p.OrderTimeoutDays = G(root, "queue", "order_timeout_days");
            for (int r = 0; r < Craft.Count; r++)
            {
                string s = "recipe" + r;
                p.Job[r] = G(root, s, "job");
                p.MinSkill[r] = G(root, s, "min_skill");
                p.Workers[r] = G(root, s, "workers");
                p.Days[r] = G(root, s, "days");
                p.In1Kind[r] = G(root, s, "in1_kind");
                p.In1Qty[r] = G(root, s, "in1_qty");
                p.In2Kind[r] = G(root, s, "in2_kind");
                p.In2Qty[r] = G(root, s, "in2_qty");
                p.OutKind[r] = G(root, s, "out_kind");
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
