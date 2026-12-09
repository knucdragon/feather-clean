# 깃털 정리의 깃털이(민트색) 그림과 앱 아이콘
# 쓰는 법: python3 tools/mascot.py <TossFace 글꼴> <res 폴더>
import math, sys
from PIL import Image, ImageDraw, ImageFilter, ImageFont
font_path, res = sys.argv[1], sys.argv[2]
S = 1024
INK = (43, 52, 73, 255)
BODY, LIGHT, STEM, STEM2 = (86, 212, 172, 255), (150, 233, 205, 255), (30, 150, 118, 255), (52, 182, 146, 255)

def feather(img, CX=512, CY=470, ang_deg=28, scale=1.0):
    ang = math.radians(ang_deg)
    def rot(x, y): x *= scale; y *= scale; return (CX + x*math.cos(ang) - y*math.sin(ang), CY + x*math.sin(ang) + y*math.cos(ang))
    top, bot = -380, 260
    left, right = [], []
    for i in range(101):
        t = i/100; y = top + (bot-top)*t
        w = 205*(math.sin(math.pi*t)**0.75)*(0.85+0.15*t)
        nL = 44 if abs(y-(-50)) < 30 else 0
        nR = 40 if abs(y-100) < 28 else 0
        left.append((-w + nL*(1-abs(y+50)/30) if nL else -w, y))
        right.append((w - nR*(1-abs(y-100)/28) if nR else w, y))
    f = Image.new("RGBA", (S, S), (0, 0, 0, 0)); fd = ImageDraw.Draw(f)
    poly = [rot(x, y) for x, y in right] + [rot(x, y) for x, y in reversed(left)]
    sh = Image.new("RGBA", (S, S), (0, 0, 0, 0)); sd = ImageDraw.Draw(sh)
    sd.polygon([(x+6, y+16) for x, y in poly], fill=(0, 90, 70, 60))
    img.alpha_composite(sh.filter(ImageFilter.GaussianBlur(14)))
    fd.polygon(poly, fill=BODY)
    poly2 = [rot(x*0.55-24, y) for x, y in right[5:95]] + [rot(-9, y) for x, y in reversed(right[5:95])]
    fd.polygon(poly2, fill=LIGHT)
    fd.line([rot(0, 85), rot(0, bot+140)], fill=STEM, width=int(24*scale))
    fd.line([rot(0, top+60), rot(0, -85)], fill=STEM2, width=int(14*scale))
    e = rot(0, bot+140); r = 14*scale; fd.ellipse([e[0]-r, e[1]-r, e[0]+r, e[1]+r], fill=STEM)
    img.alpha_composite(f)
    return rot

def face(img, rot, kind, scale=1.0):
    d = ImageDraw.Draw(img)
    s = scale
    ex, ey = rot(-64, -24); fx, fy = rot(64, -24)
    if kind in ("happy", "search"):
        for (x, y) in ((ex, ey), (fx, fy)):
            dx = 8*s if kind == "search" else 0
            d.ellipse((x-26*s, y-31*s, x+26*s, y+31*s), fill=INK)
            d.ellipse((x-11*s+dx, y-21*s, x+6*s+dx, y-4*s), fill=(255, 255, 255, 255))
    elif kind == "sleepy":
        for (x, y) in ((ex, ey), (fx, fy)):
            d.arc((x-30*s, y-26*s, x+30*s, y+22*s), start=20, end=160, fill=INK, width=int(12*s))
    elif kind == "cheer":
        for (x, y) in ((ex, ey), (fx, fy)):
            d.arc((x-30*s, y-18*s, x+30*s, y+38*s), start=200, end=340, fill=INK, width=int(13*s))
    mx, my = rot(0, 44)
    if kind == "cheer":
        d.chord((mx-46*s, my-34*s, mx+46*s, my+46*s), start=0, end=180, fill=(201, 74, 74, 255))
        d.chord((mx-24*s, my+16*s, mx+24*s, my+46*s), start=0, end=180, fill=(255, 150, 150, 255))
    elif kind == "sleepy":
        d.ellipse((mx-14*s, my-6*s, mx+14*s, my+18*s), fill=INK)
    elif kind == "search":
        d.arc((mx-30*s, my-16*s, mx+40*s, my+20*s), start=30, end=150, fill=INK, width=int(12*s))
    else:
        d.arc((mx-54*s, my-46*s, mx+54*s, my+26*s), start=48, end=188, fill=INK, width=int(13*s))
    for (x, y) in (rot(-116, 34), rot(116, 34)):
        d.ellipse((x-28*s, y-19*s, x+28*s, y+19*s), fill=(255, 140, 140, 170))

