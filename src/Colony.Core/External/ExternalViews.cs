
namespace Colony.Core.External
{
    /// <summary>
    /// 玩家可知（刻意不完整）：只有已知的站点可见；站点的事实只给玩家自己的测得值、置信度与证据，不给真相；
    /// 居民的传闻只有问过之后才知道；出发前只给基于已知信息的危险档；来访者只给可观察的粗档；商人只给报价。未知一律 -1。
    /// </summary>
    public sealed class ExternalPlayerView
    {
        public const int Unknown = -1;
        private readonly ExternalSystem _system;
        internal ExternalPlayerView(ExternalSystem system) { _system = system; }
        private ExternalModel M { get { return _system.Model; } }

        private static int Band(int v) { return v < 0 ? Unknown : (v < 250 ? 0 : (v < 500 ? 1 : (v < 750 ? 2 : 3))); }

        // ---------- 站点 ----------

        public int KnownSiteCount
        {
            get
            {
                int n = 0;
                for (int s = 1; s <= M.SiteCount; s++) { if (M.IsKnownSite(s)) n++; }
                return n;
            }
        }

        /// <summary>第 position 个已知站点的编号（升序），越界返回 -1。</summary>
        public int KnownSiteAt(int position)
        {
            if (position < 0) return Unknown;
            int seen = 0;
            for (int s = 1; s <= M.SiteCount; s++)
            {
                if (!M.IsKnownSite(s)) continue;
                if (seen == position) return s;
                seen++;
            }
            return Unknown;
        }

        public bool IsKnown(int site) { return M.ValidSite(site) && M.IsKnownSite(site); }
        public int TypeOf(int site) { return IsKnown(site) ? M.SiteTypeOf(site) : Unknown; }
        public int X(int site) { return IsKnown(site) ? M.SiteX(site) : Unknown; }
        public int Y(int site) { return IsKnown(site) ? M.SiteY(site) : Unknown; }
        public int Distance(int site) { return IsKnown(site) ? M.SiteDistance(site) : Unknown; }
        public int Visits(int site) { return IsKnown(site) ? M.SiteVisits(site) : Unknown; }

        /// <summary>探索程度：1 已知、2 到过、3 探明；枯竭只有玩家自己测得丰度很低才知道（返回 4）。</summary>
        public int Exploration(int site)
        {
            if (!IsKnown(site)) return Unknown;
            int known = M.KnownOf(site, SiteClaim.Richness);
            if (known >= 0 && known <= M.Parameters.ExhaustedPermille) return 4;
            int state = M.SiteState(site);
            return state > ExternalSiteState.Explored ? ExternalSiteState.Explored : state;
        }

        public int Fact(int site, int claim) { return IsKnown(site) && SiteClaim.IsValid(claim) ? M.KnownOf(site, claim) : Unknown; }
        public int FactBand(int site, int claim)
        {
            int v = Fact(site, claim);
            if (v < 0) return Unknown;
            return claim == SiteClaim.Reason ? v / 250 : Band(v);
        }
        public int Confidence(int site, int claim) { return Fact(site, claim) < 0 ? Unknown : M.ConfidenceOf(site, claim); }
        public int FactDay(int site, int claim) { return Fact(site, claim) < 0 ? Unknown : M.KnownDayOf(site, claim); }

        /// <summary>居民的传闻：只有查阅询问过才知道。</summary>
        public int ResidentVersion(int site, int claim) { return IsKnown(site) && SiteClaim.IsValid(claim) ? M.ResidentKnownOf(site, claim) : Unknown; }

        /// <summary>已知的认知差：居民传闻比玩家测得值高 +1、低 -1、相近 0；信息不全返回 -1000。</summary>
        public int GapDirection(int site, int claim)
        {
            int k = Fact(site, claim);
            int r = ResidentVersion(site, claim);
            if (k < 0 || r < 0) return -1000;
            int gap = r - k;
            if ((gap < 0 ? -gap : gap) < M.Parameters.GapThreshold) return 0;
            return gap > 0 ? 1 : -1;
        }

