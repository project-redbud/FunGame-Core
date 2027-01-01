using System.Text;
using FunGame.Core.Api;
using FunGame.Core.Interface.Base;
using FunGame.Core.Interface.Entity;
using FunGame.Core.Library.Constant;
using FunGame.Core.Model.EffectContext;
using FunGame.Core.Model.EffectResult;
using FunGame.Core.Model.Framework;

namespace FunGame.Core.Entity
{
    /// <summary>
    /// 特殊效果类，需要继承
    /// </summary>
    public class Effect : BaseEntity
    {
        /// <summary>
        /// 所属的技能
        /// </summary>
        public Skill Skill { get; }

        /// <summary>
        /// 特效触发优先级
        /// 越大优先级越高；默认值为 0，在状态栏（<see cref="Character.Effects"/>）中使用默认哈希排序。
        /// </summary>
        public int Priority { get; set; } = 0;

        /// <summary>
        /// 特殊效果类型<para/>
        /// 注意：如果技能特效没有原生施加控制效果，请始终保持此属性为 <see cref="EffectType.None"/>。
        /// </summary>
        public virtual EffectType EffectType { get; set; } = EffectType.None;

        /// <summary>
        /// 持续性的<para/>
        /// 配合 <see cref="Duration"/> 使用，而不是 <see cref="DurationTurn"/>。
        /// </summary>
        public virtual bool Durative { get; set; } = false;

        /// <summary>
        /// 持续时间<para/>
        /// 配合 <see cref="Durative"/> 使用。
        /// </summary>
        public virtual double Duration { get; set; } = 0;

        /// <summary>
        /// 持续时间（回合）<para/>
        /// 使用此属性需要将 <see cref="Durative"/> 设置为 false。
        /// </summary>
        public virtual int DurationTurn { get; set; } = 0;

        /// <summary>
        /// 剩余持续时间
        /// </summary>
        public double RemainDuration { get; set; } = 0;

        /// <summary>
        /// 剩余持续时间（回合）
        /// </summary>
        public int RemainDurationTurn { get; set; } = 0;

        /// <summary>
        /// 是否是没有具体持续时间的持续性特效
        /// </summary>
        public virtual bool DurativeWithoutDuration { get; set; } = false;

        /// <summary>
        /// 附属于某个特效
        /// </summary>
        public Effect? ParentEffect { get; set; } = null;

        /// <summary>
        /// 是否是某个特效的附属
        /// </summary>
        public bool IsSubsidiary => ParentEffect != null;

        /// <summary>
        /// 是否强制在状态栏中隐藏
        /// </summary>
        public virtual bool ForceHideInStatusBar { get; set; } = false;

        /// <summary>
        /// 是否显示在状态栏
        /// </summary>
        public bool ShowInStatusBar => !ForceHideInStatusBar && (Skill.Item is null || (Durative && Duration > 0) || DurationTurn > 0 || DurativeWithoutDuration);

        /// <summary>
        /// 特效是否生效
        /// </summary>
        public bool IsInEffect => Level > 0 && !IsBeingTemporaryDispelled;

        /// <summary>
        /// 魔法类型
        /// </summary>
        public virtual MagicType MagicType { get; set; } = MagicType.None;

        /// <summary>
        /// 驱散性 [ 能驱散什么特效，默认无驱散 ]
        /// </summary>
        public virtual DispelType DispelType { get; set; } = DispelType.None;

        /// <summary>
        /// 被驱散性 [ 能被什么驱散类型驱散，默认弱驱散 ]
        /// </summary>
        public virtual DispelledType DispelledType { get; set; } = DispelledType.Weak;

        /// <summary>
        /// 是否是负面效果
        /// </summary>
        public virtual bool IsDebuff { get; set; } = false;

        /// <summary>
        /// 驱散性和被驱散性的具体说明
        /// </summary>
        public virtual string DispelDescription
        {
            get => GetDispelDescription("\r\n");
            set => _dispelDescription = value;
        }

        /// <summary>
        /// 是否具备弱驱散功能（强驱散包含在内）
        /// </summary>
        public bool CanWeakDispel => DispelType == DispelType.Weak || DispelType == DispelType.DurativeWeak || DispelType == DispelType.TemporaryWeak || CanStrongDispel;

        /// <summary>
        /// 是否具备强驱散功能
        /// </summary>
        public bool CanStrongDispel => DispelType == DispelType.Strong || DispelType == DispelType.DurativeStrong || DispelType == DispelType.TemporaryStrong;

        /// <summary>
        /// 是否是临时驱散 [ 需注意持续性驱散是在持续时间内将特效无效化而不是移除，适用临时驱散机制 ]
        /// </summary>
        public bool IsTemporaryDispel => DispelType == DispelType.DurativeWeak || DispelType == DispelType.TemporaryWeak || DispelType == DispelType.DurativeStrong || DispelType == DispelType.TemporaryStrong;

        /// <summary>
        /// 是否处于临时被驱散状态 [ 如果使用后不手动恢复为 false，那么行动顺序表会在时间流逝时恢复它 ]
        /// <para/>注意看标准实现，需要配合 <see cref="OnEffectLost"/> 和 <see cref="OnEffectGained"/> 使用
        /// </summary>
        public bool IsBeingTemporaryDispelled { get; set; } = false;

        /// <summary>
        /// 无视免疫类型
        /// </summary>
        public virtual ImmuneType IgnoreImmune { get; set; } = ImmuneType.None;

        /// <summary>
        /// 豁免性的具体说明
        /// </summary>
        public virtual string ExemptionDescription
        {
            get
            {
                StringBuilder builder = new();
                if (Exemptable)
                {
                    builder.AppendLine($"豁免类型：{CharacterSet.GetPrimaryAttributeName(ExemptionType)}");
                    builder.Append($"豁免持续时间：{(ExemptDuration ? "是" : "否")}");
                }
                return builder.ToString();
            }
        }

        /// <summary>
        /// 是否可被属性豁免
        /// </summary>
        public bool Exemptable => ExemptionType != PrimaryAttribute.None;

        /// <summary>
        /// 豁免所需的属性类型
        /// </summary>
        public virtual PrimaryAttribute ExemptionType
        {
            get
            {
                return _exemptionType ?? SkillSet.GetExemptionTypeByEffectType(EffectType);
            }
            set
            {
                _exemptionType = value;
            }
        }

        /// <summary>
        /// 可豁免持续时间：为 true 时在自身回合开始时进行持续豁免检定
        /// </summary>
        public virtual bool ExemptDuration { get; set; } = false;

        /// <summary>
        /// 是否在施加时自动进行豁免检定；检定通过按本特效分别抵消，不影响同技能的其他特效
        /// </summary>
        public virtual bool ExemptOnApply { get; set; } = false;

        /// <summary>
        /// 豁免成功时减少持续时间的最小百分比（含端点），默认取自游戏平衡常数
        /// </summary>
        public virtual int ExemptionDurationReduceMinPercent { get; set; } = General.GameplayEquilibriumConstant.ExemptionDurationReduceMinPercent;

        /// <summary>
        /// 豁免成功时减少持续时间的最大百分比（含端点），默认取自游戏平衡常数
        /// </summary>
        public virtual int ExemptionDurationReduceMaxPercent { get; set; } = General.GameplayEquilibriumConstant.ExemptionDurationReduceMaxPercent;

        /// <summary>
        /// 豁免成功时减少的持续回合数，默认取自游戏平衡常数
        /// </summary>
        public virtual int ExemptionTurnReduce { get; set; } = General.GameplayEquilibriumConstant.ExemptionTurnReduce;

        /// <summary>
        /// 魔法效能% [ 来自技能 ]
        /// </summary>
        public double MagicEfficacy => Skill.MagicEfficacy;

        /// <summary>
        /// 效果描述
        /// </summary>
        public virtual string Description { get; set; } = "";

        /// <summary>
        /// 等级，跟随技能的等级
        /// </summary>
        public int Level => Skill.Level;

        /// <summary>
        /// 此特效的施加者，用于溯源
        /// </summary>
        public virtual Character? Source { get; set; } = null;

        /// <summary>
        /// 游戏中的行动顺序表实例，在技能效果被触发时，此实例会获得赋值，使用时需要判断其是否存在
        /// </summary>
        public IGamingQueue? GamingQueue { get; set; } = null;

        /// <summary>
        /// 随机数生成器
        /// </summary>
        public Random Random => GamingQueue?.Random ?? Random.Shared;

        /// <summary>
        /// 用于动态扩展特效的参数
        /// </summary>
        public Dictionary<string, object> Values { get; } = [];

        /// <summary>
        /// 输出文本或日志
        /// </summary>
        public Action<string> WriteLine
        {
            get
            {
                if (GamingQueue is null) return Console.WriteLine;
                else return GamingQueue.WriteLine;
            }
        }

        /// <summary>
        /// Values 构造动态特效参考这个构造函数
        /// </summary>
        /// <param name="skill"></param>
        /// <param name="args"></param>
        protected Effect(Skill skill, Dictionary<string, object>? args = null)
        {
            Skill = skill;
            if (args != null)
            {
                foreach (string key in args.Keys)
                {
                    Values[key] = args[key];
                }
            }
        }

        public Effect()
        {
            Skill = new();
        }

        /// <summary>
        /// 获得此特效时
        /// </summary>
        /// <param name="ctx">此刻有值：<see cref="HookContext.Trigger"/>（获得本特效的角色）。</param>
        public virtual void OnEffectGained(HookContext ctx)
        {

        }

