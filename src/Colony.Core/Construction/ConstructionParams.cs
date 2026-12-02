using System;
using Colony.Core.Agriculture;
using Colony.Core.Kernel;
using Colony.Core.World;

namespace Colony.Core.Construction
{
    /// <summary>工地 / 建筑的状态（CONSTRUCTION_DESIGN_SPEC_V1.1 第 13.1 节，PM 冻结）。</summary>
    public static class ConstructionState
    {
        public const int Planned = 0;
        public const int WaitingForMaterials = 1;
        public const int DeliveringMaterials = 2;
        public const int UnderConstruction = 3;
        public const int Complete = 4;
        public const int Paused = 5;
        public const int Cancelled = 6;
        public const int Count = 7;

        /// <summary>还在施工流程里（没完成、没取消、没暂停）。</summary>
        public static bool IsOpen(int state) { return state >= Planned && state <= UnderConstruction; }

        /// <summary>占用建造格（取消后释放）。</summary>
        public static bool Occupies(int state) { return state >= Planned && state <= Paused; }
    }

    /// <summary>坡度档（第 7.6 节 / DD-002 / 第 8.2 节）。</summary>
    public static class TerrainProfile
    {
        public const int Small = 0;
        public const int Medium = 1;
        public const int Large = 2;
        public const int Resource = 3;
        public const int Road = 4;
        public const int Count = 5;
    }

    /// <summary>建筑定义的种类：普通建筑、道路（1 × 1 网格道路）、桥（1 × 1，跨水的道路格）。</summary>
    public static class BuildingKind
    {
        public const int Building = 0;
        public const int Road = 1;
        public const int Bridge = 2;
    }

    /// <summary>建造材料（只用现有资源，第 12 节）：材料槽位 → 资源种类。</summary>
    public static class BuildMaterial
    {
        public const int Count = 6;
        private static readonly int[] Kinds = { ResourceKind.Timber, ResourceKind.Fiber, ResourceKind.Lumber, ResourceKind.Stone, ResourceKind.Clay, ResourceKind.Brick };

        public static int KindOf(int material)
        {
            if (material < 0 || material >= Count) throw new ArgumentOutOfRangeException("material");
            return Kinds[material];
        }
    }

    /// <summary>
    /// 建造参数（content/construction.json，C2 / ADR-0048）。只含数据。
    /// 单位：材料在文件里是游戏单位（整数），Core 内部 × 1000；施工量在文件里是人日，Core 内部为千分人日。
    /// </summary>
    public sealed class ConstructionParams
    {
        public const int LotsPerCell = 4;
        public const int Stages = 3;
        public const int MaxDefs = 32;
        public const int MaxCrew = 6;
        public const int MaxSites = 4096;

        // ---------- 网格与规则 ----------
        public int EdgeReserveCells = 1;
        public int BridgeMaxSpan = 12;

        // ---------- 住宅（C2.2A，DD-009；数值 calibration pending） ----------
        /// <summary>开局住宅（每个开局家户的住所）的容量（人）。</summary>
        public int InitialHomeCapacity = 6;

        // ---------- 施工劳动力 ----------
        public int DefaultQuota = 4;
        public int DefaultPriority = 3;
        /// <summary>第 i 名施工者（同一工地）的效率千分比：递减，不得无限线性加速（第 14.3 节）。</summary>
        public int[] CrewPermille = new int[MaxCrew];
        /// <summary>每名施工者每趟搬运的游戏单位数。</summary>
        public int CarryPerTrip = 10;
        /// <summary>每名施工者每天的搬运步数预算：每趟往返耗 2 × 距离 + 2 步（距离 = GridMetric，Core 格）。</summary>
        public int TripSteps = 40;

        // ---------- 坡度（毫米，占地内最大高差；道路为相邻建造格高差） ----------
        public int[] SlopeNormalMm = new int[TerrainProfile.Count];
        public int[] SlopeMaxMm = new int[TerrainProfile.Count];

