using System;
using System.IO;
using Colony.Core.Education;
using Colony.Core.Kernel;
using Colony.Core.Population;
using Colony.Core.Workforce;

namespace Colony.Core.Skills
{
    /// <summary>
    /// S11.6 书籍与知识保存（ADR-0036）。书是"被保存下来的专业知识"，与 Skill（实际能力）、Qualification（正式资格）分开：
    /// - 每本书只绑定一个行业（岗位编号），记录：编号（顺序产生）、行业、作者、作者写成时的技能、作者是否有该行业资格、写成日、质量。
    /// - 书不随作者死亡消失（第一版没有损毁、复制、交易）。
    /// 写书是真实行为：作者（技能 ≥ 门槛 或 有该行业正式资格）在一段实际写作日里每天投入一部分本职时间（从产能扣除），写满才成书；
    /// 每个行业同时最多一人在写，新书必须比现有最好的书质量更高（限制数量，避免雪球）。没有随机。
    /// 读书：每人每天最多读一本（本职行业，没有岗位时用 S6 的兴趣），通过教育的读书进度入口增加技能，
    /// 只到 min(书的质量, 读书上限)；不算实践、不授予资格；低于历史最高值时自然得到 S11.3 的恢复倍率。
    /// 正式课程：真实上课当天、该行业有书时，课程进度额外增加一点；书不能单独完成课程。
    /// </summary>
    public sealed class LibraryModel
    {
        private readonly BookParams _p;
        private readonly PopulationModel _pop;
        private readonly SpecializationModel _spec;
        private readonly EducationModel _edu;
        private readonly WorkforceModel _work;

        private int _count;
        private int[] _job = new int[BookParams.MaxBooks];
        private int[] _author = new int[BookParams.MaxBooks];
        private int[] _authorSkill = new int[BookParams.MaxBooks];
        private byte[] _authorQualified = new byte[BookParams.MaxBooks];
        private int[] _day = new int[BookParams.MaxBooks];
        private int[] _quality = new int[BookParams.MaxBooks];
        private int[] _writer = new int[Job.Count];
        private int[] _writeDays = new int[Job.Count];
        private long _readGain;
        private long _readDays;

        public LibraryModel(BookParams parameters, PopulationModel population, SpecializationModel specialization, EducationModel education, WorkforceModel workforce)
        {
            if (parameters == null) throw new ArgumentNullException("parameters");
            if (population == null || specialization == null || education == null || workforce == null) throw new ArgumentNullException("population");
            parameters.Validate();
            _p = parameters;
            _pop = population;
            _spec = specialization;
            _edu = education;
            _work = workforce;
        }

        public int BookCount { get { return _count; } }
        public long ReadingGain { get { return _readGain; } }
        public long ReadingDays { get { return _readDays; } }

        private void B(int bookId) { if (bookId < 1 || bookId > _count) throw new ArgumentOutOfRangeException("bookId"); }
        public int BookJob(int bookId) { B(bookId); return _job[bookId - 1]; }
        public int BookAuthor(int bookId) { B(bookId); return _author[bookId - 1]; }
        public int BookAuthorSkill(int bookId) { B(bookId); return _authorSkill[bookId - 1]; }
        public bool BookAuthorQualified(int bookId) { B(bookId); return _authorQualified[bookId - 1] != 0; }
        public int BookDay(int bookId) { B(bookId); return _day[bookId - 1]; }
        public int BookQuality(int bookId) { B(bookId); return _quality[bookId - 1]; }

        public int WriterOf(int job) { if (!Job.IsValid(job)) throw new ArgumentOutOfRangeException("job"); return _writer[job - 1]; }
        public int WritingDaysDone(int job) { if (!Job.IsValid(job)) throw new ArgumentOutOfRangeException("job"); return _writeDays[job - 1]; }

        /// <summary>该行业现有最好的书的编号（质量最高，同质量取编号小的）；没有书时为 0。</summary>
        public int BestBook(int job)
        {
            int best = 0;
            for (int i = 0; i < _count; i++)
            {
                if (_job[i] != job) continue;
                if (best == 0 || _quality[i] > _quality[best - 1]) best = i + 1;
            }
            return best;
        }

