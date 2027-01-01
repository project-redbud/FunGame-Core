using FunGame.Core.Entity;
using FunGame.Core.Library.Constant;
using FunGame.Core.Model.EffectContext;

namespace FunGame.Core.Model.Framework
{
    /// <summary>
    /// 精准的分步控制伤害计算选项
    /// </summary>
    public class DamageCalculationOptions(Character character)
    {
        /// <summary>
        /// 伤害来源
        /// </summary>
        public Character Character { get; set; } = character;

        /// <summary>
        /// 本次伤害结算共用的上下文实例<para/>
        /// 贯穿伤害应用阶段，使同一结算流程内的全部 <see cref="Effect"/> 钩子观察到同一份、且随管线推进持续更新的快照<para/>
        /// 嵌套伤害（钩子内造成新伤害）由调用方将本属性置回 null，使各次结算互不影响
        /// </summary>
        internal DamageContext? Context { get; set; } = null;

        /// <summary>
        /// 完整计算伤害
        /// </summary>
        public bool NeedCalculate { get; set; } = true;

        /// <summary>
        /// 计算减伤
        /// </summary>
        public bool CalculateReduction { get; set; } = true;

        /// <summary>
        /// 计算暴击
        /// </summary>
        public bool CalculateCritical { get; set; } = true;

        /// <summary>
        /// 计算闪避
        /// </summary>
        public bool CalculateEvade { get; set; } = true;

        /// <summary>
        /// 计算护盾
        /// </summary>
        public bool CalculateShield { get; set; } = true;

        /// <summary>
        /// 触发特效
        /// </summary>
        public bool TriggerEffects { get; set; } = true;

        /// <summary>
        /// 无视免疫
        /// </summary>
        public bool IgnoreImmune { get; set; } = false;

        /// <summary>
        /// 如果来源是技能
        /// </summary>
        public Skill? Skill { get; set; } = null;

        /// <summary>
        /// 来源物品；由 <see cref="Effect.DamageToEnemy"/> 跳过计算时可为 null，由 <see cref="Skill"/> 的关联物品补齐
        /// </summary>
        public Item? SourceItem { get; set; } = null;

        /// <summary>
        /// 发起本次伤害的特效；由 <see cref="Effect.DamageToEnemy"/> 写入
        /// </summary>
        public Effect? SourceEffect { get; set; } = null;

        /// <summary>
        /// 多段技能当前段索引（从 0 开始）；由调用方显式声明，未声明时为 null
        /// </summary>
        public int? HitIndex { get; set; } = null;

        /// <summary>
        /// 多段技能总段数；由调用方显式声明，与 <see cref="HitIndex"/> 成对使用，未声明时为 null
        /// </summary>
        public int? HitCount { get; set; } = null;

        /// <summary>
        /// 是魔法技能
        /// </summary>
        public bool IsMagicSkill => Skill?.IsMagic ?? false;

        /// <summary>
        /// 魔法瓶颈
        /// </summary>
        public double MagicBottleneck => IsMagicSkill ? (Skill?.MagicBottleneck ?? 0) : 0;

        /// <summary>
        /// 魔法效能%
        /// </summary>
        public double MagicEfficacy => IsMagicSkill ? (Skill?.MagicEfficacy ?? 1) : 1;

        /// <summary>
        /// 施法者智力
        /// </summary>
        public double INT => Character.INT;

        /** == 调试数据记录 == **/

        /// <summary>
        /// 生成伤害记录
        /// </summary>
        public DamageRecord GetDamageRecord(DamageType type, DamageResult result) => new(type, result, ExpectedDamage, BeforeDamageBonus, CriticalDamage, DefenseReduction, AfterDamageBonus, MagicEfficacyDamage, FinalDamage, ShieldReduction, ActualDamage);

        /// <summary>
        /// 伤害基底（期望）
        /// </summary>
        internal double ExpectedDamage { get; set; } = 0;

        /// <summary>
        /// 特效伤害加成记录（乘区1：暴击和减伤计算前）
        /// </summary>
        internal Dictionary<Effect, double> BeforeDamageBonus { get; set; } = [];

        /// <summary>
        /// 乘区1 按百分比返回的加数系数（键为特效，值为比例系数）
        /// </summary>
        internal Dictionary<Effect, double> BeforeDamageBonusCoefficients { get; set; } = [];

        /// <summary>
        /// 暴击伤害
        /// </summary>
        internal double CriticalDamage { get; set; } = 0;

        /// <summary>
        /// 暴击倍率（用于调试日志显示完整倍率）
        /// </summary>
        internal double CriticalMultiplier { get; set; } = 1;

        /// <summary>
        /// 伤害减免合计（百分比减伤与固定减伤）
        /// </summary>
        internal double DefenseReduction { get; set; } = 0;

        /// <summary>
        /// 百分比减伤量
        /// </summary>
        internal double PercentageDefenseReduction { get; set; } = 0;

        /// <summary>
        /// 百分比减伤率（正为减伤，负为增伤，用于调试日志显示）
        /// </summary>
        internal double PercentageDefenseReductionRate { get; set; } = 0;

        /// <summary>
        /// 固定减伤量（按最终伤害归零后的实际扣除值记录）
        /// </summary>
        internal double FixedDefenseReduction { get; set; } = 0;

        /// <summary>
        /// 特效伤害加成记录（乘区2：暴击和减伤计算后）
        /// </summary>
        internal Dictionary<Effect, double> AfterDamageBonus { get; set; } = [];

        /// <summary>
        /// 乘区2 按百分比返回的加数系数（键为特效，值为比例系数）
        /// </summary>
        internal Dictionary<Effect, double> AfterDamageBonusCoefficients { get; set; } = [];

        /// <summary>
        /// 魔法效能修正
        /// </summary>
        internal double MagicEfficacyDamage { get; set; } = 0;

        /// <summary>
        /// 最终伤害
        /// </summary>
        internal double FinalDamage { get; set; } = 0;

        /// <summary>
        /// 护盾减免
        /// </summary>
        internal double ShieldReduction { get; set; } = 0;

        /// <summary>
        /// 实际造成伤害
        /// </summary>
        internal double ActualDamage { get; set; } = 0;
    }
}
