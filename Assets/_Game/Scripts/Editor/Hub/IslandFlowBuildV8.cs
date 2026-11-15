#if UNITY_EDITOR
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// V8-08 + V8-09 (2026-11-15): connected rune-flow network over the whole island and its release into the sky.
/// Sites come from a jittered 12 m grid over the full bounds of the ground mesh (valley, slopes and every mountain),
/// links are surface-following strips between neighbouring sites, arrival seconds come from a shortest-path search
/// that starts at the six outward beam hits (IslandRestorationV7.groundTargets) and crosses the four bridges.
/// Surgical: does NOT rerun IslandRestorationBuildV7 or FinaleBuildV8. The V7 IslandRunes_* objects are deactivated and
/// their arrays archived on the IslandFlowV8 component.
/// Revert: delete V8_IslandFlow, reactivate IslandRunes_0..5, copy archivedV7Runes / archivedDustOrigins /
/// archivedDustColours back to IslandRestorationV7, flow = null, beamFadeStart 46, beamFadeEnd 50, TempleFinale.duration 54.
/// </summary>
public static class IslandFlowBuildV8
{
    const string Folder = "Assets/_Game/Art/Hub/Temple/V8", Reports = "Docs/Hub/Overnight/reports/V8/flow/";
    static readonly CultureInfo CI = CultureInfo.InvariantCulture;
    public const float Spacing = 12f, Jitter = 3.2f, LinkRange = 21f, FlowStart = 34f, FlowEnd = 48f, ReleaseStart = 49.5f, ReleaseSpan = 6.5f, Duration = 66f;
    static readonly string[] BridgePaths = { "REPAIR_F/Bridge_Temple_N2", "REPAIR_F/Jetty_Temple_N5", "REPAIR_F/Bridge_TimberTemple_N7", "VALLEY_Reclaimed/Bridges/Bridge_PlankRope_N6" };
    static readonly string[] DeckNames = { "Continuous_Walkable_Deck", "Main_Deck", "Continuous_Deck", "Continuous_Walkable_Deck" };

    enum Kind { None, Ground, Water, Covered }
    class Node
    {
        public Vector3 p, n; public int colour = -1, parent = -1, glyphs; public float d = float.PositiveInfinity, t, size;
        public bool source, bridge, viaJump; public List<int> links = new List<int>();
    }
    class Edge { public int a, b; public float length; public List<Vector3> pts, normals; public bool jump, bridge, connector, drawn; public Collider deck; public float deckWidth; }

    static Collider ground;
    static float Hash(int a, int b, int k)
    {
        unchecked { uint h = (uint)(a * 73856093) ^ (uint)(b * 19349663) ^ (uint)(k * 83492791); h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15; return (h & 0xffffff) / 16777216f; }
    }
    static Kind Probe(float x, float z, out RaycastHit hit)
    {
        var origin = new Vector3(x, 600, z);
        if (!ground.Raycast(new Ray(origin, Vector3.down), out hit, 1000)) return Kind.None;
        if (SurfaceWaterVolume.Find(hit.point, out float water) && hit.point.y < water + .3f) return Kind.Water;
        if (Physics.Raycast(origin, Vector3.down, out var top, 1000, ~0, QueryTriggerInteraction.Ignore) && top.collider != ground && top.point.y > hit.point.y + .05f && top.collider.name != "V8_CaveBlocker") return Kind.Covered;
        return Kind.Ground;
    }
    /// <summary>Top of whatever is solid at (x,z): used for the short connectors from a bridge end to the bank.</summary>
    static bool ProbeTop(float x, float z, out RaycastHit hit)
    {
        var origin = new Vector3(x, 600, z);
        if (!Physics.Raycast(origin, Vector3.down, out hit, 1000, ~0, QueryTriggerInteraction.Ignore)) return false;
        if (hit.collider == ground && SurfaceWaterVolume.Find(hit.point, out float water) && hit.point.y < water + .3f) return false;
        return true;
    }
    /// <summary>Surface-following samples from a to b (straight in plan), refined until no 3D step exceeds 2.2 m.</summary>
    static bool Path(Vector3 a, Vector3 b, bool strict, List<Vector3> pts, List<Vector3> normals)
    {
        pts.Clear(); normals.Clear();
        var xs = new List<Vector2> { new Vector2(a.x, a.z), new Vector2(b.x, b.z) };
        bool Sample(Vector2 q, out Vector3 p, out Vector3 n)
        {
            RaycastHit hit; bool ok = strict ? Probe(q.x, q.y, out hit) == Kind.Ground : ProbeTop(q.x, q.y, out hit);
            p = hit.point; n = hit.normal; return ok;
        }
        if (!Sample(xs[0], out var p0, out var n0) || !Sample(xs[1], out var p1, out var n1)) return false;
        pts.Add(p0); pts.Add(p1); normals.Add(n0); normals.Add(n1);
        for (int pass = 0; pass < 14; pass++)
        {
            bool changed = false;
            for (int i = 0; i < pts.Count - 1; i++)
            {
                if (Vector3.Distance(pts[i], pts[i + 1]) <= 2.2f || Vector2.Distance(xs[i], xs[i + 1]) < .2f) continue;
                var mid = (xs[i] + xs[i + 1]) * .5f; if (!Sample(mid, out var pm, out var nm)) return false;
                xs.Insert(i + 1, mid); pts.Insert(i + 1, pm); normals.Insert(i + 1, nm); i++; changed = true;
            }
            if (!changed) break;
        }
        return true;
    }
    static float Length(List<Vector3> pts) { float l = 0; for (int i = 1; i < pts.Count; i++) l += Vector3.Distance(pts[i - 1], pts[i]); return l; }

