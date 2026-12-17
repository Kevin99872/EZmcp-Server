"""Six logo concepts for EZmcp-Server (black line art on white, each contains the MCP ligature).

  1 agent   - friendly agent mascot above the MCP wordmark
  2 plug    - a connector plug whose body holds the MCP ligature
  3 nodes   - M drawn as a node graph, wordmark below
  4 house   - a house whose roof is an M, MCP living inside
  5 seal    - round stamp / seal
  6 chip    - IC chip with pins

Run:  python assets/make_concepts.py     (needs Pillow; reuses the ligature from make_icon.py)
Outputs concept-<n>-<name>.svg / .png and concepts-sheet.png in assets/concepts/.
"""
import math
import sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

sys.path.insert(0, str(Path(__file__).parent))
import make_icon  # noqa: E402

OUT = Path(__file__).parent / "concepts"
S = 1024
INK, PAPER = "#000000", "#ffffff"


# ---------- geometry ----------
def arc(cx, cy, r, a0, a1, n=64):
    return [(cx + r * math.cos(math.radians(a0 + (a1 - a0) * i / n)),
             cy + r * math.sin(math.radians(a0 + (a1 - a0) * i / n))) for i in range(n + 1)]


def rrect(x0, y0, x1, y1, r):
    return (arc(x1 - r, y0 + r, r, -90, 0) + arc(x1 - r, y1 - r, r, 0, 90)
            + arc(x0 + r, y1 - r, r, 90, 180) + arc(x0 + r, y0 + r, r, 180, 270))


def ligature(cx, cy, scale, w):
    """The MCP line-art ligature from make_icon, scaled and moved to (cx, cy)."""
    items = []
    for pts, closed in make_icon.ligature_strokes():
        items.append(("line", [((x - 512) * scale + cx, (y - 512) * scale + cy) for x, y in pts], closed, w))
    return items


def line(pts, w, closed=False): return ("line", pts, closed, w)
def disc(x, y, r, color=INK): return ("disc", x, y, r, color)


# ---------- concepts ----------
def agent():
    w = 34
    return [
        line(rrect(262, 250, 762, 600, 100), w, True),
        line([(512, 250), (512, 170)], w), disc(512, 134, 36),
        line([(212, 385), (212, 470)], w), line([(812, 385), (812, 470)], w),
        disc(420, 392, 30), disc(604, 392, 30),
        line(arc(512, 410, 74, 35, 145), w),
        *ligature(512, 770, 0.5, 26),
    ]


def plug():
    w = 34
    return [
        line(rrect(272, 340, 752, 660, 90), w, True),
        line([(420, 340), (420, 200)], w), line([(604, 340), (604, 200)], w),
        line([(512, 660), (512, 720)] + arc(582, 720, 70, 180, 90)[1:] + [(770, 790)], w),
        *ligature(512, 500, 0.46, 24),
    ]


def nodes():
    w = 30
    v = [(200, 640), (200, 290), (512, 520), (824, 290), (824, 640)]
    items = [line(v, w)]
    for x, y in v:
        items += [disc(x, y, 46), disc(x, y, 20, PAPER)]
    items += ligature(512, 815, 0.38, 20)
    return items


def house():
    w = 34
    roof = [(210, 730), (210, 400), (361, 262), (512, 400), (663, 262), (814, 400), (814, 730), (210, 730)]
    return [line(roof, w), *ligature(512, 580, 0.5, 26)]


def seal():
    return [
        line(arc(512, 512, 392, 0, 360, 120), 26, True),
        line(arc(512, 512, 336, 0, 360, 120), 10, True),
        disc(512 - 364, 512, 15), disc(512 + 364, 512, 15),
        *ligature(512, 512, 0.7, 30),
    ]


def chip():
    w = 32
    items = [line(rrect(262, 262, 762, 762, 70), w, True)]
    for p in (382, 512, 642):
        items += [line([(p, 262), (p, 164)], w), line([(p, 762), (p, 860)], w),
                  line([(262, p), (164, p)], w), line([(762, p), (860, p)], w)]
    items += ligature(512, 512, 0.52, 26)
    return items


CONCEPTS = [("agent", agent), ("plug", plug), ("nodes", nodes), ("house", house), ("seal", seal), ("chip", chip)]


# ---------- output ----------
def to_svg(items):
    parts = []
    for it in items:
        if it[0] == "line":
            _, pts, closed, w = it
            d = "M" + " L".join(f"{x:.1f},{y:.1f}" for x, y in pts) + (" Z" if closed else "")
            parts.append(f'  <path d="{d}" fill="none" stroke="{INK}" stroke-width="{w}" stroke-linecap="round" stroke-linejoin="round"/>')
        else:
            _, x, y, r, color = it
            parts.append(f'  <circle cx="{x}" cy="{y}" r="{r}" fill="{color}"/>')
    body = "\n".join(parts)
    return (f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {S} {S}" width="512" height="512">\n'
            f'  <rect width="{S}" height="{S}" rx="200" fill="{PAPER}" stroke="#d8d8d8" stroke-width="6"/>\n{body}\n</svg>\n')


def render(items, size=512):
    k = 3
    big = size * k
    f = big / S
    img = Image.new("RGB", (big, big), "#f4f4f4")
    d = ImageDraw.Draw(img)
    d.rounded_rectangle([0, 0, big - 1, big - 1], radius=200 * f, fill=PAPER, outline="#d8d8d8", width=round(5 * f))
    for it in items:
        if it[0] == "line":
            _, pts, closed, w = it
            sp = [(x * f, y * f) for x, y in pts]
            seq = sp + [sp[0]] if closed else sp
            ww = w * f
            for a, b in zip(seq, seq[1:]):
                d.line([a, b], fill=INK, width=round(ww))
            for x, y in seq:
                d.ellipse([x - ww / 2, y - ww / 2, x + ww / 2, y + ww / 2], fill=INK)
        else:
            _, x, y, r, color = it
            d.ellipse([(x - r) * f, (y - r) * f, (x + r) * f, (y + r) * f], fill=color)
    return img.resize((size, size), Image.LANCZOS)


if __name__ == "__main__":
    OUT.mkdir(exist_ok=True)
    tiles = []
    for i, (name, fn) in enumerate(CONCEPTS, 1):
        items = fn()
        (OUT / f"concept-{i}-{name}.svg").write_text(to_svg(items), encoding="utf-8")
        im = render(items)
        im.save(OUT / f"concept-{i}-{name}.png")
        tiles.append((i, name, im))

    pad, cols = 36, 3
    W = cols * 512 + (cols + 1) * pad
    H = 2 * (512 + 56) + 2 * pad
    sheet = Image.new("RGB", (W, H), "#f4f4f4")
    font = ImageFont.load_default(size=30)
    sd = ImageDraw.Draw(sheet)
    for n, (i, name, im) in enumerate(tiles):
        x = pad + (n % cols) * (512 + pad)
        y = pad + (n // cols) * (512 + 56 + pad)
        sheet.paste(im, (x, y))
        sd.text((x + 8, y + 512 + 6), f"{i}  {name}", fill="#222", font=font)
    sheet.save(OUT / "concepts-sheet.png")
    print("wrote", len(tiles), "concepts + concepts-sheet.png")
