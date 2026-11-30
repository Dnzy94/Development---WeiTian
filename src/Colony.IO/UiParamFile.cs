using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Newtonsoft.Json;

namespace Colony.IO
{
    /// <summary>
    /// U3 玩家界面参数（content/ui.json）。**只属于表现层**：主 HUD 显示哪些资源、警告阈值。
    /// 不进入 Core、不进入存档或 StateHash，改动它不会改变任何模拟结果。数值为 Provisional / Not User Frozen。
    /// </summary>
    public sealed class UiParams
    {
        [JsonProperty("hud", Required = Required.Always)] public UiHudParams Hud = new UiHudParams();
        [JsonProperty("warning", Required = Required.Always)] public UiWarningParams Warning = new UiWarningParams();
        /// <summary>U6-B：事件流。旧的 ui.json 没有这一节时用默认值。</summary>
        [JsonProperty("event_feed", Required = Required.Default)] public UiEventFeedParams EventFeed = new UiEventFeedParams();

        public void Validate()
        {
            if (Hud == null || Warning == null) throw new InvalidDataException("ui：缺少 hud 或 warning");
            if (Hud.PrimaryResources == null || Hud.PrimaryResources.Count == 0) throw new InvalidDataException("ui.hud.primary_resources 不能为空");
            foreach (string name in Hud.PrimaryResources)
                if (ResourceKindOf(name) < 0) throw new InvalidDataException("ui.hud.primary_resources：未知资源 " + name + "（必须是 Core 资源名）");
            if (Warning.FoodLowDays < 0 || Warning.FuelLowDays < 0) throw new InvalidDataException("ui.warning.*_low_days 不能为负");
            if (Warning.PopulationWindowDays < 1) throw new InvalidDataException("ui.warning.population_window_days 至少为 1");
            if (Warning.IdleInfoPermille < 0 || Warning.IdleInfoPermille > 1001) throw new InvalidDataException("ui.warning.idle_info_permille 范围 0–1001");
            if (EventFeed == null || EventFeed.MaxItems < 1 || EventFeed.MaxItems > 5000) throw new InvalidDataException("ui.event_feed.max_items 必须在 1–5000");
            if (Warning.StorageFullPermille < 0 || Warning.StorageFullPermille > 1000) throw new InvalidDataException("ui.warning.storage_full_permille 必须在 0–1000");
            if (Warning.WinterFuelPerPerson < 0) throw new InvalidDataException("ui.warning.winter_fuel_per_person 不能为负");
            if (Warning.UnstaffedCritical != 0 && Warning.UnstaffedCritical != 1) throw new InvalidDataException("ui.warning.unstaffed_critical 只能是 0 或 1");
        }

        /// <summary>按 Core 资源名称表查找资源编号；找不到返回 -1。</summary>
        public static int ResourceKindOf(string name)
        {
            for (int k = 0; k < StorageParamFile.ResourceNameCount; k++)
                if (StorageParamFile.ResourceName(k) == name) return k;
            return -1;
        }
    }

    public sealed class UiHudParams
    {
        /// <summary>主 HUD 常驻显示的资源（Core 资源名）。</summary>
        [JsonProperty("primary_resources", Required = Required.Always)] public List<string> PrimaryResources = new List<string>();
    }

    public sealed class UiWarningParams
    {
        /// <summary>食物库存少于"上一日实际用量 × 这么多天"时提示 Food is running low（0 = 关闭）。</summary>
        [JsonProperty("food_low_days", Required = Required.Always)] public int FoodLowDays;
        /// <summary>燃料同上。</summary>
        [JsonProperty("fuel_low_days", Required = Required.Always)] public int FuelLowDays;
        /// <summary>人口下降判断的窗口：最近这么多天内死亡多于出生。</summary>
        [JsonProperty("population_window_days", Required = Required.Always)] public int PopulationWindowDays;
        /// <summary>有岗位但上一日没真实开工的人数占在岗人数的千分比达到它时，给出 Info（1001 = 关闭）。</summary>
        [JsonProperty("idle_info_permille", Required = Required.Always)] public int IdleInfoPermille;
        /// <summary>U5：农业或伐木 0 人（或工作点暂停）时立即警告（1 = 开，0 = 关）。旧的 ui.json 没有这个字段时按开处理。</summary>
        [JsonProperty("unstaffed_critical", Required = Required.Default)] public int UnstaffedCritical = 1;
        /// <summary>U5.1：秋天燃料（库存 + 已排的燃料单）低于"人数 × 这个值"时提示为冬天备燃料。0 = 关闭。Provisional。</summary>
        [JsonProperty("winter_fuel_per_person", Required = Required.Default)] public int WinterFuelPerPerson = 13;
        /// <summary>U6-B 4B：放燃料的仓库容器占用达到这个千分比时提示燃料可能放不下（0 = 关闭）。Provisional。</summary>
        [JsonProperty("storage_full_permille", Required = Required.Default)] public int StorageFullPermille = 900;
    }

    public sealed class UiEventFeedParams
    {
        /// <summary>事件流最多保留的条数（最近的在前）。Provisional。</summary>
        [JsonProperty("max_items", Required = Required.Default)] public int MaxItems = 200;
    }

    public static class UiParamFile
    {
        public static UiParams Parse(string json)
        {
            JsonSerializerSettings settings = new JsonSerializerSettings();
            settings.MissingMemberHandling = MissingMemberHandling.Error;
            settings.ObjectCreationHandling = ObjectCreationHandling.Replace;
            UiParams p = JsonConvert.DeserializeObject<UiParams>(json, settings);
            if (p == null) throw new InvalidDataException("ui 配置为空");
            p.Validate();
            return p;
        }

        public static UiParams Read(string path) { return Parse(File.ReadAllText(path, Encoding.UTF8)); }
    }
}
