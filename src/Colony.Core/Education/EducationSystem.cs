using System;
using System.IO;
using Colony.Core.Kernel;
using Colony.Core.Needs;
using Colony.Core.Population;
using Colony.Core.Spatial;
using Colony.Core.Workforce;
using Colony.Core.Workshop;

namespace Colony.Core.Education
{
    /// <summary>命令：设置教育政策（TypeId 34）：是否开启（0/1）、授课强度（千分比）、教育优先级（1 到 100，数字小于它的岗位不出教师）、同时授课人数上限（千分比）。任何一项非法就整条忽略并计数。</summary>
    public sealed class SetEducationPolicyCommand : ICommand
    {
        public const int Id = 34;
        public int Enabled;
        public int Intensity;
        public int Priority;
        public int CapPermille;

        public SetEducationPolicyCommand() { }

        public SetEducationPolicyCommand(int enabled, int intensity, int priority, int capPermille)
        {
            Enabled = enabled;
            Intensity = intensity;
            Priority = priority;
            CapPermille = capPermille;
        }

        public int TypeId { get { return Id; } }

        public void Serialize(ISerializer s)
        {
            s.Serialize(ref Enabled);
            s.Serialize(ref Intensity);
            s.Serialize(ref Priority);
            s.Serialize(ref CapPermille);
        }
    }

    /// <summary>
    /// 教育系统：排在劳动力系统之后（劳动力之后每日先结算上一份安排的学习、再安排下一份）。
    /// Attach 时把授课与带徒的产能损失接进劳动力（岗位效用扣分、农事劳动池）和工坊（班组过滤）。需要空间系统。
    /// </summary>
    public sealed class EducationSystem : ISystem
    {
        private readonly EducationParams _params;
        private readonly PopulationSystem _population;
        private readonly NeedsSystem _needs;
        private readonly WorkforceSystem _workforce;
        private readonly WorkshopSystem _workshop;
        private readonly SpatialSystem _spatial;
        private EducationModel _model;

        public EducationSystem(EducationParams parameters, PopulationSystem population, NeedsSystem needs, WorkforceSystem workforce, WorkshopSystem workshop, SpatialSystem spatial)
        {
            if (parameters == null) throw new ArgumentNullException("parameters");
            if (population == null) throw new ArgumentNullException("population");
            if (needs == null) throw new ArgumentNullException("needs");
            if (workforce == null) throw new ArgumentNullException("workforce");
            if (workshop == null) throw new ArgumentNullException("workshop");
            if (spatial == null) throw new ArgumentNullException("spatial");
            parameters.Validate();
            _params = parameters;
            _population = population;
            _needs = needs;
            _workforce = workforce;
            _workshop = workshop;
            _spatial = spatial;
        }

        public string Name { get { return "education"; } }
        public EducationModel Model { get { return _model; } }
        public EducationParams Parameters { get { return _params; } }

        public static void RegisterCommands(CommandRegistry registry)
        {
            if (registry == null) throw new ArgumentNullException("registry");
            registry.Register(SetEducationPolicyCommand.Id, delegate { return new SetEducationPolicyCommand(); });
        }

        public void Attach(SimContext context)
        {
            if (_population.Model == null || _needs.Model == null || _workforce.Model == null || _workshop.Model == null || _spatial.Model == null)
                throw new InvalidOperationException("教育系统必须排在人口、空间、需求、工坊、劳动力系统之后");
            _model = new EducationModel(_params, _population.Model, _needs.Model, _workforce.Model, _spatial.Model);
            _workforce.Model.SetEducation(_model, _params.CapacityWeight);
            EducationModel model = _model;
            _workshop.CrewFilter = delegate (int person) { return model.CanCrew(person); };
            context.Player.Register(new EducationPlayerView(this));
            context.Oracle.Register(new EducationOracleView(this));
        }

        public void Update(SimContext context)
        {
            if (context.Tick % context.Config.TicksPerDay != 0) return;
            _model.StepDay();
        }

        public bool TryHandle(ICommand command, SimContext context)
        {
            SetEducationPolicyCommand policy = command as SetEducationPolicyCommand;
            if (policy == null) return false;
            _model.SetPolicy(policy.Enabled, policy.Intensity, policy.Priority, policy.CapPermille);
            return true;
        }

