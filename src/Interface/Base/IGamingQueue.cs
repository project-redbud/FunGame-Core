using FunGame.Core.Entity;
using FunGame.Core.Library.Constant;
using FunGame.Core.Model.Framework;

namespace FunGame.Core.Interface.Base
{
    /// <summary>
    /// 回合制游戏的基础队列
    /// </summary>
    public interface IGamingQueue
    {
        /// <summary>
        /// 使用的游戏平衡常数
        /// </summary>
        public EquilibriumConstant GameplayEquilibriumConstant { get; }

        /// <summary>
        /// 随机数种子：初始化时可指定，未指定时自动随机生成并保留实际值
        /// </summary>
        public int Seed { get; }

        /// <summary>
        /// 本局游戏使用的随机数生成器（由 <see cref="Seed"/> 决定，同种子下对局可复现）
        /// </summary>
        public Random Random { get; }

        /// <summary>
        /// 用于文本输出
        /// </summary>
        public Action<string> WriteLine { get; }

        /// <summary>
        /// 调试模式（开启时输出更多运行细节，如特效触发日志）
        /// </summary>
        public bool IsDebug { get; set; }

        /// <summary>
        /// 原始的角色字典
        /// </summary>
        public Dictionary<Guid, Character> Original { get; }

        /// <summary>
        /// 参与本次游戏的所有角色列表
        /// </summary>
        public List<Character> AllCharacters { get; }

        /// <summary>
        /// 当前的行动顺序
        /// </summary>
        public List<Character> Queue { get; }

        /// <summary>
        /// 上回合记录
        /// </summary>
        public RoundRecord LastRound { get; set; }

        /// <summary>
        /// 当前正在执行的操作记录
        /// </summary>
        public ActionRecord? CurrentAction { get; }

        /// <summary>
        /// 所有回合的记录
        /// </summary>
        public List<RoundRecord> Rounds { get; }

        /// <summary>
        /// 当前已死亡的角色顺序(第一个是最早死的)
        /// </summary>
        public List<Character> Eliminated { get; }

        /// <summary>
        /// 角色数据
        /// </summary>
        public Dictionary<Character, CharacterStatistics> CharacterStatistics { get; }

        /// <summary>
        /// 助攻记录
        /// </summary>
        public Dictionary<Character, AssistDetail> AssistDetails { get; }

        /// <summary>
        /// 角色的决策点
        /// </summary>
        public Dictionary<Character, DecisionPoints> CharacterDecisionPoints { get; }

        /// <summary>
        /// 游戏运行的时间
        /// </summary>
        public double TotalTime { get; }

        /// <summary>
        /// 游戏运行的回合
        /// 对于某角色而言，在其行动的回合叫 Turn，而所有角色行动的回合，都称之为 Round。
        /// </summary>
        public int TotalRound { get; }

        /// <summary>
        /// 使用的地图
        /// </summary>
        public GameMap? Map { get; }

        /// <summary>
        /// 显示队列信息
        /// </summary>
        public void DisplayQueue();

        /// <summary>
        /// 处理回合动作
        /// </summary>
        /// <param name="character"></param>
        /// <returns></returns>
        public bool ProcessTurn(Character character);

        /// <summary>
        /// 当前正常回合标识，吟唱结算回合不开放协同
        /// </summary>
        public Guid? ChainActionTurnId => null;

        /// <summary>
        /// 连续同队区间内可提交协同行动的角色
        /// </summary>
        public IReadOnlyList<Character> GetAvailableChainActors(Character turnActor) => [];

        /// <summary>
        /// 查询当前有效的协同行动申请
        /// </summary>
        public IReadOnlyList<ChainActionRequest> GetPendingChainActions(Character turnActor) => [];

        /// <summary>
        /// 提交或替换申请，失败时返回 null 及失败原因
        /// </summary>
        public ChainActionRequest? SubmitChainAction(Character turnActor, Character actor, CharacterActionType type, IEnumerable<Character> targets, out string failReason, Skill? skill = null, Item? item = null, IEnumerable<Grid>? targetGrids = null)
        {
            failReason = "此队列未实现协同行动。";
            return null;
        }

        /// <summary>
        /// 由协作方撤回申请
        /// </summary>
        public bool WithdrawChainAction(Character actor, Guid requestId) => false;

        /// <summary>
        /// 由当前回合角色确认申请；重复确认或校验失败不扣费，接管回合的宿主负责确认硬直与回合收尾。
        /// </summary>
        /// <param name="turnActor">当前回合的协调方</param>
        /// <param name="requestId">待确认的申请标识</param>
        /// <returns>执行结果及协作方的动作记录</returns>
        public ChainActionResult ConfirmChainAction(Character turnActor, Guid requestId) => new(false, "此队列未实现协同行动。");

