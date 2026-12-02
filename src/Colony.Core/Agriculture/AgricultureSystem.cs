using System;
using System.IO;
using Colony.Core.Health;
using Colony.Core.Kernel;
using Colony.Core.Needs;
using Colony.Core.Population;
using Colony.Core.Spatial;
using Colony.Core.World;

namespace Colony.Core.Agriculture
{
    /// <summary>
    /// 农业与食物系统。
    /// - 必须排在气候、水、土地、人口、需求、健康之后（顺序：气候、水、土地、人口、需求、健康、农业，生产排在它后面）。
    /// - 每天的第一个 tick：读当天的气候、水、土地（只读），按劳动点收获与播种，然后聚落按需求进食，
    ///   进食满足度交给健康模型（次日起影响营养缺乏），所以「食物不足 → 健康」是一条真实的因果链。
    /// - 劳动点 = 每个家户（需求系统的劳动者数 − 健康系统的丧失劳动能力的劳动者数）x 每人每天劳动点。
    /// - 结果与 TicksPerDay 无关（时间与随机键都是全局日）。
    /// </summary>
    public sealed class AgricultureSystem : ISystem
    {
        private readonly AgricultureParams _params;
        private readonly TerrainData _terrain;
        private readonly ClimateSystem _climate;
        private readonly WaterSystem _water;
        private readonly LandSystem _land;
        private readonly PopulationSystem _population;
        private readonly NeedsSystem _needs;
        private readonly HealthSystem _health;
        private AgricultureModel _model;
        private ResourceModel _resources;
        private long _leftoverLabor;
        private bool _resourcesAdopted;
        private readonly SpatialSystem _spatial;

        public AgricultureSystem(AgricultureParams parameters, TerrainData terrain, ClimateSystem climate, WaterSystem water, LandSystem land,
            PopulationSystem population, NeedsSystem needs, HealthSystem health)
            : this(parameters, terrain, climate, water, land, population, needs, health, null)
        {
        }

        /// <summary>带空间系统的构造：进食按家户住所就近取粮。spatial 为 null 时与 S5 完全一致。</summary>
        public AgricultureSystem(AgricultureParams parameters, TerrainData terrain, ClimateSystem climate, WaterSystem water, LandSystem land,
            PopulationSystem population, NeedsSystem needs, HealthSystem health, SpatialSystem spatial)
        {
            if (parameters == null) throw new ArgumentNullException("parameters");
            if (terrain == null) throw new ArgumentNullException("terrain");
            if (climate == null) throw new ArgumentNullException("climate");
            if (water == null) throw new ArgumentNullException("water");
            if (land == null) throw new ArgumentNullException("land");
            if (population == null) throw new ArgumentNullException("population");
            if (needs == null) throw new ArgumentNullException("needs");
            if (health == null) throw new ArgumentNullException("health");
            parameters.Validate();
            _params = parameters;
            _terrain = terrain;
            _climate = climate;
            _water = water;
            _land = land;
            _population = population;
            _needs = needs;
            _health = health;
            _spatial = spatial;
        }

        public string Name { get { return "agriculture"; } }
        public AgricultureModel Model { get { return _model; } }
        public ResourceModel Resources { get { return _resources; } }
        public AgricultureParams Parameters { get { return _params; } }

        /// <summary>今天农事之后剩下的劳动点总数（交给生产系统；只在同一个 tick 内有意义，不存档）。</summary>
        public long LeftoverLabor { get { return _leftoverLabor; } }

        /// <summary>
        /// 可选：由劳动力系统提供每个家户当天用于农事的劳动点（长度等于家户数）。没有设置时沿用 S4 的算法
        /// （每个家户的劳动者数减去丧失劳动能力者，乘每人劳动点）。运行时接线，不存档；系统集合的一致性由存档里的系统名检查。
        /// </summary>
        public Func<AgricultureModel, int[]> LaborSource { get; set; }

        /// <summary>
        /// 仓储系统在 Attach 时接管资源状态（换成带容器的扩展模式）。接管之后资源状态由仓储系统存档，农业系统只存自己的田。
        /// 必须在第一天结算之前调用。
        /// </summary>
        internal void AdoptResources(ResourceModel resources)
        {
            if (resources == null) throw new ArgumentNullException("resources");
            _resources = resources;
            _resourcesAdopted = true;
        }

