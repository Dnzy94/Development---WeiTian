using System;
using System.IO;
using Colony.Core.Agriculture;
using Colony.Core.Health;
using Colony.Core.Kernel;
using Colony.Core.Needs;
using Colony.Core.Population;
using Colony.Core.Education;
using Colony.Core.Spatial;
using Colony.Core.Skills;

namespace Colony.Core.Workforce
{
    /// <summary>
    /// 劳动力模型：每个岗位的配额与优先级（玩家可改），每天确定性地把适合的劳动者分配到岗位上。
    /// 工作分配本身存在人口模型里（JobOf），这里只存配额、优先级与诊断计数；不做居民 AI，只做有界的优先级 + 效用选择。
    /// 每日调整的顺序：
    /// 1) 释放不再合格的人（死亡、不适合劳动、被留作照料、技能不够）；
    /// 2) 配额下调时释放超额的人（效用最低的先走，效用相同编号大的先走）；
    /// 3) 按岗位优先级（数字小的先，相同按岗位编号）补缺：每个岗位从空闲且合格者里按效用从高到低选，效用相同取编号小的，
    ///    每天最多新分配 MaxMovesPerDay 个人。
    /// 效用 = 该岗位对应技能 x 技能权重 + 体力 x 体力权重 + 健康 x 健康权重。
    /// </summary>
    public sealed class WorkforceModel
    {
        private readonly WorkforceParams _p;
        private readonly PopulationModel _pop;
        private readonly NeedsModel _needs;
        private readonly HealthModel _health;

        private int[] _quota = new int[Job.Count];
        private int[] _priority = new int[Job.Count];
        private int _processedDays;
        private int _moves;
        private int _released;
        private int _lastMoves;
        private int _lastReleased;
        private int _rejected;

        private readonly SpatialModel _spatial;
        private EducationModel _education;
        private int _educationWeight;
        private Func<int, int, long> _normAdjust;
        private readonly int _distanceWeight;

        // 每日决策诊断（解释用，派生量，不存档；每次 AdjustDay 重算）
        public const int DecisionAssigned = 1;
        public const int DecisionReleasedUnfit = 2;
        public const int DecisionReleasedReserved = 3;
        public const int DecisionReleasedUnderSkilled = 4;
        public const int DecisionReleasedOverQuota = 5;

        private int _decisions;
        private int[] _dPerson = new int[0];
        private int[] _dJob = new int[0];
        private int[] _dKind = new int[0];
        private long[] _dScore = new long[0];
        private int[] _dDistance = new int[0];
        private int[] _dCandidates = new int[0];

        public WorkforceModel(WorkforceParams parameters, PopulationModel population, NeedsModel needs, HealthModel health)
            : this(parameters, population, needs, health, null, 0)
        {
        }

        /// <summary>
        /// 带空间的构造：岗位效用再减去 distanceWeight × 住所到工作点的格子距离（GridMetric），所以同等条件下离工作点近的人优先。
        /// spatial 为 null 时与 S5 完全一致。
        /// </summary>
        public WorkforceModel(WorkforceParams parameters, PopulationModel population, NeedsModel needs, HealthModel health, SpatialModel spatial, int distanceWeight)
        {
            if (distanceWeight < 0) throw new ArgumentOutOfRangeException("distanceWeight");
            _spatial = spatial;
            _distanceWeight = distanceWeight;
            if (parameters == null) throw new ArgumentNullException("parameters");
            if (population == null) throw new ArgumentNullException("population");
            if (needs == null) throw new ArgumentNullException("needs");
            if (health == null) throw new ArgumentNullException("health");
            parameters.Validate();
            if (population.SkillCount < Job.Count) throw new InvalidOperationException("人口至少要有 " + Job.Count + " 种技能才能对应全部岗位");
            _p = parameters;
            _pop = population;
            _needs = needs;
            _health = health;
            for (int j = 0; j < Job.Count; j++)
            {
                _quota[j] = parameters.DefaultQuota[j];
                _priority[j] = parameters.DefaultPriority[j];
            }
        }

