using System;
using Colony.Core.Kernel;

namespace Colony.Core.External
{
    /// <summary>
    /// 外部世界的全部动态状态（站点的探索与枯竭、路线熟悉度、远征、证据、来访者、商人、交易、迁出、做法、种子批次）。
    /// 站点几何、路线几何与商人的货品由种子与参数重新生成，不在这里存档（存档只带一个几何摘要用来对账）。
    /// 对称序列化：读写走同一份代码；读模式在一份全新的实例上进行，校验通过后整体替换。
    /// </summary>
    internal sealed class ExternalState
    {
        // ----- 容量 -----
        public const int MaxSites = 12;
        public const int MaxRoutes = 96;
        public const int MaxCrew = 4;
        public const int MaxEvidence = 2048;
        public const int MaxExternal = 96;
        public const int MaxDeparted = 128;
        public const int MaxTrades = 512;
        public const int MaxPractices = 64;
        public const int MaxLots = 64;
        public const int MaxTraders = 4;
        public const int Kinds = 13;
        public const int Pools = 3;

        // ----- 远征字段 -----
        public const int MSite = 0, MRoute = 1, MLeader = 2, MCrewN = 3, MCrew0 = 4, MPurpose = 8, MStrat = 9, MRetreat = 10, MIssue = 11, MDepart = 12,
            MExpect = 13, MReturn = 14, MState = 15, MResult = 16, MLaunchEv = 17, MEvent = 18, MScore = 19, MDanger = 20, MComp0 = 21, MOut0 = 33,
            MPlan0 = 36, MOutSeed = 39, MPlanSeed = 40, MOutPractice = 41, MPlanPractice = 42, MProvision = 43, MFoodFrac = 44, MInj0 = 45, MDisKind = 49,
            MDis0 = 50, MDeath0 = 54, MGate = 58, MTemp = 59, MRain = 60, MFlood = 61, MTrip = 62, MHealth0 = 63, MFields = 67;
        public const int CompCount = 12;

        // ----- 证据 -----
        public const int ESite = 0, EClaim = 1, EDay = 2, EEvent = 3, EOutcome = 4, EMeasured = 5, EConf = 6, EFields = 7;

        // ----- 外来者 -----
        public const int XGroup = 0, XKind = 1, XOrigin = 2, XAge = 3, XHealth = 4, XStamina = 5, XReason = 6, XArrival = 7, XDeadline = 8, XDefers = 9,
            XStatus = 10, XHousehold = 11, XPerson = 12, XPrev = 13, XProvEv = 14, XHosted = 15, XHostUntil = 16, XGroupN = 17, XMember = 18, XFields = 19;

        // ----- 商人 -----
        public const int TRelation = 0, TPresent = 1, TArrive = 2, TDepart = 3, TDefers = 4, TTraded = 5, TVisits = 6, TArrivalEv = 7, TFields = 8;

        // ----- 交易记录 -----
        public const int RDay = 0, RTrader = 1, REvent = 2, RGiveKind = 3, RGiveQty = 4, RGetKind = 5, RGetQty = 6, RValue = 7, RDir = 8, RHousehold = 9, RFields = 10;

        // ----- 迁出记录 -----
        public const int DPerson = 0, DDay = 1, DHousehold = 2, DEvent = 3, DReason = 4, DReturned = 5, DPressure = 6, DFields = 7;

        // ----- 外部做法 -----
        public const int PSite = 0, PEvent = 1, PNorm = 2, PHousehold = 3, PType = 4, PCreated = 5, PExpire = 6, PExpired = 7, PMission = 8, PFields = 9;

        // ----- 种子批次 -----
        public const int LSite = 0, LEvent = 1, LDay = 2, LCrop = 3, LVigor = 4, LQty = 5, LStatus = 6, LTrialStart = 7, LTrialEvent = 8, LHousehold = 9,
            LSowShift = 10, LYieldMod = 11, LNorm = 12, LFields = 13;

        public readonly int Sites;
        public readonly int Routes;
        public readonly int Persons;
        public int Households; // K4：随新家户增长（AddHousehold）
        public readonly int Traders;
        public readonly int SkillCount;
        public readonly int MissionCap;

