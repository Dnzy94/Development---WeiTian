using System;
using System.Collections.Generic;
using Colony.Core.Agriculture;
using Colony.Core.Kernel;
using Colony.Core.Observable;

namespace Colony.Runtime
{
    /// <summary>
    /// 指令 010 阶段 3：承载力提示的读模型（资源抽屉里的"粮食流入 / 流出"）。只读 Core 的 Player 层（<see cref="ResourceFlowPlayerView"/>），不读 Oracle，不写 Core。
    /// - "开局以来"：直接是 Core 的累计值（在存档里），读档后照样准确。
    /// - "近 N 天"：Runtime 每天记一次累计值，窗口值 = 现在 − 窗口起点的记录。记录不进存档：读档或换局后从当时重新记，
    ///   界面写明"读档前的日子不计"，窗口不足 N 天时显示实际天数。
    /// - 口径：流入 / 流出是一切入库 / 出库（不是"收获 / 吃掉"）；整单位，每次取值向下取整，窗口值可能有 ±1 的取整误差。
    /// </summary>
    public sealed class FoodFlowView
    {
        public const int RecentDays = 30;
        public const int YearDays = 360;

        private struct Sample { public int Day; public int In; public int Out; }

        private readonly GameSession _session;
        private readonly int _kind;
        private readonly List<Sample> _samples = new List<Sample>();
        private Simulation _sim;
        private bool _afterLoad;

        public FoodFlowView(GameSession session) : this(session, ResourceKind.Food) { }

        public FoodFlowView(GameSession session, int kind)
        {
            if (session == null) throw new ArgumentNullException("session");
            _session = session;
            _kind = kind;
        }

        /// <summary>每帧（或每次取值前）调用：日子变了就记一笔。</summary>
        public void Refresh()
        {
            Simulation sim = _session.Simulation;
            if (!ReferenceEquals(sim, _sim))
            {
                _afterLoad = _sim != null || sim.Tick > 0;   // 中途接上（读档 / 读档后启动）：之前的日子没有记录
                _sim = sim;
                _samples.Clear();
            }
            ResourceFlowPlayerView f = sim.Player.Get<ResourceFlowPlayerView>();
            if (f == null) return;
            int day = Today;
            if (_samples.Count > 0 && _samples[_samples.Count - 1].Day >= day) return;
            _samples.Add(new Sample { Day = day, In = f.InTotal(_kind), Out = f.OutTotal(_kind) });
            while (_samples.Count > 0 && _samples[0].Day < day - YearDays - 1) _samples.RemoveAt(0);
        }

        /// <summary>开局以来的累计流入 / 流出（Core）。</summary>
        public int InSinceStart { get { ResourceFlowPlayerView f = Flow; return f == null ? 0 : f.InTotal(_kind); } }
        public int OutSinceStart { get { ResourceFlowPlayerView f = Flow; return f == null ? 0 : f.OutTotal(_kind); } }

        /// <summary>这段记录是中途开始的（读档后），窗口不包括读档前的日子。</summary>
        public bool StartedAfterLoad { get { Refresh(); return _afterLoad; } }

        /// <summary>
        /// 最近 days 天（不超过已有记录）的流入与流出。返回实际覆盖的天数（0 = 今天刚开始记录）。
        /// </summary>
        public int Window(int days, out int inflow, out int outflow)
        {
            Refresh();
            inflow = outflow = 0;
            if (_samples.Count == 0) return 0;
            int today = Today;
            Sample start = _samples[_samples.Count - 1];
            for (int i = 0; i < _samples.Count; i++) if (_samples[i].Day >= today - days) { start = _samples[i]; break; }
            ResourceFlowPlayerView f = Flow;
            if (f == null) return 0;
            inflow = f.InTotal(_kind) - start.In;
            outflow = f.OutTotal(_kind) - start.Out;
            return today - start.Day;
        }

        /// <summary>界面行："近 30 天净变化"。</summary>
        public string RecentText()
        {
            int i, o;
            int span = Window(RecentDays, out i, out o);
            if (span == 0) return UiText.T("flow.recording");
            int net = i - o;
            return UiText.F("flow.recent", span, (net > 0 ? "+" : "") + net, i, o);
        }

        /// <summary>界面行："近一年流入 / 流出"。</summary>
        public string YearText()
        {
            int i, o;
            int span = Window(YearDays, out i, out o);
            if (span == 0) return UiText.T("flow.recording");
            return UiText.F("flow.window", span, i, o);
        }

        public string SinceStartText() { return UiText.F("flow.since_start", InSinceStart, OutSinceStart); }

        private ResourceFlowPlayerView Flow { get { return _session.Simulation.Player.Get<ResourceFlowPlayerView>(); } }

        /// <summary>已经结算完的天数（从 0 起）。</summary>
        private int Today { get { return (int)(_session.Simulation.Tick / _session.TicksPerDay); } }
    }
}