def star(d, cx, cy, r, col):
    pts = []
    for i in range(8):
        a = math.pi/2 + i*math.pi/4
        rr = r if i % 2 == 0 else r*0.32
        pts.append((cx + rr*math.cos(a), cy - rr*math.sin(a)))
    d.polygon(pts, fill=col)

def emoji(ch, size):
    f = ImageFont.truetype(font_path, 109)
    im = Image.new("RGBA", (180, 180), (0, 0, 0, 0))
    ImageDraw.Draw(im).text((10, 10), ch, font=f, embedded_color=True)
    im = im.crop(im.getbbox())
    w, h = im.size; side = max(w, h)
    sq = Image.new("RGBA", (side, side), (0, 0, 0, 0)); sq.paste(im, ((side-w)//2, (side-h)//2))
    return sq.resize((size, size), Image.LANCZOS)

def crop_square(img, pad=30):
    bb = img.getbbox()
    img = img.crop((max(0, bb[0]-pad), max(0, bb[1]-pad), min(img.width, bb[2]+pad), min(img.height, bb[3]+pad)))
    w, h = img.size; side = max(w, h)
    sq = Image.new("RGBA", (side, side), (0, 0, 0, 0)); sq.paste(img, ((side-w)//2, (side-h)//2))
    return sq

# 깃털이 표정 (빈 화면·인사·끝남)
for kind in ("happy", "sleepy", "cheer", "search"):
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    rot = feather(img)
    face(img, rot, kind)
    d = ImageDraw.Draw(img)
    if kind == "sleepy":
        for (x, y, s) in ((790, 250, 64), (880, 150, 46)):
            d.line([(x, y), (x+s, y), (x, y+s), (x+s, y+s)], fill=(124, 147, 255, 255), width=int(s/5), joint="curve")
    if kind == "cheer":
        star(d, 190, 210, 60, (255, 196, 61, 255)); star(d, 850, 300, 44, (124, 147, 255, 255)); star(d, 170, 640, 36, (249, 140, 180, 255))
    if kind == "search":
        cx, cy = 810, 690
        d.ellipse((cx-70, cy-70, cx+70, cy+70), outline=(110, 120, 140, 255), width=22)
        d.ellipse((cx-48, cy-48, cx+48, cy+48), fill=(220, 236, 255, 200))
        d.line([(cx+50, cy+50), (cx+120, cy+120)], fill=(110, 120, 140, 255), width=30)
    crop_square(img).resize((176, 176), Image.LANCZOS).save(f"{res}/mascot/{kind}.png", optimize=True)

# 앱 아이콘: 민트 깃털이 + 오른쪽 아래 흰 타일에 토스페이스 빗자루 (다른 깃털x 아이콘과 같은 짜임)
img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
rot = feather(img, CX=440, CY=430, ang_deg=28, scale=1.12)
face(img, rot, "happy", 1.12)
tile = 390; tx, ty = S - tile - 60, S - tile - 70
sh = Image.new("RGBA", (S, S), (0, 0, 0, 0)); sd = ImageDraw.Draw(sh)
sd.rounded_rectangle((tx+6, ty+18, tx+tile+6, ty+tile+18), radius=96, fill=(0, 40, 60, 80))
img.alpha_composite(sh.filter(ImageFilter.GaussianBlur(18)))
d = ImageDraw.Draw(img)
d.rounded_rectangle((tx, ty, tx+tile, ty+tile), radius=96, fill=(255, 255, 255, 255), outline=(225, 230, 236, 255), width=6)
br = emoji("🧹", 270)
img.alpha_composite(br, (tx + (tile-270)//2, ty + (tile-270)//2))
star(d, tx + 70, ty - 40, 46, (255, 196, 61, 255))
icon = crop_square(img, pad=24)
icon.resize((256, 256), Image.LANCZOS).save(f"{res}/icon-preview.png")
sizes = [(16, 16), (20, 20), (24, 24), (32, 32), (40, 40), (48, 48), (64, 64), (128, 128), (256, 256)]
icon.save(f"{res}/app.ico", sizes=sizes)
icon.resize((128, 128), Image.LANCZOS).save(f"{res}/icon-128.png")
print("ok")
