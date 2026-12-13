# 准备房间与角色界面

从 [房间案例](../../sts2-ritsulib-modding/references/cases-lobby.md) 选择对应检查。开局、Neow、准备页已释放和延迟文案还要查 [人格案例](../../sts2-ritsulib-modding/references/cases-personas.md) 的 11-21 与 12-10 记录。代码路径相对 `ReAstralPartyCardCode/`。

## 设置与快照

- 先区分通用设置、本地显示和玩法。通用设置保持单份全局值。玩法的原版模式、整合包模式及可编辑、锁定、隐藏条件先查 `Settings/AstralContentModeRegistry.cs`。
- 沿 `ReAstralPartyModSettings` 持久化与 `RegisterSettingsPage()` → `LobbyGameplaySettingsSync` 消息 → `ReAstralPartyRunSettingsSync` 保存与恢复 → `ReAstralPartyModSettingsManager` 本机及 `IRunState` getter 逐段核对。覆盖旧设置、旧房间消息、旧存档缺字段的默认值。总开关须检查业务入口，隐藏 UI 不会关闭玩法。
- `Settings/LobbyGameplaySettingsSession.cs` 独立于弹窗可见性。只有当前房间未锁定的 Host 或 Singleplayer 可提交最新完整快照。客机和待同步状态只浏览。入口位置、面板开合和悬停保存在本机。
- 新字段贯穿模式默认值、房间 schema、克隆、规范化、本局保存及运行读取。对照 `Settings/GameplaySelectionSettings.cs` 中 `ReAstralPartyModSettingsManager.RegisterGameplaySelectionStaging` 的 `RunSavedDataLobbyStagingEvent` 订阅，在 `RunSavedDataLobbyStagingReason.Committing` 时写入既有设置槽位，早于实际开局 payload。不能等 UI 轮询或初始遗物池之后才同步。
- 设置注册早于 `LocManager` 初始化。星辉、Neow 额外选项等枚举工厂用 `T` 或 `ModSettingsText.LocString` 延迟解析，避免 `Literal(GetTitle(...))` 冻结 fallback。以本地化未初始化的独立进程调用生产注册入口，再核验三语与实际补丁注册。

## 房间身份与清理

