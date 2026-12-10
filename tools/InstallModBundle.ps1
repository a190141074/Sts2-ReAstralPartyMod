# 用途：先备份整个现有安装，再按完整索引同步文件，保留上传器及非 bundle 用户文件。
param(
    [string]$BundleDir,
    [string]$TargetDir='D:/Steam/steamapps/common/Slay the Spire 2/mods/ReAstralPartyMod',
    [string]$BackupRoot,
    [string]$ReceiptPath,
    [switch]$CurrentTargetOnly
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
if($CurrentTargetOnly){
    # 当前目标模式只接受项目声明的目标，既有其他变体作为未选安装文件保留并校验。
    [xml]$project=Get-Content -LiteralPath (Join-Path $repo 'ReAstralPartyMod.csproj') -Raw
    $currentTarget=$project.SelectSingleNode('/Project/PropertyGroup/GameCompatTarget').InnerText
    if($targets.Count-ne1-or-not$targets.ContainsKey($currentTarget)){throw '当前目标安装包必须且只能包含项目声明的兼容目标。'}
}elseif($targets.Count-ne2-or-not$targets.ContainsKey('0.111.1')-or-not$targets.ContainsKey('0.114.0')){throw '安装必须同时包含两个已支持目标。'}
$files=@(Get-ChildItem -LiteralPath $bundle -File -Recurse)
$actual=@($files|ForEach-Object{[IO.Path]::GetRelativePath($bundle,$_.FullName).Replace([char]92,[char]47)})
if(@(Compare-Object ($expected|Sort-Object) ($actual|Sort-Object)).Count-ne0){throw '安装包文件集合不完整。'}
if(Test-Path -LiteralPath (Join-Path $target 'lib')){
    foreach($dir in Get-ChildItem -LiteralPath (Join-Path $target 'lib') -Directory){if(-not$targets.ContainsKey($dir.Name)-and-not$CurrentTargetOnly){throw "安装目录含未指定的旧变体，保留不动：$($dir.Name)"}}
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
        if($expected -notcontains $relative.Replace([char]92,[char]47)){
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
New-Item -ItemType Directory -Force -Path (Split-Path -Parent $ReceiptPath)|Out-Null
[ordered]@{version=$rootManifest.version;target=$target;backup=$backup;installed=$true;preservedFiles=$preserved.Count;files=$receipt}|ConvertTo-Json -Depth 6|Set-Content -LiteralPath $ReceiptPath -Encoding utf8
Write-Host "INSTALL_OK version=$($rootManifest.version) targets=$(($targets.Keys|Sort-Object)-join ',') files=$($receipt.Count) target=$target backup=$backup"
