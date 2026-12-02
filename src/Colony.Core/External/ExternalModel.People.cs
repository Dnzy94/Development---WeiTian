using System;
using System.IO;
using Colony.Core.Agriculture;
using Colony.Core.Kernel;
using Colony.Core.Lifecycle;
using Colony.Core.Needs;
using Colony.Core.Norms;
using Colony.Core.Records;

namespace Colony.Core.External
{
    /// <summary>来访者与迁徙：外来者到达、玩家决定、落户；以及有界的迁出。</summary>
    public sealed partial class ExternalModel
    {
        public int ExternalCount { get { return _st.ExternalCount; } }

        private int Xi(int i)
        {
            if (i < 0 || i >= _st.ExternalCount) throw new ArgumentOutOfRangeException("i");
            return i;
        }

        public int ExternalGroup(int i) { return _st.X[ExternalState.XGroup][Xi(i)]; }
        public int ExternalKind(int i) { return _st.X[ExternalState.XKind][Xi(i)]; }
        public int ExternalOrigin(int i) { return _st.X[ExternalState.XOrigin][Xi(i)]; }
        public int ExternalAgeDays(int i) { return _st.X[ExternalState.XAge][Xi(i)]; }
        public int ExternalHealth(int i) { return _st.X[ExternalState.XHealth][Xi(i)]; }
        public int ExternalStamina(int i) { return _st.X[ExternalState.XStamina][Xi(i)]; }
        public int ExternalReason(int i) { return _st.X[ExternalState.XReason][Xi(i)]; }
        public int ExternalArrivalDay(int i) { return _st.X[ExternalState.XArrival][Xi(i)]; }
        public int ExternalDeadline(int i) { return _st.X[ExternalState.XDeadline][Xi(i)]; }
        public int ExternalDefers(int i) { return _st.X[ExternalState.XDefers][Xi(i)]; }
        public int ExternalStatus(int i) { return _st.X[ExternalState.XStatus][Xi(i)]; }
        public int ExternalHousehold(int i) { return _st.X[ExternalState.XHousehold][Xi(i)]; }
        public int ExternalPerson(int i) { return _st.X[ExternalState.XPerson][Xi(i)]; }
        public int ExternalPrevious(int i) { return _st.X[ExternalState.XPrev][Xi(i)]; }
        public int ExternalProvenanceEvent(int i) { return _st.X[ExternalState.XProvEv][Xi(i)]; }
        public bool ExternalHosted(int i) { return _st.X[ExternalState.XHosted][Xi(i)] == 1; }
        public int ExternalHostUntil(int i) { return _st.X[ExternalState.XHostUntil][Xi(i)]; }
        public int ExternalGroupSize(int i) { return _st.X[ExternalState.XGroupN][Xi(i)]; }
        public int ExternalMember(int i) { return _st.X[ExternalState.XMember][Xi(i)]; }

        public int SkillKinds { get { return _skills; } }

        public int ExternalSkill(int i, int skill)
        {
            Xi(i);
            if (skill < 0 || skill >= _skills) throw new ArgumentOutOfRangeException("skill");
            return _st.XSkill[i * _skills + skill];
        }

        /// <summary>某组外来者的第一个表项下标；没有返回 -1。</summary>
        public int FindGroup(int group)
        {
            for (int i = 0; i < _st.ExternalCount; i++)
            {
                if (_st.X[ExternalState.XGroup][i] == group && _st.X[ExternalState.XMember][i] == 0) return i;
            }
            return -1;
        }

        /// <summary>正在等待决定（等候或临时收留）的组数。</summary>
        public int PendingGroups
        {
            get
            {
                int n = 0;
                for (int i = 0; i < _st.ExternalCount; i++)
                {
                    if (_st.X[ExternalState.XMember][i] != 0) continue;
                    int s = _st.X[ExternalState.XStatus][i];
                    if (s == VisitStatus.Pending || s == VisitStatus.Hosted) n++;
                }
                return n;
            }
        }

