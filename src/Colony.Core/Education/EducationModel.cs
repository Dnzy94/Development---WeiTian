using System;
using System.IO;
using Colony.Core.Kernel;
using Colony.Core.Needs;
using Colony.Core.Population;
using Colony.Core.Spatial;
using Colony.Core.Workforce;

namespace Colony.Core.Education
{
    /// <summary>
    /// 教育与技能成长（S6）。每个游戏日先按「当前生效的安排」结算学习（做工、听课、跟师傅干活），再为下一天重新安排教师、学生与学徒。
    ///
    /// 技能：整数 0 到 1000，只通过 PopulationModel.AddSkill 增长，有上限 SkillCap。进度用千分之一点累计，攒够 Threshold 点涨一技能点；
    /// 技能离上限越近、教师/师傅与学生的技能差越小，进度越少。来源三类：做工（Work）、直接授课（Teach）、学徒（Apprentice）。
    ///
    /// 教师不是固定岗位：在岗的、适合劳动的、没被留作照料的工人，只要相关技能与年龄够、本职岗位优先级不比教育更重要，就能临时授课，
    /// 授课期间产能损失 Intensity 千分比（Capacity）。评分 = 技能、体力、健康加权 + 本职岗位不重要的加分 − 本职工作点到授课地点的格子距离扣分 − 近期授课负荷扣分，
    /// 负荷让同样合适的人轮流上；平分取编号小者。同时授课的人数受上限 CapPermille 约束，岗位里只剩一个人时不抽调。
    /// 学生按目标技能（现有技能最高的一项，同分按编号错开）申请听课，离授课地点近的先得座位，超过 MaxLearnDistance 不去；
    /// 学徒跟同岗位的师傅干活，学徒有正式产出（农事）但效率低，师傅每带一个学徒损失一部分产能。
    /// 教育政策关闭时授课与学徒全部停止，做工带来的成长仍然继续。
    /// </summary>
    public sealed class EducationModel
    {
        public const int SourceWork = 1;
        public const int SourceTeach = 2;
        public const int SourceApprentice = 3;
        /// <summary>S11.6：读书（不计入 S6 的三个成长计数，由技能系统自己统计）。</summary>
        public const int SourceBook = 4;

        public const int DecisionTeacher = 1;
        public const int DecisionStudent = 2;
        public const int DecisionStudentOut = 3;
        public const int DecisionApprentice = 4;
        public const int DecisionApprenticeOut = 5;

        public const int TeacherNone = 0;
        public const int TeacherSelected = 1;
        public const int TeacherNotWorking = 2;
        public const int TeacherReserved = 3;
        public const int TeacherPriorityProtected = 4;
        public const int TeacherSkillTooLow = 5;
        public const int TeacherTooYoung = 6;
        public const int TeacherCapReached = 7;
        public const int TeacherLowerScore = 8;
        public const int TeacherLastWorker = 9;
        public const int TeacherDisabled = 10;

        public const int LearnerNone = 0;
        public const int LearnerAttending = 1;
        public const int LearnerNoTeacher = 2;
        public const int LearnerNoSeat = 3;
        public const int LearnerTooFar = 4;
        public const int LearnerDisabled = 5;
        public const int LearnerNoMentor = 6;
        public const int LearnerApprenticed = 7;

        private const int DaysPerYear = 360;

        private readonly EducationParams _p;
        private readonly PopulationModel _pop;
        private readonly NeedsModel _needs;
        private readonly WorkforceModel _work;
        private readonly SpatialModel _space;
        private readonly int _k;

        // 存档状态
        private int _enabled;
        private int _intensity;
        private int _priority;
        private int _cap;
        private int _processedDays;
        private int _rejected;
        private long _gainWork;
        private long _gainTeach;
        private long _gainApprentice;
        private long _lostPermille;
        private long _teacherDays;
        private int[] _progress;
        private int[] _teachSkill;
        private int[] _teachShare;
        private int[] _load;
        private int[] _mentor;
        private int[] _appSkill;
        private int[] _attend;
        private int[] _attendTeacher;

        // 派生量（不存档，每次学习/安排后重算）
        private int[] _mentees;
        private int[] _teacherReason;
        private int[] _learnerReason;
        private int[] _lastGain;
        private int[] _lastSource;
        private int[] _lastSkill;
        private int _decisions;
        private int[] _dKind = new int[32];
        private int[] _dPerson = new int[32];
        private int[] _dSkill = new int[32];
        private int[] _dOther = new int[32];
        private long[] _dScore = new long[32];
        private int[] _dDistance = new int[32];
        private int[] _dExtra = new int[32];
        private int[] _dRunner = new int[32];
        private long[] _dRunnerScore = new long[32];

        public EducationModel(EducationParams parameters, PopulationModel population, NeedsModel needs, WorkforceModel workforce, SpatialModel spatial)
        {
            if (parameters == null) throw new ArgumentNullException("parameters");
            if (population == null) throw new ArgumentNullException("population");
            if (needs == null) throw new ArgumentNullException("needs");
            if (workforce == null) throw new ArgumentNullException("workforce");
            if (spatial == null) throw new ArgumentNullException("spatial");
            parameters.Validate();
            if (population.SkillCount < Job.Count) throw new InvalidOperationException("人口至少要有 " + Job.Count + " 种技能");
            _p = parameters;
            _pop = population;
            _needs = needs;
            _work = workforce;
            _space = spatial;
            _k = Job.Count;
            _enabled = parameters.PolicyEnabled;
            _intensity = parameters.PolicyIntensity;
            _priority = parameters.PolicyPriority;
            _cap = parameters.PolicyCapPermille;
            AllocateState(population.PersonCount);
        }

