"""MURAS UI theme sprites: felt panels with a gold kochkor-muyuz (ram horn) ornament, bevelled buttons, shadows.
All sprites are drawn at 2x (sprite pixelsPerUnit = 200 in Unity) and supersampled for smooth edges."""
import math
import os
import random
from PIL import Image, ImageDraw, ImageFilter

OUT = os.path.join(os.path.dirname(__file__), "out")
os.makedirs(OUT, exist_ok=True)
GOLD = (222, 176, 82)
SS = 4  # supersampling


def rr_mask(w, h, r, inset=0, ss=SS):
    m = Image.new("L", (w * ss, h * ss), 0)
    ImageDraw.Draw(m).rounded_rectangle([inset * ss, inset * ss, (w - inset) * ss - 1, (h - inset) * ss - 1], r * ss, fill=255)
    return m.resize((w, h), Image.LANCZOS)


def rr_outline(w, h, r, inset, width, ss=SS):
    m = Image.new("L", (w * ss, h * ss), 0)
    ImageDraw.Draw(m).rounded_rectangle([inset * ss, inset * ss, (w - inset) * ss - 1, (h - inset) * ss - 1], r * ss, outline=255, width=int(width * ss))
    return m.resize((w, h), Image.LANCZOS)


def vgrad(w, h, top, bottom):
    g = Image.new("RGB", (1, h))
    for y in range(h):
        t = y / max(1, h - 1)
        g.putpixel((0, y), tuple(int(top[i] + (bottom[i] - top[i]) * t) for i in range(3)))
    return g.resize((w, h))


def put(base, color, mask, alpha=1.0):
    layer = Image.new("RGBA", base.size, color + (0,))
    layer.putalpha(mask.point(lambda v: int(v * alpha)))
    base.alpha_composite(layer)


# ------------------------------------------------------------------ panel (window)
def panel():
    w = h = 192
    r = 40
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    body = vgrad(w, h, (46, 34, 25), (22, 16, 12)).convert("RGBA")
    body.putalpha(rr_mask(w, h, r))
    img.alpha_composite(body)
    put(img, (8, 5, 3), rr_outline(w, h, r, 1, 3), 0.95)                 # dark outer rim
    put(img, (255, 236, 200), rr_outline(w, h, r - 2, 4, 1.4), 0.10)      # soft inner light edge
    put(img, GOLD, rr_outline(w, h, r - 14, 16, 2.2), 0.60)               # gold hairline
    put(img, GOLD, rr_outline(w, h, r - 18, 22, 1.0), 0.22)               # second faint line
    img.save(os.path.join(OUT, "panel.png"))


def felt():
    """Tileable felt grain (light speckle, very low alpha)."""
    random.seed(7)
    n = 256
    base = Image.new("L", (n, n))
    px = base.load()
    for y in range(n):
        for x in range(n):
            px[x, y] = random.randint(0, 255)
    # wrap-blur for a soft woolly grain, tileable
    big = Image.new("L", (n * 3, n * 3))
    for i in range(3):
        for j in range(3):
            big.paste(base, (i * n, j * n))
    big = big.filter(ImageFilter.GaussianBlur(1.6))
    fib = Image.new("L", (n * 3, n * 3), 0)
    d = ImageDraw.Draw(fib)
    for _ in range(900):                                    # short wool fibres
        x, y = random.uniform(0, n * 3), random.uniform(0, n * 3)
        a = random.uniform(0, math.pi)
        l = random.uniform(4, 10)
        d.line([x, y, x + math.cos(a) * l, y + math.sin(a) * l], fill=random.randint(120, 255), width=1)
    fib = fib.filter(ImageFilter.GaussianBlur(0.6))
    big = Image.blend(big, fib, 0.35).crop((n, n, 2 * n, 2 * n))
    lo, hi = min(big.getdata()), max(big.getdata())
    a = big.point(lambda v: int((v - lo) / max(1, hi - lo) * 255))
    out = Image.new("RGBA", (n, n), (255, 238, 210, 0))
    out.putalpha(a.point(lambda v: int(max(0, v - 110) * 0.16)))
    out.save(os.path.join(OUT, "felt.png"))


def shadow():
    w = h = 256
    m = Image.new("L", (w, h), 0)
    ImageDraw.Draw(m).rounded_rectangle([56, 64, w - 57, h - 49], 40, fill=255)
    m = m.filter(ImageFilter.GaussianBlur(22))
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    img.putalpha(m.point(lambda v: int(v * 0.85)))
    img.save(os.path.join(OUT, "shadow.png"))


# ------------------------------------------------------------------ kochkor muyuz ornament
def horn_points(cx, cy, s, side, turns=1.25):
    """Ram horn: rises from the stem, then curls outward into a spiral. side = -1 (left) / +1 (right)."""
    pts = []
    n = 70
    for i in range(n + 1):
        t = i / n
        ang = math.pi * 0.5 + side * (t * turns * 2 * math.pi) * -1   # start pointing up
        rad = s * (1.0 - 0.78 * t)
        ox = cx + side * s * 0.95
        oy = cy - s * 0.15
        x = ox + math.cos(ang) * rad * -side
        y = oy - math.sin(ang) * rad
        pts.append((x, y))
    return pts


