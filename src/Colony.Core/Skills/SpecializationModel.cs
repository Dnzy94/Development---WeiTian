using System;
using System.IO;
using Colony.Core.Kernel;
using Colony.Core.Population;
using Colony.Core.Talent;
using Colony.Core.Workforce;

namespace Colony.Core.Skills
{
    /// <summary>
    /// S11.3 专业资格、双专业资格与技能保持 / 遗忘（ADR-0033）。四件事彼此独立：
    /// - Skill（实际掌握程度）在 PopulationModel；
    /// - Intelligence（聪明能力，永久）在 TalentModel；
    /// - Qualification（正式专业资格：Spec1 / Spec2，岗位编号，0 = 没有）在这里，只能通过 <see cref="GrantQualification"/> 授予（S11.5 正式教育的入口），
    ///   S11.3 本身不自动授予；资格不等于"技能 ≥ 某个值"；
    /// - Dual Specialization Eligibility（双专业资格）在这里：只有聪明人才、只在某项技能**首次达到新的百分位里程碑**时判定一次（键控随机），
    ///   并且双专业者不超过 floor(在世人数 / 100)。资格不会因为遗忘而撤销。
    ///
    /// 实践：由各系统在真实工作发生时调用 <see cref="MarkPractice"/>（工坊班组开工、农事劳动被消耗、授课、听课、跟师傅干活）。
    /// 只被分配到岗位、没有订单、没有原料、被阻塞都不算实践。
    /// 遗忘：一项技能连续 GraceDays 天没有实践之后，每天累计 ForgetMilliPerDay 千分之一点（正式专业 × SpecialtyFactorPermille），
    /// 满 1000 降 1 点、不低于 0；余额存档，不会被取整吞掉；重新实践立即停止遗忘并清零余额。
    /// 恢复：技能低于历史最高值时，学习进度 × RelearnPermille（通过教育钩子）。
    /// 每天由技能系统在当天最后结算一次（<see cref="EndDay"/>）。全部整数运算。
    /// </summary>
    public sealed class SpecializationModel
    {
        public const int GrantOk = 0;
        public const int GrantInvalidJob = 1;
        public const int GrantNotAlive = 2;
        public const int GrantAlreadyQualified = 3;
        public const int GrantNeedsDualEligibility = 4;
        public const int GrantBothFilled = 5;

        private readonly SkillRetentionParams _p;
        private readonly ulong _seed;
        private readonly PopulationModel _pop;
        private readonly TalentModel _talent;
        private readonly int _k;

        private int _day;
        private int _judged;
        private int[] _spec1;
        private int[] _spec2;
        private byte[] _dual;
        private int[] _dualDay;
        private int[] _last;
        private int[] _forget;
        private int[] _peak;
        private long _forgotten;
        private int _dualGranted;

        // S11.5 正式教育（ADR-0035）。_formal 为 null 时没有课程（S11.4 行为）。
        private FormalEducationParams _formal;
        private int[] _course;      // 人 × 技能：已完成的课程进度（千分之一上课日）
        private int[] _qualDay1;    // 第一专业的获得日
        private int[] _qualDay2;    // 第二专业的获得日
        private int[] _graduates = new int[Job.Count];
        private int _seatsUsedToday; // 派生量：当天已占用的学校座位，EndDay 清零，不存档（存档时恒为 0）

        public SpecializationModel(ulong seed, SkillRetentionParams parameters, PopulationModel population, TalentModel talent)
        {
            if (parameters == null) throw new ArgumentNullException("parameters");
            if (population == null) throw new ArgumentNullException("population");
            if (talent == null) throw new ArgumentNullException("talent");
            parameters.Validate();
            _seed = seed;
            _p = parameters;
            _pop = population;
            _talent = talent;
            _k = population.SkillCount;
            int n = population.PersonCount;
            _spec1 = new int[n];
            _spec2 = new int[n];
            _dual = new byte[n];
            _dualDay = new int[n];
            _last = new int[n * _k];
            _forget = new int[n * _k];
            _peak = new int[n * _k];
            _course = new int[n * _k];
            _qualDay1 = new int[n];
            _qualDay2 = new int[n];
        }

