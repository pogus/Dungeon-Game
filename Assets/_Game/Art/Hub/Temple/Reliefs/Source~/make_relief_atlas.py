"""P3b relief atlases from Flux grayscale relief images.

usage: py -I make_relief_atlas.py <flux_dir> <out_dir> [--sheet <contact.png>]

Inputs in <flux_dir>: p01_*.png .. p32_*.png (768x1024 panels), f01_*.png .. f08_*.png (1536x640 friezes)
and the rune atlas (../../../Runes/RuneAtlas.png relative to this file) for 4 carved rune columns.

Outputs in <out_dir>:
  P3b_PanelAtlas_H.png / _N.png    3072x2560, 8x5 cells of 384x512 (rows 0-3: 32 Flux panels, row 4: rune columns)
  P3b_FriezeAtlas_H.png / _N.png   2048x2048, 2x4 cells of 1024x512, strip content 1024x427 at the top of each cell
  P3b_atlas_index.json             cell -> uv rect (Unity UV, v up), source name

Processing (cartoon-outline style wants strong simple shapes, Flux detail is often muddy):
  crop 4% margin -> grayscale -> median 5 -> blur -> percentile contrast stretch -> soft posterise (5 levels,
  smoothed) -> height. Normal = Sobel of the blurred height (OpenGL +Y up, Unity convention).
"""
import json, os, sys, glob
import numpy as np
from PIL import Image, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
RUNE_ATLAS = os.path.normpath(os.path.join(HERE, "..", "..", "..", "Runes", "RuneAtlas.png"))

PCW, PCH, PCOLS, PROWS = 384, 512, 8, 5
FCW, FCH, FCONT, FCOLS, FROWS = 1024, 512, 427, 2, 4


