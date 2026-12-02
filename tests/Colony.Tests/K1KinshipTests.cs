using System;
using System.IO;
using Colony.Core.Construction;
using Colony.Core.Kernel;
using Colony.Core.Population;
using Colony.Core.Records;
using Colony.IO;
using Colony.Runtime;
using Xunit;

namespace Colony.Tests
{
    /// <summary>
    /// K1 居民亲属模型（DD-010，ADR-0050）：性别、生父母 / 伴侣 / 监护关系、与家户分开、历史保留、存档、确定性；
    /// 以及"K1 不改变模拟"（出生、死亡、经济、住宅）。
    /// </summary>
    public class K1KinshipTests
    {
        private static string Content { get { return RepoPaths.Combine("content"); } }
        private static GameSession NewSession(ulong seed = 12345) { return new GameSession(Content, seed, "normal"); }

        private static PopulationSystem Pop(GameSession s)
        {
            foreach (ISystem sys in s.Simulation.Systems) { PopulationSystem p = sys as PopulationSystem; if (p != null) return p; }
            throw new InvalidOperationException();
        }

        private static KinshipModel Kin(GameSession s) { return Pop(s).Kinship; }

        /// <summary>
        /// 一女一男与第三个人（只用于测试关系写入规则，不代表真实家庭）。K2 起开局居民已有初始家庭关系，
        /// 所以从还没出生的预留人员位里取（亲属模型覆盖全部人员位，它们没有任何关系）。
        /// </summary>
        private static void PickTrio(GameSession s, out int mother, out int father, out int child)
        {
            PopulationModel pop = Pop(s).Model;
            KinshipModel k = Kin(s);
            mother = father = child = 0;
            for (int id = pop.PersonCount; id > pop.BornCount; id--) // K3：从最后的预留位取，避免与真正出生的孩子撞位
            {
                if (k.SexOf(id) == BiologicalSex.Female && mother == 0) mother = id;
                else if (k.SexOf(id) == BiologicalSex.Male && father == 0) father = id;
                else if (child == 0) child = id;
            }
            if (mother > 0 && father > 0 && child > 0) return;
            Assert.Fail("预留人员位不够");
        }

        // 1–3 性别

        [Fact]
        public void Sex_IsDeterministicPerSeedAndResidentId_AndCoversEverySlot()
        {
            GameSession a = NewSession(), b = NewSession();
            KinshipModel ka = Kin(a), kb = Kin(b);
            Assert.Equal(Pop(a).Model.PersonCount, ka.People);          // 含出生 / 落户预留位
            int female = 0;
            for (int id = 1; id <= ka.People; id++)
            {
                Assert.Equal(ka.SexOf(id), kb.SexOf(id));
                Assert.Equal(KinshipModel.SexFor(12345, id), ka.SexOf(id));
                Assert.True(BiologicalSex.IsValid(ka.SexOf(id)));
                if (ka.SexOf(id) == BiologicalSex.Female) female++;
            }
            Assert.InRange(female, ka.People / 5, ka.People * 4 / 5);     // 两种性别都有
            int differ = 0;
            for (int id = 1; id <= 50; id++) if (KinshipModel.SexFor(1, id) != KinshipModel.SexFor(2, id)) differ++;
            Assert.True(differ > 0, "不同种子应给出不同的性别序列");
        }

        [Fact]
        public void Sex_DoesNotDependOnInitialisationOrderOrSlotCount()
        {
            KinshipModel big = new KinshipModel(777, 200), small = new KinshipModel(777, 50);
            for (int id = 1; id <= 50; id++) Assert.Equal(big.SexOf(id), small.SexOf(id));
            for (int id = 200; id >= 1; id--) Assert.Equal(KinshipModel.SexFor(777, id), big.SexOf(id)); // 倒序查询结果相同
        }

        [Fact]
        public void Sex_DoesNotChangeExistingRandomStreams()
        {
            // 人口的年龄、健康、体力、技能：与不带亲属模型、直接用同一种子构造的人口逐人相同（K2.1 起只有家户成员被重组）
            GameSession s = NewSession(42);
            PopulationModel direct = new PopulationModel(42, Pop(s).Parameters, Pop(s).Model.ReservedSlots);
            PopulationModel pop = Pop(s).Model;
            Assert.Equal(direct.BornCount, pop.BornCount);
            for (int id = 1; id <= pop.BornCount; id++)
            {
                Assert.Equal(direct.AgeDays(id), pop.AgeDays(id));
                Assert.Equal(direct.Health(id), pop.Health(id));
                Assert.Equal(direct.Stamina(id), pop.Stamina(id));
                for (int k = 0; k < pop.SkillCount; k++) Assert.Equal(direct.Skill(id, k), pop.Skill(id, k));
            }
            Assert.NotEqual(0u, RngDomain.Kinship);
            foreach (uint d in new uint[] { RngDomain.Population, RngDomain.Relation, RngDomain.Lifecycle, RngDomain.External, RngDomain.Talent }) Assert.NotEqual(d, RngDomain.Kinship);
        }

