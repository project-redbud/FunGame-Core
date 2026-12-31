# 行动顺序表与时间流逝

> 上级：[队列与回合](README.md) ｜ 源码：`src/Model/Queue/GamingQueue.cs`
> 相关测试：`ActionQueueTests`、`ChainActionRegressionTests`

## 一句话结论

顺序表不是「轮次表」，而是**一条按剩余硬直升序的队列**：谁的时间先到 0，谁先动；没人到 0 就推进时间。

## 角色身份：`AllocateCharacterGuid()` / `InitCharacters()`

`Character.Guid` 在进入对局时不是逐局随机值：`GamingQueue.InitCharacters(characters, regenerateGuids)` 在重新生成身份时，按本局 `Seed` 与队列内单调递增的分配序号派生 Guid，同一 `Seed` 且分配顺序一致时得到相同序列。`regenerateGuids: false` 保留角色原有 Guid，但仍会占用对应序号，避免随后分配的身份与已有角色冲突。

运行期新建角色（如召唤物）在首次进入地图（`GameMap.SetCharacterCurrentGrid` / `RemoveCharacter`）或行动顺序表（`AddCharacter`）时，由队列自动分配本局身份并写入 `Character.Guid`；`GamingQueue.AssignCharacterIdentity(Character)` 可在进入地图或队列前显式绑定身份，重复调用保持首次结果；`GamingQueue.AllocateCharacterGuid()` 只分配下一个确定性 Guid 值，不写入角色。`GameMap.Characters`、`Grid.Characters` 与队列内的字典都以角色 Guid 为键，因此身份必须在首次写入这些集合前确定；对已分配身份的角色再次放入地图或队列不会改写 Guid。分配给角色的 Guid 用于对局内身份与哈希键，不是跨局持久化主键。

每个角色分配身份时同时取得本局稳定入场序号 `QueueEntryOrder`：AI 全体目标与随机同值兜底、行动规划目标排序与决策同分候选的目标序列比较优先使用该序号，未绑定队列的角色再按 Guid 兜底；因此即使角色持有非派生 Guid，目标顺序仍由队列入场顺序决定。

## 确定性随机源：`SplitMix64Random`

队列的 `Random`（`IGamingQueue.Random` 仍为 `Random` 类型）由 `Seed` 构造 `SplitMix64Random`：`Next()`、`Next(int)`、`Next(int, int)`、`NextDouble()`、`NextSingle()`、`NextInt64` 重载与 `NextBytes` 全部由 SplitMix64 的 64 位状态生成，种子按 `unchecked((ulong)(uint)seed)` 映射到初始状态；带范围的取值使用拒绝采样消除模偏差。AI 评估的每格独立随机源（`AIController`）与加权选择的派生随机源（`AIController.Planning`）同样由队列 `Seed` 派生后构造 `SplitMix64Random`。

因此，给 `GamingQueue` 同一份输入（角色、技能、物品、地图等）时，每个 `Seed` 都能完整复现行动、伤害检定与 AI 决策序列；换 `Seed` 则产生不同序列。未显式指定 `Seed` 时由 `Random.Shared.Next()` 生成一次并记录在 `RoundRecord.Seed`，该次生成不属于可复现输入。该保证仅覆盖 `GamingQueue` 内部的随机源，局前抽角色/抽技能等输入准备流程使用各自随机源，不在保证范围内；替换随机算法后，旧版 `System.Random` 产生的历史序列不再与当前版本一致。

## 入队：`AddCharacter(character, hardnessTime, isCheckProtected = true)`

`GamingQueue.cs:636 AddCharacter()` 的完整副作用，逐条都有人踩过：

1. 若该角色没有决策点对象，先按队列常数建一个（`CreateInitialDecisionPoints()`）；
2. `character.GamingQueue = this`；
3. **先把该角色从队列移除**（`_queue.RemoveAll`）→ 重复入队不会产生两个副本，但硬直会被覆盖；
4. 硬直冲突消解：`ResolveConflict` 里 `while` 到唯一，每次 **+0.01**（`Round2Digits`）；
5. 插队保护（见下）；
6. 插入到「第一个硬直严格大于自己」的位置，末尾 `Sort` 兜底；
7. 给所有被插队者累计 `_cutCount`。

> **注意第 3 步的后果**：拿旧硬直做「加一点」的运算时，先读 `HardnessTime[character]` 再入队，
> 否则你读到的是刚被覆盖后的值。跨回合累计硬直请用 `ChangeCharacterHardnessTime`。

## 插队保护

| 字段 | 语义 |
| --- | --- |
| `UseQueueProtected` | 总开关，**默认 `false`** |
| `MaxCutQueueTimes` | 总开关关闭或配置为 0 时返回 0；`-1` → `max(5, 队列长度)`；其他小于 5 的值 → 5 |

