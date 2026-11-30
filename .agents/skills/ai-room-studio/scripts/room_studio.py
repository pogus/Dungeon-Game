"""Room Studio runner and tool client."""
import argparse
import json
import os
from pathlib import Path, PurePosixPath
import re
import shutil
import socket
import subprocess
import tarfile
import time
import traceback
import uuid
from contextlib import contextmanager
import msvcrt

ROOT = Path(__file__).resolve().parents[4]
JOBS = ROOT / "Library/RoomStudio"
DRAFTS = ROOT / "Assets/_Game/Rooms/StudioDrafts"
CARDS = Path(os.environ.get("ROOM_STUDIO_CARDS", "D:/GameAssets/catalog/cards"))
USER = Path(os.environ.get("USERPROFILE") or Path.home())
BLENDER_DEFAULT = r"C:\Program Files\Blender Foundation\Blender 5.2\blender.exe"


def write(path, value):
    tmp = path.with_name(path.name + "." + uuid.uuid4().hex + ".tmp")
    try:
        tmp.write_text(json.dumps(value, indent=2, ensure_ascii=False), encoding="utf-8")
        until = time.monotonic() + 5
        while True:
            try:
                os.replace(tmp, path)
                break
            except PermissionError:
                if time.monotonic() >= until:
                    raise
                time.sleep(.05)
    finally:
        tmp.unlink(missing_ok=True)


def read(path):
    return Path(path).read_text(encoding="utf-8-sig")


def load(path):
    return json.loads(read(path))


def unity(folder, op, *, timeout=240, **kwargs):
    token = uuid.uuid4().hex
    request = folder / (token + ".request.json")
    reply = folder / (token + ".reply.json")
    write(request, {"op": op, **kwargs})
    try:
        until = time.monotonic() + timeout
        while not reply.exists():
            if time.monotonic() >= until:
                raise RuntimeError(f"Unity {op} timed out. Open this project in Edit Mode.")
            time.sleep(.25)
        result = load(reply)
        if not result["ok"]:
            raise RuntimeError(f"Unity {op}: {result.get('message')}")
        return result
    finally:
        request.unlink(missing_ok=True)
        reply.unlink(missing_ok=True)


@contextmanager
def status_lock(folder):
    with (folder / "tools.lock").open("a+b") as lock:
        lock.seek(0)
        msvcrt.locking(lock.fileno(), msvcrt.LK_LOCK, 1)
        try:
            yield
        finally:
            lock.seek(0)
            msvcrt.locking(lock.fileno(), msvcrt.LK_UNLCK, 1)


def status(folder, tool, detail, verified=True, recovered=None):
    path = folder / "tools.json"
    with status_lock(folder):
        previous = load(path)["tools"] if path.exists() else []
        write(path, {"tools": [i for i in previous if i["name"] not in (tool, recovered)] +
                  [{"name": tool, "detail": detail, "verified": verified}]})


def search(query, pack=""):
    if not CARDS.is_dir():
        raise RuntimeError(f"Asset catalog not found: {CARDS}")
    words = re.findall(r"\w+", query.lower().replace("_", " "))
    if not words:
        raise ValueError("Enter a catalog search term.")
    results = []
    for file in CARDS.glob("*.json"):
        if pack.lower() not in file.stem.lower():
            continue
        card = load(file)
        for asset in card.get("assets", []):
            description = " ".join(str(asset.get(k, "")) for k in ("name", "cat", "look", "tags", "kit")).lower()
            if not all(word in description for word in words):
                continue
            thumb = CARDS.parent / asset.get("thumb", "")
            entry = {k: asset.get(k) for k in ("name", "id", "cat", "size_m", "role", "look", "qa")}
            entry.update(style=card.get("style_family"), thumb=str(thumb) if thumb.is_file() else "")
            results.append(entry)
    return sorted(results, key=lambda a: (-sum(w in a["name"].lower() for w in words), a["name"]))[:25]