        // ---------- 建筑定义 ----------
        public int DefCount;
        public int[] Kind = new int[MaxDefs];
        public int[] Width = new int[MaxDefs];
        public int[] Height = new int[MaxDefs];
        public int[] Profile = new int[MaxDefs];
        /// <summary>允许的地形类别位图（1 &lt;&lt; TerrainClass）。</summary>
        public int[] TerrainMask = new int[MaxDefs];
        public int[] Crew = new int[MaxDefs];
        public int[] WorkDays = new int[MaxDefs];
        /// <summary>1 = 开工需要仓库里至少 1 件工具（不消耗，P-6）。</summary>
        public int[] ToolsRequired = new int[MaxDefs];
        /// <summary>住宅容量（人）；0 = 不是住宅。只有普通建筑可以是住宅。</summary>
        public int[] HousingCapacity = new int[MaxDefs];

        public bool IsHousing(int def) { CheckDef(def); return HousingCapacity[def] > 0; }
        /// <summary>材料（游戏单位），下标 def × BuildMaterial.Count + 材料槽位。</summary>
        public int[] Material = new int[MaxDefs * BuildMaterial.Count];

        public int MaterialUnits(int def, int material) { CheckDef(def); return Material[def * BuildMaterial.Count + material]; }

        public void CheckDef(int def)
        {
            if (def < 0 || def >= DefCount) throw new ArgumentOutOfRangeException("def");
        }

        /// <summary>某阶段需要的材料（千分单位）：总量平均分给 3 个阶段，余数归最后一个阶段。</summary>
        public long StageMaterial(int def, int stage, int material)
        {
            long total = (long)MaterialUnits(def, material) * 1000;
            long per = total / Stages;
            return stage == Stages - 1 ? total - per * (Stages - 1) : per;
        }

        /// <summary>某阶段的施工量（千分人日）。C2.1：坡度警告档不增加施工量（只提示，DD-006）。</summary>
        public long StageWork(int def, int stage)
        {
            CheckDef(def);
            long total = (long)WorkDays[def] * 1000;
            long per = total / Stages;
            return stage == Stages - 1 ? total - per * (Stages - 1) : per;
        }

        public void Validate()
        {
            Range(EdgeReserveCells, 0, 8, "grid.edge_reserve_cells");
            Range(BridgeMaxSpan, 1, 64, "grid.bridge_max_span");
            Range(InitialHomeCapacity, 1, 64, "housing.initial_home_capacity");
            Range(DefaultQuota, 0, 64, "labour.default_quota");
            Range(DefaultPriority, 1, 100, "labour.default_priority");
            Range(CarryPerTrip, 1, 1000, "labour.carry_per_trip");
            Range(TripSteps, 1, 10000, "labour.trip_steps");
            if (CrewPermille == null || CrewPermille.Length != MaxCrew) throw new ArgumentException("labour.crew 需要 " + MaxCrew + " 项");
            for (int i = 0; i < MaxCrew; i++)
            {
                Range(CrewPermille[i], 1, 1000, "labour.crew" + (i + 1));
                if (i > 0 && CrewPermille[i] > CrewPermille[i - 1]) throw new ArgumentException("施工者效率必须递减（不得增加）: crew" + (i + 1));
            }
            for (int p = 0; p < TerrainProfile.Count; p++)
            {
                Range(SlopeNormalMm[p], 0, 100000, "slope.normal" + p);
                Range(SlopeMaxMm[p], SlopeNormalMm[p], 100000, "slope.max" + p);
            }
            Range(DefCount, 1, MaxDefs, "defs.count");
            for (int d = 0; d < DefCount; d++)
            {
                string n = "b" + d;
                Range(Kind[d], BuildingKind.Building, BuildingKind.Bridge, n + ".kind");
                Range(Width[d], 1, 16, n + ".width");
                Range(Height[d], 1, 16, n + ".height");
                Range(Profile[d], 0, TerrainProfile.Count - 1, n + ".profile");
                Range(TerrainMask[d], 1, (1 << TerrainClass.Count) - 1, n + ".terrain_mask");
                Range(Crew[d], 1, MaxCrew, n + ".crew");
                Range(WorkDays[d], 1, 10000, n + ".work_days");
                Range(ToolsRequired[d], 0, 1, n + ".tools");
                Range(HousingCapacity[d], 0, 64, n + ".housing_capacity");
                if (HousingCapacity[d] > 0 && Kind[d] != BuildingKind.Building) throw new ArgumentException(n + "：只有建筑可以是住宅");
                for (int m = 0; m < BuildMaterial.Count; m++) Range(Material[d * BuildMaterial.Count + m], 0, 100000, n + ".material" + m);
                if (Kind[d] != BuildingKind.Building && (Width[d] != 1 || Height[d] != 1)) throw new ArgumentException(n + "：道路与桥的占地必须是 1 × 1");
                if (Kind[d] == BuildingKind.Bridge && TerrainMask[d] != 1 << TerrainClass.River) throw new ArgumentException(n + "：桥只能建在河道上");
                if (Kind[d] != BuildingKind.Bridge && (TerrainMask[d] & (1 << TerrainClass.River)) != 0) throw new ArgumentException(n + "：只有桥可以建在河道上");
            }
            if (RoadDef() < 0) throw new ArgumentException("construction.json 需要一个道路定义");
            if (BridgeDef() < 0) throw new ArgumentException("construction.json 需要一个桥定义");
        }

