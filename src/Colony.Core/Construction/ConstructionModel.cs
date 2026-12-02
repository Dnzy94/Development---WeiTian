using System;
using System.IO;
using Colony.Core.Agriculture;
using Colony.Core.Kernel;
using Colony.Core.Spatial;
using Colony.Core.World;

namespace Colony.Core.Construction
{
    /// <summary>工地今天在等什么（位图，界面用）。</summary>
    public static class WaitReason
    {
        public const int None = 0;
        /// <summary>仓库里缺材料（某种还要的材料库存为 0）。</summary>
        public const int NeedMaterials = 1;
        /// <summary>开工需要工具，仓库里没有（P-6）。</summary>
        public const int NeedTools = 2;
        /// <summary>需要人手，但今天没有施工者。</summary>
        public const int NeedWorkers = 4;
    }

    /// <summary>
    /// 建造模型（C2 / ADR-0048，DD-005）：建造格网格、建筑与道路登记表（工地）、合法性检查、施工状态机。
    /// - 建造格：每个 Core 格 4 × 4 个；建造格 (x, y) 的编号 = y × LotsWide + x。高程由 Core 格中心高程双线性插值（整数，1/8 格精度）。
    /// - 开局建筑（住所、启用的仓库容器、6 个工作点）与聚落中心空地：占所在 Core 格的全部 16 个建造格；开局农田同样整格占用。
    ///   这些都从空间模型、农业模型实时读取（不重复存档）。
    /// - 工地状态、阶段、已送达材料、已完成施工量、每天的施工人数都是存档状态；占用表由工地派生（读档后重建）。
    /// 全部为整数运算，按工地编号与建造格编号的固定顺序遍历，没有随机数。
    /// </summary>
    public sealed class ConstructionModel
    {
        private readonly ConstructionParams _p;
        private readonly TerrainData _terrain;
        private readonly SpatialModel _spatial;
        private readonly AgricultureModel _agriculture;
        private readonly int _centerCell;
        private readonly int _lw;
        private readonly int _lh;
        private readonly int[] _lotHeight;
        private int[] _occ;

        private int _count;
        private int[] _def = new int[0];
        private int[] _x = new int[0];
        private int[] _y = new int[0];
        private int[] _rot = new int[0];
        private int[] _state = new int[0];
        private int[] _pausedFrom = new int[0];
        private int[] _stage = new int[0];
        private long[] _work = new long[0];
        private long[] _delivered = new long[0];
        private int[] _source = new int[0]; // 本阶段每种材料的来源仓库（容器编号；-1 = 还没取过），取消时优先退回这里
        private int[] _placedDay = new int[0];
        private int[] _doneDay = new int[0];
        private int[] _slopeWarn = new int[0];
        private int[] _crew = new int[0];
        private int[] _wait = new int[0];

        private int _completed;
        private int _cancelled;
        private int _rejected;
        private int _lastReject;
        private long _refunded;
        private long _consumed;

        public ConstructionModel(ConstructionParams parameters, TerrainData terrain, SpatialModel spatial, int centerCell, AgricultureModel agriculture)
        {
            if (parameters == null) throw new ArgumentNullException("parameters");
            if (terrain == null) throw new ArgumentNullException("terrain");
            if (spatial == null) throw new ArgumentNullException("spatial");
            if (agriculture == null) throw new ArgumentNullException("agriculture");
            parameters.Validate();
            if (centerCell < 0 || centerCell >= terrain.Width * terrain.Height) throw new ArgumentOutOfRangeException("centerCell");
            _p = parameters;
            _terrain = terrain;
            _spatial = spatial;
            _agriculture = agriculture;
            _centerCell = centerCell;
            _lw = terrain.Width * ConstructionParams.LotsPerCell;
            _lh = terrain.Height * ConstructionParams.LotsPerCell;
            _lotHeight = new int[_lw * _lh];
            for (int ly = 0; ly < _lh; ly++)
                for (int lx = 0; lx < _lw; lx++) _lotHeight[ly * _lw + lx] = InterpolateHeight(lx, ly);
            _occ = new int[_lw * _lh];
        }

        public ConstructionParams Parameters { get { return _p; } }
        public int LotsWide { get { return _lw; } }
        public int LotsHigh { get { return _lh; } }
        public int CenterCell { get { return _centerCell; } }

        // ---------- 网格 ----------

        /// <summary>建造格中心的高程（毫米）：Core 格中心高程的双线性插值（第 4.3.2 节；坐标以 1/8 Core 格为单位）。</summary>
        private int InterpolateHeight(int lx, int ly)
        {
            int w = _terrain.Width, h = _terrain.Height;
            int fx8 = lx * 2 + 1 - 4, fy8 = ly * 2 + 1 - 4; // (lx + 0.5) / 4 − 0.5，单位 1/8 格
            int x0 = FloorDiv8(fx8), y0 = FloorDiv8(fy8);
            int tx = fx8 - x0 * 8, ty = fy8 - y0 * 8;
            long a = CellHeight(x0, y0, w, h), b = CellHeight(x0 + 1, y0, w, h), c = CellHeight(x0, y0 + 1, w, h), d = CellHeight(x0 + 1, y0 + 1, w, h);
            long top = a * (8 - tx) + b * tx, bottom = c * (8 - tx) + d * tx;
            long v = top * (8 - ty) + bottom * ty;
            return (int)(v >= 0 ? v / 64 : -((-v + 63) / 64));
        }

