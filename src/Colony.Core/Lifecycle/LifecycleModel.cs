using System;
using System.Collections.Generic;
using System.IO;
using Colony.Core.Agriculture;
using Colony.Core.Health;
using Colony.Core.Kernel;
using Colony.Core.Needs;
using Colony.Core.Population;
using Colony.Core.Records;
using Colony.Core.Spatial;
using Colony.Core.World;

namespace Colony.Core.Lifecycle
{
    /// <summary>
    /// 人口生命周期与后果沉淀：确定性的出生、年龄段变化、死亡（带结构化死因链）、家户变化（出生、死亡、孤儿收养），
    /// 以及事件 → 后果（土地 / 人 / 家户三条通道，每个事件最多 4 条记录）→ 持久记录。
    /// 事件本身是不可变的历史真相（EventLog）；这里的后果日志与各类持久状态只引用事件编号，不复制事件内容。
    /// 没有迁徙、没有新家户、没有集体规范、没有代际传递。
    /// </summary>
    public sealed class LifecycleModel : IHouseholdState
    {
        public const int CauseSlots = 4;
        public const int KnownInvestigated = 1;
        public const int KnownConsequences = 2;
        public const int KnownCause = 1;
        public const int MaxOnsetTracked = 4096;

        private readonly ulong _seed;
        private readonly LifecycleParams _p;
        private readonly PopulationModel _pop;
        private readonly NeedsModel _needs;
        private readonly HealthModel _health;
        private readonly RecordsModel _records;
        private readonly SpatialModel _spatial;
        private readonly AgricultureModel _agri;
        private readonly WaterModel _water;
        private readonly int _persons;
        private int _households; // K4：随 PopulationSystem.CreateHousehold 增长（OnHouseholdCreated）
        private readonly KinshipModel _kin;
        private int _coupleChance10k;
        private readonly int _cells;
        private readonly int _skills;

        // 每个人
        private int[] _band;
        private int[] _deathEvent;
        private int[] _deathDay;
        private int[] _causeCount;
        private int[] _cause;
        private int[] _causeMag;
        private int[] _birthEvent;
        private int[] _skillHistory;
        private int[] _lastSkillEvent;
        private int[] _milestone;
        // 每个家户
        private int[] _hardship;
        private int[] _lastBirthDay;
        private int[] _births;
        private int[] _bereaved;
        private int[] _lastEvent;
        private int[] _floodHits;
        // 每个格子
        private int[] _landDamage;

        private readonly ConsequenceLog _log = new ConsequenceLog();
        private readonly KnowledgeSet _eventKnown = new KnowledgeSet();
        private readonly KnowledgeSet _causeKnown = new KnowledgeSet();

        private int _processedDays;
        private int _scanned;
        private int _rejected;
        private int _dropped;
        private int _birthsTotal;
        private int _deathsTotal;
        private int _adoptions;
        private int _transitions;
        private int _outbreaks;
        private int _floods;
        private int _orphansWaiting;

        // 暂存的后果（一个事件提交一次）
        private readonly int[] _stKind = new int[8];
        private readonly int[] _stMag = new int[8];
        private readonly int[] _stTarget = new int[8];
        private int _stCount;

        /// <param name="kinship">K3（DD-013）：亲属模型。只有其中的有效伴侣能生育；出生写入生父母；伴侣死亡 / 迁出时结束伴侣关系。</param>
        public LifecycleModel(ulong seed, LifecycleParams parameters, PopulationModel population, NeedsModel needs, HealthModel health,
            RecordsModel records, SpatialModel spatial, AgricultureModel agriculture, WaterModel water, KinshipModel kinship)
        {
            if (kinship == null) throw new ArgumentNullException("kinship");
            if (kinship.People != population.PersonCount) throw new ArgumentException("亲属模型的人员位数与人口不一致");
            _kin = kinship;
            if (parameters == null) throw new ArgumentNullException("parameters");
            if (population == null) throw new ArgumentNullException("population");
            if (needs == null) throw new ArgumentNullException("needs");
            if (health == null) throw new ArgumentNullException("health");
            if (records == null) throw new ArgumentNullException("records");
            if (spatial == null) throw new ArgumentNullException("spatial");
            if (agriculture == null) throw new ArgumentNullException("agriculture");
            if (water == null) throw new ArgumentNullException("water");
            parameters.Validate();
            if (population.ReservedSlots != parameters.ReserveSlots) throw new ArgumentException("人口的预留位数必须等于 lifecycle.reserve.slots");
            _seed = seed;
            _p = parameters;
            _coupleChance10k = parameters.BirthChance10k;
            _pop = population;
            _needs = needs;
            _health = health;
            _records = records;
            _spatial = spatial;
            _agri = agriculture;
            _water = water;
            _persons = population.PersonCount;
            _households = population.HouseholdCount;
            _cells = water.CellCount;
            _skills = population.SkillCount;

            _band = new int[_persons];
            _deathEvent = new int[_persons];
            _deathDay = new int[_persons];
            _causeCount = new int[_persons];
            _cause = new int[_persons * CauseSlots];
            _causeMag = new int[_persons * CauseSlots];
            _birthEvent = new int[_persons];
            _skillHistory = new int[_persons];
            _lastSkillEvent = new int[_persons];
            _milestone = new int[_persons * _skills];
            _hardship = new int[_households];
            _lastBirthDay = new int[_households];
            _births = new int[_households];
            _bereaved = new int[_households];
            _lastEvent = new int[_households];
            _floodHits = new int[_households];
            _landDamage = new int[_cells];

            // 起始状态：初始人口的年龄段与技能里程碑记为"已知"，不产生事件
            for (int id = 1; id <= population.BornCount; id++)
            {
                _band[id - 1] = needs.Band(id);
                for (int k = 0; k < _skills; k++) _milestone[(id - 1) * _skills + k] = population.Skill(id, k) / _p.MilestoneStep;
            }
            _scanned = records.Log.Count;
        }