        private void AllocateState(int n)
        {
            _progress = new int[n * _k];
            _teachSkill = new int[n];
            _teachShare = new int[n];
            _load = new int[n];
            _mentor = new int[n];
            _appSkill = new int[n];
            _attend = new int[n];
            _attendTeacher = new int[n];
            ResetDerived(n);
        }

        private void ResetDerived(int n)
        {
            _mentees = new int[n];
            _teacherReason = new int[n];
            _learnerReason = new int[n];
            _lastGain = new int[n];
            _lastSource = new int[n];
            _lastSkill = new int[n];
            _decisions = 0;
            RebuildMentees();
        }

        private void RebuildMentees()
        {
            for (int i = 0; i < _mentees.Length; i++) _mentees[i] = 0;
            for (int i = 0; i < _mentor.Length; i++) { if (_mentor[i] != 0) _mentees[_mentor[i] - 1]++; }
        }

        // ---------- 政策 ----------

        public bool Enabled { get { return _enabled == 1; } }
        public int Intensity { get { return _intensity; } }
        public int Priority { get { return _priority; } }
        public int CapPermille { get { return _cap; } }
        public int Rejected { get { return _rejected; } }
        public int ProcessedDays { get { return _processedDays; } }

        /// <summary>设置教育政策；任何一项不合法就整条忽略并计数。</summary>
        public bool SetPolicy(int enabled, int intensity, int priority, int capPermille)
        {
            if ((enabled != 0 && enabled != 1) || intensity < 0 || intensity > 1000 || priority < 1 || priority > WorkforceParams.MaxPriority || capPermille < 0 || capPermille > 1000)
            {
                _rejected++;
                return false;
            }
            _enabled = enabled;
            _intensity = intensity;
            _priority = priority;
            _cap = capPermille;
            return true;
        }

        // ---------- 产能（给生产系统用） ----------

        private void CheckPerson(int person)
        {
            if (person < 1 || person > _teachSkill.Length) throw new ArgumentOutOfRangeException("person");
        }

        /// <summary>某人今天用于本职的产能千分比：1000 减去授课占用，再减去每带一个学徒的损失；不低于 0。</summary>
        public int Capacity(int person)
        {
            CheckPerson(person);
            int i = person - 1;
            int c = 1000 - _teachShare[i] - _mentees[i] * _p.MentorPenaltyPermille;
            if (_extraLoad != null) c -= _extraLoad(person);
            return c < 0 ? 0 : c;
        }

        /// <summary>这个人今天能不能进工坊班组：产能不低于 CrewMinPermille。</summary>
        public bool CanCrew(int person)
        {
            return Capacity(person) >= _p.CrewMinPermille;
        }

        /// <summary>以某岗位为学习目标、在跟师傅干活的学徒折合的产出千分比（每个学徒 ApprenticeEfficiencyPermille，必须身体能干活且师傅在岗）。</summary>
        public int ApprenticeWorkPermille(int job)
        {
            int total = 0;
            for (int i = 0; i < _mentor.Length; i++)
            {
                if (_mentor[i] == 0 || _appSkill[i] != job) continue;
                if (!ApprenticeWorking(i + 1)) continue;
                total += _p.ApprenticeEfficiencyPermille;
            }
            return total;
        }

        private bool ApprenticeWorking(int person)
        {
            int m = _mentor[person - 1];
            if (m == 0) return false;
            return _work.IsHealthy(person) && _pop.JobOf(m) == _appSkill[person - 1] && _work.IsFit(m);
        }

        // ---------- 查询 ----------

        public int TeachingSkill(int person) { CheckPerson(person); return _teachSkill[person - 1]; }
        public int TeachingShare(int person) { CheckPerson(person); return _teachShare[person - 1]; }
        public int Load(int person) { CheckPerson(person); return _load[person - 1]; }
        public int MentorOf(int person) { CheckPerson(person); return _mentor[person - 1]; }
        public int ApprenticeSkill(int person) { CheckPerson(person); return _appSkill[person - 1]; }
        public int AttendingSkill(int person) { CheckPerson(person); return _attend[person - 1]; }
        public int AttendingTeacher(int person) { CheckPerson(person); return _attendTeacher[person - 1]; }
        public int MenteeCount(int person) { CheckPerson(person); return _mentees[person - 1]; }
        public int Progress(int person, int skill)
        {
            CheckPerson(person);
            if (skill < 0 || skill >= _k) throw new ArgumentOutOfRangeException("skill");
            return _progress[(person - 1) * _k + skill];
        }

        public int TeacherCount
        {
            get { int n = 0; for (int i = 0; i < _teachSkill.Length; i++) { if (_teachSkill[i] != 0) n++; } return n; }
        }

        public int StudentCount
        {
            get { int n = 0; for (int i = 0; i < _attend.Length; i++) { if (_attend[i] != 0) n++; } return n; }
        }

        public int ApprenticeCount
        {
            get { int n = 0; for (int i = 0; i < _mentor.Length; i++) { if (_mentor[i] != 0) n++; } return n; }
        }

        public long GainedBy(int source)
        {
            if (source == SourceWork) return _gainWork;
            if (source == SourceTeach) return _gainTeach;
            if (source == SourceApprentice) return _gainApprentice;
            throw new ArgumentOutOfRangeException("source");
        }

