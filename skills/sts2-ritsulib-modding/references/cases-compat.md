# 经验账本 · 前置能力、跨模组与跨仓库兼容

[返回必读规则与专题索引](experience-ledger.md)。文中的版本、路径、验证结果和处理步骤均为当时记录。先读命中条目的自检项，执行前用当前检出与依赖复核。

## ReAstralParty 手电筒：2026-10-01 漏查 RitsuLib 额外角标教程

- 修改位置：`TokenPurpleFlashlightStronglight`、`TokenGoldFlashlightFlashburst` 及已删除的 `FlashlightDamageBadgePatch`。原错误：只核对原生 `NRelicInventoryHolder` 的单计数槽与仓库例子，没有按已有 source-map 先读 RitsuLib doc，便复制原生数字节点并新增 Harmony patch；违反了现有前置功能优先的规则。
- 依据：`RitsuLib-doc\RitsuLib\02 - 玩法基底\07 - 额外角标\README.md` 已有遗物角标示例；当前项目引用的 `STS2-RitsuLib.Runtime.dll` / `.xml` 确认存在 `IRelicExtraIconAmountLabelSpecsProvider`、`ExtraIconAmountLabelSpec.Plain` 和 `TopRight`，RitsuLib 自行处理刷新与退出清理。仅搜索较小的 `STS2-RitsuLib.xml` 不能证明功能缺失。
- 修正：两件手电筒直接实现 provider，右上角实时显示当前增伤；删除原 UI patch、注册项和 `.uid`。永恒星光增加时通过两件遗物的 `DisplayAmountChanged` 通知刷新，canonical/无 Owner 查询返回零，不另存派生值。
- 机制核对：最终用户确认紫手电每 4 张、金手电每 3 张不低于 1 费的攻击牌触发；主计数分别循环 0–3、0–2。显示样式一致不能推导触发阈值一致，按每件最终确认的文案核对代码、三语与生成说明；增伤继续按当前永恒星光 / 14、/ 10 向下取整。
- 下次修改前自检：先读角标教程，再核对当前实际引用的 Runtime 接口和仓库同类实现；确认主计数与派生角标各自语义、canonical 安全、跨模型刷新来源和生命周期。不因原生限制或仓库无例子而跳过 RitsuLib 现成功能。
- 验证边界：provider 与动态增伤的针对性程序集检查、计数修正检查及 0.6.34 构建导出已通过；角标实机布局、真实星光应用和双人 checksum 尚未验证，不能把这些检查写成联机实测通过。

## ReAstralParty 兼容适配：2026-11-19 将 beta 参考误做成整仓移植并覆盖未提交演进

- 原错误：用户明确指定 `re-astral-party-mod - beta` 作为适配参考，且该项目相关文件更新时间晚于主仓库；却把参考代码当成整仓移植来源，扩大改动并覆盖主仓库已有演进。主仓库当时有未提交改动，Git 中没有可用于还原的提交；不能声称这些内容可从 Git 找回。
- 正确边界：主仓库当前工作树是修改落点；用户指定的 beta 是有效参考，必须核对对应文件的更新时间、版本及工作区/提交状态，再逐文件比较接口和行为。把适用的窄改动适配到主仓库当前结构，保留主仓库独有代码；文件较新说明应认真调查，不代表整段照搬。
- 下次修改前自检：1) 读取两边相关文件及调用链，记录更新时间和可查到的版本/提交依据；2) 确认目标文件的暂存、未暂存、未跟踪和未合并内容，记住未提交内容没有 Git 历史保障；3) 写清每个必要差异及其在当前主仓库的对应位置，只实施获准范围内的适配；4) 涉及覆盖、删除、合并、冲突解决或暂存时，先列出具体影响并征求用户同意；5) 检查最终 diff 与获准范围一致，构建成功不替代代码范围核验或双人实机证据。
- 本次补记只更新工作规则，不表示已恢复被覆盖的未提交代码，也不表示此前兼容改动已通过范围审查或联机实机验证。

