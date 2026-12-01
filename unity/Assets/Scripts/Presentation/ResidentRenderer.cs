using System.Collections.Generic;
using Colony.Core.Workforce;
using Colony.Runtime;
using UnityEngine;

namespace Weitian.Unity
{
    /// <summary>
    /// U2 居民渲染：一个 Core 在世居民 = 一个低多边形小人（约 1.75 米）。谁存在、年龄、家户、住所、岗位、目的地、状态全部来自 ResidentView（只读 Core）；
    /// 每个 Core tick 同步一次（出生出现、死亡消失、换岗换目的地）。
    /// 一天里的位置（住所 → 目的地 → 住所）是**表现层插值**：由运行时的"当天进度"（暂停时冻结）驱动，路线来自 WorldView.Route（避水、确定性），
    /// 站位用确定性哈希。这些位置不进入 Core，不影响任何模拟结果。
    /// </summary>
    public sealed class ResidentRenderer : MonoBehaviour
    {
        private RuntimeHost _host;
        private WorldRenderer _world;
        private ResidentView _view;
        private Transform _root;
        private readonly Dictionary<int, Body> _bodies = new Dictionary<int, Body>();
        private object _worldSeen;

        private sealed class Body
        {
            public GameObject Root;
            /// <summary>016 阶段 4：人物模型（或程序人形）的实例；朝向只转它，Root 只管位置和缩放。</summary>
            public Transform Model;
            public Animation Anim;
            /// <summary>近景蒙皮模型与远景静态替身（没有替身时为空）。</summary>
            public GameObject Skinned, Static;
            public bool Far;
            public string Playing = "";
            public Vector3 LastPos;
            public bool HasLastPos;
            public float Yaw;
            public GameObject Marker;
            public ResidentStatus Status = (ResidentStatus)(-1);
            public bool Child;
            public Vector3[] Path = new Vector3[0];
            public Vector3 Home;
            public Vector3 Destination;
        }

        public ResidentView View { get { return _view; } }

        /// <summary>015：模型原高 1.60 m；放大 1.125 倍到 1.80 m（门洞 2.25 m 的 0.8 倍）。远景放大后最高 4 m。</summary>
        public const float BaseHeight = 1.60f, BodyScale = 1.125f, MaxFarHeight = 4f;
        /// <summary>016 阶段 4：远景放大倍数超过它时，居民换成静态替身。</summary>
        private const float FarStaticLod = 1.05f;
        public int Count { get { return _bodies.Count; } }

        private void Start()
        {
            _host = GetComponent<RuntimeHost>();
            _world = GetComponent<WorldRenderer>();
            _root = new GameObject("Residents").transform;
        }

        private void LateUpdate()
        {
            if (_world == null || _world.World == null) return;
            if (_view == null || !ReferenceEquals(_worldSeen, _world.World))
            {
                // 新游戏或读档后世界重搭：居民全部重建
                foreach (Body b in _bodies.Values) Destroy(b.Root);
                _bodies.Clear();
                _view = new ResidentView(_host.Session);
                _worldSeen = _world.World;
                Sync();
            }
            else
            {
                _view.Refresh(); // 视图与 U3 的 SettlementView 共享：按版本号判断有没有新数据
                if (_view.Version != _synced) Sync();
            }
            Animate();
        }

        /// <summary>按 Core 同步：新居民出现、死去的消失、其余更新状态与路线。</summary>
        private int _synced = -1;

        private void Sync()
        {
            _synced = _view.Version;
            HashSet<int> alive = new HashSet<int>();
            foreach (ResidentViewModel r in _view.Residents)
            {
                alive.Add(r.ResidentId);
                Body b;
                if (!_bodies.TryGetValue(r.ResidentId, out b)) { b = Create(r); _bodies[r.ResidentId] = b; }
                Apply(b, r);
            }
            List<int> gone = new List<int>();
            foreach (int id in _bodies.Keys) if (!alive.Contains(id)) gone.Add(id);
            foreach (int id in gone) { Destroy(_bodies[id].Root); _bodies.Remove(id); }
        }

