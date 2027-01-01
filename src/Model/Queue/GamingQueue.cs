using System.Buffers.Binary;
using System.Security.Cryptography;
using FunGame.Core.Api;
using FunGame.Core.Controller;
using FunGame.Core.Entity;
using FunGame.Core.Interface.Base;
using FunGame.Core.Library.Common;
using FunGame.Core.Library.Constant;
using FunGame.Core.Model.EffectContext;
using FunGame.Core.Model.EffectResult;
using FunGame.Core.Model.Framework;
using FunGame.Core.Model.PrefabricatedEntity;

namespace FunGame.Core.Model.Queue
{
    /// <summary>
    /// 提供一个基础的回合制游戏队列基类实现，可继承扩展
    /// <para/>该默认实现为混战模式 <see cref="RoomType.Mix"/>
    /// </summary>
    public partial class GamingQueue : IGamingQueue
    {
        #region 公开属性

        /// <summary>
        /// 使用的游戏平衡常数
        /// </summary>
        public EquilibriumConstant GameplayEquilibriumConstant { get; set; } = General.GameplayEquilibriumConstant;

        /// <summary>
        /// 随机数种子：初始化时可指定，未指定时自动随机生成并保留实际值
        /// </summary>
        public int Seed { get; }

        /// <summary>
        /// 本局游戏使用的随机数生成器（由 <see cref="Seed"/> 决定，同种子下对局可复现）
        /// <para/>注意：单局内请勿在别处重复 new 随机源，统一使用此实例以保证可复现性
        /// </summary>
        public Random Random { get; }

        /// <summary>
        /// 用于文本输出
        /// </summary>
        public Action<string> WriteLine { get; }

        /// <summary>
        /// 调试模式
        /// </summary>
        public bool IsDebug { get; set; } = false;

        /// <summary>
        /// 参与本次游戏的所有角色列表
        /// </summary>
        public List<Character> AllCharacters => _allCharacters;

        /// <summary>
        /// 原始的角色字典
        /// </summary>
        public Dictionary<Guid, Character> Original => _original;

        /// <summary>
        /// 当前的行动顺序
        /// </summary>
        public List<Character> Queue => _queue;

        /// <summary>
        /// 硬直时间表
        /// <para/>此属性为只读，如需修改角色的硬直时间，请调用：<see cref="AddCharacter"/> / <see cref="ChangeCharacterHardnessTime"/>
        /// </summary>
        public IReadOnlyDictionary<Character, double> HardnessTime => _hardnessTimes;

        /// <summary>
        /// 当前已死亡的角色顺序(第一个是最早死的)
        /// </summary>
        public List<Character> Eliminated => _eliminated;

        /// <summary>
        /// 角色是否在 AI 控制下
        /// </summary>
        public List<Character> CharactersInAI => [.. _charactersInAIBySystem.Union(_charactersInAIByUser).Distinct()];

        /// <summary>
        /// 角色数据
        /// </summary>
        public Dictionary<Character, CharacterStatistics> CharacterStatistics => _stats;

        /// <summary>
        /// 助攻记录
        /// </summary>
        public Dictionary<Character, AssistDetail> AssistDetails => _assistDetail;

        /// <summary>
        /// 游戏运行的时间
        /// </summary>
        public double TotalTime { get; set; } = 0;

        /// <summary>
        /// 游戏运行的回合
        /// 对于某角色而言，在其行动的回合叫 Turn，而所有角色行动的回合，都称之为 Round。
        /// </summary>
        public int TotalRound { get; set; } = 0;

        /// <summary>
        /// 第一滴血获得者
        /// </summary>
        public Character? FirstKiller { get; set; } = null;

        /// <summary>
        /// 最大复活次数 [ 不为 0 时开启死斗模式 ]
        /// 0：不复活 / -1：无限复活
        /// </summary>
        public int MaxRespawnTimes { get; set; } = 0;

        /// <summary>
        /// 复活次数统计
        /// </summary>
        public Dictionary<Character, int> RespawnTimes => _respawnTimes;

        /// <summary>
        /// 复活倒计时
        /// </summary>
        public Dictionary<Character, double> RespawnCountdown => _respawnCountdown;

        /// <summary>
        /// 最大获胜积分
        /// 设置一个大于0的数以启用
        /// </summary>
        public int MaxScoreToWin { get; set; } = 0;

        /// <summary>
        /// 上回合记录
        /// </summary>
        public RoundRecord LastRound { get; set; } = new(0);

        /// <summary>
        /// 当前正在执行的操作记录
        /// </summary>
        public ActionRecord? CurrentAction => _currentAction;

        /// <summary>
        /// 本队列的 Guid（用于即时外发数据包的 g 字段）
        /// </summary>
        public Guid Guid { get; } = Guid.NewGuid();

        /// <summary>
        /// 回合记录外发通道（可为 null；设置后操作完成/回合结束/检查点回合时即时外发，并立即发起签名验证握手）
        /// </summary>
        public IRoundRecordSink? RoundRecordSink
        {
            get => _roundRecordSink;
            set
            {
                _roundRecordSink = value;
                value?.Attach(Guid);
            }
        }

        /// <summary>
        /// 状态检查点生成间隔（回合数）；大于 0 时每 N 回合在回合记录上附带一次全角色状态快照，0 或负数表示不生成
        /// </summary>
        public int CheckpointInterval { get; set; } = 50;

        /// <summary>
        /// 所有回合的记录
        /// </summary>
        public List<RoundRecord> Rounds { get; } = [];

        /// <summary>
        /// 是否使用插队保护机制
        /// </summary>
        public bool UseQueueProtected { get; set; }

        /// <summary>
        /// 插队保护机制检查的最多被插队次数：-1 为默认，即队列长度，最少为 5；0 为不保护
        /// </summary>
        public int MaxCutQueueTimes
        {
            get
            {
                if (!UseQueueProtected || _maxCutQueueTimes == 0) return 0;
                else if (_maxCutQueueTimes == -1) return Math.Max(5, _queue.Count);
                else if (_maxCutQueueTimes < 5) return 5;
                else return _maxCutQueueTimes;
            }
            set
            {
                _maxCutQueueTimes = value;
            }
        }

        /// <summary>
        /// 自定义数据
        /// </summary>
        public Dictionary<string, object> CustomData { get; } = [];

        /// <summary>
        /// 金币奖励记录
        /// </summary>
        public Dictionary<Character, int> EarnedMoney => _earnedMoney;

        /// <summary>
        /// 使用的地图
        /// </summary>
        public GameMap? Map => _map;

        /// <summary>
        /// 是否启用 AI 控制器
        /// <para>关闭后 AI 托管角色不再经由 AI 决策，回退到模组事件与概率决策</para>
        /// <para>关闭时清理短期决策状态，保留控制器配置、订阅与随机决策序号</para>
        /// </summary>
        public bool EnableAI
        {
            get => _enableAI;
            set
            {
                if (_enableAI == value) return;
                _enableAI = value;
                if (!value) _ai?.ClearTransientState();
                else _ai?.BindMap(_map);
            }
        }

        /// <summary>
        /// AI 控制器入口，关闭时返回 null，换图与重新启用时复用同一实例
        /// </summary>
        public AIController? AI
        {
            get
            {
                if (!_enableAI) return null;
                _ai ??= new(this, _map);
                _ai.BindMap(_map);
                return _ai;
            }
        }

        /// <summary>
        /// 角色的决策点
        /// </summary>
        public Dictionary<Character, DecisionPoints> CharacterDecisionPoints => _decisionPoints;

        /// <summary>
        /// 游戏结束标识
        /// </summary>
        public bool GameOver => _isGameEnd;

        #endregion

        #region 保护变量

        /// <summary>
        /// 参与本次游戏的所有角色列表
        /// </summary>
        protected readonly List<Character> _allCharacters = [];

        /// <summary>
        /// 原始的角色字典
        /// </summary>
        protected readonly Dictionary<Guid, Character> _original = [];

        /// <summary>
        /// 下一个由 <see cref="AllocateCharacterGuid"/> 分配的角色身份序号
        /// </summary>
        private int _nextCharacterIdentityOrdinal = 0;

        /// <summary>
        /// 当前的行动顺序
        /// </summary>
        protected readonly List<Character> _queue = [];

        /// <summary>
        /// 当前已死亡的角色顺序(第一个是最早死的)
        /// </summary>
        protected readonly List<Character> _eliminated = [];

        /// <summary>
        /// 角色是否在 AI 控制下 [ 系统控制 ]
        /// </summary>
        protected readonly HashSet<Character> _charactersInAIBySystem = [];

        /// <summary>
        /// 角色是否在 AI 控制下 [ 玩家手动设置 ]
        /// </summary>
        protected readonly HashSet<Character> _charactersInAIByUser = [];

        /// <summary>
        /// 硬直时间表
        /// </summary>
        protected readonly Dictionary<Character, double> _hardnessTimes = [];

        /// <summary>
        /// 角色正在吟唱的技能（通常是魔法）
        /// </summary>
        protected readonly Dictionary<Character, SkillTarget> _castingSkills = [];

        /// <summary>
        /// 角色预释放的爆发技
        /// </summary>
        protected readonly Dictionary<Character, Skill> _castingSuperSkills = [];

        /// <summary>
        /// 角色即将使用的物品
        /// </summary>
        protected readonly Dictionary<Character, Skill> _willUseItems = [];

        /// <summary>
        /// 角色目前赚取的金钱
        /// </summary>
        protected readonly Dictionary<Character, int> _earnedMoney = [];

        /// <summary>
        /// 角色最高连杀数
        /// </summary>
        protected readonly Dictionary<Character, int> _maxContinuousKilling = [];

        /// <summary>
        /// 角色目前的连杀数
        /// </summary>
        protected readonly Dictionary<Character, int> _continuousKilling = [];

        /// <summary>
        /// 角色被插队次数
        /// </summary>
        protected readonly Dictionary<Character, int> _cutCount = [];

        /// <summary>
        /// 助攻伤害
        /// </summary>
        protected readonly Dictionary<Character, AssistDetail> _assistDetail = [];

        /// <summary>
        /// 角色数据
        /// </summary>
        protected readonly Dictionary<Character, CharacterStatistics> _stats = [];

        /// <summary>
        /// 复活次数统计
        /// </summary>
        protected readonly Dictionary<Character, int> _respawnTimes = [];

        /// <summary>
        /// 复活倒计时
        /// </summary>
        protected readonly Dictionary<Character, double> _respawnCountdown = [];

        /// <summary>
        /// 当前回合死亡角色和参与击杀的人
        /// </summary>
        protected readonly List<DeathRelation> _roundDeaths = [];

        /// <summary>
        /// 回合奖励的特效工厂
        /// </summary>
        protected Func<long, Dictionary<string, object>> _factoryRoundRewardEffects = id => [];

        /// <summary>
        /// 角色的决策点
        /// </summary>
        protected readonly Dictionary<Character, DecisionPoints> _decisionPoints = [];

        /// <summary>
        /// 最多被插队次数，-1 为默认，即队列长度，最少为 5
        /// </summary>
        protected int _maxCutQueueTimes = 5;

        /// <summary>
        /// 游戏是否结束
        /// </summary>
        protected bool _isGameEnd = false;

        /// <summary>
        /// 是否在回合内
        /// </summary>
        protected bool _isInRound = false;

        /// <summary>
        /// 使用的地图
        /// </summary>
        protected GameMap? _map = null;

        /// <summary>
        /// 是否启用 AI 控制器
        /// </summary>
        protected bool _enableAI = true;

        /// <summary>
        /// AI 控制器实例，惰性创建
        /// </summary>
        private AIController? _ai = null;

        /// <summary>
        /// 当前正在执行的操作记录
        /// </summary>
        protected ActionRecord? _currentAction = null;

        /// <summary>
        /// 各角色最近一次有效伤害的来源快照，用于死亡上下文记录致死来源
        /// </summary>
        private readonly Dictionary<Character, KillingBlow> _lastEffectiveDamages = [];

        /// <summary>
        /// 当前正在执行的伤害结算嵌套计数
        /// </summary>
        private int _damageNestingDepth = 0;

        /// <summary>
        /// 回合记录外发通道
        /// </summary>
        private IRoundRecordSink? _roundRecordSink = null;

        #endregion

        #region 构造函数

        /// <summary>
        /// 新建一个基础回合制游戏队列
        /// </summary>
        /// <param name="writer">用于文本输出</param>
        /// <param name="map">游戏地图</param>
        /// <param name="enableAI">是否启用 AI 控制器</param>
        /// <param name="seed">随机数种子</param>
        public GamingQueue(Action<string>? writer = null, GameMap? map = null, bool enableAI = true, int? seed = null)
        {
            if (writer != null)
            {
                WriteLine = writer;
            }
            WriteLine ??= new Action<string>(Console.WriteLine);
            _enableAI = enableAI;
            Seed = seed ?? Random.Shared.Next();
            Random = new SplitMix64Random(Seed);
            if (map != null)
            {
                LoadGameMap(map);
            }
        }

        /// <summary>
        /// 新建一个基础回合制游戏队列并初始化角色
        /// </summary>
        /// <param name="characters">参与本次游戏的角色列表</param>
        /// <param name="writer">用于文本输出</param>
        /// <param name="map">游戏地图</param>
        /// <param name="enableAI">是否启用 AI 控制器</param>
        /// <param name="seed">随机数种子</param>
        public GamingQueue(List<Character> characters, Action<string>? writer = null, GameMap? map = null, bool enableAI = true, int? seed = null)
        {
            if (writer != null)
            {
                WriteLine = writer;
            }
            WriteLine ??= new Action<string>(Console.WriteLine);
            _enableAI = enableAI;
            Seed = seed ?? Random.Shared.Next();
            Random = new SplitMix64Random(Seed);
            if (map != null)
            {
                LoadGameMap(map);
            }
            InitCharacters(characters);
        }

        #endregion

        #region 战棋地图

        /// <summary>
        /// 加载地图
        /// <para>同步队列持有的 AI 控制器；地图实例改变时清理其短期决策状态</para>
        /// </summary>
        /// <param name="map">用于初始化队列地图的模板</param>
        public void LoadGameMap(GameMap map)
        {
            _map = map.InitGamingQueue(this);
            _map.OwningQueue = this;
            _ai?.BindMap(_map);
        }

        /// <summary>
        /// 将角色从地图上移除
        /// </summary>
        public void RemoveCharacterFromMap(params IEnumerable<Character> characters)
        {
            if (Map is null)
            {
                return;
            }

            foreach (Character character in characters)
            {
                RemoveCharacterFromQueue(character);
                Map.Characters.Remove(character);
                Grid[] grids = [.. Map.Grids.Values.Where(g => g.Characters.Contains(character))];
                foreach (Grid grid in grids)
                {
                    grid.Characters.Remove(character);
                }
            }
        }

        /// <summary>
        /// 将角色拥有的单位从地图上移除
        /// </summary>
        public void RemoveCharactersUnitFromMap(params IEnumerable<Character> characters)
        {
            if (Map is null)
            {
                return;
            }

            foreach (Character character in characters)
            {
                Character[] willRemove = [.. _queue.Where(c => c.Master == character)];
                RemoveCharacterFromMap(willRemove);
            }
        }

        #endregion

        #region 队列框架

        /// <summary>
        /// 分配下一个确定性角色身份值
        /// <para>按本局 <see cref="Seed"/> 与单调递增的分配序号派生 Guid，不写入角色；需要为角色绑定身份并保持首次绑定结果时使用 <see cref="AssignCharacterIdentity"/></para>
        /// </summary>
        /// <returns>本局内唯一的确定性角色 Guid</returns>
        public Guid AllocateCharacterGuid()
        {
            int ordinal = _nextCharacterIdentityOrdinal++;
            return CreateDeterministicGuid(Seed, ordinal);
        }

        /// <summary>
        /// 为角色分配并绑定本局确定性身份
        /// <para>未分配身份时按本局种子与下一分配序号写入 <see cref="Character.Guid"/> 和稳定入场序号；已分配过身份时保持原值并返回当前 Guid</para>
        /// </summary>
        /// <param name="character">待绑定身份的角色</param>
        /// <returns>角色当前的本局 Guid</returns>
        public Guid AssignCharacterIdentity(Character character)
        {
            EnsureCharacterIdentity(character);
            return character.Guid;
        }

        /// <summary>
        /// 为尚未分配对局身份的角色分配本局确定性身份
        /// <para>由首次进入地图或行动顺序表的入口自动调用；已由 <see cref="InitCharacters"/> 或先前入口分配过的角色保持不变</para>
        /// </summary>
        /// <param name="character">待绑定的角色</param>
        internal void EnsureCharacterIdentity(Character character)
        {
            if (character.QueueIdentityAssigned) return;
            int ordinal = _nextCharacterIdentityOrdinal++;
            character.QueueEntryOrder = ordinal;
            character.Guid = CreateDeterministicGuid(Seed, ordinal);
            character.QueueIdentityAssigned = true;
        }

        /// <summary>
        /// 初始化角色表
        /// </summary>
        /// <param name="characters"></param>
        /// <param name="regenerateGuids">是否按本局种子为角色派生新的身份；false 时保留原 Guid，但仍占用分配序号</param>
        public void InitCharacters(List<Character> characters, bool regenerateGuids = true)
        {
            // 保存原始的角色信息。用于复活时还原状态
            foreach (Character character in characters)
            {
                if (character.IsUnit) continue;
                // 无论是否重新生成都要占用序号，避免随后分配的身份与已有角色冲突
                int ordinal = _nextCharacterIdentityOrdinal++;
                // 添加角色引用到所有角色列表
                _allCharacters.Add(character);
                // 绑定角色所属队列
                character.GamingQueue = this;
                // 复制原始角色对象
                Character original = character.Copy();
                if (regenerateGuids) original.Guid = CreateDeterministicGuid(Seed, ordinal);
                character.Guid = original.Guid;
                character.QueueIdentityAssigned = true;
                character.QueueEntryOrder = ordinal;
                original.QueueIdentityAssigned = true;
                original.QueueEntryOrder = ordinal;
                _original.Add(original.Guid, original);
            }

            // 完全初始化
            foreach (Character character in _allCharacters)
            {
                // 添加统计数据
                _stats[character] = new();
                // 添加助攻对象
                _assistDetail[character] = new AssistDetail(character, _allCharacters.Where(c => c != character));
            }

            // 获取 HP 小于等于 0 的角色
            List<Character> deadCharacters = [.. characters.Where(c => c.HP <= 0 && !c.IsUnit)];
            foreach (Character death in deadCharacters)
            {
                _eliminated.Add(death);
                if (MaxRespawnTimes != 0 || (MaxRespawnTimes != -1 && _respawnTimes.TryGetValue(death, out int times) && times < MaxRespawnTimes))
                {
                    // 进入复活倒计时
                    double respawnTime = GameplayEquilibriumConstant.InitialRespawnTime;
                    _respawnCountdown.TryAdd(death, respawnTime);
                    WriteLine($"[ {death} ] 进入复活倒计时：{respawnTime:0.##} {GameplayEquilibriumConstant.InGameTime}！");
                }
            }
        }

        /// <summary>
        /// 由角色身份域标签、本局种子与分配序号派生 Guid
        /// <para>使用固定哈希算法与显式字节映射，避免跨进程随机化或运行时版本差异改变已有派生结果</para>
        /// </summary>
        /// <param name="seed">本局游戏的随机种子</param>
        /// <param name="ordinal">本局角色身份分配序号</param>
        /// <returns>确定性角色 Guid</returns>
        private static Guid CreateDeterministicGuid(int seed, int ordinal)
        {
            byte[] input = new byte[12];
            BinaryPrimitives.WriteInt32LittleEndian(input.AsSpan(0, 4), seed);
            BinaryPrimitives.WriteInt32LittleEndian(input.AsSpan(4, 4), ordinal);
            // 固定域标签 "CHID"，与同一 (Seed, 序号) 上其它可能的派生值隔离
            BinaryPrimitives.WriteInt32LittleEndian(input.AsSpan(8, 4), 0x44494843);
            byte[] hash = SHA256.HashData(input);
            return new Guid(
                BinaryPrimitives.ReadInt32LittleEndian(hash.AsSpan(0, 4)),
                BinaryPrimitives.ReadInt16LittleEndian(hash.AsSpan(4, 2)),
                BinaryPrimitives.ReadInt16LittleEndian(hash.AsSpan(6, 2)),
                hash[8], hash[9], hash[10], hash[11], hash[12], hash[13], hash[14], hash[15]);
        }

        /// <summary>
        /// 初始化行动顺序表
        /// </summary>
        public void InitActionQueue()
        {
            // 初始排序：按速度排序
            List<IGrouping<double, Character>> groupedBySpeed = [.. _allCharacters
                .Where(c => c.HP > 0)
                .GroupBy(c => c.SPD)
                .OrderByDescending(g => g.Key)];

            Random random = Random;

            foreach (IGrouping<double, Character> group in groupedBySpeed)
            {
                if (group.Count() == 1)
                {
                    // 如果只有一个角色，直接加入队列
                    Character character = group.First();
                    AddCharacter(character, Calculation.Round2Digits(_queue.Count * 0.1), false);
                    // 初始化技能
                    foreach (Skill skill in character.Skills)
                    {
                        skill.OnSkillGained(this);
                    }
                }
                else
                {
                    // 如果有多个角色，进行先行决定
                    List<Character> sortedList = [.. group];

                    while (sortedList.Count > 0)
                    {
                        Character? selectedCharacter = null;
                        bool decided = false;
                        if (sortedList.Count == 1)
                        {
                            selectedCharacter = sortedList[0];
                            decided = true;
                        }

                        while (!decided)
                        {
                            // 每个角色进行两次随机数抽取
                            var randomNumbers = sortedList.Select(c => new
                            {
                                Character = c,
                                FirstRoll = random.Next(1, 21),
                                SecondRoll = random.Next(1, 21)
                            }).ToList();

                            randomNumbers.ForEach(a => WriteLine(a.Character.Name + ": " + a.FirstRoll + " / " + a.SecondRoll));

                            // 找到两次都大于其他角色的角色
                            int maxFirstRoll = randomNumbers.Max(r => r.FirstRoll);
                            int maxSecondRoll = randomNumbers.Max(r => r.SecondRoll);

                            var candidates = randomNumbers
                                .Where(r => r.FirstRoll == maxFirstRoll && r.SecondRoll == maxSecondRoll)
                                .ToList();

                            if (candidates.Count == 1)
                            {
                                selectedCharacter = candidates.First().Character;
                                decided = true;
                            }
                        }

                        // 将决定好的角色加入队列
                        if (selectedCharacter != null)
                        {
                            AddCharacter(selectedCharacter, Calculation.Round2Digits(_queue.Count * 0.1), false);
                            // 初始化技能
                            foreach (Skill skill in selectedCharacter.Skills)
                            {
                                skill.OnSkillGained(this);
                            }
                            WriteLine("decided: " + selectedCharacter.Name + "\r\n");
                            sortedList.Remove(selectedCharacter);
                        }
                    }
                }
            }
        }

        /// <summary>
        /// 将角色加入行动顺序表
        /// </summary>
        /// <param name="character"></param>
        /// <param name="hardnessTime"></param>
        /// <param name="isCheckProtected"></param>
        public void AddCharacter(Character character, double hardnessTime, bool isCheckProtected = true)
        {
            EnsureCharacterIdentity(character);
            // 新角色及召唤物拥有明确的初始预算，提交申请时不会临时补点
            if (!_decisionPoints.ContainsKey(character)) _decisionPoints[character] = CreateInitialDecisionPoints();
            // 角色入队时绑定所属队列
            character.GamingQueue = this;
            // 确保角色不在队列中
            _queue.RemoveAll(c => c == character);

            // 增加硬直时间直到唯一
            double ResolveConflict(double time, Character c)
            {
                while (_hardnessTimes.Any(kv => kv.Key != c && kv.Value == time))
                {
                    time = Calculation.Round2Digits(time + 0.01);
                }
                return time;
            }

            // 初始插入索引：第一个硬直时间大于当前值的角色位置
            int insertIndex = _queue.FindIndex(c => _hardnessTimes[c] > hardnessTime);

            // 调整硬直时间以避免冲突
            hardnessTime = ResolveConflict(hardnessTime, character);

            // 重新计算插入索引
            insertIndex = _queue.FindIndex(c => _hardnessTimes[c] > hardnessTime);

            if (isCheckProtected)
            {
                // 查找保护条件 被插队超过此次数便能获得插队补偿 即行动保护
                int countProtected = MaxCutQueueTimes;
                if (countProtected > 0)
                {
                    // 查找队列中是否有满足插队补偿条件的角色（最后一个）
                    var list = _queue
                        .Select((c, index) => new { Character = c, Index = index })
                        .Where(x => _cutCount.ContainsKey(x.Character) && _cutCount[x.Character] >= countProtected);

                    // 如果没有找到满足条件的角色，返回 -1
                    int protectIndex = list.Select(x => x.Index).LastOrDefault(-1);

                    if (protectIndex != -1)
                    {
                        // 获取最后一个符合条件的角色
                        Character lastProtectedCharacter = list.Last().Character;
                        double lastProtectedHardnessTime = _hardnessTimes[lastProtectedCharacter];

                        // 查找与最后一个受保护角色相同硬直时间的其他角色
                        var sameHardnessList = _queue
                            .Select((c, index) => new { Character = c, Index = index })
                            .Where(x => _hardnessTimes[x.Character] == lastProtectedHardnessTime && x.Index > protectIndex);

                        // 如果找到了相同硬直时间的角色，更新 protectIndex 为它们中最后一个的索引
                        if (sameHardnessList.Any())
                        {
                            protectIndex = sameHardnessList.Select(x => x.Index).Last();
                        }

                        // 判断是否需要插入到受保护角色的后面
                        // 只有当插入位置在受保护角色之前或相同时才触发保护
                        if (insertIndex != -1 && insertIndex <= protectIndex)
                        {
                            // 插入到受保护角色的后面一位
                            insertIndex = protectIndex + 1;

                            // 设置硬直时间为保护角色的硬直时间 + 0.01
                            hardnessTime = lastProtectedHardnessTime + 0.01;
                            hardnessTime = ResolveConflict(hardnessTime, character);

                            // 重新计算插入索引
                            insertIndex = _queue.FindIndex(c => _hardnessTimes[c] > hardnessTime);

                            // 列出受保护角色的名单
                            WriteLine($"由于 [ {string.Join(" ]，[ ", list.Select(x => x.Character))} ] 受到行动保护，因此角色 [ {character} ] 将插入至顺序表第 {insertIndex + 1} 位。");
                        }
                    }
                }
            }

            // 如果插入索引无效（为-1 或 大于等于队列长度），则添加到队列尾部
            if (insertIndex == -1 || insertIndex >= _queue.Count)
            {
                _queue.Add(character);
            }
            else
            {
                _queue.Insert(insertIndex, character);
            }
            _hardnessTimes[character] = hardnessTime;

            // 为所有被插队的角色增加 _cutCount
            if (isCheckProtected && insertIndex != -1 && insertIndex < _queue.Count)
            {
                for (int i = insertIndex + 1; i < _queue.Count; i++)
                {
                    Character queuedCharacter = _queue[i];
                    if (!_cutCount.TryAdd(queuedCharacter, 1))
                    {
                        _cutCount[queuedCharacter] += 1;
                    }
                }
            }

            // 重新排序
            _queue.Sort((a, b) => _hardnessTimes[a].CompareTo(_hardnessTimes[b]));
        }

        /// <summary>
        /// 清空行动队列
        /// </summary>
        public void ClearQueue()
        {
            _chainRequests.Clear();
            _chainCasts.Clear();
            _chainTurnActor = null;
            _castSettlementActor = null;
            _pendingCastFailure = null;
            _interruptingCasts.Clear();
            _deferredCastHardness.Clear();
            _decisionPoints.Clear();
            FirstKiller = null;
            CustomData.Clear();
            _allCharacters.Clear();
            _original.Clear();
            _queue.Clear();
            _hardnessTimes.Clear();
            _assistDetail.Clear();
            _stats.Clear();
            _cutCount.Clear();
            _castingSkills.Clear();
            _castingSuperSkills.Clear();
            _willUseItems.Clear();
            _maxContinuousKilling.Clear();
            _continuousKilling.Clear();
            _earnedMoney.Clear();
            _eliminated.Clear();
            _charactersInAIBySystem.Clear();
            _charactersInAIByUser.Clear();
        }

