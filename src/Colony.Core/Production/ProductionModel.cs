using System;
using System.IO;
using Colony.Core.Agriculture;
using Colony.Core.Kernel;

namespace Colony.Core.Production
{
    /// <summary>配方结构（固定的产业链拓扑）：原料 → 加工材料 → 工具 / 衣物 / 燃料。数量与劳动在参数里。</summary>
    public static class Recipe
    {
        public const int GatherTimber = 0;
        public const int GatherFiber = 1;
        public const int SawLumber = 2;
        public const int SpinCloth = 3;
        public const int BurnFuel = 4;
        public const int MakeTool = 5;
        public const int SewClothing = 6;
        public const int Count = 7;

        public static bool IsValid(int recipe) { return recipe >= 0 && recipe < Count; }

        public static int InputKind1(int recipe)
        {
            switch (recipe)
            {
                case SawLumber: return ResourceKind.Timber;
                case SpinCloth: return ResourceKind.Fiber;
                case BurnFuel: return ResourceKind.Timber;
                case MakeTool: return ResourceKind.Lumber;
                case SewClothing: return ResourceKind.Cloth;
                default: return -1;
            }
        }

        public static int InputKind2(int recipe)
        {
            return recipe == MakeTool ? ResourceKind.Fiber : -1;
        }

        public static int OutputKind(int recipe)
        {
            switch (recipe)
            {
                case GatherTimber: return ResourceKind.Timber;
                case GatherFiber: return ResourceKind.Fiber;
                case SawLumber: return ResourceKind.Lumber;
                case SpinCloth: return ResourceKind.Cloth;
                case BurnFuel: return ResourceKind.Fuel;
                case MakeTool: return ResourceKind.Tools;
                default: return ResourceKind.Clothing;
            }
        }
    }

    /// <summary>
    /// 基础生产：有界的生产订单队列（先进先出）。每天用剩余劳动点依次执行订单：每批消耗固定原料与劳动、产出固定数量。
    /// - 原料不足的订单被跳过并累计「受阻天数」，超过期限则取消；劳动不足的订单保留到明天。
    /// - 自动排产：产物库存低于目标且该配方没有排队时，按缺口排一张单（有批数上限）；命令也可以排单。队列满则拒绝。
    /// - 燃料消耗：每天按需求从燃料库取，满足度交给健康系统。
    /// 所有数量都是整数，库存守恒由 ResourceModel 的账本保证。
    /// </summary>
    public sealed class ProductionModel
    {
        private readonly ProductionParams _p;
        private int _count;
        private int[] _recipe;
        private int[] _batches;
        private int[] _blocked;
        private int _processedDays;
        private int _cancelled;
        private int _rejected;
        private int _lastFuelPermille = -1;
        private int[] _batchesDone = new int[Recipe.Count];

        public ProductionModel(ProductionParams parameters)
        {
            if (parameters == null) throw new ArgumentNullException("parameters");
            parameters.Validate();
            _p = parameters;
            _recipe = new int[parameters.QueueCap];
            _batches = new int[parameters.QueueCap];
            _blocked = new int[parameters.QueueCap];
        }

        public int QueueLength { get { return _count; } }
        public int ProcessedDays { get { return _processedDays; } }
        public int Cancelled { get { return _cancelled; } }
        public int Rejected { get { return _rejected; } }
        public int LastFuelPermille { get { return _lastFuelPermille; } }
        public int BatchesDone(int recipe) { if (!Recipe.IsValid(recipe)) throw new ArgumentOutOfRangeException("recipe"); return _batchesDone[recipe]; }

        private void Q(int index)
        {
            if (index < 0 || index >= _count) throw new ArgumentOutOfRangeException("index");
        }

        public int OrderRecipe(int index) { Q(index); return _recipe[index]; }
        public int OrderBatches(int index) { Q(index); return _batches[index]; }
        public int OrderBlockedDays(int index) { Q(index); return _blocked[index]; }

        public bool IsQueued(int recipe)
        {
            for (int i = 0; i < _count; i++) { if (_recipe[i] == recipe) return true; }
            return false;
        }

        /// <summary>排一张单。配方或批数非法、或队列已满返回 false（计入 Rejected）。</summary>
        public bool Enqueue(int recipe, int batches)
        {
            if (!Recipe.IsValid(recipe) || batches < 1 || batches > _p.MaxBatchesPerOrder || _count >= _p.QueueCap)
            {
                _rejected++;
                return false;
            }
            _recipe[_count] = recipe;
            _batches[_count] = batches;
            _blocked[_count] = 0;
            _count++;
            return true;
        }

        private void AutoQueue(ResourceModel resources)
        {
            for (int r = 0; r < Recipe.Count; r++)
            {
                if (_p.Target[r] == 0 || IsQueued(r)) continue;
                long gap = _p.Target[r] - resources.Stock(Recipe.OutputKind(r));
                if (gap <= 0) continue;
                long batches = (gap + _p.OutQty[r] - 1) / _p.OutQty[r];
                if (batches > _p.MaxBatchesPerOrder) batches = _p.MaxBatchesPerOrder;
                Enqueue(r, (int)batches);
            }
        }

