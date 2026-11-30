using System;
using System.IO;
using Colony.Core.Agriculture;
using Colony.Core.Health;
using Colony.Core.Kernel;
using Colony.Core.Lifecycle;
using Colony.Core.Needs;
using Colony.Core.Records;
using Colony.Core.World;

namespace Colony.Core.External
{
    /// <summary>远征：任务框架、结算、产出落地。</summary>
    public sealed partial class ExternalModel
    {
        public int MissionCount { get { return _st.MissionCount; } }

        private int Mi(int mission)
        {
            if (mission < 1 || mission > _st.MissionCount) throw new ArgumentOutOfRangeException("mission");
            return mission - 1;
        }

        public int MissionSite(int m) { return _st.M[ExternalState.MSite][Mi(m)]; }
        public int MissionRoute(int m) { return _st.M[ExternalState.MRoute][Mi(m)]; }
        public int MissionLeader(int m) { return _st.M[ExternalState.MLeader][Mi(m)]; }
        public int MissionCrewCount(int m) { return _st.M[ExternalState.MCrewN][Mi(m)]; }

        public int MissionCrew(int m, int position)
        {
            int i = Mi(m);
            if (position < 0 || position >= _st.M[ExternalState.MCrewN][i]) throw new ArgumentOutOfRangeException("position");
            return _st.M[ExternalState.MCrew0 + position][i];
        }

        public int MissionPurposeOf(int m) { return _st.M[ExternalState.MPurpose][Mi(m)]; }
        public int MissionStrategy(int m) { return _st.M[ExternalState.MStrat][Mi(m)]; }
        public int MissionRetreatThreshold(int m) { return _st.M[ExternalState.MRetreat][Mi(m)]; }
        public int MissionIssueDay(int m) { return _st.M[ExternalState.MIssue][Mi(m)]; }
        public int MissionStartDay(int m) { return _st.M[ExternalState.MDepart][Mi(m)]; }
        public int MissionExpectedReturn(int m) { return _st.M[ExternalState.MExpect][Mi(m)]; }
        public int MissionReturnDay(int m) { return _st.M[ExternalState.MReturn][Mi(m)]; }
        public int MissionStateOf(int m) { return _st.M[ExternalState.MState][Mi(m)]; }
        public int MissionResultOf(int m) { return _st.M[ExternalState.MResult][Mi(m)]; }
        public int MissionEvent(int m) { return _st.M[ExternalState.MEvent][Mi(m)]; }
        public int MissionLaunchEvent(int m) { return _st.M[ExternalState.MLaunchEv][Mi(m)]; }
        public int MissionScore(int m) { return _st.M[ExternalState.MScore][Mi(m)]; }
        public int MissionDanger(int m) { return _st.M[ExternalState.MDanger][Mi(m)]; }
        public int MissionTripDays(int m) { return _st.M[ExternalState.MTrip][Mi(m)]; }
        public int MissionFoodTaken(int m) { return _st.M[ExternalState.MProvision][Mi(m)]; }
        public int MissionFoodFraction(int m) { return _st.M[ExternalState.MFoodFrac][Mi(m)]; }
        public int MissionWeatherTemp(int m) { return _st.M[ExternalState.MTemp][Mi(m)]; }
        public int MissionWeatherRain(int m) { return _st.M[ExternalState.MRain][Mi(m)]; }
        public int MissionGate(int m) { return _st.M[ExternalState.MGate][Mi(m)]; }

        /// <summary>得分分量（真相层）：0 基础 1 熟悉度 2 健康 3 技能 4 领队经验 5 站点状况 6 口粮 7 季节天气 8 策略 9 工具 10 路线风险 11 随机扰动。</summary>
        public int MissionComponent(int m, int index)
        {
            if (index < 0 || index >= ExternalState.CompCount) throw new ArgumentOutOfRangeException("index");
            return _st.M[ExternalState.MComp0 + index][Mi(m)];
        }

        public int MissionPlannedResource(int m, int slot) { CheckSlot(slot); return _st.M[ExternalState.MPlan0 + slot][Mi(m)]; }
        public int MissionOutputResource(int m, int slot) { CheckSlot(slot); return _st.M[ExternalState.MOut0 + slot][Mi(m)]; }
        public int MissionPlannedSeeds(int m) { return _st.M[ExternalState.MPlanSeed][Mi(m)]; }
        public int MissionOutputSeeds(int m) { return _st.M[ExternalState.MOutSeed][Mi(m)]; }
        public int MissionPlannedPractice(int m) { return _st.M[ExternalState.MPlanPractice][Mi(m)]; }
        public int MissionOutputPractice(int m) { return _st.M[ExternalState.MOutPractice][Mi(m)]; }

        private int CrewSlot(int m, int position)
        {
            if (position < 0 || position >= ExternalState.MaxCrew) throw new ArgumentOutOfRangeException("position");
            return Mi(m);
        }

        public int MissionInjury(int m, int position) { int i = CrewSlot(m, position); return _st.M[ExternalState.MInj0 + position][i]; }
        public int MissionDisease(int m, int position) { int i = CrewSlot(m, position); return _st.M[ExternalState.MDis0 + position][i]; }
        public int MissionDeath(int m, int position) { int i = CrewSlot(m, position); return _st.M[ExternalState.MDeath0 + position][i]; }
        public int MissionHealthAtDeparture(int m, int position) { int i = CrewSlot(m, position); return _st.M[ExternalState.MHealth0 + position][i]; }
        public int MissionDiseaseKind(int m) { return _st.M[ExternalState.MDisKind][Mi(m)]; }