        public LifecycleParams Parameters { get { return _p; } }
        public ConsequenceLog Consequences { get { return _log; } }
        public int ProcessedDays { get { return _processedDays; } }
        public int ScannedEvents { get { return _scanned; } }
        public int Rejected { get { return _rejected; } }
        public int DroppedConsequences { get { return _dropped; } }
        public int BirthsTotal { get { return _birthsTotal; } }
        public int DeathsTotal { get { return _deathsTotal; } }
        public int Adoptions { get { return _adoptions; } }
        public int Transitions { get { return _transitions; } }
        public int Outbreaks { get { return _outbreaks; } }
        public int FloodsProcessed { get { return _floods; } }
        public int OrphansWaiting { get { return _orphansWaiting; } }

        // ---------- 查询 ----------

        private void CheckPerson(int id)
        {
            if (id < 1 || id > _persons) throw new ArgumentOutOfRangeException("id");
        }

        private void CheckHousehold(int h)
        {
            if (h < 1 || h > _households) throw new ArgumentOutOfRangeException("h");
        }

        public int BandOf(int id) { CheckPerson(id); return _band[id - 1]; }
        public int DeathEvent(int id) { CheckPerson(id); return _deathEvent[id - 1]; }
        public int DeathDay(int id) { CheckPerson(id); return _deathDay[id - 1]; }
        public int CauseCount(int id) { CheckPerson(id); return _causeCount[id - 1]; }

        public int CauseAt(int id, int position)
        {
            CheckPerson(id);
            if (position < 0 || position >= _causeCount[id - 1]) throw new ArgumentOutOfRangeException("position");
            return _cause[(id - 1) * CauseSlots + position];
        }

        public int CauseMagnitudeAt(int id, int position)
        {
            CheckPerson(id);
            if (position < 0 || position >= _causeCount[id - 1]) throw new ArgumentOutOfRangeException("position");
            return _causeMag[(id - 1) * CauseSlots + position];
        }

        public int BirthEvent(int id) { CheckPerson(id); return _birthEvent[id - 1]; }
        public int SkillHistoryCount(int id) { CheckPerson(id); return _skillHistory[id - 1]; }
        public int LastSkillEvent(int id) { CheckPerson(id); return _lastSkillEvent[id - 1]; }
        public int Hardship(int h) { CheckHousehold(h); return _hardship[h - 1]; }
        public int BirthsOf(int h) { CheckHousehold(h); return _births[h - 1]; }
        public int BereavedOf(int h) { CheckHousehold(h); return _bereaved[h - 1]; }
        public int LastEventOf(int h) { CheckHousehold(h); return _lastEvent[h - 1]; }
        public int FloodHitsOf(int h) { CheckHousehold(h); return _floodHits[h - 1]; }

        public int LandDamage(int cell)
        {
            if (cell < 0 || cell >= _cells) throw new ArgumentOutOfRangeException("cell");
            return _landDamage[cell];
        }

        public int AliveCountOf(int h)
        {
            CheckHousehold(h);
            int n = 0;
            int members = _pop.HouseholdMemberCount(h);
            for (int i = 0; i < members; i++) { if (_pop.IsAlive(_pop.HouseholdMemberAt(h, i))) n++; }
            return n;
        }

        /// <summary>劳动贡献千分比：劳动年龄 WorkerLabor，老年 ElderlyLabor，儿童 0。</summary>
        public int LaborShare(int band)
        {
            if (band == AgeBand.Worker) return _p.WorkerLabor;
            if (band == AgeBand.Elderly) return _p.ElderlyLabor;
            return 0;
        }

        /// <summary>家户抚养比（千分比）：在世的儿童与老人数 × 1000 ÷ 在世的劳动年龄人数（没有劳动年龄的人按 1 算）。</summary>
        public int Dependency(int h)
        {
            CheckHousehold(h);
            int dependents = 0;
            int workers = 0;
            int members = _pop.HouseholdMemberCount(h);
            for (int i = 0; i < members; i++)
            {
                int id = _pop.HouseholdMemberAt(h, i);
                if (!_pop.IsAlive(id)) continue;
                if (_needs.Band(id) == AgeBand.Worker) workers++; else dependents++;
            }
            if (workers < 1) workers = 1;
            long v = (long)dependents * 1000 / workers;
            return v > 1000000 ? 1000000 : (int)v;
        }

        // ---------- 玩家命令 ----------

        public bool Investigate(int eventId)
        {
            if (!_records.Log.Exists(eventId)) { _rejected++; return false; }
            _eventKnown.Set(eventId, KnownInvestigated);
            return true;
        }

        public bool InspectConsequences(int eventId)
        {
            if (!_records.Log.Exists(eventId) || (_eventKnown.Get(eventId) & KnownInvestigated) == 0) { _rejected++; return false; }
            _eventKnown.Set(eventId, KnownConsequences);
            return true;
        }

        public bool InspectCause(int personId)
        {
            if (personId < 1 || personId > _persons || _causeCount[personId - 1] == 0) { _rejected++; return false; }
            _causeKnown.Set(personId, KnownCause);
            return true;
        }

        public int EventKnowledge(int eventId) { return _eventKnown.Get(eventId); }
        public int CauseKnowledge(int personId) { return _causeKnown.Get(personId); }

        // ---------- 每日推进 ----------

