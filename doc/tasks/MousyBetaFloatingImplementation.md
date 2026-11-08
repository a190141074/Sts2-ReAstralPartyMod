# 鼠鼠β可拖动入口与模型改名交付

## 本次行为

本地持有鼠鼠β且处于战斗中时显示指定图标。点击或不含修饰键的 Tab 共用菜单切换入口；默认每场收起。R/C/F/S/V/G 在收起时继续使用原请求链。敌方回合可查看，指令仍由既有规则限制在持有者出牌阶段。

图标点击区域80×80、图像68×68，初始顶部42、右侧252。窗口坐标移动达到10像素才开始拖动，拖动松开只保存位置。保存使用独立的 RitsuLib `ModDataStore` 全局本地配置 `mousy_lian_beta_ui.json`，关闭云同步，不进入局内存档、请求载荷或 checksum。窗口缩放时将鼠标位移转换到战斗界面坐标，限制图标与菜单边界，避开能量球与结束回合按钮。

图标与菜单挂在原版手牌之前，普通层级，背景与装饰不拦截输入。菜单优先在图标左侧展开，空间不足向右，六列不足时保持顺序改为三列两行。不同语言的实际最小尺寸参与缩放。手牌选牌期间不插入或重排节点。

文本输入、控制台、原版选择、鼠鼠同步选择、援助头像选择及死亡时停止菜单交互并收起。选牌指令开始时立即收起；瞬时指令等待期间保留展开状态并禁用按钮。退出战斗、失去遗物及节点释放时清理菜单、拖动和原生提示。

## 模型与联机边界

模型及文件由 `PersonMousyBeta` 改为 `PersonMousyLianBeta`，注册的稳定名称为 `person_mousy_lian_beta`，遗物身份为 `RE_ASTRAL_PARTY_MOD_RELIC_PERSON_MOUSY_LIAN_BETA`。三语遗物键和所有运行中的类型引用同步修改。原图标继续使用鼠鼠现有遗物资源；新增入口使用用户指定的 `perso_mousy_comman.png`。

按用户选择，不提供旧遗物 ID 的读取兼容、不保留重复人格模型、不直接改用户存档。已有 `[SavedProperty] int/bool` 字段名保持原样，避免把模型身份改名扩展成无关状态迁移。

六条指令机制、简化中文说明、随机二选一及附魔3层保持原样。`mousy_beta_command_v1` 网络动作 ID、载荷、主机裁决、真实 `PlayerChoiceContext`、同步选择及单调请求序号不变。界面移动、展开和收起不发送网络动作。

人格获取使用现有 `PersonRelicRegistry` 的确定性类型目录、ModelDb解析、去重与稳定排序，当前需求无需修改人格选择算法。

## 修改前自检与依据

已读取并对照 `sts2-ritsulib-modding`、`sts2-reastralparty-modding`、通用 source-map、经验账本及仓库政策；只读参考七咒之戒 skill 与完整浮动入口。对照当前前置的模型身份、RuntimeHotkey及ModDataStore接口。

| 曾发生或本轮发现的风险 | 本次处理与后续自检 |
|---|---|
| 高层级 UI 遮挡手牌 | 不复制七咒的CanvasLayer96；普通层级挂在手牌之前，选牌期间不改变索引。 |
| 独立本地化表未加载 | 新增图标提示进入已有settings_ui表，三语键一致，隔离引擎走原版加载与合并。 |
| 选择取消重复完成任务 | 保留鼠鼠选择作用域与统一幂等收尾；新增入口收起不操作共享选择任务。 |
| 大纹理撑开68×68图标 | 先设置IgnoreSize，再赋值纹理和尺寸；隔离节点检查实际尺寸。 |
| 缩放后的拖动距离错误 | 阈值使用窗口像素，位移用逆变换转换到战斗界面坐标。 |
| 源码备份进入资源包 | 本轮备份目录加.gdignore；PCK检查拒绝该目录。 |
| 改名漏掉注册和存档身份 | 核对稳定注册名、三语遗物键及原版序列化往返；旧名字只用于历史说明与拒绝残留检查。 |

