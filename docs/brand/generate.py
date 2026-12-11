import math
import random
import sys
from pathlib import Path

from PIL import Image, ImageDraw

REPO = Path(sys.argv[1]) if len(sys.argv) > 1 else Path(__file__).resolve().parents[2]

CRIMSON = "#F0193D"
CRIMSON_SOFT = "#FF4D67"
CRIMSON_BACK = "#A3122D"
CRIMSON_DEEP = "#9E1028"
INK = "#0C0A0B"
WHITE = "#FFFFFF"
SANS = "Inter, 'Segoe UI', 'Helvetica Neue', Helvetica, Arial, sans-serif"
TAGLINE = "Your NAS drives, connected and kept that way."

THEMES = {
    "dark": dict(
        strand=["#4A0B17", "#6E0E20", "#9E1028", "#C4142F", CRIMSON, "#FF4D67"],
        rung="#3E3537", drift=["#3E3537", "#5A0C1A", "#7A0F22", "#2C2527"],
    ),
}

BACKDROP = {
    "dark": dict(stops=[(0, INK), (0.5, "#1C0A0F"), (1, "#64101F")], icon=WHITE, icon_opacity=0.075,
                 shadow="#000000", shadow_opacity=0.5, pill_text=CRIMSON_DEEP),
    "light": dict(stops=[(0, "#FFF8F9"), (0.55, "#FCE3E8"), (1, "#F4AEBC")], icon=CRIMSON_DEEP, icon_opacity=0.1,
                  shadow="#6E0E20", shadow_opacity=0.28, pill_text=CRIMSON_DEEP),
}

MARK_COLORS = {
    "dark": dict(front=CRIMSON, back=CRIMSON_BACK, shadow="#000000", shadow_opacity=0.5),
    "light": dict(front=CRIMSON, back=CRIMSON_BACK, shadow="#3B0A14", shadow_opacity=0.24),
    "taskbar-dark": dict(front=CRIMSON_SOFT, back="#B0122E", shadow="#000000", shadow_opacity=0.5),
    "taskbar-light": dict(front="#D21A3A", back="#8A1024", shadow="#3B0A14", shadow_opacity=0.24),
}


def helix_cells(rows=26, amp=5.6, turns=1.0, seed=7, thick=1.45):
    cells = []
    for r in range(rows):
        t = (r + 0.5) / rows * 2 * math.pi * turns + math.pi / 2
        strands = [(amp * math.sin(t), math.cos(t)), (-amp * math.sin(t), -math.cos(t))]
        row = {}
        reach = math.ceil(amp + thick)
        for c in range(-reach, reach + 1):
            best = None
            for x, depth in strands:
                d = abs(c - x)
                if d <= thick and (best is None or depth > best[1]):
                    edge = 0.25 if c < x else 0.0
                    best = ("strand", depth - edge * (1 - abs(depth)))
            if best:
                row[c] = best
        lo, hi = sorted(s[0] for s in strands)
        if r % 3 == 1 and hi - lo > amp * 0.9:
            for c in range(math.ceil(lo + thick + 0.15), math.floor(hi - thick - 0.15) + 1):
                row.setdefault(c, ("rung", 0))
        for c, v in row.items():
            cells.append((c, r, *v))
    rnd = random.Random(seed)
    drift = []
    for r in range(rows):
        left = min((c for c, rr, *_ in cells if rr == r), default=0)
        for _ in range(rnd.choice([0, 1, 1, 2, 2, 3])):
            off = rnd.choice([2, 2, 3, 3, 4, 5, 6])
            drift.append((left - off, r, rnd.uniform(0.55, 0.95), rnd.randrange(4)))
    return cells, drift


def helix_svg(theme, x0, y0, pitch, cells, drift):
    th = THEMES[theme]
    size = pitch - 3
    out = []
    for c, r, d, idx in drift:
        s = size * d
        cx = x0 + c * pitch + (size - s) / 2
        cy = y0 + r * pitch + (size - s) / 2
        out.append(f'<rect x="{cx:.1f}" y="{cy:.1f}" width="{s:.1f}" height="{s:.1f}" rx="1.5" fill="{th["drift"][idx]}"/>')
    for c, r, kind, depth in sorted(cells, key=lambda k: k[3]):
        if kind == "rung":
            fill = th["rung"]
        else:
            shades = th["strand"]
            i = min(len(shades) - 1, max(0, int((depth + 1) / 2 * len(shades))))
            fill = shades[i]
        out.append(f'<rect x="{x0 + c * pitch:.1f}" y="{y0 + r * pitch:.1f}" width="{size}" height="{size}" rx="1.5" fill="{fill}"/>')
    return out


