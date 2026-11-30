using System;
using System.IO;
using Colony.Core.Agriculture;
using Colony.Core.Kernel;
using Colony.Core.Spatial;

namespace Colony.Core.Storage
{
    /// <summary>
    /// 仓储系统：排在农业系统之后、生产（工坊）之前。
    /// - Attach 时把农业系统的资源状态换成带容器的扩展模式（13 种资源，容量，腐败，原因记账）；整个聚落只有这一份资源状态，没有别的池。
    /// - 每天第一个 tick：农业收获、播种、进食之后，做一天的腐败；不做运输，没有道路与物流网络。
    /// - 存档：仓储参数指纹 + 处理天数 + 资源状态（容器库存、腐败余数、原因流水）；读档先暂存、校验通过才替换。
    /// </summary>
    public sealed class StorageSystem : ISystem
    {
        private readonly StorageParams _params;
        private readonly AgricultureSystem _agriculture;
        private readonly SpatialSystem _spatial;
        private ResourceModel _resources;
        private int _processedDays;

        public StorageSystem(StorageParams parameters, AgricultureSystem agriculture)
            : this(parameters, agriculture, null)
        {
        }

        /// <summary>带空间系统的构造：容器有位置，入库与出库就近选容器。spatial 为 null 时与 S5 完全一致。</summary>
        public StorageSystem(StorageParams parameters, AgricultureSystem agriculture, SpatialSystem spatial)
        {
            if (parameters == null) throw new ArgumentNullException("parameters");
            if (agriculture == null) throw new ArgumentNullException("agriculture");
            parameters.Validate();
            _params = parameters;
            _agriculture = agriculture;
            _spatial = spatial;
        }

        public string Name { get { return "storage"; } }
        public ResourceModel Resources { get { return _resources; } }
        public StorageParams Parameters { get { return _params; } }
        public int ProcessedDays { get { return _processedDays; } }

        public void Attach(SimContext context)
        {
            if (_agriculture.Model == null) throw new InvalidOperationException("仓储系统必须排在农业系统之后");
            long[] core = _agriculture.Parameters.InitialStock;
            long[] initial = new long[ResourceKind.ExtendedCount];
            for (int k = 0; k < ResourceKind.Count; k++) initial[k] = core[k];
            for (int k = 0; k < StorageParams.ExtraKinds; k++) initial[ResourceKind.Count + k] = _params.ExtraStock[k];
            _resources = new ResourceModel(initial, _params);
            if (_spatial != null)
            {
                if (_spatial.Model == null) throw new InvalidOperationException("仓储系统必须排在空间系统之后");
                _resources.SetLocations(_spatial.Model);
            }
            _agriculture.AdoptResources(_resources);
            context.Player.Register(new StoragePlayerView(this));
            context.Oracle.Register(new StorageOracleView(this));
        }

        public void Update(SimContext context)
        {
            if (context.Tick % context.Config.TicksPerDay != 0) return;
            _resources.ApplySpoilage();
            _processedDays++;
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
                throw new InvalidDataException("仓储参数与存档不一致：存档来自另一套仓储参数");
            int processed = _processedDays;
            s.Serialize(ref processed);
            if (!s.IsReading)
            {
                _resources.Serialize(s);
                return;
            }
            if (processed < 0) throw new InvalidDataException("仓储处理天数非法");
            ResourceModel staged = _resources.EmptyTwin();
            staged.Serialize(s);
            _resources.CopyFrom(staged);
            _processedDays = processed;
        }
    }

    /// <summary>
    /// 玩家可知（刻意粗略）：各容器的装填档位、各资源相对容量的档位。不暴露精确库存、容量、腐败与账本。
    /// </summary>
    public sealed class StoragePlayerView
    {
        public const int BandEmpty = 0;
        public const int BandLow = 1;
        public const int BandOk = 2;
        public const int BandHigh = 3;
        public const int BandFull = 4;

        private readonly StorageSystem _system;

        internal StoragePlayerView(StorageSystem system)
        {
            _system = system;
        }

        public int ContainerCount { get { return _system.Resources.ContainerCount; } }

        /// <summary>容器装填档位：0 空；1 不到 25%；2 不到 75%；3 不到满；4 满（档位阈值是暂定的展示约定）。</summary>
        public int FillBand(int container)
        {
            long used = _system.Resources.ContainerUsed(container);
            long capacity = _system.Resources.ContainerCapacity(container);
            if (used == 0) return BandEmpty;
            if (used >= capacity) return BandFull;
            if (used * 4 < capacity) return BandLow;
            if (used * 4 < capacity * 3) return BandOk;
            return BandHigh;
        }

        /// <summary>某种资源的存量档位：0 没有；1 不到容量的 10%；2 不到 50%；3 其余。</summary>
        public int StockBand(int kind)
        {
            long stock = _system.Resources.Stock(kind);
            long capacity = _system.Resources.CapacityFor(kind);
            if (stock == 0) return BandEmpty;
            if (capacity <= 0) return BandHigh;
            if (stock * 10 < capacity) return BandLow;
            if (stock * 2 < capacity) return BandOk;
            return BandHigh;
        }
    }

    /// <summary>真相视图：精确库存、容器、腐败余数、账本与原因流水。</summary>
    public sealed class StorageOracleView
    {
        private readonly StorageSystem _system;

        internal StorageOracleView(StorageSystem system)
        {
            _system = system;
        }

        public int ProcessedDays { get { return _system.ProcessedDays; } }
        public int ContainerCount { get { return _system.Resources.ContainerCount; } }
        public long ContainerCapacity(int container) { return _system.Resources.ContainerCapacity(container); }
        public long ContainerUsed(int container) { return _system.Resources.ContainerUsed(container); }
        public long ContainerStock(int container, int kind) { return _system.Resources.ContainerStock(container, kind); }
        public long ContainerCarry(int container, int kind) { return _system.Resources.ContainerCarry(container, kind); }
        public long Stock(int kind) { return _system.Resources.Stock(kind); }
        public long Produced(int kind) { return _system.Resources.Produced(kind); }
        public long Consumed(int kind) { return _system.Resources.Consumed(kind); }
        public long Initial(int kind) { return _system.Resources.Initial(kind); }
        public long CapacityFor(int kind) { return _system.Resources.CapacityFor(kind); }
        public long FreeSpaceFor(int kind) { return _system.Resources.FreeSpaceFor(kind); }
        public long Flow(int kind, int cause) { return _system.Resources.Flow(kind, cause); }
        public long DayFlow(int kind, int cause) { return _system.Resources.DayFlow(kind, cause); }
        public long LastDayFlow(int kind, int cause) { return _system.Resources.LastDayFlow(kind, cause); }
        public ulong Digest() { return _system.Resources.Digest(); }
    }
}