        /// <summary>累计损失的本职产能（千分比·人·天）：授课与带徒的机会成本。</summary>
        public long LostCapacityPermille { get { return _lostPermille; } }
        public long TeacherDays { get { return _teacherDays; } }

        public int TeacherReason(int person) { CheckPerson(person); return _teacherReason[person - 1]; }
        public int LearnerReason(int person) { CheckPerson(person); return _learnerReason[person - 1]; }
        /// <summary>今天一次结算里这个人技能涨了几点（0 表示没涨）。</summary>
        public int LastGain(int person) { CheckPerson(person); return _lastGain[person - 1]; }
        public int LastGainSource(int person) { CheckPerson(person); return _lastSource[person - 1]; }
        public int LastGainSkill(int person) { CheckPerson(person); return _lastSkill[person - 1]; }

        public int DecisionCount { get { return _decisions; } }
        public int DecisionKind(int i) { CheckDecision(i); return _dKind[i]; }
        public int DecisionPerson(int i) { CheckDecision(i); return _dPerson[i]; }
        public int DecisionSkill(int i) { CheckDecision(i); return _dSkill[i]; }
        public int DecisionOther(int i) { CheckDecision(i); return _dOther[i]; }
        public long DecisionScore(int i) { CheckDecision(i); return _dScore[i]; }
        public int DecisionDistance(int i) { CheckDecision(i); return _dDistance[i]; }
        /// <summary>教师决定：当时这个技能有多少学生要上课；学生/学徒落选：原因码。</summary>
        public int DecisionExtra(int i) { CheckDecision(i); return _dExtra[i]; }
        public int DecisionRunnerUp(int i) { CheckDecision(i); return _dRunner[i]; }
        public long DecisionRunnerUpScore(int i) { CheckDecision(i); return _dRunnerScore[i]; }

        private void CheckDecision(int i)
        {
            if (i < 0 || i >= _decisions) throw new ArgumentOutOfRangeException("i");
        }

        private void Record(int kind, int person, int skill, int other, long score, int distance, int extra, int runner, long runnerScore)
        {
            if (_decisions == _dKind.Length)
            {
                int size = _decisions * 2;
                Array.Resize(ref _dKind, size);
                Array.Resize(ref _dPerson, size);
                Array.Resize(ref _dSkill, size);
                Array.Resize(ref _dOther, size);
                Array.Resize(ref _dScore, size);
                Array.Resize(ref _dDistance, size);
                Array.Resize(ref _dExtra, size);
                Array.Resize(ref _dRunner, size);
                Array.Resize(ref _dRunnerScore, size);
            }
            _dKind[_decisions] = kind;
            _dPerson[_decisions] = person;
            _dSkill[_decisions] = skill;
            _dOther[_decisions] = other;
            _dScore[_decisions] = score;
            _dDistance[_decisions] = distance;
            _dExtra[_decisions] = extra;
            _dRunner[_decisions] = runner;
            _dRunnerScore[_decisions] = runnerScore;
            _decisions++;
        }

        /// <summary>学习目标：现有技能最高的一项；同分时按「(技能序号 + 人编号) 取模」错开，使相同技能的人不会全挤在同一项上。返回 0 到 Job.Count - 1。</summary>
        public int Interest(int person)
        {
            CheckPerson(person);
            int best = 0;
            int bestSkill = -1;
            int bestShift = 0;
            for (int k = 0; k < _k; k++)
            {
                int s = _pop.Skill(person, k);
                int shift = (k + person) % _k;
                if (s > bestSkill || (s == bestSkill && shift < bestShift))
                {
                    best = k;
                    bestSkill = s;
                    bestShift = shift;
                }
            }
            return best;
        }

        // ---------- 每日结算 ----------

        public void StepDay()
        {
            Learn();
            Decide();
            _processedDays++;
        }

        private int GapFactor(int gap)
        {
            if (gap < _p.MinGap) return 0;
            int f = (int)((long)gap * 1000 / _p.GapFull);
            return f > 1000 ? 1000 : f;
        }

        private int AddProgress(int person, int k, long milli, int source)
        {
            if (milli <= 0) return 0;
            if (_relearn != null) milli = milli * _relearn(person, k) / 1000;
            int at = (person - 1) * _k + k;
            long total = _progress[at] + milli;
            long unit = (long)_p.Threshold * 1000;
            int gained = 0;
            while (total >= unit)
            {
                int g = _pop.AddSkill(person, k, 1, CapOf(person));
                total -= unit;
                if (g == 0) { total = 0; break; }
                gained += g;
            }
            _progress[at] = (int)total;
            if (gained > 0)
            {
                _lastGain[person - 1] += gained;
                _lastSource[person - 1] = source;
                _lastSkill[person - 1] = k;
                if (source == SourceWork) _gainWork += gained;
                else if (source == SourceTeach) _gainTeach += gained;
                else if (source == SourceApprentice) _gainApprentice += gained;
            }
            return gained;
        }

        private Func<int, int> _extraLoad;

        /// <summary>
        /// S11.6：额外的时间占用（千分比，例如写书），从本职产能里扣除，与授课、带徒同一个公式（Capacity）。
        /// 运行时接线，不存档；null = 不扣（与 S11.5 逐字节相同）。
        /// </summary>
        public void SetExtraLoad(Func<int, int> extraLoad)
        {
            _extraLoad = extraLoad;
        }

