"""Generates the EZmcp-Server icon: the single-glyph "spine" M monogram (M + C + P fused),
drawn as a line in the app's theme colours (a gradient) on a dark tile.

Outputs: icon.svg, icon-1024.png, icon-256.png, mcp.ico (default theme: ocean) and
icon-256-<theme>.png for every theme (the GUI swaps its window icon with the theme).
Keep THEMES in sync with Themes.All in src/EZmcpServer.Core/Settings.cs.

Run:  python assets/make_icon.py        (needs Pillow)
"""
import math
import struct
import sys
from io import BytesIO
from pathlib import Path

from PIL import Image, ImageDraw

import make_monograms as mm

sys.path.insert(0, str(Path(__file__).parent))
OUT = Path(__file__).parent
S = 1024                 # design grid
Y0, Y1 = 300, 724        # top / bottom of the letters
OX = -4                  # horizontal nudge so the whole mark is centred


def arc(cx, cy, r, a0, a1, n=96):
    """Points on a circle arc, angles in degrees, screen coordinates (y down)."""
    return [(cx + r * math.cos(math.radians(a0 + (a1 - a0) * i / n)),
             cy + r * math.sin(math.radians(a0 + (a1 - a0) * i / n))) for i in range(n + 1)]


def ligature_strokes():
    """The earlier MCP line-art ligature (kept for make_concepts.py). Each stroke is (points, closed)."""
    m = [(140, Y1), (140, Y0), (270, 640), (400, Y0), (400, Y1)]          # M
    c = arc(562, 512, 196, 44.4, 315.6)                                  # C : open to the right
    p_stem = [(702, Y0), (702, Y1)]                                      # P stem
    p_bowl = arc(802, 404, 102, 0, 360)                                  # P bowl (full circle, tangent to stem)
    out = [(m, False), (c, False), (p_stem, False), (p_bowl, True)]
    return [([(x + OX, y) for x, y in pts], closed) for pts, closed in out]


# id -> (colour A, colour B); must match Themes.All in the C# code
THEMES = {
    "ocean": ("#38BDF8", "#6366F1"),
    "violet": ("#A78BFA", "#EC4899"),
    "emerald": ("#34D399", "#0EA5E9"),
    "sunset": ("#FB923C", "#F43F5E"),
}
TILE = "#0B1020"


def hex_rgb(h):
    return tuple(int(h[i:i + 2], 16) for i in (1, 3, 5))


def weight(size):
    """Stroke weight on the 1024 grid; thicker for tiny sizes so the lines survive."""
    return 58 if size >= 128 else 72 if size >= 48 else 92


def items_for(size):
    """The spine monogram: M whose left stem is a C-curve, right stem carries a P bowl."""
    items, _, _ = mm._spine(mm.BLACK, mm.WHITE, weight(size))
    return [it for it in items if it[0] == "line"]


def x_range(items):
    xs = [x for it in items for x, _ in it[1]]
    return min(xs), max(xs)


def svg(theme="ocean"):
    a, b = THEMES[theme]
    items = items_for(1024)
    x0, x1 = x_range(items)
    paths = "\n".join(
        '  <path d="M' + " L".join(f"{x:.1f},{y:.1f}" for x, y in pts) + (" Z" if closed else "") + '"/>'
        for _, pts, closed, _w, _c in items)
    w = items[0][3]
    return f"""<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {S} {S}" width="512" height="512">
  <title>EZmcp-Server</title>
  <defs>
    <linearGradient id="g" gradientUnits="userSpaceOnUse" x1="{x0:.0f}" y1="0" x2="{x1:.0f}" y2="0">
      <stop offset="0" stop-color="{a}"/>
      <stop offset="1" stop-color="{b}"/>
    </linearGradient>
  </defs>
  <rect width="{S}" height="{S}" rx="200" fill="{TILE}"/>
  <g fill="none" stroke="url(#g)" stroke-width="{w}" stroke-linecap="round" stroke-linejoin="round">
{paths}
  </g>
</svg>
"""


def render(size, theme="ocean"):
    k = 4
    big = size * k
    f = big / S
    ca, cb = hex_rgb(THEMES[theme][0]), hex_rgb(THEMES[theme][1])
    items = items_for(size)
    x0, x1 = x_range(items)

    def col(x):                       # gradient along x, in design units
        t = min(1, max(0, (x - x0) / (x1 - x0)))
        return tuple(round(ca[i] + (cb[i] - ca[i]) * t) for i in range(3)) + (255,)

    img = Image.new("RGBA", (big, big), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    d.rounded_rectangle([0, 0, big - 1, big - 1], radius=200 * f, fill=hex_rgb(TILE) + (255,))
    for _, pts, closed, w, _c in items:
        sp = [(x * f, y * f) for x, y in pts]
        seq = sp + [sp[0]] if closed else sp
        ww = w * f
        for (ax, ay), (bx, by) in zip(seq, seq[1:]):
            d.line([(ax, ay), (bx, by)], fill=col((ax + bx) / 2 / f), width=round(ww))
        for x, y in seq:
            d.ellipse([x - ww / 2, y - ww / 2, x + ww / 2, y + ww / 2], fill=col(x / f))
    return img.resize((size, size), Image.LANCZOS)


def write_ico(path, sizes, theme="ocean"):
    blobs = []
    for s in sizes:
        buf = BytesIO()
        render(s, theme).save(buf, format="PNG")
        blobs.append((s, buf.getvalue()))
    head = struct.pack("<HHH", 0, 1, len(blobs))
    offset = 6 + 16 * len(blobs)
    entries, data = b"", b""
    for s, b in blobs:
        entries += struct.pack("<BBBBHHII", 0 if s >= 256 else s, 0 if s >= 256 else s, 0, 0, 1, 32, len(b), offset)
        offset += len(b)
        data += b
    path.write_bytes(head + entries + data)


if __name__ == "__main__":
    (OUT / "icon.svg").write_text(svg(), encoding="utf-8")
    render(1024).save(OUT / "icon-1024.png")
    render(256).save(OUT / "icon-256.png")
    write_ico(OUT / "mcp.ico", [16, 24, 32, 48, 64, 128, 256])
    for t in THEMES:
        render(256, t).save(OUT / f"icon-256-{t}.png")
        (OUT / f"icon-{t}.svg").write_text(svg(t), encoding="utf-8")
    print("wrote icon.svg, icon-1024.png, icon-256.png, mcp.ico + per-theme icon-256-<theme>.png / icon-<theme>.svg")