        public bool Inspected(int site) { return IsKnown(site) && M.Inspected(site); }

        public int EvidenceCount(int site)
        {
            if (!IsKnown(site)) return Unknown;
            int n = 0;
            for (int i = 0; i < M.EvidenceCount; i++) { if (M.EvidenceSite(i) == site) n++; }
            return n;
        }

        /// <summary>站点 site 的第 position 条证据：（事实, 结果, 置信度, 日, 事件, 测得值档）。</summary>
        public int[] EvidenceAt(int site, int position)
        {
            if (!IsKnown(site) || position < 0) return null;
            int seen = 0;
            for (int i = 0; i < M.EvidenceCount; i++)
            {
                if (M.EvidenceSite(i) != site) continue;
                if (seen == position)
                    return new int[] { M.EvidenceClaim(i), M.EvidenceOutcomeAt(i), M.EvidenceConfidence(i), M.EvidenceDay(i), M.EvidenceEvent(i),
                        M.EvidenceClaim(i) == SiteClaim.Reason ? M.EvidenceMeasured(i) / 250 : Band(M.EvidenceMeasured(i)) };
                seen++;
            }
            return null;
        }

        // ---------- 路线与出发前 ----------

        public bool RouteKnown(int site) { return IsKnown(site) && M.RouteKnown(M.RouteToSite(site)); }
        public int RouteFamiliarity(int site) { return RouteKnown(site) ? M.RouteFamiliarity(M.RouteToSite(site)) : Unknown; }
        public int EstimatedTravelDays(int site) { return RouteKnown(site) ? M.RouteDays(M.RouteToSite(site)) : Unknown; }
        public int RouteDistance(int site) { return RouteKnown(site) ? M.RouteDistance(M.RouteToSite(site)) : Unknown; }
        public int ActiveMissions { get { return M.ActiveMissions; } }
        public int DefaultRetreat(int strategy) { return Strategy.IsValid(strategy) ? M.DefaultRetreat(strategy) : Unknown; }

        /// <summary>能不能对该站点出发：0 可以；1 站点未知；2 路线未知；3 同时进行的远征太多；4 远征记录已满。</summary>
        public int MissionAvailability(int site)
        {
            if (!IsKnown(site)) return 1;
            if (!RouteKnown(site)) return 2;
            if (M.ActiveMissions >= M.Parameters.MaxActive) return 3;
            if (M.MissionCount >= M.Parameters.MaxTotal) return 4;
            return 0;
        }

        /// <summary>出发前的危险档（0 低 1 中 2 高 3 很高），只用玩家已知的信息；crew[0] 是领队。无效返回 -1。</summary>
        public int PreDepartureDangerBand(int site, int strategy, int[] crew)
        {
            int score = M.EstimateScore(_system.Today, site, strategy, crew);
            if (score < 0) return Unknown;
            return ExternalModel.DangerBand(1000 - score);
        }

        public int PreDepartureUncertainty(int site) { return IsKnown(site) ? M.EstimateUncertainty(site, 0) : Unknown; }

        // ---------- 远征 ----------