        /// <summary>
        /// S11.6：读书带来的技能学习进度。进度 = progress × 1000 × 离个人上限的距离 / 1000（与做工同一形式），
        /// 再经过 S11.3 的重新学习倍率；技能达到 capSkill 时不再增加。返回实际增加的技能点（通常为 0）。不算实践。
        /// </summary>
        public int AddBookProgress(int person, int k, int progress, int capSkill)
        {
            CheckPerson(person);
            if (k < 0 || k >= _k) throw new ArgumentOutOfRangeException("k");
            if (progress <= 0 || !_pop.IsAlive(person) || _pop.Skill(person, k) >= capSkill) return 0;
            long milli = (long)progress * 1000 * Diminish(person, k) / 1000;
            return AddProgress(person, k, milli, SourceBook);
        }

        private long Diminish(int person, int k)
        {
            int s = _pop.Skill(person, k);
            int cap = CapOf(person);
            if (s >= cap) return 0;
            return (long)(cap - s) * 1000 / cap;
        }

        // ---------- S11.1 人才钩子（运行时接线，不存档；全部为 null 时与 S6 逐字节相同）----------

        private Func<int, int> _learnPermille;
        private Action<int, int> _practice;
        private Func<int, int, int> _relearn;
        private Func<int, int, bool> _mentorWorked;
        private Action<int, int, int> _lesson;

        /// <summary>
        /// S11.5：真实上课的观察钩子（运行时接线，不存档；null = 不观察，行为不变）。
        /// lesson(学生, 教师, 技能下标)：学生今天真的坐进了这位教师讲这门技能的课（教师在世、当天正在讲这门技能）。
        /// 只是被登记为学生、没有教师、教师没讲课都不会调用。
        /// </summary>
        public void SetLessonObserver(Action<int, int, int> lesson)
        {
            _lesson = lesson;
        }
        private int _crowdDecay;

        /// <summary>
        /// S11.4 师徒钩子（运行时接线，不存档；未设置时与 S11.3 逐字节相同）。
        /// mentorWorked(师傅, 技能下标)：师傅今天是否真的在这一行干了活（工坊班组开工 / 农事劳动被消耗）；不为 null 时，学徒只有在师傅真的干活的日子才学习、才算实践。
        /// crowdDecayPermille：同一师傅带多个学徒时每个学徒的教学质量 = 1000 × 1000 / (1000 + (学徒数 − 1) × crowdDecayPermille)；0 = 不递减。
        /// </summary>
        public void SetApprenticeHooks(Func<int, int, bool> mentorWorked, int crowdDecayPermille)
        {
            if (crowdDecayPermille < 0 || crowdDecayPermille > 10000) throw new ArgumentOutOfRangeException("crowdDecayPermille");
            _mentorWorked = mentorWorked;
            _crowdDecay = crowdDecayPermille;
        }

        /// <summary>师傅带 mentees 个学徒时，每个学徒的教学质量（千分比）。1 个学徒 = 1000。</summary>
        public int CrowdQualityPermille(int mentees)
        {
            if (mentees <= 1 || _crowdDecay == 0) return 1000;
            return (int)(1000L * 1000 / (1000 + (long)(mentees - 1) * _crowdDecay));
        }

        /// <summary>
        /// S11.4：师傅在工坊班组里时，他的学徒（学习目标为该岗位、身体能干活、师傅在岗）以 assistPermille 计入班组工作量的千分比总和。
        /// 只读查询，不改变任何状态。
        /// </summary>
        public int WorkshopAssistPermille(int mentor, int job, int assistPermille)
        {
            CheckPerson(mentor);
            if (assistPermille <= 0 || _mentees[mentor - 1] == 0) return 0;
            int total = 0;
            for (int i = 0; i < _mentor.Length; i++)
            {
                if (_mentor[i] != mentor || _appSkill[i] != job) continue;
                if (!ApprenticeWorking(i + 1)) continue;
                total += assistPermille;
            }
            return total;
        }

        /// <summary>
        /// S11.3：真实实践的观察钩子与重新学习倍率钩子（运行时接线，不存档；null 时与 S11.2 逐字节相同）。
        /// practice(人, 技能下标)：当天真的授课的教师、真的听了课的学生、真的跟师傅干活的学徒。做工本身不在这里算（由工坊与农事判定）。
        /// relearn(人, 技能下标)：学习进度倍率（千分比），用于"技能低于历史最高值时恢复更快"。
        /// </summary>
        public void SetRetentionHooks(Action<int, int> practice, Func<int, int, int> relearn)
        {
            _practice = practice;
            _relearn = relearn;
        }
        private Func<int, int> _capOf;
        private Func<int, int> _teachPermille;

        /// <summary>
        /// S11.1：人才对学习的三项作用（Speed / Ceiling / Teaching）。learnPermille(人) = 学习进度倍率（千分比），
        /// capOf(人) = 个人技能上限（1 到 1000），teachPermille(教师或师傅) = 其学生、学徒的进度倍率（千分比）。
        /// 任一项为 null 时该项保持 S6 行为。只由 S11 人才系统在 Attach 时设置。
        /// </summary>
        public void SetTalentHooks(Func<int, int> learnPermille, Func<int, int> capOf, Func<int, int> teachPermille)
        {
            _learnPermille = learnPermille;
            _capOf = capOf;
            _teachPermille = teachPermille;
        }

