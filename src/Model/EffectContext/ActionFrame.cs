using FunGame.Core.Entity;
using FunGame.Core.Interface.Base;
using FunGame.Core.Library.Constant;
using FunGame.Core.Model.Framework;

namespace FunGame.Core.Model.EffectContext
{
    /// <summary>
    /// 事件发生时的动作帧快照
    /// <para>由事件时刻的队列状态构造，构造后不随操作记录推进变化；局外或没有当前操作时动作字段为默认值</para>
    /// </summary>
    /// <param name="Round">当前回合号（<see cref="IGamingQueue.TotalRound"/>）</param>
    /// <param name="TotalTime">当前总时间（<see cref="IGamingQueue.TotalTime"/>）</param>
    /// <param name="TurnActor">回合归属角色；普通行动为行动者，协同行动为回合角色，没有当前操作时为 null</param>
    /// <param name="ActionType">当前操作类型；没有当前操作时为 <see cref="CharacterActionType.None"/></param>
    /// <param name="Skill">当前操作记录的技能；没有当前操作或尚未选定技能时为 null</param>
    /// <param name="Item">当前操作记录的物品；没有当前操作或非物品操作时为 null</param>
    /// <param name="Targets">当前操作记录的目标快照</param>
    /// <param name="ChainActionRequestId">当前操作的协同申请 ID；非协同行动时为 null</param>
    /// <param name="ActionIndex">当前操作在本回合内的序号；没有当前操作时为 0</param>
    public sealed record ActionFrame(
        int Round,
        double TotalTime,
        Character? TurnActor,
        CharacterActionType ActionType,
        Skill? Skill,
        Item? Item,
        IReadOnlyList<Character> Targets,
        Guid? ChainActionRequestId,
        int ActionIndex)
    {
        /// <summary>
        /// 从队列当前状态生成动作帧快照
        /// <para>复制当前操作记录的目标列表，与操作记录后续变化解耦</para>
        /// </summary>
        /// <param name="queue">行动顺序表</param>
        /// <returns>动作帧快照</returns>
        internal static ActionFrame Create(IGamingQueue queue)
        {
            ActionRecord? action = queue.CurrentAction;
            if (action is null) return new(queue.TotalRound, queue.TotalTime, null, CharacterActionType.None, null, null, [], null, 0);
            return new(queue.TotalRound, queue.TotalTime, action.TurnActor ?? action.Actor, action.ActionType, action.Skill, action.Item,
                [.. action.Targets], action.ChainActionRequestId, action.ActionIndex);
        }
    }
}
