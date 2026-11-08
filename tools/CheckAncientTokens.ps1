#Requires -Version 7.0
# 用途：只运行先古筹码的隔离引擎检查，不使用玩家存档或启动游戏入口。
param(
    [string]$Sts2Dir = 'D:\Steam\steamapps\common\Slay the Spire 2',
    [string]$GodotEditor = 'D:\MOD\杀戮尖塔2mod制作\megadot-4.5.1-m.8-windows-x86_64-llvm-editor-csharp\MegaDot_v4.5.1-stable_mono_win64_console.exe',
    [switch]$CombatOnly
)

$ErrorActionPreference = 'Stop'
$ancientRoot = Split-Path -Parent $PSScriptRoot
$ancientAssemblyRoot = Join-Path $ancientRoot '.godot\mono\temp\bin\Debug'
if (-not (Test-Path -LiteralPath $GodotEditor)) { throw '无窗口 Godot 编辑器不存在。' }

# 测试项目只在独立临时目录启动，不运行游戏入口，也不使用游戏存档目录。
$ancientHarness = Join-Path $env:TEMP ('AncientTokenGodotChecks-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $ancientHarness | Out-Null
Get-ChildItem -LiteralPath (Join-Path $ancientRoot 'doc\tests\AncientTokenGodot') -Filter '*.cs' |
    ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination $ancientHarness }
$ancientReferences = Get-ChildItem -LiteralPath $ancientAssemblyRoot -Filter '*.dll' |
    Where-Object Name -ne 'GodotSharp.dll' | ForEach-Object {
        '<Reference Include="' + [Security.SecurityElement]::Escape($_.BaseName) + '"><HintPath>' +
        [Security.SecurityElement]::Escape($_.FullName) + '</HintPath><Private>true</Private></Reference>'
    }
$ancientProject = '<Project Sdk="Godot.NET.Sdk/4.5.1"><PropertyGroup><TargetFramework>net9.0</TargetFramework><EnableDynamicLoading>true</EnableDynamicLoading><Nullable>enable</Nullable></PropertyGroup><ItemGroup>' +
    ($ancientReferences -join "`n") + '</ItemGroup></Project>'
[IO.File]::WriteAllText((Join-Path $ancientHarness 'AncientTokenGodotChecks.csproj'), $ancientProject, [Text.UTF8Encoding]::new($false))
[IO.File]::WriteAllText((Join-Path $ancientHarness 'project.godot'), @'
config_version=5
[application]
config/name="AncientTokenGodotChecks"
run/main_scene="res://Harness.tscn"
config/use_custom_user_dir=true
config/custom_user_dir_name="AncientTokenGodotChecks"
[dotnet]
project/assembly_name="AncientTokenGodotChecks"
[rendering]
renderer/rendering_method="gl_compatibility"
'@, [Text.UTF8Encoding]::new($false))
[IO.File]::WriteAllText((Join-Path $ancientHarness 'Harness.tscn'), @'
[gd_scene load_steps=2 format=3]
[ext_resource type="Script" path="res://Harness.cs" id="1"]
[node name="Harness" type="Node"]
script = ExtResource("1")
'@, [Text.UTF8Encoding]::new($false))
& dotnet build (Join-Path $ancientHarness 'AncientTokenGodotChecks.csproj') --nologo
if ($LASTEXITCODE -ne 0) { throw '先古筹码隔离检查项目构建失败。' }
$env:ANCIENT_TOKEN_TEST_ROOT = $ancientRoot
$env:ANCIENT_TOKEN_GAME_PCK = Join-Path $Sts2Dir 'SlayTheSpire2.pck'
$ancientPreviousCombatOnly = $env:ANCIENT_TOKEN_COMBAT_ONLY
$ancientLogDirectory = Join-Path $ancientRoot '_build_out\test-artifacts\ancient-token-boxing-glove\latest'
New-Item -ItemType Directory -Path $ancientLogDirectory -Force | Out-Null
$ancientGodotLog = Join-Path $ancientLogDirectory 'ancient-token-godot-checks.log'
try {
    $env:ANCIENT_TOKEN_COMBAT_ONLY = if ($CombatOnly) { '1' } else { '0' }
    & $GodotEditor --headless --path $ancientHarness --log-file $ancientGodotLog
}
finally {
    $env:ANCIENT_TOKEN_COMBAT_ONLY = $ancientPreviousCombatOnly
}
if ($LASTEXITCODE -ne 0) { throw '先古筹码无窗口 Godot 检查失败。' }
if (Select-String -LiteralPath $ancientGodotLog -Pattern '^ERROR:|ANCIENT_TOKEN_GODOT_FAIL' -Quiet) {
    throw '先古筹码隔离引擎日志含错误，不能以检查退出码为通过依据。'
}
if (-not (Select-String -LiteralPath $ancientGodotLog -Pattern '^ANCIENT_TOKEN_GODOT_PASS checks=' -Quiet)) {
    throw '先古筹码隔离检查没有报告完成。'
}
