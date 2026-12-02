using System.Collections.Generic;
using UnityEngine;

namespace Weitian.Unity
{
    /// <summary>
    /// 016 阶段 4：居民人物模型。Quaternius Ultimate Modular Men（CC0，2022-02）里的 Farmer 与 Worker 两个角色（其余是现代服装，不用），
    /// 放在 ThirdParty/QuaterniusCharacters/Resources/Characters，Legacy 动画（Walk / Idle / Interact）。
    /// - 选哪个角色：按居民编号确定（约 60% 农夫、40% 工匠），不进存档；
    /// - 衣服颜色：按户（ResidentRenderer.Clothes），用 MaterialPropertyBlock 换掉模型里的上衣 / 背心色，皮肤、头发、鞋不变；
    /// - 远景：每种角色在待机姿势烘焙一次静态网格，相机高过远景放大阈值时用它替换蒙皮模型（不蒙皮、不播动画），省 CPU / GPU；
    /// - 大小：实例化时量一次模型的实际高度，缩放到 ResidentRenderer.BaseHeight（之后由 ResidentRenderer 统一放大 BodyScale 与远景倍数）。
    /// 模型缺失时回退到程序生成的简单人形（头、身体、双臂、双腿，衣服按户上色），不再是胶囊。只用于显示。
    /// </summary>
    public static class ResidentModels
    {
        public enum Kind { Farmer, Worker }

        /// <summary>模型正面相对本地 +z 的偏转（度）。</summary>
        public const float ModelYaw = 0f;

        public static string Walk, Idle, Work;

        private static readonly Dictionary<Kind, GameObject> _prefabs = new Dictionary<Kind, GameObject>();
        private static readonly Dictionary<Kind, float> _scale = new Dictionary<Kind, float>();
        private static readonly Dictionary<Kind, float> _footY = new Dictionary<Kind, float>();
        /// <summary>远景用的静态网格（待机姿势烘焙一次，按蒙皮网格顺序；模型本地坐标、未缩放）。</summary>
        private static readonly Dictionary<Kind, Mesh[]> _static = new Dictionary<Kind, Mesh[]>();
        /// <summary>每种角色合并后的蒙皮网格与材质（各部件共用同一副骨骼时合成一个，减少蒙皮与绘制次数；不能合并时为空）。</summary>
        private static readonly Dictionary<Kind, Mesh> _merged = new Dictionary<Kind, Mesh>();
        private static readonly Dictionary<Kind, Material[]> _mergedMats = new Dictionary<Kind, Material[]>();
        private static readonly Dictionary<Kind, Bounds> _mergedBounds = new Dictionary<Kind, Bounds>();

        /// <summary>每种角色要换成"户色"的材质名（主色 / 第二色）。</summary>
        private static readonly string[] FarmerMain = { "LightBlue" }, FarmerTrim = { "Red" };
        private static readonly string[] WorkerMain = { "Worker_Yellow" }, WorkerTrim = { "Worker_Vest" };

        public static Kind Pick(int residentId)
        {
            unchecked
            {
                uint h = (uint)residentId * 2654435761u;
                h ^= h >> 13; h *= 0x5bd1e995u; h ^= h >> 15;
                return (h % 100u) < 60u ? Kind.Farmer : Kind.Worker;
            }
        }

        public static bool Available { get { return Prefab(Kind.Farmer) != null; } }

        private static GameObject Prefab(Kind k)
        {
            GameObject g;
            if (_prefabs.TryGetValue(k, out g)) return g;
            g = Resources.Load<GameObject>("Characters/" + k);
            _prefabs[k] = g;
            return g;
        }

