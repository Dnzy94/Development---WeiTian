using System.Collections.Generic;
using Colony.IO;
using Colony.Runtime;
using UnityEngine;

namespace Weitian.Unity
{
    /// <summary>
    /// U3 玩家界面（IMGUI，占位视觉，信息优先）。只读：Core → SettlementView / ResidentView（每个 tick 刷新一次）→ 这里每帧只画视图模型。
    /// - 顶栏：日期（Core 日历：年、日、季节）、人口（点开人口面板）、主资源（ui.json 指定，名称来自 Core）与上一日真实变化、速度按钮与暂停状态；
    /// - 警告卡片：SettlementView 按 ui.json 阈值给出的 Info / Warning / Critical；
    /// - 左侧抽屉（三选一）：Resources（全部 Core 资源）、Population（年龄段、状态、Idle 名单）、Work（岗位人数、生产点是否真实开工）；
    /// - 右侧：选中对象说明（SelectionController）。
    /// 时间控制：按钮与键盘都经 TimeControls → RuntimeHost → GameSession，没有第二套计时。F3 切换调试层（DebugHud）。
    /// 玩家在 U3 只能查看、选择、暂停、调速，没有任何管理操作。
    /// </summary>
    public sealed class PlayerHud : MonoBehaviour
    {
        public enum Drawer { None, Resources, Population, Work, Events }

        private const float TopBarHeight = 56f;   // 014：44 → 56（分组小标题与图标）
        private const float DrawerWidth = 270f;
        private const float SelectionWidth = 320f;

        private RuntimeHost _host;
        private ResidentRenderer _residentRenderer;
        private SelectionController _selection;
        private SettlementView _settlement;
        private UiParams _ui;
        private Drawer _drawer = Drawer.None;
        private bool _debugVisible;
        private string _toast = "";
        private float _toastUntil;
        private Vector2 _drawerScroll;
        private readonly List<Rect> _uiRects = new List<Rect>();
        private readonly List<Rect> _drawnRects = new List<Rect>();

        // 自检读取的"屏幕上实际显示的文字"
        public string DateText { get; private set; }
        public string PopulationText { get; private set; }
        public string SpeedText { get; private set; }
        public readonly Dictionary<string, string> ResourceTexts = new Dictionary<string, string>();
        public readonly List<string> ShownWarnings = new List<string>();

        public SettlementView Settlement { get { return _settlement; } }
        public ManagementController Management { get { return _management; } }
        public bool DebugVisible { get { return _debugVisible; } }
        public Drawer OpenDrawer { get { return _drawer; } }

        // ---------- U4 管理 ----------
        private ManagementController _management;
        private GameSession _managementSession;
        private readonly List<string> _feedback = new List<string>();
        private readonly List<float> _feedbackUntil = new List<float>();
        /// <summary>屏幕上显示过的反馈（自检读取）。</summary>
        public readonly List<string> FeedbackLog = new List<string>();
        /// <summary>上一次 Repaint 时各个可点按钮在屏幕上的位置（像素，左上为原点）。只为测试工具定位真实点击；不影响游戏。</summary>
        public readonly Dictionary<string, Rect> ButtonRects = new Dictionary<string, Rect>();
        private readonly Dictionary<string, Rect> _buttonsThisFrame = new Dictionary<string, Rect>();

        private const float WorkDrawerWidth = 410f;
        private const float EventsDrawerWidth = 350f;

        // ---------- U6-B：事件流、来访者、家户小传（只读 Player 层的读模型；ADR-0044：新面板不读 Oracle）----------
        private EventFeedView _feed;
        private VisitorView _visitors;
        private HouseholdHistoryView _houses;
        private FoodFlowView _foodFlow;   // 010 阶段 3
        private RulesText _rules;
        private GameSession _u6Session;
        private bool _visitorsOpen, _historyOpen;
        private int _historyHousehold = 1;
        private int _selectedEvent = -1;
        private int _attentionSeen;
        /// <summary>上次打开事件流之后新增的需要注意的条目数（显示在 Events 按钮上）。</summary>
        public int UnseenAttention { get { return _feed == null ? 0 : Mathf.Max(0, _feed.AttentionCount - _attentionSeen); } }
        private Vector2 _layoutScroll;
        public EventFeedView Feed { get { return _feed; } }
        public VisitorView Visitors { get { return _visitors; } }
        public HouseholdHistoryView Houses { get { return _houses; } }
        public RulesText Rules { get { return _rules; } }
        public bool VisitorsOpen { get { return _visitorsOpen; } }
        public bool HistoryOpen { get { return _historyOpen; } }
        public int HistoryHousehold { get { return _historyHousehold; } }
        public int SelectedEvent { get { return _selectedEvent; } }

        public void PressEvents() { Toggle(Drawer.Events); if (_drawer == Drawer.Events && _feed != null) _attentionSeen = _feed.AttentionCount; }
        public void PressVisitors() { _visitorsOpen = !_visitorsOpen; if (_visitorsOpen) _historyOpen = false; }
        public void PressHouseholds() { _historyOpen = !_historyOpen; if (_historyOpen) _visitorsOpen = false; }
        public void PressHistory(int household)
        {
            if (_houses == null || household < 1 || household > _houses.HouseholdCount) return;
            _historyHousehold = household;
            _historyOpen = true;
            _visitorsOpen = false;
        }
        public void PressHistoryStep(int delta)
        {
            if (_houses == null || _houses.HouseholdCount == 0) return;
            int n = _houses.HouseholdCount;
            _historyHousehold = ((_historyHousehold - 1 + delta) % n + n) % n + 1;
        }
        /// <summary>点击事件流里的一条：选中；来访条目打开来访者面板。</summary>
        public void PressEventItem(int index)
        {
            if (_feed == null) return;
            IList<FeedItem> items = _feed.Items;
            if (index < 0 || index >= items.Count) return;
            _selectedEvent = index;
            if (items[index].Group > 0) { _visitorsOpen = true; _historyOpen = false; }
        }
        /// <summary>来访者面板第 index 群的决定（只开放 Reject / Defer / Host）。</summary>
        public CommandResult PressVisitor(int index, int action)
        {
            IList<VisitorGroupRow> rows = _visitors.Groups;
            if (index < 0 || index >= rows.Count) return null;
            CommandResult r = _management.DecideVisitor(rows[index].Group, action);
            Feedback(r.Message);
            return r;
        }
        public CommandResult PressInspect(int person) { CommandResult r = _management.InspectCause(person); Feedback(r.Message); return r; }
        public bool DismissWarning(string code) { return _settlement != null && _settlement.Dismiss(code); }

        private void Feedback(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            _feedback.Add(text);
            _feedbackUntil.Add(Time.unscaledTime + 4.5f);
            FeedbackLog.Add(text);
            if (FeedbackLog.Count > 200) FeedbackLog.RemoveAt(0);
            while (_feedback.Count > 3) { _feedback.RemoveAt(0); _feedbackUntil.RemoveAt(0); }
        }

        // 按钮：画出来、在 Repaint 时登记屏幕位置。自己换算（屏幕 = 缩放 ×（区域原点 + 控件位置 − 滚动偏移）），
        // 不用 GUIUtility.GUIToScreenRect：它在"区域 + 滚动视图 + 缩放矩阵"嵌套时给出的位置不对（1080p 实测）。
        private Vector2 _layoutOrigin;

        private static Rect ToScreen(Rect r) { float s = Scale; return new Rect(r.x * s, r.y * s, r.width * s, r.height * s); }

        private bool Btn(string id, Rect r, GUIContent c, GUIStyle s)
        {
            bool hit = GUI.Button(r, c, s);
            if (Event.current.type == EventType.Repaint) _buttonsThisFrame[id] = ToScreen(r);
            return hit;
        }

        private bool LayoutBtn(string id, GUIContent c, GUIStyle s, params GUILayoutOption[] o)
        {
            bool hit = GUILayout.Button(c, s, o);
            if (Event.current.type == EventType.Repaint)
            {
                Rect last = GUILayoutUtility.GetLastRect();
                _buttonsThisFrame[id] = ToScreen(new Rect(_layoutOrigin.x + last.x - _layoutScroll.x, _layoutOrigin.y + last.y - _layoutScroll.y, last.width, last.height));
            }
            return hit;
        }