        /// <summary>这个人现在在不在聚落（远征途中）。</summary>
        public bool IsAway(int person)
        {
            if (person < 1 || person > _persons) return false;
            int m = _st.AwayMission[person - 1];
            return m > 0 && _st.M[ExternalState.MState][m - 1] == MissionState.Away;
        }

        /// <summary>这个人所属的未结束远征（准备中或途中），没有返回 0。</summary>
        public int MissionOfPerson(int person)
        {
            if (person < 1 || person > _persons) return 0;
            return _st.AwayMission[person - 1];
        }

        public int LeaderExperience(int person)
        {
            if (person < 1 || person > _persons) throw new ArgumentOutOfRangeException("person");
            return _st.Exp[person - 1];
        }

        public int RestUntil(int person)
        {
            if (person < 1 || person > _persons) throw new ArgumentOutOfRangeException("person");
            return _st.Rest[person - 1];
        }

        public int ActiveMissions
        {
            get
            {
                int n = 0;
                for (int i = 0; i < _st.MissionCount; i++)
                {
                    int s = _st.M[ExternalState.MState][i];
                    if (s == MissionState.Prepared || s == MissionState.Away) n++;
                }
                return n;
            }
        }

        public int DefaultRetreat(int strategy)
        {
            return strategy == Strategy.Conservative ? _p.RetreatCons : (strategy == Strategy.Balanced ? _p.RetreatBal : _p.RetreatAggr);
        }

        private bool CrewEligible(int person, int day)
        {
            if (person < 1 || person > _pop.BornCount || !_pop.IsAlive(person)) return false;
            if (_needs.Band(person) != AgeBand.Worker) return false;
            if (_st.AwayMission[person - 1] != 0 || _st.Rest[person - 1] > day) return false;
            if (_health.IsIncapacitated(person)) return false;
            return true;
        }

        // ===================================================================
        //  出发命令
        // ===================================================================

        /// <summary>
        /// 组织远征。crew[0] 是领队。retreat 为负表示按策略取默认撤退阈值。任何不合法都返回 0 并计数，不改变其他状态。
        /// </summary>
        internal int Launch(int day, int site, int purpose, int strategy, int retreat, int[] crew)
        {
            if (crew == null || crew.Length < 1 || crew.Length > ExternalState.MaxCrew) { _st.Rejected++; return 0; }
            if (!ValidSite(site) || _st.SiteState[site - 1] == ExternalSiteState.Unknown) { _st.Rejected++; return 0; }
            if (!MissionPurposeValid(purpose) || !Strategy.IsValid(strategy) || retreat > 1000) { _st.Rejected++; return 0; }
            int route = RouteToSite(site);
            if (_st.RouteKnown[route - 1] != 1) { _st.Rejected++; return 0; }
            if (crew.Length < _p.CrewMin || crew.Length > _p.CrewMax) { _st.Rejected++; return 0; }
            if (_st.MissionCount >= _st.MissionCap || ActiveMissions >= _p.MaxActive) { _st.Rejected++; return 0; }
            for (int i = 0; i < crew.Length; i++)
            {
                if (!CrewEligible(crew[i], day)) { _st.Rejected++; return 0; }
                for (int j = 0; j < i; j++) { if (crew[j] == crew[i]) { _st.Rejected++; return 0; } }
            }
            int m = _st.MissionCount++;
            for (int f = 0; f < ExternalState.MFields; f++) _st.M[f][m] = 0;
            _st.M[ExternalState.MSite][m] = site;
            _st.M[ExternalState.MRoute][m] = route;
            _st.M[ExternalState.MLeader][m] = crew[0];
            _st.M[ExternalState.MCrewN][m] = crew.Length;
            for (int i = 0; i < crew.Length; i++)
            {
                _st.M[ExternalState.MCrew0 + i][m] = crew[i];
                _st.AwayMission[crew[i] - 1] = m + 1;
            }
            _st.M[ExternalState.MPurpose][m] = purpose;
            _st.M[ExternalState.MStrat][m] = strategy;
            _st.M[ExternalState.MRetreat][m] = retreat < 0 ? DefaultRetreat(strategy) : retreat;
            _st.M[ExternalState.MIssue][m] = day;
            _st.M[ExternalState.MDepart][m] = day + _p.PrepDays;
            _st.M[ExternalState.MExpect][m] = day + _p.PrepDays + 2 * _rDays[route - 1] + _p.SiteDays;
            _st.M[ExternalState.MReturn][m] = 0;
            _st.M[ExternalState.MState][m] = MissionState.Prepared;
            _st.M[ExternalState.MResult][m] = MissionResult.None;
            return m + 1;
        }

        private static bool MissionPurposeValid(int purpose) { return Colony.Core.External.MissionPurpose.IsValid(purpose); }

        /// <summary>出发之前取消（只有"准备中"可以）。</summary>
        internal bool Cancel(int mission)
        {
            if (mission < 1 || mission > _st.MissionCount) { _st.Rejected++; return false; }
            int m = mission - 1;
            if (_st.M[ExternalState.MState][m] != MissionState.Prepared) { _st.Rejected++; return false; }
            ReleaseCrew(m);
            _st.M[ExternalState.MState][m] = MissionState.Cancelled;
            _st.Cancelled++;
            return true;
        }

