using System;
using System.IO;
using Colony.Core.Health;
using Colony.Core.Kernel;
using Colony.Core.Lifecycle;
using Colony.Core.Needs;
using Colony.Core.Norms;
using Colony.Core.Population;
using Colony.Core.Records;
using Colony.Core.Spatial;
using Colony.Core.Storage;
using Colony.Core.Workforce;
using Colony.Core.World;

namespace Colony.Core.External
{
    /// <summary>命令：查阅站点记录并询问居民（TypeId 43）。</summary>
    public sealed class InspectSiteCommand : ICommand
    {
        public const int Id = 43;
        public int Site;
        public InspectSiteCommand() { }
        public InspectSiteCommand(int site) { Site = site; }
        public int TypeId { get { return Id; } }
        public void Serialize(ISerializer s) { s.Serialize(ref Site); }
    }

    /// <summary>命令：组织远征（TypeId 44）。Retreat 为负表示按策略取默认撤退阈值；Crew1 到 Crew3 为 0 表示没有。</summary>
    public sealed class LaunchExpeditionCommand : ICommand
    {
        public const int Id = 44;
        public int Site;
        public int Purpose;
        public int Strategy;
        public int Retreat;
        public int Leader;
        public int Crew1;
        public int Crew2;
        public int Crew3;
        public LaunchExpeditionCommand() { }
        public LaunchExpeditionCommand(int site, int purpose, int strategy, int retreat, int leader, int crew1, int crew2, int crew3)
        {
            Site = site; Purpose = purpose; Strategy = strategy; Retreat = retreat; Leader = leader; Crew1 = crew1; Crew2 = crew2; Crew3 = crew3;
        }
        public int TypeId { get { return Id; } }
        public void Serialize(ISerializer s)
        {
            s.Serialize(ref Site); s.Serialize(ref Purpose); s.Serialize(ref Strategy); s.Serialize(ref Retreat);
            s.Serialize(ref Leader); s.Serialize(ref Crew1); s.Serialize(ref Crew2); s.Serialize(ref Crew3);
        }
    }

    /// <summary>命令：出发前取消远征（TypeId 45）。</summary>
    public sealed class CancelExpeditionCommand : ICommand
    {
        public const int Id = 45;
        public int Mission;
        public CancelExpeditionCommand() { }
        public CancelExpeditionCommand(int mission) { Mission = mission; }
        public int TypeId { get { return Id; } }
        public void Serialize(ISerializer s) { s.Serialize(ref Mission); }
    }

    /// <summary>命令：对一组来访者做决定（TypeId 46）。Action 见 VisitAction：接纳、拒绝、搁置、临时收留。</summary>
    public sealed class DecideVisitorCommand : ICommand
    {
        public const int Id = 46;
        public int Group;
        public int Action;
        public DecideVisitorCommand() { }
        public DecideVisitorCommand(int group, int action) { Group = group; Action = action; }
        public int TypeId { get { return Id; } }
        public void Serialize(ISerializer s) { s.Serialize(ref Group); s.Serialize(ref Action); }
    }

    /// <summary>命令：向商人买（TypeId 47）。用 PayKind 的库存支付。</summary>
    public sealed class BuyCommand : ICommand
    {
        public const int Id = 47;
        public int Trader;
        public int Kind;
        public int Quantity;
        public int PayKind;
        public BuyCommand() { }
        public BuyCommand(int trader, int kind, int quantity, int payKind) { Trader = trader; Kind = kind; Quantity = quantity; PayKind = payKind; }
        public int TypeId { get { return Id; } }
        public void Serialize(ISerializer s) { s.Serialize(ref Trader); s.Serialize(ref Kind); s.Serialize(ref Quantity); s.Serialize(ref PayKind); }
    }

    /// <summary>命令：卖给商人（TypeId 48）。换回 WantKind。</summary>
    public sealed class SellCommand : ICommand
    {
        public const int Id = 48;
        public int Trader;
        public int Kind;
        public int Quantity;
        public int WantKind;
        public SellCommand() { }
        public SellCommand(int trader, int kind, int quantity, int wantKind) { Trader = trader; Kind = kind; Quantity = quantity; WantKind = wantKind; }
        public int TypeId { get { return Id; } }
        public void Serialize(ISerializer s) { s.Serialize(ref Trader); s.Serialize(ref Kind); s.Serialize(ref Quantity); s.Serialize(ref WantKind); }
    }