        // 以下操作与鼠标点击按钮走同一个方法（自检调用它们 = UI 回调测试；真实点击测试由外部工具发出操作系统鼠标事件）
        public CommandResult PressTarget(int job, int delta) { CommandResult r = _management.ChangeTarget(job, delta); Feedback(r.Message); return r; }
        public CommandResult PressTier(int job, PriorityTier tier) { CommandResult r = _management.SetTier(job, tier); Feedback(r.Message); return r; }
        public CommandResult PressPause(int job, bool paused) { CommandResult r = _management.SetPaused(job, paused); Feedback(r.Message); return r; }
        /// <summary>009：教育设置（delta = -1 少保护一个岗位级，+1 多保护一级）。</summary>
        public CommandResult PressEducation(int delta) { CommandResult r = _management.ChangeEducationProtection(delta); Feedback(r.Message); return r; }

        private void Awake()
        {
            _host = GetComponent<RuntimeHost>();
            _residentRenderer = GetComponent<ResidentRenderer>();
            // SelectionController 在 PlayerHud 之后加入：Start 时再取
            DateText = PopulationText = SpeedText = "";
        }

        private void Start()
        {
            _selection = GetComponent<SelectionController>();
            _picker = !RuntimeSelfTest.Requested(); // 正常开局先让玩家选规模；自检不弹
        }

        // ---------- U5 New Settlement（开局预设选择）----------
        private bool _picker;
        private Colony.IO.StartPresetSet _presets;
        public bool PickerVisible { get { return _picker; } }
        public void ShowPicker(bool on) { _picker = on; }

        /// <summary>开一局新游戏（与点击 Easy / Normal / Hard 按钮相同）。</summary>
        public void PressNewGame(string preset)
        {
            _host.NewGame(preset);
            _picker = false;
            _settlement = null;
            _management = null;
            if (_selection != null) _selection.Clear();
            Feedback(_host.Status);
        }

        private void DrawPicker(float w, float h)
        {
            if (_presets == null)
            {
                string content = _host.Session.ContentDirectory;
                _presets = Colony.IO.StartPresetFile.Exists(content) ? Colony.IO.StartPresetFile.Read(content) : new Colony.IO.StartPresetSet();
            }
            float pw = 560f, ph = 112f + 74f * _presets.Presets.Count;
            Rect r = Panel(new Rect((w - pw) / 2f, (h - ph) / 2f, pw, ph), Styles.PanelStyle);
            GUI.Label(new Rect(r.x + 20, r.y + 14, pw - 40, 26), "New Settlement", Styles.Title);
            GUI.Label(new Rect(r.x + 20, r.y + 40, pw - 40, 20), "Choose the size of the surviving group. Population grows and shrinks from here.", Styles.Small);
            float y = r.y + 70f;
            foreach (Colony.IO.StartPreset p in _presets.Presets)
            {
                bool isDefault = p.Name == _presets.Default;
                if (Btn("newgame." + p.Name, new Rect(r.x + 20, y, 170, 60), new GUIContent(p.Label + "\n" + p.Population + " Survivors"), isDefault ? Styles.ButtonOn : Styles.Button)) PressNewGame(p.Name);
                GUI.Label(new Rect(r.x + 204, y + 4, pw - 224, 52), p.Description + (isDefault ? "\n(Default — main Alpha test setting)" : ""), Styles.Body);
                y += 74f;
            }
            if (Btn("newgame.close", new Rect(r.xMax - 180, r.yMax - 38, 160, 26), new GUIContent("Keep current game"), Styles.SmallButton)) _picker = false;
        }

        /// <summary>只换 UI 阈值（自检用：让 warning 在测试场景里出现）。只影响表现层，不碰 Core。</summary>
        public void OverrideUi(UiParams ui) { _ui = ui; _settlement = null; }

        private void Update()
        {
            if (_host == null || _host.Session == null || _residentRenderer == null || _residentRenderer.View == null) return;
            if (_ui == null) _ui = SettlementView.LoadUiParams(_host.Session.ContentDirectory);
            if (_management == null || !ReferenceEquals(_managementSession, _host.Session))
            {
                _management = new ManagementController(_host.Session);
                _managementSession = _host.Session;
                _settlement = null;
            }
            if (!ReferenceEquals(_u6Session, _host.Session))
            {
                _u6Session = _host.Session;
                _feed = new EventFeedView(_host.Session, _ui);
                _visitors = new VisitorView(_host.Session);
                _houses = new HouseholdHistoryView(_host.Session);
                _foodFlow = new FoodFlowView(_host.Session);
                _rules = new RulesText(_host.Session);
                _selectedEvent = -1;
                _historyHousehold = 1;
                _attentionSeen = 0;
            }
            if (_settlement == null || !ReferenceEquals(_settlement.Residents, _residentRenderer.View))
            {
                _settlement = new SettlementView(_host.Session, _residentRenderer.View, _ui); // 新局或读档：与居民渲染共享同一个 ResidentView
                _settlement.AttachManagement(_management);
            }
            else _settlement.Refresh(); // 每个 tick 最多真正重算一次（有新命令提交或被执行时也会刷新）
            if (_foodFlow != null) _foodFlow.Refresh();   // 每天记一笔累计值（不进存档）
            foreach (string n in _management.TakeNotices()) if (n.Contains("updated") || n.Contains("paused.") || n.Contains("resumed.") || n.StartsWith("Fuel order added") || n.StartsWith("Command not applied") || n.StartsWith("Education setting updated")
                || ((n.StartsWith("Visitors (") || n.StartsWith("Resident #")) && !n.Contains(" pending") && !n.Contains("looking into the cause"))) Feedback(n);
            for (int i = _feedback.Count - 1; i >= 0; i--) if (Time.unscaledTime > _feedbackUntil[i]) { _feedback.RemoveAt(i); _feedbackUntil.RemoveAt(i); }
        }

        // ---------- 操作（按钮与键盘走同一条路）----------

        public void PressSpeedButton(SimSpeed speed) { TimeControls.Apply(_host.Session, TimeControls.ForButton(speed)); }

        /// <summary>键盘入口（KeyCode 名称）。返回是否处理。</summary>
        public bool PressKey(string keyName)
        {
            if (TimeControls.Apply(_host.Session, TimeControls.ForKey(keyName))) return true;
            switch (keyName)
            {
                case "F3": _debugVisible = !_debugVisible; return true;
                case "F5": _host.QuickSave(); Toast(_host.Status); return true;
                case "F9": _host.QuickLoad(); Toast(_host.Status); return true;
                case "Escape": if (_selection != null) _selection.Clear(); _drawer = Drawer.None; return true;
            }
            return false;
        }

        public void Toggle(Drawer d) { _drawer = _drawer == d ? Drawer.None : d; _drawerScroll = Vector2.zero; }

        private void Toast(string text) { _toast = text; _toastUntil = Time.unscaledTime + 4f; }

        /// <summary>鼠标（IMGUI 坐标，左上为原点）是否在玩家 UI 上（上一帧画出的面板）。</summary>
        public bool IsOverUi(Vector2 guiPoint)
        {
            Vector2 p = guiPoint / Scale;
            foreach (Rect r in _drawnRects) if (r.Contains(p)) return true;
            return false;
        }

        private static float Scale { get { return Mathf.Max(1f, Screen.height / 900f); } }

        // ---------- 绘制 ----------

        private void OnGUI()
        {
            if (_host == null || _host.Session == null) return;
            Event e = Event.current;
            if (e.type == EventType.KeyDown && e.keyCode != KeyCode.None && PressKey(e.keyCode.ToString())) e.Use();
            if (_settlement == null) return;
            Styles.Ensure();

            float s = Scale;
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
            float w = Screen.width / s, h = Screen.height / s;
            _uiRects.Clear();
            if (e.type == EventType.Repaint) _buttonsThisFrame.Clear();

            DrawTopBar(w);
            DrawShortcutBar(w);
            float y = TopBarHeight + 8f;
            y = DrawWarnings(8f, y);
            float dw = DrawerWidthOf(_drawer);
            if (_drawer != Drawer.None) DrawDrawer(new Rect(8f, y, dw, Mathf.Min(h - y - 28f, DrawerContentHeight())));
            bool selectionOpen = _selection != null && _selection.SelectedKind != SelectionController.Kind.None;
            if (selectionOpen) DrawSelection(new Rect(w - SelectionWidth - 8f, TopBarHeight + 8f, SelectionWidth, 0f), h);
            float px = w - SelectionWidth - 8f - (selectionOpen ? SelectionWidth + 8f : 0f);
            if (_visitorsOpen) DrawVisitors(new Rect(px, TopBarHeight + 44f, SelectionWidth, 0f), h);
            else if (_historyOpen) DrawHistory(new Rect(px, TopBarHeight + 44f, SelectionWidth, 0f), h);
            DrawFooter(w, h);
            if (Btn("footer.new", new Rect(w - 150, h - 28, 142, 24), new GUIContent("New Settlement", "Start a new game: Easy 15 / Normal 25 / Hard 35"), Styles.SmallButton)) _picker = true;
            if (Btn("footer.lang", new Rect(w - 218, h - 28, 62, 24), new GUIContent(UiText.T("lang.toggle"), UiText.T("lang.toggle.tip")), Styles.SmallButton)) PressLanguage();
            if (_picker) DrawPicker(w, h);
            if (ShowTooltips) DrawTooltip(w, h);

            if (e.type == EventType.Repaint)
            {
                _drawnRects.Clear(); _drawnRects.AddRange(_uiRects);
                ButtonRects.Clear();
                foreach (KeyValuePair<string, Rect> kv in _buttonsThisFrame) ButtonRects[kv.Key] = kv.Value;
            }
            GUI.matrix = Matrix4x4.identity;
        }