def num(v):
    s = f"{v:.2f}".rstrip("0").rstrip(".")
    return "0" if s in ("", "-0") else s


def lin(a, b, n):
    return [a + (b - a) * i / n for i in range(n + 1)]


def rotate(points, degrees, ox, oy, dx=0.0, dy=0.0):
    a = math.radians(degrees)
    ca, sa = math.cos(a), math.sin(a)
    return [(ox + (x - ox) * ca - (y - oy) * sa + dx, oy + (x - ox) * sa + (y - oy) * ca + dy) for x, y in points]


def part(points, lo, hi):
    n = len(points) - 1
    return points[round(lo * n):round(hi * n) + 1]


def path_d(points):
    return "M" + " L".join(f"{num(x)} {num(y)}" for x, y in points)


def strokes(lines, dots, width, color, dx=0.0, dy=0.0):
    out = []
    for pts in lines:
        out.append(
            f'<path d="{path_d([(x + dx, y + dy) for x, y in pts])}" fill="none" stroke="{color}" '
            f'stroke-width="{num(width)}" stroke-linecap="round" stroke-linejoin="round"/>'
        )
    for x, y in dots:
        out.append(f'<circle cx="{num(x + dx)}" cy="{num(y + dy)}" r="{num(width / 2)}" fill="{color}"/>')
    return out


def star_points(cx, cy, radius, tilt):
    pts = []
    for i in range(10):
        r = radius if i % 2 == 0 else radius * 0.5
        a = math.radians(tilt - 90 + i * 36)
        pts.append((cx + r * math.cos(a), cy + r * math.sin(a)))
    return pts


def star(cx, cy, radius, tilt, fill, outline=0.0, dx=0.0, dy=0.0):
    pts = " ".join(f"{num(x + dx)},{num(y + dy)}" for x, y in star_points(cx, cy, radius, tilt))
    edge = f' stroke="{fill}" stroke-width="{num(outline)}" stroke-linejoin="round"' if outline else ' stroke-linejoin="round"'
    return f'<polygon points="{pts}" fill="{fill}"{edge}/>'


def mark_geometry(cx, top, height, amp, width, tilt=0.0, steps=40):
    oy = top + height / 2
    fronts, backs = [], []
    for side in (1, -1):
        for a, b in ((0, math.pi), (math.pi, 2 * math.pi)):
            pts = [(cx + side * amp * math.cos(t), top + height * t / (2 * math.pi)) for t in lin(a, b, steps)]
            pts = rotate(pts, tilt, cx, oy)
            (fronts if side * math.sin((a + b) / 2) > 0 else backs).append(pts)
    gloss = [[(x - 0.2 * width, y - 0.2 * width) for x, y in part(p, 0.14, 0.34)] for p in fronts]
    return dict(fronts=fronts, backs=backs, cross=[part(p, 0.24, 0.76) for p in fronts], gloss=gloss, width=width)


def mark_layers(g, outline, colors, shadow=(0.0, 0.0)):
    everything = g["backs"] + g["fronts"]
    w = g["width"]
    below = []
    if shadow != (0.0, 0.0):
        below.append(f'<g opacity="{colors["shadow_opacity"]}">')
        below += strokes(everything, [], w + 2 * outline, colors["shadow"], *shadow)
        below.append("</g>")
    edge = strokes(everything, [], w + 2 * outline, WHITE)
    body = strokes(g["backs"], [], w, colors["back"])
    body += strokes(g["cross"], [], w + 1.2 * outline, WHITE)
    body += strokes(g["fronts"], [], w, colors["front"])
    body += strokes(g["gloss"], [], w * 0.22, WHITE)
    return below, edge, body


