# 用途：在 B 盘独立 Godot 项目中验证指定生产 DLL/PCK 的人格入口运输及生命周期。
param(
    [string]$BundleDir,
    [string]$ModAssemblyPath,
    [string]$ModPckPath,
    [string]$LogTag = 'latest',
    [string]$Sts2Dir = 'D:\Steam\steamapps\common\Slay the Spire 2',
    [string]$GodotEditor = 'D:\MOD\杀戮尖塔2mod制作\megadot-4.5.1-m.8-windows-x86_64-llvm-editor-csharp\MegaDot_v4.5.1-stable_mono_win64_console.exe'
)
$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
if (-not $BundleDir -and (-not $ModAssemblyPath -or -not $ModPckPath)) {
    throw '请显式指定 BundleDir，或同时指定待测 ModAssemblyPath 和 ModPckPath。'
}
if (-not $ModAssemblyPath -or -not $ModPckPath) {
    [xml]$projectConfig = Get-Content -LiteralPath (Join-Path $repo 'ReAstralPartyMod.csproj') -Raw
    $currentTarget = $projectConfig.SelectSingleNode('/Project/PropertyGroup/GameCompatTarget').InnerText
    if (-not $ModAssemblyPath) { $ModAssemblyPath = Join-Path $BundleDir "lib/$currentTarget/ReAstralPartyMod.dll" }
    if (-not $ModPckPath) { $ModPckPath = Join-Path $BundleDir "lib/$currentTarget/ReAstralPartyMod.pck" }
}
foreach ($path in @($ModAssemblyPath, $ModPckPath, $GodotEditor)) {
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { throw "缺少测试依赖：$path" }
}
if ($LogTag -notmatch '^[a-zA-Z0-9_-]+$') { throw 'LogTag 只能包含字母、数字、下划线和连字符。' }
$output = Join-Path $repo ('_build_out/test-artifacts/persona-entry/' + $LogTag)
$harness = Join-Path $output 'harness'
$buildLog = Join-Path $output 'build.log'
$engineLog = Join-Path $output 'godot.log'
New-Item -ItemType Directory -Force -Path $harness | Out-Null
$utf8 = [Text.UTF8Encoding]::new($false)
Get-ChildItem -LiteralPath (Join-Path $repo 'doc/tests/PersonaEntryGodot') -Filter '*.cs' |
    ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination $harness }
# 0.115 的游戏包不附带 C# 源文件。编辑器先打开脚本路径，再用 sts2.dll 中的已注册类型实例化节点。
# 只在隔离项目内补足路径，保留真实场景加载、类型断言和引擎错误检查。
foreach ($scriptName in @(
    'Screens/MainMenu/NSubmenu',
    'Screens/CharacterSelect/NCharacterSelectScreen',
    'Screens/Dread/NDreadScreen'
)) {
    $scriptFile = Join-Path $harness "src/Core/Nodes/$scriptName.cs"
    if (-not (Test-Path -LiteralPath $scriptFile)) {
        New-Item -ItemType File -Path $scriptFile -Force | Out-Null
    }
}
$assemblyRoot = Join-Path $repo '.godot/mono/temp/bin/Debug'
$references = Get-ChildItem -LiteralPath $assemblyRoot -Filter '*.dll' |
    Where-Object Name -notin 'GodotSharp.dll', 'GodotSharpEditor.dll', 'ReAstralPartyMod.dll', 'System.IO.Hashing.dll' |
    ForEach-Object {
        '<Reference Include="' + [Security.SecurityElement]::Escape($_.BaseName) + '"><HintPath>' +
        [Security.SecurityElement]::Escape($_.FullName) + '</HintPath><Private>true</Private></Reference>'
    }
$references += '<Reference Include="ReAstralPartyMod"><HintPath>' +
    [Security.SecurityElement]::Escape([IO.Path]::GetFullPath($ModAssemblyPath)) +
    '</HintPath><Private>true</Private></Reference>'
$hashingPath = Join-Path $Sts2Dir 'data_sts2_windows_x86_64/System.IO.Hashing.dll'
$references += '<Reference Include="System.IO.Hashing"><HintPath>' +
    [Security.SecurityElement]::Escape($hashingPath) + '</HintPath><Private>true</Private></Reference>'
$project = '<Project Sdk="Godot.NET.Sdk/4.5.1"><PropertyGroup><TargetFramework>net9.0</TargetFramework><EnableDynamicLoading>true</EnableDynamicLoading><Nullable>enable</Nullable></PropertyGroup><ItemGroup>' +
    ($references -join "`n") + '</ItemGroup></Project>'