        public int ProcessedDays { get { return _processedDays; } }
        public int TotalMoves { get { return _moves; } }
        public int TotalReleased { get { return _released; } }
        public int LastMoves { get { return _lastMoves; } }
        public int LastReleased { get { return _lastReleased; } }
        public int Rejected { get { return _rejected; } }

        public int Quota(int job) { CheckJob(job); return job == Job.Construction ? _cQuota : _quota[job - 1]; }
        public int Priority(int job) { CheckJob(job); return job == Job.Construction ? _cPriority : _priority[job - 1]; }

        private void CheckJob(int job)
        {
            if (!IsJob(job)) throw new ArgumentOutOfRangeException("job");
        }

        /// <summary>这个劳动力模型认识的岗位：6 个技能岗位；装配了建造系统时再加施工岗位（Job.Construction）。</summary>
        public bool IsJob(int job) { return Job.IsValid(job) || (_construction && job == Job.Construction); }

        /// <summary>玩家设置配额。岗位或数量非法返回 false 并计数。</summary>
        public bool SetQuota(int job, int quota)
        {
            if (!IsJob(job) || quota < 0 || quota > WorkforceParams.MaxQuota) { _rejected++; return false; }
            if (job == Job.Construction) _cQuota = quota;
            else _quota[job - 1] = quota;
            return true;
        }

        // ---------- C2 施工岗位（ADR-0048）----------

        private bool _construction;
        private int _cQuota;
        private int _cPriority;
        private Func<int> _cDemand;
        private Func<int> _cCell;

        /// <summary>
        /// C2：接入施工岗位（装配期，由 WorkforceSystem 在 Attach 时调用）。quota / priority 是玩家可调的目标人数与优先级（存档）；
        /// demand = 今天工地需要的施工者人数上限之和（没有工地为 0：施工者按"超出目标"释放，回到其他岗位，D-17）；
        /// cell = 施工者的工作地点（最早一个需要人手的工地所在的 Core 格），用于距离。两个委托是运行时接线，不存档。
        /// </summary>
        public void EnableConstruction(int quota, int priority, Func<int> demand, Func<int> cell)
        {
            if (quota < 0 || quota > WorkforceParams.MaxQuota) throw new ArgumentOutOfRangeException("quota");
            if (priority < 1 || priority > WorkforceParams.MaxPriority) throw new ArgumentOutOfRangeException("priority");
            if (demand == null) throw new ArgumentNullException("demand");
            if (cell == null) throw new ArgumentNullException("cell");
            _construction = true;
            _cQuota = quota;
            _cPriority = priority;
            _cDemand = demand;
            _cCell = cell;
        }

        public bool HasConstruction { get { return _construction; } }

        /// <summary>今天施工岗位实际使用的目标：min(玩家目标, 工地需求)。</summary>
        private int ConstructionQuota()
        {
            int demand = _cDemand();
            if (demand < 0) demand = 0;
            return demand < _cQuota ? demand : _cQuota;
        }

        /// <summary>每日调整用的岗位清单（技能岗位 1..6，接入时再加施工岗位）。</summary>
        private int[] AllJobs()
        {
            int[] jobs = new int[_construction ? Job.Count + 1 : Job.Count];
            for (int j = 0; j < Job.Count; j++) jobs[j] = j + 1;
            if (_construction) jobs[Job.Count] = Job.Construction;
            return jobs;
        }

        /// <summary>上岗最低技能：施工岗位没有技能门槛（显式例外，不按岗位编号取技能）。</summary>
        private bool MeetsMinSkill(int person, int job)
        {
            if (job == Job.Construction) return true;
            return _pop.Skill(person, job - 1) >= _p.MinSkill[job - 1];
        }

        // ---------- U4 工作点暂停（玩家状态，存档）----------

        private bool _worksiteControl;
        private bool[] _paused = new bool[Job.Count];

