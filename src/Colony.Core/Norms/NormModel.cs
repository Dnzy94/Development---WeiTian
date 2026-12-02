using System;
using System.IO;
using Colony.Core.Health;
using Colony.Core.Kernel;
using Colony.Core.Lifecycle;
using Colony.Core.Population;
using Colony.Core.Records;
using Colony.Core.Spatial;
using Colony.Core.Workforce;
using Colony.Core.World;

namespace Colony.Core.Norms
{
    /// <summary>
    /// 规范、代际记忆与调查。
    /// 规范是从"家户故事"（记忆汇总出来的）按事件类型确定性推出来的本地状态：证据 → 目标强度 → 强度逐日靠近目标 → 候选/生效/减弱/过时。
    /// 居民按自己的版本（强度 + 家户处境带来的偏移）行动，不按真相；玩家只知道自己调查过的快照；真相只在 Oracle。
    /// 玩家只能改规范（接受、修订、暂停、拒绝）并承担社会成本，不能改写居民的记忆与家户故事。
    /// </summary>
    public sealed class NormModel
    {
        public const int MaxNorms = 128;
        public const int MaxHistory = 4096;
        public const int MaxEvidence = 1024;
        public const int MaxTransmissions = 8192;
        public const int SourceSlots = 4;
        public const int Days = 360;

        // 每条规范的字段下标
        private const int FType = 0, FScope = 1, FOwner = 2, FCtx = 3, FOrigin = 4, FSrcCount = 5, FLatest = 6, FStrength = 7, FStatus = 8, FStance = 9,
            FCreated = 10, FLastSupport = 11, FLastChange = 12, FSupports = 13, FContra = 14, FNoticed = 15, FKnownStrength = 16, FKnownDay = 17,
            FPlayerConf = 18, FKnownTruth = 19, FKnownResident = 20, FInvCount = 21, FCostPaid = 22, FRevisions = 23, FSeason = 24, FEvidence = 25,
            FTarget = 26, FRevised = 27, FieldCount = 28;
        // 历史条目：规范、日、种类、a、b、强度
        private const int HNorm = 0, HDay = 1, HKind = 2, HA = 3, HB = 4, HStrength = 5, HFields = 6;
        // 调查证据：规范、方式、日、测得值、居民版本、结果、置信度、新规范
        private const int EvNorm = 0, EvMethod = 1, EvDay = 2, EvValue = 3, EvResident = 4, EvOutcome = 5, EvConf = 6, EvNew = 7, EvFields = 8;
        // 传承：人、事件、持有者、代数、日、置信度、偏移方向
        private const int TPerson = 0, TEvent = 1, THolder = 2, TDepth = 3, TDay = 4, TConf = 5, TDir = 6, TFields = 7;

        private readonly NormParams _p;
        private readonly RecordsParams _rp;
        private readonly PopulationModel _pop;
        private readonly HealthModel _health;
        private readonly RecordsModel _records;
        private readonly LifecycleModel _life;
        private readonly SpatialModel _spatial;
        private readonly WaterModel _water;
        private readonly int _persons;
        private int _households { get { return _pop.HouseholdCount; } } // K4：家户上限以人口为准（家户只增不删）

        private int[][] _n = NewFields(FieldCount, MaxNorms);
        private int[] _src = new int[MaxNorms * SourceSlots];
        private int _count;
        private int[][] _h = NewFields(HFields, MaxHistory);
        private int _hCount;
        private int[][] _ev = NewFields(EvFields, MaxEvidence);
        private int _evCount;
        private int[][] _t = NewFields(TFields, MaxTransmissions);
        private int _tCount;
        private int[] _inherited;

        private int _processedDays;
        private int _scanned;
        private int _rejected;
        private int _droppedNorms;
        private int _droppedLog;
        private int _dryDays;
        private int _investDay;
        private int _investToday;
        private int _day;
        private int _dayOfYear;
        private long _costTotal;
        private int _inheritedMemories;

        private static int[][] NewFields(int fields, int length)
        {
            int[][] a = new int[fields][];
            for (int i = 0; i < fields; i++) a[i] = new int[length];
            return a;
        }

        public NormModel(NormParams parameters, RecordsParams recordsParams, PopulationModel population, HealthModel health, RecordsModel records,
            LifecycleModel lifecycle, SpatialModel spatial, WaterModel water)
        {
            if (parameters == null) throw new ArgumentNullException("parameters");
            if (recordsParams == null) throw new ArgumentNullException("recordsParams");
            if (population == null) throw new ArgumentNullException("population");
            if (health == null) throw new ArgumentNullException("health");
            if (records == null) throw new ArgumentNullException("records");
            if (lifecycle == null) throw new ArgumentNullException("lifecycle");
            if (spatial == null) throw new ArgumentNullException("spatial");
            if (water == null) throw new ArgumentNullException("water");
            parameters.Validate();
            _p = parameters;
            _rp = recordsParams;
            _pop = population;
            _health = health;
            _records = records;
            _life = lifecycle;
            _spatial = spatial;
            _water = water;
            _persons = population.PersonCount;
            _inherited = new int[_persons];
            _scanned = records.Log.Count;
        }

        public NormParams Parameters { get { return _p; } }
        public int Count { get { return _count; } }
        public int ProcessedDays { get { return _processedDays; } }
        public int Rejected { get { return _rejected; } }
        public int DroppedNorms { get { return _droppedNorms; } }
        public int DroppedLog { get { return _droppedLog; } }
        public int DryDays { get { return _dryDays; } }
        public long CostTotal { get { return _costTotal; } }
        public int InheritedMemories { get { return _inheritedMemories; } }
        public int HistoryCount { get { return _hCount; } }
        public int EvidenceCount { get { return _evCount; } }
        public int TransmissionCount { get { return _tCount; } }
        public int CurrentDay { get { return _day; } }

        // ---------- 读取 ----------

        private int I(int normId)
        {
            if (normId < 1 || normId > _count) throw new ArgumentOutOfRangeException("normId");
            return normId - 1;
        }

