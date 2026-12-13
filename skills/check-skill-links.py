"""检查仓库技能的本地 Markdown 链接、标题锚点和从技能入口可达的专题与脚本。"""

from pathlib import Path
import re
from urllib.parse import unquote, urlsplit


ROOT = Path(__file__).resolve().parent
LINK = re.compile(r"\[[^\]\n]*\]\(([^)\n]+)\)")
HEADING = re.compile(r"^#{1,6}\s+(.+)$")


def markdown_lines(path):
    """跳过独立代码块与行内代码，避免把命令示例当作导航。"""
    fence = None
    for number, line in enumerate(path.read_text(encoding="utf-8").splitlines(), 1):
        marker = line.lstrip()[:3]
        if marker in ("```", "~~~") and fence in (None, marker):
            fence = None if fence else marker
        elif not fence:
            replacement = r"\1" if HEADING.match(line) else ""
            yield number, re.sub(r"`([^`]+)`", replacement, line)


def anchors(lines):
    """按仓库使用的 Markdown 标题生成锚点，保留中文并区分重名标题。"""
    used = set()
    for _, line in lines:
        match = HEADING.match(line)
        if match:
            base = re.sub(r"[^\w -]", "", match[1].strip().lower()).replace(" ", "-")
            name, index = base, 0
            while name in used:
                index += 1
                name = f"{base}-{index}"
            used.add(name)
    return used


def check_links(root):
    """只检查技能包内的导航，同时报告移动后失去入口的文件。"""
    packages = sorted(path for path in root.glob("sts2-*") if path.is_dir())
    if not packages:
        raise ValueError(f"未找到本仓库技能目录 {root}")
    documents = {path: list(markdown_lines(path)) for folder in packages for path in folder.rglob("*.md")}
    headings = {path: anchors(lines) for path, lines in documents.items()}
    resources = {p for folder in packages for p in (folder / "scripts").rglob("*") if p.is_file()}
    pending = [folder / "SKILL.md" for folder in packages]
    visited, errors = set(), []
    links = 0
    while pending:
        source = pending.pop()
        if source in visited:
            continue
        visited.add(source)
        if not source.is_file():
            errors.append(f"缺少入口 {source.relative_to(root)}")
            continue
        for number, line in documents.get(source, []):
            for ref in LINK.findall(line):
                parts = urlsplit(ref)
                if parts.scheme or parts.netloc:
                    continue
                links += 1
                target = (source.parent / unquote(parts.path)).resolve() if parts.path else source
                location = f"{source.relative_to(root)}:{number} {ref}"
                if target not in documents and target not in resources:
                    errors.append(f"无效文件 {location}")
                    continue
                if parts.fragment and unquote(parts.fragment) not in headings.get(target, set()):
                    errors.append(f"无效锚点 {location}")
                pending.append(target)
    for path in sorted((documents.keys() | resources) - visited):
        errors.append(f"从入口无法到达 {path.relative_to(root)}")
    if errors:
        raise ValueError("\n".join(errors))
    return len(documents), len(resources), links


if __name__ == "__main__":
    try:
        docs, scripts, links = check_links(ROOT)
    except ValueError as error:
        raise SystemExit(str(error)) from None
    print(f"检查通过，共 {docs} 份 Markdown、{scripts} 份检索脚本、{links} 个本地链接。")
