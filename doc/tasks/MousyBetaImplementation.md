最新可拖动入口与改名交付见 [MousyBetaFloatingImplementation.md](MousyBetaFloatingImplementation.md)。下文旧版本记录属于历史证据。

# 鼠鼠β：界面调整与验收记录

## 0.6.73界面调整（当前交付）

修改日期：2026-11-06。作者：待填写。当前主项目版本：**0.6.73**。

指令栏取消强制高层级，首次挂载在原版手牌之前；原版选牌期间不插入节点。背景与装饰不拦截鼠标，牌面继续使用原版手牌命中区域。按钮提示替换为原生 `NHoverTipSet`，禁用原因和升变实际费用动态显示；遗物六条说明与按钮共用提示生成入口，中文逐字保留用户原句和换行。

附魔候选上限改为2，仍添加3层，稳定排序、随机种子和主机裁决链保持。新窗口显示附魔图标及名称，采用原版面板纹理、字体、横幅、共享遮罩和取消按钮；悬浮显示独立三层预览实例的原生提示。只有一个合法候选时居中，仍可取消。关闭窗口使用实际挂载它的原生栈，不再依赖退场时的全局游戏节点；确认、取消及外部关闭仍共用幂等收尾。

### 本轮全部受影响文件

```text
ReAstralPartyCardCode/
├─ Relics/PersonMousyLianBeta.cs                  六指令原生说明，复用动态费用提示。
├─ Utils/MousyBetaCardCommands.cs             两候选上限、独立三层预览实例。
├─ Online/MousyBetaEnchantmentScreen.cs       索引同步、提前准备界面和幂等关闭。
└─ UI/MousyBeta/
   ├─ MousyBetaCommandBar.cs                  普通层级、禁用原因、原生提示刷新。
   ├─ MousyBetaUiController.cs                手牌之前挂载，选牌期间延后挂载。
   ├─ MousyBetaText.cs                        共用提示标题、简化说明与动态费用。
   ├─ MousyBetaHoverTips.cs                   新增：鼠标、焦点、刷新及提示清理。
   ├─ MousyBetaEnchantmentOption.cs           新增：附魔图标、名称和原生效果提示。
   └─ MousyBetaEnchantmentView.cs             新增：原版控件组装与缩放布局。
ReAstralPartyMod/localization/
├─ zhs/settings_ui.json                      中文简化说明、六提示标题，共36项。
├─ eng/settings_ui.json                      英文对应说明与标题，共36项。
└─ jpn/settings_ui.json                      日文对应说明与标题，共36项。
ReAstralPartyMod.json                        每次主项目构建前递增补丁版本。
doc/tests/
├─ MousyBetaChecks/Program.cs                实际程序集候选上限检查。
├─ MousyBetaChecks/RepairChecks.cs           三语36项、中文原句和费用变量检查。
├─ MousyBetaGodot/Harness.cs                 实际本地化、动态费用、3层模型与收尾检查。
└─ MousyBetaGodot/UiChecks.cs                新增：原生提示、层级、控件就绪及缩放检查。
tools/CheckMousyBetaRepair.ps1               加载隔离检查模块，引擎错误也判为失败。
tools/VerifyMousyBetaPck.py                  核验三语108项实际打包内容与源文件一致。
doc/MousyBetaImplementation.md              当前交付和历史证据记录。
```

新增三个业务文件带对应 `.cs.uid`；鼠鼠β16个业务文件均不超过500行。工作区原有人格获取、商店、设置、启动和协议改动保持，不修改人格选择流程，因此没有触发人格选择经验账本的更新条件。两份指定skill、经验账本及当前运行时原生控件已对照，skill副本一致性检查通过。

### 本轮证据与边界

- 静态/程序集：303项聚焦检查；五档费用和零费边界、存档类型、请求载荷、候选上限2、参数3、三语键、用户中文原句、选择唯一结束及窗口计算。
- 隔离Godot：336项检查；实际原版本地化加载合并、动态升变费用、3层预览与原牌不变、两候选确认和取消、真实原生提示的创建刷新隐藏清理、手牌节点顺序、单/双候选、原生横幅和取消按钮就绪、候选提示及窗口缩放。测试进程仅创建隔离UI根节点，不调用游戏初始化、游戏场景、存档或联机。
- 构建/导出：0.6.71首次构建因错误的纹理属性名失败；核对当前Godot XML和仓库同类实现后修正。0.6.72构建通过，补齐收尾持有原生栈后按skill递增至0.6.73，最终构建0警告、0错误，9项必要资源检查通过。
- PCK/安装包：2034个目录项；6份三语文本逐字节及MD5与源文件一致，108项指令文本完整。加载器和两组变体清单SHA256校验通过，当前0.107.1变体更新，既有0.111.0变体保留，未移植本轮改动。
- 实机/双人：**未执行**。牌面遮挡、真实鼠标与拖牌交互、原生视觉效果、六指令实战和双人checksum待用户明确允许游戏操作后验收，不能用以上检查宣称实际联机正常或卡死已修复。