        /// <summary>S11.5：接入正式教育参数（装配期，只由技能系统在 Attach 时调用）。null = 没有课程。</summary>
        public void SetFormalEducation(FormalEducationParams formal)
        {
            if (formal != null) formal.Validate();
            _formal = formal;
        }

        public int CourseProgress(int personId, int skill) { return _course[PK(personId, skill)]; }
        /// <summary>第一 / 第二专业的获得日；没有时为 -1。</summary>
        public int QualificationDay(int personId, int which)
        {
            int i = P(personId);
            if (which == 1) return _spec1[i] == 0 ? -1 : _qualDay1[i];
            return _spec2[i] == 0 ? -1 : _qualDay2[i];
        }
        public int Graduates(int job) { if (!Job.IsValid(job)) throw new ArgumentOutOfRangeException("job"); return _graduates[job - 1]; }
        public int TotalGraduates { get { int n = 0; for (int i = 0; i < Job.Count; i++) n += _graduates[i]; return n; } }

        /// <summary>这个人现在能不能在正式课程 job 上累计进度（不改变状态）：资格规则与 GrantQualification 完全一致。</summary>
        public bool CanEarnQualification(int personId, int job)
        {
            int i = P(personId);
            if (!Job.IsValid(job) || !_pop.IsAlive(personId) || personId > _judged) return false;
            if (_spec1[i] == job || _spec2[i] == job) return false;
            if (_spec1[i] == 0) return true;
            return _dual[i] != 0 && _spec2[i] == 0;
        }

        /// <summary>
        /// S11.5：学生今天真的上了一节课（来自教育的上课事件）。满足全部条件才累计课程进度：
        /// 有学校且还有座位、这门课开设、学生年龄够、学生还能获得这门资格、教师在该行业技能 ≥ 课程教师门槛。
        /// 进度 = 1000 × 学习倍率（S11.1 的同一个倍率）/ 1000；达到 lesson_days × 1000 时毕业并授予资格（不改变任何技能）。
        /// 返回是否占用了座位（累计了进度）。
        /// </summary>
        public bool AddLesson(int student, int teacher, int skill, int learnPermille)
        {
            if (_formal == null || _formal.SchoolSeats == 0) return false;
            if (skill < 0 || skill >= _k || skill >= Job.Count) return false;
            int days = _formal.LessonDays[skill];
            if (days == 0) return false;
            if (_seatsUsedToday >= _formal.SchoolSeats) return false;
            if (_pop.AgeDays(student) / 360 < _formal.MinAgeYears) return false;
            if (!CanEarnQualification(student, skill + 1)) return false;
            if (teacher < 1 || teacher > _pop.PersonCount || !_pop.IsAlive(teacher) || _pop.Skill(teacher, skill) < _formal.TeacherMinSkill) return false;
            _seatsUsedToday++;
            int at = PK(student, skill);
            long progress = (long)_course[at] + (long)1000 * learnPermille / 1000;
            long need = (long)days * 1000;
            if (progress >= need)
            {
                int result = GrantQualification(student, skill + 1);
                _course[at] = 0;
                if (result == GrantOk) _graduates[skill]++;
            }
            else
            {
                _course[at] = (int)progress;
            }
            return true;
        }

        /// <summary>已结算的天数（下一次结算的是第 Day 天）。</summary>
        public int Day { get { return _day; } }
        public int JudgedCount { get { return _judged; } }
        public long TotalForgotten { get { return _forgotten; } }
        public int DualGranted { get { return _dualGranted; } }

        private int P(int personId)
        {
            if (personId < 1 || personId > _pop.PersonCount) throw new ArgumentOutOfRangeException("personId");
            return personId - 1;
        }

