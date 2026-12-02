using System;
using System.IO;
using Colony.Core.Health;
using Colony.Core.Kernel;
using Colony.Core.Population;

namespace Colony.Core.Records
{
    /// <summary>
    /// 关系 + 事件 + 记忆 + 家户故事的聚合模型（编年史是对事件日志的只读查询）。
    /// 每天在健康系统之后「观察」一次：只读人口与健康，不改它们。
    /// 事件来源（本里程碑没有别的社会事件来源，不虚构）：
    /// - 洪水：积水格数首次达到阈值时记一条（积水回落到阈值以下后才可再记）；全体在世者亲历。
    /// - 发病：某人某类病的严重度从 0 变为正数。肠道病发生在洪水期间时，以该洪水为父事件。本人亲历，亲属与朋友听说。
    /// - 痊愈：严重度回到 0；以发病事件为父事件。本人亲历。
    /// - 积怨：只能由显式命令产生（ApplyCommand）；双方亲历。
    /// 观察顺序固定：先洪水，再按人 ID 升序、病类升序，因此事件 ID 完全由状态决定。
    /// </summary>
    public sealed class RecordsModel : IHouseholdState
    {
        public const int DiseaseCount = 5;
        public const int Untracked = -1;

        private readonly ulong _seed;
        private readonly RecordsParams _p;
        private readonly PopulationModel _population;
        private readonly int _people;
        private int _households; // K4：随新家户增长
        private EventLog _log;
        private RelationshipModel _relations;
        private MemoryModel _memory;
        private HouseholdStories _stories;
        private int[] _openOnset;
        private int _floodOpen;
        private int _processedDays;
        private int _rejectedCommands;
        private readonly int[] _scratch = new int[64];

        public RecordsModel(ulong seed, RecordsParams parameters, PopulationModel population)
            : this(seed, parameters, population, false)
        {
        }

        /// <summary>K4（DD-014）：新家户没有故事；事件日志与记忆的地点上限扩到新的家户数。</summary>
        void IHouseholdState.OnHouseholdCreated(int householdId)
        {
            if (householdId != _households + 1) throw new InvalidOperationException("记录的家户数与新家户 ID 不连续: " + householdId);
            _log.SetHouseholdLimit(householdId);
            _stories.AddHousehold(householdId);
            _households = householdId;
        }

        void IHouseholdState.OnMemberMoved(int personId, int from, int to) { } // 故事属于原家户；记忆属于人，跟人走

        /// <summary>extendedEvents 为 true 时事件日志接受 S7 的生命周期事件类型。false 与 S3d 完全一致。</summary>
        public RecordsModel(ulong seed, RecordsParams parameters, PopulationModel population, bool extendedEvents)
        {
            if (parameters == null) throw new ArgumentNullException("parameters");
            if (population == null) throw new ArgumentNullException("population");
            parameters.Validate();
            _seed = seed;
            _p = parameters;
            _population = population;
            _people = population.PersonCount;
            _households = population.HouseholdCount;
            _log = new EventLog(seed, _people, _households, extendedEvents);
            _relations = new RelationshipModel(seed, parameters, population);
            _memory = new MemoryModel(_people, parameters.MemoryCap);
            _stories = new HouseholdStories(_households, _people, parameters.StoryCap);
            _openOnset = new int[_people * DiseaseCount];
        }

        public EventLog Log { get { return _log; } }
        public RelationshipModel Relations { get { return _relations; } }
        public MemoryModel Memory { get { return _memory; } }
        public HouseholdStories Stories { get { return _stories; } }
        public Chronicle Chronicle { get { return new Chronicle(_log); } }
        public int ProcessedDays { get { return _processedDays; } }
        public int RejectedCommands { get { return _rejectedCommands; } }
        public int OpenFlood { get { return _floodOpen; } }

        public int OpenOnset(int personId, int disease)
        {
            if (personId < 1 || personId > _people || disease < 0 || disease >= DiseaseCount) throw new ArgumentOutOfRangeException("personId");
            return _openOnset[(personId - 1) * DiseaseCount + disease];
        }

        private int Append(int day, int type, int location, int[] participants, int parent, int severity)
        {
            return _log.Append(day, type, location, participants, parent, severity);
        }

        private int Remember(int person, int eventId, int source, int emotion, int loss, int location)
        {
            int min;
            int max;
            if (source == MemorySource.Firsthand) { min = _p.FirsthandConfMin; max = _p.FirsthandConfMax; }
            else if (source == MemorySource.Heard) { min = _p.HeardConfMin; max = _p.HeardConfMax; }
            else { min = _p.TraditionConfMin; max = _p.TraditionConfMax; }
            int confidence = min + Rng.Roll(_seed, RngDomain.Memory, eventId, (long)person * 4 + source, max - min + 1);
            int result = _memory.Insert(person, eventId, source, confidence, emotion, loss, location);
            if (result == MemoryModel.Inserted || result == MemoryModel.Replaced)
                _stories.Record(_population.HouseholdOf(person), eventId, source, MemoryModel.Salience(emotion, loss), person);
            return result;
        }

