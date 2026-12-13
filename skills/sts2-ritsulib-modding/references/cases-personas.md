# 经验账本 · 人格选择、主动技能与回放

[返回必读规则与专题索引](experience-ledger.md)。文中的版本、路径、验证结果和处理步骤均为当时记录。先读命中条目的自检项，执行前用当前检出与依赖复核。

## 2026-12-10 人格广播早到与开局身份隔离

- 修改位置：`Patches/CharacterSelectGameplayPreviewPatch` 的普通／恐惧准备页 `AfterInitialized`、读档 `_Process` 收包入口与 `CleanUpLobby` 收尾。原风险：人格 handler 到 `StartRun` 完成后才注册，客机转场期间可能先收到房主广播；无条件跟随设置清理会在成功转场撤销人格注册。依据：当前 0.114 原生准备页真实挂点及既有房间设置同步链，原生 `NetMessageBus` 对尚未注册且不可缓冲的消息直接丢弃。修正：提前按实际房间及连接注册，清理前捕获房间，`disconnectSession=false` 保留人格注册；取消只清理捕获房间，页面释放后的全局收尾仍在 `finally`。下次自检覆盖普通／恐惧、读档入口、成功转场、取消、已释放页面与旧房间晚清理，不能把设置页解绑语义直接套给局内人格收包。
- 修改位置：`Online/StartingPersonHostLaunchSync` 的消息、注册、暂存、bootstrap 及投递。原错误：`ShouldBuffer=false`，原生转场缓冲期间早到广播也会丢弃；只记录连接或 `runKey` 不能隔离换房及同种子新局。依据：195 生产 DLL 的原生总线红色复现为 `SetBufferMessages(true)` → 早到广播 → 注册 → 关闭缓冲，`received=0`，且报无 handler；当前房间设置链使用捕获连接和房间身份。修正：保持 Schema 2 及 Reliable，允许原生缓冲；本地 session 捕获连接及实际房间，bootstrap 捕获本次 RunState；收包立即复制候选列表，设置同步及初始点命令完成后投递匹配 runKey。审查发现状态就绪门用于收包和取消会再次丢早包，已将会话所有权与当前 RunState 就绪分开；异常和晚断线只清理自身身份，全部投递任务观察异常。下次自检覆盖注册前早包、bootstrap 前／中／后到包、状态暂未可读、失败清空状态、非房主、旧连接／旧房间／旧 bootstrap、候选副本和重复投递，不能使用旧 ReadyPages 重新寻找广播的 RunState。
- 修改位置：`Online/StartingPersonRelicSelectionPatch.RunAfterStartRun`、`HasCompletedSelection` 与打开覆盖层入口。原风险：等原生 StartRun 完成才注册；旧异步任务完成同步或等待覆盖层时，本体可能已进入其他局。依据：当前原生启动时序、既有 `EnsureSyncedAsync` 和初始点命令完整等待，以及审查中的跨 await 身份检查。修正：等待前捕获 bootstrap，等待、设置同步和初始点命令完成后核对身份，完成 bootstrap 才投递缓存；等待覆盖层后再次核对当前 RunState，旧局释放 processing 并返回 false。失败取消捕获的 bootstrap；新增只读完成查询，不更改完成集合生命周期。下次自检不能重引入 `MarkRunStarting` 重锁，不能用无参数解绑影响新连接；原生 Obtain／SaveRun 仍完整等待，候选排序、选择上下文、10 分钟超时及 RNG 来源保持。
- 修改位置：`Online/StartingPersonNeowReadyFlow.HandleReadyLaunchAsync`、任务登记和先古恢复。原风险：先执行异步链再登记任务，同步完成时会留下错误去重记录；按 runKey 扫旧准备页可投递到旧 RunState，旧局晚恢复又能覆盖同 runKey 新页面。依据：原有运行任务／完成门与缓存恢复链，独立审查确认同种子重开身份和跨帧刷新风险。修正：传入捕获 RunState，先登记任务再执行；同 RunState 的运行中重复调用优先复用任务，失败或关闭释放自身槽位，成功沿用既有 CompletedRunKeys；先古缓存按 runKey 与 RunState 引用恢复，等待帧后再次确认当前局再刷新 UI。下次自检覆盖立即返回、运行中重复、完成后重复、失败重试、旧任务晚收尾与同种子新页面；不能改成 `SetInitialEventState(false)` 重建选项，不清空既有全局完成状态来扩大本次范围。
- 修改位置：`StartingPersonHostLaunchSync.BeginBootstrap` 的同连接重开边界。审查发现旧 bootstrap 的未投递广播在相同 runKey 下可能被新 bootstrap 继承，旧界面等待任务也会阻挡新局投递。修正：已有 bootstrap 时取消其身份并清理其 pending；只有尚未绑定 bootstrap 的真实早包才按 runKey 保留，新 bootstrap 脱离旧任务引用但不取消旧任务。下次自检覆盖同连接、同房间、同种子且旧任务未结束的重开，旧 finally 不能清理新任务；不把“runKey 相同”当作同一局身份。
- 验证边界：原生消息总线的红色复现及对应绿色检查、静态审查、完整构建导出、安装文件哈希和真实 Steam 联机行为分别记录在 `doc/tasks/persona-entry-2026-12-10/implementation.md`。运输观测夹具若拦截最终 UI，必须明确不代表真实选择、发放、读档及 checksum 已通过；没有新主客机实机日志时不宣称反馈彻底解决。源码备份放 B 盘并使用不参与默认 Compile 的扩展名或已排除目录；Git ignore 不等于 MSBuild 排除，本次 `.cs` 备份误入编译后改为 `.cs.snapshot`，内容哈希保持。

