param(
    [Parameter(Mandatory = $true)]
    [string]$ProjectDir,

    [Parameter(Mandatory = $true)]
    [string]$PckPath
)

$ErrorActionPreference = 'Stop'

$requiredResources = @(
    'ReAstralPartyMod/vfx/random_number_clash/point.tscn',
    'ReAstralPartyMod/vfx/random_number_clash/clash_library.res',
    'ReAstralPartyMod/vfx/random_number_clash/visual.gd',
    'ReAstralPartyMod/vfx/random_number_clash/digits/sdf.gdshader',
    'ReAstralPartyMod/vfx/random_number_clash/media/hp02_TMP-alpha-sdf.png',
    'ReAstralPartyMod/images/ui/top_bar/health.png',
    'ReAstralPartyMod/images/ui/top_bar/gold.png',
    'ReAstralPartyMod/images/ui/top_bar/cards.png',
    'ReAstralPartyMod/images/ui/top_bar/floor.png',
    'ReAstralPartyMod/images/ui/top_bar/timer.png',
    'ReAstralPartyMod/images/ui/top_bar/stripes.png',
    'ReAstralPartyMod/images/ui/lobby_character/background.png',
    'ReAstralPartyMod/images/ui/lobby_character/panel.png',
    'ReAstralPartyMod/images/ui/lobby_character/adjust_view.png',
    'ReAstralPartyMod/images/ui/lobby_character/preview_layout.png',
    'ReAstralPartyMod/images/ui/lobby_character/export_profile.png',
    'ReAstralPartyMod/images/ui/lobby_character/confirm_normal.png',
    'ReAstralPartyMod/images/ui/lobby_character/confirm_hover.png',
    'ReAstralPartyMod/images/ui/lobby_character/info.png',
    'ReAstralPartyMod/images/ui/lobby_character/info_hover.png',
    'ReAstralPartyMod/images/ui/lobby_character/health.png',
    'ReAstralPartyMod/images/ui/lobby_character/gold.png',
    'ReAstralPartyMod/images/ui/lobby_character/rank.png',
    'ReAstralPartyMod/images/ui/lobby_character/you.png',
    'ReAstralPartyMod/images/ui/lobby_character/nameplate_default.png',
    'ReAstralPartyMod/images/ui/lobby_character/ok1.png',
    'ReAstralPartyMod/images/ui/lobby_character/ok2.png',
    'ReAstralPartyMod/images/ui/lobby_character/ok3.png',
    'ReAstralPartyMod/images/ui/lobby_character/ok4.png',
    'ReAstralPartyMod/images/relic/token_build_fortune_tree.png',
    'ReAstralPartyMod/images/relic/token_build_celestial_starfruit.png',
    'ReAstralPartyMod/images/relic/token_build_fragrant_peacht.png',
    'ReAstralPartyMod/images/relic/token_build_swiftshroom.png',
    'ReAstralPartyMod/images/platform/platform_build_fortune_tree.png',
    'ReAstralPartyMod/images/platform/platform_build_celestial_starfruit.png',
    'ReAstralPartyMod/images/platform/platform_build_fragrant_peacht.png',
    'ReAstralPartyMod/images/platform/platform_build_swiftshroom.png',
    'ReAstralPartyMod/images/relic/token_colorful_boxing_glove_real.png',
    'ReAstralPartyMod/images/ui/relic_real_colorful.png',
    'ReAstralPartyMod/images/ui/global_switching_settings.png',
    'ReAstralPartyMod/images/ui/ui_setting.png',
    'ReAstralPartyMod/images/ui/person_choose.png',
    'ReAstralPartyMod/images/background/starting_person_pelic_selection_screen.png',
    'ReAstralPartyMod/images/enchantments/mini_lulu_enchantment.png',
    'ReAstralPartyMod/images/enchantments/astral_cooldown_enchantment.png',
    'ReAstralPartyMod/images/enchantments/essence_eye_of_sun_enchantment.png',
    'ReAstralPartyMod/images/enchantments/essence_paranoid_enchantment.png',
    'ReAstralPartyMod/images/enchantments/essence_sacred_faith_enchantment.png',
    'ReAstralPartyMod/images/enchantments/tetra_warforge_enchantment.png',
    'ReAstralPartyMod/images/relic/person_midnight_flash.png',
    'ReAstralPartyMod/images/card_portraits/skill_unstoppable.png',
    'ReAstralPartyMod/images/card_portraits/skill_mud_truck_crash.png',
    'ReAstralPartyMod/images/powers/ready_to_strike_power.png'
)