        /// <summary>
        /// 失去此特效时
        /// </summary>
        /// <param name="ctx">此刻有值：<see cref="HookContext.Trigger"/>（失去本特效的角色）。</param>
        public virtual void OnEffectLost(HookContext ctx)
        {

        }

        /// <summary>
        /// 游戏开始时触发（第一回合开始前）
        /// </summary>
        /// <param name="ctx">此刻有值：<see cref="HookContext.Trigger"/> 为 null（全队列广播）；需要角色时请遍历 <see cref="GamingQueue"/>。</param>
        public virtual void OnGameStart(HookContext ctx)
        {

        }

        /// <summary>
        /// 在伤害计算前修改伤害类型<para/>
        /// 返回 <see cref="AlterDamageTypeResult"/>（默认 <c>default</c> = 不干预）。
        /// </summary>
        /// <param name="ctx">
        /// 此刻有值：<see cref="HookContext.Trigger"/>（攻击者）、<see cref="DamageContext.Enemy"/>（受击者）、<see cref="DamageContext.IsNormalAttack"/>、<see cref="DamageContext.DamageType"/>、<see cref="DamageContext.MagicType"/>。
        /// </param>
        /// <returns>IsNormalAttack/DamageType/MagicType 非 null 时覆盖对应值，框架据此判断是否切换伤害算法。</returns>
        public virtual AlterDamageTypeResult AlterDamageTypeBeforeCalculation(DamageContext ctx)
        {
            return default;
        }

        /// <summary>
        /// 在伤害计算前修改预期伤害
        /// </summary>
        /// <param name="ctx">
        /// 此刻有值：<see cref="HookContext.Trigger"/>（攻击者）、<see cref="DamageContext.Enemy"/>（受击者）、<see cref="DamageContext.Damage"/>（当前预期伤害）、<see cref="DamageContext.IsNormalAttack"/>、<see cref="DamageContext.TotalDamageBonus"/>。
        /// </param>
        /// <returns>返回伤害增减值（正为增、负为减；SUM 聚合）。</returns>
        public virtual double AlterExpectedDamageBeforeCalculation(DamageContext ctx)
        {
            return 0;
        }

        /// <summary>
        /// 在伤害计算完成后修改实际伤害<para/>
        /// 返回 <see cref="AlterActualDamageResult"/>（默认 <c>default</c> = 无增减、不化解）。
        /// </summary>
        /// <param name="ctx">
        /// 此刻有值：<see cref="HookContext.Trigger"/>（攻击者）、<see cref="DamageContext.Enemy"/>（受击者）、<see cref="DamageContext.Damage"/>（当前伤害）、<see cref="DamageContext.DamageResult"/>（当前结算结果）、<see cref="DamageContext.IsEvaded"/>、<see cref="DamageContext.TotalDamageBonus"/>。
        /// </param>
        /// <returns>DamageDelta：实际伤害增减值；IsEvaded：置 true 化解本次伤害（结算结果改写为闪避）。</returns>
        public virtual AlterActualDamageResult AlterActualDamageAfterCalculation(DamageContext ctx)
        {
            return default;
        }

        /// <summary>
        /// 在应用真实伤害前触发<para/>
        /// 返回 <see cref="BeforeApplyTrueDamageResult"/>（默认 <c>default</c> = 正常结算真实伤害）。
        /// </summary>
        /// <param name="ctx">
        /// 此刻有值：<see cref="HookContext.Trigger"/>（攻击者）、<see cref="DamageContext.Enemy"/>（受击者）、<see cref="DamageContext.Damage"/>、<see cref="DamageContext.DamageResult"/>。
        /// </param>
        /// <returns>NullifyDamage 置 true 化解本次真实伤害（结算结果改写为闪避，伤害归零）。</returns>
        public virtual BeforeApplyTrueDamageResult BeforeApplyTrueDamage(DamageContext ctx)
        {
            return default;
        }

        /// <summary>
        /// 伤害应用时触发<para/>
        /// 返回 <see cref="OnApplyDamageResult"/>（默认 <c>default</c> = 保留默认输出消息）。
        /// </summary>
        /// <param name="ctx">
        /// 此刻有值：<see cref="HookContext.Trigger"/>（受击方视角）、<see cref="DamageContext.Enemy"/>（攻击方）、<see cref="DamageContext.Damage"/> / <see cref="DamageContext.ActualDamage"/> / <see cref="DamageContext.DamageResult"/> / <see cref="DamageContext.ShieldMessage"/> / <see cref="DamageContext.OriginalMessage"/>（默认输出消息）。
        /// </param>
        /// <returns>OriginalMessage 非 null 时覆盖伤害输出消息。</returns>
        public virtual OnApplyDamageResult OnApplyDamage(DamageContext ctx)
        {
            return default;
        }

        /// <summary>
        /// 在完成普通攻击动作之后修改硬直时间<para/>
        /// 返回 <see cref="AlterHardnessTimeResult"/>（默认 <c>default</c> = 不干预）。
        /// </summary>
        /// <param name="ctx">
        /// 此刻有值：<see cref="HookContext.Trigger"/>（行动者）、<see cref="HardnessContext.BaseHardnessTime"/>（当前基础硬直）、<see cref="HardnessContext.IsCheckProtected"/>。
        /// </param>
        /// <returns>Factor：硬直时间比率修正（最终硬直 = 当前 × (1 + Factor)）；ClearHardnessTime：清零硬直并解除插队保护；OverrideCheckProtected：插队保护覆盖。</returns>
        public virtual AlterHardnessTimeResult AlterHardnessTimeAfterNormalAttack(HardnessContext ctx)
        {
            return default;
        }

        /// <summary>
        /// 在完成释放技能动作之后修改硬直时间<para/>
        /// 返回 <see cref="AlterHardnessTimeResult"/>（默认 <c>default</c> = 不干预）。
        /// </summary>
        /// <param name="ctx">
        /// 此刻有值：<see cref="HookContext.Trigger"/>（行动者）、<see cref="HardnessContext.Skill"/>（刚释放的技能）、<see cref="HardnessContext.BaseHardnessTime"/>、<see cref="HardnessContext.IsCheckProtected"/>。
        /// </param>
        /// <returns>同 <see cref="AlterHardnessTimeAfterNormalAttack(HardnessContext)"/> 的返回语义。</returns>
        public virtual AlterHardnessTimeResult AlterHardnessTimeAfterCastSkill(HardnessContext ctx)
        {
            return default;
        }

        /// <summary>
        /// 在造成伤害时，修改获得的能量<para/>
        /// 返回 <see cref="AlterEPResult"/>（默认 <c>default</c> = 不修改能量获取）。
        /// </summary>
        /// <param name="ctx">
        /// 此刻有值：<see cref="HookContext.Trigger"/>（攻击者，获得能量方）、<see cref="DamageContext.Enemy"/>、<see cref="DamageContext.BaseEP"/>（当前基础能量获取值）。
        /// </param>
        /// <returns>BaseEP 非 null 时覆盖能量获取值。</returns>
        public virtual AlterEPResult AlterEPAfterDamage(DamageContext ctx)
        {
            return default;
        }

        /// <summary>
        /// 在受到伤害时，修改获得的能量<para/>
        /// 返回 <see cref="AlterEPResult"/>（默认 <c>default</c> = 不修改能量获取）。
        /// </summary>
        /// <param name="ctx">
        /// 此刻有值：<see cref="HookContext.Trigger"/>（受击者，获得能量方）、<see cref="DamageContext.Enemy"/>（攻击方视角，此为其既有语义）、<see cref="DamageContext.BaseEP"/>（当前基础能量获取值）。
        /// </param>
        /// <returns>BaseEP 非 null 时覆盖能量获取值。</returns>
        public virtual AlterEPResult AlterEPAfterGetDamage(DamageContext ctx)
        {
            return default;
        }

        /// <summary>
        /// 技能开始吟唱时 [ 爆发技插队可触发此项 ]
        /// </summary>
        /// <param name="ctx">此刻有值：<see cref="HookContext.Trigger"/>（施法者）、<see cref="SkillCastContext.Skill"/>（正在吟唱的技能）、<see cref="SkillCastContext.DP"/>、<see cref="SkillCastContext.Targets"/> / <see cref="SkillCastContext.Grids"/> / <see cref="SkillCastContext.Others"/>（目标信息）。</param>
        public virtual void OnSkillCasting(SkillCastContext ctx)
        {

        }

        /// <summary>
        /// 在技能吟唱将被打断前触发<para/>
        /// 返回 <see cref="BeforeSkillCastWillBeInterruptedResult"/>（默认 <c>default</c> = 允许打断）。
        /// </summary>
        /// <param name="ctx">
        /// 此刻有值：<see cref="HookContext.Trigger"/>（吟唱者）、<see cref="SkillCastContext.Skill"/>（正在吟唱的技能）、<see cref="SkillCastContext.Interrupter"/>（打断者）。
        /// </param>
        /// <returns>BlockInterruption 置 true 阻止本次施法被打断。</returns>
        public virtual BeforeSkillCastWillBeInterruptedResult BeforeSkillCastWillBeInterrupted(SkillCastContext ctx)
        {
            return default;
        }

        /// <summary>
        /// 技能吟唱被打断时
        /// </summary>
        /// <param name="ctx">此刻有值：<see cref="HookContext.Trigger"/>（施法者）、<see cref="SkillCastContext.Skill"/>（被打断的技能）、<see cref="SkillCastContext.Interrupter"/>（打断者）。</param>
        public virtual void OnSkillCastInterrupted(SkillCastContext ctx)
        {

        }

