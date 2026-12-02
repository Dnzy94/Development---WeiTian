using System;
using System.Collections.Generic;
using System.IO;
using Colony.Core.Agriculture;
using Colony.Core.Kernel;
using Colony.Core.Spatial;
using Colony.Core.Storage;
using Colony.Core.Workforce;
using Colony.Core.Workshop;
using Colony.Core.World;
using Colony.IO;

namespace Colony.Runtime
{
    /// <summary>世界里可以被显示与选择的东西的种类。</summary>
    public enum WorldObjectKind
    {
        House = 0,
        Storage = 1,
        Workplace = 2,
        Field = 3
    }

    /// <summary>
    /// 一个世界对象（U1）。全部来自 Core 的真实空间数据：
    /// House = 家户住所格（SpatialModel.HomeCell）；Storage = 仓储容器格（ContainerCell，容量 &gt; 0）；
    /// Workplace = 岗位工作点格（WorkplaceCell）；Field = 农田格（AgricultureModel.CellOf）。
    /// </summary>
    public sealed class WorldObject
    {
        public WorldObjectKind Kind;
        /// <summary>家户编号 / 容器编号 / 岗位编号 / 农田下标（按种类）。</summary>
        public int Id;
        public int Cell;
        /// <summary>同一格里同种对象的序号（用于在格内错开摆放）。</summary>
        public int SlotInCell;
        public string Label = "";
        /// <summary>与这个对象相关的资源名（来自 Core 的资源名称表）：容器接收的资源、工作点的配方产出。</summary>
        public string[] Resources = new string[0];
    }

    /// <summary>
    /// U1 世界视图模型：把 Core 的空间状态整理成表现层能直接画、能被选中的数据。**只读**——不改变模拟、不进入存档或 StateHash。
    /// 静态部分（网格、地形、对象位置）在构造时读取；动态部分（植被、水深、农田阶段）用 <see cref="Refresh"/> 重新读取。
    /// 只有两样东西是表现层夹具（不是 Core 状态）：道路（从聚落中心到各对象的 L 形路径）与树木在格内的具体摆放（确定性哈希）。
    /// 标签文字（地形、岗位、对象种类的显示名）是表现层的翻译表；资源名称一律来自 Core/IO 的资源名称表，不硬编码。
    /// </summary>
    public sealed class WorldView
    {
        /// <summary>表现层专用的随机域（不在 Core 的 RngDomain 里登记，只用于摆放树木等纯视觉细节）。</summary>
        public const uint PresentationDomain = 0x55315650; // "U1VP"

        private readonly GameSession _session;
        private readonly int _width;
        private readonly int _height;
        private readonly int _cellSizeM;
        private readonly int[] _terrainClass;
        private readonly bool[] _isField;
        private readonly int[] _elevationMm;
        private readonly int[] _vegetation;
        private readonly int[] _waterDepthMm;
        private readonly int[] _fieldStage;
        private readonly List<WorldObject> _objects = new List<WorldObject>();
        private readonly int _centerCell;
        private readonly List<int[]> _roads = new List<int[]>();
        private long _refreshedTick = -1;

        public WorldView(GameSession session)
        {
            if (session == null) throw new ArgumentNullException("session");
            _session = session;
            TerrainData terrain = session.Terrain;
            _width = terrain.Width;
            _height = terrain.Height;
            _cellSizeM = ParamFiles.Read(session.ContentDirectory).ToWorldParams().Grid.CellSizeM;
            int n = _width * _height;
            _terrainClass = (int[])terrain.Cls.Clone();
            _elevationMm = (int[])terrain.H.Clone();
            _vegetation = new int[n];
            _waterDepthMm = new int[n];
            BuildObjects();
            _fieldStage = new int[CountKind(WorldObjectKind.Field)];
            _isField = new bool[_width * _height];
            foreach (WorldObject o in _objects) if (o.Kind == WorldObjectKind.Field) _isField[o.Cell] = true;
            _centerCell = Centroid();
            BuildRoads();
            Refresh();
        }

