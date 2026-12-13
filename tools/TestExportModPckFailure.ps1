# 此检查用失败的模拟导出器验证旧 PCK 不会掩盖导出失败或无产物成功。
$ErrorActionPreference = 'Stop'
$projectDir = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$verifyRoot = (Resolve-Path (Join-Path $projectDir '_build_verify')).Path
$testRoot = [System.IO.Path]::GetFullPath((Join-Path $verifyRoot ("pck-export-regression-" + [Guid]::NewGuid().ToString('N'))))
$verifyPrefix = $verifyRoot.TrimEnd([System.IO.Path]::DirectorySeparatorChar) + [System.IO.Path]::DirectorySeparatorChar
if (-not $testRoot.StartsWith($verifyPrefix, [StringComparison]::OrdinalIgnoreCase)) {
    throw "Regression-test path escaped the verification directory: $testRoot"
}
[System.IO.Directory]::CreateDirectory($testRoot) | Out-Null
$exportScript = Join-Path $PSScriptRoot 'ExportModPck.ps1'
$finalPck = Join-Path $testRoot 'existing.pck'
$originalBytes = [Text.Encoding]::UTF8.GetBytes('old-pck-must-survive')
[System.IO.File]::WriteAllBytes($finalPck, $originalBytes)

function Assert-ExportFailsWithoutReplacingOldPck([string]$FakeGodotPath, [string]$ExpectedError) {
    try {
        & $exportScript -GodotEditorPath $FakeGodotPath -ProjectDir $projectDir -Preset 'Windows Desktop' -PckPath $finalPck
        throw 'The PCK export unexpectedly succeeded.'
    } catch {
        if ($_.Exception.Message -eq 'The PCK export unexpectedly succeeded.') {
            throw
        }
        if ($_.Exception.Message -notmatch $ExpectedError) {
            throw "Unexpected export error: $($_.Exception.Message)"
        }
    }
    $currentBytes = [System.IO.File]::ReadAllBytes($finalPck)
    if ([Convert]::ToBase64String($currentBytes) -ne [Convert]::ToBase64String($originalBytes)) {
        throw 'The old PCK changed after a failed export.'
    }
    if (Get-ChildItem -LiteralPath $testRoot -Filter '*.exporting.*.pck' -File) {
        throw 'A failed export left a staged PCK behind.'
    }
}

try {
    $nonzeroGodot = Join-Path $testRoot 'godot-nonzero.cmd'
    $nonzeroBody = '@echo off' + [Environment]::NewLine + 'exit /b 23' + [Environment]::NewLine
    [System.IO.File]::WriteAllText($nonzeroGodot, $nonzeroBody, [Text.Encoding]::ASCII)
    Assert-ExportFailsWithoutReplacingOldPck $nonzeroGodot 'exit code 23'

    $silentGodot = Join-Path $testRoot 'godot-no-output.cmd'
    $silentBody = '@echo off' + [Environment]::NewLine + 'exit /b 0' + [Environment]::NewLine
    [System.IO.File]::WriteAllText($silentGodot, $silentBody, [Text.Encoding]::ASCII)
    Assert-ExportFailsWithoutReplacingOldPck $silentGodot 'did not produce a new staged PCK'
    Write-Output 'PASS: failed or empty exports preserve the existing PCK and leave no staging artifact.'
} finally {
    if (Test-Path -LiteralPath $testRoot) {
        Remove-Item -LiteralPath $testRoot -Recurse -Force
    }
}
