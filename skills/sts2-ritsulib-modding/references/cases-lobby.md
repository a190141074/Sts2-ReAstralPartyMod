# 经验账本 · 准备房间、玩法设置与界面

[返回必读规则与专题索引](experience-ledger.md)。文中的版本、路径、验证结果和处理步骤均为当时记录。先读命中条目的自检项，执行前用当前检出与依赖复核。

## ReAstralParty 准备房间：2026-11-10 卡牌设置与开局指定项

- 修改位置：`Settings/GameplaySelectionSettings`、`LobbyGameplaySettingsSync`、`ReAstralPartyRunSettingsSync`。风险：界面定时器到初始遗物池之后才取得配置，或逐字段映射漏掉指定项。依据：当前 RitsuLib 的 `PrepareNewRunPayload` 在 Committing 后构建 payload，InitializeNewRun 前导入；既有 run settings 使用同一个保存槽位。修正：在 Committing 固化房主完整快照，schema 升到 22，新增字段贯穿模式默认值、克隆、本局保存和运行读取。下次自检：用真实 PacketWriter/Reader 与 RitsuLib payload 验证完整往返、权限、旧字段缺省和开局编辑冻结。
- 修改位置：`Screens/LobbySettings`、准备页挂载补丁与 `LobbyGameplaySettingsSession`。风险：旧文件混合界面和网络观察，关面板误停收包，退出残留订阅；只释放弹窗节点会残留原生 OpenModal 与遮罩。依据：当前 `NModalContainer.Add/Clear` 及旧准备页角色判断。修正：观察器独立于可见性；只经 Host/Singleplayer 写入最新快照；打开前检查原生容器、关闭经 Clear，退出 Dispose。下次自检：客机可独立查看，完整更新不逐字段漏传，重复开关、外部模态窗口、退出与延迟回调均安全。
- 修改位置：`TokenSeriesAvailabilityHelper.TryGetState`、`GameplaySelectionRules`。实际检查发现：复用原 `NormalizeSeries` 会过滤新指定的 FinalArena，导致本局组合错误。依据：旧 helper 明确服务于不含决赛的控制台/普通候选，隔离真实本局测试在“指定决赛＋森秋”失败。修正：指定结果用状态对象 Normalize 去重排序；其他路径保持旧语义，决赛遗物资格使用有效拓展列表。下次自检：先读完整同类 helper，覆盖零/一/二个指定、第三个限制、全拓展/禁用/智械、不同点击顺序以及冻结结果优先。
- 修改位置：`Distortion/FinalArenaComponentSelection` 与运行指定值 getter。风险：固定组件破坏五组件及难度约束，或条件失效、读档后重新影响既有结果。依据：原组合枚举与确定性排序，以及 FinalArena 持久化和每玩家重复应用保护。修正：只过滤合法三组件候选或固定裁判关注；条件失效返回不生效值，原冻结及效果同步保持，控制台显式重抽不强制本局初始指定。下次自检：逐一验证 21 个组件、总难度 0/-1、旧算法逐 seed 一致和真实保存 payload 恢复；不改动电击枪的权威状态及幂等同步。
- 修改位置：`LobbySettingCard`、`LobbySettingsEntry`、三语设置资源。实际检查发现：纹理赋值顺序使最小尺寸撑出卡框，部分标题在节点入树后因字体回退与主题行距覆盖状态；英日原 Jewelry key 缺失也会中断整页构造。依据：真实 Godot 隔离渲染截图、首个 LocException 和实际 Label 行高。修正：先设 IgnoreSize，再设纹理与尺寸；固定文字区域并在真实布局后收敛字号；补齐三语 key、导出 cover 和 PengoTarot MIT 许可。下次自检：不能只用构造时尺寸或中文截图；检查所有可见卡构造完成，三语与 1920/1280/宽屏下标题、状态、说明和子选项不重叠。
- 验证记录统一在 `doc/tasks/lobby-card-settings/delivery.md`，隔离测试与原始截图在 `_build_out/test-artifacts/lobby-card-settings/`。构建、安装与隔离引擎检查不能替代真实双人开局、首战、保存重进、checksum、实体手柄或与 PengoTarot 同启用的实机证据。

## ReAstralParty 准备房间：2026-11-11 开局后重复加锁与清理挂点缺失

