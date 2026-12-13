# 交付与验证

## 先确定范围

- 只查原因保持只读。技能、文档或 ignore 的独立修改不构建游戏、不递增版本。仅编译、隔离验证、只导出或不安装等要求按用户边界执行。
- 交给用户测试的内容或修复默认走完整构建、导出和 `mods` 安装。先确认敏感操作的授权，已有明确授权就继续。已验证且匹配当前源码的完整包可以直接补安装，不重复构建和升版。
- 本机从 B 盘实际项目执行构建、Godot 和测试，缓存、日志、备份、`obj`、`bin` 和 PCK 也放 B 盘。先读当前 `ReAstralPartyMod.csproj` 和对应脚本。确认实际 `Sts2Dir`、游戏引用、前置变体、输出根与目标目录。

## 构建和导出

先区分用户要测试的游戏版本与项目默认目标。向本机游戏交付前，核实安装目录的 `release_info.json`、`sts2.dll` 的 commit、实际构建参数及前置兼容标记。版本或引用不匹配时停在预检，报告差异并确认适配范围，避免先升版或用目录改名代替适配。用户指定的历史目标可使用独立且版本匹配的引用完成隔离验证。

1. 对照 [依赖路径](../../sts2-ritsulib-modding/references/source-map.md#实际依赖)、`GameCompatTarget`、`RitsuLibCompatTarget` 和 `tools/BuildModBundle.ps1` 的 `Assert-BuildTarget`。只验证引用时用 `-ValidateBuildTargetOnly`，显式传实际游戏及前置目标和对应路径。只检查已有包用 `-ValidateOnly` 并指定同一输出根和目标集合。这两个模式互斥，均不升版。
2. 默认只含当前目标。预先检查暂存 `lib` 和索引，遇到未经指定的旧变体，保留原目录，停止向该目录升版和打包。当前脚本已支持 `-BundleOutputDir`，直接指向新的 B 盘隔离目录。不得删除、恢复或混入遗留变体。仅在明确要求时用 `-AdditionalVariantDirs` 纳入已核验的变体，或用 `-BuildStable111` 与相应 `-StableSts2DataDir`、`-StableSts2ReleaseInfoPath` 构建受支持的旧版。说明哪些目标确实包含本次代码。
3. 每次产品构建只主动递增一次 `ReAstralPartyMod.json` 补丁版本。完整 `tools/BuildModBundle.ps1` 通过预检后自己升版，随后构建业务和 loader，无需提前手改。仅在本次已经完成升版时才用 `-SkipVersionIncrement`。独立执行 `dotnet build ReAstralPartyMod.csproj` 前则按仓库规则手动递增一次。失败后先核对实际版本和完整首错。
4. `RunPckExport=false` 只控制导出，`StageCurrentVariant` 仍会写入 DLL、兼容标记和 manifest。需要隔离时确认 `ModOutputDir`、中间目录和各个目标的副作用。默认 `_build_out/ReAstralPartyMod` 是暂存区。单次 `dotnet build` 没有完成 loader、变体索引或游戏安装。
5. 分别核实 `ValidateResourceManifest.ps1` 的项目清单、`ExportModPck.ps1` 的退出码与新临时 PCK、`ValidateExportResources.ps1` 校验和最终替换。旧 PCK、空的 `$LASTEXITCODE` 或文本检索不能证明本次导出成功。失败先读 `_build_out/bundle-logs/` 对应完整日志，区分业务编译、资源导出、loader 和校验阶段。

## 安装和验收

核对根 loader `ReAstralPartyMod.dll`、根 `ReAstralPartyMod.json`、`re-astral-party-variants.manifest` 及各 `lib/<目标>/` 下业务 DLL、PCK、`compat-target.txt`。根目录不放 PCK。索引里的 `dllSha256`、`pckSha256` 必须与对应文件相符。不得手工拼包或改写索引来绕过失败。

以下示例适用于**版本匹配且已获授权**的当前单目标交付。使用 PowerShell 7，将 `$bundle` 设为新的隔离输出绝对路径，`$gameMods` 设为已核实的游戏 `mods` 目录绝对路径。每步失败即停。

```powershell
$ErrorActionPreference = 'Stop'
.\tools\BuildModBundle.ps1 -BundleOutputDir $bundle
.\tools\BuildModBundle.ps1 -ValidateOnly -BundleOutputDir $bundle
$target = Join-Path $gameMods 'ReAstralPartyMod'
.\tools\InstallModBundle.ps1 -CurrentTargetOnly -BundleDir $bundle -TargetDir $target
```

- 单目标安装必须显式使用 `-CurrentTargetOnly`，只接受项目声明的当前游戏目标。旧安装目录中未选变体保持原字节，不会被写入本次单目标索引。省略此开关时要求同时包含 `0.111.1` 和项目声明的 `GameCompatTarget`。仅在明确要求用 `0.115.0` 替换 `0.114.0` 时，双目标安装可指定 `-Replace114`，先校验旧索引、标记和备份。RitsuLib 的前置分包由其自身索引选择，不能跟随本 Mod 的退役目标清理。先检查当前脚本的实际限制，不因安装要求自行扩大目标范围。
- 安装前备份整个现有目录并验证原文件，保留 `.sts2-workshop-uploader` 和其他用户文件。检查 `_build_out/install-backups/` 和 `_build_out/install-receipts/` 或显式指定的输出位置。逐项比对暂存包、索引与实际游戏目录的版本、目标、文件集合和 SHA256。报告路径、备份、版本和校验结果。
- 安装哈希只证明部署。实际加载需要对应版本的新日志。单机画面、双人开局、保存恢复和 checksum 各自使用对应证据。缺少证据时说明最小待测场景。参见 [漏安装与交付复盘](../../sts2-ritsulib-modding/references/cases-delivery.md)。

## 任务文档归档

- 本机任务清单、交付、验证和复查记录放 `doc/tasks/<任务名>/`，后续复用同一目录。保留通用指南、`doc/tests` 及用户文件。移动记录时修正引用和相对链接。
- 用 `git ls-files -- doc/tasks` 区分已跟踪文档。新增本机记录应命中根 `.gitignore` 的 `/doc/tasks/`，逐项用 `git check-ignore -v -- <实际文件>` 和 `git ls-files --others --exclude-standard -- doc/tasks` 核验。不得未经授权解除跟踪、忽略所有 Markdown 或隐藏生产文件。只有要求提交正式文档时才针对性处理放行。
- 用户要求集中归档临时测试资料时，盘点日志、TXT、测试与替身源码、脚本、项目、JSON、运行记录和测试 `bin/obj`，放 `_build_out/test-artifacts/<任务名>/`。保留原始路径、SHA256 及历史产物，核对脚本入口、项目引用和后续输出。正式测试、生产代码、注册和 `.uid` 不随临时材料转移。
- 归档 `.cs` 需检查主项目实际 `Compile` 项及生产文件是否仍被包含。`.gitignore` 和 `.gdignore` 不控制 MSBuild。备份源码可用 `.cs.snapshot` 或已排除目录。整理后检查哈希、Git 文件清单及未忽略项，不重新构建或改动安装包。

## 技能维护

1. 从仓库 `skills/` 修改两份技能。入口只保留共有规则和任务路径。专题只写会改变判断的细节。新增经验按 [账本索引](../../sts2-ritsulib-modding/references/experience-ledger.md) 分类，保留原始证据。移动文件先查相对链接及 `ReAstralPartyMod.csproj` 的显式 `Content` 引用。
2. 用 `skill-creator` 的 `scripts/quick_validate.py` 分别检查两份技能。从仓库根运行 `python -B -X utf8 skills/check-skill-links.py` 核对入口、专题链接和锚点。另检查 YAML 与真实任务检索，修改的脚本需执行匹配验证。只做技能维护时无需构建或安装游戏。
3. 脚本默认读取 `CODEX_HOME` 或用户目录的 `.codex`，只写入变动文件，也会删除仅存在于镜像的文件。同步前先检查两份安装副本有无独立修改或额外文件，避免覆盖其他工作树的演进。确认范围后从仓库运行 `./skills/sync-codex-skills.ps1`，再运行 `./skills/sync-codex-skills.ps1 -Check`。可用 `-InstalledRoot` 指定 B 盘隔离镜像做预检。修改后及提交前核对 `git diff --check`、新文件和实际安装副本。