        public int Width { get { return _width; } }
        public int Height { get { return _height; } }
        public int CellCount { get { return _width * _height; } }
        public int CellSizeM { get { return _cellSizeM; } }
        public int CenterCell { get { return _centerCell; } }
        public IList<WorldObject> Objects { get { return _objects.AsReadOnly(); } }
        /// <summary>道路（表现层夹具）：每条是一串相邻格子编号。</summary>
        public IList<int[]> Roads { get { return _roads.AsReadOnly(); } }

        public int CellX(int cell) { return cell % _width; }
        public int CellY(int cell) { return cell / _width; }
        public int CellOf(int x, int y) { return y * _width + x; }
        public bool InBounds(int x, int y) { return x >= 0 && y >= 0 && x < _width && y < _height; }

        public int TerrainClassAt(int cell) { return _terrainClass[cell]; }
        public int ElevationMmAt(int cell) { return _elevationMm[cell]; }
        public int VegetationAt(int cell) { return _vegetation[cell]; }
        public int WaterDepthMmAt(int cell) { return _waterDepthMm[cell]; }
        public bool IsWater(int cell) { return _terrainClass[cell] == TerrainClass.River || _waterDepthMm[cell] > 0; }

        /// <summary>农田当前阶段（Core 的 AgricultureModel 阶段编号）。fieldIndex 是 Field 对象的 Id。</summary>
        public int FieldStage(int fieldIndex) { return _fieldStage[fieldIndex]; }

        private int CountKind(WorldObjectKind kind)
        {
            int c = 0;
            for (int i = 0; i < _objects.Count; i++) { if (_objects[i].Kind == kind) c++; }
            return c;
        }

        // ---------- 静态对象 ----------

        private void BuildObjects()
        {
            Simulation sim = _session.Simulation;
            SpatialPlayerView spatial = sim.Player.Get<SpatialPlayerView>();
            SpatialOracleView spatialOracle = sim.Oracle.Get<SpatialOracleView>();
            StorageOracleView storage = sim.Oracle.Get<StorageOracleView>();
            AgricultureOracleView agri = sim.Oracle.Get<AgricultureOracleView>();
            string content = _session.ContentDirectory;
            WorkshopParams workshop = WorkshopParamFile.Read(Path.Combine(content, "workshop.json"));
            StorageParams storageParams = StorageParamFile.Read(Path.Combine(content, "storage.json"));
            Dictionary<long, int> slots = new Dictionary<long, int>();

            for (int h = 1; h <= spatialOracle.HouseholdCount; h++)
            {
                if (!spatial.HasHome(h)) continue; // K4：新建的家户没有住宅
                Add(WorldObjectKind.House, h, spatial.HomeCell(h), "House (household " + h + ")", new string[0], slots);
            }

            for (int c = 0; c < storage.ContainerCount; c++)
            {
                if (storage.ContainerCapacity(c) <= 0) continue;
                List<string> accepts = new List<string>();
                for (int k = 0; k < ResourceKind.ExtendedCount && k < StorageParamFile.ResourceNameCount; k++)
                    if (storageParams.Accepts(c, k)) accepts.Add(StorageParamFile.ResourceName(k));
                Add(WorldObjectKind.Storage, c, spatial.ContainerCell(c), "Storage (container " + c + ")", accepts.ToArray(), slots);
            }

            for (int j = 1; j <= Job.Count; j++)
            {
                List<string> outputs = new List<string>();
                if (j == Job.Farming) outputs.Add(StorageParamFile.ResourceName(ResourceKind.Food));
                for (int r = 0; r < Craft.Count; r++)
                {
                    if (workshop.Job[r] != j) continue;
                    string name = StorageParamFile.ResourceName(workshop.OutKind[r]);
                    if (!outputs.Contains(name)) outputs.Add(name);
                }
                Add(WorldObjectKind.Workplace, j, spatial.WorkplaceCell(j), WorkplaceLabel(j), outputs.ToArray(), slots);
            }

            for (int f = 0; f < agri.FieldCount; f++)
                Add(WorldObjectKind.Field, f, agri.FieldCell(f), FieldLabel(f), new string[0], slots);
        }

