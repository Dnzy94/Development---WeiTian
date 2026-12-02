using System;
using System.IO;
using Colony.Core.Kernel;
using Colony.Core.Spatial;
using Colony.Core.Storage;

namespace Colony.Core.Agriculture
{
    /// <summary>
    /// 资源种类。前 9 种（Count）是 S4 的核心资源；S5 追加石、黏土、保存食物、砖（ExtendedCount 共 13 种）。
    /// </summary>
    public static class ResourceKind
    {
        public const int Food = 0;
        public const int Seed = 1;
        public const int Fuel = 2;
        public const int Timber = 3;
        public const int Fiber = 4;
        public const int Lumber = 5;
        public const int Cloth = 6;
        public const int Tools = 7;
        public const int Clothing = 8;
        public const int Count = 9;
        public const int Stone = 9;
        public const int Clay = 10;
        public const int Preserved = 11;
        public const int Brick = 12;
        public const int ExtendedCount = 13;

        public static bool IsValid(int kind) { return kind >= 0 && kind < Count; }
        public static bool IsValidExtended(int kind) { return kind >= 0 && kind < ExtendedCount; }
    }

    /// <summary>
    /// 资源变化的原因（诊断用的结构化数据）。0 到 3 是来源（计入累计产出），4 到 9 是去向（计入累计消耗），
    /// Overflow（容量不足被拒收）与 Shortage（要了拿不到）不进账本，只是记录。
    /// </summary>
    public static class FlowCause
    {
        public const int InOther = 0;
        public const int InHarvest = 1;
        public const int InGather = 2;
        public const int InProcess = 3;
        public const int OutOther = 4;
        public const int OutEat = 5;
        public const int OutSow = 6;
        public const int OutInput = 7;
        public const int OutHeat = 8;
        public const int OutSpoil = 9;
        public const int Overflow = 10;
        public const int Shortage = 11;
        public const int Count = 12;

        public static bool IsIn(int cause) { return cause >= InOther && cause <= InProcess; }
        public static bool IsOut(int cause) { return cause >= OutOther && cause <= OutSpoil; }
    }

    /// <summary>
    /// 资源状态：每种资源一个非负库存，加上累计产出与累计消耗（账本）。
    /// 守恒不变式：库存 = 初始库存 + 累计产出 − 累计消耗。初始库存由参数给出，因此读档时可以逐项校验这个等式。
    /// 两种模式：
    /// - 基础模式（9 种资源，没有容器）：S4 的行为与存档布局保持不变。
    /// - 扩展模式（13 种资源 + 仓储布局）：库存存放在容器里，有容量、确定性的入库与取用顺序、腐败（带余数结转），
    ///   并按原因记录每种资源的来源、去向、拒收与短缺（累计、当天、上一天）。
    /// </summary>
    public sealed class ResourceModel
    {
        public const long MaxStock = 1000000000000L;

        private readonly int _kinds;
        private readonly StorageParams _p;
        private readonly int _containers;
        private readonly int[] _consumeOrder;
        private readonly long[] _initial;
        private long[] _stock;
        private long[] _produced;
        private long[] _consumed;
        private long[] _cstock;
        private long[] _carry;
        private long[] _flow;
        private long[] _day;
        private long[] _last;
        private SpatialModel _spatial;

        /// <summary>基础模式：恰好 ResourceKind.Count 项初始库存。</summary>
        public ResourceModel(long[] initial)
            : this(initial, null, ResourceKind.Count)
        {
        }

        /// <summary>扩展模式：恰好 ResourceKind.ExtendedCount 项初始库存与一份仓储布局；初始库存按入库顺序放进容器。</summary>
        public ResourceModel(long[] initial, StorageParams layout)
            : this(initial, layout, ResourceKind.ExtendedCount)
        {
        }

