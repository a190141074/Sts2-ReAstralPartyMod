# 用途：验证当前目标安装模式，确保默认双目标限制及未选变体、用户文件保护继续生效。
param([Parameter(Mandatory=$true)][string]$BundleDir)
$ErrorActionPreference='Stop'
$repo=Split-Path -Parent $PSScriptRoot
$bundleIndex=Get-Content -LiteralPath (Join-Path $BundleDir 're-astral-party-variants.manifest') -Raw|ConvertFrom-Json
if(@($bundleIndex.variants).Count-ne1){throw '检查必须使用单目标 bundle，不能传入既有双目标产物。'}
$fixture=Join-Path $repo ('_build_out/test-artifacts/install-current-target/'+[Guid]::NewGuid().ToString('N'))
$target=Join-Path $fixture 'installed'
$legacy=Join-Path $target 'lib/0.111.1/preserved.txt'
$userFile=Join-Path $target '.sts2-workshop-uploader/user.txt'
New-Item -ItemType Directory -Force -Path (Split-Path $legacy),(Split-Path $userFile)|Out-Null
[IO.File]::WriteAllText($legacy,'旧变体保持原样',[Text.UTF8Encoding]::new($false))
[IO.File]::WriteAllText($userFile,'上传器用户文件保持原样',[Text.UTF8Encoding]::new($false))
$legacyHash=(Get-FileHash -LiteralPath $legacy).Hash
$userHash=(Get-FileHash -LiteralPath $userFile).Hash
$installer=Join-Path $PSScriptRoot 'InstallModBundle.ps1'
$rejected=$false
try {
    & $installer -BundleDir $BundleDir -TargetDir $target -BackupRoot (Join-Path $fixture 'backups') -ReceiptPath (Join-Path $fixture 'unexpected.json')
}catch{
    if($_.Exception.Message -notlike '*安装必须同时包含两个已支持目标*'){throw}
    $rejected=$true
}
if(-not$rejected){throw '默认安装模式没有拒绝单目标包。'}
if(Test-Path -LiteralPath (Join-Path $target 'ReAstralPartyMod.json')){throw '拒绝安装后仍写入了根 manifest。'}
$receiptPath=Join-Path $fixture 'receipt.json'
& $installer -BundleDir $BundleDir -TargetDir $target -BackupRoot (Join-Path $fixture 'backups') -ReceiptPath $receiptPath -CurrentTargetOnly
if((Get-FileHash -LiteralPath $legacy).Hash-ne$legacyHash-or(Get-FileHash -LiteralPath $userFile).Hash-ne$userHash){throw '当前目标安装改动了未选变体或用户文件。'}
$receipt=Get-Content -LiteralPath $receiptPath -Raw|ConvertFrom-Json
if(-not$receipt.installed-or$receipt.preservedFiles-ne2){throw '安装回执没有确认两份保留文件。'}
foreach($file in $receipt.files){
    if((Get-FileHash -LiteralPath (Join-Path $target $file.path)).Hash.ToLowerInvariant()-cne$file.sha256){throw "安装后哈希不符：$($file.path)"}
}
Write-Host "INSTALL_CURRENT_TARGET_CHECKS_OK cases=3 receipt=$receiptPath"
