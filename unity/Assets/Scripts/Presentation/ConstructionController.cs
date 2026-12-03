using System.Collections.Generic;
using Colony.Core.Construction;
using Colony.Runtime;
using UnityEngine;

namespace Weitian.Unity
{
    /// <summary>
    /// C2 建造界面（最小可玩版，ADR-0048）：选择建筑 → 鼠标处显示占地预览（绿 / 黄 / 红，按建造格逐格画）→ 左键确认 → 以命令进入 Core；
    /// 道路工具：按下拖动出一条横平竖直的线，松开确认（过水的格自动成为桥）。
    /// 工地与建筑：按 Core 的工地登记表画方块（施工中按进度升高、半成品色；建成后实色；道路 / 桥为平板），工地上方显示进度。
    /// 合法性只调用 Core 的同一套检查（ConstructionView → ConstructionPlayerView），这里没有任何规则。
    /// </summary>
    public sealed class ConstructionController : MonoBehaviour
    {
        private RuntimeHost _host;
        private WorldRenderer _renderer;
        private PlayerHud _hud;
        private ConstructionView _view;
        private object _simSeen;

        private bool _open;
        private int _def = -1;
        private bool _road;
        private int _rotation;
        private bool _dragging;
        private int _dragX, _dragY;
        private PlacementResult _preview;
        private bool _hasPreview;
        private int _previewX0, _previewY0, _previewX1, _previewY1;
        private string _previewText = "";
        private string _feedback = "";
        private int _pendingSites = -1;
        private int _pendingRejects = -1;
        private long _pendingTick = -1;

        private Transform _root;
        private readonly List<GameObject> _previewQuads = new List<GameObject>();
        private readonly Dictionary<int, GameObject> _siteObjects = new Dictionary<int, GameObject>();
        private readonly Dictionary<int, long> _siteShown = new Dictionary<int, long>();
        private GameObject _ghost;
        private string _ghostKey;
        private bool _forced;
        private int _forcedX, _forcedY;
        private readonly List<Rect> _uiRects = new List<Rect>();
        private Vector2 _listScroll;

        private static ConstructionController _instance;

        /// <summary>C2.1：左下角建造区（按钮 + 打开时的面板）占用的矩形，界面单位（与 PlayerHud 同一缩放）。提示框据此避让。</summary>
        public static Rect PanelRect { get; private set; }

        /// <summary>建造模式打开（或鼠标在建造面板上）时，点选控制器不处理左键。</summary>
        public static bool Blocks(Vector2 guiPoint)
        {
            if (_instance == null) return false;
            if (_instance._def >= 0 || _instance._road) return true;
            return _instance.IsOverUi(guiPoint);
        }

        public bool IsOpen { get { return _open; } }
        public int SelectedDef { get { return _def; } }
        public bool RoadTool { get { return _road; } }
        public ConstructionView View { get { return _view; } }
        public int ShownSites { get { return _siteObjects.Count; } }
        /// <summary>A1 测试：某个工地当前显示用的物体（没有为 null）。</summary>
        public GameObject SiteObject(int site) { GameObject g; return _siteObjects.TryGetValue(site, out g) ? g : null; }

        private void Awake()
        {
            _instance = this;
            _host = GetComponent<RuntimeHost>();
            _renderer = GetComponent<WorldRenderer>();
            _hud = GetComponent<PlayerHud>();
        }

        private float Lot { get { return _renderer.CellSize / ConstructionParams.LotsPerCell; } }
        private static float Scale { get { return Mathf.Max(1f, Screen.height / 900f); } }

        private bool IsOverUi(Vector2 guiPoint)
        {
            Vector2 p = guiPoint / Scale;
            foreach (Rect r in _uiRects) if (r.Contains(p)) return true;
            return false;
        }

        private void EnsureSession()
        {
            if (_host == null || _host.Session == null || _renderer == null || _renderer.World == null) return;
            if (ReferenceEquals(_simSeen, _host.Session.Simulation) && _view != null) return;
            _simSeen = _host.Session.Simulation;
            _view = new ConstructionView(_host.Session);
            if (_root != null) Destroy(_root.gameObject);
            _root = new GameObject("Weitian Construction").transform;
            _previewQuads.Clear();
            _siteObjects.Clear();
            _siteShown.Clear();
            _def = -1;
            _road = false;
            _dragging = false;
        }