        /// <summary>农田的显示名（ADR-0045：田归聚落所有，不再写田主家户）。</summary>
        public static string FieldLabel(int field) { return "Farm field " + (field + 1) + " (settlement)"; }

        private void Add(WorldObjectKind kind, int id, int cell, string label, string[] resources, Dictionary<long, int> slots)
        {
            if (cell < 0 || cell >= _width * _height) return;
            long key = (long)cell * 8 + (int)kind;
            int slot;
            slots.TryGetValue(key, out slot);
            slots[key] = slot + 1;
            WorldObject o = new WorldObject();
            o.Kind = kind;
            o.Id = id;
            o.Cell = cell;
            o.SlotInCell = slot;
            o.Label = label;
            o.Resources = resources;
            _objects.Add(o);
        }

        private int Centroid()
        {
            long sx = 0, sy = 0;
            int n = 0;
            for (int i = 0; i < _objects.Count; i++)
            {
                if (_objects[i].Kind == WorldObjectKind.Field) continue;
                sx += CellX(_objects[i].Cell);
                sy += CellY(_objects[i].Cell);
                n++;
            }
            int c = n == 0 ? CellOf(_width / 2, _height / 2) : CellOf((int)(sx / n), (int)(sy / n));
            // C0：中心（道路汇集点、中心空地）不得落在农田或河道上；落在上面时改用最近的非农田陆地格（同距离取格号小者）
            if (!_isField[c] && _terrainClass[c] != TerrainClass.River) return c;
            int best = c, bestD = int.MaxValue;
            for (int k = 0; k < _width * _height; k++)
            {
                if (_isField[k] || _terrainClass[k] == TerrainClass.River) continue;
                int d = System.Math.Abs(CellX(k) - CellX(c)) + System.Math.Abs(CellY(k) - CellY(c));
                if (d < bestD) { bestD = d; best = k; }
            }
            return best;
        }

        // ---------- 道路与路线（表现层夹具）----------

        private void BuildRoads()
        {
            HashSet<int> seen = new HashSet<int>();
            for (int i = 0; i < _objects.Count; i++)
            {
                WorldObject o = _objects[i];
                if (o.Kind == WorldObjectKind.Field || o.Cell == _centerCell || !seen.Add(o.Cell)) continue;
                _roads.Add(Route(_centerCell, o.Cell));
            }
        }

        private readonly Dictionary<long, int[]> _routeCache = new Dictionary<long, int[]>();

        /// <summary>
        /// 表现层路线（U2）：4 邻接网格上的最短路（Dijkstra，整数代价），尽量不穿水：陆地 10、森林 14、丘陵 16、农田 60（C0：避免无意义地穿过农田）、
        /// 水面 400（只有河把两边隔开时才渡过，显示层在这里画桥）。
        /// 同代价时按格子编号小者优先，结果确定。只用于画道路与居民的日常移动，不进入 Core、不影响任何模拟结果。含两端。
        /// 地形是静态的（用地形类别，不用当天水深），所以路线每局不变。
        /// </summary>
        public int[] Route(int from, int to)
        {
            long key = (long)from * 100000 + to;
            int[] cached;
            if (_routeCache.TryGetValue(key, out cached)) return cached;
            int n = _width * _height;
            int[] dist = new int[n];
            int[] prev = new int[n];
            bool[] done = new bool[n];
            for (int i = 0; i < n; i++) { dist[i] = int.MaxValue; prev[i] = -1; }
            dist[from] = 0;
            while (true)
            {
                int u = -1;
                for (int i = 0; i < n; i++) { if (!done[i] && dist[i] != int.MaxValue && (u < 0 || dist[i] < dist[u])) u = i; }
                if (u < 0 || u == to) break;
                done[u] = true;
                int ux = CellX(u), uy = CellY(u);
                for (int d = 0; d < 4; d++)
                {
                    int nx = ux + (d == 0 ? 1 : d == 1 ? -1 : 0), ny = uy + (d == 2 ? 1 : d == 3 ? -1 : 0);
                    if (!InBounds(nx, ny)) continue;
                    int v = CellOf(nx, ny);
                    if (done[v]) continue;
                    int cost = StepCost(v);
                    if (dist[u] + cost < dist[v]) { dist[v] = dist[u] + cost; prev[v] = u; }
                }
            }
            List<int> path = new List<int>();
            for (int c = to; c >= 0; c = prev[c]) { path.Add(c); if (c == from) break; }
            path.Reverse();
            int[] result = path.ToArray();
            _routeCache[key] = result;
            return result;
        }

