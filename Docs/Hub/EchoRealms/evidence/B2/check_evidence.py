"""Recheck the 80 m BakeFixture evidence after Edit mode closeout."""

import csv
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parent


def read(name):
    with (ROOT / f"{name}.csv").open(newline="", encoding="utf-8-sig") as file:
        return list(csv.DictReader(file))


def yes(row, name):
    return row[name].lower() == "true"


def metric(rows, name):
    return max(float(row[name]) for row in rows)


def main():
    checks = []

    def check(name, passed, evidence):
        checks.append((name, "PASS" if passed else "FAIL", evidence))

    bakes = read("bakes")
    control = read("hash_and_ground_controls")[0]
    cross = read("cross_rebake")[0]
    check("Independent deterministic bakes",
          len(bakes) == 2 and bakes[0]["hash"] == bakes[1]["hash"]
          and yes(cross, "exported_manifest_matches") and cross["saved_input_hash"] == bakes[1]["hash"]
          and yes(control, "bakes_match") and yes(control, "moved_instance_hash_changes"),
          "bakes.csv / cross_rebake.csv / hash_and_ground_controls.csv")

    seams = read("seams")
    missing = read("seam_negative_control")[0]
    check("Chunk boundaries and capsule collision",
          len(seams) == 24 and all(int(row["capsule_down_casts"]) == 280
                                  and int(row["capsule_cross_casts"]) == 40
                                  and int(row["paired_vertices"]) == 41 for row in seams)
          and all(metric(seams, key) == 0 for key in
                  ("max_border_delta_m", "max_normal_delta", "solid_support_gaps", "cross_obstructions"))
          and all(yes(missing, key) for key in missing),
          "seams.csv / seam_negative_control.csv")

    grade = read("path_grade")[0]
    collars = read("socket_collars")
    check("Route grade and flat socket collars",
          int(grade["triangles_in_route_core"]) > 0
          and int(grade["over_design_limit"]) == int(grade["over_controller_limit"]) == 0
          and yes(read("grade_negative_control")[0], "actual_mesh_rejected")
          and len(collars) == 2 and all(int(row["samples"]) == 81 and int(row["missing"]) == 0
                                        for row in collars)
          and metric(collars, "max_height_error_m") <= .001
          and metric(collars, "max_slope_deg") <= .1,
          "path_grade.csv / socket_collars.csv / grade_negative_control.csv")

    rules = read("scatter_rules")
    instances = read("scatter_instances")
    visible_margin = read("scatter_visible_margin")
    check("Scatter contact, placement filters and density",
          len(rules) == 2 and len(instances) == sum(int(r["placed"]) for r in rules)
          and len(instances) > 0 and all(yes(p, "within_rule") for p in instances)
          and len(visible_margin) == len(rules)
          and all(int(row["render_vertices"]) > 0 and int(row["inside_protected_path"]) == 0
                  for row in visible_margin)
          and yes(control, "raised_base_detected")
          and all(0 < int(r["placed"]) <= int(r["budget_count"])
                  and float(r["max_cell_density_per_m2"]) <= float(r["budget_per_m2"])
                  and max(float(r["max_gap_m"]), float(r["max_penetration_m"])) <= float(r["max_allowed_error_m"])
                  and float(r["max_primary_error_m"]) <= .001
                  and int(r["outside_rules"]) == 0 and yes(r, "instanced_or_lod_ready") for r in rules),
          "scatter_rules.csv / scatter_instances.csv / scatter_visible_margin.csv / hash_and_ground_controls.csv")

    water = read("water_shore")[0]
    check("Connected fitted shoreline and walk-out grade",
          int(water["triangles"]) > 0 and int(water["connected_components"]) == 1
          and int(water["missing_ground"]) == 0 and int(water["over_slope_samples"]) == 0
          and float(water["max_shore_above_ground_m"]) <= .002
          and float(water["max_shore_below_ground_m"]) <= .02
          and 0 < float(water["max_depth_m"]) <= .30,
          "water_shore.csv / walk_summary.csv")

    cave = read("cave_headroom")
    check("Solid fitted cave roof and headroom",
          len(cave) == 28 and all(all(yes(row, key) for key in
                                      ("floor_hit", "ceiling_hit", "outer_roof_hit", "headroom_pass"))
                                  for row in cave),
          "cave_headroom.csv")

    walk = read("walk_summary")[0]
    walk_setup = read("walk_setup")[0]
    trace = read("walk_pose")
    video = read("walk_video_luma")
    check("Real player round trip and consecutive frame luma",
          yes(walk, "passed") and walk_setup["manifest_hash"] == bakes[1]["hash"]
          and int(walk["stall_count"]) == int(walk["ungrounded_frames"]) == 0
          and int(walk["forward_wet_frames"]) > 0 and int(walk["return_wet_frames"]) > 0
          and int(walk["max_unity_frame_step"]) == 1
          and len(trace) == len(video) == int(walk["captured_frames"]) > 0
          and metric(trace, "abs_mean_luma_delta") < 20 and metric(video, "abs_mean_luma_delta") < 20
          and (ROOT / "player_walk.mp4").stat().st_size > 0,
          "walk_summary.csv / walk_pose.csv / player_walk.mp4 / walk_video_luma.csv")

    stems = ("01_overview_labelled", "02_stream_labelled", "03_cave_labelled")
    for stem in stems:
        with Image.open(ROOT / f"{stem}.png") as file:
            file.verify()
    check("Three labelled Play captures", True, " / ".join(f"{stem}.png" for stem in stems))

    geometry = {row["metric"]: int(row["value"]) for row in read("geometry_memory")}
    check("Bake time, geometry and memory recorded",
          all(float(row["generate_ms"]) > 0 for row in bakes) and float(bakes[1]["persist_ms"]) > 0
          and all(geometry[key] > 0 for key in
                  ("all_mesh_filter_triangles", "colliders", "mesh_runtime_bytes", "component_runtime_bytes")),
          "bakes.csv / geometry_memory.csv")

    close = {row["metric"]: row["value"] for row in read("editor_state")}
    scope = {row["check"]: row["value"] for row in read("scope")}
    check("Draft-only assets and protected scope",
          all(scope[key] == "0" for key in ("tracked_shipped_scene_diffs", "live_pool_or_catalog_diffs",
                                            "build_profile_and_scene_list_diffs", "shared_hub_water_and_grass_diffs"))
          and scope["shared_font_matches_index"] == "True",
          "scope.csv / commit_paths.txt")
    check("Editor stopped, zero Console errors and lock released",
          close["is_playing"] == close["is_changing_play_mode"] == "False"
          and close["script_compilation_failed"] == "False" and close["console_error_count"] == "0"
          and close["lock"] == "owner: none",
          "editor_state.csv")

    with (ROOT / "checks.csv").open("w", newline="", encoding="utf-8") as file:
        output = csv.writer(file)
        output.writerow(("check", "result", "evidence"))
        output.writerows(checks)
    return 0 if all(row[1] == "PASS" for row in checks) else 1


if __name__ == "__main__":
    raise SystemExit(main())
