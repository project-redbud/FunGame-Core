using FunGame.Core.Entity;
using FunGame.Core.Library.Constant;
using FunGame.Core.Model.ClassPlan;

namespace FunGame.Core.Model.Framework
{
    /// <summary>
    /// 游戏平衡常数
    /// </summary>
    public class EquilibriumConstant
    {
        /// <summary>
        /// 游戏货币名称
        /// </summary>
        public string InGameCurrency { get; set; } = "金币";

        /// <summary>
        /// 游戏材料名称（第二货币）
        /// </summary>
        public string InGameMaterial { get; set; } = "材料";

        /// <summary>
        /// 游戏时间名称（如技能冷却、硬直）
        /// </summary>
        public string InGameTime { get; set; } = "时间";

        /// <summary>
        /// 晋升点数上限 - X级
        /// </summary>
        public int PromotionXUpperLimit { get; set; } = 999;

        /// <summary>
        /// 晋升点数上限 - S级
        /// </summary>
        public int PromotionSUpperLimit { get; set; } = 998;

        /// <summary>
        /// 晋升点数上限 - A+级
        /// </summary>
        public int PromotionAPlusUpperLimit { get; set; } = 850;

        /// <summary>
        /// 晋升点数上限 - A级
        /// </summary>
        public int PromotionAUpperLimit { get; set; } = 700;

        /// <summary>
        /// 晋升点数上限 - B级
        /// </summary>
        public int PromotionBUpperLimit { get; set; } = 550;

        /// <summary>
        /// 晋升点数上限 - C级
        /// </summary>
        public int PromotionCUpperLimit { get; set; } = 400;

        /// <summary>
        /// 晋升点数上限 - D级
        /// </summary>
        public int PromotionDUpperLimit { get; set; } = 300;

        /// <summary>
        /// 晋升点数上限 - E级
        /// </summary>
        public int PromotionEUpperLimit { get; set; } = 200;

        /// <summary>
        /// 使用的魔法类型
        /// </summary>
        public HashSet<MagicType> UseMagicType { get; set; } = [
            MagicType.None, MagicType.Starmark, MagicType.PurityNatural, MagicType.PurityContemporary,
            MagicType.Element, MagicType.Bright, MagicType.Shadow, MagicType.Aster, MagicType.SpatioTemporal
        ];

        /// <summary>
        /// 初始生命值
        /// </summary>
        public double InitialHP { get; set; } = 60;

        /// <summary>
        /// 初始魔法值
        /// </summary>
        public double InitialMP { get; set; } = 10;

        /// <summary>
        /// 角色最高等级
        /// </summary>
        public int MaxLevel { get; set; } = 60;

        /// <summary>
        /// 经验值上限（key = 等级，value = 该等级的上限）
        /// </summary>
        public Dictionary<int, double> EXPUpperLimit { get; set; } = new()
        {
            { 1, 1000 }, { 2, 1000 }, { 3, 1000 }, { 4, 1000 }, { 5, 1000 }, { 6, 1000 }, { 7, 1000 }, { 8, 1000 }, { 9, 1000 },
            { 10, 1500 }, { 11, 1500 }, { 12, 1500 }, { 13, 1500 }, { 14, 1500 }, { 15, 1500 }, { 16, 1500 }, { 17, 1500 }, { 18, 1500 }, { 19, 1500 },
            { 20, 2000 }, { 21, 2000 }, { 22, 2000 }, { 23, 2000 }, { 24, 2000 }, { 25, 2000 }, { 26, 2000 }, { 27, 2000 }, { 28, 2000 }, { 29, 2000 },
            { 30, 3000 }, { 31, 3000 }, { 32, 3000 }, { 33, 3000 }, { 34, 3000 }, { 35, 3000 }, { 36, 3000 }, { 37, 3000 }, { 38, 3000 }, { 39, 3000 },
            { 40, 4000 }, { 41, 4000 }, { 42, 4000 }, { 43, 4000 }, { 44, 4000 }, { 45, 4000 }, { 46, 4000 }, { 47, 4000 }, { 48, 4000 }, { 49, 4000 },
            { 50, 5000 }, { 51, 5000 }, { 52, 5000 }, { 53, 5000 }, { 54, 5000 }, { 55, 5000 }, { 56, 5000 }, { 57, 5000 }, { 58, 5000 }, { 59, 5000 },
            { 60, 9999999999999 }
        };

