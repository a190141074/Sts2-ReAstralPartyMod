# 首战持久化字段网络编码修复交付

日期：2026-11-08。发布版本：**0.6.93**，已备份安装游戏 **v0.107.1** 的完整 bundle。此前筹码商店同步修复继续保留。**真实双人首战、读档、重连和筹码商店验收仍待用户测试。**

本任务的测试源码、测试脚本、安装与验证记录和原始证据均已移入本机 `_build_out/test-artifacts/astral-relic-store-multiplayer-sync/first-combat-divergence/` 并由 Git 忽略。此目录只保留交付说明；后续脚本输出写入档案任务的 `latest/`，见[档案说明](../../../../_build_out/test-artifacts/README.md)。

## 已确认原因与证据边界

用户的 0.6.92 日志首次分歧为首战 `After player turn start`、checksum ID 1，Host 为 570557397、Client 为 2263250846。RNG 计数相同，各端手牌却缺少队友人格的开场技能。启动时本 Mod 的 222 个持久化模型缓存全部缺失，原生网络字段表只有 68 项、7 位；随后 BaseLib 后期补注册没有更新位宽，超过 127 的编号被截断，远端解码成其他人格字段。

原始证据：[godot.log](../../../../logs/BugReport-2026_11_08_22_11_40/logs/godot.log)，重点为 20393、20398、20400 及 21147–21148 行；该日志混有两端输出，不能把报告目录视作单一端日志。两端旧版最终完整表没有快照，不能据此认定旧表排序不同。首战前筹码商店关口已放行，不代表商店玩法已通过实机验收。

## 实现及取舍

- 在现有 bootstrap 订阅实际运行时的 `ModelIdsInitializedEvent`，等待 BaseLib 后期注册结束，再补齐本程序集缺失模型缓存。
- 对最终全局字段表重建名称与编号的正反映射，按完整字段数量计算位宽。读取 RitsuLib 实际采用的排序状态；已启用时沿用 `StringComparer.Ordinal`，关闭时保持原顺序，不修改用户设置。
- 分别记录模型声明的 `schema_fingerprint` 和实际 `编号→字段名` 表的 `net_table_fingerprint`，同时记录缺失模型数、唯一字段数、实际及预期位宽。
- 必需补丁保护真实 `SavedProperties.Serialize(PacketWriter)` / `Deserialize(PacketReader)`。初始化未完成、初始化失败或冻结后的映射/位宽改变时，在原生读写之前抛出异常并记录 `saved properties network encoding stopped`。失败状态锁定，不在局中重新编号；重复初始化仅检查冻结表。
- 适配仅针对当前 v0.107.1 的实际私有表，没有修改 RitsuLib 或 BaseLib 发布包。未来运行时缺少该接口时明确失败，不能推断新版本布局。

人格发牌命令、选择上下文、计数、冷却、内容 ID、存档字段、价格奖励及玩家文案均未改动。编码格式继续使用游戏原生序列化器。本修复检查共享字段表，影响当前变体的持久化字段网络读写；没有增加另一份权威游戏状态，也不推进玩法随机流。

## 本轮受影响文件及职责

本轮局部文件树如下；上一轮筹码商店文件和职责见[原交付记录](../delivery.md)，该记录中的 0.6.92 产物信息保留为历史证据。

```text
Scripts/
├─ MainFile.cs
├─ SavedPropertyCacheBootstrap.cs
└─ SavedPropertyNetIdTable.cs + .cs.uid
ReAstralPartyCardCode/Patches/
├─ GameplayPatchRegistry.cs
└─ SavedPropertyNetworkEncodingGuardPatch.cs + .cs.uid
ReAstralPartyMod.json
doc/tasks/astral-relic-store-multiplayer-sync/
├─ delivery.md                         # 增加本轮续项链接。
└─ first-combat-divergence/delivery.md
_build_out/test-artifacts/astral-relic-store-multiplayer-sync/first-combat-divergence/
├─ CheckSavedPropertyNetworkEncoding.ps1
├─ tests/Godot/{Harness.cs, OpeningCardChecks.cs}
├─ installation.json、verification.json
├─ evidence/                           # 本机历史证据，Git 忽略。
└─ latest/                             # 后续测试运行时生成的日志。
```