        // 4–7 关系规则

        [Fact]
        public void BiologicalParent_IsDirected_AndChildrenAreDerivedNotStoredTwice()
        {
            GameSession s = NewSession();
            KinshipModel k = Kin(s);
            int m, f, c;
            PickTrio(s, out m, out f, out c);
            int baseCount = k.Count, baseRejected = k.Rejected; // K2：开局家庭关系
            Assert.Equal(KinshipResult.Ok, k.AddBiologicalParent(m, c, 0));
            Assert.Equal(KinshipResult.Ok, k.AddBiologicalParent(f, c, 0));
            Assert.Equal(baseCount + 2, k.Count);                                     // 两条，没有反向副本
            Assert.Equal(new[] { Math.Min(m, f), Math.Max(m, f) }, k.BiologicalParents(c));
            Assert.Equal(new[] { c }, k.BiologicalChildren(m));
            Assert.Empty(k.BiologicalParents(m));                         // 方向：母亲不是孩子的孩子
            Assert.Empty(k.BiologicalChildren(c));
            Assert.Equal(KinshipType.BiologicalParent, k.TypeOf(baseCount + 1));
            Assert.Equal(m, k.SubjectOf(baseCount + 1));
            Assert.Equal(c, k.TargetOf(baseCount + 1));
            // 重复、第三个生父母、自指、祖先环都被拒绝
            Assert.Equal(KinshipResult.Duplicate, k.AddBiologicalParent(m, c, 0));
            int third = 1;
            while (third == m || third == f || third == c) third++;
            Assert.Equal(KinshipResult.TooManyParents, k.AddBiologicalParent(third, c, 0));
            Assert.Equal(KinshipResult.Self, k.AddBiologicalParent(c, c, 0));
            Assert.Equal(KinshipResult.Cycle, k.AddBiologicalParent(c, m, 0));
            Assert.Equal(baseCount + 2, k.Count);
            Assert.Equal(baseRejected + 4, k.Rejected);
        }

        [Fact]
        public void BiologicalParents_MustBeOfDifferentSexes()
        {
            KinshipModel k = new KinshipModel(5, 60);
            int a = 0, b = 0;
            for (int id = 2; id <= 60 && b == 0; id++) { if (k.SexOf(id) != k.SexOf(1)) continue; if (a == 0) a = id; else b = id; }
            Assert.Equal(KinshipResult.Ok, k.AddBiologicalParent(a, 1, 0));
            Assert.Equal(KinshipResult.SameSexParents, k.AddBiologicalParent(b, 1, 0));
        }

        [Fact]
        public void Partner_IsStoredOnce_AndAtMostOneActivePerResident_HistoryKept()
        {
            KinshipModel k = new KinshipModel(9, 40);
            Assert.Equal(KinshipResult.Ok, k.AddPartner(7, 3, 10));
            Assert.Equal(1, k.Count);
            Assert.Equal(3, k.SubjectOf(1));                              // 一条，Subject < Target
            Assert.Equal(7, k.TargetOf(1));
            Assert.Equal(7, k.ActivePartner(3));
            Assert.Equal(3, k.ActivePartner(7));
            Assert.Equal(KinshipResult.AlreadyPartnered, k.AddPartner(3, 7, 11)); // 反向再登记：不重复
            Assert.Equal(KinshipResult.AlreadyPartnered, k.AddPartner(3, 9, 11)); // 不能同时有两个有效伴侣
            Assert.Equal(KinshipResult.AlreadyPartnered, k.AddPartner(9, 7, 11));
            Assert.Equal(KinshipResult.Self, k.AddPartner(5, 5, 11));
            Assert.Equal(1, k.Count);
            Assert.Equal(KinshipResult.Ok, k.EndPartner(7, 20, KinshipEnd.Separation));
            Assert.Equal(0, k.ActivePartner(3));
            Assert.False(k.IsActive(1));
            Assert.Equal(20, k.EndDayOf(1));
            Assert.Equal(KinshipResult.Ok, k.AddPartner(3, 9, 30));
            Assert.Equal(new[] { 1, 2 }, k.PartnerRelations(3));          // 历史保留
            Assert.Equal(9, k.ActivePartner(3));
            Assert.Equal(KinshipResult.NotFound, k.EndPartner(7, 40, KinshipEnd.Death));
        }