        private void ReleaseCrew(int m)
        {
            int n = _st.M[ExternalState.MCrewN][m];
            for (int i = 0; i < n; i++)
            {
                int person = _st.M[ExternalState.MCrew0 + i][m];
                if (person >= 1 && person <= _persons && _st.AwayMission[person - 1] == m + 1) _st.AwayMission[person - 1] = 0;
            }
        }

        // ===================================================================
        //  出发时结算（确定性：结果在出发这一天由当时的状态决定，途中存档不改变结果）
        // ===================================================================

        private void DepartDue(int day)
        {
            for (int m = 0; m < _st.MissionCount; m++)
            {
                if (_st.M[ExternalState.MState][m] != MissionState.Prepared || _st.M[ExternalState.MDepart][m] > day) continue;
                Depart(m, day);
            }
        }

        private void Depart(int m, int day)
        {
            // 出发前检查队员：死亡或重病的离队；领队不能出发则整个取消
            int n = _st.M[ExternalState.MCrewN][m];
            int[] crew = new int[ExternalState.MaxCrew];
            int kept = 0;
            for (int i = 0; i < n; i++)
            {
                int person = _st.M[ExternalState.MCrew0 + i][m];
                bool ok = _pop.IsAlive(person) && !_health.IsIncapacitated(person);
                if (i == 0 && !ok)
                {
                    ReleaseCrew(m);
                    _st.M[ExternalState.MState][m] = MissionState.Cancelled;
                    _st.Cancelled++;
                    return;
                }
                if (ok) crew[kept++] = person;
                else if (person >= 1 && person <= _persons && _st.AwayMission[person - 1] == m + 1) _st.AwayMission[person - 1] = 0;
            }
            n = kept;
            _st.M[ExternalState.MCrewN][m] = n;
            for (int i = 0; i < ExternalState.MaxCrew; i++) _st.M[ExternalState.MCrew0 + i][m] = i < n ? crew[i] : 0;

            int site = _st.M[ExternalState.MSite][m];
            int si = site - 1;
            int route = _st.M[ExternalState.MRoute][m];
            int ri = route - 1;
            int purpose = _st.M[ExternalState.MPurpose][m];
            int strategy = _st.M[ExternalState.MStrat][m];
            int leader = crew[0];

            DayWeather w = _climate.Weather(day);
            int temp = w.Temperature01C;
            int rain = w.Rain01mm;
            bool cold = temp < _p.ColdBelow01C;
            bool heavy = rain >= _p.HeavyRain01mm;
            bool flood = _records.OpenFlood > 0;

            int travel = ActualDays(route);
            int trip = 2 * travel + _p.SiteDays;
            long need = (long)n * trip * _p.ProvisionFood;
            long took = need > 0 ? _res.TakeUpTo(ResourceKind.Food, need, FlowCause.OutOther, false) : 0;
            int foodFrac = need == 0 ? 1000 : (int)(took * 1000 / need);

            long healthSum = 0, skillSum = 0;
            for (int i = 0; i < n; i++)
            {
                healthSum += _pop.Health(crew[i]);
                _st.M[ExternalState.MHealth0 + i][m] = _pop.Health(crew[i]);
                long sk = 0;
                for (int k = 0; k < _skills; k++) sk += _pop.Skill(crew[i], k);
                skillSum += sk / _skills;
            }
            int healthAvg = (int)(healthSum / n);
            int skillAvg = (int)(skillSum / n);
            int fam = _st.RouteFam[ri];
            int expC = Math.Min(_st.Exp[leader - 1], _p.LeaderExpCap) * 1000 / _p.LeaderExpCap;
            bool tools = _res.Stock(ResourceKind.Tools) >= _p.ToolsNeeded;

            int[] c = new int[ExternalState.CompCount];
            c[0] = _p.BaseScore;
            c[1] = _p.WFamiliarity * fam / 1000;
            c[2] = _p.WHealth * (healthAvg - 500) / 1000;
            c[3] = _p.WSkill * (skillAvg - 300) / 1000;
            c[4] = _p.WLeader * expC / 1000;
            c[5] = _p.WCondition * (_sCond[si] - 500) / 1000;
            c[6] = -(_p.WFood * (1000 - foodFrac) / 1000);
            c[7] = -((cold ? _p.WinterPenalty : 0) + (heavy ? _p.RainPenalty : 0) + (flood ? _p.FloodPenalty : 0));
            c[8] = strategy == Strategy.Conservative ? _p.ConsScore : (strategy == Strategy.Aggressive ? -_p.AggrScore : 0);
            c[9] = tools ? _p.ToolsBonus : 0;
            c[10] = -(_rRisk[ri] * (1000 - _p.FamRiskCut * fam / 1000) / 1000 / 2);
            c[11] = _p.Noise > 0 ? H(StNoise, m + 1, 1, 2 * _p.Noise + 1) - _p.Noise : 0;
            long sum = 0;
            for (int i = 0; i < c.Length; i++)
            {
                sum += c[i];
                _st.M[ExternalState.MComp0 + i][m] = c[i];
            }
            int score = Clamp(sum, 0, 1000);
            int danger = 1000 - score;
            int retreat = _st.M[ExternalState.MRetreat][m];
            int result;
            if (danger >= retreat) result = MissionResult.Retreat;
            else if (score >= _p.BandGreat) result = MissionResult.Great;
            else if (score >= _p.BandSuccess) result = MissionResult.Success;
            else if (score >= _p.BandPartial) result = MissionResult.Partial;
            else result = MissionResult.Failure;

            int days = result == MissionResult.Retreat ? Math.Max(1, trip * _p.RetreatTrip / 1000) : trip;
            _st.M[ExternalState.MReturn][m] = day + days;
            _st.M[ExternalState.MTrip][m] = days;
            _st.M[ExternalState.MScore][m] = score;
            _st.M[ExternalState.MDanger][m] = danger;
            _st.M[ExternalState.MResult][m] = result;
            _st.M[ExternalState.MProvision][m] = (int)Math.Min(took, int.MaxValue);
            _st.M[ExternalState.MFoodFrac][m] = foodFrac;
            _st.M[ExternalState.MTemp][m] = temp;
            _st.M[ExternalState.MRain][m] = rain;
            _st.M[ExternalState.MFlood][m] = flood ? 1 : 0;

            PlanOutputs(m, site, purpose, strategy, result);
            PlanHarm(m, n, crew, strategy, result, danger, temp, cold, heavy, flood, si);

            int home = _pop.HouseholdOf(leader);
            int[] participants = new int[n];
            for (int i = 0; i < n; i++) participants[i] = crew[i];
            int launch = _records.RecordEvent(day, EventType.Expedition, home, participants, 0, 100, 0, 0, new int[0]);
            if (launch == 0) _st.Dropped++;
            _st.M[ExternalState.MLaunchEv][m] = launch;
            _st.M[ExternalState.MState][m] = MissionState.Away;
        }