        /// <summary>
        /// 将角色彻底移出行动顺序表
        /// </summary>
        /// <param name="characters"></param>
        public void RemoveCharacterFromQueue(params IEnumerable<Character> characters)
        {
            foreach (Character character in characters)
            {
                TerminateCast(character, CastTerminationReason.Removed, $"[ {character} ] 移出行动顺序表，取消待释放的技能。");
                _queue.Remove(character);
                _hardnessTimes.Remove(character);
                foreach (ChainActionRequest request in _chainRequests.Values.Where(r => r.Actor == character || r.TurnActor == character).ToArray())
                    _chainRequests.Remove(request.Id);
            }
        }

        #endregion

        #region 时间流逝

        /// <summary>
        /// 从行动顺序表取出第一个角色
        /// </summary>
        /// <returns></returns>
        public Character? NextCharacter()
        {
            while (_queue.Count > 0)
            {
                Character? character = TryNextCharacter();
                if (character != null) return character;
                double previousTime = TotalTime;
                TimeLapse();
                if (!double.IsFinite(TotalTime)) throw new InvalidOperationException("行动顺序表时间不是有限数。");
                if (_queue.Count == 0) return null;
                if (TotalTime <= previousTime)
                {
                    character = TryNextCharacter();
                    if (character != null) return character;
                    throw new InvalidOperationException("行动顺序表无法推进时间。");
                }
            }
            return null;
        }

        private Character? TryNextCharacter()
        {
            if (_queue.Count == 0) return null;

            // 硬直时间为 0 的角色
            Character? character = null;
            Character temp = _queue[0];
            if (_hardnessTimes[temp] == 0)
            {
                character = temp;
            }

            if (character != null)
            {
                // 进入下一回合
                TotalRound++;
                // 将上一回合记录以结构快照的形式归档，防止后续写入（例如时间流逝中的复活结算）污染已归档的历史记录
                if (TotalRound > 1) Rounds.Add(LastRound.Snapshot());
                LastRound = new(TotalRound)
                {
                    Actor = character, // 每回合记录所有参与角色与队伍归属，供回放端任意回合自包含获取（团队模式 TeamMap 含队伍名，其他模式为空）
                    AllCharacters = [.. _allCharacters.Union(_queue).Distinct()],
                    Seed = this.Seed
                };
                foreach (Character c in LastRound.AllCharacters)
                {
                    string? teamName = GetCharacterTeamName(c);
                    if (teamName != null) LastRound.TeamMap[c.Guid] = teamName;
                }

                if (TotalRound == 1)
                {
                    // 开局状态检查点（装备/物品/技能/状态栏）
                    LastRound.Checkpoint = CreateStateCheckpoint();
                    // 触发游戏开始事件
                    OnGameStartEvent(new HookContext(this, null));
                    TriggerOnGameStart();
                }

                _queue.Remove(character);
                _cutCount.Remove(character);

                return character;
            }
            else
            {
                return null;
            }
        }

        /// <summary>
        /// 时间进行流逝，减少硬直时间，减少技能冷却时间，角色也会因此回复状态
        /// </summary>
        /// <returns>流逝的时间</returns>
        public double TimeLapse()
        {
            if (_queue.Count == 0) return 0;

            // 获取第一个角色的硬直时间
            double timeToReduce = _hardnessTimes[_queue[0]];
            // 如果复活时间更快，应该先流逝复活时间
            if (_respawnCountdown.Count != 0)
            {
                double timeToRespawn = _respawnCountdown.Values.Min();
                if (timeToRespawn < timeToReduce)
                {
                    timeToReduce = Calculation.Round2Digits(timeToRespawn);
                }
            }

            // 本轮只推进开始前已存在的复活倒计时，新死亡角色不被同一段流逝重复扣减
            Character[] tickingRespawns = [.. _respawnCountdown.Keys];

            // 地图时间流逝每轮只结算一次
            _map?.OnTimeElapsed(timeToReduce);

            TotalTime = Calculation.Round2Digits(TotalTime + timeToReduce);
            WriteLine($"时间流逝：{timeToReduce}");

            if (IsDebug)
            {
                // 记录行动顺序表
                WriteLine(string.Join("\r\n", _queue.Select(c => c + ": " + _hardnessTimes[c])));
            }

            Character[] characters = [.. _queue];

            // 先统一进行时间流逝，减少硬直时间
            foreach (Character character in characters)
            {
                if (_hardnessTimes.TryGetValue(character, out double current))
                {
                    double next = Calculation.Round2Digits(current - timeToReduce);
                    if (next < 0)
                    {
                        WriteLine($"异常的硬直时间警告，原时间：{current}，现时间：{next}，时间流逝：{timeToReduce}。");
                        next = 0;
                    }
                    _hardnessTimes[character] = next;
                }
            }
            _queue.Sort((a, b) => _hardnessTimes[a].CompareTo(_hardnessTimes[b]));

            // 继续处理时间流逝对其他事件的结算
            foreach (Character character in characters)
            {
                // 事件结算前该角色可能已被移除（如驱散 / 退出战斗），跳过其结算
                if (!_hardnessTimes.ContainsKey(character) || !_queue.Contains(character))
                {
                    continue;
                }

                // 统计
                Character statsCharacter = character;
                if (character.Master != null)
                {
                    statsCharacter = character.Master;
                }
                if (character.Master is null)
                {
                    _stats[statsCharacter].LiveRound += 1;
                    _stats[statsCharacter].LiveTime += timeToReduce;
                }
                _stats[statsCharacter].DamagePerRound = _stats[statsCharacter].LiveRound == 0 ? 0 : _stats[statsCharacter].TotalDamage / _stats[statsCharacter].LiveRound;
                _stats[statsCharacter].DamagePerTurn = _stats[statsCharacter].ActionTurn == 0 ? 0 : _stats[statsCharacter].TotalDamage / _stats[statsCharacter].ActionTurn;
                _stats[statsCharacter].DamagePerSecond = _stats[statsCharacter].LiveTime == 0 ? 0 : _stats[statsCharacter].TotalDamage / _stats[statsCharacter].LiveTime;

                // 本角色的时间流逝共用一份上下文，随阶段推进更新（回复阶段写入 HR/MR，特效阶段写入 Elapsed）
                TimeLapseContext timeLapseCtx = new(this, character) { Elapsed = timeToReduce };
                HookContext hookCtx = new(this, character);

                // 回血回蓝回能
                double recoveryHP = character.HR * timeToReduce;
                double recoveryMP = character.MR * timeToReduce;
                double recoveryEP = character.ER * timeToReduce;
                double needHP = character.MaxHP - character.HP;
                double needMP = character.MaxMP - character.MP;
                double needEP = GameplayEquilibriumConstant.MaxEP - character.EP;
                double reallyReHP = needHP >= recoveryHP ? recoveryHP : needHP;
                double reallyReMP = needMP >= recoveryMP ? recoveryMP : needMP;
                double reallyReEP = needEP >= recoveryEP ? recoveryEP : needEP;
                timeLapseCtx.HR = reallyReHP;
                timeLapseCtx.MR = reallyReMP;
                timeLapseCtx.ER = reallyReEP;
                bool allowRecovery = TriggerBeforeApplyRecoveryAtTimeLapsing(character, timeLapseCtx);
                reallyReHP = timeLapseCtx.HR;
                reallyReMP = timeLapseCtx.MR;
                reallyReEP = timeLapseCtx.ER;

                if (allowRecovery)
                {
                    if (reallyReHP > 0 && reallyReMP > 0)
                    {
                        character.HP += reallyReHP;
                        character.MP += reallyReMP;
                        if (IsDebug) WriteLine($"角色 {character} 回血：{recoveryHP:0.##} [{character.HP:0.##} / {character.MaxHP:0.##}] / 回蓝：{recoveryMP:0.##} [{character.MP:0.##} / {character.MaxMP:0.##}] / 当前能量：{character.EP:0.##}");
                    }
                    else
                    {
                        if (reallyReHP > 0)
                        {
                            character.HP += reallyReHP;
                            if (IsDebug) WriteLine($"角色 {character} 回血：{recoveryHP:0.##} [{character.HP:0.##} / {character.MaxHP:0.##}] / 当前能量：{character.EP:0.##}");
                        }
                        if (reallyReMP > 0)
                        {
                            character.MP += reallyReMP;
                            if (IsDebug) WriteLine($"角色 {character} 回蓝：{recoveryMP:0.##} [{character.MP:0.##} / {character.MaxMP:0.##}] / 当前能量：{character.EP:0.##}");
                        }
                    }
                    if (reallyReEP > 0)
                    {
                        character.EP += reallyReEP;
                        if (IsDebug) WriteLine($"角色 {character} 回能：{recoveryEP:0.##} [{character.EP:0.##} / {GameplayEquilibriumConstant.MaxEP:0.##}]");
                    }
                }

                // 减少所有技能的冷却时间
                List<Skill> skills = [.. character.Skills.Union(character.Items.Where(i => i.Skills.Active != null).Select(i => i.Skills.Active!))];
                AddCharacterEquipSlotSkills(character, skills);
                foreach (Skill skill in skills)
                {
                    if (skill.CurrentCD > 0)
                    {
                        skill.CurrentCD -= timeToReduce;
                        if (skill.CurrentCD <= 0)
                        {
                            skill.CurrentCD = 0;
                            skill.Enable = true;
                        }
                    }
                }

                // 移除到时间的特效
                Effect[] effects = [.. character.Effects.OrderByDescending(e => e.Priority)];
                foreach (Effect effect in effects)
                {
                    if (effect.Level == 0)
                    {
                        character.Effects.Remove(effect);
                        continue;
                    }

                    if (!effect.Durative)
                    {
                        // 防止特效在时间流逝后，持续时间已结束还能继续生效的情况
                        timeLapseCtx.Elapsed = timeToReduce;
                        FireEffect(effect, nameof(Effect.OnTimeElapsed), e => e.OnTimeElapsed(timeLapseCtx), character);
                    }

                    if (effect.IsBeingTemporaryDispelled)
                    {
                        effect.IsBeingTemporaryDispelled = false;
                        FireEffect(effect, nameof(Effect.OnEffectGained), e => e.OnEffectGained(hookCtx), character);
                    }

                    // 自身被动不会考虑
                    if (effect.EffectType == EffectType.None && effect.Skill.SkillType == SkillType.Passive)
                    {
                        continue;
                    }

                    // 统计控制时长
                    if (effect.Source != null && SkillSet.GetCharacterStateByEffectType(effect.EffectType) != CharacterState.Actionable)
                    {
                        Character source = effect.Source;
                        if (effect.Source.Master != null)
                        {
                            source = effect.Source.Master;
                        }
                        Character controlled = character.Master ?? character;
                        if (source != controlled)
                        {
                            _stats[source].ControlTime += timeToReduce;
                            if (character.Master is null)
                            {
                                _assistDetail[source][character, TotalTime] += 1;
                            }
                        }
                    }

                    if (effect.Durative)
                    {
                        if (effect.RemainDuration < timeToReduce)
                        {
                            // 移除特效前也完成剩余时间内的效果
                            timeLapseCtx.Elapsed = effect.RemainDuration;
                            FireEffect(effect, nameof(Effect.OnTimeElapsed), e => e.OnTimeElapsed(timeLapseCtx), character);
                            effect.RemainDuration = 0;
                            if (character.Effects.Remove(effect))
                            {
                                FireEffect(effect, nameof(Effect.OnEffectLost), e => e.OnEffectLost(hookCtx), character);
                                WriteLine($"[ {character} ] 失去了 [ {effect.Name} ] 效果。");
                            }
                        }
                        else
                        {
                            effect.RemainDuration -= timeToReduce;
                            timeLapseCtx.Elapsed = timeToReduce;
                            FireEffect(effect, nameof(Effect.OnTimeElapsed), e => e.OnTimeElapsed(timeLapseCtx), character);
                        }
                    }
                }

                // 如果特效具备临时驱散或者持续性驱散的功能
                effects = [.. character.Effects.Where(e => e.Source != null && (e.EffectType == EffectType.WeakDispelling || e.EffectType == EffectType.StrongDispelling)).OrderByDescending(e => e.Priority)];
                foreach (Effect effect in effects)
                {
                    if (effect.Source is null) continue;
                    effect.Dispel(effect.Source, character, !IsTeammate(character, effect.Source) && character != effect.Source);
                }

                // 兜底清理已脱离角色特效列表的护盾绑定
                Effect[] staleShieldEffects = [.. character.Shield.ShieldOfEffects.Keys.Where(e => !character.Effects.Contains(e))];
                foreach (Effect staleEffect in staleShieldEffects)
                {
                    character.Shield.RemoveShieldOfEffect(staleEffect);
                }

                // 还原临时驱散后的吟唱状态
                if (character.CharacterState == CharacterState.Actionable && _castingSkills.ContainsKey(character))
                {
                    character.CharacterState = CharacterState.Casting;
                }

                // 本轮流逝中死亡的角色保留淘汰标记，仅清理已恢复存活且仍在队列中的陈旧标记
                if (_queue.Contains(character) && character.HP > 0)
                {
                    _eliminated.Remove(character);
                }
            }

            // 减少复活倒计时
            foreach (Character character in tickingRespawns)
            {
                if (!_respawnCountdown.TryGetValue(character, out double countdown))
                {
                    continue;
                }
                _respawnCountdown[character] = Calculation.Round2Digits(countdown - timeToReduce);
                if (_respawnCountdown[character] <= 0)
                {
                    SetCharacterRespawn(character);
                }
            }

            ProcessCharacterDeath();

            WriteLine("\r\n");

            return timeToReduce;
        }

        /// <summary>
        /// 显示当前所有角色的状态和硬直时间
        /// </summary>
        public void DisplayQueue()
        {
            WriteLine("==== 角色状态 ====");
            foreach (Character c in _queue)
            {
                WriteLine(c.GetInBattleInfo(_hardnessTimes[c]));
            }
        }

        #endregion

        #region 回合内

        /// <summary>
        /// 角色 <paramref name="character"/> 的回合进行中
        /// </summary>
        /// <param name="character"></param>
        /// <returns>是否结束游戏</returns>
        public bool ProcessTurn(Character character)
        {
            if (_isInRound || _executingChainAction) throw new InvalidOperationException("不能嵌套处理角色回合。");
            _chainTurnId = Guid.NewGuid();
            _chainTurnActor = _chainCasts.ContainsKey(character) || character.CharacterState is CharacterState.Casting or CharacterState.PreCastSuperSkill ? null : character;
            try
            {
                return ProcessTurnCore(character);
            }
            finally
            {
                _chainRequests.Clear();
                _chainTurnActor = null;
                _isInRound = false;
                _castSettlementActor = null;
                _pendingCastFailure = null;
                if (_decisionPoints.TryGetValue(character, out DecisionPoints? dp)) dp.ClearTempActionQuota();
            }
        }

