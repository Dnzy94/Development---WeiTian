using System;

namespace Colony.Core.Outcome
{
    /// <summary>
    /// 场景（S10 最小版）：一次批量模拟的"题目"——时长、节拍，以及结局如何判定。
    /// 它不是新的模拟状态：不进存档、不进哈希，只被运行器与观察者读取。
    /// 游戏设计参数（暂定，可调）：VictoryPopulation、ShortageBelowPermille、MajorShortageDays。
    /// 技术参数：TicksPerDay。
    /// </summary>
    public sealed class Scenario
    {
        public string Id;
        public string Name;
        /// <summary>模拟年数（每年 DaysPerMonth × MonthsPerYear 天，见 SimConfig）。</summary>
        public int Years;
        public int TicksPerDay;
        /// <summary>胜利所需的最终存活人数；-1 表示"不少于初始人数"（站稳脚跟）。</summary>
        public int VictoryPopulation;
        /// <summary>食物满足度低于这个千分比的那一天算"短缺日"（现有系统用 &lt; 1000 判断短缺）。</summary>
        public int ShortageBelowPermille;
        /// <summary>连续这么多个短缺日算一次"重大短缺"。</summary>
        public int MajorShortageDays;

        /// <summary>标准聚落：默认内容、10 年、站稳脚跟即胜利。</summary>
        public static Scenario Standard()
        {
            Scenario s = new Scenario();
            s.Id = "standard";
            s.Name = "Standard Settlement";
            s.Years = 10;
            s.TicksPerDay = 4;
            s.VictoryPopulation = -1;
            s.ShortageBelowPermille = 1000;
            s.MajorShortageDays = 7;
            return s;
        }

        public static Scenario ById(string id)
        {
            if (id == "standard") return Standard();
            throw new ArgumentException("未知场景: " + id);
        }

        public Scenario WithYears(int years)
        {
            Scenario s = (Scenario)MemberwiseClone();
            s.Years = years;
            return s;
        }

        public void Validate()
        {
            if (string.IsNullOrEmpty(Id)) throw new ArgumentException("场景需要 Id");
            if (Years < 1 || Years > 1000) throw new ArgumentException("场景年数必须在 1 到 1000 之间: " + Years);
            if (TicksPerDay < 1 || TicksPerDay > 64) throw new ArgumentException("TicksPerDay 必须在 1 到 64 之间: " + TicksPerDay);
            if (VictoryPopulation < -1) throw new ArgumentException("VictoryPopulation 不能小于 -1");
            if (ShortageBelowPermille < 0 || ShortageBelowPermille > 1000) throw new ArgumentException("ShortageBelowPermille 必须在 0 到 1000 之间");
            if (MajorShortageDays < 1) throw new ArgumentException("MajorShortageDays 必须至少为 1");
        }

        /// <summary>纯函数的胜利判定：活到时限（没有灭绝）且最终人数达标。</summary>
        public bool IsVictory(int initialPopulation, int finalPopulation, bool extinct)
        {
            if (extinct || finalPopulation <= 0) return false;
            int need = VictoryPopulation < 0 ? initialPopulation : VictoryPopulation;
            return finalPopulation >= need;
        }
    }

    /// <summary>
    /// 连续短缺计数器（纯逻辑，便于单独测试）：每天喂一次"今天是否短缺"，得到短缺日总数与重大短缺次数。
    /// 一次连续短缺只在刚好达到 MajorShortageDays 的那一天计一次。
    /// </summary>
    public sealed class ShortageCounter
    {
        private readonly int _majorDays;
        private int _streak;
        private int _days;
        private int _major;
        private int _longest;

        public ShortageCounter(int majorDays)
        {
            if (majorDays < 1) throw new ArgumentOutOfRangeException("majorDays");
            _majorDays = majorDays;
        }

        public int ShortageDays { get { return _days; } }
        public int MajorShortages { get { return _major; } }
        public int LongestStreak { get { return _longest; } }

        public void Day(bool shortage)
        {
            if (!shortage) { _streak = 0; return; }
            _days++;
            _streak++;
            if (_streak > _longest) _longest = _streak;
            if (_streak == _majorDays) _major++;
        }
    }
}
