using System.IO;
using System.Text;
using Colony.Core.Kernel;
using Xunit;

namespace Colony.Tests
{
    public class SerializerTests
    {
        private static ulong Fnv1a(byte[] data)
        {
            ulong h = 0xCBF29CE484222325UL;
            for (int i = 0; i < data.Length; i++)
            {
                h ^= data[i];
                h = unchecked(h * 0x100000001B3UL);
            }
            return h;
        }

        private static void WriteSample(ISerializer s)
        {
            bool b = true;
            byte by = 200;
            int i = -123456;
            uint u = 4000000000U;
            long l = -9876543210L;
            ulong ul = 18000000000000000000UL;
            string str = "héllo 世界";
            string nul = null;
            byte[] bytes = new byte[] { 1, 2, 3 };
            int[] ints = new int[] { -1, 0, 7 };
            byte[] nullBytes = null;
            s.Serialize(ref b);
            s.Serialize(ref by);
            s.Serialize(ref i);
            s.Serialize(ref u);
            s.Serialize(ref l);
            s.Serialize(ref ul);
            s.Serialize(ref str);
            s.Serialize(ref nul);
            s.Serialize(ref bytes);
            s.Serialize(ref ints);
            s.Serialize(ref nullBytes);
        }

        [Fact]
        public void BinarySerializer_RoundTripsEveryPrimitive()
        {
            MemoryStream ms = new MemoryStream();
            using (BinaryWriter w = new BinaryWriter(ms, Encoding.UTF8, true))
            {
                WriteSample(new BinarySerializer(w));
            }
            ms.Position = 0;
            using (BinaryReader r = new BinaryReader(ms, Encoding.UTF8, true))
            {
                BinarySerializer s = new BinarySerializer(r);
                Assert.True(s.IsReading);

                bool b = false; byte by = 0; int i = 0; uint u = 0; long l = 0; ulong ul = 0;
                string str = null; string nul = "x"; byte[] bytes = null; int[] ints = null; byte[] nullBytes = new byte[1];
                s.Serialize(ref b); s.Serialize(ref by); s.Serialize(ref i); s.Serialize(ref u);
                s.Serialize(ref l); s.Serialize(ref ul); s.Serialize(ref str); s.Serialize(ref nul);
                s.Serialize(ref bytes); s.Serialize(ref ints); s.Serialize(ref nullBytes);

                Assert.True(b);
                Assert.Equal((byte)200, by);
                Assert.Equal(-123456, i);
                Assert.Equal(4000000000U, u);
                Assert.Equal(-9876543210L, l);
                Assert.Equal(18000000000000000000UL, ul);
                Assert.Equal("héllo 世界", str);
                Assert.Null(nul);
                Assert.Equal(new byte[] { 1, 2, 3 }, bytes);
                Assert.Equal(new int[] { -1, 0, 7 }, ints);
                Assert.Null(nullBytes);
                Assert.Equal(ms.Length, ms.Position);
            }
        }

        [Fact]
        public void HashSerializer_EqualsFnvOverTheBinaryBytes()
        {
            MemoryStream ms = new MemoryStream();
            using (BinaryWriter w = new BinaryWriter(ms, Encoding.UTF8, true))
            {
                WriteSample(new BinarySerializer(w));
            }
            HashSerializer hasher = new HashSerializer();
            WriteSample(hasher);
            Assert.Equal(Fnv1a(ms.ToArray()), hasher.Hash);
        }

        [Fact]
        public void HashSerializer_MatchesFnv1aStandardVectors()
        {
            Assert.Equal(0xCBF29CE484222325UL, new HashSerializer().Hash);
            HashSerializer h = new HashSerializer();
            h.AddByte(0x61);
            Assert.Equal(0xAF63DC4C8601EC8CUL, h.Hash);
        }

        [Fact]
        public void LayoutMatchesPythonReference()
        {
            // 与 tools/golden_ref.py 的 "layout" 一致：int 1, ulong 2, string "é", null string, bool true
            int i = 1; ulong ul = 2; string s1 = "\u00e9"; string s2 = null; bool b = true;
            MemoryStream ms = new MemoryStream();
            using (BinaryWriter w = new BinaryWriter(ms, Encoding.UTF8, true))
            {
                BinarySerializer s = new BinarySerializer(w);
                s.Serialize(ref i); s.Serialize(ref ul); s.Serialize(ref s1); s.Serialize(ref s2); s.Serialize(ref b);
            }
            byte[] expected = new byte[]
            {
                0x01, 0x00, 0x00, 0x00,
                0x02, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
                0x01, 0x02, 0x00, 0x00, 0x00, 0xC3, 0xA9,
                0x00,
                0x01
            };
            Assert.Equal(expected, ms.ToArray());
            Assert.Equal(0x1E258E7D68BD0FB4UL, Fnv1a(ms.ToArray()));
        }

        [Fact]
        public void Reader_RejectsTruncatedData()
        {
            MemoryStream ms = new MemoryStream(new byte[] { 1, 2 });
            using (BinaryReader r = new BinaryReader(ms))
            {
                BinarySerializer s = new BinarySerializer(r);
                int value = 0;
                Assert.Throws<EndOfStreamException>(() => s.Serialize(ref value));
            }
        }
    }
}
