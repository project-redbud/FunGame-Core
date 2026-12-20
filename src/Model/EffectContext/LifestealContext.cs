using FunGame.Core.Entity;
using FunGame.Core.Interface.Base;
using FunGame.Core.Library.Constant;

namespace FunGame.Core.Model.EffectContext
{
    /// <summary>
    /// 生命偷取域上下文：生命偷取前/后
    /// </summary>
    public class LifestealContext(IGamingQueue queue, Character actor, Character? enemy = null) : HookContext(queue, actor)
    {
        /// <summary>
        /// 被偷取方
        /// </summary>
        public Character? Enemy { get; internal set; } = enemy;

        /// <summary>
        /// 造成的基础伤害
        /// </summary>
        public double Damage { get; internal set; } = 0;

        /// <summary>
        /// 偷取的生命值
        /// </summary>
        public double Steal { get; internal set; } = 0;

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

        /// <summary>
        /// 本次伤害的伤害类型
        /// </summary>
        public DamageType DamageType { get; internal set; } = DamageType.Physical;

        /// <summary>
        /// 本次伤害的魔法类型
        /// </summary>
        public MagicType MagicType { get; internal set; } = MagicType.None;
    }
}
