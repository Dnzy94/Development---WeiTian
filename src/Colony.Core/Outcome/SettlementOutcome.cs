using System.Text;

namespace Colony.Core.Outcome
{
    /// <summary>
    /// 一次模拟的结局。全部字段由现有的权威状态、事件与账本派生（见 OutcomeObserver），
    /// 没有第二套模拟状态；不进存档、不进哈希。只含整数与布尔，输出与平台无关。
    /// </summary>
    public sealed class SettlementOutcome
    {
        public string ScenarioId;
        public ulong Seed;

        // 人口
        public int InitialPopulation;
        public int FinalPopulation;
        public int PeakPopulation;
        public int Births;
        public int Deaths;
        public int MigrationIn;
        public int MigrationOut;
        /// <summary>迁出者中已作为"返乡探险者"回到门口的人数（回来的人若被接纳，是以新人身份计入迁入的）。</summary>
        public int MigrationReturned;
        /// <summary>期末人口与"初始 + 出生 + 迁入 − 迁出 − 死亡"之差。当前模型下预期为 0；仅用于诊断，不作为断言前提。</summary>
        public int BalanceResidual;
        /// <summary>家户总数（当前模型下不会增长，见审计 A2）。</summary>
        public int Households;

        /// <summary>期末剩余的人员槽位（审计 A1：槽位用完后出生静默失败、迁入被拒）。</summary>
        public int FreeSlots;
        /// <summary>第一次观察到槽位用完的模拟日（相对开始）；没有用完为 -1。</summary>
        public int SlotsExhaustedDay;

        // 存续
        public bool Survived;
        public bool Victory;
        public bool Extinct;
        /// <summary>从开始到结束（或灭绝）经过的模拟日数。</summary>
        public int SurvivalDays;
        /// <summary>灭绝发生在第几个模拟日；没有灭绝为 -1。</summary>
        public int ExtinctionDay;

        // 危机
        public int ShortageDays;
        public int MajorShortages;
        public int LongestShortageDays;
        public int Floods;
        public int Outbreaks;

        // 教育
        public long TeacherDays;
        public long SkillGain;
        public long LostCapacityPermille;

        // 外部世界
        public int Expeditions;
        public int ExpeditionsReturned;
        public int Trades;

        // ---- S10 人口学仪表（只读派生；见 DemographicProbe） ----

        /// <summary>按死因链首位（贡献最大者）统计的死亡，下标是 Lifecycle.Cause。</summary>
        public int[] DeathsByCause = new int[0];
        /// <summary>死因链里出现过该死因（任一位置）的死亡数。</summary>
        public int[] DeathsCauseInChain = new int[0];
        /// <summary>按现有年龄段（Needs 的 AgeBand：0 儿童、1 工人、2 老人）统计的死亡。</summary>
        public int[] DeathsByBand = new int[3];
        /// <summary>读到死因链的死亡总数（不含迁出者）；应与 Deaths 相等。</summary>
        public int DeathsTallied;
        public long DeathAgeYearsSum;
        /// <summary>死亡时健康 ≤ 崩溃阈值（死亡概率里的"健康崩溃项"在起作用）。</summary>
        public int DeathsCollapseTermActive;
        /// <summary>…且当时没有任何活动疾病（死因链里会被标成 Age）。</summary>
        public int DeathsCollapseNoDisease;
        public int DeathsWithActiveDisease;
        public int DeathsWithActiveRespiratory;
        public int DeathsDuringFoodDeficit;
        public int DeathsDuringFuelDeficit;
        public int DeathsDuringWaterDeficit;
        public int DeathsOutsideObservedDays;

        public int IllnessOnsets;
        /// <summary>下标是 HealthModel 的疾病编号（0 肠道、1 呼吸道、2 湿地、3 营养、4 外伤）。</summary>
        public int[] OnsetsByDisease = new int[0];
        public int[] RespiratoryOnsetsByYear = new int[0];

        public int FoodDeficitDays;
        public int FuelDeficitDays;
        /// <summary>安全水满足度目前没有任何系统写入，恒为参数值，所以这一项在当前内容下恒为 0 或恒为整个时长。</summary>
        public int WaterDeficitDays;
        public int MaxFoodDeficitStreak;
        public int MaxFuelDeficitStreak;
        public int MaxWaterDeficitStreak;

