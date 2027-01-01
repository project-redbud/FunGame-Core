# 队列与回合

> **面向**：要改 `src/Model/Queue/`、`Model/Framework/DecisionPoints.cs` 的开发者。
> **规则本身**（怎么玩）见文档站：[回合制系统](https://project-redbud.github.io/guide/turn-based)、[行动顺序表](https://project-redbud.github.io/guide/action-queue)。
> **测试**：[`tests/FunGame.Core.Tests.Queue`](../../tests/FunGame.Core.Tests.Queue)（376 个用例；[统计与文件索引](../testing.md)）

## 本模块文档

| 文档 | 讲什么 |
| --- | --- |
| [行动顺序表与时间流逝](action-queue.md) | 硬直排序、入队冲突、插队保护、`NextCharacter` / `TimeLapse` / `ProcessTurn` |
| [决策点](decision-points.md) | 预算、配额、行动成本、临时配额、协同预算隔离 |
| [决策表](decision-tables.md) | 配置、链式构建、角色绑定、行动规划与 AI 选择模式 |
| [回合记录](round-record.md) | `LastRound` / `Rounds`、快照语义、动作归属与辅助统计 |
| [协同行动](chain-action.md) | 队友/召唤物用剩余预算提前出手的规则、接入接口与验证方法 |
| [吟唱终止](cast-termination.md) | 打断、目标丢失、失败重决、奖励与状态清理 |

## 代码地图

`GamingQueue` 是 `partial class`，按职责拆分——**新增逻辑请放进对应的分部文件**：

| 文件 | 职责 |
| --- | --- |
| `GamingQueue.cs` | 回合循环（`NextCharacter` / `TimeLapse` / `ProcessTurn`）、行动顺序表、伤害与治疗的公开入口、事件声明 |
| `GamingQueue.ChainAction.cs` | 协同行动：申请、撤回、确认、失效判定 |
| `GamingQueue.Casting.cs` | 施法终止、目标丢失、失败记录与原硬直顺延 |
| `GamingQueue.EffectDispatch.cs` | 特效钩子分发（每个钩子一份手写触发器）+ 集合构建 |
| `GamingQueue.ActionExecution.cs` | 单个动作的执行与资源结算（技能/物品/普攻/移动/吟唱）、局内删物 |
| `GamingQueue.RoundReward.cs` | 回合奖励的获取、丢失与夺取 |
| `MixGamingQueue.cs` / `TeamGamingQueue.cs` | 混战 / 团队模式：胜负判定、队伍归属 |
| `../Framework/DecisionPoints.cs` | 决策点对象（预算、配额、成本） |
| `../Framework/GameMap.cs`、`Grid.cs` | 战棋地图与格子 |
| `../Framework/RoundRecord.cs`、`ActionRecord.cs` | 回合与动作记录（归档快照的来源） |

## 坑速查

| 症状 | 原因 | 处理 |
| --- | --- | --- |
| `TimeLapse` 抛 `KeyNotFoundException` | 队列由**无参构造**创建，`_stats` 从未建立（`InitCharacters` 才建） | 用带角色列表的构造函数；测试夹具都这么做 |
| 改了硬直却没变化 | `ChangeCharacterHardnessTime` 对**不在队列中**的角色静默返回 | 先确认角色在 `Queue` 里；加完再加回去 |
| 以为「相同硬直」会保持相等 | `AddCharacter` 遇同值会 `+0.01` 递增到唯一 | 断言用容差，别比精确相等 |
| 插队保护完全不生效 | `UseQueueProtected` 默认 `false`，此时 `MaxCutQueueTimes` 返回 **0** | 显式打开；`-1` 表示取 `max(5, 队列长度)` |
| 历史回合记录被后续写入污染 | `Rounds` 里存的是 `Snapshot()`：**集合深拷贝、实体引用共享** | 改 `RoundRecord` 上的实体字段会污染历史；只改集合字段安全 |
| 测试里回合莫名提前结束 | `TurnStartEvent` 返回 `false` 表示「接管本回合」 | 事件处理器别随手返回 `false` |
| 重复 `AddCharacter` 出现两个同名角色 | 不会——`AddCharacter` 先 `RemoveAll` 再插入 | 但它会**重置该角色的硬直** |

## 一句话主线

```
AddCharacter / InitActionQueue   按硬直升序维护 _queue（值越小越先动）
        ↓
NextCharacter()                  队首硬直 == 0 才出队；否则递归 TimeLapse 直到有人能动
        ↓                        TotalRound++，归档上一回合 Snapshot
ProcessTurn(actor)               决策 → 执行动作 → 重算硬直 → 重新入队；返回 true 表示游戏结束
        ↓
TimeLapse()                      以队首硬直为单位推进全场：回复、减 CD、特效到期、复活
```

## 相关测试

| 测试类 | 守什么 |
| --- | --- |
| `ActionQueueTests` | 速度排序、硬直插入与冲突、角色身份的种子派生、`TimeLapse`、`ProcessTurn` 嵌套与返回值、事件接管 |
| `HookContextAdvancedQueueTests` | 移动起点格、协同施法各阶段与归属、打断时的阶段与剩余吟唱时间 |
| `SeedReproducibilityTests` | 队列统一使用 SplitMix64 随机源、多种子序列不同、固定输入下整局逐种子复现 |
| `QueueRuleConfigTests` | 复活时间/硬直配置、金币分成与补偿、击杀播报四类虚方法 |
| `TimeLapseSettlementTests` | 地图时间流逝单次与跳过、残留护盾兜底清理、死亡/复活倒计时边界 |
| `EnergyRecoveryTests` | 时间流逝按 ER 回复 EP、上限钳制、回复钩子覆盖/取消、检查点记录 ER |
| `HookContextMapTests` | 死亡格与致死伤害快照、协同行动上下文的申请信息与动作帧 |
| `DecisionPointsTests` | 配额/成本/临时配额/协同扣点的精确数值 |
| `DecisionPointsRecoveryTests` | 上限增长、状态相关基础回复、额外回复及上下界、吟唱与预释放跳过回复 |
| `TeamQueueTests` | 队伍注册、召唤物归属主人队伍、回合记录里的 `TeamMap` |
| `ChainActionTests` + `ChainActionRegressionTests` | 协同行动全链路：前者做单点断言，后者走完整流程并断言硬直与预算的精确数值 |
| `ChainActionSettlementTests` | 协同吟唱结算的正常回合语义、整回合接管、计数隔离与单次动作记录 |
| `ChainActionAITests` | AI 协作方申请、手动回合确认、控制模式与申请者策略 |
| `ChainActionCostRecordTests` | 协同技能与物品的逐次消耗、执行者和确认者归属及 JSON 往返 |
| `ChainActionLogTests` | 协同确认/失败日志、主循环未选择失败、AI 自动协同确认、协同普攻/技能/魔法/物品日志前缀与归档去重 |
| `CastTerminationTests`（37 个用例） | 普通/协同终止、失败重决、状态/奖励清理、吟唱/预释放状态边界、重入与再次吟唱的原硬直顺延 |
| `AIDecisionBaselineTests`、`AIPlanningTests` | 固定种子基线、无地图与地图规划、BOSS 与空表配置加载 |
| `DecisionTableTests`、`DecisionTableBoundaryTests`、`DecisionTableRevalidationTests` | 策略构建、绑定、边界诊断与执行重验 |
| `DecisionRiskBudgetTests` | 风险评分、规则预算分配、阶段隔离与截断诊断；分部测试分布在三个文件 |
| `BossBattleDecisionTableTests` | 五规则 BOSS 的实际命中、结算与固定种子对照 |
| `CastingPlanningOptimizationTests`、`AllTargetSelectionTests` | 范围规划、全图目标、假设位置投影及目标资格重验 |
| `AIControllerLifecycleTests` | 换图、开关、控制器订阅保留、短期状态清理与队列隔离 |