        // ---------- 选择与预览 ----------

        public void SelectBuilding(int def) { _def = def; _road = false; _dragging = false; _open = true; }
        public void SelectRoad() { _def = -1; _road = true; _dragging = false; _open = true; }
        public void StopPlacing() { _def = -1; _road = false; _dragging = false; HidePreview(); }
        public void Rotate() { _rotation = (_rotation + 1) & 3; }

        private bool MouseLot(Vector2 screen, out int lx, out int ly)
        {
            lx = ly = -1;
            Camera cam = Camera.main;
            if (cam == null) return false;
            Ray ray = cam.ScreenPointToRay(screen);
            if (Mathf.Abs(ray.direction.y) < 1e-4f) return false;
            float t = -ray.origin.y / ray.direction.y;
            if (t < 0) return false;
            Vector3 p = ray.origin + ray.direction * t;
            lx = Mathf.FloorToInt(p.x / Lot);
            ly = Mathf.FloorToInt(p.z / Lot);
            return true;
        }

        /// <summary>某个建造格（屏幕坐标）上的建筑预览：占地以鼠标格为中心。供测试调用。</summary>
        public PlacementResult PreviewBuildingAtLot(int def, int lx, int ly, int rotation, out int x, out int y)
        {
            int w, h;
            ConstructionModel.Footprint(_view.Player.Parameters, def, rotation, out w, out h);
            x = lx - w / 2;
            y = ly - h / 2;
            return _view.Player.CheckBuilding(def, x, y, rotation);
        }

        private void Update()
        {
            EnsureSession();
            if (_view == null) return;
            if (Input.GetKeyDown(KeyCode.B)) { _open = !_open; if (!_open) StopPlacing(); }
            if (_def >= 0 || _road)
            {
                if (Input.GetKeyDown(KeyCode.Escape) || Input.GetMouseButtonDown(1)) StopPlacing();
                if (Input.GetKeyDown(KeyCode.R)) Rotate();
            }
            UpdatePreview();
            CheckFeedback();
            SyncSites();
        }

        private void UpdatePreview()
        {
            _hasPreview = false;
            if (_def < 0 && !_road) { HidePreview(); return; }
            Vector2 mouse = Input.mousePosition;
            Vector2 gui = new Vector2(mouse.x, Screen.height - mouse.y);
            bool overUi = IsOverUi(gui) || (_hud != null && _hud.IsOverUi(gui));
            int lx, ly;
            if (_forced) { lx = _forcedX; ly = _forcedY; overUi = true; }   // 测试：固定预览位置，不接受点击
            else if (!MouseLot(mouse, out lx, out ly)) { HidePreview(); return; }
            if (_road)
            {
                if (!_dragging && Input.GetMouseButtonDown(0) && !overUi) { _dragging = true; _dragX = lx; _dragY = ly; }
                int x0 = _dragging ? _dragX : lx, y0 = _dragging ? _dragY : ly;
                int x1 = lx, y1 = ly;
                if (Mathf.Abs(x1 - x0) >= Mathf.Abs(y1 - y0)) y1 = y0; else x1 = x0; // 只取主方向：横平竖直
                _preview = _view.Player.CheckRoad(x0, y0, x1, y1);
                _previewX0 = x0; _previewY0 = y0; _previewX1 = x1; _previewY1 = y1;
                _hasPreview = true;
                _previewText = _view.DescribePlacement(-1, _preview);
                ShowPreview(_preview);
                if (_dragging && Input.GetMouseButtonUp(0))
                {
                    _dragging = false;
                    if (_preview.IsValid) { _view.PlaceRoad(x0, y0, x1, y1); ExpectResult(); }
                    else _feedback = UiText.Format(UiText.Language, "build.rejected", ConstructionView.ReasonText(_preview.Reasons));
                }
                return;
            }
            int bx, by;
            _preview = PreviewBuildingAtLot(_def, lx, ly, _rotation, out bx, out by);
            _previewX0 = bx; _previewY0 = by;
            _hasPreview = true;
            _previewText = _view.DescribePlacement(_def, _preview);
            ShowPreview(_preview);
            ShowGhost(_def, _preview, _rotation);
            if (Input.GetMouseButtonDown(0) && !overUi)
            {
                if (_preview.IsValid) { _view.PlaceBuilding(_def, bx, by, _rotation); ExpectResult(); }
                else _feedback = UiText.Format(UiText.Language, "build.rejected", ConstructionView.ReasonText(_preview.Reasons));
            }
        }