        public bool Exists(int normId) { return normId >= 1 && normId <= _count; }
        public int TypeOf(int normId) { return _n[FType][I(normId)]; }
        public int ScopeOf(int normId) { return _n[FScope][I(normId)]; }
        public int OwnerOf(int normId) { return _n[FOwner][I(normId)]; }
        public int ContextOf(int normId) { return _n[FCtx][I(normId)]; }
        public int OriginOf(int normId) { return _n[FOrigin][I(normId)]; }
        public int SourceCount(int normId) { return _n[FSrcCount][I(normId)]; }
        public int StrengthOf(int normId) { return _n[FStrength][I(normId)]; }
        public int StatusOf(int normId) { return _n[FStatus][I(normId)]; }
        public int StanceOf(int normId) { return _n[FStance][I(normId)]; }
        public int CreatedDay(int normId) { return _n[FCreated][I(normId)]; }
        public int LastSupportDay(int normId) { return _n[FLastSupport][I(normId)]; }
        public int LastChangeDay(int normId) { return _n[FLastChange][I(normId)]; }
        public int SupportsOf(int normId) { return _n[FSupports][I(normId)]; }
        public int ContradictionsOf(int normId) { return _n[FContra][I(normId)]; }
        public bool Noticed(int normId) { return _n[FNoticed][I(normId)] == 1; }
        public int KnownStrength(int normId) { return _n[FKnownStrength][I(normId)]; }
        public int KnownDay(int normId) { return _n[FKnownDay][I(normId)]; }
        public int PlayerConfidence(int normId) { return _n[FPlayerConf][I(normId)]; }
        public int KnownTruth(int normId) { return _n[FKnownTruth][I(normId)]; }
        public int KnownResident(int normId) { return _n[FKnownResident][I(normId)]; }
        public int InvestigationCount(int normId) { return _n[FInvCount][I(normId)]; }
        public int CostPaid(int normId) { return _n[FCostPaid][I(normId)]; }
        public int Revisions(int normId) { return _n[FRevisions][I(normId)]; }
        public int SeasonDay(int normId) { return _n[FSeason][I(normId)]; }
        public int EvidenceOf(int normId) { return _n[FEvidence][I(normId)]; }
        public int TargetOf(int normId) { return _n[FTarget][I(normId)]; }

        /// <summary>规范的第 position 个来源事件：0 是起源，之后是最近的几个。</summary>
        public int SourceAt(int normId, int position)
        {
            int i = I(normId);
            int shown = _n[FSrcCount][i] < SourceSlots ? _n[FSrcCount][i] : SourceSlots;
            if (position < 0 || position >= shown) throw new ArgumentOutOfRangeException("position");
            return _src[i * SourceSlots + position];
        }

        public int FindNorm(int scope, int owner, int type, int context)
        {
            for (int i = 0; i < _count; i++)
            {
                if (_n[FScope][i] == scope && _n[FOwner][i] == owner && _n[FType][i] == type && _n[FCtx][i] == context) return i + 1;
            }
            return 0;
        }

        public bool InEffect(int normId)
        {
            int i = I(normId);
            int status = _n[FStatus][i];
            int stance = _n[FStance][i];
            return (status == NormStatus.Active || status == NormStatus.Weakened) && stance != NormStance.Suspended && stance != NormStance.Rejected;
        }

        // 历史、证据、传承日志
        public int HistoryNorm(int i) { CheckH(i); return _h[HNorm][i]; }
        public int HistoryDay(int i) { CheckH(i); return _h[HDay][i]; }
        public int HistoryKind(int i) { CheckH(i); return _h[HKind][i]; }
        public int HistoryA(int i) { CheckH(i); return _h[HA][i]; }
        public int HistoryB(int i) { CheckH(i); return _h[HB][i]; }
        public int HistoryStrength(int i) { CheckH(i); return _h[HStrength][i]; }
        private void CheckH(int i) { if (i < 0 || i >= _hCount) throw new ArgumentOutOfRangeException("i"); }

        public int EvidenceNorm(int i) { CheckE(i); return _ev[EvNorm][i]; }
        public int EvidenceMethod(int i) { CheckE(i); return _ev[EvMethod][i]; }
        public int EvidenceDay(int i) { CheckE(i); return _ev[EvDay][i]; }
        public int EvidenceValue(int i) { CheckE(i); return _ev[EvValue][i]; }
        public int EvidenceResident(int i) { CheckE(i); return _ev[EvResident][i]; }
        public int EvidenceOutcome(int i) { CheckE(i); return _ev[EvOutcome][i]; }
        public int EvidenceConfidence(int i) { CheckE(i); return _ev[EvConf][i]; }
        public int EvidenceNewNorm(int i) { CheckE(i); return _ev[EvNew][i]; }
        private void CheckE(int i) { if (i < 0 || i >= _evCount) throw new ArgumentOutOfRangeException("i"); }

        public int TransPerson(int i) { CheckT(i); return _t[TPerson][i]; }
        public int TransEvent(int i) { CheckT(i); return _t[TEvent][i]; }
        public int TransHolder(int i) { CheckT(i); return _t[THolder][i]; }
        public int TransDepth(int i) { CheckT(i); return _t[TDepth][i]; }
        public int TransDay(int i) { CheckT(i); return _t[TDay][i]; }
        public int TransConfidence(int i) { CheckT(i); return _t[TConf][i]; }
        public int TransDirection(int i) { CheckT(i); return _t[TDir][i]; }
        private void CheckT(int i) { if (i < 0 || i >= _tCount) throw new ArgumentOutOfRangeException("i"); }

        public bool HasInherited(int person)
        {
            if (person < 1 || person > _persons) throw new ArgumentOutOfRangeException("person");
            return _inherited[person - 1] == 1;
        }

        // ---------- 居民的版本、真相、背景方向 ----------

        /// <summary>家户处境决定的偏移方向：受创（困境高或有丧亲）为 +1（夸大），安稳（困境低、没丧亲、没被洪水波及）为 -1（淡化），其余 0。</summary>
        public int ContextDirection(int household)
        {
            int hard = _life.Hardship(household);
            if (_life.BereavedOf(household) >= 1 || hard >= _p.HardshipHigh) return 1;
            if (hard < _p.HardshipLow && _life.FloodHitsOf(household) == 0) return -1;
            return 0;
        }

        /// <summary>居民的版本（0 到 1000）：规范强度加上家户处境带来的偏移。社区规范没有偏移。</summary>
        public int ResidentVersion(int normId)
        {
            int i = I(normId);
            int v = _n[FStrength][i];
            if (_n[FOwner][i] > 0) v += ContextDirection(_n[FOwner][i]) * _p.Distortion;
            return v < 0 ? 0 : (v > 1000 ? 1000 : v);
        }

