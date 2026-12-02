using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Shirel.EchoRealms.Validation;

/// <summary>
/// Dressing Audit: static look-and-logic checks on a room prefab instantiated in an isolated scene.
/// 1 floating props, 2 overlap / z-fight, 3 door-like meshes away from sockets, 4 stairs/climbs to nowhere,
/// 5 actions whose resolve changes nothing visible within 0.5 s (or whose control prop never moves).
/// Any FAIL blocks Room Studio "ReadyToApply" (see RoomStudioWindow). It is a heuristic, not a play-test.
/// Entry points (reflection-friendly): RunForJob(job, version), RunPrefab(prefab, jsonOut, intentPath), RunStoryCandidates().
/// </summary>
public static class DressingAudit
{
    const string Script = "Assets/_Game/Scripts/Editor/Room/DressingAudit.cs";
    static readonly Vector3 Offset = new(0, -12000, 0);
    const float Contact = .05f;          // support / wall contact distance
    const float CoplanarDist = .002f;    // z-fight plane distance
    const float CoplanarMinArea = .0015f; // m^2 of overlapping same-facing faces
    const float PenetrationDepth = .03f;
    const float VolumeShare = .2f;
    const float StairReach = 3f;
    const float VisibleWithin = .5f;

    [Serializable] public class Finding
    {
        public string check, severity, a, b, detail;
        public Vector3 position;
    }
    [Serializable] public class Report
    {
        public int schema = 1;
        public string status, prefab, dependencyHash, checkerHash, intentPath, utc;
        public int renderers, props, floating, overlaps, doors, stairs, actions;
        public List<Finding> findings = new();
        public List<string> notes = new();
    }

    public static bool IsCurrentPass(string prefab, string reportPath)
    {
        try
        {
            if (!File.Exists(reportPath) || !AssetDatabase.LoadAssetAtPath<GameObject>(prefab)) return false;
            var r = JsonUtility.FromJson<Report>(File.ReadAllText(reportPath));
            return r != null && r.schema == 1 && r.status == "PASS" && r.prefab == prefab &&
                r.dependencyHash == AssetDatabase.GetAssetDependencyHash(prefab).ToString() && r.checkerHash == CheckerHash(prefab);
        }
        catch { return false; }
    }
    static string Hash(string path) => File.Exists(path) ? Hash128.Compute(File.ReadAllText(path)).ToString() : "";
    static string CheckerHash(string prefab) => Hash(Script) +
        (EchoValidation.IsEcho(AssetDatabase.LoadAssetAtPath<GameObject>(prefab)) ? EchoValidation.Revision(prefab) : "");

    public static string RunForJob(string job, string version)
    {
        string folder = Path.Combine(RoomStudioTools.Jobs, job);
        string prefab = RoomStudioTools.CandidateFolder(job, version) + "/Studio_Room.prefab";
        return RunPrefab(prefab, Path.Combine(folder, version + "-dressing-audit.json"), Path.Combine(folder, version + "-route-intent.json"));
    }

    public static readonly string[][] StoryCandidates =
    {
        new[] { "Keeper's Cache", "20261128000000000000000000000002", "v03" },
        new[] { "Keeper's Cache", "20261128000000000000000000000002", "v04" },
        new[] { "The Last Way Out", "96c6f18e52d94b049c1a2b381bee41ce", "v01" },
        new[] { "Hall of Missing Faces", "bc218f2025874358868c648f4d51414c", "v01" },
    };

    [MenuItem("Tools/Reliquary/Rooms/Dressing Audit Story Candidates")]
    public static void RunStoryCandidatesMenu() => RunStoryCandidates(null);

    /// <summary>Runs the three story candidates (optionally overriding versions as "job=version;...") and writes the table.</summary>
    public static string RunStoryCandidates(string overrides)
    {
        var table = new StringBuilder();
        table.AppendLine("# Dressing Audit - story room candidates");
        table.AppendLine();
        table.AppendLine("Generated " + DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + " by `DressingAudit.RunStoryCandidates` (Tools/Reliquary/Rooms/Dressing Audit Story Candidates).");
        table.AppendLine();
        table.AppendLine("| Room | Job / version | Status | Floating | Overlap/z-fight | Door off socket | Stair to nowhere | Action no visible result |");
        table.AppendLine("|---|---|---|---|---|---|---|---|");
        var details = new StringBuilder();
        foreach (var c in StoryCandidates)
        {
            string version = c[2];
            if (!string.IsNullOrEmpty(overrides))
                foreach (var part in overrides.Split(';'))
                {
                    var kv = part.Split('=');
                    if (kv.Length == 2 && kv[0] == c[1]) version = kv[1];
                }
            var json = RunForJob(c[1], version);
            var r = JsonUtility.FromJson<Report>(File.ReadAllText(json));
            int F(string check) => r.findings.Count(f => f.check == check && f.severity == "FAIL");
            table.AppendLine($"| {c[0]} | `{c[1].Substring(0, 8)}` {version} | **{r.status}** | {F("floating")} | {F("overlap")} | {F("door")} | {F("stair")} | {F("action")} |");
            details.AppendLine($"## {c[0]} ({version})");
            details.AppendLine();
            foreach (var f in r.findings.Where(f => f.severity == "FAIL")) details.AppendLine("- " + Line(f));
            if (!r.findings.Any(f => f.severity == "FAIL")) details.AppendLine("- no FAIL findings");
            details.AppendLine();
        }
        table.AppendLine();
        table.Append(details);
        Directory.CreateDirectory("Docs/Hub/RoomStories");
        File.WriteAllText("Docs/Hub/RoomStories/dressing_audit_all.md", table.ToString());
        return table.ToString();
    }

    [MenuItem("Tools/Reliquary/Rooms/Dressing Audit Selected Prefab")]
    public static void RunSelected()
    {
        var path = AssetDatabase.GetAssetPath(Selection.activeObject);
        if (string.IsNullOrEmpty(path) || !path.EndsWith(".prefab")) throw new ArgumentException("Select a room prefab.");
        var folder = "Library/RoomStudio/DressingAudit/" + Path.GetFileNameWithoutExtension(path);
        Directory.CreateDirectory(folder);
        Debug.Log("[DressingAudit] " + RunPrefab(path, folder + "/dressing-audit.json", null));
    }

    // ---------------------------------------------------------------- model
    enum Kind { Shell, WallLike, Prop, Fx }
    sealed class Item
    {
        public Renderer renderer;
        public Mesh mesh;
        public Kind kind;
        public string path;
        public Bounds bounds;
        public Collider own;
        public Transform group;
        public Vector3[] world;
        public int[] tris;
        public bool grounded;
        public string reason;
    }