        /// <summary>
        /// 推进一个游戏日（global day = 事件日志用的全局日）。顺序固定：困境衰减 → 扫描新事件（洪水、暴发）→ 技能里程碑 → 死亡 → 孤儿收养 → 出生 → 年龄段变化。
        /// 必须在记录系统当天的观察之后调用。
        /// </summary>
        public void StepDay(int day)
        {
            for (int h = 0; h < _households; h++)
            {
                if (_hardship[h] <= 0) continue;
                int dec = _hardship[h] * _p.HardshipDecay / 1000;
                if (dec < 1 && _p.HardshipDecay > 0) dec = 1;
                _hardship[h] -= dec;
                if (_hardship[h] < 0) _hardship[h] = 0;
            }
            ScanNewEvents(day);
            SkillMilestones(day);
            Deaths(day);
            ResolveOrphans(day);
            Births(day);
            AgeTransitions(day);
            _processedDays++;
        }

        // ---------- 后果暂存与提交 ----------

        private void Stage(int kind, int magnitude, int target)
        {
            if (_stCount >= ConsequenceLog.MaxPerEvent) { _dropped++; return; }
            if (magnitude < 0) magnitude = 0;
            _stKind[_stCount] = kind;
            _stMag[_stCount] = magnitude;
            _stTarget[_stCount] = target;
            _stCount++;
        }

        /// <summary>把暂存的后果写进后果日志，并在事件上登记通道位掩码。事件编号为 0（事件日志已满）时后果被丢弃并计数。</summary>
        private void Commit(int eventId)
        {
            int mask = 0;
            if (eventId > 0)
            {
                for (int i = 0; i < _stCount; i++)
                {
                    if (_log.Add(eventId, _stKind[i], _stMag[i], _stTarget[i])) mask |= ConsequenceKind.ChannelOf(_stKind[i]);
                    else _dropped++;
                }
                if (mask != 0) _records.SetEventChannels(eventId, mask);
            }
            else _dropped += _stCount;
            _stCount = 0;
        }

        private int Home(int household)
        {
            return _spatial.HomeCell(household); // K4：没有住宅的家户为 -1，洪水判断会跳过它
        }

        /// <summary>K4（DD-014）：新家户的困境、上次出生日、出生数、丧亲、最近事件、洪水次数都从 0 开始（不继承任何家户）。</summary>
        void IHouseholdState.OnHouseholdCreated(int householdId)
        {
            if (householdId != _households + 1) throw new InvalidOperationException("生命周期的家户数与新家户 ID 不连续: " + householdId);
            _hardship = Grow(_hardship, householdId);
            _lastBirthDay = Grow(_lastBirthDay, householdId);
            _births = Grow(_births, householdId);
            _bereaved = Grow(_bereaved, householdId);
            _lastEvent = Grow(_lastEvent, householdId);
            _floodHits = Grow(_floodHits, householdId);
            _households = householdId;
        }

        void IHouseholdState.OnMemberMoved(int personId, int from, int to) { } // 历史留在原家户；生育间隔按母亲（K3），不需要迁移

        private static int[] Grow(int[] a, int length)
        {
            int[] b = new int[length];
            Array.Copy(a, b, a.Length);
            return b;
        }

        /// <summary>S8：规范层把玩家决定的社会成本记到家户困境上（internal：只有 Core 里的系统可调用）。</summary>
        internal void ApplyHardship(int household, int amount)
        {
            if (household < 1 || household > _households || amount <= 0) return;
            AddHardship(household, amount, 0);
        }

        private int _forcedParent;

        /// <summary>
        /// S9：远征中的死亡。走既有的死亡通道（死因链、死亡事件、亲历者记忆、家户困境、后果记录），死因固定为伤害，
        /// 父事件由调用方指定（远征事件）。internal：只有 Core 里的系统可以调用。magnitude 是死因贡献（1 到 1000）。
        /// </summary>
        internal bool ExternalDeath(int id, int day, int parentEvent, int magnitude)
        {
            if (id < 1 || id > _pop.BornCount || !_pop.IsAlive(id)) return false;
            int[] contribution = new int[Cause.Count];
            contribution[Cause.Injury] = magnitude < 1 ? 1 : (magnitude > 1000 ? 1000 : magnitude);
            _forcedParent = parentEvent > 0 && parentEvent <= _records.Log.Count ? parentEvent : 0;
            Die(id, day, contribution, -1);
            _forcedParent = 0;
            return true;
        }

        /// <summary>
        /// S9：迁出。人离开聚落（不再在世、工作清空），不产生死亡事件，不计入死亡数；死因链记为"年龄 1"只是为了满足存档一致性，
        /// 真实去向由外部世界层的迁出记录说明。internal。
        /// </summary>
        internal bool ExternalExit(int id, int day)
        {
            if (id < 1 || id > _pop.BornCount || !_pop.IsAlive(id) || day < 1) return false;
            if (_kin.ActivePartner(id) != 0) _kin.EndPartner(id, day, KinshipEnd.Other); // K3：离开聚落，伴侣关系结束（历史保留）
            _pop.Kill(id);
            _cause[(id - 1) * CauseSlots] = Cause.Age;
            _causeMag[(id - 1) * CauseSlots] = 1;
            _causeCount[id - 1] = 1;
            _deathDay[id - 1] = day;
            return true;
        }

        /// <summary>S9：外来者落户后，把年龄段与技能里程碑记为"已知"，避免产生虚假的成长事件。internal。</summary>
        internal void RegisterImmigrant(int id)
        {
            if (id < 1 || id > _pop.BornCount) return;
            _band[id - 1] = _needs.Band(id);
            for (int k = 0; k < _skills; k++) _milestone[(id - 1) * _skills + k] = _pop.Skill(id, k) / _p.MilestoneStep;
        }

        private void AddHardship(int household, int amount, int eventId)
        {
            int i = household - 1;
            long v = (long)_hardship[i] + amount;
            _hardship[i] = v > 1000 ? 1000 : (int)v;
            if (eventId > 0) _lastEvent[i] = eventId;
        }

        // ---------- 扫描新事件：洪水与疾病暴发 ----------

