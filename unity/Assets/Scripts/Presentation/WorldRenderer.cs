using System.Collections.Generic;
using Colony.Core.Agriculture;
using Colony.Core.Kernel;
using Colony.Core.Storage;
using Colony.Core.World;
using Colony.Core.Workforce;
using Colony.Runtime;
using UnityEngine;

namespace Weitian.Unity
{
    /// <summary>
    /// U1 世界渲染：把 WorldView（只读 Core 的空间数据）画成可读的低多边形聚落。1 个 Unity 单位 = 1 米，Core 一格 = CellSizeM 米。
    /// U8 画面第一轮（只改显示，参数在 Resources/WeitianVisual.json，Provisional）：
    /// - 地面：每格 16 像素、双线性过渡的贴图，加上由（种子，坐标）确定的噪声；四季配色（冬季覆雪）；
    /// - 道路：显示层把格子路径做切角平滑（不改路径格）；
    /// - 房屋：坡屋顶；窗户在秋冬、聚落燃料档位不为"空"时发暖光（只看聚落级 Player 层档位，不分家户）；
    /// - 树：Core 森林 / 植被格的树仍可点选；其余空地由（种子，坐标）确定地散布不可点选的装饰树；
    /// - 灯光、远景雾、季节色调。季节来自 Player 层的日历。
    /// 012 画面第二轮：
    /// - 性能：树按区块合并，分两级细节（近处完整、远处低面数）；阴影级联减为 2，阴影距离随相机高度变化，高处关闭；
    ///   近处的树用低细节网格投射阴影；地面、道路、田、院落不投射阴影；Core 树合并网格（碰撞体仍逐棵，可点选）；
    /// - 地图边缘：地图外一块起伏的远景林冠网格，越远越稀，由雾吞没；相机范围不变；
    /// - 远景可读性：田块按 Core 阶段与季节配色并有垄沟纹理；不同建筑类型屋顶颜色不同；
    ///   秋冬且聚落燃料档位不为空时，所有房屋烟囱冒烟、房屋周围地面略偏暖（聚落级事实，不分家户）；
    /// - 树种：阔叶（两种色调）、针叶、灌木、枯树，按（种子，坐标）、离水距离、海拔选择；冬季针叶覆雪。
    /// 全部装饰不进 Core、不进存档，不影响 StateHash；读档后按同一种子重建，结果相同。
    /// </summary>
    public sealed class WorldRenderer : MonoBehaviour
    {
        /// <summary>015：地面贴图每格像素数 = 显示格距 / 0.6 m（16–32），14 m 格距时约 0.6 m 一个像素。</summary>
        private int PixelsPerCell = 16;

        // 装饰植被调色板序号（Weitian/Foliage 着色器的 _Pal）
        private const int PalBroadA = 0, PalBroadB = 1, PalConifer = 2, PalShrub = 3, PalDead = 4, PalCanopyA = 5, PalCanopyB = 6;

        private RuntimeHost _host;
        private WorldView _world;
        private VisualConfig _cfg;
        private Texture2D _groundTexture;
        /// <summary>016：地面遮罩贴图（r 院子泥土，g 道路，b 烘焙阴影亮度，a 暖光）与地面材质；新地面着色器可用时为 true。</summary>
        private Texture2D _maskTexture;
        private Material _groundMat;
        private bool _groundShaderOk;
        private float[] _roadMask;

        private static Color Avg(float[] srgb, bool linear) { Color c = VisualConfig.C(srgb); return linear ? c.linear : c; }
        private float[] _noise;
        private float[] _glowMask;
        private float[] _shadowMask;
        private bool _bakedShadows;
        /// <summary>烘进地面贴图的阴影：每项 (x, z, 投影中心高度, 半径)。</summary>
        private readonly List<Vector4> _shadowStamps = new List<Vector4>();
        private Transform _root;
        private readonly List<Renderer> _fieldRenderers = new List<Renderer>();
        private readonly List<int> _fieldIds = new List<int>();
        private long _shownDay = -1;
        private int _objectCount;
        private readonly Dictionary<long, Vector3> _objectPos = new Dictionary<long, Vector3>();
        private int _treeCount;
        private int _decorTreeCount;
        private Light _sun;
        private Season _season = (Season)(-1);
        private Material _groundSkirtMat, _treeCoreMat, _trunkMat, _windowMat, _roadMat, _plazaMat, _foliageMat, _smokeMat, _chimneyMat;
        private Texture2D _fieldTexture;
        private readonly Dictionary<Color32, Material> _fieldMats = new Dictionary<Color32, Material>();
        private readonly List<KeyValuePair<Renderer, Color>> _roofs = new List<KeyValuePair<Renderer, Color>>();
        private readonly List<Vector3> _chimneyTops = new List<Vector3>();
        private readonly List<Vector3> _housePositions = new List<Vector3>();
        /// <summary>016 阶段 4：房屋窗户外的光晕位置（世界坐标，已沿墙外移）。</summary>
        private readonly List<Vector3> _windowGlowSpots = new List<Vector3>();
        private GameObject _warmRoot;
        private Vector3 _firePos;
        /// <summary>016 阶段 4：中心空地摊位的位置（篝火避开它们）。</summary>
        private readonly List<Vector3> _plazaPropSpots = new List<Vector3>();
        private bool _hasFire;
        private int _windowGlowCount;
        /// <summary>016 阶段 4：亮窗光晕数与篝火（测试工具报告用）。</summary>
        public int WindowGlowCount { get { return _windowGlowCount; } }
        public bool HasFire { get { return _hasFire; } }
        public Vector3 FirePosition { get { return _firePos; } }
        private bool _windowsLit;
        private int _fuelBand = -1;
        // 014：MegaKit 模型建筑、细节物件、泥土圈、选中描边
        private bool _modelsOk;
        private Material[] _roofMats;
        private Material _roofSnowMat, _outlineMat;
        /// <summary>016 阶段 4：冬季屋顶材质（Weitian/RoofSnow，按原瓦片材质各一份：瓦色不变，只盖一部分雪）。着色器缺失时回退到整块白顶。</summary>
        private Shader _roofSnowShader;
        private readonly Dictionary<Material, Material> _roofSnowFor = new Dictionary<Material, Material>();
        private readonly List<KeyValuePair<Renderer, Material>> _modelRoofs = new List<KeyValuePair<Renderer, Material>>();
        private readonly Dictionary<int, List<GameObject>> _outlines = new Dictionary<int, List<GameObject>>();
        private int _outlinedIndex = -1;
        private SelectionController _sel;
        private float[] _dirtMask;
        private readonly List<Vector4> _dirtStamps = new List<Vector4>();   // (x, z, 半径 m, 强度)
        private readonly List<Vector4> _roadSegs = new List<Vector4>();     // (x1, z1, x2, z2)
        private readonly List<Vector3> _buildingSpots = new List<Vector3>();// (x, z, 半径 m)
        private int _propCount;
        /// <summary>014：是否用 MegaKit 模型（缺素材时回退到 012 的方块建筑）。</summary>
        public bool ModelsOk { get { return _modelsOk; } }
        public int PropCount { get { return _propCount; } }
        private int _lodNearChunks, _lodFarChunks;
        private bool _shadowsOn;

        public WorldView World { get { return _world; } }
        public int ObjectCount { get { return _objectCount; } }
        public int TreeCount { get { return _treeCount; } }
        /// <summary>U8：装饰树棵数（不可点选，只用于显示）。</summary>
        public int DecorTreeCount { get { return _decorTreeCount; } }
        /// <summary>A1：占地矩形（世界 x/z 米）里的装饰植物不再画。程序树回退路径（无 Nature MegaKit）是合并网格，不处理。</summary>
        public void ClearDecorIn(float x0, float z0, float x1, float z1) { if (_trees != null && _trees.Available) _trees.RemoveDecorIn(x0, z0, x1, z1); }

        /// <summary>A1 截图选址用：矩形（世界 x/z，米）内是否立着开局摆出的树或物件（按阴影印中心，即树干位置；Core 树、装饰树、灌木）。</summary>
        public bool AnyStampIn(float x0, float z0, float x1, float z1)
        {
            foreach (Vector4 st in _shadowStamps) if (st.x > x0 && st.x < x1 && st.y > z0 && st.y < z1) return true;
            return false;
        }
        /// <summary>015：画面上一格的边长（米）= 显示格距 displayMetersPerCell。Core 的格子大小（WorldView.CellSizeM）不变。</summary>
        public float CellSize { get { return _world == null ? 50f : _cs; } }
        /// <summary>015：显示缩放 = 显示格距 ÷ Core 格子大小（50 m 时为 1）。只用于"按格子调过的"显示量（格内槽位、中心空地、按格子调过的相机高度等）。</summary>
        public float DisplayScale { get { return _world == null ? 1f : _k; } }
        /// <summary>把 012/014 时按 50 m 格距调好的相机高度换算到当前显示格距（不低于相机最低高度）。</summary>
        public float ScaledHeight(float heightAt50) { return Mathf.Max(8f, heightAt50 * DisplayScale); }

        private float _cs = 50f, _k = 1f;
        /// <summary>016：树（Nature MegaKit）。缺素材时为 null 或不可用，回退到 012 的程序树。</summary>
        private TreeSystem _trees;
        private bool _treeShadows = true;
        private char _treeStyle = 'B';
        /// <summary>016：当前树的外观方案（A / B / C / D）。</summary>
        public char TreeStyle { get { return _treeStyle; } }
        public TreeSystem Trees { get { return _trees; } }
        private float TreeHeightMin { get { return _cfg.trees.heightMin; } }
        private float TreeHeightMax { get { return _cfg.trees.heightMax; } }
        private Bounds _settlementBounds;
        /// <summary>015：建筑（不含田）的包围盒，画面坐标（米）。</summary>
        public Bounds SettlementBounds { get { return _settlementBounds; } }

        /// <summary>
        /// 015「拉远」视角的相机高度：让聚落（建筑包围盒的宽度）占画面宽度的 farSettlementFraction。
        /// 按当前相机的视场与宽高比、相机在该高度的俯角算出（与 TopDownCamera 的摆放一致）。
        /// </summary>
        public float FarViewHeight()
        {
            Camera cam = Camera.main;
            float vfov = cam != null ? cam.fieldOfView : 60f;
            float aspect = cam != null && cam.aspect > 0.1f ? cam.aspect : 16f / 9f;
            float hfov = 2f * Mathf.Atan(Mathf.Tan(vfov * 0.5f * Mathf.Deg2Rad) * aspect);
            float want = Mathf.Max(_settlementBounds.size.x, _settlementBounds.size.z * 0.8f) / Mathf.Max(0.05f, _cfg.display.farSettlementFraction);
            float pitch = _cfg.display.pitchFar * Mathf.Deg2Rad;
            // 焦点处可见地面宽度 = 2 × 相机到焦点距离 × tan(hfov/2)，距离 = 高度 / sin(俯角)
            float h = want * Mathf.Sin(pitch) / (2f * Mathf.Tan(hfov * 0.5f));
            return Mathf.Clamp(h, _cfg.display.nearHeight * 2f, MaxCameraHeight());
        }

        /// <summary>015「拉近」视角的相机高度（米）。</summary>
        public float NearViewHeight() { return _cfg.display.nearHeight; }

        // 015：尺寸统计（只给量尺寸的测试模式用）：名字 → [棵数, 最低高, 最高高, 最小冠径, 最大冠径]
        private readonly SortedDictionary<string, float[]> _sizeStats = new SortedDictionary<string, float[]>();
        private void Stat(string name, float height, float diameter)
        {
            float[] v;
            if (!_sizeStats.TryGetValue(name, out v)) { v = new[] { 0f, float.MaxValue, 0f, float.MaxValue, 0f }; _sizeStats[name] = v; }
            v[0]++; v[1] = Mathf.Min(v[1], height); v[2] = Mathf.Max(v[2], height); v[3] = Mathf.Min(v[3], diameter); v[4] = Mathf.Max(v[4], diameter);
        }
        /// <summary>015：各类树的棵数、高度与冠径范围（米）。</summary>
        public string SizeStats()
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            foreach (KeyValuePair<string, float[]> kv in _sizeStats)
                sb.Append(kv.Key).Append(": n ").Append(kv.Value[0]).Append(", height ").Append(kv.Value[1].ToString("0.0")).Append("–").Append(kv.Value[2].ToString("0.0"))
                  .Append(" m, crown diameter ").Append(kv.Value[3].ToString("0.0")).Append("–").Append(kv.Value[4].ToString("0.0")).Append(" m\n");
            return sb.ToString();
        }

        public float MaxCameraHeight() { return Mathf.Max(_cfg.display.maxHeightMin, _cfg.display.maxHeightAt50 * DisplayScale); }
        public Season ShownSeason { get { return _season; } }
        public bool WindowsLit { get { return _windowsLit; } }
        /// <summary>012：炊烟是否显示（与暖光窗户同一条件：秋冬且聚落燃料档位不为空）。</summary>
        public bool SmokeOn { get { return _smoke != null && _smoke.activeSelf; } }
        /// <summary>012 性能分解用：世界根节点（只用于测试工具统计渲染器）。</summary>
        public Transform Root { get { return _root; } }
        /// <summary>012：当前使用完整 / 低细节网格的树木区块数（测试工具报告用）。</summary>
        public string LodSummary { get { return "lod chunks near " + _lodNearChunks + ", far " + _lodFarChunks + ", shadows " + (_shadowsOn ? "on" : "off") + " (distance " + QualitySettings.shadowDistance.ToString("0") + ", cascades " + QualitySettings.shadowCascades + ")"; } }
        /// <summary>012：每个树种的装饰树棵数（阔叶、针叶、灌木、枯树）。</summary>
        public int[] SpeciesCounts { get { return (int[])_speciesCounts.Clone(); } }

        private readonly int[] _speciesCounts = new int[4];

        /// <summary>
        /// 012 性能分解（只给 VisualCapture 的测试模式用）：按类别开关显示，量出每一类的开销。
        /// 类别：decor（装饰树）、coretrees（Core 森林格的树）、objects（建筑、田、院落）、edge（地图外的远景）。
        /// </summary>
        public void SetPerfGroup(string group, bool visible)
        {
            if (_root == null) return;
            foreach (Transform t in _root)
            {
                string n = t.name;
                bool match = group == "decor" ? n.StartsWith("Decor forest")
                    : group == "coretrees" ? n.StartsWith("Trees (presentation)")
                    : group == "objects" ? n.StartsWith("Objects")
                    : group == "edge" ? n.StartsWith("Edge") : false;
                if (match) t.gameObject.SetActive(visible);
            }
            if (_trees != null && (group == "decor" || group == "coretrees")) _trees.Visible = visible;
        }

        private void Start()
        {
            _host = GetComponent<RuntimeHost>();
            Build();
        }

        /// <summary>（重新）搭建整个世界。读档后调用，因为读档会换一个模拟对象。</summary>
        public void Build()
        {
            if (_root != null) Destroy(_root.gameObject);
            _fieldRenderers.Clear();
            _fieldIds.Clear();
            _roofs.Clear();
            _chunks.Clear();
            _chimneyTops.Clear();
            _housePositions.Clear();
            _windowGlowSpots.Clear();
            _plazaPropSpots.Clear();
            _hasFire = false;
            _warmRoot = null;
            _shadowStamps.Clear();
            _modelRoofs.Clear();
            _outlines.Clear();
            _outlinedIndex = -1;
            _dirtStamps.Clear();
            _roadSegs.Clear();
            _buildingSpots.Clear();
            _propCount = 0;
            _stallCount = 0;
            _dockCount = 0;
            _sizeStats.Clear();
            for (int i = 0; i < _speciesCounts.Length; i++) _speciesCounts[i] = 0;
            _objectCount = 0;
            _treeCount = 0;
            _decorTreeCount = 0;
            _objectPos.Clear();
            _objectExtents.Clear();
            _fieldCells = null;
            _cfg = VisualConfig.Load();
            _world = new WorldView(_host.Session);
            _cs = Mathf.Max(4f, _cfg.display.metersPerCell);
            _k = _cs / Mathf.Max(1, _world.CellSizeM);
            PixelsPerCell = Mathf.Clamp(Mathf.RoundToInt(_cs / 0.6f), 16, 32);
            _doors.Clear();
            _objectByIndex.Clear();
            _pendingProps.Clear();
            _simSeen = _host.Session.Simulation;
            _root = new GameObject("Weitian World").transform;
            CreateMaterials();
            if (!_fieldShaderLoaded) { _fieldShader = Resources.Load<Shader>("WeitianField"); if (_fieldShader != null && !_fieldShader.isSupported) _fieldShader = null; _fieldShaderLoaded = true; }
            _fieldRowMats.Clear();
            BuildGround();
            BuildObjects();
            BuildRoads();
            foreach (System.Action a in _pendingProps) a();   // 015：细节物件要避开道路，所以等道路算好再摆
            if (_modelsOk) BuildPlazaProps();
            if (_modelsOk) BuildBridges();
            _pendingProps.Clear();
            PrepareSpeciesFields();
            // 016 树的外观比选：trees.style = A（015 团块树）/ B（016 原样）/ C（调整版）/ D（混合版）；测试用 -weitianTreeStyle X 覆盖
            string style = string.IsNullOrEmpty(_cfg.trees.style) ? "B" : _cfg.trees.style.ToUpperInvariant();
            string[] cla = System.Environment.GetCommandLineArgs();
            for (int ai = 0; ai + 1 < cla.Length; ai++) if (cla[ai] == "-weitianTreeStyle") style = cla[ai + 1].ToUpperInvariant();
            _treeStyle = style.Length > 0 ? style[0] : 'B';
            _trees = _treeStyle == 'A' ? null : new TreeSystem(_root, _cfg.trees.chunkMeters);
            if (_trees != null)
            {
            _trees.Style = _treeStyle;
            _trees.CrownScale = _cfg.trees.crownScale;
            _trees.BlobMaterial = _foliageMat;
            _trees.NearMeters = _cfg.trees.nearMeters;
            // 016：测试用覆盖（比较性能）：-weitianTreeNear <米>、-weitianTreeShadows 0|1
            string[] cl = System.Environment.GetCommandLineArgs();
            for (int ai = 0; ai + 1 < cl.Length; ai++)
            {
                float fv;
                if (cl[ai] == "-weitianTreeNear" && float.TryParse(cl[ai + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out fv)) _trees.NearMeters = fv;
                if (cl[ai] == "-weitianTreeShadows") _treeShadows = cl[ai + 1] != "0";
            }
            _trees.MaxCrown = _cfg.trees.maxCrown;
            _trees.PlantMeters = _cfg.trees.plantMeters;
            _trees.BakePitch = _cfg.display.pitchFar;
            if (!_trees.Available) Debug.LogWarning("Nature MegaKit trees unavailable; falling back to procedural trees");
            }
            BuildTrees();
            BuildDecorForest();
            BuildRoadTufts();
            BuildEdge();
            BuildSmoke();
            BuildWarmLights();
            BuildGlowMask();
            BuildDirtMask();
            BuildShadowMask();
            BuildLight();
            _shownDay = -1;
            _season = (Season)(-1);
            _fuelBand = -1;
            RefreshDynamic();
            _outlinedIndex = -1;
        }

        public Vector3 CellCenter(int cell)
        {
            float cs = _cs;
            return new Vector3((_world.CellX(cell) + 0.5f) * cs, 0f, (_world.CellY(cell) + 0.5f) * cs);
        }

        private readonly Dictionary<long, Vector3> _objectExtents = new Dictionary<long, Vector3>();
        /// <summary>015：建筑在画面上的半尺寸（世界坐标轴对齐包围盒，米）；没有时按民居估计。</summary>
        public Vector3 ObjectExtents(WorldObjectKind kind, int id)
        {
            Vector3 e;
            return _objectExtents.TryGetValue((long)kind * 100000 + id, out e) ? e : new Vector3(4.9f, 4f, 4.9f);
        }

        /// <summary>某个世界对象实际摆放的位置（房屋按家户、工作点按岗位）；没有时返回格子中心。</summary>
        public Vector3 ObjectPosition(WorldObjectKind kind, int id, int fallbackCell)
        {
            Vector3 p;
            if (_objectPos.TryGetValue((long)kind * 100000 + id, out p)) return p;
            return CellCenter(fallbackCell);
        }

        public int CellAt(Vector3 worldPoint)
        {
            int x = Mathf.FloorToInt(worldPoint.x / _cs);
            int y = Mathf.FloorToInt(worldPoint.z / _cs);
            if (!_world.InBounds(x, y)) return -1;
            return _world.CellOf(x, y);
        }

        private void Update()
        {
            if (_world == null) return;
            if (!ReferenceEquals(_host.Session.Simulation, _simSeen)) { Build(); return; } // 读档换了模拟对象：重搭
            RefreshDynamic();
            UpdateOutline();
        }

        private void LateUpdate()
        {
            if (_cfg == null) return;
            Camera main = Camera.main;
            TopDownCamera cam = main == null ? null : main.GetComponent<TopDownCamera>();
            float h = cam == null ? 260f : cam.Height;
            // 远景雾：距离随相机高度变化（高处看得远、远处朦胧）
            RenderSettings.fogStartDistance = _cfg.fogStartBase + h * _cfg.fogStartPerHeight;
            RenderSettings.fogEndDistance = _cfg.fogEndBase + h * _cfg.fogEndPerHeight;
            UpdateShadows(h);
            if (_trees != null) _trees.Draw(main, _shadowsOn && _treeShadows);
            if (main != null) UpdateLod(main.transform.position);
            UpdateSmoke();
        }

        private object _simSeen;

        private void RefreshDynamic()
        {
            long day = _host.Session.Simulation.Tick / 4;
            Season season = _host.Session.Simulation.Player.Time.Season;
            StoragePlayerView storage = _host.Session.Simulation.Player.Get<StoragePlayerView>();
            int fuelBand = storage == null ? -1 : storage.StockBand(ResourceKind.Fuel);
            bool seasonChanged = season != _season;
            bool repaint = false;
            if (seasonChanged) { _season = season; ApplySeason(); }
            if (fuelBand != _fuelBand || seasonChanged)
            {
                _fuelBand = fuelBand;
                bool was = _windowsLit;
                ApplyWindows();
                if (was != _windowsLit) repaint = true;   // 暖色光晕画在地面贴图上：亮灭变化时重画
            }
            if (day == _shownDay && !seasonChanged && !repaint) return;
            _shownDay = day;
            _world.Refresh();
            PaintGround();
            VisualConfig.SeasonPalette pal = _cfg.For(_season);
            for (int i = 0; i < _fieldRenderers.Count; i++)
                _fieldRenderers[i].sharedMaterial = _fieldShader != null ? FieldRowMaterial(_world.FieldStage(_fieldIds[i]), pal) : FieldMaterial(FieldColor(_world.FieldStage(_fieldIds[i]), pal));
        }

        // ---------- 材质 ----------

        private void CreateMaterials()
        {
            Material b = PlaceholderWorld.Base();
            _groundSkirtMat = new Material(b);
            _treeCoreMat = new Material(b);
            _trunkMat = new Material(b); _trunkMat.color = new Color(0.33f, 0.24f, 0.16f);
            _roadMat = new Material(b); _roadMat.color = VisualConfig.C(_cfg.dirt);
            _plazaMat = new Material(b); _plazaMat.color = VisualConfig.C(_cfg.dirt) * 1.04f;
            _smokeMat = new Material(b); _smokeMat.color = VisualConfig.C(_cfg.smoke.color);
            _chimneyMat = new Material(b); _chimneyMat.color = new Color(0.34f, 0.30f, 0.27f);
            foreach (Material m in new[] { _groundSkirtMat, _treeCoreMat, _trunkMat, _roadMat, _plazaMat, _smokeMat, _chimneyMat })
            {
                if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.05f);
            }
            Material unlit = Resources.Load<Material>("WeitianUnlit");
            if (unlit != null) _windowMat = new Material(unlit);
            else
            {
                Shader s = Shader.Find("Unlit/Color");
                _windowMat = s != null ? new Material(s) : new Material(b);
            }
            _windowMat.color = VisualConfig.C(_cfg.windowDark);
            Shader foliage = Resources.Load<Shader>("WeitianFoliage");
            if (foliage == null) foliage = Shader.Find("Weitian/Foliage");
            if (foliage == null) Debug.LogWarning("WeitianFoliage shader missing; decorative trees fall back to the base material");
            _foliageMat = foliage != null ? new Material(foliage) : new Material(b);
            _foliageMat.SetColor("_SnowColor", VisualConfig.C(_cfg.snowColor));
            _fieldTexture = FurrowTexture();
            _fieldMats.Clear();
            _modelsOk = _cfg.models.enabled && MegaKit.Available;
            if (_modelsOk)
            {
                Material tiles = MegaKit.Mat("MI_RoundTiles");
                Color[] tints = { Color.white, VisualConfig.C(_cfg.models.roofBrown), VisualConfig.C(_cfg.models.roofGrey) };
                _roofMats = new Material[tints.Length];
                for (int i = 0; i < tints.Length; i++) { _roofMats[i] = new Material(tiles); _roofMats[i].color = tints[i]; _roofMats[i].enableInstancing = true; }
                _roofSnowMat = new Material(PlaceholderWorld.Base());
                _roofSnowShader = Resources.Load<Shader>("WeitianRoofSnow");
                if (_roofSnowShader != null && !_roofSnowShader.isSupported) _roofSnowShader = null;
                _roofSnowFor.Clear();
                Shader ol = Resources.Load<Shader>("WeitianOutline");
                if (ol == null) ol = Shader.Find("Weitian/Outline");
                _outlineMat = ol != null ? new Material(ol) : null;
            }
        }