        /// <summary>U4：接入工作点暂停（装配期）。不接入时没有暂停状态，行为与存档布局与旧版逐字节相同。</summary>
        public void EnableWorksiteControl() { _worksiteControl = true; }

        public bool WorksiteControl { get { return _worksiteControl; } }

        /// <summary>某岗位的工作点是否被玩家暂停（未接入时恒为 false）。</summary>
        public bool IsPaused(int job) { CheckJob(job); return job != Job.Construction && _worksiteControl && _paused[job - 1]; }

        /// <summary>
        /// U4：玩家暂停 / 恢复某岗位的工作点。暂停期间：工坊该岗位的订单不开工、不扣原料、不推进；农事劳动为 0；
        /// 劳动力调整把该岗位的配额当作 0（在岗者按原有规则释放，再按优先级流向其他岗位）。配额本身不变，恢复后照常补缺。
        /// 未接入、岗位非法时返回 false 并计数。
        /// </summary>
        public bool SetPaused(int job, bool paused)
        {
            if (!_worksiteControl || !Job.IsValid(job)) { _rejected++; return false; }
            _paused[job - 1] = paused;
            return true;
        }

        /// <summary>每日调整实际使用的配额：暂停的工作点为 0，其余为玩家配额。</summary>
        public int EffectiveQuota(int job)
        {
            if (job == Job.Construction) { CheckJob(job); return ConstructionQuota(); } // 施工：工地暂停在建造系统里，按工地需求
            return IsPaused(job) ? 0 : Quota(job);
        }

        /// <summary>玩家设置优先级（数字小的先补缺）。岗位或数值非法返回 false 并计数。</summary>
        public bool SetPriority(int job, int priority)
        {
            if (!IsJob(job) || priority < 1 || priority > WorkforceParams.MaxPriority) { _rejected++; return false; }
            if (job == Job.Construction) _cPriority = priority;
            else _priority[job - 1] = priority;
            return true;
        }

        // ---------- 适合性与效用 ----------

        /// <summary>今天能不能干活：在世、劳动者年龄段、健康与体力达到门槛、病情不重。</summary>
        public static bool IsFit(WorkforceParams p, PopulationModel pop, NeedsModel needs, HealthModel health, int person)
        {
            if (!pop.IsAlive(person)) return false;
            if (needs.Band(person) != AgeBand.Worker) return false;
            if (pop.Health(person) < p.MinHealth || pop.Stamina(person) < p.MinStamina) return false;
            return health.TotalSeverity(person) <= p.MaxSickSeverity;
        }

        public bool IsFit(int person)
        {
            if (_away != null && _away(person)) return false;
            return IsFit(_p, _pop, _needs, _health, person);
        }

        private Func<int, bool> _away;

        private SkillEfficiencyParams _efficiency;
        private Func<int, int, int> _innovation;

        /// <summary>S11.7：工艺改进的农事工作速度加成（千分比，运行时接线，不存档；只在接入技能效率时生效）。null = 不加成。</summary>
        public void SetInnovationBonus(Func<int, int, int> bonus)
        {
            _innovation = bonus;
        }

        /// <summary>S11.2：农事劳动按农业技能折算工作速度（装配期，只由 WorkforceSystem 在 Attach 时调用）。null 表示不接入。</summary>
        public void SetSkillEfficiency(SkillEfficiencyParams efficiency)
        {
            _efficiency = efficiency;
        }

        /// <summary>S9：不在聚落的人（远征中）今天干不了活。运行时接线，不存档。null 表示没有外部世界层，行为与旧版完全一致。</summary>
        public void SetAway(Func<int, bool> away)
        {
            _away = away;
        }

        /// <summary>
        /// 教育系统在 Attach 时接入：授课与带徒造成的产能损失（千分比）按 weight 折成岗位效用的扣分；农事劳动池按产能折算并计入学徒。运行时接线，不存档。
        /// </summary>
        public void SetEducation(EducationModel education, int weight)
        {
            _education = education;
            _educationWeight = weight;
        }