        private static int FloorDiv8(int v) { return v >= 0 ? v / 8 : -((-v + 7) / 8); }

        private int CellHeight(int x, int y, int w, int h)
        {
            if (x < 0) x = 0;
            if (y < 0) y = 0;
            if (x >= w) x = w - 1;
            if (y >= h) y = h - 1;
            return _terrain.H[y * w + x];
        }

        public bool InMap(int lx, int ly) { return lx >= 0 && ly >= 0 && lx < _lw && ly < _lh; }

        /// <summary>在可建造范围内（地图内且不在边缘保留带）。</summary>
        public bool InBuildArea(int lx, int ly)
        {
            int r = _p.EdgeReserveCells * ConstructionParams.LotsPerCell;
            return lx >= r && ly >= r && lx < _lw - r && ly < _lh - r;
        }

        public int CellOfLot(int lx, int ly)
        {
            if (!InMap(lx, ly)) throw new ArgumentOutOfRangeException("lot");
            return (ly / ConstructionParams.LotsPerCell) * _terrain.Width + lx / ConstructionParams.LotsPerCell;
        }

        public int LotHeightMm(int lx, int ly)
        {
            if (!InMap(lx, ly)) throw new ArgumentOutOfRangeException("lot");
            return _lotHeight[ly * _lw + lx];
        }

        /// <summary>建造格上的工地 / 建筑编号（从 1 开始）；没有为 0。</summary>
        public int Occupant(int lx, int ly)
        {
            if (!InMap(lx, ly)) throw new ArgumentOutOfRangeException("lot");
            return _occ[ly * _lw + lx];
        }

        private bool IsWaterCell(int cell) { return _terrain.River[cell]; }

        /// <summary>这个 Core 格上有开局建筑（住所、启用的仓库容器、工作点）或是聚落中心空地。</summary>
        public bool IsStructureCell(int cell)
        {
            if (cell == _centerCell && !_terrain.River[cell]) return true;
            for (int h = 1; h <= _spatial.HouseholdCount; h++) if (_spatial.HomeCell(h) == cell) return true;
            for (int c = 0; c < _spatial.ActiveContainers; c++) if (_spatial.ContainerCell(c) == cell) return true;
            for (int j = 1; j <= SpatialParams.Jobs; j++) if (_spatial.WorkplaceCell(j) == cell) return true;
            return false;
        }

        /// <summary>这个 Core 格是正在使用的农田。</summary>
        public bool IsFieldCell(int cell)
        {
            for (int f = 0; f < _agriculture.FieldCount; f++) if (_agriculture.CellOf(f) == cell) return true;
            return false;
        }

        /// <summary>道路格的四邻位图（1 北、2 东、4 南、8 西），只数道路与桥。</summary>
        public int RoadMask(int lx, int ly)
        {
            int mask = 0;
            if (IsRoadLot(lx, ly - 1)) mask |= 1;
            if (IsRoadLot(lx + 1, ly)) mask |= 2;
            if (IsRoadLot(lx, ly + 1)) mask |= 4;
            if (IsRoadLot(lx - 1, ly)) mask |= 8;
            return mask;
        }

        public bool IsRoadLot(int lx, int ly)
        {
            if (!InMap(lx, ly)) return false;
            int site = _occ[ly * _lw + lx];
            return site != 0 && _p.Kind[_def[site - 1]] != BuildingKind.Building;
        }

        /// <summary>道路格的形状（直路、转角、T 字、十字、尽头路、孤立、桥）；不是道路为 None。</summary>
        public int RoadShapeAt(int lx, int ly)
        {
            if (!IsRoadLot(lx, ly)) return RoadShape.None;
            int site = _occ[ly * _lw + lx];
            if (_p.Kind[_def[site - 1]] == BuildingKind.Bridge) return RoadShape.Bridge;
            return RoadShape.FromMask(RoadMask(lx, ly));
        }

        // ---------- 合法性（第 7 节；Core 一处实现，界面预览调用同一套） ----------

        public static void Footprint(ConstructionParams p, int def, int rotation, out int w, out int h)
        {
            p.CheckDef(def);
            bool turned = (rotation & 1) == 1;
            w = turned ? p.Height[def] : p.Width[def];
            h = turned ? p.Width[def] : p.Height[def];
        }