        /// <summary>实例化一个角色（脚底在父节点原点、高度 = BaseHeight、面朝本地 +z），衣服换成户色。缺模型时返回 null。</summary>
        public static GameObject Instantiate(Kind k, Transform parent, Color main, Color trim, float phase)
        {
            GameObject prefab = Prefab(k);
            if (prefab == null) return null;
            GameObject holder = new GameObject(k.ToString());
            holder.transform.SetParent(parent, false);
            GameObject g = Object.Instantiate(prefab, holder.transform, false);
            g.name = "Model";
            foreach (Collider c in g.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            float scale, foot;
            Animation anim = g.GetComponent<Animation>();
            if (anim == null) anim = g.GetComponentInChildren<Animation>();
            if (anim != null) ClipNames(anim);
            MergeParts(k, g);
            foreach (Renderer r in g.GetComponentsInChildren<Renderer>(true))
            {
                Material[] ms = r.sharedMaterials;
                for (int i = 0; i < ms.Length; i++) ms[i] = Corrected(ms[i]);
                r.sharedMaterials = ms;
            }
            if (!_scale.TryGetValue(k, out scale))
            {
                SampleIdle(anim);
                Measure(g, out scale, out foot);
                _scale[k] = scale;
                _footY[k] = foot;
                _static[k] = BakeStatic(g);
            }
            foot = _footY[k];
            g.transform.localScale = g.transform.localScale * scale;
            g.transform.localPosition = new Vector3(0f, -foot * scale, 0f);
            AnimationHolder ah = holder.AddComponent<AnimationHolder>();
            ah.Skinned = g;

            if (anim != null)
            {
                // Animation 必须挂在 holder 上才能被 ResidentRenderer 找到：holder 上放一个转发引用
                foreach (AnimationState st in anim) { st.wrapMode = WrapMode.Loop; }
                anim.cullingType = AnimationCullingType.BasedOnRenderers;
                if (Idle != null) { anim.Play(Idle); AnimationState s0 = anim[Idle]; if (s0 != null) s0.normalizedTime = Mathf.Repeat(phase, 1f); }   // 每人动作相位不同，不同步
                ah.Anim = anim;
            }

            string[] mains = k == Kind.Farmer ? FarmerMain : WorkerMain;
            string[] trims = k == Kind.Farmer ? FarmerTrim : WorkerTrim;
            // 远景静态替身：与蒙皮模型同样的位置、缩放、材质与户色，默认隐藏（ResidentRenderer 按相机高度切换）
            Mesh[] sm = _static[k];
            SkinnedMeshRenderer[] smrs = g.GetComponentsInChildren<SkinnedMeshRenderer>();
            if (sm != null && sm.Length == smrs.Length)
            {
                GameObject st = new GameObject("Static");
                st.transform.SetParent(holder.transform, false);
                st.transform.localScale = Vector3.one * scale;
                st.transform.localPosition = new Vector3(0f, -foot * scale, 0f);
                for (int i = 0; i < sm.Length; i++)
                {
                    GameObject part = new GameObject(smrs[i].name);
                    part.transform.SetParent(st.transform, false);
                    part.AddComponent<MeshFilter>().sharedMesh = sm[i];
                    part.AddComponent<MeshRenderer>().sharedMaterials = smrs[i].sharedMaterials;
                }
                st.SetActive(false);
                ah.Static = st;
            }

            MaterialPropertyBlock mpb = new MaterialPropertyBlock();
            foreach (Renderer r in holder.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                if (r is SkinnedMeshRenderer) { ((SkinnedMeshRenderer)r).updateWhenOffscreen = false; ((SkinnedMeshRenderer)r).quality = SkinQuality.Bone2; }
                Material[] ms = r.sharedMaterials;
                for (int i = 0; i < ms.Length; i++)
                {
                    if (ms[i] == null) continue;
                    string n = ms[i].name.Replace(" (Instance)", "");
                    Color? c = Has(mains, n) ? main : Has(trims, n) ? trim : (Color?)null;
                    if (c == null) continue;
                    mpb.Clear();
                    mpb.SetColor("_Color", c.Value);
                    r.SetPropertyBlock(mpb, i);
                }
            }
            return holder;
        }

        private static readonly Dictionary<Material, Material> _corrected = new Dictionary<Material, Material>();

        /// <summary>
        /// 016 阶段 4.1：FBX 里的材质颜色是 Blender 的线性空间数值，本项目是 Gamma 颜色空间，原样用会整体发暗发闷（皮肤、帽子、鞋都像蒙了一层灰）。
        /// 这里每个材质复制一次，颜色换算到 Gamma 空间，并压低高光（布料、皮肤不该反光）。名字保持不变（户色替换按材质名）。
        /// </summary>
        private static Material Corrected(Material m)
        {
            if (m == null) return null;
            Material c;
            if (_corrected.TryGetValue(m, out c)) return c;
            if (_corrected.ContainsValue(m)) return m;
            c = new Material(m);
            c.name = m.name;
            if (c.HasProperty("_Color")) c.color = m.color.gamma;
            if (c.HasProperty("_Glossiness")) c.SetFloat("_Glossiness", 0.08f);
            if (c.HasProperty("_Metallic")) c.SetFloat("_Metallic", 0f);
            _corrected[m] = c;
            return c;
        }

        private static bool Has(string[] names, string n)
        {
            foreach (string s in names) if (n == s || n.StartsWith(s + ".")) return true;
            return false;
        }

        private static void ClipNames(Animation anim)
        {
            if (Walk != null) return;
            foreach (AnimationState st in anim)
            {
                string n = st.name;
                if (n.EndsWith("|Walk") || n == "Walk") Walk = n;
                else if (n.EndsWith("|Idle") || n == "Idle") Idle = n;
                else if (n.EndsWith("|Interact") || n == "Interact") Work = n;
            }
            if (Work == null) Work = Idle;
        }

        /// <summary>
        /// 把模型的几个蒙皮部件（身体、头、腿、脚）合并成一个蒙皮网格：它们共用同一副骨骼、同一个网格空间，合并后每人只蒙皮、绘制一次。
        /// 第一次按角色计算并缓存；部件骨骼不一致或网格不可读时不合并（保持原样）。
        /// </summary>
        private static void MergeParts(Kind k, GameObject g)
        {
            SkinnedMeshRenderer[] smrs = g.GetComponentsInChildren<SkinnedMeshRenderer>();
            if (smrs.Length < 2) return;
            Mesh merged;
            if (!_merged.TryGetValue(k, out merged))
            {
                merged = BuildMerged(smrs, out Material[] mats, out Bounds bounds);
                _merged[k] = merged;
                _mergedMats[k] = mats;
                _mergedBounds[k] = bounds;
            }
            if (merged == null) return;
            SkinnedMeshRenderer keep = smrs[0];
            keep.sharedMesh = merged;
            keep.sharedMaterials = _mergedMats[k];
            keep.localBounds = _mergedBounds[k];
            for (int i = 1; i < smrs.Length; i++) Object.Destroy(smrs[i].gameObject);
        }

        /// <summary>
        /// 帽子 = 头部部件里的这些材质（Farmer：草帽 Beige 与帽带 Red；Worker：安全帽 Worker_Yellow；按编辑器量出的子网格高度确认，都在头顶 1.65–1.82 m）。身体上同名的材质是衣服，不受影响。
        /// 只是显示：不改变居民的职业、技能与工作分配。
        /// </summary>
        private static readonly string[,] HatParts = { { "Farmer_Head", "Beige" }, { "Farmer_Head", "Red" }, { "Worker_Head", "Worker_Yellow" } };

        private static bool IsHat(string part, Material mat)
        {
            if (mat == null) return false;
            string n = mat.name.Replace(" (Instance)", "");
            for (int i = 0; i < HatParts.GetLength(0); i++)
                if (part == HatParts[i, 0] && (n == HatParts[i, 1] || n.StartsWith(HatParts[i, 1] + "."))) return true;
            return false;
        }

        private static Mesh BuildMerged(SkinnedMeshRenderer[] smrs, out Material[] mats, out Bounds bounds)
        {
            mats = null;
            bounds = smrs[0].localBounds;
            Transform[] bones = smrs[0].bones;
            Matrix4x4 space = smrs[0].transform.localToWorldMatrix;
            foreach (SkinnedMeshRenderer r in smrs)
            {
                if (r.sharedMesh == null || !r.sharedMesh.isReadable || r.bones.Length != bones.Length || r.rootBone != smrs[0].rootBone) return null;
                for (int i = 0; i < bones.Length; i++) if (r.bones[i] != bones[i]) return null;
                Matrix4x4 m = r.transform.localToWorldMatrix;
                for (int i = 0; i < 16; i++) if (Mathf.Abs(m[i] - space[i]) > 1e-4f) return null;
                Matrix4x4[] bp = r.sharedMesh.bindposes, bp0 = smrs[0].sharedMesh.bindposes;
                if (bp.Length != bp0.Length) return null;
                for (int b = 0; b < bp.Length; b++) for (int i = 0; i < 16; i++) if (Mathf.Abs(bp[b][i] - bp0[b][i]) > 1e-4f) return null;
            }
            List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
            List<Vector2> uv = new List<Vector2>();
            List<BoneWeight> w = new List<BoneWeight>();
            List<List<int>> subs = new List<List<int>>();
            List<Material> ml = new List<Material>();
            foreach (SkinnedMeshRenderer r in smrs)
            {
                Mesh m = r.sharedMesh;
                int off = v.Count;
                Vector3[] mv = m.vertices, mn = m.normals;
                Vector2[] mu = m.uv;
                BoneWeight[] mw = m.boneWeights;
                v.AddRange(mv);
                for (int i = 0; i < mv.Length; i++) n.Add(i < mn.Length ? mn[i] : Vector3.up);
                for (int i = 0; i < mv.Length; i++) uv.Add(i < mu.Length ? mu[i] : Vector2.zero);
                for (int i = 0; i < mv.Length; i++) w.Add(i < mw.Length ? mw[i] : new BoneWeight { boneIndex0 = 0, weight0 = 1f });
                Material[] rm = r.sharedMaterials;
                for (int sm = 0; sm < m.subMeshCount; sm++)
                {
                    Material mat = sm < rm.Length ? rm[sm] : rm[rm.Length - 1];
                    if (IsHat(r.name, mat)) continue;   // 居民默认不戴帽子（草帽、安全帽）：合并时丢掉帽子的子网格
                    int[] t = m.GetTriangles(sm);
                    List<int> tl = new List<int>(t.Length);
                    foreach (int i in t) tl.Add(i + off);
                    subs.Add(tl);
                    ml.Add(mat);
                }
                bounds.Encapsulate(r.localBounds);
            }
            Mesh res = new Mesh();
            res.name = smrs[0].sharedMesh.name + " (merged)";
            res.indexFormat = v.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            res.SetVertices(v);
            res.SetNormals(n);
            res.SetUVs(0, uv);
            res.boneWeights = w.ToArray();
            res.bindposes = smrs[0].sharedMesh.bindposes;
            res.subMeshCount = subs.Count;
            for (int i = 0; i < subs.Count; i++) res.SetTriangles(subs[i], i);
            res.RecalculateBounds();
            mats = ml.ToArray();
            return res;
        }

        /// <summary>把模型摆成待机动作第 0 帧（量尺寸、烘焙远景网格都用这个姿势）。</summary>
        private static void SampleIdle(Animation anim)
        {
            if (anim == null || Idle == null) return;
            AnimationState st = anim[Idle];
            if (st == null) return;
            st.enabled = true; st.weight = 1f; st.time = 0f;
            anim.Sample();
            st.enabled = false;
        }

        /// <summary>每个蒙皮网格按当前姿势烘焙成静态网格（模型根节点本地坐标，未缩放）。</summary>
        private static Mesh[] BakeStatic(GameObject g)
        {
            SkinnedMeshRenderer[] smrs = g.GetComponentsInChildren<SkinnedMeshRenderer>();
            Mesh[] res = new Mesh[smrs.Length];
            Quaternion inv = Quaternion.Inverse(g.transform.rotation);
            for (int i = 0; i < smrs.Length; i++)
            {
                Mesh m = new Mesh();
                m.name = smrs[i].name + " (static)";
                smrs[i].BakeMesh(m, false);
                Transform t = smrs[i].transform;
                Vector3[] v = m.vertices;
                Vector3[] n = m.normals;
                for (int j = 0; j < v.Length; j++) v[j] = inv * (t.position + t.rotation * v[j] - g.transform.position);
                for (int j = 0; j < n.Length; j++) n[j] = inv * (t.rotation * n[j]);
                m.vertices = v;
                if (n.Length == v.Length) m.normals = n;
                m.RecalculateBounds();
                m.UploadMeshData(true);
                res[i] = m;
            }
            return res;
        }

        /// <summary>量模型在静止姿态下的高度与脚底（蒙皮后的网格顶点，世界坐标 y），换算成到 BaseHeight 的缩放。高度不合理（&lt;0.5 m 或 &gt;5 m）时不缩放。</summary>
        private static void Measure(GameObject g, out float scale, out float foot)
        {
            float minY = float.MaxValue, maxY = float.MinValue;
            Vector3 origin = g.transform.parent != null ? g.transform.parent.position : Vector3.zero;
            foreach (SkinnedMeshRenderer smr in g.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                Mesh baked = new Mesh();
                smr.BakeMesh(baked, false);   // 不带缩放：Quaternius FBX 的网格节点缩放是 100，带缩放烘焙反而缩小 100 倍；这里顶点已是蒙皮后的米制坐标，只需再转一下方向
                Transform t = smr.transform;
                foreach (Vector3 v in baked.vertices)
                {
                    float y = (t.position + t.rotation * v).y - origin.y;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }
                Object.Destroy(baked);
            }
            foreach (MeshFilter mf in g.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null) continue;
                foreach (Vector3 v in mf.sharedMesh.vertices)
                {
                    float y = mf.transform.TransformPoint(v).y - origin.y;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }
            }
            float h = maxY - minY;
            if (h < 0.5f || h > 5f) { Debug.LogWarning("ResidentModels: unexpected model height " + h); scale = 1f; foot = 0f; return; }
            scale = ResidentRenderer.BaseHeight / h;
            foot = minY;   // 缩放前的脚底高度；实例化后乘 scale
        }

