# 筹码商店主客机同步修复交付

日期：2026-11-08。交付版本：**0.6.92**。修复目标：游戏 **v0.107.1** 的新开双人局进入筹码商店节点。

后续首战持久化字段网络编码修复已交付 **0.6.93**：见 [first-combat-divergence/delivery.md](first-combat-divergence/delivery.md)。本页保留 0.6.92 的筹码商店实现及历史产物证据；当前安装、编码检查和仍待实机验收项以续项记录为准。

本任务的测试源码、测试脚本、运行/安装/验证记录及原始证据均已集中到本机 `_build_out/test-artifacts/`，由 Git 忽略，见[档案说明](../../../_build_out/test-artifacts/README.md)。本目录仅保留两份交付说明；后续脚本日志写入档案任务的 `latest/`。

## 问题与实现

旧处理器在首次地图生成后注册，只发送一次坐标，缺少主动请求及补发；顺延、清除和查询补选也未经过完整广播。客机缺少坐标时仍会抽取普通事件。以上是源码缺陷；没有测试人员本次双端日志，不能确定原反馈走中了哪条路径。

现在在 `RunStartedEvent` / `RunLoadedEvent` 绑定处理器。仅主机或单机选择、顺延和清除节点。原 `astral_relic_store` 保存槽位继续保存 `StoreNodesByAct` 和 `ConsumedActKeys`，没有新增持久化字段；传输快照只是该状态的冻结副本，客机整体写回原槽位，包括清除旧节点和只更新筹码商店开关。

协议 schema 3 包含请求、快照、确认、放行及失败消息。消息携带种子、主机局会话身份、客户端请求会话身份、地图生成序号、轮次、幕、阶段、坐标和状态版本。旧局、旧客户端、旧轮次、旧版本以及非权威发送者的消息不能覆盖当前状态；重复快照只应用一次。每个发送方最多暂存一条提前到达的下一轮消息，已完成的上一轮可回复迟到请求并补发放行。

新增窄补丁包装 `RunManager.GenerateMap` 和私有 `ExitCurrentRooms` 的原任务。地图生成后确认整份状态；退出旧房间后、房间类型和事件抽取前再次确认。主机等待所有当前连接的玩家确认后放行，每秒重试，30 秒失败则传播错误并终止该次流程。消息采用 Reliable 且不参与本体加载缓冲，避免加载中的握手互相等待。断线取消本地等待并解除订阅；远端断线移出确认集合，重连须重新确认。重连独自重建地图/房间时通过主机补齐轮次及地图序号基准。

第二幕开场冲突在入房确认前由主机顺延到后续普通事件节点，没有候选时清除商店节点；所有端保留集成战略开场剧情。当前外部 API 返回 false 时尊重该结果，只有缺少 API 才按旧版历史判断。秘境和临时地图继续排除。最终商店坐标的事件池后缀继续使用 `SwapToOrCreateAtIndex`，保留其他事件和正常访问计数；图标刷新与查询只读取保存状态。

价格、奖励、120 金币准入条件、内容 ID、注册特性、资源路径及玩家文案均保持原样。未修改人格、战斗结算、其他卡牌或遗物。

## 受影响文件

本次局部文件树如下；同目录其他文件未改。

```text
ReAstralPartyCardCode/
├─ Events/AstralRelicStore.cs
├─ Online/
│  ├─ AstralRelicStoreMapSync.cs
│  ├─ AstralRelicStoreMapMessage.cs + .cs.uid
│  └─ AstralRelicStoreSyncRound.cs + .cs.uid
├─ Patches/
│  ├─ AstralRelicStoreTransitionSyncPatch.cs + .cs.uid
│  ├─ AstralRelicStoreEventPoolPatch.cs
│  ├─ AstralRelicStoreMapIconPatch.cs
│  └─ GameplayPatchRegistry.cs
├─ Settings/ReAstralPartyRunSettingsLoadPatch.cs
└─ Utils/AstralRelicStoreMapHelper.cs
ReAstralPartyMod.json
doc/tasks/astral-relic-store-multiplayer-sync/
├─ delivery.md
└─ first-combat-divergence/delivery.md
_build_out/test-artifacts/astral-relic-store-multiplayer-sync/（本机档案，Git 忽略）
├─ CheckAstralRelicStoreSync.ps1
├─ tests/{Protocol, Godot}/
├─ installation.json、verification.json、local-runtime-test.md
├─ historical-build/Protocol/{bin, obj}/
└─ evidence/
```

