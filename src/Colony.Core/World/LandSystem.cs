using System;
using System.IO;
using Colony.Core.Kernel;

namespace Colony.Core.World
{
    /// <summary>
    /// 土地系统：把 LandModel 接进 Simulation。
    /// - 必须排在气候系统与水系统之后（系统列表顺序 = Attach 顺序 = 每个 tick 的 Update 顺序）。
    /// - 每天的第一个 tick（tick % TicksPerDay == 0）：水系统已经推进到当天，这里登记有水格、结算淹水后果，
    ///   累计当月降水与蒸散，月末更新湿度与植被。
    /// - 土地不参与预热年（ADR-0008）：初始状态由地形与种子决定，没有任何洪水标签；游戏 tick 0 起才开始演化。
    /// - 存档写入：土地参数指纹、地形摘要、土地状态（含进行中的淹水过程、标签、月累计量与最近一次结算）。
    /// </summary>
    public sealed class LandSystem : ISystem
    {
        private readonly LandParams _params;
        private readonly TerrainData _terrain;
        private readonly ClimateSystem _climate;
        private readonly WaterSystem _water;
        private readonly ulong _terrainDigest;
        private LandModel _model;
        private SimContext _context;

        public LandSystem(LandParams parameters, TerrainData terrain, ClimateSystem climate, WaterSystem water)
        {
            if (parameters == null) throw new ArgumentNullException("parameters");
            if (terrain == null) throw new ArgumentNullException("terrain");
            if (climate == null) throw new ArgumentNullException("climate");
            if (water == null) throw new ArgumentNullException("water");
            parameters.Validate();
            _params = parameters;
            _terrain = terrain;
            _climate = climate;
            _water = water;
            _terrainDigest = terrain.Digest();
        }

        public string Name { get { return "land"; } }

        public LandModel Model { get { return _model; } }

        public LandParams Parameters { get { return _params; } }

        /// <summary>土地已经处理到的最后一个全局日序号。tick 0（尚未处理任何游戏日）时是预热年的最后一天 359（土地没有处理过任何天）。</summary>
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
            if (_climate.Model == null || _water.Model == null)
                throw new InvalidOperationException("土地系统必须排在气候系统与水系统之后（系统列表顺序：气候、水、土地）");
            _context = context;
            _model = new LandModel(context.Seed, _params, _terrain);
            context.Player.Register(new LandPlayerView(this));
            context.Oracle.Register(new LandOracleView(this));
        }

        public void Update(SimContext context)
        {
            if (context.Tick % context.Config.TicksPerDay != 0) return;
            int globalDay = ClimateSystem.FirstGameYear * ClimateModel.DaysPerYear + (int)(context.Tick / context.Config.TicksPerDay);
            DayWeather weather = _climate.Model.Weather(globalDay);
            _model.StepDay(_water.Model, globalDay, weather.Rain01mm);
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
                throw new InvalidDataException("土地参数与存档不一致：存档来自另一套土地参数");
            ulong terrain = _terrainDigest;
            s.Serialize(ref terrain);
            if (s.IsReading && terrain != _terrainDigest)
                throw new InvalidDataException("地形与存档不一致：存档来自另一个地形（种子或世界参数不同）");
            _model.Serialize(s);
        }
    }

    /// <summary>
    /// 玩家可知：每格的植被覆盖（亲眼所见）。
    /// 肥力、湿度、淹水后果标签是真相，目前不对玩家暴露：玩家应该知道多少（认知差）是游戏设计决定，尚未做出，所以先取最保守的一项。
    /// </summary>
    public sealed class LandPlayerView
    {
        private readonly LandSystem _system;

        internal LandPlayerView(LandSystem system)
        {
            _system = system;
        }

        public int VegetationAt(int cell)
        {
            return _system.Model.Vegetation(cell);
        }
    }

    /// <summary>真相：每格的肥力、湿度、植被、后果标签、进行中的淹水过程、月累计量与最近一次结算。仅供调试、测试与批量模拟。</summary>
    public sealed class LandOracleView
    {
        private readonly LandSystem _system;

        internal LandOracleView(LandSystem system)
        {
            _system = system;
        }

        public int ProcessedThroughGlobalDay { get { return _system.ProcessedThroughGlobalDay; } }
        public long MonthRain01mm { get { return _system.Model.MonthRain01mm; } }
        public long MonthEt01mm { get { return _system.Model.MonthEt01mm; } }
        public int SettlementCount { get { return _system.Model.SettlementCount; } }

        public int FertilityAt(int cell) { return _system.Model.Fertility(cell); }
        public int MoistureAt(int cell) { return _system.Model.Moisture(cell); }
        public int VegetationAt(int cell) { return _system.Model.Vegetation(cell); }
        public int TagCount(int cell) { return _system.Model.TagCount(cell); }
        public LandTag TagAt(int cell, int index) { return _system.Model.TagAt(cell, index); }
        public int OngoingMaxDepthMm(int cell) { return _system.Model.OngoingMaxDepthMm(cell); }
        public int OngoingWetDays(int cell) { return _system.Model.OngoingWetDays(cell); }
        public LandSettlement SettlementAt(int index) { return _system.Model.SettlementAt(index); }
        public ulong Digest() { return _system.Model.Digest(); }
    }
}