        private void RememberFirsthand(int person, int eventId, int type, int severity, int location)
        {
            int emotion = _p.EmotionPermille[type];
            int loss = _p.LossPermille[type] * severity / 1000;
            Remember(person, eventId, MemorySource.Firsthand, emotion, loss, location);
        }

        /// <summary>
        /// 扩展事件的记录入口（S7 生命周期系统用）：追加一条事件，并给 witnesses 里在世的人写一条亲历记忆（记忆里只存事件 ID，不重复事件内容）。
        /// 事件日志已满返回 0。情绪与损失由调用方给（S7 的事件类型不在 S3d 的记忆参数里）。
        /// </summary>
        public int RecordEvent(int day, int type, int location, int[] participants, int parent, int severity, int emotion, int loss, int[] witnesses)
        {
            if (witnesses == null) throw new ArgumentNullException("witnesses");
            int id = _log.Append(day, type, location, participants, parent, severity);
            if (id == 0) return 0;
            for (int i = 0; i < witnesses.Length; i++)
            {
                if (witnesses[i] >= 1 && witnesses[i] <= _people && _population.IsAlive(witnesses[i]))
                    Remember(witnesses[i], id, MemorySource.Firsthand, emotion, loss * severity / 1000, location);
            }
            return id;
        }

        /// <summary>登记事件的后果通道位掩码（事件刚追加时调用一次）。</summary>
        public void SetEventChannels(int eventId, int mask)
        {
            _log.SetChannels(eventId, mask);
        }

        /// <summary>传统记忆的写入入口（扩展点）：本里程碑没有任何东西自动产生传统记忆（不做代际传递），这里只提供确定性的结构与插入。</summary>
        public int AddTradition(int personId, int eventId)
        {
            if (!_log.Exists(eventId)) throw new ArgumentException("事件不存在: " + eventId);
            int type = _log.TypeOf(eventId);
            int emotion = _p.EmotionPermille[type] * _p.HeardEmotionPermille / 1000;
            return Remember(personId, eventId, MemorySource.Tradition, emotion, 0, _log.LocationOf(eventId));
        }

        private void Hear(int person, int eventId, int type, int location)
        {
            if (!_population.IsAlive(person)) return;
            int emotion = _p.EmotionPermille[type] * _p.HeardEmotionPermille / 1000;
            Remember(person, eventId, MemorySource.Heard, emotion, 0, location);
        }

        /// <summary>每天一次：健康系统已经结算当天之后调用。</summary>
        public void ObserveDay(int globalDay, int processedDays, int wetCells, int gridCells, HealthModel health)
        {
            if (health == null) throw new ArgumentNullException("health");
            if (gridCells < 1) throw new ArgumentOutOfRangeException("gridCells");

            if (wetCells >= _p.FloodSeverityCells)
            {
                if (_floodOpen == 0)
                {
                    long scaled = (long)wetCells * 1000 / gridCells;
                    int severity = scaled > 1000 ? 1000 : (int)scaled;
                    int id = Append(globalDay, EventType.Flood, 0, new int[0], 0, severity);
                    _floodOpen = id == 0 ? Untracked : id;
                    if (id != 0)
                    {
                        for (int person = 1; person <= _people; person++)
                        {
                            if (_population.IsAlive(person)) RememberFirsthand(person, id, EventType.Flood, severity, 0);
                        }
                    }
                }
            }
            else
            {
                _floodOpen = 0;
            }

            for (int person = 1; person <= _people; person++)
            {
                if (!_population.IsAlive(person)) continue;
                for (int disease = 0; disease < DiseaseCount; disease++)
                {
                    int severity = health.Severity(person, disease);
                    int slot = (person - 1) * DiseaseCount + disease;
                    int open = _openOnset[slot];
                    if (severity > 0 && open == 0)
                    {
                        int clamped = severity > 1000 ? 1000 : severity;
                        int parent = (disease == HealthModel.Intestinal && _floodOpen > 0) ? _floodOpen : 0;
                        int household = _population.HouseholdOf(person);
                        int id = Append(globalDay, EventType.IllnessOnset, household, new int[] { person }, parent, clamped);
                        if (id == 0) { _openOnset[slot] = Untracked; continue; }
                        _openOnset[slot] = id;
                        RememberFirsthand(person, id, EventType.IllnessOnset, clamped, household);
                        SpreadNews(person, id, EventType.IllnessOnset, household);
                    }
                    else if (severity == 0 && open != 0)
                    {
                        _openOnset[slot] = 0;
                        if (open < 0) continue;
                        int household = _population.HouseholdOf(person);
                        int id = Append(globalDay, EventType.Recovery, household, new int[] { person }, open, _log.SeverityOf(open));
                        if (id == 0) continue;
                        RememberFirsthand(person, id, EventType.Recovery, _log.SeverityOf(open), household);
                    }
                }
            }
            _processedDays = processedDays;
        }

