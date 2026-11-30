using System;
using System.Collections.Generic;
using System.IO;
using Colony.Core.Agriculture;
using Colony.Core.Education;
using Colony.Core.Kernel;
using Colony.Core.Population;
using Colony.Core.Talent;
using Colony.Core.Workforce;
using Colony.Core.Workshop;

namespace Colony.Core.Skills
{
    /// <summary>
    /// S11.3 技能保持系统（"skills"）：排在人才系统之后（生产链路第 18 个），每天最后结算一次专业成长与遗忘。
    /// Attach 时接入实践信号（全部来自已有的真实工作）：
    /// - 工坊：班组当天开工的成员（WorkshopModel.SetPracticeObserver）；
    /// - 教育：当天真的授课、听课、跟师傅干活的人（EducationModel.SetRetentionHooks），同时接入"重新学习更快"；
    /// - 农事：包装农业的劳动来源，记下当天提供劳动的农民；当天结束时只有农事劳动确实被消耗（提供 − 剩余 > 0）才算这些农民实践了农业。
    /// 不处理任何命令（S11.3 没有新的玩家命令）。
    /// </summary>
    public sealed class SkillsSystem : ISystem
    {
        private readonly SkillRetentionParams _params;
        private readonly PopulationSystem _population;
        private readonly TalentSystem _talent;
        private readonly EducationSystem _education;
        private readonly WorkshopSystem _workshop;
        private readonly WorkforceSystem _workforce;
        private readonly AgricultureSystem _agriculture;
        private SpecializationModel _model;
        private readonly ApprenticeshipParams _apprentice;
        private readonly FormalEducationParams _formal;
        private readonly BookParams _books;
        private LibraryModel _library;
        private readonly InnovationParams _innovationParams;
        private InnovationModel _innovation;
        // S11.4：今天工坊班组里真的开工的（人, 技能）——派生量，不存档；当天结算后清空
        private bool[] _crewToday = new bool[0];

        // 当天的农事实践候选（派生量，不存档：每天由农业系统的劳动来源重新填写，结算后清空）
        private readonly List<int> _farmers = new List<int>();
        private long _farmSupplied;

        public SkillsSystem(SkillRetentionParams parameters, PopulationSystem population, TalentSystem talent, EducationSystem education,
            WorkshopSystem workshop, WorkforceSystem workforce, AgricultureSystem agriculture)
            : this(parameters, population, talent, education, workshop, workforce, agriculture, null)
        {
        }

        public SkillsSystem(SkillRetentionParams parameters, PopulationSystem population, TalentSystem talent, EducationSystem education,
            WorkshopSystem workshop, WorkforceSystem workforce, AgricultureSystem agriculture, ApprenticeshipParams apprentice)
            : this(parameters, population, talent, education, workshop, workforce, agriculture, apprentice, null)
        {
        }

        public SkillsSystem(SkillRetentionParams parameters, PopulationSystem population, TalentSystem talent, EducationSystem education,
            WorkshopSystem workshop, WorkforceSystem workforce, AgricultureSystem agriculture, ApprenticeshipParams apprentice, FormalEducationParams formal)
            : this(parameters, population, talent, education, workshop, workforce, agriculture, apprentice, formal, null)
        {
        }

        public SkillsSystem(SkillRetentionParams parameters, PopulationSystem population, TalentSystem talent, EducationSystem education,
            WorkshopSystem workshop, WorkforceSystem workforce, AgricultureSystem agriculture, ApprenticeshipParams apprentice, FormalEducationParams formal, BookParams books)
            : this(parameters, population, talent, education, workshop, workforce, agriculture, apprentice, formal, books, null)
        {
        }

        /// <summary>S11.4：apprentice 不为 null 时接入师徒钩子（师傅真实工作、多徒弟递减、工坊学徒协作）；为 null 时与 S11.3 完全相同。</summary>
        /// <summary>S11.5：formal 不为 null 时接入正式教育（学校座位、课程、毕业授予资格）；为 null 时与 S11.4 完全相同。</summary>
        /// <summary>S11.6：books 不为 null 时接入书籍与知识保存（写书、读书、课程辅助）；为 null 时与 S11.5 完全相同。</summary>
        /// <summary>S11.7：innovation 不为 null 时接入创新与工艺改进；为 null 时与 S11.6 完全相同。</summary>
        public SkillsSystem(SkillRetentionParams parameters, PopulationSystem population, TalentSystem talent, EducationSystem education,
            WorkshopSystem workshop, WorkforceSystem workforce, AgricultureSystem agriculture, ApprenticeshipParams apprentice, FormalEducationParams formal, BookParams books,
            InnovationParams innovation)
        {
            if (innovation != null) innovation.Validate();
            _innovationParams = innovation;
            if (books != null) books.Validate();
            _books = books;
            if (apprentice != null) apprentice.Validate();
            if (formal != null) formal.Validate();
            _formal = formal;
            _apprentice = apprentice;
            if (parameters == null) throw new ArgumentNullException("parameters");
            if (population == null || talent == null || education == null || workshop == null || workforce == null || agriculture == null)
                throw new ArgumentNullException("population");
            parameters.Validate();
            _params = parameters;
            _population = population;
            _talent = talent;
            _education = education;
            _workshop = workshop;
            _workforce = workforce;
            _agriculture = agriculture;
        }