        public void Attach(SimContext context)
        {
            if (_climate.Model == null || _water.Model == null || _land.Model == null || _population.Model == null || _needs.Model == null || _health.Model == null)
                throw new InvalidOperationException("农业系统必须排在气候、水、土地、人口、需求、健康系统之后");
            if (_spatial != null && _spatial.Model == null) throw new InvalidOperationException("农业系统必须排在空间系统之后");
            int[] cells = AgricultureModel.SelectFields(_params, _terrain, _land.Model);
            _model = new AgricultureModel(_params, cells);
            _resources = new ResourceModel(_params.InitialStock);
            context.Player.Register(new AgriculturePlayerView(this));
            context.Oracle.Register(new AgricultureOracleView(this));
        }

        public long FoodDemand()
        {
            long demand = 0;
            for (int h = 1; h <= _needs.Model.HouseholdCount; h++) demand += _needs.Model.Food(h);
            return demand;
        }

        public void Update(SimContext context)
        {
            int ticksPerDay = context.Config.TicksPerDay;
            if (context.Tick % ticksPerDay != 0) return;
            int gameDay = (int)(context.Tick / ticksPerDay);
            int globalDay = ClimateSystem.FirstGameYear * ClimateModel.DaysPerYear + gameDay;
            DayWeather weather = _climate.Model.Weather(globalDay);

            int n = _model.FieldCount;
            int[] fertility = new int[n];
            int[] moisture = new int[n];
            int[] depth = new int[n];
            for (int i = 0; i < n; i++)
            {
                int cell = _model.CellOf(i);
                fertility[i] = _land.Model.Fertility(cell);
                moisture[i] = _land.Model.Moisture(cell);
                depth[i] = _water.Model.DepthMm(cell);
            }
            // ADR-0045：每个聚落一个统一劳动池（现在只有一个聚落）
            int pools = _model.LaborPools;
            int[] labor = new int[pools];
            if (LaborSource != null)
            {
                int[] supplied = LaborSource(_model);
                if (supplied == null || supplied.Length != pools) throw new InvalidOperationException("劳动来源必须返回每个聚落一项");
                for (int k = 0; k < pools; k++) labor[k] = supplied[k] < 0 ? 0 : supplied[k];
            }
            else
            {
                // 没有劳动力系统时（夹具链路）：全体家户的可劳动工人汇成聚落劳动池
                long pool = 0;
                for (int h = 1; h <= _needs.Model.HouseholdCount; h++)
                {
                    int workers = _needs.Model.Workers(h) - _health.Model.HouseholdIncapacitatedWorkers(h);
                    if (workers < 0) workers = 0;
                    pool += (long)workers * _params.ActionsPerWorker;
                }
                labor[AgricultureModel.SettlementId] = pool > int.MaxValue ? int.MaxValue : (int)pool;
            }
            _model.StepDay(globalDay, weather.Temperature01C, fertility, moisture, depth, labor, _resources);
            long leftover = 0;
            for (int k = 0; k < pools; k++) leftover += labor[k];
            _leftoverLabor = leftover;

            int satisfaction;
            if (_spatial != null && _resources.KindCount > ResourceKind.Count)
            {
                int hh = _needs.Model.HouseholdCount;
                long[] demands = new long[hh];
                int[] homes = new int[hh];
                for (int h = 1; h <= hh; h++)
                {
                    demands[h - 1] = _needs.Model.Food(h);
                    homes[h - 1] = _spatial.Model.LocationCell(h); // K4：没有住宅的家户从中心取粮
                }
                satisfaction = _model.EatDayAt(demands, homes, _resources);
            }
            else
            {
                satisfaction = _model.EatDay(FoodDemand(), _resources);
            }
            _health.Model.SetFoodSupplyPermille(satisfaction);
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
                throw new InvalidDataException("农业参数与存档不一致：存档来自另一套农业参数");
            if (_resourcesAdopted)
            {
                _model.Serialize(s);
                if (s.IsReading && _model.LastFoodPermille >= 0) _health.Model.SetFoodSupplyPermille(_model.LastFoodPermille);
                return;
            }
            if (!s.IsReading)
            {
                _resources.Serialize(s);
                _model.Serialize(s);
                return;
            }
            ResourceModel staged = _resources.EmptyTwin();
            staged.Serialize(s);
            _model.Serialize(s);
            _resources.CopyFrom(staged);
            if (_model.LastFoodPermille >= 0) _health.Model.SetFoodSupplyPermille(_model.LastFoodPermille);
        }
    }

