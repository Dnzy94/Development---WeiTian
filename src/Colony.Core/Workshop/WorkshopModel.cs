using System;
using System.IO;
using Colony.Core.Agriculture;
using Colony.Core.Kernel;
using Colony.Core.Population;
using Colony.Core.Skills;
using Colony.Core.Workforce;

namespace Colony.Core.Workshop
{
    /// <summary>
    /// 工坊模型：有界的订单队列，每张订单是「同一配方连续做若干批」，一次只做一批。
    /// 每天按队列顺序：
    /// - 一批开始（进度 0）时需要原料齐全且产物放得下，否则等待（受阻天数 +1，缺的原料记为短缺）；
    /// - 需要 Workers 个当天适合劳动、岗位对口、技能达到配方最低要求的工人（同岗位的工人每人一天只干一件事；
    ///   选工人时挑「满足要求的里技能最低」的，把高技能的人留给更挑剔的配方，相同取编号小的）；
    /// - 批开始当天扣原料，之后每天进度 +1，进度达到工期当天产物入库（放不下的部分记为拒收）。
    /// 受阻超过超时天数且还没开始的订单被取消。没有随机性。
    /// </summary>
    public sealed class WorkshopModel
    {
        public const int StatusIdle = 0;
        public const int StatusWorking = 1;
        public const int StatusWaitingInputs = 2;
        public const int StatusWaitingWorkers = 3;
        public const int StatusWaitingSpace = 4;
        /// <summary>U4：这张单所属岗位的工作点被玩家暂停（不开工、不扣原料、不推进、不计受阻天数）。</summary>
        public const int StatusPaused = 5;

        private Func<int, bool> _jobPaused;

        /// <summary>U4：工作点暂停判断（运行时接线，状态存在劳动力模型里，不在这里存档）。null = 没有暂停，与旧行为一致。</summary>
        public void SetJobPaused(Func<int, bool> jobPaused) { _jobPaused = jobPaused; }

        private readonly WorkshopParams _p;
        private int[] _recipe;
        private int[] _batches;
        private int[] _progress;
        private int[] _blocked;
        private int[] _status;
        private int _count;
        private int[] _done = new int[Craft.Count];
        private int _cancelled;
        private int _rejected;
        private int _processedDays;
        private int _lastFuelPermille = -1;

        // S11.2 技能效率（ADR-0032）。null = S5 行为（每个工作日进度 +1 天），不存任何余额。
        private SkillEfficiencyParams _efficiency;
        private int[] _credit;

        public WorkshopModel(WorkshopParams parameters)
        {
            if (parameters == null) throw new ArgumentNullException("parameters");
            parameters.Validate();
            _p = parameters;
            _recipe = new int[parameters.QueueCap];
            _batches = new int[parameters.QueueCap];
            _progress = new int[parameters.QueueCap];
            _blocked = new int[parameters.QueueCap];
            _status = new int[parameters.QueueCap];
            _credit = new int[parameters.QueueCap];
        }

        /// <summary>
        /// S11.2：接入技能 → 工作速度曲线（装配期，只由 WorkshopSystem 在 Attach 时调用）。
        /// 接入后每个工作日班组完成"平均速度"千分之一天的工作（班组成员对应专业技能的速度平均值）；
        /// 不足一天的部分作为余额（OrderCredit）保留；一批完成后剩余的工作在原料与空间都满足时当天接着开下一批，否则作废。
        /// 原料、每批产量、配方都不变：技能只缩短完成一批所需的时间。
        /// </summary>
        public void SetSkillEfficiency(SkillEfficiencyParams efficiency)
        {
            if (efficiency == null) throw new ArgumentNullException("efficiency");
            efficiency.Validate();
            _efficiency = efficiency;
        }

        public bool HasSkillEfficiency { get { return _efficiency != null; } }

        private Action<int, int> _practice;
        private Func<int, int, int> _assist;
        private Func<int, int, int> _innovation;

        /// <summary>
        /// S11.7：工艺改进带来的个人工作速度加成（千分比，运行时接线，不存档）。只在接入技能效率时生效：
        /// 每个成员的速度 × (1000 + 加成) / 1000。null = 不加成（行为不变）。
        /// </summary>
        public void SetInnovationBonus(Func<int, int, int> bonus)
        {
            _innovation = bonus;
        }

