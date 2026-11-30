using UnityEngine;

namespace Weitian.Unity
{
    /// <summary>
    /// 俯视（略倾斜）相机：WASD / 方向键平移、滚轮缩放（高度有上下限）、焦点限制在地图范围内。
    /// 输入读 IMGUI 事件（旧输入系统与新 Input System 都兼容）。只读显示，不影响模拟；暂停时也能移动。
    /// </summary>
    public sealed class TopDownCamera : MonoBehaviour
    {
        public float MinHeight = 8f; // U2：可拉近到看清居民
        public float MaxHeight = 1100f;
        public float PanSpeedAtDefault = 120f;

        private float _height = 260f;
        private Vector3 _focus;
        private Vector2 _min, _max;
        private bool _up, _down, _left, _right;

        public float Height { get { return _height; } }
        public Vector3 Focus { get { return _focus; } }
        /// <summary>015：当前俯角（度）。高处 53.13°（012 起不变），低处渐变到较平的角度，近景能看到墙面与门。</summary>
        public float Pitch { get { return PitchAt(_height); } }

        private float _pitchFar = 53.13f, _pitchNear = 53.13f, _pitchLow = 15f, _pitchHigh = 70f;

        /// <summary>015：由显示格距决定的相机范围与俯角（WorldRenderer 的同一个换算）。</summary>
        public void SetScale(float maxHeight, float startHeight, VisualConfig.Display d)
        {
            MaxHeight = Mathf.Max(MinHeight + 1f, maxHeight);
            _pitchFar = d.pitchFar; _pitchNear = d.pitchNear; _pitchLow = d.pitchLowHeight; _pitchHigh = Mathf.Max(d.pitchLowHeight + 1f, d.pitchHighHeight);
            _height = Mathf.Clamp(startHeight, MinHeight, MaxHeight);
            Apply();
        }

        public float PitchAt(float height)
        {
            float t = Mathf.Clamp01((height - _pitchLow) / (_pitchHigh - _pitchLow));
            t = t * t * (3f - 2f * t);
            return Mathf.Lerp(_pitchNear, _pitchFar, t);
        }

        /// <summary>设置地图范围（米）并把焦点放在 center。</summary>
        public void Configure(Vector2 min, Vector2 max, Vector3 center)
        {
            _min = min;
            _max = max;
            _focus = center;
            Camera cam = GetComponent<Camera>();
            if (cam != null) { cam.farClipPlane = 6000f; cam.nearClipPlane = 0.5f; cam.backgroundColor = new Color(0.62f, 0.66f, 0.68f); cam.clearFlags = CameraClearFlags.SolidColor; }
            Apply();
        }

        public void LookAt(Vector3 focus, float height)
        {
            _focus = focus;
            _height = Mathf.Clamp(height, MinHeight, MaxHeight);
            Apply();
        }

        /// <summary>平移（方向为地图平面上的 x/z，seconds 为持续时间），速度随高度变化。</summary>
        public void Pan(Vector2 direction, float seconds)
        {
            float speed = PanSpeedAtDefault * (_height / 260f);
            _focus += new Vector3(direction.x, 0f, direction.y) * speed * seconds;
            Apply();
        }

        /// <summary>缩放：正数拉远、负数拉近（滚轮刻度）。</summary>
        public void Zoom(float steps)
        {
            _height = Mathf.Clamp(_height * Mathf.Pow(1.12f, steps), MinHeight, MaxHeight);
            Apply();
        }

        private void Apply()
        {
            if (_max.x > _min.x)
            {
                _focus.x = Mathf.Clamp(_focus.x, _min.x, _max.x);
                _focus.z = Mathf.Clamp(_focus.z, _min.y, _max.y);
            }
            float back = _height / Mathf.Tan(PitchAt(_height) * Mathf.Deg2Rad);   // 53.13° 时 = 0.75 × 高度（与 012 相同）
            transform.position = _focus + new Vector3(0f, _height, -back);
            transform.LookAt(_focus);
        }

        private void LateUpdate()
        {
            Vector2 move = Vector2.zero;
            if (_up) move.y += 1;
            if (_down) move.y -= 1;
            if (_left) move.x -= 1;
            if (_right) move.x += 1;
            if (move != Vector2.zero) Pan(move.normalized, Time.unscaledDeltaTime);
        }

        private void OnGUI()
        {
            Event e = Event.current;
            if (e.type == EventType.KeyDown || e.type == EventType.KeyUp)
            {
                bool down = e.type == EventType.KeyDown;
                switch (e.keyCode)
                {
                    case KeyCode.W: case KeyCode.UpArrow: _up = down; break;
                    case KeyCode.S: case KeyCode.DownArrow: _down = down; break;
                    case KeyCode.A: case KeyCode.LeftArrow: _left = down; break;
                    case KeyCode.D: case KeyCode.RightArrow: _right = down; break;
                }
            }
            else if (e.type == EventType.ScrollWheel)
            {
                Zoom(e.delta.y > 0 ? 1f : -1f);
            }
        }
    }
}
