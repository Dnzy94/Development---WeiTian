using Colony.Runtime;
using UnityEngine;

namespace Weitian.Unity
{
    /// <summary>
    /// Unity 端唯一驱动 Core 的地方（U0）。每帧把现实经过的时间（换算成整数微秒）交给 GameSession；
    /// GameSession 的整数时钟决定推进几个 Core tick。浮点只出现在 Unity 的现实时间这一侧，从不进入 Core。
    /// 这里没有任何游戏规则。
    /// </summary>
    public sealed class RuntimeHost : MonoBehaviour
    {
        private GameSession _session;
        private byte[] _quickSave;
        private ulong _quickSaveHash;
        private long _quickSaveTick = -1;
        private string _status = "";
        private long _lastStepMicros;
        private int _lastTicks;

        public GameSession Session { get { return _session; } }
        public string Status { get { return _status; } }
        public bool HasQuickSave { get { return _quickSave != null; } }
        public ulong QuickSaveHash { get { return _quickSaveHash; } }
        public long QuickSaveTick { get { return _quickSaveTick; } }
        public long LastStepMicros { get { return _lastStepMicros; } }
        public int LastTicks { get { return _lastTicks; } }

        private void Awake()
        {
            string content = ContentLocator.Find();
            // U5：新局使用开局预设。默认 = start_presets.json 的 default（Normal 25）；命令行 -weitianPreset easy|normal|hard|legacy 可覆盖
            string preset = Arg("-weitianPreset");
            if (preset == null) preset = Colony.IO.StartPresetFile.Exists(content) ? Colony.IO.StartPresetFile.Read(content).Default : Colony.IO.StartPreset.Legacy;
            NewGame(preset);
        }

        private static string Arg(string name)
        {
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++) if (args[i] == name) return args[i + 1];
            return null;
        }

        /// <summary>U5：开一局新游戏（开局预设）。只换掉 GameSession；渲染与界面看到模拟对象变化后自动重建。快速存档清空。</summary>
        public void NewGame(string preset)
        {
            string content = ContentLocator.Find();
            _session = new GameSession(content, GameSession.DebugSeed, preset);
            _quickSave = null;
            _quickSaveTick = -1;
            _status = "New settlement: " + _session.Preset.Label + " (" + _session.Simulation.Oracle.Get<Colony.Core.Population.PopulationOracleView>().AliveCount + " survivors, seed " + GameSession.DebugSeed + ")";
        }

        private void Update()
        {
            if (_session == null) return;
            long micros = (long)(Time.unscaledDeltaTime * 1000000.0);
            if (micros < 0) micros = 0;
            System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
            _lastTicks = _session.Update(micros);
            watch.Stop();
            if (_lastTicks > 0) _lastStepMicros = watch.ElapsedTicks * 1000000L / System.Diagnostics.Stopwatch.Frequency;
        }

        public void SetSpeed(SimSpeed speed) { _session.SetSpeed(speed); }
        public void TogglePause() { _session.TogglePause(); }

        public void QuickSave()
        {
            _quickSave = _session.Save();
            _quickSaveHash = _session.StateHash();
            _quickSaveTick = _session.Simulation.Tick;
            _status = "Saved at tick " + _quickSaveTick + "  hash " + _quickSaveHash.ToString("X16");
        }

        public void QuickLoad()
        {
            if (_quickSave == null) { _status = "No save yet"; return; }
            _session.Load(_quickSave);
            ulong hash = _session.StateHash();
            _status = (hash == _quickSaveHash ? "Loaded OK" : "LOAD HASH MISMATCH") + "  tick " + _session.Simulation.Tick + "  hash " + hash.ToString("X16");
        }
    }
}
