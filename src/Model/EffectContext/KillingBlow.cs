using FunGame.Core.Entity;
using FunGame.Core.Library.Constant;

namespace FunGame.Core.Model.EffectContext
{
    /// <summary>
    /// 致死伤害来源快照
    /// <para>记录角色最近一次有效伤害的来源与结算结果，供 <see cref="DeathContext.KillingBlow"/> 回读</para>
    /// </summary>
    /// <param name="Attacker">造成伤害的角色</param>
    /// <param name="Skill">来源技能；普通攻击或直接伤害时为 null</param>
    /// <param name="Item">来源物品；无关联物品时为 null</param>
    /// <param name="Effect">发起伤害的特效；非特效伤害时为 null</param>
    /// <param name="DamageType">伤害类型</param>
    /// <param name="MagicType">魔法类型</param>
    /// <param name="ActualDamage">实际造成的伤害</param>
    /// <param name="IsNormalAttack">是否为普通攻击</param>
    public sealed record KillingBlow(
        Character? Attacker,
        Skill? Skill,
        Item? Item,
        Effect? Effect,
        DamageType DamageType,
        MagicType MagicType,
        double ActualDamage,
        bool IsNormalAttack)
    {
        /// <summary>
        /// 是否由生命流失造成（而非伤害结算）
        /// </summary>
        public bool IsLifeLoss { get; init; } = false;
    }
}
