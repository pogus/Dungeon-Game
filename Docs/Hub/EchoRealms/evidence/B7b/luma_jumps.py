"""Frame-to-frame mean-luma jumps of a frame folder (f0000.png ...). Usage: py luma_jumps.py <folder> [out.csv] [sheet.png]
Prints frames, min/max luma, the largest jump and where; optional csv and a 960 px wide contact sheet (every Nth frame)."""
import os
import sys
from PIL import Image, ImageStat

folder = sys.argv[1]
files = sorted(f for f in os.listdir(folder) if f.startswith("f") and f.endswith(".png"))
lum = [ImageStat.Stat(Image.open(os.path.join(folder, f)).convert("L")).mean[0] for f in files]
jumps = [abs(lum[i] - lum[i - 1]) for i in range(1, len(lum))]
k = max(range(len(jumps)), key=lambda i: jumps[i]) if jumps else -1
print(f"{os.path.basename(folder)}: frames={len(lum)} luma {min(lum):.1f}..{max(lum):.1f} "
      f"max_jump={(jumps[k] if jumps else 0):.2f}/255 at {files[k + 1] if jumps else '-'} -> {'PASS' if not jumps or jumps[k] < 20 else 'FAIL'} (<20)")
if len(sys.argv) > 2:
    with open(sys.argv[2], "w", newline="\n") as fh:
        fh.write("frame,mean_luma,jump\n")
        for i, (f, l) in enumerate(zip(files, lum)):
            fh.write(f"{f},{l:.2f},{(abs(l - lum[i - 1]) if i else 0):.2f}\n")
if len(sys.argv) > 3:
    n = 12
    step = max(1, len(files) // n)
    pick = files[::step][:n]
    w, h = 240, 135
    sheet = Image.new("RGB", (w * 4, h * ((len(pick) + 3) // 4)))
    for i, f in enumerate(pick):
        sheet.paste(Image.open(os.path.join(folder, f)).convert("RGB").resize((w, h)), ((i % 4) * w, (i // 4) * h))
    sheet.save(sys.argv[3])
