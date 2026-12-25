# Copyright (C) 2026 NEXTAltair
# GPL-3.0-only with the additional permission in LICENSE-GAME-EXCEPTION.txt.
"""画面と音の仮素材: 圧縮音源の曲・声の代わりの短い音・動画・公式キャラの表情・タイトル画面のキャラ・台詞の印。

使い方: make_media_placeholders.py <scenario フォルダ>  (Pillow と ffmpeg が要る)
"""
import math, struct, subprocess, sys
from pathlib import Path
from placeholder_fonts import font_path as find_font
from PIL import Image, ImageDraw, ImageFont

RATE = 44100
root = Path(sys.argv[1])
font = lambda size: ImageFont.truetype(find_font(), size)

def ffmpeg(out, data, *args):
    """生のデータを標準入力から渡して変換する。同じ入力から同じファイルができるようにしておく。"""
    out.parent.mkdir(parents=True, exist_ok=True)
    subprocess.run(["ffmpeg", "-v", "error", "-y", *args[0], "-i", "-", *args[1], "-fflags", "+bitexact", "-flags", "+bitexact", str(out)],
                   input=data, check=True)
    print(out, out.stat().st_size)

def sound(out, seconds, sample, *encode):
    pcm = b"".join(struct.pack("<h", int(max(-1, min(1, sample(i / RATE))) * 32000)) for i in range(int(RATE * seconds)))
    ffmpeg(out, pcm, ["-f", "s16le", "-ar", str(RATE), "-ac", "1"], encode)

def note(freq, t, length):
    if t < 0 or t > length:
        return 0.0
    return min(1.0, t / 0.01) * math.exp(-3.0 * t / length) * (math.sin(2 * math.pi * freq * t) + 0.3 * math.sin(4 * math.pi * freq * t))

VORBIS = ["-c:a", "vorbis", "-strict", "-2", "-q:a", "3", "-ac", "2"]
MP3 = ["-c:a", "libmp3lame", "-q:a", "5"]

# 曲: 前奏 2 秒 + 繰り返し 6 秒。繰り返す範囲は ogg のタグ LOOPSTART / LOOPLENGTH (サンプル数) で書く。
# 繰り返しの頭には直前の音の余韻も入れておき、つなぎ目で音が途切れないようにする
MELODY = [440.00, 392.00, 329.63, 293.66, 329.63, 392.00]
def night(t):
    intro = sum(note(f, t - k * 0.5, 1.4) for k, f in enumerate([220.00, 261.63, 329.63, 392.00]))
    loop = sum(note(f, t - 2 - k, 1.8) + note(f, t - 8 - k, 1.8) for k, f in enumerate(MELODY))
    before = note(MELODY[-1], t - 1, 1.8) if t >= 2 else 0.0
    return 0.3 * ((intro if t < 2 else 0.0) + loop + before)
sound(root / "music" / "lsa_night.ogg", 8, night, *VORBIS, "-metadata", f"LOOPSTART={2 * RATE}", "-metadata", f"LOOPLENGTH={6 * RATE}")

# 声の代わりの短い音 (高さの違う「ぴぽ」)
def beeps(*freqs):
    return lambda t: 0.4 * sum(note(f, t - k * 0.18, 0.4) for k, f in enumerate(freqs))
sound(root / "voices" / "lsa_media_hello.ogg", 0.8, beeps(523.25, 659.25, 783.99), *VORBIS)
sound(root / "voices" / "lsa_media_smile.mp3", 0.8, beeps(783.99, 659.25, 880.00), *MP3)

# 動画 (640x360、3 秒) と、一緒に鳴らす音
def frame(t):
    img = Image.new("RGB", (640, 360), (24, 28, 56))
    d = ImageDraw.Draw(img)
    d.ellipse((90, 40, 150, 100), fill=(236, 228, 190))                      # 月
    d.rectangle((0, 260, 640, 360), fill=(52, 60, 44))
    x = int(-40 + 720 * t / 3)
    d.polygon([(x - 18, 290), (x + 18, 290), (x + 12, 230), (x - 12, 230)], fill=(92, 122, 150))  # 歩く人影
    d.ellipse((x - 11, 206, x + 11, 232), fill=(40, 52, 70))
    d.text((320, 330), "動画の見本", font=font(24), fill=(235, 235, 225), anchor="mm")
    return img.tobytes()
ffmpeg(root / "videos" / "lsa_movie.mp4", b"".join(frame(i / 24) for i in range(72)),
       ["-f", "rawvideo", "-pix_fmt", "rgb24", "-s", "640x360", "-r", "24"],
       ["-c:v", "libx264", "-pix_fmt", "yuv420p", "-crf", "28", "-preset", "veryslow", "-threads", "1", "-movflags", "+faststart"])
sound(root / "videos" / "lsa_movie.ogg", 3, lambda t: 0.3 * sum(note(f, t - k * 0.75, 1.2) for k, f in enumerate([293.66, 440.00, 587.33, 440.00])), *VORBIS)

INK, SKIN = (40, 52, 70, 255), (236, 214, 190, 255)

def figure(size, scale, robe, dx=0, dy=0):
    """単純な人物 (頭・髪・衣)。座標は 900x1700 基準。左向き。"""
    img = Image.new("RGBA", size, (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    s = lambda *p: [v * scale + (dx if i % 2 == 0 else dy) for i, v in enumerate(p)]
    d.polygon(s(250, 700, 650, 700, 820, 1700, 80, 1700), fill=robe)
    d.polygon(s(330, 690, 570, 690, 450, 900), fill=(230, 230, 220, 255))
    d.ellipse(s(300, 300, 600, 660), fill=SKIN)
    d.pieslice(s(280, 260, 620, 620), 180, 360, fill=INK)
    return img, d

# 公式キャラに足す表情 (本編の立ち絵の代わりではなく、足した絵だと分かる仮の絵)
img, d = figure((900, 1700), 1.0, (120, 96, 70, 255))
d.arc((370, 460, 530, 590), 10, 170, fill=INK, width=10)
for y, text in ((1120, "三師兄"), (1240, "足した表情")):
    d.text((450, y), text, font=font(90), fill=(255, 255, 255, 230), anchor="mm")
out = root / "portraits" / "brother3" / "lsa_grin.png"
out.parent.mkdir(parents=True, exist_ok=True)
img.save(out)

# タイトル画面のキャラ (256x256、2 枚で上下に揺れる)
(root / "title").mkdir(exist_ok=True)
for i, dy in enumerate((0, 4)):
    img, d = figure((256, 256), 0.14, (92, 122, 150, 255), dx=65, dy=14 + dy)
    d.text((128, 200 + dy), "客人", font=font(24), fill=(255, 255, 255, 230), anchor="mm")
    img.save(root / "title" / f"lsa_test_{i}.png")

# 台詞の印
img = Image.new("RGBA", (56, 56), (0, 0, 0, 0))
d = ImageDraw.Draw(img)
d.ellipse((2, 2, 53, 53), fill=(154, 60, 50, 255), outline=(235, 220, 200, 255), width=3)
d.text((28, 28), "客", font=font(28), fill=(245, 235, 220, 255), anchor="mm")
img.save(root / "pictures" / "lsa_line_mark.png")
print("ok")
