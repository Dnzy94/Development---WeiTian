using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Colony.Core.Agriculture;
using Colony.Core.Kernel;
using Colony.Core.Population;
using Colony.Core.Workforce;
using Newtonsoft.Json.Linq;

namespace Colony.IO
{
    /// <summary>
    /// U5 开局规模预设（content/start_presets.json）：Easy / Normal / Hard。
    /// 每档只覆盖三类**开局配置**参数，不改变任何模拟规则：
    /// - 开局人口（population.initial.count_min = count_max = N；之后照常出生、死亡、增长）；
    /// - 开局库存（agriculture.stock.*，覆盖文件里给出的资源，未给出的保持 agriculture.json）；
    /// - 默认岗位目标（workforce.jobN.default_quota）。
    /// "legacy" = 不覆盖（content/*.json 原值，开局人口 20–30 随机）——U0–U5 的旧存档与旧测试都用它。
    /// 数值为 Provisional / Not User Frozen，由 U5 的 preset 实验校准。
    /// </summary>
    public sealed class StartPreset
    {
        public const string Legacy = "legacy";

        public string Name = Legacy;
        public string Label = "Legacy";
        public string Description = "";
        /// <summary>0 = 不覆盖。</summary>
        public int Population;
        /// <summary>资源编号 → 千分单位；只含覆盖的资源。</summary>
        public readonly Dictionary<int, long> Stock = new Dictionary<int, long>();
        /// <summary>下标 1..Job.Count；null = 不覆盖。</summary>
        public int[] Quota;

        public bool IsLegacy { get { return Name == Legacy; } }

        public static StartPreset LegacyPreset() { return new StartPreset(); }

        /// <summary>开局年龄范围（年，含两端）；-1 = 不覆盖（population.json 原值）。</summary>
        public int AgeMinYears = -1, AgeMaxYears = -1;

        public void ApplyTo(PopulationParams p)
        {
            if (Population > 0) { p.CountMin = Population; p.CountMax = Population; }
            if (AgeMinYears >= 0) p.AgeMinYears = AgeMinYears;
            if (AgeMaxYears >= 0) p.AgeMaxYears = AgeMaxYears;
            p.Validate();
        }

        public void ApplyTo(AgricultureParams p)
        {
            foreach (KeyValuePair<int, long> kv in Stock) p.InitialStock[kv.Key] = kv.Value;
            p.Validate();
        }

        public void ApplyTo(WorkforceParams p)
        {
            if (Quota == null) return;
            for (int j = 1; j <= Job.Count; j++) p.DefaultQuota[j - 1] = Quota[j];
            p.Validate();
        }

        public int TotalQuota { get { int s = 0; if (Quota != null) for (int j = 1; j <= Job.Count; j++) s += Quota[j]; return s; } }
    }

    public sealed class StartPresetSet
    {
        public string Default = "normal";
        public readonly List<StartPreset> Presets = new List<StartPreset>();

        public StartPreset Get(string name)
        {
            if (string.IsNullOrEmpty(name) || name == StartPreset.Legacy) return StartPreset.LegacyPreset();
            foreach (StartPreset p in Presets) if (p.Name == name) return p;
            throw new ArgumentException("未知开局预设: " + name);
        }
    }

    public static class StartPresetFile
    {
        public const string FileName = "start_presets.json";
        private static readonly string[] JobKeys = { "", "farming", "forestry", "mining", "crafting", "textile", "cooking" };

        public static bool Exists(string contentDirectory) { return File.Exists(Path.Combine(contentDirectory, FileName)); }

        public static StartPresetSet Read(string contentDirectory)
        {
            return Parse(JObject.Parse(File.ReadAllText(Path.Combine(contentDirectory, FileName), Encoding.UTF8)));
        }

        /// <summary>按名字读取一个预设；"legacy" 或空 = 不覆盖。</summary>
        public static StartPreset Load(string contentDirectory, string name)
        {
            if (string.IsNullOrEmpty(name) || name == StartPreset.Legacy) return StartPreset.LegacyPreset();
            return Read(contentDirectory).Get(name);
        }

        public static StartPresetSet Parse(JObject root)
        {
            StartPresetSet set = new StartPresetSet();
            foreach (JProperty top in root.Properties())
            {
                if (top.Name == "default") { set.Default = (string)top.Value; continue; }
                if (top.Name != "presets") throw new InvalidDataException("start_presets：未知字段 " + top.Name);
                foreach (JProperty pp in ((JObject)top.Value).Properties())
                {
                    StartPreset p = new StartPreset();
                    p.Name = pp.Name;
                    if (p.Name == StartPreset.Legacy) throw new InvalidDataException("start_presets：legacy 是保留名");
                    foreach (JProperty f in ((JObject)pp.Value).Properties())
                    {
                        switch (f.Name)
                        {
                            case "label": p.Label = (string)f.Value; break;
                            case "description": p.Description = (string)f.Value; break;
                            case "population": p.Population = (int)f.Value; break;
                            case "age_min_years": p.AgeMinYears = (int)f.Value; break;
                            case "age_max_years": p.AgeMaxYears = (int)f.Value; break;
                            case "stock":
                                foreach (JProperty s in ((JObject)f.Value).Properties())
                                {
                                    int k = -1;
                                    for (int i = 0; i < ResourceKind.Count; i++) if (StorageParamFile.ResourceName(i) == s.Name) k = i;
                                    if (k < 0) throw new InvalidDataException("start_presets." + p.Name + ".stock：未知或不可设定的资源 " + s.Name);
                                    p.Stock[k] = (long)s.Value;
                                }
                                break;
                            case "quota":
                                p.Quota = new int[Job.Count + 1];
                                bool[] seen = new bool[Job.Count + 1];
                                foreach (JProperty q in ((JObject)f.Value).Properties())
                                {
                                    int j = Array.IndexOf(JobKeys, q.Name);
                                    if (j < 1) throw new InvalidDataException("start_presets." + p.Name + ".quota：未知岗位 " + q.Name);
                                    p.Quota[j] = (int)q.Value;
                                    seen[j] = true;
                                }
                                for (int j = 1; j <= Job.Count; j++) if (!seen[j]) throw new InvalidDataException("start_presets." + p.Name + ".quota：缺少岗位 " + JobKeys[j]);
                                break;
                            default: throw new InvalidDataException("start_presets." + p.Name + "：未知字段 " + f.Name);
                        }
                    }
                    if (p.Population < 1 || p.Population > 200) throw new InvalidDataException("start_presets." + p.Name + ".population 范围 1–200");
                    if (p.Quota == null) throw new InvalidDataException("start_presets." + p.Name + "：缺少 quota");
                    foreach (long v in p.Stock.Values) if (v < 0) throw new InvalidDataException("start_presets." + p.Name + ".stock 不能为负");
                    set.Presets.Add(p);
                }
            }
            set.Get(set.Default); // 默认必须存在
            return set;
        }
    }
}
