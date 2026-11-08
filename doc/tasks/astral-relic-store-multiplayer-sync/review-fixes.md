# 0.6.94 复查问题修复

交付日期：2026-11-09。修复 [0.6.93 复查](review.md) 确认的局前手动字段排序误锁定和 Replay 商店等待两处回归。当前游戏为 v0.107.1；本次修复编入 0.107.1 变体，0.111.0 的三个既有文件逐字节保持原样。

## 行为与边界

RitsuLib 的“立即排序”会调整联机编号。主客机的同一个编号必须对应同一个字段；某一端本地检查成功，不代表两端的编号表已经一致。

新增补丁只协调前置的 `RebuildDeterministicNetIdTableForSettings`：调用前确认没有局、大厅、活动连接，且原冻结表有效、没有已有失败；前置成功后再次检查局前条件，只接受原字段集合的 Ordinal 顺序及对应逆表、原位宽，然后更新冻结快照并记录前后指纹。该过程不会再次重编号。初始化前调用不提前冻结；重复排序保持幂等。局中、字段增删、任意重排、坏逆表、错误位宽和已有失败均不能借此绕过编码保护。没有改动前置设置或发布包。

Replay 在商店设置同步和 Session 注册之前返回，只刷新读取既有状态的地图图标。回放不创建商店会话、不生成或顺延节点、不写商店保存状态、不发送握手。原 Host/Client 确认链和 Singleplayer 选点路径保留。

## 受影响文件

```text
Scripts/
├─ SavedPropertyCacheBootstrap.cs                  # 局前排序许可及冻结快照更新，保留失败锁定。
└─ SavedPropertyNetIdTable.cs                      # 验证手动排序结果，复用前置类型定位。
ReAstralPartyCardCode/
├─ Patches/
│  ├─ SavedPropertyManualSortCompatibilityPatch.cs  # 前置显式排序的 Prefix/Postfix。
│  ├─ SavedPropertyManualSortCompatibilityPatch.cs.uid # Godot 生成的脚本关联。
│  └─ GameplayPatchRegistry.cs                     # 注册必要兼容补丁。
└─ Online/AstralRelicStoreMapSync.cs                # Replay 在同步入口提前返回。
ReAstralPartyMod.json                              # PATCH 从 0.6.93 增至 0.6.94。
skills/sts2-ritsulib-modding/references/
└─ experience-ledger.md                            # 记录冻结规则的局前例外及回放自检。
doc/tasks/astral-relic-store-multiplayer-sync/
├─ review.md                                      # 保留旧复现并链接后续处理。
└─ review-fixes.md                                 # 本次交付和证据边界。
```

新增生产补丁为 30 行，职责仅为入口适配；状态及表验证分别保留在原有内聚类型中。本次未改人格发牌、冷却、存档字段、事件池玩法或玩家文案。经验账本已同步到安装技能副本，镜像检查通过。

临时测试、夹具源码、脚本、编译产物、日志和安装记录集中在 `_build_out/test-artifacts/astral-relic-store-multiplayer-sync/review-fixes/`，均被忽略。主项目实际 787 个 Compile 项中包含新增生产补丁，归档源码为 0 项。工作区原有/其他任务的未跟踪图片未纳入本次修改或清理。

## 验证

| 层级 | 实际结果 |
| --- | --- |
| 静态与结构 | `git diff --check`、技能镜像、Compile 项及 ignore 检查通过；必需补丁在隔离运行时真实注册。 |
| 编译与导出 | 一次主项目 `dotnet build ReAstralPartyMod.csproj`，0 警告、0 错误；导出检查确认 11 项必需 Godot 资源。 |
| 原商店协议 | 42 项通过。 |
| 商店与新增边界 | 两个独立 Godot 进程各 519 个断言通过；每次包含原商店的 68 项检查。 |
| 手动排序一致性 | 两种不同初始顺序都得到同一份 407 字段、9 位的完整编号表及指纹；排序后每个字段使用实际原生编码往返。407 是该隔离夹具的字段数，不是所有模组组合的固定预期。 |
| 排序保护 | 初始化前、重复排序、局/大厅/连接拒绝、旧损坏不能洗白、排序后新增字段/重排/坏逆表/位宽错误均覆盖；损坏表在读写任何位前被拒绝。 |
| Replay | 商店开/关、保存状态空/非空的四种组合，覆盖 MapReady、BeforeRoom 和真实 patched ExitCurrentRooms；节点、消费记录、设置及 Niche RNG 不变，监测确认未进入设置同步或会话注册。 |
| 原编码回归 | 10 个独立进程、5336 个断言通过；三种注册顺序最终表一致，原失败保护保留。 |
| 安装 | 9 文件完整备份安装，逐文件 SHA256、根索引中四项 DLL/PCK 哈希和 manifest 0.6.94 一致。测试引用、构建暂存、安装的业务 DLL 相同。 |
| 实机 | 未启动完整回放 UI，也未进行本次版本的真实双人 ENet/checksum 验收。 |

新增夹具首次编译的扩展方法命名空间遗漏已修正，最终为 0 警告、0 错误。原编码检查首次执行已通过全部断言，但脚本收尾仍按旧 TEMP 路径清理，触发路径保护；已改为保留任务档案并完整复跑。故障注入产生的预期编码 ERROR 只用于证明拒绝路径，不算正常游戏日志。

两份手动排序测试的最终指纹：`AA44C917E989368B7861C359D8F9BBCB73946E160B96CB6D40AFA3F394C3F19C`。

## 安装与待实测

安装目录：`D:\Steam\steamapps\common\Slay the Spire 2\mods\ReAstralPartyMod`。

备份目录：`B:\Documents\re-astral-party-mod\_build_out\install-backups\20261109-000402-review-fixes\ReAstralPartyMod`。检测到游戏占用 DLL 后等待用户退出，再成套安装，没有终止游戏进程。

0.107.1 业务 DLL SHA256：`F39B997AE0677695B0C7D64F8F6F67471BFEFEA5C397BA262796144B814AC617`。

最小实测：双方以相同 Mod 组合与排序设置重新启动；局前执行立即排序后创建/加入大厅，对比最终 `net_table_fingerprint`，进入首战核对技能、状态和 checksum，再完成筹码商店入店/离店与双方读档。回放分别验证商店开/关时的地图生成及房间切换。当前 v0.107.1 原生拒绝 Running 局中途加入，隔离恢复检查不能表述为真实重连已通过。

本轮证据：[主构建日志](../../../_build_out/test-artifacts/astral-relic-store-multiplayer-sync/review-fixes/build-0.6.94.txt)、[正序边界日志](../../../_build_out/test-artifacts/astral-relic-store-multiplayer-sync/review-fixes/forward.txt)、[逆序边界日志](../../../_build_out/test-artifacts/astral-relic-store-multiplayer-sync/review-fixes/reverse.txt)、[编号表比较](../../../_build_out/test-artifacts/astral-relic-store-multiplayer-sync/review-fixes/manual-sort-comparison.json)、[协议检查](../../../_build_out/test-artifacts/astral-relic-store-multiplayer-sync/review-fixes/protocol.txt)、[编码回归复跑](../../../_build_out/test-artifacts/astral-relic-store-multiplayer-sync/review-fixes/encoding-final.txt)、[安装哈希记录](../../../_build_out/test-artifacts/astral-relic-store-multiplayer-sync/review-fixes/installation.json)。