$requiredResources += @(
    'ReAstralPartyMod/vfx/random_number_clash/timelines.json',
    'ReAstralPartyMod/vfx/random_number_clash/audio/point_change.wav',
    'ReAstralPartyMod/vfx/random_number_clash/audio/max_point.wav'
)
$requiredResources += @(0..9 | ForEach-Object { "ReAstralPartyMod/vfx/random_number_clash/digits/digit_$_.tres" })
$requiredResources += @(0..5 | ForEach-Object { 'ReAstralPartyMod/vfx/random_number_clash/textures/Common_Internal/bczmcf-{0:000}.png' -f $_ })
$requiredResources += @(1..150 | ForEach-Object { 'ReAstralPartyMod/vfx/gawu_cut_high_damage/frames/{0:000000}.webp.bytes' -f $_ })

if (-not (Test-Path -LiteralPath $PckPath -PathType Leaf)) {
    throw "PCK was not produced: $PckPath"
}

$pckBytes = [System.IO.File]::ReadAllBytes($PckPath)
$pckText = [System.Text.Encoding]::GetEncoding(28591).GetString($pckBytes)

# 包索引路径按四字节对齐；长度恰好对齐时没有零终止符，须核对前置长度而非猜测结尾。
function Test-PckIndexPath([string]$RelativePath) {
    $pathLength = [System.Text.Encoding]::UTF8.GetByteCount($RelativePath)
    $paddedLength = [int]([Math]::Ceiling($pathLength / 4.0) * 4)
    $position = 0
    while (($position = $pckText.IndexOf($RelativePath, $position, [System.StringComparison]::Ordinal)) -ge 0) {
        if ($position -ge 4 -and [BitConverter]::ToUInt32($pckBytes, $position - 4) -eq $paddedLength) { return $true }
        $position += $RelativePath.Length
    }
    return $false
}

