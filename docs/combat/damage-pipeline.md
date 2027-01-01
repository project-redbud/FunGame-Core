# 伤害流水线

> 上级：[战斗结算](README.md) ｜ 源码：`GamingQueue.cs` 的 `CalculatePhysicalDamage` / `CalculateMagicalDamage` / `DamageToEnemy` / `LifeLossToTarget`
> 相关测试：`DamageCalculationTests`、`DamagePipelineTests`、`LifeLossTests`

## 一句话结论

伤害分**两个阶段**：`Calculate*Damage` 算出「最终伤害值」，`DamageToEnemy` 把它应用到目标身上。
特效钩子插在两者的每一段之间——**放错阶段就是放错乘区**。

## 全流程

```
① 计算阶段  CalculatePhysicalDamage / CalculateMagicalDamage
   伤害类型改写 (changeCount < 3)         AlterDamageTypeBeforeCalculation
   → 加值①（暴击/减伤之前）                AlterExpectedDamageBeforeCalculation
   → 闪避检定（仅 isNormalAttack）          BeforeEvadeCheck → OnEvadedTriggered
   → 减伤                                  CalculateReduction
   → 暴击检定                              BeforeCriticalCheck → OnCriticalDamageTriggered
   ↘ 输出：finalDamage + DamageResult
② 应用阶段  DamageToEnemy
   → 加值②（暴击/减伤之后，真伤跳过）        AlterActualDamageAfterCalculation
   → 魔法效能                              options.IsMagicSkill
   → 免疫                                  OnImmuneCheck / NormalAttack.IgnoreImmune
   → 护盾                                  BeforeShieldCalculation → OnShieldBroken
   → 扣血、生命偷取、EP 获取                BeforeLifesteal / AlterEPAfterDamage
   → 死亡判定                              DeathCalculation
```

## 计算阶段的公式

| 伤害类型 | 减伤 | 备注 |
| --- | --- | --- |
| 物理 | `effectiveDEF = Max(0, enemy.DEF * (1 - actor.DEFPenetrationPercentage) - actor.DEFPenetration)`<br>`armorReduction = effectiveDEF / (effectiveDEF + DEFReductionFactor)`<br>`PDR = Min(1, armorReduction + enemy.ExPDR)`<br>`finalPDR = PDR * (1 - actor.PhysicalPenetration)`<br>`final = Max(0, expected * (1 - finalPDR) - enemy.FPDR)` | `DEFReductionFactor` 默认 240；`PDR`/`ExPDR` 允许为负，负值产生额外伤害；`DEFPenetrationPercentage` 与 `DEFPenetration` 先于护甲减免公式生效；`PhysicalPenetration` 直接穿透 `PDR`；`FPDR` 在百分比减伤后扣除且最终伤害不低于 0，允许负值，负值增加受到的物理伤害 |
| 魔法 | `MDF = (1 - actor.MagicalPenetration) * enemy.MDF[magicType]`<br>`final = Max(0, expected * (1 - MDF) - enemy.FMDR)` | 魔抗按**魔法类型分桶**，未设过的桶为 0；`MDF` 允许为负；`FMDR` 在百分比减伤后扣除且最终伤害不低于 0，允许负值，负值增加受到的魔法伤害 |

- **闪避**只对普通攻击生效：`if (isNormalAttack && options.CalculateEvade)`；
- **暴击**：`final *= actor.CritDMG`，返回 `DamageResult.Critical`；`CritRate` 为 0 时必然不暴击；
- 物理与魔法的百分比减伤、固定减伤都在同一减伤区间结算，随后才进入暴击；`PhysicalPenetration` 为 1 时物理百分比减伤归零，但 `FPDR` 仍会扣除；
- `options.DefenseReduction` 保持百分比与固定减伤的合计，供 `DamageRecord` 使用；调试文本将减伤拆成 `（减伤：xx%）` 与 `（固定减伤）`，其中减伤率取 `PercentageDefenseReductionRate`（正为减伤、负为增伤，符号与金额加数相反），固定减伤按最终伤害归零后的实际扣除值记录，负值显示为 `+`；
- `DEFPenetration`、`DEFPenetrationPercentage`、`PhysicalPenetration`、`MagicalPenetration` 均不允许负值，避免反向增加目标防御；`FPDR`/`FMDR` 允许负值，负值会使受到的对应类型伤害增加。

## 应用阶段的开关

`DamageCalculationOptions` 是分步遥控器（`Model/Framework/DamageCalculationOptions.cs`）：

