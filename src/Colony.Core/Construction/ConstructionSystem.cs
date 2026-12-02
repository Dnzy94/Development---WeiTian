using System;
using System.IO;
using Colony.Core.Agriculture;
using Colony.Core.Kernel;
using Colony.Core.Population;
using Colony.Core.Spatial;
using Colony.Core.Storage;
using Colony.Core.Workforce;
using Colony.Core.World;

namespace Colony.Core.Construction
{
    /// <summary>命令：放置一座建筑（TypeId 60）。建造格坐标（占地左上角）、朝向 0..3。执行时重新检查合法性，不合法被拒绝并记原因。</summary>
    public sealed class PlaceBuildingCommand : ICommand
    {
        public const int Id = 60;
        public int DefId;
        public int X;
        public int Y;
        public int Rotation;

        public PlaceBuildingCommand() { }

        public PlaceBuildingCommand(int def, int x, int y, int rotation)
        {
            DefId = def;
            X = x;
            Y = y;
            Rotation = rotation;
        }

        public int TypeId { get { return Id; } }

        public void Serialize(ISerializer s)
        {
            s.Serialize(ref DefId);
            s.Serialize(ref X);
            s.Serialize(ref Y);
            s.Serialize(ref Rotation);
        }
    }

    /// <summary>命令：修一段横平竖直的路（TypeId 61），水上的格自动成为桥。整段合法才执行。</summary>
    public sealed class PlaceRoadCommand : ICommand
    {
        public const int Id = 61;
        public int X0;
        public int Y0;
        public int X1;
        public int Y1;

        public PlaceRoadCommand() { }

        public PlaceRoadCommand(int x0, int y0, int x1, int y1)
        {
            X0 = x0;
            Y0 = y0;
            X1 = x1;
            Y1 = y1;
        }

        public int TypeId { get { return Id; } }

        public void Serialize(ISerializer s)
        {
            s.Serialize(ref X0);
            s.Serialize(ref Y0);
            s.Serialize(ref X1);
            s.Serialize(ref Y1);
        }
    }

    /// <summary>命令：暂停 / 恢复一个工地（TypeId 62）。Paused = 1 暂停、0 恢复。</summary>
    public sealed class SetSitePausedCommand : ICommand
    {
        public const int Id = 62;
        public int SiteId;
        public int Paused;

        public SetSitePausedCommand() { }

        public SetSitePausedCommand(int site, bool paused)
        {
            SiteId = site;
            Paused = paused ? 1 : 0;
        }

        public int TypeId { get { return Id; } }

        public void Serialize(ISerializer s)
        {
            s.Serialize(ref SiteId);
            s.Serialize(ref Paused);
        }
    }

    /// <summary>命令：取消一个工地（TypeId 63）。未用掉的材料按比例退回。</summary>
    public sealed class CancelSiteCommand : ICommand
    {
        public const int Id = 63;
        public int SiteId;

        public CancelSiteCommand() { }

        public CancelSiteCommand(int site)
        {
            SiteId = site;
        }

        public int TypeId { get { return Id; } }

        public void Serialize(ISerializer s)
        {
            s.Serialize(ref SiteId);
        }
    }

    /// <summary>
    /// 建造系统（C2 / ADR-0048）：排在工坊之后、劳动力之前。
    /// - 每天第一个 tick：用今天能干活的施工者推进所有工地（送料、施工、完成）；劳动力系统随后按工地需求调整施工岗位人数（从明天起生效）。
    /// - 命令：放置建筑、修路 / 桥、暂停 / 恢复、取消。命令在下一个 tick 边界执行，执行时重新检查合法性。
    /// - 存档：参数指纹 + 处理天数 + 工地登记表。
    /// </summary>
    public sealed class ConstructionSystem : ISystem
    {
        private readonly ConstructionParams _params;
        private readonly TerrainData _terrain;
        private readonly SpatialSystem _spatial;
        private readonly AgricultureSystem _agriculture;
        private readonly StorageSystem _storage;
        private readonly PopulationSystem _population;
        private WorkforceSystem _workforce;
        private ConstructionModel _model;
        private HousingModel _housing;
        private int _processedDays;
        private int _day;

