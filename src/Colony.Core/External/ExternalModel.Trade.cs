using System;
using System.IO;
using Colony.Core.Agriculture;
using Colony.Core.Kernel;
using Colony.Core.Norms;
using Colony.Core.Records;

namespace Colony.Core.External
{
    /// <summary>来访商人与以物易物、种子批次、外部做法。</summary>
    public sealed partial class ExternalModel
    {
        // ===================================================================
        //  商人
        // ===================================================================

        private int Ti(int trader)
        {
            if (trader < 1 || trader > _traderCount) throw new ArgumentOutOfRangeException("trader");
            return trader - 1;
        }

        private static void CheckKind(int kind)
        {
            if (kind < 0 || kind >= ExternalState.Kinds) throw new ArgumentOutOfRangeException("kind");
        }

        /// <summary>资源的基础价值（每单位，设计参数）。价值表是参数表的最后 13 项，顺序与资源种类一致。</summary>
        public int BaseValue(int kind)
        {
            CheckKind(kind);
            return _p.V[ExternalParams.Count - ExternalState.Kinds + kind];
        }

        public int TraderVisitStart(int trader) { return _tStart[Ti(trader)]; }
        public bool TraderOffers(int trader, int kind) { CheckKind(kind); return (_tOffer[Ti(trader)] & (1 << kind)) != 0; }
        public bool TraderWants(int trader, int kind) { CheckKind(kind); return (_tWant[Ti(trader)] & (1 << kind)) != 0; }
        public bool TraderPresent(int trader) { return _st.T[ExternalState.TPresent][Ti(trader)] == 1; }
        public int TraderArrivalDay(int trader) { return _st.T[ExternalState.TArrive][Ti(trader)]; }
        public int TraderDepartureDay(int trader) { return _st.T[ExternalState.TDepart][Ti(trader)]; }
        public int TraderRelation(int trader) { return _st.T[ExternalState.TRelation][Ti(trader)]; }
        public int TraderVisits(int trader) { return _st.T[ExternalState.TVisits][Ti(trader)]; }
        public int TraderTraded(int trader) { return _st.T[ExternalState.TTraded][Ti(trader)]; }
        public int TraderDefers(int trader) { return _st.T[ExternalState.TDefers][Ti(trader)]; }
        public int TraderArrivalEvent(int trader) { return _st.T[ExternalState.TArrivalEv][Ti(trader)]; }
        public int TraderInventory(int trader, int kind) { CheckKind(kind); return _st.Inventory[Ti(trader) * ExternalState.Kinds + kind]; }

        /// <summary>玩家买一单位该资源要付的价值（毫单位）：基础价值 × 本地稀缺 × 商人库存见底 × 关系 × 价差。</summary>
        public long BuyPriceMilli(int trader, int kind)
        {
            int t = Ti(trader);
            CheckKind(kind);
            long stock = _res.Stock(kind);
            long scarce = stock >= _p.ScarceStock ? 0 : (_p.ScarceStock - stock) * 1000 / _p.ScarceStock;
            long f1 = 1000 + _p.ScarcityGain * scarce / 1000;
            long inv = _st.Inventory[t * ExternalState.Kinds + kind];
            long ratio = Math.Min(1000, inv * 1000 / _p.StockCap);
            long avail = 1000 + _p.AvailGain * (1000 - ratio) / 1000;
            long rel = 1000 + (long)_p.RelationEffect * (500 - _st.T[ExternalState.TRelation][t]) / 500;
            long p = (long)BaseValue(kind) * 1000;
            p = p * f1 / 1000;
            p = p * avail / 1000;
            p = p * rel / 1000;
            p = p * (1000 + _p.Spread) / 1000;
            return p < 1 ? 1 : p;
        }

