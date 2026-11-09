"""Reliquary rune library generator.

Hand-designed glyphs as stroke lists on a 5 x 7 grid (x 0..4, y 0..6, y DOWN).
Writes:
  ../RuneAtlas.png        2048 x 2048, 8 x 8 cells of 256 px, white strokes on transparent
  ../RuneAtlas_index.json glyph id, name, uv rect (Unity: origin bottom-left), ink bbox, strokes
  contact sheet PNG (path given as argv[1], optional) for review

Token syntax per stroke (strings):
  "20 26"            polyline through grid points; a 2-digit token is (x, y), "x,y" allows floats
  "d x y"            dot
  "o cx cy r"        full circle outline
  "a cx cy r a0 a1"  arc, degrees, 0 = +x, 90 = UP (screen), drawn from a0 to a1 counter-clockwise
Run: py -I make_runes.py [contact_sheet.png]
"""
import json, math, os, sys
from PIL import Image, ImageDraw, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.dirname(HERE)

# fmt: off
GLYPHS = [
 # --- stave runes (vertical staff with branches) ---
 ("stave_rise",      ["20 26", "22 40", "24 42"]),
 ("stave_fall_dot",  ["20 26", "22 00", "24 02", "d 3.4 5.2"]),
 ("thorn",           ["20 26", "21 42 23"]),
 ("thorn_back_dot",  ["20 26", "22 03 24", "d 3.4 3"]),
 ("comb_alt",        ["20 26", "01 21", "23 43", "05 25"]),
 ("fork_roots",      ["2,1.4 2,6", "o 2 0.7 0.7", "26 04", "26 44"]),
 ("flag_root",       ["2,0 2,6", "2,0.6 4,1.6 2,2.6", "2,6 0.4,4.4", "d 3.6 4.6"]),
 ("comb_left_dot",   ["20 26", "02 22", "04 24", "d 3.4 3"]),
 ("slant_cross",     ["2,0 2,6", "2,2 4,0", "2,2 0,4", "d 3.4 5"]),
 ("root_branch",     ["20 26", "24 05", "22 03"]),
 ("spear",           ["20 26", "01 20 41"]),
 ("double_spear",    ["20 26", "01 20 41", "03 22 43"]),
 ("staff_ring",      ["2,0 2,1.8", "o 2 3 1.2", "2,4.2 2,6"]),
 ("pinch_staff",     ["20 26", "0,2 1,3 0,4", "4,2 3,3 4,4"]),
 ("beak_staff",      ["1,0 1,6", "1,3 3,1 4,2", "3,4.6 4,6"]),
 ("staff_wave",      ["20 26", "a 1 3 1 90 270", "a 3 3 1 -90 90"]),
 ("antler",          ["2,2 2,6", "2,2 0,0", "2,2 4,0", "1,1 1.8,0", "3,1 2.2,0"]),
 ("ogham_cross",     ["20 26", "1,1 3,1", "1,2.5 3,2.5", "1,4 3,4"]),
 ("ogham_slant",     ["20 26", "1,1.5 3,0.5", "1,3.5 3,2.5", "1,5.5 3,4.5"]),
 ("ogham_steps",     ["20 26", "0,1 2,1", "0,2.2 2,2.2", "2,3.8 4,3.8", "2,5 4,5"]),
 ("stave_hooks",     ["2,0 2,6", "2,1 3.5,1 3.5,2.2", "2,4 0.5,4 0.5,5.2"]),
 ("rising_feathers", ["2,0 2,6", "0,6 2,4 4,6", "0,4 2,2 4,4"]),
 ("staff_ticks",     ["20 26", "2,1 3.2,0.4", "2,2.4 0.8,1.8", "2,3.8 3.2,3.2", "2,5.2 0.8,4.6"]),
 ("bent_staff",      ["2,0 2,3 0,5 0,6", "2,3 4,5", "d 3.6 1"]),
 # --- twin staves ---
 ("gate_cross",      ["10 16", "30 36", "1,2 3,4", "3,2 1,4"]),
 ("twin_chevrons",   ["10 16", "30 36", "1,1 2,2 3,1", "1,5 2,4 3,5"]),
 ("comb_down",       ["0,0 4,0", "1,0 1,2", "2,0 2,3.5", "3,0 3,2", "2,4.6 2,6"]),
 ("bars_dots",       ["2,0 2,6", "0.6,2 3.4,2", "0.6,4 3.4,4", "d 0.6 0.6", "d 3.4 5.4"]),
 ("step_hook",       ["0,0 2,0 2,3 4,3 4,6", "d 0.6 4.6"]),
 ("ladder_off",      ["1,0 1,4", "3,2 3,6", "1,1 3,3", "1,3 3,5"]),
 # --- closed forms ---
 ("ing_diamond",     ["02 20 42 24 02", "24 26", "d 2 2"]),
 ("diamond_dot",     ["03 21 43 25 03", "d 2 3", "2,0 2,1", "2,5 2,6"]),
 ("box_slash",       ["10 30 36 16 10", "10 36", "d 0.2 3"]),
 ("tall_diamond",    ["20 13 26 33 20", "0,3 1,3", "3,3 4,3"]),
 ("triangle_eye",    ["0,6 2,1.2 4,6 0,6", "d 2 4.4"]),
 ("cup_root",        ["0,0 4,0 2,3.4 0,0", "2,3.4 2,6", "1,6 2,5 3,6"]),
 ("double_diamond",  ["2,0 3,1.5 2,3 1,1.5 2,0", "2,3 3,4.5 2,6 1,4.5 2,3"]),
 ("gate_house",      ["0,6 0,1.6 2,0 4,1.6 4,6", "2,3 2,6", "d 2 1.7"]),
 ("hex_slash",       ["2,0 4,1.6 4,4.4 2,6 0,4.4 0,1.6 2,0", "0,1.6 4,4.4"]),
 # --- circles and arcs ---
 ("sun_cross",       ["o 2 3 1.3", "2,0 2,1.1", "2,4.9 2,6", "0,3 0.4,3", "3.6,3 4,3"]),
 ("ring_legs",       ["o 2 2.8 1.2", "2,0 2,1.6", "0.2,6 1.2,3.8", "3.8,6 2.8,3.8"]),
 ("arch_gate",       ["a 2 2 1.6 0 180", "0.4,2 0.4,6", "3.6,2 3.6,6", "d 2 4"]),
 ("trident_cup",     ["a 2 3.6 1.6 180 360", "0.4,0 0.4,3.6", "3.6,0 3.6,3.6", "2,0 2,6"]),
 ("lens_eye",        ["a 2 4.2 2.4 30 150", "a 2 1.8 2.4 210 330", "d 2 3", "2,0 2,0.6", "2,5.4 2,6"]),
 ("moon_pair",       ["a 1.6 3 1.6 90 270", "a 2.4 3 1.6 -90 90", "d 2 0.6", "d 2 5.4"]),
 ("spiral_hook",     ["a 2 3 1.8 90 360", "a 2 3 0.9 90 270", "2,1.2 2,2.1"]),
 ("ring_branch",     ["o 2 4.6 1.2", "2,0 2,3.4", "2,1.2 3.4,0", "0.8,4.6 3.2,4.6"]),
 ("half_sun",        ["a 2 4 1.8 0 180", "0,4 4,4", "2,2.2 2,0", "0.7,2.7 0,2", "3.3,2.7 4,2"]),
 ("orbit",           ["o 2 3 1.9", "d 2 3", "d 2 1.8", "2,5.6 2,6"]),
 ("horns",           ["2,6 2,2", "2,2 0,1 0,2.4", "2,2 4,1 4,2.4", "d 2 0.4"]),
 ("tide",            ["0,1 1,2 2,1 3,2 4,1", "0,3 1,4 2,3 3,4 4,3", "2,4.4 2,6"]),
 # --- chevrons, crossings ---
 ("broken_cross",    ["0,0 4,6", "4,0 2.8,1.8", "1.2,4.2 0,6", "d 1 3", "d 3 3"]),
 ("hourglass_bars",  ["0,1 4,5", "4,1 0,5", "1,0 3,0", "1,6 3,6"]),
 ("dagaz_link",      ["01 22 41", "05 24 45", "22 24"]),
 ("shelf_steps",     ["0,2 4,2", "0,4 4,4", "1,0 1,2", "3,4 3,6", "d 3 0.8"]),
 ("zig_staff",       ["30 36", "3,0 1,1.5 3,3 1,4.5 3,6", "d 0.4 3"]),
 ("left_thorn_long", ["00 06", "0,0 3,3 0,6", "d 3.6 5.6"]),
 ("right_thorn_dot", ["40 46", "4,0 1,3 4,6", "d 0.6 0.6"]),
 ("step_stair",      ["0,6 0,4 2,4 2,2 4,2 4,0", "d 3.4 5"]),
 ("broken_staff",    ["2,0 2,2.4", "2,3.6 2,6", "1,3 3,3", "1,0.6 2,1.4", "3,4.6 2,5.4"]),
 ("crow_foot",       ["2,0 2,4", "2,4 0,6", "2,4 4,6", "2,4 2,6", "1,1.4 3,1.4"]),
 ("x_staff",         ["2,0 2,6", "0,1 4,5", "d 0.6 5", "d 3.4 1"]),
 ("coil",            ["0,6 0,0 4,0 4,4 2,4 2,2", "d 3.6 5.6"]),
 ("key_rune",        ["2,0 2,6", "o 2 1.1 0.9", "2,4 3.4,4", "2,5.2 3,5.2"]),
]
# fmt: on

