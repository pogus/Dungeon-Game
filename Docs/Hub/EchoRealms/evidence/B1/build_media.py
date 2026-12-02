"""Package B1 Play captures and calculate pixel-based review metrics."""
from __future__ import annotations

import csv
import hashlib
import math
import statistics
import subprocess
import sys
import zipfile
from pathlib import Path

from PIL import Image, ImageChops, ImageDraw, ImageFont, ImageStat

HERE = Path(__file__).resolve().parent
PROJECT = HERE.parents[4]
FRAMES = PROJECT / "Library" / "EchoB1Walk"
LUMA = (0.2126, 0.7152, 0.0722)


def read_csv(path):
    with path.open(newline="", encoding="utf-8-sig") as file:
        return list(csv.DictReader(file))


def write_csv(name, header, rows):
    with (HERE / name).open("w", newline="", encoding="utf-8") as file:
        writer = csv.writer(file)
        writer.writerow(header)
        writer.writerows(rows)


def open_rgb(path):
    with Image.open(path) as source:
        return source.convert("RGB")


def color(img):
    channels = ImageStat.Stat(img).mean
    luma = sum(value * weight for value, weight in zip(channels, LUMA))
    return [*channels, luma]


def panel_comparisons():
    pairs = [
        ("stock_closed_loaded", "stock_closed_unloaded"),
        ("stock_open_loaded", "stock_open_unloaded"),
        ("stock_AB", "stock_BA"),
        ("echo_AB", "echo_BA"),
        ("stock_warm_AB", "stock_warm_BA"),
        ("echo_warm_AB", "echo_warm_BA"),
        ("stock_AB", "stock_warm_AB"),
        ("echo_AB", "echo_warm_AB"),
        ("echo_roof_inside_control_on", "echo_roof_inside_control_off"),
    ]
    rows = []
    for first, second in pairs:
        a, b = [open_rgb(HERE / f"{name}.png") for name in (first, second)]
        difference = ImageChops.difference(a, b)
        different_pixels = sum(pixel != (0, 0, 0) for pixel in difference.get_flattened_data())
        bounds = difference.getbbox() or ("", "", "", "")
        rows.append((first, second, different_pixels, a.width * a.height,
                     round(max(maximum for _, maximum in difference.getextrema()), 4),
                     *(round(channel, 4) for channel in ImageStat.Stat(difference).mean), *bounds))
    write_csv("panel_differences.csv",
              ("first", "second", "different_pixels", "pixels", "max_channel_delta", "abs_r", "abs_g", "abs_b",
               "x_min", "y_min", "x_max_exclusive", "y_max_exclusive"), rows)


