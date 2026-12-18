#!/usr/bin/env python3
"""Cuts the web app's Chinese font down to the characters the Chinese texts use.

    python3 tools/subset-cjk-font.py NotoSansCJK-Regular.ttc

Needs fontTools (pip install fonttools). The source is Noto Sans CJK (a .ttc or the SC .otf,
https://github.com/notofonts/noto-cjk, SIL Open Font License 1.1). Writes
ThreeBody.Web/wwwroot/fonts/NotoSansSC-Subset.otf; run it after adding Chinese text with new characters
(the test WebChineseFontCoversTheChineseTexts says when).
"""
import pathlib
import sys

from fontTools import subset
from fontTools.ttLib import TTCollection, TTFont

root = pathlib.Path(__file__).resolve().parent.parent
source = sys.argv[1]
out = root / "ThreeBody.Web/wwwroot/fonts/NotoSansSC-Subset.otf"
text = (root / "ThreeBody.Core/Localization/Strings.zh.cs").read_text(encoding="utf-8")

number = 0
if source.lower().endswith(".ttc"):
    names = [f["name"].getDebugName(1) for f in TTCollection(source).fonts]
    number = next(i for i, n in enumerate(names) if n == "Noto Sans CJK SC")
font = TTFont(source, fontNumber=number)
cmap = font.getBestCmap()
chars = {ord(c) for c in text if ord(c) >= 0x20} | set(range(0x20, 0x7F))

options = subset.Options()
options.name_IDs = ["*"]
options.name_languages = ["*"]
options.layout_features = ["*"]
options.notdef_outline = True
subsetter = subset.Subsetter(options)
subsetter.populate(unicodes=sorted(c for c in chars if c in cmap))
subsetter.subset(font)
font.save(out)
print(f"{out.relative_to(root)}: {len(font.getBestCmap())} characters, {out.stat().st_size // 1024} KB")
