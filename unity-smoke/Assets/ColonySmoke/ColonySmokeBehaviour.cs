using System.Collections.Generic;
using System.Text;
using Colony.Core.Kernel;
using Colony.Core.Kernel.Diagnostics;
using Colony.IO;
using UnityEngine;

namespace ColonySmoke
{
    /// <summary>
    /// M0 验证壳，只证明三条通路在 Unity 里走得通（不是最终 UI，也不是最终表现层）：
    ///   1. Core -> PlayerView -> Unity 显示：格子数值来自玩家视图（取整到 10）。
    ///   2. 玩家操作 -> Command -> Core：按钮发出 ProbeAddCommand。
    ///   3. Core -> Signal -> Unity：阈值与命令被拒绝的 Signal 显示在屏幕上。
    /// 启动时还会运行 SmokeChecks（与 .NET 命令行、xUnit 共用），其金色哈希必须与 .NET 上逐位一致。
    /// 界面文字使用英文，因为 IMGUI 默认字体不含 CJK 字形。
    /// </summary>
    public sealed class ColonySmokeBehaviour : MonoBehaviour
    {
        private Simulation _sim;
        private SimConfig _config;
        private PacingProfile _pacing;
        private SmokeReport _report;
        private readonly List<Signal> _signalBuffer = new List<Signal>();
        private readonly List<string> _signalLog = new List<string>();
        private double _tickAccumulator;
        private int _speedIndex = 1;

        private void Start()
        {
            _config = new SimConfig();
            _pacing = new PacingProfile();
            _sim = ProbeFactory.Create(SmokeChecks.GoldenSeed, _config);
            _report = SmokeChecks.Run();
            Debug.Log("[ColonySmoke]\n" + _report);
        }

        private void Update()
        {
            int speed = _pacing.SpeedMultipliers[_speedIndex];
            _tickAccumulator += _pacing.TicksPerRealSecond(_config, PacingStage.Early, speed) * Time.deltaTime;
            int steps = (int)_tickAccumulator;
            if (steps <= 0) return;

            _tickAccumulator -= steps;
            if (steps > 600) steps = 600;
            _sim.Step(steps);
            PumpSignals();
        }

        private void PumpSignals()
        {
            _signalBuffer.Clear();
            _sim.Signals.Drain(_signalBuffer);
            for (int i = 0; i < _signalBuffer.Count; i++)
            {
                Signal s = _signalBuffer[i];
                _signalLog.Add("tick " + s.Tick + "  kind " + s.Kind + "  a=" + s.A + "  b=" + s.B);
            }
            while (_signalLog.Count > 8) _signalLog.RemoveAt(0);
        }

        private void OnGUI()
        {
            if (_sim == null) return;

            GUILayout.BeginArea(new Rect(12, 12, 620, 720));

            GUILayout.Label(_report.Ok ? "SMOKE CHECKS: PASS" : "SMOKE CHECKS: FAIL");
            if (!_report.Ok)
            {
                for (int i = 0; i < _report.Failed.Count; i++) GUILayout.Label(_report.Failed[i]);
            }

            GUILayout.Label("tick " + _sim.Tick + "    " + _sim.Player.Time);

            GUILayout.BeginHorizontal();
            for (int i = 0; i < _pacing.SpeedMultipliers.Length; i++)
            {
                if (GUILayout.Button(_pacing.SpeedMultipliers[i] + "x")) _speedIndex = i;
            }
            GUILayout.EndHorizontal();

            ProbePlayerView view = _sim.Player.Get<ProbePlayerView>();
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Player view (rounded to 10):");
            for (int row = 0; row < 4; row++)
            {
                for (int col = 0; col < 4; col++) sb.Append(view.GetCell(row * 4 + col).ToString().PadLeft(7));
                sb.AppendLine();
            }
            GUILayout.Label(sb.ToString());

            if (GUILayout.Button("Command: cell 3 += 250")) _sim.Enqueue(new ProbeAddCommand(3, 250));
            if (GUILayout.Button("Command: invalid cell 999 (expect a rejection signal)")) _sim.Enqueue(new ProbeAddCommand(999, 1));

            GUILayout.Label("Latest signals:");
            for (int i = 0; i < _signalLog.Count; i++) GUILayout.Label(_signalLog[i]);

            GUILayout.EndArea();
        }
    }
}