        private bool ProcessTurnCore(Character character)
        {
            _isInRound = true;
            LastRound.Actor = character;
            _roundDeaths.Clear();
            _chainCasts.TryGetValue(character, out ChainCastContext? chainCast);
            double originalCastHardness = (chainCast?.OriginalHardnessTime ?? 0) + _deferredCastHardness.GetValueOrDefault(character);
            bool isCastSettlement = character.CharacterState == CharacterState.Casting || _castingSkills.ContainsKey(character);
            _castSettlementActor = isCastSettlement ? character : null;
            Character statsCharacter = character;
            if (character.Master != null)
            {
                statsCharacter = character.Master;
            }

            if (!BeforeTurn(character))
            {
                _isInRound = false;
                return _isGameEnd;
            }

            // 进行持续时间豁免
            Effect[] effects = [.. character.Effects.OrderByDescending(e => e.Priority)];
            foreach (Effect effect in effects)
            {
                if (effect.Exemptable && effect.ExemptDuration && (effect.RemainDuration > 0 || effect.RemainDurationTurn > 0))
                {
                    CheckExemption(character, effect.Source, effect, false);
                }
            }

            // 决策点补充
            DecisionPoints dp;
            if (chainCast != null)
            {
                dp = _decisionPoints[character];
                // 上一正常回合的计数已结算；清零可避免重复聚合及旧配额占用，不恢复协作预算。
                dp.ActionsHardnessTime.Clear();
                dp.ActionTypes.Clear();
                dp.ActionsTaken = 0;
                dp.DecisionPointsCost = 0;
            }
            else
            {
                dp = isCastSettlement ? _decisionPoints[character] : DecisionPointsRecovery(character);
            }

            // 角色行动回合计数（作为角色绑定奖励表的查询键与 offset 基准；召唤物不单独计数，统一折算到 Master）
            CountCharacterActionTurn(character);

            // 发放回合奖励
            List<Skill> rewards = GrantRoundRewards(character);

            // 基础硬直时间
            double baseTime = 0;
            bool isCheckProtected = true;

            // 队友列表
            List<Character> allTeammates = GetTeammates(character);

            // 敌人列表
            List<Character> allEnemys = [.. _allCharacters.Union(_queue).Distinct().Where(c => c != character && !allTeammates.Contains(c) && !_eliminated.Contains(c) && c.Master != character && character.Master != c)];

            // 取得可选列表
            (List<Character> selectableTeammates, List<Character> selectableEnemys, List<Skill> skills, List<Item> items) = GetTurnStartNeedyList(character, allTeammates, allEnemys);

            // 回合开始事件，允许事件返回 false 接管回合操作
            // 如果事件全程接管回合操作，需要注意触发特效
            TurnContext turnStartCtx = new(this, character, dp)
            {
                Enemys = selectableEnemys,
                Teammates = selectableTeammates,
                Skills = skills,
                Items = items
            };
            if (!OnTurnStartEvent(turnStartCtx))
            {
                // 事件接管整回合：回合即刻结束，已发放的奖励照常按回合结束规则回收
                SettleRoundRewards(character, rewards);
                _isInRound = false;
                return _isGameEnd;
            }
            selectableEnemys = turnStartCtx.Enemys;
            selectableTeammates = turnStartCtx.Teammates;
            skills = turnStartCtx.Skills;
            items = turnStartCtx.Items;

            List<Skill> skillsTurnStart = [.. character.Skills];
            AddCharacterEquipSlotSkills(character, skillsTurnStart);
            foreach (Skill skillTurnStart in skillsTurnStart)
            {
                skillTurnStart.OnTurnStart(character, selectableEnemys, selectableTeammates, skills, items);
            }

            TriggerOnTurnStart(character, turnStartCtx);

            // 角色的起始地点，确保角色该回合移动的范围不超过 MOV
            Grid? startGrid = null;
            // 可移动的格子列表
            List<Grid> canMoveGrids = [];
            if (_map != null)
            {
                startGrid = _map.GetCharacterCurrentGrid(character);
                if (startGrid != null)
                {
                    canMoveGrids = _map.GetGridsByRange(startGrid, character.MOV, false);
                }
            }

            // 作出了什么行动
            CharacterActionType type = CharacterActionType.None;

            // 是否结束回合
            bool endTurn = false;
            bool isAI = IsCharacterInAIControlling(character);

            // 循环条件：未结束回合、决策点大于0（AI控制下为0时自动结束）或角色处于吟唱态
            while (!endTurn && (!isAI || dp.CurrentDecisionPoints > 0 || character.CharacterState == CharacterState.Casting || character.CharacterState == CharacterState.PreCastSuperSkill || _pendingCastFailure != null))
            {
                // 刷新可选列表
                (selectableTeammates, selectableEnemys, skills, items) = GetTurnStartNeedyList(character, allTeammates, allEnemys);

                // 并且要筛选最远可选取角色
                List<Grid> canAttackGridsByStartGrid = [];
                List<Grid> canCastGridsByStartGrid = [];
                if (_map != null && startGrid != null)
                {
                    canAttackGridsByStartGrid = _map.GetGridsByRange(startGrid, character.NormalAttack.AttackRange, true);
                    Skill[] canCastSkills = [.. skills, .. items.Select(i => i.Skills.Active!)];
                    foreach (Skill skill in canCastSkills)
                    {
                        canCastGridsByStartGrid.AddRange(_map.GetGridsByRange(startGrid, skill.CastRange, true));
                    }
                }

                // 此变量用于在取消选择时，能够重新行动
                bool decided = false;
                // 最大取消次数
                int cancelTimes = 3;
                // 此变量指示角色是否移动
                bool moved = false;
                // 连续纯移动且无操作的次数
                int moveRoundsWithoutDecision = 0;
                HashSet<string> rejectedRules = [];

                if (ConsumeCastFailure(character, out double failureHardness))
                {
                    type = CharacterActionType.CastSkill;
                    baseTime = failureHardness;
                    decided = true;
                }

                // 循环条件：
                // AI 控制下：未决策、取消次数大于0
                // 手动控制下：未决策
                isAI = IsCharacterInAIControlling(character);
                while (!decided && (!isAI || cancelTimes > 0))
                {
                    // 根据当前位置，更新可选取角色列表
                    Grid? realGrid = null;
                    List<Grid> canAttackGrids = [];
                    List<Grid> canCastGrids = [];
                    List<Grid> willMoveGridWithSkill = [];
                    List<Character> enemys = [];
                    List<Character> teammates = [];

                    if (_map != null)
                    {
                        realGrid = _map.GetCharacterCurrentGrid(character);

                        if (realGrid != null)
                        {
                            canAttackGrids = _map.GetGridsByRange(realGrid, character.NormalAttack.AttackRange, true);
                            Skill[] canCastSkills = [.. skills, .. items.Select(i => i.Skills.Active!)];
                            foreach (Skill skill in canCastSkills)
                            {
                                canCastGrids.AddRange(_map.GetGridsByRange(realGrid, skill.CastRange, true));
                            }
                        }

                        enemys = [.. selectableEnemys.Where(canAttackGrids.Union(canCastGrids).SelectMany(g => g.Characters).Contains)];
                        teammates = [.. selectableTeammates.Where(canAttackGrids.Union(canCastGrids).SelectMany(g => g.Characters).Contains)];
                        willMoveGridWithSkill = [.. canMoveGrids.Where(g => canAttackGrids.Union(canCastGrids).Contains(g))];
                    }
                    else
                    {
                        enemys = selectableEnemys;
                        teammates = selectableTeammates;
                    }

                    // AI 决策结果（战棋与非战棋模式均适用）
                    AIDecision? aiDecision = null;

                    if (isAI && AI != null)
                    {
                        // 规划包含移动后的射程，模组筛选应作用于完整的可选目标。
                        enemys = [.. selectableEnemys];
                        teammates = [.. selectableTeammates];
                    }

                    // 行动开始前，可以修改可选取的角色列表
                    Dictionary<Character, int> continuousKillingTemp = new(_continuousKilling);
                    Dictionary<Character, int> earnedMoneyTemp = new(_earnedMoney);
                    SelectionContext selectListCtx = new(this, character)
                    {
                        Enemys = enemys,
                        Teammates = teammates,
                        Skills = skills,
                        ContinuousKilling = continuousKillingTemp,
                        EarnedMoney = earnedMoneyTemp,
                        DP = dp
                    };
                    TriggerAlterSelectListBeforeAction(character, selectListCtx);
                    enemys = selectListCtx.Enemys;
                    teammates = selectListCtx.Teammates;
                    skills = selectListCtx.Skills;

                    // 这里筛掉重复角色
                    enemys = [.. enemys.Distinct()];
                    teammates = [.. teammates.Distinct()];

                    baseTime = 0;
                    if (moved)
                    {
                        moved = false;
                        // AI 连续移动 3 次无操作即结束回合
                        if (isAI && ++moveRoundsWithoutDecision >= 3)
                        {
                            cancelTimes = 0;
                        }
                    }
                    else
                    {
                        cancelTimes--;
                        moveRoundsWithoutDecision = 0;
                    }
                    type = CharacterActionType.None;

                    // 是否能使用物品和释放技能
                    bool canUseItem = items.Count > 0;
                    bool canCastSkill = skills.Count > 0;

                    // 使用物品和释放技能、使用普通攻击的概率
                    double pUseItem = 0.33;
                    double pCastSkill = 0.33;
                    double pNormalAttack = 0.34;

                    // 是否强制执行（跳过状态检查等）
                    bool forceAction = false;

                    // 不允许在吟唱和预释放状态下，修改角色的行动
                    if (character.CharacterState != CharacterState.Casting && character.CharacterState != CharacterState.PreCastSuperSkill)
                    {
                        DecisionContext decisionCtx = new(this, character, dp, character.CharacterState)
                        {
                            CanUseItem = canUseItem,
                            CanCastSkill = canCastSkill,
                            PUseItem = pUseItem,
                            PCastSkill = pCastSkill,
                            PNormalAttack = pNormalAttack
                        };
                        (CharacterActionType actionTypeTemp, forceAction) = TriggerAlterActionTypeBeforeAction(character, decisionCtx);
                        canUseItem = decisionCtx.CanUseItem;
                        canCastSkill = decisionCtx.CanCastSkill;
                        pUseItem = decisionCtx.PUseItem;
                        pCastSkill = decisionCtx.PCastSkill;
                        pNormalAttack = decisionCtx.PNormalAttack;
                        if (actionTypeTemp != CharacterActionType.None && actionTypeTemp != CharacterActionType.CastSkill && actionTypeTemp != CharacterActionType.CastSuperSkill)
                        {
                            type = actionTypeTemp;
                        }
                    }

                    if (type == CharacterActionType.None)
                    {
                        if (character.CharacterState != CharacterState.NotActionable && character.CharacterState != CharacterState.Casting && character.CharacterState != CharacterState.PreCastSuperSkill)
                        {
                            // 根据角色状态，设置一些参数
                            if (character.CharacterState == CharacterState.Actionable)
                            {
                                // 可以任意行动
                                if (canUseItem && canCastSkill)
                                {
                                    // 不做任何处理
                                }
                                else if (canUseItem && !canCastSkill)
                                {
                                    pCastSkill = 0;
                                }
                                else if (!canUseItem && canCastSkill)
                                {
                                    pUseItem = 0;
                                }
                                else
                                {
                                    pUseItem = 0;
                                    pCastSkill = 0;
                                }
                            }
                            else if (character.CharacterState == CharacterState.ActionRestricted)
                            {
                                // 行动受限，只能使用消耗品
                                items = [.. items.Where(i => i.ItemType == ItemType.Consumable)];
                                canUseItem = items.Count > 0;
                                if (canUseItem)
                                {
                                    pCastSkill = 0;
                                    pNormalAttack = 0;
                                }
                                else
                                {
                                    pUseItem = 0;
                                    pCastSkill = 0;
                                    pNormalAttack = 0;
                                }
                            }
                            else if (character.CharacterState == CharacterState.BattleRestricted)
                            {
                                // 战斗不能，只能对自己使用物品
                                enemys.Clear();
                                teammates.Clear();
                                skills.Clear();
                                if (canUseItem)
                                {
                                    pCastSkill = 0;
                                    pNormalAttack = 0;
                                }
                                else
                                {
                                    pUseItem = 0;
                                    pCastSkill = 0;
                                    pNormalAttack = 0;
                                }
                            }
                            else if (character.CharacterState == CharacterState.SkillRestricted)
                            {
                                // 技能受限，无法使用常规技能，但战斗内临时获得的技能不受限制；可以普通攻击，可以使用物品
                                skills = [.. skills.Where(s => s.Source == SkillSource.Reward)];
                                bool canCastRewardSkill = skills.Count > 0;
                                if (canUseItem)
                                {
                                    if (!canCastRewardSkill) pCastSkill = 0;
                                }
                                else
                                {
                                    pUseItem = 0;
                                    if (!canCastRewardSkill) pCastSkill = 0;
                                }
                            }
                            else if (character.CharacterState == CharacterState.AttackRestricted)
                            {
                                // 攻击受限，无法普通攻击，可以使用技能，可以使用物品
                                pNormalAttack = 0;
                                if (!canUseItem)
                                {
                                    pUseItem = 0;
                                }
                            }

                            WillSubmitChainActions(character, allTeammates, allEnemys);

                            // 模组可以通过此事件来决定角色的行动，模组事件优先于 AI
                            if (type == CharacterActionType.None)
                            {
                                type = OnDecideActionEvent(new TurnContext(this, character, dp) { Enemys = enemys, Teammates = teammates, Skills = skills, Items = items, ChainActions = GetPendingChainActions(character) });
                            }
                            if (type == CharacterActionType.None && isAI && AI is AIController chainAI && chainAI.SelectChainAction(character) != null)
                            {
                                type = CharacterActionType.ChainAction;
                            }
                            // 模组未决策时，由 AI 控制器评估行动，战棋与非战棋模式均适用
                            if (type == CharacterActionType.None && isAI && AI is AIController ai)
                            {
                                character.NormalAttack.GamingQueue = this;
                                foreach (Skill availableSkill in skills.Concat(items.Select(i => i.Skills.Active!))) availableSkill.GamingQueue = this;
                                aiDecision = ai.DecideAIAction(character, dp, startGrid, canMoveGrids, skills, items, allEnemys, allTeammates, enemys, teammates, pUseItem, pCastSkill, pNormalAttack, rejectedRules: rejectedRules);
                                if (aiDecision.HasCandidate)
                                {
                                    type = aiDecision.ActionType;
                                }
                                else
                                {
                                    // AI 未能评估出任何可行行动，不占用下游的目标选择
                                    aiDecision = null;
                                }
                            }
                            // 若事件未完成决策，则将通过概率对角色进行自动化决策
                            if (type == CharacterActionType.None)
                            {
                                type = GetActionType(dp, pUseItem, pCastSkill, pNormalAttack);
                            }
                        }
                        else if (character.CharacterState == CharacterState.Casting)
                        {
                            // 如果角色上一次吟唱了魔法，这次的行动则是结算这个魔法
                            type = CharacterActionType.CastSkill;
                        }
                        else if (character.CharacterState == CharacterState.PreCastSuperSkill)
                        {
                            // 角色使用回合外爆发技插队
                            type = CharacterActionType.CastSuperSkill;
                        }
                        else
                        {
                            // 完全行动不能
                            type = CharacterActionType.None;
                        }
                    }

                    if (RejectInvalidAIDecision(character, dp, aiDecision, rejectedRules, beforeMove: true, turnOrigin: startGrid)) continue;

                    if (aiDecision != null && aiDecision.ActionType is not (CharacterActionType.Move or CharacterActionType.EndTurn) && aiDecision.TargetMoveGrid != null && _map != null)
                    {
                        // 不是纯粹移动的情况，需要手动移动
                        moved = CharacterMove(character, dp, aiDecision.TargetMoveGrid, startGrid);
                    }

                    realGrid = _map?.GetCharacterCurrentGrid(character);

                    Character? startTurnActor = type == CharacterActionType.CastSkill ? chainCast?.Request.TurnActor ?? character : character;
                    Guid? startChainActionRequestId = type == CharacterActionType.CastSkill ? chainCast?.Request.Id : null;
                    ActionContext actionStartCtx = CreateActionContext(character, dp, type, turnActor: startTurnActor, chainActionRequestId: startChainActionRequestId);
                    TriggerOnCharacterActionStart(character, actionStartCtx);
                    if (type != CharacterActionType.Move && RejectInvalidAIDecision(character, dp, aiDecision, rejectedRules)) { moved = false; continue; }
                    if (ConsumeCastFailure(character, out failureHardness))
                    {
                        type = CharacterActionType.CastSkill;
                        baseTime = failureHardness;
                        decided = true;
                        continue;
                    }

                    // 创建当前操作记录，每次行动对应一条操作记录
                    if (type != CharacterActionType.None && type != CharacterActionType.EndTurn)
                    {
                        // 上一轮尝试若未成功执行（未标记失败且未决策，即被取消），移除其记录，避免空记录残留
                        if (_currentAction != null && LastRound.Actions.Count > 0 && ReferenceEquals(LastRound.Actions[^1], _currentAction) && _currentAction.IsSuccess)
                        {
                            LastRound.Actions.RemoveAt(LastRound.Actions.Count - 1);
                        }
                        _currentAction = new(TotalRound)
                        {
                            Actor = character,
                            TurnActor = type == CharacterActionType.CastSkill ? chainCast?.Request.TurnActor : null,
                            ChainActionRequestId = type == CharacterActionType.CastSkill ? chainCast?.Request.Id : null,
                            ActionType = type,
                            ActionIndex = LastRound.Actions.Count + 1
                        };
                        LastRound.Actions.Add(_currentAction);
                    }
                    else
                    {
                        // 若上一轮尝试被取消（未标记失败），移除其空记录，避免残留
                        if (_currentAction != null && LastRound.Actions.Count > 0 && ReferenceEquals(LastRound.Actions[^1], _currentAction) && _currentAction.IsSuccess)
                        {
                            LastRound.Actions.RemoveAt(LastRound.Actions.Count - 1);
                        }
                        _currentAction = null;
                    }

                    if (type == CharacterActionType.Move)
                    {
                        if (_map != null)
                        {
                            Grid target;
                            if (aiDecision != null && aiDecision.TargetMoveGrid != null)
                            {
                                target = aiDecision.TargetMoveGrid;
                            }
                            else
                            {
                                target = SelectTargetGrid(character, enemys, teammates, _map, canMoveGrids);
                            }
                            moved = CharacterMove(character, dp, target, startGrid);
                        }
                        if (isAI && (aiDecision?.IsPureMove ?? false))
                        {
                            // 取消 AI 的移动
                            SetOnlyMoveHardnessTime(character, dp, ref baseTime);
                            type = CharacterActionType.EndTurn;
                            decided = true;
                            endTurn = true;
                            WriteLine($"[ {character} ] 结束了回合！");
                            OnCharacterDoNothingEvent(CreateActionContext(character, dp, CharacterActionType.EndTurn, turnActor: character));
                        }
                    }
                    else if (type == CharacterActionType.NormalAttack)
                    {
                        // 使用普通攻击逻辑
                        // 如果有询问，先进行询问
                        character.NormalAttack.GamingQueue = this;
                        if (character.NormalAttack.OnInquiryBeforeTargetSelection(character, dp) is InquiryOptions inquiry)
                        {
                            InquiryResponse response = Inquiry(character, inquiry);
                            character.NormalAttack.OnResolveInquiryBeforeTargetSelection(character, dp, inquiry, response);
                        }

                        if (RejectInvalidAIDecision(character, dp, aiDecision, rejectedRules)) { moved = false; continue; }

                        int costDP = dp.GetActionPointCost(type);
                        if (!forceAction && (character.CharacterState == CharacterState.NotActionable ||
                            character.CharacterState == CharacterState.ActionRestricted ||
                            character.CharacterState == CharacterState.BattleRestricted ||
                            character.CharacterState == CharacterState.AttackRestricted))
                        {
                            if (IsDebug) WriteLine($"[ {character} ] 的状态为：{CharacterSet.GetCharacterState(character.CharacterState)}，无法使用普通攻击！");
                        }
                        else if (dp.CurrentDecisionPoints < costDP)
                        {
                            string failMsg = $"[ {character} ] 想要发起普通攻击，但决策点不足，无法使用普通攻击！";
                            LastRound.OtherMessages.Add(failMsg);
                            RecordCurrentActionFailure(failMsg);
                            if (IsDebug) WriteLine(failMsg);
                        }
                        else if (!dp.CheckActionTypeQuota(CharacterActionType.NormalAttack))
                        {
                            string failMsg = $"[ {character} ] 想要发起普通攻击，但该回合使用普通攻击的次数已超过决策点配额，无法再次使用普通攻击！";
                            LastRound.OtherMessages.Add(failMsg);
                            RecordCurrentActionFailure(failMsg);
                            if (IsDebug) WriteLine(failMsg);
                        }
                        else
                        {
                            // 选择目标
                            List<Character> targets;
                            if (aiDecision != null)
                            {
                                targets = aiDecision.Targets;
                            }
                            else
                            {
                                List<Grid> attackRange = [];
                                if (_map != null && realGrid != null)
                                {
                                    attackRange = _map.GetGridsByRange(realGrid, character.NormalAttack.AttackRange, true);
                                    enemys = [.. enemys.Where(attackRange.SelectMany(g => g.Characters).Contains)];
                                    teammates = [.. teammates.Where(attackRange.SelectMany(g => g.Characters).Contains)];
                                }
                                targets = SelectTargets(character, character.NormalAttack, allEnemys, allTeammates, enemys, teammates, attackRange);
                            }
                            if (targets.Count > 0)
                            {
                                LastRound.Targets[CharacterActionType.NormalAttack] = [.. targets];
                                LastRound.ActionTypes.Add(CharacterActionType.NormalAttack);
                                if (_currentAction != null)
                                {
                                    _currentAction.Targets.AddRange(targets);
                                    _currentAction.DecisionPointsCost = costDP;
                                    _currentAction.Cost = $"-{costDP:0.##} DP";
                                }
                                _stats[statsCharacter].UseDecisionPoints += costDP;
                                _stats[statsCharacter].TurnDecisions++;
                                dp.AddActionType(CharacterActionType.NormalAttack);
                                dp.CurrentDecisionPoints -= costDP;
                                decided = true;

                                ExecuteNormalAttackEffects(character, dp, targets, ref baseTime, ref isCheckProtected);
                            }
                        }
                    }
                    else if (type == CharacterActionType.PreCastSkill)
                    {
                        // 技能受限时，若可用技能均为战斗内临时获得的技能，则不受限制
                        bool skillRestrictedBlocked = character.CharacterState == CharacterState.SkillRestricted &&
                            !(skills.Count > 0 && skills.TrueForAll(s => s.Source == SkillSource.Reward));
                        if (!forceAction && (character.CharacterState == CharacterState.NotActionable ||
                            character.CharacterState == CharacterState.ActionRestricted ||
                            character.CharacterState == CharacterState.BattleRestricted ||
                            skillRestrictedBlocked))
                        {
                            if (IsDebug) WriteLine($"[ {character} ] 的状态为：{CharacterSet.GetCharacterState(character.CharacterState)}，无法释放技能！");
                        }
                        else
                        {
                            // 预使用技能，即开始吟唱逻辑
                            Skill? skill;
                            if (aiDecision != null && aiDecision.SkillToUse is Skill s)
                            {
                                skill = s;
                            }
                            else
                            {
                                skill = OnSelectSkillEvent(new SelectionContext(this, character) { Skills = skills, DP = dp });
                            }
                            if (skill is null && IsCharacterInAIControlling(character) && skills.Count > 0)
                            {
                                skill = skills[Random.Next(skills.Count)];
                            }
                            if (skill != null)
                            {
                                skill.GamingQueue = this;
                                List<Character> targets = [];
                                List<Grid> grids = [];
                                if (skill.SkillType == SkillType.Magic)
                                {
                                    // 如果有询问，先进行询问
                                    if (skill.InquiryBeforeTargetSelection(character, dp) is InquiryOptions inquiry)
                                    {
                                        InquiryResponse response = Inquiry(character, inquiry);
                                        skill.ResolveInquiryBeforeTargetSelection(character, dp, inquiry, response);
                                    }

                                    int costDP = dp.GetActionPointCost(type, skill);
                                    if (RejectInvalidAIDecision(character, dp, aiDecision, rejectedRules)) { moved = false; continue; }
                                    if (dp.CurrentDecisionPoints < costDP)
                                    {
                                        string failMsg = $"[ {character} ] 想要释放 [ {skill.Name} ]，但决策点不足，无法释放技能！";
                                        LastRound.OtherMessages.Add(failMsg);
                                        RecordCurrentActionFailure(failMsg);
                                        if (IsDebug) WriteLine(failMsg);
                                    }
                                    else if (CheckCanCast(character, skill, out double cost))
                                    {
                                        // 吟唱前需要先选取目标
                                        List<Grid> castRange = [];
                                        if (_map != null && realGrid != null)
                                        {
                                            castRange = _map.GetGridsByRange(realGrid, skill.CastRange, true);
                                            enemys = [.. enemys.Where(castRange.SelectMany(g => g.Characters).Contains)];
                                            teammates = [.. teammates.Where(castRange.SelectMany(g => g.Characters).Contains)];
                                        }
                                        (targets, grids) = GetSelectedSkillTargetsList(character, skill, enemys, teammates, castRange, allEnemys, allTeammates, aiDecision);

                                        if (targets.Count > 0)
                                        {
                                            // 免疫检定
                                            CheckSkilledImmune(character, targets, skill);
                                        }
                                        bool hasTarget = targets.Count > 0 || (skill.IsNonDirectional && grids.Count > 0 && (skill.AllowSelectNoCharacterGrid || !skill.AllowSelectNoCharacterGrid && targets.Count > 0));
                                        if (hasTarget)
                                        {
                                            LastRound.Skills[CharacterActionType.PreCastSkill] = skill;
                                            LastRound.Targets[CharacterActionType.PreCastSkill] = [.. targets];
                                            LastRound.ActionTypes.Add(CharacterActionType.PreCastSkill);
                                            LastRound.AddEffectTriggered(character, skill);
                                            if (_currentAction != null)
                                            {
                                                _currentAction.Skill = skill;
                                                _currentAction.Targets.AddRange(targets);
                                                _currentAction.DecisionPointsCost = costDP;
                                            }
                                            _stats[statsCharacter].UseDecisionPoints += costDP;
                                            _stats[statsCharacter].TurnDecisions++;
                                            dp.AddActionType(CharacterActionType.PreCastSkill, skill);
                                            dp.CurrentDecisionPoints -= costDP;
                                            decided = true;
                                            endTurn = true;

                                            character.CharacterState = CharacterState.Casting;
                                            SkillTarget skillTarget = new(skill, targets, grids);
                                            SkillCastContext magicPreCastCtx = new(this, character)
                                            {
                                                DP = dp,
                                                SkillTarget = skillTarget,
                                                Skill = skill,
                                                Targets = targets,
                                                Grids = grids,
                                                Stage = SkillCastStage.PreCast
                                            };
                                            FillSkillCastContext(magicPreCastCtx, character, skill);
                                            OnCharacterPreCastSkillEvent(magicPreCastCtx);

                                            _castingSkills[character] = skillTarget;
                                            baseTime += skill.RealCastTime;
                                            isCheckProtected = false;
                                            skill.OnSkillCasting(this, character, targets, grids);

                                            TriggerAfterCharacterStartCasting(character, skill, targets);
                                            if (_currentAction is { IsSuccess: false } && character.CharacterState != CharacterState.Casting)
                                            {
                                                baseTime = GameplayEquilibriumConstant.CastFailureHardnessTime;
                                                if (_castSettlementActor == character) endTurn = false;
                                            }
                                        }
                                        else
                                        {
                                            string failMsg = $"[ {character} ] 想要吟唱 [ {skill.Name} ]，但是没有目标！";
                                            LastRound.OtherMessages.Add(failMsg);
                                            _currentAction?.Skill = skill;
                                            RecordCurrentActionFailure(failMsg);
                                            if (IsDebug) WriteLine(failMsg);
                                        }
                                    }
                                }
                                else
                                {
                                    // 如果有询问，先进行询问
                                    if (skill.InquiryBeforeTargetSelection(character, dp) is InquiryOptions inquiry)
                                    {
                                        InquiryResponse response = Inquiry(character, inquiry);
                                        skill.ResolveInquiryBeforeTargetSelection(character, dp, inquiry, response);
                                    }

                                    int costDP = dp.GetActionPointCost(type, skill);
                                    if (RejectInvalidAIDecision(character, dp, aiDecision, rejectedRules)) { moved = false; continue; }
                                    if (skill is CourageCommandSkill && dp.CourageCommandSkill)
                                    {
                                        if (IsDebug) WriteLine($"[ {character} ] 想要释放 [ {skill.Name} ]，但该回合已经使用过勇气指令，无法再次使用勇气指令！");
                                    }
                                    else if (skill is not CourageCommandSkill && !skill.IsSuperSkill && !dp.CheckActionTypeQuota(CharacterActionType.CastSkill))
                                    {
                                        if (IsDebug) WriteLine($"[ {character} ] 想要释放 [ {skill.Name} ]，但该回合使用战技的次数已超过决策点配额，无法再次使用战技！");
                                    }
                                    else if (skill is not CourageCommandSkill && skill.IsSuperSkill && !dp.CheckActionTypeQuota(CharacterActionType.CastSuperSkill))
                                    {
                                        if (IsDebug) WriteLine($"[ {character} ] 想要释放 [ {skill.Name} ]，但该回合使用爆发技的次数已超过决策点配额，无法再次使用爆发技！");
                                    }
                                    // 只有魔法需要吟唱，战技和爆发技直接释放
                                    else if (CheckCanCast(character, skill, out double cost))
                                    {
                                        List<Grid> castRange = [];
                                        if (_map != null && realGrid != null)
                                        {
                                            castRange = _map.GetGridsByRange(realGrid, skill.CastRange, true);
                                            enemys = [.. enemys.Where(castRange.SelectMany(g => g.Characters).Contains)];
                                            teammates = [.. teammates.Where(castRange.SelectMany(g => g.Characters).Contains)];
                                        }
                                        (targets, grids) = GetSelectedSkillTargetsList(character, skill, enemys, teammates, castRange, allEnemys, allTeammates, aiDecision);

                                        if (targets.Count > 0)
                                        {
                                            // 免疫检定
                                            CheckSkilledImmune(character, targets, skill);
                                        }
                                        bool hasTarget = targets.Count > 0 || (skill.IsNonDirectional && grids.Count > 0 && (skill.AllowSelectNoCharacterGrid || !skill.AllowSelectNoCharacterGrid && targets.Count > 0));
                                        if (hasTarget)
                                        {
                                            CharacterActionType skillType = skill.SkillType == SkillType.SuperSkill ? CharacterActionType.CastSuperSkill : CharacterActionType.CastSkill;
                                            LastRound.Skills[skillType] = skill;
                                            LastRound.Targets[skillType] = [.. targets];
                                            LastRound.ActionTypes.Add(skillType);
                                            LastRound.AddEffectTriggered(character, skill);
                                            if (_currentAction != null)
                                            {
                                                _currentAction.ActionType = skillType;
                                                _currentAction.Skill = skill;
                                                _currentAction.Targets.AddRange(targets);
                                                _currentAction.DecisionPointsCost = costDP;
                                            }
                                            if (skill is not CourageCommandSkill)
                                            {
                                                _stats[statsCharacter].UseDecisionPoints += costDP;
                                                _stats[statsCharacter].TurnDecisions++;
                                                dp.AddActionType(skillType, skill);
                                                dp.CurrentDecisionPoints -= costDP;
                                            }
                                            else
                                            {
                                                // 勇气指令不消耗决策点，但是有标记
                                                dp.CourageCommandSkill = true;
                                            }
                                            decided = true;

                                            SkillTarget skillTarget = new(skill, targets, grids);
                                            SkillCastContext skillPreCastCtx = new(this, character)
                                            {
                                                DP = dp,
                                                SkillTarget = skillTarget,
                                                Skill = skill,
                                                Targets = targets,
                                                Grids = grids,
                                                Stage = SkillCastStage.PreCast
                                            };
                                            FillSkillCastContext(skillPreCastCtx, character, skill);
                                            OnCharacterPreCastSkillEvent(skillPreCastCtx);

                                            skill.OnSkillCasting(this, character, targets, grids);

                                            TriggerAfterCharacterStartCasting(character, skill, targets);

                                            ExecuteSkillEffects(character, dp, skillTarget, cost, ref baseTime, ref isCheckProtected);
                                        }
                                        else
                                        {
                                            string failMsg = $"[ {character} ] 想要释放 [ {skill.Name} ]，但是没有目标！";
                                            LastRound.OtherMessages.Add(failMsg);
                                            _currentAction?.Skill = skill;
                                            RecordCurrentActionFailure(failMsg);
                                            if (IsDebug) WriteLine(failMsg);
                                        }
                                    }
                                }
                            }
                        }
                    }
                    else if (type == CharacterActionType.CastSkill)
                    {
                        if (_castingSkills.TryGetValue(character, out SkillTarget skillTarget))
                        {
                            // 使用技能逻辑，结束吟唱状态
                            character.CharacterState = CharacterState.Actionable;
                            character.UpdateCharacterState();
                            Skill skill = skillTarget.Skill;
                            List<Character> targets = [];
                            List<Grid> grids = [];
                            if (skill.IsNonDirectional && _map != null)
                            {
                                grids = skillTarget.TargetGrids;
                                targets = skill.SelectTargetsByRange(character, allEnemys, allTeammates, targets, grids);
                            }
                            else
                            {
                                targets = [.. skillTarget.Targets.Where(c => c == character || !c.IsUnselectable)];
                                if (skill.CanSelectTargetRange > 0)
                                {
                                    targets = skill.SelectTargetsByCanSelectTargetRange(character, allEnemys, allTeammates, targets);
                                }
                            }

                            if (targets.Count > 0)
                            {
                                // 免疫检定
                                CheckSkilledImmune(character, targets, skill);
                            }

                            // 判断是否能够释放技能
                            bool hasTarget = targets.Count > 0 || (skill.IsNonDirectional && grids.Count > 0 && (skill.AllowSelectNoCharacterGrid || !skill.AllowSelectNoCharacterGrid && targets.Count > 0));

                            if (_currentAction is { IsSuccess: false })
                            {
                                baseTime = GameplayEquilibriumConstant.CastFailureHardnessTime;
                                decided = true;
                            }
                            else if (hasTarget && CheckCanCast(character, skill, out double cost))
                            {
                                decided = true;
                                endTurn = true;
                                LastRound.Targets[CharacterActionType.CastSkill] = [.. targets];
                                LastRound.Skills[CharacterActionType.CastSkill] = skill;
                                LastRound.ActionTypes.Add(CharacterActionType.CastSkill);
                                if (_currentAction != null)
                                {
                                    _currentAction.Skill = skill;
                                    _currentAction.Targets.AddRange(targets);
                                }
                                _castingSkills.Remove(character);

                                ExecuteSkillEffects(character, dp, skillTarget, cost, ref baseTime, ref isCheckProtected);
                                if (chainCast != null && _currentAction != null)
                                {
                                    RecordChainAssist(chainCast.Request, _currentAction, actualTargets: targets);
                                }
                            }
                            else
                            {
                                if (!hasTarget)
                                {
                                    string failMsg = $"[ {character} ] 想要释放 [ {skill.Name} ]，但是没有目标！";
                                    TerminateCast(character, CastTerminationReason.TargetLost, failMsg);
                                }
                                else
                                {
                                    string failMsg = $"[ {character} ] 想要释放 [ {skill.Name} ]，但魔法值不足，无法释放！";
                                    TerminateCast(character, CastTerminationReason.ResourceInsufficient, failMsg);
                                }
                                WriteLine($"[ {character} ] 放弃释放技能！");
                                if (baseTime == 0) baseTime = GameplayEquilibriumConstant.CastFailureHardnessTime;
                                decided = true;
                            }
                        }
                        else
                        {
                            string failMsg = $"[ {character} ] 吟唱上下文缺失，无法释放技能！";
                            TerminateCast(character, CastTerminationReason.MissingContext, failMsg);
                            baseTime = GameplayEquilibriumConstant.CastFailureHardnessTime;
                            decided = true;
                        }
                        if (chainCast != null)
                        {
                            _chainCasts.Remove(character);
                        }
                    }
                    else if (type == CharacterActionType.CastSuperSkill)
                    {
                        _stats[statsCharacter].TurnDecisions++;
                        dp.AddActionType(CharacterActionType.CastSuperSkill);
                        LastRound.ActionTypes.Add(CharacterActionType.CastSuperSkill);
                        decided = true;
                        endTurn = true;
                        // 结束预释放爆发技的状态
                        character.CharacterState = CharacterState.Actionable;
                        character.UpdateCharacterState();
                        if (!_castingSuperSkills.Remove(character, out Skill? skill))
                        {
                            string failMsg = $"[ {character} ] 预释放爆发技上下文缺失，无法释放技能！";
                            LastRound.OtherMessages.Add(failMsg);
                            RecordCurrentActionFailure(failMsg);
                            WriteLine(failMsg);
                            if (baseTime == 0) baseTime = GameplayEquilibriumConstant.CastFailureHardnessTime;
                            continue;
                        }
                        LastRound.Skills[CharacterActionType.CastSuperSkill] = skill;
                        LastRound.AddEffectTriggered(character, skill);
                        _currentAction?.Skill = skill;

                        // 判断是否能够释放技能
                        if (CheckCanCast(character, skill, out double cost))
                        {
                            // 预释放的爆发技不可取消
                            List<Grid> castRange = _map != null && realGrid != null ? _map.GetGridsByRange(realGrid, skill.CastRange, true) : [];
                            (List<Character> targets, List<Grid> grids) = GetSelectedSkillTargetsList(character, skill, enemys, teammates, castRange, allEnemys, allTeammates, aiDecision);
                            // 免疫检定
                            CheckSkilledImmune(character, targets, skill);
                            LastRound.Targets[CharacterActionType.CastSuperSkill] = [.. targets];
                            _currentAction?.Targets.AddRange(targets);

                            ExecuteSkillEffects(character, dp, new(skill, targets, grids), cost, ref baseTime, ref isCheckProtected);
                        }
                        else
                        {
                            string failMsg = $"[ {character} ] 因能量不足放弃释放爆发技！";
                            LastRound.OtherMessages.Add(failMsg);
                            RecordCurrentActionFailure(failMsg);
                            WriteLine(failMsg);
                            character.CharacterState = CharacterState.Actionable;
                            character.UpdateCharacterState();
                            // 放弃释放技能会获得3的硬直时间
                            if (baseTime == 0) baseTime = 3;
                            decided = true;
                            endTurn = true;
                        }
                    }
                    else if (type == CharacterActionType.UseItem)
                    {
                        // 使用物品逻辑
                        Item? item;
                        if (aiDecision != null && aiDecision.ItemToUse != null)
                        {
                            item = aiDecision.ItemToUse;
                        }
                        else
                        {
                            item = OnSelectItemEvent(new SelectionContext(this, character) { Items = items, DP = dp });
                        }
                        if (item is null && IsCharacterInAIControlling(character) && items.Count > 0)
                        {
                            // AI 控制下随机选取一个物品
                            item = items[Random.Next(items.Count)];
                        }
                        if (item != null && item.Skills.Active != null)
                        {
                            Skill skill = item.Skills.Active;

                            // 如果有询问，先进行询问
                            if (item.InquiryBeforeTargetSelection(character, dp) is InquiryOptions inquiry)
                            {
                                InquiryResponse response = Inquiry(character, inquiry);
                                item.ResolveInquiryBeforeTargetSelection(character, dp, inquiry, response);
                            }

                            // 如果有询问，先进行询问
                            if (skill.InquiryBeforeTargetSelection(character, dp) is InquiryOptions inquiry2)
                            {
                                InquiryResponse response = Inquiry(character, inquiry2);
                                skill.ResolveInquiryBeforeTargetSelection(character, dp, inquiry2, response);
                            }

                            List<Grid> castRange = [];
                            if (_map != null && realGrid != null)
                            {
                                castRange = _map.GetGridsByRange(realGrid, skill.CastRange, true);
                                enemys = [.. enemys.Where(castRange.SelectMany(g => g.Characters).Contains)];
                                teammates = [.. teammates.Where(castRange.SelectMany(g => g.Characters).Contains)];
                            }

                            int costDP = dp.GetActionPointCost(type);
                            if (RejectInvalidAIDecision(character, dp, aiDecision, rejectedRules)) { moved = false; continue; }
                            if (dp.CurrentDecisionPoints < costDP)
                            {
                                string failMsg = $"[ {character} ] 想要使用物品 [ {item.Name} ]，但决策点不足，无法使用物品！";
                                LastRound.OtherMessages.Add(failMsg);
                                RecordCurrentActionFailure(failMsg);
                                if (IsDebug) WriteLine(failMsg);
                            }
                            else if (!dp.CheckActionTypeQuota(CharacterActionType.UseItem))
                            {
                                string failMsg = $"[ {character} ] 想要使用物品 [ {item.Name} ]，但该回合使用物品的次数已超过决策点配额，无法再使用物品！";
                                LastRound.OtherMessages.Add(failMsg);
                                RecordCurrentActionFailure(failMsg);
                                if (IsDebug) WriteLine(failMsg);
                            }
                            else if (UseItem(item, character, dp, enemys, teammates, castRange, allEnemys, allTeammates, aiDecision))
                            {
                                _stats[statsCharacter].UseDecisionPoints += costDP;
                                _stats[statsCharacter].TurnDecisions++;
                                dp.AddActionType(CharacterActionType.UseItem);
                                dp.CurrentDecisionPoints -= costDP;
                                LastRound.ActionTypes.Add(CharacterActionType.UseItem);
                                LastRound.Items[CharacterActionType.UseItem] = item;
                                if (_currentAction != null)
                                {
                                    _currentAction.Item = item;
                                    _currentAction.DecisionPointsCost = costDP;
                                }
                                decided = true;
                                baseTime += skill.RealHardnessTime > 0 ? skill.RealHardnessTime : 5;
                                HardnessContext itemHardnessCtx = new(this, character) { Skill = skill, BaseHardnessTime = baseTime, IsCheckProtected = isCheckProtected };
                                TriggerAlterHardnessTimeAfterCastSkill(character, itemHardnessCtx);
                                baseTime = itemHardnessCtx.BaseHardnessTime;
                                isCheckProtected = itemHardnessCtx.IsCheckProtected;
                            }
                            else
                            {
                                // 物品使用失败（没有目标等），记录为明确失败
                                string failMsg = $"[ {character} ] 想要使用物品 [ {item.Name} ]，但使用失败！";
                                LastRound.OtherMessages.Add(failMsg);
                                _currentAction?.Item = item;
                                RecordCurrentActionFailure(failMsg);
                                if (IsDebug) WriteLine(failMsg);
                            }
                        }
                    }
                    else if (type == CharacterActionType.ChainAction)
                    {
                        IReadOnlyList<ChainActionRequest> pending = GetPendingChainActions(character);
                        Guid? requestId = SelectChainActionEvent?.Invoke(character, pending);
                        if (requestId is null && isAI) requestId = AI?.SelectChainAction(character);
                        ChainActionResult result = requestId is Guid id ? ConfirmChainAction(character, id, inActionLoop: true) : FailChainAction(character, "没有选择可执行的协同行动申请。");
                        if (result.IsSuccess)
                        {
                            baseTime += GameplayEquilibriumConstant.ChainActionHardnessTime;
                            decided = true;
                        }
                        else
                        {
                            RecordCurrentActionFailure(result.FailReason);
                        }
                    }
                    else if (type == CharacterActionType.EndTurn)
                    {
                        _stats[statsCharacter].TurnDecisions++;
                        SetOnlyMoveHardnessTime(character, dp, ref baseTime);
                        decided = true;
                        endTurn = true;
                        WriteLine($"[ {character} ] 结束了回合！");
                        OnCharacterDoNothingEvent(CreateActionContext(character, dp, type, turnActor: character));
                    }
                    else
                    {
                        if (baseTime == 0) baseTime += 7;
                        decided = true;
                        endTurn = true;
                        WriteLine($"[ {character} ] 完全行动不能！");
                    }

                    if (forceAction)
                    {
                        endTurn = true;
                    }
                }

                if (!decided && (isAI || cancelTimes == 0))
                {
                    // 行动被取消（AI 决策次数耗尽等），取消的操作不予记录、不予外发
                    if (_currentAction != null)
                    {
                        if (LastRound.Actions.Count > 0 && ReferenceEquals(LastRound.Actions[^1], _currentAction) && _currentAction.IsSuccess)
                        {
                            LastRound.Actions.RemoveAt(LastRound.Actions.Count - 1);
                        }
                        _currentAction = null;
                    }
                    endTurn = true;
                    baseTime += 3;
                    type = CharacterActionType.EndTurn;
                }

                if (type == CharacterActionType.None)
                {
                    endTurn = true;
                    WriteLine($"[ {character} ] 放弃了行动！");
                    OnCharacterGiveUpEvent(CreateActionContext(character, dp, type, turnActor: character));
                }

                if (character.CharacterState != CharacterState.Casting) dp.ActionsHardnessTime.Add(baseTime);

                ActionContext actionTakenEventCtx = CreateActionContext(character, dp, type, _currentAction, character);
                actionTakenEventCtx.Record = LastRound.Snapshot();
                OnCharacterActionTakenEvent(actionTakenEventCtx);

                ActionContext actionTakenCtx = CreateActionContext(character, dp, type, _currentAction, character);
                TriggerOnCharacterActionTaken(character, actionTakenCtx);

                if (!AfterCharacterAction(character, type))
                {
                    endTurn = true;
                }

                // 操作结算完成，即时外发单次操作记录与当前回合数据
                if (_currentAction != null)
                {
                    if (character.CharacterState == CharacterState.Casting)
                    {
                        _currentAction.CastTime = Calculation.Round2Digits(baseTime);
                    }
                    else
                    {
                        _currentAction.HardnessTime = Calculation.Round2Digits(baseTime);
                    }
                    RoundRecordSink?.SendAction(_currentAction.Snapshot());
                    RoundRecordSink?.SendRound(LastRound.Snapshot());
                    RoundRecordSink?.SendQueueData(_hardnessTimes.ToDictionary(kv => kv.Key.Guid, kv => kv.Value));
                    RoundRecordSink?.SendEliminatedCharacters(_eliminated.Select(c => c.Guid.ToString()));
                    // 操作已成功结算，清空当前操作，避免与下一轮行动混淆
                    _currentAction = null;
                }
            }

            if (character.CharacterState != CharacterState.Casting && dp.ActionsHardnessTime.Count > 0)
            {
                baseTime = dp.ActionsTaken > 1 ? (dp.ActionsHardnessTime.Max() + dp.DecisionPointsCost) : dp.ActionsHardnessTime.Max();
            }
            if (character.CharacterState == CharacterState.Casting)
            {
                // 重决后的新吟唱保持自己的时长，冻结的原位置顺延到最终结算。
                if (originalCastHardness != 0) _deferredCastHardness[character] = originalCastHardness;
            }
            else
            {
                _deferredCastHardness.Remove(character);
                baseTime += originalCastHardness;
            }

            if (character.Master is null)
            {
                _stats[character].ActionTurn += 1;
            }

            // 提前结算硬直时间，使决策完成事件快照包含本回合的硬直/吟唱数据
            double newHardnessTime = baseTime;
            if (character.CharacterState != CharacterState.Casting)
            {
                newHardnessTime = Calculation.Round2Digits(baseTime);
                LastRound.HardnessTime = newHardnessTime;
            }
            else
            {
                newHardnessTime = Calculation.Round2Digits(baseTime);
                LastRound.CastTime = newHardnessTime;
            }

            AfterCharacterDecision(character, dp);
            ActionRecord? lastAction = GetLastActionRecord(character);
            ActionContext decisionCompletedCtx = CreateActionContext(character, dp, lastAction?.ActionType ?? CharacterActionType.None, lastAction, character);
            decisionCompletedCtx.Record = LastRound.Snapshot();
            OnCharacterDecisionCompletedEvent(decisionCompletedCtx);
            TriggerOnCharacterDecisionCompleted(character, decisionCompletedCtx);

            // 统一在回合结束时处理角色的死亡
            ProcessCharacterDeath();

            // 记录回合结束时间，状态推算的时间轴基准
            LastRound.TotalTime = TotalTime;

            // 周期性生成状态检查点：死亡结算后，状态为最新；gameEnd 也会生成
            if (CheckpointInterval > 0 && TotalRound % CheckpointInterval == 0)
            {
                LastRound.Checkpoint = CreateStateCheckpoint();
            }

            // 回收回合奖励（被动奖励在吟唱回合顺延到结算回合）
            SettleRoundRewards(character, rewards);

            // 本回合结束共用一份上下文，结束事件与特效钩子观察同一份快照
            TurnContext turnEndCtx = new(this, character, dp);
            HookContext hookCtx = new(this, character);

            if (_isGameEnd)
            {
                // 回合结束事件
                OnTurnEndEvent(turnEndCtx);

                AfterTurn(character);

                // 游戏结束时强制生成状态检查点（若该回合未按周期生成，用于输出最终角色状态）
                if (LastRound.Checkpoint is null)
                {
                    LastRound.Checkpoint = CreateStateCheckpoint();
                }

                // 游戏结束时加入所有角色的最终统计数据
                LastRound.CharacterStatistics = new(_stats);

                // 游戏结束回合归档（无下一回合，NextCharacter 不会归档本回合记录）
                Rounds.Add(LastRound.Snapshot());

                _isInRound = false;
                _currentAction = null;
                // 游戏结束时也外发最终回合数据（检查点回合记录/统计数据/全角色/团队），含死亡结算数据
                SendRoundEndData();
                // 游戏结束，通知外发通道停止签名验证重试等
                RoundRecordSink?.End();
                return _isGameEnd;
            }

            // 减少硬直时间
            if (character.CharacterState != CharacterState.Casting)
            {
                WriteLine($"[ {character} ] 回合结束，获得硬直时间：{newHardnessTime} {GameplayEquilibriumConstant.InGameTime}");
            }
            else
            {
                WriteLine($"[ {character} ] 进行吟唱，持续时间：{newHardnessTime} {GameplayEquilibriumConstant.InGameTime}");
            }
            AddCharacter(character, newHardnessTime, isCheckProtected);
            OnQueueUpdatedEvent(new QueueUpdatedContext(this, character, dp) { Characters = [.. _queue], HardnessTime = newHardnessTime, Reason = QueueUpdatedReason.Action, Message = "设置角色行动后的硬直时间。" });

            // 回合结算完成（含死亡/连杀/复活/硬直），即时外发回合结束数据（检查点回合记录/统计数据/全角色/团队）
            SendRoundEndData();

            effects = [.. character.Effects.OrderByDescending(e => e.Priority)];
            foreach (Effect effect in effects)
            {
                if (effect.IsInEffect)
                {
                    FireEffect(effect, nameof(Effect.OnTurnEnd), e => e.OnTurnEnd(turnEndCtx), character);
                }

                // 自身被动不会考虑
                if (effect.EffectType == EffectType.None && effect.Skill.SkillType == SkillType.Passive)
                {
                    continue;
                }

                // 在回合结束时移除技能持续回合，而不是等时间流逝
                if (!effect.Durative && effect.DurationTurn > 0)
                {
                    // 按回合移除特效
                    effect.RemainDurationTurn--;
                    if (effect.RemainDurationTurn <= 0)
                    {
                        effect.RemainDurationTurn = 0;
                        if (character.Effects.Remove(effect))
                        {
                            FireEffect(effect, nameof(Effect.OnEffectLost), e => e.OnEffectLost(hookCtx), character);
                            WriteLine($"[ {character} ] 失去了 [ {effect.Name} ] 效果。");
                        }
                    }
                }
            }

            // 清空临时决策点
            dp.ClearTempActionQuota();

            // 回合结束事件
            OnTurnEndEvent(turnEndCtx);

            AfterTurn(character);

            WriteLine("");
            _isInRound = false;
            _currentAction = null;

            // 有人想要插队吗？
            WillPreCastSuperSkill();

            return _isGameEnd;
        }