        private ResourceModel(long[] initial, StorageParams layout, int kinds)
        {
            if (initial == null || initial.Length != kinds) throw new ArgumentException("初始库存必须有 " + kinds + " 项");
            if (kinds == ResourceKind.ExtendedCount && layout == null) throw new ArgumentNullException("layout");
            _kinds = kinds;
            _p = layout;
            if (_p != null)
            {
                _p.Validate();
                _containers = _p.ContainerCount;
                _consumeOrder = _p.ConsumeOrder();
                _cstock = new long[_containers * _kinds];
                _carry = new long[_containers * _kinds];
            }
            _initial = new long[kinds];
            _stock = new long[kinds];
            _produced = new long[kinds];
            _consumed = new long[kinds];
            _flow = new long[kinds * FlowCause.Count];
            _day = new long[kinds * FlowCause.Count];
            _last = new long[kinds * FlowCause.Count];
            for (int k = 0; k < kinds; k++)
            {
                if (initial[k] < 0 || initial[k] > MaxStock) throw new ArgumentException("初始库存超出范围: " + k);
                _initial[k] = initial[k];
                long placed = _p == null ? initial[k] : Place(k, initial[k], -1);
                if (placed != initial[k]) throw new ArgumentException("初始库存超出容器容量: 资源 " + k);
                _stock[k] = initial[k];
            }
        }

        private void Check(int kind)
        {
            if (kind < 0 || kind >= _kinds) throw new ArgumentOutOfRangeException("kind");
        }

        public int KindCount { get { return _kinds; } }
        public bool HasContainers { get { return _p != null; } }
        public StorageParams Layout { get { return _p; } }

        public long Stock(int kind) { Check(kind); return _stock[kind]; }
        public long Produced(int kind) { Check(kind); return _produced[kind]; }
        public long Consumed(int kind) { Check(kind); return _consumed[kind]; }
        public long Initial(int kind) { Check(kind); return _initial[kind]; }

        // ---------- 容器查询（扩展模式） ----------

        public int ContainerCount { get { return _containers; } }

        public long ContainerCapacity(int container)
        {
            CheckContainer(container);
            return _p.Capacity[container];
        }

        public long ContainerUsed(int container)
        {
            CheckContainer(container);
            long used = 0;
            for (int k = 0; k < _kinds; k++) used += _cstock[container * _kinds + k];
            return used;
        }

        public long ContainerStock(int container, int kind)
        {
            CheckContainer(container);
            Check(kind);
            return _cstock[container * _kinds + kind];
        }

        public long ContainerCarry(int container, int kind)
        {
            CheckContainer(container);
            Check(kind);
            return _carry[container * _kinds + kind];
        }

        /// <summary>接受这种资源的容器的容量总和。</summary>
        public long CapacityFor(int kind)
        {
            Check(kind);
            if (_p == null) return MaxStock;
            long total = 0;
            for (int c = 0; c < _containers; c++) { if (_p.Accepts(c, kind)) total += _p.Capacity[c]; }
            return total;
        }

        /// <summary>接受这种资源的容器里还空着的容量总和（容器内各种资源共用容量）。</summary>
        public long FreeSpaceFor(int kind)
        {
            Check(kind);
            if (_p == null) return MaxStock - _stock[kind];
            long free = 0;
            for (int c = 0; c < _containers; c++)
            {
                if (!_p.Accepts(c, kind)) continue;
                long room = _p.Capacity[c] - ContainerUsed(c);
                if (room > 0) free += room;
            }
            return free;
        }

        private void CheckContainer(int container)
        {
            if (_p == null || container < 0 || container >= _containers) throw new ArgumentOutOfRangeException("container");
        }

        // ---------- 原因记账 ----------

        public long Flow(int kind, int cause) { Check(kind); CheckCause(cause); return _flow[kind * FlowCause.Count + cause]; }
        public long DayFlow(int kind, int cause) { Check(kind); CheckCause(cause); return _day[kind * FlowCause.Count + cause]; }
        public long LastDayFlow(int kind, int cause) { Check(kind); CheckCause(cause); return _last[kind * FlowCause.Count + cause]; }

