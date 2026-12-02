using System.Collections.Generic;
using System.IO;
using Colony.Core.Kernel;
using Colony.Core.Population;
using Colony.Core.Records;
using Xunit;

namespace Colony.Tests
{
    /// <summary>关系：创建、确定性排序、显式变更、持久化与损坏数据的事务性拒绝。</summary>
    public class RelationshipModelTests
    {
        private static RelationshipModel Make(ulong seed, out PopulationModel pop)
        {
            pop = new PopulationModel(seed, PopulationFixture.Params());
            return new RelationshipModel(seed, RecordsFixture.Params(), pop);
        }

        private static byte[] Save(RelationshipModel m)
        {
            using (MemoryStream ms = new MemoryStream())
            {
                using (BinaryWriter w = new BinaryWriter(ms, System.Text.Encoding.UTF8, true))
                {
                    m.Serialize(new BinarySerializer(w));
                }
                return ms.ToArray();
            }
        }

        private static void Load(RelationshipModel m, byte[] bytes)
        {
            using (MemoryStream ms = new MemoryStream(bytes, false))
            using (BinaryReader r = new BinaryReader(ms))
            {
                m.Serialize(new BinarySerializer(r));
            }
        }

        private static byte[] Raw(int people, int[][] edges)
        {
            using (MemoryStream ms = new MemoryStream())
            {
                using (BinaryWriter w = new BinaryWriter(ms, System.Text.Encoding.UTF8, true))
                {
                    BinarySerializer s = new BinarySerializer(w);
                    int p = people;
                    int n = edges.Length;
                    s.Serialize(ref p);
                    s.Serialize(ref n);
                    for (int i = 0; i < edges.Length; i++)
                    {
                        for (int k = 0; k < 4; k++)
                        {
                            int v = edges[i][k];
                            s.Serialize(ref v);
                        }
                    }
                }
                return ms.ToArray();
            }
        }

        private static void AssertStrictlySorted(RelationshipModel m)
        {
            for (int i = 1; i < m.Count; i++)
            {
                long previous = ((long)m.FromAt(i - 1) * 100000 + m.ToAt(i - 1)) * 10 + m.KindAt(i - 1);
                long current = ((long)m.FromAt(i) * 100000 + m.ToAt(i)) * 10 + m.KindAt(i);
                Assert.True(previous < current, "边表在第 " + i + " 条处没有严格升序");
            }
        }

        [Fact]
        public void Creation_KinEdgesAreExactlyTheSameHouseholdPairs()
        {
            PopulationModel pop;
            RelationshipModel m = Make(13UL, out pop);
            RecordsParams p = RecordsFixture.Params();
            int expected = 0;
            for (int h = 1; h <= pop.HouseholdCount; h++)
            {
                int n = pop.HouseholdMemberCount(h);
                expected += n * (n - 1) / 2;
                for (int i = 0; i < n; i++)
                {
                    for (int j = i + 1; j < n; j++)
                    {
                        int s = m.Strength(pop.HouseholdMemberAt(h, i), pop.HouseholdMemberAt(h, j), RelationKind.Housemate);
                        Assert.True(s >= p.KinMin && s <= p.KinMax, "亲属强度超出范围: " + s);
                        Assert.Equal(s, m.Strength(pop.HouseholdMemberAt(h, j), pop.HouseholdMemberAt(h, i), RelationKind.Housemate));
                    }
                }
            }
            int kin = 0;
            for (int i = 0; i < m.Count; i++)
            {
                if (m.KindAt(i) != RelationKind.Housemate) continue;
                kin++;
                Assert.Equal(pop.HouseholdOf(m.FromAt(i)), pop.HouseholdOf(m.ToAt(i)));
            }
            Assert.Equal(expected, kin);
        }

