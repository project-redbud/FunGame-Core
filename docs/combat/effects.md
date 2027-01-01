# 特效钩子

> 上级：[战斗结算](README.md) ｜ 源码：`src/Entity/Skill/Effect.cs`、`GamingQueue.EffectDispatch.cs`、`Api/EffectHookCache.cs`、`Model/EffectResult/`
> 相关测试：`EffectTests`、`DamageCalculationTests.EffectHooks_*`

## 一句话结论

特效 = 一组可重写的钩子 + 一个「挂到谁身上」的归属。框架在每个管线节点构造一次上下文，
依次流经**事件 → 技能分发 → 特效钩子**；钩子的返回值通过 `EffectResult` 里的记录类型聚合。

## 钩子分类（`Effect.cs`）

| 域 | 代表钩子 |
| --- | --- |
| 伤害 | `AlterDamageTypeBeforeCalculation`、`AlterExpectedDamageBeforeCalculation`、`AlterActualDamageAfterCalculation`、`OnApplyDamage`、`AfterDamageCalculation` |
| 检定 | `BeforeEvadeCheck`、`OnEvadedTriggered`、`BeforeCriticalCheck`、`OnCriticalDamageTriggered` |
| 技能施放 | `BeforeSkillCasted`、`OnSkillCasting`、`OnSkillCasted`、`BeforeSkillCastWillBeInterrupted`、`OnSkillCastInterrupted` |
| 持续与时间 | `OnTimeElapsed`、`BeforeApplyRecoveryAtTimeLapsing`、`OnTurnStart` / `OnTurnEnd` |
| 生命周期 | `OnEffectGained`、`OnEffectLost`、`OnAttributeChanged`、`OnOwnerLevelUp` |
| 驱散/免疫/豁免 | `OnDispellingEffect`、`OnEffectIsBeingDispelled`、`OnImmuneCheck`、`OnDamageImmuneCheck`、`OnExemptionCheck` |
| 护盾/偷取/能量 | `BeforeShieldCalculation`、`OnShieldBroken`、`BeforeLifesteal`、`AlterEPAfterDamage` |
| 行动与回合 | `AlterActionTypeBeforeAction`、`AlterHardnessTimeAfterNormalAttack`、`AfterCharacterMove` |
| 回合奖励 | `OnRoundRewardGained` / `Lost` / `Stolen` |

## 回读对象的聚合语义（**最容易写错的地方**）

`Model/EffectResult/` 下的 `readonly record struct` 都带聚合标注，含义固定：

| 标注 | 含义 | 例 |
| --- | --- | --- |
| **SUM** | 各特效的数值累加 | `AlterActualDamageResult.DamageDelta` |
| **OR** | 任一特效返回 `true` 即生效 | `OnEvadedTriggeredResult.IgnoreEvaded`、`OnImmuneCheckResult.IgnoreImmunity` |
| **覆盖后者胜** | 返回非 `null` 时覆盖上下文，后面的特效可再覆盖 | `AlterDamageTypeResult.DamageType`、`AlterHardnessTimeResult.OverrideCheckProtected` |

**返回 `default` 表示不干预**——这是所有结果类型的统一约定，没有副作用。

## 上下文的复用约定

`DamageCalculationOptions.Context`（`internal`）在一次结算内被 `Calculate*Damage` 与 `DamageToEnemy` 共用，
让计算阶段与应用阶段的钩子看到同一份持续更新的快照。复用有明确前提：

> 仅当既有快照的 `Trigger` / `Enemy` 与本次**引用相同**时才复用，否则重建。
> **嵌套伤害（钩子里再造伤害）使用独立的 `DamageCalculationOptions`**，使两次结算互不干扰；`Context` 是内部成员，模组不能直接重置。

同一 options 顺序处理不同施法者或目标时，框架会重建上下文。复用同一施法者和目标的 options 会共享上下文及调试记录，独立或嵌套结算应新建 options。

## 上下文来源字段与动作帧

