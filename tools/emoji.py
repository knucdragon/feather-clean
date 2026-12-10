# 토스페이스 컬러 이모지를 PNG로 미리 그림 (WPF는 컬러 글꼴을 흑백으로만 그려서)
# 쓰는 법: python3 tools/emoji.py <TossFace 글꼴 파일> res/emoji
import sys
from PIL import Image, ImageDraw, ImageFont
font_path, out = sys.argv[1], sys.argv[2]
M = {
 "broom": "🧹", "house": "🏠", "package": "📦", "rocket": "🚀", "chart": "📊", "scroll": "📜", "gear": "⚙️",
 "shield": "🛡️", "trash": "🗑️", "sparkles": "✨", "warn": "⚠️", "check": "✅", "search": "🔍", "floppy": "💾",
 "hourglass": "⏳", "bulb": "💡", "lock": "🔒", "folder": "📁", "openfolder": "📂", "recycle": "♻️", "desktop": "🖥️",
 "memo": "📝", "link": "🔗", "inbox": "📥", "dividers": "🗂️", "globe": "🌐", "wrench": "🔧", "battery": "🔋",
 "zzz": "💤", "return": "↩️", "party": "🎉", "key": "🔑", "bank": "🏦", "game": "🎮", "laptop": "💻", "clock": "🕘",
 "puzzle": "🧩", "toolbox": "🧰", "snail": "🐌", "zap": "⚡", "point": "👆", "eyes": "👀", "cross": "❌", "plus": "➕",
 "pages": "📑", "camera": "📸", "moon": "🌙", "sun": "☀️", "memory": "🧠", "thermo": "🌡️", "cd": "💿", "seedling": "🌱",
 "star": "⭐", "speech": "💬", "card": "🪪", "pin": "📌", "stop": "🛑", "mag": "🔎", "coffee": "☕", "feather": "🪶",
 "clipboard": "📋", "info": "ℹ️", "stopwatch": "⏱️", "red": "🔴", "yellow": "🟡", "green": "🟢", "blue": "🔵",
 "keyboard": "⌨️", "office": "🏢", "repeat": "🔁", "eye": "👁️", "mailbox": "📮", "people": "👥", "bookmark": "🔖", "construction": "🚧",
}
S = 72
f = ImageFont.truetype(font_path, 109)
n = 0
for name, ch in M.items():
    base = ch.replace("️", "")
    im = Image.new("RGBA", (180, 180), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    d.text((10, 10), base, font=f, embedded_color=True)
    bb = im.getbbox()
    if not bb:
        print("빈 그림:", name); continue
    im = im.crop(bb)
    w, h = im.size
    side = max(w, h)
    sq = Image.new("RGBA", (side, side), (0, 0, 0, 0))
    sq.paste(im, ((side - w) // 2, (side - h) // 2))
    sq = sq.resize((S, S), Image.LANCZOS)
    sq.save(f"{out}/{name}.png", optimize=True)
    n += 1
print(n, "개")
