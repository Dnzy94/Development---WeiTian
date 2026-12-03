using System.Collections.Generic;
using UnityEngine;

namespace Weitian.Unity
{
    /// <summary>
    /// 014：Quaternius Medieval Village MegaKit（CC0，免费版）的模块库与建筑拼装。只用于显示。
    /// 模块是 2 米宽、3 米高的墙段和屋顶、烟囱、栅栏等。拼装时把同一种材质的所有零件合并成一个网格，
    /// 同一种建筑模板的网格只合并一次，所有同类建筑共用（同网格同材质，GPU 实例化 / 合批）。
    /// 模块的外立面朝本地 +z（墙、屋顶前檐、山墙都是这样）；若素材实际朝向相反，只改 <see cref="ExteriorYaw"/>。
    /// 坐标：建筑局部坐标，原点在脚印中心的地面上；脊线沿 z；正面（门所在的长边）朝本地 +x。
    /// </summary>
    public static class MegaKit
    {
        /// <summary>墙段外立面相对本地 +z 的偏转（度）。素材的外立面朝 +z 时为 0。</summary>
        public const float ExteriorYaw = 0f;
        public const float WallHeight = 3.0f;
        public static string DebugInfo;

        private static readonly Dictionary<string, GameObject> _models = new Dictionary<string, GameObject>();
        private static readonly Dictionary<string, Material> _mats = new Dictionary<string, Material>();

        public static GameObject Model(string name)
        {
            GameObject g;
            if (_models.TryGetValue(name, out g)) return g;
            g = Resources.Load<GameObject>("Medieval/" + name);
            if (g == null) g = Resources.Load<GameObject>("Props/" + name);   // 016：Fantasy Props MegaKit（CC0 免费版）
            _models[name] = g;
            return g;
        }

        public static Material Mat(string name)
        {
            Material m;
            if (_mats.TryGetValue(name, out m)) return m;
            m = Resources.Load<Material>("MedievalMats/" + name);
            if (m == null) m = PropsMat(name);
            _mats[name] = m;
            return m;
        }

        /// <summary>
        /// 016：Fantasy Props MegaKit 的材质（运行时生成 Standard 材质，开启实例化）：MI_Trim_Furniture / Metal / Cloth / Props（含 _Vertex）各用对应的基础色贴图，
        /// MI_Banner（摊位顶棚）用布料贴图。不是 MI_Trim / MI_Banner 的名字返回 null。
        /// </summary>
        private static Material PropsMat(string name)
        {
            string tex = name.StartsWith("MI_Trim_Furniture") ? "Furniture" : name.StartsWith("MI_Trim_Metal") ? "Metal"
                : name.StartsWith("MI_Trim_Cloth") || name.StartsWith("MI_Banner") ? "Cloth" : name.StartsWith("MI_Trim_Props") ? "Props" : null;
            if (tex == null) return null;
            Texture2D t = Resources.Load<Texture2D>("PropsTex/T_Trim_" + tex + "_BaseColor");
            if (t == null) return null;
            Material m = new Material(PlaceholderWorld.Base());
            m.name = name;
            m.mainTexture = t;
            m.color = name.StartsWith("MI_Banner") ? new Color(0.92f, 0.86f, 0.74f) : Color.white;
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.12f);
            m.enableInstancing = true;
            return m;
        }

        private static readonly Dictionary<Mesh, Mesh> _outlineMeshes = new Dictionary<Mesh, Mesh>();

        /// <summary>
        /// 描边用的网格：顶点位置相同的顶点法线取平均（硬边处不会裂开），只给反向外壳着色器用；渲染用原网格。
        /// </summary>
        public static Mesh OutlineMesh(Mesh src)
        {
            Mesh o;
            if (_outlineMeshes.TryGetValue(src, out o)) return o;
            Vector3[] v = src.vertices, n = src.normals;
            Dictionary<Vector3Int, Vector3> sum = new Dictionary<Vector3Int, Vector3>();
            Vector3Int[] keys = new Vector3Int[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                Vector3Int k = new Vector3Int(Mathf.RoundToInt(v[i].x * 200f), Mathf.RoundToInt(v[i].y * 200f), Mathf.RoundToInt(v[i].z * 200f));
                keys[i] = k;
                Vector3 cur;
                sum.TryGetValue(k, out cur);
                sum[k] = cur + (n.Length == v.Length ? n[i] : Vector3.up);
            }
            Vector3[] sn = new Vector3[v.Length];
            for (int i = 0; i < v.Length; i++) sn[i] = sum[keys[i]].normalized;
            o = new Mesh();
            o.name = src.name + "/outline";
            o.indexFormat = src.indexFormat;
            o.vertices = v;
            o.normals = sn;
            o.triangles = src.triangles;
            o.RecalculateBounds();
            _outlineMeshes[src] = o;
            return o;
        }

