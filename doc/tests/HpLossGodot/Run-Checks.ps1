# 用途：用同一套游戏和模组依赖在隔离 Godot 进程验证受击结算和地图建造队列，不接触玩家存档。
param(
    [Parameter(Mandatory)][string]$BundleDir,
    [string]$GameDir = 'D:\Steam\steamapps\common\Slay the Spire 2',
    [string]$HashingPath,
    [string]$GodotEditor = 'D:\MOD\杀戮尖塔2mod制作\megadot-4.5.1-m.8-windows-x86_64-llvm-editor-csharp\MegaDot_v4.5.1-stable_mono_win64_console.exe'
)
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path -LiteralPath "$PSScriptRoot/../../..").Path
[xml]$projectConfig = Get-Content -LiteralPath "$repo/ReAstralPartyMod.csproj" -Raw
$currentTarget = $projectConfig.SelectSingleNode('/Project/PropertyGroup/GameCompatTarget').InnerText
$assemblyDir = Join-Path $repo '.godot/mono/temp/bin/Debug'
$assembly = (Resolve-Path -LiteralPath "$BundleDir/lib/$currentTarget/ReAstralPartyMod.dll").Path
$modPck = Join-Path $BundleDir "lib/$currentTarget/ReAstralPartyMod.pck"
if ((Get-FileHash -LiteralPath "$assemblyDir/sts2.dll").Hash -ne
    (Get-FileHash -LiteralPath "$GameDir/data_sts2_windows_x86_64/sts2.dll").Hash) {
    throw '测试依赖与当前游戏程序集不一致，请先构建当前目标。'
}
if (!$HashingPath) { $HashingPath = Join-Path $GameDir 'data_sts2_windows_x86_64/System.IO.Hashing.dll' }
$gamePck = (Resolve-Path -LiteralPath "$GameDir/SlayTheSpire2.pck").Path
$modPckPath = (Resolve-Path -LiteralPath $ModPck).Path
$refs = Get-ChildItem -LiteralPath $AssemblyDir -Filter '*.dll' | Where-Object Name -NotIn 'GodotSharp.dll', 'GodotSharpEditor.dll', 'System.IO.Hashing.dll', 'ReAstralPartyMod.dll'
$refs = @($refs) + (Get-Item -LiteralPath $HashingPath, $assembly)
$references = foreach ($file in $refs) {
    '<Reference Include="' + $file.BaseName + '"><HintPath>' + [Security.SecurityElement]::Escape($file.FullName) + '</HintPath></Reference>'
}
$output = Join-Path $repo ('_build_out/test-artifacts/hp-loss/' + [guid]::NewGuid().ToString('N'))
$harness = (New-Item -ItemType Directory -Path "$output/harness").FullName
Write-Host "伤害与建造检查记录 $output"
Copy-Item -LiteralPath "$PSScriptRoot/Harness.cs", "$PSScriptRoot/../TokenRelicOutlineGodot/ModelSetup.cs" -Destination $harness
$project = '<Project Sdk="Godot.NET.Sdk/4.5.1"><PropertyGroup><TargetFramework>net9.0</TargetFramework><EnableDynamicLoading>true</EnableDynamicLoading><Nullable>enable</Nullable></PropertyGroup><ItemGroup>' + ($references -join "`n") + '</ItemGroup></Project>'
[IO.File]::WriteAllText("$harness/HpLossChecks.csproj", $project)
[IO.File]::WriteAllText("$harness/project.godot", @"
config_version=5
[application]
config/name="HpLossChecks"
run/main_scene="res://Harness.tscn"
[dotnet]
project/assembly_name="HpLossChecks"
[rendering]
renderer/rendering_method="gl_compatibility"
"@, [Text.UTF8Encoding]::new($false))
[IO.File]::WriteAllText("$harness/Harness.tscn", @"
[gd_scene load_steps=2 format=3]
[ext_resource type="Script" path="res://Harness.cs" id="1"]
[node name="Harness" type="Node"]
script = ExtResource("1")
"@, [Text.UTF8Encoding]::new($false))
$previous = @{}
foreach ($key in @('TEMP','TMP','APPDATA','LOCALAPPDATA','HP_ROOT','HP_GAME_PCK','HP_MOD_PCK')) {
    $previous[$key] = [Environment]::GetEnvironmentVariable($key)
}
try {
    foreach ($key in @('TEMP','TMP','APPDATA','LOCALAPPDATA')) {
        $directory = New-Item -ItemType Directory -Path "$output/$key"
        [Environment]::SetEnvironmentVariable($key, $directory.FullName)
    }
    $env:HP_ROOT = $repo
    $env:HP_GAME_PCK = $gamePck
    $env:HP_MOD_PCK = $modPckPath
    & dotnet build "$harness/HpLossChecks.csproj" --nologo *> "$output/build.log"
    if ($LASTEXITCODE -ne 0) { Get-Content -LiteralPath "$output/build.log"; throw '隔离测试项目构建失败。' }
    if ((Get-FileHash -LiteralPath $assembly).Hash -ne (Get-FileHash -LiteralPath "$harness/.godot/mono/temp/bin/Debug/ReAstralPartyMod.dll").Hash) {
        throw '待测 DLL 的哈希与加载副本不匹配。'
    }
    & $GodotEditor --headless --path $harness --log-file "$output/godot.log" *> "$output/console.log"
    $exitCode = $LASTEXITCODE
    $log = Join-Path $output 'godot.log'
    if ($exitCode -ne 0 -or (Select-String -LiteralPath $log -Pattern '^ERROR:|^SCRIPT ERROR:|HP_FAIL' -Quiet) -or
        !(Select-String -LiteralPath $log -Pattern '^HP_PASS' -Quiet)) {
        Get-Content -LiteralPath $log -Tail 24
        throw '伤害与建造验证未通过。'
    }
    Select-String -LiteralPath $log -Pattern 'Patch application complete|^HP_PASS' |
        ForEach-Object { Write-Host $_.Line }
}
finally {
    foreach ($key in $previous.Keys) { [Environment]::SetEnvironmentVariable($key, $previous[$key]) }
}
