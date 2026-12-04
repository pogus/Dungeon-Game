"""B5b-2 shrine textures (procedural, CC0 by construction): the carved survey record tablet and the water-gauge strip.
Run: py make_shrine_textures.py  (numpy + Pillow)."""
import os
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

OUT = os.path.dirname(os.path.abspath(__file__))
rng = np.random.default_rng(1204)


def stone(w, h, base=(176, 166, 148)):
    n = rng.standard_normal((h // 8 + 1, w // 8 + 1))
    big = np.array(Image.fromarray(((n - n.min()) / np.ptp(n) * 255).astype(np.uint8)).resize((w, h), Image.BICUBIC)) / 255.0
    fine = rng.standard_normal((h, w)) * 0.035
    v = 0.86 + 0.16 * big + fine
    return np.clip(np.stack([v * c for c in base], -1), 0, 255)


def carve(img, mask_img, depth=0.48, lip=0.12):
    m = np.array(mask_img.filter(ImageFilter.GaussianBlur(1.1))) / 255.0
    sh = np.roll(np.roll(m, 2, 0), 2, 1)          # light from the upper left: lip on the lower-right of each cut
    out = img * (1 - depth * m)[..., None]
    out = out * (1 + lip * np.clip(sh - m, 0, 1))[..., None]
    return np.clip(out, 0, 255).astype(np.uint8)


# Survey record: plan of the grove. Valley outline, stream, the two collars (N/S), the west inlet, the survey stone ring
# and its sighting line with chevrons to the recess square, plus contour hatching and a tally of gauge readings.
W, H = 512, 384
img = stone(W, H)
mask = Image.new("L", (W, H), 0)
d = ImageDraw.Draw(mask)
d.rounded_rectangle((40, 30, 472, 354), 38, outline=255, width=5)
d.rectangle((236, 22, 276, 40), fill=0); d.rectangle((236, 344, 276, 362), fill=0)       # collar doorways
d.line([(256, 30), (256, 4)], fill=255, width=4); d.line([(256, 354), (256, 380)], fill=255, width=4)
pts = [(470, 120), (400, 140), (340, 175), (300, 220), (250, 250), (190, 262), (120, 290), (44, 300)]
d.line(pts, fill=255, width=6, joint="curve")                                             # the stream
for i in range(3):
    d.arc((300 - 60 * i, 60 + 10 * i, 460 - 40 * i, 200 + 12 * i), 200, 300, fill=255, width=2)   # contours
sx, sy = 96, 170                                                                          # survey stone
rx, ry = 156, 128                                                                         # recess
d.ellipse((sx - 12, sy - 12, sx + 12, sy + 12), outline=255, width=4)
d.rectangle((rx - 14, ry - 14, rx + 14, ry + 14), outline=255, width=4)
d.line([(sx + 12, sy - 8), (rx - 16, ry + 10)], fill=255, width=3)
for k in range(3):                                                                         # chevrons along the sight line
    t = 0.3 + 0.2 * k
    cx, cy = sx + (rx - sx) * t, sy + (ry - sy) * t
    d.line([(cx - 9, cy - 1), (cx + 3, cy - 6), (cx - 2, cy + 7)], fill=255, width=3)
for k in range(7):                                                                         # tally of readings
    d.line([(330 + 14 * k, 300), (330 + 14 * k, 332)], fill=255, width=3)
d.line([(322, 324), (430, 306)], fill=255, width=3)
Image.fromarray(carve(img, mask)).save(os.path.join(OUT, "ShrineSurveyRecord.png"))

# Gauge strip: graduated stone rule, notch every tenth, long notch every half, three carved level marks.
W, H = 64, 512
img = stone(W, H, (168, 160, 146))
mask = Image.new("L", (W, H), 0)
d = ImageDraw.Draw(mask)
for k in range(21):
    y = 16 + k * 24
    d.line([(4, y), (24 if k % 5 else 44, y)], fill=255, width=3)
for y in (110, 230, 350):
    d.polygon([(50, y - 8), (60, y), (50, y + 8)], outline=255, fill=255)
Image.fromarray(carve(img, mask)).save(os.path.join(OUT, "ShrineGaugeStrip.png"))

# Cover slab: dressed stone, carved border, the survey sign (ring, line, three chevrons) across the middle.
W, H = 384, 320
img = stone(W, H, (172, 164, 150))
mask = Image.new("L", (W, H), 0)
d = ImageDraw.Draw(mask)
d.rectangle((18, 18, W - 19, H - 19), outline=255, width=5)
cy = H // 2
d.ellipse((60 - 22, cy - 22, 60 + 22, cy + 22), outline=255, width=6)
d.line([(82, cy), (330, cy)], fill=255, width=6)
for k in range(3):
    x = 330 - 40 * k
    d.line([(x - 26, cy - 26), (x, cy), (x - 26, cy + 26)], fill=255, width=6)
# Mirrored: the built-in cube maps its -z (front) face with u running to -x, so this reads ring-west, chevrons-east in game.
Image.fromarray(carve(img, mask)).transpose(Image.FLIP_LEFT_RIGHT).save(os.path.join(OUT, "ShrineSlab.png"))

# Niche lining: plain dressed stone with faint horizontal tooling marks.
W, H = 256, 256
img = stone(W, H, (178, 170, 156))
mask = Image.new("L", (W, H), 0)
d = ImageDraw.Draw(mask)
for y in range(6, H, 9):
    d.line([(0, y), (W, y + int(rng.integers(-2, 3)))], fill=70, width=1)
Image.fromarray(carve(img, mask, depth=0.25, lip=0.05)).save(os.path.join(OUT, "ShrineDressed.png"))
print("ok")