        public int BestQuality(int job) { int b = BestBook(job); return b == 0 ? 0 : _quality[b - 1]; }

        /// <summary>这个人现在写这一行的书能达到的质量：min(1000, 技能 + 有资格时的加成)。</summary>
        public int QualityOf(int person, int job)
        {
            int q = _pop.Skill(person, job - 1) + (_spec.IsSpecialty(person, job - 1) ? _p.QualificationBonus : 0);
            return q > 1000 ? 1000 : q;
        }

        /// <summary>作者资格：在世、身体能行、年龄够、（该行业技能 ≥ 门槛 或 有该行业正式资格）。</summary>
        public bool CanAuthor(int person, int job)
        {
            if (!Job.IsValid(job) || !_pop.IsAlive(person) || !_work.IsHealthy(person)) return false;
            if (_pop.AgeDays(person) / 360 < _p.AuthorMinAgeYears) return false;
            return _pop.Skill(person, job - 1) >= _p.AuthorMinSkill || _spec.IsSpecialty(person, job - 1);
        }

        private bool IsWriting(int person)
        {
            for (int j = 0; j < Job.Count; j++) { if (_writer[j] == person) return true; }
            return false;
        }

        /// <summary>写作占用的本职时间（千分比），由教育的产能公式扣除。</summary>
        public int WritingShare(int person)
        {
            if (_p.WritingDays == 0) return 0;
            return IsWriting(person) ? _p.WritingSharePermille : 0;
        }

        /// <summary>正式课程辅助：该行业有书时的课程进度倍率（千分比），没有书时 1000。</summary>
        public int CourseBonusPermille(int job)
        {
            return BestBook(job) == 0 ? 1000 : 1000 + _p.CourseBookBonusPermille;
        }

        /// <summary>结算第 day 天：写作进度 → 读书 → 决定明天谁写书。由技能系统在专业结算之前调用。</summary>
        public void EndDay(int day)
        {
            if (_p.WritingDays == 0) return;
            // 1) 今天的写作（作者今天在世且身体能行才算写了）
            for (int j = 1; j <= Job.Count; j++)
            {
                int w = _writer[j - 1];
                if (w == 0) continue;
                if (!_pop.IsAlive(w) || !CanAuthorIgnoringHealth(w, j)) { _writer[j - 1] = 0; _writeDays[j - 1] = 0; continue; } // 作者死亡或不再合格：未完成的书作废
                if (!_work.IsHealthy(w)) continue;
                _writeDays[j - 1]++;
                if (_writeDays[j - 1] < _p.WritingDays) continue;
                int q = QualityOf(w, j);
                if (_count < BookParams.MaxBooks && q >= _p.MinQuality && q > BestQuality(j))
                {
                    int i = _count++;
                    _job[i] = j;
                    _author[i] = w;
                    _authorSkill[i] = _pop.Skill(w, j - 1);
                    _authorQualified[i] = (byte)(_spec.IsSpecialty(w, j - 1) ? 1 : 0);
                    _day[i] = day;
                    _quality[i] = q;
                }
                _writer[j - 1] = 0;
                _writeDays[j - 1] = 0;
            }
            // 2) 读书：每人每天最多一本、只读本职（或兴趣）行业最好的书
            if (_count > 0 && _p.ReadingProgress > 0)
            {
                for (int id = 1; id <= _pop.PersonCount; id++)
                {
                    if (_pop.HouseholdOf(id) == 0 || !_pop.IsAlive(id) || !_work.IsHealthy(id)) continue;
                    if (_pop.AgeDays(id) / 360 < _p.ReaderMinAgeYears) continue;
                    int job = _pop.JobOf(id);
                    if (!Job.IsValid(job)) job = _edu.Interest(id) + 1; // C2：施工岗位没有技能，按兴趣读书
                    int best = BestBook(job);
                    if (best == 0) continue;
                    int cap = _quality[best - 1] < _p.ReadingCapSkill ? _quality[best - 1] : _p.ReadingCapSkill;
                    if (_pop.Skill(id, job - 1) >= cap) continue;
                    _readDays++;
                    _readGain += _edu.AddBookProgress(id, job - 1, _p.ReadingProgress, cap);
                }
            }
            // 3) 明天谁写书：每个行业最多一人；质量最高者优先，同质量编号小者
            for (int j = 1; j <= Job.Count; j++)
            {
                if (_writer[j - 1] != 0) continue;
                int active = 0;
                for (int x = 0; x < Job.Count; x++) { if (_writer[x] != 0) active++; }
                if (_count + active >= BookParams.MaxBooks) break;
                int need = BestQuality(j) + _p.Improvement;
                if (need < _p.MinQuality) need = _p.MinQuality;
                int best = 0, bestQ = -1;
                for (int id = 1; id <= _pop.PersonCount; id++)
                {
                    if (_pop.HouseholdOf(id) == 0 || IsWriting(id) || !CanAuthor(id, j)) continue;
                    int q = QualityOf(id, j);
                    if (q < need) continue;
                    if (q > bestQ) { best = id; bestQ = q; }
                }
                if (best != 0) { _writer[j - 1] = best; _writeDays[j - 1] = 0; }
            }
        }

