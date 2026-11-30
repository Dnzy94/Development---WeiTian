using System.Text;
using Colony.Runtime;
using UnityEngine;

namespace Weitian.Unity
{
    /// <summary>
    /// 调试层（U3 起与玩家 HUD 分开）：默认隐藏，F3 切换。只显示开发信息：tick、StateHash、每帧推进的 tick 与耗时、FPS、
    /// 种子、世界摘要、居民摘要、快速存档状态。不画资源、人口、警告（那是 PlayerHud 的事），玩家界面也不依赖这里的任何文字。
    /// 按键由 PlayerHud 统一处理（同一套 TimeControls）。
    /// </summary>
    public sealed class DebugHud : MonoBehaviour
    {
        private RuntimeHost _host;
        private PlayerHud _player;
        private WorldRenderer _world;
        private ResidentRenderer _residents;
        private readonly StringBuilder _sb = new StringBuilder();
        private GUIStyle _style;
        private Texture2D _bg;

        private void Awake()
        {
            _host = GetComponent<RuntimeHost>();
            _player = GetComponent<PlayerHud>();
            _world = GetComponent<WorldRenderer>();
            _residents = GetComponent<ResidentRenderer>();
        }

        /// <summary>调试文字（自检用）。</summary>
        public string Text { get { return _sb.ToString(); } }

        private void OnGUI()
        {
            if (_host == null || _host.Session == null || _player == null || !_player.DebugVisible) return;
            if (_style == null)
            {
                _bg = new Texture2D(1, 1); _bg.SetPixel(0, 0, new Color(0f, 0f, 0f, 0.78f)); _bg.Apply();
                _style = new GUIStyle(GUI.skin.label); _style.fontSize = 12; _style.normal.textColor = new Color(0.6f, 1f, 0.6f);
                _style.normal.background = _bg; _style.padding = new RectOffset(8, 8, 6, 6); _style.wordWrap = false;
            }
            SessionSnapshot s = _host.Session.Snapshot();
            _sb.Length = 0;
            _sb.Append("DEBUG (F3)\n");
            _sb.Append("Tick ").Append(s.Tick).Append("   game day ").Append(s.DayOfGame).Append("   day fraction ").Append(_host.Session.DayFractionPermille).Append("/1000\n");
            _sb.Append("StateHash ").Append(s.StateHash.ToString("X16")).Append("\n");
            _sb.Append("Seed ").Append(_host.Session.Seed).Append("   speed ").Append(SimSpeeds.Label(s.Speed)).Append('\n');
            int fps = Time.unscaledDeltaTime > 0f ? (int)(1f / Time.unscaledDeltaTime) : 0;
            _sb.Append("Last step ").Append(_host.LastTicks).Append(" ticks, ").Append(_host.LastStepMicros).Append(" us   FPS ").Append(fps).Append('\n');
            if (_world != null && _world.World != null) _sb.Append("World digest ").Append(_world.World.Digest().ToString("X16")).Append('\n');
            if (_residents != null && _residents.View != null) _sb.Append("Residents ").Append(_residents.Count).Append("   digest ").Append(_residents.View.Digest().ToString("X16")).Append('\n');
            if (_host.HasQuickSave) _sb.Append("Quick save tick ").Append(_host.QuickSaveTick).Append("  ").Append(_host.QuickSaveHash.ToString("X16")).Append('\n');
            _sb.Append(_host.Status);
            GUIContent c = new GUIContent(_sb.ToString());
            Vector2 size = _style.CalcSize(c);
            GUI.Label(new Rect(Screen.width - size.x - 10, Screen.height - size.y - 34, size.x, size.y), c, _style);
        }
    }
}
