using System.Collections.Generic;
using Colony.Core.Norms;
using Newtonsoft.Json.Linq;

namespace Colony.IO
{
    /// <summary>规范参数文件（norms.json）的读取与登记。全部是游戏设计参数（暂定值）。</summary>
    public static class NormParamFile
    {
        private const string Prefix = "norms";

        public static string[] RegisteredPaths()
        {
            string[] paths = new string[NormParams.Count];
            for (int i = 0; i < paths.Length; i++) paths[i] = Prefix + "." + NormParams.Names[i];
            return paths;
        }

        public static List<string> LeafPaths(JObject root)
        {
            return ParamJson.Leaves(Prefix, root);
        }

        public static NormParams Read(string path)
        {
            return Parse(ParamJson.ReadObject(path));
        }

        public static NormParams Parse(JObject root)
        {
            ParamJson.RequireRegistered(Prefix, root, RegisteredPaths());
            NormParams p = new NormParams();
            for (int i = 0; i < NormParams.Count; i++)
            {
                string name = NormParams.Names[i];
                int dot = name.IndexOf('.');
                p.V[i] = ParamJson.GetInt(Prefix, root, name.Substring(0, dot), name.Substring(dot + 1));
            }
            p.Validate();
            return p;
        }
    }
}
