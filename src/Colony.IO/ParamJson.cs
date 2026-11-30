using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Newtonsoft.Json.Linq;

namespace Colony.IO
{
    /// <summary>
    /// 单文件参数（只有「分区.键」两层整数）的读取辅助：登记校验与取值。
    /// 供 S3b 之后新增的参数文件（needs、health）共用；ParamFiles / ParamCatalog（冻结的 87 项）与 PopulationParamFile（S3a 冻结）不使用也不改动它。
    /// </summary>
    internal static class ParamJson
    {
        public static JObject ReadObject(string path)
        {
            string text = File.ReadAllText(path, Encoding.UTF8);
            JObject root = JToken.Parse(text) as JObject;
            if (root == null) throw new InvalidDataException(path + " 的顶层必须是对象");
            return root;
        }

        public static List<string> Leaves(string prefix, JObject root)
        {
            List<string> output = new List<string>();
            AddLeaves(prefix, root, output);
            return output;
        }

        private static void AddLeaves(string prefix, JToken node, List<string> output)
        {
            JObject obj = node as JObject;
            if (obj != null)
            {
                foreach (JProperty property in obj.Properties()) AddLeaves(prefix + "." + property.Name, property.Value, output);
            }
            else
            {
                output.Add(prefix);
            }
        }

        /// <summary>文件里的每个参数都必须已登记，登记的每个参数都必须在文件里出现。</summary>
        public static void RequireRegistered(string prefix, JObject root, string[] registered)
        {
            List<string> leaves = Leaves(prefix, root);
            for (int i = 0; i < leaves.Count; i++)
            {
                if (Array.IndexOf(registered, leaves[i]) < 0) throw new InvalidDataException(prefix + ".json 里有没有登记的参数: " + leaves[i]);
            }
            for (int i = 0; i < registered.Length; i++)
            {
                if (!leaves.Contains(registered[i])) throw new InvalidDataException(prefix + ".json 缺少登记的参数: " + registered[i]);
            }
        }

        public static int GetInt(string prefix, JObject root, string section, string key)
        {
            JObject s = root[section] as JObject;
            JToken token = s == null ? null : s[key];
            string what = prefix + "." + section + "." + key;
            if (token == null || token.Type != JTokenType.Integer) throw new InvalidDataException("参数必须是整数: " + what);
            long value = token.Value<long>();
            if (value < int.MinValue || value > int.MaxValue) throw new InvalidDataException("参数超出 int 范围: " + what);
            return (int)value;
        }
    }
}
