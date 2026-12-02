using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Shirel.EchoRealms.Validation;

/// <summary>Room-local sampled capsule search. Does not certify climbing or multiplayer traversal.</summary>
public static class UnresolvedRouteCheck
{
    const string Player = "Assets/_Game/Player/PLAYER_master.prefab";
    const string Script = "Assets/_Game/Scripts/Editor/Room/UnresolvedRouteCheck.cs";
    const float Grid = .3f, FootGap = .045f;
    static readonly Vector3 Offset = new(0, -10000, 0);
    [Serializable] public class Target
    {
        public string name, action, role = "optional";
        public Vector3 point;
        public float radius = .8f;
        // Sockets whose approach counts as a bypass; empty = every socket.
        public string[] approachFrom = Array.Empty<string>();
        // Use the game's E-interaction reach (DoorInteractor/LevelSession: <=2.5 m flat, |dy|<=3 m, any point of a jump).
        public bool interact;
        // With interact: FAIL when the action can be pressed from a reachable foot position lower than this (room y).
        public float minFootY = -1;
    }
    [Serializable] public class Intent
    {
        public string role = "unknown", source;
        public bool socketsMustConnect = true;
        public Target[] targets = Array.Empty<Target>();
        public float[] jumpRouteElevations = Array.Empty<float>();
        // Traversal rooms: the sockets must NOT connect by walking alone.
        public bool jumpRouteRequired;
        // Optional rooms whose action payoff is something seen (a reveal), not a route or a reward.
        public bool revealPayoff;
    }
    [Serializable] public class Route
    {
        public string from, to, role;
        public float unresolved = -1, resolved = -1, lowestFoot = -1;
        public bool bypass;
        public Vector3[] path;
    }
    [Serializable] public class Report
    {
        public int schema = 1;
        public string status, prefab, dependencyHash, playerHash, checkerHash, intentPath, intentHash, jumpHash, utc;
        public int blindPresses, correctControls, incorrectControls, unresolvedNodes, resolvedNodes;
        public float grid = Grid, jumpReach, jumpApex;
        public List<Route> routes = new();
        public List<string> findings = new(), climbableNearGates = new();
    }
    public static bool IsCurrentPass(string prefab, string reportPath)
    {
        try
        {
            if (!File.Exists(reportPath) || !AssetDatabase.LoadAssetAtPath<GameObject>(prefab)) return false;
            var r = JsonUtility.FromJson<Report>(File.ReadAllText(reportPath));
            return r != null && r.schema == 1 && r.status == "PASS" && r.prefab == prefab &&
                r.dependencyHash == AssetDatabase.GetAssetDependencyHash(prefab).ToString() &&
                r.playerHash == AssetDatabase.GetAssetDependencyHash(Player).ToString() &&
                r.checkerHash == CheckerHash(prefab) && r.intentHash == Hash(r.intentPath) && r.jumpHash == Hash(StudioJumpMeasurement.Output);
        }
        catch { return false; }
    }
    static string Hash(string path) => !string.IsNullOrEmpty(path) && File.Exists(path) ? Hash128.Compute(File.ReadAllText(path)).ToString() : "";
    static string CheckerHash(string prefab) => Hash(Script) +
        (EchoValidation.IsEcho(AssetDatabase.LoadAssetAtPath<GameObject>(prefab)) ? EchoValidation.Revision(prefab) : "");
    [Serializable] public class AuditEntry { public string definition, intent, output; }
    [Serializable] public class AuditManifest { public AuditEntry[] entries; }
    [MenuItem("Tools/Reliquary/Rooms/Unresolved Route Check All Story Rooms")]
    public static void RunAll()
    {
        var manifest = JsonUtility.FromJson<AuditManifest>(File.ReadAllText("Docs/Hub/RoomStories/route-audit-manifest.json"));
        int index = 0;
        var log = new StringBuilder();
        EditorApplication.update += Next;
        void Next()
        {
            if (EditorApplication.isCompiling || EditorApplication.isPlayingOrWillChangePlaymode) { EditorApplication.update -= Next; return; }
            var item = manifest.entries[index++];
            try { log.AppendLine(Run(item.definition.Replace('\\','/'), item.intent, item.output)); }
            catch (Exception error) { log.AppendLine("ERROR " + item.definition + ": " + error); }
            File.WriteAllText("Docs/Hub/RoomStories/route-audit-progress.txt", log.ToString());
            if (index == manifest.entries.Length) { EditorApplication.update -= Next; File.AppendAllText("Docs/Hub/RoomStories/route-audit-progress.txt", "COMPLETE\n"); }
        }
    }