        [Fact]
        public void Creation_NeighborsLinkConsecutiveHouseholds()
        {
            PopulationModel pop;
            RelationshipModel m = Make(13UL, out pop);
            RecordsParams p = RecordsFixture.Params();
            int neighbors = 0;
            for (int h = 1; h < pop.HouseholdCount; h++)
            {
                int a = pop.HouseholdMemberAt(h, 0);
                int b = pop.HouseholdMemberAt(h + 1, 0);
                int s = m.Strength(a, b, RelationKind.Neighbor);
                Assert.True(s >= p.NeighborMin && s <= p.NeighborMax, "邻居强度超出范围: " + s);
            }
            for (int i = 0; i < m.Count; i++)
            {
                if (m.KindAt(i) == RelationKind.Neighbor) neighbors++;
            }
            Assert.Equal(pop.HouseholdCount - 1, neighbors);
        }

        [Fact]
        public void Creation_FriendsAreAcrossHouseholds_WithinRange_AndNeverGrievances()
        {
            PopulationModel pop;
            RelationshipModel m = Make(13UL, out pop);
            RecordsParams p = RecordsFixture.Params();
            int friends = 0;
            for (int i = 0; i < m.Count; i++)
            {
                Assert.NotEqual(RelationKind.Grievance, m.KindAt(i));
                if (m.KindAt(i) != RelationKind.Friend) continue;
                friends++;
                Assert.NotEqual(pop.HouseholdOf(m.FromAt(i)), pop.HouseholdOf(m.ToAt(i)));
                Assert.True(m.StrengthAt(i) >= p.FriendMin && m.StrengthAt(i) <= p.FriendMax);
            }
            Assert.True(friends > 0, "测试前提：这个种子应该产生朋友关系");
        }

        [Fact]
        public void Creation_EdgesAreStrictlySorted_AndSymmetricEdgesAreNormalised()
        {
            ulong[] seeds = new ulong[] { 1UL, 13UL, 20261031UL };
            for (int s = 0; s < seeds.Length; s++)
            {
                PopulationModel pop;
                RelationshipModel m = Make(seeds[s], out pop);
                AssertStrictlySorted(m);
                for (int i = 0; i < m.Count; i++)
                {
                    Assert.True(m.FromAt(i) < m.ToAt(i), "对称关系必须 from < to");
                    Assert.True(m.FromAt(i) >= 1 && m.ToAt(i) <= pop.PersonCount);
                    Assert.True(m.StrengthAt(i) >= 1 && m.StrengthAt(i) <= 1000);
                }
            }
        }

        [Fact]
        public void SameSeedSameRelations_DifferentSeedDifferentRelations()
        {
            PopulationModel popA;
            PopulationModel popB;
            PopulationModel popC;
            RelationshipModel a = Make(13UL, out popA);
            RelationshipModel b = Make(13UL, out popB);
            RelationshipModel c = Make(14UL, out popC);
            Assert.Equal(a.Digest(), b.Digest());
            Assert.Equal(Save(a), Save(b));
            Assert.NotEqual(a.Digest(), c.Digest());
        }

        [Fact]
        public void Apply_CreatesUpdatesAndDeletes_WithExplicitResultCodes()
        {
            PopulationModel pop;
            RelationshipModel m = Make(13UL, out pop);
            int a = 1;
            int b = pop.PersonCount;
            int baseline = m.Count;
            Assert.Equal(0, m.Strength(a, b, RelationKind.Grievance));
            Assert.Equal(1, m.Apply(a, b, RelationKind.Grievance, 400));
            Assert.Equal(baseline + 1, m.Count);
            Assert.Equal(400, m.Strength(a, b, RelationKind.Grievance));
            Assert.Equal(0, m.Strength(b, a, RelationKind.Grievance));
            Assert.Equal(0, m.Apply(a, b, RelationKind.Grievance, 400));
            Assert.Equal(1, m.Apply(a, b, RelationKind.Grievance, 650));
            Assert.Equal(650, m.Strength(a, b, RelationKind.Grievance));
            Assert.Equal(baseline + 1, m.Count);
            Assert.Equal(1, m.Apply(a, b, RelationKind.Grievance, 0));
            Assert.Equal(baseline, m.Count);
            Assert.Equal(0, m.Apply(a, b, RelationKind.Grievance, 0));
            AssertStrictlySorted(m);
        }

