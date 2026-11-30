using System;
using System.IO;
using Colony.Core.Kernel;
using Colony.Core.Population;
using Colony.Core.Talent;
using Colony.Core.Workforce;

namespace Colony.Core.Skills
{
    /// <summary>
    /// S11.7 创新与工艺改进（ADR-0037）。不是科技点、不是研究按钮：创新来自真实实践。
    /// - 候选人：今天真的在某行业干了活（工坊班组开工 / 农事劳动被消耗，复用 S11.4 的同一信号）、
    ///   且该行业技能 ≥ 下一层级的门槛。每个实践日积累进度 1000 × 聪明 × 资格 × 书 的因子；进度按"人 × 行业"分别保存（临时换岗不清零）。
    /// - 进度攒满（threshold_days × 1000）时做**一次**键控随机判定（RngDomain.Innovation）；成功 → 该行业的下一层工艺改进记录；
    ///   失败 → 进度清零重来（不记录失败）。每个行业最多 3 层（Tier 1 → 2 → 3，顺序产生），之后不再产生。
    /// - 记录属于聚落：编号、行业、层级、创造者、创造日、质量（创造者当时的技能）、前置知识状态（是否聪明 / 有资格 / 该行业有书）、速度加成。
    ///   创造者死亡、技能遗忘都不删除记录。
    /// - 效果：该行业所有工人的工作速度加成 = 已有层数 × tier_bonus；技能低于 use.min_skill 时按比例只得到部分收益。
    ///   只缩短工时（经 S11.2 的速度通道），不改每批产量与原料，不改技能、不授予资格。
    /// </summary>
    public sealed class InnovationModel
    {
        public const int MaxRecords = Job.Count * InnovationParams.MaxTiers;

        private readonly InnovationParams _p;
        private readonly ulong _seed;
        private readonly PopulationModel _pop;
        private readonly TalentModel _talent;
        private readonly SpecializationModel _spec;
        private readonly LibraryModel _library;

        private int[] _progress; // 人 × 行业（下标 (人 − 1) × Job.Count + 行业 − 1）
        private int _count;
        private int[] _job = new int[MaxRecords];
        private int[] _tier = new int[MaxRecords];
        private int[] _creator = new int[MaxRecords];
        private int[] _day = new int[MaxRecords];
        private int[] _quality = new int[MaxRecords];
        private byte[] _prereq = new byte[MaxRecords];
        private int _attempts;
        private int _failures;

        public const byte PrereqTalented = 1;
        public const byte PrereqQualified = 2;
        public const byte PrereqBook = 4;

        public InnovationModel(ulong seed, InnovationParams parameters, PopulationModel population, TalentModel talent, SpecializationModel specialization, LibraryModel library)
        {
            if (parameters == null) throw new ArgumentNullException("parameters");
            if (population == null || talent == null || specialization == null) throw new ArgumentNullException("population");
            parameters.Validate();
            _seed = seed;
            _p = parameters;
            _pop = population;
            _talent = talent;
            _spec = specialization;
            _library = library;
            _progress = new int[population.PersonCount * Job.Count];
        }

        public int RecordCount { get { return _count; } }
        public int Attempts { get { return _attempts; } }
        public int Failures { get { return _failures; } }

        private void R(int id) { if (id < 1 || id > _count) throw new ArgumentOutOfRangeException("recordId"); }
        public int RecordJob(int id) { R(id); return _job[id - 1]; }
        public int RecordTier(int id) { R(id); return _tier[id - 1]; }
        public int RecordCreator(int id) { R(id); return _creator[id - 1]; }
        public int RecordDay(int id) { R(id); return _day[id - 1]; }
        public int RecordQuality(int id) { R(id); return _quality[id - 1]; }
        public byte RecordPrereq(int id) { R(id); return _prereq[id - 1]; }
        public int RecordBonus(int id) { R(id); return _p.TierBonusPermille; }

        public int Progress(int personId, int job)
        {
            if (personId < 1 || personId > _pop.PersonCount) throw new ArgumentOutOfRangeException("personId");
            if (!Job.IsValid(job)) throw new ArgumentOutOfRangeException("job");
            return _progress[(personId - 1) * Job.Count + job - 1];
        }

        /// <summary>该行业已经掌握的层数（0–3）。</summary>
        public int TiersOf(int job)
        {
            if (!Job.IsValid(job)) throw new ArgumentOutOfRangeException("job");
            int n = 0;
            for (int i = 0; i < _count; i++) { if (_job[i] == job) n++; }
            return n;
        }

        /// <summary>这个人在这一行工作时得到的工作速度加成（千分比）：层数 × 加成，技能不足门槛时按比例。</summary>
        public int SpeedBonusPermille(int personId, int job)
        {
            if (!Job.IsValid(job) || _count == 0) return 0;
            int tiers = TiersOf(job);
            if (tiers == 0) return 0;
            long full = (long)tiers * _p.TierBonusPermille;
            int skill = _pop.Skill(personId, job - 1);
            if (skill >= _p.UseMinSkill) return (int)full;
            return (int)(full * skill / _p.UseMinSkill);
        }

