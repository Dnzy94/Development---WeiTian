using System;
using System.IO;
using Colony.Core.Kernel;
using Colony.Core.Population;

namespace Colony.Core.Talent
{
    /// <summary>
    /// S11.1 人才模型：每个人的聪明能力（没有 / 先天 / 后天）与获得日。聪明能力一旦获得永久保留（死亡后仍作为历史记录保留）。
    ///
    /// 先天判定（已确认的规则 + 暂定概率）：每个新出现的人只判定一次，按人 ID 升序；
    /// 键控随机（种子、Talent 域、人 ID）&lt; chance_permille 才是候选；
    /// 再检查在世人口中的先天聪明者占比上限：(在世先天聪明者 + 1) × 1000 ≤ cap_permille × 在世人数，满足才判定为先天聪明。
    /// 初始幸存者在 Attach 时判定（获得日 0）；之后每天结束时判定当天新出现的人（新生儿、落户者）。
    ///
    /// 后天聪明（正式教育）属于 S11.3，本模型只保留状态值 Acquired，S11.1 不会产生它。
    /// 三项作用（Speed / Ceiling / Teaching）通过教育模型的钩子生效；Innovation 在 S11.1 没有作用对象。
    /// 全部整数运算，没有可变静态状态。
    /// </summary>
    public sealed class TalentModel
    {
        public const byte None = 0;
        public const byte Innate = 1;
        /// <summary>后天聪明（S11.3 正式教育产生）；S11.1 不产生，读档时拒绝。</summary>
        public const byte Acquired = 2;

        private readonly TalentParams _p;
        private readonly ulong _seed;
        private readonly PopulationModel _pop;
        private readonly int _normalCap;

        private byte[] _kind;
        private int[] _day;
        private int _judged;

        /// <param name="normalSkillCap">普通人的技能上限（education.growth.skill_cap）。</param>
        public TalentModel(ulong seed, TalentParams parameters, PopulationModel population, int normalSkillCap)
        {
            if (parameters == null) throw new ArgumentNullException("parameters");
            if (population == null) throw new ArgumentNullException("population");
            parameters.Validate();
            if (normalSkillCap < 1 || normalSkillCap > PopulationModel.MaxVital) throw new ArgumentOutOfRangeException("normalSkillCap");
            _seed = seed;
            _p = parameters;
            _pop = population;
            _normalCap = normalSkillCap;
            _kind = new byte[population.PersonCount];
            _day = new int[population.PersonCount];
        }

        /// <summary>已经判定过的人数（人 ID 1..JudgedCount 都已判定）。</summary>
        public int JudgedCount { get { return _judged; } }

        private int Index(int personId)
        {
            if (personId < 1 || personId > _pop.PersonCount) throw new ArgumentOutOfRangeException("personId");
            return personId - 1;
        }

        public byte KindOf(int personId) { return _kind[Index(personId)]; }
        public bool IsTalented(int personId) { return _kind[Index(personId)] != None; }
        /// <summary>获得聪明能力的游戏日（先天 = 判定当天；初始幸存者为 0）。没有聪明能力时为 -1。</summary>
        public int AcquiredDay(int personId) { int i = Index(personId); return _kind[i] == None ? -1 : _day[i]; }

        public int TalentedAlive
        {
            get
            {
                int n = 0;
                for (int id = 1; id <= _judged; id++) { if (_kind[id - 1] != None && _pop.IsAlive(id)) n++; }
                return n;
            }
        }

        public int InnateAlive
        {
            get
            {
                int n = 0;
                for (int id = 1; id <= _judged; id++) { if (_kind[id - 1] == Innate && _pop.IsAlive(id)) n++; }
                return n;
            }
        }

        // ---- 三项作用（教育钩子读取）----

        public int LearnPermille(int personId) { return IsTalented(personId) ? _p.LearnSpeedPermille : 1000; }
        public int SkillCapOf(int personId) { return IsTalented(personId) ? _p.SkillCap : _normalCap; }
        public int TeachPermille(int personId) { return IsTalented(personId) ? _p.TeachPermille : 1000; }

        // ---- 判定 ----

        /// <summary>判定所有尚未判定、已经出现的人（人 ID 连续出现：家户 ID 为 0 的位置是还没出生的预留位）。</summary>
        public void JudgeNewPeople(int day)
        {
            int count = _pop.PersonCount;
            while (_judged < count && _pop.HouseholdOf(_judged + 1) != 0)
            {
                int id = _judged + 1;
                _judged++;
                if (!_pop.IsAlive(id)) continue;
                if (Rng.Roll(_seed, RngDomain.Talent, id, 0, 1000) >= _p.InnateChancePermille) continue;
                long alive = _pop.AliveCount;
                if ((long)(InnateAlive + 1) * 1000 > (long)_p.InnateCapPermille * alive) continue;
                _kind[id - 1] = Innate;
                _day[id - 1] = day;
            }
        }

        public ulong Digest()
        {
            HashSerializer h = new HashSerializer();
            Serialize(h);
            return h.Hash;
        }

        /// <summary>对称序列化。读模式校验：人数一致、判定数不超过人数、取值合法、未判定的位置必须为空。</summary>
        public void Serialize(ISerializer s)
        {
            int people = _pop.PersonCount;
            int judged = _judged;
            s.Serialize(ref people);
            s.Serialize(ref judged);
            bool reading = s.IsReading;
            if (reading)
            {
                if (people != _pop.PersonCount) throw new InvalidDataException("人才存档的人数与人口不一致: " + people);
                if (judged < 0 || judged > people) throw new InvalidDataException("人才已判定人数非法: " + judged);
            }
            byte[] kind = reading ? new byte[people] : _kind;
            int[] day = reading ? new int[people] : _day;
            for (int i = 0; i < people; i++)
            {
                s.Serialize(ref kind[i]);
                s.Serialize(ref day[i]);
                if (!reading) continue;
                if (kind[i] != None && kind[i] != Innate) throw new InvalidDataException("人才类型非法: 人 " + (i + 1));
                if (day[i] < 0) throw new InvalidDataException("获得日为负: 人 " + (i + 1));
                if (kind[i] == None && day[i] != 0) throw new InvalidDataException("没有聪明能力的人不能有获得日: 人 " + (i + 1));
                if (i >= judged && kind[i] != None) throw new InvalidDataException("未判定的人不能有聪明能力: 人 " + (i + 1));
            }
            if (!reading) return;
            _judged = judged;
            _kind = kind;
            _day = day;
        }
    }
}