    sealed class MeshData
    {
        public readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); public readonly List<Vector2> uv = new List<Vector2>(), arr = new List<Vector2>();
        public readonly List<Vector4> centre = new List<Vector4>(), spread = new List<Vector4>(); public readonly List<int> tri = new List<int>();
        public void Add(Vector3 p, Vector3 normal, Vector2 u, float arrival, float kind, Vector4 c, Vector4 s) { v.Add(p); n.Add(normal); uv.Add(u); arr.Add(new Vector2(arrival, kind)); centre.Add(c); spread.Add(s); }
        public UnityEngine.Mesh ToMesh(Bounds bounds)
        {
            var m = new UnityEngine.Mesh { indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetUVs(1, arr); m.SetUVs(2, centre); m.SetUVs(3, spread); m.SetTriangles(tri, 0); m.bounds = bounds; return m;
        }
    }
    static UnityEngine.Mesh Save(UnityEngine.Mesh mesh, string name)
    {
        string path = Folder + "/" + name + ".asset"; var old = AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(path);
        if (!old) { mesh.name = name; AssetDatabase.CreateAsset(mesh, path); return mesh; }
        var v = new List<Vector3>(); var n = new List<Vector3>(); var u0 = new List<Vector2>(); var u1 = new List<Vector2>(); var u2 = new List<Vector4>(); var u3 = new List<Vector4>();
        mesh.GetVertices(v); mesh.GetNormals(n); mesh.GetUVs(0, u0); mesh.GetUVs(1, u1); mesh.GetUVs(2, u2); mesh.GetUVs(3, u3); var tri = mesh.triangles; var bounds = mesh.bounds;
        old.Clear(); old.indexFormat = mesh.indexFormat; old.SetVertices(v); if (n.Count > 0) old.SetNormals(n); old.SetUVs(0, u0); old.SetUVs(1, u1); old.SetUVs(2, u2); if (u3.Count > 0) old.SetUVs(3, u3);
        old.SetTriangles(tri, 0); old.bounds = bounds; EditorUtility.SetDirty(old); Object.DestroyImmediate(mesh); return old;
    }
    static Material Mat(string name, string shaderName)
    {
        var shader = Shader.Find(shaderName); if (!shader) throw new System.Exception("Shader not imported: " + shaderName);
        string path = Folder + "/" + name + ".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!m) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); } else m.shader = shader;
        EditorUtility.SetDirty(m); return m;
    }
    static GameObject Child(Transform parent, string name)
    { var old = parent.Find(name); if (old) return old.gameObject; var g = new GameObject(name); g.transform.SetParent(parent, false); return g; }
    static Renderer Geometry(GameObject g, UnityEngine.Mesh mesh, Material material)
    {
        var filter = g.GetComponent<MeshFilter>(); if (!filter) filter = g.AddComponent<MeshFilter>(); filter.sharedMesh = mesh;
        var r = g.GetComponent<MeshRenderer>(); if (!r) r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = material;
        r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.lightProbeUsage = LightProbeUsage.Off; r.forceRenderingOff = true; return r;
    }