def select(folder, asset_id, allow_import=False):
    pack, guid = asset_id.split("|", 1)
    if Path(pack).name != pack or not re.fullmatch(r"[0-9a-f]{32}", guid):
        raise ValueError("Use an exact asset ID from the catalog.")
    card = load(CARDS / (pack + ".json"))
    item = next((a for a in card["assets"] if a["id"] == asset_id), None)
    if item is None:
        raise ValueError("Unknown catalog asset ID.")
    result = unity(folder, "resolve", name=item["name"], guid=guid)
    if not result.get("asset") and allow_import:
        import_asset(folder, card, guid)
        result = unity(folder, "resolve", name=item["name"], guid=guid)
        if not result.get("asset"):
            raise RuntimeError("Unity could not resolve the selected import.")
    return result


def import_asset(folder, card, guid):
    target = DRAFTS / folder.name / "LibraryAssets"
    references = re.compile(rb"guid:\s*([0-9a-f]{32})")
    existing = {m[1].decode() for p in (ROOT / "Assets").rglob("*.meta")
                if (m := references.search(p.read_bytes()))}
    stage = folder / ("import-" + uuid.uuid4().hex)
    try:
        for package in card["packages"]:
            with tarfile.open(package, "r:gz") as tar:
                members = {}
                for member in tar:
                    parts = member.name.strip("./").split("/")
                    if len(parts) == 2 and member.isfile():
                        members.setdefault(parts[0], {})[parts[1]] = member
                if guid not in members:
                    continue
                pending, visited = [guid], set()
                while pending:
                    current = pending.pop()
                    if current in visited or current in existing:
                        continue
                    visited.add(current)
                    bundle = members[current]
                    if not all(k in bundle for k in ("asset", "asset.meta", "pathname")):
                        continue
                    original = PurePosixPath(tar.extractfile(bundle["pathname"]).read().decode().strip())
                    if not original.parts or original.parts[0] != "Assets" or ".." in original.parts:
                        raise ValueError(f"Unexpected catalog pathname {original}")
                    rel = Path(*original.parts[1:])
                    if rel.suffix.lower() in {".cs", ".dll", ".exe", ".asmdef", ".asmref", ".unity"}:
                        raise ValueError(f"Catalog selection requires a script, plugin or scene: {rel}")
                    output = stage / rel
                    if not output.resolve().is_relative_to(stage.resolve()):
                        raise ValueError(f"Catalog pathname escapes the import directory: {original}")
                    output.parent.mkdir(parents=True, exist_ok=True)
                    blob = tar.extractfile(bundle["asset"]).read()
                    meta = tar.extractfile(bundle["asset.meta"]).read()
                    output.write_bytes(blob)
                    Path(str(output) + ".meta").write_bytes(meta)
                    for payload in (blob if blob.startswith(b"%YAML") else b"", meta):
                        pending.extend(g.decode() for g in references.findall(payload) if g.decode() in members)
                if not stage.exists():
                    raise RuntimeError("Selection produced no importable files.")
                files = [p for p in stage.rglob("*") if p.is_file()]
                for p in files:
                    dest = target / p.relative_to(stage)
                    if dest.exists() and dest.read_bytes() != p.read_bytes():
                        raise RuntimeError(f"Import conflicts with job asset {dest.name}")
                for p in sorted(files, key=lambda p: p.suffix != ".meta"):
                    dest = target / p.relative_to(stage)
                    dest.parent.mkdir(parents=True, exist_ok=True)
                    if not dest.exists():
                        shutil.move(p, dest)
                return
        raise RuntimeError("Catalog GUID was absent from the listed packages.")
    finally:
        if stage.exists():
            shutil.rmtree(stage)


def blender_call(command, **params):
    port = int(os.environ.get("ROOM_STUDIO_BLENDER_PORT", "9876"))
    with socket.create_connection(("127.0.0.1", port), timeout=2) as connection:
        connection.settimeout(10 if command == "get_scene_info" else 90)
        connection.sendall(json.dumps({"type": command, "params": params}).encode())
        data = bytearray()
        while True:
            chunk = connection.recv(65536)
            if not chunk:
                raise RuntimeError("Blender closed the MCP connection.")
            data.extend(chunk)
            try:
                reply = json.loads(data)
            except (ValueError, UnicodeDecodeError):
                continue
            if reply.get("status") != "success":
                raise RuntimeError(reply.get("message", str(reply)))
            return reply.get("result")


