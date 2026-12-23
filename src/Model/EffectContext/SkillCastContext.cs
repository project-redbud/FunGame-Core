using FunGame.Core.Entity;
using FunGame.Core.Interface.Base;
using FunGame.Core.Model.Framework;

namespace FunGame.Core.Model.EffectContext
{
    /// <summary>
    /// 技能施放域上下文：吟唱开始/打断、技能释放前/后、物品技能、施法相关事件
    /// </summary>
    public class SkillCastContext(IGamingQueue? queue, Character? caster = null) : HookContext(queue, caster)
    {
        /// <summary>
        /// 局外触发者（局外对目标触发技能效果时使用，此时 <see cref="HookContext.Trigger"/> 为 null）
        /// </summary>
        public User? User { get; internal set; } = null;

        /// <summary>
        /// 正在施放的技能
        /// </summary>
        public Skill? Skill { get; internal set; } = null;

        /// <summary>
        /// 技能来源的物品（物品技能事件时使用）
        /// </summary>
        public Item? Item { get; internal set; } = null;

        /// <summary>
        /// 施法者当前的决策点
        /// </summary>
        public DecisionPoints? DP { get; internal set; } = null;

        /// <summary>
        /// 技能目标包（吟唱/释放事件时使用）
        /// </summary>
        public SkillTarget SkillTarget { get; internal set; }

        /// <summary>
        /// 指向性目标列表
        /// </summary>
        public List<Character> Targets { get; internal set; } = [];

        /// <summary>
        /// 非指向性目标格子
        /// </summary>
        public List<Grid> Grids { get; internal set; } = [];

        /// <summary>
        /// 随技能传递的动态参数
        /// </summary>
        public Dictionary<string, object> Others { get; internal set; } = [];

        /// <summary>
        /// 消耗的 MP
        /// </summary>
        public double MPCost { get; internal set; } = 0;

        /// <summary>
        /// 消耗的 EP
        /// </summary>
        public double EPCost { get; internal set; } = 0;

        /// <summary>
        /// 消耗值（释放技能事件时为 EP 消耗）
        /// </summary>
        public double Cost { get; internal set; } = 0;

        /// <summary>
        /// 打断施法者
        /// </summary>
        public Character? Interrupter { get; internal set; } = null;

        /// <summary>
        /// 本次上下文所处的技能施放阶段；未显式标注时为 <see cref="SkillCastStage.Unknown"/>
        /// </summary>
        public SkillCastStage Stage { get; internal set; } = SkillCastStage.Unknown;

        /// <summary>
        /// 本次施放是否属于协同申请的执行或后续结算（含协同开始吟唱、协同即时施放与协同吟唱结算）
        /// </summary>
        public bool IsChainCast { get; internal set; } = false;

        /// <summary>
        /// 施放所属的回合角色：普通施放为施法角色，协同施放为确认回合角色；无法确定时为 null
        /// </summary>
        public Character? TurnActor { get; internal set; } = null;

        /// <summary>
        /// 关联的协同申请 ID；非协同施放为 null
        /// </summary>
        public Guid? ChainActionRequestId { get; internal set; } = null;

        /// <summary>
        /// 事件时刻的剩余吟唱时间快照
        /// <para>仅吟唱魔法在 <see cref="SkillCastStage.PreCast"/>、<see cref="SkillCastStage.Casting"/>、<see cref="SkillCastStage.Interrupted"/> 阶段有值，0 表示吟唱已走完；非吟唱施放、其他阶段或无法确定时为 null</para>
        /// </summary>
        public double? RemainingCastTime { get; internal set; } = null;
    }
}