def mark_svg(variant, size=128, background=None):
    colors = MARK_COLORS[variant]
    g = mark_geometry(16, 5.2, 21.6, 6.3, 4.4)
    below, edge, body = mark_layers(g, 1.5, colors, shadow=(0.5, 0.9))
    out = [f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 32 32" width="{size}" height="{size}">']
    if background:
        out.append(f'<rect width="32" height="32" rx="7" fill="{background}"/>')
    out += below + edge + body
    out.append("</svg>")
    return "\n".join(out) + "\n"


def hex_rgb(color):
    color = color.lstrip("#")
    return tuple(int(color[i:i + 2], 16) for i in (0, 2, 4))


def pil_strokes(draw, lines, width, color, scale, dx=0.0, dy=0.0):
    w = max(1, round(width * scale))
    for pts in lines:
        p = [((x + dx) * scale, (y + dy) * scale) for x, y in pts]
        draw.line(p, fill=color, width=w, joint="curve")
        for x, y in (p[0], p[-1]):
            draw.ellipse([x - w / 2, y - w / 2, x + w / 2, y + w / 2], fill=color)


def mark_png(variant, px):
    colors = MARK_COLORS[variant]
    g = mark_geometry(16, 5.2, 21.6, 6.3, 4.4)
    everything = g["backs"] + g["fronts"]
    k = 8
    scale = px * k / 32
    canvas = Image.new("RGBA", (px * k, px * k), (0, 0, 0, 0))
    detailed = px >= 32
    if detailed:
        shade = Image.new("RGBA", canvas.size, (0, 0, 0, 0))
        pil_strokes(ImageDraw.Draw(shade), everything, 7.4, hex_rgb(colors["shadow"]) + (255,), scale, 0.5, 0.9)
        alpha = shade.getchannel("A").point(lambda a: round(a * colors["shadow_opacity"]))
        shade.putalpha(alpha)
        canvas = Image.alpha_composite(canvas, shade)
    draw = ImageDraw.Draw(canvas)
    pil_strokes(draw, everything, 7.4, WHITE, scale)
    pil_strokes(draw, g["backs"], 4.4, colors["back"], scale)
    pil_strokes(draw, g["cross"], 6.2, WHITE, scale)
    pil_strokes(draw, g["fronts"], 4.4, colors["front"], scale)
    if detailed:
        pil_strokes(draw, g["gloss"], 4.4 * 0.22, WHITE, scale)
    return canvas.resize((px, px), Image.LANCZOS)


def write_ico(variant, path):
    sizes = [16, 20, 24, 32, 40, 48, 64, 96, 128, 256]
    images = [mark_png(variant, s) for s in sizes]
    images[-1].save(path, format="ICO", sizes=[(s, s) for s in sizes], append_images=images[:-1])


STROKE = 26
ASCENDER = 122
X_HEIGHT = 76


def word_geometry():
    arch = [(27 + 27 * math.cos(a), -49 + 27 * math.sin(a)) for a in lin(math.pi, 2 * math.pi, 24)] + [(54, 0)]
    bowl = [(38 + 38 * math.cos(a), -38 + 38 * math.sin(a)) for a in lin(0, -5.45, 48)]
    shine = [(38 + 38 * math.cos(a), -38 + 38 * math.sin(a)) for a in lin(-2.75, -2.05, 8)]
    stem_shine = [(5.5, -ASCENDER + 4), (5.5, -ASCENDER + 20)]
    letters = [
        (0, 54, [[(0, -ASCENDER), (0, 0)], arch], [], [stem_shine], [(5.5, -ASCENDER + 30)]),
        (98, 76, [[(0, -38), (76, -38)], bowl], [], [shine], [(10, -24)]),
        (218, 0, [[(0, -ASCENDER), (0, 0)]], [], [stem_shine], [(5.5, -ASCENDER + 30)]),
        (262, 0, [[(0, -X_HEIGHT), (0, 0)]], [(0, -112)], [[(5.5, -X_HEIGHT + 4), (5.5, -X_HEIGHT + 18)]], [(4, -116)]),
        (306, 58, [[(0, -X_HEIGHT), (58, 0)], [(58, -X_HEIGHT), (0, 0)]], [],
         [[(58 * t + 3.97, -76 + 76 * t - 3.03) for t in (0.05, 0.22)]], []),
    ]
    tilts = [-6, 4, -5, 7, -4]
    lifts = [2, -5, 3, -7, 1]
    lines, dots, shine_lines, shine_dots = [], [], [], []
    for (x0, w, ls, ds, gl, gd), tilt, lift in zip(letters, tilts, lifts):
        ox, oy = w / 2, -50

        def place(pts):
            return rotate([(x, y) for x, y in pts], tilt, ox, oy, x0, lift)

        lines += [place(p) for p in ls]
        dots += place(ds)
        shine_lines += [place(p) for p in gl]
        shine_dots += place(gd)
    return lines, dots, shine_lines, shine_dots


def lockup(theme, outline=15, shadow=(7, 11)):
    th = BACKDROP[theme]
    mark = mark_geometry(-78, -130, 146, 32, STROKE, tilt=-8)
    lines, dots, shine_lines, shine_dots = word_geometry()
    stars = [(150, -122, 15, -10), (378, -112, 12, 14), (-138, -146, 11, 4)]
    mark_colors = dict(front=CRIMSON, back=CRIMSON_BACK, shadow=th["shadow"], shadow_opacity=th["shadow_opacity"])
    below, edge, mark_body = mark_layers(mark, outline, mark_colors, shadow)
    wide = STROKE + 2 * outline
    out = [f'<g opacity="{th["shadow_opacity"]}">']
    out += strokes(lines, dots, wide, th["shadow"], *shadow)
    out += [star(x, y, r, t, th["shadow"], 2 * outline * 0.7, *shadow) for x, y, r, t in stars]
    out.append("</g>")
    out += below
    out += edge
    out += strokes(lines, dots, wide, WHITE)
    out += [star(x, y, r, t, WHITE, 2 * outline * 0.7) for x, y, r, t in stars]
    out += mark_body
    out += strokes(lines, dots, STROKE, CRIMSON_DEEP, 0, STROKE * 0.2)
    out += strokes(lines, dots, STROKE, CRIMSON)
    out += strokes(shine_lines, shine_dots, STROKE * 0.2, WHITE)
    out += [star(x, y, r, t, CRIMSON_SOFT) for x, y, r, t in stars]
    pts = [p for ls in (lines, mark["fronts"], mark["backs"]) for pl in ls for p in pl] + dots
    pad = STROKE / 2 + outline
    xs = [x for x, _ in pts] + [x - r - outline for x, _, r, _ in stars] + [x + r + outline for x, _, r, _ in stars]
    ys = [y for _, y in pts] + [y - r - outline for _, y, r, _ in stars]
    box = (min(xs) - pad, min(ys) - pad, max(xs) + pad + shadow[0], max(ys) + pad + shadow[1])
    return out, box


ICONS = {
    "server": ['<rect x="3" y="3" width="18" height="7.5" rx="2"/>', '<rect x="3" y="13.5" width="18" height="7.5" rx="2"/>',
               '<path d="M7 6.75h.01M7 17.25h.01M11 6.75h.01M11 17.25h.01"/>'],
    "folder": ['<path d="M3 7.5V18a2 2 0 0 0 2 2h14a2 2 0 0 0 2-2V9.5a2 2 0 0 0-2-2h-7l-2-2.5H5a2 2 0 0 0-2 2z"/>'],
    "cloud": ['<path d="M7 19h10.5a4.5 4.5 0 0 0 .2-9A6 6 0 0 0 6.3 11.2 4 4 0 0 0 7 19z"/>'],
    "wifi": ['<path d="M2.5 9a14 14 0 0 1 19 0"/>', '<path d="M5.5 12.5a9.5 9.5 0 0 1 13 0"/>',
             '<path d="M8.75 16a5 5 0 0 1 6.5 0"/>', '<path d="M12 19.5h.01"/>'],
    "plug": ['<path d="M9 2.5V7M15 2.5V7M6 7h12v3.5a6 6 0 0 1-12 0zM12 16.5v5"/>'],
    "network": ['<circle cx="12" cy="5" r="2.5"/>', '<circle cx="5" cy="19" r="2.5"/>', '<circle cx="19" cy="19" r="2.5"/>',
                '<path d="M12 7.5v4M12 11.5l-5.2 5.3M12 11.5l5.2 5.3"/>'],
    "drive": ['<rect x="2.5" y="6" width="19" height="12" rx="2.5"/>', '<path d="M2.5 12h19M6.5 15h.01M10 15h.01"/>'],
    "helix": ['<path d="M8 2.5c0 5 8 5 8 9.5s-8 4.5-8 9.5"/>', '<path d="M16 2.5c0 5-8 5-8 9.5s8 4.5 8 9.5"/>'],
}
ICON_ORDER = ["server", "folder", "wifi", "helix", "cloud", "plug", "drive", "network"]


def icon_field(theme, width, height, spacing, size, seed):
    th = BACKDROP[theme]
    rnd = random.Random(seed)
    k = size / 24
    out = [f'<g opacity="{th["icon_opacity"]}" fill="none" stroke="{th["icon"]}" stroke-width="{num(2.4 / k)}" '
           f'stroke-linecap="round" stroke-linejoin="round">']
    rows = int(height / spacing) + 2
    cols = int(width / spacing) + 2
    for r in range(rows):
        for c in range(cols):
            x = c * spacing + (spacing / 2 if r % 2 else 0) + rnd.uniform(-10, 10)
            y = r * spacing * 0.86 + rnd.uniform(-8, 8)
            name = ICON_ORDER[(r * 3 + c * 5 + rnd.randrange(2)) % len(ICON_ORDER)]
            angle = rnd.uniform(-22, 22)
            out.append(f'<g transform="translate({num(x)} {num(y)}) rotate({num(angle)}) scale({num(k)}) translate(-12 -12)">'
                       + "".join(ICONS[name]) + "</g>")
    out.append("</g>")
    return out


def gradient(theme, key):
    stops = "".join(f'<stop offset="{o}" stop-color="{c}"/>' for o, c in BACKDROP[theme]["stops"])
    return f'<linearGradient id="{key}" x1="0" y1="0" x2="0" y2="1">{stops}</linearGradient>'


def banner(theme):
    th = BACKDROP[theme]
    w, h = 1600, 640
    art, (x0, y0, x1, y1) = lockup(theme)
    scale = 860 / (x1 - x0)
    tx = w / 2 - (x0 + x1) / 2 * scale
    ty = 272 - (y0 + y1) / 2 * scale
    pill_w, pill_h, pill_y = 760, 72, 486
    out = [
        f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {w} {h}" width="{w}" height="{h}" role="img" aria-label="Helix: {TAGLINE}">',
        f"<title>Helix: {TAGLINE}</title>",
        f'<defs>{gradient(theme, "sky")}<clipPath id="card"><rect width="{w}" height="{h}" rx="44"/></clipPath></defs>',
        '<g clip-path="url(#card)">',
        f'<rect width="{w}" height="{h}" fill="url(#sky)"/>',
    ]
    out += icon_field(theme, w, h, 150, 60, seed=5)
    out.append("</g>")
    out.append(f'<g transform="translate({num(tx)} {num(ty)}) scale({num(scale)})">')
    out += art
    out.append("</g>")
    px = (w - pill_w) / 2
    out += [
        f'<g opacity="{th["shadow_opacity"]}"><rect x="{num(px + 5)}" y="{pill_y + 8}" width="{pill_w}" height="{pill_h}" rx="{pill_h // 2}" fill="{th["shadow"]}"/></g>',
        f'<rect x="{num(px)}" y="{pill_y}" width="{pill_w}" height="{pill_h}" rx="{pill_h // 2}" fill="{WHITE}"/>',
        f'<text x="{w / 2:g}" y="{pill_y + 46}" text-anchor="middle" font-family="{SANS}" font-size="30" font-weight="700" '
        f'textLength="{pill_w - 96}" lengthAdjust="spacingAndGlyphs" fill="{th["pill_text"]}">{TAGLINE}</text>',
        "</svg>",
    ]
    return "\n".join(out) + "\n"


def sign_in_field():
    size = 1600
    out = [f'<svg xmlns="http://www.w3.org/2000/svg" width="{size}" height="{size}" viewBox="0 0 {size} {size}">',
           f'<defs>{gradient("dark", "sky")}</defs>',
           f'<rect width="{size}" height="{size}" fill="url(#sky)"/>']
    out += icon_field("dark", size, size, 170, 64, seed=9)
    out.append("</svg>")
    return "\n".join(out) + "\n"


def sign_in_wordmark():
    art, (x0, y0, x1, y1) = lockup("dark")
    w, h = x1 - x0, y1 - y0
    out = [f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="{num(x0)} {num(y0)} {num(w)} {num(h)}" '
           f'width="{round(w)}" height="{round(h)}">']
    out += art
    out.append("</svg>")
    return "\n".join(out) + "\n"


def site_helix():
    cells, drift = helix_cells()
    pitch = 15
    xs = [c for c, *_ in cells] + [c for c, *_ in drift]
    x0 = -min(xs) * pitch + 4
    w = (max(xs) - min(xs) + 1) * pitch + 8
    h = 26 * pitch + 8
    out = [f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {w} {h}" width="{w}" height="{h}">']
    out += helix_svg("dark", x0, 4, pitch, cells, drift)
    out.append("</svg>")
    return "\n".join(out) + "\n"


def write(path, text):
    path.write_text(text, encoding="utf-8", newline="\n")


brand = REPO / "docs" / "brand"
brand.mkdir(parents=True, exist_ok=True)
for theme in BACKDROP:
    write(brand / f"banner-{theme}.svg", banner(theme))

app = REPO / "src" / "Helix.App" / "Resources"
write(app / "Images" / "brand_background.svg", sign_in_field())
write(app / "Images" / "brand_wordmark.svg", sign_in_wordmark())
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
write(site / "helix-pixel.svg", site_helix())
mark_png("dark", 256).save(REPO / "docs" / "logo.png")