        /// <summary>今天身体上能干活（在世、健康与体力达标、病情不重），不看年龄段。学徒与学生用它判断能否搭手。</summary>
        public bool IsHealthy(int person)
        {
            if (!_pop.IsAlive(person)) return false;
            if (_away != null && _away(person)) return false;
            if (_pop.Health(person) < _p.MinHealth || _pop.Stamina(person) < _p.MinStamina) return false;
            return _health.TotalSeverity(person) <= _p.MaxSickSeverity;
        }

        public bool HasSpatial { get { return _spatial != null; } }

        /// <summary>某人住所到岗位工作点的格子距离；没有空间信息时返回 -1。</summary>
        public int DistanceTo(int person, int job)
        {
            CheckJob(job);
            if (_spatial == null) return -1;
            int work = job == Job.Construction ? _cCell() : _spatial.WorkplaceCell(job);
            return _spatial.Distance(_spatial.LocationCell(_pop.HouseholdOf(person)), work); // K4：没有住宅的家户在中心
        }

        /// <summary>S8：规范对岗位效用的调整（居民按自己的规范选择）。null 表示没有规范层，行为与旧版完全一致。</summary>
        public void SetNormAdjust(Func<int, int, long> adjust)
        {
            _normAdjust = adjust;
        }

        public long Utility(int person, int job)
        {
            CheckJob(job);
            // C2：施工岗位没有技能项、不受规范影响（显式例外）；体力、健康、距离、教育产能照常
            long skill = job == Job.Construction ? 0 : (long)_pop.Skill(person, job - 1) * _p.SkillWeight;
            long u = skill + (long)_pop.Stamina(person) * _p.StaminaWeight + (long)_pop.Health(person) * _p.HealthWeight;
            if (_spatial != null) u -= (long)_distanceWeight * DistanceTo(person, job);
            if (_education != null) u -= (long)_educationWeight * (1000 - _education.Capacity(person)) / 1000;
            if (_normAdjust != null && job != Job.Construction) u += _normAdjust(person, job);
            return u;
        }

        // ---------- 决策诊断 ----------

        public int DecisionCount { get { return _decisions; } }
        public int DecisionPerson(int i) { CheckDecision(i); return _dPerson[i]; }
        public int DecisionJob(int i) { CheckDecision(i); return _dJob[i]; }
        public int DecisionKind(int i) { CheckDecision(i); return _dKind[i]; }
        /// <summary>做出决定时这个人在这个岗位上的效用（含距离扣分）。</summary>
        public long DecisionScore(int i) { CheckDecision(i); return _dScore[i]; }
        public int DecisionDistance(int i) { CheckDecision(i); return _dDistance[i]; }
        /// <summary>分配时同一岗位当时可选的候选人数（含被选中的人）；释放类决定为 0。</summary>
        public int DecisionCandidates(int i) { CheckDecision(i); return _dCandidates[i]; }

        private void CheckDecision(int i)
        {
            if (i < 0 || i >= _decisions) throw new ArgumentOutOfRangeException("i");
        }

        private void Record(int person, int job, int kind, int candidates)
        {
            if (_decisions == _dPerson.Length)
            {
                int size = _decisions == 0 ? 16 : _decisions * 2;
                Array.Resize(ref _dPerson, size);
                Array.Resize(ref _dJob, size);
                Array.Resize(ref _dKind, size);
                Array.Resize(ref _dScore, size);
                Array.Resize(ref _dDistance, size);
                Array.Resize(ref _dCandidates, size);
            }
            _dPerson[_decisions] = person;
            _dJob[_decisions] = job;
            _dKind[_decisions] = kind;
            _dScore[_decisions] = Job.IsValid(job) ? Utility(person, job) : 0;
            _dDistance[_decisions] = Job.IsValid(job) ? DistanceTo(person, job) : -1;
            _dCandidates[_decisions] = candidates;
            _decisions++;
        }

        public int Filled(int job)
        {
            CheckJob(job);
            int n = 0;
            for (int id = 1; id <= _pop.PersonCount; id++) { if (_pop.JobOf(id) == job && _pop.IsAlive(id)) n++; }
            return n;
        }