        /// <summary>
        /// 通过概率计算角色要干嘛
        /// </summary>
        /// <param name="dp"></param>
        /// <param name="pUseItem"></param>
        /// <param name="pCastSkill"></param>
        /// <param name="pNormalAttack"></param>
        /// <returns></returns>
        public CharacterActionType GetActionType(DecisionPoints dp, double pUseItem, double pCastSkill, double pNormalAttack);

        /// <summary>
        /// 造成伤害
        /// </summary>
        /// <param name="actor"></param>
        /// <param name="enemy"></param>
        /// <param name="damage"></param>
        /// <param name="isNormalAttack"></param>
        /// <param name="damageType"></param>
        /// <param name="magicType"></param>
        /// <param name="damageResult"></param>
        /// <param name="options"></param>
        public void DamageToEnemy(Character actor, Character enemy, double damage, bool isNormalAttack, DamageType damageType = DamageType.Physical, MagicType magicType = MagicType.None, DamageResult damageResult = DamageResult.Normal, DamageCalculationOptions? options = null);

        /// <summary>
        /// 治疗一个目标
        /// </summary>
        /// <param name="actor"></param>
        /// <param name="target"></param>
        /// <param name="heal"></param>
        /// <param name="canRespawn"></param>
        /// <param name="triggerEffects"></param>
        /// <param name="skill"></param>
        public void HealToTarget(Character actor, Character target, double heal, bool canRespawn = false, bool triggerEffects = true, Skill? skill = null);

        /// <summary>
        /// 对目标造成生命流失：不经过伤害计算、闪避、免疫、护盾、减伤与伤害钩子，直接扣除目标生命值
        /// </summary>
        /// <param name="killer">击杀归属者（实际致死时用于死亡结算与击杀奖励）</param>
        /// <param name="target">目标</param>
        /// <param name="loss">期望流失的生命值</param>
        /// <param name="canKill">是否允许因此死亡；false 时生命值最低保留 1</param>
        /// <param name="skill">来源技能，用于统计与死亡上下文</param>
        /// <returns>实际流失的生命值（不超过目标可流失的生命值）</returns>
        public double LifeLossToTarget(Character killer, Character target, double loss, bool canKill = true, Skill? skill = null);

        /// <summary>
        /// 计算物理伤害
        /// </summary>
        /// <param name="actor"></param>
        /// <param name="enemy"></param>
        /// <param name="isNormalAttack"></param>
        /// <param name="expectedDamage"></param>
        /// <param name="finalDamage"></param>
        /// <param name="changeCount"></param>
        /// <param name="options"></param>
        /// <returns></returns>
        public DamageResult CalculatePhysicalDamage(Character actor, Character enemy, bool isNormalAttack, double expectedDamage, out double finalDamage, ref int changeCount, ref DamageCalculationOptions? options);

        /// <summary>
        /// 计算魔法伤害
        /// </summary>
        /// <param name="actor"></param>
        /// <param name="enemy"></param>
        /// <param name="isNormalAttack"></param>
        /// <param name="magicType"></param>
        /// <param name="expectedDamage"></param>
        /// <param name="finalDamage"></param>
        /// <param name="changeCount"></param>
        /// <param name="options"></param>
        /// <returns></returns>
        public DamageResult CalculateMagicalDamage(Character actor, Character enemy, bool isNormalAttack, MagicType magicType, double expectedDamage, out double finalDamage, ref int changeCount, ref DamageCalculationOptions? options);

        /// <summary>
        /// 死亡结算
        /// </summary>
        /// <param name="killer"></param>
        /// <param name="death"></param>
        public void DeathCalculation(Character killer, Character death);

        /// <summary>
        /// 打断施法
        /// </summary>
        /// <param name="caster"></param>
        /// <param name="interrupter"></param>
        public void InterruptCasting(Character caster, Character interrupter);

        /// <summary>
        /// 打断施法 [ 用于使敌人目标丢失 ]
        /// </summary>
        /// <param name="interrupter"></param>
        public void InterruptCasting(Character interrupter);

        /// <summary>
        /// 使用物品
        /// </summary>
        /// <param name="item"></param>
        /// <param name="character"></param>
        /// <param name="dp"></param>
        /// <param name="enemys"></param>
        /// <param name="teammates"></param>
        /// <param name="castRange"></param>
        /// <param name="allEnemys"></param>
        /// <param name="allTeammates"></param>
        /// <param name="aiDecision"></param>
        /// <returns></returns>
        public bool UseItem(Item item, Character character, DecisionPoints dp, List<Character> enemys, List<Character> teammates, List<Grid> castRange, List<Character> allEnemys, List<Character> allTeammates, AIDecision? aiDecision = null);

