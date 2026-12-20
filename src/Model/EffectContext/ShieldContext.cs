using FunGame.Core.Entity;
using FunGame.Core.Interface.Base;
using FunGame.Core.Library.Constant;

namespace FunGame.Core.Model.EffectContext
{
    /// <summary>
    /// 护盾域上下文：护盾结算前、护盾化解伤害、护盾破碎
    /// </summary>
    public class ShieldContext(IGamingQueue? queue, Character trigger, Character? attacker = null) : HookContext(queue, trigger)
    {
        /// <summary>
        /// 攻击方
        /// </summary>
        public Character? Attacker { get; internal set; } = attacker;

        /// <summary>
        /// 伤害类型
        /// </summary>
        public DamageType DamageType { get; internal set; } = DamageType.Physical;

        /// <summary>
        /// 魔法类型
        /// </summary>
        public MagicType MagicType { get; internal set; } = MagicType.None;

        /// <summary>
        /// 伤害值
        /// </summary>
        public double Damage { get; internal set; } = 0;

        /// <summary>
        /// 输出消息
        /// </summary>
        public string Message { get; internal set; } = "";

        /// <summary>
        /// 化解伤害/破碎的护盾类型（非绑定特效的护盾时使用）
        /// </summary>
        public ShieldType? ShieldType { get; internal set; } = null;

        /// <summary>
        /// 破碎的绑定特效（绑定特效的护盾时使用）
        /// </summary>
        public Effect? ShieldEffect { get; internal set; } = null;

        /// <summary>
        /// 护盾破碎后的溢出伤害
        /// </summary>
        public double OverFlowing { get; internal set; } = 0;

        /// <summary>
        /// 造成本次伤害的技能；普通攻击或未指定技能时为 null
        /// </summary>
        public Skill? SourceSkill { get; internal set; } = null;

        /// <summary>
        /// 来源物品；无关联物品时为 null
        /// </summary>
        public Item? SourceItem { get; internal set; } = null;

        /// <summary>
        /// 发起本次伤害的特效；非特效伤害时为 null
        /// </summary>
        public Effect? SourceEffect { get; internal set; } = null;

        /// <summary>
        /// 本次伤害是否普通攻击
        /// </summary>
        public bool IsNormalAttack { get; internal set; } = false;
    }
}