`HookContext` 提供 `Frame`（`ActionFrame?`）只读快照：`Round`、`TotalTime`、`TurnActor`、`ActionType`、`Skill`、`Item`、`Targets`、`ChainActionRequestId`、`ActionIndex`。

- 队列为 null（局外）时 `Frame` 为 null；有队列时默认取构造时的 `CurrentAction`，没有当前操作则动作字段为默认值；
- `OnCharacterActionStart` 在操作记录创建前触发，目标列表为空、`ActionIndex = 0`；协同行动开始由申请快照填充 `TurnActor`/`Skill`/`Item`/`Targets`/`ChainActionRequestId`/`ActionIndex`；
- `OnCharacterDecisionCompleted` 回填本回合该角色最近一条操作记录；主动结束回合、放弃行动补 `ActionType` 并按角色填充 `TurnActor`，没有对应记录时 `ActionIndex = 0`；
- `TurnActor` 普通行动为行动者，协同行动为回合归属角色；`Frame.ActionType` 取操作记录的实际类型（例如战技为 `CastSkill`），`ActionContext.ActionType` 保留决策动作类型。

伤害、护盾、生命偷取、治疗与死亡上下文补充来源快照：

| 上下文 | 新增字段 | 填充来源 |
| --- | --- | --- |
| `DamageContext` | `SourceSkill`、`SourceItem`、`SourceEffect`、`IsMagicSkill`、`TriggerEffectsEnabled` | 每次 `GetDamageContext` 与伤害事件上下文刷新；`Effect.DamageToEnemy` 写 `SourceEffect = this` 与 `SourceItem = Skill?.Item` |
| `ShieldContext` | `SourceSkill`、`SourceItem`、`SourceEffect`、`IsNormalAttack` | `DamageToEnemy` 的各护盾结算点 |
| `LifestealContext` | `SourceSkill`、`SourceItem`、`SourceEffect`、`IsNormalAttack`、`DamageType`、`MagicType` | 伤害应用阶段 |
| `HealContext` | `SourceSkill`、`SourceItem`、`SourceEffect`、`SourceKind` | `HealToTarget` 的 `skill` 形参与特效入口；生命偷取路径标 `Lifesteal`，有技能时按 `skill.Item` 区分 `Skill`/`Item`，无技能但有来源特效时记 `Effect` |
| `DeathContext` | `DeathGrid`、`DeathTime`、`KillingBlow` | 死亡结算与同队反补事件上下文；`KillingBlow` 取死亡前最近一次有效伤害，死亡处理后清除，复活时也清除；生命流失写入的 `KillingBlow` 带 `IsLifeLoss = true` |
| `ActionContext` | `Skill`、`Item`、`Targets`、`TurnActor`、`ChainActionRequestId`、`ActionIndex` | 按操作记录回填；没有对应记录时 `ActionIndex = 0` |

`HealToTarget` 公开签名不变；队列内部重载额外接收来源分类与来源特效。直接调用队列公开入口且未提供技能或来源特效时，对应来源字段保持 null 或 `HealSourceKind.Unknown`。同队反补的死亡结算事件上下文同样带有 `KillingBlow`。

## 进阶语义：嵌套、多段、施法阶段与低频上下文

除 `DamageContext.IsPercentage` 外，新增字段均为事件时刻的只读快照（`internal set`），未显式声明或无法取得时为 `null` / `0`，不用于伪造推断值。

### 伤害域