$actionTextureHashes = @{}
foreach ($relativePath in $requiredResources) {
    $resourcePath = Join-Path $ProjectDir $relativePath
    if (-not (Test-Path -LiteralPath $resourcePath -PathType Leaf)) {
        throw "Required resource is missing: $relativePath"
    }

    # 高伤害影片直接加载无损WebP字节，必须完整打入150帧，不能只检查首尾或源目录。
    if ($relativePath.EndsWith('.webp.bytes', [StringComparison]::Ordinal)) {
        $frameBytes = [IO.File]::ReadAllBytes($resourcePath)
        if ($frameBytes.Length -lt 12 -or
            [Text.Encoding]::ASCII.GetString($frameBytes, 0, 4) -cne 'RIFF' -or
            [Text.Encoding]::ASCII.GetString($frameBytes, 8, 4) -cne 'WEBP' -or
            -not (Test-PckIndexPath $relativePath)) {
            throw "Exported PCK is missing a valid lossless movie frame: $relativePath"
        }
        continue
    }

    # 拼点同时依赖原生场景、动画库和数字材质；非纹理资源也必须真实进入 PCK。
    if ([System.IO.Path]::GetExtension($resourcePath) -ne '.png') {
        # Godot 会将文本场景与 AtlasTexture 导出为二进制资源，并在包索引保留原路径的 remap。
        $hasSourcePath = $pckText.IndexOf("res://$relativePath", [System.StringComparison]::Ordinal) -ge 0
        $hasRemapPath = $pckText.IndexOf("$relativePath.remap", [System.StringComparison]::Ordinal) -ge 0
        # 原始 JSON 在包索引中不带 res://，导入音频则保留 .import 与 .sample。
        $hasRawIndex = Test-PckIndexPath $relativePath
        $hasImportIndex = Test-PckIndexPath ($relativePath + '.import')
        if (-not $hasSourcePath -and -not $hasRemapPath -and -not $hasRawIndex -and -not $hasImportIndex) {
            throw "Exported PCK does not contain required resource path: res://$relativePath"
        }
        if ([System.IO.Path]::GetExtension($resourcePath) -eq '.wav') {
            $metadata = Get-Content -LiteralPath ($resourcePath + '.import') -Raw
            $sample = [regex]::Match($metadata, 'res://(\.godot/imported/[^"\]]+\.sample)')
            if (-not $sample.Success -or -not (Test-PckIndexPath $sample.Groups[1].Value)) {
                throw "Exported PCK does not contain imported audio data: $relativePath"
            }
        }
        continue
    }

    $pngBytes = [System.IO.File]::ReadAllBytes($resourcePath)
    if ($pngBytes.Length -lt 8 -or
        $pngBytes[0] -ne 0x89 -or $pngBytes[1] -ne 0x50 -or
        $pngBytes[2] -ne 0x4E -or $pngBytes[3] -ne 0x47) {
        throw "Required resource is not a valid PNG: $relativePath"
    }

    $importPath = "$resourcePath.import"
    $importText = Get-Content -LiteralPath $importPath -Raw
    if ($importText -notmatch '(?m)^\[remap\]$' -or
        $importText -notmatch '(?m)^importer="texture"$' -or
        $importText -notmatch '(?m)^source_file="res://') {
        throw "Godot import metadata is incomplete: $relativePath.import"
    }

    $ctexMatch = [regex]::Match($importText, 'res://\.godot/imported/([^"\]]+\.ctex)')
    if (-not $ctexMatch.Success -or -not (Test-Path -LiteralPath (Join-Path $ProjectDir ".godot/imported/$($ctexMatch.Groups[1].Value)") -PathType Leaf)) {
        throw "Godot imported texture is missing: $relativePath"
    }

    # 两个操作图标曾因旧导入缓存变成同图，必须核对源摘要和实际纹理，不能只查路径存在。
    if ($relativePath -in @('ReAstralPartyMod/images/ui/lobby_character/adjust_view.png', 'ReAstralPartyMod/images/ui/lobby_character/preview_layout.png')) {
        $texturePath = Join-Path $ProjectDir ".godot/imported/$($ctexMatch.Groups[1].Value)"
        $md5Provider = [System.Security.Cryptography.MD5]::Create()
        $sourceMd5 = [System.BitConverter]::ToString($md5Provider.ComputeHash($pngBytes)).Replace('-', '').ToLowerInvariant()
        $md5Provider.Dispose()
        $cacheMd5 = Get-Content -LiteralPath ([System.IO.Path]::ChangeExtension($texturePath, '.md5')) -Raw
        if ($cacheMd5 -notmatch ('source_md5="' + $sourceMd5 + '"')) {
            throw "Lobby action texture import is stale: $relativePath"
        }
        $sha256Provider = [System.Security.Cryptography.SHA256]::Create()
        $actionTextureHashes[$relativePath] = [System.Convert]::ToBase64String($sha256Provider.ComputeHash([System.IO.File]::ReadAllBytes($texturePath)))
        $sha256Provider.Dispose()
    }

    if ($pckText.IndexOf("res://$relativePath", [System.StringComparison]::Ordinal) -lt 0) {
        throw "Exported PCK does not contain required resource path: res://$relativePath"
    }
}

if ($actionTextureHashes.Count -ne 2 -or @($actionTextureHashes.Values)[0] -eq @($actionTextureHashes.Values)[1]) {
    throw 'Crop and preview imported textures must be different.'
}

Write-Host "Validated $($requiredResources.Count) required exported Godot resources."
