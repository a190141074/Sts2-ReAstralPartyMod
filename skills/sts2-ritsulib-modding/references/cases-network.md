# 经验账本 · 持久化、联机编码与多版本 API

[返回必读规则与专题索引](experience-ledger.md)。文中的版本、路径、验证结果和处理步骤均为当时记录。先读命中条目的自检项，执行前用当前检出与依赖复核。

## ReAstralParty 电流剑：2026-10-01 非法 SavedProperty 类型

- 修改位置：`ReAstralPartyCardCode/Relics/ChargeTokenRelics.cs` 的 `TokenBlueElectricBlade.AstralParty_ElectricBladeStrengthBonus`。原错误：把 `PowerCmd.Apply<StrengthPower>` 接收的 `decimal` 数值类型照搬为 `[SavedProperty] decimal`，没有先检查持久化类型契约，也没有对照同文件 `TokenBlueEnergyRecycler` 的 `[SavedProperty] int`。这不是电流剑机制要求，而是混淆了命令参数与存档字段。
- 依据：`logs/BugReport-2026_10_01_02_03_12/logs/godot.log` 在添加电流剑后明确报 `Property AstralParty_ElectricBladeStrengthBonus ... is not a valid type for [SavedProperty] (type System.Decimal)`，堆栈进入 `NetFullCombatState.FromRun` 和 checksum；`Scripts/SavedPropertyGovernance.cs` 已将 `decimal` 判为不支持类型，且启动时已输出该字段的 `unsupported_type` 警告。不能以编译通过或力量命令接受 `decimal` 反推存档合法。
- 修正：该字段只记录电流剑已经施加的整数力量差额，改为 `[SavedProperty] int`；施加力量时再由命令参数类型进行转换。保留原 `PlayerChoiceContext`。此修正已构建导出，但双人联机的攻击牌收尾、充能与力量最终值仍需实机确认。
- 下次修改前自检：新增或改动任何 `[SavedProperty]` 时，逐项对照同类模型字段、当前游戏支持的序列化类型及 `SavedPropertyGovernance` 告警；明确区分业务计算/命令参数类型和持久化字段类型。若已有 `unsupported_type` 告警，先修该告警再进行联机复测，不得把后续卡牌悬空归因于未证实的播放 Hook。仓库中其余 `[SavedProperty] decimal` 须按各自完整调用链单独核查，不凭本次一条日志宣称其行为已验证。
- 同次复查发现 `TokenPurpleSharpeningStone` 的两个 `[SavedProperty] decimal` 也属于同一错误类别：它们保存的力量/反转鳞片状态是离散整数，已改为 `int`；命令调用仍使用 `decimal` 参数。后续不得只修日志中第一个字段后停止全量搜索。

## ReAstralParty 首战：2026-11-08 早期缓存诊断遗漏最终网络位宽

- 修改位置：`Scripts/SavedPropertyCacheBootstrap.cs`、`Scripts/SavedPropertyNetIdTable.cs`、`SavedPropertyNetworkEncodingGuardPatch` 及启动/补丁注册入口。原错误/风险：旧 bootstrap 只在早期模型注册事件记录声明属性；BaseLib 后期补注册后没有再核验实际字段编号表和位宽，早期诊断不能证明最终网络编码有效。
- 依据：用户 0.6.92 / v0.107.1 日志首错为 `After player turn start`、checksum ID 1，RNG 相同而两端缺少队友人格技能。早期表为 68 项、7 位，本 Mod 222 个持久化模型全部缺失；当前原生 `InjectTypeIntoCache` 后期追加名称但不更新位宽。真实 PacketWriter/PacketReader 隔离检查复现高编号截断和队友开场标记丢失。没有旧版两端完整编号表，不能额外认定它们排序不同。
- 修正：当前版本通过已核实的 `ModelIdsInitializedEvent` 等待后期注册结束，补齐本程序集缺失缓存，在局前更新完整正反映射和位宽并冻结。读取 RitsuLib 本轮实际排序状态：启用时沿用 Ordinal，关闭时保留顺序，不修改用户设置或前置发布包。原生网络读写前检查冻结表；初始化失败或冻结后变更锁定编码失败，不能在局中重新编号。
- 下次修改前自检：1) 查实际游戏/前置 API 和完整注册顺序，不凭早期缓存结果判断最终表；2) 分开记录模型声明指纹与实际 `编号→字段名` 指纹，同时核对字段数量及位宽；3) 旧排序差异只能由完整表证据确认；4) 用原生序列化器验证超过旧编号上限的真实字段和新建远端模型恢复，覆盖重复初始化、晚注册与冻结后变更；5) 不为编码问题改人格发牌、冷却、存档字段或文案。
- 验证边界：0.6.93 已完成编译、导出及完整包备份安装；10 个独立 Godot 进程、5336 个断言通过，包含逐字段映射检查，不能称为 5336 个场景。隔离表的 430 个唯一字段、9 位及指纹包含测试夹具，不能作为其他模组组合的固定实机预期。隔离发牌检查没有证明真实 ENet 首战 checksum，双人新开局、读档、重连及后续商店验收仍待用户实测。

