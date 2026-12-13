# 专项流程

## 兼容与恢复

### 跨 Mod

先读用户提供的实际入口和完整 helper，用 `-LiteralPath` 打开含方括号的路径。列出双方目标方法、注册点、Prefix/Postfix、优先级、短路返回、排除条件和共享状态改写，确定实际执行顺序。证据已足够时停止扩大检索。

事件池涉及 `RoomSet.EnsureNextEventIsValid` 时，核对当前槽位、前缀已经选定的事件、原元素交换或顺延、访问计数、临时地图排除、权威生成和读档恢复。对照 `AstralRelicStoreEventPoolPatch`、`AstralRelicStoreMapSync` 和 [筹码商店两次复盘](../../sts2-ritsulib-modding/references/cases-compat.md)。不要覆盖已短路选定的事件。可选外部模型延迟解析，先查 `Compat/Core/` 的现有入口。

### 跨版本与工作树

- 当前工作树是落点。用户指定正式版、beta 或其他仓库时实际检查两边文件、版本、时间戳及可查的 Git 历史和状态。较新的文件值得核对，适用性由目标 DLL 与调用链决定。逐文件适配已证实必需的差异，保留当前项目独有实现。
- 检查已提交、暂存、未暂存、未跟踪及未合并状态。未提交内容可能无法从 Git 恢复。对覆盖、删除、冲突解决、合并、批量移植或相关暂存先说明文件、影响和可恢复性并取得授权。完成后按获准范围审查 diff。
- 版本差异限于已证实的分支。对照 `ReAstralPartyMod.csproj` 实际编译常量和 [多版本案例](../../sts2-ritsulib-modding/references/cases-network.md) 的选择上下文、宝箱轮次和局末解绑。多版本输出按 [交付流程](delivery.md#构建和导出) 隔离。

### 历史恢复

涉及 reset、revert、cherry-pick 或批量恢复，先记录状态、可恢复的独立备份和目标范围。用户要求“先备份、通知、再回退”时，完成已授权备份后报告备份位置、状态和确切范围，停下等待确认。未指定的后续正式版修复保留。执行后先验证 HEAD 和工作树，再继续其他工作。

## 商店与主菜单

- 普通商店看 `MerchantNaturalRelicAvailabilityPatch.cs` 中的 `MerchantInventory.CreateForNormalMerchant(Player)` 和 `NMerchantInventory.Initialize`。禁止集合按来源过滤，核对真实 ID、持久化和快照传递。用合法 entry 替换禁用库存，保持槽位数。核对 `NFakeMerchantInventory` 的提前返回。
- 若目标分支包含额外三个月球商品位，核实 `EnableMoonPropShopSlots` 及其注册点存在，再分别验证自然库存过滤、追加顺序与独立开关。旧指南里的槽位不能用来推断本次检出仍有该功能。
- 主菜单先查 `AstralContentModeMainMenuButtonPatch` 的注册与真实节点，区分 `RitsuLibMainMenuModSettings`、本 Mod 的 `AstralContentModeMainMenuButton` 和局内 TopBar。按实际需求核对位置、遮挡、点击、`NModalContainer` 打开与关闭、Esc、返回键。只保留主菜单时检查局内注册残留。

## 跨玩家牌组与临时牌

- 跨玩家转移对照 `Utils/IrrefusableCardHelper.cs`。每次出牌独立形成待处理批次，战斗中不直接改运行牌组。保存稳定标识和必要快照，战后按确定顺序 `LoadCard`、加入、移除及补偿，全部成功才标完成。运行牌组的克隆先核对实际 `RunState.CloneCard`，避免使用仅适用于战斗牌的 `CreateClone()`。
- 常规入牌参照 `Utils/EventDeckCardHelper.cs`，检查 owner 和现有注册，未登记时走 `RunState.AddCard(card, owner)`，不预写 `Owner`。核对同链所有入口。
- 修改自动播放、牌堆归属、奖励或 VFX 前先查当前 `CardCmd.AutoPlay`、`OnPlayWrapper` 与战斗结束顺序。复用视觉前核对继承带来的玩法、锻造、变量和 hover，语义不合时用独立模型。临时牌、演出或右键流程检查命令、牌面、悬浮、迁移、清理及失败回退。

## 决赛大赛场

从 `Distortion/FinalArenaSeriesHelper`、`FinalArenaDistortionComponentSync` 及 [准备房间指定规则](lobby.md#卡牌交互与星辉) 追踪。复用确定性选择、逐玩家资格和完成状态、真实 ID 与恢复逻辑，禁止猜最低数量或用全局布尔值替代。固定替换牌组、奖励栏人格和跨战计数沿用单一权威来源，验证重复进入和读档不会二次结算。
