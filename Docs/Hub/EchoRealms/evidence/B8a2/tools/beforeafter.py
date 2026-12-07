# beforeafter.py out.png before_dir after_dir name...: rows of (before | after) at 960 px wide, labelled
import sys, os
from PIL import Image, ImageDraw
out, bd, ad, names = sys.argv[1], sys.argv[2], sys.argv[3], sys.argv[4:]
w = 480; h = 270
sheet = Image.new("RGB", (960, h * len(names)), (20, 20, 20)); d = ImageDraw.Draw(sheet)
for r, n in enumerate(names):
    for c, (folder, tag) in enumerate(((bd, "BEFORE v10"), (ad, "AFTER v14"))):
        p = os.path.join(folder, "shot_" + n + ".png")
        if os.path.exists(p): sheet.paste(Image.open(p).convert("RGB").resize((w, h)), (c * w, r * h))
        lab = f"{n}  {tag}"; d.rectangle([c * w, r * h, c * w + 7 * len(lab) + 6, r * h + 14], fill=(0, 0, 0)); d.text((c * w + 3, r * h + 1), lab, fill=(255, 255, 255))
sheet.save(out); print(out, sheet.size)