        /// <summary>建筑放置检查（完整占地逐格）。x, y 是占地左上角的建造格；rotation 0..3（× 90 度）。</summary>
        public PlacementResult CheckBuilding(int def, int x, int y, int rotation)
        {
            PlacementResult r = new PlacementResult();
            r.X = x;
            r.Y = y;
            if (def < 0 || def >= _p.DefCount || _p.Kind[def] != BuildingKind.Building || rotation < 0 || rotation > 3)
            {
                r.Reasons = PlacementReason.InvalidShape;
                r.Status = PlacementStatus.Invalid;
                return r;
            }
            int w, h;
            Footprint(_p, def, rotation, out w, out h);
            r.W = w;
            r.H = h;
            int min = int.MaxValue, max = int.MinValue;
            bool flood = false;
            for (int j = 0; j < h; j++)
            {
                for (int i = 0; i < w; i++)
                {
                    int lx = x + i, ly = y + j;
                    if (!InBuildArea(lx, ly)) { r.Reasons |= PlacementReason.OutOfBounds; continue; }
                    int cell = CellOfLot(lx, ly);
                    if (IsWaterCell(cell)) r.Reasons |= PlacementReason.OverWater;
                    int site = _occ[ly * _lw + lx];
                    if (site != 0) r.Reasons |= _p.Kind[_def[site - 1]] == BuildingKind.Building ? PlacementReason.OverlapBuilding : PlacementReason.InfrastructureConflict;
                    if (IsStructureCell(cell)) r.Reasons |= PlacementReason.OverlapBuilding;
                    if (IsFieldCell(cell)) r.Reasons |= PlacementReason.OnActiveField;
                    int cls = _terrain.Cls[cell];
                    if (!IsWaterCell(cell) && (_p.TerrainMask[def] & (1 << cls)) == 0) r.Reasons |= PlacementReason.InvalidTerrain;
                    if (cls == TerrainClass.Floodplain) flood = true;
                    int hgt = _lotHeight[ly * _lw + lx];
                    if (hgt < min) min = hgt;
                    if (hgt > max) max = hgt;
                }
            }
            if (max >= min) r.SlopeMm = max - min;
            int profile = _p.Profile[def];
            if (r.SlopeMm > _p.SlopeMaxMm[profile]) r.Reasons |= PlacementReason.InvalidSlope;
            else if (r.SlopeMm > _p.SlopeNormalMm[profile]) r.Warnings |= PlacementWarning.SlopeWarning;
            if (flood) r.Warnings |= PlacementWarning.FloodRisk;
            if (_count >= ConstructionParams.MaxSites) r.Reasons |= PlacementReason.TooManySites;
            r.Status = r.Reasons != 0 ? PlacementStatus.Invalid : (r.Warnings != 0 ? PlacementStatus.Warning : PlacementStatus.Valid);
            return r;
        }

        /// <summary>道路格的坡度：与四邻陆地建造格的最大高差（第 8.2 节）。</summary>
        public int RoadSlopeMm(int lx, int ly)
        {
            int h0 = _lotHeight[ly * _lw + lx];
            int worst = 0;
            int[] dx = { 0, 1, 0, -1 };
            int[] dy = { -1, 0, 1, 0 };
            for (int k = 0; k < 4; k++)
            {
                int nx = lx + dx[k], ny = ly + dy[k];
                if (!InMap(nx, ny) || IsWaterCell(CellOfLot(nx, ny))) continue;
                int d = _lotHeight[ny * _lw + nx] - h0;
                if (d < 0) d = -d;
                if (d > worst) worst = d;
            }
            return worst;
        }

        /// <summary>
        /// 道路检查：从 (x0, y0) 到 (x1, y1) 的一条横平竖直的线，逐格检查。已经是道路 / 桥的格跳过（可以接上已有道路）。
        /// 陆地格修路（Road Profile 坡度），水格修桥：每段连续水格两端都必须是这条线上的陆地格，跨度 ≤ BridgeMaxSpan。
        /// </summary>
        public PlacementResult CheckRoad(int x0, int y0, int x1, int y1)
        {
            PlacementResult r = new PlacementResult();
            r.X = x0 < x1 ? x0 : x1;
            r.Y = y0 < y1 ? y0 : y1;
            r.W = (x0 < x1 ? x1 - x0 : x0 - x1) + 1;
            r.H = (y0 < y1 ? y1 - y0 : y0 - y1) + 1;
            if (x0 != x1 && y0 != y1)
            {
                r.Reasons = PlacementReason.InvalidShape;
                r.Status = PlacementStatus.Invalid;
                return r;
            }
            int n = r.W > r.H ? r.W : r.H;
            if (n > _lw + _lh) { r.Reasons = PlacementReason.InvalidShape; r.Status = PlacementStatus.Invalid; return r; }
            int sx = x1 > x0 ? 1 : (x1 < x0 ? -1 : 0);
            int sy = y1 > y0 ? 1 : (y1 < y0 ? -1 : 0);
            int road = _p.RoadDef();
            int runStart = -1;
            bool landBefore = false;
            for (int i = 0; i < n; i++)
            {
                int lx = x0 + sx * i, ly = y0 + sy * i;
                if (!InBuildArea(lx, ly)) { r.Reasons |= PlacementReason.OutOfBounds; landBefore = false; runStart = -1; continue; }
                int cell = CellOfLot(lx, ly);
                bool water = IsWaterCell(cell);
                int site = _occ[ly * _lw + lx];
                bool existing = site != 0 && _p.Kind[_def[site - 1]] != BuildingKind.Building;
                if (site != 0 && !existing) r.Reasons |= PlacementReason.OverlapBuilding;
                if (IsStructureCell(cell)) r.Reasons |= PlacementReason.OverlapBuilding;
                if (water)
                {
                    if (runStart < 0)
                    {
                        runStart = i;
                        if (!landBefore) r.Reasons |= PlacementReason.InvalidBridge;
                    }
                    if (i - runStart + 1 > _p.BridgeMaxSpan) r.Reasons |= PlacementReason.InvalidBridge;
                    if (!existing) r.NewBridgeLots++;
                    if (i == n - 1) r.Reasons |= PlacementReason.InvalidBridge; // 桥的另一端没有陆地
                    continue;
                }
                runStart = -1;
                landBefore = true;
                if (IsFieldCell(cell)) r.Reasons |= PlacementReason.OnActiveField;
                if ((_p.TerrainMask[road] & (1 << _terrain.Cls[cell])) == 0) r.Reasons |= PlacementReason.InvalidTerrain;
                int slope = RoadSlopeMm(lx, ly);
                if (slope > r.SlopeMm) r.SlopeMm = slope;
                if (!existing) r.NewRoadLots++;
            }
            int profile = _p.Profile[road];
            if (r.SlopeMm > _p.SlopeMaxMm[profile]) r.Reasons |= PlacementReason.InvalidSlope;
            else if (r.SlopeMm > _p.SlopeNormalMm[profile]) r.Warnings |= PlacementWarning.SlopeWarning;
            if (r.NewRoadLots + r.NewBridgeLots == 0) r.Reasons |= PlacementReason.InfrastructureConflict;
            if (_count + r.NewRoadLots + r.NewBridgeLots > ConstructionParams.MaxSites) r.Reasons |= PlacementReason.TooManySites;
            r.Status = r.Reasons != 0 ? PlacementStatus.Invalid : (r.Warnings != 0 ? PlacementStatus.Warning : PlacementStatus.Valid);
            return r;
        }