    /// <summary>命令：拒绝或搁置交易（TypeId 49）。Action 见 TradeAction。</summary>
    public sealed class TradeDecisionCommand : ICommand
    {
        public const int Id = 49;
        public int Trader;
        public int Action;
        public TradeDecisionCommand() { }
        public TradeDecisionCommand(int trader, int action) { Trader = trader; Action = action; }
        public int TypeId { get { return Id; } }
        public void Serialize(ISerializer s) { s.Serialize(ref Trader); s.Serialize(ref Action); }
    }

    /// <summary>命令：迁出政策档位（TypeId 50）：0 开放、1 劝阻、2 限制。</summary>
    public sealed class SetPolicyCommand : ICommand
    {
        public const int Id = 50;
        public int Level;
        public SetPolicyCommand() { }
        public SetPolicyCommand(int level) { Level = level; }
        public int TypeId { get { return Id; } }
        public void Serialize(ISerializer s) { s.Serialize(ref Level); }
    }

    /// <summary>命令：试种一批外来种子（TypeId 51）。</summary>
    public sealed class PlantTrialCommand : ICommand
    {
        public const int Id = 51;
        public int Lot;
        public PlantTrialCommand() { }
        public PlantTrialCommand(int lot) { Lot = lot; }
        public int TypeId { get { return Id; } }
        public void Serialize(ISerializer s) { s.Serialize(ref Lot); }
    }

    /// <summary>
    /// 外部世界系统：排在规范系统之后（最后一个）。每天在所有既有系统结算之后，处理远征的出发与归来、来访者、商人、迁出。
    /// 唯一的行为钩子是劳动力的"不在聚落"判断（WorkforceModel.SetAway）；其余产出都通过既有系统的接口落地。
    /// </summary>
    public sealed class ExternalSystem : ISystem
    {
        private readonly ExternalParams _params;
        private readonly WaterSystem _water;
        private readonly ClimateSystem _climate;
        private readonly SpatialSystem _spatial;
        private readonly PopulationSystem _population;
        private readonly NeedsSystem _needs;
        private readonly HealthSystem _health;
        private readonly StorageSystem _storage;
        private readonly WorkforceSystem _workforce;
        private readonly RecordsSystem _records;
        private readonly LifecycleSystem _lifecycle;
        private readonly NormSystem _norms;
        private ExternalModel _model;
        private SimContext _context;

        public ExternalSystem(ExternalParams parameters, WaterSystem water, ClimateSystem climate, SpatialSystem spatial, PopulationSystem population, NeedsSystem needs,
            HealthSystem health, StorageSystem storage, WorkforceSystem workforce, RecordsSystem records, LifecycleSystem lifecycle, NormSystem norms)
        {
            if (parameters == null) throw new ArgumentNullException("parameters");
            if (water == null) throw new ArgumentNullException("water");
            if (climate == null) throw new ArgumentNullException("climate");
            if (spatial == null) throw new ArgumentNullException("spatial");
            if (population == null) throw new ArgumentNullException("population");
            if (needs == null) throw new ArgumentNullException("needs");
            if (health == null) throw new ArgumentNullException("health");
            if (storage == null) throw new ArgumentNullException("storage");
            if (workforce == null) throw new ArgumentNullException("workforce");
            if (records == null) throw new ArgumentNullException("records");
            if (lifecycle == null) throw new ArgumentNullException("lifecycle");
            if (norms == null) throw new ArgumentNullException("norms");
            parameters.Validate();
            _params = parameters;
            _water = water;
            _climate = climate;
            _spatial = spatial;
            _population = population;
            _needs = needs;
            _health = health;
            _storage = storage;
            _workforce = workforce;
            _records = records;
            _lifecycle = lifecycle;
            _norms = norms;
        }

        public string Name { get { return "external"; } }
        public ExternalModel Model { get { return _model; } }
        public ExternalParams Parameters { get { return _params; } }

        /// <summary>当前的全局日（与其它系统同一个口径）。</summary>
        public int Today
        {
            get
            {
                if (_context == null) return 0;
                return GlobalDay(_context);
            }
        }

        public static void RegisterCommands(CommandRegistry registry)
        {
            if (registry == null) throw new ArgumentNullException("registry");
            registry.Register(InspectSiteCommand.Id, delegate { return new InspectSiteCommand(); });
            registry.Register(LaunchExpeditionCommand.Id, delegate { return new LaunchExpeditionCommand(); });
            registry.Register(CancelExpeditionCommand.Id, delegate { return new CancelExpeditionCommand(); });
            registry.Register(DecideVisitorCommand.Id, delegate { return new DecideVisitorCommand(); });
            registry.Register(BuyCommand.Id, delegate { return new BuyCommand(); });
            registry.Register(SellCommand.Id, delegate { return new SellCommand(); });
            registry.Register(TradeDecisionCommand.Id, delegate { return new TradeDecisionCommand(); });
            registry.Register(SetPolicyCommand.Id, delegate { return new SetPolicyCommand(); });
            registry.Register(PlantTrialCommand.Id, delegate { return new PlantTrialCommand(); });
        }