| 开关 | 默认 | 关掉会怎样 |
| --- | :---: | --- |
| `TriggerEffects` | `true` | 全部特效钩子不触发（含两个加值段）→ 得到「纯公式值」 |
| `CalculateEvade` / `CalculateCritical` | `true` | 不掷骰，结果确定 |
| `CalculateReduction` | `true` | 不减伤 |
| `CalculateShield` | `true` | 跳过护盾结算 |
| `IgnoreImmune` | `false` | 见[免疫与护盾](immunity-and-shield.md) |

> 需要**确定性**测试时，把 `CalculateEvade` / `CalculateCritical` 关掉，只留公式——用例就不用撒容差。

钩子中的 `DamageContext` 通过 `SourceSkill`、`SourceItem`、`SourceEffect` 记录本次伤害来源，并由 `IsMagicSkill`、`TriggerEffectsEnabled` 反映本次选项；`Effect.DamageToEnemy` 会把自身写入 `SourceEffect`。直接调用 `DamageToEnemy` 且未提供 `options.Skill` 时来源字段为空。

`DamageContext` 另提供 `NestedDepth`（顶层 0，钩子内新发起的伤害逐层加 1，类型改写递归不额外加层）、`HitIndex` / `HitCount`（调用方显式声明的多段信息）和 `Record`（应用阶段完成后的 `DamageRecord` 拆解快照）。细节见[特效钩子](effects.md)。

## 调试日志与百分比系数

`IsDebug` 开启时，`DamageToEnemy` 的伤害拆解按实际结算顺序输出：基础 → 计算前加成 → 百分比减伤 → 固定减伤 → 暴击 → 计算后加成 → 魔法效能 → 护盾。

- 特效可在 `AlterExpectedDamageBeforeCalculation` / `AlterActualDamageAfterCalculation` 返回前设置 `DamageContext.IsPercentage = true`，返回比例系数（如 `0.12` 表示 +12%，`-0.18` 表示 -18%）。队列在每次特效调用前重置该标志，按进入该钩子时的伤害基数折算为实际增量；同一钩子内多个系数均按该基数线性叠加；
- 百分比加数在日志中显示为 `（名称：12%）`，固定值加数不带百分比；`DamageCalculationOptions.BeforeDamageBonusCoefficients` / `AfterDamageBonusCoefficients` 仅供内部调试记录，`DamageRecord` 与 `BeforeDamageBonus` / `AfterDamageBonus` 仍保存实际金额；
- 暴击显示完整倍率 `（暴击：203.1%）`（取 `CriticalMultiplier`），魔法效能显示完整倍率 `（魔法效能：164.44%）`；
- 减伤显示减伤率，方向与金额符号相反：正减伤输出 `- 141.3（减伤：26.9%）`，负减伤（如 `PDR < 0`）输出 `+ 347.1（减伤：-30%）`；
- 固定减伤与护盾仅显示金额；未经过 `Calculate*Damage` 的结算（真实伤害、`NeedCalculate = false`、直接调用 `DamageToEnemy`）不推导系数，保持现有金额输出。

## 生命流失（LifeLossToTarget）

生命流失不是伤害：`IGamingQueue.LifeLossToTarget(killer, target, loss, canKill = true, skill = null)` 与 `Effect.LifeLossToTarget(...)` 直接扣除目标生命值，**不经过**计算阶段、闪避、免疫、护盾、减伤、生命偷取与 EP 获取，也不触发任何 `DamageContext` 钩子或 `DamageToEnemyEvent`。

- 目标已死亡、已淘汰或处于复活倒计时，或 `loss <= 0` 时不结算并返回 `0`；
- 实际流失量按两位小数四舍五入且不超过目标可流失生命；`canKill = false` 时目标生命值最低保留 1 点；
- 按 `DamageType.True` 计入伤害/受击统计与 `LastRound.Damages`，实时日志输出 `[ 目标 ] 流失了 X 点生命值！`；不增加 `_assistDetail` 伤害贡献；
- 每次有效生命流失更新目标的 `KillingBlow`：`DamageType = True`、`MagicType = None`、`IsNormalAttack = false`、`IsLifeLoss = true`，并保留 `Skill` / `Item` / `Effect` 来源（直接调用队列时来源为空）；
- `canKill = true` 且生命归零时设置 `LastRound.HasKill` 并调用 `DeathCalculation(killer, target)`；死亡即时流程（自杀、队友反补、击杀奖励、移出队列、淘汰标记、复活倒计时、死亡钩子）沿用现有逻辑，最终 `AfterDeathCalculation` / 胜负判定仍由 `ProcessCharacterDeath()` 边界处理；
- 当前不提供 `LifeLossContext` 等钩子，也不支持免疫或减免生命流失。