        /// <summary>
        /// 角色移动
        /// </summary>
        /// <param name="character"></param>
        /// <param name="dp"></param>
        /// <param name="target"></param>
        /// <param name="startGrid"></param>
        /// <returns></returns>
        public bool CharacterMove(Character character, DecisionPoints dp, Grid target, Grid? startGrid);

        /// <summary>
        /// 选取移动目标
        /// </summary>
        /// <param name="character"></param>
        /// <param name="enemys"></param>
        /// <param name="teammates"></param>
        /// <param name="map"></param>
        /// <param name="moveRange"></param>
        /// <returns></returns>
        public Grid SelectTargetGrid(Character character, List<Character> enemys, List<Character> teammates, GameMap map, List<Grid> moveRange);

        /// <summary>
        /// 选取技能目标
        /// </summary>
        /// <param name="caster"></param>
        /// <param name="skill"></param>
        /// <param name="allEnemys"></param>
        /// <param name="allTeammates"></param>
        /// <param name="enemys"></param>
        /// <param name="teammates"></param>
        /// <param name="castRange"></param>
        /// <returns></returns>
        public List<Character> SelectTargets(Character caster, Skill skill, List<Character> allEnemys, List<Character> allTeammates, List<Character> enemys, List<Character> teammates, List<Grid> castRange);

        /// <summary>
        /// 选取普通攻击目标
        /// </summary>
        /// <param name="character"></param>
        /// <param name="attack"></param>
        /// <param name="allEnemys"></param>
        /// <param name="allTeammates"></param>
        /// <param name="enemys"></param>
        /// <param name="teammates"></param>
        /// <param name="attackRange"></param>
        /// <returns></returns>
        public List<Character> SelectTargets(Character character, NormalAttack attack, List<Character> allEnemys, List<Character> allTeammates, List<Character> enemys, List<Character> teammates, List<Grid> attackRange);

        /// <summary>
        /// 获取某角色的敌人列表
        /// </summary>
        /// <param name="character"></param>
        /// <returns></returns>
        public List<Character> GetEnemies(Character character);

        /// <summary>
        /// 获取某角色的队友列表
        /// </summary>
        /// <param name="character"></param>
        /// <returns></returns>
        public List<Character> GetTeammates(Character character);

        /// <summary>
        /// 判断目标对于某个角色是否是队友
        /// </summary>
        /// <param name="character"></param>
        /// <param name="target"></param>
        /// <returns></returns>
        public bool IsTeammate(Character character, Character target);

        /// <summary>
        /// 获取目标对于某个角色是否是队友的字典
        /// </summary>
        /// <param name="character"></param>
        /// <param name="targets"></param>
        /// <returns></returns>
        public Dictionary<Character, bool> GetIsTeammateDictionary(Character character, IEnumerable<Character> targets);

        /// <summary>
        /// 设置角色为 AI 控制
        /// </summary>
        /// <returns></returns>
        public void SetCharactersToAIControl(bool bySystem = true, bool cancel = false, params IEnumerable<Character> characters);

        /// <summary>
        /// 检查角色是否在 AI 控制状态
        /// </summary>
        /// <returns></returns>
        public bool IsCharacterInAIControlling(Character character);

        /// <summary>
        /// 修改角色的硬直时间
        /// </summary>
        /// <param name="character">角色</param>
        /// <param name="addValue">加值</param>
        /// <param name="isPercentage">是否是百分比</param>
        /// <param name="isCheckProtected">是否使用插队保护机制</param>
        public void ChangeCharacterHardnessTime(Character character, double addValue, bool isPercentage, bool isCheckProtected);

        /// <summary>
        /// 计算角色的数据
        /// </summary>
        /// <param name="character"></param>
        /// <param name="characterTaken"></param>
        /// <param name="damage"></param>
        /// <param name="damageType"></param>
        /// <param name="takenDamage"></param>
        public void CalculateCharacterDamageStatistics(Character character, Character characterTaken, double damage, DamageType damageType, double takenDamage = -1);

        /// <summary>
        /// 免疫检定
        /// </summary>
        /// <param name="character"></param>
        /// <param name="target"></param>
        /// <param name="skill"></param>
        /// <param name="item"></param>
        /// <returns></returns>
        public bool CheckSkilledImmune(Character character, Character target, Skill skill, Item? item = null);

