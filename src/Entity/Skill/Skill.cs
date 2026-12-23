using System.Text;
using FunGame.Core.Api;
using FunGame.Core.Interface.Base;
using FunGame.Core.Interface.Entity;
using FunGame.Core.Library.Constant;
using FunGame.Core.Model.EffectContext;
using FunGame.Core.Model.Framework;

namespace FunGame.Core.Entity
{
    /// <summary>
    /// 与 <see cref="Character"/> 不同，构造技能时，建议继承此类再构造
    /// </summary>
    public class Skill : BaseEntity, ISkill, IActiveEnable
    {
        /// <summary>
        /// 唯一标识符
        /// </summary>
        public override Guid Guid { get; set; } = Guid.NewGuid();

        /// <summary>
        /// 关联的物品 Guid [ 用于表示与其关联的物品：<see cref="Item.Guid"/>，以便反序列化时找回 ]
        /// </summary>
        public Guid AssociatedItemGuid { get; set; } = Guid.Empty;

        /// <summary>
        /// 此技能所属的角色
        /// </summary>
        public Character? Character { get; set; } = null;

        /// <summary>
        /// 技能描述
        /// </summary>
        public virtual string Description { get; set; } = "";

        /// <summary>
        /// 技能的通用描述
        /// </summary>
        public virtual string GeneralDescription { get; set; } = "";

        /// <summary>
        /// 驱散性和被驱散性的描述
        /// </summary>
        public virtual string DispelDescription { get; set; } = "";

        /// <summary>
        /// 豁免性的描述
        /// </summary>
        public virtual string ExemptionDescription { get; set; } = "";

        /// <summary>
        /// 释放技能时的口号
        /// </summary>
        public virtual string Slogan { get; set; } = "";

        /// <summary>
        /// 技能等级，等于 0 时可以称之为尚未学习
        /// </summary>
        public int Level
        {
            get
            {
                int level = field + ExLevel;
                if (MaxLevel > 0)
                {
                    level = Math.Min(level, MaxLevel);
                }
                return Math.Max(0, level);
            }
            set
            {
                int max = SkillSet.GetSkillMaxLevel(SkillType, GameplayEquilibriumConstant);
                field = Math.Min(Math.Max(0, value), max);
                OnLevelUp();
            }
        }

        /// <summary>
        /// 额外等级
        /// </summary>
        public int ExLevel { get; set; } = 0;

        /// <summary>
        /// 自定义最大等级
        /// </summary>
        public int MaxLevel { get; set; } = 0;

        /// <summary>
        /// 技能类型 [ 此项为最高优先级 ]
        /// </summary>
        [InitRequired]
        public SkillType SkillType { get; set; } = SkillType.Passive;

        /// <summary>
        /// 技能来源，决定核心定位战斗天赋的等级加成是否作用于此技能
        /// <para>由装配入口统一盖戳（<see cref="AddSkillToCharacter"/> 等）</para>
        /// </summary>
        public SkillSource Source { get; set; } = SkillSource.None;

        /// <summary>
        /// 学习此技能所需的流派（职业技能池的前置条件），null 表示无要求
        /// </summary>
        public SubClass? RequiredSubClass { get; set; } = null;

        /// <summary>
        /// 学习此技能所需达标的属性类型，null 表示无要求
        /// </summary>
        public PrimaryAttribute? RequiredAttribute { get; set; } = null;

        /// <summary>
        /// 学习此技能所需达标的属性值，仅当 <see cref="RequiredAttribute"/> 不为 null 时生效
        /// </summary>
        public double RequiredAttributeValue { get; set; } = 0;

        /// <summary>
        /// 是否是主动技能 [ 此项为高优先级 ]
        /// </summary>
        public bool IsActive => SkillType != SkillType.Passive;

        /// <summary>
        /// 是否可用 [ 此项为高优先级 ]
        /// </summary>
        public bool Enable { get; set; } = true;

        /// <summary>
        /// 效果持续生效中 [ 此项为高优先级 ] [ 此项设置为true后不允许再次释放，防止重复释放 ]
        /// </summary>
        public bool IsInEffect { get; set; } = false;

        /// <summary>
        /// 是否是爆发技 [ 此项为高优先级 ]
        /// </summary>
        public bool IsSuperSkill => SkillType == SkillType.SuperSkill;

        /// <summary>
        /// 是否属于魔法 [ <see cref="IsActive"/> 必须为 true ]，反之为战技
        /// </summary>
        public bool IsMagic => SkillType == SkillType.Magic;

        /// <summary>
        /// 是否全图施法；魔法及全选敌友恒为 true，其余使用配置值
        /// </summary>
        public bool CastAnywhere
        {
            get => IsMagic || SelectAllEnemies || SelectAllTeammates || ConfiguredCastAnywhere;
            set => ConfiguredCastAnywhere = value;
        }

        internal bool ConfiguredCastAnywhere { get; set; }
        internal int ConfiguredCastRange { get; set; } = 3;
        internal bool ConfiguredIsNonDirectional { get; set; }

        /// <summary>
        /// 施法距离 [ 单位：格 ]
        /// </summary>
        [InitOptional]
        public int CastRange
        {
            get => Math.Max(1, CastAnywhere ? (GamingQueue?.Map != null ? GamingQueue.Map.Grids.Count : 999) : ConfiguredCastRange);
            set => ConfiguredCastRange = Math.Max(1, value);
        }

        /// <summary>
        /// 可选取自身
        /// </summary>
        public virtual bool CanSelectSelf { get; set; } = false;

        /// <summary>
        /// 可选取敌对角色
        /// </summary>
        public virtual bool CanSelectEnemy { get; set; } = true;

        /// <summary>
        /// 可选取友方角色
        /// </summary>
        public virtual bool CanSelectTeammate { get; set; } = false;

