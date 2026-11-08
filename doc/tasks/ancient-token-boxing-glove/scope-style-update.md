# 真·拳击手套：瞄具式加伤交付

2026-11-08，按 `token_purple_basic_scope` 改为遗物直接增加攻击牌伤害。最终版本 **0.6.89** 已安装到本机游戏 `mods/ReAstralPartyMod`，9 个完整包文件通过 SHA256 核对。本记录是当前实现；[原交付记录](delivery.md) 保留 0.6.87 的历史证据。

## 规则与实现对照

| 用户规则与项目约束 | 本次实现 |
| --- | --- |
| `· 你的攻击牌伤害+5` | 中文为 `· 你的攻击牌伤害+[blue]5[/blue]`，保留圆点、空格、加号和数字；英文、日文只翻译同一效果。名称、flavor、资源及先古品质保持原有内容。 |
| 和普通瞄具类似的实现 | `TokenColorfulBoxingGloveReal.ModifyDamageAdditive` 直接返回 5；与瞄具一致地核对持有者、敌方目标、正伤害、伤害来源与卡牌归属。`WarforgeEnchantmentHelper.CountsAsAttack` 保留战铸技能牌判定。 |
| 标准模型安全 | 参照仓库手电筒模型，访问 `Owner` 前检查 `IsMutable`，标准模型查询返回零。 |
| 单一权威状态 | 增伤由同步后的遗物持有状态决定，伤害 Hook 只计算返回值。各端使用原生命令的相同伤害参数，不新增网络协议、计数或持久化字段。 |
| 攻击增幅显示 | 同普通瞄具按持有遗物派生显示：真拳套为 5，两件合计为 7；沿用既有获得、移除及回合展示刷新入口。 |
| 旧存档兼容 | 保留 `TrueBoxingGloveAttackBoostPower` 的类型、ID 和本地化键用于旧状态反序列化。该模型不再提供增伤或计入显示，真拳套也不再在开场施加它。移除遗物对该能力的额外悬浮提示。 |

先古候选池、6/10000 概率、突破费用和候选规则仍使用上一轮实现。

## 验证与安装证据

- 静态：中英日各 14 个本地化 JSON 通过现有检查；`git diff --check` 和 skill 镜像检查通过。改动后的测试文件为 475 行，未超过 500 行评审阈值。
- 编译：0.6.88 主构建通过后，聚焦测试发现标准模型访问 `Owner` 的边界问题；补齐保护并按规则递增版本。最终 0.6.89 正常构建为 **0 警告、0 错误**。
- 导出：PCK 的 11 个必需资源检查通过；隔离进程实际加载三语新描述和真拳套资源。
- 聚焦测试：`tools/CheckAncientTokens.ps1 -CombatOnly` 通过 **59 项断言**，Godot 日志无错误。覆盖瞄具判定对照、标准模型、每段加 5、真实三段基础 1 点伤害合计 18、零伤害保持零、普通技能与队友不受益、战铸牌、下一回合、旧能力 99 层仍只加 5、两件合计加 7、真实发放/移除及遗物原生序列化恢复。旧能力模型 ID/数值的原生联机数据往返通过。抽取和突破用例本轮按聚焦模式过滤，未重复运行。
- 测试修正：补齐检查项目的类型引用；战斗中发放/移除使用原生 `RelicCmd`，完整执行遗物生命周期。普通瞄具施加的标记在后续独立基础伤害用例前清理。以上均为隔离测试环境修正。
- 安装：备份覆盖文件后完整同步 loader、根 manifest、变体索引、两个已有变体和标记文件。游戏 manifest 从 0.6.87 更新为 **0.6.89**；9 个文件均与源包一致，当前变体索引与 DLL/PCK 匹配，安装 DLL 与隔离测试 DLL 一致。

本轮没有真实游戏运行日志、完整房间切换、实际旧存档加载或双人 checksum 证据。隔离玩家与数据序列化检查不能替代这些实机结果。

安装及备份路径、全部文件哈希见 [安装记录](installation.json)；[0.6.87 历史安装记录](installation-0.6.87.json) 单独保留。本机游戏为 `v0.107.1`；旧 0.111.0 变体沿用已有包，不宣称包含本次修改。

日志：[构建](B:/Documents/re-astral-party-mod/_build_out/test-artifacts/ancient-token-boxing-glove/diagnostics/scope-style-boxing-glove-build.log)、[聚焦检查](B:/Documents/re-astral-party-mod/_build_out/test-artifacts/ancient-token-boxing-glove/diagnostics/scope-style-boxing-glove-checks.log)、[Godot](B:/Documents/re-astral-party-mod/_build_out/test-artifacts/ancient-token-boxing-glove/diagnostics/scope-style-boxing-glove-godot-checks.log)。

当前安装的 0.107.1 变体：

- DLL SHA256：`7C16589481D7FCEFAA1814691F359D3D675437D1A92677DFF41309825223779E`
- PCK SHA256：`44E108CDAEC828155B3FC8625E8FE7C17ED6A237951CDB3EA51FA39145913CF8`

## 本轮全部受影响文件

下列路径相对于 `B:\Documents\re-astral-party-mod`；既有工作区的其他改动不属于本轮。

```text
ReAstralPartyMod.json                              主构建前递增 PATCH
ReAstralPartyCardCode/
├─ Relics/TokenColorfulBoxingGloveReal.cs           遗物直接增伤、标准模型保护
├─ Powers/TrueBoxingGloveAttackBoostPower.cs        保留旧能力身份并移除实际效果
└─ Utils/UniversalAmplificationDisplayHelper.cs    按持有遗物派生增幅
ReAstralPartyMod/localization/
├─ zhs/relics.json                                中文指定描述
├─ eng/relics.json                                英文同义描述
├─ jpn/relics.json                                日文同义描述
├─ zhs/powers.json                                旧能力兼容说明
├─ eng/powers.json                                旧能力兼容说明
└─ jpn/powers.json                                旧能力兼容说明
tools/CheckAncientTokens.ps1                       聚焦战斗模式及环境变量恢复
doc/
├─ tests/AncientTokenGodot/Harness.cs               真实伤害、兼容与文案检查
└─ tasks/ancient-token-boxing-glove/
   ├─ delivery.md                                 标记历史版本并更新证据链接
   ├─ scope-style-update.md                        本轮规则、文件树与验证记录
   ├─ installation.json                           当前安装证据
   └─ installation-0.6.87.json                     原安装证据归档
```

## 最小双人待测场景

两端使用相同当前变体与 RitsuLib。一名玩家持有真拳套，确认普通攻击和多段攻击每段加 5、零伤害与普通技能保持原值、队友不获加成；再持有普通瞄具检查合计加 7。测试回合切换、移除遗物、下一场战斗及旧存档恢复，逐端核对伤害、攻击增幅显示与 checksum。
