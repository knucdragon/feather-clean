# 글꼴 줄이기: KS X 1001 한글 2,350자 + 영문·숫자·문장부호·기호만 남김 (힌팅은 그대로 둠 — 작은 글씨가 또렷해야 함)
# 쓰는 법: python3 tools/subset_fonts.py <원본 글꼴 폴더> <출력 폴더>
import sys, os
from fontTools import subset
src, out = sys.argv[1], sys.argv[2]
chars = set()
for hi in range(0xB0, 0xC9):
    for lo in range(0xA1, 0xFF):
        try: chars.add(bytes([hi, lo]).decode('euc_kr'))
        except Exception: pass
hangul = ''.join(sorted(chars))
ranges = [(0x20, 0x7E), (0xA0, 0xFF), (0x2010, 0x2027), (0x2030, 0x203B), (0x2190, 0x21FF), (0x2200, 0x22FF),
          (0x2460, 0x24FF), (0x2500, 0x257F), (0x25A0, 0x25FF), (0x2600, 0x26FF), (0x3000, 0x303F), (0x3131, 0x318E),
          (0xFF01, 0xFF5E), (0x00B7, 0x00B7), (0x2022, 0x2022)]
extra = ''.join(chr(c) for a, b in ranges for c in range(a, b + 1))
text = hangul + extra
for name in ["NanumGothic.ttf", "NanumGothicBold.ttf", "Paperlogy-8ExtraBold.ttf"]:
    opts = subset.Options()
    opts.hinting = True
    opts.layout_features = ['*']
    opts.name_IDs = ['*']
    opts.name_languages = ['*']
    opts.notdef_outline = True
    opts.glyph_names = False
    f = subset.load_font(os.path.join(src, name), opts)
    s = subset.Subsetter(opts)
    s.populate(text=text)
    s.subset(f)
    dst = os.path.join(out, name)
    subset.save_font(f, dst, opts)
    print(name, os.path.getsize(os.path.join(src, name)), '->', os.path.getsize(dst))
