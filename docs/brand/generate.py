import math
import sys
from pathlib import Path

from PIL import Image, ImageDraw

REPO = Path(sys.argv[1]) if len(sys.argv) > 1 else Path(__file__).resolve().parents[2]

CRIMSON = "#F0193D"
INK = "#0B0A0B"
MONO = "'Space Mono', ui-monospace, 'Cascadia Mono', Consolas, Menlo, monospace"
SANS = "'Open Sans', 'Segoe UI', 'Helvetica Neue', Helvetica, Arial, sans-serif"
TAGLINE = "Your NAS drives, connected and kept that way."

MARK_COLORS = {
    "dark": dict(front=CRIMSON, back="#7A1A2B", rung="#5C1824"),
    "light": dict(front=CRIMSON, back="#F2A7B5", rung="#F6C4CE"),
    "taskbar-dark": dict(front="#FF4D67", back="#9A2238", rung="#7A1A2B"),
    "taskbar-light": dict(front="#D21A3A", back="#EE8496", rung="#F2A7B5"),
}

SCENE = {
    "dark": dict(top="#0E0B0C", bottom="#170709", glow=CRIMSON, glow_opacity=0.16, grid=CRIMSON, minor=0.06, major=0.12,
                 front=CRIMSON, back="#6E1627", pair=("#6E1627", "#4A1019"), node=INK, word="#FFFFFF", text="#C9BFC1",
                 label="#8A7F82", leader="#A39A95"),
    "light": dict(top="#FFFFFF", bottom="#FBEFF1", glow=CRIMSON, glow_opacity=0.08, grid=CRIMSON, minor=0.05, major=0.1,
                  front=CRIMSON, back="#F2A7B5", pair=("#F6C4CE", "#F9D9DF"), node="#FFFFFF", word="#0B0A0B", text="#3B3B40",
                  label="#6E6E75", leader="#8A7F82"),
}


def num(v):
    s = f"{v:.2f}".rstrip("0").rstrip(".")
    return "0" if s in ("", "-0") else s


def lin(a, b, n):
    return [a + (b - a) * i / n for i in range(n + 1)]


def helix(length, amp, turns, steps_per_turn=96):
    total = 2 * math.pi * turns
    fronts, backs = [], []
    for side in (1, -1):
        k = 0
        while k * math.pi < total - 1e-9:
            a, b = k * math.pi, min((k + 1) * math.pi, total)
            n = max(2, round(steps_per_turn * (b - a) / (2 * math.pi)))
            pts = [(side * amp * math.cos(t), length * t / total) for t in lin(a, b, n)]
            (fronts if side * math.sin((a + b) / 2) > 0 else backs).append(pts)
            k += 1
    return fronts, backs


def rungs(length, amp, turns, count, min_span):
    total = 2 * math.pi * turns
    out = []
    for i in range(1, count):
        t = total * i / count
        x = amp * math.cos(t)
        if abs(2 * x) > min_span:
            out.append((length * t / total, x, -x, math.sin(t)))
    return out


def path_d(points):
    return "M" + " L".join(f"{num(x)} {num(y)}" for x, y in points)


def line(points, width, color):
    return (f'<path d="{path_d(points)}" fill="none" stroke="{color}" stroke-width="{num(width)}" '
            f'stroke-linecap="round" stroke-linejoin="round"/>')


def mark_parts(variant):
    c = MARK_COLORS[variant]
    cx, top, length, amp = 16, 4, 24, 7
    fronts, backs = helix(length, amp, 1)

    def move(pts):
        return [(cx + x, top + y) for x, y in pts]

    parts = [("line", [(cx + x1, top + y), (cx + x2, top + y)], 1.3, c["rung"]) for y, x1, x2, _ in rungs(length, amp, 1, 8, 3)]
    parts += [("line", move(p), 2.2, c["back"]) for p in backs]
    parts += [("line", move(p), 2.4, c["front"]) for p in fronts]
    parts += [("dot", (cx + x, top + y), 2.1, c["front"]) for y in (0, length) for x in (-amp, amp)]
    return parts


def mark_elements(variant):
    out = []
    for kind, geo, w, color in mark_parts(variant):
        if kind == "line":
            out.append(line(geo, w, color))
        else:
            out.append(f'<circle cx="{num(geo[0])}" cy="{num(geo[1])}" r="{num(w)}" fill="{color}"/>')
    return out