## ReAstralParty 人格选择：2026-09-28 Neow 收尾同步

- 修改位置：`ReAstralPartyCardCode/Online/StartingPersonNeowReadyFlow.cs` 的 `RunSelectionTaskAsync`。原错误/风险：人格选择完成后调用 `SetInitialEventState(false)` 重建每名玩家的 Neow 选项，可能使不同端额外推进随机流。依据：`godot (7).log` 首次分歧在退出 `EVENT.NEOW`，主机与客户端 `Niche` 计数为 6/0；同文件的 `RestoreOriginalOptionsOrFinish` 已有缓存恢复链。修正：完成后统一恢复准备页注入前缓存的选项和描述，不重新生成。下次修改前自检：逐端追踪准备页缓存、结束恢复和 Neow 退出时的 RNG 计数；未经联机实测，不把计数差异直接写成已证实的根因。
- 修改位置：同文件的 `RestoreOriginalOptionsOrFinish`。原错误/风险：复用缓存恢复链时，外部 Seven Curses Neow 页可能被补入本模组额外选项。依据：原重建分支对 `ExternalSevenCursesPage` 明确使用缓存原页；普通 Neow 页才调用 `EnsureSelectedCustomOptionPresent`。修正：缓存恢复时保留同一判别，普通 Neow 补回已选自定义选项，外部页和其他 Ancient 原样恢复。下次修改前自检：逐项对照普通 Neow、外部 Seven Curses 页和替代 Ancient 的缓存与恢复结果。
- 修改位置：同文件的重建辅助链。原错误/风险：切换为缓存恢复后，`RebuildInitialOptionsOrFallback`、临时修改 `RunState.Modifiers` 的反射链和重复的缓存恢复函数成为孤儿代码，保留会让后续维护误走旧路径。依据：仓库调用搜索显示这些方法仅服务于被替换的完成后重建入口。修正：删除失去调用方的辅助代码，保留原有 UI 刷新和远程选择前恢复入口。下次修改前自检：搜索所有 `SetInitialEventState(false)`、`RunState.Modifiers` 反射写入及恢复函数调用点，确认没有从人格选择收尾重新引入选项生成。

## ReAstralParty 0.113 续修：2026-11-21 人格候选初始化与准备页清理