## 坑

1. **绕过计算阶段等于丢掉全部减伤/暴击**。直接调 `DamageToEnemy` 传入的是一个已经算完的数字，
   它只做应用阶段。想走完整链路请用 `Calculate*Damage` 或 `NormalAttack.Attack`。
2. **`DamageToEnemy` 对 `HP <= 0` 的目标直接返回**，且会把负数伤害归零——别指望它做「复活扣血」之类的怪招。
3. `DamageResult.Evaded` 时后续全部跳过（不加成、不扣盾）。
4. **伤害类型改写有上限 `changeCount < 3`**，防止特效互相改写导致无限递归。
5. `options.ExpectedDamage == 0` 时会被自动填成本次伤害，用于调试记录；重复使用同一个 options 实例时留意这点。
6. 真伤在流水线里是「旁路」：跳过加值②与护盾结算（免疫见下一节）。

## 相关测试

| 用例 | 断言要点 |
| --- | --- |
| `Physical_DefenseReducesDamageAfterPenetration` | 减伤公式与 `DEFReductionFactor` 一致 |
| `Physical_FullPenetrationRemovesDefenseReduction` | 穿透 1 → 伤害不衰减 |
| `Physical_CriticalMultipliesPostReductionDamage` | 暴击乘的是**减伤后**的值 |
| `NormalAttack_CanBeEvaded` / `EvadeCheck_OnlyAppliesToNormalAttacks` | 闪避仅普攻、闪避后伤害为 0 |
| `Magical_UsesResistanceOfTheGivenMagicType` / `Magical_OtherMagicTypesAreUnaffected` | 魔抗分桶 |
| `EffectHooks_AddBonusBeforeReduction` | 加值①先于减伤（差值 = 加值 × (1-减伤率)） |
| `EffectHooks_CanRedirectPhysicalDamageIntoMagical` | 伤害类型改写后走魔法公式（1000 → 750） |
| `EffectHooks_AreIgnoredWhenTriggerEffectsIsOff` | `TriggerEffects = false` 时加值不生效 |
| `HookContextTests` | 上下文来源字段、动作上下文与动作帧快照 |
| `HookContextAdvancedTests` | 伤害嵌套深度、多段元数据与拆解快照 |
| `Physical_DEFPenetrationPercentageAndFlatReduceArmorBeforePdr` | 物理护甲穿透先百分比后固定值，并按穿透后护甲计算 PDR |
| `Physical_DEFPenetrationClampsEffectiveArmorAtZero` | 护甲穿透不会产生负护甲 |
| `Physical_PenetrationPiercesPdrIncludingExPdr` | 物理穿透直接穿透含 `ExPDR` 在内的 PDR |
| `Physical_NegativeExPdrIncreasesDamage` / `Magical_NegativeResistanceIncreasesDamage` | 负 `ExPDR` / 负 `MDF` 产生额外伤害 |
| `Physical_FPDRIsAppliedAfterPercentageReductionAndFloorsAtZero` / `Magical_FMDRIsAppliedAfterResistanceReduction` | 固定减伤在百分比减伤后扣除且不低于 0 |
| `Physical_NegativeFPDRIncreasesDamage` / `Magical_NegativeFMDRIncreasesDamage` | 负 `FPDR` / `FMDR` 按固定值增加对应类型伤害 |
| `Physical_CriticalMultipliesPostFixedReductionDamage` | 暴击乘的是固定减伤后的结果 |
| `CalculateReductionDisabled_SkipsPercentageAndFixedReduction` | 关闭减伤时百分比与固定减伤一并跳过 |
| `DebugLog_SplitsPhysicalReductionAndFixedReduction` / `DebugLog_SplitsMagicalReductionAndFixedReduction` | 调试日志将减伤拆为 `（减伤）` 与 `（固定减伤）` 两个加值 |
| `DebugLog_SignedFixedReductionShowsIncrease` | 负固定减伤在日志中显示为 `+` 增伤 |
| `DebugLog_FixedReductionIsCappedByDamageFloor` | 固定减伤超过百分比减伤后伤害时按实际扣除量记录 |
| `DamageDebugLogTests` | 前后百分比加成系数折算与日志、负减伤率、暴击/魔法效能完整倍率、标志在特效间重置与旧绝对加数兼容 |
| `LifeLossTests` | 生命流失绕过伤害管线与钩子、`canKill` 保留 1 点、`KillingBlow.IsLifeLoss`、致死/自杀分支与 `ProcessCharacterDeath` 边界 |
