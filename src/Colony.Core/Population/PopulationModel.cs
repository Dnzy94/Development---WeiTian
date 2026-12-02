using System;
using System.IO;
using Colony.Core.Kernel;

namespace Colony.Core.Population
{
    /// <summary>
    /// 人口基础：人与家户。
    /// - 人与家户都用稳定的整数 ID（从 1 开始顺序分配，永不复用）；人与家户从不被移除（将来的死亡只会把 alive 置为 0），
    ///   所以下标 = ID - 1，没有对象图：人记录自己的家户 ID，家户记录成员的人 ID（升序）。
    /// - 初始人口完全由 (种子, 参数) 经键控随机决定；所有迭代顺序固定（人按 ID 升序，家户按 ID 升序，成员按 ID 升序）。
    /// - 每个游戏日：年龄加一天（只对在世者）；健康与体力被限制在 0 到 MaxVital 之内。
    ///   目前没有任何东西会改变健康与体力：食物、疾病、出生、死亡、婚姻、迁移、记忆与规约都还没有。
    /// - 不读取 PlayerView / OracleView，也不读取气候、水、土地：人口目前与环境没有耦合。
    /// 全部整数运算，不使用 System.Random，不使用浮点。
    /// </summary>
    public sealed class PopulationModel
    {
        /// <summary>健康、体力、技能的上限（0 到 1000 的相对量，与肥力、湿度、植被的约定一致）。技术常量。</summary>
        public const int MaxVital = 1000;

        /// <summary>未分配工作。真正的工作 ID 从 1 开始，工作系统出现之后才会分配。</summary>
        public const int NoJob = 0;

        // 键控随机的流编号（a 参数）：每个流内用 b 区分第几个人或第几个家户
        private const int StreamCount = 0;
        private const int StreamAgeYears = 1;
        private const int StreamAgeDays = 2;
        private const int StreamHealth = 3;
        private const int StreamStamina = 4;
        private const int StreamSkill = 5;
        private const int StreamHouseholdSize = 6;

        private readonly PopulationParams _p;

        private int _skillCount;
        private int _nextPersonId;
        private int _nextHouseholdId;
        private int _count;
        private int _born;
        private readonly int _reserve;
        private int _householdCount;
        private readonly int _initialHouseholds; // K4：开局家户数（由种子与参数决定，不存档；读档时校验家户数不少于它）

        /// <summary>K4（DD-014）：家户 ID 的上限（存档校验与扩容的硬上限）。家户只增不删，ID 永不复用。</summary>
        public const int MaxHouseholds = 4096;

        private int[] _alive;
        private int[] _ageDays;
        private int[] _health;
        private int[] _stamina;
        private int[] _household;
        private int[] _job;
        private int[] _skills;

        // 家户成员：householdId h 的成员是 _members[_memberStart[h - 1] .. _memberStart[h] - 1]，人 ID 升序
        private int[] _memberStart;
        private int[] _members;

        public PopulationModel(ulong seed, PopulationParams parameters)
            : this(seed, parameters, 0)
        {
        }

