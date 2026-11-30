using System;
using System.IO;
using Colony.Core.Education;
using Colony.Core.Kernel;
using Colony.Core.Population;

namespace Colony.Core.Talent
{
    /// <summary>
    /// S11.1 人才系统。排在生产链路最后（外部世界之后），因此当天的新生儿与落户者在当天结束时完成先天判定；
    /// 教育系统在次日通过钩子读取（S6 链路顺序不变）。
    /// Attach 时：判定初始幸存者，并把 Speed / Ceiling / Teaching 三个钩子接入教育模型。
    /// 不处理任何命令（S11.1 没有新的玩家命令）。
    /// </summary>
    public sealed class TalentSystem : ISystem
    {
        private readonly TalentParams _params;
        private readonly PopulationSystem _population;
        private readonly EducationSystem _education;
        private TalentModel _model;

        public TalentSystem(TalentParams parameters, PopulationSystem population, EducationSystem education)
        {
            if (parameters == null) throw new ArgumentNullException("parameters");
            if (population == null) throw new ArgumentNullException("population");
            if (education == null) throw new ArgumentNullException("education");
            parameters.Validate();
            _params = parameters;
            _population = population;
            _education = education;
        }

        public string Name { get { return "talent"; } }
        public TalentModel Model { get { return _model; } }
        public TalentParams Parameters { get { return _params; } }

        public void Attach(SimContext context)
        {
            if (_population.Model == null || _education.Model == null)
                throw new InvalidOperationException("人才系统必须排在人口与教育系统之后");
            _model = new TalentModel(context.Seed, _params, _population.Model, _education.Parameters.SkillCap);
            _model.JudgeNewPeople(0);
            TalentModel model = _model;
            _education.Model.SetTalentHooks(model.LearnPermille, model.SkillCapOf, model.TeachPermille);
            context.Player.Register(new TalentPlayerView(this));
            context.Oracle.Register(new TalentOracleView(this));
        }

        public void Update(SimContext context)
        {
            int ticksPerDay = context.Config.TicksPerDay;
            if (context.Tick % ticksPerDay != 0) return;
            _model.JudgeNewPeople((int)(context.Tick / ticksPerDay));
        }

        public bool TryHandle(ICommand command, SimContext context)
        {
            return false;
        }

        public void Serialize(ISerializer s)
        {
            ulong fingerprint = _params.Fingerprint();
            s.Serialize(ref fingerprint);
            if (s.IsReading && fingerprint != _params.Fingerprint())
                throw new InvalidDataException("人才参数与存档不一致：存档来自另一套人才参数");
            _model.Serialize(s);
        }
    }

    /// <summary>
    /// 玩家可知（S11.1 设计决定：聪明能力对玩家可见，符合"困难可读"）：谁是聪明人才、在世聪明人才人数。
    /// 不暴露判定随机、参数幅度。
    /// </summary>
    public sealed class TalentPlayerView
    {
        private readonly TalentSystem _system;

        internal TalentPlayerView(TalentSystem system)
        {
            _system = system;
        }

        public bool IsTalented(int personId) { return _system.Model.IsTalented(personId); }
        public int TalentedAlive { get { return _system.Model.TalentedAlive; } }
    }

    /// <summary>真相视图：类型（先天/后天）、获得日、已判定人数、三项作用的实际倍率。</summary>
    public sealed class TalentOracleView
    {
        private readonly TalentSystem _system;

        internal TalentOracleView(TalentSystem system)
        {
            _system = system;
        }

        public byte KindOf(int personId) { return _system.Model.KindOf(personId); }
        public bool IsTalented(int personId) { return _system.Model.IsTalented(personId); }
        public int AcquiredDay(int personId) { return _system.Model.AcquiredDay(personId); }
        public int JudgedCount { get { return _system.Model.JudgedCount; } }
        public int TalentedAlive { get { return _system.Model.TalentedAlive; } }
        public int InnateAlive { get { return _system.Model.InnateAlive; } }
        public int LearnPermille(int personId) { return _system.Model.LearnPermille(personId); }
        public int SkillCapOf(int personId) { return _system.Model.SkillCapOf(personId); }
        public int TeachPermille(int personId) { return _system.Model.TeachPermille(personId); }
        public ulong Digest() { return _system.Model.Digest(); }
    }
}
