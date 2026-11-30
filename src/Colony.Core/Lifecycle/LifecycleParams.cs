using System;
using Colony.Core.Kernel;

namespace Colony.Core.Lifecycle
{
    /// <summary>
    /// 人口生命周期参数（出生、死亡、困境、后果的全部数值都是游戏设计参数，暂定值，待平衡）。
    /// 按 (节, 键) 登记在 Names 里，属性按下标读取 V。
    /// </summary>
    public sealed class LifecycleParams
    {
        public const int Count = 36;
        public static readonly string[] Names = new string[]
        {
            "birth.fertile_min_years",
            "birth.fertile_max_years",
            "birth.chance_per_10k",
            "birth.min_health",
            "birth.spacing_days",
            "birth.hardship_cut_permille",
            "birth.household_max",
            "birth.newborn_health",
            "birth.newborn_stamina",
            "birth.severity",
            "birth.parent_emotion",
            "death.age_start_years",
            "death.age_hazard_per_year_100k",
            "death.collapse_health",
            "death.collapse_hazard_100k",
            "death.severity_threshold",
            "death.severity_hazard_per_100",
            "death.child_factor_permille",
            "death.elder_factor_permille",
            "death.severity",
            "death.memory_emotion",
            "death.memory_loss",
            "labor.worker_permille",
            "labor.elderly_permille",
            "outbreak.min_onsets",
            "outbreak.memory_emotion",
            "outbreak.memory_loss",
            "household.hardship_decay_permille",
            "household.hardship_death",
            "household.hardship_flood",
            "household.hardship_outbreak",
            "household.orphan_adoption",
            "flood.land_damage",
            "skill.milestone_step",
            "skill.memory_emotion",
            "reserve.slots"
        };
        private static readonly int[] Min = new int[] { 12, 12, 0, 0, 0, 0, 2, 1, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 2, 0, 0, 0, 0, 0, 0, 0, 0, 10, 0, 0 };
        private static readonly int[] Max = new int[] { 60, 60, 10000, 1000, 3600, 1000, 64, 1000, 1000, 1000, 1000, 150, 100000, 1000, 100000, 1000, 100000, 4000, 4000, 1000, 1000, 1000, 1000, 1000, 64, 1000, 1000, 1000, 1000, 1000, 1000, 1, 1000, 1000, 1000, 512 };

        public int[] V = new int[Count];