- 修改位置：`Online/StartingPersonRelicSelectionScreen.BuildRelicHoldersIfNeededAsync` 的初始化前检查。原错误：上一轮只完成编译、IL 和补丁注册验证，没有覆盖实际人格候选构造；沿用旧版前置检查，要求 `Relic` 在调用 `Initialize` 前已经存在。依据：两个真实 BugReport 的六个候选均报 `P131 relicReady=False voteReady=True`，截图仅有背景与说明；当前 0.113 原生 `NTreasureRoomRelicHolder._Ready` 准备投票容器，`Initialize` 才动态创建 `NRelic`。真实生产方法在不加载 PengoTarot 时也复现六个空候选。修正：新版仅验证真正的 Ready 依赖和节点有效性，再执行原生 `Initialize`；旧版分支保留。下次修改前自检：逐项区分场景原有、`_Ready` 创建和 `Initialize` 创建的节点，不凭字段名推断初始化顺序；使用真实生产方法与原生场景复现，而非自行构造替身字段。
- 修改位置：同方法的初始化后检查及原投票绑定入口。风险：移除错误前置条件后，若不核验原生创建结果，仍可能把空候选当成功并开启投票。依据：当前原生 `Initialize` 的实际 `NRelic.CreateNonNull` 链和已工作的原生选择界面。修正：初始化后验证实体有效性，再保留原 `RebindVoteContainer`、布局和焦点流程；不改候选生成、权威玩家、序列号、上下文、随机数及 Neow 缓存恢复。下次修改前自检：在生产正常打开与动画完成后检查六个实体、可见范围、纹理、点击、默认焦点和禁用模式；已关闭或释放节点不得初始化，旧回调不得改变新局。
- 修改位置：`Patches/CharacterSelectGameplayPreviewExitPatch.Postfix`。原错误：本体 `StartNewMultiplayerRun` 等待进入游戏后再调用 `CleanUpLobby(false)`，页面此时可以已经释放；直接查询预览节点经 PengoTarot 重写进入 `GetParent` 抛 `ObjectDisposedException`，随后全局 `EndLobby` 未执行。依据：两个真实日志的同一调用栈，以及真实 Free 后的角色选择页和实际 PengoTarot Transpiler 红色复现。修正：调用节点 API 前验证页面和预览节点有效性，在 `finally` 中始终按 Prefix 捕获的旧房间身份执行全局清理，保留面板先解绑、再全局通知的顺序。下次修改前自检：覆盖释放后收尾、有效页面、预览缺失、重复清理、旧房间回调及新房间隔离；不能仅增加 `return` 而漏掉解绑，也不能把本体清理生命周期说成 Mod 所拥有。
- 修改位置：`Settings/ReAstralPartyModSettings` 的 Neow 额外选项枚举工厂和标题文案辅助方法。重复错误：账本已记录星辉同类问题，却仍使用 `Literal(GetTitle(value))` 在注册时解析本地化并冻结 fallback。依据：真实 0.6.131 启动日志只有五项 fallback WARN，initializer 继续成功；独立 `LocManager.Instance == null` 的生产注册复现五次过早 `GetRawText`。修正：按既有星辉同类实现使用 `T` 创建延迟文案，运行时标题复用同一工厂，保留五个值、现有键和原 fallback。下次修改前自检：完整检查其他枚举注册工厂，不把委托等同于延迟解析；在本地化未初始化的进程走生产注册，再让同一组文案依次解析三语并返回原语言，不能把警告修复描述成人格空白的根因。
- 修改位置：`StartingPersonRelicSelectionScreen` 的打开、选择等待、动画、发放和关闭生命周期。原错误：恢复完整开屏后，提前关闭使超时等待正常返回，旧流程进入 `P104` 补救并访问释放后的 Holder，产生 `P199 ObjectDisposedException`。依据：真实 132 Host 开屏关闭红色测试；既有 `_closed`、`_overlayClosedSource` 和远端任务异常观察入口。修正：关闭及 `_ExitTree` 唤醒原关闭源，等待及副作用前后核对关闭；远端结果在关闭后不再保留新 choice ID 或提交结果，未拥有的原生等待仅观察异常。下次修改前自检：覆盖 Build 等待、Host／Client／Automatic／Singleplayer、直接 Free、动画关闭及晚回包，检查取消后没有超时补救、候选 RNG、广播和新发放；不能跳过关闭来取得绿色结果。
- 修改位置：同屏幕 `AwardRelicsAsync` 与调用方 `StartingPersonRelicSelectionPatch.OpenSelectionOverlayAsync`。风险：提前取消 completion 会让调用方恢复 Neow 时旧 Obtain 仍在写状态；全部发放并保存后的 0.2 秒延迟若报取消，会把成功局当作未完成。依据：当前原生命令 await、SaveRun 链及已有调用方 `EndSelection`／Neow 缓存恢复链。修正：已发出的 Obtain／SaveRun 完整等待，关闭后停止后续发放；全部保存成功后的显示延迟保留成功。屏幕自身取消由调用方返回 false 并释放 processing 标记，其他异常仍抛出，沿用 Neow 缓存恢复。下次修改前自检：发放 await 中不能先取消 completion；保存后关闭必须成功；提前关闭返回 false 且清 processing、不标 completed；不重新生成 Neow 或改变上下文、同步权威及正常结算规则。
- 验证记录：本轮红色复现和隔离测试统一在 `_build_out/test-artifacts/compat113-followup/`，交付记录在 `doc/tasks/compat113-followup/`。构建、安装、隔离界面及真实双人证据分别填写；未取得新主客机选择、发放、Neow 恢复和 checksum 日志前，不宣称联机问题完全修复。此条目只约束已验证的初始化、清理与文案时机及关闭生命周期，不扩大为新权威状态或重建事件规则。

