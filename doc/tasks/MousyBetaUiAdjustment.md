# 鼠鼠β入口与附魔界面调整交付

当前版本：**0.6.77**。安装到 `D:\Steam\steamapps\common\Slay the Spire 2\mods\ReAstralPartyMod`，9个包文件均已覆盖并与构建包逐项SHA256一致。

## 玩家可见变化

- 未保存位置的入口以能量球实际可见区域为基准，在右侧12像素处垂直居中；测量无有效尺寸时延后挂载。原有主动拖动保存的位置保留。
- 入口图像读取人格模型的 `PackedIconPath`，复用 `person_mousy_lian.png`，80×80命中区、68×68图像及10像素拖动阈值保持原样。
- 入口不再绑定鼠标或焦点提示，也没有普通TooltipText；六指令按钮与附魔选项保留原生HoverTips。
- 六指令菜单删除底部标题及状态行，一行高度71、两行高度134，保留长文本缩放与手牌下层挂载。
- 遗物原句后显式换行增加 `· 按【Tab】展开/收起游戏指令菜单`。三语统一使用已加载的settings_ui与relics表。
- 附魔最多提供三个合法不重复候选，标题为 `选择一种附魔添加`，不再显示目标卡名或层数。实际预览和应用仍为3层。
- 横幅纹理、字体和颜色复用原版资源，独立横幅只使用局部坐标动画；横幅、候选行和原生取消按钮共享中心线。原版NCommonBanner使用窗口坐标计算位置的动画不再参与本窗口。

## 全部受影响文件与职责

```text
ReAstralPartyCardCode/
├─ UI/MousyBeta/
│  ├─ MousyBetaFloatingView.cs            人格图标、无入口提示、拖动和默认位置跟随。
│  ├─ MousyBetaLayout.cs                  能量球右侧默认坐标及去除底栏后的尺寸。
│  ├─ MousyBetaUiController.cs            能量区域测量、延后挂载与模型图像传递。
│  ├─ MousyBetaCommandBar.cs              删除底部状态Label，保留六按钮原生提示。
│  ├─ MousyBetaEnchantmentView.cs         单行标题、三候选及统一局部居中布局。
│  ├─ MousyBetaEnchantmentBanner.cs       新增原版视觉横幅，使用局部位置和动画。
│  └─ MousyBetaEnchantmentBanner.cs.uid   新Godot脚本身份元数据。
├─ Utils/MousyBetaCardCommands.cs         候选上限3；3层、适用条件与随机顺序不变。
└─ Online/MousyBetaEnchantmentScreen.cs   文件用途注释更新为三选一，同步实现不变。
ReAstralPartyMod/
└─ localization/
   ├─ zhs/relics.json                    中文Tab换行说明。
   ├─ eng/relics.json                    英文Tab换行说明。
   ├─ jpn/relics.json                    日文Tab换行说明。
   ├─ zhs/settings_ui.json               中文标题、随机3个及移除四个无消费者键。
   ├─ eng/settings_ui.json               同步英文指令文本与键集合。
   └─ jpn/settings_ui.json               同步日文指令文本与键集合。
doc/
├─ MousyBetaUiAdjustment.md              本轮文件树、交付证据与未验收边界。
├─ MousyBetaFloatingImplementation.md    增加当前交付入口，保留历史结果。
├─ MousyBetaImplementation.md            增加最新交付入口，保留历史结果。
└─ tests/
   ├─ MousyBetaChecks/Program.cs         程序集候选上限改为3。
   ├─ MousyBetaChecks/RepairChecks.cs     34键、标题原文、遗物换行与中文说明检查。
   └─ MousyBetaGodot/
      ├─ FloatingChecks.cs              无入口提示、人格资源、能量测量与位置恢复。
      ├─ UiChecks.cs                    1/2/3候选、动画结束和四尺寸居中检查。
      └─ Harness.cs                     接入异步动画检查及第三候选索引收尾。
tools/VerifyMousyBetaPck.py              34键/语种与人格图标实际导入链核验。
ReAstralPartyMod.json                   本次主构建前0.6.76递增为0.6.77。
```

本轮修改模块均低于500行；新增横幅78行以内，含中文文件头、修改记录与函数说明。位置配置、本地菜单状态不进入局内存档或网络校验。未修改人格选择或启动注册流程，所以未触及人格选择经验账本及skill副本。原工作区内容保持原样。

## 已验证证据

- 静态与程序集：**290项**聚焦检查通过，包含五档升变费用、合法存档类型、请求载荷、三候选常量、三语原句及选择幂等收尾。`git diff --check`通过。
- 本地化：三语各34个指令UI键，共102键；6份JSON合法，中文标题与Tab说明逐字检查。失去消费者的入口提示/底栏键移除，按钮不可用原因仍保留。
- 隔离Godot：**576项**通过，包括原版本地化加载、新ID模型与存档、3层预览/应用、第三索引确认/取消/强制关闭、真实原生提示、手牌节点顺序、图标/菜单边界。
- 动画回归：等待0.6秒再检查标题、选项和取消按钮的同一中心线及纵向间隔；1/2/3候选分别覆盖960×540、1280×720、1920×1080、2560×1440。零尺寸能量父容器测量其可见子节点，验证0.5倍坐标转换及隐藏节点不计入。
- 构建：主项目0警告、0错误，DLL/PCK完整导出，9项必要资源检查通过。
- PCK：**2042个目录项**；6份文本逐字节和MD5与源文件一致；人格图标导入及压缩纹理内容一致；废弃独立表及旧源码备份路径不在包内。
- 完整包：变体标记、加载器选择和SHA256清单通过。0.107.1含本轮改动；0.111.0既有产物原样保留，没有迁移本轮功能。
- 安装：覆盖前备份**19个文件**，备份逐项哈希一致；安装包**9个文件**全部直接覆盖、SHA256与源包一致。

构建、检查、完整包和安装日志：

- `_build_out/test-artifacts/mousy-beta/diagnostics/mousy-ui-adjust-build.log`
- `_build_out/test-artifacts/mousy-beta/diagnostics/mousy-ui-adjust-checks.log`
- `_build_out/test-artifacts/mousy-beta/diagnostics/mousy-beta-godot-repair.log`
- `_build_out/test-artifacts/mousy-beta/diagnostics/mousy-beta-repair-pck.log`
- `_build_out/test-artifacts/mousy-beta/diagnostics/mousy-ui-adjust-bundle.log`
- `_build_out/test-artifacts/mousy-beta/diagnostics/mousy-ui-adjust-install.json`

备份：`B:\Documents\re-astral-party-mod\_build_verify\MousyUiAdjustGameBackup-20261106-235335-59bf94`。

0.107.1安装产物SHA256：

- DLL：`146BD89F9155006CF6B2B136DF74F336152BF9552B05A122C8D58A4649063537`。
- PCK：`432E6542A2CE8E318794576750C8B39D9727FF9F2F3FEE4E55EFDA3D1B84672C`。

## 仍未验收

全程没有启动、操作、关闭游戏，也没有联机连接。隔离控件检查不是实机视觉证明，不能据此宣称卡死或checksum问题已修复。

待允许后分别以主机、客户端持有人格，验证实际能量球旁显示、手牌悬浮与拖动优先、三选一视觉、Tab屏蔽和真正重启的位置恢复；核对相同候选顺序、第三索引结果、3层、能量和次数、checksum，以及同时操作、取消选择、退出战斗与断线。