        /// <summary>现实里的危险程度（0 到 1000），随规范类型而定。只有 Oracle 与环境证据调查能看到。</summary>
        public int Truth(int normId)
        {
            int i = I(normId);
            int type = _n[FType][i];
            int owner = _n[FOwner][i];
            int ctx = _n[FCtx][i];
            int wet = _water.WetCells;
            if (type == NormType.Avoidance)
            {
                if (ctx >= 1)
                {
                    int alive = _life.AliveCountOf(ctx);
                    return alive > 0 ? Clamp1000((long)_health.HouseholdSick(ctx) * 1000 / alive) : 0;
                }
                int home = _spatial.HomeCell(owner > 0 ? owner : 1);
                if (home == SpatialModel.NoHome) return 0; // K4：没有住宅的家户没有地块证据
                int depth = _water.DepthMm(home);
                if (depth > 0) return 800;
                int damage = _life.LandDamage(home) / 4;
                return damage > 250 ? 250 : damage;
            }
            if (type == NormType.Safety)
            {
                int alive = _pop.AliveCount;
                return alive > 0 ? Clamp1000((long)_health.SickCount * 1000 / alive) : 0;
            }
            if (type == NormType.Storage)
            {
                if (owner > 0) return Clamp1000(_life.Hardship(owner));
                long sum = 0;
                for (int h = 1; h <= _households; h++) sum += _life.Hardship(h);
                return Clamp1000(sum / _households);
            }
            if (type == NormType.Seasonal) return wet > 0 ? 600 : 0;
            // 工作与教育：家户成员最强技能的平均水平越低，越需要
            long best = 0;
            int people = 0;
            for (int h = owner > 0 ? owner : 1; h <= (owner > 0 ? owner : _households); h++)
            {
                for (int m = 0; m < _pop.HouseholdMemberCount(h); m++)
                {
                    int id = _pop.HouseholdMemberAt(h, m);
                    if (!_pop.IsAlive(id)) continue;
                    int top = 0;
                    for (int k = 0; k < _pop.SkillCount; k++) { if (_pop.Skill(id, k) > top) top = _pop.Skill(id, k); }
                    best += top;
                    people++;
                }
            }
            return people == 0 ? 0 : Clamp1000(1000 - best / people);
        }

        private static int Clamp1000(long v) { return v < 0 ? 0 : (v > 1000 ? 1000 : (int)v); }

        // ---------- 对居民选择的影响（唯一的行为钩子：劳动力岗位效用） ----------

        /// <summary>居民按规范调整某岗位的效用（正为偏好，负为回避）。只计生效且没被暂停的规范；社区规范只补家户自己没有的同一条。</summary>
        public long JobAdjust(int person, int job)
        {
            if (person < 1 || person > _persons || !_pop.IsAlive(person)) return 0;
            int house = _pop.HouseholdOf(person);
            long total = 0;
            for (int i = 0; i < _count; i++)
            {
                int status = _n[FStatus][i];
                if (status != NormStatus.Active && status != NormStatus.Weakened) continue;
                int stance = _n[FStance][i];
                if (stance == NormStance.Suspended || stance == NormStance.Rejected) continue;
                bool applies;
                if (_n[FScope][i] == NormScope.Household) applies = _n[FOwner][i] == house;
                else applies = FindNorm(NormScope.Household, house, _n[FType][i], _n[FCtx][i]) == 0;
                if (!applies) continue;
                long weight = JobWeight(i, person, job);
                if (weight == 0) continue;
                long strength = _n[FStrength][i];
                if (status == NormStatus.Weakened) strength = strength * _p.WeakenedEffect / 1000;
                total += weight * strength / 1000;
            }
            return total;
        }

        private long JobWeight(int i, int person, int job)
        {
            int type = _n[FType][i];
            if (type == NormType.Avoidance) return (_n[FCtx][i] == 0 && job == Job.Farming) ? -(long)_p.EffectAvoidFarming : 0;
            if (type == NormType.Safety) return (job == Job.Mining || job == Job.Forestry) ? -(long)_p.EffectSafety : 0;
            if (type == NormType.Storage) return job == Job.Cooking ? (long)_p.EffectStorage : 0;
            if (type == NormType.Seasonal)
            {
                if (job != Job.Forestry) return 0;
                int ahead = (_n[FSeason][i] - _dayOfYear + Days) % Days;
                return ahead <= _p.SeasonWindow ? (long)_p.EffectSeasonal : 0;
            }
            // 工作与教育：本人最擅长的岗位（并列取编号小的）
            int bestJob = 1;
            int bestSkill = -1;
            for (int j = 1; j <= Job.Count && j <= _pop.SkillCount; j++)
            {
                int s = _pop.Skill(person, j - 1);
                if (s > bestSkill) { bestSkill = s; bestJob = j; }
            }
            return job == bestJob ? (long)_p.EffectWork : 0;
        }

        // ---------- 每日推进 ----------

        /// <summary>每天一次：记录系统与生命周期系统当天结算之后调用。day 是全局日。</summary>
        public void StepDay(int day)
        {
            _day = day;
            _dayOfYear = ((day % Days) + Days) % Days;
            if (_water.WetCells == 0) { if (_dryDays < int.MaxValue) _dryDays++; } else _dryDays = 0;
            if (_investDay != day) { _investDay = day; _investToday = 0; }
            InheritNewAdults(day);
            CollectEvidence(day);
            UpdateHouseholdNorms(day);
            UpdateCommunityNorms(day);
            _processedDays++;
        }

        // ---------- 代际记忆：成年时继承家户故事 ----------

        private void InheritNewAdults(int day)
        {
            EventLog log = _records.Log;
            int end = log.Count;
            for (int e = _scanned + 1; e <= end; e++)
            {
                if (log.TypeOf(e) != EventType.AgeTransition || log.SeverityOf(e) != 300 || log.ParticipantCount(e) < 1) continue;
                int person = log.ParticipantAt(e, 0);
                if (person < 1 || person > _persons || !_pop.IsAlive(person) || _inherited[person - 1] == 1) continue;
                _inherited[person - 1] = 1;
                Inherit(person, day);
            }
            _scanned = end;
        }

        private void Inherit(int person, int day)
        {
            int house = _pop.HouseholdOf(person);
            HouseholdStories stories = _records.Stories;
            MemoryModel memory = _records.Memory;
            int dir = ContextDirection(house);
            int stories_n = stories.Count(house);
            bool[] taken = new bool[stories_n];
            for (int round = 0; round < _p.InheritMax; round++)
            {
                int best = -1;
                for (int s = 0; s < stories_n; s++)
                {
                    if (taken[s]) continue;
                    int e = stories.EventAt(house, s);
                    if (stories.WeightAt(house, s) < _p.InheritMinWeight || memory.Find(person, e) >= 0) continue;
                    if (best < 0 || stories.WeightAt(house, s) > stories.WeightAt(house, best)) best = s;
                }
                if (best < 0) return;
                taken[best] = true;
                int eventId = stories.EventAt(house, best);

                // 持有者：同家户其他在世成员里置信度最高的（并列取编号小的）
                int holder = 0;
                int holderConf = -1;
                int holderEmotion = 0;
                int holderLoss = 0;
                for (int m = 0; m < _pop.HouseholdMemberCount(house); m++)
                {
                    int other = _pop.HouseholdMemberAt(house, m);
                    if (other == person || !_pop.IsAlive(other)) continue;
                    int at = memory.Find(other, eventId);
                    if (at < 0) continue;
                    if (memory.ConfidenceAt(other, at) > holderConf)
                    {
                        holder = other;
                        holderConf = memory.ConfidenceAt(other, at);
                        holderEmotion = memory.EmotionAt(other, at);
                        holderLoss = memory.LossAt(other, at);
                    }
                }
                int depth = 1;
                if (holder == 0)
                {
                    holderConf = _rp.TraditionConfMin;
                    int type = _records.Log.TypeOf(eventId);
                    holderEmotion = type < RecordsParams.EventTypeCount ? _rp.EmotionPermille[type] : 300;
                    holderLoss = stories.WeightAt(house, best);
                }
                else depth = DepthOf(holder, eventId) + 1;

                int conf = holderConf * _p.InheritConf / 1000;
                int emotion = holderEmotion * _p.InheritEmotion / 1000;
                int loss = holderLoss * _p.InheritLoss / 1000;
                emotion = Clamp1000((long)emotion * (1000 + dir * _p.Distortion / 2) / 1000);
                loss = Clamp1000((long)loss * (1000 + dir * _p.Distortion) / 1000);
                int location = _records.Log.LocationOf(eventId);
                int result = memory.Insert(person, eventId, MemorySource.Tradition, conf, emotion, loss, location);
                if (result == MemoryModel.Rejected || result == MemoryModel.Unchanged) continue;
                stories.Record(house, eventId, MemorySource.Tradition, MemoryModel.Salience(emotion, loss), person);
                _inheritedMemories++;
                if (_tCount >= MaxTransmissions) { _droppedLog++; continue; }
                _t[TPerson][_tCount] = person;
                _t[TEvent][_tCount] = eventId;
                _t[THolder][_tCount] = holder;
                _t[TDepth][_tCount] = depth;
                _t[TDay][_tCount] = day;
                _t[TConf][_tCount] = conf;
                _t[TDir][_tCount] = dir;
                _tCount++;
            }
        }