        public static bool Available { get { return Model("Wall_Plaster_Straight") != null && Mat("MI_Plaster") != null; } }

        /// <summary>零件的合并结果：每种材质一个网格。</summary>
        public sealed class Built
        {
            public readonly List<KeyValuePair<string, Mesh>> Parts = new List<KeyValuePair<string, Mesh>>();
            public readonly List<Vector3> ChimneyTops = new List<Vector3>();
            public Vector3 Size;          // 脚印（x, 高, z）
            public Vector3 ColliderCenter;
        }

        /// <summary>按材质分组收集零件，最后合并。</summary>
        public sealed class Assembly
        {
            private readonly Dictionary<string, List<CombineInstance>> _by = new Dictionary<string, List<CombineInstance>>();
            private readonly List<string> _order = new List<string>();
            public readonly List<Vector3> ChimneyTops = new List<Vector3>();

            /// <summary>放一个模块：本地位置、绕 y 的偏转（度，0 = 外立面朝 +z）、可选缩放。缺模型时返回 false（不编造）。</summary>
            public bool Add(string model, Vector3 pos, float yawDeg, float scale = 1f)
            {
                GameObject g = Model(model);
                if (g == null) return false;
                if (DebugInfo == null && g.GetComponentsInChildren<MeshFilter>(true).Length == 0) DebugInfo = "no MeshFilter in " + model + " children=" + g.transform.childCount + " skinned=" + g.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length;
                return Add(g, Matrix4x4.TRS(pos, Quaternion.Euler(0f, yawDeg, 0f), Vector3.one * scale), null);
            }

            /// <summary>A1：放任意来源的模型（编辑器烘焙生产资产用）；matMap 把原材质名换成生产材质名，返回 null 的子网格丢弃（如 Kenney 桥自带的水面）。</summary>
            public bool Add(GameObject g, Matrix4x4 place, System.Func<string, string> matMap)
            {
                if (g == null) return false;
                foreach (MeshFilter mf in g.GetComponentsInChildren<MeshFilter>(true))
                {
                    MeshRenderer mr = mf.GetComponent<MeshRenderer>();
                    if (mr == null || mf.sharedMesh == null) continue;
                    // FBX 的根节点带 -90° 的轴转换和 100 倍的单位换算，网格本身是厘米、Z 向上；所以要用节点到世界的完整矩阵（资源文件的根在原点）
                    Matrix4x4 own = mf.transform.localToWorldMatrix;
                    if (DebugInfo == null) DebugInfo = g.name + " meshBounds=" + mf.sharedMesh.bounds.size.ToString("0.000") + " ownScale=" + own.lossyScale.ToString("0.000") + " ownEuler=" + own.rotation.eulerAngles.ToString("0") + " worldSize=" + Vector3.Scale(mf.sharedMesh.bounds.size, own.lossyScale).ToString("0.00") + " rootScale=" + g.transform.lossyScale.ToString("0.000") + " childScale=" + mf.transform.lossyScale.ToString("0.000");
                    Material[] mats = mr.sharedMaterials;
                    for (int s = 0; s < mf.sharedMesh.subMeshCount; s++)
                    {
                        string mname = s < mats.Length && mats[s] != null ? mats[s].name : "MI_Plaster";
                        int cut = mname.IndexOf(" (Instance)");
                        if (cut > 0) mname = mname.Substring(0, cut);
                        if (matMap != null) { mname = matMap(mname); if (mname == null) continue; }
                        List<CombineInstance> list;
                        if (!_by.TryGetValue(mname, out list)) { list = new List<CombineInstance>(); _by[mname] = list; _order.Add(mname); }
                        CombineInstance ci = new CombineInstance();
                        ci.mesh = mf.sharedMesh;
                        ci.subMeshIndex = s;
                        ci.transform = place * own;
                        list.Add(ci);
                    }
                }
                return true;
            }

            public Built Build(string name)
            {
                Built b = new Built();
                foreach (string mname in _order)
                {
                    Mesh m = new Mesh();
                    m.name = name + "/" + mname;
                    m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                    m.CombineMeshes(_by[mname].ToArray(), true, true);
                    m.RecalculateBounds();
                    b.Parts.Add(new KeyValuePair<string, Mesh>(mname, m));
                }
                b.ChimneyTops.AddRange(ChimneyTops);
                return b;
            }
        }

        // ---------- 建筑模板 ----------

        public enum WallKind { Plaster, Brick, Grid }

        private static readonly Dictionary<string, Built> _templates = new Dictionary<string, Built>();