        [Fact]
        public void Partner_CannotBeCloseKin()
        {
            KinshipModel k = new KinshipModel(9, 40);
            int other = 2;
            while (k.SexOf(other) == k.SexOf(1)) other++;
            Assert.Equal(KinshipResult.Ok, k.AddBiologicalParent(1, 10, 0));
            Assert.Equal(KinshipResult.Ok, k.AddBiologicalParent(1, 11, 0));
            Assert.Equal(KinshipResult.CloseKin, k.AddPartner(1, 10, 5));   // 父母—子女
            Assert.Equal(KinshipResult.CloseKin, k.AddPartner(10, 11, 5));  // 兄弟姐妹
            Assert.True(k.AreCloseKin(10, 11));
            Assert.False(k.AreCloseKin(10, other));
        }

        [Fact]
        public void Guardian_IsSeparateFromBiologicalParent_AndNeverOverwritesIt()
        {
            KinshipModel k = new KinshipModel(3, 40);
            Assert.Equal(KinshipResult.Ok, k.AddBiologicalParent(2, 20, 0));
            Assert.Equal(KinshipResult.Ok, k.AddGuardian(5, 20, 100));
            Assert.Equal(KinshipResult.Ok, k.AddGuardian(2, 20, 100));      // 生父母同时也可以是监护人：两条不同的关系
            Assert.Equal(new[] { 2 }, k.BiologicalParents(20));
            Assert.Equal(new[] { 2, 5 }, k.Guardians(20));
            Assert.Equal(new[] { 20 }, k.Wards(5));
            Assert.Equal(KinshipResult.Duplicate, k.AddGuardian(5, 20, 101));
            Assert.Equal(KinshipResult.Ok, k.EndGuardian(5, 20, 200, KinshipEnd.Other));
            Assert.Equal(new[] { 2 }, k.Guardians(20));
            Assert.Equal(new[] { 2 }, k.BiologicalParents(20));             // 生父母不受影响
            Assert.Equal(3, k.Count);
        }

        // 8 死亡保留历史

        [Fact]
        public void DeadResidents_KeepTheirRelations()
        {
            GameSession s = NewSession(3);
            KinshipModel k = Kin(s);
            PopulationModel pop = Pop(s).Model;
            int born = pop.BornCount;
            int baseline = k.Count; // K2：开局家庭关系
            for (int id = 1; id < born; id++) Assert.Equal(KinshipResult.Ok, k.AddGuardian(id, id + 1, 0));
            ulong before = k.Digest();
            s.StepDays(5 * 360);
            int dead = 0;
            for (int id = 1; id <= born; id++) if (!pop.IsAlive(id)) dead++;
            Assert.True(dead > 0, "5 年里应该有人死亡");
            int guardians = 0;
            for (int r = 1; r <= k.Count; r++) if (k.TypeOf(r) == KinshipType.Guardian) guardians++;
            Assert.Equal(born - 1, guardians);                             // K3 起出生会新增生父母关系，所以只数监护关系
            for (int id = 1; id < born; id++) Assert.Equal(new[] { id }, k.Guardians(id + 1)); // 死者的关系仍在、仍有效
            for (int r = 1; r <= baseline; r++) if (k.TypeOf(r) == KinshipType.BiologicalParent) Assert.True(k.IsActive(r)); // 生父母关系不因死亡结束
        }

        // 9 家户不产生亲属

