# 从哪里查证

## 当前工作树

1. 在用户指定的工作目录执行 `git rev-parse --show-toplevel` 和 `git status --short --branch`。非 Git 模组以用户指定、含项目文件的目录为准。以下项目路径相对该根目录。安装技能的位置、相邻正式版或 beta 目录均不决定本次修改落点。
2. 先读当前项目的开发指南和 [经验账本](experience-ledger.md)。已有实现先查用户点名的材料和当前仓库同类链。新能力先定位对应 RitsuLib 教程，再对照实际依赖。文档中的旧路径不能证明当前环境。
3. 本项目可通过 `ReAstralPartyMod.csproj` 和 `ReAstralPartyMod.json` 确认身份。其他 RitsuLib 项目使用自己的 manifest、入口和构建规则。PowerShell 读取含空格、`[]` 的路径时使用 `-LiteralPath`。

### ReAstralParty 入口

| 问题 | 相对项目根的文件或目录 |
| --- | --- |
| 项目政策、迁移、既有术语 | `doc/AGENT.zh.md`、`doc/AGENT.md`、`doc/从BaseLib 到 RitsuLib.md`、`doc/AstralParty_中英文名词对照.md` |
| 加载、注册与补丁 | `ReAstralPartyMod.Loader/` → `Scripts/MainFile.cs` → `ReAstralPartyCardCode/Patches/GameplayPatchRegistry.cs`。按 [入口顺序](project-patterns.md#reastralparty) 查实际注册。 |
| 内容与资源 | `ReAstralPartyCardCode/` 下的 `Cards`、`Relics`、`Powers`、`Events`、`Keywords`、`Enchantments` 等，配套 `ReAstralPartyMod/localization/{zhs,eng,jpn}`、`images`、`audios`、`vfx`。 |
| 协议、存档、准备房间 | `ReAstralPartyCardCode/` 下的 `Online`、`Settings`、`Screens`、`Patches`。字段类型和编号另查 `Scripts/SavedPropertyGovernance.cs`、`SavedPropertyCacheBootstrap.cs`、`SavedPropertyNetIdTable.cs`。 |
| 跨 Mod、版本与命令 | `ReAstralPartyCardCode/Compat/`、`ReAstralPartyCardCode/Utils/CommandCompat.cs`、根目录 `GlobalCompatUsings.cs` 和项目编译条件。 |
| 验证与交付 | `tools/ValidateLocalization.ps1`、`ValidateResourceManifest.ps1`、`ExportModPck.ps1`、`ValidateExportResources.ps1`、`BuildModBundle.ps1`、`InstallModBundle.ps1`。各脚本的输出和副作用不同。 |

## 实际依赖

- 从项目文件、导入的属性、当前命令覆盖值和 `HintPath` 还原编译路径。运行时另查同批日志、真实加载路径与哈希。目录标签、manifest 最低版本、前置包版本和游戏 API 目标分开判断。
- 游戏侧核对 `Sts2Dir`、`Sts2DataDir`、`Sts2ReleaseInfoPath`、`GameCompatTarget`。用同一份 `release_info.json` 的版本和 commit 对照 `sts2.dll`，从配套 `sts2.xml` 查 Hook、类型、重载与参数名。
- 前置侧核对 `RitsuLibDir`、`RitsuLibCompatTarget`、`RitsuLibSharedDir` 及 `compat-target.txt`。检查项目实际选用的 `lib/<目标>` 或 `compat/<目标>`，不要用 Workshop 根 loader 代替引用。分包时同步查 `STS2-RitsuLib.dll/.xml`、`STS2-RitsuLib.Runtime.dll/.xml` 及 `shared` 中的 Shared、Ui、Settings 组件。XML 不全时用实际 DLL 确认。需要定位堆栈时再找同版本 PDB。

## 本机资料与教程

本机候选根为 `D:\MOD\杀戮尖塔2mod制作`，先确认目录存在。换机器或目录调整后按实际位置传 `-Roots`。教程从 `RitsuLib-doc/RitsuLib/` 下对应章节的 `README.md` 开始。

| 章节 | 常用主题与编号 |
| --- | --- |
| `01 - 添加基础内容` | 01 卡牌、02 配置、03 遗物、04 卡牌属性、05 能力、06 药水、07 先古、08 充能球、09 时间线、10 音频、11 怪物、12 事件、13 附魔、14 人物、15 单例、16 卡池、17 动画、18 组件、19 动态变量。 |
| `02 - 玩法基底` | 01 血条、03 手牌泛光、05 顶栏、07 [额外角标](workflows.md#额外角标)、09 局内数据、10 奖励、11 目标、12 右键、13 次要资源、14 网络与联机。 |
| `03 - 模组工具` | 01 保存、02 生命周期、03 补丁、05 热键、06 内容注册、07 节点附加、09 遥测、10 模组联动。 |

- `RitsuLib-code/docs/pages/guide/` 和 `RitsuLib-code/src/` 用于核对教程中的注册、模板与实现，先匹配当前引用版本。
- `STS2_WineFox-main` 只用作结构案例。`STS2-DevMode` 的 README、docs、manual、scripts 用于受控复现。旧 BaseLib 项目的 `docs` 仅供迁移对照。
- 本体行为仍有缺口时才查 `Slay-the-Spire-2-gdsdecomp/src/Core`，先确认版本。现有证据能回答问题就停止扩查。

## 检索范围

从目标仓库调用 [find-ritsulib-symbol.ps1](../scripts/find-ritsulib-symbol.ps1)。下例使用仓库副本，也可将 `$find` 指向安装副本。每个根显示前 20 个匹配行并统计总数。

```powershell
$find = (Resolve-Path -LiteralPath '.\skills\sts2-ritsulib-modding\scripts\find-ritsulib-symbol.ps1').Path
& $find -Pattern 'class CooldownPersonRelicBase' -ProjectOnly
& $find -Pattern 'RegisterModAssembly' -Roots @('.\Scripts', '.\ReAstralPartyMod.Loader')
& $find -Pattern 'IRelicExtraIconAmountLabelSpecsProvider'
```

- `-ProjectOnly` 从调用者目录向上找最近的 `.git` 文件或目录。非 Git 项目从含 `*.csproj` 或 `project.godot` 的项目根调用。无法确定项目时会报错。
- `-Roots` 只查显式路径，覆盖自动发现。省略范围时查可识别的当前项目及可用的教程、前置源码、WineFox 和本体反编译目录。核对输出里的根目录，避免将外部命中当成本仓库实现。
- 脚本按字面量查 `.cs`、`.md`、`.json`、`.gd`、`.tscn` 和 `.csproj`，跳过构建缓存和日志目录。查定义时可用 `-Roots` 指向具体源码目录，排除技能文档自身。指定的日志、DLL、XML 和其他资源单独核对。