def motif(draw, cx, cy, s, width, fill):
    # central stem + diamond, two horns curling out
    draw.line([(cx, cy + s * 0.9), (cx, cy - s * 0.2)], fill=fill, width=width)
    for side in (-1, 1):
        pts = horn_points(cx, cy - s * 0.2, s * 0.62, side)
        draw.line([(cx, cy - s * 0.2)] + pts, fill=fill, width=width, joint="curve")
    d = s * 0.28
    draw.polygon([(cx, cy + s * 0.25 - d), (cx + d, cy + s * 0.25), (cx, cy + s * 0.25 + d), (cx - d, cy + s * 0.25)], fill=fill)


def band():
    """Ribbon for the top edge of a window (2x: 384 x 52). Borders 56 px left/right — Unity tiles the centre."""
    w, h = 384, 52
    k = 5
    big = Image.new("RGBA", (w * k, h * k), (0, 0, 0, 0))
    d = ImageDraw.Draw(big)
    # dark felt body with pointed ends
    body = [(0, h * k / 2), (22 * k, 6 * k), (w * k - 22 * k, 6 * k), (w * k, h * k / 2), (w * k - 22 * k, (h - 6) * k), (22 * k, (h - 6) * k)]
    d.polygon(body, fill=(30, 22, 16, 255))
    d.line(body + [body[0]], fill=GOLD + (255,), width=int(2.2 * k), joint="curve")
    d.line([(26 * k, 11 * k), (w * k - 26 * k, 11 * k)], fill=GOLD + (120,), width=int(1.0 * k))
    d.line([(26 * k, (h - 11) * k), (w * k - 26 * k, (h - 11) * k)], fill=GOLD + (120,), width=int(1.0 * k))
    # centre tile 56..328 (272 px): 3 motifs, plus a diamond at each end cap
    for cx in (56 + 272 * (i + 0.5) / 3 for i in range(3)):
        motif(d, cx * k, h * 0.56 * k, 15 * k, int(2.6 * k), GOLD + (255,))
    for cx in (30, w - 30):
        r = 5 * k
        d.polygon([(cx * k, h / 2 * k - r), (cx * k + r, h / 2 * k), (cx * k, h / 2 * k + r), (cx * k - r, h / 2 * k)], fill=GOLD + (255,))
    big.resize((w, h), Image.LANCZOS).save(os.path.join(OUT, "band.png"))


def corner():
    """Top-left corner ornament (2x: 160): a big ram horn curling into the corner."""
    n = 128
    k = 6
    big = Image.new("L", (n * k, n * k), 0)
    d = ImageDraw.Draw(big)
    lw = int(3 * k)
    # L-shaped rails
    d.line([(14 * k, 120 * k), (14 * k, 30 * k)], fill=170, width=int(1.6 * k))
    d.line([(30 * k, 14 * k), (120 * k, 14 * k)], fill=170, width=int(1.6 * k))
    # spiral at the corner
    pts = []
    for i in range(140):
        t = i / 139
        ang = math.pi * 1.25 - t * 2.3 * math.pi
        rad = 30 * (1 - 0.82 * t) * k
        pts.append((40 * k + math.cos(ang) * rad, 40 * k + math.sin(ang) * rad))
    d.line(pts, fill=255, width=lw, joint="curve")
    # little horns along both rails
    for p in (70, 100):
        d.ellipse([(14 - 3) * k, (p - 3) * k, (14 + 3) * k, (p + 3) * k], fill=230)
        d.ellipse([(p - 3) * k, (14 - 3) * k, (p + 3) * k, (14 + 3) * k], fill=230)
    m = big.resize((n, n), Image.LANCZOS)
    img = Image.new("RGBA", (n, n), GOLD + (0,))
    img.putalpha(m)
    img.save(os.path.join(OUT, "corner.png"))