def mark_svg(variant, size=128, background=None):
    out = [f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 32 32" width="{size}" height="{size}">']
    if background:
        out.append(f'<rect width="32" height="32" rx="7" fill="{background}"/>')
    out += mark_elements(variant)
    out.append("</svg>")
    return "\n".join(out) + "\n"


def mark_png(variant, px):
    k = 8
    scale = px * k / 32
    im = Image.new("RGBA", (px * k, px * k), (0, 0, 0, 0))
    draw = ImageDraw.Draw(im)
    for kind, geo, w, color in mark_parts(variant):
        if kind == "line":
            if px < 24 and w < 2:
                continue
            width = max(k, round(w * scale))
            pts = [(x * scale, y * scale) for x, y in geo]
            draw.line(pts, fill=color, width=width, joint="curve")
            for x, y in (pts[0], pts[-1]):
                draw.ellipse([x - width / 2, y - width / 2, x + width / 2, y + width / 2], fill=color)
        else:
            x, y, r = geo[0] * scale, geo[1] * scale, w * scale
            draw.ellipse([x - r, y - r, x + r, y + r], fill=color)
    return im.resize((px, px), Image.LANCZOS)


def write_ico(variant, path):
    sizes = [16, 20, 24, 32, 40, 48, 64, 96, 128, 256]
    images = [mark_png(variant, s) for s in sizes]
    images[-1].save(path, format="ICO", sizes=[(s, s) for s in sizes], append_images=images[:-1])


def fade(key, color, x1, y1, x2, y2, edge=0.14):
    return (f'<linearGradient id="{key}" gradientUnits="userSpaceOnUse" x1="{num(x1)}" y1="{num(y1)}" x2="{num(x2)}" y2="{num(y2)}">'
            f'<stop offset="0" stop-color="{color}" stop-opacity="0"/>'
            f'<stop offset="{edge}" stop-color="{color}" stop-opacity="1"/>'
            f'<stop offset="{1 - edge}" stop-color="{color}" stop-opacity="1"/>'
            f'<stop offset="1" stop-color="{color}" stop-opacity="0"/></linearGradient>')


def big_helix(theme, length, amp, turns, place, span, key, labels=()):
    th = SCENE[theme]
    fronts, backs = helix(length, amp, turns)
    pairs = rungs(length, amp, turns, round(turns * 14), amp * 0.5)
    (ax, ay), (bx, by) = span
    defs = "".join(fade(f"{key}-{name}", color, ax, ay, bx, by) for name, color in (
        ("front", th["front"]), ("back", th["back"]), ("p0", th["pair"][0]), ("p1", th["pair"][1]), ("node", th["node"])))
    out = [f"<defs>{defs}</defs>"]
    gap = 5
    for y, x1, x2, _ in pairs:
        lo, hi = sorted((x1, x2))
        mid = (lo + hi) / 2
        out.append(line([place(lo, y), place(mid - gap, y)], 4, f"url(#{key}-p0)"))
        out.append(line([place(mid + gap, y), place(hi, y)], 4, f"url(#{key}-p1)"))
    out += [line([place(x, y) for x, y in p], 4, f"url(#{key}-back)") for p in backs]
    for y, x1, x2, depth in pairs:
        px, py = place(x1 if depth < 0 else x2, y)
        out.append(f'<circle cx="{num(px)}" cy="{num(py)}" r="4" fill="url(#{key}-node)" stroke="url(#{key}-back)" stroke-width="2"/>')
    out += [line([place(x, y) for x, y in p], 5.5, f"url(#{key}-front)") for p in fronts]
    for i, (y, x1, x2, depth) in enumerate(pairs):
        px, py = place(x2 if depth < 0 else x1, y)
        fill = f"url(#{key}-front)" if i % 4 == 1 else f"url(#{key}-node)"
        out.append(f'<circle cx="{num(px)}" cy="{num(py)}" r="5.5" fill="{fill}" stroke="url(#{key}-front)" stroke-width="2.5"/>')
    anchors = []
    for index in labels:
        y, x1, x2, depth = pairs[index]
        anchors.append(place(x2 if depth < 0 else x1, y))
    return out, anchors


def grid(theme, w, h, key, minor=28, major=140):
    th = SCENE[theme]
    return [
        f'<defs><pattern id="{key}-minor" width="{minor}" height="{minor}" patternUnits="userSpaceOnUse">'
        f'<path d="M{minor} 0H0V{minor}" fill="none" stroke="{th["grid"]}" stroke-opacity="{th["minor"]}" stroke-width="1"/></pattern>'
        f'<pattern id="{key}-major" width="{major}" height="{major}" patternUnits="userSpaceOnUse">'
        f'<path d="M{major} 0H0V{major}" fill="none" stroke="{th["grid"]}" stroke-opacity="{th["major"]}" stroke-width="1"/></pattern></defs>',
        f'<rect width="{w}" height="{h}" fill="url(#{key}-minor)"/>',
        f'<rect width="{w}" height="{h}" fill="url(#{key}-major)"/>',
    ]


def backdrop(theme, w, h, key, glow=(0.5, 0.45)):
    th = SCENE[theme]
    return [
        f'<defs><linearGradient id="{key}-sky" x1="0" y1="0" x2="0" y2="1">'
        f'<stop offset="0" stop-color="{th["top"]}"/><stop offset="1" stop-color="{th["bottom"]}"/></linearGradient>'
        f'<radialGradient id="{key}-glow" cx="{glow[0]}" cy="{glow[1]}" r="0.6">'
        f'<stop offset="0" stop-color="{th["glow"]}" stop-opacity="{th["glow_opacity"]}"/>'
        f'<stop offset="1" stop-color="{th["glow"]}" stop-opacity="0"/></radialGradient></defs>',
        f'<rect width="{w}" height="{h}" fill="url(#{key}-sky)"/>',
        *grid(theme, w, h, key),
        f'<rect width="{w}" height="{h}" fill="url(#{key}-glow)"/>',
    ]


def banner(theme):
    th = SCENE[theme]
    w, h = 1600, 640
    out = [
        f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {w} {h}" width="{w}" height="{h}" role="img" aria-label="Helix: {TAGLINE}">',
        f"<title>Helix: {TAGLINE}</title>",
        f'<defs><clipPath id="card"><rect width="{w}" height="{h}" rx="36"/></clipPath></defs>',
        '<g clip-path="url(#card)">',
    ]
    out += backdrop(theme, w, h, "bg", glow=(0.72, 0.5))
    x0, cy, length = 830, 330, 960
    art, anchors = big_helix(theme, length, 112, 2.2, lambda x, y: (x0 + y, cy + x), ((x0, 0), (x0 + length, 0)), "hx",
                             labels=(5, 11, 17))
    out += art
    for (ax, ay), label in zip(anchors, ("SMB", "WEBDAV", "NFS")):
        above = ay < cy
        ty = 74 if above else h - 62
        end = ty + 14 if above else ty - 26
        out += [
            f'<line x1="{num(ax)}" y1="{num(ay + (-9 if above else 9))}" x2="{num(ax)}" y2="{end}" stroke="{th["leader"]}" stroke-opacity="0.6" stroke-width="1.5" stroke-dasharray="3 5"/>',
            f'<text x="{num(ax)}" y="{ty}" text-anchor="middle" font-family="{MONO}" font-size="18" letter-spacing="4" fill="{th["leader"]}">{label}</text>',
        ]
    out.append("</g>")
    out.append('<g transform="translate(96 196) scale(3.4)">')
    out += mark_elements(theme)
    out.append("</g>")
    out += [
        f'<text x="226" y="282" font-family="{SANS}" font-size="84" font-weight="300" letter-spacing="26" fill="{th["word"]}">HELIX</text>',
        f'<text x="100" y="384" font-family="{SANS}" font-size="30" font-weight="500" fill="{th["text"]}">{TAGLINE}</text>',
        f'<text x="100" y="446" font-family="{MONO}" font-size="18" letter-spacing="4" fill="{th["label"]}">RECONNECT · WAKE-ON-LAN · DIAGNOSE</text>',
        f'<rect x="100" y="478" width="56" height="4" fill="{CRIMSON}"/>',
        "</svg>",
    ]
    return "\n".join(out) + "\n"


def sign_in_field():
    size = 1600
    out = [f'<svg xmlns="http://www.w3.org/2000/svg" width="{size}" height="{size}" viewBox="0 0 {size} {size}">']
    out += backdrop("dark", size, size, "bg", glow=(0.62, 0.4))
    out.append("</svg>")
    return "\n".join(out) + "\n"


def tall_helix(length=1500, amp=118, turns=2.6, pad=16):
    w = 2 * amp + 2 * pad
    out = [f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {w} {length}" width="{w}" height="{length}">']
    art, _ = big_helix("dark", length, amp, turns, lambda x, y: (w / 2 + x, y), ((0, 0), (0, length)), "hx")
    out += art
    out.append("</svg>")
    return "\n".join(out) + "\n"


def write(path, text):
    path.write_text(text, encoding="utf-8", newline="\n")


brand = REPO / "docs" / "brand"
brand.mkdir(parents=True, exist_ok=True)
for theme in SCENE:
    write(brand / f"banner-{theme}.svg", banner(theme))

app = REPO / "src" / "Helix.App" / "Resources"
write(app / "Images" / "brand_background.svg", sign_in_field())
write(app / "Images" / "brand_helix.svg", tall_helix())
write(app / "Images" / "helix_logo.svg", mark_svg("light"))
write(app / "Images" / "helix_logo_on_dark.svg", mark_svg("dark"))
write(app / "AppIcon" / "appicon.svg", mark_svg("dark"))
write(app / "Splash" / "splash.svg", mark_svg("dark"))

icons = REPO / "src" / "Helix.Infrastructure" / "Desktop" / "Icons"
write_ico("taskbar-dark", icons / "helix-dark-taskbar.ico")
write_ico("taskbar-light", icons / "helix-light-taskbar.ico")

site = REPO / "website" / "public"
write(site / "logo.svg", mark_svg("dark"))
write(site / "favicon.svg", mark_svg("dark", size=32, background=INK).replace(' width="32" height="32">', ">", 1))
write(site / "helix-hero.svg", tall_helix(length=1100, amp=110, turns=1.9))
mark_png("dark", 256).save(REPO / "docs" / "logo.png")
