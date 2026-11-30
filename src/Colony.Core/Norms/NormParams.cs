using System;
using Colony.Core.Kernel;

namespace Colony.Core.Norms
{
    /// <summary>
    /// 规范、代际记忆与调查的参数（全部是游戏设计参数，暂定值，待平衡）。按 (节, 键) 登记在 Names 里，属性按下标读取 V。
    /// </summary>
    public sealed class NormParams
    {
        public const int Count = 57;
        public static readonly string[] Names = new string[]
        {
            "evidence.heard_permille",
            "evidence.tradition_permille",
            "evidence.unexposed_permille",
            "evidence.gain_permille",
            "evidence.sum_cap",
            "threshold.candidate",
            "threshold.notice",
            "threshold.active",
            "threshold.weaken",
            "threshold.obsolete",
            "threshold.revive",
            "dynamics.rise",
            "dynamics.fall",
            "dynamics.quiet_unit_days",
            "dynamics.contra_step",
            "dynamics.revive_gap_days",
            "dynamics.dry_unit_days",
            "community.min_households",
            "community.cost_permille",
            "distortion.permille",
            "distortion.hardship_high",
            "distortion.hardship_low",
            "inherit.max_per_person",
            "inherit.conf_permille",
            "inherit.emotion_permille",
            "inherit.loss_permille",
            "inherit.min_story_weight",
            "effect.avoid_farming",
            "effect.safety_risky",
            "effect.storage_cooking",
            "effect.seasonal_forestry",
            "effect.work_trade",
            "effect.season_window_days",
            "effect.weakened_permille",
            "cost.accept",
            "cost.revise",
            "cost.suspend",
            "cost.reject",
            "cost.friction_permille",
            "cost.uninformed_extra_permille",
            "cost.type_avoidance",
            "cost.type_seasonal",
            "cost.type_storage",
            "cost.type_safety",
            "cost.type_work",
            "cost.accept_push",
            "cost.reject_cap",
            "investigate.per_day",
            "investigate.gap_threshold",
            "investigate.gain_events",
            "investigate.gain_memory",
            "investigate.gain_terrain",
            "investigate.gain_environment",
            "investigate.refute",
            "investigate.interview_cost",
            "investigate.danger_threshold",
            "investigate.season_min"
        };
        private static readonly int[] Min = new int[] { 0, 0, 0, 0, 1, 1, 0, 1, 0, 0, 1, 1, 1, 1, 0, 0, 1, 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 1, 0, 0, 0, 0, 0, 0, 0, 1 };
        private static readonly int[] Max = new int[] { 1000, 1000, 1000, 10000, 100000, 1000, 1000, 1000, 1000, 1000, 1000, 1000, 1000, 3600, 1000, 3600, 3600, 64, 1000, 1000, 1000, 1000, 16, 1000, 1000, 1000, 1000, 1000000, 1000000, 1000000, 1000000, 1000000, 360, 1000, 1000, 1000, 1000, 1000, 4000, 4000, 4000, 4000, 4000, 4000, 4000, 1000, 1000, 64, 1000, 1000, 1000, 1000, 1000, 100, 1000, 1000, 64 };

        public int[] V = new int[Count];