        private void PlanOutputs(int m, int site, int purpose, int strategy, int result)
        {
            int si = site - 1;
            int rw = result == MissionResult.Great ? _p.RewardGreat : (result == MissionResult.Success ? _p.RewardSuccess : (result == MissionResult.Partial ? _p.RewardPartial : 0));
            int mult = strategy == Strategy.Conservative ? _p.RewardCons : (strategy == Strategy.Aggressive ? _p.RewardAggr : 1000);
            if (rw > 0 && purpose == MissionPurpose.Collect)
            {
                for (int k = 0; k < ExternalState.Pools; k++)
                {
                    long amt = (long)_sPoolInit[si * ExternalState.Pools + k] * _p.GatherShare / 1000 * rw / 1000 * mult / 1000;
                    int remaining = _st.SitePool[si * ExternalState.Pools + k];
                    if (amt < 1 && remaining > 0) amt = 1;
                    if (amt > remaining) amt = remaining;
                    _st.M[ExternalState.MPlan0 + k][m] = (int)amt;
                }
            }
            if (rw > 0 && purpose == MissionPurpose.SeekSeeds && _st.SiteSeedRem[si] > 0)
            {
                long q = (long)_sSeedInit[si] * rw / 1000 * mult / 1000;
                if (q < 1) q = 1;
                if (q > _st.SiteSeedRem[si]) q = _st.SiteSeedRem[si];
                _st.M[ExternalState.MPlanSeed][m] = (int)q;
            }
            if (_sPracticeType[si] >= 0 && _st.SitePractice[si] == 0 && result != MissionResult.Retreat && result != MissionResult.Failure)
            {
                bool take;
                if (purpose == MissionPurpose.RecoverPractice) take = true;
                else
                {
                    int chance = result == MissionResult.Great ? _p.PracticeChanceGreat : (result == MissionResult.Success ? _p.PracticeChanceSuccess : 0);
                    take = chance > 0 && H(StPractice, m + 1, 0, 10000) < chance;
                }
                _st.M[ExternalState.MPlanPractice][m] = take ? 1 : 0;
            }
        }

        private void PlanHarm(int m, int n, int[] crew, int strategy, int result, int danger, int temp, bool cold, bool heavy, bool flood, int si)
        {
            int harmMult = strategy == Strategy.Conservative ? _p.HarmCons : (strategy == Strategy.Aggressive ? _p.HarmAggr : 1000);
            int factor = 400 + danger;
            int injChance = _p.InjuryBase + (result == MissionResult.Failure ? _p.InjuryFailureAdd : 0) + (result == MissionResult.Retreat ? _p.InjuryRetreatAdd : 0);
            int inj = Clamp((long)injChance * harmMult / 1000 * factor / 700, 0, 10000);
            bool bad = _sWaterBad[si];
            int disChance = Clamp((long)(_p.DiseaseBase + (bad ? _p.DiseaseWaterAdd : 0)) * harmMult / 1000, 0, 10000);
            int kind = bad ? HealthModel.Intestinal : (cold ? HealthModel.Respiratory : HealthModel.Wetland);
            _st.M[ExternalState.MDisKind][m] = kind;
            int gate = 0;
            if (result == MissionResult.Failure) gate |= 1;
            if (danger >= _p.DeathMinDanger) gate |= 2;
            if (cold || flood || heavy) gate |= 8;
            _st.M[ExternalState.MGate][m] = gate;
            for (int k = 0; k < n; k++)
            {
                int key = (m + 1) * 8 + k;
                if (H(StInjury, key, 0, 10000) < inj)
                    _st.M[ExternalState.MInj0 + k][m] = Clamp((long)_p.InjurySeverity * factor / 700, 1, 900);
                if (disChance > 0 && H(StDisease, key, 0, 10000) < disChance)
                    _st.M[ExternalState.MDis0 + k][m] = _p.DiseaseSeverity;
                bool frail = _st.M[ExternalState.MHealth0 + k][m] < _p.DeathMaxHealth;
                if ((gate & 1) != 0 && (gate & 2) != 0 && (gate & 8) != 0 && frail && H(StDeath, key, 0, 10000) < _p.DeathChance)
                {
                    _st.M[ExternalState.MDeath0 + k][m] = 1;
                    if (_st.M[ExternalState.MInj0 + k][m] == 0) _st.M[ExternalState.MInj0 + k][m] = Clamp((long)_p.InjurySeverity * factor / 700, 1, 900);
                }
            }
        }

