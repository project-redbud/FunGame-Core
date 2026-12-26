using FunGame.Core.Entity;

namespace FunGame.Core.Model.Framework
{
    /// <summary>
    /// 击杀一阶段播报上下文
    /// <para>用于 <see cref="Queue.GamingQueue.AnnounceKill"/>：描述击杀或终结击杀的基础信息</para>
    /// </summary>
    /// <param name="Killer">击杀者</param>
    /// <param name="Death">被击杀者</param>
    /// <param name="Assists">除击杀者外的助攻者列表</param>
    /// <param name="Reward">写入一阶段播报的击杀奖励（含等级/经济补偿与终结奖励，不含随后发放的第一滴血奖励）</param>
    /// <param name="IsShutdown">是否终结了连杀数大于 1 的目标</param>
    /// <param name="DeathContinuousKilling">被击杀者死亡前的连杀数</param>
    public sealed record KillAnnouncementContext(
        Character Killer,
        Character Death,
        IReadOnlyList<Character> Assists,
        int Reward,
        bool IsShutdown,
        int DeathContinuousKilling);
}