        /// <summary>商人收购一单位该资源愿意给的价值（毫单位）：基础价值 × 价差 × 想要/不想要 × 关系。</summary>
        public long SellPriceMilli(int trader, int kind)
        {
            int t = Ti(trader);
            CheckKind(kind);
            long p = (long)BaseValue(kind) * 1000;
            p = p * (1000 - _p.Spread) / 1000;
            p = (_tWant[t] & (1 << kind)) != 0 ? p * (1000 + _p.DesiredBonus) / 1000 : p * (1000 - _p.UndesiredCut) / 1000;
            long rel = 1000 + (long)_p.RelationEffect * (_st.T[ExternalState.TRelation][t] - 500) / 500;
            p = p * rel / 1000;
            return p < 1 ? 1 : p;
        }

        /// <summary>本地稀缺带来的买价上浮因子（千分比，1000 表示不涨价）。</summary>
        public int ScarcityFactor(int kind)
        {
            CheckKind(kind);
            long stock = _res.Stock(kind);
            long scarce = stock >= _p.ScarceStock ? 0 : (_p.ScarceStock - stock) * 1000 / _p.ScarceStock;
            return (int)(1000 + _p.ScarcityGain * scarce / 1000);
        }

        private void StepTraders(int day)
        {
            int doy = day % ModelConstants.Days;
            for (int t = 0; t < _traderCount; t++)
            {
                if (_st.T[ExternalState.TPresent][t] == 1 && day >= _st.T[ExternalState.TDepart][t])
                    _st.T[ExternalState.TPresent][t] = 0;
                if (_st.T[ExternalState.TPresent][t] == 0 && doy == _tStart[t])
                {
                    _st.T[ExternalState.TPresent][t] = 1;
                    _st.T[ExternalState.TArrive][t] = day;
                    _st.T[ExternalState.TDepart][t] = day + _p.TraderStay;
                    _st.T[ExternalState.TDefers][t] = 0;
                    _st.T[ExternalState.TTraded][t] = 0;
                    _st.T[ExternalState.TVisits][t]++;
                    int refill = _p.StockCap * _p.RefillPermille / 1000;
                    for (int k = 0; k < ExternalState.Kinds; k++)
                    {
                        if ((_tOffer[t] & (1 << k)) == 0) continue;
                        int at = t * ExternalState.Kinds + k;
                        _st.Inventory[at] = Math.Min(_p.StockCap, _st.Inventory[at] + refill);
                    }
                    int ev = _records.RecordEvent(day, EventType.Arrival, 0, new int[0], 0, 100, 0, 0, new int[0]);
                    if (ev == 0) _st.Dropped++;
                    _st.T[ExternalState.TArrivalEv][t] = ev;
                }
            }
        }

        /// <summary>每年一次：商人关系向初始值回归一点（没有永久的信誉计）。</summary>
        private void YearlyDrift()
        {
            for (int t = 0; t < _traderCount; t++)
            {
                int r = _st.T[ExternalState.TRelation][t];
                int target = _p.RelationStart;
                if (r > target) r = Math.Max(target, r - _p.RelationDrift);
                else if (r < target) r = Math.Min(target, r + _p.RelationDrift);
                _st.T[ExternalState.TRelation][t] = r;
            }
            for (int r2 = 0; r2 < _routeCount; r2++)
                _st.RouteFam[r2] = Math.Max(0, _st.RouteFam[r2] - _p.FamDecay);
        }

        private int RepHousehold()
        {
            int best = 0;
            int bestHardship = -1;
            for (int h = 1; h <= _households; h++)
            {
                if (_life.AliveCountOf(h) < 1) continue;
                int hs = _life.Hardship(h);
                if (hs > bestHardship) { best = h; bestHardship = hs; }
            }
            return best;
        }

