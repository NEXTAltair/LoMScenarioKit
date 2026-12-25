# Copyright (C) 2026 NEXTAltair
# GPL-3.0-only with the additional permission in LICENSE-GAME-EXCEPTION.txt.
"""持ち物 (公式と同じ 312x300) と風雲史 (256x256) の仮の絵。使い方: make_item_placeholder.py <出力PNG> <題字> [幅 高さ]"""
import sys
from placeholder_fonts import font_path as find_font
from PIL import Image, ImageDraw, ImageFont

out, title = sys.argv[1], sys.argv[2]
w, h = (int(v) for v in sys.argv[3:5]) if len(sys.argv) > 4 else (312, 300)
img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
d = ImageDraw.Draw(img)
r = min(w, h) // 2 - 12
d.ellipse((w // 2 - r, h // 2 - r, w // 2 + r, h // 2 + r), fill=(70, 110, 80, 255), outline=(230, 220, 190, 255), width=6)
font = ImageFont.truetype(find_font(), r * 3 // 2 // max(2, len(title)))
d.text((w // 2, h // 2), title, font=font, fill=(245, 240, 225, 255), anchor="mm")
img.save(out)
print("ok", out)