        /// <summary>
        /// 回合结算完成后即时外发回合结束数据（检查点回合记录 + 统计数据 + 全角色 + 团队 + 淘汰团队名单）
        /// </summary>
        private void SendRoundEndData()
        {
            // 检查点回合才外发内容更多的回合记录（事件 "2"）
            if (LastRound.Checkpoint != null)
            {
                RoundRecordSink?.SendCheckpointRound(LastRound.Snapshot());
            }
            RoundRecordSink?.SendCharacterStatistics(_stats.ToDictionary(kv => kv.Key.Guid, kv => kv.Value));
            RoundRecordSink?.SendCharacters([.. AllCharacters]);

            // 可供扩展
            AfterSendRoundEndData();
        }

        /// <summary>
        /// 在 <see cref="SendRoundEndData"/> 之后触发，允许子类在回合结束后进行额外的即时外发操作
        /// </summary>
        protected virtual void AfterSendRoundEndData()
        {

        }

        /// <summary>
        /// 处理角色死亡
        /// </summary>
        protected void ProcessCharacterDeath()
        {
            foreach (DeathRelation dr in _roundDeaths)
            {
                Character death = dr.Death;
                Character? killer = dr.Killer;
                Character[] assists = dr.Assists;

                if (!_isGameEnd)
                {
                    AfterDeathCalculation(death, killer, assists);
                }
            }
            _roundDeaths.Clear();
        }

        /// <summary>
        /// 将当前操作标记为失败并记录失败原因
        /// </summary>
        /// <param name="failMsg">失败原因文本</param>
        private void RecordCurrentActionFailure(string failMsg)
        {
            if (_currentAction != null)
            {
                _currentAction.IsSuccess = false;
                _currentAction.FailReason = failMsg;
                _currentAction.Messages.Add(failMsg);
            }
        }

        /// <summary>
        /// 获取角色所属队伍名（团队模式返回队伍名，其他模式返回 null；用于回合记录的角色队伍归属标记）
        /// </summary>
        /// <param name="character">角色</param>
        /// <returns>队伍名或 null</returns>
        protected virtual string? GetCharacterTeamName(Character character) => null;

        /// <summary>
        /// 生成全角色状态检查点（每个角色一条状态快照，含 HP/MP/EP、装备栏、技能状态、状态栏特效）
        /// </summary>
        /// <returns></returns>
        protected List<CharacterStateSnapshot> CreateStateCheckpoint()
        {
            List<CharacterStateSnapshot> snapshots = [];
            List<Character> characters = [.. _allCharacters.Union(_queue).Distinct()];
            foreach (Character character in characters)
            {
                CharacterStateSnapshot state = new()
                {
                    Character = character,
                    HP = character.HP,
                    MaxHP = character.MaxHP,
                    MP = character.MP,
                    MaxMP = character.MaxMP,
                    EP = character.EP,
                    HR = character.HR,
                    MR = character.MR,
                    ER = character.ER,
                    // 角色全部属性（与 Character.GetInfo() 中出现的属性一致，检查点回合完整记录）
                    Attributes = character.GetAttributeValues()
                };

                // 装备栏（物品 ID + 名字明细）
                EquipSlot slot = character.EquipSlot;
                if (slot.Weapon != null)
                {
                    state.Equipments[EquipSlotType.Weapon] = slot.Weapon.Id;
                    state.EquipmentsDetail.Add(new EquipmentStateSnapshot { Slot = EquipSlotType.Weapon, ItemId = slot.Weapon.Id, ItemName = slot.Weapon.Name, Description = slot.Weapon.Description });
                }
                if (slot.Armor != null)
                {
                    state.Equipments[EquipSlotType.Armor] = slot.Armor.Id;
                    state.EquipmentsDetail.Add(new EquipmentStateSnapshot { Slot = EquipSlotType.Armor, ItemId = slot.Armor.Id, ItemName = slot.Armor.Name, Description = slot.Armor.Description });
                }
                if (slot.Shoes != null)
                {
                    state.Equipments[EquipSlotType.Shoes] = slot.Shoes.Id;
                    state.EquipmentsDetail.Add(new EquipmentStateSnapshot { Slot = EquipSlotType.Shoes, ItemId = slot.Shoes.Id, ItemName = slot.Shoes.Name, Description = slot.Shoes.Description });
                }
                if (slot.Accessory1 != null)
                {
                    state.Equipments[EquipSlotType.Accessory1] = slot.Accessory1.Id;
                    state.EquipmentsDetail.Add(new EquipmentStateSnapshot { Slot = EquipSlotType.Accessory1, ItemId = slot.Accessory1.Id, ItemName = slot.Accessory1.Name, Description = slot.Accessory1.Description });
                }
                if (slot.Accessory2 != null)
                {
                    state.Equipments[EquipSlotType.Accessory2] = slot.Accessory2.Id;
                    state.EquipmentsDetail.Add(new EquipmentStateSnapshot { Slot = EquipSlotType.Accessory2, ItemId = slot.Accessory2.Id, ItemName = slot.Accessory2.Name, Description = slot.Accessory2.Description });
                }
                if (slot.MagicCardPack != null)
                {
                    state.Equipments[EquipSlotType.MagicCardPack] = slot.MagicCardPack.Id;
                    state.EquipmentsDetail.Add(new EquipmentStateSnapshot { Slot = EquipSlotType.MagicCardPack, ItemId = slot.MagicCardPack.Id, ItemName = slot.MagicCardPack.Name, Description = slot.MagicCardPack.Description });
                }

                // 技能状态
                foreach (Skill skill in character.Skills)
                {
                    state.Skills.Add(new SkillStateSnapshot { SkillId = skill.Id, SkillName = skill.Name, Level = skill.Level, CurrentCD = skill.CurrentCD, Description = skill.Description });
                }

                // 物品栏（背包）
                foreach (Item item in character.Items)
                {
                    state.Items.Add(new ItemStateSnapshot { ItemId = item.Id, ItemName = item.Name, Description = item.Description });
                }

                // 状态栏特效
                foreach (Effect effect in character.Effects.Where(e => e.ShowInStatusBar && e.IsInEffect))
                {
                    state.Effects.Add(new EffectStateSnapshot { EffectId = effect.Id, EffectName = effect.Name, EffectType = effect.EffectType, RemainDuration = effect.RemainDuration, RemainDurationTurn = effect.RemainDurationTurn, SourceGuid = effect.Source?.Guid ?? Guid.Empty, Description = effect.Description });
                }

                snapshots.Add(state);
            }
            return snapshots;
        }

        /// <summary>
        /// 角色行动后触发
        /// </summary>
        /// <param name="character"></param>
        /// <param name="type"></param>
        /// <returns>返回 false 结束回合</returns>
        protected virtual bool AfterCharacterAction(Character character, CharacterActionType type)
        {
            List<Character> allTeammates = GetTeammates(character);
            Character[] allEnemys = [.. _allCharacters.Union(_queue).Distinct().Where(c => c != character && !allTeammates.Contains(c) && !_eliminated.Contains(c) && c.Master != character && character.Master != c)];
            if (!allEnemys.Any(c => c.HP > 0))
            {
                return false;
            }
            return true;
        }

        /// <summary>
        /// 角色完成回合决策后触发
        /// </summary>
        /// <param name="character"></param>
        /// <param name="dp"></param>
        protected virtual void AfterCharacterDecision(Character character, DecisionPoints dp)
        {

        }

        /// <summary>
        /// 死亡结算时触发
        /// </summary>
        /// <param name="death"></param>
        /// <param name="killer"></param>
        protected virtual void OnDeathCalculation(Character death, Character killer)
        {

        }

        /// <summary>
        /// 死亡结算完成后触发
        /// </summary>
        /// <param name="death"></param>
        /// <param name="killer"></param>
        /// <param name="assists"></param>
        protected virtual void AfterDeathCalculation(Character death, Character? killer, Character[] assists)
        {
            if (_queue.All(c => IsSameFactionAs(c, killer)))
            {
                // 没有其他的角色了，游戏结束
                if (killer != null)
                {
                    WriteLine("[ " + killer + " ] 是胜利者。");
                    _queue.Remove(killer);
                    _eliminated.Add(killer);
                    OnGameEndEvent(new HookContext(this, killer));
                }
                else
                {
                    WriteLine("游戏结束。");
                }
                _isGameEnd = true;
            }
        }

        /// <summary>
        /// 获取复活时间
        /// </summary>
        /// <param name="character"></param>
        /// <param name="times"></param>
        /// <returns></returns>
        protected virtual double GetRespawnTime(Character character, int times)
        {
            EquilibriumConstant constant = GameplayEquilibriumConstant;
            _continuousKilling.TryGetValue(character, out int killStreak);
            int extraKillStreak = Math.Max(0, killStreak - 1);
            return Calculation.Round2Digits(Math.Min(constant.RespawnTimeMax,
                character.Level * constant.RespawnTimeLevelFactor
                + times * constant.RespawnTimeTimesFactor
                + extraKillStreak * constant.RespawnTimeExtraPerKillStreak));
        }

        /// <summary>
        /// 输出击杀一阶段播报（杀死了或终结了）
        /// <para>默认写入本回合的 <see cref="RoundRecord.DeathContinuousKilling"/>、当前操作消息与日志；重写可自定义或屏蔽播报，不影响已结算的金币与统计</para>
        /// </summary>
        /// <param name="context">击杀一阶段播报上下文</param>
        protected virtual void AnnounceKill(KillAnnouncementContext context)
        {
            string termination = context.IsShutdown ? CharacterSet.GetContinuousKilling(context.DeathContinuousKilling) : "";
            string msg = context.IsShutdown
                ? $"[ {context.Killer} ] 终结了 [ {context.Death} ]{(termination != "" ? " 的" + termination : "")}，获得 {context.Reward} {GameplayEquilibriumConstant.InGameCurrency}！"
                : $"[ {context.Killer} ] 杀死了 [ {context.Death} ]，获得 {context.Reward} {GameplayEquilibriumConstant.InGameCurrency}！";
            if (context.Assists.Count > 0)
            {
                msg += "助攻：[ " + string.Join(" ] / [ ", context.Assists) + " ]";
            }
            LastRound.DeathContinuousKilling.Add(msg);
            _currentAction?.Messages.Add(msg);
            WriteLine(msg);
        }

        /// <summary>
        /// 输出击杀二阶段（连杀）播报
        /// <para>默认写入本回合的 <see cref="RoundRecord.ActorContinuousKilling"/>、当前操作消息与日志；重写可自定义或屏蔽播报，不影响已结算的金币与统计</para>
        /// </summary>
        /// <param name="context">连杀播报上下文</param>
        protected virtual void AnnounceKillStreak(KillStreakAnnouncementContext context)
        {
            int kills = context.Kills;
            string continuousKilling = CharacterSet.GetContinuousKilling(kills);
            string msg = "";
            if (kills == 2 || kills == 3)
            {
                msg = "[ " + context.Killer + " ] 完成了一次" + continuousKilling + "！";
            }
            else if (kills == 4)
            {
                msg = "[ " + context.Killer + " ] 正在" + continuousKilling + "！";
            }
            else if (kills > 4 && kills < 10)
            {
                msg = "[ " + context.Killer + " ] 已经" + continuousKilling + "！";
            }
            else if (kills >= 10)
            {
                msg = "[ " + context.Killer + " ] 已经" + continuousKilling + "，拜托谁去杀了他吧！！！";
            }
            if (msg != "")
            {
                LastRound.ActorContinuousKilling.Add(msg);
                _currentAction?.Messages.Add(msg);
                WriteLine(msg);
            }
        }

        /// <summary>
        /// 输出第一滴血播报
        /// <para>默认写入本回合的 <see cref="RoundRecord.ActorContinuousKilling"/>、当前操作消息与日志；重写可自定义或屏蔽播报，不影响已结算的金币与统计</para>
        /// </summary>
        /// <param name="context">第一滴血播报上下文</param>
        protected virtual void AnnounceFirstBlood(FirstBloodAnnouncementContext context)
        {
            string msg = $"[ {context.Killer} ] 拿下了第一滴血！额外奖励 {context.Bonus} {GameplayEquilibriumConstant.InGameCurrency}！！";
            LastRound.ActorContinuousKilling.Add(msg);
            _currentAction?.Messages.Add(msg);
            WriteLine(msg);
        }

        /// <summary>
        /// 输出击杀队友（反补）播报
        /// <para>默认写入本回合的 <see cref="RoundRecord.DeathContinuousKilling"/>、当前操作消息与日志；重写可自定义或屏蔽播报，不影响已结算的惩罚与统计</para>
        /// </summary>
        /// <param name="context">击杀队友播报上下文</param>
        protected virtual void AnnounceTeammateKill(TeammateKillAnnouncementContext context)
        {
            string msg = $"[ {context.Killer} ] 反补了 [ {context.Death} ]！[ {context.Killer} ] 受到了击杀队友惩罚，扣除 {context.Penalty} {GameplayEquilibriumConstant.InGameCurrency}并且当前连杀计数减少一次！！";
            LastRound.DeathContinuousKilling.Add(msg);
            _currentAction?.Messages.Add(msg);
            WriteLine(msg);
        }

        /// <summary>
        /// 回合开始前触发
        /// </summary>
        /// <returns></returns>
        protected virtual bool BeforeTurn(Character character)
        {
            return true;
        }

        /// <summary>
        /// 回合结束后触发
        /// </summary>
        /// <returns></returns>
        protected virtual void AfterTurn(Character character)
        {

        }

        #endregion

        #region 回合内-结算

        /// <summary>
        /// 取用本次伤害结算共用的上下文实例<para/>
        /// 仅当既有快照确实属于同一组 actor/enemy 时才复用，否则重建。
        /// 调用方可能以同一份 <see cref="DamageCalculationOptions"/> 依次对多个目标结算
        /// （例如 <see cref="Entity.NormalAttack"/> 的群攻循环），若不加校验，
        /// 后续目标会复用到前一个目标的上下文，使钩子观察到错误的 <see cref="DamageContext.Enemy"/>。
        /// </summary>
        private DamageContext GetDamageContext(DamageCalculationOptions options, Character actor, Character enemy)
        {
            DamageContext ctx;
            if (options.Context is DamageContext existing && ReferenceEquals(existing.Trigger, actor) && ReferenceEquals(existing.Enemy, enemy))
            {
                ctx = existing;
            }
            else
            {
                ctx = options.Context = new DamageContext(this, actor, enemy)
                {
                    NestedDepth = Math.Max(0, _damageNestingDepth - 1)
                };
            }
            // 应用阶段完成前，复用的快照不应保留上一次结算的拆解结果
            ctx.Record = null;
            // 复用同一结算快照时按当前选项刷新来源字段，避免跨目标或嵌套结算保留旧值
            FillDamageSource(ctx, options);
            return ctx;
        }

