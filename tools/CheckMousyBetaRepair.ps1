# 用途：执行鼠鼠β聚焦检查，并在独立无窗口 Godot 项目中核验产物。
# 作者：待填写。
# 修改记录：2026-11-06，增加可复现的本地化、模型和选择收尾验证入口。
param(
    [string]$Sts2Dir = 'D:\Steam\steamapps\common\Slay the Spire 2',
    [string]$GodotEditor = 'D:\MOD\杀戮尖塔2mod制作\megadot-4.5.1-m.8-windows-x86_64-llvm-editor-csharp\MegaDot_v4.5.1-stable_mono_win64_console.exe'
)

$ErrorActionPreference = 'Stop'
$repairRoot = Split-Path -Parent $PSScriptRoot
$repairAssemblyRoot = Join-Path $repairRoot '.godot\mono\temp\bin\Debug'
$repairChecks = Join-Path $repairRoot 'doc\tests\MousyBetaChecks\MousyBetaChecks.csproj'
& dotnet run --project $repairChecks -- $repairAssemblyRoot $repairRoot
if ($LASTEXITCODE -ne 0) { throw '鼠鼠β程序集聚焦检查失败。' }
$env:PYTHONIOENCODING = 'utf-8'
& python (Join-Path $repairRoot 'tools\VerifyMousyBetaPck.py') --root $repairRoot
if ($LASTEXITCODE -ne 0) { throw '鼠鼠β实际 PCK 内容检查失败。' }
if (-not (Test-Path -LiteralPath $GodotEditor)) { throw '无窗口 Godot 编辑器不存在。' }

# 测试项目只在独立临时目录启动，不运行游戏入口，也不使用游戏存档目录。
$repairHarness = Join-Path $env:TEMP ('MousyBetaGodotRepair-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $repairHarness | Out-Null
Get-ChildItem -LiteralPath (Join-Path $repairRoot 'doc\tests\MousyBetaGodot') -Filter '*.cs' |
    ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination $repairHarness }
$repairReferences = Get-ChildItem -LiteralPath $repairAssemblyRoot -Filter '*.dll' |
    Where-Object Name -ne 'GodotSharp.dll' | ForEach-Object {
        '<Reference Include="' + [Security.SecurityElement]::Escape($_.BaseName) + '"><HintPath>' +
        [Security.SecurityElement]::Escape($_.FullName) + '</HintPath><Private>true</Private></Reference>'
    }
$repairProject = '<Project Sdk="Godot.NET.Sdk/4.5.1"><PropertyGroup><TargetFramework>net9.0</TargetFramework><EnableDynamicLoading>true</EnableDynamicLoading><Nullable>enable</Nullable></PropertyGroup><ItemGroup>' +
    ($repairReferences -join "`n") + '</ItemGroup></Project>'
[IO.File]::WriteAllText((Join-Path $repairHarness 'MousyBetaGodotRepair.csproj'), $repairProject, [Text.UTF8Encoding]::new($false))
[IO.File]::WriteAllText((Join-Path $repairHarness 'project.godot'), @'
config_version=5
[application]
config/name="MousyBetaGodotRepair"
run/main_scene="res://Harness.tscn"
config/use_custom_user_dir=true
config/custom_user_dir_name="MousyBetaGodotRepair"
[dotnet]
project/assembly_name="MousyBetaGodotRepair"
[rendering]
renderer/rendering_method="gl_compatibility"
'@, [Text.UTF8Encoding]::new($false))
[IO.File]::WriteAllText((Join-Path $repairHarness 'Harness.tscn'), @'
[gd_scene load_steps=2 format=3]
[ext_resource type="Script" path="res://Harness.cs" id="1"]
[node name="Harness" type="Node"]
script = ExtResource("1")
'@, [Text.UTF8Encoding]::new($false))
& dotnet build (Join-Path $repairHarness 'MousyBetaGodotRepair.csproj') --nologo
if ($LASTEXITCODE -ne 0) { throw '鼠鼠β隔离检查项目构建失败。' }
$env:MOUSY_BETA_TEST_ROOT = $repairRoot
$env:MOUSY_BETA_GAME_PCK = Join-Path $Sts2Dir 'SlayTheSpire2.pck'
$repairLogDirectory = Join-Path $repairRoot '_build_out\test-artifacts\mousy-beta\latest'
New-Item -ItemType Directory -Path $repairLogDirectory -Force | Out-Null
$repairGodotLog = Join-Path $repairLogDirectory 'mousy-beta-godot-repair.log'
& $GodotEditor --headless --path $repairHarness --log-file $repairGodotLog
if ($LASTEXITCODE -ne 0) { throw '鼠鼠β无窗口 Godot 检查失败。' }
if (Select-String -LiteralPath $repairGodotLog -Pattern '^ERROR:|MOUSY_BETA_GODOT_FAIL' -Quiet) {
    throw '鼠鼠β隔离引擎日志含错误，不能以检查退出码为通过依据。'
}