        /// <summary>
        /// 使用等级突破机制
        /// </summary>
        public bool UseLevelBreak { get; set; } = true;

        /// <summary>
        /// 使用等级突破机制后，角色处于这些等级时需要突破才能继续升级
        /// </summary>
        public HashSet<int> LevelBreakList { get; set; } = [10, 20, 30, 40, 50, 60];

        /// <summary>
        /// 魔法最高等级
        /// </summary>
        public int MaxMagicLevel { get; set; } = 8;

        /// <summary>
        /// 战技最高等级
        /// </summary>
        public int MaxSkillLevel { get; set; } = 6;

        /// <summary>
        /// 爆发技最高等级
        /// </summary>
        public int MaxSuperSkillLevel { get; set; } = 6;

        /// <summary>
        /// 被动最高等级
        /// </summary>
        public int MaxPassiveSkillLevel { get; set; } = 6;

        /// <summary>
        /// 普通攻击最高等级
        /// </summary>
        public int MaxNormalAttackLevel { get; set; } = 8;

        /// <summary>
        /// 最大能量值
        /// </summary>
        public double MaxEP { get; set; } = 200;

        /// <summary>
        /// 初始攻击力
        /// </summary>
        public double InitialATK { get; set; } = 15;

        /// <summary>
        /// 初始物理护甲
        /// </summary>
        public double InitialDEF { get; set; } = 5;

        /// <summary>
        /// 初始力量
        /// </summary>
        public double InitialSTR { get; set; } = 0;

        /// <summary>
        /// 初始敏捷
        /// </summary>
        public double InitialAGI { get; set; } = 0;

        /// <summary>
        /// 初始智力
        /// </summary>
        public double InitialINT { get; set; } = 0;

        /// <summary>
        /// 力量成长
        /// </summary>
        public double STRGrowth { get; set; } = 0;

        /// <summary>
        /// 敏捷成长
        /// </summary>
        public double AGIGrowth { get; set; } = 0;

        /// <summary>
        /// 智力成长
        /// </summary>
        public double INTGrowth { get; set; } = 0;

        /// <summary>
        /// 初始暴击率
        /// </summary>
        public double CritRate { get; set; } = 0.05;

        /// <summary>
        /// 初始暴击伤害
        /// </summary>
        public double CritDMG { get; set; } = 1.25;

        /// <summary>
        /// 初始闪避率
        /// </summary>
        public double EvadeRate { get; set; } = 0.05;

        /// <summary>
        /// 每级增加基础生命值
        /// </summary>
        public double LevelToHPFactor { get; set; } = 17;

        /// <summary>
        /// 生命值增长因子
        /// </summary>
        public double HPGrowthFactor { get; set; } = 0.68;

        /// <summary>
        /// 每级增加基础魔法值
        /// </summary>
        public double LevelToMPFactor { get; set; } = 1.5;

        /// <summary>
        /// 魔法值增长因子
        /// </summary>
        public double MPGrowthFactor { get; set; } = 0.14;

        /// <summary>
        /// 每级增加基础攻击力
        /// </summary>
        public double LevelToATKFactor { get; set; } = 0.95;

        /// <summary>
        /// 攻击力增长因子
        /// </summary>
        public double ATKGrowthFactor { get; set; } = 0.045;

        /// <summary>
        /// 物理伤害减免因子
        /// </summary>
        public double DEFReductionFactor { get; set; } = 240;