        private void ScanNewEvents(int day)
        {
            EventLog log = _records.Log;
            int end = log.Count;
            int onsets = 0;
            int firstOnset = 0;
            int[] people = new int[Math.Min(end - _scanned, MaxOnsetTracked) + 1];
            for (int id = _scanned + 1; id <= end; id++)
            {
                int type = log.TypeOf(id);
                if (type == EventType.Flood) FloodConsequences(id);
                else if (type == EventType.IllnessOnset && log.ParticipantCount(id) > 0)
                {
                    int person = log.ParticipantAt(id, 0);
                    if (_pop.IsAlive(person) && onsets < people.Length)
                    {
                        if (onsets == 0) firstOnset = id;
                        people[onsets++] = person;
                    }
                }
            }
            _scanned = end;
            if (onsets >= _p.OutbreakMinOnsets) Outbreak(day, firstOnset, people, onsets);
        }

        private void FloodConsequences(int eventId)
        {
            _floods++;
            int damaged = 0;
            for (int c = 0; c < _cells; c++)
            {
                if (_water.DepthMm(c) <= 0) continue;
                damaged++;
                int v = _landDamage[c] + _p.LandDamage;
                _landDamage[c] = v > 1000 ? 1000 : v;
            }
            bool[] hit = new bool[_households + 1];
            int fieldsHit = 0;
            for (int f = 0; f < _agri.FieldCount; f++)
            {
                int cell = _agri.CellOf(f);
                if (cell < 0 || cell >= _cells || _water.DepthMm(cell) <= 0) continue;
                fieldsHit++;
                // ADR-0045：田归聚落所有，被淹的田是聚落层面的损失（计入 FloodLand 后果），不再归到某个"田主家户"的困境
            }
            for (int h = 1; h <= _households; h++)
            {
                int home = Home(h);
                if (home >= 0 && home < _cells && _water.DepthMm(home) > 0) hit[h] = true;
            }
            int affected = 0;
            int lowest = 0;
            for (int h = 1; h <= _households; h++)
            {
                if (!hit[h]) continue;
                affected++;
                if (lowest == 0) lowest = h;
                _floodHits[h - 1]++;
                AddHardship(h, _p.HardshipFlood, eventId);
            }
            if (damaged > 0) Stage(ConsequenceKind.FloodLand, damaged, fieldsHit);
            if (affected > 0) Stage(ConsequenceKind.FloodHouseholds, affected, lowest);
            Commit(eventId);
        }

        private void Outbreak(int day, int firstOnset, int[] people, int count)
        {
            bool[] seen = new bool[_households + 1];
            int households = 0;
            int lowest = 0;
            long healthLoss = 0;
            long laborLoss = 0;
            for (int i = 0; i < count; i++)
            {
                int person = people[i];
                int h = _pop.HouseholdOf(person);
                if (!seen[h]) { seen[h] = true; households++; if (lowest == 0 || h < lowest) lowest = h; }
                healthLoss += _health.TotalSeverity(person);
                laborLoss += LaborShare(_needs.Band(person));
            }
            int shown = count > EventLog.MaxParticipantsPerEvent ? EventLog.MaxParticipantsPerEvent : count;
            int[] participants = new int[shown];
            for (int i = 0; i < shown; i++) participants[i] = people[i];
            int[] witnesses = new int[count];
            for (int i = 0; i < count; i++) witnesses[i] = people[i];
            int severity = count * 100 > 1000 ? 1000 : count * 100;
            int location = _pop.HouseholdOf(people[0]);
            int id = _records.RecordEvent(day, EventType.Outbreak, location, participants, firstOnset, severity, _p.OutbreakEmotion, _p.OutbreakLoss, witnesses);
            _outbreaks++;
            Stage(ConsequenceKind.HealthLoss, Clamp(healthLoss), 0);
            Stage(ConsequenceKind.LaborLoss, Clamp(laborLoss), 0);
            Stage(ConsequenceKind.OutbreakHouseholds, households, lowest);
            for (int h = 1; h <= _households; h++)
            {
                if (seen[h]) AddHardship(h, _p.HardshipOutbreak, id);
            }
            Commit(id);
        }

        private static int Clamp(long v)
        {
            return v > int.MaxValue ? int.MaxValue : (int)v;
        }

        // ---------- 技能里程碑 ----------

        private void SkillMilestones(int day)
        {
            int[] one = new int[1];
            for (int id = 1; id <= _pop.BornCount; id++)
            {
                if (!_pop.IsAlive(id)) continue;
                for (int k = 0; k < _skills; k++)
                {
                    int level = _pop.Skill(id, k) / _p.MilestoneStep;
                    int at = (id - 1) * _skills + k;
                    if (level <= _milestone[at]) continue;
                    _milestone[at] = level;
                    one[0] = id;
                    int skill = _pop.Skill(id, k);
                    int eventId = _records.RecordEvent(day, EventType.SkillGrowth, _pop.HouseholdOf(id), one, 0, skill, _p.SkillEmotion, 0, one);
                    _skillHistory[id - 1]++;
                    if (eventId > 0) _lastSkillEvent[id - 1] = eventId;
                    Stage(ConsequenceKind.SkillHistory, skill, k + 1);
                    Commit(eventId);
                }
            }
        }

        // ---------- 死亡 ----------

        private static int CauseOfDisease(int disease)
        {
            if (disease == HealthModel.Respiratory) return Cause.Cold;
            if (disease == HealthModel.Nutrition) return Cause.Malnutrition;
            if (disease == HealthModel.Wound) return Cause.Injury;
            return Cause.Disease;
        }

        private int Factor(int band)
        {
            if (band == AgeBand.Child) return _p.ChildFactor;
            if (band == AgeBand.Elderly) return _p.ElderFactor;
            return 1000;
        }