        // ---------- 放置、暂停、取消（命令在模拟日开头执行，执行时重新检查合法性） ----------

        public int Rejected { get { return _rejected; } }
        /// <summary>最近一次被拒绝的放置的原因位图（没有为 0）。</summary>
        public int LastReject { get { return _lastReject; } }

        /// <summary>放置一座建筑：合法则登记一个工地（Planned）并占用建造格，返回工地编号；不合法返回 0 并计数。</summary>
        public int PlaceBuilding(int def, int x, int y, int rotation, int day)
        {
            PlacementResult r = CheckBuilding(def, x, y, rotation);
            if (!r.IsValid) { _rejected++; _lastReject = r.Reasons; return 0; }
            _lastReject = 0;
            return AddSite(def, x, y, rotation, day, (r.Warnings & PlacementWarning.SlopeWarning) != 0);
        }

        /// <summary>修一段路（含桥）：整段合法才登记，每个新的道路 / 桥格是一个工地；返回新工地数（不合法为 0 并计数）。</summary>
        public int PlaceRoad(int x0, int y0, int x1, int y1, int day)
        {
            PlacementResult r = CheckRoad(x0, y0, x1, y1);
            if (!r.IsValid) { _rejected++; _lastReject = r.Reasons; return 0; }
            _lastReject = 0;
            int n = r.W > r.H ? r.W : r.H;
            int sx = x1 > x0 ? 1 : (x1 < x0 ? -1 : 0);
            int sy = y1 > y0 ? 1 : (y1 < y0 ? -1 : 0);
            int added = 0;
            for (int i = 0; i < n; i++)
            {
                int lx = x0 + sx * i, ly = y0 + sy * i;
                if (_occ[ly * _lw + lx] != 0) continue;
                bool water = IsWaterCell(CellOfLot(lx, ly));
                bool steep = !water && RoadSlopeMm(lx, ly) > _p.SlopeNormalMm[TerrainProfile.Road];
                AddSite(water ? _p.BridgeDef() : _p.RoadDef(), lx, ly, 0, day, steep);
                added++;
            }
            return added;
        }

        private int AddSite(int def, int x, int y, int rotation, int day, bool slopeWarning)
        {
            int i = _count;
            Grow(_count + 1);
            _def[i] = def;
            _x[i] = x;
            _y[i] = y;
            _rot[i] = rotation;
            _state[i] = ConstructionState.Planned;
            _pausedFrom[i] = ConstructionState.Planned;
            _stage[i] = 0;
            _work[i] = 0;
            for (int m = 0; m < BuildMaterial.Count; m++) { _delivered[i * BuildMaterial.Count + m] = 0; _source[i * BuildMaterial.Count + m] = -1; }
            _placedDay[i] = day;
            _doneDay[i] = -1;
            _slopeWarn[i] = slopeWarning ? 1 : 0;
            _crew[i] = 0;
            _wait[i] = 0;
            _count++;
            Mark(i, i + 1);
            return i + 1;
        }

        private void Grow(int need)
        {
            if (_def.Length >= need) return;
            int size = _def.Length == 0 ? 16 : _def.Length * 2;
            while (size < need) size *= 2;
            Array.Resize(ref _def, size);
            Array.Resize(ref _x, size);
            Array.Resize(ref _y, size);
            Array.Resize(ref _rot, size);
            Array.Resize(ref _state, size);
            Array.Resize(ref _pausedFrom, size);
            Array.Resize(ref _stage, size);
            Array.Resize(ref _work, size);
            Array.Resize(ref _delivered, size * BuildMaterial.Count);
            Array.Resize(ref _source, size * BuildMaterial.Count);
            Array.Resize(ref _placedDay, size);
            Array.Resize(ref _doneDay, size);
            Array.Resize(ref _slopeWarn, size);
            Array.Resize(ref _crew, size);
            Array.Resize(ref _wait, size);
        }

