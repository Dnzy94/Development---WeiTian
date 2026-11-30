using System;
using Colony.Core.Kernel;

namespace Colony.Core.External
{
    /// <summary>
    /// 外部世界（站点、路线、远征、来访者、迁徙、贸易）的参数：全部是游戏设计参数（暂定值，待平衡）。按 (节, 键) 登记在 Names 里，属性按下标读取 V。
    /// </summary>
    public sealed class ExternalParams
    {
        public const int Count = 178;
        public static readonly string[] Names = new string[]
        {
            "site.count_min",
            "site.count_max",
            "site.min_distance",
            "site.max_distance",
            "site.spacing",
            "site.initially_known",
            "site.age_min_years",
            "site.age_max_years",
            "site.pool_min",
            "site.pool_max",
            "site.condition_min",
            "site.condition_max",
            "site.seed_site_permille",
            "site.seed_qty_min",
            "site.seed_qty_max",
            "site.practice_site_permille",
            "site.resident_noise",
            "site.exhausted_permille",
            "route.tenth_days_per_cell",
            "route.risk_hills",
            "route.risk_forest",
            "route.risk_river",
            "route.risk_cap",
            "route.familiarity_success",
            "route.familiarity_partial",
            "route.familiarity_failure",
            "route.familiarity_decay_per_year",
            "route.familiarity_risk_cut",
            "route.uncertainty_permille",
            "route.link_max_distance",
            "mission.prep_days",
            "mission.crew_min",
            "mission.crew_max",
            "mission.max_active",
            "mission.max_total",
            "mission.provision_food",
            "mission.tools_needed",
            "mission.tools_bonus",
            "mission.base_score",
            "mission.w_familiarity",
            "mission.w_health",
            "mission.w_skill",
            "mission.w_leader",
            "mission.leader_exp_cap",
            "mission.w_condition",
            "mission.w_food",
            "mission.winter_penalty",
            "mission.cold_below_01c",
            "mission.rain_penalty",
            "mission.heavy_rain_01mm",
            "mission.flood_penalty",
            "mission.strategy_conservative_score",
            "mission.strategy_aggressive_score",
            "mission.reward_conservative",
            "mission.reward_aggressive",
            "mission.harm_conservative",
            "mission.harm_aggressive",
            "mission.retreat_conservative",
            "mission.retreat_balanced",
            "mission.retreat_aggressive",
            "mission.noise",
            "mission.band_great",
            "mission.band_success",
            "mission.band_partial",
            "mission.retreat_trip_permille",
            "mission.site_days",
            "mission.rest_days",
            "outcome.reward_great",
            "outcome.reward_success",
            "outcome.reward_partial",
            "outcome.gather_share",
            "outcome.quality_great",
            "outcome.quality_success",
            "outcome.quality_partial",
            "outcome.quality_failure",
            "outcome.confidence_cap",
            "outcome.weaken_step",
            "outcome.gap_threshold",
            "outcome.skill_gain_great",
            "outcome.skill_gain_success",
            "outcome.skill_gain_partial",
            "outcome.skill_gain_failure",
            "outcome.skill_limit",
            "outcome.explored_after",
            "harm.injury_base_10k",
            "harm.injury_failure_add",
            "harm.injury_retreat_add",
            "harm.injury_severity",
            "harm.injury_health_loss",
            "harm.disease_base_10k",
            "harm.disease_water_add",
            "harm.disease_severity",
            "harm.fatigue_health_loss",
            "harm.death_min_danger",
            "harm.death_max_health",
            "harm.death_chance_10k",
            "harm.water_contaminated_below",
            "harm.exposure_household_hardship",
            "seed.trial_units",
            "seed.trial_days",
            "seed.vigor_min",
            "seed.vigor_max",
            "practice.strength",
            "practice.lifetime_days",
            "practice.chance_success_10k",
            "practice.chance_great_10k",
            "visitor.arrival_chance_10k",
            "visitor.group_max",
            "visitor.wait_days",
            "visitor.defer_days",
            "visitor.max_defers",
            "visitor.pending_max",
            "visitor.weight_migrant",
            "visitor.weight_refugee",
            "visitor.age_min_years",
            "visitor.age_max_years",
            "visitor.health_min",
            "visitor.health_max",
            "visitor.refugee_health_cut",
            "visitor.skill_min",
            "visitor.skill_max",
            "visitor.return_delay_days",
            "visitor.return_chance_10k",
            "visitor.host_days",
            "visitor.host_food_per_day",
            "visitor.emotion",
            "migrate.interval_days",
            "migrate.w_hardship",
            "migrate.w_shortage",
            "migrate.w_norm",
            "migrate.w_opportunity",
            "migrate.policy_brake",
            "migrate.bond_brake",
            "migrate.threshold",
            "migrate.chance_10k",
            "migrate.shortage_days",
            "migrate.min_population",
            "migrate.max_per_year",
            "migrate.neighbor_hardship",
            "migrate.emotion",
            "trade.traders",
            "trade.stay_days",
            "trade.visit_spacing_days",
            "trade.visit_jitter_days",
            "trade.offer_kinds",
            "trade.want_kinds",
            "trade.stock_cap",
            "trade.refill_permille",
            "trade.scarce_stock",
            "trade.scarcity_gain",
            "trade.spread",
            "trade.avail_gain",
            "trade.desired_bonus",
            "trade.undesired_cut",
            "trade.relation_start",
            "trade.relation_effect",
            "trade.relation_fair_gain",
            "trade.relation_reject_loss",
            "trade.relation_drift",
            "trade.visit_value_cap",
            "trade.defer_extend_days",
            "trade.max_defers",
            "trade.emotion",
            "trade.bad_loss",
            "trade.storage_norm_trades",
            "value.food",
            "value.seed",
            "value.fuel",
            "value.timber",
            "value.fiber",
            "value.lumber",
            "value.cloth",
            "value.tools",
            "value.clothing",
            "value.stone",
            "value.clay",
            "value.preserved",
            "value.brick"
        };
        private static readonly int[] Min = new int[] { 8, 8, 2, 4, 1, 0, 1, 1, 20, 20, 50, 50, 0, 1, 1, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 0, 1, 1, 1, 8, 0, 0, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, -200, 0, 0, 0, 0, 0, 100, 1000, 100, 1000, 0, 0, 0, 0, 0, 0, 0, 100, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 500, 0, 0, 0, 0, 1, 10, 50, 50, 0, 30, 0, 0, 0, 1, 1, 1, 0, 1, 0, 0, 16, 16, 100, 100, 0, 0, 0, 30, 0, 1, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 1, 1, 0, 0, 0, 1, 1, 30, 0, 1, 1, 10, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 10, 1, 0, 0, 0, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1 };
        private static readonly int[] Max = new int[] { 12, 12, 16, 20, 8, 4, 400, 400, 100000, 100000, 950, 950, 1000, 1000, 1000, 1000, 500, 500, 100, 500, 500, 500, 1000, 1000, 1000, 1000, 500, 1000, 1000, 20, 10, 4, 4, 8, 512, 1000, 8, 300, 1000, 1000, 1000, 1000, 1000, 20, 1000, 400, 400, 200, 400, 2000, 400, 300, 300, 1000, 3000, 1000, 3000, 1000, 1000, 1000, 300, 1000, 1000, 1000, 1000, 10, 60, 1000, 1000, 1000, 1000, 1000, 1000, 1000, 1000, 1000, 500, 500, 100, 100, 100, 100, 1000, 10, 10000, 10000, 10000, 900, 500, 10000, 10000, 900, 300, 1000, 600, 10000, 1000, 1000, 100, 360, 950, 950, 1000, 3600, 10000, 10000, 10000, 3, 60, 60, 5, 8, 1000, 1000, 60, 70, 1000, 1000, 600, 1000, 1000, 3600, 10000, 60, 200, 1000, 30, 1000, 1000, 1000, 1000, 500, 200, 2000, 10000, 90, 64, 10, 1000, 1000, 4, 30, 180, 30, 4, 4, 10000, 1000, 100000, 2000, 500, 1000, 1000, 900, 1000, 400, 100, 100, 100, 100000, 10, 3, 1000, 1000, 10, 10000, 10000, 10000, 10000, 10000, 10000, 10000, 10000, 10000, 10000, 10000, 10000, 10000 };

