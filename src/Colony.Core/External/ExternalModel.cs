using System;
using System.IO;
using Colony.Core.Agriculture;
using Colony.Core.Health;
using Colony.Core.Kernel;
using Colony.Core.Lifecycle;
using Colony.Core.Needs;
using Colony.Core.Norms;
using Colony.Core.Population;
using Colony.Core.Records;
using Colony.Core.Spatial;
using Colony.Core.World;

namespace Colony.Core.External
{
    /// <summary>
    /// 外部世界模型：聚落周围一圈有限的废弃遗址、聚落到遗址的抽象路线、远征任务、来访者与迁徙、来访商人与交易。
    /// 几何（站点位置、路线、商人货品）是种子加参数的纯函数；动态状态（探索、枯竭、熟悉度、任务、证据、来访者、交易、迁出）存档。
    /// 所有产出都进入既有系统：资源进资源库存，伤病进健康，死亡走生命周期的死亡通道，做法进规范层，事件进事件日志与记忆。
    /// 不做寻路、不做实时控制、不做叙事文本。
    /// </summary>
    public sealed partial class ExternalModel : IHouseholdState
    {
        private const int StSitePick = 1, StSiteType = 2, StSiteAttr = 3, StObserve = 6, StReveal = 7, StNoise = 10, StInjury = 11, StDisease = 12, StDeath = 13,
            StPractice = 14, StArrival = 20, StGroup = 21, StMember = 22, StTrader = 30, StLeave = 40, StTrial = 51;
        public const int ClaimUnknown = -1;
        public const int RumorCapacity = 4;

        private readonly ulong _seed;
        private readonly ExternalParams _p;
        private readonly TerrainData _terrain;
        private readonly SpatialModel _spatial;
        private readonly PopulationModel _pop;
        private readonly NeedsModel _needs;
        private readonly HealthModel _health;
        private readonly ClimateModel _climate;
        private readonly ResourceModel _res;
        private readonly RecordsModel _records;
        private readonly LifecycleModel _life;
        private readonly NormModel _norms;
        private readonly int _width;
        private readonly int _height;
        private readonly int _center;
        private readonly int _persons;
        private int _households { get { return _pop.HouseholdCount; } } // K4：家户上限以人口为准
        private readonly int _skills;

        // ----- 静态世界（重新生成，不存档） -----
        private int _siteCount;
        private int[] _sType;
        private int[] _sCell;
        private int[] _sDist;
        private int[] _sAge;
        private int[] _sReason;
        private int[] _sCond;
        private int[] _sPoolKind;
        private int[] _sPoolInit;
        private int[] _sSeedInit;
        private int[] _sSeedCrop;
        private int[] _sSeedVigor;
        private int[] _sPracticeType;
        private bool[] _sWaterBad;
        private int[] _sResident;
        private int _routeCount;
        private int[] _rA;
        private int[] _rB;
        private int[] _rDist;
        private int[] _rDays;
        private int[] _rRisk;
        private int _traderCount;
        private int[] _tStart;
        private int[] _tOffer;
        private int[] _tWant;
        private ulong _geometry;

        private ExternalState _st;

        public ExternalModel(ulong seed, ExternalParams parameters, TerrainData terrain, SpatialModel spatial, int centerX, int centerY, PopulationModel population,
            NeedsModel needs, HealthModel health, ClimateModel climate, ResourceModel resources, RecordsModel records, LifecycleModel lifecycle, NormModel norms)
        {
            if (parameters == null) throw new ArgumentNullException("parameters");
            if (terrain == null) throw new ArgumentNullException("terrain");
            if (spatial == null) throw new ArgumentNullException("spatial");
            if (population == null) throw new ArgumentNullException("population");
            if (needs == null) throw new ArgumentNullException("needs");
            if (health == null) throw new ArgumentNullException("health");
            if (climate == null) throw new ArgumentNullException("climate");
            if (resources == null) throw new ArgumentNullException("resources");
            if (records == null) throw new ArgumentNullException("records");
            if (lifecycle == null) throw new ArgumentNullException("lifecycle");
            if (norms == null) throw new ArgumentNullException("norms");
            parameters.Validate();
            if (!resources.HasContainers) throw new ArgumentException("外部世界需要带容器的扩展资源状态（S5）");
            _seed = seed;
            _p = parameters;
            _terrain = terrain;
            _spatial = spatial;
            _pop = population;
            _needs = needs;
            _health = health;
            _climate = climate;
            _res = resources;
            _records = records;
            _life = lifecycle;
            _norms = norms;
            _width = terrain.Width;
            _height = terrain.Height;
            _center = centerY * _width + centerX;
            _persons = population.PersonCount;
            _skills = population.SkillCount;
            BuildSites();
            BuildRoutes();
            BuildTraders();
            ComputeGeometryDigest();
            _st = NewState();
            ResetDynamic(_st);
        }