        [Fact]
        public void HouseholdMembership_CreatesNoKinship_HousematesAreDerivedFromHouseholds()
        {
            int unrelatedPairs = 0;
            foreach (string preset in new[] { "easy", "normal", "hard" })
            for (ulong seed = 1; seed <= 10; seed++)
            {
                GameSession s = new GameSession(Content, seed, preset);
                KinshipModel k = Kin(s);
                PopulationModel pop = Pop(s).Model;
                // K2 起开局有初始家庭关系，但它们是按年龄与性别判断的，不是"同户 = 亲属"：
                // 有同住而没有任何亲属关系的人；没有监护关系；伴侣与未成年人的父母同住（成年子女可以分开住）
                for (int id = 1; id <= pop.BornCount; id++)
                {
                    int[] mates = pop.Housemates(id);
                    Assert.Equal(pop.HouseholdMemberCount(pop.HouseholdOf(id)) - 1, mates.Length);
                    foreach (int m in mates)
                    {
                        Assert.Equal(pop.HouseholdOf(id), pop.HouseholdOf(m));
                        bool related = k.ActivePartner(id) == m || k.AreCloseKin(id, m);
                        if (!related && m > id) unrelatedPairs++;
                    }
                    if (pop.AgeDays(id) < 16 * 360) foreach (int parent in k.BiologicalParents(id)) Assert.Equal(pop.HouseholdOf(id), pop.HouseholdOf(parent));
                    Assert.Empty(k.Guardians(id));
                }
                int count = k.Count;
                if (seed == 1)
                {
                    // K3：出生只新增生父母关系（每个新生儿 2 条）；收养、落户不写亲属关系
                    int births = s.Simulation.Oracle.Get<Colony.Core.Lifecycle.LifecycleOracleView>().BirthsTotal;
                    s.StepDays(720);
                    births = s.Simulation.Oracle.Get<Colony.Core.Lifecycle.LifecycleOracleView>().BirthsTotal - births;
                    int partnersEnded = 0;
                    for (int r = 1; r <= k.Count; r++) if (k.TypeOf(r) == KinshipType.Guardian) partnersEnded++;
                    Assert.Equal(count + 2 * births, k.Count);
                    Assert.Equal(0, partnersEnded);
                }
            }
            Assert.True(unrelatedPairs > 0, "应有同住但没有亲属关系的人");
        }

        [Fact]
        public void LegacyHousemateRelation_IsTheStartingHousehold_NotKinship()
        {
            GameSession s = NewSession();
            RecordsOracleView r = s.Simulation.Oracle.Get<RecordsOracleView>();
            PopulationModel pop = Pop(s).Model;
            int housemateEdges = 0;
            for (int i = 0; i < r.RelationshipCount; i++)
            {
                if (r.RelationKindAt(i) != RelationKind.Housemate) continue;
                housemateEdges++;
                Assert.Equal(pop.HouseholdOf(r.RelationFrom(i)), pop.HouseholdOf(r.RelationTo(i)));
            }
            int expected = 0;
            for (int h = 1; h <= pop.HouseholdCount; h++) { int n = pop.HouseholdMemberCount(h); expected += n * (n - 1) / 2; }
            Assert.Equal(expected, housemateEdges);
            // 它们没有被转换成亲属：亲属关系条数与同住对数无关，且至少有同住对没有亲属关系
            int related = 0;
            for (int i = 0; i < r.RelationshipCount; i++)
            {
                if (r.RelationKindAt(i) != RelationKind.Housemate) continue;
                int a = r.RelationFrom(i), b = r.RelationTo(i);
                if (Kin(s).ActivePartner(a) == b || Kin(s).AreCloseKin(a, b)) related++;
            }
            Assert.True(related < housemateEdges);
        }

        // 10–12 存档与确定性

        [Fact]
        public void SaveLoad_RoundTripsSexAndRelations_IncludingEndedOnes()
        {
            GameSession a = NewSession();
            KinshipModel k = Kin(a);
            int m, f, c;
            PickTrio(a, out m, out f, out c);
            Assert.Equal(KinshipResult.Ok, k.AddPartner(m, f, 0));
            Assert.Equal(KinshipResult.Ok, k.AddBiologicalParent(m, c, 0));
            Assert.Equal(KinshipResult.Ok, k.AddBiologicalParent(f, c, 0));
            Assert.Equal(KinshipResult.Ok, k.AddGuardian(m, c, 0));
            Assert.Equal(KinshipResult.Ok, k.EndPartner(m, 0, KinshipEnd.Separation));
            a.StepDays(30);
            GameSession b = NewSession();
            b.Load(a.Save());
            KinshipModel kb = Kin(b);
            Assert.Equal(k.Digest(), kb.Digest());
            Assert.Equal(a.StateHash(), b.StateHash());
            Assert.Equal(k.Count, kb.Count);
            for (int id = 1; id <= k.Count; id++)
            {
                Assert.Equal(k.TypeOf(id), kb.TypeOf(id));
                Assert.Equal(k.SubjectOf(id), kb.SubjectOf(id));
                Assert.Equal(k.TargetOf(id), kb.TargetOf(id));
                Assert.Equal(k.EndDayOf(id), kb.EndDayOf(id));
                Assert.Equal(k.EndReasonOf(id), kb.EndReasonOf(id));
            }
            for (int id = 1; id <= k.People; id++) Assert.Equal(k.SexOf(id), kb.SexOf(id));
            a.StepDays(60); b.StepDays(60);
            Assert.Equal(a.StateHash(), b.StateHash());
        }