        /// <summary>买：商人给出 qty 单位 kind，玩家用 payKind 的库存支付等值数量。双方都是有限库存；任何不合法都不改变状态。</summary>
        internal bool Buy(int day, int trader, int kind, int qty, int payKind)
        {
            if (trader < 1 || trader > _traderCount || kind < 0 || kind >= ExternalState.Kinds || payKind < 0 || payKind >= ExternalState.Kinds || kind == payKind || qty < 1)
            { _st.Rejected++; return false; }
            int t = trader - 1;
            if (_st.T[ExternalState.TPresent][t] != 1 || (_tOffer[t] & (1 << kind)) == 0) { _st.Rejected++; return false; }
            int invAt = t * ExternalState.Kinds + kind;
            int payAt = t * ExternalState.Kinds + payKind;
            if (_st.Inventory[invAt] < qty) { _st.Rejected++; return false; }
            long valueMilli = BuyPriceMilli(trader, kind) * qty;
            long sell = SellPriceMilli(trader, payKind);
            long payUnits = (valueMilli + sell - 1) / sell;
            long value = valueMilli / 1000;
            if (payUnits < 1 || payUnits > int.MaxValue / 2 || _res.Stock(payKind) < payUnits) { _st.Rejected++; return false; }
            if (_st.T[ExternalState.TTraded][t] + value > _p.VisitValueCap) { _st.Rejected++; return false; }
            if ((long)_st.Inventory[payAt] + payUnits > 2L * _p.StockCap) { _st.Rejected++; return false; }
            if (_res.FreeSpaceFor(kind) < qty) { _st.Rejected++; return false; }
            int factor = ScarcityFactor(kind);
            if (!_res.TryTake(payKind, payUnits, FlowCause.OutOther)) { _st.Rejected++; return false; }
            long accepted = _res.Produce(kind, qty, FlowCause.InOther);
            if (accepted < qty)
            {
                _res.Produce(payKind, payUnits, FlowCause.InOther);
                if (accepted > 0) _res.TakeUpTo(kind, accepted, FlowCause.OutOther, false);
                _st.Rejected++;
                return false;
            }
            _st.Inventory[invAt] -= qty;
            _st.Inventory[payAt] += (int)payUnits;
            FinishTrade(day, trader, 0, payKind, payUnits, kind, qty, value, factor);
            return true;
        }

        /// <summary>卖：玩家给出 qty 单位 kind，商人用 wantKind 的库存按收购价折算后支付。</summary>
        internal bool Sell(int day, int trader, int kind, int qty, int wantKind)
        {
            if (trader < 1 || trader > _traderCount || kind < 0 || kind >= ExternalState.Kinds || wantKind < 0 || wantKind >= ExternalState.Kinds || kind == wantKind || qty < 1)
            { _st.Rejected++; return false; }
            int t = trader - 1;
            if (_st.T[ExternalState.TPresent][t] != 1 || (_tOffer[t] & (1 << wantKind)) == 0) { _st.Rejected++; return false; }
            if (_res.Stock(kind) < qty) { _st.Rejected++; return false; }
            long valueMilli = SellPriceMilli(trader, kind) * qty;
            long units = valueMilli / BuyPriceMilli(trader, wantKind);
            long value = valueMilli / 1000;
            if (units < 1 || units > _st.Inventory[t * ExternalState.Kinds + wantKind]) { _st.Rejected++; return false; }
            if (_st.T[ExternalState.TTraded][t] + value > _p.VisitValueCap) { _st.Rejected++; return false; }
            if ((long)_st.Inventory[t * ExternalState.Kinds + kind] + qty > 2L * _p.StockCap) { _st.Rejected++; return false; }
            if (_res.FreeSpaceFor(wantKind) < units) { _st.Rejected++; return false; }
            int factor = ScarcityFactor(kind);
            if (!_res.TryTake(kind, qty, FlowCause.OutOther)) { _st.Rejected++; return false; }
            long accepted = _res.Produce(wantKind, units, FlowCause.InOther);
            if (accepted < units)
            {
                _res.Produce(kind, qty, FlowCause.InOther);
                if (accepted > 0) _res.TakeUpTo(wantKind, accepted, FlowCause.OutOther, false);
                _st.Rejected++;
                return false;
            }
            _st.Inventory[t * ExternalState.Kinds + wantKind] -= (int)units;
            _st.Inventory[t * ExternalState.Kinds + kind] += qty;
            FinishTrade(day, trader, 1, kind, qty, wantKind, units, value, factor);
            return true;
        }