        /// <summary>悬停提示开关（自检截图时关掉，避免停在屏幕上的鼠标留下提示框）。</summary>
        public bool ShowTooltips = true;

        /// <summary>抽屉高度跟内容走，不画一大块空面板。</summary>
        private float DrawerContentHeight()
        {
            switch (_drawer)
            {
                case Drawer.Resources: return 84f + 25f * _settlement.Resources.Count + 130f;
                case Drawer.Work: return 150f + 88f * _settlement.Jobs.Count + 52f * _settlement.Workplaces.Count;
                case Drawer.Events: return 110f + EventRowsHeight();
                default: return 560f + 26f * _settlement.IdleResidents.Count;
            }
        }

        private Rect Panel(Rect r, GUIStyle style)
        {
            GUI.Box(r, GUIContent.none, style);
            _uiRects.Add(r);
            return r;
        }

        private void DrawTopBar(float width)
        {
            Panel(new Rect(0, 0, width, TopBarHeight), Styles.Bar);
            GUI.Box(new Rect(4, 3, 262f + 128f + 10f, TopBarHeight - 6), GUIContent.none, Styles.Banner); // U8 横幅（只是底色，不占点击）
            float x = 12f;
            DateText = _settlement.DateLabel();
            GUI.Label(new Rect(x + 2, 4, 120, 13), UiText.T("top.group.time"), Styles.Caption);
            GUI.Label(new Rect(x, 14, 250, TopBarHeight - 18), DateText, Styles.Title);
            x += 262f;

            PopulationSummary p = _settlement.Population;
            PopulationText = "Population " + p.Total;   // 测试读这个字符串（英文）；界面上显示的是本地化版本
            GUI.Label(new Rect(x + 2, 4, 120, 13), UiText.T("top.group.pop"), Styles.Caption);
            Rect popRect = new Rect(x, 20, 128, 30);
            if (Btn("top.population", popRect, new GUIContent(UiText.F("top.population", p.Total), UiText.T("top.population.tip")), _drawer == Drawer.Population ? Styles.ButtonOnIcon : Styles.ButtonIcon)) Toggle(Drawer.Population);
            DrawIcon(IconSet.Kenney("multiplayer"), new Rect(popRect.x + 6, popRect.y + 5, 20, 20), _drawer == Drawer.Population);
            x += 140f;

            GUI.Label(new Rect(x + 2, 4, 160, 13), UiText.T("top.group.res"), Styles.Caption);
            foreach (ResourceRow r in _settlement.PrimaryResources())
            {
                string rate = SettlementView.RateLabel(r);
                ResourceTexts[r.Name] = r.Name + "  " + r.Amount;
                string local = UiText.T("res." + r.Name);
                string tip = local + ": " + r.Amount + (r.HasLastDay ? "\n" + UiText.T("res.tip.yesterday") + "\n" + r.LastDayBreakdown : "");
                GUI.DrawTexture(new Rect(x, 22, 28, 28), IconSet.Resource(r.Kind));
                GUI.Label(new Rect(x, 22, 28, 28), new GUIContent("", tip));   // 只为了让图标有悬停说明
                GUI.Label(new Rect(x + 32, 17, 80, 20), new GUIContent(r.Amount.ToString(), tip), Styles.Value);
                GUI.Label(new Rect(x + 32, 35, 80, 18), new GUIContent(rate, tip), RateStyle(r));
                x += 116f;
            }

            Rect resRect = new Rect(x, 14, 96, 28);
            if (Btn("top.resources", resRect, new GUIContent(UiText.T("top.resources")), _drawer == Drawer.Resources ? Styles.ButtonOnIcon : Styles.ButtonIcon)) Toggle(Drawer.Resources);
            DrawIcon(IconSet.Kenney("menuList"), new Rect(resRect.x + 6, resRect.y + 5, 18, 18), _drawer == Drawer.Resources);
            x += 102f;
            Rect workRect = new Rect(x, 14, 76, 28);
            if (Btn("top.work", workRect, new GUIContent(UiText.T("top.work"), UiText.T("top.work.tip")), _drawer == Drawer.Work ? Styles.ButtonOnIcon : Styles.ButtonIcon)) Toggle(Drawer.Work);
            DrawIcon(IconSet.Kenney("wrench"), new Rect(workRect.x + 6, workRect.y + 5, 18, 18), _drawer == Drawer.Work);

            SimSpeed speed = _host.Session.Speed;
            SpeedText = SettlementView.SpeedLabel(speed);
            float bx = width - 12f - 5 * 46f;
            SimSpeed[] speeds = { SimSpeed.Paused, SimSpeed.X1, SimSpeed.X2, SimSpeed.X5, SimSpeed.X10 };
            string[] labels = { "II", "x1", "x2", "x5", "x10" };
            string[] tips = { "Pause / resume (Space)", "Normal speed (1)", "Fast (2)", "Faster (5)", "Fastest (4)" };
            for (int i = 0; i < speeds.Length; i++)
                if (Btn("speed." + labels[i], new Rect(bx + i * 46f, 14, 42, 28), new GUIContent(labels[i], tips[i]), speed == speeds[i] ? Styles.ButtonOn : Styles.Button)) PressSpeedButton(speeds[i]);
            GUI.Label(new Rect(bx - 84f, 0, 76, TopBarHeight), speed == SimSpeed.Paused ? UiText.T("top.paused") : SpeedText, speed == SimSpeed.Paused ? Styles.Paused : Styles.ValueRight);
        }

        /// <summary>按钮左边的小图标（白色图标，在选中的亮色按钮上换成深色）。缺图标时什么也不画。</summary>
        private static void DrawIcon(Texture2D icon, Rect r, bool on)
        {
            if (icon == null) return;
            Color keep = GUI.color;
            GUI.color = on ? new Color(0.14f, 0.10f, 0.06f, 1f) : new Color(0.96f, 0.90f, 0.78f, 1f);
            GUI.DrawTexture(r, icon, ScaleMode.ScaleToFit);
            GUI.color = keep;
        }

        private static GUIStyle RateStyle(ResourceRow r)
        {
            if (!r.HasLastDay || r.LastDayNetMilli == 0) return Styles.Rate;
            return r.LastDayNetMilli > 0 ? Styles.RateUp : Styles.RateDown;
        }

        private float DrawWarnings(float x, float y)
        {
            ShownWarnings.Clear();
            int shown = 0;
            foreach (SettlementWarning wv in _settlement.Warnings)
            {
                ShownWarnings.Add(wv.Code);
                if (shown >= 4) continue;
                string first = wv.Detail.Split('\n')[0];
                GUIContent firstContent = new GUIContent(first, wv.Title + "\n" + wv.Detail);
                float detailHeight = Styles.Small.CalcHeight(firstContent, DrawerWidth - 20f);
                Rect r = Panel(new Rect(x, y, DrawerWidth, 32f + detailHeight), Styles.Card);
                GUI.DrawTexture(new Rect(r.x, r.y, 5, r.height), Styles.LevelColor(wv.Level));
                GUI.Label(new Rect(r.x + 12, r.y + 4, r.width - 40, 22), new GUIContent(wv.Title, wv.Title + "\n" + wv.Detail), Styles.CardTitle);
                if (SettlementView.IsDismissible(wv.Code) && Btn("warn." + wv.Code + ".close", new Rect(r.xMax - 26, r.y + 4, 20, 20), new GUIContent("x", "Hide until next autumn"), Styles.SmallButton)) DismissWarning(wv.Code);
                GUI.Label(new Rect(r.x + 12, r.y + 26, r.width - 20, detailHeight), firstContent, Styles.Small);
                y += r.height + 6f;
                shown++;
            }
            if (_settlement.Warnings.Count > shown)
            {
                GUI.Label(new Rect(x, y, DrawerWidth, 18), "+" + (_settlement.Warnings.Count - shown) + " more", Styles.Small);
                y += 20f;
            }
            return y;
        }