        private int CapOf(int person)
        {
            if (_capOf == null) return _p.SkillCap;
            int cap = _capOf(person);
            if (cap < 1) return 1;
            return cap > PopulationModel.MaxVital ? PopulationModel.MaxVital : cap;
        }

        private long Learner(int person, long milli)
        {
            return _learnPermille == null ? milli : milli * _learnPermille(person) / 1000;
        }

        private long Taught(int teacher, long milli)
        {
            return _teachPermille == null ? milli : milli * _teachPermille(teacher) / 1000;
        }

        private void Learn()
        {
            int n = _teachSkill.Length;
            for (int i = 0; i < n; i++) { _lastGain[i] = 0; _lastSource[i] = 0; _lastSkill[i] = 0; }
            for (int id = 1; id <= n; id++)
            {
                int i = id - 1;
                if (!_pop.IsAlive(id)) continue;
                int job = _pop.JobOf(id);
                if (Job.IsValid(job) && _work.IsFit(id)) // C2：施工岗位没有技能，不做"在岗学习"（显式例外）
                {
                    int cap = Capacity(id);
                    _lostPermille += 1000 - cap;
                    if (_teachSkill[i] != 0)
                    {
                        _teacherDays++;
                        if (_practice != null) _practice(id, _teachSkill[i] - 1);
                    }
                    // 做工：本职时间（1000 减授课占用）× 离上限越近越慢
                    int worked = 1000 - _teachShare[i];
                    long milli = (long)_p.WorkProgress * worked * Diminish(id, job - 1) / 1000;
                    AddProgress(id, job - 1, Learner(id, milli), SourceWork);
                }
                int k1 = _attend[i];
                if (k1 != 0)
                {
                    int t = _attendTeacher[i];
                    if (t != 0 && _pop.IsAlive(t) && _teachSkill[t - 1] == k1)
                    {
                        int gap = _pop.Skill(t, k1 - 1) - _pop.Skill(id, k1 - 1);
                        long milli = (long)_p.TeachProgress * GapFactor(gap) * Diminish(id, k1 - 1) / 1000;
                        AddProgress(id, k1 - 1, Learner(id, Taught(t, milli)), SourceTeach);
                        if (_practice != null) _practice(id, k1 - 1);
                        if (_lesson != null) _lesson(id, t, k1 - 1);
                    }
                }
                int m = _mentor[i];
                if (m != 0 && ApprenticeWorking(id) && (_mentorWorked == null || _mentorWorked(m, _appSkill[i] - 1)))
                {
                    int k = _appSkill[i] - 1;
                    int gap = _pop.Skill(m, k) - _pop.Skill(id, k);
                    long milli = (long)_p.ApprenticeProgress * GapFactor(gap) * Diminish(id, k) / 1000;
                    if (_crowdDecay != 0) milli = milli * CrowdQualityPermille(_mentees[m - 1]) / 1000;
                    AddProgress(id, k, Learner(id, Taught(m, milli)), SourceApprentice);
                    if (_practice != null) _practice(id, k);
                }
            }
        }

        private int Years(int person) { return _pop.AgeDays(person) / DaysPerYear; }

        private int WorkDistance(int fromJob, int toSkillIndex)
        {
            return _space.Distance(_space.WorkplaceCell(fromJob), _space.WorkplaceCell(toSkillIndex + 1));
        }

        private int HomeDistance(int person, int skillIndex)
        {
            return _space.Distance(_space.LocationCell(_pop.HouseholdOf(person)), _space.WorkplaceCell(skillIndex + 1)); // K4
        }

        private long TeacherScore(int person, int skillIndex)
        {
            int job = _pop.JobOf(person);
            long score = (long)_pop.Skill(person, skillIndex) * _p.TeacherSkillWeight + (long)_pop.Stamina(person) * _p.TeacherStaminaWeight + (long)_pop.Health(person) * _p.TeacherHealthWeight;
            score += (long)_work.Priority(job) * _p.TeacherPriorityWeight;
            score -= (long)WorkDistance(job, skillIndex) * _p.TeacherDistanceWeight;
            score -= (long)_load[person - 1] * _p.TeacherLoadWeight / 1000;
            return score;
        }

