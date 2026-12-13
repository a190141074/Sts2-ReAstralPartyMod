# ReAstralParty 时机与冷却

通用模型 Hook、生命周期事件、伤害乘区、失血、费用和奖励的区别见 [RitsuLib 时机表](../../sts2-ritsulib-modding/references/timing-map.md)。以下只列项目落点。先判定对象、参与者、结算阶段、是否改变集合或随机流，再查当前类的 override、基类与观察者。

## 冷却人格

从 `Relics/CooldownPersonRelicBase.cs`、`LegacyCooldownPersonRelicBase.cs` 和 `Relics/PersonSkills/PersonSkillCatalog.cs` 开始。`HasButtonSkill` 根据 `GetCanonicalSkill` 决定分支，不能仅凭类名、`GrantCooldownCard` 存在或界面数字判断。

| 路径 | 对照与时序 |
| --- | --- |
| 实体技能牌 | 对照 `PersonGunsmithMoses`。`AfterObtained` 设 `CounterValue = 1`、`PendingCombatStartCard = true`。首次战斗第 1 个自身回合由 `BeforeSideTurnStart` 的 pending 分支发牌。随后到上限发牌并回到 1。无其他修正时，“每 3 回合”的 `BaseMaxCounter` 为 4，发牌点为 1、4、7、10……。 |
| 主动按钮 | 对照 `PersonHannaTono` 和 `PersonSkillActivationAction`。回合开始先走 `BeforeCooldownCardCheck`，按钮分支重置本回合使用标记并刷新，跳过普通发牌。`BeginButtonSkillActivation` 先建立冷却基线，失败按原 checkpoint 恢复。核对当回合限制、请求序号、战斗序号和目标选择。 |
| 跨战斗和外部加速 | 保留 `AfterTurnEnd`、`AfterCombatEnd` 与 pending 进度。检查 `GetMaxCounter`、`ExtraBatteryRelicHelper`、`AdvanceCooldownProgressFromExternalEffect` 以及具体子类对前后阶段的覆写。`BeforeCombatStart` 只重置战斗内标记。旧存档对照 legacy 别名和 canonical 值优先级。 |

计数按持有者自身回合核验。基类用 `side` 过滤，按钮还通过 `ParticipatesInButtonSkillTurn` 核对额外回合参与者。实体牌分支不能直接假设也有该过滤。逐项测持有者、队友额外回合、敌方、跨战斗和读档，不按全局回合推进。自定义时序需要明确需求，例外记录在对应实现旁。

## 事件和模型入口

| 场景 | 仓库入口与自检 |
| --- | --- |
| 常规持有者回合开始 | 优先查 `AfterPlayerTurnStart`。阵营共通处理用 `BeforeSideTurnStart` 或 `AfterSideTurnStart`，不要绕开已有冷却基类。 |
| 战斗开场 | 一次性状态先查 `BeforeCombatStart`。战中加入单位可对照 `Utils/CommandCompat.cs` 中 `CreatureCmdCompat.Add` 的加入、开场与 `BeforeCombatStartLate` 顺序，防止重复触发。 |
| 牌堆变化 | `Cards/AstralPartyCardModel.AfterCardChangedPiles` 按 `card == this`、`oldPileType` 与 `Pile?.Type` 收窄，处理临时、冷却附魔与唯一。覆写可对照 `UltimateSkillCardModel`，保留基类调用。全局观察才查 `CardMovedBetweenPilesEvent` 等事件。 |
| token 遗物与受击对象 | 对照 `Utils/TokenRelicBridgeHelper`、`Powers/TokenRelicBridgePower` 允许转发的 override 和触发次数，再决定是否还缺挂点。 |

涉及主动按钮的特殊效果、米米β回放或开局身份时继续读 [人格与开局](personas.md)。