        /// <summary>可生育的最小年龄（岁）</summary>
        public int FertileMinYears { get { return V[0]; } set { V[0] = value; } }
        /// <summary>可生育的最大年龄（岁）</summary>
        public int FertileMaxYears { get { return V[1]; } set { V[1] = value; } }
        /// <summary>符合条件的家户每天出生的概率（万分比，未计困境折扣）</summary>
        public int BirthChance10k { get { return V[2]; } set { V[2] = value; } }
        /// <summary>父母健康不低于它才计入可生育成人</summary>
        public int BirthMinHealth { get { return V[3]; } set { V[3] = value; } }
        /// <summary>同一家户两次出生之间的最短间隔（天）</summary>
        public int BirthSpacingDays { get { return V[4]; } set { V[4] = value; } }
        /// <summary>家户困境为满（1000）时出生概率被削掉的千分比</summary>
        public int BirthHardshipCut { get { return V[5]; } set { V[5] = value; } }
        /// <summary>家户在世人数达到它就不再出生</summary>
        public int HouseholdMax { get { return V[6]; } set { V[6] = value; } }
        /// <summary>新生儿初始健康</summary>
        public int NewbornHealth { get { return V[7]; } set { V[7] = value; } }
        /// <summary>新生儿初始体力</summary>
        public int NewbornStamina { get { return V[8]; } set { V[8] = value; } }
        /// <summary>出生事件的严重度</summary>
        public int BirthSeverity { get { return V[9]; } set { V[9] = value; } }
        /// <summary>父母对出生的情绪强度（记忆用）</summary>
        public int BirthEmotion { get { return V[10]; } set { V[10] = value; } }
        /// <summary>高龄死亡风险开始累加的年龄（岁）</summary>
        public int AgeStartYears { get { return V[11]; } set { V[11] = value; } }
        /// <summary>超过起始年龄后每多一岁，每天增加的死亡概率（十万分比）</summary>
        public int AgeHazard { get { return V[12]; } set { V[12] = value; } }
        /// <summary>健康不高于它视为濒危</summary>
        public int CollapseHealth { get { return V[13]; } set { V[13] = value; } }
        /// <summary>濒危时每天的死亡概率（十万分比）</summary>
        public int CollapseHazard { get { return V[14]; } set { V[14] = value; } }
        /// <summary>单项疾病严重度超过它才增加死亡概率</summary>
        public int SeverityThreshold { get { return V[15]; } set { V[15] = value; } }
        /// <summary>严重度每超过门槛 100 点，每天增加的死亡概率（十万分比）</summary>
        public int SeverityHazard { get { return V[16]; } set { V[16] = value; } }
        /// <summary>儿童的疾病与濒危死亡概率倍数（千分比）</summary>
        public int ChildFactor { get { return V[17]; } set { V[17] = value; } }
        /// <summary>老人的疾病与濒危死亡概率倍数（千分比）</summary>
        public int ElderFactor { get { return V[18]; } set { V[18] = value; } }
        /// <summary>死亡事件的严重度</summary>
        public int DeathSeverity { get { return V[19]; } set { V[19] = value; } }
        /// <summary>亲历死亡者的情绪强度（记忆用）</summary>
        public int DeathEmotion { get { return V[20]; } set { V[20] = value; } }
        /// <summary>亲历死亡者的损失强度（记忆用）</summary>
        public int DeathLoss { get { return V[21]; } set { V[21] = value; } }
        /// <summary>劳动年龄的人对家户劳动力的贡献（千分比）</summary>
        public int WorkerLabor { get { return V[22]; } set { V[22] = value; } }
        /// <summary>老年人对家户劳动力的贡献（千分比）</summary>
        public int ElderlyLabor { get { return V[23]; } set { V[23] = value; } }
        /// <summary>一天内新发病达到这个人数记为一次疾病暴发</summary>
        public int OutbreakMinOnsets { get { return V[24]; } set { V[24] = value; } }
        /// <summary>亲历暴发者的情绪强度（记忆用）</summary>
        public int OutbreakEmotion { get { return V[25]; } set { V[25] = value; } }
        /// <summary>亲历暴发者的损失强度（记忆用）</summary>
        public int OutbreakLoss { get { return V[26]; } set { V[26] = value; } }
        /// <summary>家户困境每天衰减的千分比</summary>
        public int HardshipDecay { get { return V[27]; } set { V[27] = value; } }
        /// <summary>家户成员死亡增加的困境</summary>
        public int HardshipDeath { get { return V[28]; } set { V[28] = value; } }
        /// <summary>家户受洪水影响增加的困境</summary>
        public int HardshipFlood { get { return V[29]; } set { V[29] = value; } }
        /// <summary>家户成员卷入疾病暴发增加的困境</summary>
        public int HardshipOutbreak { get { return V[30]; } set { V[30] = value; } }
        /// <summary>孤儿（家里没有在世的非儿童）是否被其他家户收养</summary>
        public int OrphanAdoption { get { return V[31]; } set { V[31] = value; } }
        /// <summary>一次洪水给被淹格子增加的土地损伤（千分比，上限 1000）</summary>
        public int LandDamage { get { return V[32]; } set { V[32] = value; } }
        /// <summary>技能每跨过这个步长记一次成长里程碑</summary>
        public int MilestoneStep { get { return V[33]; } set { V[33] = value; } }
        /// <summary>技能里程碑的情绪强度（记忆用）</summary>
        public int SkillEmotion { get { return V[34]; } set { V[34] = value; } }
        /// <summary>为出生预留的人口位置数</summary>
        public int ReserveSlots { get { return V[35]; } set { V[35] = value; } }

        public void Validate()
        {
            if (V == null || V.Length != Count) throw new ArgumentException("生命周期参数数量不对");
            for (int i = 0; i < Count; i++)
            {
                if (V[i] < Min[i] || V[i] > Max[i]) throw new ArgumentException("lifecycle." + Names[i] + " 必须在 " + Min[i] + " 到 " + Max[i] + " 之间");
            }
            if (FertileMinYears > FertileMaxYears) throw new ArgumentException("lifecycle.birth.fertile_min_years 不能大于 fertile_max_years");
        }

        public ulong Fingerprint()
        {
            HashSerializer h = new HashSerializer();
            for (int i = 0; i < Count; i++) { int v = V[i]; h.Serialize(ref v); }
            return h.Hash;
        }
    }
}