        private int PK(int personId, int skill)
        {
            if (skill < 0 || skill >= _k) throw new ArgumentOutOfRangeException("skill");
            return P(personId) * _k + skill;
        }

        public int PrimarySpecialty(int personId) { return _spec1[P(personId)]; }
        public int SecondSpecialty(int personId) { return _spec2[P(personId)]; }
        public bool IsDualEligible(int personId) { return _dual[P(personId)] != 0; }
        /// <summary>获得双专业资格的游戏日；没有时为 -1。</summary>
        public int DualDay(int personId) { int i = P(personId); return _dual[i] == 0 ? -1 : _dualDay[i]; }
        /// <summary>skill（技能下标 = 岗位编号 − 1）是不是这个人的正式专业。</summary>
        public bool IsSpecialty(int personId, int skill) { int i = P(personId); return _spec1[i] == skill + 1 || _spec2[i] == skill + 1; }
        public int LastPracticeDay(int personId, int skill) { return _last[PK(personId, skill)]; }
        public int ForgetRemainder(int personId, int skill) { return _forget[PK(personId, skill)]; }
        public int PeakSkill(int personId, int skill) { return _peak[PK(personId, skill)]; }

        public int DualAlive
        {
            get
            {
                int n = 0;
                for (int id = 1; id <= _judged; id++) { if (_dual[id - 1] != 0 && _pop.IsAlive(id)) n++; }
                return n;
            }
        }

        /// <summary>floor(在世人数 × 1 / 100)。</summary>
        public int DualCap { get { return _pop.AliveCount * SkillRetentionParams.DualCapPercent / 100; } }

        // ---------- 授予资格（S11.5 正式教育的入口；S11.3 不自动调用）----------

        /// <summary>
        /// 授予正式专业资格 job（岗位编号 1..Job.Count）。普通人最多一个；有双专业资格的人可以有第二个（与第一个不同）。
        /// 不改变任何技能值（不会清除其他技能）。返回 Grant* 结果码。
        /// </summary>
        public int GrantQualification(int personId, int job)
        {
            int i = P(personId);
            if (!Job.IsValid(job)) return GrantInvalidJob;
            if (!_pop.IsAlive(personId) || personId > _judged) return GrantNotAlive;
            if (_spec1[i] == job || _spec2[i] == job) return GrantAlreadyQualified;
            if (_spec1[i] == 0) { _spec1[i] = job; _qualDay1[i] = _day; return GrantOk; }
            if (_dual[i] == 0) return GrantNeedsDualEligibility;
            if (_spec2[i] != 0) return GrantBothFilled;
            _spec2[i] = job;
            _qualDay2[i] = _day;
            return GrantOk;
        }

        // ---------- 实践与恢复（钩子）----------

        /// <summary>今天这个人真实地实践了技能 skill（技能下标）。重置宽限期并清零遗忘余额。</summary>
        public void MarkPractice(int personId, int skill)
        {
            if (personId < 1 || personId > _judged) return;
            int at = PK(personId, skill);
            _last[at] = _day;
            _forget[at] = 0;
        }

        /// <summary>重新学习倍率（千分比）：技能低于历史最高值时为 RelearnPermille，否则 1000。</summary>
        public int RelearnPermille(int personId, int skill)
        {
            if (personId < 1 || personId > _judged) return 1000;
            int at = PK(personId, skill);
            return _pop.Skill(personId, skill) < _peak[at] ? _p.RelearnPermille : 1000;
        }

        // ---------- 每日结算 ----------

        /// <summary>登记新出现的人（初始幸存者、新生儿、落户者）：历史最高 = 当前技能，最后实践日 = 今天。不触发任何判定。</summary>
        public void JudgeNewPeople()
        {
            while (_judged < _pop.PersonCount && _pop.HouseholdOf(_judged + 1) != 0)
            {
                int id = _judged + 1;
                for (int k = 0; k < _k; k++)
                {
                    int at = (id - 1) * _k + k;
                    _peak[at] = _pop.Skill(id, k);
                    _last[at] = _day;
                    _forget[at] = 0;
                }
                _judged++;
            }
        }

