# 用途：按 Godot 第三版 PCK 目录核验鼠鼠β三语文本、内容校验值和废弃表。
# 作者：待填写。
# 修改记录：2026-11-06，增加实际产物目录检查，不以文本扫描代替运行时加载。
import argparse
import hashlib
import json
import pathlib
import struct


def verify(root, pck_path=None):
    """核验产物与源文件。入参为仓库目录，返回目录项数量；格式或内容错误抛出异常。"""
    if pck_path is None:
        import xml.etree.ElementTree as etree
        target = etree.parse(root / "ReAstralPartyMod.csproj").findtext(".//GameCompatTarget")
        assert target, "项目没有声明默认游戏兼容目标。"
        pck = root / "_build_out/ReAstralPartyMod/lib" / target / "ReAstralPartyMod.pck"
    else:
        pck = pck_path
    results = []
    with pck.open("rb") as stream:
        assert stream.read(4) == b"GDPC", "文件不是 Godot PCK。"
        assert struct.unpack("<I", stream.read(4))[0] == 3, "当前检查入口只接受第三版 PCK。"
        stream.seek(24)
        base, directory = struct.unpack("<QQ", stream.read(16))
        stream.seek(directory)
        count = struct.unpack("<I", stream.read(4))[0]
        entries = {}
        for _ in range(count):
            size = struct.unpack("<I", stream.read(4))[0]
            name = stream.read(size).decode("utf-8").rstrip("\0")
            offset, length = struct.unpack("<QQ", stream.read(16))
            md5 = stream.read(16)
            stream.read(4)
            entries[name] = (offset, length, md5)
        assert not any("MousyFloatingSourceBaseline/" in name for name in entries), "源码备份不得打入产物。"
        for language in ("eng", "jpn", "zhs"):
            for table in ("settings_ui", "relics"):
                name = f"ReAstralPartyMod/localization/{language}/{table}.json"
                offset, length, md5 = entries[name]
                stream.seek(base + offset)
                data = stream.read(length)
                assert hashlib.md5(data).digest() == md5, name
                assert data == (root / name).read_bytes(), name
                document = json.loads(data)
                if table == "settings_ui":
                    assert sum(key.startswith("RE_ASTRAL_PARTY_MOD_MOUSY_BETA_UI.") for key in document) == 34
                if table == "relics":
                    assert "RE_ASTRAL_PARTY_MOD_RELIC_PERSON_MOUSY_LIAN_BETA.title" in document
                    assert "RE_ASTRAL_PARTY_MOD_RELIC_PERSON_MOUSY_BETA.title" not in document
                assert not any(name.endswith(f"/localization/{language}/mousy_beta_ui.json") for name in entries)
                results.append(name)
        icon = "ReAstralPartyMod/images/relic/person_mousy_lian.png.import"
        offset, length, md5 = entries[icon]
        stream.seek(base + offset)
        data = stream.read(length)
        assert hashlib.md5(data).digest() == md5
        import re
        imported = re.search(r'path="res://([^"\n]+)"', data.decode("utf-8"))[1]
        assert imported in (root / icon).read_text(encoding="utf-8")
        offset, length, md5 = entries[imported]
        stream.seek(base + offset)
        texture_data = stream.read(length)
        assert hashlib.md5(texture_data).digest() == md5
        assert texture_data == (root / imported).read_bytes()
        results.extend([icon, imported])
    result = f"PCK核验通过：{count}个目录项，6份文本字节和MD5一致，三语102项指令文本完整，图标导入与纹理内容一致，废弃表及源码备份不存在。"
    (root / "_build_out/mousy-beta-repair-pck.log").write_text("\n".join(results) + "\n" + result + "\n", encoding="utf-8")
    print(result)
    return count


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--root", type=pathlib.Path, default=pathlib.Path(__file__).resolve().parent.parent)
    parser.add_argument("--pck", type=pathlib.Path)
    args = parser.parse_args()
    verify(args.root, args.pck)