| 文件 | 职责 |
| --- | --- |
| Scripts/MainFile.cs | 将早期诊断注册替换为最终模型 ID 初始化事件订阅，保留现有注册顺序。 |
| Scripts/SavedPropertyCacheBootstrap.cs | 补齐模型缓存、冻结最终表、分别记录两类指纹、锁定编码失败。 |
| Scripts/SavedPropertyNetIdTable.cs | 当前版本正反向编号表与位宽适配、排序状态读取、SHA256 和冻结一致性检查。 |
| Patches/SavedPropertyNetworkEncodingGuardPatch.cs | 原生网络读写前的必需保护入口，错误传播给当前调用方。 |
| Patches/GameplayPatchRegistry.cs | 注册新保护补丁，保留已添加的筹码商店补丁。 |
| 两个新增 .cs.uid | Godot 自动生成的稳定脚本资源关联。 |
| ReAstralPartyMod.json | 发布版本 0.6.92 → 0.6.93，本轮只主动递增一次。 |
| _build_out/test-artifacts/astral-relic-store-multiplayer-sync/first-combat-divergence/CheckSavedPropertyNetworkEncoding.ps1 | 独立进程运行真实引擎及生产编码链；汇总跨进程字段表并清理隔离目录。 |
| tests/Godot/Harness.cs | 复现旧截断，核对所有字段往返、晚注册、重复初始化、异常拒绝及人格保存值。 |
| tests/Godot/OpeningCardChecks.cs | 队友以新遗物实例从网络数据恢复后，调用现有发牌 Hook 和真实命令，核对双方手牌及冷却附魔。 |
| 本轮三个记录文件及 ../../../../_build_out/test-artifacts/astral-relic-store-multiplayer-sync/first-combat-divergence/evidence/ | 交付范围、分层验证、完整安装备份与可复查的日志/哈希证据。 |
| 父目录 delivery.md | 增加本次首战编码修复链接，保留筹码商店历史记录。 |

新建及明显扩展的手写代码均少于 500 行。职责分别位于现有启动诊断、补丁入口和专项测试中。没有修改两个人格模型、发牌基类或本地化。

构建产生并安装的完整包共有 9 个文件：根 loader DLL、根 JSON、根变体索引，以及两个变体各自的 DLL、PCK、`compat-target.txt`。其中 loader、根 JSON、根索引、0.107.1 DLL/PCK 共 5 个文件哈希改变；0.107.1 目标文本及 0.111.0 的 3 个文件哈希保持原值。没有修改 uploader 的 8 个文件。

## 实际执行的验证

专项入口：`pwsh -NoProfile -File _build_out/test-artifacts/astral-relic-store-multiplayer-sync/first-combat-divergence/CheckSavedPropertyNetworkEncoding.ps1`。筹码商店回归入口：`pwsh -NoProfile -File _build_out/test-artifacts/astral-relic-store-multiplayer-sync/CheckAstralRelicStoreSync.ps1`。没有运行无关测试，也没有启动游戏双人实例。

| 层级 | 结果及实际范围 |
| --- | --- |
| 静态检查 | `git diff --check` 通过，skill 副本为 `Skill mirrors match.`；检查保护补丁注册、生命周期、原生正反映射、失败锁定、文件职责及玩法/文案未改。见 [static.txt](../../../../_build_out/test-artifacts/astral-relic-store-multiplayer-sync/first-combat-divergence/evidence/static.txt)。 |
| 原生编码专项 | **10 个独立 Godot 进程、5336 个断言通过**。大量断言是逐字段往返与映射检查，不是 5336 个场景。旧 7 位截断和队友开场标记丢失得到复现；修复后高编号完整往返。见 [checks.txt](../../../../_build_out/test-artifacts/astral-relic-store-multiplayer-sync/first-combat-divergence/evidence/checks.txt)。 |
| 不同注册顺序 | sorted-forward、sorted-reverse、late-registration 三个独立进程最终完整映射、位宽和指纹相同。late-registration 由生产 bootstrap 实际补齐 222 个模型，`missing_types=0`。关闭排序的进程保留原顺序。 |
| 失败与重复初始化 | 初始化前、初始化失败、冻结后新增、重排、逆表变更及位宽变更均在 `BitPosition=0` 拒绝读写。重复初始化不重新编号，失败后不能借重复初始化恢复编码。异常场景日志中的 ERROR 是故意触发保护；四个正常场景没有 ERROR。 |
| 人格恢复与发牌 | 史莱姆露露异格、老板娘的计数和开场标记往返保持原值，老板娘商店访问数也保留。两个独立双人战斗状态中，队友使用网络数据恢复的新遗物实例，双方均得到应有技能，冷却附魔及最终手牌内容一致。使用 `ThrowingPlayerChoiceContext` 的隔离命令检查，没有测试 ENet 传输或实际 checksum。 |
| 筹码商店回归 | **42 项协议检查、68 项隔离 Godot 检查通过**，保留旧任务实现。见 [store-regression.txt](../../../../_build_out/test-artifacts/astral-relic-store-multiplayer-sync/first-combat-divergence/evidence/store-regression.txt)。 |
| 编译与资源导出 | 主项目和 loader 均为 0 警告、0 错误，PCK 的 11 项必需资源检查通过。见 [build.txt](../../../../_build_out/test-artifacts/astral-relic-store-multiplayer-sync/first-combat-divergence/evidence/build.txt)。 |
| 完整包校验 | `BuildModBundle.ps1 -ValidateOnly` 成功，索引及变体选择检查通过。见 [bundle-validation.txt](../../../../_build_out/test-artifacts/astral-relic-store-multiplayer-sync/first-combat-divergence/evidence/bundle-validation.txt)。 |
| 安装 | 备份后同步全部 9 个文件，逐项源包、安装和备份哈希校验通过；根 manifest 为 0.6.93，索引及 compat-target 匹配，8 个其他文件未变。见 [installation.json](../../../../_build_out/test-artifacts/astral-relic-store-multiplayer-sync/first-combat-divergence/installation.json)。 |
| 运行时日志与双人实机 | 只有旧版用户日志和本轮隔离引擎日志；没有安装后真实双人运行日志。首战 checksum、真实手牌、读档、重连及筹码商店入房/购买/退出尚未验收。 |

