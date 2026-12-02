using System;
using System.IO;
using Colony.Core.Health;
using Colony.Core.Kernel;
using Colony.Core.Needs;
using Colony.Core.Population;
using Colony.Core.Skills;
using Colony.Core.Spatial;
using Colony.Core.Storage;
using Colony.Core.Workforce;

namespace Colony.Core.Workshop
{
    /// <summary>命令：排一张工坊订单（TypeId 33）。配方或批数非法、队列已满时被忽略并计数（Rejected）。</summary>
    public sealed class WorkshopOrderCommand : ICommand
    {
        public const int Id = 33;
        public int RecipeId;
        public int Batches;

        public WorkshopOrderCommand() { }

        public WorkshopOrderCommand(int recipe, int batches)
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
    /// 工坊（生产框架）系统：排在仓储系统之后、劳动力系统之前。
    /// 每天第一个 tick：用昨天分配好的岗位上、今天适合劳动的工人执行订单队列（原料、工人、工期、产物），
    /// 然后聚落按需求取暖（烧燃料），燃料满足度交给健康模型。资源状态是仓储系统持有的那一份。
    /// </summary>
    public sealed class WorkshopSystem : ISystem
    {
        private readonly WorkshopParams _params;
        private readonly WorkforceParams _fit;
        private readonly PopulationSystem _population;
        private readonly NeedsSystem _needs;
        private readonly HealthSystem _health;
        private readonly StorageSystem _storage;
        private readonly SpatialSystem _spatial;
        private WorkshopModel _model;
        private SkillEfficiencyParams _efficiency;

        /// <summary>
        /// 教育系统接入的班组过滤：返回 false 的人（授课、带徒占用了大部分时间）这一天不进工坊班组。运行时接线，不存档。
        /// </summary>
        public Func<int, bool> CrewFilter { get; set; }

        public WorkshopSystem(WorkshopParams parameters, WorkforceParams fitRules, PopulationSystem population, NeedsSystem needs, HealthSystem health, StorageSystem storage)
            : this(parameters, fitRules, population, needs, health, storage, null)
        {
        }

        /// <summary>带空间系统的构造：原料就近取、产物就近放，取暖按家户住所就近取燃料。spatial 为 null 时与 S5 完全一致。</summary>
        public WorkshopSystem(WorkshopParams parameters, WorkforceParams fitRules, PopulationSystem population, NeedsSystem needs, HealthSystem health, StorageSystem storage, SpatialSystem spatial)
        {
            if (parameters == null) throw new ArgumentNullException("parameters");
            if (fitRules == null) throw new ArgumentNullException("fitRules");
            if (population == null) throw new ArgumentNullException("population");
            if (needs == null) throw new ArgumentNullException("needs");
            if (health == null) throw new ArgumentNullException("health");
            if (storage == null) throw new ArgumentNullException("storage");
            parameters.Validate();
            fitRules.Validate();
            _params = parameters;
            _fit = fitRules;
            _population = population;
            _needs = needs;
            _health = health;
            _storage = storage;
            _spatial = spatial;
        }

        public string Name { get { return "workshop"; } }
        public WorkshopModel Model { get { return _model; } }
        public WorkshopParams Parameters { get { return _params; } }

        /// <summary>
        /// S11.2 技能效率（ADR-0032）：装配期配置（Attach 之前），只由 SettlementFactory 从 content/skill_efficiency.json 设置。
        /// 没有配置时与 M0–S10 行为、存档逐字节相同；配置后曲线指纹并入本系统的存档指纹，不同曲线的存档互相拒绝。
        /// </summary>
        public void ConfigureSkillEfficiency(SkillEfficiencyParams efficiency)
        {
            if (_model != null) throw new InvalidOperationException("技能效率必须在 Attach 之前设置");
            if (efficiency == null) throw new ArgumentNullException("efficiency");
            efficiency.Validate();
            _efficiency = efficiency;
        }

        public SkillEfficiencyParams SkillEfficiency { get { return _efficiency; } }

        private ulong SaveFingerprint()
        {
            ulong f = _params.Fingerprint();
            if (_efficiency == null) return f;
            HashSerializer h = new HashSerializer();
            h.Serialize(ref f);
            ulong e = _efficiency.Fingerprint();
            h.Serialize(ref e);
            return h.Hash;
        }

        public static void RegisterCommands(CommandRegistry registry)
        {
            if (registry == null) throw new ArgumentNullException("registry");
            registry.Register(WorkshopOrderCommand.Id, delegate { return new WorkshopOrderCommand(); });
        }

        public void Attach(SimContext context)
        {
            if (_storage.Resources == null || _population.Model == null || _needs.Model == null || _health.Model == null)
                throw new InvalidOperationException("工坊系统必须排在人口、需求、健康、仓储系统之后");
            if (_spatial != null && _spatial.Model == null) throw new InvalidOperationException("工坊系统必须排在空间系统之后");
            _model = new WorkshopModel(_params);
            if (_efficiency != null) _model.SetSkillEfficiency(_efficiency);
            context.Player.Register(new WorkshopPlayerView(this));
            context.Oracle.Register(new WorkshopOracleView(this));
        }