        private void Deaths(int day)
        {
            int[] contribution = new int[Cause.Count];
            for (int id = 1; id <= _pop.BornCount; id++)
            {
                if (!_pop.IsAlive(id)) continue;
                for (int c = 0; c < Cause.Count; c++) contribution[c] = 0;
                long total;
                int dominantDisease;
                ComputeHazard(id, contribution, out total, out dominantDisease);
                if (total <= 0) continue;
                if (total > 100000) total = 100000;
                if (Rng.Roll(_seed, RngDomain.Lifecycle, id, (long)day * 4, 100000) >= total) continue;
                Die(id, day, contribution, dominantDisease);
            }
        }

        /// <summary>某个人当天的死亡概率（十万分比）与各死因的贡献。供死亡判定与测试共用。</summary>
        public long HazardOf(int id, int[] contribution)
        {
            long total;
            int dominant;
            for (int c = 0; c < Cause.Count; c++) contribution[c] = 0;
            ComputeHazard(id, contribution, out total, out dominant);
            return total > 100000 ? 100000 : total;
        }

        private void ComputeHazard(int id, int[] contribution, out long total, out int dominantDisease)
        {
            int band = _needs.Band(id);
            int factor = Factor(band);
            int years = _pop.AgeDays(id) / 360;
            long sum = 0;
            if (years >= _p.AgeStartYears)
            {
                long a = (long)(years - _p.AgeStartYears + 1) * _p.AgeHazard;
                contribution[Cause.Age] += Clamp(a);
                sum += a;
            }
            dominantDisease = -1;
            int dominantSeverity = 0;
            long floodLinked = 0;
            for (int d = 0; d < RecordsModel.DiseaseCount; d++)
            {
                int sev = _health.Severity(id, d);
                if (sev > dominantSeverity) { dominantSeverity = sev; dominantDisease = d; }
                if (sev <= _p.SeverityThreshold) continue;
                long h = (long)(sev - _p.SeverityThreshold) * _p.SeverityHazard / 100 * factor / 1000;
                contribution[CauseOfDisease(d)] += Clamp(h);
                sum += h;
                if (d == HealthModel.Wound || d == HealthModel.Wetland || d == HealthModel.Intestinal) floodLinked += h;
            }
            if (_pop.Health(id) <= _p.CollapseHealth)
            {
                long c = (long)_p.CollapseHazard * factor / 1000;
                int cause;
                if (dominantDisease >= 0) cause = CauseOfDisease(dominantDisease);
                else if (_health.FoodSupplyPermille < 1000) cause = Cause.Malnutrition;
                else cause = Cause.Age;
                contribution[cause] += Clamp(c);
                sum += c;
            }
            if (floodLinked > 0 && _records.OpenFlood > 0)
            {
                long f = floodLinked / 2;
                if (f < 1) f = 1;
                contribution[Cause.Flood] += Clamp(f);
            }
            total = sum;
        }

        private void Die(int id, int day, int[] contribution, int dominantDisease)
        {
            int household = _pop.HouseholdOf(id);
            int band = _needs.Band(id);

            // 死因链：按贡献从大到小（并列取编号小的），最多 4 项，贡献为 0 的不记
            int count = 0;
            bool[] used = new bool[Cause.Count];
            for (int slot = 0; slot < CauseSlots; slot++)
            {
                int best = -1;
                for (int c = 0; c < Cause.Count; c++)
                {
                    if (used[c] || contribution[c] <= 0) continue;
                    if (best < 0 || contribution[c] > contribution[best]) best = c;
                }
                if (best < 0) break;
                used[best] = true;
                _cause[(id - 1) * CauseSlots + count] = best;
                _causeMag[(id - 1) * CauseSlots + count] = contribution[best];
                count++;
            }
            if (count == 0)
            {
                // 理论上不会发生（概率为 0 不会死）；保底记为高龄
                _cause[(id - 1) * CauseSlots] = Cause.Age;
                _causeMag[(id - 1) * CauseSlots] = 1;
                count = 1;
            }
            _causeCount[id - 1] = count;
            _deathDay[id - 1] = day;

            // 父事件：主要疾病的未结束发病事件；否则（有洪水环境因素时）未结束的洪水
            int parent = 0;
            if (dominantDisease >= 0) parent = _records.OpenOnset(id, dominantDisease);
            if (parent <= 0 && used[Cause.Flood] && _records.OpenFlood > 0) parent = _records.OpenFlood;
            if (parent < 0) parent = 0;
            if (_forcedParent > 0) parent = _forcedParent;

            // 亲历者：同家户在世的人（死者之外）
            int members = _pop.HouseholdMemberCount(household);
            int[] kin = new int[members];
            int kinCount = 0;
            for (int i = 0; i < members; i++)
            {
                int other = _pop.HouseholdMemberAt(household, i);
                if (other != id && _pop.IsAlive(other)) kin[kinCount++] = other;
            }
            int shown = kinCount + 1 > EventLog.MaxParticipantsPerEvent ? EventLog.MaxParticipantsPerEvent : kinCount + 1;
            int[] participants = new int[shown];
            participants[0] = id;
            for (int i = 1; i < shown; i++) participants[i] = kin[i - 1];
            int[] witnesses = new int[kinCount];
            for (int i = 0; i < kinCount; i++) witnesses[i] = kin[i];

            if (_kin.ActivePartner(id) != 0) _kin.EndPartner(id, day, KinshipEnd.Death); // K3：伴侣死亡，有效关系结束（历史保留）
            _pop.Kill(id);
            _deathsTotal++;
            _bereaved[household - 1]++;

            int eventId = _records.RecordEvent(day, EventType.Death, household, participants, parent, _p.DeathSeverity, _p.DeathEmotion, _p.DeathLoss, witnesses);
            _deathEvent[id - 1] = eventId;
            AddHardship(household, _p.HardshipDeath, eventId);
            Stage(ConsequenceKind.DeathLabor, LaborShare(band), id);
            Stage(ConsequenceKind.DependencyChange, Dependency(household), household);
            Commit(eventId);
        }