        public ConstructionSystem(ConstructionParams parameters, TerrainData terrain, SpatialSystem spatial, AgricultureSystem agriculture, StorageSystem storage, PopulationSystem population)
        {
            if (population == null) throw new ArgumentNullException("population");
            _population = population;
            if (parameters == null) throw new ArgumentNullException("parameters");
            if (terrain == null) throw new ArgumentNullException("terrain");
            if (spatial == null) throw new ArgumentNullException("spatial");
            if (agriculture == null) throw new ArgumentNullException("agriculture");
            if (storage == null) throw new ArgumentNullException("storage");
            parameters.Validate();
            _params = parameters;
            _terrain = terrain;
            _spatial = spatial;
            _agriculture = agriculture;
            _storage = storage;
        }

        public string Name { get { return "construction"; } }
        public ConstructionModel Model { get { return _model; } }
        /// <summary>C2.2A：住宅（从建造、空间、人口推导，不存档；读取前调用 Refresh）。</summary>
        public HousingModel Housing { get { return _housing; } }
        public ConstructionParams Parameters { get { return _params; } }
        public int ProcessedDays { get { return _processedDays; } }

        /// <summary>装配期：施工者来自劳动力系统（施工岗位）。劳动力系统排在本系统之后，Attach 时把施工岗位接到这里。</summary>
        public void ConnectWorkforce(WorkforceSystem workforce)
        {
            if (workforce == null) throw new ArgumentNullException("workforce");
            if (_model != null) throw new InvalidOperationException("必须在 Attach 之前连接劳动力系统");
            _workforce = workforce;
            workforce.ConfigureConstruction(this);
        }

        public static void RegisterCommands(CommandRegistry registry)
        {
            if (registry == null) throw new ArgumentNullException("registry");
            registry.Register(PlaceBuildingCommand.Id, delegate { return new PlaceBuildingCommand(); });
            registry.Register(PlaceRoadCommand.Id, delegate { return new PlaceRoadCommand(); });
            registry.Register(SetSitePausedCommand.Id, delegate { return new SetSitePausedCommand(); });
            registry.Register(CancelSiteCommand.Id, delegate { return new CancelSiteCommand(); });
        }

        public void Attach(SimContext context)
        {
            if (_spatial.Model == null || _agriculture.Model == null || _storage.Resources == null)
                throw new InvalidOperationException("建造系统必须排在空间、农业、仓储系统之后");
            if (_workforce == null) throw new InvalidOperationException("建造系统需要先连接劳动力系统（ConnectWorkforce）");
            SpatialParams sp = _spatial.Parameters;
            int cx = Clamp(sp.CenterX, _terrain.Width), cy = Clamp(sp.CenterY, _terrain.Height);
            _model = new ConstructionModel(_params, _terrain, _spatial.Model, cy * _terrain.Width + cx, _agriculture.Model);
            if (_population.Model == null) throw new InvalidOperationException("建造系统必须排在人口系统之后");
            _housing = new HousingModel(_model, _spatial.Model, _population.Model);
            context.Player.Register(new ConstructionPlayerView(this));
            context.Player.Register(new HousingPlayerView(this));
            context.Oracle.Register(new ConstructionOracleView(this));
        }

        private static int Clamp(int v, int n) { return v < 0 ? 0 : (v >= n ? n - 1 : v); }

        public void Update(SimContext context)
        {
            if (context.Tick % context.Config.TicksPerDay != 0) return;
            _day = (int)(context.Tick / context.Config.TicksPerDay);
            WorkforceModel work = _workforce.Model;
            int[] builders = work == null ? new int[0] : work.FitWorkersOf(Job.Construction);
            _model.Day(_storage.Resources, builders, _day);
            _processedDays++;
        }