def blender_ready():
    try:
        return blender_call("get_scene_info")
    except (OSError, RuntimeError):
        pass
    tasks = subprocess.run(["tasklist.exe", "/FI", "IMAGENAME eq blender.exe", "/FO", "CSV", "/NH"],
                           capture_output=True, text=True, check=True)
    if '"blender.exe"' not in tasks.stdout.lower():
        exe = Path(os.environ.get("ROOM_STUDIO_BLENDER", BLENDER_DEFAULT))
        if not exe.is_file():
            raise RuntimeError(f"Blender executable not found: {exe}. Set ROOM_STUDIO_BLENDER.")
        subprocess.Popen([str(exe)], cwd=ROOT, creationflags=subprocess.CREATE_NO_WINDOW)
    until = time.monotonic() + 40
    while time.monotonic() < until:
        try:
            return blender_call("get_scene_info")
        except (OSError, RuntimeError):
            time.sleep(1)
    raise RuntimeError("Blender scene query failed. Enable Blender MCP in Preferences, then open the Blender MCP tab in the 3D View sidebar and click Connect to MCP server.")


def blender_mesh(folder, script, name):
    if not re.fullmatch(r"[A-Za-z0-9_-]+", name):
        raise ValueError("Use an alphanumeric mesh filename.")
    blender_ready()
    output = DRAFTS / folder.name / "Models" / (name + ".fbx")
    output.parent.mkdir(parents=True, exist_ok=True)
    if output.exists():
        raise RuntimeError("Use a new mesh name to preserve earlier candidates.")
    code = f"""
import bpy
previous = bpy.context.window.scene
scratch = bpy.data.scenes.new('Room Studio temporary export')
bpy.context.window.scene = scratch
old_meshes = set(bpy.data.meshes)
try:
    exec({script!r}, {{'bpy': bpy}})
    for obj in scratch.objects:
        obj.select_set(obj.type == 'MESH')
    if not any(o.type == 'MESH' for o in scratch.objects):
        raise RuntimeError('Script produced no mesh in the Studio scene')
    bpy.ops.export_scene.fbx(filepath={str(output)!r}, use_selection=True, object_types={{'MESH'}}, bake_anim=False)
finally:
    bpy.context.window.scene = previous
    for obj in list(scratch.objects):
        bpy.data.objects.remove(obj, do_unlink=True)
    bpy.data.scenes.remove(scratch)
    for mesh in set(bpy.data.meshes) - old_meshes:
        if not mesh.users:
            bpy.data.meshes.remove(mesh)
"""
    result = blender_call("execute_code", code=code)
    if not output.is_file():
        raise RuntimeError(f"Blender MCP did not export {name}: {result}")
    return output.relative_to(ROOT).as_posix()


def codex_executable():
    override = os.environ.get("ROOM_STUDIO_CODEX") or shutil.which("codex.exe")
    if override:
        return Path(override)
    npm = USER / "AppData/Roaming/npm/node_modules/@openai/codex"
    matches = list(npm.glob("node_modules/@openai/codex-win32-*/vendor/*/bin/codex.exe"))
    if not matches:
        raise RuntimeError("Local Codex executable missing. Set ROOM_STUDIO_CODEX to codex.exe.")
    return matches[0]