        /// <summary>适合劳动、没有岗位、也没被留作照料的人数（诊断用：多少人闲着）。</summary>
        public int IdleWorkers
        {
            get
            {
                bool[] reserved = Reserved();
                int n = 0;
                for (int id = 1; id <= _pop.PersonCount; id++)
                {
                    if (_pop.JobOf(id) == Job.None && !reserved[id] && IsFit(id)) n++;
                }
                return n;
            }
        }

        /// <summary>今天适合劳动、在某岗位上的人的编号（升序）。</summary>
        public int[] FitWorkersOf(int job)
        {
            CheckJob(job);
            int count = 0;
            for (int id = 1; id <= _pop.PersonCount; id++) { if (_pop.JobOf(id) == job && IsFit(id)) count++; }
            int[] result = new int[count];
            int at = 0;
            for (int id = 1; id <= _pop.PersonCount; id++) { if (_pop.JobOf(id) == job && IsFit(id)) result[at++] = id; }
            return result;
        }

        // ---------- 照料约束 ----------

        /// <summary>
        /// 抚养负担达到阈值的家户要留出 CareReserve 个劳动者：选「最擅长的技能最低」的人，相同则编号大的先留。
        /// 派生量，不存档。
        /// </summary>
        private bool[] Reserved()
        {
            bool[] reserved = new bool[_pop.PersonCount + 1];
            if (_p.CareReserve == 0) return reserved;
            for (int h = 1; h <= _pop.HouseholdCount; h++)
            {
                if (_needs.LoadPermille(h) < _p.CareLoadPermille) continue;
                for (int pick = 0; pick < _p.CareReserve; pick++)
                {
                    int best = -1;
                    int bestSkill = int.MaxValue;
                    for (int m = 0; m < _pop.HouseholdMemberCount(h); m++)
                    {
                        int id = _pop.HouseholdMemberAt(h, m);
                        if (reserved[id] || !_pop.IsAlive(id) || _needs.Band(id) != AgeBand.Worker) continue;
                        int top = 0;
                        for (int j = 0; j < Job.Count; j++) { if (_pop.Skill(id, j) > top) top = _pop.Skill(id, j); }
                        if (top < bestSkill || (top == bestSkill && id > best))
                        {
                            best = id;
                            bestSkill = top;
                        }
                    }
                    if (best < 0) break;
                    reserved[best] = true;
                }
            }
            return reserved;
        }

        public bool IsReserved(int person)
        {
            if (person < 1 || person > _pop.PersonCount) throw new ArgumentOutOfRangeException("person");
            return Reserved()[person];
        }

        // ---------- 每日调整 ----------

        public void AdjustDay()
        {
            int n = _pop.PersonCount;
            bool[] reserved = Reserved();
            int released = 0;
            _decisions = 0;
            for (int id = 1; id <= n; id++)
            {
                int job = _pop.JobOf(id);
                if (job == Job.None) continue;
                if (!IsJob(job) || reserved[id] || !IsFit(id) || !MeetsMinSkill(id, job))
                {
                    int kind = !IsJob(job) || !IsFit(id) ? DecisionReleasedUnfit : (reserved[id] ? DecisionReleasedReserved : DecisionReleasedUnderSkilled);
                    Record(id, job, kind, 0);
                    _pop.SetJob(id, Job.None);
                    released++;
                }
            }
            int[] all = AllJobs();
            for (int a = 0; a < all.Length; a++)
            {
                int job = all[a];
                int filled = Filled(job);
                while (filled > EffectiveQuota(job))
                {
                    int worst = -1;
                    long worstUtility = long.MaxValue;
                    for (int id = 1; id <= n; id++)
                    {
                        if (_pop.JobOf(id) != job || !_pop.IsAlive(id)) continue;
                        long u = Utility(id, job);
                        if (u < worstUtility || (u == worstUtility && id > worst))
                        {
                            worst = id;
                            worstUtility = u;
                        }
                    }
                    if (worst < 0) break;
                    Record(worst, job, DecisionReleasedOverQuota, 0);
                    _pop.SetJob(worst, Job.None);
                    released++;
                    filled--;
                }
            }

            int[] order = _construction ? AssignOrder() : PriorityOrder();
            int moves = 0;
            for (int o = 0; o < order.Length; o++)
            {
                int job = order[o];
                int need = EffectiveQuota(job) - Filled(job);
                while (need > 0 && moves < _p.MaxMovesPerDay)
                {
                    int best = -1;
                    long bestUtility = long.MinValue;
                    int candidates = 0;
                    for (int id = 1; id <= n; id++)
                    {
                        if (_pop.JobOf(id) != Job.None || reserved[id] || !IsFit(id)) continue;
                        if (!MeetsMinSkill(id, job)) continue;
                        candidates++;
                        long u = Utility(id, job);
                        if (u > bestUtility)
                        {
                            best = id;
                            bestUtility = u;
                        }
                    }
                    if (best < 0) break;
                    Record(best, job, DecisionAssigned, candidates);
                    _pop.SetJob(best, job);
                    moves++;
                    need--;
                }
            }
            _lastMoves = moves;
            _lastReleased = released;
            _moves += moves;
            _released += released;
            _processedDays++;
        }