        /// <summary>
        /// 行动速度上限
        /// </summary>
        public double SPDUpperLimit { get; set; } = 1500;

        /// <summary>
        /// 每 1 点力量增加生命值
        /// </summary>
        public double STRtoHPFactor { get; set; } = 13;

        /// <summary>
        /// 每 1 点力量增加生命回复力
        /// </summary>
        public double STRtoHRFactor { get; set; } = 0.15;

        /// <summary>
        /// 每 1 点力量增加物理护甲
        /// </summary>
        public double STRtoDEFFactor { get; set; } = 0.75;

        /// <summary>
        /// 每 1 点力量增加暴击伤害
        /// </summary>
        public double STRtoCritDMGMultiplier { get; set; } = 0.00575;

        /// <summary>
        /// 每 1 点力量增加力量豁免率
        /// </summary>
        public double STRtoExemptionRateMultiplier { get; set; } = 0.001;

        /// <summary>
        /// 每 1 点智力增加魔法值
        /// </summary>
        public double INTtoMPFactor { get; set; } = 8;

        /// <summary>
        /// 每 1 点智力增加冷却缩减
        /// </summary>
        public double INTtoCDRMultiplier { get; set; } = 0.0025;

        /// <summary>
        /// 每 1 点智力增加魔法回复力
        /// </summary>
        public double INTtoMRFactor { get; set; } = 0.1;

        /// <summary>
        /// 每 1 点智力减少魔法消耗
        /// </summary>
        public double INTtoCastMPReduce { get; set; } = 0.00125;

        /// <summary>
        /// 每 1 点智力减少能量消耗
        /// </summary>
        public double INTtoCastEPReduce { get; set; } = 0.00075;

        /// <summary>
        /// 每 1 点智力增加加速系数
        /// </summary>
        public double INTtoAccelerationCoefficientMultiplier { get; set; } = 0.00125;

        /// <summary>
        /// 每 1 点智力增加智力豁免率
        /// </summary>
        public double INTtoExemptionRateMultiplier { get; set; } = 0.001;

        /// <summary>
        /// 每 1 点敏捷增加行动速度
        /// </summary>
        public double AGItoSPDMultiplier { get; set; } = 0.65;

        /// <summary>
        /// 每 1 点敏捷增加暴击率
        /// </summary>
        public double AGItoCritRateMultiplier { get; set; } = 0.0025;

        /// <summary>
        /// 每 1 点敏捷增加闪避率
        /// </summary>
        public double AGItoEvadeRateMultiplier { get; set; } = 0.00175;

        /// <summary>
        /// 每 1 点敏捷增加敏捷豁免率
        /// </summary>
        public double AGItoExemptionRateMultiplier { get; set; } = 0.001;

        /// <summary>
        /// 豁免成功时减少持续时间的最小百分比（含端点）
        /// </summary>
        public int ExemptionDurationReduceMinPercent { get; set; } = 5;

        /// <summary>
        /// 豁免成功时减少持续时间的最大百分比（含端点）
        /// </summary>
        public int ExemptionDurationReduceMaxPercent { get; set; } = 20;

        /// <summary>
        /// 豁免成功时减少的持续回合数
        /// </summary>
        public int ExemptionTurnReduce { get; set; } = 1;

        /// <summary>
        /// 造成伤害获得能量值因子
        /// </summary>
        public double DamageGetEPFactor { get; set; } = 0.03;

        /// <summary>
        /// 造成伤害获得能量值上限
        /// </summary>
        public double DamageGetEPMax { get; set; } = 30;

        /// <summary>
        /// 受到伤害获得能量值因子
        /// </summary>
        public double TakenDamageGetEPFactor { get; set; } = 0.015;

        /// <summary>
        /// 受到伤害获得能量值上限
        /// </summary>
        public double TakenDamageGetEPMax { get; set; } = 15;

        /// <summary>
        /// 单手剑的基础伤害倍率
        /// </summary>
        public double OneHandedSwordBaseMultiplier { get; set; } = 1.0;