        /// <summary>
        /// 吟唱结束后释放技能（魔法）/ 直接释放技能（战技/爆发技）
        /// </summary>
        /// <param name="ctx">此刻有值：<see cref="HookContext.Trigger"/>（施法者）、<see cref="SkillCastContext.Skill"/>、<see cref="SkillCastContext.Targets"/> / <see cref="SkillCastContext.Grids"/> / <see cref="SkillCastContext.Others"/>、<see cref="SkillCastContext.Cost"/> / <see cref="SkillCastContext.EPCost"/> / <see cref="SkillCastContext.MPCost"/>（本次消耗）。</param>
        public virtual void OnSkillCasted(SkillCastContext ctx)
        {

        }

        /// <summary>
        /// 对目标触发技能效果（局外）
        /// </summary>
        /// <param name="ctx">此刻有值：<see cref="HookContext.Trigger"/>（局外场景可能为 null）、<see cref="SkillCastContext.Skill"/>、<see cref="SkillCastContext.Targets"/> / <see cref="SkillCastContext.Grids"/> / <see cref="SkillCastContext.Others"/>。</param>
        public virtual void OnSkillCastedOutside(SkillCastContext ctx)
        {

        }

        /// <summary>
        /// 在技能释放前触发 [ 技能的特效组 ]
        /// </summary>
        /// <param name="ctx">此刻有值：<see cref="HookContext.Trigger"/>（施法者）、<see cref="SkillCastContext.Skill"/>、<see cref="SkillCastContext.Targets"/> / <see cref="SkillCastContext.Grids"/> / <see cref="SkillCastContext.Others"/>。</param>
        public virtual void BeforeSkillCasted(SkillCastContext ctx)
        {

        }

        /// <summary>
        /// 在技能释放前触发 [ 状态栏特效 ]<para/>
        /// 返回 <see cref="BeforeSkillCastedOnStatusResult"/>（默认 <c>default</c> = 保留目标）。
        /// </summary>
        /// <param name="ctx">
        /// 此刻有值：<see cref="HookContext.Trigger"/>（施法者）、<see cref="SkillCastContext.Skill"/>、<see cref="SkillCastContext.Targets"/> / <see cref="SkillCastContext.Grids"/> / <see cref="SkillCastContext.Others"/>。
        /// </param>
        /// <returns>RemoveFromTargets 置 true 将当前目标从技能目标集合中移除。</returns>
        public virtual BeforeSkillCastedOnStatusResult BeforeSkillCastedOnStatus(SkillCastContext ctx)
        {
            return default;
        }

        /// <summary>
        /// 在技能释放后触发 [ 技能的特效组 ]
        /// </summary>
        /// <param name="ctx">此刻有值：<see cref="HookContext.Trigger"/>（施法者）、<see cref="SkillCastContext.Skill"/>、<see cref="SkillCastContext.Targets"/> / <see cref="SkillCastContext.Grids"/> / <see cref="SkillCastContext.Others"/>。</param>
        public virtual void AfterSkillCasted(SkillCastContext ctx)
        {

        }

        /// <summary>
        /// 在时间流逝期间应用生命/魔法/能量回复前触发<para/>
        /// 返回 <see cref="BeforeApplyRecoveryResult"/>（默认 <c>default</c> = 允许回复，不修改回复量）。
        /// </summary>
        /// <param name="ctx">
        /// 此刻有值：<see cref="HookContext.Trigger"/>（角色版为角色，地图格版为 null）、<see cref="TimeLapseContext.Grid"/>（地图格版为目标格）、<see cref="TimeLapseContext.Elapsed"/>（流逝时间）、<see cref="TimeLapseContext.HR"/>（本回合生命回复量）、<see cref="TimeLapseContext.MR"/>（本回合魔法回复量）、<see cref="TimeLapseContext.ER"/>（本回合能量回复量）。
        /// </param>
        /// <returns>CancelRecovery 置 true 取消本次回复；HROverride/MROverride/EROverride 非 null 时覆盖对应回复量。</returns>
        public virtual BeforeApplyRecoveryResult BeforeApplyRecoveryAtTimeLapsing(TimeLapseContext ctx)
        {
            return default;
        }

        /// <summary>
        /// 时间流逝时（角色版与地图格版共用此钩子）
        /// </summary>
        /// <param name="ctx">
        /// 此刻有值：<see cref="HookContext.Trigger"/>（角色版为角色）、<see cref="TimeLapseContext.Grid"/>（地图格版为目标格）、<see cref="TimeLapseContext.Elapsed"/>（流逝时间）。
        /// </param>
        public virtual void OnTimeElapsed(TimeLapseContext ctx)
        {

        }

        /// <summary>
        /// 在完成伤害结算后
        /// </summary>
        /// <param name="ctx">此刻有值：<see cref="HookContext.Trigger"/>（攻击者）、<see cref="DamageContext.Enemy"/>（受击者）、<see cref="DamageContext.Damage"/> / <see cref="DamageContext.ActualDamage"/> / <see cref="DamageContext.DamageResult"/> / <see cref="DamageContext.DamageType"/> / <see cref="DamageContext.MagicType"/> / <see cref="DamageContext.IsNormalAttack"/>（本次结算结果）。</param>
        public virtual void AfterDamageCalculation(DamageContext ctx)
        {

        }

        /// <summary>
        /// 在治疗结算前触发<para/>
        /// 返回 <see cref="BeforeHealToTargetResult"/>（默认 <c>default</c> = 允许治疗）。
        /// </summary>
        /// <param name="ctx">
        /// 此刻有值：<see cref="HookContext.Trigger"/>（治疗者）、<see cref="HealContext.Target"/>（被治疗者）、<see cref="HealContext.Heal"/>（本次治疗量）。
        /// </param>
        /// <returns>CancelHeal 置 true 取消本次治疗。</returns>
        public virtual BeforeHealToTargetResult BeforeHealToTarget(HealContext ctx)
        {
            return default;
        }

        /// <summary>
        /// 在 <see cref="BeforeHealToTarget"/> 后、治疗结算前修改治疗值<para/>
        /// 返回 <see cref="AlterHealValueResult"/>（默认 <c>default</c> = 无增减、不请求复活）。
        /// </summary>
        /// <param name="ctx">
        /// 此刻有值：<see cref="HookContext.Trigger"/>（治疗者）、<see cref="HealContext.Target"/>（被治疗者）、<see cref="HealContext.Heal"/>（本次治疗量）、<see cref="HealContext.IsRespawn"/>、<see cref="HealContext.CanRespawn"/>、<see cref="HealContext.TotalHealBonus"/>。
        /// </param>
        /// <returns>HealDelta：治疗量增减值（可为负）；AllowRespawn：请求复活许可。</returns>
        public virtual AlterHealValueResult AlterHealValueBeforeHealToTarget(HealContext ctx)
        {
            return default;
        }

        /// <summary>
        /// 在特效持有者的回合开始前
        /// </summary>
        /// <param name="ctx">
        /// 此刻有值：<see cref="HookContext.Trigger"/>（本回合行动角色）、<see cref="TurnContext.DP"/>、<see cref="TurnContext.Enemys"/> / <see cref="TurnContext.Teammates"/> / <see cref="TurnContext.Skills"/> / <see cref="TurnContext.Items"/>（当前可选列表，可就地修改内容）。
        /// </param>
        public virtual void OnTurnStart(TurnContext ctx)
        {

        }

        /// <summary>
        /// 在特效持有者的回合结束后
        /// </summary>
        /// <param name="ctx">
        /// 此刻有值：<see cref="HookContext.Trigger"/>（行动结束角色）、<see cref="TurnContext.DP"/>。
        /// </param>
        public virtual void OnTurnEnd(TurnContext ctx)
        {

        }

        /// <summary>
        /// 技能被升级时
        /// </summary>
        /// <param name="ctx">此刻有值：<see cref="HookContext.Trigger"/>（技能持有者）、<see cref="LevelUpContext.Level"/>（新等级）。</param>
        public virtual void OnSkillLevelUp(LevelUpContext ctx)
        {

        }

        /// <summary>
        /// 特效持有者升级时
        /// </summary>
        /// <param name="ctx">此刻有值：<see cref="HookContext.Trigger"/>（升级的角色）、<see cref="LevelUpContext.Level"/>（新等级）。</param>
        public virtual void OnOwnerLevelUp(LevelUpContext ctx)
        {

        }

        /// <summary>
        /// 在完成死亡结算后 [ 全体广播 ]
        /// </summary>
        /// <param name="ctx">此刻有值：<see cref="HookContext.Trigger"/>（亡者）、<see cref="DeathContext.Killer"/>（击杀者，可为 null）、<see cref="DeathContext.HasMaster"/>、<see cref="DeathContext.ContinuousKilling"/> / <see cref="DeathContext.EarnedMoney"/> / <see cref="DeathContext.Assists"/>（统计快照）。</param>
        public virtual void AfterDeathCalculation(DeathContext ctx)
        {

        }

        /// <summary>
        /// 闪避检定前触发<para/>
        /// 返回 <see cref="BeforeEvadeCheckResult"/>（默认 <c>default</c> = 正常检定，无加值）。
        /// </summary>
        /// <param name="ctx">
        /// 此刻有值：<see cref="HookContext.Trigger"/>（攻击者）、<see cref="DamageContext.Enemy"/>（受击者，通常为闪避方）、<see cref="DamageContext.IsNormalAttack"/>、<see cref="DamageContext.Dice"/>（本次检定骰子）、<see cref="DamageContext.ThrowingBonus"/>（当前检定加值）。
        /// </param>
        /// <returns>SkipEvadeCheck 置 true 可无视闪避（攻击必中）；ThrowingBonusDelta 提供检定加值增量。</returns>
        public virtual BeforeEvadeCheckResult BeforeEvadeCheck(DamageContext ctx)
        {
            return default;
        }