## 全部受影响文件与职责

```text
ReAstralPartyCardCode/
├─ Relics/PersonMousyLianBeta.cs                  改名后的模型、稳定身份、原有生命周期与存档。
├─ Commands/MousyBetaCommands.cs                 六指令规则的类型引用纠正。
├─ Utils/MousyBetaCardCommands.cs                附魔与复制的类型引用纠正。
├─ Utils/MousyBetaHandSelection.cs               同步手牌选择的持有者类型纠正。
├─ Online/MousyBetaCommandAction.cs              请求与逐端执行的持有者类型纠正。
├─ Online/MousyBetaChoiceScope.cs                当前选择作用域的持有者类型纠正。
├─ Online/MousyBetaEnchantmentScreen.cs          候选窗口的持有者类型纠正。
└─ UI/MousyBeta/
   ├─ MousyBetaUiController.cs                   图标挂载、Tab、六快捷键、头像及生命周期。
   ├─ MousyBetaFloatingView.cs                   新增可拖动图标、菜单开关和交互收尾。
   ├─ MousyBetaUiPreferences.cs                  新增独立本地位置载体与保存入口。
   ├─ MousyBetaLayout.cs                         浮动边界、响应式列数及固定控件避让。
   ├─ MousyBetaCommandBar.cs                     复用六指令按钮、原生提示与费用次数显示。
   └─ MousyBetaText.cs                           提示入口的模型类型纠正。
ReAstralPartyMod/
├─ images/ui/perso_mousy_comman.png              用户指定入口图像及Godot导入元数据。
└─ localization/{zhs,eng,jpn}/
   ├─ relics.json                               三份文件改为正确遗物身份。
   └─ settings_ui.json                          三份文件各增加图标标题及操作提示。
doc/
├─ MousyBetaImplementation.md                    原交付文档增加最新入口及当前文件名。
├─ MousyBetaFloatingImplementation.md            本轮交付、结构、证据与待验收项目。
└─ tests/
   ├─ MousyBetaChecks/Program.cs                 聚焦程序集模型类型纠正。
   ├─ MousyBetaChecks/RepairChecks.cs            三语键、新旧身份与注册检查。
   └─ MousyBetaGodot/
      ├─ Harness.cs                             完整隔离初始化、三语和存档检查接入。
      ├─ UiChecks.cs                            原生控件检查接入浮动入口。
      ├─ FloatingChecks.cs                      新增拖动、开关、坐标、边界与Tab检查。
      └─ MousyModelChecks.cs                     新增当前前置身份、网络缓存与原版存档检查。
tools/VerifyMousyBetaPck.py                      三语、新身份、图标导入和备份排除检查。
ReAstralPartyMod.json                           每次主项目构建主动递增补丁版本。
```

模型对应 `.cs.uid` 随文件改名移动；新Godot脚本生成对应UID。所有本轮业务模块低于500行，新增函数使用中文说明。其余已有鼠鼠选择和附魔模块仅复用；工作区原有商店地图、设置读档和启动修改保留。

## 验证层级

主项目从0.6.74开始构建；0.6.75修正实际图标最小尺寸，最终构建还包含多语言内容边界处理及源码备份导出排除。每次主项目构建递增一次，辅助检查项目构建不改变版本。

聚焦检查覆盖费用、合法存档类型、网络载荷、附魔二选一/3层、三语原句、选择唯一结束、新旧模型身份。隔离Godot显式挂载原版和产物PCK，不运行游戏入口；补齐真实前置身份注册与确定性缓存，然后通过原版序列化恢复成长、降费和请求计数。