        public void Serialize(ISerializer s)
        {
            ulong fingerprint = _params.Fingerprint();
            s.Serialize(ref fingerprint);
            if (s.IsReading && fingerprint != _params.Fingerprint())
                throw new InvalidDataException("教育参数与存档不一致：存档来自另一套教育参数");
            _model.Serialize(s);
        }
    }

    /// <summary>玩家可知（刻意粗略）：自己设的政策，以及现在有没有人在授课、有没有人在学（三档）。不暴露谁在教谁、技能值与进度。</summary>
    public sealed class EducationPlayerView
    {
        public const int BandNone = 0;
        public const int BandSome = 1;
        public const int BandMany = 2;

        private readonly EducationSystem _system;

        internal EducationPlayerView(EducationSystem system)
        {
            _system = system;
        }

        public bool Enabled { get { return _system.Model.Enabled; } }
        public int Intensity { get { return _system.Model.Intensity; } }
        public int Priority { get { return _system.Model.Priority; } }
        public int CapPermille { get { return _system.Model.CapPermille; } }

        private static int Band(int count) { return count == 0 ? BandNone : (count < 3 ? BandSome : BandMany); }

        public int TeachingBand { get { return Band(_system.Model.TeacherCount); } }
        public int LearningBand { get { return Band(_system.Model.StudentCount + _system.Model.ApprenticeCount); } }
    }

    /// <summary>真相视图：政策、每个人的教师/学生/学徒状态与进度、产能、累计成长与机会成本、决策与原因诊断。</summary>
    public sealed class EducationOracleView
    {
        private readonly EducationSystem _system;

        internal EducationOracleView(EducationSystem system)
        {
            _system = system;
        }

        private EducationModel M { get { return _system.Model; } }

        public bool Enabled { get { return M.Enabled; } }
        public int Intensity { get { return M.Intensity; } }
        public int Priority { get { return M.Priority; } }
        public int CapPermille { get { return M.CapPermille; } }
        public int Rejected { get { return M.Rejected; } }
        public int ProcessedDays { get { return M.ProcessedDays; } }
        public int TeacherCount { get { return M.TeacherCount; } }
        public int StudentCount { get { return M.StudentCount; } }
        public int ApprenticeCount { get { return M.ApprenticeCount; } }
        public long GainedBy(int source) { return M.GainedBy(source); }
        public long LostCapacityPermille { get { return M.LostCapacityPermille; } }
        public long TeacherDays { get { return M.TeacherDays; } }
        public int Capacity(int person) { return M.Capacity(person); }
        public bool CanCrew(int person) { return M.CanCrew(person); }
        public int ApprenticeWorkPermille(int job) { return M.ApprenticeWorkPermille(job); }
        public int TeachingSkill(int person) { return M.TeachingSkill(person); }
        public int TeachingShare(int person) { return M.TeachingShare(person); }
        public int Load(int person) { return M.Load(person); }
        public int MentorOf(int person) { return M.MentorOf(person); }
        public int ApprenticeSkill(int person) { return M.ApprenticeSkill(person); }
        public int AttendingSkill(int person) { return M.AttendingSkill(person); }
        public int AttendingTeacher(int person) { return M.AttendingTeacher(person); }
        public int MenteeCount(int person) { return M.MenteeCount(person); }
        public int Progress(int person, int skill) { return M.Progress(person, skill); }
        public int Interest(int person) { return M.Interest(person); }
        public int TeacherReason(int person) { return M.TeacherReason(person); }
        public int LearnerReason(int person) { return M.LearnerReason(person); }
        public int LastGain(int person) { return M.LastGain(person); }
        public int LastGainSource(int person) { return M.LastGainSource(person); }
        public int LastGainSkill(int person) { return M.LastGainSkill(person); }
        public int DecisionCount { get { return M.DecisionCount; } }
        public int DecisionKind(int i) { return M.DecisionKind(i); }
        public int DecisionPerson(int i) { return M.DecisionPerson(i); }
        public int DecisionSkill(int i) { return M.DecisionSkill(i); }
        public int DecisionOther(int i) { return M.DecisionOther(i); }
        public long DecisionScore(int i) { return M.DecisionScore(i); }
        public int DecisionDistance(int i) { return M.DecisionDistance(i); }
        public int DecisionExtra(int i) { return M.DecisionExtra(i); }
        public int DecisionRunnerUp(int i) { return M.DecisionRunnerUp(i); }
        public long DecisionRunnerUpScore(int i) { return M.DecisionRunnerUpScore(i); }
        public ulong Digest() { return M.Digest(); }
    }
}
