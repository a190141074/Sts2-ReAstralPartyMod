# 从调用方的项目和本地参考资料中按字面量查找符号。显式传入的根目录覆盖所有自动发现结果。
param(
    [Parameter(Mandatory = $true)]
    [string]$Pattern,

    [string[]]$Roots,

    [switch]$ProjectOnly
)

$ErrorActionPreference = 'Stop'
$allowedExtensions = @('.cs', '.md', '.json', '.gd', '.tscn', '.csproj')
$skipDirectories = @(
    '.git', '.godot', 'bin', 'obj', 'objtmp', 'logs', '_build_out', '_build_verify',
    '_deploy_test', '_mod_output', 'node_modules', '__pycache__'
)

function Get-ProjectRoot {
    if ($PWD.Provider.Name -ne 'FileSystem') { return }
    $here = [IO.DirectoryInfo]::new($PWD.ProviderPath)
    if (-not $here.Parent) { return }

    # 普通仓库的 .git 是目录，关联工作树的 .git 是文件。只检查祖先标记，不枚举上级内容。
    # 直接使用文件系统路径，无需 Git 可执行文件，也不受 Windows 控制台代码页影响。
    for ($dir = $here; $dir.Parent; $dir = $dir.Parent) {
        $marker = [IO.Path]::Combine($dir.FullName, '.git')
        if ([IO.Directory]::Exists($marker) -or [IO.File]::Exists($marker)) { return $dir.FullName }
    }

    # 非 Git 模组仅接受调用目录自身的项目标记。
    if ([IO.File]::Exists((Join-Path $here.FullName 'project.godot')) -or $here.GetFiles('*.csproj').Length) {
        return $here.FullName
    }
}

function Get-SearchFiles([IO.FileSystemInfo]$Item) {
    if ($Item -is [IO.FileInfo]) {
        if ($Item.Extension -in $allowedExtensions) { $Item.FullName }
        return
    }

    # 只按根内子目录名剪枝，避免误排放在 _build_out/test-artifacts 下的独立检索根。
    $pending = [Collections.Generic.Stack[IO.DirectoryInfo]]::new()
    $pending.Push($Item)
    while ($pending.Count) {
        foreach ($entry in $pending.Pop().EnumerateFileSystemInfos()) {
            if ($entry.Attributes -band ([IO.FileAttributes]::Hidden -bor [IO.FileAttributes]::ReparsePoint)) { continue }
            if ($entry -is [IO.DirectoryInfo]) {
                if ($entry.Name -notin $skipDirectories) { $pending.Push($entry) }
            }
            elseif ($entry.Extension -in $allowedExtensions) {
                $entry.FullName
            }
        }
    }
}

if (-not $PSBoundParameters.ContainsKey('Roots')) {
    $project = Get-ProjectRoot
    $Roots = @(
        if ($project) { $project }
        elseif ($ProjectOnly) { throw '无法确定当前项目。请从 Git 工作树或模组项目目录运行，或显式传入 -Roots。' }

        if (-not $ProjectOnly) {
            # 直接检查 source-map 中同级的四份资料，不递归扫描整个 D:\MOD。
            $base = 'D:\MOD\杀戮尖塔2mod制作'
            foreach ($name in 'RitsuLib-doc', 'RitsuLib-code', 'STS2_WineFox-main', 'Slay-the-Spire-2-gdsdecomp') {
                $path = [IO.Path]::Combine($base, $name)
                if ([IO.Directory]::Exists($path) -and $path -ne $project) { $path }
            }
        }
    )
}

$total = 0
$rootsHit = 0
foreach ($group in ($Roots | Group-Object)) {
    $root = $group.Name
    if (-not $root) { continue }
    $item = Get-Item -LiteralPath $root -Force -ErrorAction SilentlyContinue
    if ($item -isnot [IO.FileSystemInfo] -or ($item -is [IO.DirectoryInfo] -and -not $item.Parent)) { continue }

    $count = 0
    try {
        # 先排文件路径，再按文件内行序统计。超过显示上限后仍计数，不保留所有命中行。
        $files = @(Get-SearchFiles $item | Sort-Object)
        if (-not $files.Count) { continue }
        Select-String -LiteralPath $files -Pattern $Pattern -SimpleMatch -Encoding UTF8 | ForEach-Object {
            if ($count -eq 0) { Write-Output ("== {0} ==" -f $root) }
            # 同名根沿用原分组和计数语义。重复传入时只读一次，显示仍共用 20 行配额。
            for ($i = 0; $i -lt $group.Count -and $count + $i -lt 20; $i++) {
                Write-Output ("{0}:{1}: {2}" -f $_.Path, $_.LineNumber, $_.Line.Trim())
            }
            $count += $group.Count
        }
    }
    catch {
        Write-Warning ("Search failed under {0}: {1}" -f $root, $_.Exception.Message)
    }

    if ($count -gt 20) {
        Write-Output ("... ({0} more matches under this root)" -f ($count - 20))
    }
    if ($count) {
        $total += $count
        $rootsHit++
        Write-Output ''
    }
}

if ($total -eq 0) {
    Write-Output ("No matches found for '{0}'." -f $Pattern)
    exit 0
}
Write-Output ("Total matches: {0} across {1} root(s)." -f $total, $rootsHit)
