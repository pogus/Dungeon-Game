# Same-pose contact sheet (20 panels, the B8c v10 layout) from a shots folder.
#   py make_sheet.py <shots_dir> <out.png>                 one version, 5 x 4 panels at 480 px
#   py make_sheet.py --pair <before_dir> <after_dir> <out.png> [labelA] [labelB]   before/after: each panel split A | B
import sys
from PIL import Image, ImageDraw, ImageOps

PANELS = [
    ("door_S", "shot_door_S"), ("door_N", "shot_door_N"), ("hero", "shot_hero"), ("basin clue", "shot_basin_clue"),
    ("basin clue grayscale", "shot_basin_clue@gray"), ("levers (start state)", "shot_levers"), ("lever A pos 1", "shot_lever_A_p1"),
    ("lever A pos 2", "shot_lever_A_p2"), ("lever B pos 1", "shot_lever_B_p1"), ("lever B pos 2", "shot_lever_B_p2"),
    ("lever C pos 1", "shot_lever_C_p1"), ("lever C pos 2", "shot_lever_C_p2"), ("wrong 122: gate shut", "shot_wrong_122_gate"),
    ("gate t0.4", "shot_gate_t0.4"), ("gate t2.5", "shot_gate_t2.5"), ("gate t5.2", "shot_gate_t5.2"), ("water t6.0", "shot_water_t6.0"),
    ("water t8.6", "shot_water_t8.6"), ("solved hero", "shot_solved_hero"), ("cache (niche)", "shot_cache"),
]

def load(d, key, w, h):
    gray = key.endswith("@gray")
    key = key.replace("@gray", "")
    try:
        im = Image.open(f"{d}/{key}.png").convert("RGB")
    except FileNotFoundError:
        return Image.new("RGB", (w, h), (60, 0, 0))
    if gray: im = ImageOps.grayscale(im).convert("RGB")
    return im.resize((w, h), Image.LANCZOS)

def sheet(dirs, labels, out):
    pw, ph, bar = 480, 270, 22
    n = len(dirs)
    cw = pw * n + (n - 1) * 4
    W, H = cw * 5 + 4 * 8, (ph + bar) * 4
    img = Image.new("RGB", (W, H), (17, 17, 17))
    dr = ImageDraw.Draw(img)
    for k, (title, key) in enumerate(PANELS):
        cx, cy = (k % 5) * (cw + 8), (k // 5) * (ph + bar)
        dr.text((cx + 6, cy + 5), title + ("   " + " | ".join(labels) if n > 1 else ""), fill=(230, 230, 230))
        for i, d in enumerate(dirs):
            img.paste(load(d, key, pw, ph), (cx + i * (pw + 4), cy + bar))
    img.save(out)
    print(out, img.size)

if __name__ == "__main__":
    a = sys.argv[1:]
    if a[0] == "--pair": sheet([a[1], a[2]], a[4:6] if len(a) > 4 else ["v10", "final"], a[3])
    else: sheet([a[0]], [""], a[1])
