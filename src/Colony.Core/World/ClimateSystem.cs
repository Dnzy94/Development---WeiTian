using System;
using System.IO;
using Colony.Core.Kernel;

namespace Colony.Core.World
{
    /// <summary>
    /// 气候系统：把纯函数的 ClimateModel 接进 Simulation。
    /// 它没有会变化的状态：「今天」的天气由当前 tick 推导（全局日序号 = 360 + tick / TicksPerDay），
    /// 所以日界线正好落在 tick % TicksPerDay == 0，改变 TicksPerDay 不会改变任何一天的天气，
    /// 读档后（包括在一天中间读档）也不需要重建任何缓存。因此 Update 什么也不做。
    /// 存档只写入气候参数的指纹，用来拒绝「用另一套气候参数的世界读档」。
    /// </summary>
    public sealed class ClimateSystem : ISystem
    {
        /// <summary>游戏第 1 年对应的年序号；年序号 0 是预热年，只供之后的水文预热使用。</summary>
        public const int FirstGameYear = 1;

        private readonly ClimateParams _params;
        private ClimateModel _model;
        private SimContext _context;

        public ClimateSystem(ClimateParams parameters)
        {
            if (parameters == null) throw new ArgumentNullException("parameters");
            parameters.Validate();
            _params = parameters;
        }

        public string Name { get { return "climate"; } }

        /// <summary>气候模型（只读，供之后的水文系统取天气）。Attach 之前为 null。</summary>
        public ClimateModel Model { get { return _model; } }

        /// <summary>当前 tick 所在的全局日序号。</summary>
        public int CurrentGlobalDay
        {
            get { return FirstGameYear * ClimateModel.DaysPerYear + (int)(_context.Tick / _context.Config.TicksPerDay); }
        }

        public void Attach(SimContext context)
        {
            // 气候模型固定为 12 个月 × 30 天；日历配置不同则必须拒绝，而不是悄悄让两套日历错位
            if (context.Config.DaysPerMonth != ClimateModel.DaysPerMonth || context.Config.MonthsPerYear != ClimateParams.Months)
                throw new InvalidOperationException("气候模型要求日历为 12 个月 × 30 天（SimConfig.DaysPerMonth = 30，MonthsPerYear = 12）");
            _context = context;
            _model = new ClimateModel(context.Seed, _params);
            context.Player.Register(new ClimatePlayerView(this));
            context.Oracle.Register(new ClimateOracleView(this));
        }

        public void Update(SimContext context)
        {
        }

        public bool TryHandle(ICommand command, SimContext context)
        {
            return false;
        }

        public void Serialize(ISerializer s)
        {
            ulong fingerprint = _params.Fingerprint();
            s.Serialize(ref fingerprint);
            if (s.IsReading && fingerprint != _params.Fingerprint())
                throw new InvalidDataException("气候参数与存档不一致：存档来自另一套气候参数");
        }
    }

    /// <summary>玩家可知：今天的实际气温与降水（亲眼所见）。年度倾向是真相，不在这里。</summary>
    public sealed class ClimatePlayerView
    {
        private readonly ClimateSystem _system;

        internal ClimatePlayerView(ClimateSystem system)
        {
            _system = system;
        }

        public int Temperature01C
        {
            get { return _system.Model.Weather(_system.CurrentGlobalDay).Temperature01C; }
        }

        public int Precipitation01mm
        {
            get { return _system.Model.Weather(_system.CurrentGlobalDay).Rain01mm; }
        }
    }

    /// <summary>真相：任意一天的完整天气与所在年份的年度倾向。仅供调试、测试与批量模拟。</summary>
    public sealed class ClimateOracleView
    {
        private readonly ClimateSystem _system;

        internal ClimateOracleView(ClimateSystem system)
        {
            _system = system;
        }

        public int CurrentGlobalDay { get { return _system.CurrentGlobalDay; } }

        public DayWeather Today
        {
            get { return _system.Model.Weather(_system.CurrentGlobalDay); }
        }

        public DayWeather Weather(int globalDay)
        {
            return _system.Model.Weather(globalDay);
        }

        public ulong Digest(int years)
        {
            return _system.Model.Digest(years);
        }
    }
}