    [MenuItem("Tools/Reliquary/Rooms/Unresolved Route Check Selected Definition")]
    public static void RunSelected()
    {
        var definition = Selection.activeObject as RoomDefinition;
        if (!definition) throw new ArgumentException("Select a RoomDefinition.");
        var folder = "Library/RoomStudio/RouteAudit/" + definition.name;
        Directory.CreateDirectory(folder);
        Run(AssetDatabase.GetAssetPath(definition), folder + "/intent.json", folder + "/unresolved-route.json");
    }
    public static string RunForJob(string job, string version)
    {
        string folder = Path.Combine(RoomStudioTools.Jobs, job);
        return Run(RoomStudioTools.CandidateFolder(job, version) + "/Definitions/Studio_Room_Def.asset",
            Path.Combine(folder, version + "-route-intent.json"), Path.Combine(folder, version + "-unresolved-route.json"));
    }
    public static string Run(string definitionPath, string intentPath, string output)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) throw new InvalidOperationException("Run in idle Edit mode.");
        var definition = AssetDatabase.LoadAssetAtPath<RoomDefinition>(definitionPath);
        if (!definition || !definition.RoomPrefab) throw new ArgumentException("Missing definition: " + definitionPath);
        var report = new Report { prefab = AssetDatabase.GetAssetPath(definition.RoomPrefab), utc = DateTime.UtcNow.ToString("o"), intentPath = intentPath };
        report.dependencyHash = AssetDatabase.GetAssetDependencyHash(report.prefab).ToString();
        report.playerHash = AssetDatabase.GetAssetDependencyHash(Player).ToString();
        report.checkerHash = CheckerHash(report.prefab); report.intentHash = Hash(intentPath); report.jumpHash = Hash(StudioJumpMeasurement.Output);
        var intent = File.Exists(intentPath) ? JsonUtility.FromJson<Intent>(File.ReadAllText(intentPath)) : new Intent();
        var jump = File.Exists(StudioJumpMeasurement.Output) ? JsonUtility.FromJson<StudioJumpMeasurement.Measurement>(File.ReadAllText(StudioJumpMeasurement.Output)) : null;
        if (jump == null || jump.playerHash != report.playerHash || jump.reach <= 0)
        {
            report.status = "UNKNOWN"; report.findings.Add("Missing or stale PLAYER_master run-jump measurement.");
            return Save(report, output);
        }
        bool echo = EchoValidation.IsEcho(definition);
        var plan = echo ? EchoValidationPlan.Read(report.prefab) : null;
        var bake = echo ? EchoValidation.BakeHash(plan) : null;
        report.jumpReach = jump.reach; report.jumpApex = jump.apex;
        var active = SceneManager.GetActiveScene();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        try
        {
            var room = (GameObject)PrefabUtility.InstantiatePrefab(definition.RoomPrefab, scene);
            room.transform.SetPositionAndRotation(Offset, Quaternion.identity);
            // Socket preview doors are suppressed by the generator; internal gates remain active.
            var sockets = room.GetComponentsInChildren<ConnectionSocket>();
            foreach (var socket in sockets) { var door = socket.transform.Find("Door"); if (door) door.gameObject.SetActive(false); }
            var echoChecks = echo ? EchoValidation.Terrain(
                EchoValidation.Context(room, definition, plan)).Append(bake).ToList() : null;
            var routeTimer = echo ? System.Diagnostics.Stopwatch.StartNew() : null;
            var actions = room.GetComponentsInChildren<TempleRoomAction>();
            report.correctControls = actions.Count(a => !new SerializedObject(a).FindProperty("incorrectChoice").boolValue);
            report.incorrectControls = actions.Length - report.correctControls;
            report.blindPresses = actions.Length;
            report.findings.Add("Blind presses: upper bound " + report.blindPresses + " (all offered controls once, prerequisite order; wrong presses have no cost). This counts presses, not discovery or travel.");
            var targets = new List<Target>(intent.targets ?? Array.Empty<Target>());
            foreach (var target in targets) target.point += Offset;
            foreach (var a in actions)
            {
                var so = new SerializedObject(a);
                Show(so.FindProperty("resolvedIndicator").objectReferenceValue as GameObject, false);
                var sequence = so.FindProperty("sequenceIndicators");
                for (int i = 0; i < sequence.arraySize; i++) Show(sequence.GetArrayElementAtIndex(i).objectReferenceValue as GameObject, false);
                var moved = so.FindProperty("movingPart").objectReferenceValue as Transform;
                var indicator = so.FindProperty("resolvedIndicator").objectReferenceValue as GameObject;
                // Automatic wiring coverage is descriptive; only explicitly declared protected targets fail approval.
                if (!targets.Any(t => t.action == a.name))
                {
                    if (moved) targets.Add(new Target { name = a.name + " / moved piece approach", action = a.name, point = moved.position, radius = 1.2f });
                    if (indicator) targets.Add(new Target { name = a.name + " / indicator approach", action = a.name, point = indicator.transform.position, radius = 1.2f });
                    targets.Add(new Target { name = a.name + " / action", action = a.name, point = a.transform.position, interact = true });
                }
            }
            Physics.SyncTransforms();
            var physics = scene.GetPhysicsScene();
            var gates = actions.Select(a => new SerializedObject(a).FindProperty("movingPart").objectReferenceValue as Transform).Where(t => t).ToList();
            var solids = room.GetComponentsInChildren<Collider>().Where(c => c.enabled && !c.isTrigger).ToArray();
            // Floor slabs and the ceiling carry the mass-applied tag but offer no wall jump or ledge.
            foreach (var collider in solids.Where(c => c.CompareTag("Climbable") &&
                c.bounds.max.y - Offset.y > .5f && c.bounds.min.y - Offset.y < definition.RoomHeight - .3f))
            {
                foreach (var gate in gates)
                {
                    var gateColliders = gate.GetComponentsInChildren<Collider>().Where(c => c.enabled && !c.isTrigger).ToArray();
                    if (gateColliders.Length == 0) continue;
                    var bounds = gateColliders[0].bounds; foreach (var c in gateColliders) bounds.Encapsulate(c.bounds);
                    var nearest = collider.bounds.ClosestPoint(bounds.center);
                    if (Vector3.Distance(nearest, bounds.ClosestPoint(nearest)) <= 3)
                        report.climbableNearGates.Add(AnimationUtility.CalculateTransformPath(collider.transform, room.transform) + " near " + gate.name);
                }
                foreach (var t in targets.Where(t => t.role == "required"))
                    if (Vector3.Distance(collider.bounds.ClosestPoint(t.point), t.point) <= 3)
                        report.climbableNearGates.Add(collider.name + " near required " + t.name);
            }
            var starts = sockets.Select(s => new Target { name = s.name, point = s.WorldPosition - s.WorldDirection * .65f, radius = .55f }).ToArray();
            var unsolved = new Search(physics, definition, jump);
            report.unresolvedNodes = unsolved.nodes.Count;
            foreach (var start in starts)
            {
                var distances = unsolved.Distances(start.point);
                foreach (var end in starts.Where(t => t != start).Concat(targets))
                {
                    int node = unsolved.NearestReachable(end, distances);
                    var route = new Route { from = start.name, to = end.name, role = starts.Contains(end) ? "socket" : end.role,
                        unresolved = node < 0 ? -1 : distances[node], path = node < 0 ? Array.Empty<Vector3>() : unsolved.Path(node) };
                    route.lowestFoot = node < 0 || !end.interact ? -1 : unsolved.lowestFoot - Offset.y;
                    route.bypass = end.role == "required" && route.unresolved >= 0 &&
                        (end.approachFrom == null || end.approachFrom.Length == 0 || end.approachFrom.Contains(start.name));
                    if (end.interact && end.minFootY > 0 && node >= 0 && route.lowestFoot < end.minFootY - .05f)
                    {
                        route.bypass = true;
                        report.findings.Add(FormattableString.Invariant($"FAIL {end.name} can be pressed from a foot height of {route.lowestFoot:F2} m (needs >= {end.minFootY:F2} m)."));
                    }
                    report.routes.Add(route);
                }
            }
            foreach (var a in actions)
            {
                var so = new SerializedObject(a);
                if (so.FindProperty("incorrectChoice").boolValue) continue;
                var moved = so.FindProperty("movingPart").objectReferenceValue as Transform;
                if (moved) moved.SetLocalPositionAndRotation(moved.localPosition + so.FindProperty("travel").vector3Value,
                    moved.localRotation * Quaternion.Euler(so.FindProperty("turn").vector3Value));
                Show(so.FindProperty("resolvedIndicator").objectReferenceValue as GameObject, true);
            }
            Physics.SyncTransforms();
            var solved = new Search(physics, definition, jump); report.resolvedNodes = solved.nodes.Count;
            foreach (var start in starts)
            {
                var distances = solved.Distances(start.point);
                foreach (var end in starts.Where(t => t != start).Concat(targets))
                {
                    int node = solved.NearestReachable(end, distances);
                    report.routes.First(r => r.from == start.name && r.to == end.name).resolved = node < 0 ? -1 : distances[node];
                }
            }
            var elevations = intent.jumpRouteElevations ?? Array.Empty<float>();
            bool staircase = false;
            if (elevations.Length > 1 && elevations.Zip(elevations.Skip(1), (a,b) => b-a).All(r => r > 0 && r < 1) &&
                elevations.All(y => unsolved.nodes.Any(p => Mathf.Abs(p.y-Offset.y-y) < .12f)))
            {
                staircase = true;
                report.findings.Add(FormattableString.Invariant($"FAIL STAIRCASE: every authored jump rise is below 1.0 m (measured apex {jump.apex:F2} m); all supplied landing heights verified against collision support."));
            }
            if (elevations.Length > 0 || intent.jumpRouteRequired)
            {
                // A claimed jump route that the sockets do not need: connect them by walking only.
                var walkOnly = new Search(physics, definition, jump, false);
                foreach (var start in starts)
                {
                    var d = walkOnly.Distances(start.point);
                    foreach (var end in starts.Where(t => t != start))
                    {
                        int node = walkOnly.NearestReachable(end, d);
                        if (node >= 0) { staircase = true; report.findings.Add(FormattableString.Invariant($"FAIL GROUND BYPASS: {start.name} -> {end.name} connects by walking only ({d[node]:F2} m); the jump route is not needed.")); }
                    }
                }
            }
            if (report.incorrectControls > 0)
                report.findings.Add($"BRUTE FORCE: {report.incorrectControls} wrong control(s) cost nothing; pressing all {report.blindPresses} controls solves the room without reading the clue.");
            if (intent.role == "optional")
                foreach (var r in report.routes.Where(r => r.role == "socket" && r.unresolved >= 0 && r.resolved >= 0))
                    report.findings.Add(FormattableString.Invariant($"OPTIONAL BENEFIT {r.from} -> {r.to}: unresolved {r.unresolved:F2} m, resolved {r.resolved:F2} m (saves {r.unresolved - r.resolved:F2} m)."));
            // An optional gate (a moving part tall enough to block a person) that shortens no socket route and guards
            // no required target is walked around: its story payoff does not exist in the geometry.
            bool tallGate = gates.Any(g => g.GetComponentsInChildren<Collider>().Any(c => c.enabled && !c.isTrigger && c.bounds.size.y > 1.5f));
            var socketRoutes = report.routes.Where(r => r.role == "socket" && r.unresolved >= 0 && r.resolved >= 0).ToList();
            bool noBenefit = false;
            if (intent.role == "optional" && !intent.revealPayoff && tallGate && socketRoutes.Count > 0 && !report.routes.Any(r => r.role == "required") &&
                socketRoutes.All(r => r.unresolved - r.resolved < .5f))
            {
                noBenefit = true;
                report.findings.Add("FAIL NO BENEFIT: the optional gate shortens no socket route by 0.5 m or more and guards no required target; players walk around it closed.");
            }
            bool fail = staircase || noBenefit || report.routes.Any(r => r.bypass || r.role == "socket" && (r.resolved < 0 || intent.socketsMustConnect && r.unresolved < 0));
            if (report.routes.Any(r => r.bypass)) report.findings.Add("FAIL required payoff reachable with every action unresolved.");
            if (intent.role == "required" && !targets.Any(t => t.role == "required"))
            { fail = true; report.findings.Add("Required interaction has no declared protected payoff."); }
            if (echo)
            {
                echoChecks.Add(new EchoCheck { check = "unresolved_route_bypass", status = fail ? "FAIL" : "PASS",
                    milliseconds = routeTimer.Elapsed.TotalMilliseconds, samples = report.routes.Count,
                    detail = $"{report.routes.Count(r => r.bypass)} bypasses in {report.routes.Count} route pairs." });
                EchoValidation.WriteChecks(Path.ChangeExtension(output, ".echo.csv"), echoChecks);
                foreach (var check in echoChecks)
                    report.findings.Add(FormattableString.Invariant($"{check.status} {check.check} ({check.milliseconds:F2} ms): {check.detail}"));
                fail |= echoChecks.Any(c => c.status == "FAIL");
            }
            report.status = fail ? "FAIL" : intent.role == "unknown" ? "UNKNOWN" : "PASS";
            report.findings.Add("Sampled search: 0.30 m lattice; full 1.8 x 0.3 capsule, 0.35 m steps; supported walk segments at <=0.10 m, measured jump arcs. Climb risks are listed, not simulated. Negative reachability is limited by sampling; real traversal is separate.");
        }
        finally { EditorSceneManager.CloseScene(scene, true); if (active.IsValid() && active.isLoaded) SceneManager.SetActiveScene(active); }
        return Save(report, output);
    }
    static void Show(GameObject go, bool show) { if (go) go.SetActive(show); }
    static string Save(Report report, string output)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(output));
        File.WriteAllText(output, JsonUtility.ToJson(report, true));
        var md = new StringBuilder($"# {Path.GetFileNameWithoutExtension(report.prefab)} — {report.status}\n\nDependency hash: `{report.dependencyHash}`\n\n");
        md.AppendLine("| From | Target | Role | Unresolved m | Resolved m | Lowest foot m | Bypass |\n|---|---|---|---:|---:|---:|---|");
        foreach (var r in report.routes) md.AppendLine(FormattableString.Invariant($"| {r.from} | {r.to} | {r.role} | {r.unresolved:F2} | {r.resolved:F2} | {r.lowestFoot:F2} | {r.bypass} |"));
        md.AppendLine("\n-1 means no route found within the sampled search.\n");
        foreach (string f in report.findings) md.AppendLine("- " + f);
        md.AppendLine("\nClimbable colliders within 3 m:\n");
        foreach (string c in report.climbableNearGates.Distinct()) md.AppendLine("- " + c);
        File.WriteAllText(Path.ChangeExtension(output, ".md"), md.ToString());
        return report.status + " " + output;
    }

    sealed class Search
    {
        public readonly List<Vector3> nodes = new();
        readonly Dictionary<Vector2Int, List<int>> cells = new();
        readonly List<List<(int index, float cost)>> edges = new();
        readonly PhysicsScene physics;
        readonly StudioJumpMeasurement.Measurement jump;
        readonly Collider[] overlaps = new Collider[32];
        readonly RaycastHit[] hits = new RaycastHit[48];
        readonly float width, depth;
        int[] previous;
        public float lowestFoot;
        public Search(PhysicsScene physics, RoomDefinition definition, StudioJumpMeasurement.Measurement jump, bool allowJumps = true)
        {
            this.physics = physics; this.jump = jump; width = definition.RoomWidth; depth = definition.RoomDepth;
            for (int x = 0; x <= Mathf.FloorToInt(width/Grid); x++)
            for (int z = 0; z <= Mathf.FloorToInt(depth/Grid); z++)
            {
                var origin = new Vector3(-width/2+x*Grid, definition.RoomHeight+1, -depth/2+z*Grid) + Offset;
                int count = physics.Raycast(origin, Vector3.down, hits, definition.RoomHeight+14, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < count; i++)
                {
                    var hit = hits[i];
                    if (hit.normal.y < .65f || hit.point.y-Offset.y > definition.RoomHeight-.1f || !Clear(hit.point)) continue;
                    var key = new Vector2Int(x,z);
                    if (!cells.TryGetValue(key, out var list)) cells[key] = list = new List<int>();
                    if (list.Any(n => Mathf.Abs(nodes[n].y-hit.point.y) < .1f)) continue;
                    list.Add(nodes.Count); nodes.Add(hit.point); edges.Add(new List<(int,float)>());
                }
            }
            foreach (var cell in cells)
            foreach (int a in cell.Value)
            for (int dx=-1; dx<=1; dx++) for(int dz=-1; dz<=1; dz++)
            {
                if (dx==0 && dz==0 || !cells.TryGetValue(cell.Key+new Vector2Int(dx,dz), out var list)) continue;
                foreach(int b in list) if (Mathf.Abs(nodes[b].y-nodes[a].y) <= jump.step+.015f && Walk(nodes[a],nodes[b]))
                    edges[a].Add((b,Vector3.Distance(nodes[a],nodes[b])));
            }
            // Jump edges connect walk components. Interior nodes remain available as takeoff points.
            var components = Enumerable.Repeat(-1,nodes.Count).ToArray(); int component=0;
            for(int i=0;i<nodes.Count;i++) if(components[i]<0)
            {
                var q=new Queue<int>(); q.Enqueue(i); components[i]=component;
                while(q.Count>0) { int a=q.Dequeue(); foreach(var e in edges[a]) if(components[e.index]<0) { components[e.index]=component; q.Enqueue(e.index); } }
                component++;
            }
            if (!allowJumps) return;
            int reach = Mathf.CeilToInt(jump.reach/Grid);
            foreach(var cell in cells) foreach(int a in cell.Value)
            for(int dx=-reach;dx<=reach;dx+=2) for(int dz=-reach;dz<=reach;dz+=2)
            {
                if (dx*dx+dz*dz>reach*reach || !cells.TryGetValue(cell.Key+new Vector2Int(dx,dz),out var list)) continue;
                foreach(int b in list)
                {
                    if(components[a]==components[b] || nodes[b].y-nodes[a].y>jump.apex) continue;
                    // Lower landings: running jump or walk-off drop (one way).
                    if(nodes[b].y<nodes[a].y-.1f ? Drop(nodes[a],nodes[b]) : Jump(nodes[a],nodes[b])) edges[a].Add((b,Vector3.Distance(nodes[a],nodes[b])));
                }
            }
        }
        bool Clear(Vector3 foot) => physics.OverlapCapsule(foot+Vector3.up*(jump.radius+FootGap),
            foot+Vector3.up*(jump.capsuleHeight-jump.radius+FootGap),jump.radius,overlaps,~0,QueryTriggerInteraction.Ignore)==0;
        bool Walk(Vector3 a,Vector3 b)
        {
            int steps=Mathf.CeilToInt(Vector3.Distance(a,b)/.1f);
            for(int i=0;i<=steps;i++)
            {
                var p=Vector3.Lerp(a,b,(float)i/steps); p.y=Mathf.Max(a.y,b.y);
                if(!Clear(p) || !physics.Raycast(p+Vector3.up*.08f,Vector3.down,out var hit,jump.step+.15f,~0,QueryTriggerInteraction.Ignore) || hit.normal.y<.65f) return false;
            }
            return true;
        }
        bool Jump(Vector3 a,Vector3 b)
        {
            float dy=b.y-a.y, flat=Vector3.ProjectOnPlane(b-a,Vector3.up).magnitude;
            var samples=jump.samples; float landing=jump.reach;
            int apex=0; for(int i=1;i<samples.Count;i++) if(samples[i].height>samples[apex].height) apex=i;
            for(int i=apex+1;i<samples.Count;i++) if(samples[i].height<=dy)
            { landing=Mathf.Lerp(samples[i-1].distance,samples[i].distance,Mathf.InverseLerp(samples[i-1].height,samples[i].height,dy)); break; }
            if(flat<.4f || flat>landing+.05f) return false;
            Vector3 prev=a;
            foreach(var s in samples)
            {
                if(s.distance>landing) break;
                Vector3 p=Vector3.Lerp(a,b,s.distance/landing); p.y=a.y+s.height;
                int steps=Mathf.Max(1,Mathf.CeilToInt(Vector3.Distance(prev,p)/.1f));
                for(int i=1;i<=steps;i++) if(!Clear(Vector3.Lerp(prev,p,(float)i/steps))) return false;
                prev=p;
            }
            return Clear(b);
        }
        bool Drop(Vector3 a,Vector3 b)
        {
            var flatVector=Vector3.ProjectOnPlane(b-a,Vector3.up); float flat=flatVector.magnitude;
            if(flat<.4f || flat>jump.reach) return false;
            var dir=flatVector/flat; Vector3 prev=a;
            foreach(var s in jump.samples)
            {
                float along=Mathf.Min(s.distance,flat);
                var p=a+dir*along+Vector3.up*Mathf.Max(s.height,b.y-a.y);
                int steps=Mathf.Max(1,Mathf.CeilToInt(Vector3.Distance(prev,p)/.1f));
                for(int i=1;i<=steps;i++) if(!Clear(Vector3.Lerp(prev,p,(float)i/steps))) return false;
                prev=p; if(s.distance>=flat) break;
            }
            for(float y=prev.y;y>b.y;y-=.1f) if(!Clear(new Vector3(b.x,y,b.z))) return false;
            return Clear(b);
        }
        public float[] Distances(Vector3 start)
        {
            var d=Enumerable.Repeat(float.PositiveInfinity,nodes.Count).ToArray(); previous=Enumerable.Repeat(-1,nodes.Count).ToArray();
            int source=-1; float best=.9f;
            for(int i=0;i<nodes.Count;i++) { float distance=Vector3.Distance(nodes[i],start); if(distance<best){source=i;best=distance;} }
            if(source<0)return d;
            var queue=new SortedSet<(float cost,int id)>(); d[source]=best;queue.Add((best,source));
            while(queue.Count>0)
            {
                var item=queue.Min;queue.Remove(item);
                foreach(var e in edges[item.id]) if(d[e.index]>item.cost+e.cost)
                { queue.Remove((d[e.index],e.index)); d[e.index]=item.cost+e.cost;previous[e.index]=item.id;queue.Add((d[e.index],e.index)); }
            }
            return d;
        }
        public int NearestReachable(Target target,float[] distances)
        {
            int result=-1; float best=float.PositiveInfinity; lowestFoot=float.PositiveInfinity;
            if(target.interact)
            {
                for(int i=0;i<nodes.Count;i++)
                {
                    if(float.IsInfinity(distances[i])) continue;
                    var delta=target.point-nodes[i];
                    // Pressable standing or anywhere up a jump: foot y in [node, node+apex] within 3 m of the action.
                    if(new Vector2(delta.x,delta.z).magnitude>2.5f || delta.y>3f+jump.apex || delta.y< -3f) continue;
                    lowestFoot=Mathf.Min(lowestFoot,nodes[i].y);
                    if(distances[i]<best){result=i;best=distances[i];}
                }
                return result;
            }
            for(int i=0;i<nodes.Count;i++)
            {
                var delta=nodes[i]-target.point;
                // Declared targets are feet locations; auto action/indicator targets allow approaching underneath.
                float vertical=target.name.Contains(" / ") ? 3.5f : .45f;
                if(Mathf.Abs(delta.y)>vertical || Vector3.ProjectOnPlane(delta,Vector3.up).magnitude>target.radius || distances[i]>=best)continue;
                result=i;best=distances[i];
            }
            return result;
        }
        public Vector3[] Path(int node)
        {
            var path=new List<Vector3>(); for(int n=node;n>=0;n=previous[n])path.Add(nodes[n]-Offset); path.Reverse();return path.ToArray();
        }
    }
}
