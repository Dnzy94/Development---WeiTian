using System;

namespace Colony.Core.Outcome
{
    /// <summary>
    /// S10 校准参数（ADR-0030）：只属于 S10 的游戏设计参数，字段与 content/calibration.json 一一对应。
    /// 它们只通过既有系统的"装配期钩子"生效（例如 <c>HealthSystem.ConfigureRespiratoryAggravateCold01C</c>），
    /// 不改 M0–S9 的冻结参数文件与夹具。全部取 0 时，模拟行为与 M0–S9 逐字节相同。
    /// 当前数值是 Calibration v1 的暂定值，不是最终设计。
    /// </summary>
    public sealed class CalibrationParams
    {
        /// <summary>
        /// respiratory.aggravate_cold_01c：呼吸道病只有在"有效寒冷"（已扣除燃料保护）超过它时才加重，否则好转。
        /// 设计意图：取暖充足的家里，病人在冬天也能好起来；燃料不足（或极端寒潮）时病情恶化。
        /// 0 = 旧行为（任何一点有效寒冷都加重）。
        /// </summary>
        public int RespiratoryAggravateCold01C;

        public void Validate()
        {
            if (RespiratoryAggravateCold01C < 0 || RespiratoryAggravateCold01C > 1000)
                throw new ArgumentException("respiratory.aggravate_cold_01c 必须在 0 到 1000 之间");
        }

        /// <summary>全部为 0：等价于没有校准（M0–S9 行为）。</summary>
        public static CalibrationParams None()
        {
            return new CalibrationParams();
        }
    }
}
