using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Weitian.Unity
{
    /// <summary>
    /// U8 程序生成的低多边形网格（不导入任何外部资源）：树冠（平滑的二十面体）、坡屋顶（三棱柱）、道路条带；以及按材质合并的网格构建器。
    /// 全部只用于显示，不进 Core、不进存档。
    /// </summary>
    public static class VisualMeshes
    {
        private static Vector3[] _ico;
        private static int[] _icoTris;

        /// <summary>单位二十面体（半径 1，12 个顶点，20 个面）。</summary>
        public static void Icosahedron(out Vector3[] verts, out int[] tris)
        {
            if (_ico == null)
            {
                float t = (1f + Mathf.Sqrt(5f)) / 2f;
                Vector3[] v =
                {
                    new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                    new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                    new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1)
                };
                for (int i = 0; i < v.Length; i++) v[i] = v[i].normalized;
                _ico = v;
                _icoTris = new[] { 0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                                   3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1 };
            }
            verts = _ico;
            tris = _icoTris;
        }

        private static Vector3[] _sphere;
        private static int[] _sphereTris;

        /// <summary>016：细分一次的单位二十面体（42 个顶点、80 个面），给圆润的远景树冠用。</summary>
        public static void SmoothSphere(out Vector3[] verts, out int[] tris)
        {
            if (_sphere == null)
            {
                Vector3[] iv; int[] it;
                Icosahedron(out iv, out it);
                List<Vector3> v = new List<Vector3>(iv);
                List<int> t = new List<int>();
                Dictionary<long, int> mid = new Dictionary<long, int>();
                System.Func<int, int, int> m = (a, b) =>
                {
                    long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                    int idx;
                    if (mid.TryGetValue(key, out idx)) return idx;
                    v.Add(((v[a] + v[b]) * 0.5f).normalized);
                    mid[key] = v.Count - 1;
                    return v.Count - 1;
                };
                for (int i = 0; i < it.Length; i += 3)
                {
                    int a = it[i], b = it[i + 1], c = it[i + 2];
                    int ab = m(a, b), bc = m(b, c), ca = m(c, a);
                    t.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                }
                _sphere = v.ToArray();
                _sphereTris = t.ToArray();
            }
            verts = _sphere;
            tris = _sphereTris;
        }

        private static Mesh _crown;

        /// <summary>单棵树冠（给 Core 森林格里可点选的树用）。</summary>
        public static Mesh Crown()
        {
            if (_crown != null) return _crown;
            MergedBuilder b = new MergedBuilder();
            b.AddCrown(Vector3.zero, 1f, 1f, 0f);
            _crown = b.Build("Crown");
            return _crown;
        }

        /// <summary>坡屋顶：底面 width × depth，高 height，屋脊沿 x 方向；原点在底面中心。</summary>
        public static Mesh GableRoof(float width, float depth, float height)
        {
            float w = width / 2f, d = depth / 2f;
            Vector3 a = new Vector3(-w, 0, -d), b = new Vector3(w, 0, -d), c = new Vector3(w, 0, d), e = new Vector3(-w, 0, d);
            Vector3 r0 = new Vector3(-w, height, 0), r1 = new Vector3(w, height, 0);
            List<Vector3> v = new List<Vector3>();
            List<int> t = new List<int>();
            Quad(v, t, a, r0, r1, b);   // 南坡
            Quad(v, t, c, r1, r0, e);   // 北坡
            Tri(v, t, e, r0, a);        // 西山墙
            Tri(v, t, b, r1, c);        // 东山墙
            Mesh m = new Mesh();
            m.name = "GableRoof";
            m.SetVertices(v);
            m.SetTriangles(t, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        private static void Quad(List<Vector3> v, List<int> t, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3)
        {
            int s = v.Count;
            v.Add(p0); v.Add(p1); v.Add(p2); v.Add(p3);
            t.Add(s); t.Add(s + 1); t.Add(s + 2); t.Add(s); t.Add(s + 2); t.Add(s + 3);
        }

        private static void Tri(List<Vector3> v, List<int> t, Vector3 p0, Vector3 p1, Vector3 p2)
        {
            int s = v.Count;
            v.Add(p0); v.Add(p1); v.Add(p2);
            t.Add(s); t.Add(s + 1); t.Add(s + 2);
        }

        /// <summary>Chaikin 切角平滑（只改显示用的折线，不改原路径点）。</summary>
        public static List<Vector3> Chaikin(List<Vector3> pts, int iterations)
        {
            List<Vector3> cur = pts;
            for (int it = 0; it < iterations; it++)
            {
                if (cur.Count < 3) return cur;
                List<Vector3> next = new List<Vector3>();
                next.Add(cur[0]);
                for (int i = 0; i < cur.Count - 1; i++)
                {
                    Vector3 p = cur[i], q = cur[i + 1];
                    next.Add(Vector3.Lerp(p, q, 0.25f));
                    next.Add(Vector3.Lerp(p, q, 0.75f));
                }
                next.Add(cur[cur.Count - 1]);
                cur = next;
            }
            return cur;
        }

        /// <summary>
        /// 012 植被顶点色（给 Weitian/Foliage 着色器）：r = 调色板序号 / 7，g = 明暗抖动，b = 积雪系数。
        /// </summary>
        public static Color32 FoliageTint(int paletteIndex, float jitter, float snowMask)
        {
            return new Color32((byte)Mathf.RoundToInt(Mathf.Clamp(paletteIndex, 0, 7) * 255f / 7f), (byte)Mathf.RoundToInt(Mathf.Clamp01(jitter) * 255f),
                (byte)Mathf.RoundToInt(Mathf.Clamp01(snowMask) * 255f), 255);
        }

        /// <summary>按材质合并的网格构建器（32 位索引）。012：可带顶点色（Tint），并有针叶、灌木、枯树、低细节树冠等形状。</summary>
        public sealed class MergedBuilder
        {
            private readonly List<Vector3> _v = new List<Vector3>();
            private readonly List<Vector3> _n = new List<Vector3>();
            private readonly List<int> _t = new List<int>();
            private readonly List<Color32> _c = new List<Color32>();
            private bool _useColor;
            private Color32 _tint = new Color32(255, 255, 255, 255);

            /// <summary>之后加入的顶点用这个顶点色。</summary>
            public Color32 Tint { get { return _tint; } set { _tint = value; _useColor = true; } }

            public int VertexCount { get { return _v.Count; } }
            public int TriangleCount { get { return _t.Count / 3; } }

            private void PadColors() { while (_c.Count < _v.Count) _c.Add(_tint); }

            /// <summary>
            /// 016：圆润的树冠（细分二十面体的椭球，平滑法线，带一点起伏）。顶点色沿用 Tint（Foliage 着色器：r = 调色板序号），
            /// g 通道（明暗）按高度由 topLight 加亮：下半部暗、上半部亮，看起来是一团有体积的树冠。
            /// </summary>
            public void AddEllipsoid(Vector3 center, Vector3 radii, float phase, float topLight)
            {
                Vector3[] sv; int[] st;
                SmoothSphere(out sv, out st);
                int s = _v.Count;
                _useColor = true;
                PadColors();
                for (int i = 0; i < sv.Length; i++)
                {
                    Vector3 p = sv[i];
                    float wob = 1f + 0.07f * Mathf.Sin(p.x * 5.1f + phase * 6.28f) * Mathf.Cos(p.z * 4.3f + phase * 3.1f);
                    _v.Add(center + new Vector3(p.x * radii.x, p.y * radii.y, p.z * radii.z) * wob);
                    _n.Add(new Vector3(p.x / radii.x, p.y / radii.y, p.z / radii.z).normalized);
                    float g = Mathf.Clamp01(_tint.g / 255f * (1f - topLight) + topLight * (0.5f + 0.5f * p.y));
                    _c.Add(new Color32(_tint.r, (byte)Mathf.RoundToInt(g * 255f), _tint.b, 255));
                }
                for (int i = 0; i < st.Length; i++) _t.Add(s + st[i]);
            }

            /// <summary>低细节树冠：八面体（6 个顶点、8 个面），用于远处。</summary>
            public void AddCrownLow(Vector3 basePos, float radius, float tall)
            {
                int s = _v.Count;
                Vector3 c = basePos + new Vector3(0, radius * tall, 0);
                Vector3[] d = { Vector3.up, Vector3.down, Vector3.right, Vector3.left, Vector3.forward, Vector3.back };
                for (int i = 0; i < 6; i++)
                {
                    _v.Add(c + new Vector3(d[i].x * radius, d[i].y * radius * tall, d[i].z * radius));
                    _n.Add(new Vector3(d[i].x, d[i].y * 0.8f + 0.2f, d[i].z).normalized);
                }
                int[] t = { 0, 4, 2, 0, 2, 5, 0, 5, 3, 0, 3, 4, 1, 2, 4, 1, 5, 2, 1, 3, 5, 1, 4, 3 };
                for (int i = 0; i < t.Length; i++) _t.Add(s + t[i]);
                PadColors();
            }

            /// <summary>圆锥（侧面平直着色，无底面）：底面中心 basePos、半径、高度、边数。</summary>
            public void AddCone(Vector3 basePos, float radius, float height, int sides, float phase)
            {
                Vector3 apex = basePos + new Vector3(0, height, 0);
                for (int i = 0; i < sides; i++)
                {
                    float a0 = (i + phase) * Mathf.PI * 2f / sides, a1 = (i + 1 + phase) * Mathf.PI * 2f / sides;
                    Vector3 p0 = basePos + new Vector3(Mathf.Cos(a0) * radius, 0, Mathf.Sin(a0) * radius);
                    Vector3 p1 = basePos + new Vector3(Mathf.Cos(a1) * radius, 0, Mathf.Sin(a1) * radius);
                    Vector3 n = Vector3.Cross(p1 - p0, apex - p0).normalized;
                    if (n.y < 0) n = -n;
                    int s = _v.Count;
                    _v.Add(p0); _v.Add(apex); _v.Add(p1);
                    _n.Add(n); _n.Add(n); _n.Add(n);
                    _t.Add(s); _t.Add(s + 1); _t.Add(s + 2);
                }
                PadColors();
            }

            /// <summary>棱柱（侧面平直着色，无端面）：从 a 到 b，半径，边数。用于枯树的干和枝。</summary>
            public void AddPrism(Vector3 a, Vector3 b, float radius, int sides)
            {
                Vector3 axis = (b - a).normalized;
                Vector3 u = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                Vector3 w = Vector3.Cross(axis, u);
                for (int i = 0; i < sides; i++)
                {
                    float a0 = i * Mathf.PI * 2f / sides, a1 = (i + 1) * Mathf.PI * 2f / sides;
                    Vector3 o0 = (u * Mathf.Cos(a0) + w * Mathf.Sin(a0)) * radius, o1 = (u * Mathf.Cos(a1) + w * Mathf.Sin(a1)) * radius;
                    Vector3 n = (o0 + o1).normalized;
                    int s = _v.Count;
                    _v.Add(a + o0); _v.Add(b + o0 * 0.6f); _v.Add(b + o1 * 0.6f); _v.Add(a + o1);
                    _n.Add(n); _n.Add(n); _n.Add(n); _n.Add(n);
                    _t.Add(s); _t.Add(s + 1); _t.Add(s + 2); _t.Add(s); _t.Add(s + 2); _t.Add(s + 3);
                }
                PadColors();
            }

            /// <summary>
            /// 通用网格（远景林冠用）：顶点、法线、三角形一次加入。
            /// </summary>
            public void AddRaw(List<Vector3> verts, List<Vector3> normals, List<Color32> colors, List<int> tris)
            {
                int s = _v.Count;
                _v.AddRange(verts); _n.AddRange(normals);
                if (colors != null) { _useColor = true; PadColors(); _c.RemoveRange(s, _c.Count - s); _c.AddRange(colors); }
                for (int i = 0; i < tris.Count; i++) _t.Add(s + tris[i]);
                PadColors();
            }

            /// <summary>一个树冠：底部中心 basePos，水平半径 radius，竖直半径 radius × tall；squash 让每棵树略有不同（0–1）。</summary>
            public void AddCrown(Vector3 basePos, float radius, float tall, float squash)
            {
                Vector3[] iv; int[] it;
                Icosahedron(out iv, out it);
                int s = _v.Count;
                Vector3 center = basePos + new Vector3(0, radius * tall, 0);
                for (int i = 0; i < iv.Length; i++)
                {
                    Vector3 p = iv[i];
                    float wobble = 1f + squash * ((i * 37 % 7) / 7f - 0.5f) * 0.35f;
                    _v.Add(center + new Vector3(p.x * radius * wobble, p.y * radius * tall, p.z * radius * wobble));
                    _n.Add(new Vector3(p.x, p.y * 0.8f + 0.2f, p.z).normalized);
                }
                for (int i = 0; i < it.Length; i++) _t.Add(s + it[i]);
                PadColors();
            }

            /// <summary>道路条带：沿折线、宽 width、贴地高度 y。</summary>
            public void AddRibbon(List<Vector3> pts, float width, float y)
            {
                if (pts.Count < 2) return;
                int s = _v.Count;
                for (int i = 0; i < pts.Count; i++)
                {
                    Vector3 dir = i < pts.Count - 1 ? pts[i + 1] - pts[i] : pts[i] - pts[i - 1];
                    dir.y = 0;
                    if (dir.sqrMagnitude < 1e-4f) dir = Vector3.forward;
                    Vector3 side = Vector3.Cross(Vector3.up, dir.normalized) * (width / 2f);
                    _v.Add(new Vector3(pts[i].x, y, pts[i].z) - side); _n.Add(Vector3.up);
                    _v.Add(new Vector3(pts[i].x, y, pts[i].z) + side); _n.Add(Vector3.up);
                }
                for (int i = 0; i < pts.Count - 1; i++)
                {
                    int a = s + i * 2;
                    _t.Add(a); _t.Add(a + 2); _t.Add(a + 1);
                    _t.Add(a + 1); _t.Add(a + 2); _t.Add(a + 3);
                }
                PadColors();
            }

            public Mesh Build(string name)
            {
                Mesh m = new Mesh();
                m.name = name;
                m.indexFormat = _v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
                m.SetVertices(_v);
                m.SetNormals(_n);
                if (_useColor) { PadColors(); m.SetColors(_c); }
                m.SetTriangles(_t, 0);
                m.RecalculateBounds();
                return m;
            }
        }
    }
}