def medallion():
    """Tumar (triangle amulet) medallion that sits on the top edge of a window (2x: 96 x 64)."""
    w, h = 96, 64
    k = 6
    img = Image.new("RGBA", (w * k, h * k), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    cx = w * k / 2
    # dark felt diamond body with gold rim
    pts = [(cx, 4 * k), (cx + 40 * k, 32 * k), (cx, 60 * k), (cx - 40 * k, 32 * k)]
    d.polygon(pts, fill=(30, 22, 16, 255))
    d.line(pts + [pts[0]], fill=GOLD + (255,), width=int(2.5 * k), joint="curve")
    inner = [(cx, 16 * k), (cx + 22 * k, 32 * k), (cx, 48 * k), (cx - 22 * k, 32 * k)]
    d.line(inner + [inner[0]], fill=GOLD + (200,), width=int(1.6 * k))
    tri = [(cx, 22 * k), (cx + 9 * k, 38 * k), (cx - 9 * k, 38 * k)]          # tumar triangle
    d.polygon(tri, fill=GOLD + (255,))
    img.resize((w, h), Image.LANCZOS).save(os.path.join(OUT, "medallion.png"))


# ------------------------------------------------------------------ buttons, cards, misc (grayscale: tinted in Unity)
def button():
    w, h, r = 128, 96, 20
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    body = vgrad(w, h, (255, 255, 255), (188, 188, 188)).convert("RGBA")
    body.putalpha(rr_mask(w, h, r, 2))
    img.alpha_composite(body)
    put(img, (110, 110, 110), rr_outline(w, h, r, 2, 2.5), 0.9)             # rim (tinted darker)
    hl = Image.new("L", (w, h), 0)
    ImageDraw.Draw(hl).line([(r, 7), (w - r, 7)], fill=255, width=2)
    hl = hl.filter(ImageFilter.GaussianBlur(0.8))
    put(img, (255, 255, 255), hl, 0.55)                                   # top highlight
    # tiny drop shadow under the button
    sh = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    m = rr_mask(w, h, r, 2).filter(ImageFilter.GaussianBlur(3))
    shadow_layer = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    shadow_layer.putalpha(m.point(lambda v: int(v * 0.35)))
    sh.alpha_composite(shadow_layer, (0, 3))
    sh.alpha_composite(img)
    sh.save(os.path.join(OUT, "button.png"))


def button_rim():
    w, h, r = 128, 96, 20
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    glow = rr_outline(w, h, r, 2, 5).filter(ImageFilter.GaussianBlur(3))
    put(img, (255, 214, 120), glow, 0.55)
    put(img, (255, 214, 120), rr_outline(w, h, r, 2, 2.2), 1.0)
    img.save(os.path.join(OUT, "button_rim.png"))


def card():
    w = h = 96
    r = 20
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    body = vgrad(w, h, (255, 255, 255), (222, 222, 222)).convert("RGBA")
    body.putalpha(rr_mask(w, h, r))
    img.alpha_composite(body)
    put(img, (150, 150, 150), rr_outline(w, h, r, 0.5, 2), 0.8)
    hl = Image.new("L", (w, h), 0)
    ImageDraw.Draw(hl).line([(r, 4), (w - r, 4)], fill=255, width=2)
    put(img, (255, 255, 255), hl.filter(ImageFilter.GaussianBlur(0.7)), 0.35)
    img.save(os.path.join(OUT, "card.png"))


def circle():
    n = 96
    img = Image.new("RGBA", (n, n), (0, 0, 0, 0))
    k = SS
    m = Image.new("L", (n * k, n * k), 0)
    ImageDraw.Draw(m).ellipse([4 * k, 4 * k, (n - 4) * k, (n - 4) * k], fill=255)
    body = vgrad(n, n, (255, 255, 255), (190, 190, 190)).convert("RGBA")
    body.putalpha(m.resize((n, n), Image.LANCZOS))
    img.alpha_composite(body)
    rim = Image.new("L", (n * k, n * k), 0)
    ImageDraw.Draw(rim).ellipse([5 * k, 5 * k, (n - 5) * k, (n - 5) * k], outline=255, width=3 * k)
    put(img, GOLD, rim.resize((n, n), Image.LANCZOS), 0.9)
    img.save(os.path.join(OUT, "circle.png"))


def vignette():
    n = 256
    img = Image.new("RGBA", (n, n), (0, 0, 0, 0))
    a = Image.new("L", (n, n))
    px = a.load()
    for y in range(n):
        for x in range(n):
            dx, dy = (x - n / 2) / (n / 2), (y - n / 2) / (n / 2)
            d = min(1.0, math.sqrt(dx * dx * 0.8 + dy * dy))
            px[x, y] = int(255 * (0.62 + 0.38 * d ** 1.6))
    img.putalpha(a)
    img.save(os.path.join(OUT, "vignette.png"))


def divider():
    """Thin gold divider with a diamond in the middle (2x: 512 x 24)."""
    w, h = 512, 24
    k = 4
    big = Image.new("L", (w * k, h * k), 0)
    d = ImageDraw.Draw(big)
    for x in range(0, w * k):
        t = abs(x - w * k / 2) / (w * k / 2)
        v = int(255 * max(0, 1 - t ** 1.5))
        d.line([(x, h * k / 2 - k * 0.7), (x, h * k / 2 + k * 0.7)], fill=v)
    c = w * k / 2
    s = 7 * k
    d.polygon([(c, h * k / 2 - s), (c + s, h * k / 2), (c, h * k / 2 + s), (c - s, h * k / 2)], fill=255)
    m = big.resize((w, h), Image.LANCZOS)
    img = Image.new("RGBA", (w, h), GOLD + (0,))
    img.putalpha(m)
    img.save(os.path.join(OUT, "divider.png"))


if __name__ == "__main__":
    for f in (panel, felt, shadow, band, corner, medallion, button, button_rim, card, circle, vignette, divider):
        f()
    print("ok", sorted(os.listdir(OUT)))
