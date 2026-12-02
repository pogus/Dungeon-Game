"""Recheck the Studio integration outputs copied from Unity."""

import csv
import json
from pathlib import Path


ROOT = Path(__file__).resolve().parent


def rows(name):
    with (ROOT / name).open(encoding="utf-8-sig", newline="") as stream:
        return list(csv.DictReader(stream))


def same(name):
    return (ROOT / f"traditional_before_{name}.csv").read_bytes() == (
        ROOT / f"traditional_after_{name}.csv"
    ).read_bytes()


def verify():
    assert same("floors") and same("summary"), "Traditional floor tables changed"
    materials = rows("traditional_material_comparison.csv")[0]
    assert materials["ordered_bindings_match"] == "True", "Traditional material bindings changed"
    checks = rows("echo_checks.csv")
    assert len(checks) == 11 and all(row["status"] == "PASS" for row in checks), "Echo candidate checks"
    generated = rows("echo_generated_checks.csv")
    assert len(generated) == 9 and all(row["status"] == "PASS" for row in generated), "Generated Echo checks"
    route = rows("echo_route_checks.csv")
    assert len(route) == 6 and all(row["status"] == "PASS" for row in route), "Echo route checks"
    room = rows("studio_room_listing.csv")[0]
    assert room["discoverable_as_room_definition"] == "True", "Echo Room Definition listing"
    assert room["same_definition"] == "True" and room["test_pool_size"] == "1", "Isolated candidate pool"
    assert room["camera_profile"] == "CoolLook", "Ordered profile override"
    mask = rows("echo_mask.csv")
    assert mask and all(row["shell_pixels"] == "0" and row["void_pixels"] == "0" for row in mask), "Skyline"
    manifest = json.loads((ROOT / "echo_bake_manifest.json").read_text(encoding="utf-8-sig"))
    with (ROOT.parent / "B2" / "bakes.csv").open(newline="", encoding="utf-8-sig") as stream:
        expected = next(csv.DictReader(stream))["hash"]
    assert manifest["sha256"] == expected, "Studio bake differs from B2 fixture"
    print(f"PASS: {materials['before_slots']} material bindings, {len(generated)} floor checks, "
          f"{len(checks)} candidate checks, {len(mask)} skyline views, B2 manifest hash")


if __name__ == "__main__":
    verify()