        private int DepthOf(int holder, int eventId)
        {
            for (int i = _tCount - 1; i >= 0; i--)
            {
                if (_t[TPerson][i] == holder && _t[TEvent][i] == eventId) return _t[TDepth][i];
            }
            return 0;
        }

        // ---------- 证据：从家户故事推出 ----------

        private bool Classify(int eventId, int household, out int type, out int ctx, out int exposure)
        {
            type = 0;
            ctx = 0;
            exposure = 1000;
            EventLog log = _records.Log;
            int t = log.TypeOf(eventId);
            if (t == EventType.Flood)
            {
                type = NormType.Avoidance;
                exposure = _life.FloodHitsOf(household) > 0 ? 1000 : _p.UnexposedShare;
                return true;
            }
            if (t == EventType.IllnessOnset)
            {
                int site = log.LocationOf(eventId);
                if (site == household) { type = NormType.Safety; ctx = 0; }
                else if (site >= 1) { type = NormType.Avoidance; ctx = site; }
                else return false;
                return true;
            }
            if (t == EventType.Outbreak) { type = NormType.Safety; ctx = 1; return true; }
            if (t == EventType.SkillGrowth) { type = NormType.Work; return true; }
            if (t == EventType.Death)
            {
                if (log.ParticipantCount(eventId) < 1) return false;
                int person = log.ParticipantAt(eventId, 0);
                if (_life.CauseCount(person) < 1) return false;
                int cause = _life.CauseAt(person, 0);
                if (cause == Cause.Age) return false;
                if (cause == Cause.Flood) { type = NormType.Avoidance; ctx = 0; return true; }
                ctx = 10 + cause;
                type = cause == Cause.Malnutrition ? NormType.Storage : (cause == Cause.Cold ? NormType.Seasonal : NormType.Safety);
                return true;
            }
            return false;
        }

        private void CollectEvidence(int day)
        {
            HouseholdStories stories = _records.Stories;
            EventLog log = _records.Log;
            for (int i = 0; i < _count; i++)
            {
                if (_n[FScope][i] != NormScope.Household) continue;
                _n[FEvidence][i] = 0;
                _n[FSupports][i] = 0;
            }
            int cap = stories.Cap;
            int[] kType = new int[cap];
            int[] kCtx = new int[cap];
            int[] kEvidence = new int[cap];
            int[] kSupports = new int[cap];
            int[] kLastDay = new int[cap];
            int[] kLastEvent = new int[cap];
            int[] kFirstEvent = new int[cap];
            for (int house = 1; house <= _households; house++)
            {
                int keys = 0;
                int n = stories.Count(house);
                for (int s = 0; s < n; s++)
                {
                    int e = stories.EventAt(house, s);
                    int type;
                    int ctx;
                    int exposure;
                    if (!Classify(e, house, out type, out ctx, out exposure)) continue;
                    int fh = stories.FirsthandAt(house, s);
                    int hd = stories.HeardAt(house, s);
                    int tr = stories.TraditionAt(house, s);
                    int sources = fh + hd + tr;
                    if (sources < 1) continue;
                    long mix = ((long)fh * 1000 + (long)hd * _p.HeardShare + (long)tr * _p.TraditionShare) / sources;
                    long evidence = (long)stories.WeightAt(house, s) * mix / 1000 * exposure / 1000;
                    int k = 0;
                    while (k < keys && !(kType[k] == type && kCtx[k] == ctx)) k++;
                    if (k == keys)
                    {
                        keys++;
                        kType[k] = type; kCtx[k] = ctx; kEvidence[k] = 0; kSupports[k] = 0; kLastDay[k] = 0; kLastEvent[k] = 0; kFirstEvent[k] = e;
                    }
                    kEvidence[k] += evidence > _p.EvidenceCap ? _p.EvidenceCap : (int)evidence;
                    if (kEvidence[k] > _p.EvidenceCap) kEvidence[k] = _p.EvidenceCap;
                    kSupports[k]++;
                    int d = log.DayOf(e);
                    if (d >= kLastDay[k]) { kLastDay[k] = d; kLastEvent[k] = e; }
                    if (e < kFirstEvent[k]) kFirstEvent[k] = e;
                }
                for (int k = 0; k < keys; k++)
                {
                    int target = Clamp1000((long)kEvidence[k] * _p.EvidenceGain / 1000);
                    int idx = FindNorm(NormScope.Household, house, kType[k], kCtx[k]) - 1;
                    if (idx < 0)
                    {
                        if (target < _p.CandidateThreshold) continue;
                        idx = Create(NormType.Avoidance + kType[k], NormScope.Household, house, kCtx[k], kFirstEvent[k], day, _p.CandidateThreshold);
                        if (idx < 0) continue;
                    }
                    _n[FEvidence][idx] = kEvidence[k];
                    _n[FSupports][idx] = kSupports[k];
                    if (kLastDay[k] > _n[FLastSupport][idx]) _n[FLastSupport][idx] = kLastDay[k];
                    if (kLastEvent[k] > _n[FLatest][idx])
                    {
                        _n[FLatest][idx] = kLastEvent[k];
                        AddSource(idx, kLastEvent[k]);
                    }
                }
            }
        }

