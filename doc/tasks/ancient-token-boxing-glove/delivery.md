# 先古筹码：真·拳击手套交付记录

本页保留 **0.6.87** 的历史实现与交付证据；当前瞄具式实现和描述以 [后续交付记录](scope-style-update.md) 为准。

本次实现 `token_colorful_boxing_glove_real`，完成先古筹码隔离、指定入口的 0.06% 抽取、金拳套定向突破和彩色底框。最终构建版本为 **0.6.87**，目标为当前仓库的游戏 **0.107.1** 变体。2026-11-08 已补齐安装：游戏目录由 **0.6.84** 更新为 **0.6.87**，完整包的 **9 个文件**逐项通过 SHA256 核对；本机 `release_info.json` 确认为 `v0.107.1`。尚未启动真实游戏或进行双人实测。

## 玩法与实现核对

| 规则 | 最终实现 |
| --- | --- |
| 固定名称与资源 ID | `真·拳击手套` / `token_colorful_boxing_glove_real`；稳定模型 Entry 为 `RE_ASTRAL_PARTY_MOD_RELIC_TOKEN_COLORFUL_BOXING_GLOVE_REAL`。 |
| 中文效果与 flavor | `战斗开始时，获得5点攻击增幅。` / `纯粹的面板，纯粹的强大`；仅增加指定的蓝色数字、金色关键词标签。 |
| 获得范围 | `EventRelicPool + Ancient` 注册。普通筹码品质池、兜底候选、原生普通遗物抓取袋及米米临时候选排除先古筹码。 |
| 特定选择入口 | 三种卡包、初始点升星及刷新为每个位置单独执行 `6/10000` 判定。未命中、候选被禁用或不存在合格先古候选时沿用原普通品质逻辑。 |
| 去重 | 排除持有的先古筹码、同页候选及刷新历史；当前只有一种先古筹码，故同页最多实际出现一次真拳套。 |
| 随机与联机 | 保留现有选择协议；上下文包含来源、玩家、种子、幕、层数、选择序号、来源实例位置、选项位置和刷新序号。远端依据相同历史重建；界面重绘不重新抽取。 |
| 开场效果 | 原生 Power 命令施加 5 点实际攻击增幅；重复调用开场 Hook 不重复叠加，战斗结束移除。没有旧拳套的力量、活力或套装加成。 |
| 突破 | 金拳套定向升级真拳套；稳定排序中的首个合格先古候选保留，其他位置补足到最多三个，每页最多一个先古筹码升级。有先古候选时允许不足三个有效选项。 |
| 费用与入口 | `500 × (1 + 已完成突破次数 × 0.1)`；保留第三幕、所有玩家至少 1760 金币的事件资格及最多四次突破。结算前重新验证材料、金币、目标持有情况及禁用状态，成功发放后才推进次数。 |
| 资源与本地化 | 使用指定 `relic_real_colorful.png`，中英日补齐新遗物、攻击增幅悬浮说明、卡包与初始点概率提示。 |

### 攻击增幅的现有结构

仓库已有 `AttackAmplificationDisplayPower`，其文案是“显示你当前持有的稳定攻击牌增幅总值”，该模型本身没有伤害 Hook。实际增伤分别由输能、剑风、白泽祝福、瞄准镜等效果实现，汇总模块再计算显示数值；目前并没有可直接施加的通用攻击增幅 Power。

真拳套采用相同结构：新增隐藏的 `TrueBoxingGloveAttackBoostPower` 保存本场实际值，并计入原“攻击增幅”显示。它沿用输能、剑风的 `WarforgeEnchantmentHelper.CountsAsAttack` 判定，因此攻击牌及被战铸视为攻击牌的技能牌能够受益；普通技能牌、无卡牌来源伤害、队友伤害和友方目标不受益。此处没有统一重构既有各来源的判定差异。

### 直接相关的修正

刷新界面记录的是整页刷新序号，旧回放逻辑却用候选数量限制该序号。移除这个上界后，第 4 次及以后的刷新可以完整回放。英文卡包概率同时对齐实际紫包 `40/40/20`、金包 `20/50/30` 权重；日文新遗物的增幅术语对齐既有显示标题。

## 验证证据