[IO.File]::WriteAllText((Join-Path $harness 'PersonaEntryGodot.csproj'), $project, $utf8)
[IO.File]::WriteAllText((Join-Path $harness 'project.godot'), @'
config_version=5
[application]
config/name="PersonaEntryGodot"
run/main_scene="res://Harness.tscn"
config/use_custom_user_dir=true
config/custom_user_dir_name="PersonaEntryGodot"
[dotnet]
project/assembly_name="PersonaEntryGodot"
[rendering]
renderer/rendering_method="gl_compatibility"
'@, $utf8)
[IO.File]::WriteAllText((Join-Path $harness 'Harness.tscn'), @'
[gd_scene load_steps=2 format=3]
[ext_resource type="Script" path="res://Harness.cs" id="1"]
[node name="Harness" type="Node"]
script = ExtResource("1")
'@, $utf8)
# 仅对子进程改用 B 盘临时和用户目录，结束后恢复调用方环境。
$savedEnvironment = @{}
foreach ($name in @('TEMP', 'TMP', 'APPDATA', 'LOCALAPPDATA', 'PERSONA_ENTRY_ROOT', 'PERSONA_ENTRY_GAME_PCK', 'PERSONA_ENTRY_MOD_PCK')) {
    $savedEnvironment[$name] = [Environment]::GetEnvironmentVariable($name)
}
try {
    foreach ($name in @('TEMP', 'TMP', 'APPDATA', 'LOCALAPPDATA')) {
        $directory = Join-Path $output ('environment/' + $name.ToLowerInvariant())
        New-Item -ItemType Directory -Force -Path $directory | Out-Null
        [Environment]::SetEnvironmentVariable($name, $directory)
    }
    $env:PERSONA_ENTRY_ROOT = $repo
    $env:PERSONA_ENTRY_GAME_PCK = Join-Path $Sts2Dir 'SlayTheSpire2.pck'
    $env:PERSONA_ENTRY_MOD_PCK = [IO.Path]::GetFullPath($ModPckPath)
    & dotnet build (Join-Path $harness 'PersonaEntryGodot.csproj') --nologo *> $buildLog
    if ($LASTEXITCODE -ne 0) {
        Get-Content -LiteralPath $buildLog -Tail 35
        throw "人格入口测试项目构建失败：$buildLog"
    }
    $copiedAssembly = Join-Path $harness '.godot/mono/temp/bin/Debug/ReAstralPartyMod.dll'
    $sourceHash = (Get-FileHash -LiteralPath $ModAssemblyPath -Algorithm SHA256).Hash
    if ((Get-FileHash -LiteralPath $copiedAssembly -Algorithm SHA256).Hash -cne $sourceHash) {
        throw '隔离项目中的生产 DLL 与指定待测产物不一致。'
    }
    [IO.File]::WriteAllText((Join-Path $output 'inputs.json'),
        ([ordered]@{ assembly = [IO.Path]::GetFullPath($ModAssemblyPath); dllSha256 = $sourceHash.ToLowerInvariant(); pck = $env:PERSONA_ENTRY_MOD_PCK; pckSha256 = (Get-FileHash -LiteralPath $ModPckPath -Algorithm SHA256).Hash.ToLowerInvariant() } |
            ConvertTo-Json), $utf8)
    & $GodotEditor --headless --path $harness --log-file $engineLog *> (Join-Path $output 'console.log')
    $engineExit = $LASTEXITCODE
    if (-not (Test-Path -LiteralPath $engineLog)) { throw 'Godot 没有生成测试日志。' }
    $failed = Select-String -LiteralPath $engineLog -Pattern '^ERROR:|PERSONA_ENTRY_GODOT_FAIL' -Quiet
    $passed = Select-String -LiteralPath $engineLog -Pattern 'PERSONA_ENTRY_GODOT_PASS' -Quiet
    if ($engineExit -ne 0 -or $failed -or -not $passed) {
        Get-Content -LiteralPath $engineLog -Tail 25
        throw "人格入口隔离 Godot 检查失败：$engineLog"
    }
    Select-String -LiteralPath $engineLog -Pattern 'PERSONA_ENTRY_GODOT_PASS' |
        ForEach-Object { Write-Host $_.Line }
    Write-Host "人格入口检查日志：$engineLog"
}
finally {
    foreach ($name in $savedEnvironment.Keys) {
        [Environment]::SetEnvironmentVariable($name, $savedEnvironment[$name])
    }
}