        private void Decide()
        {
            int n = _teachSkill.Length;
            _decisions = 0;
            for (int i = 0; i < n; i++)
            {
                // 授课负荷：今天授过课的加上授课占用，再整体衰减
                long load = _load[i] + _teachShare[i];
                load -= load * _p.LoadDecayPermille / 1000;
                _load[i] = (int)load;
                _teachSkill[i] = 0;
                _teachShare[i] = 0;
                _attend[i] = 0;
                _attendTeacher[i] = 0;
                _teacherReason[i] = TeacherNone;
                _learnerReason[i] = LearnerNone;
            }
            if (_enabled != 1)
            {
                for (int i = 0; i < n; i++)
                {
                    _mentor[i] = 0;
                    _appSkill[i] = 0;
                    _teacherReason[i] = TeacherDisabled;
                    _learnerReason[i] = LearnerDisabled;
                }
                RebuildMentees();
                return;
            }

            // 在岗适合劳动者与个人层面的教师资格
            int workers = 0;
            bool[] eligible = new bool[n + 1];
            for (int id = 1; id <= n; id++)
            {
                if (!_pop.IsAlive(id)) continue;
                int job = _pop.JobOf(id);
                if (!Job.IsValid(job) || !_work.IsFit(id)) { _teacherReason[id - 1] = TeacherNotWorking; continue; } // C2：施工岗位没有技能，不授课
                workers++;
                if (_work.IsReserved(id)) { _teacherReason[id - 1] = TeacherReserved; continue; }
                if (_work.Priority(job) < _priority) { _teacherReason[id - 1] = TeacherPriorityProtected; continue; }
                if (Years(id) < _p.TeacherMinYears) { _teacherReason[id - 1] = TeacherTooYoung; continue; }
                eligible[id] = true;
            }
            int capLeft = _cap == 0 ? 0 : (int)(((long)workers * _cap + 999) / 1000);
            if (_intensity == 0) capLeft = 0;

            // 学生：想学的技能（目标）→ 名单
            int[] target = new int[n + 1];
            int[][] wanting = new int[_k][];
            int[] wantCount = new int[_k];
            for (int pass = 0; pass < 2; pass++)
            {
                for (int id = 1; id <= n; id++)
                {
                    if (!IsStudent(id, false)) continue;
                    int k = Interest(id);
                    if (_pop.Skill(id, k) >= _p.StudentMaxSkill) continue;
                    target[id] = k + 1;
                    if (pass == 0) wantCount[k]++;
                    else wanting[k][--wantCount[k]] = id;
                }
                if (pass == 0) { for (int k = 0; k < _k; k++) wanting[k] = new int[wantCount[k]]; }
            }
            for (int k = 0; k < _k; k++) wantCount[k] = wanting[k].Length;

            // 按需求从大到小（同数按技能序号）安排教师
            int[] order = new int[_k];
            for (int k = 0; k < _k; k++) order[k] = k;
            for (int a = 1; a < _k; a++)
            {
                int cur = order[a];
                int b = a - 1;
                while (b >= 0 && wantCount[order[b]] < wantCount[cur]) { order[b + 1] = order[b]; b--; }
                order[b + 1] = cur;
            }
            int[] teachersLeftInJob = new int[Job.Count + 1];
            for (int j = 1; j <= Job.Count; j++) { int f = _work.Filled(j); teachersLeftInJob[j] = f > 1 ? f - 1 : 0; }
            int[][] taughtBy = new int[_k][];
            for (int o = 0; o < _k; o++)
            {
                int k = order[o];
                int demand = wantCount[k];
                taughtBy[k] = new int[0];
                if (demand == 0) continue;
                int[] students = SortByDistance(wanting[k], k);
                int minStudentSkill = int.MaxValue;
                for (int s = 0; s < students.Length; s++) { int sk = _pop.Skill(students[s], k); if (sk < minStudentSkill) minStudentSkill = sk; }
                int needTeachers = (demand + _p.SeatsPerTeacher - 1) / _p.SeatsPerTeacher;
                int[] chosen = new int[needTeachers];
                int chosenCount = 0;
                bool[] pickedHere = new bool[n + 1];
                while (chosenCount < needTeachers)
                {
                    int best = -1;
                    long bestScore = long.MinValue;
                    int runner = 0;
                    long runnerScore = long.MinValue;
                    for (int id = 1; id <= n; id++)
                    {
                        if (!eligible[id] || _teachSkill[id - 1] != 0 || pickedHere[id]) continue;
                        if (_pop.Skill(id, k) < _p.TeacherMinSkill || _pop.Skill(id, k) < minStudentSkill + _p.MinGap)
                        {
                            if (_teacherReason[id - 1] == TeacherNone) _teacherReason[id - 1] = TeacherSkillTooLow;
                            continue;
                        }
                        if (teachersLeftInJob[_pop.JobOf(id)] <= 0)
                        {
                            if (_teacherReason[id - 1] == TeacherNone || _teacherReason[id - 1] == TeacherSkillTooLow) _teacherReason[id - 1] = TeacherLastWorker;
                            continue;
                        }
                        long score = TeacherScore(id, k);
                        if (score > bestScore)
                        {
                            runner = best < 0 ? 0 : best;
                            runnerScore = best < 0 ? long.MinValue : bestScore;
                            best = id;
                            bestScore = score;
                        }
                        else if (score > runnerScore)
                        {
                            runner = id;
                            runnerScore = score;
                        }
                    }
                    if (best < 0) break;
                    if (capLeft <= 0)
                    {
                        // 名额用完：被淘汰的合格者记为「已达上限」
                        for (int id = 1; id <= n; id++) { if (eligible[id] && _teachSkill[id - 1] == 0 && !pickedHere[id] && _teacherReason[id - 1] == TeacherNone) _teacherReason[id - 1] = TeacherCapReached; }
                        break;
                    }
                    pickedHere[best] = true;
                    chosen[chosenCount++] = best;
                    capLeft--;
                    teachersLeftInJob[_pop.JobOf(best)]--;
                    _teachSkill[best - 1] = k + 1;
                    _teachShare[best - 1] = _intensity;
                    _teacherReason[best - 1] = TeacherSelected;
                    Record(DecisionTeacher, best, k, 0, bestScore, WorkDistance(_pop.JobOf(best), k), demand, runner, runnerScore);
                    if (runner != 0 && _teacherReason[runner - 1] == TeacherNone) _teacherReason[runner - 1] = TeacherLowerScore;
                }
                int[] team = new int[chosenCount];
                Array.Copy(chosen, team, chosenCount);
                taughtBy[k] = team;
                // 其余合格但没选上的人：分数更低
                for (int id = 1; id <= n; id++) { if (eligible[id] && _teachSkill[id - 1] == 0 && _teacherReason[id - 1] == TeacherNone && chosenCount > 0) _teacherReason[id - 1] = TeacherLowerScore; }

                // 座位：离授课地点近的先得
                int seats = chosenCount * _p.SeatsPerTeacher;
                int seated = 0;
                for (int s = 0; s < students.Length; s++)
                {
                    int sid = students[s];
                    int dist = HomeDistance(sid, k);
                    if (chosenCount == 0) { _learnerReason[sid - 1] = LearnerNoTeacher; Record(DecisionStudentOut, sid, k, 0, 0, dist, LearnerNoTeacher, 0, 0); continue; }
                    if (dist > _p.MaxLearnDistance) { _learnerReason[sid - 1] = LearnerTooFar; Record(DecisionStudentOut, sid, k, 0, 0, dist, LearnerTooFar, 0, 0); continue; }
                    if (seated >= seats) { _learnerReason[sid - 1] = LearnerNoSeat; Record(DecisionStudentOut, sid, k, 0, 0, dist, LearnerNoSeat, 0, 0); continue; }
                    int teacher = chosen[seated / _p.SeatsPerTeacher];
                    seated++;
                    _attend[sid - 1] = k + 1;
                    _attendTeacher[sid - 1] = teacher;
                    _learnerReason[sid - 1] = LearnerAttending;
                    Record(DecisionStudent, sid, k, teacher, 0, dist, 0, 0, 0);
                }
            }

            DecideApprentices(target);
            RebuildMentees();
        }

