# 用途：把无前置的真实产物检查及其构建缓存、日志留在 B 盘。
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$CoreAssembly,
    [Parameter(Mandatory = $true)][string]$GameDataDirectory,
    [Parameter(Mandatory = $true)][string]$AdapterAssembly,
    [string]$GodotApiDirectory,
    [string]$RunName = ('assembly-' + (Get-Date -Format 'yyyyMMdd-HHmmss'))
)

$ErrorActionPreference = 'Stop'
$repo = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../../..'))
$output = Join-Path $repo '_build_out/optional-ritsulib'
if (-not $output.StartsWith('B:\', [StringComparison]::OrdinalIgnoreCase)) { throw '验证输出必须位于 B 盘。' }
$run = Join-Path $output $RunName
if (Test-Path -LiteralPath $run) { throw ('证据目录已存在：' + $run) }
$null = New-Item -ItemType Directory -Path $run -Force
$env:DOTNET_CLI_HOME = Join-Path $output 'dotnet-home'
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = '1'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:TEMP = Join-Path $output 'temp'
$env:TMP = $env:TEMP
$null = New-Item -ItemType Directory -Path $env:TEMP -Force

& dotnet build (Join-Path $PSScriptRoot 'AstralUiOptionalDependencyChecks.csproj') --nologo -v minimal `
    ('-p:BaseIntermediateOutputPath=' + (Join-Path $output 'checker-obj/')) `
    ('-p:OutputPath=' + (Join-Path $output 'checker-bin/')) *> (Join-Path $run 'build.log')
if ($LASTEXITCODE -ne 0) { throw ('检查器构建失败：' + (Join-Path $run 'build.log')) }
$arguments = @((Join-Path $output 'checker-bin/AstralUiOptionalDependencyChecks.dll'), $CoreAssembly, $GameDataDirectory)
if ($GodotApiDirectory) { $arguments += $GodotApiDirectory }
$arguments += @('--adapter', $AdapterAssembly)
& dotnet @arguments 1> (Join-Path $run 'console.log') 2> (Join-Path $run 'errors.log')
if ($LASTEXITCODE -ne 0) { throw ('真实产物检查失败：' + (Join-Path $run 'errors.log')) }
$console = Get-Content -LiteralPath (Join-Path $run 'console.log') -Raw
# 原生游戏依赖可能在静态初始化时输出诊断，保留原日志并单独提取检查器的结构化结果。
$jsonStart = $console.IndexOf('{')
if ($jsonStart -lt 0) { throw '检查器没有输出 JSON 结果。' }
$result = $console.Substring($jsonStart) | ConvertFrom-Json
if (-not $result.success) { throw '真实产物检查没有报告成功。' }
$result | ConvertTo-Json -Depth 10 | Set-Content -LiteralPath (Join-Path $run 'result.json') -Encoding UTF8
Get-Content -LiteralPath (Join-Path $run 'result.json') -Raw