def check_readiness(folder):
    tools = []

    def record(name, detail, verified):
        tools.append({"name": name, "detail": detail, "verified": verified})

    try:
        unity(folder, "inspect", timeout=8)
        record("Unity", "The editor bridge responded in Edit Mode.", True)
        record("Room Creator", "The Studio bridge has the Room Creator code loaded.", True)
    except (OSError, RuntimeError) as error:
        record("Unity", str(error), False)
        record("Room Creator", "Restore the Unity connection, then run the readiness check again.", False)

    try:
        card = next(CARDS.glob("*.json"), None)
        if card is None:
            raise RuntimeError(f"No catalog cards found in {CARDS}. Connect the catalog drive or set ROOM_STUDIO_CARDS.")
        load(card)["assets"]
        record("Asset catalog", "A local asset card could be read. Used for catalog lookups.", True)
    except (OSError, ValueError, KeyError, RuntimeError) as error:
        record("Asset catalog", str(error), False)

    try:
        blender_call("get_scene_info")
        record("Blender MCP", "The live Blender scene responded. Used when the room needs new meshes.", True)
    except (OSError, ValueError, RuntimeError):
        record("Blender MCP", "Optional for custom meshes. Open Blender, enable the Blender MCP add-on, "
               "then open its 3D View sidebar tab and click Connect to MCP server.", False)

    try:
        env = os.environ.copy()
        env.setdefault("CODEX_HOME", str(USER / ".codex"))
        result = subprocess.run([str(codex_executable()), "login", "status"], cwd=ROOT, env=env,
                                capture_output=True, timeout=10, creationflags=subprocess.CREATE_NO_WINDOW)
        if result.returncode:
            raise RuntimeError("Codex could not confirm sign-in. Run codex login, then check again.")
        record("Codex", "The CLI reported that it is signed in. Used for planning and review.", True)
    except (OSError, RuntimeError, subprocess.TimeoutExpired) as error:
        record("Codex", f"{error} Check the CLI installation and ROOM_STUDIO_CODEX setting.", False)

    write(folder / "readiness.json", {"tools": tools})


def codex(folder, stage, prompt, images=()):
    output = folder / (stage + ".answer.txt")
    output.unlink(missing_ok=True)
    args = [str(codex_executable()), "-a", "never", "exec", "--json", "--color", "never",
            "-C", str(ROOT), "--sandbox", "workspace-write" if stage.startswith("plan") else "read-only",
            "-o", str(output)]
    for image in images:
        if not Path(image).is_file():
            raise RuntimeError(f"Codex attachment missing: {image}")
        args += ["--image", str(image)]
    env = os.environ.copy()
    env.setdefault("CODEX_HOME", str(USER / ".codex"))
    log = folder / (stage + ".codex.log")
    with log.open("wb") as stream:
        result = subprocess.run(args + ["-"], input=prompt.encode(), stdout=stream, stderr=subprocess.STDOUT,
                                env=env, cwd=ROOT, timeout=900)
    if result.returncode or not output.exists():
        tail = "\n".join(log.read_text(encoding="utf-8", errors="replace").splitlines()[-7:])
        raise RuntimeError(f"Codex {stage} failed ({result.returncode}). {tail}")
    status(folder, "Codex", f"{stage} completed with {len(images)} attached images")
    return read(output).strip()


def answer_json(answer):
    if answer.startswith(chr(96) * 3):
        answer = "\n".join(answer.splitlines()[1:-1])
    return json.loads(answer)


def progress(job, folder, stage):
    job["stage"] = stage
    write(folder / "job.json", job)


def next_version(folder, job):
    versions = [job.get("lastVersion", 0)]
    versions.extend(int(candidate["version"][1:]) for candidate in job.get("candidates", []))
    versions.extend(int(match[1]) for path in folder.glob("v*-plan.json")
                    if (match := re.fullmatch(r"v([0-9]+)-plan\.json", path.name)))
    job["lastVersion"] = max(versions) + 1
    return f'v{job["lastVersion"]:02d}'


def keep_comparison_views(previous, proposed):
    proposed_by_name = {view["name"]: view for view in proposed}
    comparison = []
    for view in previous:
        updated = proposed_by_name.pop(view["name"], view)
        state = updated.get("resolvedActions", [])
        comparison.append({**view, "resolvedActions": state})
    return comparison + list(proposed_by_name.values())


def validate_design_intent(plan):
    intent = plan.get("designIntent", {})
    if intent.get("interactionRole") not in {"required", "optional", "none"}:
        raise ValueError("Design intent needs a required, optional, or none interaction role.")
    for key in ("formerUse", "arrivalPayoff", "circulation"):
        if not isinstance(intent.get(key), str) or not intent[key].strip():
            raise ValueError(f"Design intent needs {key}.")
    checks = intent.get("playChecks")
    if not isinstance(checks, list) or not checks or not all(isinstance(check, str) and check.strip() for check in checks):
        raise ValueError("Design intent needs a list of specific play checks.")