        private bool CanAuthorIgnoringHealth(int person, int job)
        {
            if (_pop.AgeDays(person) / 360 < _p.AuthorMinAgeYears) return false;
            return _pop.Skill(person, job - 1) >= _p.AuthorMinSkill || _spec.IsSpecialty(person, job - 1);
        }

        public ulong Digest()
        {
            HashSerializer h = new HashSerializer();
            Serialize(h);
            return h.Hash;
        }

        /// <summary>对称序列化。读模式校验：书数有界、行业合法、作者编号存在、质量 1–1000、写作者合法、写作日小于要求。</summary>
        public void Serialize(ISerializer s)
        {
            int count = _count;
            long gain = _readGain, days = _readDays;
            s.Serialize(ref count);
            s.Serialize(ref gain);
            s.Serialize(ref days);
            bool reading = s.IsReading;
            if (reading && (count < 0 || count > BookParams.MaxBooks || gain < 0 || days < 0)) throw new InvalidDataException("书籍计数非法");
            int[] job = reading ? new int[BookParams.MaxBooks] : _job;
            int[] author = reading ? new int[BookParams.MaxBooks] : _author;
            int[] askill = reading ? new int[BookParams.MaxBooks] : _authorSkill;
            byte[] aqual = reading ? new byte[BookParams.MaxBooks] : _authorQualified;
            int[] day = reading ? new int[BookParams.MaxBooks] : _day;
            int[] quality = reading ? new int[BookParams.MaxBooks] : _quality;
            for (int i = 0; i < count; i++)
            {
                s.Serialize(ref job[i]);
                s.Serialize(ref author[i]);
                s.Serialize(ref askill[i]);
                s.Serialize(ref aqual[i]);
                s.Serialize(ref day[i]);
                s.Serialize(ref quality[i]);
                if (!reading) continue;
                if (!Job.IsValid(job[i]) || author[i] < 1 || author[i] > _pop.PersonCount || askill[i] < 0 || askill[i] > 1000
                    || aqual[i] > 1 || day[i] < 0 || quality[i] < 1 || quality[i] > 1000) throw new InvalidDataException("书籍记录非法: 第 " + (i + 1) + " 本");
            }
            int[] writer = reading ? new int[Job.Count] : _writer;
            int[] wdays = reading ? new int[Job.Count] : _writeDays;
            for (int j = 0; j < Job.Count; j++)
            {
                s.Serialize(ref writer[j]);
                s.Serialize(ref wdays[j]);
                if (!reading) continue;
                if (writer[j] < 0 || writer[j] > _pop.PersonCount || wdays[j] < 0 || (_p.WritingDays > 0 && wdays[j] >= _p.WritingDays) || (writer[j] == 0 && wdays[j] != 0))
                    throw new InvalidDataException("写作状态非法: 岗位 " + (j + 1));
            }
            if (!reading) return;
            _count = count;
            _readGain = gain;
            _readDays = days;
            _job = job;
            _author = author;
            _authorSkill = askill;
            _authorQualified = aqual;
            _day = day;
            _quality = quality;
            _writer = writer;
            _writeDays = wdays;
        }
    }
}
