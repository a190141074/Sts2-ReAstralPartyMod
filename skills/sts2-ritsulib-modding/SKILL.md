---
name: sts2-ritsulib-modding
description: 用于依赖 STS2-RitsuLib 的《杀戮尖塔 2》模组开发与排错，核对注册、内容模板、Hook、联机与存档、运行时加载或 BaseLib 迁移。项目专属规则由对应仓库技能补充。
---

# STS2 RitsuLib 模组开发

本技能管前置接口、证据和通用流程。先读本页，有仓库层时接着读对应 `SKILL.md`。在 ReAstralParty 中配合 `sts2-reastralparty-modding` 使用。项目路径、文案例外、升版和安装规则只适用于声明它们的项目。

## 开始工作

1. 先用 [source-map.md](references/source-map.md) 确定当前工作树、仓库指南和依赖来源。代码、排错、迁移、联机、本地化及导出任务必读 [经验账本](references/experience-ledger.md) 和命中的案例。只展开与本次任务有关的专题。
2. 从用户指定的文件、日志、模型或本地化键出发，找一个已工作的同类实现。修改前说明关键规则、相应调用链和验收方法。证据有冲突时先核对当前检出和运行时，记录局部例外，勿把个例推广成通用要求。
3. 注册异常沿 manifest 和依赖 → 实际加载的程序集 → `ModInitializer` → `EnsureGodotScriptsRegistered` → 内容发现 `RegisterModAssembly` → 补丁与资源排查。各项目的额外注册顺序以真实入口为准。
4. 游戏拥有房间、节点、战斗和生命周期，RitsuLib 提供扩展点，Mod 只负责自身注册、观察和处理。优先用现有基类、命令与窄 Hook。只有已确认的入口不能表达需求时才考虑 Harmony。重载、参数名或版本存疑，先核对实际引用的 DLL、配套 XML 和分包，必要时再反射或反编译。
5. 联机状态只保留一份权威来源。保留真实 `PlayerChoiceContext`、稳定顺序与同步随机流，可能改变集合的命令先对集合取快照。区分命令数值类型和可保存类型，跨存档的比例优先使用稳定整型刻度。展示刷新不写玩法状态。

## 按问题选资料

| 任务 | 先查 |
| --- | --- |
| 初始化、注册、卡牌、遗物、能力、事件、药水与加载 | [开发流程](references/workflows.md)，定位同类模板、注册特性、内容池与资源。 |
| 额外角标、第二计数 | 必须先读 [角标流程](references/workflows.md#额外角标) 指向的教程，再核对 Runtime provider。原生只有一个计数槽或项目中没有先例，都不足以直接改 UI。 |
| 个人或阵营回合、牌堆、伤害和生命周期 | [时机表](references/timing-map.md)，区分模型自身行为与全局观察。 |
| BaseLib 迁移、新项目结构 | [迁移映射](references/migration-map.md) 或 [项目案例](references/project-patterns.md)，不要整段复制其他项目的入口。 |
| 原版卡牌、遗物、怪物或事件资料 | [Spire Codex 使用范围](references/spire-codex.md)，运行签名仍查本机依赖。 |
| 跨目录查符号 | [检索脚本](scripts/find-ritsulib-symbol.ps1) 的用法见 [检索范围](references/source-map.md#检索范围)。 |

## 完成检查

对照账本的命中项检查实际改动与权限范围。运行 `git diff --check` 和相关的最小验证。代码构建前查项目的版本、输出及部署副作用。分开报告静态或隔离检查、编译、导出、安装、对应版本日志和实机证据，未测行为给出最小复现。
