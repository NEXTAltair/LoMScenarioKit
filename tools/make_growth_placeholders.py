# Copyright (C) 2026 NEXTAltair
# GPL-3.0-only with the additional permission in LICENSE-GAME-EXCEPTION.txt.
"""開発項目 (公式と同じ 520x520) と集団戦の技能 (66x172) の仮の絵。使い方: make_growth_placeholders.py <scenario フォルダ>"""
import sys
from pathlib import Path
from placeholder_fonts import font_path
from PIL import Image, ImageDraw, ImageFont

root = Path(sys.argv[1])
INK, PAPER, GREEN = (60, 52, 44, 255), (245, 240, 225, 255), (70, 110, 80, 255)


def save(folder, name, image):
    path = root / folder / f"{name}.png"
    path.parent.mkdir(exist_ok=True)
    image.save(path, optimize=True)
    print("ok", path)


def item(name, title, draw_shape):
    image = Image.new("RGBA", (520, 520), (0, 0, 0, 0))
    draw = ImageDraw.Draw(image)
    draw_shape(draw)
    draw.text((260, 470), title, font=ImageFont.truetype(font_path(), 44), fill=PAPER, stroke_width=6, stroke_fill=INK, anchor="mm")
    save("developments", name, image)


def blade(draw):
    draw.polygon([(396, 50), (424, 84), (196, 344), (164, 316)], fill=(205, 212, 218, 255), outline=INK, width=5)
    draw.line([(136, 288), (224, 372)], fill=(150, 110, 50, 255), width=22)
    draw.line([(180, 332), (96, 424)], fill=INK, width=34)


def leaves(draw):
    for box in ((90, 120, 290, 300), (230, 80, 430, 260), (170, 230, 370, 410)):
        draw.ellipse(box, fill=GREEN, outline=INK, width=5)
        draw.line([(box[0] + 20, box[3] - 30), (box[2] - 20, box[1] + 30)], fill=PAPER, width=5)


def skill(name, title, color):
    image = Image.new("RGBA", (66, 172), color)
    draw = ImageDraw.Draw(image)
    draw.rectangle((2, 2, 63, 169), outline=PAPER, width=2)
    size = min(34, 150 // len(title))
    for i, letter in enumerate(title):
        draw.text((33, 86 + (i - (len(title) - 1) / 2) * (size + 4)), letter, font=ImageFont.truetype(font_path(), size), fill=PAPER, anchor="mm")
    save("battle_skills", name, image)


item("lsa_blade", "小太刀", blade)
item("lsa_tea_roast", "焙じ茶葉", leaves)
skill("lsa_skill_slash", "一閃", (110, 60, 50, 255))
skill("lsa_skill_shadow", "影分身", (60, 70, 110, 255))
