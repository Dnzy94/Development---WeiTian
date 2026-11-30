namespace Colony.Core.External
{
    /// <summary>站点类型：三种废弃遗址。</summary>
    public static class SiteType
    {
        public const int Farm = 0;
        public const int Settlement = 1;
        public const int WaterWorks = 2;
        public const int Count = 3;

        public static bool IsValid(int type) { return type >= 0 && type < Count; }
    }

    /// <summary>废弃原因（真相层）。</summary>
    public static class AbandonReason
    {
        public const int Flood = 0;
        public const int Disease = 1;
        public const int SoilExhaustion = 2;
        public const int WaterFailure = 3;
        public const int Famine = 4;
        public const int Count = 5;

        public static bool IsValid(int reason) { return reason >= 0 && reason < Count; }
    }

    /// <summary>站点上可以被"知道"的四件事。数值全是 0 到 1000 的千分比；废弃原因按 原因编号 × 250 编码。</summary>
    public static class SiteClaim
    {
        /// <summary>危险度：水源污染、疾病、结构塌陷的综合。</summary>
        public const int Hazard = 0;
        /// <summary>状况：建筑与田地的完好程度。</summary>
        public const int Condition = 1;
        /// <summary>丰度：剩余资源占初始资源的比例（会随采集下降，所以旧印象会过时）。</summary>
        public const int Richness = 2;
        /// <summary>废弃原因（分类事实，只有仔细调查才能确认）。</summary>
        public const int Reason = 3;
        public const int Count = 4;

        public static bool IsValid(int claim) { return claim >= 0 && claim < Count; }
    }

    public static class MissionPurpose
    {
        public const int Investigate = 0;
        public const int Collect = 1;
        public const int SeekSeeds = 2;
        public const int StudyLand = 3;
        public const int RecoverPractice = 4;
        public const int Count = 5;

        public static bool IsValid(int purpose) { return purpose >= 0 && purpose < Count; }
    }

    public static class Strategy
    {
        public const int Conservative = 0;
        public const int Balanced = 1;
        public const int Aggressive = 2;
        public const int Count = 3;

        public static bool IsValid(int strategy) { return strategy >= 0 && strategy < Count; }
    }

    public static class MissionState
    {
        public const int Prepared = 0;
        public const int Away = 1;
        public const int Returned = 2;
        public const int Cancelled = 3;
        public const int Count = 4;
    }

    public static class MissionResult
    {
        public const int None = -1;
        public const int Great = 0;
        public const int Success = 1;
        public const int Partial = 2;
        public const int Retreat = 3;
        public const int Failure = 4;
        public const int Count = 5;
    }

    /// <summary>证据对玩家知情的作用：确认、纠正、削弱、加强（首次获知记为加强）。</summary>
    public static class EvidenceOutcome
    {
        public const int Confirm = 0;
        public const int Correct = 1;
        public const int Weaken = 2;
        public const int Strengthen = 3;
        public const int Count = 4;
    }

    public static class VisitorKind
    {
        public const int Trader = 0;
        public const int Refugee = 1;
        public const int Migrant = 2;
        public const int ReturningExplorer = 3;
        public const int Count = 4;
    }

    public static class VisitStatus
    {
        public const int Pending = 0;
        public const int Accepted = 1;
        public const int Rejected = 2;
        public const int Hosted = 3;
        public const int Expired = 4;
        public const int Count = 5;
    }

    public static class VisitAction
    {
        public const int Accept = 0;
        public const int Reject = 1;
        public const int Defer = 2;
        public const int Host = 3;
        public const int Count = 4;
    }

    public static class ArrivalReason
    {
        public const int Famine = 0;
        public const int Flood = 1;
        public const int Disease = 2;
        public const int Opportunity = 3;
        public const int Family = 4;
        public const int ReturnHome = 5;
        public const int Count = 6;
    }

    public static class LotStatus
    {
        public const int Untrusted = 0;
        public const int Trial = 1;
        public const int Trusted = 2;
        public const int Failed = 3;
        public const int Count = 4;
    }

    public static class PracticeStatus
    {
        public const int Offered = 0;
        public const int Adopted = 1;
        public const int Obsolete = 2;
    }

    /// <summary>迁出原因位。</summary>
    public static class LeaveReason
    {
        public const int Hardship = 1;
        public const int Shortage = 2;
        public const int Norm = 4;
        public const int Opportunity = 8;
        public const int PolicyOpen = 16;
        public const int All = 31;
    }

    public static class TradeAction
    {
        public const int Reject = 0;
        public const int Defer = 1;
        public const int Count = 2;
    }
}