        /// <summary>
        /// 选取全部合法敌对角色，无视距离且优先于目标数量与范围
        /// </summary>
        public virtual bool SelectAllEnemies { get; set; } = false;

        /// <summary>
        /// 选取所有友方角色，无视距离且优先于目标数量与范围；自身资格由 <see cref="CanSelectSelf"/> 决定
        /// </summary>
        public virtual bool SelectAllTeammates { get; set; } = false;

        /// <summary>
        /// 可选取的作用目标数量
        /// </summary>
        public virtual int CanSelectTargetCount { get; set; } = 1;

        /// <summary>
        /// 可选取的作用范围 [ 单位：格 ]
        /// </summary>
        public virtual int CanSelectTargetRange { get; set; } = 0;

        /// <summary>
        /// 全选敌友时恒为 false，忽略范围中心与扩散配置。<para/>
        /// 如果为 true，表示非指向性技能，可以任意选取一个范围（<see cref="CanSelectTargetRange"/> = 0 时为单个格子）。<para/>
        /// 如果为 false，表示必须选取一个角色作为目标，当 <see cref="CanSelectTargetRange"/> > 0 时，技能作用范围将根据目标位置覆盖 <see cref="SkillRangeType"/> 形状的区域；= 0 时正常选取目标。
        /// </summary>
        public bool IsNonDirectional
        {
            get => !(SelectAllEnemies || SelectAllTeammates) && ConfiguredIsNonDirectional;
            set => ConfiguredIsNonDirectional = value;
        }

        /// <summary>
        /// 在非指向性技能选取目标格子时，包括有角色的格子，默认为 true。仅 <see cref="IsNonDirectional"/> = true 时有效。<para/>
        /// 当此项为 false 时，必须设置 <see cref="AllowSelectNoCharacterGrid"/> = true，否则实际施法时会被拒绝。
        /// </summary>
        public virtual bool SelectIncludeCharacterGrid { get; set; } = true;

        /// <summary>
        /// 是否可以选择没有被角色占据的空地，为 false 时会阻止施法。仅 <see cref="IsNonDirectional"/> = true 时有效。<para/>
        /// </summary>
        public virtual bool AllowSelectNoCharacterGrid { get; set; } = false;

        /// <summary>
        /// 是否可以选择已死亡的角色
        /// </summary>
        public virtual bool AllowSelectDead { get; set; } = false;

        /// <summary>
        /// 作用范围形状<para/>
        /// <see cref="SkillRangeType.Diamond"/> - 菱形。默认的曼哈顿距离正方形<para/>
        /// <see cref="SkillRangeType.Circle"/> - 圆形。基于欧几里得距离的圆形<para/>
        /// <see cref="SkillRangeType.Square"/> - 正方形<para/>
        /// <see cref="SkillRangeType.Line"/> - 施法者与目标之间的线段<para/>
        /// <see cref="SkillRangeType.LinePass"/> - 施法者与目标所在的直线，贯穿至地图边缘<para/>
        /// <see cref="SkillRangeType.Sector"/> - 扇形<para/>
        /// 注意，该属性不影响选取目标的范围。选取目标的范围由 <see cref="GameMap"/> 决定。
        /// </summary>
        public virtual SkillRangeType SkillRangeType { get; set; } = SkillRangeType.Diamond;

        /// <summary>
        /// 扇形的角度。仅 <see cref="SkillRangeType"/> 为 <see cref="SkillRangeType.Sector"/> 时有效，默认值为 90 度。
        /// </summary>
        public virtual double SectorAngle { get; set; } = 90;

        /// <summary>
        /// 选取角色的条件
        /// </summary>
        public List<Func<Character, bool>> SelectTargetPredicates { get; } = [];

        /// <summary>
        /// 实际魔法消耗 [ 魔法 ]
        /// </summary>
        public double RealMPCost => FreeCostMP ? 0 : Math.Max(0, MPCost * (1 - Calculation.PercentageCheck((Character?.INT ?? 0) * GameplayEquilibriumConstant.INTtoCastMPReduce)));

        /// <summary>
        /// 魔法消耗 [ 魔法 ]
        /// </summary>
        [InitOptional]
        public virtual double MPCost { get; set; } = 0;

        /// <summary>
        /// 无魔法消耗 [ 运行时 ]
        /// </summary>
        public bool FreeCostMP { get; set; } = false;

        /// <summary>
        /// 吟唱时间 [ 魔法 ]
        /// </summary>
        [InitOptional]
        public virtual double CastTime { get; set; } = 0;

        /// <summary>
        /// 实际吟唱时间 [ 魔法 ]
        /// </summary>
        public double RealCastTime => Math.Max(0, CastTime * (1 - Calculation.PercentageCheck(Character?.AccelerationCoefficient ?? 0)));

        /// <summary>
        /// 实际能量消耗 [ 战技 ]
        /// </summary>
        public double RealEPCost => FreeCostEP ? 0 : (CostAllEP ? Math.Max(MinCostEP, Character?.EP ?? MinCostEP) : (IsSuperSkill ? EPCost : Math.Max(0, EPCost * (1 - Calculation.PercentageCheck((Character?.INT ?? 0) * GameplayEquilibriumConstant.INTtoCastEPReduce)))));

        /// <summary>
        /// 能量消耗 [ 战技 ]
        /// </summary>
        [InitOptional]
        public virtual double EPCost { get; set; } = 0;

        /// <summary>
        /// 消耗所有能量 [ 战技 ]
        /// </summary>
        public virtual bool CostAllEP { get; set; } = false;

        /// <summary>
        /// 消耗所有能量的最小能量限制 [ 战技 ] 默认值：100
        /// </summary>
        public virtual double MinCostEP { get; set; } = 100;

