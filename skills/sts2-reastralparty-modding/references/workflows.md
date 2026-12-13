# 内容制作与问题定位

## 内容与三语

1. 从需求中的名称或 key 在 `ReAstralPartyMod/localization/{zhs,eng,jpn}` 反查真实 entry。代码在 `ReAstralPartyCardCode/`。新增成套人格或异格时同时看遗物、对应卡牌、能力、获取路径和共享观察者。先对照同一内容族的正常实例，再确定注册池和品质。
2. 对照 `RegisterRelic`、`StableEntryStem`、`RelicId`、`CardId`、`PowerId` 以及图标和立绘的 `IconBasePath`、`PortraitBasePath`、`FrameBasePath`、`ResolveIconPath()`。优先保留默认命名链，确认必须覆写时检查整套内容和旧存档。只改升级上限时先查 `MaxUpgradeLevel`。
3. 区分 `GetRawText: Key ... not found` 和 `Localization formatting error`。前者检查 entry、table、locale，后者逐个比对模板和注值。三语核对 `title`、`description`、`smartDescription`、`remoteDescription`、`flavor`、`stats_*`、`select_prompt` 中适用的键。能力追到 `Description`、`SmartDescriptionLocKey`、`GetDescriptionLocKey()` 和 `GetSmartDescriptionLocKey()`。动态 `smartDescription` 要确认当前 UI 路径有注值，模型无 Owner 时也能安全预览。
4. 命名效果需要真实悬浮提示，按 `PersonHannaTono.ExtraHoverTips` 对照 `HoverTipFactory` 和 `ToHoverTips()`。注册与刷新额外角标前先读 [角标流程与教程](../../sts2-ritsulib-modding/references/workflows.md#额外角标)，可对照 `TokenPurpleFlashlightStronglight`、`TokenGoldFlashlightFlashburst`。两者阈值单独核对。
5. 隐藏 beta 立绘检查本机显示设置、实际 `_beta` 文件与卡牌路径覆写。若有本次对应日志，再交叉核实。词义查询按需搜索 [中英文术语表](bilingual-glossary-template.md)，最终以用户要求和当前模型为准。

## 玩家可见描述

- 先看同类、同品质实例。人格遗物额外核对同类句式、分行和信息密度。品质固定为蓝色 `common` 普通、紫色 `uncommon` 罕见、金色 `rare` 稀有。
- 用户指定的玩家原句、对象、数字、时机、条件、效果顺序、标签和排版逐字保留。分开的效果句用显式 `\n`。不擅加解释、隐藏条件、例子或服务项目。只有明确要求改写时才改措辞，无法从现有证据消除的语义歧义交还用户。
- 本仓库的遗物描述有专门配色。效果和机制词用 `[gold]...[/gold]`，数值用 `[blue]...[/blue]`，不用 `[green]` 或 `[red]` 替代。保留变量、图标和条件模板。模型描述不重复 UI 自动生成的关键词或悬浮文本。
- 确实周期发放实体技能牌的人格沿用 `· 每[blue]X[/blue]回合开始时，将[blue]1[/blue]张[gold]XX[/gold]加入手中。`。翻译时保留回合开始、数量、技能牌名和显式换行。先按 [冷却分支](timing-map.md#冷却人格) 确认是否发牌。
- 新人格技能牌默认同时具备唯一与冷却附魔。`CanonicalKeywords` 包含 `AstralKeywords.AstralUnique`，`ShouldAutoApplyCooldownEnchantment` 返回 `true`。仅按用户明确要求取消，已有特例保持原行为。实际入手还要检查 `AstralPartyCardModel.EnsureCooldownEnchantment` 对保留与消耗的处理。
- 交付前核对三语、README 和提取数据残留。文案修正不改变机制。逐语言运行 `tools/ValidateLocalization.ps1 -LocalizationDir <语言目录>`，另行核对占位符、颜色、效果和换行。默认构建的中文检查只覆盖 `zhs`。

## 取证与联机

### 先确定本次证据

- 有日志时按同一事件、时间和加载版本对齐 Host/Client。只读该批材料及本轮受控复现输出。提供的是日志目录时，可从其中 `saves/mod_data/DevMode/instances/*/session.log` 和 `godot*.log` 定位第一个直接异常。独立批次分开分析。
- 明确无日志时直接追生产源码、当前依赖和同类实现，不索要旧日志。写清已证实的差异、推断和最小复现。用户已确认的人格或具体需求沿用原称谓，米米β与鼠鼠β分别追踪。
- 启动红字按 loader 和索引、manifest 和依赖、实际初始化、补丁注册、业务执行分段。对照 [真实入口](../../sts2-ritsulib-modding/references/project-patterns.md#reastralparty)。区分可选兼容补丁失败和主链中断。签名、Harmony 参数名或 `Hook.AfterTurnEnd` 等目标变化要以配套 DLL/XML 为准。

### 卡死与状态分歧

1. 找到最早的直接异常或首个 `StateDivergence`，对齐 checksum ID、执行阶段、玩家与两端首个不同的状态或 RNG 计数。调用栈和计数差异只能缩小范围，不能单独证明某个模型触发了错误。
2. 从 Hook 追到命令、`PowerCmdCompat` 等适配层、真实选择上下文、同步动作与最终持有实例。逐端核实触发和应用次数。涉及权限时明确 Host、Singleplayer、Client、Replay 各自分支。已由原生同步动作驱动的命令保留原执行范围。
3. 在 `AfterPlayerTurnStart`、`BeforeCombatStart`、`AfterCombatEnd` 等入口遍历玩家、敌人、遗物或能力时，先稳定排序并取必要快照，再发可能改集合的 `CreatureCmd`、`PowerCmd`、`RelicCmd`。保留既有随机源、目标顺序和事件序号。检查重复、取消、断开与重进。
4. 持久化先查 `Scripts/SavedPropertyGovernance.cs` 和实际支持类型。命令能收 `decimal` 不能证明字段能保存。出现 `unsupported_type` 后沿同类内容族复查。首战分歧另查最终正反表、指纹及网络位宽，按 [联机编码案例](../../sts2-ritsulib-modding/references/cases-network.md) 核对局前排序例外、冻结条件和 Replay。禁止局中重编号。

### 修复与复测

只读任务到取证结论为止。允许修复且根因确认后先做最窄生产修正，再针对风险补验证。夹具或脚本首次失败先保留原始命令、输出和退出码，读完整首错并修正当前入口。避免用第二套脚手架取代已确认的修复。用户催促时停止外围探索，继续推进原目标。若明确要求跳过测试，停止可选测试，按已授权范围完成交付并标注未测项。