        /// <summary>
        /// 对敌人造成伤害
        /// </summary>
        /// <param name="actor"></param>
        /// <param name="enemy"></param>
        /// <param name="damage"></param>
        /// <param name="isNormalAttack"></param>
        /// <param name="damageType"></param>
        /// <param name="magicType"></param>
        /// <param name="damageResult"></param>
        /// <param name="options"></param>
        public void DamageToEnemy(Character actor, Character enemy, double damage, bool isNormalAttack, DamageType damageType = DamageType.Physical, MagicType magicType = MagicType.None, DamageResult damageResult = DamageResult.Normal, DamageCalculationOptions? options = null)
        {
            using DamageNestingScope damageNesting = EnterDamageNesting();
            // 如果敌人在结算伤害之前就已经死亡，将不会继续下去
            if (enemy.HP <= 0)
            {
                return;
            }

            // 伤害不应小于0
            if (damage < 0)
            {
                damage = 0;
            }

            // 不管有没有暴击，都尝试往回合记录中添加目标，不暴击时不会修改原先值
            if (!LastRound.IsCritical.TryAdd(enemy, damageResult == DamageResult.Critical) && damageResult == DamageResult.Critical)
            {
                // 暴击了修改目标对应的值为 true
                LastRound.IsCritical[enemy] = true;
            }
            if (_currentAction != null && !_currentAction.IsCritical.TryAdd(enemy, damageResult == DamageResult.Critical) && damageResult == DamageResult.Critical)
            {
                _currentAction.IsCritical[enemy] = true;
            }

            bool isEvaded = damageResult == DamageResult.Evaded;
            options ??= new(actor);
            if (options.ExpectedDamage == 0) options.ExpectedDamage = damage;

            Dictionary<Effect, double> totalDamageBonus = [];
            // 复用伤害计算阶段建立的快照（未经过计算时新建），使应用阶段与计算阶段观察同一份持续更新的上下文
            DamageContext ctx = GetDamageContext(options, actor, enemy);
            ctx.NestedDepth = Math.Max(0, _damageNestingDepth - 1);
            ctx.Damage = damage;
            ctx.IsNormalAttack = isNormalAttack;
            ctx.DamageType = damageType;
            ctx.MagicType = magicType;
            ctx.DamageResult = damageResult;
            ctx.IsEvaded = isEvaded;
            Dictionary<Effect, double> afterDamageBonusCoefficients = [];
            if (options.TriggerEffects)
            {
                // 真实伤害跳过伤害加成区间
                if (damageType != DamageType.True)
                {
                    ctx.TotalDamageBonus = totalDamageBonus;
                    (damageResult, afterDamageBonusCoefficients) = TriggerAlterActualDamageAfterCalculation(actor, enemy, ctx, damageResult, damage);
                    damage += totalDamageBonus.Sum(kv => kv.Value);
                    ctx.Damage = damage;
                    ctx.DamageResult = damageResult;
                }
                else
                {
                    damageResult = TriggerBeforeApplyTrueDamage(actor, enemy, ctx, damageResult);
                    ctx.DamageResult = damageResult;
                }
            }
            options.AfterDamageBonus = totalDamageBonus;
            options.AfterDamageBonusCoefficients = afterDamageBonusCoefficients;

            // 魔法效能乘区
            if (options.IsMagicSkill)
            {
                options.MagicEfficacyDamage = damage * (options.MagicEfficacy - 1);
                damage *= options.MagicEfficacy;
            }

            options.FinalDamage = damage;
            double actualDamage = damage;
            ctx.Damage = damage;

            // 闪避了就没伤害了
            if (damageResult != DamageResult.Evaded)
            {
                // 开始计算伤害免疫
                bool isImmune = false;
                // 真实伤害或者指定无视免疫则跳过免疫检定
                if (damageType != DamageType.True && !options.IgnoreImmune)
                {
                    // 此变量为是否无视免疫
                    bool ignore = false;
                    // 技能免疫无法免疫普通攻击，但是魔法免疫和物理免疫可以
                    isImmune = (enemy.ImmuneType & ImmuneType.All) == ImmuneType.All ||
                        (!isNormalAttack && (enemy.ImmuneType & ImmuneType.Skilled) == ImmuneType.Skilled) ||
                        (damageType == DamageType.Physical && (enemy.ImmuneType & ImmuneType.Physical) == ImmuneType.Physical) ||
                        (damageType == DamageType.Magical && (enemy.ImmuneType & ImmuneType.Magical) == ImmuneType.Magical);
                    if (isImmune)
                    {
                        if (isNormalAttack)
                        {
                            if (actor.NormalAttack.IgnoreImmune == ImmuneType.All ||
                                (damageType == DamageType.Physical && actor.NormalAttack.IgnoreImmune == ImmuneType.Physical) ||
                                (damageType == DamageType.Magical && actor.NormalAttack.IgnoreImmune == ImmuneType.Magical))
                            {
                                ignore = true;
                            }
                        }
                        // 普攻固有无视免疫与特效意见是并列关系，取或而非覆盖
                        ignore |= TriggerOnDamageImmuneCheck(actor, enemy, ctx);
                    }

                    if (ignore)
                    {
                        // 无视免疫
                        isImmune = false;
                    }

                    if (isImmune)
                    {
                        // 免疫
                        damageResult = DamageResult.Immune;
                        LastRound.IsImmune[enemy] = true;
                        _currentAction?.IsImmune[enemy] = true;
                        WriteLine($"[ {enemy} ] 免疫了此伤害！");
                        actualDamage = 0;
                    }
                }

                // 继续计算伤害
                if (!isImmune)
                {
                    if (damage < 0) damage = 0;

                    string damageTypeString = CharacterSet.GetDamageTypeName(damageType, magicType);
                    string shieldMsg = "";

                    // 真实伤害或指定跳过护盾结算则跳过护盾结算
                    if (damageType != DamageType.True && options.CalculateShield)
                    {
                        // 在护盾结算前，特效可以有自己的逻辑
                        bool change = false;
                        ShieldContext beforeShieldCtx = new(this, enemy, actor) { DamageType = damageType, MagicType = magicType, Damage = damage, Message = shieldMsg };
                        FillDamageSource(beforeShieldCtx, options, isNormalAttack);
                        foreach (Effect effect in EffectsOf(actor, enemy))
                        {
                            FireEffect(effect, nameof(Effect.BeforeShieldCalculation), e =>
                            {
                                BeforeShieldCalculationResult result = e.BeforeShieldCalculation(beforeShieldCtx);
                                if (result.SkipShield) change = true;
                                if (result.Message != null) shieldMsg = result.Message;
                                if (result.DamageReduce != 0)
                                {
                                    actualDamage -= result.DamageReduce;
                                    if (actualDamage < 0) actualDamage = 0;
                                }
                            }, enemy, actor);
                        }

                        // 检查护盾
                        if (!change)
                        {
                            double remain = actualDamage;

                            // 检查特效护盾
                            List<Effect> effects = [.. enemy.Shield.ShieldOfEffects.Keys.OrderByDescending(e => e.Priority)];
                            foreach (Effect effect in effects)
                            {
                                ShieldOfEffect soe = enemy.Shield.ShieldOfEffects[effect];
                                bool checkType = false;
                                switch (damageType)
                                {
                                    case DamageType.Physical:
                                        checkType = soe.ShieldType == ShieldType.Physical || soe.ShieldType == ShieldType.Mix;
                                        break;
                                    case DamageType.Magical:
                                        checkType = (soe.ShieldType == ShieldType.Magical && soe.MagicType == magicType) || soe.ShieldType == ShieldType.Mix;
                                        break;
                                    default:
                                        break;
                                }
                                if (checkType && soe.Shield > 0)
                                {
                                    double effectShield = soe.Shield;
                                    // 判断护盾余额
                                    if (enemy.Shield.CalculateShieldOfEffect(effect, remain) > 0)
                                    {
                                        WriteLine($"[ {enemy} ] 发动了 [ {effect.Skill.Name} ] 的护盾效果，抵消了 {remain:0.##} 点{damageTypeString}！");
                                        remain = 0;
                                    }
                                    else
                                    {
                                        WriteLine($"[ {enemy} ] 发动了 [ {effect.Skill.Name} ] 的护盾效果，抵消了 {effectShield:0.##} 点{damageTypeString}，护盾已破碎！");
                                        remain -= effectShield;
                                        ShieldContext effectBrokenCtx = new(this, enemy, actor) { ShieldEffect = effect, OverFlowing = remain };
                                        FillDamageSource(effectBrokenCtx, options, isNormalAttack);
                                        remain = TriggerOnShieldBroken(actor, enemy, effectBrokenCtx, remain);
                                    }
                                    if (remain <= 0)
                                    {
                                        ShieldContext effectNeutralizedCtx = new(this, enemy, actor) { DamageType = damageType, MagicType = magicType, Damage = damage, ShieldType = ShieldType.Effect };
                                        FillDamageSource(effectNeutralizedCtx, options, isNormalAttack);
                                        TriggerOnShieldNeutralizeDamage(actor, enemy, effectNeutralizedCtx);
                                        break;
                                    }
                                }
                            }

                            // 如果伤害仍然大于0，继续检查护盾
                            if (remain > 0)
                            {
                                // 检查指定类型的护盾值
                                bool isMagicDamage = damageType == DamageType.Magical;
                                double shield = enemy.Shield[isMagicDamage, magicType];
                                if (shield > 0)
                                {
                                    shield -= remain;
                                    string shieldTypeString = isMagicDamage ? "魔法" : "物理";
                                    ShieldType shieldType = isMagicDamage ? ShieldType.Magical : ShieldType.Physical;
                                    if (shield > 0)
                                    {
                                        WriteLine($"[ {enemy} ] 的{shieldTypeString}护盾抵消了 {remain:0.##} 点{damageTypeString}！");
                                        enemy.Shield[isMagicDamage, magicType] -= remain;
                                        remain = 0;
                                        ShieldContext typedNeutralizedCtx = new(this, enemy, actor) { DamageType = damageType, MagicType = magicType, Damage = damage, ShieldType = shieldType };
                                        FillDamageSource(typedNeutralizedCtx, options, isNormalAttack);
                                        TriggerOnShieldNeutralizeDamage(actor, enemy, typedNeutralizedCtx);
                                    }
                                    else
                                    {
                                        WriteLine($"[ {enemy} ] 的{shieldTypeString}护盾抵消了 {enemy.Shield[isMagicDamage, magicType]:0.##} 点{damageTypeString}并破碎！");
                                        remain -= enemy.Shield[isMagicDamage, magicType];
                                        enemy.Shield[isMagicDamage, magicType] = 0;
                                        if (isMagicDamage && enemy.Shield.TotalMagical <= 0 || !isMagicDamage && enemy.Shield.TotalPhysical <= 0)
                                        {
                                            ShieldContext typedBrokenCtx = new(this, enemy, actor) { ShieldType = shieldType, OverFlowing = remain };
                                            FillDamageSource(typedBrokenCtx, options, isNormalAttack);
                                            remain = TriggerOnShieldBroken(actor, enemy, typedBrokenCtx, remain);
                                        }
                                    }
                                }

                                // 检查混合护盾
                                if (remain > 0 && enemy.Shield.TotalMix > 0)
                                {
                                    shield = enemy.Shield.TotalMix;
                                    shield -= remain;
                                    if (shield > 0)
                                    {
                                        WriteLine($"[ {enemy} ] 的混合护盾抵消了 {remain:0.##} 点{damageTypeString}！");
                                        enemy.Shield.Mix -= remain;
                                        remain = 0;
                                        ShieldContext mixNeutralizedCtx = new(this, enemy, actor) { DamageType = damageType, MagicType = magicType, Damage = damage, ShieldType = ShieldType.Mix };
                                        FillDamageSource(mixNeutralizedCtx, options, isNormalAttack);
                                        TriggerOnShieldNeutralizeDamage(actor, enemy, mixNeutralizedCtx);
                                    }
                                    else
                                    {
                                        WriteLine($"[ {enemy} ] 的混合护盾抵消了 {enemy.Shield.TotalMix:0.##} 点{damageTypeString}并破碎！");
                                        remain -= enemy.Shield.TotalMix;
                                        enemy.Shield.Mix = 0;
                                        ShieldContext mixBrokenCtx = new(this, enemy, actor) { ShieldType = ShieldType.Mix, OverFlowing = remain };
                                        FillDamageSource(mixBrokenCtx, options, isNormalAttack);
                                        remain = TriggerOnShieldBroken(actor, enemy, mixBrokenCtx, remain);
                                    }
                                }
                            }

                            actualDamage = remain;
                        }

                        // 统计护盾
                        if (damage > actualDamage)
                        {
                            Character statsCharacter = actor;
                            if (statsCharacter.Master != null)
                            {
                                statsCharacter = statsCharacter.Master;
                            }
                            if (_stats.TryGetValue(statsCharacter, out CharacterStatistics? stats) && stats != null)
                            {
                                stats.TotalShield += damage - actualDamage;
                            }
                            options.ShieldReduction += damage - actualDamage;
                        }
                    }

                    options.ActualDamage = actualDamage;
                    enemy.HP -= actualDamage;
                    string strDamageMessage = $"[ {enemy} ] 受到了 {actualDamage:0.##} 点{damageTypeString}！{shieldMsg}";
                    DamageContext applyDamageCtx = new(this, enemy, actor)
                    {
                        NestedDepth = ctx.NestedDepth,
                        Damage = damage,
                        ActualDamage = actualDamage,
                        IsNormalAttack = isNormalAttack,
                        DamageType = damageType,
                        MagicType = magicType,
                        DamageResult = damageResult,
                        ShieldMessage = shieldMsg,
                        OriginalMessage = strDamageMessage
                    };
                    FillDamageSource(applyDamageCtx, options);
                    TriggerOnApplyDamage(actor, enemy, applyDamageCtx);
                    strDamageMessage = applyDamageCtx.OriginalMessage;
                    if (IsDebug)
                    {
                        string strBeforeBonus = FormatDamageBonus(options.BeforeDamageBonus, options.BeforeDamageBonusCoefficients);
                        string strDefenseReduction = options.PercentageDefenseReduction == 0 ? "" : ($"{(options.PercentageDefenseReduction >= 0 ? " - " : " + ")}{Math.Abs(options.PercentageDefenseReduction):0.##}（减伤：{options.PercentageDefenseReductionRate * 100:0.##}%）");
                        string strFixedDefenseReduction = options.FixedDefenseReduction == 0 ? "" : ($"{(options.FixedDefenseReduction >= 0 ? " - " : " + ")}{Math.Abs(options.FixedDefenseReduction):0.##}（固定减伤）");
                        string strCriticalDamage = options.CriticalDamage == 0 ? "" : ($"{(options.CriticalDamage >= 0 ? " + " : " - ")}{Math.Abs(options.CriticalDamage):0.##}（暴击：{options.CriticalMultiplier * 100:0.##}%）");
                        string strAfterBonus = FormatDamageBonus(options.AfterDamageBonus, options.AfterDamageBonusCoefficients);
                        string strMagicEfficacyDamage = options.MagicEfficacyDamage == 0 ? "" : ($"{(options.MagicEfficacyDamage >= 0 ? " + " : " - ")}{Math.Abs(options.MagicEfficacyDamage):0.##}（魔法效能：{options.MagicEfficacy * 100:0.##}%）");
                        string strShieldReduction = options.ShieldReduction == 0 ? "" : ($"{(options.ShieldReduction >= 0 ? " - " : " + ")}{Math.Abs(options.ShieldReduction):0.##}（护盾）");
                        strDamageMessage += $"【{options.ExpectedDamage:0.##}（基础）{strBeforeBonus}{strDefenseReduction}{strFixedDefenseReduction}{strCriticalDamage}{strAfterBonus}{strMagicEfficacyDamage}{strShieldReduction} = {options.ActualDamage:0.##} 点{damageTypeString}】";
                    }
                    WriteLine(strDamageMessage);

                    // 生命偷取
                    double steal = actualDamage * actor.Lifesteal;
                    LifestealContext lifestealCtx = new(this, actor, enemy)
                    {
                        Damage = damage,
                        Steal = steal,
                        SourceSkill = options.Skill,
                        SourceItem = options.SourceItem ?? options.Skill?.Item,
                        SourceEffect = options.SourceEffect,
                        IsNormalAttack = isNormalAttack,
                        DamageType = damageType,
                        MagicType = magicType
                    };
                    bool allowSteal = TriggerBeforeLifesteal(actor, enemy, lifestealCtx);
                    if (allowSteal)
                    {
                        HealToTarget(actor, actor, steal, false, true, null, HealSourceKind.Lifesteal, null);
                        TriggerAfterLifesteal(actor, enemy, lifestealCtx);
                    }

                    // 造成伤害和受伤都可以获得能量。护盾抵消的伤害不算
                    double ep = GetEP(actualDamage, GameplayEquilibriumConstant.DamageGetEPFactor, GameplayEquilibriumConstant.DamageGetEPMax);
                    if (ep > 0)
                    {
                        ctx.BaseEP = ep;
                        ctx.ActualDamage = actualDamage;
                        TriggerAlterEPAfterDamage(actor, enemy, ctx);
                        ep = ctx.BaseEP;
                        actor.EP += ep;
                    }
                    ep = GetEP(actualDamage, GameplayEquilibriumConstant.TakenDamageGetEPFactor, GameplayEquilibriumConstant.TakenDamageGetEPMax);
                    if (ep > 0)
                    {
                        // 受击者视角：Actor 为受击者，此为既有语义（模组据此判定归属），不并入共用快照
                        DamageContext enemyEPCtx = new(this, enemy, actor)
                        {
                            NestedDepth = ctx.NestedDepth,
                            BaseEP = ep,
                            Damage = ctx.Damage,
                            ActualDamage = actualDamage,
                            IsNormalAttack = isNormalAttack,
                            DamageType = damageType,
                            MagicType = magicType,
                            DamageResult = damageResult
                        };
                        FillDamageSource(enemyEPCtx, options);
                        TriggerAlterEPAfterGetDamage(actor, enemy, enemyEPCtx);
                        ep = enemyEPCtx.BaseEP;
                        enemy.EP += ep;
                    }

                    // 统计伤害
                    CalculateCharacterDamageStatistics(actor, enemy, damage, damageType, actualDamage);

                    // 计算助攻
                    if (actor != enemy && !IsTeammate(actor, enemy))
                    {
                        Character a = actor, e = enemy;
                        if (a.Master != null)
                        {
                            a = a.Master;
                        }
                        if (e.Master != null)
                        {
                            e = e.Master;
                        }
                        if (a != e)
                        {
                            _assistDetail[a][e, TotalTime] += damage;
                        }
                    }
                }
            }
            else
            {
                LastRound.IsEvaded[enemy] = true;
                _currentAction?.IsEvaded[enemy] = true;
                actualDamage = 0;
            }

            // 记录受击者最近一次有效伤害，供死亡上下文回填致死来源
            if (actualDamage > 0)
            {
                _lastEffectiveDamages[enemy] = new KillingBlow(actor, options.Skill, options.SourceItem ?? options.Skill?.Item, options.SourceEffect, damageType, magicType, actualDamage, isNormalAttack);
            }

            // 记录本次伤害检定的骰子值
            LastRound.Dice[enemy] = ctx.Dice;
            _currentAction?.Dice[enemy] = ctx.Dice;

            DamageRecord damageRecord = options.GetDamageRecord(damageType, damageResult);
            ctx.Record = damageRecord;

            DamageContext damageEventCtx = new(this, actor, enemy)
            {
                NestedDepth = ctx.NestedDepth,
                Record = damageRecord,
                Damage = damage,
                ActualDamage = actualDamage,
                IsNormalAttack = isNormalAttack,
                DamageType = damageType,
                MagicType = magicType,
                DamageResult = damageResult
            };
            FillDamageSource(damageEventCtx, options);
            OnDamageToEnemyEvent(damageEventCtx);

            if (options.TriggerEffects)
            {
                ctx.Damage = damage;
                ctx.ActualDamage = actualDamage;
                ctx.IsNormalAttack = isNormalAttack;
                ctx.DamageType = damageType;
                ctx.MagicType = magicType;
                ctx.DamageResult = damageResult;
                TriggerAfterDamageCalculation(actor, enemy, ctx);
            }

            if (enemy.HP <= 0 && !_eliminated.Contains(enemy) && !_respawnCountdown.ContainsKey(enemy))
            {
                LastRound.HasKill = true;
                DeathCalculation(actor, enemy);
            }
        }

        /// <summary>
        /// 格式化调试日志中的特效增减加数；按百分比返回的加数附带系数
        /// </summary>
        /// <param name="bonuses">特效实际增减金额</param>
        /// <param name="coefficients">特效返回的百分比系数</param>
        /// <returns>拼接后的日志文本</returns>
        private static string FormatDamageBonus(Dictionary<Effect, double> bonuses, Dictionary<Effect, double> coefficients)
        {
            return string.Join("", bonuses.Select(kv =>
            {
                string label = coefficients.TryGetValue(kv.Key, out double coefficient)
                    ? $"{kv.Key.Name}：{coefficient * 100:0.##}%"
                    : kv.Key.Name;
                return $"{(kv.Value >= 0 ? " + " : " - ")}{Math.Abs(kv.Value):0.##}（{label}）";
            }));
        }

        /// <summary>
        /// 死亡结算
        /// </summary>
        /// <param name="killer"></param>
        /// <param name="death"></param>
        public void DeathCalculation(Character killer, Character death)
        {
            RecordChainAssistBeforeKill(killer);
            DeathRelation dr = new(death, killer);
            _roundDeaths.Add(dr);

            if (killer == death)
            {
                if (killer.Master is null)
                {
                    _stats[death].Deaths += 1;
                }
                WriteLine($"[ {death} ] 自杀了！");
                DealWithCharacterDied(killer, death, []);
                return;
            }

            if (killer.Master != null)
            {
                killer = killer.Master;
            }

            if (IsTeammate(killer, death))
            {
                DeathCalculationByTeammate(killer, death);
                return;
            }

            if (death.Master != null)
            {
                DealWithCharacterDied(killer, death, []);
                return;
            }

            if (!_continuousKilling.TryAdd(killer, 1)) _continuousKilling[killer] += 1;
            if (!_maxContinuousKilling.TryAdd(killer, 1) && _continuousKilling[killer] > _maxContinuousKilling[killer])
            {
                _maxContinuousKilling[killer] = _continuousKilling[killer];
            }
            _stats[killer].Kills += 1;
            _stats[death].Deaths += 1;

            EquilibriumConstant constant = GameplayEquilibriumConstant;
            // 基础击杀奖励
            int money = constant.KillRewardBase;

            // 按伤害比分配金钱 只有在配置的伤害助攻时间内造成的伤害才能参与
            // 非伤害类型辅助也能在配置的辅助时间内参与助攻
            Character[] assists = [.. _assistDetail.Keys.Where(c => c != death &&
                ((TotalTime - _assistDetail[c].GetLastTime(death) <= constant.AssistDamageWindow) || (TotalTime - _assistDetail[c].GetNotDamageAssistLastTime(killer) <= constant.AssistNonDamageWindow)))];

            // 获取队友列表
            Character[] teammates = [.. GetTeammates(killer)];

            // 获取贡献百分比 以伤害为主，非伤害助攻贡献不足配置下限的按下限计算
            double minPercentage = constant.AssistMinContribution;
            Dictionary<Character, double> assistPercentage = _assistDetail.Keys.Where(assists.Contains).ToDictionary(c => c,
                c => _assistDetail[c].GetPercentage(death) < minPercentage &&
                TotalTime - _assistDetail[c].GetNotDamageAssistLastTime(killer) <= constant.AssistNonDamageWindow ? minPercentage : _assistDetail[c].GetPercentage(death));
            double totalDamagePercentage = assistPercentage.Values.Sum();
            if (totalDamagePercentage < 1)
            {
                // 归一化
                foreach (Character assist in assistPercentage.Keys)
                {
                    if (totalDamagePercentage == 0) break;
                    assistPercentage[assist] /= totalDamagePercentage;
                }
                totalDamagePercentage = assistPercentage.Values.Sum();
                if (totalDamagePercentage == 0) totalDamagePercentage = 1;
            }

            // 如果算上助攻者总伤害贡献超过了100%，则会超过基础击杀奖励。防止刷伤害要设置金钱上限
            int totalMoney = Math.Min(Convert.ToInt32(money * totalDamagePercentage), constant.KillRewardTotalMax);

            // 等级差和经济差补偿 d = death, koa = killer or assist
            int calDiff(Character d, Character koa)
            {
                int moreMoney = 0;
                int levelDiff = d.Level - koa.Level;
                if (levelDiff > 0)
                {
                    moreMoney += levelDiff * constant.LevelDifferenceRewardPerLevel;
                }
                if (_earnedMoney.TryGetValue(d, out int deathMoney))
                {
                    int moneyDiff = deathMoney;
                    if (_earnedMoney.TryGetValue(koa, out int killerMoney))
                    {
                        moneyDiff = deathMoney - killerMoney;
                    }
                    if (moneyDiff > 0)
                    {
                        moreMoney += (int)Math.Min(moneyDiff * constant.EarnedMoneyDifferenceRewardRate, constant.EarnedMoneyDifferenceRewardMax);
                    }
                }
                return moreMoney;
            }

            // 分配金钱和累计助攻
            foreach (Character assist in assistPercentage.Keys)
            {
                int cmoney = Convert.ToInt32(assistPercentage[assist] / totalDamagePercentage * totalMoney);
                if (cmoney > constant.AssistRewardMax) cmoney = constant.AssistRewardMax;
                if (assist != killer)
                {
                    // 助攻者的等级差和经济差补偿
                    cmoney += calDiff(death, assist);
                    if (!_earnedMoney.TryAdd(assist, cmoney)) _earnedMoney[assist] += cmoney;
                    assist.User.Inventory.Credits += cmoney;
                    if (teammates.Length == 0 || (teammates.Length > 0 && teammates.Contains(assist)))
                    {
                        _stats[assist].Assists += 1;
                    }
                    if (!LastRound.Assists.Contains(assist)) LastRound.Assists.Add(assist);
                }
                else
                {
                    money = cmoney;
                }
            }

            // 击杀者的等级差和经济差补偿
            money += calDiff(death, killer);

            // 终结击杀的奖励仍然是全额的
            bool isShutdown = _continuousKilling.TryGetValue(death, out int deathContinuousKilling) && deathContinuousKilling > 1;
            if (isShutdown)
            {
                money += (deathContinuousKilling + 1) * constant.ShutdownRewardPerStreak;
            }
            Character[] otherAssists = [.. assists.Where(c => c != killer)];
            AnnounceKill(new KillAnnouncementContext(killer, death, otherAssists, money, isShutdown, isShutdown ? deathContinuousKilling : 0));
            dr.Assists = assists;

            if (FirstKiller is null)
            {
                FirstKiller = killer;
                _stats[killer].FirstKills += 1;
                _stats[death].FirstDeaths += 1;
                int firstBloodBonus = constant.FirstBloodBonus;
                money += firstBloodBonus;
                AnnounceFirstBlood(new FirstBloodAnnouncementContext(killer, death, firstBloodBonus));
            }

            if (!_earnedMoney.TryAdd(killer, money)) _earnedMoney[killer] += money;
            killer.User.Inventory.Credits += money;

            int kills = _continuousKilling[killer];
            if (kills > 1)
            {
                AnnounceKillStreak(new KillStreakAnnouncementContext(killer, kills));
            }

            DealWithCharacterDied(killer, death, assists);
        }

        /// <summary>
        /// 死亡结算，击杀队友的情况
        /// </summary>
        /// <param name="killer"></param>
        /// <param name="death"></param>
        /// <returns></returns>
        public void DeathCalculationByTeammate(Character killer, Character death)
        {
            DeathContext deathCtx = new(this, death, killer)
            {
                DeathGrid = _map?.GetCharacterCurrentGrid(death),
                DeathTime = TotalTime,
                KillingBlow = GetLastKillingBlow(death)
            };
            if (!OnDeathCalculationByTeammateEvent(deathCtx))
            {
                return;
            }

            if (death.Master is null)
            {
                _stats[death].Deaths += 1;
                int penalty = GameplayEquilibriumConstant.TeammateKillPenalty;
                if (!_earnedMoney.TryAdd(killer, -penalty))
                {
                    _earnedMoney[killer] -= penalty;
                }
                double credits = killer.User.Inventory.Credits;
                if (credits > 0)
                {
                    killer.User.Inventory.Credits = Math.Max(0, credits - penalty);
                }
                if (_continuousKilling.TryGetValue(killer, out int times) && times > 0)
                {
                    _continuousKilling[killer] -= 1;
                }
                AnnounceTeammateKill(new TeammateKillAnnouncementContext(killer, death, penalty));
            }

            DealWithCharacterDied(killer, death, []);
        }

        /// <summary>
        /// 治疗一个目标
        /// </summary>
        /// <param name="actor"></param>
        /// <param name="target"></param>
        /// <param name="heal"></param>
        /// <param name="canRespawn"></param>
        /// <param name="triggerEffects"></param>
        /// <param name="skill"></param>
        public void HealToTarget(Character actor, Character target, double heal, bool canRespawn = false, bool triggerEffects = true, Skill? skill = null)
        {
            HealToTarget(actor, target, heal, canRespawn, triggerEffects, skill, HealSourceKind.Unknown, null);
        }