        /// <summary>
        /// 无能量消耗 [ 运行时 ]
        /// </summary>
        public bool FreeCostEP { get; set; } = false;

        /// <summary>
        /// 上一次释放此技能消耗的魔法 [ 魔法 ]
        /// </summary>
        public double LastCostMP { get; set; } = 0;

        /// <summary>
        /// 上一次释放此技能消耗的能量 [ 战技 ]
        /// </summary>
        public double LastCostEP { get; set; } = 0;

        /// <summary>
        /// 实际冷却时间
        /// </summary>
        public double RealCD => InstantReset ? 0 : Math.Max(0, CD * (1 - (Character?.CDR ?? 0)));

        /// <summary>
        /// 冷却时间
        /// </summary>
        [InitRequired]
        public virtual double CD { get; set; } = 0;

        /// <summary>
        /// 剩余冷却时间 [ 和 <see cref="Enable"/> 属性配合使用 ]
        /// </summary>
        public double CurrentCD
        {
            get
            {
                return Math.Max(0, field);
            }
            set
            {
                field = Math.Max(0, value);
            }
        }

        /// <summary>
        /// 无 CD [ 运行时 ]
        /// </summary>
        public bool InstantReset { get; set; } = false;

        /// <summary>
        /// 硬直时间
        /// </summary>
        [InitRequired]
        public virtual double HardnessTime { get; set; } = 0;

        /// <summary>
        /// 额外硬直时间 [ 技能和物品相关 ]
        /// </summary>
        public double ExHardnessTime { get; set; } = 0;

        /// <summary>
        /// 额外硬直时间% [ 技能和物品相关 ]
        /// </summary>
        public double ExHardnessTime2 { get; set; } = 0;

        /// <summary>
        /// 实际硬直时间
        /// </summary>
        public double RealHardnessTime => Math.Max(0, (HardnessTime + ExHardnessTime) * (1 + ExHardnessTime2) * (1 - Calculation.PercentageCheck(Character?.ActionCoefficient ?? 0)));

        /// <summary>
        /// 魔法瓶颈 [ 智力相关 ]
        /// </summary>
        public virtual double MagicBottleneck
        {
            get
            {
                return Math.Max(0, field);
            }
            set
            {
                field = Math.Max(0, value);
            }
        }

        /// <summary>
        /// 魔法效能% [ 智力相关 ] 该值决定魔法的实际施展效果（乘算），低于 1 时会使效果低于预期，最多增长至 2 倍
        /// <para/>计算方法：以魔法瓶颈为100%，智力每低于瓶颈的 1%，效能就减少 1%，反之提升
        /// </summary>
        public double MagicEfficacy
        {
            get
            {
                if (MagicBottleneck == 0 || Character is null) return 1.0;
                double percentageDiff = (Character.INT - MagicBottleneck) / MagicBottleneck;
                return Math.Clamp(1.0 + percentageDiff, 0.01, 2.0);
            }
        }

        /// <summary>
        /// 效果列表
        /// </summary>
        public HashSet<Effect> Effects { get; } = [];

        /// <summary>
        /// 用于动态扩展技能的参数
        /// </summary>
        public Dictionary<string, object> Values { get; } = [];

        /// <summary>
        /// 游戏中的行动顺序表实例，在技能效果被触发时，此实例会获得赋值，使用时需要判断其是否存在
        /// </summary>
        public IGamingQueue? GamingQueue { get; set; } = null;

        /// <summary>
        /// 随机数生成器
        /// </summary>
        public Random Random => GamingQueue?.Random ?? Random.Shared;

        /// <summary>
        /// 技能是否属于某个物品
        /// </summary>
        public Item? Item { get; set; } = null;

        /// <summary>
        /// 设置该属性可以由框架自动进行豁免检定
        /// </summary>
        public virtual Effect? EffectForExemptionCheck { get; set; } = null;

        /// <summary>
        /// 继承此类实现时，调用基类的构造函数
        /// </summary>
        /// <param name="type"></param>
        /// <param name="character"></param>
        protected Skill(SkillType type, Character? character = null)
        {
            SkillType = type;
            Character = character;
            if (SkillType == SkillType.SuperSkill)
            {
                EPCost = 100;
            }
        }

        /// <summary>
        /// 用于构造 JSON
        /// </summary>
        internal Skill() { }

        /// <summary>
        /// 设置一些属性给从工厂构造出来的 <paramref name="newbyFactory"/> 对象
        /// </summary>
        /// <param name="newbyFactory"></param>
        public void SetPropertyToItemModuleNew(Skill newbyFactory)
        {
            newbyFactory.GamingQueue = GamingQueue;
            newbyFactory.Enable = Enable;
            newbyFactory.IsInEffect = IsInEffect;
            newbyFactory.CurrentCD = CurrentCD;
        }

        /// <summary>
        /// 触发技能升级
        /// </summary>
        public void OnLevelUp()
        {
            if (!IsActive && Level > 0)
            {
                HookContext ctx = new(GamingQueue, Character);
                foreach (Effect e in AddPassiveEffectToCharacter())
                {
                    e.GamingQueue = GamingQueue;
                    if (Character != null && !Character.Effects.Contains(e))
                    {
                        Character.Effects.Add(e);
                        e.RecordEffectTriggeredIfOverridden(nameof(Effect.OnEffectGained), Character);
                        e.OnEffectGained(ctx);
                    }
                }
            }
            if (Level > 0 && Character != null)
            {
                Effect[] effects = [.. Character.Effects.Where(e => e.IsInEffect).OrderByDescending(e => e.Priority)];
                LevelUpContext ctx = new(Character, Level);
                foreach (Effect e in effects)
                {
                    e.GamingQueue = GamingQueue;
                    e.RecordEffectTriggeredIfOverridden(nameof(Effect.OnSkillLevelUp), Character);
                    e.OnSkillLevelUp(ctx);
                }
            }
        }