        /// <summary>拒绝报价或搁置交易：拒绝让关系略降；搁置让商人多留几天（每次来访次数有限）。</summary>
        internal bool TradeDecision(int day, int trader, int action)
        {
            if (trader < 1 || trader > _traderCount || action < 0 || action >= TradeAction.Count) { _st.Rejected++; return false; }
            int t = trader - 1;
            if (_st.T[ExternalState.TPresent][t] != 1) { _st.Rejected++; return false; }
            if (action == TradeAction.Reject)
            {
                _st.T[ExternalState.TRelation][t] = Math.Max(0, _st.T[ExternalState.TRelation][t] - _p.RelationReject);
                return true;
            }
            if (_st.T[ExternalState.TDefers][t] >= _p.TradeMaxDefers) { _st.Rejected++; return false; }
            _st.T[ExternalState.TDefers][t]++;
            _st.T[ExternalState.TDepart][t] += _p.DeferExtend;
            return true;
        }

        private void FinishTrade(int day, int trader, int dir, int giveKind, long giveQty, int getKind, long getQty, long value, int scarceFactor)
        {
            int t = trader - 1;
            _st.T[ExternalState.TTraded][t] += (int)value;
            _st.T[ExternalState.TRelation][t] = Math.Min(1000, _st.T[ExternalState.TRelation][t] + _p.RelationFair);
            int rep = RepHousehold();
            bool buy = dir == 0;
            bool bad = buy ? scarceFactor >= 1500 : _res.Stock(giveKind) < _p.ScarceStock / 2;
            int[] witnesses = rep > 0 ? AliveKin(rep, 0) : new int[0];
            int severity = (int)Math.Min(1000, value * 1000 / _p.VisitValueCap);
            int ev = _records.RecordEvent(day, EventType.Trade, rep, new int[0], _st.T[ExternalState.TArrivalEv][t], severity, _p.TradeEmotion, bad ? _p.TradeBadLoss : 0, witnesses);
            if (ev == 0) _st.Dropped++;
            if (_st.TradeCount >= ExternalState.MaxTrades) _st.Dropped++;
            else
            {
                int i = _st.TradeCount++;
                _st.R[ExternalState.RDay][i] = day;
                _st.R[ExternalState.RTrader][i] = trader;
                _st.R[ExternalState.REvent][i] = ev;
                _st.R[ExternalState.RGiveKind][i] = giveKind;
                _st.R[ExternalState.RGiveQty][i] = (int)giveQty;
                _st.R[ExternalState.RGetKind][i] = getKind;
                _st.R[ExternalState.RGetQty][i] = (int)getQty;
                _st.R[ExternalState.RValue][i] = (int)value;
                _st.R[ExternalState.RDir][i] = dir;
                _st.R[ExternalState.RHousehold][i] = rep;
            }
            // 救急买入：记成家户偏好，反复发生则产生储备规范候选
            if (buy && scarceFactor > 1000 && rep > 0)
            {
                _st.Pref[rep - 1] = getKind;
                _st.ScarceBuys[rep - 1]++;
                if (_st.ScarceBuys[rep - 1] >= _p.StorageNormTrades && _st.StorageProposed[rep - 1] == 0 && ev > 0)
                {
                    int norm = _norms.ProposeExternal(rep, NormType.Storage, 50, ev, day, _p.PracticeStrength);
                    if (norm > 0) _st.StorageProposed[rep - 1] = 1;
                }
            }
        }

        public int TradeCount { get { return _st.TradeCount; } }
        private int Ri(int i)
        {
            if (i < 0 || i >= _st.TradeCount) throw new ArgumentOutOfRangeException("i");
            return i;
        }
        public int TradeDay(int i) { return _st.R[ExternalState.RDay][Ri(i)]; }
        public int TradeTrader(int i) { return _st.R[ExternalState.RTrader][Ri(i)]; }
        public int TradeEvent(int i) { return _st.R[ExternalState.REvent][Ri(i)]; }
        public int TradeGiveKind(int i) { return _st.R[ExternalState.RGiveKind][Ri(i)]; }
        public int TradeGiveQty(int i) { return _st.R[ExternalState.RGiveQty][Ri(i)]; }
        public int TradeGetKind(int i) { return _st.R[ExternalState.RGetKind][Ri(i)]; }
        public int TradeGetQty(int i) { return _st.R[ExternalState.RGetQty][Ri(i)]; }
        public int TradeValue(int i) { return _st.R[ExternalState.RValue][Ri(i)]; }
        /// <summary>0 玩家买入（来源商人，去向聚落）；1 玩家卖出（来源聚落，去向商人）。</summary>
        public int TradeDirection(int i) { return _st.R[ExternalState.RDir][Ri(i)]; }
        public int TradeHousehold(int i) { return _st.R[ExternalState.RHousehold][Ri(i)]; }