        /// <summary>把工地 i（下标）的占地写成 value（工地编号或 0）。</summary>
        private void Mark(int i, int value)
        {
            int w, h;
            Footprint(_p, _def[i], _rot[i], out w, out h);
            for (int j = 0; j < h; j++)
                for (int k = 0; k < w; k++) _occ[(_y[i] + j) * _lw + _x[i] + k] = value;
        }

        /// <summary>暂停 / 恢复：暂停时记住原状态，恢复后回到原状态（下一天重新评估）。已完成、已取消的工地不能暂停。</summary>
        public bool SetPaused(int site, bool paused)
        {
            if (site < 1 || site > _count) { _rejected++; return false; }
            int i = site - 1;
            if (paused)
            {
                if (!ConstructionState.IsOpen(_state[i])) { _rejected++; return false; }
                _pausedFrom[i] = _state[i];
                _state[i] = ConstructionState.Paused;
                _crew[i] = 0;
                return true;
            }
            if (_state[i] != ConstructionState.Paused) { _rejected++; return false; }
            _state[i] = _pausedFrom[i];
            return true;
        }

        /// <summary>
        /// 取消（C2.1，DD-006）：已从仓库取出、本阶段还没用掉的材料（运到工地即取出）**100% 退回**，优先退回原仓库，
        /// 原仓库放不下 / 不接受时按现有的就近容器规则入库；没有损耗。还在仓库里的材料本来就没动。
        /// 已完成阶段的材料已经用掉，不退。已完成、已取消的工地不能取消（拆除不在 C2 范围）。释放占地。
        /// </summary>
        public bool Cancel(int site, ResourceModel resources)
        {
            if (resources == null) throw new ArgumentNullException("resources");
            if (site < 1 || site > _count) { _rejected++; return false; }
            int i = site - 1;
            if (_state[i] == ConstructionState.Complete || _state[i] == ConstructionState.Cancelled) { _rejected++; return false; }
            int cell = SiteCell(site);
            for (int m = 0; m < BuildMaterial.Count; m++)
            {
                long back = _delivered[i * BuildMaterial.Count + m];
                if (back > 0) _refunded += resources.ProduceInto(_source[i * BuildMaterial.Count + m], BuildMaterial.KindOf(m), back, FlowCause.InOther, cell);
                _delivered[i * BuildMaterial.Count + m] = 0;
                _source[i * BuildMaterial.Count + m] = -1;
            }
            _state[i] = ConstructionState.Cancelled;
            _crew[i] = 0;
            _wait[i] = 0;
            _cancelled++;
            Mark(i, 0);
            return true;
        }

        // ---------- 每日施工（第 13 节；施工者 = 今天适合劳动的施工岗位工人） ----------

        /// <summary>
        /// 一天的施工。builders = 今天能干活的施工者编号（升序）。工地按编号（规划先后）依次评估：
        /// 1. Planned → 进入流程；本阶段材料都已送达 → UnderConstruction；否则开工要工具而仓库没有 → WaitingForMaterials（NeedTools）；
        ///    还缺的材料中有库存的 → DeliveringMaterials；都没有库存 → WaitingForMaterials（NeedMaterials）。
        /// 2. 需要人手的工地（Delivering / UnderConstruction）按编号分到施工者，每个工地最多 Crew 人。
        /// 3. Delivering：施工者从最近的有货仓库取料运到工地（每人每天 CarryPerTrip × 趟数；趟数 = TripSteps / (2 × 距离 + 2)，至少 1 趟）。
        ///    取出即从库存扣除、锁定在工地。本阶段材料齐了 → UnderConstruction（第二天开始施工）。
        /// 4. UnderConstruction：施工量 += Σ CrewPermille[第 k 名]（千分人日，第 3 名起递减）；达到本阶段施工量 → 下一阶段（材料用掉），
        ///    3 个阶段都完成 → Complete（投入使用）。
        /// </summary>
        public void Day(ResourceModel resources, int[] builders, int day)
        {
            if (resources == null) throw new ArgumentNullException("resources");
            if (builders == null) throw new ArgumentNullException("builders");
            int next = 0;
            for (int i = 0; i < _count; i++)
            {
                int state = _state[i];
                _crew[i] = 0;
                if (!ConstructionState.IsOpen(state)) { if (state != ConstructionState.Paused) _wait[i] = 0; continue; }
                _wait[i] = 0;
                int def = _def[i];
                int cell = SiteCell(i + 1);
                state = Evaluate(i, resources);
                _state[i] = state;
                if (state != ConstructionState.DeliveringMaterials && state != ConstructionState.UnderConstruction) continue;
                int crew = _p.Crew[def];
                if (crew > builders.Length - next) crew = builders.Length - next;
                next += crew;
                _crew[i] = crew;
                if (crew == 0) { _wait[i] |= WaitReason.NeedWorkers; continue; }
                if (state == ConstructionState.DeliveringMaterials)
                {
                    Deliver(i, crew, cell, resources);
                    if (StageDelivered(i)) _state[i] = ConstructionState.UnderConstruction;
                    continue;
                }
                long add = 0;
                for (int k = 0; k < crew; k++) add += _p.CrewPermille[k];
                _work[i] += add;
                long need = _p.StageWork(def, _stage[i]); // C2.1：坡度警告不增加施工量
                if (_work[i] < need) continue;
                for (int m = 0; m < BuildMaterial.Count; m++)
                {
                    _consumed += _delivered[i * BuildMaterial.Count + m];
                    _delivered[i * BuildMaterial.Count + m] = 0;
                    _source[i * BuildMaterial.Count + m] = -1;
                }
                _work[i] = 0;
                _stage[i]++;
                if (_stage[i] >= ConstructionParams.Stages)
                {
                    _stage[i] = ConstructionParams.Stages;
                    _state[i] = ConstructionState.Complete;
                    _doneDay[i] = day;
                    _completed++;
                }
                else
                {
                    // C2.1：下一阶段立即评估（仓库有料就直接进入运料），不让工地在阶段之间"假等料"一天：
                    // 否则当天的施工需求变成 0，施工者被劳动力系统释放、被其他岗位吸收，下一天就没人了
                    _state[i] = Evaluate(i, resources);
                }
            }
        }

