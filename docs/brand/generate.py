import math
import sys
from pathlib import Path

from PIL import Image, ImageDraw

REPO = Path(sys.argv[1]) if len(sys.argv) > 1 else Path(__file__).resolve().parents[2]

STEM = "#FFFFFF"
SANS = "'Open Sans', 'Segoe UI', 'Helvetica Neue', Helvetica, Arial, sans-serif"
TAGLINE = "Your NAS drives, connected and kept that way."

SCENE = {
    "dark": dict(top="#121822", bottom="#0C1016", glow="#2F6BE8", glow_opacity=0.22, near="#5B8FF5", far="#33507F",
                 rung="#2A3D5E", word="#FFFFFF", text="#C3CCD9", label="#8B97A8", card="#171E28", edge="#2A3442",
                 track="#28323F", tile="#1F2B3D", letter="#8FB4FF", ok="#4CC38A", ok_wash="#17352A", idle="#8B97A8",
                 idle_wash="#232B36"),
    "light": dict(top="#FFFFFF", bottom="#EDF2FA", glow="#2F6BE8", glow_opacity=0.10, near="#6E9BF2", far="#C3D3F0",
                  rung="#D6E1F5", word="#131A24", text="#3F4A5A", label="#66717F", card="#FFFFFF", edge="#D9E0EA",
                  track="#E6EBF2", tile="#E8EFFD", letter="#1F52C9", ok="#12805C", ok_wash="#E0F2EA", idle="#66717F",
                  idle_wash="#EDF0F4"),
}

ACCENTS = {
    "midnight": dict(tile=("#1B9DBE", "#0B5E75"), stem_far="#BDEBF7", top="#101A2C", bottom="#0A1020",
                     glow="#1591B3", near="#3DB4D3", far="#1F5A72", rung="#1B4256"),
    "amethyst": dict(tile=("#9166F5", "#5F35C4"), stem_far="#DDD0FF", top="#1B1628", bottom="#100D18",
                     glow="#7A4EE0", near="#A385F5", far="#4E3D85", rung="#3A2E60"),
    "sand": dict(tile=("#C8693D", "#8A3B1A"), stem_far="#FFDCC8", top="#241A13", bottom="#15100C",
                 glow="#C2673A", near="#E0935F", far="#75452C", rung="#533322"),
    "glacier": dict(tile=("#1B9DBE", "#0B5E75"), stem_far="#BDEBF7", top="#12232B", bottom="#0B161C",
                    glow="#1591B3", near="#3DB4D3", far="#1F5A72", rung="#1B4256"),
    "crimson": dict(tile=("#EA3A5A", "#A8112E"), stem_far="#FFC9D1", top="#1A1113", bottom="#0A0A0B",
                    glow="#D3173A", near="#F2607A", far="#7A2536", rung="#571F2B"),
}
COBALT = dict(tile=("#3B7BF6", "#1D4ED0"), stem_far="#BBD2FF")
BANNERS = tuple(SCENE)
for accent, colors in ACCENTS.items():
    SCENE[accent] = {"glow_opacity": 0.22, **colors}


def num(v):
    s = f"{v:.2f}".rstrip("0").rstrip(".")
    return "0" if s in ("", "-0") else s


def lin(a, b, n):
    return [a + (b - a) * i / n for i in range(n + 1)]


def rgb(color):
    return tuple(int(color[i:i + 2], 16) for i in (1, 3, 5))


GLYPH = {
    "stem": 3.2,
    "bar": 2.8,
    "near": ((8.5, 7), (15.3, 16), (8.5, 25)),
    "far": ((23.5, 7), (16.7, 16), (23.5, 25)),
    "cross": ((12.4, 16), (19.6, 16)),
}


def curve_d(points):
    (x0, y0), (cx, cy), (x1, y1) = points
    return f"M{num(x0)} {num(y0)} Q{num(cx)} {num(cy)} {num(x1)} {num(y1)}"