        /// <summary>命令下一个 tick 才执行：记住现在的工地数与拒绝数，执行后报告结果（放置成功 / 被拒绝的原因）。</summary>
        private void ExpectResult()
        {
            _pendingSites = _view.Player.SiteCount;
            _pendingRejects = _view.Player.Rejected;
            _pendingTick = _host.Session.Simulation.Tick;
        }

        private void CheckFeedback()
        {
            if (_pendingTick < 0 || _host.Session.Simulation.Tick <= _pendingTick) return;
            ConstructionPlayerView p = _view.Player;
            if (p.SiteCount > _pendingSites) _feedback = UiText.Format(UiText.Language, "build.placed", ConstructionView.DefName(p.SiteDef(p.SiteCount)));
            else if (p.Rejected > _pendingRejects) _feedback = UiText.Format(UiText.Language, "build.rejected", ConstructionView.ReasonText(p.LastReject));
            _pendingTick = -1;
        }

        private static Color StatusColor(int status)
        {
            if (status == PlacementStatus.Invalid) return new Color(0.86f, 0.18f, 0.15f);
            if (status == PlacementStatus.Warning) return new Color(0.95f, 0.78f, 0.15f);
            return new Color(0.25f, 0.80f, 0.30f);
        }

        private void ShowPreview(PlacementResult r)
        {
            int n = r.W * r.H;
            if (n > 400) n = 400;
            while (_previewQuads.Count < n) _previewQuads.Add(NewQuad("Preview"));
            Material mat = PlaceholderWorld.Colored(StatusColor(r.Status));
            float lot = Lot;
            int i = 0;
            for (int j = 0; j < r.H && i < n; j++)
            {
                for (int k = 0; k < r.W && i < n; k++)
                {
                    GameObject q = _previewQuads[i++];
                    q.SetActive(true);
                    q.transform.position = new Vector3((r.X + k + 0.5f) * lot, 0.35f, (r.Y + j + 0.5f) * lot);
                    q.transform.localScale = new Vector3(lot * 0.9f, lot * 0.9f, 1f);
                    q.GetComponent<Renderer>().sharedMaterial = mat;
                }
            }
            for (; i < _previewQuads.Count; i++) _previewQuads[i].SetActive(false);
        }

        private void HidePreview()
        {
            foreach (GameObject q in _previewQuads) if (q != null) q.SetActive(false);
            if (_ghost != null) _ghost.SetActive(false);
        }

        /// <summary>A1 测试：把建筑预览固定在某个建造格（不读鼠标、不接受点击）；ClearDebugPreview 恢复。</summary>
        public void DebugPreviewAt(int def, int lx, int ly, int rotation) { SelectBuilding(def); _rotation = rotation & 3; _forced = true; _forcedX = lx; _forcedY = ly; }
        public void ClearDebugPreview() { _forced = false; StopPlacing(); _open = false; }

        /// <summary>A1：预览时在占地上叠一个完工模型（无碰撞体），与之后建成的位置、朝向完全相同。</summary>
        private void ShowGhost(int def, PlacementResult r, int rotation)
        {
            ProductionCatalog cat = ProductionCatalog.Instance;
            GameObject prefab = cat == null ? null : cat.Get(ConstructionView.DefKey(def));
            string key = def + "/" + rotation;
            if (prefab == null) { if (_ghost != null) _ghost.SetActive(false); return; }
            if (_ghost == null || _ghostKey != key)
            {
                if (_ghost != null) Destroy(_ghost);
                _ghost = Place(prefab, r.X, r.Y, r.W, r.H, rotation, "Preview model");
                _ghostKey = key;
            }
            _ghost.SetActive(true);
            _ghost.transform.position = FootprintCenter(r.X, r.Y, r.W, r.H);
        }

