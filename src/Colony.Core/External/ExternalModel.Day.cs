using System;
using Colony.Core.Kernel;

namespace Colony.Core.External
{
    /// <summary>每日结算与命令入口。</summary>
    public sealed partial class ExternalModel
    {
        /// <summary>
        /// 结算一天。顺序固定：短缺计数、年度回归、出发、归来、试种、来访者、商人、迁出、做法过期。
        /// 外部世界排在所有既有系统之后，所以事件日志里它的事件日期不早于前面系统当天的事件。
        /// </summary>
        internal void StepDay(int day)
        {
            if (_health.FoodSupplyPermille < 1000) _st.ShortageStreak++; else _st.ShortageStreak = 0;
            if (day % ModelConstants.Days == 0) YearlyDrift();
            DepartDue(day);
            ReturnDue(day);
            ResolveTrials(day);
            StepVisitors(day);
            StepTraders(day);
            StepMigration(day);
            ExpirePractices(day);
            // 外部系统排在最后：同一天内人口（本系统与生命周期）的变化在这里统一同步到需求状态，存档才与人口一致。
            _needs.Resync();
            _st.ProcessedDays++;
        }

        /// <summary>命令格式不合法（例如没有领队）：只计数。</summary>
        internal void RejectCommand()
        {
            _st.Rejected++;
        }
    }
}