        private int Evaluate(int i, ResourceModel resources)
        {
            if (StageDelivered(i)) return ConstructionState.UnderConstruction;
            int def = _def[i];
            if (_p.ToolsRequired[def] != 0 && !Started(i) && resources.Stock(ResourceKind.Tools) < 1000)
            {
                _wait[i] |= WaitReason.NeedTools;
                return ConstructionState.WaitingForMaterials;
            }
            bool any = false;
            for (int m = 0; m < BuildMaterial.Count; m++)
            {
                if (Missing(i, m) <= 0) continue;
                if (resources.Stock(BuildMaterial.KindOf(m)) > 0) any = true;
                else _wait[i] |= WaitReason.NeedMaterials;
            }
            return any ? ConstructionState.DeliveringMaterials : ConstructionState.WaitingForMaterials;
        }

        /// <summary>工地已经开工（送过料或干过活，或已过第一阶段）：工具只是开工条件。</summary>
        private bool Started(int i)
        {
            if (_stage[i] > 0 || _work[i] > 0) return true;
            for (int m = 0; m < BuildMaterial.Count; m++) if (_delivered[i * BuildMaterial.Count + m] > 0) return true;
            return false;
        }

        private long Missing(int i, int m)
        {
            return _p.StageMaterial(_def[i], _stage[i], m) - _delivered[i * BuildMaterial.Count + m];
        }

        private bool StageDelivered(int i)
        {
            for (int m = 0; m < BuildMaterial.Count; m++) if (Missing(i, m) > 0) return false;
            return true;
        }

        private void Deliver(int i, int crew, int cell, ResourceModel resources)
        {
            // 距离 = 工地到"最近的、有这种料的仓库"的格子距离（GridMetric）；取所有还缺的料里最远的一个
            int far = 0;
            for (int m = 0; m < BuildMaterial.Count; m++)
            {
                if (Missing(i, m) <= 0) continue;
                int d = SourceDistance(BuildMaterial.KindOf(m), cell, resources);
                if (d > far) far = d;
            }
            int trips = _p.TripSteps / (2 * far + 2);
            if (trips < 1) trips = 1;
            long capacity = (long)crew * _p.CarryPerTrip * 1000 * trips;
            for (int m = 0; m < BuildMaterial.Count && capacity > 0; m++)
            {
                long missing = Missing(i, m);
                if (missing <= 0) continue;
                long want = missing < capacity ? missing : capacity;
                int kind = BuildMaterial.KindOf(m);
                int from = BiggestSource(resources, kind, want, cell);
                long got = resources.TakeUpTo(kind, want, FlowCause.OutOther, false, cell);
                if (got > 0 && _source[i * BuildMaterial.Count + m] < 0) _source[i * BuildMaterial.Count + m] = from;
                _delivered[i * BuildMaterial.Count + m] += got;
                capacity -= got;
            }
        }

        /// <summary>按出库的就近顺序模拟取 want 的料：返回取得最多的容器编号（同量取先取的）；没有容器信息为 -1。</summary>
        private static int BiggestSource(ResourceModel resources, int kind, long want, int cell)
        {
            if (!resources.HasContainers) return -1;
            int[] order = resources.LocationOrder(cell);
            int best = -1;
            long bestTake = 0, left = want;
            for (int o = 0; o < resources.ContainerCount && left > 0; o++)
            {
                int c = order == null ? o : order[o];
                long have = resources.ContainerStock(c, kind);
                long take = left < have ? left : have;
                if (take > bestTake) { best = c; bestTake = take; }
                left -= take;
            }
            return best;
        }

        public int SiteSource(int site, int material) { CheckSite(site); return _source[(site - 1) * BuildMaterial.Count + material]; }