| 层级 | 执行与结果 |
| --- | --- |
| 静态检查 | `git diff --check` 通过；两份 skill 镜像检查通过。中英日各 14 个 JSON 文件通过现有本地化检查。新文件均未超过 500 行；选择界面只增加资源路径与品质分支。 |
| 隔离引擎检查 | `tools/CheckAncientTokens.ps1` 通过 **104 项断言**，日志无 `ERROR`。使用真实游戏模型、实际构建 DLL/PCK、原生命令与内存玩家；没有连接联机或使用玩家存档。 |
| 抽取检查 | 整数边界恰好 6 个命中值；未命中与无先古候选时普通结果一致；禁用、已持有、同页与历史去重；5 次连续刷新回放；三种卡包和初始点的真实生成、刷新及回放入口；卡包序号原生遗物序列化往返。 |
| 突破检查 | 无材料、单候选、多候选、先古保留及单页上限；费用 500/550/600/650；真实事件结算拒绝缺材料、金币不足、已持有及禁用的目标；连续四次扣款/移除/发放与第五次拒绝。 |
| 战斗检查 | 真实 Power 命令施加 5 点、显示为 5、队友不受影响、重复开场不叠加。真实三段 1 点攻击合计造成 18 点伤害；普通技能伤害仍为 1；回合结束后的攻击仍造成 6 点。战铸判定、无牌来源及友方目标排除、战斗结束清理和再次开场施加通过。 |
| 联机数据结构 | 原生 `NetFullCombatState.PowerState` 的模型 ID 与整数数值经 PacketWriter/PacketReader 往返一致。此项是数据结构检查，并非双端 checksum 验证。 |
| 编译 | 首次 0.6.85 编译通过；术语修正后的 0.6.86 构建因临时反编译 `.cs` 被自动纳入编译而失败，改为文本后重建。最终正常 `dotnet build ReAstralPartyMod.csproj --nologo` 的 0.6.87 **0 警告、0 错误**。各次主构建前按 skill 递增 PATCH。 |
| PCK 与输出 | 11 个必需资源检查通过。隔离 Godot 实际加载新遗物图、彩框、三语提示。当前变体的 DLL/PCK 哈希已写入输出目录的变体索引并核验。 |
| 安装与实机 | 2026-11-08 已安装到 `D:\Steam\steamapps\common\Slay the Spire 2\mods\ReAstralPartyMod`，manifest 为 0.6.87；9 个包文件与源包 SHA256 一致，根变体索引与 DLL/PCK 匹配，安装源 DLL 与隔离检查 DLL 一致。没有单机完整场景、真实读档恢复、双人连接或 checksum 实测。 |

隔离检查中的“再次开场”是在同一测试战斗对象清理后重新调用 Hook；完整房间切换与读档生命周期仍需实机验证。多先古候选测试使用重复候选验证单页限额；当前内容只有真拳套这一种先古筹码，未来新增第二种时应补充两个不同先古目标的用例。

日志位于 [构建日志](B:/Documents/re-astral-party-mod/_build_out/test-artifacts/ancient-token-boxing-glove/diagnostics/ancient-token-build-0.6.87.log)、[隔离检查日志](B:/Documents/re-astral-party-mod/_build_out/test-artifacts/ancient-token-boxing-glove/diagnostics/ancient-token-checks-0.6.87.log) 和 [Godot 日志](B:/Documents/re-astral-party-mod/_build_out/test-artifacts/ancient-token-boxing-glove/diagnostics/ancient-token-godot-checks-0.6.87.log)。

## 产物

- [当前变体 DLL](B:/Documents/re-astral-party-mod/_build_out/ReAstralPartyMod/lib/0.107.1/ReAstralPartyMod.dll)
  - SHA256：`5A97A02E28927EB1E0FDDCD903BB1A0DB036C87F89FA5121CE8979F7C3A402DF`
- [当前变体 PCK](B:/Documents/re-astral-party-mod/_build_out/ReAstralPartyMod/lib/0.107.1/ReAstralPartyMod.pck)
  - SHA256：`22DC1172BBF6A3099FA370D49C108E0A81E8D9FCF65FF543EA3D1DA552D86BD1`
- [输出变体索引](B:/Documents/re-astral-party-mod/_build_out/ReAstralPartyMod/re-astral-party-variants.manifest)

保留现有 loader 与旧的 0.111.0 变体；本功能仅构建了当前仓库的 0.107.1 变体。由于独立 beta 工作目录不存在，没有调用完整双变体打包脚本，也没有宣称旧 beta 变体包含本功能。

0.6.87 安装时，游戏目录 DLL/PCK 与上述变体哈希完全相同。loader、根 manifest、两个已有变体及 `re-astral-party-variants.manifest` 成套同步的逐项大小、安装前后哈希、版本与时间见 [历史安装核验记录](installation-0.6.87.json)。游戏目录现有产物以后续交付记录为准。