| 字段 | 语义 |
| --- | --- |
| `DamageContext.NestedDepth` | 伤害结算嵌套层数：顶层为 `0`，在伤害钩子内新发起的伤害逐层加 1；同一次结算的计算与应用阶段共享同一层数，物理与魔法互相改写的递归属于同一次结算，不额外加层 |
| `DamageCalculationOptions.HitIndex` / `HitCount` | 多段技能当前段索引（从 0 开始）与总段数，由调用方显式声明，未声明为 `null`；Core 不按调用次数自动累加 |
| `DamageContext.HitIndex` / `HitCount` | 从 `DamageCalculationOptions` 透传 |
| `DamageContext.Record` | 伤害应用阶段完成后的 `DamageRecord` 拆解快照；计算阶段与未经过队列的上下文为 `null`；与 `DamageCalculationOptions.GetDamageRecord` 同源，按只读使用 |
| `DamageContext.IsPercentage` | 可写标志：为 `true` 时本次 `AlterExpectedDamageBeforeCalculation` / `AlterActualDamageAfterCalculation` 返回的增量按百分比系数解释，队列按进入该钩子前的伤害基数折算实际金额并记录系数供调试日志显示；每次特效调用前重置，默认 `false` 表示绝对金额 |

### 施法域

`SkillCastContext` 新增 `Stage`（`SkillCastStage`）、`IsChainCast`、`TurnActor`、`ChainActionRequestId`、`RemainingCastTime`：

| `Stage` | 对应节点 |
| --- | --- |
| `PreCast` | `OnCharacterPreCastSkillEvent`（预施法/进入吟唱） |
| `Casting` | `OnSkillCasting`、`AfterCharacterStartCasting` |
| `BeforeCasted` | `BeforeSkillCasted` |
| `OnCasted` | `OnSkillCasted`、`OnCharacterCastSkillEvent`、`OnCharacterCastItemSkillEvent` |
| `AfterCasted` | `AfterSkillCasted`、`AfterCharacterCastSkill` |
| `Interrupted` | `BeforeSkillCastWillBeInterrupted`、`OnSkillCastInterrupted` |
| `OutsideActivate` | `Effect.Activate` 二次触发、`Skill.OnSkillCasted(User, ...)` |

- 所有 Core 创建点均填入 `Skill`，包含 `OnSkillCasting`、`BeforeSkillCasted`、`AfterSkillCasted`；
- 协同申请开始吟唱、协同即时施放与协同吟唱结算的上下文 `IsChainCast = true`，`ChainActionRequestId` 贯穿同一申请全程；`TurnActor` 普通施放为施法者，协同施放为确认回合角色；
- `RemainingCastTime` 仅在吟唱类阶段（`PreCast`、`Casting`、`Interrupted`）有值，`0` 表示吟唱已走完；非吟唱施放与其他阶段为 `null`；
- `PreCast` 与 `Casting` 时成本（`Cost` / `MPCost` / `EPCost`）尚未结算，保持 `0`。

### 治疗来源

`HealSourceKind` 取值：`Unknown`、`Skill`、`Item`、`Lifesteal`、`Regeneration`、`Effect`、`Respawn`、`Other`。Core 内部路径：生命偷取治疗标 `Lifesteal`；有技能时按 `skill.Item` 区分 `Skill` / `Item`；无技能但有来源特效时标 `Effect`；无技能与特效来源的复活治疗标 `Respawn`。`Regeneration` 与 `Other` 不由 Core 自动推断。

### 低频上下文

| 上下文 | 新增字段 | 语义 |
| --- | --- | --- |
| `HardnessContext` | `NormalAttack`、`IsNormalAttack` | 普通攻击硬直填 `actor.NormalAttack` 且 `IsNormalAttack = true`；技能硬直为 `null` / `false` |
| `SelectionContext` | `DP`、`Item`、`IsNormalAttack` | 本次选择时行动角色的决策点（只读）与关联物品；物品主动技能选择填对应物品；普攻选择 `IsNormalAttack = true` |
| `ItemUseContext` | `MPCost`、`EPCost`、`RemainUseTimes` | 本次使用实际扣除的 MP / EP（免费或无消耗为 0），以及使用结算后的剩余次数 |
| `DispelContext` | `SourceSkill`、`SourceEffect` | 执行驱散的来源技能与特效；`SourceEffect` 与 `DispellerEffect` 同值 |
| `MoveContext` | `OriginGrid` | 移动前起始格快照；无地图或无法确定起点时为 `null` |
| `TimeLapseContext` | `HR`、`MR`、`ER` | 本回合生命 / 魔法 / 能量回复量（按上限钳制后的请求量）；`BeforeApplyRecoveryAtTimeLapsing` 可经 `HROverride` / `MROverride` / `EROverride` 覆盖 |