        private void DrawDrawer(Rect r)
        {
            Panel(r, Styles.PanelStyle);
            _layoutOrigin = new Vector2(r.x + 10, r.y + 8);
            GUILayout.BeginArea(new Rect(r.x + 10, r.y + 8, r.width - 20, r.height - 16));
            _drawerScroll = GUILayout.BeginScrollView(_drawerScroll, GUIStyle.none, GUI.skin.verticalScrollbar); // 只有纵向滚动
            _layoutScroll = _drawerScroll;
            switch (_drawer)
            {
                case Drawer.Resources: DrawResources(); break;
                case Drawer.Population: DrawPopulation(); break;
                case Drawer.Work: DrawWork(); break;
                case Drawer.Events: DrawEvents(); break;
            }
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        private void Row(string left, string right, GUIStyle rightStyle = null)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(left, Styles.Body);
            GUILayout.FlexibleSpace();
            GUILayout.Label(right, rightStyle ?? Styles.ValueRight);
            GUILayout.EndHorizontal();
        }

        private void DrawResources()
        {
            GUILayout.Label("Resources", Styles.Heading);
            GUILayout.Label("Change = yesterday (Core ledger)", Styles.Small);
            foreach (ResourceRow r in _settlement.Resources)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(new GUIContent(r.Name, r.Name + "\n" + r.Amount + (r.HasLastDay ? "\nYesterday:\n" + r.LastDayBreakdown : "")), Styles.Body, GUILayout.Width(78));
                GUILayout.FlexibleSpace();
                GUILayout.Label(r.Amount.ToString(), Styles.ValueRight, GUILayout.Width(56));
                GUILayout.Space(8);
                GUILayout.Label(SettlementView.RateLabel(r), RateStyle(r), GUILayout.Width(70));
                GUILayout.EndHorizontal();
            }
            // 010 阶段 3：粮食流入 / 流出（Core 累计值，只读 Player 层）
            if (_foodFlow != null)
            {
                GUILayout.Space(6);
                GUILayout.Label(new GUIContent(UiText.T("flow.title"), UiText.T("flow.help")), Styles.Heading);
                FoodFlowText = _foodFlow.RecentText();
                GUILayout.Label(new GUIContent(FoodFlowText, UiText.T("flow.help")), Styles.Small);
                GUILayout.Label(new GUIContent(_foodFlow.YearText(), UiText.T("flow.help")), Styles.Small);
                GUILayout.Label(new GUIContent(_foodFlow.SinceStartText(), UiText.T("flow.help")), Styles.Small);
                if (_foodFlow.StartedAfterLoad) GUILayout.Label(UiText.T("flow.after_load"), Styles.PendingSmall);
            }
        }

        /// <summary>资源抽屉里"近 30 天"那一行（自检用）。</summary>
        public string FoodFlowText { get; private set; }
        public FoodFlowView FoodFlow { get { return _foodFlow; } }

        /// <summary>切换界面语言（只影响已迁移到字符串表的文字）。</summary>
        public void PressLanguage() { UiText.Language = UiText.Language == UiText.Chinese ? UiText.English : UiText.Chinese; }

        private void DrawPopulation()
        {
            PopulationSummary p = _settlement.Population;
            GUILayout.Label("Population  " + p.Total + " total", Styles.Heading);
            GUILayout.Label(p.Households + " households", Styles.Small);
            Row("Adults", p.Adults.ToString());
            Row("Children", p.Children.ToString());
            Row("Elders", p.Elders.ToString());
            GUILayout.Space(6);
            Row("Working", p.Working.ToString());
            Row("Idle", p.Idle.ToString(), p.Idle > 0 ? Styles.Attention : Styles.ValueRight);
            Row("Students", p.Students.ToString());
            Row("Apprentices", p.Apprentices.ToString());
            Row("Teachers", p.Teachers.ToString());
            if (_rules != null)
            {
                Row("Teaching now", _rules.TeachingNow);
                if (_rules.NobodyTeaching) GUILayout.Label(_rules.TeachingRules, Styles.Small);
                // 009：教育政策（命令 34）。只改"哪些岗位受保护、不被选为教师"
                GUILayout.Space(6);
                GUILayout.Label(UiText.T("edu.title"), Styles.Heading);
                GUILayout.Label(_management.ProtectedTextLocalized(_management.EducationPriority), _management.EducationPending ? Styles.PendingSmall : Styles.Small);
                GUILayout.BeginHorizontal();
                GUI.enabled = _management.EducationLevel > 0;
                if (LayoutBtn("edu.less", new GUIContent(UiText.T("edu.less"), UiText.T("edu.less.tip")), Styles.SmallButton, GUILayout.Width(110))) PressEducation(-1);
                GUI.enabled = _management.EducationLevel < _management.EducationMaxLevel;
                if (LayoutBtn("edu.more", new GUIContent(UiText.T("edu.more"), UiText.T("edu.more.tip")), Styles.SmallButton, GUILayout.Width(110))) PressEducation(+1);
                GUI.enabled = true;
                GUILayout.EndHorizontal();
                if (_management.EducationPending) GUILayout.Label(UiText.T("edu.pending"), Styles.PendingSmall);
                GUILayout.Label(UiText.T("edu.effect"), Styles.Small);
                Row(UiText.T("edu.qualified"), _rules.QualifiedResidents.ToString());
                Row(UiText.T("edu.books"), _rules.Books.ToString());
            }
            if (p.ChildrenAtHome > 0) Row("Children at home", p.ChildrenAtHome.ToString());
            if (p.NoJob > 0) Row("No job", p.NoJob.ToString());
            GUILayout.Space(6);
            Row("Last " + p.WindowDays + " days", p.BirthsInWindow + " born, " + p.DeathsInWindow + " died");
            if (p.DeathsInWindow > 0) GUILayout.Label("Causes: " + p.DeathCauseText(), Styles.Small);
            GUILayout.Space(8);
            GUILayout.Label("Idle residents: " + p.Idle, Styles.Heading);
            GUILayout.Label("Have a job, did no real work yesterday. Click to select.", Styles.Small);
            foreach (ResidentViewModel r in _settlement.IdleResidents)
                if (GUILayout.Button(DisplayNames.Label(_host.Session.Seed, r.ResidentId) + "   " + WorldView.JobLabel(r.Job) + "   Idle", Styles.ListButton) && _selection != null)
                    _selection.SelectResident(r.ResidentId);
        }

        private static readonly PriorityTier[] Tiers = { PriorityTier.Critical, PriorityTier.High, PriorityTier.Normal, PriorityTier.Low };

        /// <summary>Workers 文本：实际人数 / 已生效目标；有待执行的目标时另写"→ n pending"。</summary>
        public static string WorkersText(JobRow j)
        {
            string t = "Workers " + j.Assigned + " / " + j.AppliedQuota;
            if (j.TargetPending) t += "  → " + j.Quota + " pending";
            return t;
        }