## ReAstralParty 筹码商店与集成战略事件冲突：2026-10-25 兼容源码未按执行顺序复刻

- 修改位置：`AstralRelicStoreFirstEventModifier`、`AstralRelicStoreEventPoolPatch`、地图节点和事件池 helper。原错误：用户已给出 IntegratedStrategyEvents 源码，我仍先按旧的“替换抽到的事件”思路扩展实现，再拼出一套地图选择、事件池、图标和安装链；没有在编码前梳理对方对 `RoomSet.EnsureNextEventIsValid` 的低优先级 Prefix、短路返回、`eventsVisited % events.Count` 当前槽位及 `SwapToOrCreateAtIndex` 的实际关系。由此造成重复探索、覆盖对方已选事件的风险，并在中途才发现 `RoomSet` 命名空间和安装调用链错误。
- 依据：用户提供的 `IntegratedStrategyMapGenerationPatch.cs` 中 `IntegratedStrategyFirstEventPatch.Prefix` 在指定事件节点改写当前事件槽并返回 `false`；`IntegratedStrategySecretMapNodeController.cs` 的秘境 Prefix 也会短路同一目标，并明确把树洞事件优先、二层开场分支顺延到首个非秘境节点。其事件回放 helper 使用 `SwapToOrCreateAtIndex` 保留/交换事件池成员。当前仓库的 `AstralRelicStoreEventPoolPatch` 是同一 `EnsureNextEventIsValid` 的 Postfix，简单替换当前项会在前置 Prefix 已选择事件后再次覆盖该项。线程记录还显示曾将 `RoomSet` 放入错误命名空间、遗漏 Modifier 安装调用点，并在前一轮构建失败后没有立即读取完整诊断；本轮针对当前工作树的构建通过，但不构成联机行为证明。
- 修正：将跨 Mod 兼容分析固定为“先读取被点名实现的入口和 helper，画出同一 Hook 的执行顺序与状态变化，再选我方最窄挂点”；事件池实现必须明确当前槽位如何处理、冲突节点如何顺延、临时地图如何排除、状态在哪一端生成并如何保存/恢复。只在当前 runtime/API 证据确有缺口时查反编译，不以扩大搜索代替对现成代码的理解。
- 下次修改前自检：1) 打开用户指定源码的实际 LiteralPath，确认没有因 PowerShell `[]` 通配符读错或漏读文件；2) 列出同一方法上的全部前缀/后缀、优先级和 `return false` 路径；3) 对照被调用的完整 helper，确认事件池索引、交换/插入语义和回放行为；4) 搜索本仓库所有注册点、安装点、读档点与旧替换入口；5) 写出最小调用链后才编辑；6) 构建失败后先取完整首错再修，不继续盲目扩查。
- 验证边界：本轮 `dotnet build ReAstralPartyMod.csproj --no-restore` 通过，0 警告、0 错误，并导出到 `_build_out`；`git diff --check` 通过。主客机一致性、树洞/第二层开场冲突、图标实际显示和读档行为仍需双人实机验证，不能标为已解决。

## ReAstralParty 筹码商店兼容任务与交付失败：2026-10-25

