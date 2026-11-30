using System;
using System.IO;
using Colony.Core.Kernel;

namespace Colony.Core.World
{
    /// <summary>
    /// 水系统：把 WaterModel 接进 Simulation。
    /// - 必须排在气候系统之后：每天的第一个 tick（tick % TicksPerDay == 0）从气候取当天的气温与降水，推进一天。
    /// - 世界创建时（Attach）先运行预热年（年序号 0，全局日 0 到 359）：积雪、土壤蓄水与两个水库需要预热。
    ///   预热结果可由种子与参数重建，不进存档；游戏 tick 0 之前的状态就是预热结束时的状态（ADR-0008）。
    /// - 存档写入：水参数指纹、地形摘要、水状态。读档时参数或地形不一致都会被拒绝。
    /// 不依赖玩家行为；地形是静态的，由调用方生成并传入（地形不是系统，不存档，只校验摘要，ADR-0007）。
    /// </summary>
    public sealed class WaterSystem : ISystem
    {
        private readonly WaterParams _params;
        private readonly TerrainData _terrain;
        private readonly ClimateSystem _climate;
        private readonly ulong _terrainDigest;
        private WaterModel _model;
        private SimContext _context;

        public WaterSystem(WaterParams parameters, TerrainData terrain, ClimateSystem climate)
        {
            if (parameters == null) throw new ArgumentNullException("parameters");
            if (terrain == null) throw new ArgumentNullException("terrain");
            if (climate == null) throw new ArgumentNullException("climate");
            parameters.Validate();
            _params = parameters;
            _terrain = terrain;
            _climate = climate;
            _terrainDigest = terrain.Digest();
        }

        public string Name { get { return "water"; } }

        public WaterModel Model { get { return _model; } }

        public WaterParams Parameters { get { return _params; } }

        public TerrainData Terrain { get { return _terrain; } }

        /// <summary>已经处理到的最后一个全局日序号。tick 0（尚未处理任何游戏日）时是预热年的最后一天 359。</summary>
        public int ProcessedThroughGlobalDay
        {
            get
            {
                int ticksPerDay = _context.Config.TicksPerDay;
                int processedGameDays = (int)((_context.Tick + ticksPerDay - 1) / ticksPerDay);
                return ClimateSystem.FirstGameYear * ClimateModel.DaysPerYear + processedGameDays - 1;
            }
        }

        public void Attach(SimContext context)
        {
            if (_climate.Model == null)
                throw new InvalidOperationException("水系统必须排在气候系统之后（Simulation 的系统列表里气候在前）");
            _context = context;
            _model = new WaterModel(_params, _terrain);
            for (int g = 0; g < ClimateSystem.FirstGameYear * ClimateModel.DaysPerYear; g++)
            {
                DayWeather weather = _climate.Model.Weather(g);
                _model.StepDay(weather.Temperature01C, weather.Rain01mm);
            }
            context.Player.Register(new WaterPlayerView(this));
            context.Oracle.Register(new WaterOracleView(this));
        }

        public void Update(SimContext context)
        {
            if (context.Tick % context.Config.TicksPerDay != 0) return;
            int globalDay = ClimateSystem.FirstGameYear * ClimateModel.DaysPerYear + (int)(context.Tick / context.Config.TicksPerDay);
            DayWeather weather = _climate.Model.Weather(globalDay);
            _model.StepDay(weather.Temperature01C, weather.Rain01mm);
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
                throw new InvalidDataException("水参数与存档不一致：存档来自另一套水参数");
            ulong terrain = _terrainDigest;
            s.Serialize(ref terrain);
            if (s.IsReading && terrain != _terrainDigest)
                throw new InvalidDataException("地形与存档不一致：存档来自另一个地形（种子或世界参数不同）");
            _model.Serialize(s);
        }
    }

    /// <summary>
    /// 玩家可知：今天河面的水位（水位标尺），以及哪些格子有水、水多深（亲眼所见）。
    /// 积雪量、土壤蓄水、水库蓄量与流量是真相，不在这里。
    /// </summary>
    public sealed class WaterPlayerView
    {
        private readonly WaterSystem _system;

        internal WaterPlayerView(WaterSystem system)
        {
            _system = system;
        }

        public int RiverStageMm { get { return _system.Model.StageMm; } }

        public int FloodedCells { get { return _system.Model.ExtentCells; } }

        public int WetCells { get { return _system.Model.WetCells; } }

        public int DepthMm(int cell)
        {
            return _system.Model.DepthMm(cell);
        }
    }

    /// <summary>真相：水文各项蓄量、流量、融雪与蒸散、淹没统计。仅供调试、测试与批量模拟。</summary>
    public sealed class WaterOracleView
    {
        private readonly WaterSystem _system;

        internal WaterOracleView(WaterSystem system)
        {
            _system = system;
        }

        public int ProcessedThroughGlobalDay { get { return _system.ProcessedThroughGlobalDay; } }
        public int StageMm { get { return _system.Model.StageMm; } }
        public long Discharge01mmPerDay { get { return _system.Model.Discharge01mmPerDay; } }
        public long SnowSwe01mm { get { return _system.Model.SnowSwe01mm; } }
        public long SoilStore01mm { get { return _system.Model.SoilStore01mm; } }
        public long QuickStore01mm { get { return _system.Model.QuickStore01mm; } }
        public long BaseStore01mm { get { return _system.Model.BaseStore01mm; } }
        public long LastMelt01mm { get { return _system.Model.LastMelt01mm; } }
        public long LastEt01mm { get { return _system.Model.LastEt01mm; } }
        public int ExtentCells { get { return _system.Model.ExtentCells; } }
        public long ExtentDepthSumMm { get { return _system.Model.ExtentDepthSum; } }
        public int WetCells { get { return _system.Model.WetCells; } }
        public int MaxWetDepthMm { get { return _system.Model.MaxWetDepthMm; } }
        public bool IsFloodDay { get { return _system.Model.IsFloodDay; } }
        public int FloodThresholdMm { get { return _system.Terrain.FloodThreshold; } }

        public int DepthMm(int cell)
        {
            return _system.Model.DepthMm(cell);
        }
    }
}