        public void Attach(SimContext context)
        {
            if (_population.Model == null || _spatial.Model == null || _health.Model == null || _needs.Model == null || _climate.Model == null
                || _storage.Resources == null || _workforce.Model == null || _records.Model == null || _lifecycle.Model == null || _norms.Model == null || _water.Model == null)
                throw new InvalidOperationException("外部世界系统必须排在气候、水、人口、空间、需求、健康、仓储、劳动力、记录、生命周期、规范系统之后");
            _context = context;
            _model = new ExternalModel(context.Seed, _params, _water.Terrain, _spatial.Model, _spatial.Parameters.CenterX, _spatial.Parameters.CenterY, _population.Model,
                _needs.Model, _health.Model, _climate.Model, _storage.Resources, _records.Model, _lifecycle.Model, _norms.Model);
            _workforce.Model.SetAway(_model.IsAway);
            _population.RegisterHouseholdState(_model); // K4：外部世界的家户数组随新家户增长
            context.Player.Register(new ExternalPlayerView(this));
            context.Oracle.Register(new ExternalOracleView(this));
        }

        private static int GlobalDay(SimContext context)
        {
            int ticksPerDay = context.Config.TicksPerDay;
            int gameDay = (int)(context.Tick / ticksPerDay);
            return ClimateSystem.FirstGameYear * ClimateModel.DaysPerYear + gameDay;
        }

        public void Update(SimContext context)
        {
            if (context.Tick % context.Config.TicksPerDay != 0) return;
            _model.StepDay(GlobalDay(context));
        }

        public bool TryHandle(ICommand command, SimContext context)
        {
            int day = GlobalDay(context);
            InspectSiteCommand inspect = command as InspectSiteCommand;
            if (inspect != null) { _model.InspectSite(inspect.Site, day); return true; }
            LaunchExpeditionCommand launch = command as LaunchExpeditionCommand;
            if (launch != null)
            {
                int[] raw = new int[] { launch.Leader, launch.Crew1, launch.Crew2, launch.Crew3 };
                int n = 0;
                int[] crew = new int[4];
                for (int i = 0; i < raw.Length; i++) { if (raw[i] != 0) crew[n++] = raw[i]; }
                int[] sized = new int[n];
                for (int i = 0; i < n; i++) sized[i] = crew[i];
                if (n == 0 || raw[0] == 0) { _model.RejectCommand(); return true; }
                _model.Launch(day, launch.Site, launch.Purpose, launch.Strategy, launch.Retreat, sized);
                return true;
            }
            CancelExpeditionCommand cancel = command as CancelExpeditionCommand;
            if (cancel != null) { _model.Cancel(cancel.Mission); return true; }
            DecideVisitorCommand decide = command as DecideVisitorCommand;
            if (decide != null) { _model.Decide(day, decide.Group, decide.Action); return true; }
            BuyCommand buy = command as BuyCommand;
            if (buy != null) { _model.Buy(day, buy.Trader, buy.Kind, buy.Quantity, buy.PayKind); return true; }
            SellCommand sell = command as SellCommand;
            if (sell != null) { _model.Sell(day, sell.Trader, sell.Kind, sell.Quantity, sell.WantKind); return true; }
            TradeDecisionCommand trade = command as TradeDecisionCommand;
            if (trade != null) { _model.TradeDecision(day, trade.Trader, trade.Action); return true; }
            SetPolicyCommand policy = command as SetPolicyCommand;
            if (policy != null) { _model.SetPolicy(policy.Level); return true; }
            PlantTrialCommand plant = command as PlantTrialCommand;
            if (plant != null) { _model.PlantTrial(day, plant.Lot); return true; }
            return false;
        }

        public void Serialize(ISerializer s)
        {
            ulong fingerprint = _params.Fingerprint();
            s.Serialize(ref fingerprint);
            if (s.IsReading && fingerprint != _params.Fingerprint())
                throw new InvalidDataException("外部世界参数与存档不一致：存档来自另一套外部世界参数");
            _model.Serialize(s);
        }
    }
}
