using System.Collections.Generic;
using Colony.Core.Education;
using Newtonsoft.Json.Linq;

namespace Colony.IO
{
    /// <summary>教育参数文件（education.json）的读取与登记。全部是游戏设计参数（暂定值）。</summary>
    public static class EducationParamFile
    {
        private const string Prefix = "education";

        public static string[] RegisteredPaths()
        {
            string[] paths = new string[EducationParams.Count];
            for (int i = 0; i < paths.Length; i++) paths[i] = Prefix + "." + EducationParams.Names[i];
            return paths;
        }

        public static List<string> LeafPaths(JObject root)
        {
            return ParamJson.Leaves(Prefix, root);
        }

        public static EducationParams Read(string path)
        {
            return Parse(ParamJson.ReadObject(path));
        }

        public static EducationParams Parse(JObject root)
        {
            ParamJson.RequireRegistered(Prefix, root, RegisteredPaths());
            EducationParams p = new EducationParams();
            for (int i = 0; i < EducationParams.Count; i++)
            {
                string name = EducationParams.Names[i];
                int dot = name.IndexOf('.');
                p.V[i] = ParamJson.GetInt(Prefix, root, name.Substring(0, dot), name.Substring(dot + 1));
            }
            p.Validate();
            return p;
        }
    }
}