        /// <summary>K4（DD-014）：新家户的外部世界状态 = 开局初值（Pref = -1、LastLeave = -1、其余 0）。</summary>
        void IHouseholdState.OnHouseholdCreated(int householdId)
        {
            _st.AddHousehold(householdId);
        }

        void IHouseholdState.OnMemberMoved(int personId, int from, int to) { } // 家户历史（救急、迁出记录）不搬

        private ExternalState NewState()
        {
            return new ExternalState(_siteCount, _routeCount, _persons, _households, _traderCount, _skills, _p.MaxTotal);
        }

        public ExternalParams Parameters { get { return _p; } }

        private int H(int stream, long key, long key2, int bound)
        {
            return Rng.Roll(_seed, RngDomain.External, (long)stream * 100000000L + key, key2, bound);
        }

        private static int Clamp(long v, int lo, int hi) { return v < lo ? lo : (v > hi ? hi : (int)v); }
        private static int Abs(int v) { return v < 0 ? -v : v; }

        // ===================================================================
        //  站点生成
        // ===================================================================

        private static bool Compatible(int type, int cls)
        {
            if (cls == TerrainClass.River) return false;
            if (type == SiteType.Farm) return cls == TerrainClass.Floodplain || cls == TerrainClass.Terrace;
            if (type == SiteType.WaterWorks) return cls == TerrainClass.Floodplain || cls == TerrainClass.Terrace || cls == TerrainClass.Hills;
            return true;
        }

        private static readonly int[] FarmReasons = new int[] { AbandonReason.SoilExhaustion, AbandonReason.Flood, AbandonReason.Famine };
        private static readonly int[] SettlementReasons = new int[] { AbandonReason.Disease, AbandonReason.Famine, AbandonReason.Flood };
        private static readonly int[] WaterReasons = new int[] { AbandonReason.WaterFailure, AbandonReason.Flood, AbandonReason.Disease };
        private static readonly int[] FarmPools = new int[] { ResourceKind.Fiber, ResourceKind.Timber, ResourceKind.Clay };
        private static readonly int[] SettlementPools = new int[] { ResourceKind.Lumber, ResourceKind.Stone, ResourceKind.Tools };
        private static readonly int[] WaterPools = new int[] { ResourceKind.Stone, ResourceKind.Clay, ResourceKind.Timber };

