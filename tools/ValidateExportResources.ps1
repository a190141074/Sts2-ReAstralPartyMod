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
    'ReAstralPartyMod/images/potion/person_chest_choose.png',
    'ReAstralPartyMod/images/ui/variant_person_relic_pool.png',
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
    'ReAstralPartyMod/images/powers/ready_to_strike_power.png',
    'ReAstralPartyMod/images/powers/with_power.png',
    'ReAstralPartyMod/images/ui/rest_site/initial_point.png'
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

$script:PckEntries = New-Object 'System.Collections.Generic.Dictionary[string, object]' ([StringComparer]::Ordinal)
$script:PckTextCache = New-Object 'System.Collections.Generic.Dictionary[string, string]' ([StringComparer]::Ordinal)
$script:PckFilePath = $PckPath
$script:PckUtf8 = [System.Text.UTF8Encoding]::new($false, $true)

# Godot PCK v3 将目录放在目录偏移处，并将每个 UTF-8 路径补齐到四字节边界。
function Read-PckDirectoryIndex {
    $stream = [System.IO.File]::OpenRead($script:PckFilePath)
    $reader = New-Object System.IO.BinaryReader($stream)
    try {
        if ($stream.Length -lt 40 -or $reader.ReadUInt32() -ne 0x43504447) {
            throw 'PCK header is invalid.'
        }

        $formatVersion = $reader.ReadUInt32()
        $godotMajor = $reader.ReadUInt32()
        $godotMinor = $reader.ReadUInt32()
        $godotPatch = $reader.ReadUInt32()
        $packFlags = $reader.ReadUInt32()
        $fileBase = $reader.ReadUInt64()
        $directoryOffset = $reader.ReadUInt64()

        if ($formatVersion -ne 3) {
            throw "Unsupported PCK format version: $formatVersion (expected 3)."
        }
        if (($packFlags -band 1) -ne 0) {
            throw 'Encrypted PCK directories are not supported by this validator.'
        }
        if (($packFlags -band 4) -ne 0) {
            throw 'Sparse PCK bundles are not supported by this validator.'
        }
        if ($fileBase -gt [uint64]$stream.Length -or
            $directoryOffset -gt [uint64]($stream.Length - 4)) {
            throw 'PCK file base or directory offset is outside the file.'
        }

        $stream.Position = [long]$directoryOffset
        $fileCount = $reader.ReadUInt32()
        $maximumEntries = [Math]::Floor(($stream.Length - $stream.Position) / 40)
        if ($fileCount -gt $maximumEntries) {
            throw 'PCK directory entry count exceeds the remaining directory data.'
        }

        for ($index = 0; $index -lt $fileCount; $index++) {
            if ($stream.Length - $stream.Position -lt 4) {
                throw "PCK directory is truncated before entry $index."
            }

            $pathByteLength = $reader.ReadUInt32()
            if ($pathByteLength -lt 4 -or $pathByteLength -gt 1048576 -or ($pathByteLength % 4) -ne 0) {
                throw "PCK directory entry $index has an invalid padded path length: $pathByteLength."
            }
            if ($stream.Length - $stream.Position -lt ([long]$pathByteLength + 36)) {
                throw "PCK directory entry $index is truncated."
            }

            $pathBytes = $reader.ReadBytes([int]$pathByteLength)
            if ($pathBytes.Length -ne $pathByteLength) {
                throw "PCK directory entry $index has a truncated path."
            }
            $pathEnd = $pathBytes.Length
            while ($pathEnd -gt 0 -and $pathBytes[$pathEnd - 1] -eq 0) {
                $pathEnd--
            }
            if ($pathEnd -eq 0) {
                throw "PCK directory entry $index has an empty path."
            }

            $relativePath = $script:PckUtf8.GetString($pathBytes, 0, $pathEnd)
            if ($relativePath.IndexOf([char]0) -ge 0) {
                throw "PCK directory entry $index contains an invalid path."
            }

            $relativeOffset = $reader.ReadUInt64()
            $entrySize = $reader.ReadUInt64()
            $md5 = $reader.ReadBytes(16)
            $entryFlags = $reader.ReadUInt32()
            if ($md5.Length -ne 16) {
                throw "PCK directory entry $index has a truncated checksum."
            }

            # v3 的资源偏移相对于 file_base，读取前先验证路径、偏移和长度都位于文件范围内。
            if (($entryFlags -band 2) -eq 0) {
                $availableData = [uint64]$stream.Length - $fileBase
                if ($relativeOffset -gt $availableData -or
                    $entrySize -gt ($availableData - $relativeOffset)) {
                    throw "PCK directory entry is outside the file: $relativePath"
                }
                $absoluteOffset = [long]($fileBase + $relativeOffset)
                $absoluteSize = [long]$entrySize
                if ($script:PckEntries.ContainsKey($relativePath)) {
                    throw "PCK directory contains a duplicate path: $relativePath"
                }
                $script:PckEntries.Add($relativePath, [pscustomobject]@{
                    Offset = $absoluteOffset
                    Size = $absoluteSize
                    Flags = [uint32]$entryFlags
                })
            }
        }
    }
    finally {
        $reader.Dispose()
        $stream.Dispose()
    }
}