        /// <summary>
        /// 在触发闪避时<para/>
        /// 返回 <see cref="OnEvadedTriggeredResult"/>（默认 <c>default</c> = 闪避生效）。
        /// </summary>
        /// <param name="ctx">
        /// 此刻有值：<see cref="HookContext.Trigger"/>（攻击者）、<see cref="DamageContext.Enemy"/>（受击者，闪避方）、<see cref="DamageContext.Damage"/> / <see cref="DamageContext.DamageResult"/>、<see cref="DamageContext.Dice"/>。
        /// </param>
        /// <returns>IgnoreEvaded 置 true 无视本次闪避（本次攻击判定为命中）。</returns>
        public virtual OnEvadedTriggeredResult OnEvadedTriggered(DamageContext ctx)
        {
            return default;
        }

        /// <summary>
        /// 暴击检定前触发<para/>
        /// 返回 <see cref="BeforeCriticalCheckResult"/>（默认 <c>default</c> = 正常检定，无加值）。
        /// </summary>
        /// <param name="ctx">
        /// 此刻有值：<see cref="HookContext.Trigger"/>（攻击者）、<see cref="DamageContext.Enemy"/>（受击者）、<see cref="DamageContext.IsNormalAttack"/>、<see cref="DamageContext.Dice"/>（本次检定骰子）、<see cref="DamageContext.ThrowingBonus"/>（当前检定加值）。
        /// </param>
        /// <returns>SkipCriticalCheck 置 true 可跳过暴击检定（本次必不暴击）；ThrowingBonusDelta 提供检定加值增量。</returns>
        public virtual BeforeCriticalCheckResult BeforeCriticalCheck(DamageContext ctx)
        {
            return default;
        }

        /// <summary>
        /// 在触发暴击时
        /// </summary>
        /// <param name="ctx">此刻有值：<see cref="HookContext.Trigger"/>（攻击者）、<see cref="DamageContext.Enemy"/>、<see cref="DamageContext.Damage"/>（暴击后最终伤害）、<see cref="DamageContext.Dice"/>（暴击检定骰子）。</param>
        public virtual void OnCriticalDamageTriggered(DamageContext ctx)
        {

        }

        /// <summary>
        /// 角色属性发生变化
        /// </summary>
        /// <param name="ctx">此刻有值：<see cref="HookContext.Trigger"/>（属性发生变化的角色）。</param>
        public virtual void OnAttributeChanged(HookContext ctx)
        {

        }

        /// <summary>
        /// 行动开始前，修改可选择的 <see cref="SelectionContext.Enemys"/>, <see cref="SelectionContext.Teammates"/>, <see cref="SelectionContext.Skills"/> 列表
        /// </summary>
        /// <param name="ctx">
        /// 此刻有值：<see cref="HookContext.Trigger"/>（本回合行动角色）、<see cref="SelectionContext.Enemys"/> / <see cref="SelectionContext.Teammates"/> / <see cref="SelectionContext.Skills"/> / <see cref="SelectionContext.Items"/>（当前可选列表，可就地修改内容）、<see cref="SelectionContext.ContinuousKilling"/> / <see cref="SelectionContext.EarnedMoney"/>（统计副本）。
        /// </param>
        public virtual void AlterSelectListBeforeAction(SelectionContext ctx)
        {

        }

        /// <summary>
        /// 开始选择移动目标前
        /// </summary>
        /// <param name="ctx">
        /// 此刻有值：<see cref="HookContext.Trigger"/>、<see cref="SelectionContext.Map"/>、<see cref="SelectionContext.MoveRange"/>（可移动范围，可就地修改内容）。
        /// </param>
        public virtual void BeforeSelectTargetGrid(SelectionContext ctx)
        {

        }

        /// <summary>
        /// 开始选择目标前，修改可选择的 <see cref="SelectionContext.Enemys"/>, <see cref="SelectionContext.Teammates"/> 列表<para/>
        /// <see cref="SelectionContext.Skill"/> 有两种，使用时注意判断是 <see cref="Entity.Skill"/> 还是 <see cref="NormalAttack"/>
        /// </summary>
        /// <param name="ctx">
        /// 此刻有值：<see cref="HookContext.Trigger"/>、<see cref="SelectionContext.Skill"/> / <see cref="SelectionContext.NormalAttack"/>、<see cref="SelectionContext.AllEnemys"/> / <see cref="SelectionContext.AllTeammates"/>（全量列表）、<see cref="SelectionContext.Enemys"/> / <see cref="SelectionContext.Teammates"/>（当前可选列表，可就地修改内容）。
        /// </param>
        public virtual void AlterSelectListBeforeSelection(SelectionContext ctx)
        {

        }

        /// <summary>
        /// 行动开始前，指定角色的行动（替代顺序表自带的概率决策）；或修改对应的操作触发概率与可用性<para/>
        /// 返回 <see cref="AlterActionTypeResult"/>（默认 <c>default</c> = 不干预）。
        /// </summary>
        /// <param name="ctx">
        /// 此刻有值：<see cref="HookContext.Trigger"/>（决策角色）、<see cref="DecisionContext.DP"/>、<see cref="DecisionContext.State"/>、
        /// <see cref="DecisionContext.CanUseItem"/> / <see cref="DecisionContext.CanCastSkill"/>（当前可用判定）、
        /// <see cref="DecisionContext.PUseItem"/> / <see cref="DecisionContext.PCastSkill"/> / <see cref="DecisionContext.PNormalAttack"/>（当前触发概率）。
        /// 读取到的概率/可用性为“此前特效已生效”的最新值。
        /// </param>
        /// <returns>ActionType：行动类型（None = 不指定）；ForceAction：置 true 且 ActionType 非 None 时强制该行动；CanUseItem/CanCastSkill/PUseItem/PCastSkill/PNormalAttack：非 null 覆盖对应值。</returns>
        public virtual AlterActionTypeResult AlterActionTypeBeforeAction(DecisionContext ctx)
        {
            return default;
        }

        /// <summary>
        /// 可重写对某个特效的驱散实现，适用于特殊驱散类型 [ 覆盖本方法即接管驱散实现，可调用基类复用标准驱散 ]
        /// </summary>
        /// <param name="ctx">此刻有值：<see cref="HookContext.Trigger"/>（驱散者）、<see cref="DispelContext.Target"/>（被驱散角色）、<see cref="DispelContext.Effect"/>（被驱散的特效）、<see cref="DispelContext.DispellerEffect"/>（即 this，正在执行驱散的特效）、<see cref="DispelContext.IsEnemy"/>（是否敌方驱散）。</param>
        public virtual void OnDispellingEffect(DispelContext ctx)
        {
            Character? target = ctx.Target;
            Effect? effect = ctx.Effect;
            if (target is null || effect is null) return;
            bool isEnemy = ctx.IsEnemy;
            bool isDispel = false;
            // 先看特效整体是不是能被驱散的
            switch (effect.DispelledType)
            {
                case DispelledType.Weak:
                    if (CanWeakDispel)
                    {
                        isDispel = true;
                    }
                    break;
                case DispelledType.Strong:
                    if (CanStrongDispel)
                    {
                        isDispel = true;
                    }
                    break;
                default:
                    break;
            }
            if (isDispel)
            {
                bool removeEffectTypes = false;
                bool removeEffectStates = false;
                // 接下来再看看特效给角色施加的特效类型和改变状态是不是能被驱散的
                // 检查特效持续性
                if (effect.DurativeWithoutDuration || (effect.Durative && effect.Duration > 0) || effect.DurationTurn > 0)
                {
                    // 先从角色身上移除特效类型
                    if (isEnemy != effect.IsDebuff)
                    {
                        if (target.CharacterEffectTypes.TryGetValue(effect, out List<EffectType>? types) && types != null)
                        {
                            RemoveEffectTypesByDispel(types, isEnemy);
                            if (types.Count == 0)
                            {
                                target.CharacterEffectTypes.Remove(effect);
                                removeEffectTypes = true;
                            }
                        }
                        else
                        {
                            removeEffectTypes = true;
                        }
                    }
                    // 友方移除控制状态
                    if (!isEnemy && effect.IsDebuff)
                    {
                        if (target.CharacterEffectStates.TryGetValue(effect, out List<CharacterState>? states) && states != null)
                        {
                            RemoveEffectStatesByDispel(states);
                            if (states.Count == 0)
                            {
                                target.CharacterEffectStates.Remove(effect);
                                removeEffectStates = true;
                            }
                        }
                        else
                        {
                            removeEffectStates = true;
                        }
                    }
                    target.UpdateCharacterState();
                }
                // 移除整个特效
                if (removeEffectTypes && removeEffectStates)
                {
                    if (IsTemporaryDispel)
                    {
                        effect.IsBeingTemporaryDispelled = true;
                        WriteLine($"[ {target} ] 暂时失去了 [ {effect.Name} ] 效果。");
                    }
                    else
                    {
                        effect.RemainDuration = 0;
                        effect.RemainDurationTurn = 0;
                        target.Effects.Remove(effect);
                        WriteLine($"[ {target} ] 失去了 [ {effect.Name} ] 效果。");
                    }
                    effect.RecordEffectTriggeredIfOverridden(nameof(OnEffectLost), target);
                    effect.OnEffectLost(new HookContext(GamingQueue, target));
                }
            }
        }

