"""Compares run clips recorded under Recordings/MovementTests/.

Usage: python run_compare.py NAME [NAME...]
Only frames at full run speed count. All lengths in metres on the drawn character.
"""
import csv
import json
import math
import os
import statistics as st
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


def p2p(values):
    # Robust peak to peak: ignores single-frame blips.
    v = sorted(values)
    return v[int(len(v) * 0.97)] - v[int(len(v) * 0.03)]


def measure(name):
    rows = load(name)
    top = max(r["hSpeed"] for r in rows)
    run = [r for r in rows if r["hSpeed"] > top * 0.97 and r["grounded"]]
    if len(run) < 30:
        return None
    # Forward and sideways axes from the direction actually travelled.
    dx, dz = run[-1]["x"] - run[0]["x"], run[-1]["z"] - run[0]["z"]
    n = math.hypot(dx, dz) or 1.0
    fx, fz = dx / n, dz / n
    side = lambda r, a, b: (r[a] - r["x"]) * -fz + (r[b] - r["z"]) * fx
    fwd = lambda r, a, b: (r[a] - r["x"]) * fx + (r[b] - r["z"]) * fz

    sep = [fwd(r, "lfx", "lfz") - fwd(r, "rfx", "rfz") for r in run]
    crossings = sum(1 for a, b in zip(sep, sep[1:]) if (a < 0) != (b < 0))
    duration = run[-1]["t"] - run[0]["t"]

    slide = []
    for p, q in zip(run, run[1:]):
        if q["t"] > p["t"]:
            f = "lf" if q["lfy"] < q["rfy"] else "rf"
            d = math.hypot(q[f + "x"] - p[f + "x"], q[f + "z"] - p[f + "z"])
            slide.append(d / (q["t"] - p["t"]))

    lean = [
        math.degrees(math.atan2(fwd(r, "headX", "headZ") - fwd(r, "hipsX", "hipsZ"), r["headY"] - r["hipsY"]))
        for r in run
    ]
    return {
        "name": name,
        "speed": round(top, 2),
        "steps_per_s": round(crossings / duration, 2),
        "stride_m": round(max(sep) - min(sep), 2),
        "bob_m": round(p2p([r["hipsY"] - r["y"] for r in run]), 3),
        "sway_m": round(p2p([side(r, "hipsX", "hipsZ") for r in run]), 3),
        "head_sway_m": round(p2p([side(r, "headX", "headZ") for r in run]), 3),
        "lean_deg": round(st.mean(lean), 1),
        "hips_m": round(st.mean(r["hipsY"] - r["y"] for r in run), 2),
        "foot_slide": round(st.median(slide), 2),
        "foot_lift": round(max(r["footLift"] for r in run), 3),
    }


results = [m for m in (measure(n) for n in sys.argv[1:]) if m]
head = list(results[0].keys())
print(" ".join(h.rjust(12) for h in head))
for r in results:
    print(" ".join(str(r[h]).rjust(12) for h in head))
with open(os.path.join(ROOT, "Recordings", "MovementTests", "metrics.json"), "w") as f:
    json.dump(results, f, indent=1)
