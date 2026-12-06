# 用途：只同步清单列出的准备房间代码、原始资源及文案，保留两个项目的独立构建入口。
# 先完成全量预检再写文件；只读检查不创建状态文件，也不覆盖未提交的人工改动。
[CmdletBinding()]
param(
    [ValidateSet('Host', 'AstralUI')][string]$Source = 'Host',
    [string]$HostRoot,
    [string]$AstralUiRoot = 'B:\Documents\AstralModPack\astral-ui',
    [switch]$Check
)

$ErrorActionPreference = 'Stop'
$scriptRoot = Split-Path -Parent $PSScriptRoot
if (-not $PSBoundParameters.ContainsKey('AstralUiRoot') -and
    (Test-Path -LiteralPath (Join-Path $scriptRoot 'AstralUI.json'))) { $AstralUiRoot = $scriptRoot }
if ([string]::IsNullOrWhiteSpace($HostRoot)) {
    $HostRoot = if (Test-Path -LiteralPath (Join-Path $scriptRoot 'ReAstralPartyMod.csproj')) { $scriptRoot }
        else { 'B:\Documents\re-astral-party-mod - beta' }
}
$HostRoot = [IO.Path]::GetFullPath($HostRoot).TrimEnd([char]92, [char]47)
$AstralUiRoot = [IO.Path]::GetFullPath($AstralUiRoot).TrimEnd([char]92, [char]47)
if ($HostRoot -eq $AstralUiRoot) { throw '源项目与目标项目不能是同一目录。' }
$manifestPath = Join-Path $PSScriptRoot 'astral-ui-sync.json'
$manifest = [IO.File]::ReadAllText($manifestPath, [Text.Encoding]::UTF8) | ConvertFrom-Json
if ($manifest.schema -ne 1) { throw '不支持的 AstralUI 同步清单版本。' }
$fromName = if ($Source -eq 'Host') { 'host' } else { 'astralUI' }
$toName = if ($Source -eq 'Host') { 'astralUI' } else { 'host' }
$fromRoot = if ($Source -eq 'Host') { $HostRoot } else { $AstralUiRoot }
$toRoot = if ($Source -eq 'Host') { $AstralUiRoot } else { $HostRoot }
if (-not (Test-Path -LiteralPath $fromRoot -PathType Container)) { throw "源项目目录不存在：$fromRoot" }
$statePath = Join-Path $toRoot '_build_out/astral-ui-sync/state.json'
$priorHashes = @{}
if (Test-Path -LiteralPath $statePath -PathType Leaf) {
    $state = [IO.File]::ReadAllText($statePath, [Text.Encoding]::UTF8) | ConvertFrom-Json
    foreach ($property in $state.files.PSObject.Properties) { $priorHashes[$property.Name] = [string]$property.Value }
}
$plan = New-Object 'System.Collections.Generic.List[object]'
$unexpected = New-Object 'System.Collections.Generic.List[string]'
$utf8 = New-Object Text.UTF8Encoding($false)

function Get-ByteHash([byte[]]$Bytes) {
    $provider = [Security.Cryptography.SHA256]::Create()
    try { return [BitConverter]::ToString($provider.ComputeHash($Bytes)).Replace('-', '').ToLowerInvariant() }
    finally { $provider.Dispose() }
}