        /// <summary>
        /// 带预留出生位的构造：在初始人口之后再预留 reserve 个未出生的位置（PersonCount 包含它们，各系统按它定数组大小；BornCount 才是已出生的人数）。
        /// reserve 为 0 与旧行为完全一致。
        /// </summary>
        public PopulationModel(ulong seed, PopulationParams parameters, int reserve)
        {
            if (reserve < 0 || reserve > 4096) throw new ArgumentOutOfRangeException("reserve");
            _reserve = reserve;
            if (parameters == null) throw new ArgumentNullException("parameters");
            parameters.Validate();
            _p = parameters;
            _skillCount = parameters.SkillCount;

            _count = parameters.CountMin + Rng.Roll(seed, RngDomain.Population, StreamCount, 0, parameters.CountMax - parameters.CountMin + 1);
            _born = _count;
            int slots = _count + reserve;
            _alive = new int[slots];
            _ageDays = new int[slots];
            _health = new int[slots];
            _stamina = new int[slots];
            _household = new int[slots];
            _job = new int[slots];
            _skills = new int[slots * _skillCount];

            for (int i = 0; i < _born; i++)
            {
                _alive[i] = 1;
                int years = parameters.AgeMinYears + Rng.Roll(seed, RngDomain.Population, StreamAgeYears, i, parameters.AgeMaxYears - parameters.AgeMinYears + 1);
                int days = Rng.Roll(seed, RngDomain.Population, StreamAgeDays, i, ClimateDaysPerYear);
                _ageDays[i] = years * ClimateDaysPerYear + days;
                _health[i] = parameters.HealthMin + Rng.Roll(seed, RngDomain.Population, StreamHealth, i, parameters.HealthMax - parameters.HealthMin + 1);
                _stamina[i] = parameters.StaminaMin + Rng.Roll(seed, RngDomain.Population, StreamStamina, i, parameters.StaminaMax - parameters.StaminaMin + 1);
                _job[i] = NoJob;
                for (int k = 0; k < _skillCount; k++)
                {
                    _skills[i * _skillCount + k] = parameters.SkillMin
                        + Rng.Roll(seed, RngDomain.Population, StreamSkill, i * _skillCount + k, parameters.SkillMax - parameters.SkillMin + 1);
                }
            }

            // 家户：按人 ID 升序依次分组；每个家户的大小在 [size_min, size_max] 里取，最后一个家户取剩下的人（可能小于 size_min，但不会大于 size_max）
            int[] starts = new int[_born + 1];
            int households = 0;
            int person = 0;
            while (person < _born)
            {
                int size = parameters.HouseholdSizeMin
                    + Rng.Roll(seed, RngDomain.Population, StreamHouseholdSize, households, parameters.HouseholdSizeMax - parameters.HouseholdSizeMin + 1);
                int remaining = _born - person;
                if (size > remaining) size = remaining;
                starts[households] = person;
                for (int i = 0; i < size; i++) _household[person + i] = households + 1;
                person += size;
                households++;
            }
            starts[households] = _born;
            _householdCount = households;
            _memberStart = new int[households + 1];
            for (int h = 0; h <= households; h++) _memberStart[h] = starts[h];
            _members = new int[slots];
            for (int i = 0; i < _born; i++) _members[i] = i + 1;
            _count = slots;

            _nextPersonId = _born + 1;
            _nextHouseholdId = _householdCount + 1;
            _initialHouseholds = _householdCount;
        }

        /// <summary>K4：开局家户数。ID 1..InitialHouseholdCount 是开局家户，之后的是运行中新建的家户。</summary>
        public int InitialHouseholdCount { get { return _initialHouseholds; } }

        private const int ClimateDaysPerYear = 360;

        /// <summary>人的位置总数（含预留的未出生位置）；各系统按它定数组大小。IsAlive 对未出生的位置返回 false。</summary>
        public int PersonCount { get { return _count; } }

        /// <summary>已经出生的人数（初始人口加上出生的人；死亡的人仍计入）。没有预留位置时等于 PersonCount。</summary>
        public int BornCount { get { return _born; } }

        /// <summary>预留的出生位总数。</summary>
        public int ReservedSlots { get { return _reserve; } }
        public int HouseholdCount { get { return _householdCount; } }
        public int NextPersonId { get { return _nextPersonId; } }
        public int NextHouseholdId { get { return _nextHouseholdId; } }
        public int SkillCount { get { return _skillCount; } }

