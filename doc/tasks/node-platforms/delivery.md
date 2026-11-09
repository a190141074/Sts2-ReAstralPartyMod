# 建筑筹码与节点—地块：交付记录

后续修复：打开地图严重卡顿已在 0.6.98 修复并安装，见 [性能修复记录](performance-fix.md)。以下保留 0.6.97 原始实现的交付证据。

## 0.6.100 地块尺寸与提示位置调整

- 地块图片的宽、高均缩小到原显示尺寸的 50%；以节点左边缘计算位移，保持收起时露出一半、悬停时完整展开。联合悬停范围直接使用缩小后的图片矩形。
- 地块 tip 默认使用 `HoverTipAlignment.Right`，避开左侧地块；保留原节点提示及原生屏幕边缘纠正。不改动建造、奖励、存档和联机状态。
- 本轮受影响文件：`ReAstralPartyCardCode/Screens/MapPlatforms/NodePlatformVisual.cs`（尺寸、位移和提示方向）、`ReAstralPartyMod.json`（版本）、本说明。局部结构为 `Screens/MapPlatforms/NodePlatformVisual.cs` 与 `doc/tasks/node-platforms/delivery.md`；临时验证日志和安装记录仍在已忽略的 `_build_out/test-artifacts/node-platforms/`。
- 先完成仅尺寸的 0.6.99 构建，收到提示位置补充后再次构建为 0.6.100；只安装最终版。业务与 loader 编译零警告、零错误，PCK 19 项资源校验及 bundle 校验通过，`git diff --check` 通过。沿用本地夹具的 21 项显示／生命周期回归通过，空节点仍不运行逐帧处理；没有新增正式测试文件。
- 完整 9 文件 bundle 已备份、安装并逐项比对 SHA256。游戏目录版本为 0.6.100，目标游戏 v0.107.1；0.111.0 变体保持原内容。记录：`_build_out/test-artifacts/node-platforms/visual-installation-0.6.100.json`；构建日志 `build-visual-scale-tip-0.6.100.log`；隔离回归日志 `visual-scale-tip-check-0.6.100.log`。
- 以上为源码、编译、隔离引擎及安装证据；本轮没有启动真实游戏确认缩放后的视觉比例、右侧提示布局或双人实机行为。

版本：0.6.97。目标游戏：本机 release_info.json 的 v0.107.1。实现保留四组 token_build_* / platform_build_* ID 和 fragrant_peacht 拼写。

## 已实现

- 四种先古建筑筹码，炫彩底图、整数数量、指定发放合并、成功建造扣一枚及归零移除。EventRelicPool 注册加原生生成开关关闭，未加入 TokenRelicRegistry，因此不进入普通筹码、先古筹码奖励或选择入口。
- 独立 MapPlatforms 模块负责定义、注册、地址、RitsuLib RunSavedData、建造规则及效果。筹码消失不影响地块，全队共享地块。
- 建造通过 ManagedNetAction 的原版动作队列排序；执行重新核对玩家持有实例、数量、局身份、地图作用域、地图代数、原位置、层数、占用、转场和退出状态。地块、节点类型和筹码数量在同一同步提交中修改，之后才通知显示。
- 招财树改商店，前后各五层含本层，每树每玩家六金币；杨桃改休息处，实际休息后增加六上限；蜜桃先回复十生命再按非永恒优先移除随机诅咒；疾行菇开放下一横排并累计下一战敏捷和固定格挡。
- 杨桃对照原版 StoneHumidifier 使用 AfterRestSiteHeal 和 CreatureCmd.GainMaxHp。原生命令也会回复增加的上限量；保持原版语义。继续按确认计划排除 mimicked 休息；锻造不会调用此 Hook。添加休息选项收益提示，并允许同一地点再次实际休息时再次触发。
- 地图长按 350 ms、拖动、合法目标标记、仅发起者确认、等待执行结果、取消及关闭清理。等待超过 15 秒只解除本地输入等待，不重发、不将超时解释为建造失败。
- RitsuLib ReadyChild 附加地块显示，实际图标尺寸、后方图层、默认左移半宽、悬停左移整宽、0.18 秒 Cubic Out、联合悬停范围。地块提示采用独立临时 owner，不移除原节点历史提示；未实现截图辅助线。
- 只刷新受影响节点类型和通行状态，不清空投票或重建地图。疾行菇开放的路径不消耗速行轮滑次数。筹码商店顺延候选排除已有地块节点，保留任务和集成战略秘境／临时地图检测。

## 数据与扩展接口

`BuildingTokenService.GrantAsync<T>(player, amount)` 是未来指定来源发放入口，例如 `GrantAsync<TokenBuildFortuneTree>(player, 2)`。调用方必须处于各端一致执行的命令链；不能只在主机本地调用。本次没有接入奖励来源。