    /// <summary>
    /// 玩家可知（刻意粗略）：田数与各阶段田数、食物是否见底（粮食够吃几天的粗档）、今天是否有人挨饿。
    /// 不暴露产量、地力、作物种类与归属、种子数量、账本与精确库存。
    /// </summary>
    public sealed class AgriculturePlayerView
    {
        public const int BandEmpty = 0;
        public const int BandLow = 1;
        public const int BandOk = 2;
        public const int BandPlenty = 3;

        private readonly AgricultureSystem _system;

        internal AgriculturePlayerView(AgricultureSystem system)
        {
            _system = system;
        }

        public int FieldCount { get { return _system.Model.FieldCount; } }
        public int GrowingFields { get { return _system.Model.CountInStage(AgricultureModel.Growing); } }
        public int RipeFields { get { return _system.Model.CountInStage(AgricultureModel.Ripe); } }
        public bool Hungry { get { return _system.Model.LastFoodPermille >= 0 && _system.Model.LastFoodPermille < 1000; } }

        /// <summary>粮食够吃多久的粗档：0 没有；1 不到 7 天；2 不到 30 天；3 30 天以上（档位阈值是暂定的展示约定）。</summary>
        public int FoodBand
        {
            get
            {
                long stock = _system.Resources.Stock(ResourceKind.Food);
                long demand = _system.FoodDemand();
                if (stock == 0) return BandEmpty;
                if (demand == 0) return BandPlenty;
                long days = stock / demand;
                if (days < 7) return BandLow;
                if (days < 30) return BandOk;
                return BandPlenty;
            }
        }
    }

    /// <summary>真相：每块田的全部状态、各资源库存与账本、计数。仅供调试、测试与批量模拟。</summary>
    public sealed class AgricultureOracleView
    {
        private readonly AgricultureSystem _system;

        internal AgricultureOracleView(AgricultureSystem system)
        {
            _system = system;
        }

        public int ProcessedDays { get { return _system.Model.ProcessedDays; } }
        public int FieldCount { get { return _system.Model.FieldCount; } }
        public int Harvests { get { return _system.Model.Harvests; } }
        public int CropsLost { get { return _system.Model.CropsLost; } }
        public int DeficitDays { get { return _system.Model.DeficitDays; } }
        public int LastFoodPermille { get { return _system.Model.LastFoodPermille; } }
        public long FoodDemand { get { return _system.FoodDemand(); } }
        public int FieldCell(int i) { return _system.Model.CellOf(i); }
        public int FieldOwner(int i) { return _system.Model.OwnerOf(i); }
        public int FieldStage(int i) { return _system.Model.StageOf(i); }
        public int FieldCrop(int i) { return _system.Model.CropOf(i); }
        public int FieldGrowth(int i) { return _system.Model.GrowthOf(i); }
        public int FieldRipeDays(int i) { return _system.Model.RipeDaysOf(i); }
        public int FieldDroughtDays(int i) { return _system.Model.DroughtDaysOf(i); }
        public int FieldFloodDays(int i) { return _system.Model.FloodDaysOf(i); }
        public int FieldRest(int i) { return _system.Model.RestOf(i); }
        public int FieldLastCrop(int i) { return _system.Model.LastCropOf(i); }
        public bool FieldRepeat(int i) { return _system.Model.RepeatOf(i); }
        public long FieldLastYield(int i) { return _system.Model.LastYieldOf(i); }
        public long Stock(int kind) { return _system.Resources.Stock(kind); }
        public long Produced(int kind) { return _system.Resources.Produced(kind); }
        public long Consumed(int kind) { return _system.Resources.Consumed(kind); }
        public long Initial(int kind) { return _system.Resources.Initial(kind); }
        public ulong Digest() { return _system.Model.Digest() ^ (_system.Resources.Digest() * 31UL); }
    }
}
