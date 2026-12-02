using System;
using System.IO;
using Colony.Core.Kernel;
using Colony.Core.Population;
using Colony.Core.World;

namespace Colony.Core.Spatial
{
    /// <summary>
    /// 空间模型：家户住所、仓储容器、岗位工作点各占一个世界格（复用地形的网格；一个 Core 格 = 将来的 4 × 4 建造格，ADR-0046）。
    /// 构造规则（确定性，C0 / ADR-0046）：
    /// - 合法格 = 在网格内、不是河道、不是保留格（开局农田）、不是聚落中心空地、没有被别的建筑占用；
    /// - 启用的容器与工作点：首选 = 聚落中心 + 参数偏移（夹到网格内）；首选合法就用它，否则取到首选格距离最近的合法格（同距离取格号小者）；
    /// - 未启用的容器槽位（编号 ≥ 启用数，容量为 0）不是建筑：位置 = 首选格，不占格、不检查合法性；
    /// - 住所 = 从中心向外，按（到中心的格子距离，格号）升序取合法格，第 h 个家户取第 h 个；
    /// - 聚落中心格（不是河道时）保留为中心空地，不放建筑。
    /// 位置是存档状态（读档时校验在网格内与数量一致），参与状态哈希。不做动画、移动与寻路。
    /// </summary>
    public sealed class SpatialModel : IHouseholdState
    {
        /// <summary>K4（DD-014）：没有住宅的家户的住所格。</summary>
        public const int NoHome = -1;

        private readonly int _width;
        private readonly int _height;
        private readonly int _activeContainers;
        private readonly int _center;        // K4：聚落中心格（由参数决定，不存档）
        private readonly int _initialHomes;  // K4：开局家户数（开局住宅）；之后新建的家户可以没有住所
        private int[] _home;
        private int[] _container;
        private int[] _work;

        /// <summary>不排除任何保留格、全部容器槽位都视为启用（测试与夹具链路用）。</summary>
        public SpatialModel(SpatialParams parameters, TerrainData terrain, int households)
            : this(parameters, terrain, households, null, SpatialParams.MaxContainers)
        {
        }

        /// <param name="reservedCells">建筑不得占用的格（开局农田）；可为 null。</param>
        /// <param name="activeContainers">真实存在的仓储容器数（其余槽位容量为 0，不是建筑）。</param>
        public SpatialModel(SpatialParams parameters, TerrainData terrain, int households, int[] reservedCells, int activeContainers)
        {
            if (parameters == null) throw new ArgumentNullException("parameters");
            if (terrain == null) throw new ArgumentNullException("terrain");
            if (households < 0) throw new ArgumentOutOfRangeException("households");
            if (activeContainers < 0 || activeContainers > SpatialParams.MaxContainers) throw new ArgumentOutOfRangeException("activeContainers");
            parameters.Validate();
            _width = terrain.Width;
            _height = terrain.Height;
            _activeContainers = activeContainers;
            int cells = _width * _height;
            int center = Cell(parameters.CenterX, parameters.CenterY);
            _center = center;
            _initialHomes = households;
            bool[] blocked = new bool[cells];
            for (int c = 0; c < cells; c++) blocked[c] = terrain.River[c];
            if (reservedCells != null)
            {
                for (int i = 0; i < reservedCells.Length; i++)
                {
                    int c = reservedCells[i];
                    if (c < 0 || c >= cells) throw new ArgumentException("保留格不在网格内: " + c);
                    blocked[c] = true;
                }
            }
            blocked[center] = true; // 中心空地（是河道时本来就不合法）
            _container = new int[SpatialParams.MaxContainers];
            _work = new int[SpatialParams.Jobs];
            for (int c = 0; c < _container.Length; c++)
            {
                int preferred = Cell(parameters.CenterX + parameters.ContainerDx[c], parameters.CenterY + parameters.ContainerDy[c]);
                if (c >= activeContainers) { _container[c] = preferred; continue; }
                _container[c] = Place(preferred, blocked, "仓储容器 " + c);
                blocked[_container[c]] = true;
            }
            for (int j = 0; j < _work.Length; j++)
            {
                int preferred = Cell(parameters.CenterX + parameters.WorkDx[j], parameters.CenterY + parameters.WorkDy[j]);
                _work[j] = Place(preferred, blocked, "工作点 " + (j + 1));
                blocked[_work[j]] = true;
            }
            _home = new int[households];
            for (int h = 0; h < households; h++)
            {
                int best = Nearest(center, blocked);
                if (best < 0) throw new InvalidOperationException("没有足够的空格给所有家户安家");
                _home[h] = best;
                blocked[best] = true;
            }
        }

        /// <summary>首选格合法就用它，否则取最近的合法格。</summary>
        private int Place(int preferred, bool[] blocked, string what)
        {
            if (!blocked[preferred]) return preferred;
            int best = Nearest(preferred, blocked);
            if (best < 0) throw new InvalidOperationException("没有合法的格给" + what);
            return best;
        }

        /// <summary>到 origin 格子距离最近的合法格；同距离取格号小者；没有时返回 -1。</summary>
        private int Nearest(int origin, bool[] blocked)
        {
            int best = -1;
            int bestDistance = int.MaxValue;
            int cells = _width * _height;
            for (int cell = 0; cell < cells; cell++)
            {
                if (blocked[cell]) continue;
                int d = GridMetric.Distance(_width, origin, cell);
                if (d < bestDistance)
                {
                    best = cell;
                    bestDistance = d;
                }
            }
            return best;
        }

