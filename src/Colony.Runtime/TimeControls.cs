namespace Colony.Runtime
{
    /// <summary>时间控制的动作（按钮与键盘共用）。</summary>
    public enum TimeAction
    {
        None = 0,
        TogglePause = 1,
        Pause = 2,
        X1 = 3,
        X2 = 4,
        X5 = 5,
        X10 = 6
    }

    /// <summary>
    /// U3：时间控制的唯一入口。UI 按钮（⏸ ×1 ×2 ×5 ×10）与键盘（Space、0、1、2、5、4）都先变成 <see cref="TimeAction"/>，
    /// 再由 <see cref="Apply"/> 调用同一个 GameSession（SetSpeed / TogglePause），没有第二套计时。
    /// </summary>
    public static class TimeControls
    {
        /// <summary>键名（Unity KeyCode 的名称）→ 动作。</summary>
        public static TimeAction ForKey(string keyName)
        {
            switch (keyName)
            {
                case "Space": return TimeAction.TogglePause;
                case "Alpha0": case "Keypad0": return TimeAction.Pause;
                case "Alpha1": case "Keypad1": return TimeAction.X1;
                case "Alpha2": case "Keypad2": return TimeAction.X2;
                case "Alpha5": case "Keypad5": return TimeAction.X5;
                case "Alpha4": case "Keypad4": return TimeAction.X10;
                default: return TimeAction.None;
            }
        }

        /// <summary>速度按钮 → 动作（⏸ 按钮是暂停/恢复切换，与 Space 相同）。</summary>
        public static TimeAction ForButton(SimSpeed speed)
        {
            switch (speed)
            {
                case SimSpeed.Paused: return TimeAction.TogglePause;
                case SimSpeed.X1: return TimeAction.X1;
                case SimSpeed.X2: return TimeAction.X2;
                case SimSpeed.X5: return TimeAction.X5;
                case SimSpeed.X10: return TimeAction.X10;
                default: return TimeAction.None;
            }
        }

        public static bool Apply(GameSession session, TimeAction action)
        {
            switch (action)
            {
                case TimeAction.TogglePause: session.TogglePause(); return true;
                case TimeAction.Pause: session.SetSpeed(SimSpeed.Paused); return true;
                case TimeAction.X1: session.SetSpeed(SimSpeed.X1); return true;
                case TimeAction.X2: session.SetSpeed(SimSpeed.X2); return true;
                case TimeAction.X5: session.SetSpeed(SimSpeed.X5); return true;
                case TimeAction.X10: session.SetSpeed(SimSpeed.X10); return true;
                default: return false;
            }
        }
    }
}
