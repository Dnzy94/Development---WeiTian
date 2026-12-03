using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Weitian.Unity.Editor
{
    /// <summary>
    /// A1 生产资产烘焙（Asset Vertical Slice A1）。流程：Raw 副本（Assets/ThirdParty，只读）→ 组合 / 缩放 / 统一材质（本脚本）→ Prefab。
    /// 所有建筑原点在占地中心、地面高度；根节点缩放 1、旋转 0；正面（门）朝本地 +x，屋脊沿 z（与 MegaKit 一致）。
    /// 占地 2×3 建造格 = 本地 x 7 m × z 10.5 m（1 建造格 = 3.5 m，ASSET_PRODUCTION_STANDARD_V1 1.2）；模型全部落在占地之内（不靠屋檐越界）。
    /// 菜单 Weitian/Build Production Assets，或 batchmode -executeMethod Weitian.Unity.Editor.ProductionAssetBuilder.BuildAll。
    /// 结果可重复生成：同名资产覆盖写。
    /// </summary>
    public static class ProductionAssetBuilder
    {
        public const float Lot = 3.5f;
        /// <summary>MegaKit 模块统一缩放：2 m × 3 m 墙段 → 1.7 m × 2.55 m（门洞约 2.1 m），三种住宅共用，保证同一比例。</summary>
        public const float S = 0.85f;
        private const string Art = "Assets/Art/Production";
        private const string MeshDir = Art + "/Meshes";
        private const string MatDir = Art + "/Materials";
        private const string TexDir = Art + "/Textures";
        private const string ProvDir = Art + "/Provenance";
        private const string PrefabB = "Assets/Prefabs/Buildings";
        private const string PrefabR = "Assets/Prefabs/Roads";
        private const string Catalog = "Assets/Resources/ProductionCatalog.asset";
        private const string Third = "Assets/ThirdParty/";
        private const string KNature = "KenneyNatureKit/Source/";
        private const string KSurvival = "KenneySurvivalKit/Source/";
        private const string KTown = "KenneyFantasyTownKit/Source/";

        // ---------- 来源 ----------

        public static GameObject Src(string name)
        {
            if (name.Contains("/")) return AssetDatabase.LoadAssetAtPath<GameObject>(Third + name);
            return MegaKit.Model(name);
        }

        private static string SrcPath(string name)
        {
            if (name.Contains("/")) return Third + name;
            GameObject g = MegaKit.Model(name);
            return g == null ? "?" : AssetDatabase.GetAssetPath(g);
        }

        /// <summary>Kenney 材质名 → 生产材质名（统一到项目的木色 / 石色；Kenney 原本的饱和橙色不进村庄）。</summary>
        private static string KenneyMat(string m)
        {
            switch (m)
            {
                case "woodBark": case "woodDark": return "M_TimberDark";
                case "wood": return "M_Timber";
                case "woodInner": return "M_WoodEnd";
                case "stone": return "M_Stone";
                case "colormap": return "M_KenneyColormap";
                default: return "M_Timber";
            }
        }

        /// <summary>一件生产资产的拼装：MegaKit.Assembly + 记录用到的来源文件（写进来源元数据）。</summary>
        private sealed class Kit
        {
            public readonly MegaKit.Assembly A = new MegaKit.Assembly();
            public readonly SortedSet<string> Sources = new SortedSet<string>();
            public readonly List<string> Notes = new List<string>();
            private readonly List<GameObject> _temp = new List<GameObject>();

            /// <summary>放一个来源模型：位置、偏转（度）、缩放（可非等比）；matMap 为 null 时保留原材质名（MegaKit 的 MI_*）。</summary>
            public void Put(string src, Vector3 pos, float yaw, Vector3 scale, System.Func<string, string> matMap = null)
            {
                GameObject g = Src(src);
                if (g == null) throw new System.Exception("A1: 缺少来源模型 " + src);
                if (matMap == null && src.Contains("/")) matMap = KenneyMat;
                A.Add(g, Matrix4x4.TRS(pos, Quaternion.Euler(0f, yaw, 0f), scale), matMap);
                Sources.Add(SrcPath(src));
            }

            public void Put(string src, Vector3 pos, float yaw, float scale) { Put(src, pos, yaw, Vector3.one * scale); }

            /// <summary>放一个程序生成的网格（屋顶、道路面等）。</summary>
            public void Mesh(Mesh m, string mat, Matrix4x4 place)
            {
                GameObject g = new GameObject("tmp " + mat);
                g.AddComponent<MeshFilter>().sharedMesh = m;
                Material tm = new Material(Shader.Find("Standard")) { name = mat };
                g.AddComponent<MeshRenderer>().sharedMaterial = tm;
                A.Add(g, place, null);
                _temp.Add(g);
            }

            public MegaKit.Built Build(string name)
            {
                MegaKit.Built b = A.Build(name);
                foreach (GameObject g in _temp) Object.DestroyImmediate(g);
                return b;
            }
        }

        // ---------- 程序几何 ----------

        private sealed class Geo
        {
            public readonly List<Vector3> V = new List<Vector3>();
            public readonly List<Vector2> U = new List<Vector2>();
            public readonly List<int> T = new List<int>();
            public float Tile = 2f;

            /// <summary>平面四边形（从正面看顺时针，Unity 正面约定；法线 = Cross(b - a, c - a)），UV 按法线主轴投影（米 / Tile）。</summary>
            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                Vector3 n = Vector3.Cross(b - a, c - a).normalized;
                int i = V.Count;
                foreach (Vector3 p in new[] { a, b, c, d }) { V.Add(p); U.Add(Proj(p, n)); }
                T.Add(i); T.Add(i + 1); T.Add(i + 2);
                T.Add(i); T.Add(i + 2); T.Add(i + 3);
            }

            /// <summary>朝上的面（路面、斜坡）：顶点顺序不论，自动翻成法线向上。</summary>
            public void QuadUp(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                if (Vector3.Cross(b - a, c - a).y >= 0f) Quad(a, b, c, d); else Quad(d, c, b, a);
            }

            public void Tri(Vector3 a, Vector3 b, Vector3 c)
            {
                Vector3 n = Vector3.Cross(b - a, c - a).normalized;
                int i = V.Count;
                foreach (Vector3 p in new[] { a, b, c }) { V.Add(p); U.Add(Proj(p, n)); }
                T.Add(i); T.Add(i + 1); T.Add(i + 2);
            }

            private Vector2 Proj(Vector3 p, Vector3 n)
            {
                float ax = Mathf.Abs(n.x), ay = Mathf.Abs(n.y), az = Mathf.Abs(n.z);
                if (ay >= ax && ay >= az) return new Vector2(p.x, p.z) / Tile;
                if (ax >= az) return new Vector2(p.z, p.y) / Tile;
                return new Vector2(p.x, p.y) / Tile;
            }

            /// <summary>由上表面四点（逆时针俯视）向下挤出 t 的厚板：上、下、四个侧面。</summary>
            public void Slab(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t)
            {
                Vector3 dn = new Vector3(0f, -t, 0f);
                Quad(a, b, c, d);
                Quad(d + dn, c + dn, b + dn, a + dn);
                Vector3[] top = { a, b, c, d };
                for (int k = 0; k < 4; k++)
                {
                    Vector3 p = top[k], q = top[(k + 1) % 4];
                    Quad(q, p, p + dn, q + dn);
                }
            }

            /// <summary>轴对齐长方体（中心、尺寸）。</summary>
            public void Box(Vector3 c, Vector3 s)
            {
                Vector3 h = s * 0.5f;
                Slab(c + new Vector3(-h.x, h.y, -h.z), c + new Vector3(-h.x, h.y, h.z), c + new Vector3(h.x, h.y, h.z), c + new Vector3(h.x, h.y, -h.z), s.y);
            }

            public Mesh ToMesh(string name)
            {
                Mesh m = new Mesh { name = name };
                m.SetVertices(V);
                m.SetUVs(0, U);
                m.SetTriangles(T, 0);
                m.RecalculateNormals();
                m.RecalculateBounds();
                return m;
            }
        }

        /// <summary>
        /// 双坡屋顶（脊线沿 z）：墙半宽 hw、檐口高 h（墙顶）、坡高 rise、出檐 o、两端出山 oz、厚 t、墙半长 hl。
        /// 屋面下皮正好压在墙顶外沿（不悬空、不穿墙）。返回屋面网格；山花三角另由 GableFill 生成。
        /// </summary>
        private static Mesh GableRoof(string name, float hw, float hl, float h, float rise, float o, float oz, float t, float tile)
        {
            Geo g = new Geo { Tile = tile };
            float s = rise / hw;
            float ex = hw + o, ey = h - s * o + t, ry = h + rise + t;   // 上皮：檐口外沿、屋脊
            float z0 = -hl - oz, z1 = hl + oz;
            // +x 坡与 -x 坡（俯视逆时针：檐口 → 屋脊）
            g.Slab(new Vector3(ex, ey, z0), new Vector3(0f, ry, z0), new Vector3(0f, ry, z1), new Vector3(ex, ey, z1), t);
            g.Slab(new Vector3(0f, ry, z0), new Vector3(-ex, ey, z0), new Vector3(-ex, ey, z1), new Vector3(0f, ry, z1), t);
            return g.ToMesh(name);
        }

        /// <summary>山花三角（两端，厚 th），底边在墙顶，顶点在屋面下皮。</summary>
        private static Mesh GableFill(string name, float hw, float hl, float h, float rise, float th)
        {
            Geo g = new Geo { Tile = 2f };
            for (int side = -1; side <= 1; side += 2)
            {
                float zo = side * hl, zi = side * (hl - th);
                Vector3 a = new Vector3(-hw, h, zo), b = new Vector3(hw, h, zo), c = new Vector3(0f, h + rise, zo);
                Vector3 ai = new Vector3(-hw, h, zi), bi = new Vector3(hw, h, zi), ci = new Vector3(0f, h + rise, zi);
                if (side > 0) { g.Tri(a, b, c); g.Tri(bi, ai, ci); } else { g.Tri(b, a, c); g.Tri(ai, bi, ci); }
            }
            return g.ToMesh(name);
        }

        /// <summary>屋脊压条（草顶的草脊 / 木顶的脊木），三角截面沿 z。</summary>
        private static Mesh RidgeCap(string name, float y, float hl, float w, float hgt, float tile)
        {
            Geo g = new Geo { Tile = tile };
            Vector3 l0 = new Vector3(-w, y, -hl), r0 = new Vector3(w, y, -hl), t0 = new Vector3(0f, y + hgt, -hl);
            Vector3 l1 = new Vector3(-w, y, hl), r1 = new Vector3(w, y, hl), t1 = new Vector3(0f, y + hgt, hl);
            g.Quad(r0, t0, t1, r1);
            g.Quad(t0, l0, l1, t1);
            g.Tri(r0, l0, t0);
            g.Tri(l1, r1, t1);
            return g.ToMesh(name);
        }

        // ---------- 墙体（MegaKit 模块，缩放 S） ----------

        /// <summary>
        /// 一圈墙：wm × lm 个模块（宽沿 x，长沿 z），底在 y0，墙段高按 S × yScale。正面 +x 长边：门在中间一格，其余按 frontWindows；背面隔一格一窗；山墙中间一窗（奇数宽）。
        /// </summary>
        private static void Walls(Kit k, int wm, int lm, float y0, float yScale, string straight, string window, string door, string glass, string shutters, bool withDoor, string corner, float cornerScale)
        {
            float mw = 2f * S, hx = wm * S, hz = lm * S;
            Vector3 sc = new Vector3(S, S * yScale, S);
            for (int side = -1; side <= 1; side += 2)
            {
                float ry = side > 0 ? 90f : -90f;
                for (int i = 0; i < lm; i++)
                {
                    float z = -hz + mw * 0.5f + mw * i;
                    bool isDoor = withDoor && side > 0 && i == lm / 2;
                    bool isWin = !isDoor && (side > 0 || i % 2 == 1);
                    k.Put(isDoor ? door : isWin ? window : straight, new Vector3(side * hx, y0, z), ry, sc);
                    if (isWin && glass != null) k.Put(glass, new Vector3(side * hx, y0, z), ry, sc);
                    if (isWin && shutters != null) k.Put(shutters, new Vector3(side * hx, y0, z), ry, sc);
                }
            }
            for (int side = -1; side <= 1; side += 2)
            {
                float ry = side > 0 ? 0f : 180f;
                for (int i = 0; i < wm; i++)
                {
                    float x = -hx + mw * 0.5f + mw * i;
                    bool mid = wm % 2 == 1 && i == wm / 2;
                    k.Put(mid ? window : straight, new Vector3(x, y0, side * hz), ry, sc);
                    if (mid && glass != null) k.Put(glass, new Vector3(x, y0, side * hz), ry, sc);
                }
            }
            if (corner != null)
                for (int sx = -1; sx <= 1; sx += 2)
                    for (int sz = -1; sz <= 1; sz += 2)
                        k.Put(corner, new Vector3(sx * hx, y0, sz * hz), 0f, corner.Contains("/") ? new Vector3(cornerScale, 2.55f * yScale, cornerScale) : sc);
        }

        // ---------- 各资产 ----------

        /// <summary>草棚（b0，T1，2×3）：最小的住宅。半木骨架墙 2 × 3 模块（3.4 × 5.1 m，墙高 2.3 m），程序生成的厚茅草双坡顶 + 草脊。</summary>
        private static Kit Hut()
        {
            Kit k = new Kit();
            const int wm = 2, lm = 3;
            float hw = wm * S, hl = lm * S, h = 2.55f * 0.9f;
            Walls(k, wm, lm, 0f, 0.9f, "Wall_Plaster_WoodGrid", "Wall_Plaster_Window_Wide_Flat", "Wall_Plaster_Door_Flat", "Window_Wide_Flat1", null, true, "Corner_Exterior_Wood", 1f);
            const float rise = 2.3f, o = 0.6f, oz = 0.45f, t = 0.38f;
            k.Mesh(GableRoof("hut roof", hw, hl, h, rise, o, oz, t, 1.6f), "M_Straw", Matrix4x4.identity);
            k.Mesh(GableFill("hut gable", hw, hl, h, rise, 0.12f), "M_PlankWall", Matrix4x4.identity);
            k.Mesh(RidgeCap("hut ridge", h + rise + t - 0.12f, hl + oz, 0.35f, 0.3f, 1.6f), "M_Straw", Matrix4x4.identity);
            // 门边：一小堆柴和木桶（Kenney 原木堆 + Quaternius 道具）
            k.Put(KNature + "log_stack.fbx", new Vector3(hw + 0.55f, 0.05f * 1.6f, -hl + 0.6f), 0f, 1.6f);
            k.Put("Bucket_Wooden_1", new Vector3(hw + 0.5f, 0f, hl - 0.6f), 30f, 1f);
            k.Notes.Add("MegaKit 墙体统一缩放 0.85，墙高再 ×0.9；屋顶为程序生成的厚茅草双坡顶（M_Straw，程序贴图），山花为木板（M_PlankWall）");
            return k;
        }

        /// <summary>木屋（b1，T2，2×3）：半木骨架墙 3 × 5 模块（5.1 × 8.5 m），墙面改木板材质；Kenney 粗木柱做四角；木瓦双坡顶。</summary>
        private static Kit WoodHouse()
        {
            Kit k = new Kit();
            const int wm = 3, lm = 5;
            float hw = wm * S, hl = lm * S, h = 2.55f;
            System.Func<string, string> planks = m => m == "MI_Plaster" ? "M_PlankWall" : m;
            // 墙：MegaKit 半木骨架，抹灰面换成木板（重新材质，几何不变）
            float mw = 2f * S;
            Vector3 sc = Vector3.one * S;
            for (int side = -1; side <= 1; side += 2)
            {
                float ry = side > 0 ? 90f : -90f;
                for (int i = 0; i < lm; i++)
                {
                    float z = -hl + mw * 0.5f + mw * i;
                    bool isDoor = side > 0 && i == lm / 2;
                    bool isWin = !isDoor && (side > 0 ? i % 2 == 1 : i == 1 || i == 3);
                    k.Put(isDoor ? "Wall_Plaster_Door_Round" : isWin ? "Wall_Plaster_Window_Wide_Flat" : "Wall_Plaster_WoodGrid", new Vector3(side * hw, 0f, z), ry, sc, planks);
                    if (isWin) { k.Put("Window_Wide_Flat1", new Vector3(side * hw, 0f, z), ry, sc); k.Put("WindowShutters_Wide_Flat_Open", new Vector3(side * hw, 0f, z), ry, sc); }
                }
            }
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < wm; i++)
                {
                    float x = -hw + mw * 0.5f + mw * i;
                    bool mid = i == wm / 2;
                    k.Put(mid ? "Wall_Plaster_Window_Wide_Flat" : "Wall_Plaster_WoodGrid", new Vector3(x, 0f, side * hl), side > 0 ? 0f : 180f, sc, planks);
                    if (mid) k.Put("Window_Wide_Flat1", new Vector3(x, 0f, side * hl), side > 0 ? 0f : 180f, sc);
                }
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    k.Put(KTown + "pillar-wood.fbx", new Vector3(sx * hw, 0f, sz * hl), 0f, new Vector3(1.9f, h + 0.05f, 1.9f), m => "M_TimberDark");
            const float rise = 2.2f, o = 0.42f, oz = 0.45f, t = 0.22f;
            k.Mesh(GableRoof("wood roof", hw, hl, h, rise, o, oz, t, 1.2f), "M_WoodShingle", Matrix4x4.identity);
            k.Mesh(GableFill("wood gable", hw, hl, h, rise, 0.12f), "M_PlankWall", Matrix4x4.identity);
            k.Mesh(RidgeCap("wood ridge", h + rise + t - 0.08f, hl + oz, 0.22f, 0.16f, 1f), "M_TimberDark", Matrix4x4.identity);
            // 门前台阶：MegaKit 深色木地板一块
            k.Put("Floor_WoodDark", new Vector3(hw + 0.45f, 0.02f, 0f), 0f, new Vector3(0.45f, 1f, 0.9f));
            k.Notes.Add("MegaKit 墙体缩放 0.85，抹灰面重新材质为木板（M_PlankWall）；四角为 Kenney Fantasy Town pillar-wood（缩放为 0.3 × 2.6 m 木柱，材质 M_TimberDark）；屋顶为程序生成的木瓦双坡顶（M_WoodShingle）");
            return k;
        }

        /// <summary>瓦屋（b2，T3，2×3）：两层。底层不规则砖墙、上层抹灰墙带百叶窗，3 × 5 模块（5.1 × 8.5 m），MegaKit 圆筒瓦屋顶 6x10 + 砖山墙 + 烟囱。</summary>
        private static Kit TileHouse()
        {
            Kit k = new Kit();
            const int wm = 3, lm = 5;
            float hw = wm * S, hl = lm * S, storey = 3f * S;
            Walls(k, wm, lm, 0f, 1f, "Wall_UnevenBrick_Straight", "Wall_UnevenBrick_Window_Wide_Flat", "Wall_UnevenBrick_Door_Round", "Window_Wide_Flat1", null, true, null, 1f);
            Walls(k, wm, lm, storey, 1f, "Wall_Plaster_Straight", "Wall_Plaster_Window_Wide_Round", null, "Window_Wide_Round1", "WindowShutters_Wide_Round_Open", false, "Corner_ExteriorWide_Wood", 1f);
            // 楼层线：两层之间一圈木压条
            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i < lm; i++) k.Put("Wall_BottomCover", new Vector3(side * hw, storey, -hl + S + 2f * S * i), side > 0 ? 90f : -90f, Vector3.one * S);
                for (int i = 0; i < wm; i++) k.Put("Wall_BottomCover", new Vector3(-hw + S + 2f * S * i, storey, side * hl), side > 0 ? 0f : 180f, Vector3.one * S);
            }
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    k.Put("Corner_ExteriorWide_Wood", new Vector3(sx * hw, 0f, sz * hl), 0f, Vector3.one * S);
            float top = 2f * storey;
            k.Put("Roof_RoundTiles_6x10", new Vector3(0f, top, 0f), 0f, new Vector3(0.845f, S, S));   // x 再收 0.5%：8.25 m → 6.97 m，不超出 7 m 占地
            k.Put("Roof_Front_Brick6", new Vector3(0f, top, hl), 0f, Vector3.one * S);
            k.Put("Roof_Front_Brick6", new Vector3(0f, top, -hl), 180f, Vector3.one * S);
            float rise = 3.7f * S;   // 与 MegaKit.Template 的 6 m 宽屋顶相同的坡高
            k.Put("Prop_Chimney", new Vector3(-hw * 0.45f, top + rise * 0.45f, hl * 0.5f), 0f, Vector3.one * S);
            k.Put("Floor_UnevenBrick", new Vector3(hw + 0.45f, 0.02f, 0f), 0f, new Vector3(0.45f, 1f, 0.9f));
            k.Notes.Add("全部为 MegaKit 模块（统一缩放 0.85），两层：底层 UnevenBrick、上层 Plaster + 圆窗百叶；屋顶 Roof_RoundTiles_6x10（缩放后 7.0 × 10.1 m，落在 7 × 10.5 m 占地内）；没有重新材质");
            return k;
        }

        /// <summary>柴棚（b5，2×3）：八根 Kenney 粗木柱撑起的敞开木瓦棚，背面（-x）码两层 Kenney 大原木堆，门口有劈柴墩、斧头和柴捆。</summary>
        private static Kit Woodshed()
        {
            Kit k = new Kit();
            const float hx = 2.7f, hz = 4.6f, h = 2.6f;
            foreach (float x in new[] { -hx, hx })
                foreach (float z in new[] { -hz, -hz / 3f, hz / 3f, hz })
                    k.Put(KTown + "pillar-wood.fbx", new Vector3(x, 0f, z), 0f, new Vector3(1.8f, h, 1.8f), m => "M_TimberDark");
            const float rise = 1.5f, o = 0.45f, oz = 0.3f, t = 0.2f;
            k.Mesh(GableRoof("shed roof", hx, hz, h, rise, o, oz, t, 1.2f), "M_WoodShingle", Matrix4x4.identity);
            k.Mesh(RidgeCap("shed ridge", h + rise + t - 0.08f, hz + oz, 0.2f, 0.14f, 1f), "M_TimberDark", Matrix4x4.identity);
            // 横梁（程序生成的木方）
            Geo beams = new Geo { Tile = 1f };
            foreach (float x in new[] { -hx, hx }) beams.Box(new Vector3(x, h - 0.1f, 0f), new Vector3(0.24f, 0.2f, 2f * hz + 0.2f));
            foreach (float z in new[] { -hz, hz }) beams.Box(new Vector3(0f, h - 0.1f, z), new Vector3(2f * hx, 0.2f, 0.22f));
            k.Mesh(beams.ToMesh("shed beams"), "M_TimberDark", Matrix4x4.identity);
            // 原木堆：背面两层，侧面一层
            const float ls = 2.0f;   // log_stackLarge 0.63 × 0.35 × 0.71 → 1.26 × 0.7 × 1.42 m
            for (int i = 0; i < 6; i++)
            {
                float z = -hz + 0.85f + i * 1.45f;
                k.Put(KNature + "log_stackLarge.fbx", new Vector3(-hx + 0.85f, 0.05f * ls, z), 0f, ls);
                k.Put(KNature + "log_stackLarge.fbx", new Vector3(-hx + 0.85f, 0.05f * ls + 0.68f, z + 0.05f), 0f, ls);
            }
            for (int i = 0; i < 2; i++) k.Put(KNature + "log_stack.fbx", new Vector3(-0.5f + i * 1.0f, 0.05f * ls, hz - 0.7f), 90f, ls);
            // 门口：横放的原木、斧头、柴捆
            k.Put(KNature + "log.fbx", new Vector3(hx - 1.0f, 0.05f * 2.4f, 1.6f), 0f, 2.4f);
            k.Put(KSurvival + "tool-axe.fbx", new Vector3(hx - 1.05f, 0.0f, 2.25f), 20f, 3.2f);
            k.Put(KSurvival + "resource-wood.fbx", new Vector3(hx - 0.9f, 0f, -0.8f), 10f, 3.2f);
            k.Put(KSurvival + "resource-wood.fbx", new Vector3(hx - 1.2f, 0f, -1.7f), -25f, 3.2f);
            k.Notes.Add("柱：Kenney Fantasy Town pillar-wood（缩放为 0.29 × 2.6 m，M_TimberDark）；原木堆：Kenney Nature log_stackLarge / log_stack / log（×2.0–2.4，重新材质为项目木色）；斧头、柴捆：Kenney Survival tool-axe / resource-wood（×3.2，色板贴图降饱和）；屋顶与横梁程序生成");
            return k;
        }

        /// <summary>施工阶段 1（地基，2×3 占地通用）：压实土台 + 石砌边框 + 四角定位桩 + 待用的木料。</summary>
        private static Kit Stage1()
        {
            Kit k = new Kit();
            const float hx = 2.7f, hz = 4.4f;
            Geo pad = new Geo { Tile = 4f };
            pad.Box(new Vector3(0f, 0.06f, 0f), new Vector3(2f * hx, 0.12f, 2f * hz));
            k.Mesh(pad.ToMesh("foundation pad"), "M_RoadDirt", Matrix4x4.identity);
            // 石边框：Prop_ExteriorBorder_Straight1（2 × 0.7 m）沿四边拉伸铺满
            for (int side = -1; side <= 1; side += 2)
            {
                k.Put("Prop_ExteriorBorder_Straight1", new Vector3(side * (hx + 0.02f), 0f, 0f), side > 0 ? -90f : 90f, new Vector3(hz, 1f, 0.5f));
                k.Put("Prop_ExteriorBorder_Straight1", new Vector3(0f, 0f, side * (hz + 0.02f)), side > 0 ? 180f : 0f, new Vector3(hx, 1f, 0.5f));
            }
            foreach (float x in new[] { -hx, hx })
                foreach (float z in new[] { -hz, hz })
                    k.Put(KTown + "pillar-wood.fbx", new Vector3(x, 0f, z), 0f, new Vector3(1.4f, 0.9f, 1.4f), m => "M_Timber");
            k.Put(KSurvival + "resource-planks.fbx", new Vector3(hx + 0.22f, 0f, -hz + 1.2f), 0f, 2.6f);
            k.Put(KNature + "log_stack.fbx", new Vector3(hx + 0.35f, 0.08f, hz - 1.2f), 0f, 1.6f);
            k.Notes.Add("土台程序生成（M_RoadDirt）；石边框 MegaKit Prop_ExteriorBorder_Straight1 沿边拉伸；定位桩 Kenney pillar-wood；材料堆 Kenney resource-planks / log_stack");
            return k;
        }

        /// <summary>施工阶段 2（木结构 / 脚手架，2×3 通用）：阶段 1 + 立柱、圈梁、屋脊梁与人字架，正面一段脚手架。</summary>
        private static Kit Stage2()
        {
            Kit k = Stage1();
            k.Notes.Clear();
            const float hx = 2.55f, hz = 4.25f, h = 2.55f, rise = 2.1f;
            for (int i = 0; i <= 5; i++)
                foreach (float x in new[] { -hx, hx })
                    k.Put("Corner_ExteriorWide_Wood", new Vector3(x, 0.12f, -hz + i * (2f * hz / 5f)), 0f, new Vector3(1f, S, 1f));
            for (int i = 1; i <= 2; i++)
                foreach (float z in new[] { -hz, hz })
                    k.Put("Corner_ExteriorWide_Wood", new Vector3(-hx + i * (2f * hx / 3f), 0.12f, z), 0f, new Vector3(1f, S, 1f));
            Geo frame = new Geo { Tile = 1f };
            foreach (float x in new[] { -hx, hx }) frame.Box(new Vector3(x, 0.12f + h, 0f), new Vector3(0.22f, 0.2f, 2f * hz + 0.2f));
            foreach (float z in new[] { -hz, hz }) frame.Box(new Vector3(0f, 0.12f + h, z), new Vector3(2f * hx, 0.2f, 0.22f));
            k.Mesh(frame.ToMesh("frame beams"), "M_Timber", Matrix4x4.identity);
            // 人字架（三对）与屋脊梁
            Geo rafters = new Geo { Tile = 1f };
            float y0 = 0.12f + h + 0.1f, len = Mathf.Sqrt(hx * hx + rise * rise), ang = Mathf.Atan2(rise, hx) * Mathf.Rad2Deg;
            foreach (float z in new[] { -hz, 0f, hz })
                for (int side = -1; side <= 1; side += 2)
                {
                    Geo r = new Geo { Tile = 1f };
                    r.Box(Vector3.zero, new Vector3(len, 0.16f, 0.14f));
                    Matrix4x4 m = Matrix4x4.TRS(new Vector3(side * hx * 0.5f, y0 + rise * 0.5f, z), Quaternion.Euler(0f, 0f, side * -ang), Vector3.one);
                    k.Mesh(r.ToMesh("rafter"), "M_Timber", m);
                }
            k.Put("Roof_Log", new Vector3(0f, y0 + rise - 3.85f * 0.9f - 0.1f, 0f), 0f, new Vector3(0.6f, 0.9f, 2f * hz / 10.7f));
            // 脚手架：正面（+x）两段 Kenney poles（1 × 1 面板）拉到 2.8 m 高
            foreach (float z in new[] { -2.2f, 1.2f })
            {
                k.Put(KTown + "poles.fbx", new Vector3(hx + 0.95f, 0.12f, z), 0f, new Vector3(1.2f, 2.8f, 3.2f), m => "M_Timber");
                k.Put(KTown + "poles-horizontal.fbx", new Vector3(hx + 0.95f, 0.12f, z), 0f, new Vector3(1.2f, 2.8f, 3.2f), m => "M_Timber");
            }
            k.Notes.Add("阶段 1 全部内容 + MegaKit Corner_ExteriorWide_Wood 立柱、Roof_Log 屋脊梁；圈梁与人字架程序生成（M_Timber）；脚手架 Kenney Fantasy Town poles / poles-horizontal（重新材质 M_Timber）");
            return k;
        }

        // ---------- 道路与桥 ----------

        /// <summary>
        /// 道路格（1 × 1 建造格 = 3.5 m）：中心方块 + 通向相连方向的路段，宽 2.6 m，路面高 0.05 m，外露边做 0.25 m 斜坡收到地面。
        /// arms：位 1 = 本地 -z（北），2 = +x（东），4 = +z（南），8 = -x（西），与 Core RoadMask 同义。
        /// </summary>
        private static Mesh RoadTile(string name, int arms)
        {
            Geo g = new Geo { Tile = 3.5f };
            const float half = Lot * 0.5f, w = 1.3f, y = 0.05f, sk = 0.25f;
            Vector3[] dir = { new Vector3(0, 0, -1), new Vector3(1, 0, 0), new Vector3(0, 0, 1), new Vector3(-1, 0, 0) };
            // 中心方块
            g.QuadUp(new Vector3(-w, y, -w), new Vector3(-w, y, w), new Vector3(w, y, w), new Vector3(w, y, -w));
            for (int d = 0; d < 4; d++)
            {
                Vector3 f = dir[d], r = new Vector3(-f.z, 0, f.x);   // r：从 f 方向看的右手（俯视逆时针排序用）
                bool on = (arms & (1 << d)) != 0;
                if (on)
                {
                    // 路段：从中心方块边到地块边
                    Vector3 a = f * w - r * w, b = f * half - r * w, c = f * half + r * w, e = f * w + r * w;
                    g.QuadUp(Up(a, y), Up(b, y), Up(c, y), Up(e, y));
                    // 路段两侧斜坡
                    Skirt(g, Up(f * w + r * w, y), Up(f * half + r * w, y), r, sk, y);
                    Skirt(g, Up(f * half - r * w, y), Up(f * w - r * w, y), -r, sk, y);
                }
                else
                {
                    // 中心方块这一边的斜坡（两端延伸到相邻斜坡，免得转角缺口）
                    bool leftOn = (arms & (1 << ((d + 3) % 4))) != 0, rightOn = (arms & (1 << ((d + 1) % 4))) != 0;
                    Vector3 p = f * w - r * w, q = f * w + r * w;
                    Skirt(g, Up(q, y), Up(p, y), f, sk, y, rightOn ? 0f : sk, leftOn ? 0f : sk);
                }
            }
            return g.ToMesh(name);
        }

        private static Vector3 Up(Vector3 p, float y) { return new Vector3(p.x, y, p.z); }

        /// <summary>从路面边 p→q（俯视时外侧在左手 out 方向）向外下斜到地面的一条斜坡。extP / extQ：两端沿边方向的延伸（补转角）。</summary>
        private static void Skirt(Geo g, Vector3 p, Vector3 q, Vector3 outward, float sk, float y, float extP = 0f, float extQ = 0f)
        {
            Vector3 along = (q - p).normalized;
            Vector3 p2 = p + outward * sk - along * extP, q2 = q + outward * sk + along * extQ;
            p2.y = 0f; q2.y = 0f;
            g.QuadUp(p, p2, q2, q);
        }

        private static Kit Road(int arms, string name)
        {
            Kit k = new Kit();
            k.Mesh(RoadTile(name, arms), "M_RoadDirt", Matrix4x4.identity);
            k.Notes.Add("程序生成的路面网格（1 × 1 建造格），材质 M_RoadDirt = 项目内 Poly Haven dirt_aerial_02（已核实 CC0）；四邻形状由 Core RoadShape / RoadMask 决定，Prefab 只负责外观");
            return k;
        }

        /// <summary>桥格（1 × 1）：Kenney Nature 木桥件，水平拉到 3.5 m，竖向 ×1.6（桥面约 0.4 m 高于地面）。kind：single / end / mid。桥沿本地 z 方向通行。</summary>
        private static Kit Bridge(string kind)
        {
            Kit k = new Kit();
            string src = (kind == "mid" ? "bridge_center_wood" : kind == "end" ? "bridge_side_wood" : "bridge_wood") + ".fbx";
            float yaw = BridgeYaw + (kind == "end" ? EndYaw : 0f);
            float span = kind == "mid" ? 1.0f : 1.04f;   // 桥身件 1.0 单位、整桥与桥头件 1.04（含柱）
            k.Put(KNature + src, new Vector3(0f, 0.05f * 1.6f, 0f), yaw, new Vector3(Lot / span, 1.6f, Lot / span));
            k.Notes.Add("Kenney Nature " + src + "：水平缩放到 3.5 m 一格、竖向 ×1.6，重新材质为项目木色（M_Timber / M_TimberDark / M_Stone）");
            return k;
        }

        /// <summary>Kenney 桥件栏杆方向的修正（度）：使桥面沿本地 z 通行。截图核对后确定。</summary>
        private const float BridgeYaw = 0f;
        /// <summary>桥头件（bridge_side）：带桥头柱的一端朝本地 -z（岸侧）。</summary>
        private const float EndYaw = 0f;

        // ---------- 材质与贴图 ----------

        private static Texture2D GenTexture(string name, int size, System.Func<int, int, Color> px)
        {
            string path = TexDir + "/" + name + ".png";
            Texture2D t = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++) t.SetPixel(x, y, px(x, y));
            t.Apply();
            File.WriteAllBytes(path, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path);
            TextureImporter ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = true;   // BaseColor → sRGB
            ti.mipmapEnabled = true;
            ti.wrapMode = TextureWrapMode.Repeat;
            ti.maxTextureSize = 512;
            ti.anisoLevel = 4;
            ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static float H(int a, int b) { uint h = (uint)(a * 374761393 + b * 668265263); h = (h ^ (h >> 13)) * 1274126177u; return ((h ^ (h >> 16)) & 0xffff) / 65535f; }

        private static void MakeTextures()
        {
            Directory.CreateDirectory(TexDir);
            // 茅草：纤维沿 u（屋面上顺坡而下），按层（v 方向每 32 px）错开，暖黄偏灰
            GenTexture("T_Straw_BC", 256, (x, y) =>
            {
                int layer = y / 32;
                float fiber = H(y * 7 + layer, (x + layer * 37) / 9);
                float band = 1f - 0.22f * Mathf.Clamp01((y % 32) / 31f);
                float v = (0.78f + 0.22f * fiber) * band;
                return new Color(0.72f * v, 0.58f * v, 0.33f * v, 1f);
            });
            // 木瓦：沿 u 每 40 px 一排（与屋脊平行），排内按 v 每 28–40 px 一片，片缝与下缘加深
            GenTexture("T_WoodShingle_BC", 256, (x, y) =>
            {
                int row = x / 32;
                int off = row % 2 == 0 ? 0 : 16;
                int col = (y + off) / 32;
                float tone = 0.8f + 0.25f * H(row, col);
                float edge = (x % 32) > 27 ? 0.55f : 1f;
                float seam = ((y + off) % 32) < 2 ? 0.6f : 1f;
                float grain = 0.93f + 0.07f * H(x / 3, y);
                float v = tone * edge * seam * grain;
                return new Color(0.42f * v, 0.30f * v, 0.20f * v, 1f);
            });
            // 木板墙：沿 u 每 32 px 一块竖板，板缝深色
            GenTexture("T_PlankWall_BC", 256, (x, y) =>
            {
                int board = x / 32;
                float tone = 0.82f + 0.2f * H(board, 7);
                float seam = (x % 32) < 2 ? 0.55f : 1f;
                float grain = 0.92f + 0.08f * H(x / 2 + board * 11, y / 6);
                float v = tone * seam * grain;
                return new Color(0.55f * v, 0.40f * v, 0.26f * v, 1f);
            });
        }

        private static Material Mat(string name, Color color, Texture tex, float gloss)
        {
            string path = MatDir + "/" + name + ".mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool created = m == null;
            if (created) m = new Material(Shader.Find("Standard"));
            m.shader = Shader.Find("Standard");
            m.color = color;
            m.mainTexture = tex;
            m.SetFloat("_Glossiness", gloss);   // 与 MegaKit MI_* 一致：0.10–0.18
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_SpecularHighlights", 1f);
            m.enableInstancing = true;
            if (created) AssetDatabase.CreateAsset(m, path); else EditorUtility.SetDirty(m);
            return m;
        }

        private static readonly Dictionary<string, Material> _mats = new Dictionary<string, Material>();

        private static void MakeMaterials()
        {
            Directory.CreateDirectory(MatDir);
            Texture2D straw = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/T_Straw_BC.png");
            Texture2D shingle = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/T_WoodShingle_BC.png");
            Texture2D plank = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/T_PlankWall_BC.png");
            Texture2D dirt = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ThirdParty/PolyHaven/Resources/Ground/dirt_aerial_02_diff_2k.jpg");
            Texture2D cmap = AssetDatabase.LoadAssetAtPath<Texture2D>(Third + KSurvival + "Textures/colormap.png");
            _mats["M_Straw"] = Mat("M_Straw", Color.white, straw, 0.08f);
            _mats["M_WoodShingle"] = Mat("M_WoodShingle", Color.white, shingle, 0.12f);
            _mats["M_PlankWall"] = Mat("M_PlankWall", Color.white, plank, 0.12f);
            // Kenney 平涂色 → 项目木色（取 MegaKit WoodTrim 的色调）
            _mats["M_Timber"] = Mat("M_Timber", new Color(0.55f, 0.40f, 0.27f), null, 0.12f);
            _mats["M_TimberDark"] = Mat("M_TimberDark", new Color(0.34f, 0.24f, 0.16f), null, 0.12f);
            _mats["M_WoodEnd"] = Mat("M_WoodEnd", new Color(0.76f, 0.62f, 0.44f), null, 0.10f);
            _mats["M_Stone"] = Mat("M_Stone", new Color(0.52f, 0.50f, 0.47f), null, 0.10f);
            _mats["M_KenneyColormap"] = Mat("M_KenneyColormap", new Color(0.82f, 0.78f, 0.72f), cmap, 0.10f);
            _mats["M_RoadDirt"] = Mat("M_RoadDirt", new Color(0.86f, 0.80f, 0.70f), dirt, 0.05f);
            AssetDatabase.SaveAssets();
        }

        private static Material Resolve(string name)
        {
            Material m;
            if (_mats.TryGetValue(name, out m)) return m;
            m = AssetDatabase.LoadAssetAtPath<Material>("Assets/ThirdParty/QuaterniusMedievalVillage/Resources/MedievalMats/" + name + ".mat");
            if (m == null)
            {
                // Quaternius Props 的 MI_Trim_*：运行时由 MegaKit.PropsMat 生成；生产资产需要实体材质 → 在 Art 目录生成同名 Standard 材质
                string tex = name.StartsWith("MI_Trim_Furniture") ? "Furniture" : name.StartsWith("MI_Trim_Metal") ? "Metal" : name.StartsWith("MI_Trim_Cloth") ? "Cloth" : name.StartsWith("MI_Trim_Props") ? "Props" : null;
                Texture2D t = tex == null ? null : AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ThirdParty/QuaterniusProps/Resources/PropsTex/T_Trim_" + tex + "_BaseColor.png");
                m = Mat(name, Color.white, t, 0.12f);
            }
            _mats[name] = m;
            return m;
        }

        // ---------- Prefab ----------

        private sealed class Made
        {
            public string Key, Asset, PrefabPath;
            public Vector3 Size, Min;
            public int Tris;
        }

        private static readonly List<Made> _made = new List<Made>();

        private static GameObject Save(Kit k, string asset, string key, string dir, Vector2 footprint, bool collider, string category)
        {
            MegaKit.Built b = k.Build(asset);
            GameObject root = new GameObject(asset);
            Bounds all = new Bounds(); bool any = false;
            int tris = 0;
            foreach (KeyValuePair<string, Mesh> part in b.Parts)
            {
                Mesh mesh = part.Value;
                mesh.name = asset + "_" + part.Key;
                mesh.RecalculateBounds();
                string mp = MeshDir + "/" + mesh.name + ".asset";
                AssetDatabase.DeleteAsset(mp);
                AssetDatabase.CreateAsset(mesh, mp);
                GameObject child = new GameObject(part.Key);
                child.transform.SetParent(root.transform, false);
                child.AddComponent<MeshFilter>().sharedMesh = mesh;
                MeshRenderer mr = child.AddComponent<MeshRenderer>();
                mr.sharedMaterial = Resolve(part.Key);
                if (!any) { all = mesh.bounds; any = true; } else all.Encapsulate(mesh.bounds);
                tris += mesh.triangles.Length / 3;
            }
            if (collider)
            {
                // 点选用的简单盒子：水平 = 逻辑占地，高 = 模型高（第 6 节；不用 MeshCollider）
                BoxCollider bc = root.AddComponent<BoxCollider>();
                bc.size = new Vector3(footprint.x, all.max.y, footprint.y);
                bc.center = new Vector3(0f, all.max.y * 0.5f, 0f);
            }
            string path = dir + "/" + asset + ".prefab";
            PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            _made.Add(new Made { Key = key, Asset = asset, PrefabPath = path, Size = all.size, Min = all.min, Tris = tris });
            WriteProvenance(asset, category, k, all, footprint, tris, path);
            return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }

        private static string Esc(string s) { return s.Replace("\\", "\\\\").Replace("\"", "\\\""); }

        /// <summary>来源元数据（ASSET_PRODUCTION_STANDARD_V1 1.8 的必填字段）：每个生产资产一个 JSON。</summary>
        private static void WriteProvenance(string asset, string category, Kit k, Bounds b, Vector2 fp, int tris, string prefab)
        {
            Directory.CreateDirectory(ProvDir);
            StringBuilder s = new StringBuilder();
            s.Append("{\n  \"asset\": \"").Append(asset).Append("\",\n  \"category\": \"").Append(category).Append("\",\n  \"prefab\": \"").Append(prefab).Append("\",\n");
            s.Append("  \"footprint_m\": [").Append(fp.x.ToString("0.0#")).Append(", ").Append(fp.y.ToString("0.0#")).Append("],\n");
            s.Append("  \"bounds_m\": { \"min\": [").Append(b.min.x.ToString("0.00")).Append(", ").Append(b.min.y.ToString("0.00")).Append(", ").Append(b.min.z.ToString("0.00"))
             .Append("], \"max\": [").Append(b.max.x.ToString("0.00")).Append(", ").Append(b.max.y.ToString("0.00")).Append(", ").Append(b.max.z.ToString("0.00")).Append("] },\n");
            s.Append("  \"triangles\": ").Append(tris).Append(",\n  \"derived_from\": [\n");
            int i = 0;
            foreach (string src in k.Sources)
            {
                string lib = src.Contains("Kenney") ? "Kenney" : src.Contains("QuaterniusProps") ? "Quaternius Fantasy Props MegaKit" : "Quaternius Medieval Village MegaKit";
                string author = src.Contains("Kenney") ? "Kenney (www.kenney.nl)" : "Quaternius";
                string url = src.Contains("KenneyNature") ? "https://kenney.nl/assets/nature-kit" : src.Contains("KenneySurvival") ? "https://kenney.nl/assets/survival-kit"
                    : src.Contains("KenneyFantasyTown") ? "https://kenney.nl/assets/fantasy-town-kit" : src.Contains("QuaterniusProps") ? "https://quaternius.com/packs/fantasypropsmegakit.html" : "https://quaternius.itch.io/medieval-village-megakit";
                string lic = src.Contains("KenneyNature") ? "Assets/ThirdParty/KenneyNatureKit/License.txt" : src.Contains("KenneySurvival") ? "Assets/ThirdParty/KenneySurvivalKit/License.txt"
                    : src.Contains("KenneyFantasyTown") ? "Assets/ThirdParty/KenneyFantasyTownKit/License.txt" : src.Contains("QuaterniusProps") ? "Assets/ThirdParty/QuaterniusProps/License_Standard.txt" : "Assets/ThirdParty/QuaterniusMedievalVillage/License_Standard.txt";
                string acquired = src.Contains("Kenney") ? "2026-12-03 (copied from D:/GameDev/3D-Asset-Library/Kenney)" : "2026-11-30";
                s.Append("    { \"source\": \"").Append(lib).Append("\", \"original_name\": \"").Append(Path.GetFileName(src)).Append("\", \"path\": \"").Append(Esc(src))
                 .Append("\", \"author\": \"").Append(author).Append("\", \"url\": \"").Append(url).Append("\", \"license\": \"CC0-1.0\", \"license_evidence\": \"").Append(lic)
                 .Append("\", \"acquired_date\": \"").Append(acquired).Append("\" }").Append(++i < k.Sources.Count ? ",\n" : "\n");
            }
            s.Append("  ],\n  \"procedural\": \"Meshes generated by Assets/Scripts/Editor/ProductionAssetBuilder.cs (original work, no external source)\",\n");
            s.Append("  \"processing_notes\": \"").Append(Esc(string.Join("; ", k.Notes))).Append("\",\n");
            s.Append("  \"processor\": \"Claude Code + Unity 6000.6.11f1 editor script (no Blender)\",\n  \"processing_date\": \"2026-12-03\"\n}\n");
            File.WriteAllText(ProvDir + "/" + asset + ".json", s.ToString());
        }

        // ---------- 入口 ----------

        [MenuItem("Weitian/Build Production Assets")]
        public static void BuildAll()
        {
            _made.Clear();
            _mats.Clear();
            foreach (string d in new[] { MeshDir, MatDir, TexDir, ProvDir, PrefabB, PrefabB + "/Construction", PrefabR }) Directory.CreateDirectory(d);
            AssetDatabase.Refresh();
            ImportKenney();
            MakeTextures();
            MakeMaterials();
            Vector2 fp23 = new Vector2(2 * Lot, 3 * Lot);
            Vector2 fp11 = new Vector2(Lot, Lot);
            ProductionCatalog cat = AssetDatabase.LoadAssetAtPath<ProductionCatalog>(Catalog);
            if (cat == null) { cat = ScriptableObject.CreateInstance<ProductionCatalog>(); AssetDatabase.CreateAsset(cat, Catalog); }
            cat.entries.Clear();
            System.Action<string, GameObject> add = (key, go) => cat.entries.Add(new ProductionCatalog.Entry { key = key, prefab = go });
            add("hut", Save(Hut(), "BLD_Hut_T1_2x3", "hut", PrefabB, fp23, true, "building"));
            add("wood_house", Save(WoodHouse(), "BLD_WoodHouse_T2_2x3", "wood_house", PrefabB, fp23, true, "building"));
            add("tile_house", Save(TileHouse(), "BLD_TileHouse_T3_2x3", "tile_house", PrefabB, fp23, true, "building"));
            add("woodshed", Save(Woodshed(), "BLD_Woodshed_T1_2x3", "woodshed", PrefabB, fp23, true, "building"));
            add("stage1_2x3", Save(Stage1(), "BLD_Construction_Stage1_2x3", "stage1_2x3", PrefabB + "/Construction", fp23, false, "construction"));
            add("stage2_2x3", Save(Stage2(), "BLD_Construction_Stage2_2x3", "stage2_2x3", PrefabB + "/Construction", fp23, false, "construction"));
            add("road_single", Save(Road(0, "RD_Dirt_Single"), "RD_Dirt_Single", "road_single", PrefabR, fp11, false, "road"));
            add("road_end", Save(Road(1, "RD_Dirt_End"), "RD_Dirt_End", "road_end", PrefabR, fp11, false, "road"));
            add("road_straight", Save(Road(5, "RD_Dirt_Straight"), "RD_Dirt_Straight", "road_straight", PrefabR, fp11, false, "road"));
            add("road_corner", Save(Road(3, "RD_Dirt_Corner"), "RD_Dirt_Corner", "road_corner", PrefabR, fp11, false, "road"));
            add("road_t", Save(Road(7, "RD_Dirt_T"), "RD_Dirt_T", "road_t", PrefabR, fp11, false, "road"));
            add("road_cross", Save(Road(15, "RD_Dirt_Cross"), "RD_Dirt_Cross", "road_cross", PrefabR, fp11, false, "road"));
            add("bridge_single", Save(Bridge("single"), "RD_Wood_Bridge_Single", "bridge_single", PrefabR, fp11, false, "bridge"));
            add("bridge_end", Save(Bridge("end"), "RD_Wood_Bridge_End", "bridge_end", PrefabR, fp11, false, "bridge"));
            add("bridge_mid", Save(Bridge("mid"), "RD_Wood_Bridge_Mid", "bridge_mid", PrefabR, fp11, false, "bridge"));
            EditorUtility.SetDirty(cat);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            StringBuilder r = new StringBuilder();
            foreach (Made m in _made)
                r.Append(m.Asset).Append(" size ").Append(m.Size.x.ToString("0.00")).Append(" x ").Append(m.Size.z.ToString("0.00")).Append(" m, height ").Append(m.Size.y.ToString("0.00"))
                 .Append(" m, min y ").Append(m.Min.y.ToString("0.000")).Append(", min x ").Append(m.Min.x.ToString("0.00")).Append(", min z ").Append(m.Min.z.ToString("0.00")).Append(", tris ").Append(m.Tris).Append('\n');
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/a1-build-assets.txt", r.ToString());
            Debug.Log("A1 production assets\n" + r);
        }

        /// <summary>Kenney 副本的导入设置：Read/Write 开（合并网格要读顶点）、不导入相机灯光动画；色板贴图点采样（色块不糊）。</summary>
        private static void ImportKenney()
        {
            foreach (string kit in new[] { "KenneyNatureKit", "KenneySurvivalKit", "KenneyFantasyTownKit" })
                foreach (string guid in AssetDatabase.FindAssets("", new[] { "Assets/ThirdParty/" + kit }))
                {
                    string p = AssetDatabase.GUIDToAssetPath(guid);
                    AssetImporter ai = AssetImporter.GetAtPath(p);
                    ModelImporter mi = ai as ModelImporter;
                    if (mi != null && (!mi.isReadable || mi.importCameras || mi.importLights || mi.importAnimation))
                    {
                        mi.isReadable = true; mi.importCameras = false; mi.importLights = false; mi.importAnimation = false;
                        mi.SaveAndReimport();
                    }
                    TextureImporter ti = ai as TextureImporter;
                    if (ti != null && ti.filterMode != FilterMode.Point)
                    {
                        ti.filterMode = FilterMode.Point; ti.sRGBTexture = true; ti.mipmapEnabled = false;
                        ti.SaveAndReimport();
                    }
                }
        }

        /// <summary>只读测量：候选模型的包围盒与材质名。</summary>
        public static void Measure()
        {
            string[] names = { "Roof_Log", "Roof_RoundTiles_6x10", "Wall_Plaster_WoodGrid", KNature + "bridge_wood.fbx", KNature + "bridge_side_wood.fbx", KNature + "bridge_center_wood.fbx" };
            StringBuilder sb = new StringBuilder();
            foreach (string n in names)
            {
                GameObject g = Src(n);
                if (g == null) { sb.AppendLine("MISSING " + n); continue; }
                MegaKit.Assembly a = new MegaKit.Assembly();
                HashSet<string> mats = new HashSet<string>();
                a.Add(g, Matrix4x4.identity, m => { mats.Add(m); return m; });
                foreach (KeyValuePair<string, Mesh> p in a.Build(n).Parts)
                    sb.AppendLine(n + " [" + p.Key + "] min=" + p.Value.bounds.min.ToString("0.00") + " max=" + p.Value.bounds.max.ToString("0.00"));
            }
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/a1-measure.txt", sb.ToString());
        }
    }
}