        /// <summary>
        /// 当获得技能时
        /// </summary>
        /// <param name="queue"></param>
        public void OnSkillGained(IGamingQueue queue)
        {
            GamingQueue = queue;
            OnLevelUp();
        }

        /// <summary>
        /// 在技能持有者的回合开始前
        /// </summary>
        /// <param name="character"></param>
        /// <param name="enemys"></param>
        /// <param name="teammates"></param>
        /// <param name="skills"></param>
        /// <param name="items"></param>
        public virtual void OnTurnStart(Character character, List<Character> enemys, List<Character> teammates, List<Skill> skills, List<Item> items)
        {

        }

        /// <summary>
        /// 在选取目标前向角色（玩家）发起询问
        /// </summary>
        /// <param name="character"></param>
        /// <param name="dp"></param>
        /// <returns></returns>
        public virtual InquiryOptions? InquiryBeforeTargetSelection(Character character, DecisionPoints dp)
        {
            return null;
        }

        /// <summary>
        /// 处理在选取目标前发起的询问的结果
        /// </summary>
        /// <param name="character"></param>
        /// <param name="dp"></param>
        /// <param name="options"></param>
        /// <param name="response"></param>
        public virtual void ResolveInquiryBeforeTargetSelection(Character character, DecisionPoints dp, InquiryOptions options, InquiryResponse response)
        {

        }

        /// <summary>
        /// 获取可选择的目标列表
        /// </summary>
        /// <param name="caster"></param>
        /// <param name="allEnemys"></param>
        /// <param name="allTeammates"></param>
        /// <param name="enemys"></param>
        /// <param name="teammates"></param>
        /// <returns></returns>
        public virtual List<Character> GetSelectableTargets(Character caster, List<Character> allEnemys, List<Character> allTeammates, List<Character> enemys, List<Character> teammates)
        {
            List<Character> selectable = [];

            if (CanSelectSelf)
            {
                selectable.Add(caster);
            }

            ImmuneType checkType = ImmuneType.Skilled | ImmuneType.All;
            if (IsMagic)
            {
                checkType |= ImmuneType.Magical;
            }

            if (CanSelectEnemy)
            {
                foreach (Character character in enemys)
                {
                    IEnumerable<Effect> effects = Effects.Where(e => e.IsInEffect).OrderByDescending(e => e.Priority);
                    if ((character.ImmuneType & checkType) == ImmuneType.None ||
                        effects.Any(e => e.IgnoreImmune == ImmuneType.All || e.IgnoreImmune == ImmuneType.Skilled || (IsMagic && e.IgnoreImmune == ImmuneType.Magical)))
                    {
                        selectable.Add(character);
                    }
                }

                if (AllowSelectDead)
                {
                    selectable.AddRange(allEnemys.Where(c => c.HP == 0));
                }
            }

            if (CanSelectTeammate)
            {
                foreach (Character character in teammates)
                {
                    selectable.Add(character);
                }

                if (AllowSelectDead)
                {
                    selectable.AddRange(allTeammates.Where(c => c.HP == 0));
                }
            }

            // 其他条件
            selectable = [.. selectable.Where(c => SelectTargetPredicates.All(f => f(c)))];

            if (SelectAllEnemies || SelectAllTeammates)
                selectable = [.. selectable.Where(c => c == caster ? SelectAllTeammates && CanSelectSelf :
                    SelectAllEnemies && allEnemys.Contains(c) || SelectAllTeammates && allTeammates.Contains(c))];
            return [.. selectable.Distinct()];
        }

        /// <summary>
        /// 实际可选取的目标数量
        /// </summary>
        public int RealCanSelectTargetCount(List<Character> enemys, List<Character> teammates)
        {
            if (!SelectAllEnemies && !SelectAllTeammates) return CanSelectTargetCount;
            return (SelectAllEnemies && CanSelectEnemy ? enemys.Distinct().Count() : 0)
                + (SelectAllTeammates && CanSelectTeammate ? teammates.Where(c => c != Character).Distinct().Count() : 0)
                + (SelectAllTeammates && CanSelectSelf ? 1 : 0);
        }

        /// <summary>
        /// 选取技能目标
        /// </summary>
        /// <param name="caster"></param>
        /// <param name="allEnemys"></param>
        /// <param name="allTeammates"></param>
        /// <param name="enemys"></param>
        /// <param name="teammates"></param>
        /// <returns></returns>
        public virtual List<Character> SelectTargets(Character caster, List<Character> allEnemys, List<Character> allTeammates, List<Character> enemys, List<Character> teammates)
        {
            List<Character> tobeSelected = GetSelectableTargets(caster, allEnemys, allTeammates, enemys, teammates);

            List<Character> targets = [];

            if (SelectAllTeammates || SelectAllEnemies)
            {
                targets.AddRange(tobeSelected);
            }
            else if (tobeSelected.Count <= CanSelectTargetCount)
            {
                targets.AddRange(tobeSelected);
            }
            else
            {
                targets.AddRange(tobeSelected.OrderBy(x => Random.Next()).Take(CanSelectTargetCount));
            }

            return [.. targets.Distinct()];
        }