CELL = 256
GRID = 8
SS = 4                      # supersampling factor
STROKE = 15                 # px at 256 cell, consistent for every glyph
UNIT = 33.0                 # px per grid unit; glyph spans 4 x 6 units = 132 x 198 px
DOT_R = STROKE * 0.85


def gp(x, y):
    return (CELL / 2 + (x - 2) * UNIT, CELL / 2 + (y - 3) * UNIT)


def parse_point(tok):
    if "," in tok:
        x, y = tok.split(",")
        return float(x), float(y)
    return float(tok[0]), float(tok[1])


def stroke_geometry(s):
    """Return list of ('line', [(x,y),...]) / ('dot', (x,y)) in GRID units."""
    p = s.split()
    if p[0] == "d":
        return [("dot", (float(p[1]), float(p[2])))]
    if p[0] in ("o", "a"):
        cx, cy, r = float(p[1]), float(p[2]), float(p[3])
        a0, a1 = (0.0, 360.0) if p[0] == "o" else (float(p[4]), float(p[5]))
        if a1 < a0:
            a1 += 360
        n = max(8, int(abs(a1 - a0) / 12))
        pts = [(cx + r * math.cos(math.radians(a0 + (a1 - a0) * i / n)),
                cy - r * math.sin(math.radians(a0 + (a1 - a0) * i / n))) for i in range(n + 1)]
        return [("line", pts)]
    return [("line", [parse_point(t) for t in p])]