        /// <summary>C2：每日补缺顺序，包括施工岗位（按（优先级，岗位编号）升序；施工岗位编号 7，同优先级排在技能岗位之后）。</summary>
        private int[] AssignOrder()
        {
            int[] order = AllJobs();
            for (int i = 1; i < order.Length; i++)
            {
                int job = order[i];
                int j = i - 1;
                while (j >= 0 && (Priority(order[j]) > Priority(job) || (Priority(order[j]) == Priority(job) && order[j] > job)))
                {
                    order[j + 1] = order[j];
                    j--;
                }
                order[j + 1] = job;
            }
            return order;
        }

        /// <summary>技能岗位（1..6）按（优先级，岗位编号）升序。不含施工岗位（界面与旧代码按 6 个岗位使用它）。</summary>
        public int[] PriorityOrder()
        {
            int[] order = new int[Job.Count];
            for (int i = 0; i < Job.Count; i++) order[i] = i + 1;
            for (int i = 1; i < order.Length; i++)
            {
                int job = order[i];
                int j = i - 1;
                while (j >= 0 && (_priority[order[j] - 1] > _priority[job - 1] || (_priority[order[j] - 1] == _priority[job - 1] && order[j] > job)))
                {
                    order[j + 1] = order[j];
                    j--;
                }
                order[j + 1] = job;
            }
            return order;
        }

        // ---------- 农业劳动来源 ----------

        /// <summary>
        /// 今天每个聚落用于农事的劳动池（ADR-0045）：全聚落的农民（适合劳动者）汇成一个劳动池（每人 actionsPerWorker 点，乘技能效率与创新）。
        /// 不再按家户拥有的田数拆分（田归聚落所有）。返回长度 = 聚落数（现在为 1）。
        /// </summary>
        public int[] FarmLabor(AgricultureModel agriculture, int actionsPerWorker)
        {
            // S11.2：接入技能效率后，每个农民的劳动点 × 其农业技能的工作速度（千分比）。未接入时与 S6 逐字节相同。
            if (agriculture == null) throw new ArgumentNullException("agriculture");
            int[] labor = new int[agriculture.LaborPools];
            if (IsPaused(Job.Farming)) return labor; // U4：农场暂停，今天没有农事劳动（也就没有农事实践）
            long poolMilli = 0;
            for (int id = 1; id <= _pop.PersonCount; id++)
            {
                if (_pop.JobOf(id) != Job.Farming || !IsFit(id)) continue;
                long milli = (long)actionsPerWorker * (_education == null ? 1000 : _education.Capacity(id));
                if (_efficiency != null) milli = milli * _efficiency.SpeedPermille(_pop.Skill(id, Job.Farming - 1)) / 1000;
                if (_efficiency != null && _innovation != null) milli = milli * (1000 + _innovation(id, Job.Farming)) / 1000;
                poolMilli += milli;
            }
            if (_education != null) poolMilli += (long)actionsPerWorker * _education.ApprenticeWorkPermille(Job.Farming);
            long pool = poolMilli / 1000;
            labor[AgricultureModel.SettlementId] = pool > int.MaxValue ? int.MaxValue : (int)pool;
            return labor;
        }