        /// <summary>离工地最近、有这种资源的仓库的格子距离；没有容器位置信息时为 0。</summary>
        private int SourceDistance(int kind, int cell, ResourceModel resources)
        {
            int[] order = resources.LocationOrder(cell);
            if (order == null) return 0;
            for (int o = 0; o < order.Length; o++)
            {
                int c = order[o];
                if (resources.ContainerStock(c, kind) > 0) return _spatial.Distance(cell, _spatial.ContainerCell(c));
            }
            return 0;
        }

        /// <summary>今天施工岗位的人手需求：需要人手的工地（送料中、施工中）的人数上限之和。</summary>
        public int Demand()
        {
            int n = 0;
            for (int i = 0; i < _count; i++)
            {
                int s = _state[i];
                if (s == ConstructionState.DeliveringMaterials || s == ConstructionState.UnderConstruction || s == ConstructionState.Planned) n += _p.Crew[_def[i]];
            }
            return n;
        }

        /// <summary>施工者的工作地点：最早一个需要人手的工地所在的 Core 格；没有时为聚落中心。</summary>
        public int WorkCell()
        {
            for (int i = 0; i < _count; i++)
            {
                int s = _state[i];
                if (s == ConstructionState.DeliveringMaterials || s == ConstructionState.UnderConstruction || s == ConstructionState.Planned) return SiteCell(i + 1);
            }
            return _centerCell;
        }

        // ---------- 查询 ----------

        public int SiteCount { get { return _count; } }
        public int Completed { get { return _completed; } }
        public int Cancelled { get { return _cancelled; } }
        public long Refunded { get { return _refunded; } }
        public long ConsumedMaterials { get { return _consumed; } }

        private void CheckSite(int site)
        {
            if (site < 1 || site > _count) throw new ArgumentOutOfRangeException("site");
        }

        public int SiteDef(int site) { CheckSite(site); return _def[site - 1]; }
        public int SiteX(int site) { CheckSite(site); return _x[site - 1]; }
        public int SiteY(int site) { CheckSite(site); return _y[site - 1]; }
        public int SiteRotation(int site) { CheckSite(site); return _rot[site - 1]; }
        public int SiteState(int site) { CheckSite(site); return _state[site - 1]; }
        public int SitePausedFrom(int site) { CheckSite(site); return _pausedFrom[site - 1]; }
        public int SiteStage(int site) { CheckSite(site); return _stage[site - 1]; }
        public long SiteWork(int site) { CheckSite(site); return _work[site - 1]; }
        public int SitePlacedDay(int site) { CheckSite(site); return _placedDay[site - 1]; }
        public int SiteDoneDay(int site) { CheckSite(site); return _doneDay[site - 1]; }
        public bool SiteSlopeWarning(int site) { CheckSite(site); return _slopeWarn[site - 1] != 0; }
        public int SiteCrew(int site) { CheckSite(site); return _crew[site - 1]; }
        public int SiteWait(int site) { CheckSite(site); return _wait[site - 1]; }
        public long SiteDelivered(int site, int material) { CheckSite(site); return _delivered[(site - 1) * BuildMaterial.Count + material]; }

        /// <summary>本阶段的施工量（千分人日）。</summary>
        public long SiteStageWork(int site)
        {
            CheckSite(site);
            int i = site - 1;
            int stage = _stage[i] >= ConstructionParams.Stages ? ConstructionParams.Stages - 1 : _stage[i];
            return _p.StageWork(_def[i], stage);
        }

        /// <summary>本阶段需要的材料（千分单位）。</summary>
        public long SiteStageMaterial(int site, int material)
        {
            CheckSite(site);
            int i = site - 1;
            if (_stage[i] >= ConstructionParams.Stages) return 0;
            return _p.StageMaterial(_def[i], _stage[i], material);
        }

        /// <summary>总进度（千分比）：已完成阶段 + 本阶段施工量占比。</summary>
        public int SiteProgressPermille(int site)
        {
            CheckSite(site);
            int i = site - 1;
            if (_state[i] == ConstructionState.Complete) return 1000;
            long stageWork = SiteStageWork(site);
            long part = stageWork <= 0 ? 0 : _work[i] * 1000 / stageWork;
            if (part > 1000) part = 1000;
            return (int)((_stage[i] * 1000 + part) / ConstructionParams.Stages);
        }

        /// <summary>工地占地中心所在的 Core 格（距离、仓库就近都用它）。</summary>
        public int SiteCell(int site)
        {
            CheckSite(site);
            int i = site - 1;
            int w, h;
            Footprint(_p, _def[i], _rot[i], out w, out h);
            return CellOfLot(_x[i] + w / 2, _y[i] + h / 2);
        }

        // ---------- 存档 ----------

        public ulong Digest()
        {
            HashSerializer hasher = new HashSerializer();
            Serialize(hasher);
            return hasher.Hash;
        }

