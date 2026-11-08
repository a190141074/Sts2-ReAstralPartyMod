# 0.6.93 修复复查

后续处理：这两处回归已在 0.6.94 修复并完成专项验证、备份安装，见 [修复交付记录](review-fixes.md)。下文保留复查时的原始结论和证据边界。

复查日期：2026-11-08。范围：提交 `92a1b92` 相对 `320fdd1` 的筹码商店同步和首战字段编码改动，关联聊天 `01a1bb37-307f-7e80-8279-2d2d93afdce0`。

确认两个边界回归，均在隔离 Godot 进程调用当前生产 DLL 复现。它们不是已证实的原商店不同步原因。本轮没有发现可由现有证据确认的新开局商店同步主路径错误，也没有安装后真实双人日志可证明该问题已经解决。

## 发现

### P2：合法的局前手动排序会永久停止字段网络编码

位置：`Scripts/SavedPropertyCacheBootstrap.cs:83` 至 `89`；冻结发生在同文件 `63` 行，失败锁定发生在 `97` 行。

触发条件：启动时 RitsuLib 字段排序关闭，模型初始化后在没有游戏局、大厅或连接的主菜单执行前置提供的“立即排序”。当前实际 `STS2-RitsuLib.Runtime.dll` 的 `CanManuallyRebuildModelDbDeterministicCache` 明确允许这种状态，按钮调用 `RebuildDeterministicNetIdTableForSettings` 更新字段表。

结果：本 Mod 仍以进程启动时的旧表检查，首次后续编码报“冻结后的持久化字段编号发生变化”，并将 `_failure` 永久锁定。重新初始化也不能恢复，必须重启游戏。因此前置允许的局前操作会破坏之后的新局，而不仅是拒绝危险的局中重编号。

复现使用实际前置的许可检查和字段表重建函数，模拟关闭排序后的最终初始化表；日志依次确认 `premenu_sort_allowed=true`、`premenu_initial_table_valid=true`、`ritsulib_manual_sort_applied=True`、`premenu_rebuild_blocked` 和 `premenu_failure_latched`。没有点击真实设置界面或修改用户设置。

建议：在明确没有局、大厅或网络会话时协调合法重建及重新冻结；局中继续严格拒绝表变化。不能通过删除检查或允许局内自动重编号解决。

### P2：新增商店等待阻断 Replay 模式

位置：`ReAstralPartyCardCode/Online/AstralRelicStoreMapSync.cs:70` 至 `78`，调用入口为 `Patches/AstralRelicStoreTransitionSyncPatch.cs:34` 至 `35`。

`Register` 仅创建 Host/Client 会话，`EnsureSyncedAsync` 却只为 Singleplayer 提供独立路径。原生 `NetReplayGameService.Type` 为 Replay，因此已有地图的回放调用 patched `ExitCurrentRooms` 时，必然抛出“筹码商店同步尚未绑定当前局网络服务”。`GenerateMap` 的同一后缀入口也存在这个分支缺口。该入口不按商店开关跳过，因此关闭商店不能避免此问题。

隔离检查使用真实 `NetReplayGameService` 和实际打补丁后的 `RunManager.ExitCurrentRooms`，已得到 `replay_exit_blocked`。没有启动完整回放 UI。

建议：明确区分需要联网确认的 Host/Client、单机权威和读取已有状态的 Replay，避免将回放当作尚未注册的联机会话；回放不应自行选点或发送握手。

## 核对与验证

- 已读关联聊天的原始反馈、两份实施计划和交付结论，核对指定技能、经验账本、当前项目引用及外部 IntegratedStrategyEvents 实际源码。
- 核对外部 `EnsureNextEventIsValid` 的低优先级 Prefix、短路返回、开场条件及事件池交换；本 Mod Postfix 保留交换语义，查询不补选，选点/顺延由主机执行。
- 实际游戏 `release_info.json` 为 v0.107.1。检查的是当前 DLL 的具体调用顺序，空白的旧反编译索引未用作行为证据。
- 原协议检查 **42 项通过**；原隔离引擎检查 **68 项通过**。
- 原字段编码检查 **10 个进程、5336 个断言通过**；三个不同注册顺序的最终表一致。断言数包含逐字段检查，不代表同等数量的场景。
- 新增复现夹具编译 **0 警告、0 错误**；两项预期失败均复现，日志输出 `REVIEW_REGRESSIONS_CONFIRMED`。复现日志内的编码 ERROR 是故意触发，不计为正常玩法通过。
- 测试引用、构建暂存和已安装 0.107.1 业务 DLL 的 SHA256 相同：`B65A93097A6A753CB72AC34C531D4D235D257641906F0DFD9B7A71847098D152`。
- 未重新构建业务 Mod、递增版本、导出或部署；安装包仍为 0.6.93，0.111.0 的既有范围不变。

重连证据需要单独理解：原 Session 测试直接设置恢复标记和轮次，不能证明真实重连入口已贯通。本机 v0.107.1 的 `NJoinFriendScreen.JoinGameAsync` 对 Running 局显示 RunInProgress 并断开，因此不能把模拟重连通过写成当前版本真实重连通过；也不能把该原生限制算成本补丁引入的问题。

仍待用户双人实测：正常启动后最终表指纹、首战双方技能和 checksum；商店图标、事件 ID、第二幕剧情顺延、购买和离开后的状态；双方一起读档。当前日志目录仍只有 0.6.92 首战报错批次。

## 本轮文件

生产源代码和 skill 均未修改。正式记录只有本文件；复查脚本、复制的夹具、最小运行时反编译和日志集中在已忽略的本地档案中。

```text
doc/tasks/astral-relic-store-multiplayer-sync/
└─ review.md                         # 本次复查结论和证据边界。
_build_out/test-artifacts/astral-relic-store-multiplayer-sync/review/
├─ baseline-store.txt                # 复跑原商店专项。
├─ baseline-encoding.txt             # 复跑原编码专项。
├─ regressions/                      # 复制的隔离夹具及 ReviewChecks.cs。
├─ regressions-build.txt             # 夹具编译结果。
├─ regressions.txt、regressions-godot.log
├─ *.cs                             # 当前运行时的窄范围反编译资料。
└─ generated-platform*/              # 测试生成的 8 个资源及哈希索引。
```

[新增复现日志](../../../_build_out/test-artifacts/astral-relic-store-multiplayer-sync/review/regressions.txt)；[商店专项日志](../../../_build_out/test-artifacts/astral-relic-store-multiplayer-sync/review/baseline-store.txt)；[编码专项日志](../../../_build_out/test-artifacts/astral-relic-store-multiplayer-sync/review/baseline-encoding.txt)；[复现夹具](../../../_build_out/test-artifacts/astral-relic-store-multiplayer-sync/review/regressions/ReviewChecks.cs)。