        /// <summary>
        /// S11.4：学徒随师傅在班组里干活（运行时接线，不存档）。assist(班组成员, 岗位) = 该成员的学徒计入的工作量（千分之一天）。
        /// 只在接入技能效率（工作余额）时生效：班组工作量 = (成员速度之和 + 学徒工作量之和) / 成员数。null = 不计入（行为不变）。
        /// </summary>
        public void SetApprenticeAssist(Func<int, int, int> assist)
        {
            _assist = assist;
        }

        /// <summary>
        /// S11.3：真实实践的观察钩子（运行时接线，不存档）。班组当天开工时，对每个成员调用 practice(人, 技能下标 = 配方岗位 − 1)。
        /// 没有订单、缺原料、缺空间、凑不够人都不会调用。null = 不观察（行为不变）。
        /// </summary>
        public void SetPracticeObserver(Action<int, int> practice)
        {
            _practice = practice;
        }

        /// <summary>当前批已完成的不足一天的工作（千分之一天）。没有接入技能效率时恒为 0。</summary>
        public int OrderCredit(int index) { Q(index); return _credit[index]; }

        /// <summary>班组的工作速度（千分比）：成员在该配方岗位对应技能上的速度的平均值（向下取整）。</summary>
        public int CrewSpeed(int recipe, int[] crew, PopulationModel population)
        {
            if (_efficiency == null) return 1000;
            int skill = _p.Job[recipe] - 1;
            long sum = 0;
            for (int k = 0; k < crew.Length; k++)
            {
                long speed = _efficiency.SpeedPermille(population.Skill(crew[k], skill));
                if (_innovation != null) speed = speed * (1000 + _innovation(crew[k], _p.Job[recipe])) / 1000;
                sum += speed;
            }
            if (_assist != null) { for (int k = 0; k < crew.Length; k++) sum += _assist(crew[k], _p.Job[recipe]); }
            return (int)(sum / crew.Length);
        }

        public int QueueLength { get { return _count; } }
        public int ProcessedDays { get { return _processedDays; } }
        public int Cancelled { get { return _cancelled; } }
        public int Rejected { get { return _rejected; } }
        public int LastFuelPermille { get { return _lastFuelPermille; } }
        public int BatchesDone(int recipe) { CheckRecipe(recipe); return _done[recipe]; }
        public int OrderRecipe(int index) { Q(index); return _recipe[index]; }
        public int OrderBatches(int index) { Q(index); return _batches[index]; }
        public int OrderProgress(int index) { Q(index); return _progress[index]; }
        public int OrderBlockedDays(int index) { Q(index); return _blocked[index]; }
        public int OrderStatus(int index) { Q(index); return _status[index]; }

        public int WorkingOrders
        {
            get
            {
                int n = 0;
                for (int i = 0; i < _count; i++) { if (_status[i] == StatusWorking) n++; }
                return n;
            }
        }

        private static void CheckRecipe(int recipe)
        {
            if (!Craft.IsValid(recipe)) throw new ArgumentOutOfRangeException("recipe");
        }

        private void Q(int index)
        {
            if (index < 0 || index >= _count) throw new ArgumentOutOfRangeException("index");
        }

        public bool IsQueued(int recipe)
        {
            for (int i = 0; i < _count; i++) { if (_recipe[i] == recipe) return true; }
            return false;
        }

        /// <summary>排一张单。配方或批数非法、或队列已满返回 false（计入 Rejected）。</summary>
        public bool Enqueue(int recipe, int batches)
        {
            if (!Craft.IsValid(recipe) || batches < 1 || batches > _p.MaxBatchesPerOrder || _count >= _p.QueueCap)
            {
                _rejected++;
                return false;
            }
            _recipe[_count] = recipe;
            _batches[_count] = batches;
            _progress[_count] = 0;
            _blocked[_count] = 0;
            _status[_count] = StatusIdle;
            _credit[_count] = 0;
            _count++;
            return true;
        }

        private void AutoQueue(ResourceModel resources)
        {
            for (int r = 0; r < Craft.Count; r++)
            {
                if (_p.Target[r] == 0 || IsQueued(r)) continue;
                long gap = _p.Target[r] - resources.Stock(_p.OutKind[r]);
                if (gap <= 0) continue;
                long batches = (gap + _p.OutQty[r] - 1) / _p.OutQty[r];
                if (batches > _p.MaxBatchesPerOrder) batches = _p.MaxBatchesPerOrder;
                Enqueue(r, (int)batches);
            }
        }