        // ---------- 存档 ----------

        public ulong Digest()
        {
            HashSerializer hasher = new HashSerializer();
            Serialize(hasher);
            return hasher.Hash;
        }

        public void Serialize(ISerializer s)
        {
            bool reading = s.IsReading;
            int[] quota = reading ? new int[Job.Count] : _quota;
            int[] priority = reading ? new int[Job.Count] : _priority;
            for (int j = 0; j < Job.Count; j++)
            {
                s.Serialize(ref quota[j]);
                s.Serialize(ref priority[j]);
                if (reading)
                {
                    if (quota[j] < 0 || quota[j] > WorkforceParams.MaxQuota) throw new InvalidDataException("岗位配额非法: 岗位 " + (j + 1));
                    if (priority[j] < 1 || priority[j] > WorkforceParams.MaxPriority) throw new InvalidDataException("岗位优先级非法: 岗位 " + (j + 1));
                }
            }
            int processed = _processedDays;
            int moves = _moves;
            int released = _released;
            int lastMoves = _lastMoves;
            int lastReleased = _lastReleased;
            int rejected = _rejected;
            s.Serialize(ref processed);
            s.Serialize(ref moves);
            s.Serialize(ref released);
            s.Serialize(ref lastMoves);
            s.Serialize(ref lastReleased);
            s.Serialize(ref rejected);
            // U4：只有接入工作点暂停时才有这个字段（读写两侧配置相同，由 WorkforceSystem 的存档指纹保证）
            int pausedMask = 0;
            if (_worksiteControl)
            {
                for (int j = 0; j < Job.Count; j++) if (_paused[j]) pausedMask |= 1 << j;
                s.Serialize(ref pausedMask);
                if (reading && (pausedMask < 0 || pausedMask >= (1 << Job.Count))) throw new InvalidDataException("工作点暂停状态非法: " + pausedMask);
            }
            // C2：只有接入施工岗位时才有这两个字段（读写两侧配置相同，由 WorkforceSystem 的存档指纹保证）
            int cQuota = _cQuota;
            int cPriority = _cPriority;
            if (_construction)
            {
                s.Serialize(ref cQuota);
                s.Serialize(ref cPriority);
                if (reading && (cQuota < 0 || cQuota > WorkforceParams.MaxQuota)) throw new InvalidDataException("施工岗位配额非法: " + cQuota);
                if (reading && (cPriority < 1 || cPriority > WorkforceParams.MaxPriority)) throw new InvalidDataException("施工岗位优先级非法: " + cPriority);
            }
            if (!reading) return;
            for (int j = 0; j < Job.Count; j++) _paused[j] = (pausedMask & (1 << j)) != 0;
            if (processed < 0 || moves < 0 || released < 0 || lastMoves < 0 || lastReleased < 0 || rejected < 0) throw new InvalidDataException("劳动力计数非法");
            if (lastMoves > _p.MaxMovesPerDay) throw new InvalidDataException("单日新分配人数超过上限");
            for (int id = 1; id <= _pop.PersonCount; id++)
            {
                int job = _pop.JobOf(id);
                if (job != Job.None && !IsJob(job)) throw new InvalidDataException("人 " + id + " 的工作编号不在岗位范围内: " + job);
            }
            _cQuota = cQuota;
            _cPriority = cPriority;
            _quota = quota;
            _priority = priority;
            _processedDays = processed;
            _moves = moves;
            _released = released;
            _lastMoves = lastMoves;
            _lastReleased = lastReleased;
            _rejected = rejected;
        }
    }
}