- 修改位置：`Online/StartingPersonRelicSelectionPatch.RunAfterStartRun`、`Settings/ReAstralPartyRunSettingsSync.RunSettingsSyncState`。原错误：本局同步解锁后，人格启动补丁重新调用 `MarkRunStarting`；随后缓存返回不执行同步收尾。依据：0.6.116 日志先出现 `source=stored_snapshot`，之后才出现 P002/P005/P006；实际 `_syncTask != null` 分支直接返回。修正：删除人格启动补丁重复加锁，首次和缓存同步统一执行带房间身份的交接收尾，正常及固定兜底完成均解锁。下次修改前自检：逐一对照所有加锁位置、实际执行顺序及缓存路径，覆盖星辉开关两种值和连续三次重开，不能只测首次 Committing。
- 修改位置：准备页挂载补丁、`LobbyGameplaySettingsLifecycle`、`LobbyGameplaySettingsSession`、`CharacterSelectGameplayPreviewPanel`。原错误：向角色选择页未声明的 `_ExitTree` 查找挂点后静默跳过；页面复用时房间身份、旧快照及订阅未可靠清理。依据：当前 v0.107.1 反编译确认 `AfterInitialized`、`CleanUpLobby(bool, NetError)`，清理会将 Lobby 置空，成功开局、取消和失败均经过此入口。修正：在真实初始化后绑定房间，清理前捕获身份、清理后释放对应房间；委托捕获连接及房间身份，身份检查与应用在同一锁内完成；旧异步和延迟回调不能影响新房间，本局保存快照保持。下次修改前自检：确认挂点确实注册，测试同页复用、取消、断开、启动失败、重复清理及旧回调；不能把节点释放等同于房间已关闭。
- 修改位置：`LobbySettingCard.Present`、`LobbySettingCatalog.IsActive/ArtOptionId` 和总览刷新。原错误：锁定颜色覆盖启用颜色；总览把翻译摘要传给图标映射，并把没有指定的项也视为已选中。依据：实际 Present 的 locked 优先分支及 Summary 调用链，子选项则已使用稳定 option.Id。修正：启用或选中始终亮色，权限由边框和提示表达；空指定项暗色，总览选图使用稳定 ID。下次修改前自检：覆盖客机已启用、房主关闭、规则锁定已选中及三语切换，检查真实 Godot 颜色和资源路径，不只检查文字与子选项。
- 修改位置：`CreateSafeSnapshot`、`GetCurrentContentMode`、纯真天使 getter、快照生成和三语说明。原错误：所谓安全快照读取本机配置，纯展示字段混入玩法交接。依据：`CreateSafeSnapshot` 原来转发 `CreateRuntimeSnapshot`；实际卡面经 `EnableHiddenBetaCardPortraitMode` 读取本机配置，而运行快照 getter 没有卡面调用方。修正：缺失权威数据时使用固定玩法默认值；纯真天使始终本机独立，旧存档字段仅保留兼容，新生成玩法快照不复制本机值，保留原隐藏卡面组合。下次修改前自检：让主客机本地配置相反，分别核验玩法快照及本机卡面；固定默认值仍可能与房主不同，不能称作已消除联机分歧。
- 修改位置：`CharacterSelectGameplayPreviewPanel.Open/OnClosed`。原错误：弹窗 `QueueFree` 后的 `_ExitTree` 回调会延迟解除入口暂停；旧弹窗回调还可能清空新弹窗引用。依据：真实 Godot 专项检查 `reopen-fourth-errors.log` 在实际 `CleanUpLobby` 补丁收尾后报告“清理后入口暂停”失败；`LobbySettingsPopup.Close` 经原生容器清理后，`_closed` 在节点退出时才执行。修正：读取及写入委托绑定创建时的 session，关闭回调同时核对房间和弹窗身份；已清理房间或旧弹窗回调不能更改入口与新弹窗。下次修改前自检：先清理旧房间，再在同页打开新弹窗并触发旧关闭回调；确认入口暂停、新弹窗引用和订阅均正确。
- 验证边界：专项记录保存在 `doc/tasks/lobby-card-settings/reopen-fix.md`，测试材料使用 `_build_out/test-artifacts/lobby-reopen/`。完成时分别记录静态、真实运行时隔离、构建/导出、安装及双人实机证据；Spine 动画异常没有关联证据时单独记录。

## ReAstralParty 准备房间：2026-11-11 星辉选项在启动时提前解析本地化