        private void DrawWork()
        {
            LaborSummary l = _settlement.Labor;
            GUILayout.Label("WORKFORCE", Styles.Heading);
            GUILayout.Label(ManagementController.PriorityHelp, Styles.Small);
            GUILayout.Label("Fit adults " + l.FitAdults + " · working " + l.Assigned + " · free " + l.Free + " · caring for family " + l.ReservedForCare, Styles.Small);
            GUILayout.Space(4);
            foreach (JobRow j in _settlement.Jobs)
            {
                string id = "job" + j.Job;
                GUILayout.BeginVertical(Styles.Card);
                GUILayout.BeginHorizontal();
                GUILayout.Label(j.Label, Styles.CardTitle, GUILayout.Width(96));
                GUILayout.Label(WorkersText(j), j.TargetPending ? Styles.PendingText : Styles.Body, GUILayout.Width(200));
                GUILayout.FlexibleSpace();
                if (LayoutBtn(id + ".site", new GUIContent("Site", "Select this job's worksite"), Styles.SmallButton, GUILayout.Width(40))) LocateWorksite(j.Job);
                GUILayout.EndHorizontal();

                GUILayout.BeginHorizontal();
                PriorityTier applied = _management.AppliedTier(j.Job);
                foreach (PriorityTier t in Tiers)
                {
                    GUIStyle st = t == j.Tier ? (j.PriorityPending ? Styles.ButtonPending : Styles.ButtonOn) : Styles.SmallButton;
                    if (LayoutBtn(id + ".tier." + t, new GUIContent(t.ToString(), t == applied ? "Current priority" : "Set priority to " + t), st, GUILayout.Width(58))) PressTier(j.Job, t);
                }
                GUILayout.Space(10);
                if (LayoutBtn(id + ".minus", new GUIContent("-", "Lower the target"), Styles.SmallButton, GUILayout.Width(26))) PressTarget(j.Job, -1);
                GUILayout.Label(j.Quota.ToString(), j.TargetPending ? Styles.PendingCenter : Styles.Center, GUILayout.Width(30));
                if (LayoutBtn(id + ".plus", new GUIContent("+", "Raise the target"), Styles.SmallButton, GUILayout.Width(26))) PressTarget(j.Job, 1);
                GUILayout.EndHorizontal();

                string note = "";
                if (j.TargetPending || j.PriorityPending || j.PausePending) note = "Change pending — effective next game day.";
                if (j.Paused) note = (note.Length > 0 ? note + " " : "") + "Worksite paused: target kept, effective quota 0.";
                else if (j.Shortfall.Length > 0) note = (note.Length > 0 ? note + " " : "") + j.Shortfall;
                if (note.Length > 0) GUILayout.Label(note, j.TargetPending || j.PriorityPending || j.PausePending ? Styles.PendingSmall : Styles.AttentionSmall);
                GUILayout.EndVertical();
                GUILayout.Space(3);
            }
            GUILayout.Space(6);
            GUILayout.Label("WORKSITES", Styles.Heading);
            GUILayout.Label("Active = someone really worked there yesterday", Styles.Small);
            foreach (WorkplaceRow wp in _settlement.Workplaces)
            {
                GUILayout.BeginHorizontal();
                if (LayoutBtn("site" + wp.Job + ".select", new GUIContent(wp.Label, "Select and show this worksite"), Styles.ListButton, GUILayout.Width(190))) LocateWorksite(wp.Job);
                // 列表里只放短状态（Paused / Active / Waiting for inputs / Not working），完整原因在悬停提示与选中面板里
                int cut = wp.Status.IndexOf(" (");
                string shortStatus = cut > 0 ? wp.Status.Substring(0, cut) : wp.Status;
                GUILayout.Label(new GUIContent(shortStatus, wp.Status), StatusStyle(wp), GUILayout.Width(118));
                GUILayout.FlexibleSpace();
                bool paused = _management.Paused(wp.Job);
                if (LayoutBtn("site" + wp.Job + ".pause", new GUIContent(paused ? "Resume" : "Pause", paused ? "Resume work at this site" : "Pause work at this site"), paused ? Styles.ButtonPending : Styles.SmallButton, GUILayout.Width(62))) PressPause(wp.Job, !paused);
                GUILayout.EndHorizontal();
                string crew = _rules == null ? "" : _rules.CrewShortfall(wp.Job, _management.Target(wp.Job));
                if (crew.Length > 0) GUILayout.Label(crew, Styles.AttentionSmall);
                if (wp.Job == Colony.Core.Workforce.Job.Forestry)
                {
                    // U5.1：燃料订单单独一行（放进上一行会让行宽超过抽屉，把各行右对齐的按钮挤出可见区）
                    GUILayout.BeginHorizontal();
                    GUILayout.Space(12);
                    GUILayout.Label(new GUIContent(FuelQueueText(), FuelOrderTip), _management.FuelOrderPending ? Styles.PendingSmall : Styles.Small, GUILayout.Width(220));
                    GUILayout.FlexibleSpace();
                    if (LayoutBtn("site" + wp.Job + ".orderfuel", new GUIContent("Order fuel", FuelOrderTip), _management.FuelOrderPending ? Styles.ButtonPending : Styles.SmallButton, GUILayout.Width(82))) PressOrderFuel();
                    GUILayout.EndHorizontal();
                }
            }
        }

        private const string FuelOrderTip = "Add an extra fuel order at the Logging camp (timber → fuel). Auto-restock only keeps fuel at its stock target; order more before winter. Needs timber and forestry workers.";

        private string FuelQueueText()
        {
            int q = _management.QueuedFuelBatches;
            return (q > 0 ? "Fuel orders queued: " + q + " batches" : "No extra fuel queued") + (_management.FuelOrderPending ? " (+ pending)" : "");
        }

        /// <summary>U5.1：按钮回调（真实点击与自检都走这里）。</summary>
        public CommandResult PressOrderFuel() { CommandResult r = _management.OrderFuel(ManagementController.FuelOrderBatches); Feedback(r.Message); return r; }

        /// <summary>C2.1：左侧抽屉的右边界（界面单位；没打开为 0）。建造面板放在它右边。</summary>
        /// <summary>C2.1：本帧画出的提示框矩形（界面单位，测试用来检查与建造面板不重叠）。</summary>
        public readonly List<Rect> FeedbackRects = new List<Rect>();

        public float DrawerRight { get { return _drawer == Drawer.None ? 0f : DrawerWidthOf(_drawer) + 8f; } }

        private static float DrawerWidthOf(Drawer d) { return d == Drawer.Work ? WorkDrawerWidth : d == Drawer.Events ? EventsDrawerWidth : DrawerWidth; }

        private const int MaxEventRows = 60;

        /// <summary>事件行换行后的大致总高度（只用于决定面板高度；超出时面板内滚动）。</summary>
        private float EventRowsHeight()
        {
            if (_feed == null) return 0f;
            IList<FeedItem> items = _feed.Items;
            float sum = 0f;
            for (int i = 0; i < items.Count && i < MaxEventRows; i++)
            {
                int len = 12 + (items[i].Text == null ? 0 : items[i].Text.Length);
                sum += 26f + 16f * Mathf.Max(0, Mathf.CeilToInt(len / 50f) - 1);
            }
            return sum;
        }

        /// <summary>顶栏下方居中的一排入口（顶栏在 1280 宽时已满，放不下新按钮）。</summary>
        private void DrawShortcutBar(float w)
        {
            if (_drawer == Drawer.Events && _feed != null) _attentionSeen = _feed.AttentionCount;
            int attention = UnseenAttention;
            int waiting = _visitors == null ? 0 : _visitors.Groups.Count;
            float bw = 108f, x0 = Mathf.Round(w / 2f - (3 * bw + 12f) / 2f), y = TopBarHeight + 6f;
            Panel(new Rect(x0 - 4, y - 3, 3 * bw + 20f, 34f), Styles.Card);
            if (Btn("top.events", new Rect(x0, y, bw, 28), new GUIContent(attention > 0 ? UiText.F("top.events.attention", attention) : UiText.T("top.events"), UiText.T("top.events.tip")), _drawer == Drawer.Events ? Styles.ButtonOn : (attention > 0 ? Styles.ButtonPending : Styles.Button))) PressEvents();
            if (Btn("top.visitors", new Rect(x0 + bw + 6f, y, bw, 28), new GUIContent(UiText.F("top.visitors", waiting), UiText.T("top.visitors.tip")), _visitorsOpen ? Styles.ButtonOn : (waiting > 0 ? Styles.ButtonPending : Styles.Button))) PressVisitors();
            if (Btn("top.households", new Rect(x0 + 2 * bw + 12f, y, bw, 28), new GUIContent(UiText.T("top.households"), UiText.T("top.households.tip")), _historyOpen ? Styles.ButtonOn : Styles.Button)) PressHouseholds();
        }

        private void DrawEvents()
        {
            GUILayout.Label(UiText.T("events.title"), Styles.Heading);
            GUILayout.Label(UiText.T("events.help"), Styles.Small);
            if (_feed == null) return;
            IList<FeedItem> items = _feed.Items;
            if (items.Count == 0) GUILayout.Label(UiText.T("events.none"), Styles.Small);
            for (int i = 0; i < items.Count && i < MaxEventRows; i++)
            {
                FeedItem it = items[i];
                string text = UiText.F("events.row", it.Year, it.DayOfYear, it.Text);
                GUIStyle st = i == _selectedEvent ? Styles.EventOn : (it.Attention ? Styles.EventPending : Styles.EventRow); // U8：换行，不截断
                if (LayoutBtn("event" + i, new GUIContent(text, text), st)) PressEventItem(i);
            }
            if (items.Count > MaxEventRows) GUILayout.Label(UiText.F("events.older", items.Count - MaxEventRows), Styles.Small);
        }