        /// <summary>结算第 Day 天：登记新人 → 成长里程碑（双专业判定）→ 遗忘。之后 Day + 1。</summary>
        public void EndDay()
        {
            JudgeNewPeople();
            for (int id = 1; id <= _judged; id++)
            {
                if (!_pop.IsAlive(id)) continue;
                for (int k = 0; k < _k; k++)
                {
                    int at = (id - 1) * _k + k;
                    int s = _pop.Skill(id, k);
                    if (s > _peak[at])
                    {
                        int fromLevel = _peak[at] / SkillRetentionParams.MilestoneStep;
                        int toLevel = s / SkillRetentionParams.MilestoneStep;
                        for (int level = fromLevel + 1; level <= toLevel; level++) TryDual(id, k, level);
                        _peak[at] = s;
                    }
                    if (_p.ForgetMilliPerDay == 0 || s == 0) continue;
                    if (_day - _last[at] <= _p.GraceDays) continue;
                    long rate = _p.ForgetMilliPerDay;
                    if (IsSpecialty(id, k)) rate = rate * _p.SpecialtyFactorPermille / 1000;
                    long total = _forget[at] + rate;
                    int points = (int)(total / 1000);
                    _forget[at] = (int)(total % 1000);
                    if (points > 0) _forgotten += _pop.ReduceSkill(id, k, points);
                }
            }
            _seatsUsedToday = 0;
            _day++;
        }

        private void TryDual(int id, int skill, int level)
        {
            int i = id - 1;
            if (_dual[i] != 0 || !_talent.IsTalented(id) || _p.DualChancePermille == 0) return;
            if ((DualAlive + 1) * 100 > _pop.AliveCount * SkillRetentionParams.DualCapPercent) return;
            if (Rng.Roll(_seed, RngDomain.Dual, id, (long)skill * 16 + level, 1000) >= _p.DualChancePermille) return;
            _dual[i] = 1;
            _dualDay[i] = _day;
            _dualGranted++;
        }

        public ulong Digest()
        {
            HashSerializer h = new HashSerializer();
            Serialize(h);
            return h.Hash;
        }