        // ---------- 孤儿收养 ----------

        private void ResolveOrphans(int day)
        {
            _orphansWaiting = 0;
            for (int h = 1; h <= _households; h++)
            {
                int members = _pop.HouseholdMemberCount(h);
                int adults = 0;
                int children = 0;
                for (int i = 0; i < members; i++)
                {
                    int id = _pop.HouseholdMemberAt(h, i);
                    if (!_pop.IsAlive(id)) continue;
                    if (_needs.Band(id) == AgeBand.Child) children++; else adults++;
                }
                if (children == 0 || adults > 0) continue;
                int target = _p.OrphanAdoption == 1 ? PickAdopter(h) : 0;
                if (target == 0) { _orphansWaiting += children; continue; }

                int[] kids = new int[children];
                int n = 0;
                for (int i = 0; i < members; i++)
                {
                    int id = _pop.HouseholdMemberAt(h, i);
                    if (_pop.IsAlive(id) && _needs.Band(id) == AgeBand.Child) kids[n++] = id;
                }
                int shown = n > EventLog.MaxParticipantsPerEvent ? EventLog.MaxParticipantsPerEvent : n;
                int[] participants = new int[shown];
                for (int i = 0; i < shown; i++) participants[i] = kids[i];
                int parent = _lastEvent[h - 1];
                if (parent < 1 || _records.Log.TypeOf(parent) != EventType.Death) parent = 0;
                int eventId = _records.RecordEvent(day, EventType.HouseholdChange, target, participants, parent, _p.DeathSeverity / 2,
                    _p.DeathEmotion / 2, _p.DeathLoss / 2, kids);
                for (int i = 0; i < n; i++) _pop.MoveToHousehold(kids[i], target);
                _adoptions += n;
                if (eventId > 0) { _lastEvent[h - 1] = eventId; _lastEvent[target - 1] = eventId; }
                Stage(ConsequenceKind.Adoption, n, target);
                Commit(eventId);
            }
        }

        /// <summary>收养家户：在世劳动年龄的人至少 1 个、在世人数未满上限；在世人数最少者优先，其次困境低，其次编号小。</summary>
        private int PickAdopter(int from)
        {
            int best = 0;
            int bestAlive = 0;
            for (int t = 1; t <= _households; t++)
            {
                if (t == from) continue;
                int alive = 0;
                int workers = 0;
                int members = _pop.HouseholdMemberCount(t);
                for (int i = 0; i < members; i++)
                {
                    int id = _pop.HouseholdMemberAt(t, i);
                    if (!_pop.IsAlive(id)) continue;
                    alive++;
                    if (_needs.Band(id) == AgeBand.Worker) workers++;
                }
                if (workers < 1 || alive >= _p.HouseholdMax) continue;
                if (best == 0 || alive < bestAlive || (alive == bestAlive && _hardship[t - 1] < _hardship[best - 1]))
                {
                    best = t;
                    bestAlive = alive;
                }
            }
            return best;
        }

        // ---------- 出生 ----------

        // ---------- K3：伴侣生育（DD-013） ----------

        private bool Fertile(int id)
        {
            if (!_pop.IsAlive(id)) return false;
            int years = _pop.AgeDays(id) / 360;
            if (years < _p.FertileMinYears || years > _p.FertileMaxYears) return false;
            return _pop.Health(id) >= _p.BirthMinHealth && !_health.IsIncapacitated(id);
        }

        /// <summary>母亲最近一次生育（她最小的生子女出生）到 day 的天数；没有生子女为 int.MaxValue。从亲属关系与年龄推导，不存档。</summary>
        private int DaysSinceLastBirth(int mother)
        {
            int youngest = int.MaxValue;
            foreach (int c in _kin.BiologicalChildren(mother)) { int a = _pop.AgeDays(c); if (a < youngest) youngest = a; }
            return youngest;
        }

        /// <summary>
        /// 家户 h 里能生育的伴侣（按母亲 ID 升序）：母亲是本户在世女性，她的有效伴侣是本户在世男性（关系双向有效），
        /// 两人都在育龄、健康达标、未失能；ignoreSpacing 为 false 时还要求母亲距上次生育满 spacing_days。
        /// 家户人数不再限制出生（DD-013）。
        /// </summary>
        public List<int> EligibleMothers(int h, bool ignoreSpacing)
        {
            List<int> mothers = new List<int>();
            int members = _pop.HouseholdMemberCount(h);
            for (int i = 0; i < members; i++)
            {
                int mother = _pop.HouseholdMemberAt(h, i);
                if (_kin.SexOf(mother) != BiologicalSex.Female || !Fertile(mother)) continue;
                int father = _kin.ActivePartner(mother);
                if (father == 0 || _kin.ActivePartner(father) != mother) continue;
                if (_kin.SexOf(father) != BiologicalSex.Male || _pop.HouseholdOf(father) != h || !Fertile(father)) continue;
                if (!ignoreSpacing && DaysSinceLastBirth(mother) < _p.BirthSpacingDays) continue;
                mothers.Add(mother);
            }
            return mothers;
        }

        /// <summary>K3：设置每对伴侣每天的生育概率（万分比；装配期由家庭参数设置，未设置时用 lifecycle 的 birth.chance_per_10k）。</summary>
        public void SetCoupleBirthChance(int chance10k)
        {
            if (chance10k < 0 || chance10k > 10000) throw new ArgumentOutOfRangeException("chance10k");
            _coupleChance10k = chance10k;
        }

        public int CoupleBirthChance10k { get { return _coupleChance10k; } }