        /// <summary>
        /// 单手剑的基础伤害倍率成长
        /// </summary>
        public double OneHandedSwordLevelBonus { get; set; } = 0.05;

        /// <summary>
        /// 双手剑的基础伤害倍率
        /// </summary>
        public double TwoHandedSwordBaseMultiplier { get; set; } = 1.2;

        /// <summary>
        /// 双手剑的基础伤害倍率成长
        /// </summary>
        public double TwoHandedSwordLevelBonus { get; set; } = 0.06;

        /// <summary>
        /// 弓的基础伤害倍率
        /// </summary>
        public double BowBaseMultiplier { get; set; } = 0.9;

        /// <summary>
        /// 弓的基础伤害倍率成长
        /// </summary>
        public double BowLevelBonus { get; set; } = 0.04;

        /// <summary>
        /// 手枪的基础伤害倍率
        /// </summary>
        public double PistolBaseMultiplier { get; set; } = 0.9;

        /// <summary>
        /// 手枪的基础伤害倍率成长
        /// </summary>
        public double PistolLevelBonus { get; set; } = 0.03;

        /// <summary>
        /// 步枪的基础伤害倍率
        /// </summary>
        public double RifleBaseMultiplier { get; set; } = 1.1;

        /// <summary>
        /// 步枪的基础伤害倍率成长
        /// </summary>
        public double RifleLevelBonus { get; set; } = 0.05;

        /// <summary>
        /// 双持短刀的基础伤害倍率
        /// </summary>
        public double DualDaggersBaseMultiplier { get; set; } = 0.85;

        /// <summary>
        /// 双持短刀的基础伤害倍率成长
        /// </summary>
        public double DualDaggersLevelBonus { get; set; } = 0.04;

        /// <summary>
        /// 法器的基础伤害倍率
        /// </summary>
        public double TalismanBaseMultiplier { get; set; } = 1.0;

        /// <summary>
        /// 法器的基础伤害倍率成长
        /// </summary>
        public double TalismanLevelBonus { get; set; } = 0.05;

        /// <summary>
        /// 法杖的基础伤害倍率
        /// </summary>
        public double StaffBaseMultiplier { get; set; } = 1.15;

        /// <summary>
        /// 法杖的基础伤害倍率成长
        /// </summary>
        public double StaffLevelBonus { get; set; } = 0.04;

        /// <summary>
        /// 长柄武器的基础伤害倍率
        /// </summary>
        public double PolearmBaseMultiplier { get; set; } = 0.95;

        /// <summary>
        /// 长柄武器的基础伤害倍率成长
        /// </summary>
        public double PolearmLevelBonus { get; set; } = 0.05;

        /// <summary>
        /// 拳套的基础伤害倍率
        /// </summary>
        public double GauntletBaseMultiplier { get; set; } = 1.05;

        /// <summary>
        /// 拳套的基础伤害倍率成长
        /// </summary>
        public double GauntletLevelBonus { get; set; } = 0.05;

        /// <summary>
        /// 暗器的基础伤害倍率
        /// </summary>
        public double HiddenWeaponBaseMultiplier { get; set; } = 0.9;

        /// <summary>
        /// 暗器的基础伤害倍率成长
        /// </summary>
        public double HiddenWeaponLevelBonus { get; set; } = 0.05;

        /// <summary>
        /// 单手剑的硬直时间
        /// </summary>
        public double OneHandedSwordHardness { get; set; } = 8;

        /// <summary>
        /// 双手剑的硬直时间
        /// </summary>
        public double TwoHandedSwordHardness { get; set; } = 12;

        /// <summary>
        /// 弓的硬直时间
        /// </summary>
        public double BowHardness { get; set; } = 9;

        /// <summary>
        /// 手枪的硬直时间
        /// </summary>
        public double PistolHardness { get; set; } = 6;

