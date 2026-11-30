using System;
using System.IO;
using Colony.Core.Agriculture;
using Colony.Core.Health;
using Colony.Core.Kernel;
using Colony.Core.Needs;

namespace Colony.Core.Production
{
    /// <summary>命令：排一张生产订单（TypeId 30）。配方或批数非法、队列已满时被忽略并计数（Rejected）。</summary>
    public sealed class ProductionOrderCommand : ICommand
    {
        public const int Id = 30;
        public int RecipeId;
        public int Batches;

        public ProductionOrderCommand() { }

        public ProductionOrderCommand(int recipe, int batches)
        {
            RecipeId = recipe;
            Batches = batches;
        }

        public int TypeId { get { return Id; } }

        public void Serialize(ISerializer s)
        {
            s.Serialize(ref RecipeId);
            s.Serialize(ref Batches);
        }
    }

    /// <summary>
    /// 基础生产系统：排在农业系统之后（气候、水、土地、人口、需求、健康、农业、生产）。
    /// 每天第一个 tick：用农业系统剩下的劳动点执行队列，然后聚落按需求烧燃料，燃料满足度交给健康模型。
    /// 资源库存由农业系统持有（同一个 ResourceModel），生产系统只改它不另存一份。
    /// </summary>
    public sealed class ProductionSystem : ISystem
    {
        private readonly ProductionParams _params;
        private readonly AgricultureSystem _agriculture;
        private readonly NeedsSystem _needs;
        private readonly HealthSystem _health;
        private ProductionModel _model;

        public ProductionSystem(ProductionParams parameters, AgricultureSystem agriculture, NeedsSystem needs, HealthSystem health)
        {
            if (parameters == null) throw new ArgumentNullException("parameters");
            if (agriculture == null) throw new ArgumentNullException("agriculture");
            if (needs == null) throw new ArgumentNullException("needs");
            if (health == null) throw new ArgumentNullException("health");
            parameters.Validate();
            _params = parameters;
            _agriculture = agriculture;
            _needs = needs;
            _health = health;
        }

        public string Name { get { return "production"; } }
        public ProductionModel Model { get { return _model; } }
        public ProductionParams Parameters { get { return _params; } }

        public static void RegisterCommands(CommandRegistry registry)
        {
            if (registry == null) throw new ArgumentNullException("registry");
            registry.Register(ProductionOrderCommand.Id, delegate { return new ProductionOrderCommand(); });
        }

        public void Attach(SimContext context)
        {
            if (_agriculture.Model == null || _needs.Model == null || _health.Model == null)
                throw new InvalidOperationException("生产系统必须排在需求、健康、农业系统之后");
            _model = new ProductionModel(_params);
            context.Player.Register(new ProductionPlayerView(this));
            context.Oracle.Register(new ProductionOracleView(this));
        }

        public void Update(SimContext context)
        {
            if (context.Tick % context.Config.TicksPerDay != 0) return;
            _model.StepDay(_agriculture.LeftoverLabor, _agriculture.Resources);
            long demand = 0;
            for (int h = 1; h <= _needs.Model.HouseholdCount; h++) demand += _needs.Model.Fuel(h);
            int satisfaction = _model.BurnFuel(demand, _agriculture.Resources);
            _health.Model.SetFuelSupplyPermille(satisfaction);
        }

        public bool TryHandle(ICommand command, SimContext context)
        {
            ProductionOrderCommand order = command as ProductionOrderCommand;
            if (order == null) return false;
            _model.Enqueue(order.RecipeId, order.Batches);
            return true;
        }

        public void Serialize(ISerializer s)
        {
            ulong fingerprint = _params.Fingerprint();
            s.Serialize(ref fingerprint);
            if (s.IsReading && fingerprint != _params.Fingerprint())
                throw new InvalidDataException("生产参数与存档不一致：存档来自另一套生产参数");
            _model.Serialize(s);
            if (s.IsReading && _model.LastFuelPermille >= 0) _health.Model.SetFuelSupplyPermille(_model.LastFuelPermille);
        }
    }

    /// <summary>玩家可知（刻意粗略）：队列有几张单。不暴露精确数量、配方进度与受阻情况。</summary>
    public sealed class ProductionPlayerView
    {
        private readonly ProductionSystem _system;

        internal ProductionPlayerView(ProductionSystem system)
        {
            _system = system;
        }

        public int QueueLength { get { return _system.Model.QueueLength; } }
    }

    /// <summary>真相：队列、完成批数、取消与拒绝计数。库存与账本见农业 Oracle 视图。</summary>
    public sealed class ProductionOracleView
    {
        private readonly ProductionSystem _system;

        internal ProductionOracleView(ProductionSystem system)
        {
            _system = system;
        }

        public int ProcessedDays { get { return _system.Model.ProcessedDays; } }
        public int QueueLength { get { return _system.Model.QueueLength; } }
        public int OrderRecipe(int index) { return _system.Model.OrderRecipe(index); }
        public int OrderBatches(int index) { return _system.Model.OrderBatches(index); }
        public int OrderBlockedDays(int index) { return _system.Model.OrderBlockedDays(index); }
        public int BatchesDone(int recipe) { return _system.Model.BatchesDone(recipe); }
        public int Cancelled { get { return _system.Model.Cancelled; } }
        public int Rejected { get { return _system.Model.Rejected; } }
        public int LastFuelPermille { get { return _system.Model.LastFuelPermille; } }
        public ulong Digest() { return _system.Model.Digest(); }
    }
}
