"""Draw the extension's icons (Assets/*.png) and the 300x300 Store logo (docs/store-logo.png).

An orange tile with a white magnifier holding a "›" chevron: search, then jump.
Needs Pillow. Run from extensions/cmdpal: python tools/make_icons.py
"""

import os

from PIL import Image, ImageDraw

ORANGE = (252, 109, 38, 255)
WHITE = (255, 255, 255, 255)
HERE = os.path.dirname(os.path.abspath(__file__))
ASSETS = os.path.join(HERE, "..", "QuickOpenForGitLab", "Assets")
S = 1024  # drawing size, scaled down with LANCZOS


def glyph(draw, box, color):
    """Magnifier with a chevron inside, in box (x0, y0, size)."""
    x0, y0, size = box
    u = size / 100
    lens = (x0 + 14 * u, y0 + 10 * u, x0 + 70 * u, y0 + 66 * u)
    draw.ellipse(lens, outline=color, width=int(9 * u))
    draw.line((x0 + 62 * u, y0 + 58 * u, x0 + 88 * u, y0 + 84 * u), fill=color, width=int(13 * u))
    draw.ellipse((x0 + 81.5 * u, y0 + 77.5 * u, x0 + 94.5 * u, y0 + 90.5 * u), fill=color)  # round cap
    draw.line([(x0 + 35 * u, y0 + 25 * u), (x0 + 52 * u, y0 + 38 * u), (x0 + 35 * u, y0 + 51 * u)],
              fill=color, width=int(9 * u), joint="curve")


def tile(size, plate=True, margin=0.16):
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    if plate:
        d.rounded_rectangle((0, 0, S - 1, S - 1), radius=int(S * 0.22), fill=ORANGE)
    m = int(S * margin)
    glyph(d, (m, m, S - 2 * m), WHITE if plate else ORANGE)
    return img.resize((size, size), Image.LANCZOS)


def wide(w, h, icon):
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    t = tile(icon)
    img.paste(t, ((w - icon) // 2, (h - icon) // 2), t)
    return img


def main():
    out = {
        "Square44x44Logo.scale-200.png": tile(88),
        "Square44x44Logo.targetsize-24_altform-unplated.png": tile(24, plate=False, margin=0.02),
        "Square150x150Logo.scale-200.png": tile(300),
        "StoreLogo.png": tile(50),
        "LockScreenLogo.scale-200.png": tile(48),
        "Wide310x150Logo.scale-200.png": wide(620, 300, 240),
        "SplashScreen.scale-200.png": wide(1240, 600, 400),
    }
    for name, img in out.items():
        img.save(os.path.join(ASSETS, name))
    docs = os.path.join(HERE, "..", "docs")
    os.makedirs(docs, exist_ok=True)
    tile(300).save(os.path.join(docs, "store-logo.png"))
    print(f"{len(out)} assets and docs/store-logo.png written")


if __name__ == "__main__":
    main()
