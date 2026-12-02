using System;
using System.Collections.Generic;
using System.Globalization;

namespace Colony.Runtime
{
    /// <summary>
    /// 指令 010 阶段 4：界面字符串表（第一步：只覆盖 U6 新面板——事件流、来访者、家户小传、教育设置，以及 010 新增的粮食流入 / 流出）。
    /// - 语言做成可注入参数：<see cref="Language"/> 默认英文（.NET 测试、自检、真点击都在英文下跑，断言不变）；
    ///   Unity 构建默认设为中文（见 WeitianBootstrap / PlayerHud），命令行 -weitianLang en|zh 可指定。
    /// - 缺键：先回退英文；英文也没有就显示键本身；<see cref="MissingCount"/> 计数（调试用）。
    /// - 英文条目与迁移前的硬编码文字逐字相同（现有测试按英文断言）。
    /// - 旧 HUD 的硬编码英文没有迁移（见 docs/U6_PROGRESS.md 的剩余数量）。
    /// </summary>
    public static class UiText
    {
        public const string English = "en";
        public const string Chinese = "zh";

        private static string _language = English;
        /// <summary>当前界面语言（"en" 或 "zh"；其他值按英文处理）。</summary>
        public static string Language { get { return _language; } set { _language = value == Chinese ? Chinese : English; } }

        public static int MissingCount { get; private set; }

        public static IEnumerable<string> Keys(string language) { return Table(language).Keys; }

        /// <summary>按当前语言取文字。</summary>
        public static string T(string key) { return T(_language, key); }

        /// <summary>按指定语言取文字（测试用，不改全局语言）。</summary>
        public static string T(string language, string key)
        {
            string s;
            if (Table(language).TryGetValue(key, out s)) return s;
            MissingCount++;
            return En.TryGetValue(key, out s) ? s : key;
        }

        /// <summary>带占位符的文字（{0}、{1}…）。参数里的 <see cref="Loc"/> 会按同一语言再翻译。</summary>
        public static string F(string key, params object[] args) { return Format(_language, key, args); }

        public static string Format(string language, string key, params object[] args)
        {
            object[] a = new object[args == null ? 0 : args.Length];
            for (int i = 0; i < a.Length; i++) a[i] = args[i] is Loc ? ((Loc)args[i]).In(language) : args[i];
            return string.Format(CultureInfo.InvariantCulture, T(language, key), a);
        }

        /// <summary>延迟翻译的文字：保存键与参数，显示时按当时的语言生成（切换语言后，已有条目也跟着变）。</summary>
        public static Loc Msg(string key, params object[] args) { return new Loc(key, args, null); }

        /// <summary>延迟翻译的列表：各项按当时的语言翻译，用该语言的分隔符连接。</summary>
        public static Loc List(IList<Loc> items) { return new Loc(null, null, new List<Loc>(items)); }

        /// <summary>岗位名：键 "job." + 英文名（英文名来自 WorldView.JobLabel）。</summary>
        public static Loc Job(int job) { return Msg("job." + WorldView.JobLabel(job)); }

        /// <summary>死因：键 "cause." + 英文名（英文名来自 SettlementView.CauseLabel）。</summary>
        public static Loc Cause(int cause) { return Msg("cause." + SettlementView.CauseLabel(cause)); }

        public sealed class Loc
        {
            private readonly string _key;
            private readonly object[] _args;
            private readonly List<Loc> _list;

            internal Loc(string key, object[] args, List<Loc> list) { _key = key; _args = args; _list = list; }

            public string In(string language)
            {
                if (_list != null)
                {
                    string sep = T(language, "list.sep"), s = "";
                    for (int i = 0; i < _list.Count; i++) s += (i > 0 ? sep : "") + _list[i].In(language);
                    return s;
                }
                if (En.ContainsKey(_key) || Table(language).ContainsKey(_key))
                    return _args == null || _args.Length == 0 ? T(language, _key) : Format(language, _key, _args);
                MissingCount++;
                // 动态键（job.* / cause.*）缺表时显示英文名本身
                int dot = _key.IndexOf('.');
                return dot >= 0 ? _key.Substring(dot + 1) : _key;
            }

            public override string ToString() { return In(_language); }
            public string Key { get { return _key; } }
        }

        private static Dictionary<string, string> Table(string language) { return language == Chinese ? Zh : En; }

