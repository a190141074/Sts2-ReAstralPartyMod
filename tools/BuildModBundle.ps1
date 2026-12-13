# 用途：构建当前游戏目标并组成可按游戏版本切换的完整 bundle。
# 默认只交付当前目标；额外变体必须显式指定，残留目录不得自动进入安装包。
param(
    [Alias('BetaDist')]
    [string[]]$AdditionalVariantDirs = @(),
    [string]$BundleOutputDir,
    [string]$Sts2Dir = 'D:\Steam\steamapps\common\Slay the Spire 2',
    [string]$Sts2DataDir,
    [string]$Sts2ReleaseInfoPath,
    [string]$GameCompatTarget,
    [string]$RitsuLibCompatTarget,
    [string]$RitsuLibDir,
    [string]$RitsuLibSharedDir = 'D:\Steam\steamapps\workshop\content\2868840\3747602295\shared',
    [switch]$BuildStable111,
    [string]$StableSts2DataDir,
    [string]$StableSts2ReleaseInfoPath,
    [switch]$SkipVersionIncrement,
    [switch]$ValidateOnly,
    [switch]$ValidateBuildTargetOnly
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
$bundleRoot = if ([string]::IsNullOrWhiteSpace($BundleOutputDir)) {
    Join-Path $repoRoot '_build_out\ReAstralPartyMod'
} else { [System.IO.Path]::GetFullPath($BundleOutputDir) }
$libRoot = Join-Path $bundleRoot 'lib'
$manifestFile = Join-Path $repoRoot 'ReAstralPartyMod.json'
$variantManifestPath = Join-Path $bundleRoot 're-astral-party-variants.manifest'
$loaderProject = Join-Path $repoRoot 'ReAstralPartyMod.Loader\ReAstralPartyMod.Loader.csproj'
$loaderDll = Join-Path $repoRoot 'ReAstralPartyMod.Loader\bin\Debug\net9.0\ReAstralPartyMod.Loader.dll'
$logRoot = Join-Path $repoRoot '_build_out\bundle-logs'

function Get-Sha256([string]$Path) {
    $algorithm = [Security.Cryptography.SHA256]::Create()
    $stream = [IO.File]::OpenRead($Path)
    try { return [BitConverter]::ToString($algorithm.ComputeHash($stream)).Replace('-', '').ToLowerInvariant() }
    finally { $stream.Dispose(); $algorithm.Dispose() }
}

# 只接受完整三段数字目标，目录名须与该目标完全一致。
function Read-Target([string]$Label) {
    if ($Label -notmatch '^\d+\.\d+\.\d+$') { throw "Invalid compatibility target: $Label" }
    return [version]$Label
}

# 游戏 0.115.0 沿用前置 0.114.0 时，按 RitsuLib 的 BundleLayout.Read 规则核对实际选包。
# 若前置已发布更近的目标，拒绝继续引用旧分包，避免编译与加载使用不同接口。
function Assert-RitsuLib115Fallback {
    $root = Split-Path -Parent (Split-Path -Parent $RitsuLibDir)
    $index = Get-Content -LiteralPath (Join-Path $root 'ritsulib-variants.manifest') -Raw | ConvertFrom-Json
    $matching = @($index.variants | Where-Object { (Read-Target $_.compatTarget) -le [version]$GameCompatTarget } |
        Sort-Object { [version]$_.compatTarget } -Descending)
    if ($index.schema -ne 2 -or $matching.Count -eq 0 -or $matching[0].compatTarget -cne $RitsuLibCompatTarget) {
        throw "RitsuLib loader selection differs from $RitsuLibCompatTarget for game $GameCompatTarget. Check RitsuLibCompatTarget."
    }
    foreach ($name in @('STS2-RitsuLib', 'STS2-RitsuLib.Runtime', 'STS2-RitsuLib.Shared', 'STS2-RitsuLib.Ui', 'STS2-RitsuLib.Settings')) {
        if ($name -in @('STS2-RitsuLib', 'STS2-RitsuLib.Runtime')) {
            $files = $matching[0].files
            $path = Join-Path $RitsuLibDir "$name.dll"
        } else {
            $files = $index.shared
            $path = Join-Path $RitsuLibSharedDir "$name.dll"
        }
        $entry = @($files | Where-Object { $_.assembly -ceq $name })
        if ($entry.Count -ne 1 -or (Get-Sha256 $path) -ne $entry[0].sha256) {
            throw "RitsuLib reference does not match its variant manifest: $path"
        }
    }
}

# 使用真实发布元数据和 DLL 内的提交标识校验引用，不接受根据目录名猜测的游戏版本。
function Assert-BuildTarget {
    $targetVersion = Read-Target $GameCompatTarget
    $ritsuVersion = Read-Target $RitsuLibCompatTarget
    $root = 'D:\Steam\steamapps\workshop\content\2868840\3747602295'
    if ([string]::IsNullOrWhiteSpace($Sts2DataDir)) { $script:Sts2DataDir = Join-Path $Sts2Dir 'data_sts2_windows_x86_64' }
    if ([string]::IsNullOrWhiteSpace($Sts2ReleaseInfoPath)) { $script:Sts2ReleaseInfoPath = Join-Path $Sts2DataDir '..\release_info.json' }
    if ([string]::IsNullOrWhiteSpace($RitsuLibDir)) {
        foreach ($layout in @('compat', 'lib')) {
            $candidate = Join-Path $root "$layout\$RitsuLibCompatTarget"
            if (Test-Path -LiteralPath (Join-Path $candidate 'STS2-RitsuLib.dll') -PathType Leaf) {
                $script:RitsuLibDir = $candidate
                break
            }
        }
    }
    if (-not (Test-Path -LiteralPath $Sts2ReleaseInfoPath -PathType Leaf)) {
        throw "Game release metadata is missing: $Sts2ReleaseInfoPath. Supply Sts2ReleaseInfoPath from the same verified snapshot; a directory label is not version evidence."
    }
    $release = Get-Content -LiteralPath $Sts2ReleaseInfoPath -Raw | ConvertFrom-Json
    $releaseLabel = [string]$release.version
    if ($releaseLabel -notmatch '^v?(\d+\.\d+\.\d+)(?:[-+].*)?$' -or (Read-Target $Matches[1]) -ne $targetVersion) {
        throw "Game reference version $releaseLabel does not match GameCompatTarget $GameCompatTarget."
    }
    foreach ($name in @('sts2.dll', '0Harmony.dll', 'GodotSharp.dll')) {
        if (-not (Test-Path -LiteralPath (Join-Path $Sts2DataDir $name) -PathType Leaf)) { throw "Missing game reference: $name in $Sts2DataDir" }
    }
    $productVersion = [Diagnostics.FileVersionInfo]::GetVersionInfo((Join-Path $Sts2DataDir 'sts2.dll')).ProductVersion
    $releaseCommit = [string]$release.commit
    $dllCommit = if ($productVersion -match '\+([0-9a-fA-F]{8,40})$') { $Matches[1] } else { '' }
    if ($releaseCommit -notmatch '^[0-9a-fA-F]{8,40}$' -or -not $dllCommit.StartsWith($releaseCommit, [StringComparison]::OrdinalIgnoreCase)) {
        throw "Game DLL commit ($productVersion) does not match release metadata commit ($releaseCommit)."
    }
    if ($release.recovered -eq $true) {
        if (-not $release.evidence -or -not $release.dllSha256 -or
            (Get-Sha256 (Join-Path $Sts2DataDir 'sts2.dll')) -cne $release.dllSha256) {
            throw 'Recovered version evidence must identify its source and match the actual game DLL hash.'
        }
    }
    $use115Fallback = $GameCompatTarget -ceq '0.115.0' -and $RitsuLibCompatTarget -ceq '0.114.0'
    if (-not $use115Fallback -and ($ritsuVersion.Major -ne $targetVersion.Major -or $ritsuVersion.Minor -ne $targetVersion.Minor -or $ritsuVersion -gt $targetVersion)) {
        throw "RitsuLib target $RitsuLibCompatTarget does not match the game API family $GameCompatTarget."
    }
    if ([string]::IsNullOrWhiteSpace($RitsuLibDir)) { throw "No RitsuLib reference directory was found for $RitsuLibCompatTarget." }
    $marker = Join-Path $RitsuLibDir 'compat-target.txt'
    if (-not (Test-Path -LiteralPath $marker -PathType Leaf) -or (Get-Content -Raw -LiteralPath $marker).Trim() -cne $RitsuLibCompatTarget) {
        throw "RitsuLib reference marker does not match target $RitsuLibCompatTarget in $RitsuLibDir."
    }
    foreach ($path in @((Join-Path $RitsuLibDir 'STS2-RitsuLib.dll'), (Join-Path $RitsuLibDir 'STS2-RitsuLib.Runtime.dll'),
        (Join-Path $RitsuLibSharedDir 'STS2-RitsuLib.Shared.dll'), (Join-Path $RitsuLibSharedDir 'STS2-RitsuLib.Ui.dll'), (Join-Path $RitsuLibSharedDir 'STS2-RitsuLib.Settings.dll'))) {
        if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { throw "Missing RitsuLib reference: $path" }
    }
    if ($use115Fallback) { Assert-RitsuLib115Fallback }
    Write-Host "Build references validated: game=$GameCompatTarget commit=$releaseCommit ritsulib=$RitsuLibCompatTarget data=$Sts2DataDir"
}

function Assert-Variant([string]$Target) {
    $null = Read-Target $Target
    $dir = Join-Path $libRoot $Target
    foreach ($name in @('compat-target.txt', 'ReAstralPartyMod.dll', 'ReAstralPartyMod.pck')) {
        $path = Join-Path $dir $name
        if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { throw "Variant $Target is missing $path" }
    }
    if ((Get-Content -Raw -LiteralPath (Join-Path $dir 'compat-target.txt')).Trim() -cne $Target) {
        throw "Variant marker mismatch for $Target"
    }
    return [pscustomobject][ordered]@{
        compatTarget = $Target
        directory = "lib/$Target"
        assembly = 'ReAstralPartyMod.dll'
        dllSha256 = Get-Sha256 (Join-Path $dir 'ReAstralPartyMod.dll')
        pckSha256 = Get-Sha256 (Join-Path $dir 'ReAstralPartyMod.pck')
    }
}

function Assert-DisplayMetadata([string]$Text, $Manifest) {
    if ($Manifest.id -ne 'ReAstralPartyMod' -or $Manifest.has_pck -ne $false -or $Manifest.has_dll -ne $true) {
        throw 'Root manifest must describe the loader with has_dll=true and has_pck=false.'
    }
    if ($Manifest.name -ne '星引擎MOD' -or $Manifest.author -ne '雒邪' -or
        $Manifest.description -ne '交流反馈群：1095510315') {
        throw 'The manifest metadata does not match the expected Chinese display text.'
    }
    foreach ($metadata in @('星引擎MOD', '雒邪', '交流反馈群：1095510315')) {
        if (-not $Text.Contains($metadata)) { throw "Manifest metadata must be readable UTF-8 text: $metadata" }
    }
}

if ($ValidateOnly -and $ValidateBuildTargetOnly) { throw 'Choose only one validation mode.' }
if ($ValidateBuildTargetOnly) {
    Assert-BuildTarget
    return
}

$manifestText = [System.IO.File]::ReadAllText($manifestFile, [System.Text.Encoding]::UTF8)
$sourceManifest = $manifestText | ConvertFrom-Json
Assert-DisplayMetadata $manifestText $sourceManifest
$minimumVersion = Read-Target $sourceManifest.min_game_version
[xml]$project = Get-Content -Raw -LiteralPath (Join-Path $repoRoot 'ReAstralPartyMod.csproj')
$targetNode = $project.SelectSingleNode('/Project/PropertyGroup/GameCompatTarget')
if ($null -eq $targetNode) { throw 'The project does not declare a default GameCompatTarget.' }
$currentTarget = if ([string]::IsNullOrWhiteSpace($GameCompatTarget)) { $targetNode.InnerText } else { $GameCompatTarget }
$GameCompatTarget = $currentTarget
if ([string]::IsNullOrWhiteSpace($RitsuLibCompatTarget)) {
    $RitsuLibCompatTarget = $project.SelectSingleNode('/Project/PropertyGroup/RitsuLibCompatTarget').InnerText
}
$currentVersion = Read-Target $currentTarget
if ($currentVersion -lt $minimumVersion) { throw 'The default project target is below min_game_version.' }

$additional = @{}
$requestedTargets = @{ $currentTarget = $true }
if ($BuildStable111) {
    if ($currentTarget -eq '0.111.1' -or -not $StableSts2DataDir -or -not $StableSts2ReleaseInfoPath) {
        throw 'BuildStable111 requires a different current target and explicit verified stable reference paths.'
    }
    $requestedTargets['0.111.1'] = $true
}
# 构建和只读验证共用显式目标集合，不从暂存目录推断本次交付范围。
foreach ($sourceDir in $AdditionalVariantDirs) {
    $resolved = (Resolve-Path -LiteralPath $sourceDir).Path
    $marker = Join-Path $resolved 'compat-target.txt'
    if (-not (Test-Path -LiteralPath $marker -PathType Leaf)) { throw "Missing compatibility marker: $marker" }
    $target = (Get-Content -Raw -LiteralPath $marker).Trim()
    if ((Read-Target $target) -lt $minimumVersion -or $requestedTargets.ContainsKey($target)) {
        throw "Additional target is obsolete, duplicated or would overwrite the current build: $target"
    }
    foreach ($name in @('ReAstralPartyMod.dll', 'ReAstralPartyMod.pck')) {
        if (-not (Test-Path -LiteralPath (Join-Path $resolved $name) -PathType Leaf)) { throw "Missing $name in $resolved" }
    }
    $additional[$target] = $resolved
    $requestedTargets[$target] = $true
}
if (Test-Path -LiteralPath $libRoot) {
    foreach ($directory in Get-ChildItem -LiteralPath $libRoot -Directory) {
        if (-not $requestedTargets.ContainsKey($directory.Name)) {
            throw "Staged variant $($directory.Name) was not explicitly requested. No build or version change was performed; existing files were left untouched."
        }
    }
}

if (-not $ValidateOnly) {
    Assert-BuildTarget
    if ($BuildStable111) {
        # 稳定版也先核对真实引用，再统一升版；不能在新版本索引里混入旧 DLL。
        $currentReferences = @($GameCompatTarget, $Sts2DataDir, $Sts2ReleaseInfoPath, $RitsuLibCompatTarget, $RitsuLibDir)
        try {
            $GameCompatTarget = '0.111.1'
            $Sts2DataDir = $StableSts2DataDir
            $Sts2ReleaseInfoPath = $StableSts2ReleaseInfoPath
            $RitsuLibCompatTarget = '0.111.0'
            $RitsuLibDir = ''
            Assert-BuildTarget
            $stableRitsuLibDir = $RitsuLibDir
        } finally {
            $GameCompatTarget, $Sts2DataDir, $Sts2ReleaseInfoPath, $RitsuLibCompatTarget, $RitsuLibDir = $currentReferences
        }
    }

    $modVersion = Read-Target $sourceManifest.version
    $nextVersion = if ($SkipVersionIncrement) { $sourceManifest.version }
        else { '{0}.{1}.{2}' -f $modVersion.Major, $modVersion.Minor, ($modVersion.Build + 1) }
    $versionMatch = [regex]::Match($manifestText, '"version"\s*:\s*"' + [regex]::Escape($sourceManifest.version) + '"')
    if (-not $versionMatch.Success) { throw 'Could not locate the source manifest version.' }
    $updatedText = $manifestText.Substring(0, $versionMatch.Index) +
        $versionMatch.Value.Replace($sourceManifest.version, $nextVersion) +
        $manifestText.Substring($versionMatch.Index + $versionMatch.Length)
    [System.IO.File]::WriteAllText($manifestFile, $updatedText, [System.Text.UTF8Encoding]::new($false))
    Write-Host "Incremented mod version: $($sourceManifest.version) -> $nextVersion"

    New-Item -ItemType Directory -Force -Path $logRoot | Out-Null
    $businessLog = Join-Path $logRoot "business-$nextVersion.log"
    $buildOutputDir = $bundleRoot.TrimEnd([char]92) + '/'
    $buildProperties = @("-p:Sts2Dir=$Sts2Dir", "-p:Sts2DataDir=$Sts2DataDir", "-p:Sts2ReleaseInfoPath=$Sts2ReleaseInfoPath",
        "-p:GameCompatTarget=$GameCompatTarget", "-p:RitsuLibCompatTarget=$RitsuLibCompatTarget", "-p:RitsuLibDir=$RitsuLibDir", "-p:RitsuLibSharedDir=$RitsuLibSharedDir",
        "-p:ModOutputDir=$buildOutputDir")
    & dotnet build (Join-Path $repoRoot 'ReAstralPartyMod.csproj') @buildProperties -p:RunPckExport=true *> $businessLog
    $businessExitCode = $LASTEXITCODE
    Get-Content -LiteralPath $businessLog -Tail 18
    if ($businessExitCode -ne 0) { throw "Business build/export failed ($businessExitCode); see $businessLog" }
    if ($BuildStable111) {
        $stableLog = Join-Path $logRoot "business-$nextVersion-0.111.1.log"
        $stableProperties = @("-p:Sts2Dir=$Sts2Dir", "-p:Sts2DataDir=$StableSts2DataDir",
            "-p:Sts2ReleaseInfoPath=$StableSts2ReleaseInfoPath", '-p:GameCompatTarget=0.111.1',
            '-p:RitsuLibCompatTarget=0.111.0', "-p:RitsuLibDir=$stableRitsuLibDir",
            "-p:RitsuLibSharedDir=$RitsuLibSharedDir", "-p:ModOutputDir=$buildOutputDir",
            "-p:OutputPath=$repoRoot/_build_out/stable111-build/bin/",
            "-p:BaseIntermediateOutputPath=$repoRoot/_build_out/test-artifacts/astral-ui/host-stable111-obj/")
        & dotnet build (Join-Path $repoRoot 'ReAstralPartyMod.csproj') @stableProperties -p:RunPckExport=true *> $stableLog
        $stableExitCode = $LASTEXITCODE
        Get-Content -LiteralPath $stableLog -Tail 18
        if ($stableExitCode -ne 0) { throw "Stable build/export failed ($stableExitCode); see $stableLog" }
    }
    $loaderLog = Join-Path $logRoot "loader-$nextVersion.log"
    & dotnet build $loaderProject "-p:Sts2Dir=$Sts2Dir" "-p:Sts2DataDir=$Sts2DataDir" *> $loaderLog
    $loaderExitCode = $LASTEXITCODE
    Get-Content -LiteralPath $loaderLog -Tail 10
    if ($loaderExitCode -ne 0) { throw "Loader build failed ($loaderExitCode); see $loaderLog" }

    Copy-Item -LiteralPath $loaderDll -Destination (Join-Path $bundleRoot 'ReAstralPartyMod.dll') -Force
    Copy-Item -LiteralPath $manifestFile -Destination (Join-Path $bundleRoot 'ReAstralPartyMod.json') -Force
    foreach ($target in $additional.Keys) {
        $destination = Join-Path $libRoot $target
        New-Item -ItemType Directory -Force -Path $destination | Out-Null
        foreach ($name in @('compat-target.txt', 'ReAstralPartyMod.dll', 'ReAstralPartyMod.pck')) {
            Copy-Item -LiteralPath (Join-Path $additional[$target] $name) -Destination (Join-Path $destination $name) -Force
        }
    }

    $variants = @($requestedTargets.Keys | Sort-Object { [version]$_ } | ForEach-Object { Assert-Variant $_ })
    $index = [ordered]@{ schema = 1; variants = $variants }
    [System.IO.File]::WriteAllText($variantManifestPath, ($index | ConvertTo-Json -Depth 5), [System.Text.UTF8Encoding]::new($false))
    $sourceManifest = $updatedText | ConvertFrom-Json
}

# 验证实际索引及对应文件，不能重新计算并写回索引来掩盖哈希错误。
$rootManifestPath = Join-Path $bundleRoot 'ReAstralPartyMod.json'
$bundleManifestText = [System.IO.File]::ReadAllText($rootManifestPath, [System.Text.Encoding]::UTF8)
$rootManifest = $bundleManifestText | ConvertFrom-Json
Assert-DisplayMetadata $bundleManifestText $rootManifest
if ($rootManifest.version -ne $sourceManifest.version -or $rootManifest.min_game_version -ne $sourceManifest.min_game_version -or
    ($rootManifest.dependencies | ConvertTo-Json -Compress) -cne ($sourceManifest.dependencies | ConvertTo-Json -Compress)) {
    throw 'Bundle manifest version, minimum game version or dependencies do not match the source manifest.'
}
if (Test-Path -LiteralPath (Join-Path $bundleRoot 'ReAstralPartyMod.pck')) { throw 'The bundle root must not contain a PCK.' }
if (-not (Test-Path -LiteralPath (Join-Path $bundleRoot 'ReAstralPartyMod.dll') -PathType Leaf)) { throw 'The root loader DLL is missing.' }
if ((Get-Sha256 (Join-Path $bundleRoot 'ReAstralPartyMod.dll')) -ne (Get-Sha256 $loaderDll)) { throw 'The root loader does not match its build output.' }

$loaded = [System.IO.File]::ReadAllText($variantManifestPath, [System.Text.Encoding]::UTF8) | ConvertFrom-Json
if ($loaded.schema -ne 1 -or @($loaded.variants).Count -eq 0) { throw 'The variant index has an unsupported schema or contains no variants.' }
$seenTargets = @{}
$fileList = @('ReAstralPartyMod.dll', 'ReAstralPartyMod.json', 're-astral-party-variants.manifest')
foreach ($entry in $loaded.variants) {
    $target = [string]$entry.compatTarget
    if (-not $requestedTargets.ContainsKey($target)) { throw "Indexed variant $target was not explicitly requested." }
    if ((Read-Target $target) -lt $minimumVersion -or $seenTargets.ContainsKey($target)) { throw "Obsolete or duplicate indexed target: $target" }
    $seenTargets[$target] = $true
    $actual = Assert-Variant $target
    foreach ($field in @('directory', 'assembly', 'dllSha256', 'pckSha256')) {
        if ($entry.$field -cne $actual.$field) { throw "Variant $target has an index mismatch in $field" }
    }
    $fileList += @("lib/$target/ReAstralPartyMod.dll", "lib/$target/ReAstralPartyMod.pck", "lib/$target/compat-target.txt")
    Write-Host "Validated variant: $target"
}
if (-not $seenTargets.ContainsKey($currentTarget)) { throw "The current target $currentTarget is not indexed." }
$actualFiles = @(Get-ChildItem -LiteralPath $bundleRoot -Recurse -File | ForEach-Object {
    $_.FullName.Substring($bundleRoot.Length + 1).Replace('\', '/')
})
if (@(Compare-Object ($fileList | Sort-Object) ($actualFiles | Sort-Object)).Count -ne 0) {
    throw 'Bundle files do not exactly match the root files and indexed variant trios.'
}
Write-Host "Bundle validated: $bundleRoot (version=$($rootManifest.version), minimum=$minimumVersion, variants=$($seenTargets.Count), files=$($actualFiles.Count))"
