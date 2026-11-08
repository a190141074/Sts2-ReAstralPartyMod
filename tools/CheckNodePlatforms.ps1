#Requires -Version 7.0
# 用途：只运行节点地块的隔离引擎检查，不使用玩家存档或启动游戏入口。
param(
    [string]$Sts2Dir = 'D:\Steam\steamapps\common\Slay the Spire 2',
    [string]$GodotEditor = 'D:\MOD\杀戮尖塔2mod制作\megadot-4.5.1-m.8-windows-x86_64-llvm-editor-csharp\MegaDot_v4.5.1-stable_mono_win64_console.exe'
)

$ErrorActionPreference = 'Stop'
$platformRoot = Split-Path -Parent $PSScriptRoot
$platformAssemblyRoot = Join-Path $platformRoot '.godot\mono\temp\bin\Debug'
if (-not (Test-Path -LiteralPath $GodotEditor)) { throw '无窗口 Godot 编辑器不存在。' }

# 测试项目只在独立临时目录启动，不运行游戏入口，也不使用游戏存档目录。
$platformHarness = Join-Path $env:TEMP ('NodePlatformGodotChecks-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $platformHarness | Out-Null
Get-ChildItem -LiteralPath (Join-Path $platformRoot 'doc\tests\NodePlatformGodot') -Filter '*.cs' |
    ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination $platformHarness }
$platformReferences = Get-ChildItem -LiteralPath $platformAssemblyRoot -Filter '*.dll' |
    Where-Object Name -ne 'GodotSharp.dll' | ForEach-Object {
        '<Reference Include="' + [Security.SecurityElement]::Escape($_.BaseName) + '"><HintPath>' +
        [Security.SecurityElement]::Escape($_.FullName) + '</HintPath><Private>true</Private></Reference>'
    }
$platformProject = '<Project Sdk="Godot.NET.Sdk/4.5.1"><PropertyGroup><TargetFramework>net9.0</TargetFramework><EnableDynamicLoading>true</EnableDynamicLoading><Nullable>enable</Nullable></PropertyGroup><ItemGroup>' +
    ($platformReferences -join "`n") + '</ItemGroup></Project>'
[IO.File]::WriteAllText((Join-Path $platformHarness 'NodePlatformGodotChecks.csproj'), $platformProject, [Text.UTF8Encoding]::new($false))
[IO.File]::WriteAllText((Join-Path $platformHarness 'project.godot'), @'
config_version=5
[application]
config/name="NodePlatformGodotChecks"
run/main_scene="res://Harness.tscn"
config/use_custom_user_dir=true
config/custom_user_dir_name="NodePlatformGodotChecks"
[dotnet]
project/assembly_name="NodePlatformGodotChecks"
[rendering]
renderer/rendering_method="gl_compatibility"
'@, [Text.UTF8Encoding]::new($false))
[IO.File]::WriteAllText((Join-Path $platformHarness 'Harness.tscn'), @'
[gd_scene load_steps=2 format=3]
[ext_resource type="Script" path="res://Harness.cs" id="1"]
[node name="Harness" type="Node"]
script = ExtResource("1")
'@, [Text.UTF8Encoding]::new($false))
& dotnet build (Join-Path $platformHarness 'NodePlatformGodotChecks.csproj') --nologo
if ($LASTEXITCODE -ne 0) { throw '节点地块隔离检查项目构建失败。' }
$env:NODE_PLATFORM_TEST_ROOT = $platformRoot
$env:NODE_PLATFORM_GAME_PCK = Join-Path $Sts2Dir 'SlayTheSpire2.pck'
$platformLogDirectory = Join-Path $platformRoot '_build_out\test-artifacts\node-platforms\latest'
New-Item -ItemType Directory -Path $platformLogDirectory -Force | Out-Null
$platformGodotLog = Join-Path $platformLogDirectory 'node-platform-godot-checks.log'
& $GodotEditor --headless --path $platformHarness --log-file $platformGodotLog
if ($LASTEXITCODE -ne 0) { throw '节点地块无窗口 Godot 检查失败。' }
if (Select-String -LiteralPath $platformGodotLog -Pattern '^ERROR:|NODE_PLATFORM_GODOT_FAIL' -Quiet) {
    throw '节点地块隔离引擎日志含错误，不能以检查退出码为通过依据。'
}
if (-not (Select-String -LiteralPath $platformGodotLog -Pattern '^NODE_PLATFORM_GODOT_PASS checks=' -Quiet)) {
    throw '节点地块隔离检查没有报告完成。'
}
