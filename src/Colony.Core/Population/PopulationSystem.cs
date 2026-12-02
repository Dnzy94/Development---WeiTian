using System;
using System.Collections.Generic;
using System.IO;
using Colony.Core.Kernel;

namespace Colony.Core.Population
{
    /// <summary>
    /// 人口系统：把 PopulationModel 接进 Simulation。
    /// - 与环境系统（气候、水、土地）没有耦合，也不读取 PlayerView / OracleView；可以放在系统列表的任何位置（约定放在环境系统之后）。
    /// - 每天的第一个 tick（tick % TicksPerDay == 0）推进一个游戏日：与 TicksPerDay 无关，同一个游戏日的结果相同。
    /// - 初始人口由 (种子, 参数) 在 Attach 时一次生成。
    /// - 存档写入：人口参数指纹与人口状态。
    /// </summary>
    public sealed class PopulationSystem : ISystem
    {
        private readonly PopulationParams _params;
        private readonly int _reserve;
        private PopulationModel _model;
        private KinshipModel _kinship;
        private FamilyParams _family;
        private FamilyReport _familyReport;
        private SimContext _context;
        private readonly List<IHouseholdState> _householdStates = new List<IHouseholdState>(); // K4：按家户索引的状态，按注册（= Attach）顺序

        public PopulationSystem(PopulationParams parameters)
            : this(parameters, 0)
        {
        }

        /// <summary>带预留出生位的构造（S7 的生命周期系统需要）。reserve 为 0 与旧行为一致。</summary>
        public PopulationSystem(PopulationParams parameters, int reserve)
        {
            if (parameters == null) throw new ArgumentNullException("parameters");
            if (reserve < 0 || reserve > 4096) throw new ArgumentOutOfRangeException("reserve");
            parameters.Validate();
            _params = parameters;
            _reserve = reserve;
        }

        public string Name { get { return "population"; } }

        private ulong SaveFingerprint()
        {
            ulong f = _params.Fingerprint();
            if (_family == null) return f;
            HashSerializer h = new HashSerializer();
            h.Serialize(ref f);
            ulong g = _family.Fingerprint();
            h.Serialize(ref g);
            return h.Hash;
        }

        public PopulationModel Model { get { return _model; } }

        /// <summary>K1（DD-010）：居民性别与亲属关系（与家户成员分开；只用居民 ID）。</summary>
        public KinshipModel Kinship { get { return _kinship; } }

        /// <summary>
        /// K2（DD-011）：装配期配置初始家庭生成（Attach 之前）。配置后，Attach 时在现有开局家户内部按年龄与性别建立伴侣与生父母关系；
        /// 不改变任何人的家户、年龄、技能。参数指纹并入人口存档指纹。不配置时与 K1 相同（没有关系）。
        /// </summary>
        public void ConfigureFamily(FamilyParams family)
        {
            if (_model != null) throw new InvalidOperationException("初始家庭必须在 Attach 之前配置");
            if (family == null) throw new ArgumentNullException("family");
            family.Validate();
            _family = family;
        }

        /// <summary>家庭参数（没有配置时为 null）。K3：生命周期系统从这里读伴侣生育概率。</summary>
        public FamilyParams Family { get { return _family; } }

        /// <summary>开局家庭生成的统计（没有配置时为 null；不存档）。</summary>
        public FamilyReport FamilyReport { get { return _familyReport; } }

        public PopulationParams Parameters { get { return _params; } }

        /// <summary>已经推进过的游戏日数（tick 0 尚未处理任何一天时为 0）。</summary>
        public int ProcessedDays
        {
            get
            {
                int ticksPerDay = _context.Config.TicksPerDay;
                return (int)((_context.Tick + ticksPerDay - 1) / ticksPerDay);
            }
        }

        public void Attach(SimContext context)
        {
            _context = context;
            _model = new PopulationModel(context.Seed, _params, _reserve);
            _kinship = new KinshipModel(context.Seed, _model.PersonCount); // 全部人员位（含预留位）的性别由（种子，ID）确定
            if (_family != null) _familyReport = FamilyGenerator.Generate(context.Seed, _model, _kinship, _family); // K2：初始家庭
            context.Player.Register(new PopulationPlayerView(this));
            context.Player.Register(new KinshipPlayerView(this)); // K3：家庭关系是玩家可见的事实
            context.Oracle.Register(new PopulationOracleView(this));
        }