业务产物SHA256：

- DLL：`67EA6D53D6CD41F1DF211BF2CA8CB6EC1BD6EECA93A9633DEDC1D0766D1AFF90`。
- PCK：`EA96B9434E0B3C874DF96984CF05BF71CEF76B37F819186E26082F90210637D7`。

验证日志位于 `_build_out/test-artifacts/mousy-beta/diagnostics/mousy-beta-ui-build-0.6.73.log`、`_build_out/test-artifacts/mousy-beta/diagnostics/mousy-beta-ui-checks.log`、`_build_out/test-artifacts/mousy-beta/diagnostics/mousy-beta-godot-repair.log`、`_build_out/test-artifacts/mousy-beta/diagnostics/mousy-beta-repair-pck.log` 和 `_build_out/test-artifacts/mousy-beta/diagnostics/mousy-beta-ui-bundle.log`。最终隔离日志无引擎错误或节点警告，缓存按需加载信息不代表缺失资源。

### 本轮已授权安装

已覆盖 `D:/Steam/steamapps/common/Slay the Spire 2/mods/ReAstralPartyMod`，安装版本0.6.73。覆盖前完整备份17个文件并逐一校验，随后复制9个加载器、版本、清单和两组业务配套文件；所有安装文件与源安装包SHA256一致，两组变体清单也与安装DLL/PCK一致。

- 备份：`_build_verify/MousyBetaUiGameBackup-20261106-220913-7280dd`。
- 安装证据：`_build_out/test-artifacts/mousy-beta/diagnostics/mousy-beta-ui-install.json`。
- 没有启动、操作或关闭游戏，没有实机或双人验收；正在运行的游戏是否重新加载当前产物未验证。

## 0.6.70完整性修复（历史记录）

修改日期：2026-11-06。作者：待填写。最终主项目版本：**0.6.70**。

本次完成修复代码、聚焦检查和构建产物，随后按用户“覆盖游戏目录啊”的明确授权备份并安装0.6.70。没有启动、操作或关闭游戏。真实战斗的选牌、放弃游戏、指令栏位置和双人 checksum 尚未验收，不能据此宣称卡死或联机故障已经实机修复。

## 已确认的旧版故障

此前读取的游戏日志确认加载0.6.65，并已注册改名前的 `PersonMousyBeta`。首个明确错误为 `LocException: The loc table='mousy_beta_ui' does not exist!`，经遗物悬浮说明及指令栏刷新触发；附魔手牌提示使用同一缺失表。

当前0.107.1运行时的 `LocManager` 先枚举原版语言目录的已知表名，再合并模组同名文件。把独立文件打入PCK不能让新表自动注册。原版 `NPlayerHand.SelectCards` 在改变选择状态及创建任务后才解析提示；原版手牌命令没有在这条异常路径保证恢复。旧日志的放弃游戏调用又进入 `CancelHandSelectionIfNecessary`，对已完成任务执行 `SetCanceled`，导致重复完成异常。

原来的105项检查只覆盖费用、存档字段和载荷，不证明上述行为。这一验收缺口保留在本记录中。

## 本次修复