        // ===================================================================
        //  归来：产出落地、事件、记忆、后果
        // ===================================================================

        private void ReturnDue(int day)
        {
            for (int m = 0; m < _st.MissionCount; m++)
            {
                if (_st.M[ExternalState.MState][m] != MissionState.Away || _st.M[ExternalState.MReturn][m] > day) continue;
                Return(m, day);
            }
        }

        private int[] AliveCrew(int m)
        {
            int n = _st.M[ExternalState.MCrewN][m];
            int[] tmp = new int[n];
            int count = 0;
            for (int i = 0; i < n; i++)
            {
                int person = _st.M[ExternalState.MCrew0 + i][m];
                if (_pop.IsAlive(person)) tmp[count++] = person;
            }
            int[] alive = new int[count];
            for (int i = 0; i < count; i++) alive[i] = tmp[i];
            return alive;
        }

        private int[] AliveKin(int household, int person)
        {
            int members = _pop.HouseholdMemberCount(household);
            int[] tmp = new int[members];
            int count = 0;
            for (int i = 0; i < members; i++)
            {
                int other = _pop.HouseholdMemberAt(household, i);
                if (_pop.IsAlive(other) && other != person) tmp[count++] = other;
            }
            int[] kin = new int[count];
            for (int i = 0; i < count; i++) kin[i] = tmp[i];
            return kin;
        }

        private void Return(int m, int day)
        {
            int site = _st.M[ExternalState.MSite][m];
            int si = site - 1;
            int route = _st.M[ExternalState.MRoute][m];
            int ri = route - 1;
            int purpose = _st.M[ExternalState.MPurpose][m];
            int result = _st.M[ExternalState.MResult][m];
            int score = _st.M[ExternalState.MScore][m];
            int leader = _st.M[ExternalState.MLeader][m];
            int home = _pop.HouseholdOf(leader);
            int crewN = _st.M[ExternalState.MCrewN][m];
            int launch = _st.M[ExternalState.MLaunchEv][m];

            int[] alive = AliveCrew(m);
            int loss = result == MissionResult.Failure ? 400 : (result == MissionResult.Retreat ? 150 : (result == MissionResult.Partial ? 100 : 0));
            int shown = alive.Length > EventLog.MaxParticipantsPerEvent ? EventLog.MaxParticipantsPerEvent : alive.Length;
            int[] participants = new int[shown];
            for (int i = 0; i < shown; i++) participants[i] = alive[i];
            int eventId = _records.RecordEvent(day, EventType.Expedition, home, participants, launch, score, _p.ArrivalEmotion, loss, alive);
            if (eventId == 0) _st.Dropped++;
            _st.M[ExternalState.MEvent][m] = eventId;

            // 疲劳
            int fatigue = result == MissionResult.Retreat ? _p.FatigueLoss / 2 : _p.FatigueLoss;
            if (fatigue > 0) for (int i = 0; i < alive.Length; i++) _pop.AddHealth(alive[i], -fatigue);

            // 受伤：子事件、健康、家户困境、后果
            for (int k = 0; k < crewN; k++)
            {
                int person = _st.M[ExternalState.MCrew0 + k][m];
                int sev = _st.M[ExternalState.MInj0 + k][m];
                if (sev <= 0 || !_pop.IsAlive(person)) continue;
                _health.Expose(person, HealthModel.Wound, sev);
                _pop.AddHealth(person, -_p.InjuryHealthLoss);
                int hh = _pop.HouseholdOf(person);
                int[] kin = AliveKin(hh, person);
                int[] witnesses = new int[kin.Length + 1];
                witnesses[0] = person;
                for (int i = 0; i < kin.Length; i++) witnesses[i + 1] = kin[i];
                int child = _records.RecordEvent(day, EventType.Expedition, hh, new int[] { person }, eventId, sev, _p.ArrivalEmotion, _p.InjuryHealthLoss, witnesses);
                if (child == 0) _st.Dropped++;
                if (_p.ExposureHardship > 0) _life.ApplyHardship(hh, _p.ExposureHardship);
                if (child > 0 && _life.Consequences.Add(child, ConsequenceKind.HealthLoss, sev, 0)) _records.SetEventChannels(child, Channel.People);
            }
            // 疾病暴露：按既有疾病规则演变
            int diseaseKind = _st.M[ExternalState.MDisKind][m];
            for (int k = 0; k < crewN; k++)
            {
                int person = _st.M[ExternalState.MCrew0 + k][m];
                int sev = _st.M[ExternalState.MDis0 + k][m];
                if (sev > 0 && _pop.IsAlive(person)) _health.Expose(person, diseaseKind, sev);
            }
            // 死亡：走既有的死亡通道
            for (int k = 0; k < crewN; k++)
            {
                int person = _st.M[ExternalState.MCrew0 + k][m];
                if (_st.M[ExternalState.MDeath0 + k][m] != 1 || !_pop.IsAlive(person)) continue;
                _life.ExternalDeath(person, day, eventId, 600);
                _needs.Resync();
            }

            ApplyOutputs(m, site, purpose, result, eventId, home, day);
            Observations(site, purpose, result, day, eventId);

            // 路线熟悉度与信息
            int gain = (result == MissionResult.Great || result == MissionResult.Success) ? _p.FamSuccess : (result == MissionResult.Partial ? _p.FamPartial : _p.FamFailure);
            _st.RouteFam[ri] = Math.Min(1000, _st.RouteFam[ri] + gain);
            _st.RouteKnown[ri] = 1;
            RevealNeighbor(m, site, result);

            // 站点统计与状态
            _st.SiteVisits[si]++;
            if (result == MissionResult.Great || result == MissionResult.Success) _st.SiteSuccesses[si]++;
            int state = _st.SiteState[si];
            if (state < ExternalSiteState.Visited) state = ExternalSiteState.Visited;
            if (_st.SiteSuccesses[si] >= _p.ExploredAfter && state < ExternalSiteState.Explored) state = ExternalSiteState.Explored;
            if (Richness(site) <= _p.ExhaustedPermille && _sPoolInit[si * ExternalState.Pools] > 0) state = ExternalSiteState.Exhausted;
            _st.SiteState[si] = state;

            // 技能与经验
            int sGain = result == MissionResult.Great ? _p.SkillGreat : (result == MissionResult.Success ? _p.SkillSuccess : (result == MissionResult.Partial ? _p.SkillPartial : _p.SkillFailure));
            int skill = purpose % _skills;
            for (int i = 0; i < alive.Length; i++)
                _pop.AddSkill(alive[i], skill, alive[i] == leader ? sGain : sGain / 2, _p.SkillLimit);
            _st.Exp[leader - 1]++;
            for (int k = 0; k < crewN; k++)
            {
                int person = _st.M[ExternalState.MCrew0 + k][m];
                _st.Rest[person - 1] = day + _p.RestDays;
                if (_st.AwayMission[person - 1] == m + 1) _st.AwayMission[person - 1] = 0;
            }
            _st.M[ExternalState.MState][m] = MissionState.Returned;
        }