        public int DepartedCount { get { return _st.DepartedCount; } }
        private int Di(int i)
        {
            if (i < 0 || i >= _st.DepartedCount) throw new ArgumentOutOfRangeException("i");
            return i;
        }
        public int DepartedPerson(int i) { return _st.D[ExternalState.DPerson][Di(i)]; }
        public int DepartedDay(int i) { return _st.D[ExternalState.DDay][Di(i)]; }
        public int DepartedHousehold(int i) { return _st.D[ExternalState.DHousehold][Di(i)]; }
        public int DepartedEvent(int i) { return _st.D[ExternalState.DEvent][Di(i)]; }
        public int DepartedReason(int i) { return _st.D[ExternalState.DReason][Di(i)]; }
        public bool DepartedReturned(int i) { return _st.D[ExternalState.DReturned][Di(i)] == 1; }
        public int DepartedPressure(int i) { return _st.D[ExternalState.DPressure][Di(i)]; }
        public int HouseholdLeaves { get { return _st.LeavesThisYear; } }
        public int LastLeaveDay(int household)
        {
            if (household < 1 || household > _households) throw new ArgumentOutOfRangeException("household");
            return _st.LastLeave[household - 1];
        }

        public int FreeSlots { get { return _pop.PersonCount - _pop.BornCount; } }

        // ===================================================================
        //  每日：来访者维护、到达
        // ===================================================================

        private void StepVisitors(int day)
        {
            for (int i = 0; i < _st.ExternalCount; i++)
            {
                if (_st.X[ExternalState.XMember][i] != 0) continue;
                int status = _st.X[ExternalState.XStatus][i];
                int n = _st.X[ExternalState.XGroupN][i];
                if (status == VisitStatus.Pending && day > _st.X[ExternalState.XDeadline][i])
                {
                    SetGroupStatus(i, n, VisitStatus.Expired);
                }
                else if (status == VisitStatus.Hosted)
                {
                    long need = (long)n * _p.HostFood;
                    long took = need > 0 ? _res.TakeUpTo(ResourceKind.Food, need, FlowCause.OutOther, false) : 0;
                    if (took < need)
                    {
                        SetGroupStatus(i, n, VisitStatus.Expired);
                    }
                    else if (day >= _st.X[ExternalState.XHostUntil][i])
                    {
                        SetGroupStatus(i, n, VisitStatus.Pending);
                        for (int k = 0; k < n; k++) _st.X[ExternalState.XDeadline][i + k] = day + _p.DeferDays;
                    }
                }
            }
            GenerateArrival(day);
            GenerateReturn(day);
        }

        private void SetGroupStatus(int first, int n, int status)
        {
            for (int k = 0; k < n; k++) _st.X[ExternalState.XStatus][first + k] = status;
        }

        private void GenerateArrival(int day)
        {
            if (PendingGroups >= _p.PendingMax || _st.ExternalCount + _p.GroupMax > ExternalState.MaxExternal) return;
            if (H(StArrival, day, 0, 10000) >= _p.ArrivalChance) return;
            int total = _p.WeightMigrant + _p.WeightRefugee;
            if (total <= 0) return;
            int kind = H(StArrival, day, 1, total) < _p.WeightMigrant ? VisitorKind.Migrant : VisitorKind.Refugee;
            int size = 1 + H(StGroup, day, 0, _p.GroupMax);
            int reason = kind == VisitorKind.Refugee ? H(StGroup, day, 1, 3) : ArrivalReason.Opportunity + H(StGroup, day, 2, 2);
            int origin = 1 + H(StGroup, day, 3, 8);
            int first = _st.ExternalCount;
            int group = _st.NextGroup++;
            int arrival = _records.RecordEvent(day, EventType.Arrival, 0, new int[0], 0, Math.Min(1000, size * 200), 0, 0, new int[0]);
            if (arrival == 0) _st.Dropped++;
            for (int m = 0; m < size; m++)
            {
                int i = _st.ExternalCount++;
                long key = (long)day * 8 + m;
                bool child = m > 0 && H(StMember, key, 0, 1000) < 400;
                int ageYears = child ? 2 + H(StMember, key, 3, 12) : _p.VisitorAgeMin + H(StMember, key, 1, _p.VisitorAgeMax - _p.VisitorAgeMin + 1);
                int ageDays = ageYears * 360 + H(StMember, key, 2, 360);
                int health = _p.VisitorHealthMin + H(StMember, key, 4, _p.VisitorHealthMax - _p.VisitorHealthMin + 1);
                if (kind == VisitorKind.Refugee) health = Math.Max(100, health - _p.RefugeeHealthCut);
                FillExternal(i, group, kind, origin, ageDays, health, health * 9 / 10, reason, day, m, size, arrival);
                for (int k = 0; k < _skills; k++)
                    _st.XSkill[i * _skills + k] = child ? 0 : _p.VisitorSkillMin + H(StMember, key, 10 + k, _p.VisitorSkillMax - _p.VisitorSkillMin + 1);
            }
            if (first < 0) return;
        }