    static readonly string[] FxWords = { "glow", "shaft", "halo", "motes", "flame", "fire", "smoke", "spark", "beam light", "light cone", "daylight beyond", "breach daylight", "sunbeam" };
    static readonly string[] FloorWords = { "floor", "paving", "flagstone", "cobble", "ground", "path" };
    static readonly string[] OverlayWords = { "vine", "ivy", "moss", "leaf", "fern", "cobweb", "web", "drift", "dust", "puddle", "stain" };
    static readonly string[] StairExclude = { "rail", "balustrade", "parapet", "wall", "side", "stringer", "newel", "glyph", "rune", "light" };
    // "light" excludes stair lights, but "daylight stair" is a real stair (it hid the LWO L2 stair once).
    static string NoDaylight(string n) => System.Text.RegularExpressions.Regex.Replace(n, "daylight", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    static readonly string[] WallWords = { "wall", "partition", "screen", "pillar", "column", "pier", "buttress", "jamb", "divider", "enclosure", "lintel", "pilaster", "beam", "arch", "spandrel", "shell" };
    static readonly string[] DoorWords = { "door", "gate", "hatch" };
    static readonly string[] DoorExclude = { "frame", "jamb", "lintel", "arch", "post", "hinge", "socket", "light", "glow", "spot", "shaft", "ward", "mark", "rune", "sign", "beam", "arrow", "lamp", "lantern", "path", "floor", "trim", "rail", "bar", "wall", "emblem", "ring", "sconce", "torch" };
    static readonly string[] StairWords = { "stair", "step", "ladder", "tread" };
    static readonly string[] ControlWords = { "rope", "chain", "lever", "pull", "handle", "bell", "crank", "cord" };

    static bool Has(string name, string[] words)
    {
        var n = name.ToLowerInvariant();
        return words.Any(n.Contains);
    }

    public static string RunPrefab(string prefabPath, string output, string intentPath)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) throw new InvalidOperationException("Run in idle Edit mode.");
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (!asset) throw new ArgumentException("Missing prefab: " + prefabPath);
        var report = new Report { prefab = prefabPath, utc = DateTime.UtcNow.ToString("o"), intentPath = intentPath,
            dependencyHash = AssetDatabase.GetAssetDependencyHash(prefabPath).ToString(), checkerHash = CheckerHash(prefabPath) };
        var active = SceneManager.GetActiveScene();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        var autoSync = Physics.autoSyncTransforms;
        try
        {
            var room = (GameObject)PrefabUtility.InstantiatePrefab(asset, scene);
            room.transform.SetPositionAndRotation(Offset, Quaternion.identity);
            // The generator suppresses socket preview doors; they never exist in game.
            var sockets = room.GetComponentsInChildren<ConnectionSocket>();
            foreach (var socket in sockets) { var door = socket.transform.Find("Door"); if (door) door.gameObject.SetActive(false); }
            var actions = room.GetComponentsInChildren<TempleRoomAction>(true);
            if (EchoValidation.IsEcho(room))
            {
                var context = EchoValidation.Context(room, null, EchoValidationPlan.Read(prefabPath));
                var checks = EchoValidation.Dressing(context);
                report.renderers = room.GetComponentsInChildren<Renderer>().Length;
                report.props = context.Plan?.props.Length ?? 0;
                foreach (var check in checks)
                    Add(report, check.check, check.status, room.name, "", context.World(check.point),
                        FormattableString.Invariant($"{check.detail} ({check.milliseconds:F2} ms)"));
                Actions(room, actions, report);
                report.floating = checks.Count(c => c.check == "natural_object_grounding" && c.status == "FAIL");
                report.overlaps = checks.Count(c => c.check == "organic_overlap_zfight" && c.status == "FAIL");
                report.status = report.findings.Any(f => f.severity == "FAIL") ? "FAIL" : "PASS";
                EchoValidation.WriteChecks(Path.ChangeExtension(output, ".echo.csv"), checks);
                return Save(report, output);
            }
            // Indicators are hidden until resolve; audit the starting state for placement, resolve visibility separately.
            var hiddenAtStart = new List<GameObject>();
            foreach (var a in actions)
            {
                var so = new SerializedObject(a);
                var ind = so.FindProperty("resolvedIndicator").objectReferenceValue as GameObject;
                if (ind) hiddenAtStart.Add(ind);
                var seq = so.FindProperty("sequenceIndicators");
                for (int i = 0; i < seq.arraySize; i++) if (seq.GetArrayElementAtIndex(i).objectReferenceValue is GameObject g) hiddenAtStart.Add(g);
            }
            var items = Collect(room, report);
            Physics.SyncTransforms();
            Floating(items, report);
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            File.WriteAllLines(Path.ChangeExtension(output, ".props.txt"), items.Select(i => string.Format(CultureInfo.InvariantCulture,
                "{0}\t{1}\t{2}\t{3:F2},{4:F2},{5:F2}", i.kind, i.path, i.reason ?? (i.grounded ? "shell" : "-"), i.bounds.center.x - Offset.x, i.bounds.min.y - Offset.y, i.bounds.center.z - Offset.z)));
            Overlaps(items, report);
            Doors(room, items, sockets, actions, report);
            Stairs(room, items, sockets, actions, intentPath, report);
            Actions(room, actions, report);
        }
        finally
        {
            EditorSceneManager.CloseScene(scene, true);
            if (active.IsValid()) SceneManager.SetActiveScene(active);
            Physics.autoSyncTransforms = autoSync;
        }
        report.floating = report.findings.Count(f => f.check == "floating" && f.severity == "FAIL");
        report.overlaps = report.findings.Count(f => f.check == "overlap" && f.severity == "FAIL");
        report.status = report.findings.Any(f => f.severity == "FAIL") ? "FAIL" : "PASS";
        return Save(report, output);
    }

    static string Save(Report report, string output)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(output));
        File.WriteAllText(output, JsonUtility.ToJson(report, true));
        var md = new StringBuilder();
        md.AppendLine("# Dressing Audit: " + report.status);
        md.AppendLine();
        md.AppendLine("Prefab `" + report.prefab + "`, " + report.utc + ". Renderers " + report.renderers + ", props " + report.props + ".");
        md.AppendLine("Heuristic static audit (isolated scene, temp mesh colliders). It is not a play-test.");
        md.AppendLine();
        foreach (var check in new[] { "floating", "overlap", "door", "stair", "action" }.Union(report.findings.Select(f => f.check)))
        {
            var list = report.findings.Where(f => f.check == check).ToList();
            md.AppendLine($"## {check}: {list.Count(f => f.severity == "FAIL")} FAIL, {list.Count(f => f.severity == "WARN")} WARN");
            foreach (var f in list.OrderBy(f => f.severity == "FAIL" ? 0 : 1)) md.AppendLine("- " + Line(f));
            md.AppendLine();
        }
        if (report.notes.Count > 0) { md.AppendLine("## Notes"); foreach (var n in report.notes) md.AppendLine("- " + n); }
        File.WriteAllText(Path.ChangeExtension(output, ".md"), md.ToString());
        return output;
    }

    static string Line(Finding f) => string.Format(CultureInfo.InvariantCulture, "{0} [{1}] `{2}`{3} @({4:F2}, {5:F2}, {6:F2}): {7}",
        f.severity, f.check, f.a, string.IsNullOrEmpty(f.b) ? "" : " x `" + f.b + "`", f.position.x, f.position.y, f.position.z, f.detail);

    static void Add(Report r, string check, string severity, string a, string b, Vector3 pos, string detail) =>
        r.findings.Add(new Finding { check = check, severity = severity, a = a, b = b, position = pos - Offset, detail = detail });

    static string PathOf(Transform t, Transform root) => AnimationUtility.CalculateTransformPath(t, root);

    // ---------------------------------------------------------------- collect
    static List<Item> Collect(GameObject room, Report report)
    {
        var items = new List<Item>();
        var root = room.transform;
        var lodHidden = new HashSet<Renderer>();
        foreach (var g in room.GetComponentsInChildren<LODGroup>())
        {
            var lods = g.GetLODs();
            for (int k = 1; k < lods.Length; k++) foreach (var lr in lods[k].renderers) if (lr) lodHidden.Add(lr);
        }
        foreach (var r in room.GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
            report.renderers++;
            if (r is not MeshRenderer) continue; // particles, lines, skinned: skipped
            if (lodHidden.Contains(r)) continue;
            var mf = r.GetComponent<MeshFilter>();
            if (!mf || !mf.sharedMesh || mf.sharedMesh.vertexCount == 0) continue;
            var item = new Item { renderer = r, mesh = mf.sharedMesh, path = PathOf(r.transform, root), bounds = r.bounds };
            item.kind = Classify(r, root);
            items.Add(item);
        }
        report.props = items.Count(i => i.kind == Kind.Prop);
        // Temp mesh colliders so geometry can be queried; renderer -> item map via the collider.
        foreach (var item in items)
        {
            if (item.kind == Kind.Fx) continue;
            try
            {
                var mc = item.renderer.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = item.mesh;
                item.own = mc;
            }
            catch { }
            item.group = GroupOf(item.renderer.transform, root);
        }
        return items;
    }

    static Kind Classify(Renderer r, Transform root)
    {
        var materials = r.sharedMaterials;
        if (materials.Length > 0 && materials.All(m => m && (m.renderQueue >= 2500 || m.shader.name.Contains("Particles") || m.shader.name.Contains("Unlit/Additive"))))
            return Kind.Fx;
        string lower = r.name.ToLowerInvariant();
        if (FxWords.Any(lower.Contains)) return Kind.Fx;
        for (var t = r.transform; t && t != root; t = t.parent)
        {
            if (t.parent == root && (t.name == "Floor" || t.name == "Walls" || t.name == "Ceiling")) return Kind.Shell;
        }
        if (Has(r.name, WallWords) || (r.transform.parent && r.transform.parent != root && Has(r.transform.parent.name, WallWords) && !Has(r.transform.parent.name, new[] { "shelf" })))
            return Kind.WallLike;
        return Kind.Prop;
    }

    static Transform GroupOf(Transform t, Transform root)
    {
        var prefabRoot = PrefabUtility.GetNearestPrefabInstanceRoot(t.gameObject);
        if (prefabRoot && prefabRoot.transform != root) return prefabRoot.transform;
        return t.parent ? t.parent : t;
    }

    static Vector3[] World(Item i)
    {
        if (i.world != null) return i.world;
        var v = i.mesh.vertices;
        var m = i.renderer.transform.localToWorldMatrix;
        i.world = new Vector3[v.Length];
        for (int k = 0; k < v.Length; k++) i.world[k] = m.MultiplyPoint3x4(v[k]);
        i.tris = i.mesh.triangles;
        return i.world;
    }

    static IEnumerable<Vector3> Sample(Vector3[] pts, int max)
    {
        if (pts.Length <= max) return pts;
        float step = pts.Length / (float)max;
        return Enumerable.Range(0, max).Select(k => pts[Mathf.Min(pts.Length - 1, Mathf.FloorToInt(k * step))]);
    }

    // ---------------------------------------------------------------- 1 floating
    static void Floating(List<Item> items, Report report)
    {
        var byCollider = new Dictionary<Collider, Item>();
        foreach (var i in items) if (i.own) byCollider[i.own] = i;
        foreach (var i in items) i.grounded = i.kind == Kind.Shell;
        var props = items.Where(i => i.kind == Kind.Prop || i.kind == Kind.WallLike).ToList();
        // Contacts: (other item or collider-only, where on me: bottom / upper / side)
        var contacts = new Dictionary<Item, List<(Item other, bool colliderOnly, int where)>>();
        var buffer = new Collider[64];
        foreach (var p in props)
        {
            var w = World(p);
            float minY = float.MaxValue, maxY = float.MinValue;
            foreach (var v in w) { if (v.y < minY) minY = v.y; if (v.y > maxY) maxY = v.y; }
            float mid = (minY + maxY) * .5f;
            var bottom = w.Where(v => v.y <= minY + .03f).ToArray();
            var list = new List<(Item, bool, int)>();
            void Probe(Vector3 pt, int where)
            {
                int n = Physics.OverlapSphereNonAlloc(pt, Contact, buffer, ~0, QueryTriggerInteraction.Ignore);
                for (int k = 0; k < n; k++)
                {
                    var c = buffer[k];
                    if (c.transform == p.renderer.transform) continue;
                    // A collider on the prop's own parent (collision proxy of an LOD prefab) is the prop itself, not support.
                    if (!byCollider.ContainsKey(c) && p.renderer.transform.IsChildOf(c.transform) && c.transform.parent && c.transform.parent.name != "Studio_Room") continue;
                    if (byCollider.TryGetValue(c, out var o)) { if (o != p) list.Add((o, false, where)); }
                    else if (!c.GetComponent<Renderer>() || !byCollider.ContainsKey(c)) list.Add((null, true, where));
                }
            }
            foreach (var pt in Sample(bottom, 24)) Probe(pt, 0);
            foreach (var pt in Sample(w, 192)) Probe(pt, pt.y > mid ? 1 : 2);
            contacts[p] = list;
        }
        bool changed = true;
        while (changed)
        {
            changed = false;
            foreach (var p in props)
            {
                if (p.grounded) continue;
                foreach (var (o, colliderOnly, where) in contacts[p])
                {
                    string why = null;
                    // An invisible collider holds nothing up visually: accept it only when a visible surface is also right below.
                    if (colliderOnly) { if (VisibleGap(p, byCollider) <= .12f) why = where == 0 ? "rests on collider" : "touches collider"; }
                    else if (!o.grounded) continue;
                    else if (where == 0) why = "rests on " + o.renderer.name;
                    else if (o.kind == Kind.Shell || o.kind == Kind.WallLike) why = (where == 1 ? "hangs from " : "mounted on ") + o.renderer.name;
                    else if (where == 1) why = "hangs from " + o.renderer.name;
                    else if (Vol(o.renderer.bounds) >= 4f * Vol(p.renderer.bounds)) why = "fixed to " + o.renderer.name;
                    else if (o.group == p.group || o.renderer.transform == p.renderer.transform.parent || p.renderer.transform == o.renderer.transform.parent) why = "part of " + o.renderer.name;
                    if (why == null) continue;
                    p.grounded = true; p.reason = why; changed = true; break;
                }
            }
        }
        foreach (var p in props.Where(p => p.grounded && p.kind == Kind.Prop)) { Islands(p, report); Overhang(p, report, byCollider); }
        foreach (var p in props.Where(p => !p.grounded))
        {
            var b = p.renderer.bounds;
            float gap = Gap(p);
            Add(report, "floating", "FAIL", p.path, null, new Vector3(b.center.x, b.min.y, b.center.z),
                string.Format(CultureInfo.InvariantCulture, "no support within {0:F2} m below and not wall/ceiling mounted (nearest surface below {1})", Contact,
                    gap < 0 ? "none within 3 m" : gap.ToString("F2", CultureInfo.InvariantCulture) + " m"));
        }
    }

    // One renderer can hold many loose pieces (root strands, debris chips). Each piece must touch something
    // other than itself, or a piece of the same mesh that does.
    static void Islands(Item p, Report report)
    {
        var mesh = p.mesh;
        if (!mesh || mesh.vertexCount > 30000 || mesh.vertexCount < 8) return;
        var w = World(p);
        int n = w.Length;
        var parent = new int[n];
        for (int k = 0; k < n; k++) parent[k] = k;
        int Find(int x) { while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; } return x; }
        void Union(int x, int y) { x = Find(x); y = Find(y); if (x != y) parent[x] = y; }
        var weld = new Dictionary<Vector3Int, int>();
        for (int k = 0; k < n; k++)
        {
            var key = new Vector3Int(Mathf.RoundToInt(w[k].x * 1000), Mathf.RoundToInt(w[k].y * 1000), Mathf.RoundToInt(w[k].z * 1000));
            if (weld.TryGetValue(key, out int o)) Union(k, o); else weld[key] = k;
        }
        var tris = mesh.triangles;
        for (int k = 0; k < tris.Length; k += 3) { Union(tris[k], tris[k + 1]); Union(tris[k + 1], tris[k + 2]); }
        var groups = new Dictionary<int, List<int>>();
        for (int k = 0; k < n; k++) { int r = Find(k); if (!groups.TryGetValue(r, out var l)) groups[r] = l = new List<int>(); l.Add(k); }
        if (groups.Count < 2 || groups.Count > 400) return;
        var isl = groups.Values.Select(l => { var b = new Bounds(w[l[0]], Vector3.zero); foreach (var k in l) b.Encapsulate(w[k]); return (verts: l, b: b); }).ToList();
        var ok = new bool[isl.Count];
        var buffer = new Collider[16];
        for (int q = 0; q < isl.Count; q++)
        {
            var verts = isl[q].verts; var b = isl[q].b;
            if (b.size.magnitude < .04f) { ok[q] = true; continue; } // specks
            int step = Mathf.Max(1, verts.Count / 24);
            var low = verts.Where(k => w[k].y <= b.min.y + .03f).Take(12).Concat(verts.Where((k, idx) => idx % step == 0));
            foreach (var k in low)
            {
                int c = Physics.OverlapSphereNonAlloc(w[k], Contact, buffer, ~0, QueryTriggerInteraction.Ignore);
                for (int h = 0; h < c && !ok[q]; h++) if (buffer[h] != p.own && buffer[h].transform != p.renderer.transform && !p.renderer.transform.IsChildOf(buffer[h].transform)) ok[q] = true;
                if (ok[q]) break;
            }
        }
        for (bool changed = true; changed;)
        {
            changed = false;
            for (int q = 0; q < isl.Count; q++)
            {
                if (ok[q]) continue;
                var e = isl[q].b; e.Expand(Contact);
                for (int r = 0; r < isl.Count; r++) if (ok[r] && e.Intersects(isl[r].b)) { ok[q] = true; changed = true; break; }
            }
        }
        int bad = 0; Bounds worst = default; float worstGap = -1;
        for (int q = 0; q < isl.Count; q++)
        {
            if (ok[q]) continue;
            bad++;
            if (isl[q].b.size.magnitude > worst.size.magnitude) worst = isl[q].b;
        }
        if (bad == 0) return;
        if (Physics.Raycast(new Vector3(worst.center.x, worst.min.y - .005f, worst.center.z), Vector3.down, out var hit, 5f, ~0, QueryTriggerInteraction.Ignore)) worstGap = hit.distance;
        Add(report, "floating", "FAIL", p.path, null, worst.center, string.Format(CultureInfo.InvariantCulture,
            "{0} of {1} loose pieces inside this mesh touch nothing (largest {2:F2} m across, {3:F2} m above the surface below): flying strands/debris",
            bad, isl.Count, worst.size.magnitude, worstGap));
    }

    // A ground prop (roots, rubble heap, rug) whose foot spreads past the edge of what it stands on: part of its base hangs in the air.
    static void Overhang(Item p, Report report, Dictionary<Collider, Item> visible)
    {
        if (!(p.reason ?? "").StartsWith("rests on") || FloorLike(p) || Overlay(p) || Has(p.renderer.name, new[] { "ceiling", "vault" })) return;
        if (p.renderer.bounds.size.y < .3f) return; // boards, bands and lids spanning between supports are fine
        // A carving, plaque or decal flush on a wall rests on that wall; its 'foot' is the wall face, not a ledge.
        var sheet = p.renderer.bounds;
        if (Mathf.Min(sheet.size.x, sheet.size.z) < .15f && Physics.OverlapBox(sheet.center, sheet.extents + Vector3.one * .05f, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)
                .Any(h => visible.TryGetValue(h, out var o) && (o.kind == Kind.WallLike || o.kind == Kind.Shell))) return;
        var w = World(p);
        float minY = w.Min(v => v.y);
        var foot = w.Where(v => v.y <= minY + .12f).ToArray();
        if (foot.Length < 6) return;
        var fb = new Bounds(foot[0], Vector3.zero); foreach (var v in foot) fb.Encapsulate(v);
        if (Mathf.Max(fb.size.x, fb.size.z) < .8f) return;
        int n = 0, open = 0, held = 0; Vector3 worst = default; float worstGap = 0;
        foreach (var v in Sample(foot, 48))
        {
            n++;
            float gap = 9f;
            foreach (var h in Physics.RaycastAll(v + Vector3.up * .5f, Vector3.down, 3.5f, ~0, QueryTriggerInteraction.Ignore))
                if (h.collider.transform != p.renderer.transform && h.collider != p.own && !p.renderer.transform.IsChildOf(h.collider.transform) && visible.ContainsKey(h.collider)) gap = Mathf.Min(gap, h.distance - .5f);
            if (gap <= .1f) held++;
            if (gap > .5f) { open++; if (gap > worstGap) { worstGap = gap; worst = v; } }
        }
        // Standing on something (some of the foot is held) while a good part of the foot spreads over a drop.
        // Held up only by an invisible collider: nothing visible under any of the foot.
        bool invisible = p.reason == "rests on collider" && held == 0;
        if (n == 0 || (!invisible && held < n / 5) || open < Mathf.Max(3, n / 4)) return;
        Add(report, "floating", "FAIL", p.path, null, worst, string.Format(CultureInfo.InvariantCulture,
            "{0} of {1} base points hang in the air (up to {2} above the next surface): the prop spreads past the edge it stands on",
            open, n, worstGap >= 9f ? "nothing within 3 m" : worstGap.ToString("F2", CultureInfo.InvariantCulture) + " m"));
    }

    static float VisibleGap(Item p, Dictionary<Collider, Item> visible)
    {
        var w = World(p);
        float minY = w.Min(v => v.y), best = float.MaxValue;
        foreach (var pt in Sample(w.Where(v => v.y <= minY + .03f).ToArray(), 12))
            foreach (var h in Physics.RaycastAll(pt + Vector3.up * .01f, Vector3.down, 1f, ~0, QueryTriggerInteraction.Ignore))
                if (h.collider.transform != p.renderer.transform && visible.ContainsKey(h.collider) && (!h.collider.GetComponent<Renderer>() || true))
                    best = Mathf.Min(best, Mathf.Max(0, h.distance - .01f));
        // Wall-mounted pieces: a visible surface behind within the contact distance also counts.
        foreach (var pt in Sample(w, 48))
            foreach (var c in Physics.OverlapSphere(pt, Contact, ~0, QueryTriggerInteraction.Ignore))
                if (c.transform != p.renderer.transform && visible.TryGetValue(c, out var o) && o != p) return 0;
        return best;
    }

    static float Gap(Item p)
    {
        var w = World(p);
        float minY = w.Min(v => v.y);
        float best = -1;
        foreach (var pt in Sample(w.Where(v => v.y <= minY + .03f).ToArray(), 12))
        {
            var hits = Physics.RaycastAll(pt + Vector3.up * .01f, Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore);
            foreach (var h in hits.Where(h => h.collider.transform != p.renderer.transform))
                if (best < 0 || h.distance - .01f < best) best = Mathf.Max(0, h.distance - .01f);
        }
        return best;
    }

    // ---------------------------------------------------------------- 2 overlap / z-fight
    static bool Distinct(Item A, Item B) => A.group != B.group && SharedDepth(A.path, B.path) < 3 &&
        !A.renderer.transform.IsChildOf(B.renderer.transform) && !B.renderer.transform.IsChildOf(A.renderer.transform);
    // Parts of one object (Studio Design/Group/Object/...) share at least three path segments of parents.
    static int SharedDepth(string a, string b)
    {
        var x = a.Split('/'); var y = b.Split('/');
        int d = 0;
        while (d < x.Length - 1 && d < y.Length - 1 && x[d] == y[d]) d++;
        return d;
    }
    static int ThinAxis(Bounds b)
    {
        var s = b.size; int k = s.x <= s.y && s.x <= s.z ? 0 : s.y <= s.z ? 1 : 2;
        float next = Mathf.Min(s[(k + 1) % 3], s[(k + 2) % 3]);
        return s[k] < .6f * next ? k : -1;
    }
    static bool FloorLike(Item i) => i.kind == Kind.Shell || Has(i.renderer.name, FloorWords);
    static bool Overlay(Item i) => Has(i.renderer.name, OverlayWords);
    static bool Mounted(Item i) => i.kind == Kind.WallLike || (i.reason != null && (i.reason.StartsWith("mounted on") || i.reason.StartsWith("fixed to") ||
        (i.reason.StartsWith("rests on ") && Has(i.reason.Substring(9), WallWords))));

    static void Overlaps(List<Item> items, Report report)
    {
        var solid = items.Where(i => i.kind != Kind.Fx).ToList();
        if (solid.Count == 0) return;
        var temp = new GameObject("DressingAudit_Box");
        SceneManager.MoveGameObjectToScene(temp, solid[0].renderer.gameObject.scene);
        var box = temp.AddComponent<BoxCollider>();
        box.enabled = false;
        for (int a = 0; a < solid.Count; a++)
            for (int b = a + 1; b < solid.Count; b++)
            {
                var A = solid[a]; var B = solid[b];
                var ba = A.renderer.bounds; var bb = B.renderer.bounds;
                var near = ba; near.Expand(.2f);
                if (!near.Intersects(bb)) continue;
                var ea = ba; ea.Expand(CoplanarDist * 2);
                if (!ea.Intersects(bb)) { Crowding(A, B, report); continue; }
                // z-fight: same-facing coplanar faces overlapping where the camera can see them
                var box2 = Intersection(ea, bb);
                float area = CoplanarArea(A, B, box2, out Vector3 at);
                if (area >= CoplanarMinArea)
                {
                    Add(report, "overlap", "FAIL", A.path, B.path, at, string.Format(CultureInfo.InvariantCulture,
                        "coplanar same-facing faces within {0:F1} mm overlap {1:F0} cm2 in view (z-fighting)", CoplanarDist * 1000, area * 10000));
                    continue;
                }
                if (A.kind != Kind.Prop || B.kind != Kind.Prop || FloorLike(A) || FloorLike(B) || Overlay(A) || Overlay(B) || !Distinct(A, B)) continue;
                var inter = Intersection(ba, bb);
                float vi = Vol(inter), va = Vol(ba), vb = Vol(bb);
                if (vi <= 0 || vi / Mathf.Max(1e-6f, Mathf.Min(va, vb)) <= VolumeShare) continue;
                var small = va <= vb ? A : B; var big = small == A ? B : A;
                if (!big.own) continue;
                float depth = Penetration(box, temp.transform, small, big.own);
                if (depth > PenetrationDepth)
                    Add(report, "overlap", "FAIL", small.path, big.path, inter.center, string.Format(CultureInfo.InvariantCulture,
                        "distinct props share space: {0:F0}% of the smaller bounds inside the other, depth {1:F2} m", 100 * vi / Mathf.Min(va, vb), depth));
            }
        UnityEngine.Object.DestroyImmediate(temp);
    }

    // Two distinct wall-mounted pieces whose outlines nearly meet (0.5-10 cm apart) read as meshes snapping into each other.
    static void Crowding(Item A, Item B, Report report)
    {
        if (A.kind == Kind.Shell || B.kind == Kind.Shell || FloorLike(A) || FloorLike(B) || Overlay(A) || Overlay(B) || !Distinct(A, B)) return;
        if (!(Mounted(A) && Mounted(B)) || (A.kind == Kind.WallLike && B.kind == Kind.WallLike)) return;
        var a = A.renderer.bounds; var b = B.renderer.bounds;
        int gapAxis = -1; float gap = 0;
        for (int k = 0; k < 3; k++)
        {
            float sep = Mathf.Max(a.min[k] - b.max[k], b.min[k] - a.max[k]);
            if (sep > .005f) { if (gapAxis >= 0 || sep > .1f) return; gapAxis = k; gap = sep; }
            else if (sep > -.02f) return; // touching edges or barely overlapping on this axis
        }
        if (gapAxis < 0) return;
        // A plaque a few cm off the wall it hangs on is mounting, not crowding: only gaps along the face count.
        if (gapAxis == ThinAxis(a) || gapAxis == ThinAxis(b)) return;
        var c = (a.center + b.center) * .5f;
        Add(report, "overlap", "FAIL", A.path, B.path, c, string.Format(CultureInfo.InvariantCulture,
            "wall pieces nearly touch ({0:F1} cm apart on {1}): reads as meshes snapping; separate by >= 10 cm or join them", gap * 100, "xyz"[gapAxis]));
    }

    static float Penetration(BoxCollider box, Transform t, Item small, Collider big)
    {
        try
        {
            var st = small.renderer.transform;
            t.SetPositionAndRotation(st.position, st.rotation);
            t.localScale = st.lossyScale;
            box.center = small.mesh.bounds.center; box.size = small.mesh.bounds.size;
            box.enabled = true;
            Physics.SyncTransforms();
            bool hit = Physics.ComputePenetration(box, t.position, t.rotation, big, big.transform.position, big.transform.rotation, out _, out float d);
            box.enabled = false;
            if (hit) return d;
        }
        catch { }
        return 0;
    }

    static Bounds Intersection(Bounds a, Bounds b)
    {
        var min = Vector3.Max(a.min, b.min); var max = Vector3.Min(a.max, b.max);
        var r = new Bounds(); r.SetMinMax(min, Vector3.Max(min, max)); return r;
    }
    static float Vol(Bounds b) => Mathf.Max(0, b.size.x) * Mathf.Max(0, b.size.y) * Mathf.Max(0, b.size.z);

    struct Tri { public Vector3 a, b, c, n; public float d; }

    static List<Tri> TrisIn(Item i, Bounds box, int cap)
    {
        var w = World(i); var t = i.tris;
        var list = new List<Tri>();
        for (int k = 0; k + 2 < t.Length; k += 3)
        {
            Vector3 a = w[t[k]], b = w[t[k + 1]], c = w[t[k + 2]];
            var tb = new Bounds(a, Vector3.zero); tb.Encapsulate(b); tb.Encapsulate(c);
            if (!tb.Intersects(box)) continue;
            var cr = Vector3.Cross(b - a, c - a);
            float len = cr.magnitude;
            if (len < 1e-7f) continue;
            var n = cr / len;
            list.Add(new Tri { a = a, b = b, c = c, n = n, d = Vector3.Dot(n, a) });
            if (list.Count >= cap) break;
        }
        return list;
    }

    internal static float EchoCoplanarArea(Renderer a, Renderer b, out Vector3 at)
    {
        var aBounds = a.bounds;
        var bBounds = b.bounds;
        aBounds.Expand(CoplanarDist * 2);
        bBounds.Expand(CoplanarDist * 2);
        var first = new Item { renderer = a, mesh = a.GetComponent<MeshFilter>().sharedMesh };
        var second = new Item { renderer = b, mesh = b.GetComponent<MeshFilter>().sharedMesh };
        return CoplanarArea(first, second, Intersection(aBounds, bBounds), out at, checkOcclusion: false);
    }

    static float CoplanarArea(Item A, Item B, Bounds box, out Vector3 at, bool checkOcclusion = true)
    {
        at = box.center;
        var ta = TrisIn(A, box, 4000); if (ta.Count == 0) return 0;
        var tb = TrisIn(B, box, 4000); if (tb.Count == 0) return 0;
        var buckets = new Dictionary<long, List<Tri>>();
        long Key(Vector3 n, int d) => (((long)Mathf.RoundToInt(n.x * 8) + 16) << 40) ^ (((long)Mathf.RoundToInt(n.y * 8) + 16) << 34) ^ (((long)Mathf.RoundToInt(n.z * 8) + 16) << 28) ^ ((long)d & 0xFFFFFFF);
        foreach (var t in tb)
        {
            var k = Key(t.n, Mathf.FloorToInt(t.d / CoplanarDist));
            if (!buckets.TryGetValue(k, out var l)) buckets[k] = l = new List<Tri>();
            l.Add(t);
        }
        float area = 0, best = 0;
        var buffer = new Collider[16];
        foreach (var t in ta)
        {
            int db = Mathf.FloorToInt(t.d / CoplanarDist);
            for (int off = -1; off <= 1; off++)
            {
                if (!buckets.TryGetValue(Key(t.n, db + off), out var l)) continue;
                foreach (var u in l)
                {
                    if (Vector3.Dot(t.n, u.n) < .996f || Mathf.Abs(t.d - u.d) > CoplanarDist) continue;
                    float piece = OverlapArea(t, u, out Vector3 centre);
                    if (piece <= 1e-6f) continue;
                    // Hidden when something other than A and B sits right in front of the shared face (e.g. a wall it is pressed against).
                    if (checkOcclusion)
                    {
                        int n = Physics.OverlapSphereNonAlloc(centre + t.n * .012f, .015f, buffer, ~0, QueryTriggerInteraction.Ignore);
                        bool hidden = false;
                        for (int k = 0; k < n; k++) if (buffer[k] != A.own && buffer[k] != B.own) { hidden = true; break; }
                        if (hidden) continue;
                    }
                    area += piece;
                    if (piece > best) { best = piece; at = centre; }
                    if (area > 1f) return area;
                }
            }
        }
        return area;
    }

    static float OverlapArea(Tri t, Tri u, out Vector3 centre)
    {
        centre = (t.a + t.b + t.c) / 3f;
        var n = t.n;
        var ax = Vector3.Cross(n, Mathf.Abs(n.y) < .9f ? Vector3.up : Vector3.right).normalized;
        var ay = Vector3.Cross(n, ax);
        Vector2 P(Vector3 v) => new(Vector3.Dot(v, ax), Vector3.Dot(v, ay));
        var subject = new List<Vector2> { P(t.a), P(t.b), P(t.c) };
        var clip = new[] { P(u.a), P(u.b), P(u.c) };
        if (Cross(clip[1] - clip[0], clip[2] - clip[0]) < 0) Array.Reverse(clip);
        for (int e = 0; e < 3 && subject.Count > 0; e++)
        {
            Vector2 c0 = clip[e], c1 = clip[(e + 1) % 3];
            var input = subject; subject = new List<Vector2>();
            for (int k = 0; k < input.Count; k++)
            {
                Vector2 cur = input[k], prev = input[(k + input.Count - 1) % input.Count];
                bool ci = Cross(c1 - c0, cur - c0) >= 0, pi = Cross(c1 - c0, prev - c0) >= 0;
                if (ci) { if (!pi) subject.Add(Hit(prev, cur, c0, c1)); subject.Add(cur); }
                else if (pi) subject.Add(Hit(prev, cur, c0, c1));
            }
        }
        float area = 0; var mean = Vector2.zero;
        for (int k = 0; k < subject.Count; k++) { area += Cross(subject[k], subject[(k + 1) % subject.Count]); mean += subject[k]; }
        if (subject.Count > 0) { mean /= subject.Count; centre = ax * mean.x + ay * mean.y + n * t.d; }
        return Mathf.Abs(area) * .5f;
    }
    static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
    static Vector2 Hit(Vector2 p, Vector2 q, Vector2 a, Vector2 b)
    {
        var r = q - p; var s = b - a;
        float den = Cross(r, s);
        if (Mathf.Abs(den) < 1e-9f) return q;
        return p + r * (Cross(a - p, s) / den);
    }

    // ---------------------------------------------------------------- 3 doors
    static void Doors(GameObject room, List<Item> items, ConnectionSocket[] sockets, TempleRoomAction[] actions, Report report)
    {
        var root = room.transform;
        var moving = actions.Select(a => new SerializedObject(a).FindProperty("movingPart").objectReferenceValue as Transform).Where(t => t).ToList();
        var groups = new Dictionary<Transform, Bounds>();
        foreach (var i in items.Where(i => i.kind != Kind.Fx))
        {
            Transform top = null;
            for (var t = i.renderer.transform; t && t != root; t = t.parent)
                if (Has(t.name, DoorWords) && !Has(t.name, DoorExclude)) top = t;
            if (!top) continue;
            if (top.GetComponentInParent<ConnectionSocket>()) continue; // socket door: fine
            if (groups.TryGetValue(top, out var b)) { b.Encapsulate(i.renderer.bounds); groups[top] = b; }
            else groups[top] = i.renderer.bounds;
        }
        foreach (var kv in groups)
        {
            var b = kv.Value;
            // door-sized: taller than 1.2 m, wider than 0.5 m in some horizontal axis
            if (b.size.y < 1.2f || Mathf.Max(b.size.x, b.size.z) < .5f) continue;
            report.doors++;
            string path = PathOf(kv.Key, root);
            bool functional = moving.Any(m => kv.Key.IsChildOf(m) || m.IsChildOf(kv.Key));
            var nearSocket = sockets.FirstOrDefault(s =>
            {
                var p = s.WorldPosition; var flat = new Vector2(b.ClosestPoint(p).x - p.x, b.ClosestPoint(p).z - p.z);
                return flat.magnitude < 1.0f && Mathf.Abs(b.min.y - p.y) < 1.0f;
            });
            if (nearSocket)
            {
                Add(report, "door", "PASS", path, nearSocket.name, b.center, "door-like mesh at socket " + nearSocket.name + (functional ? " (moving gate)" : ""));
                if (functional && Mathf.Max(b.size.x, b.size.z) > 1.6f)
                    Add(report, "door", "WARN", path, null, b.center, string.Format(CultureInfo.InvariantCulture, "single moving leaf {0:F1} m wide: a double-door opening should use two leaves hinged at the jambs", Mathf.Max(b.size.x, b.size.z)));
                continue;
            }
            if (functional)
            {
                Add(report, "door", "PASS", path, null, b.center, "internal gate moved by an action (passage inside the room)");
                if (Mathf.Max(b.size.x, b.size.z) > 1.6f)
                    Add(report, "door", "WARN", path, null, b.center, "single moving leaf wider than 1.6 m");
                continue;
            }
            // An open leaf hinged at one jamb of a paired-jamb opening inside the room (it stands open, it does not pose as an exit).
            var jambs = items.Where(i => i.kind == Kind.WallLike && Has(i.renderer.name, new[] { "jamb" })).ToList();
            Item hinge = null, pair = null;
            foreach (var j in jambs)
            {
                var e = j.renderer.bounds; e.Expand(.3f);
                if (!e.Intersects(b)) continue;
                pair = jambs.FirstOrDefault(o => o != j && Mathf.Abs(o.renderer.bounds.center.y - j.renderer.bounds.center.y) < 1f &&
                    Vector3.Distance(o.renderer.bounds.center, j.renderer.bounds.center) is > 1.5f and < 6f);
                if (pair != null) { hinge = j; break; }
            }
            if (hinge != null)
            {
                // The leaf must leave the opening between the jamb pair clear at walking height.
                Bounds jb = hinge.renderer.bounds, pb = pair.renderer.bounds;
                var gapMin = Vector3.Max(Vector3.Min(jb.max, pb.max), Vector3.Min(jb.min, pb.min));
                var gapMax = Vector3.Min(Vector3.Max(jb.min, pb.min), Vector3.Max(jb.max, pb.max));
                var gap = new Bounds(); gap.SetMinMax(new Vector3(Mathf.Min(gapMin.x, gapMax.x), .3f, Mathf.Min(gapMin.z, gapMax.z)),
                    new Vector3(Mathf.Max(gapMin.x, gapMax.x), 2f, Mathf.Max(gapMin.z, gapMax.z)));
                var inner = gap; inner.Expand(new Vector3(-.05f, 0, -.05f));
                if (inner.Intersects(b))
                    Add(report, "door", "FAIL", path, null, b.center, "leaf hinged at " + hinge.renderer.name + " stands in the opening it should leave clear");
                else
                    Add(report, "door", "PASS", path, null, b.center, "open leaf hinged at " + hinge.renderer.name + " of an internal opening (opening clear)");
                continue;
            }
            Add(report, "door", "FAIL", path, null, b.center, "door-like mesh not at a ConnectionSocket and not a working gate: a door to nowhere");
        }
    }

    // ---------------------------------------------------------------- 4 stairs / climbs
    [Serializable] class IntentLite { public UnresolvedRouteCheck.Target[] targets; }

    static string Stem(string name) => name.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9', ' ', '_', '-', '(', ')');
    static float RectDistance(Bounds b, Vector3 p)
    {
        float dx = Mathf.Max(0, Mathf.Max(b.min.x - p.x, p.x - b.max.x)), dz = Mathf.Max(0, Mathf.Max(b.min.z - p.z, p.z - b.max.z));
        return Mathf.Sqrt(dx * dx + dz * dz);
    }
    static float RectGap(Bounds a, Bounds b)
    {
        float dx = Mathf.Max(0, Mathf.Max(a.min.x - b.max.x, b.min.x - a.max.x)), dz = Mathf.Max(0, Mathf.Max(a.min.z - b.max.z, b.min.z - a.max.z));
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    static void Stairs(GameObject room, List<Item> items, ConnectionSocket[] sockets, TempleRoomAction[] actions, string intentPath, Report report)
    {
        var root = room.transform;
        var walls = root.Find("Walls");
        float floorY = Offset.y;
        var dests = new List<(string name, Vector3 p)>();
        foreach (var s in sockets) dests.Add(("socket " + s.name, s.WorldPosition));
        foreach (var a in actions)
            if (!new SerializedObject(a).FindProperty("incorrectChoice").boolValue) dests.Add(("action " + a.name, a.transform.position));
        if (!string.IsNullOrEmpty(intentPath) && File.Exists(intentPath))
        {
            var intent = JsonUtility.FromJson<IntentLite>(File.ReadAllText(intentPath));
            foreach (var t in intent?.targets ?? Array.Empty<UnresolvedRouteCheck.Target>())
                if (t.role == "payoff" || t.role == "required" || t.interact || (t.name ?? "").ToLowerInvariant().Contains("payoff"))
                    dests.Add(("target " + t.name, t.point + Offset));
        }
        // Stair groups: the highest stair-named ancestor, steps sharing a name stem ("x stair 3") join one group.
        var groups = new Dictionary<string, List<Bounds>>();
        var stairTransforms = new HashSet<Transform>();
        foreach (var i in items.Where(i => i.kind != Kind.Fx))
        {
            Transform key = null;
            for (var t = i.renderer.transform; t && t != root; t = t.parent)
                if (Has(t.name, StairWords) && !Has(NoDaylight(t.name), StairExclude)) key = t;
            if (!key) continue;
            stairTransforms.Add(i.renderer.transform);
            string k = (key.parent ? PathOf(key.parent, root) : "") + "/" + Stem(key.name);
            if (!groups.TryGetValue(k, out var l)) groups[k] = l = new List<Bounds>();
            l.Add(i.renderer.bounds);
        }
        // Walkable platforms (decks, counters, landings) for climb chains.
        var platforms = room.GetComponentsInChildren<Collider>().Where(c => c.enabled && !c.isTrigger && c.gameObject.activeInHierarchy &&
                c.transform != root.Find("Floor") && c.transform != root.Find("Ceiling") && !(walls && c.transform.IsChildOf(walls)) &&
                !stairTransforms.Contains(c.transform) && !Has(c.name, WallWords) && !Has(c.name, StairWords) &&
                c.bounds.max.y - floorY >= .6f && c.bounds.size.x * c.bounds.size.z >= .4f && c.bounds.size.y < 3f)
            .Select(c => c.bounds).ToList();
        var useful = new bool[platforms.Count];
        for (int k = 0; k < platforms.Count; k++)
            useful[k] = dests.Any(d => RectDistance(platforms[k], d.p) <= StairReach && d.p.y - platforms[k].max.y >= -1.5f && d.p.y - platforms[k].max.y <= 2.5f);
        for (bool changed = true; changed;)
        {
            changed = false;
            for (int k = 0; k < platforms.Count; k++)
            {
                if (useful[k]) continue;
                for (int q = 0; q < platforms.Count; q++)
                {
                    if (!useful[q]) continue;
                    float rise = platforms[q].max.y - platforms[k].max.y;
                    if (rise >= -2f && rise <= 2.2f && RectGap(platforms[k], platforms[q]) <= 3f) { useful[k] = true; changed = true; break; }
                }
            }
        }
        var entries = new List<(string name, Vector3 top, float rise)>();
        foreach (var kv in groups)
        {
            var bs = kv.Value;
            var all = bs[0]; foreach (var b in bs) all.Encapsulate(b);
            if (all.size.y < .8f) continue;
            var topB = bs.OrderByDescending(b => b.max.y).First();
            entries.Add(("stair " + kv.Key.TrimStart('/'), new Vector3(topB.center.x, topB.max.y, topB.center.z), all.max.y - floorY));
        }
        foreach (var c in room.GetComponentsInChildren<Collider>().Where(c => c.enabled && !c.isTrigger && c.CompareTag("Climbable") &&
                     c.transform != root.Find("Floor") && c.transform != root.Find("Ceiling") && !(walls && c.transform.IsChildOf(walls))))
        {
            var b = c.bounds;
            if (b.size.y < .8f || b.max.y - floorY < 1.2f) continue;
            entries.Add(("climb " + PathOf(c.transform, root), new Vector3(b.center.x, b.max.y, b.center.z), b.max.y - floorY));
        }
        foreach (var e in entries)
        {
            report.stairs++;
            var best = dests.Select(d => (d.name, dist: Vector3.Distance(d.p, e.top))).OrderBy(x => x.dist).FirstOrDefault();
            string via = null;
            if (best.name != null && best.dist <= StairReach) via = best.name;
            for (int k = 0; via == null && k < platforms.Count; k++)
            {
                if (!useful[k]) continue;
                float dy = platforms[k].max.y - e.top.y, flat = RectDistance(platforms[k], e.top);
                if ((Mathf.Abs(dy) <= .6f && flat <= 1f) || (dy >= .2f && dy <= 2.2f && flat <= 3f))
                    via = string.Format(CultureInfo.InvariantCulture, "a platform (top {0:F1} m) that leads on to an action/socket/payoff", platforms[k].max.y - floorY);
            }
            Add(report, "stair", via != null ? "PASS" : "FAIL", e.name, via ?? best.name, e.top, string.Format(CultureInfo.InvariantCulture,
                via != null ? "top landing ({0:F1} m up) reaches {1}" : "stair to nowhere: top landing ({0:F1} m up) reaches no socket, action or payoff within 3 m, directly or by one jump (nearest {1} at {2:F1} m)",
                e.rise, via ?? best.name ?? "none", best.dist));
        }
    }

    // ---------------------------------------------------------------- 5 action visibility
    static void Actions(GameObject room, TempleRoomAction[] actions, Report report)
    {
        var root = room.transform;
        var all = room.GetComponentsInChildren<Renderer>(true);
        foreach (var a in actions)
        {
            var so = new SerializedObject(a);
            if (so.FindProperty("incorrectChoice").boolValue) continue;
            report.actions++;
            var changes = new List<string>();
            var changed = new List<Renderer>();
            var moving = so.FindProperty("movingPart").objectReferenceValue as Transform;
            if (moving)
            {
                var travel = so.FindProperty("travel").vector3Value; var turn = so.FindProperty("turn").vector3Value;
                float p = Mathf.SmoothStep(0, 1, Mathf.Clamp01(VisibleWithin / .65f));
                var rs = moving.GetComponentsInChildren<Renderer>().Where(r => r.enabled && Size(r) > .1f).ToArray();
                float maxExtent = rs.Length == 0 ? 0 : rs.Max(r => r.bounds.extents.magnitude);
                float sweep = travel.magnitude * p + Mathf.Deg2Rad * turn.magnitude * p * maxExtent;
                if (rs.Length > 0 && sweep >= .05f) { changes.Add(string.Format(CultureInfo.InvariantCulture, "{0} moves {1:F2} m by 0.5 s", moving.name, sweep)); changed.AddRange(rs); }
                float full = travel.magnitude + Mathf.Deg2Rad * turn.magnitude * maxExtent;
                if (rs.Any(r => Has(r.name, ControlWords)) && full < .25f)
                    Add(report, "action", "FAIL", PathOf(moving, root), PathOf(a.transform, root), moving.position, string.Format(CultureInfo.InvariantCulture,
                        "pull/rope/chain/lever control only travels {0:F2} m when used: a real mechanism must visibly move (>= 0.25 m) and stay moved", full));
            }
            void Indicator(GameObject g, float at)
            {
                if (!g || at > VisibleWithin) return;
                var fade = g.GetComponentsInChildren<IndicatorFade>(true);
                var faded = new HashSet<Renderer>(); var fadedLights = new HashSet<Light>(); float level = 1;
                foreach (var f in fade)
                {
                    var fso = new SerializedObject(f);
                    float dur = fso.FindProperty("duration").floatValue;
                    float t = dur <= 0 ? 1 : Mathf.Clamp01((VisibleWithin - at) / dur);
                    level = Mathf.Min(level, t * t * (3 - 2 * t));
                    var rr = fso.FindProperty("renderers"); for (int i = 0; i < rr.arraySize; i++) if (rr.GetArrayElementAtIndex(i).objectReferenceValue is Renderer r) faded.Add(r);
                    var ll = fso.FindProperty("lights"); for (int i = 0; i < ll.arraySize; i++) if (ll.GetArrayElementAtIndex(i).objectReferenceValue is Light l) fadedLights.Add(l);
                }
                foreach (var r in g.GetComponentsInChildren<Renderer>(true).Where(r => r.enabled && Size(r) > .1f))
                {
                    bool fx = r.sharedMaterials.All(m => m && m.renderQueue >= 2500);
                    if (faded.Contains(r) || fx) { if (level >= .5f) { changes.Add(r.name + " fades in"); changed.Add(r); } }
                    else { changes.Add(r.name + " appears"); changed.Add(r); }
                }
                foreach (var l in g.GetComponentsInChildren<Light>(true).Where(l => l.enabled))
                {
                    float lv = fadedLights.Contains(l) ? level : 1;
                    if (lv >= .5f) changes.Add(l.name + " light on");
                    else changes.Add(string.Format(CultureInfo.InvariantCulture, "(too slow: {0} at {1:F0}% by 0.5 s)", l.name, lv * 100));
                }
            }
            Indicator(so.FindProperty("resolvedIndicator").objectReferenceValue as GameObject, 0);
            var seq = so.FindProperty("sequenceIndicators");
            for (int i = 0; i < seq.arraySize; i++) Indicator(seq.GetArrayElementAtIndex(i).objectReferenceValue as GameObject, i * .38f);
            var ev = so.FindProperty("onAuthoritativeResolve.m_PersistentCalls.m_Calls");
            if (ev != null)
                for (int i = 0; i < ev.arraySize; i++)
                {
                    var call = ev.GetArrayElementAtIndex(i);
                    var target = call.FindPropertyRelative("m_Target").objectReferenceValue;
                    string method = call.FindPropertyRelative("m_MethodName").stringValue;
                    bool arg = call.FindPropertyRelative("m_Arguments.m_BoolArgument").boolValue;
                    if (target is GameObject tg && method == "SetActive" && arg && tg.GetComponentsInChildren<Renderer>(true).Any(r => Size(r) > .1f))
                    { changes.Add(tg.name + " shown by event"); changed.AddRange(tg.GetComponentsInChildren<Renderer>(true)); }
                }
            var pos = a.transform.position;
            bool real = changes.Any(c => !c.StartsWith("("));
            var near = changed.Where(r => r).Select(r => Vector3.Distance(r.bounds.ClosestPoint(pos), pos)).DefaultIfEmpty(float.MaxValue).Min();
            // Far results still count when the player standing at the control has a clear line of sight to them.
            if (near > 10f)
            {
                var eye = pos + Vector3.up * .3f;
                foreach (var r in changed.Where(r => r))
                {
                    var target = r.bounds.center;
                    if (Vector3.Distance(eye, target) > 20f) continue;
                    var dir = target - eye;
                    var hits = Physics.RaycastAll(eye, dir.normalized, dir.magnitude, ~0, QueryTriggerInteraction.Ignore);
                    if (hits.All(h => h.collider.transform.IsChildOf(r.transform.root == r.transform ? r.transform : r.transform.parent) || h.collider.transform.IsChildOf(a.transform) ||
                                      (moving && h.collider.transform.IsChildOf(moving))))
                    { near = Mathf.Min(near, 9.99f); changes.Add(r.name + " in line of sight"); break; }
                }
            }
            string path = PathOf(a.transform, root);
            if (!real)
                Add(report, "action", "FAIL", path, null, pos, "resolve changes nothing visible within 0.5 s" + (changes.Count > 0 ? ": " + string.Join("; ", changes) : " (no moving part, indicator or event with renderers)"));
            else if (near > 10f)
                Add(report, "action", "FAIL", path, null, pos, string.Format(CultureInfo.InvariantCulture, "visible result is {0:F1} m from the control (player will not see it): {1}", near, string.Join("; ", changes)));
            else Add(report, "action", "PASS", path, null, pos, string.Join("; ", changes));
            // The payoff light is the result the player waits for: a slow fade reads as "nothing happened" in a dark room.
            foreach (var slow in changes.Where(c => c.StartsWith("(too slow")))
                Add(report, "action", "FAIL", path, null, pos, "resolve result fades in too slowly " + slow.Trim('(', ')').Substring(9) + ": reach >= 50% within 0.5 s");
            // Fake controls: a rope/chain/lever/pull beside the control that does not move on resolve.
            foreach (var r in all.Where(r => r.enabled && r.gameObject.activeInHierarchy && Has(r.name, ControlWords) && Size(r) > .1f))
            {
                if (Vector3.Distance(r.bounds.ClosestPoint(pos), pos) > .8f) continue;
                if (moving && r.transform.IsChildOf(moving)) continue;
                Add(report, "action", "FAIL", PathOf(r.transform, root), path, r.bounds.center,
                    "control prop (rope/chain/lever/pull) next to the action does not move when used: fake mechanism");
            }
        }
    }

    static float Size(Renderer r) => r.bounds.size.magnitude;
}