        public string Name { get { return "skills"; } }
        public SpecializationModel Model { get { return _model; } }
        /// <summary>S11.6 知识库；没有接入书籍时为 null。</summary>
        public LibraryModel Library { get { return _library; } }
        /// <summary>S11.7 创新记录；没有接入创新时为 null。</summary>
        public InnovationModel Innovation { get { return _innovation; } }
        public SkillRetentionParams Parameters { get { return _params; } }

        public void Attach(SimContext context)
        {
            if (_population.Model == null || _talent.Model == null || _education.Model == null || _workshop.Model == null || _workforce.Model == null || _agriculture.Model == null)
                throw new InvalidOperationException("技能保持系统必须排在人口、农业、工坊、劳动力、教育、人才系统之后");
            _model = new SpecializationModel(context.Seed, _params, _population.Model, _talent.Model);
            _model.JudgeNewPeople();
            SpecializationModel model = _model;
            int skillCount = _population.Model.SkillCount;
            if (_books != null)
            {
                _library = new LibraryModel(_books, _population.Model, model, _education.Model, _workforce.Model);
                LibraryModel library = _library;
                _education.Model.SetExtraLoad(library.WritingShare);
            }
            if (_innovationParams != null)
            {
                _innovation = new InnovationModel(context.Seed, _innovationParams, _population.Model, _talent.Model, model, _library);
                InnovationModel inno = _innovation;
                _workshop.Model.SetInnovationBonus(inno.SpeedBonusPermille);
                _workforce.Model.SetInnovationBonus(inno.SpeedBonusPermille);
            }
            if (_formal != null)
            {
                model.SetFormalEducation(_formal);
                TalentModel talentModel = _talent.Model;
                LibraryModel lib = _library;
                _education.Model.SetLessonObserver(delegate (int student, int teacher, int skill)
                {
                    int learn = talentModel.LearnPermille(student);
                    if (lib != null) learn = (int)((long)learn * lib.CourseBonusPermille(skill + 1) / 1000);
                    model.AddLesson(student, teacher, skill, learn);
                });
            }
            if (_apprentice == null && _innovationParams == null)
            {
                _workshop.Model.SetPracticeObserver(model.MarkPractice);
            }
            else
            {
                _crewToday = new bool[(_population.Model.PersonCount + 1) * skillCount];
                bool[] crew = _crewToday;
                _workshop.Model.SetPracticeObserver(delegate (int person, int skill)
                {
                    model.MarkPractice(person, skill);
                    crew[person * skillCount + skill] = true;
                });
            }
            if (_apprentice != null)
            {
                EducationModel education = _education.Model;
                if (_apprentice.RequireMentorWork == 1 || _apprentice.CrowdDecayPermille != 0)
                    education.SetApprenticeHooks(_apprentice.RequireMentorWork == 1 ? new Func<int, int, bool>(MentorWorkedToday) : null, _apprentice.CrowdDecayPermille);
                int assist = _apprentice.WorkshopAssistPermille;
                if (assist > 0) _workshop.Model.SetApprenticeAssist(delegate (int mentor, int job) { return education.WorkshopAssistPermille(mentor, job, assist); });
            }
            _education.Model.SetRetentionHooks(model.MarkPractice, model.RelearnPermille);
            Func<AgricultureModel, int[]> inner = _agriculture.LaborSource;
            if (inner != null)
            {
                PopulationModel pop = _population.Model;
                WorkforceModel work = _workforce.Model;
                List<int> farmers = _farmers;
                SkillsSystem self = this;
                _agriculture.LaborSource = delegate (AgricultureModel agriculture)
                {
                    int[] labor = inner(agriculture);
                    farmers.Clear();
                    for (int id = 1; id <= pop.PersonCount; id++) { if (pop.JobOf(id) == Job.Farming && work.IsFit(id)) farmers.Add(id); }
                    long sum = 0;
                    for (int h = 0; h < labor.Length; h++) sum += labor[h] < 0 ? 0 : labor[h];
                    self._farmSupplied = sum;
                    return labor;
                };
            }
            context.Player.Register(new SkillsPlayerView(this));
            context.Oracle.Register(new SkillsOracleView(this));
        }

        public void Update(SimContext context)
        {
            if (context.Tick % context.Config.TicksPerDay != 0) return;
            if (_farmSupplied - _agriculture.LeftoverLabor > 0)
            {
                for (int i = 0; i < _farmers.Count; i++) _model.MarkPractice(_farmers[i], Job.Farming - 1);
            }
            if (_innovation != null) _innovation.EndDay(_model.Day, MentorWorkedToday);
            _farmers.Clear();
            _farmSupplied = 0;
            for (int i = 0; i < _crewToday.Length; i++) _crewToday[i] = false;
            if (_library != null) _library.EndDay(_model.Day);
            _model.EndDay();
        }

