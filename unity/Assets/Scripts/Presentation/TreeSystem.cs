using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Weitian.Unity
{
    /// <summary>
    /// 016 树木（只用于显示）：Quaternius Stylized Nature MegaKit（CC0 免费版）的阔叶树、针叶树、枯树、灌木。
    /// - 近处（离相机 nearMeters 以内的区块）：真模型，GPU 实例化（Weitian/Tree 着色器，每棵树一个色调）；
    /// - 远处：每棵树一块面向相机的四边形，贴图是用真模型烘焙的图集（同一相机俯角、同一太阳；季节变化时重烘）；
    /// - 冬季：阔叶树换成同高的枯树模型（落叶，只剩枝干），针叶树与枯树的朝上面积雪；
    /// - 颜色：季节色（底部深、顶部浅）× 每棵树的色调（明暗、两种叶色混合），按（种子，坐标）确定。
    /// 树的位置、种类、高度都由 WorldRenderer 按（种子，坐标）决定后交给这里；本类不碰 Core、不进存档。
    /// </summary>
    public sealed class TreeSystem
    {
        public enum Kind { Broadleaf = 0, Conifer = 1, Shrub = 2, Dead = 3, Grass = 4, Flower = 5, Rock = 6, Fern = 7 }

        /// <summary>016：小植物与石块只在近处画真模型，不做远景面片。</summary>
        private static bool NearOnly(Kind k) { return k >= Kind.Grass; }

        private sealed class Variant
        {
            public string Name;
            public Mesh Mesh;
            public Material[] Mats;
            public float Height, Width;
            public Vector4 Frame;     // 面片在烘焙视图里的范围（minR, maxR, minU, maxU），模型原尺寸
            public Rect Uv;
            public bool NearOnly;   // 016：小植物与石块（只在 PlantMeters 以内画，不投影）
        }

        private sealed class Inst
        {
            public Vector3 Pos;
            public float Yaw, Height, Jitter, Pick;
            public Kind Kind;
            public int Index;        // 同种里第几个模型（0–4）
            public bool Core, Mirror;
        }

        private sealed class Batch
        {
            public int Variant;
            public Matrix4x4[] M = new Matrix4x4[1023];
            public Vector4[] P = new Vector4[1023];
            public int Count;
            public MaterialPropertyBlock Mpb;
        }

        private sealed class Chunk
        {
            public readonly List<Inst> Items = new List<Inst>();
            public Bounds Bounds;
            public bool HasBounds;
            public MeshRenderer Impostor;
            public MeshFilter ImpostorMf;
            public readonly List<Batch> Batches = new List<Batch>();
            public int State = -1;
        }

        private static readonly string[] BroadNames = { "CommonTree_1", "CommonTree_2", "CommonTree_3", "CommonTree_4", "CommonTree_5" };
        private static readonly string[] PineNames = { "Pine_1", "Pine_2", "Pine_3", "Pine_4", "Pine_5" };
        private static readonly string[] DeadNames = { "DeadTree_1", "DeadTree_2", "DeadTree_3", "DeadTree_4", "DeadTree_5" };
        private static readonly string[] ShrubNames = { "Bush_Common", "Bush_Common_Flowers" };
        private static readonly string[] GrassNames = { "Grass_Common_Short", "Grass_Common_Tall", "Grass_Wispy_Short" };
        private static readonly string[] FlowerNames = { "Flower_3_Group", "Flower_4_Group" };
        private static readonly string[] RockNames = { "Rock_Medium_1", "Rock_Medium_2", "Rock_Medium_3" };
        private static readonly string[] FernNames = { "Fern_1", "Plant_1" };
        private const int BakeLayer = 31;
        private const int Cell = 256;

        private readonly List<Variant> _variants = new List<Variant>();
        private readonly Dictionary<string, int> _byName = new Dictionary<string, int>();
        private readonly Dictionary<string, Material> _mats = new Dictionary<string, Material>();
        private readonly Dictionary<long, Chunk> _chunks = new Dictionary<long, Chunk>();
        private readonly float _chunkSize;
        private Transform _root;
        private Material _impostorMat;
        private RenderTexture _atlas;
        private bool _winter;
        private bool _built;
        private int _count;
        private Plane[] _planes = new Plane[6];

        public bool Available { get; private set; }
        public float NearMeters = 90f;
        /// <summary>016：小植物与石块的近景半径（米），比树短；它们不投影。</summary>
        public float PlantMeters = 28f;
        public float MaxCrown = 9f;
        public bool Visible = true;
        /// <summary>
        /// 016 树的外观比选（trees.style）：'B' = 016 原样；'C' = 调整版（树冠水平放大 CrownScale 倍、绿色降饱和偏中深绿、树干深褐、
        /// 约 45% 的阔叶树换成针叶树，冬季枯树不超过约三分之一）；'D' = 混合版（近处真模型同 C 的颜色，远处是圆润成片的程序树冠，不烘焙面片）。
        /// 'A'（015 的团块树）不经过本类，由 WorldRenderer 回退到程序树。
        /// </summary>
        public char Style = 'B';
        public float CrownScale = 1.4f;
        /// <summary>D 方案远处树冠用的材质（Weitian/Foliage，按顶点色取调色板）。</summary>
        public Material BlobMaterial;
        private bool Tuned { get { return Style == 'C' || Style == 'D'; } }
        public float BakePitch = 53.13f;
        public int Count { get { return _count; } }
        public int NearChunks { get; private set; }
        public int FarChunks { get; private set; }
        public int VariantCount { get { return _variants.Count; } }
        public Transform Root { get { return _root; } }

        public TreeSystem(Transform parent, float chunkSize)
        {
            _chunkSize = Mathf.Max(8f, chunkSize);
            _root = new GameObject("Decor forest (presentation, trees)").transform;
            _root.SetParent(parent, false);
            Shader ts = Resources.Load<Shader>("WeitianTree");
            if (ts == null) ts = Shader.Find("Weitian/Tree");
            Shader isr = Resources.Load<Shader>("WeitianTreeImpostor");
            if (isr == null) isr = Shader.Find("Weitian/TreeImpostor");
            if (ts == null || isr == null || !ts.isSupported) { Available = false; return; }
            foreach (string[] set in new[] { BroadNames, PineNames, DeadNames, ShrubNames, GrassNames, FlowerNames, RockNames, FernNames })
                foreach (string n in set) LoadVariant(n, ts);
            Available = _variants.Count == BroadNames.Length + PineNames.Length + DeadNames.Length + ShrubNames.Length + GrassNames.Length + FlowerNames.Length + RockNames.Length + FernNames.Length;
            _impostorMat = new Material(isr);
        }

        // ---------- 模型 ----------

        private void LoadVariant(string name, Shader ts)
        {
            GameObject g = Resources.Load<GameObject>("Nature/" + name);
            if (g == null) { Debug.LogWarning("Nature model missing: " + name); return; }
            Dictionary<string, List<CombineInstance>> groups = new Dictionary<string, List<CombineInstance>>();
            List<string> order = new List<string>();
            foreach (MeshFilter mf in g.GetComponentsInChildren<MeshFilter>(true))
            {
                MeshRenderer mr = mf.GetComponent<MeshRenderer>();
                if (mr == null || mf.sharedMesh == null) continue;
                Material[] src = mr.sharedMaterials;
                for (int s = 0; s < mf.sharedMesh.subMeshCount; s++)
                {
                    string mname = s < src.Length && src[s] != null ? src[s].name : "Leaves_NormalTree";
                    string tex = TextureFor(mname);
                    List<CombineInstance> list;
                    if (!groups.TryGetValue(tex, out list)) { list = new List<CombineInstance>(); groups[tex] = list; order.Add(tex); }
                    CombineInstance ci = new CombineInstance();
                    ci.mesh = mf.sharedMesh;
                    ci.subMeshIndex = s;
                    ci.transform = mf.transform.localToWorldMatrix;
                    list.Add(ci);
                }
            }
            if (order.Count == 0) return;
            // 树干在前、树叶在后（同一种树的材质顺序固定）
            order.Sort((a, b) => (a.StartsWith("Bark") ? 0 : 1).CompareTo(b.StartsWith("Bark") ? 0 : 1));
            CombineInstance[] parts = new CombineInstance[order.Count];
            Material[] mats = new Material[order.Count];
            for (int i = 0; i < order.Count; i++)
            {
                Mesh gm = new Mesh();
                gm.indexFormat = IndexFormat.UInt32;
                gm.CombineMeshes(groups[order[i]].ToArray(), true, true);
                parts[i] = new CombineInstance { mesh = gm, subMeshIndex = 0, transform = Matrix4x4.identity };
                mats[i] = MaterialFor(order[i], ts);
            }
            Mesh m = new Mesh();
            m.name = "Tree " + name;
            m.indexFormat = IndexFormat.UInt32;
            m.CombineMeshes(parts, false, false);
            m.RecalculateBounds();
            Bounds b = m.bounds;
            Variant v = new Variant();
            v.Name = name;
            v.Mesh = m;
            v.Mats = mats;
            v.Height = Mathf.Max(0.5f, b.max.y);
            v.Width = Mathf.Max(b.size.x, b.size.z);
            v.NearOnly = System.Array.IndexOf(GrassNames, name) >= 0 || System.Array.IndexOf(FlowerNames, name) >= 0 || System.Array.IndexOf(RockNames, name) >= 0 || System.Array.IndexOf(FernNames, name) >= 0;
            _byName[name] = _variants.Count;
            _variants.Add(v);
        }

        private static string TextureFor(string materialName)
        {
            string n = materialName.ToLowerInvariant();
            int cut = n.IndexOf(" (instance)"); if (cut > 0) n = n.Substring(0, cut);
            if (n == "grass") return "Grass";
            if (n == "leaves") return "Leaves";
            if (n.StartsWith("rocks")) return "Rocks_Diffuse";
            if (n.Contains("bark")) return n.Contains("dead") ? "Bark_DeadTree" : "Bark_NormalTree";
            if (n.Contains("flower")) return "Flowers";
            if (n.Contains("pine")) return "Leaf_Pine";
            if (n.Contains("twisted")) return "Leaves_TwistedTree";
            return "Leaves_NormalTree";
        }

        private Material MaterialFor(string tex, Shader ts)
        {
            Material m;
            if (_mats.TryGetValue(tex, out m)) return m;
            Material template = Resources.Load<Material>("WeitianTreeInstanced");   // 开启实例化的模板（保住实例化变体，见 NatureTools）
            m = template != null ? new Material(template) : new Material(ts);
            m.name = "Tree " + tex;
            m.mainTexture = Resources.Load<Texture2D>("NatureTex/" + tex);
            bool leaf = tex.StartsWith("Leaves_") || tex.StartsWith("Leaf_") || tex == "Grass";   // 白色遮罩、着色器上色；Leaves / Flowers / Rocks 自带颜色
            m.SetFloat("_IsLeaf", leaf ? 1f : 0f);
            m.SetFloat("_Cutoff", leaf ? 0.45f : 0.3f);
            m.enableInstancing = true;
            _mats[tex] = m;
            return m;
        }

        /// <summary>某种树在当前季节用的模型（冬季阔叶树换成同序号的枯树）。</summary>
        private Kind EffectiveKind(Inst t)
        {
            if (Tuned && t.Kind == Kind.Broadleaf && Mathf.Repeat(t.Jitter * 13.7f + t.Pick * 7.3f, 1f) < 0.45f) return Kind.Conifer;
            return t.Kind;
        }

        private int VariantOf(Inst t)
        {
            switch (EffectiveKind(t))
            {
                case Kind.Broadleaf: return _byName[(_winter ? DeadNames : BroadNames)[t.Index % 5]];
                case Kind.Conifer: return _byName[PineNames[t.Index % 5]];
                case Kind.Shrub: return _byName[ShrubNames[(_winter ? 0 : t.Index) % 2]];
                case Kind.Grass: return _byName[GrassNames[t.Index % 3]];
                case Kind.Flower: return _byName[FlowerNames[t.Index % 2]];
                case Kind.Rock: return _byName[RockNames[t.Index % 3]];
                case Kind.Fern: return _byName[FernNames[t.Index % 2]];
                default: return _byName[DeadNames[t.Index % 5]];
            }
        }

        private float ScaleOf(Inst t, Variant v)
        {
            float s = t.Height / v.Height;
            if (t.Kind != Kind.Shrub && !NearOnly(t.Kind) && v.Width * s > MaxCrown) s = MaxCrown / v.Width;
            return s;
        }

        /// <summary>水平方向的额外放大（C / D：树冠放大让林冠合拢；小植物不放大）。</summary>
        private float WidthScaleOf(Inst t)
        {
            return Tuned && !NearOnly(t.Kind) && t.Kind != Kind.Shrub ? CrownScale : 1f;
        }

        // ---------- 登记 ----------

        /// <summary>登记一棵树：种类、同种里的模型序号、位置、目标高度（米）、朝向、两个确定性随机数（明暗、叶色）、是否 Core 可伐的树。</summary>
        public void Add(Kind kind, int index, Vector3 pos, float height, float yaw, float jitter, float pick, bool core, bool mirror)
        {
            Inst t = new Inst { Kind = kind, Index = Mathf.Abs(index), Pos = pos, Height = height, Yaw = yaw, Jitter = jitter, Pick = pick, Core = core, Mirror = mirror };
            long key = Key(pos.x, pos.z);
            Chunk c;
            if (!_chunks.TryGetValue(key, out c)) { c = new Chunk(); _chunks[key] = c; }
            c.Items.Add(t);
            _count++;
        }

        /// <summary>A1：工地/建筑占地（世界 x/z 米）里的装饰植物（非 Core 树、草、花、石）不再画，避免穿进模型。Core 树不动（它们归 Core 管）。</summary>
        public int RemoveDecorIn(float x0, float z0, float x1, float z1)
        {
            int n = 0;
            foreach (Chunk c in _chunks.Values) n += c.Items.RemoveAll(t => !t.Core && t.Pos.x > x0 && t.Pos.x < x1 && t.Pos.z > z0 && t.Pos.z < z1);
            if (n > 0) { _count -= n; _dirty = true; }
            return n;
        }

        private bool _dirty;

        private long Key(float x, float z)
        {
            int cx = Mathf.FloorToInt(x / _chunkSize) + 10000, cz = Mathf.FloorToInt(z / _chunkSize) + 10000;
            return (long)cx * 100000 + cz;
        }

        // ---------- 季节：上色、烘焙远景图集、重建 ----------

        /// <summary>按季节设置颜色与积雪；重新烘焙远景图集并重建每个区块（冬季换模型）。</summary>
        public void SetSeason(VisualConfig.SeasonPalette p, Color snowColor, bool winter, bool autumn, Color coreTint)
        {
            if (!Available) return;
            _winter = winter;
            _autumn = autumn;
            _coreTint = coreTint;
            _broadA = VisualConfig.C(p.broadleafA); _broadB = VisualConfig.C(p.broadleafB);
            Color conifer = VisualConfig.C(p.conifer), shrub = VisualConfig.C(p.shrub);
            float snow = Mathf.Clamp01(p.snow * 1.3f);
            foreach (KeyValuePair<string, Material> kv in _mats)
            {
                Material m = kv.Value;
                Color baseC = kv.Key == "Leaf_Pine" ? conifer : kv.Key == "Leaves_TwistedTree" ? shrub : kv.Key == "Grass" ? VisualConfig.C(p.terrace) * 1.05f : _broadA;
                if (Style == 'D' && kv.Key != "Grass")
                {
                    // D：近处真模型用与远处圆冠同一组颜色（季节调色板原色，不降饱和；明暗范围与 Foliage 着色器相当），拉近时看不出交界
                    m.SetColor("_LeafDark", baseC * 0.78f);
                    m.SetColor("_LeafLight", baseC * 1.12f);
                }
                else if (Tuned && kv.Key != "Grass")
                {
                    // C / D：降饱和、偏中绿到深绿（参考 SS 城市图里的树），顶部只略亮
                    float gray = baseC.r * 0.3f + baseC.g * 0.59f + baseC.b * 0.11f;
                    baseC = Color.Lerp(baseC, new Color(gray, gray, gray), 0.3f) * 0.92f;
                    m.SetColor("_LeafDark", baseC * 0.58f);
                    m.SetColor("_LeafLight", baseC * 1.08f);
                }
                else
                {
                    m.SetColor("_LeafDark", baseC * 0.62f);
                    m.SetColor("_LeafLight", Color.Lerp(baseC * 1.35f, new Color(0.85f, 0.9f, 0.55f), 0.12f));
                }
                // 枯树（冬季的落叶阔叶树）树皮贴图偏灰紫：乘暖褐色，免得整片树林发灰
                Color bark = kv.Key == "Bark_DeadTree" ? new Color(0.95f, 0.78f, 0.62f) : Color.white;
                if (Tuned) bark = kv.Key == "Bark_DeadTree" ? new Color(0.62f, 0.50f, 0.42f) : new Color(0.42f, 0.32f, 0.25f);   // C / D：树干深褐
                m.SetColor("_BarkTint", Color.Lerp(bark, bark * new Color(0.9f, 0.92f, 0.95f), p.snow));
                m.SetFloat("_Snow", snow);
                m.SetFloat("_SnowMax", 0.74f);   // 016 阶段 4.1：0.6 → 0.74，冬季近景树上雪更明显（仍露出下层深绿）
                m.SetColor("_SnowColor", snowColor);
            }
            _palette = p;
            if (Style != 'D') Bake();
            Rebuild();
        }

        private Color _broadA = Color.green, _broadB = Color.green, _coreTint = Color.white;
        private bool _autumn;
        private VisualConfig.SeasonPalette _palette;

        /// <summary>016：秋季阔叶树的叶色（按 Pick 确定性地分到黄、橙、红、黄绿、仍是绿色五档；比例 24 / 24 / 18 / 16 / 18 %）。</summary>
        private static readonly Color[] AutumnColors =
        {
            new Color(0.80f, 0.64f, 0.18f), new Color(0.74f, 0.40f, 0.13f), new Color(0.62f, 0.20f, 0.10f),
            new Color(0.55f, 0.55f, 0.18f), new Color(0.30f, 0.44f, 0.18f)
        };
        private static readonly float[] AutumnCuts = { 0.24f, 0.48f, 0.66f, 0.82f, 1.01f };

        /// <summary>每棵树的色调：明暗 ±12%；阔叶树按 Pick 在两种叶色之间取（秋天一橙一黄）；Core 可伐的树另乘 coreTint（略浅，能和装饰树区分）。</summary>
        private Color TintOf(Inst t)
        {
            float b = Style == 'D' ? 0.90f + 0.24f * t.Jitter : Tuned ? 0.92f + 0.16f * t.Jitter : 0.88f + 0.24f * t.Jitter;
            if (Tuned && EffectiveKind(t) != Kind.Broadleaf) return new Color(b, b, b, 1f);
            Color c = new Color(b, b, b, 1f);
            bool baseOk = _broadA.r > 0.001f && _broadA.g > 0.001f && _broadA.b > 0.001f;
            if (t.Kind == Kind.Broadleaf && !_winter && baseOk)
            {
                Color target = _broadA;
                if (_autumn && Style != 'D') { for (int i = 0; i < AutumnCuts.Length; i++) if (t.Pick < AutumnCuts[i]) { target = AutumnColors[i]; break; } }
                else if (_autumn && t.Pick > 0.5f) target = _broadB;   // D：与远处圆冠一样，秋天两种叶色按 Pick 取
                if (_autumn && Style == 'C') { float gy = target.r * 0.3f + target.g * 0.59f + target.b * 0.11f; target = Color.Lerp(target, new Color(gy, gy, gy), 0.25f) * 0.9f; }
                else if (t.Pick > 0.5f) target = _broadB;
                c = new Color(c.r * target.r / _broadA.r, c.g * target.g / _broadA.g, c.b * target.b / _broadA.b, 1f);
            }
            if (t.Core) c = new Color(c.r * _coreTint.r, c.g * _coreTint.g, c.b * _coreTint.b, 1f);
            return c;
        }

        private RenderTexture _mask;
        private readonly Dictionary<Material, Material> _maskMats = new Dictionary<Material, Material>();
        private Shader _maskShader;

        private RenderTexture MakeAtlas(RenderTexture rt, int w, int h, string name)
        {
            if (rt != null && rt.width == w && rt.height == h) return rt;
            if (rt != null) rt.Release();
            rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            rt.useMipMap = true;
            rt.autoGenerateMips = false;
            rt.filterMode = FilterMode.Trilinear;
            rt.anisoLevel = 2;
            rt.wrapMode = TextureWrapMode.Clamp;
            rt.name = name;
            rt.Create();
            return rt;
        }

        private Material MaskOf(Material m)
        {
            Material k;
            if (_maskMats.TryGetValue(m, out k)) return k;
            k = new Material(_maskShader);
            k.mainTexture = m.mainTexture;
            k.SetFloat("_Cutoff", m.GetFloat("_Cutoff"));
            _maskMats[m] = k;
            return k;
        }

        /// <summary>
        /// 烘焙远景面片：每种模型在图集里占一格，用与主相机远景相同的俯角正交拍一张颜色图（真材质、当前太阳与环境光、不开雾），
        /// 再用遮罩着色器拍一张遮罩图（同样的 alpha 测试，画到的地方白色）。树着色器的输出不写 alpha，所以遮罩单独烘。
        /// </summary>
        private void Bake()
        {
            int cols = 5, rows = Mathf.CeilToInt(_variants.Count / (float)cols);
            _atlas = MakeAtlas(_atlas, cols * Cell, rows * Cell, "Tree impostor atlas");
            _mask = MakeAtlas(_mask, cols * Cell, rows * Cell, "Tree impostor mask");
            if (_maskShader == null) { _maskShader = Resources.Load<Shader>("WeitianTreeMask"); if (_maskShader == null) _maskShader = Shader.Find("Weitian/TreeMask"); }
            RenderTexture prev = RenderTexture.active;
            foreach (RenderTexture rt in new[] { _atlas, _mask }) { RenderTexture.active = rt; GL.Clear(true, true, new Color(0, 0, 0, 0)); }
            RenderTexture.active = prev;

            GameObject camGo = new GameObject("Tree impostor bake camera");
            Camera c = camGo.AddComponent<Camera>();
            c.enabled = false;
            c.orthographic = true;
            c.clearFlags = CameraClearFlags.Nothing;
            c.cullingMask = 1 << BakeLayer;
            c.allowHDR = false;
            c.allowMSAA = false;
            c.nearClipPlane = 1f;
            c.farClipPlane = 600f;
            bool fog = RenderSettings.fog;
            RenderSettings.fog = false;
            Quaternion rot = Quaternion.Euler(BakePitch, 0f, 0f);
            Vector3 right = rot * Vector3.right, up = rot * Vector3.up, fwd = rot * Vector3.forward;
            Vector3 origin = new Vector3(-20000f, 0f, -20000f);
            for (int i = 0; i < _variants.Count; i++)
            {
                Variant v = _variants[i];
                Vector3[] verts = v.Mesh.vertices;
                float minR = float.MaxValue, maxR = float.MinValue, minU = float.MaxValue, maxU = float.MinValue;
                foreach (Vector3 p in verts)
                {
                    float r = Vector3.Dot(p, right), u = Vector3.Dot(p, up);
                    if (r < minR) minR = r; if (r > maxR) maxR = r; if (u < minU) minU = u; if (u > maxU) maxU = u;
                }
                float half = Mathf.Max(maxR - minR, maxU - minU) * 0.5f * 1.03f;
                float cR = (minR + maxR) * 0.5f, cU = (minU + maxU) * 0.5f;
                v.Frame = new Vector4(cR - half, cR + half, cU - half, cU + half);
                int col = i % cols, row = i / cols;
                v.Uv = new Rect(col / (float)cols, row / (float)rows, 1f / cols, 1f / rows);

                GameObject go = new GameObject("bake " + v.Name);
                go.layer = BakeLayer;
                go.transform.position = origin;
                go.AddComponent<MeshFilter>().sharedMesh = v.Mesh;
                MeshRenderer mr = go.AddComponent<MeshRenderer>();
                mr.shadowCastingMode = ShadowCastingMode.On;
                MaterialPropertyBlock mpb = new MaterialPropertyBlock();
                mpb.SetVector("_Inst", new Vector4(1f, 1f, 1f, 1f / v.Height));
                mr.SetPropertyBlock(mpb);
                c.orthographicSize = half;
                c.rect = v.Uv;
                c.transform.rotation = rot;
                c.transform.position = origin + right * cR + up * cU - fwd * 300f;
                mr.sharedMaterials = v.Mats;
                c.targetTexture = _atlas;
                c.Render();
                Material[] masks = new Material[v.Mats.Length];
                for (int k = 0; k < masks.Length; k++) masks[k] = MaskOf(v.Mats[k]);
                mr.sharedMaterials = masks;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                c.targetTexture = _mask;
                c.Render();
                Object.DestroyImmediate(go);
            }
            RenderSettings.fog = fog;
            c.targetTexture = null;
            Object.DestroyImmediate(camGo);
            _atlas.GenerateMips();
            _mask.GenerateMips();
            _impostorMat.mainTexture = _atlas;
            _impostorMat.SetTexture("_MaskTex", _mask);
        }

        private void Rebuild()
        {
            Quaternion rot = Quaternion.Euler(BakePitch, 0f, 0f);
            Vector3 right = rot * Vector3.right, up = rot * Vector3.up;
            foreach (KeyValuePair<long, Chunk> kv in _chunks)
            {
                Chunk c = kv.Value;
                c.Batches.Clear();
                c.HasBounds = false;
                List<Vector3> vs = new List<Vector3>(c.Items.Count * 4);
                List<Vector2> uvs = new List<Vector2>(c.Items.Count * 4);
                List<Color32> cols = new List<Color32>(c.Items.Count * 4);
                List<int> tris = new List<int>(c.Items.Count * 6);
                Dictionary<int, Batch> open = new Dictionary<int, Batch>();
                VisualMeshes.MergedBuilder blobs = Style == 'D' ? new VisualMeshes.MergedBuilder() : null;
                foreach (Inst t in c.Items)
                {
                    if (_winter && (t.Kind == Kind.Flower || t.Kind == Kind.Fern || t.Kind == Kind.Grass)) continue;   // 冬季花草不显示（雪地上绿色草丛很突兀）
                    int vi = VariantOf(t);
                    Variant v = _variants[vi];
                    float s = ScaleOf(t, v);
                    Color tint = TintOf(t);
                    // 近处：实例化
                    Batch b;
                    if (!open.TryGetValue(vi, out b) || b.Count >= 1023) { b = new Batch { Variant = vi, Mpb = new MaterialPropertyBlock() }; open[vi] = b; c.Batches.Add(b); }
                    float ws = WidthScaleOf(t);
                    b.M[b.Count] = Matrix4x4.TRS(t.Pos, Quaternion.Euler(0f, t.Yaw, 0f), new Vector3((t.Mirror ? -s : s) * ws, s, s * ws));
                    b.P[b.Count] = new Vector4(tint.r, tint.g, tint.b, 1f / (v.Height * s));
                    b.Count++;
                    Bounds tb = new Bounds(t.Pos + Vector3.up * v.Height * s * 0.5f, new Vector3(v.Width * s * ws, v.Height * s, v.Width * s * ws));
                    if (!c.HasBounds) { c.Bounds = tb; c.HasBounds = true; } else c.Bounds.Encapsulate(tb);
                    if (NearOnly(t.Kind)) continue;
                    if (Style == 'D') { AddBlob(blobs, t, v, s, ws); continue; }
                    // 远处：面片
                    Vector4 f = v.Frame * s;
                    f.x *= ws; f.y *= ws;
                    float r0 = t.Mirror ? -f.y : f.x, r1 = t.Mirror ? -f.x : f.y;
                    float u0 = t.Mirror ? v.Uv.xMax : v.Uv.xMin, u1 = t.Mirror ? v.Uv.xMin : v.Uv.xMax;
                    int i0 = vs.Count;
                    vs.Add(t.Pos + right * r0 + up * f.z); uvs.Add(new Vector2(u0, v.Uv.yMin));
                    vs.Add(t.Pos + right * r1 + up * f.z); uvs.Add(new Vector2(u1, v.Uv.yMin));
                    vs.Add(t.Pos + right * r0 + up * f.w); uvs.Add(new Vector2(u0, v.Uv.yMax));
                    vs.Add(t.Pos + right * r1 + up * f.w); uvs.Add(new Vector2(u1, v.Uv.yMax));
                    Color32 c32 = new Color(tint.r * 0.5f, tint.g * 0.5f, tint.b * 0.5f, 1f);   // 面片着色器 ×2：色调可以大于 1（例如秋天里仍是绿色的树）
                    cols.Add(c32); cols.Add(c32); cols.Add(c32); cols.Add(c32);
                    tris.Add(i0); tris.Add(i0 + 2); tris.Add(i0 + 1);
                    tris.Add(i0 + 1); tris.Add(i0 + 2); tris.Add(i0 + 3);
                }
                foreach (Batch b in c.Batches) b.Mpb.SetVectorArray("_Inst", b.P);
                if (c.Impostor == null)
                {
                    GameObject go = new GameObject("Tree impostors " + kv.Key);
                    go.transform.SetParent(_root, false);
                    c.ImpostorMf = go.AddComponent<MeshFilter>();
                    c.Impostor = go.AddComponent<MeshRenderer>();
                    c.Impostor.sharedMaterial = _impostorMat;
                    c.Impostor.shadowCastingMode = ShadowCastingMode.Off;
                    c.Impostor.receiveShadows = false;
                }
                if (Style == 'D')
                {
                    // D：远处是圆润的程序树冠（Weitian/Foliage 材质），不用面片
                    if (c.ImpostorMf.sharedMesh != null) Object.Destroy(c.ImpostorMf.sharedMesh);
                    c.ImpostorMf.sharedMesh = blobs.VertexCount > 0 ? blobs.Build("Tree blobs") : null;
                    if (BlobMaterial != null) c.Impostor.sharedMaterial = BlobMaterial;
                    c.State = -1;
                    continue;
                }
                Mesh m = c.ImpostorMf.sharedMesh;
                if (m == null) { m = new Mesh(); m.name = "Tree impostors"; m.indexFormat = IndexFormat.UInt32; c.ImpostorMf.sharedMesh = m; }
                m.Clear();
                m.SetVertices(vs);
                m.SetUVs(0, uvs);
                m.SetColors(cols);
                m.SetTriangles(tris, 0);
                m.RecalculateBounds();
                c.State = -1;
            }
            _built = true;
        }

        /// <summary>
        /// D 方案的远景树冠：阔叶 = 圆润的椭球（中心在 0.62 树高，半径 = 冠径一半），针叶 = 两层圆锥（10 边），
        /// 冬季的落叶阔叶树 = 小而淡的枯树色团（不画乱枝）。顶点色 = 调色板序号 + 明暗（Weitian/Foliage），颜色随季节换。
        /// </summary>
        private void AddBlob(VisualMeshes.MergedBuilder b, Inst t, Variant v, float s, float ws)
        {
            Kind k = EffectiveKind(t);
            float h = v.Height * s, r = v.Width * s * ws * 0.5f;
            float j = 0.25f + 0.6f * t.Jitter;
            if (k == Kind.Conifer)
            {
                // 冬季：上层圆锥积雪多、下层少，远看是深绿加白顶（Foliage 着色器按朝上的面积雪）
                b.Tint = VisualMeshes.FoliageTint(PalConifer, j, 0.7f);
                b.AddCone(t.Pos + Vector3.up * h * 0.12f, r * 1.0f, h * 0.55f, 10, t.Pick);
                b.Tint = VisualMeshes.FoliageTint(PalConifer, j, 1f);
                b.AddCone(t.Pos + Vector3.up * h * 0.42f, r * 0.72f, h * 0.58f, 10, t.Pick + 0.5f);
            }
            else if (k == Kind.Shrub)
            {
                b.Tint = VisualMeshes.FoliageTint(PalShrub, j, 0.9f);
                b.AddEllipsoid(t.Pos + Vector3.up * h * 0.45f, new Vector3(r, h * 0.5f, r), t.Pick, 0.3f);
            }
            else if (k == Kind.Dead || _winter)
            {
                // 冬季的落叶阔叶树 / 枯树：细而稀疏的光秃轮廓（一根树干 + 五根斜向上的枝），冷灰褐，不画实心球
                b.Tint = VisualMeshes.FoliageTint(PalDead, 0.35f + 0.3f * t.Jitter, 0.25f);
                Vector3 top = t.Pos + Vector3.up * h * 0.8f;
                b.AddPrism(t.Pos, top, 0.12f + h * 0.008f, 4);
                for (int i = 0; i < 5; i++)
                {
                    float a = (t.Pick + i / 5f) * Mathf.PI * 2f;
                    Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    Vector3 from = t.Pos + Vector3.up * h * (0.38f + 0.08f * (i % 3));
                    b.AddPrism(from, from + dir * r * 0.65f + Vector3.up * h * 0.32f, 0.07f, 3);
                }
            }
            else
            {
                b.Tint = VisualMeshes.FoliageTint(t.Pick > 0.5f ? PalBroadB : PalBroadA, j, 0.45f);
                b.AddEllipsoid(t.Pos + Vector3.up * h * 0.62f, new Vector3(r, h * 0.36f, r), t.Pick, 0.35f);
            }
        }

        private const int PalBroadA = 0, PalBroadB = 1, PalConifer = 2, PalShrub = 3, PalDead = 4;

        // ---------- 每帧 ----------

        /// <summary>每帧：近处的区块画实例化的真模型（视锥外的不画），远处的区块显示面片。shadows = 实时阴影是否开着。</summary>
        public void Draw(Camera cam, bool shadows)
        {
            // shortcut: 整体重建（所有区块），工地完工才触发、一帧最多一次；区块很多时再改成只重建受影响区块
            if (_dirty && _built) { _dirty = false; Rebuild(); }
            if (!Available || !_built || cam == null) return;
            GeometryUtility.CalculateFrustumPlanes(cam, _planes);
            Vector3 cp = cam.transform.position;
            int near = 0, far = 0;
            ShadowCastingMode sm = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            foreach (Chunk c in _chunks.Values)
            {
                if (!c.HasBounds) continue;
                float d2 = c.Bounds.SqrDistance(cp);
                int state = Visible ? (d2 < NearMeters * NearMeters ? 0 : 1) : 2;
                if (state != c.State) { c.State = state; c.Impostor.enabled = state == 1; }
                if (state == 1) { far++; continue; }
                if (state == 2) continue;
                near++;
                if (!GeometryUtility.TestPlanesAABB(_planes, c.Bounds)) continue;
                bool plants = d2 < PlantMeters * PlantMeters;
                foreach (Batch b in c.Batches)
                {
                    Variant v = _variants[b.Variant];
                    if (v.NearOnly && !plants) continue;
                    ShadowCastingMode bm = v.NearOnly ? ShadowCastingMode.Off : sm;
                    for (int s = 0; s < v.Mats.Length; s++)
                        Graphics.DrawMeshInstanced(v.Mesh, s, v.Mats[s], b.M, b.Count, b.Mpb, bm, true, 0);
                }
            }
            NearChunks = near;
            FarChunks = far;
        }

        /// <summary>尺寸统计（量尺寸的测试模式用）：每个模型的原高、原冠径、三角形数、子网格与材质、包围盒；图集里不透明像素的比例。</summary>
        public string VariantInfo()
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            foreach (Variant v in _variants)
            {
                sb.Append(v.Name).Append(": native h ").Append(v.Height.ToString("0.0")).Append(" w ").Append(v.Width.ToString("0.0")).Append(" tris ").Append(v.Mesh.triangles.Length / 3)
                  .Append(" submeshes ").Append(v.Mesh.subMeshCount).Append(" bounds ").Append(v.Mesh.bounds.ToString("0.0")).Append(" mats");
                foreach (Material m in v.Mats) sb.Append(' ').Append(m == null ? "null" : m.name + "(tex " + (m.mainTexture == null ? "null" : m.mainTexture.name) + ")");
                sb.Append('\n');
            }
            if (_atlas != null)
            {
                RenderTexture prev = RenderTexture.active;
                RenderTexture.active = _mask;
                Texture2D t = new Texture2D(_atlas.width, _atlas.height, TextureFormat.RGBA32, false);
                t.ReadPixels(new Rect(0, 0, _atlas.width, _atlas.height), 0, 0);
                t.Apply();
                RenderTexture.active = prev;
                int on = 0; Color32[] px = t.GetPixels32();
                foreach (Color32 c in px) if (c.r > 128) on++;
                sb.Append("atlas ").Append(_atlas.width).Append('x').Append(_atlas.height).Append(" opaque pixels ").Append((100f * on / px.Length).ToString("0.0")).Append("%\n");
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(Application.temporaryCachePath, "tree-atlas.png"), t.EncodeToPNG());
                sb.Append("atlas png ").Append(System.IO.Path.Combine(Application.temporaryCachePath, "tree-atlas.png")).Append('\n');
                RenderTexture.active = _atlas;
                t.ReadPixels(new Rect(0, 0, _atlas.width, _atlas.height), 0, 0);
                t.Apply();
                RenderTexture.active = prev;
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(Application.temporaryCachePath, "tree-atlas-color.png"), t.EncodeToPNG());
                Object.DestroyImmediate(t);
            }
            sb.Append("chunks near ").Append(NearChunks).Append(" far ").Append(FarChunks).Append(", trees ").Append(_count).Append(", built ").Append(_built).Append('\n');
            return sb.ToString();
        }

        /// <summary>某棵树画出来的高与冠径（米），给 WorldRenderer 的尺寸统计与烘焙阴影用。</summary>
        public Vector2 SizeOf(Kind kind, int index, float height)
        {
            if (!Available) return new Vector2(height, height * 0.5f);
            Inst t = new Inst { Kind = kind, Index = Mathf.Abs(index), Height = height };
            Variant v = _variants[VariantOf(t)];
            float s = ScaleOf(t, v);
            return new Vector2(v.Height * s, v.Width * s);
        }
    }
}
