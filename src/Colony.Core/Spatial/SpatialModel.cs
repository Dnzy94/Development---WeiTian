using System;
using System.IO;
using Colony.Core.Kernel;
using Colony.Core.World;

namespace Colony.Core.Spatial
{
    /// <summary>
    /// 空间模型：家户住所、仓储容器、岗位工作点各占一个世界格（复用地形的网格）。
    /// 构造规则（确定性）：容器与工作点 = 聚落中心 + 参数偏移（夹到网格内）；
    /// 住所 = 从中心向外，按（到中心的格子距离，格号）升序，跳过河流格与已被容器或工作点占用的格，第 h 个家户取第 h 个。
    /// 位置是存档状态（读档时校验在网格内与数量一致），参与状态哈希。不做动画、移动与寻路。
    /// </summary>
    public sealed class SpatialModel
    {
        private readonly int _width;
        private readonly int _height;
        private int[] _home;
        private int[] _container;
        private int[] _work;

        public SpatialModel(SpatialParams parameters, TerrainData terrain, int households)
        {
            if (parameters == null) throw new ArgumentNullException("parameters");
            if (terrain == null) throw new ArgumentNullException("terrain");
            if (households < 0) throw new ArgumentOutOfRangeException("households");
            parameters.Validate();
            _width = terrain.Width;
            _height = terrain.Height;
            int cells = _width * _height;
            int center = Cell(parameters.CenterX, parameters.CenterY);
            _container = new int[SpatialParams.MaxContainers];
            _work = new int[SpatialParams.Jobs];
            bool[] used = new bool[cells];
            for (int c = 0; c < _container.Length; c++)
            {
                _container[c] = Cell(parameters.CenterX + parameters.ContainerDx[c], parameters.CenterY + parameters.ContainerDy[c]);
                used[_container[c]] = true;
            }
            for (int j = 0; j < _work.Length; j++)
            {
                _work[j] = Cell(parameters.CenterX + parameters.WorkDx[j], parameters.CenterY + parameters.WorkDy[j]);
                used[_work[j]] = true;
            }
            _home = new int[households];
            for (int h = 0; h < households; h++)
            {
                int best = -1;
                int bestDistance = int.MaxValue;
                for (int cell = 0; cell < cells; cell++)
                {
                    if (used[cell] || terrain.River[cell]) continue;
                    int d = GridMetric.Distance(_width, center, cell);
                    if (d < bestDistance)
                    {
                        best = cell;
                        bestDistance = d;
                    }
                }
                if (best < 0) throw new InvalidOperationException("没有足够的空格给所有家户安家");
                _home[h] = best;
                used[best] = true;
            }
        }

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

        /// <summary>家户（从 1 开始）的住所格。</summary>
        public int HomeCell(int household)
        {
            if (household < 1 || household > _home.Length) throw new ArgumentOutOfRangeException("household");
            return _home[household - 1];
        }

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
                if (homes != _home.Length) throw new InvalidDataException("家户数量与存档不一致: " + homes);
            }
            int[] home = reading ? new int[_home.Length] : _home;
            int[] container = reading ? new int[_container.Length] : _container;
            int[] work = reading ? new int[_work.Length] : _work;
            int cells = _width * _height;
            for (int i = 0; i < home.Length; i++) SerializeCell(s, ref home[i], cells, "住所", i + 1);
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