        /// <summary>
        /// S9：外部做法进入规范层。在家户 household 创建一条候选规范（已被玩家注意到，可以接受或拒绝）；
        /// 已有同类同背景的家户规范则返回它的编号。来源事件是远征事件。之后完全按既有规范动力学演变（没有证据支撑就会衰减）。
        /// 返回规范编号；没有位置返回 0。internal：只有 Core 里的系统可以调用。
        /// </summary>
        internal int ProposeExternal(int household, int type, int context, int originEvent, int day, int strength)
        {
            if (household < 1 || household > _households || !NormType.IsValid(type) || context < 0) return 0;
            if (originEvent < 1 || originEvent > _records.Log.Count || strength < 0 || strength > 1000) return 0;
            int existing = FindNorm(NormScope.Household, household, type, context);
            if (existing > 0) return existing;
            int i = Create(type, NormScope.Household, household, context, originEvent, day, strength);
            if (i < 0) return 0;
            Snapshot(i, day);
            return i + 1;
        }

        private void AddSource(int i, int eventId)
        {
            int count = _n[FSrcCount][i];
            if (count == 0) _src[i * SourceSlots] = eventId;
            else _src[i * SourceSlots + 1 + (count - 1) % (SourceSlots - 1)] = eventId;
            _n[FSrcCount][i] = count + 1;
        }

        /// <summary>创建规范，返回下标（满了返回 -1 并计数）。起源事件保存为第 0 个来源。</summary>
        private int Create(int type, int scope, int owner, int ctx, int origin, int day, int strength)
        {
            if (_count >= MaxNorms) { _droppedNorms++; return -1; }
            int i = _count++;
            for (int f = 0; f < FieldCount; f++) _n[f][i] = 0;
            _n[FType][i] = type;
            _n[FScope][i] = scope;
            _n[FOwner][i] = owner;
            _n[FCtx][i] = ctx;
            _n[FOrigin][i] = origin;
            _n[FStrength][i] = strength;
            _n[FStatus][i] = NormStatus.Candidate;
            _n[FCreated][i] = day;
            _n[FLastChange][i] = day;
            _n[FLastSupport][i] = _records.Log.DayOf(origin);
            _n[FLatest][i] = origin;
            _n[FKnownTruth][i] = -1;
            _n[FKnownResident][i] = -1;
            _n[FSeason][i] = ((_records.Log.DayOf(origin) % Days) + Days) % Days;
            AddSource(i, origin);
            Log(i + 1, NormHistoryKind.Created, type, scope, strength, day);
            return i;
        }

        private void Log(int normId, int kind, int a, int b, int strength, int day)
        {
            if (_hCount >= MaxHistory) { _droppedLog++; return; }
            _h[HNorm][_hCount] = normId;
            _h[HDay][_hCount] = day;
            _h[HKind][_hCount] = kind;
            _h[HA][_hCount] = a;
            _h[HB][_hCount] = b;
            _h[HStrength][_hCount] = strength;
            _hCount++;
        }

        private void SetStatus(int i, int to, int day, int kind)
        {
            int from = _n[FStatus][i];
            if (from == to) return;
            _n[FStatus][i] = to;
            _n[FLastChange][i] = day;
            Log(i + 1, kind, from, to, _n[FStrength][i], day);
            if (to == NormStatus.Active) Snapshot(i, day);
        }

        private void Snapshot(int i, int day)
        {
            _n[FNoticed][i] = 1;
            _n[FKnownStrength][i] = _n[FStrength][i];
            _n[FKnownDay][i] = day;
        }

        private static bool FloodRelated(int type, int ctx)
        {
            return (type == NormType.Avoidance && ctx == 0) || type == NormType.Seasonal;
        }

        private void UpdateHouseholdNorms(int day)
        {
            for (int i = 0; i < _count; i++)
            {
                if (_n[FScope][i] != NormScope.Household) continue;
                _n[FTarget][i] = Clamp1000((long)_n[FEvidence][i] * _p.EvidenceGain / 1000);
                Advance(i, day);
            }
        }

        private void UpdateCommunityNorms(int day)
        {
            int existing = _count;
            // 同一条（类型 + 背景）在足够多家户里生效，形成社区规范；不再满足的社区规范目标降为 0
            for (int i = 0; i < existing; i++)
            {
                if (_n[FScope][i] != NormScope.Community) continue;
                _n[FTarget][i] = 0;
            }
            bool[] done = new bool[existing];
            for (int i = 0; i < existing; i++)
            {
                if (done[i] || _n[FScope][i] != NormScope.Household) continue;
                int members = 0;
                long sum = 0;
                int lastSupport = 0;
                int first = -1;
                for (int j = i; j < existing; j++)
                {
                    if (_n[FScope][j] != NormScope.Household || _n[FType][j] != _n[FType][i] || _n[FCtx][j] != _n[FCtx][i]) continue;
                    done[j] = true;
                    if (_n[FStatus][j] != NormStatus.Active && _n[FStatus][j] != NormStatus.Weakened) continue;
                    members++;
                    sum += _n[FStrength][j];
                    if (_n[FLastSupport][j] > lastSupport) lastSupport = _n[FLastSupport][j];
                    if (first < 0) first = j;
                }
                if (members < _p.CommunityMin) continue;
                int avg = (int)(sum / members);
                int c = FindNorm(NormScope.Community, 0, _n[FType][i], _n[FCtx][i]) - 1;
                if (c < 0)
                {
                    if (avg < _p.CandidateThreshold) continue;
                    c = Create(_n[FType][i], NormScope.Community, 0, _n[FCtx][i], _n[FOrigin][first], day, _p.CandidateThreshold);
                    if (c < 0) continue;
                }
                _n[FTarget][c] = avg;
                _n[FEvidence][c] = (int)(sum > _p.EvidenceCap ? _p.EvidenceCap : sum);
                _n[FSupports][c] = members;
                if (lastSupport > _n[FLastSupport][c]) _n[FLastSupport][c] = lastSupport;
            }
            for (int i = 0; i < _count; i++)
            {
                if (_n[FScope][i] == NormScope.Community) Advance(i, day);
            }
        }

