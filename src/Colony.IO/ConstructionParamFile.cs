using System.Collections.Generic;
using Colony.Core.Construction;
using Newtonsoft.Json.Linq;

namespace Colony.IO
{
    /// <summary>
    /// 建造参数文件（content/construction.json，C2 / ADR-0048）的读取与登记。全部是游戏设计参数：
    /// 坡度阈值（PM 批准，DD-002 / 第 7.6、8.2 节）与取消返还（75%）、人数上限（小 3 / 中 4 / 大 6）按 PM 决定；
    /// 材料、施工量、递减比例、搬运量等是暂定值（PARAMETER_CALIBRATION）。
    /// 建筑定义按编号 b0、b1……排列，编号就是 PlaceBuildingCommand.DefId；名字只在界面里（Colony.Runtime.ConstructionView）。
    /// </summary>
    public static class ConstructionParamFile
    {
        private const string Prefix = "construction";
        private static readonly string[] ProfileNames = { "small", "medium", "large", "resource", "road" };
        private static readonly string[] MaterialNames = { "timber", "fiber", "lumber", "stone", "clay", "brick" };
        private static readonly string[] DefKeys = { "kind", "width", "height", "profile", "terrain_mask", "crew", "work_days", "tools" };

        public static string MaterialName(int material) { return MaterialNames[material]; }

        private static string[] BuildPaths(int defs)
        {
            List<string> p = new List<string>();
            p.Add("construction.grid.edge_reserve_cells");
            p.Add("construction.grid.bridge_max_span");
            p.Add("construction.rules.cancel_refund_permille");
            p.Add("construction.rules.slope_warning_extra_work_permille");
            p.Add("construction.labour.default_quota");
            p.Add("construction.labour.default_priority");
            p.Add("construction.labour.carry_per_trip");
            p.Add("construction.labour.trip_steps");
            for (int i = 1; i <= ConstructionParams.MaxCrew; i++) p.Add("construction.labour.crew" + i);
            for (int i = 0; i < ProfileNames.Length; i++)
            {
                p.Add("construction.slope." + ProfileNames[i] + "_normal_mm");
                p.Add("construction.slope." + ProfileNames[i] + "_max_mm");
            }
            p.Add("construction.defs.count");
            for (int d = 0; d < defs; d++)
            {
                for (int k = 0; k < DefKeys.Length; k++) p.Add("construction.b" + d + "." + DefKeys[k]);
                for (int m = 0; m < MaterialNames.Length; m++) p.Add("construction.b" + d + "." + MaterialNames[m]);
            }
            return p.ToArray();
        }

        public static ConstructionParams Read(string path)
        {
            return Parse(ParamJson.ReadObject(path));
        }

        public static ConstructionParams Parse(JObject root)
        {
            int defs = G(root, "defs", "count");
            if (defs < 1 || defs > ConstructionParams.MaxDefs) throw new System.IO.InvalidDataException("construction.defs.count 超出范围: " + defs);
            ParamJson.RequireRegistered(Prefix, root, BuildPaths(defs));
            ConstructionParams p = new ConstructionParams();
            p.EdgeReserveCells = G(root, "grid", "edge_reserve_cells");
            p.BridgeMaxSpan = G(root, "grid", "bridge_max_span");
            p.CancelRefundPermille = G(root, "rules", "cancel_refund_permille");
            p.SlopeWarningExtraWorkPermille = G(root, "rules", "slope_warning_extra_work_permille");
            p.DefaultQuota = G(root, "labour", "default_quota");
            p.DefaultPriority = G(root, "labour", "default_priority");
            p.CarryPerTrip = G(root, "labour", "carry_per_trip");
            p.TripSteps = G(root, "labour", "trip_steps");
            for (int i = 0; i < ConstructionParams.MaxCrew; i++) p.CrewPermille[i] = G(root, "labour", "crew" + (i + 1));
            for (int i = 0; i < ProfileNames.Length; i++)
            {
                p.SlopeNormalMm[i] = G(root, "slope", ProfileNames[i] + "_normal_mm");
                p.SlopeMaxMm[i] = G(root, "slope", ProfileNames[i] + "_max_mm");
            }
            p.DefCount = defs;
            for (int d = 0; d < defs; d++)
            {
                string s = "b" + d;
                p.Kind[d] = G(root, s, "kind");
                p.Width[d] = G(root, s, "width");
                p.Height[d] = G(root, s, "height");
                p.Profile[d] = G(root, s, "profile");
                p.TerrainMask[d] = G(root, s, "terrain_mask");
                p.Crew[d] = G(root, s, "crew");
                p.WorkDays[d] = G(root, s, "work_days");
                p.ToolsRequired[d] = G(root, s, "tools");
                for (int m = 0; m < MaterialNames.Length; m++) p.Material[d * BuildMaterial.Count + m] = G(root, s, MaterialNames[m]);
            }
            p.Validate();
            return p;
        }

        private static int G(JObject root, string section, string key)
        {
            return ParamJson.GetInt(Prefix, root, section, key);
        }
    }
}
