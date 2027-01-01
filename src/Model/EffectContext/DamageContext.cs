using FunGame.Core.Entity;
using FunGame.Core.Interface.Base;
using FunGame.Core.Library.Constant;
using FunGame.Core.Model.Framework;

namespace FunGame.Core.Model.EffectContext
{
    /// <summary>
    /// 伤害域上下文：伤害计算前后的修改、伤害应用、免疫/闪避/暴击检定、能量获取修改
    /// <para/>Damage/ActualDamage/DamageResult 等中间值随单次伤害结算的各阶段推进而更新。
    /// </summary>
    public class DamageContext(IGamingQueue? queue, Character actor, Character? enemy = null) : HookContext(queue, actor)
    {
        /// <summary>
        /// 受击方
        /// </summary>
        public Character? Enemy { get; internal set; } = enemy;

        /// <summary>
        /// 伤害值（期望/最终伤害视钩子时机而定）
        /// </summary>
        public double Damage { get; internal set; } = 0;

        /// <summary>
        /// 实际造成的伤害
        /// </summary>
        public double ActualDamage { get; internal set; } = 0;

        /// <summary>
        /// 是否是普通攻击
        /// </summary>
        public bool IsNormalAttack { get; internal set; } = false;

        /// <summary>
        /// 伤害类型
        /// </summary>
        public DamageType DamageType { get; internal set; } = DamageType.Physical;

        /// <summary>
        /// 魔法类型
        /// </summary>
        public MagicType MagicType { get; internal set; } = MagicType.None;

        /// <summary>
        /// 伤害结算结果
        /// </summary>
        public DamageResult DamageResult { get; internal set; } = DamageResult.Normal;

        /// <summary>
        /// 是否已闪避
        /// </summary>
        public bool IsEvaded { get; internal set; } = false;

        /// <summary>
        /// 护盾消息
        /// </summary>
        public string ShieldMessage { get; internal set; } = "";

        /// <summary>
        /// 原始输出消息
        /// </summary>
        public string OriginalMessage { get; internal set; } = "";

        /// <summary>
        /// 各特效的伤害增减贡献记录
        /// </summary>
        public Dictionary<Effect, double> TotalDamageBonus { get; internal set; } = [];

        /// <summary>
        /// 本次特效返回的增减值是否按百分比系数解释
        /// <para/>默认 false 表示绝对金额；特效可在返回前设为 true 并返回比例系数（如 0.12 表示 +12%），队列按进入钩子时的伤害基数折算实际增量，每次特效调用前重置
        /// </summary>
        public bool IsPercentage { get; set; } = false;

        /// <summary>
        /// 基础能量获取值
        /// </summary>
        public double BaseEP { get; internal set; } = 0;

        /// <summary>
        /// 检定骰子数值
        /// </summary>
        public double Dice { get; internal set; } = 0;

        /// <summary>
        /// 检定加值
        /// </summary>
        public double ThrowingBonus { get; internal set; } = 0;

        /// <summary>
        /// 造成本次伤害的技能；普通攻击或未指定技能时为 null
        /// </summary>
        public Skill? SourceSkill { get; internal set; } = null;

        /// <summary>
        /// 来源物品；无关联物品时为 null
        /// </summary>
        public Item? SourceItem { get; internal set; } = null;

        /// <summary>
        /// 发起本次伤害的特效；由 <see cref="Effect.DamageToEnemy"/> 造成时为该特效，直接调用队列伤害时为 null
        /// </summary>
        public Effect? SourceEffect { get; internal set; } = null;

        /// <summary>
        /// 本次伤害是否按魔法技能结算（对应 <see cref="DamageCalculationOptions.IsMagicSkill"/>）
        /// </summary>
        public bool IsMagicSkill { get; internal set; } = false;

        /// <summary>
        /// 本次伤害结算是否启用了特效钩子（对应 <see cref="DamageCalculationOptions.TriggerEffects"/>）
        /// </summary>
        public bool TriggerEffectsEnabled { get; internal set; } = false;

        /// <summary>
        /// 伤害结算嵌套层数：顶层伤害为 0，在伤害管线钩子内新发起的伤害逐层加 1
        /// <para>只统计伤害结算嵌套；同一次结算的计算与应用阶段共享同一层数</para>
        /// </summary>
        public int NestedDepth { get; internal set; } = 0;

        /// <summary>
        /// 多段技能当前段索引（从 0 开始）；未由调用方声明多段时为 null
        /// </summary>
        public int? HitIndex { get; internal set; } = null;

        /// <summary>
        /// 多段技能总段数；未由调用方声明多段时为 null
        /// </summary>
        public int? HitCount { get; internal set; } = null;

        /// <summary>
        /// 伤害应用阶段完成后的拆解快照；计算阶段钩子与未经过队列的上下文为 null
        /// <para>与 <see cref="DamageCalculationOptions.GetDamageRecord"/> 同源，限定只读使用，不得修改其中的字典</para>
        /// </summary>
        public DamageRecord? Record { get; internal set; } = null;
    }
}