function Test-PckIndexPath([string]$RelativePath) {
    return $script:PckEntries.ContainsKey($RelativePath)
}

# 只有需要判断资源映射时才读取对应的导入或重映射文本，避免扫描资源包负载。
function Get-PckEntryText([string]$RelativePath) {
    if ($script:PckTextCache.ContainsKey($RelativePath)) {
        return $script:PckTextCache[$RelativePath]
    }
    if (-not $script:PckEntries.ContainsKey($RelativePath)) {
        return $null
    }

    $entry = $script:PckEntries[$RelativePath]
    if (($entry.Flags -band 1) -ne 0) {
        throw "PCK metadata entry is encrypted: $RelativePath"
    }
    if ($entry.Size -gt 1048576) {
        throw "PCK metadata entry is unexpectedly large: $RelativePath"
    }

    $stream = [System.IO.File]::OpenRead($script:PckFilePath)
    $reader = New-Object System.IO.BinaryReader($stream)
    try {
        $stream.Position = $entry.Offset
        $bytes = $reader.ReadBytes([int]$entry.Size)
        if ($bytes.Length -ne $entry.Size) {
            throw "PCK metadata entry is truncated: $RelativePath"
        }
        $text = $script:PckUtf8.GetString($bytes).TrimEnd([char]0).TrimStart([char]0xFEFF)
        $script:PckTextCache.Add($RelativePath, $text)
        return $text
    }
    finally {
        $reader.Dispose()
        $stream.Dispose()
    }
}

function Test-PckResourcePath([string]$RelativePath) {
    if (Test-PckIndexPath $RelativePath) {
        return $true
    }

    foreach ($metadataSuffix in @('.import', '.remap')) {
        $metadata = Get-PckEntryText ($RelativePath + $metadataSuffix)
        if ([string]::IsNullOrEmpty($metadata)) {
            continue
        }

        $target = [regex]::Match($metadata, '(?m)^path="res://([^"\r\n]+)"\s*$')
        if ($target.Success -and (Test-PckIndexPath $target.Groups[1].Value)) {
            return $true
        }
    }
    return $false
}

# Godot 不会把手写 C# 中的 res:// 字符串当作场景依赖；将仓库内静态路径纳入 PCK 验收。
$literalResourceReferences = [System.Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
$resourceReferencePattern = 'res://(ReAstralPartyMod/[^"''\s,;\)\]\}]+)'
$sourceRoots = @('ReAstralPartyCardCode', 'Scripts', 'ReAstralPartyMod')
$sourceExtensions = @('.cs', '.tscn', '.tres', '.gd')
foreach ($sourceRoot in $sourceRoots) {
    $sourceRootPath = Join-Path $ProjectDir $sourceRoot
    if (-not (Test-Path -LiteralPath $sourceRootPath -PathType Container)) {
        continue
    }

    foreach ($sourceFile in Get-ChildItem -LiteralPath $sourceRootPath -Recurse -File | Where-Object { $_.Extension -in $sourceExtensions }) {
        $sourceText = [System.IO.File]::ReadAllText($sourceFile.FullName)
        foreach ($match in [regex]::Matches($sourceText, $resourceReferencePattern)) {
            $relativePath = $match.Groups[1].Value.TrimEnd([char[]]@('.', ',', ';', ')', ']', '}'))
            if ($relativePath.IndexOfAny([char[]]@('{', '}', '$')) -ge 0 -or
                [string]::IsNullOrWhiteSpace([System.IO.Path]::GetExtension($relativePath))) {
                continue
            }
            [void]$literalResourceReferences.Add($relativePath)
        }
    }
}

$knownRequiredResources = [System.Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
foreach ($resource in $requiredResources) {
    [void]$knownRequiredResources.Add($resource)
}
foreach ($resource in $literalResourceReferences | Sort-Object) {
    if ($knownRequiredResources.Add($resource)) {
        $requiredResources += $resource
    }
}
$literalResourceReferenceCount = $literalResourceReferences.Count

Read-PckDirectoryIndex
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
        # Godot 会将文本场景与 AtlasTexture 导出为二进制资源，并通过导入或重映射文本指向包内产物。
        if (-not (Test-PckResourcePath $relativePath)) {
            throw "Exported PCK does not contain required resource path: res://$relativePath"
        }
        if ([System.IO.Path]::GetExtension($resourcePath) -eq '.wav') {
            $metadata = Get-Content -LiteralPath ($resourcePath + '.import') -Raw
            if ($metadata -notmatch '(?m)^importer="keep"$') {
                $sample = [regex]::Match($metadata, 'res://(\.godot/imported/[^"\]]+\.sample)')
                if (-not $sample.Success -or -not (Test-PckIndexPath $sample.Groups[1].Value)) {
                    throw "Exported PCK does not contain imported audio data: $relativePath"
                }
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

    if (-not (Test-PckResourcePath $relativePath)) {
        throw "Exported PCK does not contain required resource path: res://$relativePath"
    }
}

if ($actionTextureHashes.Count -ne 2 -or @($actionTextureHashes.Values)[0] -eq @($actionTextureHashes.Values)[1]) {
    throw 'Crop and preview imported textures must be different.'
}

Write-Host "Validated $($requiredResources.Count) required exported Godot resources, including $literalResourceReferenceCount static res:// references."