各进程断言数为：sorted-forward 887、sorted-reverse 878、late-registration 875、unsorted 878、early-write 11、init-failure 11；mutation-add、mutation-reorder、mutation-reverse、mutation-width 各 449。

隔离表包含测试夹具，共 **430 个唯一字段、9 位**。模型属性统计 783 含继承重复，不能当作唯一网络字段数。隔离表 SHA256 为 `F6C53537F8B11496C1B68FEF9330376C10ED4FA3A01370F8814E690E8EF3CCAF`，模型声明指纹为 `E6DB5F7ECD2E472733FF7CBD1BA1B982E1420CE7F9E94E0B4A0BCB2D9A3DF7E1`，完整映射见 [final-net-table.json](../../../../_build_out/test-artifacts/astral-relic-store-multiplayer-sync/first-combat-divergence/evidence/final-net-table.json)。**实机启用其他模组时字段数量和表指纹可以不同，应比较两端之间是否一致，不要求等于测试夹具指纹。**

构建过程有两处工具问题，均有记录：旧 Windows PowerShell 读取 UTF-8 中文常量失败，发生于版本递增之前；改用 pwsh 后编译导出成功，但旧变体与 BetaDist 同路径导致自复制错误。随后使用 `-ValidateOnly -BetaDist B:\Documents\re-astral-party-mod\_build_out\ReAstralPartyMod\lib\0.111.0` 完成完整索引生成与校验，没有再编译或递增版本。没有修改通用构建脚本。

## 安装产物

安装路径：`D:\Steam\steamapps\common\Slay the Spire 2\mods\ReAstralPartyMod`。

备份路径：`B:\Documents\re-astral-party-mod\_build_out\install-backups\20261108-224558-saved-property-encoding\ReAstralPartyMod`。

| 产物 | SHA256 |
| --- | --- |
| 根 loader DLL | `49D237C9D419DB16FEEE66C64A1E53718D32ABA89F6893FF45FD06BAA754A599` |
| 根 manifest JSON | `B528E06BCC03AC7E0956642BB52FE9803FA5EF2F5E5252ABCD6E1935D11161AC` |
| 根变体索引 | `893CF7A8BBBF87C77C398C0579DE5C658656C466AE5366693E141ADC88EED5AB` |
| 0.107.1 DLL | `B65A93097A6A753CB72AC34C531D4D235D257641906F0DFD9B7A71847098D152` |
| 0.107.1 PCK | `2A6BFE13900C9ED357013911A5713442098B828DD0D9093B47C0286D1DD1DCDD` |
| 保留的 0.111.0 DLL | `0F11C2870311D2E950D95523148CAB4D71A66959C628D3B4CCA344DBA1EF4CE3` |
| 保留的 0.111.0 PCK | `8D50929BB6B38C18F5CDD24B4FD03BF1CF2212935A1823A56A8A82CC13102933` |

测试引用的 `.godot/mono/temp/bin/Debug/ReAstralPartyMod.dll` 与安装的 0.107.1 DLL 哈希一致。发布版本来自根 manifest；项目沿用 `GenerateAssemblyInfo=false`，loader 和业务 DLL 的 FileVersion/ProductVersion 仍为既有 `0.0.0.0`，没有将其误报为内嵌 0.6.93。**0.111.0 保留原产物，没有包含此次编码修复，也没有重新构建。**

## 用户双人最小验收

1. 完全退出并重新启动两端，使用相同的完整 0.6.93 包和前置/其他模组组合。继续使用用户提供的 `launch_opengl-main.bat` / `launch_opengl-side.bat` 启动方式。
2. 分别找到 `saved properties final cache`：`missing_types=0`，`net_id_bits` 等于 `expected_net_id_bits`；两端 `schema_fingerprint`、唯一字段数量、位宽和 `net_table_fingerprint` 应一致。不要要求表指纹等于隔离测试的 F6C5… 值。
3. 双人新开局选择史莱姆露露异格与老板娘，进入第一战。核对双方均能看到两位玩家应有的开场技能及冷却附魔，`After player turn start` 的 checksum 一致，没有 `StateDivergence`。
4. 补测读档和断线重连，核对人格计数、开场标记、手牌与 checksum。保留两端完整日志；若出现 `saved properties network encoding stopped`，按日志首个异常定位，不继续该局。
5. 首战通过后继续筹码商店：两端图标及事件 ID 相同，第二幕开场保留且商店顺延，秘境/临时地图/开关关闭遵守原规则，购买后金币和遗物相同，退出事件后 checksum 一致，同幕再次访问与读档重连一致。

实机结果由用户执行并补充；本交付没有宣称首战或筹码商店联机问题彻底解决。