        private void FillExternal(int i, int group, int kind, int origin, int ageDays, int health, int stamina, int reason, int day, int member, int size, int provEvent)
        {
            for (int f = 0; f < ExternalState.XFields; f++) _st.X[f][i] = 0;
            _st.X[ExternalState.XGroup][i] = group;
            _st.X[ExternalState.XKind][i] = kind;
            _st.X[ExternalState.XOrigin][i] = origin;
            _st.X[ExternalState.XAge][i] = ageDays;
            _st.X[ExternalState.XHealth][i] = health;
            _st.X[ExternalState.XStamina][i] = stamina;
            _st.X[ExternalState.XReason][i] = reason;
            _st.X[ExternalState.XArrival][i] = day;
            _st.X[ExternalState.XDeadline][i] = day + _p.WaitDays;
            _st.X[ExternalState.XStatus][i] = VisitStatus.Pending;
            _st.X[ExternalState.XProvEv][i] = provEvent;
            _st.X[ExternalState.XGroupN][i] = size;
            _st.X[ExternalState.XMember][i] = member;
        }

        /// <summary>迁出者回来：过了延迟之后每天有一定概率，以返乡探险者的身份回来，带着当年的技能与见闻（来源记在前身的编号上）。</summary>
        private void GenerateReturn(int day)
        {
            if (PendingGroups >= _p.PendingMax || _st.ExternalCount + 1 > ExternalState.MaxExternal) return;
            for (int d = 0; d < _st.DepartedCount; d++)
            {
                if (_st.D[ExternalState.DReturned][d] == 1 || day - _st.D[ExternalState.DDay][d] < _p.ReturnDelay) continue;
                if (H(StArrival, (long)day * 256 + d, 3, 10000) >= _p.ReturnChance) continue;
                int person = _st.D[ExternalState.DPerson][d];
                int i = _st.ExternalCount++;
                int group = _st.NextGroup++;
                int arrival = _records.RecordEvent(day, EventType.Arrival, 0, new int[0], _st.D[ExternalState.DEvent][d], 200, 0, 0, new int[0]);
                if (arrival == 0) _st.Dropped++;
                int ageDays = _pop.AgeDays(person) + (day - _st.D[ExternalState.DDay][d]);
                int health = Math.Max(_p.VisitorHealthMin, _pop.Health(person));
                FillExternal(i, group, VisitorKind.ReturningExplorer, 0, ageDays, health, Math.Max(100, _pop.Stamina(person)), ArrivalReason.ReturnHome, day, 0, 1, arrival);
                _st.X[ExternalState.XPrev][i] = person;
                _st.X[ExternalState.XHousehold][i] = 0;
                for (int k = 0; k < _skills; k++) _st.XSkill[i * _skills + k] = _pop.Skill(person, k);
                _st.D[ExternalState.DReturned][d] = 1;
                return;
            }
        }

        // ===================================================================
        //  玩家的决定
        // ===================================================================