def glyph_elements(brand=COBALT):
    (ax, ay), (bx, by) = GLYPH["cross"]
    stroke = 'fill="none" stroke-linecap="round"'
    return [
        f'<path d="{curve_d(GLYPH["far"])}" {stroke} stroke="{brand["stem_far"]}" stroke-width="{GLYPH["stem"]}"/>',
        f'<path d="M{num(ax)} {num(ay)} L{num(bx)} {num(by)}" {stroke} stroke="{STEM}" stroke-width="{GLYPH["bar"]}"/>',
        f'<path d="{curve_d(GLYPH["near"])}" {stroke} stroke="{STEM}" stroke-width="{GLYPH["stem"]}"/>',
    ]


def tile_gradient(key, brand=COBALT):
    top, bottom = brand["tile"]
    return (f'<defs><linearGradient id="{key}" x1="0" y1="0" x2="1" y2="1">'
            f'<stop offset="0" stop-color="{top}"/><stop offset="1" stop-color="{bottom}"/></linearGradient></defs>')


def mark_elements(key="tile", brand=COBALT):
    return [tile_gradient(key, brand), f'<rect width="32" height="32" rx="7.5" fill="url(#{key})"/>', *glyph_elements(brand)]


def mark_svg(size=128, brand=COBALT):
    out = [f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 32 32" width="{size}" height="{size}">', *mark_elements(brand=brand), "</svg>"]
    return "\n".join(out) + "\n"


def mark_png(px, brand=COBALT):
    k = 8
    side = px * k
    s = side / 32
    top, bottom = (rgb(color) for color in brand["tile"])
    ramp = Image.linear_gradient("L").resize((side, side))
    ramp = Image.blend(ramp, ramp.transpose(Image.Transpose.ROTATE_90).transpose(Image.Transpose.FLIP_LEFT_RIGHT), 0.5)
    fill = Image.composite(Image.new("RGB", (side, side), bottom), Image.new("RGB", (side, side), top), ramp)
    mask = Image.new("L", (side, side), 0)
    ImageDraw.Draw(mask).rounded_rectangle([0, 0, side - 1, side - 1], 7.5 * s, fill=255)
    im = Image.new("RGBA", (side, side), (0, 0, 0, 0))
    im.paste(fill, (0, 0), mask)
    draw = ImageDraw.Draw(im)
    heavier = 1.12 if px < 24 else 1

    def dots(points, width, color):
        r = width * heavier * s / 2
        for x, y in points:
            draw.ellipse([x * s - r, y * s - r, x * s + r, y * s + r], fill=color)

    def curve(points):
        (x0, y0), (cx, cy), (x1, y1) = points
        return [((1 - t) ** 2 * x0 + 2 * t * (1 - t) * cx + t * t * x1,
                 (1 - t) ** 2 * y0 + 2 * t * (1 - t) * cy + t * t * y1) for t in lin(0, 1, side)]

    (ax, ay), (bx, by) = GLYPH["cross"]
    dots(curve(GLYPH["far"]), GLYPH["stem"], brand["stem_far"])
    dots([(ax + (bx - ax) * t, ay + (by - ay) * t) for t in lin(0, 1, side)], GLYPH["bar"], STEM)
    dots(curve(GLYPH["near"]), GLYPH["stem"], STEM)
    return im.resize((px, px), Image.LANCZOS)


def write_ico(path, brand=COBALT):
    sizes = [16, 20, 24, 32, 40, 48, 64, 96, 128, 256]
    images = [mark_png(s, brand) for s in sizes]
    images[-1].save(path, format="ICO", sizes=[(s, s) for s in sizes], append_images=images[:-1])


def fade(key, color, x1, y1, x2, y2, edge=0.22):
    return (f'<linearGradient id="{key}" gradientUnits="userSpaceOnUse" x1="{num(x1)}" y1="{num(y1)}" x2="{num(x2)}" y2="{num(y2)}">'
            f'<stop offset="0" stop-color="{color}" stop-opacity="0"/>'
            f'<stop offset="{edge}" stop-color="{color}" stop-opacity="1"/>'
            f'<stop offset="{1 - edge}" stop-color="{color}" stop-opacity="1"/>'
            f'<stop offset="1" stop-color="{color}" stop-opacity="0"/></linearGradient>')


def line(points, width, color):
    d = "M" + " L".join(f"{num(x)} {num(y)}" for x, y in points)
    return f'<path d="{d}" fill="none" stroke="{color}" stroke-width="{num(width)}" stroke-linecap="round" stroke-linejoin="round"/>'


def big_helix(theme, length, amp, turns, place, span, key, width=7):
    th = SCENE[theme]
    (ax, ay), (bx, by) = span
    total = 2 * math.pi * turns
    out = ["<defs>" + "".join(fade(f"{key}-{name}", th[name], ax, ay, bx, by) for name in ("near", "far", "rung")) + "</defs>"]
    count = round(turns * 10)
    for i in range(1, count):
        t = total * i / count
        x = amp * math.cos(t)
        if abs(x) > amp * 0.3:
            out.append(line([place(-x, length * i / count), place(x, length * i / count)], width * 0.5, f"url(#{key}-rung)"))
    for name, side in (("far", -1), ("near", 1)):
        points = [place(side * amp * math.cos(t), length * t / total) for t in lin(0, total, round(turns * 72))]
        out.append(line(points, width, f"url(#{key}-{name})"))
    return out


def backdrop(theme, w, h, key, glow=(0.5, 0.45)):
    th = SCENE[theme]
    return [
        f'<defs><linearGradient id="{key}-sky" x1="0" y1="0" x2="0" y2="1">'
        f'<stop offset="0" stop-color="{th["top"]}"/><stop offset="1" stop-color="{th["bottom"]}"/></linearGradient>'
        f'<radialGradient id="{key}-glow" cx="{glow[0]}" cy="{glow[1]}" r="0.6">'
        f'<stop offset="0" stop-color="{th["glow"]}" stop-opacity="{th["glow_opacity"]}"/>'
        f'<stop offset="1" stop-color="{th["glow"]}" stop-opacity="0"/></radialGradient></defs>',
        f'<rect width="{w}" height="{h}" fill="url(#{key}-sky)"/>',
        f'<rect width="{w}" height="{h}" fill="url(#{key}-glow)"/>',
    ]


def drive_card(theme, x, y, letter, name, address, used, connected):
    th = SCENE[theme]
    w, h = 600, 116
    color, wash, status = (th["ok"], th["ok_wash"], "Connected") if connected else (th["idle"], th["idle_wash"], "Asleep")
    pill = 132 if connected else 106
    left = w - 28 - pill
    out = [
        f'<g transform="translate({x} {y})">',
        f'<rect width="{w}" height="{h}" rx="14" fill="{th["card"]}" stroke="{th["edge"]}" stroke-width="1.5"/>',
        f'<rect x="24" y="28" width="60" height="60" rx="12" fill="{th["tile"]}"/>',
        f'<text x="54" y="67" text-anchor="middle" font-family="{SANS}" font-size="26" font-weight="600" fill="{th["letter"]}">{letter}</text>',
        f'<text x="108" y="49" font-family="{SANS}" font-size="22" font-weight="600" fill="{th["word"]}">{name}</text>',
        f'<text x="108" y="75" font-family="{SANS}" font-size="16" fill="{th["label"]}">{address}</text>',
        f'<rect x="{left}" y="24" width="{pill}" height="32" rx="16" fill="{wash}"/>',
        f'<circle cx="{left + 18}" cy="40" r="4.5" fill="{color}"/>',
        f'<text x="{left + 31}" y="45.5" font-family="{SANS}" font-size="15.5" font-weight="600" fill="{color}">{status}</text>',
        f'<rect x="108" y="88" width="{w - 136}" height="6" rx="3" fill="{th["track"]}"/>',
    ]
    if connected:
        out.append(f'<rect x="108" y="88" width="{num((w - 136) * used)}" height="6" rx="3" fill="#2F6BE8"/>')
    out.append("</g>")
    return out


def banner(theme):
    th = SCENE[theme]
    w, h = 1600, 640
    out = [
        f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {w} {h}" width="{w}" height="{h}" role="img" aria-label="Helix: {TAGLINE}">',
        f"<title>Helix: {TAGLINE}</title>",
        f'<defs><clipPath id="card"><rect width="{w}" height="{h}" rx="28"/></clipPath></defs>',
        '<g clip-path="url(#card)">',
    ]
    out += backdrop(theme, w, h, "bg", glow=(0.75, 0.5))
    x0, cy, length = 760, 320, 960
    out += ['<g opacity="0.55">']
    out += big_helix(theme, length, 210, 1.5, lambda x, y: (x0 + y, cy + x), ((x0, 0), (x0 + length, 0)), "hx", width=8)
    out += ["</g>"]
    out += drive_card(theme, 900, 116, "M", "Media Vault", "nas.local / media", 0.62, True)
    out += drive_card(theme, 900, 262, "P", "Photo Archive", "nas.local / photos", 0.38, True)
    out += drive_card(theme, 900, 408, "B", "Backups", "backup.local / nightly", 0, False)
    out += [
        "</g>",
        '<g transform="translate(96 170) scale(3)">', *mark_elements(), "</g>",
        f'<text x="220" y="247" font-family="{SANS}" font-size="84" font-weight="700" letter-spacing="-2" fill="{th["word"]}">Helix</text>',
        f'<text x="96" y="350" font-family="{SANS}" font-size="31" font-weight="600" fill="{th["word"]}">{TAGLINE}</text>',
        f'<text x="96" y="396" font-family="{SANS}" font-size="22" fill="{th["text"]}">Map, watch and reconnect network shares</text>',
        f'<text x="96" y="428" font-family="{SANS}" font-size="22" fill="{th["text"]}">on Windows and macOS.</text>',
        f'<text x="96" y="484" font-family="{SANS}" font-size="18" font-weight="600" fill="{th["label"]}">SMB  ·  WebDAV  ·  NFS</text>',
        f'<rect x="0.75" y="0.75" width="{w - 1.5}" height="{h - 1.5}" rx="28" fill="none" stroke="{th["edge"]}" stroke-width="1.5"/>',
        "</svg>",
    ]
    return "\n".join(out) + "\n"


def sign_in_field(theme="dark"):
    size = 1600
    out = [f'<svg xmlns="http://www.w3.org/2000/svg" width="{size}" height="{size}" viewBox="0 0 {size} {size}">']
    out += backdrop(theme, size, size, "bg", glow=(0.62, 0.4))
    out.append("</svg>")
    return "\n".join(out) + "\n"


def tall_helix(length=1500, amp=150, turns=1.9, pad=16, theme="dark"):
    w = 2 * amp + 2 * pad
    out = [f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {w} {length}" width="{w}" height="{length}">']
    out += big_helix(theme, length, amp, turns, lambda x, y: (w / 2 + x, y), ((0, 0), (0, length)), "hx")
    out.append("</svg>")
    return "\n".join(out) + "\n"


def write(path, text):
    path.write_text(text, encoding="utf-8", newline="\n")


brand = REPO / "docs" / "brand"
brand.mkdir(parents=True, exist_ok=True)
for theme in BANNERS:
    write(brand / f"banner-{theme}.svg", banner(theme))

app = REPO / "src" / "Helix.App" / "Resources"
write(app / "Images" / "brand_background.svg", sign_in_field())
write(app / "Images" / "brand_helix.svg", tall_helix())
write(app / "Images" / "helix_logo.svg", mark_svg())
for accent, colors in ACCENTS.items():
    write(app / "Images" / f"brand_background_{accent}.svg", sign_in_field(accent))
    write(app / "Images" / f"brand_helix_{accent}.svg", tall_helix(theme=accent))
    write(app / "Images" / f"helix_logo_{accent}.svg", mark_svg(brand=colors))
write(app / "AppIcon" / "appicon.svg", mark_svg())
write(app / "Splash" / "splash.svg", mark_svg())

icons = REPO / "src" / "Helix.Infrastructure" / "Desktop" / "Icons"
write_ico(icons / "helix-dark-taskbar.ico")
write_ico(icons / "helix-light-taskbar.ico")

site = REPO / "website" / "public"
write(site / "logo.svg", mark_svg())
write(site / "favicon.svg", mark_svg(size=32))
write(site / "helix-hero.svg", tall_helix(length=1100, amp=130, turns=1.5))
mark_png(256).save(REPO / "docs" / "logo.png")