## ReAstralParty 字段冻结局部例外：2026-11-08 局前手动排序与 Replay

- 修改位置：`SavedPropertyCacheBootstrap`、`SavedPropertyNetIdTable`、`SavedPropertyManualSortCompatibilityPatch` 和 `AstralRelicStoreMapSync.EnsureSyncedAsync`。原风险：冻结检查误拒绝前置合法的局前手动排序；商店等待只区分单机和主客机，遗漏 Replay。
- 依据：当前 RitsuLib 的设置入口在没有局、大厅和活动连接时允许 `RebuildDeterministicNetIdTableForSettings`；它按 Ordinal 排序原字段并刷新逆表和位宽。当前游戏 `NetReplayGameService.Type` 为 Replay，不会拥有商店主客机握手会话。两项均已由隔离进程调用原生产 DLL 复现。
- 局部例外：仅对该显式同步排序入口，在排序前确认旧冻结表有效且没有已有失败，排序成功后再次确认局前条件，并验证字段集合、Ordinal 顺序、逆表和位宽，才更新冻结快照。不能在首次编码时自动接纳差异、清空失败、局中重编号或改动前置设置。Replay 在设置同步和 Session 注册之前返回，只刷新读取既有状态的图标。
- 下次修改前自检：覆盖两种初始字段顺序收敛、重复手动排序、初始化前入口、局/大厅/连接拒绝及非法改表不能借排序恢复；检查 Replay 的两个等待阶段和实际房间退出补丁，确认开关两种状态均不生成节点、不写保存状态、不推进 RNG。各端本地检查通过不能代替双方最终表指纹一致及真实联机 checksum。
- 验证结果及实机边界记录在 `doc/tasks/astral-relic-store-multiplayer-sync/review-fixes.md`，临时测试资料沿用该任务的本地忽略目录。

## 2026-11-26 宝箱拾取轮次与 OnPicked

- 2026-11-26 战斗操作区接入当前 0.114：`Online/TreasureRoomRelicSessionHelper.SubmitLocalPick` 的旧两参数 `OnPicked` 在当前 DLL 编译失败，首错为缺少 `roundIndex`。当前 `sts2.xml` 与 `TreasureRoomRelicSynchronizer` 源码确认第三参数必须匹配 `_currentRound`；仅在 `STS2_AT_LEAST_0_114_0` 分支读取当前轮次，旧目标保留两参数调用。下次自检先查实际 DLL、XML 与当前轮次校验，不能固定传零或扩大修改人格候选、Neow 与选择流程。本次只做必要编译适配，不代表旧参考选择流程已获实机验证。

## ReAstralParty 双版本构建：2026-12-05 人格主动技能分支与结束诊断

- 修改位置：`Online/PersonSkillActivationAction.Execute`。风险：直接使用 0.114 的三参数 `BranchingPlayerChoiceContext`，在真实 0.111.1 依赖下缺少 `GameActionType` 参数而无法编译；不能为兼容绕过分支选择或丢弃现有 `PlayerChoiceContext`。依据：`_build_verify/stable111/bin/sts2.dll` 的四参数重载为 `(AbstractModel, ulong, GameActionType, PlayerChoiceContext)`，当前 0.114 DLL 为三参数；仓库及 RitsuLib 已用 `STS2_AT_LEAST_0_113_0` 区分该轮 API。修正：仅在旧版分支显式传入与技能描述符一致的 `CombatPlayPhaseOnly`，保留卡牌来源、所有者、上下文、完整异步等待和原技能结算。下次修改前自检：逐个对照实际两版重载和描述符阶段；不得改请求权威、序号消费、目标、冷却、临时牌或跨玩家选择生命周期。
- 修改位置：`Scripts/RestRoomChecksumDiagnostics.Register` 的 `RunEndedEvent` 观察器。风险：旧 `RunManager` 无 `HasRunEnded`；直接删除保护可能使旧结束事件解除当前新局的观察。依据：真实旧 DLL 提供 `IsGameOver`、`IsAbandoned`；RitsuLib 的结束 Hook 同样按 `STS2_AT_LEAST_0_113_0` 分流 `HasRunEnded`。修正：新版条件保持原样；旧版仅在当前局已结束或放弃时解绑，不生成 checksum 或玩法命令。下次修改前自检：核对实际版本属性、原生结束事件及新局初始化复位，不把诊断清理改成玩法状态修改。
- 验证边界：本项完成真实 DLL 签名对照、局部差异和空白检查；不另起完整构建，由当前双版本 bundle 构建验证两种编译分支。没有本轮真实双人主动技能选择或 checksum 日志，仍需主客机各发动一次带跨玩家选择的技能并核对正常收尾。
