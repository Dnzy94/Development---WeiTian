using System;
using System.Collections.Generic;
using System.IO;
using Colony.Core.External;
using Colony.Core.Kernel;
using Colony.IO;

namespace Colony.Runtime
{
    /// <summary>一个待决定（或临时收留中）的来访群。只含 Player 层能证实的事实。</summary>
    public sealed class VisitorGroupRow
    {
        public int Group;
        public int Kind;
        public int Size;
        public int Reason;
        public int Status;
        /// <summary>离开前还剩几天（截止日 − 今天；可能为 0）。</summary>
        public int DaysLeft;
        public int Defers;
        public bool HostedBefore;
        /// <summary>每个成员：年龄档（0 孩子、1 成年、2 年长）、健康档、技能档（0–3）。只给档位。</summary>
        public int[] AgeBand = new int[0], HealthBand = new int[0], SkillBand = new int[0];
        public bool CanReject, CanDefer, CanHost;
        public string Title = "";
    }

    /// <summary>
    /// U6-B 来访者面板读模型。**只读 Player 层**（ExternalPlayerView），不读 Oracle，不写 Core。
    /// PM 决定 D1：本批只开放"拒绝 / 搁置 / 临时收留"，不提供接纳。
    /// 搁置上限、收留天数读 content/external.json（规则说明用；能否执行最终以 Core 为准）。
    /// </summary>
    public sealed class VisitorView
    {
        public const string OnlyOptionsText = "You can currently turn visitors away, ask them to wait, or host them for a few days.";

        private readonly GameSession _session;
        public int MaxDefers { get; private set; }
        public int DeferDays { get; private set; }
        public int HostDays { get; private set; }

        public VisitorView(GameSession session)
        {
            if (session == null) throw new ArgumentNullException("session");
            _session = session;
            ExternalParams p = ExternalParamFile.Read(Path.Combine(session.ContentDirectory, "external.json"));
            MaxDefers = p.MaxDefers;
            DeferDays = p.DeferDays;
            HostDays = p.HostDays;
        }

        private ExternalPlayerView Ext { get { return _session.Simulation.Player.Get<ExternalPlayerView>(); } }

        /// <summary>人员表里还能容纳的新人（出生与落户共用）。</summary>
        public int FreeSlots { get { return Ext == null ? 0 : Ext.FreeSlots; } }

        public IList<VisitorGroupRow> Groups
        {
            get
            {
                List<VisitorGroupRow> rows = new List<VisitorGroupRow>();
                ExternalPlayerView ext = Ext;
                if (ext == null) return rows;
                int today = EventFeedView.Today(_session.Simulation) + Colony.Core.World.ClimateSystem.FirstGameYear * Colony.Core.World.ClimateModel.DaysPerYear;
                for (int i = 0; i < ext.PendingGroupCount; i++) rows.Add(Row(ext, ext.PendingGroupAt(i), today));
                return rows.AsReadOnly();
            }
        }

        public VisitorGroupRow Find(int group)
        {
            foreach (VisitorGroupRow r in Groups) if (r.Group == group) return r;
            return null;
        }

        private VisitorGroupRow Row(ExternalPlayerView ext, int g, int todayGlobal)
        {
            VisitorGroupRow r = new VisitorGroupRow();
            r.Group = g;
            r.Kind = ext.GroupKind(g);
            r.Size = ext.GroupSize(g);
            r.Reason = ext.GroupReason(g);
            r.Status = ext.GroupStatus(g);
            int deadline = ext.GroupDeadline(g);
            r.DaysLeft = deadline < 0 ? 0 : Math.Max(0, deadline - todayGlobal);
            r.Defers = ext.GroupDefers(g);
            r.HostedBefore = ext.GroupHosted(g);
            int n = Math.Max(0, r.Size);
            r.AgeBand = new int[n]; r.HealthBand = new int[n]; r.SkillBand = new int[n];
            for (int m = 0; m < n; m++) { r.AgeBand[m] = ext.AgeBand(g, m); r.HealthBand[m] = ext.HealthBand(g, m); r.SkillBand[m] = ext.SkillBand(g, m); }
            bool pending = r.Status == VisitStatus.Pending;
            r.CanReject = pending || r.Status == VisitStatus.Hosted;
            r.CanDefer = pending && r.Defers < MaxDefers;
            r.CanHost = pending && !r.HostedBefore;
            r.Title = r.Size + " " + KindLabel(r.Kind, r.Size) + " — " + ReasonLabel(r.Reason);
            return r;
        }