        private int ChooseHousehold(int size, int preferred)
        {
            int max = _life.Parameters.HouseholdMax;
            if (preferred >= 1 && preferred <= _households)
            {
                int a = _life.AliveCountOf(preferred);
                if (a >= 1 && a + size <= max) return preferred;
            }
            int best = 0;
            int bestAlive = int.MaxValue;
            for (int h = 1; h <= _households; h++)
            {
                int a = _life.AliveCountOf(h);
                if (a < 1 || a + size > max) continue;
                if (a < bestAlive) { best = h; bestAlive = a; }
            }
            return best;
        }

        internal bool Decide(int day, int group, int action)
        {
            int first = FindGroup(group);
            if (first < 0 || action < 0 || action >= VisitAction.Count) { _st.Rejected++; return false; }
            int status = _st.X[ExternalState.XStatus][first];
            int n = _st.X[ExternalState.XGroupN][first];
            bool open = status == VisitStatus.Pending || status == VisitStatus.Hosted;
            if (!open) { _st.Rejected++; return false; }
            int prov = _st.X[ExternalState.XProvEv][first];
            if (action == VisitAction.Reject)
            {
                SetGroupStatus(first, n, VisitStatus.Rejected);
                int ev = _records.RecordEvent(day, EventType.Arrival, 0, new int[0], prov, 50, 0, 0, new int[0]);
                if (ev == 0) _st.Dropped++;
                return true;
            }
            if (action == VisitAction.Defer)
            {
                if (status != VisitStatus.Pending || _st.X[ExternalState.XDefers][first] >= _p.MaxDefers) { _st.Rejected++; return false; }
                for (int k = 0; k < n; k++)
                {
                    _st.X[ExternalState.XDefers][first + k]++;
                    int baseDay = Math.Max(day, _st.X[ExternalState.XDeadline][first + k]);
                    _st.X[ExternalState.XDeadline][first + k] = baseDay + _p.DeferDays;
                }
                return true;
            }
            if (action == VisitAction.Host)
            {
                if (status != VisitStatus.Pending || _st.X[ExternalState.XHosted][first] == 1 || _res.Stock(ResourceKind.Food) < (long)n * _p.HostFood) { _st.Rejected++; return false; }
                SetGroupStatus(first, n, VisitStatus.Hosted);
                for (int k = 0; k < n; k++)
                {
                    _st.X[ExternalState.XHosted][first + k] = 1;
                    _st.X[ExternalState.XHostUntil][first + k] = day + _p.HostDays;
                }
                return true;
            }
            // 接纳：需要出生/落户位与一个住得下的家户
            if (FreeSlots < n) { _st.Rejected++; return false; }
            int preferred = 0;
            if (_st.X[ExternalState.XPrev][first] > 0) preferred = _pop.HouseholdOf(_st.X[ExternalState.XPrev][first]);
            int household = ChooseHousehold(n, preferred);
            if (household == 0) { _st.Rejected++; return false; }
            int[] kin = AliveKin(household, 0);
            int[] ids = new int[n];
            for (int k = 0; k < n; k++)
            {
                int i = first + k;
                int[] skills = new int[_skills];
                for (int s = 0; s < _skills; s++) skills[s] = _st.XSkill[i * _skills + s];
                int id = _pop.Immigrate(household, _st.X[ExternalState.XAge][i], _st.X[ExternalState.XHealth][i], _st.X[ExternalState.XStamina][i], skills);
                _life.RegisterImmigrant(id);
                _needs.Resync();
                ids[k] = id;
            }
            int shown = n > EventLog.MaxParticipantsPerEvent ? EventLog.MaxParticipantsPerEvent : n;
            int[] participants = new int[shown];
            for (int k = 0; k < shown; k++) participants[k] = ids[k];
            int[] witnesses = new int[n + kin.Length];
            for (int k = 0; k < n; k++) witnesses[k] = ids[k];
            for (int k = 0; k < kin.Length; k++) witnesses[n + k] = kin[k];
            int accepted = _records.RecordEvent(day, EventType.Arrival, household, participants, prov, Math.Min(1000, 200 * n), _p.ArrivalEmotion, 0, witnesses);
            if (accepted == 0) _st.Dropped++;
            for (int k = 0; k < n; k++)
            {
                int i = first + k;
                _st.X[ExternalState.XStatus][i] = VisitStatus.Accepted;
                _st.X[ExternalState.XHousehold][i] = household;
                _st.X[ExternalState.XPerson][i] = ids[k];
                _st.X[ExternalState.XProvEv][i] = accepted;
            }
            return true;
        }