        /// <summary>
        /// 步枪的硬直时间
        /// </summary>
        public double RifleHardness { get; set; } = 11;

        /// <summary>
        /// 双持短刀的硬直时间
        /// </summary>
        public double DualDaggersHardness { get; set; } = 7;

        /// <summary>
        /// 法器的硬直时间
        /// </summary>
        public double TalismanHardness { get; set; } = 10;

        /// <summary>
        /// 法杖的硬直时间
        /// </summary>
        public double StaffHardness { get; set; } = 12;

        /// <summary>
        /// 长柄武器的硬直时间
        /// </summary>
        public double PolearmHardness { get; set; } = 10;

        /// <summary>
        /// 拳套的硬直时间
        /// </summary>
        public double GauntletHardness { get; set; } = 8;

        /// <summary>
        /// 暗器的硬直时间
        /// </summary>
        public double HiddenWeaponHardness { get; set; } = 7;

        /// <summary>
        /// 单手剑的攻击距离
        /// </summary>
        public int OneHandedSwordAttackRange { get; set; } = 1;

        /// <summary>
        /// 双手剑的攻击距离
        /// </summary>
        public int TwoHandedSwordAttackRange { get; set; } = 2;

        /// <summary>
        /// 弓的攻击距离
        /// </summary>
        public int BowAttackRange { get; set; } = 4;

        /// <summary>
        /// 手枪的攻击距离
        /// </summary>
        public int PistolAttackRange { get; set; } = 3;

        /// <summary>
        /// 步枪的攻击距离
        /// </summary>
        public int RifleAttackRange { get; set; } = 5;

        /// <summary>
        /// 双持短刀的攻击距离
        /// </summary>
        public int DualDaggersAttackRange { get; set; } = 1;

        /// <summary>
        /// 法器的攻击距离
        /// </summary>
        public int TalismanAttackRange { get; set; } = 5;

        /// <summary>
        /// 法杖的攻击距离
        /// </summary>
        public int StaffAttackRange { get; set; } = 3;

        /// <summary>
        /// 长柄武器的攻击距离
        /// </summary>
        public int PolearmAttackRange { get; set; } = 2;

        /// <summary>
        /// 拳套的攻击距离
        /// </summary>
        public int GauntletAttackRange { get; set; } = 1;

        /// <summary>
        /// 暗器的攻击距离
        /// </summary>
        public int HiddenWeaponAttackRange { get; set; } = 4;

        /// <summary>
        /// 核心角色的移动距离
        /// </summary>
        public int RoleMOV_Core { get; set; } = 3;

        /// <summary>
        /// 先锋角色的移动距离
        /// </summary>
        public int RoleMOV_Vanguard { get; set; } = 6;

        /// <summary>
        /// 近卫角色的移动距离
        /// </summary>
        public int RoleMOV_Guardian { get; set; } = 5;

        /// <summary>
        /// 支援角色的移动距离
        /// </summary>
        public int RoleMOV_Support { get; set; } = 4;

        /// <summary>
        /// 治疗角色的移动距离
        /// </summary>
        public int RoleMOV_Medic { get; set; } = 3;

        /// <summary>
        /// 初始决策点数
        /// </summary>
        public int InitialDecisionPoints { get; set; } = 1;

        /// <summary>
        /// 决策点上限
        /// </summary>
        public int MaxDecisionPoints { get; set; } = 7;

        /// <summary>
        /// 每回合额外补充的决策点，默认无加成
        /// </summary>
        public int RecoverDecisionPointsPerRound { get; set; } = 0;

        /// <summary>
        /// 每回合普通攻击决策配额
        /// </summary>
        public int ActionQuotaNormalAttack { get; set; } = 1;

        /// <summary>
        /// 每回合战技决策配额
        /// </summary>
        public int ActionQuotaSkill { get; set; } = 1;

        /// <summary>
        /// 每回合爆发技决策配额
        /// </summary>
        public int ActionQuotaSuperSkill { get; set; } = 1;