        // ====================================================================================
        // 英文（与迁移前的硬编码文字逐字相同）
        // ====================================================================================
        public static readonly Dictionary<string, string> En = new Dictionary<string, string>
        {
            { "list.sep", ", " },
            { "lang.toggle", "中文" },
            { "lang.toggle.tip", "Switch the interface to Chinese (new panels only so far)" },

            // 014 顶栏：分组小标题、资源名、悬停说明
            { "top.group.time", "TIME" },
            { "top.group.pop", "PEOPLE" },
            { "top.group.res", "STORES" },
            { "top.population", "Population {0}" },
            { "top.population.tip", "Click for population summary" },
            { "top.resources", "Resources" },
            { "top.work", "Work" },
            { "top.work.tip", "Workforce targets, priorities and worksites" },
            { "top.paused", "PAUSED" },
            { "res.tip.yesterday", "Yesterday:" },
            { "res.food", "food" }, { "res.seed", "seed" }, { "res.fuel", "fuel" }, { "res.timber", "timber" }, { "res.fiber", "fiber" },
            { "res.lumber", "lumber" }, { "res.cloth", "cloth" }, { "res.tools", "tools" }, { "res.clothing", "clothing" },
            { "res.stone", "stone" }, { "res.clay", "clay" }, { "res.preserved", "preserved food" }, { "res.brick", "brick" },
            // 顶栏下方入口
            { "top.events", "Events" },
            { "top.events.attention", "Events (!{0})" },
            { "top.events.tip", "What happened in the settlement" },
            { "top.visitors", "Visitors {0}" },
            { "top.visitors.tip", "Visitors waiting for a decision" },
            { "top.households", "Households" },
            { "top.households.tip", "Household histories" },

            // 事件抽屉
            { "events.title", "EVENTS" },
            { "events.help", "Newest first. Illness is summed by week. Highlighted rows need your attention." },
            { "events.none", "Nothing has happened yet." },
            { "events.row", "Y{0} D{1}  {2}" },
            { "events.older", "+{0} older" },
            { "feed.date", "Year {0} · Day {1}" },
            { "feed.birth", "A child was born." },
            { "feed.death", "Someone died. Cause: not looked into." },
            { "feed.flood", "Flood." },
            { "feed.outbreak", "An illness is spreading." },
            { "feed.illness_week", "Week of illness: {0} fell ill, {1} recovered." },
            { "feed.custom_one", "A custom was noticed: {0}." },
            { "feed.custom_many", "{0} customs were noticed this week: {1}." },
            { "feed.visitor_outcome", "Visitors (group {0}) {1}." },
            { "feed.visitor_arrived", "{0} {1} arrived ({2}). A decision is waiting." },
            { "feed.trader_arrived", "A trader arrived." },
            { "feed.trader_left", "A trader left." },
            { "feed.fuel_empty", "Fuel has run out." },
            { "feed.fuel_low", "Fuel stock is low." },
            { "feed.load_notice", "Visitor, trader and custom records from before loading are not kept." },
            { "outcome.joined", "joined the settlement" },
            { "outcome.rejected", "were turned away" },
            { "outcome.expired", "left without a decision" },
            { "outcome.hosted", "are being hosted for a few days" },
            { "outcome.pending", "are waiting for a decision again" },
            { "custom.avoidance", "avoid a place" },
            { "custom.seasonal", "a seasonal practice" },
            { "custom.storage", "how to keep stores" },
            { "custom.safety", "a safety practice" },
            { "custom.work", "a way of working" },
            { "custom.unknown", "unknown" },

            // 来访者
            { "visitors.title", "VISITORS" },
            { "visitors.close.tip", "Close" },
            { "visitors.options", "You can currently turn visitors away, ask them to wait, or host them for a few days." },
            { "visitors.room", "Room left for newcomers and births: {0}" },
            { "visitors.none", "No visitors are waiting." },
            { "visitors.group_title", "{0} {1} — {2}" },
            { "visitors.status_line", "{0} · leaves in {1} days · asked to wait {2}/{3}" },
            { "visitors.member", "  {0} · health {1} · skills {2}" },
            { "visitors.reject", "Turn away" },
            { "visitors.defer", "Wait {0} d" },
            { "visitors.host", "Host {0} d" },
            { "visitors.pending", "Decision pending — next game day" },
            { "visitors.more", "+{0} more groups waiting" },
            { "kind.refugee.one", "refugee" }, { "kind.refugee.many", "refugees" },
            { "kind.migrant.one", "migrant" }, { "kind.migrant.many", "migrants" },
            { "kind.returning.one", "returning villager" }, { "kind.returning.many", "returning villagers" },
            { "kind.visitor.one", "visitor" }, { "kind.visitor.many", "visitors" },
            { "reason.famine", "fleeing famine" },
            { "reason.flood", "fleeing a flood" },
            { "reason.disease", "fleeing disease" },
            { "reason.opportunity", "looking for opportunity" },
            { "reason.family", "joining family" },
            { "reason.return", "coming home" },
            { "reason.unknown", "reason unknown" },
            { "vage.child", "child" }, { "vage.adult", "adult" }, { "vage.older", "older" },
            { "band4.0", "poor" }, { "band4.1", "fair" }, { "band4.2", "good" }, { "band4.3", "strong" },
            { "vstatus.waiting", "waiting" }, { "vstatus.hosted", "hosted" }, { "vstatus.joined", "joined" },
            { "vstatus.rejected", "turned away" }, { "vstatus.left", "left" },
            { "unknown.short", "?" },

            // 家户小传
            { "history.title", "HOUSEHOLD {0}" },
            { "history.prev.tip", "Previous household" },
            { "history.next.tip", "Next household" },
            { "history.close.tip", "Close" },
            { "history.summary.one", "{0} living · {1} children, {2} adults, {3} elder · {4} sick" },
            { "history.summary.many", "{0} living · {1} children, {2} adults, {3} elders · {4} sick" },
            { "history.hardship", "Hardship: {0} · {1} remembered events" },
            { "history.names_note", "Names are display labels only; the number identifies each resident." },
            { "history.living", "Living" },
            { "history.departed", "Departed" },
            { "history.more", "+{0} more" },
            { "history.inspect", "Look into cause" },
            { "history.inspecting", "Looking into it…" },
            { "hardship.0", "steady" }, { "hardship.1", "strained" }, { "hardship.2", "hard" }, { "hardship.3", "desperate" },
            { "hage.child", "child" }, { "hage.adult", "adult" }, { "hage.elder", "elder" },
            { "member.sep", " · " },
            { "member.no_job", "no job" },
            { "member.died", " · died " },
            { "member.died_on", "Year {0} Day {1}" },
            { "member.cause", " · cause: {0}" },
            { "member.cause_unknown", "not looked into" },
            { "member.qualified", " · qualified: {0}" },
            { "member.qualified_two", " · qualified: {0}, {1}" },
            { "member.books.one", " · wrote {0} book" },
            { "member.books.many", " · wrote {0} books" },
            { "member.innov.one", " · {0} improvement" },
            { "member.innov.many", " · {0} improvements" },

            // 教育设置
            { "edu.title", "EDUCATION" },
            { "edu.none", "No jobs are protected from teaching." },
            { "edu.protected", "Protected from teaching: {0}." },
            { "edu.less", "Fewer protected" },
            { "edu.less.tip", "Allow teachers from one more job" },
            { "edu.more", "More protected" },
            { "edu.more.tip", "Protect one more job from teaching" },
            { "edu.pending", "pending — next game day" },
            { "edu.effect", "Workers in protected jobs are never chosen as teachers. With fewer protected jobs, more workers can be chosen to teach." },
            { "edu.qualified", "Qualified residents" },
            { "edu.books", "Books kept" },

            // 010 阶段 3：粮食流入 / 流出（资源抽屉）
            { "flow.title", "FOOD IN / OUT" },
            { "flow.recent", "Last {0} days: net {1} (in {2}, out {3})" },
            { "flow.window", "Last {0} days: in {1}, out {2}" },
            { "flow.since_start", "Since the start: in {0}, out {1}" },
            { "flow.after_load", "Counted from loading; days before loading are not counted." },
            { "flow.recording", "Recording starts today." },
            { "flow.help", "In = everything put into stores (harvest, trade, expeditions, workshop output). Out = everything taken out (eaten, spoiled, used as material, traded). Opening stock is not counted." },

            // 岗位与死因（键 = 前缀 + 英文名）
            { "job.Farming", "Farming" }, { "job.Forestry", "Forestry" }, { "job.Mining", "Mining" },
            { "job.Crafting", "Crafting" }, { "job.Textile", "Textile" }, { "job.Cooking", "Cooking" },
            { "job.Construction", "Construction" },
            // C2 建造（ADR-0048）
            { "build.def.hut", "Thatched hut" },
            { "build.def.wood_house", "Wooden house" },
            { "build.def.tile_house", "Tiled house" },
            { "build.def.warehouse", "Warehouse" },
            { "build.def.granary", "Granary" },
            { "build.def.woodshed", "Woodshed" },
            { "build.def.carpentry", "Carpentry" },
            { "build.def.brick_kiln", "Brick kiln" },
            { "build.def.school", "School" },
            { "build.def.logging_camp", "Logging camp" },
            { "build.def.quarry", "Quarry" },
            { "build.def.clay_pit", "Clay pit" },
            { "build.def.gathering_hut", "Gathering hut" },
            { "build.def.road", "Road" },
            { "build.def.bridge", "Bridge" },
            { "build.def.unknown", "Unknown" },
            { "build.state.0", "Planned" },
            { "build.state.1", "Waiting for materials" },
            { "build.state.2", "Delivering materials" },
            { "build.state.3", "Under construction" },
            { "build.state.4", "Complete" },
            { "build.state.5", "Paused" },
            { "build.state.6", "Cancelled" },
            { "build.mat.0", "timber" },
            { "build.mat.1", "fiber" },
            { "build.mat.2", "lumber" },
            { "build.mat.3", "stone" },
            { "build.mat.4", "clay" },
            { "build.mat.5", "brick" },
            { "build.reason.OutOfBounds", "out of buildable area" },
            { "build.reason.OverWater", "over water" },
            { "build.reason.OverlapBuilding", "overlaps a building" },
            { "build.reason.InfrastructureConflict", "conflicts with a road" },
            { "build.reason.OnActiveField", "on a farm field" },
            { "build.reason.InvalidTerrain", "terrain not allowed" },
            { "build.reason.InvalidSlope", "too steep" },
            { "build.reason.InvalidBridge", "bridge needs land at both ends and a short span" },
            { "build.reason.InvalidShape", "roads must be straight lines" },
            { "build.reason.TooManySites", "too many sites" },
            { "build.reason.None", "none" },
            { "build.sep", ", " },
            { "build.title", "Build" },
            { "build.road_tool", "Road" },
            { "build.help", "Left click: place · Drag: road · R: rotate · Right click / Esc: stop" },
            { "build.slope", "slope {0} m" },
            { "build.road_lots", "road {0}, bridge {1}" },
            { "build.invalid", "Cannot build" },
            { "build.warning", "Can build (warning)" },
            { "build.valid", "Can build" },
            { "build.warn.slope", "sloped ground: not ideal (allowed)" },
            { "build.warn.slope_short", "sloped site" },
            { "build.warn.flood", "flood risk (floodplain)" },
            { "build.no_materials", "no materials" },
            { "build.cost", "{0}; {1} worker-days; up to {2} builders" },
            { "build.needs_tools", "; needs tools to start" },
            { "build.stage", "stage {0}/{1}" },
            { "build.crew", "builders {0}" },
            { "build.wait.tools", "needs tools in storage" },
            { "build.wait.materials", "materials missing in storage" },
            { "build.wait.workers", "no builders: lower another job's target or raise the builder target" },
            { "build.wait.workers_short", "no builders" },
            { "house.line", "Housing: capacity {0} · {1} living here · {2}" },
            { "house.vacant", "vacant" },
            { "house.household", "household {0}" },
            { "house.over", "over capacity by {0}" },
            { "house.summary", "Housing: capacity {0} · {1} housed · {2} houses ({3} vacant) · {4} overcrowded households" },
            { "build.builders", "Builders {0} · target {1} · sites need {2}" },
            { "build.sites", "Construction sites" },
            { "build.no_sites", "No construction sites." },
            { "build.pause", "Pause" },
            { "build.resume", "Resume" },
            { "build.cancel", "Cancel" },
            { "build.target_down", "Builders −" },
            { "build.target_up", "Builders +" },
            { "build.placed", "Placed: {0}" },
            { "build.rejected", "Rejected: {0}" },
            { "cause.old age", "old age" }, { "cause.disease", "disease" }, { "cause.malnutrition", "malnutrition" },
            { "cause.respiratory illness", "respiratory illness" }, { "cause.injury", "injury" }, { "cause.flood", "flood" },
        };

