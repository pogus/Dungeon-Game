"""B7c solved-look check on the offline commit films (same pose in B7b and B7c).
Hero ROI (640x360 frames) = x 235..360, y 0..170. Hero pixels = ROI pixels with max channel >= 110.
Per frame: n hero px, share with max channel > 230 (0.9), share 'white' (min channel > 200), mean R/G, mean HSV saturation.
Usage: py hero_color.py  -> hero_color.csv + summary on stdout."""
import os, glob, colorsys
from PIL import Image
HERE = os.path.dirname(os.path.abspath(__file__))
FILMS = {"B7b_v13": os.path.join(HERE, "..", "B7b", "offline", "film_offline"), "B7c_v14": os.path.join(HERE, "offline", "film_offline")}
ROI = (235, 0, 360, 170)
rows = ["film,frame,hero_px,share_max_gt_230,share_white,mean_r_over_g,mean_sat,p95_max"]
summary = {}
for name, folder in FILMS.items():
    files = sorted(glob.glob(os.path.join(folder, "f*.png")))
    for i, f in enumerate(files):
        im = Image.open(f).convert("RGB").crop(ROI)
        data = im.get_flattened_data() if hasattr(im, "get_flattened_data") else im.getdata()
        px = [p for p in data if max(p) >= 110]
        if not px: continue
        n = len(px)
        gt = sum(1 for p in px if max(p) > 230) / n
        wh = sum(1 for p in px if min(p) > 200) / n
        rg = sum(p[0] / max(1, p[1]) for p in px) / n
        sat = sum(colorsys.rgb_to_hsv(*[c / 255 for c in p])[1] for p in px) / n
        mx = sorted(max(p) for p in px)[int(.95 * (n - 1))]
        rows.append(f"{name},{i},{n},{gt:.3f},{wh:.3f},{rg:.3f},{sat:.3f},{mx}")
        summary.setdefault(name, []).append((i, n, gt, wh, rg, sat, mx))
with open(os.path.join(HERE, "hero_color.csv"), "w", newline="\n") as fh:
    fh.write("\n".join(rows) + "\n")
for name, s in summary.items():
    first, last = s[5], s[-1]
    print(name, "frames", len(s))
    rest = next(r for r in s if r[0] == 103)
    for tag, r in (("rest (pre-commit) f103", rest), ("solved f%d" % last[0], last)):
        print(f"  {tag}: hero_px {r[1]} max>230 {r[2]:.1%} white {r[3]:.1%} R/G {r[4]:.2f} sat {r[5]:.2f} p95max {r[6]}")
