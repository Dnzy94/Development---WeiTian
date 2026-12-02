using System;
using Colony.Core.Population;
using Colony.Core.Spatial;

namespace Colony.Core.Construction
{
    /// <summary>住宅的来源。</summary>
    public static class HouseOrigin
    {
        /// <summary>开局住宅：开局家户的住所（空间模型的住所格）。</summary>
        public const int Initial = 1;
        /// <summary>玩家通过建造系统建成的住宅（工地 Complete）。</summary>
        public const int Built = 2;
    }

    /// <summary>
    /// 住宅（C2.2A，DD-009，ADR-0049）：住房容量、住宅登记、家户占用与"住房不足"状态。
    /// 全部从现有状态确定性推导，没有自己的存档状态（不会与建造、空间、人口不一致）：
    /// - 开局住宅：每个家户 h 一间，位置 = 空间模型的住所格，容量 = InitialHomeCapacity；居住者 = 家户 h（家户没有在世成员时空置）。
    ///   开局住宅不是建造工地，所以不会与建造系统重复计算。
    /// - 建成住宅：建造登记表里状态为 Complete、类型有 HousingCapacity 的工地；未完成（含暂停）与取消的工地不算。
    ///   现在没有新家户，所以建成住宅都是空置的（分户待实现，见 DD-009）。
    /// - 顺序：开局住宅按家户 ID，之后建成住宅按工地 ID（稳定、确定）。
    /// - 超员：家户在世人数 &gt; 其住宅容量。只报告状态，不影响出生、死亡或任何其他系统。
    /// </summary>
    public sealed class HousingModel
    {
        private readonly ConstructionModel _construction;
        private readonly SpatialModel _spatial;
        private readonly PopulationModel _pop;

        private int _count;
        private int[] _origin = new int[0];
        private int[] _ref = new int[0];       // 开局住宅：家户 ID；建成住宅：工地 ID
        private int[] _cell = new int[0];
        private int[] _capacity = new int[0];
        private int[] _occupant = new int[0];  // 家户 ID，0 = 空置
        private int[] _residents = new int[0];
        private int[] _homeOf = new int[0];    // 家户 → 住宅下标 + 1（0 = 没有住宅）

        public HousingModel(ConstructionModel construction, SpatialModel spatial, PopulationModel population)
        {
            if (construction == null) throw new ArgumentNullException("construction");
            if (spatial == null) throw new ArgumentNullException("spatial");
            if (population == null) throw new ArgumentNullException("population");
            _construction = construction;
            _spatial = spatial;
            _pop = population;
        }

        /// <summary>按当前的建造、空间与人口状态重算（只读；不改变任何模拟状态）。</summary>
        public void Refresh()
        {
            ConstructionParams p = _construction.Parameters;
            int households = _pop.HouseholdCount;
            int initial = _spatial.InitialHouseholdCount; // K4：开局住宅只属于开局家户；新建的家户默认没有住宅
            int n = initial;
            for (int s = 1; s <= _construction.SiteCount; s++)
                if (_construction.SiteState(s) == ConstructionState.Complete && p.IsHousing(_construction.SiteDef(s))) n++;
            _count = n;
            _origin = new int[n];
            _ref = new int[n];
            _cell = new int[n];
            _capacity = new int[n];
            _occupant = new int[n];
            _residents = new int[n];
            _homeOf = new int[households + 1];
            int i = 0;
            for (int h = 1; h <= initial; h++, i++)
            {
                _origin[i] = HouseOrigin.Initial;
                _ref[i] = h;
                _cell[i] = _spatial.HomeCell(h);
                _capacity[i] = p.InitialHomeCapacity;
                int alive = AliveMembers(h);
                if (alive > 0)
                {
                    _occupant[i] = h;
                    _residents[i] = alive;
                    _homeOf[h] = i + 1;
                }
            }
            for (int s = 1; s <= _construction.SiteCount; s++)
            {
                if (_construction.SiteState(s) != ConstructionState.Complete || !p.IsHousing(_construction.SiteDef(s))) continue;
                _origin[i] = HouseOrigin.Built;
                _ref[i] = s;
                _cell[i] = _construction.SiteCell(s);
                _capacity[i] = p.HousingCapacity[_construction.SiteDef(s)];
                i++;
            }
            _unhoused = 0;
            for (int h = initial + 1; h <= households; h++) if (_homeOf[h] == 0) _unhoused += AliveMembers(h); // K4：没有住宅的家户成员
        }

        private int _unhoused;

        /// <summary>K4：住在没有住宅的家户里的在世居民数（新建家户在 K5 入住之前）。</summary>
        public int UnhousedResidents { get { return _unhoused; } }

        private int AliveMembers(int household)
        {
            int alive = 0;
            int members = _pop.HouseholdMemberCount(household);
            for (int m = 0; m < members; m++) if (_pop.IsAlive(_pop.HouseholdMemberAt(household, m))) alive++;
            return alive;
        }

        private void Check(int house)
        {
            if (house < 0 || house >= _count) throw new ArgumentOutOfRangeException("house");
        }

        public int HouseCount { get { return _count; } }
        public int Origin(int house) { Check(house); return _origin[house]; }
        /// <summary>开局住宅：家户 ID；建成住宅：工地 ID。</summary>
        public int Reference(int house) { Check(house); return _ref[house]; }
        public int Cell(int house) { Check(house); return _cell[house]; }
        public int Capacity(int house) { Check(house); return _capacity[house]; }
        /// <summary>居住的家户 ID；0 = 空置。</summary>
        public int Occupant(int house) { Check(house); return _occupant[house]; }
        public int Residents(int house) { Check(house); return _residents[house]; }
        public bool IsVacant(int house) { Check(house); return _occupant[house] == 0; }
        public bool IsOvercrowded(int house) { Check(house); return _residents[house] > _capacity[house]; }

        /// <summary>家户住的住宅下标；没有为 -1。</summary>
        public int HomeOf(int household)
        {
            if (household < 1 || household >= _homeOf.Length) throw new ArgumentOutOfRangeException("household");
            return _homeOf[household] - 1;
        }

        /// <summary>某个工地对应的建成住宅下标；不是已完成的住宅为 -1。</summary>
        public int HouseOfSite(int site)
        {
            for (int i = 0; i < _count; i++) if (_origin[i] == HouseOrigin.Built && _ref[i] == site) return i;
            return -1;
        }

        public int TotalCapacity { get { int t = 0; for (int i = 0; i < _count; i++) t += _capacity[i]; return t; } }
        public int HousedResidents { get { int t = 0; for (int i = 0; i < _count; i++) t += _residents[i]; return t; } }
        public int OccupiedHouses { get { int t = 0; for (int i = 0; i < _count; i++) if (_occupant[i] != 0) t++; return t; } }
        public int VacantHouses { get { return _count - OccupiedHouses; } }
        public int BuiltHouses { get { int t = 0; for (int i = 0; i < _count; i++) if (_origin[i] == HouseOrigin.Built) t++; return t; } }
        public int OvercrowdedHouseholds { get { int t = 0; for (int i = 0; i < _count; i++) if (_occupant[i] != 0 && _residents[i] > _capacity[i]) t++; return t; } }
        /// <summary>超出住宅容量的人数之和（住房缺口）。</summary>
        public int Shortfall { get { int t = 0; for (int i = 0; i < _count; i++) if (_residents[i] > _capacity[i]) t += _residents[i] - _capacity[i]; return t; } }
    }
}