def run(folder):
    path = folder / "job.json"
    job = load(path)
    skill = read(ROOT / ".agents/skills/ai-room-studio/SKILL.md")
    contract = read(ROOT / ".agents/skills/ai-room-studio/references/tools.md")
    design = read(ROOT / ".agents/skills/ai-room-studio/references/room-design.md")
    job["error"] = ""
    source = {"guid": job["sourceRoomGuid"], "source": job.get("originalDefinition") or ""} if job.get("sourceRoomGuid") else {}
    existing = unity(folder, "describe-room", **source) if source else None
    brief = job.get("pendingBrief") or job["brief"]
    automatic = False
    while True:
        candidates = job.setdefault("candidates", [])
        prior = next((c for c in candidates if c["version"] == job.get("baseVersion")), None)
        pending = job.get("pendingVersion") or next_version(folder, job)
        job["pendingVersion"] = pending
        job["pendingBrief"] = brief
        plan_path = folder / (pending + "-plan.json")
        candidate = next((c for c in candidates if c["version"] == pending), None)
        if not plan_path.exists():
            progress(job, folder, f"Planning {pending}")
            context = {"brief": brief, "notes": job.get("notes"), "revisionNotes": job.get("revisionNotes"),
                       "surfaceThemeLevel": job.get("themeLevel", 0) or (0 if source else 1)}
            if existing:
                context["existingRoom"] = {key: existing[key] for key in ("message", "width", "depth", "height", "existingObjects")}
            if prior:
                context.update(previousPlan=load(prior["planPath"]), previousVisualReview=prior.get("visual"),
                               previousTechnical=prior.get("technical"), previousBrief=prior.get("brief"),
                               traversalObservations=prior.get("traversal"))
                report = folder / (prior["version"] + "-traversal.txt")
                if report.is_file():
                    context["playTestReport"] = read(report)
                route_report = folder / (prior["version"] + "-route-check.txt")
                if route_report.is_file():
                    context["routeCheckReport"] = read(route_report)
            prompt = (f"{skill}\n{contract}\n{design}\nJob ID: {folder.name}. Return only complete plan JSON.\n"
                      "Treat the current brief as authoritative. Use the previous plan as context and return the complete updated design.\n"
                      f"{json.dumps(context, ensure_ascii=False)}")
            images = list(job.get("references", [])) + (prior.get("renders", []) if prior else [])
            plan = answer_json(codex(folder, "plan-" + pending, prompt, images))
            if automatic and prior and context["previousPlan"].get("views"):
                plan["views"] = keep_comparison_views(context["previousPlan"]["views"], plan.get("views", []))
            if existing:
                instruction = plan.get("resizeInstruction")
                if not instruction or instruction.casefold() not in brief.casefold():
                    plan["resizeInstruction"] = ""
                    plan.update({axis: existing[axis] for axis in ("width", "depth", "height")})
            if not plan.get("views"):
                raise ValueError("Plan needs at least one explicit gameplay camera.")
            validate_design_intent(plan)
            write(plan_path, plan)
        plan = load(plan_path)
        if candidate is None:
            progress(job, folder, f"Building {pending} in Unity")
            result = unity(folder, "build", version=pending, plan=plan, brief=brief,
                           themeLevel=job.get("themeLevel", 0), **source)
            status(folder, "Room Creator", result["message"])
            candidate = {"version": pending, "prefab": result["prefab"], "definition": result["definition"],
                         "planPath": str(plan_path), "brief": brief, "renders": [], "visual": "", "technical": ""}
            if intent := plan.get("designIntent"):
                candidate["requiresPlayReview"] = True
                candidate["playChecks"] = intent["playChecks"]
            candidates.append(candidate)
            write(path, job)
        if not candidate["renders"]:
            progress(job, folder, f"Capturing {pending} in Unity")
            candidate["renders"] = unity(folder, "capture", version=pending, plan=plan)["renders"]
            status(folder, "Unity", "Candidate captured in the running editor")
            write(path, job)
        if not candidate["visual"]:
            progress(job, folder, f"Reviewing {pending} in a fresh Codex session")
            review = answer_json(codex(folder, "review-" + pending,
                f"{skill}\n{design}\nReview the attached Unity pixels against this brief and plan: {brief}\n"
                f"{json.dumps(plan, ensure_ascii=False)}\n"
                "Judge the architecture and room-scale composition first. Examine the sequence of spaces, the purpose and payoff, "
                "whether the mechanic actually changes the route, and whether large parts still resemble a sparse blockout. "
                "Identify visibly plausible slips around, above or below required obstacles and optional detours without a worthwhile payoff. "
                "Treat play-only claims as checks to run, and flag evident design faults for revision. "
                "Inspect unwanted clipping, visible mesh intersections, overlapping surfaces and corridor clearance in every view. "
                "Distinguish intentional joins from defects and flag visible defects for revision. "
                "Return only JSON with needsRevision (boolean), findings (string), and changes (string).",
                candidate["renders"]))
            candidate["visual"] = review["findings"] + "\n" + review["changes"]
            candidate["needsRevision"] = review["needsRevision"]
            write(path, job)
        if not candidate["technical"]:
            progress(job, folder, f"Validating {pending}")
            checks = unity(folder, "validate", version=pending)
            candidate.update(technical=checks["technical"], passed=checks["passed"])
        job["pendingVersion"] = ""
        job["pendingBrief"] = ""
        job["baseVersion"] = pending
        retry = candidate["needsRevision"] or not candidate["passed"]
        if retry and job["revisionBudget"] > 0:
            job["revisionBudget"] -= 1
            automatic = True
            progress(job, folder, "Applying an additional revision")
        else:
            stage = "Saved with unresolved findings" if retry else "Candidate ready for play review"
            progress(job, folder, stage)
            return