        /// <summary>一条规范往目标靠近一天，并按强度与立场更新状态。</summary>
        private void Advance(int i, int day)
        {
            int type = _n[FType][i];
            int ctx = _n[FCtx][i];
            int stance = _n[FStance][i];
            int strength = _n[FStrength][i];
            long quiet = _n[FLastSupport][i] > 0 ? day - _n[FLastSupport][i] : 0;
            if (quiet < 0) quiet = 0;
            long contradictions = quiet / _p.QuietUnit + _n[FContra][i];
            if (FloodRelated(type, ctx)) contradictions += _dryDays / _p.DryUnit;
            long effective = _n[FTarget][i] - contradictions * _p.ContraStep;
            int target = effective < 0 ? 0 : (int)effective;
            if (stance == NormStance.Revised && target > _n[FRevised][i]) target = _n[FRevised][i];

            if (stance == NormStance.Rejected)
            {
                if (strength > _p.RejectCap) strength = _p.RejectCap;
                _n[FStrength][i] = strength;
                SetStatus(i, NormStatus.Obsolete, day, NormHistoryKind.Status);
                return;
            }
            if (target > strength) strength += Math.Min(_p.Rise, target - strength);
            else if (target < strength) strength -= Math.Min(_p.Fall, strength - target);
            if (stance == NormStance.Accepted && strength <= _p.ObsoleteThreshold) strength = _p.ObsoleteThreshold + 1;
            _n[FStrength][i] = strength;

            int status = _n[FStatus][i];
            if (status == NormStatus.Candidate)
            {
                if (strength >= _p.ActiveThreshold) SetStatus(i, NormStatus.Active, day, NormHistoryKind.Status);
                else if (strength <= _p.ObsoleteThreshold) SetStatus(i, NormStatus.Obsolete, day, NormHistoryKind.Status);
            }
            else if (status == NormStatus.Active)
            {
                if (strength < _p.WeakenThreshold) SetStatus(i, NormStatus.Weakened, day, NormHistoryKind.Status);
            }
            else if (status == NormStatus.Weakened)
            {
                if (strength >= _p.ActiveThreshold) SetStatus(i, NormStatus.Active, day, NormHistoryKind.Status);
                else if (strength <= _p.ObsoleteThreshold) SetStatus(i, NormStatus.Obsolete, day, NormHistoryKind.Status);
            }
            else if (target >= _p.ReviveThreshold && day - _n[FLastChange][i] >= _p.ReviveGap)
            {
                if (strength < _p.CandidateThreshold) _n[FStrength][i] = _p.CandidateThreshold;
                SetStatus(i, NormStatus.Candidate, day, NormHistoryKind.Revived);
            }
            if (_n[FNoticed][i] == 0 && (_n[FStrength][i] >= _p.NoticeThreshold || _n[FStatus][i] == NormStatus.Active)) Snapshot(i, day);
        }

        // ---------- 玩家动作 ----------

        private int Cost(int i, int action)
        {
            int baseCost = action == NormAction.Accept ? _p.CostAccept : (action == NormAction.Revise ? _p.CostRevise : (action == NormAction.Suspend ? _p.CostSuspend : _p.CostReject));
            if (baseCost == 0) return 0;
            int strength = _n[FStrength][i];
            long factor = action == NormAction.Accept ? 1000 - strength : strength;
            long cost = (long)baseCost * (1000 + (long)_p.CostFriction * factor / 1000) / 1000;
            int type = _n[FType][i];
            int mult = type == NormType.Avoidance ? _p.CostTypeAvoidance : (type == NormType.Seasonal ? _p.CostTypeSeasonal
                : (type == NormType.Storage ? _p.CostTypeStorage : (type == NormType.Safety ? _p.CostTypeSafety : _p.CostTypeWork)));
            cost = cost * mult / 1000;
            if (_n[FInvCount][i] == 0) cost = cost * (1000 + _p.CostUninformed) / 1000;
            return cost < 1 ? 1 : (cost > 100000 ? 100000 : (int)cost);
        }

        private void PayCost(int i, int cost)
        {
            _n[FCostPaid][i] += cost;
            _costTotal += cost;
            if (_n[FOwner][i] > 0) _life.ApplyHardship(_n[FOwner][i], cost);
            else
            {
                int share = (int)((long)cost * _p.CommunityCost / 1000);
                if (share < 1) share = 1;
                for (int h = 1; h <= _households; h++) _life.ApplyHardship(h, share);
            }
        }

        /// <summary>玩家对规范的动作。只能对玩家已经注意到的规范下手。非法返回 false 并计数。strength 只对修订有意义。</summary>
        public bool Act(int normId, int action, int strength, int day)
        {
            if (!Exists(normId) || _n[FNoticed][normId - 1] == 0 || action < 0 || action >= NormAction.Count) { _rejected++; return false; }
            int i = normId - 1;
            if (action == NormAction.Revise && (strength < 0 || strength > 1000)) { _rejected++; return false; }
            int stance = _n[FStance][i];
            if ((action == NormAction.Accept && stance == NormStance.Accepted) || (action == NormAction.Suspend && stance == NormStance.Suspended)
                || (action == NormAction.Reject && stance == NormStance.Rejected)) { _rejected++; return false; }
            int cost = Cost(i, action);
            PayCost(i, cost);
            if (action == NormAction.Accept)
            {
                _n[FStance][i] = NormStance.Accepted;
                int s = _n[FStrength][i] + _p.AcceptPush;
                _n[FStrength][i] = s > 1000 ? 1000 : s;
                if (_n[FStatus][i] == NormStatus.Candidate && _n[FStrength][i] < _p.ActiveThreshold) _n[FStrength][i] = _p.ActiveThreshold;
                if (_n[FStatus][i] == NormStatus.Candidate || _n[FStatus][i] == NormStatus.Weakened) SetStatus(i, NormStatus.Active, day, NormHistoryKind.Status);
            }
            else if (action == NormAction.Revise)
            {
                _n[FStance][i] = NormStance.Revised;
                _n[FStrength][i] = strength;
                _n[FRevised][i] = strength;
                _n[FRevisions][i]++;
            }
            else if (action == NormAction.Suspend)
            {
                _n[FStance][i] = NormStance.Suspended;
            }
            else
            {
                _n[FStance][i] = NormStance.Rejected;
                if (_n[FStrength][i] > _p.RejectCap) _n[FStrength][i] = _p.RejectCap;
                SetStatus(i, NormStatus.Obsolete, day, NormHistoryKind.Status);
            }
            Log(normId, NormHistoryKind.Action, action, cost, _n[FStrength][i], day);
            Snapshot(i, day);
            return true;
        }

        // ---------- 调查 ----------