        /// <summary>第一个道路定义的编号（没有为 -1）。</summary>
        public int RoadDef() { return FirstOfKind(BuildingKind.Road); }

        /// <summary>第一个桥定义的编号（没有为 -1）。</summary>
        public int BridgeDef() { return FirstOfKind(BuildingKind.Bridge); }

        private int FirstOfKind(int kind)
        {
            for (int d = 0; d < DefCount; d++) if (Kind[d] == kind) return d;
            return -1;
        }

        public ulong Fingerprint()
        {
            HashSerializer h = new HashSerializer();
            int v;
            v = EdgeReserveCells; h.Serialize(ref v);
            v = BridgeMaxSpan; h.Serialize(ref v);
            v = InitialHomeCapacity; h.Serialize(ref v);
            v = DefaultQuota; h.Serialize(ref v);
            v = DefaultPriority; h.Serialize(ref v);
            v = CarryPerTrip; h.Serialize(ref v);
            v = TripSteps; h.Serialize(ref v);
            for (int i = 0; i < MaxCrew; i++) { v = CrewPermille[i]; h.Serialize(ref v); }
            for (int p = 0; p < TerrainProfile.Count; p++) { v = SlopeNormalMm[p]; h.Serialize(ref v); v = SlopeMaxMm[p]; h.Serialize(ref v); }
            v = DefCount; h.Serialize(ref v);
            for (int d = 0; d < DefCount; d++)
            {
                v = Kind[d]; h.Serialize(ref v);
                v = Width[d]; h.Serialize(ref v);
                v = Height[d]; h.Serialize(ref v);
                v = Profile[d]; h.Serialize(ref v);
                v = TerrainMask[d]; h.Serialize(ref v);
                v = Crew[d]; h.Serialize(ref v);
                v = WorkDays[d]; h.Serialize(ref v);
                v = ToolsRequired[d]; h.Serialize(ref v);
                v = HousingCapacity[d]; h.Serialize(ref v);
                for (int m = 0; m < BuildMaterial.Count; m++) { v = Material[d * BuildMaterial.Count + m]; h.Serialize(ref v); }
            }
            return h.Hash;
        }

        private static void Range(int value, int min, int max, string name)
        {
            if (value < min || value > max) throw new ArgumentException("construction 参数超出范围: " + name + " = " + value);
        }
    }
}
