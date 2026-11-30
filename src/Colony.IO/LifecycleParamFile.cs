using System.Collections.Generic;
using Colony.Core.Lifecycle;
using Newtonsoft.Json.Linq;

namespace Colony.IO
{
    /// <summary>生命周期参数文件（lifecycle.json）的读取与登记。全部是游戏设计参数（暂定值）。</summary>
    public static class LifecycleParamFile
    {
        private const string Prefix = "lifecycle";

        public static string[] RegisteredPaths()
        {
            string[] paths = new string[LifecycleParams.Count];
            for (int i = 0; i < paths.Length; i++) paths[i] = Prefix + "." + LifecycleParams.Names[i];
            return paths;
        }

        public static List<string> LeafPaths(JObject root)
        {
            return ParamJson.Leaves(Prefix, root);
        }

        public static LifecycleParams Read(string path)
        {
            return Parse(ParamJson.ReadObject(path));
        }

        public static LifecycleParams Parse(JObject root)
        {
            ParamJson.RequireRegistered(Prefix, root, RegisteredPaths());
            LifecycleParams p = new LifecycleParams();
            for (int i = 0; i < LifecycleParams.Count; i++)
            {
                string name = LifecycleParams.Names[i];
                int dot = name.IndexOf('.');
                p.V[i] = ParamJson.GetInt(Prefix, root, name.Substring(0, dot), name.Substring(dot + 1));
            }
            p.Validate();
            return p;
        }
    }
}