        /// <summary>
        /// 每回合魔法决策配额 [ 使用魔法因为会进入吟唱态，所以无论是否设置都没意义 ]
        /// </summary>
        public int ActionQuotaMagic { get; set; } = 1;

        /// <summary>
        /// 每回合使用物品决策配额
        /// </summary>
        public int ActionQuotaItem { get; set; } = 1;

        /// <summary>
        /// 每回合其他决策配额
        /// </summary>
        public int ActionQuotaOther { get; set; } = 0;

        /// <summary>
        /// 普通攻击决策点消耗
        /// </summary>
        public int DecisionPointsCostNormalAttack { get; set; } = 1;

        /// <summary>
        /// 战技决策点消耗
        /// </summary>
        public int DecisionPointsCostSkill { get; set; } = 2;

        /// <summary>
        /// 爆发技决策点消耗（回合内）
        /// </summary>
        public int DecisionPointsCostSuperSkill { get; set; } = 2;

        /// <summary>
        /// 爆发技决策点消耗（回合外）
        /// </summary>
        public int DecisionPointsCostSuperSkillOutOfTurn { get; set; } = 3;

        /// <summary>
        /// 魔法决策点消耗
        /// </summary>
        public int DecisionPointsCostMagic { get; set; } = 2;

        /// <summary>
        /// 使用物品决策点消耗
        /// </summary>
        public int DecisionPointsCostItem { get; set; } = 1;

        /// <summary>
        /// 其他决策点消耗
        /// </summary>
        public int DecisionPointsCostOther { get; set; } = 1;

        /// <summary>
        /// 协同行动确认的决策点消耗
        /// </summary>
        public int DecisionPointsCostChainAction { get; set; } = 1;

        /// <summary>
        /// 协同行动确认的动作硬直，参与回合最大动作硬直计算
        /// </summary>
        public double ChainActionHardnessTime { get; set; } = 3;

        /// <summary>
        /// 吟唱失败尝试的硬直，以及回合内全部目标丢失时的剩余硬直补偿上限
        /// </summary>
        public double CastFailureHardnessTime { get; set; } = 3;

        /// <summary>
        /// 复活倒计时上限
        /// </summary>
        public double RespawnTimeMax { get; set; } = 30;

        /// <summary>
        /// 复活倒计时的角色等级系数
        /// </summary>
        public double RespawnTimeLevelFactor { get; set; } = 0.15;

        /// <summary>
        /// 每次已复活次数增加的复活时间
        /// </summary>
        public double RespawnTimeTimesFactor { get; set; } = 0.87;

        /// <summary>
        /// 死亡角色连杀数大于 1 时，每多 1 次连杀增加的复活时间
        /// </summary>
        public double RespawnTimeExtraPerKillStreak { get; set; } = 1;

        /// <summary>
        /// 开局时已死亡角色的复活倒计时
        /// </summary>
        public double InitialRespawnTime { get; set; } = 5;

        /// <summary>
        /// 复活后获得的硬直时间
        /// </summary>
        public double RespawnHardnessTime { get; set; } = 5;

        /// <summary>
        /// 击杀奖励的基础奖金池
        /// </summary>
        public int KillRewardBase { get; set; } = 300;

        /// <summary>
        /// 击杀奖励总池上限
        /// </summary>
        public int KillRewardTotalMax { get; set; } = 425;

        /// <summary>
        /// 单个助攻者或击杀者分得的奖励上限
        /// </summary>
        public int AssistRewardMax { get; set; } = 320;

        /// <summary>
        /// 非伤害辅助的最低贡献占比
        /// </summary>
        public double AssistMinContribution { get; set; } = 0.1;

        /// <summary>
        /// 伤害助攻的计入时间窗口
        /// </summary>
        public double AssistDamageWindow { get; set; } = 30;