        public int HouseholdPreference(int household)
        {
            if (household < 1 || household > _households) throw new ArgumentOutOfRangeException("household");
            return _st.Pref[household - 1];
        }

        public int ScarceBuysOf(int household)
        {
            if (household < 1 || household > _households) throw new ArgumentOutOfRangeException("household");
            return _st.ScarceBuys[household - 1];
        }

        // ===================================================================
        //  种子批次：外来种子必须试种之后才被信任
        // ===================================================================

        public int LotCount { get { return _st.LotCount; } }
        private int Li(int i)
        {
            if (i < 1 || i > _st.LotCount) throw new ArgumentOutOfRangeException("i");
            return i - 1;
        }
        public int LotSite(int lot) { return _st.L[ExternalState.LSite][Li(lot)]; }
        public int LotEvent(int lot) { return _st.L[ExternalState.LEvent][Li(lot)]; }
        public int LotDay(int lot) { return _st.L[ExternalState.LDay][Li(lot)]; }
        public int LotCrop(int lot) { return _st.L[ExternalState.LCrop][Li(lot)]; }
        public int LotVigor(int lot) { return _st.L[ExternalState.LVigor][Li(lot)]; }
        public int LotQuantity(int lot) { return _st.L[ExternalState.LQty][Li(lot)]; }
        public int LotStatusOf(int lot) { return _st.L[ExternalState.LStatus][Li(lot)]; }
        public int LotTrialStart(int lot) { return _st.L[ExternalState.LTrialStart][Li(lot)]; }
        public int LotTrialEvent(int lot) { return _st.L[ExternalState.LTrialEvent][Li(lot)]; }
        public int LotHousehold(int lot) { return _st.L[ExternalState.LHousehold][Li(lot)]; }
        public int LotSowShift(int lot) { return _st.L[ExternalState.LSowShift][Li(lot)]; }
        public int LotYieldMod(int lot) { return _st.L[ExternalState.LYieldMod][Li(lot)]; }
        public int LotNorm(int lot) { return _st.L[ExternalState.LNorm][Li(lot)]; }

        private int CreateLot(int site, int eventId, int day, int qty, int household)
        {
            if (_st.LotCount >= ExternalState.MaxLots) { _st.Dropped++; return 0; }
            int i = _st.LotCount++;
            int id = i + 1;
            for (int f = 0; f < ExternalState.LFields; f++) _st.L[f][i] = 0;
            _st.L[ExternalState.LSite][i] = site;
            _st.L[ExternalState.LEvent][i] = eventId;
            _st.L[ExternalState.LDay][i] = day;
            _st.L[ExternalState.LCrop][i] = _sSeedCrop[site - 1];
            _st.L[ExternalState.LVigor][i] = Clamp((long)_sSeedVigor[site - 1] + H(StTrial, id * 10, 0, 101) - 50, 1, 1000);
            _st.L[ExternalState.LQty][i] = qty;
            _st.L[ExternalState.LStatus][i] = LotStatus.Untrusted;
            _st.L[ExternalState.LHousehold][i] = household;
            _st.L[ExternalState.LSowShift][i] = H(StTrial, id * 10 + 1, 0, 21) - 10;
            _st.L[ExternalState.LYieldMod][i] = 900 + H(StTrial, id * 10 + 2, 0, 201);
            return id;
        }

