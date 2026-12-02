using Colony.Runtime;
using UnityEngine;

namespace Weitian.Unity
{
    /// <summary>
    /// 点选（U1 → U3）：左键 → 射线 → 居民 / 建筑 / 农田 / 工作点 / 树 / 地面。说明文字全部来自只读视图：
    /// 居民 = ResidentView.Describe，对象 = SettlementView.DescribeObject（房屋住户、仓库库存、工作点开工、农田状态），地面 = WorldView.DescribeCell。
    /// 选中后每帧刷新说明（视图本身每个 tick 才重读 Core）。鼠标在玩家 UI 面板上时不选。不改变模拟。
    /// </summary>
    public sealed class SelectionController : MonoBehaviour
    {
        public enum Kind { None, Resident, Object, Cell }

        private WorldRenderer _renderer;
        private ResidentRenderer _residents;
        private PlayerHud _hud;
        private Kind _kind = Kind.None;
        private int _selectedResident = -1;
        private int _selectedCell = -1;
        private int _selectedObject = -1;
        private bool _tree;
        private string _selected = "";

        public Kind SelectedKind { get { return _kind; } }
        public string Selected { get { return _selected; } }
        public int SelectedCell { get { return _selectedCell; } }
        public int SelectedObject { get { return _selectedObject; } }
        public int SelectedResident { get { return _selectedResident; } }

        private void Awake()
        {
            _renderer = GetComponent<WorldRenderer>();
            _residents = GetComponent<ResidentRenderer>();
            _hud = GetComponent<PlayerHud>();
        }

        private void Update() { Describe(); }

        private void Describe()
        {
            if (_renderer == null || _renderer.World == null) return;
            WorldView world = _renderer.World;
            SettlementView settlement = _hud == null ? null : _hud.Settlement;
            switch (_kind)
            {
                case Kind.Resident:
                    if (_residents == null || _residents.View == null) return;
                    ResidentViewModel r = _residents.View.Get(_selectedResident);
                    if (r == null) { _selected = "Resident #" + _selectedResident + " is no longer alive"; _kind = Kind.None; _selectedResident = -1; return; }
                    _selected = settlement != null && ReferenceEquals(settlement.Residents, _residents.View) ? settlement.DescribeResident(r, world) : _residents.View.Describe(r, world);
                    break;
                case Kind.Object:
                    if (_selectedObject >= world.Objects.Count) { Clear(); return; }
                    WorldObject o = world.Objects[_selectedObject];
                    _selected = settlement != null ? settlement.DescribeObject(o, world) : world.DescribeObject(o);
                    break;
                case Kind.Cell:
                    _selected = (_tree ? "Forest (trees)\n" : "") + world.DescribeCell(_selectedCell);
                    break;
            }
        }

        private void OnGUI()
        {
            Event e = Event.current;
            if (e.type != EventType.MouseDown || e.button != 0) return;
            if (_hud != null && _hud.IsOverUi(e.mousePosition)) return;
            if (ConstructionController.Blocks(e.mousePosition)) return; // C2：建造模式里左键用于放置
            SelectAtScreen(new Vector2(e.mousePosition.x, Screen.height - e.mousePosition.y));
        }

        /// <summary>按屏幕坐标（像素，左下为原点）选择。返回是否选中了东西。</summary>
        /// <summary>015：居民优先点选的深度窗口（米）：居民要在射线第一个命中点之后这么近才优先。</summary>
        public const float ResidentPriorityDepth = 2.5f;

        public bool SelectAtScreen(Vector2 screen)
        {
            Camera cam = Camera.main;
            if (cam == null || _renderer == null || _renderer.World == null) return false;
            RaycastHit hit;
            // U5：居民在 LateUpdate 里移动 transform，碰撞体要到下一次物理步才同步；先同步，否则射线可能打在居民的旧位置（Editor 中稳定复现）
            Physics.SyncTransforms();
            Ray ray = cam.ScreenPointToRay(screen);
            if (!Physics.Raycast(ray, out hit, 10000f)) { Clear(); return false; }
            WorldSelectable s = hit.collider.GetComponent<WorldSelectable>();
            // 015：居民优先（收紧）：射线先打到建筑或树，而同一条射线在命中点之后 ResidentPriorityDepth 米以内穿过一个居民时才选居民
            // （居民紧贴在屋檐、树冠边缘后面、只露出一部分的情况）。点房屋中心时，房后的居民离命中点远得多，仍然选中房屋。
            if (s == null || s.Kind != WorldSelectable.Target.Resident)
            {
                float best = float.MaxValue;
                foreach (RaycastHit h in Physics.RaycastAll(ray, 10000f))
                {
                    WorldSelectable rs = h.collider.GetComponent<WorldSelectable>();
                    if (rs == null || rs.Kind != WorldSelectable.Target.Resident) continue;
                    if (h.distance - hit.distance > ResidentPriorityDepth) continue;
                    if (h.distance < best) { best = h.distance; s = rs; }
                }
            }
            if (s == null) { Clear(); return false; }
            Clear();
            if (s.Kind == WorldSelectable.Target.Resident) return SelectResident(s.ResidentId);
            if (s.Kind == WorldSelectable.Target.Object) { _kind = Kind.Object; _selectedObject = s.ObjectIndex; _selectedCell = _renderer.World.Objects[s.ObjectIndex].Cell; }
            else
            {
                int cell = s.Kind == WorldSelectable.Target.Tree ? s.Cell : _renderer.CellAt(hit.point);
                if (cell < 0) return false;
                _kind = Kind.Cell; _selectedCell = cell; _tree = s.Kind == WorldSelectable.Target.Tree;
            }
            Describe();
            return true;
        }

        /// <summary>直接选中一个世界对象（Work 抽屉的 Site 按钮用；与在世界里点到它完全相同）。</summary>
        public bool SelectObject(int objectIndex)
        {
            if (_renderer == null || _renderer.World == null || objectIndex < 0 || objectIndex >= _renderer.World.Objects.Count) { Clear(); return false; }
            Clear();
            _kind = Kind.Object;
            _selectedObject = objectIndex;
            _selectedCell = _renderer.World.Objects[objectIndex].Cell;
            Describe();
            return true;
        }

        /// <summary>直接选中一个居民（Idle 列表点击用；与在世界里点到他完全相同）。</summary>
        public bool SelectResident(int residentId)
        {
            if (_residents == null || _residents.View == null || _residents.View.Get(residentId) == null) { Clear(); return false; }
            Clear();
            _kind = Kind.Resident;
            _selectedResident = residentId;
            Describe();
            return true;
        }

        public void Clear()
        {
            _kind = Kind.None;
            _selected = "";
            _selectedCell = -1;
            _selectedObject = -1;
            _selectedResident = -1;
            _tree = false;
        }
    }
}