        /// <summary>
        /// 治疗一个目标并指定来源分类与来源特效
        /// <para>供队列内部（如生命偷取）与特效入口传递治疗来源；公开调用方使用不带来源参数的入口</para>
        /// </summary>
        /// <param name="actor"></param>
        /// <param name="target"></param>
        /// <param name="heal"></param>
        /// <param name="canRespawn"></param>
        /// <param name="triggerEffects"></param>
        /// <param name="skill"></param>
        /// <param name="sourceKind"></param>
        /// <param name="sourceEffect"></param>
        internal void HealToTarget(Character actor, Character target, double heal, bool canRespawn, bool triggerEffects, Skill? skill, HealSourceKind sourceKind, Effect? sourceEffect)
        {
            // 死人怎么能对自己治疗呢？
            if (actor.HP <= 0)
            {
                return;
            }

            if (target.HP == target.MaxHP)
            {
                return;
            }

            bool isDead = target.HP <= 0;
            HealSourceKind resolvedKind = ResolveHealSourceKind(skill, sourceKind, sourceEffect, isDead && canRespawn);
            HealContext healCtx = new(this, actor, target)
            {
                Heal = heal,
                CanRespawn = canRespawn,
                SourceSkill = skill,
                SourceItem = skill?.Item,
                SourceEffect = sourceEffect,
                SourceKind = resolvedKind
            };
            bool allowHealing = TriggerBeforeHealToTarget(actor, target, healCtx);

            if (!allowHealing)
            {
                return;
            }

            List<string> healStrings = [];
            healStrings.Add($"{heal:0.##}（{(skill is null ? $"生命偷取：{actor.Lifesteal * 100:0.##}%" : skill.Name)}）");

            if (triggerEffects)
            {
                Dictionary<Effect, double> totalHealBonus = [];
                // 复用 healCtx，使「修改治疗值」钩子能观察到「取消治疗」钩子对上下文的写入
                healCtx.TotalHealBonus = totalHealBonus;
                canRespawn = TriggerAlterHealValueBeforeHealToTarget(actor, target, healCtx, healStrings, canRespawn);
                heal += totalHealBonus.Sum(kv => kv.Value);
            }

            if (skill != null && skill.MagicBottleneck > 0)
            {
                double efficacyHeal = heal * (skill.MagicEfficacy - 1);
                heal *= skill.MagicEfficacy;
                healStrings.Add($"{(efficacyHeal >= 0 ? " + " : " - ")}{Math.Abs(efficacyHeal):0.##}（魔法效能：{skill.MagicEfficacy * 100:0.##}%）");
            }

            healStrings.Add($" = {heal:0.##} 点生命值");
            string healString = "";
            if (!IsDebug) healStrings.Clear();
            else healString = $"【{string.Join("", healStrings)}】";

            if (target.HP > 0 || (isDead && canRespawn))
            {
                // 用于数据统计，不能是全额，溢出的部分需要扣除
                if (target.HP + heal > target.MaxHP)
                {
                    heal = target.MaxHP - target.HP;
                }
                target.HP += heal;
                if (!LastRound.Heals.TryAdd(target, heal))
                {
                    LastRound.Heals[target] += heal;
                }
                if (_currentAction != null && !_currentAction.Heals.TryAdd(target, heal))
                {
                    _currentAction.Heals[target] += heal;
                }
            }

            if (heal <= 0 || heal.ToString("0.##") == "0")
            {
                return;
            }

            bool isRespawn = isDead && canRespawn;
            if (isRespawn)
            {
                if (target != actor)
                {
                    WriteLine($"[ {target} ] 被 [ {actor} ] 复苏了，并回复了 {heal:0.##} 点生命值！！{healString}");
                }
                else
                {
                    WriteLine($"[ {target} ] 复苏了，并回复了 {heal:0.##} 点生命值！！{healString}");
                }
                double hp = target.HP;
                double mp = target.MP;
                SetCharacterRespawn(target);
                target.HP = hp;
                target.MP = mp;
            }
            else
            {
                WriteLine($"[ {target} ] 回复了 {heal:0.##} 点生命值！{healString}");
            }

            // 添加助攻
            SetNotDamageAssistTime(actor, target);

            // 统计数据
            Character statsCharacter = actor;
            if (statsCharacter.Master != null)
            {
                statsCharacter = statsCharacter.Master;
            }
            if (_stats.TryGetValue(statsCharacter, out CharacterStatistics? stats) && stats != null)
            {
                stats.TotalHeal += heal;
            }

            OnHealToTargetEvent(new HealContext(this, actor, target)
            {
                Heal = heal,
                IsRespawn = isRespawn,
                SourceSkill = skill,
                SourceItem = skill?.Item,
                SourceEffect = sourceEffect,
                SourceKind = ResolveHealSourceKind(skill, sourceKind, sourceEffect, isRespawn)
            });
        }

        /// <summary>
        /// 对目标造成生命流失
        /// </summary>
        /// <param name="killer">击杀归属者（实际致死时用于死亡结算与击杀奖励）</param>
        /// <param name="target">目标</param>
        /// <param name="loss">期望流失的生命值</param>
        /// <param name="canKill">是否允许因此死亡；false 时生命值最低保留 1</param>
        /// <param name="skill">来源技能，用于统计与死亡上下文</param>
        /// <returns>实际流失的生命值（不超过目标可流失的生命值）</returns>
        public double LifeLossToTarget(Character killer, Character target, double loss, bool canKill = true, Skill? skill = null)
        {
            return LifeLossToTarget(killer, target, loss, canKill, skill, null);
        }

        /// <summary>
        /// 对目标造成生命流失并指定来源特效
        /// <para>供特效入口传递来源；公开调用方使用不带来源特效的入口</para>
        /// </summary>
        /// <param name="killer">击杀归属者（实际致死时用于死亡结算与击杀奖励）</param>
        /// <param name="target">目标</param>
        /// <param name="loss">期望流失的生命值</param>
        /// <param name="canKill">是否允许因此死亡；false 时生命值最低保留 1</param>
        /// <param name="skill">来源技能，用于统计与死亡上下文</param>
        /// <param name="sourceEffect">来源特效；非特效调用时为 null</param>
        /// <returns>实际流失的生命值（不超过目标可流失的生命值）</returns>
        internal double LifeLossToTarget(Character killer, Character target, double loss, bool canKill, Skill? skill, Effect? sourceEffect)
        {
            if (target.HP <= 0 || loss <= 0) return 0;
            if (_eliminated.Contains(target) || _respawnCountdown.ContainsKey(target)) return 0;

            double maxLoss = canKill ? target.HP : Math.Max(0, target.HP - 1);
            double actual = Calculation.Round2Digits(Math.Min(loss, maxLoss));
            if (actual > maxLoss) actual = maxLoss;
            if (actual <= 0) return 0;

            target.HP = Calculation.Round2Digits(target.HP - actual);

            _lastEffectiveDamages[target] = new KillingBlow(killer, skill, skill?.Item, sourceEffect, DamageType.True, MagicType.None, actual, false)
            {
                IsLifeLoss = true
            };

            CalculateCharacterDamageStatistics(killer, target, actual, DamageType.True, actual);
            WriteLine($"[ {target} ] 流失了 {actual:0.##} 点生命值！");

            if (target.HP <= 0 && canKill && !_eliminated.Contains(target) && !_respawnCountdown.ContainsKey(target))
            {
                LastRound.HasKill = true;
                DeathCalculation(killer, target);
            }

            return actual;
        }

        #endregion

        #region 回合内-辅助方法

        /// <summary>
        /// 将角色装备栏中的主动技能加入列表
        /// </summary>
        /// <param name="character"></param>
        /// <param name="list"></param>
        public static void AddCharacterEquipSlotSkills(Character character, List<Skill> list)
        {
            if (character.EquipSlot.MagicCardPack?.Skills.Active != null) list.Add(character.EquipSlot.MagicCardPack.Skills.Active);
            if (character.EquipSlot.Weapon?.Skills.Active != null) list.Add(character.EquipSlot.Weapon.Skills.Active);
            if (character.EquipSlot.Armor?.Skills.Active != null) list.Add(character.EquipSlot.Armor.Skills.Active);
            if (character.EquipSlot.Shoes?.Skills.Active != null) list.Add(character.EquipSlot.Shoes.Skills.Active);
            if (character.EquipSlot.Accessory1?.Skills.Active != null) list.Add(character.EquipSlot.Accessory1.Skills.Active);
            if (character.EquipSlot.Accessory2?.Skills.Active != null) list.Add(character.EquipSlot.Accessory2.Skills.Active);
        }

        /// <summary>
        /// 取得回合开始时必需的列表
        /// </summary>
        /// <returns></returns>
        public (List<Character>, List<Character>, List<Skill>, List<Item>) GetTurnStartNeedyList(Character character, List<Character> allTeammates, List<Character> allEnemys)
        {
            // 可选队友列表
            List<Character> selectableTeammates = [.. allTeammates.Where(_queue.Contains)];

            // 可选敌人列表
            List<Character> selectableEnemys = [.. allEnemys.Where(c => _queue.Contains(c) && !c.IsUnselectable)];

            // 技能列表
            List<Skill> skills = [.. character.Skills];

            // 将角色装备栏中的主动技能加入技能列表以供筛选
            AddCharacterEquipSlotSkills(character, skills);
            skills = [.. skills.Where(s => s.Level > 0 && s.SkillType != SkillType.Passive && s.Enable && !s.IsInEffect && s.CurrentCD == 0 &&
                ((s.SkillType == SkillType.SuperSkill || s.SkillType == SkillType.Skill) && s.RealEPCost <= character.EP || s.SkillType == SkillType.Magic && s.RealMPCost <= character.MP))];

            // 物品列表
            List<Item> items = [.. character.Items.Where(i => i.IsActive && i.Skills.Active != null && i.Enable && i.IsInGameItem &&
                i.Skills.Active.SkillType == SkillType.Item && i.Skills.Active.Enable && !i.Skills.Active.IsInEffect && i.Skills.Active.CurrentCD == 0 && i.Skills.Active.RealMPCost <= character.MP && i.Skills.Active.RealEPCost <= character.EP)];

            return (selectableTeammates, selectableEnemys, skills, items);
        }

        /// <summary>
        /// 同时考虑指向性和非指向性技能的目标选取方法
        /// </summary>
        /// <param name="character"></param>
        /// <param name="skill"></param>
        /// <param name="enemys"></param>
        /// <param name="teammates"></param>
        /// <param name="castRange"></param>
        /// <param name="allEnemys"></param>
        /// <param name="allTeammates"></param>
        /// <param name="aiDecision"></param>
        /// <returns></returns>
        public (List<Character>, List<Grid>) GetSelectedSkillTargetsList(Character character, Skill skill, List<Character> enemys, List<Character> teammates, List<Grid> castRange, List<Character> allEnemys, List<Character> allTeammates, AIDecision? aiDecision)
        {
            return GetSelectedSkillTargetsList(character, skill, enemys, teammates, castRange, allEnemys, allTeammates, aiDecision, skill.Item);
        }

        private (List<Character>, List<Grid>) GetSelectedSkillTargetsList(Character character, Skill skill, List<Character> enemys, List<Character> teammates, List<Grid> castRange, List<Character> allEnemys, List<Character> allTeammates, AIDecision? aiDecision, Item? item)
        {
            List<Character> targets = [];
            List<Grid> grids = [];
            // 对于非战棋模式，我们会把它退回到指向性目标选择器
            if (skill.IsNonDirectional && _map != null)
            {
                if (aiDecision != null) grids = aiDecision.TargetGrids;
                if (grids.Count == 0)
                {
                    grids = SelectNonDirectionalSkillTargetGrid(character, skill, enemys, teammates, castRange, item);
                }
                if (grids.Count > 0)
                {
                    targets = skill.SelectTargetsByRange(character, allEnemys, allTeammates, targets, grids);
                }
            }
            else
            {
                if (aiDecision != null) targets = aiDecision.Targets;
                if (targets.Count == 0)
                {
                    targets = SelectTargets(character, skill, allEnemys, allTeammates, enemys, teammates, castRange, item);
                }
                if (skill.CanSelectTargetRange > 0)
                {
                    // 扩散目标
                    targets = skill.SelectTargetsByCanSelectTargetRange(character, allEnemys, allTeammates, targets);
                }
            }
            return (targets, grids);
        }

        /// <summary>
        /// 需要处理复活和解除施法等
        /// </summary>
        /// <param name="killer"></param>
        /// <param name="death"></param>
        /// <param name="assists"></param>
        /// <returns></returns>
        public void DealWithCharacterDied(Character killer, Character death, Character[] assists)
        {
            // 给所有角色的特效广播角色死亡结算
            DeathContext deathCtx = new(this, death, killer)
            {
                HasMaster = death.Master != null,
                ContinuousKilling = _continuousKilling,
                EarnedMoney = _earnedMoney,
                Assists = assists,
                DeathGrid = _map?.GetCharacterCurrentGrid(death),
                DeathTime = TotalTime,
                KillingBlow = GetLastKillingBlow(death)
            };
            TriggerAfterDeathCalculation(killer, deathCtx);
            _lastEffectiveDamages.Remove(death);
            // 将死者移出队列
            _queue.Remove(death);

            if (!OnCharacterDeathEvent(deathCtx))
            {
                return;
            }

            OnDeathCalculation(death, killer);

            death.EP = 0;

            if (death.Master is null)
            {
                // 清除对死者的助攻数据
                List<AssistDetail> ads = [.. _assistDetail.Values.Where(ad => ad.Character != death)];
                foreach (AssistDetail ad in ads)
                {
                    ad[death, 0] = 0;
                }

                _eliminated.Add(death);
                if (MaxRespawnTimes == 0)
                {
                    // do nothing
                }
                else if (_respawnTimes.TryGetValue(death, out int times) && MaxRespawnTimes != -1 && times == MaxRespawnTimes)
                {
                    WriteLine($"[ {death} ] 已达到复活次数上限，将不能再复活！！");
                }
                else
                {
                    // 进入复活倒计时
                    double respawnTime = GetRespawnTime(death, times);
                    _respawnCountdown.TryAdd(death, respawnTime);
                    LastRound.RespawnCountdowns.TryAdd(death, respawnTime);
                    WriteLine($"[ {death} ] 进入复活倒计时：{respawnTime:0.##} {GameplayEquilibriumConstant.InGameTime}！");
                }
                // 复活时间公式需要读取死亡前的连杀数，因此在计算完成后再清除
                _continuousKilling.Remove(death);
            }

            TerminateCast(death, CastTerminationReason.Death, $"[ {death} ] 死亡，取消待释放的技能。");
            RemoveCastTarget(death);
        }

        /// <summary>
        /// 使用物品实际逻辑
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
        public bool UseItem(Item item, Character character, DecisionPoints dp, List<Character> enemys, List<Character> teammates, List<Grid> castRange, List<Character> allEnemys, List<Character> allTeammates, AIDecision? aiDecision = null)
        {
            if (CheckCanCast(character, item, out double costMP, out double costEP))
            {
                Skill? skill = item.Skills.Active;
                if (skill != null)
                {
                    skill.GamingQueue = this;
                    (List<Character> targets, List<Grid> grids) = GetSelectedSkillTargetsList(character, skill, enemys, teammates, castRange, allEnemys, allTeammates, aiDecision, item);

                    if (targets.Count > 0)
                    {
                        // 免疫检定
                        CheckSkilledImmune(character, targets, skill, item);
                    }
                    if (targets.Count > 0)
                    {
                        LastRound.Targets[CharacterActionType.UseItem] = [.. targets];
                        if (_currentAction != null)
                        {
                            _currentAction.Skill = skill;
                            _currentAction.Targets.AddRange(targets);
                        }

                        ExecuteItemEffects(item, character, dp, skill, targets, grids, costMP, costEP);
                        return true;
                    }
                }
            }
            return false;
        }

        /// <summary>
        /// 角色移动实际逻辑
        /// </summary>
        /// <param name="character"></param>
        /// <param name="dp"></param>
        /// <param name="target"></param>
        /// <param name="startGrid"></param>
        /// <returns></returns>
        public bool CharacterMove(Character character, DecisionPoints dp, Grid target, Grid? startGrid)
        {
            if (target.Id != -1)
            {
                Grid? originGrid = _map?.GetCharacterCurrentGrid(character) ?? startGrid;
                int steps = _map?.CharacterMove(character, startGrid, target) ?? -1;
                if (steps > 0)
                {
                    WriteLine($"[ {character} ] 移动了 {steps} 步！");
                    OnCharacterMoveEvent(new MoveContext(this, character, dp) { Target = target, OriginGrid = originGrid });
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// 通过概率计算角色要干嘛
        /// </summary>
        /// <param name="dp"></param>
        /// <param name="pUseItem"></param>
        /// <param name="pCastSkill"></param>
        /// <param name="pNormalAttack"></param>
        /// <returns></returns>
        public CharacterActionType GetActionType(DecisionPoints dp, double pUseItem, double pCastSkill, double pNormalAttack)
        {
            if (!dp.CheckActionTypeQuota(CharacterActionType.NormalAttack) || dp.CurrentDecisionPoints < dp.GameplayEquilibriumConstant.DecisionPointsCostNormalAttack)
            {
                pNormalAttack = 0;
            }

            if (!dp.CheckActionTypeQuota(CharacterActionType.UseItem) || dp.CurrentDecisionPoints < dp.GameplayEquilibriumConstant.DecisionPointsCostItem)
            {
                pUseItem = 0;
            }

            if (dp.CurrentDecisionPoints < dp.GameplayEquilibriumConstant.DecisionPointsCostSkill &&
                dp.CurrentDecisionPoints < dp.GameplayEquilibriumConstant.DecisionPointsCostSuperSkill &&
                dp.CurrentDecisionPoints < dp.GameplayEquilibriumConstant.DecisionPointsCostMagic)
            {
                pCastSkill = 0;
            }

            if (pUseItem == 0 && pCastSkill == 0 && pNormalAttack == 0)
            {
                return CharacterActionType.EndTurn;
            }

            double total = pUseItem + pCastSkill + pNormalAttack;

            // 浮点数比较时处理误差
            if (Math.Abs(total - 1) > 1e-6)
            {
                pUseItem /= total;
                pCastSkill /= total;
                pNormalAttack /= total;
            }

            double rand = Random.NextDouble();

            // 按概率进行检查
            if (rand < pUseItem)
            {
                return CharacterActionType.UseItem;
            }

            if (rand < pUseItem + pCastSkill)
            {
                return CharacterActionType.PreCastSkill;
            }

            if (rand < pUseItem + pCastSkill + pNormalAttack)
            {
                return CharacterActionType.NormalAttack;
            }

            return CharacterActionType.EndTurn;
        }

        /// <summary>
        /// 选取移动目标
        /// </summary>
        /// <param name="character"></param>
        /// <param name="enemys"></param>
        /// <param name="teammates"></param>
        /// <param name="map"></param>
        /// <param name="moveRange"></param>
        /// <returns></returns>
        public Grid SelectTargetGrid(Character character, List<Character> enemys, List<Character> teammates, GameMap map, List<Grid> moveRange)
        {
            TriggerBeforeSelectTargetGrid(character, enemys, teammates, map, moveRange);
            SelectionContext selectGridCtx = new(this, character)
            {
                Enemys = enemys,
                Teammates = teammates,
                Map = map,
                MoveRange = moveRange,
                DP = _decisionPoints.GetValueOrDefault(character)
            };
            Grid target = OnSelectTargetGridEvent(selectGridCtx);
            if (target.Id != -1)
            {
                return target;
            }
            else if (target.Id == -2 && map.Characters.TryGetValue(character, out Grid? current) && current != null)
            {
                if (moveRange.Count > 0)
                {
                    return moveRange[Random.Next(moveRange.Count)];
                }
            }
            return Grid.Empty;
        }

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
        public List<Character> SelectTargets(Character caster, Skill skill, List<Character> allEnemys, List<Character> allTeammates, List<Character> enemys, List<Character> teammates, List<Grid> castRange)
        {
            return SelectTargets(caster, skill, allEnemys, allTeammates, enemys, teammates, castRange, skill.Item);
        }

        private List<Character> SelectTargets(Character caster, Skill skill, List<Character> allEnemys, List<Character> allTeammates, List<Character> enemys, List<Character> teammates, List<Grid> castRange, Item? item)
        {
            SelectionContext selectCtx = new(this, caster)
            {
                Skill = skill,
                AllEnemys = allEnemys,
                AllTeammates = allTeammates,
                Enemys = enemys,
                Teammates = teammates,
                CastRange = castRange,
                DP = _decisionPoints.GetValueOrDefault(caster),
                Item = item
            };
            TriggerAlterSelectListBeforeSelection(caster, selectCtx);
            enemys = selectCtx.Enemys;
            teammates = selectCtx.Teammates;
            List<Character> targets = OnSelectSkillTargetsEvent(selectCtx);
            if (targets.Count == 0 && IsCharacterInAIControlling(caster))
            {
                targets = skill.SelectTargets(caster, allEnemys, allTeammates, enemys, teammates);
            }
            if (targets.Count > 0 && (skill.SelectAllEnemies || skill.SelectAllTeammates))
                targets = skill.SelectTargets(caster, allEnemys, allTeammates, enemys, teammates);
            return targets;
        }

        /// <summary>
        /// 选取非指向性技能目标
        /// </summary>
        /// <param name="caster"></param>
        /// <param name="skill"></param>
        /// <param name="enemys"></param>
        /// <param name="teammates"></param>
        /// <param name="castRange"></param>
        /// <returns></returns>
        public List<Grid> SelectNonDirectionalSkillTargetGrid(Character caster, Skill skill, List<Character> enemys, List<Character> teammates, List<Grid> castRange)
        {
            return SelectNonDirectionalSkillTargetGrid(caster, skill, enemys, teammates, castRange, skill.Item);
        }

        private List<Grid> SelectNonDirectionalSkillTargetGrid(Character caster, Skill skill, List<Character> enemys, List<Character> teammates, List<Grid> castRange, Item? item)
        {
            SelectionContext selectCtx = new(this, caster)
            {
                Skill = skill,
                Enemys = enemys,
                Teammates = teammates,
                CastRange = castRange,
                DP = _decisionPoints.GetValueOrDefault(caster),
                Item = item
            };
            List<Grid> targets = OnSelectNonDirectionalSkillTargetsEvent(selectCtx);
            if (targets.Count == 0 && IsCharacterInAIControlling(caster) && castRange.Count > 0)
            {
                targets = skill.SelectNonDirectionalTargets(caster, castRange.OrderBy(r => Random.Next()).FirstOrDefault(r => r.Characters.Count > 0) ?? castRange.First(), skill.SelectIncludeCharacterGrid);
            }
            return targets;
        }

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
        public List<Character> SelectTargets(Character character, NormalAttack attack, List<Character> allEnemys, List<Character> allTeammates, List<Character> enemys, List<Character> teammates, List<Grid> attackRange)
        {
            SelectionContext selectCtx = new(this, character)
            {
                Skill = attack,
                NormalAttack = attack,
                IsNormalAttack = true,
                DP = _decisionPoints.GetValueOrDefault(character),
                AllEnemys = allEnemys,
                AllTeammates = allTeammates,
                Enemys = enemys,
                Teammates = teammates,
                CastRange = attackRange
            };
            TriggerAlterSelectListBeforeSelection(character, selectCtx);
            enemys = selectCtx.Enemys;
            teammates = selectCtx.Teammates;
            List<Character> targets = OnSelectNormalAttackTargetsEvent(selectCtx);
            if (targets.Count == 0 && IsCharacterInAIControlling(character))
            {
                targets = character.NormalAttack.SelectTargets(character, allEnemys, allTeammates, enemys, teammates);
            }
            if (targets.Count > 0 && (attack.SelectAllEnemies || attack.SelectAllTeammates))
                targets = attack.SelectTargets(character, allEnemys, allTeammates, enemys, teammates);
            return targets;
        }

        /// <summary>
        /// 检查是否可以释放技能
        /// </summary>
        /// <param name="caster"></param>
        /// <param name="skill"></param>
        /// <param name="cost"></param>
        /// <returns></returns>
        public bool CheckCanCast(Character caster, Skill skill, out double cost)
        {
            if (skill.SkillType == SkillType.Magic)
            {
                cost = skill.RealMPCost;
                if (cost >= 0 && cost <= caster.MP)
                {
                    return true;
                }
                else
                {
                    WriteLine("[ " + caster + $" ] 魔法不足！");
                }
            }
            else
            {
                cost = skill.RealEPCost;
                if (cost >= 0 && cost <= caster.EP)
                {
                    return true;
                }
                else
                {
                    WriteLine("[ " + caster + $" ] 能量不足！");
                }
            }
            return false;
        }

        /// <summary>
        /// 检查是否可以释放技能（物品版）
        /// </summary>
        /// <param name="caster"></param>
        /// <param name="item"></param>
        /// <param name="costMP"></param>
        /// <param name="costEP"></param>
        /// <returns></returns>
        public bool CheckCanCast(Character caster, Item item, out double costMP, out double costEP)
        {
            Skill? skill = item.Skills.Active;
            if (skill is null)
            {
                costMP = 0;
                costEP = 0;
                return false;
            }
            costMP = skill.RealMPCost;
            costEP = skill.RealEPCost;
            bool isMPOk = false;
            bool isEPOk = false;
            if (costMP >= 0 && costMP <= caster.MP)
            {
                isMPOk = true;
            }
            else
            {
                WriteLine("[ " + caster + $" ] 魔法不足！");
            }
            costEP = skill.RealEPCost;
            if (costEP >= 0 && costEP <= caster.EP)
            {
                isEPOk = true;
            }
            else
            {
                WriteLine("[ " + caster + $" ] 能量不足！");
            }
            return isMPOk && isEPOk;
        }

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
        public DamageResult CalculatePhysicalDamage(Character actor, Character enemy, bool isNormalAttack, double expectedDamage, out double finalDamage, ref int changeCount, ref DamageCalculationOptions? options)
        {
            using DamageNestingScope damageNesting = EnterDamageNesting();
            options ??= new(actor);
            if (options.ExpectedDamage == 0) options.ExpectedDamage = expectedDamage;
            DamageType damageType = DamageType.Physical;
            MagicType magicType = MagicType.None;
            Dictionary<Effect, double> totalDamageBonus = [];
            Dictionary<Effect, double> beforeDamageBonusCoefficients = [];
            // 本次伤害结算共用的快照，伤害应用阶段（DamageToEnemy）将复用同一实例
            DamageContext ctx = GetDamageContext(options, actor, enemy);
            ctx.Damage = expectedDamage;
            ctx.IsNormalAttack = isNormalAttack;
            ctx.DamageType = damageType;
            ctx.MagicType = magicType;
            ctx.ThrowingBonus = 0;
            if (options.TriggerEffects)
            {
                if (changeCount < 3)
                {
                    TriggerAlterDamageTypeBeforeCalculation(actor, enemy, ctx);
                    isNormalAttack = ctx.IsNormalAttack;
                    damageType = ctx.DamageType;
                    magicType = ctx.MagicType;
                    if (damageType == DamageType.Magical)
                    {
                        changeCount++;
                        // 类型转换属于同一次伤害结算，不额外累计嵌套层数
                        _damageNestingDepth--;
                        try
                        {
                            return CalculateMagicalDamage(actor, enemy, isNormalAttack, magicType, expectedDamage, out finalDamage, ref changeCount, ref options);
                        }
                        finally
                        {
                            _damageNestingDepth++;
                        }
                    }
                }

                ctx.TotalDamageBonus = totalDamageBonus;
                beforeDamageBonusCoefficients = TriggerAlterExpectedDamageBeforeCalculation(actor, enemy, EffectsOf(actor, enemy), ctx, totalDamageBonus, expectedDamage);
                expectedDamage += totalDamageBonus.Sum(kv => kv.Value);
                ctx.Damage = expectedDamage;
            }
            options.BeforeDamageBonus = totalDamageBonus;
            options.BeforeDamageBonusCoefficients = beforeDamageBonusCoefficients;

            double dice = Random.NextDouble();
            double throwingBonus = 0;
            bool checkEvade = true;
            bool checkCritical = true;
            if (isNormalAttack && options.CalculateEvade)
            {
                // 闪避检定
                ctx.Dice = dice;
                (checkEvade, throwingBonus) = TriggerBeforeEvadeCheck(actor, enemy, ctx);

                if (checkEvade)
                {
                    // 闪避检定
                    if (dice < (enemy.EvadeRate + throwingBonus))
                    {
                        bool isAlterEvaded = TriggerOnEvadedTriggered(actor, enemy, ctx);
                        if (!isAlterEvaded)
                        {
                            finalDamage = 0;
                            WriteLine("此物理攻击被完美闪避了！");
                            return DamageResult.Evaded;
                        }
                    }
                }
            }

            // 物理护甲穿透后的护甲
            double penetratedDEF = 0;
            // 穿透后的物理伤害减免
            double physicalDamageReduction = 0;
            // 最终的物理伤害
            finalDamage = expectedDamage;

            if (options.CalculateReduction)
            {
                // 百分比护甲穿透先于固定值结算
                penetratedDEF = Math.Max(0, (1 - actor.DEFPenetrationPercentage) * enemy.DEF - actor.DEFPenetration);
                double armorReduction = penetratedDEF / (penetratedDEF + GameplayEquilibriumConstant.DEFReductionFactor);

                // PDR 允许负数以产生额外伤害；上限与 Character.PDR 一致
                physicalDamageReduction = Math.Min(1, armorReduction + enemy.ExPDR);

                // 物理穿透直接作用于百分比减伤
                physicalDamageReduction *= 1 - actor.PhysicalPenetration;
                double damageAfterPercentage = expectedDamage * (1 - physicalDamageReduction);

                // 固定减伤与百分比减伤在同一减伤区间结算
                finalDamage = Math.Max(0, damageAfterPercentage - enemy.FPDR);
                options.PercentageDefenseReductionRate = physicalDamageReduction;
                options.PercentageDefenseReduction = expectedDamage - damageAfterPercentage;
                options.FixedDefenseReduction = damageAfterPercentage - finalDamage;
                options.DefenseReduction = expectedDamage - finalDamage;
            }
            ctx.Damage = finalDamage;

            if (options.CalculateCritical)
            {
                // 暴击检定
                (checkCritical, throwingBonus) = TriggerBeforeCriticalCheck(actor, enemy, ctx);

                if (checkCritical)
                {
                    dice = Random.NextDouble();
                    ctx.Dice = dice;
                    if (dice < (actor.CritRate + throwingBonus))
                    {
                        options.CriticalDamage = finalDamage * (actor.CritDMG - 1);
                        options.CriticalMultiplier = actor.CritDMG;
                        finalDamage *= actor.CritDMG; // 暴击伤害倍率加成
                        ctx.Damage = finalDamage;
                        WriteLine("暴击生效！！");
                        TriggerOnCriticalDamageTriggered(actor, enemy, ctx);
                        return DamageResult.Critical;
                    }
                }
            }

            // 是否有效伤害
            return DamageResult.Normal;
        }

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
        public DamageResult CalculateMagicalDamage(Character actor, Character enemy, bool isNormalAttack, MagicType magicType, double expectedDamage, out double finalDamage, ref int changeCount, ref DamageCalculationOptions? options)
        {
            using DamageNestingScope damageNesting = EnterDamageNesting();
            options ??= new(actor);
            if (options.ExpectedDamage == 0) options.ExpectedDamage = expectedDamage;
            DamageType damageType = DamageType.Magical;
            Dictionary<Effect, double> totalDamageBonus = [];
            Dictionary<Effect, double> beforeDamageBonusCoefficients = [];
            // 本次伤害结算共用的快照，伤害应用阶段（DamageToEnemy）将复用同一实例
            DamageContext ctx = GetDamageContext(options, actor, enemy);
            ctx.Damage = expectedDamage;
            ctx.IsNormalAttack = isNormalAttack;
            ctx.DamageType = damageType;
            ctx.MagicType = magicType;
            ctx.ThrowingBonus = 0;
            if (options.TriggerEffects)
            {
                if (changeCount < 3)
                {
                    TriggerAlterDamageTypeBeforeCalculation(actor, enemy, ctx);
                    isNormalAttack = ctx.IsNormalAttack;
                    damageType = ctx.DamageType;
                    magicType = ctx.MagicType;
                    if (damageType == DamageType.Physical)
                    {
                        changeCount++;
                        // 类型转换属于同一次伤害结算，不额外累计嵌套层数
                        _damageNestingDepth--;
                        try
                        {
                            return CalculatePhysicalDamage(actor, enemy, isNormalAttack, expectedDamage, out finalDamage, ref changeCount, ref options);
                        }
                        finally
                        {
                            _damageNestingDepth++;
                        }
                    }
                }

                ctx.TotalDamageBonus = totalDamageBonus;
                beforeDamageBonusCoefficients = TriggerAlterExpectedDamageBeforeCalculation(actor, enemy, EffectsOf(actor, enemy), ctx, totalDamageBonus, expectedDamage);
                expectedDamage += totalDamageBonus.Sum(kv => kv.Value);
                ctx.Damage = expectedDamage;
            }
            options.BeforeDamageBonus = totalDamageBonus;
            options.BeforeDamageBonusCoefficients = beforeDamageBonusCoefficients;

            double dice = Random.NextDouble();
            double throwingBonus = 0;
            bool checkEvade = true;
            bool checkCritical = true;
            if (isNormalAttack && options.CalculateEvade)
            {
                // 闪避检定
                ctx.Dice = dice;
                (checkEvade, throwingBonus) = TriggerBeforeEvadeCheck(actor, enemy, ctx);

                if (checkEvade)
                {
                    // 闪避检定
                    if (dice < (enemy.EvadeRate + throwingBonus))
                    {
                        bool isAlterEvaded = TriggerOnEvadedTriggered(actor, enemy, ctx);
                        if (!isAlterEvaded)
                        {
                            finalDamage = 0;
                            WriteLine("此魔法攻击被完美闪避了！");
                            return DamageResult.Evaded;
                        }
                    }
                }
            }

            double MDF = enemy.MDF[magicType];
            finalDamage = 0;

            if (options.CalculateReduction)
            {
                // 魔法穿透后的魔法抗性
                MDF = (1 - actor.MagicalPenetration) * MDF;

                // 魔法抗性减伤之后扣除固定魔法减伤
                double damageAfterPercentage = expectedDamage * (1 - MDF);

                // 最终的魔法伤害
                finalDamage = Math.Max(0, damageAfterPercentage - enemy.FMDR);
                options.PercentageDefenseReductionRate = MDF;
                options.PercentageDefenseReduction = expectedDamage - damageAfterPercentage;
                options.FixedDefenseReduction = damageAfterPercentage - finalDamage;
                options.DefenseReduction = expectedDamage - finalDamage;
            }
            ctx.Damage = finalDamage;

            if (options.CalculateCritical)
            {
                // 暴击检定
                (checkCritical, throwingBonus) = TriggerBeforeCriticalCheck(actor, enemy, ctx);

                if (checkCritical)
                {
                    dice = Random.NextDouble();
                    ctx.Dice = dice;
                    if (dice < (actor.CritRate + throwingBonus))
                    {
                        options.CriticalDamage = finalDamage * (actor.CritDMG - 1);
                        options.CriticalMultiplier = actor.CritDMG;
                        finalDamage *= actor.CritDMG; // 暴击伤害倍率加成
                        ctx.Damage = finalDamage;
                        WriteLine("暴击生效！！");
                        TriggerOnCriticalDamageTriggered(actor, enemy, ctx);
                        return DamageResult.Critical;
                    }
                }
            }

            // 是否有效伤害
            return DamageResult.Normal;
        }

        /// <summary>
        /// 获取EP
        /// </summary>
        /// <param name="a">参数1</param>
        /// <param name="b">参数2</param>
        /// <param name="max">最大获取量</param>
        public double GetEP(double a, double b, double max)
        {
            return Math.Min((a + Random.Next(30)) * b, max);
        }

        /// <summary>
        /// 获取某角色的敌对角色
        /// </summary>
        /// <param name="character"></param>
        /// <returns></returns>
        public List<Character> GetEnemies(Character character)
        {
            List<Character> teammates = GetTeammates(character);
            return [.. _allCharacters.Union(_queue).Distinct().Where(c => c != character && !teammates.Contains(c) && !_eliminated.Contains(c) && c.Master != character && character.Master != c)];
        }

        /// <summary>
        /// 获取某角色的团队成员
        /// </summary>
        /// <param name="character"></param>
        /// <returns></returns>
        public virtual List<Character> GetTeammates(Character character)
        {
            return [.. _queue.Where(c => c != character && (character.Master == c || c.Master == character || (c.Master != null && character.Master != null && c.Master == character.Master)))];
        }

        /// <summary>
        /// 判断目标对于某个角色是否是队友（不包括自己）
        /// </summary>
        /// <param name="character"></param>
        /// <param name="target"></param>
        /// <returns></returns>
        public bool IsTeammate(Character character, Character target)
        {
            List<Character> teammates = GetTeammates(character);
            return teammates.Contains(target) || character.Master == target || target == character.Master || (target.Master != null && character.Master != null && target.Master == character.Master);
        }

        /// <summary>
        /// 获取目标对于某个角色是否是友方的字典（包括自己）
        /// </summary>
        /// <param name="character"></param>
        /// <param name="targets"></param>
        /// <returns></returns>
        public Dictionary<Character, bool> GetIsTeammateDictionary(Character character, params IEnumerable<Character> targets)
        {
            Dictionary<Character, bool> dict = [];
            List<Character> teammates = GetTeammates(character);
            foreach (Character target in targets)
            {
                if (character == target) dict[target] = true;
                else dict[target] = teammates.Contains(target);
            }
            return dict;
        }

        /// <summary>
        /// 对角色设置仅移动的硬直时间
        /// </summary>
        /// <param name="character"></param>
        /// <param name="dp"></param>
        /// <param name="baseTime"></param>
        public void SetOnlyMoveHardnessTime(Character character, DecisionPoints dp, ref double baseTime)
        {
            if (dp.ActionsTaken > 0) return;

            baseTime += 3;
            if (character.CharacterState == CharacterState.NotActionable ||
                character.CharacterState == CharacterState.ActionRestricted ||
                character.CharacterState == CharacterState.BattleRestricted)
            {
                baseTime += 2;
                WriteLine($"[ {character} ] {CharacterSet.GetCharacterState(character.CharacterState)}，放弃行动将额外获得 2 {GameplayEquilibriumConstant.InGameTime}硬直时间！");
            }
        }

        /// <summary>
        /// 决策点补充
        /// </summary>
        public DecisionPoints DecisionPointsRecovery(Character character)
        {
            DecisionPoints dp;
            if (!_decisionPoints.TryGetValue(character, out DecisionPoints? value) || value is null)
            {
                value = CreateInitialDecisionPoints();
                _decisionPoints[character] = value;
            }
            dp = value;

            // 吟唱态不做处理
            if (character.CharacterState == CharacterState.Casting || character.CharacterState == CharacterState.PreCastSuperSkill)
            {
                return dp;
            }

            // 清空上回合的记录
            dp.CourageCommandSkill = false;
            dp.ActionsHardnessTime.Clear();
            dp.ActionTypes.Clear();
            dp.ActionsTaken = 0;
            dp.DecisionPointsCost = 0;

            // 根据角色状态补充决策点
            int pointsToAdd;

            // 每回合提升决策点上限
            if (dp.MaxDecisionPoints < dp.GameplayEquilibriumConstant.MaxDecisionPoints)
            {
                dp.MaxDecisionPoints++;
            }
            else if (dp.MaxDecisionPoints > dp.GameplayEquilibriumConstant.MaxDecisionPoints)
            {
                dp.MaxDecisionPoints = dp.GameplayEquilibriumConstant.MaxDecisionPoints;
            }

            if (character.CharacterState == CharacterState.NotActionable || character.CharacterState == CharacterState.ActionRestricted)
            {
                // 完全行动不能/行动受限：补充上限1/4
                pointsToAdd = Math.Max(1, dp.MaxDecisionPoints / 4);
            }
            else
            {
                // 正常状态：补充上限一半
                pointsToAdd = Math.Max(1, dp.MaxDecisionPoints / 2);
            }

            pointsToAdd = Math.Max(1, pointsToAdd + dp.RecoverDecisionPointsPerRound);
            dp.CurrentDecisionPoints = Math.Min(dp.CurrentDecisionPoints + pointsToAdd, dp.MaxDecisionPoints);
            dp.DecisionPointsRecovery = pointsToAdd;

            if (IsDebug) WriteLine($"[ {character} ] 回合开始，补充 {pointsToAdd} 决策点，当前 {dp.CurrentDecisionPoints}/{dp.MaxDecisionPoints} 决策点。");
            return dp;
        }

        /// <summary>
        /// 判断两个角色是否是同一阵营（仅用于混战模式，团队模式下请用 <see cref="IsTeammate"/>）
        /// </summary>
        /// <param name="character"></param>
        /// <param name="target"></param>
        /// <returns></returns>
        public static bool IsSameFactionAs(Character character, Character? target)
        {
            if (target is null) return false;

            // 双方互相为上级
            if (character.Master == target || target.Master == character)
                return true;

            // 双方都没有上级
            if (character.Master is null && target.Master is null)
                return character == target;

            // 是否是同一上级
            return character.Master == target.Master;
        }

        #endregion

        #region 回合外

        /// <summary>
        /// 是否在回合外释放爆发技插队（仅自动化，手动设置请调用：<see cref="SetCharacterPreCastSuperSkill"/>）
        /// </summary>
        /// <returns></returns>
        protected void WillPreCastSuperSkill()
        {
            // 选取所有 AI 控制角色
            foreach (Character other in _queue.Where(c => c.CharacterState == CharacterState.Actionable && IsCharacterInAIControlling(c)).ToList())
            {
                if (!_decisionPoints.TryGetValue(other, out DecisionPoints? dp) || dp is null || dp.CurrentDecisionPoints < dp.GetActionPointCost(CharacterActionType.CastSuperSkill))
                {
                    continue;
                }

                // 有 65% 欲望插队
                if (Random.NextDouble() < 0.65)
                {
                    List<Skill> skills = [.. other.Skills.Where(s => s.Level > 0 && s.SkillType == SkillType.SuperSkill && s.Enable && !s.IsInEffect && s.CurrentCD == 0 && other.EP >= s.RealEPCost)];
                    if (skills.Count > 0)
                    {
                        Skill skill = skills[Random.Next(skills.Count)];
                        SetCharacterPreCastSuperSkill(other, skill);
                    }
                }
            }
        }

        #endregion

        #region 回合外-辅助方法

        /// <summary>
        /// 打断施法
        /// </summary>
        /// <param name="caster"></param>
        /// <param name="interrupter"></param>
        public void InterruptCasting(Character caster, Character interrupter)
        {
            if (!_castingSkills.TryGetValue(caster, out SkillTarget target))
            {
                if (caster.CharacterState == CharacterState.PreCastSuperSkill)
                    WriteLine($"因 [ {caster} ] 的预释放爆发技状态不可驱散，[ {interrupter} ] 打断失败！！");
                return;
            }
            if (!_interruptingCasts.Add(caster)) return;
            try
            {
                double remaining = GetRemainingCastTime(caster, target.Skill);
                SkillCastContext interruptCtx = new(this, caster) { Skill = target.Skill, Interrupter = interrupter, Stage = SkillCastStage.Interrupted };
                FillSkillCastContext(interruptCtx, caster, target.Skill, remaining);
                if (!TriggerBeforeSkillCastWillBeInterrupted(caster, interrupter, interruptCtx)) return;
                CastTermination? termination = TerminateCast(caster, CastTerminationReason.Interrupted,
                    $"[ {caster} ] 的 [ {target.Skill.Name} ] 施法被 [ {interrupter} ] 打断了！");
                if (termination is null) return;
                FinishExternalCastTermination(caster, termination, remaining);
                TriggerOnSkillCastInterrupted(caster, interrupter, interruptCtx);
                OnInterruptCastingEvent(interruptCtx);
            }
            finally
            {
                _interruptingCasts.Remove(caster);
            }
        }

        /// <summary>
        /// 打断施法 [ 用于使敌人目标丢失 ]
        /// </summary>
        /// <param name="interrupter"></param>
        public void InterruptCasting(Character interrupter)
        {
            WriteLine($"[ {interrupter} ] 人间蒸发了。");
            RemoveCastTarget(interrupter);
        }

        /// <summary>
        /// 设置角色复活
        /// </summary>
        /// <param name="character"></param>
        public void SetCharacterRespawn(Character character)
        {
            if (_original.TryGetValue(character.Guid, out Character? original) && original != null)
            {
                double hardnessTime = GameplayEquilibriumConstant.RespawnHardnessTime;
                _lastEffectiveDamages.Remove(character);
                character.Respawn(_original[character.Guid]);
                _eliminated.Remove(character);
                WriteLine($"[ {character} ] 已复活！获得 {hardnessTime} {GameplayEquilibriumConstant.InGameTime}的硬直时间。");
                AddCharacter(character, hardnessTime, false);
                LastRound.Respawns.Add(character);
                _respawnCountdown.Remove(character);
                if (!_respawnTimes.TryAdd(character, 1))
                {
                    _respawnTimes[character] += 1;
                }
                if (!_decisionPoints.TryGetValue(character, out DecisionPoints? dp) || dp is null)
                {
                    dp = new();
                    _decisionPoints[character] = dp;
                }
                OnQueueUpdatedEvent(new QueueUpdatedContext(this, character, dp) { Characters = [.. _queue], HardnessTime = hardnessTime, Reason = QueueUpdatedReason.Respawn, Message = "设置角色复活后的硬直时间。" });
            }
        }

        /// <summary>
        /// 设置角色将预释放爆发技
        /// </summary>
        /// <param name="character"></param>
        /// <param name="skill"></param>
        public void SetCharacterPreCastSuperSkill(Character character, Skill skill)
        {
            if (LastRound.Actor == character && _isInRound)
            {
                return;
            }
            if (_decisionPoints.TryGetValue(character, out DecisionPoints? dp) && dp != null)
            {
                if (dp.CurrentDecisionPoints < GameplayEquilibriumConstant.DecisionPointsCostSuperSkillOutOfTurn)
                {
                    WriteLine($"[ {character} ] 决策点不足，无法预释放爆发技。决策点剩余：{dp.CurrentDecisionPoints} / {dp.MaxDecisionPoints}");
                    return;
                }
            }
            else
            {
                dp = new();
                _decisionPoints[character] = dp;
            }
            if (character.CharacterState == CharacterState.Casting || _castingSkills.ContainsKey(character) || _chainCasts.ContainsKey(character))
            {
                TerminateCast(character, CastTerminationReason.PreCastOverride, $"[ {character} ] 为预释放爆发技取消吟唱。");
            }
            if (character.CharacterState == CharacterState.Actionable)
            {
                dp.CurrentDecisionPoints -= GameplayEquilibriumConstant.DecisionPointsCostSuperSkillOutOfTurn;
                if (character.Master is Character statsCharacter)
                {
                    _stats[statsCharacter].UseDecisionPoints += GameplayEquilibriumConstant.DecisionPointsCostSuperSkillOutOfTurn;
                    _stats[statsCharacter].TurnDecisions++;
                }
                _castingSuperSkills[character] = skill;
                character.CharacterState = CharacterState.PreCastSuperSkill;
                _queue.Remove(character);
                _cutCount.Remove(character);
                WriteLine($"[ {character} ] 预释放了爆发技！！决策点剩余：{dp.CurrentDecisionPoints} / {dp.MaxDecisionPoints}");

                int preCastSSCount = 0;
                double maxPreCastTime = 0; // 当前最大预释放时间

                // 计算预释放角色的数量和最大时间
                foreach (Character c in _hardnessTimes.Keys)
                {
                    if (c.CharacterState == CharacterState.PreCastSuperSkill && c != character)
                    {
                        preCastSSCount++;
                        if (_hardnessTimes[c] > maxPreCastTime)
                        {
                            maxPreCastTime = _hardnessTimes[c];
                        }
                    }
                }

                // 为非预释放角色增加偏移量
                foreach (Character c in _hardnessTimes.Keys)
                {
                    if (c.CharacterState != CharacterState.PreCastSuperSkill)
                    {
                        _hardnessTimes[c] = Calculation.Round2Digits(_hardnessTimes[c] + 0.01);
                    }
                }

                // 计算新角色的硬直时间
                double newHardnessTime = preCastSSCount > 0 ? Calculation.Round2Digits(maxPreCastTime + 0.01) : 0;

                AddCharacter(character, newHardnessTime, false);
                skill.OnSkillCasting(this, character, [], []);
                TriggerAfterCharacterStartCasting(character, skill, []);
                OnQueueUpdatedEvent(new QueueUpdatedContext(this, character, dp) { Characters = [.. _queue], HardnessTime = 0, Reason = QueueUpdatedReason.PreCastSuperSkill, Message = "设置角色预释放爆发技的硬直时间。" });
            }
        }

        /// <summary>
        /// 设置角色对目标们的非伤害辅助时间
        /// </summary>
        /// <param name="character"></param>
        /// <param name="targets"></param>
        public void SetNotDamageAssistTime(Character character, params IEnumerable<Character> targets)
        {
            foreach (Character target in targets)
            {
                if (character == target || IsTeammate(character, target)) continue;
                Character c = character, t = target;
                if (character.Master != null)
                {
                    c = character.Master;
                }
                if (target.Master != null)
                {
                    t = target.Master;
                }
                if (c == t) continue;
                _assistDetail[c].NotDamageAssistLastTime[t] = TotalTime;
            }
        }

        /// <summary>
        /// 修改角色的硬直时间
        /// </summary>
        /// <param name="character">角色</param>
        /// <param name="addValue">加值</param>
        /// <param name="isPercentage">是否是百分比</param>
        /// <param name="isCheckProtected">是否使用插队保护机制</param>
        public void ChangeCharacterHardnessTime(Character character, double addValue, bool isPercentage, bool isCheckProtected)
        {
            if (!_queue.Contains(character))
            {
                return;
            }
            if (!_hardnessTimes.TryGetValue(character, out double hardnessTime))
            {
                hardnessTime = 0;
            }
            if (isPercentage)
            {
                addValue = hardnessTime * addValue;
            }
            hardnessTime = Calculation.Round2Digits(hardnessTime + addValue);
            if (hardnessTime <= 0) hardnessTime = 0;
            AddCharacter(character, hardnessTime, isCheckProtected);
        }

        #endregion

        #region 自动化

        /// <summary>
        /// 设置角色为 AI 控制
        /// </summary>
        /// <param name="bySystem"></param>
        /// <param name="cancel"></param>
        /// <param name="characters"></param>
        public void SetCharactersToAIControl(bool bySystem = true, bool cancel = false, params IEnumerable<Character> characters)
        {
            foreach (Character character in characters)
            {
                if (cancel)
                {
                    if (bySystem)
                    {
                        _charactersInAIBySystem.Remove(character);
                    }
                    else
                    {
                        _charactersInAIByUser.Remove(character);
                    }
                }
                else
                {
                    if (bySystem)
                    {
                        _charactersInAIBySystem.Add(character);
                    }
                    else
                    {
                        _charactersInAIByUser.Add(character);
                    }
                }
            }
        }

        /// <summary>
        /// 设置角色为 AI 控制 [ 玩家手动设置 ]
        /// </summary>
        /// <param name="cancel"></param>
        /// <param name="characters"></param>
        public void SetCharactersToAIControl(bool cancel = false, params IEnumerable<Character> characters)
        {
            SetCharactersToAIControl(false, cancel, characters);
        }

        /// <summary>
        /// 检查角色是否在 AI 控制状态
        /// </summary>
        /// <param name="character"></param>
        /// <returns></returns>
        public bool IsCharacterInAIControlling(Character character)
        {
            if (character.Master != null)
            {
                if (_charactersInAIBySystem.Contains(character))
                {
                    return true;
                }
                character = character.Master;
            }
            return CharactersInAI.Contains(character);
        }

        /// <summary>
        /// 检查角色是否在 AI 控制状态 [ 系统控制 ]
        /// </summary>
        /// <param name="character"></param>
        /// <returns></returns>
        public bool IsCharacterInAIControllingBySystem(Character character)
        {
            return _charactersInAIBySystem.Contains(character);
        }

        /// <summary>
        /// 检查角色是否在 AI 控制状态 [ 玩家手动设置 ]
        /// </summary>
        /// <param name="character"></param>
        /// <returns></returns>
        public bool IsCharacterInAIControllingByUser(Character character)
        {
            return _charactersInAIByUser.Contains(character);
        }

        #endregion

        #region 检定

        /// <summary>
        /// 免疫检定
        /// </summary>
        /// <param name="character"></param>
        /// <param name="targets"></param>
        /// <param name="skill"></param>
        /// <param name="item"></param>
        /// <returns></returns>
        public void CheckSkilledImmune(Character character, List<Character> targets, Skill skill, Item? item = null)
        {
            Character[] loop = [.. targets];
            foreach (Character target in loop)
            {
                if (CheckSkilledImmune(character, target, skill, item))
                {
                    targets.Remove(target);
                }
            }
        }

        /// <summary>
        /// 免疫检定
        /// </summary>
        /// <param name="character"></param>
        /// <param name="target"></param>
        /// <param name="skill"></param>
        /// <param name="item"></param>
        /// <returns></returns>
        public bool CheckSkilledImmune(Character character, Character target, Skill skill, Item? item = null)
        {
            bool ignore = false;
            bool isImmune = (skill.IsMagic && (target.ImmuneType & ImmuneType.Magical) == ImmuneType.Magical) ||
                (target.ImmuneType & ImmuneType.Skilled) == ImmuneType.Skilled || (target.ImmuneType & ImmuneType.All) == ImmuneType.All;
            if (isImmune)
            {
                Effect[] effects = [.. skill.Effects.Where(e => e.IsInEffect).OrderByDescending(e => e.Priority)];
                foreach (Effect effect in effects)
                {
                    // 自带无视免疫
                    if (effect.IgnoreImmune == ImmuneType.All || effect.IgnoreImmune == ImmuneType.Skilled || (skill.IsMagic && effect.IgnoreImmune == ImmuneType.Magical))
                    {
                        ignore = true;
                    }
                }
                if (!ignore)
                {
                    // 特效免疫检定不通过可无视免疫
                    ignore = TriggerOnImmuneCheck(character, target, skill, item);
                }
            }
            if (ignore)
            {
                isImmune = false;
            }
            if (isImmune)
            {
                WriteLine($"[ {character} ] 想要对 [ {target} ] 释放技能 [ {skill.Name} ]，但是被 [ {target} ] 免疫了！");
                OnCharacterImmunedEvent(new ImmuneContext(this, character) { Target = target, Skill = skill, Item = item });
            }
            return isImmune;
        }

        /// <summary>
        /// 特效豁免检定
        /// </summary>
        /// <param name="character"></param>
        /// <param name="source"></param>
        /// <param name="effect"></param>
        /// <param name="isEvade">true - 豁免成功等效于闪避</param>
        /// <returns></returns>
        public bool CheckExemption(Character character, Character? source, Effect effect, bool isEvade)
        {
            double exemption = effect.ExemptionType switch
            {
                PrimaryAttribute.STR => character.STRExemption,
                PrimaryAttribute.AGI => character.AGIExemption,
                PrimaryAttribute.INT => character.INTExemption,
                _ => 0
            };
            bool exempted = false;
            bool checkExempted = true;
            double throwingBonus = 0;
            Character[] characters = source != null ? [character, source] : [character];
            ImmuneContext exemptionCtx = new(this, character) { Source = source, Effect = effect, IsEvade = isEvade, ThrowingBonus = throwingBonus };
            checkExempted = TriggerOnExemptionCheck(characters, exemptionCtx);
            throwingBonus = exemptionCtx.ThrowingBonus;
            if (checkExempted)
            {
                double rate = Calculation.PercentageCheck(exemption + throwingBonus);
                double dice = Random.NextDouble();
                if (dice < rate)
                {
                    exempted = true;
                }
            }
            if (exempted)
            {
                if (isEvade)
                {
                    WriteLine($"[ {source} ] 想要对 [ {character} ] 施加 [ {effect.Name} ]，但 [ {character} ] 的{CharacterSet.GetPrimaryAttributeName(effect.ExemptionType)}豁免检定通过，免疫了该效果！");
                }
                else
                {
                    string description = "";
                    bool remove = false;
                    if (effect.Durative && effect.RemainDuration > 0)
                    {
                        int minPercent = Math.Clamp(effect.ExemptionDurationReduceMinPercent, 0, 100);
                        int maxPercent = Math.Clamp(effect.ExemptionDurationReduceMaxPercent, 0, 100);
                        if (minPercent > maxPercent)
                        {
                            (minPercent, maxPercent) = (maxPercent, minPercent);
                        }
                        double percent = Random.Next(minPercent, maxPercent + 1);
                        double reduce = (effect.Duration > 0 ? effect.Duration : effect.RemainDuration) * (percent / 100.0);
                        effect.RemainDuration = Calculation.Round2Digits(Math.Max(0, effect.RemainDuration - reduce));
                        description = $"[ {effect.Name} ] 的持续时间减少了 {reduce:0.##} {GameplayEquilibriumConstant.InGameTime}！";
                        if (effect.RemainDuration <= 0)
                        {
                            effect.RemainDuration = 0;
                            remove = true;
                        }
                    }
                    else if (effect.RemainDurationTurn > 0)
                    {
                        int beforeTurn = effect.RemainDurationTurn;
                        int turnReduce = Math.Max(0, effect.ExemptionTurnReduce);
                        effect.RemainDurationTurn = Math.Max(0, beforeTurn - turnReduce);
                        description = $"[ {effect.Name} ] 的持续时间减少了 {beforeTurn - effect.RemainDurationTurn} 回合！";
                        if (effect.RemainDurationTurn <= 0)
                        {
                            effect.RemainDurationTurn = 0;
                            remove = true;
                        }
                    }
                    if (remove && character.Effects.Remove(effect))
                    {
                        FireEffect(effect, nameof(Effect.OnEffectLost), e => e.OnEffectLost(new HookContext(this, character)), character);
                        description += $"\r\n[ {character} ] 失去了 [ {effect.Name} ] 效果。";
                    }
                    WriteLine($"[ {character} ] 的{CharacterSet.GetPrimaryAttributeName(effect.ExemptionType)}豁免检定通过！{description}");
                }
                OnCharacterExemptionEvent(new ImmuneContext(this, character) { Source = source, Skill = effect.Skill, Item = effect.Skill.Item, IsEvade = isEvade });
            }
            return exempted;
        }

        #endregion

        #region 数据统计

        /// <summary>
        /// 计算角色的数据
        /// </summary>
        public void CalculateCharacterDamageStatistics(Character character, Character characterTaken, double damage, DamageType damageType, double takenDamage = -1)
        {
            if (takenDamage == -1) takenDamage = damage;
            if (character.Master != null)
            {
                character = character.Master;
            }
            if (characterTaken.Master != null)
            {
                characterTaken = characterTaken.Master;
            }
            if (_stats.TryGetValue(character, out CharacterStatistics? stats) && stats != null)
            {
                if (damageType == DamageType.True)
                {
                    stats.TotalTrueDamage += damage;
                }
                else if (damageType == DamageType.Magical)
                {
                    stats.TotalMagicDamage += damage;
                }
                else
                {
                    stats.TotalPhysicalDamage += damage;
                }
                stats.TotalDamage += damage;
            }
            if (_stats.TryGetValue(characterTaken, out CharacterStatistics? statsTaken) && statsTaken != null)
            {
                if (damageType == DamageType.True)
                {
                    statsTaken.TotalTakenTrueDamage = Calculation.Round2Digits(statsTaken.TotalTakenTrueDamage + takenDamage);
                }
                else if (damageType == DamageType.Magical)
                {
                    statsTaken.TotalTakenMagicDamage = Calculation.Round2Digits(statsTaken.TotalTakenMagicDamage + takenDamage);
                }
                else
                {
                    statsTaken.TotalTakenPhysicalDamage = Calculation.Round2Digits(statsTaken.TotalTakenPhysicalDamage + takenDamage);
                }
                statsTaken.TotalTakenDamage = Calculation.Round2Digits(statsTaken.TotalTakenDamage + takenDamage);
            }
            if (LastRound.Damages.TryGetValue(characterTaken, out double damageTotal))
            {
                LastRound.Damages[characterTaken] = damageTotal + damage;
            }
            else
            {
                LastRound.Damages[characterTaken] = damage;
            }
            RecordDamageDetails(LastRound.DamageDetails, characterTaken, damageType, damage);
            if (_currentAction != null)
            {
                if (_currentAction.Damages.TryGetValue(characterTaken, out double actionDamage))
                {
                    _currentAction.Damages[characterTaken] = actionDamage + damage;
                }
                else
                {
                    _currentAction.Damages[characterTaken] = damage;
                }
                RecordDamageDetails(_currentAction.DamageDetails, characterTaken, damageType, damage);
            }
        }

        /// <summary>
        /// 将伤害值按类型分桶累加到明细记录中
        /// </summary>
        /// <param name="details"></param>
        /// <param name="characterTaken"></param>
        /// <param name="damageType"></param>
        /// <param name="damage"></param>
        private static void RecordDamageDetails(Dictionary<Character, Dictionary<DamageType, double>> details, Character characterTaken, DamageType damageType, double damage)
        {
            if (!details.TryGetValue(characterTaken, out Dictionary<DamageType, double>? buckets) || buckets is null)
            {
                buckets = [];
                details[characterTaken] = buckets;
            }
            buckets[damageType] = buckets.TryGetValue(damageType, out double total) ? total + damage : damage;
        }

        #endregion

        #region 其他辅助方法

        /// <summary>
        /// 装备物品
        /// </summary>
        /// <param name="character"></param>
        /// <param name="item"></param>
        public void Equip(Character character, Item item)
        {
            if (character.Equip(item))
            {
                EquipSlotType type = item.EquipSlotType;
                WriteLine($"[ {character} ] 装备了 [ {item.Name} ]。" + (type != EquipSlotType.None ? $"（{ItemSet.GetEquipSlotTypeName(type)} 栏位）" : ""));
            }
        }

        /// <summary>
        /// 装备物品到指定栏位，并返回被替换的装备（如果有的话）
        /// </summary>
        /// <param name="character"></param>
        /// <param name="type"></param>
        /// <param name="item"></param>
        /// <param name="previous"></param>
        public void Equip(Character character, EquipSlotType type, Item item, out Item? previous)
        {
            if (character.Equip(item, type, out previous))
            {
                WriteLine($"[ {character} ] 装备了 [ {item.Name} ]。（{ItemSet.GetEquipSlotTypeName(type)} 栏位）");
            }
        }

        /// <summary>
        /// 取消装备，并返回被替换的装备（如果有的话）
        /// </summary>
        /// <param name="character"></param>
        /// <param name="type"></param>
        /// <returns></returns>
        public Item? UnEquip(Character character, EquipSlotType type)
        {
            Item? item = character.UnEquip(type);
            if (item != null)
            {
                WriteLine($"[ {character} ] 取消装备了 [ {item.Name} ]。（{ItemSet.GetEquipSlotTypeName(type)} 栏位）");
            }
            return item;
        }

        /// <summary>
        /// 向角色（或控制该角色的玩家）进行询问并取得答复
        /// </summary>
        /// <param name="character"></param>
        /// <param name="options"></param>
        /// <returns>非 null 的答复，参见 <see cref="InquiryResponse.Source"/> 区分其来源</returns>
        public InquiryResponse Inquiry(Character character, InquiryOptions options)
        {
            if (!_decisionPoints.TryGetValue(character, out DecisionPoints? dp) || dp is null)
            {
                dp = new();
                _decisionPoints[character] = dp;
            }
            InquiryContext inquiryCtx = new(this, character, options) { DP = dp };

            // 外部事件
            inquiryCtx.Response = OnCharacterInquiryEvent(inquiryCtx);
            inquiryCtx.Response?.Source = InquiryResponseSource.External;

            // 特效钩子：可补充或改写答复，优先级高于外部事件
            InquiryResponse? beforeEffectHooks = inquiryCtx.Response;
            TriggerOnCharacterInquiry(character, inquiryCtx);
            if (inquiryCtx.Response != null && !ReferenceEquals(inquiryCtx.Response, beforeEffectHooks))
            {
                inquiryCtx.Response.Source = InquiryResponseSource.Effect;
            }

            // 兜底阶段：自定义决策器 → AI → 内置默认规则
            InquiryResponse response = inquiryCtx.Response ?? ResolveInquiryFallback(inquiryCtx);

            // 合法性校验，非法则回退到内置默认规则
            if (!IsInquiryResponseValid(response, options))
            {
                response = new InquiryResponse(options, InquiryResponseSource.Default);
            }

            inquiryCtx.Response = response;
            // 记录询问概要，供回放与日志展示：回合记录汇总一份，当前操作记录再绑一份
            LastRound.AddInquiry(character, options, response);
            if (_currentAction is ActionRecord action)
            {
                action.AddInquiry(character, options, response);
            }
            return response;
        }

        /// <summary>
        /// 询问的兜底阶段：外部事件与特效钩子都未给出答复时，决定最终结果
        /// <para>依次为：自定义决策器 <see cref="InquiryOptions.FallbackResolver"/> → AI 控制器 → 内置默认规则</para>
        /// </summary>
        /// <param name="ctx"></param>
        /// <returns>非 null 的答复</returns>
        private InquiryResponse ResolveInquiryFallback(InquiryContext ctx)
        {
            // 自定义决策器：模组或上层提供，可用于桥接外部 AI 逻辑
            if (ctx.Options.FallbackResolver?.Invoke(ctx) is InquiryResponse custom)
            {
                custom.Source = InquiryResponseSource.Custom;
                return custom;
            }

            // AI 控制器接入点：AI 托管角色在无外部答复时由 AI 给出答复。
            // 来源由 AIController 自行标注（模组接管为 Custom，内置规则为 AI），此处不再覆盖
            if (AI?.ResolveInquiry(ctx) is InquiryResponse aiResponse)
            {
                return aiResponse;
            }

            return new InquiryResponse(ctx.Options, InquiryResponseSource.Default);
        }

        /// <summary>
        /// 校验答复是否符合询问选项的结构约束
        /// <para>选择类要求所有选项都来自 <see cref="InquiryOptions.Choices"/>；数值类要求落在 <see cref="InquiryOptions.MinNumberValue"/> 与 <see cref="InquiryOptions.MaxNumberValue"/> 之间。</para>
        /// </summary>
        /// <param name="response">待校验的答复</param>
        /// <param name="options">发起询问时的选项</param>
        /// <returns>合法返回 true；非法则应由调用方回退到默认答复</returns>
        private static bool IsInquiryResponseValid(InquiryResponse response, InquiryOptions options)
        {
            // 明确取消属于有效答复，不参与结构性校验
            if (response.Cancel) return true;

            return options.InquiryType switch
            {
                InquiryType.Choice or InquiryType.MultipleChoice or InquiryType.BinaryChoice => response.Choices.Count > 0 && response.Choices.All(options.Choices.ContainsKey),
                InquiryType.NumberInput => options.MaxNumberValue <= options.MinNumberValue || (response.NumberResult >= options.MinNumberValue && response.NumberResult <= options.MaxNumberValue),
                _ => true,
            };
        }

        /// <summary>
        /// 记录角色被施加的特效类型（同时写入回合级 <see cref="LastRound"/> 与当前操作级 <see cref="CurrentAction"/> 记录，供回放展示）<para/>
        /// 相比直接调用 <see cref="RoundRecord.AddApplyEffects(Character, IEnumerable{EffectType})"/>，此方法确保特效同时出现在行动记录中
        /// </summary>
        /// <param name="character">被施加特效的角色</param>
        /// <param name="types">特效类型列表</param>
        public void AddApplyEffects(Character character, params EffectType[] types)
        {
            LastRound.AddApplyEffects(character, types);
            if (_currentAction is ActionRecord action)
            {
                action.AddApplyEffects(character, types);
            }
        }

        #endregion

        #region 事件

        public delegate bool TurnStartEventHandler(TurnContext ctx);
        /// <summary>
        /// 回合开始事件
        /// </summary>
        public event TurnStartEventHandler? TurnStartEvent;
        /// <summary>
        /// 回合开始事件
        /// </summary>
        /// <param name="ctx"></param>
        /// <returns></returns>
        protected bool OnTurnStartEvent(TurnContext ctx)
        {
            return TurnStartEvent?.Invoke(ctx) ?? true;
        }

        public delegate void TurnEndEventHandler(TurnContext ctx);
        /// <summary>
        /// 回合结束事件
        /// </summary>
        public event TurnEndEventHandler? TurnEndEvent;
        /// <summary>
        /// 回合结束事件
        /// </summary>
        /// <param name="ctx"></param>
        /// <returns></returns>
        protected void OnTurnEndEvent(TurnContext ctx)
        {
            TurnEndEvent?.Invoke(ctx);
        }

        public delegate void RoundRewardEventHandler(RoundRewardContext ctx);
        /// <summary>
        /// 回合奖励获得（发放）前事件
        /// </summary>
        public event RoundRewardEventHandler? RoundRewardGainedBeforeEvent;
        /// <summary>
        /// 回合奖励获得（发放）前事件
        /// </summary>
        /// <param name="ctx"></param>
        protected void OnRoundRewardGainedBeforeEvent(RoundRewardContext ctx)
        {
            RoundRewardGainedBeforeEvent?.Invoke(ctx);
        }

        /// <summary>
        /// 回合奖励获得（发放）后事件
        /// </summary>
        public event RoundRewardEventHandler? RoundRewardGainedAfterEvent;
        /// <summary>
        /// 回合奖励获得（发放）后事件
        /// </summary>
        /// <param name="ctx"></param>
        protected void OnRoundRewardGainedAfterEvent(RoundRewardContext ctx)
        {
            RoundRewardGainedAfterEvent?.Invoke(ctx);
        }

        /// <summary>
        /// 回合奖励移除前事件
        /// </summary>
        public event RoundRewardEventHandler? RoundRewardLostBeforeEvent;
        /// <summary>
        /// 回合奖励移除前事件
        /// </summary>
        /// <param name="ctx"></param>
        protected void OnRoundRewardLostBeforeEvent(RoundRewardContext ctx)
        {
            RoundRewardLostBeforeEvent?.Invoke(ctx);
        }

        /// <summary>
        /// 回合奖励移除后事件
        /// </summary>
        public event RoundRewardEventHandler? RoundRewardLostAfterEvent;
        /// <summary>
        /// 回合奖励移除后事件
        /// </summary>
        /// <param name="ctx"></param>
        protected void OnRoundRewardLostAfterEvent(RoundRewardContext ctx)
        {
            RoundRewardLostAfterEvent?.Invoke(ctx);
        }

        /// <summary>
        /// 回合奖励被夺取前事件
        /// </summary>
        public event RoundRewardEventHandler? RoundRewardStolenBeforeEvent;
        /// <summary>
        /// 回合奖励被夺取前事件
        /// </summary>
        /// <param name="ctx"></param>
        protected void OnRoundRewardStolenBeforeEvent(RoundRewardContext ctx)
        {
            RoundRewardStolenBeforeEvent?.Invoke(ctx);
        }

        /// <summary>
        /// 回合奖励被夺取后事件
        /// </summary>
        public event RoundRewardEventHandler? RoundRewardStolenAfterEvent;
        /// <summary>
        /// 回合奖励被夺取后事件
        /// </summary>
        /// <param name="ctx"></param>
        protected void OnRoundRewardStolenAfterEvent(RoundRewardContext ctx)
        {
            RoundRewardStolenAfterEvent?.Invoke(ctx);
        }

        public delegate CharacterActionType DecideActionEventHandler(TurnContext ctx);
        /// <summary>
        /// 决定角色的行动事件
        /// </summary>
        public event DecideActionEventHandler? DecideActionEvent;
        /// <summary>
        /// 决定角色的行动事件
        /// </summary>
        /// <param name="ctx"></param>
        /// <returns></returns>
        protected CharacterActionType OnDecideActionEvent(TurnContext ctx)
        {
            return DecideActionEvent?.Invoke(ctx) ?? CharacterActionType.None;
        }

        public delegate Skill? SelectSkillEventHandler(SelectionContext ctx);
        /// <summary>
        /// 角色需要选择一个技能
        /// </summary>
        public event SelectSkillEventHandler? SelectSkillEvent;
        /// <summary>
        /// 角色需要选择一个技能
        /// </summary>
        /// <param name="ctx"></param>
        /// <returns></returns>
        protected Skill? OnSelectSkillEvent(SelectionContext ctx)
        {
            return SelectSkillEvent?.Invoke(ctx) ?? null;
        }

        public delegate Item? SelectItemEventHandler(SelectionContext ctx);
        /// <summary>
        /// 角色需要选择一个物品
        /// </summary>
        public event SelectItemEventHandler? SelectItemEvent;
        /// <summary>
        /// 角色需要选择一个物品
        /// </summary>
        /// <param name="ctx"></param>
        /// <returns></returns>
        protected Item? OnSelectItemEvent(SelectionContext ctx)
        {
            return SelectItemEvent?.Invoke(ctx) ?? null;
        }

        public delegate Grid SelectTargetGridEventHandler(SelectionContext ctx);
        /// <summary>
        /// 选取移动目标事件
        /// </summary>
        public event SelectTargetGridEventHandler? SelectTargetGridEvent;
        /// <summary>
        /// 选取移动目标事件
        /// </summary>
        /// <param name="ctx"></param>
        /// <returns></returns>
        protected Grid OnSelectTargetGridEvent(SelectionContext ctx)
        {
            return SelectTargetGridEvent?.Invoke(ctx) ?? Grid.Empty;
        }

        public delegate List<Character> SelectSkillTargetsEventHandler(SelectionContext ctx);
        /// <summary>
        /// 选取技能目标事件
        /// </summary>
        public event SelectSkillTargetsEventHandler? SelectSkillTargetsEvent;
        /// <summary>
        /// 选取技能目标事件
        /// </summary>
        /// <param name="ctx"></param>
        /// <returns></returns>
        protected List<Character> OnSelectSkillTargetsEvent(SelectionContext ctx)
        {
            return SelectSkillTargetsEvent?.Invoke(ctx) ?? [];
        }

        public delegate List<Grid> SelectNonDirectionalSkillTargetsEventHandler(SelectionContext ctx);
        /// <summary>
        /// 选取非指向性技能目标事件
        /// </summary>
        public event SelectNonDirectionalSkillTargetsEventHandler? SelectNonDirectionalSkillTargetsEvent;
        /// <summary>
        /// 选取非指向性技能目标事件
        /// </summary>
        /// <param name="ctx"></param>
        /// <returns></returns>
        protected List<Grid> OnSelectNonDirectionalSkillTargetsEvent(SelectionContext ctx)
        {
            return SelectNonDirectionalSkillTargetsEvent?.Invoke(ctx) ?? [];
        }

        public delegate List<Character> SelectNormalAttackTargetsEventHandler(SelectionContext ctx);
        /// <summary>
        /// 选取普通攻击目标事件
        /// </summary>
        public event SelectNormalAttackTargetsEventHandler? SelectNormalAttackTargetsEvent;
        /// <summary>
        /// 选取普通攻击目标事件
        /// </summary>
        /// <param name="ctx"></param>
        /// <returns></returns>
        protected List<Character> OnSelectNormalAttackTargetsEvent(SelectionContext ctx)
        {
            return SelectNormalAttackTargetsEvent?.Invoke(ctx) ?? [];
        }

        public delegate void InterruptCastingEventHandler(SkillCastContext ctx);
        /// <summary>
        /// 打断施法事件
        /// </summary>
        public event InterruptCastingEventHandler? InterruptCastingEvent;
        /// <summary>
        /// 打断施法事件
        /// </summary>
        /// <param name="ctx"></param>
        /// <returns></returns>
        protected void OnInterruptCastingEvent(SkillCastContext ctx)
        {
            InterruptCastingEvent?.Invoke(ctx);
        }

        public delegate bool DeathCalculationEventHandler(DeathContext ctx);
        /// <summary>
        /// 死亡结算事件
        /// </summary>
        public event DeathCalculationEventHandler? DeathCalculationEvent;
        /// <summary>
        /// 死亡结算事件
        /// </summary>
        /// <param name="ctx"></param>
        /// <returns></returns>
        protected bool OnDeathCalculationEvent(DeathContext ctx)
        {
            return DeathCalculationEvent?.Invoke(ctx) ?? true;
        }

        public delegate bool DeathCalculationByTeammateEventHandler(DeathContext ctx);
        /// <summary>
        /// 死亡结算（击杀队友）事件
        /// </summary>
        public event DeathCalculationByTeammateEventHandler? DeathCalculationByTeammateEvent;
        /// <summary>
        /// 死亡结算（击杀队友）事件
        /// </summary>
        /// <param name="ctx"></param>
        /// <returns></returns>
        protected bool OnDeathCalculationByTeammateEvent(DeathContext ctx)
        {
            return DeathCalculationByTeammateEvent?.Invoke(ctx) ?? true;
        }

        public delegate bool CharacterDeathEventHandler(DeathContext ctx);
        /// <summary>
        /// 角色死亡事件，此事件位于 <see cref="DeathCalculation"/> 之后
        /// </summary>
        public event CharacterDeathEventHandler? CharacterDeathEvent;
        /// <summary>
        /// 角色死亡事件，此事件位于 <see cref="DeathCalculation"/> 之后
        /// </summary>
        /// <param name="ctx"></param>
        /// <returns></returns>
        protected bool OnCharacterDeathEvent(DeathContext ctx)
        {
            return CharacterDeathEvent?.Invoke(ctx) ?? true;
        }

        public delegate void HealToTargetEventHandler(HealContext ctx);
        /// <summary>
        /// 治疗事件
        /// </summary>
        public event HealToTargetEventHandler? HealToTargetEvent;
        /// <summary>
        /// 治疗事件
        /// </summary>
        /// <param name="ctx"></param>
        /// <returns></returns>
        protected void OnHealToTargetEvent(HealContext ctx)
        {
            HealToTargetEvent?.Invoke(ctx);
        }

        public delegate void DamageToEnemyEventHandler(DamageContext ctx);
        /// <summary>
        /// 造成伤害事件
        /// </summary>
        public event DamageToEnemyEventHandler? DamageToEnemyEvent;
        /// <summary>
        /// 造成伤害事件
        /// </summary>
        /// <param name="ctx"></param>
        /// <returns></returns>
        protected void OnDamageToEnemyEvent(DamageContext ctx)
        {
            DamageToEnemyEvent?.Invoke(ctx);
        }

        public delegate void CharacterNormalAttackEventHandler(NormalAttackContext ctx);
        /// <summary>
        /// 角色普通攻击事件
        /// </summary>
        public event CharacterNormalAttackEventHandler? CharacterNormalAttackEvent;
        /// <summary>
        /// 角色普通攻击事件
        /// </summary>
        /// <param name="ctx"></param>
        /// <returns></returns>
        protected void OnCharacterNormalAttackEvent(NormalAttackContext ctx)
        {
            CharacterNormalAttackEvent?.Invoke(ctx);
        }

        public delegate void CharacterPreCastSkillEventHandler(SkillCastContext ctx);
        /// <summary>
        /// 角色吟唱技能事件（包括直接释放战技）
        /// </summary>
        public event CharacterPreCastSkillEventHandler? CharacterPreCastSkillEvent;
        /// <summary>
        /// 角色吟唱技能事件（包括直接释放战技）
        /// </summary>
        /// <param name="ctx"></param>
        /// <returns></returns>
        protected void OnCharacterPreCastSkillEvent(SkillCastContext ctx)
        {
            CharacterPreCastSkillEvent?.Invoke(ctx);
        }

        public delegate void CharacterCastSkillEventHandler(SkillCastContext ctx);
        /// <summary>
        /// 角色释放技能事件
        /// </summary>
        public event CharacterCastSkillEventHandler? CharacterCastSkillEvent;
        /// <summary>
        /// 角色释放技能事件
        /// </summary>
        /// <param name="ctx"></param>
        /// <returns></returns>
        protected void OnCharacterCastSkillEvent(SkillCastContext ctx)
        {
            CharacterCastSkillEvent?.Invoke(ctx);
        }

        public delegate void CharacterUseItemEventHandler(ItemUseContext ctx);
        /// <summary>
        /// 角色使用物品事件
        /// </summary>
        public event CharacterUseItemEventHandler? CharacterUseItemEvent;
        /// <summary>
        /// 角色使用物品事件
        /// </summary>
        /// <param name="ctx"></param>
        /// <returns></returns>
        protected void OnCharacterUseItemEvent(ItemUseContext ctx)
        {
            CharacterUseItemEvent?.Invoke(ctx);
        }

        public delegate void CharacterCastItemSkillEventHandler(SkillCastContext ctx);
        /// <summary>
        /// 角色释放物品的技能事件
        /// </summary>
        public event CharacterCastItemSkillEventHandler? CharacterCastItemSkillEvent;
        /// <summary>
        /// 角色释放物品的技能事件
        /// </summary>
        /// <param name="ctx"></param>
        /// <returns></returns>
        protected void OnCharacterCastItemSkillEvent(SkillCastContext ctx)
        {
            CharacterCastItemSkillEvent?.Invoke(ctx);
        }

        public delegate void CharacterImmunedEventHandler(ImmuneContext ctx);
        /// <summary>
        /// 角色免疫事件
        /// </summary>
        public event CharacterImmunedEventHandler? CharacterImmunedEvent;
        /// <summary>
        /// 角色免疫事件
        /// </summary>
        /// <param name="ctx"></param>
        /// <returns></returns>
        protected void OnCharacterImmunedEvent(ImmuneContext ctx)
        {
            CharacterImmunedEvent?.Invoke(ctx);
        }

        public delegate void CharacterExemptionEventHandler(ImmuneContext ctx);
        /// <summary>
        /// 角色豁免事件
        /// </summary>
        public event CharacterExemptionEventHandler? CharacterExemptionEvent;
        /// <summary>
        /// 角色豁免事件
        /// </summary>
        /// <param name="ctx"></param>
        /// <returns></returns>
        protected void OnCharacterExemptionEvent(ImmuneContext ctx)
        {
            CharacterExemptionEvent?.Invoke(ctx);
        }

        public delegate void CharacterDoNothingEventHandler(ActionContext ctx);
        /// <summary>
        /// 角色主动结束回合事件（区别于放弃行动，这个是主动的）
        /// </summary>
        public event CharacterDoNothingEventHandler? CharacterDoNothingEvent;
        /// <summary>
        /// 角色主动结束回合事件（区别于放弃行动，这个是主动的）
        /// </summary>
        /// <param name="ctx"></param>
        /// <returns></returns>
        protected void OnCharacterDoNothingEvent(ActionContext ctx)
        {
            CharacterDoNothingEvent?.Invoke(ctx);
        }

        public delegate void CharacterGiveUpEventHandler(ActionContext ctx);
        /// <summary>
        /// 角色放弃行动事件
        /// </summary>
        public event CharacterGiveUpEventHandler? CharacterGiveUpEvent;
        /// <summary>
        /// 角色放弃行动事件
        /// </summary>
        /// <param name="ctx"></param>
        /// <returns></returns>
        protected void OnCharacterGiveUpEvent(ActionContext ctx)
        {
            CharacterGiveUpEvent?.Invoke(ctx);
        }

        public delegate void CharacterMoveEventHandler(MoveContext ctx);
        /// <summary>
        /// 角色移动事件
        /// </summary>
        public event CharacterMoveEventHandler? CharacterMoveEvent;
        /// <summary>
        /// 角色移动事件
        /// </summary>
        /// <param name="ctx"></param>
        /// <returns></returns>
        protected void OnCharacterMoveEvent(MoveContext ctx)
        {
            CharacterMoveEvent?.Invoke(ctx);
        }

        public delegate void GameStartEventHandler(HookContext ctx);
        /// <summary>
        /// 游戏开始事件
        /// </summary>
        public event GameStartEventHandler? GameStartEvent;
        /// <summary>
        /// 游戏开始事件
        /// </summary>
        /// <param name="ctx"></param>
        /// <returns></returns>
        protected void OnGameStartEvent(HookContext ctx)
        {
            GameStartEvent?.Invoke(ctx);
        }

        public delegate bool GameEndEventHandler(HookContext ctx);
        /// <summary>
        /// 游戏结束事件（<see cref="HookContext.Trigger"/> 为胜者）
        /// </summary>
        public event GameEndEventHandler? GameEndEvent;
        /// <summary>
        /// 游戏结束事件（<see cref="HookContext.Trigger"/> 为胜者）
        /// </summary>
        /// <param name="ctx"></param>
        /// <returns></returns>
        protected bool OnGameEndEvent(HookContext ctx)
        {
            return GameEndEvent?.Invoke(ctx) ?? true;
        }

        public delegate void QueueUpdatedEventHandler(QueueUpdatedContext ctx);
        /// <summary>
        /// 行动顺序表更新事件
        /// </summary>
        public event QueueUpdatedEventHandler? QueueUpdatedEvent;
        /// <summary>
        /// 行动顺序表更新事件
        /// </summary>
        /// <param name="ctx"></param>
        /// <returns></returns>
        protected void OnQueueUpdatedEvent(QueueUpdatedContext ctx)
        {
            QueueUpdatedEvent?.Invoke(ctx);
        }

        public delegate void CharacterActionTakenEventHandler(ActionContext ctx);
        /// <summary>
        /// 角色完成行动事件
        /// </summary>
        public event CharacterActionTakenEventHandler? CharacterActionTakenEvent;
        /// <summary>
        /// 角色完成行动事件
        /// </summary>
        /// <param name="ctx"></param>
        /// <returns></returns>
        protected void OnCharacterActionTakenEvent(ActionContext ctx)
        {
            CharacterActionTakenEvent?.Invoke(ctx);
        }

        public delegate void CharacterDecisionCompletedEventHandler(ActionContext ctx);
        /// <summary>
        /// 角色完成决策事件
        /// </summary>
        public event CharacterDecisionCompletedEventHandler? CharacterDecisionCompletedEvent;
        /// <summary>
        /// 角色完成决策事件
        /// </summary>
        /// <param name="ctx"></param>
        /// <returns></returns>
        protected void OnCharacterDecisionCompletedEvent(ActionContext ctx)
        {
            CharacterDecisionCompletedEvent?.Invoke(ctx);
        }

        /// <summary>
        /// 角色询问反应事件处理器
        /// <para>返回 null 表示无人应答，交由后续的兜底阶段处理</para>
        /// </summary>
        public delegate InquiryResponse? CharacterInquiryEventHandler(InquiryContext ctx);
        /// <summary>
        /// 角色询问反应事件
        /// </summary>
        public event CharacterInquiryEventHandler? CharacterInquiryEvent;
        /// <summary>
        /// 角色询问反应事件
        /// </summary>
        /// <param name="ctx"></param>
        /// <returns>无人应答（无订阅者或订阅者返回 null）时为 null</returns>
        protected InquiryResponse? OnCharacterInquiryEvent(InquiryContext ctx)
        {
            return CharacterInquiryEvent?.Invoke(ctx);
        }

        #endregion
    }
}