        /// <summary>试种：从种子库存里取出试种量，开始计时。</summary>
        internal bool PlantTrial(int day, int lot)
        {
            if (lot < 1 || lot > _st.LotCount || _st.L[ExternalState.LStatus][lot - 1] != LotStatus.Untrusted) { _st.Rejected++; return false; }
            if (!_res.TryTake(ResourceKind.Seed, _p.TrialUnits, FlowCause.OutSow)) { _st.Rejected++; return false; }
            int i = lot - 1;
            int hh = _st.L[ExternalState.LHousehold][i];
            int ev = _records.RecordEvent(day, EventType.Expedition, hh, new int[0], _st.L[ExternalState.LEvent][i], 100, 0, 0, new int[0]);
            if (ev == 0) _st.Dropped++;
            _st.L[ExternalState.LStatus][i] = LotStatus.Trial;
            _st.L[ExternalState.LTrialStart][i] = day;
            _st.L[ExternalState.LTrialEvent][i] = ev;
            return true;
        }

        private void ResolveTrials(int day)
        {
            for (int i = 0; i < _st.LotCount; i++)
            {
                if (_st.L[ExternalState.LStatus][i] != LotStatus.Trial || day - _st.L[ExternalState.LTrialStart][i] < _p.TrialDays) continue;
                bool pass = H(StTrial, (i + 1) * 10 + 5, day, 1000) < _st.L[ExternalState.LVigor][i];
                _st.L[ExternalState.LStatus][i] = pass ? LotStatus.Trusted : LotStatus.Failed;
                int hh = _st.L[ExternalState.LHousehold][i];
                int ev = _records.RecordEvent(day, EventType.Expedition, hh, new int[0], _st.L[ExternalState.LTrialEvent][i], pass ? _st.L[ExternalState.LVigor][i] : 100, 0, pass ? 0 : 100, new int[0]);
                if (ev == 0) _st.Dropped++;
                if (pass && ev > 0 && _life.AliveCountOf(hh) > 0)
                    _st.L[ExternalState.LNorm][i] = _norms.ProposeExternal(hh, NormType.Work, 200 + _st.L[ExternalState.LCrop][i], ev, day, _p.PracticeStrength);
            }
        }

        // ===================================================================
        //  外部做法：候选规范，来源保留，玩家接受后才生效，会过时
        // ===================================================================

        public int PracticeCount { get { return _st.PracticeCount; } }
        private int Pi(int i)
        {
            if (i < 1 || i > _st.PracticeCount) throw new ArgumentOutOfRangeException("i");
            return i - 1;
        }
        public int PracticeSite(int p) { return _st.P[ExternalState.PSite][Pi(p)]; }
        public int PracticeEvent(int p) { return _st.P[ExternalState.PEvent][Pi(p)]; }
        public int PracticeNorm(int p) { return _st.P[ExternalState.PNorm][Pi(p)]; }
        public int PracticeHousehold(int p) { return _st.P[ExternalState.PHousehold][Pi(p)]; }
        public int PracticeType(int p) { return _st.P[ExternalState.PType][Pi(p)]; }
        public int PracticeCreated(int p) { return _st.P[ExternalState.PCreated][Pi(p)]; }
        public int PracticeExpire(int p) { return _st.P[ExternalState.PExpire][Pi(p)]; }
        public int PracticeMission(int p) { return _st.P[ExternalState.PMission][Pi(p)]; }

        /// <summary>外部做法的状态：已过期、规范被拒绝或已过时 → 过时；规范被玩家接受 → 已采纳；否则是候选。</summary>
        public int PracticeStatusOf(int p)
        {
            int i = Pi(p);
            int norm = _st.P[ExternalState.PNorm][i];
            if (_st.P[ExternalState.PExpired][i] == 1 || norm == 0) return PracticeStatus.Obsolete;
            if (_norms.StatusOf(norm) == NormStatus.Obsolete || _norms.StanceOf(norm) == NormStance.Rejected) return PracticeStatus.Obsolete;
            if (_norms.StanceOf(norm) == NormStance.Accepted) return PracticeStatus.Adopted;
            return PracticeStatus.Offered;
        }