        // 站点动态
        public int[] SiteState;
        public int[] SiteVisits;
        public int[] SiteSuccesses;
        public int[] SitePool;      // Sites * Pools：剩余量
        public int[] SiteSeedRem;
        public int[] SitePractice;  // 0 还在 1 已被取走
        public int[] SiteInspected;
        public int[] Known;         // Sites * 4：玩家已知值，-1 未知
        public int[] Conf;          // Sites * 4
        public int[] KnownDay;      // Sites * 4
        public int[] ResidentKnown; // Sites * 4：玩家问过居民之后知道的传闻，-1 未知

        // 路线动态
        public int[] RouteFam;
        public int[] RouteKnown;

        // 远征
        public int MissionCount;
        public int[][] M;
        public int[] Exp;        // 每人：领队经验
        public int[] AwayMission; // 每人：所属的未结束远征（0 无）
        public int[] Rest;       // 每人：休整到哪一天

        // 证据
        public int EvidenceCount;
        public int[][] Ev;

        // 外来者
        public int ExternalCount;
        public int[][] X;
        public int[] XSkill;
        public int NextGroup;

        // 商人
        public int[][] T;
        public int[] Inventory;  // Traders * Kinds

        // 交易
        public int TradeCount;
        public int[][] R;

        // 迁出
        public int DepartedCount;
        public int[][] D;

        // 做法与种子
        public int PracticeCount;
        public int[][] P;
        public int LotCount;
        public int[][] L;

        // 家户
        public int[] Pref;        // 最近为救急买过的资源（-1 无）
        public int[] ScarceBuys;
        public int[] StorageProposed;
        public int[] LastLeave;

        // 标量
        public int ProcessedDays;
        public int Rejected;
        public int Policy;
        public int ShortageStreak;
        public int LeaveYear;
        public int LeavesThisYear;
        public int Cancelled;
        public int Dropped;

        public ExternalState(int sites, int routes, int persons, int households, int traders, int skillCount, int missionCap)
        {
            Sites = sites;
            Routes = routes;
            Persons = persons;
            Households = households;
            Traders = traders;
            SkillCount = skillCount;
            MissionCap = missionCap;
            SiteState = new int[sites];
            SiteVisits = new int[sites];
            SiteSuccesses = new int[sites];
            SitePool = new int[sites * Pools];
            SiteSeedRem = new int[sites];
            SitePractice = new int[sites];
            SiteInspected = new int[sites];
            Known = new int[sites * SiteClaim.Count];
            Conf = new int[sites * SiteClaim.Count];
            KnownDay = new int[sites * SiteClaim.Count];
            ResidentKnown = new int[sites * SiteClaim.Count];
            for (int i = 0; i < Known.Length; i++) { Known[i] = -1; ResidentKnown[i] = -1; }
            RouteFam = new int[routes];
            RouteKnown = new int[routes];
            M = NewFields(MFields, missionCap);
            Exp = new int[persons];
            AwayMission = new int[persons];
            Rest = new int[persons];
            Ev = NewFields(EFields, MaxEvidence);
            X = NewFields(XFields, MaxExternal);
            XSkill = new int[MaxExternal * skillCount];
            NextGroup = 1;
            T = NewFields(TFields, MaxTraders);
            Inventory = new int[MaxTraders * Kinds];
            R = NewFields(RFields, MaxTrades);
            D = NewFields(DFields, MaxDeparted);
            P = NewFields(PFields, MaxPractices);
            L = NewFields(LFields, MaxLots);
            Pref = new int[households];
            ScarceBuys = new int[households];
            StorageProposed = new int[households];
            LastLeave = new int[households];
            for (int i = 0; i < households; i++) Pref[i] = -1;
        }

        public static int[][] NewFields(int fields, int length)
        {
            int[][] a = new int[fields][];
            for (int i = 0; i < fields; i++) a[i] = new int[length];
            return a;
        }

        private static void SerFields(ISerializer s, int[][] f, int count)
        {
            for (int i = 0; i < count; i++)
            {
                for (int k = 0; k < f.Length; k++) s.Serialize(ref f[k][i]);
            }
        }

        /// <summary>K4（DD-014）：新家户 = 开局初值（Pref = -1、LastLeave = -1、ScarceBuys = StorageProposed = 0）。</summary>
        internal void AddHousehold(int householdId)
        {
            if (householdId != Households + 1) throw new System.InvalidOperationException("外部世界的家户数与新家户 ID 不连续: " + householdId);
            Pref = GrowWith(Pref, householdId, -1);
            ScarceBuys = GrowWith(ScarceBuys, householdId, 0);
            StorageProposed = GrowWith(StorageProposed, householdId, 0);
            LastLeave = GrowWith(LastLeave, householdId, -1);
            Households = householdId;
        }

