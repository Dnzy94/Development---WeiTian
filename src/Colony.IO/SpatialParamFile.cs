using System.Collections.Generic;
using Colony.Core.Spatial;
using Newtonsoft.Json.Linq;

namespace Colony.IO
{
    /// <summary>空间参数文件（spatial.json）的读取与登记。全部是游戏设计参数（暂定值，不是最终设计）。容器位置固定 8 个，工作点固定 6 个（岗位 1 到 6）。</summary>
    public static class SpatialParamFile
    {
        private const string Prefix = "spatial";
        private static readonly string[] Paths = BuildPaths();

        private static string[] BuildPaths()
        {
            List<string> paths = new List<string>();
            paths.Add("spatial.center.x");
            paths.Add("spatial.center.y");
            for (int c = 0; c < SpatialParams.MaxContainers; c++)
            {
                paths.Add("spatial.container" + c + ".dx");
                paths.Add("spatial.container" + c + ".dy");
            }
            for (int j = 1; j <= SpatialParams.Jobs; j++)
            {
                paths.Add("spatial.work" + j + ".dx");
                paths.Add("spatial.work" + j + ".dy");
            }
            paths.Add("spatial.match.distance_weight");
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

        public static SpatialParams Read(string path)
        {
            return Parse(ParamJson.ReadObject(path));
        }

        public static SpatialParams Parse(JObject root)
        {
            ParamJson.RequireRegistered(Prefix, root, Paths);
            SpatialParams p = new SpatialParams();
            p.CenterX = G(root, "center", "x");
            p.CenterY = G(root, "center", "y");
            for (int c = 0; c < SpatialParams.MaxContainers; c++)
            {
                p.ContainerDx[c] = G(root, "container" + c, "dx");
                p.ContainerDy[c] = G(root, "container" + c, "dy");
            }
            for (int j = 0; j < SpatialParams.Jobs; j++)
            {
                p.WorkDx[j] = G(root, "work" + (j + 1), "dx");
                p.WorkDy[j] = G(root, "work" + (j + 1), "dy");
            }
            p.DistanceWeight = G(root, "match", "distance_weight");
            p.Validate();
            return p;
        }

        private static int G(JObject root, string section, string key)
        {
            return ParamJson.GetInt(Prefix, root, section, key);
        }
    }
}