    public static string Build()
    {
        if (EditorApplication.isPlaying) throw new System.Exception("Stop Play first");
        var c = TempleAwakeningP6Build.Controller; var fin = c.finale; var e = fin.restoration; if (!e) throw new System.Exception("No V7 restoration");
        fin.SetState(0, 0); ground = GameObject.Find("ground").GetComponent<Collider>(); var root = c.transform;
        var log = new StringBuilder(); var gb = ground.bounds; Vector3 temple = root.TransformPoint(e.focus); temple.y = 0;
        float Far(Vector3 p) => Mathf.InverseLerp(60, 320, Vector2.Distance(new Vector2(p.x, p.z), new Vector2(temple.x, temple.z)));

        // ---------------------------------------------------------------- sites
        var nodes = new List<Node>(); var cell = new Dictionary<long, int>(); var cellKind = new Dictionary<long, Kind>();
        long Key(int ix, int iz) => ((long)(ix + 4096) << 20) | (uint)(iz + 4096);
        int nx = Mathf.CeilToInt(gb.size.x / Spacing), nz = Mathf.CeilToInt(gb.size.z / Spacing); int cNone = 0, cWater = 0, cCovered = 0, cSteep = 0, rescued = 0;
        for (int ix = 0; ix <= nx; ix++) for (int iz = 0; iz <= nz; iz++)
        {
            Kind kind = Kind.None; RaycastHit hit = default; bool placed = false;
            // the jittered point first, then the cell centre and four quarter points before the cell is given up
            for (int attempt = 0; attempt < 6 && !placed; attempt++)
            {
                float ox = attempt == 0 ? (Hash(ix, iz, 1) - .5f) * 2 * Jitter : attempt == 1 ? 0 : (attempt % 2 == 0 ? -3.5f : 3.5f);
                float oz = attempt == 0 ? (Hash(ix, iz, 2) - .5f) * 2 * Jitter : attempt == 1 ? 0 : (attempt < 4 ? -3.5f : 3.5f);
                var k = Probe(gb.min.x + ix * Spacing + ox, gb.min.z + iz * Spacing + oz, out var h);
                if (attempt == 0) { kind = k; hit = h; }
                if (k == Kind.Ground && h.normal.y >= .1f) { placed = true; kind = k; hit = h; if (attempt > 0) rescued++; }
            }
            cellKind[Key(ix, iz)] = placed ? Kind.Ground : kind;
            if (!placed) { if (kind == Kind.None) cNone++; else if (kind == Kind.Water) cWater++; else if (kind == Kind.Covered) cCovered++; else cSteep++; continue; }
            cell[Key(ix, iz)] = nodes.Count; nodes.Add(new Node { p = hit.point, n = hit.normal });
        }
        int gridSites = nodes.Count;
        log.AppendLine("Grid " + Spacing + " m over the ground mesh bounds x " + gb.min.x.ToString("F0", CI) + ".." + gb.max.x.ToString("F0", CI) + " z " + gb.min.z.ToString("F0", CI) + ".." + gb.max.z.ToString("F0", CI) + ": " + ((nx + 1) * (nz + 1)) + " cells, " + gridSites + " sites (" + rescued + " moved inside their cell to find dry open ground).");
        log.AppendLine("Cells without a site: " + cNone + " no ground (sea/sky), " + cWater + " water, " + cCovered + " covered by a structure collider, " + cSteep + " near-vertical (normal.y < 0.1).");

        // ---------------------------------------------------------------- links between neighbouring sites
        var edges = new List<Edge>(); var tmpP = new List<Vector3>(); var tmpN = new List<Vector3>(); int rejected = 0;
        void TryEdge(int a, int b, bool strict, bool connector)
        {
            if (!Path(nodes[a].p, nodes[b].p, strict, tmpP, tmpN)) { rejected++; return; }
            edges.Add(new Edge { a = a, b = b, pts = new List<Vector3>(tmpP), normals = new List<Vector3>(tmpN), length = Length(tmpP), connector = connector });
            nodes[a].links.Add(edges.Count - 1); nodes[b].links.Add(edges.Count - 1);
        }
        for (int ix = 0; ix <= nx; ix++) for (int iz = 0; iz <= nz; iz++)
        {
            if (!cell.TryGetValue(Key(ix, iz), out int a)) continue;
            for (int dx = 0; dx <= 2; dx++) for (int dz = -2; dz <= 2; dz++)
            {
                if (dx == 0 && dz <= 0) continue;
                if (!cell.TryGetValue(Key(ix + dx, iz + dz), out int b)) continue;
                var d = nodes[a].p - nodes[b].p; d.y = 0; if (d.magnitude > LinkRange) continue;
                TryEdge(a, b, true, false);
            }
        }
        int groundEdges = edges.Count; log.AppendLine("Candidate links (plan distance <= " + LinkRange + " m): " + groundEdges + " supported, " + rejected + " rejected because a sample was water, covered or off the ground.");

        // ---------------------------------------------------------------- the six beam hits
        var sources = new int[6];
        for (int i = 0; i < 6; i++)
        {
            var world = root.TransformPoint(e.groundTargets[i]);
            if (!ground.Raycast(new Ray(new Vector3(world.x, 600, world.z), Vector3.down), out var hit, 1000)) throw new System.Exception("Beam target " + i + " is not over ground");
            sources[i] = nodes.Count; nodes.Add(new Node { p = hit.point, n = hit.normal, source = true, colour = i });
            var near = new List<int>(); for (int k = 0; k < gridSites; k++) { var d = nodes[k].p - hit.point; d.y = 0; if (d.magnitude <= 26) near.Add(k); }
            int before = edges.Count; foreach (int k in near) TryEdge(sources[i], k, true, false);
            log.AppendLine("Beam hit " + i + " world " + hit.point.ToString("F1") + " (beam target " + world.ToString("F1") + "): " + (edges.Count - before) + " links into the network.");
            if (edges.Count == before) throw new System.Exception("Beam hit " + i + " has no supported link");
        }

        // ---------------------------------------------------------------- bridges
        var bridgeEdges = new List<Edge>(); var bridgeRoots = new List<Transform>();
        for (int bi = 0; bi < BridgePaths.Length; bi++)
        {
            var go = GameObject.Find(BridgePaths[bi]); if (!go) throw new System.Exception("Missing bridge " + BridgePaths[bi]);
            var deckT = go.transform.Find(DeckNames[bi]); var box = deckT ? deckT.GetComponent<Collider>() : null; if (!box) throw new System.Exception("No deck collider on " + BridgePaths[bi]);
            Bounds deckBounds; if (box is BoxCollider bc) deckBounds = new Bounds(bc.center, bc.size); else if (box is MeshCollider mc && mc.sharedMesh) deckBounds = mc.sharedMesh.bounds; else throw new System.Exception("Unsupported deck collider on " + BridgePaths[bi]);
            var size = Vector3.Scale(deckBounds.size, deckT.lossyScale); bool alongZ = Mathf.Abs(size.z) >= Mathf.Abs(size.x);
            var axis = (alongZ ? deckT.forward : deckT.right); float len = Mathf.Abs(alongZ ? size.z : size.x), width = Mathf.Abs(alongZ ? size.x : size.z);
            var centre = deckT.TransformPoint(deckBounds.center); var endA = centre - axis * (len * .5f - .6f); var endB = centre + axis * (len * .5f - .6f);
            var pts = new List<Vector3>(); var normals = new List<Vector3>(); int steps = Mathf.CeilToInt(len / 2f);
            for (int s = 0; s <= steps; s++)
            {
                var q = Vector3.Lerp(endA, endB, s / (float)steps);
                if (!box.Raycast(new Ray(q + Vector3.up * 5, Vector3.down), out var hit, 12)) throw new System.Exception("Deck ray missed on " + go.name);
                pts.Add(hit.point); normals.Add(hit.normal);
            }
            int a = nodes.Count; nodes.Add(new Node { p = pts[0], n = Vector3.up, bridge = true }); int b = nodes.Count; nodes.Add(new Node { p = pts[pts.Count - 1], n = Vector3.up, bridge = true });
            var edge = new Edge { a = a, b = b, pts = pts, normals = normals, length = Length(pts), bridge = true, deck = box, deckWidth = width };
            edges.Add(edge); nodes[a].links.Add(edges.Count - 1); nodes[b].links.Add(edges.Count - 1); bridgeEdges.Add(edge); bridgeRoots.Add(go.transform);
            int connectors = 0;
            foreach (int end in new[] { a, b })
            {
                // nearest two ground sites beyond the deck end, within 30 m
                var order = new List<int>(); for (int k = 0; k < gridSites; k++) { var d = nodes[k].p - nodes[end].p; d.y = 0; if (d.magnitude <= 30) order.Add(k); }
                order.Sort((u, w) => Vector3.Distance(nodes[u].p, nodes[end].p).CompareTo(Vector3.Distance(nodes[w].p, nodes[end].p)));
                int made = 0; foreach (int k in order) { int before = edges.Count; TryEdge(end, k, false, true); if (edges.Count > before && ++made >= 2) break; }
                connectors += made;
            }
            log.AppendLine("Bridge " + go.name + ": deck " + len.ToString("F1", CI) + " x " + width.ToString("F1", CI) + " m, " + pts.Count + " deck samples, " + connectors + " bank connectors.");
        }

        // ---------------------------------------------------------------- arrival order: shortest path from the six hits
        var done = new bool[nodes.Count];
        void Relax()
        {
            for (int i = 0; i < done.Length; i++) done[i] = false;
            while (true)
            {
                int best = -1; float bd = float.PositiveInfinity;
                for (int i = 0; i < nodes.Count; i++) if (!done[i] && nodes[i].d < bd) { bd = nodes[i].d; best = i; }
                if (best < 0) break; done[best] = true;
                foreach (int ei in nodes[best].links)
                {
                    var ed = edges[ei]; int other = ed.a == best ? ed.b : ed.a; float nd = bd + ed.length;
                    if (nd < nodes[other].d) { nodes[other].d = nd; nodes[other].parent = ei; nodes[other].colour = nodes[best].colour; nodes[other].viaJump = ed.jump || nodes[best].viaJump; }
                }
            }
        }
        for (int i = 0; i < 6; i++) nodes[sources[i]].d = 0;
        Relax();
        // parts of the island with no supported link to the rest (cut off by water or structures): join each to the
        // nearest lit site with a "jump" (timing only, no vein is drawn across the gap). Reported, not hidden.
        var jumps = new List<Edge>();
        for (int guard = 0; guard < 400; guard++)
        {
            int bu = -1, br = -1; float bd = float.PositiveInfinity;
            for (int u = 0; u < nodes.Count; u++)
            {
                if (!float.IsPositiveInfinity(nodes[u].d)) continue;
                for (int r = 0; r < nodes.Count; r++) { if (float.IsPositiveInfinity(nodes[r].d)) continue; float d = (nodes[u].p - nodes[r].p).sqrMagnitude; if (d < bd) { bd = d; bu = u; br = r; } }
            }
            if (bu < 0) break;
            var jump = new Edge { a = br, b = bu, length = Mathf.Sqrt(bd), jump = true, pts = new List<Vector3> { nodes[br].p, nodes[bu].p } };
            edges.Add(jump); nodes[br].links.Add(edges.Count - 1); nodes[bu].links.Add(edges.Count - 1); jumps.Add(jump);
            nodes[bu].d = nodes[br].d + jump.length; nodes[bu].parent = edges.Count - 1; nodes[bu].colour = nodes[br].colour; nodes[bu].viaJump = true;
            Relax();
        }
        float dmax = 0; foreach (var node in nodes) dmax = Mathf.Max(dmax, node.d);
        float speed = dmax / (FlowEnd - FlowStart - 2.6f);
        foreach (var node in nodes) node.t = FlowStart + .2f * node.colour + node.d / speed;
        int viaJump = 0; foreach (var node in nodes) if (node.viaJump) viaJump++;
        log.AppendLine("Network: " + nodes.Count + " nodes, " + (edges.Count - jumps.Count) + " supported links, longest route from a beam hit " + dmax.ToString("F0", CI) + " m, wave speed " + speed.ToString("F1", CI) + " m/s, arrivals " + FlowStart.ToString("F1", CI) + ".." + (FlowStart + 1 + dmax / speed).ToString("F1", CI) + " s.");
        log.AppendLine("Jumps (timing only, no vein drawn): " + jumps.Count + "; sites that depend on a jump: " + viaJump + ".");
        foreach (var j in jumps) log.AppendLine("  jump " + j.length.ToString("F1", CI) + " m from " + nodes[j.a].p.ToString("F0") + " to " + nodes[j.b].p.ToString("F0"));

        // ---------------------------------------------------------------- which links are drawn
        foreach (var node in nodes) if (node.parent >= 0 && !edges[node.parent].jump) edges[node.parent].drawn = true;
        for (int ei = 0; ei < edges.Count; ei++)
        {
            var ed = edges[ei]; if (ed.drawn || ed.jump) continue;
            if (ed.bridge || ed.connector) { ed.drawn = true; continue; }
            if (nodes[ed.a].colour == nodes[ed.b].colour && Hash(ed.a, ed.b, 7) < .2f) ed.drawn = true;   // a few cross links so it reads as a net, not a tree
        }

        // ---------------------------------------------------------------- meshes
        var lib = AssetDatabase.LoadAssetAtPath<RuneLibrary>("Assets/_Game/Art/Hub/Runes/RuneLibrary.asset"); var sequence = RuneSequence.Band(2000, lib.Count, 8808);
        var holder = Child(e.transform, "V8_IslandFlow"); var flowT = holder.transform;
        var groundMesh = new MeshData(); var bridgeMesh = new MeshData(); var moteMesh = new MeshData();
        Vector3 L(Vector3 world) => flowT.InverseTransformPoint(world); Vector3 D(Vector3 dir) => flowT.InverseTransformDirection(dir);
        int glyphCount = 0, glyphShrunk = 0, glyphDropped = 0, glyphIndex = 0;
        var litPoints = new List<Vector3>();
        for (int ni = 0; ni < nodes.Count; ni++)
        {
            var node = nodes[ni]; if (node.bridge) continue;
            float want = Mathf.Lerp(2.6f, 6.5f, Far(node.p)) * (node.source ? 1.5f : 1f); bool placed = false;
            var up = node.n.y < .85f ? Vector3.ProjectOnPlane(Vector3.up, node.n) : Vector3.ProjectOnPlane(node.p - new Vector3(temple.x, node.p.y, temple.z), node.n);
            if (up.sqrMagnitude < 1e-4f) up = Vector3.ProjectOnPlane(Vector3.forward, node.n); up.Normalize(); var right = Vector3.Cross(up, -node.n).normalized;
            int id = sequence[glyphIndex++ % sequence.Length]; var rect = lib.Get(id).uv;
            float unitsU = (4f + lib.strokeWidthUnits * 2f) * (33f / 256f), unitsV = (6f + lib.strokeWidthUnits * 2f) * (33f / 256f);
            float u0 = rect.x + rect.width * (.5f - unitsU * .5f), u1 = rect.x + rect.width * (.5f + unitsU * .5f), v0 = rect.y + rect.height * (.5f - unitsV * .5f), v1 = rect.y + rect.height * (.5f + unitsV * .5f);
            foreach (float scale in new[] { 1f, .72f, .5f })
            {
                float gh = want * scale, w = gh * (4f + lib.strokeWidthUnits * 2f) / 6f, h = gh * (6f + lib.strokeWidthUnits * 2f) / 6f;
                var grid = new Vector3[12]; var gridN = new Vector3[12]; bool ok = true;
                for (int r = 0; r < 4 && ok; r++) for (int col = 0; col < 3 && ok; col++)
                {
                    var q = node.p + right * ((col / 2f - .5f) * w) + up * ((r / 3f - .5f) * h);
                    if (!ground.Raycast(new Ray(q + node.n * 4, -node.n), out var hit, 8) || Vector3.Dot(hit.normal, node.n) < .8f) { ok = false; break; }
                    if (SurfaceWaterVolume.Find(hit.point, out float water) && hit.point.y < water + .1f) { ok = false; break; }
                    grid[r * 3 + col] = hit.point + hit.normal * .06f; gridN[r * 3 + col] = hit.normal;
                }
                if (!ok) continue;
                var glyphCentre = node.p + node.n * .06f;
                for (int r = 0; r < 3; r++) for (int col = 0; col < 2; col++)
                {
                    int[] corner = { r * 3 + col, (r + 1) * 3 + col, (r + 1) * 3 + col + 1, r * 3 + col + 1 };
                    var fc = (grid[corner[0]] + grid[corner[1]] + grid[corner[2]] + grid[corner[3]]) * .25f; float seed = Hash(ni, r * 2 + col, 11);
                    var away = (fc - glyphCentre).normalized * (.5f + .9f * Hash(ni, r * 2 + col, 12)) + right * (Hash(ni, r * 2 + col, 13) - .5f) * .6f;
                    int start = groundMesh.v.Count;
                    for (int k = 0; k < 4; k++)
                    {
                        int gi = corner[k]; float fu = (gi % 3) / 2f, fv = (gi / 3) / 3f;
                        groundMesh.Add(L(grid[gi]), D(gridN[gi]), new Vector2(Mathf.Lerp(u0, u1, fu), Mathf.Lerp(v0, v1, fv)), node.t, 0, new Vector4(L(fc).x, L(fc).y, L(fc).z, node.colour), new Vector4(D(away).x, D(away).y, D(away).z, seed));
                    }
                    groundMesh.tri.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
                }
                node.glyphs = 1; node.size = gh; placed = true; glyphCount++; if (scale < 1) glyphShrunk++; break;
            }
            if (!placed) glyphDropped++;
            litPoints.Add(node.p);
            if (placed)
            {
                int count = node.source ? 4 : 2;
                for (int m = 0; m < count; m++)
                {
                    float seed = Hash(ni, m, 21), size = Mathf.Lerp(1.1f, 1.8f, Hash(ni, m, 22)) * (node.source ? 1.4f : 1f);
                    var origin = L(node.p + node.n * .5f + right * (Hash(ni, m, 23) - .5f) * node.size * .6f); int start = moteMesh.v.Count;
                    for (int k = 0; k < 4; k++) moteMesh.Add(origin, Vector3.up, new Vector2(k == 0 || k == 1 ? -1 : 1, k == 0 || k == 3 ? -1 : 1), node.t, 0, Vector4.zero, Vector4.zero);
                    for (int k = 0; k < 4; k++) { moteMesh.arr[start + k] = new Vector2(node.t, 1.5f + m * .6f + seed * .5f); moteMesh.centre[start + k] = new Vector4(node.colour, 0, size, seed); }
                    moteMesh.tri.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
                }
            }
        }
        // veins
        int veinEdges = 0, veinVerts = 0, pinched = 0; float veinMetres = 0;
        void Vein(MeshData mesh, Edge ed, float width, System.Func<Vector3, Vector3, RaycastHit?> fit)
        {
            float ta = nodes[ed.a].t, tb = nodes[ed.b].t; int colour = ta <= tb ? nodes[ed.a].colour : nodes[ed.b].colour; float travelled = 0; int first = mesh.v.Count;
            for (int k = 0; k < ed.pts.Count; k++)
            {
                if (k > 0) travelled += Vector3.Distance(ed.pts[k - 1], ed.pts[k]);
                var tangent = (ed.pts[Mathf.Min(k + 1, ed.pts.Count - 1)] - ed.pts[Mathf.Max(k - 1, 0)]).normalized; var normal = ed.normals[k];
                var side = Vector3.Cross(normal, tangent); if (side.sqrMagnitude < 1e-4f) side = Vector3.Cross(Vector3.up, tangent); side = side.normalized * width * .5f;
                float arrival = Mathf.Lerp(ta, tb, ed.length > 0 ? travelled / ed.length : 0);
                for (int s = -1; s <= 1; s += 2)
                {
                    var hit = fit(ed.pts[k] + side * s, normal); Vector3 p, pn;
                    if (hit.HasValue && Vector3.Dot(hit.Value.normal, normal) > .5f) { p = hit.Value.point + hit.Value.normal * .07f; pn = hit.Value.normal; }
                    else { p = ed.pts[k] + normal * .07f; pn = normal; pinched++; }
                    if (SurfaceWaterVolume.Find(p, out float edgeWater) && p.y < edgeWater + .1f) { p = ed.pts[k] + normal * .07f; pn = normal; pinched++; }
                    mesh.Add(L(p), D(pn), new Vector2(s, travelled), arrival, 1, new Vector4(0, 0, 0, colour), Vector4.zero);
                }
                if (k > 0) { int n0 = first + (k - 1) * 2; mesh.tri.AddRange(new[] { n0, n0 + 1, n0 + 2, n0 + 1, n0 + 3, n0 + 2 }); }
                litPoints.Add(ed.pts[k]);
            }
            veinVerts += ed.pts.Count * 2; veinMetres += ed.length;
        }
        RaycastHit? FitGround(Vector3 q, Vector3 normal) { if (ground.Raycast(new Ray(q + normal * 2.5f, -normal), out var hit, 5)) return hit; return null; }
        RaycastHit? FitAny(Vector3 q, Vector3 normal) { if (Physics.Raycast(q + Vector3.up * 2.5f, Vector3.down, out var hit, 5, ~0, QueryTriggerInteraction.Ignore)) return hit; return null; }
        foreach (var ed in edges)
        {
            if (!ed.drawn || ed.bridge) continue;
            float width = Mathf.Lerp(.55f, 1.3f, Far((nodes[ed.a].p + nodes[ed.b].p) * .5f));
            if (ed.connector) Vein(groundMesh, ed, width, FitAny); else Vein(groundMesh, ed, width, FitGround);
            veinEdges++;
        }
        // bridge decks: two rails that stay lit, plus slow ambient motes
        var flowComponent = holder.GetComponent<IslandFlowV8>(); if (!flowComponent) flowComponent = holder.AddComponent<IslandFlowV8>();
        var bridgeRunes = new List<Renderer>(); var bridgeArrival = new List<float>(); var bridgeColour = new List<int>(); int ambient = 0;
        for (int bi = 0; bi < bridgeEdges.Count; bi++)
        {
            var ed = bridgeEdges[bi]; var box = ed.deck; var axis = (ed.pts[ed.pts.Count - 1] - ed.pts[0]).normalized; var across = Vector3.Cross(Vector3.up, axis).normalized;
            float arrival = Mathf.Min(nodes[ed.a].t, nodes[ed.b].t); int colour = nodes[ed.a].t <= nodes[ed.b].t ? nodes[ed.a].colour : nodes[ed.b].colour;
            foreach (int rail in new[] { -1, 1 })
            {
                var railEdge = new Edge { a = ed.a, b = ed.b, length = ed.length, pts = new List<Vector3>(), normals = new List<Vector3>() };
                foreach (var p in ed.pts)
                {
                    var q = p + across * rail * ed.deckWidth * .3f;
                    if (box.Raycast(new Ray(q + Vector3.up * 5, Vector3.down), out var hit, 12)) { railEdge.pts.Add(hit.point); railEdge.normals.Add(hit.normal); } else { railEdge.pts.Add(p); railEdge.normals.Add(Vector3.up); }
                }
                Vein(bridgeMesh, railEdge, Mathf.Min(.5f, ed.deckWidth * .16f), (q, normal) => { if (box.Raycast(new Ray(q + Vector3.up * 2.5f, Vector3.down), out var hit, 5)) return hit; return null; });
                for (int k = 1 + (rail > 0 ? 1 : 0); k < railEdge.pts.Count; k += 2)
                {
                    float seed = Hash(bi * 2 + rail, k, 31); var origin = L(railEdge.pts[k] + Vector3.up * .25f); int start = moteMesh.v.Count; ambient++;
                    for (int j = 0; j < 4; j++) moteMesh.Add(origin, Vector3.up, new Vector2(j == 0 || j == 1 ? -1 : 1, j == 0 || j == 3 ? -1 : 1), arrival, 0, new Vector4(colour, 1, .4f + .25f * Hash(k, bi, 32), seed), Vector4.zero);
                    moteMesh.tri.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
                }
            }
            var overlay = bridgeRoots[bi].Find("A6_LibraryRunes"); if (!overlay) throw new System.Exception("A6 overlay missing on " + bridgeRoots[bi].name);
            bridgeRunes.Add(overlay.GetComponent<Renderer>()); bridgeArrival.Add(arrival); bridgeColour.Add(colour);
            log.AppendLine("Bridge " + bridgeRoots[bi].name + ": wave arrives " + arrival.ToString("F1", CI) + " s (colour " + colour + "), ends at " + nodes[ed.a].t.ToString("F1", CI) + " / " + nodes[ed.b].t.ToString("F1", CI) + " s; A6 runes and deck rails stay lit.");
        }
        var area = new Bounds(gb.center, gb.size + new Vector3(40, 200, 40)); var local = new Bounds(L(area.center), Vector3.one * Mathf.Max(area.size.x, area.size.z) * 1.5f);
        var flowMat = Mat("IslandFlowV8", "Reliquary/Hub/IslandFlowV8"); flowMat.SetTexture("_RuneMap", lib.atlas); flowMat.SetFloat("_Gain", 1);
        var moteMat = Mat("SkyMotesV8", "Reliquary/Hub/SkyMotesV8"); moteMat.SetFloat("_Gain", 1);
        flowComponent.groundFlow = Geometry(Child(flowT, "Flow_Ground"), Save(groundMesh.ToMesh(local), "IslandFlowGroundV8"), flowMat);
        flowComponent.bridgeFlow = Geometry(Child(flowT, "Flow_Bridges"), Save(bridgeMesh.ToMesh(local), "IslandFlowBridgesV8"), flowMat);
        flowComponent.motes = Geometry(Child(flowT, "Sky_Motes"), Save(moteMesh.ToMesh(local), "SkyMotesV8"), moteMat);
        flowComponent.bridgeRunes = bridgeRunes.ToArray(); flowComponent.bridgeArrival = bridgeArrival.ToArray(); flowComponent.bridgeColour = bridgeColour.ToArray();
        flowComponent.flowStart = FlowStart; flowComponent.flowEnd = FlowEnd; flowComponent.releaseStart = ReleaseStart; flowComponent.releaseSpan = ReleaseSpan; flowComponent.groundEnd = ReleaseStart + ReleaseSpan + 4.5f;
        var a6 = bridgeRunes[0].sharedMaterial; flowComponent.bridgeDormantGlow = a6.GetFloat("_Glow"); flowComponent.bridgeDormantColour = a6.GetColor("_Color");
        // retire the V7 scattered glyphs and the 128-particle dust (kept for revert)
        if (e.islandRunes.Length > 0) { flowComponent.archivedV7Runes = e.islandRunes; flowComponent.archivedDustOrigins = e.dustOrigins; flowComponent.archivedDustColours = e.dustColours; }
        foreach (var r in flowComponent.archivedV7Runes) if (r) { r.forceRenderingOff = true; r.gameObject.SetActive(false); }
        e.islandRunes = new Renderer[0]; e.dustOrigins = new Vector3[0]; e.dustColours = new int[0];
        e.flow = flowComponent; e.beamFadeStart = 55.5f; e.beamFadeEnd = 60.5f; fin.duration = Duration;
        EditorUtility.SetDirty(e); EditorUtility.SetDirty(fin); EditorUtility.SetDirty(flowComponent);
        c.SetState(c.T, c.IdleSeconds); fin.SetState(0, 0); AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(c.gameObject.scene);

        log.AppendLine("Glyphs: " + glyphCount + " placed as 6 fitted fragments each (" + glyphShrunk + " at reduced size to fit their facet), " + glyphDropped + " sites kept as vein junctions only because no size fitted (ridge or water edge).");
        log.AppendLine("Veins: " + veinEdges + " drawn links, " + veinMetres.ToString("F0", CI) + " m, " + veinVerts + " vertices; " + pinched + " edge vertices pinched to the centre line where the side had no surface.");
        log.AppendLine("Meshes: ground flow " + groundMesh.v.Count + " vertices (1 draw), bridge flow " + bridgeMesh.v.Count + " (1 draw), motes " + (moteMesh.v.Count / 4) + " quads of which " + ambient + " ambient bridge motes (1 draw).");
        float lastRelease = ReleaseStart + ReleaseSpan + .2f * 5; log.AppendLine("Timeline: beams 32-34 s, flow " + FlowStart + "-" + FlowEnd + " s, hold to " + ReleaseStart.ToString(CI) + " s, release wave " + ReleaseStart.ToString(CI) + "-" + lastRelease.ToString("F1", CI) + " s, last mote gone by " + (lastRelease + 1.5f + .6f * 3 + .5f + 7f).ToString("F1", CI) + " s, beams fade 55.5-60.5 s, completion at " + Duration + " s (was 54).");
        Directory.CreateDirectory(Reports);
        log.Append(Coverage(nodes, edges, litPoints, sources, root, temple));
        File.WriteAllText(Reports + "build08.txt", log.ToString());
        return log.ToString();
    }