        /// <summary>能当学生的人：在世、年龄够、不是老人、没有岗位、没被留作照料、身体能行。asApprentice 时年龄门槛用学徒的。</summary>
        private bool IsStudent(int id, bool asApprentice)
        {
            if (!_pop.IsAlive(id)) return false;
            int minYears = asApprentice ? _p.ApprenticeMinYears : _p.StudentMinYears;
            if (Years(id) < minYears) return false;
            if (_needs.Band(id) == AgeBand.Elderly) return false;
            if (_pop.JobOf(id) != Job.None) return false;
            if (_work.IsReserved(id)) return false;
            return _work.IsHealthy(id);
        }

        private int[] SortByDistance(int[] ids, int skillIndex)
        {
            int[] r = (int[])ids.Clone();
            for (int a = 1; a < r.Length; a++)
            {
                int cur = r[a];
                int cd = HomeDistance(cur, skillIndex);
                int b = a - 1;
                while (b >= 0)
                {
                    int bd = HomeDistance(r[b], skillIndex);
                    if (bd > cd || (bd == cd && r[b] > cur)) { r[b + 1] = r[b]; b--; }
                    else break;
                }
                r[b + 1] = cur;
            }
            return r;
        }

        private bool MentorValid(int mentor, int k, int learner, int[] slots)
        {
            if (mentor < 1 || mentor > _teachSkill.Length) return false;
            if (!_pop.IsAlive(mentor) || _pop.JobOf(mentor) != k + 1 || !_work.IsFit(mentor)) return false;
            if (_pop.Skill(mentor, k) < _p.TeacherMinSkill || Years(mentor) < _p.TeacherMinYears) return false;
            if (_pop.Skill(mentor, k) - _pop.Skill(learner, k) < _p.MinGap) return false;
            return slots[mentor] < _p.MentorSlots;
        }