        private static void CheckCause(int cause)
        {
            if (cause < 0 || cause >= FlowCause.Count) throw new ArgumentOutOfRangeException("cause");
        }

        private void AddFlow(int kind, int cause, long amount)
        {
            if (amount <= 0) return;
            _flow[kind * FlowCause.Count + cause] += amount;
            _day[kind * FlowCause.Count + cause] += amount;
        }

        /// <summary>一天结束：当天的流水变成「上一天」，当天清零。由每天最后一个资源相关的系统调用。</summary>
        public void EndDay()
        {
            for (int i = 0; i < _day.Length; i++)
            {
                _last[i] = _day[i];
                _day[i] = 0;
            }
        }

        /// <summary>记录一笔短缺（需要但没拿到的量）。不进账本。</summary>
        public void RecordShortage(int kind, long amount)
        {
            Check(kind);
            if (amount < 0) throw new ArgumentOutOfRangeException("amount");
            AddFlow(kind, FlowCause.Shortage, amount);
        }

        // ---------- 入库与出库 ----------

        public long Produce(int kind, long amount)
        {
            return Produce(kind, amount, FlowCause.InOther);
        }

        /// <summary>入库。放不下的部分（容量或库存上限）不入库、不进账本，记为拒收（Overflow）。返回实际入库量。</summary>
        public long Produce(int kind, long amount, int cause)
        {
            return Produce(kind, amount, cause, -1);
        }

        /// <summary>
        /// 带出发点的入库：有位置信息且 originCell 不小于 0 时，优先放进离出发点最近的、接受该资源且还有空位的容器，
        /// 距离相同取编号小的；放不下的部分继续放进下一个最近的容器（可跨多个容器）。其余同基础入库。
        /// </summary>
        public long Produce(int kind, long amount, int cause, int originCell)
        {
            Check(kind);
            if (amount < 0) throw new ArgumentOutOfRangeException("amount");
            if (!FlowCause.IsIn(cause)) throw new ArgumentOutOfRangeException("cause");
            long room = MaxStock - _stock[kind];
            long want = amount < room ? amount : room;
            long placed = _p == null ? want : Place(kind, want, originCell);
            _stock[kind] += placed;
            _produced[kind] += placed;
            AddFlow(kind, cause, placed);
            AddFlow(kind, FlowCause.Overflow, amount - placed);
            return placed;
        }

        /// <summary>
        /// C2.1：优先放回指定容器的入库（例如取消工地时把材料退回原仓库）。指定容器接受该资源且有空位时先放进去，
        /// 放不下（或不接受、编号非法）的部分按 Produce(kind, amount, cause, originCell) 的就近规则继续入库。
        /// </summary>
        public long ProduceInto(int container, int kind, long amount, int cause, int originCell)
        {
            Check(kind);
            if (amount < 0) throw new ArgumentOutOfRangeException("amount");
            if (!FlowCause.IsIn(cause)) throw new ArgumentOutOfRangeException("cause");
            if (_p == null || container < 0 || container >= _containers || !_p.Accepts(container, kind)) return Produce(kind, amount, cause, originCell);
            long room = MaxStock - _stock[kind];
            long want = amount < room ? amount : room;
            long space = _p.Capacity[container] - ContainerUsedRaw(container);
            long first = space <= 0 ? 0 : (want < space ? want : space);
            _cstock[container * _kinds + kind] += first;
            long placed = first + Place(kind, want - first, originCell);
            _stock[kind] += placed;
            _produced[kind] += placed;
            AddFlow(kind, cause, placed);
            AddFlow(kind, FlowCause.Overflow, amount - placed);
            return placed;
        }

