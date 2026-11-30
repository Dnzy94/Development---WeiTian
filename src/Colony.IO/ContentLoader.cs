using System;
using System.IO;
using System.Text;
using Colony.Core.Kernel;
using Newtonsoft.Json;

namespace Colony.IO
{
    /// <summary>
    /// 内容与调参加载。JSON 只放数值与列表；行为永远在 C# 里。
    /// 未知字段直接报错，防止调参文件里的拼写错误被悄悄忽略。
    /// </summary>
    public static class ContentLoader
    {
        private static JsonSerializerSettings CreateSettings()
        {
            JsonSerializerSettings settings = new JsonSerializerSettings();
            settings.MissingMemberHandling = MissingMemberHandling.Error;
            settings.ObjectCreationHandling = ObjectCreationHandling.Replace;
            return settings;
        }

        public static SimConfig ParseSimConfig(string json)
        {
            SimConfig config = JsonConvert.DeserializeObject<SimConfig>(json, CreateSettings());
            if (config == null) throw new InvalidDataException("sim 配置为空");
            config.Validate();
            return config;
        }

        public static PacingProfile ParsePacing(string json)
        {
            PacingProfile profile = JsonConvert.DeserializeObject<PacingProfile>(json, CreateSettings());
            if (profile == null) throw new InvalidDataException("pacing 配置为空");
            profile.Validate();
            return profile;
        }

        public static SimConfig LoadSimConfig(string path)
        {
            return ParseSimConfig(File.ReadAllText(path, Encoding.UTF8));
        }

        public static PacingProfile LoadPacing(string path)
        {
            return ParsePacing(File.ReadAllText(path, Encoding.UTF8));
        }
    }
}