        private void DecideApprentices(int[] target)
        {
            int n = _teachSkill.Length;
            int[] slots = new int[n + 1];
            int[] newMentor = new int[n];
            int[] newSkill = new int[n];
            // 现有师徒关系仍然成立的先保留（稳定）
            for (int id = 1; id <= n; id++)
            {
                int m = _mentor[id - 1];
                if (m == 0) continue;
                int k = _appSkill[id - 1] - 1;
                if (k < 0 || !IsStudent(id, true) || target[id] != k + 1 || HomeDistance(id, k) > _p.MaxLearnDistance || !MentorValid(m, k, id, slots)) continue;
                newMentor[id - 1] = m;
                newSkill[id - 1] = k + 1;
                slots[m]++;
                _learnerReason[id - 1] = _learnerReason[id - 1] == LearnerAttending ? LearnerAttending : LearnerApprenticed;
                Record(DecisionApprentice, id, k, m, 0, HomeDistance(id, k), 1, 0, 0);
            }
            // 新学徒：目标技能的岗位上有师傅，离工作点近的先挑
            for (int k = 0; k < _k; k++)
            {
                int count = 0;
                for (int id = 1; id <= n; id++) { if (newMentor[id - 1] == 0 && target[id] == k + 1 && IsStudent(id, true)) count++; }
                if (count == 0) continue;
                int[] list = new int[count];
                int at = 0;
                for (int id = 1; id <= n; id++) { if (newMentor[id - 1] == 0 && target[id] == k + 1 && IsStudent(id, true)) list[at++] = id; }
                list = SortByDistance(list, k);
                for (int s = 0; s < list.Length; s++)
                {
                    int id = list[s];
                    int dist = HomeDistance(id, k);
                    if (dist > _p.MaxLearnDistance)
                    {
                        if (_learnerReason[id - 1] == LearnerNone) _learnerReason[id - 1] = LearnerTooFar;
                        Record(DecisionApprenticeOut, id, k, 0, 0, dist, LearnerTooFar, 0, 0);
                        continue;
                    }
                    int best = -1;
                    for (int m = 1; m <= n; m++)
                    {
                        if (!MentorValid(m, k, id, slots)) continue;
                        if (best < 0 || slots[m] < slots[best] || (slots[m] == slots[best] && _pop.Skill(m, k) > _pop.Skill(best, k))) best = m;
                    }
                    if (best < 0)
                    {
                        if (_learnerReason[id - 1] == LearnerNone) _learnerReason[id - 1] = LearnerNoMentor;
                        Record(DecisionApprenticeOut, id, k, 0, 0, dist, LearnerNoMentor, 0, 0);
                        continue;
                    }
                    newMentor[id - 1] = best;
                    newSkill[id - 1] = k + 1;
                    slots[best]++;
                    if (_learnerReason[id - 1] == LearnerNone) _learnerReason[id - 1] = LearnerApprenticed;
                    Record(DecisionApprentice, id, k, best, _pop.Skill(best, k), dist, 0, 0, 0);
                }
            }
            _mentor = newMentor;
            _appSkill = newSkill;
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
            int n = _teachSkill.Length;
            int count = n;
            int enabled = _enabled, intensity = _intensity, priority = _priority, cap = _cap, processed = _processedDays, rejected = _rejected;
            long gw = _gainWork, gt = _gainTeach, ga = _gainApprentice, lost = _lostPermille, tdays = _teacherDays;
            s.Serialize(ref count);
            s.Serialize(ref enabled);
            s.Serialize(ref intensity);
            s.Serialize(ref priority);
            s.Serialize(ref cap);
            s.Serialize(ref processed);
            s.Serialize(ref rejected);
            s.Serialize(ref gw);
            s.Serialize(ref gt);
            s.Serialize(ref ga);
            s.Serialize(ref lost);
            s.Serialize(ref tdays);
            if (reading)
            {
                if (count != n) throw new InvalidDataException("教育存档的人数与人口不一致: " + count);
                if ((enabled != 0 && enabled != 1) || intensity < 0 || intensity > 1000 || priority < 1 || priority > WorkforceParams.MaxPriority || cap < 0 || cap > 1000)
                    throw new InvalidDataException("教育政策非法");
                if (processed < 0 || rejected < 0 || gw < 0 || gt < 0 || ga < 0 || lost < 0 || tdays < 0) throw new InvalidDataException("教育计数非法");
            }
            int[] progress = reading ? new int[n * _k] : _progress;
            int[] teachSkill = reading ? new int[n] : _teachSkill;
            int[] teachShare = reading ? new int[n] : _teachShare;
            int[] load = reading ? new int[n] : _load;
            int[] mentor = reading ? new int[n] : _mentor;
            int[] appSkill = reading ? new int[n] : _appSkill;
            int[] attend = reading ? new int[n] : _attend;
            int[] attendTeacher = reading ? new int[n] : _attendTeacher;
            long unit = (long)_p.Threshold * 1000;
            for (int i = 0; i < n; i++)
            {
                for (int k = 0; k < _k; k++)
                {
                    s.Serialize(ref progress[i * _k + k]);
                    if (reading && (progress[i * _k + k] < 0 || progress[i * _k + k] >= unit)) throw new InvalidDataException("技能进度超出范围: 人 " + (i + 1));
                }
                s.Serialize(ref teachSkill[i]);
                s.Serialize(ref teachShare[i]);
                s.Serialize(ref load[i]);
                s.Serialize(ref mentor[i]);
                s.Serialize(ref appSkill[i]);
                s.Serialize(ref attend[i]);
                s.Serialize(ref attendTeacher[i]);
                if (!reading) continue;
                if (teachSkill[i] < 0 || teachSkill[i] > _k) throw new InvalidDataException("授课技能非法: 人 " + (i + 1));
                if (teachShare[i] < 0 || teachShare[i] > 1000 || (teachSkill[i] == 0 && teachShare[i] != 0)) throw new InvalidDataException("授课占用非法: 人 " + (i + 1));
                if (load[i] < 0) throw new InvalidDataException("授课负荷为负: 人 " + (i + 1));
                if (mentor[i] < 0 || mentor[i] > n || mentor[i] == i + 1) throw new InvalidDataException("师傅编号非法: 人 " + (i + 1));
                if (appSkill[i] < 0 || appSkill[i] > _k || (mentor[i] == 0) != (appSkill[i] == 0)) throw new InvalidDataException("学徒技能与师傅不一致: 人 " + (i + 1));
                if (attend[i] < 0 || attend[i] > _k || attendTeacher[i] < 0 || attendTeacher[i] > n || (attend[i] == 0) != (attendTeacher[i] == 0))
                    throw new InvalidDataException("听课状态非法: 人 " + (i + 1));
            }
            if (!reading) return;
            for (int i = 0; i < n; i++)
            {
                if (attendTeacher[i] != 0 && teachSkill[attendTeacher[i] - 1] != attend[i]) throw new InvalidDataException("听课的教师没有在教这个技能: 人 " + (i + 1));
            }
            _enabled = enabled;
            _intensity = intensity;
            _priority = priority;
            _cap = cap;
            _processedDays = processed;
            _rejected = rejected;
            _gainWork = gw;
            _gainTeach = gt;
            _gainApprentice = ga;
            _lostPermille = lost;
            _teacherDays = tdays;
            _progress = progress;
            _teachSkill = teachSkill;
            _teachShare = teachShare;
            _load = load;
            _mentor = mentor;
            _appSkill = appSkill;
            _attend = attend;
            _attendTeacher = attendTeacher;
            ResetDerived(n);
        }
    }
}