        private void BuildSites()
        {
            int cells = _width * _height;
            bool[] blocked = new bool[cells];
            for (int h = 1; h <= _spatial.HouseholdCount; h++) if (_spatial.HasHome(h)) blocked[_spatial.HomeCell(h)] = true;
            int[] cand = new int[cells];
            ulong[] keys = new ulong[cells];
            int n = 0;
            for (int c = 0; c < cells; c++)
            {
                if (blocked[c] || _terrain.River[c]) continue;
                int d = GridMetric.Distance(_width, _center, c);
                if (d < _p.MinDistance || d > _p.MaxDistance) continue;
                cand[n] = c;
                keys[n] = ((Rng.Hash(_seed, RngDomain.External, (long)StSitePick * 100000000L + c, 0) >> 12) << 12) | (ulong)(uint)c;
                n++;
            }
            Array.Sort(keys, cand, 0, n);
            int target = _p.SiteCountMin + H(StSitePick, 999999, 0, _p.SiteCountMax - _p.SiteCountMin + 1);
            int[] picked = new int[ExternalState.MaxSites];
            int count = 0;
            for (int spacing = _p.Spacing; spacing >= 1; spacing--)
            {
                count = 0;
                for (int i = 0; i < n && count < target; i++)
                {
                    bool ok = true;
                    for (int j = 0; j < count; j++)
                    {
                        if (GridMetric.Distance(_width, cand[i], picked[j]) < spacing) { ok = false; break; }
                    }
                    if (!ok) continue;
                    picked[count++] = cand[i];
                }
                if (count >= target) break;
            }
            if (count < _p.SiteCountMin) throw new InvalidOperationException("世界里放不下足够的外部站点: " + count);

            // 稳定编号：按（到聚落的距离，格号）升序
            for (int i = 1; i < count; i++)
            {
                int c = picked[i];
                int d = GridMetric.Distance(_width, _center, c);
                int j = i - 1;
                while (j >= 0)
                {
                    int dj = GridMetric.Distance(_width, _center, picked[j]);
                    if (dj > d || (dj == d && picked[j] > c)) { picked[j + 1] = picked[j]; j--; }
                    else break;
                }
                picked[j + 1] = c;
            }

            _siteCount = count;
            _sType = new int[count];
            _sCell = new int[count];
            _sDist = new int[count];
            _sAge = new int[count];
            _sReason = new int[count];
            _sCond = new int[count];
            _sPoolKind = new int[count * ExternalState.Pools];
            _sPoolInit = new int[count * ExternalState.Pools];
            _sSeedInit = new int[count];
            _sSeedCrop = new int[count];
            _sSeedVigor = new int[count];
            _sPracticeType = new int[count];
            _sWaterBad = new bool[count];
            _sResident = new int[count * SiteClaim.Count];

            int[] typeCount = new int[SiteType.Count];
            for (int i = 0; i < count; i++)
            {
                _sCell[i] = picked[i];
                _sDist[i] = GridMetric.Distance(_width, _center, picked[i]);
                int cls = _terrain.Cls[picked[i]];
                int t = H(StSiteType, i, 0, SiteType.Count);
                for (int r = 0; r < SiteType.Count; r++)
                {
                    int cand2 = (t + r) % SiteType.Count;
                    if (Compatible(cand2, cls)) { t = cand2; break; }
                }
                _sType[i] = t;
                typeCount[t]++;
            }
            // 三种类型尽量都出现：缺哪种，就从数量最多且地形允许的站点里改
            for (int want = 0; want < SiteType.Count; want++)
            {
                if (typeCount[want] > 0 || count < SiteType.Count) continue;
                for (int i = count - 1; i >= 0; i--)
                {
                    if (typeCount[_sType[i]] <= 1 || !Compatible(want, _terrain.Cls[_sCell[i]])) continue;
                    typeCount[_sType[i]]--;
                    _sType[i] = want;
                    typeCount[want]++;
                    break;
                }
            }

            for (int i = 0; i < count; i++)
            {
                int type = _sType[i];
                _sAge[i] = _p.AgeMinYears + H(StSiteAttr, i * 64 + 0, 0, _p.AgeMaxYears - _p.AgeMinYears + 1);
                int[] reasons = type == SiteType.Farm ? FarmReasons : (type == SiteType.Settlement ? SettlementReasons : WaterReasons);
                _sReason[i] = reasons[H(StSiteAttr, i * 64 + 1, 0, 3)];
                _sCond[i] = _p.ConditionMin + H(StSiteAttr, i * 64 + 2, 0, _p.ConditionMax - _p.ConditionMin + 1);
                int[] pools = type == SiteType.Farm ? FarmPools : (type == SiteType.Settlement ? SettlementPools : WaterPools);
                for (int k = 0; k < ExternalState.Pools; k++)
                {
                    _sPoolKind[i * ExternalState.Pools + k] = pools[k];
                    _sPoolInit[i * ExternalState.Pools + k] = _p.PoolMin + H(StSiteAttr, i * 64 + 3 + k, 0, _p.PoolMax - _p.PoolMin + 1);
                }
                if (H(StSiteAttr, i * 64 + 6, 0, 1000) < _p.SeedSitePermille)
                    _sSeedInit[i] = _p.SeedQtyMin + H(StSiteAttr, i * 64 + 7, 0, _p.SeedQtyMax - _p.SeedQtyMin + 1);
                _sSeedCrop[i] = H(StSiteAttr, i * 64 + 8, 0, AgricultureParams.CropCount);
                _sSeedVigor[i] = _p.VigorMin + H(StSiteAttr, i * 64 + 9, 0, _p.VigorMax - _p.VigorMin + 1);
                _sPracticeType[i] = -1;
                if (H(StSiteAttr, i * 64 + 10, 0, 1000) < _p.PracticeSitePermille)
                    _sPracticeType[i] = type == SiteType.Farm ? NormType.Work : (type == SiteType.Settlement ? NormType.Safety : NormType.Seasonal);
                _sWaterBad[i] = _sCond[i] < _p.WaterBad || _sReason[i] == AbandonReason.WaterFailure || _sReason[i] == AbandonReason.Disease;
                // 居民传闻：与真相有偏差，且之后不再更新
                int noise = _p.ResidentNoise;
                _sResident[i * SiteClaim.Count + SiteClaim.Hazard] = Clamp(InitialHazard(i) + H(StSiteAttr, i * 64 + 11, 0, 2 * noise + 1) - noise, 0, 1000);
                _sResident[i * SiteClaim.Count + SiteClaim.Condition] = Clamp(_sCond[i] + H(StSiteAttr, i * 64 + 12, 0, 2 * noise + 1) - noise, 0, 1000);
                _sResident[i * SiteClaim.Count + SiteClaim.Richness] = Clamp(1000 - H(StSiteAttr, i * 64 + 13, 0, noise + 1), 0, 1000);
                int guess = H(StSiteAttr, i * 64 + 14, 0, 1000) < 500 ? _sReason[i] : H(StSiteAttr, i * 64 + 15, 0, AbandonReason.Count);
                _sResident[i * SiteClaim.Count + SiteClaim.Reason] = guess * 250;
            }
        }

        private int InitialHazard(int i)
        {
            long v = (_sWaterBad[i] ? 400 : 0) + (1000 - _sCond[i]) / 3 + (_sReason[i] == AbandonReason.Disease ? 300 : 0);
            return Clamp(v, 0, 1000);
        }