        [Fact]
        public void Apply_SymmetricRelationsIgnoreArgumentOrder_GrievancesAreDirected()
        {
            PopulationModel pop;
            RelationshipModel m = Make(13UL, out pop);
            int a = 2;
            int b = pop.PersonCount - 1;
            int before = m.Count;
            int existing = m.Strength(a, b, RelationKind.Friend);
            int result = m.Apply(b, a, RelationKind.Friend, 321);
            Assert.Equal(existing == 321 ? 0 : 1, result);
            Assert.Equal(321, m.Strength(a, b, RelationKind.Friend));
            Assert.Equal(321, m.Strength(b, a, RelationKind.Friend));
            Assert.Equal(existing == 0 ? before + 1 : before, m.Count);

            Assert.Equal(1, m.Apply(a, b, RelationKind.Grievance, 100));
            Assert.Equal(1, m.Apply(b, a, RelationKind.Grievance, 200));
            Assert.Equal(100, m.Strength(a, b, RelationKind.Grievance));
            Assert.Equal(200, m.Strength(b, a, RelationKind.Grievance));
            AssertStrictlySorted(m);
        }

        [Fact]
        public void Apply_RejectsInvalidArguments_WithoutChangingAnything()
        {
            PopulationModel pop;
            RelationshipModel m = Make(13UL, out pop);
            ulong before = m.Digest();
            int n = pop.PersonCount;
            Assert.Equal(-1, m.Apply(0, 2, RelationKind.Friend, 100));
            Assert.Equal(-1, m.Apply(1, n + 1, RelationKind.Friend, 100));
            Assert.Equal(-1, m.Apply(3, 3, RelationKind.Friend, 100));
            Assert.Equal(-1, m.Apply(1, 2, 0, 100));
            Assert.Equal(-1, m.Apply(1, 2, 5, 100));
            Assert.Equal(-1, m.Apply(1, 2, RelationKind.Friend, -1));
            Assert.Equal(-1, m.Apply(1, 2, RelationKind.Friend, 1001));
            Assert.Equal(before, m.Digest());
        }

        [Fact]
        public void ManyChanges_KeepTheTableSorted_AndFindConsistent()
        {
            PopulationModel pop;
            RelationshipModel m = Make(13UL, out pop);
            int n = pop.PersonCount;
            for (int i = 0; i < 400; i++)
            {
                int a = 1 + Rng.Roll(7UL, RngDomain.Relation, 100, i, n);
                int b = 1 + Rng.Roll(7UL, RngDomain.Relation, 101, i, n);
                int kind = 1 + Rng.Roll(7UL, RngDomain.Relation, 102, i, 4);
                int strength = Rng.Roll(7UL, RngDomain.Relation, 103, i, 4) == 0 ? 0 : 1 + Rng.Roll(7UL, RngDomain.Relation, 104, i, 1000);
                int result = m.Apply(a, b, kind, strength);
                if (result >= 0) Assert.Equal(strength, m.Strength(a, b, kind));
            }
            AssertStrictlySorted(m);
            for (int i = 0; i < m.Count; i++)
            {
                Assert.Equal(i, m.Find(m.FromAt(i), m.ToAt(i), m.KindAt(i)));
            }
        }

        [Fact]
        public void Related_ListsTheOtherPersonOfSymmetricEdges()
        {
            PopulationModel pop;
            RelationshipModel m = Make(13UL, out pop);
            int person = pop.HouseholdMemberAt(1, 0);
            int[] buffer = new int[64];
            int total = m.Related(person, RelationKind.Housemate, buffer);
            Assert.Equal(pop.HouseholdMemberCount(1) - 1, total);
            for (int i = 0; i < total; i++)
            {
                Assert.NotEqual(person, buffer[i]);
                Assert.Equal(1, pop.HouseholdOf(buffer[i]));
            }
            Assert.Equal(0, m.Related(person, RelationKind.Grievance, buffer));
        }