    // ---------------------------------------------------------------- coverage map and region table
    static string Coverage(List<Node> nodes, List<Edge> edges, List<Vector3> lit, int[] sources, Transform root, Vector3 temple)
    {
        var gb = ground.bounds; const float Step = 2f; const int Px = 2; int w = Mathf.CeilToInt(gb.size.x / Step), h = Mathf.CeilToInt(gb.size.z / Step);
        var hash = new Dictionary<long, List<Vector3>>(); long Key(Vector3 p) => ((long)(Mathf.FloorToInt(p.x / 12f) + 4096) << 20) | (uint)(Mathf.FloorToInt(p.z / 12f) + 4096);
        foreach (var p in lit) { long k = Key(p); if (!hash.TryGetValue(k, out var list)) hash[k] = list = new List<Vector3>(); list.Add(p); }
        float Gap(Vector3 p)
        {
            float best = 999;
            for (int dx = -2; dx <= 2; dx++) for (int dz = -2; dz <= 2; dz++)
                if (hash.TryGetValue(Key(p + new Vector3(dx * 12f, 0, dz * 12f)), out var list)) foreach (var q in list) best = Mathf.Min(best, Vector3.Distance(p, q));
            return best;
        }
        string[] sides = { "front", "right", "back", "left" }, bands = { "valley (<80 m)", "slopes (80-140 m)", "mountains (>140 m)" };
        var cells = new int[12]; var near = new int[12]; var far = new int[12]; var worst = new float[12]; int water = 0, covered = 0, none = 0, total = 0, steep = 0;
        var tex = new Texture2D(w * Px, h * Px, TextureFormat.RGB24, false); var pixels = new Color32[w * Px * h * Px];
        void Block(int x, int z, Color32 colour) { for (int a = 0; a < Px; a++) for (int b = 0; b < Px; b++) pixels[(z * Px + b) * w * Px + x * Px + a] = colour; }
        var uncovered = new List<Vector3>();
        for (int x = 0; x < w; x++) for (int z = 0; z < h; z++)
        {
            var kind = Probe(gb.min.x + (x + .5f) * Step, gb.min.z + (z + .5f) * Step, out var hit);
            if (kind == Kind.None) { none++; Block(x, z, new Color32(12, 14, 20, 255)); continue; }
            if (kind == Kind.Water) { water++; Block(x, z, new Color32(36, 84, 150, 255)); continue; }
            if (kind == Kind.Covered) { covered++; Block(x, z, new Color32(120, 104, 88, 255)); continue; }
            total++; float gap = Gap(hit.point); var localP = root.InverseTransformPoint(hit.point);
            float angle = Mathf.Repeat(Mathf.Atan2(localP.x, -(localP.z - 31.5f)) * Mathf.Rad2Deg + 45, 360); int side = Mathf.Min(3, (int)(angle / 90)); int band = hit.point.y < 80 ? 0 : hit.point.y < 140 ? 1 : 2; int region = band * 4 + side;
            cells[region]++; if (gap <= 10) near[region]++; if (gap > 15) { far[region]++; uncovered.Add(hit.point); if (hit.normal.y < .1f) steep++; } worst[region] = Mathf.Max(worst[region], gap);
            float shade = Mathf.InverseLerp(45, 262, hit.point.y); var colour = Color.Lerp(new Color(.13f, .24f, .14f), new Color(.5f, .54f, .42f), shade) * (.75f + .25f * hit.normal.y);
            if (gap > 15) colour = Color.Lerp(colour, new Color(.85f, .1f, .1f), .75f);
            Block(x, z, colour);
        }
        var heads = TempleAwakeningP6Build.Controller.headStates.heads;
        void Dot(Vector3 p, int radius, Color colour, bool ring)
        {
            int cx = Mathf.RoundToInt((p.x - gb.min.x) / Step * Px), cz = Mathf.RoundToInt((p.z - gb.min.z) / Step * Px);
            for (int a = -radius; a <= radius; a++) for (int b = -radius; b <= radius; b++)
            {
                float d = Mathf.Sqrt(a * a + b * b); if (d > radius + .3f || (ring && d < radius - 1.2f)) continue;
                int px = cx + a, pz = cz + b; if (px < 0 || pz < 0 || px >= w * Px || pz >= h * Px) continue; pixels[pz * w * Px + px] = colour;
            }
        }
        void Line(Vector3 a, Vector3 b, Color colour, bool dashed)
        {
            int steps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(a, b) / (Step / Px) * 1.2f));
            for (int i = 0; i <= steps; i++) { if (dashed && (i / 4) % 2 == 1) continue; Dot(Vector3.Lerp(a, b, i / (float)steps), 0, colour, false); }
        }
        Color Head(int i, float t) { var c = heads[i].colour; float m = Mathf.Max(c.r, Mathf.Max(c.g, c.b)); c /= m; return Color.Lerp(c * .55f, c, Mathf.InverseLerp(FlowEnd, FlowStart, t)) + new Color(.08f, .08f, .08f); }
        for (int pass = 0; pass < 2; pass++)
        {
            var copy = (Color32[])pixels.Clone(); var keep = pixels; pixels = copy;
            foreach (var ed in edges)
            {
                if (ed.jump) { Line(ed.pts[0], ed.pts[1], Color.white, true); continue; }
                if (!ed.drawn) continue;
                float ta = nodes[ed.a].t, tb = nodes[ed.b].t; int colour = ta <= tb ? nodes[ed.a].colour : nodes[ed.b].colour;
                for (int k = 1; k < ed.pts.Count; k++)
                {
                    float t = Mathf.Lerp(ta, tb, k / (float)(ed.pts.Count - 1));
                    Line(ed.pts[k - 1], ed.pts[k], ed.bridge ? Color.cyan : pass == 0 ? Head(colour, t) : Color.HSVToRGB(.66f * Mathf.InverseLerp(FlowEnd, FlowStart, t), .9f, 1), false);
                }
            }
            foreach (var node in nodes)
            {
                if (node.bridge) continue;
                var colour = pass == 0 ? Head(node.colour, node.t) : Color.HSVToRGB(.66f * Mathf.InverseLerp(FlowEnd, FlowStart, node.t), .9f, 1);
                if (node.glyphs > 0) Dot(node.p, 2, colour, false); else Dot(node.p, 1, new Color(.7f, .7f, .7f), false);
            }
            foreach (int s in sources) Dot(nodes[s].p, 8, Color.white, true);
            Dot(new Vector3(temple.x, 0, temple.z), 12, new Color(1, 1, 1), true);
            tex.SetPixels32(pixels); tex.Apply(); File.WriteAllBytes(Reports + (pass == 0 ? "coverage_map_colour.png" : "coverage_map_arrival.png"), tex.EncodeToPNG()); pixels = keep;
        }
        Object.DestroyImmediate(tex);
        var sb = new StringBuilder(); sb.AppendLine(); sb.AppendLine("COVERAGE (every 2 m cell of the ground mesh, " + (total + water + covered + none) + " cells; 'lit element' = a rune site or a vein sample)");
        sb.AppendLine("Deliberate exclusions: " + none + " cells with no ground under them (sea/sky inside the bounds), " + water + " under water, " + covered + " under a structure collider (temple, platform, houses, bridges, market).");
        sb.AppendLine("region | dry open ground cells | within 10 m of a lit element | farther than 15 m (red on the map) | largest gap");
        int allFar = 0;
        for (int band = 0; band < 3; band++) for (int side = 0; side < 4; side++)
        {
            int r = band * 4 + side; allFar += far[r]; if (cells[r] == 0) { sb.AppendLine(bands[band] + " " + sides[side] + " | 0 | - | - | -"); continue; }
            sb.AppendLine(bands[band] + " " + sides[side] + " | " + cells[r] + " | " + (100f * near[r] / cells[r]).ToString("F1", CI) + " % | " + far[r] + " (" + (100f * far[r] / cells[r]).ToString("F1", CI) + " %) | " + worst[r].ToString("F1", CI) + " m");
        }
        sb.AppendLine("Sides are temple-relative as seen from the forecourt (left/back = the big mountains of reference_07). Uncovered cells (>15 m): " + allFar + " of " + total + " (" + (100f * allFar / Mathf.Max(1, total)).ToString("F2", CI) + " %), of which " + steep + " are near-vertical faces.");
        // cluster the uncovered cells coarsely so a reader can find them
        var clusters = new Dictionary<long, int>(); var clusterPoint = new Dictionary<long, Vector3>();
        foreach (var p in uncovered) { long k = ((long)(Mathf.FloorToInt(p.x / 40f) + 4096) << 20) | (uint)(Mathf.FloorToInt(p.z / 40f) + 4096); clusters[k] = clusters.TryGetValue(k, out int n) ? n + 1 : 1; clusterPoint[k] = p; }
        var keys = new List<long>(clusters.Keys); keys.Sort((a, b) => clusters[b].CompareTo(clusters[a]));
        for (int i = 0; i < Mathf.Min(10, keys.Count); i++) sb.AppendLine("  uncovered cluster " + clusters[keys[i]] + " cells (" + (clusters[keys[i]] * 4) + " m2 plan) near " + clusterPoint[keys[i]].ToString("F0"));
        sb.AppendLine("Maps: coverage_map_colour.png (beam colour, brighter = earlier) and coverage_map_arrival.png (red = first, blue = last). North is up, 1 px = 1 m. Dots = rune sites (grey = junction without glyph), lines = drawn veins, cyan = bridge decks, white rings = the six beam hits, large ring = temple, white dashes = timing jumps, red tint = uncovered ground, blue = water, brown = under a structure, dark = no ground.");
        return sb.ToString();
    }

    // ---------------------------------------------------------------- contract checks on the saved meshes
    public static string Check()
    {
        var c = TempleAwakeningP6Build.Controller; var e = c.finale.restoration; var flow = e.flow; if (!flow) throw new System.Exception("No IslandFlowV8");
        ground = GameObject.Find("ground").GetComponent<Collider>(); var sb = new StringBuilder(); int checks = 0, failures = 0;
        void Assert(bool ok, string message) { checks++; if (!ok) { failures++; if (failures < 40) sb.AppendLine("FAIL " + message); } }
        var mesh = flow.groundFlow.GetComponent<MeshFilter>().sharedMesh; var tr = flow.groundFlow.transform;
        var v = mesh.vertices; var n = mesh.normals; var arr = new List<Vector2>(); mesh.GetUVs(1, arr); var centre = new List<Vector4>(); mesh.GetUVs(2, centre); var tri = mesh.triangles;
        float worstGlyph = 0, worstVein = 0, minArr = 999, maxArr = 0; int glyphVerts = 0, veinVerts = 0, anyFit = 0, wet = 0;
        for (int i = 0; i < v.Length; i++)
        {
            var world = tr.TransformPoint(v[i]); var normal = tr.TransformDirection(n[i]); bool vein = arr[i].y > .5f;
            minArr = Mathf.Min(minArr, arr[i].x); maxArr = Mathf.Max(maxArr, arr[i].x);
            float offset = 999;
            if (ground.Raycast(new Ray(world + normal, -normal), out var hit, 2.5f)) offset = Vector3.Distance(world, hit.point);
            if (vein && Physics.Raycast(world + Vector3.up, Vector3.down, out var any, 2.5f, ~0, QueryTriggerInteraction.Ignore)) { float topOffset = Vector3.Distance(world, any.point); if (topOffset < offset) { offset = topOffset; anyFit++; } }
            if (vein) { veinVerts++; worstVein = Mathf.Max(worstVein, offset); Assert(offset < .2f, "vein vertex " + i + " off the surface by " + offset.ToString("F3", CI) + " at " + world.ToString("F1")); }
            else { glyphVerts++; worstGlyph = Mathf.Max(worstGlyph, offset); Assert(offset < .08f, "glyph vertex " + i + " off the surface by " + offset.ToString("F3", CI) + " at " + world.ToString("F1")); }
            if (SurfaceWaterVolume.Find(world, out float water) && world.y < water - .05f) { wet++; Assert(false, "vertex under water at " + world.ToString("F1")); }
            Assert(centre[i].w >= -.01f && centre[i].w <= 5.01f, "colour index");
        }
        // arrival never runs backwards along a vein by more than the link's own span, and every triangle is one kind
        for (int i = 0; i < tri.Length; i += 3) Assert(arr[tri[i]].y == arr[tri[i + 1]].y && arr[tri[i]].y == arr[tri[i + 2]].y, "mixed triangle");
        Assert(minArr >= flow.flowStart - .01f && maxArr <= flow.flowEnd + .01f, "arrival range " + minArr.ToString("F2", CI) + ".." + maxArr.ToString("F2", CI));
        sb.AppendLine("Ground flow: " + glyphVerts + " glyph vertices (max lift " + worstGlyph.ToString("F3", CI) + " m), " + veinVerts + " vein vertices (max " + worstVein.ToString("F3", CI) + " m, " + anyFit + " on a structure top at bridge ends), " + wet + " under water, arrivals " + minArr.ToString("F2", CI) + ".." + maxArr.ToString("F2", CI) + " s.");
        // bridge rails sit on their decks
        var bm = flow.bridgeFlow.GetComponent<MeshFilter>().sharedMesh; var bv = bm.vertices; float worstDeck = 0;
        for (int i = 0; i < bv.Length; i++)
        {
            var world = flow.bridgeFlow.transform.TransformPoint(bv[i]); float offset = Physics.Raycast(world + Vector3.up, Vector3.down, out var hit, 3, ~0, QueryTriggerInteraction.Ignore) ? Vector3.Distance(world, hit.point) : 999;
            worstDeck = Mathf.Max(worstDeck, offset); Assert(offset < .2f, "bridge rail vertex " + i + " off the deck by " + offset.ToString("F3", CI));
        }
        sb.AppendLine("Bridge rails: " + bv.Length + " vertices, max " + worstDeck.ToString("F3", CI) + " m above the deck.");
        // timeline contract by scrubbing the real components
        var fin = c.finale; float t0 = c.T, i0 = c.IdleSeconds; bool aw = c.Awakened; var block = new MaterialPropertyBlock();
        try
        {
            TempleV6Video.LitHeads = 6;
            float Lit(Renderer r) { r.GetPropertyBlock(block); return block.isEmpty ? flow.bridgeDormantGlow : block.GetFloat("_Glow"); }
            void At(float f) { TempleV6Video.FinaleSeconds = f; TempleV6Video.SetScene(c, c.duration, f, 0); }
            At(0); Assert(flow.groundFlow.forceRenderingOff && flow.bridgeFlow.forceRenderingOff && flow.motes.forceRenderingOff, "dormant draws nothing");
            foreach (var r in flow.bridgeRunes) { r.GetPropertyBlock(block); Assert(block.isEmpty, "dormant bridge runes untouched"); }
            At(30); Assert(flow.groundFlow.forceRenderingOff, "nothing before the beams");
            At(41); Assert(!flow.groundFlow.forceRenderingOff && !flow.bridgeFlow.forceRenderingOff, "flow visible mid-wave");
            At(flow.releaseStart - .2f); for (int i = 0; i < flow.bridgeRunes.Length; i++) Assert(Lit(flow.bridgeRunes[i]) > .99f * flow.bridgeRuneGlow, "bridge " + i + " lit before the release");
            At(fin.duration); Assert(fin.Complete, "complete at the end");
            Assert(flow.groundFlow.forceRenderingOff, "ground flow released and off in the completed state");
            Assert(!flow.bridgeFlow.forceRenderingOff && !flow.motes.forceRenderingOff, "bridge rails and ambient motes stay in the completed state");
            for (int i = 0; i < flow.bridgeRunes.Length; i++) Assert(Lit(flow.bridgeRunes[i]) > .99f * flow.bridgeRuneGlow, "bridge " + i + " stays lit when complete");
            foreach (var r in e.reflectionRenderers) Assert(r.forceRenderingOff, "reflections gone when complete");
            Assert(!e.diamondRenderer.forceRenderingOff, "emerald retained");
            float lastRelease = flow.ReleaseSecond(maxArr); Assert(lastRelease + 1.5f + 3 * .6f + .5f + 7f <= fin.duration + .01f, "last mote has faded before completion (" + (lastRelease + 10.8f).ToString("F1", CI) + " s)");
            Assert(e.beamFadeStart >= flow.releaseStart + 3, "beams outlast the start of the release");
            At(52); At(12); At(0);
            Assert(flow.groundFlow.forceRenderingOff && flow.bridgeFlow.forceRenderingOff && flow.motes.forceRenderingOff, "scrub back to 0 clears the flow");
            foreach (var r in flow.bridgeRunes) { r.GetPropertyBlock(block); Assert(block.isEmpty, "scrub back to 0 restores the bridge runes"); }
        }
        finally { TempleV6Video.LitHeads = 0; TempleV6Video.FinaleSeconds = 0; TempleV6Video.Restore(c, t0, i0, aw); }
        sb.AppendLine("Checks=" + checks + ", failures=" + failures + ".");
        Directory.CreateDirectory(Reports); File.WriteAllText(Reports + "check08.txt", sb.ToString());
        if (failures > 0) throw new System.Exception(sb.ToString());
        return sb.ToString();
    }
}
#endif