        private Body Create(ResidentViewModel r)
        {
            Body b = new Body();
            b.Root = new GameObject("Resident #" + r.ResidentId);
            b.Root.transform.SetParent(_root, false);
            // 点选：根节点上一个胶囊碰撞体（不渲染），与身高一致；随根节点一起按远景规则缩放
            CapsuleCollider cc = b.Root.AddComponent<CapsuleCollider>();
            cc.center = new Vector3(0f, BaseHeight * 0.5f, 0f);
            cc.height = BaseHeight;
            cc.radius = 0.38f;
            b.Root.AddComponent<WorldSelectable>().SetResident(r.ResidentId);
            Color main, trim;
            Clothes(r.HouseholdId, out main, out trim);
            ResidentModels.Kind kind = ResidentModels.Pick(r.ResidentId);
            GameObject model = ResidentModels.Instantiate(kind, b.Root.transform, main, trim, Hash01(r.ResidentId, 9));
            if (model == null) model = ResidentModels.Procedural(b.Root.transform, main, trim);
            b.Model = model.transform;
            AnimationHolder ah = model.GetComponent<AnimationHolder>();
            b.Anim = ah != null ? ah.Anim : null;
            if (ah != null) { b.Skinned = ah.Skinned; b.Static = ah.Static; }
            b.Yaw = Hash01(r.ResidentId, 5) * 360f;
            b.Model.localRotation = Quaternion.Euler(0f, b.Yaw + ResidentModels.ModelYaw, 0f);
            return b;
        }

        /// <summary>
        /// 016 阶段 4：衣服颜色按户区分（确定性：家户编号 → 调色板）。乡村的土布色：靛蓝、赭黄、铁锈红、橄榄绿、石板蓝、栗色、青灰、麻色；
        /// 第二色是同一户的深一档（裤子 / 背心）。
        /// </summary>
        public static void Clothes(int household, out Color main, out Color trim)
        {
            // 016 阶段 4.1：提高饱和度与明度，并避开草地 / 泥土的黄绿、土褐色，让人物在地面上一眼分得出（仍是植物染的土布色系）
            Color[] pal =
            {
                new Color(0.20f, 0.33f, 0.66f), new Color(0.88f, 0.66f, 0.20f), new Color(0.74f, 0.22f, 0.16f), new Color(0.88f, 0.84f, 0.72f),
                new Color(0.16f, 0.52f, 0.54f), new Color(0.34f, 0.28f, 0.56f), new Color(0.40f, 0.52f, 0.74f), new Color(0.90f, 0.46f, 0.20f),
            };
            Color[] trims =
            {
                new Color(0.22f, 0.18f, 0.16f), new Color(0.30f, 0.24f, 0.40f), new Color(0.18f, 0.26f, 0.38f), new Color(0.40f, 0.22f, 0.14f),
            };
            int h = Mathf.Max(0, household);
            main = pal[(h * 5 + 3) % pal.Length];
            trim = trims[(h * 3 + 1) % trims.Length];
            trim.a = 1f;
        }

        private static float Hash01(int a, int b)
        {
            unchecked
            {
                uint h = (uint)a * 0x9E3779B1u ^ (uint)b * 0x85EBCA77u;
                h ^= h >> 15; h *= 0x2C1B3C6Du; h ^= h >> 12; h *= 0x297A2D39u; h ^= h >> 15;
                return (h & 0xFFFFFF) / 16777216f;
            }
        }

        private void Apply(Body b, ResidentViewModel r)
        {
            if (b.Status != r.Status)
            {
                b.Status = r.Status;
                if (b.Marker != null) { Destroy(b.Marker); b.Marker = null; }
                if (r.Status == ResidentStatus.Teacher)
                    b.Marker = PlaceholderWorld.Block(PrimitiveType.Sphere, b.Root.transform, b.Root.transform.position + new Vector3(0, 1.75f, 0), new Vector3(0.22f, 0.22f, 0.22f), new Color(0.95f, 0.80f, 0.20f), false);
                else if (r.Status == ResidentStatus.Apprentice)
                    b.Marker = PlaceholderWorld.Block(PrimitiveType.Cube, b.Root.transform, b.Root.transform.position + new Vector3(0, 1.75f, 0), new Vector3(0.2f, 0.2f, 0.2f), new Color(0.20f, 0.80f, 0.80f), false);
            }
            b.Child = r.AgeBand == Colony.Core.Needs.AgeBand.Child;

            int dx, dy;
            _view.StandOffset(r.ResidentId, r.HomeCell, out dx, out dy);
            // 015：站位偏移随显示格距缩放（50 m 格距时 ±8 m），但不小于 0.6 倍（±4.8 m），否则一家人挤成一团、互相挡住
            float k = Mathf.Max(_world.DisplayScale, 0.6f);
            // 015：站在房屋东侧或西侧（按居民确定）离墙 1–1.8 m 的地方：不站进脚印，也不站在南面的小巷里（那里会被南边邻居的屋顶挡住）
            b.Home = BesideBuilding(WorldObjectKind.House, r.HouseholdId, r.HomeCell, dx, dy);
            _view.StandOffset(r.ResidentId, r.DestinationCell, out dx, out dy);
            int job = WorkplaceAt(r.DestinationCell);
            Vector3 target = r.DestinationCell == r.HomeCell ? b.Home
                : job > 0 ? BesideBuilding(WorldObjectKind.Workplace, job, r.DestinationCell, dx, dy)
                : _world.CellCenter(r.DestinationCell) + new Vector3(dx * 0.025f * k, 0, dy * 0.025f * k);   // 农田
            b.Destination = target;
            int[] cells = r.DestinationCell == r.HomeCell ? new int[0] : _world.World.Route(r.HomeCell, r.DestinationCell);
            List<Vector3> path = new List<Vector3> { b.Home };
            for (int i = 1; i + 1 < cells.Length; i++)
            {
                // 015：每人在途中各走各的位置（按居民与格子确定，±2 m），同路的人不叠成一个
                int lx, lz;
                _view.StandOffset(r.ResidentId, cells[i], out lx, out lz);
                Vector3 c = _world.CellCenter(cells[i]) + new Vector3(lx * 0.005f, 0f, lz * 0.005f);
                if (!BuildingCells().Contains(cells[i])) { path.Add(c); continue; }
                // 015：建筑立在格子中心，路线经过有建筑的格时不穿墙：拐弯走格角，直行走靠相机一侧（南侧）的格边。只改画面上的走位
                Vector3 e = (c - _world.CellCenter(cells[i - 1])).normalized, x = (_world.CellCenter(cells[i + 1]) - c).normalized;
                float half = _world.CellSize * 0.5f;
                if (Vector3.Dot(e, x) < 0.5f) path.Add(c + (-e + x) * half);
                else
                {
                    Vector3 side = new Vector3(e.z, 0f, -e.x);
                    if (side.z > 0f || (Mathf.Approximately(side.z, 0f) && side.x > 0f)) side = -side;
                    path.Add(c + (side - e) * half);
                    path.Add(c + (side + e) * half);
                }
            }
            path.Add(target);
            b.Path = path.ToArray();
        }

