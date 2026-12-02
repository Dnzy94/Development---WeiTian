using System.Collections.Generic;
using System.Text;
using Colony.Core.Construction;
using Colony.Core.Workforce;

namespace Colony.Runtime
{
    /// <summary>
    /// C2 建造的只读视图与命令入口（Unity 的放置预览、工地显示都只用它）。合法性检查调用 Core 的同一套规则
    /// （ConstructionPlayerView.CheckBuilding / CheckRoad），这里只把结果翻译成文字；放置、暂停、取消都以命令进入 Core。
    /// </summary>
    public sealed class ConstructionView
    {
        /// <summary>建筑定义的英文键（与 content/construction.json 的 b0..b14 顺序一致；测试守护数量）。</summary>
        public static readonly string[] DefKeys =
        {
            "hut", "wood_house", "tile_house", "warehouse", "granary", "woodshed", "carpentry", "brick_kiln", "school",
            "logging_camp", "quarry", "clay_pit", "gathering_hut", "road", "bridge",
        };

        private readonly GameSession _session;

        public ConstructionView(GameSession session)
        {
            _session = session;
        }

        public GameSession Session { get { return _session; } }
        public ConstructionPlayerView Player { get { return _session.Simulation.Player.Get<ConstructionPlayerView>(); } }
        private WorkforcePlayerView Work { get { return _session.Simulation.Player.Get<WorkforcePlayerView>(); } }

        public static string DefKey(int def) { return def >= 0 && def < DefKeys.Length ? DefKeys[def] : "unknown"; }
        public static string DefName(int def) { return UiText.T("build.def." + DefKey(def)); }
        public static string StateName(int state) { return UiText.T("build.state." + state); }
        public static string MaterialName(int material) { return UiText.T("build.mat." + material); }

        /// <summary>界面上能选的建筑（普通建筑，不含道路与桥；道路用道路工具，桥由道路过水时自动生成）。</summary>
        public List<int> BuildableDefs()
        {
            List<int> list = new List<int>();
            ConstructionParams p = Player.Parameters;
            for (int d = 0; d < p.DefCount; d++) if (p.Kind[d] == BuildingKind.Building) list.Add(d);
            return list;
        }

        // ---------- 放置预览文字 ----------

        public static string ReasonText(int reasons)
        {
            List<string> parts = new List<string>();
            for (int b = 0; b < PlacementReason.Count; b++)
                if ((reasons & (1 << b)) != 0) parts.Add(UiText.T("build.reason." + PlacementReason.Key(1 << b)));
            return string.Join(UiText.T("build.sep"), parts.ToArray());
        }

        public static string WarningText(int warnings)
        {
            List<string> parts = new List<string>();
            if ((warnings & PlacementWarning.SlopeWarning) != 0) parts.Add(UiText.T("build.warn.slope"));
            if ((warnings & PlacementWarning.FloodRisk) != 0) parts.Add(UiText.T("build.warn.flood"));
            return string.Join(UiText.T("build.sep"), parts.ToArray());
        }

        /// <summary>预览的说明：建筑名、尺寸、材料、坡度、三色结果与原因。</summary>
        public string DescribePlacement(int def, PlacementResult r)
        {
            ConstructionParams p = Player.Parameters;
            StringBuilder sb = new StringBuilder();
            sb.Append(def >= 0 ? DefName(def) : UiText.T("build.def.road"));
            sb.Append("  ").Append(r.W).Append(" × ").Append(r.H);
            if (def >= 0) sb.Append("  ").Append(CostText(def));
            sb.Append("  ").Append(UiText.Format(UiText.Language, "build.slope", (r.SlopeMm / 1000.0).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)));
            if (def < 0) sb.Append("  ").Append(UiText.Format(UiText.Language, "build.road_lots", r.NewRoadLots, r.NewBridgeLots));
            sb.Append('\n');
            if (r.Status == PlacementStatus.Invalid) sb.Append(UiText.T("build.invalid")).Append(": ").Append(ReasonText(r.Reasons));
            else if (r.Status == PlacementStatus.Warning) sb.Append(UiText.T("build.warning")).Append(": ").Append(WarningText(r.Warnings));
            else sb.Append(UiText.T("build.valid"));
            return sb.ToString();
        }

        /// <summary>材料与施工量："木材 20、纤维 6，20 人日"（需要工具时注明）。</summary>
        public string CostText(int def)
        {
            ConstructionParams p = Player.Parameters;
            List<string> parts = new List<string>();
            for (int m = 0; m < BuildMaterial.Count; m++)
            {
                int u = p.MaterialUnits(def, m);
                if (u > 0) parts.Add(MaterialName(m) + " " + u);
            }
            string mats = parts.Count == 0 ? UiText.T("build.no_materials") : string.Join(UiText.T("build.sep"), parts.ToArray());
            string s = UiText.Format(UiText.Language, "build.cost", mats, p.WorkDays[def], p.Crew[def]);
            if (p.ToolsRequired[def] != 0) s += UiText.T("build.needs_tools");
            return s;
        }

        // ---------- 工地 ----------

        /// <summary>还在流程里（没完成、没取消）的工地编号。</summary>
        public List<int> OpenSites()
        {
            List<int> list = new List<int>();
            ConstructionPlayerView v = Player;
            for (int s = 1; s <= v.SiteCount; s++)
            {
                int st = v.SiteState(s);
                if (st != ConstructionState.Complete && st != ConstructionState.Cancelled) list.Add(s);
            }
            return list;
        }

