using System;
using System.Collections.Generic;
using System.IO;
using Colony.Core.Education;
using Colony.Core.Kernel;
using Colony.Core.Population;
using Colony.Core.Talent;
using Colony.IO;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Colony.Tests
{
    /// <summary>
    /// S11.1 人才基础：先天聪明的判定（概率 + 8% 占比上限）、永久保留、Speed / Ceiling / Teaching 三项钩子、
    /// 中性参数下与 S6 逐字节相同、确定性、存档。数值是暂定的，这里只测机制与已确认的规则。
    /// </summary>
    public class S11TalentTests
    {
        private static string Content { get { return RepoPaths.Combine("content"); } }

        private static TalentParams Params(int chance, int cap, int learn, int skillCap, int teach)
        {
            TalentParams p = new TalentParams();
            p.InnateChancePermille = chance;
            p.InnateCapPermille = cap;
            p.LearnSpeedPermille = learn;
            p.SkillCap = skillCap;
            p.TeachPermille = teach;
            return p;
        }

        private static S9Chain Chain(ulong seed, TalentParams talent)
        {
            return S9Fixture.BuildChain(seed, 4, S7Fixture.Lifecycle(), HealthFixture.Params(), S8Fixture.Norms(), S9Fixture.External(), 0, talent);
        }

        private static void Days(Simulation sim, int days) { sim.Step(days * sim.Config.TicksPerDay); }

        // ---- 参数文件 ----

        [Fact]
        public void ContentFile_IsRegisteredExactly_AndParses()
        {
            JObject root = JObject.Parse(File.ReadAllText(Path.Combine(Content, "talent.json")));
            List<string> leaves = TalentParamFile.LeafPaths(root);
            List<string> registered = new List<string>(TalentParamFile.RegisteredPaths());
            leaves.Sort(StringComparer.Ordinal);
            registered.Sort(StringComparer.Ordinal);
            Assert.Equal(registered, leaves);
            TalentParams p = TalentParamFile.Parse(root);
            Assert.Equal(80, p.InnateCapPermille); // 已确认：先天聪明最多约 8%
        }

        [Fact]
        public void ParamFile_RejectsUnregisteredMissingNonIntegerAndOutOfRange()
        {
            string ok = "{\"innate\":{\"chance_permille\":60,\"cap_permille\":80},\"effect\":{\"learn_speed_permille\":1500,\"skill_cap\":1000,\"teach_permille\":1300}}";
            Assert.NotNull(TalentParamFile.Parse(JObject.Parse(ok)));
            Assert.Throws<InvalidDataException>(() => TalentParamFile.Parse(JObject.Parse(ok.Replace("\"teach_permille\":1300", "\"teach_permille\":1300,\"x\":1"))));
            Assert.Throws<InvalidDataException>(() => TalentParamFile.Parse(JObject.Parse(ok.Replace(",\"teach_permille\":1300", ""))));
            Assert.Throws<InvalidDataException>(() => TalentParamFile.Parse(JObject.Parse(ok.Replace("1500", "1.5"))));
            Assert.Throws<ArgumentException>(() => TalentParamFile.Parse(JObject.Parse(ok.Replace("\"skill_cap\":1000", "\"skill_cap\":1001"))));
            Assert.Throws<ArgumentException>(() => TalentParamFile.Parse(JObject.Parse(ok.Replace("\"chance_permille\":60", "\"chance_permille\":-1"))));
        }

        // ---- 中性：没有人聪明时，S6 学习与 S9 链路的一切逐字节不变 ----

        [Fact]
        public void NobodyTalented_LeavesTheFrozenS9ChainByteIdentical()
        {
            S9Chain plain = S9Fixture.BuildChain(7UL, 4, S7Fixture.Lifecycle(), HealthFixture.Params(), S8Fixture.Norms(), S9Fixture.External(), 0);
            S9Chain neutral = Chain(7UL, Params(0, 80, 1500, 1000, 1300));
            Days(plain.Sim, 400);
            Days(neutral.Sim, 400);
            Assert.Equal(plain.Sim.Oracle.Get<PopulationOracleView>().Digest(), neutral.Sim.Oracle.Get<PopulationOracleView>().Digest());
            Assert.Equal(plain.Sim.Oracle.Get<EducationOracleView>().Digest(), neutral.Sim.Oracle.Get<EducationOracleView>().Digest());
            Assert.Equal(0, neutral.Talent.Model.TalentedAlive);
        }

        [Fact]
        public void NeutralMultipliers_EvenForTalentedPeople_LeaveLearningUnchanged()
        {
            // 人人都是聪明人才，但三项作用都等于普通人（倍率 1000、上限 = 普通上限）：学习结果必须与没有人才系统时相同
            int normalCap = S6Fixture.Education().SkillCap;
            S9Chain plain = S9Fixture.BuildChain(9UL, 4, S7Fixture.Lifecycle(), HealthFixture.Params(), S8Fixture.Norms(), S9Fixture.External(), 0);
            S9Chain all = Chain(9UL, Params(1000, 1000, 1000, normalCap, 1000));
            Days(plain.Sim, 300);
            Days(all.Sim, 300);
            Assert.True(all.Talent.Model.TalentedAlive > 0);
            Assert.Equal(plain.Sim.Oracle.Get<PopulationOracleView>().Digest(), all.Sim.Oracle.Get<PopulationOracleView>().Digest());
            Assert.Equal(plain.Sim.Oracle.Get<EducationOracleView>().Digest(), all.Sim.Oracle.Get<EducationOracleView>().Digest());
        }

        // ---- 判定规则 ----

        [Fact]
        public void InitialSurvivors_AreJudged_AndTheEightPercentCapHolds()
        {
            for (ulong seed = 1; seed <= 20; seed++)
            {
                S9Chain c = Chain(seed, Params(1000, 80, 1500, 1000, 1300)); // 人人都是候选：上限必然起作用
                TalentModel m = c.Talent.Model;
                PopulationOracleView pop = c.Sim.Oracle.Get<PopulationOracleView>();
                Assert.Equal(pop.AliveCount, m.JudgedCount);
                Assert.True((long)m.InnateAlive * 1000 <= 80L * pop.AliveCount);
                Assert.True((long)(m.InnateAlive + 1) * 1000 > 80L * pop.AliveCount, "上限应当恰好用满");
                for (int id = 1; id <= m.JudgedCount; id++) { if (m.IsTalented(id)) Assert.Equal(0, m.AcquiredDay(id)); }
            }
        }

        [Fact]
        public void Judgement_IsDeterministicPerSeed_AndSeedsDiffer()
        {
            S9Chain a = Chain(3UL, Params(300, 1000, 1500, 1000, 1300));
            S9Chain b = Chain(3UL, Params(300, 1000, 1500, 1000, 1300));
            Assert.Equal(a.Talent.Model.Digest(), b.Talent.Model.Digest());
            bool differs = false;
            for (ulong seed = 4; seed <= 12 && !differs; seed++)
            {
                if (Chain(seed, Params(300, 1000, 1500, 1000, 1300)).Talent.Model.Digest() != a.Talent.Model.Digest()) differs = true;
            }
            Assert.True(differs);
        }

        [Fact]
        public void NewPeople_AreJudgedOnTheDayTheyAppear_AndTalentIsPermanent()
        {
            // 受控夹具：提高出生概率，保证有新生儿（不依赖自然种子碰运气）
            Colony.Core.Lifecycle.LifecycleParams life = S7Fixture.Lifecycle();
            life.BirthChance10k = 2000;
            S9Chain c = S9Fixture.BuildChain(5UL, 4, life, HealthFixture.Params(), S8Fixture.Norms(), S9Fixture.External(), 0, Params(1000, 1000, 1500, 1000, 1300));
            TalentModel m = c.Talent.Model;
            PopulationOracleView pop = c.Sim.Oracle.Get<PopulationOracleView>();
            int initial = m.JudgedCount;
            bool[] wasTalented = new bool[pop.PersonCount + 1];
            for (int day = 1; day <= 360; day++)
            {
                Days(c.Sim, 1);
                int born = 0;
                for (int id = 1; id <= pop.PersonCount; id++) { if (pop.HouseholdOf(id) != 0) born++; }
                Assert.Equal(born, m.JudgedCount);
                for (int id = 1; id <= m.JudgedCount; id++)
                {
                    if (wasTalented[id]) Assert.True(m.IsTalented(id), "聪明能力必须永久保留（包括死后）");
                    wasTalented[id] = m.IsTalented(id);
                }
            }
            Assert.True(m.JudgedCount > initial, "受控夹具一年内必须有新生儿被判定");
            for (int id = initial + 1; id <= m.JudgedCount; id++) { if (m.IsTalented(id)) Assert.True(m.AcquiredDay(id) > 0); }
        }

        // ---- 三项作用的方向 ----

        [Fact]
        public void Ceiling_TalentedMayExceedTheNormalCap_OthersNever()
        {
            int normalCap = S6Fixture.Education().SkillCap;
            S9Chain c = Chain(11UL, Params(300, 1000, 10000, 1000, 1000));
            Days(c.Sim, 360 * 2);
            TalentModel m = c.Talent.Model;
            PopulationOracleView pop = c.Sim.Oracle.Get<PopulationOracleView>();
            for (int id = 1; id <= m.JudgedCount; id++)
            {
                for (int k = 0; k < pop.SkillCount; k++)
                {
                    int s = pop.Skill(id, k);
                    Assert.True(s <= m.SkillCapOf(id));
                    if (!m.IsTalented(id) && s > normalCap) Assert.True(false, "普通人的技能超过普通上限（初始技能除外不应发生）: 人 " + id);
                }
            }
        }

        [Fact]
        public void Speed_AndTeaching_IncreaseTotalLearning()
        {
            S9Chain none = Chain(13UL, Params(0, 1000, 1500, 1000, 1300));
            S9Chain fast = Chain(13UL, Params(1000, 1000, 2000, 1000, 1000));
            S9Chain teach = Chain(13UL, Params(1000, 1000, 1000, S6Fixture.Education().SkillCap, 2000));
            Days(none.Sim, 360);
            Days(fast.Sim, 360);
            Days(teach.Sim, 360);
            EducationOracleView n = none.Sim.Oracle.Get<EducationOracleView>();
            EducationOracleView f = fast.Sim.Oracle.Get<EducationOracleView>();
            EducationOracleView t = teach.Sim.Oracle.Get<EducationOracleView>();
            long totalNone = n.GainedBy(EducationModel.SourceWork) + n.GainedBy(EducationModel.SourceTeach) + n.GainedBy(EducationModel.SourceApprentice);
            long totalFast = f.GainedBy(EducationModel.SourceWork) + f.GainedBy(EducationModel.SourceTeach) + f.GainedBy(EducationModel.SourceApprentice);
            Assert.True(totalFast > totalNone, "学习速度应提高总成长: " + totalFast + " vs " + totalNone);
            // Teaching 只作用于授课与学徒，不作用于做工
            Assert.True(t.GainedBy(EducationModel.SourceTeach) + t.GainedBy(EducationModel.SourceApprentice)
                > n.GainedBy(EducationModel.SourceTeach) + n.GainedBy(EducationModel.SourceApprentice));
        }

        // ---- 视图 ----

        [Fact]
        public void PlayerView_ShowsWhoIsTalented_ConsistentWithTheTruth()
        {
            S9Chain c = Chain(2UL, Params(1000, 1000, 1500, 1000, 1300));
            TalentPlayerView player = c.Sim.Player.Get<TalentPlayerView>();
            TalentOracleView oracle = c.Sim.Oracle.Get<TalentOracleView>();
            Assert.Equal(oracle.TalentedAlive, player.TalentedAlive);
            for (int id = 1; id <= oracle.JudgedCount; id++) Assert.Equal(oracle.IsTalented(id), player.IsTalented(id));
        }

        // ---- 存档与确定性（生产链路）----

        [Fact]
        public void ProductionChain_SaveLoadContinue_MatchesUninterrupted()
        {
            Simulation uninterrupted = SettlementFactory.Create(Content, 31UL, 4);
            Simulation first = SettlementFactory.Create(Content, 31UL, 4);
            Days(uninterrupted, 200);
            Days(first, 200);
            byte[] bytes = SaveBytes.Save(first);
            Simulation loaded = SettlementFactory.Create(Content, 31UL, 4);
            SaveBytes.Load(loaded, bytes);
            Assert.Equal(first.StateHash(), loaded.StateHash());
            Assert.Equal(first.Oracle.Get<TalentOracleView>().Digest(), loaded.Oracle.Get<TalentOracleView>().Digest());
            Days(uninterrupted, 200);
            Days(loaded, 200);
            Assert.Equal(uninterrupted.StateHash(), loaded.StateHash());
        }

        [Fact]
        public void SaveFromAnotherTalentParameterSet_IsRejected()
        {
            S9Chain a = Chain(8UL, Params(300, 1000, 1500, 1000, 1300));
            Days(a.Sim, 30);
            S9Chain b = Chain(8UL, Params(300, 1000, 1600, 1000, 1300));
            Assert.ThrowsAny<Exception>(() => SaveBytes.Load(b.Sim, SaveBytes.Save(a.Sim)));
        }

        [Fact]
        public void Reader_RejectsTalentOnUnjudgedPeople()
        {
            S9Chain a = Chain(8UL, Params(1000, 1000, 1500, 1000, 1300));
            TalentModel m = a.Talent.Model;
            byte[] raw;
            using (MemoryStream ms = new MemoryStream())
            {
                using (BinaryWriter w = new BinaryWriter(ms)) m.Serialize(new BinarySerializer(w));
                raw = ms.ToArray();
            }
            // 布局：人数(4) 已判定(4) 然后每人 类型(1) 获得日(4)。把最后一个（未判定的预留位）标成先天聪明
            int people = BitConverter.ToInt32(raw, 0);
            Assert.True(m.JudgedCount < people);
            raw[8 + (people - 1) * 5] = TalentModel.Innate;
            S9Chain b = Chain(8UL, Params(1000, 1000, 1500, 1000, 1300));
            using (MemoryStream ms = new MemoryStream(raw, false))
            using (BinaryReader r = new BinaryReader(ms))
            {
                Assert.Throws<InvalidDataException>(() => b.Talent.Model.Serialize(new BinarySerializer(r)));
            }
        }
    }
}
