# ps_sheet.py <before_dir> <after_dir> <out.png> <labelA> <labelB>: Painted Sky same-pose before|after sheet, 4 pairs per row
import sys
from PIL import Image, ImageDraw
A, B, out, la, lb = sys.argv[1:6]
shots = ["door_S", "door_N", "hero", "sky_clue", "anchor_A", "anchor_B", "anchor_C", "anchor_C_s2", "clouds_W", "clouds_E",
         "outline_t3.5", "bridge_t7.0", "solved_hero", "solved_sky", "after_solve_B", "cache"]
W, H, L = 480, 270, 18
cols = 4; rows = (len(shots) + cols - 1) // cols
im = Image.new("RGB", (cols * (2 * W + 12), rows * (H + L + 6)), (20, 20, 20)); d = ImageDraw.Draw(im)
for i, s in enumerate(shots):
    x, y = (i % cols) * (2 * W + 12), (i // cols) * (H + L + 6)
    d.text((x + 4, y + 3), f"{s}  {la} | {lb}", fill=(230, 230, 230))
    for j, f in enumerate([A, B]):
        try: p = Image.open(f"{f}/shot_{s}.png").convert("RGB").resize((W, H))
        except Exception: p = Image.new("RGB", (W, H), (80, 0, 0))
        im.paste(p, (x + j * (W + 4), y + L))
im.save(out); print(out, im.size)
