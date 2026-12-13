# 用途：先备份整个现有安装，再按完整索引同步文件，保留上传器及非 bundle 用户文件。
param(
    [string]$BundleDir,
    [string]$TargetDir='D:/Steam/steamapps/common/Slay the Spire 2/mods/ReAstralPartyMod',
    [string]$BackupRoot,
    [string]$ReceiptPath,
    [switch]$CurrentTargetOnly,
    [switch]$Replace114
)
$ErrorActionPreference='Stop'
function Hash([string]$Path) {
    $provider=[Security.Cryptography.SHA256]::Create()
    try { return [Convert]::ToHexString($provider.ComputeHash([IO.File]::ReadAllBytes($Path))).ToLowerInvariant() }
    finally { $provider.Dispose() }
}
$repo=Split-Path -Parent $PSScriptRoot
if(-not$BundleDir){$BundleDir=Join-Path $repo '_build_out/ReAstralPartyMod'}
if(-not$BackupRoot){$BackupRoot=Join-Path $repo '_build_out/install-backups'}
if(-not$ReceiptPath){$ReceiptPath=Join-Path $repo ('_build_out/install-receipts/install-'+(Get-Date -Format 'yyyyMMdd-HHmmss')+'.json')}
$bundle=[IO.Path]::GetFullPath($BundleDir)
$target=[IO.Path]::GetFullPath($TargetDir)
$rootManifest=Get-Content -LiteralPath (Join-Path $bundle 'ReAstralPartyMod.json') -Raw|ConvertFrom-Json
$index=Get-Content -LiteralPath (Join-Path $bundle 're-astral-party-variants.manifest') -Raw|ConvertFrom-Json
if($rootManifest.id-ne'ReAstralPartyMod'-or$index.schema-ne1){throw '不是已确认的 ReAstralPartyMod bundle。'}
$expected=@('ReAstralPartyMod.dll','ReAstralPartyMod.json','re-astral-party-variants.manifest')
$targets=@{}
foreach($entry in $index.variants){
    $label=[string]$entry.compatTarget
    if($label-notmatch'^\d+\.\d+\.\d+$'-or$targets.ContainsKey($label)-or$entry.directory-cne"lib/$label"-or$entry.assembly-cne'ReAstralPartyMod.dll'){throw '变体索引无效。'}
    $targets[$label]=$true
    foreach($pair in @(@('ReAstralPartyMod.dll','dllSha256'),@('ReAstralPartyMod.pck','pckSha256'))){
        $relative="lib/$label/$($pair[0])"
        $hash=Hash (Join-Path $bundle $relative)
        if($hash-cne$entry.($pair[1])){throw "索引哈希不一致：$relative"}
        $expected+=$relative
    }
    if((Get-Content -LiteralPath (Join-Path $bundle "lib/$label/compat-target.txt") -Raw).Trim()-cne$label){throw '兼容标记不一致。'}
    $expected+="lib/$label/compat-target.txt"
}
[xml]$project=Get-Content -LiteralPath (Join-Path $repo 'ReAstralPartyMod.csproj') -Raw
$currentTarget=$project.SelectSingleNode('/Project/PropertyGroup/GameCompatTarget').InnerText
if($CurrentTargetOnly){
    # 当前目标模式只接受项目声明的目标，既有其他变体作为未选安装文件保留并校验。
    if($targets.Count-ne1-or-not$targets.ContainsKey($currentTarget)){throw '当前目标安装包必须且只能包含项目声明的兼容目标。'}
}elseif($targets.Count-ne2-or-not$targets.ContainsKey('0.111.1')-or-not$targets.ContainsKey($currentTarget)){throw '安装必须同时包含两个已支持目标。'}
$files=@(Get-ChildItem -LiteralPath $bundle -File -Recurse)
$actual=@($files|ForEach-Object{[IO.Path]::GetRelativePath($bundle,$_.FullName).Replace([char]92,[char]47)})
if(@(Compare-Object ($expected|Sort-Object) ($actual|Sort-Object)).Count-ne0){throw '安装包文件集合不完整。'}
# 只有明确指定替换时才退役旧变体。验证旧索引、标记及完整文件集合，避免误删同名目录下的用户文件。
$legacy = $null
$legacyFiles = @()
$libDir = Join-Path $target 'lib'
if ($Replace114 -and ($currentTarget -cne '0.115.0' -or $CurrentTargetOnly)) {
    throw '替换 0.114.0 只用于包含 0.115.0 的完整双目标包。'
}
if (Test-Path -LiteralPath $libDir) {
    foreach ($dir in Get-ChildItem -LiteralPath $libDir -Directory -Force) {
        if ($targets.ContainsKey($dir.Name) -or $CurrentTargetOnly) { continue }
        if (-not $Replace114 -or $dir.Name -cne '0.114.0') {
            throw "安装目录含未指定的旧变体，保留不动：$($dir.Name)"
        }
        $legacy = $dir.FullName
        foreach ($path in @($target, $libDir, $legacy)) {
            if ((Get-Item -LiteralPath $path -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) {
                throw "旧变体路径包含链接，停止替换：$path"
            }
        }
        $entries = @(Get-ChildItem -LiteralPath $legacy -Force)
        $names = @('compat-target.txt', 'ReAstralPartyMod.dll', 'ReAstralPartyMod.pck')
        if ($entries.Count -ne 3 -or @($entries | Where-Object {
            $_.PSIsContainer -or $_.Name -cnotin $names -or ($_.Attributes -band [IO.FileAttributes]::ReparsePoint)
        }).Count -ne 0) { throw '旧变体文件集合异常，保留不动。' }
        $oldIndex = Get-Content -LiteralPath (Join-Path $target 're-astral-party-variants.manifest') -Raw | ConvertFrom-Json
        $old = @($oldIndex.variants | Where-Object compatTarget -CEQ '0.114.0')
        if ($oldIndex.schema -ne 1 -or $old.Count -ne 1 -or $old[0].directory -cne 'lib/0.114.0' -or
            $old[0].assembly -cne 'ReAstralPartyMod.dll' -or
            (Get-Content -LiteralPath (Join-Path $legacy 'compat-target.txt') -Raw).Trim() -cne '0.114.0' -or
            (Hash (Join-Path $legacy 'ReAstralPartyMod.dll')) -cne $old[0].dllSha256 -or
            (Hash (Join-Path $legacy 'ReAstralPartyMod.pck')) -cne $old[0].pckSha256) {
            throw '旧变体与安装索引不符，保留不动。'
        }
        $legacyFiles = $entries.FullName
    }
}
$backup=$null
$preserved=@()
if(Test-Path -LiteralPath $target){
    $backup=Join-Path ([IO.Path]::GetFullPath($BackupRoot)) ('ReAstralPartyMod-'+(Get-Date -Format 'yyyyMMdd-HHmmss')+'-'+[Guid]::NewGuid().ToString('N').Substring(0,6))
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $backup)|Out-Null
    Copy-Item -LiteralPath $target -Destination $backup -Recurse -Force
    foreach($file in Get-ChildItem -LiteralPath $target -File -Recurse -Force){
        $relative=[IO.Path]::GetRelativePath($target,$file.FullName)
        if((Hash $file.FullName)-cne(Hash (Join-Path $backup $relative))){throw "备份校验失败：$relative"}
        if($file.FullName -notin $legacyFiles -and $expected -notcontains $relative.Replace([char]92,[char]47)){
            $preserved+=@{path=$relative;hash=(Hash $file.FullName)}
        }
    }
}
New-Item -ItemType Directory -Force -Path $target|Out-Null
$receipt=@()
foreach($file in $files){
    $relative=[IO.Path]::GetRelativePath($bundle,$file.FullName)
    $destination=Join-Path $target $relative
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $destination)|Out-Null
    Copy-Item -LiteralPath $file.FullName -Destination $destination -Force
    $expectedHash=Hash $file.FullName
    $actualHash=Hash $destination
    if($expectedHash-ne$actualHash){throw "安装校验失败：$relative"}
    $receipt+=[ordered]@{path=$relative.Replace([char]92,[char]47);sha256=$actualHash.ToLowerInvariant()}
}
foreach($file in $preserved){
    if((Hash (Join-Path $target $file.path)) -cne $file.hash){throw "安装改动了用户文件：$($file.path)"}
}
if ($legacy) {
    # 先校验新包和保留文件，再逐个比对备份。只移除已确认的三份文件，新增内容会阻止删除目录。
    foreach ($path in $legacyFiles) {
        $saved = Join-Path $backup ([IO.Path]::GetRelativePath($target, $path))
        if ((Hash $path) -cne (Hash $saved)) { throw "旧变体在安装期间已变化，停止清理：$path" }
    }
    foreach ($path in $legacyFiles) { Remove-Item -LiteralPath $path -Force }
    [IO.Directory]::Delete($legacy, $false)
}
New-Item -ItemType Directory -Force -Path (Split-Path -Parent $ReceiptPath)|Out-Null
[ordered]@{version=$rootManifest.version;target=$target;backup=$backup;installed=$true;preservedFiles=$preserved.Count;retiredVariant=$legacy;files=$receipt}|ConvertTo-Json -Depth 6|Set-Content -LiteralPath $ReceiptPath -Encoding utf8
Write-Host "INSTALL_OK version=$($rootManifest.version) targets=$(($targets.Keys|Sort-Object)-join ',') files=$($receipt.Count) target=$target backup=$backup"