被插队次数达到阈值后，该角色「获得保护」：新角色被压到它后面一位，硬直取保护者硬直 `+0.01` 再消解冲突。
调试时可用 `-1` 快速复现保护路径，不要写死在业务里。

## 出队：`NextCharacter()`

`GamingQueue.cs:805 NextCharacter()` 的判定非常严格：**只有队首硬直恰好为 0 才出队**，否则先 `TimeLapse()` 再递归。

出队时会：
- `TotalRound++`；
- `TotalRound > 1` 时把上一回合 `LastRound.Snapshot()` 追加进 `Rounds`；
- 第 1 回合额外建立状态检查点（`Checkpoint`）并触发 `GameStartEvent`；
- 把角色从 `_queue` 移出，并清除它的 `_cutCount`。

队列为空返回 `null`——**调用方负责退出循环**，`NextCharacter` 自己不判断胜负。

## 推进：`TimeLapse()`

`GamingQueue.cs` 的 `TimeLapse()` 推进量 = 队首硬直；若存在复活倒计时且更小，则取复活时间。随后统一结算全场：

1. 快照本轮参与扣减的复活倒计时键；若加载了地图，每轮仅调用一次 `_map.OnTimeElapsed(timeToReduce)`；`BeforeTimeElapsed` 返回 `false` 时跳过本次地图的格子时间流逝结算（不扣格子特效，也不触发 `AfterTimeElapsed`），不影响全局推进；
2. 更新 `TotalTime`；所有角色硬直减去推进量（负值告警并归 0），重新排序；
3. 回血回蓝回能：`HP += HR * elapsed`、`MP += MR * elapsed`、`EP += ER * elapsed`（受特效 `BeforeApplyRecoveryAtTimeLapsing` 干预；`HROverride` / `MROverride` / `EROverride` 可覆盖对应回复量）；
4. 技能 CD 递减、角色特效与格子特效持续时间递减、临时驱散状态恢复；角色特效结算后兜底清理 `ShieldOfEffects` 中特效已不在 `character.Effects` 的绑定；本轮新死亡角色保留在 `_eliminated` 中；
5. 统计 `LiveRound` / `LiveTime` / 各项 `DamagePer*`；仅扣减本轮开始前已存在的复活倒计时，归零后重新入队（本轮新死亡角色不被同一段流逝重复扣减）；
6. 调用 `ProcessCharacterDeath()` 统一处理死亡结算。

队列为空时返回 `0`（不会抛异常，可安全用于空队列探测）。

## 处理回合：`ProcessTurn(character)`

`GamingQueue.cs:1118 ProcessTurn()`：

- 返回值**只**表示「游戏是否已结束」（内部 `_isGameEnd`）；正常回合返回 `false`；
- 若 `_isInRound || _executingChainAction` 为真，直接抛 `InvalidOperationException("不能嵌套处理角色回合。")`
  ——**不要在事件钩子里回调 `ProcessTurn`**；
- `finally` 中清理本回合的临时决策点配额（见[决策点](decision-points.md)）。

回合内的决策顺序：`TurnStartEvent` →（可被事件接管）→ `DecideActionEvent` → AI 控制器 → 概率兜底
→ 目标选择事件 → 执行 → `TurnEndEvent`。

## 复活与击杀奖励配置

### 复活时间与硬直

`EquilibriumConstant` 提供以下可配置项，默认值保持既有公式：

| 属性 | 默认值 | 说明 |
| --- | ---: | --- |
| `RespawnTimeMax` | 30 | 复活时间上限 |
| `RespawnTimeLevelFactor` | 0.15 | 角色等级系数 |
| `RespawnTimeTimesFactor` | 0.87 | 已复活次数系数 |
| `RespawnTimeExtraPerKillStreak` | 1 | 死者连杀数大于 1 时，每多 1 次连杀增加的复活时间 |
| `InitialRespawnTime` | 5 | 初始已死亡角色的复活倒计时 |
| `RespawnHardnessTime` | 5 | 复活后的硬直时间 |

`GetRespawnTime` 的公式为 `Round2Digits(Min(RespawnTimeMax, Level * RespawnTimeLevelFactor + 已复活次数 * RespawnTimeTimesFactor + Max(0, 死者连杀数 - 1) * RespawnTimeExtraPerKillStreak))`。连杀数在移除死者前读取；`GetRespawnTime` 仍为 `protected virtual`，子类重写优先。

### 金币分成

