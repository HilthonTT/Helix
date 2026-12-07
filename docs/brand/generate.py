import math
import random
import sys
from pathlib import Path

from PIL import Image, ImageDraw

REPO = Path(sys.argv[1]) if len(sys.argv) > 1 else Path(__file__).resolve().parents[2]

CRIMSON = "#F0193D"
INK = "#0C0A0B"
CREAM = "#F4EFEA"
MONO = "ui-monospace, SFMono-Regular, 'Cascadia Mono', Consolas, Menlo, monospace"
SANS = "Inter, 'Segoe UI', 'Helvetica Neue', Helvetica, Arial, sans-serif"

THEMES = {
    "dark": dict(
        frame=CREAM, panel=INK, word=CREAM, label="#A39A95", dot="#262022",
        strip=CREAM, strip_text=INK,
        strand=["#4A0B17", "#6E0E20", "#9E1028", "#C4142F", CRIMSON, "#FF4D67"],
        rung="#3E3537", drift=["#3E3537", "#5A0C1A", "#7A0F22", "#2C2527"],
        ramp=["#5A0C1A", "#7A0F22", "#9E1028", "#C4142F", CRIMSON],
    ),
    "light": dict(
        frame=INK, panel="#F7F3EF", word=INK, label="#6E6562", dot="#E2D9D2",
        strip=INK, strip_text=CREAM,
        strand=["#F6D0D6", "#EEA6B2", "#E46A80", "#E33553", CRIMSON, "#C4142F"],
        rung="#DCD2CB", drift=["#DCD2CB", "#F2BCC6", "#EAA0AD", "#E8E0DA"],
        ramp=["#F2BCC6", "#E88A9B", "#E4566F", "#E8304F", CRIMSON],
    ),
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


def dots(x, y, w, h, step, color, r=1.6, key="dots"):
    return [
        f'<defs><pattern id="{key}" x="{x}" y="{y}" width="{step}" height="{step}" patternUnits="userSpaceOnUse">'
        f'<circle cx="{step / 2}" cy="{step / 2}" r="{r}" fill="{color}"/></pattern></defs>',
        f'<rect x="{x}" y="{y}" width="{w}" height="{h}" fill="url(#{key})"/>',
    ]


BANNER = {
    "dark": dict(line="#26262A", panel="#0B0B0D", word="#F5F5F7", text="#C9C9CF", label="#85858C", dot="#1D1D21",
                 mark={"front": CRIMSON, "back": "#8A1024"}),
    "light": dict(line="#DCDCE0", panel="#FFFFFF", word="#0B0B0D", text="#3B3B40", label="#6E6E75", dot="#EBEBEF",
                  mark={"front": CRIMSON, "back": "#F08DA0"}),
}


def banner(theme):
    th = BANNER[theme]
    out = [
        '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 1500 500" width="1500" height="500" role="img" aria-label="Helix: your NAS drives, connected and kept that way">',
        "<title>Helix: your NAS drives, connected and kept that way</title>",
        f'<rect width="1500" height="500" fill="{th["line"]}"/>',
        f'<rect x="4" y="4" width="488" height="492" fill="{th["panel"]}"/>',
        f'<rect x="496" y="4" width="1000" height="92" fill="{th["panel"]}"/>',
        f'<rect x="496" y="100" width="1000" height="296" fill="{th["panel"]}"/>',
        f'<rect x="496" y="400" width="1000" height="96" fill="{th["panel"]}"/>',
    ]
    out += dots(4, 4, 488, 492, 24, th["dot"], 1.6, key="dots-left")
    out += dots(496, 100, 1000, 296, 24, th["dot"], 1.6, key="dots-main")
    cell, gap = 30, 4
    x0, y0 = 4 + (488 - cell * MARK_GRID) / 2, 4 + (492 - cell * MARK_GRID) / 2
    for (c, r), kind in sorted(mark_cells().items(), key=lambda k: (k[0][1], k[0][0])):
        out.append(
            f'<rect x="{x0 + c * cell + gap / 2:g}" y="{y0 + r * cell + gap / 2:g}" '
            f'width="{cell - gap}" height="{cell - gap}" fill="{th["mark"][kind]}"/>'
        )
    out += [
        f'<rect x="496" y="4" width="112" height="92" fill="{CRIMSON}"/>',
        f'<text x="552" y="60" text-anchor="middle" font-family="{MONO}" font-size="26" font-weight="700" letter-spacing="2" fill="#FFFFFF">NAS</text>',
        f'<text x="640" y="59" font-family="{MONO}" font-size="24" letter-spacing="2" fill="{th["label"]}">SMB · WEBDAV · NFS</text>',
        f'<text x="1464" y="59" text-anchor="end" font-family="{MONO}" font-size="24" letter-spacing="2" fill="{th["label"]}">WINDOWS · MACOS</text>',
        f'<text x="536" y="262" font-family="{SANS}" font-size="168" font-weight="800" letter-spacing="-3" textLength="400" lengthAdjust="spacingAndGlyphs" fill="{th["word"]}">helix</text>',
        f'<rect x="950" y="222" width="40" height="40" fill="{CRIMSON}"/>',
        f'<text x="540" y="342" font-family="{SANS}" font-size="36" font-weight="500" fill="{th["text"]}">Your NAS drives, connected and kept that way.</text>',
        f'<text x="540" y="458" font-family="{MONO}" font-size="24" letter-spacing="2" fill="{th["label"]}">RECONNECT · WAKE-ON-LAN · DIAGNOSE</text>',
        f'<rect x="1408" y="424" width="48" height="48" fill="{CRIMSON}"/>',
        "</svg>",
    ]
    return "\n".join(out) + "\n"


MARK_GRID = 12
MARK_COLORS = {
    "dark": {"front": CRIMSON, "back": "#A3122D", "rung": "#4A3F41"},
    "light": {"front": CRIMSON, "back": "#F4A0AF", "rung": "#D9CFC9"},
    "taskbar-dark": {"front": "#FF4D67", "back": "#B0122E", "rung": "#7A6C6F"},
    "taskbar-light": {"front": "#D21A3A", "back": "#EE8496", "rung": "#B5A9A2"},
}


def mark_cells(n=MARK_GRID, amp=2.9, thick=0.85, rungs=()):
    cells = {}
    mid = (n - 1) / 2
    for r in range(n):
        t = (r + 0.5) / n * 2 * math.pi + math.pi / 2
        strands = ((mid + amp * math.sin(t), math.cos(t)), (mid - amp * math.sin(t), -math.cos(t)))
        for c in range(n):
            depths = [d for x, d in strands if abs(c - x) <= thick]
            if depths:
                cells[(c, r)] = "front" if max(depths) >= 0 else "back"
        if r in rungs:
            for c in range(n):
                if abs(c - mid) <= 0.5:
                    cells.setdefault((c, r), "rung")
    return cells


def mark_svg(variant, size=128, background=None, gap=0.0):
    colors = MARK_COLORS[variant]
    cell, origin = 2.5, 1.0
    out = [f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 32 32" width="{size}" height="{size}">']
    if background:
        out.append(f'<rect width="32" height="32" fill="{background}"/>')
    for (c, r), kind in sorted(mark_cells().items(), key=lambda k: (k[0][1], k[0][0])):
        x = origin + c * cell + gap / 2
        y = origin + r * cell + gap / 2
        out.append(f'<rect x="{x:g}" y="{y:g}" width="{cell - gap:g}" height="{cell - gap:g}" fill="{colors[kind]}"/>')
    out.append("</svg>")
    return "\n".join(out) + "\n"


def mark_png(variant, px):
    colors = MARK_COLORS[variant]
    cell = max(1, px // (MARK_GRID + 1)) if px >= 32 else px // MARK_GRID
    origin = (px - cell * MARK_GRID) // 2
    gap = 0 if cell < 5 else max(1, round(cell * 0.12))
    im = Image.new("RGBA", (px, px), (0, 0, 0, 0))
    draw = ImageDraw.Draw(im)
    for (c, r), kind in mark_cells().items():
        x = origin + c * cell
        y = origin + r * cell
        draw.rectangle([x, y, x + cell - gap - 1, y + cell - gap - 1], fill=colors[kind])
    return im


def write_ico(variant, path):
    sizes = [16, 20, 24, 32, 40, 48, 64, 96, 128, 256]
    images = [mark_png(variant, s) for s in sizes]
    images[-1].save(path, format="ICO", sizes=[(s, s) for s in sizes], append_images=images[:-1])


def sign_in_field():
    out = ['<svg xmlns="http://www.w3.org/2000/svg" width="1600" height="1600" viewBox="0 0 1600 1600">',
           f'<rect width="1600" height="1600" fill="{INK}"/>']
    out += dots(0, 0, 1600, 1600, 24, THEMES["dark"]["dot"], 1.7)
    out.append("</svg>")
    return "\n".join(out) + "\n"


def sign_in_helix():
    rows = 42
    cells, drift = helix_cells(rows=rows, amp=6.5, turns=1.6, seed=11)
    pitch = 22
    xs = [c for c, *_ in cells] + [c for c, *_ in drift]
    x0 = -min(xs) * pitch + 4
    w = (max(xs) - min(xs) + 1) * pitch + 8
    h = rows * pitch + 8
    out = [f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {w} {h}" width="{w}" height="{h}">']
    out += helix_svg("dark", x0, 4, pitch, cells, drift)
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
for theme in THEMES:
    write(brand / f"banner-{theme}.svg", banner(theme))

app = REPO / "src" / "Helix.App" / "Resources"
write(app / "Images" / "brand_background.svg", sign_in_field())
write(app / "Images" / "brand_helix.svg", sign_in_helix())
write(app / "Images" / "helix_logo.svg", mark_svg("light"))
write(app / "Images" / "helix_logo_on_dark.svg", mark_svg("dark"))
write(app / "AppIcon" / "appicon.svg", mark_svg("dark", gap=0.35))
write(app / "Splash" / "splash.svg", mark_svg("dark", gap=0.35))

icons = REPO / "src" / "Helix.Infrastructure" / "Desktop" / "Icons"
write_ico("taskbar-dark", icons / "helix-dark-taskbar.ico")
write_ico("taskbar-light", icons / "helix-light-taskbar.ico")

site = REPO / "website" / "public"
write(site / "logo.svg", mark_svg("dark"))
write(site / "favicon.svg", mark_svg("dark", size=32, background=INK).replace(' width="32" height="32">', ">", 1))
write(site / "helix-pixel.svg", site_helix())
mark_png("dark", 256).save(REPO / "docs" / "logo.png")