        /// <summary>
        /// 当特效被驱散时触发<para/>
        /// 返回 <see cref="OnEffectIsBeingDispelledResult"/>（默认 <c>default</c> = 允许被驱散）。
        /// </summary>
        /// <param name="ctx">
        /// 此刻有值：<see cref="HookContext.Trigger"/>（驱散者）、<see cref="DispelContext.Target"/>（被驱散角色）、<see cref="DispelContext.Effect"/>（被驱散的特效，即持有者自身）、<see cref="DispelContext.DispellerEffect"/>（正在执行驱散的特效）、<see cref="DispelContext.IsEnemy"/>。
        /// </param>
        /// <returns>BlockDispel 置 true 阻止本次驱散。</returns>
        public virtual OnEffectIsBeingDispelledResult OnEffectIsBeingDispelled(DispelContext ctx)
        {
            return default;
        }

        /// <summary>
        /// 当角色触发生命偷取前<para/>
        /// 返回 <see cref="BeforeLifestealResult"/>（默认 <c>default</c> = 允许生命偷取）。
        /// </summary>
        /// <param name="ctx">
        /// 此刻有值：<see cref="HookContext.Trigger"/>（偷取者）、<see cref="LifestealContext.Enemy"/>（被偷取方）、<see cref="LifestealContext.Damage"/>（造成伤害）、<see cref="LifestealContext.Steal"/>（偷取量）。
        /// </param>
        /// <returns>CancelLifesteal 置 true 取消本次生命偷取。</returns>
        public virtual BeforeLifestealResult BeforeLifesteal(LifestealContext ctx)
        {
            return default;
        }

        /// <summary>
        /// 当角色触发生命偷取后
        /// </summary>
        /// <param name="ctx">此刻有值：<see cref="HookContext.Trigger"/>（偷取者）、<see cref="LifestealContext.Enemy"/>（被偷取方）、<see cref="LifestealContext.Damage"/> / <see cref="LifestealContext.Steal"/>（结算结果）。</param>
        public virtual void AfterLifesteal(LifestealContext ctx)
        {

        }

        /// <summary>
        /// 在角色护盾结算前触发<para/>
        /// 返回 <see cref="BeforeShieldCalculationResult"/>（默认 <c>default</c> = 正常护盾结算）。
        /// </summary>
        /// <param name="ctx">
        /// 此刻有值：<see cref="HookContext.Trigger"/>（受击方）、<see cref="ShieldContext.Attacker"/>（攻击方）、<see cref="ShieldContext.DamageType"/> / <see cref="ShieldContext.MagicType"/>、<see cref="ShieldContext.Damage"/>（本次伤害）、<see cref="ShieldContext.Message"/>。
        /// </param>
        /// <returns>SkipShield 置 true 跳过护盾结算；DamageReduce 提供护盾减伤；Message 覆盖输出消息。</returns>
        public virtual BeforeShieldCalculationResult BeforeShieldCalculation(ShieldContext ctx)
        {
            return default;
        }

        /// <summary>
        /// 在角色护盾有效防御时 [ 破碎本身不会触发此钩子，但破碎后化解可触发 ]
        /// </summary>
        /// <param name="ctx">
        /// 此刻有值：<see cref="HookContext.Trigger"/>（护盾持有方）、<see cref="ShieldContext.Attacker"/>、<see cref="ShieldContext.DamageType"/> / <see cref="ShieldContext.MagicType"/>、<see cref="ShieldContext.Damage"/>、<see cref="ShieldContext.ShieldType"/>。
        /// </param>
        public virtual void OnShieldNeutralizeDamage(ShieldContext ctx)
        {

        }

        /// <summary>
        /// 当角色护盾破碎时 [ <see cref="ShieldContext.ShieldType"/> 非绑定特效版与 <see cref="ShieldContext.ShieldEffect"/> 绑定特效版共用此钩子 ]<para/>
        /// 返回 <see cref="OnShieldBrokenResult"/>（默认 <c>default</c> = 不化解，继续扣减生命）。
        /// </summary>
        /// <param name="ctx">
        /// 此刻有值：<see cref="HookContext.Trigger"/>（护盾持有方）、<see cref="ShieldContext.Attacker"/>、<see cref="ShieldContext.OverFlowing"/>（当前溢出伤害）、<see cref="ShieldContext.ShieldType"/> 或 <see cref="ShieldContext.ShieldEffect"/>。
        /// </param>
        /// <returns>NullifyRemainingDamage 置 true 可化解剩余伤害（阻止后续扣除角色生命值）。</returns>
        public virtual OnShieldBrokenResult OnShieldBroken(ShieldContext ctx)
        {
            return default;
        }

        /// <summary>
        /// 在免疫检定时触发<para/>
        /// 返回 <see cref="OnImmuneCheckResult"/>（默认 <c>default</c> = 不无视免疫）。
        /// </summary>
        /// <param name="ctx">
        /// 此刻有值：<see cref="HookContext.Trigger"/>（施法者/攻击方）、<see cref="ImmuneContext.Target"/>（免疫检定目标）、<see cref="ImmuneContext.Skill"/>、<see cref="ImmuneContext.Item"/>。
        /// </param>
        /// <returns>IgnoreImmunity 置 true 使免疫检定不通过（无视目标免疫）。</returns>
        public virtual OnImmuneCheckResult OnImmuneCheck(ImmuneContext ctx)
        {
            return default;
        }

        /// <summary>
        /// 在伤害免疫检定时触发<para/>
        /// 返回 <see cref="OnDamageImmuneCheckResult"/>（默认 <c>default</c> = 免疫生效）。
        /// </summary>
        /// <param name="ctx">
        /// 此刻有值：<see cref="HookContext.Trigger"/>（攻击方）、<see cref="DamageContext.Enemy"/>（免疫检定目标）、<see cref="DamageContext.DamageType"/> / <see cref="DamageContext.MagicType"/>、<see cref="DamageContext.IsNormalAttack"/>。
        /// </param>
        /// <returns>IgnoreDamageImmunity 置 true 使免疫检定不通过（本次伤害无视免疫）。</returns>
        public virtual OnDamageImmuneCheckResult OnDamageImmuneCheck(DamageContext ctx)
        {
            return default;
        }

        /// <summary>
        /// 在特效豁免检定时触发<para/>
        /// 返回 <see cref="OnExemptionCheckResult"/>（默认 <c>default</c> = 正常豁免检定、无加值）。
        /// </summary>
        /// <param name="ctx">
        /// 此刻有值：<see cref="HookContext.Trigger"/>（被检定角色）、<see cref="ImmuneContext.Source"/>（施加特效的来源）、<see cref="ImmuneContext.Effect"/>（被检定的特效）、<see cref="ImmuneContext.IsEvade"/>、<see cref="ImmuneContext.ThrowingBonus"/>（当前检定加值）。
        /// </param>
        /// <returns>SkipExemptionCheck 置 true 跳过豁免检定；ThrowingBonusDelta 提供检定加值增量。</returns>
        public virtual OnExemptionCheckResult OnExemptionCheck(ImmuneContext ctx)
        {
            return default;
        }

        /// <summary>
        /// 在角色开始行动时触发
        /// </summary>
        /// <param name="ctx">此刻有值：<see cref="HookContext.Trigger"/>（即将行动的角色）、<see cref="ActionContext.ActionType"/>（已定行动类型）、<see cref="ActionContext.DP"/>。</param>
        public virtual void OnCharacterActionStart(ActionContext ctx)
        {

        }

        /// <summary>
        /// 在角色行动后触发，注意这个钩子是广播队列所有角色
        /// </summary>
        /// <param name="ctx">此刻有值：<see cref="HookContext.Trigger"/>（已行动的角色）、<see cref="ActionContext.ActionType"/>、<see cref="ActionContext.DP"/>。全队列广播。</param>
        public virtual void OnCharacterActionTaken(ActionContext ctx)
        {

        }

        /// <summary>
        /// 在角色回合决策结束后触发
        /// </summary>
        /// <param name="ctx">此刻有值：<see cref="HookContext.Trigger"/>（决策完成角色）、<see cref="ActionContext.DP"/>。</param>
        public virtual void OnCharacterDecisionCompleted(ActionContext ctx)
        {

        }

        /// <summary>
        /// 在角色取得询问反应的答复时触发
        /// </summary>
        /// <param name="ctx">此刻有值：<see cref="HookContext.Trigger"/>（被询问角色）、<see cref="InquiryContext.Options"/>（询问选项）、<see cref="InquiryContext.DP"/>、<see cref="InquiryContext.Response"/>（事件处理器给出的答复）。</param>
        public virtual void OnCharacterInquiry(InquiryContext ctx)
        {

        }

        /// <summary>
        /// 回合奖励被发放到角色（获得）时触发<para/>
        /// <see cref="RoundRewardContext.Thief"/> 与 <see cref="RoundRewardContext.From"/> 此刻为 null
        /// </summary>
        /// <param name="ctx">此刻有值：<see cref="HookContext.Trigger"/>（获得奖励的角色）、<see cref="RoundRewardContext.Binding"/>、<see cref="RoundRewardContext.TurnKey"/>、<see cref="RoundRewardContext.Skills"/>。</param>
        public virtual void OnRoundRewardGained(RoundRewardContext ctx)
        {

        }