| 文件 | 职责 |
| --- | --- |
| Events/AstralRelicStore.cs | 提前注册、权威节点写入、状态版本通知、完整快照与原保存数据替换。 |
| Online/AstralRelicStoreMapSync.cs | 当前局网络会话、等待与重试、提前消息、读档重连、取消及订阅释放。 |
| Online/AstralRelicStoreMapMessage.cs | 完整快照和身份元数据的可靠协议序列化及输入校验。 |
| Online/AstralRelicStoreSyncRound.cs | 可独立验证的请求、确认、放行、失败和连接玩家集合状态机。 |
| Patches/AstralRelicStoreTransitionSyncPatch.cs | 两个本体异步任务完成后的可等待同步入口。 |
| Patches/GameplayPatchRegistry.cs | 安装新增同步补丁。 |
| Patches/AstralRelicStoreMapIconPatch.cs | 同步后调用原图标更新，保持现有图标资源及投票。 |
| Patches/AstralRelicStoreEventPoolPatch.cs | 明确后缀与集成战略 Prefix 的关系；行为转发保持原入口。 |
| Utils/AstralRelicStoreMapHelper.cs | 只读节点查询、主机提前顺延、有效坐标校验及外部开场 API 边界。 |
| Settings/ReAstralPartyRunSettingsLoadPatch.cs | 原读档任务结束后完成筹码商店轮次对齐。 |
| 三个新增 .cs.uid | Godot 为对应新脚本生成的稳定资源关联。 |
| ReAstralPartyMod.json | 每次主项目构建前递增补丁版本，最终为 0.6.92。 |
| _build_out/test-artifacts/astral-relic-store-multiplayer-sync/CheckAstralRelicStoreSync.ps1 | 只执行本任务协议测试及独立 Godot 检查，使用隔离目录和用户数据目录。 |
| tests/Protocol 两个文件 | 链接实际生产状态机，模拟延迟、丢包、重试、版本、失败、断线及重连确认。 |
| tests/Godot/Harness.cs | 初始化最小真实模型、保存槽位、序列化及补丁环境。 |
| tests/Godot/NodeChecks.cs | 真实地图候选、只读查询、清除、事件池成员和访问计数验证。 |
| tests/Godot/CoordinatorChecks.cs | 真实生产 Session、可控传输、跨局身份、重连基准和实际退出任务等待验证。 |
| tests/Godot/IntegratedStrategySeams.cs | 明确标注的外部开场/秘境/临时地图测试替身，不能代替外部 Mod 实机测试。 |
| delivery.md、verification.json、installation.json、../../../_build_out/test-artifacts/astral-relic-store-multiplayer-sync/evidence/ | 范围说明、分层验收、安装备份及版本/哈希证据。 |

新增及明显扩展的生产手写文件均少于 500 行；职责分别保持在模型、网络、补丁和现有地图 helper 中。

## 验证

执行入口：仓库根目录运行 `pwsh -NoProfile -File _build_out/test-artifacts/astral-relic-store-multiplayer-sync/CheckAstralRelicStoreSync.ps1`。