        [Fact]
        public void Persistence_RoundTripKeepsContentAndOrder_AfterChanges()
        {
            PopulationModel pop;
            RelationshipModel m = Make(13UL, out pop);
            m.Apply(1, 5, RelationKind.Grievance, 500);
            m.Apply(7, 3, RelationKind.Friend, 250);
            m.Apply(2, 9, RelationKind.Housemate, 0);
            byte[] bytes = Save(m);
            PopulationModel pop2;
            RelationshipModel restored = Make(13UL, out pop2);
            Load(restored, bytes);
            Assert.Equal(m.Digest(), restored.Digest());
            Assert.Equal(bytes, Save(restored));
            Assert.Equal(m.Count, restored.Count);
            for (int i = 0; i < m.Count; i++)
            {
                Assert.Equal(m.FromAt(i), restored.FromAt(i));
                Assert.Equal(m.ToAt(i), restored.ToAt(i));
                Assert.Equal(m.KindAt(i), restored.KindAt(i));
                Assert.Equal(m.StrengthAt(i), restored.StrengthAt(i));
            }
            m.Apply(1, 6, RelationKind.Friend, 111);
            restored.Apply(1, 6, RelationKind.Friend, 111);
            Assert.Equal(m.Digest(), restored.Digest());
        }

        [Fact]
        public void CorruptedData_IsRejected_AndLeavesTheModelUntouched()
        {
            PopulationModel pop;
            RelationshipModel m = Make(13UL, out pop);
            int n = pop.PersonCount;
            ulong before = m.Digest();
            int[][][] tampered = new int[][][]
            {
                new int[][] { new int[] { 1, 2, RelationKind.Housemate, 500 }, new int[] { 1, 2, RelationKind.Housemate, 500 } },
                new int[][] { new int[] { 3, 4, RelationKind.Housemate, 500 }, new int[] { 1, 2, RelationKind.Housemate, 500 } },
                new int[][] { new int[] { 1, 2, RelationKind.Friend, 500 }, new int[] { 1, 2, RelationKind.Housemate, 500 } },
                new int[][] { new int[] { 5, 2, RelationKind.Housemate, 500 } },
                new int[][] { new int[] { 1, n + 1, RelationKind.Housemate, 500 } },
                new int[][] { new int[] { 0, 2, RelationKind.Housemate, 500 } },
                new int[][] { new int[] { 2, 2, RelationKind.Grievance, 500 } },
                new int[][] { new int[] { 1, 2, 9, 500 } },
                new int[][] { new int[] { 1, 2, RelationKind.Housemate, 0 } },
                new int[][] { new int[] { 1, 2, RelationKind.Housemate, 1001 } }
            };
            for (int i = 0; i < tampered.Length; i++)
            {
                byte[] bad = Raw(n, tampered[i]);
                Assert.Throws<InvalidDataException>(() => Load(m, bad));
                Assert.Equal(before, m.Digest());
            }
            Assert.Throws<InvalidDataException>(() => Load(m, Raw(n + 1, new int[0][])));
            Assert.Equal(before, m.Digest());
            byte[] whole = Raw(n, new int[][] { new int[] { 1, 2, RelationKind.Housemate, 500 } });
            byte[] truncated = new byte[whole.Length - 2];
            System.Array.Copy(whole, truncated, truncated.Length);
            Assert.Throws<EndOfStreamException>(() => Load(m, truncated));
            Assert.Equal(before, m.Digest());
        }

        [Fact]
        public void ADescendingGrievanceFromHigherToLowerId_IsAValidEdge()
        {
            PopulationModel pop;
            RelationshipModel m = Make(13UL, out pop);
            byte[] bytes = Raw(pop.PersonCount, new int[][] { new int[] { 5, 2, RelationKind.Grievance, 700 }, new int[] { 5, 9, RelationKind.Friend, 300 } });
            Load(m, bytes);
            Assert.Equal(2, m.Count);
            Assert.Equal(700, m.Strength(5, 2, RelationKind.Grievance));
            Assert.Equal(0, m.Strength(2, 5, RelationKind.Grievance));
        }
    }
}