        /// <summary>按容器编号顺序入库，返回放进去的量。</summary>
        private long Place(int kind, long want, int originCell)
        {
            if (_p == null) return want;
            long placed = 0;
            int[] order = LocationOrder(originCell);
            for (int i = 0; i < _containers && want > 0; i++)
            {
                int c = order == null ? i : order[i];
                if (!_p.Accepts(c, kind)) continue;
                long room = _p.Capacity[c] - ContainerUsedRaw(c);
                if (room <= 0) continue;
                long put = want < room ? want : room;
                _cstock[c * _kinds + kind] += put;
                want -= put;
                placed += put;
            }
            return placed;
        }

        private long ContainerUsedRaw(int container)
        {
            long used = 0;
            for (int k = 0; k < _kinds; k++) used += _cstock[container * _kinds + k];
            return used;
        }

        public long TakeUpTo(int kind, long amount)
        {
            return TakeUpTo(kind, amount, FlowCause.OutOther, true);
        }

        public long TakeUpTo(int kind, long amount, int cause)
        {
            return TakeUpTo(kind, amount, cause, true);
        }

        /// <summary>出库，数量不足则全部拿走；返回实际拿走的量。recordShortage 为真时，缺的部分记为短缺。</summary>
        public long TakeUpTo(int kind, long amount, int cause, bool recordShortage)
        {
            return TakeUpTo(kind, amount, cause, recordShortage, -1);
        }

        /// <summary>带出发点的出库：有位置信息且 originCell 不小于 0 时，先取离出发点最近、存有该资源的容器，距离相同取编号小的，可跨多个容器。</summary>
        public long TakeUpTo(int kind, long amount, int cause, bool recordShortage, int originCell)
        {
            Check(kind);
            if (amount < 0) throw new ArgumentOutOfRangeException("amount");
            if (!FlowCause.IsOut(cause)) throw new ArgumentOutOfRangeException("cause");
            long taken = amount < _stock[kind] ? amount : _stock[kind];
            Remove(kind, taken, cause, originCell);
            if (recordShortage) AddFlow(kind, FlowCause.Shortage, amount - taken);
            return taken;
        }

        public bool TryTake(int kind, long amount)
        {
            return TryTake(kind, amount, FlowCause.OutOther);
        }

        /// <summary>库存足够才出库，否则什么都不做（记一笔短缺）。</summary>
        public bool TryTake(int kind, long amount, int cause)
        {
            return TryTake(kind, amount, cause, -1);
        }

        public bool TryTake(int kind, long amount, int cause, int originCell)
        {
            Check(kind);
            if (amount < 0) throw new ArgumentOutOfRangeException("amount");
            if (!FlowCause.IsOut(cause)) throw new ArgumentOutOfRangeException("cause");
            if (_stock[kind] < amount)
            {
                AddFlow(kind, FlowCause.Shortage, amount - _stock[kind]);
                return false;
            }
            Remove(kind, amount, cause, originCell);
            return true;
        }

        private void Remove(int kind, long amount, int cause, int originCell)
        {
            if (amount <= 0) return;
            if (_p != null)
            {
                long left = amount;
                int[] near = LocationOrder(originCell);
                int[] order = near == null ? _consumeOrder : near;
                for (int i = 0; i < order.Length && left > 0; i++)
                {
                    int c = order[i];
                    long have = _cstock[c * _kinds + kind];
                    long take = left < have ? left : have;
                    _cstock[c * _kinds + kind] -= take;
                    left -= take;
                }
            }
            _stock[kind] -= amount;
            _consumed[kind] += amount;
            AddFlow(kind, cause, amount);
        }