def verify(folder, source):
    job = load(folder / "job.json")
    if job.get("candidates") or (DRAFTS / folder.name).exists():
        raise RuntimeError("Tool verification requires a fresh job.")
    (folder / "verification-only").touch()
    job["verificationOnly"] = True
    job["error"] = ""
    progress(job, folder, "Verification: inspecting running Unity")
    inspected = unity(folder, "inspect")
    status(folder, "Unity", inspected["message"])
    progress(job, folder, "Verification: asset lookup and Unity preview")
    match = next(a for a in search("torch 01", "Synty_SIMPLE_Temples") if a["name"] == "ST_Prop_Torch_01")
    status(folder, "Asset catalog", f"{match['id']} | {match['size_m']} metres")
    torch = select(folder, match["id"])["asset"]
    if not torch:
        raise RuntimeError("Existing Unity torch prefab did not resolve.")
    preview = unity(folder, "preview", asset=torch, name="torch")["renders"]
    progress(job, folder, "Verification: Blender scene query and mesh export")
    model = blender_mesh(folder, "bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1, radius=.35)", "verification-mesh")
    status(folder, "Blender MCP", "Scene query and disposable FBX export succeeded")
    version = "v01"
    plan = {"title": "Studio Tool Verification", "pieces": [
        {"kind": "prefab", "name": "Verification torch", "asset": torch, "position": {"x": -1, "y": 1.35, "z": 0}},
        {"kind": "prefab", "name": "Verification Blender mesh", "asset": model, "position": {"x": 1, "y": .65, "z": 0}},
    ]}
    if Path(source).stem == "Veilroot_Room_Def":
        plan["pieces"][0]["position"] = {"x": 1.2, "y": -.9, "z": -12}
        plan["pieces"][1]["position"] = {"x": -.8, "y": -.85, "z": -12}
        plan["views"] = [
            {"name": "south-approach", "eye": {"x": 0, "y": .12, "z": -15.2},
             "target": {"x": 0, "y": .35, "z": -5}, "fov": 66},
            {"name": "placed-assets", "eye": {"x": .4, "y": .05, "z": -14.7},
             "target": {"x": .1, "y": -.8, "z": -12}, "fov": 57},
        ]
    progress(job, folder, "Verification: building an isolated copy through Room Creator")
    candidate = unity(folder, "build", version=version, plan=plan, source=source)
    status(folder, "Room Creator", candidate["message"])
    progress(job, folder, "Verification: Unity capture and floor audit")
    renders = unity(folder, "capture", version=version, plan=plan)["renders"]
    checks = unity(folder, "validate", version=version)
    plan_path = folder / "v01-plan.json"
    write(plan_path, plan)
    job["candidates"] = [dict(candidate, version=version, planPath=str(plan_path),
                              renders=renders + preview, technical=checks["technical"], passed=checks["passed"], visual="")]
    status(folder, "Blender MCP", "Scene queried, mesh exported, imported and placed in the Unity copy")
    progress(job, folder, "Verification: sending Unity pixels to Codex")
    try:
        job["candidates"][0]["visual"] = codex(folder, "verification-review",
            "Describe two visible details in each attached Unity image, in their order. The last image is the torch "
            "asset preview. If one is blank say so. This is a tool check. Do not generate or edit content.", renders + preview)
    except Exception as error:
        status(folder, "Codex", str(error), False)
        raise
    progress(job, folder, "Verification complete")


