using System;
using System.Collections.Generic;
using Colony.Core.Kernel;

namespace Colony.Core.World
{
    /// <summary>
    /// 水模型：积雪、土壤蓄水、快慢两个线性水库 → 流量 → 水位 → 漫溢 → 淹没 → 排水与退水。
    /// 输入只有每天的气温与降水（来自气候）和静态地形；不依赖玩家行为，也不读取气候之外的任何随机数。
    /// 全部整数运算；中间量用 long，状态用 long，避免极端参数下溢出。所有被除数均非负，所以 C# 的整数除法与参考实现一致。
    /// 本实现忠实对应 tools/m1_ref.py 的 Hydro、hydro_step、stage_of、WaterGrid；两者之间的任何差异都是 bug。
    /// </summary>
    public sealed class WaterModel
    {
        // 参考实现里硬编码的初始状态（没有放进参数文件；Model limitation，见 ADR-0015）：土壤蓄水 100 mm，慢库 30 mm
        public const int InitialSoilStore01mm = 1000;
        public const int InitialBaseStore01mm = 300;

        private readonly WaterParams _p;
        private readonly TerrainData _terrain;
        private readonly int _width;
        private readonly int _height;
        private readonly int[] _drain;

        // 水文状态
        private long _snow;
        private long _soil;
        private long _quick;
        private long _baseFlow;
        private long _discharge;
        private long _lastMelt;
        private long _lastEt;

        // 水面状态：每格水深（mm，0 = 干）；当日河水漫溢造成的淹没格数与水深之和
        private int[] _wet;
        private int[] _next;
        private int _wetCount;
        private int _extentCount;
        private long _extentDepthSum;

        // 水面计算的临时数组（每次调用前清零，不是状态）
        private readonly int[] _extent;
        private readonly bool[] _seen;
        private readonly Stack<int> _stack = new Stack<int>();

        public WaterModel(WaterParams parameters, TerrainData terrain)
        {
            if (parameters == null) throw new ArgumentNullException("parameters");
            if (terrain == null) throw new ArgumentNullException("terrain");
            parameters.Validate();
            _p = parameters;
            _terrain = terrain;
            _width = terrain.Width;
            _height = terrain.Height;

            int cells = _width * _height;
            _drain = new int[cells];
            for (int c = 0; c < cells; c++) _drain[c] = _p.DrainMmPerDay[terrain.Soil[c]];
            _wet = new int[cells];
            _next = new int[cells];
            _extent = new int[cells];
            _seen = new bool[cells];

            _soil = InitialSoilStore01mm;
            _baseFlow = InitialBaseStore01mm;
        }

        public long SnowSwe01mm { get { return _snow; } }
        public long SoilStore01mm { get { return _soil; } }
        public long QuickStore01mm { get { return _quick; } }
        public long BaseStore01mm { get { return _baseFlow; } }
        public long Discharge01mmPerDay { get { return _discharge; } }
        public long LastMelt01mm { get { return _lastMelt; } }
        public long LastEt01mm { get { return _lastEt; } }
        public int StageMm { get { return _p.StageOf(_discharge); } }

        /// <summary>当日有多少个非河道格被河水漫溢（0 表示当日不是洪水日，ADR-0009）。</summary>
        public int ExtentCells { get { return _extentCount; } }

        /// <summary>当日淹没格的水深之和（mm）。</summary>
        public long ExtentDepthSum { get { return _extentDepthSum; } }

        /// <summary>有水的格数（漫溢淹没格加上水退后的残留积水格）。</summary>
        public int WetCells { get { return _wetCount; } }

        public bool IsFloodDay { get { return _extentCount > 0; } }

        /// <summary>地形格总数（只读，S3d 记录系统用它换算洪水严重度；不改变任何水的行为）。</summary>
        public int CellCount { get { return _wet.Length; } }

        public int DepthMm(int cell)
        {
            if (cell < 0 || cell >= _wet.Length) throw new ArgumentOutOfRangeException("cell");
            return _wet[cell];
        }

        public int MaxWetDepthMm
        {
            get
            {
                int max = 0;
                for (int c = 0; c < _wet.Length; c++)
                {
                    if (_wet[c] > max) max = _wet[c];
                }
                return max;
            }
        }

        /// <summary>推进一天：水文一步，换算水位，更新水面。返回当日融雪量（0.1 mm）。</summary>
        public long StepDay(int temperature01C, int precipitation01mm)
        {
            HydroStep(temperature01C, precipitation01mm);
            int stage = _p.StageOf(_discharge);
            if (stage > _terrain.FloodThreshold || _wetCount > 0)
            {
                UpdateGrid(stage);
            }
            else
            {
                _extentCount = 0;
                _extentDepthSum = 0;
            }
            return _lastMelt;
        }

