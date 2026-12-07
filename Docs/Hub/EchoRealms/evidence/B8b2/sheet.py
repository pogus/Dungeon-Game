# B8b2 sheets: py sheet.py grid <folder> <out.png> name1 name2 ...   (4 per row, 240x135 tiles = 960 wide)
#              py sheet.py ba <beforeFolder> <afterFolder> <out.png> name1 ...   (before | after pairs, 2 pairs per row)
#              py sheet.py gray <in.png> <out.png>
import sys
from PIL import Image, ImageDraw, ImageOps

def tile(path, w, h, label):
    im = Image.open(path).convert("RGB").resize((w, h), Image.LANCZOS)
    d = ImageDraw.Draw(im)
    d.rectangle([0, 0, 7 * len(label) + 8, 14], fill=(0, 0, 0))
    d.text((4, 1), label, fill=(255, 255, 255))
    return im

mode = sys.argv[1]
if mode == "grid":
    folder, out, names = sys.argv[2], sys.argv[3], sys.argv[4:]
    W, H, C = 240, 135, 4
    rows = (len(names) + C - 1) // C
    sheet = Image.new("RGB", (W * C, H * rows))
    for i, n in enumerate(names):
        sheet.paste(tile(f"{folder}/shot_{n}.png", W, H, n), ((i % C) * W, (i // C) * H))
    sheet.save(out)
elif mode == "ba":
    b, a, out, names = sys.argv[2], sys.argv[3], sys.argv[4], sys.argv[5:]
    W, H = 240, 135
    rows = (len(names) + 1) // 2
    sheet = Image.new("RGB", (W * 4, H * rows))
    for i, n in enumerate(names):
        x = (i % 2) * 2 * W; y = (i // 2) * H
        sheet.paste(tile(f"{b}/shot_{n}.png", W, H, n + " BEFORE"), (x, y))
        sheet.paste(tile(f"{a}/shot_{n}.png", W, H, n + " AFTER"), (x + W, y))
    sheet.save(out)
elif mode == "gray":
    ImageOps.grayscale(Image.open(sys.argv[2]).convert("RGB")).save(sys.argv[3])
print("ok")