        private HashSet<int> _buildingCells;
        private object _buildingCellsWorld;

        /// <summary>有建筑（民居、仓库、工作点；不含农田）的格子。</summary>
        private HashSet<int> BuildingCells()
        {
            if (_buildingCells == null || !ReferenceEquals(_buildingCellsWorld, _world.World))
            {
                _buildingCells = new HashSet<int>();
                foreach (WorldObject o in _world.World.Objects) if (o.Kind != WorldObjectKind.Field) _buildingCells.Add(o.Cell);
                _buildingCellsWorld = _world.World;
            }
            return _buildingCells;
        }

        private int WorkplaceAt(int cell)
        {
            for (int j = 1; j <= Job.Count; j++)
                if (_host.Session.Simulation.Player.Get<Colony.Core.Spatial.SpatialPlayerView>().WorkplaceCell(j) == cell) return j;
            return 0;
        }

        /// <summary>015：建筑东侧或西侧的站位（dx 的正负选边，离墙 1–1.8 m；dy 决定沿墙的前后位置）。</summary>
        private Vector3 BesideBuilding(WorldObjectKind kind, int id, int cell, int dx, int dy)
        {
            Vector3 c = _world.ObjectPosition(kind, id, cell);
            Vector3 ext = _world.ObjectExtents(kind, id);
            float side = dx >= 0 ? 1f : -1f;
            float x = side * (ext.x + 1.0f + Mathf.Abs(dx) * 0.002f);
            float z = Mathf.Clamp(dy * 0.006f, -ext.z, ext.z);
            return c + new Vector3(x, 0f, z);
        }

        /// <summary>表现层：按当天进度把每个居民放在路线上（暂停时当天进度不变，所以不动）。</summary>
        private void Animate()
        {
            int progress;
            int phase = ResidentView.Phase(_host.Session.DayFractionPermille, out progress);
            // 015：放大阈值随显示格距换算；放大后的身高不超过 4 m（PM 要求）
            float lod = Camera.main == null ? 1f : Mathf.Clamp(Camera.main.transform.position.y / _world.ScaledHeight(260f), 1f, MaxFarHeight / (BaseHeight * BodyScale));
            foreach (Body b in _bodies.Values)
            {
                Vector3 pos;
                if (b.Path.Length < 2 || phase == 0) pos = b.Home;
                else if (phase == 2) pos = b.Destination;
                else pos = Along(b.Path, phase == 1 ? progress : 1000 - progress);
                b.Root.transform.position = pos;
                float scale = (b.Child ? 0.65f : 1f) * BodyScale * lod;
                b.Root.transform.localScale = new Vector3(scale, scale, scale);
                bool far = lod > FarStaticLod && b.Static != null;
                if (far != b.Far)
                {
                    // 016 阶段 4：相机高过放大阈值就换成静态替身（不蒙皮、不播动画）；回到近景时重新播当前动作
                    b.Far = far;
                    b.Skinned.SetActive(!far);
                    b.Static.SetActive(far);
                    if (!far) b.Playing = "";
                }
                Pose(b, pos, phase);
            }
            MarkSelected(lod);
        }