        private void ApplyOutputs(int m, int site, int purpose, int result, int eventId, int home, int day)
        {
            int si = site - 1;
            for (int k = 0; k < ExternalState.Pools; k++)
            {
                int plan = _st.M[ExternalState.MPlan0 + k][m];
                int remaining = _st.SitePool[si * ExternalState.Pools + k];
                int amt = Math.Min(plan, remaining);
                if (amt <= 0) continue;
                long accepted = _res.Produce(_sPoolKind[si * ExternalState.Pools + k], amt, FlowCause.InGather);
                _st.SitePool[si * ExternalState.Pools + k] = remaining - (int)accepted;
                _st.M[ExternalState.MOut0 + k][m] = (int)accepted;
            }
            int seedPlan = _st.M[ExternalState.MPlanSeed][m];
            int seedRem = _st.SiteSeedRem[si];
            int seedAmt = Math.Min(seedPlan, seedRem);
            if (seedAmt > 0)
            {
                long accepted = _res.Produce(ResourceKind.Seed, seedAmt, FlowCause.InGather);
                _st.SiteSeedRem[si] = seedRem - (int)accepted;
                _st.M[ExternalState.MOutSeed][m] = (int)accepted;
                if (accepted > 0) CreateLot(site, eventId, day, (int)accepted, home);
            }
            if (_st.M[ExternalState.MPlanPractice][m] == 1 && _st.SitePractice[si] == 0)
            {
                int pid = CreatePractice(site, eventId, home, day, m + 1);
                if (pid > 0) { _st.SitePractice[si] = 1; _st.M[ExternalState.MOutPractice][m] = pid; }
            }
        }

        private void Observations(int site, int purpose, int result, int day, int eventId)
        {
            if (result == MissionResult.Failure || result == MissionResult.Retreat)
            {
                Weaken(site, SiteClaim.Condition, day, eventId);
                Weaken(site, SiteClaim.Richness, day, eventId);
                Observe(site, SiteClaim.Hazard, _p.QualityFailure, day, eventId);
                return;
            }
            int q = result == MissionResult.Great ? _p.QualityGreat : (result == MissionResult.Success ? _p.QualitySuccess : _p.QualityPartial);
            if (purpose == MissionPurpose.Investigate)
            {
                Observe(site, SiteClaim.Hazard, q, day, eventId);
                Observe(site, SiteClaim.Condition, q, day, eventId);
                Observe(site, SiteClaim.Richness, q, day, eventId);
                Observe(site, SiteClaim.Reason, q, day, eventId);
            }
            else if (purpose == MissionPurpose.StudyLand)
            {
                Observe(site, SiteClaim.Hazard, q, day, eventId);
                Observe(site, SiteClaim.Condition, q, day, eventId);
                Observe(site, SiteClaim.Richness, q, day, eventId);
            }
            else if (purpose == MissionPurpose.Collect)
            {
                Observe(site, SiteClaim.Richness, q, day, eventId);
                Observe(site, SiteClaim.Condition, q / 2, day, eventId);
            }
            else if (purpose == MissionPurpose.SeekSeeds)
            {
                Observe(site, SiteClaim.Richness, q / 2, day, eventId);
                Observe(site, SiteClaim.Condition, q / 2, day, eventId);
            }
            else
            {
                Observe(site, SiteClaim.Reason, q, day, eventId);
                Observe(site, SiteClaim.Condition, q / 2, day, eventId);
            }
        }

