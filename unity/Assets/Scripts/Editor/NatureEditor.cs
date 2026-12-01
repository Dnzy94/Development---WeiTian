using UnityEditor;
using UnityEngine;

namespace Weitian.Unity.Editor
{
    /// <summary>
    /// 016：Quaternius Stylized Nature MegaKit（CC0，免费版）的导入设置（只在编辑器里用，不进构建）。
    /// - 贴图：最大 1024，开 mipmap；树叶是白色遮罩 + alpha（运行时着色器按季节上色），alpha 当透明度；
    /// - 模型：开启 Read/Write（运行时要把同一棵树的子网格合并、量包围盒），不导入相机、灯光、动画。
    /// 材质在运行时由 TreeSystem 用 Weitian/Tree 着色器生成，不用 FBX 自带的材质（只读它的名字来区分树干和树叶）。
    /// </summary>
    public sealed class NaturePostprocessor : AssetPostprocessor
    {
        private const string Root = "Assets/ThirdParty/QuaterniusNature";
        private const string PropsRoot = "Assets/ThirdParty/QuaterniusProps";
        private const string GroundRoot = "Assets/ThirdParty/PolyHaven";
        private const string CharacterRoot = "Assets/ThirdParty/QuaterniusCharacters";

        private bool Ours { get { return assetPath.StartsWith(Root) || assetPath.StartsWith(PropsRoot) || assetPath.StartsWith(GroundRoot); } }

        private void OnPreprocessTexture()
        {
            if (!Ours) return;
            TextureImporter ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Default;
            ti.maxTextureSize = 1024;
            ti.textureCompression = TextureImporterCompression.Compressed;
            ti.mipmapEnabled = true;
            ti.alphaIsTransparency = !assetPath.StartsWith(GroundRoot);   // 016：Poly Haven 地面贴图没有透明
            ti.alphaSource = TextureImporterAlphaSource.FromInput;
            ti.anisoLevel = 4;
            ti.wrapMode = TextureWrapMode.Repeat;
            ti.sRGBTexture = true;
        }

        private void OnPreprocessModel()
        {
            if (assetPath.StartsWith(CharacterRoot))
            {
                // 016 阶段 4：Quaternius Ultimate Modular Men（CC0）的 Farmer / Worker。保留自带的骨骼动画，用 Legacy 动画（Animation 组件按名字播放，不需要 Animator Controller）；
                // 材质用 FBX 里的纯色材质（运行时按户换衣服颜色）。
                ModelImporter cm = (ModelImporter)assetImporter;
                cm.importCameras = false;
                cm.importLights = false;
                cm.importBlendShapes = false;
                cm.isReadable = true;   // 运行时把身体、头、腿、脚四个蒙皮部件合成一个（ResidentModels.MergeParts）
                cm.importAnimation = true;
                cm.animationType = ModelImporterAnimationType.Legacy;
                cm.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                return;
            }
            if (!Ours) return;
            ModelImporter mi = (ModelImporter)assetImporter;
            mi.isReadable = true;
            mi.importCameras = false;
            mi.importLights = false;
            mi.importAnimation = false;
            mi.importBlendShapes = false;
        }
    }

    /// <summary>
    /// 016：树材质模板。运行时用 new Material(模板) 生成树材质；模板是一个开启 GPU 实例化的材质资源，
    /// 这样构建时不会把 Weitian/Tree 的实例化变体当成"没人用"剥掉（剥掉后 Graphics.DrawMeshInstanced 什么也画不出来）。
    /// </summary>
    public static class NatureTools
    {
        public const string TemplatePath = "Assets/Resources/WeitianTreeInstanced.mat";

        [MenuItem("Weitian/Build Tree Material Template")]
        public static void BuildTemplate()
        {
            Shader s = Shader.Find("Weitian/Tree");
            Material m = AssetDatabase.LoadAssetAtPath<Material>(TemplatePath);
            bool created = m == null;
            if (created) m = new Material(s);
            m.shader = s;
            m.enableInstancing = true;
            if (created) AssetDatabase.CreateAsset(m, TemplatePath); else EditorUtility.SetDirty(m);
            AssetDatabase.SaveAssets();
            Debug.Log("Weitian: tree material template at " + TemplatePath);
        }

        public static void BuildTemplateAndExit() { BuildTemplate(); EditorApplication.Exit(0); }
    }