        private void Births(int day)
        {
            for (int h = 1; h <= _households; h++)
            {
                if (_pop.BornCount >= _pop.PersonCount) return;
                long chance = (long)_coupleChance10k * (1000 - (long)_p.BirthHardshipCut * _hardship[h - 1] / 1000) / 1000;
                if (chance <= 0) continue;
                foreach (int mother in EligibleMothers(h, false))
                {
                    if (_pop.BornCount >= _pop.PersonCount) return;
                    // 每对伴侣每天一次（按母亲 ID 键控，与遍历顺序无关）
                    if (Rng.Roll(_seed, RngDomain.Lifecycle, 3000000L + mother, (long)day * 4 + 1, 10000) >= chance) continue;
                    int father = _kin.ActivePartner(mother);
                    BirthTo(h, mother, father, day);
                }
            }
        }

        private void BirthTo(int h, int mother, int father, int day)
        {
                int[] parents = new int[] { Math.Min(mother, father), Math.Max(mother, father) };
                int baby = _pop.Birth(h, _p.NewbornHealth, _p.NewbornStamina);
                if (_kin.AddBiologicalParent(mother, baby, day) != KinshipResult.Ok || _kin.AddBiologicalParent(father, baby, day) != KinshipResult.Ok)
                    throw new InvalidOperationException("新生儿的生父母关系写入失败");
                _band[baby - 1] = AgeBand.Child;
                _births[h - 1]++;
                _birthsTotal++;
                _lastBirthDay[h - 1] = day;
                int[] participants = new int[] { baby, parents[0], parents[1] };
                int[] witnesses = new int[] { parents[0], parents[1] };
                int eventId = _records.RecordEvent(day, EventType.Birth, h, participants, 0, _p.BirthSeverity, _p.BirthEmotion, 0, witnesses);
                _birthEvent[baby - 1] = eventId;
                if (eventId > 0) _lastEvent[h - 1] = eventId;
                Stage(ConsequenceKind.NewDependent, 1, baby);
                Stage(ConsequenceKind.BirthDependency, Dependency(h), h);
                Commit(eventId);
        }

        // ---------- 年龄段变化 ----------

        private void AgeTransitions(int day)
        {
            int[] one = new int[1];
            for (int id = 1; id <= _pop.BornCount; id++)
            {
                if (!_pop.IsAlive(id)) continue;
                int band = _needs.Band(id);
                if (band == _band[id - 1]) continue;
                _band[id - 1] = band;
                _transitions++;
                int h = _pop.HouseholdOf(id);
                one[0] = id;
                int eventId = _records.RecordEvent(day, EventType.AgeTransition, h, one, 0, band * 300, 0, 0, new int[0]);
                Stage(ConsequenceKind.AgeLabor, LaborShare(band), id);
                Stage(ConsequenceKind.AgeDependency, Dependency(h), h);
                Commit(eventId);
            }
        }

        // ---------- 摘要与存档 ----------

        public ulong Digest()
        {
            HashSerializer h = new HashSerializer();
            Serialize(h);
            return h.Hash;
        }

