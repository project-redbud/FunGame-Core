namespace FunGame.Core.Model.EffectContext
{
    /// <summary>
    /// 治疗来源分类
    /// </summary>
    public enum HealSourceKind
    {
        /// <summary>
        /// 未识别来源
        /// </summary>
        Unknown = 0,

        /// <summary>
        /// 技能治疗
        /// </summary>
        Skill = 1,

        /// <summary>
        /// 物品主动技能治疗
        /// </summary>
        Item = 2,

        /// <summary>
        /// 生命偷取治疗
        /// </summary>
        Lifesteal = 3,

        /// <summary>
        /// 自然回复或持续回复
        /// </summary>
        Regeneration = 4,

        /// <summary>
        /// 无技能来源、由特效直接发起的治疗
        /// </summary>
        Effect = 5,

        /// <summary>
        /// 复活治疗
        /// </summary>
        Respawn = 6,

        /// <summary>
        /// 其他来源
        /// </summary>
        Other = 7
    }
}