        public void Update(SimContext context)
        {
            if (context.Tick % context.Config.TicksPerDay != 0) return;
            PopulationModel pop = _population.Model;
            int[][] workers = new int[Job.Count + 1][];
            for (int job = 1; job <= Job.Count; job++)
            {
                int count = 0;
                for (int id = 1; id <= pop.PersonCount; id++)
                {
                    if (pop.JobOf(id) == job && WorkforceModel.IsFit(_fit, pop, _needs.Model, _health.Model, id) && (CrewFilter == null || CrewFilter(id))) count++;
                }
                int[] list = new int[count];
                int at = 0;
                for (int id = 1; id <= pop.PersonCount; id++)
                {
                    if (pop.JobOf(id) == job && WorkforceModel.IsFit(_fit, pop, _needs.Model, _health.Model, id) && (CrewFilter == null || CrewFilter(id))) list[at++] = id;
                }
                workers[job] = list;
            }
            int satisfaction;
            if (_spatial != null)
            {
                int[] workplaces = new int[Job.Count + 1];
                for (int job = 1; job <= Job.Count; job++) workplaces[job] = _spatial.Model.WorkplaceCell(job);
                _model.StepDay(_storage.Resources, pop, workers, workplaces);
                int hh = _needs.Model.HouseholdCount;
                long[] demands = new long[hh];
                int[] homes = new int[hh];
                for (int h = 1; h <= hh; h++)
                {
                    demands[h - 1] = _needs.Model.Fuel(h);
                    homes[h - 1] = _spatial.Model.LocationCell(h); // K4：没有住宅的家户在中心
                }
                satisfaction = _model.BurnFuelAt(demands, homes, _storage.Resources);
            }
            else
            {
                _model.StepDay(_storage.Resources, pop, workers);
                long demand = 0;
                for (int h = 1; h <= _needs.Model.HouseholdCount; h++) demand += _needs.Model.Fuel(h);
                satisfaction = _model.BurnFuel(demand, _storage.Resources);
            }
            _health.Model.SetFuelSupplyPermille(satisfaction);
        }

        public bool TryHandle(ICommand command, SimContext context)
        {
            WorkshopOrderCommand order = command as WorkshopOrderCommand;
            if (order == null) return false;
            _model.Enqueue(order.RecipeId, order.Batches);
            return true;
        }

        public void Serialize(ISerializer s)
        {
            ulong fingerprint = SaveFingerprint();
            s.Serialize(ref fingerprint);
            if (s.IsReading && fingerprint != SaveFingerprint())
                throw new InvalidDataException("工坊参数与存档不一致：存档来自另一套工坊参数（或另一条技能效率曲线）");
            _model.Serialize(s);
            if (s.IsReading && _model.LastFuelPermille >= 0) _health.Model.SetFuelSupplyPermille(_model.LastFuelPermille);
        }
    }

    /// <summary>玩家可知（刻意粗略）：队列有几张单，今天几张单在开工。不暴露进度、受阻原因、精确数量。</summary>
    public sealed class WorkshopPlayerView
    {
        private readonly WorkshopSystem _system;

        internal WorkshopPlayerView(WorkshopSystem system)
        {
            _system = system;
        }

        public int QueueLength { get { return _system.Model.QueueLength; } }
        public int WorkingOrders { get { return _system.Model.WorkingOrders; } }
    }

    /// <summary>真相视图：每张订单的配方、批数、进度、受阻天数与受阻原因，各配方完成批数。</summary>
    public sealed class WorkshopOracleView
    {
        private readonly WorkshopSystem _system;

        internal WorkshopOracleView(WorkshopSystem system)
        {
            _system = system;
        }

        public int ProcessedDays { get { return _system.Model.ProcessedDays; } }
        public int QueueLength { get { return _system.Model.QueueLength; } }
        public int OrderRecipe(int index) { return _system.Model.OrderRecipe(index); }
        public int OrderBatches(int index) { return _system.Model.OrderBatches(index); }
        public int OrderProgress(int index) { return _system.Model.OrderProgress(index); }
        /// <summary>S11.2：当前批不足一天的工作（千分之一天）；没有接入技能效率时恒为 0。</summary>
        public int OrderCredit(int index) { return _system.Model.OrderCredit(index); }
        public int OrderBlockedDays(int index) { return _system.Model.OrderBlockedDays(index); }
        public int OrderStatus(int index) { return _system.Model.OrderStatus(index); }
        public int BatchesDone(int recipe) { return _system.Model.BatchesDone(recipe); }
        public int Cancelled { get { return _system.Model.Cancelled; } }
        public int Rejected { get { return _system.Model.Rejected; } }
        public int LastFuelPermille { get { return _system.Model.LastFuelPermille; } }
        public ulong Digest() { return _system.Model.Digest(); }
    }
}
