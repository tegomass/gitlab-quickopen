"""Render docs/demo.gif: a launcher search box using quickopen-for-gitlab's real ranking on sample projects.

Needs Pillow (pip install pillow). Run from the repository root: python docs/make_demo.py
"""

import os
import re
import sys

from PIL import Image, ImageDraw, ImageFont

sys.path.insert(0, os.path.join(os.path.dirname(__file__), ".."))
import app  # noqa: E402

SAMPLE = """
Payment_Gateway_Service_Infrastructure/Payment_Gateway_Service_Infrastructure 2026-12-14
payments/pgs-api 2026-12-10
payments/pgs-dashboard 2026-11-02
payments/PricingGridService 2026-10-20
payments/pgs-load-tests 2026-08-11
platform/gitlab-ci-templates 2026-12-12
platform/terraform-modules 2026-12-01
platform/observability/grafana-dashboards 2026-11-28
platform/k8s-cluster-config 2026-11-15
web/customer-portal 2026-12-13
web/design-system 2026-12-05
web/marketing-site 2026-09-30
mobile/ios-app 2026-12-11
mobile/android-app 2026-12-09
data/etl-pipelines 2026-11-21
data/warehouse-models 2026-10-02
imaging/graphics-management 2026-12-08
imaging/thumbnail-service 2026-07-14
tools/release-bot 2026-12-02
tools/dev-containers 2026-06-01
"""

PROJECTS = []
for line in SAMPLE.strip().splitlines():
    path, day = line.split()
    PROJECTS.append(app.Project(path, path.rsplit("/", 1)[-1], "", day + "T00:00:00Z"))

W, H = 900, 470
BG, PANEL, BORDER = (24, 26, 33), (36, 39, 48), (58, 62, 75)
TEXT, DIM, ACCENT, SELECT = (232, 234, 240), (140, 146, 160), (252, 109, 38), (54, 59, 74)
FONTS = "C:/Windows/Fonts/"
CHIP = "quickopen-for-gitlab"


def font(name, size):
    try:
        return ImageFont.truetype(FONTS + name, size)
    except OSError:
        return ImageFont.load_default(size)


F_INPUT, F_ITEM, F_ITEM_B = font("segoeui.ttf", 26), font("consola.ttf", 17), font("consolab.ttf", 17)
F_CHIP, F_HINT = font("segoeuib.ttf", 16), font("segoeui.ttf", 15)


def highlight(term_list, path):
    """Character positions of path to bold: query letters, preferring word starts."""
    starts = {0} | {m.end() for m in re.finditer(r"[/_\-.\s]", path)}
    starts |= {m.start() + 1 for m in re.finditer(r"[a-z0-9](?=[A-Z])", path)}
    low, marked = path.lower(), set()
    name_from = path.rfind("/") + 1
    for term in term_list:
        sub = low.find(term, name_from)
        if sub >= 0 and (sub in starts):
            marked.update(range(sub, sub + len(term)))
            continue
        for begin in (name_from, 0):  # in the name if possible, else across the whole path
            pos, found = begin, []
            for ch in term:
                nxt = [i for i in range(pos, len(low)) if low[i] == ch]
                if not nxt:
                    break
                at_start = [i for i in nxt if i in starts]
                found.append(at_start[0] if at_start else nxt[0])
                pos = found[-1] + 1
            if len(found) == len(term):
                marked.update(found)
                break
    return marked


def frame(query, selected=None, caret=True, footer=""):
    img = Image.new("RGB", (W, H), BG)
    d = ImageDraw.Draw(img)
    d.rounded_rectangle((30, 28, W - 30, H - 28), 14, fill=PANEL, outline=BORDER, width=2)
    # search box
    d.rounded_rectangle((52, 50, W - 52, 104), 10, fill=BG, outline=ACCENT, width=2)
    chip_w = d.textlength(CHIP, font=F_CHIP) + 28
    d.rounded_rectangle((64, 62, 64 + chip_w, 92), 8, fill=ACCENT)
    d.text((64 + chip_w / 2, 77), CHIP, font=F_CHIP, fill=(255, 255, 255), anchor="mm")
    qx = 64 + chip_w + 16
    d.text((qx, 77), query, font=F_INPUT, fill=TEXT, anchor="lm")
    if caret:
        x = qx + d.textlength(query, font=F_INPUT) + 2
        d.line((x, 63, x, 91), fill=TEXT, width=2)
    results = [p.path for _, p in app.search(PROJECTS, query, limit=8, usage={})] if query.strip() else []
    y = 122
    for i, path in enumerate(results):
        if i == selected:
            d.rounded_rectangle((52, y - 2, W - 52, y + 32), 8, fill=SELECT)
        x = 70
        marks = highlight(query.lower().split(), path)
        for j, ch in enumerate(path):
            bold = j in marks
            d.text((x, y + 15), ch, font=F_ITEM_B if bold else F_ITEM,
                   fill=ACCENT if bold else (TEXT if j >= path.rfind("/") + 1 else DIM), anchor="lm")
            x += d.textlength(ch, font=F_ITEM)
        y += 37
    if not results and query.strip():
        d.text((70, 137), "no match: Enter searches GitLab", font=F_HINT, fill=DIM, anchor="lm")
    d.text((W // 2, H - 48), footer or "type a few letters · fuzzy, acronyms, ranked by relevance",
           font=F_HINT, fill=DIM, anchor="mm")
    return img


def build():
    frames, durations = [], []

    def add(img, ms):
        frames.append(img)
        durations.append(ms)

    def type_query(text, hold, footer):
        for n in range(1, len(text) + 1):
            add(frame(text[:n], footer=footer), 110)
        add(frame(text, footer=footer, caret=False), 350)
        add(frame(text, footer=footer), hold)

    add(frame(""), 700)
    type_query("pgs", 1700, "acronyms: pgs → Payment Gateway Service…")
    add(frame("pgs", selected=0, footer="acronyms: pgs → Payment Gateway Service…"), 900)
    add(frame("pgs", selected=0, caret=False,
              footer="Enter opens gitlab.example.com/Payment_Gateway_Service_Infrastructure/…"), 1500)
    add(frame(""), 500)
    type_query("graph man", 1600, "word prefixes, in any group")
    add(frame(""), 500)
    type_query("tfmod", 1600, "letters in order: tfmod → terraform-modules")
    add(frame(""), 500)
    type_query("web", 1800, "ties go to the most recent activity")
    return frames, durations


if __name__ == "__main__":
    frames, durations = build()
    # one palette for all frames, taken from a strip of varied frames
    sample = [frames[0], frames[len(frames) // 4], frames[len(frames) // 2], frames[-1]]
    strip = Image.new("RGB", (W, H * len(sample)))
    for k, f in enumerate(sample):
        strip.paste(f, (0, H * k))
    palette = strip.quantize(colors=64, method=Image.Quantize.MEDIANCUT)
    out = [f.quantize(palette=palette, dither=Image.Dither.NONE) for f in frames]
    path = os.path.join(os.path.dirname(__file__), "demo.gif")
    out[0].save(path, save_all=True, append_images=out[1:], duration=durations, loop=0, optimize=True)
    print(f"{path}: {len(out)} frames, {os.path.getsize(path) // 1024} KiB")