        /// <summary>
        /// 一天的腐败：对每个容器、每种资源按「基础腐败率 x 容器系数」腐败，不足一个单位的部分结转到下一天（整数、确定性）。
        /// 返回腐败的总量。只在扩展模式有效。
        /// </summary>
        public long ApplySpoilage()
        {
            if (_p == null) return 0;
            long total = 0;
            for (int c = 0; c < _containers; c++)
            {
                int factor = _p.SpoilFactorPermille[c];
                for (int k = 0; k < _kinds; k++)
                {
                    int baseRate = _p.SpoilBase10k[k];
                    if (baseRate == 0 || factor == 0) continue;
                    int index = c * _kinds + k;
                    long stock = _cstock[index];
                    long value = stock * ((long)baseRate * factor) + _carry[index];
                    long amount = value / StorageParams.SpoilDenominator;
                    _carry[index] = value % StorageParams.SpoilDenominator;
                    if (amount > stock) amount = stock;
                    if (amount <= 0) continue;
                    _cstock[index] -= amount;
                    _stock[k] -= amount;
                    _consumed[k] += amount;
                    AddFlow(k, FlowCause.OutSpoil, amount);
                    total += amount;
                }
            }
            return total;
        }

        /// <summary>整体复制另一个同种模式、同布局的资源状态。</summary>
        public void CopyFrom(ResourceModel other)
        {
            if (other == null) throw new ArgumentNullException("other");
            if (other._kinds != _kinds || other._containers != _containers) throw new ArgumentException("资源模型的种类数或容器数不一致");
            Array.Copy(other._stock, _stock, _kinds);
            Array.Copy(other._produced, _produced, _kinds);
            Array.Copy(other._consumed, _consumed, _kinds);
            Array.Copy(other._flow, _flow, _flow.Length);
            Array.Copy(other._day, _day, _day.Length);
            Array.Copy(other._last, _last, _last.Length);
            if (_p != null)
            {
                Array.Copy(other._cstock, _cstock, _cstock.Length);
                Array.Copy(other._carry, _carry, _carry.Length);
            }
        }

        public ResourceModel EmptyTwin()
        {
            ResourceModel twin = _p == null ? new ResourceModel(_initial) : new ResourceModel(_initial, _p);
            twin._spatial = _spatial;
            return twin;
        }

        /// <summary>挂上空间模型（位置读取自它，读档后始终取最新位置）。只对容器模式有意义。</summary>
        public void SetLocations(SpatialModel spatial)
        {
            if (spatial == null) throw new ArgumentNullException("spatial");
            if (_p == null) throw new InvalidOperationException("基础模式没有容器，不能设置位置");
            if (spatial.ContainerSlots < _containers) throw new ArgumentException("空间模型的容器位置不够");
            _spatial = spatial;
        }

        public bool HasLocations { get { return _spatial != null; } }

        /// <summary>
        /// 容器编号按「到 originCell 的格子距离（GridMetric），再按编号」升序排列；没有位置信息或 originCell 为负时返回 null（调用方用旧顺序）。
        /// </summary>
        public int[] LocationOrder(int originCell)
        {
            if (_spatial == null || _p == null || originCell < 0) return null;
            int[] order = new int[_containers];
            int[] distance = new int[_containers];
            for (int c = 0; c < _containers; c++)
            {
                order[c] = c;
                distance[c] = _spatial.Distance(originCell, _spatial.ContainerCell(c));
            }
            for (int i = 1; i < order.Length; i++)
            {
                int c = order[i];
                int j = i - 1;
                while (j >= 0 && distance[order[j]] > distance[c])
                {
                    order[j + 1] = order[j];
                    j--;
                }
                order[j + 1] = c;
            }
            return order;
        }

        public ulong Digest()
        {
            HashSerializer hasher = new HashSerializer();
            Serialize(hasher);
            return hasher.Hash;
        }