        public int[] V = new int[Count];

        /// <summary>站点数量下限</summary>
        public int SiteCountMin { get { return V[0]; } set { V[0] = value; } }
        /// <summary>站点数量上限</summary>
        public int SiteCountMax { get { return V[1]; } set { V[1] = value; } }
        /// <summary>站点到聚落中心的最小格子距离</summary>
        public int MinDistance { get { return V[2]; } set { V[2] = value; } }
        /// <summary>站点到聚落中心的最大格子距离</summary>
        public int MaxDistance { get { return V[3]; } set { V[3] = value; } }
        /// <summary>站点之间的最小格子距离（放不下时逐步放宽到 1）</summary>
        public int Spacing { get { return V[4]; } set { V[4] = value; } }
        /// <summary>开局玩家已知的站点数（最近的几个）</summary>
        public int InitiallyKnown { get { return V[5]; } set { V[5] = value; } }
        /// <summary>站点历史年龄下限（年）</summary>
        public int AgeMinYears { get { return V[6]; } set { V[6] = value; } }
        /// <summary>站点历史年龄上限（年）</summary>
        public int AgeMaxYears { get { return V[7]; } set { V[7] = value; } }
        /// <summary>每个资源池初始量下限</summary>
        public int PoolMin { get { return V[8]; } set { V[8] = value; } }
        /// <summary>每个资源池初始量上限</summary>
        public int PoolMax { get { return V[9]; } set { V[9] = value; } }
        /// <summary>站点状况下限（0 很差，1000 完好）</summary>
        public int ConditionMin { get { return V[10]; } set { V[10] = value; } }
        /// <summary>站点状况上限</summary>
        public int ConditionMax { get { return V[11]; } set { V[11] = value; } }
        /// <summary>带种子的站点占比（千分比）</summary>
        public int SeedSitePermille { get { return V[12]; } set { V[12] = value; } }
        /// <summary>站点种子量下限</summary>
        public int SeedQtyMin { get { return V[13]; } set { V[13] = value; } }
        /// <summary>站点种子量上限</summary>
        public int SeedQtyMax { get { return V[14]; } set { V[14] = value; } }
        /// <summary>留有可复原做法的站点占比（千分比）</summary>
        public int PracticeSitePermille { get { return V[15]; } set { V[15] = value; } }
        /// <summary>居民传闻与真相的最大偏差</summary>
        public int ResidentNoise { get { return V[16]; } set { V[16] = value; } }
        /// <summary>资源池剩余不高于初始量的这个千分比即视为枯竭</summary>
        public int ExhaustedPermille { get { return V[17]; } set { V[17] = value; } }
        /// <summary>每格路程的十分之一天数</summary>
        public int TenthDaysPerCell { get { return V[18]; } set { V[18] = value; } }
        /// <summary>每个丘陵采样点增加的路线风险（千分比）</summary>
        public int RiskHills { get { return V[19]; } set { V[19] = value; } }
        /// <summary>每个森林采样点增加的路线风险</summary>
        public int RiskForest { get { return V[20]; } set { V[20] = value; } }
        /// <summary>每个河道采样点增加的路线风险</summary>
        public int RiskRiver { get { return V[21]; } set { V[21] = value; } }
        /// <summary>路线风险修正上限</summary>
        public int RiskCap { get { return V[22]; } set { V[22] = value; } }
        /// <summary>成功远征增加的熟悉度</summary>
        public int FamSuccess { get { return V[23]; } set { V[23] = value; } }
        /// <summary>部分成功增加的熟悉度</summary>
        public int FamPartial { get { return V[24]; } set { V[24] = value; } }
        /// <summary>失败或撤退也会暴露的路线信息（熟悉度）</summary>
        public int FamFailure { get { return V[25]; } set { V[25] = value; } }
        /// <summary>每年熟悉度衰减</summary>
        public int FamDecay { get { return V[26]; } set { V[26] = value; } }
        /// <summary>熟悉度满时对危险度的最大削减（千分比）</summary>
        public int FamRiskCut { get { return V[27]; } set { V[27] = value; } }
        /// <summary>完全陌生的路线上，实际行程比估计多出的比例（千分比）</summary>
        public int Uncertainty { get { return V[28]; } set { V[28] = value; } }
        /// <summary>站点之间连通路线的最大格子距离</summary>
        public int LinkMaxDistance { get { return V[29]; } set { V[29] = value; } }
        /// <summary>出发前的准备天数（这期间可以取消）</summary>
        public int PrepDays { get { return V[30]; } set { V[30] = value; } }
        /// <summary>队员数下限（含领队）</summary>
        public int CrewMin { get { return V[31]; } set { V[31] = value; } }
        /// <summary>队员数上限（含领队）</summary>
        public int CrewMax { get { return V[32]; } set { V[32] = value; } }
        /// <summary>同时进行的远征数上限</summary>
        public int MaxActive { get { return V[33]; } set { V[33] = value; } }
        /// <summary>远征记录总数上限</summary>
        public int MaxTotal { get { return V[34]; } set { V[34] = value; } }
        /// <summary>每人每个行程日带走的食物</summary>
        public int ProvisionFood { get { return V[35]; } set { V[35] = value; } }
        /// <summary>取得工具加成所需的工具库存</summary>
        public int ToolsNeeded { get { return V[36]; } set { V[36] = value; } }
        /// <summary>工具齐备的得分加成</summary>
        public int ToolsBonus { get { return V[37]; } set { V[37] = value; } }
        /// <summary>基础得分</summary>
        public int BaseScore { get { return V[38]; } set { V[38] = value; } }
        /// <summary>熟悉度权重</summary>
        public int WFamiliarity { get { return V[39]; } set { V[39] = value; } }
        /// <summary>队员健康权重</summary>
        public int WHealth { get { return V[40]; } set { V[40] = value; } }
        /// <summary>队员技能权重</summary>
        public int WSkill { get { return V[41]; } set { V[41] = value; } }
        /// <summary>领队经验权重</summary>
        public int WLeader { get { return V[42]; } set { V[42] = value; } }
        /// <summary>领队经验计入的次数上限</summary>
        public int LeaderExpCap { get { return V[43]; } set { V[43] = value; } }
        /// <summary>站点状况权重</summary>
        public int WCondition { get { return V[44]; } set { V[44] = value; } }
        /// <summary>口粮不足的扣分</summary>
        public int WFood { get { return V[45]; } set { V[45] = value; } }
        /// <summary>冬季（气温低于阈值）扣分</summary>
        public int WinterPenalty { get { return V[46]; } set { V[46] = value; } }
        /// <summary>低于此气温（0.1℃）视为严寒</summary>
        public int ColdBelow01C { get { return V[47]; } set { V[47] = value; } }
        /// <summary>大雨扣分</summary>
        public int RainPenalty { get { return V[48]; } set { V[48] = value; } }
        /// <summary>达到此雨量（0.1mm）视为大雨</summary>
        public int HeavyRain01mm { get { return V[49]; } set { V[49] = value; } }
        /// <summary>洪水未退时的扣分</summary>
        public int FloodPenalty { get { return V[50]; } set { V[50] = value; } }
        /// <summary>保守策略的得分加成</summary>
        public int ConsScore { get { return V[51]; } set { V[51] = value; } }
        /// <summary>激进策略的得分扣减</summary>
        public int AggrScore { get { return V[52]; } set { V[52] = value; } }
        /// <summary>保守策略的收获系数（千分比）</summary>
        public int RewardCons { get { return V[53]; } set { V[53] = value; } }
        /// <summary>激进策略的收获系数</summary>
        public int RewardAggr { get { return V[54]; } set { V[54] = value; } }
        /// <summary>保守策略的伤病系数</summary>
        public int HarmCons { get { return V[55]; } set { V[55] = value; } }
        /// <summary>激进策略的伤病系数</summary>
        public int HarmAggr { get { return V[56]; } set { V[56] = value; } }
        /// <summary>保守策略的默认撤退阈值（危险度达到即撤退）</summary>
        public int RetreatCons { get { return V[57]; } set { V[57] = value; } }
        /// <summary>均衡策略的默认撤退阈值</summary>
        public int RetreatBal { get { return V[58]; } set { V[58] = value; } }
        /// <summary>激进策略的默认撤退阈值</summary>
        public int RetreatAggr { get { return V[59]; } set { V[59] = value; } }
        /// <summary>确定性随机扰动幅度</summary>
        public int Noise { get { return V[60]; } set { V[60] = value; } }
        /// <summary>大成功得分线</summary>
        public int BandGreat { get { return V[61]; } set { V[61] = value; } }
        /// <summary>成功得分线</summary>
        public int BandSuccess { get { return V[62]; } set { V[62] = value; } }
        /// <summary>部分成功得分线</summary>
        public int BandPartial { get { return V[63]; } set { V[63] = value; } }
        /// <summary>撤退时走完行程的比例</summary>
        public int RetreatTrip { get { return V[64]; } set { V[64] = value; } }
        /// <summary>在站点停留的天数</summary>
        public int SiteDays { get { return V[65]; } set { V[65] = value; } }
        /// <summary>归来后休整天数（其间不能再次出发）</summary>
        public int RestDays { get { return V[66]; } set { V[66] = value; } }
        /// <summary>大成功的收获比例（千分比）</summary>
        public int RewardGreat { get { return V[67]; } set { V[67] = value; } }
        /// <summary>成功的收获比例</summary>
        public int RewardSuccess { get { return V[68]; } set { V[68] = value; } }
        /// <summary>部分成功的收获比例</summary>
        public int RewardPartial { get { return V[69]; } set { V[69] = value; } }
        /// <summary>满收获时取走的资源池初始量比例</summary>
        public int GatherShare { get { return V[70]; } set { V[70] = value; } }
        /// <summary>大成功的观察质量</summary>
        public int QualityGreat { get { return V[71]; } set { V[71] = value; } }
        /// <summary>成功的观察质量</summary>
        public int QualitySuccess { get { return V[72]; } set { V[72] = value; } }
        /// <summary>部分成功的观察质量</summary>
        public int QualityPartial { get { return V[73]; } set { V[73] = value; } }
        /// <summary>失败的观察质量（带回的印象很粗）</summary>
        public int QualityFailure { get { return V[74]; } set { V[74] = value; } }
        /// <summary>玩家对站点事实的置信度上限</summary>
        public int ConfidenceCap { get { return V[75]; } set { V[75] = value; } }
        /// <summary>失败带来的置信度削弱</summary>
        public int WeakenStep { get { return V[76]; } set { V[76] = value; } }
        /// <summary>已知值与测得值相差达到此值视为纠正</summary>
        public int GapThreshold { get { return V[77]; } set { V[77] = value; } }
        /// <summary>大成功领队技能增量</summary>
        public int SkillGreat { get { return V[78]; } set { V[78] = value; } }
        /// <summary>成功技能增量</summary>
        public int SkillSuccess { get { return V[79]; } set { V[79] = value; } }
        /// <summary>部分成功技能增量</summary>
        public int SkillPartial { get { return V[80]; } set { V[80] = value; } }
        /// <summary>失败技能增量</summary>
        public int SkillFailure { get { return V[81]; } set { V[81] = value; } }
        /// <summary>远征技能成长的上限</summary>
        public int SkillLimit { get { return V[82]; } set { V[82] = value; } }
        /// <summary>累计这么多次成功远征后站点视为已充分探索</summary>
        public int ExploredAfter { get { return V[83]; } set { V[83] = value; } }
        /// <summary>每人受伤基础概率（万分比）</summary>
        public int InjuryBase { get { return V[84]; } set { V[84] = value; } }
        /// <summary>失败时额外的受伤概率</summary>
        public int InjuryFailureAdd { get { return V[85]; } set { V[85] = value; } }
        /// <summary>撤退时额外的受伤概率</summary>
        public int InjuryRetreatAdd { get { return V[86]; } set { V[86] = value; } }
        /// <summary>受伤带来的伤口严重度</summary>
        public int InjurySeverity { get { return V[87]; } set { V[87] = value; } }
        /// <summary>受伤时的健康损失</summary>
        public int InjuryHealthLoss { get { return V[88]; } set { V[88] = value; } }
        /// <summary>每人染病基础概率</summary>
        public int DiseaseBase { get { return V[89]; } set { V[89] = value; } }
        /// <summary>站点水源受污染时额外的染病概率</summary>
        public int DiseaseWaterAdd { get { return V[90]; } set { V[90] = value; } }
        /// <summary>带回的疾病严重度</summary>
        public int DiseaseSeverity { get { return V[91]; } set { V[91] = value; } }
        /// <summary>每人的疲劳损失（健康）</summary>
        public int FatigueLoss { get { return V[92]; } set { V[92] = value; } }
        /// <summary>死亡门槛一：危险度不低于此值</summary>
        public int DeathMinDanger { get { return V[93]; } set { V[93] = value; } }
        /// <summary>死亡门槛二：队员出发时健康低于此值</summary>
        public int DeathMaxHealth { get { return V[94]; } set { V[94] = value; } }
        /// <summary>四个门槛全部满足时的死亡概率（万分比）</summary>
        public int DeathChance { get { return V[95]; } set { V[95] = value; } }
        /// <summary>站点状况低于此值或废弃原因为水源/疾病时，水源视为受污染</summary>
        public int WaterBad { get { return V[96]; } set { V[96] = value; } }
        /// <summary>伤亡给所在家户带来的困境</summary>
        public int ExposureHardship { get { return V[97]; } set { V[97] = value; } }
        /// <summary>试种消耗的种子量</summary>
        public int TrialUnits { get { return V[98]; } set { V[98] = value; } }
        /// <summary>试种需要的天数</summary>
        public int TrialDays { get { return V[99]; } set { V[99] = value; } }
        /// <summary>种子批次活力下限</summary>
        public int VigorMin { get { return V[100]; } set { V[100] = value; } }
        /// <summary>种子批次活力上限</summary>
        public int VigorMax { get { return V[101]; } set { V[101] = value; } }
        /// <summary>外部做法作为候选规范的初始强度</summary>
        public int PracticeStrength { get { return V[102]; } set { V[102] = value; } }
        /// <summary>外部做法被认为仍然适用的天数</summary>
        public int PracticeLifetime { get { return V[103]; } set { V[103] = value; } }
        /// <summary>非专门复原任务成功时带回做法的概率</summary>
        public int PracticeChanceSuccess { get { return V[104]; } set { V[104] = value; } }
        /// <summary>非专门复原任务大成功时带回做法的概率</summary>
        public int PracticeChanceGreat { get { return V[105]; } set { V[105] = value; } }
        /// <summary>每天有外来者到达的概率（万分比）</summary>
        public int ArrivalChance { get { return V[106]; } set { V[106] = value; } }
        /// <summary>一组外来者最多几人</summary>
        public int GroupMax { get { return V[107]; } set { V[107] = value; } }
        /// <summary>外来者等待决定的天数</summary>
        public int WaitDays { get { return V[108]; } set { V[108] = value; } }
        /// <summary>搁置延长的天数</summary>
        public int DeferDays { get { return V[109]; } set { V[109] = value; } }
        /// <summary>最多搁置几次</summary>
        public int MaxDefers { get { return V[110]; } set { V[110] = value; } }
        /// <summary>同时等待决定的外来者组数</summary>
        public int PendingMax { get { return V[111]; } set { V[111] = value; } }
        /// <summary>移民权重</summary>
        public int WeightMigrant { get { return V[112]; } set { V[112] = value; } }
        /// <summary>难民权重</summary>
        public int WeightRefugee { get { return V[113]; } set { V[113] = value; } }
        /// <summary>返乡探险者权重（没有迁出者可返时改为移民）</summary>
        /// <summary>成年外来者年龄下限（年）</summary>
        public int VisitorAgeMin { get { return V[114]; } set { V[114] = value; } }
        /// <summary>成年外来者年龄上限（年）</summary>
        public int VisitorAgeMax { get { return V[115]; } set { V[115] = value; } }
        /// <summary>外来者健康下限</summary>
        public int VisitorHealthMin { get { return V[116]; } set { V[116] = value; } }
        /// <summary>外来者健康上限</summary>
        public int VisitorHealthMax { get { return V[117]; } set { V[117] = value; } }
        /// <summary>难民的健康扣减</summary>
        public int RefugeeHealthCut { get { return V[118]; } set { V[118] = value; } }
        /// <summary>外来者技能下限</summary>
        public int VisitorSkillMin { get { return V[119]; } set { V[119] = value; } }
        /// <summary>外来者技能上限</summary>
        public int VisitorSkillMax { get { return V[120]; } set { V[120] = value; } }
        /// <summary>迁出者最早可能返回的天数</summary>
        public int ReturnDelay { get { return V[121]; } set { V[121] = value; } }
        /// <summary>过了延迟后每天返回的概率</summary>
        public int ReturnChance { get { return V[122]; } set { V[122] = value; } }
        /// <summary>临时收留的天数</summary>
        public int HostDays { get { return V[123]; } set { V[123] = value; } }
        /// <summary>收留每人每天的口粮</summary>
        public int HostFood { get { return V[124]; } set { V[124] = value; } }
        /// <summary>接纳事件在亲历者记忆中的情绪强度</summary>
        public int ArrivalEmotion { get { return V[125]; } set { V[125] = value; } }
        /// <summary>迁出判断的间隔天数</summary>
        public int MigrateInterval { get { return V[126]; } set { V[126] = value; } }
        /// <summary>困境权重</summary>
        public int MigWHardship { get { return V[127]; } set { V[127] = value; } }
        /// <summary>长期短缺权重</summary>
        public int MigWShortage { get { return V[128]; } set { V[128] = value; } }
        /// <summary>生效规范的压力权重</summary>
        public int MigWNorm { get { return V[129]; } set { V[129] = value; } }
        /// <summary>外部机会权重</summary>
        public int MigWOpportunity { get { return V[130]; } set { V[130] = value; } }
        /// <summary>政策每升一级对迁出压力的削减</summary>
        public int MigPolicyBrake { get { return V[131]; } set { V[131] = value; } }
        /// <summary>每个未成年家人对迁出压力的削减</summary>
        public int MigBondBrake { get { return V[132]; } set { V[132] = value; } }
        /// <summary>迁出压力达到此值才会考虑</summary>
        public int MigThreshold { get { return V[133]; } set { V[133] = value; } }
        /// <summary>达到阈值后每次判断的迁出概率</summary>
        public int MigChance { get { return V[134]; } set { V[134] = value; } }
        /// <summary>连续食物短缺多少天计为长期短缺</summary>
        public int MigShortageDays { get { return V[135]; } set { V[135] = value; } }
        /// <summary>在世人口不高于此值时不再迁出</summary>
        public int MigMinPopulation { get { return V[136]; } set { V[136] = value; } }
        /// <summary>每年最多迁出几个家户</summary>
        public int MigMaxPerYear { get { return V[137]; } set { V[137] = value; } }
        /// <summary>迁出给最近邻家户带来的困境</summary>
        public int MigNeighborHardship { get { return V[138]; } set { V[138] = value; } }
        /// <summary>迁出事件在邻居记忆中的情绪强度</summary>
        public int MigEmotion { get { return V[139]; } set { V[139] = value; } }
        /// <summary>商人数量</summary>
        public int TraderCount { get { return V[140]; } set { V[140] = value; } }
        /// <summary>每次来访停留天数</summary>
        public int TraderStay { get { return V[141]; } set { V[141] = value; } }
        /// <summary>相邻商人起始日的间隔</summary>
        public int VisitSpacing { get { return V[142]; } set { V[142] = value; } }
        /// <summary>来访日的确定性抖动</summary>
        public int VisitJitter { get { return V[143]; } set { V[143] = value; } }
        /// <summary>每位商人供货的资源种类数</summary>
        public int OfferKinds { get { return V[144]; } set { V[144] = value; } }
        /// <summary>每位商人想要的资源种类数</summary>
        public int WantKinds { get { return V[145]; } set { V[145] = value; } }
        /// <summary>商人每种供货的库存上限</summary>
        public int StockCap { get { return V[146]; } set { V[146] = value; } }
        /// <summary>每次来访补货的比例（占库存上限）</summary>
        public int RefillPermille { get { return V[147]; } set { V[147] = value; } }
        /// <summary>本地库存低于此值时开始涨价</summary>
        public int ScarceStock { get { return V[148]; } set { V[148] = value; } }
        /// <summary>本地库存为 0 时买价最多上浮的千分比</summary>
        public int ScarcityGain { get { return V[149]; } set { V[149] = value; } }
        /// <summary>商人买卖价差（每侧千分比）</summary>
        public int Spread { get { return V[150]; } set { V[150] = value; } }
        /// <summary>商人库存见底时买价上浮的千分比</summary>
        public int AvailGain { get { return V[151]; } set { V[151] = value; } }
        /// <summary>商人想要的东西收购价上浮</summary>
        public int DesiredBonus { get { return V[152]; } set { V[152] = value; } }
        /// <summary>商人不想要的东西收购价下压</summary>
        public int UndesiredCut { get { return V[153]; } set { V[153] = value; } }
        /// <summary>商人关系的初始值</summary>
        public int RelationStart { get { return V[154]; } set { V[154] = value; } }
        /// <summary>关系满分与零分之间的价格摆幅</summary>
        public int RelationEffect { get { return V[155]; } set { V[155] = value; } }
        /// <summary>一笔交易后的关系增量</summary>
        public int RelationFair { get { return V[156]; } set { V[156] = value; } }
        /// <summary>拒绝报价的关系损失</summary>
        public int RelationReject { get { return V[157]; } set { V[157] = value; } }
        /// <summary>每年向初始值回归的幅度</summary>
        public int RelationDrift { get { return V[158]; } set { V[158] = value; } }
        /// <summary>每次来访每位商人最多成交的价值</summary>
        public int VisitValueCap { get { return V[159]; } set { V[159] = value; } }
        /// <summary>搁置交易延长的停留天数</summary>
        public int DeferExtend { get { return V[160]; } set { V[160] = value; } }
        /// <summary>每次来访最多搁置几次</summary>
        public int TradeMaxDefers { get { return V[161]; } set { V[161] = value; } }
        /// <summary>交易在记忆中的情绪强度</summary>
        public int TradeEmotion { get { return V[162]; } set { V[162] = value; } }
        /// <summary>不利交易的损失强度</summary>
        public int TradeBadLoss { get { return V[163]; } set { V[163] = value; } }
        /// <summary>同一家户的救急购买达到此次数后产生储备规范候选</summary>
        public int StorageNormTrades { get { return V[164]; } set { V[164] = value; } }
        /// <summary>资源 food 的基础价值（每单位）</summary>
        public int ValueFood { get { return V[165]; } set { V[165] = value; } }
        /// <summary>资源 seed 的基础价值（每单位）</summary>
        public int ValueSeed { get { return V[166]; } set { V[166] = value; } }
        /// <summary>资源 fuel 的基础价值（每单位）</summary>
        public int ValueFuel { get { return V[167]; } set { V[167] = value; } }
        /// <summary>资源 timber 的基础价值（每单位）</summary>
        public int ValueTimber { get { return V[168]; } set { V[168] = value; } }
        /// <summary>资源 fiber 的基础价值（每单位）</summary>
        public int ValueFiber { get { return V[169]; } set { V[169] = value; } }
        /// <summary>资源 lumber 的基础价值（每单位）</summary>
        public int ValueLumber { get { return V[170]; } set { V[170] = value; } }
        /// <summary>资源 cloth 的基础价值（每单位）</summary>
        public int ValueCloth { get { return V[171]; } set { V[171] = value; } }
        /// <summary>资源 tools 的基础价值（每单位）</summary>
        public int ValueTools { get { return V[172]; } set { V[172] = value; } }
        /// <summary>资源 clothing 的基础价值（每单位）</summary>
        public int ValueClothing { get { return V[173]; } set { V[173] = value; } }
        /// <summary>资源 stone 的基础价值（每单位）</summary>
        public int ValueStone { get { return V[174]; } set { V[174] = value; } }
        /// <summary>资源 clay 的基础价值（每单位）</summary>
        public int ValueClay { get { return V[175]; } set { V[175] = value; } }
        /// <summary>资源 preserved 的基础价值（每单位）</summary>
        public int ValuePreserved { get { return V[176]; } set { V[176] = value; } }
        /// <summary>资源 brick 的基础价值（每单位）</summary>
        public int ValueBrick { get { return V[177]; } set { V[177] = value; } }