        private void BuildRoutes()
        {
            int cap = ExternalState.MaxRoutes;
            int[] a = new int[cap];
            int[] b = new int[cap];
            int n = 0;
            for (int i = 0; i < _siteCount; i++) { a[n] = 0; b[n] = i + 1; n++; }
            for (int i = 0; i < _siteCount; i++)
            {
                for (int j = i + 1; j < _siteCount && n < cap; j++)
                {
                    if (GridMetric.Distance(_width, _sCell[i], _sCell[j]) <= _p.LinkMaxDistance) { a[n] = i + 1; b[n] = j + 1; n++; }
                }
            }
            _routeCount = n;
            _rA = new int[n];
            _rB = new int[n];
            _rDist = new int[n];
            _rDays = new int[n];
            _rRisk = new int[n];
            for (int r = 0; r < n; r++)
            {
                _rA[r] = a[r];
                _rB[r] = b[r];
                int c0 = a[r] == 0 ? _center : _sCell[a[r] - 1];
                int c1 = _sCell[b[r] - 1];
                int d = GridMetric.Distance(_width, c0, c1);
                _rDist[r] = d;
                _rDays[r] = Math.Max(1, (d * _p.TenthDaysPerCell + 9) / 10);
                int x0 = c0 % _width, y0 = c0 / _width, x1 = c1 % _width, y1 = c1 / _width;
                long risk = 0;
                for (int t = 1; t < d; t++)
                {
                    int x = (x0 * (d - t) + x1 * t) / d;
                    int y = (y0 * (d - t) + y1 * t) / d;
                    int cell = y * _width + x;
                    if (_terrain.River[cell]) risk += _p.RiskRiver;
                    else if (_terrain.Cls[cell] == TerrainClass.Hills) risk += _p.RiskHills;
                    else if (_terrain.Cls[cell] == TerrainClass.Forest) risk += _p.RiskForest;
                }
                _rRisk[r] = Clamp(risk, 0, _p.RiskCap);
            }
        }

        private void BuildTraders()
        {
            _traderCount = _p.TraderCount;
            _tStart = new int[_traderCount];
            _tOffer = new int[_traderCount];
            _tWant = new int[_traderCount];
            for (int t = 0; t < _traderCount; t++)
            {
                int jitter = _p.VisitJitter > 0 ? H(StTrader, t * 64, 0, _p.VisitJitter + 1) : 0;
                _tStart[t] = (t * _p.VisitSpacing + 10 + jitter) % ModelConstants.Days;
                int offer = 0;
                int placed = 0;
                int step = 0;
                while (placed < _p.OfferKinds)
                {
                    int kind = H(StTrader, t * 64 + 1, step, ExternalState.Kinds);
                    step++;
                    if ((offer & (1 << kind)) != 0) continue;
                    offer |= 1 << kind;
                    placed++;
                }
                int want = 0;
                placed = 0;
                step = 0;
                while (placed < _p.WantKinds)
                {
                    int kind = H(StTrader, t * 64 + 2, step, ExternalState.Kinds);
                    step++;
                    if ((want & (1 << kind)) != 0 || (offer & (1 << kind)) != 0) continue;
                    want |= 1 << kind;
                    placed++;
                    if (step > 200) break;
                }
                _tOffer[t] = offer;
                _tWant[t] = want;
            }
        }

        private void ComputeGeometryDigest()
        {
            HashSerializer h = new HashSerializer();
            int v = _siteCount; h.Serialize(ref v);
            for (int i = 0; i < _siteCount; i++)
            {
                v = _sType[i]; h.Serialize(ref v);
                v = _sCell[i]; h.Serialize(ref v);
                v = _sReason[i]; h.Serialize(ref v);
                v = _sCond[i]; h.Serialize(ref v);
                v = _sSeedInit[i]; h.Serialize(ref v);
                v = _sPracticeType[i]; h.Serialize(ref v);
                for (int k = 0; k < ExternalState.Pools; k++) { v = _sPoolInit[i * ExternalState.Pools + k]; h.Serialize(ref v); }
            }
            v = _routeCount; h.Serialize(ref v);
            for (int r = 0; r < _routeCount; r++)
            {
                v = _rA[r]; h.Serialize(ref v);
                v = _rB[r]; h.Serialize(ref v);
                v = _rDist[r]; h.Serialize(ref v);
                v = _rRisk[r]; h.Serialize(ref v);
            }
            for (int t = 0; t < _traderCount; t++)
            {
                v = _tStart[t]; h.Serialize(ref v);
                v = _tOffer[t]; h.Serialize(ref v);
                v = _tWant[t]; h.Serialize(ref v);
            }
            _geometry = h.Hash;
        }

