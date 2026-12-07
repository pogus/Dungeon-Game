# sheet.py out.png cols img1 img2 ... : contact sheet at 960 px wide, labels from file names
import sys
from PIL import Image, ImageDraw
out, cols, files = sys.argv[1], int(sys.argv[2]), sys.argv[3:]
w = 960 // cols; h = w * 9 // 16
rows = (len(files) + cols - 1) // cols
sheet = Image.new("RGB", (960, rows * h), (20, 20, 20))
d = ImageDraw.Draw(sheet)
for i, f in enumerate(files):
    im = Image.open(f).convert("RGB").resize((w, h))
    x, y = (i % cols) * w, (i // cols) * h
    sheet.paste(im, (x, y))
    lab = f.replace("\\", "/").split("/")[-1].replace(".png", "").replace("shot_", "")
    d.rectangle([x, y, x + 7 * len(lab) + 6, y + 14], fill=(0, 0, 0))
    d.text((x + 3, y + 1), lab, fill=(255, 255, 255))
sheet.save(out)
print(out, sheet.size)
