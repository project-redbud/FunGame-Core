using FunGame.Core.Entity;

namespace FunGame.Core.Model.Framework
{
    /// <summary>
    /// 击杀二阶段（连杀）播报上下文
    /// <para>用于 <see cref="Queue.GamingQueue.AnnounceKillStreak"/>：击杀者当前连杀数大于 1 时调用</para>
    /// </summary>
    /// <param name="Killer">击杀者</param>
    /// <param name="Kills">击杀者当前连杀数</param>
    public sealed record KillStreakAnnouncementContext(Character Killer, int Kills);
}