        private void ResetDynamic(ExternalState st)
        {
            for (int i = 0; i < _siteCount; i++)
            {
                st.SiteState[i] = i < _p.InitiallyKnown ? ExternalSiteState.Known : ExternalSiteState.Unknown;
                for (int k = 0; k < ExternalState.Pools; k++) st.SitePool[i * ExternalState.Pools + k] = _sPoolInit[i * ExternalState.Pools + k];
                st.SiteSeedRem[i] = _sSeedInit[i];
                st.SitePractice[i] = 0;
            }
            for (int r = 0; r < _routeCount; r++)
            {
                st.RouteFam[r] = 0;
                st.RouteKnown[r] = (_rA[r] == 0 && _rB[r] - 1 < _p.InitiallyKnown) ? 1 : 0;
            }
            for (int t = 0; t < _traderCount; t++)
            {
                st.T[ExternalState.TRelation][t] = _p.RelationStart;
                st.T[ExternalState.TDepart][t] = -1;
                st.T[ExternalState.TArrive][t] = -1;
            }
            for (int h = 0; h < _households; h++) st.LastLeave[h] = -1;
        }

        // ===================================================================
        //  站点与路线访问
        // ===================================================================

        public int SiteCount { get { return _siteCount; } }
        public int RouteCount { get { return _routeCount; } }
        public int TraderCount { get { return _traderCount; } }
        public ulong GeometryDigest { get { return _geometry; } }
        public bool ValidSite(int site) { return site >= 1 && site <= _siteCount; }
        public bool ValidRoute(int route) { return route >= 1 && route <= _routeCount; }

        private int S(int site)
        {
            if (site < 1 || site > _siteCount) throw new ArgumentOutOfRangeException("site");
            return site - 1;
        }

        private int Rt(int route)
        {
            if (route < 1 || route > _routeCount) throw new ArgumentOutOfRangeException("route");
            return route - 1;
        }

        public int SiteTypeOf(int site) { return _sType[S(site)]; }
        public int SiteCellOf(int site) { return _sCell[S(site)]; }
        public int SiteX(int site) { return _sCell[S(site)] % _width; }
        public int SiteY(int site) { return _sCell[S(site)] / _width; }
        public int SiteDistance(int site) { return _sDist[S(site)]; }
        public int SiteAgeYears(int site) { return _sAge[S(site)]; }
        public int SiteReason(int site) { return _sReason[S(site)]; }
        public int SiteCondition(int site) { return _sCond[S(site)]; }
        public bool SiteWaterBad(int site) { return _sWaterBad[S(site)]; }
        public int SiteState(int site) { return _st.SiteState[S(site)]; }
        public int SiteVisits(int site) { return _st.SiteVisits[S(site)]; }
        public int SiteSuccesses(int site) { return _st.SiteSuccesses[S(site)]; }
        public int PoolKind(int site, int slot) { CheckSlot(slot); return _sPoolKind[S(site) * ExternalState.Pools + slot]; }
        public int PoolInitial(int site, int slot) { CheckSlot(slot); return _sPoolInit[S(site) * ExternalState.Pools + slot]; }
        public int PoolRemaining(int site, int slot) { CheckSlot(slot); return _st.SitePool[S(site) * ExternalState.Pools + slot]; }
        public int SeedInitial(int site) { return _sSeedInit[S(site)]; }
        public int SeedRemaining(int site) { return _st.SiteSeedRem[S(site)]; }
        public int SeedCrop(int site) { return _sSeedCrop[S(site)]; }
        public int SeedVigor(int site) { return _sSeedVigor[S(site)]; }
        public int PracticeTypeAt(int site) { return _sPracticeType[S(site)]; }
        public bool PracticeTaken(int site) { return _st.SitePractice[S(site)] == 1; }
        public bool Inspected(int site) { return _st.SiteInspected[S(site)] == 1; }
        public bool IsKnownSite(int site) { return _st.SiteState[S(site)] != ExternalSiteState.Unknown; }

        private static void CheckSlot(int slot)
        {
            if (slot < 0 || slot >= ExternalState.Pools) throw new ArgumentOutOfRangeException("slot");
        }

        /// <summary>丰度真相：剩余资源占初始资源的千分比。</summary>
        public int Richness(int site)
        {
            int i = S(site);
            long init = 0, rem = 0;
            for (int k = 0; k < ExternalState.Pools; k++)
            {
                init += _sPoolInit[i * ExternalState.Pools + k];
                rem += _st.SitePool[i * ExternalState.Pools + k];
            }
            return init == 0 ? 0 : (int)(rem * 1000 / init);
        }

        /// <summary>某件事实的真相（真相层）。</summary>
        public int TruthOf(int site, int claim)
        {
            int i = S(site);
            if (!SiteClaim.IsValid(claim)) throw new ArgumentOutOfRangeException("claim");
            if (claim == SiteClaim.Hazard) return InitialHazard(i);
            if (claim == SiteClaim.Condition) return _sCond[i];
            if (claim == SiteClaim.Richness) return Richness(site);
            return _sReason[i] * 250;
        }