        private void SpreadNews(int person, int eventId, int type, int location)
        {
            // 消息先传给开局同住者（Housemate，原名 Kin；不是亲属，见 DD-010 / ADR-0050），再传给朋友
            int total = _relations.Related(person, RelationKind.Housemate, _scratch);
            int n = total < _scratch.Length ? total : _scratch.Length;
            for (int i = 0; i < n; i++) Hear(_scratch[i], eventId, type, location);
            total = _relations.Related(person, RelationKind.Friend, _scratch);
            n = total < _scratch.Length ? total : _scratch.Length;
            for (int i = 0; i < n; i++) Hear(_scratch[i], eventId, type, location);
        }

        /// <summary>
        /// 显式的关系变更命令。返回 -1：参数非法被拒绝（计入 RejectedCommands）；0：没有变化；1：已变更。
        /// 积怨被创建或加深/减轻（强度变化且新强度大于 0）时，记一条积怨事件（持有者与对象为参与者，父事件可选），双方亲历。
        /// </summary>
        public int ApplyCommand(int day, int src, int dst, int kind, int strength, int parentEvent)
        {
            if (parentEvent < 0 || parentEvent > _log.Count || (parentEvent != 0 && kind != RelationKind.Grievance))
            {
                _rejectedCommands++;
                return -1;
            }
            int result = _relations.Apply(src, dst, kind, strength);
            if (result < 0) { _rejectedCommands++; return -1; }
            if (result == 1 && kind == RelationKind.Grievance && strength > 0)
            {
                int household = _population.HouseholdOf(src);
                int sev = strength;
                int id = Append(day, EventType.Grievance, household, new int[] { src, dst }, parentEvent, sev);
                if (id != 0)
                {
                    RememberFirsthand(src, id, EventType.Grievance, sev, household);
                    RememberFirsthand(dst, id, EventType.Grievance, sev, household);
                }
            }
            return result;
        }

        public ulong Digest()
        {
            HashSerializer hasher = new HashSerializer();
            Serialize(hasher, null);
            return hasher.Hash;
        }

        /// <summary>
        /// 对称序列化。读模式下所有部分先读进暂存对象并逐项校验，再与健康模型交叉校验（health 不为空时：
        /// 「有未结束的发病事件」必须与「该病严重度大于 0」一致，发病事件必须是该人的发病事件），全部通过后才一起替换。
        /// </summary>
        public void Serialize(ISerializer s, HealthModel health)
        {
            bool reading = s.IsReading;
            int floodOpen = _floodOpen;
            int processed = _processedDays;
            int rejected = _rejectedCommands;
            s.Serialize(ref floodOpen);
            s.Serialize(ref processed);
            s.Serialize(ref rejected);
            if (reading && (processed < 0 || rejected < 0)) throw new InvalidDataException("记录系统的计数非法");
            int[] open = reading ? new int[_openOnset.Length] : _openOnset;
            for (int i = 0; i < open.Length; i++) s.Serialize(ref open[i]);

            int households = reading ? _population.HouseholdCount : _households; // K4：读档时家户数以人口为准（人口先读档）
            EventLog log = reading ? new EventLog(_seed, _people, households, _log.Extended) : _log;
            RelationshipModel relations = reading ? RelationshipModel.CreateEmpty(_people) : _relations;
            MemoryModel memory = reading ? new MemoryModel(_people, _p.MemoryCap) : _memory;
            HouseholdStories stories = reading ? new HouseholdStories(households, _people, _p.StoryCap) : _stories;
            log.Serialize(s);
            relations.Serialize(s);
            memory.Serialize(s, log.Count, households);
            stories.Serialize(s, log.Count);
            if (!reading) return;

            if (floodOpen < Untracked || floodOpen > log.Count) throw new InvalidDataException("未结束的洪水事件非法");
            if (floodOpen > 0 && log.TypeOf(floodOpen) != EventType.Flood) throw new InvalidDataException("未结束的洪水事件类型不符");
            for (int slot = 0; slot < open.Length; slot++)
            {
                int person = slot / DiseaseCount + 1;
                if (open[slot] < Untracked || open[slot] > log.Count) throw new InvalidDataException("未结束的发病事件非法: 人 " + person);
                if (open[slot] > 0 && (log.TypeOf(open[slot]) != EventType.IllnessOnset || !log.HasParticipant(open[slot], person)))
                    throw new InvalidDataException("未结束的发病事件与人不符: 人 " + person);
                if (health != null && (open[slot] != 0) != (health.Severity(person, slot % DiseaseCount) > 0))
                    throw new InvalidDataException("发病记录与健康状态不一致: 人 " + person);
            }
            _floodOpen = floodOpen;
            _processedDays = processed;
            _rejectedCommands = rejected;
            _openOnset = open;
            _log = log;
            _households = households;
            _relations = relations;
            _memory = memory;
            _stories = stories;
        }
    }
}