        private bool HasInputs(int r, ResourceModel resources)
        {
            if (_p.In1Kind[r] != WorkshopParams.NoKind && resources.Stock(_p.In1Kind[r]) < _p.In1Qty[r]) return false;
            if (_p.In2Kind[r] != WorkshopParams.NoKind && resources.Stock(_p.In2Kind[r]) < _p.In2Qty[r]) return false;
            return true;
        }

        private void RecordInputShortage(int r, ResourceModel resources)
        {
            if (_p.In1Kind[r] != WorkshopParams.NoKind && resources.Stock(_p.In1Kind[r]) < _p.In1Qty[r])
                resources.RecordShortage(_p.In1Kind[r], _p.In1Qty[r] - resources.Stock(_p.In1Kind[r]));
            if (_p.In2Kind[r] != WorkshopParams.NoKind && resources.Stock(_p.In2Kind[r]) < _p.In2Qty[r])
                resources.RecordShortage(_p.In2Kind[r], _p.In2Qty[r] - resources.Stock(_p.In2Kind[r]));
        }

        /// <summary>
        /// 为配方挑工人：从该岗位当天适合劳动的工人里，选满足最低技能且当天还没被用的人，技能低的优先、相同编号小的优先。
        /// 凑不够返回 null（不标记任何人）。
        /// </summary>
        private int[] PickWorkers(int r, int[] jobWorkers, PopulationModel pop, bool[] used)
        {
            int need = _p.Workers[r];
            int[] picked = new int[need];
            int got = 0;
            int skill = _p.Job[r] - 1;
            bool[] taken = new bool[jobWorkers.Length];
            while (got < need)
            {
                int best = -1;
                int bestSkill = int.MaxValue;
                for (int i = 0; i < jobWorkers.Length; i++)
                {
                    if (taken[i] || used[jobWorkers[i]]) continue;
                    int s = pop.Skill(jobWorkers[i], skill);
                    if (s < _p.MinSkill[r]) continue;
                    if (s < bestSkill)
                    {
                        best = i;
                        bestSkill = s;
                    }
                }
                if (best < 0) return null;
                taken[best] = true;
                picked[got++] = jobWorkers[best];
            }
            return picked;
        }

        /// <summary>
        /// 结算一个游戏日。workersByJob[job]（job 从 1 开始）是当天适合劳动、岗位为 job 的人的编号（升序）。
        /// </summary>
        public void StepDay(ResourceModel resources, PopulationModel population, int[][] workersByJob)
        {
            StepDay(resources, population, workersByJob, null);
        }