        private int StepCost(int cell)
        {
            if (_isField[cell] && _terrainClass[cell] != TerrainClass.River) return 60; // C0：路尽量绕开农田（代价 60 = 普通陆地的 6 倍，100 种子实测穿田格 91 → 24；只有绕路更远时才穿过）
            switch (_terrainClass[cell])
            {
                case TerrainClass.River: return 400;
                case TerrainClass.Forest: return 14;
                case TerrainClass.Hills: return 16;
                default: return 10;
            }
        }

        // ---------- 动态部分 ----------

        /// <summary>重新读取植被、水深、农田阶段（每个 tick 最多一次）。只读视图，不改变模拟。返回是否真的重读。</summary>
        public bool Refresh()
        {
            Simulation sim = _session.Simulation;
            if (_refreshedTick == sim.Tick) return false;
            LandPlayerView land = sim.Player.Get<LandPlayerView>();
            WaterPlayerView water = sim.Player.Get<WaterPlayerView>();
            AgricultureOracleView agri = sim.Oracle.Get<AgricultureOracleView>();
            for (int c = 0; c < _width * _height; c++)
            {
                _vegetation[c] = land == null ? 0 : land.VegetationAt(c);
                _waterDepthMm[c] = water == null ? 0 : water.DepthMm(c);
            }
            for (int f = 0; f < _fieldStage.Length && agri != null; f++) _fieldStage[f] = agri.FieldStage(f);
            _refreshedTick = sim.Tick;
            return true;
        }

        // ---------- 表现层摆放（确定性）----------

        /// <summary>森林格里的树木数量（表现层）：森林 6–10 棵、其他格按植被偶尔 0–2 棵；水面没有树。</summary>
        public int TreeCount(int cell)
        {
            if (IsWater(cell)) return 0;
            int veg = _vegetation[cell];
            if (_terrainClass[cell] == TerrainClass.Forest) return 6 + veg * 4 / 1001;
            if (_terrainClass[cell] == TerrainClass.Hills) return veg > 600 ? 1 : 0;
            return veg > 800 ? 1 + Hash(cell, 99, 2) : 0;
        }

        /// <summary>格内第 i 个视觉物件的偏移（千分比，0–999，相对格子左下角）。同种子、同格、同 i 永远相同。</summary>
        public void Scatter(int cell, int i, out int xPermille, out int yPermille)
        {
            xPermille = 80 + Hash(cell, i * 2, 840);
            yPermille = 80 + Hash(cell, i * 2 + 1, 840);
        }

        /// <summary>表现层确定性哈希：0 到 bound − 1。使用 Core 的纯函数键控随机（不改变任何模拟状态）。</summary>
        public int Hash(int cell, int salt, int bound)
        {
            return Rng.Roll(_session.Seed, PresentationDomain, cell, salt, bound);
        }