        private static byte[] Write(KinshipModel k)
        {
            using (MemoryStream ms = new MemoryStream())
            {
                using (BinaryWriter w = new BinaryWriter(ms)) k.Serialize(new BinarySerializer(w));
                return ms.ToArray();
            }
        }

        private static void Read(KinshipModel k, byte[] bytes)
        {
            using (BinaryReader r = new BinaryReader(new MemoryStream(bytes))) k.Serialize(new BinarySerializer(r));
        }

        [Fact]
        public void Load_RejectsMissingTagAndInvalidRelations_WithoutGuessingFromHouseholds()
        {
            KinshipModel good = new KinshipModel(11, 30);
            byte[] bytes = Write(good);
            // K1 之前的存档在这个位置没有格式标记 → 明确拒绝
            byte[] old = (byte[])bytes.Clone();
            old[0] ^= 0xFF;
            Assert.Throws<InvalidDataException>(() => Read(new KinshipModel(11, 30), old));
            // 人员位数不一致 → 拒绝
            Assert.Throws<InvalidDataException>(() => Read(new KinshipModel(11, 31), bytes));
            // 写入一条非法关系（自指的生父母）后读回 → 拒绝
            KinshipModel bad = new KinshipModel(11, 30);
            byte[] raw = Write(bad);
            KinshipModel target = new KinshipModel(11, 30);
            Assert.Equal(KinshipResult.Ok, target.AddBiologicalParent(1, 2, 0));
            byte[] withRel = Write(target);
            // 把 Target 改成 Subject（关系 1 的 Target 字段）
            int offset = withRel.Length - 4 /*rejected*/ - 6 * 4 + 2 * 4;
            byte[] selfRef = (byte[])withRel.Clone();
            Array.Copy(BitConverter.GetBytes(1), 0, selfRef, offset, 4);
            Assert.Throws<InvalidDataException>(() => Read(new KinshipModel(11, 30), selfRef));
            Read(new KinshipModel(11, 30), withRel);                        // 合法的可以读
            Assert.NotEmpty(raw);
        }

        [Fact]
        public void SameSeed_SameKinshipAndStateHash_AndKinshipIsInTheStateHash()
        {
            GameSession a = NewSession(8), b = NewSession(8);
            a.StepDays(90); b.StepDays(90);
            Assert.Equal(a.StateHash(), b.StateHash());
            Assert.Equal(Kin(a).Digest(), Kin(b).Digest());
            Assert.Equal(KinshipResult.Ok, Kin(b).AddGuardian(1, 2, 90));
            Assert.NotEqual(a.StateHash(), b.StateHash());
        }

        // 13 住宅与模拟无回归

        [Fact]
        public void K1_DoesNotChangeHousingOrTheSimulation()
        {
            // 写入亲属关系不改变出生、死亡、住宅（K1 没有任何系统读取亲属关系）
            GameSession a = NewSession(4), b = NewSession(4);
            // K3 起伴侣关系决定生育，所以这里只写不参与模拟的监护关系
            Assert.Equal(KinshipResult.Ok, Kin(b).AddGuardian(1, 2, 0));
            Assert.Equal(KinshipResult.Ok, Kin(b).AddGuardian(3, 4, 0));
            a.StepDays(3 * 360); b.StepDays(3 * 360);
            Assert.Equal(Pop(a).Model.Digest(), Pop(b).Model.Digest());
            HousingPlayerView ha = a.Simulation.Player.Get<HousingPlayerView>(), hb = b.Simulation.Player.Get<HousingPlayerView>();
            ha.Refresh(); hb.Refresh();
            Assert.Equal(ha.TotalCapacity, hb.TotalCapacity);
            Assert.Equal(ha.HousedResidents, hb.HousedResidents);
            Assert.Equal(ha.OvercrowdedHouseholds, hb.OvercrowdedHouseholds);
            Assert.Equal(a.Simulation.Oracle.Get<Colony.Core.Lifecycle.LifecycleOracleView>().BirthsTotal, b.Simulation.Oracle.Get<Colony.Core.Lifecycle.LifecycleOracleView>().BirthsTotal);
        }
    }
}
