using Colony.Core.Kernel;
using Xunit;

namespace Colony.Tests
{
    public class RngTests
    {
        [Fact]
        public void Mix_MatchesPublishedSplitMix64Vector()
        {
            // SplitMix64 在内部状态为 0 时的首个输出（公开的标准向量）
            Assert.Equal(0xE220A8397B1DCDAFUL, Rng.Mix(0UL));
        }

        [Fact]
        public void Hash_MatchesPythonReferenceGoldenValues()
        {
            Assert.Equal(0x32BE133F4977B29FUL, Rng.Hash(1UL, 1U, 2L, 3L));
            Assert.Equal(0xCD070F8817D0E201UL, Rng.Hash(0xFFFFFFFFFFFFFFFFUL, 7U, 100L, 200L));
        }

        [Fact]
        public void Roll_MatchesPythonReferenceGoldenValues()
        {
            Assert.Equal(0, Rng.Roll(20261031UL, 1U, 5L, 0L, 16));
            Assert.Equal(25, Rng.Roll(20261031UL, 1U, 5L, 1L, 100));
        }

        [Fact]
        public void Hash_IsPureAndSensitiveToEveryInput()
        {
            ulong baseline = Rng.Hash(10UL, 1U, 2L, 3L);
            Assert.Equal(baseline, Rng.Hash(10UL, 1U, 2L, 3L));
            Assert.NotEqual(baseline, Rng.Hash(11UL, 1U, 2L, 3L));
            Assert.NotEqual(baseline, Rng.Hash(10UL, 2U, 2L, 3L));
            Assert.NotEqual(baseline, Rng.Hash(10UL, 1U, 3L, 3L));
            Assert.NotEqual(baseline, Rng.Hash(10UL, 1U, 2L, 4L));
            Assert.NotEqual(Rng.Hash(10UL, 1U, 2L, 3L), Rng.Hash(10UL, 1U, 3L, 2L));
        }

        [Fact]
        public void Range_StaysInBoundsAndIsRoughlyUniform()
        {
            int[] buckets = new int[10];
            for (int i = 0; i < 10000; i++)
            {
                int v = Rng.Roll(1UL, 1U, i, 0L, 10);
                Assert.InRange(v, 0, 9);
                buckets[v]++;
            }
            // 与 tools/golden_ref.py 打印的分布一致
            Assert.Equal(new int[] { 1018, 953, 954, 1009, 995, 1011, 1005, 1046, 980, 1029 }, buckets);
        }

        [Fact]
        public void Range_RejectsNonPositiveBound()
        {
            Assert.Throws<System.ArgumentOutOfRangeException>(() => Rng.Range(1UL, 0));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => Rng.Range(1UL, -5));
        }
    }
}
