# 运行时证据

## 隔离引擎

最终 0.6.97 产物：`engine-check-0.6.97.log` 报告 `NODE_PLATFORM_GODOT_PASS checks=88`，测试工程零警告／错误。实际使用原版类型、命令、PCK 和 RitsuLib 数据槽，但未建立两台机器或两个网络客户端的连接。

建造检查直接调用真实 Execute 结算器，未模拟传输或主机队列。两名玩家属于同一个隔离 RunState。不得将这 88 项称为双人联机实测。

## 安装后的真实游戏启动

2026-11-09 使用游戏自身 SlayTheSpire2.exe 进行无窗口启动探测，并指定自动退出；未进入局内，也未加载玩家跑局。

日志：`_build_out/test-artifacts/node-platforms/game-startup-final-0.6.97.log`。

- 第 18824 行：loader 检测 Host=v0.107.1，选择本地 mods 下 lib/0.107.1；DLL SHA256 为 `5553fda50dbf81b135ad0fe3d71f2bef169b805ec80cd01e9558397e70f15d95`，PCK SHA256 为 `c1d76efc0be518ef0f937e8c1b83a3db1b21b3e6a4924fe10ef037baeb6cc1f0`，与 installation.json 一致。
- 第 19411–19419 行：gameplay patches 为 89 applied / 1 ignored / 0 failed，全部必需补丁已应用，本模组 initializer 完成；忽略的是既有可选 levitation 目标。
- 第 19474–19475 行：NodePlatformCombatHooks、NodePlatformRunHooks 注册成功。
- 第 19737–19740 行：四种 TokenBuild 遗物按指定稳定 ID 注册进 EventRelicPool。
- 第 19972 行：本模组 AutoRegister 为 512 succeeded / 0 failed。
- 第 20602 行：deferred gameplay patches 为 8 applied / 0 failed。

本次游戏日志也存在其他 Workshop JSON 被当作 manifest 扫描而缺失 id 的错误、其他资源 UID 警告及既有 SavedProperty 治理警告；无窗口退出时还记录 Dummy renderer／资源释放警告。因此不宣称整个模组组合启动日志无错误。本轮没有改动这些外部模组。第一次 600 帧限时探测在 Workshop 扫描结束前就自动退出，没有作为加载成功证据。最终探测进程已自动退出。

## 未验证

真实地图拖拽、确认、视觉层级与动画、提示布局、飞行共存、外部剧情和任务显示；以及客户端发起、主机争抢排序、随机移除逐端结果、断线重连、完整读档、双人 checksum。复现场景见 delivery.md。