        public long FertileAdultDays;
        public long HouseholdDays;
        public long EligibleHouseholdDays;
        public long BirthAttempts;
        public int FunnelBirths;
        public long BlockedReserve;
        public long BlockedSpacing;
        public long BlockedInsufficientAdults;
        public long BlockedHouseholdMax;
        public long BlockedZeroChance;
        /// <summary>同日有迁入/迁出，出生漏斗在那一天可能与 Births() 的判断时刻不一致的天数。</summary>
        public int FunnelUncertainDays;

        public bool SameAs(SettlementOutcome o)
        {
            return o != null && ToString() == o.ToString();
        }

        public override string ToString()
        {
            StringBuilder b = new StringBuilder();
            b.Append(ScenarioId).Append(" seed=").Append(Seed);
            b.Append(" pop=").Append(InitialPopulation).Append('/').Append(PeakPopulation).Append('/').Append(FinalPopulation);
            b.Append(" births=").Append(Births).Append(" deaths=").Append(Deaths);
            b.Append(" in=").Append(MigrationIn).Append(" out=").Append(MigrationOut).Append(" back=").Append(MigrationReturned);
            b.Append(" residual=").Append(BalanceResidual).Append(" households=").Append(Households).Append(" slots=").Append(FreeSlots).Append('/').Append(SlotsExhaustedDay);
            b.Append(" survived=").Append(Survived ? 1 : 0).Append(" victory=").Append(Victory ? 1 : 0);
            b.Append(" days=").Append(SurvivalDays).Append(" extinct=").Append(ExtinctionDay);
            b.Append(" shortage=").Append(ShortageDays).Append('/').Append(MajorShortages).Append('/').Append(LongestShortageDays);
            b.Append(" floods=").Append(Floods).Append(" outbreaks=").Append(Outbreaks);
            b.Append(" edu=").Append(TeacherDays).Append('/').Append(SkillGain).Append('/').Append(LostCapacityPermille);
            b.Append(" ext=").Append(Expeditions).Append('/').Append(ExpeditionsReturned).Append('/').Append(Trades);
            b.Append(" dcause=").Append(Join(DeathsByCause)).Append(" dband=").Append(Join(DeathsByBand));
            b.Append(" dcollapse=").Append(DeathsCollapseTermActive).Append('/').Append(DeathsCollapseNoDisease);
            b.Append(" dact=").Append(DeathsWithActiveDisease).Append('/').Append(DeathsWithActiveRespiratory);
            b.Append(" ddef=").Append(DeathsDuringFoodDeficit).Append('/').Append(DeathsDuringFuelDeficit).Append('/').Append(DeathsDuringWaterDeficit);
            b.Append(" onsets=").Append(IllnessOnsets).Append('[').Append(Join(OnsetsByDisease)).Append("] resp/yr=").Append(Join(RespiratoryOnsetsByYear));
            b.Append(" def=").Append(FoodDeficitDays).Append('/').Append(FuelDeficitDays).Append('/').Append(WaterDeficitDays);
            b.Append(" streak=").Append(MaxFoodDeficitStreak).Append('/').Append(MaxFuelDeficitStreak).Append('/').Append(MaxWaterDeficitStreak);
            b.Append(" funnel=").Append(FertileAdultDays).Append('/').Append(HouseholdDays).Append('/').Append(EligibleHouseholdDays).Append('/').Append(BirthAttempts).Append('/').Append(FunnelBirths);
            b.Append(" blocked=").Append(BlockedReserve).Append('/').Append(BlockedSpacing).Append('/').Append(BlockedInsufficientAdults).Append('/').Append(BlockedHouseholdMax).Append('/').Append(BlockedZeroChance);
            b.Append(" uncertain=").Append(FunnelUncertainDays);
            return b.ToString();
        }

        private static string Join(int[] values)
        {
            StringBuilder b = new StringBuilder();
            for (int i = 0; i < values.Length; i++) { if (i > 0) b.Append(','); b.Append(values[i]); }
            return b.ToString();
        }
    }
}