        /// <summary>田的垄沟纹理（程序生成）：8 道垄，每道明暗交替，带一点噪声。只用于显示。</summary>
        private Texture2D FurrowTexture()
        {
            const int n = 64;
            Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, true);
            t.wrapMode = TextureWrapMode.Repeat;
            t.filterMode = FilterMode.Trilinear;
            t.anisoLevel = 4;
            Color32[] px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float stripe = 0.5f + 0.5f * Mathf.Cos((y / (float)n) * Mathf.PI * 2f * 8f);
                    float v = 0.86f + 0.20f * stripe + (Hash01(x, y, 71) - 0.5f) * 0.06f;
                    float edge = (x < 2 || y < 2 || x >= n - 2 || y >= n - 2) ? 0.82f : 1f;   // 田埂：边缘略暗，远景能看出一块一块
                    byte c = (byte)Mathf.Clamp(Mathf.RoundToInt(v * edge * 230f), 0, 255);
                    px[y * n + x] = new Color32(c, c, c, 255);
                }
            t.SetPixels32(px);
            t.Apply(true);
            return t;
        }

        private Material FieldMaterial(Color c)
        {
            Color32 key = c;
            Material m;
            if (_fieldMats.TryGetValue(key, out m) && m != null) return m;
            m = new Material(PlaceholderWorld.Base());
            m.mainTexture = _fieldTexture;
            m.color = c * 1.11f;
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.03f);
            _fieldMats[key] = m;
            return m;
        }

        // ---------- 季节、灯光、窗户 ----------

        private void ApplySeason()
        {
            VisualConfig.SeasonPalette p = _cfg.For(_season);
            if (_sun != null)
            {
                _sun.color = VisualConfig.C(p.sun);
                _sun.intensity = p.sunIntensity;
            }
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = VisualConfig.C(p.ambientSky);
            RenderSettings.ambientEquatorColor = VisualConfig.C(p.ambientEquator);
            RenderSettings.ambientGroundColor = VisualConfig.C(p.ambientGround);
            if (_season == Season.Winter && _cfg.warmLight.coldAmbient > 0f)
            {
                // 016 阶段 4：冬季环境光略压暗、偏冷，雪地与暖窗形成冷暖对比（只改显示）
                Color cold = new Color(0.82f, 0.90f, 1.08f);
                float c = _cfg.warmLight.coldAmbient;
                RenderSettings.ambientSkyColor = Color.Lerp(RenderSettings.ambientSkyColor, RenderSettings.ambientSkyColor * cold, c * 4f) * (1f - c);
                RenderSettings.ambientEquatorColor = Color.Lerp(RenderSettings.ambientEquatorColor, RenderSettings.ambientEquatorColor * cold, c * 4f) * (1f - c);
            }
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = VisualConfig.C(p.fog);
            if (Camera.main != null) { Camera.main.backgroundColor = VisualConfig.C(p.fog); Camera.main.clearFlags = CameraClearFlags.SolidColor; }
            _groundSkirtMat.color = VisualConfig.C(p.forestGround) * 0.92f;
            _treeCoreMat.color = VisualConfig.C(p.treeCore);
            Color snow = VisualConfig.C(_cfg.snowColor);
            foreach (KeyValuePair<Renderer, Color> r in _roofs)
                r.Key.sharedMaterial = PlaceholderWorld.Colored(Color.Lerp(r.Value, snow, p.snow));
            if (_modelsOk)
            {
                _roofSnowMat.color = Color.Lerp(new Color(0.78f, 0.74f, 0.70f), snow, 0.85f);
                bool snowy = p.snow > 0.45f;
                foreach (KeyValuePair<Renderer, Material> r in _modelRoofs) r.Key.sharedMaterial = snowy ? RoofSnowFor(r.Value, p.snow, snow) : r.Value;
            }
            _roadMat.color = Color.Lerp(VisualConfig.C(_cfg.dirt), snow, p.snow * 0.5f);
            _plazaMat.color = Color.Lerp(VisualConfig.C(_cfg.dirt) * 1.04f, snow, p.snow * 0.6f);
            // 装饰植被调色板
            Vector4[] pal = new Vector4[8];
            pal[PalBroadA] = VisualConfig.C(p.broadleafA);
            pal[PalBroadB] = VisualConfig.C(p.broadleafB);
            pal[PalConifer] = VisualConfig.C(p.conifer);
            pal[PalShrub] = VisualConfig.C(p.shrub);
            pal[PalDead] = VisualConfig.C(p.deadwood);
            pal[PalCanopyA] = VisualConfig.C(p.canopyA);
            pal[PalCanopyB] = VisualConfig.C(p.canopyB);
            pal[7] = VisualConfig.C(p.treeFar);
            _foliageMat.SetVectorArray("_Pal", pal);
            if (_trees != null && _trees.Available) _trees.SetSeason(p, snow, _season == Season.Winter, _season == Season.Autumn, VisualConfig.C(_cfg.trees.coreTint));
            _foliageMat.SetFloat("_Snow", p.snow > 0 ? Mathf.Clamp01(p.snow * 1.25f) : 0f);
        }

        /// <summary>
        /// 暖光窗户：只按聚落级事实（Player 层的燃料库存档位 + 日历季节）。秋冬且燃料档位不是"空"时，所有房屋窗户发暖光；否则都暗。
        /// Core 的取暖是全聚落统一的，没有逐户状态，所以不做逐户差异。012：炊烟、地面暖色光晕用同一个条件。
        /// </summary>
        private void ApplyWindows()
        {
            bool heatingSeason = _season == Season.Autumn || _season == Season.Winter;
            _windowsLit = heatingSeason && _fuelBand > StoragePlayerView.BandEmpty;
            _windowMat.color = _windowsLit ? VisualConfig.C(_cfg.windowLit) : VisualConfig.C(_cfg.windowDark);
            if (_smoke != null) _smoke.SetActive(_windowsLit);
            if (_warmRoot != null) _warmRoot.SetActive(_windowsLit);   // 016 阶段 4：窗户光晕与篝火火苗，同一个条件
        }

        /// <summary>016 阶段 4：某种瓦片材质对应的冬季材质（瓦片贴图与瓦色照旧，加不完整的积雪）。</summary>
        private Material RoofSnowFor(Material tiles, float amount, Color snow)
        {
            if (_roofSnowShader == null) return _roofSnowMat;
            Material m;
            if (!_roofSnowFor.TryGetValue(tiles, out m))
            {
                m = new Material(_roofSnowShader);
                m.name = tiles.name + " (snow)";
                m.mainTexture = tiles.mainTexture;
                m.mainTextureScale = tiles.mainTextureScale;
                m.mainTextureOffset = tiles.mainTextureOffset;
                m.SetColor("_Color", tiles.color);
                _roofSnowFor[tiles] = m;
            }
            m.SetColor("_SnowColor", Color.Lerp(snow, new Color(0.80f, 0.84f, 0.92f), 0.25f));   // 屋顶的雪比地上略灰蓝一点，和地面的雪分得开
            m.SetFloat("_Snow", Mathf.Clamp01(amount * 1.1f));
            m.SetFloat("_Eave", _cfg.roofSnow.eave);
            m.SetFloat("_Ridge", _cfg.roofSnow.ridge);
            return m;
        }

        // ---------- 016 阶段 4：暖光（窗户光晕、篝火）----------

        private static readonly Dictionary<Mesh, List<Vector3>> _windowCenters = new Dictionary<Mesh, List<Vector3>>();

        private static int FindRoot(int[] parent, int x)
        {
            while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; }
            return x;
        }

        private static void Unite(int[] parent, int a, int b)
        {
            a = FindRoot(parent, a); b = FindRoot(parent, b);
            if (a != b) parent[a] = b;
        }

        /// <summary>一个窗玻璃网格里每扇窗的中心（按三角形相连、且位置相同的顶点算同一扇窗；本地坐标）。</summary>
        private static List<Vector3> WindowCenters(Mesh m)
        {
            List<Vector3> res;
            if (_windowCenters.TryGetValue(m, out res)) return res;
            res = new List<Vector3>();
            Vector3[] v = m.vertices;
            int[] t = m.triangles;
            int[] parent = new int[v.Length];
            for (int i = 0; i < v.Length; i++) parent[i] = i;
            for (int i = 0; i + 2 < t.Length; i += 3) { Unite(parent, t[i], t[i + 1]); Unite(parent, t[i + 1], t[i + 2]); }
            Dictionary<Vector3Int, int> byPos = new Dictionary<Vector3Int, int>();
            for (int i = 0; i < v.Length; i++)
            {
                Vector3Int k = new Vector3Int(Mathf.RoundToInt(v[i].x * 100f), Mathf.RoundToInt(v[i].y * 100f), Mathf.RoundToInt(v[i].z * 100f));
                int o;
                if (byPos.TryGetValue(k, out o)) Unite(parent, i, o); else byPos[k] = i;
            }
            Dictionary<int, Vector4> sum = new Dictionary<int, Vector4>();
            for (int i = 0; i < v.Length; i++)
            {
                int r = FindRoot(parent, i);
                Vector4 a;
                sum.TryGetValue(r, out a);
                sum[r] = a + new Vector4(v[i].x, v[i].y, v[i].z, 1f);
            }
            foreach (Vector4 a in sum.Values) if (a.w > 0f) res.Add(new Vector3(a.x / a.w, a.y / a.w, a.z / a.w));
            res.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y != b.y ? a.y.CompareTo(b.y) : a.z.CompareTo(b.z));
            _windowCenters[m] = res;
            return res;
        }

        /// <summary>房屋每扇窗外 0.45 m 处记一个光晕点（沿"窗中心 − 建筑中心"的水平方向外移）。</summary>
        private void AddWindowSpots(Mesh glass, Transform building)
        {
            foreach (Vector3 lc in WindowCenters(glass))
            {
                Vector3 out0 = new Vector3(lc.x, 0f, lc.z);
                out0 = out0.sqrMagnitude < 1e-4f ? Vector3.forward : out0.normalized;
                _windowGlowSpots.Add(building.TransformPoint(lc + out0 * 0.45f));
            }
        }

        private void GlowQuad(List<Vector3> v, List<Vector2> uv, List<Vector4> info, List<int> tris, Vector3 p, float meters, float minPx, float seed, float strength)
        {
            int b = v.Count;
            v.Add(p); v.Add(p); v.Add(p); v.Add(p);
            uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(1, 0)); uv.Add(new Vector2(0, 1)); uv.Add(new Vector2(1, 1));
            Vector4 inf = new Vector4(meters, minPx, seed, strength);
            info.Add(inf); info.Add(inf); info.Add(inf); info.Add(inf);
            tris.Add(b); tris.Add(b + 2); tris.Add(b + 1); tris.Add(b + 1); tris.Add(b + 2); tris.Add(b + 3);
        }

        /// <summary>
        /// 016 阶段 4：中心空地的篝火（石圈 + 交叉木柴，常在；火苗与光晕只在暖窗亮时出现）与所有亮窗的光晕。
        /// 篝火位置：从中心空地中心往外按（种子，角度）找第一个不压路、不压建筑、不下水的点（确定性，不进存档）。
        /// 光晕是一张合并网格（Weitian/Glow，加色），随 ApplyWindows 一起亮灭；没有着色器时不画光晕（窗户本身仍是暖色）。
        /// 项目里没有昼夜系统，所以"傍晚"不单独处理：与 012 的暖窗同一个条件（秋冬且燃料档位不为空）。
        /// </summary>
        private void BuildWarmLights()
        {
            VisualConfig.WarmLight wl = _cfg.warmLight;
            Vector3 c = CellCenter(_world.CenterCell);
            // 由内向外按圈找（中心格常有建筑，所以一直找到空地外沿 + 4 m）
            float maxR = Mathf.Max(2f, _cfg.dirtRing.plazaRadius + 4f);
            for (int ring = 0; ring <= 10 && !_hasFire; ring++)
                for (int i = 0; i < 16 && !_hasFire; i++)
                {
                    float r = maxR * ring / 10f;
                    float ang = (i / 16f + Hash01(ring, i, 431) * 0.06f) * Mathf.PI * 2f;
                    float x = c.x + Mathf.Cos(ang) * r, z = c.z + Mathf.Sin(ang) * r;
                    if (NearRoad(x, z, 1.6f) || NearAnyBuilding(x, z, 2.0f) || NearWater(x, z, 3f) || NearPlazaProp(x, z, 2.6f)) continue;
                    _firePos = new Vector3(x, 0f, z);
                    _hasFire = true;
                }
            if (!_hasFire) Debug.LogWarning("Weitian: no free spot for the plaza fire");
            if (_hasFire)
            {
                VisualMeshes.MergedBuilder stones = new VisualMeshes.MergedBuilder(), logs = new VisualMeshes.MergedBuilder();
                for (int k = 0; k < 9; k++)
                {
                    float a = k / 9f * Mathf.PI * 2f + Hash01(k, 3, 433) * 0.3f;
                    Vector3 sp = _firePos + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.95f;
                    float sz = 0.16f + 0.08f * Hash01(k, 5, 435);
                    stones.AddEllipsoid(sp + Vector3.up * sz * 0.5f, new Vector3(sz * 1.3f, sz, sz * 1.1f), Hash01(k, 7, 437), 0f);
                }
                for (int k = 0; k < 4; k++)
                {
                    float a = k / 4f * Mathf.PI + 0.4f;
                    Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.55f;
                    logs.AddPrism(_firePos - d + Vector3.up * 0.12f, _firePos + d + Vector3.up * (0.12f + 0.08f * (k % 2)), 0.08f, 6);
                }
                GameObject pit = new GameObject("Fire pit (presentation)");
                pit.transform.SetParent(_objectsRoot, false);
                FirePitPart(pit.transform, "Fire stones", stones, new Color(0.46f, 0.44f, 0.42f));
                FirePitPart(pit.transform, "Fire logs", logs, new Color(0.24f, 0.16f, 0.10f));
            }

            Shader gs = Resources.Load<Shader>("WeitianGlow");
            if (gs == null || !gs.isSupported) { Debug.LogWarning("WeitianGlow shader missing; warm window halos disabled"); return; }
            List<Vector3> v = new List<Vector3>();
            List<Vector2> uv = new List<Vector2>();
            List<Vector4> info = new List<Vector4>();
            List<int> tris = new List<int>();
            for (int i = 0; i < _windowGlowSpots.Count; i++)
                GlowQuad(v, uv, info, tris, _windowGlowSpots[i], wl.windowGlowMeters, wl.minPixels, Hash01(i, 11, 439), wl.windowGlowOpacity);
            _windowGlowCount = _windowGlowSpots.Count;
            if (_hasFire)
            {
                GlowQuad(v, uv, info, tris, _firePos + Vector3.up * 0.9f, wl.fireGlowMeters, wl.minPixels * 2.2f, 0.37f, 0.4f);   // 大片暖光
                GlowQuad(v, uv, info, tris, _firePos + Vector3.up * 0.55f, 0.9f, wl.minPixels * 0.9f, 0.71f, 1.1f);               // 火苗
                GlowQuad(v, uv, info, tris, _firePos + Vector3.up * 0.4f, 0.45f, wl.minPixels * 0.5f, 0.13f, 1.5f);               // 火心
            }
            if (v.Count == 0) return;
            Mesh m = new Mesh();
            m.name = "Warm light halos";
            m.SetVertices(v);
            m.SetUVs(0, uv);
            m.SetUVs(1, info);
            m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            Bounds bb = m.bounds;
            bb.Expand(60f);   // 顶点都在光晕中心；面片在着色器里展开，包围盒要放大，免得被错误剔除
            m.bounds = bb;
            _warmRoot = new GameObject("Warm lights (presentation)");
            _warmRoot.transform.SetParent(_objectsRoot, false);
            _warmRoot.AddComponent<MeshFilter>().sharedMesh = m;
            MeshRenderer mr = _warmRoot.AddComponent<MeshRenderer>();
            Material gm = new Material(gs);
            gm.SetColor("_Color", VisualConfig.C(wl.color));
            mr.sharedMaterial = gm;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            _warmRoot.SetActive(false);
        }

        private bool NearPlazaProp(float x, float z, float margin)
        {
            foreach (Vector3 p in _plazaPropSpots) if ((p.x - x) * (p.x - x) + (p.z - z) * (p.z - z) < margin * margin) return true;
            return false;
        }

        private void FirePitPart(Transform parent, string name, VisualMeshes.MergedBuilder b, Color color)
        {
            if (b.VertexCount == 0) return;
            GameObject g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.AddComponent<MeshFilter>().sharedMesh = b.Build(name);
            MeshRenderer mr = g.AddComponent<MeshRenderer>();
            Material m = new Material(PlaceholderWorld.Base());   // 016 阶段 4.1：哑光（共用的占位材质有高光，石头像金属球）
            m.color = color;
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.05f);
            mr.sharedMaterial = m;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        }

        private void BuildLight()
        {
            Light existing = FindAnyObjectByType<Light>();
            if (existing != null && existing.type == LightType.Directional) _sun = existing;
            else
            {
                GameObject sun = new GameObject("Sun");
                sun.transform.SetParent(_root, false);
                _sun = sun.AddComponent<Light>();
                _sun.type = LightType.Directional;
            }
            _sun.shadows = LightShadows.Soft;
            _shadowsOn = true;
            _sun.shadowStrength = _cfg.shadowStrength;
            _sun.transform.rotation = Quaternion.Euler(42f, -35f, 0f);
            QualitySettings.shadowDistance = _cfg.shadowDistance;
            QualitySettings.shadowCascades = Mathf.Clamp(_cfg.shadows.cascades, 1, 4);
        }

        /// <summary>012：阴影距离随相机高度；相机很高时阴影距离内没有物体，干脆关闭阴影（画面相同，省掉阴影贴图与屏幕阴影两遍）。</summary>
        private void UpdateShadows(float h)
        {
            if (_sun == null) return;
            VisualConfig.Shadows s = _cfg.shadows;
            QualitySettings.shadowDistance = Mathf.Clamp(h * s.distancePerHeight, s.minDistance, s.maxDistance);
            float off = ScaledHeight(s.offAboveHeight);   // 015：关阴影的相机高度是按 50 m 格距调的（「拉远」时用烘焙阴影），随显示格距换算
            bool on = _shadowsOn ? h <= off : h < off * 0.92f;   // 一点滞后，避免在临界高度来回切换
            if (on != _shadowsOn)
            {
                _shadowsOn = on;
                _sun.shadows = on ? LightShadows.Soft : LightShadows.None;
                _lodDirty = true;
            }
            bool baked = !on && s.bakedStrength > 0f;
            if (baked != _bakedShadows) { _bakedShadows = baked; _shownDay = -1; }   // 地面贴图里的阴影只在实时阴影关闭时画（避免重复变暗）；下一帧重画
        }

        // ---------- 地面 ----------

        private void BuildGround()
        {
            int w = _world.Width, h = _world.Height;
            float size = _cs;
            int pw = w * PixelsPerCell, ph = h * PixelsPerCell;
            _groundTexture = new Texture2D(pw, ph, TextureFormat.RGBA32, true);
            _groundTexture.filterMode = FilterMode.Trilinear;
            _groundTexture.wrapMode = TextureWrapMode.Clamp;
            _groundTexture.anisoLevel = 8;
            BuildNoise(pw, ph);

            Mesh mesh = new Mesh();
            mesh.vertices = new[] { new Vector3(0, 0, 0), new Vector3(w * size, 0, 0), new Vector3(0, 0, h * size), new Vector3(w * size, 0, h * size) };
            mesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
            mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            mesh.RecalculateNormals();
            GameObject ground = new GameObject("Ground");
            ground.transform.SetParent(_root, false);
            ground.AddComponent<MeshFilter>().sharedMesh = mesh;
            // 015：地面着色器加近景细节（Resources/WeitianGround.shader）；缺着色器时回退到 012 的 Standard 地面
            Shader gs = Resources.Load<Shader>("WeitianGround");
            if (gs == null) gs = Shader.Find("Weitian/Ground");
            Material mat = gs != null && gs.isSupported ? new Material(gs) : new Material(PlaceholderWorld.Base());
            mat.mainTexture = _groundTexture;
            mat.color = Color.white;
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.02f);
            // 016：Poly Haven（CC0）草地、泥土、泥路纹理；缺纹理时回退到 012 的 Standard 地面（泥土画进底色）
            Texture2D gTex = Resources.Load<Texture2D>("Ground/leafy_grass_diff_2k"), dTex = Resources.Load<Texture2D>("Ground/dirt_aerial_02_diff_2k"), pTex = Resources.Load<Texture2D>("Ground/grass_path_2_diff_2k");
            _groundShaderOk = mat.HasProperty("_MaskTex") && gTex != null && dTex != null && pTex != null;
            if (_groundShaderOk)
            {
                VisualConfig.GroundDetail gd = _cfg.groundDetail;
                _maskTexture = new Texture2D(pw, ph, TextureFormat.RGBA32, true);
                _maskTexture.filterMode = FilterMode.Trilinear;
                _maskTexture.wrapMode = TextureWrapMode.Clamp;
                _maskTexture.anisoLevel = 8;
                mat.SetTexture("_MaskTex", _maskTexture);
                mat.SetTexture("_GrassTex", gTex); mat.SetTexture("_DirtTex", dTex); mat.SetTexture("_PathTex", pTex);
                bool lin = QualitySettings.activeColorSpace == ColorSpace.Linear;
                mat.SetColor("_GrassAvg", Avg(gd.grassAvg, lin)); mat.SetColor("_DirtAvg", Avg(gd.dirtAvg, lin)); mat.SetColor("_PathAvg", Avg(gd.pathAvg, lin));
                mat.SetVector("_Tiles", new Vector4(gd.grassMeters, gd.dirtMeters, gd.pathMeters, gd.macroMeters));
                mat.SetVector("_Strength", new Vector4(gd.grassStrength, gd.dirtStrength, gd.pathStrength, gd.macroStrength));
                mat.SetVector("_Fade", new Vector4(gd.fadeNear, gd.fadeFar, 0f, 0f));
                mat.SetColor("_GlowColor", VisualConfig.C(_cfg.glow.color));
                _groundDetailOn = true;
            }
            _groundMat = mat;
            MeshRenderer gr = ground.AddComponent<MeshRenderer>();
            gr.sharedMaterial = mat;
            gr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;   // 012：地面只接收阴影
            ground.AddComponent<MeshCollider>().sharedMesh = mesh;
            ground.AddComponent<WorldSelectable>().SetGround();

            // 地图外围的地面（只显示，不可点选）：012 起一直铺到远景林冠的尽头，任何视角都不露出背景
            float skirt = Mathf.Max(_cfg.forest.skirtCells * size + 400f, _cfg.edge.extentMeters);
            // 012：只铺地图外的一圈（四个长条），不在地图下面重复绘制
            float W = w * size, Hh = h * size, y0 = -0.08f;
            Vector3[] sv = new Vector3[16];
            int[] st = new int[24];
            Rect[] strips = { new Rect(-skirt, -skirt, W + 2 * skirt, skirt), new Rect(-skirt, Hh, W + 2 * skirt, skirt), new Rect(-skirt, 0, skirt, Hh), new Rect(W, 0, skirt, Hh) };
            for (int k = 0; k < 4; k++)
            {
                Rect r = strips[k];
                sv[k * 4] = new Vector3(r.xMin, y0, r.yMin); sv[k * 4 + 1] = new Vector3(r.xMax, y0, r.yMin);
                sv[k * 4 + 2] = new Vector3(r.xMin, y0, r.yMax); sv[k * 4 + 3] = new Vector3(r.xMax, y0, r.yMax);
                int[] q = { 0, 2, 1, 2, 3, 1 };
                for (int i = 0; i < 6; i++) st[k * 6 + i] = k * 4 + q[i];
            }
            Mesh sm = new Mesh();
            sm.vertices = sv;
            sm.triangles = st;
            sm.RecalculateNormals();
            GameObject sg = new GameObject("Ground skirt (presentation)");
            sg.transform.SetParent(_root, false);
            sg.AddComponent<MeshFilter>().sharedMesh = sm;
            MeshRenderer sr = sg.AddComponent<MeshRenderer>();
            sr.sharedMaterial = _groundSkirtMat;
            sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>地面噪声：粗（每 8 像素一个格点、平滑插值）+ 细（逐像素），由（种子，坐标）确定。</summary>
        private void BuildNoise(int pw, int ph)
        {
            _noise = new float[pw * ph];
            const int step = 8;
            int gw = pw / step + 2, gh = ph / step + 2;
            float[] grid = new float[gw * gh];
            for (int y = 0; y < gh; y++) for (int x = 0; x < gw; x++) grid[y * gw + x] = Hash01(x, y, 11);
            for (int y = 0; y < ph; y++)
                for (int x = 0; x < pw; x++)
                {
                    float fx = (float)x / step, fy = (float)y / step;
                    int x0 = (int)fx, y0 = (int)fy;
                    float tx = fx - x0, ty = fy - y0;
                    tx = tx * tx * (3 - 2 * tx); ty = ty * ty * (3 - 2 * ty);
                    float a = Mathf.Lerp(grid[y0 * gw + x0], grid[y0 * gw + x0 + 1], tx);
                    float b = Mathf.Lerp(grid[(y0 + 1) * gw + x0], grid[(y0 + 1) * gw + x0 + 1], tx);
                    float coarse = Mathf.Lerp(a, b, ty);
                    float fine = Hash01(x, y, 23);
                    _noise[y * pw + x] = (coarse - 0.5f) * 0.55f + (fine - 0.5f) * 0.45f;
                }
        }

        /// <summary>012 暖色光晕的地面遮罩：每座房屋周围一个柔和的圆（一次算好，亮灭时只是乘上强度）。</summary>
        private void BuildGlowMask()
        {
            int pw = _world.Width * PixelsPerCell, ph = _world.Height * PixelsPerCell;
            _glowMask = new float[pw * ph];
            float pxPerM = PixelsPerCell / _cs;
            float r = _cfg.glow.radiusMeters * _k * pxPerM;   // 015：光晕按聚落间距调过，随显示格距缩放
            int ri = Mathf.CeilToInt(r);
            foreach (Vector3 p in _housePositions)
            {
                int cx = Mathf.RoundToInt(p.x * pxPerM), cy = Mathf.RoundToInt(p.z * pxPerM);
                for (int y = Mathf.Max(0, cy - ri); y <= Mathf.Min(ph - 1, cy + ri); y++)
                    for (int x = Mathf.Max(0, cx - ri); x <= Mathf.Min(pw - 1, cx + ri); x++)
                    {
                        float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) / r;
                        if (d >= 1f) continue;
                        float k = (1f - d) * (1f - d);
                        int i = y * pw + x;
                        _glowMask[i] = Mathf.Min(1f, _glowMask[i] + k);
                    }
            }
            // 016 阶段 4：篝火周围一圈更亮的暖色地面（同一张遮罩，亮灭条件相同）
            if (_hasFire)
            {
                float fr = _cfg.warmLight.fireGroundRadius * pxPerM;
                int fri = Mathf.CeilToInt(fr);
                int fx = Mathf.RoundToInt(_firePos.x * pxPerM), fy = Mathf.RoundToInt(_firePos.z * pxPerM);
                for (int y = Mathf.Max(0, fy - fri); y <= Mathf.Min(ph - 1, fy + fri); y++)
                    for (int x = Mathf.Max(0, fx - fri); x <= Mathf.Min(pw - 1, fx + fri); x++)
                    {
                        float d = Mathf.Sqrt((x - fx) * (x - fx) + (y - fy) * (y - fy)) / fr;
                        if (d >= 1f) continue;
                        int i = y * pw + x;
                        _glowMask[i] = Mathf.Min(1f, _glowMask[i] + (1f - d) * (1f - d) * _cfg.warmLight.fireGroundStrength * 3f);
                    }
            }
        }

        /// <summary>
        /// 012 烘进地面贴图的阴影（相机较高、实时阴影关闭时使用）：每棵地图内的树和每座建筑一个柔和的影子，
        /// 按太阳方向偏移（与实时阴影同一个太阳角度）。只用于显示，一次算好。
        /// </summary>
        private void BuildShadowMask()
        {
            int pw = _world.Width * PixelsPerCell, ph = _world.Height * PixelsPerCell;
            _shadowMask = new float[pw * ph];
            float pxPerM = PixelsPerCell / _cs;
            Vector3 L = Quaternion.Euler(42f, -35f, 0f) * Vector3.forward;
            Vector2 per = new Vector2(L.x, L.z) / Mathf.Max(0.05f, -L.y);
            Vector2 dir = new Vector2(L.x, L.z).normalized;
            foreach (Vector4 st in _shadowStamps)
            {
                float cx = (st.x + per.x * st.z) * pxPerM, cy = (st.y + per.y * st.z) * pxPerM;
                float r = Mathf.Max(1.2f, st.w * pxPerM * _cfg.shadows.bakedRadius);
                float stretch = Mathf.Max(1f, _cfg.shadows.bakedStretch);
                int ri = Mathf.CeilToInt(r * stretch + 1f);
                int icx = Mathf.RoundToInt(cx), icy = Mathf.RoundToInt(cy);
                for (int y = Mathf.Max(0, icy - ri); y <= Mathf.Min(ph - 1, icy + ri); y++)
                    for (int x = Mathf.Max(0, icx - ri); x <= Mathf.Min(pw - 1, icx + ri); x++)
                    {
                        float ox = x + 0.5f - cx, oy = y + 0.5f - cy;
                        float along = ox * dir.x + oy * dir.y, across = -ox * dir.y + oy * dir.x;
                        float d = Mathf.Sqrt(along * along / (stretch * stretch) + across * across) / r;
                        if (d >= 1f) continue;
                        float k = 1f - Smooth(0.45f, 1f, d);
                        int i = y * pw + x;
                        if (k > _shadowMask[i]) _shadowMask[i] = k;
                    }
            }
        }

        private void PaintGround()
        {
            int w = _world.Width, h = _world.Height;
            int pw = w * PixelsPerCell, ph = h * PixelsPerCell;
            VisualConfig.SeasonPalette p = _cfg.For(_season);
            Color[] land = new Color[w * h];
            float[] water = new float[w * h];
            Color[] waterCol = new Color[w * h];
            for (int c = 0; c < w * h; c++)
            {
                land[c] = LandColor(c, p);
                bool isWater = _world.IsWater(c);
                water[c] = isWater ? 1f : 0f;
                waterCol[c] = _world.TerrainClassAt(c) == TerrainClass.River || _world.WaterDepthMmAt(c) > 500 ? VisualConfig.C(p.waterDeep) : VisualConfig.C(p.water);
            }
            Color bank = VisualConfig.C(p.bank);
            Color32[] pixels = new Color32[pw * ph];
            Color32[] maskPx = _groundShaderOk ? new Color32[pw * ph] : null;
            float amp = _cfg.groundNoise;
            // 015：岸线离陆地格中心至少 6.5 m（建筑半边最长 4.9 m），50 m 格距时与 012 相同（0.25 格）；最多到格边
            float shoreT = Mathf.Clamp(6.5f / _cs, 0.25f, 0.5f);
            float glow = _windowsLit && _glowMask != null ? _cfg.glow.strength : 0f;
            float shadowK = _bakedShadows && _shadowMask != null ? _cfg.shadows.bakedStrength : 0f;
            Color glowCol = VisualConfig.C(_cfg.glow.color);
            float dirtK = _dirtMask != null ? _cfg.dirtRing.strength : 0f;
            Color dirtColor = Color.Lerp(VisualConfig.C(_cfg.dirt) * 0.98f, VisualConfig.C(_cfg.snowColor) * 0.92f, p.snow * 0.5f);
            for (int y = 0; y < ph; y++)
            {
                float cy = (y + 0.5f) / PixelsPerCell - 0.5f;
                int y0 = Mathf.Clamp(Mathf.FloorToInt(cy), 0, h - 1), y1 = Mathf.Clamp(y0 + 1, 0, h - 1);
                float ty = Mathf.Clamp01(cy - Mathf.Floor(cy));
                for (int x = 0; x < pw; x++)
                {
                    float cx = (x + 0.5f) / PixelsPerCell - 0.5f;
                    int x0 = Mathf.Clamp(Mathf.FloorToInt(cx), 0, w - 1), x1 = Mathf.Clamp(x0 + 1, 0, w - 1);
                    float tx = Mathf.Clamp01(cx - Mathf.Floor(cx));
                    int c00 = y0 * w + x0, c10 = y0 * w + x1, c01 = y1 * w + x0, c11 = y1 * w + x1;
                    Color l = Color.Lerp(Color.Lerp(land[c00], land[c10], tx), Color.Lerp(land[c01], land[c11], tx), ty);
                    float wv = Mathf.Lerp(Mathf.Lerp(water[c00], water[c10], tx), Mathf.Lerp(water[c01], water[c11], tx), ty);
                    Color wc = Color.Lerp(Color.Lerp(waterCol[c00], waterCol[c10], tx), Color.Lerp(waterCol[c01], waterCol[c11], tx), ty);
                    float n = _noise[y * pw + x];
                    Color col;
                    float shore = Smooth(shoreT - 0.05f, shoreT + 0.05f, wv);
                    float bankW = Smooth(shoreT - 0.15f, shoreT - 0.06f, wv) * (1f - shore);
                    Color edge = Color.Lerp(l, bank, bankW * 0.8f);
                    col = shore <= 0f ? edge * (1f + n * amp * 2f) : Color.Lerp(edge * (1f + n * amp * 1.5f), wc * (1f + n * amp * 0.3f), shore);
                    if (_groundShaderOk)
                    {
                        int pi = y * pw + x;
                        float sh = shadowK > 0f ? 1f - _shadowMask[pi] * shadowK * (1f - shore * 0.5f) : 1f;
                        float gl = glow > 0f ? Mathf.Clamp01(_glowMask[pi] * glow * (1f - shore) * 2.2f) : 0f;
                        col.a = 1f - shore;
                        pixels[pi] = col;
                        maskPx[pi] = new Color(_dirtMask != null ? _dirtMask[pi] * dirtK : 0f, _roadMask != null ? _roadMask[pi] * dirtK : 0f, sh, gl);
                        continue;
                    }
                    if (dirtK > 0f)
                    {
                        float dm = _dirtMask[y * pw + x] * dirtK * (1f - shore);
                        if (dm > 0f) col = Color.Lerp(col, dirtColor * (1f + n * amp * 3f), dm);
                    }
                    if (shadowK > 0f) col *= 1f - _shadowMask[y * pw + x] * shadowK * (1f - shore * 0.5f);
                    if (glow > 0f)
                    {
                        float g = _glowMask[y * pw + x] * glow * (1f - shore);
                        if (g > 0f) col = Color.Lerp(col, new Color(col.r * glowCol.r * 1.25f, col.g * glowCol.g * 1.25f, col.b * glowCol.b * 1.25f), g * 2.2f) + glowCol * g * 0.35f;
                    }
                    col.a = 1f - shore;   // 015：alpha = 陆地系数，地面细节只加在陆地上
                    pixels[y * pw + x] = col;
                }
            }
            _groundTexture.SetPixels32(pixels);
            _groundTexture.Apply(true);
            if (_groundShaderOk)
            {
                _maskTexture.SetPixels32(maskPx);
                _maskTexture.Apply(true);
                _groundMat.SetColor("_DirtColor", dirtColor);
                _groundMat.SetFloat("_Snow", p.snow);
            }
        }

        /// <summary>着色器意义上的 smoothstep（注意：Unity 的 Mathf.SmoothStep 是在两个值之间插值，不是这个）。</summary>
        private static float Smooth(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        private Color LandColor(int cell, VisualConfig.SeasonPalette p)
        {
            Color baseColor;
            switch (_world.TerrainClassAt(cell))
            {
                case TerrainClass.Floodplain: baseColor = VisualConfig.C(p.floodplain); break;
                case TerrainClass.Terrace: baseColor = VisualConfig.C(p.terrace); break;
                case TerrainClass.Forest: baseColor = VisualConfig.C(p.forestGround); break;
                case TerrainClass.Hills: baseColor = VisualConfig.C(p.hills); break;
                default: baseColor = VisualConfig.C(p.terrace); break;
            }
            float veg = _world.VegetationAt(cell) / 1000f;
            float shade = 0.90f + 0.10f * veg;
            return new Color(baseColor.r * shade, baseColor.g * shade, baseColor.b * shade, 1f);
        }

        // ---------- 道路（表现层夹具；只改画法，不改路径格）----------

        /// <summary>
        /// 015：道路画进地面贴图（泥土色、边缘按噪声渐变到草地），不再是硬边的带子；中心空地也画进去（不规则的一块），不再是圆盘。
        /// 路线仍是 WorldView.Roads 的格子序列，只改画法：起点在中心建筑外沿；经过有建筑的格时绕开建筑脚印（拐弯走格角、直行走靠相机一侧的格边）；
        /// 终点停在建筑门前（门的位置来自模型模板，与 BuildModelShape 一致）。只用于显示。
        /// </summary>
        private void BuildRoads()
        {
            Dictionary<int, int> buildingAt = new Dictionary<int, int>();
            IList<WorldObject> objs = _world.Objects;
            for (int i = 0; i < objs.Count; i++) if (objs[i].Kind != WorldObjectKind.Field && !buildingAt.ContainsKey(objs[i].Cell)) buildingAt[objs[i].Cell] = i;
            float half = _cs * 0.5f;
            foreach (int[] road in _world.Roads)
            {
                if (road.Length < 2) continue;
                List<Vector3> pts = new List<Vector3>();
                Vector3 c0 = CellCenter(road[0]), c1 = CellCenter(road[1]);
                pts.Add(buildingAt.ContainsKey(road[0]) ? c0 + (c1 - c0).normalized * Mathf.Min(half, _cfg.dirtRing.plazaRadius) : c0);
                for (int i = 1; i + 1 < road.Length; i++)
                {
                    Vector3 c = CellCenter(road[i]);
                    if (!buildingAt.ContainsKey(road[i])) { pts.Add(c); continue; }
                    Vector3 e = (c - CellCenter(road[i - 1])).normalized, x = (CellCenter(road[i + 1]) - c).normalized;
                    if (Vector3.Dot(e, x) < 0.5f) pts.Add(c + (-e + x) * half);
                    else
                    {
                        Vector3 side = new Vector3(e.z, 0f, -e.x);
                        if (side.z > 0f || (Mathf.Approximately(side.z, 0f) && side.x > 0f)) side = -side;
                        pts.Add(c + (side - e) * half);
                        pts.Add(c + (side + e) * half);
                    }
                }
                int last = road[road.Length - 1];
                Vector3 cl = CellCenter(last);
                int obj;
                Vector4 door;
                if (buildingAt.TryGetValue(last, out obj) && _doors.TryGetValue(obj, out door))
                {
                    Vector3 d = new Vector3(door.x, 0f, door.y), outward = new Vector3(door.z, 0f, door.w);
                    Vector3 approach = d + outward * 3f;
                    Vector3 prev = pts[pts.Count - 1];
                    Vector3 bpos = ObjectPositionByIndex(obj);
                    // 来路在建筑背面或侧面：先绕到门前那一侧（走建筑外接圆外的拐点）
                    if (Vector3.Dot(prev - bpos, outward) < 2f)
                    {
                        Vector3 lat = new Vector3(outward.z, 0f, -outward.x);
                        if (Vector3.Dot(prev - bpos, lat) < 0f) lat = -lat;
                        float r = BuildingRadius(obj) + 2.5f;
                        pts.Add(bpos + lat * r);
                        pts.Add(bpos + (lat + outward) * (r * 0.75f));
                    }
                    pts.Add(approach);
                    pts.Add(d);
                }
                else pts.Add(buildingAt.ContainsKey(last) ? cl - (cl - pts[pts.Count - 1]).normalized * Mathf.Min(half, 7f) : cl);
                List<Vector3> smooth = VisualMeshes.Chaikin(pts, 2);
                for (int k = 0; k + 1 < smooth.Count; k++) _roadSegs.Add(new Vector4(smooth[k].x, smooth[k].z, smooth[k + 1].x, smooth[k + 1].z));
            }
            // 中心空地：不规则的一块泥土（画进地面贴图）
            Vector3 plaza = CellCenter(_world.CenterCell);
            _dirtStamps.Add(new Vector4(plaza.x, plaza.z, _cfg.dirtRing.plazaRadius * 1.25f, 1f));
        }

        /// <summary>015：每座模型建筑的门：(门外 1.8 m 处的 x, z, 朝外方向 x, z)，按对象序号。</summary>
        private readonly Dictionary<int, Vector4> _doors = new Dictionary<int, Vector4>();
        private readonly Dictionary<int, Vector3> _objectByIndex = new Dictionary<int, Vector3>();   // (x, z, 外接半径)

        private Vector3 ObjectPositionByIndex(int index) { Vector3 v; return _objectByIndex.TryGetValue(index, out v) ? new Vector3(v.x, 0f, v.y) : Vector3.zero; }
        private float BuildingRadius(int index) { Vector3 v; return _objectByIndex.TryGetValue(index, out v) ? v.z : 6f; }

        // ---------- 建筑、农田、工作点（来自 Core）----------

        private static readonly Vector2[] Slots =
        {
            new Vector2(0, 0), new Vector2(-14, -12), new Vector2(14, -12), new Vector2(-14, 12), new Vector2(14, 12),
            new Vector2(0, -16), new Vector2(0, 16), new Vector2(-17, 0), new Vector2(17, 0)
        };

        private Transform _objectsRoot;

        private void BuildObjects()
        {
            _objectsRoot = new GameObject("Objects (from Core)").transform;
            _objectsRoot.SetParent(_root, false);
            Dictionary<int, int> perCell = new Dictionary<int, int>();
            bool haveBounds = false;
            IList<WorldObject> objects = _world.Objects;
            for (int i = 0; i < objects.Count; i++)
            {
                WorldObject o = objects[i];
                if (o.Kind == WorldObjectKind.Field) { BuildField(o, i); continue; }
                int slot;
                perCell.TryGetValue(o.Cell, out slot);
                perCell[o.Cell] = slot + 1;
                Vector2 off = Slots[slot % Slots.Length];
                Vector3 pos = CellCenter(o.Cell) + new Vector3(off.x, 0, off.y) * _k;   // 015：格内槽位是格子的比例位置
                // 踩出来的泥土圈（014：画进地面贴图，取代 012 的方块院落）；让建筑在远景里也能看出"这里有人住"
                _dirtStamps.Add(new Vector4(pos.x, pos.z, o.Kind == WorldObjectKind.House ? _cfg.dirtRing.houseRadius : _cfg.dirtRing.otherRadius, 1f));
                _objectPos[(long)o.Kind * 100000 + o.Id] = pos;
                GameObject go = BuildShape(o, pos, i);
                go.name = o.Label;
                float bs = o.Kind == WorldObjectKind.House ? 4.8f : o.Kind == WorldObjectKind.Storage ? 6.8f : 6f;
                _shadowStamps.Add(new Vector4(pos.x, pos.z, bs * 0.7f, bs));
                foreach (Collider c in go.GetComponentsInChildren<Collider>()) c.gameObject.AddComponent<WorldSelectable>().SetObject(i);
                _objectCount++;
                Bounds ob = new Bounds(pos, Vector3.zero);
                foreach (Renderer r in go.GetComponentsInChildren<Renderer>()) ob.Encapsulate(r.bounds);
                if (!haveBounds) { _settlementBounds = ob; haveBounds = true; } else _settlementBounds.Encapsulate(ob);
                float br = Mathf.Max(ob.extents.x, ob.extents.z) + 0.3f;
                _buildingSpots.Add(new Vector3(pos.x, pos.z, br));
                _objectByIndex[i] = new Vector3(pos.x, pos.z, br);
                _objectExtents[(long)o.Kind * 100000 + o.Id] = ob.extents;
            }
            if (!haveBounds) _settlementBounds = new Bounds(CellCenter(_world.CenterCell), new Vector3(10f, 5f, 10f));
        }

        private GameObject BuildShape(WorldObject o, Vector3 pos, int index)
        {
            if (_modelsOk)
            {
                GameObject model = BuildModelShape(o, pos, index);
                if (model != null) return model;
            }
            GameObject g = new GameObject();
            g.transform.SetParent(_objectsRoot, false);
            Transform t = g.transform;
            Color wall = VisualConfig.C(_cfg.wall), wood = new Color(0.46f, 0.33f, 0.21f);
            bool tile = Hash01(o.Cell, o.Id, 31) < 0.5f;
            switch (o.Kind)
            {
                case WorldObjectKind.House:
                    PlaceholderWorld.Block(PrimitiveType.Cube, t, pos, new Vector3(8f, 3.6f, 6f), wall, true);
                    Roof(t, pos + new Vector3(0, 3.6f, 0), 9.2f, 7.2f, 3.0f, tile ? VisualConfig.C(_cfg.roofTile) : VisualConfig.C(_cfg.roofThatch));
                    Windows(t, pos, 8f, 6f, 1.7f);
                    Chimney(t, pos + new Vector3(2.3f, 0, 1.2f), 3.6f + 1.6f);
                    _housePositions.Add(pos);
                    break;
                case WorldObjectKind.Storage:
                    PlaceholderWorld.Block(PrimitiveType.Cube, t, pos, new Vector3(12f, 4.5f, 8f), new Color(0.58f, 0.50f, 0.40f), true);
                    Roof(t, pos + new Vector3(0, 4.5f, 0), 13.2f, 9.2f, 2.4f, VisualConfig.C(_cfg.roofStorage));   // 012：仓库石板色、坡度更缓
                    PlaceholderWorld.Block(PrimitiveType.Cube, t, pos + new Vector3(8f, 0, -2f), new Vector3(2f, 2f, 2f), wood, true);
                    PlaceholderWorld.Block(PrimitiveType.Cube, t, pos + new Vector3(8f, 0, 1f), new Vector3(2f, 1.5f, 2f), wood, true);
                    break;
                default:
                    BuildWorkplace(o.Id, t, pos, wall, wood);
                    break;
            }
            return g;
        }

        private void Roof(Transform parent, Vector3 basePos, float width, float depth, float height, Color color)
        {
            GameObject r = new GameObject("Roof");
            r.transform.SetParent(parent, false);
            r.transform.position = basePos;
            r.AddComponent<MeshFilter>().sharedMesh = VisualMeshes.GableRoof(width, depth, height);
            MeshRenderer mr = r.AddComponent<MeshRenderer>();
            mr.sharedMaterial = PlaceholderWorld.Colored(color);
            BoxCollider bc = r.AddComponent<BoxCollider>();
            bc.center = new Vector3(0, height / 2f, 0);
            bc.size = new Vector3(width, height, depth);
            _roofs.Add(new KeyValuePair<Renderer, Color>(mr, color));
        }

        /// <summary>012：房屋烟囱（无碰撞体），记下顶端位置给炊烟用。</summary>
        private void Chimney(Transform parent, Vector3 basePos, float height)
        {
            GameObject c = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(c.GetComponent<Collider>());
            c.name = "Chimney";
            c.transform.SetParent(parent, false);
            c.transform.localScale = new Vector3(0.9f, height, 0.9f);
            c.transform.position = basePos + new Vector3(0, height / 2f, 0);
            c.GetComponent<Renderer>().sharedMaterial = _chimneyMat;
            _chimneyTops.Add(basePos + new Vector3(0, height + 0.3f, 0));
        }

        /// <summary>前后墙各两扇小窗（无碰撞体），共用一个窗户材质（聚落级燃料档位驱动）。</summary>
        private void Windows(Transform parent, Vector3 pos, float width, float depth, float y)
        {
            for (int side = -1; side <= 1; side += 2)
                for (int k = -1; k <= 1; k += 2)
                {
                    GameObject win = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Destroy(win.GetComponent<Collider>());
                    win.transform.SetParent(parent, false);
                    win.transform.position = pos + new Vector3(k * width * 0.24f, y, side * (depth / 2f + 0.02f));
                    win.transform.localScale = new Vector3(1.1f, 1.0f, 0.12f);
                    Renderer wr = win.GetComponent<Renderer>();
                    wr.sharedMaterial = _windowMat;
                    wr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    win.name = "Window";
                }
        }

        private void BuildWorkplace(int job, Transform t, Vector3 pos, Color wall, Color wood)
        {
            switch (job)
            {
                case Job.Farming:
                    PlaceholderWorld.Block(PrimitiveType.Cube, t, pos, new Vector3(9f, 3.8f, 7f), new Color(0.62f, 0.46f, 0.30f), true);
                    Roof(t, pos + new Vector3(0, 3.8f, 0), 10.2f, 8.2f, 3.4f, VisualConfig.C(_cfg.roofFarm));
                    PlaceholderWorld.Block(PrimitiveType.Cylinder, t, pos + new Vector3(8f, 0, 0), new Vector3(3f, 5f, 3f), VisualConfig.C(_cfg.roofThatch), true);
                    break;
                case Job.Forestry:
                    PlaceholderWorld.Block(PrimitiveType.Cube, t, pos + new Vector3(-4f, 0, 0), new Vector3(6f, 3.2f, 5f), wood, true);
                    Roof(t, pos + new Vector3(-4f, 3.2f, 0), 7f, 6f, 2.4f, VisualConfig.C(_cfg.roofForestry));
                    for (int i = 0; i < 4; i++)
                    {
                        GameObject log = PlaceholderWorld.Block(PrimitiveType.Cylinder, t, pos + new Vector3(5f, 0.6f + (i % 2) * 1.1f, -2f + i * 1.2f), new Vector3(1.1f, 7f, 1.1f), new Color(0.45f, 0.32f, 0.20f), true);
                        log.transform.rotation = Quaternion.Euler(0, 0, 90f);
                    }
                    break;
                case Job.Mining:
                    PlaceholderWorld.Block(PrimitiveType.Sphere, t, pos + new Vector3(-3f, -1f, 0), new Vector3(7f, 5f, 6f), new Color(0.55f, 0.55f, 0.52f), true);
                    PlaceholderWorld.Block(PrimitiveType.Sphere, t, pos + new Vector3(3f, -1f, 2f), new Vector3(5f, 4f, 5f), new Color(0.62f, 0.60f, 0.56f), true);
                    PlaceholderWorld.Block(PrimitiveType.Sphere, t, pos + new Vector3(1f, -1f, -4f), new Vector3(5f, 3f, 4f), new Color(0.64f, 0.48f, 0.36f), true);
                    break;
                default:
                    PlaceholderWorld.Block(PrimitiveType.Cube, t, pos, new Vector3(14f, 4.6f, 10f), wall, true);
                    Roof(t, pos + new Vector3(0, 4.6f, 0), 15.2f, 11.2f, 3.6f, VisualConfig.C(_cfg.roofWorkshop));
                    PlaceholderWorld.Block(PrimitiveType.Cylinder, t, pos + new Vector3(5f, 4.6f, 3f), new Vector3(1.4f, 5f, 1.4f), new Color(0.36f, 0.33f, 0.30f), true);
                    break;
            }
        }

        private void BuildField(WorldObject o, int index)
        {
            // 016：田块铺满整格；只在不挨着别的田格的一边留 1 m 田埂（地面），相邻田格在画面上连成一整块大长方形（只改画法，不改 Core 的田格）
            int fx = _world.CellX(o.Cell), fy = _world.CellY(o.Cell);
            float edge = _cfg.fields.edgeMeters;
            float mL = IsFieldCell(fx > 0 ? _world.CellOf(fx - 1, fy) : -1) ? 0f : edge, mR = IsFieldCell(fx + 1 < _world.Width ? _world.CellOf(fx + 1, fy) : -1) ? 0f : edge;
            float mB = IsFieldCell(fy > 0 ? _world.CellOf(fx, fy - 1) : -1) ? 0f : edge, mT = IsFieldCell(fy + 1 < _world.Height ? _world.CellOf(fx, fy + 1) : -1) ? 0f : edge;
            float sx = _cs - mL - mR, sz = _cs - mB - mT;
            Vector3 fc = CellCenter(o.Cell) + new Vector3((mL - mR) * 0.5f, 0.02f, (mB - mT) * 0.5f);
            GameObject f = PlaceholderWorld.Block(PrimitiveType.Cube, _objectsRoot, fc, new Vector3(sx, 0.15f, sz), Color.white, true);
            f.name = o.Label;
            f.AddComponent<WorldSelectable>().SetObject(index);
            Renderer r = f.GetComponent<Renderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _fieldRenderers.Add(r);
            _fieldIds.Add(o.Id);
            _objectCount++;
        }

        /// <summary>
        /// 田块颜色：Core 的三种阶段（生长、成熟、空闲）× 季节（WeitianVisual.json）。
        /// 播种 / 休耕在 Player 层没有逐块的状态，所以不单独显示：春季的"空闲"画成翻过的深色土，秋季的"空闲"画成收割后的茬地，冬季覆雪。
        /// </summary>
        private Shader _fieldShader;
        private bool _fieldShaderLoaded;
        private readonly Dictionary<string, Material> _fieldRowMats = new Dictionary<string, Material>();

        /// <summary>
        /// 016：田块材质（Weitian/Field：世界坐标的垄与作物行）。作物色来自季节调色板的三种阶段色；作物盖度按阶段 × 季节：
        /// 生长中 春 0.3（一丛丛的苗）/ 夏 0.75 / 秋 0.6 / 冬 0.2；成熟 0.85（金黄）；空闲 春 0（翻过的土）/ 夏 0.1 / 秋 0.35（茬地）/ 冬 0（雪）。
        /// 只看 Core 的田块阶段，不编造播种 / 休耕状态。
        /// </summary>
        private Material FieldRowMaterial(int stage, VisualConfig.SeasonPalette p)
        {
            string key = stage + "/" + (int)_season;
            Material m;
            if (_fieldRowMats.TryGetValue(key, out m) && m != null) return m;
            m = new Material(_fieldShader);
            int si = Mathf.Clamp((int)_season, 0, 3);
            float[] growing = { 0.3f, 0.75f, 0.6f, 0.2f }, idle = { 0f, 0.1f, 0.35f, 0f };
            float cover = stage == AgricultureModel.Growing ? growing[si] : stage == AgricultureModel.Ripe ? 0.85f : idle[si];
            Color soil = Color.Lerp(VisualConfig.C(_cfg.fields.soil), VisualConfig.C(_cfg.snowColor), p.snow * 0.9f);
            m.SetColor("_Soil", soil);
            m.SetColor("_Crop", FieldColor(stage, p));
            m.SetFloat("_Cover", cover);
            m.SetFloat("_Clump", stage == AgricultureModel.Growing && si == 0 ? 0.8f : 0.25f);
            m.SetFloat("_RowMeters", _cfg.fields.rowMeters);
            _fieldRowMats[key] = m;
            return m;
        }

        private Color FieldColor(int stage, VisualConfig.SeasonPalette p)
        {
            if (stage == AgricultureModel.Growing) return VisualConfig.C(p.fieldGrowing);
            if (stage == AgricultureModel.Ripe) return VisualConfig.C(p.fieldRipe);
            return VisualConfig.C(p.fieldIdle);
        }

        // ---------- 树木：分级细节区块 ----------

        private sealed class LodChunk
        {
            public Bounds Bounds;
            public bool HasBounds;
            public readonly List<Renderer> Near = new List<Renderer>();
            public readonly List<Renderer> Far = new List<Renderer>();
            public int State = -1;   // 0 = 完整，1 = 低细节
            public bool NearShadow;
        }

        private readonly Dictionary<long, LodChunk> _chunks = new Dictionary<long, LodChunk>();
        private bool _lodDirty = true;

        private long ChunkKey(float worldX, float worldZ)
        {
            float size = _cfg.lod.chunkCells * _cs;
            int cx = Mathf.FloorToInt(worldX / size) + 1000, cz = Mathf.FloorToInt(worldZ / size) + 1000;
            return (long)cx * 10000 + cz;
        }

        private LodChunk Chunk(long key)
        {
            LodChunk c;
            if (!_chunks.TryGetValue(key, out c)) { c = new LodChunk(); _chunks[key] = c; }
            return c;
        }

        private Renderer EmitMesh(Transform parent, string name, VisualMeshes.MergedBuilder b, Material mat, LodChunk chunk, bool near)
        {
            if (b == null || b.VertexCount == 0) return null;
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Mesh m = b.Build(name);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (near) chunk.Near.Add(mr); else chunk.Far.Add(mr);
            if (!chunk.HasBounds) { chunk.Bounds = mr.bounds; chunk.HasBounds = true; } else chunk.Bounds.Encapsulate(mr.bounds);
            return mr;
        }

        /// <summary>
        /// 每帧：区块离相机（到包围盒的最近距离）小于 nearDistance 用完整网格，否则用低细节网格。
        /// 阴影：区块在阴影距离内时投射阴影；lowDetailShadows = true 时由低细节网格只投射阴影（ShadowsOnly），完整网格不投射。
        /// </summary>
        private void UpdateLod(Vector3 camPos)
        {
            float nearD = _cfg.lod.nearDistance;
            float sd = _shadowsOn ? QualitySettings.shadowDistance : -1f;
            bool lowShadow = _cfg.lod.lowDetailShadows;
            int nearCount = 0, farCount = 0;
            foreach (LodChunk c in _chunks.Values)
            {
                if (!c.HasBounds) continue;
                float d = Mathf.Sqrt(c.Bounds.SqrDistance(camPos));
                int state = d < nearD ? 0 : 1;
                bool shadow = d < sd;
                if (state == 0) nearCount++; else farCount++;
                if (state == c.State && shadow == c.NearShadow && !_lodDirty) continue;
                c.State = state;
                c.NearShadow = shadow;
                foreach (Renderer r in c.Near)
                {
                    r.enabled = state == 0;
                    r.shadowCastingMode = state == 0 && shadow && !lowShadow ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                foreach (Renderer r in c.Far)
                {
                    if (state == 1) { r.enabled = true; r.shadowCastingMode = shadow ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off; }
                    else if (shadow && lowShadow) { r.enabled = true; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly; }
                    else r.enabled = false;
                }
            }
            _lodDirty = false;
            _lodNearChunks = nearCount;
            _lodFarChunks = farCount;
        }

        /// <summary>Core 森林 / 植被格的树（摆放来自 Core 的森林与植被，可点选）。012：网格按区块合并（两级细节），碰撞体仍逐棵，点选不变。</summary>
        private void BuildTrees()
        {
            Transform trees = new GameObject("Trees (presentation)").transform;
            trees.SetParent(_root, false);
            HashSet<int> occupied = Occupied();
            float cs = _cs;
            Dictionary<long, VisualMeshes.MergedBuilder[]> sets = new Dictionary<long, VisualMeshes.MergedBuilder[]>();
            for (int cell = 0; cell < _world.CellCount; cell++)
            {
                if (occupied.Contains(cell)) continue;
                int count = _world.TreeCount(cell);
                for (int i = 0; i < count; i++)
                {
                    int xp, yp;
                    _world.Scatter(cell, i, out xp, out yp);
                    Vector3 p = new Vector3((_world.CellX(cell) + xp / 1000f) * cs, 0, (_world.CellY(cell) + yp / 1000f) * cs);
                    float h = 7f + _world.Hash(cell, 500 + i, 6);
                    float r = h * 0.36f;
                    if (_trees != null && _trees.Available)
                    {
                        // 016：Nature MegaKit 的阔叶树，高 12–16 m（012 起的 7–13 m 档位线性换算），冠径不超过 9 m
                        float H = TreeHeightMin + (h - 7f) / 6f * (TreeHeightMax - TreeHeightMin);
                        int idx = (int)(Hash01(cell, 500 + i, 401) * 5f);
                        _trees.Add(TreeSystem.Kind.Broadleaf, idx, p, H, Hash01(cell, i, 403) * 360f, Hash01(cell, i, 405), Hash01(cell, i, 407), true, Hash01(cell, i, 409) < 0.5f);
                        Vector2 sz = _trees.SizeOf(TreeSystem.Kind.Broadleaf, idx, H);
                        _shadowStamps.Add(new Vector4(p.x, p.z, sz.x * 0.6f, sz.y * 0.5f));
                        Stat("core tree (clickable)", sz.x, sz.y);
                    }
                    else
                    {
                        long key = ChunkKey(p.x, p.z);
                        VisualMeshes.MergedBuilder[] b;
                        if (!sets.TryGetValue(key, out b)) { b = new[] { new VisualMeshes.MergedBuilder(), new VisualMeshes.MergedBuilder(), new VisualMeshes.MergedBuilder() }; sets[key] = b; }
                        b[0].AddCrown(p + new Vector3(0, h * 0.30f, 0), r, 1.1f, 0f);       // 完整树冠（与 011 相同的形状）
                        b[1].AddPrism(p, p + new Vector3(0, h * 0.45f, 0), 0.35f, 5);       // 树干
                        b[2].AddCrownLow(p + new Vector3(0, h * 0.30f, 0), r, 1.1f);         // 低细节树冠
                        _shadowStamps.Add(new Vector4(p.x, p.z, h * 0.30f + r * 1.1f, r));
                        Stat("core tree (clickable)", h * 0.30f + r * 2.2f, r * 2f);
                    }
                    // 点选用的碰撞体（不渲染），位置、大小与 011 相同
                    GameObject c = new GameObject("Tree");
                    c.transform.SetParent(trees, false);
                    c.transform.position = p + new Vector3(0, h * 0.30f, 0);
                    c.transform.localScale = new Vector3(r, r * 1.1f, r);
                    SphereCollider sc = c.AddComponent<SphereCollider>();
                    sc.center = new Vector3(0, 1.1f, 0);
                    sc.radius = 1.1f;
                    c.AddComponent<WorldSelectable>().SetTree(cell);
                    _treeCount++;
                }
            }
            foreach (KeyValuePair<long, VisualMeshes.MergedBuilder[]> kv in sets)
            {
                LodChunk chunk = Chunk(kv.Key);
                EmitMesh(trees, "Core tree crowns " + kv.Key, kv.Value[0], _treeCoreMat, chunk, true);
                EmitMesh(trees, "Core tree trunks " + kv.Key, kv.Value[1], _trunkMat, chunk, true);
                EmitMesh(trees, "Core tree crowns (low) " + kv.Key, kv.Value[2], _treeCoreMat, chunk, false);
            }
        }

        private HashSet<int> Occupied()
        {
            HashSet<int> occupied = new HashSet<int>();
            foreach (WorldObject o in _world.Objects) occupied.Add(o.Cell);
            foreach (int[] road in _world.Roads) foreach (int c in road) occupied.Add(c);
            return occupied;
        }

        // ---------- 树种选择所需的地形量（只读 Player 层可见的地形与水，确定性）----------

        private int[] _waterDist;
        private float _elevMin, _elevMax;

        private void PrepareSpeciesFields()
        {
            int n = _world.CellCount, w = _world.Width, h = _world.Height;
            _waterDist = new int[n];
            Queue<int> q = new Queue<int>();
            for (int c = 0; c < n; c++)
            {
                if (_world.IsWater(c)) { _waterDist[c] = 0; q.Enqueue(c); } else _waterDist[c] = int.MaxValue;
            }
            while (q.Count > 0)
            {
                int c = q.Dequeue();
                int x = _world.CellX(c), y = _world.CellY(c);
                for (int k = 0; k < 4; k++)
                {
                    int nx = x + (k == 0 ? 1 : k == 1 ? -1 : 0), ny = y + (k == 2 ? 1 : k == 3 ? -1 : 0);
                    if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                    int nc = _world.CellOf(nx, ny);
                    if (_waterDist[nc] <= _waterDist[c] + 1) continue;
                    _waterDist[nc] = _waterDist[c] + 1;
                    q.Enqueue(nc);
                }
            }
            _elevMin = float.MaxValue; _elevMax = float.MinValue;
            for (int c = 0; c < n; c++) { float e = _world.ElevationMmAt(c); _elevMin = Mathf.Min(_elevMin, e); _elevMax = Mathf.Max(_elevMax, e); }
        }

        /// <summary>
        /// 012 树种：0 阔叶、1 针叶、2 灌木、3 枯树。近水多阔叶，高处多针叶（海拔来自 Player 层的地形，叠加坐标噪声），聚落边缘多灌木，少量枯树。
        /// 地图外按最近的地图格取值，再叠加噪声。
        /// </summary>
        private int Species(int x, int y, int i, bool nearSettlement)
        {
            int cxl = Mathf.Clamp(x, 0, _world.Width - 1), cyl = Mathf.Clamp(y, 0, _world.Height - 1);
            int cell = _world.CellOf(cxl, cyl);
            int outside = Mathf.Max(Mathf.Abs(x - cxl), Mathf.Abs(y - cyl));
            float dW = _waterDist[cell] == int.MaxValue ? 99f : _waterDist[cell] + outside;
            float elev = _elevMax > _elevMin ? (_world.ElevationMmAt(cell) - _elevMin) / (_elevMax - _elevMin) : 0.5f;
            float n = ValueNoise(x / 3.5f, y / 3.5f, 81);
            float broad = 0.9f + 1.8f * Mathf.Exp(-dW / 2.2f) + (0.5f - n) * 0.8f;
            float conifer = 0.25f + 2.4f * elev + (n - 0.4f) * 1.6f + (outside > 0 ? 0.35f : 0f);
            float shrub = nearSettlement ? 0.9f : 0.22f;
            float dead = 0.07f;
            broad = Mathf.Max(0.05f, broad); conifer = Mathf.Max(0.05f, conifer);
            float total = broad + conifer + shrub + dead;
            float r = Hash01(x * 131 + i, y * 71 - i, 87) * total;
            if (r < broad) return 0;
            r -= broad;
            if (r < conifer) return 1;
            r -= conifer;
            if (r < shrub) return 2;
            return 3;
        }

        /// <summary>平滑的值噪声（格点由种子 + 坐标确定）。</summary>
        private float ValueNoise(float x, float y, int salt)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float tx = x - x0, ty = y - y0;
            tx = tx * tx * (3 - 2 * tx); ty = ty * ty * (3 - 2 * ty);
            float a = Mathf.Lerp(Hash01(x0, y0, salt), Hash01(x0 + 1, y0, salt), tx);
            float b = Mathf.Lerp(Hash01(x0, y0 + 1, salt), Hash01(x0 + 1, y0 + 1, salt), tx);
            return Mathf.Lerp(a, b, ty);
        }

        /// <summary>
        /// 装饰树（不可点选，只用于显示）：放在不是田、建筑、道路、水、也不是 Core 森林 / 植被树所在的格；
        /// 离聚落中心近的稀疏、远的浓密；地图外围再加一圈。按区块合并网格，两级细节。
        /// 012：四种树形（阔叶、针叶、灌木、枯树），一个着色器、顶点色调色板，每块每级一次绘制。
        /// 与 Core 可伐的树区分：Core 树统一是浅色圆冠、有树干、所在地面是森林色；装饰树颜色更深、树形多样、没有单独的树干（枯树除外）。
        /// 由（种子，坐标）确定，读档后相同。
        /// </summary>
        private void BuildDecorForest()
        {
            Transform root = new GameObject("Decor forest (presentation)").transform;
            root.SetParent(_root, false);
            VisualConfig.Forest f = _cfg.forest;
            HashSet<int> occupied = Occupied();
            HashSet<int> near = new HashSet<int>();
            foreach (int c in occupied)
            {
                int x = _world.CellX(c), y = _world.CellY(c);
                for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++) if (_world.InBounds(x + dx, y + dy)) near.Add(_world.CellOf(x + dx, y + dy));
            }
            int cx0 = _world.CellX(_world.CenterCell), cy0 = _world.CellY(_world.CenterCell);
            float cs = _cs;
            Dictionary<long, VisualMeshes.MergedBuilder[]> sets = new Dictionary<long, VisualMeshes.MergedBuilder[]>();
            int w = _world.Width, h = _world.Height;
            // 015：密度按面积保持不变（每格棵数 × 显示缩放²，小数部分按（种子，坐标）取舍）；地图外一圈的宽度按米保持不变
            float area = _k * _k;
            int skirt = Mathf.CeilToInt(f.skirtCells / Mathf.Max(0.05f, _k));
            for (int y = -skirt; y < h + skirt; y++)
                for (int x = -skirt; x < w + skirt; x++)
                {
                    bool inside = x >= 0 && y >= 0 && x < w && y < h;
                    bool nearSettlement = false;
                    int n;
                    if (inside)
                    {
                        int cell = _world.CellOf(x, y);
                        if (occupied.Contains(cell) || _world.IsWater(cell) || _world.TreeCount(cell) > 0) continue;
                        float d = Mathf.Sqrt((x - cx0) * (x - cx0) + (y - cy0) * (y - cy0));
                        float k = Mathf.Clamp01((d - f.clearRadiusCells) / Mathf.Max(1f, f.fullDensityAtCells - f.clearRadiusCells));
                        nearSettlement = near.Contains(cell);
                        if (nearSettlement) k *= f.nearSettlementFactor;
                        float veg = 0.85f + 0.15f * _world.VegetationAt(cell) / 1000f;   // 016：0.6 + 0.4 → 0.85 + 0.15（低植被的丘陵格也要有树，远景不露大片灰地）
                        n = AreaCount(f.maxPerCell * k * veg * (0.75f + 0.5f * Hash01(x, y, 41)), area, x, y);
                    }
                    else n = AreaCount(f.skirtPerCell * (0.8f + 0.4f * Hash01(x, y, 43)), area, x, y);
                    for (int i = 0; i < n; i++)
                    {
                        float px = (x + 0.06f + 0.88f * Hash01(x * 64 + i, y, 51)) * cs;
                        float pz = (y + 0.06f + 0.88f * Hash01(x, y * 64 + i, 53)) * cs;
                        float size = 2.5f + 2.0f * Hash01(x * 64 + i, y * 64 + i, 57);   // 015：树冠半径 2.5–4.5 m（冠径 5–9 m，规格）
                        float jitter = Hash01(x + i * 7, y - i * 3, 59);
                        int sp = Species(x, y, i, nearSettlement);
                        // 015：格距变小后，聚落旁边的装饰树可能压到建筑或道路上：树冠离建筑 / 道路太近就不种（只看聚落周边一圈格，确定性）
                        if (inside && nearSettlement)
                        {
                            float rr = sp == 0 ? size : sp == 1 ? (size * 3f + 0.5f) * 0.3f : sp == 2 ? size * 0.42f : 1f;
                            if (NearRoad(px, pz, rr + 2f) || NearAnyBuilding(px, pz, rr)) continue;
                        }
                        if (_trees != null && _trees.Available)
                        {
                            // 016：Nature MegaKit 模型。高度：阔叶 / 针叶 12–16 m，枯树 9–13 m，灌木 1.6–2.4 m（size 是 2.5–4.5 的确定性随机数）
                            float t01 = (size - 2.5f) / 2f;
                            TreeSystem.Kind kind = sp == 0 ? TreeSystem.Kind.Broadleaf : sp == 1 ? TreeSystem.Kind.Conifer : sp == 2 ? TreeSystem.Kind.Shrub : TreeSystem.Kind.Dead;
                            float H = sp == 2 ? 1.6f + 0.8f * t01 : sp == 3 ? 9f + 4f * t01 : TreeHeightMin + (TreeHeightMax - TreeHeightMin) * t01;
                            int idx = (int)(Hash01(x * 64 + i, y * 64 - i, 411) * 5f);
                            _trees.Add(kind, idx, new Vector3(px, 0f, pz), H, Hash01(x + i, y, 413) * 360f, jitter, Hash01(x, y + i * 3, 415), false, Hash01(x - i, y + i, 417) < 0.5f);
                            if (inside)
                            {
                                Vector2 sz = _trees.SizeOf(kind, idx, H);
                                Stat(sp == 0 ? "decor broadleaf" : sp == 1 ? "decor conifer" : sp == 2 ? "decor shrub" : "decor dead", sz.x, sz.y);
                                _shadowStamps.Add(new Vector4(px, pz, sz.x * (sp == 1 ? 0.45f : 0.6f), sz.y * 0.5f));
                            }
                            _speciesCounts[sp]++;
                            _decorTreeCount++;
                            continue;
                        }
                        if (inside)
                        {
                            if (sp == 0) Stat("decor broadleaf", BroadleafBase(size) + size * 2.3f, size * 2f);
                            else if (sp == 1) Stat("decor conifer", size * 3f + 0.5f, (size * 3f + 0.5f) * 0.6f);
                            else if (sp == 2) Stat("decor shrub", size * 0.42f * 1.2f, size * 0.84f);
                            else Stat("decor dead", size * 2.4f, size * 2.4f * 0.6f);
                        }
                        long key = ChunkKey(px, pz);
                        VisualMeshes.MergedBuilder[] b;
                        if (!sets.TryGetValue(key, out b)) { b = new[] { new VisualMeshes.MergedBuilder(), new VisualMeshes.MergedBuilder() }; sets[key] = b; }
                        AddDecorTree(b[0], b[1], sp, new Vector3(px, 0f, pz), size, jitter, Hash01(x, y + i, 61), inside);
                        if (inside) _shadowStamps.Add(sp == 1 ? new Vector4(px, pz, (size * 3f + 0.5f) * 0.42f, (size * 3f + 0.5f) * 0.28f)
                            : sp == 2 ? new Vector4(px, pz, size * 0.25f, size * 0.42f)
                            : sp == 3 ? new Vector4(px, pz, size * 1.4f, 0.6f)
                            : new Vector4(px, pz, BroadleafBase(size) + size * 1.15f, size));
                        _speciesCounts[sp]++;
                        _decorTreeCount++;
                    }
                }
            foreach (KeyValuePair<long, VisualMeshes.MergedBuilder[]> kv in sets)
            {
                LodChunk chunk = Chunk(kv.Key);
                EmitMesh(root, "Decor trees " + kv.Key, kv.Value[0], _foliageMat, chunk, true);
                EmitMesh(root, "Decor trees (low) " + kv.Key, kv.Value[1], _foliageMat, chunk, false);
            }
        }

        /// <summary>015：按面积换算的棵数。50 m 格距（area = 1）时与 012 的四舍五入完全相同；其余格距小数部分按（种子，坐标）确定地取舍。</summary>
        private int AreaCount(float perCellAt50, float area, int x, int y)
        {
            if (Mathf.Approximately(area, 1f)) return Mathf.RoundToInt(perCellAt50);
            float v = perCellAt50 * area;
            int n = Mathf.FloorToInt(v);
            if (Hash01(x, y, 45) < v - n) n++;
            return n;
        }

        /// <summary>015：阔叶装饰树树冠底部离地高度（米）。</summary>
        private static float BroadleafBase(float crownRadius) { return 2.0f + crownRadius * 0.4f; }

        /// <summary>一棵装饰树：完整网格加进 hi，低细节网格加进 lo（灌木与枯树在远处省略）。</summary>
        private void AddDecorTree(VisualMeshes.MergedBuilder hi, VisualMeshes.MergedBuilder lo, int species, Vector3 p, float size, float jitter, float squash, bool inside)
        {
            switch (species)
            {
                case 0:   // 阔叶：与 011 相同的圆冠；两种色调（秋季一橙一黄）
                {
                    int pal = jitter < (inside ? 0.5f : 0.35f) ? PalBroadB : PalBroadA;
                    Color32 tint = VisualMeshes.FoliageTint(pal, Hash01((int)p.x, (int)p.z, 63), 0.45f);
                    // 015：树干 + 抬高的树冠：总高 9–14 m，冠径 5–9 m
                    float baseY = BroadleafBase(size);
                    hi.Tint = VisualMeshes.FoliageTint(PalDead, jitter, 0.1f);
                    hi.AddPrism(p, p + new Vector3(0, baseY + size * 0.6f, 0), 0.22f + size * 0.04f, 5);
                    hi.Tint = tint; hi.AddCrown(p + new Vector3(0, baseY, 0), size, 1.15f, squash);
                    lo.Tint = tint; lo.AddCrownLow(p + new Vector3(0, baseY, 0), size, 1.15f);
                    break;
                }
                case 1:   // 针叶：两层圆锥，高而窄；冬季覆雪
                {
                    float hgt = size * 3f + 0.5f;   // 015：高 8–14 m，底径 4.8–8.4 m
                    Color32 tint = VisualMeshes.FoliageTint(PalConifer, jitter, 1f);
                    hi.Tint = tint;
                    hi.AddCone(p + new Vector3(0, hgt * 0.10f, 0), hgt * 0.30f, hgt * 0.55f, 7, squash);
                    hi.AddCone(p + new Vector3(0, hgt * 0.40f, 0), hgt * 0.22f, hgt * 0.60f, 7, squash + 0.5f);
                    lo.Tint = tint; lo.AddCone(p + new Vector3(0, hgt * 0.10f, 0), hgt * 0.29f, hgt * 0.88f, 4, squash);
                    break;
                }
                case 2:   // 灌木：低矮扁圆
                {
                    float r = size * 0.42f;
                    Color32 tint = VisualMeshes.FoliageTint(PalShrub, jitter, 0.9f);
                    hi.Tint = tint; hi.AddCrown(p, r, 0.6f, squash);
                    lo.Tint = tint; lo.AddCrownLow(p, r, 0.6f);
                    break;
                }
                default:  // 枯树：干和两根枝
                {
                    float hgt = size * 2.4f;   // 015：高 6–11 m
                    Color32 tint = VisualMeshes.FoliageTint(PalDead, jitter, 0.4f);
                    hi.Tint = tint;
                    Vector3 top = p + new Vector3(0, hgt, 0);
                    hi.AddPrism(p, top, 0.45f, 4);
                    float a = squash * Mathf.PI * 2f;
                    Vector3 dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    hi.AddPrism(p + new Vector3(0, hgt * 0.50f, 0), p + new Vector3(0, hgt * 0.80f, 0) + dir * hgt * 0.30f, 0.25f, 3);
                    hi.AddPrism(p + new Vector3(0, hgt * 0.62f, 0), p + new Vector3(0, hgt * 0.92f, 0) - dir * hgt * 0.22f, 0.2f, 3);
                    lo.Tint = tint; lo.AddPrism(p, top, 0.5f, 3);
                    break;
                }
            }
        }

        // ---------- 012 地图边缘：远景林冠 ----------

        /// <summary>
        /// 地图外的远景林冠：一块起伏的网格（近密远疏），从地图边缘外 startCells 格升起、fullCells 格达到全高，
        /// 远处叠加低缓的丘陵起伏，由雾吞没，看不到地图的方形边缘。只显示，不可点选，不改相机范围与 Core 的地图。
        /// </summary>
        private void BuildEdge()
        {
            VisualConfig.Edge e = _cfg.edge;
            float cs = _cs;
            float W = _world.Width * cs, H = _world.Height * cs;
            List<float> xs = Axis(W, e), zs = Axis(H, e);
            int nx = xs.Count, nz = zs.Count;
            List<Vector3> v = new List<Vector3>(nx * nz);
            List<Color32> col = new List<Color32>(nx * nz);
            for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                {
                    float x = xs[i], z = zs[j];
                    float dx = Mathf.Max(0f, Mathf.Max(-x, x - W)), dz = Mathf.Max(0f, Mathf.Max(-z, z - H));
                    float d = Mathf.Max(dx, dz);
                    float dc = d / _world.CellSizeM;   // 015：地图外的远景按米不变（不随显示格距缩放）
                    float ramp = Smooth(e.startCells, e.fullCells, dc);
                    float bump = ValueNoise(x / 21f, z / 21f, 91) - 0.5f;
                    float hill = (ValueNoise(x / e.hillScale, z / e.hillScale, 93) - 0.3f) * e.hillHeight * Smooth(500f, 2000f, d);
                    float y = ramp <= 0f ? -2f : ramp * (e.canopyHeight + bump * 2f * e.bumpHeight) + Mathf.Max(0f, hill) - (1f - ramp) * 2f;
                    v.Add(new Vector3(x, y, z));
                    // 一种林冠色，逐点明暗斑驳（顶点间平滑过渡，像一棵棵树冠）叠加大片的深浅；积雪少（冬季仍是深色林海，与地图内的树林一致）
                    float g = 0.12f + 0.45f * ValueNoise(x / 60f, z / 60f, 95) + 0.43f * Hash01(i, j, 99);
                    col.Add(VisualMeshes.FoliageTint(PalCanopyA, g, 0.75f));   // 016 阶段 4.1：0.3 → 0.75，冬季远景林冠也有雪
                }
            List<int> tris = new List<int>();
            for (int j = 0; j < nz - 1; j++)
                for (int i = 0; i < nx - 1; i++)
                {
                    bool inside = xs[i] >= 0 && xs[i + 1] <= W && zs[j] >= 0 && zs[j + 1] <= H;
                    if (inside) continue;
                    int a = j * nx + i, b = a + 1, c = a + nx, d = c + 1;
                    tris.Add(a); tris.Add(c); tris.Add(b);
                    tris.Add(b); tris.Add(c); tris.Add(d);
                }
            Mesh m = new Mesh();
            m.name = "Edge canopy";
            m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(v);
            m.SetColors(col);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            Transform root = new GameObject("Edge (presentation)").transform;
            root.SetParent(_root, false);
            GameObject go = new GameObject("Edge canopy");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _foliageMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _edgeTriangles = tris.Count / 3;
            if (_cfg.edgeTrees.enabled) BuildEdgeTrees(root, e);
        }

        /// <summary>012 远景林冠网格在 (x, z) 处的高度（与 BuildEdge 的公式相同，不含网格插值）。</summary>
        private float CanopyY(float x, float z, VisualConfig.Edge e)
        {
            float W = _world.Width * _cs, H = _world.Height * _cs;
            float dx = Mathf.Max(0f, Mathf.Max(-x, x - W)), dz = Mathf.Max(0f, Mathf.Max(-z, z - H));
            float d = Mathf.Max(dx, dz);
            float ramp = Smooth(e.startCells, e.fullCells, d / _world.CellSizeM);
            float bump = ValueNoise(x / 21f, z / 21f, 91) - 0.5f;
            float hill = (ValueNoise(x / e.hillScale, z / e.hillScale, 93) - 0.3f) * e.hillHeight * Smooth(500f, 2000f, d);
            return ramp <= 0f ? -2f : ramp * (e.canopyHeight + bump * 2f * e.bumpHeight) + Mathf.Max(0f, hill) - (1f - ramp) * 2f;
        }

        private int _edgeTreeCount;
        /// <summary>016 阶段 4：地图外低细节树冠的棵数（测试工具报告用）。</summary>
        public int EdgeTreeCount { get { return _edgeTreeCount; } }

        /// <summary>
        /// 016 阶段 4 地图边缘：装饰林（TreeSystem，地图外 skirtCells）外沿再往外 bandMeters 米，种一圈低细节树冠（圆锥 / 椭球，与 D 方案远景同一种画法和
        /// 同一个季节调色板），露出远景林冠网格上半截，让地图外也是一棵棵的树，而不是一张平涂的面；密度由内向外渐降，最外面交给林冠网格与雾。
        /// 位置由（种子无关的）坐标哈希决定，不进存档、不可点选、不投影；按 160 m 分块，便于视锥剔除。
        /// </summary>
        private void BuildEdgeTrees(Transform root, VisualConfig.Edge e)
        {
            VisualConfig.EdgeTrees et = _cfg.edgeTrees;
            float W = _world.Width * _cs, H = _world.Height * _cs;
            int skirtCells = Mathf.CeilToInt(_cfg.forest.skirtCells / Mathf.Max(0.05f, _k));
            float start = Mathf.Max(0f, skirtCells * _cs - 20f), end = start + et.bandMeters;
            const float step = 6f;
            const float chunk = 160f;
            Dictionary<long, VisualMeshes.MergedBuilder> sets = new Dictionary<long, VisualMeshes.MergedBuilder>();
            int count = 0;
            int n0 = Mathf.FloorToInt(-end / step), n1x = Mathf.CeilToInt((W + end) / step), n1z = Mathf.CeilToInt((H + end) / step);
            for (int iz = n0; iz <= n1z; iz++)
                for (int ix = n0; ix <= n1x; ix++)
                {
                    float x = (ix + 0.15f + 0.7f * Hash01(ix, iz, 501)) * step, z = (iz + 0.15f + 0.7f * Hash01(iz, ix, 503)) * step;
                    float d = Mathf.Max(Mathf.Max(-x, x - W), Mathf.Max(-z, z - H));
                    if (d < start || d > end) continue;
                    float t = (d - start) / Mathf.Max(1f, end - start);
                    float dens = Mathf.Lerp(et.startPer100m2, et.endPer100m2, t) * (0.7f + 0.6f * ValueNoise(x / 90f, z / 90f, 505));
                    if (Hash01(ix, iz, 507) >= dens * step * step / 100f) continue;
                    float h = 11f + 5f * Hash01(ix, iz, 509);
                    float r = (2.6f + 1.8f * Hash01(iz, ix, 511)) * 1.2f;
                    float baseY = CanopyY(x, z, e) - h * 0.5f;
                    float j = 0.2f + 0.65f * Hash01(ix + 7, iz - 3, 513);
                    long key = ((long)Mathf.FloorToInt(x / chunk) << 32) ^ (uint)Mathf.FloorToInt(z / chunk);
                    VisualMeshes.MergedBuilder b;
                    if (!sets.TryGetValue(key, out b)) { b = new VisualMeshes.MergedBuilder(); sets[key] = b; }
                    Vector3 p = new Vector3(x, baseY, z);
                    if (Hash01(ix - 5, iz + 9, 515) < et.coniferShare)
                    {
                        b.Tint = VisualMeshes.FoliageTint(PalConifer, j, 1f);
                        b.AddCone(p + Vector3.up * h * 0.12f, r * 0.85f, h * 0.55f, 7, Hash01(ix, iz, 517));
                        b.AddCone(p + Vector3.up * h * 0.42f, r * 0.62f, h * 0.58f, 7, Hash01(iz, ix, 519));
                    }
                    else
                    {
                        // 冬季的阔叶树在调色板里是枯树色，远看是灰褐的一团，与 D 方案远景一致
                        b.Tint = VisualMeshes.FoliageTint(Hash01(ix, iz, 521) < 0.5f ? PalBroadA : PalCanopyA, j, 0.5f);
                        b.AddEllipsoid(p + Vector3.up * h * 0.62f, new Vector3(r, h * 0.34f, r), Hash01(ix, iz, 523), 0.35f);
                    }
                    count++;
                }
            foreach (KeyValuePair<long, VisualMeshes.MergedBuilder> kv in sets)
            {
                GameObject g = new GameObject("Edge trees");
                g.transform.SetParent(root, false);
                g.AddComponent<MeshFilter>().sharedMesh = kv.Value.Build("Edge trees");
                MeshRenderer mr = g.AddComponent<MeshRenderer>();
                mr.sharedMaterial = _foliageMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
            _edgeTreeCount = count;
        }

        private int _edgeTriangles;
        /// <summary>012：远景林冠三角形数（测试工具报告用）。</summary>
        public int EdgeTriangles { get { return _edgeTriangles; } }

        /// <summary>远景网格的一条坐标轴：地图内按格，地图外近处密、远处疏。</summary>
        private List<float> Axis(float length, VisualConfig.Edge e)
        {
            List<float> a = new List<float>();
            float x = -e.extentMeters;
            while (x < length + e.extentMeters)
            {
                a.Add(x);
                float d = Mathf.Max(0f, Mathf.Max(-x, x - length));
                float step = x >= 0 && x < length ? Mathf.Min(_cs, Mathf.Max(e.denseStep, length - x)) : d < e.denseMeters ? e.denseStep : d < e.midMeters ? e.midStep : e.farStep;
                if (x < 0 && x + step > 0) step = -x;                  // 让 0 和地图边长正好是格点
                if (x < length && x + step > length) step = length - x;
                if (step < 1f) step = 1f;
                x += step;
            }
            a.Add(length + e.extentMeters);
            return a;
        }

        // ---------- 012 炊烟 ----------

        private GameObject _smoke;
        private Mesh _smokeMesh;
        private readonly List<Vector3> _smokeVerts = new List<Vector3>();
        private Vector3[] _icoV;
        private int _smokeChimneys;

        private readonly List<Vector4> _smokeInfo = new List<Vector4>();
        private bool _smokeSoft;

        /// <summary>
        /// 炊烟：房屋烟囱上方几团烟（一个合并网格，每帧更新），数量有上限；不投射阴影。
        /// 016：每团烟是一块面向相机的柔和半透明面片（Resources/WeitianSmoke.shader），上升时变大、先显后隐、随风飘散；
        /// 缺着色器时回退到 012 的低多边形烟团。
        /// </summary>
        private void BuildSmoke()
        {
            VisualConfig.Smoke s = _cfg.smoke;
            _smokeChimneys = Mathf.Min(_chimneyTops.Count, Mathf.Max(0, s.maxChimneys));
            int puffs = _smokeChimneys * Mathf.Max(1, s.puffsPerChimney);
            Shader ss = Resources.Load<Shader>("WeitianSmoke");
            _smokeSoft = ss != null && ss.isSupported;
            _smokeVerts.Clear();
            _smokeInfo.Clear();
            List<int> t = new List<int>();
            _smokeMesh = new Mesh();
            _smokeMesh.name = "Chimney smoke";
            _smokeMesh.MarkDynamic();
            if (_smokeSoft)
            {
                List<Vector2> uv = new List<Vector2>();
                Vector2[] corners = { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
                for (int k = 0; k < puffs; k++)
                {
                    int b = k * 4;
                    for (int i = 0; i < 4; i++) { _smokeVerts.Add(Vector3.zero); uv.Add(corners[i]); _smokeInfo.Add(Vector4.zero); }
                    t.Add(b); t.Add(b + 2); t.Add(b + 1); t.Add(b + 1); t.Add(b + 2); t.Add(b + 3);
                }
                _smokeMesh.SetVertices(_smokeVerts);
                _smokeMesh.SetUVs(0, uv);
                _smokeMesh.SetUVs(1, _smokeInfo);
                _smokeMesh.SetTriangles(t, 0);
            }
            else
            {
                int[] it;
                VisualMeshes.Icosahedron(out _icoV, out it);
                List<Vector3> n = new List<Vector3>();
                for (int k = 0; k < puffs; k++)
                {
                    int b = k * _icoV.Length;
                    for (int i = 0; i < _icoV.Length; i++) { _smokeVerts.Add(Vector3.zero); n.Add(_icoV[i]); }
                    for (int i = 0; i < it.Length; i++) t.Add(b + it[i]);
                }
                _smokeMesh.SetVertices(_smokeVerts);
                _smokeMesh.SetNormals(n);
                _smokeMesh.SetTriangles(t, 0);
            }
            _smoke = new GameObject("Chimney smoke (presentation)");
            _smoke.transform.SetParent(_objectsRoot, false);
            _smoke.AddComponent<MeshFilter>().sharedMesh = _smokeMesh;
            MeshRenderer mr = _smoke.AddComponent<MeshRenderer>();
            if (_smokeSoft)
            {
                Material sm = new Material(ss);
                sm.SetColor("_Color", VisualConfig.C(s.color));
                sm.SetFloat("_Opacity", s.opacity);
                mr.sharedMaterial = sm;
            }
            else mr.sharedMaterial = _smokeMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            _smoke.SetActive(false);
        }

        private void UpdateSmoke()
        {
            if (_smoke == null || !_smoke.activeSelf || _smokeChimneys == 0) return;
            VisualConfig.Smoke s = _cfg.smoke;
            int per = Mathf.Max(1, s.puffsPerChimney);
            float time = Time.unscaledTime;
            int vi = 0;
            Vector3 wind = new Vector3(0.8f, 0, 0.45f).normalized;
            for (int c = 0; c < _smokeChimneys; c++)
            {
                Vector3 top = _chimneyTops[c];
                float offset = Hash01(c, 3, 101);
                for (int k = 0; k < per; k++)
                {
                    float t = Mathf.Repeat(time / s.period + offset + k / (float)per, 1f);
                    Vector3 center = top + Vector3.up * (s.rise * t) + wind * (s.drift * t * t);
                    if (_smokeSoft)
                    {
                        // 016：半径随上升变大（0.5 → 2.2 倍），透明度先升后降（散开）
                        float radius = s.size * (0.5f + 1.7f * t);
                        float alpha = Mathf.Clamp01(t * 6f) * (1f - t) * (1f - t);
                        Vector2[] cs = { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(1, 1) };
                        for (int i = 0; i < 4; i++) { _smokeVerts[vi] = center; _smokeInfo[vi] = new Vector4(cs[i].x, cs[i].y, radius, alpha); vi++; }
                    }
                    else
                    {
                        float radius = s.size * Mathf.Sin(Mathf.PI * Mathf.Min(1f, t * 1.15f)) * (0.55f + 0.9f * t);
                        for (int i = 0; i < _icoV.Length; i++) _smokeVerts[vi++] = center + _icoV[i] * radius;
                    }
                }
            }
            _smokeMesh.SetVertices(_smokeVerts);
            if (_smokeSoft) _smokeMesh.SetUVs(1, _smokeInfo);
            _smokeMesh.RecalculateBounds();
            if (_smokeSoft) { Bounds bb = _smokeMesh.bounds; bb.Expand(s.size * 6f); _smokeMesh.bounds = bb; }
        }

        // ---------- 014 模型建筑、细节物件、泥土圈、选中描边 ----------

        /// <summary>
        /// 用 MegaKit 模块拼出建筑（同类建筑共用合并网格）。位置、碰撞体、点选与 012 一致：建筑落在 Core 空间数据给出的格子与槽位上，
        /// 只让正面（门）朝向聚落中心（四个方向里取最接近的，确定性）。缺素材的类型（采石场）返回 null，由调用者回退到旧方块。
        /// 同一聚落里所有房屋是同一种外观（木屋）；屋顶色只有三种，按（种子，家户）确定。
        /// </summary>
        private GameObject BuildModelShape(WorldObject o, Vector3 pos, int index)
        {
            MegaKit.Built b = null;
            int variant = 0;
            switch (o.Kind)
            {
                case WorldObjectKind.House:
                {
                    b = MegaKit.Template("house", MegaKit.WallKind.Plaster, 3, 4, true, true);
                    float h = Hash01(o.Cell, o.Id, 31);
                    variant = h < _cfg.models.roofBrownShare ? 1 : h < _cfg.models.roofBrownShare + _cfg.models.roofGreyShare ? 2 : 0;
                    break;
                }
                case WorldObjectKind.Storage:
                    b = MegaKit.Template("storage", MegaKit.WallKind.Brick, 3, 6, false, false); variant = 2; break;
                case WorldObjectKind.Workplace:
                    switch (o.Id)
                    {
                        case Job.Farming: b = MegaKit.Template("barn", MegaKit.WallKind.Grid, 3, 4, false, false); variant = 1; break;
                        case Job.Forestry: b = MegaKit.Template("hut", MegaKit.WallKind.Plaster, 2, 3, false, false); variant = 1; break;
                        case Job.Crafting: b = MegaKit.Template("workshop", MegaKit.WallKind.Brick, 3, 4, true, false); variant = 0; break;
                        case Job.Textile: b = MegaKit.Template("weaver", MegaKit.WallKind.Plaster, 3, 3, false, true); variant = 2; break;
                        case Job.Cooking: b = MegaKit.Template("kitchen", MegaKit.WallKind.Plaster, 2, 3, true, false); variant = 0; break;
                        default: return null;   // Mining：素材里没有采石场，保留 012 的岩石
                    }
                    break;
                default: return null;
            }
            if (b == null || b.Parts.Count == 0) return null;

            Vector3 toCenter = CellCenter(_world.CenterCell) - pos; toCenter.y = 0f;
            float yaw;
            if (toCenter.sqrMagnitude < 1f) yaw = 90f * Mathf.Floor(Hash01(o.Cell, o.Id, 33) * 4f);
            else
            {
                yaw = 0f; float best = -2f;
                for (int k = 0; k < 4; k++)
                {
                    float th = 90f * k * Mathf.Deg2Rad;
                    float dot = Vector3.Dot(toCenter.normalized, new Vector3(Mathf.Cos(th), 0f, -Mathf.Sin(th)));
                    if (dot > best + 1e-4f) { best = dot; yaw = 90f * k; }
                }
            }

            GameObject g = new GameObject();
            g.transform.SetParent(_objectsRoot, false);
            // 016：Core 把这座建筑放在河流格上：画成建在木码头上（抬高到甲板上，下面是木板甲板与木桩），看起来是有意建在水边
            bool dock = _world.TerrainClassAt(o.Cell) == TerrainClass.River;
            g.transform.position = dock ? pos + Vector3.up * DockDeck : pos;
            g.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            List<GameObject> outline = new List<GameObject>();
            foreach (KeyValuePair<string, Mesh> part in b.Parts)
            {
                Material mat = part.Key == "MI_WindowGlass" ? _windowMat : part.Key == "MI_RoundTiles" ? _roofMats[variant] : MegaKit.Mat(part.Key);
                GameObject c = new GameObject(part.Key);
                c.transform.SetParent(g.transform, false);
                c.AddComponent<MeshFilter>().sharedMesh = part.Value;
                MeshRenderer mr = c.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = part.Key == "MI_WindowGlass" ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On;
                if (part.Key == "MI_WindowGlass" && o.Kind == WorldObjectKind.House) AddWindowSpots(part.Value, g.transform);
                if (part.Key == "MI_RoundTiles")
                {
                    _modelRoofs.Add(new KeyValuePair<Renderer, Material>(mr, mat));
                    // 016 阶段 4：冬季屋顶着色器要知道这座屋顶的最低 / 最高（物体空间），用来留出屋檐和屋脊
                    Bounds rb = part.Value.bounds;
                    MaterialPropertyBlock rmpb = new MaterialPropertyBlock();
                    rmpb.SetVector("_RoofY", new Vector4(rb.min.y, rb.max.y, 0f, 0f));
                    mr.SetPropertyBlock(rmpb);
                }
                if (_outlineMat != null && part.Key != "MI_WindowGlass")
                {
                    GameObject oc = new GameObject("Outline " + part.Key);
                    oc.transform.SetParent(g.transform, false);
                    oc.AddComponent<MeshFilter>().sharedMesh = MegaKit.OutlineMesh(part.Value);
                    MeshRenderer omr = oc.AddComponent<MeshRenderer>();
                    omr.sharedMaterial = _outlineMat;
                    omr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    oc.SetActive(false);
                    outline.Add(oc);
                }
            }
            if (outline.Count > 0) _outlines[index] = outline;
            // 点选用的碰撞体（不渲染）：与建筑脚印一致
            GameObject col = new GameObject("Selection box");
            col.transform.SetParent(g.transform, false);
            BoxCollider bc = col.AddComponent<BoxCollider>();
            bc.center = b.ColliderCenter;
            bc.size = b.Size;
            foreach (Vector3 top in b.ChimneyTops) _chimneyTops.Add(g.transform.TransformPoint(top));
            if (o.Kind == WorldObjectKind.House) _housePositions.Add(pos);
            if (o.Kind == WorldObjectKind.Workplace && o.Id == Job.Forestry)
                for (int i = 0; i < 4; i++)
                {
                    // 015：木料堆放在小屋背面（本地 -x，与门相反），沿背墙平放；以前按世界 +x 摆放，常常堵在门前的路上
                    Vector3 local = new Vector3(-4.0f - (i % 2) * 1.15f, 0.05f + (i / 2) * 1.0f, 0f);
                    GameObject log = PlaceholderWorld.Block(PrimitiveType.Cylinder, g.transform, g.transform.TransformPoint(local), new Vector3(1.1f, 7f, 1.1f), new Color(0.45f, 0.32f, 0.20f), true);
                    log.transform.rotation = g.transform.rotation * Quaternion.Euler(90f, 0, 0);
                    log.transform.position = g.transform.TransformPoint(local + new Vector3(0f, 0.55f, 0f));   // Block 把位置抬高了半个长度（按竖放算的），躺倒后放回地面
                }
            // 015：门的位置（模板：门在本地 +x 长边、第 lm/2-1+lm%2 个模块），给道路的终点用
            {
                float dhx = (b.Size.x - 2.2f) / 2f, dhz = (b.Size.z - 1.8f) / 2f;
                int lm = Mathf.RoundToInt(dhz);
                float zd = -dhz + 1f + 2f * (lm / 2 - 1 + lm % 2);
                Vector3 dp = g.transform.TransformPoint(new Vector3(dhx + 1.8f, 0f, zd));   // 道路终点：门外 1.8 m（画出来的路面边缘刚到墙）
                Vector3 dn = g.transform.TransformDirection(Vector3.right);
                _doors[index] = new Vector4(dp.x, dp.z, dn.x, dn.z);
            }
            if (dock) BuildDock(pos, yaw, b.Size);
            float pyaw = yaw;
            _pendingProps.Add(() => BuildProps(o, pos, pyaw, b));
            return g;
        }

        private const float DockDeck = 0.7f;
        private int _dockCount;
        /// <summary>016：画成码头的建筑数（测试工具报告用）。</summary>
        public int DockCount { get { return _dockCount; } }

        /// <summary>
        /// 016：木码头：建筑脚印外扩 1.6 m 的木板甲板（Medieval Village MegaKit 的 Floor_WoodDark，按实测尺寸铺满），
        /// 甲板四周每隔约 2.4 m 一根木桩（同一素材包的木角柱，压扁加长，插进水里）。合并成网格，只用于显示。
        /// </summary>
        private void BuildDock(Vector3 pos, float yaw, Vector3 size)
        {
            Vector2 tile = FloorTileSize();
            if (tile.x <= 0.1f) return;
            MegaKit.Assembly a = new MegaKit.Assembly();
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            float hx = size.x * 0.5f + 1.6f, hz = size.z * 0.5f + 1.6f;
            int nx = Mathf.CeilToInt(2f * hx / tile.x), nz = Mathf.CeilToInt(2f * hz / tile.y);
            for (int ix = 0; ix < nx; ix++)
                for (int iz = 0; iz < nz; iz++)
                {
                    Vector3 local = new Vector3(-hx + (ix + 0.5f) * tile.x, DockDeck - 0.02f, -hz + (iz + 0.5f) * tile.y);
                    a.Add("Floor_WoodDark", pos + rot * local, yaw);
                }
            for (float x = -hx; x <= hx + 0.01f; x += 2.4f)
                for (int side = -1; side <= 1; side += 2)
                {
                    a.Add("Corner_ExteriorWide_Wood", pos + rot * new Vector3(x, -1.4f, side * hz), yaw, 0.7f);
                }
            for (float z = -hz + 2.4f; z < hz - 0.01f; z += 2.4f)
                for (int side = -1; side <= 1; side += 2)
                    a.Add("Corner_ExteriorWide_Wood", pos + rot * new Vector3(side * hx, -1.4f, z), yaw, 0.7f);
            MegaKit.Built built = a.Build("Dock");
            Transform parent = new GameObject("Dock (presentation)").transform;
            parent.SetParent(_objectsRoot, false);
            foreach (KeyValuePair<string, Mesh> part in built.Parts)
            {
                GameObject c = new GameObject(part.Key);
                c.transform.SetParent(parent, false);
                c.AddComponent<MeshFilter>().sharedMesh = part.Value;
                MeshRenderer mr = c.AddComponent<MeshRenderer>();
                mr.sharedMaterial = MegaKit.Mat(part.Key);
            }
            _dockCount++;
        }

        private int _bridgeCount;
        /// <summary>016 阶段 4.1：桥的座数（测试工具报告用）。</summary>
        public int BridgeCount { get { return _bridgeCount; } }

        /// <summary>
        /// 016 阶段 4.1：道路真正渡河的地方（路线中间有水格、两头都是陆地）架一座木桥，与码头同一套木板与桩。
        /// 只看路线（Runtime 的表现层路线），不改路线本身；终点就在水格上的路（Core 把仓储放进了河里）不架桥，那是 Core 的问题，另行报告。
        /// </summary>
        private void BuildBridges()
        {
            Vector2 tile = FloorTileSize();
            if (tile.x <= 0.1f) return;
            MegaKit.Assembly a = new MegaKit.Assembly();
            HashSet<long> done = new HashSet<long>();
            foreach (int[] road in _world.Roads)
            {
                for (int i = 1; i + 1 < road.Length; i++)
                {
                    if (!_world.IsWater(road[i]) || _world.IsWater(road[i - 1])) continue;
                    int j = i;
                    while (j + 1 < road.Length && _world.IsWater(road[j + 1])) j++;
                    if (j + 1 >= road.Length) break;   // 终点在水里：不架桥
                    long key = ((long)Mathf.Min(road[i - 1], road[j + 1]) << 32) | (uint)Mathf.Max(road[i - 1], road[j + 1]);
                    if (done.Add(key)) { BridgeSpan(a, tile, road, i - 1, j + 1); _bridgeCount++; }
                    i = j;
                }
            }
            if (_bridgeCount == 0) return;
            MegaKit.Built built = a.Build("Bridges");
            Transform parent = new GameObject("Bridges (presentation)").transform;
            parent.SetParent(_objectsRoot, false);
            foreach (KeyValuePair<string, Mesh> part in built.Parts)
            {
                GameObject c = new GameObject(part.Key);
                c.transform.SetParent(parent, false);
                c.AddComponent<MeshFilter>().sharedMesh = part.Value;
                MeshRenderer mr = c.AddComponent<MeshRenderer>();
                mr.sharedMaterial = MegaKit.Mat(part.Key);
            }
        }

        /// <summary>
        /// 从陆地格 road[from] 到陆地格 road[to] 架一座直桥（不按网格折线走，免得桥在河里拐直角）：沿两格中心的连线找画出来的水面范围，
        /// 两头各伸到岸上 2.5 m，桥面略高出水面，两侧每 2.4 m 一根桩。
        /// </summary>
        private void BridgeSpan(MegaKit.Assembly a, Vector2 tile, int[] road, int from, int to)
        {
            Vector3 A = CellCenter(road[from]), B = CellCenter(road[to]), d = B - A;
            float total = d.magnitude;
            if (total < 0.1f) return;
            Vector3 dir = d / total;
            float t0 = -1f, t1 = -1f;
            for (float t = 0f; t <= total; t += 0.5f)
            {
                Vector3 p = A + dir * t;
                if (!NearWater(p.x, p.z, 0f)) continue;
                if (t0 < 0f) t0 = t;
                t1 = t;
            }
            if (t0 < 0f) return;
            t0 = Mathf.Max(0f, t0 - 2.5f); t1 = Mathf.Min(total, t1 + 2.5f);
            Vector3 p0 = A + dir * t0;
            float len = t1 - t0;
            const float deck = 0.45f, halfW = 1.3f;
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            int nz = Mathf.CeilToInt(len / tile.y), nx = Mathf.Max(1, Mathf.RoundToInt(2f * halfW / tile.x));
            for (int iz = 0; iz < nz; iz++)
                for (int ix = 0; ix < nx; ix++)
                    a.Add("Floor_WoodDark", p0 + rot * new Vector3(-halfW + (ix + 0.5f) * (2f * halfW / nx), deck, (iz + 0.5f) * len / nz), yaw);
            for (float z = 0f; z <= len + 0.01f; z += 2.4f)
                for (int side = -1; side <= 1; side += 2)
                    a.Add("Corner_ExteriorWide_Wood", p0 + rot * new Vector3(side * (halfW + 0.1f), deck - 1.5f, z), yaw, 0.6f);
        }

        private Vector2 _floorTile = new Vector2(-1f, -1f);
        /// <summary>Floor_WoodDark 一块的实际尺寸（米，x / z），量一次。</summary>
        private Vector2 FloorTileSize()
        {
            if (_floorTile.x > 0f) return _floorTile;
            MegaKit.Assembly a = new MegaKit.Assembly();
            if (!a.Add("Floor_WoodDark", Vector3.zero, 0f)) { _floorTile = Vector2.zero; return _floorTile; }
            Bounds bb = new Bounds(); bool any = false;
            foreach (KeyValuePair<string, Mesh> part in a.Build("measure floor").Parts) { if (!any) { bb = part.Value.bounds; any = true; } else bb.Encapsulate(part.Value.bounds); }
            _floorTile = new Vector2(Mathf.Max(0.5f, bb.size.x), Mathf.Max(0.5f, bb.size.z));
            return _floorTile;
        }

        /// <summary>选中建筑时在它的网格上叠一层白色描边（反向外壳）；只是显示，不改选中逻辑。</summary>
        private void UpdateOutline()
        {
            if (_sel == null) _sel = GetComponent<SelectionController>();
            int want = _sel != null && _sel.SelectedKind == SelectionController.Kind.Object ? _sel.SelectedObject : -1;
            if (want == _outlinedIndex) return;
            List<GameObject> list;
            if (_outlinedIndex >= 0 && _outlines.TryGetValue(_outlinedIndex, out list)) foreach (GameObject g in list) if (g != null) g.SetActive(false);
            _outlinedIndex = want;
            if (want >= 0 && _outlines.TryGetValue(want, out list)) foreach (GameObject g in list) if (g != null) g.SetActive(true);
        }

        private readonly List<System.Action> _pendingProps = new List<System.Action>();

        /// <summary>
        /// 015：中心空地边上的杂物（木箱堆、板车、石块，只用素材包里有的）：在中心空地外沿一圈、建筑之间的空地上按（种子，角度）挑位置，
        /// 不压路、不压建筑。并入区块的近处组（远处不显示）。只用于显示。
        /// </summary>
        private int _stallCount;
        /// <summary>016：中心空地边上的摊位数（测试工具报告用）。</summary>
        public int StallCount { get { return _stallCount; } }

        private void BuildPlazaProps()
        {
            Vector3 c = CellCenter(_world.CenterCell);
            MegaKit.Assembly a = new MegaKit.Assembly();
            int placed = 0;
            float clear = _cfg.props.roadClearance;
            // 016：中心空地边上 2–3 个摊位（面朝中心）、长凳、苹果桶；位置按（种子，角度）挑，不压路、不压建筑、不下水
            int stalls = 0;
            for (int i = 0; i < 24 && stalls < 3; i++)
            {
                float ang = (i / 24f + Hash01(i, 3, 221)) * Mathf.PI * 2f;
                float rad = _cfg.dirtRing.plazaRadius + 1.5f;
                float x = c.x + Mathf.Cos(ang) * rad, z = c.z + Mathf.Sin(ang) * rad;
                if (NearRoad(x, z, clear) || NearAnyBuilding(x, z, 2.2f) || NearWater(x, z, 3f)) continue;
                float face = Mathf.Atan2(c.x - x, c.z - z) * Mathf.Rad2Deg;   // 摊位正面朝中心
                if (a.Add(stalls == 1 ? "Stall_Cart_Empty" : "Stall_Empty", new Vector3(x, 0f, z), face)) { placed++; stalls++; _stallCount++; _plazaPropSpots.Add(new Vector3(x, 0f, z)); }
                Vector3 side = Quaternion.Euler(0f, face, 0f) * Vector3.right;
                if (a.Add("Barrel_Apples", new Vector3(x, 0f, z) + side * 1.6f, face + 30f)) placed++;
                if (Hash01(i, 5, 223) < 0.6f && a.Add("Bench", new Vector3(x, 0f, z) - side * 2.4f + Quaternion.Euler(0f, face, 0f) * Vector3.forward * 1.2f, face)) placed++;
            }
            for (int i = 0; i < 28; i++)
            {
                float ang = (i / 28f + Hash01(i, 7, 201) * 0.02f) * Mathf.PI * 2f;
                float rad = _cfg.dirtRing.plazaRadius + 2f + Hash01(i, 9, 203) * _cs * 0.9f;
                float x = c.x + Mathf.Cos(ang) * rad, z = c.z + Mathf.Sin(ang) * rad;
                if (NearRoad(x, z, clear) || NearAnyBuilding(x, z, 1.2f) || NearWater(x, z, 2.5f)) continue;
                float roll = Hash01(i, 11, 205), yaw = Hash01(i, 13, 207) * 360f;
                if (roll < 0.45f) { if (a.Add("Prop_Crate", new Vector3(x, 0f, z), yaw)) placed++; if (Hash01(i, 15, 209) < 0.6f && a.Add("Prop_Crate", new Vector3(x + 1.2f, 0f, z + 0.3f), yaw + 20f)) placed++; }
                else if (roll < 0.6f) { if (!NearAnyBuilding(x, z, 3f) && a.Add("Prop_Wagon", new Vector3(x, 0f, z), yaw)) placed++; }
                else if (roll < 0.85f) { for (int k = 0; k < 3; k++) if (a.Add(MegaKit.Stones[(i + k) % 4], new Vector3(x + k * 0.5f, 0f, z + (k % 2) * 0.4f), yaw + 40f * k)) placed++; }
            }
            if (placed == 0) return;
            _propCount += placed;
            MegaKit.Built pb = a.Build("Plaza props");
            Transform parent = new GameObject("Props plaza").transform;
            parent.SetParent(_objectsRoot, false);
            LodChunk chunk = Chunk(ChunkKey(c.x, c.z));
            foreach (KeyValuePair<string, Mesh> part in pb.Parts)
            {
                GameObject g = new GameObject(part.Key);
                g.transform.SetParent(parent, false);
                g.AddComponent<MeshFilter>().sharedMesh = part.Value;
                MeshRenderer mr = g.AddComponent<MeshRenderer>();
                mr.sharedMaterial = MegaKit.Mat(part.Key);
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                chunk.Near.Add(mr);
                if (!chunk.HasBounds) { chunk.Bounds = mr.bounds; chunk.HasBounds = true; } else chunk.Bounds.Encapsulate(mr.bounds);
            }
        }

        private bool NearRoad(float x, float z, float margin)
        {
            float m2 = margin * margin;
            for (int i = 0; i < _roadSegs.Count; i++)
            {
                Vector4 s = _roadSegs[i];
                float dx = s.z - s.x, dz = s.w - s.y;
                float len2 = dx * dx + dz * dz;
                float t = len2 < 1e-4f ? 0f : Mathf.Clamp01(((x - s.x) * dx + (z - s.y) * dz) / len2);
                float px = s.x + dx * t - x, pz = s.y + dz * t - z;
                if (px * px + pz * pz < m2) return true;
            }
            return false;
        }

        /// <summary>
        /// 015 检查：道路中线进入建筑墙体脚印（包围盒去掉 1 m 屋檐，再外扩 0.5 m）的段数与建筑数。0 = 没有道路从建筑底下穿过。
        /// </summary>
        public string RoadUnderBuildingReport(out int overlaps)
        {
            overlaps = 0;
            HashSet<int> hitBuildings = new HashSet<int>();
            foreach (KeyValuePair<int, Vector3> kv in _objectByIndex)
            {
                WorldObject o = _world.Objects[kv.Key];
                Vector3 e = ObjectExtents(o.Kind, o.Id);
                float ex = Mathf.Max(0.5f, e.x - 1f) + 0.5f, ez = Mathf.Max(0.5f, e.z - 1f) + 0.5f;   // 道路中线离墙至少 0.5 m
                foreach (Vector4 sg in _roadSegs)
                {
                    // 线段与扩大后的矩形相交（按 24 个采样点检查，足够细：段长不超过几米）
                    for (int t = 0; t <= 24; t++)
                    {
                        float u = t / 24f, x = Mathf.Lerp(sg.x, sg.z, u) - kv.Value.x, z = Mathf.Lerp(sg.y, sg.w, u) - kv.Value.y;
                        if (Mathf.Abs(x) < ex && Mathf.Abs(z) < ez) { overlaps++; hitBuildings.Add(kv.Key); break; }
                    }
                }
            }
            List<string> names = new List<string>(); foreach (int bi in hitBuildings) names.Add(_world.Objects[bi].Label + " @" + _world.CellX(_world.Objects[bi].Cell) + "," + _world.CellY(_world.Objects[bi].Cell));
            return "road segments over building walls: " + overlaps + " (buildings " + hitBuildings.Count + (names.Count > 0 ? ": " + string.Join("; ", names.ToArray()) : "") + "), road segments " + _roadSegs.Count;
        }

        /// <summary>015：点 (x, z) 周围 margin 米内有没有水格（按画出来的岸线：水格向外扩到 shoreT 格）。</summary>
        private bool NearWater(float x, float z, float margin)
        {
            float m = margin + _cs * Mathf.Clamp(0.5f - 6.5f / _cs, 0f, 0.25f) + 0.5f;
            for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int c = CellAt(new Vector3(x + dx * m, 0f, z + dz * m));
                    if (c >= 0 && _world.IsWater(c)) return true;
                }
            return false;
        }

        private bool NearAnyBuilding(float x, float z, float margin)
        {
            for (int i = 0; i < _buildingSpots.Count; i++)
            {
                Vector3 s = _buildingSpots[i];
                float dx = s.x - x, dz = s.y - z, r = s.z + margin;
                if (dx * dx + dz * dz < r * r) return true;
            }
            return false;
        }

        private bool NearOtherBuilding(float x, float z, float ownX, float ownZ)
        {
            for (int i = 0; i < _buildingSpots.Count; i++)
            {
                Vector3 s = _buildingSpots[i];
                if (Mathf.Abs(s.x - ownX) < 0.01f && Mathf.Abs(s.y - ownZ) < 0.01f) continue;
                float dx = s.x - x, dz = s.y - z;
                if (dx * dx + dz * dz < s.z * s.z) return true;
            }
            return false;
        }

        /// <summary>
        /// 建筑周围的细节物件：栅栏、木箱、板车、石块（只用 MegaKit 里有的；木桶、摊位、水井、花、木料堆素材里没有，不编）。
        /// 数量与位置由（种子，格，对象）确定；不压路（离路 ≥ roadClearance）、不压别的建筑、不压农田（田在单独的格）；无碰撞体；
        /// 并入区块的"近处"组，离相机超过 lod.nearDistance 就不显示。
        /// </summary>
        private void BuildProps(WorldObject o, Vector3 pos, float yaw, MegaKit.Built b)
        {
            VisualConfig.Props pc = _cfg.props;
            MegaKit.Assembly a = new MegaKit.Assembly();
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            float hx = (b.Size.x - 2.2f) / 2f, hz = (b.Size.z - 1.8f) / 2f;
            int salt = o.Id * 17 + (int)o.Kind * 5;
            int placed = 0;
            System.Func<float, float, bool> ok = (lx, lz) =>
            {
                Vector3 w = pos + rot * new Vector3(lx, 0f, lz);
                if (NearRoad(w.x, w.z, pc.roadClearance)) return false;
                if (NearWater(w.x, w.z, 2.5f)) return false;   // 015：不摆进水里
                if (NearOtherBuilding(w.x, w.z, pos.x, pos.z)) return false;
                return true;
            };
            System.Action<string, float, float, float> put = (model, lx, lz, localYaw) =>
            {
                if (!ok(lx, lz)) return;
                Vector3 w = pos + rot * new Vector3(lx, 0f, lz);
                if (a.Add(model, w, yaw + localYaw)) placed++;
            };
            // 栅栏：一段至少 3 块才放（单独一块看起来像掉在地上的木条）
            System.Action<float, float, float, float, int, int> fenceRun = (lx, lz, stepX, stepZ, count, skip) =>
            {
                List<Vector3> run = new List<Vector3>();
                for (int i = 0; i < count; i++) if (ok(lx + stepX * i, lz + stepZ * i)) run.Add(new Vector3(lx + stepX * i, 0f, lz + stepZ * i)); else run.Clear();
                if (run.Count < 3) return;
                for (int i = 0; i < run.Count; i++) put(MegaKit.Fence[(i + salt + skip) % 3], run[i].x, run[i].z, stepZ != 0f ? 90f : 0f);
            };
            if (Hash01(o.Cell, salt, 71) < pc.fenceChance) fenceRun(-hx - 2.6f, -hz + 1f, 0f, 2f, Mathf.RoundToInt(hz), 0);
            for (int end = -1; end <= 1; end += 2)
                if (Hash01(o.Cell, salt + end, 73) < pc.fenceChance * 0.7f) fenceRun(-hx - 2.6f, end * (hz + 2.4f), 2f, 0f, Mathf.RoundToInt(hx) + 1, end);
            int crates = Hash01(o.Cell, salt, 75) < pc.crateChance ? 1 + (int)(Hash01(o.Cell, salt, 76) * 2.99f) : 0;
            for (int i = 0; i < crates; i++)
                put("Prop_Crate", hx + 1.6f, (i % 2 == 0 ? 1 : -1) * (hz * 0.5f + 0.8f + i * 0.8f), 30f * i);   // 016：离门再远一点（门在 z ∈ [-2, 1]）
            if ((o.Kind == WorldObjectKind.Storage || (o.Kind == WorldObjectKind.Workplace && o.Id == Job.Farming)) && Hash01(o.Cell, salt, 77) < pc.wagonChance)
                put("Prop_Wagon", 0f, hz + 5.5f, 0f);
            // 016：Fantasy Props MegaKit 的木桶、水桶、麻袋、农产品箱、工作台（素材里有的才放；水井、木料堆素材里没有）
            int barrels = 1 + (int)(Hash01(o.Cell, salt, 91) * 2.99f);
            for (int i = 0; i < barrels; i++)
                put(i == 0 && Hash01(o.Cell, salt, 92) < 0.4f ? "Barrel_Apples" : "Barrel", hx + 1.1f, (i % 2 == 0 ? -1 : 1) * (hz - 0.6f - i * 0.5f), 37f * i);
            if (Hash01(o.Cell, salt, 93) < 0.7f) put("Bucket_Wooden_1", -hx - 1.0f, hz * 0.5f, 15f);   // 门在本地 +x 墙 z ∈ [-2, 1]：门这一侧只放墙角的木桶，其余放屋后
            if (Hash01(o.Cell, salt, 94) < 0.6f) { put("Bag", -hx - 1.1f, -hz + 0.8f, 20f); put("Bag", -hx - 1.2f, -hz + 1.5f, 75f); }
            if (o.Kind == WorldObjectKind.Storage || (o.Kind == WorldObjectKind.Workplace && (o.Id == Job.Farming || o.Id == Job.Cooking)))
            {
                put("FarmCrate_Apple", -hx - 1.3f, hz * 0.6f, 0f);
                put("Crate_Wooden", -hx - 1.3f, hz * 0.6f - 0.9f, 10f);   // 016：胡萝卜箱 5262 个三角形，换成普通木箱（性能）
            }
            if (o.Kind == WorldObjectKind.Workplace && (o.Id == Job.Crafting || o.Id == Job.Textile)) put("Workbench", -hx - 1.6f, -hz * 0.2f, 90f);
            int stones = Hash01(o.Cell, salt, 79) < pc.stoneChance ? 1 + (int)(Hash01(o.Cell, salt, 80) * 2.99f) : 0;
            for (int i = 0; i < stones; i++)
                put(MegaKit.Stones[(i + salt) % 4], hx + 2.5f + i * 1.2f, -hz - 1.5f + Hash01(o.Cell, salt, 81 + i) * 2f, 45f * i);
            if (placed == 0) return;
            _propCount += placed;
            MegaKit.Built pb = a.Build("Props " + o.Kind + o.Id);
            Transform parent = new GameObject("Props " + o.Kind + " " + o.Id).transform;
            parent.SetParent(_objectsRoot, false);
            LodChunk chunk = Chunk(ChunkKey(pos.x, pos.z));
            foreach (KeyValuePair<string, Mesh> part in pb.Parts)
            {
                GameObject c = new GameObject(part.Key);
                c.transform.SetParent(parent, false);
                c.AddComponent<MeshFilter>().sharedMesh = part.Value;
                MeshRenderer mr = c.AddComponent<MeshRenderer>();
                mr.sharedMaterial = MegaKit.Mat(part.Key);
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                chunk.Near.Add(mr);
                if (!chunk.HasBounds) { chunk.Bounds = mr.bounds; chunk.HasBounds = true; } else chunk.Bounds.Encapsulate(mr.bounds);
            }
        }

        /// <summary>
        /// 踩出的泥土与道路的遮罩（一次算好；季节只改颜色）。015：边缘不规则（米为单位的低频噪声 + 地面细噪声），由中心向外渐变到草地；
        /// 道路按线段画进来：中间 roadWidth 全是泥土，两侧 1.3 m 渐变，边缘也按噪声起伏。由（种子，坐标）决定。
        /// </summary>
        private void BuildDirtMask()
        {
            int pw = _world.Width * PixelsPerCell, ph = _world.Height * PixelsPerCell;
            _dirtMask = new float[pw * ph];
            float pxPerM = PixelsPerCell / _cs;
            foreach (Vector4 st in _dirtStamps)
            {
                float cx = st.x * pxPerM, cy = st.y * pxPerM, r = st.z * pxPerM;
                int ri = Mathf.CeilToInt(r * 1.5f + 1f);
                for (int y = Mathf.Max(0, Mathf.RoundToInt(cy) - ri); y <= Mathf.Min(ph - 1, Mathf.RoundToInt(cy) + ri); y++)
                    for (int x = Mathf.Max(0, Mathf.RoundToInt(cx) - ri); x <= Mathf.Min(pw - 1, Mathf.RoundToInt(cx) + ri); x++)
                    {
                        float wx = (x + 0.5f) / pxPerM, wz = (y + 0.5f) / pxPerM;
                        float d = Mathf.Sqrt((x + 0.5f - cx) * (x + 0.5f - cx) + (y + 0.5f - cy) * (y + 0.5f - cy)) / r;
                        // 016：去掉逐像素噪声（看起来像掉毛）；边界的细碎起伏交给着色器按泥土纹理做高度混合
                        d += (ValueNoise(wx / 3.5f, wz / 3.5f, 97) - 0.5f) * 0.6f + (ValueNoise(wx / 1.3f, wz / 1.3f, 98) - 0.5f) * 0.18f;
                        float k = 1f - Smooth(0.35f, 1.05f, d);
                        int i = y * pw + x;
                        if (k > _dirtMask[i]) _dirtMask[i] = k;
                    }
            }
            float hw = _cfg.dirtRing.roadWidth * 0.5f;
            _roadMask = new float[pw * ph];
            float[] roadTarget = _groundShaderOk ? _roadMask : _dirtMask;   // 016：新地面着色器里道路单独一个通道（用泥路纹理）
            foreach (Vector4 sg in _roadSegs)
            {
                float minX = Mathf.Min(sg.x, sg.z) - hw - 2f, maxX = Mathf.Max(sg.x, sg.z) + hw + 2f;
                float minZ = Mathf.Min(sg.y, sg.w) - hw - 2f, maxZ = Mathf.Max(sg.y, sg.w) + hw + 2f;
                float dx = sg.z - sg.x, dz = sg.w - sg.y, len2 = Mathf.Max(1e-4f, dx * dx + dz * dz);
                for (int y = Mathf.Max(0, Mathf.FloorToInt(minZ * pxPerM)); y <= Mathf.Min(ph - 1, Mathf.CeilToInt(maxZ * pxPerM)); y++)
                    for (int x = Mathf.Max(0, Mathf.FloorToInt(minX * pxPerM)); x <= Mathf.Min(pw - 1, Mathf.CeilToInt(maxX * pxPerM)); x++)
                    {
                        float wx = (x + 0.5f) / pxPerM, wz = (y + 0.5f) / pxPerM;
                        float t = Mathf.Clamp01(((wx - sg.x) * dx + (wz - sg.y) * dz) / len2);
                        float px = sg.x + dx * t - wx, pz = sg.y + dz * t - wz;
                        float dist = Mathf.Sqrt(px * px + pz * pz) + (ValueNoise(wx / 2.5f, wz / 2.5f, 99) - 0.5f) * 1.1f;
                        float k = 1f - Smooth(hw - 0.3f, hw + 1.3f, dist);
                        int i = y * pw + x;
                        if (k > roadTarget[i]) roadTarget[i] = k;
                    }
            }
        }


        // ---------- 015 地面近景细节、路边草丛 ----------

        private bool _groundDetailOn;
        private int _tuftCount;
        /// <summary>015：地面细节着色器是否在用；路边草丛棵数（测试工具报告用）。</summary>
        public bool GroundDetailOn { get { return _groundDetailOn; } }
        public int TuftCount { get { return _tuftCount; } }

        /// <summary>
        /// 015：可平铺的地面细节贴图（256 × 256，灰度，0.5 = 不变）：中频起伏（周期对齐的值噪声）+ 短草叶斑点（明暗各半，略倾斜）。
        /// 由（种子，像素坐标）决定，不用外部资源。
        /// </summary>
        private Texture2D DetailTexture()
        {
            const int n = 256;
            float[] v = new float[n * n];
            const int period = 8;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float fx = x * period / (float)n, fy = y * period / (float)n;
                    int x0 = (int)fx, y0 = (int)fy;
                    float tx = fx - x0, ty = fy - y0;
                    tx = tx * tx * (3 - 2 * tx); ty = ty * ty * (3 - 2 * ty);
                    float a = Mathf.Lerp(Hash01(x0 % period, y0 % period, 301), Hash01((x0 + 1) % period, y0 % period, 301), tx);
                    float b = Mathf.Lerp(Hash01(x0 % period, (y0 + 1) % period, 301), Hash01((x0 + 1) % period, (y0 + 1) % period, 301), tx);
                    v[y * n + x] = 0.5f + (Mathf.Lerp(a, b, ty) - 0.5f) * 0.30f + (Hash01(x, y, 303) - 0.5f) * 0.10f;
                }
            for (int i = 0; i < 5200; i++)
            {
                int bx = (int)(Hash01(i, 1, 305) * n), by = (int)(Hash01(i, 2, 307) * n);
                int len = 2 + (int)(Hash01(i, 3, 309) * 4f);
                float lean = (Hash01(i, 4, 311) - 0.5f) * 0.8f;
                float tone = Hash01(i, 5, 313) < 0.5f ? -0.22f : 0.16f;
                for (int k = 0; k < len; k++)
                {
                    int px = ((bx + Mathf.RoundToInt(lean * k)) % n + n) % n, py = (by + k) % n;
                    v[py * n + px] += tone * (1f - k / (float)(len + 1));
                }
            }
            Color32[] px32 = new Color32[n * n];
            for (int i = 0; i < n * n; i++) { byte c = (byte)Mathf.Clamp(Mathf.RoundToInt(v[i] * 255f), 0, 255); px32[i] = new Color32(c, c, c, 255); }
            Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, true);
            t.wrapMode = TextureWrapMode.Repeat;
            t.filterMode = FilterMode.Trilinear;
            t.anisoLevel = 4;
            t.SetPixels32(px32);
            t.Apply(true);
            return t;
        }

        /// <summary>
        /// 015：路边草丛：沿道路两侧（离路面中线 半宽 + 0.3–1.1 m）每隔约 1.6 m 按（种子，位置）决定放不放一丛小草（冠径 0.5–1.1 m）；
        /// 不放在别的路面上、建筑旁、水里。只在近处显示（并入区块的近处组）。用装饰植被材质的灌木色，冬季积雪。
        /// </summary>
        /// <summary>
        /// 016：小植物与石块（Stylized Nature MegaKit 的草丛、花丛、蕨类、灌木、石块；只在近处画）：
        /// - 道路两侧每隔约 1.6 m 按概率一丛草（高 0.5–0.9 m），不长在路面、院子泥土、建筑旁、水里；
        /// - 每座建筑院子外缘一圈：花丛、蕨类、灌木、石块（6–10 件）；
        /// - 聚落周边的草地上稀疏地散布草丛与花（每格 3–6 件）。全部由（种子，坐标）决定。
        /// </summary>
        private void BuildSmallPlants()
        {
            float hw = _cfg.dirtRing.roadWidth * 0.5f;
            _tuftCount = 0;
            for (int si = 0; si < _roadSegs.Count; si++)
            {
                Vector4 sg = _roadSegs[si];
                Vector2 a = new Vector2(sg.x, sg.y), b = new Vector2(sg.z, sg.w);
                float len = Vector2.Distance(a, b);
                if (len < 0.01f) continue;
                Vector2 dir = (b - a) / len, nrm = new Vector2(-dir.y, dir.x);
                int steps = Mathf.Max(1, Mathf.RoundToInt(len / 1.6f));
                for (int k = 0; k < steps; k++)
                    for (int side = -1; side <= 1; side += 2)
                    {
                        int qx = Mathf.RoundToInt((sg.x + sg.z) * 4f) + k * 7, qz = Mathf.RoundToInt((sg.y + sg.w) * 4f) + side * 13;
                        if (Hash01(qx, qz, 321) > _cfg.groundDetail.tuftChance) continue;
                        float along = (k + Hash01(qx, qz, 323)) / steps * len;
                        Vector2 q = a + dir * along + nrm * (side * (hw + 0.4f + Hash01(qx, qz, 325) * 0.9f));
                        if (NearRoad(q.x, q.y, hw + 0.2f) || NearAnyBuilding(q.x, q.y, 0.6f) || NearWater(q.x, q.y, 0.5f) || InDirtYard(q.x, q.y)) continue;
                        bool flower = Hash01(qx, qz, 333) < 0.18f;
                        _trees.Add(flower ? TreeSystem.Kind.Flower : TreeSystem.Kind.Grass, (int)(Hash01(qx, qz, 335) * 6f), new Vector3(q.x, 0f, q.y),
                            flower ? 0.55f + 0.3f * Hash01(qx, qz, 327) : 0.5f + 0.4f * Hash01(qx, qz, 327), Hash01(qx, qz, 331) * 360f, Hash01(qx, qz, 329), 0.5f, false, false);
                        _tuftCount++;
                    }
            }
            // 院子外缘
            for (int bi = 0; bi < _buildingSpots.Count; bi++)
            {
                Vector3 sp = _buildingSpots[bi];
                int n = 6 + (int)(Hash01(bi, 1, 341) * 5f);
                for (int i = 0; i < n; i++)
                {
                    float ang = Hash01(bi, i, 343) * Mathf.PI * 2f, rad = sp.z + 1.2f + Hash01(bi, i, 345) * 3.5f;
                    float x = sp.x + Mathf.Cos(ang) * rad, z = sp.y + Mathf.Sin(ang) * rad;
                    if (NearRoad(x, z, hw + 0.6f) || NearAnyBuilding(x, z, 0.4f) || NearWater(x, z, 0.8f)) continue;
                    float roll = Hash01(bi, i, 347);
                    TreeSystem.Kind kind = roll < 0.40f ? TreeSystem.Kind.Flower : roll < 0.60f ? TreeSystem.Kind.Fern : roll < 0.82f ? TreeSystem.Kind.Shrub : TreeSystem.Kind.Rock;
                    float H = kind == TreeSystem.Kind.Shrub ? 1.0f + 0.6f * Hash01(bi, i, 349) : kind == TreeSystem.Kind.Rock ? 0.4f + 0.5f * Hash01(bi, i, 349) : 0.6f + 0.35f * Hash01(bi, i, 349);
                    _trees.Add(kind, (int)(Hash01(bi, i, 351) * 6f), new Vector3(x, 0f, z), H, Hash01(bi, i, 353) * 360f, Hash01(bi, i, 355), 0.5f, false, Hash01(bi, i, 357) < 0.5f);
                    _tuftCount++;
                }
            }
            // 聚落周边草地
            int cx0 = _world.CellX(_world.CenterCell), cy0 = _world.CellY(_world.CenterCell);
            for (int y = cy0 - 9; y <= cy0 + 9; y++)
                for (int x = cx0 - 9; x <= cx0 + 9; x++)
                {
                    if (!_world.InBounds(x, y)) continue;
                    int cell = _world.CellOf(x, y);
                    if (_world.IsWater(cell) || _world.TreeCount(cell) > 2) continue;
                    int n = 2 + (int)(Hash01(x, y, 361) * 3f);   // 016：每格 2–4 件（3–6 时近景帧率掉得太多）
                    for (int i = 0; i < n; i++)
                    {
                        float px = (x + Hash01(x * 16 + i, y, 363)) * _cs, pz = (y + Hash01(x, y * 16 + i, 365)) * _cs;
                        if (NearRoad(px, pz, hw + 0.3f) || NearAnyBuilding(px, pz, 0.6f) || NearWater(px, pz, 0.5f) || InDirtYard(px, pz) || IsFieldCell(CellAt(new Vector3(px, 0f, pz)))) continue;
                        bool flower = Hash01(x + i, y - i, 367) < 0.3f;
                        _trees.Add(flower ? TreeSystem.Kind.Flower : TreeSystem.Kind.Grass, (int)(Hash01(x - i, y + i, 369) * 6f), new Vector3(px, 0f, pz),
                            flower ? 0.6f + 0.3f * Hash01(x, y + i, 371) : 0.55f + 0.45f * Hash01(x, y + i, 371), Hash01(x + i, y, 373) * 360f, Hash01(x, y + i * 2, 375), 0.5f, false, false);
                        _tuftCount++;
                    }
                }
        }

        private HashSet<int> _fieldCells;
        private bool IsFieldCell(int cell)
        {
            if (_fieldCells == null)
            {
                _fieldCells = new HashSet<int>();
                foreach (WorldObject o in _world.Objects) if (o.Kind == WorldObjectKind.Field) _fieldCells.Add(o.Cell);
            }
            return cell >= 0 && _fieldCells.Contains(cell);
        }

        /// <summary>015：点在某个泥土圈 / 中心空地的内圈里（草丛不长在踩实的院子里）。</summary>
        private bool InDirtYard(float x, float z)
        {
            foreach (Vector4 st in _dirtStamps) { float dx = st.x - x, dz = st.y - z, r = st.z * 0.85f; if (dx * dx + dz * dz < r * r) return true; }
            return false;
        }

        private void BuildRoadTufts()
        {
            if (_trees != null && _trees.Available) { BuildSmallPlants(); return; }

            Transform root = new GameObject("Decor road tufts (presentation)").transform;
            root.SetParent(_root, false);
            float hw = _cfg.dirtRing.roadWidth * 0.5f;
            Dictionary<long, VisualMeshes.MergedBuilder> sets = new Dictionary<long, VisualMeshes.MergedBuilder>();
            _tuftCount = 0;
            for (int si = 0; si < _roadSegs.Count; si++)
            {
                Vector4 sg = _roadSegs[si];
                Vector2 a = new Vector2(sg.x, sg.y), b = new Vector2(sg.z, sg.w);
                float len = Vector2.Distance(a, b);
                if (len < 0.01f) continue;
                Vector2 dir = (b - a) / len, nrm = new Vector2(-dir.y, dir.x);
                int steps = Mathf.Max(1, Mathf.RoundToInt(len / 1.6f));
                for (int k = 0; k < steps; k++)
                    for (int side = -1; side <= 1; side += 2)
                    {
                        int qx = Mathf.RoundToInt((sg.x + sg.z) * 4f) + k * 7, qz = Mathf.RoundToInt((sg.y + sg.w) * 4f) + side * 13;
                        if (Hash01(qx, qz, 321) > _cfg.groundDetail.tuftChance) continue;
                        float along = (k + Hash01(qx, qz, 323)) / steps * len;
                        float off = hw + 0.3f + Hash01(qx, qz, 325) * 0.8f;
                        Vector2 q = a + dir * along + nrm * (side * off);
                        if (NearRoad(q.x, q.y, hw + 0.2f) || NearAnyBuilding(q.x, q.y, 0.6f) || NearWater(q.x, q.y, 0.5f) || InDirtYard(q.x, q.y)) continue;
                        float r = 0.18f + Hash01(qx, qz, 327) * 0.22f;
                        long key = ChunkKey(q.x, q.y);
                        VisualMeshes.MergedBuilder mb;
                        if (!sets.TryGetValue(key, out mb)) { mb = new VisualMeshes.MergedBuilder(); sets[key] = mb; }
                        mb.Tint = VisualMeshes.FoliageTint(PalShrub, 0.75f + 0.25f * Hash01(qx, qz, 329), 0.9f);   // 015：灌木色偏亮一档（阔叶 B 色秋天是亮黄，像撒了一地金币）
                        mb.AddCrown(new Vector3(q.x, -0.08f, q.y), r, 0.55f, Hash01(qx, qz, 331));
                        _tuftCount++;
                    }
            }
            foreach (KeyValuePair<long, VisualMeshes.MergedBuilder> kv in sets)
                EmitMesh(root, "Road tufts " + kv.Key, kv.Value, _foliageMat, Chunk(kv.Key), true);
        }

        // ---------- 确定性哈希（只用于显示：种子 + 坐标）----------

        private float Hash01(int x, int y, int salt)
        {
            unchecked
            {
                ulong z = _host.Session.Seed ^ ((ulong)(uint)x * 0x9E3779B97F4A7C15UL) ^ ((ulong)(uint)y * 0xC2B2AE3D27D4EB4FUL) ^ ((ulong)(uint)salt * 0x165667B19E3779F9UL);
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                z ^= z >> 31;
                return (z >> 40) / (float)(1UL << 24);
            }
        }
    }
}