扩展地块继承 `NodePlatformDefinition`，在初始化时调用 `NodePlatformRegistry.Register`。定义提供稳定 ID、可选节点类型、范围判定、进入／休息效果和真实提示；拖拽和网络动作通过筹码的 PlatformId 查注册表，无需按新地块另写分支。

RunSavedData 槽名 `node_platforms`，schema 1。地址由主地图布局（坐标及连线的稳定摘要）、幕索引、列和行组成。具体 CLR 地图类型不进入摘要，因为原版读档使用 SavedActMap。布局查询不推进玩法 RNG；临时地图使用现有兼容检测排除。建造请求还带局身份与地图代数，拒绝旧局／转场请求。

进入节点使用地址和访问序号记录；休息保存每玩家每节点的实际触发次数；疾行菇保存待发层数、已开战记录和首个自身回合待发格挡。格挡在原版首回合清空格挡之后发放，使用 Unpowered 防止额外吃敏捷。蜜桃的确定性选择包含种子、玩家、地块地址和进入序号。

数据随 RitsuLib 的原版存档／加载／重连扩展链保存；地图重建后只补回节点类型和显示，不补发奖励。遵循游戏原有存档时点，本次不额外写入任意战斗中快照。旧存档无数据时使用空状态。

## 验证证据

| 层级 | 实际结果 |
| --- | --- |
| 纯逻辑 | `dotnet run --project doc/tests/NodePlatformChecks/NodePlatformChecks.csproj`：27 项通过。范围 0/±5/±6、跨幕／作用域、层数边界、占用争抢、重复请求、多树叠加、诅咒优先级、JSON 往返和旧档空值。 |
| 隔离引擎 | `tools/CheckNodePlatforms.ps1`：最终产物 88 项通过，零编译警告／错误。使用真实原版及 RitsuLib DLL、导出 PCK 与两名玩家模型；验证三语真实提示、八张资源、合法整数原生遗物存档、数量合并／归零、真实建造结算器、SavedActMap 恢复、金币／休息／移除诅咒／敏捷／固定格挡命令，以及 RitsuLib 数据槽导出导入。 |
| 构建 | 0.6.95 首次隔离编译有一处可空警告，已修正；0.6.96、0.6.97 正常构建与导出均零警告／错误。每次主项目构建前主动递增 PATCH。 |
| 导出 | 最终 PCK 通过 19 项必要资源校验，包含八张本次建筑／地块图片。三语 JSON／UTF-8 校验及技能镜像检查通过。 |
| Bundle | `BuildModBundle.ps1 -ValidateOnly` 通过。原默认 beta dist 路径已不存在，改用实际已安装且与旧索引哈希一致的 0.111.0 变体作比较来源，未修改 beta 内容。 |
| 安装 | 全部九项 bundle 文件同步至游戏 mods，已备份覆盖前文件；根索引、loader、manifest、两套 DLL/PCK 和 compat-target 全部逐项核对 SHA256。详见 installation.json。 |
| 实机／联机 | 隔离测试直接调用结算器，没有模拟网络传输，也没有真实鼠标拖拽；不作为双人 checksum 或实际地图视觉验收。启动探测单独记录于 runtime-status.md。 |

日志目录：`_build_out/test-artifacts/node-platforms/`。最终构建日志 `build-0.6.97.log`；引擎日志 `engine-check-0.6.97.log` 和 `latest/node-platform-godot-checks.log`；bundle 验证日志 `bundle-validation.log`。

## 尚未验证的最小实机场景

1. 两个真实客户端：客户端建造，双方同时争抢一个节点，重复确认／取消／关闭地图／拖动时转场；核对数量、节点类型和地块，并逐端比较 checksum。
2. 双人分别选休息与锻造；确认只休息者增加上限，原版加湿器与杨桃同时持有时各自结算。
3. 双人进入蜜桃：无诅咒、混合诅咒、全部永恒；比对被移除的具体牌及牌组最终顺序。
4. 疾行菇放战斗节点：该场立即生效；放事件节点后延迟到下一战；多次经过累计、首回合格挡保留以及与速行轮滑共存。
5. 已建造后按原版存档边界退出／载入；客户端断线重连；换幕后相同坐标；外部临时地图及返回主地图。核对不补发已结算奖励。
6. 快速悬停、移向展开地块、缩放、地图重复打开；实际原提示、投票、垃圾机器人任务标记、筹码商店顺延和集成战略剧情共存。

这些场景需要真实游戏会话及第二端配合；当前未提供双人日志。没有据此宣称联机或视觉行为已全部验收。

全部受影响文件与局部文件树见 `affected-files.md`；备份位置、安装版本和每项哈希见 `installation.json`。本次未执行 Git 提交。