        // ====================================================================================
        // 中文
        // ====================================================================================
        public static readonly Dictionary<string, string> Zh = new Dictionary<string, string>
        {
            { "list.sep", "、" },
            { "lang.toggle", "EN" },
            { "lang.toggle.tip", "界面切换为英文" },

            // 014 顶栏：分组小标题、资源名、悬停说明
            { "top.group.time", "时间" },
            { "top.group.pop", "人口" },
            { "top.group.res", "库存" },
            { "top.population", "人口 {0}" },
            { "top.population.tip", "点击查看人口概况" },
            { "top.resources", "资源" },
            { "top.work", "工作" },
            { "top.work.tip", "岗位目标、优先级与工作点" },
            { "top.paused", "暂停" },
            { "res.tip.yesterday", "昨天：" },
            { "res.food", "粮食" }, { "res.seed", "种子" }, { "res.fuel", "燃料" }, { "res.timber", "木材" }, { "res.fiber", "纤维" },
            { "res.lumber", "板材" }, { "res.cloth", "布" }, { "res.tools", "工具" }, { "res.clothing", "衣物" },
            { "res.stone", "石料" }, { "res.clay", "黏土" }, { "res.preserved", "腌制食品" }, { "res.brick", "砖" },
            { "top.events", "事件" },
            { "top.events.attention", "事件（!{0}）" },
            { "top.events.tip", "聚落里发生了什么" },
            { "top.visitors", "来访 {0}" },
            { "top.visitors.tip", "等待你决定的来访者" },
            { "top.households", "家户" },
            { "top.households.tip", "家户小传" },

            { "events.title", "事件" },
            { "events.help", "新的在前。疾病按周汇总。高亮的条目需要你注意。" },
            { "events.none", "还没有发生什么事。" },
            { "events.row", "第{0}年{1}日　{2}" },
            { "events.older", "还有 {0} 条更早的" },
            { "feed.date", "第 {0} 年 · 第 {1} 天" },
            { "feed.birth", "一个孩子出生了。" },
            { "feed.death", "有人去世了。死因：尚未调查。" },
            { "feed.flood", "洪水。" },
            { "feed.outbreak", "疾病正在蔓延。" },
            { "feed.illness_week", "本周疾病：{0} 人病倒，{1} 人康复。" },
            { "feed.custom_one", "注意到一条习俗：{0}。" },
            { "feed.custom_many", "本周注意到 {0} 条习俗：{1}。" },
            { "feed.visitor_outcome", "来访者（第 {0} 群）{1}。" },
            { "feed.visitor_arrived", "{0} 名{1}到来（{2}）。等待你的决定。" },
            { "feed.trader_arrived", "一位商人来了。" },
            { "feed.trader_left", "商人离开了。" },
            { "feed.fuel_empty", "燃料用完了。" },
            { "feed.fuel_low", "燃料库存偏低。" },
            { "feed.load_notice", "读档前的来访者、商人和习俗记录没有保留。" },
            { "outcome.joined", "加入了聚落" },
            { "outcome.rejected", "被劝走了" },
            { "outcome.expired", "没等到决定就离开了" },
            { "outcome.hosted", "被临时收留几天" },
            { "outcome.pending", "又在等待决定" },
            { "custom.avoidance", "回避某个地方" },
            { "custom.seasonal", "一条季节做法" },
            { "custom.storage", "储藏的方法" },
            { "custom.safety", "一条安全做法" },
            { "custom.work", "一种干活的方法" },
            { "custom.unknown", "未知" },

            { "visitors.title", "来访者" },
            { "visitors.close.tip", "关闭" },
            { "visitors.options", "目前你可以劝走来访者、请他们等待，或临时收留几天。" },
            { "visitors.room", "可容纳新来者和新生儿的空位：{0}" },
            { "visitors.none", "没有来访者在等待。" },
            { "visitors.group_title", "{0} 名{1} — {2}" },
            { "visitors.status_line", "{0} · {1} 天后离开 · 已请等待 {2}/{3} 次" },
            { "visitors.member", "  {0} · 健康{1} · 技能{2}" },
            { "visitors.reject", "劝走" },
            { "visitors.defer", "等待 {0} 天" },
            { "visitors.host", "收留 {0} 天" },
            { "visitors.pending", "决定待生效——下一个游戏日" },
            { "visitors.more", "还有 {0} 群在等待" },
            { "kind.refugee.one", "难民" }, { "kind.refugee.many", "难民" },
            { "kind.migrant.one", "谋生者" }, { "kind.migrant.many", "谋生者" },
            { "kind.returning.one", "归乡村民" }, { "kind.returning.many", "归乡村民" },
            { "kind.visitor.one", "来访者" }, { "kind.visitor.many", "来访者" },
            { "reason.famine", "逃荒" },
            { "reason.flood", "躲避洪水" },
            { "reason.disease", "躲避疫病" },
            { "reason.opportunity", "寻找生计" },
            { "reason.family", "投亲" },
            { "reason.return", "回乡" },
            { "reason.unknown", "原因不明" },
            { "vage.child", "孩子" }, { "vage.adult", "成人" }, { "vage.older", "年长" },
            { "band4.0", "差" }, { "band4.1", "一般" }, { "band4.2", "好" }, { "band4.3", "很好" },
            { "vstatus.waiting", "等待中" }, { "vstatus.hosted", "收留中" }, { "vstatus.joined", "已加入" },
            { "vstatus.rejected", "已劝走" }, { "vstatus.left", "已离开" },
            { "unknown.short", "？" },

            { "history.title", "家户 {0}" },
            { "history.prev.tip", "上一户" },
            { "history.next.tip", "下一户" },
            { "history.close.tip", "关闭" },
            { "history.summary.one", "在世 {0} 人 · 孩子 {1}、成人 {2}、老人 {3} · 生病 {4}" },
            { "history.summary.many", "在世 {0} 人 · 孩子 {1}、成人 {2}、老人 {3} · 生病 {4}" },
            { "history.hardship", "处境：{0} · 记得的往事 {1} 件" },
            { "history.names_note", "名字只是显示用的称呼，编号才对应具体的人。" },
            { "history.living", "在世" },
            { "history.departed", "已故" },
            { "history.more", "还有 {0} 人" },
            { "history.inspect", "调查死因" },
            { "history.inspecting", "调查中…" },
            { "hardship.0", "安稳" }, { "hardship.1", "吃紧" }, { "hardship.2", "艰难" }, { "hardship.3", "困绝" },
            { "hage.child", "孩子" }, { "hage.adult", "成人" }, { "hage.elder", "老人" },
            { "member.sep", " · " },
            { "member.no_job", "无岗位" },
            { "member.died", " · 卒于" },
            { "member.died_on", "第 {0} 年第 {1} 天" },
            { "member.cause", " · 死因：{0}" },
            { "member.cause_unknown", "尚未调查" },
            { "member.qualified", " · 资格：{0}" },
            { "member.qualified_two", " · 资格：{0}、{1}" },
            { "member.books.one", " · 写过 {0} 本书" },
            { "member.books.many", " · 写过 {0} 本书" },
            { "member.innov.one", " · {0} 项工艺改进" },
            { "member.innov.many", " · {0} 项工艺改进" },

            { "edu.title", "教育" },
            { "edu.none", "没有岗位免于授课。" },
            { "edu.protected", "不抽去授课的岗位：{0}。" },
            { "edu.less", "少保护一项" },
            { "edu.less.tip", "允许再多一个岗位的人去授课" },
            { "edu.more", "多保护一项" },
            { "edu.more.tip", "再保护一个岗位，不抽人授课" },
            { "edu.pending", "待生效——下一个游戏日" },
            { "edu.effect", "受保护岗位的人不会被选去授课。保护的岗位越少，能选去授课的人越多。" },
            { "edu.qualified", "有资格的居民" },
            { "edu.books", "藏书" },

            { "flow.title", "粮食流入 / 流出" },
            { "flow.recent", "近 {0} 天：净变化 {1}（流入 {2}，流出 {3}）" },
            { "flow.window", "近 {0} 天：流入 {1}，流出 {2}" },
            { "flow.since_start", "开局以来：流入 {0}，流出 {1}" },
            { "flow.after_load", "从读档时开始计算，读档前的日子不计。" },
            { "flow.recording", "今天开始记录。" },
            { "flow.help", "流入 = 一切入库（收获、交易、远征带回、工坊产出）。流出 = 一切出库（吃掉、腐坏、用作原料、交易）。不含开局库存。" },

            { "job.Farming", "农业" }, { "job.Forestry", "林业" }, { "job.Mining", "采矿" },
            { "job.Crafting", "手工" }, { "job.Textile", "纺织" }, { "job.Cooking", "烹饪" },
            { "job.Construction", "施工" },
            { "build.def.hut", "草棚" },
            { "build.def.wood_house", "木屋" },
            { "build.def.tile_house", "瓦屋" },
            { "build.def.warehouse", "仓库" },
            { "build.def.granary", "粮仓" },
            { "build.def.woodshed", "柴棚" },
            { "build.def.carpentry", "木工坊" },
            { "build.def.brick_kiln", "砖窑" },
            { "build.def.school", "学堂" },
            { "build.def.logging_camp", "伐木营地" },
            { "build.def.quarry", "采石场" },
            { "build.def.clay_pit", "黏土坑" },
            { "build.def.gathering_hut", "采集屋" },
            { "build.def.road", "道路" },
            { "build.def.bridge", "桥" },
            { "build.def.unknown", "未知" },
            { "build.state.0", "已规划" },
            { "build.state.1", "等材料" },
            { "build.state.2", "运料中" },
            { "build.state.3", "施工中" },
            { "build.state.4", "已建成" },
            { "build.state.5", "已暂停" },
            { "build.state.6", "已取消" },
            { "build.mat.0", "木材" },
            { "build.mat.1", "纤维" },
            { "build.mat.2", "木料" },
            { "build.mat.3", "石" },
            { "build.mat.4", "黏土" },
            { "build.mat.5", "砖" },
            { "build.reason.OutOfBounds", "超出可建范围" },
            { "build.reason.OverWater", "在水上" },
            { "build.reason.OverlapBuilding", "与建筑重叠" },
            { "build.reason.InfrastructureConflict", "与道路冲突" },
            { "build.reason.OnActiveField", "压在农田上" },
            { "build.reason.InvalidTerrain", "地形不允许" },
            { "build.reason.InvalidSlope", "坡度太陡" },
            { "build.reason.InvalidBridge", "桥两端必须是陆地且跨度有限" },
            { "build.reason.InvalidShape", "道路只能横平竖直" },
            { "build.reason.TooManySites", "工地太多" },
            { "build.reason.None", "无" },
            { "build.sep", "、" },
            { "build.title", "建造" },
            { "build.road_tool", "道路" },
            { "build.help", "左键放置 · 拖动修路 · R 旋转 · 右键 / Esc 退出" },
            { "build.slope", "坡度 {0} 米" },
            { "build.road_lots", "道路 {0} 格、桥 {1} 格" },
            { "build.invalid", "不能建造" },
            { "build.warning", "可以建造（注意）" },
            { "build.valid", "可以建造" },
            { "build.warn.slope", "坡度较大：地形不理想（允许建造）" },
            { "build.warn.slope_short", "坡地" },
            { "build.warn.flood", "洪水风险（泛滥平原）" },
            { "build.no_materials", "不需要材料" },
            { "build.cost", "{0}；{1} 人日；最多 {2} 名施工者" },
            { "build.needs_tools", "；开工需要工具" },
            { "build.stage", "阶段 {0}/{1}" },
            { "build.crew", "施工者 {0}" },
            { "build.wait.tools", "仓库里没有工具" },
            { "build.wait.materials", "仓库缺材料" },
            { "build.wait.workers", "没有施工者：降低其他岗位目标或提高施工目标" },
            { "build.wait.workers_short", "缺施工者" },
            { "house.line", "住房：容量 {0} · 居住 {1} 人 · {2}" },
            { "house.vacant", "空置" },
            { "house.household", "家户 {0}" },
            { "house.over", "超员 {0} 人" },
            { "house.summary", "住房：容量 {0} · 居住 {1} 人 · 住宅 {2} 间（空置 {3}）· 超员家户 {4}" },
            { "build.builders", "施工者 {0} · 目标 {1} · 工地需要 {2}" },
            { "build.sites", "工地" },
            { "build.no_sites", "没有工地。" },
            { "build.pause", "暂停" },
            { "build.resume", "恢复" },
            { "build.cancel", "取消" },
            { "build.target_down", "施工者 −" },
            { "build.target_up", "施工者 +" },
            { "build.placed", "已放置：{0}" },
            { "build.rejected", "被拒绝：{0}" },
            { "cause.old age", "年老" }, { "cause.disease", "疾病" }, { "cause.malnutrition", "营养不良" },
            { "cause.respiratory illness", "呼吸道疾病" }, { "cause.injury", "伤病" }, { "cause.flood", "洪水" },
        };
    }
}