- 三语原有30项指令文本迁入已有 `settings_ui`，统一加 `RE_ASTRAL_PARTY_MOD_MOUSY_BETA_UI.` 前缀。遗物悬浮、按钮和选牌提示均经 `MousyBetaText.Loc` 获取。废弃独立表和业务代码旧引用已移除，原有文案、数值及顺序保持。
- 增加鼠鼠β专属选择作用域，使用真实 `PlayerChoiceContext` 和原版选择结果协议。提示提前解析，合法手牌提前快照；手牌界面传空来源，使直接指令选择完成后立即恢复牌槽。
- 作用域跟踪开始与结束，释放时只结束一次。清理只识别本次手牌控件、原有任务和新建任务；初始化在创建任务前失败也恢复本次界面，但不会完成旧任务。窄补丁仅拦截鼠鼠β拥有的原版退场取消。
- 确认、取消、候选窗口关闭及节点退出共用幂等完成入口。战斗结束、退出局、房间切换、死亡、人格移除、动作撤销和持有者断线终止本次等待。仍在有效战斗中的断线由主机请求恢复原版动作，其他端等待原版恢复广播。
- 控制器在游戏、主菜单、开局、读档及战斗生命周期挂载；只为本地持有者显示。选择窗口、原版手牌选择、控制台、文本输入和未结算请求期间禁止按钮与快捷键。初始化失败按房间和语言记录一次，避免持续刷屏。
- 指令栏按战斗界面、固定手牌底边、能量球实际子控件和结束回合按钮边界计算位置；预留聚焦手牌高度，缩放不依赖旧固定偏移。
- 补齐战斗中获得人格时的战斗登记、选择返回后遗物资格复查，以及旧动作结束不能清除新请求的本地等待标记。构造在复制品成功加入战斗后扣费。
- 附魔预览使用未登记到战斗的深复制，再执行原版 `CardCmd.Enchant(..., 3)`；避免仅本地预览调用 `CreateClone` 增加战斗牌。预览和实际应用遵守原版牌型、覆盖及叠加限制。

## 六指令逐条对照

| 指令 | 已核对的源代码路径 | 尚需真实战斗验收 |
|---|---|---|
| 刷新 | 扣1能量；先快照手牌，经原版弃牌命令全弃，再经保留真实上下文的抽牌命令抽原数量；空手禁用。 | 弃牌观察者、禁抽、洗牌和手牌容量。 |
| 锁定 | 免费反复切换；`ShouldFlush` 阻止本人回合末弃牌，`AfterFlush` 记录资格；`ModifyHandDrawLate` 补齐 `max(0, MaxEnergy+2-HandCount)`；起手结算后自动关闭。原版虚无流程继续执行。 | 空手、超目标、原有保留、虚无、补齐后的刷新与其他抽牌。 |
| 升变 | 五档5、6、8、11、15减获得后完成战斗数，最低0；整局最多5次；仅增加上限，不补当前能量；实时上限决定两项限额。存档字段为整数或布尔。 | 战后推进、读档、防止重复战斗计数、当回合即时限额。 |
| 援助 | 扣自己1能量，给存活且连接中的其他队友1能量；每本人回合最多3次；执行前重新检查目标。头像S和按钮目标点击走相同请求。 | 主客机能量、第4次拒绝、Esc取消和队友断线。 |
| 附魔 | 正式原版及本模组池，按适用条件、稳定ID及确定性请求种子选至多4项；成功追加3层后扣1能量并增加独立计数；取消无扣费。 | 真实手牌同步、仅战斗牌变化、所有本模组附魔、限额、取消和放弃游戏。 |
| 构造 | 选手牌，经原版复制保留复制结果的升级、附魔及属性，新增虚无和消耗；原牌不改；满手禁用；成功加入后扣1能量并增加独立计数。 | 复制品在两端的全部属性、手牌容量、原牌状态、取消与限额。 |

## 联机链与 skill 自检

两份指定skill、通用经验账本、source-map及仓库政策已读取。本次命中的约束及核对结果：

1. 注册/加载：旧日志证实0.6.65人格注册；修复挂载推迟到真实游戏生命周期。原版缺失表加载机制已在隔离Godot项目实测，而不是只扫描PCK。
2. 上下文/权威：按钮与热键仍经 RitsuLib `ManagedNetAction` 请求，客户端交原版主机动作队列裁决；各端执行同一入口，保留真实上下文。没有改成客户端本地结算。
3. 顺序/去重：请求携带局范围、战斗、本人回合、单调序号、队友和锁定目标状态。执行复查阶段、遗物、能量及次数；重复请求拒绝，失败或取消请求也推进序号。候选稳定排序，不使用客户端独立随机流。
4. 生命周期/存档：对照 `CooldownPersonRelicBase.AfterObtained`、本模组生成牌观察者和当前原版Hook。临时计数只服务持有者；永久成长使用合法 `[SavedProperty] int/bool`，读档不重新执行获得初始化。
5. 选择恢复：依据当前 `NPlayerHand.SelectCards`、`AfterCardsSelected` 和退场取消的完整调用链，限制兼容反射及补丁到本功能。没有修改共享人格选择或Neow流程，因此未触发人格选择经验账本更新要求。skill副本一致性检查通过。
6. 证据边界：下列静态、构建和隔离引擎检查分别报告；没有把任何一项写成真实战斗或双人验收通过。

## 全部受影响文件与职责