        /// <summary>听来的故事相对亲历的证据权重（千分比）</summary>
        public int HeardShare { get { return V[0]; } set { V[0] = value; } }
        /// <summary>继承的故事相对亲历的证据权重（千分比）</summary>
        public int TraditionShare { get { return V[1]; } set { V[1] = value; } }
        /// <summary>没有被洪水直接波及的家户，洪水证据的折扣（千分比）</summary>
        public int UnexposedShare { get { return V[2]; } set { V[2] = value; } }
        /// <summary>证据总和换算成目标强度的倍数（千分比）</summary>
        public int EvidenceGain { get { return V[3]; } set { V[3] = value; } }
        /// <summary>单个规范证据总和的上限</summary>
        public int EvidenceCap { get { return V[4]; } set { V[4] = value; } }
        /// <summary>目标强度达到它才产生候选规范</summary>
        public int CandidateThreshold { get { return V[5]; } set { V[5] = value; } }
        /// <summary>强度达到它玩家才会注意到这条规范</summary>
        public int NoticeThreshold { get { return V[6]; } set { V[6] = value; } }
        /// <summary>强度达到它规范生效</summary>
        public int ActiveThreshold { get { return V[7]; } set { V[7] = value; } }
        /// <summary>生效的规范强度低于它变为减弱</summary>
        public int WeakenThreshold { get { return V[8]; } set { V[8] = value; } }
        /// <summary>减弱或候选的规范强度不高于它变为过时</summary>
        public int ObsoleteThreshold { get { return V[9]; } set { V[9] = value; } }
        /// <summary>过时的规范目标强度回到它以上可重新成为候选</summary>
        public int ReviveThreshold { get { return V[10]; } set { V[10] = value; } }
        /// <summary>强度每天最多上升</summary>
        public int Rise { get { return V[11]; } set { V[11] = value; } }
        /// <summary>强度每天最多下降</summary>
        public int Fall { get { return V[12]; } set { V[12] = value; } }
        /// <summary>距离最近一次支持性事件每过这么多天算一次反证</summary>
        public int QuietUnit { get { return V[13]; } set { V[13] = value; } }
        /// <summary>每一次反证压低的目标强度</summary>
        public int ContraStep { get { return V[14]; } set { V[14] = value; } }
        /// <summary>过时后至少过这么多天才可能复活</summary>
        public int ReviveGap { get { return V[15]; } set { V[15] = value; } }
        /// <summary>连续无积水每过这么多天，洪水类规范多一次反证（环境变化）</summary>
        public int DryUnit { get { return V[16]; } set { V[16] = value; } }
        /// <summary>同一条规范在这么多家户生效，形成社区规范</summary>
        public int CommunityMin { get { return V[17]; } set { V[17] = value; } }
        /// <summary>社区规范的玩家决定成本分摊给每个家户的千分比</summary>
        public int CommunityCost { get { return V[18]; } set { V[18] = value; } }
        /// <summary>居民版本相对真实的偏移上限（千分比），方向由家户处境决定</summary>
        public int Distortion { get { return V[19]; } set { V[19] = value; } }
        /// <summary>家户困境不低于它视为受创（夸大）</summary>
        public int HardshipHigh { get { return V[20]; } set { V[20] = value; } }
        /// <summary>家户困境低于它且没有丧亲、没被洪水波及视为安稳（淡化）</summary>
        public int HardshipLow { get { return V[21]; } set { V[21] = value; } }
        /// <summary>成年时最多继承几条家户故事</summary>
        public int InheritMax { get { return V[22]; } set { V[22] = value; } }
        /// <summary>每传一代，置信度保留的千分比</summary>
        public int InheritConf { get { return V[23]; } set { V[23] = value; } }
        /// <summary>继承时情绪保留的千分比</summary>
        public int InheritEmotion { get { return V[24]; } set { V[24] = value; } }
        /// <summary>继承时损失保留的千分比</summary>
        public int InheritLoss { get { return V[25]; } set { V[25] = value; } }
        /// <summary>故事权重不低于它才会被继承</summary>
        public int InheritMinWeight { get { return V[26]; } set { V[26] = value; } }
        /// <summary>洪水回避规范对务农岗位效用的最大扣分</summary>
        public int EffectAvoidFarming { get { return V[27]; } set { V[27] = value; } }
        /// <summary>安全规范对采矿与林业岗位效用的最大扣分</summary>
        public int EffectSafety { get { return V[28]; } set { V[28] = value; } }
        /// <summary>储备规范对烹饪岗位效用的最大加分</summary>
        public int EffectStorage { get { return V[29]; } set { V[29] = value; } }
        /// <summary>季节规范在准备窗口内对林业岗位效用的最大加分</summary>
        public int EffectSeasonal { get { return V[30]; } set { V[30] = value; } }
        /// <summary>工作与教育规范对本人最擅长岗位效用的最大加分</summary>
        public int EffectWork { get { return V[31]; } set { V[31] = value; } }
        /// <summary>季节规范的准备窗口（事件发生日之前的天数）</summary>
        public int SeasonWindow { get { return V[32]; } set { V[32] = value; } }
        /// <summary>减弱的规范效果保留的千分比</summary>
        public int WeakenedEffect { get { return V[33]; } set { V[33] = value; } }
        /// <summary>接受规范的基础社会成本（家户困境点数）</summary>
        public int CostAccept { get { return V[34]; } set { V[34] = value; } }
        /// <summary>修订规范的基础社会成本</summary>
        public int CostRevise { get { return V[35]; } set { V[35] = value; } }
        /// <summary>暂停规范的基础社会成本</summary>
        public int CostSuspend { get { return V[36]; } set { V[36] = value; } }
        /// <summary>拒绝规范的基础社会成本</summary>
        public int CostReject { get { return V[37]; } set { V[37] = value; } }
        /// <summary>与居民现状相悖时成本增加的千分比（接受弱规范、改动强规范）</summary>
        public int CostFriction { get { return V[38]; } set { V[38] = value; } }
        /// <summary>没有先调查就决定时成本增加的千分比</summary>
        public int CostUninformed { get { return V[39]; } set { V[39] = value; } }
        /// <summary>回避类规范的成本倍数（机会成本，千分比）</summary>
        public int CostTypeAvoidance { get { return V[40]; } set { V[40] = value; } }
        /// <summary>季节类规范的成本倍数</summary>
        public int CostTypeSeasonal { get { return V[41]; } set { V[41] = value; } }
        /// <summary>储备类规范的成本倍数</summary>
        public int CostTypeStorage { get { return V[42]; } set { V[42] = value; } }
        /// <summary>安全类规范的成本倍数</summary>
        public int CostTypeSafety { get { return V[43]; } set { V[43] = value; } }
        /// <summary>工作教育类规范的成本倍数</summary>
        public int CostTypeWork { get { return V[44]; } set { V[44] = value; } }
        /// <summary>接受规范时强度的推升</summary>
        public int AcceptPush { get { return V[45]; } set { V[45] = value; } }
        /// <summary>拒绝后强度上限</summary>
        public int RejectCap { get { return V[46]; } set { V[46] = value; } }
        /// <summary>每天最多几次调查</summary>
        public int InvestigatePerDay { get { return V[47]; } set { V[47] = value; } }
        /// <summary>居民版本与测得值相差不低于它算需要纠正</summary>
        public int GapThreshold { get { return V[48]; } set { V[48] = value; } }
        /// <summary>事件记录调查的置信度增益</summary>
        public int GainEvents { get { return V[49]; } set { V[49] = value; } }
        /// <summary>询问居民（记忆）调查的置信度增益</summary>
        public int GainMemory { get { return V[50]; } set { V[50] = value; } }
        /// <summary>地形与地点历史调查的置信度增益</summary>
        public int GainTerrain { get { return V[51]; } set { V[51] = value; } }
        /// <summary>环境证据调查的置信度增益</summary>
        public int GainEnvironment { get { return V[52]; } set { V[52] = value; } }
        /// <summary>测得值明显低于居民版本时给规范加的反证次数</summary>
        public int RefuteCount { get { return V[53]; } set { V[53] = value; } }
        /// <summary>询问居民给该家户增加的困境点数</summary>
        public int InterviewCost { get { return V[54]; } set { V[54] = value; } }
        /// <summary>环境证据显示危险不低于它才可能产生新的候选规范</summary>
        public int DangerThreshold { get { return V[55]; } set { V[55] = value; } }
        /// <summary>同一季节至少这么多次洪水才产生季节候选规范</summary>
        public int SeasonMin { get { return V[56]; } set { V[56] = value; } }

        public void Validate()
        {
            if (V == null || V.Length != Count) throw new ArgumentException("规范参数数量不对");
            for (int i = 0; i < Count; i++)
            {
                if (V[i] < Min[i] || V[i] > Max[i]) throw new ArgumentException("norms." + Names[i] + " 必须在 " + Min[i] + " 到 " + Max[i] + " 之间");
            }
            if (ObsoleteThreshold >= WeakenThreshold || WeakenThreshold >= ActiveThreshold) throw new ArgumentException("norms.threshold 必须满足 obsolete < weaken < active");
            if (CandidateThreshold > ActiveThreshold || NoticeThreshold > ActiveThreshold) throw new ArgumentException("norms.threshold.candidate 与 notice 不能高于 active");
            if (ObsoleteThreshold >= CandidateThreshold) throw new ArgumentException("norms.threshold.obsolete 必须低于 candidate");
        }

        public ulong Fingerprint()
        {
            HashSerializer h = new HashSerializer();
            for (int i = 0; i < Count; i++) { int v = V[i]; h.Serialize(ref v); }
            return h.Hash;
        }
    }
}