        /// <summary>
        /// S11.4：师傅今天是否真的在技能 skill 所在的行业干了活。工坊：今天在开工的班组里；农业：今天农事劳动确实被消耗、且他是当天提供劳动的农民。
        /// 教育在农业与工坊之后、本系统结算之前调用它，所以读到的是今天的真实工作。
        /// </summary>
        public bool MentorWorkedToday(int mentor, int skill)
        {
            if (skill == Job.Farming - 1)
            {
                if (_farmSupplied - _agriculture.LeftoverLabor <= 0) return false;
                return _farmers.Contains(mentor);
            }
            int at = mentor * _population.Model.SkillCount + skill;
            return at >= 0 && at < _crewToday.Length && _crewToday[at];
        }

        public ApprenticeshipParams Apprenticeship { get { return _apprentice; } }

        public bool TryHandle(ICommand command, SimContext context)
        {
            return false;
        }

        private ulong SaveFingerprint()
        {
            ulong f = _params.Fingerprint();
            if (_apprentice == null && _formal == null && _books == null && _innovationParams == null) return f;
            HashSerializer h = new HashSerializer();
            h.Serialize(ref f);
            if (_apprentice != null) { ulong a = _apprentice.Fingerprint(); h.Serialize(ref a); }
            if (_formal != null) { ulong b = _formal.Fingerprint(); h.Serialize(ref b); }
            if (_books != null) { ulong c = _books.Fingerprint(); h.Serialize(ref c); }
            if (_innovationParams != null) { ulong d = _innovationParams.Fingerprint(); h.Serialize(ref d); }
            return h.Hash;
        }

        public void Serialize(ISerializer s)
        {
            ulong fingerprint = SaveFingerprint();
            s.Serialize(ref fingerprint);
            if (s.IsReading && fingerprint != SaveFingerprint())
                throw new InvalidDataException("技能保持参数与存档不一致：存档来自另一套技能保持参数");
            _model.Serialize(s);
            if (_library != null) _library.Serialize(s);
            if (_innovation != null) _innovation.Serialize(s);
        }
    }

    /// <summary>玩家可知：每个人的正式专业、是否有双专业资格（与聪明能力一样可见）。不暴露遗忘余额与随机。</summary>
    public sealed class SkillsPlayerView
    {
        private readonly SkillsSystem _system;

        internal SkillsPlayerView(SkillsSystem system)
        {
            _system = system;
        }

        public int PrimarySpecialty(int personId) { return _system.Model.PrimarySpecialty(personId); }
        public int SecondSpecialty(int personId) { return _system.Model.SecondSpecialty(personId); }
        public bool IsDualEligible(int personId) { return _system.Model.IsDualEligible(personId); }
        public int DualAlive { get { return _system.Model.DualAlive; } }
        /// <summary>S11.6：聚落保存的书数与某行业最好的书的质量（0 = 没有书）。玩家看得到书，看不到读书进度。</summary>
        public int BookCount { get { return _system.Library == null ? 0 : _system.Library.BookCount; } }
        public int BestBookQuality(int job) { return _system.Library == null ? 0 : _system.Library.BestQuality(job); }
        /// <summary>S11.7：某行业已掌握的工艺改进层数（0–3）。玩家看得到聚落掌握了什么，看不到候选进度。</summary>
        public int InnovationTiers(int job) { return _system.Innovation == null ? 0 : _system.Innovation.TiersOf(job); }
        /// <summary>S11.5：正式资格的获得日（which = 1 或 2；没有时 -1）。</summary>
        public int QualificationDay(int personId, int which) { return _system.Model.QualificationDay(personId, which); }
    }

    /// <summary>真相视图：最后实践日、遗忘余额、历史最高技能、累计遗忘点数、双专业上限。</summary>
    public sealed class SkillsOracleView
    {
        private readonly SkillsSystem _system;

        internal SkillsOracleView(SkillsSystem system)
        {
            _system = system;
        }

        public SpecializationModel Model { get { return _system.Model; } }
        public int LastPracticeDay(int personId, int skill) { return _system.Model.LastPracticeDay(personId, skill); }
        public int ForgetRemainder(int personId, int skill) { return _system.Model.ForgetRemainder(personId, skill); }
        public int PeakSkill(int personId, int skill) { return _system.Model.PeakSkill(personId, skill); }
        public long TotalForgotten { get { return _system.Model.TotalForgotten; } }
        public int DualAlive { get { return _system.Model.DualAlive; } }
        public int DualCap { get { return _system.Model.DualCap; } }
        public int DualGranted { get { return _system.Model.DualGranted; } }
        public int CourseProgress(int personId, int skill) { return _system.Model.CourseProgress(personId, skill); }
        public int Graduates(int job) { return _system.Model.Graduates(job); }
        public int TotalGraduates { get { return _system.Model.TotalGraduates; } }
        /// <summary>S11.6：知识库（没有接入书籍时为 null）。</summary>
        public LibraryModel Library { get { return _system.Library; } }
        /// <summary>S11.7：创新记录（没有接入创新时为 null）。</summary>
        public InnovationModel Innovation { get { return _system.Innovation; } }
        public ulong Digest() { return _system.Model.Digest(); }
    }
}