        public void Serialize(ISerializer s)
        {
            bool reading = s.IsReading;
            int persons = _persons, households = _households, cells = _cells, skills = _skills;
            int processed = _processedDays, scanned = _scanned, rejected = _rejected, dropped = _dropped;
            int births = _birthsTotal, deaths = _deathsTotal, adoptions = _adoptions, transitions = _transitions, outbreaks = _outbreaks, floods = _floods, waiting = _orphansWaiting;
            s.Serialize(ref persons);
            s.Serialize(ref households);
            s.Serialize(ref cells);
            s.Serialize(ref skills);
            s.Serialize(ref processed);
            s.Serialize(ref scanned);
            s.Serialize(ref rejected);
            s.Serialize(ref dropped);
            s.Serialize(ref births);
            s.Serialize(ref deaths);
            s.Serialize(ref adoptions);
            s.Serialize(ref transitions);
            s.Serialize(ref outbreaks);
            s.Serialize(ref floods);
            s.Serialize(ref waiting);
            int events = _records.Log.Count;
            if (reading)
            {
                // K4：家户数以人口为准（人口先读档；家户可能多于构造时）
                if (persons != _persons || households != _pop.HouseholdCount || cells != _cells || skills != _skills) throw new InvalidDataException("生命周期存档的规模与当前世界不一致");
                _households = households;
                if (processed < 0 || rejected < 0 || dropped < 0 || births < 0 || deaths < 0 || adoptions < 0 || transitions < 0 || outbreaks < 0 || floods < 0 || waiting < 0)
                    throw new InvalidDataException("生命周期计数为负");
                if (scanned < 0 || scanned > events) throw new InvalidDataException("生命周期扫描位置超出事件日志: " + scanned);
            }

            int[] band = reading ? new int[_persons] : _band;
            int[] deathEvent = reading ? new int[_persons] : _deathEvent;
            int[] deathDay = reading ? new int[_persons] : _deathDay;
            int[] causeCount = reading ? new int[_persons] : _causeCount;
            int[] cause = reading ? new int[_persons * CauseSlots] : _cause;
            int[] causeMag = reading ? new int[_persons * CauseSlots] : _causeMag;
            int[] birthEvent = reading ? new int[_persons] : _birthEvent;
            int[] skillHistory = reading ? new int[_persons] : _skillHistory;
            int[] lastSkill = reading ? new int[_persons] : _lastSkillEvent;
            int[] milestone = reading ? new int[_persons * _skills] : _milestone;
            for (int i = 0; i < _persons; i++)
            {
                s.Serialize(ref band[i]);
                s.Serialize(ref deathEvent[i]);
                s.Serialize(ref deathDay[i]);
                s.Serialize(ref causeCount[i]);
                s.Serialize(ref birthEvent[i]);
                s.Serialize(ref skillHistory[i]);
                s.Serialize(ref lastSkill[i]);
                for (int k = 0; k < CauseSlots; k++)
                {
                    s.Serialize(ref cause[i * CauseSlots + k]);
                    s.Serialize(ref causeMag[i * CauseSlots + k]);
                }
                for (int k = 0; k < _skills; k++) s.Serialize(ref milestone[i * _skills + k]);
                if (!reading) continue;
                int id = i + 1;
                bool born = id <= _pop.BornCount;
                bool dead = born && !_pop.IsAlive(id);
                if (band[i] < 0 || band[i] > 2) throw new InvalidDataException("年龄段非法: 人 " + id);
                if (!born && (band[i] != 0 || deathEvent[i] != 0 || deathDay[i] != 0 || causeCount[i] != 0 || birthEvent[i] != 0 || skillHistory[i] != 0 || lastSkill[i] != 0))
                    throw new InvalidDataException("未出生的位置带有生命周期数据: 人 " + id);
                if (causeCount[i] < 0 || causeCount[i] > CauseSlots || (dead != (causeCount[i] > 0))) throw new InvalidDataException("死因链与生死状态不一致: 人 " + id);
                if (dead != (deathDay[i] > 0)) throw new InvalidDataException("死亡日与生死状态不一致: 人 " + id);
                for (int k = 0; k < CauseSlots; k++)
                {
                    bool used = k < causeCount[i];
                    if (used && (!Cause.IsValid(cause[i * CauseSlots + k]) || causeMag[i * CauseSlots + k] < 1)) throw new InvalidDataException("死因非法: 人 " + id);
                    if (!used && (cause[i * CauseSlots + k] != 0 || causeMag[i * CauseSlots + k] != 0)) throw new InvalidDataException("死因链的空位不为零: 人 " + id);
                }
                if (deathEvent[i] < 0 || deathEvent[i] > events || (deathEvent[i] > 0 && (!dead || _records.Log.TypeOf(deathEvent[i]) != EventType.Death)))
                    throw new InvalidDataException("死亡事件引用非法: 人 " + id);
                if (birthEvent[i] < 0 || birthEvent[i] > events || (birthEvent[i] > 0 && _records.Log.TypeOf(birthEvent[i]) != EventType.Birth))
                    throw new InvalidDataException("出生事件引用非法: 人 " + id);
                if (skillHistory[i] < 0 || lastSkill[i] < 0 || lastSkill[i] > events || (lastSkill[i] > 0 && _records.Log.TypeOf(lastSkill[i]) != EventType.SkillGrowth))
                    throw new InvalidDataException("技能历史引用非法: 人 " + id);
                for (int k = 0; k < _skills; k++)
                {
                    if (milestone[i * _skills + k] < 0 || milestone[i * _skills + k] > 1000) throw new InvalidDataException("技能里程碑非法: 人 " + id);
                }
            }

            int[] hardship = reading ? new int[_households] : _hardship;
            int[] lastBirth = reading ? new int[_households] : _lastBirthDay;
            int[] householdBirths = reading ? new int[_households] : _births;
            int[] bereaved = reading ? new int[_households] : _bereaved;
            int[] lastEvent = reading ? new int[_households] : _lastEvent;
            int[] floodHits = reading ? new int[_households] : _floodHits;
            for (int h = 0; h < _households; h++)
            {
                s.Serialize(ref hardship[h]);
                s.Serialize(ref lastBirth[h]);
                s.Serialize(ref householdBirths[h]);
                s.Serialize(ref bereaved[h]);
                s.Serialize(ref lastEvent[h]);
                s.Serialize(ref floodHits[h]);
                if (!reading) continue;
                if (hardship[h] < 0 || hardship[h] > 1000) throw new InvalidDataException("家户困境非法: 家户 " + (h + 1));
                if (lastBirth[h] < 0 || householdBirths[h] < 0 || bereaved[h] < 0 || floodHits[h] < 0) throw new InvalidDataException("家户计数为负: 家户 " + (h + 1));
                if (lastEvent[h] < 0 || lastEvent[h] > events) throw new InvalidDataException("家户最近事件引用非法: 家户 " + (h + 1));
            }

            int[] land = reading ? new int[_cells] : _landDamage;
            for (int c = 0; c < _cells; c++)
            {
                s.Serialize(ref land[c]);
                if (reading && (land[c] < 0 || land[c] > 1000)) throw new InvalidDataException("土地损伤非法: 格 " + c);
            }

            ConsequenceLog log = reading ? new ConsequenceLog() : _log;
            KnowledgeSet eventKnown = reading ? new KnowledgeSet() : _eventKnown;
            KnowledgeSet causeKnown = reading ? new KnowledgeSet() : _causeKnown;
            log.Serialize(s, events);
            eventKnown.Serialize(s, events, KnownInvestigated | KnownConsequences);
            causeKnown.Serialize(s, _persons, KnownCause);

            if (!reading) return;
            _processedDays = processed;
            _scanned = scanned;
            _rejected = rejected;
            _dropped = dropped;
            _birthsTotal = births;
            _deathsTotal = deaths;
            _adoptions = adoptions;
            _transitions = transitions;
            _outbreaks = outbreaks;
            _floods = floods;
            _orphansWaiting = waiting;
            _band = band;
            _deathEvent = deathEvent;
            _deathDay = deathDay;
            _causeCount = causeCount;
            _cause = cause;
            _causeMag = causeMag;
            _birthEvent = birthEvent;
            _skillHistory = skillHistory;
            _lastSkillEvent = lastSkill;
            _milestone = milestone;
            _hardship = hardship;
            _lastBirthDay = lastBirth;
            _births = householdBirths;
            _bereaved = bereaved;
            _lastEvent = lastEvent;
            _floodHits = floodHits;
            _landDamage = land;
            _log.CopyFrom(log);
            _eventKnown.CopyFrom(eventKnown);
            _causeKnown.CopyFrom(causeKnown);
        }
    }
}