def simplify(img, w, h, crop=0.04, levels=5, blur=1.6):
    g = img.convert("L")
    W, H = g.size
    g = g.crop((int(W * crop), int(H * crop), int(W * (1 - crop)), int(H * (1 - crop))))
    g = g.resize((w, h), Image.LANCZOS)
    g = g.filter(ImageFilter.MedianFilter(5)).filter(ImageFilter.GaussianBlur(blur))
    a = np.asarray(g, dtype=np.float32) / 255.0
    lo, hi = np.percentile(a, 2), np.percentile(a, 98)
    a = np.clip((a - lo) / max(hi - lo, 1e-3), 0, 1)
    # soft posterise: pull values toward `levels` plateaus, keep a little slope so edges stay smooth
    q = np.round(a * (levels - 1)) / (levels - 1)
    a = 0.55 * q + 0.45 * a
    a = np.asarray(Image.fromarray((a * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(0.8)), dtype=np.float32) / 255.0
    return a


BAND = {"f01": (0.27, 0.77), "f02": (0.26, 0.77), "f03": (0.25, 0.84), "f04": (0.22, 0.81),
        "f05": (0.29, 0.65), "f06": (0.16, 0.76), "f07": (0.23, 0.80), "f08": (0.27, 0.76)}


def band_crop(img):
    """Flux friezes come with plain wall above/below the carved band: keep the rows with carving detail."""
    g = np.asarray(img.convert("L").filter(ImageFilter.GaussianBlur(1)), dtype=np.float32)
    W = g.shape[1]
    e = np.abs(np.diff(g[:, int(W * 0.05):int(W * 0.95)], axis=1)).mean(1)
    e = np.convolve(e, np.ones(15) / 15, mode="same")
    hot = e > 0.45 * e.max()
    best, cur, start = (0, 0), 0, 0
    for y, v in enumerate(hot):
        if v:
            if cur == 0: start = y
            cur += 1
            if cur > best[1] - best[0]: best = (start, y + 1)
        else:
            cur = 0
    y0, y1 = best
    pad = int(0.04 * g.shape[0])
    y0, y1 = max(0, y0 - pad), min(g.shape[0], y1 + pad)
    x0, x1 = int(W * 0.015), int(W * 0.985)
    return img.crop((x0, y0, x1, y1))


def normal_from_height(hgt, strength):
    hb = np.asarray(Image.fromarray((hgt * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.2)), dtype=np.float32) / 255.0
    p = np.pad(hb, 1, mode="edge")
    dx = (p[1:-1, 2:] - p[1:-1, :-2]) * 0.5
    drow = (p[2:, 1:-1] - p[:-2, 1:-1]) * 0.5
    dv = -drow  # texture v goes up, image rows go down
    nx, ny, nz = -dx * strength, -dv * strength, np.ones_like(dx)
    l = np.sqrt(nx * nx + ny * ny + nz * nz)
    n = np.stack([nx / l, ny / l, nz / l], axis=-1)
    return ((n * 0.5 + 0.5) * 255).astype(np.uint8)


def rune_column(ids, w=160, h=512):
    """Carved rune column: raised frame + raised glyphs on a sunk field (height values)."""
    atlas = Image.open(RUNE_ATLAS).convert("RGBA")
    col = np.full((h, w), 0.30, np.float32)
    col[:, :10] = col[:, -10:] = 0.75
    col[:10, :] = col[-10:, :] = 0.75
    n = len(ids)
    gh = (h - 40) // n
    for k, gid in enumerate(ids):
        cx, cy = gid % 8, gid // 8
        g = atlas.crop((cx * 256, cy * 256, cx * 256 + 256, cy * 256 + 256)).split()[3]
        s = min(w - 40, gh - 14)
        g = g.resize((s, s), Image.LANCZOS).filter(ImageFilter.MaxFilter(3))
        a = np.asarray(g, dtype=np.float32) / 255.0
        y0 = 20 + k * gh + (gh - s) // 2
        x0 = (w - s) // 2
        col[y0:y0 + s, x0:x0 + s] = np.maximum(col[y0:y0 + s, x0:x0 + s], 0.30 + 0.62 * a)
    col = np.asarray(Image.fromarray((col * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.4)), dtype=np.float32) / 255.0
    return col


def main():
    flux, out = sys.argv[1], sys.argv[2]
    sheet = sys.argv[sys.argv.index("--sheet") + 1] if "--sheet" in sys.argv else None
    os.makedirs(out, exist_ok=True)
    index = {"panels": [], "friezes": [], "runeColumns": []}

    pw, ph = PCW * PCOLS, PCH * PROWS
    PH = np.full((ph, pw), 0.5, np.float32)
    panels = sorted(f for f in glob.glob(os.path.join(flux, "p[0-9][0-9]_*.png")))
    for i, f in enumerate(panels[:32]):
        c, r = i % PCOLS, i // PCOLS
        PH[r * PCH:(r + 1) * PCH, c * PCW:(c + 1) * PCW] = simplify(Image.open(f), PCW, PCH)
        index["panels"].append({"cell": i, "name": os.path.basename(f).split("_2026")[0],
                                "uv": [c * PCW / pw, 1 - (r + 1) * PCH / ph, PCW / pw, PCH / ph]})
    rune_sets = [[3, 17, 42, 9, 55], [21, 6, 38, 60, 12], [47, 29, 1, 33, 58], [14, 51, 26, 40, 7]]
    for k, ids in enumerate(rune_sets):
        r = PROWS - 1
        x0 = k * PCW + (PCW - 160) // 2
        PH[r * PCH:(r + 1) * PCH, x0:x0 + 160] = rune_column(ids)
        index["runeColumns"].append({"glyphs": ids, "uv": [x0 / pw, 1 - (r + 1) * PCH / ph, 160 / pw, PCH / ph]})
    Image.fromarray((PH * 255).astype(np.uint8)).save(os.path.join(out, "P3b_PanelAtlas_H.png"))
    Image.fromarray(normal_from_height(PH, 9.0)).save(os.path.join(out, "P3b_PanelAtlas_N.png"))

    fw, fh = FCW * FCOLS, FCH * FROWS
    FH = np.full((fh, fw), 0.5, np.float32)
    friezes = sorted(glob.glob(os.path.join(flux, "f[0-9][0-9]_*.png")))
    for i, f in enumerate(friezes[:8]):
        c, r = i % FCOLS, i // FCOLS
        key = os.path.basename(f)[:3]
        src = Image.open(f)
        if key in BAND:  # hand-picked band rows (fractions of height), checked on the contact sheet
            y0, y1 = BAND[key]
            img = src.crop((int(src.size[0] * 0.015), int(src.size[1] * y0), int(src.size[0] * 0.985), int(src.size[1] * y1)))
        else:
            img = band_crop(src)
        aspect = img.size[0] / img.size[1]
        ch = min(FCH, int(round(FCW / aspect)))
        FH[r * FCH:r * FCH + ch, c * FCW:(c + 1) * FCW] = simplify(img, FCW, ch, crop=0.0)
        index["friezes"].append({"cell": i, "name": os.path.basename(f).split("_2026")[0], "aspect": FCW / ch,
                                 "uv": [c * FCW / fw, 1 - (r * FCH + ch) / fh, FCW / fw, ch / fh]})
    Image.fromarray((FH * 255).astype(np.uint8)).save(os.path.join(out, "P3b_FriezeAtlas_H.png"))
    Image.fromarray(normal_from_height(FH, 9.0)).save(os.path.join(out, "P3b_FriezeAtlas_N.png"))

    with open(os.path.join(out, "P3b_atlas_index.json"), "w") as fp:
        json.dump(index, fp, indent=1)

    if sheet:  # lit preview: one directional light from top-left, like the T0 test
        def lit(nimg):
            n = nimg.astype(np.float32) / 127.5 - 1
            L = np.array([-0.45, 0.55, 0.70]); L /= np.linalg.norm(L)
            d = np.clip((n * L).sum(-1), 0, 1)
            return (np.clip(0.25 + 0.85 * d, 0, 1) * 255).astype(np.uint8)
        a = Image.fromarray(lit(np.asarray(Image.open(os.path.join(out, "P3b_PanelAtlas_N.png"))))).resize((1536, 1280))
        b = Image.fromarray(lit(np.asarray(Image.open(os.path.join(out, "P3b_FriezeAtlas_N.png"))))).resize((1024, 1024))
        s = Image.new("L", (1536 + 1024, 1280), 40)
        s.paste(a, (0, 0)); s.paste(b, (1536, 0))
        s.save(sheet)
    print(json.dumps({"panels": len(index["panels"]), "friezes": len(index["friezes"]), "runeColumns": len(index["runeColumns"])}))


if __name__ == "__main__":
    main()
