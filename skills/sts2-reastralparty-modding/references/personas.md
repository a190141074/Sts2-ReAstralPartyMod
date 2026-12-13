# 人格与开局

先读 [人格相关账本](../../sts2-ritsulib-modding/references/cases-personas.md) 的匹配记录。以下路径相对 `ReAstralPartyCardCode/`。开局、人格注册、准备页和 Neow 只在任务明确涉及且有当前证据时修改。保留候选排序、真实上下文、超时与 RNG 来源。

## 入局与早到广播

1. `Patches/CharacterSelectGameplayPreviewPatch.cs` 在普通和恐惧准备页真实 `AfterInitialized`、读档 `_Process` 收包入口注册。`Online/StartingPersonRelicSelectionPatch.RunAfterStartRun` 在等待原生 `StartRun` 任务前建立 bootstrap。成功 `CleanUpLobby(false)` 保留收包，取消和断开只清理捕获的旧身份。设置面板解绑与人格会话分开核对。
2. `Online/StartingPersonHostLaunchSync` 的消息沿用 Schema 2、Reliable、原生缓冲。收包验证发送方并复制候选，按实际连接、`StartRunLobby` 和 bootstrap 捕获的 `RunState` 管理 pending。状态暂不可读仍可暂存匹配早包。设置同步及初始点命令完成后才投递。新 bootstrap 不继承旧 bootstrap 的待投递消息，失败只取消自身。
3. `Online/StartingPersonNeowReadyFlow.HandleReadyLaunchAsync` 先登记再执行。相同 `RunState` 运行中复用任务，失败或关闭允许重试，成功沿用 `CompletedRunKeys`。不能靠清空全局完成门或只比较 `runKey` 解决同种子重开。跨 await 和跨帧后复查当前局，旧任务不可清理或刷新新页面。
4. 客机未见选择时沿 `BroadcastLaunch` → `HandleLaunchMessage` → `MarkBootstrapReady` 前后的投递 → `HandleReadyLaunchAsync` → `OpenSelectionOverlayAsync` 查证。分清房主未发、早包未投递、去重拒绝、覆盖层未打开和候选空白。
5. 同种子重开另查 `StartingPersonRelicSelectionPatch.GetRunKey`。键由 `StringSeed` 和按 Ordinal 排序的 NetId 字符串组成。同一批玩家重开可能得到相同键。检查 `HasCompletedSelection`、`TryBeginSelection`、`EndSelection` 对静态 `ActiveRunKeys` 和 `CompletedRunKeys` 的读写。`P009` 仅表示未通过去重检查，需进一步区分运行中和已完成。用同种子与异种子对照取证，不能仅凭键相同认定根因。
6. 验证注册前和 bootstrap 前中后到包、非房主、重复广播、旧连接、同房同种子连续重开、取消、断开和读档。若准备页也有变更，核对 [房间身份与清理](lobby.md#房间身份与清理)。

## 候选与关闭

- `P131 relicReady=False` 或空候选从 `Online/StartingPersonRelicSelectionScreen` 的生产打开路径查起。按当前游戏版本核对原生 Holder 的场景节点、`_Ready` 与 `Initialize` 各自创建什么。若实体在 `Initialize` 中创建，初始化后再验证 `Relic` 和 `RebindVoteContainer`。核对实际候选、纹理、可见范围、输入、焦点和投票。
- 关闭和超时分别处理。沿用 `_overlayClosedSource` 唤醒等待，打开、动画、远端回包和副作用前后检查关闭。避免提前关闭进入 `P104` 补救或 `P199` 访问已释放节点。已发出的 `Obtain` 与 `SaveRun` 完整等待，关闭后停止新发放。全部发放保存成功后的显示延迟不改变成功结果。
- 覆盖 Host、Client、自动模式和单机，检查直接释放、动画中关闭、晚回包、发放期间关闭和保存后关闭。提前关闭由调用方释放 processing，不标完成。观察旧任务异常，核对未新增 choice ID、候选 RNG 或广播。

## 先古页恢复

`StartingPersonNeowReadyFlow.RestoreOriginalOptionsForRun` 按本局引用找到缓存，经 `RestoreOriginalOptionsOrFinish` 和 `SetEventState` 恢复原描述与选项。普通 Neow 补回所选自定义项，`StartingPersonaExternalNeowCompatHelper` 识别的 `ExternalSevenCursesPage` 与其他先古页原样恢复。收尾不得用 `SetInitialEventState(false)` 重建选项。比较两端 `EVENT.NEOW` 退出前后的 RNG 与最终状态。

普通 `ModifierModel` 会影响 `Neow.GenerateInitialOptions`。本局状态优先沿用 `RunSavedData` 和窄入口，禁止为保存状态在生成选项前插入隐藏修正器。第一幕非 Neow 入口检查 `IsActOneEntryFloor` 的 `ActFloor` 0/1 边界，另测第 2 层、其他幕和设置关闭。

## 人格技能与可用性

- 对照 [冷却分支](timing-map.md#冷却人格)、`PersonSkillCatalog`、`PersonSkillSpecialEffects` 和 `Online/PersonSkillActivationAction`。逐个人格区分按钮与保留实体牌的效果、资源获得者、每个目标的随机次数、冷却和上下文。双版本另查 [选择分支案例](../../sts2-ritsulib-modding/references/cases-network.md)。
- 关闭人格时检查 `Compat/Core/CompatContentGate`、`PersonRelicRegistry`、`AstralRelicAvailabilityHelper`、`PersonSkillCardFilter`、外部角色强制候选、图鉴和自然来源。明确新局关闭和旧档解析的范围，不能靠删除类型或 ID 实现过滤。
- 米米β是 `PersonMascotGirlMimiDoppelganger`。沿 `PersonalityDerivativeSolidStateTime` 与 `SolidStateTimeHelper` 核对临时牌副本和清理。回放走当前 `CardCmd.AutoPlay` 与真实 `PlayerChoiceContext`，禁止反射私有 `OnPlay` 或手动结束执行。`AnyAlly` 从其他存活队友按 NetId 稳定选择，无合法目标时跳过。

每次修改人格选择代码都在同次变更更新仓库技能、[账本索引](../../sts2-ritsulib-modding/references/experience-ledger.md) 与人格案例。按每处 diff 分别写位置、原错误或风险、依据、修正、下次自检和实测边界，不追溯旧提交。