        /// <summary>
        /// 非伤害辅助的计入时间窗口
        /// </summary>
        public double AssistNonDamageWindow { get; set; } = 20;

        /// <summary>
        /// 击杀者与助攻者相对死者的每级等级差奖励
        /// </summary>
        public int LevelDifferenceRewardPerLevel { get; set; } = 10;

        /// <summary>
        /// 经济差奖励比例（死者已赚金币高于获得者时的差额比例）
        /// </summary>
        public double EarnedMoneyDifferenceRewardRate { get; set; } = 0.25;

        /// <summary>
        /// 经济差奖励上限
        /// </summary>
        public int EarnedMoneyDifferenceRewardMax { get; set; } = 300;

        /// <summary>
        /// 终结连杀目标时每层连杀系数增加的奖励
        /// </summary>
        public int ShutdownRewardPerStreak { get; set; } = 60;

        /// <summary>
        /// 第一滴血额外奖励
        /// </summary>
        public int FirstBloodBonus { get; set; } = 200;

        /// <summary>
        /// 击杀队友的惩罚金额
        /// </summary>
        public int TeammateKillPenalty { get; set; } = 200;

        /// <summary>
        /// 角色升级时会获得职业点数，该属性设置可获得点数的等级
        /// </summary>
        public HashSet<int> ClassPointsGetterList { get; set; } = [1, 5, 10, 15, 20, 25, 30, 35, 40, 45, 50, 55];

        /// <summary>
        /// 最高职业等级
        /// </summary>
        public int MaxClassLevel { get; set; } = 10;

        /// <summary>
        /// 能修改默认职业的最小等级
        /// </summary>
        public int MinLevelCanModifyDefaultClass { get; set; } = 20;

        /// <summary>
        /// 兼职（多职业）最多可选择的职业数，0 表示不限
        /// </summary>
        public int MaxClassCount { get; set; } = 0;

        /// <summary>
        /// 兼职所需的最低角色等级，1 表示 1 级起即可选择第二个职业
        /// </summary>
        public int MinCharacterLevelForMulticlass { get; set; } = 1;

        /// <summary>
        /// 是否仅为首个职业发放 1 级初始分配权（true 时兼职职业不再重复发放，避免兼职叠加属性）
        /// </summary>
        public bool InitialAllocationOnlyForFirstClass { get; set; } = true;

        /// <summary>
        /// 职业升级路线图（key = 职业等级 1–10）
        /// <para/>默认表随库附带做实验（见 <see cref="ClassLevelUpReward.BuildDefaultTable"/>）
        /// </summary>
        public Dictionary<int, ClassLevelUpReward> ClassLevelUpRewards { get; set; } = ClassLevelUpReward.BuildDefaultTable();

        /// <summary>
        /// 1 级初始分配额度：30 点初始核心属性 + 3.0 成长，可自由分配到力量 / 敏捷 / 智力及其成长上
        /// <para/>受限分配：实际校验时与 <see cref="Class.AttributeLimit"/>、<see cref="Character.AttributeLimit"/> 的交集上下限一并生效
        /// </summary>
        public ClassAttributeBudget InitialAttributeBudget { get; set; } = new(30, 3.0, limited: true);

        /// <summary>
        /// 数值提升（4 / 9 级）每次的分配额度：9 点属性 + 0.9 成长
        /// <para/>不受限：可任意分配到三项属性与成长上，仅校验总额上限；
        /// 单级奖励自带 <see cref="ClassLevelUpReward.NumericBoost"/> 时优先使用
        /// </summary>
        public ClassAttributeBudget NumericBoostBudget { get; set; } = new(9, 0.9, limited: false);

        /// <summary>
        /// 应用此游戏平衡常数给实体
        /// </summary>
        /// <param name="entities"></param>
        public void SetEquilibriumConstant(params BaseEntity[] entities)
        {
            foreach (BaseEntity entity in entities)
            {
                entity.GameplayEquilibriumConstant = this;
            }
        }
    }
}
