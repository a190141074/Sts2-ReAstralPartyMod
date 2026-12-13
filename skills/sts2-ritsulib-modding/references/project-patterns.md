# Project Patterns

## STS2_WineFox-main 的可复用模式

从 [资料索引](source-map.md#本机资料与教程) 定位 WineFox，用它对照新项目的组织方式。

### 入口模式

入口在 `Main.cs`，关键初始化顺序是：

1. `RitsuLibFramework.CreateLogger(...)`
2. `RitsuLibFramework.EnsureGodotScriptsRegistered(assembly, Logger)`
3. 必要的 runtime patcher / 生命周期订阅
4. `ModTypeDiscoveryHub.RegisterModAssembly(Const.ModId, assembly)`
5. 额外内容注册与默认表初始化

结论：

- RitsuLib 项目入口不要只保留 Harmony。
- AutoRegistration 依赖显式的 `RegisterModAssembly(...)`。

### 目录分层

WineFox 采用按内容域拆分的目录结构，典型目录包括：

- `Cards`
- `Character`
- `Commands`
- `Content`
- `Enchantments`
- `Events`
- `Hooks`
- `Patches`
- `Powers`
- `Relics`
- `Potions`

适合内容量大的角色或整包 mod。它的优点是：

- 注册入口与内容实现分离
- 关键词、角色资产、命令、Power、Relic 各自有独立落点
- Token / Craft / Starter 这类子域可以继续按目录细分

### 卡牌模式

- 大量卡牌直接使用 `[RegisterCard(typeof(WineFoxCardPool))]`
- Token / Crafting 卡会切到专门 pool
- 说明 RitsuLib 很适合“按 pool + 特性”组织内容，而不是靠手写总表

### 内容组织模式

- `Content` 目录用于放自动注册关键词、角色资产描述符、共享注册逻辑
- `Commands` 目录承载复杂玩法指令与战斗内流程
- `Patches` 只保留 RitsuLib 没直接覆盖的行为

这个模式适合：

- 自定义角色
- 玩法系统较重
- 有多类内容共同协作

## ReAstralParty

从当前检出的 `ReAstralPartyMod.csproj`、`ReAstralPartyMod.json`、`ReAstralPartyMod.Loader/` 和 `Scripts/MainFile.cs` 追踪。依赖包含 `sts2.dll`、`0Harmony.dll` 和 RitsuLib，分包组件按实际项目引用检查。

`MainFile.Init` 的关键相对顺序如下。修改前再核对目标版本的完整方法和下游注册器。

1. `[ModInitializer(nameof(Init))]` 与重复初始化保护，随后 `RitsuLibFramework.EnsureGodotScriptsRegistered`。
2. `ReAstralPartyModSettingsManager.Register()` 和系列、商店、地图等早期入口。此时本地化可能尚未就绪。
3. `AstralKeywords.RegisterAll()`、`AstralCardTags.RegisterAll()` 和起始包注册。模型实例化会读取已生成的关键词。
4. `SavedPropertyGovernance.LogGovernanceSummary`、`SavedPropertyCacheBootstrap.Register`，然后 `ModTypeDiscoveryHub.RegisterModAssembly`。注册回调和最终字段表冻结有不同的验证时机。
5. 内容注册表、图鉴和其他业务入口，包括 `PersonSkillActivationAction.Register()`。补丁由 `GameplayPatchRegistry.RegisterAndApply()` 编排，必要时继续追到实际安装点。对照末尾 `LogLoadedArtifacts` 的加载记录。

内容代码、资源、联机和补丁的落点见 [当前工作树](source-map.md#当前工作树)。扩展已有仓库时沿用其领域划分。接口签名和版本差异回到当前 DLL、XML 与对应 RitsuLib 源码核实。