        /// <summary>
        /// 技能豁免检定
        /// </summary>
        /// <param name="character"></param>
        /// <param name="source"></param>
        /// <param name="effect"></param>
        /// <param name="isEvade">true - 豁免成功等效于闪避</param>
        /// <returns></returns>
        public bool CheckExemption(Character character, Character? source, Effect effect, bool isEvade);

        /// <summary>
        /// 向角色（或控制该角色的玩家）进行询问并取得答复
        /// </summary>
        /// <param name="character"></param>
        /// <param name="options"></param>
        /// <returns></returns>
        public InquiryResponse Inquiry(Character character, InquiryOptions options);

        /// <summary>
        /// 记录角色被施加的特效类型（同时写入回合级 <see cref="LastRound"/> 与当前操作级 <see cref="CurrentAction"/> 记录，供回放展示）<para/>
        /// 相比直接调用 <see cref="RoundRecord.AddApplyEffects(Character, IEnumerable{EffectType})"/>，此方法确保特效同时出现在行动记录中
        /// </summary>
        /// <param name="character">被施加特效的角色</param>
        /// <param name="types">特效类型列表</param>
        public void AddApplyEffects(Character character, params EffectType[] types);

        /// <summary>
        /// 回合绑定的奖励表（只读投影；键 = 全局回合）
        /// </summary>
        public IReadOnlyDictionary<int, IReadOnlyList<Skill>> RoundRewards { get; }

        /// <summary>
        /// 角色绑定的奖励表（只读投影；键 = 角色 → 该角色的行动回合序号；未启用角色绑定时为空表）
        /// </summary>
        public IReadOnlyDictionary<Character, IReadOnlyDictionary<int, IReadOnlyList<Skill>>> CharacterRoundRewards { get; }

        /// <summary>
        /// 查询某角色（召唤物折算到其 Master）未来第 <paramref name="actionTurnOffset"/> 个行动回合的回合奖励
        /// </summary>
        /// <param name="character">目标角色</param>
        /// <param name="actionTurnOffset">相对其当前行动回合的偏移，最小为 1</param>
        /// <returns>该行动回合的奖励；未启用角色绑定或无奖励时返回空列表</returns>
        public IReadOnlyList<Skill> QueryRoundRewards(Character character, int actionTurnOffset);

        /// <summary>
        /// 为某角色（召唤物折算到其 Master）追加一条未来行动回合的回合奖励
        /// </summary>
        /// <param name="character">目标角色</param>
        /// <param name="actionTurnOffset">相对其当前行动回合的偏移，最小为 1</param>
        /// <param name="skill">奖励技能，不可为 null</param>
        /// <returns>是否追加成功</returns>
        public bool AddRoundReward(Character character, int actionTurnOffset, Skill skill);

        /// <summary>
        /// 移除奖励归属角色未来第 <paramref name="actionTurnOffset"/> 个行动回合中的一条奖励
        /// </summary>
        /// <param name="character">目标角色</param>
        /// <param name="actionTurnOffset">相对其当前行动回合的偏移，最小为 1</param>
        /// <param name="skill">奖励技能，不可为 null</param>
        /// <param name="removed">被移除的奖励</param>
        /// <returns>是否移除成功</returns>
        public bool RemoveRoundReward(Character character, int actionTurnOffset, Skill skill, out Skill? removed);

        /// <summary>
        /// 一次性移除奖励归属角色未来第 <paramref name="actionTurnOffset"/> 个行动回合的<b>全部</b>回合奖励
        /// </summary>
        /// <param name="character">目标角色</param>
        /// <param name="actionTurnOffset">相对其当前行动回合的偏移，最小为 1</param>
        /// <param name="removed">被移除的全部奖励</param>
        /// <returns>是否移除成功</returns>
        public bool RemoveRoundRewards(Character character, int actionTurnOffset, out List<Skill> removed);

        /// <summary>
        /// 夺取目标角色（召唤物折算到其 Master）未来第 <paramref name="fromOffset"/> 个行动回合的全部奖励，
        /// 并入夺取者（召唤物折算到其 Master）未来第 <paramref name="toOffset"/> 个行动回合的奖励<para/>
        /// 引用转移 + 字典移除；目标键位多条奖励时一次性全部夺取，并与夺取者目标键位的奖励合并
        /// </summary>
        /// <param name="target">被夺取者</param>
        /// <param name="fromOffset">被夺取者侧的偏移，最小为 1</param>
        /// <param name="thief">夺取者</param>
        /// <param name="toOffset">夺取者侧的偏移，最小为 1</param>
        /// <param name="stolen">全部被夺取的奖励</param>
        /// <returns>是否夺取成功</returns>
        public bool StealRoundReward(Character target, int fromOffset, Character thief, int toOffset, out List<Skill> stolen);
    }
}
