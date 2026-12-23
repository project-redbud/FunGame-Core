namespace FunGame.Core.Model.EffectContext
{
    /// <summary>
    /// 技能施放流程阶段
    /// <para>用于区分同一 <see cref="SkillCastContext"/> 在各施法钩子与事件中的所处阶段</para>
    /// </summary>
    public enum SkillCastStage
    {
        /// <summary>
        /// 未标注阶段
        /// </summary>
        Unknown = 0,

        /// <summary>
        /// 进入吟唱或开始施放前的主机事件
        /// </summary>
        PreCast = 1,

        /// <summary>
        /// 开始吟唱及开始吟唱后的钩子
        /// </summary>
        Casting = 2,

        /// <summary>
        /// 技能效果触发前
        /// </summary>
        BeforeCasted = 3,

        /// <summary>
        /// 技能效果触发/释放阶段
        /// </summary>
        OnCasted = 4,

        /// <summary>
        /// 技能效果触发后
        /// </summary>
        AfterCasted = 5,

        /// <summary>
        /// 吟唱被打断阶段
        /// </summary>
        Interrupted = 6,

        /// <summary>
        /// 局外或特效二次触发
        /// </summary>
        OutsideActivate = 7
    }
}
