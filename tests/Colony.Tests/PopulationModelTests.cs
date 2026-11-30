using System.Collections.Generic;
using System.IO;
using Colony.Core.Population;
using Xunit;

namespace Colony.Tests
{
    /// <summary>人口模型本身：初始生成、ID、家户、逐日推进、序列化。全部用冻结的人口参数。</summary>
    public class PopulationModelTests
    {
        private static readonly ulong[] Seeds = new ulong[] { 0UL, 1UL, 13UL, 42UL, 20261031UL, 18446744073709551615UL };

        private static PopulationModel Make(ulong seed)
        {
            return new PopulationModel(seed, PopulationFixture.Params());
        }

        [Fact]
        public void SameSeedAndParams_GiveIdenticalPopulations()
        {
            for (int i = 0; i < Seeds.Length; i++)
            {
                PopulationModel a = Make(Seeds[i]);
                PopulationModel b = Make(Seeds[i]);
                Assert.Equal(a.Digest(), b.Digest());
                Assert.Equal(PopulationFixture.SerializeModel(a), PopulationFixture.SerializeModel(b));
            }
        }

        [Fact]
        public void DifferentSeeds_GiveDifferentPopulations()
        {
            HashSet<ulong> digests = new HashSet<ulong>();
            for (int i = 0; i < Seeds.Length; i++) digests.Add(Make(Seeds[i]).Digest());
            Assert.Equal(Seeds.Length, digests.Count);
        }

        [Fact]
        public void DifferentParams_ChangeThePopulation()
        {
            PopulationParams p = PopulationFixture.Params();
            ulong before = new PopulationModel(7UL, p).Digest();
            p.SkillMax = p.SkillMax - 1;
            Assert.True(before != new PopulationModel(7UL, p).Digest());
        }

        [Fact]
        public void InitialCount_IsWithinTheConfiguredRange_AndVariesAcrossSeeds()
        {
            PopulationParams p = PopulationFixture.Params();
            HashSet<int> counts = new HashSet<int>();
            for (ulong seed = 0; seed < 300; seed++)
            {
                PopulationModel m = new PopulationModel(seed, p);
                Assert.InRange(m.PersonCount, p.CountMin, p.CountMax);
                Assert.Equal(m.PersonCount, m.AliveCount);
                counts.Add(m.PersonCount);
            }
            Assert.True(counts.Count > 1, "300 个种子的初始人口数完全相同，随机没有起作用");
        }

        [Fact]
        public void CountRange_CanBeCollapsedToExactlyOneValue()
        {
            PopulationParams p = PopulationFixture.Params();
            p.CountMin = 17;
            p.CountMax = 17;
            for (ulong seed = 0; seed < 20; seed++) Assert.Equal(17, new PopulationModel(seed, p).PersonCount);
        }

        [Fact]
        public void EveryInitialValue_IsWithinItsConfiguredRange()
        {
            PopulationParams p = PopulationFixture.Params();
            for (int s = 0; s < Seeds.Length; s++)
            {
                PopulationModel m = new PopulationModel(Seeds[s], p);
                Assert.Equal(p.SkillCount, m.SkillCount);
                for (int id = 1; id <= m.PersonCount; id++)
                {
                    Assert.True(m.IsAlive(id));
                    Assert.InRange(m.AgeDays(id), p.AgeMinYears * 360, p.AgeMaxYears * 360 + 359);
                    Assert.InRange(m.Health(id), p.HealthMin, p.HealthMax);
                    Assert.InRange(m.Stamina(id), p.StaminaMin, p.StaminaMax);
                    Assert.Equal(PopulationModel.NoJob, m.JobOf(id));
                    for (int k = 0; k < m.SkillCount; k++) Assert.InRange(m.Skill(id, k), p.SkillMin, p.SkillMax);
                }
            }
        }

        [Fact]
        public void InitialValues_ActuallyVaryBetweenPeople()
        {
            PopulationParams p = PopulationFixture.Params();
            p.CountMin = 100;
            p.CountMax = 100;
            PopulationModel m = new PopulationModel(5UL, p);
            HashSet<int> ages = new HashSet<int>();
            HashSet<int> health = new HashSet<int>();
            HashSet<int> stamina = new HashSet<int>();
            HashSet<int> skill0 = new HashSet<int>();
            for (int id = 1; id <= m.PersonCount; id++)
            {
                ages.Add(m.AgeDays(id));
                health.Add(m.Health(id));
                stamina.Add(m.Stamina(id));
                skill0.Add(m.Skill(id, 0));
            }
            Assert.True(ages.Count > 20 && health.Count > 20 && stamina.Count > 20 && skill0.Count > 20,
                "100 个人的字段取值几乎相同：年龄 " + ages.Count + "，健康 " + health.Count + "，体力 " + stamina.Count + "，技能 " + skill0.Count);
        }

