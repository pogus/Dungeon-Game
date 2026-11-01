"""Prints the numbers from a movement test recording.

Usage: python analyze.py NAME [NAME...]   (reads Recordings/MovementTests/NAME/data.csv)
"""
import csv
import os
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))


def load(name):
    with open(os.path.join(ROOT, "Recordings", "MovementTests", name, "data.csv"), newline="") as f:
        rows = list(csv.DictReader(f))
    for r in rows:
        for k, v in r.items():
            if k not in ("state", "clips", "refused"):
                r[k] = float(v)
    return rows


def airs(rows):
    """Each stretch in the air: takeoff to landing."""
    out, start = [], None
    for i, r in enumerate(rows):
        if r["grounded"] == 0 and start is None:
            start = i
        elif r["grounded"] == 1 and start is not None:
            out.append((start, i))
            start = None
    return out


def report(name):
    rows = load(name)
    print(f"== {name}: {len(rows)} frames, {rows[-1]['t']:.2f} s")
    for a, b in airs(rows):
        seg = rows[a:b + 1]
        if seg[-1]["t"] - seg[0]["t"] < 0.1:
            continue
        y0 = rows[a - 1]["y"] if a > 0 else seg[0]["y"]  # last frame on the ground
        peak_i = max(range(len(seg)), key=lambda i: seg[i]["y"])
        up = seg[peak_i]["t"] - seg[0]["t"]
        down = seg[-1]["t"] - seg[peak_i]["t"]
        dist = sum(
            ((q["x"] - p["x"]) ** 2 + (q["z"] - p["z"]) ** 2) ** 0.5 for p, q in zip(seg, seg[1:])
        )
        near_top = [r for r in seg if r["y"] > y0 + 0.8 * (seg[peak_i]["y"] - y0)]
        hang = near_top[-1]["t"] - near_top[0]["t"] if near_top else 0
        print(
            f"  air t={seg[0]['t']:.2f}: height {seg[peak_i]['y'] - y0:.2f} m  "
            f"air {seg[-1]['t'] - seg[0]['t']:.2f} s (up {up:.2f} down {down:.2f})  "
            f"top-20% time {hang:.2f} s  "
            f"takeoff v {max(r['velY'] for r in seg):.1f}  landing v {min(r['velY'] for r in seg):.1f}  "
            f"across {dist:.2f} m"
        )
    print(f"  footLift max {max(r['footLift'] for r in rows):.3f}  "
          f"ledgeOffset max {max(abs(r['ledgeOffset']) for r in rows):.3f}")
    # Foot slide: horizontal speed of the lower foot while grounded and at full body speed.
    slides = []
    for p, q in zip(rows, rows[1:]):
        if q["grounded"] and q["hSpeed"] > 1.0 and q["t"] > p["t"]:
            f = "lf" if q["lfy"] < q["rfy"] else "rf"
            d = ((q[f + "x"] - p[f + "x"]) ** 2 + (q[f + "z"] - p[f + "z"]) ** 2) ** 0.5
            slides.append((q["hSpeed"], d / (q["t"] - p["t"])))
    if len(slides) > 20:
        top = max(s for s, _ in slides)
        run = sorted(v for s, v in slides if s > top * 0.95)
        if run:
            print(f"  top speed {top:.2f} m/s; planted foot speed median {run[len(run) // 2]:.2f} m/s (0 = no slide)")
    ledge = [r for r in rows if r["state"] != "None"]
    if ledge:
        print(f"  ledge fit offset: {min(r['ledgeOffset'] for r in ledge):+.2f}..{max(r['ledgeOffset'] for r in ledge):+.2f}")
        # Biggest single-frame jump of the drawn body while on a ledge (a visible pop).
        pops = []
        for p, q in zip(rows, rows[1:]):
            if q["state"] != "None" or p["state"] != "None":
                a = (p["hipsY"], q["hipsY"])
                pops.append((abs(a[1] - a[0]), q["t"], q["state"], q["clips"].strip()[:40]))
        pops.sort(reverse=True)
        for size, t, state, clips in pops[:3]:
            print(f"  hips step {size:.3f} m at t={t:.2f} {state} {clips}")
    refused = []
    for r in rows:
        if r["refused"] not in ("-", "") and (not refused or refused[-1] != r["refused"]):
            refused.append(r["refused"])
    if refused:
        print("  refused: " + " | ".join(refused[:6]))
    print(f"  highest y {max(r['y'] for r in rows):.2f}, end y {rows[-1]['y']:.2f}")
    states = []
    for r in rows:
        if not states or states[-1][0] != r["state"]:
            states.append((r["state"], r["t"]))
    print("  states: " + " > ".join(f"{s}@{t:.2f}" for s, t in states))


for n in sys.argv[1:]:
    report(n)