        /// <summary>
        /// 016 阶段 4：动作与朝向（只是画面）。这一帧在路线上移动了就走路并面朝前进方向；停着时，在工作点且 Core 状态是 Working 的人做"干活"动作，
        /// 其余待机。动作速度随画面上的移动速度变化（快进时走得快），暂停时位置不变所以待机。
        /// </summary>
        private void Pose(Body b, Vector3 pos, int phase)
        {
            float dt = Mathf.Max(1e-4f, Time.unscaledDeltaTime);
            Vector3 d = b.HasLastPos ? pos - b.LastPos : Vector3.zero;
            d.y = 0f;
            b.LastPos = pos;
            b.HasLastPos = true;
            float speed = d.magnitude / dt;
            bool moving = speed > 0.05f && speed < 400f;
            if (moving)
            {
                float want = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                b.Yaw = Mathf.MoveTowardsAngle(b.Yaw, want, 540f * dt);
                b.Model.localRotation = Quaternion.Euler(0f, b.Yaw + ResidentModels.ModelYaw, 0f);
            }
            if (b.Anim == null || b.Far) return;
            string clip = moving ? ResidentModels.Walk : phase == 2 && b.Status == ResidentStatus.Working ? ResidentModels.Work : ResidentModels.Idle;
            AnimationState st = clip == null ? null : b.Anim[clip];
            if (st == null) return;
            st.speed = moving ? Mathf.Clamp(speed / 1.4f, 0.6f, 2.5f) : 1f;
            if (b.Playing != clip)
            {
                if (b.Playing == "") b.Anim.Play(clip); else b.Anim.CrossFade(clip, 0.2f);
                b.Playing = clip;
            }
        }

        private SelectionController _selection;
        private GameObject _ring;

        /// <summary>U3：选中的居民脚下画一个扁平的黄色圆盘（纯表现）。</summary>
        private void MarkSelected(float lod)
        {
            if (_selection == null) _selection = GetComponent<SelectionController>();
            Body b = null;
            if (_selection != null && _selection.SelectedResident >= 0) _bodies.TryGetValue(_selection.SelectedResident, out b);
            if (b == null) { if (_ring != null) _ring.SetActive(false); return; }
            if (_ring == null)
            {
                _ring = PlaceholderWorld.Block(PrimitiveType.Cylinder, _root, Vector3.zero, Vector3.one, new Color(0.98f, 0.82f, 0.25f), false);
                _ring.name = "Selected resident marker";
            }
            _ring.SetActive(true);
            _ring.transform.position = b.Root.transform.position + new Vector3(0, 0.12f, 0); // 居民的根节点在脚下；抬高一点，免得被院落地面盖住
            _ring.transform.localScale = new Vector3(1.4f * lod, 0.03f, 1.4f * lod);
        }

        private static Vector3 Along(Vector3[] path, int permille)
        {
            float total = 0f;
            for (int i = 1; i < path.Length; i++) total += Vector3.Distance(path[i - 1], path[i]);
            float want = total * permille / 1000f;
            for (int i = 1; i < path.Length; i++)
            {
                float seg = Vector3.Distance(path[i - 1], path[i]);
                if (want <= seg || i == path.Length - 1) return Vector3.Lerp(path[i - 1], path[i], seg <= 0f ? 1f : Mathf.Clamp01(want / seg));
                want -= seg;
            }
            return path[path.Length - 1];
        }

        public static Color StatusColor(ResidentStatus s)
        {
            switch (s)
            {
                case ResidentStatus.Working: return new Color(0.85f, 0.45f, 0.20f);
                case ResidentStatus.Idle: return new Color(0.55f, 0.55f, 0.55f);
                case ResidentStatus.Teacher: return new Color(0.55f, 0.30f, 0.65f);
                case ResidentStatus.Apprentice: return new Color(0.20f, 0.60f, 0.60f);
                case ResidentStatus.Student: return new Color(0.25f, 0.45f, 0.80f);
                case ResidentStatus.Child: return new Color(0.90f, 0.80f, 0.40f);
                default: return new Color(0.75f, 0.75f, 0.70f);
            }
        }

        /// <summary>某居民当前的视觉位置（自检与点选用）。</summary>
        public bool TryGetPosition(int residentId, out Vector3 position, out Vector3 destination)
        {
            Body b;
            if (!_bodies.TryGetValue(residentId, out b)) { position = destination = Vector3.zero; return false; }
            position = b.Root.transform.position;
            destination = b.Destination;
            return true;
        }
    }
}