        public void Serialize(ISerializer s)
        {
            bool reading = s.IsReading;
            int lw = _lw, lh = _lh, count = _count;
            s.Serialize(ref lw);
            s.Serialize(ref lh);
            s.Serialize(ref count);
            if (reading)
            {
                if (lw != _lw || lh != _lh) throw new InvalidDataException("建造格网格尺寸与存档不一致");
                if (count < 0 || count > ConstructionParams.MaxSites) throw new InvalidDataException("工地数量非法: " + count);
            }
            int[] def = reading ? new int[count] : _def;
            int[] x = reading ? new int[count] : _x;
            int[] y = reading ? new int[count] : _y;
            int[] rot = reading ? new int[count] : _rot;
            int[] state = reading ? new int[count] : _state;
            int[] pausedFrom = reading ? new int[count] : _pausedFrom;
            int[] stage = reading ? new int[count] : _stage;
            long[] work = reading ? new long[count] : _work;
            long[] delivered = reading ? new long[count * BuildMaterial.Count] : _delivered;
            int[] source = reading ? new int[count * BuildMaterial.Count] : _source;
            int[] placed = reading ? new int[count] : _placedDay;
            int[] done = reading ? new int[count] : _doneDay;
            int[] slope = reading ? new int[count] : _slopeWarn;
            int[] crew = reading ? new int[count] : _crew;
            int[] wait = reading ? new int[count] : _wait;
            for (int i = 0; i < count; i++)
            {
                s.Serialize(ref def[i]);
                s.Serialize(ref x[i]);
                s.Serialize(ref y[i]);
                s.Serialize(ref rot[i]);
                s.Serialize(ref state[i]);
                s.Serialize(ref pausedFrom[i]);
                s.Serialize(ref stage[i]);
                s.Serialize(ref work[i]);
                for (int m = 0; m < BuildMaterial.Count; m++) { s.Serialize(ref delivered[i * BuildMaterial.Count + m]); s.Serialize(ref source[i * BuildMaterial.Count + m]); }
                s.Serialize(ref placed[i]);
                s.Serialize(ref done[i]);
                s.Serialize(ref slope[i]);
                s.Serialize(ref crew[i]);
                s.Serialize(ref wait[i]);
            }
            int completed = _completed, cancelled = _cancelled, rejected = _rejected, lastReject = _lastReject;
            long refunded = _refunded, consumed = _consumed;
            s.Serialize(ref completed);
            s.Serialize(ref cancelled);
            s.Serialize(ref rejected);
            s.Serialize(ref lastReject);
            s.Serialize(ref refunded);
            s.Serialize(ref consumed);
            if (!reading) return;
            if (completed < 0 || cancelled < 0 || rejected < 0 || refunded < 0 || consumed < 0) throw new InvalidDataException("建造计数非法");
            int[] occ = new int[_lw * _lh];
            for (int i = 0; i < count; i++)
            {
                if (def[i] < 0 || def[i] >= _p.DefCount) throw new InvalidDataException("工地 " + (i + 1) + " 的建筑类型非法");
                if (rot[i] < 0 || rot[i] > 3) throw new InvalidDataException("工地 " + (i + 1) + " 的朝向非法");
                if (state[i] < 0 || state[i] >= ConstructionState.Count) throw new InvalidDataException("工地 " + (i + 1) + " 的状态非法");
                if (!ConstructionState.IsOpen(pausedFrom[i])) throw new InvalidDataException("工地 " + (i + 1) + " 的暂停前状态非法");
                if (stage[i] < 0 || stage[i] > ConstructionParams.Stages) throw new InvalidDataException("工地 " + (i + 1) + " 的阶段非法");
                if (work[i] < 0 || crew[i] < 0 || crew[i] > ConstructionParams.MaxCrew) throw new InvalidDataException("工地 " + (i + 1) + " 的施工量或人数非法");
                for (int m = 0; m < BuildMaterial.Count; m++)
                    if (delivered[i * BuildMaterial.Count + m] < 0 || source[i * BuildMaterial.Count + m] < -1 || source[i * BuildMaterial.Count + m] >= 64) throw new InvalidDataException("工地 " + (i + 1) + " 的材料非法");
                if (!ConstructionState.Occupies(state[i])) continue;
                int w, h;
                Footprint(_p, def[i], rot[i], out w, out h);
                for (int j = 0; j < h; j++)
                {
                    for (int k = 0; k < w; k++)
                    {
                        int lx = x[i] + k, ly = y[i] + j;
                        if (!InMap(lx, ly)) throw new InvalidDataException("工地 " + (i + 1) + " 的占地在地图外");
                        if (occ[ly * _lw + lx] != 0) throw new InvalidDataException("工地 " + (i + 1) + " 与工地 " + occ[ly * _lw + lx] + " 重叠");
                        occ[ly * _lw + lx] = i + 1;
                    }
                }
            }
            _count = count;
            _def = def;
            _x = x;
            _y = y;
            _rot = rot;
            _state = state;
            _pausedFrom = pausedFrom;
            _stage = stage;
            _work = work;
            _delivered = delivered;
            _source = source;
            _placedDay = placed;
            _doneDay = done;
            _slopeWarn = slope;
            _crew = crew;
            _wait = wait;
            _occ = occ;
            _completed = completed;
            _cancelled = cancelled;
            _rejected = rejected;
            _lastReject = lastReject;
            _refunded = refunded;
            _consumed = consumed;
        }
    }
}