        public int ResidentOf(int site, int claim)
        {
            int i = S(site);
            if (!SiteClaim.IsValid(claim)) throw new ArgumentOutOfRangeException("claim");
            return _sResident[i * SiteClaim.Count + claim];
        }

        public int KnownOf(int site, int claim)
        {
            int i = S(site);
            if (!SiteClaim.IsValid(claim)) throw new ArgumentOutOfRangeException("claim");
            return _st.Known[i * SiteClaim.Count + claim];
        }

        public int ConfidenceOf(int site, int claim)
        {
            int i = S(site);
            if (!SiteClaim.IsValid(claim)) throw new ArgumentOutOfRangeException("claim");
            return _st.Conf[i * SiteClaim.Count + claim];
        }

        public int KnownDayOf(int site, int claim)
        {
            int i = S(site);
            if (!SiteClaim.IsValid(claim)) throw new ArgumentOutOfRangeException("claim");
            return _st.KnownDay[i * SiteClaim.Count + claim];
        }

        public int ResidentKnownOf(int site, int claim)
        {
            int i = S(site);
            if (!SiteClaim.IsValid(claim)) throw new ArgumentOutOfRangeException("claim");
            return _st.ResidentKnown[i * SiteClaim.Count + claim];
        }

        public int RouteA(int route) { return _rA[Rt(route)]; }
        public int RouteB(int route) { return _rB[Rt(route)]; }
        public int RouteDistance(int route) { return _rDist[Rt(route)]; }
        public int RouteDays(int route) { return _rDays[Rt(route)]; }
        public int RouteRisk(int route) { return _rRisk[Rt(route)]; }
        public int RouteFamiliarity(int route) { return _st.RouteFam[Rt(route)]; }
        public bool RouteKnown(int route) { return _st.RouteKnown[Rt(route)] == 1; }

        /// <summary>聚落到站点的路线编号（稳定：站点 i 的路线就是 i）。</summary>
        public int RouteToSite(int site) { S(site); return site; }

        /// <summary>按熟悉度折算的实际单程天数：越陌生，实际越可能比估计更久。</summary>
        public int ActualDays(int route)
        {
            int r = Rt(route);
            long extra = (long)_p.Uncertainty * (1000 - _st.RouteFam[r]) / 1000;
            long days = ((long)_rDays[r] * (1000 + extra) + 999) / 1000;
            return (int)Math.Max(1, days);
        }

        public int PolicyLevel { get { return _st.Policy; } }
        public int ProcessedDays { get { return _st.ProcessedDays; } }
        public int Rejected { get { return _st.Rejected; } }
        public int CancelledMissions { get { return _st.Cancelled; } }
        public int DroppedRecords { get { return _st.Dropped; } }
        public int ShortageStreak { get { return _st.ShortageStreak; } }

        // ===================================================================
        //  知情与证据（认知差：真相 / 玩家已知 / 居民版本）
        // ===================================================================

        public int EvidenceCount { get { return _st.EvidenceCount; } }
        public int EvidenceSite(int i) { CheckEv(i); return _st.Ev[ExternalState.ESite][i]; }
        public int EvidenceClaim(int i) { CheckEv(i); return _st.Ev[ExternalState.EClaim][i]; }
        public int EvidenceDay(int i) { CheckEv(i); return _st.Ev[ExternalState.EDay][i]; }
        public int EvidenceEvent(int i) { CheckEv(i); return _st.Ev[ExternalState.EEvent][i]; }
        public int EvidenceOutcomeAt(int i) { CheckEv(i); return _st.Ev[ExternalState.EOutcome][i]; }
        public int EvidenceMeasured(int i) { CheckEv(i); return _st.Ev[ExternalState.EMeasured][i]; }
        public int EvidenceConfidence(int i) { CheckEv(i); return _st.Ev[ExternalState.EConf][i]; }

        private void CheckEv(int i)
        {
            if (i < 0 || i >= _st.EvidenceCount) throw new ArgumentOutOfRangeException("i");
        }

        private void AppendEvidence(int site, int claim, int day, int eventId, int outcome, int measured, int conf)
        {
            if (_st.EvidenceCount >= ExternalState.MaxEvidence) { _st.Dropped++; return; }
            int i = _st.EvidenceCount++;
            _st.Ev[ExternalState.ESite][i] = site;
            _st.Ev[ExternalState.EClaim][i] = claim;
            _st.Ev[ExternalState.EDay][i] = day;
            _st.Ev[ExternalState.EEvent][i] = eventId;
            _st.Ev[ExternalState.EOutcome][i] = outcome;
            _st.Ev[ExternalState.EMeasured][i] = measured;
            _st.Ev[ExternalState.EConf][i] = conf;
        }