        /// <summary>在世的人数（目前没有死亡，所以等于 PersonCount）。</summary>
        public int AliveCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < _count; i++) n += _alive[i];
                return n;
            }
        }

        private int Index(int personId)
        {
            if (personId < 1 || personId > _count) throw new ArgumentOutOfRangeException("personId");
            return personId - 1;
        }

        private void CheckHousehold(int householdId)
        {
            if (householdId < 1 || householdId > _householdCount) throw new ArgumentOutOfRangeException("householdId");
        }

        public bool IsAlive(int personId) { return _alive[Index(personId)] == 1; }
        public int AgeDays(int personId) { return _ageDays[Index(personId)]; }
        public int Health(int personId) { return _health[Index(personId)]; }
        public int Stamina(int personId) { return _stamina[Index(personId)]; }
        public int HouseholdOf(int personId) { return _household[Index(personId)]; }
        public int JobOf(int personId) { return _job[Index(personId)]; }

        public int Skill(int personId, int skill)
        {
            if (skill < 0 || skill >= _skillCount) throw new ArgumentOutOfRangeException("skill");
            return _skills[Index(personId) * _skillCount + skill];
        }

        public int HouseholdMemberCount(int householdId)
        {
            CheckHousehold(householdId);
            return _memberStart[householdId] - _memberStart[householdId - 1];
        }

        /// <summary>家户的第 index 个成员的人 ID（成员按人 ID 升序）。</summary>
        public int HouseholdMemberAt(int householdId, int index)
        {
            CheckHousehold(householdId);
            if (index < 0 || index >= HouseholdMemberCount(householdId)) throw new ArgumentOutOfRangeException("index");
            return _members[_memberStart[householdId - 1] + index];
        }

        /// <summary>
        /// K1（DD-010）：同住的人 = 同一家户的在世成员（不含自己，ID 升序）。这是从家户成员派生的同住关系，不代表亲属。
        /// </summary>
        public int[] Housemates(int personId)
        {
            int h = HouseholdOf(personId);
            if (h == 0) return new int[0];
            int members = HouseholdMemberCount(h);
            int n = 0;
            for (int i = 0; i < members; i++) { int id = HouseholdMemberAt(h, i); if (id != personId && IsAlive(id)) n++; }
            int[] result = new int[n];
            n = 0;
            for (int i = 0; i < members; i++) { int id = HouseholdMemberAt(h, i); if (id != personId && IsAlive(id)) result[n++] = id; }
            return result;
        }

        /// <summary>推进一个游戏日：在世者的年龄加一天；健康与体力限制在 0 到 MaxVital 之内。</summary>
        public void StepDay()
        {
            for (int i = 0; i < _count; i++)
            {
                if (_alive[i] != 1) continue;
                if (_ageDays[i] < int.MaxValue) _ageDays[i]++;
                _health[i] = Clamp(_health[i]);
                _stamina[i] = Clamp(_stamina[i]);
            }
        }

        /// <summary>
        /// 健康增减（S3c 的健康系统通过它改变健康）：只对在世者生效，结果限制在 0 到 MaxVital。
        /// internal：只有 Core 里的系统可以调用，视图与表现层碰不到。
        /// </summary>
        internal void AddHealth(int personId, int delta)
        {
            int index = Index(personId);
            if (_alive[index] != 1) return;
            long value = (long)_health[index] + delta;
            if (value < 0) value = 0;
            if (value > MaxVital) value = MaxVital;
            _health[index] = (int)value;
        }

        /// <summary>
        /// 工作分配（S5 的劳动力系统通过它改变在世者的工作；NoJob 表示未分配）。
        /// internal：只有 Core 里的系统可以调用，视图与表现层碰不到。
        /// </summary>
        internal void SetJob(int personId, int job)
        {
            int index = Index(personId);
            if (job < 0) throw new ArgumentOutOfRangeException("job");
            if (_alive[index] != 1) return;
            _job[index] = job;
        }

        /// <summary>
        /// 技能成长（S6 的教育系统通过它提高技能）：只对在世者生效，结果限制在 0 到 limit（limit 不超过 MaxVital）。已经不低于 limit 的技能不变（不会被压低）。
        /// internal：只有 Core 里的系统可以调用。返回实际增加的点数。
        /// </summary>
        internal int AddSkill(int personId, int skill, int delta, int limit)
        {
            if (skill < 0 || skill >= _skillCount) throw new ArgumentOutOfRangeException("skill");
            int index = Index(personId);
            if (_alive[index] != 1 || delta <= 0) return 0;
            if (limit > MaxVital) limit = MaxVital;
            int at = index * _skillCount + skill;
            int current = _skills[at];
            if (current >= limit) return 0;
            long value = (long)current + delta;
            if (value > limit) value = limit;
            _skills[at] = (int)value;
            return (int)value - current;
        }

        /// <summary>
        /// S11.3 技能遗忘：把技能降低 delta 点（不低于 0），只对在世者生效。internal：只有 Core 里的 S11 技能保持系统调用它。
        /// 返回实际降低的点数。不改变存档格式。
        /// </summary>
        internal int ReduceSkill(int personId, int skill, int delta)
        {
            if (skill < 0 || skill >= _skillCount) throw new ArgumentOutOfRangeException("skill");
            int index = Index(personId);
            if (_alive[index] != 1 || delta <= 0) return 0;
            int at = index * _skillCount + skill;
            int current = _skills[at];
            int value = current - delta;
            if (value < 0) value = 0;
            _skills[at] = value;
            return current - value;
        }

        /// <summary>
        /// 出生（S7 的生命周期系统通过它添加新生儿）：占用下一个预留位，年龄 0，加入家户 householdId，没有工作，技能全 0。
        /// 返回新生儿的人 ID；没有预留位或家户非法时抛异常。internal：只有 Core 里的系统可以调用。
        /// </summary>
        internal int Birth(int householdId, int health, int stamina)
        {
            if (_born >= _count) throw new InvalidOperationException("没有可用的出生位");
            CheckHousehold(householdId);
            if (health < 0 || health > MaxVital || stamina < 0 || stamina > MaxVital) throw new ArgumentOutOfRangeException("health");
            int i = _born;
            _alive[i] = 1;
            _ageDays[i] = 0;
            _health[i] = health;
            _stamina[i] = stamina;
            _household[i] = householdId;
            _job[i] = NoJob;
            for (int k = 0; k < _skillCount; k++) _skills[i * _skillCount + k] = 0;
            _born++;
            _nextPersonId = _born + 1;
            RebuildMembers();
            return i + 1;
        }

        /// <summary>
        /// S9：外来者落户。占用下一个预留位，指定年龄与健康、体力与技能（技能数必须等于 SkillCount），加入已有家户 householdId，没有工作。
        /// 返回新人 ID；没有预留位、家户或数值非法时抛异常。internal：只有 Core 里的系统可以调用。
        /// </summary>
        internal int Immigrate(int householdId, int ageDays, int health, int stamina, int[] skills)
        {
            if (skills == null || skills.Length != _skillCount) throw new ArgumentException("技能数量不对");
            if (_born >= _count) throw new InvalidOperationException("没有可用的落户位");
            CheckHousehold(householdId);
            if (ageDays < 0 || health < 0 || health > MaxVital || stamina < 0 || stamina > MaxVital) throw new ArgumentOutOfRangeException("health");
            int i = _born;
            _alive[i] = 1;
            _ageDays[i] = ageDays;
            _health[i] = health;
            _stamina[i] = stamina;
            _household[i] = householdId;
            _job[i] = NoJob;
            for (int k = 0; k < _skillCount; k++) _skills[i * _skillCount + k] = Clamp(skills[k]);
            _born++;
            _nextPersonId = _born + 1;
            RebuildMembers();
            return i + 1;
        }

        /// <summary>死亡：不再在世，工作清空。人仍留在家户成员表里（成员表是历史，不删人）。internal。</summary>
        internal void Kill(int personId)
        {
            int index = Index(personId);
            _alive[index] = 0;
            _job[index] = NoJob;
        }

        /// <summary>
        /// K4（DD-014）：新建一个空家户，返回它的 ID（= NextHouseholdId，单调递增、永不复用、不重排）。
        /// 只改变家户数与成员索引；不移动任何人。其他按家户索引的系统由 PopulationSystem.CreateHousehold 统一扩容。internal。
        /// </summary>
        internal int AddHousehold()
        {
            if (_householdCount >= MaxHouseholds) throw new InvalidOperationException("家户数已达上限 " + MaxHouseholds);
            int id = _nextHouseholdId;
            _householdCount = id;
            _nextHouseholdId = id + 1;
            RebuildMembers();
            return id;
        }

        /// <summary>把在世的人换到另一个家户（孤儿收养用）。internal。</summary>
        internal void MoveToHousehold(int personId, int householdId)
        {
            int index = Index(personId);
            CheckHousehold(householdId);
            if (_alive[index] != 1) return;
            _household[index] = householdId;
            RebuildMembers();
        }

        /// <summary>
        /// K2.1（DD-012）：开局家户重组。只改变"人 → 家户"，家户数不变；每个已出生的人必须分到 1..HouseholdCount，每个家户至少 1 人。
        /// 只能在开局（没有任何人出生或死亡之前）由初始家庭生成调用。internal。
        /// </summary>
        internal void RecomposeInitialHouseholds(int[] householdOf)
        {
            if (householdOf == null || householdOf.Length != _count) throw new ArgumentException("家户分配的长度不对");
            int[] size = new int[_householdCount + 1];
            for (int i = 0; i < _born; i++)
            {
                int h = householdOf[i];
                if (_alive[i] != 1) throw new InvalidOperationException("开局家户重组时不能有已死亡的人");
                if (h < 1 || h > _householdCount) throw new ArgumentException("人 " + (i + 1) + " 的家户非法: " + h);
                size[h]++;
            }
            for (int h = 1; h <= _householdCount; h++) if (size[h] == 0) throw new ArgumentException("家户 " + h + " 没有成员");
            for (int i = 0; i < _born; i++) _household[i] = householdOf[i];
            RebuildMembers();
        }

        /// <summary>按每个已出生者的家户重建成员表（人 ID 升序）。</summary>
        private void RebuildMembers()
        {
            int[] starts = new int[_householdCount + 1];
            for (int i = 0; i < _born; i++) starts[_household[i]]++;
            for (int h = 1; h <= _householdCount; h++) starts[h] += starts[h - 1];
            int[] fill = new int[_householdCount];
            int[] members = new int[_count];
            for (int i = 0; i < _born; i++)
            {
                int h = _household[i] - 1;
                members[starts[h] + fill[h]] = i + 1;
                fill[h]++;
            }
            _memberStart = starts;
            _members = members;
        }

        private static int Clamp(int value)
        {
            if (value < 0) return 0;
            if (value > MaxVital) return MaxVital;
            return value;
        }

        /// <summary>人口摘要（FNV-1a 64）：对全部人口状态的序列化字节做哈希，字节布局与存档里的人口段相同。</summary>
        public ulong Digest()
        {
            HashSerializer hasher = new HashSerializer();
            Serialize(hasher);
            return hasher.Hash;
        }

        /// <summary>
        /// 对称序列化全部人口状态。读模式下校验全部不变量（ID 连续、取值范围、成员关系双向一致），
        /// 校验通过后才整体替换当前状态；任何不一致都抛 InvalidDataException。
        /// </summary>
        public void Serialize(ISerializer s)
        {
            int skillCount = _skillCount;
            int nextPerson = _nextPersonId;
            int nextHousehold = _nextHouseholdId;
            int count = _count;
            s.Serialize(ref skillCount);
            s.Serialize(ref nextPerson);
            s.Serialize(ref nextHousehold);
            s.Serialize(ref count);
            int born = _born;
            if (_reserve > 0) s.Serialize(ref born);

            bool reading = s.IsReading;
            if (reading)
            {
                if (skillCount != _p.SkillCount) throw new InvalidDataException("人口存档的技能数量与当前参数不一致: " + skillCount);
                if (count < 0 || count > PopulationParams.MaxSupportedPopulation) throw new InvalidDataException("人口数量非法: " + count);
                if (_reserve == 0) born = count;
                else if (count != _count || born < 0 || born > count) throw new InvalidDataException("人口存档的位置数或已出生人数非法: " + count + "/" + born);
                if (nextPerson != born + 1) throw new InvalidDataException("下一个人的 ID 必须等于已出生人数加一（目前没有人被移除）");
            }

            int[] alive = reading ? new int[count] : _alive;
            int[] age = reading ? new int[count] : _ageDays;
            int[] health = reading ? new int[count] : _health;
            int[] stamina = reading ? new int[count] : _stamina;
            int[] household = reading ? new int[count] : _household;
            int[] job = reading ? new int[count] : _job;
            int[] skills = reading ? new int[count * skillCount] : _skills;

            for (int i = 0; i < count; i++)
            {
                s.Serialize(ref alive[i]);
                s.Serialize(ref age[i]);
                s.Serialize(ref health[i]);
                s.Serialize(ref stamina[i]);
                s.Serialize(ref household[i]);
                s.Serialize(ref job[i]);
                for (int k = 0; k < skillCount; k++) s.Serialize(ref skills[i * skillCount + k]);
                if (reading)
                {
                    if (alive[i] != 0 && alive[i] != 1) throw new InvalidDataException("alive 必须是 0 或 1: 人 " + (i + 1));
                    if (i >= born && (alive[i] != 0 || household[i] != 0 || job[i] != 0)) throw new InvalidDataException("未出生的位置必须是空的: 人 " + (i + 1));
                    if (_reserve > 0 && alive[i] == 0 && job[i] != 0) throw new InvalidDataException("不在世的人不能有工作: 人 " + (i + 1));
                    if (age[i] < 0) throw new InvalidDataException("年龄为负: 人 " + (i + 1));
                    if (health[i] < 0 || health[i] > MaxVital || stamina[i] < 0 || stamina[i] > MaxVital) throw new InvalidDataException("健康或体力超出 0 到 " + MaxVital + ": 人 " + (i + 1));
                    if (job[i] < 0) throw new InvalidDataException("工作 ID 为负: 人 " + (i + 1));
                    for (int k = 0; k < skillCount; k++)
                    {
                        int value = skills[i * skillCount + k];
                        if (value < 0 || value > MaxVital) throw new InvalidDataException("技能超出 0 到 " + MaxVital + ": 人 " + (i + 1));
                    }
                }
            }

            int households = _householdCount;
            s.Serialize(ref households);
            if (reading)
            {
                // K4：家户可以多于人员位（新建的家户可以是空的），上限是 MaxHouseholds；开局家户永不删除
                if (households < _initialHouseholds || households > MaxHouseholds) throw new InvalidDataException("家户数量非法: " + households);
                if (nextHousehold != households + 1) throw new InvalidDataException("下一个家户的 ID 必须等于家户数加一（目前没有家户被移除）");
            }

            int[] starts = reading ? new int[households + 1] : _memberStart;
            int[] members = reading ? new int[count] : _members;
            int total = 0;
            for (int h = 0; h < households; h++)
            {
                int memberCount = reading ? 0 : starts[h + 1] - starts[h];
                s.Serialize(ref memberCount);
                if (reading)
                {
                    // 空家户（0 个成员）只可能由孤儿收养 MoveToHousehold 产生：全员在世、全部被移走（死者会留在成员表）。
                    // 家户不删除、不重新编号（事件、故事、规范都按家户 ID 引用它），所以有生命周期（预留位 > 0）的链路里它是合法的历史状态。
                    // 没有预留位的 S3a 链路没有任何移动成员的途径，仍要求每户至少 1 人。见 ADR-0030 附录 B。
                    // K4：运行中新建的家户（ID > 开局家户数）一开始就是空的，任何链路里都合法。
                    int minMembers = (_reserve > 0 || h >= _initialHouseholds) ? 0 : 1;
                    if (memberCount < minMembers || total + memberCount > count) throw new InvalidDataException("家户成员数量非法: 家户 " + (h + 1));
                    starts[h] = total;
                }
                int previous = 0;
                for (int m = 0; m < memberCount; m++)
                {
                    int id = reading ? 0 : members[starts[h] + m];
                    s.Serialize(ref id);
                    if (reading)
                    {
                        if (id <= previous || id > count) throw new InvalidDataException("家户成员必须是升序且存在的人 ID: 家户 " + (h + 1));
                        if (household[id - 1] != h + 1) throw new InvalidDataException("人 " + id + " 的家户与成员列表不一致");
                        members[total + m] = id;
                        previous = id;
                    }
                }
                total += memberCount;
            }

            if (!reading) return;
            if (total != born) throw new InvalidDataException("家户成员总数与已出生人数不一致");
            starts[households] = total;

            _count = count;
            _born = born;
            _nextPersonId = nextPerson;
            _nextHouseholdId = nextHousehold;
            _householdCount = households;
            _skillCount = skillCount;
            _alive = alive;
            _ageDays = age;
            _health = health;
            _stamina = stamina;
            _household = household;
            _job = job;
            _skills = skills;
            _memberStart = starts;
            _members = members;
        }
    }
}