`DeathCalculation` 内的击杀奖励参数同样来自 `EquilibriumConstant`：`KillRewardBase`（300）、`KillRewardTotalMax`（425）、`AssistRewardMax`（320）、`AssistMinContribution`（0.1）、`AssistDamageWindow`（30）、`AssistNonDamageWindow`（20）、`LevelDifferenceRewardPerLevel`（10）、`EarnedMoneyDifferenceRewardRate`（0.25）、`EarnedMoneyDifferenceRewardMax`（300）、`ShutdownRewardPerStreak`（60）、`FirstBloodBonus`（200）、`TeammateKillPenalty`（200）。击杀队友惩罚会从 `_earnedMoney` 扣除全额，并同步从 `User.Inventory.Credits` 扣除，最低扣到 0。

### 击杀播报虚方法

击杀播报可分别重写以下 `protected virtual` 方法；默认实现把文本写入 `RoundRecord`、当前操作消息与 `WriteLine`，重写可自定义文案或屏蔽播报，不影响金币、统计与连杀计数：

| 方法 | 时机 | 默认写入字段 |
| --- | --- | --- |
| `AnnounceKill(KillAnnouncementContext)` | 一阶段：杀死了/终结了 | `RoundRecord.DeathContinuousKilling` |
| `AnnounceKillStreak(KillStreakAnnouncementContext)` | 二阶段：完成了一次/正在/已经（连杀数 > 1） | `RoundRecord.ActorContinuousKilling` |
| `AnnounceFirstBlood(FirstBloodAnnouncementContext)` | 全场首次击杀 | `RoundRecord.ActorContinuousKilling` |
| `AnnounceTeammateKill(TeammateKillAnnouncementContext)` | 击杀队友（反补） | `RoundRecord.DeathContinuousKilling` |

## 相关测试

| 用例 | 断言要点 |
| --- | --- |
| `ActionQueueTests.InitActionQueue_OrdersBySpeedDescending` | 速度降序 + 硬直 `0 / .1 / .2 / .3` |
| `ActionQueueTests.InitCharacters_SameSeedDerivesSameCharacterGuids` | 同种子同列表得到相同 Guid 序列，且与 `Original` 键一致 |
| `ActionQueueTests.InitCharacters_DifferentSeedDerivesDifferentCharacterGuids` | 不同种子派生不同 Guid |
| `ActionQueueTests.InitCharacters_WithoutGuidRegenerationPreservesGuidAndConsumesOrdinal` | 保留原 Guid 且后续分配序号不冲突 |
| `ActionQueueTests.AllocateCharacterGuid_SameSeedProducesFixedSequence` | 同种子分配序列固定且互不重复 |
| `ActionQueueTests.AddCharacter_AssignsDeterministicIdentityToRuntimeCharacter` | 运行期角色首次入队自动获得同种子确定身份 |
| `ActionQueueTests.SetCharacterCurrentGrid_AssignsDeterministicIdentityBeforeMapInsertion` | 运行期角色入地图前自动获得身份并作为地图键查找 |
| `ActionQueueTests.AssignCharacterIdentity_BindsOnceAndConsumesNextOrdinal` | 显式绑定幂等且后续分配不重复 |
| `AllTargetSelectionTests.AllTargets_OrderUsesQueueEntryOrderInsteadOfGuid` | 全体目标顺序按队列入场序号而非 Guid 排列 |
| `SeedReproducibilityTests.QueueConstructors_UseSplitMix64RandomAndRepeatForSameSeed` | 各队列构造函数统一使用 SplitMix64 且同种子序列一致 |
| `SeedReproducibilityTests.QueueRandom_DifferentSeedsProduceDistinctStreams` | 多种子随机流两两不同 |
| `SeedReproducibilityTests.BossBattle_SameInputAndSeed_Repeats` | 固定输入下多种子完整战斗逐动作复现 |
| `QueueRuleConfigTests` | 复活时间/硬直公式与配置、击杀奖励分成与补偿、击杀播报四类虚方法的默认输出与独立重写 |
| `ActionQueueTests.AddCharacter_ResolvesHardnessConflictWithEpsilon` | 同值硬直 → `1.01` |
| `ActionQueueTests.NextCharacter_AdvancesTimeUntilHeadIsReady` | 硬直 3 → `TotalTime == 3`，队首出队后队列空 |
| `ActionQueueTests.NextCharacter_ArchivesPreviousRoundOnNewTurn` | 第 2 次出队时 `Rounds` 出现 `Round == 1` 的快照 |
| `ActionQueueTests.ProcessTurn_RejectsNestedTurnProcessing` | 嵌套调用抛 `InvalidOperationException` |
| `ActionQueueTests.TurnStartEvent_CanTakeOverTheWholeTurn` | 事件返回 `false` → 跳过决策、无动作记录 |
| `ChangeCharacterHardnessTime_AppliesAbsoluteAndPercentageValue` | 绝对值/百分比、下限归 0、队列外角色被忽略 |