        internal void SetPolicy(int level)
        {
            if (level < 0 || level > 2) { _st.Rejected++; return; }
            _st.Policy = level;
        }

        // ===================================================================
        //  迁出：有界、可解释、持久
        // ===================================================================

        /// <summary>外部机会：有一处被探明、状况好、路也熟的遗址，或一位关系很好的商人。</summary>
        public int OpportunityScore()
        {
            for (int i = 0; i < _siteCount; i++)
            {
                int at = i * SiteClaim.Count + SiteClaim.Condition;
                if (_st.SiteState[i] >= ExternalSiteState.Visited && _st.Known[at] >= 600 && _st.Conf[at] >= 400 && _st.RouteFam[i] >= 500) return 1000;
            }
            for (int t = 0; t < _traderCount; t++)
            {
                if (_st.T[ExternalState.TRelation][t] >= 700) return 500;
            }
            return 0;
        }

        /// <summary>某家户当前的迁出压力与原因位（真相层的可解释分解）：返回压力，mask 为各项贡献不低于阈值四分之一的原因。</summary>
        public int LeavePressure(int household, out int mask)
        {
            mask = 0;
            if (household < 1 || household > _households) throw new ArgumentOutOfRangeException("household");
            int hardship = _life.Hardship(household);
            int shortage = Math.Min(1000, _st.ShortageStreak * 1000 / _p.MigShortageDays);
            int normP = 0;
            int a = _norms.FindNorm(NormScope.Household, household, NormType.Avoidance, 0);
            int b = _norms.FindNorm(NormScope.Household, household, NormType.Safety, 0);
            if (a > 0 && _norms.InEffect(a)) normP = Math.Max(normP, _norms.StrengthOf(a));
            if (b > 0 && _norms.InEffect(b)) normP = Math.Max(normP, _norms.StrengthOf(b));
            int opp = OpportunityScore();
            int ch = _p.MigWHardship * hardship / 1000;
            int cs = _p.MigWShortage * shortage / 1000;
            int cn = _p.MigWNorm * normP / 1000;
            int co = _p.MigWOpportunity * opp / 1000;
            int quarter = _p.MigThreshold / 4;
            if (ch > 0 && ch >= quarter) mask |= LeaveReason.Hardship;
            if (cs > 0 && cs >= quarter) mask |= LeaveReason.Shortage;
            if (cn > 0 && cn >= quarter) mask |= LeaveReason.Norm;
            if (co > 0 && co >= quarter) mask |= LeaveReason.Opportunity;
            if (_st.Policy == 0) mask |= LeaveReason.PolicyOpen;
            int children = 0;
            int members = _pop.HouseholdMemberCount(household);
            for (int i = 0; i < members; i++)
            {
                int person = _pop.HouseholdMemberAt(household, i);
                if (_pop.IsAlive(person) && _needs.Band(person) == AgeBand.Child) children++;
            }
            long total = (long)ch + cs + cn + co - (long)_st.Policy * _p.MigPolicyBrake - (long)children * _p.MigBondBrake;
            return total < 0 ? 0 : (int)Math.Min(total, 100000);
        }

        private void StepMigration(int day)
        {
            int year = day / ModelConstants.Days;
            if (year != _st.LeaveYear)
            {
                _st.LeaveYear = year;
                _st.LeavesThisYear = 0;
            }
            if (day % _p.MigrateInterval != 0 || _st.LeavesThisYear >= _p.MigMaxPerYear) return;
            int alive = _pop.AliveCount;
            if (alive <= _p.MigMinPopulation) return;
            for (int h = 1; h <= _households; h++)
            {
                int a = _life.AliveCountOf(h);
                if (a < 1 || alive - a < _p.MigMinPopulation) continue;
                int mask;
                int pressure = LeavePressure(h, out mask);
                if (pressure <= 0 || pressure < _p.MigThreshold) continue;
                if (H(StLeave, day, h, 10000) >= _p.MigChance) continue;
                Leave(h, day, pressure, mask);
                return;
            }
        }