```text
ReAstralPartyCardCode/
├─ Relics/PersonMousyLianBeta.cs                   人格、永久成长、存档和持有者生命周期。
├─ Commands/MousyBetaCommands.cs              费用、资格、刷新、升变和援助结算。
├─ Utils/
│  ├─ MousyBetaCardCommands.cs                正式附魔池、确定性候选、三层预览和构造。
│  └─ MousyBetaHandSelection.cs               原版手牌选择、同步结果和专属恢复。
├─ Online/
│  ├─ MousyBetaCommandAction.cs               主机动作队列请求、复查、去重和诊断。
│  ├─ MousyBetaChoiceLifetime.cs              可独立检查的开始/唯一结束状态。
│  ├─ MousyBetaChoiceScope.cs                 真实队列暂停恢复、取消及生命周期清理。
│  ├─ MousyBetaEnchantmentScreen.cs           四候选控件、取消和选择同步。
│  └─ AstralChoiceProtocol.cs                 增加附魔选择种类8。
├─ Patches/
│  ├─ MousyBetaHandSelectionRecoveryPatch.cs   鼠鼠β专属原版退场取消挂点。
│  └─ GameplayPatchRegistry.cs                注册该窄补丁。
└─ UI/MousyBeta/
   ├─ MousyBetaCommandBar.cs                  六按钮、状态、提示和实际边界测量。
   ├─ MousyBetaUiController.cs                生命周期挂载、热键及头像目标选择。
   ├─ MousyBetaLayout.cs                      可独立核验的布局计算。
   └─ MousyBetaText.cs                        指令类型和统一本地化入口。
Scripts/MainFile.cs                           只增加控制器初始化调用。
ReAstralPartyMod/localization/
├─ zhs/relics.json                            中文人格标题和描述。
├─ eng/relics.json                            英文人格标题和描述。
├─ jpn/relics.json                            日文人格标题和描述。
├─ zhs/settings_ui.json                       中文30项指令文本。
├─ eng/settings_ui.json                       英文30项指令文本。
└─ jpn/settings_ui.json                       日文30项指令文本。
ReAstralPartyMod.json                         主项目版本按每次构建递增。
doc/tests/
├─ MousyBetaChecks/MousyBetaChecks.csproj      聚焦检查独立项目。
├─ MousyBetaChecks/Program.cs                 费用、存档字段和同步载荷检查。
├─ MousyBetaChecks/RepairChecks.cs            文本、选择收尾状态和布局边界检查。
└─ MousyBetaGodot/Harness.cs                  隔离引擎的实际加载、模型和窗口回调检查。
tools/CheckMousyBetaRepair.ps1                 聚焦检查与隔离Godot项目执行入口。
tools/VerifyMousyBetaPck.py                    PCK目录、三语内容及校验值检查。
doc/MousyBetaImplementation.md                本交付记录。
```

13个鼠鼠βC#业务文件各自低于500行，并带对应 `.cs.uid` 元数据；新增注释包含中文文件头、修改记录和函数说明。删除的三个 `localization/{zhs,eng,jpn}/mousy_beta_ui.json` 已合并到上述已有表。

工作区原有 `ReAstralPartyRunSettingsLoadPatch.cs`、`ReAstralPartyRunSettingsStartPatch.cs`、`AstralRelicStoreMapHelper.cs` 以及未跟踪的 `AstralRelicStoreMapSync.cs` 和元数据保留，没有在本次修复中编辑。没有提交或回退工作区。

## 已验证证据

| 层级 | 本次结果 | 不能据此证明的内容 |
|---|---|---|
| 程序集/静态 | 257项聚焦检查通过：五档费用0至17场边界、存档类型、载荷、三语键、选择唯一结束状态及960/1280/1920/2560窗口计算。业务旧表引用已清除，`git diff --check`通过。 | 六条真实战斗命令的完整效果和UI位置。 |
| 隔离Godot | 228项检查通过：实际挂载原版及当前PCK，经原版 `LocManager.SetLanguage` 枚举与合并，三语90项原文与格式化一致；伤害/格挡附魔3层预览与实际描述一致且原牌不变；原版牌型与不可叠加约束有效；合法四候选控件构造，以及确认、取消、强制关闭和退出回调的结果幂等。 | 真实原版手牌遮罩、动作队列、放弃游戏、联机传输和全部本模组附魔行为。窗口回调检查是隔离控件检查。 |
| 构建/导出 | 最终0.6.70构建及PCK导出成功，0警告、0错误；9项必要资源导出检查通过。 | 游戏加载当前产物。 |
| PCK/安装包 | 2025目录项；三语6份文本逐字节及MD5与源文件一致，90项指令完整，废弃表不存在；成套安装包的加载器选择、变体标记和SHA256清单校验通过。 | 实机修复或不同游戏版本的玩法一致性。 |
| 实机/双人 | 本轮未执行；按用户边界不启动、操作或关闭游戏。 | 卡死已修复、按钮实际可见或checksum一致。 |

