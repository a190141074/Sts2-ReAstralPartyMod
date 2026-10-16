param(
    [string]$BetaDist = 'B:\Documents\re-astral-party-mod-beta\dist',
    [string]$Sts2Dir = 'D:\Steam\steamapps\common\Slay the Spire 2',
    [switch]$ValidateOnly
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
$bundleRoot = Join-Path $repoRoot '_build_out\ReAstralPartyMod'
$libRoot = Join-Path $bundleRoot 'lib'
$loaderProject = Join-Path $repoRoot 'ReAstralPartyMod.Loader\ReAstralPartyMod.Loader.csproj'
$loaderDll = Join-Path $repoRoot 'ReAstralPartyMod.Loader\bin\Debug\net9.0\ReAstralPartyMod.Loader.dll'

function Get-Sha256([string]$Path) {
    return (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToLowerInvariant()
}

function Assert-Variant([string]$Target) {
    $dir = Join-Path $libRoot $Target
    $marker = Join-Path $dir 'compat-target.txt'
    $dll = Join-Path $dir 'ReAstralPartyMod.dll'
    $pck = Join-Path $dir 'ReAstralPartyMod.pck'
    foreach ($path in @($marker, $dll, $pck)) {
        if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { throw "Variant $Target is missing $path" }
    }
    if ((Get-Content -Raw -LiteralPath $marker).Trim() -ne $Target) { throw "Variant marker mismatch for $Target" }
    return [pscustomobject]@{
        compatTarget = $Target
        directory = "lib/$Target"
        assembly = 'ReAstralPartyMod.dll'
        dllSha256 = Get-Sha256 $dll
        pckSha256 = Get-Sha256 $pck
    }
}

if (-not $ValidateOnly) {
    if (-not (Test-Path -LiteralPath (Join-Path $BetaDist 'ReAstralPartyMod.dll')) -or
        -not (Test-Path -LiteralPath (Join-Path $BetaDist 'ReAstralPartyMod.pck'))) {
        throw "Beta DLL/PCK pair not found in $BetaDist"
    }

    $manifestFile = Join-Path $repoRoot 'ReAstralPartyMod.json'
    $manifestText = [System.IO.File]::ReadAllText($manifestFile, [System.Text.Encoding]::UTF8)
    $rootManifest = $manifestText | ConvertFrom-Json
    if ($rootManifest.name -ne '星引擎MOD' -or $rootManifest.author -ne '雒邪' -or
        $rootManifest.description -ne '交流反馈群：1095510315') {
        throw 'The source manifest metadata does not match the expected Chinese display text.'
    }
    foreach ($metadata in @('星引擎MOD', '雒邪', '交流反馈群：1095510315')) {
        if (-not $manifestText.Contains($metadata)) {
            throw "Manifest metadata must be stored as readable UTF-8 text: $metadata"
        }
    }
    $currentVersion = [version]$rootManifest.version
    if ($currentVersion.Build -lt 0 -or $currentVersion.Revision -ge 0) {
        throw "Expected a three-part patch version, found '$($rootManifest.version)'"
    }
    $nextVersion = '{0}.{1}.{2}' -f $currentVersion.Major, $currentVersion.Minor, ($currentVersion.Build + 1)
    $versionMatch = [regex]::Match($manifestText, '"version"\s*:\s*"' + [regex]::Escape($rootManifest.version) + '"')
    if (-not $versionMatch.Success) { throw 'Could not locate the parsed manifest version in the source JSON.' }
    $updatedManifestText = $manifestText.Substring(0, $versionMatch.Index) +
        $versionMatch.Value.Replace($rootManifest.version, $nextVersion) +
        $manifestText.Substring($versionMatch.Index + $versionMatch.Length)
    [System.IO.File]::WriteAllText($manifestFile, $updatedManifestText, [System.Text.UTF8Encoding]::new($false))
    Write-Host "Incremented mod version: $($rootManifest.version) -> $nextVersion"

    $businessLog = Join-Path $repoRoot '.bundle-business-build.log'
    & dotnet build (Join-Path $repoRoot 'ReAstralPartyMod.csproj') -p:Sts2Dir="$Sts2Dir" -p:RunPckExport=true *> $businessLog
    $businessExitCode = $LASTEXITCODE
    Get-Content -LiteralPath $businessLog -Tail 18
    if ($businessExitCode -ne 0) { throw "Business project build/export failed with exit code $businessExitCode; see $businessLog" }
    $loaderLog = Join-Path $repoRoot '.bundle-loader-build.log'
    & dotnet build $loaderProject -p:Sts2Dir="$Sts2Dir" *> $loaderLog
    $loaderExitCode = $LASTEXITCODE
    Get-Content -LiteralPath $loaderLog -Tail 10
    if ($loaderExitCode -ne 0) { throw "Loader build failed with exit code $loaderExitCode; see $loaderLog" }
    Remove-Item -LiteralPath $businessLog, $loaderLog -Force

    New-Item -ItemType Directory -Force -Path $bundleRoot, (Join-Path $libRoot '0.111.0') | Out-Null
    Copy-Item -LiteralPath $loaderDll -Destination (Join-Path $bundleRoot 'ReAstralPartyMod.dll') -Force
    Copy-Item -LiteralPath $manifestFile -Destination (Join-Path $bundleRoot 'ReAstralPartyMod.json') -Force
    Copy-Item -LiteralPath (Join-Path $BetaDist 'ReAstralPartyMod.dll') -Destination (Join-Path $libRoot '0.111.0\ReAstralPartyMod.dll') -Force
    Copy-Item -LiteralPath (Join-Path $BetaDist 'ReAstralPartyMod.pck') -Destination (Join-Path $libRoot '0.111.0\ReAstralPartyMod.pck') -Force
    Set-Content -LiteralPath (Join-Path $libRoot '0.111.0\compat-target.txt') -Value '0.111.0' -Encoding UTF8
}

$manifestPath = Join-Path $bundleRoot 're-astral-party-variants.manifest'
$variants = @((Assert-Variant '0.107.1'), (Assert-Variant '0.111.0'))
$manifest = [ordered]@{ schema = 1; variants = $variants }
$manifestJson = $manifest | ConvertTo-Json -Depth 5
[System.IO.File]::WriteAllText($manifestPath, $manifestJson, [System.Text.UTF8Encoding]::new($false))

$rootManifestPath = Join-Path $bundleRoot 'ReAstralPartyMod.json'
$rootManifest = [System.IO.File]::ReadAllText($rootManifestPath, [System.Text.Encoding]::UTF8) | ConvertFrom-Json
if ($rootManifest.id -ne 'ReAstralPartyMod' -or $rootManifest.has_pck -ne $false -or $rootManifest.has_dll -ne $true) {
    throw 'Root manifest must describe the loader, share the mod ID, declare has_dll=true, and has_pck=false.'
}
$sourceManifest = [System.IO.File]::ReadAllText((Join-Path $repoRoot 'ReAstralPartyMod.json'), [System.Text.Encoding]::UTF8) | ConvertFrom-Json
if ($rootManifest.version -ne $sourceManifest.version) { throw 'Bundle root manifest version does not match the source manifest.' }
if ($rootManifest.name -ne '星引擎MOD' -or $rootManifest.author -ne '雒邪' -or
    $rootManifest.description -ne '交流反馈群：1095510315') {
    throw 'Bundle root manifest metadata does not parse to the expected Chinese display text.'
}
$bundleManifestText = [System.IO.File]::ReadAllText($rootManifestPath, [System.Text.Encoding]::UTF8)
foreach ($metadata in @('星引擎MOD', '雒邪', '交流反馈群：1095510315')) {
    if (-not $bundleManifestText.Contains($metadata)) {
        throw "Bundle root manifest metadata is not readable UTF-8 text: $metadata"
    }
}
if (Test-Path -LiteralPath (Join-Path $bundleRoot 'ReAstralPartyMod.pck')) {
    throw 'The bundle root must not contain a PCK; it is loaded from the selected variant.'
}
if ((Get-Sha256 (Join-Path $BetaDist 'ReAstralPartyMod.dll')) -ne (Get-Sha256 (Join-Path $libRoot '0.111.0\ReAstralPartyMod.dll')) -or
    (Get-Sha256 (Join-Path $BetaDist 'ReAstralPartyMod.pck')) -ne (Get-Sha256 (Join-Path $libRoot '0.111.0\ReAstralPartyMod.pck'))) {
    throw 'The 0.111.0 variant does not byte-match the supplied beta DLL/PCK pair.'
}

$loaded = [System.IO.File]::ReadAllText($manifestPath, [System.Text.Encoding]::UTF8) | ConvertFrom-Json
$targets = @($loaded.variants | ForEach-Object { [version]$_.compatTarget } | Sort-Object)
foreach ($hostVersionText in @('0.107.1', '0.111.0', '0.112.0')) {
    $parsedHost = [version]$hostVersionText
    $selected = @($targets | Where-Object { $_ -le $parsedHost } | Sort-Object | Select-Object -Last 1)
    if ($selected.Count -eq 0) { $selected = @($targets | Sort-Object | Select-Object -Last 1) }
    $expected = if ($parsedHost -lt [version]'0.111.0') { '0.107.1' } else { '0.111.0' }
    if ([string]$selected[0] -ne $expected) { throw "Selection check failed: host $hostVersionText selected $selected, expected $expected" }
    Write-Host "Selection: host=$hostVersionText variant=$selected"
}
$unknownSelection = @($targets | Sort-Object | Select-Object -Last 1)
if ([string]$unknownSelection[0] -ne '0.111.0') { throw "Unknown-version selection failed: $unknownSelection" }
Write-Host "Selection: host=unknown variant=$unknownSelection"
Write-Host "Bundle validated: $bundleRoot"
Get-FileHash -LiteralPath (Join-Path $bundleRoot 'ReAstralPartyMod.dll'), (Join-Path $libRoot '0.107.1\ReAstralPartyMod.dll'), (Join-Path $libRoot '0.107.1\ReAstralPartyMod.pck'), (Join-Path $libRoot '0.111.0\ReAstralPartyMod.dll'), (Join-Path $libRoot '0.111.0\ReAstralPartyMod.pck') -Algorithm SHA256 | Format-Table Path, Hash -AutoSize