        private bool HasInputs(int r, ResourceModel resources)
        {
            int k1 = Recipe.InputKind1(r);
            int k2 = Recipe.InputKind2(r);
            if (k1 >= 0 && resources.Stock(k1) < _p.In1Qty[r]) return false;
            if (k2 >= 0 && resources.Stock(k2) < _p.In2Qty[r]) return false;
            return true;
        }

        /// <summary>结算一个游戏日：自动排产，再用 labor 个劳动点按队列顺序执行。</summary>
        public void StepDay(long labor, ResourceModel resources)
        {
            if (labor < 0) throw new ArgumentOutOfRangeException("labor");
            if (resources == null) throw new ArgumentNullException("resources");
            AutoQueue(resources);
            int keep = 0;
            for (int i = 0; i < _count; i++)
            {
                int r = _recipe[i];
                int batches = _batches[i];
                int blocked = _blocked[i];
                bool stoppedByInputs = false;
                while (batches > 0)
                {
                    if (labor < _p.Labor[r]) break;
                    if (!HasInputs(r, resources)) { stoppedByInputs = true; break; }
                    int k1 = Recipe.InputKind1(r);
                    int k2 = Recipe.InputKind2(r);
                    if (k1 >= 0) resources.TryTake(k1, _p.In1Qty[r]);
                    if (k2 >= 0) resources.TryTake(k2, _p.In2Qty[r]);
                    resources.Produce(Recipe.OutputKind(r), _p.OutQty[r]);
                    labor -= _p.Labor[r];
                    batches--;
                    _batchesDone[r]++;
                }
                if (stoppedByInputs) blocked++;
                if (batches == 0) continue;
                if (blocked > _p.OrderTimeoutDays) { _cancelled++; continue; }
                _recipe[keep] = r;
                _batches[keep] = batches;
                _blocked[keep] = blocked;
                keep++;
            }
            _count = keep;
            _processedDays++;
        }

        /// <summary>一天的燃料消耗：从燃料库按需求取，返回满足度（需求为 0 记 1000）。</summary>
        public int BurnFuel(long demand, ResourceModel resources)
        {
            if (demand < 0) throw new ArgumentOutOfRangeException("demand");
            if (resources == null) throw new ArgumentNullException("resources");
            int satisfaction;
            if (demand == 0) satisfaction = 1000;
            else satisfaction = (int)(resources.TakeUpTo(ResourceKind.Fuel, demand) * 1000 / demand);
            _lastFuelPermille = satisfaction;
            return satisfaction;
        }

        public ulong Digest()
        {
            HashSerializer hasher = new HashSerializer();
            Serialize(hasher);
            return hasher.Hash;
        }

        /// <summary>对称序列化。读模式下校验队列长度、配方、批数、受阻天数与计数；通过后才替换。</summary>
        public void Serialize(ISerializer s)
        {
            int count = _count;
            int processed = _processedDays;
            int cancelled = _cancelled;
            int rejected = _rejected;
            int lastFuel = _lastFuelPermille;
            s.Serialize(ref count);
            s.Serialize(ref processed);
            s.Serialize(ref cancelled);
            s.Serialize(ref rejected);
            s.Serialize(ref lastFuel);
            bool reading = s.IsReading;
            if (reading)
            {
                if (count < 0 || count > _p.QueueCap) throw new InvalidDataException("生产队列长度非法: " + count);
                if (processed < 0 || cancelled < 0 || rejected < 0) throw new InvalidDataException("生产计数非法");
                if (lastFuel < -1 || lastFuel > 1000) throw new InvalidDataException("燃料满足度非法: " + lastFuel);
                if (processed == 0 && lastFuel != -1) throw new InvalidDataException("未处理任何一天却有燃料记录");
            }
            int[] recipe = reading ? new int[_p.QueueCap] : _recipe;
            int[] batches = reading ? new int[_p.QueueCap] : _batches;
            int[] blocked = reading ? new int[_p.QueueCap] : _blocked;
            for (int i = 0; i < count; i++)
            {
                s.Serialize(ref recipe[i]);
                s.Serialize(ref batches[i]);
                s.Serialize(ref blocked[i]);
                if (!reading) continue;
                if (!Recipe.IsValid(recipe[i])) throw new InvalidDataException("订单配方非法: 第 " + i + " 张");
                if (batches[i] < 1 || batches[i] > _p.MaxBatchesPerOrder) throw new InvalidDataException("订单批数非法: 第 " + i + " 张");
                if (blocked[i] < 0 || blocked[i] > _p.OrderTimeoutDays) throw new InvalidDataException("订单受阻天数非法: 第 " + i + " 张");
            }
            int[] done = reading ? new int[Recipe.Count] : _batchesDone;
            for (int r = 0; r < Recipe.Count; r++)
            {
                s.Serialize(ref done[r]);
                if (reading && done[r] < 0) throw new InvalidDataException("完成批数非法: 配方 " + r);
            }
            if (!reading) return;
            _count = count;
            _processedDays = processed;
            _cancelled = cancelled;
            _rejected = rejected;
            _lastFuelPermille = lastFuel;
            _recipe = recipe;
            _batches = batches;
            _blocked = blocked;
            _batchesDone = done;
        }
    }
}
