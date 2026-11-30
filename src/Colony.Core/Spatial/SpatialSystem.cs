using System;
using System.IO;
using Colony.Core.Kernel;
using Colony.Core.Population;
using Colony.Core.World;

namespace Colony.Core.Spatial
{
    /// <summary>
    /// 空间系统：只持有位置状态，没有每日结算。排在人口之后、其余经济系统之前（它们都读取这里的位置）。
    /// 存档：参数指纹 + 位置（暂存、校验后才替换）。
    /// </summary>
    public sealed class SpatialSystem : ISystem
    {
        private readonly SpatialParams _params;
        private readonly TerrainData _terrain;
        private readonly PopulationSystem _population;
        private SpatialModel _model;

        public SpatialSystem(SpatialParams parameters, TerrainData terrain, PopulationSystem population)
        {
            if (parameters == null) throw new ArgumentNullException("parameters");
            if (terrain == null) throw new ArgumentNullException("terrain");
            if (population == null) throw new ArgumentNullException("population");
            parameters.Validate();
            _params = parameters;
            _terrain = terrain;
            _population = population;
        }

        public string Name { get { return "spatial"; } }
        public SpatialModel Model { get { return _model; } }
        public SpatialParams Parameters { get { return _params; } }

        public void Attach(SimContext context)
        {
            if (_population.Model == null) throw new InvalidOperationException("空间系统必须排在人口系统之后");
            _model = new SpatialModel(_params, _terrain, _population.Model.HouseholdCount);
            context.Player.Register(new SpatialPlayerView(this));
            context.Oracle.Register(new SpatialOracleView(this));
        }

        public void Update(SimContext context)
        {
        }

        public bool TryHandle(ICommand command, SimContext context)
        {
            return false;
        }

        public void Serialize(ISerializer s)
        {
            ulong fingerprint = _params.Fingerprint();
            s.Serialize(ref fingerprint);
            if (s.IsReading && fingerprint != _params.Fingerprint())
                throw new InvalidDataException("空间参数与存档不一致：存档来自另一套空间参数");
            _model.Serialize(s);
        }
    }

    /// <summary>玩家可知：自己聚落里各处的位置（住所、容器、工作点）。不含距离评分与任何决策细节。</summary>
    public sealed class SpatialPlayerView
    {
        private readonly SpatialSystem _system;

        internal SpatialPlayerView(SpatialSystem system)
        {
            _system = system;
        }

        public int Width { get { return _system.Model.Width; } }
        public int Height { get { return _system.Model.Height; } }
        public int HomeCell(int household) { return _system.Model.HomeCell(household); }
        public int ContainerCell(int container) { return _system.Model.ContainerCell(container); }
        public int WorkplaceCell(int job) { return _system.Model.WorkplaceCell(job); }
    }

    /// <summary>真相视图：位置、任意两格的距离、哈希。</summary>
    public sealed class SpatialOracleView
    {
        private readonly SpatialSystem _system;

        internal SpatialOracleView(SpatialSystem system)
        {
            _system = system;
        }

        public int Width { get { return _system.Model.Width; } }
        public int Height { get { return _system.Model.Height; } }
        public int HouseholdCount { get { return _system.Model.HouseholdCount; } }
        public int HomeCell(int household) { return _system.Model.HomeCell(household); }
        public int ContainerCell(int container) { return _system.Model.ContainerCell(container); }
        public int WorkplaceCell(int job) { return _system.Model.WorkplaceCell(job); }
        public int Distance(int cellA, int cellB) { return _system.Model.Distance(cellA, cellB); }
        public int DistanceWeight { get { return _system.Parameters.DistanceWeight; } }
        public ulong Digest() { return _system.Model.Digest(); }
    }
}