        private void DrawVisitors(Rect top, float screenHeight)
        {
            IList<VisitorGroupRow> rows = _visitors == null ? new List<VisitorGroupRow>() : _visitors.Groups;
            int shown = Mathf.Min(rows.Count, 3);
            float height = 110f + (shown == 0 ? 24f : 0f);
            for (int i = 0; i < shown; i++) height += 96f + 18f * rows[i].Size;
            Rect r = Panel(new Rect(top.x, top.y, top.width, Mathf.Min(height, screenHeight - top.y - 40f)), Styles.PanelStyle);
            GUI.Label(new Rect(r.x + 12, r.y + 8, r.width - 48, 26), UiText.T("visitors.title"), Styles.Heading);
            if (Btn("visitors.close", new Rect(r.xMax - 32, r.y + 8, 24, 22), new GUIContent("x", UiText.T("visitors.close.tip")), Styles.Button)) _visitorsOpen = false;
            _layoutOrigin = new Vector2(r.x + 12, r.y + 36);
            _layoutScroll = Vector2.zero;
            GUILayout.BeginArea(new Rect(r.x + 12, r.y + 36, r.width - 24, r.height - 42));
            GUILayout.Label(UiText.T("visitors.options"), Styles.Small);
            GUILayout.Label(UiText.F("visitors.room", _visitors == null ? 0 : _visitors.FreeSlots), Styles.Small);
            if (shown == 0) GUILayout.Label(UiText.T("visitors.none"), Styles.Body);
            for (int i = 0; i < shown; i++)
            {
                VisitorGroupRow g = rows[i];
                GUILayout.Space(4);
                GUILayout.Label(VisitorView.TitleText(g), Styles.CardTitle);
                GUILayout.Label(UiText.F("visitors.status_line", VisitorView.StatusMsg(g.Status), g.DaysLeft, g.Defers, _visitors.MaxDefers), Styles.Small);
                for (int m = 0; m < g.Size; m++)
                    GUILayout.Label(UiText.F("visitors.member", VisitorView.AgeBandMsg(g.AgeBand[m]), VisitorView.Band4Msg(g.HealthBand[m]), VisitorView.Band4Msg(g.SkillBand[m])), Styles.Small);
                bool pending = _management.VisitorDecisionPending(g.Group);
                GUILayout.BeginHorizontal();
                GUI.enabled = g.CanReject && !pending;
                if (LayoutBtn("visitor" + i + ".reject", new GUIContent(UiText.T("visitors.reject")), Styles.SmallButton, GUILayout.Width(82))) PressVisitor(i, Colony.Core.External.VisitAction.Reject);
                GUI.enabled = g.CanDefer && !pending;
                if (LayoutBtn("visitor" + i + ".defer", new GUIContent(UiText.F("visitors.defer", _visitors.DeferDays)), Styles.SmallButton, GUILayout.Width(82))) PressVisitor(i, Colony.Core.External.VisitAction.Defer);
                GUI.enabled = g.CanHost && !pending;
                if (LayoutBtn("visitor" + i + ".host", new GUIContent(UiText.F("visitors.host", _visitors.HostDays)), Styles.SmallButton, GUILayout.Width(82))) PressVisitor(i, Colony.Core.External.VisitAction.Host);
                GUI.enabled = true;
                GUILayout.EndHorizontal();
                if (pending) GUILayout.Label(UiText.T("visitors.pending"), Styles.PendingSmall);
            }
            if (rows.Count > shown) GUILayout.Label(UiText.F("visitors.more", rows.Count - shown), Styles.Small);
            GUILayout.EndArea();
        }

        private void DrawHistory(Rect top, float screenHeight)
        {
            HouseholdHistory hh = _houses == null ? null : _houses.Build(_historyHousehold);
            int members = hh == null ? 0 : Mathf.Min(hh.Members.Count, 12);
            int departed = hh == null ? 0 : Mathf.Min(hh.Departed.Count, 6);
            float height = 150f + 34f * members + 52f * departed;
            Rect r = Panel(new Rect(top.x, top.y, top.width, Mathf.Min(height, screenHeight - top.y - 40f)), Styles.PanelStyle);
            GUI.Label(new Rect(r.x + 12, r.y + 8, r.width - 120, 26), UiText.F("history.title", _historyHousehold), Styles.Heading);
            if (Btn("history.prev", new Rect(r.xMax - 92, r.y + 8, 26, 22), new GUIContent("<", UiText.T("history.prev.tip")), Styles.SmallButton)) PressHistoryStep(-1);
            if (Btn("history.next", new Rect(r.xMax - 62, r.y + 8, 26, 22), new GUIContent(">", UiText.T("history.next.tip")), Styles.SmallButton)) PressHistoryStep(1);
            if (Btn("history.close", new Rect(r.xMax - 32, r.y + 8, 24, 22), new GUIContent("x", UiText.T("history.close.tip")), Styles.Button)) _historyOpen = false;
            if (hh == null) return;
            _layoutOrigin = new Vector2(r.x + 12, r.y + 36);
            _layoutScroll = Vector2.zero;
            GUILayout.BeginArea(new Rect(r.x + 12, r.y + 36, r.width - 24, r.height - 42));
            GUILayout.Label(UiText.F(hh.Elderly == 1 ? "history.summary.one" : "history.summary.many", hh.Alive, hh.Children, hh.Workers, hh.Elderly, hh.Sick), Styles.Small);
            GUILayout.Label(UiText.F("history.hardship", HouseholdHistoryView.HardshipMsg(hh.HardshipBand), hh.StoryCount), Styles.Small);
            GUILayout.Label(UiText.T("history.names_note"), Styles.Small);
            GUILayout.Space(4);
            GUILayout.Label(UiText.T("history.living"), Styles.CardTitle);
            for (int i = 0; i < members; i++) GUILayout.Label(HouseholdHistoryView.Describe(hh.Members[i], _host.Session.Seed), Styles.Small);
            if (hh.Members.Count > members) GUILayout.Label(UiText.F("history.more", hh.Members.Count - members), Styles.Small);
            if (departed > 0)
            {
                GUILayout.Space(4);
                GUILayout.Label(UiText.T("history.departed"), Styles.CardTitle);
                for (int i = 0; i < departed; i++)
                {
                    HouseholdMemberFacts d = hh.Departed[i];
                    GUILayout.Label(HouseholdHistoryView.Describe(d, _host.Session.Seed), Styles.Small);
                    if (!d.CauseInspected)
                    {
                        bool pending = _management.InspectPending(d.Person);
                        GUI.enabled = !pending;
                        if (LayoutBtn("history.inspect" + i, new GUIContent(UiText.T(pending ? "history.inspecting" : "history.inspect")), Styles.SmallButton, GUILayout.Width(130))) PressInspect(d.Person);
                        GUI.enabled = true;
                    }
                }
            }
            GUILayout.EndArea();
        }

        private static GUIStyle StatusStyle(WorkplaceRow wp)
        {
            if (wp.Paused) return Styles.PausedSmall;
            if (wp.Active) return Styles.RateUp;
            return wp.Status.StartsWith("Waiting") ? Styles.AttentionSmall : Styles.Rate;
        }

        /// <summary>选中某岗位的工作点并把相机移过去（与在世界里点到它相同）。</summary>
        public void LocateWorksite(int job)
        {
            WorldRenderer world = GetComponent<WorldRenderer>();
            if (world == null || world.World == null || _selection == null) return;
            for (int i = 0; i < world.World.Objects.Count; i++)
            {
                WorldObject o = world.World.Objects[i];
                if (o.Kind != WorldObjectKind.Workplace || o.Id != job) continue;
                _selection.SelectObject(i);
                TopDownCamera cam = Camera.main == null ? null : Camera.main.GetComponent<TopDownCamera>();
                if (cam != null) cam.LookAt(world.ObjectPosition(WorldObjectKind.Workplace, job, o.Cell), world.ScaledHeight(120f));
                return;
            }
        }

        /// <summary>选中的是房屋时，返回它的家户；否则 0。</summary>
        public int SelectedHousehold()
        {
            WorldRenderer world = GetComponent<WorldRenderer>();
            if (_selection == null || _selection.SelectedKind != SelectionController.Kind.Object || world == null || world.World == null) return 0;
            if (_selection.SelectedObject < 0 || _selection.SelectedObject >= world.World.Objects.Count) return 0;
            WorldObject o = world.World.Objects[_selection.SelectedObject];
            return o.Kind == WorldObjectKind.House ? o.Id : 0;
        }