        private Vector3 FootprintCenter(int x, int y, int w, int h) { return new Vector3((x + w * 0.5f) * Lot, 0f, (y + h * 0.5f) * Lot); }

        /// <summary>A1：实例化一个生产 Prefab：原点 = 占地中心地面，朝向 = Core 的 rotation × 90°（2×3 在 rotation 1 / 3 时变成 3×2，与 Core 占地互换一致）。collider = false 时去掉碰撞体。</summary>
        private GameObject Place(GameObject prefab, int x, int y, int w, int h, int rotation, string name, bool collider = false)
        {
            GameObject go = Instantiate(prefab, _root, false);
            go.name = name + " (" + prefab.name + ")";
            go.transform.position = FootprintCenter(x, y, w, h);
            go.transform.rotation = Quaternion.Euler(0f, rotation * 90f, 0f);
            if (!collider) foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) Destroy(c);
            return go;
        }

        private GameObject NewQuad(string name)
        {
            GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = name;
            q.transform.SetParent(_root, false);
            q.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            Destroy(q.GetComponent<Collider>());
            q.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return q;
        }

        // ---------- 工地与建筑的显示 ----------

        private static Color DefColor(int def)
        {
            switch (ConstructionView.DefKey(def))
            {
                case "hut": return new Color(0.72f, 0.62f, 0.38f);
                case "wood_house": return new Color(0.55f, 0.38f, 0.22f);
                case "tile_house": return new Color(0.62f, 0.32f, 0.26f);
                case "warehouse": case "granary": case "woodshed": return new Color(0.50f, 0.40f, 0.30f);
                case "carpentry": case "brick_kiln": return new Color(0.58f, 0.36f, 0.28f);
                case "school": return new Color(0.70f, 0.66f, 0.55f);
                case "road": return new Color(0.56f, 0.48f, 0.36f);
                case "bridge": return new Color(0.45f, 0.32f, 0.20f);
                default: return new Color(0.48f, 0.44f, 0.36f);
            }
        }

        private static float DefHeight(int def)
        {
            switch (ConstructionView.DefKey(def))
            {
                case "warehouse": case "granary": return 5f;
                case "school": case "carpentry": case "brick_kiln": return 4.5f;
                case "gathering_hut": case "woodshed": return 2.8f;
                default: return 3.5f;
            }
        }

        private void SyncSites()
        {
            ConstructionPlayerView p = _view.Player;
            for (int s = 1; s <= p.SiteCount; s++)
            {
                int state = p.SiteState(s);
                int progress = p.SiteProgressPermille(s);
                // 道路 / 桥的外观取决于四邻（A1）：邻格变化时也要重画
                long key = state * 10000L + progress + (p.Parameters.Kind[p.SiteDef(s)] != BuildingKind.Building ? 100000000L * (1 + p.RoadMask(p.SiteX(s), p.SiteY(s))) : 0L);
                long shown;
                if (_siteShown.TryGetValue(s, out shown) && shown == key) continue;
                _siteShown[s] = key;
                GameObject old;
                if (_siteObjects.TryGetValue(s, out old)) { Destroy(old); _siteObjects.Remove(s); }
                if (state == ConstructionState.Cancelled) continue;
                _siteObjects[s] = BuildSiteObject(p, s, state, progress);
            }
        }

