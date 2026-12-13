# 此脚本检查 csproj 显式资源清单中的路径是否仍对应仓库内的实际文件。
param(
    [Parameter(Mandatory = $true)]
    [string]$ProjectPath
)

$ErrorActionPreference = 'Stop'
$resolvedProjectPath = (Resolve-Path -LiteralPath $ProjectPath -ErrorAction Stop).Path
$projectDir = Split-Path -Parent $resolvedProjectPath
[xml]$project = [System.IO.File]::ReadAllText($resolvedProjectPath, [System.Text.Encoding]::UTF8)
$items = $project.SelectNodes('/Project/ItemGroup/Content[@Include]')
$seen = [System.Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
$missing = New-Object 'System.Collections.Generic.List[string]'
$duplicates = New-Object 'System.Collections.Generic.List[string]'
$validated = 0
$wildcardPatterns = 0

foreach ($item in $items) {
    foreach ($rawInclude in $item.Include.Split(';')) {
        $include = $rawInclude.Trim()
        if ([string]::IsNullOrWhiteSpace($include) -or $include.Contains('$(')) {
            continue
        }

        $relativePath = $include.Replace([char]92, [System.IO.Path]::DirectorySeparatorChar)
        $absolutePath = if ([System.IO.Path]::IsPathRooted($relativePath)) {
            $relativePath
        } else {
            Join-Path $projectDir $relativePath
        }
        if ($include.EndsWith('.import', [StringComparison]::OrdinalIgnoreCase)) {
            # Godot 生成的导入侧车可能尚不存在；清单只要求对应源资源存在。
            $sourcePath = $absolutePath.Substring(0, $absolutePath.Length - '.import'.Length)
            if (-not (Test-Path -LiteralPath $sourcePath -PathType Leaf)) {
                $missing.Add("$include (source resource missing)")
            } else {
                $validated++
            }
            continue
        }

        if ($include.IndexOfAny([char[]]'*?') -ge 0) {
            $wildcardPatterns++
            if (@(Get-ChildItem -Path $absolutePath -File -ErrorAction SilentlyContinue).Count -eq 0) {
                $missing.Add($include)
            }
            continue
        }

        $normalized = [System.IO.Path]::GetFullPath($absolutePath)
        if (-not $seen.Add($normalized)) {
            $duplicates.Add($include)
            continue
        }
        if (-not (Test-Path -LiteralPath $normalized -PathType Leaf)) {
            $missing.Add($include)
            continue
        }
        $validated++
    }
}

if ($missing.Count -gt 0 -or $duplicates.Count -gt 0) {
    $details = @()
    if ($missing.Count -gt 0) {
        $details += 'Missing Content paths:'
        $details += $missing | ForEach-Object { "  $_" }
    }
    if ($duplicates.Count -gt 0) {
        $details += 'Duplicate Content paths:'
        $details += $duplicates | ForEach-Object { "  $_" }
    }
    throw ($details -join [Environment]::NewLine)
}

Write-Output "Validated $validated explicit Content paths and $wildcardPatterns wildcard patterns."