        /// <summary>真实存在的仓储容器数（编号小于它的容器是建筑）。</summary>
        public int ActiveContainers { get { return _activeContainers; } }

        private int Cell(int x, int y)
        {
            if (x < 0) x = 0;
            if (y < 0) y = 0;
            if (x >= _width) x = _width - 1;
            if (y >= _height) y = _height - 1;
            return y * _width + x;
        }

        public int Width { get { return _width; } }
        public int Height { get { return _height; } }
        public int HouseholdCount { get { return _home.Length; } }
        public int ContainerSlots { get { return _container.Length; } }

        public int CellX(int cell) { CheckCell(cell); return cell % _width; }
        public int CellY(int cell) { CheckCell(cell); return cell / _width; }

        private void CheckCell(int cell)
        {
            if (cell < 0 || cell >= _width * _height) throw new ArgumentOutOfRangeException("cell");
        }

        /// <summary>家户（从 1 开始）的住所格；K4：运行中新建、还没有住宅的家户返回 NoHome（-1）。</summary>
        public int HomeCell(int household)
        {
            if (household < 1 || household > _home.Length) throw new ArgumentOutOfRangeException("household");
            return _home[household - 1];
        }

        /// <summary>K4：家户是否有住所格（开局家户一定有）。</summary>
        public bool HasHome(int household) { return HomeCell(household) != NoHome; }

        /// <summary>
        /// K4：家户生活的位置 = 住所格；没有住宅时 = 聚落中心格（暂住在中心空地）。只用于距离（取粮、燃料、上工、学习、邻居）；
        /// 洪水、土地损伤等"房子本身"的计算用 HomeCell 并跳过没有住宅的家户。开局家户与 HomeCell 相同。
        /// </summary>
        public int LocationCell(int household)
        {
            int home = HomeCell(household);
            return home == NoHome ? _center : home;
        }

        /// <summary>聚落中心格。</summary>
        public int CenterCell { get { return _center; } }

        /// <summary>K4：开局家户数（它们的住所在构造时排好）。</summary>
        public int InitialHouseholdCount { get { return _initialHomes; } }

        /// <summary>K4：家户 householdId 新建：住所 = NoHome（不分配住宅）。</summary>
        void IHouseholdState.OnHouseholdCreated(int householdId)
        {
            if (householdId != _home.Length + 1) throw new InvalidOperationException("空间模型的家户数与新家户 ID 不连续: " + householdId);
            int[] home = new int[householdId];
            Array.Copy(_home, home, _home.Length);
            home[householdId - 1] = NoHome;
            _home = home;
        }

        void IHouseholdState.OnMemberMoved(int personId, int from, int to) { }

        /// <summary>容器（从 0 开始，即仓储编号）所在格。</summary>
        public int ContainerCell(int container)
        {
            if (container < 0 || container >= _container.Length) throw new ArgumentOutOfRangeException("container");
            return _container[container];
        }

        /// <summary>岗位（从 1 开始）的工作点格。</summary>
        public int WorkplaceCell(int job)
        {
            if (job < 1 || job > _work.Length) throw new ArgumentOutOfRangeException("job");
            return _work[job - 1];
        }

        public int Distance(int cellA, int cellB)
        {
            CheckCell(cellA);
            CheckCell(cellB);
            return GridMetric.Distance(_width, cellA, cellB);
        }

        public ulong Digest()
        {
            HashSerializer hasher = new HashSerializer();
            Serialize(hasher);
            return hasher.Hash;
        }

        public void Serialize(ISerializer s)
        {
            Serialize(s, -1);
        }

        /// <summary>K4：households = 读档时期望的家户数（-1 = 与当前相同；SpatialSystem 传人口的家户数）。</summary>
        public void Serialize(ISerializer s, int households)
        {
            bool reading = s.IsReading;
            int width = _width;
            int height = _height;
            int homes = _home.Length;
            s.Serialize(ref width);
            s.Serialize(ref height);
            s.Serialize(ref homes);
            if (reading)
            {
                if (width != _width || height != _height) throw new InvalidDataException("空间网格尺寸与存档不一致");
                int expected = households < 0 ? _home.Length : households;
                if (homes != expected || homes < _initialHomes) throw new InvalidDataException("家户数量与存档不一致: " + homes);
            }
            int[] home = reading ? new int[homes] : _home;
            int[] container = reading ? new int[_container.Length] : _container;
            int[] work = reading ? new int[_work.Length] : _work;
            int cells = _width * _height;
            for (int i = 0; i < home.Length; i++)
            {
                if (i >= _initialHomes)
                {
                    // K4：新建的家户可以没有住所（NoHome）
                    s.Serialize(ref home[i]);
                    if (reading && (home[i] < NoHome || home[i] >= cells)) throw new InvalidDataException("住所 " + (i + 1) + " 的位置非法: " + home[i]);
                    continue;
                }
                SerializeCell(s, ref home[i], cells, "住所", i + 1);
            }
            for (int i = 0; i < container.Length; i++) SerializeCell(s, ref container[i], cells, "容器", i);
            for (int i = 0; i < work.Length; i++) SerializeCell(s, ref work[i], cells, "工作点", i + 1);
            if (!reading) return;
            _home = home;
            _container = container;
            _work = work;
        }

        private static void SerializeCell(ISerializer s, ref int cell, int cells, string what, int index)
        {
            s.Serialize(ref cell);
            if (s.IsReading && (cell < 0 || cell >= cells)) throw new InvalidDataException(what + " " + index + " 的位置不在网格内: " + cell);
        }
    }
}
