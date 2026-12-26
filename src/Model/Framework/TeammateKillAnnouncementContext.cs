using FunGame.Core.Entity;

namespace FunGame.Core.Model.Framework
{
    /// <summary>
    /// 击杀队友（反补）播报上下文
    /// <para>用于 <see cref="Queue.GamingQueue.AnnounceTeammateKill"/></para>
    /// </summary>
    /// <param name="Killer">击杀队友的角色</param>
    /// <param name="Death">被击杀的队友</param>
    /// <param name="Penalty">击杀队友惩罚金额</param>
    public sealed record TeammateKillAnnouncementContext(Character Killer, Character Death, int Penalty);
}