        /// <summary>
        /// 回合奖励从角色身上被移除时触发<para/>
        /// 包含：回合结束回收、吟唱被打断/施法者死亡时立即清理顺延奖励、特效主动移除
        /// </summary>
        /// <param name="ctx">此刻有值：<see cref="HookContext.Trigger"/>（失去奖励的角色）、<see cref="RoundRewardContext.Binding"/>、<see cref="RoundRewardContext.TurnKey"/>、<see cref="RoundRewardContext.Skills"/>、<see cref="RoundRewardContext.IsCarryOver"/>（是否为顺延奖励）。</param>
        public virtual void OnRoundRewardLost(RoundRewardContext ctx)
        {

        }

        /// <summary>
        /// 回合奖励被夺取时触发<para/>
        /// 原持有者与夺取者的特效都会被触发（见 <see cref="RoundRewardContext.Thief"/> / <see cref="RoundRewardContext.From"/> 判定归属）
        /// </summary>
        /// <param name="ctx">此刻有值：<see cref="HookContext.Trigger"/>（原持有者）、<see cref="RoundRewardContext.Binding"/>、<see cref="RoundRewardContext.TurnKey"/>（原持有者侧的目标键）、<see cref="RoundRewardContext.Skills"/>（全部被夺取项）、<see cref="RoundRewardContext.Thief"/>（夺取者）、<see cref="RoundRewardContext.From"/>（原持有者）。</param>
        public virtual void OnRoundRewardStolen(RoundRewardContext ctx)
        {

        }

        /// <summary>
        /// 角色完成移动后
        /// </summary>
        /// <param name="ctx">此刻有值：<see cref="HookContext.Trigger"/>（移动角色）、<see cref="MoveContext.Target"/>（移动目标格）、<see cref="MoveContext.DP"/>。</param>
        public virtual void AfterCharacterMove(MoveContext ctx)
        {

        }

        /// <summary>
        /// 角色完成普通攻击后
        /// </summary>
        /// <param name="ctx">此刻有值：<see cref="HookContext.Trigger"/>（攻击角色）、<see cref="NormalAttackContext.NormalAttack"/>（攻击实例）、<see cref="NormalAttackContext.Targets"/>（目标列表）、<see cref="NormalAttackContext.DP"/>。</param>
        public virtual void AfterCharacterNormalAttack(NormalAttackContext ctx)
        {

        }

        /// <summary>
        /// 角色开始吟唱后
        /// </summary>
        /// <param name="ctx">此刻有值：<see cref="HookContext.Trigger"/>（施法者）、<see cref="SkillCastContext.Skill"/>、<see cref="SkillCastContext.Targets"/>（技能目标包，指向性）。</param>
        public virtual void AfterCharacterStartCasting(SkillCastContext ctx)
        {

        }

        /// <summary>
        /// 角色释放技能后
        /// </summary>
        /// <param name="ctx">此刻有值：<see cref="HookContext.Trigger"/>（施法者）、<see cref="SkillCastContext.Skill"/>、<see cref="SkillCastContext.Targets"/> / <see cref="SkillCastContext.Grids"/>。</param>
        public virtual void AfterCharacterCastSkill(SkillCastContext ctx)
        {

        }

        /// <summary>
        /// 角色使用物品后
        /// </summary>
        /// <param name="ctx">此刻有值：<see cref="HookContext.Trigger"/>（使用者）、<see cref="ItemUseContext.Item"/>（使用的物品）、<see cref="ItemUseContext.Skill"/>（物品附带技能）、<see cref="ItemUseContext.Targets"/>（目标列表）、<see cref="ItemUseContext.DP"/>。</param>
        public virtual void AfterCharacterUseItem(ItemUseContext ctx)
        {

        }

        /// <summary>
        /// 对敌人造成技能伤害 [ 强烈建议使用此方法造成伤害而不是自行调用 <see cref="IGamingQueue.DamageToEnemy"/> ]
        /// </summary>
        /// <param name="actor"></param>
        /// <param name="enemy"></param>
        /// <param name="damageType"></param>
        /// <param name="magicType"></param>
        /// <param name="expectedDamage"></param>
        /// <param name="options"></param>
        /// <returns></returns>
        public DamageRecord DamageToEnemy(Character actor, Character enemy, DamageType damageType, MagicType magicType, double expectedDamage, DamageCalculationOptions? options = null)
        {
            if (GamingQueue != null)
            {
                int changeCount = 0;
                DamageResult result = DamageResult.Normal;
                double damage = expectedDamage;
                options ??= new(actor);
                // 每次调用都是一次独立的伤害结算，重置共用快照，避免嵌套伤害（钩子内造成伤害）复用外层上下文
                options.Context = null;
                options.Skill = Skill;
                options.SourceItem = Skill?.Item ?? options.SourceItem;
                options.SourceEffect = this;
                if (options.ExpectedDamage == 0) options.ExpectedDamage = expectedDamage;
                if (options.NeedCalculate && damageType != DamageType.True)
                {
                    result = damageType == DamageType.Physical ? GamingQueue.CalculatePhysicalDamage(actor, enemy, false, expectedDamage, out damage, ref changeCount, ref options) : GamingQueue.CalculateMagicalDamage(actor, enemy, false, MagicType, expectedDamage, out damage, ref changeCount, ref options);
                }
                GamingQueue.DamageToEnemy(actor, enemy, damage, false, damageType, magicType, result, options);
                return options?.GetDamageRecord(damageType, result) ?? new();
            }
            return new();
        }

        /// <summary>
        /// 治疗一个目标 [ 强烈建议使用此方法而不是自行调用 <see cref="IGamingQueue.HealToTarget"/> ]
        /// </summary>
        /// <param name="actor"></param>
        /// <param name="target"></param>
        /// <param name="heal"></param>
        /// <param name="canRespawn"></param>
        /// <param name="triggerEffects"></param>
        public void HealToTarget(Character actor, Character target, double heal, bool canRespawn = false, bool triggerEffects = true)
        {
            if (GamingQueue is Model.Queue.GamingQueue queue)
            {
                queue.HealToTarget(actor, target, heal, canRespawn, triggerEffects, Skill, HealSourceKind.Unknown, this);
            }
            else
            {
                GamingQueue?.HealToTarget(actor, target, heal, canRespawn, triggerEffects, Skill);
            }
        }

        /// <summary>
        /// 对目标造成生命流失 [ 推荐使用此方法而不是自行扣除目标生命值 ]
        /// </summary>
        /// <param name="killer">击杀归属者（实际致死时用于死亡结算与击杀奖励）</param>
        /// <param name="target">目标</param>
        /// <param name="loss">期望流失的生命值</param>
        /// <param name="canKill">是否允许因此死亡；false 时生命值最低保留 1</param>
        /// <returns>实际流失的生命值</returns>
        public double LifeLossToTarget(Character killer, Character target, double loss, bool canKill = true)
        {
            if (GamingQueue is Model.Queue.GamingQueue queue)
            {
                return queue.LifeLossToTarget(killer, target, loss, canKill, Skill, this);
            }
            return GamingQueue?.LifeLossToTarget(killer, target, loss, canKill, Skill) ?? 0;
        }

        /// <summary>
        /// 打断施法 [ 尽可能的调用此方法而不是直接调用 <see cref="IGamingQueue.InterruptCasting(Character, Character)"/>，以防止中断性变更 ]
        /// </summary>
        /// <param name="caster"></param>
        /// <param name="interrupter"></param>
        public void InterruptCasting(Character caster, Character interrupter)
        {
            GamingQueue?.InterruptCasting(caster, interrupter);
        }

        /// <summary>
        /// 打断施法 [ 用于使敌人目标丢失 ] [ 尽可能的调用此方法而不是直接调用 <see cref="IGamingQueue.InterruptCasting(Character)"/>，以防止中断性变更 ]
        /// </summary>
        /// <param name="interrupter"></param>
        public void InterruptCasting(Character interrupter)
        {
            GamingQueue?.InterruptCasting(interrupter);
        }

        /// <summary>
        /// 查询奖励归属角色未来第 <paramref name="actionTurnOffset"/> 个行动回合的回合奖励<para/>
        /// 对外统一 offset：相对各自当前行动回合，最小为 1；召唤物折算到其 Master
        /// </summary>
        /// <param name="target">目标角色</param>
        /// <param name="actionTurnOffset">相对其当前行动回合的偏移，最小为 1</param>
        /// <returns>该行动回合的奖励；队列为空、未启用角色绑定或无奖励时返回空列表</returns>
        protected IReadOnlyList<Skill> QueryRoundReward(Character target, int actionTurnOffset)
        {
            return GamingQueue?.QueryRoundRewards(target, actionTurnOffset) ?? [];
        }

        /// <summary>
        /// 为奖励归属角色（召唤物折算到其 Master）追加一条未来行动回合的回合奖励
        /// </summary>
        /// <param name="owner">目标角色</param>
        /// <param name="actionTurnOffset">相对其当前行动回合的偏移，最小为 1</param>
        /// <param name="skill">奖励技能，不可为 null</param>
        /// <returns>是否追加成功</returns>
        protected bool AddRoundReward(Character owner, int actionTurnOffset, Skill skill)
        {
            ArgumentNullException.ThrowIfNull(skill);
            return GamingQueue?.AddRoundReward(owner, actionTurnOffset, skill) ?? false;
        }

        /// <summary>
        /// 移除奖励归属角色未来第 <paramref name="actionTurnOffset"/> 个行动回合中的一条奖励
        /// </summary>
        /// <param name="target">目标角色</param>
        /// <param name="actionTurnOffset">相对其当前行动回合的偏移，最小为 1</param>
        /// <param name="skill">奖励技能，不可为 null</param>
        /// <returns>是否移除成功</returns>
        protected bool RemoveRoundReward(Character target, int actionTurnOffset, Skill skill)
        {
            ArgumentNullException.ThrowIfNull(skill);
            return GamingQueue?.RemoveRoundReward(target, actionTurnOffset, skill, out _) ?? false;
        }

