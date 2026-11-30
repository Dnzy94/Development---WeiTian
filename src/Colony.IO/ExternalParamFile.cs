using System.Collections.Generic;
using Colony.Core.External;
using Newtonsoft.Json.Linq;

namespace Colony.IO
{
    /// <summary>external参数文件（external.json）的读取与登记。全部是游戏设计参数（暂定值）。</summary>
    public static class ExternalParamFile
    {
        private const string Prefix = "external";

        public static string[] RegisteredPaths()
        {
            string[] paths = new string[ExternalParams.Count];
            for (int i = 0; i < paths.Length; i++) paths[i] = Prefix + "." + ExternalParams.Names[i];
            return paths;
        }

        public static List<string> LeafPaths(JObject root)
        {
            return ParamJson.Leaves(Prefix, root);
        }

        public static ExternalParams Read(string path)
        {
            return Parse(ParamJson.ReadObject(path));
        }

        public static ExternalParams Parse(JObject root)
        {
            ParamJson.RequireRegistered(Prefix, root, RegisteredPaths());
            ExternalParams p = new ExternalParams();
            for (int i = 0; i < ExternalParams.Count; i++)
            {
                string name = ExternalParams.Names[i];
                int dot = name.IndexOf('.');
                p.V[i] = ParamJson.GetInt(Prefix, root, name.Substring(0, dot), name.Substring(dot + 1));
            }
            p.Validate();
            return p;
        }
    }
}