        private int CreatePractice(int site, int eventId, int household, int day, int mission)
        {
            if (_st.PracticeCount >= ExternalState.MaxPractices) { _st.Dropped++; return 0; }
            int type = _sPracticeType[site - 1];
            int norm = eventId > 0 && _life.AliveCountOf(household) > 0 ? _norms.ProposeExternal(household, type, 100 + site, eventId, day, _p.PracticeStrength) : 0;
            int i = _st.PracticeCount++;
            _st.P[ExternalState.PSite][i] = site;
            _st.P[ExternalState.PEvent][i] = eventId;
            _st.P[ExternalState.PNorm][i] = norm;
            _st.P[ExternalState.PHousehold][i] = household;
            _st.P[ExternalState.PType][i] = type;
            _st.P[ExternalState.PCreated][i] = day;
            _st.P[ExternalState.PExpire][i] = day + _p.PracticeLifetime;
            _st.P[ExternalState.PExpired][i] = 0;
            _st.P[ExternalState.PMission][i] = mission;
            return i + 1;
        }

        private void ExpirePractices(int day)
        {
            for (int i = 0; i < _st.PracticeCount; i++)
            {
                if (_st.P[ExternalState.PExpired][i] == 0 && day >= _st.P[ExternalState.PExpire][i]) _st.P[ExternalState.PExpired][i] = 1;
            }
        }

        // ===================================================================
        //  校验（存档）
        // ===================================================================