        /// <summary>成功会让相邻的遗址显露出来；失败也可能在路上瞥见一处（确定性）。已显露的站点之间的连接路线随之变为已知。</summary>
        private void RevealNeighbor(int m, int site, int result)
        {
            bool reveal = result == MissionResult.Great || result == MissionResult.Success || (result != MissionResult.Partial && H(StReveal, m + 1, 0, 1000) < 500);
            if (reveal)
            {
                for (int r = 0; r < _routeCount; r++)
                {
                    if (_rA[r] == 0) continue;
                    int other = _rA[r] == site ? _rB[r] : (_rB[r] == site ? _rA[r] : 0);
                    if (other == 0 || _st.SiteState[other - 1] != ExternalSiteState.Unknown) continue;
                    RevealSite(other);
                    _st.RouteKnown[other - 1] = 1;
                    break;
                }
            }
            for (int r = 0; r < _routeCount; r++)
            {
                if (_rA[r] == 0 || _st.RouteKnown[r] == 1) continue;
                if (_st.SiteState[_rA[r] - 1] != ExternalSiteState.Unknown && _st.SiteState[_rB[r] - 1] != ExternalSiteState.Unknown) _st.RouteKnown[r] = 1;
            }
        }

        // ===================================================================
        //  玩家层的出发前估计（只用玩家知道的信息）
        // ===================================================================

        /// <summary>
        /// 出发前的得分估计（玩家可知）：用玩家已知的站点状况（未知按 500）、当前熟悉度（路线风险按熟悉度从平均值向真值过渡）、
        /// 队员当前的健康与技能、领队经验、策略与当前天气；没有随机扰动与未知项。无效返回 -1。
        /// </summary>
        public int EstimateScore(int day, int site, int strategy, int[] crew)
        {
            if (!ValidSite(site) || _st.SiteState[site - 1] == ExternalSiteState.Unknown || !Strategy.IsValid(strategy) || crew == null || crew.Length < 1) return -1;
            int n = crew.Length;
            long healthSum = 0, skillSum = 0;
            for (int i = 0; i < n; i++)
            {
                if (crew[i] < 1 || crew[i] > _pop.BornCount || !_pop.IsAlive(crew[i])) return -1;
                healthSum += _pop.Health(crew[i]);
                long sk = 0;
                for (int k = 0; k < _skills; k++) sk += _pop.Skill(crew[i], k);
                skillSum += sk / _skills;
            }
            int si = site - 1;
            int ri = site - 1;
            int fam = _st.RouteFam[ri];
            int knownCond = _st.Known[si * SiteClaim.Count + SiteClaim.Condition];
            int cond = knownCond < 0 ? 500 : knownCond;
            int expC = Math.Min(_st.Exp[crew[0] - 1], _p.LeaderExpCap) * 1000 / _p.LeaderExpCap;
            DayWeather w = _climate.Weather(day);
            bool cold = w.Temperature01C < _p.ColdBelow01C;
            bool heavy = w.Rain01mm >= _p.HeavyRain01mm;
            bool flood = _records.OpenFlood > 0;
            int avgRisk = _p.RiskCap / 2;
            int riskEst = avgRisk + (int)((long)(_rRisk[ri] - avgRisk) * fam / 1000);
            long sum = _p.BaseScore + _p.WFamiliarity * fam / 1000 + _p.WHealth * ((int)(healthSum / n) - 500) / 1000 + _p.WSkill * ((int)(skillSum / n) - 300) / 1000
                + _p.WLeader * expC / 1000 + _p.WCondition * (cond - 500) / 1000 - ((cold ? _p.WinterPenalty : 0) + (heavy ? _p.RainPenalty : 0) + (flood ? _p.FloodPenalty : 0))
                + (strategy == Strategy.Conservative ? _p.ConsScore : (strategy == Strategy.Aggressive ? -_p.AggrScore : 0))
                + (_res.Stock(ResourceKind.Tools) >= _p.ToolsNeeded ? _p.ToolsBonus : 0)
                - (riskEst * (1000 - _p.FamRiskCut * fam / 1000) / 1000 / 2);
            return Clamp(sum, 0, 1000);
        }

        /// <summary>估计的不确定幅度：随机扰动、站点状况的不确定（按置信度）、路线不熟悉带来的风险不确定。</summary>
        public int EstimateUncertainty(int site, int crewHeadcount)
        {
            if (!ValidSite(site)) return -1;
            int si = site - 1;
            int condConf = _st.Conf[si * SiteClaim.Count + SiteClaim.Condition];
            int fam = _st.RouteFam[si];
            return _p.Noise + _p.WCondition * (1000 - condConf) / 2000 + _p.RiskCap * (1000 - fam) / 4000;
        }

        /// <summary>危险档（玩家可知）：0 低、1 中、2 高、3 很高。</summary>
        public static int DangerBand(int danger)
        {
            return danger < 300 ? 0 : (danger < 500 ? 1 : (danger < 700 ? 2 : 3));
        }

        // ===================================================================
        //  远征校验（存档）
        // ===================================================================

