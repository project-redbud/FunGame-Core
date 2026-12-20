using FunGame.Core.Entity;
using FunGame.Core.Interface.Base;
using FunGame.Core.Model.Framework;

namespace FunGame.Core.Model.EffectContext
{
    /// <summary>
    /// 死亡域上下文：死亡结算、死亡结算后广播、角色死亡事件
    /// </summary>
    public class DeathContext(IGamingQueue queue, Character death, Character? killer = null) : HookContext(queue, death)
    {
        /// <summary>
        /// 击杀者
        /// </summary>
        public Character? Killer { get; internal set; } = killer;

        /// <summary>
        /// 亡者是否有主人（召唤物/随从）
        /// </summary>
        public bool HasMaster { get; internal set; } = false;

        /// <summary>
        /// 连杀统计
        /// </summary>
        public Dictionary<Character, int> ContinuousKilling { get; internal set; } = [];

        /// <summary>
        /// 金币获取统计
        /// </summary>
        public Dictionary<Character, int> EarnedMoney { get; internal set; } = [];

        /// <summary>
        /// 助攻角色
        /// </summary>
        public Character[] Assists { get; internal set; } = [];

        /// <summary>
        /// 死亡时所在的地图格；无地图时为 null
        /// </summary>
        public Grid? DeathGrid { get; internal set; } = null;

        /// <summary>
        /// 死亡结算时的总时间
        /// </summary>
        public double DeathTime { get; internal set; } = 0;

        /// <summary>
        /// 死亡前最近一次有效伤害的来源快照；未经过伤害的死亡或无记录时为 null
        /// </summary>
        public KillingBlow? KillingBlow { get; internal set; } = null;
    }
}