        public int MissionCount { get { return M.MissionCount; } }
        public int MissionSite(int m) { return M.MissionSite(m); }
        public int MissionPurposeOf(int m) { return M.MissionPurposeOf(m); }
        public int MissionStrategy(int m) { return M.MissionStrategy(m); }
        public int MissionStateOf(int m) { return M.MissionStateOf(m); }
        public int MissionStartDay(int m) { return M.MissionStartDay(m); }
        public int MissionExpectedReturn(int m) { return M.MissionExpectedReturn(m); }
        public int MissionLeader(int m) { return M.MissionLeader(m); }
        public int MissionCrewCount(int m) { return M.MissionCrewCount(m); }
        public int MissionCrew(int m, int position) { return M.MissionCrew(m, position); }
        private bool Back(int m) { return M.MissionStateOf(m) == MissionState.Returned; }
        public int MissionResult(int m) { return Back(m) ? M.MissionResultOf(m) : Unknown; }
        public int MissionEvent(int m) { return Back(m) ? M.MissionEvent(m) : Unknown; }
        public int MissionResourceKind(int m, int slot) { return Back(m) ? M.PoolKind(M.MissionSite(m), slot) : Unknown; }
        public int MissionResourceAmount(int m, int slot) { return Back(m) ? M.MissionOutputResource(m, slot) : Unknown; }
        public int MissionSeeds(int m) { return Back(m) ? M.MissionOutputSeeds(m) : Unknown; }
        public int MissionPractice(int m) { return Back(m) ? M.MissionOutputPractice(m) : Unknown; }
        public int MissionInjured(int m, int position) { return Back(m) ? (M.MissionInjury(m, position) > 0 ? 1 : 0) : Unknown; }

        // ---------- 商人 ----------

        public int TraderCount { get { return M.TraderCount; } }
        public bool TraderPresent(int trader) { return M.TraderPresent(trader); }
        public int TraderDeparture(int trader) { return M.TraderPresent(trader) ? M.TraderDepartureDay(trader) : Unknown; }
        public int TraderVisitDayOfYear(int trader) { return M.TraderVisits(trader) > 0 ? M.TraderVisitStart(trader) : Unknown; }
        public int TraderRelationBand(int trader) { return Band(M.TraderRelation(trader)); }
        public int OfferStock(int trader, int kind) { return M.TraderPresent(trader) && M.TraderOffers(trader, kind) ? M.TraderInventory(trader, kind) : Unknown; }
        public bool Wants(int trader, int kind) { return M.TraderPresent(trader) && M.TraderWants(trader, kind); }
        public long BuyPriceMilli(int trader, int kind) { return M.TraderPresent(trader) && M.TraderOffers(trader, kind) ? M.BuyPriceMilli(trader, kind) : Unknown; }
        public long SellPriceMilli(int trader, int kind) { return M.TraderPresent(trader) ? M.SellPriceMilli(trader, kind) : Unknown; }
        public int TradeCount { get { return M.TradeCount; } }
        public int TradeDay(int i) { return M.TradeDay(i); }
        public int TradeEvent(int i) { return M.TradeEvent(i); }
        public int TradeGiveKind(int i) { return M.TradeGiveKind(i); }
        public int TradeGiveQty(int i) { return M.TradeGiveQty(i); }
        public int TradeGetKind(int i) { return M.TradeGetKind(i); }
        public int TradeGetQty(int i) { return M.TradeGetQty(i); }
        public int TradeValue(int i) { return M.TradeValue(i); }
        public int TradeDirection(int i) { return M.TradeDirection(i); }

        // ---------- 来访者与迁徙候选 ----------

        public int PendingGroupCount { get { return M.PendingGroups; } }

        /// <summary>第 position 个等待决定的组号（按组号升序），越界返回 -1。</summary>
        public int PendingGroupAt(int position)
        {
            if (position < 0) return Unknown;
            int seen = 0;
            for (int i = 0; i < M.ExternalCount; i++)
            {
                if (M.ExternalMember(i) != 0) continue;
                int s = M.ExternalStatus(i);
                if (s != VisitStatus.Pending && s != VisitStatus.Hosted) continue;
                if (seen == position) return M.ExternalGroup(i);
                seen++;
            }
            return Unknown;
        }