        /// <summary>整个世界视图的摘要（测试用）：地形、对象、道路、树木摆放。</summary>
        public ulong Digest()
        {
            HashSerializer h = new HashSerializer();
            int w = _width, hh = _height, cs = _cellSizeM, center = _centerCell;
            h.Serialize(ref w); h.Serialize(ref hh); h.Serialize(ref cs); h.Serialize(ref center);
            for (int c = 0; c < _width * _height; c++)
            {
                int t = _terrainClass[c], e = _elevationMm[c], trees = TreeCount(c);
                h.Serialize(ref t); h.Serialize(ref e); h.Serialize(ref trees);
                for (int i = 0; i < trees; i++) { int x, y; Scatter(c, i, out x, out y); h.Serialize(ref x); h.Serialize(ref y); }
            }
            for (int i = 0; i < _objects.Count; i++)
            {
                int k = (int)_objects[i].Kind, id = _objects[i].Id, cell = _objects[i].Cell, slot = _objects[i].SlotInCell;
                h.Serialize(ref k); h.Serialize(ref id); h.Serialize(ref cell); h.Serialize(ref slot);
            }
            for (int r = 0; r < _roads.Count; r++) for (int i = 0; i < _roads[r].Length; i++) { int c = _roads[r][i]; h.Serialize(ref c); }
            return h.Hash;
        }

        // ---------- 显示名（表现层翻译表）----------

        public static string TerrainLabel(int terrainClass)
        {
            switch (terrainClass)
            {
                case TerrainClass.River: return "River (water, not buildable)";
                case TerrainClass.Floodplain: return "Floodplain (low, floods)";
                case TerrainClass.Terrace: return "Grassland (terrace)";
                case TerrainClass.Forest: return "Forest";
                case TerrainClass.Hills: return "Rough hills";
                default: return "Unknown terrain " + terrainClass;
            }
        }

        public static string JobLabel(int job)
        {
            switch (job)
            {
                case Job.Farming: return "Farming";
                case Job.Forestry: return "Forestry";
                case Job.Mining: return "Mining";
                case Job.Crafting: return "Crafting";
                case Job.Textile: return "Textile";
                case Job.Cooking: return "Cooking";
                case Job.Construction: return "Construction";
                default: return "Job " + job;
            }
        }

        public static string WorkplaceLabel(int job)
        {
            switch (job)
            {
                case Job.Farming: return "Farm yard (Farming)";
                case Job.Forestry: return "Logging camp (Forestry)";
                case Job.Mining: return "Quarry / clay pit (Mining)";
                default: return "Workshop (" + JobLabel(job) + ")";
            }
        }

        public static string FieldStageLabel(int stage)
        {
            switch (stage)
            {
                case AgricultureModel.Idle: return "idle";
                case AgricultureModel.Growing: return "growing";
                case AgricultureModel.Ripe: return "ripe";
                default: return "stage " + stage;
            }
        }

        /// <summary>某一格的说明文字（选中地面时显示）。</summary>
        public string DescribeCell(int cell)
        {
            string text = "Ground: " + TerrainLabel(_terrainClass[cell]) + "\nPosition: " + CellX(cell) + "," + CellY(cell)
                + "\nElevation: " + (_elevationMm[cell] / 1000.0).ToString("0.0") + " m\nVegetation: " + _vegetation[cell] + " / 1000";
            if (_waterDepthMm[cell] > 0) text += "\nWater depth: " + _waterDepthMm[cell] + " mm";
            return text;
        }

        /// <summary>某个对象的说明文字（选中建筑、农田、工作点时显示）。不显示任何产量数字。</summary>
        public string DescribeObject(WorldObject o)
        {
            string text = o.Label + "\nPosition: " + CellX(o.Cell) + "," + CellY(o.Cell) + "\nTerrain: " + TerrainLabel(_terrainClass[o.Cell]);
            if (o.Kind == WorldObjectKind.Field) text += "\nField: " + FieldStageLabel(_fieldStage[o.Id]);
            if (o.Resources.Length > 0) text += (o.Kind == WorldObjectKind.Storage ? "\nStores: " : "\nProduces: ") + string.Join(", ", o.Resources);
            return text;
        }
    }
}