        public bool TryHandle(ICommand command, SimContext context)
        {
            int day = (int)(context.Tick / context.Config.TicksPerDay);
            PlaceBuildingCommand place = command as PlaceBuildingCommand;
            if (place != null)
            {
                _model.PlaceBuilding(place.DefId, place.X, place.Y, place.Rotation, day);
                return true;
            }
            PlaceRoadCommand road = command as PlaceRoadCommand;
            if (road != null)
            {
                _model.PlaceRoad(road.X0, road.Y0, road.X1, road.Y1, day);
                return true;
            }
            SetSitePausedCommand pause = command as SetSitePausedCommand;
            if (pause != null)
            {
                if (pause.Paused != 0 && pause.Paused != 1) _model.SetPaused(0, false); // 非法数值：按非法工地计入 Rejected
                else _model.SetPaused(pause.SiteId, pause.Paused == 1);
                return true;
            }
            CancelSiteCommand cancel = command as CancelSiteCommand;
            if (cancel != null)
            {
                _model.Cancel(cancel.SiteId, _storage.Resources);
                return true;
            }
            return false;
        }

        public void Serialize(ISerializer s)
        {
            ulong fingerprint = _params.Fingerprint();
            s.Serialize(ref fingerprint);
            if (s.IsReading && fingerprint != _params.Fingerprint())
                throw new InvalidDataException("建造参数与存档不一致：存档来自另一套建造参数");
            int processed = _processedDays;
            s.Serialize(ref processed);
            if (s.IsReading && processed < 0) throw new InvalidDataException("建造处理天数非法");
            _model.Serialize(s);
            _processedDays = processed;
        }
    }

    /// <summary>
    /// 玩家视图：建造是玩家自己规划的，工地、进度、缺什么都是玩家可知的事实；合法性检查与 Core 同一套（预览调用它）。
    /// </summary>
    public sealed class ConstructionPlayerView
    {
        private readonly ConstructionSystem _system;

        internal ConstructionPlayerView(ConstructionSystem system)
        {
            _system = system;
        }

        private ConstructionModel M { get { return _system.Model; } }

        public ConstructionParams Parameters { get { return _system.Parameters; } }
        public int LotsWide { get { return M.LotsWide; } }
        public int LotsHigh { get { return M.LotsHigh; } }
        public int DefCount { get { return _system.Parameters.DefCount; } }
        public int RoadDef { get { return _system.Parameters.RoadDef(); } }
        public int BridgeDef { get { return _system.Parameters.BridgeDef(); } }

        public PlacementResult CheckBuilding(int def, int x, int y, int rotation) { return M.CheckBuilding(def, x, y, rotation); }
        public PlacementResult CheckRoad(int x0, int y0, int x1, int y1) { return M.CheckRoad(x0, y0, x1, y1); }
        public int Occupant(int lx, int ly) { return M.Occupant(lx, ly); }
        public int RoadShapeAt(int lx, int ly) { return M.RoadShapeAt(lx, ly); }
        public int RoadMask(int lx, int ly) { return M.RoadMask(lx, ly); }
        public int LotHeightMm(int lx, int ly) { return M.LotHeightMm(lx, ly); }
        public bool InBuildArea(int lx, int ly) { return M.InBuildArea(lx, ly); }

        public int SiteCount { get { return M.SiteCount; } }
        public int SiteDef(int site) { return M.SiteDef(site); }
        public int SiteX(int site) { return M.SiteX(site); }
        public int SiteY(int site) { return M.SiteY(site); }
        public int SiteRotation(int site) { return M.SiteRotation(site); }
        public int SiteState(int site) { return M.SiteState(site); }
        public int SitePausedFrom(int site) { return M.SitePausedFrom(site); }
        public int SiteStage(int site) { return M.SiteStage(site); }
        public int SiteProgressPermille(int site) { return M.SiteProgressPermille(site); }
        public int SiteCrew(int site) { return M.SiteCrew(site); }
        public int SiteWait(int site) { return M.SiteWait(site); }
        public bool SiteSlopeWarning(int site) { return M.SiteSlopeWarning(site); }
        public long SiteDelivered(int site, int material) { return M.SiteDelivered(site, material); }
        public long SiteStageMaterial(int site, int material) { return M.SiteStageMaterial(site, material); }
        public int SiteCell(int site) { return M.SiteCell(site); }
        public int SiteDoneDay(int site) { return M.SiteDoneDay(site); }