        /// <summary>
        /// 调查一条已注意到的规范。返回调查结果（Confirm / Correct）；非法或超出每日次数返回 -1。
        /// 结果：测得值、居民版本与差距、玩家置信度增长、对规范的反证或支持，以及可能产生的新候选规范。
        /// </summary>
        public int Investigate(int normId, int method, int day)
        {
            if (!Exists(normId) || _n[FNoticed][normId - 1] == 0 || !InvestigationMethod.IsValid(method) || _investToday >= _p.InvestigatePerDay || _evCount >= MaxEvidence)
            {
                _rejected++;
                return -1;
            }
            int i = normId - 1;
            int resident = ResidentVersion(normId);
            int value;
            int gain;
            int newNorm = 0;
            if (method == InvestigationMethod.Events)
            {
                value = SourceSeverity(i);
                gain = _p.GainEvents;
                newNorm = SeasonDiscovery(i, day);
            }
            else if (method == InvestigationMethod.Memory)
            {
                value = resident;
                gain = _p.GainMemory;
                _n[FKnownResident][i] = resident;
                if (_n[FOwner][i] > 0 && _p.InterviewCost > 0) _life.ApplyHardship(_n[FOwner][i], _p.InterviewCost);
            }
            else if (method == InvestigationMethod.Terrain)
            {
                value = TerrainEvidence(i);
                gain = _p.GainTerrain;
            }
            else
            {
                value = Truth(normId);
                gain = _p.GainEnvironment;
                newNorm = DangerDiscovery(i, value, day);
            }
            int gap = resident - value;
            int outcome = (method != InvestigationMethod.Memory && Math.Abs(gap) >= _p.GapThreshold) ? InvestigationOutcome.Correct : InvestigationOutcome.Confirm;
            if (outcome == InvestigationOutcome.Correct && (method == InvestigationMethod.Terrain || method == InvestigationMethod.Environment))
            {
                if (gap > 0) _n[FContra][i] += _p.RefuteCount;
                else if (_n[FContra][i] > 0) _n[FContra][i]--;
            }
            int conf = _n[FPlayerConf][i];
            conf += gain * (1000 - conf) / 1000;
            _n[FPlayerConf][i] = conf > 1000 ? 1000 : conf;
            if (method != InvestigationMethod.Memory) _n[FKnownTruth][i] = value;
            _n[FInvCount][i]++;
            Snapshot(i, day);
            _investToday++;
            _ev[EvNorm][_evCount] = normId;
            _ev[EvMethod][_evCount] = method;
            _ev[EvDay][_evCount] = day;
            _ev[EvValue][_evCount] = value;
            _ev[EvResident][_evCount] = resident;
            _ev[EvOutcome][_evCount] = outcome;
            _ev[EvConf][_evCount] = _n[FPlayerConf][i];
            _ev[EvNew][_evCount] = newNorm;
            _evCount++;
            Log(normId, NormHistoryKind.Investigation, method, outcome, _n[FStrength][i], day);
            return outcome;
        }

        private int SourceSeverity(int i)
        {
            int shown = _n[FSrcCount][i] < SourceSlots ? _n[FSrcCount][i] : SourceSlots;
            if (shown == 0) return 0;
            long sum = 0;
            for (int k = 0; k < shown; k++) sum += _records.Log.SeverityOf(_src[i * SourceSlots + k]);
            return (int)(sum / shown);
        }

        private int TerrainEvidence(int i)
        {
            int ctx = _n[FCtx][i];
            int owner = _n[FOwner][i];
            int site = (_n[FType][i] == NormType.Avoidance && ctx >= 1) ? ctx : owner;
            if (site > 0) return Clamp1000(HomeLandDamage(site) + _life.FloodHitsOf(site) * 100L);
            long sum = 0;
            int housed = 0;
            for (int h = 1; h <= _households; h++)
            {
                if (!_spatial.HasHome(h)) continue; // K4：只平均有住宅的家户（开局家户都有）
                sum += HomeLandDamage(h) + _life.FloodHitsOf(h) * 100L;
                housed++;
            }
            return housed == 0 ? 0 : Clamp1000(sum / housed);
        }

        private int HomeLandDamage(int household)
        {
            int home = _spatial.HomeCell(household);
            return home == SpatialModel.NoHome ? 0 : _life.LandDamage(home);
        }

        /// <summary>事件记录里同一季节的洪水够多，产生季节性社区候选规范（上下文 = 100 + 季节）。</summary>
        private int SeasonDiscovery(int i, int day)
        {
            if (!FloodRelated(_n[FType][i], _n[FCtx][i])) return 0;
            EventLog log = _records.Log;
            int[] counts = new int[4];
            int[] first = new int[4];
            for (int e = 1; e <= log.Count; e++)
            {
                if (log.TypeOf(e) != EventType.Flood) continue;
                int season = (((log.DayOf(e) % Days) + Days) % Days) / 90;
                if (counts[season] == 0) first[season] = e;
                counts[season]++;
            }
            int best = -1;
            for (int s = 0; s < 4; s++) { if (counts[s] >= _p.SeasonMin && (best < 0 || counts[s] > counts[best])) best = s; }
            if (best < 0 || FindNorm(NormScope.Community, 0, NormType.Seasonal, 100 + best) != 0) return 0;
            int c = Create(NormType.Seasonal, NormScope.Community, 0, 100 + best, first[best], day, _p.CandidateThreshold);
            return c < 0 ? 0 : c + 1;
        }

        /// <summary>环境证据显示现在确实危险，而社区层面还没有同样的规范：产生社区候选规范。</summary>
        private int DangerDiscovery(int i, int truth, int day)
        {
            if (truth < _p.DangerThreshold || _n[FScope][i] != NormScope.Household) return 0;
            if (FindNorm(NormScope.Community, 0, _n[FType][i], _n[FCtx][i]) != 0) return 0;
            int c = Create(_n[FType][i], NormScope.Community, 0, _n[FCtx][i], _n[FOrigin][i], day, _p.CandidateThreshold);
            return c < 0 ? 0 : c + 1;
        }

        // ---------- 摘要与存档 ----------

        public ulong Digest()
        {
            HashSerializer hash = new HashSerializer();
            Serialize(hash);
            return hash.Hash;
        }

        private static void Fields(ISerializer s, int[][] a, int count, bool reading)
        {
            for (int i = 0; i < count; i++)
            {
                for (int f = 0; f < a.Length; f++) s.Serialize(ref a[f][i]);
            }
        }

