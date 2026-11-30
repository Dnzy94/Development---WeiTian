using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Colony.Core.Workforce;
using Colony.Runtime;
using UnityEngine;

namespace Weitian.Unity
{
    /// <summary>
    /// U4 真实点击测试的桥（只在命令行带 -weitianGuiTest &lt;目录&gt; 时启用）。它**只报告、不操作**：
    /// 每 0.2 秒把游戏状态（tick、速度、各岗位的已生效 / 待执行目标、优先级、暂停、实际人数、工作点状态、反馈、选中对象）
    /// 与界面上每个按钮的屏幕位置写进 state.txt；外部测试脚本（tools/u4_gui_test.ps1）据此用操作系统的鼠标与键盘事件真实点击，
    /// 再读 state.txt 核对结果。脚本写入 shot.txt（文件名）时截一张图；写入 quit.txt 时退出。
    /// 游戏的规则、输入、模拟都不经过这里。
    /// </summary>
    public sealed class GuiTestBridge : MonoBehaviour
    {
        private string _dir;
        private RuntimeHost _host;
        private PlayerHud _hud;
        private SelectionController _selection;
        private float _next;
        private int _written;

        public static string RequestedDir()
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++) if (args[i] == "-weitianGuiTest") return args[i + 1];
            return null;
        }

        private void Start()
        {
            _dir = RequestedDir();
            _host = GetComponent<RuntimeHost>();
            _hud = GetComponent<PlayerHud>();
            _selection = GetComponent<SelectionController>();
            Application.runInBackground = true;
            Directory.CreateDirectory(_dir);
            Debug.Log("Weitian GUI test bridge: " + _dir);
        }

        private void Update()
        {
            string shot = Path.Combine(_dir, "shot.txt");
            if (File.Exists(shot))
            {
                string name = File.ReadAllText(shot).Trim();
                File.Delete(shot);
                if (name.Length > 0) ScreenCapture.CaptureScreenshot(Path.Combine(_dir, name));
            }
            if (File.Exists(Path.Combine(_dir, "quit.txt"))) { File.Delete(Path.Combine(_dir, "quit.txt")); Application.Quit(0); }
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 0.2f;
            Write();
        }

        private static string Clean(string s) { return (s ?? "").Replace('\n', ' ').Replace('\r', ' ').Replace('=', ':'); }

        private void Write()
        {
            if (_host == null || _host.Session == null || _hud == null || _hud.Settlement == null || _hud.Management == null) return;
            GameSession s = _host.Session;
            SettlementView v = _hud.Settlement;
            ManagementController m = _hud.Management;
            StringBuilder b = new StringBuilder();
            b.Append("frame=").Append(++_written).Append('\n');
            b.Append("screen=").Append(Screen.width).Append(',').Append(Screen.height).Append('\n');
            b.Append("tick=").Append(s.Simulation.Tick).Append('\n');
            b.Append("preset=").Append(s.PresetName).Append('\n');
            b.Append("population=").Append(s.Simulation.Oracle.Get<Colony.Core.Population.PopulationOracleView>().AliveCount).Append('\n');
            b.Append("picker=").Append(_hud.PickerVisible ? 1 : 0).Append('\n');
            b.Append("day=").Append(s.Simulation.Tick / s.TicksPerDay).Append('\n');
            b.Append("speed=").Append(s.Speed).Append('\n');
            b.Append("lang=").Append(Colony.Runtime.UiText.Language).Append('\n');   // 010
            b.Append("hash=").Append(s.StateHash().ToString("X16")).Append('\n');
            b.Append("pending=").Append(m.PendingCount).Append('\n');
            b.Append("fuel=batches:").Append(m.QueuedFuelBatches).Append(";pending:").Append(m.FuelOrderPending ? 1 : 0)
             .Append(";done:").Append(s.Simulation.Oracle.Get<Colony.Core.Workshop.WorkshopOracleView>().BatchesDone(Colony.Core.Workshop.Craft.BurnFuel)).Append('\n');
            b.Append("drawer=").Append(_hud.OpenDrawer).Append('\n');
            b.Append("status=").Append(Clean(_host.Status)).Append('\n');
            // 015 诊断（只报告）：游戏窗口是否有焦点
            b.Append("focused=").Append(Application.isFocused ? 1 : 0).Append('\n');
            foreach (JobRow j in v.Jobs)
            {
                b.Append("job.").Append(j.Job).Append("=label:").Append(j.Label).Append(";assigned:").Append(j.Assigned)
                 .Append(";applied:").Append(j.AppliedQuota).Append(";target:").Append(j.Quota).Append(";targetPending:").Append(j.TargetPending ? 1 : 0)
                 .Append(";tier:").Append(j.Tier).Append(";appliedTier:").Append(m.AppliedTier(j.Job)).Append(";priorityPending:").Append(j.PriorityPending ? 1 : 0)
                 .Append(";paused:").Append(j.Paused ? 1 : 0).Append(";appliedPaused:").Append(m.AppliedPaused(j.Job) ? 1 : 0)
                 .Append(";free:").Append(j.FreeEligible).Append(";workersText:").Append(Clean(PlayerHud.WorkersText(j))).Append(";shortfall:").Append(Clean(j.Shortfall)).Append('\n');
            }
            foreach (WorkplaceRow w in v.Workplaces)
                b.Append("site.").Append(w.Job).Append("=status:").Append(Clean(w.Status)).Append(";assigned:").Append(w.Assigned).Append(";worked:").Append(w.WorkedYesterday).Append('\n');
            Colony.Core.Workshop.WorkshopOracleView ws = s.Simulation.Oracle.Get<Colony.Core.Workshop.WorkshopOracleView>();
            int batches = 0;
            for (int r = 0; r < Colony.Core.Workshop.Craft.Count; r++) batches += ws.BatchesDone(r);
            b.Append("batches=").Append(batches).Append('\n');
            b.Append("selected=").Append(Clean(_selection == null ? "" : _selection.Selected)).Append('\n');
            b.Append("selectedJob=").Append(_hud.SelectedWorksiteJob()).Append('\n');
            // 009：教育设置
            b.Append("edu=priority:").Append(m.EducationPriority).Append(";level:").Append(m.EducationLevel).Append(";max:").Append(m.EducationMaxLevel)
             .Append(";pending:").Append(m.EducationPending ? 1 : 0).Append(";applied:").Append(s.Simulation.Player.Get<Colony.Core.Education.EducationPlayerView>().Priority).Append('\n');
            // U6-B：事件流、来访者、家户小传（测试只报告，不操作）
            b.Append("u6=events:").Append(_hud.Feed == null ? 0 : _hud.Feed.Count).Append(";unseen:").Append(_hud.UnseenAttention)
             .Append(";visitorsOpen:").Append(_hud.VisitorsOpen ? 1 : 0).Append(";historyOpen:").Append(_hud.HistoryOpen ? 1 : 0)
             .Append(";house:").Append(_hud.HistoryHousehold).Append(";selEvent:").Append(_hud.SelectedEvent).Append(";selHouse:").Append(_hud.SelectedHousehold()).Append('\n');
            if (_hud.Visitors != null)
            {
                IList<VisitorGroupRow> groups = _hud.Visitors.Groups;
                b.Append("visitors=").Append(groups.Count).Append('\n');
                for (int i = 0; i < groups.Count && i < 3; i++)
                    b.Append("visitor").Append(i).Append("=group:").Append(groups[i].Group).Append(";status:").Append(groups[i].Status).Append(";defers:").Append(groups[i].Defers)
                     .Append(";hosted:").Append(groups[i].HostedBefore ? 1 : 0).Append(";pending:").Append(m.VisitorDecisionPending(groups[i].Group) ? 1 : 0).Append('\n');
            }
            if (_hud.Feed != null)
            {
                IList<FeedItem> items = _hud.Feed.Items;
                for (int i = 0; i < items.Count && i < 3; i++) b.Append("event").Append(i).Append("=kind:").Append(items[i].Kind).Append(";group:").Append(items[i].Group).Append(";text:").Append(Clean(items[i].Text)).Append('\n');
            }
            int start = Math.Max(0, _hud.FeedbackLog.Count - 6);
            for (int i = start; i < _hud.FeedbackLog.Count; i++) b.Append("feedback.").Append(i).Append('=').Append(Clean(_hud.FeedbackLog[i])).Append('\n');
            foreach (KeyValuePair<string, Rect> kv in _hud.ButtonRects)
                b.Append("btn.").Append(kv.Key).Append('=').Append((int)kv.Value.x).Append(',').Append((int)kv.Value.y).Append(',').Append((int)kv.Value.width).Append(',').Append((int)kv.Value.height).Append('\n');
            try
            {
                string tmp = Path.Combine(_dir, "state.tmp");
                File.WriteAllText(tmp, b.ToString());
                string dst = Path.Combine(_dir, "state.txt");
                if (File.Exists(dst)) File.Delete(dst);
                File.Move(tmp, dst);
            }
            catch (IOException) { } // 测试脚本正在读：下一次再写
            catch (UnauthorizedAccessException) { }
        }
    }
}