        private GameObject BuildSiteObject(ConstructionPlayerView p, int site, int state, int progress)
        {
            int def = p.SiteDef(site);
            int w, h;
            ConstructionModel.Footprint(p.Parameters, def, p.SiteRotation(site), out w, out h);
            float lot = Lot;
            Vector3 center = new Vector3((p.SiteX(site) + w * 0.5f) * lot, 0f, (p.SiteY(site) + h * 0.5f) * lot);
            Vector3 size = new Vector3(w * lot, 0f, h * lot);
            GameObject go = new GameObject("Site " + site + " " + ConstructionView.DefKey(def));
            go.transform.SetParent(_root, false);
            int kind = p.Parameters.Kind[def];
            bool done = state == ConstructionState.Complete;
            Color c = DefColor(def);
            GameObject prod = ProductionObject(p, site, def, kind, state, w, h, go.transform);
            if (prod != null) return go;
            if (kind != BuildingKind.Building)
            {
                float y = kind == BuildingKind.Bridge ? 0.55f : 0.08f;
                Color col = done ? c : Color.Lerp(c, new Color(0.85f, 0.80f, 0.65f), 0.55f);
                PlaceholderWorld.Block(PrimitiveType.Cube, go.transform, center + new Vector3(0, y, 0), new Vector3(size.x * 0.96f, 0.12f, size.z * 0.96f), col, false);
                return go;
            }
            // 地基（工地边界）
            PlaceholderWorld.Block(PrimitiveType.Cube, go.transform, center, new Vector3(size.x, 0.18f, size.z), new Color(0.42f, 0.36f, 0.28f), false);
            float full = DefHeight(def);
            if (done)
            {
                PlaceholderWorld.Block(PrimitiveType.Cube, go.transform, center + new Vector3(0, 0.18f, 0), new Vector3(size.x * 0.9f, full, size.z * 0.9f), c, false);
                PlaceholderWorld.Block(PrimitiveType.Cube, go.transform, center + new Vector3(0, 0.18f + full, 0), new Vector3(size.x * 0.96f, 0.5f, size.z * 0.96f), c * 0.7f, false);
                return go;
            }
            // 施工中：按进度升高的框架（浅色），四角立柱
            float hgt = Mathf.Max(0.3f, full * progress / 1000f);
            Color frame = state == ConstructionState.Paused ? new Color(0.55f, 0.55f, 0.55f) : new Color(0.86f, 0.74f, 0.50f);
            PlaceholderWorld.Block(PrimitiveType.Cube, go.transform, center + new Vector3(0, 0.18f, 0), new Vector3(size.x * 0.8f, hgt, size.z * 0.8f), frame, false);
            float px = size.x * 0.46f, pz = size.z * 0.46f;
            foreach (Vector2 corner in new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(1, 1) })
                PlaceholderWorld.Block(PrimitiveType.Cube, go.transform, center + new Vector3(corner.x * px, 0.18f, corner.y * pz), new Vector3(0.3f, full, 0.3f), new Color(0.40f, 0.29f, 0.18f), false);
            return go;
        }

        /// <summary>
        /// A1：有生产 Prefab 时用它显示工地 / 建筑，返回 null 时退回原来的方块显示。
        /// 建筑：施工阶段 0 = 地基（stage1）、阶段 1 起 = 木结构与脚手架（stage2）、完工 = 建筑 Prefab；阶段与完工只读 Core（SiteStage / SiteState）。
        /// 道路（完工后）：按 Core 的 RoadShapeAt / RoadMask 选直路、尽头、转角、T 字、十字，并转到对应方向；施工中的道路仍是浅色平板。
        /// 桥（完工后）：沿通行方向数相邻桥格，两端用桥头件、中间用桥身件、单格用整桥件。
        /// </summary>
        private GameObject ProductionObject(ConstructionPlayerView p, int site, int def, int kind, int state, int w, int h, Transform parent)
        {
            ProductionCatalog cat = ProductionCatalog.Instance;
            if (cat == null) return null;
            int x = p.SiteX(site), y = p.SiteY(site), rot = p.SiteRotation(site);
            bool done = state == ConstructionState.Complete;
            GameObject prefab;
            int yawSteps = rot;
            if (kind == BuildingKind.Building)
            {
                ConstructionParams cp = p.Parameters;
                string fp = cp.Width[def] + "x" + cp.Height[def];
                prefab = done ? cat.Get(ConstructionView.DefKey(def))
                    : cat.Get((p.SiteStage(site) == 0 ? "stage1_" : "stage2_") + fp);
                if (prefab == null || (!done && cat.Get(ConstructionView.DefKey(def)) == null)) return null;   // 没有完工模型的建筑（A2+）整套沿用方块
                GameObject b = Place(prefab, x, y, w, h, rot, done ? "Building" : "Construction", done);
                _renderer.ClearDecorIn(x * Lot, y * Lot, (x + w) * Lot, (y + h) * Lot);
                b.transform.SetParent(parent, true);
                return b;
            }
            if (!done) return null;
            int mask = p.RoadMask(x, y);
            if (kind == BuildingKind.Bridge)
            {
                bool ns = (mask & 5) != 0 && (mask & 10) == 0 || (mask & 5) == 5;   // 通行方向：南北（本地 z）还是东西
                int a = ns ? 1 : 2, b2 = ns ? 4 : 8;   // 两个方向位
                bool bridgeA = (mask & a) != 0 && IsBridge(p, x + (ns ? 0 : 1), y + (ns ? -1 : 0));
                bool bridgeB = (mask & b2) != 0 && IsBridge(p, x + (ns ? 0 : -1), y + (ns ? 1 : 0));
                string k = bridgeA && bridgeB ? "bridge_mid" : bridgeA || bridgeB ? "bridge_end" : "bridge_single";
                prefab = cat.Get(k);
                if (prefab == null) return null;
                // 本地 z = 通行方向；桥头件的岸侧在本地 -z（北）。东西向：转 90°。
                yawSteps = ns ? 0 : 1;
                if (k == "bridge_end")
                {
                    bool landAtMinus = ns ? !bridgeA : !bridgeB;   // 本地 -z 一侧（北 / 西）是岸
                    if (!landAtMinus) yawSteps += 2;
                }
            }
            else
            {
                int canon, steps;
                RoadPrefabFor(mask, out canon, out steps);
                prefab = cat.Get(canon == 0 ? "road_single" : canon == 1 ? "road_end" : canon == 5 ? "road_straight" : canon == 3 ? "road_corner" : canon == 7 ? "road_t" : "road_cross");
                if (prefab == null) return null;
                yawSteps = steps;
            }
            GameObject r = Place(prefab, x, y, 1, 1, 0, kind == BuildingKind.Bridge ? "Bridge" : "Road");
            r.transform.rotation = Quaternion.Euler(0f, yawSteps * 90f, 0f);
            r.transform.SetParent(parent, true);
            return r;
        }

        private static bool IsBridge(ConstructionPlayerView p, int x, int y)
        {
            if (x < 0 || y < 0 || x >= p.LotsWide || y >= p.LotsHigh) return false;
            return p.RoadShapeAt(x, y) == RoadShape.Bridge;
        }

        /// <summary>
        /// 四邻位图（1 北 = -z、2 东 = +x、4 南 = +z、8 西 = -x）→ 标准形状（Prefab 的本地位图）与旋转步数。
        /// 绕 y 转 +90°（Unity）把本地 -z 转到 -x：北 → 西 → 南 → 东，即位图每步 1→8→4→2。
        /// </summary>
        public static void RoadPrefabFor(int mask, out int canon, out int steps)
        {
            int[] shapes = { 0, 1, 5, 3, 7, 15 };
            foreach (int c in shapes)
            {
                int m = c;
                for (int s = 0; s < 4; s++)
                {
                    if (m == mask) { canon = c; steps = s; return; }
                    m = RotateMask(m);
                }
            }
            canon = 0; steps = 0;
        }

        /// <summary>转 +90°（Unity 绕 y）：北(1) → 西(8)、东(2) → 北(1)、南(4) → 东(2)、西(8) → 南(4)。</summary>
        public static int RotateMask(int m)
        {
            int r = 0;
            if ((m & 1) != 0) r |= 8;
            if ((m & 2) != 0) r |= 1;
            if ((m & 4) != 0) r |= 2;
            if ((m & 8) != 0) r |= 4;
            return r;
        }

        // ---------- 界面（IMGUI） ----------

        private GUIStyle _box, _label, _small, _row, _button, _buttonOn, _title;

        private void Styles()
        {
            if (_box != null) return;
            Texture2D bg = new Texture2D(1, 1);
            bg.SetPixel(0, 0, new Color(0.10f, 0.09f, 0.08f, 0.86f));
            bg.Apply();
            _box = new GUIStyle(GUI.skin.box);
            _box.normal.background = bg;
            _label = new GUIStyle(GUI.skin.label) { fontSize = 13, wordWrap = true };
            _label.normal.textColor = new Color(0.95f, 0.92f, 0.85f);
            _small = new GUIStyle(_label) { fontSize = 12 };
            _row = new GUIStyle(_small) { wordWrap = false, clipping = TextClipping.Clip };
            _title = new GUIStyle(_label) { fontSize = 15, fontStyle = FontStyle.Bold };
            _button = new GUIStyle(GUI.skin.button) { fontSize = 12 };
            _buttonOn = new GUIStyle(_button);
            _buttonOn.normal.textColor = new Color(1f, 0.85f, 0.3f);
            _buttonOn.fontStyle = FontStyle.Bold;
        }

        private bool Button(Rect r, string text, bool on)
        {
            return GUI.Button(r, text, on ? _buttonOn : _button);
        }

        private void OnGUI()
        {
            if (_view == null) return;
            Styles();
            _uiRects.Clear();
            float s = Scale;
            Matrix4x4 old = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
            float w = Screen.width / s, h = Screen.height / s;

            // 建造按钮（左下角）
            Rect toggle = new Rect(8f, h - 64f, 96f, 28f);
            _uiRects.Add(toggle);
            if (Button(toggle, UiText.T("build.title") + " (B)", _open)) { _open = !_open; if (!_open) StopPlacing(); }

            // 工地上方的进度标签
            DrawSiteLabels(s);

            Rect area = toggle;
            if (_open) { Rect panel = DrawPanel(w, h); area = Rect.MinMaxRect(toggle.xMin, Mathf.Min(toggle.yMin, panel.yMin), Mathf.Max(toggle.xMax, panel.xMax), Mathf.Max(toggle.yMax, panel.yMax)); }
            PanelRect = area;

            // 预览说明（跟随鼠标）
            if (_hasPreview)
            {
                Vector2 m = Event.current.mousePosition;
                Rect tip = new Rect(m.x + 18f, m.y + 12f, 420f, 46f);
                if (tip.xMax > w) tip.x = w - tip.width - 4f;
                if (tip.yMax > h) tip.y = m.y - tip.height - 8f;
                GUI.Box(tip, GUIContent.none, _box);
                GUI.Label(new Rect(tip.x + 6, tip.y + 3, tip.width - 12, tip.height - 6), _previewText, _small);
            }
            GUI.matrix = old;
        }

        private Rect DrawPanel(float w, float h)
        {
            List<int> defs = _view.BuildableDefs();
            List<int> sites = _view.OpenSites();
            float pw = 520f;
            int rows = (defs.Count + 1 + 4) / 5;
            float ph = 84f + rows * 30f + 70f + Mathf.Min(6, Mathf.Max(1, sites.Count)) * 26f + 30f;
            float left = 112f;
            if (_hud != null && _hud.DrawerRight > 0f) left = Mathf.Max(left, _hud.DrawerRight + 8f); // C2.1：左侧抽屉打开时放在它右边
            if (left + pw > w - 8f) left = Mathf.Max(8f, w - pw - 8f);
            Rect r = new Rect(left, h - ph - 36f, pw, ph);
            _uiRects.Add(r);
            GUI.Box(r, GUIContent.none, _box);
            float x = r.x + 10f, y = r.y + 6f;
            GUI.Label(new Rect(x, y, pw - 20f, 22f), UiText.T("build.title"), _title);
            GUI.Label(new Rect(x + 90f, y + 2f, pw - 110f, 20f), UiText.T("build.help"), _small);
            y += 26f;
            int col = 0;
            foreach (int d in defs)
            {
                if (Button(new Rect(x + col * 100f, y, 96f, 26f), ConstructionView.DefName(d), _def == d)) SelectBuilding(d);
                if (++col == 5) { col = 0; y += 30f; }
            }
            if (Button(new Rect(x + col * 100f, y, 96f, 26f), UiText.T("build.road_tool"), _road)) SelectRoad();
            y += 34f;
            if (_def >= 0) GUI.Label(new Rect(x, y, pw - 20f, 20f), ConstructionView.DefName(_def) + ": " + _view.CostText(_def), _small);
            else GUI.Label(new Rect(x, y, pw - 20f, 20f), _feedback, _small);
            y += 22f;
            GUI.Label(new Rect(x, y, 300f, 22f), _view.BuildersText(), _label);
            if (Button(new Rect(x + 304f, y, 98f, 22f), UiText.T("build.target_down"), false)) _view.ChangeBuilderTarget(-1);
            if (Button(new Rect(x + 404f, y, 98f, 22f), UiText.T("build.target_up"), false)) _view.ChangeBuilderTarget(+1);
            y += 24f;
            GUI.Label(new Rect(x, y, pw - 20f, 20f), _view.BuildersHelp(), _row);
            y += 22f;
            GUI.Label(new Rect(x, y, pw - 20f, 20f), _view.HousingText(), _row); // C2.2A：住房汇总
            y += 22f;
            GUI.Label(new Rect(x, y, pw - 20f, 20f), UiText.T("build.sites"), _label);
            y += 22f;
            if (sites.Count == 0) { GUI.Label(new Rect(x, y, pw - 20f, 22f), UiText.T("build.no_sites"), _small); return r; }
            Rect view = new Rect(x, y, pw - 20f, Mathf.Min(6, sites.Count) * 26f);
            _listScroll = GUI.BeginScrollView(view, _listScroll, new Rect(0, 0, view.width - 18f, sites.Count * 26f));
            for (int i = 0; i < sites.Count; i++)
            {
                int site = sites[i];
                float ry = i * 26f;
                GUI.Label(new Rect(0, ry + 2f, view.width - 160f, 22f), _view.DescribeSite(site), _row);
                bool paused = _view.Player.SiteState(site) == ConstructionState.Paused;
                if (Button(new Rect(view.width - 156f, ry, 68f, 22f), UiText.T(paused ? "build.resume" : "build.pause"), false)) _view.SetPaused(site, !paused);
                if (Button(new Rect(view.width - 84f, ry, 64f, 22f), UiText.T("build.cancel"), false)) _view.Cancel(site);
            }
            GUI.EndScrollView();
            return r;
        }

        private void DrawSiteLabels(float scale)
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            ConstructionPlayerView p = _view.Player;
            HousingPlayerView housing = _view.Housing;
            housing.Refresh();
            int shown = 0;
            for (int s = 1; s <= p.SiteCount && shown < 40; s++)
            {
                int state = p.SiteState(s);
                if (state == ConstructionState.Cancelled) continue;
                int def = p.SiteDef(s);
                if (p.Parameters.Kind[def] != BuildingKind.Building) continue;
                int house = state == ConstructionState.Complete ? housing.HouseOfSite(s) : -1;
                if (state == ConstructionState.Complete && house < 0) continue; // 建成的非住宅不显示标签
                int w, h;
                ConstructionModel.Footprint(p.Parameters, def, p.SiteRotation(s), out w, out h);
                Vector3 world = new Vector3((p.SiteX(s) + w * 0.5f) * Lot, DefHeight(def) + 2f, (p.SiteY(s) + h * 0.5f) * Lot);
                Vector3 sp = cam.WorldToScreenPoint(world);
                if (sp.z < 0) continue;
                Vector2 g = new Vector2(sp.x / scale, (Screen.height - sp.y) / scale);
                string text = house >= 0 ? ConstructionView.DefName(def) + " · " + ConstructionView.HouseLine(housing, house)
                    : ConstructionView.DefName(def) + " " + p.SiteProgressPermille(s) / 10 + "% · " + ConstructionView.StateName(state);
                float lw = house >= 0 ? 340f : 180f;
                Rect r = new Rect(g.x - lw / 2f, g.y - 12f, lw, 20f);
                GUI.Box(r, GUIContent.none, _box);
                GUI.Label(new Rect(r.x + 4, r.y + 1, r.width - 8, r.height - 2), text, _small);
                shown++;
            }
        }
    }
}