        /// <summary>模型缺失时的程序人形：头、身体、双臂、双腿（衣服按户上色），总高 BaseHeight，脚底在原点。</summary>
        public static GameObject Procedural(Transform parent, Color main, Color trim)
        {
            GameObject holder = new GameObject("Procedural figure");
            holder.transform.SetParent(parent, false);
            float H = ResidentRenderer.BaseHeight;
            Color skin = new Color(0.86f, 0.72f, 0.58f);
            Part(holder.transform, PrimitiveType.Cube, new Vector3(-0.09f, 0f, 0f), new Vector3(0.14f, H * 0.46f, 0.16f), trim);
            Part(holder.transform, PrimitiveType.Cube, new Vector3(0.09f, 0f, 0f), new Vector3(0.14f, H * 0.46f, 0.16f), trim);
            Part(holder.transform, PrimitiveType.Cube, new Vector3(0f, H * 0.45f, 0f), new Vector3(0.40f, H * 0.36f, 0.24f), main);
            Part(holder.transform, PrimitiveType.Cube, new Vector3(-0.25f, H * 0.48f, 0f), new Vector3(0.10f, H * 0.32f, 0.12f), main);
            Part(holder.transform, PrimitiveType.Cube, new Vector3(0.25f, H * 0.48f, 0f), new Vector3(0.10f, H * 0.32f, 0.12f), main);
            Part(holder.transform, PrimitiveType.Sphere, new Vector3(0f, H * 0.82f, 0f), new Vector3(0.26f, 0.28f, 0.26f), skin);
            return holder;
        }

        private static void Part(Transform parent, PrimitiveType type, Vector3 baseLocal, Vector3 size, Color color)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localScale = size;
            go.transform.localPosition = baseLocal + new Vector3(0f, size.y * 0.5f, 0f);
            go.GetComponent<Renderer>().sharedMaterial = PlaceholderWorld.Colored(color);
        }
    }

    /// <summary>人物模型的 Animation 组件引用（Animation 在模型子节点上，ResidentRenderer 从 holder 取）。</summary>
    public sealed class AnimationHolder : MonoBehaviour
    {
        public Animation Anim;
        /// <summary>蒙皮模型（近景）与静态替身（远景，可能为空）。</summary>
        public GameObject Skinned, Static;
    }
}