        /// <summary>
        /// 默认行为：非全选的指向性技能中，当 <see cref="CanSelectTargetRange"/> > 0 时，会额外选取一些被扩散的目标
        /// </summary>
        /// <param name="caster"></param>
        /// <param name="allEnemys"></param>
        /// <param name="allTeammates"></param>
        /// <param name="selected"></param>
        /// <param name="union"></param>
        /// <returns></returns>
        public virtual List<Character> SelectTargetsByCanSelectTargetRange(Character caster, List<Character> allEnemys, List<Character> allTeammates, IEnumerable<Character> selected, bool union = true)
        {
            List<Grid> grids = [];

            if (SelectAllEnemies || SelectAllTeammates || IsNonDirectional || CanSelectTargetRange < 0 || GamingQueue?.Map is not GameMap map)
            {
                return [.. selected];
            }

            foreach (Character selectedCharacter in selected)
            {
                Grid? centerGrid = map.GetCharacterCurrentGrid(selectedCharacter);
                if (centerGrid is null || centerGrid == Grid.Empty)
                    continue;

                // 使用曼哈顿距离获取以主要目标为中心、范围内的所有格子（包括中心格子本身）
                grids.AddRange(map.GetGridsByRange(centerGrid, CanSelectTargetRange, true));
            }

            return SelectTargetsByRange(caster, allEnemys, allTeammates, selected, grids, union);
        }

        /// <summary>
        /// 选取范围内的目标
        /// </summary>
        /// <param name="caster"></param>
        /// <param name="allEnemys"></param>
        /// <param name="allTeammates"></param>
        /// <param name="selected"></param>
        /// <param name="range"></param>
        /// <param name="union"></param>
        /// <returns></returns>
        public virtual List<Character> SelectTargetsByRange(Character caster, List<Character> allEnemys, List<Character> allTeammates, IEnumerable<Character> selected, IEnumerable<Grid> range, bool union = true)
        {
            List<Character> targets = [];

            foreach (Character character in range.SelectMany(g => g.Characters))
            {
                if (CanSelectSelf && character == caster)
                {
                    targets.Add(caster);
                }

                ImmuneType checkType = ImmuneType.Skilled | ImmuneType.All;
                if (IsMagic)
                {
                    checkType |= ImmuneType.Magical;
                }

                if (allEnemys.Contains(character))
                {
                    IEnumerable<Effect> effects = Effects.Where(e => e.IsInEffect).OrderByDescending(e => e.Priority);
                    if (CanSelectEnemy && ((AllowSelectDead && character.HP == 0) || (!AllowSelectDead && character.HP > 0)) &&
                        ((character.ImmuneType & checkType) == ImmuneType.None || effects.Any(e => e.IgnoreImmune == ImmuneType.All || e.IgnoreImmune == ImmuneType.Skilled || (IsMagic && e.IgnoreImmune == ImmuneType.Magical))))
                    {
                        targets.Add(character);
                    }
                }

                if (CanSelectTeammate && allTeammates.Contains(character) && ((AllowSelectDead && character.HP == 0) || (!AllowSelectDead && character.HP > 0)))
                {
                    targets.Add(character);
                }
            }

            // 如果和已经选择的列表合并
            if (union)
            {
                return [.. targets.Where(c => SelectTargetPredicates.All(f => f(c))).Union(selected).Distinct()];
            }

            return [.. targets.Where(c => SelectTargetPredicates.All(f => f(c))).Distinct()];
        }

        /// <summary>查询假设移动后的范围目标；施法者按假设位置参与范围判定。</summary>
        /// <param name="caster">施法者。</param>
        /// <param name="origin">假设位置。</param>
        /// <param name="allEnemys">全部敌方。</param>
        /// <param name="allTeammates">全部友方。</param>
        /// <param name="range">影响格。</param>
        /// <returns>实际作用目标。</returns>
        public virtual List<Character> SelectTargetsByRangeFrom(Character caster, Grid origin, List<Character> allEnemys, List<Character> allTeammates, IEnumerable<Grid> range)
        {
            List<Grid> grids = [.. range];
            List<Character> targets = SelectTargetsByRange(caster, allEnemys, allTeammates, [], grids);
            if (GamingQueue?.Map?.GetCharacterCurrentGrid(caster)?.Id == origin.Id) return targets;
            targets.RemoveAll(c => ReferenceEquals(c, caster));
            if (CanSelectSelf && grids.Contains(origin) && SelectTargetPredicates.All(f => f(caster))) targets.Add(caster);
            return targets;
        }

        /// <summary>
        /// 选取非指向性目标
        /// </summary>
        /// <param name="caster"></param>
        /// <param name="targetGrid"></param>
        /// <param name="includeCharacter"></param>
        /// <returns></returns>
        public virtual List<Grid> SelectNonDirectionalTargets(Character caster, Grid targetGrid, bool includeCharacter = false)
        {
            Grid origin = GamingQueue?.Map?.GetCharacterCurrentGrid(caster) ?? Grid.Empty;
            return SelectNonDirectionalTargetsFrom(caster, origin, targetGrid, includeCharacter);
        }

        /// <summary>从假设施法位置计算范围，不移动角色。</summary>
        /// <param name="caster">施法者。</param>
        /// <param name="origin">假设施法起点。</param>
        /// <param name="targetGrid">中心或方向参考格。</param>
        /// <param name="includeCharacter">是否包含有角色的格子。</param>
        /// <returns>影响格集合。</returns>
        public virtual List<Grid> SelectNonDirectionalTargetsFrom(Character caster, Grid origin, Grid targetGrid, bool includeCharacter = false)
        {
            int range = CanSelectTargetRange;
            List<Grid> targets = [];

            if (GamingQueue?.Map is null || targetGrid == Grid.Empty || range < 0)
            {
                return targets;
            }

            GameMap map = GamingQueue.Map;
            Grid currentGrid = origin;

            // 范围等于 0 时只返回中心格子
            if (range == 0)
            {
                targets.Add(targetGrid);
                return targets;
            }

            List<Grid> rangeGrids = SkillRangeType switch
            {
                SkillRangeType.Diamond => map.GetGridsByRange(targetGrid, range, includeCharacter),
                SkillRangeType.Circle => map.GetGridsByCircleRange(targetGrid, range, includeCharacter),
                SkillRangeType.Square => map.GetGridsBySquareRange(targetGrid, range, includeCharacter),
                SkillRangeType.Line => map.GetGridsOnThickLine(currentGrid, targetGrid, range, false, includeCharacter),
                SkillRangeType.LinePass => map.GetGridsOnThickLine(currentGrid, targetGrid, range, true, includeCharacter),
                SkillRangeType.Sector => map.GetGridsInSector(currentGrid, targetGrid, range, SectorAngle, includeCharacter),
                _ => map.GetGridsByRange(targetGrid, range, includeCharacter)
            };

            targets.AddRange(rangeGrids);

            return [.. targets.Distinct()];
        }

