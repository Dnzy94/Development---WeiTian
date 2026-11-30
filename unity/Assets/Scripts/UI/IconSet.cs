using System.Collections.Generic;
using UnityEngine;

namespace Weitian.Unity
{
    /// <summary>
    /// 014 界面图标。
    /// - 界面图标（人口、菜单、扳手等）来自 Kenney「Game Icons」（CC0），放在 Resources/KenneyIcons；
    /// - 资源图标（粮食、燃料、木材）Kenney 的包里没有，用代码程序绘制（4×4 超采样的 32×32 贴图，不下载任何东西）；
    ///   其他资源用按资源编号取色的圆角方块。
    /// 只用于显示。
    /// </summary>
    public static class IconSet
    {
        private const int Size = 32;
        private const int Super = 4;
        private static readonly Dictionary<string, Texture2D> _cache = new Dictionary<string, Texture2D>();

        private delegate Color Shade(float u, float v);   // u 向右、v 向上，都在 0..1；返回 RGBA（alpha 0 = 透明）

        /// <summary>Kenney 图标；缺文件时返回 null（界面照常显示文字）。</summary>
        public static Texture2D Kenney(string name)
        {
            string key = "k:" + name;
            Texture2D t;
            if (_cache.TryGetValue(key, out t)) return t;
            t = Resources.Load<Texture2D>("KenneyIcons/" + name);
            _cache[key] = t;
            return t;
        }

        /// <summary>资源图标（Core 的资源编号：0 粮食、2 燃料、3 木材；其余用通用图标）。</summary>
        public static Texture2D Resource(int kind)
        {
            string key = "r:" + kind;
            Texture2D t;
            if (_cache.TryGetValue(key, out t) && t != null) return t;
            switch (kind)
            {
                case 0: t = Make(Wheat); break;
                case 2: t = Make(Flame); break;
                case 3: t = Make(Log); break;
                default:
                    Color body = Color.HSVToRGB((kind * 0.137f) % 1f, 0.45f, 0.85f);
                    t = Make((u, v) => Generic(u, v, body));
                    break;
            }
            _cache[key] = t;
            return t;
        }

        private static Texture2D Make(Shade shade)
        {
            Texture2D t = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            t.filterMode = FilterMode.Bilinear;
            t.wrapMode = TextureWrapMode.Clamp;
            t.hideFlags = HideFlags.HideAndDontSave;
            Color[] px = new Color[Size * Size];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    float r = 0, g = 0, b = 0, a = 0;
                    for (int sy = 0; sy < Super; sy++)
                        for (int sx = 0; sx < Super; sx++)
                        {
                            Color c = shade((x + (sx + 0.5f) / Super) / Size, (y + (sy + 0.5f) / Super) / Size);
                            r += c.r * c.a; g += c.g * c.a; b += c.b * c.a; a += c.a;
                        }
                    float n = Super * Super;
                    px[y * Size + x] = a <= 0f ? new Color(0, 0, 0, 0) : new Color(r / a, g / a, b / a, a / n);
                }
            t.SetPixels(px);
            t.Apply(false, true);
            return t;
        }

        private static bool InEllipse(float u, float v, float cx, float cy, float rx, float ry, float angleDeg)
        {
            float a = angleDeg * Mathf.Deg2Rad, ca = Mathf.Cos(a), sa = Mathf.Sin(a);
            float dx = u - cx, dy = v - cy;
            float px = dx * ca + dy * sa, py = -dx * sa + dy * ca;
            return (px * px) / (rx * rx) + (py * py) / (ry * ry) <= 1f;
        }

        private static readonly Color Clear = new Color(0, 0, 0, 0);

        /// <summary>麦穗：一根茎，两侧各三粒麦，顶上一粒。</summary>
        private static Color Wheat(float u, float v)
        {
            Color stem = new Color(0.62f, 0.50f, 0.22f), grain = new Color(0.97f, 0.80f, 0.32f), edge = new Color(0.66f, 0.48f, 0.16f);
            float[] ys = { 0.42f, 0.58f, 0.74f };
            for (int i = 0; i < ys.Length; i++)
                for (int side = -1; side <= 1; side += 2)
                {
                    float cx = 0.5f + side * 0.15f, cy = ys[i];
                    if (InEllipse(u, v, cx, cy, 0.075f, 0.135f, -side * 38f)) return InEllipse(u, v, cx, cy, 0.05f, 0.105f, -side * 38f) ? grain : edge;
                }
            if (InEllipse(u, v, 0.5f, 0.88f, 0.075f, 0.12f, 0f)) return InEllipse(u, v, 0.5f, 0.88f, 0.05f, 0.09f, 0f) ? grain : edge;
            if (Mathf.Abs(u - 0.5f) < 0.035f && v > 0.06f && v < 0.8f) return stem;
            return Clear;
        }

        /// <summary>火苗：外焰橙红，内焰黄。</summary>
        private static Color Flame(float u, float v)
        {
            if (v < 0.06f || v > 0.96f) return Clear;
            float t = (v - 0.06f) / 0.9f;
            float halfOuter = 0.30f * Mathf.Sin(Mathf.PI * Mathf.Pow(t, 0.75f)) * (1f - 0.25f * t);
            float shift = 0.05f * Mathf.Sin(t * 6f) * t;
            float d = Mathf.Abs(u - 0.5f - shift);
            if (d > halfOuter) return Clear;
            float ti = (v - 0.10f) / 0.5f;
            if (ti > 0f && ti < 1f)
            {
                float halfInner = 0.15f * Mathf.Sin(Mathf.PI * Mathf.Pow(ti, 0.8f));
                if (d < halfInner) return new Color(1f, 0.86f, 0.35f);
            }
            return Color.Lerp(new Color(0.88f, 0.28f, 0.10f), new Color(0.97f, 0.52f, 0.16f), t);
        }

        /// <summary>原木断面：树皮一圈，年轮三圈。</summary>
        private static Color Log(float u, float v)
        {
            float dx = u - 0.5f, dy = v - 0.5f;
            float r = Mathf.Sqrt(dx * dx + dy * dy);
            if (r > 0.44f) return Clear;
            if (r > 0.36f) return new Color(0.40f, 0.27f, 0.15f);
            float ring = Mathf.Abs(Mathf.Repeat(r, 0.085f) - 0.04f);
            return ring < 0.012f ? new Color(0.62f, 0.43f, 0.24f) : new Color(0.82f, 0.64f, 0.40f);
        }

        private static Color Generic(float u, float v, Color body)
        {
            float dx = Mathf.Abs(u - 0.5f) - 0.30f, dy = Mathf.Abs(v - 0.5f) - 0.30f;
            float d = Mathf.Sqrt(Mathf.Max(dx, 0f) * Mathf.Max(dx, 0f) + Mathf.Max(dy, 0f) * Mathf.Max(dy, 0f)) - 0.08f;
            if (d > 0f) return Clear;
            float k = Mathf.Lerp(0.8f, 1.12f, v);
            return new Color(Mathf.Min(1f, body.r * k), Mathf.Min(1f, body.g * k), Mathf.Min(1f, body.b * k), 1f);
        }
    }
}