- 修改位置：`Settings/AsterismSettings.CreateAsterismModeTitleText`、`ReAstralPartyModSettings.RegisterSettingsPage`。原错误：向 `AddEnumChoice` 的工厂传入 `ModSettingsText.Literal(GetAsterismModeTitle(value))`，注册时立即调用尚未初始化的 `LocManager`，中断 `MainFile.Init`；后续准备页入口补丁未注册。依据：用户真实 `godot.log` 中已加载 0.6.120 的业务 DLL/PCK 哈希，首个本 Mod 硬错误进入 `AsterismText` 和 `AddEnumChoice`；独立 Godot 进程先于 LocManager 调用生产 `RegisterSettingsPage`，复现同一异常。
- 修正：选项工厂使用现有 `T` 创建 `ModSettingsText.LocString`，注册只保存本地化键，显示时解析当前语言；准备页名称也复用该延迟文案。保留完整玩法快照、权限、设置值和三档地块规则，不调整入口挂点来绕过启动错误。
- 下次修改前自检：1) 对照实际 settings builder 是否立即枚举工厂，不把工厂等同于延迟执行；2) 启动测试在独立进程且 `LocManager.Instance == null` 时调用真实注册入口；3) 注册后的同一文案对象覆盖三语切换，不将启动回退文案冻结成 Literal；4) 通过生产 registrar 和真实 RitsuLib 动态补丁注册核对入口，不能只手动安装 Postfix 或直接创建弹窗；5) 隔离模型、原生联网替身和真实游戏启动的证据分别报告，构建或弹窗截图不能证明真实准备页入口已恢复。

## ReAstralParty 准备房间：2026-11-12 星辉点击反馈、硬邻接和 Max 显示

- 修改位置：`LobbySettingCatalog.Options/Present`、`LobbySettingsPopup.ApplyOption/Refresh`、`LobbySettingsOptionsPanel.Refresh`、`LobbySettingCard.Present`。风险：选档只更新枚举但不开启，选择后收起面板；主卡保持旧标题或说明，焦点默认落到首项后覆盖 Max 预览。依据：用户最后确认的交互计划及现有完整快照更新入口；旧测试直接设置选中值或调用 Inspect，不能覆盖从关闭／未指定状态点击的完整路径。修正：选档与启用一次提交，重复当前项关闭；统一快照展示，主区与右侧预览分开刷新，保留面板、有效焦点和滚动。下次修改前自检：从关闭状态验证三档开启、切换、反选及独立开关；指定拓展增删、两项限制、畸变反选、必选枚举、规则锁和客机只读均走真实控件输入；主卡与详情同步，远端刷新不写玩法状态，不能靠手动 Inspect 让断言通过。
- 修改位置：`BasePlatformGenerationRules.Range/Allocate/ImproveAdjacency`、`NodePlatformGeneration`。风险：把坐标或相邻行当成直接连线；软邻接偏好抢占稀缺房间，硬限制被兜底突破，交换改变数量或房间合法性。依据：当前原生 MapPoint.Children 及用户明确的保障点 1–2／2／2、最多两个规则。修正：直接连线无向化，Plus 去重，三类硬邻接失败时减少数量；按硬合法候选判断稀缺度，普通类型先避开同类再回退，溢出只用两类兜底；合法交换只接受严格减少同类连线且保持各类数量及房间限制。下次修改前自检：实际分配覆盖 33／32／24／23 容量边界、稀缺房间、硬限制不足、软回退、交叉、溢出和交换；稳定输入顺序及 seed，重复准备和旧档保持冻结，不让客户端生成或推进 RNG。
- 修改位置：`NodePlatformRouteVisual._Process` 及地图显示夹具。风险：Max 有旧路线时仍被高亮；测试清空路线模拟 Max，没有读取真实本局档位。依据：原显示直接读取保存路线，而生产档位通过本局设置快照读取。修正：先恢复原生颜色，再按实际档位决定是否高亮；测试明确设置 Standard／Plus／Max 并在 Max 保留旧路线。下次修改前自检：路线并集、原生节点及连线颜色、地块图标、重复刷新和退出还原分别检查；保存数据及 RNG 不变。隔离 Godot、安装哈希及启动日志不能替代真实双人开局、首战、读档和 checksum。
- 修改位置：`_build_out/test-artifacts/asterism-plus-max/ui/harness/SelectionInteractionChecks` 的三语初态。原错误：仅清空指定项和星辉开关，沿用上一种语言已经切换的 `TokenSeriesMode` 和 `EnableMechTideMode`，第二种语言的指定拓展因此按规则锁定。依据：诊断日志明确记录 `mode=Disabled; mech=True; updates=90->90` 及完整锁定理由；第一种语言的两项选择和反选已成功。修正：每种语言重新创建同一完整合法快照并恢复编辑权限；真实控件输入复跑三语和综合 2,193 个断言通过，未修改生产锁定条件。下次修改前自检：覆盖跨语言与多轮循环的全部状态初值；点击不生效先核对快照、规则锁和鼠标落点，不能把夹具污染误判为生产回归。