        /// <summary>选中的是工作点时，返回它的岗位；否则 0。</summary>
        public int SelectedWorksiteJob()
        {
            WorldRenderer world = GetComponent<WorldRenderer>();
            if (_selection == null || _selection.SelectedKind != SelectionController.Kind.Object || world == null || world.World == null) return 0;
            if (_selection.SelectedObject < 0 || _selection.SelectedObject >= world.World.Objects.Count) return 0;
            WorldObject o = world.World.Objects[_selection.SelectedObject];
            return o.Kind == WorldObjectKind.Workplace ? o.Id : 0;
        }

        private void DrawSelection(Rect top, float screenHeight)
        {
            string text = _selection.Selected;
            if (string.IsNullOrEmpty(text)) return;
            int nl = text.IndexOf('\n');
            string title = nl < 0 ? text : text.Substring(0, nl);
            string body = nl < 0 ? "" : text.Substring(nl + 1);
            int job = SelectedWorksiteJob();
            int house = SelectedHousehold();
            bool fuelSite = job == Colony.Core.Workforce.Job.Forestry;
            float controls = job > 0 ? (fuelSite ? 78f : 44f) : (house > 0 ? 44f : 0f);
            float bodyHeight = Styles.Body.CalcHeight(new GUIContent(body), top.width - 24f);
            Rect r = Panel(new Rect(top.x, top.y, top.width, Mathf.Min(48f + bodyHeight + 10f + controls, screenHeight - top.y - 40f)), Styles.PanelStyle);
            GUI.Label(new Rect(r.x + 12, r.y + 8, r.width - 48, 26), title, Styles.Heading);
            if (Btn("panel.close", new Rect(r.xMax - 32, r.y + 8, 24, 22), new GUIContent("x", "Close (Esc)"), Styles.Button)) _selection.Clear();
            GUI.Label(new Rect(r.x + 12, r.y + 40, r.width - 24, r.height - 46 - controls), body, Styles.Body);
            if (house > 0 && Btn("panel.history", new Rect(r.x + 12, r.yMax - 38, 140, 28), new GUIContent("Household history", "Facts villagers know about this household"), Styles.Button)) PressHistory(house);
            if (job > 0)
            {
                bool paused = _management.Paused(job);
                if (Btn("panel.pause", new Rect(r.x + 12, r.yMax - 38, 140, 28), new GUIContent(paused ? "Resume Work" : "Pause Work"), paused ? Styles.ButtonPending : Styles.Button)) PressPause(job, !paused);
                if (_management.PausePending(job)) GUI.Label(new Rect(r.x + 160, r.yMax - 38, r.width - 170, 28), "pending — next game day", Styles.PendingSmall);
                if (fuelSite)
                {
                    // U5.1：现有 Core 工坊订单（烧柴：木材 → 燃料）。自动补货只补到库存目标，冬天前可以多备
                    if (Btn("panel.orderfuel", new Rect(r.x + 12, r.yMax - 72, 140, 28), new GUIContent("Order fuel (+" + ManagementController.FuelOrderBatches + ")", FuelOrderTip), Styles.Button)) PressOrderFuel();
                    GUI.Label(new Rect(r.x + 160, r.yMax - 72, r.width - 170, 28), FuelQueueText(), _management.FuelOrderPending ? Styles.PendingSmall : Styles.Small);
                }
            }
        }

        private void DrawFooter(float w, float h)
        {
            string hint = "Space pause · 1 / 2 / 5 / 4 speed · click to select · WASD / wheel camera · F5 / F9 save / load · F3 debug";
            Vector2 hs = Styles.Tip.CalcSize(new GUIContent(hint));
            GUI.Box(new Rect(6, h - 26, hs.x + 12, 22), GUIContent.none, Styles.Card);
            GUI.Label(new Rect(12, h - 25, hs.x, 20), hint, Styles.Tip);
            // 短时反馈（最多 3 条，各约 4.5 秒）：存读档提示与管理命令的提交 / 生效 / 拒绝
            List<string> lines = new List<string>(_feedback);
            if (Time.unscaledTime < _toastUntil) lines.Add(_toast);
            if (Event.current.type == EventType.Repaint) FeedbackRects.Clear();
            float fy = h - 34f;
            // 放在左侧抽屉右边的空白处（不遮挡抽屉里的按钮）；右侧选中面板在上方，不会重叠
            float left = _drawer == Drawer.None ? 8f : DrawerWidthOf(_drawer) + 20f;
            // C2.1：避开左下角的建造按钮 / 建造面板：右边放得下就放在它右边，窗口太窄就放到它上方
            Rect build = ConstructionController.PanelRect;
            if (build.width > 0f)
            {
                float after = build.xMax + 12f;
                if (w - after - 12f >= 300f) left = Mathf.Max(left, after);
                else fy = Mathf.Min(fy, build.y - 4f);
            }
            float fw = Mathf.Min(520f, w - left - 12f);
            float fx = Mathf.Max(left, (w - fw) / 2f);
            for (int i = lines.Count - 1; i >= 0; i--)
            {
                GUIContent c = new GUIContent(lines[i]);
                float fh = Styles.Center.CalcHeight(c, fw - 20f) + 10f;
                fy -= fh + 4f;
                Rect r = Panel(new Rect(fx, fy, fw, fh), Styles.Card);
                if (Event.current.type == EventType.Repaint) FeedbackRects.Add(r);
                GUI.Label(r, c, Styles.Center);
            }
        }

        private void DrawTooltip(float w, float h)
        {
            if (string.IsNullOrEmpty(GUI.tooltip)) return;
            Vector2 m = Event.current.mousePosition;
            GUIContent c = new GUIContent(GUI.tooltip);
            Vector2 size = Styles.Tip.CalcSize(c) + new Vector2(16, 10); // 不换行的样式，尺寸才准确
            Rect r = new Rect(Mathf.Min(m.x + 16, w - size.x - 4), Mathf.Min(m.y + 20, h - size.y - 4), size.x, size.y);
            GUI.Box(r, GUIContent.none, Styles.TipBox);
            GUI.Label(new Rect(r.x + 8, r.y + 5, r.width - 16, r.height - 10), c, Styles.Tip);
        }

        /// <summary>界面使用的字体名（自检与汇报用）。</summary>
        public static string UiFontName { get { Styles.Ensure(); return Styles.BodyFont == null ? "(default)" : string.Join(",", Styles.BodyFont.fontNames); } }
        /// <summary>界面字体能否显示中文（检查“圩”字）。</summary>
        public static bool UiFontHasCjk { get { Styles.Ensure(); return Styles.HasCjk; } }

        /// <summary>010：中文字符串表里界面字体显示不出的字（空 = 全部能显示）。</summary>
        public static string MissingGlyphs(IEnumerable<string> texts)
        {
            Styles.Ensure();
            if (Styles.BodyFont == null) return "(no font)";
            System.Text.StringBuilder miss = new System.Text.StringBuilder();
            foreach (string t in texts)
            {
                Styles.BodyFont.RequestCharactersInTexture(t, 14);
                foreach (char c in t)
                {
                    if (c <= ' ' || c == '{' || c == '}') continue;
                    CharacterInfo ci;
                    if (!Styles.BodyFont.GetCharacterInfo(c, out ci, 14) && miss.ToString().IndexOf(c) < 0) miss.Append(c);
                }
            }
            return miss.ToString();
        }

        /// <summary>U8 界面皮肤：深木色面板、细金边、金色强调、暗红横幅；颜色与字体都来自 VisualConfig.ui（WeitianVisual.json）。没有动画、着色器、外部素材。</summary>
        private static class Styles
        {
            public static Font BodyFont, TitleFont;
            public static bool HasCjk;
            public static GUIStyle Banner, EventRow, EventOn, EventPending, Caption, ButtonIcon, ButtonOnIcon;
            public static GUIStyle PendingText, PendingCenter, PendingSmall, AttentionSmall, PausedSmall, SmallButton, ButtonPending;
            public static GUIStyle Tip, TipBox, Bar, PanelStyle, Card, Title, Heading, Body, Small, Value, ValueRight, Rate, RateUp, RateDown, Attention, Paused, Button, ButtonOn, ListButton, CardTitle, Center;
            private static Texture2D _info, _warn, _crit;
            private static readonly Dictionary<int, Texture2D> _swatches = new Dictionary<int, Texture2D>();

            private static Texture2D Tex(Color c)
            {
                Texture2D t = new Texture2D(1, 1);
                t.SetPixel(0, 0, c);
                t.Apply();
                t.hideFlags = HideFlags.HideAndDontSave;
                return t;
            }

