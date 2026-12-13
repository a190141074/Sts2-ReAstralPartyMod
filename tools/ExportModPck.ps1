# 此脚本将 PCK 导出到唯一临时文件，校验成功后才替换正式产物。
param(
    [Parameter(Mandatory = $true)]
    [string]$GodotEditorPath,

    [Parameter(Mandatory = $true)]
    [string]$ProjectDir,

    [Parameter(Mandatory = $true)]
    [string]$Preset,

    [Parameter(Mandatory = $true)]
    [string]$PckPath
)

$ErrorActionPreference = 'Stop'

$godot = Get-Item -LiteralPath $GodotEditorPath -ErrorAction Stop
if ($godot.PSIsContainer) {
    throw "Godot editor path is not a file: $GodotEditorPath"
}
$resolvedProjectDir = (Resolve-Path -LiteralPath $ProjectDir -ErrorAction Stop).Path
$finalPckPath = [System.IO.Path]::GetFullPath($PckPath)
$outputDirectory = [System.IO.Path]::GetDirectoryName($finalPckPath)
[System.IO.Directory]::CreateDirectory($outputDirectory) | Out-Null
$extension = [System.IO.Path]::GetExtension($finalPckPath)
$baseName = [System.IO.Path]::GetFileNameWithoutExtension($finalPckPath)
$stagedName = '{0}.exporting.{1}{2}' -f $baseName, [Guid]::NewGuid().ToString('N'), $extension
$stagedPckPath = Join-Path $outputDirectory $stagedName
$validatorPath = Join-Path $PSScriptRoot 'ValidateExportResources.ps1'

try {
    & $godot.FullName --headless --path $resolvedProjectDir --export-pack $Preset $stagedPckPath
    $exportExitCode = $LASTEXITCODE
    if ($exportExitCode -ne 0) {
        throw "Godot PCK export failed with exit code $exportExitCode."
    }
    if (-not (Test-Path -LiteralPath $stagedPckPath -PathType Leaf)) {
        throw "Godot reported success but did not produce a new staged PCK: $stagedPckPath"
    }

    & $validatorPath -ProjectDir $resolvedProjectDir -PckPath $stagedPckPath

    if ([System.IO.File]::Exists($finalPckPath)) {
        # Windows 的 File.Replace 要求有效备份路径；使用同目录唯一备份原子替换后立即清理。
        $backupPckPath = Join-Path $outputDirectory ('{0}.replaced.{1}.bak' -f $baseName, [Guid]::NewGuid().ToString('N'))
        [System.IO.File]::Replace($stagedPckPath, $finalPckPath, $backupPckPath)
        [System.IO.File]::Delete($backupPckPath)
    } else {
        [System.IO.File]::Move($stagedPckPath, $finalPckPath)
    }
    Write-Output "Validated and promoted PCK: $finalPckPath"
} finally {
    if ([System.IO.File]::Exists($stagedPckPath)) {
        Remove-Item -LiteralPath $stagedPckPath -Force
    }
}