        /// <summary>
        /// 一次观察：以质量 quality（0 到 1000）测一件事实。测得值 = 真相加上随质量缩小的偏差；
        /// 玩家原先不知道则建立知情（加强），已知且相符则确认，已知但相差很大则纠正。分类事实（废弃原因）质量不够时测不出来。
        /// 返回证据结果，没有产生证据返回 -1。
        /// </summary>
        internal int Observe(int site, int claim, int quality, int day, int eventId)
        {
            int i = S(site);
            if (quality <= 0) return -1;
            if (quality > 1000) quality = 1000;
            int truth = TruthOf(site, claim);
            int measured;
            if (claim == SiteClaim.Reason)
            {
                if (quality < _p.QualityPartial) return -1;
                measured = truth;
            }
            else
            {
                int err = (1000 - quality) * _p.ResidentNoise / 1000;
                int noise = err == 0 ? 0 : H(StObserve, (long)i * 8 + claim, _st.EvidenceCount, 2 * err + 1) - err;
                measured = Clamp((long)truth + noise, 0, 1000);
            }
            int at = i * SiteClaim.Count + claim;
            int known = _st.Known[at];
            int outcome;
            bool agree = claim == SiteClaim.Reason ? known == measured : Abs(known - measured) < _p.GapThreshold;
            if (known < 0)
            {
                _st.Known[at] = measured;
                _st.Conf[at] = Math.Min(_p.ConfidenceCap, quality);
                outcome = EvidenceOutcome.Strengthen;
            }
            else if (agree)
            {
                int conf = _st.Conf[at];
                _st.Conf[at] = Math.Min(_p.ConfidenceCap, conf + (int)((long)quality * (1000 - conf) / 2000) + 1);
                if (quality >= conf) _st.Known[at] = measured;
                outcome = EvidenceOutcome.Confirm;
            }
            else
            {
                _st.Known[at] = measured;
                _st.Conf[at] = Math.Min(_p.ConfidenceCap, quality);
                outcome = EvidenceOutcome.Correct;
            }
            _st.KnownDay[at] = day;
            AppendEvidence(site, claim, day, eventId, outcome, measured, _st.Conf[at]);
            return outcome;
        }

        /// <summary>削弱：失败或撤退说明原来的印象靠不住。只对已知的事实生效。</summary>
        internal bool Weaken(int site, int claim, int day, int eventId)
        {
            int i = S(site);
            int at = i * SiteClaim.Count + claim;
            if (_st.Known[at] < 0 || _st.Conf[at] <= 0) return false;
            int conf = _st.Conf[at] - _p.WeakenStep;
            _st.Conf[at] = conf < 0 ? 0 : conf;
            AppendEvidence(site, claim, day, eventId, EvidenceOutcome.Weaken, _st.Known[at], _st.Conf[at]);
            return true;
        }

        /// <summary>查阅记录并询问居民：站点必须已知。居民的传闻被记下；还不知道的事实以低置信度先记成传闻。每个站点只有一次。</summary>
        internal bool InspectSite(int site, int day)
        {
            if (!ValidSite(site) || _st.SiteState[site - 1] == ExternalSiteState.Unknown || _st.SiteInspected[site - 1] == 1) { _st.Rejected++; return false; }
            int i = site - 1;
            _st.SiteInspected[i] = 1;
            for (int c = 0; c < SiteClaim.Count; c++)
            {
                int at = i * SiteClaim.Count + c;
                _st.ResidentKnown[at] = _sResident[at];
                if (_st.Known[at] < 0)
                {
                    _st.Known[at] = _sResident[at];
                    _st.Conf[at] = Math.Min(_p.ConfidenceCap, _p.QualityFailure);
                    _st.KnownDay[at] = day;
                    AppendEvidence(site, c, day, 0, EvidenceOutcome.Strengthen, _sResident[at], _st.Conf[at]);
                }
            }
            return true;
        }

        private void RevealSite(int site)
        {
            int i = site - 1;
            if (_st.SiteState[i] == ExternalSiteState.Unknown) _st.SiteState[i] = ExternalSiteState.Known;
        }

        // ===================================================================
        //  摘要与存档
        // ===================================================================

        public ulong Digest()
        {
            HashSerializer hasher = new HashSerializer();
            Serialize(hasher);
            return hasher.Hash;
        }

        /// <summary>对称序列化。读模式：在全新状态上读入并校验，通过后整体替换；任何异常都不改变现有状态。</summary>
        public void Serialize(ISerializer s)
        {
            int lo = unchecked((int)(_geometry & 0xFFFFFFFFUL));
            int hi = unchecked((int)(_geometry >> 32));
            if (!s.IsReading)
            {
                _st.Serialize(s, lo, hi);
                return;
            }
            ExternalState fresh = NewState();
            ResetDynamic(fresh);
            fresh.Serialize(s, lo, hi);
            Validate(fresh);
            _st = fresh;
        }

        private static void Bad(string what)
        {
            throw new InvalidDataException("外部世界存档非法: " + what);
        }