def draw_glyph(strokes, size=CELL, ss=SS):
    img = Image.new("L", (size * ss, size * ss), 0)
    d = ImageDraw.Draw(img)
    w = STROKE * ss * size / CELL
    k = ss * size / CELL
    for s in strokes:
        for kind, g in stroke_geometry(s):
            if kind == "dot":
                x, y = gp(*g); r = DOT_R * k
                d.ellipse([x * k - r, y * k - r, x * k + r, y * k + r], fill=255)
                continue
            pts = [(gp(*q)[0] * k, gp(*q)[1] * k) for q in g]
            d.line(pts, fill=255, width=int(round(w)))
            for x, y in pts:  # round joints and caps
                r = w / 2
                d.ellipse([x - r, y - r, x + r, y + r], fill=255)
    return img.resize((size, size), Image.LANCZOS)


def masks_small(img, n=24):
    m = img.resize((n, n), Image.BILINEAR)
    return [1 if v > 60 else 0 for v in m.getdata()]


def main():
    assert len(GLYPHS) >= 64, len(GLYPHS)
    glyphs = GLYPHS[:64]
    names = [g[0] for g in glyphs]
    assert len(set(names)) == len(names), "duplicate names"
    atlas = Image.new("RGBA", (CELL * GRID, CELL * GRID), (0, 0, 0, 0))
    index = {"atlas": "RuneAtlas.png", "size": CELL * GRID, "cell": CELL, "grid": GRID,
             "strokePx": STROKE, "unitPx": UNIT, "gridUnits": [4, 6],
             "note": "uv = [u, v, w, h] Unity convention (v from bottom). strokes in grid units, y DOWN, centre (2,3).",
             "glyphs": []}
    small = []
    for i, (name, strokes) in enumerate(glyphs):
        g = draw_glyph(strokes)
        cx, cy = (i % GRID) * CELL, (i // GRID) * CELL
        white = Image.new("RGBA", g.size, (255, 255, 255, 0)); white.putalpha(g)
        atlas.alpha_composite(white, (cx, cy))
        bb = g.getbbox()
        index["glyphs"].append({
            "id": i, "name": name,
            "uv": [cx / atlas.width, 1 - (cy + CELL) / atlas.height, CELL / atlas.width, CELL / atlas.height],
            "inkBoxPx": [bb[0], bb[1], bb[2], bb[3]],
            "strokes": strokes})
        small.append(masks_small(g))
    # distinctness: IoU on 24x24 masks
    worst = []
    for a in range(len(small)):
        for b in range(a + 1, len(small)):
            inter = sum(1 for x, y in zip(small[a], small[b]) if x and y)
            uni = sum(1 for x, y in zip(small[a], small[b]) if x or y)
            worst.append((inter / uni, names[a], names[b]))
    worst.sort(reverse=True)
    index["maxPairIoU24"] = round(worst[0][0], 3)
    print("most similar pairs (IoU on 24px masks):")
    for w in worst[:6]:
        print("  %.3f %s / %s" % w)
    atlas.save(os.path.join(OUT, "RuneAtlas.png"))
    with open(os.path.join(OUT, "RuneAtlas_index.json"), "w") as f:
        json.dump(index, f, indent=1)
    print("glyphs", len(glyphs), "atlas", atlas.size)
    if len(sys.argv) > 1:
        sheet_cell = 200
        sheet = Image.new("RGB", (GRID * sheet_cell, GRID * (sheet_cell + 26)), (28, 32, 36))
        d = ImageDraw.Draw(sheet)
        try:
            font = ImageFont.truetype("arial.ttf", 15)
        except OSError:
            font = ImageFont.load_default()
        for i, (name, strokes) in enumerate(glyphs):
            g = draw_glyph(strokes, size=sheet_cell)
            x, y = (i % GRID) * sheet_cell, (i // GRID) * (sheet_cell + 26)
            col = Image.new("RGB", g.size, (90, 235, 220))
            sheet.paste(col, (x, y), g)
            d.text((x + 6, y + sheet_cell + 4), "%02d %s" % (i, name), fill=(200, 200, 200), font=font)
        sheet.save(sys.argv[1])
        # distance test: tiny versions
        far = Image.new("RGB", (GRID * 34, GRID * 34), (40, 44, 40))
        for i, (name, strokes) in enumerate(glyphs):
            g = draw_glyph(strokes, size=32)
            far.paste(Image.new("RGB", g.size, (90, 235, 220)), ((i % GRID) * 34 + 1, (i // GRID) * 34 + 1), g)
        far.save(sys.argv[1].replace(".png", "_32px.png"))


if __name__ == "__main__":
    main()