- 开局锁属于实际 `StartRunLobby` 的 `Committing` 阶段。人格启动补丁不得在本局同步后再次加锁。首次同步、缓存返回和兜底共用收尾，旧局完成不能解锁新房间。对照实际运行时 `AfterInitialized` 和 `CleanUpLobby`，不能向未声明的 `_ExitTree` 静默注册。覆盖同页复用、取消、失败及连续重开，核验旧快照、回调、订阅和弹窗清理。
- 原生 `CleanUpLobby` 的收尾可能在角色选择节点释放后执行。先检查节点有效性再调用 `GetNodeOrNull` 等节点 API，同时保证捕获房间的全局清理始终执行。不能用提前返回跳过解除订阅。验证已释放页面、PengoTarot 的实际节点查询重写和同页重开身份隔离。
- 当前 `NModalContainer` 只容纳一个弹窗。打开前检查 `OpenModal`。关闭自身时经 `Clear()` 同时清理遮罩与屏幕上下文，不能只 `QueueFree()`。准备房间退出释放观察订阅和动画。
- 委托捕获连接、房间和弹窗身份，旧关闭回调不得清空当前引用。`CleanUpLobby(false)` 后人格广播仍需收包，按 [入局时序](personas.md#入局与早到广播) 检查设置与人格各自释放条件。

## 卡牌交互与星辉

- 对照 `Screens/LobbySettings/` 的 `LobbySettingCatalog`、`LobbySettingsPopup`、`LobbySettingCard` 和 `Settings/GameplaySelectionRules.cs`。星辉选档和启用状态在最新完整快照中一次提交。关闭时选档开启，开启时切档保持开启，重复点击当前档位关闭并保留档位。指定拓展和畸变允许反选，必选枚举不可取消。选完保持子面板展开。
- 卡牌亮度表示启用或选中，客机只读及规则锁定通过边框和提示表达。图标使用稳定 ID，不能把翻译摘要传入资源映射。纯真天使及隐藏卡面只读取本机设置，旧快照字段仅保留兼容。缺失权威快照的玩法兜底使用固定值，不读取客机配置，也不能宣称与房主必然一致。
- 主卡标题、状态、亮度、稳定图标 ID 及主区说明由同一快照解析。子卡悬停只更新右侧说明。首次展开聚焦当前选项，刷新保留有效焦点、滚动和当前预览。验证从关闭／未指定状态走真实控件输入，不能手动调用 Inspect 修正结果。远端快照刷新不能发起玩法写入。
- 三语控件检查每种语言都重新创建完整合法初态，不能沿用上一轮已经切换的拓展模式、智械狂潮或开关。点击未写入时先记录实际快照、规则锁及鼠标落点，不能为排除夹具状态污染而放宽生产锁定条件。
- `GameplaySelectionRules.NormalizeSeries` 负责指定项去重、排序和最多两个名额。`TokenSeriesAvailabilityHelper.NormalizeSeries` 用于不含决赛的普通候选，指定结果走状态对象 `Normalize()`。保留原三个模式。决赛可占指定名额，不进入普通随机池或全拓展池。优先使用已冻结的结果。
- 畸变指定只收窄原合法组合。检查人机对决、一种裁判关注、三个其他组件及总难度 0/-1。条件失效保留配置但不生效，已保存组件不重抽，控制台显式重抽保留原语义。
- 星辉地块相邻按原生地图直接连线的无向关系判断，Plus 交叉去重。保障点、医院、礼物各最多两个，同类硬邻接不可回退。其他类型先避开同类连线再软回退，只有两种兜底能超过配额。配额种类保证、稀缺房间优先和合法交换分别检查，Max 容量门槛为 33／24。已冻结结果不得重排。Standard／Plus 高亮路线并集，Max 即使保留旧路线也恢复原生颜色。显示刷新和退出不得写存档或推进 RNG。地块分配查 `MapPlatforms/BasePlatformGenerationRules.cs`、`NodePlatformGeneration.cs`。验证 33、32、24、23 容量边界和旧档。

## 截图和真实输入

- 续修先读用户点名的前序需求、确认方案、未完成项和原始截图。保留已确认的设计、素材来源和授权。把用户编号逐一映射到 `Screens/LobbyCharacterSelect/` 的目标节点、位置和点击矩形，区分单机与多人显示。
- 已有候选图标先查仓库、既有提取目录、清单与生成历史，再对照原图。用户指定拆包原图时复用核实过的原始字节，检查哈希。禁止通过 `Modulate`、灰度、重采样或重编码替代。缺少来源时查 [资产与布局](apmm-astralparty-assets.md)。
- 对照 `LobbyCharacterSlot`、`LobbyCharacterCropEditor` 等实际节点，检查 z-order、透明控件拦截、热区重叠、容器裁切、底部露出量、半圆贴边与图标间距。逐项核对原图与真实点击。测试若在目标断言之前失败，只记录前置失败。催促或要求跳过测试时按 [修复与复测](workflows.md#修复与复测) 收尾。
- `TextureRect` 先设置 `ExpandMode.IgnoreSize`，再赋纹理和目标尺寸。真实场景中的字体回退、行距和最小尺寸必须用三语渲染检查。手柄使用原生 `Control` 焦点与游戏 `ui_*` 动作，模拟事件不能称作实体手柄实测。
- 修改后运行此功能的规则、消息、暂存、保存恢复及真实 Godot 控件检查。额外核验 cover 导入、PengoTarot MIT 署名随包保留、完整 bundle 安装哈希。真实双人开局、首战、读档与 checksum 单列验收。