            /// <summary>带 1 像素边框的九宫格底图（border 用 GUIStyle.border = 1 拉伸）。</summary>
            private static Texture2D Framed(Color fill, Color edge)
            {
                Texture2D t = new Texture2D(4, 4);
                for (int y = 0; y < 4; y++) for (int x = 0; x < 4; x++) t.SetPixel(x, y, x == 0 || y == 0 || x == 3 || y == 3 ? edge : fill);
                t.filterMode = FilterMode.Point;
                t.wrapMode = TextureWrapMode.Clamp;
                t.Apply();
                t.hideFlags = HideFlags.HideAndDontSave;
                return t;
            }

            private static GUIStyle Box(Color fill, Color edge)
            {
                GUIStyle g = new GUIStyle();
                g.normal.background = Framed(fill, edge);
                g.border = new RectOffset(1, 1, 1, 1);
                return g;
            }

            private static void SetButton(GUIStyle b, Color fill, Color hover, Color active, Color edge, Color text)
            {
                b.normal.background = Framed(fill, edge); b.hover.background = Framed(hover, edge); b.active.background = Framed(active, edge);
                b.focused.background = b.normal.background; b.onNormal.background = b.normal.background; b.onHover.background = b.hover.background;
                b.border = new RectOffset(1, 1, 1, 1);
                b.normal.textColor = b.hover.textColor = b.active.textColor = b.focused.textColor = text;
            }

            private static Font OsFont(string[] names, int size)
            {
                if (names == null || names.Length == 0) return null;
                try { return Font.CreateDynamicFontFromOSFont(names, size); } catch (System.Exception) { return null; }
            }

            private static GUIStyle Text(int size, Color color, FontStyle fs = FontStyle.Normal, TextAnchor anchor = TextAnchor.MiddleLeft)
            {
                GUIStyle g = new GUIStyle(GUI.skin.label);
                if (BodyFont != null) g.font = BodyFont;
                g.fontSize = size;
                g.normal.textColor = color;
                g.fontStyle = fs;
                g.alignment = anchor;
                g.wordWrap = false;
                g.richText = false;
                return g;
            }

            public static void Ensure()
            {
                if (Bar != null && Bar.normal.background != null) return;
                VisualConfig.Ui ui = VisualConfig.Load().ui;
                if (BodyFont == null) BodyFont = OsFont(ui.fontNames, 14);
                if (TitleFont == null) TitleFont = OsFont(ui.titleFontNames, 16);
                HasCjk = false;
                if (BodyFont != null)
                {
                    BodyFont.RequestCharactersInTexture("圩田", 14);
                    CharacterInfo ci;
                    HasCjk = BodyFont.GetCharacterInfo('圩', out ci, 14);
                }
                Color ink = VisualConfig.C(ui.text), dim = VisualConfig.C(ui.textDim), gold = VisualConfig.C(ui.accent), edge = VisualConfig.C(ui.panelBorder);
                Color edgeSoft = new Color(edge.r, edge.g, edge.b, 0.55f);
                Bar = new GUIStyle();
                Texture2D barTex = new Texture2D(1, 4); // 顶栏底边一条金线
                for (int y = 0; y < 4; y++) barTex.SetPixel(0, y, y == 0 ? edge : VisualConfig.C(ui.bar));
                barTex.filterMode = FilterMode.Point; barTex.Apply(); barTex.hideFlags = HideFlags.HideAndDontSave;
                Bar.normal.background = barTex; Bar.border = new RectOffset(0, 0, 0, 1);
                PanelStyle = Box(VisualConfig.C(ui.panel), edge);
                Card = Box(VisualConfig.C(ui.card), edgeSoft);
                Banner = Box(VisualConfig.C(ui.banner), edge);
                Title = Text(17, gold, FontStyle.Bold);
                if (TitleFont != null) Title.font = TitleFont;
                Heading = Text(15, gold, FontStyle.Bold);
                if (TitleFont != null) Heading.font = TitleFont;
                CardTitle = Text(14, ink, FontStyle.Bold);
                if (TitleFont != null) CardTitle.font = TitleFont;
                Body = Text(13, ink); Body.wordWrap = true; Body.alignment = TextAnchor.UpperLeft;
                Small = Text(12, dim); Small.wordWrap = true;
                Tip = Text(12, ink); Tip.alignment = TextAnchor.UpperLeft;
                TipBox = Box(VisualConfig.C(ui.tip), edgeSoft);
                Value = Text(15, ink, FontStyle.Bold);
                ValueRight = Text(13, ink, FontStyle.Normal, TextAnchor.MiddleRight);
                Rate = Text(12, dim);
                RateUp = Text(12, new Color(0.55f, 0.82f, 0.55f));
                RateDown = Text(12, new Color(0.92f, 0.62f, 0.45f));
                Attention = Text(13, gold, FontStyle.Bold, TextAnchor.MiddleRight);
                Paused = Text(14, gold, FontStyle.Bold, TextAnchor.MiddleRight);
                Center = Text(13, ink, FontStyle.Normal, TextAnchor.MiddleCenter);
                Button = new GUIStyle(GUI.skin.button); Button.fontSize = 13;
                if (BodyFont != null) Button.font = BodyFont;
                Color btn = VisualConfig.C(ui.button), btnHover = VisualConfig.C(ui.buttonHover), btnOn = VisualConfig.C(ui.buttonOn);
                SetButton(Button, btn, btnHover, Color.Lerp(btnHover, btnOn, 0.5f), edgeSoft, ink);
                ButtonOn = new GUIStyle(Button); ButtonOn.fontStyle = FontStyle.Bold;
                Caption = Text(10, new Color(gold.r, gold.g, gold.b, 0.75f), FontStyle.Bold);
                SetButton(ButtonOn, btnOn, Color.Lerp(btnOn, gold, 0.3f), btnOn, gold, VisualConfig.C(ui.buttonOnText));
                ListButton = new GUIStyle(Button); ListButton.alignment = TextAnchor.MiddleLeft; ListButton.fontSize = 12;
                ButtonIcon = new GUIStyle(Button); ButtonIcon.padding = new RectOffset(28, 4, 2, 2);
                ButtonOnIcon = new GUIStyle(ButtonOn); ButtonOnIcon.padding = new RectOffset(28, 4, 2, 2);
                Center.wordWrap = true;
                Color pending = VisualConfig.C(ui.pendingText);
                PendingText = Text(13, pending, FontStyle.Italic);
                PendingCenter = Text(13, pending, FontStyle.Bold, TextAnchor.MiddleCenter);
                PendingSmall = Text(12, pending, FontStyle.Italic); PendingSmall.wordWrap = true;
                AttentionSmall = Text(12, new Color(0.95f, 0.78f, 0.35f)); AttentionSmall.wordWrap = true;
                PausedSmall = Text(12, new Color(0.95f, 0.55f, 0.45f), FontStyle.Bold);
                SmallButton = new GUIStyle(Button); SmallButton.fontSize = 12; SmallButton.padding = new RectOffset(2, 2, 3, 3);
                ButtonPending = new GUIStyle(SmallButton); ButtonPending.fontStyle = FontStyle.Italic;
                Color pend = VisualConfig.C(ui.pending);
                SetButton(ButtonPending, pend, Color.Lerp(pend, Color.white, 0.12f), pend, edgeSoft, ink);
                EventRow = new GUIStyle(ListButton); EventRow.wordWrap = true; EventRow.padding = new RectOffset(6, 6, 4, 4);
                EventOn = new GUIStyle(ButtonOn); EventOn.wordWrap = true; EventOn.alignment = TextAnchor.MiddleLeft; EventOn.fontSize = 12; EventOn.padding = EventRow.padding;
                EventPending = new GUIStyle(ButtonPending); EventPending.wordWrap = true; EventPending.alignment = TextAnchor.MiddleLeft; EventPending.padding = EventRow.padding;
                Card.padding = new RectOffset(8, 8, 6, 6);
                _info = Tex(new Color(0.45f, 0.62f, 0.75f));
                _warn = Tex(VisualConfig.C(ui.warning));
                _crit = Tex(VisualConfig.C(ui.critical));
            }

            public static Texture2D LevelColor(WarningLevel l) { return l == WarningLevel.Critical ? _crit : l == WarningLevel.Warning ? _warn : _info; }

            /// <summary>资源的占位图标：按资源编号取一个确定的颜色方块。</summary>
            public static Texture2D Swatch(int kind)
            {
                Texture2D t;
                if (_swatches.TryGetValue(kind, out t) && t != null) return t;
                t = Tex(Color.HSVToRGB((kind * 0.137f) % 1f, 0.45f, 0.85f));
                _swatches[kind] = t;
                return t;
            }
        }
    }
}