        /// <summary>
        /// 带位置的结算：workplaceCellByJob（长度 Job.Count + 1，下标 0 不用）给出各岗位工作点所在格；
        /// 原料从离工作点最近的容器取、产物放进离工作点最近有空位的容器。传 null 与旧行为一致。
        /// </summary>
        public void StepDay(ResourceModel resources, PopulationModel population, int[][] workersByJob, int[] workplaceCellByJob)
        {
            if (resources == null) throw new ArgumentNullException("resources");
            if (population == null) throw new ArgumentNullException("population");
            if (workersByJob == null || workersByJob.Length != Workforce.Job.Count + 1) throw new ArgumentException("workersByJob 必须有 Job.Count + 1 项（下标 0 不用）");
            if (workplaceCellByJob != null && workplaceCellByJob.Length != Workforce.Job.Count + 1) throw new ArgumentException("workplaceCellByJob 必须有 Job.Count + 1 项（下标 0 不用）");
            AutoQueue(resources);
            bool[] used = new bool[population.PersonCount + 1];
            int keep = 0;
            for (int i = 0; i < _count; i++)
            {
                int r = _recipe[i];
                if (_jobPaused != null && _jobPaused(_p.Job[r]))
                {
                    // U4：工作点暂停——这张单原样保留（进度、余额、受阻天数都不变），今天不开工、不扣原料、不记实践、不记短缺
                    _recipe[keep] = r;
                    _batches[keep] = _batches[i];
                    _progress[keep] = _progress[i];
                    _blocked[keep] = _blocked[i];
                    _credit[keep] = _credit[i];
                    _status[keep] = StatusPaused;
                    keep++;
                    continue;
                }
                int batches = _batches[i];
                int progress = _progress[i];
                int blocked = _blocked[i];
                int credit = _credit[i];
                int status = StatusIdle;
                bool starting = progress == 0 && credit == 0;
                if (starting)
                {
                    if (!HasInputs(r, resources))
                    {
                        RecordInputShortage(r, resources);
                        status = StatusWaitingInputs;
                    }
                    else if (resources.FreeSpaceFor(_p.OutKind[r]) < _p.OutQty[r])
                    {
                        status = StatusWaitingSpace;
                    }
                }
                if (status == StatusIdle)
                {
                    int[] crew = PickWorkers(r, workersByJob[_p.Job[r]], population, used);
                    if (crew == null)
                    {
                        status = StatusWaitingWorkers;
                    }
                    else
                    {
                        for (int k = 0; k < crew.Length; k++) used[crew[k]] = true;
                        if (_practice != null) { for (int k = 0; k < crew.Length; k++) _practice(crew[k], _p.Job[r] - 1); }
                        int origin = workplaceCellByJob == null ? -1 : workplaceCellByJob[_p.Job[r]];
                        if (starting)
                        {
                            if (_p.In1Kind[r] != WorkshopParams.NoKind) resources.TryTake(_p.In1Kind[r], _p.In1Qty[r], FlowCause.OutInput, origin);
                            if (_p.In2Kind[r] != WorkshopParams.NoKind) resources.TryTake(_p.In2Kind[r], _p.In2Qty[r], FlowCause.OutInput, origin);
                        }
                        status = StatusWorking;
                        blocked = 0;
                        int cause = _p.In1Kind[r] == WorkshopParams.NoKind ? FlowCause.InGather : FlowCause.InProcess;
                        if (_efficiency == null)
                        {
                            progress++;
                            if (progress >= _p.Days[r])
                            {
                                resources.Produce(_p.OutKind[r], _p.OutQty[r], cause, origin);
                                _done[r]++;
                                batches--;
                                progress = 0;
                            }
                        }
                        else
                        {
                            long total = (long)progress * 1000 + credit + CrewSpeed(r, crew, population);
                            long need = (long)_p.Days[r] * 1000;
                            while (total >= need)
                            {
                                resources.Produce(_p.OutKind[r], _p.OutQty[r], cause, origin);
                                _done[r]++;
                                batches--;
                                total -= need;
                                if (batches == 0 || total == 0) break;
                                // 同一天接着开下一批：与开工相同的原料与空间条件，原料照常扣
                                if (!HasInputs(r, resources) || resources.FreeSpaceFor(_p.OutKind[r]) < _p.OutQty[r]) { total = 0; break; }
                                if (_p.In1Kind[r] != WorkshopParams.NoKind) resources.TryTake(_p.In1Kind[r], _p.In1Qty[r], FlowCause.OutInput, origin);
                                if (_p.In2Kind[r] != WorkshopParams.NoKind) resources.TryTake(_p.In2Kind[r], _p.In2Qty[r], FlowCause.OutInput, origin);
                            }
                            if (batches == 0) total = 0;
                            progress = (int)(total / 1000);
                            credit = (int)(total % 1000);
                        }
                    }
                }
                if (status != StatusWorking && progress == 0 && credit == 0) blocked++;
                _status[i] = status;
                if (batches == 0) continue;
                if (progress == 0 && credit == 0 && blocked > _p.OrderTimeoutDays) { _cancelled++; continue; }
                _recipe[keep] = r;
                _batches[keep] = batches;
                _progress[keep] = progress;
                _blocked[keep] = blocked;
                _status[keep] = status;
                _credit[keep] = credit;
                keep++;
            }
            _count = keep;
            _processedDays++;
        }

        /// <summary>一天的取暖：从燃料库按需求取（记为取暖消耗），返回满足度（需求为 0 记 1000）。</summary>
        public int BurnFuel(long demand, ResourceModel resources)
        {
            if (demand < 0) throw new ArgumentOutOfRangeException("demand");
            if (resources == null) throw new ArgumentNullException("resources");
            int satisfaction;
            if (demand == 0) satisfaction = 1000;
            else satisfaction = (int)(resources.TakeUpTo(ResourceKind.Fuel, demand, FlowCause.OutHeat) * 1000 / demand);
            _lastFuelPermille = satisfaction;
            return satisfaction;
        }