        /// <summary>
        /// 一次性移除奖励归属角色未来第 <paramref name="actionTurnOffset"/> 个行动回合的<b>全部</b>回合奖励
        /// </summary>
        /// <param name="target">目标角色</param>
        /// <param name="actionTurnOffset">相对其当前行动回合的偏移，最小为 1</param>
        /// <param name="removed">被移除的全部奖励</param>
        /// <returns>是否移除成功</returns>
        protected bool RemoveRoundRewards(Character target, int actionTurnOffset, out List<Skill> removed)
        {
            removed = [];
            if (GamingQueue is null)
            {
                return false;
            }
            return GamingQueue.RemoveRoundRewards(target, actionTurnOffset, out removed);
        }

        /// <summary>
        /// 夺取目标角色（召唤物折算到其 Master）未来第 <paramref name="fromOffset"/> 个行动回合的全部奖励<para/>
        /// 并入夺取者（召唤物折算到其 Master）未来第 <paramref name="toOffset"/> 个行动回合的奖励<para/>
        /// 目标键位多条奖励一次性全部夺取，并与夺取者目标键位的奖励合并
        /// </summary>
        /// <param name="target">被夺取者</param>
        /// <param name="fromOffset">被夺取者侧的偏移，最小为 1</param>
        /// <param name="thief">夺取者</param>
        /// <param name="toOffset">夺取者侧的偏移，最小为 1</param>
        /// <param name="stolen">全部被夺取的奖励</param>
        /// <returns>是否夺取成功</returns>
        protected bool StealRoundReward(Character target, int fromOffset, Character thief, int toOffset, out List<Skill> stolen)
        {
            stolen = [];
            if (GamingQueue is null)
            {
                return false;
            }
            return GamingQueue.StealRoundReward(target, fromOffset, thief, toOffset, out stolen);
        }

        /// <summary>
        /// 将此特效施加到目标角色身上<para/>
        /// 依次完成：挂载到 <see cref="Character.Effects"/> → 记录触发（若重写了钩子）→ 触发 <see cref="OnEffectGained"/><para/>
        /// 此方法不写入回合的 ApplyEffects 记录；战斗中需要记录时请另行调用 <see cref="RecordCharacterApplyEffects"/>
        /// </summary>
        /// <param name="target">被施加的目标角色</param>
        public void AddToCharacter(Character target)
        {
            if (target is null) return;
            if (GamingQueue is null && Skill?.GamingQueue is IGamingQueue gq) GamingQueue = gq;
            if (target.Effects.Add(this))
            {
                RecordEffectTriggeredIfOverridden(nameof(OnEffectGained), target);
                OnEffectGained(new HookContext(GamingQueue, target));
            }
        }

        /// <summary>
        /// 将此特效从目标角色身上移除<para/>
        /// 依次完成：从 <see cref="Character.Effects"/> 移除 → 记录触发（若重写了钩子）→ 触发 <see cref="OnEffectLost"/><para/>
        /// 若目标身上不存在此特效，则不做任何事
        /// </summary>
        /// <param name="target">被移除的目标角色</param>
        public void RemoveFromCharacter(Character target)
        {
            if (target is null) return;
            if (GamingQueue is null && Skill?.GamingQueue is IGamingQueue gq) GamingQueue = gq;
            if (target.Effects.Remove(this))
            {
                RecordEffectTriggeredIfOverridden(nameof(OnEffectLost), target);
                OnEffectLost(new HookContext(GamingQueue, target));
            }
        }

        /// <summary>
        /// 激活此效果执行器（触发 <see cref="OnSkillCasted"/>），使其立即作用到目标<para/>
        /// 注意：此方法不会触发完整技能施放流程（Casting / BeforeCasted / AfterCasted）
        /// </summary>
        /// <param name="caster">施放角色</param>
        /// <param name="targets">目标角色</param>
        /// <param name="grids">目标格子</param>
        /// <param name="others">随技能传递的动态参数</param>
        public void Activate(Character caster, IEnumerable<Character>? targets = null, IEnumerable<Grid>? grids = null, Dictionary<string, object>? others = null)
        {
            if (caster is null) return;
            if (GamingQueue is null && Skill?.GamingQueue is IGamingQueue gq) GamingQueue = gq;
            SkillCastContext ctx = new(GamingQueue, caster)
            {
                Skill = Skill,
                Targets = targets is null ? [] : [.. targets],
                Grids = grids is null ? [] : [.. grids],
                Others = others ?? [],
                Stage = SkillCastStage.OutsideActivate
            };
            if (GamingQueue is FunGame.Core.Model.Queue.GamingQueue queue) queue.FillSkillCastContext(ctx, caster, Skill);
            OnSkillCasted(ctx);
        }

        /// <summary>
        /// 将特效状态设置到角色上 [ 尽可能的调用此方法而不是自己实现 ]
        /// </summary>
        /// <param name="character"></param>
        /// <param name="states"></param>
        public void AddEffectStatesToCharacter(Character character, List<CharacterState> states)
        {
            if (character.CharacterEffectStates.TryGetValue(this, out List<CharacterState>? value) && value != null)
            {
                states.AddRange(value);
            }
            states = [.. states.Distinct()];
            character.CharacterEffectStates[this] = states;
            character.UpdateCharacterState();
        }

        /// <summary>
        /// 将特效控制效果设置到角色上 [ 尽可能的调用此方法而不是自己实现 ]
        /// <para>施加 EffectType 的同时也会施加 CharacterState，参见 <see cref="AddEffectStatesToCharacter"/></para>
        /// </summary>
        /// <param name="character"></param>
        /// <param name="types"></param>
        public void AddEffectTypeToCharacter(Character character, List<EffectType> types)
        {
            if (character.CharacterEffectTypes.TryGetValue(this, out List<EffectType>? value) && value != null)
            {
                types.AddRange(value);
            }
            types = [.. types.Distinct()];
            character.CharacterEffectTypes[this] = types;
            List<CharacterState> states = [];
            foreach (EffectType type in types)
            {
                states.Add(SkillSet.GetCharacterStateByEffectType(type));
            }
            AddEffectStatesToCharacter(character, states);
        }

        /// <summary>
        /// 将免疫状态设置到角色上 [ 尽可能的调用此方法而不是自己实现 ]
        /// </summary>
        /// <param name="character"></param>
        /// <param name="types"></param>
        public void AddImmuneTypesToCharacter(Character character, List<ImmuneType> types)
        {
            if (character.CharacterImmuneTypes.TryGetValue(this, out List<ImmuneType>? value) && value != null)
            {
                types.AddRange(value);
            }
            types = [.. types.Distinct()];
            character.CharacterImmuneTypes[this] = types;
            character.UpdateCharacterState();
        }

        /// <summary>
        /// 将特效状态从角色身上移除 [ 尽可能的调用此方法而不是自己实现 ]
        /// </summary>
        /// <param name="character"></param>
        public void RemoveEffectStatesFromCharacter(Character character)
        {
            character.CharacterEffectStates.Remove(this);
            character.UpdateCharacterState();
        }

        /// <summary>
        /// 将特效控制效果从角色身上移除 [ 尽可能的调用此方法而不是自己实现 ]
        /// </summary>
        /// <param name="character"></param>
        public void RemoveEffectTypesFromCharacter(Character character)
        {
            character.CharacterEffectTypes.Remove(this);
            character.UpdateCharacterState();
        }

        /// <summary>
        /// 将免疫状态从角色身上移除 [ 尽可能的调用此方法而不是自己实现 ]
        /// </summary>
        /// <param name="character"></param>
        public void RemoveImmuneTypesFromCharacter(Character character)
        {
            character.CharacterImmuneTypes.Remove(this);
            character.UpdateCharacterState();
        }

        /// <summary>
        /// 从角色身上消除特效类型 [ 如果重写了 <see cref="OnDispellingEffect"/>，则尽可能的调用此方法而不是自己实现 ]
        /// </summary>
        /// <param name="types"></param>
        /// <param name="isEnemy"></param>
        public void RemoveEffectTypesByDispel(List<EffectType> types, bool isEnemy)
        {
            EffectType[] loop = [.. types];
            foreach (EffectType type in loop)
            {
                bool isDebuff = SkillSet.GetIsDebuffByEffectType(type);
                if (isEnemy == isDebuff)
                {
                    // 简单判断，敌方不考虑 debuff，友方只考虑 debuff
                    continue;
                }
                DispelledType dispelledType = SkillSet.GetDispelledTypeByEffectType(type);
                bool canDispel = false;
                switch (dispelledType)
                {
                    case DispelledType.Weak:
                        if (CanWeakDispel) canDispel = true;
                        break;
                    case DispelledType.Strong:
                        if (CanStrongDispel) canDispel = true;
                        break;
                    default:
                        break;
                }
                if (canDispel)
                {
                    types.Remove(type);
                }
            }
        }

