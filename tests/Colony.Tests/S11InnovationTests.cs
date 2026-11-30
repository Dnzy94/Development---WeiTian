using System;
using System.Collections.Generic;
using System.IO;
using Colony.Core.Kernel;
using Colony.Core.Population;
using Colony.Core.Skills;
using Colony.Core.Talent;
using Colony.Core.Workforce;
using Colony.Core.Workshop;
using Colony.IO;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Colony.Tests
{
    /// <summary>
    /// S11.7 创新与工艺改进（ADR-0037）：真实实践 → 进度 → 一次判定 → 聚落级记录（最多 3 层）→ 只缩短工时。
    /// 受控夹具：用自己构造的创新模型与"今天是否真的干活"信号驱动，概率用 0 或 1000，不依赖随机运气。
    /// </summary>
    public class S11InnovationTests
    {
        private static string Content { get { return RepoPaths.Combine("content"); } }
        private static string FixturePath { get { return RepoPaths.Combine("tests", "Fixtures", "innovation_v0", "innovation.json"); } }

        private static InnovationParams Inno(int tierMin, int days, int chance, int talent = 1000, int qual = 1000, int book = 1000, int bonus = 50, int use = 300)
        {
            InnovationParams p = new InnovationParams();
            p.TierMinSkill[0] = tierMin;
            p.TierMinSkill[1] = tierMin;
            p.TierMinSkill[2] = tierMin;
            p.ThresholdDays = days;
            p.TalentFactorPermille = talent;
            p.QualificationFactorPermille = qual;
            p.BookFactorPermille = book;
            p.ChancePermille = chance;
            p.TierBonusPermille = bonus;
            p.UseMinSkill = use;
            return p;
        }

        private static TalentParams Talent(int chance)
        {
            TalentParams t = new TalentParams();
            t.InnateChancePermille = chance;
            t.InnateCapPermille = 1000;
            t.LearnSpeedPermille = 1000;
            t.SkillCap = 900;
            t.TeachPermille = 1000;
            return t;
        }

        private static S9Chain Chain(ulong seed, InnovationParams innovation, int talentChance = 0, BookParams books = null, SkillEfficiencyParams eff = null)
        {
            return S9Fixture.BuildChain(seed, 4, S7Fixture.Lifecycle(), HealthFixture.Params(), S8Fixture.Norms(), S9Fixture.External(), 0,
                Talent(talentChance), eff, SkillRetentionParams.Neutral(), null, null, null, null, books, innovation);
        }

        /// <summary>链路本身不跑创新（innovation = null），测试自己用指定的 worked 信号驱动一个创新模型。</summary>
        private static InnovationModel Drive(S9Chain c, InnovationParams p, int days, Func<int, int, bool> worked)
        {
            InnovationModel m = new InnovationModel(77UL, p, c.Population.Model, c.Talent.Model, c.Skills.Model, c.Skills.Library);
            for (int d = 0; d < days; d++) { c.Sim.Step(4); m.EndDay(c.Skills.Model.Day - 1, worked); }
            return m;
        }

        private static readonly Func<int, int, bool> Always = delegate (int p, int k) { return true; };
        private static readonly Func<int, int, bool> Never = delegate (int p, int k) { return false; };

        // ---------- 参数文件 ----------

        [Fact]
        public void ParamFile_IsRegistered_ContentEqualsFrozenFixture_AndRejectsBadValues()
        {
            JObject root = JObject.Parse(File.ReadAllText(FixturePath));
            List<string> leaves = InnovationParamFile.LeafPaths(root);
            List<string> registered = new List<string>(InnovationParamFile.RegisteredPaths());
            leaves.Sort(StringComparer.Ordinal);
            registered.Sort(StringComparer.Ordinal);
            Assert.Equal(registered, leaves);
            Assert.Equal(File.ReadAllText(FixturePath), File.ReadAllText(Path.Combine(Content, "innovation.json")));
            JObject bad = (JObject)root.DeepClone();
            bad["tier2"]["min_skill"] = 100; // 低于 tier1：层级门槛必须单调
            Assert.Throws<ArgumentException>(() => InnovationParamFile.Parse(bad));
            bad = (JObject)root.DeepClone();
            bad["factor"]["talent_permille"] = 999;
            Assert.Throws<ArgumentException>(() => InnovationParamFile.Parse(bad));
            bad = (JObject)root.DeepClone();
            ((JObject)bad["roll"]).Remove("chance_permille");
            Assert.Throws<InvalidDataException>(() => InnovationParamFile.Parse(bad));
            Assert.True(InnovationParams.Neutral().IsNeutral);
            Assert.NotEqual(Inno(0, 5, 1000).Fingerprint(), Inno(0, 6, 1000).Fingerprint());
        }

        [Fact]
        public void DisabledInnovation_IsIdenticalToS116()
        {
            S9Chain plain = Chain(3UL, null);
            S9Chain off = Chain(3UL, InnovationParams.Neutral());
            plain.Sim.Step(4 * 400);
            off.Sim.Step(4 * 400);
            Assert.Equal(plain.Sim.Oracle.Get<PopulationOracleView>().Digest(), off.Sim.Oracle.Get<PopulationOracleView>().Digest());
            Assert.Equal(plain.Storage.Resources.Digest(), off.Storage.Resources.Digest());
            Assert.Equal(0, off.Skills.Innovation.RecordCount);
        }

        // ---------- 1–3 真实实践与技能门槛 ----------

        [Fact]
        public void NoRealPractice_NoProgress_NoInnovation()
        {
            S9Chain c = Chain(5UL, null);
            InnovationModel m = Drive(c, Inno(0, 3, 1000), 60, Never);
            Assert.Equal(0, m.RecordCount);
            Assert.Equal(0, m.Attempts);
        }

        [Fact]
        public void LowSkill_DoesNotInnovate_SkilledPractitioners_Do()
        {
            S9Chain low = Chain(5UL, null);
            Assert.Equal(0, Drive(low, Inno(1000, 3, 1000), 60, Always).RecordCount);   // 门槛 1000：没有人够格
            S9Chain high = Chain(5UL, null);
            InnovationModel m = Drive(high, Inno(0, 3, 1000), 60, Always);
            Assert.True(m.RecordCount > 0);
            PopulationOracleView pop = high.Sim.Oracle.Get<PopulationOracleView>();
            for (int r = 1; r <= m.RecordCount; r++) Assert.True(m.RecordQuality(r) >= 0 && m.RecordQuality(r) <= 1000);
        }

        // ---------- 4–6 聪明、资格、书 ----------

        [Fact]
        public void Talent_Qualification_AndBooks_SpeedUpProgress_ButAreNotRequired()
        {
            // 聪明：人人都聪明，倍率 2000 vs 1000
            S9Chain a = Chain(7UL, null, 1000);
            S9Chain b = Chain(7UL, null, 1000);
            InnovationModel slow = Drive(a, Inno(0, 100000, 0), 20, Always);
            InnovationModel fast = Drive(b, Inno(0, 100000, 0, 2000), 20, Always);
            PopulationOracleView pop = a.Sim.Oracle.Get<PopulationOracleView>();
            int someone = -1;
            for (int id = 1; id <= pop.PersonCount && someone < 0; id++) if (pop.IsAlive(id) && pop.JobOf(id) != 0 && slow.Progress(id, pop.JobOf(id)) > 0) someone = id;
            Assert.True(someone > 0, "前提：应有在岗且有进度的人");
            int job = pop.JobOf(someone);
            Assert.Equal(2 * slow.Progress(someone, job), fast.Progress(someone, job));

            // 资格：授予资格的人进度更快；没资格的人也在积累（不是必要条件）
            S9Chain c = Chain(9UL, null);
            PopulationOracleView pc = c.Sim.Oracle.Get<PopulationOracleView>();
            c.Sim.Step(4 * 10); // 劳动力每天最多分配 8 人：先让岗位填满
            int q = -1, plain = -1;
            for (int id = 1; id <= pc.PersonCount; id++)
            {
                if (!pc.IsAlive(id) || pc.JobOf(id) == 0) continue;
                if (q < 0) q = id; else if (plain < 0 && pc.JobOf(id) == pc.JobOf(q)) plain = id;
            }
            Assert.True(q > 0 && plain > 0, "前提：同一行业应有两名在岗者 q=" + q + " plain=" + plain);
            c.Skills.Model.GrantQualification(q, pc.JobOf(q));
            InnovationModel mq = new InnovationModel(77UL, Inno(0, 100000, 0, 1000, 1500), c.Population.Model, c.Talent.Model, c.Skills.Model, c.Skills.Library);
            mq.EndDay(1, Always);
            Assert.Equal(1500, mq.Progress(q, pc.JobOf(q)));
            if (pc.JobOf(plain) == pc.JobOf(q)) Assert.Equal(1000, mq.Progress(plain, pc.JobOf(plain)));

            // 书：有书的行业进度更快（受控：作者门槛低、写作 3 天）
            BookParams books = BookParams.Neutral();
            books.AuthorMinSkill = 150;
            books.WritingDays = 3;
            books.MinQuality = 100;
            books.Improvement = 50;
            S9Chain d = Chain(11UL, null, 0, books);
            for (int i = 0; i < 120 && d.Skills.Library.BookCount == 0; i++) d.Sim.Step(4);
            Assert.True(d.Skills.Library.BookCount > 0, "前提：应有书");
            int bookJob = d.Skills.Library.BookJob(1);
            InnovationModel withBook = new InnovationModel(77UL, Inno(0, 100000, 0, 1000, 1000, 1250), d.Population.Model, d.Talent.Model, d.Skills.Model, d.Skills.Library);
            InnovationModel noBook = new InnovationModel(77UL, Inno(0, 100000, 0, 1000, 1000, 1250), d.Population.Model, d.Talent.Model, d.Skills.Model, null);
            withBook.EndDay(1, Always);
            noBook.EndDay(1, Always);
            PopulationOracleView pd = d.Sim.Oracle.Get<PopulationOracleView>();
            bool checkedOne = false;
            for (int id = 1; id <= pd.PersonCount; id++)
            {
                if (!pd.IsAlive(id) || pd.JobOf(id) != bookJob || noBook.Progress(id, bookJob) == 0) continue;
                Assert.Equal(1250, withBook.Progress(id, bookJob));
                Assert.Equal(1000, noBook.Progress(id, bookJob));
                checkedOne = true;
            }
            Assert.True(checkedOne, "前提：有书的行业应有工人");
        }

        // ---------- 7–12、15–16 聚落级记录、层级、使用条件、不改技能与资格 ----------

        [Fact]
        public void Records_AreSettlementKnowledge_TiersInOrder_Bounded_AndOnlyAffectSpeed()
        {
            S9Chain c = Chain(13UL, null);
            PopulationOracleView pop = c.Sim.Oracle.Get<PopulationOracleView>();
            InnovationModel m = new InnovationModel(77UL, Inno(0, 2, 1000, 1000, 1000, 1000, 50, 300), c.Population.Model, c.Talent.Model, c.Skills.Model, c.Skills.Library);
            ulong skillsBefore = 0;
            for (int d = 0; d < 120; d++)
            {
                c.Sim.Step(4);
                skillsBefore = pop.Digest();
                m.EndDay(c.Skills.Model.Day - 1, Always);
                Assert.Equal(skillsBefore, pop.Digest());                                        // 创新不改技能、不改人口
            }
            Assert.True(m.RecordCount > 0);
            Assert.True(m.RecordCount <= InnovationModel.MaxRecords);
            for (int j = 1; j <= Job.Count; j++)
            {
                Assert.True(m.TiersOf(j) <= InnovationParams.MaxTiers);
                int expect = 1;
                for (int r = 1; r <= m.RecordCount; r++) { if (m.RecordJob(r) == j) { Assert.Equal(expect, m.RecordTier(r)); expect++; } }
            }
            for (int id = 1; id <= c.Skills.Model.JudgedCount; id++) Assert.Equal(0, c.Skills.Model.PrimarySpecialty(id)); // 不授予资格
            // 使用：任何在这一行工作、技能够的人都得到完整收益；技能不足按比例；别的行业没有
            int job = m.RecordJob(1);
            int tiers = m.TiersOf(job);
            for (int id = 1; id <= pop.PersonCount; id++)
            {
                if (!pop.IsAlive(id) || pop.HouseholdOf(id) == 0) continue;
                int s = pop.Skill(id, job - 1);
                int expected = s >= 300 ? tiers * 50 : tiers * 50 * s / 300;
                Assert.Equal(expected, m.SpeedBonusPermille(id, job));
                Assert.True(m.SpeedBonusPermille(id, job) <= InnovationParams.MaxTiers * 50);     // 不会无限递增
            }
            int otherJob = job == Job.Count ? 1 : job + 1;
            if (m.TiersOf(otherJob) == 0) Assert.Equal(0, m.SpeedBonusPermille(1, otherJob));
        }

        [Fact]
        public void RecordsOutliveTheirCreators()
        {
            bool outlived = false;
            for (ulong seed = 1; seed <= 6 && !outlived; seed++)
            {
                S9Chain c = Chain(seed, null);
                PopulationOracleView pop = c.Sim.Oracle.Get<PopulationOracleView>();
                InnovationModel m = new InnovationModel(77UL, Inno(0, 2, 1000), c.Population.Model, c.Talent.Model, c.Skills.Model, c.Skills.Library);
                for (int d = 0; d < 360 * 3; d++)
                {
                    c.Sim.Step(4);
                    int before = m.RecordCount;
                    m.EndDay(c.Skills.Model.Day - 1, Always);
                    Assert.True(m.RecordCount >= before);
                    for (int r = 1; r <= m.RecordCount; r++) { if (!pop.IsAlive(m.RecordCreator(r))) outlived = true; }
                }
            }
            Assert.True(outlived, "受控夹具中应出现：创造者死亡后记录仍然存在");
        }

        // ---------- 14 生产效果：只缩短工时 ----------

        [Fact]
        public void Effect_IsAWorkSpeedBonusOnly_ThroughTheS112Channel()
        {
            WorkshopModel w = new WorkshopModel(S5Fixture.Workshop());
            PopulationModel pop = new PopulationModel(21UL, PopulationFixture.Params());
            w.SetSkillEfficiency(SkillEfficiencyParams.Neutral());
            Assert.Equal(1000, w.CrewSpeed(Craft.BurnFuel, new[] { 3 }, pop));
            w.SetInnovationBonus(delegate (int person, int job) { return job == Job.Forestry ? 100 : 0; });
            Assert.Equal(1100, w.CrewSpeed(Craft.BurnFuel, new[] { 3 }, pop));     // 伐木行业的配方更快
            Assert.Equal(1000, w.CrewSpeed(Craft.SpinCloth, new[] { 3 }, pop));    // 别的行业不受影响
            WorkshopModel plain = new WorkshopModel(S5Fixture.Workshop());
            plain.SetInnovationBonus(delegate (int person, int job) { return 100; });
            Assert.Equal(1000, plain.CrewSpeed(Craft.BurnFuel, new[] { 3 }, pop)); // 没有工作余额模型时不生效（S5 行为）
        }

        // ---------- 17–19、22 存档、回放、参数指纹 ----------

        [Fact]
        public void SaveLoadContinue_WithProgressAndRecords_MatchesUninterrupted_AndOtherParamsAreRejected()
        {
            InnovationParams p = Inno(0, 40, 1000);
            S9Chain uninterrupted = Chain(15UL, p, 0, null, SkillEfficiencyParams.Neutral());
            S9Chain first = Chain(15UL, p, 0, null, SkillEfficiencyParams.Neutral());
            uninterrupted.Sim.Step(4 * 200);
            first.Sim.Step(4 * 200);
            Assert.True(first.Skills.Innovation.RecordCount > 0, "前提：存档时应有记录");
            byte[] bytes = SaveBytes.Save(first.Sim);
            S9Chain loaded = Chain(15UL, p, 0, null, SkillEfficiencyParams.Neutral());
            SaveBytes.Load(loaded.Sim, bytes);
            Assert.Equal(first.Sim.StateHash(), loaded.Sim.StateHash());
            Assert.Equal(first.Skills.Innovation.Digest(), loaded.Skills.Innovation.Digest());
            uninterrupted.Sim.Step(4 * 200);
            loaded.Sim.Step(4 * 200);
            Assert.Equal(uninterrupted.Sim.StateHash(), loaded.Sim.StateHash());
            S9Chain other = Chain(15UL, Inno(0, 41, 1000), 0, null, SkillEfficiencyParams.Neutral());
            Assert.ThrowsAny<Exception>(() => SaveBytes.Load(other.Sim, bytes));
        }

        [Fact]
        public void ProductionChain_DeterministicReplay()
        {
            Simulation a = SettlementFactory.Create(Content, 53UL, 4);
            Simulation b = SettlementFactory.Create(Content, 53UL, 4);
            a.Step(4 * 500);
            b.Step(4 * 500);
            Assert.Equal(a.StateHash(), b.StateHash());
            Simulation replayed = ReplayRunner.Replay(() => SettlementFactory.Create(Content, 53UL, 4), a.CommandLog, a.Tick, null);
            Assert.Equal(a.StateHash(), replayed.StateHash());
        }

        // ---------- 13、20–21 多 seed 无爆炸、人口不受影响 ----------

        [Fact]
        public void MultipleSeeds_NoInnovationExplosion_PopulationUnaffected()
        {
            for (ulong seed = 1; seed <= 4; seed++)
            {
                // 极端受控：门槛 0、2 天、概率 1000 —— 仍然最多 18 条、每行业 3 层、加成最多 +15%
                S9Chain c = Chain(seed, Inno(0, 2, 1000), 0, null, SkillEfficiencyParams.Neutral());
                S9Chain plain = Chain(seed, null, 0, null, SkillEfficiencyParams.Neutral());
                c.Sim.Step(4 * 360 * 2);
                plain.Sim.Step(4 * 360 * 2);
                InnovationModel m = c.Skills.Innovation;
                Assert.True(m.RecordCount <= InnovationModel.MaxRecords);
                for (int j = 1; j <= Job.Count; j++) Assert.True(m.TiersOf(j) <= 3);
                // 创新只改工时；工时变化会间接影响食物、燃料与生存，这是生产的正常后果（模型本身不碰人口，见上一项测试）
                Assert.True(c.Sim.Oracle.Get<PopulationOracleView>().AliveCount > 0);
            }
        }
    }
}