        public void Validate()
        {
            if (V == null || V.Length != Count) throw new ArgumentException("external参数数量不对");
            for (int i = 0; i < Count; i++)
            {
                if (V[i] < Min[i] || V[i] > Max[i]) throw new ArgumentException("external." + Names[i] + " 必须在 " + Min[i] + " 到 " + Max[i] + " 之间");
            }
            if (SiteCountMin > SiteCountMax) throw new ArgumentException("external.SiteCountMin 不能大于 SiteCountMax");
            if (AgeMinYears > AgeMaxYears) throw new ArgumentException("external.AgeMinYears 不能大于 AgeMaxYears");
            if (PoolMin > PoolMax) throw new ArgumentException("external.PoolMin 不能大于 PoolMax");
            if (ConditionMin > ConditionMax) throw new ArgumentException("external.ConditionMin 不能大于 ConditionMax");
            if (SeedQtyMin > SeedQtyMax) throw new ArgumentException("external.SeedQtyMin 不能大于 SeedQtyMax");
            if (CrewMin > CrewMax) throw new ArgumentException("external.CrewMin 不能大于 CrewMax");
            if (BandPartial > BandSuccess) throw new ArgumentException("external.BandPartial 不能大于 BandSuccess");
            if (BandSuccess > BandGreat) throw new ArgumentException("external.BandSuccess 不能大于 BandGreat");
            if (RewardPartial > RewardSuccess) throw new ArgumentException("external.RewardPartial 不能大于 RewardSuccess");
            if (RewardSuccess > RewardGreat) throw new ArgumentException("external.RewardSuccess 不能大于 RewardGreat");
            if (QualityFailure > QualityPartial) throw new ArgumentException("external.QualityFailure 不能大于 QualityPartial");
            if (QualityPartial > QualitySuccess) throw new ArgumentException("external.QualityPartial 不能大于 QualitySuccess");
            if (QualitySuccess > QualityGreat) throw new ArgumentException("external.QualitySuccess 不能大于 QualityGreat");
            if (VigorMin > VigorMax) throw new ArgumentException("external.VigorMin 不能大于 VigorMax");
            if (VisitorAgeMin > VisitorAgeMax) throw new ArgumentException("external.VisitorAgeMin 不能大于 VisitorAgeMax");
            if (VisitorHealthMin > VisitorHealthMax) throw new ArgumentException("external.VisitorHealthMin 不能大于 VisitorHealthMax");
            if (VisitorSkillMin > VisitorSkillMax) throw new ArgumentException("external.VisitorSkillMin 不能大于 VisitorSkillMax");
            if (PracticeChanceSuccess > PracticeChanceGreat) throw new ArgumentException("external.PracticeChanceSuccess 不能大于 PracticeChanceGreat");
            if (RetreatCons > RetreatBal) throw new ArgumentException("external.RetreatCons 不能大于 RetreatBal");
            if (RetreatBal > RetreatAggr) throw new ArgumentException("external.RetreatBal 不能大于 RetreatAggr");
            if (FamPartial > FamSuccess) throw new ArgumentException("external.FamPartial 不能大于 FamSuccess");
            if (SkillFailure > SkillPartial) throw new ArgumentException("external.SkillFailure 不能大于 SkillPartial");
            if (SkillPartial > SkillSuccess) throw new ArgumentException("external.SkillPartial 不能大于 SkillSuccess");
            if (SkillSuccess > SkillGreat) throw new ArgumentException("external.SkillSuccess 不能大于 SkillGreat");
            if (MinDistance + 2 > MaxDistance) throw new ArgumentException("external.site.max_distance 必须比 min_distance 至少大 2");
        }

        public ulong Fingerprint()
        {
            HashSerializer h = new HashSerializer();
            for (int i = 0; i < Count; i++) { int v = V[i]; h.Serialize(ref v); }
            return h.Hash;
        }
    }
}