浮动检查覆盖默认位置、点击、阈值内移动、拖动松开不切换、重复松开不重复保存、0.5倍缩放坐标、窗口边角、能量球/结束回合避让、长文本尺寸、Tab重复/修饰键/输入许可、收起中止和节点释放。配置检查覆盖独立数据JSON往返；实际重启后的磁盘恢复仍需实机确认。

构建、聚焦、PCK及隔离日志位于 `_build_out/test-artifacts/mousy-beta/diagnostics/mousy-floating-build.log`、`mousy-floating-checks.log`、`mousy-beta-repair-pck.log`、`mousy-beta-godot-repair.log`。最终安装证据写入 `_build_out/test-artifacts/mousy-beta/diagnostics/mousy-floating-install.json`。

当前0.107.1变体包含本轮改动；既有0.111.0变体保留原产物，不宣称已迁移本轮功能。

## 未执行的实机验收

全程不启动、操作或关闭游戏。没有新实机日志，不能宣称实际牌面交互、视觉、卡死或联机故障已修复。

待用户明确允许后：主机、客户端分别持有人格，逐条核对按钮/快捷键、相同附魔候选、3层结果、能量转移、复制牌和计数/checksum；覆盖同时操作、断线、选牌中退出、死亡和退出战斗。另核验图标拖动时手牌操作、各分辨率视觉以及真实重启后的本地位置恢复。

## 最终验证与安装结果

- 最终版本：**0.6.76**，主项目正常构建与PCK导出，0警告、0错误；必要资源检查通过。
- 程序集与静态：**297项**聚焦检查通过；三语38项/语种，共114项图标及指令文本；业务旧模型引用已清除；`git diff --check`通过。
- 隔离Godot：**497项**通过。包括新ID的真实注册与原版存档往返、永久成长/降费/请求序号恢复、实际68×68图标、浮动节点与长文本边界、选择收尾和原生提示；无引擎错误与节点警告。资源首次读取产生Asset not cached提示，不代表加载失败。
- PCK：**2039个目录项**；三语6份JSON逐字节及MD5与源文件一致；指定图标导入路径与实际压缩纹理字节一致；废弃表和本轮源码备份目录不存在。
- 完整包：加载器选择、两组变体标记及SHA256清单校验通过；0.111.0既有变体原样保留。
- 安装：已授权覆盖游戏目录，**9个文件**与安装包逐项SHA256一致；覆盖前独立备份**17个原文件**并逐项校验。

根加载器DLL被占用但与新包相同，已核对后跳过重复写入。0.107.1旧业务DLL/PCK被占用时，先验证暂存新文件，再在同一已授权目录保留旧文件为 `.loaded-0.6.73.bak`，将新文件放到正式路径并校验。没有操作占用进程或游戏；当前进程不会自动重新加载产物。

安装位置：`D:\Steam\steamapps\common\Slay the Spire 2\mods\ReAstralPartyMod`。

备份位置：`B:\Documents\re-astral-party-mod\_build_verify\MousyFloatingGameBackup-20261106-231922-90651e`。

当前0.107.1产物SHA256：

- DLL：`A3CF00964F7D97E786E998E7680BC6D297CAA284B2BDA2AB539DEC1E061CB04F`。
- PCK：`D800FFA09113054F61139C2AB5854ECD99D7418FEC7978C5FE712B1D8EF19EC4`。

实机视觉、实际牌面交互、真实重启位置恢复和双人checksum仍未验收；本轮构建及隔离检查不证明这些行为。


## 当前0.6.77入口与附魔调整

入口移至能量球右侧并复用人格图标，入口提示与菜单底栏已删除；遗物新增Tab换行说明。附魔改为三选一、实际仍为3层，横幅和原生取消按钮使用同一局部中心线。290项聚焦与576项隔离检查通过，已备份并覆盖9个包文件，安装哈希一致。完整受影响文件树、证据和未验收项目见 [本轮交付](MousyBetaUiAdjustment.md)。此处保留的0.6.76结果属于历史记录。