        /// <summary>对称序列化。读模式校验：人数与技能数一致、资格合法（第二专业需要第一专业与双专业资格）、双专业者必须聪明、
        /// 最后实践日不晚于今天、余额 0–999、历史最高不低于在世者当前技能、未登记的位置必须为空。</summary>
        public void Serialize(ISerializer s)
        {
            int people = _pop.PersonCount;
            int skills = _k;
            int day = _day;
            int judged = _judged;
            long forgotten = _forgotten;
            int granted = _dualGranted;
            s.Serialize(ref people);
            s.Serialize(ref skills);
            s.Serialize(ref day);
            s.Serialize(ref judged);
            s.Serialize(ref forgotten);
            s.Serialize(ref granted);
            bool reading = s.IsReading;
            if (reading)
            {
                if (people != _pop.PersonCount || skills != _k) throw new InvalidDataException("技能保持存档的人数或技能数与人口不一致");
                if (day < 0 || judged < 0 || judged > people || forgotten < 0 || granted < 0) throw new InvalidDataException("技能保持计数非法");
            }
            int[] spec1 = reading ? new int[people] : _spec1;
            int[] spec2 = reading ? new int[people] : _spec2;
            byte[] dual = reading ? new byte[people] : _dual;
            int[] dualDay = reading ? new int[people] : _dualDay;
            int[] last = reading ? new int[people * skills] : _last;
            int[] forget = reading ? new int[people * skills] : _forget;
            int[] peak = reading ? new int[people * skills] : _peak;
            for (int i = 0; i < people; i++)
            {
                s.Serialize(ref spec1[i]);
                s.Serialize(ref spec2[i]);
                s.Serialize(ref dual[i]);
                s.Serialize(ref dualDay[i]);
                for (int k = 0; k < skills; k++)
                {
                    int at = i * skills + k;
                    s.Serialize(ref last[at]);
                    s.Serialize(ref forget[at]);
                    s.Serialize(ref peak[at]);
                    if (!reading) continue;
                    if (last[at] < 0 || last[at] > day) throw new InvalidDataException("最后实践日非法: 人 " + (i + 1));
                    if (forget[at] < 0 || forget[at] >= 1000) throw new InvalidDataException("遗忘余额非法: 人 " + (i + 1));
                    if (peak[at] < 0 || peak[at] > PopulationModel.MaxVital) throw new InvalidDataException("历史最高技能非法: 人 " + (i + 1));
                    if (i < judged && _pop.IsAlive(i + 1) && peak[at] < _pop.Skill(i + 1, k)) throw new InvalidDataException("历史最高技能低于当前技能: 人 " + (i + 1));
                    if (i >= judged && (last[at] != 0 || forget[at] != 0 || peak[at] != 0)) throw new InvalidDataException("未登记的人不能有技能保持记录: 人 " + (i + 1));
                }
                if (!reading) continue;
                if (spec1[i] < 0 || spec1[i] > Job.Count || spec2[i] < 0 || spec2[i] > Job.Count) throw new InvalidDataException("专业资格非法: 人 " + (i + 1));
                if (dual[i] != 0 && dual[i] != 1) throw new InvalidDataException("双专业资格非法: 人 " + (i + 1));
                if (spec2[i] != 0 && (spec1[i] == 0 || dual[i] == 0 || spec2[i] == spec1[i])) throw new InvalidDataException("第二专业需要第一专业与双专业资格: 人 " + (i + 1));
                if (dual[i] != 0 && !_talent.IsTalented(i + 1)) throw new InvalidDataException("双专业资格需要聪明能力: 人 " + (i + 1));
                if (dualDay[i] < 0 || (dual[i] == 0 && dualDay[i] != 0)) throw new InvalidDataException("双专业获得日非法: 人 " + (i + 1));
                if (i >= judged && (spec1[i] != 0 || dual[i] != 0)) throw new InvalidDataException("未登记的人不能有资格: 人 " + (i + 1));
            }
            // S11.5：课程进度、资格获得日、各课程毕业人数（追加在 S11.3 数据之后）
            int[] course = reading ? new int[people * skills] : _course;
            int[] qd1 = reading ? new int[people] : _qualDay1;
            int[] qd2 = reading ? new int[people] : _qualDay2;
            for (int i = 0; i < people * skills; i++)
            {
                s.Serialize(ref course[i]);
                if (reading && course[i] < 0) throw new InvalidDataException("课程进度为负");
            }
            for (int i = 0; i < people; i++)
            {
                s.Serialize(ref qd1[i]);
                s.Serialize(ref qd2[i]);
                if (!reading) continue;
                if (qd1[i] < 0 || qd1[i] > day || qd2[i] < 0 || qd2[i] > day) throw new InvalidDataException("资格获得日非法: 人 " + (i + 1));
                if ((spec1[i] == 0 && qd1[i] != 0) || (spec2[i] == 0 && qd2[i] != 0)) throw new InvalidDataException("没有资格却有获得日: 人 " + (i + 1));
            }
            int[] graduates = reading ? new int[Job.Count] : _graduates;
            for (int j = 0; j < Job.Count; j++)
            {
                s.Serialize(ref graduates[j]);
                if (reading && graduates[j] < 0) throw new InvalidDataException("毕业人数为负");
            }
            if (!reading) return;
            _course = course;
            _qualDay1 = qd1;
            _qualDay2 = qd2;
            _graduates = graduates;
            _seatsUsedToday = 0;
            _day = day;
            _judged = judged;
            _forgotten = forgotten;
            _dualGranted = granted;
            _spec1 = spec1;
            _spec2 = spec2;
            _dual = dual;
            _dualDay = dualDay;
            _last = last;
            _forget = forget;
            _peak = peak;
        }
    }
}