        private static void Check(bool ok, string what)
        {
            if (!ok) Bad(what);
        }

        private void Validate(ExternalState st)
        {
            int events = _records.Log.Count;
            Check(st.ProcessedDays >= 0 && st.Rejected >= 0 && st.Cancelled >= 0 && st.Dropped >= 0, "计数为负");
            Check(st.Policy >= 0 && st.Policy <= 2, "政策档位");
            Check(st.ShortageStreak >= 0 && st.LeaveYear >= 0 && st.LeavesThisYear >= 0, "迁出计数");
            Check(st.NextGroup >= 1, "来访者组号");
            for (int i = 0; i < _siteCount; i++)
            {
                Check(st.SiteState[i] >= 0 && st.SiteState[i] < ExternalSiteState.Count, "站点状态");
                Check(st.SiteVisits[i] >= 0 && st.SiteSuccesses[i] >= 0 && st.SiteSuccesses[i] <= st.SiteVisits[i], "站点访问次数");
                Check(st.SiteSeedRem[i] >= 0 && st.SiteSeedRem[i] <= _sSeedInit[i], "站点种子余量");
                Check(st.SitePractice[i] == 0 || st.SitePractice[i] == 1, "站点做法标志");
                Check(st.SiteInspected[i] == 0 || st.SiteInspected[i] == 1, "站点查阅标志");
                for (int k = 0; k < ExternalState.Pools; k++)
                    Check(st.SitePool[i * ExternalState.Pools + k] >= 0 && st.SitePool[i * ExternalState.Pools + k] <= _sPoolInit[i * ExternalState.Pools + k], "站点资源余量");
                if (st.SiteState[i] == ExternalSiteState.Unknown)
                    for (int c = 0; c < SiteClaim.Count; c++) Check(st.Known[i * SiteClaim.Count + c] == -1 && st.Conf[i * SiteClaim.Count + c] == 0, "未知站点带有知情");
                for (int c = 0; c < SiteClaim.Count; c++)
                {
                    int at = i * SiteClaim.Count + c;
                    Check(st.Known[at] >= -1 && st.Known[at] <= 1000, "已知值");
                    Check(st.Conf[at] >= 0 && st.Conf[at] <= 1000, "置信度");
                    Check((st.Known[at] == -1) == (st.Conf[at] == 0 && st.KnownDay[at] == 0), "已知值与置信度不一致");
                    Check(st.KnownDay[at] >= 0, "知情日期");
                    Check(st.ResidentKnown[at] == -1 || st.ResidentKnown[at] == _sResident[at], "居民传闻与世界不一致");
                    Check((st.ResidentKnown[at] != -1) == (st.SiteInspected[i] == 1), "传闻与查阅标志不一致");
                }
            }
            for (int r = 0; r < _routeCount; r++)
            {
                Check(st.RouteFam[r] >= 0 && st.RouteFam[r] <= 1000, "路线熟悉度");
                Check(st.RouteKnown[r] == 0 || st.RouteKnown[r] == 1, "路线已知标志");
                if (st.RouteFam[r] > 0) Check(st.RouteKnown[r] == 1, "未知路线带有熟悉度");
            }
            ValidateMissions(st, events);
            for (int i = 0; i < st.EvidenceCount; i++)
            {
                int site = st.Ev[ExternalState.ESite][i];
                Check(site >= 1 && site <= _siteCount, "证据站点");
                Check(st.Ev[ExternalState.EClaim][i] >= 0 && st.Ev[ExternalState.EClaim][i] < SiteClaim.Count, "证据事实");
                Check(st.Ev[ExternalState.EOutcome][i] >= 0 && st.Ev[ExternalState.EOutcome][i] < EvidenceOutcome.Count, "证据结果");
                Check(st.Ev[ExternalState.EEvent][i] >= 0 && st.Ev[ExternalState.EEvent][i] <= events, "证据事件");
                Check(st.Ev[ExternalState.EMeasured][i] >= 0 && st.Ev[ExternalState.EMeasured][i] <= 1000, "证据测得值");
                Check(st.Ev[ExternalState.EConf][i] >= 0 && st.Ev[ExternalState.EConf][i] <= 1000, "证据置信度");
                Check(st.Ev[ExternalState.EDay][i] >= 0 && (i == 0 || st.Ev[ExternalState.EDay][i] >= st.Ev[ExternalState.EDay][i - 1]), "证据日期");
            }
            ValidatePeople(st, events);
            ValidateTradeAndPractice(st, events);
        }
    }

    /// <summary>站点探索状态（对外的同名常量组，避免与模型方法 SiteState 重名）。</summary>
    public static class ExternalSiteState
    {
        public const int Unknown = 0;
        public const int Known = 1;
        public const int Visited = 2;
        public const int Explored = 3;
        public const int Exhausted = 4;
        public const int Count = 5;
    }

    internal static class ModelConstants
    {
        public const int Days = 360;
    }
}