        /// <summary>今天的创新结算。worked(人, 技能下标) = 今天是否真的在这一行干了活。由技能系统每天调用一次。</summary>
        public void EndDay(int day, Func<int, int, bool> worked)
        {
            if (_p.ThresholdDays == 0) return;
            long need = (long)_p.ThresholdDays * 1000;
            for (int id = 1; id <= _pop.PersonCount; id++)
            {
                if (_pop.HouseholdOf(id) == 0 || !_pop.IsAlive(id)) continue;
                int job = _pop.JobOf(id);
                if (!Job.IsValid(job)) continue;
                int i = (id - 1) * Job.Count + job - 1;
                int tiers = TiersOf(job);
                if (tiers >= InnovationParams.MaxTiers) continue;
                if (_pop.Skill(id, job - 1) < _p.TierMinSkill[tiers]) continue;
                if (!worked(id, job - 1)) continue;
                long gain = 1000;
                if (_talent.IsTalented(id)) gain = gain * _p.TalentFactorPermille / 1000;
                if (_spec.IsSpecialty(id, job - 1)) gain = gain * _p.QualificationFactorPermille / 1000;
                if (_library != null && _library.BestBook(job) != 0) gain = gain * _p.BookFactorPermille / 1000;
                long progress = _progress[i] + gain;
                if (progress < need) { _progress[i] = (int)progress; continue; }
                _progress[i] = 0;
                _attempts++;
                if (Rng.Roll(_seed, RngDomain.Innovation, id, (long)day * 8 + job, 1000) >= _p.ChancePermille) { _failures++; continue; }
                int r = _count++;
                _job[r] = job;
                _tier[r] = tiers + 1;
                _creator[r] = id;
                _day[r] = day;
                _quality[r] = _pop.Skill(id, job - 1);
                byte pre = 0;
                if (_talent.IsTalented(id)) pre |= PrereqTalented;
                if (_spec.IsSpecialty(id, job - 1)) pre |= PrereqQualified;
                if (_library != null && _library.BestBook(job) != 0) pre |= PrereqBook;
                _prereq[r] = pre;
            }
        }

        public ulong Digest()
        {
            HashSerializer h = new HashSerializer();
            Serialize(h);
            return h.Hash;
        }

        /// <summary>对称序列化。读模式校验：人数一致、进度非负且小于阈值、记录数有界、每行业层级从 1 连续、创造者编号存在。</summary>
        public void Serialize(ISerializer s)
        {
            int people = _pop.PersonCount;
            int count = _count, attempts = _attempts, failures = _failures;
            s.Serialize(ref people);
            s.Serialize(ref count);
            s.Serialize(ref attempts);
            s.Serialize(ref failures);
            bool reading = s.IsReading;
            if (reading && (people != _pop.PersonCount || count < 0 || count > MaxRecords || attempts < 0 || failures < 0 || failures > attempts))
                throw new InvalidDataException("创新存档计数非法");
            int[] progress = reading ? new int[people * Job.Count] : _progress;
            long need = (long)_p.ThresholdDays * 1000;
            for (int i = 0; i < people * Job.Count; i++)
            {
                s.Serialize(ref progress[i]);
                if (reading && (progress[i] < 0 || (need > 0 && progress[i] >= need)))
                    throw new InvalidDataException("创新进度非法: 人 " + (i / Job.Count + 1));
            }
            int[] job = reading ? new int[MaxRecords] : _job;
            int[] tier = reading ? new int[MaxRecords] : _tier;
            int[] creator = reading ? new int[MaxRecords] : _creator;
            int[] day = reading ? new int[MaxRecords] : _day;
            int[] quality = reading ? new int[MaxRecords] : _quality;
            byte[] prereq = reading ? new byte[MaxRecords] : _prereq;
            int[] seen = new int[Job.Count + 1];
            for (int i = 0; i < count; i++)
            {
                s.Serialize(ref job[i]);
                s.Serialize(ref tier[i]);
                s.Serialize(ref creator[i]);
                s.Serialize(ref day[i]);
                s.Serialize(ref quality[i]);
                s.Serialize(ref prereq[i]);
                if (!reading) continue;
                if (!Job.IsValid(job[i]) || creator[i] < 1 || creator[i] > people || day[i] < 0 || quality[i] < 0 || quality[i] > 1000 || prereq[i] > 7)
                    throw new InvalidDataException("创新记录非法: 第 " + (i + 1) + " 条");
                seen[job[i]]++;
                if (tier[i] != seen[job[i]] || tier[i] > InnovationParams.MaxTiers) throw new InvalidDataException("创新层级必须从 1 连续: 第 " + (i + 1) + " 条");
            }
            if (!reading) return;
            _count = count;
            _attempts = attempts;
            _failures = failures;
            _progress = progress;
            _job = job;
            _tier = tier;
            _creator = creator;
            _day = day;
            _quality = quality;
            _prereq = prereq;
        }
    }
}