        /// <summary>
        /// 从角色身上消除状态类型 [ 如果重写了 <see cref="OnDispellingEffect"/>，则尽可能的调用此方法而不是自己实现 ]
        /// </summary>
        /// <param name="states"></param>
        public void RemoveEffectStatesByDispel(List<CharacterState> states)
        {
            CharacterState[] loop = [.. states];
            foreach (CharacterState state in loop)
            {
                DispelledType dispelledType = DispelledType.Weak;
                switch (state)
                {
                    case CharacterState.NotActionable:
                    case CharacterState.ActionRestricted:
                    case CharacterState.BattleRestricted:
                        dispelledType = DispelledType.Strong;
                        break;
                    case CharacterState.SkillRestricted:
                    case CharacterState.AttackRestricted:
                        break;
                    default:
                        break;
                }
                bool canDispel = false;
                switch (dispelledType)
                {
                    case DispelledType.Weak:
                        if (CanWeakDispel) canDispel = true;
                        break;
                    case DispelledType.Strong:
                        if (CanStrongDispel) canDispel = true;
                        break;
                    default:
                        break;
                }
                if (canDispel)
                {
                    states.Remove(state);
                }
            }
        }

        /// <summary>
        /// 驱散目标 [ 尽可能的调用此方法而不是自己实现 ]
        /// <para>此方法会触发 <see cref="OnDispellingEffect"/></para>
        /// </summary>
        /// <param name="dispeller"></param>
        /// <param name="target"></param>
        /// <param name="isEnemy"></param>
        public void Dispel(Character dispeller, Character target, bool isEnemy)
        {
            if (DispelType == DispelType.None)
            {
                return;
            }
            Effect[] effects = [.. target.Effects.Where(e => e.ShowInStatusBar).OrderByDescending(e => e.Priority)];
            foreach (Effect effect in effects)
            {
                DispelContext ctx = new(GamingQueue, dispeller, target)
                {
                    Effect = effect,
                    DispellerEffect = this,
                    IsEnemy = isEnemy,
                    SourceSkill = Skill,
                    SourceEffect = this
                };
                effect.RecordEffectTriggeredIfOverridden(nameof(OnEffectIsBeingDispelled), dispeller, target);
                if (!effect.OnEffectIsBeingDispelled(ctx).BlockDispel)
                {
                    RecordEffectTriggeredIfOverridden(nameof(OnDispellingEffect), dispeller, target);
                    OnDispellingEffect(ctx);
                }
            }
        }

        /// <summary>
        /// 免疫检定 [ 尽可能的调用此方法而不是自己实现 ]
        /// 先进行检定，再施加状态效果
        /// </summary>
        /// <param name="character"></param>
        /// <param name="target"></param>
        /// <param name="skill"></param>
        /// <param name="item"></param>
        /// <returns></returns>
        public bool CheckSkilledImmune(Character character, Character target, Skill skill, Item? item = null)
        {
            if (GamingQueue is null) return false;
            return GamingQueue.CheckSkilledImmune(character, target, skill, item);
        }

        /// <summary>
        /// 技能豁免检定 [ 尽可能的调用此方法而不是自己实现 ]
        /// 先进行检定，再施加状态效果
        /// </summary>
        /// <param name="character"></param>
        /// <param name="target"></param>
        /// <param name="effect"></param>
        /// <returns></returns>
        public bool CheckExemption(Character character, Character target, Effect effect)
        {
            if (GamingQueue is null) return false;
            return GamingQueue.CheckExemption(target, character, effect, true);
        }

        /// <summary>
        /// 修改角色的硬直时间 [ 尽可能的调用此方法而不是自己实现 ]
        /// </summary>
        /// <param name="character">角色</param>
        /// <param name="addValue">加值</param>
        /// <param name="isPercentage">是否是百分比</param>
        /// <param name="isCheckProtected">是否使用插队保护机制</param>
        public void ChangeCharacterHardnessTime(Character character, double addValue, bool isPercentage, bool isCheckProtected)
        {
            GamingQueue?.ChangeCharacterHardnessTime(character, addValue, isPercentage, isCheckProtected);
        }

        /// <summary>
        /// 设置角色为 AI 控制 [ 系统控制 ]
        /// </summary>
        /// <param name="cancel"></param>
        /// <param name="characters"></param>
        /// <returns></returns>
        public void SetCharactersToAIControl(bool cancel = false, params IEnumerable<Character> characters)
        {
            GamingQueue?.SetCharactersToAIControl(true, cancel, characters);
        }

        /// <summary>
        /// 检查角色是否在 AI 控制状态
        /// </summary>
        /// <param name="character"></param>
        /// <returns></returns>
        public bool IsCharacterInAIControlling(Character character)
        {
            return GamingQueue?.IsCharacterInAIControlling(character) ?? false;
        }

        /// <summary>
        /// 向角色发起询问反应事件 [ 尽可能的调用此方法而不是自己实现 ]
        /// </summary>
        /// <param name="character"></param>
        /// <param name="options"></param>
        /// <returns></returns>
        public InquiryResponse Inquiry(Character character, InquiryOptions options)
        {
            return GamingQueue?.Inquiry(character, options) ?? new(options);
        }

        /// <summary>
        /// 添加角色应用的特效类型到回合记录中
        /// </summary>
        /// <param name="character"></param>
        /// <param name="types"></param>
        public void RecordCharacterApplyEffects(Character character, params List<EffectType> types)
        {
            if (GamingQueue is null) return;
            GamingQueue.LastRound.AddApplyEffects(character, types);
            if (GamingQueue.CurrentAction is ActionRecord action)
            {
                action.AddApplyEffects(character, types);
            }
        }

        /// <summary>
        /// 记录特效触发：若当前特效类型重写了 <paramref name="hookName"/> 对应的钩子方法，则把所属技能追加到本回合记录中（<see cref="RoundRecord.Effects"/>，按技能去重）。
        /// 框架会在调用开发者重写的钩子前自动调用此方法，开发者无需手动记录。
        /// </summary>
        /// <param name="hookName">被触发的钩子方法名</param>
        /// <param name="owners">特效的潜在归属角色；key 优先取状态栏包含此特效的角色（<see cref="Character.Effects"/>，引用比较），其次取 <see cref="Skill.Character"/>（施法者/技能持有者），再次取第一个非空角色</param>
        public void RecordEffectTriggeredIfOverridden(string hookName, params Character?[] owners)
        {
            if (GamingQueue?.LastRound is not RoundRecord round) return;
            if (Skill is null || !EffectHookCache.IsOverridden(GetType(), hookName)) return;
            // 特效在谁的状态栏（Effects）中就归谁：框架遍历特效时均来自角色/队列的 Effects 集合
            Character? owner = owners.FirstOrDefault(c => c != null && c.Effects.Any(e => ReferenceEquals(e, this))) ?? Skill.Character ?? owners.FirstOrDefault(c => c != null);
            if (owner != null)
            {
                round.AddEffectTriggered(owner, Skill);
            }
        }

        /// <summary>
        /// 返回特效详情
        /// </summary>
        /// <returns></returns>
        public override string ToString()
        {
            StringBuilder builder = new();

            string isDurative = "";
            if (Durative)
            {
                isDurative = $"（剩余：{RemainDuration:0.##} {GameplayEquilibriumConstant.InGameTime}）";
            }
            else if (DurationTurn > 0)
            {
                isDurative = $"（剩余：{RemainDurationTurn} 回合）";
            }

            builder.Append($"【{Name} - 等级 {Level}】{Description}{isDurative}");

            string dispels = GetDispelDescription("，");
            if (dispels != "")
            {
                builder.Append($"（{dispels}）");
            }

            if (IsBeingTemporaryDispelled)
            {
                builder.Append("（已被临时驱散）");
            }

            return builder.ToString();
        }

        /// <summary>
        /// 复制一个特效
        /// </summary>
        /// <returns></returns>
        public Effect Copy(Skill skill, bool copyByCode = false)
        {
            Effect copy = Factory.OpenFactory.GetInstance(Id, Name, skill, Values);
            if (!copyByCode)
            {
                copy.Id = Id;
                copy.Name = Name;
                copy.Description = Description;
                copy.DispelDescription = DispelDescription;
                copy.EffectType = EffectType;
                copy.DispelType = DispelType;
                copy.DispelledType = DispelledType;
                copy.IsDebuff = IsDebuff;
                copy.IgnoreImmune = IgnoreImmune;
                copy.DurativeWithoutDuration = DurativeWithoutDuration;
                copy.MagicType = MagicType;
                copy.GamingQueue = GamingQueue;
            }
            copy.Durative = Durative;
            copy.Duration = Duration;
            copy.DurationTurn = DurationTurn;
            return copy;
        }

        /// <summary>
        /// 比较两个特效<para/>
        /// 注意特效允许同名实例叠加，必须使用引用比较
        /// </summary>
        /// <param name="other"></param>
        /// <returns></returns>
        public override bool Equals(IBaseEntity? other)
        {
            return ReferenceEquals(this, other);
        }

        /// <summary>
        /// 获取驱散描述
        /// </summary>
        /// <param name="separator"></param>
        /// <returns></returns>
        private string GetDispelDescription(string separator)
        {
            if (_dispelDescription.Trim() != "")
            {
                return _dispelDescription;
            }
            else if (DispelType != DispelType.None || DispelledType != DispelledType.Weak)
            {
                List<string> dispels = [];
                if (DispelType != DispelType.None)
                {
                    dispels.Add($"驱散性：{SkillSet.GetDispelType(DispelType)}");
                }
                if (DispelledType != DispelledType.Weak)
                {
                    dispels.Add($"被驱散性：{SkillSet.GetDispelledType(DispelledType)}");
                }
                return string.Join(separator, dispels);
            }
            return "";
        }

        /// <summary>
        /// 驱散描述
        /// </summary>
        private string _dispelDescription = "";

        /// <summary>
        /// 豁免性
        /// </summary>
        private PrimaryAttribute? _exemptionType = null;
    }
}