# 清单路径必须留在明确的项目目录内，防止清单误写导致越界复制。
function Resolve-ManagedPath([string]$Root, [string]$Relative) {
    if ([IO.Path]::IsPathRooted($Relative)) { throw "清单路径必须是相对路径：$Relative" }
    $full = [IO.Path]::GetFullPath((Join-Path $Root $Relative))
    if (-not $full.StartsWith($Root + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) {
        throw "清单路径越出项目目录：$Relative"
    }
    return $full
}

function Convert-Code([string]$Text) {
    foreach ($mapping in $manifest.transforms) { $Text = $Text.Replace([string]$mapping.$fromName, [string]$mapping.$toName) }
    return $Text.Replace("`r`n", "`n").Replace("`r", "`n")
}

function Add-Change([string]$Relative, [byte[]]$Bytes, [string]$Kind) {
    $destination = Resolve-ManagedPath $toRoot $Relative
    $exists = Test-Path -LiteralPath $destination -PathType Leaf
    $currentHash = if ($exists) { Get-ByteHash ([IO.File]::ReadAllBytes($destination)) } else { '' }
    $desiredHash = Get-ByteHash $Bytes
    $different = $currentHash -ne $desiredHash
    if ($exists -and $Kind -eq 'code') {
        $normalized = [IO.File]::ReadAllText($destination, [Text.Encoding]::UTF8).Replace("`r`n", "`n").Replace("`r", "`n")
        $different = (Get-ByteHash ($utf8.GetBytes($normalized))) -ne $desiredHash
        if (-not $different) { $desiredHash = $currentHash }
    }
    $plan.Add([pscustomobject]@{ Relative=$Relative.Replace('\', '/'); Path=$destination; Bytes=$Bytes; Kind=$Kind;
        Exists=$exists; CurrentHash=$currentHash; DesiredHash=$desiredHash; Changed=$different })
}

function Add-DirectoryRule($Rule, [bool]$Code) {
    $sourceDirectory = Resolve-ManagedPath $fromRoot ([string]$Rule.$fromName)
    if (-not (Test-Path -LiteralPath $sourceDirectory -PathType Container)) { throw "受管源目录缺失：$sourceDirectory" }
    $sourceFiles = @(Get-ChildItem -LiteralPath $sourceDirectory -Filter ([string]$Rule.filter) -File | Sort-Object Name)
    if ($sourceFiles.Count -eq 0) { throw "受管源目录没有匹配文件：$sourceDirectory/$($Rule.filter)" }
    $expected = @{}
    foreach ($file in $sourceFiles) {
        $relative = ([string]$Rule.$toName).TrimEnd('/') + '/' + $file.Name
        $expected[$file.Name] = $true
        $bytes = if ($Code) { $utf8.GetBytes((Convert-Code ([IO.File]::ReadAllText($file.FullName, [Text.Encoding]::UTF8)))) }
            else { [IO.File]::ReadAllBytes($file.FullName) }
        Add-Change $relative $bytes $(if ($Code) { 'code' } else { 'binary' })
    }
    $targetDirectory = Resolve-ManagedPath $toRoot ([string]$Rule.$toName)
    if (Test-Path -LiteralPath $targetDirectory -PathType Container) {
        foreach ($file in Get-ChildItem -LiteralPath $targetDirectory -Filter ([string]$Rule.filter) -File) {
            if (-not $expected.ContainsKey($file.Name)) { $unexpected.Add(([string]$Rule.$toName) + '/' + $file.Name) }
        }
    }
}

# 本地化只替换该 UI 的键，宿主的其他设置项和独立模组的未知键都保持原值。
function Add-LocalizationRule([string]$Language) {
    $rule = $manifest.localization
    $sourcePath = Resolve-ManagedPath $fromRoot (([string]$rule.$fromName) + '/' + $Language + '/' + $rule.file)
    $relative = ([string]$rule.$toName) + '/' + $Language + '/' + $rule.file
    $destination = Resolve-ManagedPath $toRoot $relative
    $fromPrefix = if ($Source -eq 'Host') { [string]$rule.hostPrefix } else { [string]$rule.astralUIPrefix }
    $toPrefix = if ($Source -eq 'Host') { [string]$rule.astralUIPrefix } else { [string]$rule.hostPrefix }
    $sourceData = [IO.File]::ReadAllText($sourcePath, [Text.Encoding]::UTF8) | ConvertFrom-Json
    $targetData = if (Test-Path -LiteralPath $destination -PathType Leaf) {
        [IO.File]::ReadAllText($destination, [Text.Encoding]::UTF8) | ConvertFrom-Json
    } else { New-Object PSObject }
    $values = [ordered]@{}
    $current = @{}
    foreach ($property in $targetData.PSObject.Properties) {
        if ($property.Name.StartsWith($toPrefix, [StringComparison]::Ordinal)) { $current[$property.Name] = $property.Value }
        else { $values[$property.Name] = $property.Value }
    }
    $desired = [ordered]@{}
    foreach ($property in $sourceData.PSObject.Properties) {
        if ($property.Name.StartsWith($fromPrefix, [StringComparison]::Ordinal)) {
            $desired[$toPrefix + $property.Name.Substring($fromPrefix.Length)] = $property.Value
        }
    }
    if ($desired.Count -eq 0) { throw "源本地化没有准备房间文案：$sourcePath" }
    $equal = $current.Count -eq $desired.Count
    foreach ($key in $desired.Keys) {
        if (-not $current.ContainsKey($key) -or ($current[$key] | ConvertTo-Json -Compress -Depth 100) -cne
            ($desired[$key] | ConvertTo-Json -Compress -Depth 100)) { $equal = $false }
        $values[$key] = $desired[$key]
    }
    $bytes = if ($equal -and (Test-Path -LiteralPath $destination -PathType Leaf)) { [IO.File]::ReadAllBytes($destination) }
        else { $utf8.GetBytes((($values | ConvertTo-Json -Depth 100) + "`n")) }
    Add-Change $relative $bytes 'localization'
}

foreach ($rule in $manifest.code) { Add-DirectoryRule $rule $true }
foreach ($rule in $manifest.binary) { Add-DirectoryRule $rule $false }
foreach ($rule in $manifest.files) {
    $sourcePath = Resolve-ManagedPath $fromRoot ([string]$rule.$fromName)
    if (-not (Test-Path -LiteralPath $sourcePath -PathType Leaf)) { throw "受管源文件缺失：$sourcePath" }
    Add-Change ([string]$rule.$toName) ([IO.File]::ReadAllBytes($sourcePath)) 'binary'
}
foreach ($language in $manifest.localization.languages) { Add-LocalizationRule ([string]$language) }
$changes = @($plan | Where-Object Changed)
if ($unexpected.Count -gt 0) {
    throw ("目标存在源项目没有的受管文件；请先确认删除范围，脚本没有删除任何文件：`n" + ($unexpected -join "`n"))
}
if ($Check) {
    if ($changes.Count -gt 0) { throw ("AstralUI 同步检查不一致：`n" + (($changes | ForEach-Object Relative) -join "`n")) }
    Write-Output "ASTRAL_UI_SYNC_CHECK_OK source=$Source files=$($plan.Count)"
    return
}

# 上次由本工具生成且未再编辑的文件可以继续同步，其余未提交差异必须先处理。
$conflicts = New-Object 'System.Collections.Generic.List[string]'
foreach ($change in $changes) {
    if (-not $change.Exists) { continue }
    $hasGit = Test-Path -LiteralPath (Join-Path $toRoot '.git')
    if ($hasGit) {
        & git -C $toRoot diff --cached --quiet -- $change.Relative
        if ($LASTEXITCODE -eq 1) { $conflicts.Add($change.Relative); continue }
        if ($LASTEXITCODE -ne 0) { throw "无法检查目标暂存区：$toRoot" }
    }
    if ($priorHashes.ContainsKey($change.Relative) -and $priorHashes[$change.Relative] -eq $change.CurrentHash) { continue }
    $dirty = $true
    if ($hasGit) {
        $status = @(git -C $toRoot status --porcelain=v1 --untracked-files=all --ignored=matching -- $change.Relative)
        if ($LASTEXITCODE -ne 0) { throw "无法检查目标 Git 状态：$toRoot" }
        $dirty = $status.Count -gt 0
    }
    if ($dirty) { $conflicts.Add($change.Relative) }
}
if ($conflicts.Count -gt 0) { throw ("目标包含未提交的人工差异；未覆盖任何文件：`n" + ($conflicts -join "`n")) }
foreach ($change in $changes) {
    $stillExists = Test-Path -LiteralPath $change.Path -PathType Leaf
    if ($stillExists -ne $change.Exists -or ($stillExists -and
        (Get-ByteHash ([IO.File]::ReadAllBytes($change.Path))) -ne $change.CurrentHash)) {
        throw "预检后目标发生变化，未覆盖任何文件：$($change.Relative)"
    }
}
foreach ($change in $changes) {
    $parent = Split-Path -Parent $change.Path
    [IO.Directory]::CreateDirectory($parent) | Out-Null
    [IO.File]::WriteAllBytes($change.Path, $change.Bytes)
}
$hashes = [ordered]@{}
foreach ($entry in $plan) { $hashes[$entry.Relative] = $entry.DesiredHash }
[IO.Directory]::CreateDirectory((Split-Path -Parent $statePath)) | Out-Null
[IO.File]::WriteAllText($statePath, (([ordered]@{ schema=1; source=$Source; files=$hashes } | ConvertTo-Json -Depth 4) + "`n"), $utf8)
Write-Output "ASTRAL_UI_SYNC_OK source=$Source files=$($plan.Count) changed=$($changes.Count)"