    /// <summary>016 调试：在编辑器批处理模式里烘焙一次树木面片图集并存成 PNG（不进构建）。</summary>
    public static class NatureDebug
    {
        public static void BakeAtlas()
        {
            GameObject root = new GameObject("tree debug root");
            TreeSystem ts = new TreeSystem(root.transform, 32f);
            Debug.Log("TreeDebug available " + ts.Available + " variants " + ts.VariantCount);
            VisualConfig cfg = VisualConfig.Load();
            GameObject sunGo = new GameObject("sun");
            Light sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(42f, -35f, 0f);
            ts.Add(TreeSystem.Kind.Broadleaf, 0, Vector3.zero, 14f, 0f, 0.5f, 0.2f, false, false);
            ts.SetSeason(cfg.winter, Color.white, true, false, Color.white);
            Debug.Log("TreeDebug " + ts.VariantInfo());
            Shader s = Shader.Find("Weitian/Tree");
            Debug.Log("TreeDebug shader " + (s == null ? "null" : s.name + " supported " + s.isSupported + " passes " + s.passCount));
            // 对照实验：同样的相机设置，分别画 Standard 方块、树材质方块、Standard 树网格
            Shader std = Shader.Find("Standard");
            Material treeMat = null;
            foreach (Renderer r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)) { }
            Mesh treeMesh = null;
            GameObject probe = Resources.Load<GameObject>("Nature/CommonTree_1");
            MeshFilter pmf = probe.GetComponentInChildren<MeshFilter>(true);
            treeMesh = pmf.sharedMesh;
            treeMat = new Material(Shader.Find("Weitian/Tree"));
            treeMat.mainTexture = Resources.Load<Texture2D>("NatureTex/Bark_NormalTree");
            treeMat.SetFloat("_IsLeaf", 0f);
            treeMat.SetFloat("_Cutoff", 0.3f);
            Mesh cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            Debug.Log("TreeDebug probe mesh " + treeMesh.name + " verts " + treeMesh.vertexCount + " readable " + treeMesh.isReadable + " node " + pmf.transform.localToWorldMatrix);
            Test("standard cube", cube, new Material(std), Vector3.one * 4f);
            Test("tree-shader cube", cube, treeMat, Vector3.one * 4f);
            Test("standard tree mesh", treeMesh, new Material(std), Vector3.one);
            Test("tree-shader tree mesh", treeMesh, treeMat, Vector3.one);
            Object.DestroyImmediate(root);
            Object.DestroyImmediate(sunGo);
            EditorApplication.Exit(0);
        }

        private static void Test(string label, Mesh mesh, Material mat, Vector3 scale)
        {
            RenderTexture rt = new RenderTexture(128, 128, 24, RenderTextureFormat.ARGB32);
            rt.Create();
            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            GL.Clear(true, true, new Color(0, 0, 0, 0));
            RenderTexture.active = prev;
            GameObject go = new GameObject("probe");
            go.layer = 31;
            go.transform.position = new Vector3(-20000f, 0f, -20000f);
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            GameObject cg = new GameObject("cam");
            Camera c = cg.AddComponent<Camera>();
            c.enabled = false;
            c.orthographic = true;
            c.orthographicSize = 8f;
            c.clearFlags = CameraClearFlags.Nothing;
            c.cullingMask = 1 << 31;
            c.targetTexture = rt;
            c.nearClipPlane = 1f; c.farClipPlane = 600f;
            Quaternion rot = Quaternion.Euler(53.13f, 0f, 0f);
            c.transform.rotation = rot;
            c.transform.position = go.transform.position + rot * Vector3.up * 3f - (rot * Vector3.forward) * 300f;
            c.Render();
            RenderTexture.active = rt;
            Texture2D t = new Texture2D(128, 128, TextureFormat.RGBA32, false);
            t.ReadPixels(new Rect(0, 0, 128, 128), 0, 0);
            t.Apply();
            RenderTexture.active = prev;
            int a = 0, rgb = 0;
            foreach (Color32 p in t.GetPixels32()) { if (p.a > 90) a++; if (p.r + p.g + p.b > 30) rgb++; }
            Debug.Log("TreeDebug test " + label + ": alpha>90 " + a + ", rgb>30 " + rgb + " of 16384");
            Object.DestroyImmediate(go); Object.DestroyImmediate(cg); rt.Release();
        }
    }
}