        /// <summary>工地一行说明：名字、状态、进度、本阶段材料（已送 / 需要）、施工人数、在等什么。</summary>
        public string DescribeSite(int site)
        {
            ConstructionPlayerView v = Player;
            int def = v.SiteDef(site);
            int state = v.SiteState(site);
            StringBuilder sb = new StringBuilder();
            sb.Append('#').Append(site).Append(' ').Append(DefName(def)).Append(" — ").Append(StateName(state));
            if (state == ConstructionState.Complete || state == ConstructionState.Cancelled) return sb.ToString();
            sb.Append("  ").Append(v.SiteProgressPermille(site) / 10).Append('%');
            sb.Append("  ").Append(UiText.Format(UiText.Language, "build.stage", v.SiteStage(site) + 1 > ConstructionParams.Stages ? ConstructionParams.Stages : v.SiteStage(site) + 1, ConstructionParams.Stages));
            List<string> mats = new List<string>();
            for (int m = 0; m < BuildMaterial.Count; m++)
            {
                long need = v.SiteStageMaterial(site, m);
                if (need <= 0) continue;
                mats.Add(MaterialName(m) + " " + (v.SiteDelivered(site, m) / 1000) + "/" + ((need + 999) / 1000));
            }
            if (mats.Count > 0) sb.Append("  ").Append(string.Join(UiText.T("build.sep"), mats.ToArray()));
            sb.Append("  ").Append(UiText.Format(UiText.Language, "build.crew", v.SiteCrew(site)));
            int wait = v.SiteWait(site);
            if (state == ConstructionState.Paused) wait = 0;
            if ((wait & WaitReason.NeedTools) != 0) sb.Append("  ").Append(UiText.T("build.wait.tools"));
            if ((wait & WaitReason.NeedMaterials) != 0) sb.Append("  ").Append(UiText.T("build.wait.materials"));
            if ((wait & WaitReason.NeedWorkers) != 0) sb.Append("  ").Append(UiText.T("build.wait.workers_short"));
            if (v.SiteSlopeWarning(site)) sb.Append("  ").Append(UiText.T("build.warn.slope_short"));
            return sb.ToString();
        }

        /// <summary>施工岗位："施工者 2 · 目标 4 · 工地需要 3"。施工者 = 今天在工地上干活的人数。</summary>
        public string BuildersText()
        {
            ConstructionPlayerView v = Player;
            int working = 0;
            for (int s = 1; s <= v.SiteCount; s++) working += v.SiteCrew(s);
            return UiText.Format(UiText.Language, "build.builders", working, Work.Quota(Job.Construction), v.Demand);
        }

        public int BuilderTarget { get { return Work.Quota(Job.Construction); } }

        /// <summary>有工地今天缺施工者时的提示（怎么腾出人手）；没有为空。</summary>
        public string BuildersHelp()
        {
            ConstructionPlayerView v = Player;
            for (int s = 1; s <= v.SiteCount; s++) if ((v.SiteWait(s) & WaitReason.NeedWorkers) != 0 && v.SiteState(s) != ConstructionState.Paused) return UiText.T("build.wait.workers");
            return "";
        }

        // ---------- 住宅（C2.2A，DD-009） ----------

        public HousingPlayerView Housing { get { return _session.Simulation.Player.Get<HousingPlayerView>(); } }

        /// <summary>一间住宅："住房：容量 4 · 居住 0 人 · 空置" / "… · 超员 2 人"。</summary>
        public static string HouseLine(HousingPlayerView h, int house)
        {
            int cap = h.Capacity(house), res = h.Residents(house);
            string state = h.IsVacant(house) ? UiText.T("house.vacant")
                : (res > cap ? UiText.Format(UiText.Language, "house.over", res - cap) : UiText.Format(UiText.Language, "house.household", h.Occupant(house)));
            return UiText.Format(UiText.Language, "house.line", cap, res, state);
        }

        /// <summary>住房汇总："住房：容量 30 · 居住 25 人 · 住宅 8 间（空置 2）· 超员家户 1"。</summary>
        public string HousingText()
        {
            HousingPlayerView h = Housing;
            h.Refresh();
            return UiText.Format(UiText.Language, "house.summary", h.TotalCapacity, h.HousedResidents, h.HouseCount, h.VacantHouses, h.OvercrowdedHouseholds);
        }

        // ---------- 命令（下一个 tick 执行，执行时 Core 重新检查合法性） ----------

        public void PlaceBuilding(int def, int x, int y, int rotation) { _session.Simulation.Enqueue(new PlaceBuildingCommand(def, x, y, rotation)); }
        public void PlaceRoad(int x0, int y0, int x1, int y1) { _session.Simulation.Enqueue(new PlaceRoadCommand(x0, y0, x1, y1)); }
        public void SetPaused(int site, bool paused) { _session.Simulation.Enqueue(new SetSitePausedCommand(site, paused)); }
        public void Cancel(int site) { _session.Simulation.Enqueue(new CancelSiteCommand(site)); }

        public void ChangeBuilderTarget(int delta)
        {
            int t = BuilderTarget + delta;
            if (t < 0) t = 0;
            if (t > WorkforceParams.MaxQuota) t = WorkforceParams.MaxQuota;
            _session.Simulation.Enqueue(new SetQuotaCommand(Job.Construction, t));
        }
    }
}