        [Fact]
        public void Ids_AreStableSequentialIntegersStartingAtOne()
        {
            PopulationModel m = Make(13UL);
            Assert.Equal(m.PersonCount + 1, m.NextPersonId);
            Assert.Equal(m.HouseholdCount + 1, m.NextHouseholdId);
            Assert.Throws<System.ArgumentOutOfRangeException>(() => m.IsAlive(0));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => m.IsAlive(m.PersonCount + 1));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => m.HouseholdMemberCount(0));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => m.HouseholdMemberCount(m.HouseholdCount + 1));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => m.Skill(1, m.SkillCount));
            int[] before = new int[m.PersonCount];
            for (int id = 1; id <= m.PersonCount; id++) before[id - 1] = m.HouseholdOf(id);
            for (int d = 0; d < 400; d++) m.StepDay();
            for (int id = 1; id <= m.PersonCount; id++) Assert.Equal(before[id - 1], m.HouseholdOf(id));
            Assert.Equal(m.PersonCount + 1, m.NextPersonId);
        }

        [Fact]
        public void Households_AreValidPartitionsOfThePeople()
        {
            PopulationParams p = PopulationFixture.Params();
            for (ulong seed = 0; seed < 60; seed++)
            {
                PopulationModel m = new PopulationModel(seed, p);
                Assert.True(m.HouseholdCount >= 1);
                int[] seen = new int[m.PersonCount + 1];
                int total = 0;
                for (int h = 1; h <= m.HouseholdCount; h++)
                {
                    int size = m.HouseholdMemberCount(h);
                    Assert.True(size >= 1, "家户 " + h + " 是空的");
                    Assert.True(size <= p.HouseholdSizeMax, "家户 " + h + " 超过大小上限");
                    if (h < m.HouseholdCount) Assert.True(size >= p.HouseholdSizeMin, "非最后一个家户 " + h + " 小于大小下限");
                    int previous = 0;
                    for (int i = 0; i < size; i++)
                    {
                        int id = m.HouseholdMemberAt(h, i);
                        Assert.InRange(id, 1, m.PersonCount);
                        Assert.True(id > previous, "家户 " + h + " 的成员没有按人 ID 升序");
                        previous = id;
                        seen[id]++;
                        Assert.Equal(h, m.HouseholdOf(id));
                    }
                    total += size;
                }
                Assert.Equal(m.PersonCount, total);
                for (int id = 1; id <= m.PersonCount; id++) Assert.True(seen[id] == 1, "人 " + id + " 出现在 " + seen[id] + " 个家户里");
            }
        }

        [Fact]
        public void Households_CanBeForcedToSingletonsAndToOneBigHousehold()
        {
            PopulationParams p = PopulationFixture.Params();
            p.HouseholdSizeMin = 1;
            p.HouseholdSizeMax = 1;
            PopulationModel singles = new PopulationModel(3UL, p);
            Assert.Equal(singles.PersonCount, singles.HouseholdCount);

            p = PopulationFixture.Params();
            p.HouseholdSizeMin = PopulationParams.MaxSupportedPopulation;
            p.HouseholdSizeMax = PopulationParams.MaxSupportedPopulation;
            PopulationModel one = new PopulationModel(3UL, p);
            Assert.Equal(1, one.HouseholdCount);
            Assert.Equal(one.PersonCount, one.HouseholdMemberCount(1));
        }

        [Fact]
        public void StepDay_AdvancesEveryAliveAgeByExactlyOneDay_AndNothingElse()
        {
            PopulationModel m = Make(13UL);
            int n = m.PersonCount;
            int[] age = new int[n];
            int[] health = new int[n];
            int[] stamina = new int[n];
            for (int id = 1; id <= n; id++) { age[id - 1] = m.AgeDays(id); health[id - 1] = m.Health(id); stamina[id - 1] = m.Stamina(id); }
            int households = m.HouseholdCount;
            for (int day = 1; day <= 800; day++)
            {
                m.StepDay();
                for (int id = 1; id <= n; id++)
                {
                    Assert.Equal(age[id - 1] + day, m.AgeDays(id));
                    Assert.Equal(health[id - 1], m.Health(id));
                    Assert.Equal(stamina[id - 1], m.Stamina(id));
                    Assert.True(m.IsAlive(id));
                }
            }
            Assert.Equal(n, m.PersonCount);
            Assert.Equal(households, m.HouseholdCount);
        }

        [Fact]
        public void HealthAndStamina_StayWithinBounds_EvenAtTheExtremeRanges()
        {
            PopulationParams p = PopulationFixture.Params();
            p.CountMin = 50;
            p.CountMax = 50;
            p.HealthMin = 0;
            p.HealthMax = PopulationModel.MaxVital;
            p.StaminaMin = 0;
            p.StaminaMax = PopulationModel.MaxVital;
            p.SkillMin = 0;
            p.SkillMax = PopulationModel.MaxVital;
            PopulationModel m = new PopulationModel(9UL, p);
            for (int day = 0; day < 1500; day++)
            {
                m.StepDay();
                if (day % 100 != 0) continue;
                for (int id = 1; id <= m.PersonCount; id++)
                {
                    Assert.InRange(m.Health(id), 0, PopulationModel.MaxVital);
                    Assert.InRange(m.Stamina(id), 0, PopulationModel.MaxVital);
                }
            }
        }

        [Fact]
        public void Serialize_RoundTripsExactly()
        {
            PopulationModel original = Make(13UL);
            for (int d = 0; d < 123; d++) original.StepDay();
            byte[] bytes = PopulationFixture.SerializeModel(original);

            PopulationModel restored = Make(999UL);
            PopulationFixture.DeserializeModel(restored, bytes);
            Assert.Equal(original.Digest(), restored.Digest());
            Assert.Equal(bytes, PopulationFixture.SerializeModel(restored));
            for (int d = 0; d < 50; d++)
            {
                original.StepDay();
                restored.StepDay();
            }
            Assert.Equal(original.Digest(), restored.Digest());
        }

        [Fact]
        public void Digest_ChangesWhenAnyStateChanges()
        {
            PopulationModel m = Make(13UL);
            ulong d0 = m.Digest();
            m.StepDay();
            Assert.True(m.Digest() != d0);
        }

        [Fact]
        public void Deserialize_RejectsCorruptedState()
        {
            PopulationModel source = Make(13UL);
            byte[] good = PopulationFixture.SerializeModel(source);
            int skills = source.SkillCount;
            // 布局：4 个头字段（skillCount, nextPerson, nextHousehold, count），之后每个人 6 + skillCount 个 int：alive, age, health, stamina, household, job, skills...
            int header = 16;
            int personSize = (6 + skills) * 4;

            // 健康超出上限
            byte[] bad = (byte[])good.Clone();
            WriteInt(bad, header + 8, PopulationModel.MaxVital + 1);
            Assert.Throws<InvalidDataException>(() => PopulationFixture.DeserializeModel(Make(13UL), bad));

            // 体力为负
            bad = (byte[])good.Clone();
            WriteInt(bad, header + 12, -1);
            Assert.Throws<InvalidDataException>(() => PopulationFixture.DeserializeModel(Make(13UL), bad));

            // alive 不是 0 或 1
            bad = (byte[])good.Clone();
            WriteInt(bad, header, 2);
            Assert.Throws<InvalidDataException>(() => PopulationFixture.DeserializeModel(Make(13UL), bad));

            // 年龄为负
            bad = (byte[])good.Clone();
            WriteInt(bad, header + 4, -5);
            Assert.Throws<InvalidDataException>(() => PopulationFixture.DeserializeModel(Make(13UL), bad));

            // 人的家户与成员列表不一致
            bad = (byte[])good.Clone();
            WriteInt(bad, header + 16, source.HouseholdCount);
            if (source.HouseholdOf(1) != source.HouseholdCount)
                Assert.Throws<InvalidDataException>(() => PopulationFixture.DeserializeModel(Make(13UL), bad));

            // 技能数量与参数不一致
            bad = (byte[])good.Clone();
            WriteInt(bad, 0, skills + 1);
            Assert.Throws<InvalidDataException>(() => PopulationFixture.DeserializeModel(Make(13UL), bad));

            // 下一个人的 ID 与人数不一致
            bad = (byte[])good.Clone();
            WriteInt(bad, 4, source.PersonCount + 5);
            Assert.Throws<InvalidDataException>(() => PopulationFixture.DeserializeModel(Make(13UL), bad));

            Assert.True(personSize > 0);
        }

        [Fact]
        public void FailedDeserialize_LeavesTheModelUntouched()
        {
            PopulationModel target = Make(13UL);
            ulong before = target.Digest();
            byte[] bad = PopulationFixture.SerializeModel(Make(14UL));
            WriteInt(bad, 16 + 8, PopulationModel.MaxVital + 1);
            Assert.Throws<InvalidDataException>(() => PopulationFixture.DeserializeModel(target, bad));
            Assert.Equal(before, target.Digest());
        }

        private static void WriteInt(byte[] bytes, int offset, int value)
        {
            bytes[offset] = (byte)(value & 0xFF);
            bytes[offset + 1] = (byte)((value >> 8) & 0xFF);
            bytes[offset + 2] = (byte)((value >> 16) & 0xFF);
            bytes[offset + 3] = (byte)((value >> 24) & 0xFF);
        }
    }
}