| 层级 | 结果与证据 |
| --- | --- |
| 静态 | `git diff --check` 通过；skill 副本校验输出 `Skill mirrors match.`；节点写入调用点全部核对；旧缓存/查询补选/旧 BroadcastNode 已移除；本地化与价格奖励没有变更。见 ../../../_build_out/test-artifacts/astral-relic-store-multiplayer-sync/evidence/static.txt。 |
| 协议自动化 | **42 项通过**，链接实际 `AstralRelicStoreSyncRound.cs`；覆盖两/三玩家、晚注册、消息丢失、重复、不同范围与旧版本、断线、重连重新确认、失败传播及保存状态恢复。见 ../../../_build_out/test-artifacts/astral-relic-store-multiplayer-sync/evidence/checks.txt。 |
| 隔离引擎 | **68 项通过**，使用实际 v0.107.1 / 当前 RitsuLib / 最终业务 DLL 和 PCK；包含真实生产 Session 与真实 patched ExitCurrentRooms 任务的等待/放行。见 ../../../_build_out/test-artifacts/astral-relic-store-multiplayer-sync/evidence/godot.txt。 |
| 编译 | 最终 `dotnet build ReAstralPartyMod.csproj`：0 警告、0 错误，中文本地化 14 文件通过。见 ../../../_build_out/test-artifacts/astral-relic-store-multiplayer-sync/evidence/build.txt。 |
| 资源导出 | 0.107.1 DLL/PCK 导出到 `_build_out/ReAstralPartyMod/lib/0.107.1`；11 项必需 Godot 资源校验通过。 |
| Bundle | 复用已有 loader 与 0.111.0 文件，运行 `BuildModBundle.ps1 -ValidateOnly -BetaDist _build_out/ReAstralPartyMod/lib/0.111.0` 重建索引并校验选择和哈希。见 ../../../_build_out/test-artifacts/astral-relic-store-multiplayer-sync/evidence/bundle.txt。 |
| 安装 | 先备份被覆盖文件，再安装完整 9 文件；安装版本和全部 SHA256 与源包一致，索引 DLL/PCK 哈希逐项匹配；uploader 元数据保持原样。详见 [installation.json](../../../_build_out/test-artifacts/astral-relic-store-multiplayer-sync/installation.json)。 |
| 真实运行时 | 后续本地启动检查已完成真实无窗口与 OpenGL 双端 ENet 握手，进入同一个两人角色准备大厅；两端加载最终 DLL/PCK，内容哈希一致。OpenGL 两端未出现 ERROR 级日志。未开始游戏局，详见 [local-runtime-test.md](../../../_build_out/test-artifacts/astral-relic-store-multiplayer-sync/local-runtime-test.md)。 |
| 联机实机 | **筹码商店玩法尚未验收**。本地真实双端检查只覆盖加载、连接与大厅设置；没有地图、入店、购买和退出事件后的 checksum。用户已决定自行测试，自动启动已停止。隔离引擎检查的传输和集成战略入口仍使用测试替身。 |

命中的 skill/账本约束：先核对外部共享 Hook 的 Prefix、短路和事件池交换语义；只保留原持久化权威状态并禁止 UI 补选；保持 Host/Singleplayer 明确权威；失败按首错收敛；检查完整包安装和变体索引。交付说明位于 `doc/tasks`，用户要求本地保留的测试资料集中到 `_build_out/test-artifacts/`。本次不修改 skill，也不以构建或模拟结果宣称 checksum 已修复。

## 安装与剩余验收

安装位置：`D:\Steam\steamapps\common\Slay the Spire 2\mods\ReAstralPartyMod`。备份位置、前后版本和每个文件的 SHA256 见[安装档案](../../../_build_out/test-artifacts/astral-relic-store-multiplayer-sync/installation.json)。**本次修复只包含在 0.107.1 变体**；0.111.0 保留原有 DLL/PCK，未包含本次修复。

两端均使用最终完整包和相同前置/集成战略版本，按以下最小场景复测，并保留两端同一时间段日志：

1. v0.107.1 双人新开局，进入商店节点；对照各端地图生成序号、幕和坐标、商店图标、`Begin`/`Released` 范围及最终事件 ID `RE_ASTRAL_PARTY_MOD_EVENT_ASTRAL_RELIC_STORE`。
2. 购买一次奖励，对照购买者金币、遗物和消费记录；离开事件后对照事件池顺序、访问计数及原生 checksum，确认没有 StateDivergence。
3. 第二幕开场与商店重合，确认双方保留相同开场剧情且商店顺延到同一后续普通节点；没有候选时双方均清除。再验证不重合时两个节点均保留。
4. 补测秘境、临时地图、关闭开关、同幕再次访问；检查没有误替换外部事件或额外访问计数。
5. 保存退出后双人读档；其中一端断线重连，再进入下一个节点；核对 CatchUp 后的轮次及地图序号。补测确认期间断线后重连，确认旧确认未被复用。
6. 延迟或缺失商店协议消息时，确认流程等待；超过 30 秒后两端停止该次入房并报告同步失败，不能继续抽取不同事件。

这些真实网络、UI、购买和 checksum 项必须以双端实测补齐，当前交付保留为待验收。