        private static int[] GrowWith(int[] a, int length, int fill)
        {
            int[] b = new int[length];
            System.Array.Copy(a, b, a.Length);
            for (int i = a.Length; i < length; i++) b[i] = fill;
            return b;
        }

        private static void SerArray(ISerializer s, int[] a)
        {
            for (int i = 0; i < a.Length; i++) s.Serialize(ref a[i]);
        }

        /// <summary>对称序列化。读模式下计数先读出并检查上限，数组按计数读入。</summary>
        public void Serialize(ISerializer s, int geometryDigestLow, int geometryDigestHigh)
        {
            bool reading = s.IsReading;
            int lo = geometryDigestLow;
            int hi = geometryDigestHigh;
            s.Serialize(ref lo);
            s.Serialize(ref hi);
            if (reading && (lo != geometryDigestLow || hi != geometryDigestHigh))
                throw new System.IO.InvalidDataException("外部世界存档的几何摘要与当前世界不一致：存档来自另一个种子或另一套地形");

            s.Serialize(ref ProcessedDays);
            s.Serialize(ref Rejected);
            s.Serialize(ref Policy);
            s.Serialize(ref ShortageStreak);
            s.Serialize(ref LeaveYear);
            s.Serialize(ref LeavesThisYear);
            s.Serialize(ref Cancelled);
            s.Serialize(ref Dropped);
            s.Serialize(ref NextGroup);

            SerArray(s, SiteState);
            SerArray(s, SiteVisits);
            SerArray(s, SiteSuccesses);
            SerArray(s, SitePool);
            SerArray(s, SiteSeedRem);
            SerArray(s, SitePractice);
            SerArray(s, SiteInspected);
            SerArray(s, Known);
            SerArray(s, Conf);
            SerArray(s, KnownDay);
            SerArray(s, ResidentKnown);
            SerArray(s, RouteFam);
            SerArray(s, RouteKnown);
            SerArray(s, Exp);
            SerArray(s, AwayMission);
            SerArray(s, Rest);
            SerArray(s, Pref);
            SerArray(s, ScarceBuys);
            SerArray(s, StorageProposed);
            SerArray(s, LastLeave);
            SerFields(s, T, Traders);
            for (int i = 0; i < Traders * Kinds; i++) s.Serialize(ref Inventory[i]);

            s.Serialize(ref MissionCount);
            s.Serialize(ref EvidenceCount);
            s.Serialize(ref ExternalCount);
            s.Serialize(ref TradeCount);
            s.Serialize(ref DepartedCount);
            s.Serialize(ref PracticeCount);
            s.Serialize(ref LotCount);
            if (reading)
            {
                if (MissionCount < 0 || MissionCount > MissionCap) throw new System.IO.InvalidDataException("远征记录数非法: " + MissionCount);
                if (EvidenceCount < 0 || EvidenceCount > MaxEvidence) throw new System.IO.InvalidDataException("证据条数非法: " + EvidenceCount);
                if (ExternalCount < 0 || ExternalCount > MaxExternal) throw new System.IO.InvalidDataException("外来者条数非法: " + ExternalCount);
                if (TradeCount < 0 || TradeCount > MaxTrades) throw new System.IO.InvalidDataException("交易记录数非法: " + TradeCount);
                if (DepartedCount < 0 || DepartedCount > MaxDeparted) throw new System.IO.InvalidDataException("迁出记录数非法: " + DepartedCount);
                if (PracticeCount < 0 || PracticeCount > MaxPractices) throw new System.IO.InvalidDataException("外部做法条数非法: " + PracticeCount);
                if (LotCount < 0 || LotCount > MaxLots) throw new System.IO.InvalidDataException("种子批次数非法: " + LotCount);
            }
            SerFields(s, M, MissionCount);
            SerFields(s, Ev, EvidenceCount);
            SerFields(s, X, ExternalCount);
            for (int i = 0; i < ExternalCount * SkillCount; i++) s.Serialize(ref XSkill[i]);
            SerFields(s, R, TradeCount);
            SerFields(s, D, DepartedCount);
            SerFields(s, P, PracticeCount);
            SerFields(s, L, LotCount);
        }
    }
}
