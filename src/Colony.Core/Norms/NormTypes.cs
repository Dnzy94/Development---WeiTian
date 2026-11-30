namespace Colony.Core.Norms
{
    /// <summary>规范类型：有界的五种，没有自由形式的规则引擎。</summary>
    public static class NormType
    {
        /// <summary>地点回避（洪水低地、曾经发病的地方）。</summary>
        public const int Avoidance = 0;
        /// <summary>季节性行为（冬前备柴、洪季前的准备）。</summary>
        public const int Seasonal = 1;
        /// <summary>资源与储备做法。</summary>
        public const int Storage = 2;
        /// <summary>安全做法。</summary>
        public const int Safety = 3;
        /// <summary>工作与教育做法。</summary>
        public const int Work = 4;
        public const int Count = 5;

        public static bool IsValid(int type) { return type >= 0 && type < Count; }
    }

    public static class NormStatus
    {
        public const int Candidate = 0;
        public const int Active = 1;
        public const int Weakened = 2;
        public const int Obsolete = 3;
        public const int Count = 4;

        public static bool IsValid(int status) { return status >= 0 && status < Count; }
    }

    public static class NormScope
    {
        public const int Household = 0;
        public const int Community = 1;
    }

    /// <summary>玩家对规范的立场。玩家只改规范，不改居民的记忆。</summary>
    public static class NormStance
    {
        public const int None = 0;
        public const int Accepted = 1;
        public const int Revised = 2;
        public const int Suspended = 3;
        public const int Rejected = 4;
        public const int Count = 5;

        public static bool IsValid(int stance) { return stance >= 0 && stance < Count; }
    }

    public static class NormAction
    {
        public const int Accept = 0;
        public const int Revise = 1;
        public const int Suspend = 2;
        public const int Reject = 3;
        public const int Count = 4;
    }

    /// <summary>调查方式：输入都来自已有系统。</summary>
    public static class InvestigationMethod
    {
        /// <summary>事件记录：来源事件的历史严重度；可能发现季节规律。</summary>
        public const int Events = 0;
        /// <summary>询问居民：得知居民现在的版本。</summary>
        public const int Memory = 1;
        /// <summary>地形与地点历史：土地损伤与洪水波及史。</summary>
        public const int Terrain = 2;
        /// <summary>环境证据：现在的真实危险。</summary>
        public const int Environment = 3;
        public const int Count = 4;

        public static bool IsValid(int method) { return method >= 0 && method < Count; }
    }

    public static class InvestigationOutcome
    {
        public const int Confirm = 0;
        public const int Correct = 1;
    }

    /// <summary>规范历史的条目种类（采纳历史）。</summary>
    public static class NormHistoryKind
    {
        public const int Created = 0;
        public const int Status = 1;
        public const int Action = 2;
        public const int Investigation = 3;
        public const int Revived = 4;
        public const int Count = 5;
    }
}