        private void Leave(int household, int day, int pressure, int mask)
        {
            int members = _pop.HouseholdMemberCount(household);
            int[] leaving = new int[members];
            int count = 0;
            int workers = 0;
            for (int i = 0; i < members; i++)
            {
                int person = _pop.HouseholdMemberAt(household, i);
                if (!_pop.IsAlive(person)) continue;
                if (_st.AwayMission[person - 1] != 0) continue;
                leaving[count++] = person;
                if (_needs.Band(person) == AgeBand.Worker) workers++;
            }
            if (count == 0) return;
            int neighbor = 0;
            int bestDist = int.MaxValue;
            for (int h2 = 1; h2 <= _households; h2++)
            {
                if (h2 == household || _life.AliveCountOf(h2) < 1) continue;
                int d = _spatial.Distance(_spatial.LocationCell(household), _spatial.LocationCell(h2)); // K4：没有住宅的家户在中心
                if (d < bestDist) { bestDist = d; neighbor = h2; }
            }
            int[] witnesses = neighbor > 0 ? AliveKin(neighbor, 0) : new int[0];
            int shown = count > EventLog.MaxParticipantsPerEvent ? EventLog.MaxParticipantsPerEvent : count;
            int[] participants = new int[shown];
            for (int i = 0; i < shown; i++) participants[i] = leaving[i];
            int ev = _records.RecordEvent(day, EventType.Departure, household, participants, 0, Math.Min(1000, pressure / 2 + 1), _p.MigEmotion, 100, witnesses);
            if (ev == 0) _st.Dropped++;
            for (int i = 0; i < count; i++)
            {
                _life.ExternalExit(leaving[i], day);
                _needs.Resync();
                if (_st.DepartedCount >= ExternalState.MaxDeparted) { _st.Dropped++; continue; }
                int d = _st.DepartedCount++;
                _st.D[ExternalState.DPerson][d] = leaving[i];
                _st.D[ExternalState.DDay][d] = day;
                _st.D[ExternalState.DHousehold][d] = household;
                _st.D[ExternalState.DEvent][d] = ev;
                _st.D[ExternalState.DReason][d] = mask;
                _st.D[ExternalState.DReturned][d] = 0;
                _st.D[ExternalState.DPressure][d] = pressure;
            }
            if (neighbor > 0 && _p.MigNeighborHardship > 0) _life.ApplyHardship(neighbor, _p.MigNeighborHardship);
            if (ev > 0 && _life.Consequences.Add(ev, ConsequenceKind.LaborLoss, Math.Min(1000, workers * 250), 0)) _records.SetEventChannels(ev, Channel.People);
            _st.LastLeave[household - 1] = day;
            _st.LeavesThisYear++;
        }

        // ===================================================================
        //  校验（存档）
        // ===================================================================