        public static string KindLabel(int kind, int size)
        {
            switch (kind)
            {
                case VisitorKind.Refugee: return size == 1 ? "refugee" : "refugees";
                case VisitorKind.Migrant: return size == 1 ? "migrant" : "migrants";
                case VisitorKind.ReturningExplorer: return size == 1 ? "returning villager" : "returning villagers";
                default: return size == 1 ? "visitor" : "visitors";
            }
        }

        public static string ReasonLabel(int reason)
        {
            switch (reason)
            {
                case ArrivalReason.Famine: return "fleeing famine";
                case ArrivalReason.Flood: return "fleeing a flood";
                case ArrivalReason.Disease: return "fleeing disease";
                case ArrivalReason.Opportunity: return "looking for opportunity";
                case ArrivalReason.Family: return "joining family";
                case ArrivalReason.ReturnHome: return "coming home";
                default: return "reason unknown";
            }
        }

        /// <summary>010：来访者类型（延迟翻译）。</summary>
        public static UiText.Loc KindMsg(int kind, int size)
        {
            string k = kind == VisitorKind.Refugee ? "kind.refugee" : kind == VisitorKind.Migrant ? "kind.migrant" : kind == VisitorKind.ReturningExplorer ? "kind.returning" : "kind.visitor";
            return UiText.Msg(k + (size == 1 ? ".one" : ".many"));
        }

        /// <summary>010：来访原因（延迟翻译）。</summary>
        public static UiText.Loc ReasonMsg(int reason)
        {
            switch (reason)
            {
                case ArrivalReason.Famine: return UiText.Msg("reason.famine");
                case ArrivalReason.Flood: return UiText.Msg("reason.flood");
                case ArrivalReason.Disease: return UiText.Msg("reason.disease");
                case ArrivalReason.Opportunity: return UiText.Msg("reason.opportunity");
                case ArrivalReason.Family: return UiText.Msg("reason.family");
                case ArrivalReason.ReturnHome: return UiText.Msg("reason.return");
                default: return UiText.Msg("reason.unknown");
            }
        }

        public static UiText.Loc AgeBandMsg(int band) { return UiText.Msg(band == 0 ? "vage.child" : band == 1 ? "vage.adult" : band == 2 ? "vage.older" : "unknown.short"); }
        public static UiText.Loc Band4Msg(int band) { return UiText.Msg(band >= 0 && band <= 3 ? "band4." + band : "unknown.short"); }
        public static UiText.Loc StatusMsg(int status)
        {
            return UiText.Msg(status == VisitStatus.Pending ? "vstatus.waiting" : status == VisitStatus.Hosted ? "vstatus.hosted" : status == VisitStatus.Accepted ? "vstatus.joined"
                : status == VisitStatus.Rejected ? "vstatus.rejected" : status == VisitStatus.Expired ? "vstatus.left" : "unknown.short");
        }

        /// <summary>010：群标题（当前语言）。</summary>
        public static string TitleText(VisitorGroupRow r) { return UiText.F("visitors.group_title", r.Size, KindMsg(r.Kind, r.Size), ReasonMsg(r.Reason)); }

        public static string AgeBandLabel(int band) { return band == 0 ? "child" : band == 1 ? "adult" : band == 2 ? "older" : "?"; }
        public static string Band4Label(int band) { return band == 0 ? "poor" : band == 1 ? "fair" : band == 2 ? "good" : band == 3 ? "strong" : "?"; }
        public static string StatusLabel(int status) { return status == VisitStatus.Pending ? "waiting" : status == VisitStatus.Hosted ? "hosted" : status == VisitStatus.Accepted ? "joined" : status == VisitStatus.Rejected ? "turned away" : status == VisitStatus.Expired ? "left" : "?"; }
    }
}
