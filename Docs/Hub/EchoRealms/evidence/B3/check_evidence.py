import csv
import json
import math
import re
from pathlib import Path


ROOT = Path(__file__).resolve().parent
METADATA = {"utc", "checkerHash"}


def read_csv(path):
    with path.open(encoding="utf-8-sig", newline="") as stream:
        return list(csv.DictReader(stream))


def read_report(path):
    report = json.loads(path.read_text(encoding="utf-8-sig"))
    return {name: value for name, value in report.items() if name not in METADATA}


def studio_rows(path):
    lines = path.read_text(encoding="utf-8").splitlines()
    parsed = [re.fullmatch(r"(Stop \d+|Blocked stop \d+) at \(([^)]+)\)(.*)", line) for line in lines]
    return [
        (match.group(1) + match.group(3), tuple(map(float, match.group(2).split(","))))
        if match else (line, None)
        for line, match in zip(lines, parsed)
    ]


def compare_studio(before, after):
    left = studio_rows(before)
    right = studio_rows(after)
    if not left or not right or not left[-1][0].startswith("PASS") or not right[-1][0].startswith("PASS"):
        return False, "The recorded Studio route did not finish in both runs"
    if [label for label, _ in left] != [label for label, _ in right]:
        return False, "Ordered route stops, prompts or traversal states changed"
    drift = max((math.dist(a, b) for (_, a), (_, b) in zip(left, right) if a and b), default=0)
    return drift <= 0.30, f"{len(left)} matching outcome rows, maximum stop position delta {drift:.3f} m"


def legacy():
    before = ROOT / "legacy_before"
    after = ROOT / "legacy_after"
    expected = {"floors_legacy.csv", "summary_legacy.csv", "studio_route.md", "studio_input.json"}
    expected.update(path.name for path in before.glob("dressing_*.json"))
    expected.update(f"unresolved_{index:02}.json" for index in range(1, 18))
    for name in sorted(expected):
        left, right = before / name, after / name
        if not left.is_file() or not right.is_file():
            yield name, "FAIL", "Missing before or after artifact"
            continue
        if name == "studio_route.md":
            matched, detail = compare_studio(left, right)
        elif name.endswith(".json") and name != "studio_input.json":
            matched = read_report(left) == read_report(right)
            detail = f"Semantic JSON comparison excluding {', '.join(sorted(METADATA))}"
            if name.startswith("dressing_"):
                props = Path(name).with_suffix(".props.txt")
                left_props, right_props = before / props, after / props
                matched = matched and left_props.is_file() and right_props.is_file() and left_props.read_bytes() == right_props.read_bytes()
                detail += " plus exact props table"
        else:
            matched = left.read_bytes() == right.read_bytes()
            detail = "Exact file comparison"
        yield name, "PASS" if matched else "FAIL", detail
    for label, folder in (("before", before), ("after", after)):
        complete = (folder / "completed.md").is_file() and len(list(folder.glob("dressing_*.json"))) == 4
        yield f"{label} coverage", "PASS" if complete else "FAIL", "All four DressingAudit candidates and static sweep completion"


def controls():
    required = {
        "socket_alignment_collar_flatness", "footprint_vertical_bounds", "terrain_collision_continuity",
        "controller_slope", "natural_object_grounding", "organic_overlap_zfight",
        "vegetation_clear_width_headroom", "stairs_ramps_bridges_destination", "water_bed_and_exits",
        "habitat_spawn_ground", "boundary_capsule_jump_containment", "roof_backdrop_id_sweep",
        "route_camera_clipping", "two_room_lighting_isolation", "interaction_visible_response",
        "deterministic_bake_hash", "unresolved_route_bypass",
    }
    results = {}
    for filename in ("edit_checks.csv", "play_checks.csv"):
        if not (ROOT / filename).is_file():
            continue
        for row in read_csv(ROOT / filename):
            results.setdefault(row["check"], []).append(row)
    for check in sorted(required | results.keys()):
        rows = results.get(check, [])
        coverage = {row["expected"] for row in rows}
        matched = coverage == {"PASS", "FAIL"} and all(
            row["expected"] == row["status"] and int(row["samples"]) > 0
            and float(row["milliseconds"]) > 0 for row in rows
        )
        details = "; ".join(
            f'{row["control"]} {row["status"]} ({row["milliseconds"]} ms)' for row in rows
        )
        yield check, "PASS" if matched else "FAIL", details or "No run evidence"


def write(name, heading, rows):
    with (ROOT / name).open("w", encoding="utf-8", newline="") as stream:
        writer = csv.writer(stream)
        writer.writerow((heading, "status", "detail"))
        writer.writerows(rows)


def delivery():
    dispatch = ROOT / "dispatch"
    world = dispatch / "echo_fixture.csv"
    if world.is_file():
        rows = read_csv(world)
        checks = {"socket_alignment_collar_flatness", "footprint_vertical_bounds", "boundary_capsule_jump_containment"}
        world_pass = len({row["seed"] for row in rows}) == 3 and {row["check"] for row in rows} == checks and all(
            row["status"] == "PASS" for row in rows
        )
    else:
        world_pass = False
    yield "mixed WorldGen dispatch", "PASS" if world_pass else "FAIL", "Three generated floors exercised the Echo checks"
    dressing = dispatch / "dressing.json"
    routes = [dispatch / f"route_{tag}.json" for tag in ("reference", "bypass")]
    for label, paths, expected in (
        ("DressingAudit dispatch", [dressing], ["PASS"]),
        ("UnresolvedRouteCheck dispatch", routes, ["PASS", "FAIL"]),
    ):
        actual = [read_report(path)["status"] if path.is_file() else "missing" for path in paths]
        yield label, "PASS" if actual == expected else "FAIL", "/".join(actual)
    studio = dispatch / "studio_v01-route-check.md"
    runtime = dispatch / "studio_v01-echo-play.csv"
    actual = read_csv(runtime) if runtime.is_file() else []
    outcomes = studio.read_text(encoding="utf-8").splitlines() if studio.is_file() else []
    studio_pass = outcomes and outcomes[-1].startswith("PASS") and (
        {row["check"] for row in actual} == {"play_route_camera_clipping", "interaction_visible_response"}
        and all(row["status"] == "PASS" for row in actual)
    )
    yield "StudioRouteCheck dispatch", "PASS" if studio_pass else "FAIL", "Playable controller route and runtime presentation table"
    state_path = ROOT / "editor_state.csv"
    state = {row["metric"]: row["value"] for row in read_csv(state_path)} if state_path.is_file() else {}
    expected_state = {
        "is_playing": "False", "is_changing_play_mode": "False", "script_compilation_failed": "False",
        "console_error_count": "0", "lock": "owner: none",
    }
    clean = all(state.get(key) == value for key, value in expected_state.items())
    yield "Unity closeout", "PASS" if clean else "FAIL", "Edit mode, no compilation or Console errors, write lock released"


if __name__ == "__main__":
    control_rows = list(controls())
    legacy_rows = list(legacy())
    delivery_rows = list(delivery())
    write("checks.csv", "check", control_rows)
    write("legacy_compare.csv", "table", legacy_rows)
    write("dispatch_compare.csv", "entry_point", delivery_rows)
    raise SystemExit(any(row[1] == "FAIL" for row in control_rows + legacy_rows + delivery_rows))