- 修改位置：筹码商店地图节点、`IntegratedStrategyEvents` 兼容入口、loader bundle、游戏 mods 安装目录，以及 `AstralContentModeMainMenuButtonPatch`。本轮失败不是单一图标问题：用户已给出清楚的实现计划和对方 Mod 源码，但实现长时间没有完成；过程中偏离已提供源码去做不必要的拆包/探索；构建产物复制到游戏目录时漏同步根目录 `re-astral-party-variants.manifest`，使 loader 因 DLL/PCK 哈希不匹配拒绝业务变体；之后还把 RitsuLib 主菜单按钮误当成星引擎自己的按钮。不能用最后修好清单或发现程序集能加载，掩盖前面没有交付玩法和 UI 验收的事实。
- 需求硬边界：每幕（Act）随机一个地图事件节点显示筹码商店并进入后打开筹码商店；同幕可有第二层收割/开场剧情和商店，除非随机重合，否则第二层应有两个节点。集成战略的第二层开局剧情保留，商店顺延到后续普通事件节点。只借鉴对方的地图节点选择/事件池处理，不要继承其正确选项后跳转到新小地图的流程；那是本需求明确不需要的行为。关闭设置时不标记节点、不换事件、不换图标。联机优先，不能让第二层收割剧情和筹码商店互相覆盖。
- 原实现错误与依据：此前经验项已经记录同一 `EnsureNextEventIsValid` Hook 上 IntegratedStrategy 的低优先级 Prefix、短路返回、`eventsVisited % events.Count` 当前槽位以及 `SwapToOrCreateAtIndex`；这次进一步确认应先按用户给的实际入口/helper顺序画调用链，不需要为理解已提供源码而扩大到整套游戏反编译。安装目录根清单是 loader 选择 DLL/PCK 的哈希索引，必须与实际变体配套。最新本机 `godot.log` 显示修正后的 loader 选择 `lib/0.107.1` 并校验两项哈希，业务程序集初始化、AutoRegister 503 项成功、gameplay patch 79 项 applied；这只能证明当前安装能加载和注册。用户截图及反馈表明 RitsuLib 的按钮在画面中，星引擎自己的按钮仍未得到可见证明；百科页面也没有实机核验。日志里的补丁应用和内容注册不能代替节点截图、百科浏览，更不能证明筹码商店流程或双人同步。
- 正确工作顺序：1) 从两份指定 skill、source-map、用户提供的 IntegratedStrategy 源码和仓库同类地图/事件流程开始；先写出 Hook 次序、短路路径、池槽位变更和地图跳转边界。只有当前运行时签名/API 确实缺证时才查最小范围原生资料，不能先做无关拆包。2) 按已确认的需求直接实现，不重新设计成额外小地图/剧情分支；搜索所有注册、安装、事件替换、图标更新、持久化和客户端路径。3) 修改后构建；若通过 bundle 流程，先修复或绕过 `BuildModBundle.ps1 -ValidateOnly` 中 `$rootManifest` 仅在非 ValidateOnly 分支赋值却被后续校验读取的问题，不能把失败的 ValidateOnly 当作通过。完整复制 loader、源 manifest、选中变体和根变体清单；逐一比对游戏目录哈希。4) 全新启动后确认加载路径、选中变体、业务 initializer、内容注册数和 patch 结果。5) 分开验收星引擎自己的按钮（按 `AstralContentModeMainMenuButton` 节点及 `res://ReAstralPartyMod/images/ui/global_switching_settings.png` 确认，不能把 `RitsuLibMainMenuModSettings` 下的按钮算作本 Mod）、百科实际可见内容、地图节点/入店结果以及双人一致性。没有实际截图、百科页面和双人日志就明确列为未验收。
- 下次修改前自检：1) 先复述本轮用户确认的边界，特别是“剧情保留、商店顺延、不可跳入新小地图”；2) 优先完整读取用户给出的入口和 helper，限制调查范围；3) 检查工作区 diff 与安装 bundle，确认所有生成索引和哈希成套更新；4) 确认自己创建的 UI 节点/图标资源，不根据相邻位置或视觉相似归属；5) 准备具体验收步骤并持续执行，不以计划、长时间探索、构建通过或补充说明代替交付；6) 只有新证据支持时才报告修复，分别标记 source、build/export、runtime log、实机/联机层。
- 验证边界：当前证据仅确认安装变体哈希通过、业务 Mod 初始化、503 项注册和 gameplay patch 应用。筹码商店路线、开局剧情顺延、商店 icon、星引擎主菜单按钮、百科内容可见、双人坐标/event ID/checksum 均没有本轮运行证据；不得声称这些已经修复。