        private void ValidateTradeAndPractice(ExternalState st, int events)
        {
            for (int t = 0; t < _traderCount; t++)
            {
                Check(st.T[ExternalState.TRelation][t] >= 0 && st.T[ExternalState.TRelation][t] <= 1000, "商人关系");
                Check(st.T[ExternalState.TPresent][t] == 0 || st.T[ExternalState.TPresent][t] == 1, "商人在场标志");
                Check(st.T[ExternalState.TDefers][t] >= 0 && st.T[ExternalState.TDefers][t] <= _p.TradeMaxDefers, "商人搁置次数");
                Check(st.T[ExternalState.TTraded][t] >= 0 && st.T[ExternalState.TTraded][t] <= _p.VisitValueCap, "商人本次成交价值");
                Check(st.T[ExternalState.TVisits][t] >= 0, "商人来访次数");
                Check(st.T[ExternalState.TArrivalEv][t] >= 0 && st.T[ExternalState.TArrivalEv][t] <= events, "商人到访事件");
                if (st.T[ExternalState.TPresent][t] == 1) Check(st.T[ExternalState.TDepart][t] > st.T[ExternalState.TArrive][t] && st.T[ExternalState.TArrive][t] >= 0, "商人离开时间");
                else Check(st.T[ExternalState.TTraded][t] == 0 || st.T[ExternalState.TVisits][t] > 0, "商人未到访却有成交");
                Check(st.T[ExternalState.TVisits][t] > 0 || st.T[ExternalState.TArrive][t] == -1, "商人未到访却有到达日");
                for (int k = 0; k < ExternalState.Kinds; k++)
                {
                    int inv = st.Inventory[t * ExternalState.Kinds + k];
                    Check(inv >= 0 && inv <= 2 * _p.StockCap, "商人库存");
                    if (st.T[ExternalState.TVisits][t] == 0) Check(inv == 0, "未到访的商人带有库存");
                }
            }
            for (int i = 0; i < st.TradeCount; i++)
            {
                Check(st.R[ExternalState.RTrader][i] >= 1 && st.R[ExternalState.RTrader][i] <= _traderCount, "交易商人");
                Check(st.R[ExternalState.RGiveKind][i] >= 0 && st.R[ExternalState.RGiveKind][i] < ExternalState.Kinds && st.R[ExternalState.RGetKind][i] >= 0 && st.R[ExternalState.RGetKind][i] < ExternalState.Kinds, "交易资源种类");
                Check(st.R[ExternalState.RGiveQty][i] >= 1 && st.R[ExternalState.RGetQty][i] >= 1 && st.R[ExternalState.RValue][i] >= 0, "交易数量");
                Check(st.R[ExternalState.RDir][i] == 0 || st.R[ExternalState.RDir][i] == 1, "交易方向");
                Check(st.R[ExternalState.REvent][i] >= 0 && st.R[ExternalState.REvent][i] <= events, "交易事件");
                Check(st.R[ExternalState.RHousehold][i] >= 0 && st.R[ExternalState.RHousehold][i] <= _households, "交易家户");
                Check(st.R[ExternalState.RDay][i] >= 0 && (i == 0 || st.R[ExternalState.RDay][i] >= st.R[ExternalState.RDay][i - 1]), "交易日期");
            }
            for (int h = 0; h < _households; h++)
            {
                Check(st.Pref[h] >= -1 && st.Pref[h] < ExternalState.Kinds, "家户偏好");
                Check(st.ScarceBuys[h] >= 0 && (st.StorageProposed[h] == 0 || st.StorageProposed[h] == 1), "家户救急购买");
                Check(st.LastLeave[h] >= -1, "家户迁出日");
            }
            for (int i = 0; i < st.PracticeCount; i++)
            {
                Check(st.P[ExternalState.PSite][i] >= 1 && st.P[ExternalState.PSite][i] <= _siteCount, "做法站点");
                Check(st.P[ExternalState.PEvent][i] >= 0 && st.P[ExternalState.PEvent][i] <= events, "做法事件");
                Check(st.P[ExternalState.PNorm][i] >= 0 && st.P[ExternalState.PNorm][i] <= _norms.Count, "做法规范");
                Check(st.P[ExternalState.PHousehold][i] >= 1 && st.P[ExternalState.PHousehold][i] <= _households, "做法家户");
                Check(st.P[ExternalState.PType][i] == _sPracticeType[st.P[ExternalState.PSite][i] - 1], "做法类型与站点不一致");
                Check(st.SitePractice[st.P[ExternalState.PSite][i] - 1] == 1, "做法对应站点未标记取走");
                Check(st.P[ExternalState.PExpire][i] > st.P[ExternalState.PCreated][i] && (st.P[ExternalState.PExpired][i] == 0 || st.P[ExternalState.PExpired][i] == 1), "做法期限");
                Check(st.P[ExternalState.PMission][i] >= 0 && st.P[ExternalState.PMission][i] <= st.MissionCount, "做法来源远征");
            }
            for (int i = 0; i < st.LotCount; i++)
            {
                Check(st.L[ExternalState.LSite][i] >= 1 && st.L[ExternalState.LSite][i] <= _siteCount, "种子批次站点");
                Check(st.L[ExternalState.LEvent][i] >= 0 && st.L[ExternalState.LEvent][i] <= events && st.L[ExternalState.LTrialEvent][i] >= 0 && st.L[ExternalState.LTrialEvent][i] <= events, "种子批次事件");
                Check(st.L[ExternalState.LCrop][i] >= 0 && st.L[ExternalState.LCrop][i] < AgricultureParams.CropCount, "种子批次作物");
                Check(st.L[ExternalState.LVigor][i] >= 1 && st.L[ExternalState.LVigor][i] <= 1000 && st.L[ExternalState.LQty][i] >= 1, "种子批次活力或数量");
                Check(st.L[ExternalState.LStatus][i] >= 0 && st.L[ExternalState.LStatus][i] < LotStatus.Count, "种子批次状态");
                Check(st.L[ExternalState.LHousehold][i] >= 1 && st.L[ExternalState.LHousehold][i] <= _households, "种子批次家户");
                Check(st.L[ExternalState.LSowShift][i] >= -10 && st.L[ExternalState.LSowShift][i] <= 10 && st.L[ExternalState.LYieldMod][i] >= 900 && st.L[ExternalState.LYieldMod][i] <= 1100, "种子批次元数据");
                Check(st.L[ExternalState.LNorm][i] >= 0 && st.L[ExternalState.LNorm][i] <= _norms.Count, "种子批次规范");
                if (st.L[ExternalState.LStatus][i] == LotStatus.Untrusted) Check(st.L[ExternalState.LTrialStart][i] == 0 && st.L[ExternalState.LNorm][i] == 0, "未试种的批次带有试种信息");
                else Check(st.L[ExternalState.LTrialStart][i] > 0, "已试种的批次缺少起始日");
            }
        }
    }
}
