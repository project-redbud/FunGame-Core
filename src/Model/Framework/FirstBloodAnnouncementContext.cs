using FunGame.Core.Entity;

namespace FunGame.Core.Model.Framework
{
    /// <summary>
    /// 第一滴血播报上下文
    /// <para>用于 <see cref="Queue.GamingQueue.AnnounceFirstBlood"/></para>
    /// </summary>
    /// <param name="Killer">拿下第一滴血的击杀者</param>
    /// <param name="Death">被击杀者</param>
    /// <param name="Bonus">本次第一滴血额外奖励</param>
    public sealed record FirstBloodAnnouncementContext(Character Killer, Character Death, int Bonus);
}