## 2026-11-26 特殊主动技能与人格移除边界

- 修改位置：Relics/PersonSkills/PersonSkillSpecialEffects、PersonSkillCatalog、Online/PersonSkillActivationAction，以及凛、风水、玲玲的冷却入口。原错误是把保留的技能牌当作主动技能本身，并把玲玲的逐敌易伤错误分给风水。依据为用户逐项确认：凛主动发动调查发现；风水祝福所选玩家，自己获得福祸相依；只有玲玲为每名敌人独立随机0或1层易伤。修正为按钮专属效果委托，实体牌源码保持不变；玲玲按稳定敌人快照逐敌抽取CombatTargets随机数，选择继续使用真实PlayerChoiceContext。下次自检逐个人格对照目标、资源归属、主动效果、保留卡牌及冷却，不能把相邻句子的主体合并；随机数必须每敌各取一次。三种效果的边界与逐端顺序隔离检查通过，实机联机尚待确认。
- 修改位置：Compat/Core/CompatContentGate与Utils/PersonSkillCardFilter。风险是只从适配清单删去希罗，却仍由人格候选、外部角色强制异格、图鉴或自然获取入口提供该内容。依据为当前PersonRelicRegistry、AstralRelicAvailabilityHelper、BannedRelicRegistry和原兼容门共同使用可用性过滤。修正为关闭希罗人格及三张专属牌的可用性，去掉其强制开启异格池的条件；类型、ID和本地化留作旧存档解析。下次自检覆盖外部模组已加载、原型与实例、候选及图鉴、自然获取、强制池条件，并核对逐风者兼容不受影响。门禁隔离检查通过，实际新局与旧存档界面仍待验证。

## ReAstralParty 米米β回放与第一幕人格入口：2026-12-03

- 修改位置：`Relics/PersonalityDerivativeSolidStateTime`、`Utils/SolidStateTimeHelper` 和 `Online/StartingPersonNeowReadyFlow`。原错误：米米β回放反射调用私有 `OnPlay` 并手动结束执行，绕过当前 0.114 的 `CardCmd.AutoPlay`、`BeforeCardAutoPlayed` 和 `OnPlayWrapper`；`AnyAlly` 被错误指向持有者；第一幕非 Neow 入口用 `ActFloor > 0` 拒绝实际首层。
- 依据：仓库内 `ProphecyReplicantGroup` 已将真实 `PlayerChoiceContext` 传入 `CardCmd.AutoPlay`；当前运行时原生自动播放链负责选择上下文、出牌钩子和执行收尾；`StandardActMap` 起点 row 为 0，进入房间时 `ActFloor` 为 row + 1。
- 修正：保留米米β的临时无视觉出牌堆和 `finally` 清理，改为原生 `CardCmd.AutoPlay(choiceContext, card, target, AutoPlayType.Default, false, true)`；`AnyAlly` 按 NetId 从存活的其他同阵营玩家稳定选取，无目标跳过；门禁抽出 `IsActOneEntryFloor` 允许 Act 1 的 0/1 层，其他幕和后续楼层继续拒绝。
- 下次修改前自检：逐项检查牌副本、升级/附魔、记录次数、首回合时机、目标稳定性、临时牌清理和两端上下文；不要把私有 `OnPlay` 当作自动播放替代；覆盖楼层 0/1、楼层 2、其他幕、设置关闭、Neow 缓存恢复和 Host 广播。
- 验证边界：源码对照、`git diff --check`、针对性静态检查、`dotnet build`（0 警告/错误）及 B 盘 PCK 资源校验通过；尚无新的双人实机回放、人格入口和 checksum 日志，不能把联机行为称为实机已证实。
