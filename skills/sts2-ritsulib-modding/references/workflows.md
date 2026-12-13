# RitsuLib 开发流程

路径和版本从 [source-map.md](source-map.md) 解析。先对照当前仓库同类实现，外部案例用于补充结构线索。时机选择见 [时机表](timing-map.md)。

## 初始化与加载

1. 核对实际加载的 manifest、依赖 ID、`min_game_version` 和当前游戏要求的 `dependencies` 形式。对象形式还需核对 `min_version`。原项目仍用字符串时先验证目标版本契约再决定是否迁移。
2. 查实际项目文件与 `HintPath`，同时核对游戏、前置变体及其 Runtime 和共享组件。新项目可从 `RitsuLib-doc/README.md`、`RitsuLib-code/docs/pages/guide/getting-started.md` 开始。
3. 查 `[ModInitializer]` 是否运行，Godot 脚本是否注册，关键词、类型发现、`RegisterModAssembly` 与必要补丁是否按本项目顺序执行。加载失败时先区分 loader、依赖、初始化、补丁安装和资源错误，再查业务模型。不要把早期日志当作全部注册成功的证据。
4. Harmony 目标漂移时核对实际方法、参数类型、参数名及版本条件。延迟补丁额外确认挂载时机。需要游戏内重复验证时再选 DevMode 的对应命令或脚本。

## 内容模型

先按 [章节路由](source-map.md#本机资料与教程) 找对应教程。实际注册声明可从 `RitsuLib-code/src/Interop/AutoRegistration/RegistrationAttributes.cs` 查起，模板看 `src/Scaffolding/Content/`。保留项目已有的中间基类及资源约定。

| 内容 | 对照重点 |
| --- | --- |
| 卡牌 | 区分普通、starter、token，确认 pool、`RegisterCard`、`ModCardTemplate`、图片、三语键及起始牌组绑定。 |
| 遗物 | 对照同池同品质实例，核实 `RegisterRelic`、`ModRelicTemplate`、稳定 entry、图标、描述与 starter 标记。 |
| 能力 | 核对项目 Power 基类、图标、`powers.json`、数值显示、动态变量注入及 canonical 模型安全性。 |
| 药水 | 从同类 `RegisterPotion`、`ModPotionTemplate` 追到获取来源、目标和资源。 |
| 事件、先古、时间线、角色 | 对照注册器、适用池和绑定入口。参数、枚举或基类不确定时核实实际程序集。 |
| 附魔 | 由 `CanEnchantCardType` 限定牌型，`CanEnchant` 再检查关键词和已有状态，覆盖所有调用方。 |

## 额外角标

能力、遗物或意图图标需要第二计数时，先读 `RitsuLib-doc/RitsuLib/02 - 玩法基底/07 - 额外角标/README.md`。路径变化用 [检索脚本](source-map.md#检索范围) 查 `角标` 或 provider 名，重新定位教程。

- 核对当前 `csproj` 实际引用的 DLL/XML；分包版本的接口可能在 `STS2-RitsuLib.Runtime.dll` / `.xml`，不要只搜索 loader
  或转发程序集。
- 遗物额外角标使用 `STS2RitsuLib.Combat.Ui.ExtraCornerAmountLabels.IRelicExtraIconAmountLabelSpecsProvider`，在
  `GetRelicExtraIconAmountLabelSpecs()` 返回 `ExtraIconAmountLabelSpec.Plain(ExtraIconAmountLabelCorner.TopRight, text)`。能力、意图按教程使用各自的 provider，不把遗物接口照搬到其他模型。
- `DisplayAmount` 保留原计数职责；额外角标实时计算派生值，不新增一份存档或联机状态。canonical 模型无 Owner 时也必须安全返回。
- 默认随 `DisplayAmountChanged` 刷新；若派生值来自另一模型，该模型变化时通知持有者对应遗物刷新。确实不走该事件时，才实现
  `IRelicExtraIconAmountLabelsChangeSource` 并触发 `RelicExtraIconAmountLabelsInvalidated`。
- 复用 RitsuLib 的定位、字体、鼠标穿透和生命周期清理。只有当前运行时 provider 确实无法表达需求并有取证依据时，才考虑局部 UI patch。替换旧实现后删除其注册项、节点代码及失去用途的资源。
- 修改前自检：已读对应 doc 章节、已核对实际 Runtime 接口、已搜索仓库同类代码、已说明刷新来源与生命周期；不能因“原生只有一个槽”或“仓库没有例子”跳过前置能力。

## BaseLib 迁移

先查仓库迁移说明与 [迁移映射](migration-map.md)，结合 `RitsuLib-code/docs/pages/guide/` 下的 `content-packs-and-registries.md` 和 `localization-and-keywords.md` 核对真实符号。依次检查初始化、注册特性、内容基类、ID 与关键词、角色与卡池、starter、事件与先古、升级映射。保留存档身份，验证旧 API 残留、资源和运行时加载。