        private int G(int group) { return M.FindGroup(group); }
        public int GroupKind(int group) { int i = G(group); return i < 0 ? Unknown : M.ExternalKind(i); }
        public int GroupSize(int group) { int i = G(group); return i < 0 ? Unknown : M.ExternalGroupSize(i); }
        public int GroupReason(int group) { int i = G(group); return i < 0 ? Unknown : M.ExternalReason(i); }
        public int GroupOrigin(int group) { int i = G(group); return i < 0 ? Unknown : M.ExternalOrigin(i); }
        public int GroupStatus(int group) { int i = G(group); return i < 0 ? Unknown : M.ExternalStatus(i); }
        public int GroupDeadline(int group) { int i = G(group); return i < 0 ? Unknown : M.ExternalDeadline(i); }
        public int GroupDefers(int group) { int i = G(group); return i < 0 ? Unknown : M.ExternalDefers(i); }
        public bool GroupHosted(int group) { int i = G(group); return i >= 0 && M.ExternalHosted(i); }

        /// <summary>年龄档：0 孩子、1 成年、2 年长（凭外表判断）。</summary>
        public int AgeBand(int group, int member)
        {
            int i = G(group);
            if (i < 0 || member < 0 || member >= M.ExternalGroupSize(i)) return Unknown;
            int years = M.ExternalAgeDays(i + member) / 360;
            return years < 15 ? 0 : (years < 60 ? 1 : 2);
        }

        public int HealthBand(int group, int member)
        {
            int i = G(group);
            if (i < 0 || member < 0 || member >= M.ExternalGroupSize(i)) return Unknown;
            return Band(M.ExternalHealth(i + member));
        }

        public int SkillBand(int group, int member)
        {
            int i = G(group);
            if (i < 0 || member < 0 || member >= M.ExternalGroupSize(i)) return Unknown;
            long sum = 0;
            int n = M.SkillKinds;
            for (int k = 0; k < n; k++) sum += M.ExternalSkill(i + member, k);
            return n == 0 ? Unknown : Band((int)(sum / n) * 2);
        }

        public int FreeSlots { get { return M.FreeSlots; } }
        public int Policy { get { return M.PolicyLevel; } }

        // ---------- 种子与做法 ----------

        public int LotCount { get { return M.LotCount; } }
        public int LotSite(int lot) { return M.LotSite(lot); }
        public int LotCrop(int lot) { return M.LotCrop(lot); }
        public int LotQuantity(int lot) { return M.LotQuantity(lot); }
        public int LotStatusOf(int lot) { return M.LotStatusOf(lot); }
        public int LotEvent(int lot) { return M.LotEvent(lot); }
        /// <summary>批次活力档：只有试种结束之后才知道。</summary>
        public int LotVigorBand(int lot) { int s = M.LotStatusOf(lot); return s == LotStatus.Trusted || s == LotStatus.Failed ? Band(M.LotVigor(lot)) : Unknown; }

        public int PracticeCount { get { return M.PracticeCount; } }
        public int PracticeSite(int p) { return M.PracticeSite(p); }
        public int PracticeType(int p) { return M.PracticeType(p); }
        public int PracticeStatusOf(int p) { return M.PracticeStatusOf(p); }
        public int PracticeNorm(int p) { return M.PracticeNorm(p); }
        public int PracticeEvent(int p) { return M.PracticeEvent(p); }
    }

    /// <summary>真相视图：全部站点的精确状态与隐藏资源、任务的结算分量、来访者与商人的精确状态、计数与摘要。</summary>
    public sealed class ExternalOracleView
    {
        private readonly ExternalSystem _system;
        internal ExternalOracleView(ExternalSystem system) { _system = system; }

        /// <summary>完整的外部世界模型（只读访问器）。仅用于调试、测试与无头模拟。</summary>
        public ExternalModel Model { get { return _system.Model; } }
        public int ProcessedDays { get { return _system.Model.ProcessedDays; } }
        public int Rejected { get { return _system.Model.Rejected; } }
        public int DroppedRecords { get { return _system.Model.DroppedRecords; } }
        public ulong Digest() { return _system.Model.Digest(); }
    }
}
