using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Colony.Core.World;
using Colony.Runtime;
using UnityEngine;

namespace Weitian.Unity
{
    /// <summary>
    /// 运行时自检（只在命令行带 -weitianSelfTest 时启用）：在真实的 Unity 帧循环里自动走一遍验证清单，
    /// 结果写入 -weitianSelfTestLog 指定的文件（默认 persistentDataPath/u0-selftest.log），截图，然后退出。
    /// U0：暂停、速度、存读档、帧循环 = 直接推进。U1：世界搭建、世界摘要、相机平移与缩放、点选地面 / 森林 / 水 / 建筑 / 工作点 / 农田。
    /// 不改变任何游戏规则；只通过公开操作驱动。
    /// </summary>
    public sealed class RuntimeSelfTest : MonoBehaviour
    {
        private RuntimeHost _host;
        private WorldRenderer _renderer;
        private SelectionController _selection;
        private TopDownCamera _camera;
        private readonly StringBuilder _log = new StringBuilder();
        private bool _allPass = true;
        private string _logPath;

        public static bool Requested()
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++) { if (args[i] == "-weitianSelfTest") return true; }
            return false;
        }

        private static string Arg(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++) { if (args[i] == name) return args[i + 1]; }
            return null;
        }

        private void Start()
        {
            _host = GetComponent<RuntimeHost>();
            _renderer = GetComponent<WorldRenderer>();
            _selection = GetComponent<SelectionController>();
            Application.runInBackground = true; // 自检窗口没有焦点时也要继续帧循环（独立构建默认失焦即暂停）
            Debug.Log("Weitian self-test started");
            _logPath = Arg("-weitianSelfTestLog") ?? Path.Combine(Application.persistentDataPath, "u0-selftest.log");
            StartCoroutine(Run());
        }

        private void Check(string name, bool ok, string detail)
        {
            if (!ok) _allPass = false;
            _log.Append(ok ? "PASS  " : "FAIL  ").Append(name).Append("  ").Append(detail.Replace('\n', ' ')).Append('\n');
        }

        private long Tick { get { return _host.Session.Simulation.Tick; } }
        private ulong Hash { get { return _host.Session.StateHash(); } }

        private IEnumerator RunAt(SimSpeed speed, float seconds, long[] ticksOut, int slot)
        {
            long start = Tick;
            float t0 = Time.realtimeSinceStartup;
            _host.SetSpeed(speed);
            yield return new WaitForSecondsRealtime(seconds);
            float elapsed = Time.realtimeSinceStartup - t0;
            _host.SetSpeed(SimSpeed.Paused);
            ticksOut[slot] = Tick - start;
            _log.Append("      ").Append(SimSpeeds.Label(speed)).Append(": ").Append(ticksOut[slot]).Append(" ticks in ")
                .Append(elapsed.ToString("0.00")).Append(" s = ").Append((ticksOut[slot] / elapsed).ToString("0.00")).Append(" ticks/s\n");
        }

        /// <summary>相机对准世界坐标点，在下一帧把它投到屏幕上点选。</summary>
        private IEnumerator SelectWorldPoint(Vector3 point, float height)
        {
            _camera.LookAt(point, height);
            yield return null;
            Vector3 screen = Camera.main.WorldToScreenPoint(point);
            _selection.SelectAtScreen(new Vector2(screen.x, screen.y));
        }

        private Vector3 ObjectCenter(string label)
        {
            GameObject go = GameObject.Find(label);
            if (go == null) return Vector3.zero;
            Renderer[] renderers = go.GetComponentsInChildren<Renderer>(); // 包括自身（农田是没有子物体的单个方块）
            if (renderers.Length == 0) return go.transform.position;
            Bounds b = renderers[0].bounds;
            foreach (Renderer r in renderers) b.Encapsulate(r.bounds);
            return b.center;
        }

        private int FindCell(Func<int, bool> pred)
        {
            WorldView w = _renderer.World;
            int center = w.CenterCell;
            int best = -1, bestDist = int.MaxValue;
            for (int c = 0; c < w.CellCount; c++)
            {
                if (!pred(c)) continue;
                int d = Math.Abs(w.CellX(c) - w.CellX(center)) + Math.Abs(w.CellY(c) - w.CellY(center));
                if (d < bestDist) { best = c; bestDist = d; }
            }
            return best;
        }

        private IEnumerator Run()
        {
            _log.Append("Weitian runtime self-test (U0 + U1 + U2 + U3 + U4 + U5 + U5.1 + U6-B + 009)  Unity ").Append(Application.unityVersion).Append("  platform ").Append(Application.platform).Append('\n');
            yield return null;
            yield return null;
            _camera = Camera.main.GetComponent<TopDownCamera>();

            // ===== U1：世界 =====
            WorldView world = _renderer.World;
            Check("world built from Core", world != null && world.CellCount == 32 * 32 && _renderer.ObjectCount > 0 && _renderer.TreeCount > 0,
                "cells " + world.CellCount + ", objects " + _renderer.ObjectCount + ", trees " + _renderer.TreeCount + ", cell " + world.CellSizeM + " m");
            _log.Append("      world digest ").Append(world.Digest().ToString("X16")).Append("  (seed ").Append(_host.Session.Seed).Append(")\n");

            // 全景截图
            _camera.LookAt(_renderer.CellCenter(world.CenterCell), 760f);
            yield return new WaitForSecondsRealtime(0.5f);
            ScreenCapture.CaptureScreenshot(Path.ChangeExtension(_logPath, null) + "-overview.png");
            yield return new WaitForSecondsRealtime(0.5f);

            // 相机：平移、缩放、上下限
            _camera.LookAt(_renderer.CellCenter(world.CenterCell), 260f);
            Vector3 f0 = _camera.Focus;
            _camera.Pan(new Vector2(1f, 0f), 1f);
            Check("camera pans", _camera.Focus.x > f0.x, f0.x.ToString("0") + " -> " + _camera.Focus.x.ToString("0"));
            float h0 = _camera.Height;
            _camera.Zoom(3f);
            Check("camera zooms out", _camera.Height > h0, h0.ToString("0") + " -> " + _camera.Height.ToString("0"));
            _camera.Zoom(-100f);
            Check("zoom has a minimum", Mathf.Approximately(_camera.Height, _camera.MinHeight), _camera.Height.ToString("0"));
            _camera.Zoom(100f);
            Check("zoom has a maximum", Mathf.Approximately(_camera.Height, _camera.MaxHeight), _camera.Height.ToString("0"));

            // 点选：地面（草地）、森林、水、房屋、工作点（采石）、农田
            int grass = FindCell(c => world.TerrainClassAt(c) == TerrainClass.Terrace && !world.IsWater(c) && world.TreeCount(c) == 0 && !Occupied(c));
            yield return SelectWorldPoint(_renderer.CellCenter(grass) + new Vector3(0, 0, 0), 90f);
            Check("select ground", _selection.Selected.Contains("Grassland") && _selection.SelectedCell == grass, _selection.Selected);
            int forest = FindCell(c => world.TerrainClassAt(c) == TerrainClass.Forest && !world.IsWater(c) && !Occupied(c));
            yield return SelectWorldPoint(_renderer.CellCenter(forest), 90f);
            Check("select forest", _selection.Selected.Contains("Forest") && _selection.SelectedCell == forest, _selection.Selected);
            int water = FindCell(c => world.TerrainClassAt(c) == TerrainClass.River);
            yield return SelectWorldPoint(_renderer.CellCenter(water), 90f);
            Check("select water", _selection.Selected.Contains("River"), _selection.Selected);
            yield return SelectWorldPoint(ObjectCenter("House (household 1)"), 70f);
            Check("select house", _selection.Selected.StartsWith("House\nHousehold 1"), _selection.Selected);
            yield return SelectWorldPoint(ObjectCenter(WorldView.WorkplaceLabel(Colony.Core.Workforce.Job.Mining)), 70f);
            Check("select quarry (work site)", _selection.Selected.Contains("Quarry") && _selection.Selected.Contains("Recipes"), _selection.Selected);
            yield return SelectWorldPoint(ObjectCenter(WorldView.FieldLabel(0)), 120f);
            Check("select farm field", _selection.Selected.StartsWith("Farm field"), _selection.Selected);

            // 聚落近景截图
            _camera.LookAt(_renderer.CellCenter(world.CenterCell), 150f);
            yield return new WaitForSecondsRealtime(0.5f);
            ScreenCapture.CaptureScreenshot(Path.ChangeExtension(_logPath, null) + "-settlement.png");
            yield return new WaitForSecondsRealtime(0.5f);

            // ===== U0：时间 =====
            ulong h0Hash = Hash;
            yield return new WaitForSecondsRealtime(1f);
            Check("starts paused, no ticks", Tick == 0 && Hash == h0Hash && _host.Session.Speed == SimSpeed.Paused, "tick " + Tick);

            long[] ticks = new long[4];
            long dayBefore = _host.Session.Snapshot().DayOfGame;
            yield return RunAt(SimSpeed.X1, 5f, ticks, 0);
            long dayAfter = _host.Session.Snapshot().DayOfGame;
            Check("x1 advances the day", ticks[0] > 0 && dayAfter > dayBefore, "day " + dayBefore + " -> " + dayAfter);

            long pausedTick = Tick;
            ulong pausedHash = Hash;
            _host.TogglePause();
            _host.TogglePause();
            yield return new WaitForSecondsRealtime(3f);
            Check("pause holds tick and StateHash", Tick == pausedTick && Hash == pausedHash, "tick " + Tick);

            long[] fast = new long[4];
            yield return RunAt(SimSpeed.X2, 3f, fast, 1);
            yield return RunAt(SimSpeed.X5, 3f, fast, 2);
            yield return RunAt(SimSpeed.X10, 3f, fast, 3);
            Check("x2 faster than x1 per second", fast[1] / 3.0 > ticks[0] / 5.0, "");
            Check("x5 faster than x2", fast[2] > fast[1], "");
            Check("x10 faster than x5", fast[3] > fast[2], "");

            _host.QuickSave();
            long savedTick = Tick;
            ulong savedHash = Hash;
            _host.SetSpeed(SimSpeed.X10);
            yield return new WaitForSecondsRealtime(2f);
            _host.SetSpeed(SimSpeed.Paused);
            long movedTick = Tick;
            _host.QuickLoad();
            yield return null; // 世界在读档后重搭
            yield return null;
            Check("save/load restores StateHash", Tick == savedTick && Hash == savedHash && movedTick > savedTick,
                "saved tick " + savedTick + ", moved to " + movedTick + ", loaded tick " + Tick + "  " + Hash.ToString("X16"));
            Check("world rebuilt after load is identical", _renderer.World != null && _renderer.World.Digest() == world.Digest(), _renderer.World.Digest().ToString("X16"));

            GameSession direct = new GameSession(ContentLocator.Find(), GameSession.DebugSeed, _host.Session.PresetName);
            direct.StepTicks((int)Tick);
            Check("frame-driven state == direct stepping", direct.StateHash() == Hash, "tick " + Tick + "  " + Hash.ToString("X16"));

            // ===== U2：居民 =====
            yield return RunU2();

            // ===== U3：玩家信息层 =====
            yield return RunU3();

            // ===== U4：玩家管理（UI 回调测试：调用的是按钮点击时执行的同一个方法；真实鼠标点击见 tools/u4_gui_test.ps1）=====
            yield return RunU4();

            // ===== U5：开局预设（New Settlement）=====
            yield return RunU5();

            // ===== U6-B：事件流、来访者、家户小传（UI 回调测试；真实点击见 tools/u4_gui_test.ps1）=====
            yield return RunU6();

            // ===== C2：建造（放置预览、合法性三色、修路与桥、施工到完工、存读档、UI 不改 Core）=====
            yield return RunC2();

            _log.Append(_allPass ? "RESULT: PASS\n" : "RESULT: FAIL\n");
            File.WriteAllText(_logPath, _log.ToString());
            Debug.Log(_log.ToString());
#if UNITY_EDITOR
            UnityEditor.EditorApplication.Exit(_allPass ? 0 : 1); // Editor Play Mode 自检：结束后退出编辑器
#else
            Application.Quit(_allPass ? 0 : 1);
#endif
        }

        private IEnumerator RunU5()
        {
            PlayerHud hud = GetComponent<PlayerHud>();
            ResidentRenderer residents = GetComponent<ResidentRenderer>();
            _selection.Clear();
            string[] names = { "easy", "hard", "normal" };
            int[] expected = { 15, 35, 25 };
            for (int i = 0; i < names.Length; i++)
            {
                hud.PressNewGame(names[i]);   // 与点击 New Settlement 面板上的按钮相同
                for (int f = 0; f < 4; f++) yield return null;
                int alive = _host.Session.Simulation.Oracle.Get<Colony.Core.Population.PopulationOracleView>().AliveCount;
                Check("U5 new " + names[i] + " settlement starts with " + expected[i] + " survivors (Core state)",
                    _host.Session.PresetName == names[i] && alive == expected[i] && residents.Count == expected[i] && hud.PopulationText == "Population " + expected[i] && _host.Session.Simulation.Tick == 0,
                    "preset " + _host.Session.PresetName + ", Core alive " + alive + ", rendered " + residents.Count + ", HUD " + hud.PopulationText);
            }
            // 存读档保留预设生成的状态
            hud.PressNewGame("hard");
            for (int f = 0; f < 4; f++) yield return null;
            yield return AdvanceDays(3);
            hud.PressKey("F5");
            ulong saved = Hash;
            int savedAlive = _host.Session.Simulation.Oracle.Get<Colony.Core.Population.PopulationOracleView>().AliveCount;
            hud.PressTarget(Colony.Core.Workforce.Job.Farming, 2);
            yield return AdvanceDays(2);
            hud.PressKey("F9");
            for (int f = 0; f < 3; f++) yield return null;
            Check("U5 save/load keeps the Hard settlement", _host.Session.PresetName == "hard" && Hash == saved
                && _host.Session.Simulation.Oracle.Get<Colony.Core.Population.PopulationOracleView>().AliveCount == savedAlive, _host.Session.PresetName + " " + Hash.ToString("X16"));
            GameSession direct = new GameSession(ContentLocator.Find(), GameSession.DebugSeed, "hard");
            direct.StepTicks((int)Tick);
            Check("U5 Hard frame-driven == direct stepping", direct.StateHash() == Hash, "tick " + Tick);
            // U5.1：伐木营地的 Order fuel（现有 Core 工坊订单；UI 回调测试，真实点击见 tools/u4_gui_test.ps1）
            hud.PressNewGame("hard");
            for (int f = 0; f < 4; f++) yield return null;
            hud.LocateWorksite(Colony.Core.Workforce.Job.Forestry);
            yield return new WaitForSecondsRealtime(0.4f);
            Check("U5.1 Logging camp panel shows Order fuel", hud.ButtonRects.ContainsKey("panel.orderfuel"), "");
            int queued0 = hud.Management.QueuedFuelBatches;
            CommandResult order = hud.PressOrderFuel();
            Check("U5.1 Order fuel is pending until the next game day", order.Submitted && hud.Management.FuelOrderPending && hud.Management.QueuedFuelBatches == queued0, order.Message);
            yield return AdvanceDays(1);
            int queued1 = hud.Management.QueuedFuelBatches;
            Check("U5.1 fuel order applied in Core", !hud.Management.FuelOrderPending && queued1 >= queued0 + ManagementController.FuelOrderBatches - 2
                && hud.FeedbackLog.Exists(x => x.StartsWith("Fuel order added")), "queued " + queued0 + " → " + queued1);
            yield return new WaitForSecondsRealtime(0.3f);
            ScreenCapture.CaptureScreenshot(U4Shot("u51-order-fuel.png"));
            yield return new WaitForSecondsRealtime(0.4f);
            _selection.Clear();

            // 面板截图，然后回到默认 Normal
            hud.PressNewGame("normal");
            hud.ShowPicker(true);
            _camera.LookAt(_renderer.CellCenter(_renderer.World.CenterCell), 230f);
            yield return new WaitForSecondsRealtime(0.6f);
            ScreenCapture.CaptureScreenshot(U4Shot("u5-new-settlement.png"));
            yield return new WaitForSecondsRealtime(0.4f);
            Check("U5 picker lists Easy / Normal / Hard", hud.ButtonRects.ContainsKey("newgame.easy") && hud.ButtonRects.ContainsKey("newgame.normal") && hud.ButtonRects.ContainsKey("newgame.hard"), "");
            hud.ShowPicker(false);
        }

        private IEnumerator RunU6()
        {
            PlayerHud hud = GetComponent<PlayerHud>();
            hud.ShowTooltips = false;
            _selection.Clear();
            hud.PressNewGame("normal");
            for (int f = 0; f < 4; f++) yield return null;
            yield return AdvanceDays(23);   // 默认种子：第 20、22 天各来一群来访者
            for (int f = 0; f < 3; f++) yield return null;
            Check("U6 shortcut bar shows Events / Visitors / Households", hud.ButtonRects.ContainsKey("top.events") && hud.ButtonRects.ContainsKey("top.visitors") && hud.ButtonRects.ContainsKey("top.households"), "");
            // 事件流
            hud.PressEvents();
            yield return new WaitForSecondsRealtime(0.3f);
            System.Collections.Generic.IList<FeedItem> items = hud.Feed.Items;
            bool arrived = false;
            foreach (FeedItem it in items) if (it.Kind == FeedKind.VisitorArrived && it.Attention) arrived = true;
            Check("U6 events drawer lists events, visitor arrivals highlighted", hud.OpenDrawer == PlayerHud.Drawer.Events && hud.ButtonRects.ContainsKey("event0") && items.Count > 0 && arrived, items.Count + " items");
            ScreenCapture.CaptureScreenshot(U4Shot("u6-events.png"));
            yield return new WaitForSecondsRealtime(0.4f);
            hud.PressEvents();
            // 来访者
            hud.PressVisitors();
            yield return new WaitForSecondsRealtime(0.3f);
            bool noAccept = true;
            foreach (string k in hud.ButtonRects.Keys) if (k.Contains("accept")) noAccept = false;
            System.Collections.Generic.IList<VisitorGroupRow> rows = hud.Visitors.Groups;
            Check("U6 visitors panel: reject / wait / host, no Accept button", hud.VisitorsOpen && rows.Count > 0 && hud.ButtonRects.ContainsKey("visitor0.reject") && hud.ButtonRects.ContainsKey("visitor0.defer") && hud.ButtonRects.ContainsKey("visitor0.host") && noAccept, rows.Count + " groups");
            ScreenCapture.CaptureScreenshot(U4Shot("u6-visitors.png"));
            yield return new WaitForSecondsRealtime(0.4f);
            int group = rows.Count > 0 ? rows[0].Group : 0;
            CommandResult rej = hud.PressVisitor(0, Colony.Core.External.VisitAction.Reject);
            bool pending = rej != null && rej.Submitted && hud.Management.VisitorDecisionPending(group);
            yield return AdvanceDays(1);
            int status = _host.Session.Simulation.Player.Get<Colony.Core.External.ExternalPlayerView>().GroupStatus(group);
            Check("U6 turn away: pending, then applied in Core", pending && status == Colony.Core.External.VisitStatus.Rejected, "group " + group + " status " + status);
            hud.PressVisitors();
            // 家户小传
            hud.PressHouseholds();
            yield return new WaitForSecondsRealtime(0.3f);
            int house0 = hud.HistoryHousehold;
            hud.PressHistoryStep(1);
            yield return null;
            Check("U6 household history opens and pages", hud.HistoryOpen && hud.ButtonRects.ContainsKey("history.next") && hud.HistoryHousehold == house0 % hud.Houses.HouseholdCount + 1, "household " + hud.HistoryHousehold);
            ScreenCapture.CaptureScreenshot(U4Shot("u6-history.png"));
            Check("U8 UI font comes from the visual config (OS font, nothing downloaded)", PlayerHud.UiFontName != "(default)", PlayerHud.UiFontName + " · CJK glyph " + (PlayerHud.UiFontHasCjk ? "yes" : "no"));
            // 010 阶段 4：测试在英文下跑；中文字符串表与名字用字都能用界面字体显示
            System.Collections.Generic.List<string> zh = new System.Collections.Generic.List<string>(Colony.Runtime.UiText.Zh.Values);
            zh.AddRange(Colony.Runtime.DisplayNames.Surnames); zh.AddRange(Colony.Runtime.DisplayNames.GivenChars);
            string missing = PlayerHud.MissingGlyphs(zh);
            Check("010 tests run in English; every Chinese UI string and name character has a glyph", Colony.Runtime.UiText.Language == Colony.Runtime.UiText.English && missing.Length == 0,
                "language " + Colony.Runtime.UiText.Language + ", zh entries " + Colony.Runtime.UiText.Zh.Count + ", missing glyphs '" + missing + "'");
            // 010 阶段 3：资源抽屉里的粮食流入 / 流出
            hud.Toggle(PlayerHud.Drawer.Resources);
            yield return new WaitForSecondsRealtime(0.3f);
            Check("010 resources drawer shows food in / out from the Player layer", hud.FoodFlow != null && !string.IsNullOrEmpty(hud.FoodFlowText) && (hud.FoodFlowText.StartsWith("Last ") || hud.FoodFlowText.StartsWith("Recording")), hud.FoodFlowText);
            ScreenCapture.CaptureScreenshot(U4Shot("i010-food-flow.png"));
            yield return new WaitForSecondsRealtime(0.4f);
            hud.Toggle(PlayerHud.Drawer.Resources);
            yield return new WaitForSecondsRealtime(0.4f);
            hud.PressHouseholds();
            // 009：教育设置
            hud.Toggle(PlayerHud.Drawer.Population);
            yield return new WaitForSecondsRealtime(0.3f);
            int level0 = hud.Management.EducationLevel;
            CommandResult er = hud.PressEducation(-1);
            bool eduPending = er != null && er.Submitted && hud.Management.EducationPending;
            yield return AdvanceDays(1);
            int applied = _host.Session.Simulation.Player.Get<Colony.Core.Education.EducationPlayerView>().Priority;
            Check("009 education: fewer protected jobs, pending then applied in Core", hud.ButtonRects.ContainsKey("edu.less") && hud.ButtonRects.ContainsKey("edu.more") && eduPending
                && hud.Management.EducationLevel == level0 - 1 && applied == hud.Management.EducationPriority, "level " + level0 + " -> " + hud.Management.EducationLevel + ", Core priority " + applied);
            ScreenCapture.CaptureScreenshot(U4Shot("u6-education.png"));
            yield return new WaitForSecondsRealtime(0.4f);
            hud.Toggle(PlayerHud.Drawer.Population);
            hud.ShowTooltips = true;
        }

        private string U4Shot(string name) { string d = Path.Combine(Path.GetDirectoryName(_logPath), "u4"); Directory.CreateDirectory(d); return Path.Combine(d, name); }

        /// <summary>推进 n 个游戏日（×5 运行直到跨过 n 个日边界，再暂停）。</summary>
        private IEnumerator AdvanceDays(int n)
        {
            int tpd = _host.Session.TicksPerDay;
            long target = (Tick / tpd + n) * tpd + 1;  // 下一天第一个 tick（每日结算）处理完
            _host.SetSpeed(SimSpeed.X5);
            float t0 = Time.realtimeSinceStartup;
            while (Tick < target && Time.realtimeSinceStartup - t0 < 30f) yield return null;
            _host.SetSpeed(SimSpeed.Paused);
            yield return null;
            yield return null;
        }

        private IEnumerator RunU4()
        {
            PlayerHud hud = GetComponent<PlayerHud>();
            hud.ShowTooltips = false;
            _host.SetSpeed(SimSpeed.Paused);
            _selection.Clear();
            yield return null;
            yield return null;
            ManagementController m = hud.Management;
            Colony.Core.Kernel.Simulation sim0 = _host.Session.Simulation;
            Colony.Core.Workforce.WorkforceOracleView wf = sim0.Oracle.Get<Colony.Core.Workforce.WorkforceOracleView>();
            int farming = Colony.Core.Workforce.Job.Farming, forestry = Colony.Core.Workforce.Job.Forestry, mining = Colony.Core.Workforce.Job.Mining;

            // 1. Workforce 面板：全部 Core 岗位，数字来自 Core
            if (hud.OpenDrawer != PlayerHud.Drawer.Work) hud.Toggle(PlayerHud.Drawer.Work);
            _camera.LookAt(_renderer.CellCenter(_renderer.World.CenterCell), 230f);
            yield return new WaitForSecondsRealtime(0.4f);
            bool rowsOk = hud.Settlement.Jobs.Count == Colony.Core.Workforce.Job.Count;
            foreach (JobRow j in hud.Settlement.Jobs) if (j.Assigned != wf.Filled(j.Job) || j.AppliedQuota != wf.Quota(j.Job)) rowsOk = false;
            Check("U4 workforce panel == Core", rowsOk && hud.ButtonRects.ContainsKey("job1.plus") && hud.ButtonRects.ContainsKey("job1.tier.Critical"), hud.ButtonRects.Count + " buttons");
            ScreenCapture.CaptureScreenshot(U4Shot("1-workforce-panel.png"));
            yield return new WaitForSecondsRealtime(0.4f);

            // 2. 目标人数 +1：先显示 Pending（Core 未变），推进一天后生效
            int before = wf.Quota(farming);
            CommandResult r1 = hud.PressTarget(farming, 1);
            yield return null;
            JobRow fr = hud.Settlement.JobRowOf(farming);
            Check("U4 target change shows pending, Core unchanged", r1.Submitted && fr.TargetPending && fr.Quota == before + 1 && wf.Quota(farming) == before
                && PlayerHud.WorkersText(fr).Contains("pending"), PlayerHud.WorkersText(fr) + " | " + r1.Message);
            yield return new WaitForSecondsRealtime(0.3f);
            ScreenCapture.CaptureScreenshot(U4Shot("2-target-pending.png"));
            yield return new WaitForSecondsRealtime(0.4f);
            for (int i = 0; i < 30; i++) hud.PressTarget(farming, 0); // 同一帧反复提交：没有变化的不会入队
            yield return AdvanceDays(1);
            Check("U4 target applied next game day, once", wf.Quota(farming) == before + 1 && !hud.Settlement.JobRowOf(farming).TargetPending
                && hud.FeedbackLog.Exists(x => x.StartsWith("Farming target updated: " + (before + 1))), "Core quota " + wf.Quota(farming));

            // 3. 优先级
            CommandResult r2 = hud.PressTier(forestry, PriorityTier.Critical);
            yield return null;
            bool pendingTier = hud.Settlement.JobRowOf(forestry).PriorityPending && m.AppliedTier(forestry) == PriorityTier.Normal;
            yield return AdvanceDays(1);
            Check("U4 priority Critical applied next day", pendingTier && m.AppliedTier(forestry) == PriorityTier.Critical
                && hud.FeedbackLog.Exists(x => x.StartsWith("Forestry priority updated: Critical")), r2.Message);
            ScreenCapture.CaptureScreenshot(U4Shot("3-priority.png"));
            yield return new WaitForSecondsRealtime(0.4f);

            // 4. 选中伐木营地并暂停：生产停止、工人释放、目标不变
            hud.LocateWorksite(forestry);
            yield return null;
            Check("U4 select lumber camp", hud.SelectedWorksiteJob() == forestry && _selection.Selected.StartsWith(WorldView.WorkplaceLabel(forestry)), _selection.Selected.Split('\n')[0]);
            int forestryTarget = wf.Quota(forestry);
            hud.PressPause(forestry, true);
            yield return AdvanceDays(1);
            Colony.Core.Workshop.WorkshopOracleView ws = _host.Session.Simulation.Oracle.Get<Colony.Core.Workshop.WorkshopOracleView>();
            int timberBatches = ws.BatchesDone(Colony.Core.Workshop.Craft.GatherTimber) + ws.BatchesDone(Colony.Core.Workshop.Craft.BurnFuel);
            yield return AdvanceDays(2);
            bool stopped = ws.BatchesDone(Colony.Core.Workshop.Craft.GatherTimber) + ws.BatchesDone(Colony.Core.Workshop.Craft.BurnFuel) == timberBatches;
            Check("U4 paused worksite: no production, workers released, target kept", wf.IsPaused(forestry) && wf.Filled(forestry) == 0 && stopped && wf.Quota(forestry) == forestryTarget
                && hud.Settlement.Workplace(forestry).Status == "Paused" && _selection.Selected.Contains("released while paused"),
                "filled " + wf.Filled(forestry) + ", target " + wf.Quota(forestry) + ", status " + hud.Settlement.Workplace(forestry).Status);
            hud.LocateWorksite(forestry);
            yield return new WaitForSecondsRealtime(0.4f);
            ScreenCapture.CaptureScreenshot(U4Shot("4-paused-worksite.png"));
            yield return new WaitForSecondsRealtime(0.4f);

            // 5. 恢复：不假装有人；没有空闲合格劳力就说明原因
            hud.PressPause(forestry, false);
            yield return AdvanceDays(1);
            JobRow fo = hud.Settlement.JobRowOf(forestry);
            bool explained = fo.Assigned >= fo.Quota || fo.FreeEligible > 0 || fo.Shortfall.Contains("No available qualified workers. Reduce another job's target to free workers.");
            Check("U4 resume: staffing explained honestly", !wf.IsPaused(forestry) && explained, "assigned " + fo.Assigned + "/" + fo.Quota + ", free " + fo.FreeEligible + " | " + fo.Shortfall);
            if (fo.Assigned < fo.Quota && fo.FreeEligible == 0)
            {
                hud.LocateWorksite(forestry);
                yield return new WaitForSecondsRealtime(0.4f);
                ScreenCapture.CaptureScreenshot(U4Shot("6-no-qualified-workers.png"));
                yield return new WaitForSecondsRealtime(0.4f);
            }
            // 降低农业目标释放劳力 → 伐木补人、重新生产
            hud.PressTarget(farming, -3);
            yield return AdvanceDays(4);
            int afterBatches = ws.BatchesDone(Colony.Core.Workshop.Craft.GatherTimber) + ws.BatchesDone(Colony.Core.Workshop.Craft.BurnFuel);
            Check("U4 freeing workers lets the resumed site refill and produce", wf.Filled(forestry) > 0 && afterBatches > timberBatches,
                "forestry " + wf.Filled(forestry) + ", batches " + timberBatches + " -> " + afterBatches + ", status " + hud.Settlement.Workplace(forestry).Status);
            hud.LocateWorksite(forestry);
            yield return new WaitForSecondsRealtime(0.4f);
            ScreenCapture.CaptureScreenshot(U4Shot("5-resumed-production.png"));
            yield return new WaitForSecondsRealtime(0.4f);

            // 6. 存读档：设置完整恢复
            hud.PressKey("F5");
            int savedFarm = wf.Quota(farming);
            PriorityTier savedTier = m.AppliedTier(forestry);
            ulong savedHash = Hash;
            hud.PressTarget(farming, 4);
            hud.PressTier(forestry, PriorityTier.Low);
            hud.PressPause(mining, true);
            yield return AdvanceDays(2);
            bool changed = wf.Quota(farming) != savedFarm && wf.IsPaused(mining);
            hud.PressKey("F9");
            yield return null;
            yield return null;
            yield return null;
            Colony.Core.Workforce.WorkforceOracleView wf2 = _host.Session.Simulation.Oracle.Get<Colony.Core.Workforce.WorkforceOracleView>();
            Check("U4 save/load restores management settings", changed && Hash == savedHash && wf2.Quota(farming) == savedFarm && hud.Management.AppliedTier(forestry) == savedTier
                && !wf2.IsPaused(mining) && hud.Settlement.JobRowOf(farming).AppliedQuota == savedFarm,
                "farming " + wf2.Quota(farming) + ", forestry " + hud.Management.AppliedTier(forestry) + ", mining paused " + wf2.IsPaused(mining));
            _selection.Clear();
            yield return new WaitForSecondsRealtime(0.5f);
            ScreenCapture.CaptureScreenshot(U4Shot("7-after-load.png"));
            yield return new WaitForSecondsRealtime(0.4f);

            // 7. ×10 下提交：只执行一次、不跳过
            int logBefore = _host.Session.Simulation.CommandLog.Count;
            hud.PressSpeedButton(SimSpeed.X10);
            hud.PressTarget(mining, 1);
            int target = hud.Management.Target(mining);
            float t0 = Time.realtimeSinceStartup;
            while (hud.Management.PendingCount > 0 && Time.realtimeSinceStartup - t0 < 5f) yield return null;
            hud.PressSpeedButton(SimSpeed.Paused);
            int quotaCommands = 0;
            var log = _host.Session.Simulation.CommandLog;
            for (int i = logBefore; i < log.Count; i++) if (log[i].TypeId == Colony.Core.Workforce.SetQuotaCommand.Id) quotaCommands++;
            Check("U4 command at x10 applied exactly once", quotaCommands == 1 && wf2.Quota(mining) == target, quotaCommands + " command(s), quota " + wf2.Quota(mining));

            GameSession direct = new GameSession(ContentLocator.Find(), GameSession.DebugSeed, _host.Session.PresetName);
            direct.Load(_host.Session.Save());
            Check("U4 UI did not change Core: save round-trips to the same StateHash", direct.StateHash() == Hash, Hash.ToString("X16"));
        }

        private IEnumerator RunU2()
        {
            ResidentRenderer residents = GetComponent<ResidentRenderer>();
            Colony.Core.Population.PopulationOracleView pop = _host.Session.Simulation.Oracle.Get<Colony.Core.Population.PopulationOracleView>();
            yield return null;
            Check("resident count == Core alive", residents.Count == pop.AliveCount && residents.View.Count == pop.AliveCount, residents.Count + " vs " + pop.AliveCount);

            // 推进到"在目的地"的时段（当天进度 420–620），然后暂停
            _host.SetSpeed(SimSpeed.X1);
            float t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 8f)
            {
                int f = _host.Session.DayFractionPermille;
                if (f >= 420 && f <= 620) break;
                yield return null;
            }
            _host.SetSpeed(SimSpeed.Paused);
            yield return null;
            yield return null;
            int working = 0, atWork = 0, sample = -1;
            foreach (ResidentViewModel r in residents.View.Residents)
            {
                if (r.Status != ResidentStatus.Working && r.Status != ResidentStatus.Idle) continue; // 有岗位的人都在工作点
                working++;
                Vector3 pos, dest;
                if (residents.TryGetPosition(r.ResidentId, out pos, out dest) && Vector3.Distance(pos, dest) < 1f) atWork++;
                if (sample < 0) sample = r.ResidentId;
            }
            Check("assigned residents are at their Core work places", working > 0 && atWork == working, atWork + "/" + working + " at day fraction " + _host.Session.DayFractionPermille);

            // 暂停：位置不动
            Vector3 p0, d0, p1, d1;
            residents.TryGetPosition(sample, out p0, out d0);
            yield return new WaitForSecondsRealtime(1f);
            residents.TryGetPosition(sample, out p1, out d1);
            Check("paused residents do not move", p0 == p1, "");

            // 聚落近景（居民在工作点）
            // 对准人最多的工作点
            System.Collections.Generic.Dictionary<int, int> crowd = new System.Collections.Generic.Dictionary<int, int>();
            int busiest = -1;
            foreach (ResidentViewModel r in residents.View.Residents)
            {
                if (r.DestinationCell == r.HomeCell) continue;
                int c; crowd.TryGetValue(r.DestinationCell, out c); crowd[r.DestinationCell] = c + 1;
                if (busiest < 0 || crowd[r.DestinationCell] > crowd[busiest]) busiest = r.DestinationCell;
            }
            Vector3 focus = Vector3.zero; int n = 0;
            foreach (ResidentViewModel r in residents.View.Residents)
            {
                Vector3 rp, rd;
                if (r.DestinationCell == busiest && residents.TryGetPosition(r.ResidentId, out rp, out rd)) { focus += rp; n++; }
            }
            _log.Append("      busiest work place: cell ").Append(busiest).Append(" with ").Append(n).Append(" residents\n");
            _camera.LookAt(n > 0 ? focus / n : _renderer.CellCenter(_renderer.World.CenterCell), 25f);
            yield return new WaitForSecondsRealtime(0.5f);
            ScreenCapture.CaptureScreenshot(Path.ChangeExtension(_logPath, null) + "-residents.png");
            yield return new WaitForSecondsRealtime(0.5f);

            // 点选居民：HUD 信息与 Core 一致
            Vector3 sp, sd;
            residents.TryGetPosition(sample, out sp, out sd);
            yield return SelectWorldPoint(sp + new Vector3(0, 0.9f, 0), 12f);
            int coreJob = pop.JobOf(sample);
            Check("select resident", _selection.SelectedResident == sample && _selection.Selected.StartsWith("Resident #" + sample)
                && _selection.Selected.Contains("Job: " + WorldView.JobLabel(coreJob)) && _selection.Selected.Contains("Household: " + pop.HouseholdOf(sample)), _selection.Selected);
            yield return new WaitForSecondsRealtime(0.3f);
            ScreenCapture.CaptureScreenshot(Path.ChangeExtension(_logPath, null) + "-selected.png");
            // 010 阶段 2：选中居民面板显示名字（显示标签，由种子与编号决定）
            Check("010 selected resident shows the display name", _selection.Selected.StartsWith("Resident #" + sample + " · " + Colony.Runtime.DisplayNames.Name(_host.Session.Seed, sample)), _selection.Selected.Split('\n')[0]);
            yield return new WaitForSecondsRealtime(0.5f);

            // 生命周期：直接推进一年，出生与死亡同步到画面
            int before = residents.Count;
            System.Collections.Generic.HashSet<int> ids = new System.Collections.Generic.HashSet<int>();
            foreach (ResidentViewModel r in residents.View.Residents) ids.Add(r.ResidentId);
            _host.Session.StepDays(360);
            yield return null;
            yield return null;
            int births = 0, deaths = 0;
            System.Collections.Generic.HashSet<int> now = new System.Collections.Generic.HashSet<int>();
            foreach (ResidentViewModel r in residents.View.Residents) { now.Add(r.ResidentId); if (!ids.Contains(r.ResidentId)) births++; }
            foreach (int id in ids) if (!now.Contains(id)) deaths++;
            bool allAlive = true;
            foreach (int id in now) if (!pop.IsAlive(id)) allAlive = false;
            Check("births and deaths follow Core", residents.Count == pop.AliveCount && allAlive,
                "before " + before + ", after " + residents.Count + " (births " + births + ", deaths " + deaths + "), Core alive " + pop.AliveCount);
            _log.Append("      resident digest ").Append(residents.View.Digest().ToString("X16")).Append(" at tick ").Append(Tick).Append('\n');
        }

        private IEnumerator RunU3()
        {
            PlayerHud hud = GetComponent<PlayerHud>();
            Colony.Core.Kernel.Simulation sim = _host.Session.Simulation;
            Colony.Core.Population.PopulationOracleView pop = sim.Oracle.Get<Colony.Core.Population.PopulationOracleView>();
            Colony.Core.Storage.StorageOracleView st = sim.Oracle.Get<Colony.Core.Storage.StorageOracleView>();
            _selection.Clear();
            hud.ShowTooltips = false; // 截图时不留系统鼠标停留处的悬停提示
            _host.SetSpeed(SimSpeed.Paused);
            yield return null;
            yield return null;
            yield return null;

            // 主 HUD：屏幕上显示的文字 = Core
            Colony.Core.Kernel.GameTime t = sim.Time;
            Check("HUD date from Core calendar", hud.DateText == "Year " + t.Year + "  ·  Day " + t.DayOfYear + "  ·  " + t.Season, hud.DateText);
            Check("HUD population == Core alive", hud.PopulationText == "Population " + pop.AliveCount, hud.PopulationText);
            bool resOk = true; string resDetail = "";
            foreach (string name in new[] { "food", "fuel", "timber" })
            {
                int k = Colony.IO.UiParams.ResourceKindOf(name);
                string text;
                hud.ResourceTexts.TryGetValue(name, out text);
                resDetail += text + "; ";
                if (text != name + "  " + st.Stock(k) / 1000) resOk = false;
            }
            Check("HUD food / fuel / timber == Core stock", resOk, resDetail);
            Check("HUD shows speed and pause", hud.SpeedText == "Paused" && _host.Session.Speed == SimSpeed.Paused, hud.SpeedText);
            Check("debug layer hidden by default", !hud.DebugVisible, "");

            // 主 HUD 截图（打开人口面板）
            hud.Toggle(PlayerHud.Drawer.Population);
            _camera.LookAt(_renderer.CellCenter(_renderer.World.CenterCell), 230f);
            yield return new WaitForSecondsRealtime(0.6f);
            ScreenCapture.CaptureScreenshot(Path.ChangeExtension(_logPath, null) + "-hud.png");
            yield return new WaitForSecondsRealtime(0.5f);
            Check("population panel == Core", hud.Settlement.Population.Total == pop.AliveCount
                && hud.Settlement.Population.Children + hud.Settlement.Population.Adults + hud.Settlement.Population.Elders == pop.AliveCount,
                "children " + hud.Settlement.Population.Children + ", adults " + hud.Settlement.Population.Adults + ", elders " + hud.Settlement.Population.Elders
                + ", working " + hud.Settlement.Population.Working + ", idle " + hud.Settlement.Population.Idle);

            // F3：调试层开关不改变 StateHash
            ulong before = Hash;
            hud.PressKey("F3");
            yield return null;
            DebugHud debug = GetComponent<DebugHud>();
            Check("F3 shows debug (tick, StateHash)", hud.DebugVisible && debug.Text.Contains("StateHash " + Hash.ToString("X16")), "");
            hud.PressKey("F3");
            yield return null;
            Check("F3 hides debug, StateHash unchanged", !hud.DebugVisible && Hash == before, "");

            // 速度：按钮与键盘走同一个会话时钟
            SimSpeed[] speeds = { SimSpeed.X1, SimSpeed.X2, SimSpeed.X5, SimSpeed.X10 };
            string[] keys = { "Alpha1", "Alpha2", "Alpha5", "Alpha4" };
            bool speedOk = true;
            for (int i = 0; i < speeds.Length; i++)
            {
                hud.PressSpeedButton(speeds[i]);
                SimSpeed byButton = _host.Session.Speed;
                hud.PressKey("Alpha0");
                hud.PressKey(keys[i]);
                if (byButton != speeds[i] || _host.Session.Speed != speeds[i]) speedOk = false;
            }
            Check("speed buttons == keyboard (x1 x2 x5 x10)", speedOk, "");
            hud.PressSpeedButton(SimSpeed.Paused);      // ⏸ 按钮
            SimSpeed afterButton = _host.Session.Speed;
            long tp = Tick; ulong hp = Hash;
            yield return new WaitForSecondsRealtime(1f);
            bool held = Tick == tp && Hash == hp;
            hud.PressKey("Space");                        // 键盘恢复
            SimSpeed resumed = _host.Session.Speed;
            hud.PressKey("Space");                        // 键盘暂停
            SimSpeed afterKey = _host.Session.Speed;
            hud.PressSpeedButton(SimSpeed.Paused);      // 按钮恢复
            SimSpeed resumedByButton = _host.Session.Speed;
            hud.PressKey("Alpha0");
            Check("pause button == Space", afterButton == SimSpeed.Paused && held && resumed == SimSpeed.X10 && afterKey == SimSpeed.Paused && resumedByButton == SimSpeed.X10,
                "button -> " + afterButton + ", Space -> " + resumed + ", Space -> " + afterKey + ", button -> " + resumedByButton);

            // 跑几天，让每日变化与工作状态有数据
            _host.SetSpeed(SimSpeed.X10);
            yield return new WaitForSecondsRealtime(1.5f);
            _host.SetSpeed(SimSpeed.Paused);
            yield return null;
            yield return null;
            hud.Toggle(PlayerHud.Drawer.Population);

            // 点选：居民、房屋、工坊、农田、仓库
            ResidentRenderer residents = GetComponent<ResidentRenderer>();
            int rid = residents.View.Residents[0].ResidentId;
            foreach (ResidentViewModel r in residents.View.Residents)
                if (r.Status == ResidentStatus.Working || r.Status == ResidentStatus.Idle) { rid = r.ResidentId; break; } // 选一个有岗位的人
            Vector3 rp, rd;
            residents.TryGetPosition(rid, out rp, out rd);
            yield return SelectWorldPoint(rp + new Vector3(0, 0.9f, 0), 14f);
            Check("U3 select resident", _selection.SelectedResident == rid && _selection.Selected.Contains("Household: " + pop.HouseholdOf(rid)), _selection.Selected);
            // 015 新增：「拉近」视角下点房屋中心必须选中房屋（居民优先点选不能抢走房屋）；道路不从建筑底下穿过
            for (int h = 1; h <= 6; h++)
            {
                if (GameObject.Find("House (household " + h + ")") == null) continue;
                yield return SelectWorldPoint(ObjectCenter("House (household " + h + ")"), _renderer.NearViewHeight());
                if (!_selection.Selected.StartsWith("House\nHousehold " + h)) { Check("015 near view: clicking a house center selects the house", false, "household " + h + ": " + _selection.Selected); break; }
                if (h == 6) Check("015 near view: clicking a house center selects the house", true, "households 1-6");
            }
            int roadOverlaps;
            string roadReport = _renderer.RoadUnderBuildingReport(out roadOverlaps);
            Check("015 roads do not pass under buildings", roadOverlaps == 0, roadReport);
            yield return new WaitForSecondsRealtime(0.4f);
            ScreenCapture.CaptureScreenshot(Path.ChangeExtension(_logPath, null) + "-hud-resident.png");
            yield return new WaitForSecondsRealtime(0.4f);

            int members = 0;
            for (int id = 1; id <= pop.PersonCount; id++) if (pop.HouseholdOf(id) == 1 && pop.IsAlive(id)) members++;
            yield return SelectWorldPoint(ObjectCenter("House (household 1)"), 70f);
            Check("U3 select house (residents)", _selection.Selected.StartsWith("House\nHousehold 1\nResidents: " + members + " "), _selection.Selected);

            int craft = Colony.Core.Workforce.Job.Crafting;
            int assigned = 0;
            for (int id = 1; id <= pop.PersonCount; id++) if (pop.HouseholdOf(id) != 0 && pop.IsAlive(id) && pop.JobOf(id) == craft) assigned++;
            yield return SelectWorldPoint(ObjectCenter(WorldView.WorkplaceLabel(craft)), 70f);
            Check("U3 select workshop (workers, active, recipes)", _selection.Selected.Contains("Workers assigned: " + assigned + "\n") && _selection.Selected.Contains("Active: ")
                && _selection.Selected.Contains("Recipes: "), _selection.Selected);

            yield return SelectWorldPoint(ObjectCenter(WorldView.FieldLabel(0)), 120f);
            Check("U3 select farm (state, owner = settlement)", _selection.Selected.StartsWith("Farm field 1\nOwner: settlement\nField state: "), _selection.Selected);

            WorldObject store = null;
            foreach (WorldObject o in _renderer.World.Objects) if (o.Kind == WorldObjectKind.Storage) { store = o; break; }
            yield return SelectWorldPoint(ObjectCenter(store.Label), 70f);
            string storeText = _selection.Selected;
            Check("U3 select storage (capacity, stock)", storeText.StartsWith("Storage (container " + store.Id + ")\nCapacity: " + st.ContainerCapacity(store.Id) / 1000 + "\n")
                && (st.ContainerStock(store.Id, 0) <= 0 || storeText.Contains("\n  food  " + st.ContainerStock(store.Id, 0) / 1000)), storeText);
            hud.Toggle(PlayerHud.Drawer.Resources);
            yield return new WaitForSecondsRealtime(0.4f);
            ScreenCapture.CaptureScreenshot(Path.ChangeExtension(_logPath, null) + "-hud-storage.png");
            yield return new WaitForSecondsRealtime(0.4f);
            hud.Toggle(PlayerHud.Drawer.Resources);

            // 警告：默认阈值下按 Core 数据判断；再用很高的 UI 阈值（只改表现层参数）让 Food is running low 出现
            System.Collections.Generic.List<string> normal = new System.Collections.Generic.List<string>(hud.ShownWarnings);
            _log.Append("      warnings at default thresholds: ").Append(normal.Count == 0 ? "none" : string.Join(", ", normal.ToArray())).Append('\n');
            ulong beforeWarn = Hash;
            Colony.IO.UiParams strict = Colony.IO.UiParamFile.Parse("{\"hud\":{\"primary_resources\":[\"food\",\"fuel\",\"timber\"]},\"warning\":{\"food_low_days\":100000,\"fuel_low_days\":15,\"population_window_days\":60,\"idle_info_permille\":300}}");
            hud.OverrideUi(strict);
            _selection.Clear();
            yield return null;
            yield return null;
            yield return null;
            bool shown = hud.ShownWarnings.Contains("food_low");
            string detail = "";
            foreach (SettlementWarning wv in hud.Settlement.Warnings) if (wv.Code == "food_low") detail = wv.Title + " / " + wv.Detail;
            Check("warning shown when threshold met (food_low)", shown && detail.Contains("Current stock: " + st.Stock(0) / 1000), detail);
            _camera.LookAt(_renderer.CellCenter(_renderer.World.CenterCell), 230f);
            yield return new WaitForSecondsRealtime(0.5f);
            ScreenCapture.CaptureScreenshot(Path.ChangeExtension(_logPath, null) + "-hud-warning.png");
            yield return new WaitForSecondsRealtime(0.4f);
            Check("warnings do not change StateHash", Hash == beforeWarn, "");
            hud.OverrideUi(SettlementView.LoadUiParams(_host.Session.ContentDirectory));
            yield return null;
            yield return null;
            Check("no food_low at default threshold when stock is ample", !hud.ShownWarnings.Contains("food_low") || normal.Contains("food_low"), string.Join(", ", hud.ShownWarnings.ToArray()));

            GameSession direct = new GameSession(ContentLocator.Find(), GameSession.DebugSeed, _host.Session.PresetName);
            direct.StepTicks((int)Tick);
            Check("UI did not change Core (StateHash == direct stepping)", direct.StateHash() == Hash, "tick " + Tick + "  " + Hash.ToString("X16"));
        }

        // ---------- C2 建造 ----------

        private GameSession _c2Mirror;

        /// <summary>同一条命令同时发给游戏会话与对照会话（对照会话不经过任何 UI，用来证明 UI 不改 Core）。</summary>
        private void C2Do(Colony.Core.Kernel.ICommand mirrorCommand)
        {
            _c2Mirror.Simulation.Enqueue(mirrorCommand);
        }

        private void C2Step(int days)
        {
            _host.Session.StepDays(days);
            _c2Mirror.StepDays(days);
        }

        private IEnumerator RunC2()
        {
            PlayerHud hud = GetComponent<PlayerHud>();
            ConstructionController build = GetComponent<ConstructionController>();
            hud.PressNewGame("normal");
            for (int f = 0; f < 4; f++) yield return null;
            _c2Mirror = new GameSession(ContentLocator.Find(), GameSession.DebugSeed, "normal");
            ConstructionView view = build.View;
            Check("C2 build controller attached to the new game", build != null && view != null && ReferenceEquals(view.Session, _host.Session), "");
            if (build == null || view == null) yield break;
            Colony.Core.Construction.ConstructionPlayerView cp = view.Player;
            int hutDef = 0, shedDef = 5;
            Check("C2 building list (13 buildings + road tool)", view.BuildableDefs().Count == 13 && cp.DefCount == ConstructionView.DefKeys.Length,
                view.BuildableDefs().Count + " buildings, " + cp.DefCount + " definitions");
            Check("C2 grid: 4 x 4 build lots per Core cell", cp.LotsWide == _renderer.World.Width * 4 && cp.LotsHigh == _renderer.World.Height * 4, cp.LotsWide + " x " + cp.LotsHigh);

            // 预览：水上红色（OverWater），中心附近能找到绿色 / 黄色
            build.SelectBuilding(hutDef);
            int water = FindCell(c => _renderer.World.IsWater(c) && _renderer.World.TerrainClassAt(c) == Colony.Core.World.TerrainClass.River);
            int wx = _renderer.World.CellX(water) * 4 + 2, wy = _renderer.World.CellY(water) * 4 + 2, bx, by;
            Colony.Core.Construction.PlacementResult wet = build.PreviewBuildingAtLot(hutDef, wx, wy, 0, out bx, out by);
            Check("C2 preview over water is red with reason OverWater", wet.Status == Colony.Core.Construction.PlacementStatus.Invalid
                && (wet.Reasons & Colony.Core.Construction.PlacementReason.OverWater) != 0, ConstructionView.ReasonText(wet.Reasons));
            int fieldCell = FindCell(c => { foreach (WorldObject o in _renderer.World.Objects) if (o.Kind == WorldObjectKind.Field && o.Cell == c) return true; return false; });
            Colony.Core.Construction.PlacementResult onField = build.PreviewBuildingAtLot(hutDef, _renderer.World.CellX(fieldCell) * 4 + 2, _renderer.World.CellY(fieldCell) * 4 + 2, 0, out bx, out by);
            Check("C2 preview on a farm field is red (OnActiveField)", (onField.Reasons & Colony.Core.Construction.PlacementReason.OnActiveField) != 0, ConstructionView.ReasonText(onField.Reasons));
            int sx = -1, sy = -1;
            int cx = _renderer.World.CellX(_renderer.World.CenterCell) * 4 + 2, cy = _renderer.World.CellY(_renderer.World.CenterCell) * 4 + 2;
            for (int r = 4; r < 60 && sx < 0; r++)
                for (int dy = -r; dy <= r && sx < 0; dy++)
                    for (int dx = -r; dx <= r && sx < 0; dx++)
                    {
                        if (Math.Abs(dx) + Math.Abs(dy) != r) continue;
                        Colony.Core.Construction.PlacementResult pr = build.PreviewBuildingAtLot(shedDef, cx + dx, cy + dy, 0, out bx, out by);
                        if (pr.Status == Colony.Core.Construction.PlacementStatus.Valid) { sx = bx; sy = by; }
                    }
            Check("C2 a green (valid) site exists near the village", sx >= 0, sx + "," + sy);
            if (sx < 0) yield break;
            _camera.LookAt(new Vector3((sx + 1) * _renderer.CellSize / 4f, 0f, (sy + 1.5f) * _renderer.CellSize / 4f), 70f);
            build.SelectBuilding(shedDef);
            yield return null;
            yield return null;
            ScreenCapture.CaptureScreenshot(Path.ChangeExtension(_logPath, null) + "-c2-preview.png");
            yield return new WaitForSecondsRealtime(0.4f);

            // 腾出人手（施工岗位只从空闲的人里补，优先级不抢人），放柴棚（与点击确认相同的命令）
            Colony.Core.Kernel.ICommand q1 = new Colony.Core.Workforce.SetQuotaCommand(Colony.Core.Workforce.Job.Textile, 0);
            Colony.Core.Kernel.ICommand q2 = new Colony.Core.Workforce.SetQuotaCommand(Colony.Core.Workforce.Job.Crafting, 0);
            _host.Session.Simulation.Enqueue(q1); C2Do(new Colony.Core.Workforce.SetQuotaCommand(Colony.Core.Workforce.Job.Textile, 0));
            _host.Session.Simulation.Enqueue(q2); C2Do(new Colony.Core.Workforce.SetQuotaCommand(Colony.Core.Workforce.Job.Crafting, 0));
            view.PlaceBuilding(shedDef, sx, sy, 0); C2Do(new Colony.Core.Construction.PlaceBuildingCommand(shedDef, sx, sy, 0));
            // 一段路：柴棚附近找一段合法的 6 格横路（与玩家拖动修路相同的检查）
            int rx = sx, ry = sy + 4;
            Colony.Core.Construction.PlacementResult road = cp.CheckRoad(rx, ry, rx + 5, ry);
            for (int dy = 3; dy <= 16 && !road.IsValid; dy++)
                for (int dx = -8; dx <= 8 && !road.IsValid; dx++)
                {
                    rx = sx + dx; ry = sy + dy;
                    road = cp.CheckRoad(rx, ry, rx + 5, ry);
                }
            if (road.IsValid) { view.PlaceRoad(rx, ry, rx + 5, ry); C2Do(new Colony.Core.Construction.PlaceRoadCommand(rx, ry, rx + 5, ry)); }
            // 一座桥：找一行从陆地穿过河道到对岸
            int b0x = -1, b0y = -1, b1x = -1;
            for (int y = 8; y < cp.LotsHigh - 8 && b0x < 0; y++)
                for (int x = 4; x < cp.LotsWide - 12 && b0x < 0; x++)
                {
                    if (IsRiverLot(x, y) || !IsRiverLot(x + 1, y)) continue;
                    int e = x + 1;
                    while (e < cp.LotsWide - 4 && IsRiverLot(e, y)) e++;
                    if (cp.CheckRoad(x, y, e, y).IsValid) { b0x = x; b0y = y; b1x = e; }
                }
            if (b0x >= 0) { view.PlaceRoad(b0x, b0y, b1x, b0y); C2Do(new Colony.Core.Construction.PlaceRoadCommand(b0x, b0y, b1x, b0y)); }
            C2Step(1);
            build.StopPlacing();
            yield return null;
            yield return null;
            int bridges = 0;
            for (int s = 1; s <= cp.SiteCount; s++) if (cp.SiteDef(s) == cp.BridgeDef) bridges++;
            Check("C2 placed: site registered in Core and drawn", cp.SiteCount >= 1 && cp.SiteDef(1) == shedDef && build.ShownSites >= 1,
                cp.SiteCount + " sites, " + build.ShownSites + " drawn, state " + ConstructionView.StateName(cp.SiteState(1)));
            Check("C2 road and bridge placed as grid entities", road.IsValid && b0x >= 0 && bridges == b1x - b0x - 1 && cp.RoadShapeAt(b0x + 1, b0y) == Colony.Core.Construction.RoadShape.Bridge,
                "road " + (road.IsValid ? "ok" : ConstructionView.ReasonText(road.Reasons)) + ", bridge lots " + bridges);

            // 施工：送料 → 施工 → 完工（真实时间）
            HashSet<int> seen = new HashSet<int>();
            int days = 0;
            while (cp.SiteState(1) != Colony.Core.Construction.ConstructionState.Complete && days < 120)
            {
                C2Step(1);
                days++;
                seen.Add(cp.SiteState(1));
                if (days == 3)
                {
                    yield return null;
                    yield return null;
                    _log.Append("      C2 site after 3 days: ").Append(view.DescribeSite(1)).Append('\n');
                    ScreenCapture.CaptureScreenshot(Path.ChangeExtension(_logPath, null) + "-c2-site.png");
                    yield return new WaitForSecondsRealtime(0.4f);
                }
            }
            yield return null;
            yield return null;
            Check("C2 builders deliver materials and build to completion", cp.SiteState(1) == Colony.Core.Construction.ConstructionState.Complete
                && seen.Contains(Colony.Core.Construction.ConstructionState.UnderConstruction) && cp.Completed >= 1,
                "complete after " + days + " days; " + view.BuildersText());
            ScreenCapture.CaptureScreenshot(Path.ChangeExtension(_logPath, null) + "-c2-complete.png");
            yield return new WaitForSecondsRealtime(0.4f);

            // A1：生产资产（柴棚 Prefab 在占地内、着地；道路按 Core 形状选模型；旋转表自洽）
            yield return null;
            GameObject shedObj = build.SiteObject(1);
            Bounds sb = new Bounds(); bool anyR = false; string prefabName = "-";
            if (shedObj != null)
                foreach (Renderer rr in shedObj.GetComponentsInChildren<Renderer>()) { if (!anyR) { sb = rr.bounds; anyR = true; prefabName = rr.transform.parent.name; } else sb.Encapsulate(rr.bounds); }
            int fw, fh;
            Colony.Core.Construction.ConstructionModel.Footprint(cp.Parameters, shedDef, cp.SiteRotation(1), out fw, out fh);
            float lotM = _renderer.CellSize / 4f;
            Rect fpRect = new Rect(cp.SiteX(1) * lotM, cp.SiteY(1) * lotM, fw * lotM, fh * lotM);
            bool inside = anyR && sb.min.x >= fpRect.xMin - 0.01f && sb.max.x <= fpRect.xMax + 0.01f && sb.min.z >= fpRect.yMin - 0.01f && sb.max.z <= fpRect.yMax + 0.01f;
            Check("A1 completed woodshed uses the production prefab, inside its footprint and on the ground",
                ProductionCatalog.Instance != null && prefabName.Contains("BLD_Woodshed_T1_2x3") && inside && Mathf.Abs(sb.min.y) < 0.12f && Mathf.Abs(lotM - 3.5f) < 1e-4f,
                prefabName + " bounds x " + sb.min.x.ToString("0.00") + ".." + sb.max.x.ToString("0.00") + " z " + sb.min.z.ToString("0.00") + ".." + sb.max.z.ToString("0.00") + " minY " + sb.min.y.ToString("0.00") + "  footprint " + fpRect);
            bool tableOk = true;
            for (int m = 0; m < 16; m++)
            {
                int canon, steps;
                ConstructionController.RoadPrefabFor(m, out canon, out steps);
                int back = canon;
                for (int k = 0; k < steps; k++) back = ConstructionController.RotateMask(back);
                if (back != m) tableOk = false;
            }
            int roadsDone = 0, roadsRight = 0;
            for (int s = 1; s <= cp.SiteCount; s++)
            {
                if (cp.SiteDef(s) != cp.RoadDef || cp.SiteState(s) != Colony.Core.Construction.ConstructionState.Complete) continue;
                roadsDone++;
                GameObject ro = build.SiteObject(s);
                int shape = cp.RoadShapeAt(cp.SiteX(s), cp.SiteY(s));
                string want = shape == Colony.Core.Construction.RoadShape.DeadEnd ? "RD_Dirt_End" : shape == Colony.Core.Construction.RoadShape.Straight ? "RD_Dirt_Straight"
                    : shape == Colony.Core.Construction.RoadShape.Corner ? "RD_Dirt_Corner" : shape == Colony.Core.Construction.RoadShape.TJunction ? "RD_Dirt_T"
                    : shape == Colony.Core.Construction.RoadShape.Cross ? "RD_Dirt_Cross" : "RD_Dirt_Single";
                if (ro != null && ro.GetComponentInChildren<MeshRenderer>() != null && ro.GetComponentInChildren<MeshRenderer>().transform.parent.name.Contains(want)) roadsRight++;
            }
            Check("A1 road tiles follow Core road shapes (16-mask rotation table consistent)", tableOk && roadsRight == roadsDone, roadsRight + "/" + roadsDone + " completed road lots, table " + (tableOk ? "ok" : "BAD"));

            // 存读档：建造状态完整保留
            ulong before = Hash;
            GameSession loaded = new GameSession(ContentLocator.Find(), GameSession.DebugSeed, "normal");
            loaded.Load(_host.Session.Save());
            Colony.Core.Construction.ConstructionPlayerView lp = loaded.Simulation.Player.Get<Colony.Core.Construction.ConstructionPlayerView>();
            bool same = lp.SiteCount == cp.SiteCount;
            for (int s = 1; same && s <= cp.SiteCount; s++)
                same = lp.SiteState(s) == cp.SiteState(s) && lp.SiteProgressPermille(s) == cp.SiteProgressPermille(s) && lp.SiteX(s) == cp.SiteX(s) && lp.SiteY(s) == cp.SiteY(s);
            Check("C2 save/load keeps all construction state", loaded.StateHash() == before && same, cp.SiteCount + " sites  StateHash " + before.ToString("X16"));
            _log.Append("      C2 StateHash ").Append(before.ToString("X16")).Append(" at tick ").Append(Tick).Append('\n');
            Check("C2 UI did not change Core (same commands, direct stepping)", _c2Mirror.StateHash() == Hash, "tick " + Tick + "  " + Hash.ToString("X16"));

            // C2.2A：住宅容量（开局住宅 = 家户住所；只有建成的住宅才加容量；说明文字来自 Core 的住宅视图）
            Colony.Core.Construction.HousingPlayerView hv = view.Housing;
            hv.Refresh();
            int households = _host.Session.Simulation.Player.Get<Colony.Core.Spatial.SpatialPlayerView>() == null ? 0 : hv.HouseCount - hv.BuiltHouses;
            Check("C2.2A housing: one starting home per household, built non-houses add no capacity", hv.BuiltHouses == 0 && hv.TotalCapacity == households * 6 && view.HousingText().Contains("capacity " + hv.TotalCapacity),
                view.HousingText());
            string houseText = hud.Settlement.DescribeHouse(1);
            Check("C2.2A house description shows capacity and residents", houseText.Contains("\nHousing: capacity 6 · ") && houseText.StartsWith("House\nHousehold 1\nResidents: "),
                houseText.Substring(houseText.LastIndexOf('\n') + 1));

            // C2.1：建造面板与提示框不重叠（正常窗口与窄窗口），同时显示时截图
            yield return C2LayoutCheck(hud, build, "1920x1080", "-c2-panel-toasts.png");
            Screen.SetResolution(1024, 700, FullScreenMode.Windowed);
            for (int f = 0; f < 10; f++) yield return null;
            yield return C2LayoutCheck(hud, build, Screen.width + "x" + Screen.height, "-c2-panel-toasts-narrow.png");
            Screen.SetResolution(1920, 1080, FullScreenMode.Windowed);
            for (int f = 0; f < 10; f++) yield return null;
        }

        private IEnumerator C2LayoutCheck(PlayerHud hud, ConstructionController build, string label, string shot)
        {
            if (!build.IsOpen) build.SelectBuilding(0);
            build.StopPlacing();
            hud.PressKey("F5");   // 产生一条提示（快速存档不改模拟）
            hud.PressKey("F5");
            yield return null;
            yield return null;
            yield return null;
            Rect panel = ConstructionController.PanelRect;
            bool overlap = false;
            foreach (Rect t in hud.FeedbackRects) if (t.Overlaps(panel)) overlap = true;
            Check("C2.1 build panel and notices do not overlap (" + label + ")", hud.FeedbackRects.Count > 0 && panel.width > 0 && !overlap,
                hud.FeedbackRects.Count + " notices, panel " + panel.xMin.ToString("0") + "-" + panel.xMax.ToString("0") + " x " + panel.yMin.ToString("0") + "-" + panel.yMax.ToString("0"));
            ScreenCapture.CaptureScreenshot(Path.ChangeExtension(_logPath, null) + shot);
            yield return new WaitForSecondsRealtime(0.5f);
        }

        private bool IsRiverLot(int lx, int ly)
        {
            int c = (ly / 4) * _renderer.World.Width + lx / 4;
            return c >= 0 && c < _renderer.World.CellCount && _renderer.World.TerrainClassAt(c) == Colony.Core.World.TerrainClass.River;
        }

        private bool Occupied(int cell)
        {
            foreach (WorldObject o in _renderer.World.Objects) if (o.Cell == cell) return true;
            foreach (int[] road in _renderer.World.Roads) foreach (int c in road) if (c == cell) return true;
            return false;
        }

    }
}
