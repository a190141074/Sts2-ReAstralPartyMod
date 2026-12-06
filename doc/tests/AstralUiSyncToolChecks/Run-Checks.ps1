# 用途：只验证 AstralUI 同步清单、双向映射及覆盖保护，不构建或安装游戏模组。
param([string]$RepositoryRoot = (Split-Path -Parent (Split-Path -Parent (Split-Path -Parent $PSScriptRoot))))
$ErrorActionPreference = 'Stop'
$testRoot = Join-Path $RepositoryRoot ('_build_out/test-artifacts/astral-ui/sync-tool-' + [Guid]::NewGuid().ToString('N'))
$hostFixture = Join-Path $testRoot 'host'
$uiFixture = Join-Path $testRoot 'ui'
$script:checks = 0
$encoding = New-Object Text.UTF8Encoding($false)

function Assert([bool]$Condition, [string]$Label) {
    if (-not $Condition) { throw "FAIL $Label" }
    $script:checks++
    Write-Output "PASS $Label"
}
function Write-Fixture([string]$Root, [string]$Relative, [string]$Text) {
    $path = Join-Path $Root $Relative
    [IO.Directory]::CreateDirectory((Split-Path -Parent $path)) | Out-Null
    [IO.File]::WriteAllText($path, $Text, $encoding)
}
function Hash([string]$Path) { return (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash }
function Run-Sync([string]$Direction = 'Host', [switch]$Check, [switch]$MustFail) {
    $caught = $null
    try { & (Join-Path $hostFixture 'tools/SyncAstralUI.ps1') -HostRoot $hostFixture -AstralUiRoot $uiFixture -Source $Direction -Check:$Check }
    catch { $caught = $_ }
    if ($MustFail) { Assert ($null -ne $caught) '预期的差异或覆盖冲突被拒绝'; return }
    if ($null -ne $caught) { throw $caught }
}

Write-Fixture $hostFixture '.gitignore' "_build_out/`n"
Write-Fixture $uiFixture '.gitignore' "_build_out/`n"
Write-Fixture $hostFixture 'ReAstralPartyMod.csproj' '<Project />'
foreach ($root in @($hostFixture, $uiFixture)) {
    & git -C $root init --quiet
    if ($LASTEXITCODE -ne 0) { throw '测试仓库创建失败。' }
    & git -C $root config user.name 'AstralUI Sync Checks'
    & git -C $root config user.email 'sync-checks@example.invalid'
    & git -C $root config core.autocrlf false
}
$code = @'
namespace ReAstralPartyMod.ReAstralPartyCardCode.Screens.LobbyCharacterSelect;
internal static class Example { const string Owner = "ReAstralPartyMod"; const string Root = "res://ReAstralPartyMod/images/ui/lobby_character/"; const string Node = "ReAstralPartyMod_View"; const string Key = "RE_ASTRAL_PARTY_MOD_SETTINGS.lobby_character.info"; }
'@
foreach ($relative in @('Screens/LobbyCharacterSelect/Example.cs', 'Settings/LobbyPortraitCropExample.cs',
    'Online/LobbyPortraitCropExample.cs', 'Patches/LobbyCharacterSelectPatch.cs')) {
    Write-Fixture $hostFixture ('ReAstralPartyCardCode/' + $relative) $code
}
Write-Fixture $hostFixture 'ReAstralPartyCardCode/Screens/LobbyCharacterSelect/Example.cs.uid' 'DO_NOT_COPY_UID'
Write-Fixture $hostFixture 'ReAstralPartyMod/images/ui/lobby_character/example.png.import' 'DO_NOT_COPY_IMPORT'
Write-Fixture $hostFixture '.godot/imported/example.ctex' 'DO_NOT_COPY_CACHE'
Write-Fixture $hostFixture 'ReAstralPartyMod/images/ui/lobby_character/example.png' 'EXACT_IMAGE_BYTES'
Write-Fixture $hostFixture 'ReAstralPartyMod/fonts/荆南波波黑-Bold.ttf' 'EXACT_FONT_BYTES'
foreach ($language in @('zhs', 'eng', 'jpn')) {
    Write-Fixture $hostFixture ('ReAstralPartyMod/localization/' + $language + '/settings_ui.json') '{"RE_ASTRAL_PARTY_MOD_SETTINGS.lobby_character.info":"角色介绍","RE_ASTRAL_PARTY_MOD_SETTINGS.other":"宿主专有"}'
}
foreach ($name in @('SyncAstralUI.ps1', 'astral-ui-sync.json')) {
    $destination = Join-Path $hostFixture ('tools/' + $name)
    [IO.Directory]::CreateDirectory((Split-Path -Parent $destination)) | Out-Null
    Copy-Item -LiteralPath (Join-Path $RepositoryRoot ('tools/' + $name)) -Destination $destination
}
& git -C $hostFixture add --all
& git -C $hostFixture commit --quiet -m 'test(sync): 新增同步测试基线'
& git -C $uiFixture add --all
& git -C $uiFixture commit --quiet -m 'test(sync): 新增同步测试基线'
$before = @(Get-ChildItem -LiteralPath $uiFixture -Recurse -Force -File).Count
Run-Sync -Check -MustFail
Assert (@(Get-ChildItem -LiteralPath $uiFixture -Recurse -Force -File).Count -eq $before) '只读差异检查不创建任何文件'
Run-Sync
Run-Sync -Check
$uiCodePath = Join-Path $uiFixture 'AstralUICode/Screens/LobbyCharacterSelect/Example.cs'
$mapped = [IO.File]::ReadAllText($uiCodePath)
Assert ($mapped.Contains('namespace AstralUI.AstralUICode.') -and $mapped.Contains('res://AstralUI/') -and
    $mapped.Contains('AstralUI_View') -and $mapped.Contains('ASTRAL_UI_SETTINGS.lobby_character.info')) '代码命名、资源、节点与文案映射一致'
Assert ($mapped.Contains('Owner = "ReAstralPartyMod"')) '固定存储及共存标识保持不变'
Assert ((Hash (Join-Path $hostFixture 'ReAstralPartyMod/images/ui/lobby_character/example.png')) -eq
    (Hash (Join-Path $uiFixture 'AstralUI/images/ui/lobby_character/example.png'))) '图像字节原样同步'
Assert ((Hash (Join-Path $hostFixture 'ReAstralPartyMod/fonts/荆南波波黑-Bold.ttf')) -eq
    (Hash (Join-Path $uiFixture 'AstralUI/fonts/荆南波波黑-Bold.ttf'))) '字体字节原样同步'
Assert (-not (Test-Path -LiteralPath ($uiCodePath + '.uid')) -and
    -not (Test-Path -LiteralPath (Join-Path $uiFixture 'AstralUI/images/ui/lobby_character/example.png.import')) -and
    -not (Test-Path -LiteralPath (Join-Path $uiFixture '.godot'))) '不复制 UID、导入记录和 Godot 缓存'
$uiLocalePath = Join-Path $uiFixture 'AstralUI/localization/zhs/settings_ui.json'
$uiLocale = [IO.File]::ReadAllText($uiLocalePath) | ConvertFrom-Json
Assert (@($uiLocale.PSObject.Properties).Count -eq 1 -and
    $uiLocale.'ASTRAL_UI_SETTINGS.lobby_character.info' -eq '角色介绍') '独立模组只带准备界面文案'
$statePath = Join-Path $uiFixture '_build_out/astral-ui-sync/state.json'
& git -C $uiFixture check-ignore --quiet -- '_build_out/astral-ui-sync/state.json'
Assert ($LASTEXITCODE -eq 0) '同步状态位于忽略的本机目录'
$stateHash = Hash $statePath
[IO.File]::WriteAllText($uiCodePath, $mapped.Replace("`n", "`r`n"), (New-Object Text.UTF8Encoding($true)))
Run-Sync -Check
Assert ((Hash $statePath) -eq $stateHash) '语义检查忽略 BOM 和换行差异且不修改状态'
[IO.File]::WriteAllText($uiCodePath, $mapped + "`n// 独立模组新增说明。", $encoding)
Run-Sync -Direction AstralUI
Assert ([IO.File]::ReadAllText((Join-Path $hostFixture 'ReAstralPartyCardCode/Screens/LobbyCharacterSelect/Example.cs')).Contains('// 独立模组新增说明。')) '反向同步可更新干净宿主文件'
$hostLocalePath = Join-Path $hostFixture 'ReAstralPartyMod/localization/zhs/settings_ui.json'
Write-Fixture $uiFixture 'AstralUI/localization/zhs/settings_ui.json' '{"ASTRAL_UI_SETTINGS.lobby_character.info":"新介绍","ASTRAL_UI_SETTINGS.private":"独立专有"}'
Run-Sync -Direction AstralUI
$hostLocale = [IO.File]::ReadAllText($hostLocalePath) | ConvertFrom-Json
Assert ($hostLocale.'RE_ASTRAL_PARTY_MOD_SETTINGS.other' -eq '宿主专有' -and
    $hostLocale.'RE_ASTRAL_PARTY_MOD_SETTINGS.lobby_character.info' -eq '新介绍' -and
    $null -eq $hostLocale.'ASTRAL_UI_SETTINGS.private') '反向本地化保留宿主其他键且不引入独立专有键'
Run-Sync -Direction AstralUI -Check
$hostCodePath = Join-Path $hostFixture 'ReAstralPartyCardCode/Screens/LobbyCharacterSelect/Example.cs'
[IO.File]::AppendAllText($hostCodePath, "`n// 宿主人工编辑。", $encoding)
$manualHash = Hash $hostCodePath
Run-Sync -Direction AstralUI -MustFail
Assert ((Hash $hostCodePath) -eq $manualHash) '人工未提交差异拒绝覆盖'
& git -C $hostFixture add -- 'ReAstralPartyCardCode/Screens/LobbyCharacterSelect/Example.cs'
$stagedBefore = (& git -C $hostFixture rev-parse ':ReAstralPartyCardCode/Screens/LobbyCharacterSelect/Example.cs')
Run-Sync -Direction AstralUI -MustFail
Assert ((& git -C $hostFixture rev-parse ':ReAstralPartyCardCode/Screens/LobbyCharacterSelect/Example.cs') -eq $stagedBefore -and
    (Hash $hostCodePath) -eq $manualHash) '暂存内容及对应工作文件均不覆盖'
Write-Fixture $hostFixture 'ReAstralPartyCardCode/Screens/LobbyCharacterSelect/AddedAfterFirstSync.cs' $code
& git -C $uiFixture add --all
& git -C $uiFixture commit --quiet -m 'test(sync): 保存双向同步基线'
Run-Sync
Assert (Test-Path -LiteralPath (Join-Path $uiFixture 'AstralUICode/Screens/LobbyCharacterSelect/AddedAfterFirstSync.cs')) '后续新增 UI 源码进入清单'
Write-Output "ASTRAL_UI_SYNC_TOOL_CHECKS_OK checks=$script:checks artifacts=$testRoot"