        private void HydroStep(int temp, int precip)
        {
            long rain;
            if (temp < _p.SnowBelow01C)
            {
                _snow += precip;
                rain = 0;
            }
            else
            {
                rain = precip;
            }

            long melt = 0;
            if (temp > 0 && _snow > 0)
            {
                melt = (long)_p.DegreeDay01mmPerC * temp / 10 + rain * _p.RainOnSnowPermille / 1000;
                if (melt > _snow) melt = _snow;
                _snow -= melt;
            }
            _lastMelt = melt;

            long input = rain + melt;
            long et = temp > 0 ? (long)temp * _p.EtCoefficient / 100 : 0;
            long cap = _p.SoilCapacity01mm;
            long rho = _p.RunoffMinPermille + (long)(_p.RunoffMaxPermille - _p.RunoffMinPermille) * _soil / cap;
            long toQuick = input * rho / 1000;
            _soil += input - toQuick;
            if (et > _soil) et = _soil;
            _soil -= et;
            _lastEt = et;

            long leak = _soil * _p.SoilLeakPermille / 1000;
            _soil -= leak;
            if (_soil > cap)
            {
                toQuick += _soil - cap;
                _soil = cap;
            }

            _quick += toQuick;
            long quickOut = _quick * _p.QuickKPermille / 1000;
            _quick -= quickOut;
            _baseFlow += leak;
            long baseOut = _baseFlow * _p.BaseKPermille / 1000;
            _baseFlow -= baseOut;
            _discharge = quickOut + baseOut;
        }

        /// <summary>
        /// 水面更新：水位高于「首个会被淹的水位」时，从全部河道格出发，按固定的邻格顺序（北、东、南、西）做连通漫溢：
        /// 相对河床高程低于水位的相邻格被淹，水深 = 水位 - 相对高程。未被河水覆盖的有水格按所在土壤的排水速度逐日退水。
        /// 淹没范围只由水位与地形决定，与遍历顺序无关；顺序固定是为了让实现可复现、可对照。
        /// </summary>
        public void UpdateGrid(int stageMm)
        {
            int w = _width;
            int h = _height;
            int cells = w * h;
            Array.Clear(_extent, 0, cells);
            int extentCount = 0;
            long extentDepthSum = 0;

            if (stageMm > _terrain.FloodThreshold)
            {
                Array.Clear(_seen, 0, cells);
                _stack.Clear();
                for (int c = 0; c < cells; c++)
                {
                    if (_terrain.River[c])
                    {
                        _seen[c] = true;
                        _stack.Push(c);
                    }
                }
                while (_stack.Count > 0)
                {
                    int c = _stack.Pop();
                    int cx = c % w;
                    int cy = c / w;
                    for (int dir = 0; dir < 4; dir++)
                    {
                        int nx = cx;
                        int ny = cy;
                        if (dir == 0) ny = cy - 1;
                        else if (dir == 1) nx = cx + 1;
                        else if (dir == 2) ny = cy + 1;
                        else nx = cx - 1;
                        if (nx < 0 || nx >= w || ny < 0 || ny >= h) continue;
                        int n = ny * w + nx;
                        if (_seen[n]) continue;
                        if (_terrain.Rel[n] < stageMm)
                        {
                            _seen[n] = true;
                            int depth = stageMm - _terrain.Rel[n];
                            _extent[n] = depth;
                            extentCount++;
                            extentDepthSum += depth;
                            _stack.Push(n);
                        }
                    }
                }
            }

            int wetCount = 0;
            for (int c = 0; c < cells; c++)
            {
                int d = 0;
                if (_extent[c] > 0)
                {
                    d = _extent[c];
                }
                else if (_wet[c] > 0)
                {
                    int remaining = _wet[c] - _drain[c];
                    if (remaining > 0) d = remaining;
                }
                _next[c] = d;
                if (d > 0) wetCount++;
            }
            int[] swap = _wet;
            _wet = _next;
            _next = swap;
            _wetCount = wetCount;
            _extentCount = extentCount;
            _extentDepthSum = extentDepthSum;
        }

        /// <summary>
        /// 对称序列化全部水状态：水文状态、当日结果、有水格（稀疏，按格下标升序）。
        /// 读模式下会校验格数与下标，并整体替换当前状态。
        /// </summary>
        public void Serialize(ISerializer s)
        {
            s.Serialize(ref _snow);
            s.Serialize(ref _soil);
            s.Serialize(ref _quick);
            s.Serialize(ref _baseFlow);
            s.Serialize(ref _discharge);
            s.Serialize(ref _lastMelt);
            s.Serialize(ref _lastEt);
            s.Serialize(ref _extentCount);
            s.Serialize(ref _extentDepthSum);

            int count = _wetCount;
            s.Serialize(ref count);
            if (s.IsReading)
            {
                int cells = _wet.Length;
                if (count < 0 || count > cells) throw new System.IO.InvalidDataException("有水格数量非法: " + count);
                Array.Clear(_wet, 0, cells);
                int previous = -1;
                for (int i = 0; i < count; i++)
                {
                    int cell = 0;
                    int depth = 0;
                    s.Serialize(ref cell);
                    s.Serialize(ref depth);
                    if (cell <= previous || cell >= cells) throw new System.IO.InvalidDataException("有水格下标非法: " + cell);
                    if (depth <= 0) throw new System.IO.InvalidDataException("有水格水深必须为正: " + depth);
                    _wet[cell] = depth;
                    previous = cell;
                }
                _wetCount = count;
                if (_extentCount < 0 || _extentCount > count) throw new System.IO.InvalidDataException("淹没格数非法: " + _extentCount);
            }
            else
            {
                for (int c = 0; c < _wet.Length; c++)
                {
                    if (_wet[c] > 0)
                    {
                        int cell = c;
                        int depth = _wet[c];
                        s.Serialize(ref cell);
                        s.Serialize(ref depth);
                    }
                }
            }
        }
    }
}
