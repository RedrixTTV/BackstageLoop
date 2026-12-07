"""Generates the BackstageLoop icon: Assets/app.ico (exe, window, tray, shortcuts, installer)
and docs/icon.png (the 256 px icon, for the website).

A white wireframe speaker (cabinet, woofer with cone and dust cap, bass port) with an underline, on an
orange rounded square with a top-to-bottom gradient. The window's sidebar logo (MainWindow.xaml) draws
the same speaker.

Sizes from 24 px up are drawn 4x larger and scaled down. The 16 and 20 px frames (the tray at 100% and
125% scaling) are placed pixel by pixel instead, so the outline stays crisp in the notification area.
The .ico is written by tools/write_ico.py in the standard Windows format (32-bit bitmaps, PNG only at
256 px), which Explorer, shortcuts and Task Manager all read.

Run: python Assets/make_icon.py   (needs Pillow)
"""
import os
import sys

from PIL import Image, ImageDraw

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "tools"))
from write_ico import write_ico  # noqa: E402

WHITE = (255, 255, 255, 255)
SIZES = [16, 20, 24, 32, 40, 48, 64, 128, 256]


def tile(size, k=8):
    """The orange rounded square, drawn k times larger and scaled down."""
    big = size * k
    grad = Image.new("RGBA", (big, big))
    gd = ImageDraw.Draw(grad)
    for y in range(big):
        t = y / big
        gd.line([(0, y), (big, y)], fill=(255, int(158 - 50 * t), int(60 - 55 * t), 255))
    mask = Image.new("L", (big, big), 0)
    pad = max(1, round(big * 0.03)) if k == 4 else 0
    ImageDraw.Draw(mask).rounded_rectangle([pad, pad, big - 1 - pad, big - 1 - pad], radius=int(big * 0.22), fill=255)
    out = Image.new("RGBA", (big, big), (0, 0, 0, 0))
    out.paste(grad, (0, 0), mask)
    return out


def drawn(size):
    """24 px and up: the speaker, drawn 4x and scaled down. 24 px gets a simpler, bolder version
    (no cone ring or port) so it still reads at that size."""
    k = 4
    n = size * k
    small = size <= 24
    img = tile(size, k)
    d = ImageDraw.Draw(img)
    w = max(k, round(n * (0.08 if small else 0.05)))
    d.rounded_rectangle([n * 0.26, n * 0.12, n * 0.74, n * 0.72], radius=int(n * 0.07), outline=WHITE, width=w)
    cx = n / 2
    if small:
        cy, r = n * 0.42, n * 0.16
        d.ellipse([cx - r, cy - r, cx + r, cy + r], outline=WHITE, width=w)
        r3 = r * 0.35
        d.ellipse([cx - r3, cy - r3, cx + r3, cy + r3], fill=WHITE)
    else:
        cy, r = n * 0.37, n * 0.15
        d.ellipse([cx - r, cy - r, cx + r, cy + r], outline=WHITE, width=w)
        r2 = r * 0.6
        d.ellipse([cx - r2, cy - r2, cx + r2, cy + r2], outline=WHITE, width=max(k, int(w * 0.8)))
        r3 = r * 0.2
        d.ellipse([cx - r3, cy - r3, cx + r3, cy + r3], fill=WHITE)
        py, pr = n * 0.615, n * 0.045
        d.ellipse([cx - pr * 2.2, py - pr, cx + pr * 2.2, py + pr], outline=WHITE, width=max(k, int(w * 0.75)))
    uh, uy = max(k, round(n * (0.085 if small else 0.06))), n * 0.83
    d.rounded_rectangle([n * 0.22, uy - uh / 2, n * 0.78, uy + uh / 2], radius=uh / 2, fill=WHITE)
    return img.resize((size, size), Image.LANCZOS)


def pixel16():
    img = tile(16).resize((16, 16), Image.LANCZOS)
    d = ImageDraw.Draw(img)
    d.rectangle([4, 2, 11, 11], outline=WHITE)                                            # cabinet
    for x, y in [(7, 4), (8, 4), (6, 5), (9, 5), (6, 6), (9, 6), (7, 7), (8, 7)]:      # woofer ring
        d.point((x, y), fill=WHITE)
    d.point((7, 9), fill=WHITE)                                                           # port
    d.point((8, 9), fill=WHITE)
    d.rectangle([3, 13, 12, 13], outline=WHITE)                                           # underline
    return img


def pixel20():
    img = tile(20).resize((20, 20), Image.LANCZOS)
    d = ImageDraw.Draw(img)
    d.rectangle([5, 2, 14, 14], outline=WHITE)
    d.ellipse([7, 4, 12, 9], outline=WHITE)
    for x, y in [(9, 6), (10, 7), (9, 7), (10, 6)]:
        d.point((x, y), fill=WHITE)
    d.line([8, 12, 11, 12], fill=WHITE)
    d.rectangle([4, 16, 15, 17], fill=WHITE)
    return img


def main():
    frames = {16: pixel16(), 20: pixel20()}
    for s in SIZES:
        frames.setdefault(s, drawn(s))
    write_ico([frames[s] for s in SIZES], os.path.join(HERE, "app.ico"))
    frames[256].save(os.path.join(HERE, "..", "docs", "icon.png"), optimize=True)
    print("Wrote Assets/app.ico and docs/icon.png")


if __name__ == "__main__":
    main()