        public void Serialize(ISerializer s)
        {
            bool reading = s.IsReading;
            int persons = _persons, households = _households, count = _count, hCount = _hCount, evCount = _evCount, tCount = _tCount;
            int processed = _processedDays, scanned = _scanned, rejected = _rejected, droppedNorms = _droppedNorms, droppedLog = _droppedLog;
            int dry = _dryDays, investDay = _investDay, investToday = _investToday, day = _day, doy = _dayOfYear, inheritedMemories = _inheritedMemories;
            long cost = _costTotal;
            s.Serialize(ref persons);
            s.Serialize(ref households);
            s.Serialize(ref count);
            s.Serialize(ref hCount);
            s.Serialize(ref evCount);
            s.Serialize(ref tCount);
            s.Serialize(ref processed);
            s.Serialize(ref scanned);
            s.Serialize(ref rejected);
            s.Serialize(ref droppedNorms);
            s.Serialize(ref droppedLog);
            s.Serialize(ref dry);
            s.Serialize(ref investDay);
            s.Serialize(ref investToday);
            s.Serialize(ref day);
            s.Serialize(ref doy);
            s.Serialize(ref inheritedMemories);
            s.Serialize(ref cost);
            int events = _records.Log.Count;
            if (reading)
            {
                if (persons != _persons || households != _households) throw new InvalidDataException("规范存档的规模与当前世界不一致");
                if (count < 0 || count > MaxNorms || hCount < 0 || hCount > MaxHistory || evCount < 0 || evCount > MaxEvidence || tCount < 0 || tCount > MaxTransmissions)
                    throw new InvalidDataException("规范存档的条数非法");
                if (processed < 0 || rejected < 0 || droppedNorms < 0 || droppedLog < 0 || dry < 0 || investToday < 0 || inheritedMemories < 0 || cost < 0 || scanned < 0 || scanned > events)
                    throw new InvalidDataException("规范存档的计数非法");
                if (doy < 0 || doy >= Days) throw new InvalidDataException("规范存档的年内日非法");
            }

            int[][] n = reading ? NewFields(FieldCount, MaxNorms) : _n;
            int[] src = reading ? new int[MaxNorms * SourceSlots] : _src;
            Fields(s, n, count, reading);
            for (int i = 0; i < count * SourceSlots; i++) s.Serialize(ref src[i]);
            if (reading) ValidateNorms(n, src, count, events);

            int[][] h = reading ? NewFields(HFields, MaxHistory) : _h;
            Fields(s, h, hCount, reading);
            if (reading)
            {
                for (int i = 0; i < hCount; i++)
                {
                    if (h[HNorm][i] < 1 || h[HNorm][i] > count || h[HKind][i] < 0 || h[HKind][i] >= NormHistoryKind.Count || h[HDay][i] < 0 || h[HStrength][i] < 0 || h[HStrength][i] > 1000)
                        throw new InvalidDataException("规范历史条目非法: " + i);
                }
            }
            int[][] ev = reading ? NewFields(EvFields, MaxEvidence) : _ev;
            Fields(s, ev, evCount, reading);
            if (reading)
            {
                for (int i = 0; i < evCount; i++)
                {
                    if (ev[EvNorm][i] < 1 || ev[EvNorm][i] > count || !InvestigationMethod.IsValid(ev[EvMethod][i]) || ev[EvDay][i] < 0
                        || ev[EvValue][i] < 0 || ev[EvValue][i] > 1000 || ev[EvResident][i] < 0 || ev[EvResident][i] > 1000
                        || (ev[EvOutcome][i] != InvestigationOutcome.Confirm && ev[EvOutcome][i] != InvestigationOutcome.Correct)
                        || ev[EvConf][i] < 0 || ev[EvConf][i] > 1000 || ev[EvNew][i] < 0 || ev[EvNew][i] > count)
                        throw new InvalidDataException("调查证据条目非法: " + i);
                }
            }
            int[][] t = reading ? NewFields(TFields, MaxTransmissions) : _t;
            Fields(s, t, tCount, reading);
            if (reading)
            {
                for (int i = 0; i < tCount; i++)
                {
                    if (t[TPerson][i] < 1 || t[TPerson][i] > _persons || t[TEvent][i] < 1 || t[TEvent][i] > events || t[THolder][i] < 0 || t[THolder][i] > _persons
                        || t[TDepth][i] < 1 || t[TDay][i] < 0 || t[TConf][i] < 0 || t[TConf][i] > 1000 || t[TDir][i] < -1 || t[TDir][i] > 1)
                        throw new InvalidDataException("传承记录非法: " + i);
                }
            }
            int[] inherited = reading ? new int[_persons] : _inherited;
            for (int i = 0; i < _persons; i++)
            {
                s.Serialize(ref inherited[i]);
                if (reading && inherited[i] != 0 && inherited[i] != 1) throw new InvalidDataException("继承标志非法: 人 " + (i + 1));
            }

            if (!reading) return;
            _count = count; _hCount = hCount; _evCount = evCount; _tCount = tCount;
            _processedDays = processed; _scanned = scanned; _rejected = rejected; _droppedNorms = droppedNorms; _droppedLog = droppedLog;
            _dryDays = dry; _investDay = investDay; _investToday = investToday; _day = day; _dayOfYear = doy;
            _inheritedMemories = inheritedMemories; _costTotal = cost;
            _n = n; _src = src; _h = h; _ev = ev; _t = t; _inherited = inherited;
        }

        private void ValidateNorms(int[][] n, int[] src, int count, int events)
        {
            for (int i = 0; i < count; i++)
            {
                int id = i + 1;
                if (!NormType.IsValid(n[FType][i]) || !NormStatus.IsValid(n[FStatus][i]) || !NormStance.IsValid(n[FStance][i])) throw new InvalidDataException("规范类型/状态/立场非法: " + id);
                int scope = n[FScope][i];
                int owner = n[FOwner][i];
                if (scope != NormScope.Household && scope != NormScope.Community) throw new InvalidDataException("规范范围非法: " + id);
                if ((scope == NormScope.Community) != (owner == 0) || owner < 0 || owner > _households) throw new InvalidDataException("规范范围与持有者不一致: " + id);
                if (n[FCtx][i] < 0 || n[FSeason][i] < 0 || n[FSeason][i] >= Days) throw new InvalidDataException("规范背景非法: " + id);
                if (n[FOrigin][i] < 1 || n[FOrigin][i] > events || n[FLatest][i] < n[FOrigin][i] || n[FLatest][i] > events) throw new InvalidDataException("规范来源事件非法: " + id);
                if (n[FSrcCount][i] < 1) throw new InvalidDataException("规范没有来源: " + id);
                int shown = n[FSrcCount][i] < SourceSlots ? n[FSrcCount][i] : SourceSlots;
                for (int k = 0; k < SourceSlots; k++)
                {
                    int e = src[i * SourceSlots + k];
                    if (k < shown ? (e < 1 || e > events) : e != 0) throw new InvalidDataException("规范来源列表非法: " + id);
                }
                if (n[FStrength][i] < 0 || n[FStrength][i] > 1000 || n[FTarget][i] < 0 || n[FTarget][i] > 1000 || n[FEvidence][i] < 0) throw new InvalidDataException("规范强度非法: " + id);
                if (n[FNoticed][i] != 0 && n[FNoticed][i] != 1) throw new InvalidDataException("规范可见标志非法: " + id);
                if (n[FKnownStrength][i] < 0 || n[FKnownStrength][i] > 1000 || n[FPlayerConf][i] < 0 || n[FPlayerConf][i] > 1000) throw new InvalidDataException("规范玩家知情非法: " + id);
                if (n[FKnownTruth][i] < -1 || n[FKnownTruth][i] > 1000 || n[FKnownResident][i] < -1 || n[FKnownResident][i] > 1000) throw new InvalidDataException("规范已知值非法: " + id);
                if (n[FCreated][i] < 0 || n[FLastSupport][i] < 0 || n[FLastChange][i] < 0 || n[FKnownDay][i] < 0) throw new InvalidDataException("规范日期非法: " + id);
                if (n[FSupports][i] < 0 || n[FContra][i] < 0 || n[FInvCount][i] < 0 || n[FCostPaid][i] < 0 || n[FRevisions][i] < 0) throw new InvalidDataException("规范计数非法: " + id);
                if (n[FRevised][i] < 0 || n[FRevised][i] > 1000) throw new InvalidDataException("规范修订值非法: " + id);
                if (n[FStance][i] == NormStance.Rejected && n[FStatus][i] != NormStatus.Obsolete) throw new InvalidDataException("被拒绝的规范必须过时: " + id);
            }
        }
    }
}
