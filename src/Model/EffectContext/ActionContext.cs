using FunGame.Core.Entity;
using FunGame.Core.Interface.Base;
using FunGame.Core.Library.Constant;
using FunGame.Core.Model.Framework;

namespace FunGame.Core.Model.EffectContext
{
    /// <summary>
    /// 行动域上下文：角色开始行动/行动后/决策结束，以及对应的顺序表事件
    /// </summary>
    public class ActionContext(IGamingQueue queue, Character actor, DecisionPoints? dp = null) : HookContext(queue, actor)
    {
        /// <summary>
        /// 角色当前的决策点
        /// </summary>
        public DecisionPoints? DP { get; internal set; } = dp;

        /// <summary>
        /// 行动类型
        /// </summary>
        public CharacterActionType ActionType { get; internal set; } = CharacterActionType.None;

        /// <summary>
        /// 行动/决策对应的回合记录快照（事件时使用）
        /// </summary>
        public RoundRecord? Record { get; internal set; } = null;

        /// <summary>
        /// 本次行动使用的技能；行动开始时尚无或非技能行动时为 null
        /// </summary>
        public Skill? Skill { get; internal set; } = null;

        /// <summary>
        /// 本次行动使用的物品；非物品行动时为 null
        /// </summary>
        public Item? Item { get; internal set; } = null;

        /// <summary>
        /// 本次行动的目标快照；无目标或行动开始尚未选取目标时为 []
        /// </summary>
        public IReadOnlyList<Character> Targets { get; internal set; } = [];

        /// <summary>
        /// 回合归属角色；普通行动为行动者，协同行动为发起确认的回合角色
        /// </summary>
        public Character? TurnActor { get; internal set; } = null;

        /// <summary>
        /// 关联的协同申请 ID；非协同行动时为 null
        /// </summary>
        public Guid? ChainActionRequestId { get; internal set; } = null;

        /// <summary>
        /// 对应的操作记录在回合内的序号；没有对应操作记录时为 0
        /// </summary>
        public int ActionIndex { get; internal set; } = 0;
    }
}