安装前覆盖文件的备份保存在 `B:\Documents\re-astral-party-mod\_build_out\install-backups\20261108-023948\ReAstralPartyMod`。本次补安装复用了已验证的产物，没有重新构建或改变版本。

## 全部受影响文件

以下文件树相对于 `B:\Documents\re-astral-party-mod`，`+` 表示新增，`*` 表示修改。两张 PNG 为用户已有输入，未修改图片内容。

```text
ReAstralPartyMod.csproj *                         两张图片的资源引用
ReAstralPartyMod.json *                           保留用户版本基础并递增 PATCH
ReAstralPartyCardCode/
├─ Events/
│  └─ AstralTokenBreakthrough.cs *                 先古候选入口与结算前校验
├─ Online/
│  └─ RefreshableTokenRelicSelectionScreen.cs *    先古彩框
├─ Powers/
│  ├─ TrueBoxingGloveAttackBoostPower.cs +         实际增伤及战斗生命周期
│  └─ TrueBoxingGloveAttackBoostPower.cs.uid +     Godot 生成关联
├─ Relics/
│  ├─ TokenColorfulBoxingGloveReal.cs +            遗物注册、开场命令和悬浮提示
│  ├─ TokenColorfulBoxingGloveReal.cs.uid +        Godot 生成关联
│  ├─ RandomTokenPackRelicBase.cs *               卡包上下文、序号和概率提示
│  └─ TokenGoldInitialPoint.cs *                  升星上下文和概率提示
└─ Utils/
   ├─ AncientTokenRewardHelper.cs +               确定性先古概率与候选筛选
   ├─ AncientTokenRewardHelper.cs.uid +           Godot 生成关联
   ├─ TokenRelicRegistry.cs *                     分类、普通池隔离和先古专用查询
   ├─ TokenRewardRerollHelper.cs *                生成分支与刷新历史回放
   ├─ TokenBreakthroughHelper.cs *                金拳套升级、优先候选与费用
   ├─ MascotGirlMimiTokenMemoryHelper.cs *         临时池排除先古
   └─ UniversalAmplificationDisplayHelper.cs *    计入已有攻击增幅显示
ReAstralPartyMod/
├─ images/
│  ├─ relic/token_colorful_boxing_glove_real.png   用户提供的遗物图片
│  └─ ui/relic_real_colorful.png                  用户提供的彩色底框
└─ localization/
   ├─ zhs/relics.json *                           中文遗物与概率文案
   ├─ zhs/powers.json *                           中文增幅悬浮说明
   ├─ eng/relics.json *                           英文遗物与概率文案
   ├─ eng/powers.json *                           英文增幅悬浮说明
   ├─ jpn/relics.json *                           日文遗物与概率文案
   └─ jpn/powers.json *                           日文增幅悬浮说明
tools/
├─ CheckAncientTokens.ps1 +                       隔离 Godot 检查入口
└─ ValidateExportResources.ps1 *                  新资源导出断言
doc/
├─ tests/AncientTokenGodot/Harness.cs +            真实模型与命令的聚焦断言
└─ tasks/ancient-token-boxing-glove/
   ├─ delivery.md +                              本记录，由 doc 根目录归档
   └─ installation.json +                        安装版本、备份与全部包文件哈希
skills/
├─ sts2-reastralparty-modding/SKILL.md *           默认安装与任务文档目录规则
└─ sts2-ritsulib-modding/references/
   └─ experience-ledger.md *                      两次交付问题的证据与自检项
```

2026-11-08 补交付只涉及安装、上述两份 skill 和任务记录；已同步 `C:\Users\LuoYe\.codex\skills` 的安装副本，并按用户要求在记忆扩展目录添加一份经验便签。本次核对安装文件与变体索引、文档路径和链接、skill 校验及镜像一致性；原有玩法代码未在本轮再次修改，104 项检查和构建结果属于前一轮产物证据。

## 双人最小待测场景

1. 两端安装同一当前变体及匹配的 RitsuLib；分别开卡包和初始点升星，刷新后确认选择。逐玩家比对最终候选、选中遗物、刷新历史和 checksum。测试先古出现可使用固定命中上下文，无需通过大量开包等待随机命中。
2. 第三幕满足入场金币条件，持有金拳套进入突破；确认先古选项只有一个，即使不足三个候选仍能进入。分别执行有效突破和材料/金币/目标失效的旧选择，两端核对扣款、材料、目标遗物和完成次数。
3. 持有真拳套进入战斗；比对开场增幅为 5、单段和多段攻击、普通技能伤害、战铸牌、队友攻击、次回合、战斗结束、下一场战斗及读档恢复后的结果与 checksum。
