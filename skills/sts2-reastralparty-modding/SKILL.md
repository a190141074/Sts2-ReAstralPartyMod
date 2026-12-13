---
name: sts2-reastralparty-modding
description: 用于 ReAstralPartyMod（星引擎 MOD、re-astral-party-mod，含 beta 和工作树）的仓库开发、联机排错、内容与三语本地化、人格和大厅设置、兼容、构建导出及安装。与 sts2-ritsulib-modding 配合使用。
---

# ReAstralParty 仓库层

先读 [RitsuLib 通用层](../sts2-ritsulib-modding/SKILL.md)。内容检索从 [source-map.md](../sts2-ritsulib-modding/references/source-map.md) 开始，按当前检出读取 `doc/AGENT.zh.md` 和 `doc/AGENT.md`。每次开发、排错、迁移、本地化或导出必读 [经验账本和命中案例](../sts2-ritsulib-modding/references/experience-ledger.md)。同一任务已读过的内容无需重复加载。

## 修改前

- 核对 `git rev-parse --show-toplevel`、`git status --short --branch` 和目标差异。已有未提交改动时优先询问是否先提交。敏感操作须事先确认，已授权范围内不重复询问。提交消息使用 `git-commit-message`，推送前做信息脱敏检查。
- 从用户指定的对象、截图或本批日志出发。明确无日志就从当前生产代码、依赖和同类实现取证，勿搜历史日志代替。只查原因时保持只读。改前简述关键规则、同类依据和逐条验收标准，包含以往同类错误。计数、冷却、时机和联机必须追到基类、调用方和观察者。
- **多人优先。** 逐端说明触发、权威、命令、客户端应用、重试去重和恢复。上下文型 Hook 保留真实 `PlayerChoiceContext`，无上下文时先证明执行和同步路径。核对实际 DLL/XML、`[SavedProperty]` 类型、排序与 RNG，检查异步取消、旧局晚回调和释放。不得让 UI 维护第二份玩法状态。
- 保持内容 ID、类型、注册、存档、资源和 Godot 关联兼容。玩家原文、数字、条件、顺序、标签和显式换行按最终要求保留。未经授权不动启动、人格注册、设置或无关玩法。遵守仓库的职责边界、中文注释及 500 行评审要求。

## 任务入口

只展开对应章节。涉及多条链时组合使用，先比较实际源码再选择最小改动。

| 任务或信号 | 必读章节与定位 |
| --- | --- |
| 卡牌、筹码、人格遗物、能力、文案、hover | [内容与三语](references/workflows.md#内容与三语) 和 [玩家可见描述](references/workflows.md#玩家可见描述)。对照同品质现有描述，按需查 [术语表](references/bilingual-glossary-template.md)。 |
| 回合、冷却、按钮技能、牌堆、token 桥接 | [本仓库时机表](references/timing-map.md)。先查 `PersonSkillCatalog`，区分主动按钮和实体发牌。 |
| 人格选择、Neow、早到广播、候选为空、关闭、米米β | [人格与开局](references/personas.md)。每次修改人格选择代码，必须同步更新本仓库技能和通用账本，按每处 diff 写位置、风险、依据、修正、下次自检及验证边界。 |
| 准备房间、设置、指定拓展、星辉、畸变、角色 UI | [大厅与设置](references/lobby.md)。原版 UI 与 FairyGUI 先查 [现有资产与布局](references/apmm-astralparty-assets.md)。 |
| 卡死、checksum、存档、加载失败 | [取证与联机](references/workflows.md#取证与联机)。定位首个直接异常或最早的状态差异。 |
| 跨 Mod、跨版本、移植或回退 | [兼容与恢复](references/specialized-workflows.md#兼容与恢复)。先查指定源码与完整 helper 的执行顺序，保护现有改动。 |
| 商店、月球、主菜单、跨玩家牌组、临时牌、VFX、决赛 | [专项流程](references/specialized-workflows.md)。确认来源、状态归属及恢复条件。 |
| 构建、导出、安装、任务文档、技能维护 | [交付与验证](references/delivery.md)。一次产品构建只升一次补丁版本，默认交付当前目标，单纯维护技能或文档不构建、不升版。 |

## 完成前

逐条对照需求、规则与最终 diff。检查关联 ID、生成描述、注册、本地化和资源残留，运行 `git diff --check` 及匹配验证。交付列出涉及文件及其职责，多文件用局部树。区分编译、导出、安装、加载与实机结果。

触及权威状态、协议、持久化、上下文、RNG、异步生命周期或跨玩家展示时，用新双人房间触发改动，核对 Host/Client 最终值和适用的 checksum。存档改动加保存重载，断线、加入、切房或三人情形按影响补测。无法实测时明确写“联机行为未验证”并给出最小场景。仅修改 Codex 技能、文案或资源且未触及玩法状态时，说明哪些检查不适用。