def verify_agent(folder):
    job = load(folder / "job.json")
    job["error"] = ""
    receipt = folder / "unity-inspect.json"
    receipt.unlink(missing_ok=True)
    progress(job, folder, "Verification: invoking the planner tool configuration")
    script = ROOT / ".agents/skills/ai-room-studio/scripts/room_studio.py"
    prompt = (f'Run this exact tool without editing any files: python "{script}" inspect {folder.name}\n'
              "Report the loaded scene path and one visible detail in the attached reference. "
              "This is a tool check only. Do not plan or generate a room.")
    result = codex(folder, "plan-tool-check", prompt, job.get("references", []))
    if not receipt.exists():
        status(folder, "Codex", "The planner could not call the Unity inspection tool.", False)
        raise RuntimeError("Planner did not complete a live Unity inspection: " + result)
    job["agentToolCheck"] = result
    progress(job, folder, "Planner tool check complete")


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("action", choices=["run", "verify", "verify-agent", "readiness", "inspect", "search", "select", "preview", "blender"])
    parser.add_argument("job")
    parser.add_argument("value", nargs="?", default="")
    parser.add_argument("--pack", default="")
    parser.add_argument("--import-selected", action="store_true")
    parser.add_argument("--name", default="mesh")
    args = parser.parse_args()
    if not re.fullmatch(r"[a-f0-9]{32}", args.job):
        parser.error("Expected the Studio job ID.")
    os.chdir(ROOT)
    folder = JOBS / args.job
    folder.mkdir(parents=True, exist_ok=True)
    try:
        if args.action == "run":
            run(folder)
        elif args.action == "readiness":
            check_readiness(folder)
        elif args.action == "verify":
            try:
                verify(folder, args.value)
            finally:
                if (folder / "verification-only").exists():
                    unity(folder, "cleanup-verification")
        elif args.action == "verify-agent":
            verify_agent(folder)
        elif args.action == "inspect":
            result = unity(folder, "inspect")
            write(folder / "unity-inspect.json", result)
            status(folder, "Unity", result["message"])
        elif args.action == "search":
            result = search(args.value, args.pack)
            status(folder, "Asset catalog", f"Search returned {len(result)} matches", recovered="search")
        elif args.action == "select":
            result = select(folder, args.value, args.import_selected)
        elif args.action == "preview":
            result = unity(folder, "preview", asset=args.value, name=args.name)
            status(folder, "preview", f"Rendered asset preview for {args.name or Path(args.value).stem}")
        else:
            script = Path(args.value).resolve()
            if not script.is_relative_to(folder):
                raise ValueError("Blender script must be inside this Studio job.")
            model = blender_mesh(folder, read(script), args.name)
            status(folder, "Blender MCP", "Scene query and FBX export succeeded")
            result = {"asset": model}
        if args.action not in {"run", "verify", "verify-agent", "readiness"}:
            print(json.dumps(result, ensure_ascii=False))
    except Exception as error:
        if args.action in {"run", "verify", "verify-agent"}:
            job = load(folder / "job.json")
            job["error"] = str(error)
            progress(job, folder, "Failed during " + job.get("stage", "startup"))
            (folder / "runner-error.log").write_text(traceback.format_exc(), encoding="utf-8")
        elif args.action != "readiness":
            status(folder, args.action, str(error), False)
        raise


if __name__ == "__main__":
    main()
