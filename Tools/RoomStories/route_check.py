"""Run the unresolved search using Studio's existing request/reply transport.

python Tools/RoomStories/route_check.py JOB vNN
Intent: Library/RoomStudio/JOB/vNN-route-intent.json
Reports: Library/RoomStudio/JOB/vNN-unresolved-route.{json,md}
"""
import argparse
import importlib.util
import json
import os
from pathlib import Path
import re

ROOT = Path(__file__).resolve().parents[2]

def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("job")
    parser.add_argument("version")
    args = parser.parse_args()
    if not re.fullmatch(r"[a-f0-9]{32}", args.job) or not re.fullmatch(r"v\d{2,4}", args.version):
        parser.error("Expected Studio JOB and vNN")
    spec = importlib.util.spec_from_file_location("studio_client", ROOT / ".agents/skills/ai-room-studio/scripts/room_studio.py")
    studio = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(studio)
    os.chdir(ROOT)
    result = studio.unity(studio.JOBS / args.job, "unresolved-route", version=args.version, timeout=900)
    print(json.dumps(result, indent=2))
    return 0 if result.get("passed") else 1

if __name__ == "__main__":
    raise SystemExit(main())