        public void Update(SimContext context)
        {
            if (context.Tick % context.Config.TicksPerDay != 0) return;
            _model.StepDay();
        }

        /// <summary>
        /// K4（DD-014）：按家户索引保存状态的模型在自己的系统 Attach 时注册（只能在 Core 里注册）。
        /// 家户数的唯一权威是 PopulationModel.HouseholdCount；注册者必须在 OnHouseholdCreated 里把自己的家户数据扩到新的家户数。
        /// </summary>
        internal void RegisterHouseholdState(IHouseholdState state)
        {
            if (state == null) throw new ArgumentNullException("state");
            if (_householdStates.Contains(state)) return;
            _householdStates.Add(state);
        }

        /// <summary>
        /// K4（DD-014）：唯一的新建家户入口。分配下一个家户 ID（单调递增、永不复用），家户为空、没有住宅；
        /// 随后按注册顺序通知所有按家户索引的状态把数据扩到新的家户数（初值确定、不改动已有家户的数据）。
        /// 没有玩家命令调用它（K5 分户才会用）；不移动任何人、不改亲属关系、不分配住宅。
        /// </summary>
        public int CreateHousehold()
        {
            if (_model == null) throw new InvalidOperationException("人口系统尚未 Attach");
            int id = _model.AddHousehold();
            for (int i = 0; i < _householdStates.Count; i++) _householdStates[i].OnHouseholdCreated(id);
            return id;
        }

        /// <summary>
        /// K4（DD-014）：把一名在世居民移到另一个已存在的家户（带校验；不实现分户规则）。
        /// 只改"人 → 家户"与成员索引；亲属关系、年龄、技能、岗位不变；已有家户的历史（出生数、故事、规范）留在原家户。
        /// 移动后通知按家户索引的状态（需求立即重算，存档与人口一致）。
        /// </summary>
        public HouseholdMoveResult MoveMemberToHousehold(int personId, int targetHousehold)
        {
            if (_model == null) throw new InvalidOperationException("人口系统尚未 Attach");
            if (personId < 1 || personId > _model.BornCount) return HouseholdMoveResult.InvalidPerson;
            if (!_model.IsAlive(personId)) return HouseholdMoveResult.NotAlive;
            if (targetHousehold < 1 || targetHousehold > _model.HouseholdCount) return HouseholdMoveResult.InvalidHousehold;
            int from = _model.HouseholdOf(personId);
            if (from == targetHousehold) return HouseholdMoveResult.SameHousehold;
            _model.MoveToHousehold(personId, targetHousehold);
            for (int i = 0; i < _householdStates.Count; i++) _householdStates[i].OnMemberMoved(personId, from, targetHousehold);
            return HouseholdMoveResult.Ok;
        }

        public bool TryHandle(ICommand command, SimContext context)
        {
            return false;
        }

        public void Serialize(ISerializer s)
        {
            ulong fingerprint = SaveFingerprint();
            s.Serialize(ref fingerprint);
            if (s.IsReading && fingerprint != SaveFingerprint())
                throw new InvalidDataException("人口参数与存档不一致：存档来自另一套人口参数");
            _model.Serialize(s);
            _kinship.Serialize(s); // K1：性别与亲属关系（K1 之前的存档在这里被明确拒绝）
        }
    }

    /// <summary>K4（DD-014）：MoveMemberToHousehold 的结果。</summary>
    public enum HouseholdMoveResult
    {
        Ok = 0,
        InvalidPerson = 1,   // 不存在或尚未出生
        NotAlive = 2,        // 已死亡或已离开聚落
        InvalidHousehold = 3,
        SameHousehold = 4,
    }

    /// <summary>
    /// K4（DD-014）：按家户索引保存状态的模型。PopulationSystem.CreateHousehold 按注册顺序调用；
    /// 实现必须确定（只依赖家户 ID 与已有状态），并且不改动已有家户的数据。
    /// </summary>
    internal interface IHouseholdState
    {
        /// <summary>家户 householdId（= 新的家户数）刚刚建立：把数据扩到 householdId 个家户并填初值。</summary>
        void OnHouseholdCreated(int householdId);