        /// <summary>
        /// 一栋长方形建筑：wm × lm 个 2 米模块（wm 在本地 x、lm 在本地 z，脊线沿 z）。
        /// 正面是 +x 一侧的长边：门在中间偏一格，其余是窗；背面窗与实墙交替；山墙（z 两端）实墙，宽度为奇数个模块时中间一扇窗。
        /// </summary>
        public static Built Template(string key, WallKind kind, int wm, int lm, bool chimney, bool shutters)
        {
            Built b;
            if (_templates.TryGetValue(key, out b)) return b;
            Assembly a = new Assembly();
            string straight = kind == WallKind.Brick ? "Wall_UnevenBrick_Straight" : kind == WallKind.Grid ? "Wall_Plaster_WoodGrid" : "Wall_Plaster_Straight_Base";
            string window = kind == WallKind.Brick ? "Wall_UnevenBrick_Window_Wide_Flat" : "Wall_Plaster_Window_Wide_Flat";
            string door = kind == WallKind.Brick ? "Wall_UnevenBrick_Door_Round" : kind == WallKind.Grid ? "Wall_Plaster_Door_Flat" : "Wall_Plaster_Door_Round";
            float hx = wm, hz = lm;   // 半宽、半长（米）
            float yaw = ExteriorYaw;

            // 长边（x = ±hx）：外立面朝 ±x
            for (int side = -1; side <= 1; side += 2)
            {
                float ry = (side > 0 ? 90f : -90f) + yaw;
                for (int i = 0; i < lm; i++)
                {
                    float z = -hz + 1f + 2f * i;
                    string m = straight;
                    bool win = false;
                    if (side > 0) { if (i == lm / 2 - 1 + (lm % 2)) m = door; else { m = window; win = true; } }
                    else if (i % 2 == 1) { m = window; win = true; }
                    a.Add(m, new Vector3(side * hx, 0f, z), ry);
                    if (win)
                    {
                        a.Add("Window_Wide_Flat1", new Vector3(side * hx, 0f, z), ry);
                        if (shutters) a.Add("WindowShutters_Wide_Flat_Open", new Vector3(side * hx, 0f, z), ry);
                    }
                }
            }
            // 山墙（z = ±hz）：外立面朝 ±z
            for (int side = -1; side <= 1; side += 2)
            {
                float ry = (side > 0 ? 0f : 180f) + yaw;
                for (int i = 0; i < wm; i++)
                {
                    float x = -hx + 1f + 2f * i;
                    bool mid = wm % 2 == 1 && i == wm / 2;
                    a.Add(mid ? window : straight, new Vector3(x, 0f, side * hz), ry);
                    if (mid) a.Add("Window_Wide_Flat1", new Vector3(x, 0f, side * hz), ry);
                }
            }
            // 四角木柱
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    a.Add("Corner_ExteriorWide_Wood", new Vector3(sx * hx, 0f, sz * hz), 0f);

            // 屋顶与山墙三角
            string roof = "Roof_RoundTiles_" + (wm * 2) + "x" + (lm * 2);
            if (!a.Add(roof, new Vector3(0f, WallHeight, 0f), 0f)) a.Add("Roof_RoundTiles_6x8", new Vector3(0f, WallHeight, 0f), 0f);
            string gable = "Roof_Front_Brick" + (wm * 2);
            a.Add(gable, new Vector3(0f, WallHeight, hz), 0f);
            a.Add(gable, new Vector3(0f, WallHeight, -hz), 180f);

            // 烟囱：骑在屋顶斜面靠山墙一端
            if (chimney)
            {
                float rise = wm == 2 ? 3.7f : 4.9f;
                Vector3 baseP = new Vector3(hx * 0.45f, WallHeight + rise * 0.45f, hz * 0.45f);
                a.Add("Prop_Chimney", baseP, 0f);
                a.ChimneyTops.Add(baseP + new Vector3(0f, 3.18f, 0f));
            }
            b = a.Build(key);
            b.Size = new Vector3(2f * hx + 2.2f, WallHeight + (wm == 2 ? 3.7f : 4.9f), 2f * hz + 1.8f);
            b.ColliderCenter = new Vector3(0f, b.Size.y / 2f, 0f);
            _templates[key] = b;
            return b;
        }

        /// <summary>道具（栅栏、木箱、板车、石块）：给一栋建筑周围的零件用，调用者自己决定位置。</summary>
        public static readonly string[] Fence = { "Prop_WoodenFence_Single", "Prop_WoodenFence_Extension1", "Prop_WoodenFence_Extension2" };
        public static readonly string[] Stones = { "Prop_Brick1", "Prop_Brick2", "Prop_Brick3", "Prop_Brick4" };
    }
}