## 挂载与去重

- `Effect.AddToCharacter(target)`：加进 `Character.Effects`（`HashSet`），**只有首次加入**才触发 `OnEffectGained`；
- `Effect.Equals` 是**引用相等**（`Effect.cs` 末尾 `ReferenceEquals`），而 `Character` / `Item` / `Skill` 用的是 `Guid`。

> 结论：**同一个特效实例重复施加是幂等的；不同实例即使同名同类型也会叠加**。
> 「不可叠加」的效果要在自己的 `OnSkillCasted` 里判断并复用 `this`，参见 `ExampleSuperSkillEffect`。

## 状态与控制效果

`AddEffectTypeToCharacter(character, types)` 会顺带：
1. 写入 `CharacterEffectTypes`；
2. 按 `SkillSet.GetCharacterStateByEffectType` 映射成 `CharacterState` 写入 `CharacterEffectStates`；
3. 调用 `UpdateCharacterState()` 汇总出最终的 `CharacterState` / `IsUnselectable` / `ImmuneType`。

移除时必须**两个都清**：`RemoveEffectTypesFromCharacter` + `RemoveEffectStatesFromCharacter`。
只调前者，角色会一直停留在控制状态里——这是真实踩过的坑。

## 记录与缓存

`Api/EffectHookCache`（`internal`）用反射缓存「某特效类型重写了哪些钩子」，`ScanAllAssemblies()` 在模组加载时预填充。
它的唯一用途是决定**回合记录是否登记该钩子触发**（`RoundRecord.AddEffectTriggered`）。

> **重写与否只影响「记录」，不影响「调用」**：没重写的钩子仍会被调用，只是基类空实现、无事发生、不必入账。
> 所以「回合记录里没有某内置钩子」是正常的性能取舍，不是漏记。

## 坑

1. 把该进「加值②」的效果写成「加值①」，伤害会被减伤/暴击按不同次序放大——先确认自己要在哪个乘区。
2. `RemoveEffectTypesFromCharacter` 不清理 `CharacterEffectStates`（见上）。
3. 用 `SetMagicType(naoe)` 注册的普攻伤害类型改写，优先级由 `NormalAttackOfEffect.Priority` 决定。
4. 特效的 `Skill` 为空时 `RecordEffectTriggeredIfOverridden` 直接返回，动态特效要记得带上宿主技能。

## 相关测试

| 用例 | 断言要点 |
| --- | --- |
| `AddToCharacter_IgnoresDuplicatedInstance` / `AddToCharacter_KeepsDistinctInstancesApart` | 同实例幂等、不同实例叠加 |
| `EffectType_DrivesCharacterState` / `CharacterStates_FromMultipleEffectsAreMerged` | 状态汇总与两个 `Remove*` 都要调 |
| `ImmuneTypes_AreMergedIntoCharacterAndCleanedUp` | 免疫位汇总与清理后回到 `None` |
| `DispelFlags_FollowDispelType` | 弱/强/临时驱散标志的派生规则 |
| `IsInEffect_FollowsSkillLevelAndTemporaryDispel` | `Level > 0 && !IsBeingTemporaryDispelled` |
| `DamageCalculationTests.EffectHooks_*` | 钩子介入位置与 `TriggerEffects` 开关 |
| `HookContextTests` | 伤害/护盾/偷取/治疗/死亡上下文来源、动作上下文与动作帧 |
| `HookContextMapTests` | 死亡格、死亡前最近有效伤害、协同行动上下文与动作帧 |
| `HookContextAdvancedTests` | 嵌套伤害层级、多段元数据、应用后拆解快照、施法阶段与协同归属、硬直/选择/物品/驱散来源 |
| `HookContextAdvancedQueueTests` | 移动起点格、协同施法各阶段与归属、打断时的阶段与剩余吟唱时间 |