        /// <summary>
        /// 对称序列化。基础模式只写账本（与 S4 相同）。扩展模式另写每个容器每种资源的库存与腐败余数，以及三份原因流水。
        /// 读模式下逐项校验：账本守恒、各容器库存之和等于总库存、容器不超容量且只存它接受的资源、
        /// 原因流水里来源之和等于累计产出、去向之和等于累计消耗；通过后才替换。
        /// </summary>
        public void Serialize(ISerializer s)
        {
            bool reading = s.IsReading;
            long[] stock = reading ? new long[_kinds] : _stock;
            long[] produced = reading ? new long[_kinds] : _produced;
            long[] consumed = reading ? new long[_kinds] : _consumed;
            for (int k = 0; k < _kinds; k++)
            {
                s.Serialize(ref stock[k]);
                s.Serialize(ref produced[k]);
                s.Serialize(ref consumed[k]);
                if (!reading) continue;
                if (stock[k] < 0 || stock[k] > MaxStock || produced[k] < 0 || consumed[k] < 0) throw new InvalidDataException("资源数量非法: 种类 " + k);
                if (stock[k] != _initial[k] + produced[k] - consumed[k]) throw new InvalidDataException("资源账本不守恒: 种类 " + k);
            }
            if (_p == null)
            {
                if (!reading) return;
                _stock = stock;
                _produced = produced;
                _consumed = consumed;
                return;
            }

            long[] cstock = reading ? new long[_containers * _kinds] : _cstock;
            long[] carry = reading ? new long[_containers * _kinds] : _carry;
            for (int c = 0; c < _containers; c++)
            {
                for (int k = 0; k < _kinds; k++)
                {
                    int i = c * _kinds + k;
                    s.Serialize(ref cstock[i]);
                    s.Serialize(ref carry[i]);
                    if (!reading) continue;
                    if (cstock[i] < 0 || cstock[i] > MaxStock) throw new InvalidDataException("容器库存非法: 容器 " + c + " 资源 " + k);
                    if (carry[i] < 0 || carry[i] >= StorageParams.SpoilDenominator) throw new InvalidDataException("腐败余数非法: 容器 " + c + " 资源 " + k);
                    if (cstock[i] > 0 && !_p.Accepts(c, k)) throw new InvalidDataException("容器里有它不接受的资源: 容器 " + c + " 资源 " + k);
                }
            }
            long[] flow = reading ? new long[_flow.Length] : _flow;
            long[] day = reading ? new long[_day.Length] : _day;
            long[] last = reading ? new long[_last.Length] : _last;
            for (int i = 0; i < flow.Length; i++)
            {
                s.Serialize(ref flow[i]);
                s.Serialize(ref day[i]);
                s.Serialize(ref last[i]);
                if (!reading) continue;
                if (flow[i] < 0 || day[i] < 0 || last[i] < 0 || day[i] > flow[i] || last[i] > flow[i]) throw new InvalidDataException("原因流水非法: 序号 " + i);
            }
            if (!reading) return;

            for (int k = 0; k < _kinds; k++)
            {
                long sum = 0;
                for (int c = 0; c < _containers; c++) sum += cstock[c * _kinds + k];
                if (sum != stock[k]) throw new InvalidDataException("容器库存之和与总库存不一致: 资源 " + k);
                long ins = 0;
                long outs = 0;
                for (int cause = 0; cause < FlowCause.Count; cause++)
                {
                    long v = flow[k * FlowCause.Count + cause];
                    if (FlowCause.IsIn(cause)) ins += v;
                    else if (FlowCause.IsOut(cause)) outs += v;
                }
                if (ins != produced[k]) throw new InvalidDataException("来源流水之和与累计产出不一致: 资源 " + k);
                if (outs != consumed[k]) throw new InvalidDataException("去向流水之和与累计消耗不一致: 资源 " + k);
            }
            for (int c = 0; c < _containers; c++)
            {
                long used = 0;
                for (int k = 0; k < _kinds; k++) used += cstock[c * _kinds + k];
                if (used > _p.Capacity[c]) throw new InvalidDataException("容器超过容量: 容器 " + c);
            }
            _stock = stock;
            _produced = produced;
            _consumed = consumed;
            _cstock = cstock;
            _carry = carry;
            _flow = flow;
            _day = day;
            _last = last;
        }
    }
}
