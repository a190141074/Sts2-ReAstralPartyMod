# 本脚本按相对路径和文件哈希核对两个技能的安装副本，使用 -Check 时只读。
param(
    [switch]$Check,
    [ValidateNotNullOrEmpty()]
    [string]$InstalledRoot
)

$ErrorActionPreference = 'Stop'
if (-not $PSBoundParameters.ContainsKey('InstalledRoot')) {
    $codexHome = if ($env:CODEX_HOME) { $env:CODEX_HOME } else { Join-Path $HOME '.codex' }
    $InstalledRoot = Join-Path $codexHome 'skills'
}
# 文件枚举返回绝对路径，安装根也先按调用者的当前目录展开，否则截取的相对路径会错位。
$InstalledRoot = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($InstalledRoot)
$repoRoot = $PSScriptRoot
$skillNames = @('sts2-ritsulib-modding', 'sts2-reastralparty-modding')

foreach ($name in $skillNames) {
    $source = Join-Path $repoRoot $name
    $target = Join-Path $InstalledRoot $name
    if (-not (Test-Path -LiteralPath $source)) { throw "Missing repository skill: $source" }

    $sourceFiles = Get-ChildItem -LiteralPath $source -Recurse -File
    $targetFiles = if (Test-Path -LiteralPath $target) { Get-ChildItem -LiteralPath $target -Recurse -File } else { @() }
    $sourceByRelative = @{}
    $targetByRelative = @{}
    foreach ($file in $sourceFiles) { $sourceByRelative[$file.FullName.Substring($source.Length + 1)] = $file }
    foreach ($file in $targetFiles) { $targetByRelative[$file.FullName.Substring($target.Length + 1)] = $file }

    $changedFiles = @()
    $relativePaths = @($sourceByRelative.Keys) + @($targetByRelative.Keys) | Sort-Object -Unique
    foreach ($relative in $relativePaths) {
        $sourceFile = $sourceByRelative[$relative]
        $targetFile = $targetByRelative[$relative]
        if ($null -eq $sourceFile -or $null -eq $targetFile) {
            if ($Check) { throw "Mirror file set differs: $name\$relative" }
            if ($sourceFile) { $changedFiles += $sourceFile }
            continue
        }
        if ((Get-FileHash -LiteralPath $sourceFile.FullName).Hash -ne (Get-FileHash -LiteralPath $targetFile.FullName).Hash) {
            if ($Check) { throw "Mirror content differs: $name\$relative" }
            $changedFiles += $sourceFile
        }
    }

    if (-not $Check) {
        New-Item -ItemType Directory -Path $target -Force | Out-Null
        foreach ($file in $changedFiles) {
            $relative = $file.FullName.Substring($source.Length + 1)
            $destination = Join-Path $target $relative
            $destinationDirectory = Split-Path -Parent $destination
            New-Item -ItemType Directory -Path $destinationDirectory -Force | Out-Null
            Copy-Item -LiteralPath $file.FullName -Destination $destination -Force
        }
        foreach ($file in $targetFiles) {
            $relative = $file.FullName.Substring($target.Length + 1)
            if (-not $sourceByRelative.ContainsKey($relative)) {
                Remove-Item -LiteralPath $file.FullName -Force
            }
        }
        Write-Output "Synced $name"
    }
}

if ($Check) { Write-Output 'Skill mirrors match.' }