def sheet(path, title, panels, columns=3):
    width, height, caption, margin = 420, 236, 56, 20
    rows = math.ceil(len(panels) / columns)
    backing = Image.new("RGB", (columns * (width + margin) + margin,
                               rows * (height + caption + margin) + 77), "#171e24")
    draw = ImageDraw.Draw(backing)
    font_dir = Path("C:/Windows/Fonts")
    heading = ImageFont.truetype(str(font_dir / "segoeuib.ttf"), 27)
    label = ImageFont.truetype(str(font_dir / "segoeuib.ttf"), 16)
    detail = ImageFont.truetype(str(font_dir / "segoeui.ttf"), 15)
    draw.text((margin, margin), title, fill="#ecf1f3", font=heading)
    for i, (frame, name, sub) in enumerate(panels):
        x = margin + (i % columns) * (width + margin)
        y = 65 + (i // columns) * (height + caption + margin)
        backing.paste(open_rgb(frame).resize((width, height), Image.Resampling.LANCZOS), (x, y))
        draw.text((x, y + height + 5), name, fill="#ecf1f3", font=label)
        draw.text((x, y + height + 28), sub, fill="#a5becb", font=detail)
    backing.save(HERE / path)


def panels():
    records = {row["panel"]: row for row in read_csv(HERE / "panel_poses.csv")}
    measurements = []
    for name in records:
        frame = HERE / f"{name}.png"
        measurements.append((name, *(round(c, 4) for c in color(open_rgb(frame))),
                             hashlib.sha256(frame.read_bytes()).hexdigest()))
    write_csv("panel_colour.csv", ("panel", "mean_r", "mean_g", "mean_b", "mean_luma", "sha256_png"), measurements)

    def panel(key, name):
        row = records[key]
        return (HERE / f"{key}.png", name,
                f"Unity frame {row['unity_frame']} | {row['render_order']} | {row['selected_room']}")

    sheet("01_isolation_contact.png", "B1   Two local views and the stock control", [
        panel("stock_closed_unloaded", "Stock B | Echo absent, door closed"),
        panel("stock_closed_loaded", "Stock B | Echo resident, door closed"),
        panel("stock_open_unloaded", "Stock B | Echo absent, door open"),
        panel("stock_open_loaded", "Stock B | Echo resident, door open"),
        panel("echo_AB", "Echo A | AB"),
        panel("stock_AB", "Stock B | AB"),
        panel("echo_BA", "Echo A | BA"),
        panel("stock_BA", "Stock B | BA"),
        panel("echo_warm_AB", "Echo A | Warm Echo, AB"),
        panel("stock_warm_AB", "Stock B | Warm Echo, AB"),
        panel("echo_warm_BA", "Echo A | Warm Echo, BA"),
        panel("stock_warm_BA", "Stock B | Warm Echo, BA"),
    ], columns=4)
    view_list = [
        ("echo_AB", "Echo A | Ground-level view"),
        ("echo_closed", "Echo A | Door closed"),
        ("echo_elevated_5m5", "Echo A | Overlook surface +5.5 m"),
        ("echo_roof_inside_control_on", "Echo A | Roof, witness enabled"),
        ("echo_roof_inside_control_off", "Echo A | Roof, witness disabled"),
        ("echo_roof_outside_control_visible", "Exterior diagnostic | Witness visible"),
    ]
    if "echo_max_jump_orbit" in records:
        view_list.insert(3, ("echo_max_jump_orbit", "PLAYER_master | Max jump and orbit"))
    sheet("02_envelope_contact.png", "B1   Shell, elevation and roof witness",
          [panel(key, title) for key, title in view_list])
    panel_comparisons()


def walkthrough(ffmpeg):
    poses = read_csv(HERE / "walk_pose.csv")
    samples, panel_rows, files = [], [], []
    previous = None
    for pose in poses:
        index = int(pose["frame"])
        file = FRAMES / f"f{index:05}.png"
        files.append(file)
        r, g, b, y = color(open_rgb(file))
        delta = abs(y - previous) if previous is not None else 0
        previous = y
        samples.append((index, pose["time_s"], pose["stage"], pose["player_z"], pose["camera_z"],
                        pose["camera_room"], *(round(value, 4) for value in (r, g, b, y, delta))))
    write_csv("walk_luma.csv", ("frame", "time_s", "stage", "player_z", "camera_z", "camera_room",
                              "mean_r", "mean_g", "mean_b", "mean_luma", "abs_adjacent_luma"), samples)
    for rows, direction in (([row for row in poses if int(row["stage"]) < 2], "Into Echo"),
                            ([row for row in poses if int(row["stage"]) >= 6], "Back into stock")):
        for z in (-2.0, 0.0, 2.0)[::1 if direction == "Into Echo" else -1]:
            pose = min(rows, key=lambda row: abs(float(row["player_z"]) - z))
            index = int(pose["frame"])
            panel_rows.append((files[index], direction,
                               f"Frame {index:03d} | player Z {float(pose['player_z']):+.2f} m"))
    sheet("03_doorway_contact.png", "B1   PLAYER_master crossing the generated doorway", panel_rows)
    subprocess.run([ffmpeg, "-y", "-loglevel", "error", "-framerate", "24", "-i", str(FRAMES / "f%05d.png"),
                    "-frames:v", str(len(files)), "-c:v", "libx264", "-pix_fmt", "yuv420p",
                    "-movflags", "+faststart", str(HERE / "doorway_walk.mp4")], check=True)
    with zipfile.ZipFile(HERE / "doorway_frames.zip", "w", allowZip64=True) as archive:
        for path in files:
            archive.write(path, path.name)
    worst = max(samples, key=lambda row: row[-1])
    print(f"Walk {len(files)} frames, adjacent mean luma max {worst[-1]}/255 on frame {worst[0]}")


def placement():
    before = read_csv(HERE / "placement_legacy_before.csv")
    after = read_csv(HERE / "placement_legacy_after.csv")
    mapped = {(row["level"], row["seed"]): row["hash"] for row in before}
    matches = sum(mapped.get((row["level"], row["seed"])) == row["hash"] for row in after)
    print(f"Legacy hashes {matches}/{len(before)}")
    write_csv("legacy_hash_comparison.csv", ("before_layouts", "after_layouts", "identical"),
              [(len(before), len(after), matches)])
    output = []
    for lane in ["legacy_after", "echo80", "echo95"]:
        data = read_csv(HERE / f"placement_{lane}.csv")
        audit = {(row["level"], row["seed"]): row for row in read_csv(HERE / f"floors_{lane}.csv")}
        for level in ("1", "2", "3"):
            group = [row for row in data if row["level"] == level]
            checked = [audit[(level, row["seed"])] for row in group]
            values = [float(row["generate_ms"]) for row in group]
            paths = [int(row["main_edges"]) for row in group if row["missing_end"] == "False"]
            output.append((lane, level, len(group), sum(int(r["echo_count"]) > 0 for r in group),
                           sum(r["missing_end"] == "True" for r in group), sum(r["truncated"] == "True" for r in group),
                           min(paths), round(statistics.mean(paths), 4), max(paths),
                           sum(int(r["overlapsConnected"]) + int(r["overlapsOther"]) > 0 for r in checked),
                           sum(int(r["badSockets"]) > 0 for r in checked), sum(int(r["wallHoles"]) > 0 for r in checked),
                           sum(r["reachable"] != "True" for r in checked), round(statistics.median(values), 3),
                           round(sorted(values)[math.ceil(.95 * len(values)) - 1], 3)))
    write_csv("placement_summary.csv",
              ("lane", "level", "seeds", "echo_floors", "missing_end", "truncated", "main_min_edges",
               "main_mean_edges", "main_max_edges", "v9_overlap_floors", "v9_bad_socket_floors",
               "v9_wall_hole_floors", "v9_unreachable_floors", "gen_median_ms", "gen_p95_ms"), output)


if __name__ == "__main__":
    if len(sys.argv) > 1 and sys.argv[1] == "placement":
        placement()
    else:
        panels()
        if len(sys.argv) > 1:
            walkthrough(sys.argv[1])