        /// <summary>
        /// 分家户取暖（有位置信息时使用）：家户按编号从小到大，各自从离住所最近的容器取燃料；返回全聚落合计的满足度。
        /// </summary>
        public int BurnFuelAt(long[] demandByHousehold, int[] homeCells, ResourceModel resources)
        {
            if (demandByHousehold == null) throw new ArgumentNullException("demandByHousehold");
            if (homeCells == null || homeCells.Length != demandByHousehold.Length) throw new ArgumentException("每个家户需要一个住所格");
            if (resources == null) throw new ArgumentNullException("resources");
            long demand = 0;
            long taken = 0;
            for (int h = 0; h < demandByHousehold.Length; h++)
            {
                if (demandByHousehold[h] < 0) throw new ArgumentOutOfRangeException("demandByHousehold");
                demand += demandByHousehold[h];
                taken += resources.TakeUpTo(ResourceKind.Fuel, demandByHousehold[h], FlowCause.OutHeat, true, homeCells[h]);
            }
            int satisfaction = demand == 0 ? 1000 : (int)(taken * 1000 / demand);
            _lastFuelPermille = satisfaction;
            return satisfaction;
        }

        public ulong Digest()
        {
            HashSerializer hasher = new HashSerializer();
            Serialize(hasher);
            return hasher.Hash;
        }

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
                if (count < 0 || count > _p.QueueCap) throw new InvalidDataException("工坊队列长度非法: " + count);
                if (processed < 0 || cancelled < 0 || rejected < 0) throw new InvalidDataException("工坊计数非法");
                if (lastFuel < -1 || lastFuel > 1000) throw new InvalidDataException("燃料满足度非法: " + lastFuel);
                if (processed == 0 && lastFuel != -1) throw new InvalidDataException("未处理任何一天却有燃料记录");
            }
            int[] recipe = reading ? new int[_p.QueueCap] : _recipe;
            int[] batches = reading ? new int[_p.QueueCap] : _batches;
            int[] progress = reading ? new int[_p.QueueCap] : _progress;
            int[] blocked = reading ? new int[_p.QueueCap] : _blocked;
            int[] status = reading ? new int[_p.QueueCap] : _status;
            int[] credit = reading ? new int[_p.QueueCap] : _credit;
            for (int i = 0; i < count; i++)
            {
                s.Serialize(ref recipe[i]);
                s.Serialize(ref batches[i]);
                s.Serialize(ref progress[i]);
                s.Serialize(ref blocked[i]);
                s.Serialize(ref status[i]);
                // S11.2：只有接入技能效率时才有余额字段（读写两侧的配置相同，由 WorkshopSystem 的参数指纹保证）
                if (_efficiency != null) s.Serialize(ref credit[i]);
                if (!reading) continue;
                if (credit[i] < 0 || credit[i] >= 1000) throw new InvalidDataException("订单工作余额非法: 第 " + i + " 张");
                if (credit[i] > 0 && blocked[i] != 0) throw new InvalidDataException("已开工的订单不应有受阻天数: 第 " + i + " 张");
                if (!Craft.IsValid(recipe[i])) throw new InvalidDataException("订单配方非法: 第 " + i + " 张");
                if (batches[i] < 1 || batches[i] > _p.MaxBatchesPerOrder) throw new InvalidDataException("订单批数非法: 第 " + i + " 张");
                if (progress[i] < 0 || progress[i] >= _p.Days[recipe[i]]) throw new InvalidDataException("订单进度非法: 第 " + i + " 张");
                if (blocked[i] < 0 || blocked[i] > _p.OrderTimeoutDays) throw new InvalidDataException("订单受阻天数非法: 第 " + i + " 张");
                if (progress[i] > 0 && blocked[i] != 0) throw new InvalidDataException("已开工的订单不应有受阻天数: 第 " + i + " 张");
                if (status[i] < StatusIdle || status[i] > StatusPaused) throw new InvalidDataException("订单状态非法: 第 " + i + " 张");
            }
            int[] done = reading ? new int[Craft.Count] : _done;
            for (int r = 0; r < Craft.Count; r++)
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
            _progress = progress;
            _blocked = blocked;
            _status = status;
            _credit = credit;
            _done = done;
        }
    }
}