        private void ValidateMissions(ExternalState st, int events)
        {
            int[] owner = new int[_persons];
            for (int m = 0; m < st.MissionCount; m++)
            {
                int[][] f = st.M;
                int id = m + 1;
                int site = f[ExternalState.MSite][m];
                Check(site >= 1 && site <= _siteCount, "远征站点: " + id);
                Check(f[ExternalState.MRoute][m] == site, "远征路线: " + id);
                int state = f[ExternalState.MState][m];
                Check(state >= 0 && state < MissionState.Count, "远征状态: " + id);
                Check(Colony.Core.External.MissionPurpose.IsValid(f[ExternalState.MPurpose][m]) && Strategy.IsValid(f[ExternalState.MStrat][m]), "远征目的或策略: " + id);
                Check(f[ExternalState.MRetreat][m] >= 0 && f[ExternalState.MRetreat][m] <= 1000, "撤退阈值: " + id);
                int n = f[ExternalState.MCrewN][m];
                Check(n >= 1 && n <= ExternalState.MaxCrew, "队员数: " + id);
                Check(f[ExternalState.MLeader][m] == f[ExternalState.MCrew0][m], "领队不是第一名队员: " + id);
                for (int i = 0; i < ExternalState.MaxCrew; i++)
                {
                    int person = f[ExternalState.MCrew0 + i][m];
                    if (i >= n) { Check(person == 0, "队员空位不为零: " + id); continue; }
                    Check(person >= 1 && person <= _persons, "队员编号: " + id);
                    for (int j = 0; j < i; j++) Check(f[ExternalState.MCrew0 + j][m] != person, "队员重复: " + id);
                    if (state == MissionState.Prepared || state == MissionState.Away)
                    {
                        Check(owner[person - 1] == 0, "一个人同时属于两个远征: " + id);
                        owner[person - 1] = id;
                    }
                }
                Check(f[ExternalState.MIssue][m] >= 0 && f[ExternalState.MDepart][m] >= f[ExternalState.MIssue][m] && f[ExternalState.MExpect][m] >= f[ExternalState.MDepart][m], "远征日期: " + id);
                int result = f[ExternalState.MResult][m];
                Check(result >= MissionResult.None && result < MissionResult.Count, "远征结果: " + id);
                if (state == MissionState.Prepared || state == MissionState.Cancelled) Check(result == MissionResult.None && f[ExternalState.MReturn][m] == 0, "未出发的远征带有结果: " + id);
                else
                {
                    Check(result != MissionResult.None && f[ExternalState.MReturn][m] > f[ExternalState.MDepart][m], "已出发的远征缺少结果: " + id);
                    Check(f[ExternalState.MScore][m] >= 0 && f[ExternalState.MScore][m] <= 1000 && f[ExternalState.MDanger][m] == 1000 - f[ExternalState.MScore][m], "远征得分: " + id);
                }
                Check(f[ExternalState.MLaunchEv][m] >= 0 && f[ExternalState.MLaunchEv][m] <= events, "出发事件: " + id);
                Check(f[ExternalState.MEvent][m] >= 0 && f[ExternalState.MEvent][m] <= events, "归来事件: " + id);
                if (state != MissionState.Returned) Check(f[ExternalState.MEvent][m] == 0, "未归来的远征带有归来事件: " + id);
                long sum = 0;
                for (int i = 0; i < ExternalState.CompCount; i++) sum += f[ExternalState.MComp0 + i][m];
                if (state == MissionState.Away || state == MissionState.Returned) Check(Clamp(sum, 0, 1000) == f[ExternalState.MScore][m], "得分分量之和与得分不一致: " + id);
                for (int k = 0; k < ExternalState.Pools; k++)
                {
                    Check(f[ExternalState.MPlan0 + k][m] >= 0 && f[ExternalState.MOut0 + k][m] >= 0 && f[ExternalState.MOut0 + k][m] <= f[ExternalState.MPlan0 + k][m], "资源产出: " + id);
                    if (state != MissionState.Returned) Check(f[ExternalState.MOut0 + k][m] == 0, "未归来的远征带有产出: " + id);
                }
                Check(f[ExternalState.MPlanSeed][m] >= 0 && f[ExternalState.MOutSeed][m] >= 0 && f[ExternalState.MOutSeed][m] <= f[ExternalState.MPlanSeed][m], "种子产出: " + id);
                Check(f[ExternalState.MPlanPractice][m] == 0 || f[ExternalState.MPlanPractice][m] == 1, "做法计划: " + id);
                Check(f[ExternalState.MOutPractice][m] >= 0 && f[ExternalState.MOutPractice][m] <= st.PracticeCount, "做法产出: " + id);
                Check(f[ExternalState.MDisKind][m] >= 0 && f[ExternalState.MDisKind][m] < HealthParams.DiseaseCount, "疾病种类: " + id);
                for (int k = 0; k < ExternalState.MaxCrew; k++)
                {
                    Check(f[ExternalState.MInj0 + k][m] >= 0 && f[ExternalState.MInj0 + k][m] <= 900 && f[ExternalState.MDis0 + k][m] >= 0 && f[ExternalState.MDis0 + k][m] <= HealthParams.MaxSeverity, "伤病值: " + id);
                    Check(f[ExternalState.MDeath0 + k][m] == 0 || f[ExternalState.MDeath0 + k][m] == 1, "死亡标志: " + id);
                    if (f[ExternalState.MDeath0 + k][m] == 1) Check(k < n && (f[ExternalState.MGate][m] & 11) == 11, "死亡标志缺少完整的严重条件: " + id);
                }
            }
            for (int p = 0; p < _persons; p++)
            {
                int a = st.AwayMission[p];
                Check(a >= 0 && a <= st.MissionCount, "人所属远征编号");
                if (a > 0) Check(owner[p] == a, "人所属远征与远征队员表不一致");
                else Check(owner[p] == 0, "远征队员未登记所属远征");
                Check(st.Exp[p] >= 0 && st.Rest[p] >= 0, "经验或休整日");
            }
        }
    }
}