        public int Completed { get { return M.Completed; } }
        public int Rejected { get { return M.Rejected; } }
        public int LastReject { get { return M.LastReject; } }
        public int Demand { get { return M.Demand(); } }
    }

    /// <summary>
    /// C2.2A 住宅的玩家视图：哪间住宅、容量、住了哪个家户、几个人、是否空置、是否超员。都是玩家看得见的事实。
    /// 读取前调用 Refresh()（按当前模拟状态重算，不改变模拟）。
    /// </summary>
    public sealed class HousingPlayerView
    {
        private readonly ConstructionSystem _system;

        internal HousingPlayerView(ConstructionSystem system)
        {
            _system = system;
        }

        private HousingModel H { get { return _system.Housing; } }

        public void Refresh() { H.Refresh(); }
        public int HouseCount { get { return H.HouseCount; } }
        public int Origin(int house) { return H.Origin(house); }
        public int Reference(int house) { return H.Reference(house); }
        public int Cell(int house) { return H.Cell(house); }
        public int Capacity(int house) { return H.Capacity(house); }
        public int Occupant(int house) { return H.Occupant(house); }
        public int Residents(int house) { return H.Residents(house); }
        public bool IsVacant(int house) { return H.IsVacant(house); }
        public bool IsOvercrowded(int house) { return H.IsOvercrowded(house); }
        public int HomeOf(int household) { return H.HomeOf(household); }
        public int HouseOfSite(int site) { return H.HouseOfSite(site); }
        public int TotalCapacity { get { return H.TotalCapacity; } }
        public int HousedResidents { get { return H.HousedResidents; } }
        public int OccupiedHouses { get { return H.OccupiedHouses; } }
        public int VacantHouses { get { return H.VacantHouses; } }
        public int BuiltHouses { get { return H.BuiltHouses; } }
        public int OvercrowdedHouseholds { get { return H.OvercrowdedHouseholds; } }
        public int Shortfall { get { return H.Shortfall; } }
        /// <summary>K4：住在没有住宅的家户里的在世居民数。</summary>
        public int UnhousedResidents { get { return H.UnhousedResidents; } }
    }

    /// <summary>真相视图：同玩家视图，另加施工量、计数、摘要。</summary>
    public sealed class ConstructionOracleView
    {
        private readonly ConstructionSystem _system;

        internal ConstructionOracleView(ConstructionSystem system)
        {
            _system = system;
        }

        private ConstructionModel M { get { return _system.Model; } }

        public ConstructionModel Model { get { return M; } }
        public int ProcessedDays { get { return _system.ProcessedDays; } }
        public int SiteCount { get { return M.SiteCount; } }
        public int SiteState(int site) { return M.SiteState(site); }
        public int SiteStage(int site) { return M.SiteStage(site); }
        public long SiteWork(int site) { return M.SiteWork(site); }
        public int SiteCrew(int site) { return M.SiteCrew(site); }
        public long SiteDelivered(int site, int material) { return M.SiteDelivered(site, material); }
        public int Completed { get { return M.Completed; } }
        public int Cancelled { get { return M.Cancelled; } }
        public int Rejected { get { return M.Rejected; } }
        public long Refunded { get { return M.Refunded; } }
        public long ConsumedMaterials { get { return M.ConsumedMaterials; } }
        public int Demand { get { return M.Demand(); } }
        public ulong Digest() { return M.Digest(); }
    }
}