        /// <summary>一名居民从 from 移到了 to（只有派生数据需要重算；历史不搬）。</summary>
        void OnMemberMoved(int personId, int from, int to);
    }

    /// <summary>K3（DD-013）：玩家可见的家庭关系（伴侣、生父母、子女数）。与家户无关。</summary>
    public sealed class KinshipPlayerView
    {
        private readonly PopulationSystem _system;

        internal KinshipPlayerView(PopulationSystem system)
        {
            _system = system;
        }

        public int ActivePartner(int personId) { return _system.Kinship.ActivePartner(personId); }
        public int[] BiologicalParents(int personId) { return _system.Kinship.BiologicalParents(personId); }
        public int ChildrenCount(int personId) { return _system.Kinship.BiologicalChildren(personId).Length; }
    }

    /// <summary>
    /// 玩家可知：总人口与家户数，以及每个家户住着几个人（日常可见）。
    /// 年龄、健康、体力、技能的精确值与具体到人的信息目前不对玩家暴露：玩家应该知道多少是游戏设计决定，尚未做出，先取最保守的一项。
    /// </summary>
    public sealed class PopulationPlayerView
    {
        private readonly PopulationSystem _system;

        internal PopulationPlayerView(PopulationSystem system)
        {
            _system = system;
        }

        /// <summary>在世的总人数。</summary>
        public int TotalPopulation { get { return _system.Model.AliveCount; } }

        /// <summary>家户数。</summary>
        public int HouseholdCount { get { return _system.Model.HouseholdCount; } }

        /// <summary>某个家户的人数（家户 ID 从 1 开始）。</summary>
        public int HouseholdSize(int householdId)
        {
            return _system.Model.HouseholdMemberCount(householdId);
        }
    }

    /// <summary>真相：每个人与每个家户的精确状态。仅供调试、测试与批量模拟。</summary>
    public sealed class PopulationOracleView
    {
        private readonly PopulationSystem _system;

        internal PopulationOracleView(PopulationSystem system)
        {
            _system = system;
        }

        public int ProcessedDays { get { return _system.ProcessedDays; } }
        public int PersonCount { get { return _system.Model.PersonCount; } }
        public int AliveCount { get { return _system.Model.AliveCount; } }
        public int HouseholdCount { get { return _system.Model.HouseholdCount; } }
        public int NextPersonId { get { return _system.Model.NextPersonId; } }
        public int NextHouseholdId { get { return _system.Model.NextHouseholdId; } }
        public int SkillCount { get { return _system.Model.SkillCount; } }

        public bool IsAlive(int personId) { return _system.Model.IsAlive(personId); }
        public int AgeDays(int personId) { return _system.Model.AgeDays(personId); }
        public int Health(int personId) { return _system.Model.Health(personId); }
        public int Stamina(int personId) { return _system.Model.Stamina(personId); }
        public int HouseholdOf(int personId) { return _system.Model.HouseholdOf(personId); }
        public int JobOf(int personId) { return _system.Model.JobOf(personId); }
        public int Skill(int personId, int skill) { return _system.Model.Skill(personId, skill); }
        public int HouseholdMemberCount(int householdId) { return _system.Model.HouseholdMemberCount(householdId); }
        public int HouseholdMemberAt(int householdId, int index) { return _system.Model.HouseholdMemberAt(householdId, index); }
        public ulong Digest() { return _system.Model.Digest(); }

        // ---------- K1 亲属（DD-010）：与家户无关的查询 ----------
        public int SexOf(int personId) { return _system.Kinship.SexOf(personId); }
        public int[] BiologicalParents(int personId) { return _system.Kinship.BiologicalParents(personId); }
        public int[] BiologicalChildren(int personId) { return _system.Kinship.BiologicalChildren(personId); }
        public int ActivePartner(int personId) { return _system.Kinship.ActivePartner(personId); }
        public int[] Guardians(int personId) { return _system.Kinship.Guardians(personId); }
        public int KinshipRelationCount { get { return _system.Kinship.Count; } }
        public ulong KinshipDigest() { return _system.Kinship.Digest(); }
        /// <summary>同住的人（从家户成员派生：同一家户、在世、不含自己）。同住不代表亲属。</summary>
        public int[] Housemates(int personId) { return _system.Model.Housemates(personId); }
    }
}
