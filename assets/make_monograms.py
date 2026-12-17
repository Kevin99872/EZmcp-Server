"""Single-glyph "M" monograms that fuse elements of M, C and P - no extra lettering.

  1 valley  - M whose valley is a rounded C-curve; the right stem carries a P bowl
  2 spine   - M whose left stem is a C-shaped curve; the right stem carries a P bowl
  3 block   - solid M: a C engraved into the left stem, a P bowl ring on the right stem
  4 spine-i - concept 2, inverted (white on black)

Run:  python assets/make_monograms.py       (needs Pillow)
Outputs assets/monograms/monogram-<n>-<name>.svg/.png and monograms-sheet.png
"""
import math
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

OUT = Path(__file__).parent / "monograms"
S = 1024
Y0, Y1 = 270, 754
BLACK, WHITE = "#000000", "#ffffff"


def arc(cx, cy, r, a0, a1, n=96):
    return [(cx + r * math.cos(math.radians(a0 + (a1 - a0) * i / n)),
             cy + r * math.sin(math.radians(a0 + (a1 - a0) * i / n))) for i in range(n + 1)]


def shift(items, dx=0, dy=0):
    out = []
    for it in items:
        if it[0] == "line":
            out.append(("line", [(x + dx, y + dy) for x, y in it[1]], it[2], it[3], it[4]))
        elif it[0] == "poly":
            out.append(("poly", [(x + dx, y + dy) for x, y in it[1]], it[2]))
        else:
            out.append(("disc", it[1] + dx, it[2] + dy, it[3], it[4]))
    return out


# ---------- the monograms: (items, ink, paper) ----------
def valley():
    w = 58
    path = [(210, Y1), (210, Y0), (290, 520)] + arc(440, 520, 150, 180, 0) + [(670, Y0), (670, Y1)]
    items = [("line", path, False, w, BLACK), ("line", arc(775, 375, 105, 0, 360), True, w, BLACK)]
    return shift(items, dx=-33), BLACK, WHITE


def spine():
    return _spine(BLACK, WHITE)


def spine_inverse():
    return _spine(WHITE, BLACK)


def _spine(ink, paper, w=58):
    path = arc(470, 512, 290, 123.4, 236.6) + [(512, 640), (714, Y0), (714, Y1)]
    items = [("line", path, False, w, ink), ("line", arc(814, 370, 100, 0, 360), True, w, ink)]
    return shift(items, dx=-35), ink, paper


def block():
    mx0, mx1, W = 110, 354, 64
    mid = (mx0 + mx1) / 2
    base = [(mx0, 668), (mx0, 284), (mx0 + 62, 284), (mid, 484), (mx1 - 62, 284), (mx1, 284),
            (mx1, 668), (mx1 - W, 668), (mx1 - W, 475), (mid, 668), (mx0 + W, 475), (mx0 + W, 668)]
    kx, ky = 2.3, 1.15
    poly = [(512 + (x - 232) * kx, 512 + (y - 476) * ky) for x, y in base]
    right_stem_x = 512 + (mx1 - W / 2 - 232) * kx
    left_stem_x = 512 + (mx0 + W / 2 - 232) * kx
    top = 512 + (284 - 476) * ky
    items = [
        ("poly", poly, WHITE),
        ("disc", right_stem_x + 78, top + 112, 112, WHITE),         # P bowl, merged into the stem
        ("disc", right_stem_x + 78, top + 112, 50, BLACK),          # ... with its counter
        ("line", arc(left_stem_x, 530, 52, 38, 322), False, 26, BLACK),   # C engraved in the left stem
    ]
    return shift(items, dx=-58), WHITE, BLACK


MONOGRAMS = [("valley", valley), ("spine", spine), ("block", block), ("spine-inverse", spine_inverse)]


# ---------- output ----------
def to_svg(items, paper):
    parts = []
    for it in items:
        if it[0] == "line":
            _, pts, closed, w, col = it
            d = "M" + " L".join(f"{x:.1f},{y:.1f}" for x, y in pts) + (" Z" if closed else "")
            parts.append(f'  <path d="{d}" fill="none" stroke="{col}" stroke-width="{w}" stroke-linecap="round" stroke-linejoin="round"/>')
        elif it[0] == "poly":
            d = "M" + " L".join(f"{x:.1f},{y:.1f}" for x, y in it[1]) + " Z"
            parts.append(f'  <path d="{d}" fill="{it[2]}"/>')
        else:
            parts.append(f'  <circle cx="{it[1]:.1f}" cy="{it[2]:.1f}" r="{it[3]}" fill="{it[4]}"/>')
    return (f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {S} {S}" width="512" height="512">\n'
            f'  <rect width="{S}" height="{S}" rx="200" fill="{paper}" stroke="#d0d0d0" stroke-width="6"/>\n'
            + "\n".join(parts) + "\n</svg>\n")


def render(items, paper, size=512):
    k = 3
    big = size * k
    f = big / S
    img = Image.new("RGB", (big, big), "#f4f4f4")
    d = ImageDraw.Draw(img)
    d.rounded_rectangle([0, 0, big - 1, big - 1], radius=200 * f, fill=paper, outline="#d0d0d0", width=round(5 * f))
    for it in items:
        if it[0] == "line":
            _, pts, closed, w, col = it
            sp = [(x * f, y * f) for x, y in pts]
            seq = sp + [sp[0]] if closed else sp
            ww = w * f
            for a, b in zip(seq, seq[1:]):
                d.line([a, b], fill=col, width=round(ww))
            for x, y in seq:
                d.ellipse([x - ww / 2, y - ww / 2, x + ww / 2, y + ww / 2], fill=col)
        elif it[0] == "poly":
            d.polygon([(x * f, y * f) for x, y in it[1]], fill=it[2])
        else:
            _, x, y, r, col = it
            d.ellipse([(x - r) * f, (y - r) * f, (x + r) * f, (y + r) * f], fill=col)
    return img.resize((size, size), Image.LANCZOS)


if __name__ == "__main__":
    OUT.mkdir(exist_ok=True)
    tiles = []
    for i, (name, fn) in enumerate(MONOGRAMS, 1):
        items, ink, paper = fn()
        (OUT / f"monogram-{i}-{name}.svg").write_text(to_svg(items, paper), encoding="utf-8")
        im = render(items, paper)
        im.save(OUT / f"monogram-{i}-{name}.png")
        tiles.append((i, name, im))
    pad, cols = 36, 2
    W = cols * 512 + (cols + 1) * pad
    H = 2 * (512 + 56) + 2 * pad
    sheet = Image.new("RGB", (W, H), "#f4f4f4")
    sd = ImageDraw.Draw(sheet)
    font = ImageFont.load_default(size=30)
    for n, (i, name, im) in enumerate(tiles):
        x = pad + (n % cols) * (512 + pad)
        y = pad + (n // cols) * (512 + 56 + pad)
        sheet.paste(im, (x, y))
        sd.text((x + 8, y + 512 + 6), f"{i}  {name}", fill="#222", font=font)
    sheet.save(OUT / "monograms-sheet.png")
    print("wrote", len(tiles), "monograms + sheet")