        /// <summary>
        /// 技能开始吟唱时 [ 吟唱魔法、释放战技和爆发技、预释放爆发技均可触发 ]
        /// </summary>
        /// <param name="queue"></param>
        /// <param name="caster"></param>
        /// <param name="targets"></param>
        /// <param name="grids"></param>
        public void OnSkillCasting(IGamingQueue queue, Character caster, List<Character> targets, List<Grid> grids)
        {
            GamingQueue = queue;
            SkillCastContext ctx = new(queue, caster) { Skill = this, Targets = targets, Grids = grids, Stage = SkillCastStage.Casting };
            if (queue is FunGame.Core.Model.Queue.GamingQueue castingQueue) castingQueue.FillSkillCastContext(ctx, caster, this);
            foreach (Effect e in Effects.OrderByDescending(e => e.Priority))
            {
                e.GamingQueue = GamingQueue;
                e.RecordEffectTriggeredIfOverridden(nameof(Effect.OnSkillCasting), caster);
                e.OnSkillCasting(ctx);
            }
        }

        /// <summary>
        /// 技能效果触发前
        /// </summary>
        public void BeforeSkillCasted(Character caster, List<Character> targets, List<Grid> grids)
        {
            LastCostMP = RealMPCost;
            LastCostEP = RealEPCost;
            SkillCastContext ctx = new(GamingQueue, caster) { Skill = this, Targets = targets, Grids = grids, MPCost = LastCostMP, EPCost = LastCostEP, Stage = SkillCastStage.BeforeCasted };
            if (GamingQueue is FunGame.Core.Model.Queue.GamingQueue castQueue) castQueue.FillSkillCastContext(ctx, caster, this);
            foreach (Effect e in Effects.OrderByDescending(e => e.Priority))
            {
                e.GamingQueue = GamingQueue;
                e.RecordEffectTriggeredIfOverridden(nameof(Effect.BeforeSkillCasted), caster);
                e.BeforeSkillCasted(ctx);
            }
        }

        /// <summary>
        /// 触发技能效果 [ 局内版 ]
        /// </summary>
        /// <param name="queue"></param>
        /// <param name="caster"></param>
        /// <param name="targets"></param>
        /// <param name="grids"></param>
        public void OnSkillCasted(IGamingQueue queue, Character caster, List<Character> targets, List<Grid> grids)
        {
            GamingQueue = queue;
            if (EffectForExemptionCheck != null)
            {
                Character[] exemptionTargets = [.. targets];
                foreach (Character target in exemptionTargets)
                {
                    if (!GamingQueue.CheckExemption(target, caster, EffectForExemptionCheck, true))
                    {
                        targets.Remove(target);
                    }
                }
            }
            // 同一流程共用一份上下文：状态栏钩子与技能特效组钩子观察到同一份、且随目标筛选持续更新的快照
            SkillCastContext ctx = new(queue, caster) { Skill = this, Targets = targets, Grids = grids, Others = Values, Stage = SkillCastStage.OnCasted };
            if (queue is FunGame.Core.Model.Queue.GamingQueue castQueue) castQueue.FillSkillCastContext(ctx, caster, this);
            Character[] characters = [caster, .. targets];
            foreach (Character target in characters)
            {
                Effect[] effects = [.. target.Effects.Where(e => e.IsInEffect).OrderByDescending(e => e.Priority)];
                foreach (Effect e in effects)
                {
                    e.GamingQueue = GamingQueue;
                    e.RecordEffectTriggeredIfOverridden(nameof(Effect.BeforeSkillCastedOnStatus), target);
                    if (e.BeforeSkillCastedOnStatus(ctx).RemoveFromTargets)
                    {
                        targets.Remove(target);
                    }
                }
            }
            foreach (Effect e in Effects.OrderByDescending(e => e.Priority))
            {
                e.GamingQueue = GamingQueue;
                e.RecordEffectTriggeredIfOverridden(nameof(Effect.OnSkillCasted), caster);
                e.OnSkillCasted(ctx);
            }
        }

        /// <summary>
        /// 技能效果触发后
        /// </summary>
        public void AfterSkillCasted(Character caster, List<Character> targets, List<Grid> grids)
        {
            SkillCastContext ctx = new(GamingQueue, caster) { Skill = this, Targets = targets, Grids = grids, Stage = SkillCastStage.AfterCasted };
            if (GamingQueue is FunGame.Core.Model.Queue.GamingQueue castQueue) castQueue.FillSkillCastContext(ctx, caster, this);
            foreach (Effect e in Effects.OrderByDescending(e => e.Priority))
            {
                e.GamingQueue = GamingQueue;
                e.RecordEffectTriggeredIfOverridden(nameof(Effect.AfterSkillCasted), caster);
                e.AfterSkillCasted(ctx);
            }
        }

