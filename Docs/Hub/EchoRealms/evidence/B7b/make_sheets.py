"""B7b evidence sheets: before/after polish quad (960 px wide) and controls/symbols sheet. Usage: py make_sheets.py"""
import os
from PIL import Image, ImageDraw, ImageStat

HERE = os.path.dirname(os.path.abspath(__file__))
BEFORE = os.path.join(HERE, "..", "B7a2", "shots")
AFTER = os.path.join(HERE, "shots")
QUAD = ["hero_door", "pool", "entry_S", "crystal_light"]
CTRL = ["res_A", "res_A_t1", "res_A_t2", "res_B", "res_B_t1", "res_B_t2", "res_C", "res_C_t1", "res_C_t2", "commit", "stele", "hero_door"]


def tile(path, w, h, label):
    im = Image.open(path).convert("RGB").resize((w, h), Image.LANCZOS)
    d = ImageDraw.Draw(im)
    d.rectangle([0, 0, 8 + 7 * len(label), 16], fill=(0, 0, 0))
    d.text((4, 2), label, fill=(255, 255, 255))
    return im


def luma(path):
    return ImageStat.Stat(Image.open(path).convert("L")).mean[0]


def grid(names, folder, cols, w, h, prefix):
    rows = (len(names) + cols - 1) // cols
    sheet = Image.new("RGB", (cols * w, rows * h))
    for i, n in enumerate(names):
        p = os.path.join(folder, f"shot_{n}.png")
        sheet.paste(tile(p, w, h, f"{prefix}{n}"), ((i % cols) * w, (i // cols) * h))
    return sheet


after = grid(QUAD, AFTER, 2, 480, 270, "v13 ")
after.save(os.path.join(HERE, "v13_quad.png"))
before = grid(QUAD, BEFORE, 2, 480, 270, "v09 ")
ba = Image.new("RGB", (960, 1080))
ba.paste(before, (0, 0)); ba.paste(after, (0, 540))
ba.save(os.path.join(HERE, "polish_before_after.png"))
grid(CTRL, AFTER, 3, 320, 180, "").save(os.path.join(HERE, "controls_symbols.png"))
with open(os.path.join(HERE, "shot_luma.csv"), "w", newline="\n") as f:
    f.write("view,v09_mean_luma,v10_mean_luma\n")
    for n in QUAD + ["res_A", "res_B", "res_C", "commit", "stele", "entry_N", "reveal_seam"]:
        b = os.path.join(BEFORE, f"shot_{n}.png")
        f.write(f"{n},{luma(b):.1f}," if os.path.exists(b) else f"{n},,")
        f.write(f"{luma(os.path.join(AFTER, f'shot_{n}.png')):.1f}\n")
print("ok")