构建从要求的0.6.66开始。0.6.66及0.6.67分别因新增引用的命名空间错误失败，读取首错后修正；0.6.68、0.6.69和最终0.6.70用于后续代码完成及导出。每次主项目构建都主动递增一次；辅助检查项目构建不改变主项目版本。

本轮更新当前游戏0.107.1对应业务变体。安装包的既有0.111.0变体保留，未移植或验收本次修复。

```text
_build_out/ReAstralPartyMod/                         完整安装包，已按后续明确授权安装。
_build_out/test-artifacts/mousy-beta/diagnostics/mousy-beta-repair-export-0.6.70.log        最终主项目构建导出日志。
_build_out/test-artifacts/mousy-beta/diagnostics/mousy-beta-repair-checks.log              257项及228项聚焦检查结果。
_build_out/test-artifacts/mousy-beta/diagnostics/mousy-beta-godot-repair.log               独立无窗口引擎检查日志。
_build_out/test-artifacts/mousy-beta/diagnostics/mousy-beta-repair-pck.log                 PCK目录与文本校验。
_build_out/test-artifacts/mousy-beta/diagnostics/mousy-beta-repair-bundle.log              安装包及变体清单校验。
```

0.107.1业务产物SHA256：

- DLL：`F8C8F86A0CDA0575012CD05710D88272E7CC285020533016C264FBBA4FCD63E6`。
- PCK：`2A1AC887871A98137FF53CEE83D22B9994B9E578F075566BBCF58B65759C308A`。

复现本次聚焦检查：在仓库根目录的当前PowerShell执行 `& .\tools\CheckMousyBetaRepair.ps1`。该入口创建独立临时项目，不运行游戏场景，不连接联机，也不使用游戏存档目录。

## 已授权的安装覆盖

用户后续明确要求“覆盖游戏目录啊”。安装前完整备份目标目录中的17个文件，备份内容逐文件SHA256核验一致；随后覆盖安装包的9个文件，包括根加载器DLL、版本JSON、变体清单及两组业务DLL/PCK与标记。安装后所有9个文件与源安装包逐文件哈希一致，版本为0.6.70。

- 安装位置：`D:/Steam/steamapps/common/Slay the Spire 2/mods/ReAstralPartyMod`。
- 备份位置：`_build_verify/MousyBetaGameBackup-20261106-211741-e276f8`。
- 安装证据：`_build_out/test-artifacts/mousy-beta/diagnostics/mousy-beta-repair-install.json`。
- 没有启动、操作、关闭或重启游戏；安装文件校验不代表当前游戏进程已经重新加载，也不代表实机或双人验收通过。

## 待授权的实机验收

已按明确授权覆盖 `D:/Steam/steamapps/common/Slay the Spire 2/mods/ReAstralPartyMod`。任何游戏操作和真实战斗验收仍需另行明确允许。

1. 本地持有鼠鼠β，逐个核验六按钮、完整悬浮、按钮/快捷键一致、援助头像点击/S/Esc、读档挂载、获得/移除遗物和窗口缩放。
2. 逐条执行上方六指令的真实战斗验收；尤其是锁定虚无与保留、升变读档及实时限额、附魔/构造取消不扣费、复制品与原牌状态。
3. 专项回归：选牌前文本错误、选牌期间取消、候选强制关闭、选择中放弃游戏、死亡、退出战斗及节点释放。核验无残余遮罩、暂停动作、手牌选择状态或重复完成任务异常。
4. 双人分别由主机和客户端持有人格，检查能量转移、同步手牌、相同候选、3层结果、复制品、计数和checksum；覆盖双方同时操作、队友及持有者断线。保留双方新日志后再判断联机故障是否消除。


## 当前0.6.77入口与附魔调整

入口移至能量球右侧并复用人格图标，入口提示与菜单底栏已删除；遗物新增Tab换行说明。附魔改为三选一、实际仍为3层，横幅和原生取消按钮使用同一局部中心线。290项聚焦与576项隔离检查通过，已备份并覆盖9个包文件，安装哈希一致。完整受影响文件树、证据和未验收项目见 [本轮交付](MousyBetaUiAdjustment.md)。此处保留的0.6.76结果属于历史记录。