        private void ValidatePeople(ExternalState st, int events)
        {
            int i = 0;
            while (i < st.ExternalCount)
            {
                Check(st.X[ExternalState.XMember][i] == 0, "来访者组必须从第 0 名成员开始");
                int group = st.X[ExternalState.XGroup][i];
                int n = st.X[ExternalState.XGroupN][i];
                Check(group >= 1 && group < st.NextGroup && n >= 1 && n <= 3 && i + n <= st.ExternalCount, "来访者组");
                if (i > 0) Check(group > st.X[ExternalState.XGroup][i - 1], "来访者组号未升序");
                int status = st.X[ExternalState.XStatus][i];
                Check(status >= 0 && status < VisitStatus.Count, "来访者状态");
                int kind = st.X[ExternalState.XKind][i];
                Check(kind == VisitorKind.Refugee || kind == VisitorKind.Migrant || kind == VisitorKind.ReturningExplorer, "来访者种类");
                for (int k = 0; k < n; k++)
                {
                    int j = i + k;
                    Check(st.X[ExternalState.XGroup][j] == group && st.X[ExternalState.XGroupN][j] == n && st.X[ExternalState.XMember][j] == k, "来访者组内成员不连续");
                    Check(st.X[ExternalState.XKind][j] == kind && st.X[ExternalState.XStatus][j] == status, "组内种类或状态不一致");
                    Check(st.X[ExternalState.XAge][j] >= 0 && st.X[ExternalState.XHealth][j] >= 0 && st.X[ExternalState.XHealth][j] <= 1000 && st.X[ExternalState.XStamina][j] >= 0 && st.X[ExternalState.XStamina][j] <= 1000, "来访者身体数值");
                    Check(st.X[ExternalState.XReason][j] >= 0 && st.X[ExternalState.XReason][j] < ArrivalReason.Count, "来访原因");
                    Check(st.X[ExternalState.XOrigin][j] >= 0 && st.X[ExternalState.XOrigin][j] <= 8, "来访者来源");
                    Check(st.X[ExternalState.XArrival][j] >= 0 && st.X[ExternalState.XDeadline][j] >= st.X[ExternalState.XArrival][j], "来访者日期");
                    Check(st.X[ExternalState.XDefers][j] >= 0 && st.X[ExternalState.XDefers][j] <= _p.MaxDefers, "搁置次数");
                    Check(st.X[ExternalState.XHosted][j] == 0 || st.X[ExternalState.XHosted][j] == 1, "收留标志");
                    Check(st.X[ExternalState.XProvEv][j] >= 0 && st.X[ExternalState.XProvEv][j] <= events, "来访者来源事件");
                    Check(st.X[ExternalState.XPrev][j] >= 0 && st.X[ExternalState.XPrev][j] <= _persons, "来访者前身");
                    if (kind == VisitorKind.ReturningExplorer) Check(st.X[ExternalState.XPrev][j] >= 1, "返乡者缺少前身");
                    bool accepted = status == VisitStatus.Accepted;
                    Check((st.X[ExternalState.XPerson][j] != 0) == accepted && (st.X[ExternalState.XHousehold][j] != 0) == accepted, "落户信息与状态不一致");
                    if (accepted)
                    {
                        int person = st.X[ExternalState.XPerson][j];
                        Check(person >= 1 && person <= _pop.BornCount && st.X[ExternalState.XHousehold][j] >= 1 && st.X[ExternalState.XHousehold][j] <= _households, "落户的人或家户");
                    }
                    for (int s = 0; s < _skills; s++) Check(st.XSkill[j * _skills + s] >= 0 && st.XSkill[j * _skills + s] <= 1000, "来访者技能");
                }
                i += n;
            }
            for (int d = 0; d < st.DepartedCount; d++)
            {
                int person = st.D[ExternalState.DPerson][d];
                Check(person >= 1 && person <= _pop.BornCount && !_pop.IsAlive(person), "迁出者必须已离开聚落");
                Check(st.D[ExternalState.DHousehold][d] >= 1 && st.D[ExternalState.DHousehold][d] <= _households, "迁出家户");
                Check(st.D[ExternalState.DDay][d] >= 0 && (d == 0 || st.D[ExternalState.DDay][d] >= st.D[ExternalState.DDay][d - 1]), "迁出日期");
                Check(st.D[ExternalState.DEvent][d] >= 0 && st.D[ExternalState.DEvent][d] <= events, "迁出事件");
                Check(st.D[ExternalState.DReason][d] >= 0 && st.D[ExternalState.DReason][d] <= LeaveReason.All, "迁出原因位");
                Check(st.D[ExternalState.DReturned][d] == 0 || st.D[ExternalState.DReturned][d] == 1, "返回标志");
                Check(st.D[ExternalState.DPressure][d] >= 0, "迁出压力");
            }
        }
    }
}