## ReAstralParty 大厅角色 UI 续修拖延与偏题：2026-12-05

- 修改位置：`LobbyCharacterCropEditor`、`LobbyCharacterSlot`、`LobbyCharacterRoster`、`LobbyCharacterReadySkin` 及仓库续修／交付流程。原错误：用户给了原始图标和场景截图，也指出前序拆包已有素材、屏幕只有两个候选图标；我仍先做泛化资产检索，绕到其他模组的资产工具，再重复查看拆包和图集。没有把四项功能、底边半圆及按钮不重叠列成验收清单，导致准备预览按钮挡住介绍热区、底部浏览入口仍未按截图实现。用户纠正“直接用拆包版本”后，我又把已提取的确认贴图经灰度转换生成新文件，没有逐像素复用已核实原图。用户连续催促后仍启动额外场景验证，最终失败在单机原生背景断言，没有覆盖待验 UI；安装构建脚本因旧变体目录停止后，又用手工方式更新当前文件和版本索引，偏离完整 bundle 路径。
- 依据：关联续修线程及 2026-12-04 22:16 至 2026-12-05 01:20 左右的本轮记录；用户在开始阶段已确认方案，之后多次明确复用先前拆包、按截图实现和加快交付。已有资源位于 `_build_out/test-artifacts/lobby-character-select/assets-inspection/extracted/` 与 `assets-inspection/crop-icon-evidence/`。`LobbyCharacterSlot.LayoutSlot` 把 `_info` 放在 `(8, 8)`，而 `LobbyCharacterCropEditor.Present` 起初也把预览按钮放在同一位置；`runs/browse-ui-20261205-3/errors.log` 记录真实介绍点击未打开。随后 `runs/final-0.6.167/result.json` 只记录 12 项后在“单机保留原生角色大图与信息”失败，未到达介绍点击及底部浏览检查。`business-0.6.167.log` 记录构建与 45 项资源检查成功；`install-receipts/lobby-character-select-0.6.167.json` 记录当前 0.114 文件安装和 SHA256，但不证明场景行为。
- 根因：已有的“用户催促时停止外围工作”只写成通用提醒，没有规定如何承接前序任务、怎样冻结用户的截图和素材决定，也没有要求逐项核对真实点击区域与形状。因此仍把搜索活动误当成进展，没在首次动手前验证视觉结果；随后把无关夹具失败置于已授权安装之前。
- 修正：本次在 ReAstralParty skill 新增“截图驱动的大厅 UI 续修”，明确优先读取原线程／原图／已拆素材，直接复用已核实原始图像字节，不做灰度、Modulate 或重编码；列出逐项视觉和输入验收点，检查控件层级、重叠与裁切，催促或要求跳过测试时停止可选工作；完整 bundle 受阻时，先给打包脚本增加并验证隔离输出根参数，再走完整校验，不手工拼装或改索引。
- 下次自检：1) 前序线程是否已有明确确认、图标来源、用户更正或安装授权；2) 把用户编号要求逐条映射到节点、屏幕坐标和点击矩形；3) 对照原截图核验素材、底部形状和位置，并验证相邻控件实际鼠标命中；4) 用户指定原图后复用已经提取并有哈希记录的原始字节，不重开无关资产检索、不滤镜重编码；5) 遇到催促或“别测”时不启动新场景测试，先完成已授权生产修复与安装；6) 旧变体使 bundle 阻塞时保护它们，隔离打包当前目标并走完整校验；7) 失败测试若早于目标断言，只报告为前置夹具失败，不当作目标 UI 通过或阻止授权安装的理由。
- 验证边界：`skill-creator` 的 quick_validate、`git diff --check` 与两个安装镜像校验通过。本次只改 skill／经验文档，没有构建或重装产品。此前产品层构建／资源导出通过、当前版本文件安装哈希通过；隔离场景检查未通过且未重跑，图标并排、底边半圆和真实游戏点击尚无新鲜运行证据，不得称为场景验收完成。