        /// <summary>
        /// 对目标触发技能效果
        /// </summary>
        /// <param name="user"></param>
        /// <param name="targets"></param>
        public void OnSkillCasted(User user, List<Character> targets)
        {
            SkillCastContext ctx = new(null, null) { Skill = this, User = user, Targets = targets, Others = Values, Stage = SkillCastStage.OutsideActivate };
            foreach (Effect e in Effects.OrderByDescending(e => e.Priority))
            {
                e.OnSkillCastedOutside(ctx);
            }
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
        /// 被动技能需要重写此方法，返回被动特效给角色 [ 此方法会在技能学习时触发 ]
        /// </summary>
        /// <returns></returns>
        public virtual IEnumerable<Effect> AddPassiveEffectToCharacter()
        {
            return [];
        }

        /// <summary>
        /// 将技能添加到角色身上，如果是被动，则添加被动特效
        /// </summary>
        /// <param name="character">角色</param>
        /// <returns></returns>
        public void AddSkillToCharacter(Character character)
        {
            if (Level > 0)
            {
                Character = character;
                // 来源兜底：调用方未标注时，装备的主动技能按类型判定（其余类型无法区分，保持 None）
                if (Source == SkillSource.None && SkillType == SkillType.Item)
                {
                    Source = SkillSource.Item;
                }
                HookContext ctx = new(GamingQueue, Character);
                foreach (Effect e in AddPassiveEffectToCharacter())
                {
                    e.GamingQueue = GamingQueue;
                    Character.Effects.Add(e);
                    e.RecordEffectTriggeredIfOverridden(nameof(Effect.OnEffectGained), Character);
                    e.OnEffectGained(ctx);
                }
                // 如果是纯被动技能，则不会添加到角色技能组中
                if (IsActive)
                {
                    Character.Skills.Add(this);
                }
            }
        }

        /// <summary>
        /// 从角色身上移除技能
        /// </summary>
        /// <param name="character">角色</param>
        /// <returns></returns>
        public void RemoveSkillFromCharacter(Character character)
        {
            List<Effect> effects = [.. character.Effects.Where(e => e.Skill == this).OrderByDescending(e => e.Priority)];
            HookContext ctx = new(GamingQueue, character);
            foreach (Effect e in effects)
            {
                character.Effects.Remove(e);
                if (e.IsInEffect)
                {
                    e.GamingQueue = GamingQueue;
                    e.RecordEffectTriggeredIfOverridden(nameof(Effect.OnEffectLost), character);
                    e.OnEffectLost(ctx);
                }
            }
            character.Skills.Remove(this);
            if (character == Character)
            {
                Character = null;
            }
        }

        /// <summary>
        /// 在复活时，因为复活是重新构建角色，如果需要继承死亡角色的技能数据，可以重写此方法并设置相关属性
        /// </summary>
        /// <param name="newSkill"></param>
        /// <returns></returns>
        public virtual void OnCharacterRespawn(Skill newSkill)
        {

        }

        /// <summary>
        /// 返回技能的详细说明
        /// </summary>
        /// <param name="showOriginal"></param>
        /// <param name="showCD"></param>
        /// <param name="showHardness"></param>
        /// <returns></returns>
        public string GetInfo(bool showOriginal = false, bool showCD = true, bool showHardness = true)
        {
            StringBuilder builder = new();

            string type = IsSuperSkill ? "【爆发技】" : (IsMagic ? "【魔法】" : (IsActive ? "【主动】" : "【被动】"));
            string level = Level > 0 ? " - 等级 " + Level : " - 尚未学习";
            builder.AppendLine(type + Name + level);
            builder.AppendLine("技能描述：" + (Level == 0 && GeneralDescription.Trim() != "" ? GeneralDescription : Description));
            if (CurrentCD > 0)
            {
                builder.AppendLine($"正在冷却：剩余 {CurrentCD:0.##} {GameplayEquilibriumConstant.InGameTime}");
            }
            if (!Enable)
            {
                builder.AppendLine("技能当前不可用");
            }
            if (IsInEffect)
            {
                builder.AppendLine("效果结束前不可用");
            }
            if (DispelDescription != "")
            {
                builder.AppendLine($"{DispelDescription}");
            }
            if (ExemptionDescription != "")
            {
                builder.AppendLine($"{ExemptionDescription}");
            }
            if (GamingQueue?.Map != null && SkillType != SkillType.Passive)
            {
                builder.AppendLine($"施法距离：{(CastAnywhere ? "全图" : CastRange)}");
            }
            if (IsActive && (Item?.IsInGameItem ?? true))
            {
                if (SkillType == SkillType.Item)
                {
                    if (RealMPCost > 0)
                    {
                        builder.AppendLine($"魔法消耗：{RealMPCost:0.##}{(showOriginal && RealMPCost != MPCost ? $"（原始值：{MPCost:0.##}）" : "")}");
                    }
                    if (RealEPCost > 0)
                    {
                        builder.AppendLine($"能量消耗：{RealEPCost:0.##}{(showOriginal && RealEPCost != EPCost ? $"（原始值：{EPCost:0.##}）" : "")}");
                    }
                }
                else
                {
                    if (IsSuperSkill)
                    {
                        builder.AppendLine($"能量消耗：{RealEPCost:0.##}{(showOriginal && RealEPCost != EPCost ? $"（原始值：{EPCost:0.##}）" : "")}");
                    }
                    else
                    {
                        if (IsMagic)
                        {
                            if (MagicBottleneck > 0) builder.AppendLine($"魔法瓶颈：{MagicBottleneck:0.##}{(Character != null ? $"（{MagicEfficacy * 100:0.##}%）" : "")}");
                            builder.AppendLine($"魔法消耗：{RealMPCost:0.##}{(showOriginal && RealMPCost != MPCost ? $"（原始值：{MPCost:0.##}）" : "")}");
                            builder.AppendLine($"吟唱时间：{RealCastTime:0.##}{(showOriginal && RealCastTime != CastTime ? $"（原始值：{CastTime:0.##}）" : "")}");
                        }
                        else
                        {
                            builder.AppendLine($"能量消耗：{RealEPCost:0.##}{(showOriginal && RealEPCost != EPCost ? $"（原始值：{EPCost:0.##}）" : "")}");
                        }
                    }
                }
                if (showCD && CD > 0)
                {
                    builder.AppendLine($"冷却时间：{RealCD:0.##}{(showOriginal && RealCD != CD ? $"（原始值：{CD:0.##}）" : "")}");
                }
                if (showHardness && HardnessTime > 0)
                {
                    builder.AppendLine($"硬直时间：{RealHardnessTime:0.##}{(showOriginal && RealHardnessTime != HardnessTime ? $"（原始值：{HardnessTime:0.##}）" : "")}");
                }
            }

            return builder.ToString();
        }

        /// <summary>
        /// 返回技能的详细说明
        /// </summary>
        /// <returns></returns>
        public override string ToString() => GetInfo(true);

        /// <summary>
        /// 返回技能的详细说明，有选项
        /// </summary>
        /// <param name="showOriginal"></param>
        /// <param name="showCD"></param>
        /// <param name="showHardness"></param>
        /// <returns></returns>
        public string ToString(bool showOriginal, bool showCD, bool showHardness)
        {
            return GetInfo(showOriginal, showCD, showHardness);
        }

        /// <summary>
        /// 判断两个技能是否相同 检查Guid
        /// </summary>
        /// <param name="other"></param>
        /// <returns></returns>
        public override bool Equals(IBaseEntity? other)
        {
            return other is Skill s && s.Guid == Guid;
        }

        /// <summary>
        /// 与 <see cref="Equals(IBaseEntity?)"/> 保持一致（字典默认比较器使用 <see cref="object.Equals(object?)"/>）
        /// </summary>
        public override bool Equals(object? obj)
        {
            return obj is IBaseEntity other && Equals(other);
        }

        /// <summary>
        /// 获取技能的哈希值（与 <see cref="Equals(IBaseEntity?)"/> 保持一致，基于 Guid）
        /// </summary>
        /// <returns></returns>
        public override int GetHashCode()
        {
            return Guid.GetHashCode();
        }

        /// <summary>
        /// 复制一个技能
        /// </summary>
        /// <returns></returns>
        public Skill Copy(bool copyProperty = true, IEnumerable<Skill>? skillsDefined = null)
        {
            Dictionary<string, object> args = new()
            {
                { "values", Values }
            };
            Skill? skillDefined = null;
            if (skillsDefined != null && skillsDefined.FirstOrDefault(i => i.GetIdName() == GetIdName()) is Skill temp)
            {
                skillDefined = temp;
            }
            if (skillDefined != null)
            {
                args["values"] = skillDefined.Values;
            }
            Skill skill = Factory.OpenFactory.GetInstance<Skill>(Id, Name, args);
            skillDefined ??= this;
            if (copyProperty) SetPropertyToItemModuleNew(skill);
            skill.Id = skillDefined.Id;
            skill.Name = skillDefined.Name;
            skill.Description = skillDefined.Description;
            skill.GeneralDescription = skillDefined.GeneralDescription;
            skill.DispelDescription = skillDefined.DispelDescription;
            skill.ExemptionDescription = skillDefined.ExemptionDescription;
            skill.SkillType = skillDefined.SkillType;
            skill.Source = skillDefined.Source;
            skill.CanSelectSelf = skillDefined.CanSelectSelf;
            skill.CanSelectEnemy = skillDefined.CanSelectEnemy;
            skill.CanSelectTeammate = skillDefined.CanSelectTeammate;
            skill.SelectAllEnemies = skillDefined.SelectAllEnemies;
            skill.SelectAllTeammates = skillDefined.SelectAllTeammates;
            skill.CanSelectTargetCount = skillDefined.CanSelectTargetCount;
            skill.CanSelectTargetRange = skillDefined.CanSelectTargetRange;
            skill.SelectIncludeCharacterGrid = skillDefined.SelectIncludeCharacterGrid;
            skill.AllowSelectNoCharacterGrid = skillDefined.AllowSelectNoCharacterGrid;
            skill.AllowSelectDead = skillDefined.AllowSelectDead;
            skill.SkillRangeType = skillDefined.SkillRangeType;
            skill.SectorAngle = skillDefined.SectorAngle;
            skill.ConfiguredCastAnywhere = skillDefined.ConfiguredCastAnywhere;
            skill.ConfiguredCastRange = skillDefined.ConfiguredCastRange;
            skill.ConfiguredIsNonDirectional = skillDefined.ConfiguredIsNonDirectional;
            skill.RequiredSubClass = skillDefined.RequiredSubClass;
            skill.RequiredAttribute = skillDefined.RequiredAttribute;
            skill.RequiredAttributeValue = skillDefined.RequiredAttributeValue;
            skill.MPCost = skillDefined.MPCost;
            skill.CastTime = skillDefined.CastTime;
            skill.EPCost = skillDefined.EPCost;
            skill.FreeCostMP = skillDefined.FreeCostMP;
            skill.FreeCostEP = skillDefined.FreeCostEP;
            skill.CD = skillDefined.CD;
            skill.InstantReset = skillDefined.InstantReset;
            skill.HardnessTime = skillDefined.HardnessTime;
            skill.MagicBottleneck = skillDefined.MagicBottleneck;
            skill.GamingQueue = skillDefined.GamingQueue;
            if (skill is OpenSkill)
            {
                foreach (Effect e in skillDefined.Effects)
                {
                    // 特效没法动态扩展，必须使用编程钩子实现，因此动态扩展的技能需要使用代码定义的特效
                    Effect neweffect = e.Copy(skill, true);
                    if (skill.GamingQueue != null)
                    {
                        neweffect.GamingQueue = skill.GamingQueue;
                    }
                    skill.Effects.Add(neweffect);
                }
            }
            return skill;
        }
    }
}
